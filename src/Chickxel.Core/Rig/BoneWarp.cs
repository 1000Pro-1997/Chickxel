using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>
/// 뼈 사슬을 따라 부위 그림을 옮긴다. 마디마다 강체로 돌리고(두께가 줄지 않음), 관절 둘레는 두 마디가 서로 조금 넘어가 겹치게 해 굽혀도 틈이 없다.
/// 나올 픽셀마다 거꾸로 원본 자리를 찾아 읽으므로 구멍이 나지 않고, 원본에 있는 색만 나온다. 움직이지 않은 자세는 원본과 픽셀까지 같다.
/// 비스듬히 돌린 픽셀 그림이 덜 깨지게 Scale3x를 두 번 거친 9배 그림에서 읽는다(홀수 배라 픽셀 한가운데는 늘 원래 색).
/// </summary>
internal sealed class BoneWarp
{
    private readonly int _zoom;
    /// <summary>부위 그림을 잘라 낸 자리(원본 좌표)와, 픽셀에서 제 마디의 가까운 관절까지 거리의 최댓값(훑을 범위).</summary>
    private readonly System.Drawing.Point _origin;
    private readonly float _reach;
    private readonly PixelImage _large;
    private readonly int _width, _height;
    private readonly Vector2[] _rest;
    /// <summary>원본 픽셀마다 가장 가까운 마디(쉬는 자세).</summary>
    private readonly byte[] _owner;
    /// <summary>관절마다 겹칠 반지름(그 자리의 두께 절반).</summary>
    private readonly float[] _radius;
    private readonly bool _foot;

    /// <param name="footTop">이 줄부터 아래는 모두 마지막 마디(발)로 본다 — 발등이 정강이를 따라 돌아 신발이 찢어지지 않게.</param>
    public BoneWarp(PixelImage texture, IReadOnlyList<Vector2> rest, int footTop = int.MaxValue)
    {
        if (rest.Count < 2) throw new ArgumentException(null, nameof(rest));
        // 그림이 있는 곳만(둘레 2px) 잘라 확대한다 — 넓은 캔버스에서도 9배 그림이 커지지 않게
        var box = texture.GetOpaqueBounds();
        box = box.Width <= 0 ? new(0, 0, 1, 1) : System.Drawing.Rectangle.FromLTRB(Math.Max(0, box.Left - 2), Math.Max(0, box.Top - 2), Math.Min(texture.Width, box.Right + 2), Math.Min(texture.Height, box.Bottom + 2));
        _origin = box.Location;
        var cut = new PixelImage(box.Width, box.Height);
        for (int y = 0; y < box.Height; y++) Array.Copy(texture.Pixels, (box.Y + y) * texture.Width + box.X, cut.Pixels, y * box.Width, box.Width);
        texture = cut;
        (_width, _height) = (texture.Width, texture.Height);
        _rest = [.. rest.Select(j => j - new Vector2(box.X, box.Y))];
        _foot = footTop < int.MaxValue;
        if (_foot) footTop -= box.Y;
        int side = Math.Max(_width, _height);
        _zoom = side * 9 <= PixelImage.MaxSize ? 9 : side * 3 <= PixelImage.MaxSize ? 3 : 1;
        _large = _zoom == 9 ? Scale3x(Scale3x(texture)) : _zoom == 3 ? Scale3x(texture) : texture;
        _owner = new byte[_width * _height];
        for (int y = 0; y < _height; y++)
            for (int x = 0; x < _width; x++) _owner[y * _width + x] = (byte)(y >= footTop ? rest.Count - 2 : Closest(new Vector2(x + 0.5f, y + 0.5f)));
        // 픽셀은 제 마디와 함께 돌므로, 그 마디의 두 관절 가운데 가까운 쪽에서 떨어진 만큼이 옮긴 뒤에도 그대로다
        for (int i = 0; i < texture.Pixels.Length; i++)
            if (texture.Pixels[i].A > 0 && new Vector2(i % _width + 0.5f, i / _width + 0.5f) is var p)
                _reach = MathF.Max(_reach, MathF.Min(Vector2.Distance(p, _rest[_owner[i]]), Vector2.Distance(p, _rest[_owner[i] + 1])));
        _radius = new float[_rest.Length];
        for (int j = 1; j + 1 < _rest.Length; j++) _radius[j] = Thickness(texture, j);
    }

