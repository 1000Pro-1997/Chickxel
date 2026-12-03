using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 픽셀로 3D 만들기에서 정면 말고 따로 그리는 쪽: 뒤에서 본 면 · 왼쪽에서 본 면 · 오른쪽에서 본 면 · 위에서 본 면 · 아래에서 본 면 · 정면 쪽 안쪽 면.
/// 면 차례는 이 값 순서(안쪽 정면·뒷면은 덩어리를 만든 뒤 맨 뒤에 붙음).
/// </summary>
public enum PixelModelSide
{
    Back,
    Left,
    Right,
    Top,
    Bottom,
    /// <summary>정면 쪽을 보지만 다른 덩어리 뒤에 숨은 면(위·아래·옆에서 깊이 가운데를 파내 생김) — 겹 차례 1부터, 색만 칠함.</summary>
    Front,
}

/// <summary>옆면·윗면을 그리지 않은(생략한) 곳의 두께 모양.</summary>
public enum PixelModelShape
{
    /// <summary>정면 덩어리가 원(타원)에 가까우면 둥글게, 아니면 곧게.</summary>
    Auto,
    /// <summary>정면을 깊이만큼 곧게 민다(상자 모양).</summary>
    Straight,
    /// <summary>가로줄마다 그 줄의 폭을 지름으로 둥글게 돌린다(원 → 공, 네모 → 원기둥).</summary>
    Round,
}

/// <summary>
/// 정면 그림에서 한쪽(<see cref="Side"/>)으로 드러나는 면 하나와 그 면을 그리는 캔버스.
/// <para>
/// 옆면은 가로줄마다 덩어리(이어진 칸)를 그 쪽에서 센 차례(<see cref="Layer"/>, 0 = 가장 바깥)로 나누고, 같은 차례끼리 모두 한 면이다 — 그 쪽에서 한꺼번에 보이는 것은
/// 떨어져 있어도(계단처럼 이어진 원 테두리) 한 캔버스. n 모양 아치는 왼쪽에서 바깥(다리 둘 다 보이는 면)과 안쪽 1(오른쪽 다리의 안쪽) 둘, 오른쪽에서도 둘이 된다.
/// 윗면은 세로줄마다 위에서, 아랫면은 아래에서 센 차례로 같게 나눈다. 뒷면은 하나(정면 그림이 있는 모든 가로줄).
/// </para>
/// <para>
/// 캔버스 좌표: 왼쪽 면은 깊이 × 높이이고 정면(z = 0)이 오른쪽 끝, 오른쪽 면은 깊이 × 높이이고 정면이 왼쪽 끝(정면 그림 옆에 붙여 놓으면 맞닿는 쪽),
/// 윗면은 너비 × 깊이이고 정면이 아래쪽 끝(정면 그림 위에 붙여 놓은 모양), 아랫면은 너비 × 깊이이고 정면이 위쪽 끝(정면 그림 아래에 붙여 놓은 모양),
/// 뒷면은 정면과 같은 너비 × 높이를 뒤에서 본 것(좌우가 뒤집힘 — 정면 x는 캔버스 너비 − 1 − x). 면이 지나는 줄(<see cref="Covers"/>) 밖에 그린 것은 쓰지 않는다.
/// 뒷면은 '줄'이 가로줄(y), '깊이' 자리에 정면 x가 온다(<see cref="CanvasPoint"/>).
/// </para>
/// </summary>
public sealed class PixelModelFace
{
    internal PixelModelFace(PixelModelSide side, int layer, bool[] covers, PixelImage canvas, List<PixelModelGuide>? guides = null)
    {
        Side = side;
        Layer = layer;
        Covers = covers;
        Canvas = canvas;
        Guides = guides ?? [];
        First = Array.IndexOf(covers, true);
        Last = Array.LastIndexOf(covers, true);
    }

    public PixelModelSide Side { get; }
    /// <summary>그 쪽에서 센 겹 차례(0 = 가장 바깥 — 그 쪽에서 곧바로 보임, 1 이상 = 다른 덩어리 뒤에 숨은 안쪽 면).</summary>
    public int Layer { get; }
    /// <summary>
    /// 정면·뒷면의 안쪽 면(<see cref="IsInner"/>)이 드러나는 캔버스 칸(가로 × 세로 — 그 밖에는 그리지 않음). 3D 덩어리를 만든 뒤 정해지고(<see cref="PixelModel.ApplyInner"/>)
    /// 모양은 바꾸지 않고 색만 칠한다. 다른 면은 null.
    /// </summary>
    public bool[]? Mask { get; internal set; }
    /// <summary>같은 쪽 면 가운데 차례(1부터 — 겹 차례, 그다음 첫 줄 순서).</summary>
    public int Number { get; internal set; }
    /// <summary>면이 지나는 줄: 옆면·뒷면은 가로줄(y), 윗면·아랫면은 세로줄(x).</summary>
    public bool[] Covers { get; }
    public int First { get; }
    public int Last { get; }
    public int LineCount => Covers.Count(c => c);
    public PixelImage Canvas { get; internal set; }
    /// <summary>이 캔버스에 선 도형으로 그은 곧은 선(그린 차례 — <see cref="PixelModelGuide"/>).</summary>
    public List<PixelModelGuide> Guides { get; internal set; }

    /// <summary>
    /// 맞은편 면과 함께 그렸을 때 이 면이 맡는 칸 수(이 쪽 끝에서 센 칸 — 그 칸은 이 면의 모양만, 나머지는 맞은편 면을 따름).
    /// 옆면은 가로 덩어리의 정면 칸, 윗면·아랫면은 세로 덩어리의 정면 칸, 뒷면은 뒤에서 센 깊이(맞은편 = 정면, <see cref="PixelModel.FrontReach"/>).
    /// null = 자동(맞은편도 자동이면 반씩, 맞은편에 정했으면 그 나머지). 둘 다 정해 사이가 남으면 그 칸은 두 면이 모두 겹치는 곳.
    /// 셈의 기준은 <see cref="FollowEdge"/>: 평평하게(기본)면 두 면이 함께 그린 모든 덩어리를 합친 범위의 끝에서, 면 끝 따라면 덩어리마다 그 끝에서.
    /// </summary>
    public int? Reach
    {
        get => _reach;
        set => _reach = value is { } v ? Math.Max(0, v) : null;
    }
    private int? _reach;

    /// <summary>
    /// 맞은편 면과 나누는 자리를 덩어리(줄)마다 이 면 끝에서 셀지(true — 정면 모양이 비스듬하면 나누는 판도 그 끝선을 따라 기울어짐).
    /// false(기본)면 두 면이 함께 그린 범위 전체에서 한 자리로 나눠 늘 평평한 판(판에 닿지 않는 덩어리는 가까운 쪽 면이 통째로 맡음).
    /// 맞은편 두 면 중 하나라도 켜면 그 쌍은 면 끝 따라(창에서는 둘을 같이 바꿈). 옆면·윗면·아랫면만 — 정면·뒷면은 늘 한 깊이.
    /// </summary>
    public bool FollowEdge { get; set; }

    /// <summary>세로줄로 나누는 면(윗면·아랫면).</summary>
    public bool IsVertical => Side is PixelModelSide.Top or PixelModelSide.Bottom;
    /// <summary>뒤에서 곧바로 보이는 뒷면(모양을 깎음 — 안쪽 뒷면은 아님).</summary>
    public bool IsBack => Side == PixelModelSide.Back && Layer == 0;
    /// <summary>정면·뒷면의 안쪽 면(다른 덩어리 뒤에 숨어 앞·뒤를 보는 면 — 색만 칠함, <see cref="Mask"/>).</summary>
    public bool IsInner => Side == PixelModelSide.Front || Side == PixelModelSide.Back && Layer > 0;
    /// <summary>줄 하나의 길이: 옆면·윗면·아랫면은 깊이, 뒷면은 정면 너비.</summary>
    private int Depth => IsVertical ? Canvas.Height : Canvas.Width;

    /// <summary>줄 <paramref name="line"/>·깊이 <paramref name="z"/>(0 = 정면, 뒷면·정면 안쪽은 정면 x)의 캔버스 자리.</summary>
    public (int X, int Y) CanvasPoint(int line, int z) => Side switch
    {
        PixelModelSide.Left or PixelModelSide.Back => (Depth - 1 - z, line),
        PixelModelSide.Right or PixelModelSide.Front => (z, line),
        PixelModelSide.Top => (line, Depth - 1 - z),
        _ => (line, z),
    };

    /// <summary>캔버스 자리 → 줄·깊이(<see cref="CanvasPoint"/>의 거꾸로).</summary>
    public (int Line, int Z) FromCanvas(int x, int y) => Side switch
    {
        PixelModelSide.Left or PixelModelSide.Back => (y, Depth - 1 - x),
        PixelModelSide.Right or PixelModelSide.Front => (y, x),
        PixelModelSide.Top => (x, Depth - 1 - y),
        _ => (x, y),
    };

    /// <summary>캔버스 자리가 면이 지나는 줄 안인지(그 밖에는 그리지 않음 — 안쪽 면은 드러나는 칸 안인지).</summary>
    public bool Accepts(int x, int y)
    {
        if (!Canvas.Contains(x, y)) return false;
        if (Mask is { } mask) return mask[y * Canvas.Width + x];
        int line = IsVertical ? x : y;
        return Covers[line];
    }

    public Color32 At(int line, int z)
    {
        var (x, y) = CanvasPoint(line, z);
        return Canvas.Get(x, y);
    }

    /// <summary>그 줄에 그린 칸이 있는지(없는 줄은 생략 — 다른 면이나 자동 모양을 따름).</summary>
    public bool LineDrawn(int line)
    {
        if ((uint)line >= (uint)Covers.Length || !Covers[line]) return false;
        for (int z = 0; z < Depth; z++)
            if (At(line, z).A > 0) return true;
        return false;
    }

    /// <summary>지나는 줄 어디든 그린 칸이 있는지.</summary>
    public bool IsDrawn
    {
        get
        {
            for (int i = 0; i < Covers.Length; i++)
                if (LineDrawn(i)) return true;
            return false;
        }
    }

    internal PixelModelFace Clone() => new(Side, Layer, (bool[])Covers.Clone(), Canvas.Clone(), [.. Guides]) { Number = Number, Reach = Reach, FollowEdge = FollowEdge, Mask = Mask };
}

/// <summary>
/// 정면 그림 + 뒷면·옆면·윗면·아랫면 캔버스로 만든 3D 픽셀 덩어리(복셀). 정면의 칸마다 깊이 방향으로 칸을 쌓고, 그린 면이 그 깊이를 깎는다
/// (그 줄을 그린 면들의 모양이 모두 겹치는 곳만 남김 — 단 맞은편 두 면(왼쪽·오른쪽, 위·아래, 정면·뒤)을 다 그렸으면 그 사이를 나눠
/// (<see cref="PixelModelFace.Reach"/>·<see cref="FrontReach"/>, 기본 반씩) 각자 맡은 칸만 깎음). 뒷면은 정면 그림 안에서만 깎는다.
/// 면 하나의 어떤 줄을 그리지 않았으면(생략) 같은 줄을 그린 다른 옆면(윗면·아랫면은 같은 세로줄의 다른 윗면·아랫면)을 따르고,
/// 그런 면도 없으면 <see cref="Shape"/>대로 곧게 밀거나 둥글게 돌린다.
/// <para>좌표: x 오른쪽, y 아래(그림 줄), z 정면에서 뒤로(0 = 정면). 3D로 내보낼 때는 +Y 위, 정면이 +Z 쪽(<see cref="ModelScene"/> 규칙).</para>
/// </summary>
public sealed partial class PixelModel
{
    /// <summary>정면 너비·높이와 깊이의 최대 칸 수.</summary>
    public const int MaxSize = 128;
    /// <summary>사라진 면의 캔버스를 다시 나타날 때를 위해 남겨 두는 수.</summary>
    private const int MaxRetired = 64;
    /// <summary>자동 모양에서 원으로 볼 만큼 정면 덩어리와 그 상자에 꼭 맞는 타원이 겹치는 비율(겹친 칸 ÷ 합친 칸).</summary>
    internal const double RoundOverlap = 0.85;

    private readonly List<PixelModelFace> _faces = [];
    /// <summary>정면을 고치다 사라진 면 중 그린 것이 있던 면(다시 생기면 그 그림을 되찾음).</summary>
    private readonly List<PixelModelFace> _retired = [];
    /// <summary>정면·뒷면 안쪽 면의 캔버스(쪽·겹 차례마다, 정면 크기 — 안쪽 면이 잠깐 사라져도 그린 색은 남음).</summary>
    private readonly Dictionary<(PixelModelSide Side, int Layer), PixelImage> _inner = [];

