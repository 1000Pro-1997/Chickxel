using System.Numerics;
using Vector = Avalonia.Vector;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 3D 오브젝트 레이어 화면(손잡이 모양·잡기는 공용 Gizmo — 이미지 옮기기·애니메이션 무대와 같음): 3D 도구(옮기기·돌리기·크기·중심)로 끌면 지금 프레임의 변형(중심 도구는 모든 프레임의 회전·크기 중심)이 바뀐다.
// 옮기기·중심은 애니메이션 무대처럼 축 화살표(X 빨강·Y 초록·Z 파랑 — 월드 축을 지금 카메라로 비춘 방향)와 가운데 네모(화면 평면),
// 크기는 모델 자체 축 끝의 네모 손잡이(그 축만)와 가운데 네모(고르게),
// 돌리기는 3D 미리보기와 같은 공용 손잡이(ModelOrbitGizmo): 모델 축 둘레 X·Y 고리(모델과 함께 돎)와 바깥 Z 고리, 그 밖은 자유 회전, 축 표시(누르면 그 축 쪽에서 본 방향),
// 해·빛 앞뒤 막대(레이어의 빛 — 모든 프레임을 다시 그림).
// 끄는 동안은 작업 스레드에서 그린 그림을 셀 대신 보이고(SpriteProject.SetModelPreview), 떼면 한 번 그려 실행취소 한 단계로 넣는다.
public sealed partial class PixelCanvas
{
    /// <summary>끄는 중인 3D 변형: 레이어·프레임, 시작 변형·모델, 시작 화면 자리, 잡은 손잡이, 지금 변형, 중심 도구로 옮긴 만큼(월드), 바꾼 빛, 미리 보기 그리기 순번·취소.</summary>
    private sealed class ModelDragState(Layer layer, int frame, ModelTransform start, Point startScreen, GizmoHandle handle)
    {
        public Layer Layer { get; } = layer;
        public int Frame { get; } = frame;
        public ModelTransform Start { get; } = start;
        /// <summary>끌기를 시작한 때의 모델(그 사이 바뀌면 미리 보기를 버림).</summary>
        public ModelObject? StartModel { get; } = layer.Model;
        public Point StartScreen { get; } = startScreen;
        public GizmoHandle Handle { get; } = handle;
        public ModelTransform Current { get; set; } = start;
        public Vector3 PivotMove { get; set; }
        /// <summary>돌리기 도구로 빛을 바꿨으면 그 빛으로 그리는 모델(떼면 모든 프레임을 다시 그림).</summary>
        public ModelObject? Lit { get; set; }
        /// <summary>돌리기 도구의 빛 자리(앞뒤 막대·노란 원 안 비율·방향).</summary>
        public double LightPlane { get; set; }
        public double LightFraction { get; set; }
        public double LightTurn { get; set; }
        /// <summary>미리 보기를 레이어 둘레까지 넓혀 그린 것(레이어 밖으로 나간 부분을 보이려고)과 그 폭.</summary>
        public WriteableBitmap? Overflow { get; set; }
        public int OverflowMargin { get; set; }
        public int Version { get; set; }
        public CancellationTokenSource? Render { get; set; }
    }

    private ModelDragState? _modelDrag;
    private GizmoHandle _modelHover;
    private ModelOrbitGizmo? _orbit;
    /// <summary>빛이 정면·정뒤라 해 방향이 없을 때 쓸 마지막 방향(라디안).</summary>
    private double _orbitLightTurn = Math.PI / 2;

