using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>Aseprite 색 모드(머리의 색 깊이 32·16·8비트).</summary>
public enum AsepriteColorMode
{
    /// <summary>픽셀마다 R·G·B·A 4바이트.</summary>
    Rgba,
    /// <summary>픽셀마다 밝기·알파 2바이트.</summary>
    Grayscale,
    /// <summary>픽셀마다 팔레트 번호 1바이트.</summary>
    Indexed,
}

/// <summary>Aseprite 레이어 종류(레이어 덩어리의 layer type).</summary>
public enum AsepriteLayerKind
{
    Image,
    Group,
    Tilemap,
    /// <summary>이 판독기가 모르는 종류(셀의 레이어 번호를 맞추려고 자리만 둔다).</summary>
    Unknown,
}

/// <summary>Aseprite 블렌드 모드(레이어 덩어리의 값 그대로 0~18).</summary>
public enum AsepriteBlendMode
{
    Normal,
    Multiply,
    Screen,
    Overlay,
    Darken,
    Lighten,
    ColorDodge,
    ColorBurn,
    HardLight,
    SoftLight,
    Difference,
    Exclusion,
    Hue,
    Saturation,
    Color,
    Luminosity,
    Addition,
    Subtract,
    Divide,
}

/// <summary>Aseprite 태그 재생 방향(태그 덩어리의 값 그대로).</summary>
public enum AsepriteTagDirection
{
    Forward,
    Reverse,
    PingPong,
    PingPongReverse,
}

/// <summary>Aseprite 셀 종류(셀 덩어리의 cel type 값 그대로).</summary>
public enum AsepriteCelKind
{
    /// <summary>압축하지 않은 그림(아주 옛 파일).</summary>
    Raw,
    /// <summary>같은 레이어의 앞 프레임 셀을 같이 쓴다.</summary>
    Linked,
    /// <summary>zlib로 압축한 그림.</summary>
    CompressedImage,
    /// <summary>zlib로 압축한 타일 번호 표.</summary>
    CompressedTilemap,
}

/// <summary>
/// 사용자 데이터(0x2020): 바로 앞에 읽은 것(문서·레이어·셀·태그·슬라이스·타일셋·타일)에 붙는 글과 색. 속성 표(properties)는 읽지 않고 있었는지만 남긴다.
/// </summary>
public sealed record AsepriteUserData(string? Text, Color32? Color, bool HasProperties);

/// <summary>사용자 데이터가 붙을 수 있는 것.</summary>
public interface IAsepriteUserDataHolder
{
    AsepriteUserData? UserData { get; set; }
}

/// <summary>레이어 덩어리(0x2004) 하나. 파일에 나온 차례(= 셀이 가리키는 레이어 번호)대로 <see cref="AsepriteFile.Layers"/>에 든다(아래 → 위).</summary>
public sealed class AsepriteLayer : IAsepriteUserDataHolder
{
    /// <summary>레이어 번호(파일에 나온 차례, 셀의 <see cref="AsepriteCel.LayerIndex"/>).</summary>
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public AsepriteLayerKind Kind { get; init; }
    /// <summary>자식 수준(0 = 최상위). 바로 앞 레이어보다 크면 그 그룹의 자식이다.</summary>
    public int ChildLevel { get; init; }
    /// <summary>부모 그룹의 레이어 번호(최상위면 -1) — 자식 수준에서 계산한 값.</summary>
    public int ParentIndex { get; init; } = -1;
    public bool Visible { get; init; }
    /// <summary>편집할 수 있음(꺼져 있으면 잠긴 레이어).</summary>
    public bool Editable { get; init; }
    public bool LockMovement { get; init; }
    /// <summary>배경 레이어: 불투명도·블렌드 모드가 없고, 인덱스 색에서도 투명 번호를 투명으로 보지 않는다.</summary>
    public bool Background { get; init; }
    public bool PreferLinkedCels { get; init; }
    /// <summary>그룹을 접어 보임.</summary>
    public bool Collapsed { get; init; }
    /// <summary>참조 레이어(그림에 들지 않는 밑그림).</summary>
    public bool Reference { get; init; }
    /// <summary>블렌드 모드 값 그대로(0~18 밖의 값일 수 있음 — 그때 <see cref="BlendMode"/>는 Normal).</summary>
    public int BlendModeValue { get; init; }
    /// <summary>실제로 쓰이는 블렌드 모드: 배경 레이어와 (머리 플래그 2가 없는) 그룹은 Normal.</summary>
    public AsepriteBlendMode BlendMode { get; init; }
    /// <summary>블렌드 모드가 쓰이는 레이어인데 값이 0~18 밖이라(이 판독기가 모르는 모드) <see cref="BlendMode"/>가 Normal이 된 것인지.</summary>
    public bool UnknownBlendMode { get; init; }
    /// <summary>실제로 쓰이는 불투명도: 머리 플래그 1이 없는 옛 파일·배경 레이어·(머리 플래그 2가 없는) 그룹은 255.</summary>
    public byte Opacity { get; init; } = 255;
    /// <summary>타일맵 레이어가 쓰는 타일셋 번호(<see cref="AsepriteTileset.Id"/>). 그 밖에는 -1.</summary>
    public long TilesetId { get; init; } = -1;
    /// <summary>레이어 UUID(머리 플래그 4가 있는 파일만).</summary>
    public Guid? Uuid { get; init; }
    public AsepriteUserData? UserData { get; set; }
}

