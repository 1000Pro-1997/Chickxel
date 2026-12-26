using System.Text.Json.Nodes;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>VFX 시뮬레이션: 방출 때·개수, 힘의 궤적, 월드/따라 움직임, 하위 방출, 끝남, 같은 시드 같은 그림, 시트 굽기.</summary>
public class VfxSimulationTests
{
    private static VfxEmitter Emitter(string name = "E", double life = 10, params VfxBurst[] bursts) => new()
    {
        Name = name,
        Rate = 0,
        Bursts = [.. bursts],
        Lifetime = new(life),
        Speed = new(0),
        Spread = 0,
        MaxParticles = 1000,
        ColorOverLife = VfxGradient.Solid(Color32.White),
    };

    private static VfxEffect Effect(bool loop, double duration, params VfxEmitter[] emitters)
        => new() { Loop = loop, Duration = duration, Emitters = [.. emitters] };

    private static void Run(VfxSimulation sim, double seconds, double frame = 1.0 / 60)
    {
        int n = (int)Math.Round(seconds / frame);
        for (int i = 0; i < n; i++) sim.Step(frame);
    }

    [Fact]
    public void Burst_FiresItsCountAtItsTime()
    {
        var sim = new VfxSimulation(Effect(false, 2, Emitter(bursts: new VfxBurst(0.5, 7))));
        Run(sim, 0.4);
        Assert.Equal(0, sim.ParticleCount);
        Run(sim, 0.2);
        Assert.Equal(7, sim.ParticleCount);
        Run(sim, 1.0);
        Assert.Equal(7, sim.ParticleCount);
    }

    [Fact]
    public void Delay_AppliesOnce_ThenBurstsRepeatEveryCycle()
    {
        var e = Emitter(bursts: new VfxBurst(0, 3));
        e.Delay = 0.5;
        var sim = new VfxSimulation(Effect(true, 1, e));
        Run(sim, 0.4);
        Assert.Equal(0, sim.ParticleCount);
        Run(sim, 0.2); // 0.6
        Assert.Equal(3, sim.ParticleCount);
        Run(sim, 0.8); // 1.4
        Assert.Equal(3, sim.ParticleCount);
        Run(sim, 0.2); // 1.6
        Assert.Equal(6, sim.ParticleCount);
        Run(sim, 1.0); // 2.6
        Assert.Equal(9, sim.ParticleCount);
    }

    [Fact]
    public void Rate_EmitsRateTimesDuration_AndStopsForOneShot()
    {
        var e = Emitter();
        e.Rate = 50;
        var sim = new VfxSimulation(Effect(false, 2, e));
        Run(sim, 1);
        Assert.InRange(sim.ParticleCount, 49, 51);
        Run(sim, 1.5);
        Assert.InRange(sim.ParticleCount, 99, 101);
    }

    [Fact]
    public void MaxParticles_CapsLiveCount()
    {
        var e = Emitter(bursts: new VfxBurst(0, 100));
        e.MaxParticles = 30;
        var sim = new VfxSimulation(Effect(true, 1, e));
        Run(sim, 2.5);
        Assert.Equal(30, sim.ParticleCount);
    }

    [Fact]
    public void Particles_DieAtTheirLifetime()
    {
        var sim = new VfxSimulation(Effect(false, 1, Emitter(life: 0.5, bursts: new VfxBurst(0, 5))));
        sim.Step(0.48);
        Assert.Equal(5, sim.ParticleCount);
        sim.Step(0.04);
        Assert.Equal(0, sim.ParticleCount);
    }

    [Fact]
    public void Gravity_FollowsTheBallisticFormula()
    {
        var e = Emitter(bursts: new VfxBurst(0, 1));
        e.Direction = 0;
        e.Speed = new(100);
        e.GravityY = -200;
        var sim = new VfxSimulation(Effect(false, 1, e));
        Run(sim, 1, 1.0 / 30);
        var p = sim.ParticlesOf(0)[0];
        Assert.Equal(100, p.X, 6);
        Assert.Equal(-100, p.Y, 6);
        Assert.Equal(-200, p.Vy, 6);
    }

