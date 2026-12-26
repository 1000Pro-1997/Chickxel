using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>고친 뒤 다시 맞출 화면 조각.</summary>
[Flags]
internal enum VfxRefresh
{
    None = 0,
    /// <summary>방출기 목록(이름·켜짐·차례).</summary>
    Emitters = 1,
    /// <summary>오른쪽 설정 칸 전체(방출기 이름이 바뀌어 하위 방출 목록이 달라짐 등).</summary>
    Panel = 2,
    /// <summary>VFX 목록의 이름.</summary>
    Name = 4,
}

/// <summary>
/// VFX 작업 화면 탭(게임 엔진 파티클 효과 만들기): 왼쪽 위 = VFX 목록(내 것·받은 것 — 새로 만들기·복제·이름 바꾸기·가져오기·올리기·삭제),
/// 왼쪽 아래 = 지금 VFX의 방출기 목록(더하기·복제·삭제·켜고 끄기·차례·이름), 가운데 = 실시간 미리보기(<see cref="VfxPreview"/>)와 재생 줄,
/// 오른쪽 = 효과 설정과 고른 방출기 설정(<see cref="VfxSettingsPanel"/>). 고치면 곧바로 미리보기에 보이고(시뮬레이션은 멈추지 않음),
/// 잠시 뒤 저절로 내 에셋에 저장한다(<see cref="AssetStore.SaveVfx"/> — 받은 VFX는 처음 고칠 때 내 사본을 만들어 고침).
/// 실행 취소는 VFX JSON 스냅숏(<see cref="VfxJson"/>, 그림은 바뀌지 않는 객체라 참조만)으로, 탭이 보일 때 Ctrl+Z·Ctrl+Y.
/// AI 도구가 쓰는 자리: <see cref="Current"/>·<see cref="ApplyFromAi"/>(실행 취소 한 단계)·<see cref="PreviewStrip"/>.
/// </summary>
internal sealed partial class VfxWorkspace : DialogBase, IWorkspaceUndo
{
    private const int MaxUndo = 100;
    /// <summary>같은 칸을 이만큼 안에 다시 고치면 실행 취소 한 단계로 합친다(숫자 끌기·곡선 끌기).</summary>
    private static readonly TimeSpan CoalesceWindow = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan AutoSaveDelay = TimeSpan.FromSeconds(1);