/// <summary>셀 덩어리(0x2005) 하나.</summary>
public sealed class AsepriteCel : IAsepriteUserDataHolder
{
    public int LayerIndex { get; init; }
    /// <summary>캔버스 안 왼쪽 위 자리(음수·캔버스 밖 가능).</summary>
    public int X { get; init; }
    public int Y { get; init; }
    public byte Opacity { get; init; } = 255;
    /// <summary>그리는 차례를 이만큼 뒤(+)·앞(−)으로 옮김(0 = 레이어 차례).</summary>
    public int ZIndex { get; init; }
    public AsepriteCelKind Kind { get; init; }
    /// <summary>링크 셀이 가리키는 프레임 번호(그 밖에는 -1).</summary>
    public int LinkedFrame { get; init; } = -1;
    /// <summary>그림 셀: 픽셀 크기, 타일맵 셀: 타일 칸 수.</summary>
    public int Width { get; init; }
    public int Height { get; init; }
    /// <summary>그림 셀의 픽셀(파일의 픽셀 형식 그대로 — RGBA 4·회색 2·인덱스 1바이트, 위에서 아래로 줄마다). 그 밖에는 null.</summary>
    public byte[]? Pixels { get; init; }
    /// <summary>타일맵 셀의 칸 값(파일 값 그대로 — 번호와 뒤집기 비트, 위에서 아래로 줄마다). 그 밖에는 null.</summary>
    public uint[]? Tiles { get; init; }
    public uint TileIdMask { get; init; }
    public uint TileXFlipMask { get; init; }
    public uint TileYFlipMask { get; init; }
    /// <summary>대각선 뒤집기(가로·세로 축 바꾸기) 비트.</summary>
    public uint TileDiagonalFlipMask { get; init; }
    /// <summary>셀 extra 덩어리(0x2006)의 소수 자리 영역(참조 레이어 셀). 없으면 null.</summary>
    public RectangleF? PreciseBounds { get; set; }
    public AsepriteUserData? UserData { get; set; }
}

/// <summary>프레임 하나: 길이와 그 프레임의 셀들(파일에 나온 차례).</summary>
public sealed class AsepriteFrame
{
    /// <summary>길이(ms). 프레임 머리의 값이 0이면 문서 머리의 옛 speed 값.</summary>
    public int DurationMs { get; init; }
    public List<AsepriteCel> Cels { get; } = [];
    /// <summary>이 프레임에 쓰이는 팔레트(앞 프레임과 같으면 같은 배열).</summary>
    public IReadOnlyList<Color32> Palette { get; internal set; } = [];
}

