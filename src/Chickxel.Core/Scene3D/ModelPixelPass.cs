using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 3D 모델을 그린 결과 픽셀 다듬기(<see cref="ModelRenderSettings"/>의 픽셀 그림 다듬기): 반투명 없애기, 여러 그림이 함께 쓰는 팔레트로 색 줄이기, 외곽선.
/// <para>
/// 외곽선 규칙(모두 결과 픽셀 단위, 이웃은 상하좌우 넷 — 모서리 대각선 칸을 칠하지 않아 손으로 찍은 픽셀 선처럼 깔끔하다):
/// <list type="bullet">
/// <item>모델 픽셀 = 덮음(<see cref="ModelRenderLayers.Coverage"/>) 128 이상. 반투명 없애기·바탕 색과 상관없다.</item>
/// <item>겉 외곽선: 바깥이면 모델에서 상하좌우로 <see cref="ModelRenderSettings.OutlineWidth"/>걸음 안(맨해튼 거리)의 빈 픽셀을, 안쪽이면 빈 픽셀(그림 밖 포함)에서
/// 그만큼 안의 모델 픽셀을 칠한다.</item>
/// <item>안쪽 겹침선: 이웃한 두 모델 픽셀 중 먼 쪽 면을 그 법선 기울기대로 이어도 가까운 쪽 깊이에 못 미치면(맞춤 반지름의 <see cref="InnerThreshold"/> +
/// 픽셀 <see cref="InnerThresholdPixels"/>칸 넘게 앞) 먼 쪽 픽셀을 칠한다 — 앞 물체의 윤곽은 그대로 남는다. 둥근 몸은 바깥 픽셀일수록 면이 가팔라
/// 먼 쪽 기울기가 늘 깊이 차이를 설명하므로 선이 생기지 않고, 몸 앞의 팔은 뒤 몸통 면이 평평해 선이 생긴다.</item>
/// <item>각진 곳 선: 겹침이 아닌 이웃 모델 픽셀의 법선 사이 각도가 <see cref="ModelRenderSettings.OutlineCrease"/>보다 크면 카메라를 덜 보는(법선 Z가 작은) 쪽을 칠한다.</item>
/// <item>색 바뀌는 곳 선: 겹침·각진 곳이 아닌 이웃 모델 픽셀의 바탕 색(<see cref="ModelRenderLayers.Albedo"/> — 빛을 받기 전)이 OKLab 거리 × 100으로
/// <see cref="ModelRenderSettings.OutlineColorEdge"/>보다 다르면 바탕 색이 더 어두운(OKLab L이 작은) 쪽을 칠한다(같으면 아래·오른쪽 픽셀).</item>
/// <item>오브젝트 경계 선: 이웃 모델 픽셀의 오브젝트(<see cref="ModelRenderLayers.Object"/> — <see cref="ModelRenderSettings.OutlineObjects"/>로 가름)가 다르면
/// 겹침이든 맞닿음이든 먼 쪽 픽셀을 칠한다(안쪽 겹침선 다음, 각진 곳 선 앞).</item>
/// <item>안쪽 겹침선·각진 곳 선·색 바뀌는 곳 선·오브젝트 경계 선은 늘 1px(두께는 겉 외곽선만).</item>
/// <item>L자 모서리 없애기(<see cref="ModelRenderSettings.OutlineCleanCorners"/>, 겉 외곽선 두께 1일 때): 위 규칙으로 정한 선 픽셀 중 상하좌우 선 이웃이
/// 가로 하나·세로 하나뿐인 픽셀(L자 꺾임)을 위→아래·왼→오른 차례로 뺀다(뺀 픽셀은 다음 픽셀의 이웃에서 빠짐 — 계단 선이 대각선 한 줄로 남는다).
/// 모델 바깥 선 픽셀은 상하좌우 모델 이웃이 하나 이하일 때만 뺀다.</item>
/// <item>색: 고정이면 <see cref="ModelRenderSettings.OutlineColor"/>(불투명), 어둡게면 선 자리 모델 픽셀(바깥 선이면 붙은 모델 픽셀) 색의 OKLab 밝기에
/// 1 − <see cref="ModelRenderSettings.OutlineDarken"/>를 곱한 불투명 색.</item>
/// <item>선 자리는 모두 칠하기 전 값(덮음·깊이·법선)으로 먼저 정하고, 색은 칠하기 전 그림에서 읽는다 — 그린 선이 다른 선을 만들지 않는다.</item>
/// </list>
/// </para>
/// </summary>
public static class ModelPixelPass
{
    /// <summary>모델 픽셀로 볼 덮음(대표 색 고르기가 칠할지 정하는 문턱도 같음).</summary>
    internal const byte ModelCoverage = 128;
    /// <summary>안쪽 겹침선 문턱(맞춤 반지름 비율).</summary>
    private const float InnerThreshold = 0.05f;
    /// <summary>안쪽 겹침선 문턱에 더할 픽셀 크기 배수(작은 그림에서 오목한 곳·굽은 면의 픽셀 계단을 선으로 보지 않게).</summary>
    private const float InnerThresholdPixels = 1.5f;
    /// <summary>면 기울기를 셀 때 법선 Z의 하한(화면과 거의 나란한 면도 기울기를 유한하게).</summary>
    private const float MinFacing = 0.05f;
    private const int MaxOutlineWidth = 3;
    /// <summary>볼록한 모서리 밝은 선이 생기는 면 꺾임 각도(도).</summary>
    public const float HighlightAngle = 35;

