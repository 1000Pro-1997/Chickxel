using System.Text.Json.Nodes;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>VFX 움직임: 리본, 거리 방출, 효과 회전, 잔상, 방출 끄기, 꼬리 길이, 움직임 길, 새 JSON 키.</summary>
public class VfxMotionTests
{
    private static VfxEmitter Emitter(string name = "E", double life = 10) => new()
    {
        Name = name,
        Rate = 0,
        Lifetime = new(life),
        Speed = new(0),
        Spread = 0,
        MaxParticles = 1000,
        ColorOverLife = VfxGradient.Solid(Color32.White),
    };

    private static VfxEmitter RibbonEmitter(double life = 0.2, double width = 10) => new()
    {
        Name = "R",
        Kind = VfxEmitterKind.Ribbon,
        TrailLifetime = life,
        TrailWidth = width,
        ColorOverLife = VfxGradient.Solid(Color32.White),
    };

    private static VfxEffect Effect(bool loop, double duration, params VfxEmitter[] emitters)
        => new() { Loop = loop, Duration = duration, Emitters = [.. emitters] };

    /// <summary>프레임마다 효과를 (vx, vy) px/s로 옮기며 <paramref name="seconds"/>초.</summary>
    private static void Move(VfxSimulation sim, double seconds, double vx, double vy = 0, double frame = 1.0 / 60)
    {
        int n = (int)Math.Round(seconds / frame);
        for (int i = 0; i < n; i++)
        {
            sim.OriginX += vx * frame;
            sim.OriginY += vy * frame;
            sim.Step(frame);
        }
    }

    private static int PaintedRows(PixelImage img, int x)
    {
        int n = 0;
        for (int y = 0; y < img.Height; y++)
            if (img[x, y].A != 0) n++;
        return n;
    }

    [Fact]
    public void Ribbon_CoversTheLastTrailLifetime_WidthTapersToTheTail_ThenAgesOut()
    {
        var fx = Effect(true, 1, RibbonEmitter(life: 0.2, width: 10));
        var sim = new VfxSimulation(fx);
        Move(sim, 0.5, vx: 100); // 머리 x = 50, 끝 x = 30
        var img = new PixelImage(100, 40);
        sim.Render(img, 50, 0); // 월드 x = 화면 x, 월드 y 0 = 화면 20
        var cols = Enumerable.Range(0, 100).Where(x => PaintedRows(img, x) > 0).ToList();
        Assert.InRange(cols.Min(), 29, 31);
        Assert.InRange(cols.Max(), 49, 50);
        Assert.InRange(PaintedRows(img, 49), 9, 11);
        Assert.InRange(PaintedRows(img, 40), 4, 6);
        Assert.InRange(PaintedRows(img, 31), 1, 2);
        Assert.Equal(0, img[45, 10].A);
        var b = sim.Bounds();
        Assert.InRange(b.MinX, 20, 31); // 끝을 자를 마지막 점까지(조금 넉넉하게)
        Assert.InRange(b.MaxX, 50, 56);

        // 멈추고 방출을 끄면 리본 길이만큼 지나 사라진다
        sim.Emitting = false;
        Move(sim, 0.1, vx: 0);
        Assert.True(sim.RibbonPointCount(0) > 0);
        Assert.False(sim.Finished);
        Move(sim, 0.15, vx: 0);
        Assert.Equal(0, sim.RibbonPointCount(0));
        Assert.True(sim.Finished);
        sim.Render(img, 50, 0);
        Assert.True(img.IsBlank());
    }

