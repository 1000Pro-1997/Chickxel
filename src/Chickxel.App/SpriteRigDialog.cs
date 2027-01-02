using System.Globalization;
using System.Numerics;
using Vector = Avalonia.Vector;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Rig;

namespace Chickxel.App;

/// <summary>
/// 뼈 심어 움직이기(편집 메뉴): 옆모습 그림 한 장에서 뼈대와 부위를 찾아(<see cref="RigAutoFit"/>) 서 있기·걷기·뛰기 한 주기를 만든다(<see cref="SpriteWalk"/>).
/// 왼쪽 = 원본 위의 부위 색과 뼈(관절을 끌어 옮기거나, 부위를 골라 칠해 고침), 가운데 = 땅 위를 움직이는 미리보기, 오른쪽 = 설정과 자동 검사 결과.
/// 바꾸면 잠시 뒤 다른 스레드에서 다시 만든다(앞서 하던 계산은 버림). 결과는 새 문서 탭으로 연다(부른 쪽).
/// </summary>
public sealed class SpriteRigDialog : DialogBase
{
    private const double ViewSize = 350;
    private const int MaxUndo = 50;

    private readonly PixelImage _source;
    private readonly RigView _view;
    private readonly WalkView _walk;
    private static readonly RigMotion[] Motions = [RigMotion.Idle, RigMotion.Walk, RigMotion.Run];

    private readonly ComboBox _kind, _facing, _motion;
    /// <summary>세 동작을 한 문서에 모두 만들기.</summary>
    private readonly CheckBox _all;
    private readonly NumericUpDown _brush, _frames, _cycle, _stride, _lift, _bob, _tail, _arm, _shade;
    private readonly WrapPanel _tools;
    private readonly Button _undo;
    private readonly TextBlock _state, _speed;
    private readonly UiDebouncer _debounce;
    private readonly List<Step> _history = [];
    private SpriteRig _rig;
    private CancellationTokenSource? _cts;
    /// <summary>지금 고른 동작과, 동작마다 따로 기억하는 설정(한 번도 고르지 않은 동작은 없음 — 처음 값).</summary>
    private RigMotion _shown = RigMotion.Walk;
    private Dictionary<RigMotion, WalkOptions> _settings = [];
    /// <summary>만든 동작들(차례는 <see cref="Motions"/>, '모두 만들기'가 꺼져 있으면 지금 동작 하나).</summary>
    private IReadOnlyList<(RigMotion Motion, WalkResult Walk)>? _result;
    private bool _busy, _loading;
    /// <summary>지금 뼈대·설정의 번호(바꿀 때마다 하나씩)와 <see cref="_result"/>를 만든 번호 — 같을 때만 그 결과를 쓴다.</summary>
    private int _version, _resultVersion = -1;
    /// <summary>다리를 못 찾아 짐작으로 놓은 뒤 아직 손대지 않은 다리들(관절을 손으로 맞추라고 알림 — 관절을 옮기거나 칠하면 빠짐).</summary>
    private IReadOnlyList<RigPart> _guessed = [];

    /// <summary>되돌리기 한 단계: 뼈대, 짐작으로 놓인 다리, (종류를 바꿔 설정까지 새로 맞췄으면) 그 전 설정들.</summary>
    private sealed record Step(SpriteRig Rig, IReadOnlyList<RigPart> Guessed, IReadOnlyList<RigPart> Fresh, Dictionary<RigMotion, WalkOptions>? Settings);

    private SpriteRigDialog(PixelImage source) : base(UiStrings.Rig_Title, UiStrings.Rig_Make)
    {
        _source = source;
        var kind = RigAutoFit.GuessKind(source);
        _rig = FitRig(kind, RigAutoFit.GuessFacesLeft(source, kind));

        _kind = Ui.Combo(130, UiStrings.Rig_Quadruped, UiStrings.Rig_Biped);
        _facing = Ui.Combo(130, UiStrings.Rig_FacesRight, UiStrings.Rig_FacesLeft);
        _brush = Ui.Num(1, 16, 1, 50).Unit("px").Presets(1, 2, 3, 4, 6, 8);
        _frames = Ui.Num(WalkOptions.MinFrames, WalkOptions.MaxFrames, 12, 60).Presets(4, 6, 8, 10, 12, 16);
        _cycle = Ui.Num(100, 5000, 1000, 70, increment: 50).Unit("ms").Presets(500, 600, 700, 800, 1000, 1200, 1500);
        _motion = Ui.Combo(130, [.. Motions.Select(NameOf)]);
        _motion.SelectedIndex = Array.IndexOf(Motions, _shown);
        _all = Ui.Check(UiStrings.Rig_All).Tip(UiStrings.Rig_AllTip);
        _stride = Ui.Num(10, 300, 105, 60, increment: 5).Unit("%").Presets(60, 80, 100, 120, 140, 180, 220);
        _lift = Ui.Num(0, 60, 15, 60).Unit("%").Presets(5, 10, 15, 20, 30);
        _bob = Ui.Num(0, 8, 1, 60).Unit("px").Presets(0, 1, 2, 3);
        _tail = Ui.Num(0, 60, 12, 60).Unit("°").Presets(0, 6, 12, 20, 30);
        _arm = Ui.Num(0, 80, 24, 60).Unit("°").Presets(0, 12, 24, 36, 48);
        _shade = Ui.Num(0, 90, 30, 60, increment: 5).Unit("%").Presets(0, 15, 30, 45, 60);
        _undo = Ui.ActionButton(VectorIcon.Undo2, UiStrings.Rig_Undo, (_, _) => Undo()).Tip(UiStrings.Rig_UndoTip);
        _tools = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 2 * ViewSize + 8 };
        _state = Ui.Label("");
        _state.TextWrapping = TextWrapping.Wrap;
        _state.MaxWidth = 300;
        _speed = Ui.Label("");
        _speed.Foreground = AppTheme.DimTextBrush;
        _speed.TextWrapping = TextWrapping.Wrap;
        _speed.MaxWidth = 300;

