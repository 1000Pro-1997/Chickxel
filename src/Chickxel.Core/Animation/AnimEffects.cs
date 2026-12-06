using System.Numerics;
using System.Runtime.CompilerServices;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

/// <summary>애니메이션 효과 종류(움직임에서 나오는 효과 — 그릴 때마다 오브젝트의 움직임으로 계산).</summary>
public enum AnimEffectKind
{
    /// <summary>베기 궤적: 무기(오브젝트 그림의 피벗 → 가장 먼 픽셀)가 지나간 자리를 초승달 띠로(새것은 밝은 가장자리 색, 오래된 것은 가늘어지고 성기게).</summary>
    Slash,
}

/// <summary>
/// 애니메이션 하나에 넣은 효과 한 줄: 어느 오브젝트에, 몇 프레임부터 몇 프레임까지(타임라인 띠), 모양 설정.
/// 애니메이션마다 따로(공격 애니메이션에만 베기 궤적 — <see cref="AnimAction.Effects"/>).
/// </summary>
public sealed class AnimEffect
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public string ObjectId { get; set; } = "";
    public AnimEffectKind Kind { get; set; } = AnimEffectKind.Slash;
    /// <summary>켜지는 첫 프레임.</summary>
    public int From { get; set; }
    /// <summary>마지막 프레임(포함). 그 뒤로 <see cref="Trail"/>프레임 동안 남은 궤적이 사라진다.</summary>
    public int To { get; set; }
    public bool Enabled { get; set; } = true;
    /// <summary>띠 색.</summary>
    public Color32 Color { get; set; } = new(110, 190, 255);
    /// <summary>가장 새로 지나간 쪽(앞 가장자리) 색.</summary>
    public Color32 Edge { get; set; } = new(235, 248, 255);
    /// <summary>궤적이 남는 길이(프레임).</summary>
    public float Trail { get; set; } = 3;
    /// <summary>띠가 시작하는 자리(피벗 → 끝 사이 %, 0 = 피벗부터, 100 = 끝 점만).</summary>
    public int Inner { get; set; } = 40;
    /// <summary>오래된 쪽을 성기게(바둑판으로 한 칸 건너) 찍는지(픽셀 아트의 흐려짐).</summary>
    public bool Dither { get; set; } = true;
    /// <summary>오브젝트 앞에 그리는지(아니면 뒤 — 칼날 뒤로 궤적).</summary>
    public bool Front { get; set; }

    /// <summary>프레임 <paramref name="frame"/>에 보이는지(켜진 동안과 그 뒤 궤적이 사라지는 동안).</summary>
    public bool VisibleAt(double frame) => Enabled && frame >= From && frame <= To + Trail;

    public AnimEffect Clone() => (AnimEffect)MemberwiseClone();

    /// <summary>같은 설정의 새 효과(새 id — 복제·붙여 넣기).</summary>
    public AnimEffect Copy() => new()
    {
        ObjectId = ObjectId, Kind = Kind, From = From, To = To, Enabled = Enabled, Color = Color, Edge = Edge,
        Trail = Trail, Inner = Inner, Dither = Dither, Front = Front,
    };
}

/// <summary>애니메이션 효과 그리기: 효과 하나를 그림 픽셀 칸의 그림 한 장(출력에 놓을 자리 포함)으로.</summary>
public static class AnimEffectRenderer
{
    /// <summary>한 프레임을 몇 번 나눠 무기 자리를 찍는지(빠르게 휘둘러도 띠가 끊기지 않게).</summary>
    private const int Steps = 8;

    /// <summary>그림마다 피벗에서 가장 먼 불투명 픽셀 가운데(그림 픽셀 — 무기 끝).</summary>
    private static readonly ConditionalWeakTable<PixelImage, Tuple<float, float, Vector2>> Tips = new();

