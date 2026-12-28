using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// 실행취소 기록 파일(문서 하나 = 폴더 하나). 프로젝트 파일(<c>.chickxel</c>)과 따로 두고, 그 파일에 저장된 상태(= 지금 상태)를 기준으로 읽는다.
/// <list type="bullet">
/// <item><c>history.json.gz</c>: 형식 버전, 기준 상태(<c>anchor</c>), 셀 그림 목록, 실행취소 목록(오래된 것부터), 다시 실행 목록(먼 것부터),
/// 기록의 상태들이 쓰는 스크립트 원문(<c>scripts</c> — 프로젝트 파일은 지금 효과가 쓰는 원문만 저장하므로).
/// 단계는 <c>snapshot</c>(구조 변경 앞뒤 상태), <c>stroke</c>(셀 하나의 픽셀 패치), <c>group</c>(여러 단계를 한 단계로).</item>
/// <item><c>blobs/{해시}</c>: 내용 주소 저장소(zlib 압축, 이름 = 압축 전 내용의 SHA-256 앞 32자). 구조 상태 JSON·픽셀 패치·셀 그림이 들어가며,
/// 같은 내용은 한 번만 저장된다(구조 단계 1000개가 같은 셀을 가리켜도 그림은 하나).</item>
/// </list>
/// 레이어·스킨·프레임·태그·스킨 프리셋·셀 그림은 기록 안에서 번호로 가리킨다. 기준 상태에 있는 것은 읽을 때 방금 연 프로젝트의 같은 자리 객체에 이어 붙이고,
/// 지금 프로젝트에 없는 셀 그림(지운 레이어 등)만 내용을 저장한다. 쓰기는 임시 파일에 쓴 뒤 바꿔치기한다.
/// </summary>
public static class UndoHistoryIO
{
    /// <summary>
    /// 6 = 레이어 나무(아무 자리 있는 레이어가 <c>parent</c>)·레이어마다 스킨(<c>skins</c> — 타일맵 빼고 모든 레이어)·스킨 프리셋(<c>presets</c>: [레이어, 스킨] 항목)·
    /// 스킨마다 캔버스 밖 그림([레이어, 프레임, 스킨, 그림, X, Y])을 담는 판. 그룹·착장을 담던 5판 이하는 바꿔 읽을 수 없어 읽지 않는다
    /// (<see cref="Read"/>가 0 — 연 프로젝트는 기록 없이 시작하고, 다음 쓰기가 새 판으로 덮어씀).
    /// </summary>
    public const int FormatVersion = 6;
    public const string ManifestName = "history.json.gz";
    public const string BlobFolder = "blobs";

    internal static readonly JsonSerializerOptions Json = new(ProjectIO.Options) { WriteIndented = false };

    /// <summary>
    /// 지금 기록의 사본을 뜬다(UI 스레드에서 — 바로 끝남). 그리는 중이면 null. 실행취소·다시 실행 목록은 각각 <paramref name="maxSteps"/>단계까지
    /// (실행취소는 오래된 것부터, 다시 실행은 먼 것부터 버림). 결과는 <see cref="Write"/>로 아무 스레드에서나 쓸 수 있다.
    /// </summary>
    public static UndoHistoryCapture? Capture(SpriteProject project, int maxSteps) => project.CaptureHistory(maxSteps);

    /// <summary>기록을 <paramref name="directory"/>에 쓴다(없으면 만듦). 더 쓰이지 않는 조각 파일은 지운다.</summary>
    public static UndoHistoryWriteResult Write(UndoHistoryCapture capture, string directory)
    {
        Directory.CreateDirectory(Path.Combine(directory, BlobFolder));
        var blobs = new HistoryBlobs(directory);
        var manifest = capture.Project.BuildHistoryManifest(capture, blobs);
        AtomicFile.Write(Path.Combine(directory, ManifestName), CompressJson(manifest), flushToDisk: false);
        blobs.DeleteUnused();
        return new UndoHistoryWriteResult(capture.UndoCount, capture.RedoCount, DirectorySize(directory));
    }

