using Avalonia.Media.Immutable;
using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 영역(히트박스·액션 포인트) 표시와 영역 도구: 지금 프레임의 영역을 반투명 색 상자·점과 이름으로 그리고(보기에서 켜고 끔),
// 영역 도구로 끌어 만들기·옮기기·모서리와 변을 끌어 크기 바꾸기·점 옮기기를 한다(픽셀 격자 꼭짓점에 붙음, 놓으면 실행취소 한 단계).
// 잡기는 화면 픽셀 거리로 재므로 확대·축소와 관계없이 같고, 영역이 캔버스 밖에 있어도 된다.
public sealed partial class PixelCanvas
{
    /// <summary>영역 도구로 잡은 곳: 통째 옮기기, 변·모서리(상자), 새로 만들기.</summary>
    private enum RegionGrip { None, Move, Left, Top, Right, Bottom, TopLeft, TopRight, BottomLeft, BottomRight, Create }

    /// <summary>손잡이·점을 잡는 거리(화면 px).</summary>
    private const double RegionGrab = 7;
    /// <summary>모서리 손잡이를 상자 밖으로 내어 두는 거리(화면 px) — 작은 상자도 안쪽을 잡아 옮길 수 있게.</summary>
    private const double RegionHandleOut = 4;
    /// <summary>변을 잡을 수 있는 가장 짧은 변 길이(화면 px) — 그보다 작으면 모서리 손잡이만.</summary>
    private const double RegionEdgeMin = 14;

    private static readonly IPen RegionBackPen = AppTheme.Pen(Color.FromArgb(150, 0, 0, 0), 3);
    private static readonly IBrush RegionHandleBrush = Brushes.White;
    private static readonly IPen RegionHandlePen = AppTheme.Pen(Color.FromArgb(255, 20, 20, 20), 1);
    private static readonly ImmutableDashStyle RegionCenterDash = new([3.0, 2.0], 0);
    private readonly Dictionary<(Color, int), IPen> _regionPens = new();

    private bool _showRegions = true;
    private RegionGrip _regionGrip;
    /// <summary>끌기 시작 때의 모양(옮기기·크기 바꾸기)과 누른 격자 꼭짓점(문서 좌표).</summary>
    private RegionShape _regionStart;
    private Point _regionStartVertex;
    /// <summary>새로 끌어 만드는 중인 모양(놓으면 영역이 됨).</summary>
    private RegionShape? _regionDraft;
    private RegionKind _regionDraftKind;

    /// <summary>영역 보기(보기 메뉴·캔버스 막대). 꺼도 영역 도구를 쓰는 동안에는 보인다.</summary>
    public bool ShowRegions { get => _showRegions; set { _showRegions = value; InvalidateVisual(); } }

    /// <summary>영역 도구를 쓰는 중인지(변형·캔버스 크기 모드, 타일맵·3D 레이어 화면에서는 그쪽 도구가 먼저).</summary>
    private bool RegionTool => _ctx.Tool == ToolKind.Region && !_ctx.IsTransforming && !_ctx.IsCanvasResizing && !_ctx.IsTilemapSelected && !_ctx.IsModelSelected;

    private IPen RegionPen(Color color, int thickness, bool dashed = false)
    {
        var key = (color, dashed ? -thickness : thickness);
        if (!_regionPens.TryGetValue(key, out var pen))
        {
            if (_regionPens.Count > 256) _regionPens.Clear();
            _regionPens[key] = pen = AppTheme.Pen(color, thickness, dashed ? RegionCenterDash : null);
        }
        return pen;
    }

    /// <summary>
    /// 화면 위치에서 가장 가까운 픽셀 격자 꼭짓점(문서 캔버스 좌표 — 부위 화면이면 부위 자리를 더함).
    /// 두 꼭짓점의 한가운데는 늘 오른쪽·아래 것으로(짝수로 맞추는 반올림이면 꼭짓점마다 잡히는 폭이 달라짐).
    /// </summary>
    private Point RegionVertex(Point screen)
    {
        var origin = ShownOrigin;
        return new Point((int)Math.Floor((screen.X - _offset.X) / (double)_zoom + 0.5) + origin.X, (int)Math.Floor((screen.Y - _offset.Y) / (double)_zoom + 0.5) + origin.Y);
    }

