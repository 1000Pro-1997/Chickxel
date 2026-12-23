using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;

namespace Chickxel.App;

/// <summary>
/// 에셋 관리자의 브러시 거르기: 내 에셋 = 브러시 도구의 내 브러시 모음(<see cref="EditorContext.Brushes"/>)과 이름이 맞는 내 브러시가 없는 떠 둔 사본,
/// 받은 에셋 = 홈페이지(상점)·패키지 파일에서 온 브러시(도구 설정의 받은 브러시와 같음). 내 브러시 상세는 획 미리보기·설정 요약과 동작
/// (브러시 도구로 쓰기·이름 바꾸기·복제·파일로 내보내기·홈페이지에 올리기·지우기), 받은 브러시는 쓰기·내 브러시로 복사. 도구 막대는 기본 브러시 되돌리기.
/// 모음을 고치면 <see cref="EditorContext.BrushesChanged"/>로 목록과 도구 설정이 같이 바뀐다.
/// </summary>
public sealed partial class AssetManagerWindow
{
    private readonly Button _newBrush, _restoreBrushes;

    /// <summary>목록 한 줄의 고를 키(내 브러시).</summary>
    private static string BrushKey(string id) => "brush:" + id;

    /// <summary>도구 설정의 "브러시 관리": 설치됨 탭의 브러시 거르기로 열고 <paramref name="brushId"/>(내 브러시 또는 받은 브러시 — 받은 브러시의 이름표 = 에셋 ID)를 고른다.</summary>
    public static void OpenBrushes(Window owner, string? brushId)
    {
        AppAssets.ShowProblems(owner);
        var main = MainOf(owner);
        var window = new AssetManagerWindow(AssetKinds.Brush, null, AssetManagerTab.Installed, main);
        if (brushId is not null)
        {
            window._selectKey = main?.ShapeSetContext.Brushes.Find(brushId) is not null ? BrushKey(brushId) : AssetKey(brushId);
            window.Refresh();
        }
        window.ShowDialog(owner);
    }

    private bool IsBrushFilter => _filter.SelectedIndex == FilterIndex(AssetKinds.Brush);

    private BrushPreset? SelectedBrush => (_list.SelectedItem as ListBoxItem)?.Tag as BrushPreset;

