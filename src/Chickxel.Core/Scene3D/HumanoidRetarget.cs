using System.Numerics;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 뼈 이름이 다른 두 사람 뼈대(Mixamo "LeftArm", 언리얼식 "upperarm_l" 등) 사이에 동작을 옮긴다: 이름에서 사람 몸의 구실(엉덩이·척추·윗팔·허벅지 …)을 찾아 짝짓고,
/// 쉬는 자세가 다른 것(T자·A자)을 맞춘 뒤, 원본 뼈가 쉬는 자세에서 월드로 돌아간 만큼 캐릭터 뼈를 돌린다.
/// </summary>
/// <remarks>
/// 회전 곱은 System.Numerics의 <c>a * b</c>(b 먼저, a 나중)이고 월드 = 부모 월드 × 로컬이다(행 벡터 행렬의 로컬 × 부모와 같은 뜻).
/// 캐릭터 월드 = 원본 월드(t) × 원본 쉬는 월드⁻¹ × 맞춤 × 캐릭터 쉬는 월드. 맞춤은 팔·다리·손가락 뼈가 뻗은 쪽을 원본의 쉬는 쪽으로 돌리는 가장 짧은 회전이고,
/// 몸통·머리·발은 맞추지 않는다(캐릭터의 등 굽음과 바닥에 붙은 발바닥을 그대로 둠).
/// </remarks>
public static class HumanoidRetarget
{
    /// <summary>사람 뼈대로 보려면 꼭 있어야 하는 구실.</summary>
    private static readonly string[] Core =
        ["hips", "upperarm.l", "upperarm.r", "forearm.l", "forearm.r", "thigh.l", "thigh.r", "shin.l", "shin.r"];

    /// <summary>쉬는 자세의 뻗은 쪽을 맞추는 구실(뼈 → 그 뼈가 가리키는 다음 뼈).</summary>
    private static readonly Dictionary<string, string> Limbs = new(StringComparer.Ordinal)
    {
        ["upperarm"] = "forearm", ["forearm"] = "hand", ["hand"] = "middle1", ["thigh"] = "shin", ["shin"] = "foot",
        ["thumb1"] = "thumb2", ["thumb2"] = "thumb3", ["index1"] = "index2", ["index2"] = "index3", ["middle1"] = "middle2", ["middle2"] = "middle3",
        ["ring1"] = "ring2", ["ring2"] = "ring3", ["pinky1"] = "pinky2", ["pinky2"] = "pinky3",
    };

    private static readonly (string Word, string Role)[] Words =
    [
        // 긴 말부터(forearm이 arm보다, upleg가 leg보다 먼저)
        ("upperleg", "thigh"), ("upleg", "thigh"), ("thigh", "thigh"), ("lowerleg", "shin"), ("calf", "shin"), ("shin", "shin"), ("knee", "shin"), ("leg", "shin"),
        ("toebase", "toe"), ("toe", "toe"), ("ball", "toe"), ("foot", "foot"), ("ankle", "foot"),
        ("forearm", "forearm"), ("lowerarm", "forearm"), ("elbow", "forearm"), ("upperarm", "upperarm"), ("uparm", "upperarm"), ("shoulder", "clavicle"), ("clavicle", "clavicle"),
        ("collar", "clavicle"), ("arm", "upperarm"),
    ];

    private static readonly (string Word, string Role)[] FingerWords =
        [("thumb", "thumb"), ("index", "index"), ("middle", "middle"), ("ring", "ring"), ("pinky", "pinky"), ("little", "pinky")];