    /// <summary>
    /// <paramref name="directory"/>의 기록을 방금 연 <paramref name="project"/>의 실행취소 기록으로 읽는다(지금 기록은 바뀜).
    /// 실행취소 단계가 <see cref="UndoStack.Capacity"/>보다 많으면 오래된 것부터 버린다. 읽은 단계 수(실행취소 + 다시 실행)를 돌려준다.
    /// 파일이 손상됐거나 프로젝트와 맞지 않으면 <see cref="InvalidDataException"/>(프로젝트·기록은 그대로).
    /// </summary>
    public static int Read(SpriteProject project, string directory)
    {
        HistoryManifestDto manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<HistoryManifestDto>(DecompressFile(Path.Combine(directory, ManifestName)), Json)
                       ?? throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_Empty);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatHistory_CorruptMessage(error: ex.Message), ex);
        }
        if (manifest.Version > FormatVersion)
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatHistory_UnsupportedVersion(version: manifest.Version));
        // 예전 판(그룹·착장 모델)은 지금 모델로 옮길 수 없다: 기록 없이 시작한다.
        if (manifest.Version < FormatVersion) return 0;
        return project.LoadHistory(manifest, new HistoryBlobs(directory));
    }

    /// <summary>폴더 안 파일 크기 합(바이트). 없거나 읽지 못하면 0.</summary>
    public static long DirectorySize(string directory)
    {
        try
        {
            return Directory.Exists(directory)
                ? new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length)
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    internal static byte[] Compress(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
        return ms.ToArray();
    }

    /// <summary>기록 파일 내용을 압축된 채로 만든다(압축 전 JSON 바이트를 따로 두지 않고 바로 압축).</summary>
    private static byte[] CompressJson(HistoryManifestDto manifest)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) JsonSerializer.Serialize(z, manifest, Json);
        return ms.ToArray();
    }

    internal static byte[] Decompress(byte[] data) => Decompress(new MemoryStream(data));

    /// <summary>압축된 파일을 푼다(파일 전체를 바이트로 따로 읽어 두지 않음).</summary>
    internal static byte[] DecompressFile(string path)
    {
        using var fs = File.OpenRead(path);
        return Decompress(fs);
    }

    private static byte[] Decompress(Stream compressed)
    {
        try
        {
            using var z = new ZLibStream(compressed, CompressionMode.Decompress);
            using var ms = new MemoryStream();
            z.CopyTo(ms);
            return ms.ToArray();
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatHistory_CorruptChunkMessage(error: ex.Message), ex);
        }
    }

    private const int ImageMagic = 0x31495047; // "GPI1"
    private const int PatchMagic = 0x31505047; // "GPP1"

    /// <summary>셀 그림: 머리(형식·가로·세로) + RGBA 픽셀 그대로(바로 그 크기의 배열에 씀).</summary>
    internal static byte[] EncodeImage(int width, int height, ReadOnlySpan<Color32> pixels)
    {
        var data = new byte[12 + pixels.Length * 4];
        BinaryPrimitives.WriteInt32LittleEndian(data, ImageMagic);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), height);
        MemoryMarshal.AsBytes(pixels).CopyTo(data.AsSpan(12));
        return data;
    }

    internal static PixelImage DecodeImage(byte[] data, int width, int height)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        try
        {
            if (r.ReadInt32() != ImageMagic || r.ReadInt32() != width || r.ReadInt32() != height || data.Length != 12 + width * height * 4)
                throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptCellImage);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptCellImage, ex);
        }
        var pixels = new Color32[width * height];
        data.AsSpan(12).CopyTo(MemoryMarshal.AsBytes(pixels.AsSpan()));
        return new PixelImage(width, height, pixels);
    }

    /// <summary>픽셀 패치: 머리 + 바뀐 픽셀 번호(앞 번호와의 차, 7비트 가변 길이 — BinaryWriter.Write7BitEncodedInt와 같은 바이트) + 이전 값 + 이후 값.</summary>
    internal static byte[] EncodePatch(PixelPatch patch)
    {
        var (width, height, indices, before, after) = patch.Parts;
        // 크기를 먼저 세어 바로 그 크기의 배열에 쓴다
        int size = 16 + (before.Length + after.Length) * 4;
        int prev = 0;
        foreach (var i in indices)
        {
            uint v = (uint)(i - prev);
            do { size++; v >>= 7; } while (v != 0);
            prev = i;
        }
        var data = new byte[size];
        BinaryPrimitives.WriteInt32LittleEndian(data, PatchMagic);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), height);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12), indices.Length);
        int at = 16;
        prev = 0;
        foreach (var i in indices)
        {
            uint v = (uint)(i - prev);
            for (; v > 0x7Fu; v >>= 7) data[at++] = (byte)(v & 0x7Fu | 0x80u);
            data[at++] = (byte)v;
            prev = i;
        }
        var beforeBytes = MemoryMarshal.AsBytes(before.AsSpan());
        beforeBytes.CopyTo(data.AsSpan(at));
        MemoryMarshal.AsBytes(after.AsSpan()).CopyTo(data.AsSpan(at + beforeBytes.Length));
        return data;
    }

    internal static PixelPatch DecodePatch(byte[] data)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(data));
            if (r.ReadInt32() != PatchMagic) throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptPixelPatch);
            int width = r.ReadInt32(), height = r.ReadInt32(), count = r.ReadInt32();
            if (width < 1 || height < 1 || width > PixelImage.MaxSize || height > PixelImage.MaxSize || count < 1 || count > width * height)
                throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptPixelPatch);
            var indices = new int[count];
            int prev = 0;
            for (int k = 0; k < count; k++) indices[k] = prev += r.Read7BitEncodedInt();
            var before = new Color32[count];
            var after = new Color32[count];
            if (r.Read(MemoryMarshal.AsBytes(before.AsSpan())) != count * 4 || r.Read(MemoryMarshal.AsBytes(after.AsSpan())) != count * 4)
                throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptPixelPatch);
            return PixelPatch.FromParts(width, height, indices, before, after);
        }
        catch (Exception ex) when (ex is EndOfStreamException or FormatException)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptPixelPatch, ex);
        }
    }
}

