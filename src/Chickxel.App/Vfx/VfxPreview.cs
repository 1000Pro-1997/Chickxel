using System.Diagnostics;
using Avalonia.Media.Immutable;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>미리보기 바탕.</summary>
internal enum VfxPreviewBackground { Dark, Light, Checker }

/// <summary>
/// VFX 미리보기: 시뮬레이션(<see cref="VfxSimulation"/>)을 초당 60번 돌려 1 월드 px = 1 픽셀로 그린 뒤 정수 배율(<see cref="Zoom"/>)로 키워 보인다(가장 가까운 픽셀).
/// 그리기 전에 바탕(어두움·밝음·체커 — 월드에 붙은 8px 칸)과 대상 그림(참고 그림 — 가운데가 효과 자리 + <see cref="ReferenceOffset"/>, 효과 회전만큼 돌림.
/// 없으면 움직임 미리보기·잔상용 마을 병아리 — <see cref="VfxPreviewCharacter"/>, 길대로 걷고 휘두르기면 <see cref="Prop"/>을 듦)을
/// 같은 픽셀 판에 깔아 더하기 섞기도 실제 바탕 위에서 보인다. 대상 그림은 시뮬레이션의 대상(<see cref="VfxSimulation.Actor"/> — 잔상)으로도 준다.
/// <see cref="Motion"/>이면 효과 자리가 정해진 길(휘두르기·대시·원·걷기 — <see cref="VfxMotionPath"/>)을 <see cref="Speed"/>배 빠르기로 따라 움직여 꼬리·리본·먼지·잔상이 끌지 않아도 보인다.
/// 격자(<see cref="GridStep"/> px 간격 — 엔진 1유닛)·원점 표시는 화면 해상도로 위에 그린다.
/// 왼쪽 끌기 = 효과(움직임이면 그 길의 기준 자리)를 옮김(월드 공간 방출기는 꼬리처럼 남음), 가운데·오른쪽 끌기 = 화면 옮기기, 휠 = 배율.
/// 한 번 하는 효과는 끝나면 <see cref="LoopView"/>일 때 잠깐 쉬고 다시 시작한다.
/// </summary>
internal sealed class VfxPreview : Control
{
    private const int MaxZoom = 12;
    /// <summary>한 번 하는 효과가 끝난 뒤 다시 시작하기까지(초).</summary>
    private const double RestartPause = 0.5;
    private static readonly IPen GridPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 1);
    private static readonly IPen GridPenLight = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(40, 0, 0, 0)), 1);
    private static readonly IPen AxisPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(90, 86, 156, 214)), 1);
    private static readonly IPen OriginPen = new ImmutablePen(AppTheme.AccentBrush, 1.5);
    private static readonly Color32 DarkBack = new(28, 28, 32), LightBack = new(214, 214, 220), CheckA = new(58, 58, 64), CheckB = new(82, 82, 90);

    // 기본 우선순위(Background — 입력보다 낮음). Render 우선순위로 60번씩 돌리면 입력보다 먼저 돌아 그 아래 우선순위의 일
    // (Avalonia가 미뤄서 하는 입력기 연결·ImeRefresh)이 밀려 이 탭의 입력란에서 한/영 전환·한글 조합이 안 된다(AGENTS.md "한/영 입력").
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(1000.0 / 60) };
    private readonly Stopwatch _clock = new();
    private VfxSimulation? _sim;
    private PixelImage? _frame;
    private WriteableBitmap? _bitmap;
    private double _camX, _camY = 16, _finishedFor;
    /// <summary>효과의 기준 자리(움직임 미리보기면 길의 원점, 아니면 효과 자리 그대로).</summary>
    private double _baseX, _baseY;
    private int _zoom = 3;
    private bool _playing = true, _active;
    private Avalonia.Point? _dragStart;
    private (double X, double Y) _dragFrom;
    private bool _panning;
    /// <summary>시뮬레이션에 준 참고 그림 대상(효과 회전만큼 돌린 것 — 같은 그림·회전이면 다시 만들지 않음).</summary>
    private VfxActorFrame? _actorFrame;

    public VfxPreview()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.SizeAll);
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>그린 뒤(파티클 수·시간 글을 맞출 때).</summary>
    public event Action? Stepped;

    /// <summary>배율이 바뀜(휠).</summary>
    public event Action? ZoomChanged;

    public VfxSimulation? Simulation => _sim;

    /// <summary>재생 중인지(멈추면 시간이 서고 그림만 다시 그림).</summary>
    public bool Playing
    {
        get => _playing;
        set
        {
            _playing = value;
            UpdateTimer();
        }
    }

    /// <summary>한 번 하는 효과도 끝나면 다시 시작해 되풀이해 본다.</summary>
    public bool LoopView { get; set; } = true;

    public int Zoom
    {
        get => _zoom;
        set
        {
            int z = Math.Clamp(value, 1, MaxZoom);
            if (z == _zoom) return;
            _zoom = z;
            Redraw();
            ZoomChanged?.Invoke();
        }
    }

    public VfxPreviewBackground Background
    {
        get;
        set
        {
            field = value;
            Redraw();
        }
    } = VfxPreviewBackground.Checker;

    public bool ShowGrid
    {
        get;
        set
        {
            field = value;
            InvalidateVisual();
        }
    } = true;

    /// <summary>격자 간격(월드 px — 효과의 픽셀/유닛).</summary>
    public int GridStep
    {
        get;
        set
        {
            field = Math.Max(1, value);
            InvalidateVisual();
        }
    } = 16;

    /// <summary>참고 그림(그리기 문서의 합친 프레임 — null = 없음). 가운데가 효과 자리 + <see cref="ReferenceOffset"/>.</summary>
    public PixelImage? Reference
    {
        get;
        set
        {
            field = value;
            _referenceFrame = null;
            // 움직임 길의 크기 = 그린 부분의 키(없으면 기본 32px)
            var bounds = value?.GetOpaqueBounds() ?? Rectangle.Empty;
            _motionSize = bounds.IsEmpty ? DefaultMotionSize : Math.Clamp(bounds.Height, 12, 160);
            Redraw();
        }
    }

    /// <summary>참고 그림 가운데를 효과 자리에서 옮긴 거리(월드 px, y 위 +).</summary>
    public (double X, double Y) ReferenceOffset
    {
        get;
        set
        {
            field = value;
            _referenceFrame = null;
            Redraw();
        }
    }

    /// <summary>어느 모습으로 보는지(<see cref="VfxLook"/> — 엔진 모습은 그 엔진으로 내보낸 효과를 흉내 냄). 바꾸면 처음부터 다시.</summary>
    public VfxLook Look
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            if (_sim is not { } sim) return;
            sim.Look = value;
            RestartSim(sim);
            Redraw();
        }
    }

    private const double DefaultMotionSize = VfxMotionPath.DefaultSize;
    private double _motionSize = DefaultMotionSize;
    private VfxMotion _motion;
    private double _speed = 1;
    private VfxPreviewProp _prop = VfxPreviewProps.Default;
    /// <summary>참고 그림을 대상 그림으로(돌리지 않은 것 — 그림·옮긴 거리가 바뀔 때만 새로 만듦).</summary>
    private VfxActorFrame? _referenceFrame;

    /// <summary>움직임 미리보기(없음·휘두르기·대시·원·걷기): 효과 자리가 기준 자리 둘레의 길을 따라 움직이고 그 길의 각도로 돈다.</summary>
    public VfxMotion Motion
    {
        get => _motion;
        set
        {
            if (_motion == value) return;
            _motion = value;
            if (_sim is { } sim)
            {
                if (value == VfxMotion.None) sim.Teleport(_baseX, _baseY, 0);
                else PlaceOnPath(sim);
            }
            Redraw();
        }
    }

    /// <summary>움직임 빠르기(배 — <see cref="VfxMotionPath.MinSpeed"/>~<see cref="VfxMotionPath.MaxSpeed"/>). 바꾸면 길 위 새 자리로 건너뜀(끌린 리본이 생기지 않게).</summary>
    public double Speed
    {
        get => _speed;
        set
        {
            value = VfxMotionPath.ClampSpeed(value);
            if (_speed == value) return;
            _speed = value;
            if (_sim is { } sim && _motion != VfxMotion.None) PlaceOnPath(sim);
            Redraw();
        }
    }

    /// <summary>휘두르기 때 병아리가 드는 소품.</summary>
    public VfxPreviewProp Prop
    {
        get => _prop;
        set
        {
            if (_prop == value) return;
            _prop = value;
            Redraw();
        }
    }

    /// <summary>참고 그림을 대상 그림으로(돌리지 않음 — 가운데 = 효과 자리 + 옮긴 거리). 참고 그림이 없으면 null(그때는 병아리 — <see cref="ShowsCharacter"/>).</summary>
    public VfxActorFrame? ReferenceActor
        => Reference is { } r ? _referenceFrame ??= new VfxActorFrame(r, r.Width / 2.0 - ReferenceOffset.X, r.Height / 2.0 + ReferenceOffset.Y, 0, 1, 1) : null;

    /// <summary>참고 그림 없이 움직임 미리보기나 대상 그림 방출기가 있어 마을 병아리를 보이는지.</summary>
    private bool ShowsCharacter => Reference is null && (_motion != VfxMotion.None || _sim is { } sim && VfxPreviewCharacter.UsesActor(sim.Effect));

    /// <summary>움직임 길의 크기(px — 대상의 키).</summary>
    public double MotionSize => _motionSize;

    /// <summary>탭이 보이는 동안만 돈다(숨으면 시간을 멈춤).</summary>
    public bool Active
    {
        get => _active;
        set
        {
            _active = value;
            UpdateTimer();
        }
    }

    /// <summary>
    /// 보일 효과를 바꾼다: 처음이면 시뮬레이션을 만들고, 아니면 효과만 바꿔 끼운다(실행 취소 스냅숏 등 — 살아 있는 파티클은 방출기를 따라 남음).
    /// 같은 효과 객체 안의 값 고침·방출기 더하기·빼기·차례 바꾸기는 시뮬레이션이 매 걸음 그대로 읽으므로 부를 필요가 없다.
    /// <paramref name="restart"/>면 처음부터(다른 VFX를 열 때).
    /// </summary>
    public void SetEffect(VfxEffect effect, bool restart)
    {
        if (_sim is null)
        {
            _sim = new VfxSimulation(effect) { Look = Look };
            _sim.Teleport(_baseX, _baseY, 0);
        }
        else if (!ReferenceEquals(_sim.Effect, effect)) _sim.Effect = effect;
        if (restart) RestartSim(_sim);
        UpdateTimer();
        Redraw();
    }

    /// <summary>처음부터 다시(효과의 기준 자리는 그대로).</summary>
    public void Restart()
    {
        if (_sim is { } sim) RestartSim(sim);
        Redraw();
    }

    private void RestartSim(VfxSimulation sim)
    {
        sim.Restart();
        _finishedFor = 0;
        // 길의 처음 자리로 건너뜀(옛 자리에서 끌려온 리본·거리 방출이 생기지 않게)
        if (_motion != VfxMotion.None) PlaceOnPath(sim);
    }

    /// <summary>효과를 지금 시간의 길 위 자리로 옮긴다(끌림 없이).</summary>
    private void PlaceOnPath(VfxSimulation sim)
    {
        var (x, y, rot) = VfxMotionPath.At(_motion, sim.Time, _motionSize, _speed);
        sim.Teleport(_baseX + x, _baseY + y, rot);
    }

    /// <summary>효과를 원점으로 되돌리고 화면도 원점 둘레로.</summary>
    public void ResetPosition()
    {
        _baseX = _baseY = 0;
        if (_sim is { } sim)
        {
            if (_motion != VfxMotion.None) PlaceOnPath(sim);
            else sim.Teleport(0, 0, 0);
        }
        _camX = 0;
        _camY = 16;
        Redraw();
    }

    private void UpdateTimer()
    {
        bool run = _active && _playing && _sim is not null;
        if (run == _timer.IsEnabled) return;
        if (run)
        {
            _clock.Restart();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            _clock.Stop();
        }
    }

    private void Tick()
    {
        if (_sim is not { } sim) return;
        if (!IsEffectivelyVisible) return;
        double dt = Math.Min(0.1, _clock.Elapsed.TotalSeconds);
        _clock.Restart();
        if (dt <= 0) return;
        if (sim.Finished)
        {
            _finishedFor += dt;
            if (LoopView && _finishedFor >= RestartPause) RestartSim(sim);
        }
        else
        {
            SyncActor(sim);
            if (_motion == VfxMotion.None) sim.Step(dt);
            else VfxMotionPath.Step(sim, _motion, _motionSize, dt, _baseX, _baseY, _speed, ShowsCharacter ? _prop : null);
        }
        Redraw();
    }

    /// <summary>
    /// 시뮬레이션의 대상 그림을 맞춘다: 참고 그림은 지금 효과 회전으로 돌려(그림·회전이 같으면 그대로 — 매 걸음 새로 만들지 않음),
    /// 병아리는 지금 시간의 그림(<see cref="VfxPreviewCharacter.Frame"/> — 담아 둔 그림이라 새로 만들지 않음, 돌리지 않음), 둘 다 아니면 없음.
    /// </summary>
    private void SyncActor(VfxSimulation sim)
    {
        if (ReferenceActor is { } b)
        {
            double rot = b.Rotation + sim.OriginRotation;
            if (_actorFrame is not { } a || !ReferenceEquals(a.Image, b.Image) || a.PivotX != b.PivotX || a.PivotY != b.PivotY || a.Rotation != rot)
                _actorFrame = b with { Rotation = rot };
            sim.Actor = _actorFrame;
            return;
        }
        _actorFrame = null;
        sim.Actor = ShowsCharacter ? VfxPreviewCharacter.Frame(_motion, sim.Time, _speed, _motionSize, _prop) : null;
    }

    /// <summary>지금 상태를 픽셀 판에 다시 그린다(시간은 그대로).</summary>
    public void Redraw()
    {
        var size = Bounds.Size;
        int w = Math.Max(1, (int)Math.Ceiling(size.Width / _zoom)), h = Math.Max(1, (int)Math.Ceiling(size.Height / _zoom));
        if (_frame is null || _frame.Width != w || _frame.Height != h)
        {
            _frame = new PixelImage(w, h);
            _bitmap?.Dispose();
            _bitmap = ImageUtil.NewBitmap(w, h);
        }
        FillBackground(_frame);
        if (_sim is { } sim)
        {
            SyncActor(sim);
            if (sim.Actor is { } actor) DrawActor(_frame, actor, sim.OriginX, sim.OriginY);
            sim.Render(_frame, _camX, _camY, clear: false);
        }
        ImageUtil.CopyToBitmap(_frame, _bitmap!);
        InvalidateVisual();
        Stepped?.Invoke();
    }

    /// <summary>대상 그림을 중심점이 월드 점 (<paramref name="wx"/>, <paramref name="wy"/>)에 오게 그린다(<see cref="VfxPreviewCharacter.Draw"/>).</summary>
    private void DrawActor(PixelImage target, VfxActorFrame a, double wx, double wy)
        => VfxPreviewCharacter.Draw(target, a, target.Width / 2.0 + wx - _camX, target.Height / 2.0 - (wy - _camY));

    private void FillBackground(PixelImage img)
    {
        var px = img.Pixels;
        switch (Background)
        {
            case VfxPreviewBackground.Dark: Array.Fill(px, DarkBack); return;
            case VfxPreviewBackground.Light: Array.Fill(px, LightBack); return;
        }
        // 체커: 월드에 붙은 8px 칸(효과·화면을 옮겨도 칸이 미끄러지지 않음)
        int w = img.Width, h = img.Height;
        double left = _camX - w / 2.0, top = _camY + h / 2.0;
        for (int y = 0; y < h; y++)
        {
            int cy = (int)Math.Floor((top - y - 0.5) / 8);
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int cx = (int)Math.Floor((left + x + 0.5) / 8);
                px[row + x] = ((cx + cy) & 1) == 0 ? CheckA : CheckB;
            }
        }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Redraw();
    }

    /// <summary>픽셀 판 왼쪽 위의 화면 자리(판 가운데 = 컨트롤 가운데).</summary>
    private Avalonia.Point FrameOrigin
        => new(Math.Round(Bounds.Width / 2 - _frame!.Width / 2.0 * _zoom), Math.Round(Bounds.Height / 2 - _frame.Height / 2.0 * _zoom));

    /// <summary>월드 점 → 화면 점.</summary>
    private Avalonia.Point ToScreen(double wx, double wy)
    {
        var o = FrameOrigin;
        return new(o.X + (_frame!.Width / 2.0 + wx - _camX) * _zoom, o.Y + (_frame.Height / 2.0 - (wy - _camY)) * _zoom);
    }

    /// <summary>화면 점 → 월드 점.</summary>
    private (double X, double Y) ToWorld(Avalonia.Point s)
    {
        var o = FrameOrigin;
        return ((s.X - o.X) / _zoom - _frame!.Width / 2.0 + _camX, _camY - ((s.Y - o.Y) / _zoom - _frame.Height / 2.0));
    }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
        if (_bitmap is null || _frame is null) return;
        var o = FrameOrigin;
        using (ImageUtil.Pixelated(g))
            g.DrawImage(_bitmap, new Rect(0, 0, _frame.Width, _frame.Height), new Rect(o.X, o.Y, _frame.Width * _zoom, _frame.Height * _zoom));
        if (ShowGrid) DrawGrid(g);
        if (_sim is { } sim)
        {
            var c = ToScreen(sim.OriginX, sim.OriginY);
            g.DrawLine(OriginPen, new Avalonia.Point(c.X - 6, c.Y), new Avalonia.Point(c.X + 6, c.Y));
            g.DrawLine(OriginPen, new Avalonia.Point(c.X, c.Y - 6), new Avalonia.Point(c.X, c.Y + 6));
        }
    }

    private void DrawGrid(DrawingContext g)
    {
        double step = GridStep * _zoom;
        if (step < 6) return;
        var pen = Background == VfxPreviewBackground.Light ? GridPenLight : GridPen;
        var (left, top) = ToWorld(new Avalonia.Point(0, 0));
        var (right, bottom) = ToWorld(new Avalonia.Point(Bounds.Width, Bounds.Height));
        for (double x = Math.Ceiling(left / GridStep) * GridStep; x <= right; x += GridStep)
        {
            double sx = Math.Round(ToScreen(x, 0).X) + 0.5;
            g.DrawLine(x == 0 ? AxisPen : pen, new Avalonia.Point(sx, 0), new Avalonia.Point(sx, Bounds.Height));
        }
        for (double y = Math.Ceiling(bottom / GridStep) * GridStep; y <= top; y += GridStep)
        {
            double sy = Math.Round(ToScreen(0, y).Y) + 0.5;
            g.DrawLine(y == 0 ? AxisPen : pen, new Avalonia.Point(0, sy), new Avalonia.Point(Bounds.Width, sy));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (_sim is null || _frame is null) return;
        var pt = e.GetCurrentPoint(this);
        _panning = !pt.Properties.IsLeftButtonPressed;
        _dragStart = pt.Position;
        _dragFrom = _panning ? (_camX, _camY) : (_baseX, _baseY);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragStart is not { } start || _sim is not { } sim) return;
        var p = e.GetPosition(this);
        double dx = (p.X - start.X) / _zoom, dy = (start.Y - p.Y) / _zoom;
        if (_panning)
        {
            _camX = _dragFrom.X - dx;
            _camY = _dragFrom.Y - dy;
        }
        else
        {
            // 움직임 미리보기면 길의 기준 자리만 옮기고(다음 걸음에 따라옴), 아니면 효과 자리를 바로
            _baseX = _dragFrom.X + dx;
            _baseY = _dragFrom.Y + dy;
            if (_motion == VfxMotion.None)
            {
                sim.OriginX = _baseX;
                sim.OriginY = _baseY;
            }
            else if (!_timer.IsEnabled) PlaceOnPath(sim);
        }
        if (!_timer.IsEnabled) Redraw();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragStart = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.Delta.Y == 0) return;
        Zoom += e.Delta.Y > 0 ? 1 : -1;
        e.Handled = true;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateTimer();
    }
}