    /// <summary>문서 캔버스 좌표의 사각형(점은 크기 0)을 화면 좌표로.</summary>
    private Rect RegionScreenRect(Rectangle r)
    {
        var origin = ShownOrigin;
        var at = ImageToScreen(r.X - origin.X, r.Y - origin.Y);
        return new Rect(at.X, at.Y, r.Width * (double)_zoom, r.Height * (double)_zoom);
    }

    // ───────────── 그리기 ─────────────

    /// <summary>
    /// 지금 프레임의 영역: 상자는 반투명 채움 + 테두리(가운데 칸은 점선, 피벗은 작은 십자), 점은 채운 원 + 십자, 옆에 이름.
    /// 영역 도구에서 고른 영역은 굵은 테두리와 손잡이. 끌어 만드는 중인 모양은 점선.
    /// </summary>
    private void DrawRegions(DrawingContext g)
    {
        if (_ctx.Project is not { } p || p.Regions.Count == 0 && _regionDraft is null) return;
        bool tool = RegionTool;
        int selected = tool ? _ctx.SelectedRegion : -1;
        for (int i = 0; i < p.Regions.Count; i++)
        {
            if (_ctx.ShownRegionShape(i) is not { } shape) continue;
            DrawRegion(g, p.Regions[i].Kind, shape, p.Regions[i].Color.ToColor(), p.Regions[i].Name, i == selected, draft: false);
        }
        if (_regionDraft is { } draft) DrawRegion(g, _regionDraftKind, draft, AppTheme.AccentColor, null, selected: false, draft: true);
    }

    private void DrawRegion(DrawingContext g, RegionKind kind, RegionShape shape, Color color, string? name, bool selected, bool draft)
    {
        color = Color.FromArgb(255, color.R, color.G, color.B);
        var r = RegionScreenRect(shape.Bounds);
        Avalonia.Point labelAt;
        if (kind == RegionKind.Point)
        {
            var c = r.TopLeft;
            double radius = selected ? 5 : 4, arm = 5;
            var pen = RegionPen(color, selected ? 2 : 1);
            foreach (var line in (IPen[])[RegionBackPen, pen])
            {
                g.DrawLine(line, new Avalonia.Point(c.X - radius - arm, c.Y), new Avalonia.Point(c.X + radius + arm, c.Y));
                g.DrawLine(line, new Avalonia.Point(c.X, c.Y - radius - arm), new Avalonia.Point(c.X, c.Y + radius + arm));
            }
            g.DrawEllipse(AppTheme.Brush(color), RegionHandlePen, c, radius, radius);
            if (selected) g.DrawEllipse(null, RegionPen(Colors.White, 1), c, radius + 2.5, radius + 2.5);
            labelAt = new Avalonia.Point(c.X + radius + 5, c.Y - radius - 14);
        }
        else
        {
            var box = new Rect(r.X + 0.5, r.Y + 0.5, Math.Max(1, r.Width - 1), Math.Max(1, r.Height - 1));
            if (!draft) g.FillRectangle(AppTheme.Brush(Color.FromArgb((byte)(selected ? 84 : 52), color.R, color.G, color.B)), r);
            g.DrawRectangle(null, RegionBackPen, box);
            g.DrawRectangle(null, RegionPen(color, selected ? 2 : 1, dashed: draft), box);
            if (shape.Center is { } center)
            {
                // 9-slice 가운데 칸: 상자를 가로지르는 점선 네 줄
                var dash = RegionPen(color, 1, dashed: true);
                double left = r.X + center.Left * (double)_zoom + 0.5, right = r.X + center.Right * (double)_zoom - 0.5;
                double top = r.Y + center.Top * (double)_zoom + 0.5, bottom = r.Y + center.Bottom * (double)_zoom - 0.5;
                g.DrawLine(dash, new Avalonia.Point(left, r.Top), new Avalonia.Point(left, r.Bottom));
                g.DrawLine(dash, new Avalonia.Point(right, r.Top), new Avalonia.Point(right, r.Bottom));
                g.DrawLine(dash, new Avalonia.Point(r.Left, top), new Avalonia.Point(r.Right, top));
                g.DrawLine(dash, new Avalonia.Point(r.Left, bottom), new Avalonia.Point(r.Right, bottom));
            }
            if (shape.Pivot is { } pivot)
            {
                var c = new Avalonia.Point(r.X + pivot.X * (double)_zoom, r.Y + pivot.Y * (double)_zoom);
                foreach (var line in (IPen[])[RegionBackPen, RegionPen(color, 1)])
                {
                    g.DrawLine(line, new Avalonia.Point(c.X - 4, c.Y), new Avalonia.Point(c.X + 4, c.Y));
                    g.DrawLine(line, new Avalonia.Point(c.X, c.Y - 4), new Avalonia.Point(c.X, c.Y + 4));
                }
            }
            if (selected)
                foreach (var (_, at) in RegionHandles(r))
                    g.DrawRectangle(RegionHandleBrush, RegionHandlePen, new Rect(at.X - 3.5, at.Y - 3.5, 7, 7));
            labelAt = new Avalonia.Point(r.X, r.Y - 16 - (selected ? RegionHandleOut + 3 : 0));
        }
        if (name is null) return;
        var size = AppTheme.MeasureText(name, AppTheme.SmallFontSize);
        g.FillRectangle(LabelBrush, new Rect(labelAt.X, labelAt.Y, size.Width + 12, size.Height + 2));
        g.FillRectangle(AppTheme.Brush(color), new Rect(labelAt.X + 2, labelAt.Y + 2, 4, size.Height - 2));
        AppTheme.DrawText(g, name, new Avalonia.Point(labelAt.X + 9, labelAt.Y + 1), Brushes.White, AppTheme.SmallFontSize);
    }

