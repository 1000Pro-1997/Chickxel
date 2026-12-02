using Avalonia.Media.Imaging;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 애니메이션 오브젝트 계층(유니티 계층 창처럼): 부모 아래에 자식을 들여 쓰고(펼침 화살표로 접기), 위 → 아래가 그리는 차례(뒤 → 앞).
/// 누르기 = 고르기, 두 번 누르기 = 이름 고치기, 끌어 놓기 = 줄 사이면 그 자리로·줄 위면 그 오브젝트의 자식으로·빈 곳이면 맨 위 단계 맨 뒤로(화면 자리는 그대로),
/// 왼쪽 눈 = 보이기(숨긴 것은 늘, 그 밖에는 마우스를 올린 줄만 보임), 우클릭 = 메뉴, 휠 = 위아래.
/// </summary>
internal sealed class AnimationHierarchy : Control
{
    private const double RowHeight = 22, Gutter = 22, Indent = 14;
    private static readonly IBrush SelectedBrush = new SolidColorBrush(Color.FromArgb(220, 38, 105, 170));
    private static readonly IPen DropPen = new Pen(AppTheme.AccentBrush, 2);

    private readonly AnimationEditor _ed;
    private readonly List<(AnimObject Object, int Depth, bool HasChildren)> _rows = new();
    private readonly Dictionary<PixelImage, Bitmap> _thumbs = new();
    private double _scrollY;
    private int _hover = -1;

    // 끌기: 누른 줄과 점, 끄는 중이면 놓을 자리
    private AnimObject? _pressed;
    private Avalonia.Point _pressAt;
    private bool _dragging;
    private (AnimObject? Parent, AnimObject? Before, int LineRow, int IntoRow)? _drop;

    public AnimationHierarchy(AnimationEditor editor)
    {
        _ed = editor;
        ClipToBounds = true;
        Focusable = true;
    }

    /// <summary>줄 목록을 다시 만든다(오브젝트·부모·차례가 바뀜).</summary>
    public void Rebuild()
    {
        _rows.Clear();
        var tree = _ed.Scene.Tree();
        var hidden = new HashSet<string>();
        for (int i = 0; i < tree.Count; i++)
        {
            var (o, depth) = tree[i];
            bool hasChildren = i + 1 < tree.Count && tree[i + 1].Depth > depth;
            if (o.ParentId is { } p && hidden.Contains(p))
            {
                hidden.Add(o.Id);
                continue;
            }
            _rows.Add((o, depth, hasChildren));
            if (_ed.Collapsed.Contains(o.Id)) hidden.Add(o.Id);
        }
        // 지금 쓰는 그림의 썸네일만 남긴다
        var used = _rows.Where(r => r.Object.Frames.Count > 0).Select(r => r.Object.Frames[0]).ToHashSet();
        foreach (var gone in _thumbs.Keys.Where(k => !used.Contains(k)).ToList()) _thumbs.Remove(gone);
        ClampScroll();
        InvalidateVisual();
    }

    /// <summary>고른 오브젝트가 접힌 부모 아래 있으면 펼치고 보이게 굴린다.</summary>
    public void Reveal(AnimObject o)
    {
        bool opened = false;
        for (var p = _ed.Scene.Find(o.ParentId); p is not null; p = _ed.Scene.Find(p.ParentId)) opened |= _ed.Collapsed.Remove(p.Id);
        if (opened) Rebuild();
        int row = _rows.FindIndex(r => r.Object == o);
        if (row < 0) return;
        double top = row * RowHeight;
        if (top < _scrollY) _scrollY = top;
        else if (top + RowHeight > _scrollY + Bounds.Height) _scrollY = top + RowHeight - Bounds.Height;
        ClampScroll();
        InvalidateVisual();
    }