/// <summary>태그(0x2018) 하나.</summary>
public sealed class AsepriteTag : IAsepriteUserDataHolder
{
    public string Name { get; init; } = "";
    public int From { get; init; }
    public int To { get; init; }
    public AsepriteTagDirection Direction { get; init; }
    /// <summary>되풀이 횟수(0 = 정하지 않음 — 화면에서는 계속 되풀이).</summary>
    public int Repeat { get; init; }
    /// <summary>태그 덩어리에 적힌 색(옛 방식). 새 파일은 사용자 데이터의 색을 쓴다 — <see cref="Color"/>.</summary>
    public Color32 ChunkColor { get; init; }
    public AsepriteUserData? UserData { get; set; }
    /// <summary>태그 색: 사용자 데이터에 색이 있으면 그것, 없으면 태그 덩어리의 색.</summary>
    public Color32 Color => UserData?.Color ?? ChunkColor;
}

/// <summary>슬라이스 키: <see cref="Frame"/>부터 다음 키 앞(없으면 끝)까지의 영역.</summary>
/// <param name="Frame">이 키가 시작되는 프레임 번호.</param>
/// <param name="Bounds">캔버스 안 영역(너비가 0이면 이 프레임부터 숨김).</param>
/// <param name="Center">9-slice 가운데 영역(<paramref name="Bounds"/> 기준). 9-slice가 아니면 null.</param>
/// <param name="Pivot">피벗(<paramref name="Bounds"/> 왼쪽 위 기준). 없으면 null.</param>
public sealed record AsepriteSliceKey(int Frame, Rectangle Bounds, Rectangle? Center, Point? Pivot);

/// <summary>슬라이스(0x2022) 하나.</summary>
public sealed class AsepriteSlice : IAsepriteUserDataHolder
{
    public string Name { get; init; } = "";
    public bool IsNinePatch { get; init; }
    public bool HasPivot { get; init; }
    public List<AsepriteSliceKey> Keys { get; } = [];
    public AsepriteUserData? UserData { get; set; }
}

/// <summary>타일셋(0x2023) 하나.</summary>
public sealed class AsepriteTileset : IAsepriteUserDataHolder
{
    public long Id { get; init; }
    public uint Flags { get; init; }
    public int TileCount { get; init; }
    public int TileWidth { get; init; }
    public int TileHeight { get; init; }
    public int BaseIndex { get; init; }
    public string Name { get; init; } = "";
    /// <summary>바깥 파일의 타일셋을 가리킴(머리 플래그 1) — 그 파일의 번호(<see cref="AsepriteFile.ExternalFiles"/>)와 그 안의 타일셋 번호.</summary>
    public (long FileId, long TilesetId)? External { get; init; }
    /// <summary>
    /// 파일 안에 든 타일 그림(파일의 픽셀 형식 그대로, 폭 <see cref="TileWidth"/> × 높이 <see cref="TileHeight"/> × <see cref="TileCount"/> — 타일이 위에서 아래로 쌓임).
    /// 없으면(바깥 파일만 가리킴) null.
    /// </summary>
    public byte[]? Pixels { get; init; }
    /// <summary>타일 번호 0이 빈 칸인 새 형식인지(플래그 4). 아니면 옛 내부 판 형식(빈 칸 = 0xFFFFFFFF).</summary>
    public bool ZeroIsEmpty => (Flags & 4) != 0;
    public AsepriteUserData? UserData { get; set; }
    /// <summary>타일마다의 사용자 데이터(타일 번호 차례, 파일에 있을 때만).</summary>
    public List<AsepriteUserData?> TileUserData { get; } = [];
}

/// <summary>바깥 파일 덩어리(0x2008)의 항목.</summary>
/// <param name="Type">0 = 팔레트, 1 = 타일셋, 2 = 속성 확장 이름, 3 = 타일 관리 확장 이름.</param>
public sealed record AsepriteExternalFile(long Id, int Type, string Name);

