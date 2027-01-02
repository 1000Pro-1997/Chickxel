using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>사용자가 뼈대를 고치는 일: 관절 옮기기, 부위 칠하기, 새로 칠한 부위에 뼈 만들기, 다리를 못 찾았을 때 짐작으로 놓기. 모두 새 뼈대를 돌려주고, 바뀐 것이 없으면 받은 그대로 돌려준다.</summary>
public static class RigEdit
{
    /// <summary>한 변의 한도(px).</summary>
    public const int MaxSize = 256;

    private static RigPart? FarOf(RigPart part) => part switch { RigPart.NearHind => RigPart.FarHind, RigPart.NearFore => RigPart.FarFore, _ => null };

    /// <summary>관절을 옮긴다. 먼 다리가 그림에 없으면(가까운 다리를 베껴 그림) 먼 쪽 뼈도 똑같이 따라간다.</summary>
    public static SpriteRig MoveJoint(this SpriteRig rig, RigPart part, int joint, Vector2 at)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (rig.Chain(part) is not { } chain || (uint)joint >= (uint)chain.Joints.Count || chain.Joints[joint] == at) return rig;
        var moved = chain.With(joint, at);
        rig = rig.With(moved);
        return FarOf(part) is { } far && !rig.IsDrawn(far) ? rig.With(moved with { Part = far }) : rig;
    }

    /// <summary>
    /// 픽셀들을 그 부위로 바꾼다(투명한 곳은 그대로). 몸에서 떼어 낸 픽셀은 같은 줄 양쪽에 몸이 있으면(허벅지·어깨) 뒤에 몸이 이어진 것으로 보고, 아니면(발·꼬리 끝) 아닌 것으로 본다.
    /// </summary>
    public static SpriteRig Paint(this SpriteRig rig, IEnumerable<int> cells, RigPart part)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(cells);
        var parts = rig.Parts.ToArray();
        var changed = new List<int>();
        foreach (int i in cells)
        {
            if ((uint)i >= (uint)parts.Length || parts[i] == RigPart.None || parts[i] == part) continue;
            parts[i] = part;
            changed.Add(i);
        }
        if (changed.Count == 0 || part == RigPart.None) return rig;
        var under = rig.BodyUnder.ToArray();
        foreach (int i in changed)
        {
            if (part is RigPart.Body or RigPart.Tail) { under[i] = false; continue; }
            int y = i / rig.Width, x = i % rig.Width;
            bool Body(int from, int to) => Enumerable.Range(from, Math.Max(0, to - from)).Any(k => parts[y * rig.Width + k] == RigPart.Body);
            under[i] |= Body(0, x) && Body(x + 1, rig.Width);
        }
        var painted = rig with { Parts = parts, BodyUnder = under };
        // 먼 다리를 다 지우면 이제 가까운 다리를 베껴 그리므로 뼈도 가까운 쪽을 따른다(남의 다리 자리의 뼈로 돌리면 어긋나고 찢어짐)
        foreach (var near in new[] { RigPart.NearHind, RigPart.NearFore })
            if (FarOf(near) is { } far && rig.IsDrawn(far) && !painted.IsDrawn(far) && painted.Chain(far) is not null && painted.Chain(near) is { } chain)
                painted = painted.With(chain with { Part = far });
        return painted;
    }

    /// <summary>가까운 다리·팔 뒤에 몸이 이어지는지(가려진 몸)를 바꾼다.</summary>
    public static SpriteRig PaintUnder(this SpriteRig rig, IEnumerable<int> cells, bool on)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(cells);
        var under = rig.BodyUnder.ToArray();
        bool any = false;
        foreach (int i in cells)
        {
            if ((uint)i >= (uint)under.Length || rig.Parts[i] is not (RigPart.NearHind or RigPart.NearFore) || under[i] == on) continue;
            under[i] = on;
            any = true;
        }
        return any ? rig with { BodyUnder = under } : rig;
    }

    /// <summary>
    /// 새로 칠한 부위의 뼈를 칠한 모양에서 만든다: 꼬리·팔은 몸에 닿은 곳에서 가장 먼 곳까지 가운데를 이은 선, 다리는 그 다리의 가운데 선. 칠한 픽셀이 너무 적으면 받은 그대로.
    /// </summary>
    public static SpriteRig Trace(this SpriteRig rig, RigPart part)
    {
        ArgumentNullException.ThrowIfNull(rig);
        if (part is RigPart.None or RigPart.Body) return rig;
        if (rig.FacesLeft) return rig.Mirror().Trace(part).Mirror();
        bool leg = part is RigPart.NearHind or RigPart.FarHind || rig.Kind == RigKind.Quadruped && part != RigPart.Tail;
        var joints = leg ? RigAutoFit.LegLine(rig, part) : Line(rig, part);
        if (joints is null) return rig;
        var chain = new RigChain(part, joints);
        rig = rig.Chain(part) is null ? rig with { Chains = [.. rig.Chains, chain] } : rig.With(chain);
        // 베껴 그리는 먼 팔·다리의 뼈는 가까운 쪽을 따른다
        if (FarOf(part) is not { } far || rig.IsDrawn(far)) return rig;
        return rig.Chain(far) is null ? rig with { Chains = [.. rig.Chains, chain with { Part = far }] } : rig.With(chain with { Part = far });
    }

    private static Vector2[]? Line(SpriteRig rig, RigPart part)
    {
        int w = rig.Width, n = rig.Parts.Count;
        IEnumerable<int> Around(int i)
        {
            int x = i % w;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx, dy) != (0, 0) && x + dx >= 0 && x + dx < w && i + dy * w + dx is var k && (uint)k < (uint)n) yield return k;
        }
        var own = Enumerable.Range(0, n).Where(i => rig.Parts[i] == part).ToHashSet();
        if (own.Count < 3) return null;
        var root = own.Where(i => Around(i).Any(k => rig.Parts[k] == RigPart.Body)).ToList();
        // 팔은 몸 안에 있어 둘레가 온통 몸이므로 맨 위에서 시작한다
        if (root.Count == 0 || part != RigPart.Tail) root = [.. own.Where(i => i / w <= own.Min() / w)];
        var steps = root.ToDictionary(i => i, _ => 0);
        var queue = new Queue<int>(root);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            foreach (int k in Around(i))
                if (own.Contains(k) && steps.TryAdd(k, steps[i] + 1)) queue.Enqueue(k);
        }
        int length = steps.Values.Max();
        if (length < 2) return null;
        int segments = part == RigPart.Tail ? Math.Clamp(length / 3, 2, 5) : 2;
        var line = new Vector2[segments + 1];
        for (int j = 0; j <= segments; j++)
        {
            int at = (int)Math.Round((double)length * j / segments);
            var ring = steps.Where(p => p.Value == at).Select(p => p.Key).ToList();
            line[j] = new Vector2((float)ring.Average(i => i % w) + 0.5f, (float)ring.Average(i => i / w) + 0.5f);
        }
        return line;
    }

    /// <summary>다리를 찾지 못한 그림에 짐작으로 놓는 뼈대: 그림 크기의 비율로 배·다리 자리를 정한다(사용자가 고칠 출발점).</summary>
    public static SpriteRig Template(PixelImage image, RigKind kind, bool facesLeft)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (facesLeft) return Template(SpriteRig.Mirror(image), kind, false).Mirror();
        int w = image.Width, h = image.Height;
        var box = image.GetOpaqueBounds();
        if (box.Width <= 0) box = new(0, 0, w, h);
        var parts = new RigPart[w * h];
        bool four = kind == RigKind.Quadruped;
        float belly = box.Top + box.Height * (four ? 0.62f : 0.6f), ground = box.Bottom, middle = box.Left + box.Width / 2f;
        for (int i = 0; i < parts.Length; i++)
        {
            if (image.Pixels[i].A == 0) continue;
            float x = i % w + 0.5f, y = i / w + 0.5f;
            parts[i] = y <= belly ? RigPart.Body : four && x > middle ? RigPart.NearFore : RigPart.NearHind;
        }
        Vector2 At(float x, float y) => new(box.Left + box.Width * x, box.Top + box.Height * y);
        float hip = four ? 0.5f : 0.55f, foot = (float)(1 - 1.0 / Math.Max(4, box.Height));
        Vector2[] Leg(float x, float bend) => four
            ? [At(x, hip), At(x + bend, hip + (foot - hip) * 0.42f), At(x - bend * 0.7f, hip + (foot - hip) * 0.72f), At(x, foot), At(x + 0.08f, foot)]
            : [At(x, hip), At(x + bend, (hip + foot) / 2), At(x, foot), At(x + 0.16f, foot)];
        var chains = new List<RigChain> { new(RigPart.Body, four ? [At(0.25f, 0.45f), At(0.72f, 0.45f), At(0.9f, 0.3f)] : [At(0.5f, hip), At(0.5f, 0.35f), At(0.5f, 0.15f)]) };
        var hind = Leg(four ? 0.25f : 0.5f, 0.04f);
        chains.Add(new(RigPart.NearHind, hind));
        chains.Add(new(RigPart.FarHind, hind));
        if (four)
        {
            var fore = Leg(0.72f, -0.03f);
            chains.Add(new(RigPart.NearFore, fore));
            chains.Add(new(RigPart.FarFore, fore));
        }
        return new SpriteRig { Kind = kind, Width = w, Height = h, Chains = chains, Parts = parts, BodyUnder = new bool[w * h] };
    }
}
