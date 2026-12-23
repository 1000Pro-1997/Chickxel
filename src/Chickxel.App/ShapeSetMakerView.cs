using Avalonia.Controls.Templates;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 기능 제작의 "모양 펜 세트" 쪽: 모양 펜 세트(<see cref="StampSet"/>)를 고른다·만든다·고친다.
/// 왼쪽 = 세트 목록(내 세트, 그다음 받은 세트 — 받은 세트는 들어온 길 아이콘)과 새 세트·캔버스에서 새 세트·세트 파일 가져오기·세트 관리,
/// 가운데 = 고른 세트의 모양 격자(체커 바탕 위 불투명도 그대로, 누르면 고름)와 모양 더하기(선택 영역·지금 셀·PNG)·지우기·앞으로·뒤로·캔버스에서 편집
/// (받은 세트는 처음 고칠 때 원본은 그대로 두고 내 세트로 복사해 고침 — <see cref="Editable"/>),
/// 오른쪽 = 물결 획 미리보기(모양 펜처럼 겹치지 않게 이어 찍음)와 모양 수·최대 크기, 저장(이름)·도구에서 쓰기·올리기.
/// 모양을 고치면 곧바로 <see cref="EditorContext.NotifyShapeSetsEdited"/>로 알려 메인 창이 저장한다(세트 모음 동작은 <see cref="ShapeSetActions"/>).
/// </summary>
internal sealed class ShapeSetMakerView : UserControl
{
    /// <summary>모양 칸 한 변(px).</summary>
    private const int TileSide = 72;
    /// <summary>미리보기 물결 획을 나누는 마디 수.</summary>
    private const int WaveSteps = 64;

