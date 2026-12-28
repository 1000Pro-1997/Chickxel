using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>엔진 모습(<see cref="VfxLook"/>): 내보낸 효과가 그 엔진에서 보이는 대로 — 리본 굵기, 빠지는 방출기, 순간 방출 때, Godot 거리 방출, 선형 섞기.</summary>
public class VfxLookTests
{
    private static VfxSimulation Sim(VfxEffect fx, VfxLook look) => new(fx) { Look = look };

    private static void Run(VfxSimulation sim, int steps)
    {
        for (int i = 0; i < steps; i++) sim.Step(1 / 60.0);
    }

    /// <summary>화면 열 <paramref name="x"/>에서 칠해진 픽셀 수.</summary>
    private static int Column(PixelImage img, int x)
    {
        int n = 0;
        for (int y = 0; y < img.Height; y++)
            if (img.Get(x, y).A > 0) n++;
        return n;
    }

    [Fact]
    public void UnityLook_SpreadsRibbonWidthOverTheLength()
    {
        // 0.1초에 60px 오른쪽으로 간 뒤 0.4초 서 있음: 만든 그대로는 나이로 가늘어지고(다 비슷하게 얇음), Unity는 길이 비율로(앞이 굵음)
        var fx = new VfxEffect
        {
            Duration = 1, Loop = true,
            Emitters = [new VfxEmitter { Kind = VfxEmitterKind.Ribbon, TrailWidth = 16, TrailLifetime = 1, WorldSpace = true, ColorOverLife = VfxGradient.Solid(Color32.White) }],
        };
        int Width(VfxLook look, int x)
        {
            var sim = Sim(fx, look);
            for (int i = 1; i <= 30; i++)
            {
                sim.OriginX = Math.Min(60, i * 10);
                sim.Step(1 / 60.0);
            }
            var img = new PixelImage(100, 40);
            sim.Render(img, 30, 0);
            return Column(img, x + 20);
        }
        Assert.True(Width(VfxLook.Unity, 55) >= Width(VfxLook.Chickxel, 55) + 4);
        Assert.True(Width(VfxLook.Unity, 55) > Width(VfxLook.Unity, 15) + 6);
        Assert.True(Math.Abs(Width(VfxLook.Chickxel, 55) - Width(VfxLook.Chickxel, 15)) <= 2);
    }

    [Fact]
    public void UnityLook_LeavesLocalRibbonsInTheWorld()
    {
        var fx = new VfxEffect { Duration = 1, Loop = true, Emitters = [new VfxEmitter { Kind = VfxEmitterKind.Ribbon, TrailWidth = 2, TrailLifetime = 1, WorldSpace = false }] };
        double Spread(VfxLook look)
        {
            var sim = Sim(fx, look);
            for (int i = 1; i <= 20; i++)
            {
                sim.OriginX = i * 3;
                sim.Step(1 / 60.0);
            }
            return sim.Bounds().Width;
        }
        Assert.True(Spread(VfxLook.Chickxel) < 5);
        Assert.True(Spread(VfxLook.Unity) > 50);
    }

    [Fact]
    public void EngineLooks_HideAfterimageEmitters()
    {
        var fx = new VfxEffect
        {
            Duration = 1, Loop = true,
            Emitters = [new VfxEmitter { Texture = VfxBuiltinTextures.Actor, Rate = 30, Lifetime = new(1), Speed = new(0) }],
        };
        var picture = new PixelImage(4, 4);
        Array.Fill(picture.Pixels, Color32.White);
        int Count(VfxLook look)
        {
            var sim = Sim(fx, look);
            sim.Actor = new VfxActorFrame(picture, 2, 2, 0, 1, 1);
            Run(sim, 30);
            return sim.ParticleCount;
        }
        Assert.True(Count(VfxLook.Chickxel) > 0);
        Assert.Equal(0, Count(VfxLook.Unity));
        Assert.Equal(0, Count(VfxLook.Godot));
    }

