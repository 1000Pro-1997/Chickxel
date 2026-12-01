using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

/// <summary>
/// 픽셀로 3D 만들기의 캔버스 전개도: 정면을 가운데 두고 위·아래·왼쪽·오른쪽 면을 맞닿는 변끼리 붙이고 뒷면을 오른쪽 면 옆에 둔 펼친 그림
/// (각 캔버스의 좌표가 그대로 이어짐 — <see cref="PixelModelFace"/>). 다른 덩어리 뒤에 숨은 안쪽 면은 펼친 그림 아래나 오른쪽에 늘어놓되,
/// 칸 크기에 맞춰 전체가 가장 크게 보이는 배치를 고른다. 가리킨 캔버스는 그 칠한 칸을, 다른 캔버스는 같은 부위가 비치는 칸을 한 면처럼 칠한다(<see cref="MarksFor"/>).
/// 누르면 그 캔버스를 고른다(<see cref="Picked"/>).
/// </summary>
internal sealed class FaceNetView : Control
{
    /// <summary>캔버스 하나: 면 차례(−1 = 정면)·쪽·겹·이름·보이는 그림.</summary>
    public readonly record struct Face(int Index, PixelModelSide Side, int Layer, string Name, PixelImage Image);

    /// <summary>가리킨 캔버스 없음(캔버스 번호는 −1 = 정면부터).</summary>
    private const int None = -2;
    private static readonly IPen EdgePen = AppTheme.Pen(Color.FromArgb(110, 255, 255, 255), 1);
    private static readonly IPen HoverPen = AppTheme.Pen(AppTheme.FavoriteColor, 2);
    private static readonly IPen SelectedPen = AppTheme.Pen(AppTheme.AccentColor, 2);

    private readonly List<(Face Face, WriteableBitmap Bitmap)> _faces = [];
    /// <summary>배치: 캔버스마다 전개도 칸 좌표의 자리(<see cref="_faces"/>와 같은 차례), 전체 크기, 배치를 정한 칸 크기.</summary>
    private Rectangle[] _cells = [];
    private int _unitsW, _unitsH;
    private Avalonia.Size _laidFor;
    private int _selected = -1, _hover = None;
    /// <summary>가리킨 캔버스와 같은 부위가 비치는 다른 캔버스의 칸(캔버스 번호 → 칸, <see cref="MarksFor"/>).</summary>
    private IReadOnlyDictionary<int, IReadOnlyList<(int X, int Y)>> _hoverMarks = new Dictionary<int, IReadOnlyList<(int X, int Y)>>();

    /// <summary>캔버스를 가리켰을 때: 그 캔버스(−1 = 정면, 그 밖 = 면 차례)가 덮는 3D 칸이 다른 캔버스마다 비치는 칸.</summary>
    public Func<int, IReadOnlyDictionary<int, IReadOnlyList<(int X, int Y)>>>? MarksFor { get; set; }

    /// <summary>캔버스를 누름(−1 = 정면, 그 밖 = 면 차례).</summary>
    public event Action<int>? Picked;

    /// <summary>가리킨 캔버스가 바뀜(−1 = 정면, 그 밖 = 면 차례, null = 없음).</summary>
    public event Action<int?>? Hovered;

    public FaceNetView() => ClipToBounds = true;

    /// <param name="front">정면 그림.</param>
    /// <param name="faces">면마다(면 차례 순서) — 정면은 넣지 않음.</param>
    /// <param name="selected">고른 캔버스(−1 = 정면).</param>
    public void Show(PixelImage front, string frontName, IReadOnlyList<Face> faces, int selected)
    {
        foreach (var (_, bmp) in _faces) bmp.Dispose();
        _faces.Clear();
        _faces.Add((new Face(-1, PixelModelSide.Front, 0, frontName, front), ImageUtil.ToBitmap(front)));
        foreach (var f in faces) _faces.Add((f, ImageUtil.ToBitmap(f.Image)));
        _selected = selected;
        _laidFor = default;
        InvalidateVisual();
    }

    // ───────────── 배치 ─────────────

