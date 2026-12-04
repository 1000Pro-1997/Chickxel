using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Vector = Avalonia.Vector;

namespace Chickxel.App;

/// <summary>
/// 3D 도형 설정의 모양·방향 미리보기: 고른 도형(<see cref="PixelModelPrimitive.Inside"/> — 만드는 도형과 같은 판정)을 비스듬히 위·오른쪽 앞에서 본 작은 그림과
/// 방향 화살표(노랑 — 원뿔 꼭짓점·반구 돔이 향하는 쪽, 원기둥·도넛의 축; 뒤쪽을 가리키면 점선). 방향이 없는 모양(상자·구)은 화살표 없이.
/// </summary>
internal sealed class ShapeDirectionPreview : Control
{
    private const int Pixels = 72;
    /// <summary>보는 각도(도): 오른쪽에서 가로, 위에서 세로.</summary>
    private const double Yaw = 35, Pitch = 25;
    /// <summary>그림 한 변이 상자 정규 좌표로 얼마인지(상자 −1~1이 비스듬히 보여도 들어가게).</summary>
    private const double Span = 3.6;
    private static readonly Color Body = Color.FromRgb(150, 180, 220);
    private static readonly IBrush ArrowBrush = new SolidColorBrush(Color.FromRgb(255, 214, 64));
    private static readonly IPen ArrowPen = new Pen(ArrowBrush, 2) { LineCap = PenLineCap.Round };
    private static readonly IPen BackArrowPen = new Pen(ArrowBrush, 2) { LineCap = PenLineCap.Round, DashStyle = new DashStyle([2, 2], 0) };
    private static readonly IPen FramePen = new Pen(AppTheme.BorderBrush, 1);

    private PixelModelPrimitive _shape = new() { Kind = PixelModelPrimitiveKind.Sphere };
    private WriteableBitmap? _bitmap;

    public ShapeDirectionPreview()
    {
        Width = Height = Pixels;
        Margin = new Thickness(6, 2, 0, 2);
        VerticalAlignment = VerticalAlignment.Center;
    }

    /// <summary>미리 볼 도형(모양·방향·끝면·관 굵기만 씀).</summary>
    public PixelModelPrimitive Shape
    {
        get => _shape;
        set
        {
            if (_shape.Kind == value.Kind && _shape.Direction == value.Direction && _shape.Top == value.Top && _shape.Tube == value.Tube && _bitmap is not null) return;
            _shape = value;
            Redraw();
        }
    }

    private bool HasDirection => _shape.Kind is not (PixelModelPrimitiveKind.Box or PixelModelPrimitiveKind.Sphere);

    /// <summary>정규 좌표(u 오른쪽·v 위·w 앞)로 본 방향.</summary>
    private static Vector3 DirectionVector(PixelModelDirection d) => d switch
    {
        PixelModelDirection.Up => Vector3.UnitY,
        PixelModelDirection.Down => -Vector3.UnitY,
        PixelModelDirection.Left => -Vector3.UnitX,
        PixelModelDirection.Right => Vector3.UnitX,
        PixelModelDirection.Front => Vector3.UnitZ,
        _ => -Vector3.UnitZ,
    };

    /// <summary>정사영으로 상자를 지나는 빛줄기마다 처음 닿는 칸을 찾아(작은 걸음) 둘레 표본으로 낸 법선으로 칠한다.</summary>
    private void Redraw()
    {
        var (right, up, back) = GizmoTurn.CameraAxes(Yaw, Pitch, 0);
        var light = Vector3.Normalize(back + up * 0.8f - right * 0.5f);
        var image = new PixelImage(Pixels, Pixels);
        var shape = _shape;
        bool In(Vector3 p) => Math.Abs(p.X) <= 1 && Math.Abs(p.Y) <= 1 && Math.Abs(p.Z) <= 1 && shape.Inside(p.X, p.Y, p.Z);
        const float Step = 0.03f, Far = 2.2f;
        for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                float sx = (float)(((x + 0.5) / Pixels - 0.5) * Span), sy = (float)((0.5 - (y + 0.5) / Pixels) * Span);
                var origin = right * sx + up * sy + back * Far;
                for (float t = 0; t <= Far * 2; t += Step)
                {
                    var p = origin - back * t;
                    if (!In(p)) continue;
                    // 법선: 둘레 26방향 중 밖인 쪽을 모음
                    var n = Vector3.Zero;
                    for (int i = -1; i <= 1; i++)
                        for (int j = -1; j <= 1; j++)
                            for (int k = -1; k <= 1; k++)
                            {
                                if (i == 0 && j == 0 && k == 0) continue;
                                var d = Vector3.Normalize(new Vector3(i, j, k));
                                if (!In(p + d * 0.08f)) n += d;
                            }
                    n = n.LengthSquared() > 1e-6f ? Vector3.Normalize(n) : back;
                    float shade = 0.35f + 0.65f * Math.Max(0, Vector3.Dot(n, light));
                    image.Set(x, y, new Color32((byte)(Body.R * shade), (byte)(Body.G * shade), (byte)(Body.B * shade)));
                    break;
                }
            }
        if (_bitmap is null) _bitmap = ImageUtil.ToBitmap(image);
        else ImageUtil.CopyToBitmap(image, _bitmap);
        InvalidateVisual();
    }

    public override void Render(DrawingContext g)
    {
        var r = new Rect(0, 0, Pixels, Pixels);
        g.FillRectangle(AppTheme.BackBrush, r, 3);
        g.DrawRectangle(null, FramePen, r.Deflate(0.5), 3, 3);
        if (_bitmap is null) Redraw();
        g.DrawImage(_bitmap!, r);
        if (!HasDirection) return;
        // 방향 화살표: 가운데에서 상자 밖까지(화면에 비춘 방향)
        var (right, up, back) = GizmoTurn.CameraAxes(Yaw, Pitch, 0);
        var d = DirectionVector(_shape.Direction);
        var screen = new Vector(Vector3.Dot(d, right), -Vector3.Dot(d, up));
        if (screen.Length < 1e-3) return;
        double scale = Pixels / Span;
        var c = new Avalonia.Point(Pixels / 2.0, Pixels / 2.0);
        var tip = c + screen * (1.55 * scale);
        g.DrawLine(Vector3.Dot(d, back) < -0.6f ? BackArrowPen : ArrowPen, c, tip);
        var unit = screen / screen.Length;
        var side = new Vector(-unit.Y, unit.X);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(tip + unit * 4, true);
            ctx.LineTo(tip - unit * 4 + side * 4);
            ctx.LineTo(tip - unit * 4 - side * 4);
            ctx.EndFigure(true);
        }
        g.DrawGeometry(ArrowBrush, null, geo);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _bitmap?.Dispose();
        _bitmap = null;
    }
}
