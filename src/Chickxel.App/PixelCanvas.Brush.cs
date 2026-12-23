using System.Diagnostics;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 브러시 도구(사용자 브러시 — <see cref="BrushStroke"/>), 손떨림 보정(<see cref="StrokeStabilizer"/>, 끌어 그리는 도구 공통), 문지르기(픽셀 밀기·섞어 문지르기),
/// 올가미 채우기. 대칭·타일 모드·선택 영역·캔버스 밖 그림은 연필과 같은 길(<see cref="Targets"/>·<see cref="CanPaint"/>·<see cref="Put"/>)을 쓰고 한 획이 실행취소 한 단계다.
/// 브러시는 칸마다 획 시작 때 색 위에 가장 큰 불투명도만 칠하므로(<see cref="BrushComposite"/>) 한 획 안에서 겹쳐도 진해지지 않는다.
/// 필압은 펜일 때만 읽고(마우스·손가락은 1), 속도는 화면 px/ms로 잰다.
/// </summary>
public sealed partial class PixelCanvas
{
    /// <summary>손떨림 보정이 포인터가 멈춘 동안에도 점을 끌어오는 간격.</summary>
    private static readonly TimeSpan StabilizerTick = TimeSpan.FromMilliseconds(16);

    /// <summary>획의 지금 끝(손떨림 보정을 켜면 포인터보다 뒤처짐) — 픽셀 도구가 다음 칸까지 잇는 시작점.</summary>
    private Point _strokePx;

    // 브러시 도구 획
    private BrushStroke? _brushStroke;
    private Color32 _brushPrimary, _brushSecondary;
    /// <summary>칸마다 이번 획이 칠한 가장 큰 불투명도(0~255).</summary>
    private readonly Dictionary<Point, byte> _brushApplied = new();
    private readonly List<(Point Cell, float Coverage)> _brushCells = new();

    // 손떨림 보정
    private StrokeStabilizer? _stabilizer;
    private DispatcherTimer? _stabilizerTimer;
    /// <summary>포인터 자리(이미지 좌표) — 보정된 점이 따라가는 곳.</summary>
    private (double X, double Y) _stabilizerTarget;

    // 필압·속도·펜 기울기·돌림
    private float _pressure = 1f, _tilt;
    private double _speed, _tiltDirection, _twist;
    private (Avalonia.Point Screen, double Ms)? _speedLast;

    // 문지르기: 섞어 문지르기의 붓에 묻은 색(대칭 자리마다 · 도장 칸마다)
    private Dictionary<(int Variant, Point Offset), Color32>? _smudgeCarry;

    private static double NowMs => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    /// <summary>손떨림 보정을 쓰는 끌어 그리는 도구.</summary>
    internal static bool UsesStabilizer(ToolKind t)
        => t is ToolKind.Pencil or ToolKind.Brush or ToolKind.GradientPencil or ToolKind.ShapePen or ToolKind.Eraser or ToolKind.Dodge or ToolKind.Dither
            or ToolKind.ReplaceBrush or ToolKind.Smudge;

    /// <summary>커서·Shift 직선 미리보기에 쓸 도장(브러시 도구 = 고른 브러시의 모양·크기).</summary>
    private BrushFootprint CursorBrush
        => _ctx.Tool switch
        {
            ToolKind.Brush => BrushFootprint.Get(_ctx.BrushPreset.Shape, _ctx.BrushPreset.Size),
            ToolKind.Smudge => _ctx.SmudgeBrush,
            _ => _ctx.Brush,
        };

    /// <summary>펜이면 필압(0~1), 그 밖은 1.</summary>
    private static float PressureOf(PointerPoint pt, IPointer pointer)
        => pointer.Type == PointerType.Pen ? Math.Clamp(pt.Properties.Pressure, 0f, 1f) : 1f;