    /// <summary>고른 상자의 손잡이 자리(화면 좌표): 모서리 넷(상자 밖으로 조금), 변 길이가 넉넉하면 변 가운데 넷.</summary>
    private static IEnumerable<(RegionGrip Grip, Avalonia.Point At)> RegionHandles(Rect r)
    {
        const double o = RegionHandleOut;
        yield return (RegionGrip.BottomRight, new Avalonia.Point(r.Right + o, r.Bottom + o));
        yield return (RegionGrip.TopLeft, new Avalonia.Point(r.Left - o, r.Top - o));
        yield return (RegionGrip.TopRight, new Avalonia.Point(r.Right + o, r.Top - o));
        yield return (RegionGrip.BottomLeft, new Avalonia.Point(r.Left - o, r.Bottom + o));
        if (r.Width >= RegionEdgeMin)
        {
            yield return (RegionGrip.Top, new Avalonia.Point(r.Center.X, r.Top - o));
            yield return (RegionGrip.Bottom, new Avalonia.Point(r.Center.X, r.Bottom + o));
        }
        if (r.Height >= RegionEdgeMin)
        {
            yield return (RegionGrip.Left, new Avalonia.Point(r.Left - o, r.Center.Y));
            yield return (RegionGrip.Right, new Avalonia.Point(r.Right + o, r.Center.Y));
        }
    }

    // ───────────── 잡기 ─────────────

    /// <summary>
    /// 화면 위치가 가리키는 영역과 잡은 곳. 고른 영역의 손잡이·변이 먼저, 그다음 점(가까운 것), 그다음 상자 안쪽(겹치면 작은 것).
    /// 지금 프레임에 없는 영역은 잡히지 않는다.
    /// </summary>
    private (int Index, RegionGrip Grip)? RegionHitAt(Point screen)
    {
        if (_ctx.Project is not { } p) return null;
        var at = new Avalonia.Point(screen.X, screen.Y);
        int selected = _ctx.SelectedRegion;
        if (selected >= 0 && p.Regions[selected].Kind == RegionKind.Box && _ctx.ShownRegionShape(selected) is { } own)
        {
            var r = RegionScreenRect(own.Bounds);
            foreach (var (grip, handle) in RegionHandles(r))
                if (Math.Abs(at.X - handle.X) <= RegionGrab && Math.Abs(at.Y - handle.Y) <= RegionGrab) return (selected, grip);
            // 변: 변 길이가 넉넉할 때 변 바로 위(안팎 3px)
            bool inX = at.X >= r.Left && at.X <= r.Right, inY = at.Y >= r.Top && at.Y <= r.Bottom;
            if (r.Height >= RegionEdgeMin && inY)
            {
                if (Math.Abs(at.X - r.Left) <= 3) return (selected, RegionGrip.Left);
                if (Math.Abs(at.X - r.Right) <= 3) return (selected, RegionGrip.Right);
            }
            if (r.Width >= RegionEdgeMin && inX)
            {
                if (Math.Abs(at.Y - r.Top) <= 3) return (selected, RegionGrip.Top);
                if (Math.Abs(at.Y - r.Bottom) <= 3) return (selected, RegionGrip.Bottom);
            }
        }
        (int Index, double Score)? best = null;
        for (int i = p.Regions.Count - 1; i >= 0; i--)
        {
            if (p.Regions[i].Kind != RegionKind.Point || _ctx.ShownRegionShape(i) is not { } s) continue;
            var c = RegionScreenRect(s.Bounds).TopLeft;
            double d = Math.Max(Math.Abs(at.X - c.X), Math.Abs(at.Y - c.Y));
            if (d <= RegionGrab + 1 && (best is null || d < best.Value.Score)) best = (i, d);
        }
        if (best is { } point) return (point.Index, RegionGrip.Move);
        for (int i = p.Regions.Count - 1; i >= 0; i--)
        {
            if (p.Regions[i].Kind != RegionKind.Box || _ctx.ShownRegionShape(i) is not { } s) continue;
            var r = RegionScreenRect(s.Bounds).Inflate(2);
            if (!r.Contains(at)) continue;
            // 고른 상자가 먼저, 그다음 작은 상자(큰 상자 안의 작은 상자를 잡을 수 있게)
            double area = i == selected ? -1 : r.Width * r.Height;
            if (best is null || area < best.Value.Score) best = (i, area);
        }
        return best is { } box ? (box.Index, RegionGrip.Move) : null;
    }

