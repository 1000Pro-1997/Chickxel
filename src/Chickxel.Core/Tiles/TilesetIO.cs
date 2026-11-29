using System.Collections.Immutable;
using System.Drawing;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tiles;

/// <summary>
/// 타일셋 파일(<see cref="Tileset.FileExtension"/>) 읽기·쓰기. 형식은 ZIP: <c>tileset.json</c>(버전, 이름표, 이름, 칸 크기, 층, 타일 속성, 자동 타일 세트) +
/// <c>tiles/&lt;타일 Id&gt;.png</c>(타일 그림). 프로젝트(<c>.chickxel</c>)도 같은 내용을 <c>tilesets/&lt;이름표&gt;.chickxel-tileset</c>로 담는다.
/// </summary>
public static class TilesetIO
{
    public const int CurrentVersion = 1;

    /// <summary>2 = 1 + 타일의 층 안 그리는 차례(<c>floorRank</c>). 쓰는 타일이 있는 파일만 2로 써서, 모르는 옛 판이 땅 겹침 차례를 잃고 저장하지 않게 한다.</summary>
    public const int FloorRankVersion = 2;

    /// <summary>3 = 2 + 모서리 격자 자동 타일(<c>cornerTiles</c>·<c>cornerRank</c>·<c>cornerTarget</c>). 쓰는 세트가 있는 파일만 3으로 쓴다(모르는 옛 판은 칸 타일만 그려 모양이 깨지므로 열지 않게).</summary>
    public const int CornerVersion = 3;
    public const string JsonEntryName = "tileset.json";
    /// <summary>타일 그림 한 변 최대(px).</summary>
    public const int MaxTileImageSize = 4096;

    private sealed class TilesetDto
    {
        public int Version { get; set; }
        public string? Key { get; set; }
        public string? Name { get; set; }
        public int CellWidth { get; set; }
        public int CellHeight { get; set; }
        public List<FloorDto>? Floors { get; set; }
        public List<TileDto>? Tiles { get; set; }
        public List<AutoTileDto>? AutoTiles { get; set; }
        /// <summary>그리는 순서: 없으면 층 차례, <c>"position"</c>이면 위치(그리기 묶음·기준선).</summary>
        public string? Sort { get; set; }
    }

