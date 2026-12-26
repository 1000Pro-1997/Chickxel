using System.Runtime.CompilerServices;
using Avalonia.Controls.Templates;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 도구 설정 "모양 펜" 묶음: 세트 고르기(첫 모양 썸네일 + 이름 — 내 세트, 그다음 받은 세트)·새 세트·이름 바꾸기·지우기·기본 세트 되돌리기·세트 관리
/// (에셋 관리자 설치됨 › 모양 펜에서 고른 세트를 보임 — 상점에 올리기·내보내기·가져오기·내 세트로 복사·캔버스에서 편집), 세트의 모양 칸(누르면 다음에 찍을 모양,
/// 우클릭 = 지우기)·모양 더하기(선택 영역·지금 셀·PNG)·지우기(지우기 단추는 늘 빨강), 순서(무작위·차례로·선택된 것 — 세트마다), 끌기 간격(1 이상)·최적화 간격,
/// 지금 색으로 물들이기. 받은 세트(상점·패키지 파일)는 읽기 전용이라 고치는 단추가 꺼지고 에셋 관리자 안내가 보인다.
/// 세트를 고치면 <see cref="EditorContext.NotifyShapeSetsEdited"/>로 알리고 메인 창이 파일에 저장한다(세트 모음 동작은 <see cref="ShapeSetActions"/>).
/// </summary>
public sealed partial class ToolOptionsPanel
{
    /// <summary>모양 칸 한 변(px).</summary>
    private const int ShapeTile = 30;

    private readonly ComboBox _shapePenSets = new()
    {
        Width = 170,
        Margin = new Thickness(3),
        Focusable = false,
    };
    /// <summary>새 세트·이름 바꾸기·세트 지우기·기본 세트 되돌리기·세트 관리 단추 줄(좁으면 다음 줄로).</summary>
    private WrapPanel _shapePenSetButtons = null!;
    /// <summary>내 세트여야 쓰는 단추(이름 바꾸기·지우기 — 받은 세트는 읽기 전용).</summary>
    private Button[] _shapePenMineOnly = [];
    /// <summary>에셋 관리자(설치됨 › 모양 펜)를 여는 단추.</summary>
    private Button _shapePenManage = null!;
    private Button _shapePenAddShape = null!;
    /// <summary>받은 세트를 골랐을 때의 안내(고치려면 에셋 관리자에서 복사).</summary>
    private TextBlock _shapePenReadOnly = null!;
    /// <summary>세트의 모양 칸(<see cref="ShapeTile"/> 단추 — 고른 것 = 다음에 찍을 모양).</summary>
    private readonly WrapPanel _shapePenShapes = new() { Orientation = Orientation.Horizontal };
    /// <summary>모양 더하기·지우기 단추 줄.</summary>
    private StackPanel _shapePenShapeButtons = null!;
    /// <summary>무작위 / 차례로 / 선택된 것(<see cref="StampOrder"/> 순서). 클릭해도 캔버스 포커스를 빼앗지 않는다.</summary>
    private readonly TabStrip _shapePenOrder = new(TabStripKind.Segmented) { Focusable = false, IsTabStop = false, Margin = default };
    private NumericUpDown _shapePenSpacing = null!;
    /// <summary>간격 줄(최적화 간격을 켜면 흐려짐).</summary>
    private StackPanel _shapePenSpacingRow = null!;
    private CheckBox _shapePenOptimized = null!, _shapePenTint = null!;
    private Button _shapePenDeleteShape = null!;
    /// <summary>모양 칸을 만든 세트와 그때의 모양들(바뀌었을 때만 칸을 다시 만든다).</summary>
    private (StampSet? Set, PixelImage[] Shapes) _shapeTilesShown = (null, []);