    /// <summary>뼈 이름이 뜻하는 구실("hips", "spine", "neck", "head", "upperarm.l", "index2.r" …). 모르는 이름·끝 표시 뼈(leaf·end)는 null.</summary>
    public static string? RoleOf(string nodeName)
    {
        ArgumentNullException.ThrowIfNull(nodeName);
        string key = ModelAnimationImport.BoneKey(nodeName);
        if (key.Contains("leaf") || key.EndsWith("end") || key.Contains("twist") || key.Contains("helper")) return null;
        var words = Split(nodeName[(nodeName.LastIndexOfAny([':', '|']) + 1)..]);
        if (words.Exists(Controls.Contains)) return null;
        var (name, side) = SplitSide(words);
        if (name.Length == 0) return null;
        if (side is null)
        {
            if (name is "hips" or "hip" or "pelvis") return "hips";
            if (name.StartsWith("spine") || name is "chest" or "upperchest") return "spine";
            if (name.StartsWith("neck")) return "neck";
            return name == "head" ? "head" : null;
        }
        foreach (var (word, role) in FingerWords)
        {
            int at = name.IndexOf(word, StringComparison.Ordinal);
            if (at < 0) continue;
            int digit = name.IndexOfAny(['1', '2', '3', '4'], at + word.Length);
            return digit >= 0 && name[digit] is >= '1' and <= '3' ? role + name[digit] + "." + side : null;
        }
        if (name.Contains("hand") || name.Contains("wrist")) return "hand." + side;
        foreach (var (word, role) in Words)
            if (name.Contains(word)) return role + "." + side;
        // 쪽이 있는 "hip"은 골반이 아니라 허벅지(L_Hip · L_Knee · L_Ankle)
        return name is "hip" or "hips" ? "thigh." + side : null;
    }

    /// <summary>조종용 뼈의 이름에 드는 낱말(IK·FK·무릎이 볼 곳 등) — 몸을 움직이는 뼈가 아니라서 짝짓지 않는다.</summary>
    private static readonly HashSet<string> Controls = new(StringComparer.Ordinal) { "ik", "fk", "pole", "ctrl", "ctl", "control", "controller", "target", "tgt", "mch", "sec" };

    /// <summary>뼈대 도구가 앞에 붙이는 낱말(Rigify DEF·ORG, 3ds Max Bip01, VRoid J_Bip_C) — 뜻이 없어 뺀다.</summary>
    private static bool IsPrefix(string word) => word is "def" or "org" or "j" or "c" or "jnt" or "bn" or "bip" or "bip01" or "bip001" or "bip002";

    /// <summary>이름을 낱말로(구분 글자와 대문자에서 나눔): "LegIK.L" → leg · ik · l, "J_Bip_L_UpperLeg" → j · bip · l · upper · leg.</summary>
    private static List<string> Split(string name)
    {
        var words = new List<string>();
        int from = 0;
        for (int i = 0; i <= name.Length; i++)
        {
            bool gap = i == name.Length || name[i] is '_' or '.' or '-' or ' ';
            // 소문자·숫자 뒤의 대문자, 또는 대문자 줄의 끝(IKHand → IK · Hand)
            bool hump = !gap && i > from && char.IsUpper(name[i]) && (!char.IsUpper(name[i - 1]) || i + 1 < name.Length && char.IsLower(name[i + 1]));
            if (!gap && !hump) continue;
            if (i > from) words.Add(name[from..i].ToLowerInvariant());
            from = gap ? i + 1 : i;
        }
        return words;
    }

    private static (string Name, string? Side) SplitSide(List<string> words)
    {
        while (words.Count > 1 && IsPrefix(words[0])) words.RemoveAt(0);
        int at = words.FindIndex(w => w is "l" or "r" or "left" or "right");
        if (at >= 0)
        {
            string side = words[at][..1];
            // 쪽 뒤에 숫자만 남으면 나뉜 마디·베낀 뼈(upper_arm.L.001)
            if (at > 0 && at + 1 < words.Count && words.Skip(at + 1).All(w => w.All(char.IsAsciiDigit))) return ("", null);
            words.RemoveAt(at);
            return (string.Concat(words), side);
        }
        return SplitSide(string.Join('_', words));
    }

    /// <summary>대문자도 구분 글자도 없는 이름(leftarm).</summary>
    private static (string Name, string? Side) SplitSide(string key)
    {
        string? side = null;
        if (key.StartsWith("left")) (key, side) = (key[4..], "l");
        else if (key.StartsWith("right")) (key, side) = (key[5..], "r");
        else if (key.EndsWith("left")) (key, side) = (key[..^4], "l");
        else if (key.EndsWith("right")) (key, side) = (key[..^5], "r");
        return (key.Replace("_", ""), side);
    }

