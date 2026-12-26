using System.Numerics;
using Vector = Avalonia.Vector;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>애니메이션 무대 도구(유니티 W·E·R처럼): 옮기기·돌리기·크기, 그리고 피벗 옮기기(그림은 제자리).</summary>
internal enum AnimTool { Move, Rotate, Scale, Pivot }

/// <summary>
/// 애니메이션 무대: 지금 프레임의 장면을 화면에 그린다 — 자리·모양은 <see cref="AnimRenderer.Layout"/>(내보내기와 같음), 그리기는 그림마다 원근 변환을 걸어
/// 화면 그리기(GPU)에 맡긴다(가까운 픽셀 — 픽셀이 네모 그대로 돌고 움직임). 끄는 동안 화면 전체를 CPU로 다시 칠하지 않게.
/// 무대(출력 범위) 밖은 어둡게 덮고, 고른 오브젝트는 테두리·피벗과 지금 도구의 손잡이(옮기기 화살표·돌리기 원·크기 손잡이). 고르기는 계층 목록에서만 —
/// 무대에서 끌면 고른 오브젝트에 지금 도구를 쓰고 지금 프레임에 키가 생긴다(<see cref="AnimObject.Set"/>). 손잡이(X·Y 화살표·크기 손잡이)를 잡으면 그 축만,
/// Shift = 옮기기는 한 축·돌리기는 15°·크기는 가로세로 같이. 가운데 단추·Space+끌기 = 화면 옮기기, 휠 = 확대·축소.
/// </summary>
internal sealed class AnimationStage : Control
{
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), 1);
    private static readonly IPen GridMajorPen = new Pen(new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)), 1);
    private static readonly IPen AxisXPen = new Pen(new SolidColorBrush(Color.FromArgb(110, 232, 80, 80)), 1);
    private static readonly IPen AxisYPen = new Pen(new SolidColorBrush(Color.FromArgb(110, 110, 200, 90)), 1);
    private static readonly IPen ChildPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 86, 156, 214)), 1);
    private static readonly IPen SelectPen = new Pen(AppTheme.AccentBrush, 1.5);
    private static readonly IPen PivotPen = new Pen(Brushes.White, 1.5);
    private static readonly IBrush VfxBrush = new SolidColorBrush(Color.FromRgb(240, 150, 70));
    private static readonly IPen VfxPen = new Pen(VfxBrush, 1.5);
    private static readonly IPen VfxLinkPen = new Pen(new SolidColorBrush(Color.FromArgb(160, 240, 150, 70)), 1, new DashStyle([3, 3], 0));
    /// <summary>VFX 붙는 자리 손잡이를 잡는 거리(DIP).</summary>
    private const double AttachGrip = 8;

    private readonly AnimationEditor _ed;
    /// <summary>오브젝트 그림의 비트맵(그림이 바뀌지 않으니 그림마다 한 번 만듦 — 장면에서 빠진 그림은 <see cref="PruneBitmaps"/>가 버림).</summary>
    private readonly Dictionary<PixelImage, WriteableBitmap> _bitmaps = new(ReferenceEqualityComparer.Instance);
    private int _bitmapLimit = 64;
    /// <summary>그림 픽셀 하나가 화면 몇 DIP인지(0 = 아직 맞추지 않음).</summary>
    private double _zoom;
    /// <summary>무대 가운데가 화면 가운데에서 떨어진 정도(DIP).</summary>
    private Vector _pan;
    private List<AnimQuad> _quads = [];
    private IReadOnlyList<AnimObject>? _dropPreview;

    /// <summary>잡은 축(None = 둘 다·크기면 가로세로 같이).</summary>
    private enum Axis { None, X, Y }
    /// <summary>손잡이 부분(마우스를 올리거나 잡으면 노랗게 — 어느 손잡이를 쥐는지 보이게).</summary>
    private bool _panning, _editing, _moved;
    private Axis _axis;
    /// <summary>마우스가 올라간 손잡이(끄는 동안은 잡은 손잡이).</summary>
    private GizmoHandle _hover;
    private Avalonia.Point _press;
    private Vector _panStart;
    private float _startX, _startY, _startRot, _startScaleX, _startScaleY;
    private Vector3 _pivotApplied;
    private Matrix4x4 _toParent = Matrix4x4.Identity;
    private double _perspectiveScale = 1;
    /// <summary>누른 때 손잡이 X·Y축의 화면 방향(<see cref="HandleAxes"/> — 끄는 동안 그대로).</summary>
    private Vector _ux = new(1, 0), _uy = new(0, -1);
    /// <summary>돌리기를 누른 때 오브젝트 X축의 화면 방향(끄는 동안 처음 기준선으로 옅게 그림).</summary>
    private Vector _rotateStart = new(1, 0);
    /// <summary>VFX 효과의 붙는 자리 손잡이를 끄는 중(그 효과 — 아니면 null), 마우스가 손잡이 위인지.</summary>
    private AnimEffect? _attachDrag;
    private bool _attachHover;

    public AnimationStage(AnimationEditor editor)
    {
        _ed = editor;
        Focusable = true;
        ClipToBounds = true;
    }

    /// <summary>
    /// 끌어 놓을 오브젝트(장면에는 아직 없음 — 놓으면 이 모습 그대로 들어감): 장면 위에 반투명으로 그리고 테두리를 두른다. null이면 지운다.
    /// </summary>
    public IReadOnlyList<AnimObject>? DropPreview
    {
        get => _dropPreview;
        set
        {
            _dropPreview = value;
            InvalidateVisual();
        }
    }

    /// <summary>지금 프레임에 보이는 그림이 화면에 꽉 차게(둘레 여백). 그림이 없으면 원점을 가운데에 4배로.</summary>
    public void Fit()
    {
        _zoom = 0;
        InvalidateVisual();
    }

    private void FitNow()
    {
        var quads = AnimRenderer.Layout(_ed.Scene, _ed.Frame, new AnimView(1, 0, 0));
        if (quads.Count == 0)
        {
            _zoom = 4;
            _pan = default;
            return;
        }
        double l = quads.Min(q => q.Corners.Min(c => c.X)), t = quads.Min(q => q.Corners.Min(c => c.Y));
        double r = quads.Max(q => q.Corners.Max(c => c.X)), b = quads.Max(q => q.Corners.Max(c => c.Y));
        _zoom = Math.Clamp(Math.Min((Bounds.Width - 80) / Math.Max(1, r - l), (Bounds.Height - 80) / Math.Max(1, b - t)), 0.05, 64);
        _pan = new Vector(-(l + r) / 2 * _zoom, -(t + b) / 2 * _zoom);
    }

    private AnimView View(double scaling) => new(_zoom * scaling, (Bounds.Width / 2 + _pan.X) * scaling, (Bounds.Height / 2 + _pan.Y) * scaling);

    public override void Render(DrawingContext g)
    {
        var scene = _ed.Scene;
        if (Bounds.Width < 2 || Bounds.Height < 2) return;
        if (_zoom <= 0) FitNow();
        // 캔버스 없음: 끝없는 바닥(배경색이 있으면 그 색) + 격자 + 원점 축
        g.FillRectangle(scene.Background.A > 0 ? new SolidColorBrush(scene.Background.ToColor()) : AppTheme.BackBrush, new Rect(Bounds.Size));
        DrawGrid(g);
        DrawBackdrop(g);

        // 장면: 그림마다 원근 변환(그림 픽셀 → 화면)을 걸어 비트맵을 가까운 픽셀로 그린다
        _quads = AnimRenderer.Layout(scene, _ed.ViewFrame, View(1), look: VfxLookPicker.Current);
        DrawQuads(g, _quads);
        DrawDropPreview(g, scene);
        PruneBitmaps(scene);

        // 고른 오브젝트: 테두리(자손은 옅게 — 그룹을 고르면 묶인 그림이 보이게)와 지금 도구의 손잡이
        if (_ed.Selected is { } sel)
        {
            foreach (var quad in _quads)
            {
                if (quad.IsEffect) continue;
                if (quad.Object == sel) DrawQuad(g, quad, SelectPen);
                else if (IsDescendant(scene, quad.Object, sel)) DrawQuad(g, quad, ChildPen);
            }
            if (PivotScreen(sel) is { } p)
            {
                // VFX 오브젝트: 원점(방출 자리)에 작은 표시 — 입자는 눌러 고를 수 없으니 계층·타임라인에서 고름
                if (sel.IsVfx) DrawVfxOrigin(g, p);
                var (ux, uy) = _editing ? (_ux, _uy) : HandleAxes(sel);
                DrawGizmo(g, p, ux, uy);
            }
        }
        if (_ed.SelectedVfxEffect is { } vfx && AttachScreen(vfx) is { } attach) DrawAttachHandle(g, vfx, attach);
        if (scene.Objects.Count == 0)
            AppTheme.DrawText(g, UiStrings.Anim_StageEmpty, new Avalonia.Point(12, 10), AppTheme.DimTextBrush, 12);
        else AppTheme.DrawText(g, UiStrings.Anim_StageHint, new Avalonia.Point(8, Bounds.Height - 20), AppTheme.DimTextBrush, 11);
    }

    /// <summary>끌어 놓기 미리보기: 미리보기 오브젝트만 든 장면(지금 장면의 카메라 그대로)을 반투명으로 그리고 테두리를 두른다.</summary>
    private void DrawDropPreview(DrawingContext g, AnimScene scene)
    {
        if (_dropPreview is not { Count: > 0 } preview) return;
        var ghost = new AnimScene { Fps = scene.Fps, Perspective = scene.Perspective, CameraDistance = scene.CameraDistance, Objects = [.. preview] };
        var quads = AnimRenderer.Layout(ghost, _ed.Frame, View(1));
        using (g.PushOpacity(0.6)) DrawQuads(g, quads);
        foreach (var quad in quads) DrawQuad(g, quad, SelectPen);
    }

    /// <summary>그림들을 차례로(뒤 → 앞) 그린다: 그림 픽셀 → 화면 원근 사상을 변환 행렬로 걸고, 가까운 픽셀·각진 가장자리로.</summary>
    private void DrawQuads(DrawingContext g, IReadOnlyList<AnimQuad> quads) => DrawQuads(g, quads, BitmapOf);

    /// <summary>무대와 같은 방식으로 그림들을 그린다(<paramref name="bitmapOf"/> = 그림의 비트맵 — 부르는 쪽이 모아 둠).</summary>
    internal static void DrawQuads(DrawingContext g, IReadOnlyList<AnimQuad> quads, Func<PixelImage, WriteableBitmap> bitmapOf)
    {
        using var options = g.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None, EdgeMode = EdgeMode.Aliased });
        foreach (var q in quads)
        {
            if (AnimRenderer.Homography(q.Corners, q.Image.Width, q.Image.Height) is not { } h) continue;
            // 행 우선 열벡터 사상 → Avalonia 행렬(행벡터 [u v 1] × M)
            using var transform = g.PushTransform(new Matrix(h[0], h[3], h[6], h[1], h[4], h[7], h[2], h[5], h[8]));
            using var opacity = g.PushOpacity(q.Opacity);
            var rect = new Rect(0, 0, q.Image.Width, q.Image.Height);
            g.DrawImage(bitmapOf(q.Image), rect, rect);
        }
    }

    private WriteableBitmap BitmapOf(PixelImage image)
    {
        if (!_bitmaps.TryGetValue(image, out var bmp))
        {
            bmp = ImageUtil.NewBitmap(image.Width, image.Height);
            ImageUtil.CopyToBitmap(image, bmp);
            _bitmaps[image] = bmp;
        }
        return bmp;
    }

    /// <summary>비트맵이 늘면 장면·미리보기에 더는 없는 그림의 비트맵을 버린다(실행 취소로 돌아올 그림은 다시 만듦).</summary>
    private void PruneBitmaps(AnimScene scene)
    {
        if (_bitmaps.Count <= _bitmapLimit) return;
        var live = scene.Objects.Concat(_dropPreview ?? []).SelectMany(o => o.Frames).ToHashSet(ReferenceEqualityComparer.Instance);
        if (_ed.Backdrop is { } backdrop) live.Add(backdrop);
        foreach (var image in _bitmaps.Keys.Where(i => !live.Contains(i)).ToList())
        {
            _bitmaps[image].Dispose();
            _bitmaps.Remove(image);
        }
        _bitmapLimit = Math.Max(64, _bitmaps.Count * 2);
    }

    /// <summary>
    /// 배경 그림(옵션 막대 "배경 그림" — 참고용, 그림으로 만들기·엔진 내보내기에는 없음): 가운데가 장면 점(설정 X·Y)에, 그림 픽셀 하나가 배율만큼 장면 픽셀로,
    /// 정한 불투명도로 가까운 픽셀로 그린다(확대·화면 옮기기를 따름).
    /// </summary>
    private void DrawBackdrop(DrawingContext g)
    {
        var s = App.Settings;
        if (!s.AnimBackdropShown || _ed.Backdrop is not { } image) return;
        double w = image.Width * s.AnimBackdropScale * _zoom, h = image.Height * s.AnimBackdropScale * _zoom;
        double cx = Bounds.Width / 2 + _pan.X + s.AnimBackdropX * _zoom, cy = Bounds.Height / 2 + _pan.Y + s.AnimBackdropY * _zoom;
        using (g.PushOpacity(Math.Clamp(s.AnimBackdropOpacity, 0, 100) / 100.0))
        using (ImageUtil.Pixelated(g))
            g.DrawImage(BitmapOf(image), new Rect(0, 0, image.Width, image.Height), new Rect(cx - w / 2, cy - h / 2, w, h));
    }

    private static bool IsDescendant(AnimScene scene, AnimObject o, AnimObject ancestor)
    {
        int guard = 0;
        for (var p = scene.Find(o.ParentId); p is not null && guard++ < 64; p = scene.Find(p.ParentId))
            if (p == ancestor) return true;
        return false;
    }

    private static void DrawQuad(DrawingContext g, AnimQuad quad, IPen pen)
    {
        var c = quad.Corners;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Avalonia.Point(c[0].X, c[0].Y), false);
            for (int i = 1; i < 4; i++) ctx.LineTo(new Avalonia.Point(c[i].X, c[i].Y));
            ctx.EndFigure(true);
        }
        g.DrawGeometry(null, pen, geo);
    }

    /// <summary>격자(그림 픽셀 8·64칸 — 확대에 따라 촘촘한 줄은 감춤)와 원점을 지나는 X(빨강)·Y(초록) 축.</summary>
    private void DrawGrid(DrawingContext g)
    {
        double w = Bounds.Width, h = Bounds.Height, ox = w / 2 + _pan.X, oy = h / 2 + _pan.Y;
        foreach (var (step, pen) in new[] { (8.0, GridPen), (64.0, GridMajorPen) })
        {
            double s = step * _zoom;
            if (s < 6) continue;
            for (double x = ox - Math.Ceiling(ox / s) * s; x <= w; x += s) g.DrawLine(pen, new Avalonia.Point(x, 0), new Avalonia.Point(x, h));
            for (double y = oy - Math.Ceiling(oy / s) * s; y <= h; y += s) g.DrawLine(pen, new Avalonia.Point(0, y), new Avalonia.Point(w, y));
        }
        g.DrawLine(AxisXPen, new Avalonia.Point(0, oy), new Avalonia.Point(w, oy));
        g.DrawLine(AxisYPen, new Avalonia.Point(ox, 0), new Avalonia.Point(ox, h));
    }

    /// <summary>화면 점에 맨 앞으로 보이는 오브젝트(마지막으로 그린 모습 기준 — 효과는 빼고, 없으면 null).</summary>
    public AnimObject? ObjectAt(Avalonia.Point p) => AnimRenderer.HitTest(_quads, p.X, p.Y);

    /// <summary>VFX 오브젝트 원점 표시: 피벗 둘레 주황 고리와 그 옆 불꽃 아이콘.</summary>
    private static void DrawVfxOrigin(DrawingContext g, Avalonia.Point p)
    {
        g.DrawEllipse(null, VfxPen, p, 10, 10);
        VectorIcons.Draw(g, VectorIcon.Flame, new Rect(p.X + 9, p.Y - 23, 14, 14), 14, VfxBrush, 1.8);
    }

    /// <summary>VFX 효과가 붙는 자리(주인 그림 피벗 + 붙는 자리, 주인 변형을 따름)의 화면 자리(주인이 없거나 카메라 뒤면 null).</summary>
    private Avalonia.Point? AttachScreen(AnimEffect e)
    {
        var scene = _ed.Scene;
        if (scene.Find(e.ObjectId) is not { } owner) return null;
        var world = Vector3.Transform(new Vector3((float)(owner.PivotX + e.OffsetX), (float)(owner.PivotY + e.OffsetY), 0), scene.WorldMatrix(owner, _ed.ViewFrame));
        return AnimRenderer.Project(scene, View(1), world, out var s) ? new Avalonia.Point(s.X, s.Y) : null;
    }

    /// <summary>붙는 자리 손잡이: 주인 피벗에서 점선, 주황 마름모(마우스를 올리거나 끌면 채움)와 불꽃 아이콘.</summary>
    private void DrawAttachHandle(DrawingContext g, AnimEffect e, Avalonia.Point at)
    {
        if (_ed.Scene.Find(e.ObjectId) is { } owner && PivotScreen(owner) is { } pivot && (pivot - at) is var d && Math.Abs(d.X) + Math.Abs(d.Y) > 1)
            g.DrawLine(VfxLinkPen, pivot, at);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Avalonia.Point(at.X, at.Y - 6), true);
            ctx.LineTo(new Avalonia.Point(at.X + 6, at.Y));
            ctx.LineTo(new Avalonia.Point(at.X, at.Y + 6));
            ctx.LineTo(new Avalonia.Point(at.X - 6, at.Y));
            ctx.EndFigure(true);
        }
        g.DrawGeometry(_attachHover || _attachDrag is not null ? VfxBrush : null, VfxPen, geo);
        VectorIcons.Draw(g, VectorIcon.Flame, new Rect(at.X + 7, at.Y - 20, 12, 12), 12, VfxBrush, 1.8);
    }

    /// <summary>점이 고른 VFX 효과의 붙는 자리 손잡이 위인지.</summary>
    private bool OnAttachHandle(Avalonia.Point p, out AnimEffect? effect)
    {
        effect = _ed.SelectedVfxEffect;
        return effect is not null && AttachScreen(effect) is { } at && Math.Abs(at.X - p.X) + Math.Abs(at.Y - p.Y) <= AttachGrip;
    }

    /// <summary>화면 점을 VFX 효과 주인 그림의 붙는 자리(피벗 기준 그림 픽셀)로(장면 z = 0 평면에서 주인 변형을 되돌림 — 못 되돌리면 null).</summary>
    private Vector? AttachOffsetAt(AnimEffect e, Avalonia.Point p)
    {
        var scene = _ed.Scene;
        if (scene.Find(e.ObjectId) is not { } owner || !Matrix4x4.Invert(scene.WorldMatrix(owner, _ed.Frame), out var inverse)) return null;
        var s = ScenePoint(p);
        var local = Vector3.Transform(new Vector3((float)s.X, (float)s.Y, 0), inverse);
        return new Vector(local.X - owner.PivotX, local.Y - owner.PivotY);
    }

    /// <summary>화면 점의 장면 좌표(z = 0 평면 — 원근이어도 z = 0이면 그대로).</summary>
    public Vector ScenePoint(Avalonia.Point p)
    {
        if (_zoom <= 0) return default;
        return new Vector((p.X - Bounds.Width / 2 - _pan.X) / _zoom, (p.Y - Bounds.Height / 2 - _pan.Y) / _zoom);
    }

    /// <summary>오브젝트 피벗의 화면 자리(카메라 뒤면 null).</summary>
    private Avalonia.Point? PivotScreen(AnimObject o)
    {
        var scene = _ed.Scene;
        var world = scene.WorldMatrix(o, _ed.ViewFrame);
        var p = Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), world);
        return AnimRenderer.Project(scene, View(1), p, out var s) ? new Avalonia.Point(s.X, s.Y) : null;
    }

    /// <summary>
    /// 손잡이 축의 화면 방향(단위 — 화면 위가 -y): 글로벌이면 가로·위, 로컬이면 고른 오브젝트의 X축·위(-Y)축을 화면에 비춘 방향(<see cref="ObjectAxes"/>).
    /// </summary>
    private (Vector X, Vector Y) HandleAxes(AnimObject o) => _ed.LocalSpace ? ObjectAxes(o) : (new Vector(1, 0), new Vector(0, -1));

    /// <summary>오브젝트의 X축·위(-Y)축을 화면에 비춘 방향(단위, 비출 수 없으면 화면 가로·위).</summary>
    private (Vector X, Vector Y) ObjectAxes(AnimObject o)
    {
        (Vector X, Vector Y) screen = (new Vector(1, 0), new Vector(0, -1));
        var scene = _ed.Scene;
        var world = scene.WorldMatrix(o, _ed.ViewFrame);
        var view = View(1);
        if (!AnimRenderer.Project(scene, view, Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), world), out var p0)) return screen;
        return (Dir(1, 0) ?? screen.X, Dir(0, -1) ?? screen.Y);

        Vector? Dir(float x, float y)
        {
            if (!AnimRenderer.Project(scene, view, Vector3.Transform(new Vector3(o.PivotX + x, o.PivotY + y, 0), world), out var p1)) return null;
            var d = new Vector(p1.X - p0.X, p1.Y - p0.Y);
            double length = Math.Sqrt(Dot(d, d));
            return length < 1e-6 ? null : d / length;
        }
    }

    private static double Dot(Vector a, Vector b) => a.X * b.X + a.Y * b.Y;

    /// <summary>
    /// 지금 도구의 손잡이를 피벗 자리에 그린다(<paramref name="ux"/>·<paramref name="uy"/> = 손잡이 X·Y축 화면 방향 — <see cref="HandleAxes"/>).
    /// 모양은 공용 <see cref="Gizmo"/>(캔버스 이미지 옮기기·3D 도구와 같음): 옮기기·피벗 = 화살표, 크기 = 네모 손잡이, 돌리기 = 눈금 고리.
    /// </summary>
    private void DrawGizmo(DrawingContext g, Avalonia.Point p, Vector ux, Vector uy)
    {
        switch (_ed.Tool)
        {
            case AnimTool.Move or AnimTool.Pivot:
                Gizmo.DrawAxes(g, p, [ux, uy], _hover, GizmoTip.Arrow);
                break;
            case AnimTool.Scale:
                Gizmo.DrawAxes(g, p, [ux, uy], _hover, GizmoTip.Square);
                return;
            case AnimTool.Rotate:
                Gizmo.DrawFlatRing(g, p, _hover, ObjectAxes(_ed.Selected!).X, _editing && _moved ? _rotateStart : null);
                break;
        }
        g.DrawEllipse(null, PivotPen, p, 4, 4);
        g.DrawLine(PivotPen, p - new Vector(7, 0), p + new Vector(7, 0));
        g.DrawLine(PivotPen, p - new Vector(0, 7), p + new Vector(0, 7));
    }

    /// <summary>점에 있는 손잡이(축 = <paramref name="ux"/>·<paramref name="uy"/>): 옮기기·크기·피벗 = X·Y 손잡이·가운데 네모, 돌리기 = 고리.</summary>
    private GizmoHandle HandleAt(Avalonia.Point pivot, Avalonia.Point at, Vector ux, Vector uy) => _ed.Tool switch
    {
        AnimTool.Rotate => Gizmo.HitFlatRing(at, pivot),
        _ => Gizmo.HitAxes(at, pivot, [ux, uy]),
    };

    /// <summary>누른 점이 잡은 손잡이 축(X·Y 손잡이, 아니면 None — 축은 <see cref="_ux"/>·<see cref="_uy"/>).</summary>
    private Axis AxisAt(Avalonia.Point pivot, Avalonia.Point at) => HandleAt(pivot, at, _ux, _uy) switch
    {
        GizmoHandle.AxisX => Axis.X,
        GizmoHandle.AxisY => Axis.Y,
        _ => Axis.None,
    };

    /// <summary>마우스가 올라간 손잡이를 바꾸고(노랗게) 손잡이 모양 커서(<see cref="Gizmo.CursorFor"/>).</summary>
    private void UpdateHover(Avalonia.Point? at)
    {
        // 붙는 자리 손잡이가 먼저(오브젝트 손잡이와 겹치면 손잡이를 잡음)
        bool attach = at is { } a && OnAttachHandle(a, out _);
        var hover = !attach && at is { } p && _ed.Selected is { } o && PivotScreen(o) is { } pivot && HandleAxes(o) is var (ux, uy) ? HandleAt(pivot, p, ux, uy) : GizmoHandle.None;
        if (hover == _hover && attach == _attachHover) return;
        _hover = hover;
        _attachHover = attach;
        Cursor = attach ? new Cursor(StandardCursorType.SizeAll) : Gizmo.CursorFor(hover) ?? Cursor.Default;
        InvalidateVisual();
    }

    /// <summary>화면에서 끈 만큼(<paramref name="d"/>)을 잡은 축 방향만 남긴다(None이면 그대로).</summary>
    private Vector Along(Vector d, Axis axis) => axis switch
    {
        Axis.X => _ux * Dot(d, _ux),
        Axis.Y => _uy * Dot(d, _uy),
        _ => d,
    };

    // ───────────── 마우스 ─────────────

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        _press = point.Position;
        _moved = false;
        if (point.Properties.IsMiddleButtonPressed || point.Properties.IsLeftButtonPressed && KeyState.IsDown(Key.Space))
        {
            _panning = true;
            _panStart = _pan;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        // 고른 VFX 효과의 붙는 자리 손잡이(오브젝트 손잡이보다 먼저 — 끄는 동안 한 번만 실행취소 기록)
        if (point.Properties.IsLeftButtonPressed && OnAttachHandle(_press, out var attach))
        {
            _attachDrag = attach;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        // 고르기는 계층 목록에서만: 무대에서는 고른 오브젝트에 지금 도구를 쓴다
        if (!point.Properties.IsLeftButtonPressed || _ed.Selected is not { } o || PivotScreen(o) is not { } pivot) return;
        var scene = _ed.Scene;
        int frame = _ed.Frame;
        (_ux, _uy) = HandleAxes(o);
        _rotateStart = ObjectAxes(o).X;
        _axis = AxisAt(pivot, _press);
        _startX = o.Evaluate(AnimProperty.PositionX, frame);
        _startY = o.Evaluate(AnimProperty.PositionY, frame);
        _startRot = o.Evaluate(AnimProperty.RotationZ, frame);
        _startScaleX = o.Evaluate(AnimProperty.ScaleX, frame);
        _startScaleY = o.Evaluate(AnimProperty.ScaleY, frame);
        _pivotApplied = default;
        // 화면에서 옮긴 만큼 → 부모 공간(부모의 회전·크기를 되돌림), 원근이면 그 깊이의 축척으로 나눔
        _toParent = Matrix4x4.Identity;
        if (scene.Find(o.ParentId) is { } parent && Matrix4x4.Invert(Matrix4x4.CreateTranslation(parent.PivotX, parent.PivotY, 0) * scene.WorldMatrix(parent, frame), out var inv))
            _toParent = inv;
        double z = Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), scene.WorldMatrix(o, frame)).Z;
        _perspectiveScale = scene.Perspective ? scene.CameraDistance / Math.Max(1, scene.CameraDistance - z) : 1;
        _editing = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        var d = p - _press;
        if (_panning)
        {
            _pan = _panStart + d;
            InvalidateVisual();
            return;
        }
        if (_attachDrag is { } dragged)
        {
            if (!_moved && Math.Abs(d.X) < 2 && Math.Abs(d.Y) < 2) return;
            if (AttachOffsetAt(dragged, p) is { } offset) _ed.SetVfxOffset(dragged, offset.X, offset.Y, pushUndo: !_moved);
            _moved = true;
            return;
        }
        if (!_editing)
        {
            UpdateHover(p);
            return;
        }
        if (_ed.Selected is not { } o) return;
        if (!_moved)
        {
            if (Math.Abs(d.X) < 2 && Math.Abs(d.Y) < 2) return;
            _moved = true;
            _ed.PushUndo();
        }
        int frame = _ed.Frame;
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        // 스냅(위 막대 — 옮기기·회전·크기마다 켜고 끔). Ctrl(⌘)을 누르는 동안은 반대로
        bool invert = Ui.HasCommand(e.KeyModifiers);
        var s = App.Settings;
        bool snapMove = s.AnimSnapMove != invert, snapRotate = s.AnimSnapRotate != invert, snapScale = s.AnimSnapScale != invert;
        // 손잡이 축 또는 Shift(많이 움직인 한 축)
        var axis = _axis != Axis.None ? _axis : shift ? Math.Abs(Dot(d, _ux)) >= Math.Abs(Dot(d, _uy)) ? Axis.X : Axis.Y : Axis.None;
        switch (_ed.Tool)
        {
            case AnimTool.Move:
            {
                var along = Along(d, axis);
                var delta = ParentDelta(along.X, along.Y);
                _ed.Put(o, AnimProperty.PositionX, Snap(_startX + delta.X, snapMove, s.AnimSnapMoveStep, 2));
                _ed.Put(o, AnimProperty.PositionY, Snap(_startY + delta.Y, snapMove, s.AnimSnapMoveStep, 2));
                break;
            }
            case AnimTool.Rotate when PivotScreen(o) is { } pivot:
            {
                double a0 = Math.Atan2(_press.Y - pivot.Y, _press.X - pivot.X), a1 = Math.Atan2(p.Y - pivot.Y, p.X - pivot.X);
                double deg = (a1 - a0) * 180 / Math.PI;
                if (deg > 180) deg -= 360;
                else if (deg < -180) deg += 360;
                // 스냅이면 간격 눈금에 맞춤(돌린 각도가 아니라 회전 값을 맞춰 눈금과 겹치게)
                _ed.Put(o, AnimProperty.RotationZ, Snap(_startRot + deg, snapRotate, s.AnimSnapRotateStep, 1));
                break;
            }
            case AnimTool.Scale:
            {
                // 손잡이 쪽으로 끌면 커짐(100 DIP = 배율 1만큼 — 글로벌이면 오른쪽·위). 손잡이 없이(가운데 네모) 끌면 가로세로 같이
                double ax = Dot(d, _ux), ay = Dot(d, _uy);
                double fx = 1 + ax / 100, fy = 1 + ay / 100, both = 1 + (ax + ay) / 100;
                if (_axis == Axis.None) fx = fy = both;
                if (_axis != Axis.Y) _ed.Put(o, AnimProperty.ScaleX, ScaleValue(_startScaleX * fx, snapScale ? s.AnimSnapScaleStep : 0));
                if (_axis != Axis.X) _ed.Put(o, AnimProperty.ScaleY, ScaleValue(_startScaleY * fy, snapScale ? s.AnimSnapScaleStep : 0));
                break;
            }
            case AnimTool.Pivot:
            {
                var along = Along(d, axis);
                MovePivot(o, ParentDelta(along.X, along.Y), frame);
                break;
            }
        }
        _ed.EditedLive();
    }

    /// <summary>끌어 만든 배율 값: 소수 셋째 자리까지, <paramref name="step"/>이 있으면 그 단위(0이 되면 그 쪽 부호의 한 단위 — 그림이 사라지지 않게).</summary>
    private static float ScaleValue(double value, float step)
    {
        if (step <= 0) return (float)Math.Round(value, 3);
        double snapped = Math.Round(value / step) * step;
        return (float)Math.Round(snapped != 0 ? snapped : value < 0 ? -step : step, 4);
    }

    /// <summary>값을 <paramref name="snap"/>이면 <paramref name="step"/> 단위로, 아니면 소수 <paramref name="digits"/>자리로.</summary>
    private static float Snap(double value, bool snap, float step, int digits)
        => (float)Math.Round(snap && step > 0 ? Math.Round(value / step) * step : value, snap ? 4 : digits);

    /// <summary>화면에서 옮긴 만큼(DIP)을 고른 오브젝트 부모 공간의 옮김으로.</summary>
    private Vector3 ParentDelta(double dx, double dy)
        => Vector3.TransformNormal(new Vector3((float)(dx / (_zoom * _perspectiveScale)), (float)(dy / (_zoom * _perspectiveScale)), 0), _toParent);

    /// <summary>
    /// 피벗을 옮긴다(그림은 제자리): 피벗이 부모 공간에서 <paramref name="target"/>만큼(누른 때부터) 옮겨지게 그림 안 피벗을 바꾸고, 그만큼 위치를
    /// 모든 프레임에서 함께 옮긴다(키를 만들지 않음 — 피벗은 움직임 값이 아님).
    /// </summary>
    private void MovePivot(AnimObject o, Vector3 target, int frame)
    {
        var linear = o.LocalMatrix(frame);
        linear.Translation = Vector3.Zero;
        if (!Matrix4x4.Invert(linear, out var inverse)) return;
        var step = Vector3.TransformNormal(target - _pivotApplied, inverse);
        step = new Vector3(step.X, step.Y, 0);
        var applied = Vector3.TransformNormal(step, linear);
        o.PivotX += step.X;
        o.PivotY += step.Y;
        AnimScene.Offset(o, AnimProperty.PositionX, applied.X);
        AnimScene.Offset(o, AnimProperty.PositionY, applied.Y);
        AnimScene.Offset(o, AnimProperty.PositionZ, applied.Z);
        _pivotApplied += applied;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        // 피벗을 끌어 옮겼으면 넣어 온 문서 레이어에도(놓을 때 한 번)
        if (_editing && _ed.Tool == AnimTool.Pivot && _ed.Selected is { } moved) _ed.PushPivotToSource(moved);
        _panning = _editing = false;
        _attachDrag = null;
        e.Pointer.Capture(null);
        UpdateHover(e.GetPosition(this));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (!_editing) UpdateHover(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_zoom <= 0) return;
        var p = e.GetPosition(this);
        double old = _zoom;
        _zoom = Math.Clamp(_zoom * (e.Delta.Y > 0 ? 1.15 : 1 / 1.15), 0.05, 200);
        // 마우스 아래 점이 그 자리에 남게
        var center = new Avalonia.Point(Bounds.Width / 2 + _pan.X, Bounds.Height / 2 + _pan.Y);
        var rel = (p - center) * (_zoom / old);
        _pan += (p - center) - rel;
        e.Handled = true;
        InvalidateVisual();
    }
}