    /// <summary>영역 도구로 눌렀다. 끌기를 시작했으면 true(포인터를 잡는다).</summary>
    private bool BeginRegionDrag(MouseButton button, Point screen)
    {
        if (_ctx.Project is not { } p) return false;
        var hit = RegionHitAt(screen);
        if (button == MouseButton.Right)
        {
            if (hit is { } target) _ctx.SelectRegion(target.Index);
            Dispatcher.UIThread.Post(ShowRegionMenu);
            return false;
        }
        _regionStartVertex = RegionVertex(screen);
        if (hit is { } h)
        {
            _ctx.SelectRegion(h.Index);
            if (_ctx.ShownRegionShape(h.Index) is not { } shape) return false;
            _regionGrip = h.Grip;
            _regionStart = shape;
        }
        else
        {
            // 빈 곳: 새 영역을 끌어 만든다(점은 누른 자리에서 끌어 옮기다 놓음)
            _ctx.SelectRegion(-1);
            _regionGrip = RegionGrip.Create;
            _regionDraftKind = _ctx.NewRegionKind;
            _regionDraft = _regionDraftKind == RegionKind.Point ? RegionShape.At(_regionStartVertex.X, _regionStartVertex.Y) : null;
        }
        _drag = DragMode.Region;
        InvalidateVisual();
        return true;
    }

    private void DragRegion(Point screen)
    {
        var v = RegionVertex(screen);
        if (_regionGrip == RegionGrip.Create)
        {
            RegionShape? draft = _regionDraftKind == RegionKind.Point
                ? RegionShape.At(v.X, v.Y)
                : v.X != _regionStartVertex.X && v.Y != _regionStartVertex.Y
                    ? new RegionShape(Rectangle.FromLTRB(Math.Min(v.X, _regionStartVertex.X), Math.Min(v.Y, _regionStartVertex.Y),
                        Math.Max(v.X, _regionStartVertex.X), Math.Max(v.Y, _regionStartVertex.Y)))
                    : null;
            if (draft == _regionDraft) return;
            _regionDraft = draft;
            InvalidateVisual();
            return;
        }
        var b = _regionStart.Bounds;
        int dx = v.X - _regionStartVertex.X, dy = v.Y - _regionStartVertex.Y;
        int left = b.Left, top = b.Top, right = b.Right, bottom = b.Bottom;
        switch (_regionGrip)
        {
            case RegionGrip.Move:
                _ctx.PreviewRegionShape(_regionStart with { Bounds = b with { X = b.X + dx, Y = b.Y + dy } });
                return;
            case RegionGrip.Left or RegionGrip.TopLeft or RegionGrip.BottomLeft:
                left = Math.Min(v.X, right - 1);
                break;
            case RegionGrip.Right or RegionGrip.TopRight or RegionGrip.BottomRight:
                right = Math.Max(v.X, left + 1);
                break;
        }
        switch (_regionGrip)
        {
            case RegionGrip.Top or RegionGrip.TopLeft or RegionGrip.TopRight:
                top = Math.Min(v.Y, bottom - 1);
                break;
            case RegionGrip.Bottom or RegionGrip.BottomLeft or RegionGrip.BottomRight:
                bottom = Math.Max(v.Y, top + 1);
                break;
        }
        var next = Rectangle.FromLTRB(left, top, right, bottom);
        // 가운데 칸·피벗은 캔버스에서 같은 자리에 남게(상자 왼쪽 위 기준 값이라 옮긴 만큼 뺌), 상자 밖으로 나간 가운데 칸은 모델이 안으로 고친다
        Rectangle? center = _regionStart.Center is { } c ? c with { X = c.X + b.X - next.X, Y = c.Y + b.Y - next.Y } : null;
        Point? pivot = _regionStart.Pivot is { } pv ? new Point(pv.X + b.X - next.X, pv.Y + b.Y - next.Y) : null;
        _ctx.PreviewRegionShape(new RegionShape(next, center, pivot).Normalized(RegionKind.Box));
    }