    private readonly EditorContext _ctx;
    private readonly Func<Window> _owner;
    private readonly Func<MainForm?> _main;
    private readonly ListBox _list = new() { MinHeight = 120 };
    private readonly WrapPanel _tiles = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _empty = new() { TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(4) };
    private readonly TextBlock _readOnly = new()
    {
        Text = UiStrings.ShapeMaker_ReadOnlyNote, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
        VerticalAlignment = VerticalAlignment.Center, MaxWidth = 360,
    };
    private readonly ToolOptionsPanel.StampView _stroke = new() { Width = 288, Height = 124, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _summary = new() { Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
    private readonly TextBox _name;
    private readonly Button _add, _delete, _earlier, _later, _editOnCanvas, _fromCanvas, _save, _use, _publish;
    private readonly PublishNudge _nudge;
    private bool _updating, _shutDown;
    /// <summary>받은 세트를 고치려고 방금 내 세트로 복사했다는 안내(다음 상태 글 앞에 붙임 — <see cref="ShowStatus"/>, 다른 세트를 고르면 버림).</summary>
    private string? _copiedNote;
    /// <summary>이름 칸을 고친 뒤 아직 저장하지 않았는지(세트 모음이 바뀌어도 쓰던 이름을 덮지 않게).</summary>
    private bool _nameDirty;
    /// <summary>이름 칸이 보이는 세트의 이름표.</summary>
    private string? _nameFor;

    /// <summary>고른 세트의 이름표(내 세트, 또는 받은 세트의 에셋 ID).</summary>
    private string? _setId;

    /// <summary>고른 모양 번호(세트 안).</summary>
    private int _shape;

    public ShapeSetMakerView(EditorContext ctx, Func<Window> owner, Func<MainForm?> main)
    {
        _ctx = ctx;
        _owner = owner;
        _main = main;
        _setId = ctx.ShapePenSet?.Id;

        // ── 왼쪽: 세트 목록
        _list.ItemTemplate = new FuncDataTemplate<StampSet>((set, _) => set is null ? null : SetItem(set));
        _list.SelectionChanged += (_, _) =>
        {
            if (!_updating && _list.SelectedItem is StampSet set && set.Id != _setId) Select(set.Id);
        };
        AssetMenu.Attach<StampSet>(_list, set => ShapeSetActions.Menu(_owner, _ctx, set, s =>
        {
            if (_main() is { } main) main.EditShapeSetOnCanvas(s.Id);
        }, ShowStatus));
        AppAssets.WarmLatest();
        var newSet = Ui.ActionButton(VectorIcon.Plus, UiStrings.ShapeMaker_NewSet, (_, _) => NewSet()).Tip(UiStrings.ShapeMaker_NewSetTip);
        _fromCanvas = Ui.Button(VectorIcon.Film, UiStrings.ShapeMaker_FromCanvas, (_, _) => NewSetFromCanvas()).Tip(UiStrings.ShapeMaker_FromCanvasTip);
        var import = Ui.ActionButton(VectorIcon.Download, UiStrings.ShapeMaker_Import, (_, _) => ImportFiles()).Tip(UiStrings.ShapeMaker_ImportTip);
        var manage = Ui.Button(VectorIcon.Package, UiStrings.ShapeMaker_Manage, (_, _) => AssetManagerWindow.OpenShapeSets(_owner(), _setId)).Tip(UiStrings.ShapeMaker_ManageTip);
        var listButtons = new WrapPanel { Orientation = Orientation.Horizontal, Children = { newSet, _fromCanvas, import, manage } };
        var listPanel = new DockPanel();
        DockPanel.SetDock(listButtons, Dock.Bottom);
        listPanel.Children.Add(listButtons);
        listPanel.Children.Add(_list);
        var left = BrushTipMakerView.FillGroup(UiStrings.ShapeMaker_ListTitle, listPanel);
        left.Width = 250;

        // ── 가운데: 모양 격자와 모양 동작
        _add = Ui.Button(VectorIcon.ChevronDown, UiStrings.ShapeMaker_AddShape, iconAfter: true).Tip(UiStrings.ShapeMaker_AddShapeTip);
        _add.Click += (_, _) => PopupMenus.Show(_add, AddShapeMenu(), Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft);
        _delete = Ui.ActionButton(VectorIcon.Trash, UiStrings.ShapeMaker_DeleteShape, (_, _) => DeleteShape()).Tip(UiStrings.ShapeMaker_DeleteShapeTip);
        _earlier = Ui.ActionButton(VectorIcon.ArrowLeft, UiStrings.ShapeMaker_MoveEarlier, (_, _) => MoveShape(-1)).Tip(UiStrings.ShapeMaker_MoveEarlierTip);
        _later = Ui.ActionButton(VectorIcon.ArrowRight, UiStrings.ShapeMaker_MoveLater, (_, _) => MoveShape(1)).Tip(UiStrings.ShapeMaker_MoveLaterTip);
        _editOnCanvas = Ui.Button(VectorIcon.Image, UiStrings.ShapeMaker_EditOnCanvas, (_, _) => EditOnCanvas()).Tip(UiStrings.ShapeMaker_EditOnCanvasTip);
        var tools = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { _add, _delete, _earlier, _later, _editOnCanvas, _readOnly, Ui.InfoBadge(UiStrings.ShapeMaker_ShapesInfo) },
        };
        foreach (var c in tools.Children) c.VerticalAlignment = VerticalAlignment.Center;
        var grid = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new StackPanel { Children = { _empty, _tiles } },
        };
        var shapePanel = new DockPanel();
        DockPanel.SetDock(tools, Dock.Bottom);
        shapePanel.Children.Add(tools);
        shapePanel.Children.Add(grid);
        var center = BrushTipMakerView.FillGroup(UiStrings.ShapeMaker_ShapesTitle, shapePanel);
        center.Margin = new Thickness(8, 0);

        // ── 오른쪽: 미리보기, 저장
        var preview = Ui.Group(UiStrings.ShapeMaker_PreviewTitle, Ui.Stack(_stroke, _summary, new TextBlock
        {
            Text = UiStrings.ShapeMaker_PreviewNote, TextWrapping = TextWrapping.Wrap, MaxWidth = 280, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
        }));
        _name = new TextBox { Width = 200, Watermark = UiStrings.ShapeMaker_NameWatermark };
        // TextChanged는 다음 차례에 오므로(_updating으로 못 거름) 넣어 둔 이름과 다를 때만 고침으로 본다
        _name.TextChanged += (_, _) => { if (_name.Text != _loadedName) _nameDirty = true; };
        _save = Ui.Button(VectorIcon.Save, UiStrings.ShapeMaker_Save, (_, _) => Save()).Tip(UiStrings.ShapeMaker_SaveTip);
        _use = Ui.Button(VectorIcon.Pencil, UiStrings.ShapeMaker_UseInTool, (_, _) => UseInTool()).Tip(UiStrings.ShapeMaker_UseInToolTip);
        _publish = Ui.ActionButton(VectorIcon.Globe, UiStrings.ShapeMaker_Publish, async (_, _) => await PublishAsync());
        _nudge = new PublishNudge(_publish, UiStrings.ShapeMaker_PublishTip);
        _publish.Tip(UiStrings.ShapeMaker_PublishTip);
        var saveBox = Ui.Group(UiStrings.ShapeMaker_SaveTitle, Ui.Stack(Ui.Row(Ui.Label(UiStrings.ShapeMaker_Name), _name),
            new WrapPanel { Orientation = Orientation.Horizontal, Children = { _save, _use, _publish } }, _status));
        var right = new StackPanel { Width = 310, Spacing = 8, Children = { preview, saveBox } };

        var columns = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        columns.Children.AddRange([left, right, center]);
        Content = new Border { Padding = new Thickness(10), Child = columns };
        this.HelpAt("screen-shape-set-maker");

        _ctx.ShapeSetsChanged += OnSetsChanged;
        _ctx.InstalledShapeSetsChanged += OnSetsChanged;
        AppAssets.Changed += OnAssetsChanged;
        Refresh();
    }

