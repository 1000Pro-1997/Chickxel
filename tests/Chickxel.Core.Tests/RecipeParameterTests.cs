using System.Text;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Effects;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scripting;

namespace Chickxel.Core.Tests;

/// <summary>효과 레시피 매개변수(계획 14장 3단계): 연결 검사, 값 바꾸기, 프로젝트 저장·다시 열기, 실행취소.</summary>
public class RecipeParameterTests
{
    private const string AssetId = AssetSamples.PackageId + ".x";
    private static readonly Color32 Glow = new(0, 255, 200), Red = new(255, 0, 0);

    /// <summary>외곽선 → 그림자 → (클리핑) 색 덮기, 매개변수 넷: 색 둘(외곽선·색 덮기), 두께, 대각선, 섞기.</summary>
    private static EffectRecipe Recipe() => EffectRecipe.Capture("", "Neon Hit",
    [
        new OutlineEffect { Color = new Color32(10, 10, 10), Thickness = 1 },
        new ShadowEffect { OffsetX = 2, OffsetY = 1 },
        new ColorOverlayEffect { Color = new Color32(0, 0, 255), Amount = 60, ClipToPrevious = true },
    ]).WithParameters(
    [
        new RecipeParameter
        {
            Id = "glow", Name = "빛 색", Kind = RecipeParameterKind.Color, Default = RecipeValue.Of(Glow),
            Bindings = [new RecipeBinding(0, "color"), new RecipeBinding(2, "color")],
        },
        new RecipeParameter
        {
            Id = "width", Name = "두께", Kind = RecipeParameterKind.Int, Default = RecipeValue.Of(2), Min = 1, Max = 2,
            Bindings = [new RecipeBinding(0, "thickness")],
        },
        new RecipeParameter
        {
            Id = "corners", Name = "모서리", Kind = RecipeParameterKind.Bool, Default = RecipeValue.Of(true),
            Bindings = [new RecipeBinding(0, "diagonal")],
        },
        new RecipeParameter
        {
            Id = "blend", Name = "섞기", Kind = RecipeParameterKind.Choice, Default = RecipeValue.OfChoice("Screen"), Choices = ["Normal", "Screen"],
            Bindings = [new RecipeBinding(2, "blend")],
        },
    ]);