    /// <summary>쉬는 자세에서 가장 가까운 마디. 처음·마지막 마디는 바깥으로 끝없이 이어진 것으로 본다(허벅지 위·발끝 앞·머리 전체가 그 마디와 함께 움직임).</summary>
    private int Closest(Vector2 p)
    {
        int best = 0;
        float min = float.MaxValue;
        for (int i = 0; i + 1 < _rest.Length; i++)
        {
            float d = Distance(p, _rest[i], _rest[i + 1], i == 0, i + 2 == _rest.Length);
            // 같은 거리면 앞(몸 쪽) 마디
            if (d < min - 1e-4f) (min, best) = (d, i);
        }
        return best;
    }

    private static float Distance(Vector2 p, Vector2 a, Vector2 b, bool openStart, bool openEnd)
    {
        var d = b - a;
        float t = d.LengthSquared() > 1e-9f ? Vector2.Dot(p - a, d) / d.LengthSquared() : 0;
        t = Math.Clamp(t, openStart ? float.NegativeInfinity : 0, openEnd ? float.PositiveInfinity : 1);
        return Vector2.Distance(p, a + d * t);
    }

    /// <summary>관절을 지나는 수직 방향으로 잰 부위 두께의 절반.</summary>
    private float Thickness(PixelImage texture, int j)
    {
        var along = Vector2.Normalize(_rest[j + 1] - _rest[j - 1]);
        if (!float.IsFinite(along.X)) return 0.5f;
        var across = new Vector2(-along.Y, along.X);
        float Reach(Vector2 dir)
        {
            float r = 0;
            bool entered = false;
            for (float s = 0; s <= 64; s += 0.5f)
            {
                var p = _rest[j] + dir * s;
                bool on = texture.Get((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y)).A > 0;
                // 관절이 그림 밖으로 조금(2px까지) 나가 있어도 다리 두께를 잰다
                if (!on && (entered || s > 2)) break;
                entered |= on;
                if (on) r = s;
            }
            return r;
        }
        return MathF.Max(0.5f, (Reach(across) + Reach(-across)) / 2 + 0.5f);
    }

    /// <summary>관절을 <paramref name="posed"/>로 옮겼을 때 그림이 들어가는 범위(원본 좌표).</summary>
    public (Vector2 From, Vector2 To) Extent(IReadOnlyList<Vector2> posed)
    {
        var r = new Vector2(_reach + 1);
        return (posed.Aggregate(Vector2.Min) - r, posed.Aggregate(Vector2.Max) + r);
    }