    /// <summary>크기: 화면 100px마다 e배.</summary>
    private const float ModelScalePerPixel = 0.01f;
    /// <summary>
    /// 손잡이 틀: 오브젝트 축 화면 자리, 카메라 축(오른쪽·위·카메라 쪽 — 월드 단위 벡터), 월드 1이 셀 몇 px인지. 3D 레이어가 아니면 null.
    /// </summary>
    private (Avalonia.Point Center, Vector3 Right, Vector3 Up, Vector3 Back, float PixelsPerUnit)? ModelFrame(Layer layer, ModelTransform t)
    {
        if (layer.Model is not { } model) return null;
        var pivot = model.ProjectPivot(t, layer.PartSize);
        var (right, up, back, ppu) = model.ScreenAxes(layer.PartSize);
        // 자리 있는 레이어를 고르면 캔버스 그림 = 그 레이어의 셀(왼쪽 위 = (0, 0))
        return (ImageToScreen(pivot.X, pivot.Y), right, up, back, ppu);
    }

    /// <summary>월드 축 <paramref name="axis"/>의 화면 방향(길이 = 화면과 나란한 정도, 0~1 — 화면 y는 아래).</summary>
    private static Vector ScreenDir(Vector3 axis, Vector3 right, Vector3 up) => new(Vector3.Dot(axis, right), -Vector3.Dot(axis, up));

