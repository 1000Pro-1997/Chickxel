using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>만든 걷기: 프레임 그림들(원본보다 커질 수 있음 — <see cref="Origin"/> = 원본 (0,0)이 놓인 자리), 프레임 길이, 자세(원본 좌표, 뼈대 겹쳐 보이기), 자동 검사 결과.</summary>
public sealed record WalkResult(IReadOnlyList<PixelImage> Images, IReadOnlyList<int> DurationsMs, System.Drawing.Point Origin, WalkCycle Cycle, WalkCheck Check);

/// <summary>
/// 만든 걷기의 자동 검사(모두 0이면 통과). 그림을 직접 재서 확인한다 — 계산이 맞다고 믿지 않는다.
/// </summary>
/// <param name="Slips">땅을 짚은 발의 바닥 픽셀이 이동표(<see cref="WalkCycle.Travel"/>)와 어긋나 움직인 프레임 수.</param>
/// <param name="Floating">땅을 짚은 발의 맨 아래 픽셀이 땅 높이가 아닌 프레임 수.</param>
/// <param name="Unreached">다리가 닿지 않은 (다리, 프레임) 수.</param>
/// <param name="Broken">다리 그림이 둘 이상으로 끊기거나 발바닥이 갈라진 (다리, 프레임) 수 + 온 그림이 둘 이상으로 떨어진 프레임 수(원래 이어진 것만).</param>
/// <param name="NewColors">원본에도 먼 다리 명암에도 없는 색 수.</param>
/// <param name="Airborne">땅을 짚은 다리가 하나도 없는 프레임 수(다리를 모두 몸으로 칠하면 모든 프레임). 뛰기는 뜨는 순간이 있는 것이 맞으므로 한 번도 짚지 않을 때만, 서 있기는 다리가 없어도 되므로 세지 않는다.</param>
public sealed record WalkCheck(int Slips, int Floating, int Unreached, int Broken, int NewColors, int Airborne)
{
    public bool Passed => Slips == 0 && Floating == 0 && Unreached == 0 && Broken == 0 && NewColors == 0 && Airborne == 0;
}

/// <summary>만든 동작들을 한 문서로 이은 것: 캔버스가 같은 그림들과 프레임 길이, 동작마다 하나씩의 태그(idle·walk·run — 플레이 테스트가 찾는 이름).</summary>
public sealed record MotionSheet(IReadOnlyList<PixelImage> Images, IReadOnlyList<int> DurationsMs, IReadOnlyList<AnimationTag> Tags);

