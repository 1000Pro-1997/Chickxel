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
    internal PixelModelFace(PixelModelSide side, int layer, bool[] covers, PixelImage canvas)
    {
        Side = side;
        Layer = layer;
        Covers = covers;
        Canvas = canvas;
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

    /// <summary>
    /// 맞은편 면과 함께 그렸을 때 이 면이 맡는 칸 수(이 쪽 끝에서 센 칸 — 그 칸은 이 면의 모양만, 나머지는 맞은편 면을 따름).
    /// 옆면은 가로 덩어리의 정면 칸, 윗면·아랫면은 세로 덩어리의 정면 칸, 뒷면은 뒤에서 센 깊이(맞은편 = 정면, <see cref="PixelModel.FrontReach"/>).
    /// null = 자동(맞은편도 자동이면 반씩, 맞은편에 정했으면 그 나머지). 둘 다 정해 사이가 남으면 그 칸은 두 면이 모두 겹치는 곳.
    /// </summary>
    public int? Reach
    {
        get => _reach;
        set => _reach = value is { } v ? Math.Max(0, v) : null;
    }
    private int? _reach;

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

    internal PixelModelFace Clone() => new(Side, Layer, (bool[])Covers.Clone(), Canvas.Clone()) { Number = Number, Reach = Reach };
}

/// <summary>
/// 정면 그림 + 뒷면·옆면·윗면·아랫면 캔버스로 만든 3D 픽셀 덩어리(복셀). 정면의 칸마다 깊이 방향으로 칸을 쌓고, 그린 면이 그 깊이를 깎는다
/// (그 줄을 그린 면들의 모양이 모두 겹치는 곳만 남김 — 단 맞은편 두 면(왼쪽·오른쪽, 위·아래, 정면·뒤)을 다 그렸으면 그 사이를 나눠
/// (<see cref="PixelModelFace.Reach"/>·<see cref="FrontReach"/>, 기본 반씩) 각자 맡은 칸만 깎음). 뒷면은 정면 그림 안에서만 깎는다.
/// 면 하나의 어떤 줄을 그리지 않았으면(생략) 같은 줄을 그린 다른 옆면(윗면·아랫면은 같은 세로줄의 다른 윗면·아랫면)을 따르고,
/// 그런 면도 없으면 <see cref="Shape"/>대로 곧게 밀거나 둥글게 돌린다.
/// <para>좌표: x 오른쪽, y 아래(그림 줄), z 정면에서 뒤로(0 = 정면). 3D로 내보낼 때는 +Y 위, 정면이 +Z 쪽(<see cref="ModelScene"/> 규칙).</para>
/// </summary>
public sealed class PixelModel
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
        Depth = depth;
        Analyse([]);
    }

    private PixelModel(PixelImage front, int depth, PixelModelShape shape)
    {
        Front = front;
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
    public int Width => Front.Width;
    public int Height => Front.Height;
    /// <summary>깊이(칸 수, 정면에서 뒤로).</summary>
    public int Depth { get; private set; }
    public PixelModelShape Shape { get; set; } = PixelModelShape.Auto;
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
        var copy = new PixelModel(Front.Clone(), Depth, Shape) { AutoDepth = AutoDepth, FrontReach = FrontReach };
        foreach (var (key, canvas) in _inner) copy._inner[key] = canvas.Clone();
        copy._faces.AddRange(_faces.Select(f => f.IsInner ? copy.InnerFace(f.Side, f.Layer, f.Mask!) : f.Clone()));
        copy._retired.AddRange(_retired.Select(f => f.Clone()));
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
            if (!f.IsBack) f.Canvas = Redepth(f, old, depth);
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
            PixelImage canvas;
            if (vertical)
            {
                canvas = new PixelImage(width, Depth);
                canvas.Blit(f.Canvas, dx, 0);
            }
            else if (f.IsBack)
            {
                // 뒤에서 본 그림이라 정면 x가 오른쪽에서부터: 새 캔버스 x = 새 너비 − 1 − (x + dx)
                canvas = new PixelImage(width, height);
                canvas.Blit(f.Canvas, width - Width - dx, dy);
            }
            else
            {
                canvas = new PixelImage(Depth, height);
                canvas.Blit(f.Canvas, 0, dy);
            }
            list.Add(new PixelModelFace(f.Side, f.Layer, covers, canvas) { Reach = f.Reach });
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
            _faces[i].Reach = old[j].Reach;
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
        int backFrom = Shares(FrontReach, _faces[_back].Reach, d).A;

        var filled = new bool[w * h * d];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = y * w + x;
                if (!_solid[p]) continue;
                bool frontHas = Front.Pixels[p].A > 0;
                bool backHas = drawn[_back][y] ? _faces[_back].At(y, x).A > 0 : frontHas;
                int lf = _left[p], rf = _right[p], tf = _top[p], bf = _bottom[p];
                bool ownL = drawn[lf][y], ownR = drawn[rf][y], ownT = drawn[tf][x], ownB = drawn[bf][x];
                bool side = ownL || ownR || sideRows[y].Length > 0, vert = ownT || ownB || vertCols[x].Length > 0;
                // 맞은편 두 면을 다 그린 덩어리: 한쪽 끝에서 그 면 몫만큼은 그 면만, 맞은편 끝에서 맞은편 몫만큼은 맞은편만, 사이는 둘 다
                bool useL = ownL, useR = ownR, useT = ownT, useB = ownB;
                if (ownL && ownR)
                {
                    var (lc, rc) = Shares(_faces[lf].Reach, _faces[rf].Reach, _runEnd[p] - _runStart[p] + 1);
                    if (x - _runStart[p] < lc) useR = false;
                    else if (_runEnd[p] - x < rc) useL = false;
                }
                if (ownT && ownB)
                {
                    var (tc, bc) = Shares(_faces[tf].Reach, _faces[bf].Reach, _colEnd[p] - _colStart[p] + 1);
                    if (y - _colStart[p] < tc) useB = false;
                    else if (_colEnd[p] - y < bc) useT = false;
                }
                for (int z = 0; z < d; z++)
                {
                    bool ok;
                    if (!side && !vert) ok = Auto(p, x, z);
                    else
                    {
                        ok = true;
                        if (ownL || ownR) ok = (!useL || _faces[lf].At(y, z).A > 0) && (!useR || _faces[rf].At(y, z).A > 0);
                        else if (side) ok = Any(sideRows[y], y, z);
                        if (ok && vert)
                            ok = ownT || ownB
                                ? (!useT || _faces[tf].At(x, z).A > 0) && (!useB || _faces[bf].At(x, z).A > 0)
                                : Any(vertCols[x], x, z);
                    }
                    if (ok) ok = z < backFrom ? frontHas : backHas;
                    filled[(z * h + y) * w + x] = ok;
                }
            }
        return new PixelModelSolid(this, filled, drawn, sideRows, vertCols);
    }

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
                var (a, b) = first ? Shares(face.Reach, _faces[other].Reach, run.End - run.Start + 1) : Shares(_faces[other].Reach, face.Reach, run.End - run.Start + 1);
                best = Math.Max(best ?? 0, first ? a : b);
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
    internal void Restore(IEnumerable<(PixelModelSide Side, int Layer, bool[] Covers, PixelImage Canvas, int? Reach)> saved)
    {
        var old = new List<PixelModelFace>();
        foreach (var (side, layer, covers, canvas, reach) in saved)
        {
            var probe = NewCanvas(side, Depth);
            if (canvas.Width != probe.Width || canvas.Height != probe.Height || covers.Length != (side is PixelModelSide.Top or PixelModelSide.Bottom ? Width : Height)) continue;
            old.Add(new PixelModelFace(side, layer, covers, canvas) { Reach = reach });
        }
        Analyse(old);
    }

    /// <summary>저장할 면: 지금 면과 남겨 둔(사라진) 면 중 그린 것, 칠한 안쪽 면 캔버스(지금 드러나지 않아도).</summary>
    internal IEnumerable<PixelModelFace> SavedFaces => _faces.Concat(_retired).Where(f => !f.IsInner && f.IsDrawn)
        .Concat(_inner.Where(e => !e.Value.IsRegionEmpty(e.Value.Bounds))
            .Select(e => new PixelModelFace(e.Key.Side, e.Key.Layer, Enumerable.Repeat(true, Height).ToArray(), e.Value)));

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
}

