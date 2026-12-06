using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 애니메이션 효과(움직임에서 나오는 효과 — 베기 궤적 등): 왼쪽 효과 칸(도구 막대의 효과 단추로 열고 닫음)에서 타임라인 오브젝트 줄이나 무대 오브젝트로 끌어 넣고,
// 타임라인 효과 줄의 띠로 프레임 범위를 옮기고 늘이며, 고르면 인스펙터 맨 위에 그 설정이 뜬다. 효과는 애니메이션마다 따로(AnimAction.Effects).
internal sealed partial class AnimationEditor
{
    /// <summary>새로 넣은 효과의 길이(프레임).</summary>
    private const int NewEffectFrames = 4;

    /// <summary>고른 효과 id(없으면 null — 인스펙터 맨 위 효과 설정과 타임라인 띠 강조).</summary>
    private string? _selectedEffectId;

    internal AnimEffect? SelectedEffect => _selectedEffectId is { } id ? _scene.Action.Effects.Find(e => e.Id == id) : null;

    /// <summary>효과 칸에서 끄는 중인 효과 종류.</summary>
    private AnimEffectKind? _dragEffect;
    private (AnimEffectKind Kind, Avalonia.Point At)? _effectPress;

    internal static string EffectName(AnimEffectKind kind) => kind switch
    {
        _ => UiStrings.AnimFx_Slash,
    };

    private static string EffectTip(AnimEffectKind kind) => kind switch
    {
        _ => UiStrings.AnimFx_SlashTip,
    };

    internal void SelectEffect(AnimEffect? e)
    {
        if (e is not null && _scene.Find(e.ObjectId) is { } o && o != Selected) Select(o);
        _selectedEffectId = e?.Id;
        RefreshInspector();
        _timeline.InvalidateVisual();
    }

    /// <summary>효과를 오브젝트 <paramref name="o"/>의 프레임 <paramref name="frame"/>부터 넣고 고른다.</summary>
    internal void AddEffect(AnimEffectKind kind, AnimObject o, int frame)
    {
        var e = new AnimEffect { Kind = kind, ObjectId = o.Id, From = Math.Max(0, frame), To = Math.Max(0, frame) + NewEffectFrames - 1 };
        Change(null, () => _scene.Action.Effects.Add(e));
        SelectEffect(e);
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

    /// <summary>왼쪽 효과 칸: 넣을 수 있는 효과 목록(끌어서 타임라인·무대 오브젝트에, 두 번 누르면 고른 오브젝트의 지금 프레임에).</summary>
    private Control BuildEffectsPane()
    {
        var list = new ListBox { Background = Avalonia.Media.Brushes.Transparent };
        foreach (var kind in Enum.GetValues<AnimEffectKind>())
        {
            var name = new TextBlock { Text = EffectName(kind), FontWeight = Avalonia.Media.FontWeight.SemiBold };
            var tip = new TextBlock { Text = EffectTip(kind), Foreground = AppTheme.DimTextBrush, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 11 };
            var icon = Ui.Icon(VectorIcon.Sparkles, 18);
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 2, 8, 0);
            DockPanel.SetDock(icon, Dock.Left);
            list.Items.Add(new ListBoxItem
            {
                Tag = kind,
                Content = new DockPanel { Children = { icon, new StackPanel { Spacing = 2, Children = { name, tip } } } },
            });
        }
        list.DoubleTapped += (_, _) =>
        {
            if (list.SelectedItem is ListBoxItem { Tag: AnimEffectKind kind } && Selected is { } o) AddEffect(kind, o, Frame);
        };
        list.AddHandler(PointerPressedEvent, (_, e) =>
        {
            _effectPress = e.GetCurrentPoint(list).Properties.IsLeftButtonPressed && (e.Source as Visual) is { } v
                           && Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ListBoxItem>(v, includeSelf: true) is { Tag: AnimEffectKind kind }
                ? (kind, e.GetPosition(list)) : null;
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        list.AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (_effectPress is not { } press || _dragEffect is not null) return;
            var at = e.GetPosition(list);
            if (Math.Abs(at.X - press.At.X) + Math.Abs(at.Y - press.At.Y) < 6) return;
            _effectPress = null;
            StartEffectDrag(e, press.Kind);
        }, handledEventsToo: true);
        list.AddHandler(PointerReleasedEvent, (_, _) => _effectPress = null, handledEventsToo: true);
        var title = Ui.Row(Ui.Label(UiStrings.AnimFx_Title, bold: true), Ui.InfoBadge(UiStrings.AnimFx_Info));
        title.Margin = new Thickness(6, 6, 6, 4);
        DockPanel.SetDock(title, Dock.Top);
        return new DockPanel { Background = AppTheme.PanelBrush, Children = { title, list } };
    }