    [Fact]
    public void Ribbon_FollowsTheRotatedOffset_SmoothlyWithinOneStep()
    {
        var e = RibbonEmitter(life: 1);
        e.Shape = new VfxShape { OffsetX = 20 };
        var sim = new VfxSimulation(Effect(true, 1, e));
        sim.Step(1.0 / 60);
        sim.OriginRotation = 90;
        sim.Step(1.0 / 60); // 한 걸음에 90° — 걸음을 잘게 나눠 칼끝이 호를 그린다
        int n = sim.RibbonPointCount(0);
        Assert.True(n >= 8, $"{n} points");
        for (int k = 0; k < n; k++)
        {
            var (x, y, _) = sim.RibbonPoint(0, k);
            Assert.Equal(20, Math.Sqrt(x * x + y * y), 6);
        }
        var head = sim.RibbonPoint(0, n - 1);
        Assert.Equal(0, head.X, 6);
        Assert.Equal(20, head.Y, 6);
    }

    [Fact]
    public void Teleport_BreaksTheRibbon_AndEmitsNothingByDistance()
    {
        var dust = Emitter("D");
        dust.RateOverDistance = 1;
        var fx = Effect(true, 1, RibbonEmitter(life: 1), dust);
        var sim = new VfxSimulation(fx);
        Move(sim, 0.2, vx: 100); // 20px
        sim.Teleport(-200, 0, 0);
        sim.Step(1.0 / 60);
        Assert.InRange(sim.ParticlesOf(1).Length, 19, 21);
        var img = new PixelImage(400, 20);
        sim.Render(img, 0, 0); // 월드 x −200 = 화면 0
        // 옛 자리(0~20)와 새 자리 사이(−190~−10)는 비어 있다
        for (int x = 20; x < 180; x++) Assert.Equal(0, PaintedRows(img, x));
    }

    [Fact]
    public void RateOverDistance_EmitsDistanceTimesRate()
    {
        var e = Emitter();
        e.RateOverDistance = 0.5;
        var sim = new VfxSimulation(Effect(true, 1, e));
        Move(sim, 1, vx: 120, vy: 160); // 200px
        Assert.InRange(sim.ParticleCount, 99, 101);
        Move(sim, 0.5, vx: 0);
        Assert.InRange(sim.ParticleCount, 99, 101);
    }

    [Fact]
    public void RateOverDistance_SpreadsSpawnsEvenlyAlongOneLongStep()
    {
        var e = Emitter();
        e.RateOverDistance = 0.2;
        var sim = new VfxSimulation(Effect(true, 1, e));
        sim.OriginX = 100;
        sim.Step(1.0 / 60);
        var xs = sim.ParticlesOf(0).ToArray().Select(p => p.X).Order().ToArray();
        Assert.Equal(20, xs.Length);
        for (int i = 0; i < xs.Length; i++) Assert.Equal(5 * (i + 1), xs[i], 6);
    }

    [Fact]
    public void OriginRotation_RotatesDirectionShapeAndLocalParticles_GravityStaysWorld()
    {
        var world = Emitter("W");
        world.Bursts = [new(0, 1)];
        world.Direction = 0;
        world.Speed = new(100);
        var local = Emitter("L");
        local.Bursts = [new(0, 1)];
        local.WorldSpace = false;
        local.Shape = new VfxShape { OffsetX = 10 };
        var sim = new VfxSimulation(Effect(false, 2, world, local));
        sim.Teleport(0, 0, 90);
        sim.Step(1);
        var w = sim.ParticlesOf(0)[0];
        Assert.Equal(0, w.X, 6);
        Assert.Equal(100, w.Y, 6);

        var img = new PixelImage(41, 41);
        sim.Render(img, 0, 0); // 월드 (0,0) = 화면 (20,20)
        Assert.NotEqual(0, img[20, 10].A); // 따라 도는 파티클: 월드 (0, 10)
        sim.OriginRotation = 180;
        sim.Step(0.01);
        sim.Render(img, 0, 0);
        Assert.NotEqual(0, img[10, 20].A); // 월드 (−10, 0)

        // 따라 도는 방출기의 중력은 월드 아래로
        var g = Emitter("G");
        g.Bursts = [new(0, 1)];
        g.WorldSpace = false;
        g.GravityY = -100;
        var sim2 = new VfxSimulation(Effect(false, 2, g));
        sim2.Teleport(0, 0, 90);
        sim2.Step(1);
        var p = sim2.ParticlesOf(0)[0];
        Assert.Equal(-100, p.Vx, 6); // 효과 기준 −x = 돌린 뒤 월드 −y
        Assert.Equal(0, p.Vy, 6);
    }

