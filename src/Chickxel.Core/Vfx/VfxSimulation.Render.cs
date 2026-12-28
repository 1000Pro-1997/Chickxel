using System.Runtime.InteropServices;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

public sealed partial class VfxSimulation
{
    private int[] _order = [];
    /// <summary>리본 덮음 버퍼(화면 픽셀마다 가장 새로운 리본 나이 비율, 2 = 안 덮임) — 겹친 토막·이음매를 한 번만 칠한다.</summary>
    private float[] _cover = [];
    /// <summary>Unity 리본: 점마다 앞에서 잰 길이 비율(<see cref="RibbonLengths"/>).</summary>
    private double[] _ribFrac = [];
    private const int RibbonLut = 65;

    /// <summary>저장 좌표 → 월드: 월드 방출기는 그대로, 따라 움직이는 방출기는 효과 자리·회전으로.</summary>
    private readonly struct Frame(double ox, double oy, double deg)
    {
        public readonly double Ox = ox, Oy = oy, Deg = deg, C = Math.Cos(deg * (Math.PI / 180)), S = Math.Sin(deg * (Math.PI / 180));

        public (double X, double Y) Apply(double x, double y) => (Ox + C * x - S * y, Oy + S * x + C * y);
    }

    private Frame FrameOf(EmitterState s) => s.WorldSpace ? new Frame(0, 0, 0) : new Frame(OriginX, OriginY, Fin(OriginRotation));