    /// <summary>
    /// 구실 → 노드(척추만 위로 가며 여럿). 같은 구실의 뼈가 여럿이면 몸에서 이어지는 것을 고른다: 종아리는 허벅지 아래의 것, 허벅지는 종아리가 달린 것 —
    /// 뿌리에 따로 놓인 조종용 뼈가 이름만 맞아 뽑히지 않게. 그다음은 살을 움직이는 뼈(DEF)·뿌리에 가까운 것 차례.
    /// </summary>
    private sealed class Map
    {
        public readonly Dictionary<string, int> Node = new(StringComparer.Ordinal);
        public readonly List<int> Spine = [];
        public bool IsHumanoid => Core.All(Node.ContainsKey);

        public static Map Of(ModelScene scene)
        {
            var joints = new HashSet<int>(scene.Skins.SelectMany(s => s.Joints));
            var nodes = scene.Nodes;
            var map = new Map();
            var found = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (int i in Order(nodes))
            {
                // 스킨이 있으면 뼈만(같은 이름의 메시 노드 제외)
                if (joints.Count > 0 && !joints.Contains(i)) continue;
                if (RoleOf(nodes[i].Name) is not { } role) continue;
                if (found.TryGetValue(role, out var same)) same.Add(i);
                else found[role] = [i];
            }
            bool Deforms(int i) => Split(nodes[i].Name).Contains("def");
            foreach (var same in found.Values)
                if (same.Exists(Deforms)) same.RemoveAll(i => !Deforms(i));
            bool Under(int node, int top)
            {
                int left = nodes.Count;
                for (int k = nodes[node].Parent; (uint)k < (uint)nodes.Count && left-- > 0; k = nodes[k].Parent)
                    if (k == top) return true;
                return false;
            }
            List<int> All(string role) => found.GetValueOrDefault(role) ?? [];
            if (found.Remove("spine", out var spine)) map.Spine.AddRange(spine);
            foreach (string side in new[] { ".l", ".r" })
            {
                // 어깨 · 팔꿈치 · 손목으로만 부르는 뼈대: 팔꿈치 바로 위의 어깨가 위팔(그 위는 빗장뼈)
                var shoulders = All("clavicle" + side);
                if (!found.ContainsKey("upperarm" + side) && shoulders.FindLastIndex(c => All("forearm" + side).Exists(f => Under(f, c))) is >= 0 and var at)
                {
                    found["upperarm" + side] = [shoulders[at]];
                    shoulders.RemoveAt(at);
                }
                // "hip.L" 아래에 허벅지가 따로 있으면 그 허벅지
                bool Hip(int i) => nodes[i].Name.Contains("hip", StringComparison.OrdinalIgnoreCase);
                var thighs = All("thigh" + side);
                if (!thighs.TrueForAll(Hip)) thighs.RemoveAll(Hip);
            }
            foreach (var (role, top, below) in Chains)
                foreach (string side in new[] { ".l", ".r" })
                {
                    var same = All(role + side);
                    if (same.Count == 0) continue;
                    bool Hangs(int i) => top is null || !map.Node.TryGetValue(top + side, out int t) || Under(i, t);
                    bool Holds(int i) => below is null || All(below + side).Exists(b => Under(b, i));
                    map.Node[role + side] = same.OrderByDescending(Hangs).ThenByDescending(Holds).First();
                }
            foreach (var (role, same) in found)
                if (same.Count > 0) map.Node.TryAdd(role, same[0]);
            if (!map.Node.ContainsKey("hips") && map.Node.TryGetValue("thigh.l", out int left) && map.Node.TryGetValue("thigh.r", out int right))
            {
                // 골반 이름이 없는 뼈대(Rigify의 spine): 두 허벅지가 함께 매달린 가장 가까운 뼈
                int k = nodes[left].Parent;
                for (int n = 0; (uint)k < (uint)nodes.Count && !Under(right, k) && n < nodes.Count; n++) k = nodes[k].Parent;
                if ((uint)k < (uint)nodes.Count && (joints.Count == 0 || joints.Contains(k)))
                {
                    map.Node["hips"] = k;
                    map.Spine.Remove(k);
                }
            }
            return map;
        }

        /// <summary>팔·다리에서 이어지는 구실(위에서 아래로): 구실, 그 위 구실, 그 아래 구실.</summary>
        private static readonly (string Role, string? Above, string? Below)[] Chains =
        [
            ("thigh", null, "shin"), ("shin", "thigh", "foot"), ("foot", "shin", "toe"), ("toe", "foot", null),
            ("upperarm", null, "forearm"), ("forearm", "upperarm", "hand"), ("hand", "forearm", null),
        ];
    }