    private async void StartEffectDrag(PointerEventArgs e, AnimEffectKind kind)
    {
        _dragEffect = kind;
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.Text, EffectName(kind)));
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Copy);
        }
        finally
        {
            _dragEffect = null;
            _timeline.ShowEffectDrop(null);
        }
    }

    /// <summary>효과를 끄는 중: 타임라인 위면 놓을 줄·프레임을 표시. 놓을 수 있으면 true.</summary>
    private bool EffectDragOver(DragEventArgs e)
    {
        var p = e.GetPosition(_timeline);
        bool onTimeline = new Rect(_timeline.Bounds.Size).Contains(p);
        _timeline.ShowEffectDrop(onTimeline ? p : null);
        if (onTimeline) return _timeline.EffectDropTarget(p) is not null;
        return StagePoint(e) is { } s && _stage.ObjectAt(s) is not null;
    }

    /// <summary>효과를 놓음: 타임라인 오브젝트 줄이면 그 프레임부터, 무대 오브젝트면 지금 프레임부터.</summary>
    private void EffectDrop(DragEventArgs e, AnimEffectKind kind)
    {
        _timeline.ShowEffectDrop(null);
        var p = e.GetPosition(_timeline);
        if (new Rect(_timeline.Bounds.Size).Contains(p))
        {
            if (_timeline.EffectDropTarget(p) is var (o, frame)) Dispatcher.UIThread.Post(() => AddEffect(kind, o, frame));
            return;
        }
        if (StagePoint(e) is { } s && _stage.ObjectAt(s) is { } hit) Dispatcher.UIThread.Post(() => AddEffect(kind, hit, Frame));
    }

    // ───────────── 인스펙터 ─────────────

    private readonly StackPanel _effectPanel = new() { Spacing = 2, IsVisible = false };
    private TextBlock? _effectTitle;
    private CheckBox? _effectEnabled, _effectDither, _effectFront;
    private NumericUpDown? _effectFrom, _effectTo, _effectTrail, _effectInner;
    private Button? _effectColor, _effectEdge;

    /// <summary>고른 효과 설정 묶음(인스펙터 맨 위).</summary>
    private void BuildEffectInspector(Func<(string, Control)[], Control> rows)
    {
        _effectTitle = new TextBlock { FontWeight = Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _effectEnabled = Ui.Check(UiStrings.AnimFx_Enabled, true);
        _effectEnabled.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Enabled = _effectEnabled.On());
        _effectFrom = Ui.Num(0, 100000, 0, 70);
        _effectFrom.ValueChanged += (_, _) => ChangeEffect("fxFrom", e =>
        {
            int from = (int)_effectFrom.NumValue();
            e.To = Math.Max(from, e.To + from - e.From);
            e.From = from;
        });
        _effectTo = Ui.Num(0, 100000, 0, 70);
        _effectTo.ValueChanged += (_, _) => ChangeEffect("fxTo", e => e.To = Math.Max(e.From, (int)_effectTo.NumValue()));
        _effectColor = ColorButton(UiStrings.AnimFx_Color, e => e.Color, (e, c) => e.Color = c);
        _effectEdge = ColorButton(UiStrings.AnimFx_Edge, e => e.Edge, (e, c) => e.Edge = c);
        _effectTrail = Ui.Num(0.25m, 60, 3, 70, decimals: 2, increment: 0.5m).Presets(1, 2, 3, 4, 6).Tip(UiStrings.AnimFx_TrailTip);
        _effectTrail.ValueChanged += (_, _) => ChangeEffect("fxTrail", e => e.Trail = (float)_effectTrail.NumValue());
        _effectInner = Ui.Num(0, 100, 40, 70).Presets(0, 25, 40, 60, 80).Unit("%").Tip(UiStrings.AnimFx_InnerTip);
        _effectInner.ValueChanged += (_, _) => ChangeEffect("fxInner", e => e.Inner = (int)_effectInner.NumValue());
        _effectDither = Ui.Check(UiStrings.AnimFx_Dither, true).Tip(UiStrings.AnimFx_DitherTip);
        _effectDither.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Dither = _effectDither.On());
        _effectFront = Ui.Check(UiStrings.AnimFx_Front, false).Tip(UiStrings.AnimFx_FrontTip);
        _effectFront.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Front = _effectFront.On());
        var remove = Ui.Button(VectorIcon.Trash, UiStrings.AnimFx_Remove, (_, _) =>
        {
            if (SelectedEffect is { } e) DeleteEffect(e);
        });
        var head = Ui.Row(_effectTitle, Ui.InfoBadge(UiStrings.AnimFx_SlashInfo));
        _effectPanel.Children.Add(Ui.Group(UiStrings.AnimFx_Group, rows(
        [
            ("", head),
            ("", _effectEnabled),
            (UiStrings.AnimFx_Frames, Ui.Row(_effectFrom, Ui.Label("–"), _effectTo)),
            (UiStrings.AnimFx_Color, _effectColor),
            (UiStrings.AnimFx_Edge, _effectEdge),
            (UiStrings.AnimFx_Trail, _effectTrail),
            (UiStrings.AnimFx_Inner, _effectInner),
            ("", _effectDither),
            ("", _effectFront),
            ("", remove),
        ])));
    }

    private Button ColorButton(string title, Func<AnimEffect, Color32> get, Action<AnimEffect, Color32> set)
    {
        var button = Ui.Button("", null);
        button.Width = 64;
        button.Height = 22;
        button.Click += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (SelectedEffect is { } e && Ui.PickColor(this, get(e), title) is { } c) ChangeEffect(null, x => set(x, c));
        });
        return button;
    }

    private void RefreshEffectInspector()
    {
        var e = SelectedEffect;
        _effectPanel.IsVisible = e is not null;
        if (e is null) return;
        _effectTitle!.Text = EffectName(e.Kind) + " · " + (_scene.Find(e.ObjectId)?.Name ?? "");
        _effectEnabled!.IsChecked = e.Enabled;
        _effectFrom!.Value = e.From;
        _effectTo!.Value = e.To;
        _effectColor!.Background = new Avalonia.Media.SolidColorBrush(e.Color.ToColor());
        _effectEdge!.Background = new Avalonia.Media.SolidColorBrush(e.Edge.ToColor());
        _effectTrail!.Value = (decimal)e.Trail;
        _effectInner!.Value = e.Inner;
        _effectDither!.IsChecked = e.Dither;
        _effectFront!.IsChecked = e.Front;
    }
}
