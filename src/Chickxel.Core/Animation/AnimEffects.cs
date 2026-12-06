using System.Numerics;
using System.Runtime.CompilerServices;
using Chickxel.Core.Edit;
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
    /// <summary>띠 색(<see cref="Gradient"/>가 없을 때).</summary>
    public Color32 Color { get; set; } = new(110, 190, 255);
    /// <summary>띠 그라데이션(그리기 효과의 색과 같음 — 궤적 머리에서 꼬리로, 모양이 '시간'이면 효과가 진행하며 바뀜). null이면 일반색 <see cref="Color"/>.</summary>
    public EffectColorGradient? Gradient { get; set; }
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
    /// <summary>그림 픽셀 칸에 맞춰 칠하는지(끄면 출력 해상도로 부드럽게 — 가장자리가 매끈하고 색이 이어지며 옅어짐).</summary>
    public bool Pixel { get; set; }

    /// <summary>프레임 <paramref name="frame"/>에 보이는지(켜진 동안과 그 뒤 궤적이 사라지는 동안).</summary>
    public bool VisibleAt(double frame) => Enabled && frame >= From && frame <= To + Trail;

    public AnimEffect Clone() => (AnimEffect)MemberwiseClone();

    /// <summary>같은 설정의 새 효과(새 id — 복제·붙여 넣기).</summary>
    public AnimEffect Copy() => new()
    {
        ObjectId = ObjectId, Kind = Kind, From = From, To = To, Enabled = Enabled, Color = Color, Edge = Edge,
        Trail = Trail, Inner = Inner, Dither = Dither, Front = Front, Pixel = Pixel, Gradient = Gradient,
    };
}

/// <summary>애니메이션 효과 그리기: 효과 하나를 그림 픽셀 칸의 그림 한 장(출력에 놓을 자리 포함)으로.</summary>
public static class AnimEffectRenderer
{
    /// <summary>한 프레임을 몇 번 나눠 무기 자리를 찍는지(빠르게 휘둘러도 띠가 끊기지 않게).</summary>
    private const int Steps = 8;

    /// <summary>그림마다 피벗에서 가장 먼 불투명 픽셀 가운데(그림 픽셀 — 무기 끝).</summary>
    private static readonly ConditionalWeakTable<PixelImage, Tuple<float, float, Vector2>> Tips = new();

    /// <summary>부드럽게 그릴 때 출력 픽셀 하나를 몇×몇으로 나눠 찍는지(가장자리 매끈하게).</summary>
    private const int Supersample = 3;