    private Run[][] _rows = [];
    private Run[][] _cols = [];
    /// <summary>칸마다(y × 너비 + x) 그 칸이 든 가로 덩어리의 왼쪽·오른쪽 면 번호와 세로 덩어리의 윗면·아랫면 번호(빈 칸 −1).</summary>
    private int[] _left = [], _right = [], _top = [], _bottom = [];
    /// <summary>뒷면 번호(정면이 비었으면 −1).</summary>
    private int _back = -1;
    /// <summary>칸마다 가로 덩어리 시작·끝 x와 세로 덩어리 시작·끝 y.</summary>
    private int[] _runStart = [], _runEnd = [], _colStart = [], _colEnd = [];
    /// <summary>칸마다 정면 덩어리(상하좌우로 이어진 칸) 번호, 덩어리마다 둥근지와 가장 넓은 가로 덩어리의 반지름.</summary>
    private int[] _component = [];
    private bool[] _round = [];
    private float[] _maxRadius = [];

    private readonly record struct Run(int Start, int End, int Face, int OtherFace);

    public PixelModel(PixelImage front, int depth)
    {
        ArgumentNullException.ThrowIfNull(front);
        CheckSize(front.Width, front.Height, depth);
        Front = front;
        FrontGuides = [];
        Depth = depth;
        Analyse([]);
    }

    private PixelModel(PixelImage front, List<PixelModelGuide> frontGuides, int depth, PixelModelShape shape)
    {
        Front = front;
        FrontGuides = frontGuides;
        Depth = depth;
        Shape = shape;
    }

    private static void CheckSize(int width, int height, int depth)
    {
        if (width < 1 || height < 1 || depth < 1 || width > MaxSize || height > MaxSize || depth > MaxSize)
            throw new ArgumentOutOfRangeException(nameof(width), $"1~{MaxSize}");
    }

    /// <summary>정면 그림(고치면 <see cref="FrontChanged"/>를 부른다).</summary>
    public PixelImage Front { get; private set; }
    /// <summary>정면 캔버스에 그은 곧은 선(<see cref="PixelModelFace.Guides"/>와 같음).</summary>
    public List<PixelModelGuide> FrontGuides { get; private set; }
    /// <summary>정면·면 캔버스와 따로 덩어리에 더하는 3D 도형(베타, 그린 차례 — 겹치면 나중 것의 색).</summary>
    public List<PixelModelPrimitive> Primitives { get; private set; } = [];
    public int Width => Front.Width;
    public int Height => Front.Height;
    /// <summary>깊이(칸 수, 정면에서 뒤로).</summary>
    public int Depth { get; private set; }
    public PixelModelShape Shape { get; set; } = PixelModelShape.Straight;
    /// <summary>
    /// 생략한 면의 최대 두께(칸 수, 0 = 깊이 전체). 깊이 가운데에 두고, 곧게는 이 두께만큼, 둥글게는 가장 넓은 줄이 이 두께가 되게 돌린다. 깊이보다 크면 깊이까지.
    /// </summary>
    public int AutoDepth { get; set; }
    /// <summary>
    /// 뒷면을 그렸을 때 정면이 맡는 깊이(정면에서 센 칸 — 그 깊이는 정면 그림 그대로, 나머지는 뒷면 모양을 따름). null = 자동(<see cref="PixelModelFace.Reach"/>와 같은 규칙).
    /// </summary>
    public int? FrontReach
    {
        get => _frontReach;
        set => _frontReach = value is { } v ? Math.Max(0, v) : null;
    }
    private int? _frontReach;
    /// <summary>정면에서 드러나는 면들: 뒷면 → 왼쪽 면(겹 차례·위에서부터) → 오른쪽 면 → 윗면 → 아랫면.</summary>
    public IReadOnlyList<PixelModelFace> Faces => _faces;

    public IEnumerable<PixelModelFace> FacesOf(PixelModelSide side) => _faces.Where(f => f.Side == side);

    public PixelModel Clone()
    {
        var copy = new PixelModel(Front.Clone(), [.. FrontGuides], Depth, Shape) { AutoDepth = AutoDepth, FrontReach = FrontReach };
        foreach (var (key, canvas) in _inner) copy._inner[key] = canvas.Clone();
        copy._faces.AddRange(_faces.Select(f => f.IsInner ? copy.InnerFace(f.Side, f.Layer, f.Mask!) : f.Clone()));
        copy._retired.AddRange(_retired.Select(f => f.Clone()));
        copy.Primitives = [.. Primitives];
        copy.CopyAnalysis(this);
        return copy;
    }

    private void CopyAnalysis(PixelModel o)
    {
        _rows = o._rows;
        _cols = o._cols;
        _left = o._left;
        _right = o._right;
        _top = o._top;
        _bottom = o._bottom;
        _back = o._back;
        _runStart = o._runStart;
        _runEnd = o._runEnd;
        _colStart = o._colStart;
        _colEnd = o._colEnd;
        _component = o._component;
        _solid = o._solid;
        _round = o._round;
        _maxRadius = o._maxRadius;
    }

    /// <summary>정면 그림의 칸을 고친 뒤: 면을 다시 나누고, 그린 캔버스는 가장 많이 겹치는 새 면으로 옮긴다.</summary>
    public void FrontChanged() => Analyse(Shifted(0, 0, Width, Height));

    /// <summary>
    /// 정면 그림을 바꾼다(크기가 바뀌어도 됨). <paramref name="offsetX"/>·<paramref name="offsetY"/>는 예전 그림의 (0, 0)이 새 그림에서 놓인 자리 —
    /// 옆면·윗면 캔버스도 그만큼 옮긴다.
    /// </summary>
    public void SetFront(PixelImage front, int offsetX = 0, int offsetY = 0)
    {
        ArgumentNullException.ThrowIfNull(front);
        CheckSize(front.Width, front.Height, Depth);
        var old = Shifted(offsetX, offsetY, front.Width, front.Height);
        // 안쪽 면 캔버스도 정면처럼(뒷면 쪽은 좌우가 뒤집혀 늘린 쪽이 바뀜)
        foreach (var key in _inner.Keys.ToList())
        {
            var moved = new PixelImage(front.Width, front.Height);
            moved.Blit(_inner[key], key.Side == PixelModelSide.Back ? front.Width - Width - offsetX : offsetX, offsetY);
            _inner[key] = moved;
        }
        Front = front;
        FrontGuides = [.. FrontGuides.Select(g => g.Moved(offsetX, offsetY))];
        Primitives = [.. Primitives.Select(p => p with { X = p.X + offsetX, Y = p.Y + offsetY })];
        Analyse(old);
    }

    /// <summary>깊이를 바꾼다. 캔버스의 각 깊이 칸은 그대로(정면 쪽에서 잰 자리), 늘면 뒤쪽이 비고 줄면 뒤쪽이 잘린다.</summary>
    public void SetDepth(int depth)
    {
        CheckSize(Width, Height, depth);
        if (depth == Depth) return;
        int old = Depth;
        Depth = depth;
        foreach (var f in _faces.Concat(_retired))
            if (f.Side is not (PixelModelSide.Back or PixelModelSide.Front))
            {
                f.Canvas = Redepth(f, old, depth);
                // 정면이 캔버스 오른쪽(왼쪽 면)·아래쪽(윗면) 끝이면 깊이가 는 만큼 모양도 옮김
                int shift = depth - old;
                f.Guides = f.Side switch
                {
                    PixelModelSide.Left => [.. f.Guides.Select(g => g.Moved(shift, 0))],
                    PixelModelSide.Top => [.. f.Guides.Select(g => g.Moved(0, shift))],
                    _ => f.Guides,
                };
            }
    }

    private PixelImage Redepth(PixelModelFace f, int oldDepth, int depth)
    {
        var canvas = NewCanvas(f.Side, depth);
        var probe = new PixelModelFace(f.Side, f.Layer, f.Covers, canvas);
        for (int line = 0; line < f.Covers.Length; line++)
            for (int z = 0; z < Math.Min(oldDepth, depth); z++)
            {
                var c = f.At(line, z);
                if (c.A == 0) continue;
                var (x, y) = probe.CanvasPoint(line, z);
                canvas.Set(x, y, c);
            }
        return canvas;
    }

    private PixelImage NewCanvas(PixelModelSide side, int depth) => side switch
    {
        PixelModelSide.Top or PixelModelSide.Bottom => new PixelImage(Width, depth),
        PixelModelSide.Back or PixelModelSide.Front => new PixelImage(Width, Height),
        _ => new PixelImage(depth, Height),
    };

    /// <summary>안쪽 면 캔버스(없으면 빈 정면 크기로 만듦 — 크기가 다르면 새로).</summary>
    private PixelImage InnerCanvas(PixelModelSide side, int layer)
    {
        if (!_inner.TryGetValue((side, layer), out var canvas) || canvas.Width != Width || canvas.Height != Height)
            _inner[(side, layer)] = canvas = new PixelImage(Width, Height);
        return canvas;
    }

    /// <summary>드러나는 칸 <paramref name="mask"/>의 안쪽 면(캔버스는 <see cref="_inner"/>의 것, 줄 = 그 칸이 있는 가로줄).</summary>
    private PixelModelFace InnerFace(PixelModelSide side, int layer, bool[] mask)
    {
        var covers = new bool[Height];
        for (int i = 0; i < mask.Length; i++)
            if (mask[i]) covers[i / Width] = true;
        return new PixelModelFace(side, layer, covers, InnerCanvas(side, layer)) { Mask = mask, Number = layer };
    }

    /// <summary>지금 면과 남겨 둔 면을 새 크기(<paramref name="width"/> × <paramref name="height"/>)의 줄로 옮긴 것(맞춰 볼 예전 면 목록).</summary>
    private List<PixelModelFace> Shifted(int dx, int dy, int width, int height)
    {
        var list = new List<PixelModelFace>();
        foreach (var f in _faces.Concat(_retired).Where(f => !f.IsInner))
        {
            bool vertical = f.IsVertical;
            int shift = vertical ? dx : dy, lines = vertical ? width : height;
            var covers = new bool[lines];
            for (int i = 0; i < f.Covers.Length; i++)
                if (f.Covers[i] && (uint)(i + shift) < (uint)lines) covers[i + shift] = true;
            // 뒤에서 본 그림은 정면 x가 오른쪽에서부터: 새 캔버스 x = 새 너비 − 1 − (x + dx)
            var (ox, oy, cw, ch) = vertical ? (dx, 0, width, Depth) : f.IsBack ? (width - Width - dx, dy, width, height) : (0, dy, Depth, height);
            var canvas = new PixelImage(cw, ch);
            canvas.Blit(f.Canvas, ox, oy);
            list.Add(new PixelModelFace(f.Side, f.Layer, covers, canvas, [.. f.Guides.Select(g => g.Moved(ox, oy))]) { Reach = f.Reach, FollowEdge = f.FollowEdge });
        }
        return list;
    }

    // ───────────── 면 나누기 ─────────────

    /// <summary>
    /// 칸이 덩어리 자리인지: 정면 그림이 있거나 뒷면 그림이 있는 칸(정면·뒷면이 깊이를 나눠 맡으므로 둘을 합친 모양 — 옆면·윗면·아랫면도 이 모양으로 나눈다).
    /// </summary>
    private bool Solid(int x, int y) => _solid[y * Width + x];
    private bool[] _solid = [];

