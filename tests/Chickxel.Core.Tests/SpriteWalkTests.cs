using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Rig;

namespace Chickxel.Core.Tests;

public class SpriteWalkTests
{
    private static PixelImage Art(string name) => name switch
    {
        "leopard" => RigArt.BigCat(1, "#23232E", "#15151C", true),
        "stride" => RigArt.BigCat(1, "#23232E", "#15151C", true, stride: true),
        "two-legs" => RigArt.BigCat(0.75f, "#1B1B24", "#1B1B24", false),
        "cat24" => RigArt.BigCat(0.36f, "#16161C", "#16161C", false),
        "outline" => RigArt.BigCat(0.55f, "#C98A4B", "#9A6433", true, belly: "#F2DDB8", outline: "#2A1A12"),
        "tiger" => RigArt.BigCat(0.75f, "#E08A2E", "#B0661C", true, belly: "#F6E6C8", stripe: "#3A2414", outline: "#24160E"),
        "big" => RigArt.BigCat(2, "#E08A2E", "#B0661C", true, belly: "#F6E6C8", outline: "#24160E"),
        "dog16" => RigArt.Dog16(),
        "hero" => RigArt.Hero(1, true),
        "hero-flat" => RigArt.Hero(0.66f, false),
        "chick" => Chick(),
        _ => throw new ArgumentException(name),
    };

