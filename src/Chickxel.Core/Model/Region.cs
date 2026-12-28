using System.Drawing;

namespace Chickxel.Core.Model;

/// <summary>영역 종류.</summary>
public enum RegionKind
{
    /// <summary>상자(히트박스·이름 붙인 영역): 캔버스 픽셀 사각형.</summary>
    Box,
    /// <summary>점(액션 포인트 — 총구·손 자리): 캔버스 픽셀 격자의 꼭짓점 하나.</summary>
    Point,
}

/// <summary>
/// 프레임 하나에서 영역의 모양(캔버스 좌표, 왼쪽 위 원점 — 캔버스 밖으로 나가도 됨).
/// 상자는 <see cref="Bounds"/>(가로·세로 1 이상), 점은 <see cref="Bounds"/>의 왼쪽 위 꼭짓점(크기 0)이다.
/// <see cref="Center"/>(9-slice 가운데 칸)와 <see cref="Pivot"/>은 상자에만 두고, 둘 다 <see cref="Bounds"/> 왼쪽 위 기준이다(Aseprite 슬라이스와 같음).
/// </summary>
public readonly record struct RegionShape(Rectangle Bounds, Rectangle? Center = null, Point? Pivot = null)
{
    /// <summary>점 모양(격자 꼭짓점 <paramref name="x"/>, <paramref name="y"/>).</summary>
    public static RegionShape At(int x, int y) => new(new Rectangle(x, y, 0, 0));

    /// <summary>점의 자리(상자면 왼쪽 위).</summary>
    public Point Location => Bounds.Location;

    /// <summary>
    /// 종류에 맞게 고친 모양: 좌표는 ±<see cref="Region.CoordinateLimit"/> 안, 상자는 가로·세로 1 이상이고 가운데 칸은 상자 안으로(비면 없앰),
    /// 점은 크기 0에 가운데 칸·피벗 없음.
    /// </summary>
    public RegionShape Normalized(RegionKind kind)
    {
        static int Coord(int v) => Math.Clamp(v, -Region.CoordinateLimit, Region.CoordinateLimit);
        int x = Coord(Bounds.X), y = Coord(Bounds.Y);
        if (kind == RegionKind.Point) return At(x, y);
        int w = Math.Clamp(Bounds.Width, 1, Region.CoordinateLimit), h = Math.Clamp(Bounds.Height, 1, Region.CoordinateLimit);
        Rectangle? center = null;
        if (Center is { } c)
        {
            int left = Math.Clamp(c.Left, 0, w), top = Math.Clamp(c.Top, 0, h);
            int right = Math.Clamp(c.Right, left, w), bottom = Math.Clamp(c.Bottom, top, h);
            if (right > left && bottom > top) center = Rectangle.FromLTRB(left, top, right, bottom);
        }
        Point? pivot = Pivot is { } p ? new Point(Coord(p.X), Coord(p.Y)) : null;
        return new RegionShape(new Rectangle(x, y, w, h), center, pivot);
    }
}

/// <summary>영역 키: 프레임 <see cref="Frame"/>부터 다음 키 전까지의 모양. <see cref="Shape"/>가 null이면 그 구간에는 영역이 없다('없음' 키).</summary>
public readonly record struct RegionKey(int Frame, RegionShape? Shape);

/// <summary>
/// 문서의 이름 붙인 영역(Aseprite 슬라이스 같은 것): 히트박스처럼 쓰는 상자나 액션 포인트로 쓰는 점. 프레임마다의 모양은 키로 정한다 —
/// 키가 있는 프레임부터 다음 키 전까지 그 모양이고, 첫 키보다 앞 프레임에는 영역이 없으며, '없음' 키(<see cref="RegionKey.Shape"/> null)부터도 없다.
/// 값은 바뀌지 않는다(고칠 때는 <c>with</c>나 <see cref="WithKey"/>로 새 값을 만들어 <see cref="SpriteProject.SetRegion"/>으로 바꿔 넣음 — 실행취소됨).
/// 이름은 문서 안에서 겹치지 않는다.
/// </summary>
public sealed record Region
{
    /// <summary>문서 하나의 영역 수 한도.</summary>
    public const int MaxCount = 1024;
    /// <summary>이름 길이 한도(글자).</summary>
    public const int MaxNameLength = 128;
    /// <summary>사용자 데이터 길이 한도(글자 — 영역·태그·레이어 공통).</summary>
    public const int MaxUserDataLength = 16384;
    /// <summary>좌표·크기 한도(px, 절댓값).</summary>
    public const int CoordinateLimit = 1 << 20;

    public Region(string name, RegionKind kind)
    {
        Name = name;
        Kind = kind;
    }

    public string Name { get; init; }
    public RegionKind Kind { get; init; }
    /// <summary>캔버스에 그리는 색(반투명 채움은 화면이 정함). Aseprite 형식 JSON의 <c>color</c>.</summary>
    public Color32 Color { get; init; } = DefaultColors[0];
    /// <summary>사용자 데이터(게임 코드가 읽을 자유로운 글, 없으면 빈 글).</summary>
    public string UserData { get; init; } = "";
    /// <summary>키(프레임 오름차순, 프레임마다 하나). 고칠 때는 <see cref="WithKey"/>·<see cref="WithoutKey"/>.</summary>
    public IReadOnlyList<RegionKey> Keys { get; init; } = [];