    private void EndRegionDrag()
    {
        var grip = _regionGrip;
        _regionGrip = RegionGrip.None;
        if (grip == RegionGrip.Create)
        {
            var draft = _regionDraft;
            _regionDraft = null;
            // 점은 끌지 않고 눌렀다 떼도 그 자리에 생기고, 상자는 끌어야 생긴다(그냥 누르면 고르기만 풂)
            if (draft is { } shape && _ctx.AddRegion(_regionDraftKind, shape) is { } error)
                Message?.Invoke(this, error);
            return;
        }
        _ctx.CommitRegionShape();
    }

    /// <summary>방향키: 고른 영역을 지금 프레임에서 옮긴다(실행취소 한 단계). 고른 영역이 이 프레임에 없으면 false.</summary>
    private bool NudgeRegion(int dx, int dy)
    {
        if (_ctx.SelectedRegion < 0 || _ctx.ShownRegionShape(_ctx.SelectedRegion) is not { } shape) return false;
        var b = shape.Bounds;
        _ctx.SetRegionShapeHere(shape with { Bounds = b with { X = b.X + dx, Y = b.Y + dy } });
        return true;
    }

    private Cursor RegionCursor() => RegionHitAt(_mouseScreen)?.Grip switch
    {
        RegionGrip.Move => SizeAllCursor,
        RegionGrip.Left or RegionGrip.Right => SizeWeCursor,
        RegionGrip.Top or RegionGrip.Bottom => SizeNsCursor,
        RegionGrip.TopLeft or RegionGrip.BottomRight => SizeNwseCursor,
        RegionGrip.TopRight or RegionGrip.BottomLeft => SizeNeswCursor,
        _ => CrossCursor,
    };

    /// <summary>영역 도구 우클릭 메뉴: 고른 영역의 지금 프레임 키 넣기·빼기·이 프레임부터 없음·삭제, 영역 목록.</summary>
    private void ShowRegionMenu()
    {
        var items = new List<Control>();
        MenuItem Item(string text, Action action, bool enabled = true)
        {
            var item = new MenuItem { Header = text, IsEnabled = enabled };
            item.Click += (_, _) => Dispatcher.UIThread.Post(action);
            return item;
        }
        if (_ctx.SelectedRegionObject is { } region)
        {
            int frame = _ctx.CurrentFrame;
            items.Add(new MenuItem { Header = region.Name, IsEnabled = false });
            items.Add(new Separator());
            items.Add(Item(UiStrings.Region_AddKey, _ctx.AddRegionKeyHere, !region.HasKey(frame) || region.KeyAt(frame)!.Value.Shape is null));
            items.Add(Item(UiStrings.Region_RemoveKey, _ctx.RemoveRegionKeyHere, region.HasKey(frame)));
            items.Add(Item(UiStrings.Region_EmptyKey, _ctx.AddRegionEmptyKeyHere, region.ShapeAt(frame) is not null));
            items.Add(new Separator());
            items.Add(Item(UiStrings.Region_Delete, _ctx.RemoveSelectedRegion));
            items.Add(new Separator());
        }
        items.Add(Item(UiStrings.Region_OpenList, () => RegionsWindow.Open(_ctx, this)));
        PopupMenus.Show(this, [.. items]);
    }
}
