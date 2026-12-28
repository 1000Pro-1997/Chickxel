using System.Text.Json;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 엔진이 직접 만든 파일 열기(<see cref="AnimEngineImport"/>): Unity 6 배치 모드(<c>fixtures/unity-anim</c> — <c>Gen.cs</c>가 만듦)와
/// Godot 4.4 headless(<c>fixtures/godot-anim</c> — <c>gen.gd</c>가 만듦)가 저장한 프리팹·클립·씬을 열어, 그 엔진이 프레임마다 샘플해 떨군 값
/// (<c>expected.json</c>)과 화면 자리·켜짐·알파·보이는 그림·그리는 차례를 견준다.
/// </summary>
public class AnimEngineImportFixtureTests
{
    private static string Fixture(params string[] parts) => Path.Combine([AppContext.BaseDirectory, "fixtures", .. parts]);

    private static double[] Numbers(JsonElement e) => [.. e.EnumerateArray().Select(v => v.GetDouble())];

    private static PixelImage FlipX(PixelImage image)
    {
        var result = new PixelImage(image.Width, image.Height);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++) result.Set(x, y, image[image.Width - 1 - x, y]);
        return result;
    }

    /// <summary>오브젝트의 화면 점(피벗에서 그림 픽셀 (dx, dy))이 기대 자리(장면 픽셀)와 같은지.</summary>
    private static void AssertPoint(AnimScene scene, AnimObject o, int frame, float dx, float dy, double x, double y, double tolerance, string who)
    {
        var p = AnimSceneCompare.Point(scene, o, frame, dx, dy);
        Assert.True(Math.Abs(p.X - x) <= tolerance && Math.Abs(p.Y - y) <= tolerance, $"{who} point ({dx},{dy}): ({p.X}, {p.Y}) vs ({x}, {y})");
    }

    /// <summary>오브젝트가 보이는 그림이 기대 그림(왼쪽 위가 피벗에서 (left, top) 픽셀)과 같은지 — 투명한 가장자리는 빼고 견준다.</summary>
    private static void AssertPicture(AnimScene scene, AnimObject o, int frame, PixelImage? expected, double left, double top, string who, double tolerance = 1e-3)
    {
        var content = AnimSceneCompare.Content(o, frame, scene.Fps);
        if (expected is null || expected.GetOpaqueBounds() is not { Width: > 0 } opaque)
        {
            Assert.True(content is null, who + " should show nothing");
            return;
        }
        Assert.True(content is not null, who + " should show a picture");
        Assert.True(Math.Abs(content.Value.X - (left + opaque.X)) <= tolerance && Math.Abs(content.Value.Y - (top + opaque.Y)) <= tolerance,
            $"{who} picture place ({content.Value.X}, {content.Value.Y}) vs ({left + opaque.X}, {top + opaque.Y})");
        Assert.True(expected.Crop(opaque).ContentEquals(content.Value.Image), who + " picture pixels");
    }

    // ───────────── Unity ─────────────

    [Fact]
    public void Unity_PrefabSavedByUnity_MatchesWhatUnitySampled()
    {
        var result = AnimEngineImport.Import(Fixture("unity-anim", "Hero.prefab"));
        var scene = result.Scene;
        using var json = JsonDocument.Parse(File.ReadAllText(Fixture("unity-anim", "expected.json")));
        double ppu = json.RootElement.GetProperty("ppu").GetDouble();

        Assert.Equal(12, scene.Fps);
        Assert.Equal(ppu, scene.PixelsPerUnit);
        Assert.False(scene.Perspective);
        Assert.Equal(["Move", "Spin"], scene.Actions.Select(a => a.Name));
        // 맨 위 오브젝트(Hero)는 아무 일도 하지 않아 빠진다. Shadow는 알파가 줄어드는데 자식 Mote는 그대로라(Unity의 알파는 자식에 닿지 않음) 그림을 자식 "Sprite"로 떼어 냄
        var parents = scene.Objects.ToDictionary(o => o.Name, o => scene.Find(o.ParentId)?.Name);
        Assert.Equal(new Dictionary<string, string?>
        {
            ["Body"] = null, ["Arm"] = "Body", ["Hand"] = "Arm", ["Pivot"] = null, ["Shadow"] = "Pivot", ["Sprite"] = "Shadow", ["Mote"] = "Shadow",
            ["Spin"] = null, ["Turn"] = null, ["Blink"] = null, ["Sparks"] = null,
        }, parents);
        // 옮기지 못한 것: 색(틴트) 곡선, 파티클
        // 이벤트 Say는 인자가 둘(글·실수)이라 글만 옮기고 알림
        Assert.Equal(3, result.Warnings.Count);
        Assert.Contains(Chickxel.Core.Localization.CoreStrings.FormatEngineImport_Warning_EventArguments(name: "Say"), result.Warnings);
        Assert.Contains(Chickxel.Core.Localization.CoreStrings.EngineImport_Warning_Tint, result.Warnings);
        Assert.Contains(Chickxel.Core.Localization.CoreStrings.EngineImport_Warning_Particles, result.Warnings);
        var byName = scene.Objects.ToDictionary(o => o.Name);
        AnimObject PictureOf(AnimObject o) => scene.Objects.FirstOrDefault(c => c.ParentId == o.Id && c.Name == "Sprite") ?? o;

        // 스프라이트: 텍스처에서 자른 칸과 피벗(Unity는 왼쪽 아래 원점)
        var textures = new Dictionary<string, PixelImage>();
        var sprites = new Dictionary<string, (PixelImage Image, double PivotX, double PivotY)>();
        foreach (var s in json.RootElement.GetProperty("sprites").EnumerateArray())
        {
            string file = s.GetProperty("texture").GetString()!;
            if (!textures.TryGetValue(file, out var texture)) textures[file] = texture = PngIO.Load(Fixture("unity-anim", file));
            int x = s.GetProperty("x").GetInt32(), y = s.GetProperty("y").GetInt32(), w = s.GetProperty("w").GetInt32(), h = s.GetProperty("h").GetInt32();
            sprites[s.GetProperty("name").GetString()!] = (texture.Crop(new System.Drawing.Rectangle(x, texture.Height - y - h, w, h)),
                s.GetProperty("pivotX").GetDouble(), h - s.GetProperty("pivotY").GetDouble());
        }

        int clipIndex = 0;
        foreach (var clip in json.RootElement.GetProperty("clips").EnumerateArray())
        {
            scene.SelectAction(clipIndex);
            Assert.Equal(clip.GetProperty("name").GetString(), scene.Action.Name);
            bool loop = clip.GetProperty("loop").GetBoolean();
            Assert.Equal(loop, scene.Action.Loop);
            var frames = clip.GetProperty("frames");
            // Unity는 0초부터 끝 시각까지 샘플했다. 되풀이하는 클립의 끝 시각은 처음과 같은 때라 그 앞 프레임까지, 한 번 트는 클립은 끝 모습까지
            Assert.Equal(loop ? frames.GetArrayLength() - 1 : frames.GetArrayLength(), scene.Length);
            for (int f = 0; f < scene.Length; f++)
            {
                var drawn = new List<(int Order, string Name)>();
                foreach (var e in frames[f].EnumerateArray())
                {
                    string name = e.GetProperty("name").GetString()!, who = $"{scene.Action.Name} frame {f} {name}";
                    var o = byName[name];
                    bool active = e.GetProperty("active").GetBoolean();
                    Assert.True(active == scene.IsShown(o, f), who + " active");
                    // 유닛 → 픽셀, y는 위가 +(Unity) → 아래가 +(우리). 오른쪽 1유닛 = 그림 픽셀 +ppu, 위 1유닛 = 그림 픽셀 −ppu
                    double[] origin = Numbers(e.GetProperty("o")), right = Numbers(e.GetProperty("x")), up = Numbers(e.GetProperty("y"));
                    AssertPoint(scene, o, f, 0, 0, origin[0] * ppu, -origin[1] * ppu, 0.05, who);
                    AssertPoint(scene, o, f, (float)ppu, 0, right[0] * ppu, -right[1] * ppu, 0.05, who);
                    AssertPoint(scene, o, f, 0, -(float)ppu, up[0] * ppu, -up[1] * ppu, 0.05, who);
                    if (!e.TryGetProperty("sprite", out var spriteName)) continue;
                    var picture = PictureOf(o);
                    bool enabled = e.GetProperty("enabled").GetBoolean() && spriteName.GetString()!.Length > 0;
                    if (!enabled)
                    {
                        AssertPicture(scene, picture, f, null, 0, 0, who);
                        continue;
                    }
                    var (image, pivotX, pivotY) = sprites[spriteName.GetString()!];
                    bool flip = e.GetProperty("flipX").GetBoolean();
                    // 그림을 바꿔 끼우는 오브젝트는 모든 그림의 피벗을 한 픽셀 자리에 맞추므로, 피벗이 반 픽셀 어긋나는 스프라이트는 반 픽셀까지 옮겨질 수 있음
                    AssertPicture(scene, picture, f, flip ? FlipX(image) : image, flip ? -(image.Width - pivotX) : -pivotX, -pivotY, who, picture.Frames.Count > 1 ? 0.501 : 1e-3);
                    if (!active) continue;
                    // Unity의 알파는 부모를 따르지 않음 → 우리 쪽은 부모까지 곱한 불투명도가 그 값
                    Assert.True(Math.Abs(e.GetProperty("alpha").GetDouble() - scene.OpacityOf(picture, f)) <= 0.01, $"{who} alpha {scene.OpacityOf(picture, f)}");
                    drawn.Add((e.GetProperty("order").GetInt32(), name));
                }
                // 그리는 차례: 정렬 순서(sortingOrder). 우리 쪽은 깊이로 그리므로 첫 애니메이션의 차례에 맞춰 들여온다 — 둘째 클립(Spin)은 오브젝트가 X·Y로 돌아
                // 그림 가운데의 깊이가 바뀌므로(Unity는 정렬 순서가 먼저라 그대로) 처음 프레임만 견준다
                if (clipIndex == 0 || f == 0)
                    Assert.True(drawn.OrderBy(d => d.Order).Select(d => d.Name)
                        .SequenceEqual(AnimSceneCompare.DrawOrder(scene, f).Select(o => o.Name == "Sprite" ? scene.Find(o.ParentId)!.Name : o.Name)),
                        $"{scene.Action.Name} frame {f} draw order: {string.Join(" ", AnimSceneCompare.DrawOrder(scene, f).Select(o => o.Name))}");
            }
            clipIndex++;
        }

        // 클립의 m_Events → 이벤트 마커(그 애니메이션의 프레임 = 시각 × 초당 프레임): 이름 = 함수 이름(받는 스크립트가 없는 프리팹이라 그대로),
        // 값 = 정수 인자 / 글 인자(Say는 글과 실수를 함께 가져 글이 값 — 실수는 종류를 바꾸면 보이게 남아 있음)
        Assert.Equal(0, result.SkippedEvents);
        var events = scene.Actions[0].Events;
        Assert.Equal([(3, "Step", AnimEventValueKind.Int), (7, "Say", AnimEventValueKind.Text)], events.Select(e => (e.Frame, e.Name, e.ValueKind)));
        Assert.All(events, e => Assert.Equal(AnimEventKind.Event, e.Kind));
        Assert.Equal(3, events[0].Int);
        Assert.Equal(("hi there", 1.5f), (events[1].Text, events[1].Float));
        Assert.Empty(scene.Actions[1].Events);
    }

    [Fact]
    public void Unity_ClipSavedByUnity_KeepsKeysAndCurveShapes()
    {
        var scene = AnimEngineImport.Import(Fixture("unity-anim", "Hero.prefab")).Scene;
        var body = scene.Objects.Single(o => o.Name == "Body");
        // 위치 x: 직선 → 계단 → 부드러운 곡선 → 무게 있는 탄젠트. 키는 Unity의 키 프레임 그대로(되풀이하는 클립이라 끝 키는 한 프레임 앞)
        var x = body.TrackOf(AnimProperty.PositionX)!;
        Assert.Equal([0, 3, 6, 9, 11], x.Keys.Select(k => k.Frame));
        Assert.Equal((AnimEase.Linear, null), (x.Keys[0].Ease, x.Keys[0].Shape));
        Assert.Equal(AnimEase.Step, x.Keys[1].Ease);
        Assert.NotNull(x.Keys[3].Shape);
        // 그림 바꾸기: 한 프레임 그림 재생 키(빨강 0 → 노랑 → 통짜 → 빨강)
        var swap = body.TrackOf(AnimProperty.Clip)!;
        Assert.Equal([0, 4, 7, 10], swap.Keys.Select(k => k.Frame));
        Assert.All(swap.Keys, k => Assert.Equal(AnimClipKind.Frame, k.Clip!.Kind));
        Assert.Equal(3, body.Frames.Count);
        // 팔: 오일러 곡선(천천히 시작해 천천히 멈춤, 한 바퀴 넘게)은 키 둘 그대로. 되풀이하는 클립은 끝 키를 한 프레임 앞(11)에 두므로 모양은 직접 다듬은 곡선으로 옮겨짐
        var arm = scene.Objects.Single(o => o.Name == "Arm");
        Assert.Equal([0, 11], arm.TrackOf(AnimProperty.RotationZ)!.Keys.Select(k => k.Frame));
        Assert.NotNull(arm.TrackOf(AnimProperty.RotationZ)!.Keys[0].Shape);
        Assert.Equal(-30, arm.BaseValue(AnimProperty.RotationZ), 1e-3);
        // 한 번 트는 클립(Spin)의 같은 모양은 끝까지 있으므로 이름 있는 모양 그대로
        scene.SelectAction(1);
        var spinX = body.TrackOf(AnimProperty.PositionX)!;
        Assert.Equal([0, 6], spinX.Keys.Select(k => k.Frame));
        Assert.Equal(AnimEase.EaseInOut, spinX.Keys[0].Ease);
    }

    [Fact]
    public void Unity_OpensFromTheClipSavedByUnity_FindingTheControllerAndPrefab()
    {
        var scene = AnimEngineImport.Import(Fixture("unity-anim", "Spin.anim")).Scene;
        Assert.Equal(["Move", "Spin"], scene.Actions.Select(a => a.Name));
        Assert.Equal("Spin", scene.Action.Name);
        Assert.Equal(11, scene.Objects.Count);
    }

    // ───────────── Godot ─────────────

    [Fact]
    public void Godot_SceneSavedByGodot_MatchesWhatGodotSampled()
    {
        var result = AnimEngineImport.Import(Fixture("godot-anim", "hero.tscn"));
        var scene = result.Scene;
        using var json = JsonDocument.Parse(File.ReadAllText(Fixture("godot-anim", "expected.json")));
        var textures = new Dictionary<string, PixelImage>();
        PixelImage Texture(string file) => textures.TryGetValue(file, out var t) ? t : textures[file] = PngIO.Load(Fixture("godot-anim", "art", file));

        Assert.Equal(12, scene.Fps);
        Assert.Equal(["move", "spin"], scene.Actions.Select(a => a.Name));
        // 맨 위 노드(Hero)는 아무 일도 하지 않아 빼고, AnimationPlayer는 오브젝트가 아님. 파티클 노드는 자리(빈 오브젝트)만 남기고 알림
        Assert.Equal(["Body", "Arm", "Hand", "Pivot", "Shadow", "Blink", "Slide", "Walker", "Sparks"], scene.Tree().Select(t => t.Object.Name));
        Assert.Contains(result.Warnings, w => w.Contains("skew", StringComparison.Ordinal));
        // 메서드 say는 인자가 둘이라 첫 인자만 옮기고 알림
        Assert.Equal(3, result.Warnings.Count);
        Assert.Contains(Chickxel.Core.Localization.CoreStrings.FormatEngineImport_Warning_EventArguments(name: "say"), result.Warnings);
        var byName = scene.Objects.ToDictionary(o => o.Name);

        int clipIndex = 0;
        foreach (var clip in json.RootElement.GetProperty("clips").EnumerateArray())
        {
            scene.SelectAction(clipIndex);
            Assert.Equal(clip.GetProperty("name").GetString(), scene.Action.Name);
            Assert.Equal(clip.GetProperty("loop").GetBoolean(), scene.Action.Loop);
            var frames = clip.GetProperty("frames");
            // 되풀이는 끝 시각 앞 프레임까지, 한 번 트는 것은 끝 모습까지
            Assert.Equal(frames.GetArrayLength(), scene.Length);
            int f = 0;
            foreach (var frame in frames.EnumerateArray())
            {
                var drawn = new List<(double Z, int Index, string Name)>();
                int index = 0;
                foreach (var e in frame.EnumerateArray())
                {
                    string name = e.GetProperty("name").GetString()!, who = $"{scene.Action.Name} frame {f} {name}";
                    var o = byName[name];
                    bool visible = e.GetProperty("visible").GetBoolean();
                    Assert.True(visible == scene.IsShown(o, f), who + " visible");
                    double[] origin = Numbers(e.GetProperty("o")), x = Numbers(e.GetProperty("x")), y = Numbers(e.GetProperty("y"));
                    AssertPoint(scene, o, f, 0, 0, origin[0], origin[1], 0.05, who);
                    AssertPoint(scene, o, f, 1, 0, x[0], x[1], 0.05, who);
                    // Slide는 move에서 skew가 바뀐다(가져오지 않는 값 — 알림에 남음): 세로 축 점은 견주지 않는다
                    if (name != "Slide" || scene.Action.Name != "move") AssertPoint(scene, o, f, 0, 1, y[0], y[1], 0.05, who);
                    if (visible) Assert.True(Math.Abs(e.GetProperty("alpha").GetDouble() - scene.OpacityOf(o, f)) <= 0.01, $"{who} alpha {scene.OpacityOf(o, f)}");
                    index++;
                    if (!e.TryGetProperty("src", out var srcElement)) continue;
                    double[] src = Numbers(srcElement), rect = Numbers(e.GetProperty("rect"));
                    var picture = Texture(e.GetProperty("file").GetString()!).Crop(new System.Drawing.Rectangle((int)src[0], (int)src[1], (int)src[2], (int)src[3]));
                    if (e.GetProperty("flipH").GetBoolean()) picture = FlipX(picture);
                    AssertPicture(scene, o, f, picture, rect[0], rect[1], who);
                    if (visible) drawn.Add((e.GetProperty("z").GetDouble(), index, name));
                }
                // 그리는 차례: z_index(부모 것을 더함) → 트리 차례
                Assert.Equal(drawn.OrderBy(d => d.Z).ThenBy(d => d.Index).Select(d => d.Name), AnimSceneCompare.DrawOrder(scene, f).Select(o => o.Name));
                f++;
            }
            clipIndex++;
        }

        // 메서드 트랙 → 이벤트 마커: 이름 = 메서드 이름, 값 = 첫 인자(정수 3 / 글 "hi there" — 둘째 인자 1.5는 옮기지 않음). 받는 노드(Body)는 마커에 없음
        Assert.Equal(0, result.SkippedEvents);
        var events = scene.Actions[0].Events;
        Assert.Equal([(3, "step", AnimEventValueKind.Int), (7, "say", AnimEventValueKind.Text)], events.Select(e => (e.Frame, e.Name, e.ValueKind)));
        Assert.All(events, e => Assert.Equal(AnimEventKind.Event, e.Kind));
        Assert.Equal(3, events[0].Int);
        Assert.Equal("hi there", events[1].Text);
        Assert.Empty(scene.Actions[1].Events);
    }

    [Fact]
    public void Godot_AnimatedSprite_BecomesFramesWithTagsAndDurations()
    {
        var scene = AnimEngineImport.Import(Fixture("godot-anim", "hero.tscn")).Scene;
        var walker = scene.Objects.Single(o => o.Name == "Walker");
        // SpriteFrames의 애니메이션 default(2프레임, 6fps) · run(3프레임, 12fps — 둘째는 두 배 길이)이 이어 붙은 프레임과 태그
        Assert.Equal(5, walker.Frames.Count);
        Assert.Equal([new AnimFrameTag("default", 0, 1), new AnimFrameTag("run", 2, 4)], walker.Tags);
        Assert.Equal([167, 167, 83, 167, 83], walker.FrameDurations);
        // 자동 재생이 아니라 지금 프레임(run의 1번 = 이어 붙인 3번)에 멈춰 있음
        Assert.Equal(new AnimClip(AnimClipKind.Frame, From: 3), walker.BaseClip);
    }
}
