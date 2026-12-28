using System.Globalization;
using System.Text;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 엔진 애니메이션 다시 열기(<see cref="AnimEngineImport"/>) — 남이 준 파일 방어: 크기·겹침·개수 한도, 자기 자신이나 서로를 부모로 가리키는 계층,
/// 프로젝트 뿌리(<c>Assets</c>·<c>project.godot</c>) 밖을 가리키는 경로. 한도를 넘으면 알기 쉬운 오류(<see cref="InvalidDataException"/>)로 끝나거나
/// 그 파일만 건너뛰고 알림을 남긴다(스택을 넘치거나 큰 메모리를 잡지 않음).
/// </summary>
public class AnimEngineImportDefenseTests
{
    private const string UnityHead = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n";

    private static string GameObject(long id, string name) => string.Create(CultureInfo.InvariantCulture, $"--- !u!1 &{id}\nGameObject:\n  m_Name: {name}\n  m_IsActive: 1\n");

    private static string Transform(long id, long gameObject, long father, params long[] children)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"--- !u!4 &{id}\nTransform:\n  m_GameObject: {{fileID: {gameObject}}}\n");
        sb.Append("  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 1, y: 2, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n");
        sb.Append(children.Length == 0 ? "  m_Children: []\n" : "  m_Children:\n");
        foreach (long c in children) sb.Append(CultureInfo.InvariantCulture, $"  - {{fileID: {c}}}\n");
        sb.Append(CultureInfo.InvariantCulture, $"  m_Father: {{fileID: {father}}}\n");
        return sb.ToString();
    }

    private static string Write(TempDir dir, string name, string text)
    {
        var path = dir.File(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>내용 없이 크기만 큰 파일(디스크·메모리를 쓰지 않음).</summary>
    private static string Huge(TempDir dir, string name, long bytes)
    {
        var path = dir.File(name);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        stream.SetLength(bytes);
        return path;
    }

    private static string Png(TempDir dir, string name)
    {
        var image = new PixelImage(4, 4);
        image.Clear(new Color32(255, 0, 0));
        var path = dir.File(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        PngIO.Save(image, path);
        return path;
    }

    private static string Message(string path) => Assert.Throws<InvalidDataException>(() => AnimEngineImport.Import(path)).Message;

    // ───────────── 크기 ─────────────

    [Theory]
    [InlineData("big.prefab")]
    [InlineData("big.anim")]
    [InlineData("big.controller")]
    [InlineData("big.tscn")]
    public void TextFileOverTheSizeLimit_IsRefusedWithoutReadingIt(string name)
    {
        using var dir = new TempDir();
        var path = Huge(dir, name, 64L * 1024 * 1024 + 1);
        Assert.Equal(CoreStrings.FormatEngineImport_FileTooLarge(name: name), Message(path));
    }

    [Fact]
    public void Godot_TextureOverTheSizeLimit_IsLeftEmptyWithAWarning()
    {
        using var dir = new TempDir();
        Huge(dir, "big.png", 256L * 1024 * 1024 + 1);
        var scene = Write(dir, "hero.tscn",
            "[gd_scene format=3]\n\n[ext_resource type=\"Texture2D\" path=\"big.png\" id=\"1\"]\n\n[node name=\"Top\" type=\"Node2D\"]\n\n" +
            "[node name=\"Body\" type=\"Sprite2D\" parent=\".\"]\ntexture = ExtResource(\"1\")\n");
        var result = AnimEngineImport.Import(scene);
        Assert.Contains(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: "big.png"), result.Warnings);
        Assert.Null(AnimSceneCompare.Content(result.Scene.Objects.Single(o => o.Name == "Body"), 0, result.Scene.Fps));
    }

    // ───────────── 겹침 깊이 ─────────────

    /// <summary>겹침이 아주 깊은 YAML 조각(이름으로 고름 — 글이 커서 테스트 인자로 넘기지 않음).</summary>
    private static string DeepYaml(string kind) => kind switch
    {
        // 들여쓰기가 한 칸씩 깊어지는 매핑 3000단
        "indent" => string.Concat(Enumerable.Range(1, 3000).Select(i => new string(' ', i) + "a:\n")),
        // 한 줄에 겹친 흐름 괄호 10만 개(닫히지 않음 / 닫힘)
        "open-flow" => "  m_Name: " + new string('{', 100_000) + "\n",
        "flow" => "  m_Name: " + new string('[', 100_000) + new string(']', 100_000) + "\n",
        // 한 줄에 겹친 시퀀스 5만 개
        _ => "  m_Component:\n  " + string.Concat(Enumerable.Repeat("- ", 50_000)) + "x\n",
    };

    [Theory]
    [InlineData("indent")]
    [InlineData("open-flow")]
    [InlineData("flow")]
    [InlineData("sequence")]
    public void Unity_YamlNestedTooDeep_IsRefused_NotAStackOverflow(string kind)
    {
        string body = DeepYaml(kind);
        using var dir = new TempDir();
        var prefab = Write(dir, "deep.prefab", UnityHead + "--- !u!1 &100\nGameObject:\n" + body + Transform(400, 100, 0));
        Assert.Equal(CoreStrings.FormatEngineImport_UnityUnreadable(name: "deep.prefab"), Message(prefab));
        // 클립도 같은 판독기
        var clip = Write(dir, "deep.anim", UnityHead + "--- !u!74 &7400000\nAnimationClip:\n" + body);
        Assert.Equal(CoreStrings.FormatEngineImport_UnityUnreadable(name: "deep.anim"), Message(clip));
    }

    [Fact]
    public void Unity_SpriteMetaNestedTooDeep_IsSkippedWithAWarning()
    {
        using var dir = new TempDir();
        AnimEngineExport.Export(AnimEngineExportTests.Scene(), dir.Path, "hero", AnimEngine.Unity);
        var meta = UnityMeta.GetMetaPath(dir.File("hero.png"));
        // guid 줄은 그대로 두고(프리팹이 이 텍스처를 찾게) 그 아래를 3000단 겹친 매핑으로
        File.WriteAllText(meta, string.Join("\n", File.ReadAllLines(meta).Take(2)) + "\nTextureImporter:\n" + string.Concat(Enumerable.Range(1, 3000).Select(i => new string(' ', i) + "a:\n")));
        var result = AnimEngineImport.Import(dir.File("hero.prefab"));
        Assert.Contains(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: "hero.png"), result.Warnings);
        Assert.All(result.Scene.Objects, o => Assert.Null(AnimSceneCompare.Content(o, 0, result.Scene.Fps)));
    }

    [Theory]
    [InlineData('[')]
    [InlineData('{')]
    public void Godot_ValueNestedTooDeep_IsRefused_NotAStackOverflow(char open)
    {
        using var dir = new TempDir();
        var scene = Write(dir, "deep.tscn", "[gd_scene format=3]\n\n[node name=\"Top\" type=\"Node2D\"]\nmetadata/x = " + (open == '[' ? new string('[', 100_000) : string.Concat(Enumerable.Repeat("{\"a\": ", 100_000))) + "\n");
        Assert.NotEmpty(Message(scene));
    }

    [Fact]
    public void Unity_FoldedLines_AreReadAsOneValue_EvenWhenAValueRunsOverManyLines()
    {
        using var dir = new TempDir();
        // Unity가 접어 쓴 줄: 흐름 매핑이 다음 줄로, 큰따옴표 글이 줄 끝 \로 이어짐. 3만 줄에 걸친 흐름 매핑(스크립트가 직렬화한 값 따위)도 한 값으로 읽고 지나감
        var junk = new StringBuilder("  m_Junk: {k0: 0,\n");
        for (int i = 1; i <= 30_000; i++) junk.Append(CultureInfo.InvariantCulture, $"    k{i}: {i},\n");
        junk.Append("    last: 1}\n");
        var prefab = Write(dir, "folded.prefab", UnityHead
            + "--- !u!1 &100\nGameObject:\n  m_Name: \"Fol\\\n    ded \\\"one\\\"\"\n" + junk + "  m_IsActive: 1\n"
            + "--- !u!4 &400\nTransform:\n  m_GameObject: {fileID: 100}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 3,\n    y: -2, z: 0}\n"
            + "  m_LocalScale: {x: 1, y: 1,\n    z: 1}\n  m_Children: []\n  m_Father: {fileID: 0}\n");
        var scene = AnimEngineImport.Import(prefab).Scene;
        var o = Assert.Single(scene.Objects);
        Assert.Equal("Folded \"one\"", o.Name);
        Assert.Equal((3 * scene.PixelsPerUnit, 2 * scene.PixelsPerUnit), (o.BaseValue(AnimProperty.PositionX), o.BaseValue(AnimProperty.PositionY)));
    }

    // ───────────── 계층 ─────────────

    [Fact]
    public void Unity_TransformsThatPointAtThemselvesOrEachOther_StillOpenAsATree()
    {
        using var dir = new TempDir();
        var prefab = Write(dir, "loop.prefab", UnityHead
            // 자기 자신이 부모이자 자식
            + GameObject(100, "Self") + Transform(400, 100, 400, 400)
            // 서로를 부모이자 자식으로
            + GameObject(101, "A") + Transform(401, 101, 402, 402)
            + GameObject(102, "B") + Transform(402, 102, 401, 401)
            // 부모 칸만 서로를 가리킴(자식 목록 없음)
            + GameObject(103, "C") + Transform(403, 103, 404)
            + GameObject(104, "D") + Transform(404, 104, 403));
        var scene = AnimEngineImport.Import(prefab).Scene;
        Assert.Equal(["A", "B", "C", "D", "Self"], scene.Objects.Select(o => o.Name).Order());
        // 고리가 끊겨 모든 오브젝트의 부모 사슬이 맨 위에서 끝남
        foreach (var o in scene.Objects)
        {
            int steps = 0;
            for (var p = o; p is not null; p = scene.Find(p.ParentId)) Assert.True(++steps <= scene.Objects.Count, o.Name + " is its own ancestor");
        }
        Assert.Equal(2, scene.Objects.Count(o => o.ParentId is not null));
    }

    [Fact]
    public void Unity_HierarchyDeeperThanTheLimit_IsRefused()
    {
        using var dir = new TempDir();
        var sb = new StringBuilder(UnityHead);
        // 200단 사슬(한도 128)
        for (int i = 0; i < 200; i++) sb.Append(GameObject(1000 + i, "N" + i)).Append(Transform(5000 + i, 1000 + i, i == 0 ? 0 : 5000 + i - 1));
        Assert.Equal(CoreStrings.EngineImport_TooManyObjects, Message(Write(dir, "chain.prefab", sb.ToString())));
    }

    [Fact]
    public void Godot_HierarchyDeeperThanTheLimit_IsRefused()
    {
        using var dir = new TempDir();
        var sb = new StringBuilder("[gd_scene format=3]\n\n[node name=\"N0\" type=\"Node2D\"]\n");
        string parent = ".";
        for (int i = 1; i < 200; i++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"\n[node name=\"N{i}\" type=\"Node2D\" parent=\"{parent}\"]\n");
            parent = parent == "." ? "N" + i : parent + "/N" + i;
        }
        Assert.Equal(CoreStrings.EngineImport_TooManyObjects, Message(Write(dir, "chain.tscn", sb.ToString())));
    }

    // ───────────── 개수 ─────────────

    [Fact]
    public void Unity_MoreObjectsThanTheLimit_IsRefused()
    {
        using var dir = new TempDir();
        var sb = new StringBuilder(UnityHead);
        for (int i = 0; i < 4097; i++) sb.Append(GameObject(10_000 + i, "N"));
        Assert.Equal(CoreStrings.EngineImport_TooManyObjects, Message(Write(dir, "many.prefab", sb.ToString())));
    }

    [Fact]
    public void Godot_MoreNodesThanTheLimit_IsRefused()
    {
        using var dir = new TempDir();
        var sb = new StringBuilder("[gd_scene format=3]\n\n[node name=\"Top\" type=\"Node2D\"]\n");
        for (int i = 0; i < 4096; i++) sb.Append(CultureInfo.InvariantCulture, $"\n[node name=\"N{i}\" type=\"Node2D\" parent=\".\"]\n");
        Assert.Equal(CoreStrings.EngineImport_TooManyObjects, Message(Write(dir, "many.tscn", sb.ToString())));
    }

    [Fact]
    public void Godot_MoreSpriteFramesThanTheLimit_IsRefused()
    {
        using var dir = new TempDir();
        // AnimatedSprite2D의 SpriteFrames에 프레임 4097개(한도 4096장) — 그림을 하나도 만들기 전에 거절
        var scene = Write(dir, "frames.tscn",
            "[gd_scene format=3]\n\n[sub_resource type=\"SpriteFrames\" id=\"f\"]\nanimations = [{\n\"frames\": ["
            + string.Join(", ", Enumerable.Repeat("{\n\"duration\": 1.0,\n\"texture\": null\n}", 4097))
            + "],\n\"loop\": true,\n\"name\": &\"default\",\n\"speed\": 5.0\n}]\n\n[node name=\"Top\" type=\"Node2D\"]\n\n"
            + "[node name=\"Walker\" type=\"AnimatedSprite2D\" parent=\".\"]\nsprite_frames = SubResource(\"f\")\n");
        Assert.Equal(CoreStrings.EngineImport_TooManyPictures, Message(scene));
    }

    [Fact]
    public void Godot_MoreSpriteCellsThanTheLimit_IsRefused()
    {
        using var dir = new TempDir();
        // 128×128칸으로 나눈 스프라이트의 칸을 프레임마다 바꾸는 트랙(키 5000개): 칸마다 그림 한 장 — 4096장에서 거절
        var image = new PixelImage(128, 128);
        image.Clear(new Color32(0, 255, 0));
        PngIO.Save(image, dir.File("cells.png"));
        var times = string.Join(", ", Enumerable.Range(0, 5000).Select(i => (i / 60.0).ToString("0.0######", CultureInfo.InvariantCulture)));
        var scene = Write(dir, "cells.tscn",
            "[gd_scene format=3]\n\n[ext_resource type=\"Texture2D\" path=\"cells.png\" id=\"1\"]\n\n[sub_resource type=\"Animation\" id=\"a\"]\nlength = 84.0\nstep = 0.0166667\n"
            + "tracks/0/type = \"value\"\ntracks/0/path = NodePath(\"Body:frame\")\ntracks/0/interp = 0\ntracks/0/keys = {\n\"times\": PackedFloat32Array(" + times + "),\n"
            + "\"transitions\": PackedFloat32Array(" + string.Join(", ", Enumerable.Repeat("1", 5000)) + "),\n\"update\": 1,\n\"values\": [" + string.Join(", ", Enumerable.Range(0, 5000)) + "]\n}\n\n"
            + "[sub_resource type=\"AnimationLibrary\" id=\"l\"]\n_data = {\n&\"cells\": SubResource(\"a\")\n}\n\n[node name=\"Top\" type=\"Node2D\"]\n\n"
            + "[node name=\"Body\" type=\"Sprite2D\" parent=\".\"]\ntexture = ExtResource(\"1\")\nhframes = 128\nvframes = 128\n\n"
            + "[node name=\"AnimationPlayer\" type=\"AnimationPlayer\" parent=\".\"]\nlibraries = {\n&\"\": SubResource(\"l\")\n}\n");
        Assert.Equal(CoreStrings.EngineImport_TooManyPictures, Message(scene));
    }

    /// <summary>애니메이션 리소스 글들(<paramref name="animations"/>: id → 내용)을 가진 씬.</summary>
    private static string GodotScene(IEnumerable<(string Id, string Body)> animations)
    {
        var list = animations.ToList();
        var sb = new StringBuilder("[gd_scene format=3]\n");
        foreach (var (id, body) in list) sb.Append(CultureInfo.InvariantCulture, $"\n[sub_resource type=\"Animation\" id=\"{id}\"]\n{body}");
        sb.Append("\n[sub_resource type=\"AnimationLibrary\" id=\"l\"]\n_data = {\n").AppendJoin(",\n", list.Select(a => $"&\"{a.Id}\": SubResource(\"{a.Id}\")")).Append("\n}\n");
        sb.Append("\n[node name=\"Top\" type=\"Node2D\"]\n\n[node name=\"Body\" type=\"Node2D\" parent=\".\"]\n");
        sb.Append("\n[node name=\"AnimationPlayer\" type=\"AnimationPlayer\" parent=\".\"]\nlibraries = {\n&\"\": SubResource(\"l\")\n}\n");
        return sb.ToString();
    }

    [Fact]
    public void Godot_TooManyAnimations_TooLong_TooManyKeys_AreRefused()
    {
        using var dir = new TempDir();
        Assert.Equal(CoreStrings.EngineImport_TooManyAnimations,
            Message(Write(dir, "many.tscn", GodotScene(Enumerable.Range(0, 258).Select(i => ("a" + i, "length = 1.0\n"))))));
        // 30fps로 36000프레임(20분)을 넘는 길이
        Assert.Equal(CoreStrings.EngineImport_TooLong, Message(Write(dir, "long.tscn", GodotScene([("a", "length = 1300.0\nstep = 0.0333333\n")]))));
        string keys = "tracks/0/type = \"value\"\ntracks/0/path = NodePath(\"Body:position:x\")\ntracks/0/interp = 1\ntracks/0/keys = {\n\"times\": PackedFloat32Array("
            + string.Join(", ", Enumerable.Range(0, 200_001)) + "),\n\"transitions\": PackedFloat32Array(1),\n\"update\": 0,\n\"values\": [" + string.Join(", ", Enumerable.Repeat("0.0", 200_001)) + "]\n}\n";
        Assert.Equal(CoreStrings.FormatEngineImport_TooManyKeys(name: "a"), Message(Write(dir, "keys.tscn", GodotScene([("a", "length = 1.0\n" + keys)]))));
    }

    // ───────────── 읽지 않는 파일 ─────────────

    [Fact]
    public void Unity_BinaryAsset_And_Godot3Scene_SayWhatToDo()
    {
        using var dir = new TempDir();
        File.WriteAllBytes(dir.File("binary.prefab"), [0, 0, 0, 0, 0, 0, 0, 22, 0, 0, 0, 0, 50, 48, 50, 50, 0, 255, 254]);
        Assert.Equal(CoreStrings.FormatEngineImport_UnityNotText(name: "binary.prefab"), Message(dir.File("binary.prefab")));
        var old = Write(dir, "old.tscn", "[gd_scene load_steps=1 format=2]\n\n[node name=\"Top\" type=\"Node2D\"]\n");
        Assert.Equal(CoreStrings.FormatEngineImport_GodotOldFormat(name: "old.tscn"), Message(old));
    }

    public static TheoryData<bool> WithProjectFile => new() { true, false };

    [Theory]
    [MemberData(nameof(WithProjectFile))]
    public void Godot_TexturesOutsideTheProjectRoot_AreNotRead(bool projectFile)
    {
        using var dir = new TempDir();
        // 뿌리: project.godot이 있으면 그 폴더(proj), 없으면 씬의 폴더(proj/scenes). 그 밖의 그림은 진짜 PNG여도 읽지 않는다
        var outside = Png(dir, "outside.png");
        Png(dir, Path.Combine("proj", "scenes", "art", "inside.png"));
        if (projectFile) Write(dir, Path.Combine("proj", "project.godot"), "config_version=5\n");
        string absolute = outside.Replace('\\', '/');
        string[] paths = ["res://../outside.png", "res://../../outside.png", "../../outside.png", "art/../../../outside.png", absolute, "file:///" + absolute.TrimStart('/'), "user://outside.png"];
        var sb = new StringBuilder("[gd_scene format=3]\n\n");
        for (int i = 0; i < paths.Length; i++) sb.Append(CultureInfo.InvariantCulture, $"[ext_resource type=\"Texture2D\" path=\"{paths[i]}\" id=\"{i + 1}\"]\n");
        sb.Append(CultureInfo.InvariantCulture, $"[ext_resource type=\"Texture2D\" path=\"{(projectFile ? "res://scenes/art/inside.png" : "art/inside.png")}\" id=\"in\"]\n");
        sb.Append("\n[node name=\"Top\" type=\"Node2D\"]\n");
        for (int i = 0; i < paths.Length; i++) sb.Append(CultureInfo.InvariantCulture, $"\n[node name=\"Out{i}\" type=\"Sprite2D\" parent=\".\"]\ntexture = ExtResource(\"{i + 1}\")\n");
        sb.Append("\n[node name=\"In\" type=\"Sprite2D\" parent=\".\"]\ntexture = ExtResource(\"in\")\n");
        var result = AnimEngineImport.Import(Write(dir, Path.Combine("proj", "scenes", "hero.tscn"), sb.ToString()));
        foreach (var path in paths) Assert.Contains(CoreStrings.FormatEngineImport_Warning_OutsideProject(path: path), result.Warnings);
        Assert.Equal(paths.Length, result.Warnings.Count(w => w != CoreStrings.EngineImport_Warning_NoAnimations));
        var scene = result.Scene;
        Assert.NotNull(AnimSceneCompare.Content(scene.Objects.Single(o => o.Name == "In"), 0, scene.Fps));
        Assert.All(scene.Objects.Where(o => o.Name.StartsWith("Out", StringComparison.Ordinal)), o => Assert.Null(AnimSceneCompare.Content(o, 0, scene.Fps)));
    }

    [Theory]
    [MemberData(nameof(WithProjectFile))]
    public void Unity_SpritesOutsideTheProjectRoot_AreNotRead(bool project)
    {
        using var dir = new TempDir();
        // 뿌리: Unity 프로젝트(Assets 옆에 ProjectSettings)면 Assets, 아니면 고른 파일의 폴더
        var folder = Path.Combine(dir.Path, "proj", "Assets", "Hero");
        Directory.CreateDirectory(folder);
        if (project) Directory.CreateDirectory(Path.Combine(dir.Path, "proj", "ProjectSettings"));
        AnimEngineExport.Export(AnimEngineExportTests.Scene(), folder, "hero", AnimEngine.Unity);
        var prefab = Path.Combine(folder, "hero.prefab");
        Assert.Contains(AnimEngineImport.Import(prefab).Scene.Objects, o => AnimSceneCompare.Content(o, 0, 24) is not null);
        // 텍스처와 그 .meta를 뿌리 밖(프로젝트 폴더 바로 아래 / Assets 바로 아래)으로 옮기면 guid가 같아도 찾지 않는다
        var away = project ? Path.Combine(dir.Path, "proj") : Path.Combine(dir.Path, "proj", "Assets");
        string guid = UnityMeta.Read(UnityMeta.GetMetaPath(Path.Combine(folder, "hero.png"))).Guid!;
        File.Move(Path.Combine(folder, "hero.png"), Path.Combine(away, "hero.png"));
        File.Move(Path.Combine(folder, "hero.png.meta"), Path.Combine(away, "hero.png.meta"));
        var result = AnimEngineImport.Import(prefab);
        Assert.Contains(CoreStrings.FormatEngineImport_Warning_SpriteMissing(guid: guid[..8]), result.Warnings);
        Assert.All(result.Scene.Objects, o => Assert.Null(AnimSceneCompare.Content(o, 0, result.Scene.Fps)));
    }

    // ───────────── 스프라이트 메타의 사각형 ─────────────

    /// <summary>
    /// <c>.meta</c>의 스프라이트 칸(실수 rect)이 수가 아니거나 터무니없이 커도: 텍스처(16×16) 안에 걸치는 부분만 잘라 쓰거나 그 스프라이트를 비워 두고
    /// (칸이 터무니없이 커 피벗이 그림에서 아주 멀어지면 "그림이 너무 큼"으로 끝냄), 큰 그림을 잡거나 범위 밖을 읽지 않는다.
    /// 칸 넷 모두(<paramref name="sizeOnly"/>가 아니면 자리까지)를 <paramref name="value"/>로 바꾼 Unity fixture.
    /// </summary>
    [Theory]
    [InlineData("NaN", false)]
    [InlineData("inf", false)]
    [InlineData("1e30", false)]
    [InlineData("-1e30", false)]
    [InlineData("3000000000", false)]
    [InlineData("-3000000000", false)]
    [InlineData("2147483647", false)]
    [InlineData("-2147483648", false)]
    [InlineData("1e30", true)]
    [InlineData("2147483647", true)]
    [InlineData("-2147483648", true)]
    [InlineData("-1", true)]
    public void Unity_SpriteRectOutOfRange_IsClippedToTheTextureOrLeftEmpty(string value, bool sizeOnly)
    {
        using var dir = new TempDir();
        string from = Path.Combine(AppContext.BaseDirectory, "fixtures", "unity-anim");
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, dir.File(Path.GetFileName(file)));
        var meta = dir.File("parts.png.meta");
        var lines = File.ReadAllLines(meta);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() != "rect:") continue;
            // rect: 아래 줄 = serializedVersion · x · y · width · height
            for (int k = sizeOnly ? 4 : 2; k <= 5; k++) lines[i + k] = lines[i + k][..(lines[i + k].IndexOf(':') + 1)] + " " + value;
        }
        File.WriteAllLines(meta, lines);

        long before = GC.GetAllocatedBytesForCurrentThread();
        AnimEngineImportResult? result = null;
        try
        {
            result = AnimEngineImport.Import(dir.File("Hero.prefab"));
        }
        catch (InvalidDataException ex)
        {
            Assert.Equal(CoreStrings.EngineImport_TooManyPictures, ex.Message);
        }
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 64L * 1024 * 1024);
        if (result is null) return;
        Assert.NotEmpty(result.Scene.Objects);
        foreach (var o in result.Scene.Objects)
            if (AnimSceneCompare.Content(o, 0, result.Scene.Fps) is { } content)
                Assert.True(content.Image.Width <= 16 && content.Image.Height <= 16, $"{o.Name}: {content.Image.Width}x{content.Image.Height}");
    }
}
