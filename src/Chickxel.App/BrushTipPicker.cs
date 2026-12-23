using Avalonia.Controls.Templates;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 커스텀 브러시 모양 줄(연필 쪽 브러시 묶음과 브러시 도구 도장 묶음이 같이 씀): 모양 고르기(받은 모양·내가 만든 모양 — 브러시 모양 에셋),
/// 투명도 쓰기, 모양 만들기(선택 영역·지금 셀·PNG), 모양 관리(에셋 관리자의 브러시 칸 — 홈페이지에서 더 받고 내 모양을 올림).
/// 값은 부른 쪽이 정한 동작(<c>use</c>·<c>setAlpha</c>)으로 넣고, 지금 값은 <see cref="Show"/>로 받는다.
/// </summary>
internal sealed class BrushTipPicker : StackPanel
{
    private readonly EditorContext _ctx;
    private readonly Func<Window?> _owner;
    private readonly Action<BrushTip> _use;
    private readonly Action<string> _status;
    private readonly ComboBox _list = new() { Width = 140, Margin = new Thickness(3), Focusable = false };
    private readonly CheckBox _alpha;
    private readonly TextBlock _empty;
    private bool _updating;

    /// <param name="setAlpha">투명도 쓰기를 넣는 동작. null이면 투명도 쓰기 칸을 두지 않는다(그림 무늬처럼 투명도가 뜻 없는 곳).</param>
    /// <param name="label">고르기 줄 이름(null = "모양").</param>
    public BrushTipPicker(EditorContext ctx, Func<Window?> owner, Func<string, Control, Control> row, Action<BrushTip> use, Action<bool>? setAlpha, Action<string> status,
        string? label = null)
    {
        _ctx = ctx;
        _owner = owner;
        _use = use;
        _status = status;
        Spacing = 2;
        _list.ItemTemplate = new FuncDataTemplate<AssetEntry>((e, _) => e is null ? null : Item(e));
        _list.Tip(UiStrings.BrushTip_ListTip);
        _list.SelectionChanged += (_, _) =>
        {
            if (!_updating && _list.SelectedItem is AssetEntry { BrushTip: { } tip }) _use(tip);
        };
        _alpha = Ui.Check(UiStrings.BrushTip_Alpha).Tip(UiStrings.BrushTip_AlphaTip);
        _alpha.Focusable = false;
        _alpha.IsCheckedChanged += (_, _) => { if (!_updating) setAlpha?.Invoke(_alpha.On()); };
        var make = Ui.Button(VectorIcon.ChevronDown, UiStrings.BrushTip_Make, iconAfter: true).Tip(UiStrings.BrushTip_MakeTip);
        make.Focusable = false;
        make.Click += (_, _) => PopupMenus.Show(make, MakeMenu(), Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft);
        var manage = Ui.Button(VectorIcon.Package, UiStrings.BrushTip_Manage, (_, _) =>
        {
            if (_owner() is { } o) AssetManagerWindow.OpenBrushes(o, null);
        }).Tip(UiStrings.BrushTip_ManageTip);
        manage.Focusable = false;
        var maker = Ui.Button(VectorIcon.Sparkles, UiStrings.BrushTip_OpenMaker, (_, _) => EffectMakerWindow.OpenPage(MakerPage.BrushTips)).Tip(UiStrings.BrushTip_OpenMakerTip);
        maker.Focusable = false;
        _empty = new TextBlock
        {
            Text = UiStrings.BrushTip_Empty, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(3, 0, 3, 2), MaxWidth = 300, HorizontalAlignment = HorizontalAlignment.Left,
        };
        Children.Add(row(label ?? UiStrings.BrushTip_List, _list));
        Children.Add(_empty);
        if (setAlpha is not null) Children.Add(_alpha);
        Children.Add(new WrapPanel { Orientation = Orientation.Horizontal, Children = { make, maker, manage } });
    }

    /// <summary>받은·만든 모양 중 첫 것(커스텀 칸을 처음 누를 때 쓸 모양). 없으면 null.</summary>
    public static BrushTip? First => AppAssets.Catalog.BrushTips.FirstOrDefault(e => e.BrushTip is not null)?.BrushTip;

