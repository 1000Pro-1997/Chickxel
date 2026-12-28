using System.Drawing;
using System.Text.Json.Nodes;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// project.json 형식(쓰는 판과 읽는 예전 판 공통). 예전 판에만 있는 형식은 ProjectIO.Legacy.cs.
public static partial class ProjectIO
{
    // ───────────── JSON 형식 ─────────────

    /// <summary>파일의 레이어 종류. <see cref="Group"/>은 버전 6 이하 전용(읽을 때 빈 부모 레이어로 바꿈).</summary>
    private enum FileLayerKind
    {
        Normal,
        Group,
        Part,
        Tilemap,
    }

    private sealed class ProjectDto
    {
        public int Version { get; set; } = CurrentVersion;
        /// <summary>버전 1 전용(쓰지 않음).</summary>
        public V1Kind? Kind { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>버전 1 아틀라스 전용: 가져온 원래 시트 크기.</summary>
        public int? AtlasSourceWidth { get; set; }
        public int? AtlasSourceHeight { get; set; }
        /// <summary>버전 1 아틀라스 전용: 스프라이트.</summary>
        public List<SpriteDto>? Sprites { get; set; }
        public List<LayerDto>? Layers { get; set; }
        public List<FrameDto>? Frames { get; set; }
        public List<TagDto>? Tags { get; set; }
        public UnityDto? Unity { get; set; }
        public ExportDto? Export { get; set; }
        /// <summary>마지막으로 내보낸 결과 파일(없으면 기록 없음 — 예전 파일).</summary>
        public ExportRecordDto? Exported { get; set; }
        /// <summary>스킨 프리셋(없으면 없음, 버전 7부터).</summary>
        public List<SkinPresetDto>? Presets { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 착장 프리셋.</summary>
        public List<OutfitDto>? Outfits { get; set; }
        /// <summary>스크립트 표: 원문 해시 → 원문(스크립트 효과가 쓰는 것만, 없으면 스크립트 효과 없음).</summary>
        public SortedDictionary<string, string>? Scripts { get; set; }
        /// <summary>스크립트 원문이 온 상점 패키지: 원문 해시 → 패키지 ID(상점에서 받은 효과만, 없으면 없음).</summary>
        public SortedDictionary<string, string>? ScriptStores { get; set; }
        /// <summary>
        /// 링크된 셀(같은 그림을 같이 쓰는 셀, 없으면 링크 없음 — 예전 파일): [레이어, 프레임, 같이 쓰는 앞 프레임(, 스킨 번호 — 첫 스킨이면 생략)].
        /// 링크된 셀도 PNG를 따로 써서 이 표를 모르는 예전 판은 저마다의 셀로 읽는다.
        /// </summary>
        public List<int[]>? CelLinks { get; set; }
        /// <summary>링크 묶음 색(없으면 행에서 쓰지 않은 색 차례로 보임): [레이어, 묶음의 첫 프레임, 색 번호(<see cref="SpriteProject.LinkColorNames"/>)(, 스킨 번호)].</summary>
        public List<int[]>? CelLinkColors { get; set; }
        /// <summary>캔버스 피벗의 대표 레이어 번호(없으면 캔버스 자신의 피벗, 버전 5부터).</summary>
        public int? PivotLayer { get; set; }
        /// <summary>
        /// 타일맵 레이어가 쓰는 타일셋(버전 6부터): 이름표와 타일셋 파일 경로(프로젝트 파일 기준 상대 경로, 안 되면 전체 경로 — 이 컴퓨터의 열쇠로 암호화).
        /// 내용은 <c>tilesets/&lt;이름표&gt;.chickxel-tileset</c>.
        /// </summary>
        public List<TilesetRefDto>? Tilesets { get; set; }
        /// <summary>색 모드("Indexed", 없으면 RGB — <see cref="ReadIndexed"/>). 없어도 되는 값이라 파일 버전은 그대로다.</summary>
        public string? ColorMode { get; set; }
        /// <summary>문서 팔레트("#RRGGBB" 목록, 없으면 빈 팔레트).</summary>
        public List<string>? Palette { get; set; }
        /// <summary>영역(히트박스·액션 포인트·이름 붙인 영역, 없으면 없음 — 모르는 예전 판은 읽지 않고 버림).</summary>
        public List<RegionDto>? Regions { get; set; }
    }

    private sealed class TilesetRefDto
    {
        public string Key { get; set; } = "";
        public string? Path { get; set; }
    }

    /// <summary>스킨 프리셋: 이름, 레이어마다 입힐 스킨(레이어 번호, 그 레이어의 스킨 번호).</summary>
    private sealed class SkinPresetDto
    {
        public string? Name { get; set; }
        public List<SkinRefDto>? Entries { get; set; }
    }

    /// <summary>(레이어 번호, 그 레이어의 스킨 번호). 버전 6 이하: 스킨 번호는 그룹(부위면 그 그룹)의 스킨 번호.</summary>
    internal sealed class SkinRefDto
    {
        public int Layer { get; set; } = -1;
        public int Skin { get; set; } = -1;
    }

    /// <summary>내보내기 기록: 기록한 프로젝트 파일 이름과 그 파일 기준 상대 경로(<c>/</c> 구분).</summary>
    private sealed class ExportRecordDto
    {
        public string Owner { get; set; } = "";
        public List<string>? Files { get; set; }
    }

    private sealed class LayerDto
    {
        public string Name { get; set; } = "";
        public bool Visible { get; set; } = true;
        public bool Locked { get; set; }
        public int Opacity { get; set; } = 255;
        /// <summary>블렌드 모드(없으면 보통 — 버전 9부터).</summary>
        public LayerBlendMode? Blend { get; set; }
        /// <summary>아래 레이어에 클리핑(없으면 끔 — 버전 9부터).</summary>
        public bool? Clip { get; set; }
        /// <summary>마스크 레이어(없으면 끔 — 버전 9부터).</summary>
        public bool? Mask { get; set; }
        /// <summary>null = 일반.</summary>
        public FileLayerKind? Kind { get; set; }
        /// <summary>부모 레이어 번호(자리 있는 레이어, 없으면 최상위). 버전 6 이하: 부위의 그룹 번호.</summary>
        public int? Parent { get; set; }
        /// <summary>타임라인에서 자식 줄을 접음(버전 6 이하: 그룹만).</summary>
        public bool? Collapsed { get; set; }
        /// <summary>타임라인에서 효과 줄을 접음.</summary>
        public bool? EffectsCollapsed { get; set; }
        public int? PartWidth { get; set; }
        public int? PartHeight { get; set; }
        public int? PartX { get; set; }
        public int? PartY { get; set; }
        /// <summary>레이어 피벗(자리 있는 레이어는 자기 셀 기준, 그 밖에는 캔버스 기준 — 버전 5부터 모든 레이어).</summary>
        public PivotDto? Pivot { get; set; }
        /// <summary>버전 4 이하 전용(쓰지 않음): 부위 피벗.</summary>
        public PivotDto? PartPivot { get; set; }
        /// <summary>자리 있는 레이어 테두리 [왼쪽, 위, 오른쪽, 아래].</summary>
        public int[]? PartBorder { get; set; }
        /// <summary>자리 있는 레이어의 가져온 원래 칸 [x, y, w, h](왼쪽 위 원점).</summary>
        public int[]? PartSource { get; set; }
        /// <summary>
        /// 스킨 이름(순서대로, 첫 스킨 = 기본 — 버전 7부터 일반·자리 있는 레이어마다). 버전 6 이하: 그룹의 스킨(전체 스킨 + 부위 전용 스킨), 없으면 "기본" 하나.
        /// </summary>
        public List<string>? Skins { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 그룹 스킨마다 부위 전용 스킨의 주인 부위 번호(−1 = 전체 스킨). 없으면 모두 전체 스킨.</summary>
        public List<int>? SkinOwners { get; set; }
        /// <summary>지금 스킨(<see cref="Skins"/> 번호, 없으면 0). 버전 6 이하: 그룹의 지금 스킨.</summary>
        public int? ActiveSkin { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 부위가 그룹 스킨 대신 보일 스킨 번호(재정의, 없으면 그룹을 따름).</summary>
        public int? Skin { get; set; }
        /// <summary>레이어 효과(적용 순서대로, 대상은 효과의 <c>includeChildren</c>). 없으면 효과 없음.</summary>
        public List<JsonObject?>? Effects { get; set; }
        /// <summary>자리 있는 레이어: 자식 자동 배치 설정. 없으면 끔(버전 6 이하: 그룹만).</summary>
        public GroupLayoutDto? AutoLayout { get; set; }
        /// <summary>타일맵 레이어: 쓰는 타일셋 이름표들(자리 차례, 첫 것이 칸 크기·층을 정함 — 맵은 <c>tilemaps/L{레이어}.bin</c>, 버전 6부터).</summary>
        public List<string>? TilesetKeys { get; set; }
        /// <summary>타일맵 레이어: 격자 원점 [X, Y](없으면 0, 0).</summary>
        public int[]? TileOrigin { get; set; }
        /// <summary>타일맵 레이어: 숨긴 층·잠근 층 Id(없으면 없음).</summary>
        public int[]? TileHidden { get; set; }
        public int[]? TileLocked { get; set; }
        /// <summary>타일맵 레이어: 1px 칸을 자유 배치 앵커로 사용(없으면 일반 타일맵).</summary>
        public bool? TileFreePlacement { get; set; }
        /// <summary>타일맵 레이어: 픽셀 앵커 층 Id들(없으면 모든 층이 격자, FreePlacement가 켜져 있으면 모든 층이 픽셀).</summary>
        public int[]? TileFreeFloors { get; set; }
        /// <summary>사용자 데이터(게임 코드가 읽을 글, 없으면 없음).</summary>
        public string? UserData { get; set; }
    }

    /// <summary>그룹 자동 배치(<see cref="GroupLayout"/>). 없는 값은 기본값.</summary>
    internal sealed class GroupLayoutDto
    {
        public GroupLayoutDirection Direction { get; set; } = GroupLayoutDirection.Row;
        public int? Columns { get; set; }
        public LayoutAlign Align { get; set; } = LayoutAlign.Center;
        public LayoutDistribution Distribution { get; set; } = LayoutDistribution.Center;
        public int Gap { get; set; } = 1;
        public int Margin { get; set; }
        public GroupLayoutOrder Order { get; set; } = GroupLayoutOrder.TopFirst;
        public bool IncludeHidden { get; set; } = true;
        /// <summary>배치 영역 [x, y, w, h]. 없으면 캔버스 전체.</summary>
        public int[]? Area { get; set; }

        public static GroupLayoutDto From(GroupLayout l) => new()
        {
            Direction = l.Direction,
            Columns = l.Direction == GroupLayoutDirection.Grid ? l.Columns : null,
            Align = l.Align,
            Distribution = l.Distribution,
            Gap = l.Gap,
            Margin = l.Margin,
            Order = l.Order,
            IncludeHidden = l.IncludeHidden,
            Area = l.Area is { } a ? [a.X, a.Y, a.Width, a.Height] : null,
        };

        public GroupLayout ToLayout() => new GroupLayout
        {
            Direction = Direction,
            Columns = Columns ?? 2,
            Align = Align,
            Distribution = Distribution,
            Gap = Gap,
            Margin = Margin,
            Order = Order,
            IncludeHidden = IncludeHidden,
            Area = Area is { Length: >= 4 } a ? new Rectangle(a[0], a[1], a[2], a[3]) : null,
        }.Normalized();
    }

    /// <summary>색 설정의 그라데이션 저장 형식(기존 단색 속성은 그대로 유지).</summary>
    internal sealed class ColorGradientDto
    {
        public int Angle { get; set; }
        public string? Shape { get; set; }
        public bool Animated { get; set; }
        public bool Reverse { get; set; }
        public int Cycles { get; set; } = 1;
        public string? Interpolation { get; set; }
        public string? Dither { get; set; }
        public string? ColorSpace { get; set; }
        public ColorStopDto[]? Stops { get; set; }
        public AlphaStopDto[]? AlphaStops { get; set; }
        public bool StraightRgba { get; set; }
        /// <summary>Animated speed curve; null = linear.</summary>
        public string? Easing { get; set; }
        /// <summary>Animated forward-and-back; null = restart each cycle.</summary>
        public bool? PingPong { get; set; }

        public static ColorGradientDto From(EffectColorGradient gradient) => new()
        {
            Angle = gradient.Angle,
            Shape = gradient.Shape.ToString(),
            Animated = gradient.Animated,
            Reverse = gradient.Reverse,
            Cycles = gradient.Cycles,
            Interpolation = gradient.Interpolation.ToString(),
            Dither = gradient.Dither.ToString(),
            ColorSpace = gradient.ColorSpace.ToString(),
            StraightRgba = gradient.StraightRgba,
            Easing = gradient.Easing == EffectEasing.Linear ? null : gradient.Easing.ToString(),
            PingPong = gradient.PingPong ? true : null,
            Stops = gradient.Stops.Select(s => new ColorStopDto { Position = s.Position, Color = s.Color.ToHex() }).ToArray(),
            AlphaStops = gradient.AlphaStops.Select(s => new AlphaStopDto { Position = s.Position, Alpha = s.Alpha }).ToArray(),
        };

        public EffectColorGradient ToGradient() => new()
        {
            Angle = Angle,
            Shape = Enum.TryParse<EffectGradientShape>(Shape, true, out var shape) && Enum.IsDefined(shape)
                ? shape : EffectGradientShape.Linear,
            Animated = Animated,
            Reverse = Reverse,
            Cycles = Math.Clamp(Cycles, 1, 16),
            Interpolation = Enum.TryParse<Chickxel.Core.Edit.GradientInterpolation>(Interpolation, true, out var mode) && Enum.IsDefined(mode)
                ? mode : Chickxel.Core.Edit.GradientInterpolation.Smooth,
            Dither = Enum.TryParse<Chickxel.Core.Edit.GradientDither>(Dither, true, out var dither) && Enum.IsDefined(dither)
                ? dither : Chickxel.Core.Edit.GradientDither.None,
            ColorSpace = Enum.TryParse<GradientColorSpace>(ColorSpace, true, out var colorSpace) && Enum.IsDefined(colorSpace)
                ? colorSpace : GradientColorSpace.Rgb,
            StraightRgba = StraightRgba,
            Easing = Enum.TryParse<EffectEasing>(Easing, true, out var easing) && Enum.IsDefined(easing)
                ? easing : EffectEasing.Linear,
            PingPong = PingPong ?? false,
            Stops = Stops?.Where(s => s is not null && Color32.TryParseHex(s.Color, out _))
                .Select(s => new Chickxel.Core.Edit.GradientStop(s.Position, Color32.TryParseHex(s.Color, out var c) ? c : Color32.White)).ToArray()
                ?? [],
            AlphaStops = AlphaStops?.Where(s => s is not null).Select(s => new Chickxel.Core.Edit.GradientAlphaStop(s.Position, s.Alpha)).ToArray() ?? [],
        };
    }

    internal sealed class ColorStopDto
    {
        public double Position { get; set; }
        public string? Color { get; set; }
    }

    internal sealed class AlphaStopDto
    {
        public double Position { get; set; }
        public byte Alpha { get; set; }
    }

    private sealed class FrameDto
    {
        public int DurationMs { get; set; } = Frame.DefaultDurationMs;
        public PivotDto? Pivot { get; set; }
        public string? Name { get; set; }
        /// <summary>레이어마다 이 프레임만의 피벗(레이어 번호, 없으면 null, 버전 5부터).</summary>
        public List<FrameLayerPivotDto>? LayerPivots { get; set; }
        /// <summary>버전 4 이하 전용(쓰지 않음): 부위마다 이 프레임만의 피벗.</summary>
        public List<FrameLayerPivotDto>? PartPivots { get; set; }
        /// <summary>부위마다 이 프레임에서 기준 위치에서 옮긴 거리(레이어 번호, 없으면 null).</summary>
        public List<FramePartShiftDto>? PartShifts { get; set; }
        /// <summary>3D 오브젝트 레이어마다 이 프레임의 변형(레이어 번호, 없으면 null).</summary>
        public List<ModelPoseDto>? ModelPoses { get; set; }
    }

    private sealed class FrameLayerPivotDto
    {
        public int Layer { get; set; }
        public PivotDto? Pivot { get; set; }
    }

    private sealed class FramePartShiftDto
    {
        public int Layer { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    private static List<T>? NullIfEmptyList<T>(List<T> list) => list.Count == 0 ? null : list;

    private sealed class TagDto
    {
        public string Name { get; set; } = "";
        public int From { get; set; }
        public int To { get; set; }
        public TagDirection Direction { get; set; } = TagDirection.Forward;
        public bool Loop { get; set; } = true;
        public string? Color { get; set; }
        /// <summary>사용자 데이터(게임 코드가 읽을 글, 없으면 없음).</summary>
        public string? UserData { get; set; }
    }

    internal sealed class UnityDto
    {
        public SpriteMode SpriteMode { get; set; } = SpriteMode.Multiple;
        public float PixelsPerUnit { get; set; } = SpriteSettings.DefaultPixelsPerUnit;
        public PivotDto? DefaultPivot { get; set; }
        /// <summary>Single 모드 테두리 [왼쪽, 위, 오른쪽, 아래].</summary>
        public int[]? Border { get; set; }
        public bool FullRect { get; set; } = true;
        public bool Readable { get; set; }
        /// <summary>Unity 텍스처 가져오기 설정(없으면 기본값 — 예전 파일).</summary>
        public TextureDto? Texture { get; set; }

        public static UnityDto From(SpriteSettings s) => new()
        {
            SpriteMode = s.Mode,
            PixelsPerUnit = s.PixelsPerUnit,
            DefaultPivot = PivotDto.From(s.DefaultPivot),
            Border = s.Border.IsNone ? null : [s.Border.Left, s.Border.Top, s.Border.Right, s.Border.Bottom],
            FullRect = s.FullRectMesh,
            Readable = s.Readable,
            Texture = TextureDto.From(s),
        };

        public void ApplyTo(SpriteSettings s)
        {
            s.Mode = SpriteMode;
            s.PixelsPerUnit = PixelsPerUnit;
            s.DefaultPivot = DefaultPivot?.ToPivot() ?? Pivot.Center;
            s.Border = Border is { Length: >= 4 } b ? new SpriteBorder(b[0], b[1], b[2], b[3]) : SpriteBorder.None;
            s.FullRectMesh = FullRect;
            s.Readable = Readable;
            Texture?.ApplyTo(s);
        }
    }

    /// <summary>Unity 인스펙터 항목(Extrude·Physics·Advanced·Wrap/Filter·Default 플랫폼).</summary>
    internal sealed class TextureDto
    {
        public int ExtrudeEdges { get; set; } = 1;
        public bool GeneratePhysicsShape { get; set; } = true;
        public bool SRgb { get; set; } = true;
        public SpriteAlphaSource AlphaSource { get; set; } = SpriteAlphaSource.InputTextureAlpha;
        public bool AlphaIsTransparency { get; set; } = true;
        public bool GenerateMipMaps { get; set; }
        public TextureWrap WrapMode { get; set; } = TextureWrap.Clamp;
        public TextureFilter FilterMode { get; set; } = TextureFilter.Point;
        public int AnisoLevel { get; set; } = 1;
        public int MaxTextureSize { get; set; }
        public TextureResize ResizeAlgorithm { get; set; } = TextureResize.Mitchell;
        public TextureFormatChoice Format { get; set; } = TextureFormatChoice.Automatic;
        public TextureCompressionChoice Compression { get; set; } = TextureCompressionChoice.None;
        public bool CrunchCompression { get; set; }
        public int CompressionQuality { get; set; } = 50;

        public static TextureDto From(SpriteSettings s) => new()
        {
            ExtrudeEdges = s.ExtrudeEdges, GeneratePhysicsShape = s.GeneratePhysicsShape, SRgb = s.SRgb, AlphaSource = s.AlphaSource,
            AlphaIsTransparency = s.AlphaIsTransparency, GenerateMipMaps = s.GenerateMipMaps, WrapMode = s.WrapMode, FilterMode = s.FilterMode,
            AnisoLevel = s.AnisoLevel, MaxTextureSize = s.MaxTextureSize, ResizeAlgorithm = s.ResizeAlgorithm, Format = s.Format,
            Compression = s.Compression, CrunchCompression = s.CrunchCompression, CompressionQuality = s.CompressionQuality,
        };

        public void ApplyTo(SpriteSettings s)
        {
            s.ExtrudeEdges = ExtrudeEdges;
            s.GeneratePhysicsShape = GeneratePhysicsShape;
            s.SRgb = SRgb;
            s.AlphaSource = Enum.IsDefined(AlphaSource) ? AlphaSource : SpriteAlphaSource.InputTextureAlpha;
            s.AlphaIsTransparency = AlphaIsTransparency;
            s.GenerateMipMaps = GenerateMipMaps;
            s.WrapMode = Enum.IsDefined(WrapMode) ? WrapMode : TextureWrap.Clamp;
            s.FilterMode = Enum.IsDefined(FilterMode) ? FilterMode : TextureFilter.Point;
            s.AnisoLevel = AnisoLevel;
            s.MaxTextureSize = MaxTextureSize;
            s.ResizeAlgorithm = Enum.IsDefined(ResizeAlgorithm) ? ResizeAlgorithm : TextureResize.Mitchell;
            s.Format = Enum.IsDefined(Format) ? Format : TextureFormatChoice.Automatic;
            s.Compression = Enum.IsDefined(Compression) ? Compression : TextureCompressionChoice.None;
            s.CrunchCompression = CrunchCompression;
            s.CompressionQuality = CompressionQuality;
        }
    }

    /// <summary>내보내기 목록의 애니메이션 줄(<see cref="AnimationExport"/>). 경로는 이 설치의 열쇠로 암호화, 이름은 다른 컴퓨터에서 열 때 쓸 파일·폴더 이름.</summary>
    /// <summary>내보내기 목록 한 줄: 이미지 시트(그 시트 설정, 안의 목록은 비움) 또는 애니메이션.</summary>
    internal sealed class ExportEntryDto
    {
        public ExportDto? Sheet { get; set; }
        public AnimationExportDto? Animation { get; set; }
    }

    internal sealed class AnimationExportDto
    {
        public AnimationExportFormat Format { get; set; }
        public string? Path { get; set; }
        public string? Name { get; set; }
        public string? Tag { get; set; }
        public int Scale { get; set; } = 1;
        public int Plays { get; set; }
        public string? Background { get; set; }
        public GifTimingMode TimingMode { get; set; }
        public double Speed { get; set; } = 1;
        public int Fps { get; set; } = GifTiming.DefaultFps;
        public bool OnSave { get; set; }
        /// <summary>프레임마다 PNG를 인덱스 PNG로 쓰기(없으면 켜짐 — 끈 것만 적음).</summary>
        public bool? IndexedPng { get; set; }
    }

    internal sealed class ExportDto
    {
        public bool OnSave { get; set; } = true;
        public string? Folder { get; set; }
        public string? FileName { get; set; }
        public bool ExportFrames { get; set; } = true;
        public bool ExportParts { get; set; } = true;
        public ExportImageFormat ImageFormat { get; set; } = ExportImageFormat.Png;
        public int JpegQuality { get; set; } = 90;
        /// <summary>색 바꾸기용 흰색 명암으로 내보내기(없으면 꺼짐).</summary>
        public bool? TintBase { get; set; }
        /// <summary>인덱스 색 모드 문서의 PNG 시트를 인덱스 PNG로 쓰기(없으면 켜짐 — 끈 것만 적음).</summary>
        public bool? IndexedPng { get; set; }
        public string? PartsFileName { get; set; }
        public int SingleFrame { get; set; }
        /// <summary>예전 Unity .meta 설정(null = 자동). 새 파일은 <see cref="Engine"/>을 쓰고 이 값은 예전 버전이 읽도록 Unity면 true, 아니면 false.</summary>
        public bool? WriteMeta { get; set; }
        /// <summary>게임 엔진(없으면 예전 파일 — <see cref="WriteMeta"/>로 정함).</summary>
        public ExportEngine? Engine { get; set; }
        /// <summary>Godot 씬(.tscn) 같이 쓰기(없으면 꺼짐).</summary>
        public bool? GodotScene { get; set; }
        /// <summary>타일맵 내보내기(없으면 꺼짐 — <see cref="TileExportDto"/>).</summary>
        public TileExportDto? Tiles { get; set; }
        /// <summary>Sprite Library(.spriteLib) 같이 쓰기(없으면 꺼짐).</summary>
        public bool? SpriteLibrary { get; set; }
        /// <summary>Unity 프리팹 같이 쓰기(없으면 꺼짐).</summary>
        public bool? Prefab { get; set; }
        /// <summary>Unity 애니메이션 클립·Animator Controller 같이 쓰기(없으면 꺼짐).</summary>
        public bool? Animations { get; set; }
        /// <summary>내보내기 목록의 나머지 줄(이미지 시트 또는 GIF·APNG·프레임마다 PNG). 없으면 없음.</summary>
        public List<ExportEntryDto>? Entries { get; set; }
        public bool KeepImportedRects { get; set; } = true;
        /// <summary>두 결과가 같이 쓰는 시트 설정(없으면 예전 형식 — 아래 읽기 전용 값들에서 옮김).</summary>
        public SheetDto? Sheet { get; set; }
        /// <summary>부위 아틀라스만 다른 시트 설정(없으면 공통).</summary>
        public SheetDto? PartsSheet { get; set; }

        // ── 예전 형식(읽기 전용, 쓰지 않음) ──
        /// <summary>예전 프레임 시트 배치("Columns" / "RowPerTag").</summary>
        public string? Layout { get; set; }
        /// <summary>예전 파일의 프레임 시트 열 수(0 = 한 줄).</summary>
        public int? Columns { get; set; }
        public SheetGrid? FrameGrid { get; set; }
        public int? FrameGridCount { get; set; }
        public bool? SplitFrames { get; set; }
        public int? Spacing { get; set; }
        public bool? Trim { get; set; }
        public int? AtlasMaxWidth { get; set; }
        public bool? AtlasPowerOfTwo { get; set; }
        public AtlasPackOrder? AtlasOrder { get; set; }
        /// <summary>예전 부위 아틀라스 배치("Packed" / "RowPerPart" / "RowPerFrame" / "RowPerPartTag").</summary>
        public string? PartsLayout { get; set; }
        public SheetGrid? PartsGrid { get; set; }
        public int? PartsGridCount { get; set; }
        public bool? SplitParts { get; set; }
        public bool? SplitSkins { get; set; }
        public bool? FrameCurrentOutfit { get; set; }
        /// <summary>예전 프레임 시트 착장(<c>outfits</c> 번호).</summary>
        public List<int>? FrameOutfits { get; set; }
        public List<int>? FrameExcludedLayers { get; set; }
        /// <summary>예전 부위 아틀라스에서 뺄 스킨(그룹 번호, 그룹 스킨 번호).</summary>
        public List<SkinRefDto>? ExcludedSkins { get; set; }
        public SpriteNaming? PartsNaming { get; set; }

        /// <param name="p">시트 설정의 스킨·레이어·스킨 프리셋을 파일 안 번호로 적을 프로젝트. null이면 적지 않는다(실행취소 기록은 따로 적음).</param>
        public static ExportDto From(ExportSettings x, SpriteProject? p) => new()
        {
            OnSave = x.ExportOnSave,
            Folder = x.Folder,
            FileName = x.FileName,
            ExportFrames = x.ExportFrames,
            ExportParts = x.ExportParts,
            PartsFileName = x.PartsFileName,
            ImageFormat = x.ImageFormat,
            JpegQuality = x.JpegQuality,
            TintBase = x.TintBase ? true : null,
            IndexedPng = x.IndexedPng ? null : false,
            SingleFrame = x.SingleFrameIndex,
            WriteMeta = x.Engine == ExportEngine.Unity,
            Engine = TileExportDto.FileEngine(x.Engine),
            GodotScene = x.GodotScene ? true : null,
            Tiles = TileExportDto.From(x),
            SpriteLibrary = x.WriteSpriteLibrary ? true : null,
            Prefab = x.WritePrefab ? true : null,
            Animations = x.WriteAnimations ? true : null,
            Entries = x.Entries.Count == 0 ? null : x.Entries.Select(entry => entry.Sheet is { } sheet
                ? new ExportEntryDto { Sheet = From(sheet, p) }
                : new ExportEntryDto { Animation = entry.Animation is not { } a ? null : new AnimationExportDto
            {
                Format = a.Format,
                Path = a.Path,
                Name = System.IO.Path.GetFileName(a.Path.TrimEnd('/', '\\')),
                Tag = a.TagName,
                Scale = a.Scale,
                Plays = a.PlayCount,
                Background = a.Background?.ToHex(),
                TimingMode = a.Timing.Mode,
                Speed = a.Timing.Speed,
                Fps = a.Timing.Fps,
                OnSave = a.OnSave,
                IndexedPng = a.IndexedPng ? null : false,
            } }).ToList(),
            KeepImportedRects = x.KeepImportedRects,
            Sheet = SheetDto.From(p, x.Common),
            PartsSheet = x.PartsOverride is { } po ? SheetDto.From(p, po) : null,
        };
    }

    /// <summary>시트 설정 한 벌(<see cref="SheetOptions"/>). 스킨·레이어·스킨 프리셋은 파일 안 번호.</summary>
    internal sealed class SheetDto
    {
        public SheetLayout Layout { get; set; } = SheetLayout.Grid;
        public List<GridKey>? Order { get; set; }
        public int RowBreak { get; set; } = 2;
        public SheetGrid Grid { get; set; } = SheetGrid.Auto;
        public int GridCount { get; set; } = 4;
        public int Spacing { get; set; } = 1;
        public bool Trim { get; set; }
        public bool PowerOfTwo { get; set; }
        /// <summary>결과 파일 배율(1이면 생략).</summary>
        public int? Scale { get; set; }
        public int MaxWidth { get; set; }
        public AtlasPackOrder PackOrder { get; set; } = AtlasPackOrder.KeepOrder;
        public bool SplitTags { get; set; }
        public bool SplitSkins { get; set; }
        public bool SplitParts { get; set; }
        public SpriteNaming Naming { get; set; } = SpriteNaming.ByTag;
        public SkinSource Skins { get; set; } = SkinSource.Current;
        /// <summary>뺄 스킨: (레이어 번호, 그 레이어의 스킨 번호). 버전 6 이하: (그룹 번호, 그룹 스킨 번호).</summary>
        public List<SkinRefDto>? ExcludedSkins { get; set; }
        /// <summary>고른 스킨 프리셋(<c>presets</c> 번호, 버전 7부터).</summary>
        public List<int>? Presets { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 고른 착장(<c>outfits</c> 번호).</summary>
        public List<int>? Outfits { get; set; }
        /// <summary>뺄 레이어(자손째). 버전 6 이하: 일반 레이어·그룹만.</summary>
        public List<int>? ExcludedLayers { get; set; }

        /// <param name="p">스킨·레이어·스킨 프리셋을 파일 안 번호로 적을 프로젝트. null이면 값만 적는다.</param>
        public static SheetDto From(SpriteProject? p, SheetOptions o) => new()
        {
            Layout = o.Layout,
            Order = o.Order.Keys.ToList(),
            RowBreak = o.Order.RowBreak,
            Grid = o.Grid,
            GridCount = o.GridCount,
            Spacing = o.Spacing,
            Trim = o.Trim,
            PowerOfTwo = o.PowerOfTwo,
            Scale = o.Scale == 1 ? null : o.Scale,
            MaxWidth = o.MaxWidth,
            PackOrder = o.PackOrder,
            SplitTags = o.SplitTags,
            SplitSkins = o.SplitSkins,
            SplitParts = o.SplitParts,
            Naming = o.Naming,
            Skins = o.Skins,
            ExcludedSkins = p is null ? null : NullIfEmpty(o.ExcludedSkins.Select(s => LayerSkinRef(p, s)).OfType<SkinRefDto>()),
            Presets = p is null ? null : NullIfEmpty(o.Presets.Select(x => IndexOf(p.SkinPresets, x)).Where(i => i >= 0)),
            ExcludedLayers = p is null ? null : NullIfEmpty(o.ExcludedLayers.Select(p.IndexOf).Where(i => i >= 0)),
        };

        /// <summary>스킨·레이어·착장 목록을 뺀 값만 적용한다.</summary>
        public void ApplyValues(SheetOptions o)
        {
            o.Layout = Enum.IsDefined(Layout) ? Layout : SheetLayout.Grid;
            o.Order = new GridOrder((Order ?? [GridKey.Part, GridKey.Skin, GridKey.Frame]).Where(Enum.IsDefined).ToList(), RowBreak);
            o.Grid = Enum.IsDefined(Grid) ? Grid : SheetGrid.Auto;
            o.GridCount = GridCount;
            o.Spacing = Spacing;
            o.Trim = Trim;
            o.PowerOfTwo = PowerOfTwo;
            o.Scale = Scale ?? 1;
            o.MaxWidth = MaxWidth;
            o.PackOrder = Enum.IsDefined(PackOrder) ? PackOrder : AtlasPackOrder.KeepOrder;
            o.SplitTags = SplitTags;
            o.SplitSkins = SplitSkins;
            o.SplitParts = SplitParts;
            o.Naming = Enum.IsDefined(Naming) ? Naming : SpriteNaming.ByTag;
            o.Skins = Enum.IsDefined(Skins) ? Skins : SkinSource.Current;
        }
    }

    internal sealed class PivotDto
    {
        public float X { get; set; } = 0.5f;
        public float Y { get; set; } = 0.5f;
        public static PivotDto From(Pivot p) => new() { X = p.X, Y = p.Y };
        public Pivot ToPivot() => float.IsFinite(X) && float.IsFinite(Y) ? new Pivot(X, Y) : Pivot.Center;
    }
}