    private static VfxActorFrame Frame(Color32 c, double pivX = 0, double pivY = 2, double scaleX = 1)
    {
        var img = new PixelImage(4, 2);
        img.Pixels.AsSpan().Fill(c);
        return new VfxActorFrame(img, pivX, pivY, 0, scaleX, 1);
    }

    [Fact]
    public void ActorParticles_KeepTheirBirthFrame_UsePivotAndFlip_AndNeedAnActor()
    {
        var e = Emitter();
        e.Texture = VfxBuiltinTextures.Actor;
        e.Rate = 10;
        var sim = new VfxSimulation(Effect(true, 1, e));
        sim.Step(0.5);
        Assert.Equal(0, sim.ParticleCount);

        var red = Frame(new Color32(255, 0, 0));
        sim.Actor = red;
        sim.Step(0.15);
        Assert.True(sim.ParticleCount >= 1);
        var green = Frame(new Color32(0, 255, 0));
        sim.Actor = green;
        sim.Step(0.3);
        var ps = sim.ParticlesOf(0).ToArray();
        Assert.Same(red, ps[0].Actor);
        Assert.Same(green, ps[^1].Actor);

        // 한 장만: 중심점 = 왼쪽 아래 → 월드 x 0~4, y 0~2. 뒤집으면 x −4~0
        var one = Emitter();
        one.Texture = VfxBuiltinTextures.Actor;
        one.Bursts = [new(0, 1)];
        var s1 = new VfxSimulation(Effect(false, 1, one)) { Actor = red };
        s1.Step(0.01);
        var img = new PixelImage(20, 20);
        s1.Render(img, 0, 0); // 월드 (0,0) = 화면 (10,10)
        Assert.Equal(8, img.Pixels.Count(c => c.A != 0));
        Assert.Equal(new Color32(255, 0, 0), img[10, 8]);
        Assert.Equal(new Color32(255, 0, 0), img[13, 9]);

        var s2 = new VfxSimulation(Effect(false, 1, one)) { Actor = Frame(new Color32(255, 0, 0), scaleX: -1) };
        s2.Step(0.01);
        s2.Render(img, 0, 0);
        Assert.Equal(8, img.Pixels.Count(c => c.A != 0));
        Assert.NotEqual(0, img[6, 8].A);
        Assert.NotEqual(0, img[9, 9].A);
        Assert.Equal(new VfxBounds(-4, 0, 0, 2), s2.Bounds());
    }

    [Fact]
    public void TexturePivot_PlacesThatTexelOnTheParticle()
    {
        var img = new PixelImage(3, 3);
        img.Pixels.AsSpan().Fill(Color32.White);
        var tex = VfxTexture.FromFrames("t", "t", [img]);
        tex.PivotX = 0;
        tex.PivotY = 0;
        var e = Emitter();
        e.Texture = "t";
        e.Bursts = [new(0, 1)];
        var fx = Effect(false, 1, e);
        fx.Textures.Add(tex);
        var sim = new VfxSimulation(fx);
        sim.Step(0.01);
        var target = new PixelImage(10, 10);
        sim.Render(target, 0, 0); // 월드 (0,0) = 화면 (5,5): 그림은 x 5~7, y 5~7
        Assert.Equal(9, target.Pixels.Count(c => c.A != 0));
        Assert.NotEqual(0, target[5, 5].A);
        Assert.NotEqual(0, target[7, 7].A);
        Assert.Equal(new VfxBounds(0, -3, 3, 0), sim.Bounds());
    }