    /// <summary>부모가 자식보다 먼저 오는 차례(부모 고리는 노드 수에서 끊음).</summary>
    private static int[] Order(IReadOnlyList<ModelNode> nodes)
    {
        int Depth(int i)
        {
            int d = 0;
            for (int k = nodes[i].Parent; (uint)k < (uint)nodes.Count && d < nodes.Count; k = nodes[k].Parent) d++;
            return d;
        }
        return [.. Enumerable.Range(0, nodes.Count).OrderBy(Depth)];
    }

    /// <summary>엉덩이 뼈 노드(이름으로 찾음, 없으면 null).</summary>
    public static int? HipsOf(ModelScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return Map.Of(scene).Node.TryGetValue("hips", out int node) ? node : null;
    }

    /// <summary>사람 뼈대가 보는 쪽(도, 수직축 — +Z = 0, +X = 90). 사람 뼈대가 아니면 null.</summary>
    public static float? FacingOf(ModelScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var map = Map.Of(scene);
        return map.IsHumanoid ? Facing(map, ModelPose.NodeWorlds(scene)) * 180 / MathF.PI : null;
    }

    /// <summary>
    /// 움직이는(키가 있는) 원본 뼈 가운데 사람 몸의 구실로 캐릭터에 짝지을 수 있는 수(둘 중 하나라도 사람 뼈대가 아니면 0) — 이름으로 맞춘 수와 견준다.
    /// </summary>
    public static int PairCount(ModelScene target, ModelScene source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        var (tm, sm) = (Map.Of(target), Map.Of(source));
        if (!tm.IsHumanoid || !sm.IsHumanoid) return 0;
        var moving = source.Animations.SelectMany(a => a.Channels).Select(c => c.Node).ToHashSet();
        return Pairs(tm, sm, target.Nodes).Values.Distinct().Count(moving.Contains);
    }

    /// <summary>사람 뼈대이고 꼭 있어야 하는 관절(엉덩이·팔·다리)이 모두 키를 받을 수 있는지(행렬로 놓인 노드는 못 움직임).</summary>
    public static bool CanPose(ModelScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var map = Map.Of(scene);
        return map.IsHumanoid && Core.All(role => scene.Nodes[map.Node[role]].Matrix is null);
    }

    /// <summary>두 장면의 노드가 이름·부모·쉬는 로컬 회전까지 모두 같은 한 뼈대인지(그러면 키를 그대로 옮겨도 됨 — 뼈가 아닌 뿌리 노드의 키도 있으므로 모두 견준다).</summary>
    public static bool SameSkeleton(ModelScene target, ModelScene source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        return target.Nodes.Count == source.Nodes.Count && target.Nodes.Zip(source.Nodes).All(p => Same(p.First, p.Second));

        static bool Same(ModelNode a, ModelNode b) => a.Parent == b.Parent && a.Name == b.Name
            && a.Matrix is null && b.Matrix is null && MathF.Abs(Quaternion.Dot(Local(a), Local(b))) > 0.99999f;
    }

    /// <summary>캐릭터 노드 → 원본 노드. 척추는 마디 수가 달라도 아래 → 위 비율로 짝짓고, 행렬로 놓인(키를 받을 수 없는) 노드는 뺀다.</summary>
    private static Dictionary<int, int> Pairs(Map target, Map source, IReadOnlyList<ModelNode> nodes)
    {
        var pair = new Dictionary<int, int>();
        foreach (var (role, t) in target.Node)
            if (source.Node.TryGetValue(role, out int s)) pair[t] = s;
        int ts = target.Spine.Count, ss = source.Spine.Count;
        for (int i = 0; i < ts && ss > 0; i++)
            pair[target.Spine[i]] = source.Spine[ts == 1 ? ss - 1 : (int)Math.Round((double)i * (ss - 1) / (ts - 1))];
        foreach (int fixedNode in pair.Keys.Where(t => nodes[t].Matrix is not null).ToList()) pair.Remove(fixedNode);
        return pair;
    }