    private void Analyse(List<PixelModelFace> old)
    {
        int w = Width, h = Height, n = w * h;
        // 안쪽 면은 덩어리를 만든 뒤 정해지므로(ApplyInner) 크기가 같으면 그대로 다시 붙여 둔다
        var inner = _faces.Where(f => f.IsInner && f.Mask!.Length == n).ToList();
        // 뒷면 캔버스는 정면과 같은 크기를 좌우 뒤집어 본 것(예전 면 목록은 이미 새 크기로 옮겨 둠)
        var backCanvas = old.FirstOrDefault(f => f.IsBack)?.Canvas;
        if (backCanvas is not null && (backCanvas.Width != w || backCanvas.Height != h)) backCanvas = null;
        _solid = new bool[n];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                _solid[y * w + x] = Front.Pixels[y * w + x].A > 0 || backCanvas?.Get(w - 1 - x, y).A > 0;
        _left = Filled(n);
        _right = Filled(n);
        _top = Filled(n);
        _bottom = Filled(n);
        _runStart = new int[n];
        _runEnd = new int[n];
        _colStart = new int[n];
        _colEnd = new int[n];
        _rows = new Run[h][];
        _cols = new Run[w][];
        var faces = new List<(PixelModelSide Side, int Layer, bool[] Covers)>();
        var rowRuns = new (int A, int B)[h][];
        for (int y = 0; y < h; y++) rowRuns[y] = Runs(w, x => Solid(x, y));
        var colRuns = new (int A, int B)[w][];
        for (int x = 0; x < w; x++) colRuns[x] = Runs(h, y => Solid(x, y));

        // 왼쪽: 줄 안 차례 i, 오른쪽: 뒤에서 센 차례, 위: 세로줄 안 차례, 아래: 세로줄 아래에서 센 차례, 뒤: 모든 가로줄 한 면(정면 밖에도 그려 덩어리를 늘림)
        var leftIds = Group(rowRuns, (runs, i) => i, PixelModelSide.Left, h, faces);
        var rightIds = Group(rowRuns, (runs, i) => runs.Length - 1 - i, PixelModelSide.Right, h, faces);
        var topIds = Group(colRuns, (runs, i) => i, PixelModelSide.Top, w, faces);
        var bottomIds = Group(colRuns, (runs, i) => runs.Length - 1 - i, PixelModelSide.Bottom, w, faces);
        _back = faces.Count;
        faces.Add((PixelModelSide.Back, 0, Enumerable.Repeat(true, h).ToArray()));
        // 도형만 있는 모델에서도 네 방향의 캔버스로 갈 수 있게 한다. 몸통을 그릴 수 있는 줄은 늘리지 않는다.
        if (Primitives.Count > 0 && _back == 0)
        {
            faces.Add((PixelModelSide.Left, 0, new bool[h]));
            faces.Add((PixelModelSide.Right, 0, new bool[h]));
            faces.Add((PixelModelSide.Top, 0, new bool[w]));
            faces.Add((PixelModelSide.Bottom, 0, new bool[w]));
        }

        for (int y = 0; y < h; y++)
        {
            var runs = rowRuns[y];
            _rows[y] = new Run[runs.Length];
            for (int i = 0; i < runs.Length; i++)
            {
                var (a, b) = runs[i];
                _rows[y][i] = new Run(a, b, leftIds[y][i], rightIds[y][i]);
                for (int x = a; x <= b; x++)
                {
                    int p = y * w + x;
                    _left[p] = leftIds[y][i];
                    _right[p] = rightIds[y][i];
                    _runStart[p] = a;
                    _runEnd[p] = b;
                }
            }
        }
        for (int x = 0; x < w; x++)
        {
            var runs = colRuns[x];
            _cols[x] = new Run[runs.Length];
            for (int i = 0; i < runs.Length; i++)
            {
                var (a, b) = runs[i];
                _cols[x][i] = new Run(a, b, topIds[x][i], bottomIds[x][i]);
                for (int y = a; y <= b; y++)
                {
                    int p = y * w + x;
                    _top[p] = topIds[x][i];
                    _bottom[p] = bottomIds[x][i];
                    _colStart[p] = a;
                    _colEnd[p] = b;
                }
            }
        }

        // 면 차례: 쪽 → 겹 차례 → 첫 줄. 번호를 그 차례로 바꾼다.
        var order = Enumerable.Range(0, faces.Count)
            .OrderBy(i => faces[i].Side).ThenBy(i => faces[i].Layer).ThenBy(i => Array.IndexOf(faces[i].Covers, true)).ToArray();
        var remap = new int[faces.Count];
        for (int k = 0; k < order.Length; k++) remap[order[k]] = k;
        for (int p = 0; p < n; p++)
        {
            if (_left[p] >= 0) _left[p] = remap[_left[p]];
            if (_right[p] >= 0) _right[p] = remap[_right[p]];
            if (_top[p] >= 0) _top[p] = remap[_top[p]];
            if (_bottom[p] >= 0) _bottom[p] = remap[_bottom[p]];
        }
        if (_back >= 0) _back = remap[_back];
        for (int y = 0; y < h; y++)
            for (int i = 0; i < _rows[y].Length; i++)
                _rows[y][i] = _rows[y][i] with { Face = remap[_rows[y][i].Face], OtherFace = remap[_rows[y][i].OtherFace] };
        for (int x = 0; x < w; x++)
            for (int i = 0; i < _cols[x].Length; i++)
                _cols[x][i] = _cols[x][i] with { Face = remap[_cols[x][i].Face], OtherFace = remap[_cols[x][i].OtherFace] };

        _faces.Clear();
        foreach (int i in order)
        {
            var (side, layer, covers) = faces[i];
            _faces.Add(new PixelModelFace(side, layer, covers, NewCanvas(side, Depth)));
        }
        foreach (var side in Enum.GetValues<PixelModelSide>())
        {
            int k = 1;
            foreach (var f in _faces.Where(f => f.Side == side)) f.Number = k++;
        }
        Inherit(old);
        foreach (var f in inner) _faces.Add(InnerFace(f.Side, f.Layer, f.Mask!));
        AnalyseComponents();
    }

    private static int[] Filled(int n)
    {
        var a = new int[n];
        Array.Fill(a, -1);
        return a;
    }

    /// <summary>한 줄의 덩어리들(이어진 채운 칸의 시작·끝, 앞에서부터).</summary>
    private static (int A, int B)[] Runs(int length, Func<int, bool> solid)
    {
        var list = new List<(int, int)>();
        int start = -1;
        for (int i = 0; i <= length; i++)
        {
            bool s = i < length && solid(i);
            if (s && start < 0) start = i;
            else if (!s && start >= 0)
            {
                list.Add((start, i - 1));
                start = -1;
            }
        }
        return [.. list];
    }

    /// <summary>
    /// 줄마다 덩어리를 겹 차례(<paramref name="layerOf"/>)로 나누고, 같은 차례 덩어리를 모두 한 면으로 묶는다 — 그 쪽에서 한꺼번에 보이는 것(차례 0)은
    /// 떨어져 있어도(계단처럼 이어진 원 테두리, 위아래로 떨어진 두 덩어리) 한 캔버스이고, 다른 덩어리 뒤에 숨은 것은 차례마다 한 캔버스.
    /// 돌려주는 것은 줄마다 덩어리별 면 번호(<paramref name="faces"/> 안 번호, 아직 차례를 맞추기 전).
    /// </summary>
    private static int[][] Group((int A, int B)[][] lines, Func<(int A, int B)[], int, int> layerOf, PixelModelSide side, int coverLength,
        List<(PixelModelSide, int, bool[])> faces)
    {
        var ids = new int[lines.Length][];
        var faceOf = new Dictionary<int, int>();
        for (int l = 0; l < lines.Length; l++)
        {
            var runs = lines[l];
            ids[l] = new int[runs.Length];
            for (int i = 0; i < runs.Length; i++)
            {
                int layer = layerOf(runs, i);
                if (!faceOf.TryGetValue(layer, out int face))
                {
                    face = faces.Count;
                    faceOf[layer] = face;
                    faces.Add((side, layer, new bool[coverLength]));
                }
                faces[face].Item3[l] = true;
                ids[l][i] = face;
            }
        }
        return ids;
    }

    /// <summary>예전 면의 캔버스를 가장 많이 겹치는 새 면(같은 쪽)으로 넘긴다. 아무 데도 가지 못한 그린 캔버스는 남겨 둔다.</summary>
    private void Inherit(List<PixelModelFace> old)
    {
        var pairs = new List<(int Score, int New, int Old)>();
        for (int i = 0; i < _faces.Count; i++)
            for (int j = 0; j < old.Count; j++)
            {
                var (nf, of) = (_faces[i], old[j]);
                if (nf.Side != of.Side || nf.Covers.Length != of.Covers.Length) continue;
                int shared = 0;
                for (int l = 0; l < nf.Covers.Length; l++)
                    if (nf.Covers[l] && of.Covers[l]) shared++;
                if (shared == 0) continue;
                pairs.Add((shared * 4 + (nf.Layer == of.Layer ? 2 : 0), i, j));
            }
        var usedNew = new bool[_faces.Count];
        var usedOld = new bool[old.Count];
        foreach (var (_, i, j) in pairs.OrderByDescending(p => p.Score).ThenBy(p => p.New).ThenBy(p => p.Old))
        {
            if (usedNew[i] || usedOld[j]) continue;
            usedNew[i] = usedOld[j] = true;
            _faces[i].Canvas = old[j].Canvas;
            _faces[i].Guides = old[j].Guides;
            _faces[i].Reach = old[j].Reach;
            _faces[i].FollowEdge = old[j].FollowEdge;
        }
        _retired.Clear();
        for (int j = 0; j < old.Count && _retired.Count < MaxRetired; j++)
            if (!usedOld[j] && old[j].IsDrawn) _retired.Add(old[j]);
    }

    /// <summary>정면 덩어리(상하좌우로 이어짐)마다 둥근지(상자에 꼭 맞는 타원과 거의 같은지)와 가장 넓은 가로 덩어리의 반지름.</summary>
    private void AnalyseComponents()
    {
        int w = Width, h = Height;
        _component = Filled(w * h);
        var round = new List<bool>();
        var radius = new List<float>();
        var stack = new Stack<int>();
        var cells = new List<int>();
        for (int start = 0; start < w * h; start++)
        {
            if (_component[start] >= 0 || !_solid[start]) continue;
            int id = round.Count;
            cells.Clear();
            _component[start] = id;
            stack.Push(start);
            int minX = w, minY = h, maxX = -1, maxY = -1;
            float maxR = 0.5f;
            while (stack.Count > 0)
            {
                int p = stack.Pop();
                cells.Add(p);
                int x = p % w, y = p / w;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                maxR = Math.Max(maxR, (_runEnd[p] - _runStart[p] + 1) / 2f);
                foreach (int q in Neighbours(p, x, y, w, h))
                    if (_component[q] < 0 && _solid[q])
                    {
                        _component[q] = id;
                        stack.Push(q);
                    }
            }
            round.Add(IsRound(cells, w, minX, minY, maxX, maxY));
            radius.Add(maxR);
        }
        _round = [.. round];
        _maxRadius = [.. radius];
    }

    private static IEnumerable<int> Neighbours(int p, int x, int y, int w, int h)
    {
        if (x > 0) yield return p - 1;
        if (x < w - 1) yield return p + 1;
        if (y > 0) yield return p - w;
        if (y < h - 1) yield return p + w;
    }

    private static bool IsRound(List<int> cells, int w, int minX, int minY, int maxX, int maxY)
    {
        int bw = maxX - minX + 1, bh = maxY - minY + 1;
        if (bw < 3 || bh < 3) return false;
        double cx = (minX + maxX + 1) / 2.0, cy = (minY + maxY + 1) / 2.0, rx = bw / 2.0, ry = bh / 2.0;
        bool InEllipse(int x, int y)
        {
            double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
            return dx * dx + dy * dy <= 1;
        }
        int ellipse = 0;
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (InEllipse(x, y)) ellipse++;
        int inside = cells.Count(p => InEllipse(p % w, p / w));
        return inside / (double)(cells.Count + ellipse - inside) >= RoundOverlap;
    }

    /// <summary>정면 덩어리가 자동 모양에서 둥글게 되는지(정면 칸 <paramref name="x"/>, <paramref name="y"/>가 든 덩어리, 빈 칸이면 false).</summary>
    public bool IsRoundAt(int x, int y)
        => Front.Contains(x, y) && _component[y * Width + x] is var c and >= 0 && _round[c];

    // ───────────── 덩어리 만들기 ─────────────