/// <summary>쓴 기록: 실행취소·다시 실행 단계 수와 폴더 전체 크기(바이트).</summary>
public readonly record struct UndoHistoryWriteResult(int UndoSteps, int RedoSteps, long Bytes)
{
    public int Steps => UndoSteps + RedoSteps;
}

/// <summary><see cref="UndoHistoryIO.Capture"/>가 뜬 기록 사본(UI 스레드 밖에서 써도 안전 — 셀 그림은 지금 내용을 복사해 둠).</summary>
public sealed class UndoHistoryCapture
{
    internal UndoHistoryCapture(SpriteProject project, List<IUndoCommand> undo, List<IUndoCommand> redo, object anchor,
        List<(PixelImage Image, byte[]? Encoded)> images, IReadOnlyDictionary<string, string> scripts)
    {
        Scripts = scripts;
        Project = project;
        Undo = undo;
        Redo = redo;
        Anchor = anchor;
        Images = images;
    }

    public SpriteProject Project { get; }
    internal List<IUndoCommand> Undo { get; }
    internal List<IUndoCommand> Redo { get; }
    /// <summary>지금 상태(프로젝트 파일에 저장된 상태) 사본.</summary>
    internal object Anchor { get; }
    /// <summary>
    /// 기록이 가리키는 셀 그림: 지금 프로젝트에 있는 것(내용은 프로젝트 파일에 있음, null)과 없는 것(지금 내용을 조각 형식으로 — <see cref="UndoHistoryIO.EncodeImage"/>).
    /// </summary>
    internal List<(PixelImage Image, byte[]? Encoded)> Images { get; }
    /// <summary>기록의 상태(기준 상태 포함)가 쓰는 스크립트 원문(해시 → 원문, 뜰 때 원문을 아는 것).</summary>
    internal IReadOnlyDictionary<string, string> Scripts { get; }

    public int UndoCount => Undo.Count;
    public int RedoCount => Redo.Count;
    public int StepCount => Undo.Count + Redo.Count;
}

/// <summary>기록 폴더의 내용 주소 저장소(<c>blobs/</c>). 이번 쓰기에서 쓰인 조각을 기억해 두었다가 나머지를 지운다.</summary>
internal sealed class HistoryBlobs(string directory)
{
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private string Folder { get; } = Path.Combine(directory, UndoHistoryIO.BlobFolder);

    private static string HashOf(ReadOnlySpan<byte> payload) => Convert.ToHexStringLower(SHA256.HashData(payload))[..32];

    private static bool IsHash(string? s) => s is { Length: 32 } && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private string PathOf(string hash) => Path.Combine(Folder, hash);

    /// <summary>이미 저장된 조각이면 쓰임으로 표시하고 true.</summary>
    public bool TryUse(string hash)
    {
        if (!File.Exists(PathOf(hash))) return false;
        _used.Add(hash);
        return true;
    }

