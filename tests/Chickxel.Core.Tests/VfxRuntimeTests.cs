using System.Collections;
using System.Numerics;
using System.Reflection;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>
/// 치킥셀 VFX 런타임(<see cref="VfxRuntime"/> — 엔진 안에서 도는 바퀴)과 효과 이진 꼴(<see cref="VfxBinary"/>):
/// 애니메이션의 VFX 그리기(<see cref="AnimVfxRenderer"/>)와 픽셀까지 같고, 모델의 모든 항목이 이진 꼴을 오간다.
/// </summary>
public class VfxRuntimeTests
{
    private const int Fps = 24;

    // ───────────── 이진 꼴 ─────────────

    [Fact]
    public void Binary_RoundTrips_PresetsExactly()
    {
        foreach (var preset in VfxPresets.All)
        {
            var fx = preset.Create();
            var back = VfxBinary.Read(VfxBinary.Write(fx));
            Assert.Equal(VfxJson.Serialize(fx), VfxJson.Serialize(back));
        }
    }

    /// <summary>모델에 항목을 더하고 이진 꼴에 빠뜨리면 여기서 잡힌다: 공개 속성마다 값을 바꿔 오간 뒤 JSON이 같아야 한다.</summary>
    [Fact]
    public void Binary_CoversEverySettableProperty()
    {
        var fx = VfxPresets.Find("sword-trail")!.Create();
        fx.Textures.Add(VfxTexture.FromFrames("tex", "Tex", [Dot(), Dot()]));
        fx.Emitters[0].Texture = "tex";
        fx.Emitters[0].Bursts.Add(new VfxBurst(0.2, 3));
        var missed = new List<string>();
        Probe(fx, "VfxEffect", fx, missed);
        Probe(fx, "VfxEmitter", fx.Emitters[0], missed);
        Probe(fx, "VfxShape", fx.Emitters[0].Shape, missed);
        Probe(fx, "VfxTexture", fx.Textures[0], missed);
        Assert.Empty(missed);
    }

    private static PixelImage Dot()
    {
        var img = new PixelImage(3, 3);
        img.Set(1, 1, new Color32(255, 200, 100));
        return img;
    }