    /// <summary>반투명 없애기: 알파 128 이상은 255, 나머지는 완전 투명(색도 0).</summary>
    public static void HardAlpha(PixelImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var px = image.Pixels;
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            px[i] = c.A >= 128 ? c.WithAlpha(255) : Color32.Transparent;
        }
    }

    /// <summary>
    /// 그림들의 보이는 픽셀(알파 0 아님) 모두로 팔레트 하나(<see cref="PaletteBuilder.Histogram"/> 픽셀 수 + <see cref="PaletteBuilder.KMeans"/>, 2~64색).
    /// <paramref name="colors"/>가 0 이하이거나 보이는 픽셀이 없으면 빈 목록.
    /// </summary>
    public static IReadOnlyList<Color32> Palette(IEnumerable<PixelImage> images, int colors)
    {
        ArgumentNullException.ThrowIfNull(images);
        if (colors <= 0) return [];
        var hist = PaletteBuilder.Histogram(images);
        if (hist.Count == 0) return [];
        return PaletteBuilder.KMeans(hist, Math.Clamp(colors, 2, PaletteBuilder.MaxColors)).Palette;
    }

    /// <summary>보이는 픽셀마다 OKLab에서 가장 가까운 팔레트 색으로(알파 그대로). 팔레트가 비면 그대로.</summary>
    public static void Remap(PixelImage image, IReadOnlyList<Color32> palette)
    {
        ArgumentNullException.ThrowIfNull(image);
        Remap([image], palette);
    }

    /// <summary>
    /// 그림들을 같은 팔레트로 줄인다(<see cref="Remap(PixelImage, IReadOnlyList{Color32})"/>와 같은 결과). 팔레트의 OKLab 값과 색마다 찾은 팔레트 색을
    /// 그림 사이에 함께 써서 프레임이 많아도 같은 색을 다시 찾지 않는다.
    /// </summary>
    public static void Remap(IReadOnlyList<PixelImage> images, IReadOnlyList<Color32> palette, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(palette);
        if (palette.Count == 0) return;
        var labs = new Lab[palette.Count];
        for (int i = 0; i < labs.Length; i++) labs[i] = OkLab.FromColor(palette[i]);
        var cache = new Dictionary<uint, Color32>();
        foreach (var image in images)
        {
            ct.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(image);
            var px = image.Pixels;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.A == 0) continue;
                uint key = c.Argb & 0x00FFFFFFu;
                if (!cache.TryGetValue(key, out var mapped))
                {
                    var lab = OkLab.FromColor(c);
                    int best = 0;
                    float bestD = float.MaxValue;
                    for (int k = 0; k < labs.Length; k++)
                    {
                        float d = Lab.DistanceSquared(lab, labs[k]);
                        if (d < bestD)
                        {
                            bestD = d;
                            best = k;
                        }
                    }
                    cache[key] = mapped = palette[best];
                }
                px[i] = mapped.WithAlpha(c.A);
            }
        }
    }

    /// <summary>
    /// 외톨이 픽셀 없애기(<see cref="ModelRenderSettings.RemoveStrayPixels"/>): 여덟 이웃 중 같은 색이 없는 불투명 픽셀을 상하좌우 불투명 이웃에서 가장 많은 색
    /// (같은 수면 왼·오·위·아래 순서로 먼저 센 색)으로 바꾼다. 둘 이상인 색이 없으면 그대로. 모든 픽셀을 바꾸기 전 그림으로 판단한다(바꾼 픽셀이 이웃 판단을 바꾸지 않음).
    /// </summary>
    public static void RemoveStrayPixels(PixelImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        int w = image.Width, h = image.Height;
        var src = image.Pixels;
        var copy = (Color32[])src.Clone();
        Span<Color32> near = stackalloc Color32[4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = copy[i];
                if (c.A != 255) continue;
                bool alone = true;
                for (int dy = -1; dy <= 1 && alone; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h || copy[ny * w + nx] != c) continue;
                        alone = false;
                        break;
                    }
                if (!alone) continue;
                int count = 0;
                if (x > 0 && copy[i - 1].A == 255) near[count++] = copy[i - 1];
                if (x < w - 1 && copy[i + 1].A == 255) near[count++] = copy[i + 1];
                if (y > 0 && copy[i - w].A == 255) near[count++] = copy[i - w];
                if (y < h - 1 && copy[i + w].A == 255) near[count++] = copy[i + w];
                int best = -1, bestVotes = 1;
                for (int a = 0; a < count; a++)
                {
                    int votes = 0;
                    for (int b = 0; b < count; b++)
                        if (near[b] == near[a]) votes++;
                    if (votes > bestVotes)
                    {
                        bestVotes = votes;
                        best = a;
                    }
                }
                if (best >= 0) src[i] = near[best];
            }
        }
    }

    /// <summary>
    /// 볼록한 모서리 밝은 선 자리(<see cref="ModelRenderSettings.EdgeHighlight"/>): 오른쪽·아래 이웃 모델 픽셀 쌍이 같은 오브젝트이고 겹치지 않으며(안쪽 겹침선 판정과 같음)
    /// 법선 사이 각도가 <see cref="HighlightAngle"/>보다 크고 화면 걸음 방향으로 법선이 바깥으로 벌어지면(볼록) 카메라를 더 보는(법선 Z가 큰) 쪽 픽셀 번호.
    /// 오목한 곳(방 안쪽 모서리)은 밝히지 않는다.
    /// </summary>
    public static int[] FindHighlights(ModelRenderLayers layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        int w = layers.Width, h = layers.Height;
        var coverage = layers.Coverage;
        var normal = layers.Normal;
        var objects = layers.Object;
        var depth = layers.Depth;
        float cosLimit = MathF.Cos(HighlightAngle * (MathF.PI / 180));
        var marked = new bool[w * h];
        int count = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (coverage[i] < ModelCoverage) continue;
                for (int dir = 0; dir < 2; dir++)
                {
                    int sx = dir == 0 ? 1 : 0, sy = 1 - sx;
                    if (x + sx >= w || y + sy >= h) continue;
                    int j = i + sx + sy * w;
                    if (coverage[j] < ModelCoverage || objects[i] != objects[j]) continue;
                    var ni = normal[i];
                    var nj = normal[j];
                    if (Vector3.Dot(ni, nj) >= cosLimit) continue;
                    // 화면 걸음(오른쪽 = 카메라 +X, 아래 = 카메라 −Y)으로 법선이 그 쪽으로 더 기울면 볼록.
                    if ((nj.X - ni.X) * sx - (nj.Y - ni.Y) * sy <= 0) continue;
                    bool iNear = depth[i] <= depth[j];
                    if (DepthEdge(layers, iNear ? j : i, iNear ? i : j, iNear ? -sx : sx, iNear ? -sy : sy)) continue;
                    int p = ni.Z >= nj.Z ? i : j;
                    if (marked[p]) continue;
                    marked[p] = true;
                    count++;
                }
            }
        var result = new int[count];
        for (int i = 0, k = 0; i < marked.Length; i++)
            if (marked[i]) result[k++] = i;
        return result;
    }

    /// <summary>밝은 선 자리의 불투명 픽셀 밝기(OKLab L)를 흰색 쪽으로 <paramref name="amount"/>(0~1)만큼 옮긴다.</summary>
    public static void PaintHighlights(PixelImage image, int[] pixels, float amount)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(pixels);
        amount = float.IsFinite(amount) ? Math.Clamp(amount, 0, 1) : 0;
        if (amount == 0) return;
        var px = image.Pixels;
        var cache = new Dictionary<uint, Color32>();
        foreach (int i in pixels)
        {
            var c = px[i];
            if (c.A == 0) continue;
            if (!cache.TryGetValue(c.Argb, out var lit)) cache[c.Argb] = lit = OkLab.ShiftLightness(c, amount);
            px[i] = lit;
        }
    }

    /// <summary>
    /// 한 프레임만 나타나는 선 지우기(<see cref="ModelRenderSettings.StableLines"/>): 프레임마다 외곽선 자리(<see cref="FindOutline"/>)에서, 겉 외곽선 자리
    /// (<paramref name="keep"/>)가 아닌 픽셀 가운데 앞뒤 프레임(되풀이 애니메이션 <paramref name="loop"/>이면 처음·끝도 서로 이웃) 어느 쪽에도 둘레 3×3 안에 선이 없는 것을 뺀 새 자리 목록.
    /// 프레임이 셋 미만이면 그대로.
    /// </summary>
    public static int[][] DropFlickerLines(int[][] marks, int[][] keep, int width, int height, bool loop = true)
    {
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(keep);
        int frames = marks.Length, n = width * height;
        if (frames < 3) return marks;
        bool[] Present(int f)
        {
            var on = new bool[n];
            for (int k = 0; k < marks[f].Length; k += 2) on[marks[f][k]] = true;
            return on;
        }
        bool Near(bool[] on, int i)
        {
            int x = i % width, y = i / width;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && on[ny * width + nx]) return true;
                }
            return false;
        }
        var result = new int[frames][];
        var prev = loop ? Present(frames - 1) : new bool[n];
        var cur = Present(0);
        for (int f = 0; f < frames; f++)
        {
            var next = loop || f + 1 < frames ? Present((f + 1) % frames) : new bool[n];
            var outer = new bool[n];
            for (int k = 0; k < keep[f].Length; k += 2) outer[keep[f][k]] = true;
            var list = new List<int>(marks[f].Length);
            for (int k = 0; k < marks[f].Length; k += 2)
            {
                int i = marks[f][k];
                if (!outer[i] && !Near(prev, i) && !Near(next, i)) continue;
                list.Add(i);
                list.Add(marks[f][k + 1]);
            }
            result[f] = [.. list];
            prev = cur;
            cur = next;
        }
        return result;
    }

    /// <summary>겉 외곽선만 남긴 설정(<see cref="DropFlickerLines"/>가 지우지 않을 자리를 찾을 때).</summary>
    internal static ModelRenderSettings OuterOnly(ModelRenderSettings s) => s with
    {
        OutlineInner = false, OutlineCrease = 0, OutlineColorEdge = 0, OutlineObjects = ModelOutlineObjects.Off,
    };

    /// <summary>설정대로 외곽선을 <see cref="ModelRenderLayers.Image"/>에 그린다(선 자리는 <paramref name="layers"/>의 덮음·깊이·법선, 색은 지금 그림에서).</summary>
    public static void Outline(ModelRenderLayers layers, ModelRenderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(layers);
        PaintOutline(layers.Image, FindOutline(layers, settings), settings);
    }

    /// <summary>
    /// 외곽선 자리: [칠할 픽셀, 색을 가져올 픽셀] 쌍을 이어 붙인 배열. 덮음·깊이·법선만 보므로 그 뒤 색을 바꿔도(반투명 없애기·색 줄이기) 그대로 쓸 수 있다 —
    /// 프레임이 많을 때 층 전체 대신 이것만 들고 있는다.
    /// </summary>
    internal static int[] FindOutline(ModelRenderLayers layers, ModelRenderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(settings);
        int w = layers.Width, h = layers.Height, n = w * h;
        var coverage = layers.Coverage;
        var model = new bool[n];
        for (int i = 0; i < n; i++) model[i] = coverage[i] >= ModelCoverage;
        var source = new int[n];
        Array.Fill(source, -1);
        if (settings.OutlineOuter)
        {
            int width = Math.Clamp(settings.OutlineWidth, 1, MaxOutlineWidth);
            if (settings.OutlineOutside) GrowOutside(model, source, w, h, width);
            else GrowInside(model, source, w, h, width);
        }
        float crease = float.IsFinite(settings.OutlineCrease) ? Math.Min(settings.OutlineCrease, 180) : 0;
        float colorEdge = float.IsFinite(settings.OutlineColorEdge) ? Math.Max(0, settings.OutlineColorEdge) : 0;
        bool objects = settings.OutlineObjects != ModelOutlineObjects.Off;
        if (settings.OutlineInner || crease > 0 || colorEdge > 0 || objects) FindEdges(layers, model, source, settings.OutlineInner, crease, colorEdge, objects);
        if (settings.OutlineCleanCorners && !(settings.OutlineOuter && settings.OutlineWidth > 1)) CleanCorners(model, source, w, h);
        int count = 0;
        for (int i = 0; i < n; i++)
            if (source[i] >= 0) count++;
        var marks = new int[count * 2];
        int at = 0;
        for (int i = 0; i < n; i++)
        {
            if (source[i] < 0) continue;
            marks[at++] = i;
            marks[at++] = source[i];
        }
        return marks;
    }

    /// <summary><see cref="FindOutline"/>의 자리를 칠한다(색은 모두 칠하기 전 그림에서 읽음).</summary>
    internal static void PaintOutline(PixelImage image, int[] marks, ModelRenderSettings settings)
    {
        if (marks.Length == 0) return;
        var px = image.Pixels;
        var colors = new Color32[marks.Length / 2];
        if (settings.OutlineColorMode == ModelOutlineColor.Darken)
        {
            float amount = float.IsFinite(settings.OutlineDarken) ? Math.Clamp(settings.OutlineDarken, 0, 1) : 0.5f;
            var cache = new Dictionary<uint, Color32>();
            for (int k = 0; k < colors.Length; k++)
            {
                var c = px[marks[2 * k + 1]].WithAlpha(255);
                if (!cache.TryGetValue(c.Argb, out var dark)) cache[c.Argb] = dark = OkLab.ShiftLightness(c, -amount).WithAlpha(255);
                colors[k] = dark;
            }
        }
        else
        {
            Array.Fill(colors, settings.OutlineColor.WithAlpha(255));
        }
        for (int k = 0; k < colors.Length; k++) px[marks[2 * k]] = colors[k];
    }

    /// <summary>바깥 겉 외곽선: 한 걸음마다 상하좌우 이웃(왼·오·위·아래 순)이 이미 닿은 빈 픽셀을 더하고, 색은 그 이웃이 가져온 모델 픽셀에서.</summary>
    private static void GrowOutside(bool[] model, int[] source, int w, int h, int width)
    {
        int n = w * h;
        var owner = new int[n];
        for (int i = 0; i < n; i++) owner[i] = model[i] ? i : -1;
        var next = new int[n];
        for (int step = 0; step < width; step++)
        {
            Array.Copy(owner, next, n);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x;
                    if (owner[i] >= 0) continue;
                    int o = -1;
                    if (x > 0 && owner[i - 1] >= 0) o = owner[i - 1];
                    else if (x < w - 1 && owner[i + 1] >= 0) o = owner[i + 1];
                    else if (y > 0 && owner[i - w] >= 0) o = owner[i - w];
                    else if (y < h - 1 && owner[i + w] >= 0) o = owner[i + w];
                    if (o < 0) continue;
                    next[i] = o;
                    source[i] = o;
                }
            }
            (owner, next) = (next, owner);
        }
    }

    /// <summary>안쪽 겉 외곽선: 첫 걸음은 상하좌우에 빈 픽셀(그림 밖 포함)이 있는 모델 픽셀, 다음 걸음은 앞 걸음 픽셀과 맞닿은 모델 픽셀.</summary>
    private static void GrowInside(bool[] model, int[] source, int w, int h, int width)
    {
        var ring = new byte[w * h];
        for (int step = 1; step <= width; step++)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x;
                    if (!model[i] || ring[i] != 0) continue;
                    bool hit = step == 1
                        ? x == 0 || y == 0 || x == w - 1 || y == h - 1 || !model[i - 1] || !model[i + 1] || !model[i - w] || !model[i + w]
                        : (x > 0 && ring[i - 1] == step - 1) || (x < w - 1 && ring[i + 1] == step - 1)
                            || (y > 0 && ring[i - w] == step - 1) || (y < h - 1 && ring[i + w] == step - 1);
                    if (!hit) continue;
                    ring[i] = (byte)step;
                    source[i] = i;
                }
            }
        }
    }

    /// <summary>
    /// L자 모서리 없애기: 위→아래·왼→오른 차례로, 상하좌우 선 이웃이 가로 하나·세로 하나뿐인 선 픽셀을 뺀다(바로 반영 — 뺀 픽셀은 다음 픽셀의 이웃이 아님).
    /// 두 이웃은 서로 대각선으로 닿아 있어 선이 끊기지 않는다. 모델 바깥 픽셀은 상하좌우 모델 이웃이 둘 이상이면(오목한 안쪽 모서리) 남긴다.
    /// </summary>
    private static void CleanCorners(bool[] model, int[] source, int w, int h)
    {
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                if (source[i] < 0) continue;
                int horizontal = (x > 0 && source[i - 1] >= 0 ? 1 : 0) + (x < w - 1 && source[i + 1] >= 0 ? 1 : 0);
                int vertical = (y > 0 && source[i - w] >= 0 ? 1 : 0) + (y < h - 1 && source[i + w] >= 0 ? 1 : 0);
                if (horizontal != 1 || vertical != 1) continue;
                if (!model[i])
                {
                    int touching = (x > 0 && model[i - 1] ? 1 : 0) + (x < w - 1 && model[i + 1] ? 1 : 0)
                                   + (y > 0 && model[i - w] ? 1 : 0) + (y < h - 1 && model[i + w] ? 1 : 0);
                    if (touching > 1) continue;
                }
                source[i] = -1;
            }
        }
    }

    /// <summary>오른쪽·아래 이웃 쌍마다 안쪽 겹침선·오브젝트 경계 선·각진 곳 선·색 바뀌는 곳 선(앞 규칙에 걸린 쌍은 뒤 규칙을 보지 않음).</summary>
    private static void FindEdges(ModelRenderLayers layers, bool[] model, int[] source, bool inner, float crease, float colorEdge, bool objects)
    {
        int w = layers.Width, h = layers.Height;
        var objectIds = layers.Object;
        var depth = layers.Depth;
        var normal = layers.Normal;
        float cosLimit = crease > 0 ? MathF.Cos(crease * (MathF.PI / 180)) : float.NegativeInfinity;
        // 색 문턱은 OKLab 거리 × 100 — 제곱 거리로 비교. 바탕 색은 모델 픽셀만, 같은 색은 한 번만 바꾼다.
        float colorLimit = colorEdge / 100 * (colorEdge / 100);
        Lab[]? labs = null;
        if (colorEdge > 0)
        {
            labs = new Lab[w * h];
            var albedo = layers.Albedo;
            var cache = new Dictionary<uint, Lab>();
            for (int i = 0; i < labs.Length; i++)
            {
                if (!model[i]) continue;
                uint key = albedo[i].Argb & 0x00FFFFFFu;
                if (!cache.TryGetValue(key, out var lab)) cache[key] = lab = OkLab.FromColor(albedo[i]);
                labs[i] = lab;
            }
        }
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                if (!model[i]) continue;
                for (int dir = 0; dir < 2; dir++)
                {
                    int sx = dir == 0 ? 1 : 0, sy = 1 - sx;
                    if (x + sx >= w || y + sy >= h) continue;
                    int j = i + sx + sy * w;
                    if (!model[j]) continue;
                    // 먼 쪽 → 가까운 쪽 걸음(화면 x 오른쪽, y 아래).
                    bool iNear = depth[i] <= depth[j];
                    int near = iNear ? i : j, far = iNear ? j : i;
                    int stepX = iNear ? -sx : sx, stepY = iNear ? -sy : sy;
                    bool overlap = DepthEdge(layers, far, near, stepX, stepY);
                    if (overlap && inner)
                    {
                        source[far] = far;
                        continue;
                    }
                    // 다른 오브젝트끼리는 겹치든 맞닿든 먼 쪽에 선(앞 오브젝트 윤곽은 그대로).
                    if (objects && objectIds[i] != objectIds[j])
                    {
                        source[far] = far;
                        continue;
                    }
                    if (overlap) continue;
                    if (crease > 0 && Vector3.Dot(normal[i], normal[j]) < cosLimit)
                    {
                        int p = normal[i].Z < normal[j].Z ? i : j;
                        source[p] = p;
                        continue;
                    }
                    if (labs != null && Lab.DistanceSquared(labs[i], labs[j]) > colorLimit)
                    {
                        int p = labs[i].L < labs[j].L ? i : j;
                        source[p] = p;
                    }
                }
            }
        }
    }

    /// <summary>
    /// 먼 픽셀 <paramref name="far"/>의 면(법선이 정하는 평면)을 화면 한 칸(<paramref name="stepX"/>, <paramref name="stepY"/>)만큼 이었을 때의 깊이보다
    /// 가까운 픽셀 <paramref name="near"/>가 문턱 넘게 앞이면 겹침.
    /// </summary>
    private static bool DepthEdge(ModelRenderLayers layers, int far, int near, int stepX, int stepY)
    {
        var nf = layers.Normal[far];
        float ps = layers.PixelSize(far);
        // 평면 n·Δ = 0에서 깊이(카메라 반대쪽) 변화 = (nx Δx + ny Δy) / nz, 화면 y 아래 = 카메라 Y 반대.
        float predicted = layers.Depth[far] + (nf.X * stepX - nf.Y * stepY) * ps / MathF.Max(nf.Z, MinFacing);
        return layers.Depth[near] < predicted - (InnerThreshold + InnerThresholdPixels * ps);
    }
}
