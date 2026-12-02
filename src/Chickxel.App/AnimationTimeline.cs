using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

/// <summary>
/// 애니메이션 타임라인(유니티 도프 시트처럼): 왼쪽 이름 칸에 오브젝트(계층 차례 — 자식은 들여 씀)와 그 아래 키가 있는 값, 오른쪽에 프레임마다 칸과 키(마름모).
/// 오브젝트 줄은 그 오브젝트 키가 있는 프레임을 모아 보인다. 눈금 누르기·끌기 = 프레임 옮기기, 키 누르기 = 고르기, 키 끌기 = 키 옮기기(오브젝트 줄이면 그 프레임 키 모두),
/// 키 우클릭 = 바뀌는 모양·지우기, 휠 = 위아래, Shift+휠 = 옆으로, Ctrl(⌘)+휠 = 프레임 칸 넓이.
/// </summary>
internal sealed class AnimationTimeline : Control
{
    private const double NameWidth = 170, RulerHeight = 22, RowHeight = 20;
    private static readonly IBrush RowBrush = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
    private static readonly IBrush PastEnd = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
    private static readonly IBrush SelectedRow = new SolidColorBrush(Color.FromArgb(40, 86, 156, 214));
    private static readonly IPen TickPen = new Pen(AppTheme.BorderBrush, 1);
    private static readonly IPen PlayheadPen = new Pen(AppTheme.UnsavedBrush, 1.5);

    private readonly AnimationEditor _ed;
    /// <summary>펼침 화살표를 보일 오브젝트 줄(키가 있거나 보이는 자식이 있음).</summary>
    private readonly HashSet<AnimObject> _expandable = new();
    private readonly List<(AnimObject Object, AnimProperty? Property)> _rows = new();
    private readonly Dictionary<AnimObject, int> _depth = new();
    private double _frameWidth = 14, _scrollX, _scrollY;

    private enum Drag { None, Scrub, Key }
    private Drag _drag;
    private int _dragFrame;
    private bool _keyMoved;

    public AnimationTimeline(AnimationEditor editor)
    {
        _ed = editor;
        Focusable = true;
        ClipToBounds = true;
        MinHeight = 80;
    }

    /// <summary>
    /// 줄 목록을 다시 만든다(오브젝트·키·고른 것이 바뀜): 키가 있는 오브젝트와 고른 오브젝트만, 그 조상은 나무 모양을 위해 함께(키 없는 오브젝트는 빠짐).
    /// 접은 오브젝트(계층 목록과 같이 씀 — <see cref="AnimationEditor.Collapsed"/>)는 값 줄과 자손을 감춘다.
    /// </summary>
    public void Rebuild()
    {
        _rows.Clear();
        _depth.Clear();
        _expandable.Clear();
        var scene = _ed.Scene;
        var tree = scene.Tree();
        var keep = new HashSet<AnimObject>();
        foreach (var (o, _) in tree)
            if (o == _ed.Selected || o.Tracks.Values.Any(t => t.Keys.Count > 0))
                for (var p = o; p is not null && keep.Add(p); p = scene.Find(p.ParentId)) { }
        var hidden = new HashSet<string>();
        foreach (var (o, depth) in tree)
        {
            if (!keep.Contains(o)) continue;
            if (o.ParentId is { } parent && hidden.Contains(parent))
            {
                hidden.Add(o.Id);
                continue;
            }
            _depth[o] = depth;
            if (o.Tracks.Values.Any(t => t.Keys.Count > 0) || keep.Any(c => c.ParentId == o.Id)) _expandable.Add(o);
            _rows.Add((o, null));
            if (_ed.Collapsed.Contains(o.Id))
            {
                hidden.Add(o.Id);
                continue;
            }
            foreach (var p in Enum.GetValues<AnimProperty>())
                if (o.TrackOf(p) is not null) _rows.Add((o, p));
        }
        ClampScroll();
        InvalidateVisual();
    }

