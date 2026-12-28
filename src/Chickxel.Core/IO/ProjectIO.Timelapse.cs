using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 타임랩스(그리는 과정 기록) 저장: ZIP의 timelapse/index.json(켜짐·간격·장 목록)과 timelapse/NNNNNN.png(장 — 찍을 때 압축한 바이트 그대로, ZIP 압축 없음).
// project.json은 건드리지 않아, 이 자료를 모르는 판은 그대로 열고(다시 저장하면 기록만 빠짐) 기록이 없는 문서의 파일은 예전과 같은 바이트다.
public static partial class ProjectIO
{
    public const string TimelapseIndexEntryName = "timelapse/index.json";

    /// <summary>색인 형식 번호. 더 새 번호의 색인은 읽지 않는다(그림은 그대로 열림).</summary>
    private const int TimelapseIndexVersion = 1;

    /// <summary>색인 JSON 크기 한도(장 <see cref="TimelapseRecorder.MaxShots"/>개의 몇 배).</summary>
    private const int MaxTimelapseIndexBytes = 4 << 20;

    [GeneratedRegex(@"^timelapse/\d{1,9}\.png$")]
    private static partial Regex TimelapseShotEntry();

    internal static string TimelapseShotEntryName(int index) => string.Create(CultureInfo.InvariantCulture, $"timelapse/{index:000000}.png");

    private sealed class TimelapseDto
    {
        public int Version { get; set; }
        public bool Enabled { get; set; }
        /// <summary>변경 몇 번마다 한 장을 찍는지(<see cref="TimelapseRecorder.Stride"/>).</summary>
        public int Stride { get; set; } = 1;
        public List<TimelapseShotDto>? Shots { get; set; }
    }

    private sealed class TimelapseShotDto
    {
        public string? File { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        /// <summary>픽셀 해시(16진수 16자리).</summary>
        public string? Hash { get; set; }
    }

    /// <summary>
    /// 타임랩스 자료를 ZIP 끝에 쓴다. 기록기가 없거나 꺼져 있고 장도 없으면 아무것도 쓰지 않는다. 압축을 기다리는 장이 있으면 끝날 때까지 기다린다.
    /// </summary>
    private static void WriteTimelapse(ZipArchive zip, SpriteProject project)
    {
        if (project.TimelapseIfAny is not { } recorder) return;
        recorder.WaitIdle();
        var shots = recorder.Snapshot();
        if (!recorder.Enabled && shots.Length == 0) return;
        var dto = new TimelapseDto { Version = TimelapseIndexVersion, Enabled = recorder.Enabled, Stride = recorder.Stride, Shots = [] };
        for (int i = 0; i < shots.Length; i++)
            dto.Shots.Add(new TimelapseShotDto
            {
                File = TimelapseShotEntryName(i), W = shots[i].Width, H = shots[i].Height,
                Hash = shots[i].Hash.ToString("x16", CultureInfo.InvariantCulture),
            });
        using (var s = zip.CreateEntry(TimelapseIndexEntryName, CompressionLevel.Optimal).Open())
            JsonSerializer.Serialize(s, dto, Options);
        for (int i = 0; i < shots.Length; i++)
        {
            // PNG는 이미 압축되어 있으므로 ZIP 압축은 하지 않는다.
            using var es = zip.CreateEntry(dto.Shots[i].File!, CompressionLevel.NoCompression).Open();
            es.Write(shots[i].Png);
        }
    }

    /// <summary>
    /// 타임랩스 자료를 읽어 기록기에 넣는다(색인이 없으면 꺼진 빈 기록). 틀린 색인·장은 건너뛰고 <paramref name="warnings"/>에 적는다 — 그림 열기를 막지 않는다.
    /// 장 수·바이트 합은 기록기 한도까지만 읽고, 장은 풀지 않고 PNG 머리의 크기만 확인한다(내보낼 때 풀음).
    /// </summary>
    private static void ReadTimelapse(ZipArchive zip, SpriteProject project, ICollection<string>? warnings)
    {
        var recorder = project.Timelapse;
        if (zip.GetEntry(TimelapseIndexEntryName) is not { } entry)
        {
            recorder.Load(false, 1, []);
            return;
        }
        TimelapseDto? dto = null;
        try
        {
            if (ReadBounded(entry, MaxTimelapseIndexBytes) is { } json) dto = JsonSerializer.Deserialize<TimelapseDto>(json, Options);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
        }
        if (dto is null || dto.Version != TimelapseIndexVersion)
        {
            warnings?.Add(DomainStrings.Timelapse_IndexUnreadable);
            recorder.Load(false, 1, []);
            return;
        }
        var shots = new List<TimelapseShot>();
        long bytes = 0;
        int skipped = 0;
        foreach (var s in dto.Shots ?? [])
        {
            if (shots.Count >= TimelapseRecorder.MaxShots)
            {
                skipped++;
                continue;
            }
            long room = TimelapseRecorder.MaxBytes - bytes;
            if (s.File is null || !TimelapseShotEntry().IsMatch(s.File) || zip.GetEntry(s.File) is not { } file
                || !ulong.TryParse(s.Hash, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hash)
                || ReadShot(file, room) is not { } png || PngSize(png) != (s.W, s.H))
            {
                skipped++;
                continue;
            }
            shots.Add(new TimelapseShot(s.W, s.H, hash, png));
            bytes += png.Length;
        }
        if (skipped > 0) warnings?.Add(DomainStrings.FormatTimelapse_ShotsSkipped(count: skipped));
        recorder.Load(dto.Enabled, Math.Clamp(dto.Stride, 1, 1 << 20), shots);
    }

    /// <summary>장 PNG 바이트. 적힌 크기나 실제 크기가 <paramref name="room"/>(남은 한도)을 넘거나 읽지 못하면 null.</summary>
    private static byte[]? ReadShot(ZipArchiveEntry entry, long room)
    {
        if (entry.Length > room) return null;
        try
        {
            return ReadBounded(entry, room);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>ZIP 항목을 <paramref name="limit"/>바이트까지만 읽는다(적힌 크기를 믿지 않음). 넘으면 null.</summary>
    private static byte[]? ReadBounded(ZipArchiveEntry entry, long limit)
    {
        using var source = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + read > limit) return null;
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    /// <summary>PNG 머리(IHDR)에 적힌 크기. PNG가 아니거나 캔버스 한도를 벗어나면 (0, 0).</summary>
    private static (int Width, int Height) PngSize(ReadOnlySpan<byte> png)
    {
        ReadOnlySpan<byte> head = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];
        if (png.Length < 24 || !png[..16].SequenceEqual(head)) return default;
        uint w = BinaryPrimitives.ReadUInt32BigEndian(png[16..]), h = BinaryPrimitives.ReadUInt32BigEndian(png[20..]);
        return w is < 1 or > PixelImage.MaxSize || h is < 1 or > PixelImage.MaxSize ? default : ((int)w, (int)h);
    }
}