    /// <summary>프레임 <paramref name="frame"/>에 둔 키(없으면 null).</summary>
    public RegionKey? KeyAt(int frame)
    {
        foreach (var k in Keys)
            if (k.Frame == frame) return k;
        return null;
    }

    public bool HasKey(int frame) => KeyAt(frame) is not null;

    /// <summary>프레임 <paramref name="frame"/>의 모양을 정하는 키(그 프레임이나 그 앞의 가장 가까운 키, 없으면 null — 첫 키보다 앞).</summary>
    public RegionKey? GoverningKey(int frame)
    {
        RegionKey? found = null;
        foreach (var k in Keys)
        {
            if (k.Frame > frame) break;
            found = k;
        }
        return found;
    }

    /// <summary>프레임 <paramref name="frame"/>에서의 모양(영역이 없으면 null).</summary>
    public RegionShape? ShapeAt(int frame) => GoverningKey(frame)?.Shape;

    /// <summary>프레임 <paramref name="frame"/>에 키를 넣거나 바꾼 영역(<paramref name="shape"/> null = '없음' 키). 모양은 종류에 맞게 고친다.</summary>
    public Region WithKey(int frame, RegionShape? shape)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        var key = new RegionKey(frame, shape?.Normalized(Kind));
        var keys = new List<RegionKey>(Keys.Count + 1);
        bool placed = false;
        foreach (var k in Keys)
        {
            if (!placed && k.Frame >= frame)
            {
                keys.Add(key);
                placed = true;
                if (k.Frame == frame) continue;
            }
            keys.Add(k);
        }
        if (!placed) keys.Add(key);
        return this with { Keys = keys };
    }

    /// <summary>프레임 <paramref name="frame"/>의 키를 뺀 영역(그 프레임부터는 앞 키의 모양이 이어짐). 키가 없으면 그대로.</summary>
    public Region WithoutKey(int frame) => HasKey(frame) ? this with { Keys = Keys.Where(k => k.Frame != frame).ToArray() } : this;

    /// <summary>
    /// 프레임 <paramref name="frame"/>의 모양을 바꾼 영역: 그 프레임의 모양을 정하는 키를 고치고(그 키가 이어지는 프레임이 함께 바뀜),
    /// 영역이 없는 프레임이면 그 프레임에 키를 넣는다.
    /// </summary>
    public Region WithShapeAt(int frame, RegionShape shape)
        => WithKey(GoverningKey(frame) is { Shape: not null } key ? key.Frame : frame, shape);

    /// <summary>
    /// 값이 바른 영역으로 고친다(파일·기록을 읽을 때, 바꿔 넣을 때): 키는 프레임 0 ~ <paramref name="frameCount"/> − 1만 프레임 차례로 하나씩(같은 프레임은 뒤의 것),
    /// 모양은 종류에 맞게, 사용자 데이터는 한도까지. 이름은 그대로다(이름 검사는 <see cref="SpriteProject"/>가 함).
    /// </summary>
    public Region Normalized(int frameCount)
    {
        var byFrame = new SortedDictionary<int, RegionKey>();
        foreach (var k in Keys)
            if (k.Frame >= 0 && k.Frame < frameCount) byFrame[k.Frame] = new RegionKey(k.Frame, k.Shape?.Normalized(Kind));
        return this with
        {
            Kind = Enum.IsDefined(Kind) ? Kind : RegionKind.Box,
            UserData = TrimUserData(UserData),
            Keys = byFrame.Values.ToArray(),
        };
    }

    /// <summary>사용자 데이터를 한도(<see cref="MaxUserDataLength"/>)까지로 자른다(null은 빈 글).</summary>
    public static string TrimUserData(string? text)
        => text is null ? "" : text.Length > MaxUserDataLength ? text[..MaxUserDataLength] : text;

    public bool Equals(Region? other)
        => other is not null && Name == other.Name && Kind == other.Kind && Color == other.Color && UserData == other.UserData && Keys.SequenceEqual(other.Keys);

    public override int GetHashCode() => HashCode.Combine(Name, Kind, Color, UserData, Keys.Count);

    public override string ToString() => Name;

    /// <summary>새 영역에 차례로 쓰는 색.</summary>
    public static IReadOnlyList<Color32> DefaultColors { get; } =
    [
        new(0xE0, 0x55, 0x6B), new(0x4F, 0x8E, 0xF7), new(0x5C, 0xC0, 0x6B), new(0xF2, 0x8B, 0x3C),
        new(0xA0, 0x6C, 0xE8), new(0x3C, 0xC4, 0xC4), new(0xE8, 0xC8, 0x3C), new(0x9A, 0x9A, 0x9A),
    ];
}
