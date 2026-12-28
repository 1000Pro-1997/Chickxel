using System.Drawing;
using System.Text.Json;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 영역·사용자 데이터 내보내기: Aseprite 형식 JSON(<c>meta.slices</c> — Aseprite 1.3.18이 <c>--list-slices</c>로 만든 JSON과 같은 꼴·좌표 규칙),
/// Unity 프리팹·클립(BoxCollider2D·빈 오브젝트 — Unity 6000.3 배치 모드에서 클립을 프레임마다 샘플해 확인함), Godot 씬(Area2D·Marker2D — Godot 4 headless로 확인함).
/// </summary>
public class RegionExportTests
{
    /// <summary>
    /// 16×12, 프레임 4개(100·100·200·100ms), 태그 attack = 1~2, 캔버스 피벗 아래 가운데 (8, 12), PPU 16. 그림은 프레임 i에 (3+i, 3) 6×4 빨간 사각형.
    /// 영역: hit 상자(프레임 1 (3,2,5,6) + 가운데 칸·피벗, 프레임 2 (6,2,5,6), 프레임 3부터 없음), muzzle 점(프레임 0 (9,4), 프레임 2 (12,3)), body 상자(캔버스 전체).
    /// </summary>
    internal static SpriteProject Fighter(bool annotate = true)
    {
        var p = new SpriteProject(16, 12);
        for (int i = 1; i < 4; i++) p.AddFrame();
        p.SetFrameDuration(2, 200);
        p.SetLayerProperties(0, name: "Body");
        for (int f = 0; f < 4; f++)
        {
            var s = p.BeginCelStroke(0, f);
            for (int y = 3; y < 7; y++)
                for (int x = 3 + f; x < 9 + f; x++) s.Set(x, y, new Color32(255, 0, 0, 255));
            Assert.True(p.CommitCelStroke("칠"));
        }
        p.Edit("설정", ProjectChange.Settings, () =>
        {
            p.Sprite.DefaultPivot = new Pivot(0.5f, 0f);
            p.Sprite.PixelsPerUnit = 16;
        });
        p.AddTag("attack", 1, 2);
        if (!annotate) return p;
        p.SetTagUserData(0, "tag-data");
        p.SetLayerUserData(0, "layer-data");
        p.AddRegion("hit", RegionKind.Box, 1, new RegionShape(new Rectangle(3, 2, 5, 6), new Rectangle(1, 1, 3, 4), new Point(2, 5)), new Color32(255, 0, 0));
        p.SetRegion(0, p.Regions[0] with { UserData = "damage=3" });
        p.SetRegionKey(0, 2, new RegionShape(new Rectangle(6, 2, 5, 6)));
        p.SetRegionKey(0, 3, null);
        p.AddRegion("muzzle", RegionKind.Point, 0, RegionShape.At(9, 4), new Color32(0, 0, 255));
        p.SetRegionKey(1, 2, RegionShape.At(12, 3));
        p.AddRegion("body", RegionKind.Box, 0, new RegionShape(new Rectangle(0, 0, 16, 12)), new Color32(0, 255, 0));
        return p;
    }

    private static string Json(JsonElement e) => e.GetRawText().Replace(" ", "").Replace("\n", "").Replace("\r", "");

    // ───────────── JSON ─────────────

    [Fact]
    public void Json_WritesSlicesTagDataAndLayerData_LikeAseprite()
    {
        using var dir = new TempDir();
        var p = Fighter();
        p.Export.Engine = ExportEngine.Json;
        ProjectIO.SaveWithExport(p, null, dir.File("fighter.chickxel"));
        using var doc = JsonDocument.Parse(File.ReadAllText(dir.File("fighter.json")));
        var meta = doc.RootElement.GetProperty("meta");

        Assert.Equal("""[{"name":"attack","from":1,"to":2,"direction":"forward","data":"tag-data"}]""", Json(meta.GetProperty("frameTags")));
        Assert.Equal("""[{"name":"Body","opacity":255,"data":"layer-data"}]""", Json(meta.GetProperty("layers")));
        var slices = meta.GetProperty("slices");
        Assert.Equal(3, slices.GetArrayLength());
        // Aseprite: { "name", "color": "#rrggbbaa", "data", "keys": [{ "frame", "bounds", "center", "pivot" }] }
        Assert.Equal(
            """{"name":"hit","color":"#ff0000ff","data":"damage=3","keys":[""" +
            """{"frame":1,"bounds":{"x":3,"y":2,"w":5,"h":6},"center":{"x":1,"y":1,"w":3,"h":4},"pivot":{"x":2,"y":5}},""" +
            """{"frame":2,"bounds":{"x":6,"y":2,"w":5,"h":6}},""" +
            """{"frame":3,"bounds":{"x":0,"y":0,"w":0,"h":0}}]}""", Json(slices[0]));
        // 점: 한 칸 bounds + pivot (0, 0)
        Assert.Equal(
            """{"name":"muzzle","color":"#0000ffff","keys":[""" +
            """{"frame":0,"bounds":{"x":9,"y":4,"w":1,"h":1},"pivot":{"x":0,"y":0}},""" +
            """{"frame":2,"bounds":{"x":12,"y":3,"w":1,"h":1},"pivot":{"x":0,"y":0}}]}""", Json(slices[1]));
        Assert.Equal("""{"name":"body","color":"#00ff00ff","keys":[{"frame":0,"bounds":{"x":0,"y":0,"w":16,"h":12}}]}""", Json(slices[2]));
    }