    /// <summary>
    /// 관절을 <paramref name="posed"/>로 옮긴 그림을 <paramref name="target"/>에 덮어 그린다(<paramref name="offset"/> = 원본 (0,0)이 놓일 target 자리, <paramref name="floor"/>보다 아래 줄은 그리지 않음).
    /// 마디는 길이가 그대로라고 보고 방향만 돌린다.
    /// </summary>
    public void Draw(PixelImage target, IReadOnlyList<Vector2> posed, System.Drawing.Point offset, int floor = int.MaxValue)
    {
        int segments = _rest.Length - 1;
        // 잘라 낸 그림의 좌표로
        offset = new(offset.X + _origin.X, offset.Y + _origin.Y);
        posed = [.. posed.Select(j => j - new Vector2(_origin.X, _origin.Y))];
        if (floor < int.MaxValue) floor -= _origin.Y;
        Span<Vector2> cos = stackalloc Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            var (a, b) = (_rest[i + 1] - _rest[i], posed[i + 1] - posed[i]);
            float scale = a.Length() * b.Length();
            // (cos, sin): a를 b로 돌리는 각
            cos[i] = scale > 1e-9f ? new Vector2(Vector2.Dot(a, b) / scale, (a.X * b.Y - a.Y * b.X) / scale) : Vector2.UnitX;
            // 거의 안 돌았으면 정확히 안 돈 것으로(픽셀 그대로 옮김)
            if (cos[i].X > 0.99999f) cos[i] = Vector2.UnitX;
        }
        // 발볼 높이부터 아래는 발만(정강이가 발바닥 줄로 내려와 땅에서 미끄러져 보이지 않게). 공중에서 정강이를 눕혀 접은 때는 빼고 — 정강이가 발과 같은 높이라 다 잘려 나감
        float heel = float.MaxValue;
        if (_foot && segments >= 2 && (posed[^1].Y >= _rest[^1].Y - 0.5f || posed[^2].Y - posed[^3].Y > 0.5f * Vector2.Distance(posed[^2], posed[^3]))) heel = posed[^2].Y - 0.01f;
        int Low(float at, int shift) => Math.Max(0, (int)MathF.Floor(at - _reach - 2) + shift);
        int High(float at, int shift, int size) => Math.Min(size, (int)MathF.Ceiling(at + _reach + 2) + shift);
        int left = Low(posed.Min(j => j.X), offset.X), right = High(posed.Max(j => j.X), offset.X, target.Width), bottom = High(posed.Max(j => j.Y), offset.Y, target.Height);
        for (int ty = Low(posed.Min(j => j.Y), offset.Y); ty < bottom; ty++)
        {
            int y = ty - offset.Y;
            if (y > floor) break;
            for (int tx = left; tx < right; tx++)
            {
                var p = new Vector2(tx - offset.X + 0.5f, y + 0.5f);
                Color32 color = default;
                float best = float.MaxValue;
                for (int i = p.Y > heel ? segments - 1 : 0; i < segments; i++)
                {
                    var d = p - posed[i];
                    var c = cos[i];
                    var source = _rest[i] + new Vector2(c.X * d.X + c.Y * d.Y, c.X * d.Y - c.Y * d.X);
                    int sx = (int)MathF.Floor(source.X), sy = (int)MathF.Floor(source.Y);
                    if ((uint)sx >= (uint)_width || (uint)sy >= (uint)_height) continue;
                    var sample = _large.Pixels[(int)(source.Y * _zoom) * _large.Width + (int)(source.X * _zoom)];
                    if (sample.A == 0) continue;
                    float rank = Distance(p, posed[i], posed[i + 1], i == 0, i == segments - 1);
                    int owner = _owner[sy * _width + sx];
                    if (owner != i)
                    {
                        // 이웃 마디의 픽셀은 사이 관절 둘레만 덮개로 쓴다(제 마디 픽셀보다 뒤)
                        int joint = owner == i + 1 ? i + 1 : owner == i - 1 ? i : -1;
                        if (joint < 0 || Vector2.Distance(source, _rest[joint]) > _radius[joint]) continue;
                        rank += 1000;
                    }
                    if (rank < best) (best, color) = (rank, sample);
                }
                if (best < float.MaxValue) target.Pixels[ty * target.Width + tx] = color;
            }
        }
    }

    /// <summary>Scale3x(AdvMAME3x): 세 배로 키우며 비스듬한 가장자리를 다듬는다. 새 색을 만들지 않고 가운데 칸은 늘 원래 색.</summary>
    internal static PixelImage Scale3x(PixelImage image)
    {
        int w = image.Width, h = image.Height;
        var result = new PixelImage(w * 3, h * 3);
        Color32 At(int x, int y) => image.Get(x, y) is { A: > 0 } c ? c : default;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 a = At(x - 1, y - 1), b = At(x, y - 1), c = At(x + 1, y - 1), d = At(x - 1, y), e = At(x, y), f = At(x + 1, y),
                    g = At(x - 1, y + 1), i = At(x, y + 1), k = At(x + 1, y + 1);
                Span<Color32> o = [e, e, e, e, e, e, e, e, e];
                if (b != i && d != f)
                {
                    if (d == b) o[0] = d;
                    if (d == b && e != c || b == f && e != a) o[1] = b;
                    if (b == f) o[2] = f;
                    if (d == b && e != g || d == i && e != a) o[3] = d;
                    if (b == f && e != k || i == f && e != c) o[5] = f;
                    if (d == i) o[6] = d;
                    if (d == i && e != k || i == f && e != g) o[7] = i;
                    if (i == f) o[8] = f;
                }
                for (int n = 0; n < 9; n++) result.Pixels[(y * 3 + n / 3) * result.Width + x * 3 + n % 3] = o[n];
            }
        return result;
    }
}