    /// <summary>포인터 속도(화면 px/ms, 부드럽게)와 필압·펜 기울기(곧게 0 ~ 60° 이상 눕힘 1)·기운 쪽·돌림을 갱신한다(펜이 아니면 기울기·돌림 0).</summary>
    private void TrackPointer(PointerPoint pt, IPointer pointer, bool reset)
    {
        _pressure = PressureOf(pt, pointer);
        bool pen = pointer.Type == PointerType.Pen;
        double tx = pen ? pt.Properties.XTilt : 0, ty = pen ? pt.Properties.YTilt : 0;
        _tilt = (float)Math.Min(1, Math.Sqrt(tx * tx + ty * ty) / 60);
        _tiltDirection = Math.Atan2(ty, tx);
        _twist = pen ? pt.Properties.Twist * Math.PI / 180 : 0;
        double now = NowMs;
        if (reset || _speedLast is not { } last)
        {
            _speed = 0;
            _speedLast = (pt.Position, now);
            return;
        }
        double dt = now - last.Ms;
        if (dt <= 0) return;
        var d = pt.Position - last.Screen;
        double inst = Math.Sqrt(d.X * d.X + d.Y * d.Y) / dt;
        _speed = _speed * 0.6 + inst * 0.4;
        _speedLast = (pt.Position, now);
    }

    // ───────────── 획 시작·잇기·마치기(끌어 그리는 도구 공통) ─────────────

    /// <summary>끌어 그리는 획의 첫 점(이미지 좌표 <paramref name="at"/>): 손떨림 보정을 켜 두었으면 보정을 시작한다.</summary>
    private void BeginStrokeTracking(Point px, Avalonia.Point at)
    {
        _strokePx = px;
        StopStabilizer();
        if (_ctx.Stabilizer <= 0 || !UsesStabilizer(_strokeTool)) return;
        _stabilizer = new StrokeStabilizer(_ctx.Stabilizer, at.X, at.Y, NowMs);
        _stabilizerTarget = (at.X, at.Y);
        _stabilizerTimer ??= new DispatcherTimer { Interval = StabilizerTick };
        _stabilizerTimer.Tick -= OnStabilizerTick;
        _stabilizerTimer.Tick += OnStabilizerTick;
        _stabilizerTimer.Start();
    }

    private void OnStabilizerTick(object? sender, EventArgs e)
    {
        if (_stabilizer is not { } s || _drag != DragMode.Stroke)
        {
            StopStabilizer();
            return;
        }
        var (x, y) = s.Update(_stabilizerTarget.X, _stabilizerTarget.Y, NowMs);
        StrokeTo(x, y);
    }

    private void StopStabilizer()
    {
        _stabilizerTimer?.Stop();
        _stabilizer = null;
    }

    /// <summary>끄는 중 포인터가 이미지 좌표 <paramref name="at"/>로 옴: 보정을 거쳐(켰으면) 획을 잇는다.</summary>
    private void ContinueStroke(Avalonia.Point at)
    {
        if (_stabilizer is { } s)
        {
            _stabilizerTarget = (at.X, at.Y);
            var (x, y) = s.Update(at.X, at.Y, NowMs);
            StrokeTo(x, y);
            return;
        }
        StrokeTo(at.X, at.Y);
    }

    /// <summary>획을 마칠 때: 보정이 뒤처져 있으면 포인터까지 부드럽게 따라잡아 잇고, 브러시는 끝 가늘게를 다시 칠한다.</summary>
    private void FinishStrokeTracking()
    {
        if (_stabilizer is { } s)
        {
            _stabilizerTimer?.Stop();
            foreach (var (x, y) in s.CatchUp(_stabilizerTarget.X, _stabilizerTarget.Y).ToList()) StrokeTo(x, y);
            _stabilizer = null;
        }
        if (_brushStroke is not null) FinishBrushStroke();
    }