    [Fact]
    public void Json_SliceCoordinates_ScaleWithTheSheet_AndIgnoreTrim()
    {
        using var dir = new TempDir();
        var p = Fighter();
        p.Export.Engine = ExportEngine.Json;
        p.Export.Common.Scale = 3;
        p.Export.Common.Trim = true;
        ProjectIO.SaveWithExport(p, null, dir.File("fighter.chickxel"));
        using var doc = JsonDocument.Parse(File.ReadAllText(dir.File("fighter.json")));

        // 칸은 잘라 냈고(프레임 0의 그림 (3,3) 6×4 → ×3), 원래 크기는 캔버스 × 배율
        var first = doc.RootElement.GetProperty("frames").EnumerateObject().First().Value;
        Assert.True(first.GetProperty("trimmed").GetBoolean());
        Assert.Equal("""{"x":9,"y":9,"w":18,"h":12}""", Json(first.GetProperty("spriteSourceSize")));
        Assert.Equal("""{"w":48,"h":36}""", Json(first.GetProperty("sourceSize")));
        // 슬라이스는 원래 프레임(sourceSize) 좌표 × 배율 — Aseprite --scale 3 --trim과 같다
        var slices = doc.RootElement.GetProperty("meta").GetProperty("slices");
        Assert.Equal("""{"frame":1,"bounds":{"x":9,"y":6,"w":15,"h":18},"center":{"x":3,"y":3,"w":9,"h":12},"pivot":{"x":6,"y":15}}""", Json(slices[0].GetProperty("keys")[0]));
        Assert.Equal("""{"frame":0,"bounds":{"x":27,"y":12,"w":3,"h":3},"pivot":{"x":0,"y":0}}""", Json(slices[1].GetProperty("keys")[0]));
        Assert.Equal("""{"frame":0,"bounds":{"x":0,"y":0,"w":48,"h":36}}""", Json(slices[2].GetProperty("keys")[0]));
    }

    [Fact]
    public void Json_WithoutRegionsOrUserData_HasTheOldShape()
    {
        using var dir = new TempDir();
        var p = Fighter(annotate: false);
        p.Export.Engine = ExportEngine.Json;
        ProjectIO.SaveWithExport(p, null, dir.File("fighter.chickxel"));
        using var doc = JsonDocument.Parse(File.ReadAllText(dir.File("fighter.json")));
        var meta = doc.RootElement.GetProperty("meta");
        Assert.Equal(["app", "image", "format", "size", "scale", "frameTags"], meta.EnumerateObject().Select(m => m.Name));
        Assert.Equal("""[{"name":"attack","from":1,"to":2,"direction":"forward"}]""", Json(meta.GetProperty("frameTags")));
    }

    // ───────────── Unity ─────────────

    private static SpriteProject UnityFighter(bool annotate = true)
    {
        var p = Fighter(annotate);
        p.Export.Engine = ExportEngine.Unity;
        p.Export.WritePrefab = true;
        p.Export.WriteAnimations = true;
        return p;
    }

    /// <summary>YAML에서 <paramref name="from"/> 다음에 처음 나오는 <paramref name="key"/> 줄의 값.</summary>
    private static string After(string yaml, string from, string key)
    {
        int i = yaml.IndexOf(from, StringComparison.Ordinal);
        Assert.True(i >= 0, from);
        int k = yaml.IndexOf(key, i, StringComparison.Ordinal);
        Assert.True(k >= 0, key);
        return yaml[(k + key.Length)..yaml.IndexOf('\n', k)].Trim();
    }