    /// <summary>
    /// 효과 <paramref name="e"/>를 프레임 <paramref name="frame"/>에 그린 그림(그림 픽셀 칸 — 출력 <see cref="AnimView.Scale"/>픽셀마다 한 칸)과 그 왼쪽 위 칸 자리.
    /// 그릴 것이 없으면 null.
    /// </summary>
    public static (PixelImage Image, int X, int Y)? Render(AnimScene scene, AnimEffect e, double frame, AnimView view)
    {
        if (!e.VisibleAt(frame) || scene.Find(e.ObjectId) is not { Frames.Count: > 0 } o) return null;
        double trail = Math.Max(0.25, e.Trail);
        double start = Math.Max(e.From, frame - trail), end = Math.Min(frame, e.To);
        if (end <= start) return null;
        int n = Math.Max(2, (int)Math.Ceiling((end - start) * Steps) + 1);
        // 무기 자리(그림 픽셀 칸 좌표): 안쪽 점·끝 점, 그 순간의 나이(0 = 지금, 1 = 사라질 때)
        var inner = new Vector2[n];
        var outer = new Vector2[n];
        var age = new double[n];
        float innerShare = Math.Clamp(e.Inner, 0, 100) / 100f;
        for (int i = 0; i < n; i++)
        {
            double s = start + (end - start) * i / (n - 1);
            var (image, x, y, _) = o.DrawnAt(s, scene.Fps);
            var pivot = new Vector2(o.PivotX, o.PivotY);
            var tip = new Vector2(x, y) + TipOf(image, o.PivotX - x, o.PivotY - y);
            var world = scene.WorldMatrix(o, s);
            double a = Math.Clamp((frame - s) / trail, 0, 1);
            // 오래된 쪽은 안쪽이 끝으로 다가가 띠가 가늘어짐(초승달)
            float share = innerShare + (1 - innerShare) * (float)(a * 0.7);
            if (!Grid(scene, view, world, Vector2.Lerp(pivot, tip, share), out inner[i]) || !Grid(scene, view, world, tip, out outer[i])) return null;
            age[i] = a;
        }
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (var p in inner.Concat(outer))
        {
            left = Math.Min(left, p.X);
            top = Math.Min(top, p.Y);
            right = Math.Max(right, p.X);
            bottom = Math.Max(bottom, p.Y);
        }
        int x0 = (int)Math.Floor(left), y0 = (int)Math.Floor(top);
        int w = (int)Math.Ceiling(right) - x0 + 1, h = (int)Math.Ceiling(bottom) - y0 + 1;
        if (w <= 0 || h <= 0 || (long)w * h > (long)PixelImage.MaxSize * PixelImage.MaxSize) return null;
        // 칸마다 가장 새것의 나이(아직 안 칠했으면 2)
        var newest = new double[w * h];
        Array.Fill(newest, 2);
        for (int i = 0; i + 1 < n; i++)
        {
            double a = (age[i] + age[i + 1]) / 2;
            Vector2 a0 = inner[i], a1 = outer[i], b1 = outer[i + 1], b0 = inner[i + 1];
            Fill(a0, a1, b1, a, newest, x0, y0, w, h);
            Fill(a0, b1, b0, a, newest, x0, y0, w, h);
        }
        var result = new PixelImage(w, h);
        bool any = false;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double a = newest[y * w + x];
                if (a > 1) continue;
                // 새것 쪽 1/4은 가장자리 색, 오래된 쪽 1/3은 바둑판으로 성기게
                if (e.Dither && a > 0.66 && ((x0 + x + y0 + y) & 1) == 1) continue;
                result.Pixels[y * w + x] = a < 0.25 ? e.Edge : e.Color;
                any = true;
            }
        return any ? (result, x0, y0) : null;
    }

    /// <summary>그림 픽셀 칸 좌표(출력 ÷ 배율, 장면 원점 기준이 아니라 출력 원점 기준).</summary>
    private static bool Grid(AnimScene scene, AnimView view, Matrix4x4 world, Vector2 local, out Vector2 grid)
    {
        if (!AnimRenderer.Project(scene, view, Vector3.Transform(new Vector3(local, 0), world), out var screen))
        {
            grid = default;
            return false;
        }
        grid = new Vector2((float)((screen.X - view.OriginX) / view.Scale), (float)((screen.Y - view.OriginY) / view.Scale));
        return true;
    }

    /// <summary>세모 안에 가운데가 든 칸에 나이 <paramref name="age"/>를 적는다(더 새것만).</summary>
    private static void Fill(Vector2 p0, Vector2 p1, Vector2 p2, double age, double[] newest, int x0, int y0, int w, int h)
    {
        float area = Cross(p1 - p0, p2 - p0);
        if (Math.Abs(area) < 1e-6f) return;
        int minX = Math.Max(0, (int)Math.Floor(Math.Min(p0.X, Math.Min(p1.X, p2.X))) - x0), maxX = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(p0.X, Math.Max(p1.X, p2.X))) - x0);
        int minY = Math.Max(0, (int)Math.Floor(Math.Min(p0.Y, Math.Min(p1.Y, p2.Y))) - y0), maxY = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(p0.Y, Math.Max(p1.Y, p2.Y))) - y0);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var c = new Vector2(x0 + x + 0.5f, y0 + y + 0.5f);
                float d0 = Cross(p1 - p0, c - p0), d1 = Cross(p2 - p1, c - p1), d2 = Cross(p0 - p2, c - p2);
                bool inside = area > 0 ? d0 >= 0 && d1 >= 0 && d2 >= 0 : d0 <= 0 && d1 <= 0 && d2 <= 0;
                if (inside && age < newest[y * w + x]) newest[y * w + x] = age;
            }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>그림에서 (<paramref name="px"/>, <paramref name="py"/>)(그림 픽셀)로부터 가장 먼 불투명 픽셀 가운데. 그림이 비었으면 그 점.</summary>
    private static Vector2 TipOf(PixelImage image, float px, float py)
    {
        if (Tips.TryGetValue(image, out var hit) && hit.Item1 == px && hit.Item2 == py) return hit.Item3;
        var best = new Vector2(px, py);
        float far = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                if (image.Pixels[y * image.Width + x].A == 0) continue;
                float dx = x + 0.5f - px, dy = y + 0.5f - py, d = dx * dx + dy * dy;
                if (d <= far) continue;
                far = d;
                best = new Vector2(x + 0.5f, y + 0.5f);
            }
        Tips.AddOrUpdate(image, Tuple.Create(px, py, best));
        return best;
    }
}