    [Fact]
    public void EmittingOff_StopsAllEmission_LiveParticlesAgeOut_LoopThenFinishes()
    {
        var e = Emitter(life: 0.5);
        e.Rate = 50;
        e.RateOverDistance = 1;
        e.Bursts = [new(0, 5)];
        var sim = new VfxSimulation(Effect(true, 0.2, e));
        Move(sim, 0.3, vx: 50);
        int alive = sim.ParticleCount;
        Assert.True(alive > 20);
        sim.Emitting = false;
        Move(sim, 0.2, vx: 50);
        Assert.InRange(sim.ParticleCount, 1, alive);
        Assert.False(sim.Finished);
        Move(sim, 0.35, vx: 50);
        Assert.Equal(0, sim.ParticleCount);
        Assert.True(sim.Finished);
        sim.Emitting = true;
        Assert.False(sim.Finished);
    }

    [Fact]
    public void TailSeconds_IsTheLongestLifeIncludingSubEmittersAndRibbons()
    {
        var parent = Emitter("P", life: 1.2);
        parent.Lifetime = new(0.5, 1.2);
        parent.SubEmitter = "C";
        var child = Emitter("C", life: 0.4);
        var fx = Effect(false, 1, parent, child);
        Assert.Equal(1.6, VfxSimulation.TailSeconds(fx), 9);
        parent.SubTrigger = VfxSubTrigger.Birth;
        Assert.Equal(1.2, VfxSimulation.TailSeconds(fx), 9);
        fx.Emitters.Add(RibbonEmitter(life: 2));
        Assert.Equal(2, VfxSimulation.TailSeconds(fx), 9);
    }

    [Fact]
    public void MotionPath_StepsAlongThePath_AndWrapsWithoutDistanceBursts()
    {
        var e = Emitter();
        e.RateOverDistance = 0.25;
        var sim = new VfxSimulation(Effect(true, 1, e));
        double period = VfxMotionPath.Period(VfxMotion.Dash);
        for (int i = 0; i < 24; i++) VfxMotionPath.Step(sim, VfxMotion.Dash, 32, period * 2 / 24);
        // 바퀴마다 3·32px를 대시 — 처음 자리로 돌아가는 순간 이동은 세지 않음
        Assert.InRange(sim.ParticleCount, 2 * 24 - 1, 2 * 24 + 1);
        var end = VfxMotionPath.At(VfxMotion.Dash, sim.Time, 32);
        Assert.Equal(end.X, sim.OriginX, 6);

        var circle = VfxMotionPath.At(VfxMotion.Circle, VfxMotionPath.Period(VfxMotion.Circle) / 4, 32);
        Assert.Equal(0, circle.X, 6);
        Assert.Equal(32, circle.Y, 6);
        Assert.Equal(180, circle.Rot, 6);
        Assert.Equal((0, 0, 0), VfxMotionPath.At(VfxMotion.None, 3, 32));
    }