        // ── 왼쪽: 원본 + 뼈대, 걷는 미리보기, 도구 줄 ──
        _view = new RigView(source) { Width = ViewSize, Height = ViewSize };
        _view.Edited += OnEdited;
        _walk = new WalkView { Width = ViewSize, Height = ViewSize };
        var views = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Framed(UiStrings.Rig_Source, _view, UiStrings.Rig_SourceTip), Framed(UiStrings.Rig_Preview, _walk, UiStrings.Rig_PreviewTip) } };
        var left = new StackPanel { Spacing = 4, Children = { views, Ui.Group(UiStrings.Rig_GroupEdit, new StackPanel { Spacing = 2, Children = { _tools, Ui.Row(Ui.Label(UiStrings.Rig_Brush), _brush, _undo, Ui.InfoBadge(UiStrings.Rig_EditTip)) } }) } };

        // ── 오른쪽: 설정 ──
        var settings = new StackPanel
        {
            Width = 320,
            Spacing = 2,
            Children =
            {
                Ui.Group(UiStrings.Rig_GroupShape, Rows(
                    (UiStrings.Rig_Kind, Ui.Row(_kind, Ui.InfoBadge(UiStrings.Rig_KindTip))),
                    (UiStrings.Rig_Facing, _facing),
                    (string.Empty, Ui.Button(VectorIcon.Refresh, UiStrings.Rig_Refit, (_, _) => Refit()).Tip(UiStrings.Rig_RefitTip)))),
                Ui.Group(UiStrings.Rig_GroupWalk, Rows(
                    (UiStrings.Rig_Motion, Ui.Row(_motion, Ui.InfoBadge(UiStrings.Rig_MotionTip))),
                    (string.Empty, _all),
                    (UiStrings.Rig_Frames, _frames),
                    (UiStrings.Rig_Cycle, Ui.Row(_cycle, Ui.InfoBadge(UiStrings.Rig_CycleTip))),
                    (UiStrings.Rig_Stride, Ui.Row(_stride, Ui.InfoBadge(UiStrings.Rig_StrideTip))),
                    (UiStrings.Rig_Lift, Ui.Row(_lift, Ui.InfoBadge(UiStrings.Rig_LiftTip))),
                    (UiStrings.Rig_Bob, Ui.Row(_bob, Ui.InfoBadge(UiStrings.Rig_BobTip))))),
                Ui.Group(UiStrings.Rig_GroupExtra, Rows(
                    (UiStrings.Rig_TailSwing, _tail),
                    (UiStrings.Rig_ArmSwing, _arm),
                    (UiStrings.Rig_FarShade, Ui.Row(_shade, Ui.InfoBadge(UiStrings.Rig_FarShadeTip))))),
                Ui.Group(UiStrings.Rig_GroupCheck, new StackPanel { Spacing = 2, MinHeight = 64, Children = { _state, _speed } }),
            },
        };
        Grid.SetIsSharedSizeScope(settings, true);
        Body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { left, settings } });
        // 기본 폭 90에는 글자가 잘린다
        OkButton.Width = double.NaN;
        OkButton.MinWidth = 90;
        AddFooterLeft(Ui.Button(VectorIcon.Undo2, UiStrings.Rig_Reset, (_, _) => { Load(Defaults(_shown)); Changed(); }));

        _debounce = new UiDebouncer(TimeSpan.FromMilliseconds(120), Start);
        Load(Defaults(_shown));
        ShowRig();
        foreach (var n in new[] { _frames, _cycle, _stride, _lift, _bob, _tail, _arm, _shade }) n.ValueChanged += (_, _) => Changed();
        _brush.ValueChanged += (_, _) => _view.Brush = (int)_brush.NumValue();
        _kind.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            // 네발과 두 발은 알맞은 걸음이 다르다
            Refit(newWalk: true);
        };
        _facing.SelectionChanged += (_, _) => { if (!_loading) Refit(); };
        _motion.SelectionChanged += (_, _) =>
        {
            if (_loading || _motion.SelectedIndex < 0) return;
            _settings[_shown] = Options;
            _shown = Motions[_motion.SelectedIndex];
            Load(SettingsOf(_shown));
            Changed();
        };
        _all.IsCheckedChanged += (_, _) => Changed();
        AddRootHandler(KeyDownEvent, OnUndoKey);
        Closed += (_, _) =>
        {
            _debounce.Cancel();
            _cts?.Cancel();
            _walk.Stop();
            _view.Free();
        };
        Start();

        // 제목 줄에 정보박스를 단 묶음 상자
        static GroupBox Framed(string title, Control view, string tip)
        {
            var group = Ui.Group(title, new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = view });
            var stack = (StackPanel)group.Child!;
            var head = stack.Children[0];
            stack.Children.RemoveAt(0);
            stack.Children.Insert(0, Ui.Row(head, Ui.InfoBadge(tip)));
            return group;
        }
    }

    /// <summary>이름 칸 폭을 상자끼리 맞춘 줄들.</summary>
    private static Grid Rows(params (string Label, Control Content)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "label" }, new ColumnDefinition(GridLength.Star) } };
        foreach (var (label, content) in rows)
        {
            int row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var l = Ui.Label(label);
            l.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(l, row);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            content.HorizontalAlignment = HorizontalAlignment.Left;
            grid.Children.Add(l);
            grid.Children.Add(content);
        }
        return grid;
    }

    /// <summary>쓸 수 없는 까닭(쓸 수 있으면 null).</summary>
    public static string? Blocker(EditorContext ctx)
    {
        // 떠 있는(붙여넣은·옮기던) 그림은 실행할 때 내려놓고 본다
        if (ctx.Project is not { } p || ctx.Selection.IsFloating) return null;
        // 큰 문서의 작은 부위 레이어가 비었으면 문서 전체를 합쳐야 알 수 있다 — 메뉴를 여는 동안 멈추지 않게 실행할 때 본다
        if ((ctx.EditImage is not { } cel || cel.IsRegionEmpty(cel.Bounds)) && (long)p.Width * p.Height > 512 * 512
            && ctx.CanvasWidth <= RigEdit.MaxSize && ctx.CanvasHeight <= RigEdit.MaxSize) return null;
        Source(ctx, out string? why);
        return why;
    }

    /// <summary>
    /// 뼈를 심을 그림: 지금 셀(선택 영역이 있으면 그 안만). 지금 레이어가 비었거나 그룹이면 지금 캔버스에서 보이는 레이어를 합친 것(부위 레이어면 그 부위 자리). 쓸 수 없으면 null과 까닭.
    /// 큰 그림은 베끼거나 합치기 전에 거른다.
    /// </summary>
    private static PixelImage? Source(EditorContext ctx, out string? why)
    {
        why = null;
        if (ctx.CanvasWidth > RigEdit.MaxSize || ctx.CanvasHeight > RigEdit.MaxSize)
        {
            why = UiStrings.FormatRig_TooLarge(size: RigEdit.MaxSize);
            return null;
        }
        var image = ctx.EditImage is { } cel && !cel.IsRegionEmpty(cel.Bounds) ? cel.Clone() : ctx.VisibleImage();
        if (LineArtDialog.SelectionArea(ctx, image.Width, image.Height) is { } area)
            for (int i = 0; i < area.Length; i++)
                if (!area[i]) image.Pixels[i] = default;
        var box = image.GetOpaqueBounds();
        why = box.Width <= 0 ? UiStrings.Rig_Empty : box is { Width: < 5 } or { Height: < 6 } ? UiStrings.Rig_TooSmall : null;
        return why is null ? image : null;
    }

    /// <summary>창을 띄우고 만든 동작(들)을 돌려준다(취소하거나 쓸 수 없으면 null — <paramref name="message"/>에 까닭).</summary>
    public static IReadOnlyList<(RigMotion Motion, WalkResult Walk)>? Run(EditorContext ctx, Visual owner, out string? message)
    {
        message = null;
        if (ctx.Project is not { } p) return null;
        ctx.CommitFloating();
        if (Source(ctx, out message) is not { } source) return null;
        var dlg = new SpriteRigDialog(source);
        if (dlg.ShowDialog(owner) != DialogResult.OK || ctx.Project != p) return null;
        try
        {
            return dlg.FinalResult(owner);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            message = UiStrings.FormatRig_Error(message: ex.Message);
            return null;
        }
    }

    private IReadOnlyList<(RigMotion Motion, WalkResult Walk)> FinalResult(Visual owner)
    {
        if (_result is { } r && _resultVersion == _version) return r;
        var (source, rig, wanted) = (_source, _rig, Wanted());
        return WorkOverlay.Run(owner, UiStrings.Rig_Busy, _ => Make(source, rig, wanted, default));
    }

    /// <summary>만들 동작들의 설정.</summary>
    private WalkOptions[] Wanted() => _all.On() ? [.. Motions.Select(m => m == _shown ? Options : SettingsOf(m))] : [Options];

    private static IReadOnlyList<(RigMotion Motion, WalkResult Walk)> Make(PixelImage source, SpriteRig rig, WalkOptions[] wanted, CancellationToken ct)
        => [.. wanted.Select(o => (o.Motion, SpriteWalk.Render(source, rig, o, ct)))];

    // ───────────── 뼈대 ─────────────

    private SpriteRig FitRig(RigKind kind, bool left)
    {
        var rig = RigAutoFit.Fit(_source, kind, left);
        _guessed = rig is not null ? [] : kind == RigKind.Quadruped ? [RigPart.NearHind, RigPart.NearFore] : [RigPart.NearHind];
        return rig ?? RigEdit.Template(_source, kind, left);
    }

    private void Refit(bool newWalk = false)
    {
        if (newWalk) _settings[_shown] = Options;
        Push(_view.Fresh, newWalk ? new(_settings) : null);
        _rig = FitRig(_kind.SelectedIndex == 0 ? RigKind.Quadruped : RigKind.Biped, _facing.SelectedIndex == 1);
        // 손으로 칠해 만든 부위는 더 없다
        _view.Fresh = [];
        ShowRig();
        if (newWalk)
        {
            _settings = [];
            Load(Defaults(_shown));
        }
        Changed();
    }

    private void OnEdited(SpriteRig rig, bool first)
    {
        if (first) Push(_view.FreshBefore);
        // 짐작으로 놓은 다리를 손대면(관절을 옮기거나 칠하면) 그 다리는 더 짐작이 아니다
        if (_guessed.Count > 0)
        {
            var old = _rig;
            _guessed = [.. _guessed.Where(p => ReferenceEquals(old.Chain(p), rig.Chain(p)) && !Enumerable.Range(0, rig.Parts.Count).Any(i => (old.Parts[i] == p) != (rig.Parts[i] == p)))];
        }
        _rig = rig;
        _view.Rig = rig;
        Changed();
    }

    private void Push(IReadOnlyList<RigPart> fresh, Dictionary<RigMotion, WalkOptions>? settings = null)
    {
        _history.Add(new Step(_rig, _guessed, fresh, settings));
        if (_history.Count > MaxUndo) _history.RemoveAt(0);
        _undo.IsEnabled = true;
    }

    private void Undo()
    {
        if (_history.Count == 0) return;
        (_rig, _guessed, var fresh, var settings) = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        ShowRig();
        _view.Fresh = fresh;
        if (settings is not null)
        {
            _settings = new(settings);
            Load(SettingsOf(_shown));
        }
        Changed();
    }

    private void OnUndoKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Z || e.KeyModifiers != (Platform.IsMac ? KeyModifiers.Meta : KeyModifiers.Control) || FocusManager?.GetFocusedElement() is TextBox) return;
        Undo();
        e.Handled = true;
    }

    /// <summary>지금 뼈대를 화면과 콤보에 보인다(종류가 바뀌면 부위 단추도 다시).</summary>
    private void ShowRig()
    {
        _loading = true;
        _kind.SelectedIndex = _rig.Kind == RigKind.Quadruped ? 0 : 1;
        _facing.SelectedIndex = _rig.FacesLeft ? 1 : 0;
        _loading = false;
        _undo.IsEnabled = _history.Count > 0;
        ShowUsed();
        if (_tools.Tag is not RigKind shown || shown != _rig.Kind) FillTools();
        // 끌던 관절이나 부위가 새 뼈대에는 없을 수 있다
        _view.EndDrag();
        _view.Rig = _rig;
    }

    /// <summary>지금 생김새와 동작에서 쓰이는 설정만 켠다(서 있기는 발과 팔을 움직이지 않음).</summary>
    private void ShowUsed()
    {
        bool two = _rig.Kind == RigKind.Biped, moves = _shown != RigMotion.Idle;
        _stride.IsEnabled = _lift.IsEnabled = moves;
        _tail.IsEnabled = !two;
        _arm.IsEnabled = two && moves;
    }

    private void FillTools()
    {
        bool two = _rig.Kind == RigKind.Biped;
        _tools.Tag = _rig.Kind;
        _tools.Children.Clear();
        var all = new List<ToggleButton>();
        void Add(RigTool tool, string text, Control icon, string tip)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { icon, Ui.Label(text) } };
            icon.VerticalAlignment = VerticalAlignment.Center;
            var b = new ToggleButton { Content = content, Margin = new Thickness(2), Padding = new Thickness(6, 2), IsChecked = tool == _view.Tool }.Tip(tip);
            b.Click += (_, _) =>
            {
                _view.Tool = tool;
                foreach (var other in all) other.IsChecked = ReferenceEquals(other, b);
            };
            all.Add(b);
            _tools.Children.Add(b);
        }
        void Part(RigPart part, string text) => Add(new RigTool(part), text, Swatch(RigView.Tint(part)), UiStrings.Rig_PaintTip);
        if (!_view.Tool.Joints) _view.Tool = RigTool.MoveJoints;
        Add(RigTool.MoveJoints, UiStrings.Rig_ToolJoints, Ui.Icon(VectorIcon.Bone, 14), UiStrings.Rig_ToolJointsTip);
        Part(RigPart.Body, UiStrings.Rig_PartBody);
        if (!two) Part(RigPart.Tail, UiStrings.Rig_PartTail);
        Part(RigPart.NearHind, two ? UiStrings.Rig_PartNearLeg : UiStrings.Rig_PartNearHind);
        Part(RigPart.NearFore, two ? UiStrings.Rig_PartNearArm : UiStrings.Rig_PartNearFore);
        Part(RigPart.FarHind, two ? UiStrings.Rig_PartFarLeg : UiStrings.Rig_PartFarHind);
        Part(RigPart.FarFore, two ? UiStrings.Rig_PartFarArm : UiStrings.Rig_PartFarFore);
        Add(RigTool.BodyUnder, UiStrings.Rig_PartUnder, Ui.Icon(VectorIcon.Layers, 14), UiStrings.Rig_PartUnderTip);

        static Border Swatch(Color color) => new() { Width = 12, Height = 12, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(color) };
    }

    // ───────────── 설정 ─────────────

    private WalkOptions Defaults(RigMotion motion) => WalkOptions.For(_rig.Kind, (int)WalkGait.LegHeight(_rig, _source.GetOpaqueBounds().Bottom), motion);

    private WalkOptions SettingsOf(RigMotion motion) => _settings.GetValueOrDefault(motion) ?? Defaults(motion);

    private WalkOptions Options => new()
    {
        Motion = _shown,
        Frames = (int)_frames.NumValue(),
        CycleMs = (int)_cycle.NumValue(),
        Stride = (float)_stride.NumValue() / 100,
        Lift = (float)_lift.NumValue() / 100,
        Bob = (int)_bob.NumValue(),
        TailSwing = (float)_tail.NumValue(),
        ArmSwing = (float)_arm.NumValue(),
        FarShade = (float)_shade.NumValue() / 100,
    };

    private void Load(WalkOptions o)
    {
        _loading = true;
        Set(_frames, o.Frames);
        Set(_cycle, o.CycleMs);
        Set(_stride, o.Stride * 100);
        Set(_lift, o.Lift * 100);
        Set(_bob, o.Bob);
        Set(_tail, o.TailSwing);
        Set(_arm, o.ArmSwing);
        Set(_shade, o.FarShade * 100);
        _loading = false;
        ShowUsed();

        static void Set(NumericUpDown n, double value) => n.Value = Math.Clamp((decimal)Math.Round(value), n.Minimum, n.Maximum);
    }

    // ───────────── 계산 ─────────────

    private void Changed()
    {
        if (_loading) return;
        // 앞 설정으로 하던 계산이 지금 결과로 끼어들지 않게 바로 버린다
        _version++;
        _cts?.Cancel();
        _busy = true;
        ShowState();
        _debounce.Restart();
    }

    private void Start()
    {
        _debounce.Cancel();
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        var (source, rig, wanted, shown) = (_source, _rig, Wanted(), _shown);
        int version = _version;
        _busy = true;
        ShowState();
        Task.Run(() =>
        {
            try
            {
                var r = Make(source, rig, wanted, cts.Token);
                Dispatcher.UIThread.Post(() =>
                {
                    if (cts.IsCancellationRequested) return;
                    _busy = false;
                    (_result, _resultVersion) = (r, version);
                    _walk.Show(r.First(p => p.Motion == shown).Walk, source.GetOpaqueBounds().Bottom, rig.FacesLeft);
                    ShowState();
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (cts.IsCancellationRequested) return;
                    _busy = false;
                    (_result, _resultVersion) = (null, -1);
                    _state.Text = UiStrings.FormatRig_Error(message: ex.Message);
                    _state.Foreground = AppTheme.WarningBrush;
                    _speed.Text = "";
                });
            }
        });
    }

    /// <summary>검사 결과와 게임에서 쓸 이동 속도.</summary>
    private void ShowState()
    {
        if (_result is not { } r || _busy)
        {
            _state.Text = UiStrings.Rig_Working;
            _state.Foreground = AppTheme.DimTextBrush;
            return;
        }
        var problems = new List<string>();
        // 서 있기는 다리를 움직이지 않으므로 짐작으로 놓였어도 괜찮다
        if (_guessed.Count > 0 && r.Any(p => p.Motion != RigMotion.Idle)) problems.Add(UiStrings.Rig_Guessed);
        foreach (var (motion, walk) in r)
        {
            var c = walk.Check;
            void Add(int count, string text)
            {
                if (count > 0) problems.Add(r.Count > 1 ? $"{NameOf(motion)}: {text}" : text);
            }
            Add(c.Airborne, UiStrings.FormatRig_Airborne(count: c.Airborne));
            Add(c.Slips, UiStrings.FormatRig_Slips(count: c.Slips));
            Add(c.Floating, UiStrings.FormatRig_Floating(count: c.Floating));
            Add(c.Unreached, UiStrings.FormatRig_Unreached(count: c.Unreached));
            Add(c.Broken, UiStrings.FormatRig_Broken(count: c.Broken));
        }
        _state.Text = problems.Count == 0 ? UiStrings.Rig_Passed : string.Join("\n", problems);
        _state.Foreground = problems.Count == 0 ? AppTheme.TextBrush : AppTheme.WarningBrush;
        var now = r.First(p => p.Motion == _shown).Walk;
        _speed.Text = now.Cycle.Stride == 0 ? "" : UiStrings.FormatRig_Speed(stride: now.Cycle.Stride, speed: SpeedOf(now));
    }

    /// <summary>게임에서 움직일 빠르기(1초에 몇 px)를 화면 글로.</summary>
    private static string SpeedOf(WalkResult walk) => (walk.Cycle.Stride * 1000.0 / walk.DurationsMs.Sum()).ToString("0.#", CultureInfo.CurrentCulture);

    private static string NameOf(RigMotion motion) => Chickxel.Core.Scene3D.MotionLibrary.DisplayName(motion.ToString());

    /// <summary>다 만든 뒤 보일 글: 프레임 수와, 나아가는 동작마다의 빠르기.</summary>
    public static string DoneMessage(IReadOnlyList<(RigMotion Motion, WalkResult Walk)> made)
    {
        ArgumentNullException.ThrowIfNull(made);
        string text = UiStrings.FormatRig_Done(frames: made.Sum(p => p.Walk.Images.Count));
        var speeds = made.Where(p => p.Walk.Cycle.Stride > 0).Select(p => UiStrings.FormatRig_SpeedOf(motion: NameOf(p.Motion), speed: SpeedOf(p.Walk))).ToList();
        return speeds.Count == 0 ? text : text + " " + UiStrings.FormatRig_DoneSpeed(list: string.Join(" · ", speeds));
    }

    // ───────────── 그림 칸 ─────────────

    /// <summary>왼쪽 그림에서 하는 일: 관절 옮기기, 부위 칠하기, 가려진 몸 칠하기.</summary>
    private readonly record struct RigTool(RigPart Part)
    {
        public static readonly RigTool MoveJoints = new(RigPart.None);
        public static readonly RigTool BodyUnder = new((RigPart)255);
        public bool Joints => this == MoveJoints;
    }

    /// <summary>원본 위에 부위 색과 뼈를 겹쳐 보이고, 관절을 끌거나 부위를 칠한다. 휠 = 확대, 가운데 단추 끌기 = 옮기기, 두 번 누르기(빈 곳) = 맞추기.</summary>
    private sealed class RigView : Control
    {
        private static readonly IBrush Halo = new SolidColorBrush(Color.FromArgb(190, 0, 0, 0));
        private static readonly IBrush Near = Brushes.White, Far = new SolidColorBrush(Color.FromRgb(150, 160, 185)), Hot = new SolidColorBrush(Color.FromRgb(255, 214, 64));

        private readonly PixelImage _image;
        private readonly WriteableBitmap _bitmap, _tint;
        private SpriteRig? _rig;
        private double _zoom = 1;
        private Vector _offset;
        private bool _fitted;
        private (RigPart Part, int Joint)? _hover, _dragJoint;
        private Avalonia.Point? _pan;
        private (int X, int Y)? _last;
        private bool _painting, _first;
        private RigPart _ink;
        private bool _under;
        /// <summary>이 창에서 새로 칠해 만든 부위: 관절을 손으로 옮기기 전까지는 획을 더할 때마다 칠한 모양에서 뼈를 다시 만든다.</summary>
        public IReadOnlyList<RigPart> Fresh { get; set; } = [];
        /// <summary>누르기 직전의 <see cref="Fresh"/>(되돌리기에 담을 것).</summary>
        public IReadOnlyList<RigPart> FreshBefore { get; private set; } = [];
        private (int X, int Y)? _cursor;

        public RigView(PixelImage image)
        {
            _image = image;
            _bitmap = ImageUtil.ToBitmap(image);
            _tint = ImageUtil.ToBitmap(new PixelImage(image.Width, image.Height));
            ClipToBounds = true;
            // 숫자 칸에 글을 쓰던 중이어도 그림을 누르면 초점이 옮겨 와 Ctrl+Z가 그림 고치기를 되돌린다
            Focusable = true;
        }

        /// <summary>고친 뼈대(끌기·칠하기의 첫 변화면 true — 되돌리기 한 단계의 시작).</summary>
        public event Action<SpriteRig, bool>? Edited;

        private RigTool _tool = RigTool.MoveJoints;
        public RigTool Tool
        {
            get => _tool;
            set
            {
                _tool = value;
                _hover = null;
                DrawTint();
            }
        }

        private int _brush = 1;
        public int Brush
        {
            get => _brush;
            set
            {
                _brush = Math.Max(1, value);
                InvalidateVisual();
            }
        }

        public SpriteRig? Rig
        {
            get => _rig;
            set
            {
                _rig = value;
                DrawTint();
            }
        }

        public static Color Tint(RigPart part) => part switch
        {
            RigPart.Body => Color.FromRgb(90, 130, 220),
            RigPart.Tail => Color.FromRgb(240, 170, 60),
            RigPart.NearHind => Color.FromRgb(235, 80, 80),
            RigPart.NearFore => Color.FromRgb(80, 205, 100),
            RigPart.FarHind => Color.FromRgb(165, 50, 110),
            RigPart.FarFore => Color.FromRgb(40, 140, 130),
            _ => Colors.Transparent,
        };

        private void DrawTint()
        {
            if (_rig is not { } rig) return;
            var image = new PixelImage(_image.Width, _image.Height);
            // 칠할 때는 부위가 뚜렷하게, 관절을 옮길 때는 그림이 비치게
            byte alpha = _tool.Joints ? (byte)80 : (byte)150;
            for (int i = 0; i < image.Pixels.Length; i++)
            {
                if (_image.Pixels[i].A == 0) continue;
                var c = Tint(rig.Parts[i]);
                if (_tool == RigTool.BodyUnder) c = rig.Parts[i] == RigPart.Body ? Tint(RigPart.Body) : rig.BodyUnder[i] ? Color.FromRgb(255, 230, 90) : Color.FromRgb(60, 60, 60);
                image.Pixels[i] = new Color32(c.R, c.G, c.B, alpha);
            }
            ImageUtil.CopyToBitmap(image, _tint);
            InvalidateVisual();
        }

        private void Fit()
        {
            if (Bounds.Width <= 0) return;
            double fit = Math.Min((Bounds.Width - 12) / _image.Width, (Bounds.Height - 12) / _image.Height);
            _zoom = fit >= 1 ? Math.Floor(fit) : Math.Max(0.05, fit);
            _offset = new Vector(Math.Round((Bounds.Width - _image.Width * _zoom) / 2), Math.Round((Bounds.Height - _image.Height * _zoom) / 2));
            _fitted = true;
        }

        private Avalonia.Point ToView(Vector2 p) => new(p.X * _zoom + _offset.X, p.Y * _zoom + _offset.Y);
        private Vector2 ToImage(Avalonia.Point p) => new((float)((p.X - _offset.X) / _zoom), (float)((p.Y - _offset.Y) / _zoom));
        private (int X, int Y) Cell(Avalonia.Point p) => ((int)Math.Floor((p.X - _offset.X) / _zoom), (int)Math.Floor((p.Y - _offset.Y) / _zoom));

        /// <summary>보이는 사슬(먼 다리가 그림에 없으면 가까운 다리와 같은 사슬이라 감춤).</summary>
        private IEnumerable<RigChain> Shown => _rig is { } rig ? rig.Chains.Where(c => c.Part == RigPart.Body || rig.IsDrawn(c.Part)) : [];

        private (RigPart, int)? JointAt(Avalonia.Point p)
        {
            (RigPart, int)? found = null;
            double best = 12 * 12;
            foreach (var chain in Shown)
                for (int j = 0; j < chain.Joints.Count; j++)
                {
                    var d = ToView(chain.Joints[j]) - p;
                    double at = d.X * d.X + d.Y * d.Y;
                    if (at < best) (best, found) = (at, (chain.Part, j));
                }
            return found;
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            e.Handled = true;
            var p = e.GetPosition(this);
            if (e.Delta.Y == 0) return;
            double z = ImageUtil.ZoomWheelStep(_zoom, e.Delta.Y > 0, 64);
            if (z == _zoom) return;
            _offset = new Vector(p.X - (p.X - _offset.X) * z / _zoom, p.Y - (p.Y - _offset.Y) * z / _zoom);
            _zoom = z;
            InvalidateVisual();
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            e.Handled = true;
            Focus();
            if (_rig is null) return;
            var point = e.GetCurrentPoint(this);
            var p = point.Position;
            bool left = point.Properties.IsLeftButtonPressed, right = point.Properties.IsRightButtonPressed;
            _first = true;
            FreshBefore = Fresh;
            if (point.Properties.IsMiddleButtonPressed) _pan = p;
            else if (_tool.Joints)
            {
                _dragJoint = left ? JointAt(p) : null;
                if (_dragJoint is null)
                {
                    if (e.ClickCount == 2)
                    {
                        Fit();
                        InvalidateVisual();
                    }
                    else _pan = p;
                }
            }
            else if (left || right)
            {
                _painting = true;
                // 오른쪽 단추는 몸으로 되돌림(가려진 몸은 없는 것으로)
                (_ink, _under) = (right ? RigPart.Body : _tool.Part, left);
                if (_ink != RigPart.Body && _tool != RigTool.BodyUnder && (!_rig.IsDrawn(_ink) || _rig.Chain(_ink) is null)) Fresh = [.. Fresh.Where(f => f != _ink), _ink];
                _last = Cell(p);
                Paint(Cell(p));
            }
            e.Pointer.Capture(this);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var p = e.GetPosition(this);
            if (_pan is { } from)
            {
                _offset += p - from;
                _pan = p;
            }
            else if (_dragJoint is { } j && _rig is { } rig)
            {
                var at = ToImage(p);
                // 관절은 그림 안(둘레 2px까지)에서 반 픽셀씩
                at = new Vector2(Math.Clamp(MathF.Round(at.X * 2) / 2, -2, _image.Width + 2), Math.Clamp(MathF.Round(at.Y * 2) / 2, -2, _image.Height + 2));
                if (rig.Chain(j.Part) is { } chain && j.Joint < chain.Joints.Count && at != chain.Joints[j.Joint])
                {
                    Fresh = [.. Fresh.Where(f => f != j.Part)];
                    Emit(rig.MoveJoint(j.Part, j.Joint, at));
                }
            }
            else if (_painting) Paint(Cell(p));
            else if (_tool.Joints)
            {
                _hover = JointAt(p);
                Cursor = _hover is null ? null : new Cursor(StandardCursorType.Hand);
            }
            _cursor = Cell(p);
            InvalidateVisual();
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            _cursor = null;
            _hover = null;
            InvalidateVisual();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            EndStroke();
            e.Pointer.Capture(null);
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            EndStroke();
        }

        /// <summary>손을 뗐을 때: 새로 칠한 부위에는 칠한 모양대로 뼈를 만들어 준다.</summary>
        private void EndStroke()
        {
            bool painted = _painting && !_first;
            EndDrag();
            if (painted && _rig is { } rig && Fresh.Contains(_ink) && rig.Trace(_ink) is var traced && !ReferenceEquals(traced, rig)) Emit(traced);
        }

        public void Free()
        {
            _bitmap.Dispose();
            _tint.Dispose();
        }

        public void EndDrag()
        {
            _painting = false;
            _pan = null;
            _dragJoint = null;
            _last = null;
        }

        private void Emit(SpriteRig rig)
        {
            bool first = _first;
            _first = false;
            Edited?.Invoke(rig, first);
        }

        /// <summary>앞 칸에서 이 칸까지 붓으로 칠한다(투명한 곳은 그대로).</summary>
        private void Paint((int X, int Y) to)
        {
            if (_rig is not { } rig) return;
            var from = _last ?? to;
            _last = to;
            var cells = new List<int>();
            int steps = Math.Max(1, Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)));
            for (int s = 0; s <= steps; s++)
            {
                int cx = from.X + (to.X - from.X) * s / steps - (_brush - 1) / 2, cy = from.Y + (to.Y - from.Y) * s / steps - (_brush - 1) / 2;
                for (int y = cy; y < cy + _brush; y++)
                    for (int x = cx; x < cx + _brush; x++)
                        if (_image.Contains(x, y) && _image.Get(x, y).A > 0) cells.Add(y * _image.Width + x);
            }
            var painted = _tool == RigTool.BodyUnder ? rig.PaintUnder(cells, _under) : rig.Paint(cells, _ink);
            if (!ReferenceEquals(painted, rig)) Emit(painted);
        }

        public override void Render(DrawingContext g)
        {
            g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
            if (!_fitted) Fit();
            var dest = new Rect(_offset.X, _offset.Y, _image.Width * _zoom, _image.Height * _zoom);
            AppTheme.DrawChecker(g, dest, 8);
            using (ImageUtil.Pixelated(g))
            {
                g.DrawImage(_bitmap, new Rect(0, 0, _image.Width, _image.Height), dest);
                g.DrawImage(_tint, new Rect(0, 0, _image.Width, _image.Height), dest);
            }
            if (!_tool.Joints)
            {
                if (_cursor is { } c)
                    g.DrawRectangle(null, new Pen(Hot, 1), new Rect((c.X - (_brush - 1) / 2) * _zoom + _offset.X, (c.Y - (_brush - 1) / 2) * _zoom + _offset.Y, _brush * _zoom, _brush * _zoom));
                return;
            }
            // 먼 다리의 뼈를 먼저
            foreach (var chain in Shown.OrderByDescending(c => c.Part is RigPart.FarHind or RigPart.FarFore))
            {
                var ink = chain.Part is RigPart.FarHind or RigPart.FarFore ? Far : Near;
                var halo = new Pen(Halo, 4, lineCap: PenLineCap.Round);
                var pen = new Pen(ink, 2, lineCap: PenLineCap.Round);
                for (int pass = 0; pass < 2; pass++)
                    for (int j = 0; j + 1 < chain.Joints.Count; j++) g.DrawLine(pass == 0 ? halo : pen, ToView(chain.Joints[j]), ToView(chain.Joints[j + 1]));
                for (int j = 0; j < chain.Joints.Count; j++)
                {
                    bool hot = (_dragJoint ?? _hover) is { } h && h.Part == chain.Part && h.Joint == j;
                    double r = hot ? 6 : 4;
                    g.DrawEllipse(hot ? Hot : new SolidColorBrush(Tint(chain.Part)), new Pen(hot ? Halo : ink, 1.5), ToView(chain.Joints[j]), r, r);
                }
            }
        }
    }

    /// <summary>만든 걷기를 되풀이해 보인다: 땅의 눈금이 나아간 만큼 뒤로 흘러, 짚은 발이 땅에 붙어 있는지 눈으로 확인할 수 있다. 누르면 멈추고 다시 누르면 이어 간다.</summary>
    private sealed class WalkView : Control
    {
        private static readonly IBrush Light = new SolidColorBrush(Color.FromRgb(150, 160, 175)), Dark = new SolidColorBrush(Color.FromRgb(90, 98, 112));
        private readonly DispatcherTimer _timer = new();
        private WalkResult? _walk;
        private WriteableBitmap[] _frames = [];
        private int _frame, _ground, _laps;
        private bool _left, _paused;

        public WalkView()
        {
            ClipToBounds = true;
            _timer.Tick += (_, _) => Step();
        }

        public void Show(WalkResult walk, int ground, bool facesLeft)
        {
            foreach (var f in _frames) f.Dispose();
            _walk = walk;
            _frames = [.. walk.Images.Select(ImageUtil.ToBitmap)];
            if (_frame >= _frames.Length) _frame = 0;
            (_ground, _left) = (ground + walk.Origin.Y, facesLeft);
            if (!_paused) Arm();
            InvalidateVisual();
        }

        public void Stop()
        {
            _timer.Stop();
            foreach (var f in _frames) f.Dispose();
            (_frames, _walk) = ([], null);
        }

        private void Arm()
        {
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(10, _walk!.DurationsMs[_frame]));
            _timer.Start();
        }

        private void Step()
        {
            if (_walk is null) return;
            if (++_frame >= _frames.Length)
            {
                _frame = 0;
                _laps = (_laps + 1) % 4096;
            }
            Arm();
            InvalidateVisual();
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            e.Handled = true;
            if (_walk is null) return;
            _paused = !_paused;
            if (_paused) _timer.Stop();
            else Arm();
            InvalidateVisual();
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            if (_walk is not { } walk || _frames.Length == 0) return;
            var image = walk.Images[_frame];
            double fit = Math.Min((bounds.Width - 12) / image.Width, (bounds.Height - 16) / (image.Height + 2)), zoom = fit >= 1 ? Math.Floor(fit) : fit;
            double x0 = Math.Round((bounds.Width - image.Width * zoom) / 2), y0 = Math.Round((bounds.Height - image.Height * zoom) / 2);
            AppTheme.DrawChecker(g, bounds, 8);
            // 땅 눈금: 4px마다 밝고 어두움이 바뀌며 나아간 만큼 뒤로 흐른다
            int gone = _laps * walk.Cycle.Stride + walk.Cycle.Travel[_frame], from = (int)Math.Floor(-x0 / zoom) - 1, to = (int)Math.Ceiling((bounds.Width - x0) / zoom) + 1;
            for (int x = from; x < to; x++)
            {
                int world = _left ? image.Width - 1 - x + gone : x + gone;
                g.FillRectangle((world % 8 + 8) % 8 < 4 ? Dark : Light, new Rect(x0 + x * zoom, y0 + _ground * zoom, zoom + 0.5, Math.Max(2, zoom)));
            }
            using (ImageUtil.Pixelated(g)) g.DrawImage(_frames[_frame], new Rect(0, 0, image.Width, image.Height), new Rect(x0, y0, image.Width * zoom, image.Height * zoom));
            string text = UiStrings.FormatRig_FrameOf(frame: _frame + 1, count: _frames.Length) + (_paused ? " · " + UiStrings.Rig_Paused : "");
            AppTheme.DrawTextIn(g, text, new Rect(6, 2, bounds.Width - 12, 18), AppTheme.TextBrush, AppTheme.SmallFontSize);
        }
    }
}