    /// <summary>칸 크기가 바뀌었으면 다시 배치한다.</summary>
    private void Layout()
    {
        var size = Bounds.Size;
        if (size == _laidFor || _faces.Count == 0) return;
        _laidFor = size;
        int n = _faces.Count;
        _cells = new Rectangle[n];
        var front = _faces[0].Face.Image;
        int w = front.Width, h = front.Height;
        int Outer(PixelModelSide side)
        {
            for (int i = 1; i < n; i++)
                if (_faces[i].Face.Side == side && _faces[i].Face.Layer == 0) return i;
            return -1;
        }
        int left = Outer(PixelModelSide.Left), right = Outer(PixelModelSide.Right), top = Outer(PixelModelSide.Top),
            bottom = Outer(PixelModelSide.Bottom), back = Outer(PixelModelSide.Back);
        (int Width, int Height) Of(int i) => i < 0 ? default : (_faces[i].Face.Image.Width, _faces[i].Face.Image.Height);
        int lw = Of(left).Width, rw = Of(right).Width, th = Of(top).Height, bh = Of(bottom).Height;
        void Place(int i, int x, int y)
        {
            if (i >= 0) _cells[i] = new Rectangle(x, y, Of(i).Width, Of(i).Height);
        }
        // 펼친 정육면체: 왼쪽 | 정면 | 오른쪽 | 뒤, 정면 위에 윗면, 아래에 아랫면
        Place(0, lw, th);
        Place(left, 0, th);
        Place(right, lw + w, th);
        Place(back, lw + w + rw, th);
        Place(top, lw, 0);
        Place(bottom, lw, th + h);
        int netW = lw + w + rw + (back < 0 ? 0 : w), netH = th + h + bh;

        // 안쪽 면: 아래(줄 바꿈 폭)나 오른쪽(단 바꿈 높이)에 늘어놓는 여러 배치 가운데 칸에 가장 크게 들어가는 것
        var inner = Enumerable.Range(1, n - 1).Where(i => i != left && i != right && i != top && i != bottom && i != back).ToList();
        (_unitsW, _unitsH) = (netW, netH);
        if (inner.Count > 0)
        {
            int gap = Math.Max(1, (int)Math.Round(Math.Max(netW, netH) / 24.0));
            var sizes = inner.Select(i => ((int)Of(i).Width, (int)Of(i).Height)).ToList();
            var area = new Rect(size).Deflate(4);
            double best = -1;
            (int X, int Y)[] bestPos = [];
            foreach (bool below in new[] { true, false })
            {
                // 한 줄(단)에 둘 수 있는 길이 후보: 가장 긴 것 하나부터 모두 한 줄까지
                var lengths = new SortedSet<int>();
                int run = 0;
                foreach (var (sw, sh) in sizes)
                {
                    run += (below ? sw : sh) + (run > 0 ? gap : 0);
                    lengths.Add(run);
                }
                lengths.Add(sizes.Max(s => below ? s.Item1 : s.Item2));
                foreach (int limit in lengths)
                {
                    var (pos, packW, packH) = Shelf(sizes, limit, below, gap);
                    int totalW = below ? Math.Max(netW, packW) : netW + gap + packW;
                    int totalH = below ? netH + gap + packH : Math.Max(netH, packH);
                    double scale = Math.Min(area.Width / totalW, area.Height / totalH);
                    if (scale <= best) continue;
                    best = scale;
                    (_unitsW, _unitsH) = (totalW, totalH);
                    bestPos = [.. pos.Select(p => below ? (p.X, netH + gap + p.Y) : (netW + gap + p.X, p.Y))];
                }
            }
            for (int k = 0; k < inner.Count; k++) Place(inner[k], bestPos[k].X, bestPos[k].Y);
        }
    }

    /// <summary>
    /// 선반 쌓기: <paramref name="rows"/>면 가로로 늘어놓다 <paramref name="limit"/>를 넘으면 다음 줄, 아니면 세로로 늘어놓다 넘으면 다음 단.
    /// 자리(묶음 왼쪽 위 기준)와 묶음 전체 크기.
    /// </summary>
    private static (List<(int X, int Y)> Pos, int W, int H) Shelf(List<(int W, int H)> sizes, int limit, bool rows, int gap)
    {
        var pos = new List<(int, int)>();
        int along = 0, across = 0, thick = 0, maxAlong = 0;
        foreach (var (w, h) in sizes)
        {
            int a = rows ? w : h, t = rows ? h : w;
            if (along > 0 && along + a > limit)
            {
                across += thick + gap;
                along = thick = 0;
            }
            pos.Add(rows ? (along, across) : (across, along));
            along += a + gap;
            thick = Math.Max(thick, t);
            maxAlong = Math.Max(maxAlong, along - gap);
        }
        int extent = across + thick;
        return (pos, rows ? maxAlong : extent, rows ? extent : maxAlong);
    }

    /// <summary>칸 좌표 → 화면: 칸에 가득 차는 배율(소수 배율 — 칸 모서리는 <see cref="Dest"/>가 화면 픽셀에 맞춤)과 가운데 맞춘 왼쪽 위.</summary>
    private (double Scale, Avalonia.Point Origin) Fit()
    {
        Layout();
        var area = new Rect(Bounds.Size).Deflate(4);
        if (_unitsW <= 0 || _unitsH <= 0 || area.Width <= 0 || area.Height <= 0) return (0, default);
        double s = Math.Min(area.Width / _unitsW, area.Height / _unitsH);
        return (s, new Avalonia.Point(Math.Floor(area.X + (area.Width - _unitsW * s) / 2), Math.Floor(area.Y + (area.Height - _unitsH * s) / 2)));
    }

    /// <summary>칸 좌표 사각형의 화면 자리(모서리를 화면 픽셀에 맞춰 이웃 캔버스와 틈 없이).</summary>
    private static Rect Dest(Rectangle cell, double s, Avalonia.Point o)
    {
        double x0 = Math.Round(o.X + cell.X * s), y0 = Math.Round(o.Y + cell.Y * s);
        return new Rect(x0, y0, Math.Round(o.X + cell.Right * s) - x0, Math.Round(o.Y + cell.Bottom * s) - y0);
    }

