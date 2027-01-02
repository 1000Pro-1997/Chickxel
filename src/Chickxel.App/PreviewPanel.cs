using System.Diagnostics;
using Avalonia.Controls.Templates;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// Piskel식 미리보기(오른쪽 위): 현재 태그(없으면 전체 프레임)를 실시간으로 재생한다.
/// 자체 FPS(0 = 프레임 길이 사용), 배율 1×/2×/4×/맞춤, 배경색을 고를 수 있고, 멈춰 있으면 현재 프레임을 보여 준다.
/// 스킨 프리셋이나 스킨이 둘 이상인 레이어가 있으면 아래쪽 "스킨" 줄에서 프리셋을 입히거나 레이어마다(타임라인처럼 위→아래) 보일 스킨을 고르고, "설정…"으로 스킨 설정 창을 연다.
/// 그림을 누르면 크기를 바꿀 수 있는 크게 보기 창(<see cref="ZoomWindow"/>)이 열리고, 우클릭하면 보이는 프레임을 복사(1×·×4)·PNG로 저장하거나 내보내기 창(GIF)을 연다.
/// 제목 줄에는 미리보기 탭 단추와 접기·펼치기 단추가 있다. 접어도 재생 상태는 유지하고 메인 창의 도구 설정 칸이 빈 자리를 쓴다.
/// </summary>
public sealed class PreviewPanel : UserControl, IHelpTargetSource
{
    internal static readonly string[] Backgrounds = [UiStrings.S_PreviewPanel_Backgrounds_D9726B3169, UiStrings.S_PreviewPanel_Backgrounds_7DB5254C5D, UiStrings.S_PreviewPanel_Backgrounds_E200745781, UiStrings.S_PreviewPanel_Backgrounds_3785BA5E7F, UiStrings.S_PreviewPanel_Backgrounds_9E0985F1EA, UiStrings.S_PreviewPanel_Backgrounds_0814BC3C7C];
    internal static readonly Color?[] PresetColors = [null, Colors.Black, Colors.White, Color.FromRgb(128, 128, 128), Color.FromRgb(60, 140, 70), null];

    /// <summary>배경 목록 항목: 이름 + 색 견본(null = 체커).</summary>
    internal sealed record BackgroundOption(string Name, Color? Color);