    /// <summary>몸이 둥글고 발만 보이는 병아리.</summary>
    private static PixelImage Chick()
    {
        string[] rows = ["....ooooo....", "..ooyyyyyoo..", ".oyyyyyyyyyo.", "oyyykyyykyyyo", "oyyyyrrryyyyo", "oyyyyyyyyyyyo", "oyyyyyyyyyyyo", ".oyyyyyyyyyo.", "..ooooooooo..", "..rr.....rr.."];
        var image = new PixelImage(13, 10);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 13; x++)
                image.Set(x, y, rows[y][x] switch { 'o' => new(0x5A, 0x3D, 0), 'y' => new(0xFF, 0xD8, 0x4A), 'k' => new(20, 20, 20), 'r' => new(0xFF, 0x8A, 0x2A), _ => default });
        return image;
    }

    private static (SpriteRig Rig, WalkOptions Options, WalkResult Walk) Walk(PixelImage image, Func<WalkOptions, WalkOptions>? change = null)
    {
        var kind = RigAutoFit.GuessKind(image);
        var rig = RigAutoFit.Fit(image, kind, RigAutoFit.GuessFacesLeft(image, kind));
        Assert.NotNull(rig);
        var options = WalkOptions.For(kind, (int)WalkGait.LegHeight(rig!, image.GetOpaqueBounds().Bottom));
        options = change?.Invoke(options) ?? options;
        return (rig!, options, SpriteWalk.Render(image, rig!, options));
    }

    public static TheoryData<string, RigKind> Everyone => new()
    {
        { "leopard", RigKind.Quadruped }, { "stride", RigKind.Quadruped }, { "two-legs", RigKind.Quadruped }, { "cat24", RigKind.Quadruped }, { "outline", RigKind.Quadruped },
        { "tiger", RigKind.Quadruped }, { "big", RigKind.Quadruped }, { "dog16", RigKind.Quadruped }, { "hero", RigKind.Biped }, { "hero-flat", RigKind.Biped }, { "chick", RigKind.Biped },
    };

    [Theory, MemberData(nameof(Everyone))]
    public void WalksWithoutSlippingOrTearing(string name, RigKind kind)
    {
        var image = Art(name);
        var (rig, options, walk) = Walk(image);
        Assert.Equal(kind, rig.Kind);
        Assert.False(rig.FacesLeft);
        Assert.True(walk.Check.Passed, walk.Check.ToString());
        Assert.Equal(options.Frames, walk.Images.Count);
        Assert.Equal(options.CycleMs, walk.DurationsMs.Sum());
        Assert.True(walk.Cycle.Stride >= 0.6f * options.Stride * WalkGait.LegHeight(rig, image.GetOpaqueBounds().Bottom), $"stride {walk.Cycle.Stride}");
        // 늘 짚은 발이 있고, 프레임마다 그림이 다르다
        Assert.All(walk.Cycle.Planted, p => Assert.NotEmpty(p));
        Assert.True(walk.Images.Select(i => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(i.Pixels.AsSpan())))).Distinct().Count() >= options.Frames - 2);
        // 쉬는 자세는 원본과 픽셀까지 같다
        var rest = SpriteWalk.RestPose(image, rig, options.FarShade);
        for (int i = 0; i < rest.Pixels.Length; i++) Assert.True(Color32.SameVisible(image.Pixels[i], rest.Pixels[i]), $"{i % image.Width},{i / image.Width}");
    }

    private static (SpriteRig Rig, WalkOptions Options, WalkResult Walk) Move(PixelImage image, RigMotion motion, Func<WalkOptions, WalkOptions>? change = null)
        => Walk(image, o => (change ?? (x => x))(WalkOptions.For(RigAutoFit.GuessKind(image), image.GetOpaqueBounds().Height / 2, motion)));

    /// <summary>뛰기: 걷기보다 멀리 가고, 모든 발이 뜨는 프레임이 있으며, 미끄러지거나 끊기지 않는다.</summary>
    [Theory, MemberData(nameof(Everyone))]
    public void RunsWithAMomentInTheAir(string name, RigKind kind)
    {
        var image = Art(name);
        var (rig, options, run) = Move(image, RigMotion.Run);
        Assert.Equal(kind, rig.Kind);
        Assert.True(run.Check.Passed, run.Check.ToString());
        Assert.Equal(options.CycleMs, run.DurationsMs.Sum());
        Assert.Contains(run.Cycle.Planted, p => p.Count == 0);
        Assert.Contains(run.Cycle.Planted, p => p.Count > 0);
        var walk = Walk(image).Walk;
        Assert.True(run.Cycle.Stride * 1000f / run.DurationsMs.Sum() > 1.4f * walk.Cycle.Stride * 1000f / walk.DurationsMs.Sum(), $"{run.Cycle.Stride} {walk.Cycle.Stride}");
    }

    /// <summary>프레임 수가 몇이든 달리기에는 모든 발이 뜬 프레임이 있고, 발마다 적어도 한 번은 땅을 짚으며, 뜬 발은 정말로 땅에서 떨어져 있다.</summary>
    [Theory]
    [InlineData("tiger", 2)]
    [InlineData("dog16", 1)]
    [InlineData("hero-flat", 2)]
    [InlineData("chick", 1)]
    [InlineData("chick", 0)]
    public void EveryFrameCountLeavesTheGround(string name, int bob)
    {
        var image = Art(name);
        int ground = image.GetOpaqueBounds().Bottom - 1;
        for (int frames = WalkOptions.MinFrames; frames <= 12; frames++)
        {
            var (rig, _, run) = Move(image, RigMotion.Run, o => o with { Frames = frames, Bob = bob });
            Assert.True(run.Check.Passed, $"{frames} {run.Check}");
            var air = Enumerable.Range(0, frames).Where(k => run.Cycle.Planted[k].Count == 0).ToList();
            Assert.True(air.Count > 0, $"{name} {frames}");
            foreach (var part in rig.Kind == RigKind.Quadruped ? [RigPart.NearHind, RigPart.FarHind, RigPart.NearFore, RigPart.FarFore] : new[] { RigPart.NearHind, RigPart.FarHind }) Assert.Contains(run.Cycle.Planted, p => p.Contains(part));
            Assert.Contains(air, k => Enumerable.Range(0, run.Images[k].Width).All(x => run.Images[k].Get(x, ground + run.Origin.Y).A == 0));
        }
    }

    /// <summary>서 있기: 첫 장은 원본 그대로, 접는 줄 아래(발·다리)는 움직이지 않고, 윗몸만 정해진 만큼 내려온다.</summary>
    [Theory, MemberData(nameof(Everyone))]
    public void BreathingKeepsTheFeetAndTheFirstFrame(string name, RigKind kind)
    {
        var image = Art(name);
        var (_, options, idle) = Move(image, RigMotion.Idle, o => o with { TailSwing = 0 });
        Assert.True(idle.Check.Passed, idle.Check.ToString());
        Assert.Equal((0, options.Frames), (idle.Cycle.Stride, idle.Images.Count));
        Assert.Equal((0, 0), (idle.Origin.X, idle.Origin.Y));
        Assert.Equal((image.Width, image.Height), (idle.Images[0].Width, idle.Images[0].Height));
        for (int i = 0; i < image.Pixels.Length; i++) Assert.True(Color32.SameVisible(image.Pixels[i], idle.Images[0].Pixels[i]), $"{i % image.Width},{i / image.Width}");
        int ground = image.GetOpaqueBounds().Bottom - 1;
        foreach (var (f, pose) in idle.Images.Zip(idle.Cycle.Poses))
        {
            for (int x = 0; x < image.Width; x++) Assert.Equal(image.Get(x, ground), f.Get(x, ground));
            Assert.InRange(pose.BodyShift.Max(), 0, 1);
        }
        Assert.Contains(idle.Cycle.Poses, p => p.BodyShift.Max() == 1);
        Assert.Contains(idle.Images, f => !f.Pixels.SequenceEqual(image.Pixels));
        _ = kind;
    }

    /// <summary>몸을 접는 줄은 같은 색이 이어지는 곳에서 골라, 눈·부리 같은 작은 무늬의 픽셀이 사라지지 않는다.</summary>
    [Theory]
    [InlineData("chick", "#141414")]
    [InlineData("hero", "#1B1B26")]
    [InlineData("tiger", "#F2D14A")]
    [InlineData("dog16", "#F2DDB8")]
    public void BreathingNeverSwallowsTheFace(string name, string color)
    {
        var image = Art(name);
        int count = image.Pixels.Count(c => c == RigArt.C(color));
        Assert.True(count > 0);
        Assert.All(Move(image, RigMotion.Idle, o => o with { TailSwing = 0 }).Walk.Images, f => Assert.Equal(count, f.Pixels.Count(c => c == RigArt.C(color))));
    }

    /// <summary>다리가 없는 그림(슬라임)도 서서 숨은 쉰다.</summary>
    [Fact]
    public void ASlimeCanBreathe()
    {
        var image = new PixelImage(16, 14);
        for (int y = 0; y < 12; y++)
            for (int x = 0; x < 16; x++)
                if (MathF.Pow((x - 7.5f) / 7.5f, 2) + MathF.Pow((y - 11) / 11f, 2) <= 1) image.Set(x, y, new Color32(80, 200, 120));
        foreach (var rig in new[] { RigEdit.Template(image, RigKind.Biped, false), RigEdit.Template(image, RigKind.Biped, false).Paint(Enumerable.Range(0, 16 * 14), RigPart.Body) })
        {
            var idle = SpriteWalk.Render(image, rig, WalkOptions.For(RigKind.Biped, 5, RigMotion.Idle));
            Assert.True(idle.Check.Passed, idle.Check.ToString());
            Assert.Equal(image.Pixels, idle.Images[0].Pixels);
            Assert.Contains(idle.Images, f => f.GetOpaqueBounds().Height == image.GetOpaqueBounds().Height - 1);
        }
    }

    /// <summary>밑동이 넓게 퍼진 그림(슬라임)에서 몸의 아래를 다리로 잡지 않는다 — 뼈를 짐작으로 놓고 손보라고 알려야 한다.</summary>
    [Theory]
    [InlineData(16, 12)]
    [InlineData(40, 29)]
    public void ASlimeHasNoLegsToFind(int width, int height)
    {
        var image = new PixelImage(width, height + 1);
        float middle = (width - 1) / 2f;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (MathF.Pow((x - middle) / middle, 2) + MathF.Pow((y - height + 1) / (height - 1f), 2) <= 1) image.Set(x, y, new Color32(80, 200, 120));
        Assert.Null(RigAutoFit.Fit(image, RigKind.Biped, false));
    }

    [Theory]
    [InlineData("tiger", RigMotion.Run)]
    [InlineData("hero", RigMotion.Run)]
    [InlineData("chick", RigMotion.Run)]
    [InlineData("tiger", RigMotion.Idle)]
    [InlineData("hero", RigMotion.Idle)]
    public void EveryMotionMirrorsExactly(string name, RigMotion motion)
    {
        var image = Art(name);
        var rig = RigAutoFit.Fit(image, RigAutoFit.GuessKind(image), false)!;
        var options = WalkOptions.For(rig.Kind, 20, motion);
        var (right, left) = (SpriteWalk.Render(image, rig, options), SpriteWalk.Render(SpriteRig.Mirror(image), rig.Mirror(), options));
        for (int i = 0; i < right.Images.Count; i++) Assert.Equal(SpriteRig.Mirror(right.Images[i]).Pixels, left.Images[i].Pixels);
        Assert.Equal(right.Cycle.Poses[1].Chains[RigPart.NearHind][1].X, image.Width - left.Cycle.Poses[1].Chains[RigPart.NearHind][1].X, 3);
    }

    /// <summary>다른 동작도 설정을 끝까지 밀어도 예외·새 색·미끄러짐이 없고, 넓은 캔버스 한쪽에서도 같은 그림이 나온다.</summary>
    [Theory]
    [InlineData(RigMotion.Run)]
    [InlineData(RigMotion.Idle)]
    public void EveryMotionTakesExtremeSettings(RigMotion motion)
    {
        foreach (string name in new[] { "leopard", "dog16", "hero", "chick" })
        {
            foreach (var change in new Func<WalkOptions, WalkOptions>[]
            {
                o => o with { Frames = 4 }, o => o with { Frames = 32 }, o => o with { Stride = 3 }, o => o with { Stride = 0 }, o => o with { Lift = 0.6f }, o => o with { Lift = 0 },
                o => o with { Bob = 0 }, o => o with { Bob = 8 }, o => o with { TailSwing = 60, ArmSwing = 80 },
            })
            {
                var (_, options, made) = Move(Art(name), motion, change);
                Assert.Equal((0, 0, 0, 0, 0), (made.Check.Slips, made.Check.Floating, made.Check.Unreached, made.Check.NewColors, made.Check.Airborne));
                Assert.Equal(options.Frames, made.Images.Count);
            }
            var art = Art(name);
            var wide = new PixelImage(art.Width + 90, art.Height + 9);
            for (int y = 0; y < art.Height; y++)
                for (int x = 0; x < art.Width; x++) wide.Set(x + 50, y + 4, art.Get(x, y));
            var (near, far) = (Move(art, motion).Walk, Move(wide, motion, o => WalkOptions.For(RigAutoFit.GuessKind(art), art.GetOpaqueBounds().Height / 2, motion)).Walk);
            Assert.Equal(near.Cycle.Poses[1].Fold + 4, far.Cycle.Poses[1].Fold);
            Assert.Equal(near.Cycle.Poses[1].Lean?[0], far.Cycle.Poses[1].Lean?[4]);
            for (int k = 0; k < near.Images.Count; k++)
                for (int y = 0; y < near.Images[k].Height; y++)
                    for (int x = 0; x < near.Images[k].Width; x++)
                        Assert.Equal(near.Images[k].Get(x, y), far.Images[k].Get(x - near.Origin.X + 50 + far.Origin.X, y - near.Origin.Y + 4 + far.Origin.Y));
        }
    }

    /// <summary>세 동작을 한 문서로 이어도 캐릭터가 같은 자리에 서고, 플레이 테스트가 찾는 태그가 달린다.</summary>
    [Fact]
    public void JoinedMotionsShareOneCanvas()
    {
        var image = Art("hero");
        var parts = new[] { RigMotion.Idle, RigMotion.Walk, RigMotion.Run }.Select(m => (m, Move(image, m).Walk)).ToList();
        var sheet = SpriteWalk.Join(parts);
        Assert.Equal(["idle", "walk", "run"], sheet.Tags.Select(t => t.Name));
        Assert.Equal(parts.Sum(p => p.Walk.Images.Count), sheet.Images.Count);
        Assert.Single(sheet.Images.Select(i => (i.Width, i.Height)).Distinct());
        int ground = parts.Max(p => p.Walk.Origin.Y) + image.GetOpaqueBounds().Bottom - 1;
        foreach (var (tag, (_, walk)) in sheet.Tags.Zip(parts))
        {
            Assert.Equal(walk.Images.Count, tag.Count);
            for (int k = 0; k < tag.Count; k++) Assert.Equal(walk.Images[k].Pixels.Count(c => c.A > 0), sheet.Images[tag.From + k].Pixels.Count(c => c.A > 0));
            Assert.Equal(ground, sheet.Images[tag.From].GetOpaqueBounds().Bottom - 1);
        }
        var doc = SpriteProject.FromFrames(sheet.Images, sheet.DurationsMs, null, sheet.Tags);
        Assert.Equal(3, doc.Tags.Count);
        // 혼자면 그 그림 그대로
        Assert.Equal(parts[1].Walk.Images[0].Pixels, SpriteWalk.Join([parts[1]]).Images[0].Pixels);
    }

    /// <summary>모서리 한 점으로만 몸에 붙은 다리는 끊긴 것으로 센다.</summary>
    [Fact]
    public void CornerTouchingLegsCountAsBroken()
    {
        var image = new PixelImage(12, 20);
        var legs = new PixelImage(12, 20);
        void Box(PixelImage target, int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) target.Set(x, y, new Color32(90, 90, 90));
        }
        Box(image, 2, 0, 6, 9);
        Box(image, 7, 10, 9, 19);
        Box(legs, 7, 10, 9, 19);
        Assert.Equal(1, SpriteWalk.Blobs(image));
        Assert.True(SpriteWalk.Loose(image, [legs]));
        Box(image, 6, 10, 6, 10);
        Assert.False(SpriteWalk.Loose(image, [legs]));
    }

    /// <summary>먼 다리를 지우면 가까운 다리를 베껴 그리므로, 뼈도 가까운 다리의 것이 된다(남은 옛 뼈로 돌려 어긋나지 않음).</summary>
    [Fact]
    public void ErasingAFarLegCopiesTheNearBones()
    {
        var image = Art("stride");
        var (rig, options, _) = Walk(image);
        foreach (var (far, near) in new[] { (RigPart.FarHind, RigPart.NearHind), (RigPart.FarFore, RigPart.NearFore) })
        {
            Assert.NotEqual(rig.Chain(near)!.Joints, rig.Chain(far)!.Joints);
            var cells = Enumerable.Range(0, image.Pixels.Length).Where(i => rig.Parts[i] == far).ToList();
            // 한 번에 지우든 조금씩 지우든, 다른 부위로 칠하든 같다
            foreach (var erased in new[] { rig.Paint(cells, RigPart.Body), rig.Paint(cells.Take(5), RigPart.Body).Paint(cells, RigPart.Body), rig.Paint(cells, RigPart.Tail) })
            {
                Assert.Equal(erased.Chain(near)!.Joints, erased.Chain(far)!.Joints);
                Assert.Equal(far, erased.Chain(far)!.Part);
            }
            Assert.Equal(rig.Chain(far)!.Joints, rig.Paint(cells.Take(5), RigPart.Body).Chain(far)!.Joints);
            Assert.True(SpriteWalk.Render(image, rig.Paint(cells, RigPart.Body), options).Check.Unreached == 0);
        }
    }

    /// <summary>다리가 닿지 않아 보폭을 모두 찾아보는 중에도 취소하면 바로 그만둔다.</summary>
    [Fact]
    public void SolvingStopsWhenCancelled()
    {
        var image = Art("big");
        var rig = RigAutoFit.Fit(image, RigKind.Quadruped, false)!;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => WalkGait.Solve(rig, new WalkOptions { Stride = 3, Frames = 32 }, image.GetOpaqueBounds().Bottom, new Dictionary<RigPart, FootContact>(), ct: cts.Token));
    }

    [Theory]
    [InlineData("leopard")]
    [InlineData("tiger")]
    [InlineData("hero")]
    public void PlantedFeetStayStillInTheWorld(string name)
    {
        // 검사기와 따로: 앞 프레임의 맨 아래 줄 픽셀을 나아간 만큼 옮겨 겹치면, 짚고 있는 발의 픽셀이 그대로 있어야 한다
        var image = Art(name);
        var (rig, _, walk) = Walk(image, o => o with { TailSwing = 0 });
        int row = image.GetOpaqueBounds().Bottom - 1 + walk.Origin.Y, n = walk.Images.Count;
        for (int k = 0; k < n; k++)
        {
            // 마지막 장 다음은 첫 장(한 주기만큼 나아감)
            int next = (k + 1) % n;
            var both = walk.Cycle.Planted[k].Intersect(walk.Cycle.Planted[next]).ToList();
            int move = walk.Cycle.Travel[next] - walk.Cycle.Travel[k] + (next == 0 ? walk.Cycle.Stride : 0);
            foreach (var part in both)
            {
                var joints = walk.Cycle.Poses[k].Chains[part];
                int from = (int)joints[^2].X - 3 + walk.Origin.X, to = (int)joints[^1].X + walk.Origin.X;
                int kept = Enumerable.Range(from, to - from + 1).Count(x => walk.Images[k].Get(x, row).A > 0 && walk.Images[next].Get(x - move, row).A > 0);
                Assert.True(kept > 0, $"{part} frame {k}");
            }
        }
        Assert.Equal(RigKind.Biped == rig.Kind ? 0 : 1, rig.Chains.Count(c => c.Part == RigPart.Tail));
    }

    [Theory]
    [InlineData("tiger")]
    [InlineData("hero")]
    [InlineData("stride")]
    public void LeftFacingIsTheExactMirror(string name)
    {
        var image = Art(name);
        var flipped = SpriteRig.Mirror(image);
        var (_, _, right) = Walk(image);
        var (rig, _, left) = Walk(flipped);
        Assert.True(rig.FacesLeft);
        Assert.Equal(right.Images.Count, left.Images.Count);
        for (int i = 0; i < right.Images.Count; i++) Assert.Equal(SpriteRig.Mirror(right.Images[i]).Pixels, left.Images[i].Pixels);
        Assert.Equal(right.Origin, left.Origin);
    }

    /// <summary>무릎을 높이 들거나 발을 엉덩이 쪽으로 접어도, 옷 밖으로 나온 허벅지·정강이가 몸에서 떨어지거나 끊기지 않고, 윗옷 색이 다리로 번지지 않는다.</summary>
    [Theory]
    [InlineData("hero-flat", 6, 1.8f, 0.24f, 2)]
    [InlineData("hero-flat", 31, 2.21f, 0.49f, 1)]
    [InlineData("hero-flat", 12, 2.87f, 0.52f, 0)]
    [InlineData("hero", 8, 1.8f, 0.6f, 2)]
    public void RaisedLegsStayWhole(string name, int frames, float stride, float lift, int bob)
    {
        var image = Art(name);
        var (_, _, run) = Move(image, RigMotion.Run, o => o with { Frames = frames, Stride = stride, Lift = lift, Bob = bob, ArmSwing = 0 });
        Assert.True(run.Check.Passed, run.Check.ToString());
        var shirt = RigArt.C("#B8433A");
        int lowest = Enumerable.Range(0, image.Height).Last(y => Enumerable.Range(0, image.Width).Any(x => image.Get(x, y) == shirt)) + run.Origin.Y;
        Assert.All(run.Images.Zip(run.Cycle.Poses), p => Assert.DoesNotContain(Enumerable.Range(0, p.First.Pixels.Length), i => p.First.Pixels[i] == shirt && i / p.First.Width > lowest + p.Second.BodyShift.Max()));
    }

    /// <summary>외곽선이 있는 그림은 옷에 가려진 허벅지를 채운 다리도 외곽선을 두르고, 다리에 섞인 윗옷 픽셀은 다리 색으로 바꾼다.</summary>
    [Theory]
    [InlineData("hero")]
    [InlineData("hero-flat")]
    public void WholeLegsReachTheHip(string name)
    {
        var image = Art(name);
        var rig = RigAutoFit.Fit(image, RigKind.Biped, false)!;
        var leg = RigLayers.Whole(image, rig, RigPart.NearHind, 0.3f);
        Assert.Equal(1, SpriteWalk.Blobs(leg));
        Assert.True(leg.GetOpaqueBounds().Top <= rig.Chain(RigPart.NearHind)!.Joints[0].Y, $"{leg.GetOpaqueBounds()}");
        Assert.DoesNotContain(RigArt.C("#B8433A"), leg.Pixels);
        if (RigLayers.OutlineColor(image) is not { } line) return;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (leg.Get(x, y).A > 0 && rig.Parts[y * image.Width + x] != RigPart.NearHind && (leg.Get(x - 1, y).A == 0 || leg.Get(x + 1, y).A == 0)) Assert.Equal(line, leg.Get(x, y));
    }

    [Fact]
    public void SettingsAreClampedAndNeverBreak()
    {
        foreach (string name in new[] { "leopard", "dog16", "hero", "chick" })
            foreach (var change in new Func<WalkOptions, WalkOptions>[]
            {
                o => o with { Frames = 4 }, o => o with { Frames = 32 }, o => o with { Stride = 3 }, o => o with { Stride = 0 }, o => o with { Lift = 1 }, o => o with { Lift = 0 },
                o => o with { Bob = 0 }, o => o with { Bob = 4 }, o => o with { TailSwing = 60, ArmSwing = 80 }, o => o with { FarShade = 0 }, o => o with { FarShade = 1 },
            })
            {
                var (_, options, walk) = Walk(Art(name), change);
                Assert.Equal(Math.Clamp(options.Frames, WalkOptions.MinFrames, WalkOptions.MaxFrames), walk.Images.Count);
                Assert.True(walk.Check.Passed, $"{name} {options} {walk.Check}");
            }
    }

    [Fact]
    public void AnyPictureEitherFitsOrSaysNo()
    {
        // 무작위 덩어리 그림: 예외 없이 못 맞춘다고 하거나, 맞추면 쉬는 자세가 원본과 같다
        var random = new Random(7);
        int fits = 0;
        for (int n = 0; n < 400; n++)
        {
            var image = new PixelImage(random.Next(1, 40), random.Next(1, 40));
            for (int b = random.Next(0, 9); b > 0; b--)
            {
                var c = new Color32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), random.Next(6) == 0 ? (byte)120 : (byte)255);
                int x0 = random.Next(image.Width), y0 = random.Next(image.Height), w = random.Next(1, 18), h = random.Next(1, 18);
                for (int y = y0; y < y0 + h; y++)
                    for (int x = x0; x < x0 + w; x++)
                        if (image.Contains(x, y)) image.Set(x, y, c);
            }
            var guessed = RigAutoFit.GuessKind(image);
            _ = RigAutoFit.GuessFacesLeft(image, guessed);
            foreach (var kind in new[] { RigKind.Quadruped, RigKind.Biped })
                foreach (bool left in new[] { false, true })
                {
                    if (RigAutoFit.Fit(image, kind, left) is not { } rig) continue;
                    fits++;
                    Assert.Equal(left, rig.FacesLeft);
                    Assert.All(rig.Chains, c => Assert.All(c.Joints, j => Assert.True(float.IsFinite(j.X) && float.IsFinite(j.Y), $"{n} {c.Part}")));
                    var walk = SpriteWalk.Render(image, rig, new WalkOptions { Frames = 6 });
                    Assert.Equal(0, walk.Check.NewColors);
                    var rest = SpriteWalk.RestPose(image, rig, 0.3f);
                    for (int i = 0; i < rest.Pixels.Length; i++) Assert.True(Color32.SameVisible(image.Pixels[i], rest.Pixels[i]), $"#{n} {kind} {left} at {i % image.Width},{i / image.Width}");
                }
        }
        Assert.True(fits > 100, $"{fits}");
    }

    /// <summary>넓은 투명 캔버스 한쪽의 작은 그림도 된다(확대 그림이 한도를 넘지 않음).</summary>
    [Theory]
    [InlineData(1821)]
    [InlineData(8189)]
    public void WideCanvasWorks(int width)
    {
        var cat = Art("leopard");
        var wide = new PixelImage(width, 50);
        for (int y = 0; y < cat.Height; y++)
            for (int x = 0; x < cat.Width; x++) wide.Set(x + 900, y, cat.Get(x, y));
        var (_, _, walk) = Walk(wide, o => o with { Frames = 4 });
        Assert.True(walk.Check.Passed);
        // 잘라 계산해도 프레임은 원래 캔버스, 자리와 자세는 좁은 캔버스에서 만든 것 그대로
        var (_, _, near) = Walk(cat, o => o with { Frames = 4 });
        Assert.Equal((width, 50), (walk.Images[0].Width, walk.Images[0].Height));
        for (int k = 0; k < 4; k++)
        {
            Assert.Equal(near.Cycle.Poses[k].Chains[RigPart.NearHind][0].X + 900, walk.Cycle.Poses[k].Chains[RigPart.NearHind][0].X, 3);
            Assert.Equal(width, walk.Cycle.Poses[k].BodyShift.Count);
            for (int y = 0; y < near.Images[k].Height; y++)
                for (int x = 0; x < near.Images[k].Width; x++)
                    Assert.Equal(near.Images[k].Get(x, y), walk.Images[k].Get(x - near.Origin.X + 900 + walk.Origin.X, y - near.Origin.Y + walk.Origin.Y));
        }
    }

    /// <summary>외곽선을 두른 짧은 발: 외곽선을 다듬으면서 발을 부스러기로 보고 지우지 않는다.</summary>
    [Fact]
    public void OutlinedStubFeetNeverVanish()
    {
        string[] rows = ["############", .. Enumerable.Repeat("#yyyyyyyyyy#", 7), "############", "..##....##.."];
        var image = new PixelImage(12, 10);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 12; x++) image.Set(x, y, rows[y][x] switch { '#' => RigArt.C("#1B1B26"), 'y' => RigArt.C("#FFD84A"), _ => default });
        var rig = RigAutoFit.Fit(image, RigKind.Biped, false)!;
        var walk = SpriteWalk.Render(image, rig, WalkOptions.For(RigKind.Biped, 1));
        Assert.True(walk.Check.Passed, walk.Check.ToString());
        foreach (var f in walk.Images)
        {
            int ground = walk.Origin.Y + 9;
            // 짚은 발이 늘 두 칸 넘게 땅에 있다
            Assert.True(Enumerable.Range(0, f.Width).Count(x => f.Get(x, ground).A > 0) >= 2);
        }
    }

    /// <summary>원래 떨어져 그려진 작은 조각을 다리로 칠해도 쉬는 자세는 원본 그대로다.</summary>
    [Fact]
    public void DetachedScrapsStayInTheRestPose()
    {
        var image = new PixelImage(10, 20);
        Array.Fill(image.Pixels, new Color32(90, 140, 200, 120));
        foreach (int count in new[] { 1, 2 })
        {
            var rig = RigEdit.Template(image, RigKind.Biped, false).Paint(Enumerable.Range(0, count), RigPart.NearHind);
            var rest = SpriteWalk.RestPose(image, rig, 0.3f);
            Assert.All(Enumerable.Range(0, rest.Pixels.Length), i => Assert.True(Color32.SameVisible(image.Pixels[i], rest.Pixels[i]), $"{i}"));
        }
    }

    /// <summary>정면을 보는 그림 옆에 칼이 있어도 그쪽 때문에 왼쪽을 본다고 하지 않는다.</summary>
    [Fact]
    public void PropsDoNotTurnTheCharacter()
    {
        var chick = Art("chick");
        foreach (bool flip in new[] { false, true })
        {
            var armed = new PixelImage(chick.Width + 6, chick.Height);
            for (int y = 0; y < chick.Height; y++)
            {
                for (int x = 0; x < chick.Width; x++) armed.Set(x, y, chick.Get(x, y));
                if (y < chick.Height - 2) armed.Set(chick.Width + 3, y, new Color32(200, 210, 230));
            }
            Assert.Equal(RigAutoFit.GuessFacesLeft(flip ? SpriteRig.Mirror(chick) : chick, RigKind.Biped), RigAutoFit.GuessFacesLeft(flip ? SpriteRig.Mirror(armed) : armed, RigKind.Biped));
        }
    }

    /// <summary>멀리 떨어진 점 하나가 있어 불투명 경계가 아주 넓어도 그림 크기 한도를 넘지 않는다.</summary>
    [Fact]
    public void FarAwaySpeckDoesNotBlowUpTheWorkArea()
    {
        var chick = Art("chick");
        var wide = new PixelImage(8189, 50);
        for (int y = 0; y < chick.Height; y++)
            for (int x = 0; x < chick.Width; x++) wide.Set(x, y, chick.Get(x, y));
        wide.Set(8188, 0, new Color32(10, 20, 30));
        var rig = RigAutoFit.Fit(wide, RigKind.Biped, false)!;
        var walk = SpriteWalk.Render(wide, rig, new WalkOptions { Frames = 4 });
        Assert.InRange(walk.Images[0].Width, 8189, 8300);
    }

    /// <summary>긴 팔을 크게 흔들어도 손끝이 작업 판 밖으로 잘리지 않는다.</summary>
    [Fact]
    public void LongArmsAreNotCutOff()
    {
        var image = new PixelImage(128, 96);
        var (gray, red) = (new Color32(120, 120, 130), new Color32(220, 40, 40));
        void Box(int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) image.Set(58 + x, 16 + y, c);
        }
        Box(0, 0, 8, 62, gray);
        Box(9, 10, 11, 58, gray);
        Box(9, 56, 11, 58, red);
        Box(2, 63, 3, 63, gray);
        Box(6, 63, 7, 63, gray);
        var arm = Cells(image, (x, y) => x - 58 is >= 9 and <= 11 && y - 16 is >= 10 and <= 58);
        var rig = RigAutoFit.Fit(image, RigKind.Biped, false)!.Paint(arm, RigPart.NearFore).Trace(RigPart.NearFore);
        var walk = SpriteWalk.Render(image, rig, new WalkOptions { Frames = 8, ArmSwing = 60 });
        Assert.All(walk.Images, f => Assert.InRange(f.Pixels.Count(c => c == red), 6, 14));
    }

    /// <summary>두 다리 폭이 같아도 발끝이 나온 쪽을 본다(뒤집으면 반대쪽).</summary>
    [Fact]
    public void EqualLegsStillShowWhereTheToesPoint()
    {
        string[] left = [.. Enumerable.Repeat("..XXXXXXXX", 10), .. Enumerable.Repeat("..XX....XX", 9), "XXXX..XXXX"];
        // 다리와 폭이 같은 물건을 들었다
        string[] right = [.. Enumerable.Repeat("XXXXXXXX........", 9), "XXXXXXXXXXXXXXXX", .. Enumerable.Repeat("XX....XX......XX", 8), "XX....XX........", "XXXX..XXXX......"];
        // 두 신발이 맞닿았다
        string[] touching =
        [
            "......XXXXXX....", ".....XXXXXXXX...", "....XXXXXXXXXX..", "....XXXXXXXXXX..", "....XXXXXXXXXX..", "..XXXXXXXXXXXX..", "...XXXXXXXXXXX..", "....XXXXXXXXX...",
            ".....XXXXXXX....", ".......XXXX.....", "......XXXXXXX...", ".....XXXXXXXXX..", ".....XXXXXXXXXX.", ".....XXXXXXXXXX.", ".....XXXXXXXXXX.", ".....XXXXXXXXX..",
            ".....XXXXXXXX...", ".....XXXXXXXX...", ".....XXX..XXX...", ".....XXX..XXX...", ".....XXX..XXX...", ".....XXX..XXX...", "...XXXXXXXXXX...", "....XXX..XXX....",
        ];
        // 앞뒤 다리 굵기도 다르다
        string[] uneven = [.. touching[..18], .. Enumerable.Repeat(".....XXXX.XXX...", 4), "...XXXXXXXXXXX..", "....XXXX.XXXX..."];
        foreach (var (rows, facesLeft) in new[] { (left, true), (right, false), (touching, true), (uneven, true) })
        {
            var image = new PixelImage(rows[0].Length, rows.Length);
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                    if (rows[y][x] == 'X') image.Set(x, y, new Color32(80, 80, 90));
            Assert.Equal(facesLeft, RigAutoFit.GuessFacesLeft(image, RigKind.Biped));
            Assert.Equal(!facesLeft, RigAutoFit.GuessFacesLeft(SpriteRig.Mirror(image), RigKind.Biped));
        }
    }

    /// <summary>그림 크기 한도에 꽉 찬 캔버스에서도 캔버스 안의 발끝은 잘리지 않는다.</summary>
    [Fact]
    public void FeetAtTheSizeLimitStayWhole()
    {
        const int w = PixelImage.MaxSize;
        var image = new PixelImage(w, 10);
        var gray = new Color32(90, 90, 100);
        image.Set(0, 0, gray);
        for (int y = 0; y < 9; y++)
            for (int x = w - 13; x <= w - 2; x++) image.Set(x, y, gray);
        foreach (int x in new[] { w - 11, w - 10 }) image.Set(x, 9, gray);
        foreach (int x in new[] { w - 3, w - 2 }) image.Set(x, 9, new Color32(200, 200, 210));
        var walk = SpriteWalk.Render(image, RigAutoFit.Fit(image, RigKind.Biped, false)!, new WalkOptions { Frames = 4 });
        Assert.Equal(0, walk.Check.Slips);
        Assert.Equal(w, walk.Images[0].Width);
        Assert.Equal(new Color32(200, 200, 210), walk.Images[0].Get(w - 1, walk.Origin.Y + 9));
    }

    /// <summary>다리를 모두 몸으로 칠하면 걷는다고 하지 않는다.</summary>
    [Fact]
    public void NoLegsIsNotAWalk()
    {
        var (rig, options, _) = Walk(Art("hero"));
        var none = rig.Paint(Enumerable.Range(0, rig.Parts.Count).Where(i => rig.Parts[i] is RigPart.NearHind or RigPart.FarHind), RigPart.Body);
        var check = SpriteWalk.Render(Art("hero"), none, options).Check;
        Assert.Equal(options.Frames, check.Airborne);
        Assert.False(check.Passed);
    }

    /// <summary>사이가 끊긴 두 덩어리는 한쪽이 조금 튀어나와도 네발 동물이 아니다.</summary>
    [Fact]
    public void SplitBlocksWithAStubAreNotAnAnimal()
    {
        string[] rows = ["XXX.XX", "XX..XX", "XX..XX", "XX..XX", "XX..XX", "XX..XX"];
        var image = new PixelImage(6, 6);
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 6; x++)
                if (rows[y][x] == 'X') image.Set(x, y, new Color32(80, 80, 90));
        Assert.Null(RigAutoFit.Fit(image, RigKind.Quadruped, false));
    }

    /// <summary>원본에 없던 한 칸 구멍이 걷는 동안 생기지 않는다.</summary>
    [Theory]
    [InlineData("hero")]
    [InlineData("dog16")]
    [InlineData("tiger")]
    public void NoPinholesAppear(string name)
    {
        var (_, _, walk) = Walk(Art(name));
        for (int k = 0; k < walk.Images.Count; k++)
        {
            var f = walk.Images[k];
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                    Assert.False(f.Get(x, y).A == 0 && f.Get(x - 1, y).A > 0 && f.Get(x + 1, y).A > 0 && f.Get(x, y - 1).A > 0 && f.Get(x, y + 1).A > 0, $"{name} {k} {x},{y}");
        }
    }

    /// <summary>홀수 보폭: 주기가 넘어갈 때도 짚은 발이 제자리다(착지 자리를 주기마다 다르게 반올림하지 않음).</summary>
    [Fact]
    public void OddStridesDoNotSlipAcrossTheLoop()
    {
        var parts = new RigPart[10 * 10];
        parts[93] = RigPart.NearHind;
        Vector2[] leg = [new(5, 0), new(6, 4), new(3, 9), new(5, 9)];
        var rig = new SpriteRig { Kind = RigKind.Biped, Width = 10, Height = 10, Parts = parts, BodyUnder = new bool[100], Chains = [new(RigPart.NearHind, leg), new(RigPart.FarHind, leg)] };
        for (int frames = 4; frames <= 16; frames++)
            for (float stride = 0.3f; stride < 1.2f; stride += 0.1f)
            {
                var cycle = WalkGait.Solve(rig, new WalkOptions { Frames = frames, Stride = stride, Bob = 0 }, 10, new Dictionary<RigPart, FootContact>());
                for (int k = 0; k < frames; k++)
                {
                    int next = (k + 1) % frames, move = cycle.Travel[next] - cycle.Travel[k] + (next == 0 ? cycle.Stride : 0);
                    foreach (var part in cycle.Planted[k].Intersect(cycle.Planted[next]))
                        Assert.Equal(cycle.Poses[k].Chains[part][^1].X - move, cycle.Poses[next].Chains[part][^1].X, 3);
                }
            }
    }

    /// <summary>반투명 그림: 베낀 먼 다리와 겹쳐도 진해지지 않고 원본에 있는 색만 나온다.</summary>
    [Fact]
    public void TranslucentPicturesKeepTheirColors()
    {
        var image = Art("hero");
        for (int i = 0; i < image.Pixels.Length; i++)
            if (image.Pixels[i].A > 0) image.Pixels[i] = image.Pixels[i].WithAlpha(120);
        var (rig, _, walk) = Walk(image, o => o with { FarShade = 0 });
        Assert.True(walk.Check.Passed, walk.Check.ToString());
        Assert.Equal([120], walk.Images.SelectMany(f => f.Pixels).Where(c => c.A > 0).Select(c => c.A).Distinct());
        Assert.Equal(image.Pixels, SpriteWalk.RestPose(image, rig, 0).Pixels);
    }

    /// <summary>떨어진 두 덩어리는 어디에 놓여도 네발 동물이 아니다.</summary>
    [Fact]
    public void TwoSeparateBlocksAreNotAnAnimal()
    {
        foreach (int top in new[] { 0, 1 })
        {
            var image = new PixelImage(6, 6 + top);
            for (int y = top; y < image.Height; y++)
                foreach (int x in new[] { 0, 1, 4, 5 }) image.Set(x, y, new(10, 20, 30));
            Assert.Equal(RigKind.Biped, RigAutoFit.GuessKind(image));
            Assert.Null(RigAutoFit.Fit(image, RigKind.Quadruped, false));
        }
    }

    /// <summary>벌린 걸음으로 그린 그림도 두 다리가 같은 만큼 앞뒤로 벌어진다(한쪽 자세가 걸음에 남지 않음).</summary>
    [Theory]
    [InlineData("stride")]
    [InlineData("leopard")]
    public void BothLegsOfAPairSwingEqually(string name)
    {
        var (_, _, walk) = Walk(Art(name));
        foreach (var (near, far) in new[] { (RigPart.NearHind, RigPart.FarHind), (RigPart.NearFore, RigPart.FarFore) })
        {
            var gap = walk.Cycle.Poses.Select(p => p.Chains[near][^2].X - p.Chains[far][^2].X).ToList();
            Assert.InRange(MathF.Abs(gap.Max() + gap.Min()), 0, 2);
        }
    }

    /// <summary>외곽선을 두른 그림은 걷는 동안에도 안쪽 색이 배경에 바로 닿지 않는다(발바닥 아래 땅은 빼고).</summary>
    [Theory]
    [InlineData("outline")]
    [InlineData("tiger")]
    [InlineData("hero")]
    public void OutlinesStayClosed(string name)
    {
        var image = Art(name);
        var (_, _, walk) = Walk(image);
        int ground = image.GetOpaqueBounds().Bottom + walk.Origin.Y;
        float Light(Color32 c) => 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;
        foreach (var f in walk.Images)
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                    if (f.Get(x, y) is { A: > 0 } c && Light(c) > 60 && f.Contains(x - 1, y) && f.Contains(x + 1, y))
                        Assert.False(f.Get(x - 1, y).A == 0 || f.Get(x + 1, y).A == 0 || y > 0 && f.Get(x, y - 1).A == 0 || y + 1 < ground && f.Get(x, y + 1).A == 0, $"{x},{y}");
    }

    /// <summary>손은 팔과 함께: 사람의 손 색 픽셀이 다리가 아니라 팔에 속한다.</summary>
    [Theory]
    [InlineData("hero")]
    [InlineData("hero-flat")]
    public void HandsBelongToTheArm(string name)
    {
        var image = Art(name);
        var (rig, _, _) = Walk(image);
        var skin = Enumerable.Range(0, image.Pixels.Length).Where(i => image.Pixels[i] == RigArt.C("#F0BE94") && i / image.Width > 0.5f * image.Height).ToList();
        Assert.NotEmpty(skin);
        Assert.All(skin, i => Assert.Equal(RigPart.NearFore, rig.Parts[i]));
    }

    /// <summary>발만 그려진 병아리: 발 픽셀이 프레임마다 그대로 두 쪽 다 보인다.</summary>
    [Fact]
    public void StubFeetNeverVanish()
    {
        var image = Art("chick");
        var foot = image.Get(2, 9);
        int mouth = image.Pixels.Count(c => c == foot) - 4;
        foreach (var f in Walk(image).Walk.Images)
        {
            Assert.InRange(f.Pixels.Count(c => c == foot) - mouth, 4, 7);
            // 발은 두 군데 따로(한쪽이 커져 다른 쪽이 없어진 것을 가리지 않게) — 부리 아래에서 이어진 열 묶음
            var feet = Enumerable.Range(0, f.Width).Where(x => Enumerable.Range(f.Height / 2 + 2, f.Height - f.Height / 2 - 2).Any(y => f.Get(x, y) == foot)).ToList();
            Assert.Equal(2, feet.Count(x => !feet.Contains(x - 1)));
        }
    }

    /// <summary>다리에 없는 색의 배는 걷는 동안 다리에 덮이지 않는다.</summary>
    [Fact]
    public void WhiteBellyDoesNotFlicker()
    {
        var image = Art("dog16");
        var white = RigArt.C("#F2DDB8");
        foreach (var f in Walk(image).Walk.Images) Assert.Equal(4, f.Pixels.Count(c => c == white));
    }

    [Fact]
    public void TwoBoneReachIsExact()
    {
        foreach (int bend in new[] { -1, 1 })
            for (float x = -6; x <= 6; x += 1.5f)
            {
                var (knee, reached) = WalkGait.Bend(new(10, 0), new(10 + x, 7), 5, 6, bend);
                Assert.True(reached);
                Assert.Equal(5, Vector2.Distance(new(10, 0), knee), 3);
                Assert.Equal(6, Vector2.Distance(knee, new(10 + x, 7)), 3);
                // 무릎은 엉덩이–발목 선의 정해진 쪽에
                Assert.Equal(bend, MathF.Sign((knee.X - 10) * 7 - knee.Y * x));
            }
        Assert.False(WalkGait.Bend(default, new(0, 20), 5, 6, 1).Reached);
    }

    private static IEnumerable<int> Cells(PixelImage image, Func<int, int, bool> where)
        => Enumerable.Range(0, image.Pixels.Length).Where(i => where(i % image.Width, i / image.Width));

    [Fact]
    public void EditingKeepsTheRestPoseAndTheWalk()
    {
        foreach (string name in new[] { "leopard", "tiger", "hero", "chick", "two-legs" })
            foreach (bool flip in new[] { false, true })
            {
                var image = flip ? SpriteRig.Mirror(Art(name)) : Art(name);
                var (rig, options, _) = Walk(image);
                foreach (var part in Enum.GetValues<RigPart>().Where(p => p is not (RigPart.None or RigPart.Body)))
                {
                    // 부위 하나를 모두 지우거나(몸으로), 다리 아래 절반을 그 부위로 칠한다
                    var box = image.GetOpaqueBounds();
                    foreach (var edited in new[]
                    {
                        rig.Paint(Enumerable.Range(0, image.Pixels.Length).Where(i => rig.Parts[i] == part), RigPart.Body),
                        rig.Paint(Cells(image, (x, y) => y > box.Top + 0.7f * box.Height && x > box.Left + box.Width / 2), part).Trace(part),
                        rig.Paint(Cells(image, (x, y) => x < box.Left + 3), part).Trace(part),
                        rig.PaintUnder(Cells(image, (x, y) => true), true),
                        rig.MoveJoint(part, 1, new(3, 4)),
                    })
                    {
                        var walk = SpriteWalk.Render(image, edited, options);
                        Assert.Equal(0, walk.Check.NewColors);
                        var rest = SpriteWalk.RestPose(image, edited, options.FarShade);
                        for (int i = 0; i < rest.Pixels.Length; i++) Assert.True(Color32.SameVisible(image.Pixels[i], rest.Pixels[i]), $"{name} {part} {i % image.Width},{i / image.Width}");
                    }
                }
            }
    }

    [Fact]
    public void PaintedTailAndFarLegGetBones()
    {
        // 꼬리를 몸으로 되돌렸다가 다시 칠하면 몸에서 끝으로 가는 뼈가 생긴다
        var image = Art("leopard");
        var (rig, _, _) = Walk(image);
        var tail = Enumerable.Range(0, image.Pixels.Length).Where(i => rig.Parts[i] == RigPart.Tail).ToList();
        var bare = rig.Paint(tail, RigPart.Body) with { Chains = [.. rig.Chains.Where(c => c.Part != RigPart.Tail)] };
        var again = bare.Paint(tail, RigPart.Tail).Trace(RigPart.Tail).Chain(RigPart.Tail);
        Assert.NotNull(again);
        Assert.True(again!.Joints[0].X > again.Joints[^1].X && again.Joints[0].Y < again.Joints[^1].Y);
        // 먼 다리는 가까운 다리와 따로 제 가운데 선에
        var far = Enumerable.Range(0, image.Pixels.Length).Where(i => rig.Parts[i] == RigPart.FarFore).ToList();
        var copied = rig.Paint(far, RigPart.Body).With(rig.Chain(RigPart.NearFore)! with { Part = RigPart.FarFore });
        var traced = copied.Paint(far, RigPart.FarFore).Trace(RigPart.FarFore).Chain(RigPart.FarFore)!;
        Assert.InRange(traced.Joints[^2].X, rig.Chain(RigPart.FarFore)!.Joints[^2].X - 1.5f, rig.Chain(RigPart.FarFore)!.Joints[^2].X + 1.5f);
    }

    [Fact]
    public void GuessedBonesStillWalk()
    {
        foreach (string name in new[] { "leopard", "hero", "dog16", "chick" })
            foreach (var kind in new[] { RigKind.Quadruped, RigKind.Biped })
                foreach (bool left in new[] { false, true })
                {
                    var image = Art(name);
                    var rig = RigEdit.Template(image, kind, left);
                    Assert.Equal((kind, left), (rig.Kind, rig.FacesLeft));
                    var walk = SpriteWalk.Render(image, rig, new WalkOptions());
                    Assert.Equal((0, 0), (walk.Check.NewColors, walk.Check.Unreached));
                }
    }
}
