using System.Numerics;
using System.Runtime.CompilerServices;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Chickxel.Core.Scripting;

namespace Chickxel.Core.Tests;

/// <summary>스크립트 효과의 <c>transform(t, ctx, s)</c>: 3D 오브젝트 레이어는 모델 변형을 바꿔 다시 그리고, 다른 그림은 평평한 판으로 보고 입힌다.</summary>
public class ScriptTransformTests
{
    private static string Unique(string source, [CallerMemberName] string test = "") => source + "\n// " + test + "\n";

    private static readonly Color32 Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static ScriptEffect Effect(string source)
    {
        var parsed = ScriptEffectProgram.Parse(source);
        Assert.True(parsed.Success, string.Join("\n", parsed.Errors));
        ScriptLibrary.Add(parsed.Program.Source);
        return parsed.Program.CreateEffect();
    }

    [Fact]
    public void Transform_makes_render_optional_and_must_be_a_function()
    {
        var program = ScriptEffectProgram.Parse(Unique("effect({ name: 'x', transform(t) { t.rotation.z = 90; } });")).Program!;
        Assert.Equal((false, true), (program.HasRender, program.HasTransform));
        Assert.Contains(ScriptEffectProgram.Parse("effect({ name: 'x' });").Errors, e => e.Kind == ScriptErrorKind.Declaration);
        Assert.Contains(ScriptEffectProgram.Parse("effect({ name: 'x', transform: 3, render() {} });").Errors, e => e.Kind == ScriptErrorKind.Declaration);
    }

    [Fact]
    public void On_a_flat_picture_rotation_z_turns_counterclockwise_around_the_pivot()
    {
        var effect = Effect(Unique("effect({ name: 'x', transform(t) { t.rotation.z = 90; } });"));
        var image = new PixelImage(3, 3);
        image.Set(2, 1, Red); // 가운데의 오른쪽

        var (result, x, y) = LayerEffects.Render(image, [effect]);

        Assert.Equal((0, 0), (x, y));
        Assert.Equal(Red, result.Get(1, 0)); // 위로
        Assert.Equal(1, result.Pixels.Count(p => p.A > 0));
    }

    [Fact]
    public void On_a_flat_picture_turning_around_y_mirrors_and_position_is_ignored()
    {
        var effect = Effect(Unique("effect({ name: 'x', transform(t) { t.rotation.y = 180; t.position.x = 5; t.scale.z = 3; } });"));
        var image = new PixelImage(4, 1);
        image.Set(0, 0, Red);
        image.Set(3, 0, Blue);

        var (result, _, _) = LayerEffects.Render(image, [effect]);

        Assert.Equal((Blue, Red), (result.Get(0, 0), result.Get(3, 0)));
    }

    [Fact]
    public void On_a_3d_layer_the_model_is_redrawn_with_the_changed_pose_and_is3d_is_true()
    {
        using var tmp = new TempDir();
        var model = Model3DLayerTests.BoxModel(tmp);
        var p = new SpriteProject(48, 48);
        var layer = p.AddModelLayer(model, new System.Drawing.Size(32, 32));
        // 3D 레이어에서만 돌린다 — 평평한 그림이었다면 그대로
        var effect = Effect(Unique("effect({ name: 'x', transform(t, ctx) { if (ctx.is3d) t.rotation.y += 45; } });"));
        p.AddScript(ScriptLibrary.SourceOf(effect.ScriptHash)!);
        p.SetLayerEffects(p.IndexOf(layer), [effect]);

        var cel = p.EffectSource(layer, 0)!;
        var (result, x, y) = LayerEffects.Render(cel, p.EffectsAt(layer, 0));

        var turned = model.RenderFrame(new ModelTransform(Vector3.Zero, new Vector3(0, 45, 0), Vector3.One), cel.Size);
        Assert.Equal((0, 0), (x, y));
        Assert.NotEqual(cel.Pixels, result.Pixels);
        Assert.Equal(turned.Pixels, result.Pixels);
        // 같은 효과를 평평한 그림에 입히면 is3d가 false라 아무것도 바뀌지 않는다
        Assert.Equal(cel.Pixels, LayerEffects.Render(cel, [effect]).Image.Pixels);
    }

    [Fact]
    public void Previews_turn_a_3d_chick_whose_front_is_the_chick_picture()
    {
        var chick = Assets.PreviewChicks.Load(Assets.PreviewChicks.Default);
        // 3D 병아리의 정면 = 원래 그림에서 외곽선 색(갈색) 픽셀만 모두 뺀 것 — 나머지는 같은 자리·같은 색
        var front = Assets.PreviewChickModel.Front(chick);
        var outline = chick.Get(0, 7);
        Assert.Equal(Color32.Transparent, front.Get(0, 7));
        Assert.DoesNotContain(outline, front.Pixels.ToArray());
        Assert.All(Enumerable.Range(0, chick.Pixels.Length).Where(i => chick.Pixels[i] != outline), i => Assert.Equal(chick.Pixels[i], front.Pixels[i]));
        // 변형 없이 그린 3D 병아리 = 그 정면(같은 크기·같은 자리·같은 색)
        var model = Assets.PreviewChickModel.For(chick)!;
        Assert.Equal(front.Pixels, model.Object.RenderFrame(ModelTransform.Identity, chick.Size).Pixels);

        // 뒤로 돌리면 뒷면(정면 색)이 좌우 뒤집혀 보인다
        var back = Effect(Unique("effect({ name: 'x', transform(t, ctx) { t.rotation.y += ctx.is3d ? 180 : 0; } });"));
        var turned = Assets.AssetPreview.Render([back], chick, 0, 2);
        var mirrored = new PixelImage(chick.Width, chick.Height);
        for (int y = 0; y < chick.Height; y++)
            for (int x = 0; x < chick.Width; x++) mirrored.Set(chick.Width - 1 - x, y, front.Get(x, y));
        Assert.Equal(mirrored.Pixels, turned.Pixels);

        // 옆으로 90° 돌린 3D 병아리는 두께가 보인다(평평한 판이면 넓이 0이라 빈 그림)
        var side = Effect(Unique("effect({ name: 'y', transform(t) { t.rotation.y = 90; } });"));
        Assert.Contains(Assets.AssetPreview.Render([side], chick, 0, 2).Pixels.ToArray(), p => p.A > 0);
        Assert.DoesNotContain(LayerEffects.Render(chick, [side]).Image.Pixels.ToArray(), p => p.A > 0);
    }
}