    /// <summary>브러시 목록: 내 브러시(모음 차례), 이름이 맞는 내 브러시가 없는 떠 둔 사본, 받은 브러시. 줄마다 작은 획 미리보기.</summary>
    private void AddBrushRows(List<AssetEntry> shown)
    {
        string query = _search.Text?.Trim() ?? "";
        var own = _shapeCtx?.Brushes.Presets ?? [];
        var ownNames = own.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in own.Where(p => query.Length == 0 || p.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
            _list.Items.Add(new ListBoxItem { Content = BrushRow(preset), Tag = preset, HorizontalContentAlignment = HorizontalAlignment.Stretch });
        foreach (var entry in shown.Where(entry => entry.Source == AssetSources.Local && (entry.Kind == AssetKinds.BrushTip || !ownNames.Contains(entry.Name))))
            AddRow(entry, AssetRow(entry, mine: true));
        string? handle = AppAssets.MyHandle;
        foreach (var entry in shown.Where(entry => entry.Source != AssetSources.Local))
            AddRow(entry, AssetRow(entry, mine: entry.IsOwnedBy(handle)));
    }

    /// <summary>획 미리보기 그림(밝은 바탕·어두운 바탕 모두 보이는 미리보기 색).</summary>
    private static ToolOptionsPanel.StampView BrushStroke(BrushPreset preset, double width, double height, int pixelWidth, int pixelHeight)
        => new() { Image = BrushPreview.Render(preset, pixelWidth, pixelHeight), Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Left };

    /// <summary>내 브러시 줄: 이름, 아래에 작은 획 미리보기와 올린 버전·고침 상태.</summary>
    private static Control BrushRow(BrushPreset preset)
    {
        var name = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,6,*") };
        name.Children.Add(Ui.Icon(VectorIcon.Brush, 13));
        var title = new TextBlock { Text = preset.Name, Foreground = AppTheme.TextBrush, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(title, 2);
        name.Children.Add(title);
        var snapshot = BrushActions.Snapshot(preset);
        string?[] parts =
        [
            snapshot?.Store is { } store ? F(UiStrings.Assets_PublishedVersion, store.Version) : null,
            snapshot?.Store is not null && BrushActions.ChangedSince(preset, snapshot) ? UiStrings.Assets_ModifiedNote : null,
        ];
        var panel = new StackPanel { Children = { name, BrushStroke(preset, 128, 24, 96, 18) } };
        var caption = string.Join(" · ", parts.Where(s => !string.IsNullOrEmpty(s)));
        if (caption.Length > 0) panel.Children.Add(Dim(caption));
        return panel;
    }

    /// <summary>브러시 설정 요약 한 줄(크기·간격·가늘게·필압·흔들림 중 쓰는 것).</summary>
    private static string BrushSummary(BrushPreset p)
    {
        var parts = new List<string> { $"{UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_CAF69A1BB7} {p.Size}px", $"{UiStrings.Brush_Spacing} {p.Spacing}px" };
        if (p.StartTaper > 0 || p.EndTaper > 0) parts.Add($"{UiStrings.Brush_StartTaper} {p.StartTaper} · {UiStrings.Brush_EndTaper} {p.EndTaper}");
        if (p.PressureSize > 0) parts.Add($"{UiStrings.Brush_PressureSize} {p.PressureSize}%");
        if (p.PressureOpacity > 0) parts.Add($"{UiStrings.Brush_PressureOpacity} {p.PressureOpacity}%");
        if (p.Opacity < 100) parts.Add($"{UiStrings.Brush_Opacity} {p.Opacity}%");
        if (p.PositionJitter > 0 || p.SizeJitter > 0 || p.HueJitter > 0 || p.SaturationJitter > 0 || p.BrightnessJitter > 0) parts.Add(UiStrings.Brush_JitterGroup);
        return string.Join(" · ", parts);
    }

    /// <summary>브러시 도구로 바꾸고 이 브러시를 고른 뒤 창을 닫는다(받은 브러시는 이름표 = 에셋 ID).</summary>
    private void UseBrush(string id)
    {
        if (_shapeCtx is not { } ctx) return;
        ctx.BrushPresetId = id;
        ctx.Tool = ToolKind.Brush;
        Close();
    }

    /// <summary>내 브러시 상세: 획 미리보기, 정보 표(종류·작성자·상점 ID·올린 버전·고침), 설정 요약, 동작.</summary>
    private void BrushDetail(BrushPreset preset)
    {
        var ctx = _shapeCtx!;
        AddTitle(preset.Name);
        _detail.Children.Add(BrushStroke(preset, 384, 144, 128, 48));
        var snapshot = BrushActions.Snapshot(preset);
        var store = snapshot?.Store;
        Facts(
            (UiStrings.Assets_Kind, KindText(AssetKinds.Brush)),
            (UiStrings.Assets_Author, IdentityBadge.Author(null, 16, fallback: snapshot?.Author?.Name ?? UiStrings.Assets_SourceLocal)),
            (UiStrings.Assets_StoreId, store?.PackageId),
            (UiStrings.Assets_Version, store?.Version),
            (UiStrings.Assets_Status, store is not null && BrushActions.ChangedSince(preset, snapshot!) ? UiStrings.Assets_ModifiedFact : null),
            (UiStrings.Assets_Source, UiStrings.Assets_SourceMyBrushes));
        _detail.Children.Add(Dim(BrushSummary(preset)));
        bool listed = store is not null;
        Actions(
            Ui.Button(VectorIcon.Brush, UiStrings.Assets_UseBrush, (_, _) => UseBrush(preset.Id)).Tip(UiStrings.Assets_UseBrushTip),
            Ui.ActionButton(VectorIcon.Pencil, UiStrings.Assets_Rename, (_, _) => BrushActions.Rename(this, ctx, preset)),
            Ui.ActionButton(VectorIcon.Copy, UiStrings.Brush_Duplicate, (_, _) => SelectBrush(BrushActions.Add(ctx, preset))),
            Ui.ActionButton(VectorIcon.Upload, UiStrings.Brush_Export, (_, _) => BrushActions.Export(this, preset)),
            Ui.ActionButton(VectorIcon.Globe, listed ? UiStrings.Assets_PublishNewVersion : UiStrings.Brush_Publish, async (_, _) => await BrushActions.PublishAsync(this, ctx, preset))
                .Tip(listed ? UiStrings.Assets_PublishNewVersionTip : UiStrings.Brush_PublishTip),
            Ui.ActionButton(VectorIcon.Trash, UiStrings.Assets_Delete, (_, _) => BrushActions.Delete(this, ctx, preset)));
    }

    /// <summary>받은·떠 둔 브러시 에셋 상세에 넣는 것: 획 미리보기(패키지 미리보기가 없을 때만)와 설정 요약.</summary>
    private void BrushEntryPreview(BrushPreset preset, bool stroke)
    {
        if (stroke) _detail.Children.Add(BrushStroke(preset, 384, 144, 128, 48));
        _detail.Children.Add(Dim(BrushSummary(preset)));
    }

    /// <summary>
    /// 브러시 도구로 바꾸고 지금 브러시를 이 모양으로 그리게 한 뒤 창을 닫는다. 지금 브러시가 받은 브러시(고칠 수 없음)면 이 모양을 쓴 내 브러시 사본을 만들어 고른다.
    /// </summary>
    private void UseBrushTip(BrushTip tip)
    {
        if (_shapeCtx is not { } ctx) return;
        var current = ctx.BrushPreset;
        if (ctx.IsInstalledBrush(current)) ctx.BrushPresetId = BrushActions.Add(ctx, current with { Tip = tip }).Id;
        else ctx.EditBrushPreset(p => p with { Tip = tip });
        ctx.Tool = ToolKind.Brush;
        Close();
    }

    /// <summary>목록에서 내 브러시 <paramref name="preset"/>을 고른다(검색어를 비움).</summary>
    private void SelectBrush(BrushPreset preset)
    {
        _selectKey = BrushKey(preset.Id);
        _search.Text = "";
        Refresh();
    }

    /// <summary>브러시 파일을 새 내 브러시로 가져오고 마지막 것을 고른다.</summary>
    private void ImportBrushFiles(IReadOnlyList<string> paths)
    {
        if (_shapeCtx is null || BrushActions.Import(this, _shapeCtx, paths) is not { Count: > 0 } imported) return;
        SelectBrush(imported[^1]);
    }

    /// <summary>보이는 것 내보내기(브러시 거르기): 보이는 내 브러시를 내 에셋으로 떠 두고 보이는 받은 브러시·떠 둔 사본과 함께 묶는다.</summary>
    private void ExportShownBrushes()
    {
        var entries = new List<AssetEntry>();
        foreach (var preset in _list.Items.OfType<ListBoxItem>().Select(item => item.Tag).OfType<BrushPreset>())
        {
            if (BrushActions.SaveSnapshot(this, preset) is not { } saved) return;
            entries.Add(saved);
        }
        var ids = entries.Select(e => e.Id).ToHashSet();
        entries.AddRange(_list.Items.OfType<ListBoxItem>().Select(item => item.Tag).OfType<AssetEntry>().Where(shown => !ids.Contains(shown.Id)).ToList());
        Export(entries);
    }
}