/// <summary>색 프로필 덩어리(0x2007).</summary>
/// <param name="Type">0 = 없음, 1 = sRGB, 2 = 파일에 든 ICC 프로필.</param>
/// <param name="Gamma">고정 감마(플래그 1이 있을 때만, 1.0 = 선형).</param>
/// <param name="IccLength">ICC 프로필 길이(바이트, 내용은 읽지 않음).</param>
public sealed record AsepriteColorProfile(int Type, double? Gamma, int IccLength);

/// <summary>
/// 읽은 Aseprite 파일(.ase·.aseprite) 내용 그대로: 머리·레이어·프레임과 셀·태그·슬라이스·타일셋·팔레트·사용자 데이터.
/// 문서로 옮기는 일은 <see cref="AsepriteImport"/>가 한다.
/// </summary>
public sealed class AsepriteFile : IAsepriteUserDataHolder
{
    public int Width { get; init; }
    public int Height { get; init; }
    public AsepriteColorMode ColorMode { get; init; }
    /// <summary>머리 플래그(1 = 레이어 불투명도가 유효, 2 = 그룹에도 블렌드 모드·불투명도, 4 = 레이어 UUID).</summary>
    public uint Flags { get; init; }
    /// <summary>머리에 적힌 프레임 수(<see cref="Frames"/>는 실제로 읽은 것 — 앞쪽만 읽었으면 더 적다).</summary>
    public int DeclaredFrames { get; init; }
    /// <summary>옛 speed 값(ms): 프레임 머리의 길이가 0인 프레임에 쓴다.</summary>
    public int Speed { get; init; }
    /// <summary>인덱스 색에서 투명으로 보는 팔레트 번호(배경 레이어가 아닌 레이어). 다른 색 모드에서는 0.</summary>
    public int TransparentIndex { get; init; }
    /// <summary>머리에 적힌 색 수(옛 파일의 0은 256).</summary>
    public int ColorCount { get; init; }
    /// <summary>픽셀 비율(가로:세로). 어느 쪽이든 0이면 1:1.</summary>
    public Size PixelRatio { get; init; } = new(1, 1);
    /// <summary>격자(크기가 0이면 없음).</summary>
    public Rectangle Grid { get; init; }

    public List<AsepriteLayer> Layers { get; } = [];
    public List<AsepriteFrame> Frames { get; } = [];
    public List<AsepriteTag> Tags { get; } = [];
    public List<AsepriteSlice> Slices { get; } = [];
    public List<AsepriteTileset> Tilesets { get; } = [];
    public List<AsepriteExternalFile> ExternalFiles { get; } = [];
    /// <summary>첫 프레임의 팔레트(프레임마다의 팔레트는 <see cref="AsepriteFrame.Palette"/>).</summary>
    public IReadOnlyList<Color32> Palette => Frames.Count > 0 ? Frames[0].Palette : [];
    /// <summary>팔레트 색 이름(번호 → 이름, 이름이 있는 색만).</summary>
    public Dictionary<int, string> PaletteNames { get; } = [];
    public AsepriteColorProfile? ColorProfile { get; internal set; }
    /// <summary>문서(스프라이트)의 사용자 데이터.</summary>
    public AsepriteUserData? UserData { get; set; }
    /// <summary>뜻을 모르는 덩어리 종류(건너뛴 것, 종류마다 한 번).</summary>
    public List<int> UnknownChunkTypes { get; } = [];
    /// <summary>지원하지 않는 형식이라 읽지 않은 셀 수(32비트가 아닌 타일, 모르는 셀 종류).</summary>
    public int SkippedCels { get; internal set; }

    /// <summary>픽셀 하나의 바이트 수(파일의 픽셀 형식).</summary>
    public int BytesPerPixel => ColorMode switch { AsepriteColorMode.Rgba => 4, AsepriteColorMode.Grayscale => 2, _ => 1 };

    /// <summary>번호가 <paramref name="id"/>인 타일셋(같은 번호가 여럿이면 나중 것).</summary>
    public AsepriteTileset? FindTileset(long id) => Tilesets.FindLast(t => t.Id == id);
}