    private void ClampScroll() => _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, _rows.Count * RowHeight - Bounds.Height));

    private int RowAt(double y) => (int)Math.Floor((y + _scrollY) / RowHeight);

    private double RowTop(int row) => row * RowHeight - _scrollY;

    private static double ContentX(int depth) => Gutter + depth * Indent;

    public override void Render(DrawingContext g)
    {
        double w = Bounds.Width;
        g.FillRectangle(AppTheme.InputBrush, new Rect(Bounds.Size));
        for (int r = 0; r < _rows.Count; r++)
        {
            double y = RowTop(r);
            if (y + RowHeight < 0 || y > Bounds.Height) continue;
            var (o, depth, hasChildren) = _rows[r];
            var rowRect = new Rect(0, y, w, RowHeight);
            if (o == _ed.Selected) g.FillRectangle(SelectedBrush, rowRect);
            else if (r == _hover && !_dragging) g.FillRectangle(AppTheme.HoverBrush, rowRect);
            if (_drop is { IntoRow: var into } && into == r) g.DrawRectangle(null, DropPen, rowRect.Deflate(1));

            // 눈(숨긴 것은 늘, 보이는 것은 마우스를 올린 줄만)
            bool shown = _ed.Scene.IsShown(o);
            if (!o.Visible || r == _hover)
                VectorIcons.Draw(g, o.Visible ? VectorIcon.Eye : VectorIcon.EyeOff, new Rect(4, y + 4, 14, 14), 14, AppTheme.DimTextBrush, 1.6);

            double x = ContentX(depth);
            if (hasChildren)
                VectorIcons.Draw(g, _ed.Collapsed.Contains(o.Id) ? VectorIcon.ChevronRight : VectorIcon.ChevronDown, new Rect(x, y + 5, 12, 12), 12, AppTheme.DimTextBrush, 2);
            x += 14;
            var icon = new Rect(x, y + 3, 16, 16);
            if (o.Frames.Count > 0) DrawThumb(g, o.Frames[0], icon);
            else VectorIcons.Draw(g, VectorIcon.Package, icon, 16, AppTheme.DimTextBrush, 1.6);
            x += 21;
            AppTheme.DrawTextIn(g, o.Name, new Rect(x, y, Math.Max(1, w - x - 4), RowHeight), shown ? AppTheme.TextBrush : AppTheme.DimTextBrush, 12);
        }
        if (_drop is { LineRow: var line } && line >= 0)
        {
            // 줄 사이에 놓을 자리: 그 깊이부터 선
            int depth = line < _rows.Count ? _rows[line].Depth : _drop.Value.Parent is { } parent ? DepthOf(parent) + 1 : 0;
            double y = RowTop(line);
            g.DrawLine(DropPen, new Avalonia.Point(ContentX(depth), y), new Avalonia.Point(w - 4, y));
        }
    }

    private int DepthOf(AnimObject o)
    {
        int d = 0;
        for (var p = _ed.Scene.Find(o.ParentId); p is not null && d < 64; p = _ed.Scene.Find(p.ParentId)) d++;
        return d;
    }

    private void DrawThumb(DrawingContext g, PixelImage image, Rect box)
    {
        if (!_thumbs.TryGetValue(image, out var bitmap)) _thumbs[image] = bitmap = ImageUtil.ToBitmap(image);
        double s = Math.Min(box.Width / image.Width, box.Height / image.Height);
        double dw = image.Width * s, dh = image.Height * s;
        using (ImageUtil.Pixelated(g))
            g.DrawImage(bitmap, new Rect(0, 0, image.Width, image.Height), new Rect(box.X + (box.Width - dw) / 2, box.Y + (box.Height - dh) / 2, dw, dh));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var pos = e.GetPosition(this);
        var point = e.GetCurrentPoint(this);
        int r = RowAt(pos.Y);
        var o = r >= 0 && r < _rows.Count ? _rows[r].Object : null;
        if (point.Properties.IsRightButtonPressed)
        {
            if (o is not null) _ed.Select(o);
            ShowMenu(o);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        if (o is null)
        {
            _ed.Select(null);
            return;
        }
        if (pos.X < Gutter)
        {
            _ed.Change(null, () => o.Visible = !o.Visible);
            return;
        }
        double chevron = ContentX(_rows[r].Depth);
        if (_rows[r].HasChildren && pos.X >= chevron && pos.X < chevron + 14)
        {
            _ed.ToggleCollapsed(o);
            return;
        }
        if (e.ClickCount == 2)
        {
            _ed.FocusName();
            return;
        }
        _ed.Select(o);
        _pressed = o;
        _pressAt = pos;
        _dragging = false;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pos = e.GetPosition(this);
        if (_pressed is { } dragged)
        {
            if (!_dragging && Math.Abs(pos.Y - _pressAt.Y) + Math.Abs(pos.X - _pressAt.X) < 5) return;
            _dragging = true;
            _drop = DropAt(dragged, pos.Y);
            // 끝에 가까우면 굴림
            if (pos.Y < 8) _scrollY -= 6;
            else if (pos.Y > Bounds.Height - 8) _scrollY += 6;
            ClampScroll();
            InvalidateVisual();
            return;
        }
        int hover = RowAt(pos.Y);
        if (hover >= _rows.Count) hover = -1;
        if (hover != _hover)
        {
            _hover = hover;
            InvalidateVisual();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = -1;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        // 놓을 자리를 먼저 쓴다(잡기를 풀면 OnPointerCaptureLost가 끌기 상태를 지움)
        if (_pressed is { } o && _dragging && _drop is { } drop)
            _ed.Change(null, () => _ed.Scene.Move(o, drop.Parent, drop.Before, _ed.Frame));
        e.Pointer.Capture(null);
        _pressed = null;
        _dragging = false;
        _drop = null;
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _pressed = null;
        _dragging = false;
        _drop = null;
        InvalidateVisual();
    }

    /// <summary>
    /// 끌어 놓을 자리: 줄 가운데(위아래 1/4 빼고)면 그 줄의 자식으로(맨 뒤), 위 1/4이면 그 줄 앞(같은 부모), 아래 1/4이면 그 줄 뒤
    /// (펼친 자식이 있으면 첫 자식 앞), 줄 밖이면 맨 위 단계 맨 뒤. 자기나 자기 자손 아래로는 안 됨(null).
    /// </summary>
    private (AnimObject? Parent, AnimObject? Before, int LineRow, int IntoRow)? DropAt(AnimObject dragged, double y)
    {
        var scene = _ed.Scene;
        int r = RowAt(y);
        if (r < 0) r = 0;
        if (r >= _rows.Count) return (null, null, _rows.Count, -1);
        var target = _rows[r].Object;
        double within = (y + _scrollY) / RowHeight - r;
        (AnimObject? Parent, AnimObject? Before, int LineRow, int IntoRow) result;
        if (within >= 0.25 && within <= 0.75) result = (target, null, -1, r);
        else if (within < 0.25) result = (scene.Find(target.ParentId), target, r, -1);
        else if (_rows[r].HasChildren && !_ed.Collapsed.Contains(target.Id)) result = (target, _rows[r + 1].Object, r + 1, -1);
        else result = (scene.Find(target.ParentId), NextSibling(target), r + 1, -1);
        if (result.Before == dragged) result.Before = NextSibling(dragged);
        return scene.CanParent(dragged, result.Parent) ? result : null;
    }

    /// <summary>목록에서 같은 부모를 둔 다음 오브젝트(없으면 null).</summary>
    private AnimObject? NextSibling(AnimObject o)
    {
        var list = _ed.Scene.Objects;
        for (int i = list.IndexOf(o) + 1; i < list.Count; i++)
            if (list[i].ParentId == o.ParentId) return list[i];
        return null;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        _scrollY -= e.Delta.Y * RowHeight * 3;
        ClampScroll();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ClampScroll();
    }

    private void ShowMenu(AnimObject? o)
    {
        MenuItem Item(string text, VectorIcon? icon, Action run)
        {
            var item = new MenuItem { Header = text, Icon = icon is { } i ? Ui.Icon(i, 14) : null };
            item.Click += (_, _) => run();
            return item;
        }
        // 빈 오브젝트는 누른 줄의 자식으로(빈 곳이면 맨 위 단계)
        var items = new List<object> { Item(UiStrings.Anim_CreateEmpty, VectorIcon.Package, () => _ed.AddEmpty(o)) };
        if (o is not null)
        {
            items.Add(new Separator());
            items.Add(Item(UiStrings.Anim_Rename, null, _ed.FocusName));
            items.Add(Item(UiStrings.Anim_Duplicate, VectorIcon.Copy, _ed.DuplicateSelected));
            if (o.ParentId is not null)
                items.Add(Item(UiStrings.Anim_Unparent, null, () => _ed.Change(null, () => _ed.Scene.Move(o, null, null, _ed.Frame))));
            items.Add(new Separator());
            items.Add(Item(UiStrings.Anim_Remove, VectorIcon.Trash, _ed.RemoveSelected));
        }
        PopupMenus.Show(this, items);
    }
}