    /// <summary><paramref name="target"/>의 공개 쓰기 속성마다 값을 바꾸고 이진 꼴을 오간 뒤 되돌아왔는지(JSON 비교) 본다.</summary>
    private static void Probe(VfxEffect fx, string label, object target, List<string> missed)
    {
        foreach (var p in target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.GetIndexParameters().Length == 0))
        {
            var before = p.GetValue(target);
            p.SetValue(target, Mutate(p.PropertyType, before));
            string json = VfxJson.Serialize(fx);
            string back = VfxJson.Serialize(VfxBinary.Read(VfxBinary.Write(fx)));
            if (json != back) missed.Add(label + "." + p.Name);
            // 바꾼 값이 JSON에 보이지 않으면(미리보기 전용 등) 이 검사가 뜻이 없으므로 그것도 적는다
            p.SetValue(target, before);
            if (VfxJson.Serialize(fx) == json) missed.Add(label + "." + p.Name + " (JSON에 안 보임)");
        }
    }

    private static object? Mutate(Type t, object? v) => v switch
    {
        string s => s + "x",
        bool b => !b,
        int i => i + 1,
        double d => double.IsFinite(d) ? d + 1.5 : 3,
        VfxRange r => new VfxRange(r.Min + 1, r.Max + 2),
        VfxCurve c => new VfxCurve { Keys = [new(0, 0.25), new(0.5, 0.75), new(1, 0.5)] },
        VfxGradient g => new VfxGradient { Keys = [new(0, new Color32(1, 2, 3, 4)), new(1, new Color32(5, 6, 7, 8))] },
        VfxShape s => new VfxShape { Kind = VfxShapeKind.Ring, Radius = s.Radius + 1, Thickness = 0.5, Arc = 90, Width = 3, Height = 4, OffsetX = 5, OffsetY = 6, Angle = 7 },
        PixelImage img => Dot(),
        List<VfxBurst> bursts => new List<VfxBurst>(bursts) { new(0.7, 9) },
        List<VfxEmitter> emitters => new List<VfxEmitter>(emitters) { new() { Name = "extra" } },
        List<VfxTexture> textures => new List<VfxTexture>(textures) { VfxTexture.FromFrames("t2", "T2", [Dot()]) },
        Enum e => Enum.GetValues(t).Cast<object>().First(x => !x.Equals(e)),
        _ => throw new InvalidOperationException("바꿀 줄 모르는 형식: " + t.Name),
    };

    [Fact]
    public void Binary_RejectsOtherFiles()
    {
        Assert.Throws<InvalidDataException>(() => VfxBinary.Read([1, 2, 3, 4, 5, 6, 7, 8]));
    }

    // ───────────── 애니메이션 그리기와 같은 픽셀 ─────────────

    /// <summary>칼: 24프레임 동안 x 0→60, z 회전 0→120°, 크기 2(파티클 크기·자리가 세계 크기를 따르는지), 효과는 2~14프레임에 옮김 (3, −1).</summary>
    private static (AnimScene Scene, AnimObject Sword, AnimEffect Effect) SwingScene(VfxEffect fx, bool follow)
    {
        var sword = new AnimObject { Name = "Sword", Frames = [new PixelImage(6, 2)], FrameDurations = [100], PivotX = 1, PivotY = 1 };
        sword.Frames[0].Set(0, 0, new Color32(255, 0, 0));
        sword.Set(AnimProperty.PositionX, 0, 0);
        sword.Set(AnimProperty.PositionX, 60, 24);
        sword.Set(AnimProperty.PositionY, 10, 0);
        sword.Set(AnimProperty.RotationZ, 0, 0);
        sword.Set(AnimProperty.RotationZ, 120, 24);
        sword.Set(AnimProperty.ScaleX, 2, 0);
        sword.Set(AnimProperty.ScaleY, 2, 0);
        var scene = new AnimScene { Fps = Fps, PixelsPerUnit = 16, Perspective = false, Objects = [sword] };
        var effect = new AnimEffect { ObjectId = sword.Id, Kind = AnimEffectKind.Vfx, Vfx = fx, From = 2, To = 14, OffsetX = 3, OffsetY = -1, FollowRotation = follow, Seed = 7 };
        scene.Action.Effects.Add(effect);
        return (scene, sword, effect);
    }

    /// <summary><see cref="AnimVfxRenderer"/>가 걸음마다 넣는 값과 같은 잼: 붙는 점의 세계 자리 ÷ 세계 크기(y 위), 회전(따르면), 세계 크기.</summary>
    private static (double X, double Y, double Rot, double S) Measure(AnimScene scene, AnimObject o, double ox, double oy, bool follow, double t)
    {
        var m = scene.WorldMatrix(o, t);
        var at = Vector3.Transform(new Vector3((float)(o.PivotX + ox), (float)(o.PivotY + oy), 0), m);
        double s = Math.Max(1e-4, Math.Sqrt(Math.Abs((double)m.M11 * m.M22 - (double)m.M12 * m.M21)));
        double rot = follow ? -Math.Atan2(-m.M21, m.M22) * (180 / Math.PI) : 0;
        return (at.X / s, -at.Y / s, rot, s);
    }

    [Theory]
    [InlineData("sword-trail", true)]
    [InlineData("dash-dust", true)]
    [InlineData("fire", false)]
    [InlineData("hit-sparks", true)]
    public void Runtime_DrawsTheSamePixels_AsTheAnimationRenderer(string preset, bool follow)
    {
        var (scene, sword, effect) = SwingScene(VfxPresets.Find(preset)!.Create(), follow);
        var runtime = new VfxRuntime(effect.Vfx!, effect.Seed, Fps);
        Assert.Equal(3, runtime.Substeps);
        var view = new AnimView(1, 0, 0);
        double emitEnd = effect.To + 1;
        int last = (int)Math.Floor(effect.To + 1 + effect.TailFrames(Fps));
        int compared = 0;
        for (int f = effect.From; f <= Math.Min(last, scene.Length - 1); f++)
        {
            // 런타임: 같은 걸음(장면 fps ÷ 작은 걸음)마다 같은 값을 넣는다 — 엔진이 프레임마다 Transform을 읽어 주는 것
            int q = (f - effect.From) * runtime.Substeps;
            if (runtime.Step == 0 && !runtime.Started)
            {
                var (x0, y0, r0, _) = Measure(scene, sword, effect.OffsetX, effect.OffsetY, follow, effect.From);
                runtime.Start(x0, y0, r0, effect.From < emitEnd, null);
            }
            for (int k = runtime.Step + 1; k <= q; k++)
            {
                double t = effect.From + k / (double)runtime.Substeps;
                var (x, y, r, _) = Measure(scene, sword, effect.OffsetX, effect.OffsetY, follow, t);
                runtime.Advance(k * runtime.StepSeconds, x, y, r, t < emitEnd, null);
            }
            Assert.Equal(q, runtime.Step);
            var picture = AnimVfxRenderer.Render(scene, effect, f, view);
            bool drawn = runtime.Draw();
            Assert.Equal(picture is not null, drawn);
            if (picture is not { } p) continue;
            compared++;
            Assert.Equal((p.Image.Width, p.Image.Height), (runtime.Width, runtime.Height));
            var buffer = runtime.Buffer!;
            for (int y = 0; y < p.Image.Height; y++)
                for (int x = 0; x < p.Image.Width; x++)
                    Assert.True(p.Image.Pixels[y * p.Image.Width + x] == buffer.Pixels[y * buffer.Width + x], $"{preset} 프레임 {f} ({x}, {y})의 픽셀이 다름");
            // 자리: 그림 왼쪽 위 = (왼쪽 × s, −위 × s) 장면 px
            double s = Measure(scene, sword, effect.OffsetX, effect.OffsetY, follow, f).S;
            Assert.Equal(runtime.Left * s, p.Corners[0].X, 1e-3);
            Assert.Equal(-runtime.Top * s, p.Corners[0].Y, 1e-3);
        }
        Assert.True(compared >= 8, $"{preset}: 견준 프레임이 {compared}개뿐");
    }

    [Fact]
    public void Runtime_RestartsFromScratch_AndKeepsBuffersAcrossFrames()
    {
        var fx = VfxPresets.Find("explosion")!.Create();
        var a = new VfxRuntime(fx, 3, Fps);
        var b = new VfxRuntime(fx, 3, Fps);
        a.Start(10, 20, 0, true, null);
        b.Start(-5, 0, 45, true, null);
        for (int k = 1; k <= 12; k++) b.Advance(k * b.StepSeconds, -5, 0, 45, true, null);
        Assert.True(b.Draw());
        // 다시 시작하면 다른 자리에서 돌던 것과 상관없이 처음과 같음
        b.Start(10, 20, 0, true, null);
        for (int k = 1; k <= 6; k++)
        {
            a.Advance(k * a.StepSeconds, 10, 20, 0, true, null);
            b.Advance(k * b.StepSeconds, 10, 20, 0, true, null);
        }
        Assert.True(a.Draw());
        Assert.True(b.Draw());
        Assert.Equal((a.Left, a.Top, a.Width, a.Height), (b.Left, b.Top, b.Width, b.Height));
        for (int y = 0; y < a.Height; y++)
            for (int x = 0; x < a.Width; x++)
                Assert.Equal(a.Buffer!.Pixels[y * a.Buffer.Width + x], b.Buffer!.Pixels[y * b.Buffer.Width + x]);
        // 시간이 뒤로 가는 Advance는 걷지 않고(엔진이 Start로 처음부터), 앞으로 가면 그만큼만
        int step = a.Step;
        a.Advance(0, 10, 20, 0, true, null);
        Assert.Equal(step, a.Step);
        a.Advance(1, 10, 20, 0, true, null);
        Assert.Equal(Fps * a.Substeps, a.Step);
    }

    [Fact]
    public void Runtime_EmptyEffect_DrawsNothing()
    {
        var runtime = new VfxRuntime(new VfxEffect(), 1, Fps);
        runtime.Advance(0.5, 0, 0, 0, true, null);
        Assert.False(runtime.Draw());
        Assert.Equal((0, 0), (runtime.Width, runtime.Height));
    }
}