    /// <summary>획을 이미지 좌표 (<paramref name="x"/>, <paramref name="y"/>)까지 늘인다(브러시는 소수 좌표 그대로, 픽셀 도구는 그 칸까지).</summary>
    private void StrokeTo(double x, double y)
    {
        if (_brushStroke is { } stroke)
        {
            int added = stroke.MoveTo(new BrushInput(x, y, _pressure, _speed, _tilt, _tiltDirection, _twist));
            if (added == 0) return;
            for (int i = stroke.Dabs.Count - added; i < stroke.Dabs.Count; i++) PaintDab(stroke.Resolve(stroke.Dabs[i], _brushPrimary, _brushSecondary, null));
            _strokePx = stroke.Dabs[^1].Center;
            _ctx.NotifyPixels();
            return;
        }
        var px = new Point((int)Math.Floor(x), (int)Math.Floor(y));
        if (px == _strokePx) return;
        if (_stampTrail is not null) foreach (var p in _stampTrail.MoveTo(px, _stampDue!)) StampShapeAt(p);
        else if (_gradientStroke is not null) ContinueGradientStroke(px);
        else if (_strokeTool == ToolKind.Smudge)
        {
            var steps = Raster.Line(_strokePx, px);
            for (int i = 1; i < steps.Count; i++) SmudgeStep(steps[i - 1], steps[i]);
        }
        else foreach (var p in StrokeLine(_strokePx, px, _strokeOrthogonal).Skip(1)) StampAt(p);
        _strokePx = px;
        _ctx.NotifyPixels();
    }

    /// <summary>끌어 그리는 획의 상태를 비운다(마침·취소 공통).</summary>
    private void ResetStrokeTracking()
    {
        StopStabilizer();
        _brushStroke = null;
        _brushApplied.Clear();
        StopAirbrush();
        _smudgeCarry = null;
        _speedLast = null;
    }

    // ───────────── 브러시 ─────────────

    /// <summary>
    /// 브러시 획을 시작한다(<see cref="BeginPixelStroke"/> 다음): 오른쪽 버튼은 색을 맞바꾸고(지우개 설정이면 지움), <paramref name="from"/>(Shift+클릭 직선이면 마지막 획 끝)에서
    /// <paramref name="at"/>까지 칠한다.
    /// </summary>
    private void BeginBrushStroke(MouseButton button, Avalonia.Point from, Avalonia.Point at)
    {
        bool erase = button == MouseButton.Right && _ctx.RightButtonErases;
        _brushPrimary = erase ? Color32.Transparent : _strokeColor;
        _brushSecondary = erase ? Color32.Transparent : _strokeColor2;
        _brushApplied.Clear();
        _brushStroke = new BrushStroke(_ctx.BrushPreset, (uint)Random.Shared.Next());
        _frameBrushBlend = _brushStroke.Preset.Blend;
        // 물감 섞기: 획 시작 때 캔버스 색(이번 획이 덮기 전)을 묻힌다
        if (_brushStroke.Preset.Mix > 0) _brushStroke.Sampler = BaseAt;
        StrokeTo(from.X, from.Y);
        if (from != at)
        {
            // Shift 직선: 포인터 속도 없이 곧게
            _speed = 0;
            StrokeTo(at.X, at.Y);
        }
        _ctx.NotifyPixels();
        StartAirbrush();
    }

    /// <summary>
    /// 도장 하나를 칠한다: 칸마다(대칭 자리 포함) 획 시작 때 색 위에 섞기 모드로 — 보통은 그 칸의 가장 큰 불투명도로, 겹쳐 진해지기면 쌓아서
    /// (<see cref="BrushComposite.Combine"/>).
    /// </summary>
    private void PaintDab(ResolvedDab dab)
    {
        var preset = _brushStroke!.Preset;
        _brushStroke.Cells(dab, _brushCells);
        if (_brushCells.Count == 0) return;
        var img = _ctx.EditImage!;
        var clip = _ctx.Selection.Clip;
        bool simple = !_tiledMode && !_ctx.MirrorX && !_ctx.MirrorY;
        byte cap = BrushComposite.ToByte(dab.Cap);
        foreach (var (cell, coverage) in _brushCells)
        {
            byte a = BrushComposite.ToByte(coverage);
            if (a == 0) continue;
            if (simple) Paint(cell);
            else foreach (var m in Targets([cell])) Paint(m);

            void Paint(Point m)
            {
                if (clip is { } c && !c.Contains(m) || !CanPaint(img, m)) return;
                byte? had = _brushApplied.TryGetValue(m, out var previous) ? previous : null;
                if (BrushComposite.Combine(preset, had, a, cap) is not { } alpha) return;
                _brushApplied[m] = alpha;
                Put(img, m, BrushComposite.Apply(BaseAt(m), dab.Color, alpha, preset.Blend));
                RecordOp(img, m, dab.Color.A == 0 ? new PixelOp(PixelOpKind.BrushErase, new Color32(0, 0, 0, alpha))
                    : preset.Blend != BrushBlend.Normal ? new PixelOp(PixelOpKind.BrushBlend, dab.Color.WithAlpha((byte)((dab.Color.A * alpha + 127) / 255)))
                    : alpha == 255 ? new PixelOp(PixelOpKind.Set, dab.Color)
                    : new PixelOp(PixelOpKind.BrushOver, dab.Color.WithAlpha((byte)((dab.Color.A * alpha + 127) / 255))));
            }
        }
    }