    /// <summary>
    /// 파티클을 <paramref name="target"/>에 그린다(대상 1픽셀 = 월드 1px, 월드 점 (<paramref name="viewCenterX"/>, <paramref name="viewCenterY"/>)가 대상 가운데, y는 화면으로 뒤집음).
    /// 방출기는 Order, 같으면 목록 차례로 겹친다. <see cref="Look"/>이 엔진이면 그 엔진이 그리는 대로(리본 굵기·꼬리·빠진 방출기).
    /// </summary>
    public void Render(PixelImage target, double viewCenterX, double viewCenterY, bool clear = true)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        Sync();
        Prime();
        if (clear) target.Clear();
        int w = target.Width, h = target.Height;
        var dst = MemoryMarshal.Cast<Color32, uint>(target.Pixels.AsSpan());
        // 화면 x = 월드 x − left, 화면 y = top − 월드 y
        double left = viewCenterX - w * 0.5, top = viewCenterY + h * 0.5;
        // Unity는 리본·꼬리의 굵기·색을 자국 길이의 비율로 편다(TrailRenderer·Trails 모듈)
        bool byLength = _look == VfxLook.Unity;
        foreach (int si in SortedStates())
        {
            var s = _states[si];
            var e = s.Emitter;
            if (!e.Enabled || !Shown(s)) continue;
            int mode = BlendMode(e);
            var xf = FrameOf(s);
            if (s.RibCount > 1) DrawRibbon(dst, w, h, s, xf, left, top, mode, byLength);
            if (s.Count == 0) continue;
            if (s.IsActor)
            {
                DrawActors(dst, w, h, s, xf, left, top, mode);
                continue;
            }
            // Godot 2D 파티클 꼬리는 머리 그림 대신 띠만 그린다
            bool trailOnly = _look == VfxLook.Godot && e.Trail;
            var tex = ResolveTexture(s);
            var sheet = MemoryMarshal.Cast<Color32, uint>(tex.Sheet.Pixels.AsSpan());
            int sheetW = tex.Sheet.Width, fw = Math.Max(1, tex.FrameWidth), fh = Math.Max(1, tex.FrameHeight);
            double pivX = PivotOf(tex.PivotX, fw), pivY = PivotOf(tex.PivotY, fh);
            for (int i = 0; i < s.Count; i++)
            {
                ref var p = ref s.Particles[i];
                if (!Appearance(s, tex.FrameCount, ref p, out double scale, out uint tint, out int frame, out double rot)) continue;
                var (wx, wy) = xf.Apply(p.X, p.Y);
                double sx = wx - left, sy = top - wy;
                if (p.Trail >= 0) DrawTrail(dst, w, h, s, ref p, tint, xf, left, top, mode, byLength);
                if (scale <= 0 || trailOnly) continue;
                var (fx0, fy0) = tex.FrameOrigin(frame);
                bool tiny = fw * scale <= 1 && fh * scale <= 1;
                if (tiny || !DrawSprite(dst, w, h, sheet, sheetW, fx0, fy0, fw, fh, pivX, pivY, sx, sy, scale, scale, rot + xf.Deg, tint, mode))
                    DrawDot(dst, w, h, sx, sy, Mul(Dot(s, tex, frame).Argb, tint), mode);
            }
        }
    }

    /// <summary>섞기 방식(<see cref="Blend"/>): 1 = 더하기, 2 = 선형 색 공간(<see cref="LinearBlending"/>).</summary>
    private int BlendMode(VfxEmitter e) => (e.Blend == VfxBlend.Additive ? 1 : 0) | (LinearBlending ? 2 : 0);

    /// <summary>잔상 파티클: 태어날 때 뜬 대상 그림을 그 중심점·크기(대상 크기 × 파티클 크기)·회전으로, 색을 곱해.</summary>
    private static void DrawActors(Span<uint> dst, int w, int h, EmitterState s, in Frame xf, double left, double top, int mode)
    {
        for (int i = 0; i < s.Count; i++)
        {
            ref var p = ref s.Particles[i];
            if (!Appearance(s, 1, ref p, out double scale, out uint tint, out _, out double rot)) continue;
            var (wx, wy) = xf.Apply(p.X, p.Y);
            double sx = wx - left, sy = top - wy;
            if (p.Trail >= 0) DrawTrail(dst, w, h, s, ref p, tint, xf, left, top, mode, false);
            var a = p.Actor;
            if (a is null || scale <= 0) continue;
            double scx = Fin(a.ScaleX) * scale, scy = Fin(a.ScaleY) * scale;
            if (scx == 0 || scy == 0) continue;
            var img = a.Image;
            var px = MemoryMarshal.Cast<Color32, uint>(img.Pixels.AsSpan());
            if (!DrawSprite(dst, w, h, px, img.Width, 0, 0, img.Width, img.Height, Fin(a.PivotX), Fin(a.PivotY), sx, sy, scx, scy, rot + xf.Deg, tint, mode))
                DrawDot(dst, w, h, sx, sy, tint, mode);
        }
    }

    private static double PivotOf(double pivot, int size) => double.IsFinite(pivot) ? pivot : size * 0.5;

    /// <summary>지금 그려지는 파티클 사각형(회전 포함, 꼬리 포함)과 리본을 모두 합친 범위(월드 px).</summary>
    public VfxBounds Bounds()
    {
        Sync();
        Prime();
        var b = VfxBounds.Empty;
        foreach (var s in _states)
        {
            var e = s.Emitter;
            if (!e.Enabled || !Shown(s)) continue;
            var xf = FrameOf(s);
            if (s.RibCount > 1) b = RibbonBounds(s, xf, b);
            if (s.Count == 0) continue;
            VfxTexture? tex = s.IsActor ? null : ResolveTexture(s);
            int fw = tex is null ? 1 : Math.Max(1, tex.FrameWidth), fh = tex is null ? 1 : Math.Max(1, tex.FrameHeight);
            double pivX = tex is null ? 0 : PivotOf(tex.PivotX, fw), pivY = tex is null ? 0 : PivotOf(tex.PivotY, fh);
            double trailHalf = Math.Max(Fin(e.TrailWidth) * 0.5, 0.6), trailLife = TrailLife(e);
            for (int i = 0; i < s.Count; i++)
            {
                ref var p = ref s.Particles[i];
                if (!Appearance(s, tex?.FrameCount ?? 1, ref p, out double scale, out _, out _, out double rot)) continue;
                var (x, y) = xf.Apply(p.X, p.Y);
                if (scale > 0)
                {
                    double scx = scale, scy = scale;
                    int iw = fw, ih = fh;
                    double ppx = pivX, ppy = pivY;
                    if (p.Actor is { } a)
                    {
                        (iw, ih, ppx, ppy) = (a.Image.Width, a.Image.Height, Fin(a.PivotX), Fin(a.PivotY));
                        scx *= Fin(a.ScaleX);
                        scy *= Fin(a.ScaleY);
                    }
                    if (scx != 0 && scy != 0)
                    {
                        double rad = (rot + xf.Deg) * (Math.PI / 180);
                        SpriteExtents(iw, ih, ppx, ppy, MinScale(scx, iw), MinScale(scy, ih), Math.Cos(rad), Math.Sin(rad),
                            out double minX, out double maxX, out double minY, out double maxY);
                        AtLeastOnePixel(ref minX, ref maxX);
                        AtLeastOnePixel(ref minY, ref maxY);
                        b = b.Include(x + minX, y + minY, x + maxX, y + maxY);
                    }
                }
                if (p.Trail < 0) continue;
                int slot = p.Trail, cap = s.TrailCap, len = s.TrailLen[slot], head = s.TrailHead[slot];
                for (int k = 1; k <= len; k++)
                {
                    int at = slot * cap + (head - k + cap) % cap;
                    if (p.Age - s.TrailA[at] > trailLife + s.TrailInterval) break;
                    var (tx, ty) = xf.Apply(s.TrailX[at], s.TrailY[at]);
                    b = b.Include(tx - trailHalf, ty - trailHalf, tx + trailHalf, ty + trailHalf);
                }
            }
        }
        return b;
    }

    /// <summary>1px보다 좁은 범위는 가운데 기준 1px로(아주 작은 파티클도 한 점은 그려짐).</summary>
    private static void AtLeastOnePixel(ref double min, ref double max)
    {
        if (max - min >= 1) return;
        double c = (min + max) * 0.5;
        min = c - 0.5;
        max = c + 0.5;
    }

    /// <summary>살아 있는 리본 점들(끝을 자를 마지막 점 포함)에 앞쪽 굵기 반을 더한 범위.</summary>
    private VfxBounds RibbonBounds(EmitterState s, in Frame xf, VfxBounds b)
    {
        double life = TrailLife(s.Emitter), half = Math.Max(Fin(s.Emitter.TrailWidth) * 0.5, 0.5);
        for (int k = 0; k < s.RibCount; k++)
        {
            int at = RibAt(s, k);
            bool alive = Time - s.RibT[at] < life;
            if (!alive && k + 1 < s.RibCount)
            {
                int next = RibAt(s, k + 1);
                alive = !s.RibBreak[next] && Time - s.RibT[next] < life;
            }
            if (!alive) continue;
            var (x, y) = xf.Apply(s.RibX[at], s.RibY[at]);
            b = b.Include(x - half, y - half, x + half, y + half);
        }
        return b;
    }

    private static double TrailLife(VfxEmitter e) => double.IsFinite(e.TrailLifetime) ? Math.Clamp(e.TrailLifetime, 0.01, 5) : 0.15;

    /// <summary>방출기 차례: Order, 같으면 목록 차례(삽입 정렬 — 할당 없음).</summary>
    private ReadOnlySpan<int> SortedStates()
    {
        int n = _states.Count;
        if (_order.Length != n) _order = new int[n];
        for (int i = 0; i < n; i++)
        {
            int j = i, order = _states[i].Emitter.Order;
            while (j > 0 && _states[_order[j - 1]].Emitter.Order > order)
            {
                _order[j] = _order[j - 1];
                j--;
            }
            _order[j] = i;
        }
        return _order;
    }

    /// <summary>방출기 그림(넣은 그림 → 기본 그림 → 점). 대표 색 캐시는 그릴 때마다 비운다(그림을 그 자리에서 고쳐도 맞게).</summary>
    private VfxTexture ResolveTexture(EmitterState s)
    {
        var id = s.Emitter.Texture;
        VfxTexture? tex = null;
        foreach (var t in _effect.Textures)
            if (t.Id == id)
            {
                tex = t;
                break;
            }
        if (tex == null)
            tex = s.Tex != null && s.Tex.Id == id && s.Tex.Id.StartsWith(VfxBuiltinTextures.Prefix, StringComparison.Ordinal)
                ? s.Tex
                : VfxBuiltinTextures.Get(id) ?? VfxBuiltinTextures.Get(VfxBuiltinTextures.Dot)!;
        int frames = Math.Max(1, tex.FrameCount);
        if (s.TexDots.Length != frames) s.TexDots = new Color32[frames];
        Array.Fill(s.TexDots, NotCounted);
        s.Tex = tex;
        return tex;
    }

    /// <summary>대표 색을 아직 세지 않은 칸 표시(알파 0인 색 — 실제 대표 색으로는 쓰지 않음).</summary>
    private static readonly Color32 NotCounted = new(1);

    /// <summary>프레임의 대표 색(아주 작게 그릴 때 한 점): 가운데 픽셀, 투명하면 가장 진한 픽셀.</summary>
    private static Color32 Dot(EmitterState s, VfxTexture tex, int frame)
    {
        ref var dot = ref s.TexDots[Math.Clamp(frame, 0, s.TexDots.Length - 1)];
        if (dot != NotCounted) return dot;
        var (x0, y0) = tex.FrameOrigin(frame);
        var sheet = tex.Sheet;
        int fw = tex.FrameWidth, fh = tex.FrameHeight;
        var best = sheet.Get(x0 + fw / 2, y0 + fh / 2);
        if (best.A == 0)
            for (int y = 0; y < fh; y++)
                for (int x = 0; x < fw; x++)
                {
                    var c = sheet.Get(x0 + x, y0 + y);
                    if (c.A > best.A) best = c;
                }
        dot = best == NotCounted ? Color32.Transparent : best;
        return dot;
    }

    /// <summary>지금 모습: 크기 배율, 색(처음 색 × 수명 색), 프레임, 회전(°, 저장 좌표). 안 보이면 false.</summary>
    private static bool Appearance(EmitterState s, int frameCount, ref VfxParticle p, out double scale, out uint tint, out int frame, out double rot)
    {
        var e = s.Emitter;
        double t = p.Life > 0 ? Math.Clamp(p.Age / p.Life, 0, 1) : 1;
        tint = Mul(p.Color.Argb, e.ColorOverLife.Evaluate(t).Argb);
        scale = p.Size * e.SizeOverLife.Evaluate(t);
        if (!double.IsFinite(scale)) scale = 0;
        int count = Math.Max(1, frameCount);
        frame = count == 1 ? 0 : e.FrameMode switch
        {
            VfxFrameMode.Fps => (int)((long)Math.Floor(p.Age * Math.Max(0, Fin(e.FrameRate))) % count),
            VfxFrameMode.Random => Math.Min(count - 1, (int)(p.FrameU * count)),
            _ => Math.Min(count - 1, (int)(t * count)),
        };
        rot = e.AlignToVelocity ? Math.Atan2(p.Vy, p.Vx) * (180 / Math.PI) : p.Rotation;
        return tint >> 24 != 0;
    }

    // ── 래스터

    /// <summary>1px보다 얇아지지 않게 한 크기(부호 = 뒤집기는 그대로).</summary>
    private static double MinScale(double scale, int size) => (double.IsNegative(scale) ? -1 : 1) * Math.Max(Math.Abs(scale), 1.0 / size);

    /// <summary>
    /// 그림 사각형(중심점 기준, 크기·회전 적용)의 월드 범위(중심점에서의 거리, y 위 +). (c, s) = 회전의 cos·sin.
    /// </summary>
    private static void SpriteExtents(int fw, int fh, double pivX, double pivY, double sclX, double sclY, double c, double s,
        out double minX, out double maxX, out double minY, out double maxY)
    {
        double u0 = -pivX * sclX, u1 = (fw - pivX) * sclX, v0 = pivY * sclY, v1 = (pivY - fh) * sclY;
        minX = minY = double.PositiveInfinity;
        maxX = maxY = double.NegativeInfinity;
        for (int k = 0; k < 4; k++)
        {
            double u = (k & 1) == 0 ? u0 : u1, v = (k & 2) == 0 ? v0 : v1;
            double x = c * u - s * v, y = s * u + c * v;
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }
    }

    /// <summary>
    /// 그림 프레임을 중심점(<paramref name="pivX"/>, <paramref name="pivY"/> — 프레임 px, y 아래 +)을 화면 (<paramref name="cx"/>, <paramref name="cy"/>)에 두고
    /// 늘이고(음수 = 뒤집기) 돌려 가장 가까운 텍셀로 그린다(화면 픽셀 가운데를 그림 쪽으로 거꾸로 옮겨 봄). 1px보다 얇은 쪽은 1px로.
    /// 그림 사각형 안에 든 픽셀 가운데가 하나라도 있었으면 true.
    /// </summary>
    private static bool DrawSprite(Span<uint> dst, int w, int h, ReadOnlySpan<uint> sheet, int sheetW, int fx0, int fy0, int fw, int fh,
        double pivX, double pivY, double cx, double cy, double scaleX, double scaleY, double rotDeg, uint tint, int mode)
    {
        double sclX = MinScale(scaleX, fw), sclY = MinScale(scaleY, fh);
        double rad = rotDeg * (Math.PI / 180), c = Math.Cos(rad), s = Math.Sin(rad);
        SpriteExtents(fw, fh, pivX, pivY, sclX, sclY, c, s, out double minX, out double maxX, out double minY, out double maxY);
        double x0d = Math.Ceiling(cx + minX - 0.5), x1d = Math.Floor(cx + maxX - 0.5);
        double y0d = Math.Ceiling(cy - maxY - 0.5), y1d = Math.Floor(cy - minY - 0.5);
        if (x1d < x0d || y1d < y0d) return false;
        if (x1d < 0 || y1d < 0 || x0d >= w || y0d >= h) return true; // 화면 밖(점 대신 찍지 않게 맞은 것으로)
        int x0 = (int)Math.Max(0, x0d), x1 = (int)Math.Min(w - 1, x1d), y0 = (int)Math.Max(0, y0d), y1 = (int)Math.Min(h - 1, y1d);
        // 텍셀 좌표 tx = pivX + (c·dx + s·dyUp)/sclX, ty = pivY − (−s·dx + c·dyUp)/sclY
        double dtx = c / sclX, dty = s / sclY;
        double dx0 = x0 + 0.5 - cx;
        bool hit = false;
        for (int y = y0; y <= y1; y++)
        {
            double dyUp = cy - (y + 0.5);
            double tx = pivX + (c * dx0 + s * dyUp) / sclX;
            double ty = pivY - (c * dyUp - s * dx0) / sclY;
            var row = dst.Slice(y * w + x0, x1 - x0 + 1);
            for (int i = 0; i < row.Length; i++, tx += dtx, ty += dty)
            {
                if (!(tx >= 0 && tx < fw && ty >= 0 && ty < fh)) continue;
                hit = true;
                uint texel = sheet[(fy0 + (int)ty) * sheetW + fx0 + (int)tx];
                if (texel >> 24 == 0) continue;
                row[i] = Blend(row[i], Mul(texel, tint), mode);
            }
        }
        if (hit) return true;
        // 화면 안 범위만 보았으므로 화면 밖에 걸친 그림은 맞은 것으로(점을 따로 찍지 않음)
        return x0d < 0 || y0d < 0 || x1d >= w || y1d >= h;
    }

    private static void DrawDot(Span<uint> dst, int w, int h, double sx, double sy, uint color, int mode)
    {
        if (color >> 24 == 0) return;
        double fx = Math.Floor(sx), fy = Math.Floor(sy);
        if (fx < 0 || fy < 0 || fx >= w || fy >= h) return;
        ref uint d = ref dst[(int)fy * w + (int)fx];
        d = Blend(d, color, mode);
    }

    /// <summary>
    /// 꼬리: 지금 자리에서 지나온 자리로 굵기 TrailWidth → 0, 알파도 → 0으로 가늘어지는 꺾은선. <paramref name="byLength"/>면 Unity Trails 모듈처럼
    /// 굵기·알파를 나이 대신 자국 길이의 비율로 펴고, 끝은 꼬리 수명이 지난 점에서 끊는다(자르지 않음).
    /// </summary>
    private static void DrawTrail(Span<uint> dst, int w, int h, EmitterState s, ref VfxParticle p, uint tint, in Frame xf, double left, double top, int mode, bool byLength)
    {
        int slot = p.Trail, cap = s.TrailCap, len = s.TrailLen[slot], head = s.TrailHead[slot];
        double life = TrailLife(s.Emitter), width = Math.Max(0, Fin(s.Emitter.TrailWidth));
        var (wx, wy) = xf.Apply(p.X, p.Y);
        double ax = wx - left, ay = top - wy, af = 0, total = 0, run = 0;
        if (byLength)
        {
            double qx = ax, qy = ay;
            for (int k = 1; k <= len; k++)
            {
                int at = slot * cap + (head - k + cap) % cap;
                if ((p.Age - s.TrailA[at]) / life > 1) break;
                (wx, wy) = xf.Apply(s.TrailX[at], s.TrailY[at]);
                double nx = wx - left, ny = top - wy;
                total += Math.Sqrt((nx - qx) * (nx - qx) + (ny - qy) * (ny - qy));
                (qx, qy) = (nx, ny);
            }
            if (total <= 1e-9) return;
        }
        for (int k = 1; k <= len; k++)
        {
            int at = slot * cap + (head - k + cap) % cap;
            (wx, wy) = xf.Apply(s.TrailX[at], s.TrailY[at]);
            double bx = wx - left, by = top - wy, bf = (p.Age - s.TrailA[at]) / life;
            if (byLength)
            {
                if (bf > 1) break;
                run += Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                bf = Math.Min(1, run / total);
            }
            else if (bf > 1)
            {
                // 끝을 수명 1에서 자른다
                double f = bf - af > 1e-12 ? (1 - af) / (bf - af) : 0;
                bx = ax + (bx - ax) * f;
                by = ay + (by - ay) * f;
                bf = 1;
            }
            DrawSegment(dst, w, h, ax, ay, bx, by, width * 0.5 * (1 - af), width * 0.5 * (1 - bf), 1 - af, 1 - bf, tint, mode);
            if (bf >= 1) break;
            (ax, ay, af) = (bx, by, bf);
        }
    }

    // ── 리본

    /// <summary>리본 점 <paramref name="k"/>의 화면 자리.</summary>
    private static (double X, double Y) RibScreen(EmitterState s, int k, in Frame xf, double left, double top)
    {
        int at = RibAt(s, k);
        var (x, y) = xf.Apply(s.RibX[at], s.RibY[at]);
        return (x - left, top - y);
    }

    /// <summary>리본 점 <paramref name="k"/>의 화면 접선(단위, 같은 토막 이웃 점으로). 없으면 (0, 0).</summary>
    private static (double X, double Y) RibTangent(EmitterState s, int k, in Frame xf, double left, double top)
    {
        bool hasPrev = k > 0 && !s.RibBreak[RibAt(s, k)], hasNext = k + 1 < s.RibCount && !s.RibBreak[RibAt(s, k + 1)];
        var (ax, ay) = RibScreen(s, hasPrev ? k - 1 : k, xf, left, top);
        var (bx, by) = RibScreen(s, hasNext ? k + 1 : k, xf, left, top);
        double dx = bx - ax, dy = by - ay, l = Math.Sqrt(dx * dx + dy * dy);
        return l > 1e-9 ? (dx / l, dy / l) : (0, 0);
    }

    /// <summary>
    /// 리본: 점 사이마다 앞(굵기 TrailWidth) → 끝(0)으로 가늘어지는 사각형을 덮음 버퍼에 가장 새로운 나이로 적고, 한 번에 색(처음 색 × 수명 색)을 칠한다.
    /// <paramref name="byLength"/>면 Unity TrailRenderer처럼 굵기·색을 나이 대신 앞에서 잰 길이의 비율로 펴고, 끝은 수명이 지난 점에서 끊는다(자르지 않음).
    /// </summary>
    private void DrawRibbon(Span<uint> dst, int w, int h, EmitterState s, in Frame xf, double left, double top, int mode, bool byLength)
    {
        var e = s.Emitter;
        double life = TrailLife(e), half = Math.Max(0, Fin(e.TrailWidth)) * 0.5, now = Time;
        if (_cover.Length < w * h)
        {
            _cover = new float[w * h];
            Array.Fill(_cover, 2f);
        }
        if (byLength && !RibbonLengths(s, xf, left, top, life)) return;
        int bx0 = int.MaxValue, by0 = int.MaxValue, bx1 = -1, by1 = -1;
        for (int k = 1; k < s.RibCount; k++)
        {
            int j = RibAt(s, k), i = RibAt(s, k - 1);
            if (s.RibBreak[j]) continue;
            double fi = (now - s.RibT[i]) / life, fj = (now - s.RibT[j]) / life;
            if (fj >= 1 || byLength && fi > 1) continue;
            var (pix, piy) = RibScreen(s, k - 1, xf, left, top);
            var (pjx, pjy) = RibScreen(s, k, xf, left, top);
            double sx = pjx - pix, sy = pjy - piy;
            if (sx * sx + sy * sy < 1e-12) continue;
            var (tix, tiy) = RibTangent(s, k - 1, xf, left, top);
            var (tjx, tjy) = RibTangent(s, k, xf, left, top);
            double sl = Math.Sqrt(sx * sx + sy * sy);
            if (tix == 0 && tiy == 0) (tix, tiy) = (sx / sl, sy / sl);
            if (tjx == 0 && tjy == 0) (tjx, tjy) = (sx / sl, sy / sl);
            if (byLength) (fi, fj) = (_ribFrac[k - 1], _ribFrac[k]);
            else if (fi > 1)
            {
                // 끝을 수명 1에서 자른다
                double f = (1 - fj) / (fi - fj);
                pix = pjx - sx * f;
                piy = pjy - sy * f;
                fi = 1;
            }
            fi = Math.Max(fi, 0);
            fj = Math.Max(fj, 0);
            double hi = Math.Max(half * (1 - fi), 0.5), hj = Math.Max(half * (1 - fj), 0.5);
            // 네 모서리(접선에 수직으로 양쪽)
            double aix = pix - tiy * hi, aiy = piy + tix * hi, cix = pix + tiy * hi, ciy = piy - tix * hi;
            double ajx = pjx - tjy * hj, ajy = pjy + tjx * hj, cjx = pjx + tjy * hj, cjy = pjy - tjx * hj;
            Cover(w, h, aix, aiy, cix, ciy, cjx, cjy, pix, piy, pjx, pjy, fi, fj, ref bx0, ref by0, ref bx1, ref by1);
            Cover(w, h, aix, aiy, cjx, cjy, ajx, ajy, pix, piy, pjx, pjy, fi, fj, ref bx0, ref by0, ref bx1, ref by1);
        }
        if (bx1 < bx0) return;
        Span<uint> lut = stackalloc uint[RibbonLut];
        uint start = e.StartColor.Evaluate(0).Argb;
        for (int k = 0; k < RibbonLut; k++) lut[k] = Mul(start, e.ColorOverLife.Evaluate(k / (double)(RibbonLut - 1)).Argb);
        for (int y = by0; y <= by1; y++)
        {
            var row = dst.Slice(y * w, w);
            var cov = _cover.AsSpan(y * w, w);
            for (int x = bx0; x <= bx1; x++)
            {
                float f = cov[x];
                if (f > 1.5f) continue;
                cov[x] = 2f;
                uint c = lut[(int)(Math.Clamp(f, 0f, 1f) * (RibbonLut - 1) + 0.5f)];
                if (c >> 24 == 0) continue;
                row[x] = Blend(row[x], c, mode);
            }
        }
    }

    /// <summary>
    /// Unity 리본 굵기·색 자리: 살아 있는 점(나이 ≤ 수명)마다 앞(가장 새 점)에서 잰 화면 길이 ÷ 전체 길이를 <see cref="_ribFrac"/>에 적는다
    /// (끊긴 곳은 길이에 넣지 않음). 그릴 길이가 없으면 false.
    /// </summary>
    private bool RibbonLengths(EmitterState s, in Frame xf, double left, double top, double life)
    {
        int n = s.RibCount;
        if (_ribFrac.Length < n) _ribFrac = new double[s.RibCap];
        double run = 0;
        int last = n - 1;
        _ribFrac[last] = 0;
        var (qx, qy) = RibScreen(s, last, xf, left, top);
        for (int k = last - 1; k >= 0; k--)
        {
            if ((Time - s.RibT[RibAt(s, k)]) / life > 1) break;
            var (px, py) = RibScreen(s, k, xf, left, top);
            if (!s.RibBreak[RibAt(s, k + 1)]) run += Math.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
            (qx, qy) = (px, py);
            _ribFrac[k] = run;
            last = k;
        }
        if (run <= 1e-9) return false;
        for (int k = last; k < n; k++) _ribFrac[k] /= run;
        return true;
    }

    /// <summary>삼각형 ABC 안 픽셀 가운데에 리본 나이 비율(점 i → j 선분에 비춘 자리로 섞음)의 작은 쪽을 적는다.</summary>
    private void Cover(int w, int h, double ax, double ay, double bx, double by, double cx, double cy,
        double pix, double piy, double pjx, double pjy, double fi, double fj, ref int bx0, ref int by0, ref int bx1, ref int by1)
    {
        double area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (Math.Abs(area) < 1e-9) return;
        if (area < 0)
        {
            (bx, cx) = (cx, bx);
            (by, cy) = (cy, by);
        }
        int x0 = (int)Math.Max(0, Math.Ceiling(Math.Min(ax, Math.Min(bx, cx)) - 0.5)), x1 = (int)Math.Min(w - 1, Math.Floor(Math.Max(ax, Math.Max(bx, cx)) - 0.5));
        int y0 = (int)Math.Max(0, Math.Ceiling(Math.Min(ay, Math.Min(by, cy)) - 0.5)), y1 = (int)Math.Min(h - 1, Math.Floor(Math.Max(ay, Math.Max(by, cy)) - 0.5));
        if (x1 < x0 || y1 < y0) return;
        double vx = pjx - pix, vy = pjy - piy, inv = 1 / (vx * vx + vy * vy);
        bool any = false;
        for (int y = y0; y <= y1; y++)
        {
            double py = y + 0.5;
            var cov = _cover.AsSpan(y * w, w);
            for (int x = x0; x <= x1; x++)
            {
                double px = x + 0.5;
                if ((bx - ax) * (py - ay) - (by - ay) * (px - ax) < 0) continue;
                if ((cx - bx) * (py - by) - (cy - by) * (px - bx) < 0) continue;
                if ((ax - cx) * (py - cy) - (ay - cy) * (px - cx) < 0) continue;
                double t = Math.Clamp(((px - pix) * vx + (py - piy) * vy) * inv, 0, 1);
                float f = (float)(fi + (fj - fi) * t);
                if (f < cov[x]) cov[x] = f;
                any = true;
            }
        }
        if (!any) return;
        bx0 = Math.Min(bx0, x0);
        by0 = Math.Min(by0, y0);
        bx1 = Math.Max(bx1, x1);
        by1 = Math.Max(by1, y1);
    }

    /// <summary>A→B 선분(굵기·알파는 A에서 B로 곧게). 이음매가 겹쳐 두 번 칠해지지 않게 B 쪽 끝은 뺀다.</summary>
    private static void DrawSegment(Span<uint> dst, int w, int h, double ax, double ay, double bx, double by,
        double ha, double hb, double fa, double fb, uint tint, int mode)
    {
        double vx = bx - ax, vy = by - ay, l2 = vx * vx + vy * vy;
        if (l2 < 1e-12) return;
        ha = Math.Max(ha, 0.6);
        hb = Math.Max(hb, 0.6);
        double m = Math.Max(ha, hb);
        double x0d = Math.Max(0, Math.Ceiling(Math.Min(ax, bx) - m - 0.5)), x1d = Math.Min(w - 1, Math.Floor(Math.Max(ax, bx) + m - 0.5));
        double y0d = Math.Max(0, Math.Ceiling(Math.Min(ay, by) - m - 0.5)), y1d = Math.Min(h - 1, Math.Floor(Math.Max(ay, by) + m - 0.5));
        if (x1d < x0d || y1d < y0d) return;
        int x0 = (int)x0d, x1 = (int)x1d, y0 = (int)y0d, y1 = (int)y1d;
        uint baseA = tint >> 24, rgb = tint & 0xFFFFFFu;
        double inv = 1 / l2;
        for (int y = y0; y <= y1; y++)
        {
            double py = y + 0.5 - ay;
            var row = dst.Slice(y * w + x0, x1 - x0 + 1);
            for (int i = 0; i < row.Length; i++)
            {
                double px = x0 + i + 0.5 - ax;
                double t = (px * vx + py * vy) * inv;
                if (t < 0 || t >= 1) continue;
                double qx = px - vx * t, qy = py - vy * t, half = ha + (hb - ha) * t;
                if (qx * qx + qy * qy > half * half) continue;
                uint a = (uint)(baseA * (fa + (fb - fa) * t) + 0.5);
                if (a == 0) continue;
                row[i] = Blend(row[i], (a << 24) | rgb, mode);
            }
        }
    }

    // ── 색 셈(0xAARRGGBB, 곧은 알파)

    private static uint Div255(uint v)
    {
        v += 128;
        return (v + (v >> 8)) >> 8;
    }

    private static uint Mul(uint a, uint b)
        => (Div255((a >> 24) * (b >> 24)) << 24) | (Div255(((a >> 16) & 255) * ((b >> 16) & 255)) << 16)
         | (Div255(((a >> 8) & 255) * ((b >> 8) & 255)) << 8) | Div255((a & 255) * (b & 255));

    /// <summary>보통 섞기(source-over).</summary>
    internal static uint Over(uint d, uint s)
    {
        uint sa = s >> 24;
        if (sa == 255) return s;
        if (sa == 0) return d;
        uint da = d >> 24;
        if (da == 0) return s;
        uint ia = 255 - sa;
        if (da == 255)
            return 0xFF000000u
                | (Div255(((s >> 16) & 255) * sa + ((d >> 16) & 255) * ia) << 16)
                | (Div255(((s >> 8) & 255) * sa + ((d >> 8) & 255) * ia) << 8)
                | Div255((s & 255) * sa + (d & 255) * ia);
        // 둘 다 반투명: 미리 곱한 값으로 합치고 다시 나눔
        uint sw = sa * 255, dw = da * ia, ow = sw + dw;
        uint Ch(int shift) => (uint)((((s >> shift) & 255) * sw + ((d >> shift) & 255) * dw + ow / 2) / ow);
        return (Div255(ow) << 24) | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
    }

    /// <summary>더하기 섞기: 미리 곱한 RGB를 더하고 알파는 큰 쪽.</summary>
    internal static uint Add(uint d, uint s)
    {
        uint sa = s >> 24;
        if (sa == 0) return d;
        uint da = d >> 24, na = Math.Max(sa, da);
        uint Ch(int shift) => Math.Min(255u, (((d >> shift) & 255) * da + ((s >> shift) & 255) * sa + na / 2) / na);
        return (na << 24) | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
    }

    /// <summary>섞기(<see cref="BlendMode"/>): 0 = 보통, 1 = 더하기, 2·3 = 선형 색 공간의 보통·더하기.</summary>
    private static uint Blend(uint d, uint s, int mode) => mode switch
    {
        0 => Over(d, s),
        1 => Add(d, s),
        2 => LinearOver(d, s),
        _ => LinearAdd(d, s),
    };

    /// <summary>sRGB 값(0~255) → 선형(0~1), 선형을 <see cref="LinearSteps"/> 칸으로 나눈 자리 → sRGB 값.</summary>
    private static readonly float[] SrgbToLinear = BuildToLinear();
    private const int LinearSteps = 16383;
    private static readonly byte[] LinearToSrgb = BuildToSrgb();

    private static float[] BuildToLinear()
    {
        var t = new float[256];
        for (int i = 0; i < 256; i++)
        {
            double c = i / 255.0;
            t[i] = (float)(c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4));
        }
        return t;
    }

    private static byte[] BuildToSrgb()
    {
        var t = new byte[LinearSteps + 1];
        for (int i = 0; i <= LinearSteps; i++)
        {
            double l = i / (double)LinearSteps, c = l <= 0.0031308 ? 12.92 * l : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;
            t[i] = (byte)Math.Clamp(Math.Round(c * 255), 0, 255);
        }
        return t;
    }

    private static uint Srgb(float linear) => LinearToSrgb[(int)(Math.Clamp(linear, 0f, 1f) * LinearSteps + 0.5f)];

    /// <summary>선형 색 공간의 보통 섞기(Unity URP 선형 프로젝트: 색을 선형으로 바꿔 섞고 다시 sRGB로 — 반투명이 더 밝게 보임).</summary>
    internal static uint LinearOver(uint d, uint s)
    {
        uint sa = s >> 24;
        if (sa == 255) return s;
        if (sa == 0) return d;
        uint da = d >> 24;
        if (da == 0) return s;
        float a = sa / 255f, b = da / 255f * (1 - a), o = a + b, ks = a / o, kd = b / o;
        uint Ch(int shift) => Srgb(SrgbToLinear[(s >> shift) & 255] * ks + SrgbToLinear[(d >> shift) & 255] * kd);
        return ((uint)(o * 255 + 0.5f) << 24) | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
    }

    /// <summary>선형 색 공간의 더하기 섞기(미리 곱한 선형 RGB를 더하고 알파는 큰 쪽).</summary>
    internal static uint LinearAdd(uint d, uint s)
    {
        uint sa = s >> 24;
        if (sa == 0) return d;
        uint da = d >> 24, na = Math.Max(sa, da);
        float ks = sa / (float)na, kd = da / (float)na;
        uint Ch(int shift) => Srgb(SrgbToLinear[(d >> shift) & 255] * kd + SrgbToLinear[(s >> shift) & 255] * ks);
        return (na << 24) | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
    }
}