    /// <summary>
    /// 효과 <paramref name="e"/>를 프레임 <paramref name="frame"/>에 그린 그림과 출력에서의 자리: 왼쪽 위(출력 픽셀)와 그림 한 칸이 출력 몇 픽셀인지
    /// (<see cref="AnimEffect.Pixel"/>이면 그림 픽셀 칸 — <see cref="AnimView.Scale"/>, 아니면 출력 픽셀 1). 그릴 것이 없으면 null.
    /// </summary>
    public static (PixelImage Image, double Left, double Top, double Cell)? Render(AnimScene scene, AnimEffect e, double frame, AnimView view)
    {
        if (!e.VisibleAt(frame) || scene.Find(e.ObjectId) is not { Frames.Count: > 0 } o) return null;
        double trail = Math.Max(0.25, e.Trail);
        double start = Math.Max(e.From, frame - trail), end = Math.Min(frame, e.To);
        if (end <= start) return null;
        int n = Math.Max(2, (int)Math.Ceiling((end - start) * Steps) + 1);
        // 결과 한 칸: 픽셀이면 그림 픽셀 칸, 부드럽게면 출력 픽셀. 계산은 그 칸을 Supersample×Supersample로 나눠서(같은 매끈한 모양을 칸에 모음)
        const int ss = Supersample;
        double cell = e.Pixel ? view.Scale : 1;
        double unit = cell / ss;
        // 무기 자리(계산 칸 좌표): 안쪽 점·끝 점, 그 순간의 나이(0 = 지금, 1 = 사라질 때)
        var inner = new Vector2[n];
        var outer = new Vector2[n];
        var age = new float[n];
        float innerShare = Math.Clamp(e.Inner, 0, 100) / 100f;
        for (int i = 0; i < n; i++)
        {
            double s = start + (end - start) * i / (n - 1);
            var (image, x, y, _) = o.DrawnAt(s, scene.Fps);
            var pivot = new Vector2(o.PivotX, o.PivotY);
            var tip = new Vector2(x, y) + TipOf(image, o.PivotX - x, o.PivotY - y);
            var world = scene.WorldMatrix(o, s);
            float a = (float)Math.Clamp((frame - s) / trail, 0, 1);
            // 오래된 쪽은 안쪽이 끝으로 다가가 띠가 가늘어짐(초승달)
            float share = innerShare + (1 - innerShare) * a * 0.7f;
            if (!Grid(scene, view, unit, world, Vector2.Lerp(pivot, tip, share), out inner[i]) || !Grid(scene, view, unit, world, tip, out outer[i])) return null;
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
        // 부드럽게면 출력 픽셀 경계에 맞춘 묶음으로
        int x0 = (int)Math.Floor(Math.Floor(left) / ss) * ss, y0 = (int)Math.Floor(Math.Floor(top) / ss) * ss;
        int w = ((int)Math.Ceiling(right) - x0 + ss) / ss * ss, h = ((int)Math.Ceiling(bottom) - y0 + ss) / ss * ss;
        if (w <= 0 || h <= 0 || (long)(w / ss) * (h / ss) > (long)PixelImage.MaxSize * PixelImage.MaxSize) return null;
        // 칸마다 가장 새것의 나이(아직 안 칠했으면 2)와 그 자리의 띠 안 위치(0 = 안쪽, 1 = 바깥 가장자리)
        var newest = new float[w * h];
        var band = new float[w * h];
        Array.Fill(newest, 2);
        for (int i = 0; i + 1 < n; i++)
        {
            Fill(new(inner[i], age[i], 0), new(outer[i], age[i], 1), new(outer[i + 1], age[i + 1], 1), newest, band, x0, y0, w, h);
            Fill(new(inner[i], age[i], 0), new(outer[i + 1], age[i + 1], 1), new(inner[i + 1], age[i + 1], 0), newest, band, x0, y0, w, h);
        }
        // 결과 칸마다 나눈 칸을 모아: 덮인 만큼 불투명, 바깥 가장자리·새것일수록 가장자리 색, 오래될수록 옅게.
        // 그림 픽셀로 칠할 때는 그 모습을 몇 단계 색·불투명도로 줄인다(픽셀 아트 — 성기게면 단계 사이를 바둑판으로 섞음)
        int ow = w / ss, oh = h / ss;
        var result = new PixelImage(ow, oh);
        var tones = e.Pixel ? new (Color32 Color, bool Set)[ow * oh] : [];
        bool any = false;
        for (int oy = 0; oy < oh; oy++)
            for (int ox = 0; ox < ow; ox++)
            {
                int covered = 0;
                float ageSum = 0, bandSum = 0;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                        int k = (oy * ss + sy) * w + ox * ss + sx;
                        if (newest[k] > 1) continue;
                        covered++;
                        ageSum += newest[k];
                        bandSum += band[k];
                    }
                if (covered == 0) continue;
                float a = ageSum / covered, r = bandSum / covered;
                // 바깥 가장자리(칼끝이 지난 곳)는 진하고 밝게, 안쪽은 옅게
                float glow = Math.Clamp((r - 0.72f) / 0.22f, 0, 1) * (1 - a * 0.8f);
                float alpha = covered / (float)(ss * ss) * MathF.Pow(1 - a, 0.9f) * (0.2f + 0.8f * MathF.Pow(r, 1.5f));
                var bandColor = BandColor(e, a, frame, x0 / ss + ox, y0 / ss + oy);
                if (e.Pixel)
                {
                    // 픽셀 아트: 보이는 밝기(진하기 + 가장자리 빛)로 색 세 단계(띠 색 · 밝은 색 · 가장자리 색), 비치는 정도는 세 단계(35 · 65 · 100%) —
                    // 밝은 테는 불투명, 안쪽은 매끈할 때처럼 비침(성기게면 가장 옅은 곳은 바둑판으로)
                    bool odd = ((x0 / ss + ox + y0 / ss + oy) & 1) == 1;
                    if (alpha < 0.08f || (e.Dither && alpha < 0.2f && odd)) continue;
                    float level = alpha * 0.6f + glow * 0.4f + (glow > 0 ? 0.15f : 0);
                    var tone = level > 0.62f ? e.Edge : level > 0.44f ? Mix(bandColor, e.Edge, 0.45f) : bandColor;
                    float stepped = level > 0.44f ? 1 : alpha >= 0.45f ? 0.65f : 0.35f;
                    tones[oy * ow + ox] = (tone.WithAlpha((byte)Math.Round(tone.A * stepped)), true);
                    any = true;
                    continue;
                }
                var c = Mix(bandColor, e.Edge, glow);
                result.Pixels[oy * ow + ox] = c.WithAlpha((byte)Math.Clamp(Math.Round(c.A * alpha), 0, 255));
                any = true;
            }
        if (e.Pixel)
        {
            // 떨어진 점(이웃 칸이 하나 이하) 지우기 — 픽셀 아트의 지저분한 낱 점
            any = false;
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    if (!tones[y * ow + x].Set) continue;
                    int near = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if ((dx | dy) != 0 && x + dx >= 0 && y + dy >= 0 && x + dx < ow && y + dy < oh && tones[(y + dy) * ow + x + dx].Set) near++;
                    if (near <= 1) continue;
                    result.Pixels[y * ow + x] = tones[y * ow + x].Color;
                    any = true;
                }
        }
        return any ? (result, view.OriginX + x0 * unit, view.OriginY + y0 * unit, cell) : null;
    }

    /// <summary>
    /// 띠 색: 일반색이면 <see cref="AnimEffect.Color"/>, 그라데이션이면 궤적 머리(새것 0)에서 꼬리(오래된 것 1)로 — 모양이 '시간'(Uniform)이면 효과가 진행한 만큼(켜진 첫 프레임 0 → 사라질 때 1) 한 색.
    /// </summary>
    private static Color32 BandColor(AnimEffect e, float age, double frame, int x, int y)
    {
        if (e.Gradient is not { } g) return e.Color;
        double position = g.Shape == EffectGradientShape.Uniform ? Math.Clamp((frame - e.From) / Math.Max(0.25, e.To - e.From + e.Trail), 0, 1) : age;
        return EffectGradientSampler.SampleAt(g, position, x, y);
    }

    private static Color32 Mix(Color32 a, Color32 b, float t) => new(
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t), (byte)Math.Round(a.A + (b.A - a.A) * t));

    /// <summary>계산 칸 좌표(출력 원점 기준, 출력 픽셀 ÷ <paramref name="unit"/>).</summary>
    private static bool Grid(AnimScene scene, AnimView view, double unit, Matrix4x4 world, Vector2 local, out Vector2 grid)
    {
        if (!AnimRenderer.Project(scene, view, Vector3.Transform(new Vector3(local, 0), world), out var screen))
        {
            grid = default;
            return false;
        }
        grid = new Vector2((float)((screen.X - view.OriginX) / unit), (float)((screen.Y - view.OriginY) / unit));
        return true;
    }

    private readonly record struct Corner(Vector2 At, float Age, float Band);

    /// <summary>세모 안에 가운데가 든 칸에 나이·띠 위치(꼭짓점 값을 섞음)를 적는다(더 새것만).</summary>
    private static void Fill(Corner p0, Corner p1, Corner p2, float[] newest, float[] band, int x0, int y0, int w, int h)
    {
        float area = Cross(p1.At - p0.At, p2.At - p0.At);
        if (Math.Abs(area) < 1e-6f) return;
        float minXf = Math.Min(p0.At.X, Math.Min(p1.At.X, p2.At.X)), maxXf = Math.Max(p0.At.X, Math.Max(p1.At.X, p2.At.X));
        float minYf = Math.Min(p0.At.Y, Math.Min(p1.At.Y, p2.At.Y)), maxYf = Math.Max(p0.At.Y, Math.Max(p1.At.Y, p2.At.Y));
        int minX = Math.Max(0, (int)Math.Floor(minXf) - x0), maxX = Math.Min(w - 1, (int)Math.Ceiling(maxXf) - x0);
        int minY = Math.Max(0, (int)Math.Floor(minYf) - y0), maxY = Math.Min(h - 1, (int)Math.Ceiling(maxYf) - y0);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var c = new Vector2(x0 + x + 0.5f, y0 + y + 0.5f);
                float d0 = Cross(p2.At - p1.At, c - p1.At) / area, d1 = Cross(p0.At - p2.At, c - p2.At) / area, d2 = 1 - d0 - d1;
                if (d0 < 0 || d1 < 0 || d2 < 0) continue;
                float a = p0.Age * d0 + p1.Age * d1 + p2.Age * d2;
                int k = y * w + x;
                if (a >= newest[k]) continue;
                newest[k] = a;
                band[k] = p0.Band * d0 + p1.Band * d1 + p2.Band * d2;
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