    [Fact]
    public void Drag_DecaysVelocityExponentially()
    {
        var e = Emitter(bursts: new VfxBurst(0, 1));
        e.Direction = 0;
        e.Speed = new(100);
        e.Drag = 2;
        var sim = new VfxSimulation(Effect(false, 1, e));
        Run(sim, 1);
        var p = sim.ParticlesOf(0)[0];
        Assert.Equal(100 * Math.Exp(-2), p.Vx, 6);
        Assert.Equal(100 * (1 - Math.Exp(-2)) / 2, p.X, 6);
    }

    [Fact]
    public void WorldSpaceParticlesStayBehind_LocalOnesMoveWithTheEffect()
    {
        var world = Emitter("W", bursts: new VfxBurst(0, 1));
        var local = Emitter("L", bursts: new VfxBurst(0, 1));
        local.WorldSpace = false;
        var sim = new VfxSimulation(Effect(false, 1, world, local));
        sim.Step(0.1);
        sim.OriginX = 50;
        sim.OriginY = -20;
        sim.Step(0.1);

        var img = new PixelImage(101, 101);
        sim.Render(img, 0, 0);
        // 점 그림(1×1)은 월드 (0,0) → 화면 (50,50), (50,−20) → 화면 (100,70)
        Assert.NotEqual(0, img[50, 50].A);
        Assert.NotEqual(0, img[100, 70].A);
        Assert.Equal(2, img.Pixels.Count(c => c.A != 0));
    }

    [Fact]
    public void SubEmitter_SpawnsSubCountAtEachDeath_AndNeverEmitsOnItsOwn()
    {
        var parent = Emitter("Shell", life: 0.2, bursts: new VfxBurst(0, 4));
        parent.SubEmitter = "Spark";
        parent.SubCount = 3;
        var child = Emitter("Spark", life: 10, bursts: new VfxBurst(0, 50));
        child.Rate = 100;
        var sim = new VfxSimulation(Effect(false, 1, parent, child));
        Run(sim, 0.1);
        Assert.Equal(0, sim.ParticlesOf(1).Length);
        Run(sim, 0.2);
        Assert.Equal(0, sim.ParticlesOf(0).Length);
        Assert.Equal(12, sim.ParticlesOf(1).Length);
    }

    [Fact]
    public void BirthSubEmitter_SpawnsWhenParentIsBorn()
    {
        var parent = Emitter("P", bursts: new VfxBurst(0, 2));
        parent.SubEmitter = "C";
        parent.SubTrigger = VfxSubTrigger.Birth;
        parent.SubCount = 5;
        var sim = new VfxSimulation(Effect(false, 1, parent, Emitter("C")));
        sim.Step(0.05);
        Assert.Equal(10, sim.ParticlesOf(1).Length);
    }

    [Fact]
    public void OneShot_FinishesAfterEmissionAndLastDeath_LoopNever()
    {
        var fx = Effect(false, 0.5, Emitter(life: 0.3, bursts: new VfxBurst(0, 2)));
        var sim = new VfxSimulation(fx);
        Run(sim, 0.4);
        Assert.False(sim.Finished);
        Run(sim, 0.2);
        Assert.True(sim.Finished);

        fx.Loop = true;
        Assert.False(sim.Finished);
    }

    private static VfxEffect Busy()
    {
        var e = new VfxEmitter
        {
            Name = "Fire",
            Rate = 80,
            Bursts = [new(0, 30)],
            Shape = new VfxShape { Kind = VfxShapeKind.Ring, Radius = 12, Thickness = 0.5, Arc = 270, Angle = 30, OffsetX = 3 },
            Spread = 60,
            Speed = new(20, 60),
            RadialSpeed = new(10),
            GravityY = -40,
            RadialAccel = new(-5, 5),
            TangentialAccel = new(20),
            Drag = 0.5,
            NoiseStrength = 30,
            StartRotation = new(0, 360),
            AngularVelocity = new(-90, 90),
            StartSize = new(0.5, 2),
            SizeOverLife = VfxCurve.Line(1, 0.2),
            StartColor = VfxGradient.Of(new(0, new Color32(255, 200, 0)), new(1, new Color32(255, 40, 0))),
            Texture = "builtin:soft",
            Blend = VfxBlend.Additive,
            Trail = true,
        };
        var smoke = new VfxEmitter { Name = "Smoke", Rate = 20, Texture = "builtin:smoke", AlignToVelocity = true, Order = -1, Speed = new(10, 30) };
        return new VfxEffect { Duration = 1, Loop = true, Emitters = [e, smoke] };
    }