    /// <summary>고른 세트(내 세트 먼저, 없으면 받은 세트 — 지워졌으면 null).</summary>
    private StampSet? Current
        => _setId is null ? null : _ctx.ShapeSets.Find(_setId) ?? _ctx.InstalledShapeSets.FirstOrDefault(s => s.Id == _setId);

    /// <summary>고칠 수 있는 내 세트인지(받은 세트가 아님).</summary>
    private bool IsMine(StampSet? set) => set is not null && !_ctx.IsInstalledShapeSet(set);

    private void OnSetsChanged(object? sender, EventArgs e) => Refresh();

    private void OnAssetsChanged() => Dispatcher.UIThread.Post(Refresh);

    /// <summary>
    /// 세트 목록 한 줄: 첫 모양 썸네일 + 이름. 받은 세트는 앞에 들어온 길 아이콘(상점·앱 기본 설치 = 지구, 패키지 파일 = 상자)과 그 길을 적은 풍선(도구 설정의 세트 목록과 같음).
    /// </summary>
    private Control SetItem(StampSet set)
    {
        var row = Ui.Row(new ToolOptionsPanel.StampView { Image = set.Shapes.FirstOrDefault(), Width = 24, Height = 24 },
            new TextBlock { Text = set.DisplayName, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        if (_ctx.IsInstalledShapeSet(set) && AppAssets.Catalog.Find(set.Id) is { } entry)
        {
            row.Children.Insert(1, Ui.Icon(entry.Source == AssetSources.File ? VectorIcon.Package : VectorIcon.Globe, 12));
            ToolTip.SetTip(row, AppAssets.SourceText(entry.Source));
        }
        return row;
    }

    /// <summary>세트를 고른다(다른 세트로 바꾸면 반짝임을 멈추고 첫 모양부터, 이름 칸도 그 세트로).</summary>
    private void Select(string? id)
    {
        _copiedNote = null;
        if (id != _setId)
        {
            _nudge.Stop();
            ShowStatus("");
        }
        _setId = id;
        _shape = 0;
        _nameDirty = false;
        Refresh();
    }

    /// <summary>세트 목록을 다시 채우고(내 세트·받은 세트가 바뀌었을 때) 고른 세트를 보인다. 고른 세트가 없어졌으면 첫 세트.</summary>
    private void Refresh()
    {
        if (_shutDown) return;
        var sets = _ctx.AllShapeSets.ToList();
        if (Current is null) _setId = sets.FirstOrDefault()?.Id;
        _updating = true;
        try
        {
            _list.ItemsSource = sets;
            _list.SelectedItem = Current;
        }
        finally { _updating = false; }
        ShowSet();
    }

    /// <summary>고른 세트의 모양 격자·단추·이름·미리보기를 맞춘다.</summary>
    private void ShowSet()
    {
        var set = Current;
        bool mine = IsMine(set);
        int count = set?.Shapes.Count ?? 0;
        _shape = Math.Clamp(_shape, 0, Math.Max(0, count - 1));
        _tiles.Children.Clear();
        for (int i = 0; i < count; i++) _tiles.Children.Add(Tile(set!.Shapes[i], i));
        string empty = set is null ? UiStrings.ShapeMaker_NoSet : count == 0 ? UiStrings.ShapeMaker_EmptySet : "";
        _empty.Text = empty;
        _empty.IsVisible = empty.Length > 0;
        _readOnly.IsVisible = set is not null && !mine;
        _add.IsEnabled = set is not null;
        bool hasMain = _main() is not null;
        _fromCanvas.IsEnabled = hasMain;
        _editOnCanvas.IsEnabled = hasMain && set is not null;
        _save.IsEnabled = _use.IsEnabled = _name.IsEnabled = set is not null;
        _publish.IsEnabled = mine && count > 0;
        if (!_nameDirty || _nameFor != set?.Id)
        {
            SetName(set?.DisplayName ?? "");
            _nameFor = set?.Id;
            _nameDirty = false;
        }
        _summary.Text = count == 0 ? "" : UiStrings.FormatShapeMaker_Summary(count: count, width: set!.Shapes.Max(s => s.Width), height: set.Shapes.Max(s => s.Height));
        ShowShapeSelection();
    }

    /// <summary>고른 모양 칸을 강조하고 지우기·앞으로·뒤로 단추와 미리보기를 맞춘다.</summary>
    private void ShowShapeSelection()
    {
        var set = Current;
        int count = set?.Shapes.Count ?? 0;
        for (int i = 0; i < _tiles.Children.Count; i++)
            ((Button)_tiles.Children[i]).Background = i == _shape ? AppTheme.AccentBrush : AppTheme.InputBrush;
        _delete.IsEnabled = count > 0;
        _earlier.IsEnabled = _shape > 0;
        _later.IsEnabled = _shape < count - 1;
        _stroke.Image = set is null ? null : StrokeSample(set, _shape);
        _stroke.InvalidateVisual();
    }

    /// <summary>모양 칸 하나(체커 바탕 위 불투명도 그대로): 누르면 그 모양을 고른다.</summary>
    private Button Tile(PixelImage shape, int index)
    {
        var b = Ui.Button("", (_, _) =>
        {
            _shape = index;
            ShowShapeSelection();
        });
        b.Content = new ToolOptionsPanel.StampView { Image = shape, Width = TileSide - 8, Height = TileSide - 8 };
        b.Width = b.Height = TileSide;
        b.MinWidth = b.MinHeight = 0;
        b.Padding = new Thickness(3);
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        b.VerticalContentAlignment = VerticalAlignment.Center;
        return b.Tip(UiStrings.FormatShapeMaker_ShapeTip(number: index + 1, width: shape.Width, height: shape.Height));
    }

    /// <summary>마지막으로 칸에 넣은 이름(<see cref="SetName"/>) — 이와 다를 때만 이름을 고친 것으로 본다.</summary>
    private string _loadedName = "";

    private void SetName(string name)
    {
        _loadedName = name;
        _updating = true;
        _name.Text = name;
        _updating = false;
    }

    /// <summary>상태 줄 글. 받은 세트를 방금 복사했으면 그 안내(<see cref="_copiedNote"/>)를 앞에 붙이고 비운다.</summary>
    private void ShowStatus(string text)
    {
        _status.Text = _copiedNote is { } note ? (note + " " + text).Trim() : text;
        _copiedNote = null;
    }

    /// <summary>내 세트를 저장했다: 모양이 있고 아직 올리지 않았으면 올리기 단추가 반짝여 올리기를 권한다(<see cref="PublishNudge"/>).</summary>
    private void Nudge(StampSet set)
    {
        if (set.Shapes.Count > 0) _nudge.Saved(set.Id, published: ShapeSetActions.Snapshot(set)?.Store is not null);
    }

    // ───────────── 세트 ─────────────

    private void NewSet()
    {
        if (ShapeSetActions.New(_owner(), _ctx) is not { } set) return;
        Select(set.Id);
        ShowStatus(UiStrings.ShapePen_NewSetHint);
    }

    /// <summary>캔버스에서 새 세트: 메인 창이 지금 문서의 프레임마다 모양 하나로 새 내 세트를 만든다(이름을 묻고 결과를 알림).</summary>
    private void NewSetFromCanvas()
    {
        if (_main() is not { } main) return;
        int before = _ctx.ShapeSets.Sets.Count;
        main.NewShapeSetFromCanvas(_owner());
        if (_ctx.ShapeSets.Sets.Count <= before) return;
        var set = _ctx.ShapeSets.Sets[^1];
        Select(set.Id);
        ShowStatus(UiStrings.FormatShapeMaker_Created(name: set.DisplayName, count: set.Shapes.Count));
        Nudge(set);
    }

    /// <summary>세트 파일(.chickxel-shapes)·PNG를 골라 파일마다 새 내 세트로 가져오고 마지막 세트를 고른다.</summary>
    private void ImportFiles()
    {
        var paths = Ui.OpenFiles(_owner(), UiStrings.ShapeMaker_ImportTitle, null,
            new FileFilter(UiStrings.ShapeMaker_ImportFileType, "*" + StampLibrary.SetFileExtension, "*.png"),
            ShapeSetActions.SetFileFilter);
        if (paths.Count == 0 || ShapeSetActions.Import(_owner(), _ctx, paths) is not { Count: > 0 } imported) return;
        Select(imported[^1].Id);
        ShowStatus(ShapeSetActions.ImportedText(imported));
    }

    /// <summary>
    /// 고칠 세트: 내 세트면 그대로, 받은 세트면 내 세트로 복사해 고르고 그 사본을 돌려준다(받은 원본은 그대로 — 모양 더하기·지우기·순서 바꾸기가 부름).
    /// 고른 모양 번호는 사본에서도 같다.
    /// </summary>
    private StampSet? Editable()
    {
        if (Current is not { } set) return null;
        if (IsMine(set)) return set;
        int shape = _shape;
        var copy = ShapeSetActions.CopyToMine(_ctx, set);
        copy.Name = _ctx.ShapeSets.UniqueName(UiStrings.FormatTipMaker_CopyName(name: set.DisplayName), except: copy);
        _ctx.NotifyShapeSetsEdited();
        Select(copy.Id);
        _shape = shape;
        _copiedNote = UiStrings.FormatShapeMaker_Copied(name: copy.DisplayName);
        _status.Text = _copiedNote;
        return copy;
    }

    // ───────────── 모양 ─────────────

    /// <summary>모양 더하기 메뉴: 선택 영역(있을 때)·지금 셀·PNG 파일(도구 설정의 모양 더하기와 같음).</summary>
    private IEnumerable<object> AddShapeMenu()
    {
        MenuItem Item(string text, Action action, bool enabled = true)
        {
            var item = new MenuItem { Header = text, IsEnabled = enabled };
            item.Click += (_, _) => Dispatcher.UIThread.Post(action);
            return item;
        }
        bool hasCel = _ctx.EditImage is not null && !_ctx.IsArrangeParentSelected;
        return
        [
            Item(UiStrings.ShapeMaker_AddFromSelection, () => AddShapes([_ctx.Selection.Copy(_ctx.EditImageOrEmpty)]), hasCel && _ctx.Selection.HasSelection),
            Item(UiStrings.ShapeMaker_AddFromCel, () => AddShapes([_ctx.EditImage]), hasCel),
            new Separator(),
            Item(UiStrings.ShapeMaker_AddFromPng, () =>
            {
                var images = ShapeSetActions.PickPngs(_owner(), ShowStatus);
                if (images.Count > 0) AddShapes(images);
            }),
        ];
    }

    /// <summary>그림들을 고른 내 세트 끝에 모양으로 더하고(투명한 둘레를 잘라 냄) 마지막 모양을 고른다. 투명뿐이거나 너무 크면 건너뛰고 알린다.</summary>
    private void AddShapes(IEnumerable<PixelImage?> images)
    {
        if (Editable() is not { } set) return;
        var shapes = ShapeSetActions.ToShapes(images, out var problem);
        if (shapes.Count > 0)
        {
            set.Shapes.AddRange(shapes);
            _shape = set.Shapes.Count - 1;
            _ctx.NotifyShapeSetsEdited();
            var last = shapes[^1];
            ShowStatus(UiStrings.FormatShapePen_Added(count: shapes.Count, width: last.Width, height: last.Height, set: set.DisplayName));
            Nudge(set);
        }
        if (problem is not null) ShowStatus(shapes.Count > 0 ? _status.Text + " · " + problem : problem);
    }

    /// <summary>고른 모양을 세트에서 지운다.</summary>
    private void DeleteShape()
    {
        if (Editable() is not { } set || (uint)_shape >= (uint)set.Shapes.Count) return;
        set.Shapes.RemoveAt(_shape);
        _shape = Math.Min(_shape, Math.Max(0, set.Shapes.Count - 1));
        _ctx.NotifyShapeSetsEdited();
        ShowStatus(UiStrings.FormatShapeMaker_ShapeDeleted(count: set.Shapes.Count));
    }

    /// <summary>고른 모양을 세트 차례에서 <paramref name="step"/>칸(−1 = 앞으로, 1 = 뒤로) 옮긴다.</summary>
    private void MoveShape(int step)
    {
        if (Editable() is not { } set) return;
        int to = _shape + step;
        if ((uint)_shape >= (uint)set.Shapes.Count || (uint)to >= (uint)set.Shapes.Count) return;
        (set.Shapes[_shape], set.Shapes[to]) = (set.Shapes[to], set.Shapes[_shape]);
        _shape = to;
        _ctx.NotifyShapeSetsEdited();
    }

    /// <summary>
    /// 캔버스에서 편집: 메인 창이 그리기 화면으로 가서 세트를 새 문서 탭으로 연다(모양마다 프레임 하나 — 탭 아래 막대의 "세트에 저장"으로 되돌려 씀,
    /// 받은 세트는 그때 내 세트로 복사됨). 왼쪽 칸에 세트 목록이 떠서 다른 세트도 거기서 고를 수 있다.
    /// </summary>
    private void EditOnCanvas()
    {
        if (_main() is not { } main || Current is not { } set) return;
        main.EditShapeSetOnCanvas(set.Id);
    }

    // ───────────── 저장 ─────────────

    /// <summary>
    /// 저장: 이름 칸을 세트 이름으로 적는다(겹치면 " (2)" … — 모양은 고칠 때마다 이미 저장됨). 받은 세트는 그 이름의 내 세트로 복사한다.
    /// </summary>
    private void Save()
    {
        if (Current is not { } set) return;
        string typed = _name.Text?.Trim() ?? "";
        if (!IsMine(set))
        {
            set = ShapeSetActions.CopyToMine(_ctx, set);
            if (typed.Length > 0 && typed != set.DisplayName) set.Name = _ctx.ShapeSets.UniqueName(typed, except: set);
            _ctx.NotifyShapeSetsEdited();
            Select(set.Id);
        }
        else
        {
            if (typed.Length > 0 && typed != set.DisplayName) set.Name = _ctx.ShapeSets.UniqueName(typed, except: set);
            _nameDirty = false;
            _ctx.NotifyShapeSetsEdited();
        }
        ShowStatus(UiStrings.FormatShapeMaker_Saved(name: set.DisplayName));
        Nudge(set);
    }

    /// <summary>도구 설정의 모양 펜에서 이 세트를 고른다(받은 세트도 그대로 쓸 수 있음).</summary>
    private void UseInTool()
    {
        if (Current is not { } set) return;
        _ctx.ShapePenSetId = set.Id;
        ShowStatus(UiStrings.FormatShapeMaker_Used(name: set.DisplayName));
    }

    /// <summary>올리기: 세트의 지금 모습을 내 에셋으로 떠 두고 게시 창을 연다(<see cref="ShapeSetActions.PublishAsync"/>).</summary>
    private async Task PublishAsync()
    {
        if (Current is not { } set || !IsMine(set)) return;
        await ShapeSetActions.PublishAsync(_owner(), _ctx, set);
    }

    // ───────────── 미리보기 ─────────────

    /// <summary>
    /// 획 미리보기: 세트의 모양을 물결 모양 획을 따라 모양 펜의 최적화 간격처럼(앞 도장과 겹치지 않는 첫 자리마다) 세트 순서대로 찍은 그림
    /// (가장 큰 모양 한 변의 7 × 3배 크기, 무작위는 늘 같은 차례, 선택된 것은 고른 모양). 모양이 없으면 null.
    /// </summary>
    private static PixelImage? StrokeSample(StampSet set, int selected)
    {
        var shapes = set.Shapes;
        if (shapes.Count == 0) return null;
        int cell = shapes.Max(s => Math.Max(s.Width, s.Height));
        int width = cell * 7, height = cell * 3;
        var image = new PixelImage(width, height);
        var picker = new StampPicker(seed: 1);
        int index = set.Order == StampOrder.Selected ? Math.Clamp(selected, 0, shapes.Count - 1) : picker.First(shapes.Count, set.Order);
        PixelImage? last = null;

        Point At(int step)
        {
            double t = step / (double)WaveSteps;
            return new Point((int)Math.Round(cell / 2.0 + t * (width - cell)), (int)Math.Round(height / 2.0 + Math.Sin(t * Math.PI * 3) * cell * 0.8));
        }
        void Stamp(Point p)
        {
            last = shapes[index];
            ShapeStamp.Stamp(image, last, p);
            index = picker.Next(index, shapes.Count, set.Order);
        }
        bool Due(Point from, Point p) => last is null || !ShapeStamp.Overlaps(last, from, shapes[index], p);

        var trail = new StampTrail(At(0));
        Stamp(At(0));
        for (int i = 1; i <= WaveSteps; i++)
            foreach (var p in trail.MoveTo(At(i), Due)) Stamp(p);
        return image;
    }

    /// <summary>닫을 때: 세트 모음·에셋 알림을 뗀다.</summary>
    internal void Shutdown()
    {
        _shutDown = true;
        _nudge.Stop();
        _ctx.ShapeSetsChanged -= OnSetsChanged;
        _ctx.InstalledShapeSetsChanged -= OnSetsChanged;
        AppAssets.Changed -= OnAssetsChanged;
    }
}