    /// <summary>목록 한 줄: 작은 모양 그림과 이름.</summary>
    private static Control Item(AssetEntry entry)
        => Ui.Row(new ToolOptionsPanel.StampView { Image = entry.BrushTip!.Image, Width = 16, Height = 16 },
            new TextBlock { Text = entry.DisplayName, VerticalAlignment = VerticalAlignment.Center });

    /// <summary>지금 모양(없으면 고른 것 없음)과 투명도 쓰기를 보인다. 모양이 목록에 없으면(받은 브러시에 든 모양 등) 맨 앞에 "이 브러시의 모양"으로.</summary>
    public void Show(BrushTip? tip, bool alpha)
    {
        _updating = true;
        try
        {
            var tips = AppAssets.Catalog.BrushTips.Where(e => e.BrushTip is not null).ToList();
            if (tip is not null && !tips.Any(e => e.BrushTip!.Equals(tip)))
                tips.Insert(0, new AssetEntry("", AssetKinds.BrushTip, new BrushTipAsset("", UiStrings.BrushTip_InBrush, tip)));
            _list.ItemsSource = tips;
            _list.SelectedItem = tip is not null ? tips.FirstOrDefault(e => e.BrushTip!.Equals(tip)) : null;
            _empty.IsVisible = tips.Count == 0;
            _alpha.IsChecked = alpha;
        }
        finally { _updating = false; }
    }

    /// <summary>모양 만들기 메뉴: 선택 영역(있을 때)·지금 셀·PNG 파일.</summary>
    private IEnumerable<object> MakeMenu()
    {
        bool hasCel = _ctx.EditImage is not null && !_ctx.IsArrangeParentSelected;
        return
        [
            Item(UiStrings.ShapePen_AddFromSelection, () => Make(_ctx.Selection.Copy(_ctx.EditImageOrEmpty)), hasCel && _ctx.Selection.HasSelection),
            Item(UiStrings.ShapePen_AddFromCel, () => Make(_ctx.EditImage), hasCel),
            new Separator(),
            Item(UiStrings.ShapePen_AddFromPng, MakeFromPng, true),
        ];

        static MenuItem Item(string text, Action action, bool enabled)
        {
            var item = new MenuItem { Header = text, IsEnabled = enabled };
            item.Click += (_, _) => Dispatcher.UIThread.Post(action);
            return item;
        }
    }

    private void MakeFromPng()
    {
        if (_owner() is not { } owner || Ui.OpenFile(owner, UiStrings.ShapePen_PngTitle, null, new FileFilter(UiStrings.ShapePen_PngFilter, "*.png")) is not { } path) return;
        try { Make(PngIO.Load(path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            _status(UiStrings.FormatShapePen_PngFailed(name: Path.GetFileName(path), error: ex.Message));
        }
    }

    /// <summary>
    /// 그림으로 내 브러시 모양을 만든다: 투명한 둘레를 잘라 내고(한 변 64px 넘으면 줄임) 이름을 물어 내 에셋으로 저장한 뒤 바로 쓴다.
    /// 다 투명하면 알리고 멈춘다. 만든 모양은 에셋 관리자의 브러시 칸에서 홈페이지에 올린다.
    /// </summary>
    private void Make(PixelImage? image)
    {
        if (_owner() is not { } owner) return;
        if (image is null || BrushTip.FromImage(image) is not { } tip)
        {
            _status(UiStrings.ShapePen_EmptyContent);
            return;
        }
        int n = AppAssets.Catalog.BrushTips.Count + 1;
        if (InputDialog.Ask(owner, UiStrings.BrushTip_MakeTitle, UiStrings.BrushTip_NamePrompt, UiStrings.FormatBrushTip_NewName(number: n)) is not { } name) return;
        if (!AppAssets.Try(owner, () => AppAssets.Store.SaveBrushTip(null, name, tip), UiStrings.Assets_ActionError)) return;
        _use(tip);
        _status(UiStrings.FormatBrushTip_Made(name: name.Trim(), width: tip.Image.Width, height: tip.Image.Height));
    }
}