    /// <summary>모양 펜 묶음을 만든다(생성자에서 한 번).</summary>
    private GroupBox BuildShapePen()
    {
        _shapePenSets.ItemTemplate = new FuncDataTemplate<StampSet>((set, _) => set is null ? null : SetItem(set));
        _shapePenSets.Tip(UiStrings.ShapePen_SetTip);
        _shapePenSets.SelectionChanged += (_, _) =>
        {
            if (!_updating && _shapePenSets.SelectedItem is StampSet set) _ctx.ShapePenSetId = set.Id;
        };
        var newSet = Ui.IconButton(VectorIcon.Plus, UiStrings.ShapePen_NewSetTip, (_, _) => NewShapeSet(), size: 13);
        var rename = Ui.IconButton(VectorIcon.Pencil, UiStrings.ShapePen_RenameSetTip, (_, _) => RenameShapeSet(), size: 13);
        var deleteSet = Danger(Ui.IconButton(VectorIcon.Trash, UiStrings.ShapePen_DeleteSetTip, (_, _) => DeleteShapeSet(), size: 13));
        var restore = Ui.IconButton(VectorIcon.Undo2, UiStrings.ShapePen_RestoreDefaultsTip, size: 13);
        restore.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window owner)
                await AppAssets.RestoreDefaultsAsync(owner, Chickxel.Core.Assets.AssetKinds.ShapeSet, UiStrings.ShapePen_RestoreDefaultsTip, restore);
        };
        _shapePenManage = Ui.Button(VectorIcon.Package, UiStrings.ShapePen_ManageSets, (_, _) => ManageShapeSets()).Tip(UiStrings.ShapePen_ManageSetsTip);
        foreach (var b in new[] { newSet, rename, deleteSet, restore, _shapePenManage }) b.Focusable = false;
        _shapePenMineOnly = [rename, deleteSet];
        _shapePenSetButtons = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 2, LineSpacing = 2 };
        _shapePenSetButtons.Children.AddRange([newSet, rename, deleteSet, restore, _shapePenManage]);
        _shapePenReadOnly = new TextBlock
        {
            Text = UiStrings.ShapePen_ReadOnlyNote, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(3, 0, 3, 2), MaxWidth = 300, HorizontalAlignment = HorizontalAlignment.Left,
        };

        var add = _shapePenAddShape = Ui.Button(VectorIcon.ChevronDown, UiStrings.ShapePen_AddShape, iconAfter: true).Tip(UiStrings.ShapePen_AddShapeTip);
        add.Focusable = false;
        add.Click += (_, _) => PopupMenus.Show(add, AddShapeMenu(), Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft);
        _shapePenDeleteShape = Danger(Ui.IconButton(VectorIcon.Trash, UiStrings.ShapePen_DeleteShapeTip, (_, _) => DeleteShape(_ctx.ShapePenIndex), size: 13));
        _shapePenDeleteShape.Focusable = false;
        _shapePenShapeButtons = Ui.Row(add, _shapePenDeleteShape);

        _shapePenOrder.Add(UiStrings.ShapePen_OrderRandom, tip: UiStrings.ShapePen_OrderRandomTip);
        _shapePenOrder.Add(UiStrings.ShapePen_OrderSequential, tip: UiStrings.ShapePen_OrderSequentialTip);
        _shapePenOrder.SelectionChanged += (_, _) =>
        {
            if (_updating || _shapePenOrder.SelectedIndex < 0) return;
            _ctx.ShapePenOrder = _shapePenOrder.SelectedIndex == 0 ? StampOrder.Random : StampOrder.Sequential;
        };
        _shapePenSpacing = NumBox(1, EditorContext.MaxShapePenSpacing, v => _ctx.ShapePenSpacing = v)
            .Presets(1, 2, 3, 4, 6, 8, 12, 16, 24, 32).Unit("px").RecentKey("shapepen.spacing");
        _shapePenSpacing.Tip(UiStrings.ShapePen_SpacingTip);
        _shapePenSpacingRow = Ui.Row(Ui.Label(UiStrings.ShapePen_Spacing), _shapePenSpacing, Ui.Label("px"));
        _shapePenOptimized = Check(UiStrings.ShapePen_OptimizedSpacing, UiStrings.ShapePen_OptimizedSpacingTip, v => _ctx.ShapePenOptimizedSpacing = v);
        _shapePenTint = Check(UiStrings.ShapePen_Tint, UiStrings.ShapePen_TintTip, v => _ctx.ShapePenTint = v);

        _ctx.ShapeSetsChanged += (_, _) => RefreshShapeSetList();
        _ctx.InstalledShapeSetsChanged += (_, _) => RefreshShapeSetList();
        _ctx.ShapePenChanged += (_, _) => RefreshShapePen();
        RefreshShapeSetList();
        return InfoGroup(UiStrings.ShapePen_Group, UiStrings.ShapePen_Info, Ui.Stack(
            Ui.Row(Ui.Label(UiStrings.ShapePen_Set), _shapePenSets),
            _shapePenSetButtons,
            _shapePenReadOnly,
            _shapePenShapes,
            _shapePenShapeButtons,
            Ui.Row(Ui.Label(UiStrings.ShapePen_Order), _shapePenOrder),
            _shapePenSpacingRow,
            _shapePenOptimized,
            _shapePenTint));
    }

    /// <summary>지우기 단추를 늘 빨간 바탕·흰 아이콘으로(마우스를 올려도 유지).</summary>
    private static Button Danger(Button button)
    {
        button.Background = AppTheme.UnsavedBrush;
        button.Foreground = Brushes.White;
        Ui.KeepFillOnHover(button);
        return button;
    }

    /// <summary>
    /// 세트 고르기 목록의 한 줄: 첫 모양 썸네일 + 이름. 받은 세트는 앞에 들어온 길 아이콘(상점에서 받았거나 앱이 기본으로 설치한 상점 에셋 = 지구, 패키지 파일 = 상자)과
    /// 그 길을 적은 풍선.
    /// </summary>
    private Control SetItem(StampSet set)
    {
        var row = Ui.Row(new StampView { Image = set.Shapes.FirstOrDefault(), Width = 18, Height = 18 }, Ui.Label(set.DisplayName));
        if (_ctx.IsInstalledShapeSet(set) && AppAssets.Catalog.Find(set.Id) is { } entry)
        {
            row.Children.Insert(1, Ui.Icon(entry.Source == Chickxel.Core.Assets.AssetSources.File ? VectorIcon.Package : VectorIcon.Globe, 12));
            ToolTip.SetTip(row, AppAssets.SourceText(entry.Source));
        }
        return row;
    }

    /// <summary>세트 목록을 다시 채운다(내 세트 모음·받은 세트가 바뀌었을 때 — 이름·첫 모양도 다시 그림).</summary>
    private void RefreshShapeSetList()
    {
        bool wasUpdating = _updating;
        _updating = true;
        try { _shapePenSets.ItemsSource = _ctx.AllShapeSets.ToList(); }
        finally { _updating = wasUpdating; }
        _shapeTilesShown = (null, []);
        RefreshShapePen();
    }

    /// <summary>고른 세트·모양 칸·순서·간격·물들이기를 보인다.</summary>
    private void RefreshShapePen()
    {
        var set = _ctx.ShapePenSet;
        bool wasUpdating = _updating;
        _updating = true;
        try
        {
            _shapePenSets.SelectedItem = set;
            _shapePenOrder.SelectedIndex = _ctx.ShapePenOrder == StampOrder.Random ? 0 : 1;
            _shapePenOrder.IsEnabled = _ctx.ShapePenPool.Count > 1;
            _shapePenSpacing.Value = _ctx.ShapePenSpacing;
            _shapePenOptimized.IsChecked = _ctx.ShapePenOptimizedSpacing;
            _shapePenSpacingRow.IsEnabled = !_ctx.ShapePenOptimizedSpacing;
            _shapePenTint.IsChecked = _ctx.ShapePenTint;
        }
        finally { _updating = wasUpdating; }
        bool installed = _ctx.IsInstalledShapeSet(set);
        foreach (var b in _shapePenMineOnly) b.IsEnabled = set is not null && !installed;
        _shapePenReadOnly.IsVisible = installed;
        _shapePenAddShape.IsEnabled = !installed;
        _shapePenDeleteShape.IsEnabled = set is { Shapes.Count: > 0 } && !installed;

        var shapes = set?.Shapes.ToArray() ?? [];
        if (!ReferenceEquals(_shapeTilesShown.Set, set) || !_shapeTilesShown.Shapes.SequenceEqual(shapes))
        {
            _shapeTilesShown = (set, shapes);
            _shapePenShapes.Children.Clear();
            _shapePenShapes.Children.Add(AllShapesTile());
            for (int i = 0; i < shapes.Length; i++) _shapePenShapes.Children.Add(ShapeTileButton(shapes[i], i));
            _shapePenShapes.IsVisible = shapes.Length > 0;
        }
        // 고른 칸 = 파란 바탕(무작위 칸이면 그 칸만), 다음에 찍을 모양 = 파란 테두리
        if (_shapePenShapes.Children.Count == 0) return;
        int next = _ctx.ShapePenIndex;
        bool all = _ctx.ShapePenAllShapes;
        ((Button)_shapePenShapes.Children[0]).Background = all ? AppTheme.AccentBrush : AppTheme.InputBrush;
        for (int i = 1; i < _shapePenShapes.Children.Count; i++)
        {
            var tile = (Button)_shapePenShapes.Children[i];
            tile.Background = !all && _ctx.IsShapePenSelected(i - 1) ? AppTheme.AccentBrush : AppTheme.InputBrush;
            tile.BorderBrush = i - 1 == next && shapes.Length > 1 ? AppTheme.AccentBrush : AppTheme.BorderBrush;
        }
    }

    /// <summary>모양 칸을 누를 때 Ctrl(⌘)을 누르고 있었는지(눌림이 단추 Click보다 먼저 지나가는 길에서 받아 둠).</summary>
    private bool _shapeTileToggle;

    /// <summary>모양 칸 공통 모양(정사각 단추, 포커스 안 뺏음).</summary>
    private static void ShapeTileLook(Button b)
    {
        b.Width = b.Height = ShapeTile;
        b.MinWidth = b.MinHeight = 0;
        b.Padding = new Thickness(2);
        b.Margin = new Thickness(1);
        b.Focusable = false;
        b.BorderThickness = new Thickness(1);
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        b.VerticalContentAlignment = VerticalAlignment.Center;
    }

    /// <summary>맨 앞 무작위 칸: 누르면 세트의 모든 모양을 후보로(기본).</summary>
    private Button AllShapesTile()
    {
        var b = Ui.Button("", (_, _) => _ctx.SelectAllShapePenShapes());
        b.Content = Ui.Icon(VectorIcon.Shuffle, 16);
        ShapeTileLook(b);
        b.Tip(UiStrings.ShapePen_AllShapes + "\n" + UiStrings.ShapePen_AllShapesTip);
        return b;
    }

    /// <summary>모양 칸 하나: 누르면 이 모양만, Ctrl(⌘)을 누르고 누르면 고른 것에 더하거나 뺀다. 우클릭하면 지우기 메뉴.</summary>
    private Button ShapeTileButton(PixelImage shape, int index)
    {
        var b = Ui.Button("", (_, _) => _ctx.SelectShapePenShape(index, _shapeTileToggle));
        b.AddHandler(PointerPressedEvent, (_, e) => _shapeTileToggle = Ui.HasCommand(e.KeyModifiers), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        b.Content = new StampView { Image = shape, Width = ShapeTile - 6, Height = ShapeTile - 6 };
        ShapeTileLook(b);
        b.Tip(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, "{0}×{1} · {2}", shape.Width, shape.Height, UiStrings.ShapePen_ShapeTip));
        PopupMenus.Attach(b, () => [MenuItemFor(UiStrings.ShapePen_DeleteShape, () => DeleteShape(index), enabled: !_ctx.IsInstalledShapeSet(_ctx.ShapePenSet))]);
        return b;
    }

    /// <summary>메뉴를 닫은 뒤 <paramref name="action"/>을 하는 메뉴 항목(대화상자는 메뉴가 닫힌 다음에 연다).</summary>
    private static MenuItem MenuItemFor(string text, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = text, IsEnabled = enabled };
        item.Click += (_, _) => Dispatcher.UIThread.Post(action);
        return item;
    }

    /// <summary>모양 더하기 메뉴: 선택 영역(있을 때)·지금 셀·PNG 파일.</summary>
    private IEnumerable<object> AddShapeMenu()
    {
        bool hasCel = _ctx.EditImage is not null && !_ctx.IsArrangeParentSelected;
        return
        [
            MenuItemFor(UiStrings.ShapePen_AddFromSelection, () => AddShapes([_ctx.Selection.Copy(_ctx.EditImageOrEmpty)]), hasCel && _ctx.Selection.HasSelection),
            MenuItemFor(UiStrings.ShapePen_AddFromCel, () => AddShapes([_ctx.EditImage]), hasCel),
            new Separator(),
            MenuItemFor(UiStrings.ShapePen_AddFromPng, AddShapesFromPng),
        ];
    }

    /// <summary>PNG 파일(여러 개)을 모양으로 더한다(알파 포함, 투명한 둘레는 잘라 냄).</summary>
    private void AddShapesFromPng()
    {
        var images = ShapeSetActions.PickPngs(this, text => StatusMessage?.Invoke(this, text));
        if (images.Count > 0) AddShapes(images);
    }

    /// <summary>
    /// 그림들을 고른 세트에 모양으로 더한다(투명한 둘레를 잘라 냄 — 세트가 없으면 새 세트). 투명뿐이거나 너무 크면 건너뛰고 알린다.
    /// 마지막으로 더한 모양을 다음 모양으로 고른다.
    /// </summary>
    private void AddShapes(IEnumerable<PixelImage?> images)
    {
        var shapes = ShapeSetActions.ToShapes(images, out var problem);
        if (shapes.Count > 0)
        {
            if (_ctx.ShapePenSet is not { } set || _ctx.IsInstalledShapeSet(set))
            {
                set = new StampSet { Name = UiStrings.FormatShapePen_NewSetName(number: 1) };
                _ctx.ShapeSets.Sets.Add(set);
                _ctx.ShapePenSetId = set.Id;
            }
            set.Shapes.AddRange(shapes);
            _ctx.NotifyShapeSetsEdited();
            _ctx.SelectAllShapePenShapes();
            _ctx.ShapePenIndex = set.Shapes.Count - 1;
            var last = shapes[^1];
            StatusMessage?.Invoke(this, UiStrings.FormatShapePen_Added(count: shapes.Count, width: last.Width, height: last.Height, set: set.DisplayName));
        }
        if (problem is not null) StatusMessage?.Invoke(this, problem);
    }

    /// <summary>고른 세트의 <paramref name="index"/>번 모양을 지운다(기본 세트 모양은 '기본 세트 되돌리기'로 다시 넣을 수 있음).</summary>
    private void DeleteShape(int index)
    {
        if (_ctx.ShapePenSet is not { } set || _ctx.IsInstalledShapeSet(set) || (uint)index >= (uint)set.Shapes.Count) return;
        set.Shapes.RemoveAt(index);
        _ctx.NotifyShapeSetsEdited();
        // 번호가 당겨지므로 고른 모양은 풀고 무작위 칸으로
        _ctx.SelectAllShapePenShapes();
    }

    private void NewShapeSet()
    {
        if (ShapeSetActions.New(this, _ctx) is not null) StatusMessage?.Invoke(this, UiStrings.ShapePen_NewSetHint);
    }

    private void RenameShapeSet()
    {
        if (_ctx.ShapePenSet is { } set) ShapeSetActions.Rename(this, _ctx, set);
    }

    private void DeleteShapeSet()
    {
        if (_ctx.ShapePenSet is { } set && !_ctx.IsInstalledShapeSet(set)) ShapeSetActions.Delete(this, _ctx, set);
    }

    /// <summary>세트 관리: 에셋 관리자를 모양 펜 거르기로 열고 고른 세트(내 세트·받은 세트)를 고른다.</summary>
    private void ManageShapeSets()
    {
        if (TopLevel.GetTopLevel(this) is Window owner) AssetManagerWindow.OpenShapeSets(owner, _ctx.ShapePenSet?.Id);
    }

    /// <summary>대상 도움말(F1): 모양 펜 묶음 안의 컨트롤이면 가이드 자리, 아니면 null.</summary>
    private HelpTarget? ShapePenHelpTarget(Control c)
    {
        const string page = "tools-shape-pen";
        bool Is(Control control) => ReferenceEquals(c, control);
        bool InRow(Control control) => Is(control) || ReferenceEquals(c, control.Parent);
        static HelpTarget At(string anchor) => new(page, Anchor: anchor);
        if (Is(_shapePenManage)) return At("Set buttons");
        if (InRow(_shapePenSets) || Is(_shapePenSetButtons) || Is(_shapePenReadOnly)) return At(UiStrings.ShapePen_Set);
        if (Is(_shapePenShapes) || c.Parent == _shapePenShapes || Is(_shapePenShapeButtons)) return At(UiStrings.ShapePen_AddShape);
        if (InRow(_shapePenOrder)) return At(UiStrings.ShapePen_Order);
        if (InRow(_shapePenSpacing)) return At(UiStrings.ShapePen_Spacing);
        if (Is(_shapePenOptimized)) return At(UiStrings.ShapePen_OptimizedSpacing);
        if (Is(_shapePenTint)) return At(UiStrings.ShapePen_Tint);
        if (Is(_shapePenBox)) return new(page);
        return null;
    }

    /// <summary>모양 하나를 칸에 맞춰(정수 배율, 체커 바탕) 그린다.</summary>
    internal sealed class StampView : Control
    {
        /// <summary>모양마다 한 번 만든 비트맵(모양 그림은 더한 뒤 바뀌지 않는다).</summary>
        private static readonly ConditionalWeakTable<PixelImage, WriteableBitmap> Bitmaps = new();

        public PixelImage? Image { get; set; }

        public override void Render(DrawingContext g)
        {
            if (Image is not { } image) return;
            var bmp = Bitmaps.GetValue(image, ImageUtil.ToBitmap);
            ImageUtil.DrawFitted(g, bmp, new Rectangle(0, 0, image.Width, image.Height), new Rect(Bounds.Size), checker: true);
        }
    }
}