/// <summary>그림 한 장과 뼈대로 걷기 프레임을 만든다: 부위로 나눠 가려진 곳을 채우고(<see cref="RigLayers"/>), 자세를 풀고(<see cref="WalkGait"/>), 부위마다 옮겨(<see cref="BoneWarp"/>) 뒤에서 앞으로 겹친다.</summary>
public static class SpriteWalk
{
    /// <summary>동작들을 차례로 잇는다. 동작마다 캔버스가 달라도(달릴 때 더 넓게 씀) 원본이 놓인 자리를 맞춰, 동작이 바뀔 때 캐릭터가 튀지 않는다.</summary>
    public static MotionSheet Join(IReadOnlyList<(RigMotion Motion, WalkResult Walk)> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Count == 0) throw new ArgumentException(null, nameof(parts));
        int left = parts.Max(p => p.Walk.Origin.X), top = parts.Max(p => p.Walk.Origin.Y);
        int right = parts.Max(p => p.Walk.Images[0].Width - p.Walk.Origin.X), bottom = parts.Max(p => p.Walk.Images[0].Height - p.Walk.Origin.Y);
        var (width, height) = (Math.Min(left + right, PixelImage.MaxSize), Math.Min(top + bottom, PixelImage.MaxSize));
        var images = new List<PixelImage>();
        var durations = new List<int>();
        var tags = new List<AnimationTag>();
        foreach (var (motion, walk) in parts)
        {
            tags.Add(new AnimationTag(motion.ToString().ToLowerInvariant(), images.Count, images.Count + walk.Images.Count - 1));
            images.AddRange(walk.Images.Select(i => Crop(i, new(walk.Origin.X - left, walk.Origin.Y - top, width, height))));
            durations.AddRange(walk.DurationsMs);
        }
        return new MotionSheet(images, durations, tags);
    }

    public static WalkResult Render(PixelImage image, SpriteRig rig, WalkOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(options);
        if (image.Width != rig.Width || image.Height != rig.Height) throw new ArgumentException("rig size", nameof(rig));
        rig = rig.Boned();
        if (rig.FacesLeft)
        {
            var right = Render(SpriteRig.Mirror(image), rig.Mirror(), options, ct);
            int width = right.Images[0].Width;
            return right with
            {
                Images = [.. right.Images.Select(SpriteRig.Mirror)], Origin = new(width - image.Width - right.Origin.X, right.Origin.Y),
                Cycle = right.Cycle with { Poses = [.. right.Cycle.Poses.Select(p => Flip(p, image.Width))] },
            };
        }

        // 투명한 둘레는 빼고 계산한다(넓은 캔버스 한쪽의 작은 그림도 그림만큼만 걸림)
        var canvas = new System.Drawing.Size(image.Width, image.Height);
        var box = image.GetOpaqueBounds();
        if (box.Width <= 0) box = image.Bounds;
        if (box.Size != canvas) (image, rig) = (Crop(image, box), rig.Crop(box));

        var puppet = new Puppet(image, rig, options.FarShade, options.Motion == RigMotion.Run);
        var cycle = options.Motion == RigMotion.Idle && puppet.Fold(options.Bob) is var (fold, most) ? WalkGait.Breathe(rig, options, puppet.Contacts, fold, most, puppet.Stubs)
            : WalkGait.Solve(rig, options, image.GetOpaqueBounds().Bottom, puppet.Contacts, puppet.Shortest - 1, puppet.Stubs, ct);

        // 모든 자세가 다 들어가는 판에 그린 뒤 함께 쓰는 만큼만 남긴다(원본 크기보다 작아지지는 않음)
        var pad = puppet.Margin(cycle.Poses, canvas, box.Location);
        var frames = new PixelImage[cycle.Poses.Count];
        var legs = new Dictionary<RigPart, PixelImage>[frames.Length];
        Parallel.For(0, frames.Length, new ParallelOptions { CancellationToken = ct }, k =>
            (frames[k], legs[k]) = puppet.Pose(cycle.Poses[k], pad, repair: true, cycle.Planted[k]));
        var used = System.Drawing.Rectangle.Empty;
        foreach (var f in frames)
            if (f.GetOpaqueBounds() is { Width: > 0 } b) used = used.IsEmpty ? b : System.Drawing.Rectangle.Union(used, b);
        // 판 위에서 원래 캔버스가 놓인 자리
        var whole = new System.Drawing.Rectangle(pad.Left - box.X, pad.Top - box.Y, canvas.Width, canvas.Height);
        var crop = used.IsEmpty ? whole : System.Drawing.Rectangle.Union(whole, used);
        // 좌우는 같은 만큼 넓혀 가운데가 그대로다
        int side = Math.Min(Math.Max(whole.Left - crop.Left, crop.Right - whole.Right), (PixelImage.MaxSize - canvas.Width) / 2);
        int top = Math.Max(crop.Top, whole.Bottom - PixelImage.MaxSize);
        crop = System.Drawing.Rectangle.FromLTRB(whole.Left - side, top, whole.Right + side, Math.Min(crop.Bottom, top + PixelImage.MaxSize));

        var check = Check(puppet, cycle, frames, legs, pad.Top, options.Motion);
        int n = frames.Length;
        return new WalkResult([.. frames.Select(f => Crop(f, crop))],
            [.. Enumerable.Range(0, n).Select(i => (int)(Math.Round((i + 1.0) * options.CycleMs / n) - Math.Round((double)i * options.CycleMs / n)))],
            new(whole.X - crop.X, whole.Y - crop.Y), box.Size == canvas ? cycle : cycle with { Poses = [.. cycle.Poses.Select(p => Uncrop(p, box, canvas.Width, canvas.Height))] }, check);
    }

    /// <summary>잘라 낸 그림의 자세를 원래 캔버스 좌표로.</summary>
    private static RigPose Uncrop(RigPose pose, System.Drawing.Rectangle box, int width, int height)
        => new(pose.Chains.ToDictionary(p => p.Key, p => Array.ConvertAll(p.Value, j => j + new Vector2(box.X, box.Y))),
            [.. Enumerable.Range(0, width).Select(x => pose.BodyShift[Math.Clamp(x - box.X, 0, box.Width - 1)])], pose.Fold + box.Y,
            pose.Lean is null ? null : [.. Enumerable.Range(0, height).Select(y => pose.LeanAt(y - box.Y))]);

    /// <summary>쉬는 자세로 겹친 그림(부위 나누기가 맞으면 원본과 픽셀까지 같음).</summary>
    internal static PixelImage RestPose(PixelImage image, SpriteRig rig, float farShade)
    {
        rig = rig.Boned();
        var rest = new RigPose(rig.Chains.ToDictionary(c => c.Part, c => c.Joints.ToArray()), new int[image.Width]);
        return new Puppet(image, rig, farShade).Pose(rest, default, repair: false).Image;
    }

    private static IEnumerable<RigPart> Feet(SpriteRig rig)
    {
        RigPart[] parts = rig.Kind == RigKind.Quadruped ? [RigPart.NearHind, RigPart.NearFore, RigPart.FarHind, RigPart.FarFore] : [RigPart.NearHind, RigPart.FarHind];
        return parts.Where(p => rig.Chain(p) is not null && rig.IsUsed(p));
    }

    /// <summary>작업 판에서 그림 둘레의 여백(px).</summary>
    private readonly record struct Room(int Left, int Top, int Right, int Bottom);

    /// <summary>부위마다 떼어 낸 조각과 옮기는 도구를 갖추고, 자세 하나를 그림 한 장으로 겹친다.</summary>
    private sealed class Puppet
    {
        public readonly PixelImage Image;
        public readonly SpriteRig Rig;
        public readonly Dictionary<RigPart, PixelImage> Layers;
        public readonly Dictionary<RigPart, FootContact> Contacts = [];
        /// <summary>그림에 그려진 다리 가운데 가장 짧은 것의 높이(px).</summary>
        public readonly int Shortest;
        /// <summary>발만 그려진 둥근 캐릭터인지.</summary>
        public readonly bool Stubs;
        private readonly Dictionary<RigPart, BoneWarp> _warps, _stumps = [], _full = [];
        private readonly HashSet<RigPart> _whole = [];
        /// <summary>두 발 캐릭터의 다리가 보이기 시작하는 줄.</summary>
        private readonly Dictionary<RigPart, int> _hem = [];
        /// <summary>다리에 없는 색으로 칠해진 몸(흰 배·윗옷 자락): 다리가 그 앞으로 덮지 않는다 — 작은 그림에서 배가 깜빡이지 않게.</summary>
        private readonly bool[] _skin;
        /// <summary>그림을 빈틈없이 두른 외곽선 색(가까운 쪽, 먼 쪽). 그런 외곽선이 없으면 null.</summary>
        private readonly (Color32 Near, Color32 Far)? _outline;
        private readonly Color32? _line;
        private readonly int _ground;
        /// <summary>원본에 일부러 비운 한 칸 구멍이 있는지(있으면 구멍을 메우지 않음).</summary>
        private readonly bool _holes;
        private readonly bool _running;
        /// <summary>다리마다 평균 두께(px).</summary>
        private readonly Dictionary<RigPart, float> _thick = [];

        public Puppet(PixelImage image, SpriteRig rig, float farShade, bool running = false)
        {
            (Image, Rig, _running) = (image, rig, running);
            Layers = RigLayers.Build(image, rig, farShade);
            var box = image.GetOpaqueBounds();
            _ground = box.Bottom;
            foreach (var part in Feet(rig))
            {
                int low = Layers[part].GetOpaqueBounds().Bottom;
                Contacts[part] = new FootContact(_ground - low, Sole(Layers[part], low - 1).DefaultIfEmpty(0).Max() + 1);
            }
            foreach (var part in Contacts.Keys)
                if (Drawn(part) is var leg) _thick[part] = leg.Pixels.Count(c => c.A > 0) / (float)Math.Max(1, leg.GetOpaqueBounds().Height);
            Shortest = Feet(rig).Where(rig.IsDrawn).Select(p => Drawn(p).GetOpaqueBounds().Height).DefaultIfEmpty(0).Min();
            Stubs = Shortest <= 1 || Shortest < 0.16f * box.Height;
            _outline = Outline();
            _line = _outline?.Near;
            _warps = Warps(Layers);
            if (!Stubs)
                _stumps = Warps(Feet(rig).Where(p => p is RigPart.NearHind or RigPart.NearFore).ToDictionary(p => p, p => RigLayers.Stump(image, rig, rig.Chain(p)!, Layers[p])));
            foreach (var (part, layer) in Layers)
                if (Blobs(layer) == 1) _whole.Add(part);
            _skin = Skin();
            if (rig.Kind == RigKind.Biped)
                foreach (var part in Contacts.Keys) _hem[part] = Drawn(part).GetOpaqueBounds().Top;
            if (rig.Kind == RigKind.Biped && !Stubs) _full = Warps(Contacts.Keys.ToDictionary(p => p, p => RigLayers.Whole(image, rig, p, farShade)));
            _holes = Enumerable.Range(0, image.Pixels.Length).Any(i => image.Pixels[i].A == 0 && (i % image.Width, i / image.Width) is var (x, y)
                && image.Get(x - 1, y).A > 0 && image.Get(x + 1, y).A > 0 && image.Get(x, y - 1).A > 0 && image.Get(x, y + 1).A > 0);
        }

        /// <summary>
        /// 서 있기에서 몸을 접을 줄과 접을 수 있는 한도(px): 윗몸이 내려와 덮는 줄들이 이웃과 같은 색일수록 눈에 띄지 않으므로, 배(몸통의 아래 절반)에서 위아래 줄이 가장 비슷한 자리를 고른다 — 얼굴·무늬·허리띠가 사라지지 않게.
        /// </summary>
        public (int Row, int Most) Fold(int depth)
        {
            var body = Layers[RigPart.Body];
            var box = body.GetOpaqueBounds();
            int most = Math.Max(1, box.Height / 8);
            if (box.Height < 4) return (box.Bottom, 0);
            depth = Math.Clamp(depth, 1, most);
            int from = 0;
            // 네발은 가슴 쪽 열만 움직인다. 몸통 높이도 머리를 뺀 가슴 자리에서 잰다
            var (top, bottom) = (box.Top, box.Bottom);
            if (Rig.Kind == RigKind.Quadruped && Rig.Chain(RigPart.Body) is { Joints.Count: >= 3 } spine)
            {
                from = Math.Clamp((int)((spine.Joints[0].X + spine.Joints[1].X) / 2), 0, body.Width - 1);
                int chest = Math.Clamp((int)spine.Joints[1].X, 0, body.Width - 1);
                var filled = Enumerable.Range(0, body.Height).Where(y => body.Get(chest, y).A > 0).ToList();
                if (filled.Count >= 4) (top, bottom) = (filled[0], filled[^1] + 1);
            }
            int first = Math.Max(top + depth + 1, (top + bottom) / 2), best = Math.Clamp(first, top + 1, bottom - 1);
            float least = float.MaxValue;
            for (int y = first; y < bottom; y++)
            {
                int changed = 0;
                for (int x = from; x < body.Width; x++)
                    for (int d = 0; d < depth; d++)
                        if (body.Get(x, y - d) != body.Get(x, y - d - 1)) changed++;
                // 비슷하면 배의 가운데 쪽
                float cost = changed + 0.5f * MathF.Abs(y - (top + 3 * bottom) / 4f) / (bottom - top);
                if (cost < least) (least, best) = (cost, y);
            }
            return (best, Math.Min(most, best - top));
        }

        /// <summary>그림에 그려진 그대로의 부위(가려진 곳을 채우지 않음). 베껴 그리는 먼 부위면 그 조각.</summary>
        private PixelImage Drawn(RigPart part)
        {
            if (!Rig.IsDrawn(part)) return Layers[part];
            var layer = new PixelImage(Image.Width, Image.Height);
            for (int i = 0; i < layer.Pixels.Length; i++)
                if (Rig.Parts[i] == part) layer.Pixels[i] = Image.Pixels[i];
            return layer;
        }

        private Dictionary<RigPart, BoneWarp> Warps(Dictionary<RigPart, PixelImage> layers)
        {
            var warps = new Dictionary<RigPart, BoneWarp>();
            foreach (var part in SpriteRig.DrawOrder)
            {
                if (part == RigPart.Body || !layers.TryGetValue(part, out var layer) || !Rig.IsUsed(part) || Rig.Chain(part) is not { } chain) continue;
                // 발 높이는 발목에서 바닥까지의 두 배(발목은 발 높이의 가운데에 있음)
                int low = layer.GetOpaqueBounds().Bottom;
                int footTop = Contacts.ContainsKey(part) ? (int)MathF.Round(low - 2 * (low - chain.Joints[^2].Y)) : int.MaxValue;
                warps[part] = new BoneWarp(layer, chain.Joints, footTop);
            }
            return warps;
        }

        private bool[] Skin()
        {
            int w = Image.Width;
            var skin = new bool[Image.Pixels.Length];
            var outline = RigLayers.OutlineColor(Image);
            var legs = new HashSet<Color32>();
            for (int i = 0; i < skin.Length; i++)
                if (Contacts.ContainsKey(Rig.Parts[i])) legs.Add(Image.Pixels[i]);
            bool Own(int i) => Rig.Parts[i] == RigPart.Body && Image.Pixels[i].A > 0 && Image.Pixels[i] != outline && !legs.Contains(Image.Pixels[i]);
            var seen = new bool[skin.Length];
            for (int i = 0; i < skin.Length; i++)
            {
                if (seen[i] || !Own(i)) continue;
                // 같은 색이 셋은 이어져야 무늬로 본다(색이 잘게 흩어진 그림은 해당 없음)
                var blob = new List<int> { i };
                seen[i] = true;
                for (int q = 0; q < blob.Count; q++)
                {
                    int x = blob[q] % w;
                    foreach (int k in new[] { x > 0 ? blob[q] - 1 : -1, x + 1 < w ? blob[q] + 1 : -1, blob[q] - w, blob[q] + w })
                        if ((uint)k < (uint)skin.Length && !seen[k] && Own(k) && Image.Pixels[k] == Image.Pixels[i])
                        {
                            seen[k] = true;
                            blob.Add(k);
                        }
                }
                if (blob.Count >= 3)
                    foreach (int k in blob) skin[k] = true;
            }
            return skin;
        }

        private (Color32, Color32)? Outline()
        {
            if (RigLayers.OutlineColor(Image) is not { } line) return null;
            int edges = 0, bare = 0;
            for (int y = 0; y < Image.Height; y++)
                for (int x = 0; x < Image.Width; x++)
                {
                    if (Image.Get(x, y).A == 0 || Image.Get(x - 1, y).A > 0 && Image.Get(x + 1, y).A > 0 && Image.Get(x, y - 1).A > 0 && Image.Get(x, y + 1).A > 0) continue;
                    edges++;
                    if (Image.Get(x, y) != line) bare++;
                }
            if (bare > 0.05f * edges) return null;
            // 베낀 먼 다리의 외곽선은 명암을 준 색
            foreach (var (far, near) in new[] { (RigPart.FarHind, RigPart.NearHind), (RigPart.FarFore, RigPart.NearFore) })
                if (!Rig.IsDrawn(far) && Rig.IsUsed(far))
                    for (int i = 0; i < Image.Pixels.Length; i++)
                        if (Layers[near].Pixels[i] == line) return (line, Layers[far].Pixels[i]);
            return (line, line);
        }

        /// <summary>자세들이 그림 밖으로 나가는 만큼의 여백(외곽선 자리까지). 그림 크기 한도에 걸리면 원래 캔버스(<paramref name="canvas"/>, 이 그림은 <paramref name="at"/>에서 잘라 온 것) 안부터 채운다.</summary>
        public Room Margin(IReadOnlyList<RigPose> poses, System.Drawing.Size canvas, System.Drawing.Point at)
        {
            Vector2 low = Vector2.Zero, high = new(Image.Width, Image.Height);
            foreach (var pose in poses)
            {
                low.Y = Math.Min(low.Y, pose.BodyShift.Min());
                high.Y = Math.Max(high.Y, Image.Height + pose.BodyShift.Max());
                high.X = Math.Max(high.X, Image.Width + (pose.Lean?.Max() ?? 0));
                foreach (var (part, warp) in _warps.Concat(_stumps).Concat(_full))
                {
                    if (!pose.Chains.TryGetValue(part, out var joints)) continue;
                    var (from, to) = warp.Extent(joints);
                    (low, high) = (Vector2.Min(low, from), Vector2.Max(high, to));
                }
            }
            var (left, right) = Fit(low.X, high.X, Image.Width, at.X, canvas.Width);
            var (top, bottom) = Fit(low.Y, high.Y, Image.Height, at.Y, canvas.Height);
            return new(left, top, right, bottom);

            static (int Before, int After) Fit(float from, float to, int size, int at, int canvas)
            {
                int before = (int)MathF.Ceiling(-from) + 2, after = (int)MathF.Ceiling(to - size) + 2;
                int a = Math.Min(before, at), b = Math.Min(after, canvas - at - size), free = PixelImage.MaxSize - size - a - b;
                int more = Math.Min(before - a, Math.Max(free / 2, free - (after - b)));
                return (a + more, b + Math.Min(after - b, free - more));
            }
        }

        /// <summary>자세 하나를 그린다(그림 둘레에 <paramref name="pad"/> 여백). 다리마다 따로 그린 그림도 돌려준다(검사용).</summary>
        /// <param name="planted">땅을 짚은 다리들(null = 따지지 않음) — 든 다리는 1px만 들었어도 땅 줄에 닿지 않게 그린다.</param>
        public (PixelImage Image, Dictionary<RigPart, PixelImage> Parts) Pose(RigPose pose, Room pad, bool repair, IReadOnlyList<RigPart>? planted = null)
        {
            // 서 있기의 팔다리는 돌지 않으므로(꼬리만 흔들림) 그린 그대로 겹치고, 다듬기는 꼬리에만 한다
            bool still = pose.Fold is not null, rest = !repair || still;
            int width = Image.Width + pad.Left + pad.Right, height = Image.Height + pad.Top + pad.Bottom;
            var target = new PixelImage(width, height);
            var owner = new RigPart[target.Pixels.Length];
            var keep = new bool[target.Pixels.Length];
            var drawn = new Dictionary<RigPart, PixelImage>();
            foreach (var part in SpriteRig.DrawOrder)
            {
                if (part == RigPart.Body)
                {
                    // 달리는 두 발 캐릭터의 다리는 허벅지까지 이미 온전하다
                    if (!still && !(_running && _full.Count > 0))
                        foreach (var (leg, stump) in _stumps) Lay(Bent(stump, leg, out _), leg);
                    DrawBody();
                }
                else if (_warps.TryGetValue(part, out var warp) && pose.Chains.ContainsKey(part))
                {
                    PixelImage layer;
                    if (Stubs && Contacts.ContainsKey(part)) layer = drawn[part] = Slid(part);
                    else
                    {
                        layer = Bent(warp, part, out var whole);
                        drawn[part] = whole;
                    }
                    Lay(still && Contacts.ContainsKey(part) ? Seen(layer, part) : layer, part);
                }
            }
            if (repair)
            {
                if (_outline is not null && !still) Trim();
                if (!_holes) FillHoles();
                if (_outline is { } line)
                {
                    Redraw(line.Near, line.Far);
                    if (!_holes) FillHoles();
                }
            }
            return (target, drawn);

            // 서 있기: 다리는 그 자리에 그대로 있으므로 그려진 픽셀만 겹친다 — 몸 뒤에 채워 둔 다리가, 몸이 내려가 비는 자리(등·머리 위)로 드러나지 않게
            PixelImage Seen(PixelImage layer, RigPart part)
            {
                var seen = new PixelImage(width, height);
                for (int i = 0; i < Rig.Parts.Count; i++)
                    if (Rig.Parts[i] == part && (i / Image.Width + pad.Top) * width + i % Image.Width + pad.Left is var at) seen.Pixels[at] = layer.Pixels[at];
                return seen;
            }

            // 마디마다 돌린 부위. whole = 옷에 가려지는 곳을 지우기 전의 것(검사용)
            PixelImage Bent(BoneWarp warp, RigPart part, out PixelImage whole)
            {
                var layer = whole = Turned(warp, part);
                if (rest || !_hem.TryGetValue(part, out int hem)) return layer;
                // 두 발 캐릭터의 다리는 옷자락 위로 비어져 나오지 않는다
                int end = Math.Clamp(hem + pad.Top + pose.BodyShift[0], 0, height);
                layer = layer.Clone();
                Array.Clear(layer.Pixels, 0, end * width);
                DropCrumbs(layer);
                if (!_full.TryGetValue(part, out var full) || !_running && Blobs(layer) == 1 && Joined(layer, part)) return layer;
                // 달릴 때나 몸이 깊이 내려갈 때는 허벅지가 옷 앞뒤로 나온다(옷자락에서 자르면 종아리만 떠 있음): 허벅지까지 온전한 다리에서 옷에 가리는 곳만 지운다
                whole = Turned(full, part);
                layer = whole.Clone();
                var beside = new PixelImage(width, height);
                for (int i = 0; i < end * width; i++)
                    if (OnBody(i % width, i / width)) layer.Pixels[i] = default;
                    else beside.Pixels[i] = layer.Pixels[i];
                // 옷 옆으로 가늘게(다리 두께의 절반까지) 삐져나온 윗줄들은 허벅지가 아니라 바늘처럼 보이므로 함께 지운다
                int thin = Math.Max(1, (int)(_thick[part] / 2));
                foreach (var island in Islands(beside))
                    foreach (var row in island.GroupBy(i => i / width).OrderBy(r => r.Key).TakeWhile(r => r.Count() <= thin))
                        foreach (int i in row) layer.Pixels[i] = default;
                DropCrumbs(layer);
                return layer;
            }

            PixelImage Turned(BoneWarp warp, RigPart part)
            {
                var layer = new PixelImage(width, height);
                warp.Draw(layer, pose.Chains[part], new(pad.Left, pad.Top), !Contacts.ContainsKey(part) ? int.MaxValue : planted is null || planted.Contains(part) ? _ground - 1 : _ground - 2);
                if (rest) return layer;
                if (_outline is { } ink && _thick.TryGetValue(part, out float thick) && thick >= 5) RoundJoints(layer, part, thick, Rig.IsDrawn(part) ? ink.Near : ink.Far);
                if (_whole.Contains(part)) DropCrumbs(layer);
                return layer;
            }

            // 크게 굽힌 굵은 무릎은 두 마디의 옆선이 서로 엇갈려 수염처럼 튀어나오므로, 관절 둘레의 선을 걷어 내고 안쪽 색의 둘레에 새로 두른다
            void RoundJoints(PixelImage layer, RigPart part, float thick, Color32 ink)
            {
                var (from, to) = (Rig.Chain(part)!.Joints, pose.Chains[part]);
                for (int j = 1; j + 2 < to.Length; j++)
                {
                    float bend = MathF.Abs(Angle(from, j) - Angle(to, j));
                    if (MathF.Min(bend, 2 * MathF.PI - bend) < 0.7f) continue;
                    var at = to[j] + new Vector2(pad.Left, pad.Top);
                    float reach = thick / 2 + 2;
                    int left = Math.Max(1, (int)(at.X - reach)), right = Math.Min(width - 2, (int)(at.X + reach)), top = Math.Max(1, (int)(at.Y - reach)), bottom = Math.Min(Math.Min(height - 2, _ground + pad.Top - 2), (int)(at.Y + reach));
                    bool Near(int x, int y) => Vector2.DistanceSquared(new(x + 0.5f, y + 0.5f), at) <= reach * reach;
                    for (int y = top; y <= bottom; y++)
                        for (int x = left; x <= right; x++)
                            if (Near(x, y) && layer.Get(x, y) == ink) layer.Set(x, y, default);
                    // 한 칸 굵기의 돌기(2×2로 덮이지 않는 픽셀)를 없앤 뒤 두른다
                    var fill = layer.Clone();
                    bool Full(int x, int y) => fill.Get(x, y).A > 0 && fill.Get(x + 1, y).A > 0 && fill.Get(x, y + 1).A > 0 && fill.Get(x + 1, y + 1).A > 0;
                    for (int y = top; y <= bottom; y++)
                        for (int x = left; x <= right; x++)
                            if (Near(x, y) && fill.Get(x, y).A > 0 && !Full(x, y) && !Full(x - 1, y) && !Full(x, y - 1) && !Full(x - 1, y - 1)) layer.Set(x, y, default);
                    fill = layer.Clone();
                    for (int y = top; y <= bottom; y++)
                        for (int x = left; x <= right; x++)
                            if (fill.Get(x, y).A == 0 && new[] { fill.Get(x - 1, y), fill.Get(x + 1, y), fill.Get(x, y - 1), fill.Get(x, y + 1) }.Any(c => c.A > 0 && c != ink)) layer.Set(x, y, ink);
                }

                static float Angle(IReadOnlyList<Vector2> line, int j)
                {
                    var (a, b) = (line[j] - line[j - 1], line[j + 1] - line[j]);
                    return MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));
                }
            }

            // 다리가 적어도 두께의 절반만큼 몸과 맞닿아 있는지
            bool Joined(PixelImage leg, RigPart part)
            {
                int touch = 0, enough = Math.Max(1, (int)(_thick[part] / 2));
                for (int i = 0; i < leg.Pixels.Length && touch < enough; i++)
                    if (leg.Pixels[i].A > 0 && (i % width, i / width) is var (x, y) && (OnBody(x, y) || OnBody(x, y - 1) || OnBody(x - 1, y) || OnBody(x + 1, y))) touch++;
                return touch >= enough;
            }

            // 옮겨진 몸이 덮는 자리인지(두 발 캐릭터 — 몸 전체가 같은 만큼 오르내림)
            bool OnBody(int x, int y) => y - pad.Top - pose.BodyShift[0] is var by && Layers[RigPart.Body].Get(x - pad.Left - pose.LeanAt(by), by).A > 0;

            // 발만 있는 캐릭터: 발 그림을 그대로 정수로 옮기고, 몸이 올라가 벌어진 만큼 가는 다리로 잇는다
            PixelImage Slid(RigPart part)
            {
                var layer = new PixelImage(width, height);
                var (from, to) = (Rig.Chain(part)!.Joints[^2], pose.Chains[part][^2]);
                int dx = (int)MathF.Round(to.X - from.X) + pad.Left, dy = (int)MathF.Round(to.Y - from.Y) + pad.Top;
                var foot = Drawn(part);
                var box = foot.GetOpaqueBounds();
                for (int y = box.Top; y < box.Bottom; y++)
                    for (int x = box.Left; x < box.Right; x++)
                        if (foot.Get(x, y) is { A: > 0 } c && layer.Contains(x + dx, y + dy)) layer.Set(x + dx, y + dy, c);
                if (dx == pad.Left && dy == pad.Top && pose.BodyShift.All(v => v == 0)) return layer;
                // 몸 한가운데에 가까운 열에서 몸에 닿을 때까지(몸 높이의 1/4까지)
                int thick = Math.Max(1, box.Width / 3), most = Math.Max(2, Image.Height / 4), step = dx - pad.Left;
                float middle = Rig.Chain(RigPart.Body) is { } spine ? spine.Joints[0].X : Image.Width / 2f;
                int at = Math.Clamp((int)middle - step, box.Left, box.Right - 1), first = Math.Clamp(at - thick / 2, box.Left, box.Right - thick);
                for (int x = first; x < first + thick; x++)
                {
                    int column = Math.Clamp(x + step, 0, Image.Width - 1), low = -1;
                    for (int y = 0; y < Image.Height; y++)
                        if (Layers[RigPart.Body].Get(column, y).A > 0) low = y;
                    if (low < 0 || foot.Get(x, box.Top) is not { A: > 0 } c) continue;
                    int top = low + pose.BodyShift[column] + pad.Top + 1, bottom = box.Top + dy - 1;
                    if (bottom - top < most)
                        for (int y = top; y <= bottom; y++) layer.Set(x + dx, y, c);
                }
                return layer;
            }

            // 부위끼리는 섞지 않고 더 진한 쪽을 남긴다 — 반투명 그림도 색이 겹쳐 진해지지 않고, 새 색이 생기지 않는다
            void Put(int i, Color32 c, RigPart part)
            {
                if (c.A == 0 || c.A < target.Pixels[i].A) return;
                (target.Pixels[i], owner[i]) = (c, part);
            }

            void Lay(PixelImage layer, RigPart part)
            {
                bool leg = Contacts.ContainsKey(part);
                for (int i = 0; i < target.Pixels.Length; i++)
                {
                    // 다리는 몸 고유의 무늬를 덮지 않고, 다리의 외곽선은 몸 안쪽에 그어지지 않는다(원래 그 자리에 선이 있던 곳은 빼고)
                    if (leg && owner[i] == RigPart.Body && (keep[i] || layer.Pixels[i] == _line && target.Pixels[i] != _line && !rest)) continue;
                    Put(i, layer.Pixels[i], part);
                }
            }

            // 몸통은 열마다 정수로 위아래로만 옮긴다. 이웃 열이 벌어져 생기는 한 칸 틈은 위아래 경계에만 생기므로 안은 늘 이어져 있다
            void DrawBody()
            {
                var body = Layers[RigPart.Body];
                for (int x = 0; x < body.Width; x++)
                    for (int y = 0; y < body.Height; y++)
                    {
                        int ty = y + (y < (pose.Fold ?? int.MaxValue) ? pose.BodyShift[x] : 0) + pad.Top, from = y * body.Width + x, i = ty * width + x + pad.Left + pose.LeanAt(y);
                        if (body.Pixels[from].A == 0 || (uint)ty >= (uint)height) continue;
                        Put(i, body.Pixels[from], RigPart.Body);
                        keep[i] = _skin[from];
                    }
            }

            // 몸 뒤에서 아주 조금(셋까지) 삐져나온 조각은 선을 두르면 얼룩으로 보이므로 지운다
            void Trim()
            {
                var seen = new bool[target.Pixels.Length];
                for (int i = 0; i < seen.Length; i++)
                {
                    if (seen[i] || owner[i] is RigPart.None or RigPart.Body || target.Pixels[i].A == 0) continue;
                    var part = owner[i];
                    var blob = new List<int> { i };
                    seen[i] = true;
                    bool open = false, ground = false;
                    for (int q = 0; q < blob.Count; q++)
                    {
                        ground |= blob[q] / width == _ground + pad.Top - 1;
                        foreach (int k in new[] { blob[q] - 1, blob[q] + 1, blob[q] - width, blob[q] + width })
                        {
                            if ((uint)k >= (uint)seen.Length) continue;
                            open |= target.Pixels[k].A == 0;
                            if (seen[k] || owner[k] != part || target.Pixels[k].A == 0) continue;
                            seen[k] = true;
                            blob.Add(k);
                        }
                    }
                    // 땅을 짚은 발과 발만 그려진 캐릭터의 발은 아무리 작아도 발이다
                    if (Contacts.ContainsKey(part) && (ground || Stubs)) continue;
                    // 가는 팔은 조금 더 넉넉히(팔의 1/6까지)
                    int most = Contacts.ContainsKey(part) || part == RigPart.Tail ? 3 : Math.Max(3, Layers[part].Pixels.Count(c => c.A > 0) / 6);
                    if (!open || blob.Count > most) continue;
                    foreach (int k in blob) (target.Pixels[k], owner[k]) = (default, RigPart.None);
                }
            }

            // 부위가 겹친 자리에 난 한 칸 구멍(네 이웃이 모두 불투명)은 이웃의 안쪽 색으로 메운다 — 걷는 동안 반짝이지 않게
            void FillHoles()
            {
                for (int y = 1; y < height - 1; y++)
                    for (int x = 1; x < width - 1; x++)
                    {
                        int i = y * width + x;
                        if (target.Pixels[i].A > 0) continue;
                        int[] around = [i - width, i - 1, i + 1, i + width];
                        if (around.Any(k => target.Pixels[k].A == 0)) continue;
                        int from = around.OrderByDescending(k => around.Count(o => target.Pixels[o] == target.Pixels[k]) - (target.Pixels[k] == _line ? 4 : 0)).First();
                        (target.Pixels[i], owner[i]) = (target.Pixels[from], owner[from]);
                    }
            }

            // 돌리면서 외곽선이 떨어져 나가 안쪽 색이 배경에 바로 닿은 곳에 외곽선을 되살린다: 안쪽이 두 칸 넘게 남으면 그 픽셀을 선으로, 아니면 바깥에 한 칸
            void Redraw(Color32 near, Color32 far)
            {
                var before = target.Clone();
                bool Line(Color32 c) => c == near || c == far;
                // 서 있기에서는 흔들린 꼬리만 선이 흐트러진다(가만있으면 그것도 그대로)
                bool swung = !still || Rig.Chain(RigPart.Tail) is { } tail && pose.Chains.TryGetValue(RigPart.Tail, out var now) && !now.SequenceEqual(tail.Joints);
                if (!swung) return;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int i = y * width + x;
                        var c = before.Pixels[i];
                        if (c.A == 0 || Line(c) || still && owner[i] != RigPart.Tail) continue;
                        var ink = owner[i] is RigPart.FarHind or RigPart.FarFore ? far : near;
                        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                        {
                            if (before.Get(x + dx, y + dy).A > 0) continue;
                            // 발바닥 아래는 땅
                            if (dy > 0 && y + 1 >= _ground + pad.Top) continue;
                            if (before.Get(x - dx, y - dy) is { A: > 0 } inner && !Line(inner)) target.Pixels[i] = ink;
                            else if (target.Contains(x + dx, y + dy)) target.Set(x + dx, y + dy, ink);
                        }
                    }
            }
        }
    }

    /// <summary>돌리면서 떨어져 나온 부스러기(다리 그림의 4%까지, 적어도 2px)를 지운다.</summary>
    private static void DropCrumbs(PixelImage layer)
    {
        var blobs = Islands(layer);
        if (blobs.Count < 2) return;
        int limit = Math.Max(2, (int)(0.04f * blobs.Sum(b => b.Count)));
        foreach (var blob in blobs)
            if (blob.Count <= limit)
                foreach (int i in blob) layer.Pixels[i] = default;
    }

    private static PixelImage Crop(PixelImage image, System.Drawing.Rectangle r)
    {
        var result = new PixelImage(r.Width, r.Height);
        // 그림 밖은 투명
        var from = System.Drawing.Rectangle.Intersect(r, image.Bounds);
        for (int y = from.Top; y < from.Bottom; y++) Array.Copy(image.Pixels, y * image.Width + from.X, result.Pixels, (y - r.Y) * r.Width + from.X - r.X, from.Width);
        return result;
    }

    private static RigPose Flip(RigPose pose, int width)
        => new(pose.Chains.ToDictionary(p => p.Key, p => Array.ConvertAll(p.Value, j => new Vector2(width - j.X, j.Y))), [.. pose.BodyShift.Reverse()], pose.Fold, pose.Lean is null ? null : [.. pose.Lean.Select(v => -v)]);

    // ───────────── 검사 ─────────────

    private static WalkCheck Check(Puppet puppet, WalkCycle cycle, PixelImage[] images, Dictionary<RigPart, PixelImage>[] legs, int pad, RigMotion motion)
    {
        var (image, rig, layers) = (puppet.Image, puppet.Rig, puppet.Layers);
        int slips = 0, floating = 0, broken = 0, frames = legs.Length, ground = image.GetOpaqueBounds().Bottom;
        // 한 덩어리 그림은 걷는 동안에도 한 덩어리(다리가 몸에서 떨어지지 않음)
        if (Blobs(image) == 1) broken += images.Count(f => Blobs(f) != 1);
        // 모서리 한 점으로만 붙은 다리도 눈에는 떨어져 보인다
        if (!Loose(image, layers.Where(p => puppet.Contacts.ContainsKey(p.Key)).Select(p => p.Value)))
            for (int k = 0; k < frames; k++)
                if (Blobs(images[k]) == 1 && Loose(images[k], puppet.Contacts.Keys.Select(p => legs[k][p]))) broken++;
        foreach (var part in Feet(rig))
        {
            bool whole = Blobs(layers[part]) == 1;
            int soles = Runs(Sole(layers[part], layers[part].GetOpaqueBounds().Bottom - 1));
            bool Flat(int k) => cycle.Poses[k].Chains[part] is var j && MathF.Abs(j[^1].Y - j[^2].Y - (rig.Chain(part)!.Joints[^1].Y - rig.Chain(part)!.Joints[^2].Y)) < 1e-3f;
            for (int k = 0; k < frames; k++)
            {
                var now = legs[k][part];
                if (whole && Blobs(now) != 1) broken++;
                if (!cycle.Planted[k].Contains(part)) continue;
                var sole = Sole(now, pad + ground - 1);
                if (sole.Count == 0) { floating++; continue; }
                // 다듬는 동안 발바닥이 지워지지 않았는지 마지막 그림에서도 본다
                if (sole.Any(x => images[k].Get(x, pad + ground - 1).A == 0)) broken++;
                // 평평하게 짚은 발바닥이 그림보다 여러 조각이면 가짜 발가락이 생긴 것
                if (Flat(k) && Runs(sole) > soles) broken++;
                int next = (k + 1) % frames;
                if (!cycle.Planted[next].Contains(part)) continue;
                // 짚은 채 다음 프레임으로: 바닥에 닿은 가장 앞(발끝) 픽셀이 나아간 만큼 정확히 뒤로 가야 한다
                int move = cycle.Travel[next] - cycle.Travel[k] + (next == 0 ? cycle.Stride : 0);
                var later = Sole(legs[next][part], pad + ground - 1);
                // 뒤꿈치를 드는 중이면 발끝으로 구르므로, 땅에 닿은 픽셀 하나라도 그 자리에 남아 있으면 된다
                bool held = Flat(k) && Flat(next) ? later.Count > 0 && later.Max() == sole.Max() - move : sole.Any(x => later.Contains(x - move));
                if (!held) slips++;
            }
        }
        var known = new HashSet<Color32>(image.Pixels);
        foreach (var layer in layers.Values) known.UnionWith(layer.Pixels);
        int colors = images.SelectMany(f => f.Pixels).Where(c => c.A > 0).Distinct().Count(c => !known.Contains(c));
        int airborne = cycle.Planted.Count(p => p.Count == 0);
        if (motion == RigMotion.Idle || motion == RigMotion.Run && airborne < frames) airborne = 0;
        return new WalkCheck(slips, floating, cycle.Unreached, broken, colors, airborne);
    }

    /// <summary>변으로 이어지지 않고 따로 노는 다리 덩어리가 있는지: 그 다리 넓이의 1/4(적어도 6px)이 넘고 거의 다 다리 픽셀인 덩어리.</summary>
    internal static bool Loose(PixelImage image, IEnumerable<PixelImage> legs)
    {
        var islands = Islands(image, corners: false);
        if (islands.Count < 2) return false;
        foreach (var leg in legs)
        {
            int area = leg.Pixels.Count(c => c.A > 0);
            if (islands.Exists(b => b.Count >= Math.Max(6, area / 4) && b.Count(i => leg.Pixels[i].A > 0) >= 0.7f * b.Count)) return true;
        }
        return false;
    }

    /// <summary>이어진 구간 수.</summary>
    private static int Runs(List<int> sorted) => sorted.Count(x => !sorted.Contains(x - 1));

    /// <summary>그 줄에서 불투명한 x들.</summary>
    private static List<int> Sole(PixelImage leg, int row) => [.. Enumerable.Range(0, leg.Width).Where(x => leg.Get(x, row).A > 0)];

    /// <summary>여덟 방향으로 이어진 덩어리 수.</summary>
    internal static int Blobs(PixelImage image) => Islands(image).Count;

    private static List<List<int>> Islands(PixelImage image, bool corners = true)
    {
        var seen = new bool[image.Pixels.Length];
        var stack = new Stack<int>();
        var islands = new List<List<int>>();
        for (int i = 0; i < seen.Length; i++)
        {
            if (seen[i] || image.Pixels[i].A == 0) continue;
            var island = new List<int>();
            islands.Add(island);
            seen[i] = true;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int p = stack.Pop(), x = p % image.Width, y = p / image.Width;
                island.Add(p);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!image.Contains(x + dx, y + dy) || !corners && dx != 0 && dy != 0) continue;
                        int q = (y + dy) * image.Width + x + dx;
                        if (seen[q] || image.Pixels[q].A == 0) continue;
                        seen[q] = true;
                        stack.Push(q);
                    }
            }
        }
        return islands;
    }
}