/// <summary><see cref="PixelModel.Build"/>의 결과: 쌓은 칸과 드러난 면의 색, 삼각형 묶음·3D 장면으로 바꾸기.</summary>
public sealed class PixelModelSolid
{
    internal const int LeftDir = 0, RightDir = 1, Up = 2, Down = 3, FrontDir = 4, Back = 5;

    private readonly PixelModel _model;
    private readonly bool[] _filled;
    private readonly bool[][] _drawn;
    private readonly int[][] _sideRows, _vertCols;

    internal PixelModelSolid(PixelModel model, bool[] filled, bool[][] drawn, int[][] sideRows, int[][] vertCols)
    {
        _model = model;
        _filled = filled;
        _drawn = drawn;
        _sideRows = sideRows;
        _vertCols = vertCols;
        Width = model.Width;
        Height = model.Height;
        Depth = model.Depth;
        Count = filled.Count(f => f);
    }

    public int Width { get; }
    public int Height { get; }
    public int Depth { get; }
    /// <summary>채운 칸 수.</summary>
    public int Count { get; }

    public bool Filled(int x, int y, int z)
        => (uint)x < (uint)Width && (uint)y < (uint)Height && (uint)z < (uint)Depth && _filled[(z * Height + y) * Width + x];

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

    /// <summary>드러난 칸 면마다 네모(삼각형 둘) — 한 칸 = 1, 가운데가 원점, +Y 위, 정면이 +Z. 꼭짓점 색은 선형광.</summary>
    public PosedMesh Mesh()
    {
        var pos = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Vector4>();
        var indices = new List<int>();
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
        return new PosedMesh([new PosedPrimitive([.. pos], [.. normals], null, [.. colors], [.. indices], Material) { Node = 0 }]);
    }

    private static readonly ModelMaterial Material = new() { Name = "pixel", BaseColor = Vector4.One };

    /// <summary>3D 모델 가져오기 창이 그릴 수 있는 장면(노드 하나, 꼭짓점 색).</summary>
    public ModelScene Scene(string name)
    {
        var prim = Mesh().Primitives[0];
        return new ModelScene
        {
            Name = name,
            Nodes = [new ModelNode { Name = name, Mesh = 0 }],
            Roots = [0],
            Meshes = [new ModelMesh { Name = name, Primitives = [new ModelPrimitive { Positions = prim.Positions, Normals = prim.Normals, Colors = prim.Colors, Indices = prim.Indices, Material = 0 }] }],
            Materials = [Material],
        };
    }
}