    private static Vector3 WorldAxis(int i) => i switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };

    /// <summary>축 손잡이의 세 축: 크기 도구 = 모델 자체 축(지금 회전을 입힘), 그 밖 = 월드 축.</summary>
    private static Vector3[] GizmoAxes(ModelTool tool, ModelTransform t)
        => tool == ModelTool.Scale
            ? [Vector3.Transform(Vector3.UnitX, t.Orientation), Vector3.Transform(Vector3.UnitY, t.Orientation), Vector3.Transform(Vector3.UnitZ, t.Orientation)]
            : [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];

    /// <summary>축 손잡이 세 축의 화면 방향과 카메라 쪽 정도(먼 축부터 그리게).</summary>
    private static (Vector[] Dirs, float[] Depth) GizmoDirs(Vector3[] axes, Vector3 right, Vector3 up, Vector3 back)
        => ([.. axes.Select(a => ScreenDir(a, right, up))], [.. axes.Select(a => Vector3.Dot(a, back))]);

    /// <summary>화면 자리 <paramref name="screen"/>에 있는 3D 축 손잡이(옮기기·크기·중심 도구 — 돌리기는 <see cref="Orbit"/>).</summary>
    private GizmoHandle ModelHandleAt(Point screen)
    {
        if (_ctx.ModelTool == ModelTool.Rotate || _ctx.Project is not { } p || _ctx.CurrentModelLayer is not { } layer) return GizmoHandle.None;
        var t = p.GetModelTransform(layer, _ctx.CurrentFrame);
        if (ModelFrame(layer, t) is not var (c, right, up, back, _)) return GizmoHandle.None;
        return Gizmo.HitAxes(new Avalonia.Point(screen.X, screen.Y), c, GizmoDirs(GizmoAxes(_ctx.ModelTool, t), right, up, back).Dirs);
    }

    /// <summary>돌리기 도구의 공용 3D 돌리기·빛 손잡이(3D 미리보기와 같음).</summary>
    private ModelOrbitGizmo Orbit
    {
        get
        {
            if (_orbit is not null) return _orbit;
            _orbit = new ModelOrbitGizmo();
            // 모델 공간에서 돈 만큼 — 시작 자세 앞에 붙임(모델 축 둘레로 돎)
            _orbit.Turned += turn =>
            {
                if (_modelDrag is { } d) SetDragTransform(d, d.Start.WithOrientation(Quaternion.Concatenate(turn, d.Start.Orientation)));
            };
            _orbit.Faced += FaceModel;
            _orbit.LightMoved += (x, y) =>
            {
                if (_modelDrag is not { } d) return;
                double fraction = d.LightFraction, turn = d.LightTurn;
                ModelOrbitGizmo.MoveSun(x, y, ref fraction, ref turn);
                (d.LightFraction, d.LightTurn) = (fraction, turn);
                ApplyDragLight(d);
            };
            _orbit.LightDepthMoved += degrees =>
            {
                if (_modelDrag is not { } d) return;
                d.LightPlane = Math.Clamp(degrees, 0, 180);
                ApplyDragLight(d);
            };
            return _orbit;
        }
    }

    /// <summary>
    /// 돌리기 손잡이를 지금 레이어에 맞춘다: 축 = 모델 공간에서 본 카메라 축(변형 <paramref name="t"/>의 회전을 되돌림 — 고리가 모델과 함께 돎),
    /// 빛 = 끄는 중이면 그 자리, 아니면 레이어 빛의 원기둥 자리. 손잡이 가운데(모델 회전 중심의 화면 자리)를 돌려준다(3D 레이어가 아니면 null).
    /// </summary>
    private Avalonia.Point? SyncOrbit(Layer layer, ModelTransform t, ModelDragState? drag)
    {
        if (layer.Model is not { } model || ModelFrame(layer, t) is not var (c, right, up, back, _)) return null;
        Orbit.ShowLight = model.Render.LightMode != ModelLightMode.None;
        var inverse = Quaternion.Inverse(t.Orientation);
        Orbit.SetAxes(Vector3.Transform(right, inverse), Vector3.Transform(up, inverse), Vector3.Transform(back, inverse));
        if (drag is { Lit: not null } lit) Orbit.SetLight(lit.LightPlane, lit.LightFraction, lit.LightTurn);
        else
        {
            var r = model.Render;
            var (plane, fraction, turn) = ModelOrbitGizmo.LightPlace(r.LightYaw, r.LightPitch, r.LightBack);
            if (turn is { } known) _orbitLightTurn = known;
            Orbit.SetLight(plane, fraction, _orbitLightTurn);
        }
        return c;
    }

    /// <summary>끄는 중 바뀐 변형을 미리 보기로 그린다(그대로면 아무것도 안 함).</summary>
    private void SetDragTransform(ModelDragState d, ModelTransform t)
    {
        t = t.Sanitized();
        if (t == d.Current || d.Layer.Model is null) return;
        d.Current = t;
        _dragMoved = true;
        RequestModelPreview(d, d.Lit ?? d.Layer.Model);
        InvalidateVisual();
    }

    /// <summary>돌리기 도구로 끈 빛 자리를 모델의 빛으로 넣고 미리 보기를 그린다(방향이 없는 자리면 빛은 그대로).</summary>
    private void ApplyDragLight(ModelDragState d)
    {
        if (d.Layer.Model is not { } model) return;
        Orbit.SetLight(d.LightPlane, d.LightFraction, d.LightTurn);
        _orbitLightTurn = d.LightTurn;
        if (ModelOrbitGizmo.WithLight(model.Render, d.LightPlane, d.LightFraction, d.LightTurn) is not { } render) return;
        d.Lit = model with { Render = render };
        _dragMoved = true;
        RequestModelPreview(d, d.Lit);
        InvalidateVisual();
    }

    /// <summary>
    /// 축 표시를 누름: 회전을, 카메라가 그 축 쪽(가로 <paramref name="yaw"/>·세로 <paramref name="pitch"/>, 화면 회전 0)에서 본 모습이 되게 바꾼다
    /// (3D 미리보기에서 같은 축을 누른 것과 같은 모습, '적용할 프레임'마다 같은 회전, 실행취소 한 단계).
    /// </summary>
    private void FaceModel(double yaw, double pitch)
    {
        if (_modelDrag is not { } d || d.Layer.Model is not { } model || !ReferenceEquals(_ctx.CurrentModelLayer, d.Layer)) return;
        var (fr, fu, fb) = GizmoTurn.CameraAxes(yaw, pitch, 0);
        var (right, up, back, _) = model.ScreenAxes(d.Layer.PartSize);
        // 모델 v를 돌린 v·R을 레이어 카메라로 본 것 = v를 그 카메라로 본 것: R = Fᵀ·L(행 = 카메라 축)
        static Matrix4x4 Rows(Vector3 a, Vector3 b, Vector3 c) => new(a.X, a.Y, a.Z, 0, b.X, b.Y, b.Z, 0, c.X, c.Y, c.Z, 0, 0, 0, 0, 1);
        var turn = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(Rows(fr, fu, fb)) * Rows(right, up, back)));
        _ctx.EditModelTransforms((_, t) => t.WithOrientation(turn));
        InvalidateVisual();
    }

    /// <summary>마우스가 올라간 3D 손잡이를 바꾼다(노랗게).</summary>
    private void UpdateModelHover(Point screen)
    {
        if (_ctx.ModelTool == ModelTool.Rotate)
        {
            var center = _ctx.IsModelSelected && _ctx.Project is { } p && _ctx.CurrentModelLayer is { } layer
                ? SyncOrbit(layer, p.GetModelTransform(layer, _ctx.CurrentFrame), null)
                : null;
            if (Orbit.Hover(center is null ? null : new Avalonia.Point(screen.X, screen.Y), center ?? default)) InvalidateVisual();
            return;
        }
        var hover = _ctx.IsModelSelected ? ModelHandleAt(screen) : GizmoHandle.None;
        if (hover == _modelHover) return;
        _modelHover = hover;
        InvalidateVisual();
    }

    /// <summary>3D 도구 끌기 시작(왼쪽 버튼만). 잠긴 레이어면 알리고 false.</summary>
    private bool BeginModelDrag(MouseButton button, Point screen)
    {
        if (button != MouseButton.Left || _ctx.Project is not { } p || _ctx.CurrentModelLayer is not { } layer) return false;
        if (p.IsLayerLocked(layer))
        {
            Message?.Invoke(this, UiStrings.Model3D_Locked);
            return false;
        }
        _ctx.CommitFloating();
        var start = p.GetModelTransform(layer, _ctx.CurrentFrame);
        var d = _modelDrag = new ModelDragState(layer, _ctx.CurrentFrame, start, screen, ModelHandleAt(screen));
        if (_ctx.ModelTool == ModelTool.Rotate)
        {
            var r = layer.Model!.Render;
            var (plane, fraction, turn) = ModelOrbitGizmo.LightPlace(r.LightYaw, r.LightPitch, r.LightBack);
            (d.LightPlane, d.LightFraction, d.LightTurn) = (plane, fraction, turn ?? _orbitLightTurn);
            // 축 표시를 누르면 바로 넣고 끌지 않음
            if (SyncOrbit(layer, start, null) is not { } c || !Orbit.Press(new Avalonia.Point(screen.X, screen.Y), c, (_mods & KeyModifiers.Shift) != 0))
            {
                _modelDrag = null;
                return false;
            }
        }
        _modelHover = d.Handle;
        _drag = DragMode.Model3D;
        return true;
    }

    /// <summary>끄는 중: 잡은 손잡이·도구대로 변형을 바꾸고 미리 보기를 작업 스레드에서 그린다(앞서 그리던 것은 취소).</summary>
    private void DragModel(Point screen)
    {
        if (_modelDrag is not { } d || d.Layer.Model is not { } model || ModelFrame(d.Layer, d.Start) is not var (c, right, up, back, ppu)) return;
        bool shift = (_mods & KeyModifiers.Shift) != 0;
        // 화면에서 끈 거리(px)
        double sx = screen.X - d.StartScreen.X, sy = screen.Y - d.StartScreen.Y;
        var s = d.Start;
        ModelTransform t;
        switch (_ctx.ModelTool)
        {
            case ModelTool.Move:
                t = s with { Position = s.Position + DragWorldDelta(d.Handle, shift, sx, sy, right, up, ppu) };
                break;
            case ModelTool.Pivot:
            {
                // 중심만 옮긴다(그림은 그대로 — 떼면 한 번에 넣음)
                var move = DragWorldDelta(d.Handle, shift, sx, sy, right, up, ppu);
                if (move == d.PivotMove) return;
                d.PivotMove = move;
                _dragMoved = true;
                InvalidateVisual();
                return;
            }
            case ModelTool.Rotate:
                // 공용 3D 돌리기·빛 손잡이(3D 미리보기와 같음, Shift = 칸에 붙임) — 바뀐 것은 손잡이 알림으로 들어옴
                Orbit.Drag(new Avalonia.Point(screen.X, screen.Y), shift);
                return;
            default:
            {
                int axis = Gizmo.AxisIndex(d.Handle);
                if (axis >= 0)
                {
                    // 모델 축 손잡이: 그 축의 화면 방향으로 끈 만큼(바깥쪽 = 크게) 그 축만
                    var dir = ScreenDir(GizmoAxes(ModelTool.Scale, s)[axis], right, up);
                    double along = dir.Length < 1e-3 ? 0 : (sx * dir.X + sy * dir.Y) / dir.Length;
                    var factor = Vector3.One;
                    factor[axis] = MathF.Exp((float)along * ModelScalePerPixel);
                    t = s with { Scale = s.Scale * factor };
                }
                else t = s with { Scale = s.Scale * MathF.Exp((float)(sx - sy) * ModelScalePerPixel) };
                break;
            }
        }
        t = t.Sanitized();
        if (t == d.Current) return;
        d.Current = t;
        _dragMoved = true;
        RequestModelPreview(d, model);
        InvalidateVisual();
    }

    /// <summary>
    /// 화면에서 끈 만큼(<paramref name="sx"/>·<paramref name="sy"/> 화면 px)을 월드 옮김으로: 축 손잡이 = 그 월드 축으로만(축이 화면과 덜 나란할수록 더 많이),
    /// 가운데 네모·빈 곳 = 화면 평면, 빈 곳 + Shift = 끈 방향과 가장 나란한 축 하나로.
    /// </summary>
    private Vector3 DragWorldDelta(GizmoHandle handle, bool shift, double sx, double sy, Vector3 right, Vector3 up, float ppu)
    {
        Vector[] dirs = [ScreenDir(Vector3.UnitX, right, up), ScreenDir(Vector3.UnitY, right, up), ScreenDir(Vector3.UnitZ, right, up)];
        // 셀 픽셀로 끈 만큼
        var cell = new Vector(sx / _zoom, sy / _zoom);
        var (_, axis) = Gizmo.Constrain(cell, handle, shift, dirs);
        if (axis < 0) return (right * (float)cell.X - up * (float)cell.Y) / ppu;
        var d = dirs[axis];
        double len2 = d.X * d.X + d.Y * d.Y;
        return len2 < 1e-4 ? Vector3.Zero : WorldAxis(axis) * ((float)((cell.X * d.X + cell.Y * d.Y) / len2) / ppu);
    }

    private void RequestModelPreview(ModelDragState d, ModelObject model)
    {
        d.Render?.Cancel();
        var cts = d.Render = new CancellationTokenSource();
        int version = ++d.Version;
        var (t, size, project) = (d.Current, d.Layer.PartSize, _ctx.Project);
        // 레이어 둘레까지 넓혀 그려, 레이어 안은 셀 대신 보이고 밖으로 나간 부분은 따로 그린다(놓으면 레이어가 그만큼 넓어짐)
        Task.Run(() =>
        {
            var (image, m) = model.RenderOverflow(t, size, cts.Token);
            return (Cel: image.Crop(new Rectangle(m, m, size.Width, size.Height)), Whole: image, Margin: m);
        }, cts.Token).ContinueWith(task =>
        {
            if (task.Status != TaskStatus.RanToCompletion) return;
            Dispatcher.UIThread.Post(() =>
            {
                // 그 사이 다른 그림을 요청했거나 끌기가 끝났거나 문서가 바뀌었으면 버린다
                if (!ReferenceEquals(_modelDrag, d) || d.Version != version || !ReferenceEquals(_ctx.Project, project) || project is null) return;
                if (!ReferenceEquals(d.Layer.Model, d.StartModel) || project.IndexOf(d.Layer) < 0 || d.Frame >= project.Frames.Count) return;
                var (cel, whole, m) = task.Result;
                d.Overflow?.Dispose();
                d.Overflow = ImageUtil.ToBitmap(whole);
                d.OverflowMargin = m;
                project.SetModelPreview(d.Layer, d.Frame, cel);
                InvalidateVisual();
            });
        }, TaskScheduler.Default);
    }

    /// <summary>끌기 끝: 바뀐 변형(또는 빛)으로 한 번 그려 실행취소 한 단계로 넣는다(그대로면 미리 보기만 지움).</summary>
    private void EndModelDrag()
    {
        if (_modelDrag is not { } d) return;
        _modelDrag = null;
        _orbit?.Release();
        d.Render?.Cancel();
        d.Overflow?.Dispose();
        UpdateModelHover(_mouseScreen);
        if (_ctx.Project is not { } p) return;
        if (d.Lit is { } lit && ReferenceEquals(d.Layer.Model, d.StartModel) && p.IndexOf(d.Layer) >= 0)
        {
            // 빛은 모든 프레임에 같으니 모든 프레임을 다시 그린다
            _ctx.Structural(() => p.SetModelObject(d.Layer, lit, d.Layer.PartSize));
            InvalidateVisual();
            return;
        }
        if (_ctx.ModelTool == ModelTool.Pivot && d.Current == d.Start)
        {
            // 화면에서 옮긴 중심(월드) → 쉬는 자세의 중심(이 프레임의 크기·회전을 되돌림)
            if (d.PivotMove != Vector3.Zero && d.Layer.Model is { } m && p.IndexOf(d.Layer) >= 0 && Matrix4x4.Invert(d.Start.Linear, out var inverse))
                _ctx.Structural(() => p.SetModelPivot(d.Layer, m.Pivot + Vector3.Transform(d.PivotMove, inverse)));
            InvalidateVisual();
            return;
        }
        if (d.Current == d.Start || d.Layer.Model is not { } model || p.IndexOf(d.Layer) < 0 || d.Frame >= p.Frames.Count)
        {
            p.SetModelPreview(d.Layer, d.Frame, null);
            InvalidateVisual();
            return;
        }
        // '적용할 프레임'마다 끈 만큼 더한다(지금 프레임은 끈 모습 그대로, 다른 프레임은 움직임을 지킨 채 같은 만큼 옮기기·돌리기·키우기).
        // 레이어 밖으로 나갔으면 레이어를 넓혀 잘리지 않게
        var (s, c) = (d.Start, d.Current);
        bool turned = s.Orientation != c.Orientation;
        var turn = Quaternion.Concatenate(Quaternion.Inverse(s.Orientation), c.Orientation);
        var grow = c.Scale / s.Scale;
        bool done = ReferenceEquals(_ctx.CurrentModelLayer, d.Layer) && _ctx.EditModelTransforms((f, t) => f == d.Frame ? c
            : (turned ? t.WithOrientation(Quaternion.Concatenate(t.Orientation, turn)) : t) with { Position = t.Position + c.Position - s.Position, Scale = t.Scale * grow });
        if (!done) p.SetModelPreview(d.Layer, d.Frame, null);
        InvalidateVisual();
    }

    /// <summary>끌기 취소(미리 보기를 지우고 변형은 그대로).</summary>
    private void CancelModelDrag()
    {
        if (_modelDrag is not { } d) return;
        _modelDrag = null;
        _drag = DragMode.None;
        _orbit?.Release();
        d.Render?.Cancel();
        d.Overflow?.Dispose();
        _ctx.Project?.SetModelPreview(d.Layer, d.Frame, null);
        InvalidateVisual();
    }

    /// <summary>레이어 영역(점선)과 지금 3D 도구의 손잡이(옮기기·중심 = 월드 축 화살표, 크기 = 모델 축 네모 손잡이, 둘 다 가운데 네모; 돌리기 = 공용 돌리기·빛 손잡이).</summary>
    private void DrawModelGizmo(DrawingContext g)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentModelLayer is not { } layer || layer.Model is null) return;
        var r = ImageToScreen(new Rectangle(Point.Empty, layer.PartSize));
        var box = new Rect(r.X - 0.5, r.Y - 0.5, r.Width + 1, r.Height + 1);
        g.DrawRectangle(null, PartFaintPen, box);
        var drag = _modelDrag is { } d && ReferenceEquals(d.Layer, layer) ? d : null;
        if (drag is { Overflow: { } overflow })
        {
            // 끄는 중 미리 보기(레이어 둘레까지 넓혀 그린 그림): 캔버스 안은 레이어 밖으로 나간 부분만 그대로(레이어 안은 셀 미리 보기가 그림),
            // 캔버스 밖은 레이어 안팎 모두 캔버스 밖 그림 보기대로 — 다른 레이어의 캔버스 밖 그림(DrawCelOutside)과 같은 규칙
            int m = drag.OverflowMargin;
            var whole = ToRect(ImageToScreen(new Rectangle(-m, -m, overflow.PixelSize.Width, overflow.PixelSize.Height)));
            var canvas = DocCanvasScreen;
            var source = new Rect(0, 0, overflow.PixelSize.Width, overflow.PixelSize.Height);
            using (ImageUtil.Pixelated(g))
            {
                using (g.PushGeometryClip(Without(whole, ToRect(r))))
                using (g.PushClip(canvas))
                    g.DrawImage(overflow, source, whole);
                if (_outsideView != OutsideImageView.Hidden)
                    using (g.PushGeometryClip(Without(whole, canvas)))
                    using (g.PushOpacity(OutsideOpacity))
                        g.DrawImage(overflow, source, whole);
            }

            static Geometry Without(Rect area, Rect hole)
            {
                var geometry = new GeometryGroup { FillRule = FillRule.EvenOdd };
                geometry.Children.Add(new RectangleGeometry(area));
                geometry.Children.Add(new RectangleGeometry(hole));
                return geometry;
            }
        }
        var t = drag?.Current ?? p.GetModelTransform(layer, _ctx.CurrentFrame);
        if (ModelFrame(layer, t) is not var (c, right, up, back, ppu)) return;
        // 중심 도구로 끄는 중이면 옮긴 자리에
        if (drag is { PivotMove: var move } && move != Vector3.Zero)
            c += new Vector(Vector3.Dot(move, right), -Vector3.Dot(move, up)) * (ppu * _zoom);
        var hot = _modelDrag?.Handle ?? _modelHover;
        if (_ctx.ModelTool == ModelTool.Rotate)
        {
            if (SyncOrbit(layer, t, drag) is { } center) Orbit.Draw(g, center, rings: true);
        }
        else
        {
            var (dirs, depth) = GizmoDirs(GizmoAxes(_ctx.ModelTool, t), right, up, back);
            Gizmo.DrawAxes(g, c, dirs, hot, _ctx.ModelTool == ModelTool.Scale ? GizmoTip.Square : GizmoTip.Arrow, depth);
            if (_ctx.ModelTool != ModelTool.Pivot) return;
        }
        const double arm = 7;
        g.DrawLine(PivotBackPen, new Avalonia.Point(c.X - arm, c.Y), new Avalonia.Point(c.X + arm, c.Y));
        g.DrawLine(PivotBackPen, new Avalonia.Point(c.X, c.Y - arm), new Avalonia.Point(c.X, c.Y + arm));
        g.DrawLine(PartSelectedPen, new Avalonia.Point(c.X - arm, c.Y), new Avalonia.Point(c.X + arm, c.Y));
        g.DrawLine(PartSelectedPen, new Avalonia.Point(c.X, c.Y - arm), new Avalonia.Point(c.X, c.Y + arm));
    }
}