    /// <summary>지금 그림으로 쌓은 칸과 면마다 색.</summary>
    public PixelModelSolid Build()
    {
        int w = Width, h = Height, d = Depth;
        _pairExtents.Clear();
        var drawn = new bool[_faces.Count][];
        for (int i = 0; i < _faces.Count; i++)
        {
            var f = _faces[i];
            drawn[i] = new bool[f.Covers.Length];
            for (int l = 0; l < f.Covers.Length; l++) drawn[i][l] = f.LineDrawn(l);
        }
        // 줄마다 그 줄을 그린 옆면(같은 줄을 생략한 면이 따름), 세로줄마다 그린 윗면·아랫면
        var sideRows = new int[h][];
        for (int y = 0; y < h; y++)
            sideRows[y] = [.. Enumerable.Range(0, _faces.Count).Where(i => _faces[i].Side is PixelModelSide.Left or PixelModelSide.Right && drawn[i][y])];
        var vertCols = new int[w][];
        for (int x = 0; x < w; x++)
            vertCols[x] = [.. Enumerable.Range(0, _faces.Count).Where(i => _faces[i].IsVertical && drawn[i][x])];
        // 정면·뒷면이 깊이를 나눠 맡는다: 정면 몫 깊이까지는 정면 그림, 그 뒤는 뒷면 그림(뒷면을 그리지 않은 줄은 정면 그림 그대로)
        int backFrom = BackFrom;

        var filled = new bool[w * h * d];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = y * w + x;
                if (!_solid[p]) continue;
                var r = Rule(p, drawn, sideRows, vertCols);
                bool frontHas = Front.Pixels[p].A > 0;
                bool backHas = r.BackRow ? _faces[_back].At(y, x).A > 0 : frontHas;
                for (int z = 0; z < d; z++)
                {
                    bool ok;
                    if (!r.Side && !r.Vert) ok = Auto(p, x, z);
                    else
                    {
                        ok = true;
                        if (r.OwnSide) ok = (!r.UseL || _faces[r.Lf].At(y, z).A > 0) && (!r.UseR || _faces[r.Rf].At(y, z).A > 0);
                        else if (r.Side) ok = Any(sideRows[y], y, z);
                        if (ok && r.Vert)
                            ok = r.OwnVert
                                ? (!r.UseT || _faces[r.Tf].At(x, z).A > 0) && (!r.UseB || _faces[r.Bf].At(x, z).A > 0)
                                : Any(vertCols[x], x, z);
                    }
                    if (ok) ok = z < backFrom ? frontHas : backHas;
                    filled[(z * h + y) * w + x] = ok;
                }
            }
        // 3D 도형: 캔버스 덩어리 밖 칸만 도형 번호(겹치면 나중 도형)
        short[]? owner = null;
        for (int i = 0; i < Primitives.Count; i++)
        {
            var s = Primitives[i];
            for (int z = Math.Max(0, s.Z); z < Math.Min(d, s.Z + s.Thickness); z++)
                for (int y = Math.Max(0, s.Y); y < Math.Min(h, s.Y + s.Height); y++)
                    for (int x = Math.Max(0, s.X); x < Math.Min(w, s.X + s.Width); x++)
                    {
                        int k = (z * h + y) * w + x;
                        if (filled[k] || !s.Contains(x, y, z)) continue;
                        owner ??= CreateOwner(w * h * d);
                        owner[k] = (short)i;
                    }
        }
        return new PixelModelSolid(this, filled, owner, drawn, sideRows, vertCols);
    }

    private static short[] CreateOwner(int length)
    {
        var owner = new short[length];
        Array.Fill(owner, (short)-1);
        return owner;
    }

    /// <summary>정면 몫 깊이(그 깊이부터 뒷면 그림을 따름).</summary>
    private int BackFrom => Shares(FrontReach, _faces[_back].Reach, Depth).A;

    /// <summary>
    /// 정면 칸 하나의 깊이 규칙: 어느 옆면(Lf·Rf)·윗면·아랫면(Tf·Bf)이 그 칸의 깊이를 깎는지(맞은편 두 면을 다 그렸으면 몫으로 나눠 한쪽만),
    /// 그 줄을 다른 면이 그렸는지(Side·Vert — 둘 다 없으면 자동 모양), 뒷면을 그린 줄인지(BackRow). 칸 덩어리와 매끈한 표면이 같이 쓴다.
    /// </summary>
    private readonly record struct CellRule(int Lf, int Rf, int Tf, int Bf, bool OwnSide, bool OwnVert, bool UseL, bool UseR, bool UseT, bool UseB, bool Side, bool Vert, bool BackRow);

    private CellRule Rule(int p, bool[][] drawn, int[][] sideRows, int[][] vertCols)
    {
        int x = p % Width, y = p / Width;
        int lf = _left[p], rf = _right[p], tf = _top[p], bf = _bottom[p];
        bool ownL = drawn[lf][y], ownR = drawn[rf][y], ownT = drawn[tf][x], ownB = drawn[bf][x];
        // 맞은편 두 면을 다 그린 덩어리: 한쪽 끝에서 그 면 몫만큼은 그 면만, 맞은편 끝에서 맞은편 몫만큼은 맞은편만, 사이는 둘 다
        bool useL = ownL, useR = ownR, useT = ownT, useB = ownB;
        if (ownL && ownR)
        {
            var (c1, c2) = Cuts(false, lf, rf, _runStart[p], _runEnd[p]);
            if (x < c1) useR = false;
            else if (x >= c2) useL = false;
        }
        if (ownT && ownB)
        {
            var (c1, c2) = Cuts(true, tf, bf, _colStart[p], _colEnd[p]);
            if (y < c1) useB = false;
            else if (y >= c2) useT = false;
        }
        return new CellRule(lf, rf, tf, bf, ownL || ownR, ownT || ownB, useL, useR, useT, useB,
            ownL || ownR || sideRows[y].Length > 0, ownT || ownB || vertCols[x].Length > 0, drawn[_back][y]);
    }

    /// <summary>
    /// 맞은편 두 면(<paramref name="first"/> = 왼쪽·위, <paramref name="second"/> = 오른쪽·아래)이 함께 그린 덩어리(<paramref name="start"/>~<paramref name="end"/>)를
    /// 나누는 자리: Cut1 앞은 앞쪽 면만, Cut2부터는 뒤쪽 면만, 사이는 둘 다(덩어리 방향 칸 좌표 — 덩어리 밖일 수 있음).
    /// 평평하게(기본)면 두 면이 함께 그린 모든 덩어리를 합친 범위에서 한 자리, 면 끝 따라(<see cref="PixelModelFace.FollowEdge"/>)면 이 덩어리 끝에서 센다.
    /// </summary>
    private (int Cut1, int Cut2) Cuts(bool vertical, int first, int second, int start, int end)
    {
        var (from, to) = _faces[first].FollowEdge || _faces[second].FollowEdge ? (start, end) : PairExtent(vertical, first, second) ?? (start, end);
        var (a, b) = Shares(_faces[first].Reach, _faces[second].Reach, to - from + 1);
        return (from + a, to + 1 - b);
    }

    /// <summary>맞은편 두 면이 함께 그린(두 면 다 그 줄을 그린) 덩어리를 모두 합친 범위(덩어리 방향 칸 좌표, 없으면 null) — 만들 때마다 한 번 셈.</summary>
    private (int From, int To)? PairExtent(bool vertical, int first, int second)
    {
        if (_pairExtents.TryGetValue((vertical, first, second), out var cached)) return cached;
        var lines = vertical ? _cols : _rows;
        (int From, int To)? range = null;
        for (int line = 0; line < lines.Length; line++)
        {
            if (!_faces[first].LineDrawn(line) || !_faces[second].LineDrawn(line)) continue;
            foreach (var run in lines[line])
                if (run.Face == first && run.OtherFace == second)
                    range = range is { } r ? (Math.Min(r.From, run.Start), Math.Max(r.To, run.End)) : (run.Start, run.End);
        }
        return _pairExtents[(vertical, first, second)] = range;
    }

    /// <summary><see cref="PairExtent"/> 셈 저장(캔버스가 바뀌면 달라지므로 덩어리를 만들거나 몫을 셀 때마다 비움).</summary>
    private readonly Dictionary<(bool Vertical, int First, int Second), (int From, int To)?> _pairExtents = [];

    private bool Any(int[] faces, int line, int z)
    {
        foreach (int f in faces)
            if (_faces[f].At(line, z).A > 0) return true;
        return false;
    }

    /// <summary>
    /// 길이 <paramref name="length"/>인 덩어리를 맞은편 두 면이 둘 다 그렸을 때 각자 맡는 칸 수(<paramref name="a"/>·<paramref name="b"/> = 두 면의
    /// <see cref="PixelModelFace.Reach"/> — 둘 다 자동이면 반씩, 앞쪽(왼쪽·위·정면)이 하나 더, 한쪽만 정하면 맞은편이 나머지).
    /// </summary>
    private static (int A, int B) Shares(int? a, int? b, int length)
    {
        if (a is null && b is null)
        {
            int half = (length + 1) / 2;
            return (half, length - half);
        }
        if (b is null)
        {
            int ac = Math.Min(a!.Value, length);
            return (ac, length - ac);
        }
        if (a is null)
        {
            int bc = Math.Min(b.Value, length);
            return (length - bc, bc);
        }
        int first = Math.Min(a.Value, length);
        return (first, Math.Min(b.Value, length - first));
    }

    /// <summary>
    /// 면 <paramref name="face"/>가 맞은편 면과 함께 그린 덩어리에서 맡는 칸 수(그런 덩어리 가운데 가장 많은 것): 옆면은 가로 덩어리, 윗면·아랫면은 세로 덩어리,
    /// 뒷면은 깊이(맞은편 = 정면). 이 면을 그리지 않았거나 맞은편도 그린 덩어리가 없으면 null.
    /// </summary>
    public int? Share(PixelModelFace face)
    {
        int fi = _faces.IndexOf(face);
        if (fi < 0) return null;
        if (face.IsBack) return face.IsDrawn ? Shares(FrontReach, face.Reach, Depth).B : null;
        _pairExtents.Clear();
        bool first = face.Side is PixelModelSide.Left or PixelModelSide.Top;
        var lines = face.IsVertical ? _cols : _rows;
        int? best = null;
        for (int l = 0; l < lines.Length; l++)
        {
            if (!face.LineDrawn(l)) continue;
            foreach (var run in lines[l])
            {
                if ((first ? run.Face : run.OtherFace) != fi) continue;
                int other = first ? run.OtherFace : run.Face;
                if (!_faces[other].LineDrawn(l)) continue;
                // 이 덩어리에서 이 면만 맡는 칸(평평하게면 판이 덩어리 밖이라 0일 수 있음 — 가장 많은 덩어리)
                var (c1, c2) = first ? Cuts(face.IsVertical, fi, other, run.Start, run.End) : Cuts(face.IsVertical, other, fi, run.Start, run.End);
                int len = run.End - run.Start + 1;
                best = Math.Max(best ?? 0, first ? Math.Clamp(c1 - run.Start, 0, len) : Math.Clamp(run.End + 1 - c2, 0, len));
            }
        }
        return best;
    }

    /// <summary>
    /// 면 <paramref name="face"/>(null = 정면)가 맞은편 면과 나누는 길이(칸 수): 평평하게면 두 면이 함께 그린 범위, 면 끝 따라면 가장 긴 덩어리, 정면·뒷면은 깊이.
    /// 맞은편과 함께 그린 곳이 없으면 null. 맡는 칸을 이보다 크게 정해도 이만큼만 맡는다.
    /// </summary>
    public int? ShareLength(PixelModelFace? face)
    {
        if (face is null || face.IsBack) return _back >= 0 && _faces[_back].IsDrawn ? Depth : null;
        int fi = _faces.IndexOf(face);
        if (fi < 0) return null;
        _pairExtents.Clear();
        bool first = face.Side is PixelModelSide.Left or PixelModelSide.Top;
        var lines = face.IsVertical ? _cols : _rows;
        int? best = null;
        for (int l = 0; l < lines.Length; l++)
        {
            if (!face.LineDrawn(l)) continue;
            foreach (var run in lines[l])
            {
                if ((first ? run.Face : run.OtherFace) != fi) continue;
                int other = first ? run.OtherFace : run.Face;
                if (!_faces[other].LineDrawn(l)) continue;
                var (from, to) = face.FollowEdge || _faces[other].FollowEdge
                    ? (run.Start, run.End)
                    : PairExtent(face.IsVertical, first ? fi : other, first ? other : fi) ?? (run.Start, run.End);
                best = Math.Max(best ?? 0, to - from + 1);
            }
        }
        return best;
    }

    /// <summary>뒷면을 그렸을 때 정면이 맡는 깊이(<see cref="FrontReach"/>, 뒷면을 그리지 않았으면 null).</summary>
    public int? FrontShare() => _back >= 0 && _faces[_back].IsDrawn ? Shares(FrontReach, _faces[_back].Reach, Depth).A : null;

    /// <summary>옆면·윗면을 모두 생략한 칸의 자동 모양.</summary>
    private bool Auto(int p, int x, int z)
    {
        var shape = Shape == PixelModelShape.Auto ? (_round[_component[p]] ? PixelModelShape.Round : PixelModelShape.Straight) : Shape;
        int thick = AutoDepth > 0 ? Math.Min(AutoDepth, Depth) : Depth;
        if (shape == PixelModelShape.Straight)
        {
            int start = (Depth - thick) / 2;
            return z >= start && z < start + thick;
        }
        int a = _runStart[p], b = _runEnd[p];
        float r = (b - a + 1) / 2f, dx = x + 0.5f - (a + b + 1) / 2f;
        float scale = thick / 2f / _maxRadius[_component[p]];
        float half = MathF.Max(0.5f, MathF.Sqrt(MathF.Max(0, r * r - dx * dx)) * scale);
        return MathF.Abs(z + 0.5f - Depth / 2f) <= half;
    }

    internal int LeftFace(int x, int y) => _left[y * Width + x];
    internal int RightFace(int x, int y) => _right[y * Width + x];
    internal int TopFace(int x, int y) => _top[y * Width + x];
    internal int BottomFace(int x, int y) => _bottom[y * Width + x];
    internal int BackFace => _back;

    /// <summary>칸의 바탕 색: 정면 그림 색, 정면에 없고 뒷면에만 그린 칸이면 뒷면 색.</summary>
    internal Color32 BaseColor(int x, int y) => Front.Get(x, y) is { A: > 0 } c ? c : _faces[_back].At(y, x);

    /// <summary>
    /// 맞은편 두 면이 덩어리를 나눠 맡는 경계(<see cref="PixelModelSolid.Mesh"/>와 같은 좌표의 선분): 면 <paramref name="index"/>(−1 = 정면 — 뒷면과)와 그 맞은편이
    /// 둘 다 그린 덩어리마다 이 면 몫이 끝나는 곳(두 몫 사이가 남으면 맞은편 몫이 시작하는 곳도)의 칸 경계면 테두리. 옆면은 가로 덩어리를 자르는 세로 판,
    /// 윗면·아랫면은 세로 덩어리를 자르는 가로 판(둘 다 깊이 전체), 정면·뒷면은 정면 몫 깊이에서 정면 덩어리 모양. 나눠 맡는 곳이 없으면 빈 목록.
    /// </summary>
    public IReadOnlyList<(Vector3 A, Vector3 B)> ShareDivider(int index)
    {
        var segs = new List<(Vector3, Vector3)>();
        _pairExtents.Clear();
        if (_back < 0 || index >= _faces.Count) return segs;
        float ox = Width / 2f, oy = Height / 2f, oz = Depth / 2f;
        // 칸 좌표(x 오른쪽, y 아래, z 정면에서 뒤로) → 메시 좌표
        Vector3 P(float x, float y, float z) => new(x - ox, oy - y, oz - z);
        void Seg(Vector3 a, Vector3 b) => segs.Add((a, b));
        if (index < 0 || _faces[index].IsBack)
        {
            if (!_faces[_back].IsDrawn) return segs;
            float z = BackFrom;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (!Solid(x, y)) continue;
                    if (y == 0 || !Solid(x, y - 1)) Seg(P(x, y, z), P(x + 1, y, z));
                    if (y == Height - 1 || !Solid(x, y + 1)) Seg(P(x, y + 1, z), P(x + 1, y + 1, z));
                    if (x == 0 || !Solid(x - 1, y)) Seg(P(x, y, z), P(x, y + 1, z));
                    if (x == Width - 1 || !Solid(x + 1, y)) Seg(P(x + 1, y, z), P(x + 1, y + 1, z));
                }
            return segs;
        }
        var f = _faces[index];
        if (f.IsInner) return segs;
        bool vertical = f.IsVertical, first = f.Side is PixelModelSide.Left or PixelModelSide.Top;
        var lines = vertical ? _cols : _rows;
        // 줄마다 경계 자리(덩어리 방향 칸 좌표 — 덩어리 안에 드는 것만)
        var bounds = new HashSet<int>[lines.Length];
        for (int line = 0; line < lines.Length; line++)
        {
            bounds[line] = [];
            foreach (var run in lines[line])
            {
                if ((first ? run.Face : run.OtherFace) != index) continue;
                int other = first ? run.OtherFace : run.Face;
                if (other < 0 || !f.LineDrawn(line) || !_faces[other].LineDrawn(line)) continue;
                var (c1, c2) = first ? Cuts(vertical, index, other, run.Start, run.End) : Cuts(vertical, other, index, run.Start, run.End);
                if (c1 > run.Start && c1 <= run.End) bounds[line].Add(c1);
                if (c2 != c1 && c2 > run.Start && c2 <= run.End) bounds[line].Add(c2);
            }
        }
        float d = Depth;
        for (int line = 0; line < lines.Length; line++)
            foreach (int b in bounds[line])
            {
                // 판 한 칸 폭(줄 line ~ line + 1)을 깊이 전체로: 앞·뒤 끝 변, 이웃 줄에 같은 경계가 없으면 그쪽 변
                bool before = line > 0 && bounds[line - 1].Contains(b), after = line + 1 < lines.Length && bounds[line + 1].Contains(b);
                if (vertical)
                {
                    Seg(P(line, b, 0), P(line + 1, b, 0));
                    Seg(P(line, b, d), P(line + 1, b, d));
                    if (!before) Seg(P(line, b, 0), P(line, b, d));
                    if (!after) Seg(P(line + 1, b, 0), P(line + 1, b, d));
                }
                else
                {
                    Seg(P(b, line, 0), P(b, line + 1, 0));
                    Seg(P(b, line, d), P(b, line + 1, d));
                    if (!before) Seg(P(b, line, 0), P(b, line, d));
                    if (!after) Seg(P(b, line + 1, 0), P(b, line + 1, d));
                }
            }
        return segs;
    }

    /// <summary>
    /// 몫 이름표 자리(<see cref="ShareDivider"/>와 같은 메시 좌표): 면 <paramref name="index"/>(−1 = 정면)와 나눠 맡는 맞은편 면마다, 그 면이 맡는 칸들의 가운데.
    /// 옆면·위·아래는 두 면이 함께 그린 덩어리마다 그 면 몫의 가운데를 평균(깊이는 가운데), 정면·뒷면은 깊이 몫의 가운데(정면 덩어리 가운데). 맡는 칸이 없는 면은 빠진다.
    /// </summary>
    public IReadOnlyList<(int Face, Vector3 At)> ShareLabels(int index)
    {
        var labels = new List<(int, Vector3)>();
        _pairExtents.Clear();
        if (_back < 0 || index >= _faces.Count) return labels;
        float ox = Width / 2f, oy = Height / 2f, oz = Depth / 2f;
        Vector3 P(float x, float y, float z) => new(x - ox, oy - y, oz - z);
        if (index < 0 || _faces[index].IsBack)
        {
            if (!_faces[_back].IsDrawn) return labels;
            var (a, b) = Shares(FrontReach, _faces[_back].Reach, Depth);
            float sx = 0, sy = 0;
            int n = 0;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (Solid(x, y)) { sx += x + 0.5f; sy += y + 0.5f; n++; }
            if (n == 0) return labels;
            if (a > 0) labels.Add((-1, P(sx / n, sy / n, a / 2f)));
            if (b > 0) labels.Add((_back, P(sx / n, sy / n, Depth - b / 2f)));
            return labels;
        }
        var f = _faces[index];
        if (f.IsInner) return labels;
        bool vertical = f.IsVertical, first = f.Side is PixelModelSide.Left or PixelModelSide.Top;
        var lines = vertical ? _cols : _rows;
        // 면마다 맡은 칸 가운데의 합(덩어리 방향·줄 방향)과 수
        var sums = new Dictionary<int, (float Along, float Line, int Count)>();
        void Add(int face, int from, int to, int line)
        {
            if (to <= from) return;
            var s = sums.GetValueOrDefault(face);
            sums[face] = (s.Along + (from + to) / 2f, s.Line + line + 0.5f, s.Count + 1);
        }
        for (int line = 0; line < lines.Length; line++)
            foreach (var run in lines[line])
            {
                if ((first ? run.Face : run.OtherFace) != index) continue;
                int other = first ? run.OtherFace : run.Face;
                if (other < 0 || !f.LineDrawn(line) || !_faces[other].LineDrawn(line)) continue;
                var (c1, c2) = Cuts(vertical, run.Face, run.OtherFace, run.Start, run.End);
                Add(run.Face, run.Start, Math.Clamp(c1, run.Start, run.End + 1), line);
                Add(run.OtherFace, Math.Clamp(c2, run.Start, run.End + 1), run.End + 1, line);
            }
        foreach (var (face, s) in sums)
        {
            float along = s.Along / s.Count, across = s.Line / s.Count;
            labels.Add((face, vertical ? P(across, along, oz) : P(along, across, oz)));
        }
        return labels;
    }

    /// <summary>
    /// 캔버스(<paramref name="face"/>, null = 정면)를 그린 그림 <paramref name="cel"/>(null = 빈 그림)로 바꾼다 — 면이 지나지 않는 칸은 비움.
    /// 채움 ↔ 빔이 바뀐 칸은 맞은편과 둘 다 따르는 칸이 있을 때만 맞은편 면도 같이 비우거나 채운다(<see cref="LinkOpposite"/>).
    /// <paramref name="before"/>가 있으면 채움 ↔ 빔을 캔버스 대신 그 그림과 견준다(처음 고친 자동 면 — 칠해 둔 자동 모양을 고치기 전 모양으로 봄).
    /// 캔버스와 <paramref name="cel"/>은 크기가 같아야 한다. 캔버스 칸이 바뀌었으면 true.
    /// </summary>
    public bool ApplyCanvas(PixelModelFace? face, PixelImage? cel, PixelImage? before = null)
    {
        var target = face?.Canvas ?? Front;
        bool changed = false;
        var shapeEdits = new List<(int X, int Y, Color32 Color)>();
        for (int y = 0; y < target.Height; y++)
            for (int x = 0; x < target.Width; x++)
            {
                var c = face is null || face.Accepts(x, y) ? cel?.Get(x, y) ?? Color32.Transparent : Color32.Transparent;
                var old = target.Get(x, y);
                if ((before?.Get(x, y) ?? old).A > 0 != c.A > 0) shapeEdits.Add((x, y, c));
                if (old == c) continue;
                target.Set(x, y, c);
                changed = true;
            }
        if (shapeEdits.Count > 0) LinkOpposite(face, shapeEdits);
        return changed;
    }

    /// <summary>캔버스(<paramref name="face"/>, null = 정면)가 <paramref name="other"/>의 같은 캔버스(같은 번호의 면)와 같은지.</summary>
    public bool SameCanvas(PixelModel other, PixelModelFace? face)
    {
        if (face is null) return other.Front.ContentEquals(Front);
        int index = _faces.IndexOf(face);
        return index >= 0 && index < other.Faces.Count && other.Faces[index].Canvas.ContentEquals(face.Canvas);
    }

    /// <summary>
    /// 캔버스(<paramref name="face"/>, null = 정면)의 벡터 모양에서 지금 그림에 칠해져 있지 않은 칸을 빼고(<see cref="PixelModelGuide.Pruned"/>), 칸이 하나도 안 남은 모양은 지운다.
    /// 지운 칸은 벡터 모양에서 영영 빠진다(다른 그림으로 그 칸을 다시 칠해도 선이 다시 이어지지 않게). 고른 모양 번호 <paramref name="selected"/>(없으면 −1)를 지운 뒤 번호로 맞춰 돌려준다(그 모양을 지웠으면 −1).
    /// </summary>
    public int PruneGuides(PixelModelFace? face, int selected)
    {
        var image = face?.Canvas ?? Front;
        var guides = face?.Guides ?? FrontGuides;
        bool Painted(int x, int y) => image.Contains(x, y) && image.Get(x, y).A > 0;
        for (int i = guides.Count - 1; i >= 0; i--)
        {
            if (guides[i].Pruned(Painted) is { } kept) guides[i] = kept;
            else
            {
                guides.RemoveAt(i);
                if (selected == i) selected = -1;
                else if (selected > i) selected--;
            }
        }
        return selected;
    }

    /// <summary>
    /// 캔버스(<paramref name="face"/>, null = 정면) 칸의 모양을 고친 뒤(채움 ↔ 빔이 바뀐 칸 — <paramref name="changes"/>의 색 알파가 0이면 비움), 그 줄에서 같은 덩어리를
    /// 맞은편에서 함께 그린 면(왼쪽 ↔ 오른쪽, 위 ↔ 아래, 정면 ↔ 뒷면 — 둘 다 그 줄을 그렸을 때)의 같은 자리도 똑같이 비우거나 채운다 — 두 면이 정한 몫 사이에
    /// 둘 다 따르는 칸이 남을 때만(그 칸에 마지막에 고친 쪽 모양이 남게). 몫이 덩어리를 빈틈없이 나누면 각자 맡은 칸만 따르므로 옮기지 않는다. 채울 때 맞은편 칸이 이미 칠해져 있으면 그 색은 그대로. 정면 그림을 고쳤으면 true(<see cref="FrontChanged"/>를 부를 것).
    /// </summary>
    public bool LinkOpposite(PixelModelFace? face, IReadOnlyList<(int X, int Y, Color32 Color)> changes)
    {
        int fi = face is null ? -1 : _faces.IndexOf(face);
        if (face is not null && (fi < 0 || face.IsInner) || _back < 0) return false;
        bool frontChanged = false;
        foreach (var (cx, cy, color) in changes)
        {
            // 줄·깊이(뒷면·정면은 줄 = 가로줄, 깊이 자리 = 정면 x)
            var (line, z) = face is null ? (cy, cx) : face.FromCanvas(cx, cy);
            foreach (int gi in Partners(fi, line))
            {
                PixelImage target;
                int tx, ty;
                if (gi < 0)
                    (target, tx, ty) = (Front, z, line);
                else
                {
                    var g = _faces[gi];
                    (tx, ty) = g.CanvasPoint(line, z);
                    if (!g.Accepts(tx, ty)) continue;
                    target = g.Canvas;
                }
                if (!target.Contains(tx, ty)) continue;
                var now = target.Get(tx, ty);
                var next = color.A == 0 ? Color32.Transparent : now.A > 0 ? now : color;
                if (next == now) continue;
                target.Set(tx, ty, next);
                frontChanged |= gi < 0;
            }
        }
        return frontChanged;
    }

    /// <summary>
    /// 면 <paramref name="fi"/>(−1 = 정면)와 줄 <paramref name="line"/>의 덩어리를 맞은편에서 함께 그리고, 두 면이 둘 다 따르는 칸(맡는 몫 사이에 남는 칸)이 있는 면들(−1 = 정면).
    /// 몫이 덩어리를 빈틈없이 나누면(기본 반씩·한쪽만 정함) 두 면은 서로 다른 칸을 맡으므로 고친 모양을 옮기지 않는다.
    /// </summary>
    private IEnumerable<int> Partners(int fi, int line)
    {
        _pairExtents.Clear();
        var (frontShare, backShare) = Shares(FrontReach, _faces[_back].Reach, Depth);
        bool depthOverlap = frontShare + backShare < Depth;
        if (fi < 0)
        {
            if ((uint)line < (uint)Height && _faces[_back].LineDrawn(line) && depthOverlap) yield return _back;
            yield break;
        }
        var f = _faces[fi];
        if (f.IsBack)
        {
            if (depthOverlap) yield return -1;
            yield break;
        }
        var lines = f.IsVertical ? _cols : _rows;
        // 이 면이 그 줄을 다 지워 그리지 않은 줄이 되어도 맞은편은 같이 지운다
        if ((uint)line >= (uint)lines.Length) yield break;
        bool first = f.Side is PixelModelSide.Left or PixelModelSide.Top;
        foreach (var run in lines[line])
            if ((first ? run.Face : run.OtherFace) == fi && (first ? run.OtherFace : run.Face) is var gi and >= 0 && gi != fi && _faces[gi].LineDrawn(line)
                && Cuts(f.IsVertical, run.Face, run.OtherFace, run.Start, run.End) is var (c1, c2) && c1 < c2)
                yield return gi;
    }

    /// <summary>
    /// 서로 나눠 맡는 면 쌍(면 번호, −1 = 정면): 맞은편 두 면을 둘 다 그린 덩어리가 있는 쌍마다 하나 — 목록 몫 태그를 쌍끼리 같은 색으로 칠할 때.
    /// </summary>
    public IReadOnlyList<(int A, int B)> SharePairs()
    {
        var pairs = new HashSet<(int, int)>();
        void Scan(Run[][] lines)
        {
            for (int l = 0; l < lines.Length; l++)
                foreach (var run in lines[l])
                    if (run.OtherFace >= 0 && _faces[run.Face].LineDrawn(l) && _faces[run.OtherFace].LineDrawn(l)) pairs.Add((run.Face, run.OtherFace));
        }
        Scan(_rows);
        Scan(_cols);
        if (_faces[_back].IsDrawn) pairs.Add((-1, _back));
        return [.. pairs.OrderBy(p => p.Item1).ThenBy(p => p.Item2)];
    }

    /// <summary>저장해 둔 면 캔버스를 지금 면에 되돌린다(파일 읽기 — 맞추는 방법은 정면을 고칠 때와 같음, 크기가 다른 캔버스는 버림).</summary>
    internal void Restore(IEnumerable<(PixelModelSide Side, int Layer, bool[] Covers, PixelImage Canvas, List<PixelModelGuide> Guides, int? Reach, bool FollowEdge)> saved)
    {
        var old = new List<PixelModelFace>();
        foreach (var (side, layer, covers, canvas, guides, reach, followEdge) in saved)
        {
            var probe = NewCanvas(side, Depth);
            if (canvas.Width != probe.Width || canvas.Height != probe.Height || covers.Length != (side is PixelModelSide.Top or PixelModelSide.Bottom ? Width : Height)) continue;
            // 안쪽 면은 캔버스만(드러나는 칸은 덩어리를 만든 뒤 — ApplyInner)
            if (side == PixelModelSide.Front || side == PixelModelSide.Back && layer > 0) _inner[(side, layer)] = canvas;
            else old.Add(new PixelModelFace(side, layer, covers, canvas, guides) { Reach = reach, FollowEdge = followEdge });
        }
        Analyse(old);
    }

    /// <summary>저장할 면: 지금 면과 남겨 둔(사라진) 면 중 그린 것, 칠한 안쪽 면 캔버스(지금 드러나지 않아도).</summary>
    internal IEnumerable<PixelModelFace> SavedFaces => _faces.Concat(_retired).Where(f => !f.IsInner && f.IsDrawn)
        .Concat(_inner.Where(e => !e.Value.IsRegionEmpty(e.Value.Bounds))
            .Select(e => new PixelModelFace(e.Key.Side, e.Key.Layer, Enumerable.Repeat(true, Height).ToArray(), e.Value)));

    /// <summary>파일에서 읽은 정면 벡터 모양.</summary>
    internal void RestoreFrontGuides(List<PixelModelGuide> guides) => FrontGuides = guides;

    /// <summary>곧은 선이 하나라도 쓰이는지(정면이나 그린 면 — 없으면 칸 그대로의 각진 덩어리, <see cref="PixelModelSolid.Mesh"/>).</summary>
    public bool HasGuides => FrontGuides.Count > 0 || _faces.Any(f => !f.IsInner && f.Guides.Count > 0 && f.IsDrawn);

    /// <summary>
    /// 덩어리에서 정면·뒷면 안쪽 면이 드러나는 칸: 정면 칸마다 깊이 방향 칸 줄이 몇 토막으로 갈라졌는지 보고, 앞에서 센 k번째(1부터) 토막의 앞면은 '정면 · 안쪽 k',
    /// 뒤에서 센 k번째 토막의 뒷면은 '뒤 · 안쪽 k'(뒷면 캔버스처럼 좌우 뒤집힘). 옆·위·아래에서 깊이 가운데를 파내면 생긴다. 정면 안쪽 → 뒤 안쪽, 겹 차례 순서.
    /// </summary>
    public IReadOnlyList<(PixelModelSide Side, int Layer, bool[] Mask)> InnerLayers(PixelModelSolid solid)
    {
        ArgumentNullException.ThrowIfNull(solid);
        int w = Width, h = Height, d = Depth;
        var masks = new SortedDictionary<(PixelModelSide Side, int Layer), bool[]>(
            Comparer<(PixelModelSide Side, int Layer)>.Create((a, b) => a.Side != b.Side ? (a.Side == PixelModelSide.Front ? -1 : 1) : a.Layer.CompareTo(b.Layer)));
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int runs = 0;
                for (int z = 0; z < d; z++)
                    if (solid.Filled(x, y, z) && (z == 0 || !solid.Filled(x, y, z - 1))) runs++;
                for (int k = 1; k < runs; k++)
                {
                    Mask(PixelModelSide.Front, k)[y * w + x] = true;
                    Mask(PixelModelSide.Back, k)[y * w + w - 1 - x] = true;
                }
            }
        return [.. masks.Select(e => (e.Key.Side, e.Key.Layer, e.Value))];

        bool[] Mask(PixelModelSide side, int layer)
        {
            if (!masks.TryGetValue((side, layer), out var m)) masks[(side, layer)] = m = new bool[w * h];
            return m;
        }
    }

    /// <summary>안쪽 면을 <paramref name="layers"/>(<see cref="InnerLayers"/>)로 바꾼다(면 목록 맨 뒤, 캔버스는 쪽·겹 차례마다 이어감). 바뀐 것이 있었는지.</summary>
    public bool ApplyInner(IReadOnlyList<(PixelModelSide Side, int Layer, bool[] Mask)> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var now = _faces.Where(f => f.IsInner).ToList();
        if (now.Count == layers.Count && now.Zip(layers).All(p => p.First.Side == p.Second.Side && p.First.Layer == p.Second.Layer
                && p.First.Mask!.AsSpan().SequenceEqual(p.Second.Mask)))
            return false;
        _faces.RemoveAll(f => f.IsInner);
        foreach (var (side, layer, mask) in layers)
            if (mask.Length == Width * Height) _faces.Add(InnerFace(side, layer, mask));
        return true;
    }

    /// <summary>안쪽 면 칸 (<paramref name="cx"/>, <paramref name="cy"/>)이 가리키는 3D 칸: 그 쪽에서 센 겹 차례째 토막의 그 쪽 끝 칸(없으면 null).</summary>
    private static (int X, int Y, int Z)? InnerCell(PixelModelSolid solid, PixelModelFace face, int cx, int cy)
    {
        bool front = face.Side == PixelModelSide.Front;
        int d = solid.Depth, x = front ? cx : solid.Width - 1 - cx, k = -1;
        if ((uint)x >= (uint)solid.Width || (uint)cy >= (uint)solid.Height) return null;
        for (int i = 0; i < d; i++)
        {
            int z = front ? i : d - 1 - i;
            if (solid.Filled(x, cy, z) && (i == 0 || !solid.Filled(x, cy, front ? z - 1 : z + 1)) && ++k == face.Layer) return (x, cy, z);
        }
        return null;
    }

    /// <summary>안쪽 면 캔버스의 색(<paramref name="layer"/>번째 토막, 정면 칸 x, y — 칠하지 않았으면 null).</summary>
    internal Color32? InnerColor(PixelModelSide side, int layer, int x, int y)
        => _inner.TryGetValue((side, layer), out var canvas) && canvas.Width == Width && canvas.Height == Height
           && canvas.Get(side == PixelModelSide.Front ? x : Width - 1 - x, y) is { A: > 0 } c ? c : null;

    /// <summary>
    /// 면 <paramref name="face"/> 쪽에서 본 덩어리(그 면의 캔버스 좌표 — 그 면이 지나는 줄만, 그 면의 덩어리만): 생략한 줄은 무엇이 만들어지는지 흐리게 보이고,
    /// '자동 모양 넣기'가 이 그림을 캔버스에 넣는다.
    /// </summary>
    public PixelImage View(PixelModelSolid solid, PixelModelFace face)
    {
        ArgumentNullException.ThrowIfNull(solid);
        int fi = _faces.IndexOf(face);
        if (fi < 0) throw new ArgumentException(null, nameof(face));
        var image = NewCanvas(face.Side, Depth);
        if (face.IsInner)
        {
            // 안쪽 면: 드러나는 칸마다 그 토막 끝 칸의 지금 색
            int dir = face.Side == PixelModelSide.Front ? PixelModelSolid.FrontDir : PixelModelSolid.Back;
            for (int cy = 0; cy < image.Height; cy++)
                for (int cx = 0; cx < image.Width; cx++)
                    if (face.Accepts(cx, cy) && InnerCell(solid, face, cx, cy) is { } c) image.Set(cx, cy, solid.FaceColor(c.X, c.Y, c.Z, dir));
            return image;
        }
        int d = Depth;
        for (int line = 0; line < face.Covers.Length; line++)
        {
            if (!face.Covers[line]) continue;
            if (face.IsBack)
            {
                // 뒤에서 처음 닿는 칸(뒷면의 '깊이' 자리 = 정면 x)
                for (int x = 0; x < Width; x++)
                    for (int z = d - 1; z >= 0; z--)
                        if (solid.Filled(x, line, z))
                        {
                            var (cx, cy) = face.CanvasPoint(line, x);
                            image.Set(cx, cy, solid.FaceColor(x, line, z, PixelModelSolid.Back));
                            break;
                        }
                continue;
            }
            if (face.IsVertical)
            {
                bool top = face.Side == PixelModelSide.Top;
                foreach (var run in _cols[line])
                {
                    if ((top ? run.Face : run.OtherFace) != fi) continue;
                    for (int z = 0; z < d; z++)
                        for (int k = 0; k <= run.End - run.Start; k++)
                        {
                            int y = top ? run.Start + k : run.End - k;
                            if (!solid.Filled(line, y, z)) continue;
                            var (cx, cy) = face.CanvasPoint(line, z);
                            image.Set(cx, cy, solid.FaceColor(line, y, z, top ? PixelModelSolid.Up : PixelModelSolid.Down));
                            break;
                        }
                }
                continue;
            }
            foreach (var run in _rows[line])
            {
                bool left = face.Side == PixelModelSide.Left;
                if ((left ? run.Face : run.OtherFace) != fi) continue;
                for (int z = 0; z < d; z++)
                    for (int k = 0; k <= run.End - run.Start; k++)
                    {
                        int x = left ? run.Start + k : run.End - k;
                        if (!solid.Filled(x, line, z)) continue;
                        var (cx, cy) = face.CanvasPoint(line, z);
                        image.Set(cx, cy, solid.FaceColor(x, line, z, left ? PixelModelSolid.LeftDir : PixelModelSolid.RightDir));
                        break;
                    }
            }
        }
        return image;
    }

    /// <summary>
    /// 면 하나를 드러나는 자리로 나눈 것(줄 표시 — 길이 = <see cref="PixelModelFace.Covers"/>): 옆면은 덩어리 끝 칸의 x, 윗면·아랫면은 맨 위·아래 칸의 y를 보고,
    /// 그 높이가 같은 줄끼리 한 묶음(떨어진 줄이라도 높이가 같으면 같은 면). 높이가 다르면 한 칸 차이(계단지는 둥근 둘레)라도 다른 묶음.
    /// 뒷면이거나 묶음이 하나뿐이면 빈 목록. 줄 순서.
    /// </summary>
    public IReadOnlyList<bool[]> Surfaces(PixelModelFace face)
    {
        int fi = _faces.IndexOf(face);
        if (fi < 0 || face.IsBack || face.IsInner) return [];
        var level = new int[face.Covers.Length];
        Array.Fill(level, -1);
        foreach (var (x, y) in EdgeCells(face))
            level[face.IsVertical ? x : y] = face.IsVertical ? y : x;
        return GroupByHeight(level, null, joinSteps: false);
    }

    /// <summary>
    /// 칸(또는 줄)마다의 높이 <paramref name="a"/>(와 <paramref name="b"/>, −1 = 없음)로 묶는다: 높이가 같은 것끼리 한 묶음, <paramref name="joinSteps"/>면 높이가 한 칸씩 이어지는 것끼리도 한 묶음
    /// (자리는 보지 않음 — 떨어져 있어도 같은 높이면 같은 면). 묶음마다 표시 배열, 묶음이 하나뿐이면 빈 목록.
    /// </summary>
    private static IReadOnlyList<bool[]> GroupByHeight(int[] a, int[]? b, bool joinSteps = true)
    {
        var keys = new List<(int A, int B)>();
        for (int i = 0; i < a.Length; i++)
            if (a[i] >= 0 && !keys.Contains((a[i], b?[i] ?? 0))) keys.Add((a[i], b?[i] ?? 0));
        var root = Enumerable.Range(0, keys.Count).ToArray();
        int Find(int k) => root[k] == k ? k : root[k] = Find(root[k]);
        for (int i = 0; joinSteps && i < keys.Count; i++)
            for (int j = i + 1; j < keys.Count; j++)
                if (Math.Abs(keys[i].A - keys[j].A) <= 1 && Math.Abs(keys[i].B - keys[j].B) <= 1) root[Find(j)] = Find(i);
        var index = new Dictionary<int, int>();
        var groups = new List<bool[]>();
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] < 0) continue;
            int r = Find(keys.IndexOf((a[i], b?[i] ?? 0)));
            if (!index.TryGetValue(r, out int g))
            {
                index[r] = g = groups.Count;
                groups.Add(new bool[a.Length]);
            }
            groups[g][i] = true;
        }
        return groups.Count > 1 ? groups : [];
    }

    /// <summary>
    /// 정면·뒷면 캔버스의 층: 칸마다 그 자리 덩어리가 앞뒤로 어디서 어디까지인지(이쪽에서 처음 닿는 칸과 맞은편 끝 칸의 깊이)를 보고,
    /// 그 두 깊이가 같은 칸끼리 한 층(떨어진 칸이라도 같은 높이면 같은 층, 한 칸씩 이어지는 깊이도 한 층 — <see cref="GroupByHeight"/>).
    /// 뒷면에만 칠해 정면까지 오지 않는 곳, 옆면으로 깎아 얇아진 곳처럼 평면 그림으로는 같아 보이는 다른 두께를 보이는 데 쓴다.
    /// 캔버스 칸(가로 × 세로) 표시 목록, 층이 하나뿐이면 빈 목록. <paramref name="face"/>가 null이면 정면, 옆면·윗면·아랫면은 빈 목록(<see cref="Surfaces"/>를 쓸 것).
    /// </summary>
    public IReadOnlyList<bool[]> Layers(PixelModelSolid solid, PixelModelFace? face)
    {
        ArgumentNullException.ThrowIfNull(solid);
        if (face is { IsBack: false }) return [];
        int w = face?.Canvas.Width ?? Width, h = face?.Canvas.Height ?? Height;
        var near = new int[w * h];
        var far = new int[w * h];
        Array.Fill(near, -1);
        for (int cy = 0; cy < h; cy++)
            for (int cx = 0; cx < w; cx++)
            {
                if (Pick(solid, face, cx, cy) is not { } c || !solid.Filled(c.X, c.Y, c.Z)) continue;
                int i = cy * w + cx, step = face is null ? -1 : 1, z = face is null ? Depth - 1 : 0;
                while (!solid.Filled(c.X, c.Y, z)) z += step;
                near[i] = c.Z;
                far[i] = z;
            }
        return GroupByHeight(near, far);
    }

    /// <summary>정면 그림 위에서 면이 드러나는 칸(옆면은 그 덩어리의 끝 칸, 윗면·아랫면은 맨 위·아래 칸, 뒷면은 모든 칸) — 어느 면을 그리는지 정면에 표시할 때.</summary>
    public IReadOnlyList<(int X, int Y)> EdgeCells(PixelModelFace face)
    {
        int fi = _faces.IndexOf(face);
        var cells = new List<(int, int)>();
        if (fi < 0) return cells;
        if (face.IsInner)
        {
            for (int cy = 0; cy < Height; cy++)
                for (int cx = 0; cx < Width; cx++)
                    if (face.Accepts(cx, cy)) cells.Add((face.Side == PixelModelSide.Front ? cx : Width - 1 - cx, cy));
            return cells;
        }
        if (face.IsBack)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (Solid(x, y)) cells.Add((x, y));
        }
        else if (face.IsVertical)
        {
            bool top = face.Side == PixelModelSide.Top;
            for (int x = 0; x < Width; x++)
                foreach (var run in _cols[x])
                    if ((top ? run.Face : run.OtherFace) == fi) cells.Add((x, top ? run.Start : run.End));
        }
        else
        {
            bool left = face.Side == PixelModelSide.Left;
            for (int y = 0; y < Height; y++)
                foreach (var run in _rows[y])
                    if ((left ? run.Face : run.OtherFace) == fi) cells.Add((left ? run.Start : run.End, y));
        }
        return cells;
    }

    /// <summary>
    /// 캔버스 칸 하나가 가리키는 3D 칸: 정면이면 (x, y)에서 가장 앞의 채운 칸, 뒷면이면 가장 뒤의 채운 칸, 옆면·윗면·아랫면이면 그 깊이에서 그 쪽에서 처음 닿는 채운 칸.
    /// 채운 칸이 없으면 그 면이 있을 자리(정면은 깊이 0, 뒷면은 맨 뒤, 옆면·윗면·아랫면은 덩어리 끝 칸), 정면에 칸이 없거나 면이 지나지 않는 줄이면 null.
    /// <paramref name="face"/>가 null이면 정면 캔버스.
    /// </summary>
    public (int X, int Y, int Z)? Pick(PixelModelSolid solid, PixelModelFace? face, int cx, int cy)
    {
        ArgumentNullException.ThrowIfNull(solid);
        if (face is null)
        {
            if (!Front.Contains(cx, cy) || Front.Get(cx, cy).A == 0) return null;
            for (int z = 0; z < Depth; z++)
                if (solid.Filled(cx, cy, z)) return (cx, cy, z);
            return (cx, cy, 0);
        }
        int fi = _faces.IndexOf(face);
        if (fi < 0 || !face.Accepts(cx, cy)) return null;
        if (face.IsInner) return InnerCell(solid, face, cx, cy);
        var (line, depth) = face.FromCanvas(cx, cy);
        if (face.IsBack)
        {
            if ((uint)depth >= (uint)Width || !Solid(depth, line)) return null;
            for (int z = Depth - 1; z >= 0; z--)
                if (solid.Filled(depth, line, z)) return (depth, line, z);
            return (depth, line, Depth - 1);
        }
        if ((uint)depth >= (uint)Depth) return null;
        if (face.IsVertical)
        {
            bool top = face.Side == PixelModelSide.Top;
            foreach (var run in _cols[line])
            {
                if ((top ? run.Face : run.OtherFace) != fi) continue;
                for (int k = 0; k <= run.End - run.Start; k++)
                {
                    int y = top ? run.Start + k : run.End - k;
                    if (solid.Filled(line, y, depth)) return (line, y, depth);
                }
                return (line, top ? run.Start : run.End, depth);
            }
            return null;
        }
        bool left = face.Side == PixelModelSide.Left;
        foreach (var run in _rows[line])
        {
            if ((left ? run.Face : run.OtherFace) != fi) continue;
            for (int k = 0; k <= run.End - run.Start; k++)
            {
                int x = left ? run.Start + k : run.End - k;
                if (solid.Filled(x, line, depth)) return (x, line, depth);
            }
            return (left ? run.Start : run.End, line, depth);
        }
        return null;
    }

    /// <summary>
    /// 면 캔버스가 3D 덩어리에서 차지하는 칸 면들의 테두리(<see cref="PixelModelSolid.Mesh"/>와 같은 좌표의 선분). 캔버스 칸마다 <see cref="Pick"/>로 고른 채운 칸의 그 쪽 면을 모아,
    /// 이웃 칸이 다른 묶음이거나 3D에서 맞닿지 않는(면 높이가 다른) 변만 긋는다. <c>Group</c>은 캔버스가 쓰는 묶음 차례(옆면·윗면·아랫면은 <see cref="Surfaces"/>,
    /// 뒷면은 <see cref="Layers"/>), 묶음이 하나뿐이면 −1. 면이 이 모델의 것이 아니면 빈 목록.
    /// </summary>
    public IReadOnlyList<(Vector3 A, Vector3 B, int Group)> FaceOutline(PixelModelSolid solid, PixelModelFace face)
    {
        ArgumentNullException.ThrowIfNull(solid);
        if (!_faces.Contains(face)) return [];
        int w = face.Canvas.Width, h = face.Canvas.Height;
        var cells = new (int X, int Y, int Z)?[w * h];
        var group = new int[w * h];
        var lineGroups = face.IsBack || face.IsInner ? [] : Surfaces(face);
        var cellGroups = face.IsBack ? Layers(solid, face) : [];
        for (int cy = 0; cy < h; cy++)
            for (int cx = 0; cx < w; cx++)
            {
                int i = cy * w + cx;
                if (Pick(solid, face, cx, cy) is not { } v || !solid.Filled(v.X, v.Y, v.Z)) continue;
                cells[i] = v;
                int line = face.FromCanvas(cx, cy).Line, g = -1;
                for (int k = 0; k < lineGroups.Count && g < 0; k++) if (lineGroups[k][line]) g = k;
                for (int k = 0; k < cellGroups.Count && g < 0; k++) if (cellGroups[k][i]) g = k;
                group[i] = g;
            }
        // 면이 놓인 축(옆면 x, 윗면·아랫면 y, 앞·뒤 z): 캔버스 이웃이 3D에서 맞닿으려면 이 값이 같아야 한다
        int Plane((int X, int Y, int Z) c) => face.Side switch
        {
            PixelModelSide.Left or PixelModelSide.Right => c.X,
            PixelModelSide.Top or PixelModelSide.Bottom => c.Y,
            _ => c.Z,
        };
        // 캔버스 꼭짓점 (px, py) → 칸 (x, y, z) 쪽 면 위의 3D 자리(칸 좌표 → 메시 좌표)
        Vector3 Corner((int X, int Y, int Z) c, int px, int py)
        {
            var (x, y, z) = face.Side switch
            {
                PixelModelSide.Left => (c.X, py, w - px),
                PixelModelSide.Right => (c.X + 1, py, px),
                PixelModelSide.Top => (px, c.Y, h - py),
                PixelModelSide.Bottom => (px, c.Y + 1, py),
                PixelModelSide.Back => (w - px, py, c.Z + 1),
                _ => (px, py, c.Z),
            };
            return new Vector3(x - Width / 2f, Height / 2f - y, Depth / 2f - z);
        }
        var lines = new List<(Vector3, Vector3, int)>();
        for (int cy = 0; cy < h; cy++)
            for (int cx = 0; cx < w; cx++)
            {
                int i = cy * w + cx;
                if (cells[i] is not { } v) continue;
                bool Joined(int nx, int ny) => (uint)nx < (uint)w && (uint)ny < (uint)h && cells[ny * w + nx] is { } n
                    && group[ny * w + nx] == group[i] && Plane(n) == Plane(v);
                if (!Joined(cx - 1, cy)) lines.Add((Corner(v, cx, cy), Corner(v, cx, cy + 1), group[i]));
                if (!Joined(cx + 1, cy)) lines.Add((Corner(v, cx + 1, cy), Corner(v, cx + 1, cy + 1), group[i]));
                if (!Joined(cx, cy - 1)) lines.Add((Corner(v, cx, cy), Corner(v, cx + 1, cy), group[i]));
                if (!Joined(cx, cy + 1)) lines.Add((Corner(v, cx, cy + 1), Corner(v, cx + 1, cy + 1), group[i]));
            }
        return lines;
    }
}