    /// <summary>클립의 값 곡선(<c>m_FloatCurves</c> 구역만): (경로, 속성) → 키(시각, 값).</summary>
    private static Dictionary<(string Path, string Attribute), List<(string Time, string Value)>> FloatCurves(string clip)
    {
        int start = clip.IndexOf("  m_FloatCurves:", StringComparison.Ordinal), end = clip.IndexOf("  m_PPtrCurves", StringComparison.Ordinal);
        var curves = new Dictionary<(string, string), List<(string, string)>>();
        if (start < 0) return curves;
        var keys = new List<(string, string)>();
        string? time = null, attribute = null;
        foreach (var raw in clip[start..end].Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("time:", StringComparison.Ordinal)) time = line[5..].Trim();
            else if (line.StartsWith("value:", StringComparison.Ordinal)) keys.Add((time!, line[6..].Trim()));
            else if (line.StartsWith("tangentMode:", StringComparison.Ordinal)) Assert.Equal("103", line[12..].Trim()); // 양쪽 상수
            else if (line.StartsWith("attribute:", StringComparison.Ordinal)) attribute = line[10..].Trim();
            else if (line.StartsWith("path:", StringComparison.Ordinal))
            {
                curves[(line[5..].Trim(), attribute!)] = keys;
                keys = [];
            }
        }
        return curves;
    }

    [Fact]
    public void Unity_PrefabHasTriggerBoxesAndPointObjects_ClipsMoveThemInSteps()
    {
        using var dir = new TempDir();
        var p = UnityFighter();
        ProjectIO.SaveWithExport(p, null, dir.File("fighter.chickxel"));
        var prefab = File.ReadAllText(dir.File("fighter.prefab"));

        // 맨 위(스프라이트, 피벗 (8,12)) 아래 자식 셋. 좌표 = (픽셀 − 피벗) ÷ 16, y 위로.
        Assert.Equal(2, prefab.Split("\nBoxCollider2D:").Length - 1);
        // hit: 첫 프레임에 없어 처음 나타나는 모양(가운데 (5.5,5), 5×6)을 꺼 둔다
        var hit = prefab[prefab.IndexOf("m_Name: hit", StringComparison.Ordinal)..];
        Assert.Equal("{x: 0, y: 0, z: 0}", After(hit, "Transform:", "m_LocalPosition:"));
        Assert.Equal("0", After(hit, "BoxCollider2D:", "m_Enabled:"));
        Assert.Equal("1", After(hit, "BoxCollider2D:", "m_IsTrigger:"));
        Assert.Equal("{x: -0.15625, y: 0.4375}", After(hit, "BoxCollider2D:", "m_Offset:"));
        Assert.Equal("{x: 0.3125, y: 0.375}", After(hit, "BoxCollider2D:", "m_Size:"));
        // muzzle: (9,4) → (1/16, 8/16), 콜라이더 없는 빈 오브젝트
        var muzzle = prefab[prefab.IndexOf("m_Name: muzzle", StringComparison.Ordinal)..];
        Assert.Equal("{x: 0.0625, y: 0.5, z: 0}", After(muzzle, "Transform:", "m_LocalPosition:"));
        // body: 캔버스 전체 — 가운데 (8,6) → (0, 0.375), 1 × 0.75
        var body = prefab[prefab.IndexOf("m_Name: body", StringComparison.Ordinal)..];
        Assert.Equal("1", After(body, "BoxCollider2D:", "m_Enabled:"));
        Assert.Equal("{x: 0, y: 0.375}", After(body, "BoxCollider2D:", "m_Offset:"));
        Assert.Equal("{x: 1, y: 0.75}", After(body, "BoxCollider2D:", "m_Size:"));

        // attack 클립(프레임 1 100ms, 2 200ms → 길이 0.3): hit가 켜지고 프레임 2에서 3px 오른쪽으로, muzzle은 (12,3)으로. 프리팹 값과 같은 것은 곡선 없음.
        var clip = File.ReadAllText(dir.File("fighter_attack.anim"));
        Assert.Equal("0.3", After(clip, "m_AnimationClipSettings", "m_StopTime:"));
        var curves = FloatCurves(clip);
        Assert.Equal([("hit", "m_Offset.x"), ("hit", "m_Enabled")], curves.Keys);
        Assert.Equal([("0", "-0.15625"), ("0.1", "0.03125")], curves[("hit", "m_Offset.x")]);
        Assert.Equal([("0", "1")], curves[("hit", "m_Enabled")]);
        Assert.Contains("classID: 61", clip);
        var moves = clip[clip.IndexOf("  m_PositionCurves:", StringComparison.Ordinal)..clip.IndexOf("  m_ScaleCurves", StringComparison.Ordinal)];
        Assert.Equal("muzzle", After(moves, "m_Curve:", "path:"));
        Assert.Contains("time: 0\n        value: {x: 0.0625, y: 0.5, z: 0}", moves);
        Assert.Contains("time: 0.1\n        value: {x: 0.25, y: 0.5625, z: 0}", moves);
    }

    [Fact]
    public void Unity_AbsentFrames_DisableTheBox_AndDeactivateThePoint()
    {
        using var dir = new TempDir();
        var p = UnityFighter();
        p.RemoveTag(0); // 클립 하나: 모든 프레임(0 ~ 3: 0, 0.1, 0.2, 0.4초)
        p.SetRegionKey(1, 3, null); // muzzle도 프레임 3부터 없음
        ProjectIO.SaveWithExport(p, null, dir.File("fighter.chickxel"));
        var curves = FloatCurves(File.ReadAllText(dir.File("fighter.anim")));

        Assert.Equal([("0", "0"), ("0.1", "1"), ("0.4", "0")], curves[("hit", "m_Enabled")]);
        // 없는 프레임은 값을 앞 프레임 그대로 둔다(프레임 0은 프리팹 값 = 처음 나타나는 모양)
        Assert.Equal([("0", "-0.15625"), ("0.2", "0.03125")], curves[("hit", "m_Offset.x")]);
        Assert.Equal([("0", "1"), ("0.4", "0")], curves[("muzzle", "m_IsActive")]);
        Assert.DoesNotContain(curves.Keys, k => k.Path == "body");
    }

    [Fact]
    public void Unity_WithoutRegions_WritesNoCollidersOrFloatCurves()
    {
        using var dir = new TempDir();
        ProjectIO.SaveWithExport(UnityFighter(annotate: false), null, dir.File("fighter.chickxel"));
        var prefab = File.ReadAllText(dir.File("fighter.prefab"));
        Assert.DoesNotContain("BoxCollider2D", prefab);
        Assert.Contains("m_Children: []", prefab);
        Assert.Equal(1, prefab.Split("\nGameObject:").Length - 1);
        var clip = File.ReadAllText(dir.File("fighter_attack.anim"));
        Assert.Contains("  m_FloatCurves: []\n", clip);
        Assert.Contains("  m_PositionCurves: []\n", clip);
        Assert.Contains("  m_EditorCurves: []\n", clip);
        Assert.Equal("0.3", After(clip, "m_AnimationClipSettings", "m_StopTime:"));
    }

    [Fact]
    public void Unity_PartsRig_RegionNamesDoNotCollideWithLayerObjects()
    {
        using var dir = new TempDir();
        var p = new SpriteProject(16, 16);
        var arm = p.AddPart(null, "hit", 4, 4, new Point(2, 2));
        var s = p.BeginCelStroke(p.IndexOf(arm), 0);
        s.Set(0, 0, new Color32(255, 0, 0, 255));
        Assert.True(p.CommitCelStroke("칠"));
        p.AddRegion("hit", RegionKind.Box, 0, new RegionShape(new Rectangle(0, 0, 16, 16)));
        p.Export.ExportParts = true;
        p.Export.Engine = ExportEngine.Unity;
        p.Export.WritePrefab = true;
        ProjectIO.SaveWithExport(p, null, dir.File("rig.chickxel"));
        var prefab = File.ReadAllText(dir.File("rig.prefab"));
        Assert.Contains("m_Name: hit\n", prefab);
        Assert.Contains("m_Name: hit_1\n", prefab);
        // 캔버스 피벗(가운데) 기준: 캔버스 전체 상자는 가운데 0, 1 × 1(PPU 16)
        var region = prefab[prefab.IndexOf("m_Name: hit_1", StringComparison.Ordinal)..];
        Assert.Equal("{x: 0, y: 0}", After(region, "BoxCollider2D:", "m_Offset:"));
        Assert.Equal((16 / p.Sprite.PixelsPerUnit).ToString(System.Globalization.CultureInfo.InvariantCulture), After(region, "BoxCollider2D:", "m_Size:").Split(',')[0][4..]);
    }

    // ───────────── Godot ─────────────

    private static SpriteProject GodotFighter(bool annotate = true)
    {
        var p = Fighter(annotate);
        p.Export.Engine = ExportEngine.Godot;
        p.Export.GodotScene = true;
        return p;
    }

    [Fact]
    public void Godot_SceneHasAreaAndMarkerNodes_DrivenByTheShownFrame()
    {
        using var dir = new TempDir();
        ProjectIO.SaveWithExport(GodotFighter(), null, dir.File("fighter.chickxel"));
        var scene = File.ReadAllText(dir.File("fighter.tscn"));

        // 자원: SpriteFrames 1 + 스크립트 1 + 상자 모양 2 (+ 1)
        Assert.StartsWith("[gd_scene load_steps=5 format=3]\n", scene);
        Assert.Contains("[sub_resource type=\"GDScript\" id=\"GDScript_regions\"]\nscript/source = \"extends AnimatedSprite2D\n", scene);
        Assert.Contains("frame_changed.connect(_apply_regions)", scene);
        Assert.Contains("script = SubResource(\"GDScript_regions\")\n", scene);
        // 첫 애니메이션 attack의 첫 프레임(1)이 처음 모습: 노드 원점 = 캔버스 피벗 (8, 12)
        Assert.Contains("[sub_resource type=\"RectangleShape2D\" id=\"RectangleShape2D_0\"]\nsize = Vector2(5, 6)\n", scene);
        Assert.Contains("[node name=\"hit\" type=\"Area2D\" parent=\".\"]\nmetadata/user_data = \"damage=3\"\n", scene);
        Assert.Contains(
            "[node name=\"CollisionShape2D\" type=\"CollisionShape2D\" parent=\"hit\"]\nposition = Vector2(-2.5, -7)\nshape = SubResource(\"RectangleShape2D_0\")\ndebug_color = Color(1, 0, 0, 0.42)\n",
            scene);
        Assert.Contains("[node name=\"muzzle\" type=\"Marker2D\" parent=\".\"]\nposition = Vector2(1, -8)\n", scene);
        Assert.Contains("[sub_resource type=\"RectangleShape2D\" id=\"RectangleShape2D_1\"]\nsize = Vector2(16, 12)\n", scene);
        // 애니메이션 → 노드 → 프레임마다 값(재생 차례: 프레임 1, 2)
        Assert.Contains(
            "region_frames = {\n\"attack\": {\n" +
            "\"hit\": [Rect2(-5, -10, 5, 6), Rect2(-2, -10, 5, 6)],\n" +
            "\"muzzle\": [Vector2(1, -8), Vector2(4, -9)],\n" +
            "\"body\": [Rect2(-8, -12, 16, 12), Rect2(-8, -12, 16, 12)]\n}\n}\n", scene);
    }

    [Fact]
    public void Godot_AbsentFrames_AreNull_AndStartDisabled()
    {
        using var dir = new TempDir();
        var p = GodotFighter();
        p.RemoveTag(0); // 애니메이션 default = 모든 프레임, 처음 모습 = 프레임 0
        p.Export.Common.Scale = 2;
        ProjectIO.SaveWithExport(p, null, dir.File("fighter.chickxel"));
        var scene = File.ReadAllText(dir.File("fighter.tscn"));
        // 배율 2: 좌표·크기 2배, 원점 = 피벗 (16, 24)
        Assert.Contains("\"hit\": [null, Rect2(-10, -20, 10, 12), Rect2(-4, -20, 10, 12), null],\n", scene);
        Assert.Contains("\"muzzle\": [Vector2(2, -16), Vector2(2, -16), Vector2(8, -18), Vector2(8, -18)],\n", scene);
        Assert.Contains("position = Vector2(-5, -14)\nshape = SubResource(\"RectangleShape2D_0\")\ndisabled = true\n", scene);
    }

    [Fact]
    public void Godot_WithoutRegions_SceneIsTheOldText()
    {
        using var dir = new TempDir();
        ProjectIO.SaveWithExport(GodotFighter(annotate: false), null, dir.File("fighter.chickxel"));
        Assert.Equal(
            "[gd_scene load_steps=2 format=3]\n\n" +
            "[ext_resource type=\"SpriteFrames\" path=\"fighter.tres\" id=\"1\"]\n\n" +
            "[node name=\"fighter\" type=\"AnimatedSprite2D\"]\n" +
            "texture_filter = 1\n" +
            "sprite_frames = ExtResource(\"1\")\n" +
            "animation = &\"attack\"\n" +
            "autoplay = \"attack\"\n" +
            "centered = false\n" +
            "offset = Vector2(-8, -12)\n",
            File.ReadAllText(dir.File("fighter.tscn")));
    }
}