    /// <summary>획을 마칠 때: 끝 가늘게를 쓰는 브러시는 획 길이를 알았으니 처음부터 다시 칠한다(같은 무작위 값).</summary>
    private void FinishBrushStroke()
    {
        StopAirbrush();
        var stroke = _brushStroke!;
        if (!stroke.Preset.NeedsFinish || stroke.Dabs.Count == 0) return;
        var img = _ctx.EditImage!;
        foreach (var m in _brushApplied.Keys) Put(img, m, BaseAt(m));
        _brushApplied.Clear();
        _frameOps?.Clear();
        stroke.ResetMix();
        double total = stroke.Length;
        foreach (var dab in stroke.Dabs) PaintDab(stroke.Resolve(dab, _brushPrimary, _brushSecondary, total));
        _ctx.NotifyPixels();
    }

    // ───────────── 에어브러시 ─────────────

    private DispatcherTimer? _airbrushTimer;
    private double _airbrushLast, _airbrushDue;

    /// <summary>에어브러시 브러시면 누르고 있는 동안 멈춘 자리에도 계속 뿌리는 타이머를 켠다(초당 <see cref="BrushPreset.AirbrushRate"/>번).</summary>
    private void StartAirbrush()
    {
        if (_brushStroke is not { Preset.Airbrush: true }) return;
        _airbrushLast = NowMs;
        _airbrushDue = 0;
        _airbrushTimer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _airbrushTimer.Tick -= OnAirbrushTick;
        _airbrushTimer.Tick += OnAirbrushTick;
        _airbrushTimer.Start();
    }

    private void StopAirbrush() => _airbrushTimer?.Stop();

    private void OnAirbrushTick(object? sender, EventArgs e)
    {
        if (_brushStroke is not { } stroke || _drag != DragMode.Stroke)
        {
            StopAirbrush();
            return;
        }
        double now = NowMs;
        _airbrushDue += (now - _airbrushLast) * stroke.Preset.AirbrushRate / 1000;
        _airbrushLast = now;
        int places = (int)_airbrushDue;
        if (places <= 0) return;
        _airbrushDue -= places;
        int added = stroke.Hold(Math.Min(places, 8));
        for (int i = stroke.Dabs.Count - added; i < stroke.Dabs.Count; i++) PaintDab(stroke.Resolve(stroke.Dabs[i], _brushPrimary, _brushSecondary, null));
        _ctx.NotifyPixels();
    }

    // ───────────── 문지르기 ─────────────

    /// <summary>대칭 자리(축 뒤집기 조합): 원래 자리, 좌우, 상하, 둘 다.</summary>
    private List<(bool X, bool Y)> MirrorVariants()
    {
        var list = new List<(bool, bool)> { (false, false) };
        if (_ctx.MirrorX) list.Add((true, false));
        if (_ctx.MirrorY) list.Add((false, true));
        if (_ctx.MirrorX && _ctx.MirrorY) list.Add((true, true));
        return list;
    }