    /// <summary>조각을 저장하고(이미 있으면 그대로) 해시를 돌려준다.</summary>
    public string Put(byte[] payload)
    {
        var hash = HashOf(payload);
        if (TryUse(hash)) return hash;
        AtomicFile.Write(PathOf(hash), UndoHistoryIO.Compress(payload), flushToDisk: false);
        _used.Add(hash);
        return hash;
    }

    /// <summary>조각 내용(내용이 해시와 다르면 손상으로 봄).</summary>
    public byte[] Get(string? hash)
    {
        if (!IsHash(hash)) throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptChunkName);
        byte[] payload;
        try
        {
            payload = UndoHistoryIO.DecompressFile(PathOf(hash!));
        }
        catch (FileNotFoundException ex)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_MissingChunkFile, ex);
        }
        if (HashOf(payload) != hash) throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.History_CorruptChunk);
        return payload;
    }

    /// <summary>이번 쓰기에서 쓰이지 않은 조각(과 남은 임시 파일)을 지운다. 지우지 못한 것은 다음에.</summary>
    public void DeleteUnused()
    {
        foreach (var file in Directory.EnumerateFiles(Folder))
        {
            if (_used.Contains(Path.GetFileName(file))) continue;
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}

// ───────────── 기록 파일 JSON ─────────────

internal sealed class HistoryManifestDto
{
    public int Version { get; set; }
    /// <summary>지금 상태(프로젝트 파일에 저장된 상태) 조각.</summary>
    public string? Anchor { get; set; }
    public List<HistoryImageDto> Images { get; set; } = [];
    public List<HistoryStepDto> Undo { get; set; } = [];
    public List<HistoryStepDto> Redo { get; set; } = [];
    /// <summary>스크립트 원문(해시 → 원문, 없으면 null).</summary>
    public SortedDictionary<string, string>? Scripts { get; set; }
}

/// <summary>셀 그림: 번호·크기. <see cref="Blob"/>이 없으면 지금 프로젝트(기준 상태)의 셀.</summary>
internal sealed class HistoryImageDto
{
    public int Id { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public string? Blob { get; set; }
}

internal sealed class HistoryStepDto
{
    public string Label { get; set; } = "";
    /// <summary><c>snapshot</c> · <c>stroke</c> · <c>group</c>.</summary>
    public string Type { get; set; } = "";
    // snapshot
    public string? Before { get; set; }
    public string? After { get; set; }
    public int Change { get; set; }
    // stroke(셀 키 = 레이어·프레임·스킨 번호, 스킨 0 = 첫 스킨·일반 레이어)
    public int Layer { get; set; }
    public int Frame { get; set; }
    public int Skin { get; set; }
    public int Image { get; set; }
    public bool Created { get; set; }
    public string? Patch { get; set; }
    // group
    public List<HistoryStepDto>? Items { get; set; }
}

/// <summary>구조 상태 하나(번호 0 = 없음).</summary>
internal sealed class HistorySnapshotDto
{
    public int W { get; set; }
    public int H { get; set; }
    public List<HistoryLayerDto> Layers { get; set; } = [];
    public List<HistoryFrameDto> Frames { get; set; } = [];
    public List<HistoryTagDto> Tags { get; set; } = [];
    /// <summary>캔버스 피벗의 대표 레이어 번호(0 = 없음, 형식 4부터).</summary>
    public int PivotLayer { get; set; }
    public List<HistoryPresetDto> Presets { get; set; } = [];
    /// <summary>셀: [레이어, 프레임, 스킨(0 = 없음), 그림].</summary>
    public List<int[]> Cels { get; set; } = [];
    /// <summary>캔버스 밖 그림: [레이어, 프레임, 스킨(0 = 첫 스킨), 그림, 왼쪽 위 X, Y](없으면 생략).</summary>
    public List<int[]>? Overflow { get; set; }
    public ProjectIO.UnityDto Sprite { get; set; } = new();
    /// <summary>내보내기 설정(시트의 스킨·프리셋·레이어 목록은 <see cref="CommonRefs"/>·<see cref="PartsRefs"/>).</summary>
    public ProjectIO.ExportDto Export { get; set; } = new();
    public HistorySheetRefsDto? CommonRefs { get; set; }
    public HistorySheetRefsDto? PartsRefs { get; set; }
    /// <summary>내보내기 목록의 시트 줄마다(차례대로) 시트의 스킨·프리셋·레이어 목록. 없으면 시트 줄 없음.</summary>
    public List<HistoryEntryRefsDto>? EntryRefs { get; set; }
    /// <summary>타일셋: [이름표, 조각 해시(타일셋 파일 내용)] (없으면 생략).</summary>
    public List<string[]>? Tilesets { get; set; }
    /// <summary>색 모드("Indexed", 없으면 RGB).</summary>
    public string? ColorMode { get; set; }
    /// <summary>문서 팔레트("#RRGGBB" 목록, 없으면 빈 팔레트).</summary>
    public List<string>? Palette { get; set; }
    /// <summary>영역 목록과 레이어·태그의 사용자 데이터(없으면 생략).</summary>
    public HistoryAnnotationsDto? Annotations { get; set; }
}

internal sealed class HistoryLayerDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool Visible { get; set; }
    public bool Locked { get; set; }
    public byte Opacity { get; set; }
    /// <summary>블렌드 모드(없으면 보통)·아래 레이어에 클리핑·마스크 레이어(없으면 끔).</summary>
    public LayerBlendMode? Blend { get; set; }
    public bool? Clip { get; set; }
    public bool? Mask { get; set; }
    public LayerKind Kind { get; set; }
    public int Parent { get; set; }
    public int[] Part { get; set; } = [];
    /// <summary>레이어 피벗(그 레이어의 공간).</summary>
    public ProjectIO.PivotDto? Pivot { get; set; }
    public int[] PartBorder { get; set; } = [];
    public int[]? PartSource { get; set; }
    /// <summary>레이어 스킨(첫 스킨 = 기본). 타일맵만 null.</summary>
    public List<HistorySkinDto>? Skins { get; set; }
    public int ActiveSkin { get; set; }
    public List<JsonObject>? Effects { get; set; }
    public ProjectIO.GroupLayoutDto? AutoLayout { get; set; }
    /// <summary>타일맵 레이어: 타일셋 이름표들(자리 차례), 맵 조각 해시, 격자 원점 [X, Y].</summary>
    public List<string>? TilesetKeys { get; set; }
    public string? TileMap { get; set; }
    public int[]? TileOrigin { get; set; }
    public int[]? TileHidden { get; set; }
    public int[]? TileLocked { get; set; }
    public bool? TileFreePlacement { get; set; }
    public int[]? TileFreeFloors { get; set; }
    /// <summary>3D 오브젝트 레이어: 모델 조각 해시(<see cref="Scene3D.ModelObjectCodec"/>). 그 밖에는 null.</summary>
    public string? Model { get; set; }
}

internal sealed class HistorySkinDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

internal sealed class HistoryFrameDto
{
    public int Id { get; set; }
    public int DurationMs { get; set; }
    public ProjectIO.PivotDto? Pivot { get; set; }
    public string? Name { get; set; }
    /// <summary>레이어마다 이 프레임만의 피벗(없으면 null).</summary>
    public List<HistoryLayerPivotDto>? LayerPivots { get; set; }
    /// <summary>자리 있는 레이어마다 이 프레임에서 기준 자리에서 옮긴 거리 [레이어, x, y](없으면 null).</summary>
    public List<int[]>? PartShifts { get; set; }
    /// <summary>3D 오브젝트 레이어마다 이 프레임의 변형(레이어 = 기록 번호, 없으면 null).</summary>
    public List<ModelPoseDto>? ModelPoses { get; set; }
}

/// <summary>프레임 하나에서 레이어 하나만의 피벗(편집 기록).</summary>
internal sealed class HistoryLayerPivotDto
{
    public int Layer { get; set; }
    public ProjectIO.PivotDto Pivot { get; set; } = new();
}

internal sealed class HistoryTagDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int From { get; set; }
    public int To { get; set; }
    public TagDirection Direction { get; set; }
    public bool Loop { get; set; }
    public string? Color { get; set; }
}

internal sealed class HistoryPresetDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>[레이어, 스킨].</summary>
    public List<int[]> Entries { get; set; } = [];
}

/// <summary>내보내기 목록의 시트 줄 하나의 시트 설정 참조(공통, 부위 아틀라스 따로).</summary>
internal sealed class HistoryEntryRefsDto
{
    public HistorySheetRefsDto? Common { get; set; }
    public HistorySheetRefsDto? Parts { get; set; }
}

internal sealed class HistorySheetRefsDto
{
    public List<int>? ExcludedSkins { get; set; }
    public List<int>? Presets { get; set; }
    public List<int>? ExcludedLayers { get; set; }
}
