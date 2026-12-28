using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 영역 창(모드리스, 하나만 — <b>프레임·레이어 &gt; 영역…</b>, 영역 도구 설정의 <b>영역 목록…</b>): 왼쪽에 영역 목록(더하기·지우기·순서),
/// 오른쪽에 고른 영역의 속성(이름·종류·색·사용자 데이터)과 지금 프레임의 모양(위치·크기, 9-slice 가운데 칸, 피벗)·키(넣기·빼기·이 프레임부터 없음).
/// 고치면 바로 문서에 적용되고 실행취소 한 단계가 된다(이 창에서도 실행취소·다시 실행 단축키가 듣는다). 목록에서 고른 영역이 캔버스의 영역 도구가 고른 영역이다.
/// </summary>
public sealed class RegionsWindow : Window
{
    private static RegionsWindow? _instance;

    private readonly EditorContext _ctx;
    private readonly ListBox _list = new() { Width = 230, Height = 260, Margin = new Thickness(3) };
    private readonly Button _delete, _up, _down, _colorButton, _addKey, _removeKey, _emptyKey;
    private readonly Border _colorSwatch = new() { Width = 30, Height = 14, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1) };
    private readonly TextBox _name, _data;
    private readonly ComboBox _kind;
    private readonly NumericUpDown _x, _y, _cl, _ct, _cr, _cb, _px, _py;
    private readonly SizeField _size;
    private readonly CheckBox _useCenter, _usePivot;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 330, Margin = new Thickness(3) };
    private readonly TextBlock _keys = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 330, Margin = new Thickness(3), Foreground = AppTheme.DimTextBrush };
    private readonly TextBlock _frameTitle;
    private readonly Control _props, _frameBox, _sizeRow, _centerRows, _pivotRow;
    private bool _updating;

    private RegionsWindow(EditorContext ctx)
    {
        _ctx = ctx;
        Title = UiStrings.Region_WindowTitle;
        ShowInTaskbar = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // ── 목록
        _list.SelectionChanged += (_, _) => { if (!_updating) _ctx.SelectRegion(_list.SelectedIndex); };
        var addBox = Ui.Button(VectorIcon.Plus, UiStrings.Region_KindBox, (_, _) => Add(RegionKind.Box)).Tip(UiStrings.Region_AddBoxTip);
        var addPoint = Ui.Button(VectorIcon.Plus, UiStrings.Region_KindPoint, (_, _) => Add(RegionKind.Point)).Tip(UiStrings.Region_AddPointTip);
        _delete = Ui.ActionButton(VectorIcon.Trash, UiStrings.Region_Delete, (_, _) => _ctx.RemoveSelectedRegion()).Tip(UiStrings.Region_DeleteTip);
        _up = Ui.ActionButton(VectorIcon.ArrowUp, UiStrings.Region_MoveUp, (_, _) => _ctx.MoveRegion(_ctx.SelectedRegion, _ctx.SelectedRegion - 1)).Tip(UiStrings.Region_MoveTip);
        _down = Ui.ActionButton(VectorIcon.ArrowDown, UiStrings.Region_MoveDown, (_, _) => _ctx.MoveRegion(_ctx.SelectedRegion, _ctx.SelectedRegion + 1)).Tip(UiStrings.Region_MoveTip);
        var listBox = Ui.Group(UiStrings.Region_ListGroup, Ui.Stack(_list, Ui.Row(addBox, addPoint, _up, _down, _delete)));

        // ── 속성(이름·사용자 데이터는 칸을 떠나거나 이름 칸에서 Enter를 누르면 적용)
        _name = Ui.Text("", 200);
        _name.MaxLength = Region.MaxNameLength;
        _name.LostFocus += (_, _) => CommitName();
        _name.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            CommitName();
        };
        _kind = Ui.Combo(110, UiStrings.Region_KindBox, UiStrings.Region_KindPoint);
        _kind.SelectionChanged += (_, _) =>
        {
            if (_updating || _kind.SelectedIndex < 0 || _ctx.SelectedRegionObject is not { } r) return;
            Apply(r with { Kind = (RegionKind)_kind.SelectedIndex });
        };
        _colorButton = new Button { Content = _colorSwatch, Margin = new Thickness(3), Padding = new Thickness(4) }.Tip(UiStrings.Region_ColorTip);
        _colorButton.Click += (_, _) =>
        {
            if (_ctx.SelectedRegionObject is not { } r || Ui.PickColor(this, r.Color, UiStrings.Region_Color) is not { } picked) return;
            if (_ctx.SelectedRegionObject is { } now) Apply(now with { Color = picked.WithAlpha(255) });
        };
        _data = new TextBox
        {
            Width = 330, Height = 72, Margin = new Thickness(3), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            MaxLength = Region.MaxUserDataLength,
        }.Tip(UiStrings.Region_UserDataTip);
        _data.LostFocus += (_, _) =>
        {
            if (_updating || _ctx.SelectedRegionObject is not { } r) return;
            Apply(r with { UserData = _data.Text ?? "" });
        };
        _props = Ui.Group(UiStrings.Region_PropsGroup, Ui.Stack(
            Ui.Row(Ui.Label(UiStrings.Region_Name), _name),
            Ui.Row(Ui.Label(UiStrings.Region_Kind), _kind, Ui.Label(UiStrings.Region_Color), _colorButton),
            Ui.Label(UiStrings.Region_UserData),
            _data));

        // ── 지금 프레임의 모양과 키
        const int Limit = Region.CoordinateLimit;
        _x = ShapeNum(-Limit, Limit);
        _y = ShapeNum(-Limit, Limit);
        _size = new SizeField(1, Limit, 1, 1, 60, link: false);
        _size.Changed += (_, _) => CommitShape();
        _useCenter = Ui.Check(UiStrings.Region_Center).Tip(UiStrings.Region_CenterTip);
        _usePivot = Ui.Check(UiStrings.Region_Pivot).Tip(UiStrings.Region_PivotTip);
        _useCenter.IsCheckedChanged += (_, _) => CommitShape();
        _usePivot.IsCheckedChanged += (_, _) => CommitShape();
        _cl = ShapeNum(0, Limit);
        _ct = ShapeNum(0, Limit);
        _cr = ShapeNum(0, Limit);
        _cb = ShapeNum(0, Limit);
        _px = ShapeNum(-Limit, Limit);
        _py = ShapeNum(-Limit, Limit);
        _sizeRow = Ui.Row(Ui.Label(UiStrings.Region_Size), _size);
        _centerRows = Ui.Stack(_useCenter, Ui.Row(Ui.Label("L"), _cl, Ui.Label("R"), _cr, Ui.Label("T"), _ct, Ui.Label("B"), _cb));
        _pivotRow = Ui.Row(_usePivot, Ui.Label("X"), _px, Ui.Label("Y"), _py);
        _addKey = Ui.Button(VectorIcon.Diamond, UiStrings.Region_AddKey, (_, _) => _ctx.AddRegionKeyHere()).Tip(UiStrings.Region_AddKeyTip);
        _removeKey = Ui.Button(UiStrings.Region_RemoveKey, (_, _) => _ctx.RemoveRegionKeyHere()).Tip(UiStrings.Region_RemoveKeyTip);
        _emptyKey = Ui.Button(UiStrings.Region_EmptyKey, (_, _) => _ctx.AddRegionEmptyKeyHere()).Tip(UiStrings.Region_EmptyKeyTip);
        var frameGroup = Ui.Group("", Ui.Stack(
            _status,
            Ui.Row(Ui.Label(UiStrings.Region_Position), Ui.Label("X"), _x, Ui.Label("Y"), _y),
            _sizeRow,
            _centerRows,
            _pivotRow,
            Ui.Row(_addKey, _removeKey, _emptyKey),
            _keys));
        _frameTitle = (TextBlock)((StackPanel)frameGroup.Child!).Children[0];
        _frameBox = frameGroup;

        var right = new StackPanel { Children = { _props, _frameBox } };
        var close = new Button { Content = UiStrings.Region_Close, MinWidth = 90, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 2, 0) };
        close.Click += (_, _) => Close();
        var columns = new StackPanel { Orientation = Orientation.Horizontal, Children = { listBox, right } };
        Content = new StackPanel { Margin = new Thickness(10), Children = { columns, close } };

        _ctx.ProjectChanged += OnProjectChanged;
        _ctx.ProjectReplaced += OnChanged;
        _ctx.CurrentChanged += OnChanged;
        _ctx.RegionSelectionChanged += OnChanged;
        _ctx.ViewChanged += OnViewChanged;
        KeyDown += (_, e) =>
        {
            // 글 입력란의 키는 건드리지 않는다(입력란의 실행취소·Esc는 입력란 것).
            if (e.Source is TextBox) return;
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
                return;
            }
            if (Owner is MainForm main && main.RunUndoKey(e)) e.Handled = true;
        };
        RebuildList();
        RefreshDetails();
    }

    /// <summary>영역 창을 연다(이미 열려 있으면 앞으로).</summary>
    public static void Open(EditorContext ctx, Visual? owner)
    {
        if (_instance is { } w)
        {
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
            return;
        }
        w = new RegionsWindow(ctx);
        _instance = w;
        w.Closed += (_, _) => { if (ReferenceEquals(_instance, w)) _instance = null; };
        if ((Ui.MainWindow ?? Ui.Owner(owner)) is { } main && !ReferenceEquals(main, w)) w.Show(main);
        else w.Show();
    }

    protected override void OnClosed(EventArgs e)
    {
        _ctx.ProjectChanged -= OnProjectChanged;
        _ctx.ProjectReplaced -= OnChanged;
        _ctx.CurrentChanged -= OnChanged;
        _ctx.RegionSelectionChanged -= OnChanged;
        _ctx.ViewChanged -= OnViewChanged;
        base.OnClosed(e);
    }

    private NumericUpDown ShapeNum(int min, int max)
    {
        var num = Ui.Num(min, max, 0, 60);
        num.ValueChanged += (_, _) => CommitShape();
        return num;
    }

    private void OnProjectChanged(object? sender, ProjectChangedEventArgs e)
    {
        if ((e.Change & (ProjectChange.Regions | ProjectChange.Frames | ProjectChange.Canvas)) == 0) return;
        RebuildList();
        RefreshDetails();
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        RebuildList();
        RefreshDetails();
    }

    /// <summary>캔버스에서 끄는 동안(미리보기 값) 숫자가 따라가게.</summary>
    private void OnViewChanged(object? sender, EventArgs e) => RefreshShape();

    // ───────────── 목록 ─────────────

    private void RebuildList()
    {
        _updating = true;
        try
        {
            _list.Items.Clear();
            var regions = _ctx.Project?.Regions ?? [];
            int frame = _ctx.CurrentFrame;
            foreach (var r in regions)
            {
                var swatch = new Border { Width = 12, Height = 12, Background = AppTheme.Brush(r.Color.ToColor()), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                var icon = Ui.Icon(r.Kind == RegionKind.Point ? VectorIcon.Crosshair : VectorIcon.Square, 12);
                icon.Margin = new Thickness(0, 0, 5, 0);
                var name = new TextBlock { Text = r.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                var row = new DockPanel { LastChildFill = true };
                // 지금 프레임에 키가 있으면 마름모(없음 키는 빈 마름모), 영역이 없는 프레임이면 이름을 흐리게
                if (r.KeyAt(frame) is { } key)
                {
                    var mark = Ui.Icon(VectorIcon.Diamond, 10, filled: key.Shape is not null);
                    mark.Margin = new Thickness(6, 0, 0, 0);
                    DockPanel.SetDock(mark, Dock.Right);
                    row.Children.Add(mark);
                }
                if (r.ShapeAt(frame) is null) name.Foreground = AppTheme.DimTextBrush;
                DockPanel.SetDock(swatch, Dock.Left);
                DockPanel.SetDock(icon, Dock.Left);
                row.Children.Add(swatch);
                row.Children.Add(icon);
                row.Children.Add(name);
                _list.Items.Add(new ListBoxItem { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 3) });
            }
            if (regions.Count == 0)
                _list.Items.Add(new ListBoxItem { Content = new TextBlock { Text = UiStrings.Region_Empty, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush }, IsEnabled = false });
            _list.SelectedIndex = _ctx.SelectedRegion;
        }
        finally
        {
            _updating = false;
        }
    }

    private void Add(RegionKind kind)
    {
        if (_ctx.AddRegion(kind, _ctx.DefaultRegionShape(kind)) is { } error) Ui.Error(this, error);
    }

    // ───────────── 고른 영역 ─────────────

    private void RefreshDetails()
    {
        var region = _ctx.SelectedRegionObject;
        int index = _ctx.SelectedRegion, count = _ctx.Project?.Regions.Count ?? 0;
        _props.IsEnabled = _frameBox.IsEnabled = region is not null;
        _delete.IsEnabled = region is not null;
        _up.IsEnabled = index > 0;
        _down.IsEnabled = index >= 0 && index < count - 1;
        _frameTitle.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Region_FrameGroup, _ctx.CurrentFrame + 1);
        _updating = true;
        try
        {
            // 글을 고치는 중인 칸은 덮어쓰지 않는다
            if (!_name.IsFocused) _name.Text = region?.Name ?? "";
            if (!_data.IsFocused) _data.Text = region?.UserData ?? "";
            _kind.SelectedIndex = region is null ? -1 : (int)region.Kind;
            _colorSwatch.Background = region is null ? null : AppTheme.Brush(region.Color.ToColor());
        }
        finally
        {
            _updating = false;
        }
        if (region is null)
        {
            _status.Text = UiStrings.Region_NoneSelected;
            _keys.Text = "";
            return;
        }
        int frame = _ctx.CurrentFrame;
        _addKey.IsEnabled = region.KeyAt(frame) is not { Shape: not null };
        _removeKey.IsEnabled = region.HasKey(frame);
        _emptyKey.IsEnabled = region.ShapeAt(frame) is not null;
        _keys.Text = region.Keys.Count == 0
            ? UiStrings.Region_KeysNone
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Region_Keys, string.Join(", ", region.Keys.Select(k => (k.Frame + 1).ToString(System.Globalization.CultureInfo.CurrentCulture))));
        RefreshShape();
    }

    /// <summary>지금 프레임의 모양(끄는 중이면 미리보기 값)을 숫자 칸에 보인다. 영역이 없는 프레임이면 칸을 잠근다.</summary>
    private void RefreshShape()
    {
        if (_ctx.SelectedRegionObject is not { } region) return;
        var shape = _ctx.ShownRegionShape(_ctx.SelectedRegion);
        bool box = region.Kind == RegionKind.Box;
        _status.Text = _ctx.RegionStatus(region);
        _sizeRow.IsVisible = _centerRows.IsVisible = _pivotRow.IsVisible = box;
        foreach (var c in new Control[] { _x, _y, _size, _useCenter, _usePivot }) c.IsEnabled = shape is not null;
        if (shape is not { } s)
        {
            foreach (var c in new Control[] { _cl, _ct, _cr, _cb, _px, _py }) c.IsEnabled = false;
            return;
        }
        _updating = true;
        try
        {
            var b = s.Bounds;
            _x.Value = b.X;
            _y.Value = b.Y;
            if (box)
            {
                var size = new PixelSize(b.Width, b.Height);
                if (_size.Size != size) _size.Size = size;
                _useCenter.IsChecked = s.Center is not null;
                _usePivot.IsChecked = s.Pivot is not null;
                // 가운데 칸은 9-slice 테두리처럼 네 변에서 잰 값으로 보인다
                var c = s.Center ?? new Rectangle(0, 0, b.Width, b.Height);
                _cl.Value = c.Left;
                _ct.Value = c.Top;
                _cr.Value = b.Width - c.Right;
                _cb.Value = b.Height - c.Bottom;
                _px.Value = s.Pivot?.X ?? 0;
                _py.Value = s.Pivot?.Y ?? 0;
            }
            foreach (var n in new[] { _cl, _ct, _cr, _cb }) n.IsEnabled = s.Center is not null;
            _px.IsEnabled = _py.IsEnabled = s.Pivot is not null;
        }
        finally
        {
            _updating = false;
        }
    }

    private void Apply(Region region)
    {
        if (_ctx.SetRegion(_ctx.SelectedRegion, region) is { } error) Ui.Error(this, error);
    }

    private void CommitName()
    {
        if (_updating || _ctx.SelectedRegionObject is not { } r) return;
        var name = (_name.Text ?? "").Trim();
        if (name == r.Name) return;
        // 비었거나 겹치는 이름은 까닭을 알리고 원래 이름으로 되돌린다
        if (_ctx.SetRegion(_ctx.SelectedRegion, r with { Name = name }) is { } error)
        {
            _name.Text = r.Name;
            Ui.Error(this, error);
        }
    }

    /// <summary>숫자 칸의 값을 지금 프레임의 모양으로 적용한다(<see cref="EditorContext.SetRegionShapeHere"/> — 실행취소 한 단계).</summary>
    private void CommitShape()
    {
        if (_updating || _ctx.SelectedRegionObject is not { } region || _ctx.ShownRegionShape(_ctx.SelectedRegion) is null) return;
        int x = (int)_x.NumValue(), y = (int)_y.NumValue();
        if (region.Kind == RegionKind.Point)
        {
            _ctx.SetRegionShapeHere(RegionShape.At(x, y));
            return;
        }
        var size = _size.Size;
        int w = Math.Max(1, size.Width), h = Math.Max(1, size.Height);
        Rectangle? center = null;
        if (_useCenter.On())
        {
            // 처음 켜면 테두리 0(상자 전체), 그 뒤로는 칸의 값
            int l = _cl.IsEnabled ? (int)_cl.NumValue() : 0, t = _ct.IsEnabled ? (int)_ct.NumValue() : 0;
            int r = _cr.IsEnabled ? (int)_cr.NumValue() : 0, b = _cb.IsEnabled ? (int)_cb.NumValue() : 0;
            l = Math.Clamp(l, 0, w - 1);
            t = Math.Clamp(t, 0, h - 1);
            center = Rectangle.FromLTRB(l, t, Math.Max(l + 1, w - r), Math.Max(t + 1, h - b));
        }
        Point? pivot = _usePivot.On() ? new Point(_px.IsEnabled ? (int)_px.NumValue() : 0, _py.IsEnabled ? (int)_py.NumValue() : 0) : null;
        _ctx.SetRegionShapeHere(new RegionShape(new Rectangle(x, y, w, h), center, pivot));
    }
}
