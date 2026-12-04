using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Edit;

/// <summary>
/// 3D 변형(<see cref="ModelTransform"/>)을 평평한 그림에 입히기: 그림을 화면에 놓인 납작한 판(깊이 0)으로 보고 정면 정사영으로 본 모습 —
/// 크기 X·Y와 회전 X·Y·Z가 만드는 2×2 선형 변환만 쓴다(Y로 돌리면 가로가 cos만큼 좁아지고 90°를 넘으면 뒤집혀 보임, Z는 화면 안 회전).
/// 이동과 크기 Z는 판에 보이지 않으므로 무시한다. 3D 오브젝트 레이어가 아닌 레이어에서 스크립트 효과의 <c>transform</c>을 입힐 때 쓴다.
/// </summary>
public static class FlatTransform
{
    /// <summary>
    /// <paramref name="image"/>를 제자리에서 <paramref name="transform"/>대로 바꾼다(최근접 픽셀, 그림 크기 그대로 — 밖으로 나간 부분은 잘림).
    /// <paramref name="pivot"/>(그림 좌표, px)이 움직이지 않는 중심이다. 판이 옆으로 서서 보이지 않으면(넓이 0) 그림을 비운다.
    /// </summary>
    public static void Apply(PixelImage image, ModelTransform transform, (double X, double Y) pivot)
    {
        var m = transform.Linear;
        // 월드(x 오른쪽, y 위)의 판 위 점 v → v × M. 그림 좌표는 y가 아래쪽이라 y 부호를 뒤집는다.
        double a = m.M11, b = -m.M21, c = -m.M12, d = m.M22;
        if (Math.Abs(a - 1) < 1e-9 && Math.Abs(b) < 1e-9 && Math.Abs(c) < 1e-9 && Math.Abs(d - 1) < 1e-9) return;
        double det = a * d - b * c;
        if (!double.IsFinite(det) || Math.Abs(det) < 1e-6)
        {
            image.Clear();
            return;
        }
        double ia = d / det, ib = -b / det, ic = -c / det, id = a / det;
        int w = image.Width, h = image.Height;
        var src = (Color32[])image.Pixels.Clone();
        var dst = image.Pixels;
        for (int y = 0; y < h; y++)
        {
            double yy = y + 0.5 - pivot.Y;
            for (int x = 0; x < w; x++)
            {
                double xx = x + 0.5 - pivot.X;
                int sx = (int)Math.Floor(pivot.X + ia * xx + ib * yy);
                int sy = (int)Math.Floor(pivot.Y + ic * xx + id * yy);
                dst[y * w + x] = (uint)sx < (uint)w && (uint)sy < (uint)h ? src[sy * w + sx] : Color32.Transparent;
            }
        }
    }
}
