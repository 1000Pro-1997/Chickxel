using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 애니메이션 효과(움직임에 붙는 VFX — 칼 궤적·이동 먼지 등): 왼쪽 효과 칸(도구 막대의 효과 단추로 열고 닫음)의 VFX를 타임라인 오브젝트 줄이나 무대 오브젝트로 끌어 넣고,
// 타임라인 효과 줄의 띠로 프레임 범위를 옮기고 늘이며, 고르면 인스펙터 맨 위에 그 설정이 뜬다(AnimationEditor.Vfx). 효과는 애니메이션마다 따로(AnimAction.Effects).
internal sealed partial class AnimationEditor
{
    /// <summary>고른 효과 id(없으면 null — 인스펙터 맨 위 효과 설정과 타임라인 띠 강조).</summary>
    private string? _selectedEffectId;

    internal AnimEffect? SelectedEffect => _selectedEffectId is { } id ? _scene.Action.Effects.Find(e => e.Id == id) : null;

    internal static string EffectName(AnimEffectKind kind) => UiStrings.AnimFx_Vfx;

    internal void SelectEffect(AnimEffect? e)
    {
        if (e is not null && _scene.Find(e.ObjectId) is { } o && o != Selected) Select(o);
        _selectedEffectId = e?.Id;
        RefreshInspector();
        _timeline.InvalidateVisual();
    }

    /// <summary>효과 띠를 옮기거나 늘인다(끄는 동안 — 처음 한 번만 실행취소 기록).</summary>
    internal void PlaceEffect(AnimEffect e, int from, int to, bool pushUndo)
    {
        from = Math.Max(0, from);
        to = Math.Max(from, to);
        if (e.From == from && e.To == to) return;
        if (pushUndo) PushUndo();
        e.From = from;
        e.To = to;
        EditedLive();
    }

    internal void DeleteEffect(AnimEffect e)
    {
        Change(null, () => _scene.Action.Effects.RemoveAll(x => x.Id == e.Id));
        if (_selectedEffectId == e.Id) SelectEffect(null);
    }

    private void ChangeEffect(string? merge, Action<AnimEffect> mutate)
    {
        if (_syncing || SelectedEffect is not { } e) return;
        Change(merge, () => mutate(e));
    }

    // ───────────── 효과 칸 ─────────────

    /// <summary>
    /// 효과 목록(왼쪽 끝 칸 아래 — 그리기의 효과 목록 패널과 같은 모양): 제목, 안내 한 줄과 정보박스, 검색 칸, VFX 에셋마다 썸네일 + 이름 + 설명 한 줄(<see cref="BuildVfxGroup"/>).
    /// 끌어서 타임라인·무대 오브젝트에 놓고, 두 번 누르면 고른 오브젝트의 지금 프레임에 넣는다.
    /// </summary>
    private Control BuildEffectsPane()
    {
        var header = Ui.Header(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.BetaName, UiStrings.AnimFx_Title));
        var hint = Ui.Label(UiStrings.AnimFx_Hint);
        hint.Foreground = AppTheme.DimTextBrush;
        hint.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        var hintRow = new DockPanel { Margin = new Thickness(2, 2, 2, 0) };
        var badge = Ui.InfoBadge(UiStrings.AnimFx_Info);
        DockPanel.SetDock(badge, Dock.Right);
        hintRow.Children.Add(badge);
        hintRow.Children.Add(hint);
        DockPanel.SetDock(hintRow, Dock.Top);
        var search = new TextBox
        {
            Watermark = UiStrings.EffectList_Search,
            Margin = new Thickness(4, 4, 4, 2),
            InnerLeftContent = new IconView(VectorIcon.Search) { Width = 14, Height = 14, Margin = new Thickness(6, 0, 0, 0), Foreground = AppTheme.DimTextBrush },
        };
        search.Classes.Add("clearButton");
        DockPanel.SetDock(search, Dock.Top);
        var rows = new StackPanel { Spacing = 2, Margin = new Thickness(4, 2, 4, 4) };
        rows.Children.Add(BuildVfxGroup());
        var empty = Ui.Label(UiStrings.AnimFx_NoMatch);
        empty.Foreground = AppTheme.DimTextBrush;
        empty.Margin = new Thickness(6, 4);
        empty.IsVisible = false;
        rows.Children.Add(empty);
        search.TextChanged += (_, _) =>
        {
            _effectsQuery = search.Text?.Trim() ?? "";
            FilterVfx();
            empty.IsVisible = _effectsQuery.Length > 0 && _vfxTiles.All(t => !t.Tile.IsVisible);
        };
        var scroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var pane = new DockPanel { Background = AppTheme.PanelBrush, Children = { header, hintRow, search, scroll } };
        DockPanel.SetDock(header, Dock.Top);
        pane.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && pane.IsVisible) RefreshVfxList();
        };
        if (pane.IsVisible) RefreshVfxList();
        return pane;
    }

    private void RefreshEffectInspector() => RefreshVfxInspector();
}