    public static string PropertyName(AnimProperty p) => p switch
    {
        AnimProperty.PositionX => UiStrings.Anim_GroupPosition + " X",
        AnimProperty.PositionY => UiStrings.Anim_GroupPosition + " Y",
        AnimProperty.PositionZ => UiStrings.Anim_GroupPosition + " Z",
        AnimProperty.RotationX => UiStrings.Anim_GroupRotation + " X",
        AnimProperty.RotationY => UiStrings.Anim_GroupRotation + " Y",
        AnimProperty.RotationZ => UiStrings.Anim_GroupRotation + " Z",
        AnimProperty.ScaleX => UiStrings.Anim_ScaleX,
        AnimProperty.ScaleY => UiStrings.Anim_ScaleY,
        _ => UiStrings.Anim_Opacity,
    };

    private double FrameX(int frame) => NameWidth + frame * _frameWidth - _scrollX;

    private int FrameAt(double x) => (int)Math.Floor((x - NameWidth + _scrollX) / _frameWidth);

    private int RowAt(double y) => y < RulerHeight ? -1 : (int)Math.Floor((y - RulerHeight + _scrollY) / RowHeight);

    /// <summary>그 줄의 키 프레임들(오브젝트 줄이면 모든 값의 키를 모음).</summary>
    private static IEnumerable<int> KeyFrames(AnimObject o, AnimProperty? p)
        => p is { } only ? o.TrackOf(only)?.Keys.Select(k => k.Frame) ?? [] : o.Tracks.Values.SelectMany(t => t.Keys).Select(k => k.Frame).Distinct();