    /// <summary>
    /// <paramref name="source"/>의 모든 애니메이션을 <paramref name="target"/> 뼈의 키로 옮긴다(키 시각은 원본 회전·이동 키를 모은 것). <paramref name="matched"/> = 움직일 캐릭터 뼈 수.
    /// </summary>
    public static List<ModelAnimation> Convert(ModelScene target, ModelScene source, out int matched)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        var (tm, sm) = (Map.Of(target), Map.Of(source));
        if (!tm.IsHumanoid || !sm.IsHumanoid) throw new ArgumentException("not humanoid");
        var tNodes = target.Nodes;
        var tRest = ModelPose.NodeWorlds(target);
        var sRest = ModelPose.NodeWorlds(source);
        // 원본이 보는 쪽 → 캐릭터가 보는 쪽(수직축 회전만)
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Facing(tm, tRest) - Facing(sm, sRest));

        var pair = Pairs(tm, sm, tNodes);
        matched = pair.Count;

        // 원본 월드 회전 뒤에 곱할 것: 원본 쉬는 월드⁻¹ × 맞춤 × 캐릭터 쉬는 월드(원본은 캐릭터 쪽으로 돌려서 봄)
        var after = new Dictionary<int, Quaternion>();
        var roleOf = tm.Node.ToDictionary(p => p.Value, p => p.Key);
        foreach (var (t, s) in pair)
        {
            var align = Quaternion.Identity;
            if (roleOf.TryGetValue(t, out var role) && role.LastIndexOf('.') is var dot and > 0 && Limbs.TryGetValue(role[..dot], out var next)
                && tm.Node.TryGetValue(next + role[dot..], out int tn) && sm.Node.TryGetValue(next + role[dot..], out int sn))
                align = Between(tRest[tn].Translation - tRest[t].Translation, Vector3.Transform(sRest[sn].Translation - sRest[s].Translation, turn));
            after[t] = Quaternion.Inverse(Rotation(sRest[s])) * Quaternion.Inverse(turn) * align * Rotation(tRest[t]);
        }

        int tHips = tm.Node["hips"], sHips = sm.Node["hips"];
        bool moveHips = pair.ContainsKey(tHips);
        float ratio = LegLength(tm, tRest) / Math.Max(1e-6f, LegLength(sm, sRest));
        if (!float.IsFinite(ratio) || ratio <= 0) ratio = 1;
        int hipsParent = tNodes[tHips].Parent;
        var order = Order(tNodes);
        var result = new List<ModelAnimation>();
        for (int a = 0; a < source.Animations.Count; a++)
        {
            var times = Times(source.Animations[a]);
            if (times.Length == 0) continue;
            var keys = pair.Keys.ToDictionary(t => t, _ => new float[times.Length * 4]);
            var hips = new float[times.Length * 3];
            var world = new Quaternion[tNodes.Count];
            for (int k = 0; k < times.Length; k++)
            {
                var sWorld = ModelPose.NodeWorlds(source, a, times[k]);
                foreach (int i in order)
                {
                    int p = tNodes[i].Parent;
                    var parent = (uint)p < (uint)tNodes.Count ? world[p] : Quaternion.Identity;
                    if (!pair.TryGetValue(i, out int s))
                    {
                        world[i] = Quaternion.Normalize(parent * Local(tNodes[i]));
                        continue;
                    }
                    world[i] = Quaternion.Normalize(turn * Rotation(sWorld[s]) * after[i]);
                    var q = Quaternion.Normalize(Quaternion.Inverse(parent) * world[i]);
                    var values = keys[i];
                    // 앞 키와 같은 쪽 반구로(보간이 먼 길로 돌지 않게)
                    if (k > 0 && Quaternion.Dot(q, new Quaternion(values[k * 4 - 4], values[k * 4 - 3], values[k * 4 - 2], values[k * 4 - 1])) < 0) q = -q;
                    (values[k * 4], values[k * 4 + 1], values[k * 4 + 2], values[k * 4 + 3]) = (q.X, q.Y, q.Z, q.W);
                }
                if (!moveHips) continue;
                var moved = tRest[tHips].Translation + Vector3.Transform(sWorld[sHips].Translation - sRest[sHips].Translation, turn) * ratio;
                // 엉덩이 위(골반 뿌리)는 움직이지 않으므로 쉬는 월드로 로컬 자리를 구한다
                var local = (uint)hipsParent < (uint)tNodes.Count && Matrix4x4.Invert(tRest[hipsParent], out var inverse) ? Vector3.Transform(moved, inverse) : moved;
                (hips[k * 3], hips[k * 3 + 1], hips[k * 3 + 2]) = (local.X, local.Y, local.Z);
            }
            var channels = keys.OrderBy(p => p.Key)
                .Select(p => new AnimationChannel { Node = p.Key, Path = AnimationPath.Rotation, Times = times, Values = p.Value }).ToList();
            if (moveHips) channels.Add(new AnimationChannel { Node = tHips, Path = AnimationPath.Translation, Times = times, Values = hips });
            result.Add(new ModelAnimation { Name = source.Animations[a].Name, Channels = channels, Repeats = source.Animations[a].Repeats });
        }
        return result;
    }

    /// <summary>키를 구울 시각: 원본의 회전·이동 키를 모두 모으고, 그 사이가 <see cref="BakeStep"/>초보다 벌어지면 고르게 채운다(곡선 보간·부모와 자식의 키 시각이 달라도 자세가 어긋나지 않게).</summary>
    private static float[] Times(ModelAnimation clip)
    {
        // 계단(Step) 키는 바뀌기 바로 앞 시각에도 키를 둬, 구운 뒤 선형 보간이 미리 움직이지 않게 한다.
        var keys = clip.Channels.Where(c => c.Path != AnimationPath.Scale)
            .SelectMany(c => c.Interpolation == AnimationInterpolation.Step ? c.Times.Concat(c.Times.Skip(1).Select(MathF.BitDecrement)) : c.Times)
            .Where(t => float.IsFinite(t) && t >= 0).Distinct().Order().ToArray();
        var times = new List<float>(keys.Length);
        for (int i = 0; i < keys.Length; i++)
        {
            if (i > 0 && keys[i] - keys[i - 1] is var gap && gap > BakeStep)
                for (int k = 1, n = Math.Min((int)MathF.Ceiling(gap / BakeStep), 4096); k < n; k++) times.Add(keys[i - 1] + gap * k / n);
            times.Add(keys[i]);
        }
        return [.. times];
    }

    private const float BakeStep = 1f / 29;

    private static Quaternion Local(ModelNode node) => node.Matrix is { } m ? Rotation(m) : node.Rotation.LengthSquared() > 1e-12f ? Quaternion.Normalize(node.Rotation) : Quaternion.Identity;

    /// <summary>행렬의 회전 부분(크기·뒤집힘은 뺌).</summary>
    private static Quaternion Rotation(Matrix4x4 m) => Matrix4x4.Decompose(m, out _, out var q, out _) ? Quaternion.Normalize(q) : Quaternion.Identity;

    /// <summary>캐릭터가 보는 쪽의 수직축 각(라디안, +Z = 0): 오른쪽 허벅지 → 왼쪽 허벅지 쪽과 위쪽의 외적.</summary>
    private static float Facing(Map map, Matrix4x4[] rest)
    {
        var left = rest[map.Node["thigh.l"]].Translation - rest[map.Node["thigh.r"]].Translation;
        var forward = Vector3.Cross(left, Vector3.UnitY);
        return forward.X * forward.X + forward.Z * forward.Z > 1e-12f ? MathF.Atan2(forward.X, forward.Z) : 0;
    }

    /// <summary>허벅지 길이 — 엉덩이 이동을 캐릭터 키에 맞춰 늘리고 줄이는 비(발 뼈는 없을 수 있어 꼭 있는 허벅지로 견줌).</summary>
    private static float LegLength(Map map, Matrix4x4[] rest) => Vector3.Distance(rest[map.Node["thigh.l"]].Translation, rest[map.Node["shin.l"]].Translation);

    /// <summary><paramref name="from"/> 쪽을 <paramref name="to"/> 쪽으로 돌리는 가장 짧은 회전.</summary>
    internal static Quaternion Between(Vector3 from, Vector3 to)
    {
        float lengths = from.Length() * to.Length();
        if (!(lengths > 1e-12f)) return Quaternion.Identity;
        float dot = Vector3.Dot(from, to) / lengths;
        if (dot > 0.999999f) return Quaternion.Identity;
        if (dot < -0.999999f)
        {
            var side = Vector3.Cross(from, MathF.Abs(from.X) < MathF.Abs(from.Y) ? Vector3.UnitX : Vector3.UnitY);
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(side), MathF.PI);
        }
        return Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to) / lengths, 1 + dot));
    }
}
