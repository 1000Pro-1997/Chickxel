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

    /// <summary>
    /// 효과 목록(왼쪽 끝 칸 아래 — 그리기의 효과 목록 패널과 같은 모양): 제목, 안내 한 줄과 정보박스, 검색 칸, 효과마다 움직이는 미리보기 + 이름 + 설명 한 줄.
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
        var tiles = new List<(AnimEffectKind Kind, Border Tile, Image Thumb)>();
        foreach (var kind in Enum.GetValues<AnimEffectKind>())
        {
            var thumb = new Image { Width = 40, Height = 40, Stretch = Avalonia.Media.Stretch.Uniform };
            Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(thumb, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            var name = new TextBlock { Text = EffectName(kind), FontWeight = Avalonia.Media.FontWeight.SemiBold, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
            var tip = new TextBlock { Text = EffectTip(kind), Foreground = AppTheme.DimTextBrush, FontSize = 11, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
            var thumbBox = new Border { Width = 44, Height = 44, Background = AppTheme.BackBrush, CornerRadius = new CornerRadius(3), Child = thumb, Margin = new Thickness(0, 0, 8, 0) };
            DockPanel.SetDock(thumbBox, Dock.Left);
            var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { name, tip } };
            var tile = new Border
            {
                Tag = kind,
                Padding = new Thickness(2),
                BorderBrush = AppTheme.BorderBrush,
                BorderThickness = new Thickness(1),
                Background = AppTheme.PanelBrush,
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new DockPanel { Children = { thumbBox, text } },
            }.Tip(EffectName(kind) + " — " + EffectTip(kind));
            tile.PointerEntered += (_, _) => tile.Background = AppTheme.HoverBrush;
            tile.PointerExited += (_, _) => tile.Background = AppTheme.PanelBrush;
            tile.DoubleTapped += (_, _) =>
            {
                if (Selected is { } o) AddEffect(kind, o, Frame);
            };
            tile.AddHandler(PointerPressedEvent, (_, e) =>
            {
                _effectPress = e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed ? (kind, e.GetPosition(tile)) : null;
            }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            tile.AddHandler(PointerMovedEvent, (_, e) =>
            {
                if (_effectPress is not { } press || _dragEffect is not null) return;
                var at = e.GetPosition(tile);
                if (Math.Abs(at.X - press.At.X) + Math.Abs(at.Y - press.At.Y) < 6) return;
                _effectPress = null;
                StartEffectDrag(e, press.Kind);
            }, handledEventsToo: true);
            tile.AddHandler(PointerReleasedEvent, (_, _) => _effectPress = null, handledEventsToo: true);
            tiles.Add((kind, tile, thumb));
            rows.Children.Add(tile);
        }
        var empty = Ui.Label(UiStrings.AnimFx_NoMatch);
        empty.Foreground = AppTheme.DimTextBrush;
        empty.Margin = new Thickness(6, 4);
        empty.IsVisible = false;
        rows.Children.Add(empty);
        search.TextChanged += (_, _) =>
        {
            var q = search.Text?.Trim() ?? "";
            foreach (var (kind, tile, _) in tiles)
                tile.IsVisible = q.Length == 0 || EffectName(kind).Contains(q, StringComparison.CurrentCultureIgnoreCase)
                                 || EffectTip(kind).Contains(q, StringComparison.CurrentCultureIgnoreCase);
            empty.IsVisible = tiles.All(t => !t.Tile.IsVisible);
        };
        // 미리보기: 효과마다 칼을 한 번 휘두르는 모습을 돌려 보임(보일 때만)
        var previews = tiles.ToDictionary(t => t.Kind, t => EffectPreview(t.Kind));
        int tick = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        timer.Tick += (_, _) =>
        {
            tick++;
            foreach (var (kind, _, thumb) in tiles)
                if (previews[kind] is { Count: > 0 } frames) thumb.Source = frames[tick % frames.Count];
        };
        var scroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var pane = new DockPanel { Background = AppTheme.PanelBrush, Children = { header, hintRow, search, scroll } };
        DockPanel.SetDock(header, Dock.Top);
        pane.PropertyChanged += (_, e) =>
        {
            if (e.Property != IsVisibleProperty) return;
            if (pane.IsVisible) timer.Start();
            else timer.Stop();
        };
        foreach (var (kind, _, thumb) in tiles)
            if (previews[kind] is { Count: > 0 } frames) thumb.Source = frames[0];
        if (pane.IsVisible) timer.Start();
        return pane;
    }

    /// <summary>효과 미리보기 그림들: 작은 칼(피벗 = 손잡이)을 한 번 휘두를 때 그 효과를 입힌 프레임(마지막에 잠깐 멈춤).</summary>
    private static List<Avalonia.Media.Imaging.Bitmap> EffectPreview(AnimEffectKind kind)
    {
        var blade = new PixelImage(14, 2);
        blade.Clear(new Color32(220, 226, 236));
        for (int x = 0; x < 3; x++) blade[x, 0] = blade[x, 1] = new Color32(150, 100, 60);
        var sword = new AnimObject { Name = "Sword", PivotX = 0, PivotY = 1 };
        sword.Frames.Add(blade);
        sword.Set(AnimProperty.RotationZ, -150, 0);
        sword.Set(AnimProperty.RotationZ, 40, 5);
        var scene = new AnimScene { Perspective = false };
        scene.Objects.Add(sword);
        scene.Action.Effects.Add(new AnimEffect { Kind = kind, ObjectId = sword.Id, From = 0, To = 5 });
        var view = new AnimView(1, 20, 21);
        var frames = new List<Avalonia.Media.Imaging.Bitmap>();
        for (int f = 0; f < 12; f++)
        {
            var image = new PixelImage(40, 40);
            AnimRenderer.Render(scene, Math.Min(f, 9), image, view, snap: true);
            frames.Add(ImageUtil.ToBitmap(image));
        }
        return frames;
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
    private CheckBox? _effectEnabled, _effectDither, _effectFront, _effectPixel;
    private NumericUpDown? _effectFrom, _effectTo, _effectTrail, _effectInner;
    private Button? _effectColor, _effectEdge;
    /// <summary>띠 색 방식(일반색 · 그라데이션 — 그리기 효과 색과 같은 고르기)과 그라데이션 편집기.</summary>
    private ComboBox? _effectColorMode;
    private GradientEditor? _effectGradient;
    /// <summary>일반색으로 바꿨다 다시 그라데이션으로 오면 되살릴 마지막 그라데이션.</summary>
    private EffectColorGradient? _lastEffectGradient;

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
        _effectColorMode = Ui.Combo(104, UiStrings.S_EffectColorEditors_EffectColorEditor_87B10DCF76, UiStrings.S_EffectColorEditors_EffectColorEditor_14AD8463A1);
        _effectGradient = new GradientEditor(spatialAngle: true) { MaxWidth = GradientBar.PreferredWidth, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false };
        EffectColorGradient Edited() => new()
        {
            Stops = _effectGradient.Stops, AlphaStops = _effectGradient.AlphaStops, Angle = _effectGradient.Angle, Shape = _effectGradient.Shape,
            Animated = _effectGradient.Animated, Reverse = _effectGradient.Reverse, Cycles = _effectGradient.Cycles, Easing = _effectGradient.Easing,
            PingPong = _effectGradient.PingPong, Interpolation = _effectGradient.Interpolation, ColorSpace = _effectGradient.ColorSpace, Dither = _effectGradient.Dither,
        };
        _effectGradient.Changed += () => ChangeEffect("fxGradient", e => e.Gradient = _lastEffectGradient = Edited());
        _effectColorMode.SelectionChanged += (_, _) =>
        {
            if (_syncing || SelectedEffect is not { } fx || _effectColorMode.SelectedIndex < 0) return;
            bool gradient = _effectColorMode.SelectedIndex == 1;
            if (gradient == fx.Gradient is not null) return;
            // 처음 그라데이션: 띠 색 → 가장자리 색(머리에서 꼬리로)
            var next = gradient ? _lastEffectGradient ?? new EffectColorGradient
            {
                Stops = [new GradientStop(0, fx.Color), new GradientStop(1, fx.Edge)],
                AlphaStops = EditorContext.DefaultGradientAlphaStops,
            } : null;
            ChangeEffect(null, e => e.Gradient = next);
        };
        _effectTrail = Ui.Num(0.25m, 60, 3, 70, decimals: 2, increment: 0.5m).Presets(1, 2, 3, 4, 6).Tip(UiStrings.AnimFx_TrailTip);
        _effectTrail.ValueChanged += (_, _) => ChangeEffect("fxTrail", e => e.Trail = (float)_effectTrail.NumValue());
        _effectInner = Ui.Num(0, 100, 40, 70).Presets(0, 25, 40, 60, 80).Unit("%").Tip(UiStrings.AnimFx_InnerTip);
        _effectInner.ValueChanged += (_, _) => ChangeEffect("fxInner", e => e.Inner = (int)_effectInner.NumValue());
        _effectPixel = Ui.Check(UiStrings.AnimFx_Pixel, false).Tip(UiStrings.AnimFx_PixelTip);
        _effectPixel.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Pixel = _effectPixel.On());
        _effectDither = Ui.Check(UiStrings.AnimFx_Dither, true).Tip(UiStrings.AnimFx_DitherTip);
        _effectDither.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Dither = _effectDither.On());
        _effectFront = Ui.Check(UiStrings.AnimFx_Front, false).Tip(UiStrings.AnimFx_FrontTip);
        _effectFront.IsCheckedChanged += (_, _) => ChangeEffect(null, e => e.Front = _effectFront.On());
        var remove = Ui.Button(VectorIcon.Trash, UiStrings.AnimFx_Remove, (_, _) =>
        {
            if (SelectedEffect is { } e) DeleteEffect(e);
        });
        var head = Ui.Row(_effectTitle, Ui.InfoBadge(UiStrings.AnimFx_SlashInfo));
        _effectPanel.Children.Add(Ui.Group(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.BetaName, UiStrings.AnimFx_Group), rows(
        [
            ("", head),
            ("", _effectEnabled),
            (UiStrings.AnimFx_Frames, Ui.Row(_effectFrom, Ui.Label("–"), _effectTo)),
            (UiStrings.AnimFx_Color, Ui.Stack(Ui.Row(_effectColor, _effectColorMode, Ui.InfoBadge(UiStrings.AnimFx_GradientInfo)), _effectGradient)),
            (UiStrings.AnimFx_Edge, _effectEdge),
            (UiStrings.AnimFx_Trail, _effectTrail),
            (UiStrings.AnimFx_Inner, _effectInner),
            ("", _effectPixel),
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
        _effectColor.IsVisible = e.Gradient is null;
        _effectColorMode!.SelectedIndex = e.Gradient is null ? 0 : 1;
        _effectGradient!.IsVisible = e.Gradient is not null;
        if (e.Gradient is { } g)
        {
            _lastEffectGradient = g;
            _effectGradient.Load(g.Stops, g.AlphaStops, g.Interpolation, g.Dither, g.Angle, g.Shape, g.Animated, g.Reverse, g.Cycles, g.Easing, g.PingPong, g.ColorSpace);
        }
        _effectEdge!.Background = new Avalonia.Media.SolidColorBrush(e.Edge.ToColor());
        _effectTrail!.Value = (decimal)e.Trail;
        _effectInner!.Value = e.Inner;
        _effectPixel!.IsChecked = e.Pixel;
        _effectDither!.IsChecked = e.Dither;
        _effectDither.IsEnabled = e.Pixel;
        _effectFront!.IsChecked = e.Front;
    }
}