    private sealed class FloorDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    private sealed class TileDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public int Width { get; set; } = 1;
        public int Height { get; set; } = 1;
        public int[]? DrawOffset { get; set; }
        public int Floor { get; set; }
        public int[]? Palette { get; set; }
        /// <summary>움직이는 타일의 그림 수(2 이상일 때만, 그림은 tiles/&lt;Id&gt;_&lt;차례&gt;.png).</summary>
        public int? Frames { get; set; }
        public int? FrameMs { get; set; }
        /// <summary>그리기 묶음: 없으면 바닥, <c>"sorted"</c>·<c>"overhead"</c>.</summary>
        public string? DrawClass { get; set; }
        /// <summary>기준선(차지 칸 위 기준 px, 없으면 차지 칸 아래).</summary>
        public int? SortY { get; set; }
        /// <summary>층 안 그리는 차례(0이면 없음 - 큰 것이 나중, 한 층에 모은 땅의 원래 층 차례).</summary>
        public int? FloorRank { get; set; }
    }

    private sealed class AutoTileDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public int Floor { get; set; }
        public string? Group { get; set; }
        /// <summary>"뭐라도 있음" 조건이 볼 층 Id(없으면 모든 층).</summary>
        public List<int>? FilledFloors { get; set; }
        /// <summary>찍으면 그 칸을 비울 다른 층 Id(없으면 세트의 층만).</summary>
        public List<int>? ClearFloors { get; set; }
        public List<RuleDto>? Rules { get; set; }
        /// <summary>모서리 격자 그림 타일 Id(<see cref="AutoTileSet.CornerTiles"/> 차례, 없으면 칸 규칙 세트).</summary>
        public List<int>? CornerTiles { get; set; }
        public int? CornerRank { get; set; }
        public string? CornerTarget { get; set; }
        /// <summary>모서리 격자 상태 3 이웃 무리(<see cref="AutoTileSet.CornerPeer"/>).</summary>
        public string? CornerPeer { get; set; }
        /// <summary>모서리 그림 바꿔 쓰기(<see cref="AutoTileSet.CornerVariants"/>: 차례 → 다른 타일 Id). 이 판을 모르는 Chickxel은 무시하고 첫 그림만 그린다.</summary>
        public Dictionary<string, List<int>>? CornerVariants { get; set; }
    }

    private sealed class RuleDto
    {
        /// <summary>같은 무리가 있어야 하는 이웃 비트.</summary>
        public int Same { get; set; }
        /// <summary>같은 무리가 없어야 하는 이웃 비트.</summary>
        public int Other { get; set; }
        /// <summary>뭐라도 있어야 하는 이웃 비트(없으면 0).</summary>
        public int? Filled { get; set; }
        /// <summary>정한 무리(<see cref="TargetGroup"/>)가 있어야 하는 이웃 비트(없으면 0).</summary>
        public int? Target { get; set; }
        public string? TargetGroup { get; set; }
        public bool FlipX { get; set; }
        public bool FlipY { get; set; }
        public bool Rotate { get; set; }
        /// <summary>[타일 Id, 비중] 목록.</summary>
        public List<int[]>? Tiles { get; set; }
    }

    // ───────────── 쓰기 ─────────────

    private static string TileEntryName(int id, int frame = 0)
        => frame == 0 ? string.Create(CultureInfo.InvariantCulture, $"tiles/{id}.png") : string.Create(CultureInfo.InvariantCulture, $"tiles/{id}_{frame}.png");

    // 같은 타일셋은 같은 바이트가 되게(프로젝트 파일 안 사본·실행취소 기록 조각) ZIP 항목 시각을 고정한다.
    private static readonly DateTimeOffset FixedTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>파일에 쓴다(임시 파일에 쓴 뒤 바꿔치기).</summary>
    public static void Save(Tileset tileset, string path)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = full + ".chickxel-tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                Write(tileset, fs);
            FileReplace.Commit(temp, full);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>ZIP 내용을 스트림에 쓴다.</summary>
    public static void Write(Tileset tileset, Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        var dto = new TilesetDto
        {
            Version = tileset.HasCornerSets ? CornerVersion : tileset.Tiles.Any(t => t.FloorRank != 0) ? FloorRankVersion : CurrentVersion,
            Key = tileset.Key,
            Name = tileset.Name,
            CellWidth = tileset.CellWidth,
            CellHeight = tileset.CellHeight,
            Floors = tileset.Floors.Select(f => new FloorDto { Id = f.Id, Name = f.Name }).ToList(),
            Tiles = tileset.Tiles.Select(t => new TileDto
            {
                Id = t.Id,
                Name = t.Name.Length == 0 ? null : t.Name,
                Width = t.Width,
                Height = t.Height,
                DrawOffset = t.DrawOffset.IsEmpty ? null : [t.DrawOffset.X, t.DrawOffset.Y],
                Floor = t.Floor,
                Palette = [t.PaletteX, t.PaletteY],
                Frames = t.IsAnimated ? t.Frames.Length : null,
                FrameMs = t.IsAnimated ? t.FrameMs : null,
                DrawClass = t.DrawClass switch { TileDrawClass.Sorted => "sorted", TileDrawClass.Overhead => "overhead", _ => null },
                SortY = t.SortY,
                FloorRank = t.FloorRank == 0 ? null : t.FloorRank,
            }).ToList(),
            AutoTiles = tileset.AutoTiles.Length == 0 ? null : tileset.AutoTiles.Select(a => new AutoTileDto
            {
                Id = a.Id,
                Name = a.Name.Length == 0 ? null : a.Name,
                Floor = a.Floor,
                Group = a.Group.Length == 0 ? null : a.Group,
                FilledFloors = a.FilledFloors.IsDefaultOrEmpty ? null : [.. a.FilledFloors],
                ClearFloors = a.ClearFloors.IsDefaultOrEmpty ? null : [.. a.ClearFloors],
                Rules = a.Rules.Select(r => new RuleDto
                {
                    Same = r.Same,
                    Other = r.Other & ~r.Same,
                    Filled = (r.Filled & ~(r.Same | r.Other)) is var filled and not 0 ? filled : null,
                    Target = (r.Target & ~(r.Same | r.Other | r.Filled)) is var target and not 0 ? target : null,
                    TargetGroup = r.TargetGroup.Length == 0 ? null : r.TargetGroup,
                    FlipX = r.AllowFlipX,
                    FlipY = r.AllowFlipY,
                    Rotate = r.AllowRotate,
                    Tiles = r.Tiles.IsDefaultOrEmpty ? null : r.Tiles.Select(c => new[] { c.Tile, c.Weight }).ToList(),
                }).ToList(),
                CornerTiles = a.IsCorner ? [.. a.CornerTiles] : null,
                CornerRank = a.IsCorner && a.CornerRank != 0 ? a.CornerRank : null,
                CornerTarget = a.IsCorner && a.CornerTarget.Length > 0 ? a.CornerTarget : null,
                CornerPeer = a.IsCorner && a.CornerPeer.Length > 0 ? a.CornerPeer : null,
                CornerVariants = a.IsCorner && !a.CornerVariants.IsEmpty
                    ? a.CornerVariants.OrderBy(kv => kv.Key).ToDictionary(kv => kv.Key.ToString(CultureInfo.InvariantCulture), kv => kv.Value.ToList()) : null,
            }).ToList(),
            Sort = tileset.SortMode == TileSortMode.ByPosition ? "position" : null,
        };
        var json = JsonSerializer.Serialize(dto, ProjectIO.Options);
        var entry = zip.CreateEntry(JsonEntryName, CompressionLevel.Optimal);
        entry.LastWriteTime = FixedTime;
        using (var w = new StreamWriter(entry.Open(), new System.Text.UTF8Encoding(false)))
            w.Write(json);
        foreach (var t in tileset.Tiles)
            for (int f = 0; f < t.FrameCount; f++)
            {
                // PNG는 이미 압축되어 있으므로 ZIP 압축은 하지 않는다.
                var png = zip.CreateEntry(TileEntryName(t.Id, f), CompressionLevel.NoCompression);
                png.LastWriteTime = FixedTime;
                using var s = png.Open();
                PngIO.Save(t.FrameImage(f), s);
            }
    }

    /// <summary>바이트로(프로젝트 안에 담을 때).</summary>
    public static byte[] ToBytes(Tileset tileset)
    {
        using var ms = new MemoryStream();
        Write(tileset, ms);
        return ms.ToArray();
    }

    // ───────────── 읽기 ─────────────

    /// <summary>파일에서 읽는다(<see cref="Tileset.SourcePath"/> = 그 파일). 이름표가 없으면 새로 만든다.</summary>
    public static Tileset Load(string path)
    {
        var full = Path.GetFullPath(path);
        using var fs = File.OpenRead(full);
        return Read(fs) with { SourcePath = full };
    }

    /// <summary>ZIP 스트림에서 읽는다(<see cref="Tileset.SourcePath"/>는 비움). 형식이 틀리면 <see cref="InvalidDataException"/>.</summary>
    public static Tileset Read(Stream stream)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(DomainStrings.Tile_FileInvalid, ex);
        }
        using (zip)
        {
            var jsonEntry = zip.GetEntry(JsonEntryName) ?? throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
            TilesetDto dto;
            try
            {
                using var r = new StreamReader(jsonEntry.Open());
                dto = JsonSerializer.Deserialize<TilesetDto>(r.ReadToEnd(), ProjectIO.Options) ?? throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(DomainStrings.Tile_FileInvalid, ex);
            }
            if (dto.Version > CornerVersion) throw new InvalidDataException(DomainStrings.Tile_FileTooNew);
            return FromDto(dto, (id, frame) =>
            {
                var e = zip.GetEntry(TileEntryName(id, frame)) ?? throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
                using var s = e.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                ms.Position = 0;
                return PngIO.Load(ms);
            });
        }
    }

    /// <summary>바이트에서(프로젝트 안에 담긴 것).</summary>
    public static Tileset FromBytes(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes, writable: false);
        return Read(ms);
    }

    private static Tileset FromDto(TilesetDto dto, Func<int, int, PixelImage> image)
    {
        try
        {
            Tileset.ValidateCell(dto.CellWidth, dto.CellHeight);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
        var floors = (dto.Floors ?? []).Select(f => new TileFloor(f.Id, f.Name ?? "")).ToList();
        if (floors.Select(f => f.Id).Distinct().Count() != floors.Count) throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
        var tiles = new List<TileDef>();
        var ids = new HashSet<int>();
        foreach (var t in dto.Tiles ?? [])
        {
            if (t.Id < 1 || !ids.Add(t.Id) || t.Width < 1 || t.Height < 1 || t.Width > Tileset.MaxFootprint || t.Height > Tileset.MaxFootprint)
                throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
            var img = image(t.Id, 0);
            if (img.Width > MaxTileImageSize || img.Height > MaxTileImageSize) throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
            int frames = t.Frames ?? 1;
            if (frames < 1 || frames > TileDef.MaxFrames) throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
            var frameImages = new List<PixelImage> { img };
            for (int f = 1; f < frames; f++)
            {
                var fi = image(t.Id, f);
                if (fi.Width != img.Width || fi.Height != img.Height) throw new InvalidDataException(DomainStrings.Tile_FileInvalid);
                frameImages.Add(fi);
            }
            tiles.Add(new TileDef
            {
                Id = t.Id,
                Name = t.Name ?? "",
                Image = img,
                Width = t.Width,
                Height = t.Height,
                DrawOffset = t.DrawOffset is [var dx, var dy] ? new Point(dx, dy) : Point.Empty,
                Floor = t.Floor,
                PaletteX = t.Palette is [var px, _] ? px : 0,
                PaletteY = t.Palette is [_, var py] ? py : 0,
                Frames = frames > 1 ? [.. frameImages] : [],
                FrameMs = Math.Max(TileDef.MinFrameMs, t.FrameMs ?? TileDef.DefaultFrameMs),
                DrawClass = t.DrawClass switch { "sorted" => TileDrawClass.Sorted, "overhead" => TileDrawClass.Overhead, _ => TileDrawClass.Ground },
                SortY = t.SortY,
                FloorRank = t.FloorRank ?? 0,
            });
        }
        var autoTiles = (dto.AutoTiles ?? []).Select(a => new AutoTileSet
        {
            Id = a.Id,
            Name = a.Name ?? "",
            Floor = a.Floor,
            Group = a.Group?.Trim() ?? "",
            FilledFloors = a.FilledFloors is { Count: > 0 } ff ? [.. ff.Distinct()] : [],
            ClearFloors = a.ClearFloors is { Count: > 0 } cf ? [.. cf.Distinct()] : [],
            Rules = [.. (a.Rules ?? []).Select(r => new AutoTileRule
            {
                Same = (byte)r.Same,
                Other = (byte)(r.Other & ~r.Same),
                Filled = (byte)((r.Filled ?? 0) & ~(r.Same | r.Other)),
                Target = (byte)((r.Target ?? 0) & ~(r.Same | r.Other | (r.Filled ?? 0))),
                TargetGroup = r.TargetGroup?.Trim() ?? "",
                AllowFlipX = r.FlipX,
                AllowFlipY = r.FlipY,
                AllowRotate = r.Rotate,
                Tiles = [.. (r.Tiles ?? []).Where(c => c is { Length: >= 1 } && c[0] > 0).Select(c => new AutoTileChoice(c[0], c.Length > 1 ? Math.Max(1, c[1]) : 1))],
            })],
            // 모서리 칸 상태 수의 4제곱이 아니면 칸 규칙 세트로 읽는다
            CornerTiles = a.CornerTiles is { } ct && ct.Count == (int)Math.Pow(AutoTileSet.CornerBaseOf(a.CornerTarget, a.CornerPeer), 4) ? [.. ct] : [],
            CornerRank = a.CornerRank ?? 0,
            CornerTarget = a.CornerTarget?.Trim() ?? "",
            CornerPeer = a.CornerPeer?.Trim() ?? "",
            CornerVariants = ReadCornerVariants(a),
        }).ToList();
        return new Tileset
        {
            Key = string.IsNullOrWhiteSpace(dto.Key) ? Tileset.NewKey() : dto.Key,
            Name = dto.Name ?? "",
            CellWidth = dto.CellWidth,
            CellHeight = dto.CellHeight,
            Floors = [.. floors],
            Tiles = [.. tiles],
            AutoTiles = [.. autoTiles],
            SortMode = dto.Sort == "position" ? TileSortMode.ByPosition : TileSortMode.ByFloor,
        };
    }

    /// <summary>모서리 그림 바꿔 쓰기: 올바른 차례(모서리 표 안)의 0보다 큰 Id만. 모서리 표가 없거나 잘못되면 없음.</summary>
    private static ImmutableDictionary<int, ImmutableArray<int>> ReadCornerVariants(AutoTileDto a)
    {
        int count = (int)Math.Pow(AutoTileSet.CornerBaseOf(a.CornerTarget, a.CornerPeer), 4);
        if (a.CornerVariants is null || a.CornerTiles?.Count != count) return ImmutableDictionary<int, ImmutableArray<int>>.Empty;
        var b = ImmutableDictionary.CreateBuilder<int, ImmutableArray<int>>();
        foreach (var (key, ids) in a.CornerVariants)
            if (int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < count && ids?.Where(t => t > 0).ToImmutableArray() is { Length: > 0 } list)
                b[index] = list;
        return b.ToImmutable();
    }
}
