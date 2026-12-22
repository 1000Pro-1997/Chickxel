using Avalonia.Controls.Templates;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 브러시 도구 도장 묶음의 커스텀 모양 줄: 모양 고르기(받은 모양·내가 만든 모양 — 브러시 모양 에셋), 투명도 쓰기, 모양 만들기(선택 영역·지금 셀·PNG),
/// 모양 관리(에셋 관리자의 브러시 칸 — 홈페이지에서 더 받고 내 모양을 올림). 고른 모양은 브러시에 그림째 들어간다(브러시만 나눠도 모양이 따라감).
/// </summary>
public sealed partial class ToolOptionsPanel
{
    private Control _brushTipRow = null!;
    private readonly ComboBox _brushTipList = new() { Width = 140, Margin = new Thickness(3), Focusable = false };
    private CheckBox _brushTipAlpha = null!;
    private TextBlock _brushTipEmpty = null!;
    /// <summary>커스텀 칸을 눌렀지만 고를 모양이 없어 아직 브러시에 모양이 없는 동안(줄을 보이고 만들기를 권함).</summary>
    private bool _customTipPending;

    private void BuildBrushTipRow()
    {
        _brushTipList.ItemTemplate = new FuncDataTemplate<AssetEntry>((e, _) => e is null ? null : TipItem(e));
        _brushTipList.Tip(UiStrings.BrushTip_ListTip);
        _brushTipList.SelectionChanged += (_, _) =>
        {
            if (!_updating && _brushTipList.SelectedItem is AssetEntry { BrushTip: { } tip }) UseTip(tip);
        };
        _brushTipAlpha = Check(UiStrings.BrushTip_Alpha, UiStrings.BrushTip_AlphaTip, v => EditBrush(p => p with { TipAlpha = v }));
        var make = Ui.Button(VectorIcon.ChevronDown, UiStrings.BrushTip_Make, iconAfter: true).Tip(UiStrings.BrushTip_MakeTip);
        make.Focusable = false;
        make.Click += (_, _) => PopupMenus.Show(make, MakeTipMenu(), Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft);
        var manage = Ui.Button(VectorIcon.Package, UiStrings.BrushTip_Manage, (_, _) =>
        {
            if (Owner is { } o) AssetManagerWindow.OpenBrushes(o, null);
        }).Tip(UiStrings.BrushTip_ManageTip);
        manage.Focusable = false;
        _brushTipEmpty = new TextBlock
        {
            Text = UiStrings.BrushTip_Empty, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(3, 0, 3, 2), MaxWidth = 300, HorizontalAlignment = HorizontalAlignment.Left,
        };
        _brushTipRow = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                FormRow(UiStrings.BrushTip_List, _brushTipList),
                _brushTipEmpty,
                _brushTipAlpha,
                new WrapPanel { Orientation = Orientation.Horizontal, Children = { make, manage } },
            },
        };
        AppAssets.Changed += () => Dispatcher.UIThread.Post(() => { if (_brushTipRow.IsVisible) RefreshBrush(); });
    }

    /// <summary>목록 한 줄: 작은 모양 그림과 이름.</summary>
    private static Control TipItem(AssetEntry entry)
        => Ui.Row(new StampView { Image = entry.BrushTip!.Image, Width = 16, Height = 16 }, new TextBlock { Text = entry.DisplayName, VerticalAlignment = VerticalAlignment.Center });

    /// <summary>커스텀 칸을 눌렀을 때: 브러시에 모양이 없으면 첫 모양을 쓰고, 고를 모양이 없으면 줄만 보이고 만들기를 권한다.</summary>
    private void ChooseCustomTip()
    {
        if (_ctx.BrushPreset.Tip is not null) return;
        if (AppAssets.Catalog.BrushTips.FirstOrDefault()?.BrushTip is { } first) UseTip(first);
        else
        {
            _customTipPending = true;
            RefreshBrush();
        }
    }

    private void UseTip(BrushTip tip)
    {
        _customTipPending = false;
        EditBrush(p => p with { Tip = tip });
    }

    /// <summary>모양 줄을 지금 브러시에 맞춘다(<see cref="RefreshBrush"/>의 갱신 중에 부름).</summary>
    private void RefreshBrushTipRow(BrushPreset p)
    {
        if (p.Tip is not null) _customTipPending = false;
        bool custom = p.Tip is not null || _customTipPending;
        _brushTipRow.IsVisible = custom;
        if (!custom) return;
        var tips = AppAssets.Catalog.BrushTips.Where(e => e.BrushTip is not null).ToList();
        // 브러시에 든 모양이 목록에 없으면(받은 브러시에 든 모양 등) 그 모양을 맨 앞에 보인다.
        if (p.Tip is { } tip && !tips.Any(e => e.BrushTip!.Equals(tip)))
            tips.Insert(0, new AssetEntry("", AssetKinds.BrushTip, new BrushTipAsset("", UiStrings.BrushTip_InBrush, tip)));
        _brushTipList.ItemsSource = tips;
        _brushTipList.SelectedItem = p.Tip is { } t ? tips.FirstOrDefault(e => e.BrushTip!.Equals(t)) : null;
        _brushTipEmpty.IsVisible = tips.Count == 0;
        _brushTipAlpha.IsChecked = p.TipAlpha;
    }

    /// <summary>모양 만들기 메뉴: 선택 영역(있을 때)·지금 셀·PNG 파일.</summary>
    private IEnumerable<object> MakeTipMenu()
    {
        bool hasCel = _ctx.EditImage is not null && !_ctx.IsArrangeParentSelected;
        return
        [
            MenuItemFor(UiStrings.ShapePen_AddFromSelection, () => MakeTip(_ctx.Selection.Copy(_ctx.EditImageOrEmpty)), hasCel && _ctx.Selection.HasSelection),
            MenuItemFor(UiStrings.ShapePen_AddFromCel, () => MakeTip(_ctx.EditImage), hasCel),
            new Separator(),
            MenuItemFor(UiStrings.ShapePen_AddFromPng, MakeTipFromPng),
        ];
    }

    private void MakeTipFromPng()
    {
        if (Owner is not { } owner || Ui.OpenFile(owner, UiStrings.ShapePen_PngTitle, null, new FileFilter(UiStrings.ShapePen_PngFilter, "*.png")) is not { } path) return;
        try { MakeTip(PngIO.Load(path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            StatusMessage?.Invoke(this, UiStrings.FormatShapePen_PngFailed(name: Path.GetFileName(path), error: ex.Message));
        }
    }

    /// <summary>
    /// 그림으로 내 브러시 모양을 만든다: 투명한 둘레를 잘라 내고(한 변 64px 넘으면 줄임) 이름을 물어 내 에셋으로 저장한 뒤 지금 브러시에 쓴다.
    /// 다 투명하면 알리고 멈춘다. 만든 모양은 에셋 관리자의 브러시 칸에서 홈페이지에 올린다.
    /// </summary>
    private void MakeTip(PixelImage? image)
    {
        if (Owner is not { } owner) return;
        if (image is null || BrushTip.FromImage(image) is not { } tip)
        {
            StatusMessage?.Invoke(this, UiStrings.ShapePen_EmptyContent);
            return;
        }
        int n = AppAssets.Catalog.BrushTips.Count + 1;
        if (InputDialog.Ask(owner, UiStrings.BrushTip_MakeTitle, UiStrings.BrushTip_NamePrompt, UiStrings.FormatBrushTip_NewName(number: n)) is not { } name) return;
        if (!AppAssets.Try(owner, () => AppAssets.Store.SaveBrushTip(null, name, tip), UiStrings.Assets_ActionError)) return;
        UseTip(tip);
        StatusMessage?.Invoke(this, UiStrings.FormatBrushTip_Made(name: name.Trim(), width: tip.Image.Width, height: tip.Image.Height));
    }
}