    private int HitTest(Avalonia.Point p)
    {
        var (s, o) = Fit();
        if (s <= 0) return None;
        for (int i = 0; i < _faces.Count; i++)
            if (Dest(_cells[i], s, o).Contains(p)) return _faces[i].Face.Index;
        return None;
    }

    private void SetHover(int hit)
    {
        if (hit == _hover) return;
        _hover = hit;
        _hoverMarks = hit != None && MarksFor is { } marks ? marks(hit) : new Dictionary<int, IReadOnlyList<(int X, int Y)>>();
        Cursor = hit == None ? Cursor.Default : new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(this, hit == None ? null : _faces.First(f => f.Face.Index == hit).Face.Name);
        Hovered?.Invoke(hit == None ? null : hit);
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetHover(HitTest(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHover(None);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || HitTest(e.GetPosition(this)) is var hit && hit == None) return;
        e.Handled = true;
        Picked?.Invoke(hit);
    }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
        var (s, o) = Fit();
        if (s <= 0) return;
        for (int i = 0; i < _faces.Count; i++)
        {
            var (face, bmp) = _faces[i];
            var dest = Dest(_cells[i], s, o);
            AppTheme.DrawChecker(g, dest, Math.Max(2, Math.Min(8, s * 2)));
            using (ImageUtil.Pixelated(g))
                g.DrawImage(bmp, new Rect(0, 0, face.Image.Width, face.Image.Height), dest);
            g.DrawRectangle(null, EdgePen, dest);
        }
        // 가리킨 캔버스: 그 캔버스의 칠한 칸(보이는 면)과, 다른 캔버스에서 같은 부위가 비치는 칸을 한 면처럼 옅게 칠하고 바깥 테두리만
        int hover = _faces.FindIndex(f => f.Face.Index == _hover);
        if (hover >= 0)
        {
            for (int i = 0; i < _faces.Count; i++)
            {
                var cell = _cells[i];
                Rect Cell(int x, int y) => Dest(new Rectangle(cell.X + x, cell.Y + y, 1, 1), s, o);
                if (i == hover)
                {
                    var img = _faces[i].Face.Image;
                    CellRegion.Draw(g, Enumerable.Range(0, img.Width * img.Height).Select(k => (k % img.Width, k / img.Width))
                        .Where(c => img.Get(c.Item1, c.Item2).A > 0), Cell, AppTheme.FavoriteColor, 150, 2);
                }
                else if (_hoverMarks.TryGetValue(_faces[i].Face.Index, out var marks))
                {
                    // 그 캔버스에 칠해진(보이는) 칸만
                    var img = _faces[i].Face.Image;
                    CellRegion.Draw(g, marks.Where(m => img.Contains(m.X, m.Y) && img.Get(m.X, m.Y).A > 0), Cell, AppTheme.FavoriteColor, 150, 1.5);
                }
            }
        }
        // 고른 것·가리킨 것 테두리는 맨 위에(이웃 칸 테두리에 가리지 않게)
        for (int i = 0; i < _faces.Count; i++)
            if (_faces[i].Face.Index == _selected) g.DrawRectangle(null, SelectedPen, Dest(_cells[i], s, o));
        if (hover >= 0) g.DrawRectangle(null, HoverPen, Dest(_cells[hover], s, o));
    }
}

/// <summary>칸 묶음을 한 면처럼 그리기: 칸마다 옅게 채우고, 묶음 안끼리 맞닿은 변은 빼고 바깥 테두리만 긋는다.</summary>
internal static class CellRegion
{
    /// <param name="cell">칸 (x, y)의 화면 사각형.</param>
    /// <param name="fillAlpha">채우기 불투명도(0~255).</param>
    public static void Draw(DrawingContext g, IEnumerable<(int X, int Y)> cells, Func<int, int, Rect> cell, Color color, byte fillAlpha, double thickness)
    {
        var set = new HashSet<(int X, int Y)>(cells);
        if (set.Count == 0) return;
        var fill = AppTheme.Brush(Color.FromArgb(fillAlpha, color.R, color.G, color.B));
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            void Line(Avalonia.Point a, Avalonia.Point b)
            {
                c.BeginFigure(a, false);
                c.LineTo(b);
                c.EndFigure(false);
            }
            foreach (var (x, y) in set)
            {
                var r = cell(x, y);
                g.FillRectangle(fill, r);
                if (!set.Contains((x, y - 1))) Line(r.TopLeft, r.TopRight);
                if (!set.Contains((x, y + 1))) Line(r.BottomLeft, r.BottomRight);
                if (!set.Contains((x - 1, y))) Line(r.TopLeft, r.BottomLeft);
                if (!set.Contains((x + 1, y))) Line(r.TopRight, r.BottomRight);
            }
        }
        g.DrawGeometry(null, AppTheme.Pen(color, thickness), geo);
    }
}