    private void ClampScroll()
    {
        double content = _rows.Count * RowHeight, view = Math.Max(0, Bounds.Height - RulerHeight);
        _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, content - view));
        // 끝 뒤로도 넉넉히 굴려 새 키를 놓을 수 있게(지금 프레임이 더 뒤면 거기까지)
        double width = (Math.Max(_ed.Scene.Length, _ed.Frame) + 120) * _frameWidth, viewW = Math.Max(0, Bounds.Width - NameWidth);
        _scrollX = Math.Clamp(_scrollX, 0, Math.Max(0, width - viewW));
    }

    public override void Render(DrawingContext g)
    {
        var scene = _ed.Scene;
        double w = Bounds.Width, h = Bounds.Height;
        g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
        int first = Math.Max(0, FrameAt(NameWidth)), last = FrameAt(w) + 1;

        // 줄
        using (g.PushClip(new Rect(0, RulerHeight, w, Math.Max(0, h - RulerHeight))))
        {
            for (int r = 0; r < _rows.Count; r++)
            {
                double y = RulerHeight + r * RowHeight - _scrollY;
                if (y + RowHeight < RulerHeight || y > h) continue;
                var (o, p) = _rows[r];
                var rowRect = new Rect(0, y, w, RowHeight);
                if (o == _ed.Selected) g.FillRectangle(SelectedRow, rowRect);
                else if (p is null) g.FillRectangle(RowBrush, rowRect);
                // 길이 뒤는 어둡게
                double end = FrameX(scene.Length);
                if (end < w) g.FillRectangle(PastEnd, new Rect(Math.Max(NameWidth, end), y, w - Math.Max(NameWidth, end), RowHeight));
                // 키
                using (g.PushClip(new Rect(NameWidth, y, Math.Max(0, w - NameWidth), RowHeight)))
                    foreach (int f in KeyFrames(o, p))
                    {
                        if (f < first - 1 || f > last) continue;
                        double cx = FrameX(f) + _frameWidth / 2, size = p is null ? 9 : 10;
                        bool selected = _ed.SelectedKey is { } k && k.ObjectId == o.Id && k.Frame == f && (k.Property == p || k.Property is null && p is null);
                        var area = new Rect(cx - size / 2, y + (RowHeight - size) / 2, size, size);
                        VectorIcons.Draw(g, VectorIcon.Diamond, area, size, selected ? Brushes.White : p is null ? AppTheme.DimTextBrush : AppTheme.AccentBrush, 2, filled: true);
                    }
                // 이름 칸
                g.FillRectangle(AppTheme.PanelBrush, new Rect(0, y, NameWidth, RowHeight));
                if (p is null)
                {
                    bool collapsed = _ed.Collapsed.Contains(o.Id);
                    double indent = Math.Min(6, _depth.GetValueOrDefault(o)) * 10;
                    if (_expandable.Contains(o))
                        VectorIcons.Draw(g, collapsed ? VectorIcon.ChevronRight : VectorIcon.ChevronDown, new Rect(4 + indent, y + 4, 12, 12), 12, AppTheme.DimTextBrush, 2);
                    AppTheme.DrawTextIn(g, o.Name, new Rect(20 + indent, y, Math.Max(1, NameWidth - 24 - indent), RowHeight), AppTheme.TextBrush, 12, bold: true);
                }
                else
                {
                    double indent = Math.Min(6, _depth.GetValueOrDefault(o)) * 10;
                    AppTheme.DrawTextIn(g, PropertyName(p.Value), new Rect(30 + indent, y, Math.Max(1, NameWidth - 34 - indent), RowHeight), AppTheme.DimTextBrush, 11);
                }
            }
        }
        if (_rows.Count == 0)
            AppTheme.DrawText(g, UiStrings.Anim_TimelineEmpty, new Avalonia.Point(NameWidth + 10, RulerHeight + 8), AppTheme.DimTextBrush, 12);

        // 눈금 줄
        g.FillRectangle(AppTheme.PanelBrush, new Rect(0, 0, w, RulerHeight));
        int labelEvery = _frameWidth >= 24 ? 1 : _frameWidth >= 12 ? 5 : 10;
        using (g.PushClip(new Rect(NameWidth, 0, Math.Max(0, w - NameWidth), h)))
        {
            for (int f = first; f <= last; f++)
            {
                double x = FrameX(f);
                bool major = f % labelEvery == 0;
                g.DrawLine(TickPen, new Avalonia.Point(x, major ? 8 : 15), new Avalonia.Point(x, RulerHeight));
                if (major) AppTheme.DrawText(g, f.ToString(CultureInfo.CurrentCulture), new Avalonia.Point(x + 2, 2), f < scene.Length ? AppTheme.DimTextBrush : AppTheme.BorderBrush, 10);
            }
            // 지금 프레임
            double px = FrameX(_ed.Frame);
            g.FillRectangle(new SolidColorBrush(Color.FromArgb(70, 235, 64, 64)), new Rect(px, 0, _frameWidth, RulerHeight));
            g.DrawLine(PlayheadPen, new Avalonia.Point(px + _frameWidth / 2, 0), new Avalonia.Point(px + _frameWidth / 2, h));
        }
        g.DrawLine(TickPen, new Avalonia.Point(0, RulerHeight), new Avalonia.Point(w, RulerHeight));
        g.DrawLine(TickPen, new Avalonia.Point(NameWidth, 0), new Avalonia.Point(NameWidth, h));
    }

    /// <summary>점에 있는 키(줄·프레임, 없으면 null).</summary>
    private (int Row, int Frame)? KeyAt(Avalonia.Point p)
    {
        int r = RowAt(p.Y);
        if (r < 0 || r >= _rows.Count || p.X < NameWidth) return null;
        var (o, prop) = _rows[r];
        foreach (int f in KeyFrames(o, prop))
            if (Math.Abs(FrameX(f) + _frameWidth / 2 - p.X) <= Math.Max(6, _frameWidth / 2)) return (r, f);
        return null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        var p = point.Position;
        if (p.Y < RulerHeight && p.X >= NameWidth)
        {
            if (!point.Properties.IsLeftButtonPressed) return;
            _drag = Drag.Scrub;
            _ed.SetFrame(FrameAt(p.X));
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        int r = RowAt(p.Y);
        if (r < 0 || r >= _rows.Count) return;
        var (o, prop) = _rows[r];
        if (p.X < NameWidth)
        {
            if (prop is null && _expandable.Contains(o) && p.X < 18 + Math.Min(6, _depth.GetValueOrDefault(o)) * 10)
            {
                _ed.ToggleCollapsed(o);
                e.Handled = true;
                return;
            }
            _ed.Select(o);
            e.Handled = true;
            return;
        }
        if (KeyAt(p) is { } key)
        {
            _ed.SelectedKey = (o.Id, prop, key.Frame);
            _ed.Select(o);
            if (point.Properties.IsRightButtonPressed)
            {
                ShowKeyMenu(o, prop, key.Frame);
                e.Handled = true;
                return;
            }
            if (!point.Properties.IsLeftButtonPressed) return;
            _ed.SetFrame(key.Frame);
            _drag = Drag.Key;
            _dragFrame = key.Frame;
            _keyMoved = false;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;
        _ed.SelectedKey = null;
        _ed.Select(o);
        _ed.SetFrame(FrameAt(p.X));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag == Drag.None) return;
        int f = Math.Max(0, FrameAt(e.GetPosition(this).X));
        if (_drag == Drag.Scrub)
        {
            _ed.SetFrame(f);
            return;
        }
        if (f == _dragFrame || _ed.SelectedKey is not { } k || _ed.Scene.Find(k.ObjectId) is not { } o) return;
        // 옮길 자리에 이미 키가 있는 값은 덮지 않게, 오브젝트 줄이면 그 프레임의 키가 있는 값 모두 옮긴다
        var tracks = o.Tracks.Where(t => (k.Property is null || t.Key == k.Property) && t.Value.At(_dragFrame) is not null).Select(t => t.Value).ToList();
        if (tracks.Count == 0 || tracks.Any(t => t.At(f) is not null)) return;
        if (!_keyMoved)
        {
            _keyMoved = true;
            _ed.PushUndo();
        }
        foreach (var t in tracks) t.Move(_dragFrame, f);
        _dragFrame = f;
        _ed.SelectedKey = (k.ObjectId, k.Property, f);
        _ed.SetFrame(f);
        _ed.Edited();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _drag = Drag.None;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Ui.HasCommand(e.KeyModifiers))
        {
            double old = _frameWidth;
            _frameWidth = Math.Clamp(_frameWidth * (e.Delta.Y > 0 ? 1.2 : 1 / 1.2), 4, 48);
            // 마우스 아래 프레임이 그 자리에 남게
            double x = e.GetPosition(this).X - NameWidth;
            _scrollX = (_scrollX + x) * (_frameWidth / old) - x;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) || Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y))
            _scrollX -= (Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y) ? e.Delta.X : e.Delta.Y) * _frameWidth * 3;
        else _scrollY -= e.Delta.Y * RowHeight * 2;
        ClampScroll();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ClampScroll();
    }

    private void ShowKeyMenu(AnimObject o, AnimProperty? prop, int frame)
    {
        var current = prop is { } p && o.TrackOf(p)?.At(frame) is { } key ? key.Ease : (AnimEase?)null;
        var items = new List<object>();
        foreach (var (ease, text) in new[]
                 {
                     (AnimEase.Linear, UiStrings.Anim_EaseLinear), (AnimEase.EaseIn, UiStrings.Anim_EaseIn), (AnimEase.EaseOut, UiStrings.Anim_EaseOut),
                     (AnimEase.EaseInOut, UiStrings.Anim_EaseInOut), (AnimEase.Step, UiStrings.Anim_EaseStep),
                 })
        {
            var item = new MenuItem { Header = text, ToggleType = MenuItemToggleType.Radio, IsChecked = current == ease };
            item.Click += (_, _) => _ed.SetEase(o, prop, frame, ease);
            items.Add(item);
        }
        items.Add(new Separator());
        var delete = new MenuItem { Header = UiStrings.Anim_DeleteKey, Icon = Ui.Icon(VectorIcon.Trash, 14) };
        delete.Click += (_, _) => _ed.DeleteSelectedKey();
        items.Add(delete);
        PopupMenus.Show(this, items);
    }
}
