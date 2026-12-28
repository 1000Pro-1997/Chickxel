using System.Text.Json.Nodes;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

public class VfxAiEditTests
{
    [Fact]
    public void MergeEmitter_ReplacesKeys_MergesShape_NullResetsToDefault()
    {
        var fx = new VfxEffect { Emitters = [new VfxEmitter { Name = "Sparks", Rate = 40, Drag = 5, Shape = new VfxShape { Kind = VfxShapeKind.Circle, Radius = 12 } }] };
        var json = VfxJson.Write(fx, includeTextures: false);
        var emitters = (JsonArray)json["emitters"]!;
        var values = JsonNode.Parse("""{"rate": 80, "drag": null, "shape": {"radius": 4}}""")!.AsObject();
        emitters[0] = VfxAiEdit.MergeEmitter((JsonObject)emitters[0]!, values);

        var warnings = new List<string>();
        var e = VfxJson.Read(json, warnings).Emitters[0];
        Assert.Equal(80, e.Rate);
        Assert.Equal(0, e.Drag);
        Assert.Equal(VfxShapeKind.Circle, e.Shape.Kind);
        Assert.Equal(4, e.Shape.Radius);
        Assert.Empty(warnings);
    }

    [Fact]
    public void RenameSubEmitterRefs_FollowsRename()
    {
        var emitters = JsonNode.Parse("""[{"name":"A","subEmitter":"B"},{"name":"B"},{"name":"C","subEmitter":"X"}]""")!.AsArray();
        VfxAiEdit.RenameSubEmitterRefs(emitters, "B", "Burst");
        Assert.Equal("Burst", (string?)emitters[0]!["subEmitter"]);
        Assert.Equal("X", (string?)emitters[2]!["subEmitter"]);
    }

    [Fact]
    public void ParseTexture_BuildsFramesWithPaletteAndTransparency()
    {
        var frames = JsonNode.Parse("""[[".w.", "www", ".w."], ["w.w", ".g.", "w.w"]]""")!.AsArray();
        var palette = JsonNode.Parse("""{"w": "#FFFFFF", "g": "#80808080"}""")!.AsObject();
        var t = VfxAiEdit.ParseTexture("spark2", "Spark", frames, palette);
        Assert.Equal((3, 3, 2), (t.FrameWidth, t.FrameHeight, t.FrameCount));
        var f0 = t.Frame(0);
        Assert.Equal(0, f0[0, 0].A);
        Assert.Equal(Color32.White, f0[1, 1]);
        Assert.Equal(new Color32(128, 128, 128, 128), t.Frame(1)[1, 1]);

        // 효과에 넣어 다시 읽어도(그림 데이터 포함) 그대로
        var fx = new VfxEffect { Textures = [t], Emitters = [new VfxEmitter { Texture = "spark2" }] };
        var back = VfxJson.Parse(VfxJson.Serialize(fx), [])!;
        Assert.Equal("spark2", back.Emitters[0].Texture);
        Assert.Equal(Color32.White, back.Textures[0].Frame(0)[1, 0]);
    }

    [Theory]
    [InlineData("""[["ww", "w"]]""", """{"w": "#FFFFFF"}""")] // 줄 길이가 다름
    [InlineData("""[["wx"]]""", """{"w": "#FFFFFF"}""")] // 팔레트에 없는 글자
    [InlineData("""[["ww"], ["w"]]""", """{"w": "#FFFFFF"}""")] // 프레임 크기가 다름
    [InlineData("""[["ww"]]""", """{"ww": "#FFFFFF"}""")] // 두 글자 키
    [InlineData("""[["ww"]]""", """{"w": "red"}""")] // 틀린 색
    public void ParseTexture_RejectsBadInput(string frames, string palette)
        => Assert.Throws<ArgumentException>(() => VfxAiEdit.ParseTexture("t", "t", JsonNode.Parse(frames)!.AsArray(), JsonNode.Parse(palette)!.AsObject()));

    [Fact]
    public void ParseTexture_RejectsBuiltinIdAndOversize()
    {
        var palette = JsonNode.Parse("""{"w": "#FFFFFF"}""")!.AsObject();
        Assert.Throws<ArgumentException>(() => VfxAiEdit.ParseTexture("builtin:x", "x", JsonNode.Parse("""[["w"]]""")!.AsArray(), palette));
        Assert.Throws<ArgumentException>(() => VfxAiEdit.ParseTexture(VfxBuiltinTextures.Actor, "x", JsonNode.Parse("""[["w"]]""")!.AsArray(), palette));
        var wide = new JsonArray(new JsonArray(new string('w', VfxAiEdit.MaxTextureSide + 1)));
        Assert.Throws<ArgumentException>(() => VfxAiEdit.ParseTexture("big", "big", wide, palette));
    }

    [Fact]
    public void ParseTexture_TakesAPivotInsideTheFrame()
    {
        var palette = JsonNode.Parse("""{"w": "#FFFFFF"}""")!.AsObject();
        var frames = JsonNode.Parse("""[["www", "www"]]""")!.AsArray();
        var t = VfxAiEdit.ParseTexture("p", "p", frames, palette, pivotX: 1.5, pivotY: 2);
        Assert.Equal((1.5, 2.0), (t.PivotX, t.PivotY));
        Assert.True(double.IsNaN(VfxAiEdit.ParseTexture("p", "p", frames, palette).PivotX));
        Assert.Throws<ArgumentException>(() => VfxAiEdit.ParseTexture("p", "p", frames, palette, pivotX: 4));

        // 그림 데이터 없이 돌려받은 JSON의 중심점은 지금 그림에 적용
        var fx = new VfxEffect { Textures = [t], Emitters = [new VfxEmitter { Texture = "p" }] };
        var o = VfxJson.Write(fx, includeTextures: false);
        Assert.Equal(1.5, (double)o["textures"]![0]!["pivotX"]!);
        o["textures"]![0]!["pivotY"] = 0;
        var back = VfxJson.Read(o, [], texturesFrom: fx);
        Assert.Equal((1.5, 0.0), (back.Textures[0].PivotX, back.Textures[0].PivotY));
    }

    [Fact]
    public void PresetJsonWithoutTextureData_KeepsTexturesFromCurrentEffect()
    {
        // set_vfx·set_vfx_emitter 경로: 그림 데이터 없는 JSON을 지금 효과의 그림으로 다시 읽음
        foreach (var preset in VfxPresets.All)
        {
            var fx = preset.Create();
            var warnings = new List<string>();
            var back = VfxJson.Read(VfxJson.Write(fx, includeTextures: false), warnings, texturesFrom: fx);
            Assert.Equal(fx.Textures.Select(t => t.Id), back.Textures.Select(t => t.Id));
            Assert.Equal(fx.Emitters.Select(e => e.Texture), back.Emitters.Select(e => e.Texture));
            Assert.Empty(warnings);
        }
    }
}
