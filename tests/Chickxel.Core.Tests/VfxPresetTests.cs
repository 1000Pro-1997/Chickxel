using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>기본 VFX 프리셋: id가 겹치지 않고, 만들 때마다 새 효과, JSON 왕복에 고칠 값이 없고, 3초 돌려도 탈 없이 무언가 그린다.</summary>
public class VfxPresetTests
{
    public static TheoryData<string> Ids()
    {
        var data = new TheoryData<string>();
        foreach (var p in VfxPresets.All) data.Add(p.Id);
        return data;
    }

    [Fact]
    public void Ids_AreUniqueKebabCase_AndFindable()
    {
        Assert.NotEmpty(VfxPresets.All);
        Assert.Equal(VfxPresets.All.Count, VfxPresets.All.Select(p => p.Id).Distinct().Count());
        string[] categories = [VfxPresets.Combat, VfxPresets.Elements, VfxPresets.Magic, VfxPresets.Feedback, VfxPresets.Environment];
        foreach (var p in VfxPresets.All)
        {
            Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", p.Id);
            Assert.Contains(p.Category, categories);
            Assert.Same(p, VfxPresets.Find(p.Id));
        }
        Assert.Null(VfxPresets.Find("no-such-preset"));
    }

    [Fact]
    public void Create_ReturnsIndependentEffects()
    {
        var p = VfxPresets.All[0];
        var a = p.Create();
        var b = p.Create();
        Assert.NotSame(a, b);
        a.Emitters[0].Rate = 999;
        a.Textures.ForEach(t => t.Sheet.Pixels[0] = Color32.Black);
        Assert.NotEqual(999, b.Emitters[0].Rate);
        Assert.Equal(VfxJson.Serialize(p.Create()), VfxJson.Serialize(b));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Preset_RoundtripsCleanly_AndSimulatesAndDraws(string id)
    {
        var preset = VfxPresets.Find(id)!;
        var fx = preset.Create();
        Assert.Equal(preset.EnglishName, fx.Name);
        Assert.Equal(preset.Motion, fx.PreviewMotion);
        // 썸네일(패키지 미리보기)도 미리보기 길을 따라 움직여 무언가 보인다
        Assert.False(VfxAssetFormat.Still(fx).IsBlank(), $"{id}: blank still");
        Assert.InRange(fx.Emitters.Count, 2, VfxEffect.MaxEmitters);

        string json = VfxJson.Serialize(fx);
        var warnings = new List<string>();
        var back = VfxJson.Parse(json, warnings);
        Assert.NotNull(back);
        Assert.Empty(warnings);
        Assert.Equal(json, VfxJson.Serialize(back!));

        // 움직임 프리셋은 제 길을 따라 움직이며(잔상은 미리보기 병아리로) 돌린다
        var sim = new VfxSimulation(back!, seed: 3);
        var img = new PixelImage(256, 256);
        int drawn = 0;
        for (int i = 1; i <= 180; i++)
        {
            VfxMotionPath.Step(sim, preset.Motion, VfxMotionPath.DefaultSize, 1.0 / 60, 0, 0, back!.PreviewSpeed, back.PreviewProp);
            if (i % 6 != 0) continue;
            sim.Render(img, 0, 0);
            if (!img.IsBlank()) drawn++;
        }
        // 한 번 효과는 앞부분만 보이고, 되풀이 효과는 계속 보인다(휘두르기·대시는 바퀴 사이에 잠깐 쉼)
        Assert.True(drawn >= (!fx.Loop ? 2 : preset.Motion == VfxMotion.None ? 25 : 12), $"{id}: {drawn} non-empty frames");

        var bake = VfxSheetBake.Bake(fx, new VfxBakeOptions { Fps = 12, Path = preset.Motion, Character = true, Prop = fx.PreviewProp });
        Assert.Contains(bake.Frames, f => !f.IsBlank());
    }
}