    [Fact]
    public void EngineLooks_ShowBurstsOnTheFrameTheyAreDue()
    {
        var fx = new VfxEffect
        {
            Duration = 1, Loop = false,
            Emitters = [new VfxEmitter { Rate = 0, Bursts = [new VfxBurst(0, 5), new VfxBurst(0.05, 3)], Lifetime = new(1), Speed = new(0) }],
        };
        foreach (var look in new[] { VfxLook.Unity, VfxLook.Godot })
        {
            var sim = Sim(fx, look);
            Assert.Equal(5, sim.ParticleCount);
            sim.Step(0.05);
            Assert.Equal(8, sim.ParticleCount);
        }
        var made = Sim(fx, VfxLook.Chickxel);
        Assert.Equal(0, made.ParticleCount);
        made.Step(0.05);
        Assert.Equal(5, made.ParticleCount);
    }

    [Fact]
    public void GodotLook_DropsDistanceEmission_UnlessGivenTheAnimationSpeed()
    {
        var e = new VfxEmitter { Rate = 0, RateOverDistance = 0.5, Lifetime = new(10), Speed = new(0), MaxParticles = 1000 };
        var fx = new VfxEffect { Duration = 1, Loop = true, Emitters = [e] };
        int Count(VfxLook look, Func<VfxEmitter, double>? speed)
        {
            var sim = Sim(fx, look);
            sim.DistanceSpeed = speed;
            for (int i = 1; i <= 60; i++)
            {
                sim.OriginX = i * 2;
                sim.Step(1 / 60.0);
            }
            return sim.ParticleCount;
        }
        Assert.InRange(Count(VfxLook.Chickxel, null), 59, 60);
        // VFX 탭 Godot 내보내기: 거리 방출 없음
        Assert.Equal(0, Count(VfxLook.Godot, null));
        // 애니메이션 Godot 내보내기: 평균 빠르기로 바꾼 초당 방출(최대 수로 막힘)
        int expected = (int)Math.Floor(VfxGodotExport.SourceRate(e, VfxGodotExport.DistanceTimeRate(e, 40)) + 1e-9);
        Assert.Equal(expected, Count(VfxLook.Godot, _ => 40));
    }

    [Fact]
    public void UnityLook_BlendsInLinearColor_SoTranslucentLooksLighter()
    {
        var fx = new VfxEffect
        {
            Duration = 1, Loop = false,
            Emitters = [new VfxEmitter { Rate = 0, Bursts = [new VfxBurst(0, 1)], Lifetime = new(1), Speed = new(0), Texture = "builtin:pixel", StartSize = new(8),
                StartColor = VfxGradient.Solid(new Color32(255, 255, 255, 128)), ColorOverLife = VfxGradient.Solid(Color32.White) }],
        };
        byte Red(VfxLook look)
        {
            var sim = Sim(fx, look);
            sim.Step(1 / 60.0);
            var img = new PixelImage(16, 16);
            Array.Fill(img.Pixels, new Color32(0, 0, 0));
            sim.Render(img, 0, 0, clear: false);
            return img.Get(8, 8).R;
        }

        Assert.InRange(Red(VfxLook.Chickxel), 126, 130);
        Assert.InRange(Red(VfxLook.Unity), 184, 192);
        Assert.InRange(Red(VfxLook.Godot), 126, 130);
    }

    [Fact]
    public void UnityLook_KeepsTheDrawOrderOfTheFirstFrame()
    {
        // A는 0프레임에 앞(z 10)에서 10프레임에 뒤(z −10)로: Unity 정렬 순서는 프리팹(첫 애니메이션 0프레임) 그대로라 계속 앞
        var a = new AnimObject { Name = "A", Frames = [new PixelImage(2, 2)], FrameDurations = [100] };
        a.Set(AnimProperty.PositionZ, 10, 0);
        a.Set(AnimProperty.PositionZ, -10, 10);
        var b = new AnimObject { Name = "B", Frames = [new PixelImage(2, 2)], FrameDurations = [100] };
        var scene = new AnimScene { Fps = 10, Perspective = false, Objects = [a, b] };
        string Order(double frame, VfxLook look) => string.Concat(AnimRenderer.Layout(scene, frame, new AnimView(1, 0, 0), look: look).Select(q => q.Object.Name));
        Assert.Equal("BA", Order(0, VfxLook.Chickxel));
        Assert.Equal("AB", Order(10, VfxLook.Chickxel));
        Assert.Equal("BA", Order(10, VfxLook.Unity));
    }
}