/// <summary><see cref="PixelModel.Build"/>의 결과: 쌓은 칸과 드러난 면의 색, 삼각형 묶음·3D 장면으로 바꾸기.</summary>
public sealed class PixelModelSolid
{
    internal const int LeftDir = 0, RightDir = 1, Up = 2, Down = 3, FrontDir = 4, Back = 5;

    private readonly PixelModel _model;
    private readonly bool[] _filled;
    /// <summary>캔버스 덩어리 밖 칸마다 그 칸을 채운 3D 도형 번호(<see cref="PixelModel.Primitives"/>, −1 = 없음 — 도형이 없으면 null).</summary>
    private readonly short[]? _owner;
    private readonly bool[][] _drawn;
    private readonly int[][] _sideRows, _vertCols;
    internal bool[][] Drawn => _drawn;
    internal int[][] SideRows => _sideRows;
    internal int[][] VertCols => _vertCols;

    internal PixelModelSolid(PixelModel model, bool[] filled, short[]? owner, bool[][] drawn, int[][] sideRows, int[][] vertCols)
    {
        _model = model;
        _filled = filled;
        _owner = owner;
        _drawn = drawn;
        _sideRows = sideRows;
        _vertCols = vertCols;
        Width = model.Width;
        Height = model.Height;
        Depth = model.Depth;
        Count = filled.Count(f => f) + (owner?.Count(o => o >= 0) ?? 0);
    }

