using System.Numerics;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 3D 오브젝트 레이어 화면: 3D 도구(옮기기·돌리기·크기)로 캔버스 어디서든 끌면 지금 프레임의 변형이 바뀐다.
// 끄는 동안은 작업 스레드에서 그린 그림을 셀 대신 보이고(SpriteProject.SetModelPreview), 떼면 한 번 그려 실행취소 한 단계로 넣는다.
// 레이어 영역(점선)과 오브젝트 축(+), 돌리기 도구는 축 둘레 원, 크기 도구는 모서리 네모를 그린다.
public sealed partial class PixelCanvas
{
    /// <summary>끄는 중인 3D 변형: 레이어·프레임, 시작 변형, 시작 화면 자리, 지금 변형, 미리 보기 그리기 순번·취소.</summary>
    private sealed class ModelDragState(Layer layer, int frame, ModelTransform start, Point startScreen)
    {
        public Layer Layer { get; } = layer;
        public int Frame { get; } = frame;
        public ModelTransform Start { get; } = start;
        public Point StartScreen { get; } = startScreen;
        public ModelTransform Current { get; set; } = start;
        public int Version { get; set; }
        public CancellationTokenSource? Render { get; set; }
    }

    private ModelDragState? _modelDrag;

    /// <summary>돌리기: 화면 1px마다 도는 각(도).</summary>
    private const float ModelRotatePerPixel = 0.5f;
    /// <summary>크기: 화면 100px마다 e배.</summary>
    private const float ModelScalePerPixel = 0.01f;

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
        _modelDrag = new ModelDragState(layer, _ctx.CurrentFrame, p.GetModelTransform(layer, _ctx.CurrentFrame), screen);
        _drag = DragMode.Model3D;
        return true;
    }

    /// <summary>끄는 중: 도구대로 변형을 바꾸고 미리 보기를 작업 스레드에서 그린다(앞서 그리던 것은 취소).</summary>
    private void DragModel(Point screen)
    {
        if (_modelDrag is not { } d || d.Layer.Model is not { } model) return;
        bool shift = (_mods & KeyModifiers.Shift) != 0;
        float dx = (screen.X - d.StartScreen.X) / (float)_zoom, dy = (screen.Y - d.StartScreen.Y) / (float)_zoom;
        var (right, up, back, ppu) = model.ScreenAxes(d.Layer.PartSize);
        var s = d.Start;
        var t = _ctx.ModelTool switch
        {
            // 화면 평면으로(그림 1px = 월드 1/ppu), Shift면 위아래로 끌어 앞뒤로
            ModelTool.Move => s with { Position = s.Position + (shift ? back * -dy : right * dx - up * dy) / ppu },
            // 좌우 = 화면 세로축 둘레, 위아래 = 화면 가로축 둘레(Shift면 좌우로 시선축 둘레)
            ModelTool.Rotate => s.WithOrientation(Quaternion.Concatenate(s.Orientation, shift
                ? Quaternion.CreateFromAxisAngle(back, -dx * _zoom * ModelRotatePerPixel * MathF.PI / 180)
                : Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(up, dx * _zoom * ModelRotatePerPixel * MathF.PI / 180),
                    Quaternion.CreateFromAxisAngle(right, dy * _zoom * ModelRotatePerPixel * MathF.PI / 180)))),
            _ => s with { Scale = s.Scale * MathF.Exp((dx - dy) * _zoom * ModelScalePerPixel) },
        };
        t = t.Sanitized();
        if (t == d.Current) return;
        d.Current = t;
        _dragMoved = true;
        RequestModelPreview(d, model);
        InvalidateVisual();
    }

    private void RequestModelPreview(ModelDragState d, ModelObject model)
    {
        d.Render?.Cancel();
        var cts = d.Render = new CancellationTokenSource();
        int version = ++d.Version;
        var (t, size, project) = (d.Current, d.Layer.PartSize, _ctx.Project);
        Task.Run(() => model.RenderFrame(t, size, cts.Token), cts.Token).ContinueWith(task =>
        {
            if (task.Status != TaskStatus.RanToCompletion) return;
            Dispatcher.UIThread.Post(() =>
            {
                // 그 사이 다른 그림을 요청했거나 끌기가 끝났거나 문서가 바뀌었으면 버린다
                if (!ReferenceEquals(_modelDrag, d) || d.Version != version || !ReferenceEquals(_ctx.Project, project) || project is null) return;
                if (!ReferenceEquals(d.Layer.Model, model) || project.IndexOf(d.Layer) < 0 || d.Frame >= project.Frames.Count) return;
                project.SetModelPreview(d.Layer, d.Frame, task.Result);
            });
        }, TaskScheduler.Default);
    }

    /// <summary>끌기 끝: 바뀐 변형으로 한 번 그려 실행취소 한 단계로 넣는다(그대로면 미리 보기만 지움).</summary>
    private void EndModelDrag()
    {
        if (_modelDrag is not { } d) return;
        _modelDrag = null;
        d.Render?.Cancel();
        if (_ctx.Project is not { } p) return;
        if (d.Current == d.Start || d.Layer.Model is not { } model || p.IndexOf(d.Layer) < 0 || d.Frame >= p.Frames.Count)
        {
            p.SetModelPreview(d.Layer, d.Frame, null);
            InvalidateVisual();
            return;
        }
        var image = model.RenderFrame(d.Current, d.Layer.PartSize);
        _ctx.Structural(() => p.SetModelTransforms(d.Layer, [(d.Frame, d.Current, image)]));
        InvalidateVisual();
    }

    /// <summary>끌기 취소(미리 보기를 지우고 변형은 그대로).</summary>
    private void CancelModelDrag()
    {
        if (_modelDrag is not { } d) return;
        _modelDrag = null;
        _drag = DragMode.None;
        d.Render?.Cancel();
        _ctx.Project?.SetModelPreview(d.Layer, d.Frame, null);
        InvalidateVisual();
    }

    /// <summary>레이어 영역(점선)·오브젝트 축(+)·도구 표시(돌리기 = 원, 크기 = 모서리 네모).</summary>
    private void DrawModelGizmo(DrawingContext g)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentModelLayer is not { } layer || layer.Model is not { } model) return;
        int frame = _ctx.CurrentFrame;
        // 자리 있는 레이어를 고르면 캔버스 그림 = 그 레이어의 셀(왼쪽 위 = (0, 0))
        var r = ImageToScreen(new Rectangle(Point.Empty, layer.PartSize));
        var box = new Rect(r.X - 0.5, r.Y - 0.5, r.Width + 1, r.Height + 1);
        g.DrawRectangle(null, PartFaintPen, box);
        var t = _modelDrag is { } d && ReferenceEquals(d.Layer, layer) ? d.Current : p.GetModelTransform(layer, frame);
        var pivot = model.ProjectPivot(t, layer.PartSize);
        var c = ImageToScreen(pivot.X, pivot.Y);
        switch (_ctx.ModelTool)
        {
            case ModelTool.Rotate:
            {
                double radius = Math.Max(12, Math.Min(r.Width, r.Height) * 0.35);
                g.DrawEllipse(null, PivotBackPen, c, radius, radius);
                g.DrawEllipse(null, PartSelectedPen, c, radius, radius);
                break;
            }
            case ModelTool.Scale:
                foreach (var (x, y) in new[] { (box.Left, box.Top), (box.Right, box.Top), (box.Left, box.Bottom), (box.Right, box.Bottom) })
                    g.DrawRectangle(TransformLayerBrush, TransformHandlePen, new Rect(Math.Round(x) - 3.5, Math.Round(y) - 3.5, 7, 7));
                break;
        }
        const double arm = 7;
        g.DrawLine(PivotBackPen, new Avalonia.Point(c.X - arm, c.Y), new Avalonia.Point(c.X + arm, c.Y));
        g.DrawLine(PivotBackPen, new Avalonia.Point(c.X, c.Y - arm), new Avalonia.Point(c.X, c.Y + arm));
        g.DrawLine(PartSelectedPen, new Avalonia.Point(c.X - arm, c.Y), new Avalonia.Point(c.X + arm, c.Y));
        g.DrawLine(PartSelectedPen, new Avalonia.Point(c.X, c.Y - arm), new Avalonia.Point(c.X, c.Y + arm));
    }
}