    [Fact]
    public void SameSeed_RendersIdentically_OtherSeedDiffers()
    {
        PixelImage Shot(int seed)
        {
            var sim = new VfxSimulation(Busy(), seed);
            for (int i = 0; i < 40; i++)
            {
                sim.OriginX = i * 0.7;
                sim.Step(1.0 / 30);
            }
            var img = new PixelImage(160, 120);
            sim.Render(img, 10, 10);
            return img;
        }
        var a = Shot(7);
        Assert.True(a.ContentEquals(Shot(7)));
        Assert.False(a.ContentEquals(Shot(8)));
        Assert.False(a.IsBlank());
    }

    [Fact]
    public void Restart_ReplaysTheSameRun()
    {
        var sim = new VfxSimulation(Busy(), 3);
        Run(sim, 0.5);
        var first = new PixelImage(80, 80);
        sim.Render(first, 0, 0);
        sim.Restart();
        Assert.Equal(0, sim.ParticleCount);
        Run(sim, 0.5);
        var again = new PixelImage(80, 80);
        sim.Render(again, 0, 0);
        Assert.True(first.ContentEquals(again));
    }

    [Fact]
    public void TinyParticle_StillDrawsOnePixel()
    {
        var e = Emitter(bursts: new VfxBurst(0, 1));
        e.Texture = "builtin:soft";
        e.StartSize = new(0.05);
        var sim = new VfxSimulation(Effect(false, 1, e));
        sim.Step(0.02);
        var img = new PixelImage(9, 9);
        sim.Render(img, 0, 0);
        Assert.Equal(1, img.Pixels.Count(c => c.A != 0));
    }

    [Fact]
    public void Bake_FramesCoverTheEffect_WithOriginAsPivot()
    {
        var e = Emitter(life: 0.95, bursts: new VfxBurst(0, 1));
        e.Texture = "builtin:square"; // 4×4
        var fx = Effect(false, 0.5, e);
        var r = VfxSheetBake.Bake(fx, new VfxBakeOptions { Fps = 10, Padding = 2 });
        Assert.Equal(9, r.Frames.Count); // 0.1~0.9초, 1.0초엔 사라짐
        Assert.Equal((8, 8), (r.FrameWidth, r.FrameHeight));
        Assert.Equal((4, 4), (r.OriginX, r.OriginY));
        Assert.Equal(Color32.White, r.Frames[0][2, 2]);
        Assert.Equal(Color32.White, r.Frames[0][5, 5]);
        Assert.Equal(0, r.Frames[0][1, 1].A);
        Assert.Equal(1000, Enumerable.Range(0, 10).Sum(r.FrameDurationMs));

        var b = VfxSimulation.MeasureBounds(fx, 10, 0);
        Assert.Equal(new VfxBounds(-2, -2, 2, 2), b);
    }

    [Fact]
    public void Bake_LoopUsesOneCycle_AndExportWritesSheetAndJson()
    {
        using var dir = new TempDir();
        var fx = Busy();
        var o = new VfxBakeOptions { Fps = 12 };
        var paths = VfxSheetBake.Export(fx, dir.Path, "fire", o);
        Assert.Equal([dir.File("fire.png"), dir.File("fire.json")], paths);
        var json = JsonNode.Parse(File.ReadAllText(dir.File("fire.json")))!;
        var frames = json["frames"]!.AsArray();
        Assert.Equal(12, frames.Count);
        int w = (int)json["frameWidth"]!, h = (int)json["frameHeight"]!, cols = (int)json["columns"]!;
        Assert.Equal(4, cols);
        Assert.Equal(w, (int)frames[5]!["x"]!);
        Assert.Equal(h, (int)frames[5]!["y"]!);
        var sheet = Chickxel.Core.IO.PngIO.Load(dir.File("fire.png"));
        Assert.Equal((w * 4, h * 3), (sheet.Width, sheet.Height));
        Assert.InRange((int)json["pivot"]!["x"]!, 0, w);
        Assert.InRange((int)json["pivot"]!["y"]!, 0, h);
    }
}