    private readonly EditorContext _ctx;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(15) };
    private readonly Stopwatch _clock = new();
    private readonly View _view;
    private readonly WrapPanel _bar;
    private readonly Border _collapseButton;
    private bool _collapsed;
    private readonly Button _play;
    /// <summary>재생 단추와 그 옆 아래 화살표(재생 설정 풍선) 묶음.</summary>
    private readonly StackPanel _playGroup;
    private PreviewLoop _loopMode = PreviewLoop.Forever;
    /// <summary><see cref="PreviewLoop.Count"/>일 때 도는 횟수.</summary>
    private int _loopCount = DefaultLoopCount;
    /// <summary>한 바퀴를 다 돌고 처음으로 돌아가기 전에 끝 프레임을 더 보여 주는 시간(ms).</summary>
    private int _loopPauseMs;
    /// <summary>이번 재생에서 다 돈 바퀴 수(<see cref="PreviewLoop.Count"/>).</summary>
    private int _loopsDone;
    private const int DefaultLoopCount = 3;
    internal const int MaxLoopPauseMs = 10000;
    private readonly NumericUpDown _fps;
    /// <summary>배경 단추(지금 배경 견본 — 누르면 다음 배경)와 그 옆 아래 화살표(배경 목록) 묶음.</summary>
    private readonly Button _background;
    private readonly StackPanel _backgroundGroup;
    private readonly Button _scaleButton;
    /// <summary>배율 단추와 그 옆 아래 화살표(배율 목록) 묶음.</summary>
    private readonly StackPanel _scaleGroup;
    /// <summary>제목 줄 오른쪽 끝 "탭으로 열기" 단추.</summary>
    private readonly Control _tabButton;
    private static readonly int[] ScaleSteps = [0, 1, 2, 4];
    /// <summary>배율 값: 미리보기 위 휠·끌기로 정한 보기(배율 단추에 '수동').</summary>
    internal const int ManualScale = -1;
    private int _scale; // 0 = 맞춤
    private Color? _bgColor;
    private Color _customColor = Color.FromRgb(40, 60, 90);
    /// <summary>지금 배경의 <see cref="Backgrounds"/> 번호(마지막 = 사용자 색).</summary>
    private int _backgroundIndex;
    private List<int> _order = new();
    private int _orderIndex;
    private double _elapsedInFrame;
    /// <summary>스킨 줄: 스킨 프리셋 상자 + 스킨이 둘 이상인 레이어마다 이름 + 스킨 고르기 상자. 둘 다 없으면 숨김.</summary>
    private readonly WrapPanel _skins = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 1) };
    private readonly Border _skinsHost;
    /// <summary>스킨 줄을 다시 만드는 중(상자 선택 바뀜을 고르기로 보지 않음).</summary>
    private bool _syncingSkins;

    /// <summary>재생 중 보이는 프레임이 바뀜(-1 = 재생 멈춤).</summary>
    public event EventHandler<int>? PlayingFrameChanged;

    /// <summary>상태 표시줄에 보일 알림.</summary>
    public event EventHandler<string>? Message;
    /// <summary>"이미지 복사": 보이는 프레임 그림을 클립보드(시스템·앱)에 올려 달라.</summary>
    public event EventHandler<PixelImage>? CopyRequested;
    /// <summary>"GIF로 저장…": 내보내기 창을 GIF 애니메이션 형식으로 열어 달라.</summary>
    public event EventHandler? GifExportRequested;

    /// <summary>우클릭 메뉴 "캔버스 크기…": 캔버스 크기 모드(편집 메뉴·Ctrl+Alt+C와 같음)를 시작하라고 알린다.</summary>
    public event EventHandler? CanvasResizeRequested;

    /// <summary>"캔버스 크기…" 항목 글자(지금 단축키 포함 — 본 창이 단축키를 맞출 때 넣음).</summary>
    public string CanvasResizeText { get; set; } = MainStrings.Menu_Edit_BeginCanvasResize_121;
    /// <summary>파일을 저장함(파일 목록 새로 고침용).</summary>
    public event EventHandler<string>? FileSaved;
    /// <summary>"탭으로 열기"(제목 줄 오른쪽 끝 단추, 미리보기 탭이 열려 있으면 그림 누르기도): 미리보기 탭을 열거나 보여 달라.</summary>
    public event EventHandler? TabRequested;
    /// <summary>제목 줄에서 접기·펼치기 상태가 바뀜(메인 창이 분할 높이를 맞춘다).</summary>
    public event EventHandler? CollapsedChanged;

    /// <summary>제목 줄만 남기고 그림·재생 설정·스킨 줄을 숨긴다.</summary>
    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed == value) return;
            _collapsed = value;
            _bar.IsVisible = _view.IsVisible = !value;
            _skinsHost.IsVisible = !value && _skins.Children.Count > 0;
            ((IconView)_collapseButton.Child!).Icon = value ? VectorIcon.ChevronDown : VectorIcon.ChevronUp;
            ToolTip.SetTip(_collapseButton, value ? UiStrings.Preview_ExpandTip : UiStrings.Preview_CollapseTip);
            CollapsedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>미리보기 탭이 열려 있는지(메인 창이 맞춤). 열려 있으면 그림을 눌러도 크게 보기 창 대신 그 탭을 보인다 — 큰 미리보기는 하나만.</summary>
    public bool TabOpen { get; set; }

    /// <summary>"크게 복사"의 최근접 확대 배율.</summary>
    private const int EnlargedCopyScale = 4;

    public PreviewPanel(EditorContext ctx)
    {
        _ctx = ctx;
        Background = AppTheme.PanelBrush;
        _view = new View(this);
        _play = Ui.IconButton(VectorIcon.Play, UiStrings.S_PreviewPanel_PreviewPanel_0F8DBBD3C8, (_, _) => TogglePlay(), 34, 13);
        _playGroup = Ui.WithMenuArrow(_play, UiStrings.Preview_Loop_MenuTip, ShowLoopSettings);
        _fps = Ui.Num(0, 60, 0, 46)
            .Presets([0, 4, 6, 8, 10, 12, 15, 20, 24, 30, 60], [], v => v == 0 ? UiStrings.S_PreviewPanel_PreviewPanel_DFA250A1B3 : $"{v:0} FPS")
            .RecentKey("preview.fps")
            .Tip(UiStrings.S_PreviewPanel_PreviewPanel_F37E165A04);
        _scaleButton = new Button
        {
            Width = 52,
            Margin = new Thickness(1, 2, 1, 2),
            Padding = new Thickness(0, 2),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false,
        }.Tip(UiStrings.S_PreviewPanel_PreviewPanel_6984708585);
        _scaleButton.Click += (_, _) => StepScale();
        // 우클릭·옆 아래 화살표: 배율 목록(지금 배율에 라디오 점)에서 바로 고른다 — 숫자 상자 우클릭 목록과 같은 모양.
        _scaleButton.ContextRequested += (_, e) => PopupMenus.Show(_scaleButton, ScaleMenuItems(), e);
        _scaleGroup = Ui.WithMenuArrow(_scaleButton, UiStrings.Preview_ScaleMenuTip, anchor => PopupMenus.Show(anchor, ScaleMenuItems(), PlacementMode.BottomEdgeAlignedRight));
        // 배경: 누르면 다음 배경으로(사용자 색은 고른 색 그대로), 옆 아래 화살표·우클릭은 배경 목록(사용자 색은 거기서 고르면 색 고르기 창).
        _background = new Button
        {
            Margin = new Thickness(1, 2, 1, 2),
            Padding = new Thickness(6, 2, 4, 2),
            MinWidth = 0,
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
        }.Tip(UiStrings.Preview_BackgroundTip);
        _background.Click += (_, _) => SetBackground((_backgroundIndex + 1) % Backgrounds.Length, pickCustom: false);
        _background.ContextRequested += (_, e) => PopupMenus.Show(_background, BackgroundMenuItems(), e);
        _backgroundGroup = Ui.WithMenuArrow(_background, UiStrings.Preview_BackgroundMenuTip, ShowBackgroundMenu);
        SetBackground(0, pickCustom: false);
        _bar = new WrapPanel { Orientation = Orientation.Horizontal, Background = AppTheme.PanelBrush };
        DockPanel.SetDock(_bar, Dock.Bottom);
        _bar.Children.Add(_playGroup);
        var fpsLabel = Ui.Label("FPS");
        fpsLabel.VerticalAlignment = VerticalAlignment.Center;
        _bar.Children.Add(fpsLabel);
        _bar.Children.Add(_fps);
        _bar.Children.Add(_scaleGroup);
        _bar.Children.Add(_backgroundGroup);
        _skinsHost = new Border
        {
            Background = AppTheme.PanelBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            IsVisible = false,
            Child = new ScrollViewer
            {
                Content = _skins,
                MaxHeight = 92,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            },
        };
        DockPanel.SetDock(_skinsHost, Dock.Bottom);
        var root = new DockPanel();
        var header = Ui.Header(UiStrings.S_PreviewPanel_PreviewPanel_015AD8431D);
        var title = (Control)header.Child!;
        header.Child = null;
        _tabButton = HeaderIconButton(VectorIcon.Columns2, UiStrings.Preview_OpenTabTip, () => TabRequested?.Invoke(this, EventArgs.Empty));
        _collapseButton = HeaderIconButton(VectorIcon.ChevronUp, UiStrings.Preview_CollapseTip, () => Collapsed = !Collapsed);
        DockPanel.SetDock(_collapseButton, Dock.Right);
        DockPanel.SetDock(_tabButton, Dock.Right);
        header.Child = new DockPanel { Children = { _collapseButton, _tabButton, title } };
        root.Children.Add(header);
        root.Children.Add(_bar);
        root.Children.Add(_skinsHost);
        root.Children.Add(_view);
        PopupMenus.Attach(_view, ViewMenu);
        // 그림을 누르면 크기를 바꿀 수 있는 큰 창으로 본다(우클릭은 위 메뉴)
        _view.Cursor = new Cursor(StandardCursorType.Hand);
        _view.Tip(UiStrings.Preview_ZoomTip);
        _view.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Left || _view.Dragged) return;
            e.Handled = true;
            if (TabOpen) TabRequested?.Invoke(this, EventArgs.Empty);
            else OpenZoom();
        };
        Content = root;
        SetScale(0);

        _timer.Tick += (_, _) => Tick();
        ctx.ProjectReplaced += (_, _) =>
        {
            Stop();
            RebuildSkins();
            Redraw();
        };
        ctx.ViewChanged += (_, _) => Redraw();
        ctx.RenderUpdated += (_, _) => Redraw();
        // 움직이는 타일: 한 프레임 문서도, 멈춰 있어도 화면 시계에 맞춰 다시 그린다(합성은 이미 무효가 됨).
        ctx.TileClockTick += Redraw;
        _busyTimer.Tick += (_, _) => Redraw();
        // 재생 중에 태그를 만들거나 고르면 그 태그 안에서, 프레임을 둘 이상 고르면 그 프레임들 안에서 반복하도록 순서를 바꾼다.
        ctx.CurrentChanged += (_, _) => RefreshOrder();
        ctx.PlaybackFramesChanged += (_, _) => RefreshOrder();
        ctx.ProjectChanged += (_, e) =>
        {
            if ((e.Change & (ProjectChange.Tags | ProjectChange.Frames)) != 0) RefreshOrder();
            // 스킨 고르기·추가·삭제·이름·순서, 프리셋 편집, 레이어 추가·삭제·이름은 모두 Layers 변경이다(실행취소 포함).
            if ((e.Change & ProjectChange.Layers) != 0) RebuildSkins();
        };
        RebuildSkins();
    }

    (HelpTarget Target, Rect Area)? IHelpTargetSource.HelpTargetFor(Control c, Avalonia.Point local) => HelpTargets.Whole(c, HelpTargetFor(c));

    /// <summary>
    /// 대상 도움말(F1): 이 패널 안의 컨트롤에 맞는 "미리보기" 가이드 자리(모르는 컨트롤이면 null).
    /// 그림·FPS·확대 단추는 가이드 첫 그림의 번호 표(①②③) 줄로 간다.
    /// </summary>
    private HelpTarget? HelpTargetFor(Control c)
    {
        const string page = "screen-preview";
        if (ReferenceEquals(c, _view)) return new(page, Anchor: "①");
        if (ReferenceEquals(c, _play) || ReferenceEquals(c, _playGroup)) return new(page, Anchor: "Playback");
        if (ReferenceEquals(c, _fps)) return new(page, Anchor: "②");
        if (ReferenceEquals(c, _scaleGroup)) return new(page, Anchor: "③");
        if (ReferenceEquals(c, _backgroundGroup)) return new(page, Anchor: UiStrings.S_GifExportDialog_GifExportDialog_7934F88ACA);
        if (ReferenceEquals(c, _skinsHost)) return new(page, Anchor: UiStrings.S_PreviewPanel_RebuildOutfit_E5D30D48F5);
        if (ReferenceEquals(c, _tabButton)) return new(page, Anchor: "Enlarged view and preview tab");
        if (ReferenceEquals(c, _collapseButton)) return new(page);
        if (ReferenceEquals(c, this)) return new(page);
        return null;
    }

    // ───────────── 스킨(프리셋 · 레이어마다 보일 스킨) ─────────────

    /// <summary>스킨 줄을 프로젝트에 맞춰 다시 만든다(스킨 프리셋도 스킨이 둘 이상인 레이어도 없으면 숨김).</summary>
    private void RebuildSkins()
    {
        _syncingSkins = true;
        try
        {
            _skins.Children.Clear();
            var p = _ctx.Project;
            var layers = p is null ? [] : p.Layers.Where(l => l.Skins.Count > 1).Reverse().ToList();
            bool show = p is not null && (layers.Count > 0 || p.SkinPresets.Count > 0);
            _skinsHost.IsVisible = !_collapsed && show;
            if (p is null || !show) return;
            var title = Ui.Label(UiStrings.S_PreviewPanel_RebuildOutfit_E5D30D48F5);
            title.Foreground = AppTheme.DimTextBrush;
            title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(2, 0, 4, 0);
            _skins.Children.Add(title);
            if (p.SkinPresets.Count > 0) _skins.Children.Add(PresetBox(p));
            foreach (var layer in layers) _skins.Children.Add(LayerItem(layer));
            var manage = new Button
            {
                Content = UiStrings.S_PreviewPanel_RebuildOutfit_090268890B,
                Padding = new Thickness(6, 0),
                MinHeight = 20,
                Margin = new Thickness(2, 2, 2, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
            }.Tip(UiStrings.S_PreviewPanel_RebuildOutfit_12AE9802EA);
            manage.Click += (_, _) => SkinManagerWindow.Open(_ctx, this);
            _skins.Children.Add(manage);
        }
        finally
        {
            _syncingSkins = false;
        }
    }

    /// <summary>
    /// 스킨 프리셋 상자: 고르면 그 프리셋을 입힌다(담긴 레이어만 바뀜). 지금 입은 그대로인 첫 프리셋을 골라 보이고, 없으면 빈 상자("프리셋").
    /// </summary>
    private ComboBox PresetBox(SpriteProject p)
    {
        var presets = p.SkinPresets.ToList();
        var combo = new ComboBox
        {
            Width = 110,
            MinWidth = 0,
            Margin = new Thickness(1, 2, 6, 2),
            VerticalAlignment = VerticalAlignment.Center,
            PlaceholderText = UiStrings.Preview_PresetPlaceholder,
        }.Tip(UiStrings.Preview_PresetTip);
        foreach (var preset in presets) combo.Items.Add(preset.Name);
        combo.SelectedIndex = presets.FindIndex(x => SkinManagerWindow.IsCurrentPreset(p, x));
        combo.SelectionChanged += (_, _) =>
        {
            if (_syncingSkins || combo.SelectedIndex < 0 || combo.SelectedIndex >= presets.Count) return;
            var preset = presets[combo.SelectedIndex];
            // 입히기가 스킨 줄을 다시 만드므로, 상자가 닫힌 뒤에 입힌다.
            Dispatcher.UIThread.Post(() =>
            {
                if (_ctx.Project is { } cur && cur.SkinPresets.Contains(preset)) _ctx.Structural(() => cur.ApplySkinPreset(preset));
            });
        };
        return combo;
    }

    /// <summary>레이어 하나: 이름(누르면 스킨 설정 창이 그 레이어로) + 스킨 상자. 고르면 그 레이어의 지금 스킨이 바뀐다.</summary>
    private Control LayerItem(Layer layer)
    {
        var label = new TextBlock
        {
            Text = layer.Name,
            Foreground = layer.Visible ? AppTheme.TextBrush : AppTheme.DimTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 80,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 0, 2, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
        }.Tip(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreviewPanel_OutfitItem_0C4037D29A,layer.Name));
        label.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(label).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            Dispatcher.UIThread.Post(() => SkinManagerWindow.Open(_ctx, this, layer));
        };
        var combo = new ComboBox
        {
            Width = 92,
            MinWidth = 0,
            Margin = new Thickness(1, 2, 4, 2),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var skins = layer.Skins.ToList();
        for (int i = 0; i < skins.Count; i++)
        {
            combo.Items.Add(i == 0 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreviewPanel_OutfitItem_CC61BCD084,skins[i].Name) : skins[i].Name);
            if (ReferenceEquals(skins[i], layer.ActiveSkin)) combo.SelectedIndex = i;
        }
        combo.Tip(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreviewPanel_OutfitItem_1F81422509,layer.Name));
        combo.SelectionChanged += (_, _) =>
        {
            if (_syncingSkins || combo.SelectedIndex < 0 || combo.SelectedIndex >= skins.Count) return;
            var skin = skins[combo.SelectedIndex];
            // 고르기가 스킨 줄을 다시 만들므로, 상자가 닫힌 뒤에 바꾼다.
            Dispatcher.UIThread.Post(() =>
            {
                if (_ctx.Project is { } p && p.IndexOf(layer) >= 0 && layer.Skins.Contains(skin)) _ctx.SetActiveSkin(layer, skin);
            });
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { label, combo } };
    }

    private void StepScale()
    {
        int i = Array.IndexOf(ScaleSteps, _scale);
        SetScale(ScaleSteps[(i + 1) % ScaleSteps.Length]);
    }

    /// <summary>배율 단추 우클릭 목록: 맞춤 · 1× · 2× · 4×(지금 배율에 라디오 점).</summary>
    private List<Control> ScaleMenuItems()
    {
        var items = new List<Control>(ScaleSteps.Length);
        foreach (int scale in ScaleSteps)
        {
            var item = new MenuItem
            {
                Header = new TextBlock { Text = ScaleLabel(scale), HorizontalAlignment = HorizontalAlignment.Left },
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = scale == _scale,
            };
            item.Click += (_, _) => SetScale(scale);
            items.Add(item);
        }
        return items;
    }

    internal static string ScaleLabel(int scale) => scale switch
    {
        0 => UiStrings.S_PreviewPanel_SetScale_EBF1B9D1AA,
        ManualScale => UiStrings.Preview_ScaleManual,
        _ => $"{scale}×",
    };

    /// <summary>배율을 정한다: 맞춤·배수면 휠·끌기로 바꾼 보기를 버리고 가운데로, 수동이면 그 보기 그대로.</summary>
    private void SetScale(int scale)
    {
        _scale = scale;
        _scaleButton.Content = ScaleLabel(scale);
        if (scale != ManualScale) _view.ResetZoom();
        Redraw();
    }

    /// <summary>배율 설정값(0 = 맞춤 — 수동은 맞춤으로 남김).</summary>
    public int ZoomSetting
    {
        get => Math.Max(0, _scale);
        set => SetScale(value is 1 or 2 or 4 ? value : 0);
    }

    /// <summary>미리보기 FPS(0 = 프레임 길이).</summary>
    public int FpsSetting
    {
        get => (int)_fps.NumValue();
        set => _fps.Value = Math.Clamp(value, 0, 60);
    }

    /// <summary>배경 설정값("checker" 또는 #RRGGBB).</summary>
    public string BackgroundSetting
    {
        get => _bgColor is { } c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : "checker";
        set
        {
            if (value != "checker" && Color32.TryParseHex(value, out var c))
            {
                _customColor = c.ToColor();
                int idx = Array.FindIndex(PresetColors, p => p == _customColor);
                SetBackground(idx >= 0 ? idx : Backgrounds.Length - 1, pickCustom: false);
            }
            else SetBackground(0, pickCustom: false);
        }
    }

    /// <summary>재생 설정의 반복 방식(기본 = 계속 반복).</summary>
    internal enum PreviewLoop { Forever, Once, Count }

    /// <summary>반복 방식 설정값("forever" · "once" · "count").</summary>
    public string LoopSetting
    {
        get => _loopMode switch { PreviewLoop.Once => "once", PreviewLoop.Count => "count", _ => "forever" };
        set => _loopMode = value switch { "once" => PreviewLoop.Once, "count" => PreviewLoop.Count, _ => PreviewLoop.Forever };
    }

    /// <summary>"정한 횟수만큼"일 때 도는 횟수(2~99).</summary>
    public int LoopCountSetting
    {
        get => _loopCount;
        set => _loopCount = Math.Clamp(value, 2, 99);
    }

    /// <summary>바퀴 사이에 끝 프레임을 더 보여 주는 시간(ms, 0~10000).</summary>
    public int LoopPauseSetting
    {
        get => _loopPauseMs;
        set => _loopPauseMs = Math.Clamp(value, 0, MaxLoopPauseMs);
    }

    /// <summary>재생 단추 옆 아래 화살표: 재생 설정 풍선(바꾸면 바로 적용 — 재생 중이면 다음 바퀴부터).</summary>
    private void ShowLoopSettings(Control anchor)
        => PopupMenus.Show(anchor, new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = LoopSettings() });

    private Control LoopSettings() => LoopSettingsPanel(_loopMode, _loopCount, _loopPauseMs, m => _loopMode = m, c => _loopCount = c, p => _loopPauseMs = p);

    /// <summary>재생 설정 풍선 내용(반복 방식·횟수, 끝에서 쉬기) — 그리기·애니메이션 미리보기가 함께 씀. 바꾸면 바로 알림.</summary>
    internal static Control LoopSettingsPanel(PreviewLoop mode, int loops, int pauseMs, Action<PreviewLoop> setMode, Action<int> setCount, Action<int> setPause)
    {
        var current = mode;
        var count = Ui.Num(2, 99, loops, 54);
        var pause = Ui.Num(0, MaxLoopPauseMs, pauseMs, 72, increment: 100);
        void Sync()
        {
            count.IsEnabled = current == PreviewLoop.Count;
            pause.IsEnabled = current != PreviewLoop.Once;
        }
        RadioButton Mode(string text, PreviewLoop value)
        {
            var radio = new RadioButton { Content = text, GroupName = "preview-loop", IsChecked = current == value, Foreground = AppTheme.TextBrush };
            radio.IsCheckedChanged += (_, _) =>
            {
                if (radio.IsChecked != true) return;
                current = value;
                setMode(value);
                Sync();
            };
            return radio;
        }
        count.ValueChanged += (_, _) => setCount(Math.Clamp((int)count.NumValue(), 2, 99));
        pause.ValueChanged += (_, _) => setPause(Math.Clamp((int)pause.NumValue(), 0, MaxLoopPauseMs));
        var repeat = Ui.Group(UiStrings.Preview_Loop_Repeat, Ui.Stack(
            Mode(UiStrings.Preview_Loop_Forever, PreviewLoop.Forever),
            Ui.Row(Mode(UiStrings.Preview_Loop_Once, PreviewLoop.Once), Ui.InfoBadge(UiStrings.Preview_Loop_OnceTip)),
            Ui.Row(Mode(UiStrings.Preview_Loop_Count, PreviewLoop.Count), count, Ui.Label(UiStrings.Preview_Loop_Times))));
        var end = Ui.Group(UiStrings.Preview_Loop_End,
            Ui.Row(Ui.Label(UiStrings.Preview_Loop_Pause), pause, Ui.Label("ms"), Ui.InfoBadge(UiStrings.Preview_Loop_PauseTip)));
        Sync();
        return new StackPanel { MinWidth = 220, Children = { repeat, end } };
    }

    /// <summary>배경 목록 항목 <paramref name="i"/>(마지막 = 지금 사용자 색).</summary>
    private BackgroundOption BackgroundAt(int i) => BackgroundAt(i, _customColor);

    /// <summary>배경 목록 항목 <paramref name="i"/>(마지막 = <paramref name="custom"/> 사용자 색).</summary>
    internal static BackgroundOption BackgroundAt(int i, Color custom) => new(Backgrounds[i], i == Backgrounds.Length - 1 ? custom : PresetColors[i]);

    /// <summary>배경을 <paramref name="i"/>번으로 바꾼다. 사용자 색을 목록에서 고르면(<paramref name="pickCustom"/>) 색 고르기 창을 먼저 연다(취소면 지금 사용자 색).</summary>
    private void SetBackground(int i, bool pickCustom)
    {
        int last = Backgrounds.Length - 1;
        if (i == last && pickCustom && Ui.PickColor(this, _customColor.ToColor32()) is { } picked) _customColor = picked.ToColor();
        _backgroundIndex = i;
        _bgColor = i == last ? _customColor : PresetColors[i];
        _background.Content = Swatch(BackgroundAt(i));
        Redraw();
    }

    /// <summary>배경 목록(견본 + 이름, 지금 배경에 라디오 점)을 <paramref name="anchor"/> 아래에 연다 — 배경 단추 옆 아래 화살표.</summary>
    private void ShowBackgroundMenu(Control anchor) => PopupMenus.Show(anchor, BackgroundMenuItems(), PlacementMode.BottomEdgeAlignedRight);

    private List<Control> BackgroundMenuItems()
    {
        var items = new List<Control>(Backgrounds.Length);
        for (int i = 0; i < Backgrounds.Length; i++)
        {
            int index = i;
            var item = new MenuItem { Header = SwatchRow(BackgroundAt(i)), ToggleType = MenuItemToggleType.Radio, IsChecked = i == _backgroundIndex };
            item.Click += (_, _) => SetBackground(index, pickCustom: true);
            items.Add(item);
        }
        return items;
    }

    /// <summary>둥근 색 견본 + 이름(배경 목록 항목).</summary>
    internal static Control SwatchRow(BackgroundOption? o) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children = { Swatch(o), new TextBlock { Text = o?.Name ?? "", VerticalAlignment = VerticalAlignment.Center } },
    };

    internal static Control Swatch(BackgroundOption? o)
    {
        return new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(4),
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new SwatchFill(o?.Color),
        };
    }

    /// <summary>견본 안쪽: 색이 없으면 체커.</summary>
    private sealed class SwatchFill(Color? color) : Control
    {
        public override void Render(DrawingContext g)
        {
            var r = new Rect(Bounds.Size);
            if (color is { } c) g.FillRectangle(new SolidColorBrush(c), r);
            else AppTheme.DrawChecker(g, r, 4);
        }
    }

    // ───────────── 우클릭 메뉴 ─────────────

    /// <summary>그림 우클릭 메뉴: 연 순간 보이던 프레임(재생 중이어도)을 대상으로 한다. 문서가 없으면 모두 끔.</summary>
    private IEnumerable<object> ViewMenu()
    {
        bool has = _ctx.HasProject && _ctx.FrameCount > 0;
        int frame = has ? Math.Clamp(ShownFrame, 0, _ctx.FrameCount - 1) : 0;
        var resize = Item(CanvasResizeText, VectorIcon.Maximize2, () => CanvasResizeRequested?.Invoke(this, EventArgs.Empty), has);
        resize.Icon = MainForm.IconImage(Icons.CanvasSize, 16);
        return
        [
            Item(UiStrings.Preview_Menu_CopyImage, VectorIcon.Copy, () => CopyFrame(frame, 1), has),
            Item(UiStrings.Preview_Menu_CopyEnlarged, VectorIcon.Maximize2, () => CopyFrame(frame, EnlargedCopyScale), has),
            new Separator(),
            Item(UiStrings.Preview_Menu_SaveFrame, VectorIcon.ImageDown, () => SaveFrame(frame), has),
            Item(UiStrings.Preview_Menu_SaveGif, VectorIcon.Film, () => GifExportRequested?.Invoke(this, EventArgs.Empty), has),
            new Separator(),
            resize,
        ];
    }

    private static MenuItem Item(string text, VectorIcon icon, Action action, bool enabled)
    {
        var item = new MenuItem { Header = text, Icon = Ui.Icon(icon, 14), IsEnabled = enabled };
        // 메뉴가 닫힌 뒤에 한다(파일 대화상자가 메뉴 위에 뜨지 않게).
        item.Click += (_, _) => Dispatcher.UIThread.Post(action);
        return item;
    }

    /// <summary>
    /// 미리보기가 그리는 그대로의 프레임 그림(보이는 레이어·효과·지금 스킨, 투명 유지, 미리보기 배경 없음)을
    /// <paramref name="scale"/>배 최근접 확대한 새 그림. 프레임이 없으면 null.
    /// </summary>
    private PixelImage? FrameImage(int frame, int scale)
    {
        if (_ctx.FrameImage(frame) is not { } img) return null;
        return scale > 1 ? ImageTransform.ScaleNearest(img, img.Width * scale, img.Height * scale) : img.Clone();
    }

    private void CopyFrame(int frame, int scale)
    {
        if (FrameImage(frame, scale) is not { } img) return;
        CopyRequested?.Invoke(this, img);
        Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.Preview_Copied, frame + 1, img.Width, img.Height));
    }

    /// <summary>"프레임 저장…": 기본 이름 <c>{문서}_{프레임 번호}.png</c>(번호는 미리보기 표시처럼 1부터), 1×.</summary>
    private void SaveFrame(int frame)
    {
        if (_ctx.Project is not { } p) return;
        var name = p.Path is { } pp ? Path.GetFileNameWithoutExtension(pp) : ProjectExport.CleanFileName(p.DisplayName);
        var path = Ui.SaveFile(this, UiStrings.Preview_SaveFrame_Title, p.Path is { } dir ? Path.GetDirectoryName(dir) : null,
            $"{name}_{frame + 1}.png", ".png", new FileFilter(UiStrings.Preview_PngFilter, "*.png"));
        if (path is null) return;
        SaveFrameTo(frame, path);
    }

    /// <summary>프레임 그림을 <paramref name="path"/>에 PNG(1×)로 쓴다. 실패하면 알린다.</summary>
    private void SaveFrameTo(int frame, string path)
    {
        if (FrameImage(frame, 1) is not { } img) return;
        try
        {
            PngIO.Save(img, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Ui.Error(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.Preview_SaveFailed, ex.Message), UiStrings.Preview_SaveFrame_Title);
            return;
        }
        Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.Preview_Saved, Path.GetFileName(path), img.Width, img.Height));
        FileSaved?.Invoke(this, path);
    }

    // ───────────── 재생 ─────────────

    public bool IsPlaying => _timer.IsEnabled;

    /// <summary>재생 중 보이는 프레임(멈춰 있으면 현재 프레임).</summary>
    public int ShownFrame => IsPlaying && _orderIndex < _order.Count ? _order[_orderIndex] : _ctx.CurrentFrame;

    public void TogglePlay()
    {
        if (IsPlaying) Stop();
        else Play();
    }

    public void Play()
    {
        if (!_ctx.HasProject || _ctx.FrameCount == 0) return;
        _order = _ctx.PlaybackOrder();
        if (_order.Count == 0) return;
        // 한 번만·횟수 재생은 처음부터 한 바퀴를 센다. 계속 반복이면 지금 프레임부터.
        int at = _loopMode == PreviewLoop.Forever ? _order.IndexOf(_ctx.CurrentFrame) : 0;
        _orderIndex = at < 0 ? 0 : at;
        _elapsedInFrame = 0;
        _loopsDone = 0;
        _clock.Restart();
        _timer.Start();
        ((IconView)_play.Content!).Icon = VectorIcon.Pause;
        PlayingFrameChanged?.Invoke(this, ShownFrame);
        Redraw();
    }

    public void Stop()
    {
        if (!_timer.IsEnabled) return;
        _timer.Stop();
        ((IconView)_play.Content!).Icon = VectorIcon.Play;
        PlayingFrameChanged?.Invoke(this, -1);
        Redraw();
    }

    /// <summary>재생 중이면 재생 순서(태그 범위)를 지금 상태로 다시 정한다.</summary>
    private void RefreshOrder()
    {
        if (!IsPlaying || !_ctx.HasProject) return;
        var order = _ctx.PlaybackOrder();
        if (order.Count == 0) { Stop(); return; }
        if (order.SequenceEqual(_order)) return;
        int shown = ShownFrame;
        _order = order;
        int at = order.IndexOf(shown);
        _orderIndex = at < 0 ? 0 : at;
        _elapsedInFrame = 0;
    }

    private int FrameMs(int frame)
    {
        decimal fps = _fps.NumValue();
        return fps > 0 ? (int)Math.Round(1000 / (double)fps) : _ctx.FrameDuration(frame);
    }

    /// <summary>이번 바퀴가 끝나면 처음으로 돌아가는지(한 번만 재생하는 태그, 재생 설정의 한 번만·횟수를 다 돈 경우는 멈춤).</summary>
    private bool LoopsAgain => _ctx.PlaybackLoops && _loopMode switch
    {
        PreviewLoop.Once => false,
        PreviewLoop.Count => _loopsDone + 1 < _loopCount,
        _ => true,
    };

    /// <summary>재생 순서 <paramref name="index"/>번을 보이는 시간: 프레임 길이, 바퀴 끝 프레임이고 다시 돌면 쉬는 시간을 더함.</summary>
    private double ShowMs(int index)
        => FrameMs(_order[index]) + (index == _order.Count - 1 && LoopsAgain ? _loopPauseMs : 0);

    private void Tick()
    {
        if (!_ctx.HasProject || _order.Count == 0) { Stop(); return; }
        _elapsedInFrame += _clock.Elapsed.TotalMilliseconds;
        _clock.Restart();
        bool changed = false, waiting = false;
        int guard = 0;
        while (_elapsedInFrame >= ShowMs(_orderIndex) && guard++ < 1000)
        {
            bool wrap = _orderIndex + 1 >= _order.Count;
            int next = !wrap ? _orderIndex + 1 : LoopsAgain ? 0 : -1;
            if (next < 0) { Stop(); return; }
            // 다음 프레임 합성이 아직이면(작업 스레드에서 계산 중) 지금 프레임을 그대로 두고 기다린다 — 회색 프레임을 끼우지 않는다.
            if (_ctx.FrameView(_order[next], RenderPriority.Current).Pending)
            {
                _elapsedInFrame = ShowMs(_orderIndex);
                _waitFrame = _order[next];
                waiting = true;
                break;
            }
            _elapsedInFrame -= ShowMs(_orderIndex);
            if (wrap) _loopsDone++;
            _orderIndex = next;
            changed = true;
        }
        // 곧 보일 프레임을 미리 계산해 둔다
        for (int k = 1; k <= 2 && _order.Count > 1; k++) _ctx.FrameView(_order[(_orderIndex + k) % _order.Count], RenderPriority.Soon);
        if (waiting != _waiting)
        {
            _waiting = waiting;
            Redraw();
        }
        else if (waiting) Redraw(); // 로딩 아이콘이 돈다
        if (!changed) return;
        PlayingFrameChanged?.Invoke(this, ShownFrame);
        Redraw();
    }

    /// <summary>재생 중 다음 프레임 합성을 기다리는 중인지와 그 프레임.</summary>
    private bool _waiting;
    private int _waitFrame;
    /// <summary>멈춰 있을 때 로딩 아이콘을 돌리려고 다시 그리는 타이머.</summary>
    private readonly DispatcherTimer _busyTimer = new() { Interval = RenderOverlay.FrameInterval };

    /// <summary>열린 크게 보기 창(없으면 null).</summary>
    private ZoomWindow? _zoom;
    /// <summary>미리보기 탭에 둔 그림(처음 쓸 때 만듦).</summary>
    private View? _tabView;

    /// <summary>
    /// 미리보기 탭의 그림: 크게 보기 창과 같다(맞춤으로 시작, 휠 = 포인터 자리 기준 확대·축소, 끌기 = 옮기기, 두 번 누르기 = 다시 맞춤, 우클릭 = 미리보기 메뉴).
    /// 하나만 만들어 두고 메인 창이 미리보기 탭을 보이는 칸에 옮겨 단다.
    /// </summary>
    public Control TabView
    {
        get
        {
            if (_tabView is null)
            {
                _tabView = new View(this, fit: true);
                PopupMenus.Attach(_tabView, ViewMenu);
            }
            return _tabView;
        }
    }

    /// <summary>미리보기 그림을 다시 그린다(크게 보기 창·미리보기 탭이 있으면 그쪽도).</summary>
    private void Redraw()
    {
        _view.InvalidateVisual();
        _zoom?.Redraw();
        _tabView?.InvalidateVisual();
    }

    /// <summary>크게 보기 창을 닫는다(미리보기 탭을 열 때 — 큰 미리보기는 하나만).</summary>
    public void CloseZoom() => _zoom?.Close();

    /// <summary>제목 줄 오른쪽 끝의 납작한 아이콘 단추(마우스를 올리면 밝게).</summary>
    internal static Border HeaderIconButton(VectorIcon icon, string tip, Action onClick)
    {
        var ink = new IconView(icon, AppTheme.DimTextBrush) { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border
        {
            Width = 22,
            Height = 20,
            Margin = new Thickness(0, 0, 3, 0),
            CornerRadius = new CornerRadius(3),
            Background = Brushes.Transparent,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = ink,
        };
        ToolTip.SetTip(b, tip);
        b.PointerEntered += (_, _) => { b.Background = AppTheme.HoverBrush; ink.Foreground = AppTheme.TextBrush; };
        b.PointerExited += (_, _) => { b.Background = Brushes.Transparent; ink.Foreground = AppTheme.DimTextBrush; };
        b.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            onClick();
        };
        return b;
    }

    /// <summary>크게 보기 창을 연다(이미 열려 있으면 앞으로). 문서가 없으면 열지 않는다.</summary>
    private void OpenZoom()
    {
        if (!_ctx.HasProject) return;
        if (_zoom is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var w = new ZoomWindow(this);
        _zoom = w;
        w.Closed += (_, _) => { if (ReferenceEquals(_zoom, w)) _zoom = null; };
        if ((Ui.MainWindow ?? Ui.Owner(this)) is { } main) w.Show(main);
        else w.Show();
    }

    /// <summary>
    /// 크게 보기: 미리보기와 같은 그림(재생·배경·스킨·우클릭 메뉴 그대로)을 창 크기에 맞는 가장 큰 정수 배율로 보이는 창.
    /// 휠 = 포인터 자리를 기준으로 확대·축소(정수 배율 1~64×), 끌기 = 옮기기, 두 번 누르기·0 = 다시 창에 맞춤.
    /// 크기를 바꿀 수 있고(앱을 켜 둔 동안 마지막 크기 기억), Space = 재생/멈춤, Esc = 닫기.
    /// </summary>
    private sealed class ZoomWindow : Window
    {
        private static Avalonia.Size s_size = new(640, 640);
        private readonly PreviewPanel _owner;
        private readonly View _view;

        public ZoomWindow(PreviewPanel owner)
        {
            _owner = owner;
            Title = UiStrings.Preview_ZoomTitle;
            ShowInTaskbar = false;
            Width = s_size.Width;
            Height = s_size.Height;
            MinWidth = 160;
            MinHeight = 160;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = AppTheme.PanelBrush;
            // 대상 도움말(F1): 창 = "크게 보기와 미리보기 탭" 그림, 그림 = 휠 확대·끌기 설명 문단
            this.HelpAt("screen-preview", shot: "screen-preview-large");
            _view = new View(owner, fit: true).HelpAt("screen-preview", anchor: "In the enlarged window and the preview tab");
            PopupMenus.Attach(_view, owner.ViewMenu);
            Content = _view;
            Closing += (_, _) => s_size = ClientSize;
            // Space·Esc를 받도록 창 자신에 키보드 초점(그림은 초점을 받지 않음)
            Focusable = true;
            Activated += (_, _) => Focus();
        }

        public void Redraw() => _view.InvalidateVisual();

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Space) _owner.TogglePlay();
            else if (e.Key is Key.D0 or Key.NumPad0) _view.ResetZoom();
            else return;
            e.Handled = true;
        }
    }

    /// <summary>
    /// 미리보기를 그리는 영역. <c>fit</c>이면 배율 설정과 관계없이 맞춤으로 시작하고 휠 확대·끌어 옮기기를 받는다(크게 보기 창).
    /// 영역 밖으로 그리지 않는다(<see cref="Visual.ClipToBounds"/>) — 배율을 키워 그림이 영역보다 커지면 아래 재생·배율·배경 단추 위로 넘쳐 그려지고,
    /// 넘친 그림이 그 단추들의 누르기를 가로채 크게 보기 창이 열렸다.
    /// </summary>
    private sealed class View : Control
    {
        private const int MaxZoom = 64;
        private readonly PreviewPanel _owner;
        private readonly bool _fit;
        /// <summary>크게 보기 창의 배율(0 = 창에 맞춤)과 가운데에서 옮긴 만큼(화면 px).</summary>
        private double _zoom;
        private Vector _pan;
        /// <summary>마지막으로 그린 그림 자리(휠 확대 기준).</summary>
        private Rect _shown;
        private Avalonia.Point? _drag;

        public View(PreviewPanel owner, bool fit = false)
        {
            _owner = owner;
            _fit = fit;
            ClipToBounds = true;
            AddHandler(ContextRequestedEvent, SkipMenuAfterDrag, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }

        /// <summary>창에 맞춤으로 되돌린다.</summary>
        public void ResetZoom()
        {
            _zoom = 0;
            _pan = default;
            InvalidateVisual();
        }

        /// <summary>마지막 누르기가 끌기였는지(놓을 때 누르기 동작 — 크게 보기 창·우클릭 메뉴 — 을 하지 않음).</summary>
        public bool Dragged { get; private set; }

        /// <summary>끌기로 보는 거리(이만큼 움직여야 옮기기 — 그보다 짧으면 누르기).</summary>
        private const double DragSlop = 3;
        private Avalonia.Point _pressAt;

        /// <summary>보이는 그림 비트맵(없으면 null).</summary>
        private Avalonia.Media.Imaging.Bitmap? Shown()
            => _owner._ctx.FrameView(Math.Clamp(_owner.ShownFrame, 0, Math.Max(0, _owner._ctx.FrameCount - 1))).Bitmap;

        /// <summary>휠·끌기로 보기를 바꾸기 시작: 미리보기 칸이면 배율을 '수동'으로(크게 보기 창·탭은 늘 받음).</summary>
        private void BeginManual()
        {
            if (!_fit && _owner._scale != ManualScale) _owner.SetScale(ManualScale);
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            if (e.Delta.Y == 0 || _shown.Width <= 0 || Shown() is not { } bmp) return;
            double current = _zoom > 0 ? _zoom : _shown.Width / bmp.PixelSize.Width;
            double next = ImageUtil.ZoomWheelStep(current, e.Delta.Y > 0, MaxZoom);
            e.Handled = true;
            if (next == current) return;
            // 포인터 아래 그림 자리가 그대로 있도록 옮긴다
            var p = e.GetPosition(this);
            double u = (p.X - _shown.X) / current, v = (p.Y - _shown.Y) / current;
            var area = Area(new Rect(Bounds.Size));
            double w = bmp.PixelSize.Width * next, h = bmp.PixelSize.Height * next;
            var centered = new Avalonia.Point(Math.Floor(area.X + (area.Width - w) / 2), Math.Floor(area.Y + (area.Height - h) / 2));
            BeginManual();
            _pan = new Vector(Math.Round(p.X - u * next - centered.X), Math.Round(p.Y - v * next - centered.Y));
            _zoom = next;
            InvalidateVisual();
        }

        /// <summary>왼쪽·오른쪽·가운데 어느 단추로 끌어도 옮긴다. 크게 보기 창·탭에서 왼쪽 두 번 누르기 = 다시 맞춤.</summary>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var props = e.GetCurrentPoint(this).Properties;
            if (!props.IsLeftButtonPressed && !props.IsRightButtonPressed && !props.IsMiddleButtonPressed) return;
            if (_fit && props.IsLeftButtonPressed && e.ClickCount == 2)
            {
                ResetZoom();
                e.Handled = true;
                return;
            }
            Dragged = false;
            _pressAt = e.GetPosition(this);
            _drag = _pressAt;
            e.Pointer.Capture(this);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (_drag is not { } from) return;
            var p = e.GetPosition(this);
            if (!Dragged)
            {
                if (Math.Abs(p.X - _pressAt.X) < DragSlop && Math.Abs(p.Y - _pressAt.Y) < DragSlop) return;
                Dragged = true;
            }
            if (_zoom == 0)
            {
                // 맞춤·배수 상태에서 끌면 지금 배율로 고정해 옮긴다
                if (Shown() is not { } bmp || _shown.Width <= 0) return;
                _zoom = Math.Max(0.05, _shown.Width / bmp.PixelSize.Width);
            }
            BeginManual();
            _pan += p - from;
            _drag = p;
            InvalidateVisual();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (_drag is null) return;
            _drag = null;
            e.Pointer.Capture(null);
        }

        /// <summary>오른쪽 단추로 끌었으면 놓을 때 메뉴를 열지 않는다(우클릭 메뉴는 PopupMenus.Attach가 이 뒤에 받음).</summary>
        private void SkipMenuAfterDrag(object? sender, ContextRequestedEventArgs e)
        {
            if (Dragged) e.Handled = true;
        }

        /// <summary>그림을 놓는 자리(아래 프레임 글자 줄을 뺀 영역).</summary>
        private static Rect Area(Rect bounds) => new(4, 4, Math.Max(0, bounds.Width - 8), Math.Max(0, bounds.Height - 24));

        public override void Render(DrawingContext g)
        {
            var ctx = _owner._ctx;
            var bounds = new Rect(Bounds.Size);
            if (_owner._bgColor is { } bg) g.FillRectangle(AppTheme.Brush(bg), bounds);
            else
            {
                g.FillRectangle(AppTheme.InputBrush, bounds);
                AppTheme.DrawChecker(g, bounds, 8);
            }
            if (!ctx.HasProject) return;
            var area = Area(bounds);
            int frame = Math.Clamp(_owner.ShownFrame, 0, Math.Max(0, ctx.FrameCount - 1));
            var view = ctx.FrameView(frame);
            if (view.Bitmap is not { } bmp) return;
            var src = new Rectangle(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height);
            Rect shown;
            if (_zoom > 0 && (_fit || _owner._scale == ManualScale))
            {
                // 휠로 고른 배율(크게 보기 창·탭, 미리보기 칸의 수동): 가운데 + 옮긴 만큼
                double w = src.Width * _zoom, h = src.Height * _zoom;
                shown = new Rect(Math.Floor(area.X + (area.Width - w) / 2) + _pan.X, Math.Floor(area.Y + (area.Height - h) / 2) + _pan.Y, w, h);
                using (ImageUtil.Pixelated(g))
                    g.DrawImage(bmp, new Rect(0, 0, src.Width, src.Height), shown);
            }
            else shown = ImageUtil.DrawFitted(g, bmp, src, area, _fit ? 0 : _owner._scale);
            _shown = shown;
            // 재생 중 다음 프레임을 기다리거나, 보이는 프레임을 다시 계산하는 중이면 로딩 아이콘(그림은 이전 것 그대로)
            var wait = _owner._waiting && _owner._waitFrame < ctx.FrameCount ? ctx.FrameView(_owner._waitFrame) : view;
            if (wait.Overlay) RenderOverlay.DrawBusy(g, shown.Intersect(bounds), wait.Progress);
            // 멈춰 있을 때도 로딩 아이콘이 돌도록(재생 중에는 재생 타이머가 다시 그린다)
            bool spin = wait.Overlay && !_owner.IsPlaying;
            if (spin != _owner._busyTimer.IsEnabled)
            {
                if (spin) _owner._busyTimer.Start();
                else _owner._busyTimer.Stop();
            }
            var tag = ctx.ActiveTag;
            string caption = $"{frame + 1}/{ctx.FrameCount} · {ctx.FrameDuration(frame)}ms" + (tag is null ? "" : $" · {tag.Name}")
                             + (_fit && src.Width > 0 ? $" · {Math.Round(shown.Width / src.Width, 2)}×" : "");
            var textBrush = _owner._bgColor is { } c && Lightness(c) > 0.6 ? Brushes.Black : Brushes.White;
            AppTheme.DrawTextIn(g, caption, new Rect(4, bounds.Height - 18, Math.Max(1, bounds.Width - 8), 16), textBrush, AppTheme.SmallFontSize);
        }

        /// <summary>HSL 밝기(System.Drawing.Color.GetBrightness와 같은 값).</summary>
        private static double Lightness(Color c) => (Math.Max(c.R, Math.Max(c.G, c.B)) + Math.Min(c.R, Math.Min(c.G, c.B))) / 510.0;
    }
}