    private readonly MainForm _main;
    private readonly EditorContext _ctx;
    private readonly AppSettings _settings;
    private readonly VfxPreview _preview = new();
    private readonly VfxSettingsPanel _panel;
    private readonly UiDebouncer _autosave;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, Margin = new Thickness(4, 2) };
    private readonly TextBlock _readout = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) };
    private readonly List<Snapshot> _undo = [], _redo = [];
    private readonly Action _onAssetsChanged;
    private string? _lastKey;
    private DateTime _lastEdit;
    private bool _dirty, _shutDown;
    /// <summary>연 VFX가 남의 것(받은 것)이라 처음 고칠 때 내 사본을 만들어야 하는지.</summary>
    private bool _received;
    /// <summary>파티클 수·시간 글을 마지막으로 바꾼 때(<see cref="Environment.TickCount64"/> ms).</summary>
    private long _readoutAt;

    /// <summary>실행 취소 스냅숏: 그림 뺀 JSON과 그때의 그림 목록(그림 객체는 넣은 뒤 고치지 않음), 고른 방출기.</summary>
    private sealed record Snapshot(string Json, VfxTexture[] Textures, int Emitter);

    /// <summary>지금 고치는 효과(같은 객체를 고친다 — 실행 취소·다른 VFX 열기·AI 적용 때만 바뀜).</summary>
    public VfxEffect Current { get; private set; } = NewEffect(UiStrings.Vfx_DefaultName);

    /// <summary>고치는 내 VFX 에셋 ID(아직 저장하지 않은 새 것·받은 것이면 null).</summary>
    internal string? AssetId { get; private set; }

    /// <summary>목록에서 고른 채로 둘 에셋 ID(받은 것을 열었으면 그것).</summary>
    private string? _shownId;

    /// <summary>고른 방출기(없으면 null).</summary>
    internal VfxEmitter? SelectedEmitter => _emitterIndex >= 0 && _emitterIndex < Current.Emitters.Count ? Current.Emitters[_emitterIndex] : null;

    private int _emitterIndex;

    internal EditorContext Context => _ctx;

    internal Window DialogOwner => HostWindow;

    public VfxWorkspace(MainForm main, EditorContext ctx, AppSettings settings) : base(UiStrings.Vfx_Title)
    {
        _main = main;
        _ctx = ctx;
        _settings = settings;
        CloseOnly();
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 1500;
        Height = 880;
        MinWidth = 1100;
        MinHeight = 620;
        UseEdgeToEdgeLayout();
        this.HelpAt("vfx");
        _autosave = new UiDebouncer(AutoSaveDelay, () => SaveNow(quiet: true));
        _panel = new VfxSettingsPanel(this);

        var left = BuildLeft();
        var center = BuildCenter();
        var right = new ScrollViewer { Content = _panel, Background = AppTheme.PanelBrush, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var (inner, _, _) = EditorLayout.MakeColumnSplit(center, right, fixedFirst: false, 380);
        var (columns, _, _) = EditorLayout.MakeColumnSplit(left, inner, fixedFirst: true, 270);
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        root.Children.Add(columns);
        AddFooter(Ui.Button(VectorIcon.Upload, UiStrings.Vfx_Export, (_, _) => Dispatcher.UIThread.Post(Export)).Tip(UiStrings.Vfx_ExportTip), CancelButtonControl);
        BuildAi();

        AddRootHandler(KeyDownEvent, OnKey);
        _onAssetsChanged = () => Dispatcher.UIThread.Post(() => { if (!_shutDown) RefreshList(); });
        AppAssets.Changed += _onAssetsChanged;
        AppAssets.WarmLatest();
        OnScreenChanged += () =>
        {
            _preview.Active = IsOnScreen;
            if (IsOnScreen && _reference.IsChecked == true) UpdateReference();
        };
        _preview.Stepped += UpdateReadout;
        Closing += (_, _) => SaveNow(quiet: true);
        Closed += (_, _) => Shutdown();

        var last = settings.VfxLastAsset is { } id ? AppAssets.Catalog.Find(id) : null;
        last ??= VfxEntries().FirstOrDefault();
        if (last is not null && EffectOf(last) is not null) OpenEntry(last);
        else StartNew(save: false);
    }

    /// <summary>새 효과: 위로 흩어지는 불꽃 방출기 하나(바로 움직임이 보이게).</summary>
    internal static VfxEffect NewEffect(string name) => new()
    {
        Name = name,
        Duration = 1,
        Loop = true,
        Emitters =
        [
            new VfxEmitter
            {
                Name = UiStrings.Vfx_DefaultEmitter,
                Rate = 24,
                Lifetime = new VfxRange(0.5, 0.9),
                Direction = 90,
                Spread = 25,
                Speed = new VfxRange(30, 60),
                GravityY = -40,
                Texture = "builtin:spark",
                StartColor = VfxGradient.Of(new(0, new Color32(255, 230, 120)), new(1, new Color32(255, 140, 60))),
                ColorOverLife = VfxGradient.Of(new(0, Color32.White), new(0.7, Color32.White), new(1, new Color32(255, 255, 255, 0))),
                SizeOverLife = VfxCurve.Line(1, 0.4),
                AlignToVelocity = true,
            },
        ],
    };

    /// <summary>에셋의 효과(VFX 에셋이 아니면 null).</summary>
    private static VfxEffect? EffectOf(AssetEntry entry) => (entry.Data as VfxAsset)?.Effect;

    // ───────────── 고치기·실행 취소 ─────────────

    /// <summary>
    /// 효과를 고친다: (같은 칸을 잇달아 고치는 중이 아니면) 실행 취소 스냅숏을 남기고, 받은 VFX면 내 사본으로 바꾸고, <paramref name="apply"/>를 한 뒤
    /// 화면 조각을 맞추고 자동 저장을 미룬다. <paramref name="key"/>가 같고 <see cref="CoalesceWindow"/> 안이면 한 단계로 합친다(null = 늘 새 단계).
    /// </summary>
    internal void Edit(string? key, Action apply, VfxRefresh refresh = VfxRefresh.None)
    {
        var now = DateTime.UtcNow;
        bool coalesce = key is not null && key == _lastKey && now - _lastEdit < CoalesceWindow;
        if (!coalesce)
        {
            Push(_undo, Take());
            _redo.Clear();
        }
        _lastKey = key;
        _lastEdit = now;
        if (EnsureOwned()) refresh |= VfxRefresh.Name;
        apply();
        AfterChange(refresh);
    }

    /// <summary>받은 VFX를 처음 고칠 때: 원본은 두고 "이름 사본"인 내 VFX로 바꾼다(다음 저장이 새 에셋을 만듦). 바꿨으면 true.</summary>
    private bool EnsureOwned()
    {
        if (!_received) return false;
        _received = false;
        AssetId = null;
        Current.Name = Trim(UiStrings.FormatVfx_CopyName(name: Current.Name));
        _panel.ShowName(Current.Name);
        ShowStatus(UiStrings.Vfx_CopiedNote);
        return true;
    }

    private static string Trim(string name) => name.Length > 64 ? name[..64] : name;

    private void AfterChange(VfxRefresh refresh)
    {
        _dirty = true;
        _autosave.Restart();
        if (refresh.HasFlag(VfxRefresh.Emitters)) RefreshEmitters();
        if (refresh.HasFlag(VfxRefresh.Panel)) _panel.Rebuild();
        if (refresh.HasFlag(VfxRefresh.Name)) RefreshList();
        _preview.GridStep = Current.PixelsPerUnit;
        if (!_preview.Playing) _preview.Redraw();
    }

    private Snapshot Take() => new(VfxJson.Serialize(Current, indented: false, includeTextures: false), [.. Current.Textures], _emitterIndex);

    private static void Push(List<Snapshot> stack, Snapshot s)
    {
        stack.Add(s);
        if (stack.Count > MaxUndo) stack.RemoveAt(0);
    }

    private void Restore(Snapshot s)
    {
        var warnings = new List<string>();
        var fx = VfxJson.Parse(s.Json, warnings, new VfxEffect { Textures = [.. s.Textures] });
        if (fx is null) return;
        Current = fx;
        _emitterIndex = Math.Clamp(s.Emitter, 0, Math.Max(0, fx.Emitters.Count - 1));
        _lastKey = null;
        _preview.SetEffect(fx, restart: false);
        ShowMotion();
        RefreshEmitters();
        _panel.Rebuild();
        AfterChange(VfxRefresh.Name);
    }

    public bool UndoStep()
    {
        if (_undo.Count == 0) return false;
        Push(_redo, Take());
        var s = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        Restore(s);
        return true;
    }

    public bool RedoStep()
    {
        if (_redo.Count == 0) return false;
        Push(_undo, Take());
        var s = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        Restore(s);
        return true;
    }

    // ───────────── AI 자리 ─────────────

    /// <summary>AI가 만든 효과로 바꾼다(실행 취소 한 단계, 값은 허용 범위로 맞춤). 받은 VFX면 내 사본으로.</summary>
    public void ApplyFromAi(VfxEffect fx)
    {
        Push(_undo, Take());
        _redo.Clear();
        _lastKey = null;
        EnsureOwned();
        var next = fx.Clone();
        VfxJson.Normalize(next, []);
        Current = next;
        _emitterIndex = Math.Clamp(_emitterIndex, 0, Math.Max(0, next.Emitters.Count - 1));
        _preview.SetEffect(next, restart: true);
        ShowMotion();
        RefreshEmitters();
        _panel.Rebuild();
        AfterChange(VfxRefresh.Name);
    }

    /// <summary>
    /// 지금 효과를 처음부터 한 바퀴(한 번 하는 효과는 끝날 때까지, 움직임이 있으면 적어도 그 한 바퀴, 10초까지) 돌려 고르게 떠 낸 그림 <paramref name="frames"/>장
    /// (스프라이트 시트 굽기와 같은 그림 — AI가 결과를 볼 때). 움직임은 <paramref name="motion"/>(null = 미리보기의 움직임), 빠르기·소품은 효과의 미리보기 값, 대상 그림은 미리보기의 것.
    /// </summary>
    public IReadOnlyList<PixelImage> PreviewStrip(int frames, VfxMotion? motion = null)
    {
        frames = Math.Clamp(frames, 1, 64);
        var path = motion ?? _preview.Motion;
        double seconds = StripSeconds(Current, path);
        var baked = VfxSheetBake.Bake(Current, StripOptions(path, seconds, frames / seconds));
        return baked.Frames.Take(frames).ToList();
    }

    /// <summary>미리보기 띠의 길이(초): 자동 길이와 움직임 한 바퀴(효과의 미리보기 빠르기로) 중 긴 것(10초까지).</summary>
    internal static double StripSeconds(VfxEffect fx, VfxMotion motion)
        => Math.Clamp(Math.Max(VfxSheetBake.AutoSeconds(fx), VfxMotionPath.Period(motion, fx.PreviewSpeed)), 0.05, VfxSheetBake.MaxAutoSeconds);

    /// <summary>
    /// 미리보기 띠 굽기 설정: 움직임 길(크기 = 미리보기 대상의 키, 빠르기·소품 = 효과의 미리보기 값)과 대상 그림(참고 그림, 없으면 마을 병아리 — 길대로 걷고 휘두르기면 소품을 듦).
    /// </summary>
    internal VfxBakeOptions StripOptions(VfxMotion motion, double seconds, double fps) => new()
    {
        Seconds = seconds,
        Fps = fps,
        Padding = 2,
        Path = motion,
        PathSize = _preview.MotionSize,
        Speed = Current.PreviewSpeed,
        Actor = _preview.ReferenceActor,
        Character = true,
        Prop = Current.PreviewProp,
    };

    /// <summary>
    /// 미리보기 움직임 = 효과의 <see cref="VfxEffect.PreviewMotion"/>(효과와 함께 저장·실행 취소 — 예시 효과는 권하는 움직임을 지님). 바꾸면 실행 취소 한 단계(AI 도구도 씀).
    /// </summary>
    internal VfxMotion PreviewMotion
    {
        get => Current.PreviewMotion;
        set
        {
            if (value != Current.PreviewMotion) Edit(null, () => Current.PreviewMotion = value);
            ShowMotion();
        }
    }

    /// <summary>미리보기 움직임의 빠르기(배) = 효과의 <see cref="VfxEffect.PreviewSpeed"/>. 잇달아 바꾸면 실행 취소 한 단계로 합침(AI 도구도 씀).</summary>
    internal double PreviewSpeed
    {
        get => Current.PreviewSpeed;
        set
        {
            value = VfxMotionPath.ClampSpeed(value);
            if (value != Current.PreviewSpeed) Edit("previewSpeed", () => Current.PreviewSpeed = value);
            ShowMotion();
        }
    }

    /// <summary>휘두르기 미리보기의 소품 = 효과의 <see cref="VfxEffect.PreviewProp"/>. 바꾸면 실행 취소 한 단계(AI 도구도 씀).</summary>
    internal VfxPreviewProp PreviewProp
    {
        get => Current.PreviewProp;
        set
        {
            if (value != Current.PreviewProp) Edit(null, () => Current.PreviewProp = value);
            ShowMotion();
        }
    }

    /// <summary>미리보기와 움직임·빠르기·소품 칸을 지금 효과의 값으로 맞춘다(효과를 열거나 되돌린 뒤). 소품 칸은 휘두르기에서만, 빠르기는 움직일 때만.</summary>
    private void ShowMotion()
    {
        _preview.Motion = Current.PreviewMotion;
        _preview.Speed = Current.PreviewSpeed;
        _preview.Prop = Current.PreviewProp;
        _showingMotion = true;
        _motion.SelectedIndex = (int)Current.PreviewMotion;
        _prop.SelectedIndex = (int)Current.PreviewProp;
        VfxFields.SetQuiet(_speed, Current.PreviewSpeed);
        _showingMotion = false;
        _prop.IsVisible = Current.PreviewMotion == VfxMotion.Swing;
        _speedRow.IsEnabled = Current.PreviewMotion != VfxMotion.None;
    }

    // ───────────── 저장 ─────────────

    /// <summary>
    /// 바뀐 것이 있으면 내 에셋으로 저장한다(허용 범위로 맞춘 사본 — 고치던 내 것이면 그 자리). 실패하면 알리고(<paramref name="quiet"/>여도 오류는 알림) false.
    /// </summary>
    internal bool SaveNow(bool quiet)
    {
        _autosave.Cancel();
        if (!_dirty || _shutDown) return true;
        var copy = Current.Clone();
        VfxJson.Normalize(copy, []);
        AssetEntry? saved = null;
        if (!AppAssets.Try(DialogOwner, () => saved = AppAssets.Store.SaveVfx(AssetId, copy), UiStrings.Assets_ActionError)) return false;
        _dirty = false;
        AssetId = saved!.Id;
        _shownId = saved.Id;
        _settings.VfxLastAsset = saved.Id;
        if (!quiet) ShowStatus(UiStrings.FormatVfx_Saved(name: copy.Name));
        return true;
    }

    private void ShowStatus(string text) => _status.Text = text;

    private void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        _preview.Active = false;
        AppAssets.Changed -= _onAssetsChanged;
        _autosave.Cancel();
    }

    // ───────────── 가운데: 미리보기 ─────────────

    private ToggleButton _reference = null!;
    private NumericUpDown _referenceX = null!, _referenceY = null!;
    private Button _play = null!;
    private ComboBox _motion = null!, _prop = null!;
    private NumericUpDown _speed = null!;
    private Control _speedRow = null!;
    private bool _showingMotion;

    private Control BuildCenter()
    {
        _play = Ui.IconButton(VectorIcon.Pause, UiStrings.Vfx_PauseTip, (_, _) => TogglePlay());
        var restart = Ui.IconButton(VectorIcon.SkipBack, UiStrings.Vfx_RestartTip, (_, _) => _preview.Restart());
        var loop = Toggle(VectorIcon.Repeat, UiStrings.Vfx_LoopViewTip, true, on => _preview.LoopView = on);
        var zoom = new ComboBox { Width = 70, Margin = new Thickness(3) }.Tip(UiStrings.Vfx_ZoomTip);
        for (int z = 1; z <= 12; z++) zoom.Items.Add($"{z}×");
        _preview.Zoom = Math.Clamp(_settings.VfxPreviewZoom, 1, 12);
        zoom.SelectedIndex = _preview.Zoom - 1;
        zoom.SelectionChanged += (_, _) =>
        {
            if (zoom.SelectedIndex < 0) return;
            _preview.Zoom = zoom.SelectedIndex + 1;
            _settings.VfxPreviewZoom = _preview.Zoom;
        };
        _preview.ZoomChanged += () =>
        {
            zoom.SelectedIndex = _preview.Zoom - 1;
            _settings.VfxPreviewZoom = _preview.Zoom;
        };
        var back = VfxFields.Fit(Ui.Combo(90, UiStrings.Vfx_BackDark, UiStrings.Vfx_BackLight, UiStrings.Vfx_BackChecker)).Tip(UiStrings.Vfx_BackgroundTip);
        back.SelectedIndex = Math.Clamp(_settings.VfxPreviewBackground, 0, 2);
        _preview.Background = (VfxPreviewBackground)back.SelectedIndex;
        back.SelectionChanged += (_, _) =>
        {
            if (back.SelectedIndex < 0) return;
            _preview.Background = (VfxPreviewBackground)back.SelectedIndex;
            _settings.VfxPreviewBackground = back.SelectedIndex;
        };
        _preview.ShowGrid = _settings.VfxPreviewGrid;
        var grid = Toggle(VectorIcon.Grid3x3, UiStrings.Vfx_GridTip, _settings.VfxPreviewGrid, on =>
        {
            _preview.ShowGrid = on;
            _settings.VfxPreviewGrid = on;
        });
        var center = Ui.IconButton(VectorIcon.Crosshair, UiStrings.Vfx_ResetPositionTip, (_, _) => _preview.ResetPosition());
        // 움직임 미리보기: 효과 자리를 길(휘두르기·대시·원·걷기)대로 움직여 꼬리·리본·먼지·잔상을 끌지 않고 봄
        _motion = VfxFields.Fit(Ui.Combo(100, UiStrings.Vfx_MotionNone, UiStrings.Vfx_MotionSwing, UiStrings.Vfx_MotionDash, UiStrings.Vfx_MotionCircle, UiStrings.Vfx_MotionWalk)).Tip(UiStrings.Vfx_MotionTip);
        _motion.SelectedIndex = 0;
        _motion.SelectionChanged += (_, _) =>
        {
            if (!_showingMotion && _motion.SelectedIndex >= 0) PreviewMotion = (VfxMotion)_motion.SelectedIndex;
        };
        // 휘두를 때 병아리가 드는 소품(소품 그림으로 그린 작은 아이콘 + 이름)과 움직임 빠르기(걷기·휘두르기·대시·원 모두 — 걸음은 걸은 거리를 따라 발이 맞음)
        _prop = PropCombo();
        _prop.SelectionChanged += (_, _) =>
        {
            if (!_showingMotion && _prop.SelectedIndex >= 0) PreviewProp = (VfxPreviewProp)_prop.SelectedIndex;
        };
        _speed = VfxFields.Num(VfxMotionPath.MinSpeed, VfxMotionPath.MaxSpeed, 1, 2, 0.25m, v =>
        {
            if (!_showingMotion) PreviewSpeed = v;
        }, 64, "×").Tip(UiStrings.Vfx_MotionSpeedTip);
        _speedRow = Ui.Row(Ui.Icon(VectorIcon.Clock, 14), VfxFields.WithUnit(_speed));

        // 참고 그림: 그리기 문서의 지금 프레임을 합친 그림을 효과 자리에(옮긴 거리 x·y)
        _reference = Toggle(VectorIcon.Image, UiStrings.Vfx_ReferenceTip, _settings.VfxReference, on =>
        {
            _settings.VfxReference = on;
            _referenceX!.IsEnabled = _referenceY!.IsEnabled = on;
            UpdateReference();
        });
        _referenceX = VfxFields.Num(-512, 512, _settings.VfxReferenceX, 0, 1, v =>
        {
            _settings.VfxReferenceX = (int)v;
            _preview.ReferenceOffset = (v, _preview.ReferenceOffset.Y);
        }, 54).Tip(UiStrings.Vfx_ReferenceXTip);
        _referenceY = VfxFields.Num(-512, 512, _settings.VfxReferenceY, 0, 1, v =>
        {
            _settings.VfxReferenceY = (int)v;
            _preview.ReferenceOffset = (_preview.ReferenceOffset.X, v);
        }, 54).Tip(UiStrings.Vfx_ReferenceYTip);
        _referenceX.IsEnabled = _referenceY.IsEnabled = _settings.VfxReference;
        _preview.ReferenceOffset = (_settings.VfxReferenceX, _settings.VfxReferenceY);

        // 모습(Chickxel·Unity·Godot): 미리보기가 그 엔진으로 내보낸 효과가 보이는 대로(애니메이션 탭과 같은 설정)
        _preview.Look = VfxLookPicker.Current;
        var look = VfxLookPicker.Create(l => _preview.Look = l);
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 4, 2) };
        foreach (var c in new Control[] { look, Gap(), _play, restart, loop, Gap(), zoom, back, grid, center, Gap(), Ui.Icon(VectorIcon.Move, 14), _motion, _prop, _speedRow, Gap(), _reference, _referenceX, _referenceY, Ui.InfoBadge(UiStrings.Vfx_PreviewInfo), _readout })
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            bar.Children.Add(c);
        }
        DockPanel.SetDock(bar, Dock.Top);
        var frame = new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Margin = new Thickness(4, 0, 4, 4), Child = _preview };
        return new DockPanel { Background = AppTheme.PanelBrush, Children = { bar, frame } };
    }

    private static Control Gap() => new Border { Width = 1, Height = 18, Background = AppTheme.BorderBrush, Margin = new Thickness(6, 0) };

    /// <summary>소품 이름(차례 = <see cref="VfxPreviewProp"/>).</summary>
    private static string PropName(VfxPreviewProp prop) => prop switch
    {
        VfxPreviewProp.ShortSword => UiStrings.Vfx_PropShortSword,
        VfxPreviewProp.Sword => UiStrings.Vfx_PropSword,
        VfxPreviewProp.Katana => UiStrings.Vfx_PropKatana,
        VfxPreviewProp.Axe => UiStrings.Vfx_PropAxe,
        VfxPreviewProp.Spear => UiStrings.Vfx_PropSpear,
        VfxPreviewProp.Staff => UiStrings.Vfx_PropStaff,
        _ => UiStrings.Vfx_PropNone,
    };

    /// <summary>소품 고르기: 항목마다 소품 그림을 45° 든 작은 아이콘(16px 칸, 가장 가까운 픽셀)과 이름. 빈손은 빈 칸.</summary>
    private static ComboBox PropCombo()
    {
        const double iconBox = 16;
        var combo = new ComboBox { Margin = new Thickness(3) }.Tip(UiStrings.Vfx_PropTip);
        double text = 0;
        foreach (var prop in Enum.GetValues<VfxPreviewProp>())
        {
            string name = PropName(prop);
            text = Math.Max(text, AppTheme.MeasureText(name).Width);
            Control icon = new Border { Width = iconBox, Height = iconBox };
            if (VfxPreviewProps.Icon(prop) is { } px)
            {
                double k = Math.Min(1, iconBox / Math.Max(px.Width, px.Height));
                var image = new Image { Source = ImageUtil.ToBitmap(px), Width = px.Width * k, Height = px.Height * k, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
                icon = new Border { Width = iconBox, Height = iconBox, Child = image };
            }
            combo.Items.Add(new ComboBoxItem
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { icon, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } },
                },
            });
        }
        combo.Width = Math.Min(280, Math.Ceiling(text + iconBox + 6 + 50));
        return combo;
    }

    private static ToggleButton Toggle(VectorIcon icon, string tip, bool on, Action<bool> changed)
    {
        var t = new ToggleButton { Content = new IconView(icon) { Width = 14, Height = 14 }, Padding = new Thickness(5, 4), IsChecked = on, Focusable = false, Margin = new Thickness(2) }.Tip(tip);
        t.IsCheckedChanged += (_, _) => changed(t.IsChecked == true);
        return t;
    }

    private void TogglePlay()
    {
        _preview.Playing = !_preview.Playing;
        _play.Content = Ui.Icon(_preview.Playing ? VectorIcon.Pause : VectorIcon.Play, 14);
        _play.Tip(_preview.Playing ? UiStrings.Vfx_PauseTip : UiStrings.Vfx_PlayTip);
    }

    /// <summary>참고 그림을 그리기 문서의 지금 프레임(보이는 레이어를 합친 것)으로 다시 뜬다(끄면 뺌).</summary>
    private void UpdateReference()
    {
        if (_reference.IsChecked != true || _ctx.Project is not { } project)
        {
            _preview.Reference = null;
            return;
        }
        _ctx.CommitFloating();
        _preview.Reference = project.Flatten(Math.Clamp(_ctx.CurrentFrame, 0, Math.Max(0, project.Frames.Count - 1)));
    }

    /// <summary>
    /// 파티클 수·시간 글(그릴 때마다 부르지만 재생 중에는 0.1초에 한 번만 글을 바꿈). 그린 횟수로 거르면 그리기가 느릴 때(창이 바쁠 때)
    /// 글이 한참 묵은 값(다시 시작한 때의 0개·0초 등)으로 남아 시간으로 거른다.
    /// </summary>
    private void UpdateReadout()
    {
        long now = Environment.TickCount64;
        if (_preview.Playing && now - _readoutAt < 100) return;
        if (_preview.Simulation is not { } sim) return;
        _readoutAt = now;
        _readout.Text = UiStrings.FormatVfx_Readout(count: sim.ParticleCount, time: sim.Time.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture));
    }

    // ───────────── 키 ─────────────

    private void OnKey(object? sender, KeyEventArgs e)
    {
        var focused = TopLevel.GetTopLevel(_preview)?.FocusManager?.GetFocusedElement();
        if (e.Handled || focused is TextBox) return;
        bool cmd = Ui.HasCommand(e.KeyModifiers);
        // 탭 안이면 본 창의 실행 취소·다시 실행이 이 화면으로 온다(IWorkspaceUndo). 따로 뜬 창이면 여기서.
        if (cmd && DockHost is null && (e.Key == Key.Z || e.Key == Key.Y))
        {
            bool redo = e.Key == Key.Y || e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (redo) RedoStep();
            else UndoStep();
            e.Handled = true;
            return;
        }
        if (cmd && e.Key == Key.S)
        {
            _dirty |= AssetId is null;
            SaveNow(quiet: false);
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers == KeyModifiers.None && e.Key == Key.Space && focused is not (Button or ComboBox or NumericUpDown))
        {
            TogglePlay();
            e.Handled = true;
        }
    }

    /// <summary>내보내기 창(Unity·Godot·스프라이트 시트).</summary>
    private void Export()
    {
        if (_shutDown) return;
        SaveNow(quiet: true);
        new VfxExportDialog(Current, AssetId ?? "", _settings).ShowDialog(DialogOwner);
    }
}
