using Avalonia.Media.Imaging;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 애니메이션 오브젝트 계층(유니티 계층 창처럼): 부모 아래에 자식을 들여 쓰고(펼침 화살표로 접기), 위 → 아래가 그리는 차례(뒤 → 앞).
/// 누르기 = 고르기(Ctrl = 하나씩 더하고 빼기, Shift = 범위), 두 번 누르기 = 이름 고치기, 끌어 놓기는 고른 것 모두를 옮김 — 끌어 놓기 = 줄 사이면 그 자리로·줄 위면 그 오브젝트의 자식으로·빈 곳이면 맨 위 단계 맨 뒤로(화면 자리는 그대로),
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
    /// <summary>줄마다 나무 선: 위 단계마다 세로선을 이어 그리는지(<c>Continue[k]</c> = k 단계), 같은 부모의 마지막 자식인지.</summary>
    private readonly List<(bool[] Continue, bool Last)> _guides = new();
    /// <summary>같은 곳(<see cref="AnimObject.Source"/>)에서 둘 이상 넣어 온 오브젝트의 묶음 번호 — 묶음마다 줄 맨 앞에 같은 색 띠(혼자인 파일은 띠 없음).</summary>
    private readonly Dictionary<AnimObject, int> _sourceGroup = new();
    private static readonly IPen GuidePen = new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 1);
    private static readonly IBrush[] SourceBrushes =
    [
        new SolidColorBrush(Color.FromRgb(230, 126, 34)), new SolidColorBrush(Color.FromRgb(46, 204, 113)), new SolidColorBrush(Color.FromRgb(52, 152, 219)),
        new SolidColorBrush(Color.FromRgb(155, 89, 182)), new SolidColorBrush(Color.FromRgb(241, 196, 15)), new SolidColorBrush(Color.FromRgb(231, 76, 60)),
        new SolidColorBrush(Color.FromRgb(26, 188, 156)), new SolidColorBrush(Color.FromRgb(236, 112, 180)),
    ];
    private double _scrollY;
    private int _hover = -1;

    // 끌기: 누른 줄과 점, 끄는 중이면 놓을 자리
    private AnimObject? _pressed;
    private Avalonia.Point _pressAt;
    private bool _dragging;
    /// <summary>여럿 고른 채 누른 줄 — 끌지 않고 놓으면 그것 하나만 고른다.</summary>
    private bool _collapseOnRelease;
    private bool _renameOnRelease;
    /// <summary>Shift 범위 고르기의 시작 줄 오브젝트.</summary>
    private AnimObject? _anchor;
    private (AnimObject? Parent, AnimObject? Before, int LineRow, int IntoRow)? _drop;
    /// <summary>효과 칸에서 끄는 VFX가 자식 VFX 오브젝트로 들어갈 부모(그 줄에 테두리 — 없으면 null).</summary>
    private AnimObject? _vfxDrop;
    private static readonly IBrush VfxIconBrush = new SolidColorBrush(Color.FromRgb(240, 150, 70));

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
        BuildGuides();
        GroupSources(tree.Select(t => t.Object));
        // 지금 쓰는 그림의 썸네일만 남긴다
        var used = _rows.Where(r => r.Object.Frames.Count > 0).Select(r => r.Object.Frames[0]).ToHashSet();
        foreach (var gone in _thumbs.Keys.Where(k => !used.Contains(k)).ToList()) _thumbs.Remove(gone);
        ClampScroll();
        InvalidateVisual();
    }

    /// <summary>
    /// 나무 선 자리를 셈(아래 줄부터): 어떤 단계에 그 아래로 같은 단계 줄이(더 얕은 줄을 만나기 전에) 있으면 그 단계 세로선을 잇는다.
    /// </summary>
    private void BuildGuides()
    {
        _guides.Clear();
        var open = new List<bool>();
        var result = new (bool[] Continue, bool Last)[_rows.Count];
        for (int r = _rows.Count - 1; r >= 0; r--)
        {
            int depth = _rows[r].Depth;
            while (open.Count <= depth) open.Add(false);
            var cont = new bool[depth + 1];
            for (int k = 1; k < depth; k++) cont[k] = open[k];
            result[r] = (cont, !open[depth]);
            open[depth] = true;
            for (int k = depth + 1; k < open.Count; k++) open[k] = false;
        }
        _guides.AddRange(result);
    }

    /// <summary>같은 곳에서 넣어 온 오브젝트끼리 묶는다 — 둘 이상인 묶음(레이어가 여럿인 문서 등)만 계층 차례대로 번호.</summary>
    private void GroupSources(IEnumerable<AnimObject> objects)
    {
        _sourceGroup.Clear();
        var groups = objects.Where(o => o.Source is not null).GroupBy(o => o.Source).Where(gr => gr.Count() > 1);
        int n = 0;
        foreach (var group in groups)
        {
            foreach (var o in group) _sourceGroup[o] = n;
            n++;
        }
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
            if (_ed.IsSelected(o)) g.FillRectangle(SelectedBrush, rowRect);
            else
            {
                if (r == _hover && !_dragging) g.FillRectangle(AppTheme.HoverBrush, rowRect);
                if (o.IsModel) g.FillRectangle(AppTheme.ModelRowBrush, rowRect);
            }
            if (_sourceGroup.TryGetValue(o, out int group)) g.FillRectangle(SourceBrushes[group % SourceBrushes.Length], new Rect(0, y, 3, RowHeight));
            if (_drop is { IntoRow: var into } && into == r || _vfxDrop == o) g.DrawRectangle(null, DropPen, rowRect.Deflate(1));

            // 켜짐 체크(지금 프레임 — 유니티 게임 오브젝트 체크처럼). 꺼진 부모 아래면 이름이 흐림
            bool shown = _ed.Scene.IsShown(o, _ed.Frame);
            DrawCheck(g, new Rect(5, y + 5, 12, 12), o.IsActiveAt(_ed.Frame));

            double x = ContentX(depth);
            DrawGuides(g, r, y, depth, hasChildren);
            if (hasChildren)
                VectorIcons.Draw(g, _ed.Collapsed.Contains(o.Id) ? VectorIcon.ChevronRight : VectorIcon.ChevronDown, new Rect(x, y + 5, 12, 12), 12, AppTheme.DimTextBrush, 2);
            x += 14;
            var icon = new Rect(x, y + 3, 16, 16);
            if (o.Frames.Count > 0) DrawThumb(g, o.Frames[0], icon);
            else if (o.IsVfx) VectorIcons.Draw(g, VectorIcon.Flame, icon, 16, VfxIconBrush, 1.6);
            else VectorIcons.Draw(g, VectorIcon.Package, icon, 16, AppTheme.DimTextBrush, 1.6);
            x += 21;
            // 스킨이 있으면 오른쪽 끝에 지금 스킨 칩(누르면 스킨 고르기)
            double right = w - 4;
            if (SkinChip(o, y, w) is { } chip)
            {
                g.DrawRectangle(AppTheme.InputBrush, new Pen(AppTheme.BorderBrush, 1), chip, 3, 3);
                AppTheme.DrawTextIn(g, o.Skins[o.SkinIndex].Name, new Rect(chip.X + 5, chip.Y, chip.Width - 19, chip.Height), AppTheme.TextBrush, 11);
                VectorIcons.Draw(g, VectorIcon.ChevronDown, new Rect(chip.Right - 13, chip.Y + 3, 10, 10), 10, AppTheme.DimTextBrush, 1.8);
                right = chip.X - 4;
            }
            AppTheme.DrawTextIn(g, o.Name, new Rect(x, y, Math.Max(1, right - x), RowHeight), shown ? AppTheme.TextBrush : AppTheme.DimTextBrush, 12);
        }
        if (_drop is { LineRow: var line } && line >= 0)
        {
            // 줄 사이에 놓을 자리: 그 깊이부터 선
            int depth = line < _rows.Count ? _rows[line].Depth : _drop.Value.Parent is { } parent ? DepthOf(parent) + 1 : 0;
            double y = RowTop(line);
            g.DrawLine(DropPen, new Avalonia.Point(ContentX(depth), y), new Avalonia.Point(w - 4, y));
        }
    }

    /// <summary>
    /// 나무 선: 위 단계 세로선(그 단계에 아래로 더 있는 동안), 부모에서 내려와 이 줄로 꺾이는 선(마지막 자식이면 여기서 끝), 펼친 부모면 화살표 아래에서 자식으로.
    /// </summary>

    /// <summary>스킨 칩 자리(줄 오른쪽 끝 — 스킨 이름 폭, 너무 길면 줄 폭의 반까지). 스킨이 둘 미만이면 null.</summary>
    private static Rect? SkinChip(AnimObject o, double rowTop, double width)
    {
        if (o.Skins.Count < 2) return null;
        double text = Math.Min(AppTheme.MeasureText(o.Skins[o.SkinIndex].Name, 11).Width, Math.Max(24, width / 2 - 24));
        double chipWidth = text + 24;
        return new Rect(width - 4 - chipWidth, rowTop + 3, chipWidth, RowHeight - 6);
    }

    /// <summary>
    /// 스킨 고르기 메뉴(타임라인 스킨 칩과 같은 <see cref="SkinMenu"/> — 목록 또는 미리보기 카드, 카드 그림은 지금 프레임의 그 스킨 그림).
    /// 고르면 그 오브젝트(고른 것 중 하나면 같은 이름 스킨이 있는 고른 것 모두)에 입힌다.
    /// </summary>
    private void ShowSkinMenu(AnimObject o)
    {
        var choices = o.Skins.Select((k, i) => new SkinMenu.Choice(k.Name, i == o.SkinIndex, () => _ed.SetSkin(o, k.Name))).ToList();
        int frame = o.Frames.Count == 0 ? 0 : Math.Max(0, o.Frames.IndexOf(o.FrameAt(_ed.Frame, _ed.Scene.Fps)));
        PopupMenus.Show(this, SkinMenu.Items(choices,
            () => [.. o.Skins.Select(k => k.Frames.Count == 0 ? null : k.Frames[Math.Min(frame, k.Frames.Count - 1)])],
            () => ShowSkinMenu(o)), PlacementMode.Pointer);
    }

    /// <summary>체크 칸: 켜면 강조색 칸에 흰 체크, 끄면 빈 테두리.</summary>
    private static void DrawCheck(DrawingContext g, Rect box, bool on)
    {
        if (on)
        {
            g.DrawRectangle(AppTheme.AccentBrush, null, box, 2, 2);
            VectorIcons.Draw(g, VectorIcon.Check, box.Deflate(1), box.Width - 2, Brushes.White, 2.2);
        }
        else g.DrawRectangle(null, new Pen(AppTheme.DimTextBrush, 1.2), box.Deflate(0.5), 2, 2);
    }
    private void DrawGuides(DrawingContext g, int r, double y, int depth, bool hasChildren)
    {
        var (cont, last) = _guides[r];
        double mid = Math.Floor(y + RowHeight / 2) + 0.5;
        for (int k = 1; k < depth; k++)
            if (cont[k]) VLine(LineX(k), y, y + RowHeight);
        if (depth > 0)
        {
            double lx = LineX(depth);
            VLine(lx, y, last ? mid : y + RowHeight);
            g.DrawLine(GuidePen, new Avalonia.Point(lx, mid), new Avalonia.Point(ContentX(depth) + (hasChildren ? -1 : 12), mid));
        }
        if (hasChildren && !_ed.Collapsed.Contains(_rows[r].Object.Id)) VLine(LineX(depth + 1), y + 17, y + RowHeight);

        void VLine(double x, double top, double bottom) => g.DrawLine(GuidePen, new Avalonia.Point(x, top), new Avalonia.Point(x, bottom));
    }

    /// <summary><paramref name="level"/> 단계 줄이 매달린 세로선 자리(부모 펼침 화살표 가운데).</summary>
    private static double LineX(int level) => Math.Floor(ContentX(level - 1) + 6) + 0.5;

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
        // 계층 목록을 누르면 오브젝트를 다루는 것 — 타임라인에서 고른 키는 놓는다(Ctrl+C·V가 오브젝트에)
        _ed.ClearKeySelection();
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
            _ed.SetActive(o, !o.IsActiveAt(_ed.Frame));
            return;
        }
        if (SkinChip(o, RowTop(r), Bounds.Width) is { } chip && chip.Contains(pos))
        {
            ShowSkinMenu(o);
            return;
        }
        double chevron = ContentX(_rows[r].Depth);
        if (_rows[r].HasChildren && pos.X >= chevron && pos.X < chevron + 14)
        {
            _ed.ToggleCollapsed(o);
            return;
        }
        // 두 번 누르기는 끌지 않고 놓을 때 이름 고치기로(고른 뒤 곧바로 다시 눌러 끄는 것도 끌기가 되게)
        _renameOnRelease = e.ClickCount == 2;
        var mods = e.KeyModifiers;
        bool toggle = (mods & (KeyModifiers.Control | KeyModifiers.Meta)) != 0, range = (mods & KeyModifiers.Shift) != 0;
        _collapseOnRelease = false;
        if (range && (_anchor ?? _ed.Selected) is { } anchor && _rows.FindIndex(x => x.Object == anchor) is var a and >= 0)
        {
            // 시작 줄부터 누른 줄까지(Ctrl도 누르면 지금 고른 것에 더함)
            var span = _rows.Skip(Math.Min(a, r)).Take(Math.Abs(a - r) + 1).Select(x => x.Object);
            _ed.SetSelection(toggle ? _ed.SelectedObjects.Concat(span) : span, o);
            return;
        }
        if (toggle)
        {
            var now = _ed.SelectedObjects.ToList();
            if (!now.Remove(o)) now.Add(o);
            _ed.SetSelection(now, now.Contains(o) ? o : now.LastOrDefault());
            _anchor = o;
            return;
        }
        if (_ed.IsSelected(o) && _ed.SelectedObjects.Count > 1)
        {
            // 여럿 고른 채로 끌 수 있게 고른 것은 그대로 두고 이 줄을 앞세움
            _ed.SetSelection(_ed.SelectedObjects, o);
            _collapseOnRelease = true;
        }
        else _ed.Select(o);
        _anchor = o;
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
        if (_pressed is { } o && _dragging && _drop is { } drop) _ed.MoveSelection(o, drop.Parent, drop.Before);
        else if (_pressed is { } clicked && !_dragging)
        {
            if (_collapseOnRelease) _ed.Select(clicked);
            if (_renameOnRelease) _ed.FocusName();
        }
        _collapseOnRelease = _renameOnRelease = false;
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
        // 고른 것을 모두 옮기므로, 고른 것 아래로는 놓지 않는다(자기·자손 아래 금지)
        var moving = _ed.IsSelected(dragged) ? _ed.SelectedObjects : [dragged];
        return moving.All(m => scene.CanParent(m, result.Parent)) ? result : null;
    }

    private AnimObject? NextSibling(AnimObject o) => _ed.NextSiblingOf(o);

    /// <summary>점에 있는 줄의 오브젝트(빈 곳이면 null — VFX 끌어 놓기).</summary>
    public AnimObject? ObjectAt(Avalonia.Point p)
    {
        int r = RowAt(p.Y);
        return r >= 0 && r < _rows.Count ? _rows[r].Object : null;
    }

    /// <summary>VFX를 자식 오브젝트로 놓을 부모 줄 표시(null = 지움).</summary>
    public void ShowVfxDrop(AnimObject? parent)
    {
        if (_vfxDrop == parent) return;
        _vfxDrop = parent;
        InvalidateVisual();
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
        var items = new List<object> { Item(UiStrings.Anim_CreateEmpty, VectorIcon.Package, () => _ed.AddEmpty(o)), _ed.VfxObjectMenu(o) };
        // 복사·잘라내기는 고른 것(자식까지), 붙여넣기는 고른 것 뒤에
        var paste = Item(MainStrings.Menu_Edit_Paste_097 + " (Ctrl+V)", null, _ed.PasteObjects);
        paste.IsEnabled = _ed.CanPaste;
        if (o is not null)
        {
            items.Add(new Separator());
            items.Add(Item(UiStrings.Anim_Rename, null, _ed.FocusName));
            // 그림 없는 오브젝트도 같이(넣어 온 문서가 있으면 그 레이어, 없으면 새 빈 그림)
            items.Add(Item(UiStrings.Anim_EditInDraw, VectorIcon.Pencil, () => _ed.EditInDraw(o)));
            items.Add(Item(MainStrings.Menu_Edit_Cut_093 + " (Ctrl+X)", null, _ed.CutSelected));
            items.Add(Item(MainStrings.Menu_Edit_Copy_095 + " (Ctrl+C)", VectorIcon.Copy, _ed.CopySelected));
            items.Add(paste);
            items.Add(Item(UiStrings.Anim_Duplicate, VectorIcon.Copy, _ed.DuplicateSelected));
            if (o.ParentId is not null)
                items.Add(Item(UiStrings.Anim_Unparent, null, () => _ed.Change(null, () => _ed.Scene.Move(o, null, null, _ed.Frame))));
            items.Add(new Separator());
            items.Add(Item(UiStrings.Anim_Remove, VectorIcon.Trash, _ed.RemoveSelected));
        }
        else items.Add(paste);
        PopupMenus.Show(this, items);
    }
}