    /// <summary>문지르기 획 시작: 섞어 문지르기면 누른 곳 도장 칸의 색을 붓에 묻힌다.</summary>
    private void BeginSmudge(Point at)
    {
        _smudgeCarry = null;
        if (_ctx.SmudgeMode != SmudgeMode.Blend) return;
        var img = _ctx.EditImage!;
        var axes = _ctx.MirrorAxes;
        var variants = MirrorVariants();
        _smudgeCarry = new Dictionary<(int, Point), Color32>();
        for (int v = 0; v < variants.Count; v++)
            foreach (var o in _ctx.SmudgeBrush.Offsets)
                _smudgeCarry[(v, o)] = PixelAt(img, Wrap(axes.Flip(new Point(at.X + o.X, at.Y + o.Y), variants[v].X, variants[v].Y)));
    }

    /// <summary>
    /// 문지르기 한 걸음(<paramref name="from"/> → 이웃 칸 <paramref name="to"/>): 문지르기는 붓에 묻은 색을 세기(필압 반영, 가장자리로 갈수록 약하게)만큼
    /// 섞어 바른 뒤 붓 색을 바른 색으로 바꾸고(포토샵 손가락 도구처럼 끄는 방향으로 색이 끌려감), 픽셀 밀기는 도장 안 픽셀을 그대로 한 칸 옮긴다.
    /// 대칭 자리는 뒤집어 같은 일을 한다.
    /// </summary>
    private void SmudgeStep(Point from, Point to)
    {
        var img = _ctx.EditImage!;
        var clip = _ctx.Selection.Clip;
        var axes = _ctx.MirrorAxes;
        var brush = _ctx.SmudgeBrush;
        var offsets = brush.Offsets;
        var variants = MirrorVariants();
        float amount = Smudge.StepAmount(_ctx.SmudgeStrength, brush.Size, _pressure);
        double center = (brush.Size - 1) / 2.0 - brush.Start;
        var moved = new Color32[offsets.Count];
        for (int v = 0; v < variants.Count; v++)
        {
            var (fx, fy) = variants[v];
            Point At(Point center, Point o) => Wrap(axes.Flip(new Point(center.X + o.X, center.Y + o.Y), fx, fy));
            bool Writable(Point m) => (clip is not { } c || c.Contains(m)) && CanPaint(img, m);
            if (_smudgeCarry is { } carry)
            {
                for (int i = 0; i < offsets.Count; i++)
                {
                    var m = At(to, offsets[i]);
                    if (!Writable(m)) continue;
                    var key = (v, offsets[i]);
                    float a = amount * Smudge.Falloff(offsets[i].X - center, offsets[i].Y - center, brush.Size);
                    var mixed = Smudge.Mix(PixelAt(img, m), carry.TryGetValue(key, out var held) ? held : PixelAt(img, m), a);
                    Put(img, m, mixed);
                    carry[key] = mixed;
                }
                continue;
            }
            // 밀기: 옮기기 전 색을 먼저 모두 읽고(겹치는 칸을 덮어쓰기 전에) 한 칸 옮겨 쓴다.
            for (int i = 0; i < offsets.Count; i++) moved[i] = PixelAt(img, At(from, offsets[i]));
            for (int i = 0; i < offsets.Count; i++)
            {
                var m = At(to, offsets[i]);
                if (Writable(m)) Put(img, m, moved[i]);
            }
        }
    }

    // ───────────── 올가미 채우기 ─────────────

    /// <summary>올가미 채우기를 마친다: 끈 자취로 닫은 다각형(<see cref="PixelMask.Polygon"/>) 안을 획 색으로 칠한다. 끌지 않았으면 아무것도 칠하지 않는다.</summary>
    private void EndLassoFill()
    {
        if (_dragMoved && _lassoPath.Count > 2)
        {
            var mask = PixelMask.Polygon(_lassoPath);
            var b = mask.Bounds;
            var cells = new List<Point>();
            for (int y = b.Top; y < b.Bottom; y++)
                for (int x = b.Left; x < b.Right; x++)
                    if (mask.Contains(x, y)) cells.Add(new Point(x, y));
            Plot(_ctx.EditImage!, Targets(cells), _strokeColor, _ctx.Selection.Clip);
            _ctx.NotifyPixels();
            EndPixelStroke();
        }
        else
        {
            _ctx.CancelStroke();
            _strokeBase = null;
            EndFrameRecord();
        }
        _lassoPath.Clear();
        _lassoPreview = null;
    }
}