    public int Width { get; }
    public int Height { get; }
    public int Depth { get; }
    /// <summary>채운 칸 수(3D 도형 칸 포함).</summary>
    public int Count { get; }

    /// <summary>캔버스(정면·면 그림)로 쌓은 칸인지 — 면 캔버스 분석은 이것만 본다(3D 도형은 <see cref="Occupied"/>).</summary>
    public bool Filled(int x, int y, int z)
        => (uint)x < (uint)Width && (uint)y < (uint)Height && (uint)z < (uint)Depth && _filled[(z * Height + y) * Width + x];

    /// <summary>캔버스로 쌓은 칸이거나 3D 도형 칸인지(삼각형 묶음이 쓰는 덩어리).</summary>
    public bool Occupied(int x, int y, int z)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height || (uint)z >= (uint)Depth) return false;
        int k = (z * Height + y) * Width + x;
        return _filled[k] || _owner is { } o && o[k] >= 0;
    }

    /// <summary>캔버스 덩어리 밖에서 3D 도형만 채운 칸이면 그 도형 번호, 아니면 −1.</summary>
    private int PrimitiveAt(int x, int y, int z)
    {
        if (_owner is null || (uint)x >= (uint)Width || (uint)y >= (uint)Height || (uint)z >= (uint)Depth) return -1;
        return _owner[(z * Height + y) * Width + x];
    }

    /// <summary>칸 하나가 차지하는 상자(<see cref="Mesh"/>와 같은 좌표 — 한 칸 = 1, 가운데가 원점, +Y 위, 정면이 +Z).</summary>
    public ModelBounds CellBox(int x, int y, int z)
    {
        float x0 = x - Width / 2f, y1 = Height / 2f - y, z1 = Depth / 2f - z;
        return new ModelBounds(new Vector3(x0, y1 - 1, z1 - 1), new Vector3(x0 + 1, y1, z1));
    }

    /// <summary>
    /// 칸 하나의 면 색(<paramref name="dir"/>: 0 왼쪽, 1 오른쪽, 2 위, 3 아래, 4 정면, 5 뒤). 옆면은 그 덩어리 쪽 면 캔버스의 그 깊이 색, 없으면 같은 줄을 그린 다른 옆면 색,
    /// 윗면·아랫면은 그 덩어리 쪽 면 캔버스, 없으면 같은 세로줄을 그린 같은 쪽 면, 뒤는 그 줄을 그린 뒷면 색, 그 밖(정면과 그리지 않은 곳)은 정면 색. 늘 불투명.
    /// </summary>
    public Color32 FaceColor(int x, int y, int z, int dir)
    {
        // 캔버스 덩어리 밖의 3D 도형 칸: 그 도형 색
        if (PrimitiveAt(x, y, z) is var shape and >= 0)
        {
            var side = dir switch
            {
                LeftDir => PixelModelSide.Left,
                RightDir => PixelModelSide.Right,
                Up => PixelModelSide.Top,
                Down => PixelModelSide.Bottom,
                Back => PixelModelSide.Back,
                _ => PixelModelSide.Front,
            };
            return _model.Primitives[shape].ColorAt(side, x, y, z);
        }
        var faces = _model.Faces;
        Color32? color = null;
        if (dir is LeftDir or RightDir)
        {
            int own = dir == LeftDir ? _model.LeftFace(x, y) : _model.RightFace(x, y);
            if (own >= 0 && _drawn[own][y] && faces[own].At(y, z) is { A: > 0 } c) color = c;
            else
            {
                var side = dir == LeftDir ? PixelModelSide.Left : PixelModelSide.Right;
                foreach (int f in _sideRows[y].OrderBy(f => faces[f].Side == side ? 0 : 1))
                    if (faces[f].At(y, z) is { A: > 0 } c2)
                    {
                        color = c2;
                        break;
                    }
            }
        }
        else if (dir is Up or Down)
        {
            int own = dir == Up ? _model.TopFace(x, y) : _model.BottomFace(x, y);
            var side = dir == Up ? PixelModelSide.Top : PixelModelSide.Bottom;
            if (own >= 0 && _drawn[own][x] && faces[own].At(x, z) is { A: > 0 } c) color = c;
            else
                foreach (int f in _vertCols[x])
                    if (faces[f].Side == side && faces[f].At(x, z) is { A: > 0 } c2)
                    {
                        color = c2;
                        break;
                    }
        }
        else if (dir is FrontDir or Back && Layer(x, y, z, dir == FrontDir) is var k and > 0)
            // 다른 토막 뒤에 숨은 앞·뒤 면: 안쪽 면 캔버스 색(칠하지 않았으면 바탕 색)
            color = _model.InnerColor(dir == FrontDir ? PixelModelSide.Front : PixelModelSide.Back, k, x, y);
        else if (dir == Back && _model.BackFace is var back and >= 0 && _drawn[back][y] && faces[back].At(y, x) is { A: > 0 } cb)
            color = cb;
        return (color ?? _model.BaseColor(x, y)).WithAlpha(255);
    }

    /// <summary>칸 (x, y, z)가 깊이 방향 칸 줄에서 앞(<paramref name="fromFront"/>) 또는 뒤에서 센 몇 번째 토막인지(0 = 가장 바깥).</summary>
    private int Layer(int x, int y, int z, bool fromFront)
    {
        int k = -1;
        for (int i = 0; ; i++)
        {
            int zz = fromFront ? i : Depth - 1 - i;
            if (Filled(x, y, zz) && (i == 0 || !Filled(x, y, fromFront ? zz - 1 : zz + 1))) k++;
            if (zz == z) return Math.Max(0, k);
        }
    }

    private static readonly (int Dx, int Dy, int Dz)[] Steps = [(-1, 0, 0), (1, 0, 0), (0, -1, 0), (0, 1, 0), (0, 0, -1), (0, 0, 1)];

    /// <summary>
    /// 삼각형 묶음 — 한 칸 = 1, 가운데가 원점, +Y 위, 정면이 +Z. 꼭짓점 색은 선형광. 곧은 선이 없으면 드러난 칸 면마다 네모(삼각형 둘),
    /// 있으면(<see cref="PixelModel.HasGuides"/>) 그 선이 칠한 칸 계단을 양 끝 칸을 잇는 육각형으로 바꿔 깎은 표면. 3D 도형은 칸 계단이 아닌 매끈한 곡면으로 더한다
    /// (<see cref="PixelModelPrimitive.AppendMesh"/> — 캔버스 덩어리와 겹치면 바깥쪽 면이 보임).
    /// </summary>
    public PosedMesh Mesh()
    {
        PosedPrimitive body;
        if (_model.HasGuides)
        {
            var smooth = _model.SmoothMesh(this);
            if (_model.Primitives.Count == 0) return smooth;
            body = smooth.Primitives[0];
        }
        else
        {
            var pos = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Vector4>();
            var indices = new List<int>();
            AddCellFaces(pos, normals, colors, indices);
            body = new PosedPrimitive([.. pos], [.. normals], null, [.. colors], [.. indices], Material) { Node = 0 };
        }
        // 3D 도형: 도형마다 묶음 하나(칠한 도형은 정면에서 비춘 그림을 입힘 — 꼭짓점 색 대신 텍스처)
        var prims = new List<PosedPrimitive> { body };
        foreach (var shape in _model.Primitives)
        {
            if (shape.BackPaint is not null || shape.LeftPaint is not null || shape.RightPaint is not null
                || shape.TopPaint is not null || shape.BottomPaint is not null || shape.HorizontalHoles is not null || shape.VerticalHoles is not null)
            {
                shape.AppendDirectionalMesh(Width, Height, Depth, prims);
                continue;
            }
            var pos = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Vector4>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            shape.AppendMesh(Width, Height, Depth, pos, normals, colors, uvs, indices);
            var tex = shape.Texture();
            prims.Add(new PosedPrimitive([.. pos], [.. normals], tex is null ? null : [.. uvs], tex is null ? [.. colors] : null, [.. indices],
                tex is null ? Material : new ModelMaterial { Name = "pixel-shape", BaseColor = Vector4.One, Texture = tex, Repeat = false }) { Node = 0 });
        }
        return new PosedMesh(prims);
    }

    /// <summary>캔버스로 쌓은 칸의 드러난 면마다 네모를 더한다.</summary>
    private void AddCellFaces(List<Vector3> pos, List<Vector3> normals, List<Vector4> colors, List<int> indices)
    {
        float ox = Width / 2f, oy = Height / 2f, oz = Depth / 2f;
        for (int z = 0; z < Depth; z++)
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (!_filled[(z * Height + y) * Width + x]) continue;
                    float x0 = x - ox, x1 = x0 + 1, y1 = oy - y, y0 = y1 - 1, z1 = oz - z, z0 = z1 - 1;
                    for (int dir = 0; dir < 6; dir++)
                    {
                        var (dx, dy, dz) = Steps[dir];
                        if (Filled(x + dx, y + dy, z + dz)) continue;
                        var (normal, a, b, c, d) = dir switch
                        {
                            LeftDir => (-Vector3.UnitX, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0)),
                            RightDir => (Vector3.UnitX, new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1)),
                            Up => (Vector3.UnitY, new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0)),
                            Down => (-Vector3.UnitY, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1)),
                            FrontDir => (Vector3.UnitZ, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1)),
                            _ => (-Vector3.UnitZ, new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0)),
                        };
                        var col = FaceColor(x, y, z, dir);
                        var linear = new Vector4(OkLab.ToLinear(col.R), OkLab.ToLinear(col.G), OkLab.ToLinear(col.B), 1);
                        int i0 = pos.Count;
                        pos.AddRange([a, b, c, d]);
                        for (int k = 0; k < 4; k++)
                        {
                            normals.Add(normal);
                            colors.Add(linear);
                        }
                        indices.AddRange([i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3]);
                    }
                }
    }

    internal static readonly ModelMaterial Material = new() { Name = "pixel", BaseColor = Vector4.One };

    /// <summary>3D 모델 가져오기 창이 그릴 수 있는 장면(노드 하나, 꼭짓점 색 — 칠한 3D 도형은 그 그림을 입힌 재질).</summary>
    public ModelScene Scene(string name)
    {
        var prims = Mesh().Primitives;
        return new ModelScene
        {
            Name = name,
            Nodes = [new ModelNode { Name = name, Mesh = 0 }],
            Roots = [0],
            Meshes = [new ModelMesh
            {
                Name = name,
                Primitives = [.. prims.Select((p, i) => new ModelPrimitive { Positions = p.Positions, Normals = p.Normals, Uvs = p.Uvs, Colors = p.Colors, Indices = p.Indices, Material = i })],
            }],
            Materials = [.. prims.Select(p => p.Material)],
        };
    }
}
