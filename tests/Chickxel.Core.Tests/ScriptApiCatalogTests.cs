using System.Drawing;
using Chickxel.Core.Model;
using Chickxel.Core.Scripting;
using Jint;
using Jint.Native.Object;

namespace Chickxel.Core.Tests;

/// <summary>자동 완성·AI 문서가 쓰는 API 표가 실제 실행기에 있는 이름과 같은지(빠뜨리거나 없는 이름을 알려 주지 않게).</summary>
public class ScriptApiCatalogTests
{
    private static string[] Names(string scope) => ScriptApiCatalog.In(scope).Select(m => m.Name).Order(StringComparer.Ordinal).ToArray();

    private static string[] Keys(ObjectInstance obj) => obj.GetOwnProperties().Select(p => p.Key.ToString()).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void Catalog_matches_the_objects_the_sandbox_hands_to_render()
    {
        var (ctx, source, pivot, center, slice, image, color, hsv, math, globals, rendered, matched) = ScriptSandbox.Run(ScriptLimits.Default, CancellationToken.None, sandbox =>
        {
            var engine = sandbox.Engine;
            var settings = ScriptHostApi.CreateSettings(engine, [], new Dictionary<string, object>());
            var frame = ScriptFrameContext.Still with { Slice = new SpriteBorder(1, 1, 1, 1), FrameSource = _ => new PixelImage(2, 2) };
            var ctx = ScriptHostApi.CreateContext(sandbox, [], settings, new Rectangle(0, 0, 2, 2), frame, new Size(2, 2), ScriptColors.None, deferred: true);
            var (img, _) = ScriptHostApi.CreateImage(sandbox, new PixelImage(2, 2));
            var color = (ObjectInstance)engine.Evaluate("hsvToRgb(0, 1, 1)");
            var hsv = (ObjectInstance)engine.Evaluate("rgbToHsv(255, 0, 0)");
            var math = (ObjectInstance)engine.Evaluate("Math");
            var globals = ScriptApiCatalog.In(ScriptApiCatalog.Global).Where(m => engine.Evaluate($"typeof {m.Name}").AsString() == "undefined").Select(m => m.Name).ToArray();
            var rendered = (ObjectInstance)engine.Invoke(ctx.Get("renderedFrameSource"), ctx, [0]);
            var matched = (ObjectInstance)engine.Invoke(ctx.Get("matchPixels"), ctx, [img, img]);
            return (Keys(ctx), Keys((ObjectInstance)ctx.Get("source")), Keys((ObjectInstance)ctx.Get("pivot")),
                Keys((ObjectInstance)ctx.Get("center")), Keys((ObjectInstance)ctx.Get("slice")),
                Keys(img).Concat(Keys(img.Prototype!)).Order(StringComparer.Ordinal).ToArray(), Keys(color), Keys(hsv),
                Keys(math).ToHashSet(StringComparer.Ordinal), globals, Keys(rendered), Keys(matched));
        });

        Assert.Equal(Names(ScriptApiCatalog.Context), ctx);
        Assert.Equal(Names(ScriptApiCatalog.Source), source);
        Assert.Equal(Names(ScriptApiCatalog.Pivot), pivot);
        Assert.Equal(Names(ScriptApiCatalog.Center), center);
        Assert.Equal(Names(ScriptApiCatalog.Slice), slice);
        Assert.Equal(Names(ScriptApiCatalog.Image), image);
        Assert.Equal(Names(ScriptApiCatalog.Color), color);
        Assert.Equal(Names(ScriptApiCatalog.Hsv), hsv);
        Assert.Equal(Names(ScriptApiCatalog.Rendered), rendered);
        Assert.Equal(Names(ScriptApiCatalog.Matched), matched);
        Assert.Empty(globals);
        Assert.All(Names(ScriptApiCatalog.MathScope), name => Assert.Contains(name, math));
        Assert.DoesNotContain("random", math);

        var (transform, vector, transformCtx) = ScriptSandbox.Run(ScriptLimits.Default, CancellationToken.None, sandbox =>
        {
            var t = ScriptHostApi.CreateTransform(sandbox.Engine, Scene3D.ModelTransform.Identity);
            return (Keys(t), Keys((ObjectInstance)t.Get("rotation")), Keys(ScriptHostApi.CreateTransformContext(sandbox.Engine, ScriptFrameContext.Still, true)));
        });
        Assert.Equal(Names(ScriptApiCatalog.Transform), transform);
        Assert.Equal(Names(ScriptApiCatalog.Vector), vector);
        Assert.Equal(Names(ScriptApiCatalog.TransformContext), transformCtx);
    }

    [Fact]
    public void Catalog_declaration_keys_are_all_read_and_every_entry_has_both_languages()
    {
        // 표의 선언 키를 모두 쓴 원문이 선언 오류 없이 읽힌다(이름이 틀리면 읽는 쪽이 무시하거나 오류를 낸다).
        var parsed = ScriptEffectProgram.Parse("""
            effect({ name: "x", author: "a", animated: true, deferred: true, easing: "EaseOut", area: "local", radius: 2, previewChick: "knight", previewEndChick: "wizard", previewFrames: 16, previewMotion: "left",
              translations: { en: { name: "X", description: "D", labels: { k: "Kay", "c.a": "Ay" } } },
              settings: [{ key: "k", label: "K", type: "number", min: 0, max: 1, step: 0.5, default: 0 },
                         { key: "c", label: "C", type: "choice", choices: [{ value: "a", label: "A" }], default: "a" },
                         { key: "l", type: "colorList", min: 1, max: 3, alpha: false, default: ["#ff8800"] },
                         { key: "x", type: "int", widget: "point", pair: "y" }, { key: "y", type: "int" },
                         { key: "text", type: "text", max: 80, default: "two\nlines" }],
              padding: [1, 1, 1, 1], render(img, ctx, s) {}, transform(t, ctx, s) {} });
            """);
        Assert.True(parsed.Success, string.Join("\n", parsed.Errors));
        var program = parsed.Program;
        Assert.Equal(("a", true, true, EffectEasing.EaseOut, ScriptEffectArea.Local, 2, "knight", "wizard", 16),
            (program.Author, program.Animated, program.Deferred, program.Easing, program.Area, program.Radius, program.PreviewChick, program.PreviewEndChick, program.PreviewFrames));
        Assert.Equal((false, ScriptSettingWidget.Point, "y"), (program.Settings[2].Alpha, program.Settings[3].Widget, program.Settings[3].Pair));
        Assert.Equal((ScriptSettingType.Text, 80.0, "two\nlines"), (program.Settings[5].Type, program.Settings[5].Max, program.Settings[5].Default));
        Assert.Contains(ScriptApiCatalog.In(ScriptApiCatalog.Context), member => member.Name == "text" && member.Members == ScriptApiCatalog.Image);
        Assert.Equal("left", program.PreviewMotion.Preset);
        var en = program.Translations["en"];
        Assert.Equal(("X", "D", "Kay", "Ay"), (en.Name, en.Description, en.Labels["k"], en.Labels["c.a"]));

        foreach (var member in ScriptApiCatalog.All)
        {
            Assert.NotEqual(member.Signature, member.EnglishSummary);
            Assert.NotEqual(member.EnglishSummary, Localization.ScriptApiStrings.ResourceManager.GetString(
                "Api_" + (member.Scope.Length == 0 ? "global" : member.Scope.Replace('.', '_')) + "_" + member.Name,
                System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