    private static IReadOnlyList<AssetIssue> Rejects(string recipeJson)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal) { ["assets/effects/x.json"] = Encoding.UTF8.GetBytes(recipeJson) };
        using var stream = new MemoryStream();
        AssetPackageWriter.Write(stream, AssetSamples.Header() with { Assets = [new AssetManifestEntry(AssetId, AssetKinds.EffectRecipe, "assets/effects/x.json", null)] }, files);
        return Assert.Throws<AssetPackageException>(() => AssetPackageValidator.Read(new MemoryStream(stream.ToArray()))).Issues;
    }

    private static string RecipeJson(string parameters, int schema = 2) => $$"""
        { "schemaVersion": {{schema}}, "id": "{{AssetId}}", "name": "X",
          "effects": [ { "type": "chickxel.effect.outline" }, { "type": "chickxel.effect.shadow" }, { "type": "chickxel.effect.coloroverlay" } ],
          "parameters": [ {{parameters}} ] }
        """;

    private static PixelImage Square()
    {
        var cel = new PixelImage(24, 24);
        for (int y = 8; y < 16; y++)
            for (int x = 8; x < 16; x++)
                cel[x, y] = new Color32(200, 40, 40);
        return cel;
    }

    /// <summary>레시피의 예전 효과는 공식 스크립트로 바뀐다: 그 효과가 <paramref name="officialId"/> 스크립트인지 보고 돌려준다.</summary>
    private static ScriptEffect Official(LayerEffect effect, string officialId)
    {
        var script = Assert.IsType<ScriptEffect>(effect);
        Assert.Equal(OfficialEffects.HashOf(officialId), script.ScriptHash);
        return script;
    }

    /// <summary>스크립트 효과의 색 설정(값은 16진수 글).</summary>
    private static Color32 ColorOf(LayerEffect effect, string key = "color")
    {
        Assert.True(Color32.TryParseHex(Assert.IsType<string>(Assert.IsType<ScriptEffect>(effect).Settings[key]), out var color));
        return color;
    }

    private static int IntOf(LayerEffect effect, string key) => Convert.ToInt32(Assert.IsType<ScriptEffect>(effect).Settings[key]);

    // ───────────── 패키지 검사 ─────────────

    [Fact]
    public void PackageWithParameters_RoundTrips_AndInstantiateAppliesDefaultsAsOneGroup()
    {
        var recipe = Recipe();
        var package = AssetPackageValidator.Read(new MemoryStream(AssetSamples.Build(recipe: recipe)));
        var read = Assert.IsType<EffectRecipe>(package.Items[0].Data);
        Assert.Equal(recipe.Parameters, read.Parameters);
        AssetSamples.AssertSameRecipe(recipe, read);

        var effects = read.Instantiate(new SpriteProject(4, 4), new FrameRange(1, 3));
        var outline = Official(effects[0], "outline");
        var overlay = Official(effects[2], "coloroverlay");
        Assert.Equal((Glow, 2, true), (ColorOf(outline), IntOf(outline, "thickness"), outline.Settings["diagonal"] is true));
        Assert.Equal((Glow, "Screen", 60), (ColorOf(overlay), (string)overlay.Settings["blend"], IntOf(overlay, "amount")));
        // 세 효과가 같은 묶음(새 ID, 출처 = 레시피 ID)의 0·1·2번 자리
        Assert.Equal([0, 1, 2], effects.Select(e => e.Recipe!.Slot).ToArray());
        var instance = effects[0].Recipe!.Instance;
        Assert.All(effects, e => Assert.Equal(instance, e.Recipe!.Instance));
        Assert.Equal((read.Id, "Neon Hit", 32), (instance.SourceId, instance.Name, instance.Id.Length));
        Assert.NotEqual(instance.Id, read.Instantiate(new SpriteProject(4, 4), null)[0].Recipe!.Instance.Id);

        // 개인 에셋도 매개변수를 저장하고, 잘못된 연결은 저장하지 않는다
        using var dir = new TempDir();
        var store = AssetStore.Open(Path.Combine(dir.Path, "Assets"));
        var saved = store.SaveRecipe(recipe);
        Assert.Equal(recipe.Parameters, AssetStore.Open(store.Root).Catalog.Find(saved.Id)!.Recipe!.Parameters);
        var wrong = recipe with { Parameters = [recipe.Parameters[0] with { Bindings = [new RecipeBinding(9, "color")] }] };
        Assert.Equal(AssetIssueCode.RecipeBindingMissingEffect, Assert.Single(Assert.Throws<AssetPackageException>(() => store.SaveRecipe(wrong)).Issues).Code);
    }

    [Fact]
    public void RecipeWithoutParameters_IsWrittenAsSchemaOne()
    {
        // 매개변수도 스크립트도 없는 레시피 = 형식 1(공식 스크립트가 없는 C# 효과만 그대로 남는다)
        var plain = EffectRegistry.Selectable.First().Create();
        Assert.False(LegacyEffects.IsLegacy(plain));
        Assert.Equal(1, (int)EffectRecipeFormat.Write(EffectRecipe.Capture("", "X", [plain]))["schemaVersion"]!);
        // 예전 기본 효과는 공식 스크립트로 바뀌어 원문을 실으므로 스크립트 형식(3)
        Assert.Equal(3, (int)EffectRecipeFormat.Write(EffectRecipe.Capture("", "X", [new FadeEffect()]))["schemaVersion"]!);
    }

    public static TheoryData<string, AssetIssueCode, string> WrongBindings => new()
    {
        {
            """{ "id": "a", "name": "A", "kind": "color", "default": "#FFFFFF", "bindings": [ { "effect": 5, "key": "color" } ] }""",
            AssetIssueCode.RecipeBindingMissingEffect, "parameters[0].bindings[0]: effects[5]"
        },
        {
            // 예전 외곽선은 공식 스크립트 효과로 읽히므로 종류 이름은 스크립트 효과의 것
            """{ "id": "a", "name": "A", "kind": "color", "default": "#FFFFFF", "bindings": [ { "effect": 0, "key": "glow" } ] }""",
            AssetIssueCode.RecipeBindingUnknownKey, "parameters[0].bindings[0]: chickxel.effect.script.glow"
        },
        {
            """{ "id": "a", "name": "A", "kind": "color", "default": "#FFFFFF", "bindings": [ { "effect": 0, "key": "thickness" } ] }""",
            AssetIssueCode.RecipeBindingKindMismatch, "parameters[0].bindings[0]: effects[0].thickness int / color"
        },
        {
            """{ "id": "a", "name": "A", "kind": "int", "default": 2, "min": 1, "max": 9, "bindings": [ { "effect": 0, "key": "thickness" } ] }""",
            AssetIssueCode.RecipeParameterOutOfRange, "parameters[0].max: 9 > effects[0].thickness 3"
        },
        {
            // 두 설정 범위의 겹침 밖(그림자 거리는 음수도 받지만 외곽선 두께는 1부터)
            """{ "id": "a", "name": "A", "kind": "int", "default": 1, "min": 0, "max": 3, "bindings": [ { "effect": 1, "key": "offsetX" }, { "effect": 0, "key": "thickness" } ] }""",
            AssetIssueCode.RecipeParameterOutOfRange, "parameters[0].min: 0 < effects[0].thickness 1"
        },
        {
            """{ "id": "a", "name": "A", "kind": "int", "default": 4, "min": 1, "max": 3, "bindings": [ { "effect": 0, "key": "thickness" } ] }""",
            AssetIssueCode.RecipeParameterOutOfRange, "parameters[0].default: 4"
        },
        {
            // 고를 수 있는 값은 연결된 모든 설정에서 골라져야 한다(디더에는 Screen이 없음)
            """{ "id": "a", "name": "A", "kind": "choice", "default": "Screen", "choices": [ "Screen" ], "bindings": [ { "effect": 2, "key": "blend" }, { "effect": 1, "key": "dither" } ] }""",
            AssetIssueCode.RecipeParameterOutOfRange, "parameters[0].choices: Screen / effects[1].dither"
        },
        {
            """{ "id": "a", "name": "A", "kind": "choice", "default": "Multiply", "choices": [ "Normal", "Screen" ], "bindings": [ { "effect": 2, "key": "blend" } ] }""",
            AssetIssueCode.RecipeParameterOutOfRange, "parameters[0].default: Multiply"
        },
        {
            """{ "id": "a", "name": "A", "kind": "color", "default": "#FFFFFF", "bindings": [ { "effect": 0, "key": "color" } ] }""" + ", " + """{ "id": "b", "name": "B", "kind": "color", "default": "#000000", "bindings": [ { "effect": 0, "key": "color" } ] }""",
            AssetIssueCode.RecipeBindingDuplicate, "parameters[1].bindings[0]: effects[0].color"
        },
        {
            """{ "id": "a", "name": "A", "kind": "bool", "default": true, "bindings": [ ] }""",
            AssetIssueCode.InvalidField, "parameters[0].bindings"
        },
        {
            """{ "id": "a", "name": "A", "kind": "bool", "default": true, "bindings": [ { "effect": 0, "key": "diagonal" } ] }""" + ", " + """{ "id": "a", "name": "B", "kind": "bool", "default": true, "bindings": [ { "effect": 0, "key": "inside" } ] }""",
            AssetIssueCode.InvalidField, "parameters[1].id"
        },
        {
            """{ "id": "a", "name": "A", "kind": "int", "default": 1, "min": 1, "max": 3, "choices": [ "x" ], "bindings": [ { "effect": 0, "key": "thickness" } ] }""",
            AssetIssueCode.InvalidField, "parameters[0].choices"
        },
        {
            """{ "id": "a", "name": "A", "kind": "number", "default": 1, "bindings": [ { "effect": 0, "key": "thickness" } ] }""",
            AssetIssueCode.InvalidField, "parameters[0].kind"
        },
    };

    [Theory]
    [MemberData(nameof(WrongBindings))]
    public void WrongBindingsAndRanges_AreRejectedWithStructuredIssues(string parameters, AssetIssueCode code, string detail)
    {
        var issues = Rejects(RecipeJson(parameters));
        var issue = Assert.Single(issues, i => i.Code == code && i.Detail == detail);
        Assert.Equal("assets/effects/x.json", issue.Path);
        // 문구는 종류 이름으로 떨어지지 않는다(한국어·영어 문구가 있음)
        Assert.DoesNotContain(code.ToString(), issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parameters_InSchemaOneRecipe_AreRejected()
        => Assert.Contains(Rejects(RecipeJson("""{ "id": "a", "name": "A", "kind": "bool", "default": true, "bindings": [ { "effect": 0, "key": "diagonal" } ] }""", schema: 1)),
            i => i.Code == AssetIssueCode.InvalidField && i.Detail == "parameters");

    [Fact]
    public void BindingToListSetting_IsKindMismatch()
    {
        var bad = RecipeParameters.Check([new PaletteSwapEffect()],
        [
            new RecipeParameter
            {
                Id = "a", Name = "A", Kind = RecipeParameterKind.Color, Default = RecipeValue.Of(Red),
                Bindings = [new RecipeBinding(0, EffectRegistry.Of(new PaletteSwapEffect())!.Parameters.First(p => !p.Exposed).Key)],
            },
        ], (code, _) => Assert.Equal(AssetIssueCode.RecipeBindingKindMismatch, code));
        Assert.Equal([0], bad.ToArray());
    }

    // ───────────── 글 매개변수 ─────────────

    /// <summary>글씨 효과 하나, 글 매개변수 하나(글 설정에 연결).</summary>
    private static EffectRecipe TextRecipe() => EffectRecipe.Capture("", "Title", [new TextEffect { Text = "A" }]).WithParameters(
    [
        new RecipeParameter
        {
            Id = "title", Name = "글", Kind = RecipeParameterKind.Text, Default = RecipeValue.OfText("HIT!\n두 줄"),
            Bindings = [new RecipeBinding(0, "text")],
        },
    ]);

    [Fact]
    public void TextParameter_RoundTripsThroughFormatAndPackage()
    {
        var parameter = TextRecipe().Parameters[0];
        var json = RecipeParameterFormat.Write(parameter);
        Assert.Equal(("text", "HIT!\n두 줄"), (json["kind"]!.GetValue<string>(), json["default"]!.GetValue<string>()));
        var bad = new List<string>();
        var read = RecipeParameterFormat.Read(RecipeParameterFormat.Write([parameter]), strict: true, bad.Add);
        Assert.Empty(bad);
        Assert.Equal(parameter, Assert.Single(read));
        Assert.Equal(RecipeValue.OfText(""), RecipeParameterFormat.Read(JsonNode.Parse("""
            [ { "id": "t", "name": "T", "kind": "text", "default": "", "bindings": [ { "effect": 0, "key": "text" } ] } ]
            """), strict: true, bad.Add)[0].Default);
        // 글이 아닌 기본값은 모양이 틀림
        RecipeParameterFormat.Read(JsonNode.Parse("""
            [ { "id": "t", "name": "T", "kind": "text", "default": 3, "bindings": [ { "effect": 0, "key": "text" } ] } ]
            """), strict: true, bad.Add);
        Assert.Equal(["parameters[0].default"], bad);

        var recipe = TextRecipe();
        var package = AssetPackageValidator.Read(new MemoryStream(AssetSamples.Build(recipe: recipe)));
        var fromPackage = Assert.IsType<EffectRecipe>(package.Items[0].Data);
        Assert.Equal(recipe.Parameters, fromPackage.Parameters);
        // 넣으면 기본값이 글씨 효과의 글이 된다
        var effect = Assert.IsType<TextEffect>(Assert.Single(fromPackage.Instantiate(new SpriteProject(4, 4), null)));
        Assert.Equal("HIT!\n두 줄", effect.Text);
    }

    [Fact]
    public void TextParameter_ChangesTextEffectText_AndSurvivesProjectSave()
    {
        var project = new SpriteProject(24, 24);
        project.SetLayerEffects(0, TextRecipe().Instantiate(project, null));
        var effects = project.Layers[0].Effects;
        var instance = effects[0].Recipe!.Instance;
        var parameter = instance.Parameters[0];
        Assert.Equal(RecipeValue.OfText("HIT!\n두 줄"), RecipeInstances.ValueOf(effects, instance, parameter));
        Assert.Equal(TextEffect.MaxLength, RecipeInstances.TextMaxLength(effects, instance, parameter));

        var changed = RecipeInstances.WithValue(effects, instance.Id, "title", RecipeValue.OfText("Bye\r\nnow"));
        // 줄바꿈 맞추기는 모델이 한다
        Assert.Equal("Bye\nnow", Assert.IsType<TextEffect>(changed[0]).Text);
        Assert.Equal(RecipeValue.OfText("Bye\nnow"), RecipeInstances.ValueOf(changed, instance, parameter));
        // 종류가 다른 값은 받지 않는다
        Assert.Same(changed, RecipeInstances.WithValue(changed, instance.Id, "title", RecipeValue.OfChoice("x")));

        using var dir = new TempDir();
        string file = dir.File("title.chickxel");
        project.SetLayerEffects(0, changed);
        ProjectIO.Save(project, file, null);
        var reloaded = ProjectIO.Load(file, null).Layers[0].Effects;
        Assert.Equal(parameter, reloaded[0].Recipe!.Instance.Parameters[0]);
        Assert.Equal("Bye\nnow", Assert.IsType<TextEffect>(reloaded[0]).Text);
    }

    [Fact]
    public void TextParameter_ExposesTextButNotFont_AndChecksKindAndLength()
    {
        var effect = new TextEffect();
        Assert.True(RecipeParameters.CanExpose(RecipeParameters.SettingOf(effect, "text")!));
        Assert.False(RecipeParameters.CanExpose(RecipeParameters.SettingOf(effect, "font")!));
        Assert.Equal(RecipeValue.OfText(TextEffect.DefaultText), RecipeParameters.ValueOf(effect, "text"));
        Assert.Equal("Z", ((TextEffect)RecipeParameters.With(effect, "text", RecipeValue.OfText("Z"))).Text);

        List<(AssetIssueCode, string)> Issues(RecipeParameter parameter)
        {
            var issues = new List<(AssetIssueCode, string)>();
            RecipeParameters.Check([effect], [parameter], (code, detail) => issues.Add((code, detail)));
            return issues;
        }
        var text = TextRecipe().Parameters[0];
        Assert.Empty(Issues(text));
        // 글꼴 이름은 글이어도 내보내지 않고, 글 매개변수를 정수 설정에 이을 수 없다
        Assert.Equal([(AssetIssueCode.RecipeBindingKindMismatch, "parameters[0].bindings[0]: effects[0].font text / text")],
            Issues(text with { Bindings = [new RecipeBinding(0, "font")] }));
        Assert.Equal([(AssetIssueCode.RecipeBindingKindMismatch, "parameters[0].bindings[0]: effects[0].size int / text")],
            Issues(text with { Bindings = [new RecipeBinding(0, "size")] }));
        Assert.Equal([(AssetIssueCode.RecipeBindingKindMismatch, "parameters[0].bindings[0]: effects[0].text text / color")],
            Issues(text with { Kind = RecipeParameterKind.Color, Default = RecipeValue.Of(Red) }));
        // 기본값은 연결된 글 설정의 최대 글자 수 안
        Assert.Equal(TextEffect.MaxLength, RecipeParameters.TextMaxLength([effect], text.Bindings));
        Assert.Equal([(AssetIssueCode.RecipeParameterOutOfRange, $"parameters[0].default: {TextEffect.MaxLength + 1} > {TextEffect.MaxLength}")],
            Issues(text with { Default = RecipeValue.OfText(new string('a', TextEffect.MaxLength + 1)) }));
    }

    // ───────────── 값 바꾸기 ─────────────

    [Fact]
    public void ChangingParameter_UpdatesEveryLinkedSetting_AndNothingElse()
    {
        var plain = new OutlineEffect { Color = new Color32(1, 2, 3) };
        IReadOnlyList<LayerEffect> list = [plain, .. Recipe().Instantiate(new SpriteProject(4, 4), null)];
        var instance = list[1].Recipe!.Instance;

        var changed = RecipeInstances.WithValue(list, instance.Id, "glow", RecipeValue.Of(Red));
        Assert.Same(plain, changed[0]);
        Assert.Equal(Red, ColorOf(Official(changed[1], "outline")));
        Assert.Same(list[2], changed[2]);
        Assert.Equal(Red, ColorOf(Official(changed[3], "coloroverlay")));
        Assert.Equal(RecipeValue.Of(Red), RecipeInstances.ValueOf(changed, instance, instance.Parameters[0]));

        // 정수는 매개변수 범위(1~2)로 자른다
        var wide = RecipeInstances.WithValue(changed, instance.Id, "width", RecipeValue.Of(9));
        Assert.Equal(2, IntOf(wide[1], "thickness"));
        var thin = RecipeInstances.WithValue(changed, instance.Id, "width", RecipeValue.Of(1));
        Assert.Equal(1, IntOf(thin[1], "thickness"));
        // 내보내지 않은 고르기 값은 받지 않는다
        Assert.Same(changed, RecipeInstances.WithValue(changed, instance.Id, "blend", RecipeValue.OfChoice("Multiply")));
        Assert.Same(changed, RecipeInstances.WithValue(changed, instance.Id, "blend", RecipeValue.Of(3)));
        Assert.Equal("Screen", (string)((ScriptEffect)changed[3]).Settings["blend"]);
        Assert.Equal("Normal", (string)((ScriptEffect)RecipeInstances.WithValue(changed, instance.Id, "blend", RecipeValue.OfChoice("Normal"))[3]).Settings["blend"]);

        // 구성 효과를 하나 지워도 남은 연결은 바뀐다
        IReadOnlyList<LayerEffect> without = [.. changed.Where((_, i) => i != 1)];
        var after = RecipeInstances.WithValue(without, instance.Id, "glow", RecipeValue.Of(Glow));
        Assert.Equal(Glow, ColorOf(after[2]));
        Assert.Equal(RecipeValue.Of(Glow), RecipeInstances.ValueOf(after, instance, instance.Parameters[0]));

        // 묶음을 풀면 값은 그대로 두고 보통 효과가 된다
        var detached = RecipeInstances.Detach(changed, instance.Id);
        Assert.All(detached, e => Assert.Null(e.Recipe));
        Assert.Equal(Red, ColorOf(detached[1]));
    }

    // ───────────── 프로젝트 ─────────────

    [Fact]
    public void InsertedRecipe_SurvivesSaveAndOpen_WithoutTheAsset_AndStillEditsAndRenders()
    {
        using var dir = new TempDir();
        var store = AssetStore.Open(Path.Combine(dir.Path, "Assets"));
        store.InstallFile(AssetSamples.Save(dir.Path, AssetSamples.Build(recipe: Recipe())));
        var project = new SpriteProject(24, 24);
        project.SetCel(0, 0, Square());
        project.SetLayerEffects(0, store.Catalog.Recipes.Single().Recipe!.Instantiate(project, null));
        string file = dir.File("hero.chickxel");
        ProjectIO.Save(project, file, null);
        var instance = project.Layers[0].Effects[0].Recipe!.Instance;
        var expected = project.Flatten(0).Pixels.ToArray();

        foreach (var entry in store.Catalog.All) store.Remove(entry.Id);
        Assert.Empty(store.Catalog.Recipes);
        var reloaded = ProjectIO.Load(file, null);
        var effects = reloaded.Layers[0].Effects;
        Assert.All(effects, e => Assert.Equal(instance, e.Recipe!.Instance));
        Assert.Equal([0, 1, 2], effects.Select(e => e.Recipe!.Slot).ToArray());
        Assert.Equal(expected, reloaded.Flatten(0).Pixels);

        // 패키지 없이 매개변수를 바꾸면 연결된 설정이 모두 바뀌고 그림도 바뀐다
        reloaded.SetLayerEffects(0, RecipeInstances.WithValue(effects, instance.Id, "glow", RecipeValue.Of(Red)));
        Assert.Equal(Red, ColorOf(reloaded.Layers[0].Effects[0]));
        Assert.Equal(Red, ColorOf(reloaded.Layers[0].Effects[2]));
        Assert.NotEqual(expected, reloaded.Flatten(0).Pixels);
        // 같은 값을 손으로 넣은 효과와 그림이 같다
        var manual = new SpriteProject(24, 24);
        manual.SetCel(0, 0, Square());
        manual.SetLayerEffects(0, [.. RecipeInstances.Detach(reloaded.Layers[0].Effects, instance.Id)]);
        Assert.Equal(manual.Flatten(0).Pixels, reloaded.Flatten(0).Pixels);

        // 바꾼 값도 저장·다시 열기에 남는다
        ProjectIO.Save(reloaded, file, null);
        var again = ProjectIO.Load(file, null);
        Assert.Equal(RecipeValue.Of(Red), RecipeInstances.ValueOf(again.Layers[0].Effects, instance, instance.Parameters[0]));
    }

    [Fact]
    public void ParameterChange_IsOneUndoStep()
    {
        var project = new SpriteProject(24, 24);
        project.SetCel(0, 0, Square());
        project.SetLayerEffects(0, Recipe().Instantiate(project, null));
        var before = project.Layers[0].Effects;
        var instance = before[0].Recipe!.Instance;

        project.SetLayerEffects(0, RecipeInstances.WithValue(before, instance.Id, "glow", RecipeValue.Of(Red)));
        var after = project.Layers[0].Effects;
        Assert.Equal([Red, Red], new[] { ColorOf(after[0]), ColorOf(after[2]) });

        Assert.True(project.Undo());
        Assert.Equal(before, project.Layers[0].Effects);
        Assert.True(project.Redo());
        Assert.Equal(after, project.Layers[0].Effects);
    }
}