    [Fact]
    public void SteppingAndRendering_AllocateNothingOnceWarm()
    {
        var ribbon = RibbonEmitter(life: 0.3);
        var actor = Emitter("A", life: 0.3);
        actor.Texture = VfxBuiltinTextures.Actor;
        actor.RateOverDistance = 0.2;
        var sparks = Emitter("S", life: 0.4);
        sparks.Rate = 40;
        sparks.Trail = true;
        sparks.WorldSpace = false;
        sparks.Speed = new(30);
        var sim = new VfxSimulation(Effect(true, 1, ribbon, actor, sparks)) { Actor = VfxPreviewCharacter.Pose(VfxFacing.East, 0) };
        var img = new PixelImage(160, 160);
        for (int i = 0; i < 60; i++)
        {
            VfxMotionPath.Step(sim, VfxMotion.Circle, 32, 1.0 / 30);
            sim.Render(img, 0, 0);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 60; i++)
        {
            VfxMotionPath.Step(sim, VfxMotion.Circle, 32, 1.0 / 30);
            sim.Render(img, 0, 0);
            sim.Bounds();
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.False(img.IsBlank());
    }

    [Fact]
    public void Bake_WithPathAndActor_DrawsTheMovingEffect()
    {
        var actor = Emitter("A", life: 0.3);
        actor.Texture = VfxBuiltinTextures.Actor;
        actor.RateOverDistance = 0.1;
        var fx = Effect(true, 1, actor);
        Assert.All(VfxSheetBake.Bake(fx, new VfxBakeOptions { Fps = 12 }).Frames, f => Assert.True(f.IsBlank()));
        var r = VfxSheetBake.Bake(fx, new VfxBakeOptions { Fps = 12, Path = VfxMotion.Dash, Character = true });
        Assert.Equal(12, r.Frames.Count);
        Assert.Contains(r.Frames, f => !f.IsBlank());
        Assert.True(r.FrameWidth >= 3 * VfxMotionPath.DefaultSize, $"{r.FrameWidth}");
    }

    [Fact]
    public void Json_RoundtripsNewKeys_AndOldFilesReadUnchanged()
    {
        var img = new PixelImage(4, 4);
        img[1, 1] = Color32.White;
        var tex = VfxTexture.FromFrames("t", "t", [img]);
        tex.PivotX = 1.5;
        tex.PivotY = 3;
        var ribbon = RibbonEmitter();
        var actor = Emitter("A");
        actor.Texture = VfxBuiltinTextures.Actor;
        actor.RateOverDistance = 0.25;
        var plain = Emitter("P");
        plain.Texture = "t";
        var fx = Effect(true, 1, ribbon, actor, plain);
        fx.Textures.Add(tex);
        fx.PreviewMotion = VfxMotion.Walk;

        string json = VfxJson.Serialize(fx);
        var warnings = new List<string>();
        var back = VfxJson.Parse(json, warnings)!;
        Assert.Empty(warnings);
        Assert.Equal(json, VfxJson.Serialize(back));
        Assert.Equal(VfxEmitterKind.Ribbon, back.Emitters[0].Kind);
        Assert.Equal(VfxMotion.Walk, back.PreviewMotion);
        Assert.Equal(VfxMotion.Walk, back.Clone().PreviewMotion);
        Assert.Equal(VfxBuiltinTextures.Actor, back.Emitters[1].Texture);
        Assert.Equal(0.25, back.Emitters[1].RateOverDistance);
        Assert.Equal((1.5, 3.0), (back.Textures[0].PivotX, back.Textures[0].PivotY));
        VfxAssetFormat.Validate(fx);

        // 중심점이 없으면 키도 없다, 옛 파일(새 키 없음)은 기본값으로
        var root = JsonNode.Parse(json)!.AsObject();
        foreach (var e in root["emitters"]!.AsArray())
        {
            e!.AsObject().Remove("kind");
            e.AsObject().Remove("rateOverDistance");
        }
        root.Remove("previewMotion");
        var t0 = root["textures"]![0]!.AsObject();
        t0.Remove("pivotX");
        t0.Remove("pivotY");
        var old = VfxJson.Read(root, warnings);
        Assert.Empty(warnings);
        Assert.All(old.Emitters, e => Assert.Equal(VfxEmitterKind.Particles, e.Kind));
        Assert.Equal(VfxMotion.None, old.PreviewMotion);
        Assert.All(old.Emitters, e => Assert.Equal(0, e.RateOverDistance));
        Assert.True(double.IsNaN(old.Textures[0].PivotX) && double.IsNaN(old.Textures[0].PivotY));
        Assert.DoesNotContain("pivotX", VfxJson.Serialize(old));

        // 범위 밖 값은 고치고 경고
        root["emitters"]![1]!["rateOverDistance"] = 99;
        t0["pivotX"] = 40;
        root["emitters"]![0]!["kind"] = "Laser";
        VfxJson.Read(root, warnings);
        Assert.Contains(warnings, w => w.Contains("rateOverDistance"));
        Assert.Contains(warnings, w => w.Contains("pivotX"));
        Assert.Contains(warnings, w => w.Contains("Laser"));
    }
}
