using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 애니메이션 장면 → 게임 엔진(<see cref="AnimEngineExport"/>): 키 모양을 Hermite 곡선으로 정확히 옮김(키 사이에 키를 넣어도), 아틀라스 잘라 내기·묶기,
/// Unity(프리팹·클립·Controller·메타)와 Godot(씬) 파일 구조.
/// </summary>
public class AnimEngineExportTests
{
    private static readonly Color32 Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static AnimTrack Track(params AnimKey[] keys)
    {
        var t = new AnimTrack();
        foreach (var k in keys) t.Set(k);
        return t;
    }

    private static void AssertSame(AnimTrack track, IReadOnlyList<HermiteKey> keys, double fps, double lastFrame)
    {
        for (double f = 0; f <= lastFrame; f += 0.25)
            Assert.Equal(track.Evaluate(f)!.Value, AnimCurves.Evaluate(keys, f / fps), 1e-4);
    }

    [Theory]
    [InlineData(AnimEase.Linear)]
    [InlineData(AnimEase.EaseIn)]
    [InlineData(AnimEase.EaseOut)]
    [InlineData(AnimEase.EaseInOut)]
    [InlineData(AnimEase.Step)]
    [InlineData(AnimEase.BackIn)]
    [InlineData(AnimEase.BackOut)]
    [InlineData(AnimEase.CubicIn)]
    [InlineData(AnimEase.CubicOut)]
    public void Hermite_ReproducesEveryEaseExactly_EvenWithSplitKeys(AnimEase ease)
    {
        const double fps = 24;
        var track = Track(new AnimKey(2, 1, ease), new AnimKey(14, 9, ease), new AnimKey(26, -3, AnimEase.Linear), new AnimKey(30, 5, ease));
        var keys = AnimCurves.FromTrack(track, fps);
        Assert.Equal(4, keys.Count);
        AssertSame(track, keys, fps, 40);

        // 다른 곡선의 키 시각에 키를 넣어도(벡터 곡선 합치기) 모양 그대로
        var other = AnimCurves.FromTrack(Track(new AnimKey(0, 0), new AnimKey(5, 1), new AnimKey(19, 2), new AnimKey(33, 0)), fps);
        var merged = AnimCurves.Resample(keys, AnimCurves.UnionTimes(keys, other));
        Assert.Equal(8, merged.Count);
        AssertSame(track, merged, fps, 40);

        // 끝 자르기(키가 끝 너머에 있어도 끝까지 같고, 끝에 키가 있음)
        var clipped = AnimCurves.Clip(keys, 20 / fps);
        Assert.Equal(20 / fps, clipped[^1].Time, 1e-12);
        Assert.All(clipped, k => Assert.True(k.Time <= 20 / fps + 1e-12));
        AssertSame(track, clipped, fps, 20);
    }

    [Theory]
    [InlineData(AnimEase.ElasticOut)]
    [InlineData(AnimEase.BounceOut)]
    public void Baked_KeepsEveryFrameValueOfShapesEnginesCannotFollow(AnimEase ease)
    {
        var track = Track(new AnimKey(0, 0, AnimEase.EaseIn), new AnimKey(6, 10, ease), new AnimKey(18, -4, AnimEase.Linear), new AnimKey(20, 2, ease));
        var baked = track.Baked(AnimCurves.HermiteExact);
        Assert.All(baked.Keys.SkipLast(1), k => Assert.True(AnimCurves.HermiteExact(k.Ease)));
        for (int f = 0; f <= 24; f++) Assert.Equal(track.Evaluate(f)!.Value, baked.Evaluate(f)!.Value, 1e-4);
        // 따라 할 수 있는 모양만이면 그대로
        var plain = Track(new AnimKey(0, 0, AnimEase.BackOut), new AnimKey(10, 5, ease));
        Assert.Same(plain, plain.Baked(AnimCurves.HermiteExact));
    }

    [Theory]
    [InlineData(AnimEase.ElasticOut)]
    [InlineData(AnimEase.BounceOut)]
    [InlineData(AnimEase.ElasticIn)]
    [InlineData(AnimEase.BounceIn)]
    [InlineData(AnimEase.CubicInOut)]
    [InlineData(AnimEase.BackInOut)]
    public void Hermite_FollowsSpringAndBounceBetweenFramesToo(AnimEase ease)
    {
        const double fps = 24;
        var track = Track(new AnimKey(0, 0, AnimEase.EaseIn), new AnimKey(6, 10, ease), new AnimKey(18, -4, AnimEase.Linear), new AnimKey(20, 2, ease), new AnimKey(44, 30));
        var keys = AnimCurves.FromTrack(track, fps);
        // 프레임 사이(1/20 프레임마다)도 같은 모양 — 구간 값 차(최대 34)의 1e-4쯤
        for (int i = 0; i <= 46 * 20; i++)
            Assert.Equal(track.Evaluate(i / 20.0)!.Value, AnimCurves.Evaluate(keys, i / 20.0 / fps), 0.005);
        // 프레임마다 푸는 것보다 키가 많지 않음(구간 길이와 상관없이 모양만큼)
        Assert.InRange(keys.Count, 6, 120);
        // 벡터 곡선으로 합치고 끝을 잘라도 그대로
        var other = AnimCurves.FromTrack(Track(new AnimKey(0, 0), new AnimKey(7, 1), new AnimKey(33, 0)), fps);
        var merged = AnimCurves.Clip(AnimCurves.Resample(keys, AnimCurves.UnionTimes(keys, other)), 30 / fps);
        for (int i = 0; i <= 30 * 20; i++)
            Assert.Equal(track.Evaluate(i / 20.0)!.Value, AnimCurves.Evaluate(merged, i / 20.0 / fps), 0.005);
    }

    [Fact]
    public void Hermite_SlopesFollowEaseRules()
    {
        const double fps = 10;
        // 1초에 10 → 기울기 단위 = dv/dt = 10
        var keys = AnimCurves.FromTrack(Track(new AnimKey(0, 0, AnimEase.EaseIn), new AnimKey(10, 10, AnimEase.EaseOut), new AnimKey(20, 20, AnimEase.Step), new AnimKey(30, 0)), fps);
        Assert.Equal(0, keys[0].InSlope);
        Assert.Equal(0, keys[0].OutSlope);
        Assert.Equal(20, keys[1].InSlope, 9);
        Assert.Equal(20, keys[1].OutSlope, 9);
        Assert.Equal(0, keys[2].InSlope);
        Assert.True(double.IsPositiveInfinity(keys[2].OutSlope));
        Assert.True(double.IsPositiveInfinity(keys[3].InSlope));
        Assert.Equal(0, keys[3].OutSlope);
    }

    [Fact]
    public void Atlas_TrimsMargins_DedupesByContent_UnityAlsoByPivot()
    {
        // A: 4×4 가운데 2×2 빨강(피벗 (1,1) → 잘라 낸 칸 (0,0)), B: 2×2 빨강 피벗 (0,0), C: 2×2 빨강 피벗 (1,1), 빈 프레임 하나
        var padded = new PixelImage(4, 4);
        padded.FillRect(new System.Drawing.Rectangle(1, 1, 2, 2), Red);
        var tight = new PixelImage(2, 2);
        tight.Clear(Red);
        var a = new AnimObject { Name = "A", Frames = [padded, new PixelImage(3, 3)], FrameDurations = [100, 100], PivotX = 1, PivotY = 1 };
        var b = new AnimObject { Name = "B", Frames = [tight], FrameDurations = [100] };
        var c = new AnimObject { Name = "C", Frames = [tight], FrameDurations = [100], PivotX = 1, PivotY = 1 };

        var godot = AnimAtlas.Build([a, b, c], pivotInKey: false);
        Assert.Single(godot.Sprites);
        Assert.Equal(new System.Drawing.Size(2, 2), godot.Sprites[0].Rect.Size);
        Assert.Equal((1, 1), (godot.At(a, 0)!.Value.OffsetX, godot.At(a, 0)!.Value.OffsetY));
        Assert.Equal((0, 0), (godot.At(b, 0)!.Value.OffsetX, godot.At(b, 0)!.Value.OffsetY));
        Assert.Null(godot.At(a, 1));
        Assert.Equal(Red, godot.Image[godot.Sprites[0].Rect.X, godot.Sprites[0].Rect.Y]);

        var unity = AnimAtlas.Build([a, b, c], pivotInKey: true);
        Assert.Equal(2, unity.Sprites.Count);
        Assert.Equal(unity.At(a, 0)!.Value.Sprite, unity.At(b, 0)!.Value.Sprite);
        Assert.NotEqual(unity.At(a, 0)!.Value.Sprite, unity.At(c, 0)!.Value.Sprite);
        Assert.Equal((1f, 1f), (unity.Sprites[unity.At(c, 0)!.Value.Sprite].PivotX, unity.Sprites[unity.At(c, 0)!.Value.Sprite].PivotY));
    }

    /// <summary>
    /// 24fps 48프레임(마지막 키 47): Body(그림 2프레임 100ms씩, 불투명도 키) 아래 Arm(위치·회전 키 — 회전은 EaseOut), 그림 없는 Handle, 이름이 겹치는 두 번째 Body.
    /// </summary>
    internal static AnimScene Scene()
    {
        var red = new PixelImage(3, 2);
        red.Clear(Red);
        var blue = new PixelImage(3, 2);
        blue.Clear(Blue);
        var body = new AnimObject { Name = "Body", Frames = [red, blue], FrameDurations = [100, 100], PivotX = 1, PivotY = 1 };
        body.Set(AnimProperty.Opacity, 1, 0);
        body.Set(AnimProperty.Opacity, 0.5f, 24);
        var arm = new AnimObject { Name = "Arm", ParentId = body.Id, Frames = [red], FrameDurations = [100] };
        arm.Values[AnimProperty.PositionX] = 4;
        arm.Set(AnimProperty.PositionY, 8, 12);
        arm.Set(AnimProperty.RotationZ, 0, 0);
        arm.Tracks[AnimProperty.RotationZ].Set(new AnimKey(0, 0, AnimEase.EaseOut));
        arm.Set(AnimProperty.RotationZ, 90, 36);
        var handle = new AnimObject { Name = "Handle", Visible = false };
        handle.Set(AnimProperty.ScaleX, 2, 10);
        // 길이는 마지막 키 다음 칸까지라 47에 키를 두어 48프레임(2초)
        handle.Set(AnimProperty.ScaleX, 2, 47);
        var twin = new AnimObject { Name = "Body", Frames = [red], FrameDurations = [100] };
        return new AnimScene { Fps = 24, PixelsPerUnit = 16, Objects = [body, arm, handle, twin] };
    }

    [Fact]
    public void Unity_UsesTheSourceDocumentsSprites_InsteadOfItsOwnAtlas()
    {
        using var dir = new TempDir();
        // 원본 문서: 묶음 아래 부위 둘(크기·피벗 다름) — Unity 레이어 아틀라스(.meta)로 내보냄
        var p = new SpriteProject(8, 8);
        var body = p.AddEmptyParent("body");
        var torso = p.AddPart(body, "Torso", 2, 1, new System.Drawing.Point(1, 3));
        var head = p.AddPart(body, "Head", 1, 1, new System.Drawing.Point(4, 1));
        var torsoStroke = p.BeginCelStroke(p.IndexOf(torso), 0);
        torsoStroke.Set(0, 0, Red);
        torsoStroke.Set(1, 0, Red);
        Assert.True(p.CommitCelStroke("몸"));
        p.BeginCelStroke(p.IndexOf(head), 0).Set(0, 0, Blue);
        Assert.True(p.CommitCelStroke("머리"));
        p.Export.ExportFrames = false;
        p.Export.ExportParts = true;
        p.Export.Engine = ExportEngine.Unity;
        var docPath = dir.File("rig.chickxel");
        ProjectExport.Write(p, ProjectExport.Plan(p, docPath));
        var parts = ProjectExport.GetOutputPaths(p, docPath).Parts;
        var partsGuid = UnityMeta.Read(UnityMeta.GetMetaPath(parts[0])).Guid;

        Assert.NotEmpty(parts);
        var objects = AnimProjectImport.FromProject(p);
        var scene = new AnimScene { Perspective = false, PixelsPerUnit = UnityMeta.Read(UnityMeta.GetMetaPath(parts[0])).PixelsPerUnit, Objects = objects };
        var torsoObject = objects.Single(o => o.Name == "Torso");
        torsoObject.Set(AnimProperty.PositionX, 3, 4);
        var sources = AnimSourceSprites.Load(parts, scene.PixelsPerUnit);
        Assert.True(sources.Covers(objects));

        // 모든 그림을 원본 스프라이트에서 찾으면 애니메이션 쪽 아틀라스는 쓰지 않고 프리팹·클립이 원본 텍스처를 가리킴
        var outDir = Path.Combine(dir.Path, "anim");
        var written = AnimEngineExport.Export(scene, outDir, "hero", AnimEngine.Unity, sources);
        Assert.False(File.Exists(Path.Combine(outDir, "hero.png")));
        Assert.DoesNotContain(written, w => Path.GetFileName(w).StartsWith("hero.png", StringComparison.Ordinal));
        Assert.Contains($"guid: {partsGuid}", File.ReadAllText(Path.Combine(outDir, "hero.prefab")));

        // 원본을 고친 뒤 다시 내보내지 않으면(그림이 다름) 그 프레임은 애니메이션 쪽 아틀라스로
        objects.Single(o => o.Name == "Head").Frames[0].Set(0, 0, Red);
        Assert.False(sources.Covers(objects));
        AnimEngineExport.Export(scene, outDir, "hero", AnimEngine.Unity, sources);
        Assert.True(File.Exists(Path.Combine(outDir, "hero.png")));
        Assert.Single(UnityMeta.Read(UnityMeta.GetMetaPath(Path.Combine(outDir, "hero.png"))).Sprites);
    }

    [Fact]
    public void Unity_UsesSourceSprite_WhenThePivotWasMovedInTheAnimation()
    {
        using var dir = new TempDir();
        var p = new SpriteProject(8, 8);
        var body = p.AddEmptyParent("body");
        var hand = p.AddPart(body, "Hand", 2, 1, new System.Drawing.Point(1, 3));
        var stroke = p.BeginCelStroke(p.IndexOf(hand), 0);
        stroke.Set(0, 0, Red);
        stroke.Set(1, 0, Blue);
        Assert.True(p.CommitCelStroke("손"));
        p.Export.ExportFrames = false;
        p.Export.ExportParts = true;
        p.Export.Engine = ExportEngine.Unity;
        var docPath = dir.File("rig.chickxel");
        ProjectExport.Write(p, ProjectExport.Plan(p, docPath));
        var parts = ProjectExport.GetOutputPaths(p, docPath).Parts;
        var partsGuid = UnityMeta.Read(UnityMeta.GetMetaPath(parts[0])).Guid;

        var objects = AnimProjectImport.FromProject(p);
        var handObject = objects.Single(o => o.Name == "Hand");
        // 애니메이션에서 피벗을 오른쪽으로 3, 아래로 2 옮김(손목을 축으로 돌리기)
        handObject.PivotX += 3;
        handObject.PivotY += 2;
        handObject.Set(AnimProperty.RotationZ, 0, 0);
        handObject.Set(AnimProperty.RotationZ, 90, 12);
        var scene = new AnimScene { Perspective = false, PixelsPerUnit = UnityMeta.Read(UnityMeta.GetMetaPath(parts[0])).PixelsPerUnit, Objects = objects };
        var sources = AnimSourceSprites.Load(parts, scene.PixelsPerUnit);
        Assert.True(sources.Covers(objects));

        var outDir = Path.Combine(dir.Path, "anim");
        AnimEngineExport.Export(scene, outDir, "hero", AnimEngine.Unity, sources);
        Assert.False(File.Exists(Path.Combine(outDir, "hero.png")));
        var prefab = File.ReadAllText(Path.Combine(outDir, "hero.prefab"));
        Assert.Contains($"guid: {partsGuid}", prefab);
        // SpriteRenderer는 옮긴 피벗을 되돌리는 자리(-3, +2 픽셀 → 유닛, y 위)의 자식 "Sprite"에
        Assert.Contains("m_Name: Sprite\n", prefab);
        float ppu = (float)scene.PixelsPerUnit;
        Assert.Contains($"m_LocalPosition: {{x: {Fmt(-3 / ppu)}, y: {Fmt(2 / ppu)}, z: 0}}", prefab);
    }

    private static string Fmt(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Unity_FileNamesAreNfc_EvenWhenTheNameComesInNfd()
    {
        // macOS 파일 대화상자는 "레이어"를 자모로 푼 NFD로 준다 — 결과 파일은 NFC여야 Unity에서 글자가 흩어지지 않음
        using var dir = new TempDir();
        var nfd = "레이어".Normalize(System.Text.NormalizationForm.FormD);
        var written = AnimEngineExport.Export(Scene(), dir.Path, nfd, AnimEngine.Unity);
        Assert.All(written, p => Assert.True(Path.GetFileName(p).IsNormalized(), p));
        Assert.All(Directory.GetFiles(dir.Path), p => Assert.True(Path.GetFileName(p).IsNormalized(), p));
        Assert.Contains(Path.Combine(dir.Path, "레이어.prefab"), written);
        Assert.Equal(written, AnimEngineExport.OutputPaths(Scene(), dir.Path, nfd, AnimEngine.Unity));
    }

    [Fact]
    public void Unity_WritesAtlasPrefabClipController()
    {
        using var dir = new TempDir();
        var scene = Scene();
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.Equal(AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Unity), written);
        Assert.All(written, p => Assert.True(File.Exists(p), p));
        Assert.Equal(
            ["hero.png", "hero.png.meta", "hero.prefab", "hero.prefab.meta", "hero.anim", "hero.anim.meta", "hero.controller", "hero.controller.meta"],
            written.Select(Path.GetFileName));

        // 아틀라스: 빨강·파랑(Body, 피벗 (1,1)), 빨강 피벗 (0,0)(Arm) — 두 번째 Body(빨강, 피벗 (0,0))는 Arm과 같은 칸
        var meta = UnityMeta.Read(UnityMeta.GetMetaPath(dir.File("hero.png")));
        Assert.Equal(SpriteMode.Multiple, meta.SpriteMode);
        Assert.Equal(3, meta.Sprites.Count);
        var bodySprite = meta.Sprites.Single(s => s.Name == "Body_0");
        Assert.Equal(new Pivot(1 / 3f, 0.5f), bodySprite.Pivot);

        var prefab = File.ReadAllText(dir.File("hero.prefab"));
        foreach (var n in new[] { "hero", "Body", "Arm", "Handle", "Body_1" }) Assert.Contains($"m_Name: {n}\n", prefab);
        Assert.Contains("m_IsActive: 0", prefab);
        Assert.Contains($"guid: {UnityMeta.Read(UnityMeta.GetMetaPath(dir.File("hero.controller"))).Guid}", prefab);

        var clip = File.ReadAllText(dir.File("hero.anim"));
        Assert.Contains("attribute: m_LocalPosition.x", clip);
        Assert.Contains("attribute: localEulerAnglesRaw.z", clip);
        Assert.Contains("attribute: m_LocalScale.x", clip);
        Assert.Contains("attribute: m_Color.a", clip);
        Assert.Contains("attribute: m_Sprite", clip);
        Assert.Contains("path: Body/Arm", clip);
        Assert.Contains("path: Handle", clip);
        Assert.Contains("m_StopTime: 2\n", clip);
        Assert.Contains("m_LoopTime: 1", clip);
        Assert.Contains($"guid: {meta.Guid}", clip);

        var controller = File.ReadAllText(dir.File("hero.controller"));
        Assert.Contains($"guid: {UnityMeta.Read(UnityMeta.GetMetaPath(dir.File("hero.anim"))).Guid}", controller);

        // 다시 내보내도 guid·내용 그대로
        var before = written.ToDictionary(p => p, File.ReadAllText);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.All(written, p => Assert.Equal(before[p], File.ReadAllText(p)));
    }

    [Fact]
    public void Godot_WritesSceneWithNodesAndAnimationPlayer()
    {
        using var dir = new TempDir();
        var written = AnimEngineExport.Export(Scene(), dir.Path, "hero", AnimEngine.Godot);
        Assert.Equal(["hero.png", "hero.tscn"], written.Select(Path.GetFileName));
        Assert.All(written, p => Assert.True(File.Exists(p), p));

        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        Assert.Contains("[ext_resource type=\"Texture2D\" path=\"hero.png\"", tscn);
        // 빨강(모든 오브젝트가 나눠 씀)·파랑 두 칸
        Assert.Equal(2, tscn.Split("type=\"AtlasTexture\"").Length - 1);
        Assert.Contains("[node name=\"hero\" type=\"Node2D\"]", tscn);
        Assert.Contains("[node name=\"Body\" type=\"Sprite2D\" parent=\".\"]", tscn);
        Assert.Contains("[node name=\"Arm\" type=\"Sprite2D\" parent=\"Body\"]", tscn);
        Assert.Contains("[node name=\"Handle\" type=\"Node2D\" parent=\".\"]", tscn);
        Assert.Contains("[node name=\"Body_1\" type=\"Sprite2D\" parent=\".\"]", tscn);
        Assert.Contains("[node name=\"AnimationPlayer\" type=\"AnimationPlayer\" parent=\".\"]", tscn);
        Assert.Contains("NodePath(\"Body/Arm:rotation\")", tscn);
        Assert.Contains("NodePath(\"Body/Arm:position:y\")", tscn);
        Assert.Contains("NodePath(\"Body:modulate:a\")", tscn);
        Assert.Contains("NodePath(\"Body:texture\")", tscn);
        Assert.Contains("NodePath(\"Handle:scale:x\")", tscn);
        Assert.DoesNotContain("NodePath(\"Body/Arm:position:x\")", tscn);
        Assert.Contains("length = 2.0", tscn);
        Assert.Contains("loop_mode = 1", tscn);
        Assert.Contains("autoplay = \"hero\"", tscn);
        Assert.Contains("offset = Vector2(-1.0, -1.0)", tscn);
    }

    [Fact]
    public void SeveralAnimations_BecomeOneClipEach_FirstIsTheDefault()
    {
        using var dir = new TempDir();
        var scene = Scene();
        scene.Action.Name = "Walk";
        var attack = scene.AddAction("Attack");
        scene.SelectAction(attack);
        scene.Action.Loop = false;
        scene.Objects[0].Set(AnimProperty.PositionX, 0, 0);
        scene.Objects[0].Set(AnimProperty.PositionX, 9, 4);
        scene.SelectAction(0);

        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.Equal(
            ["hero.png", "hero.png.meta", "hero.prefab", "hero.prefab.meta", "hero_Walk.anim", "hero_Walk.anim.meta", "hero_Attack.anim", "hero_Attack.anim.meta",
             "hero.controller", "hero.controller.meta"],
            written.Select(Path.GetFileName));
        var walk = File.ReadAllText(dir.File("hero_Walk.anim"));
        var attackClip = File.ReadAllText(dir.File("hero_Attack.anim"));
        Assert.Contains("m_Name: Walk\n", walk);
        Assert.Contains("m_LoopTime: 1", walk);
        Assert.Contains("attribute: localEulerAnglesRaw.z", walk);
        Assert.Contains("m_Name: Attack\n", attackClip);
        Assert.Contains("m_LoopTime: 0", attackClip);
        Assert.Contains("attribute: m_LocalPosition.x", attackClip);
        Assert.DoesNotContain("attribute: localEulerAnglesRaw.z", attackClip);
        var controller = File.ReadAllText(dir.File("hero.controller"));
        int w = controller.IndexOf("m_Name: Walk", StringComparison.Ordinal), a = controller.IndexOf("m_Name: Attack", StringComparison.Ordinal);
        Assert.True(w >= 0 && a >= 0);
        // 장면은 그대로(내보내기는 사본으로 애니메이션을 바꿔 고름)
        Assert.Equal(0, scene.ActiveAction);
        Assert.NotNull(scene.Objects.First(o => o.Name == "Body").TrackOf(AnimProperty.Opacity));

        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        Assert.Contains("resource_name = \"Walk\"", tscn);
        Assert.Contains("resource_name = \"Attack\"", tscn);
        Assert.Contains("loop_mode = 0", tscn);
        Assert.Contains("\"Attack\": SubResource(\"Animation_2\")", tscn);
        Assert.Contains("autoplay = \"Walk\"", tscn);
    }

    [Fact]
    public void ActiveKeys_BecomeIsActiveAndVisibleTracks()
    {
        using var dir = new TempDir();
        var scene = Scene();
        var body = scene.Objects.First(o => o.Name == "Body");
        body.Set(AnimProperty.Active, 0, 1);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        var clip = File.ReadAllText(dir.File("hero.anim"));
        int at = clip.IndexOf("attribute: m_IsActive", StringComparison.Ordinal);
        Assert.True(at > 0);
        Assert.Contains("classID: 1\n", clip[at..]);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        Assert.Contains("NodePath(\"Body:visible\")", tscn);
        Assert.Contains("\"values\": [true, false]", tscn);
    }

    /// <summary>프리팹에서 그 이름의 오브젝트에 단 SpriteRenderer의 정렬 순서(이름 줄 뒤 첫 정렬 순서 — 형제만 있는 장면용).</summary>
    private static int SortingOrderOf(string prefab, string name)
    {
        int at = prefab.IndexOf($"m_Name: {name}\n", StringComparison.Ordinal);
        Assert.True(at >= 0, name);
        const string Key = "m_SortingOrder: ";
        int s = prefab.IndexOf(Key, at, StringComparison.Ordinal) + Key.Length;
        return int.Parse(prefab[s..prefab.IndexOf('\n', s)], System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>계층 위(뒤)지만 카메라 쪽으로 나온 칼(위치 Z 1), 그 아래 몸, 맨 아래 머리 — 장면은 몸 · 머리 · 칼 차례로 그린다.</summary>
    private static AnimScene DepthScene()
    {
        var red = new PixelImage(2, 2);
        red.Clear(Red);
        var sword = new AnimObject { Name = "Sword", Frames = [red], FrameDurations = [100] };
        sword.Values[AnimProperty.PositionZ] = 1;
        var body = new AnimObject { Name = "Body", Frames = [red], FrameDurations = [100] };
        var head = new AnimObject { Name = "Head", Frames = [red], FrameDurations = [100] };
        var scene = new AnimScene { Fps = 24, PixelsPerUnit = 16, Objects = [sword, body, head] };
        Assert.Equal(["Body", "Head", "Sword"], AnimRenderer.Layout(scene, 0, new AnimView(1, 0, 0)).Select(q => q.Object.Name));
        return scene;
    }

    /// <summary>
    /// 그림 두 장(빨강·파랑)의 칼. 첫 애니메이션 Idle(엔진 노드 모습): 빨강 고정. 둘째 Hold: 파랑 고정, 한 키로 옮긴 자리(x 8) — Hold 안에서는 움직이지 않음.
    /// </summary>
    private static AnimScene StillScene()
    {
        var red = new PixelImage(3, 2);
        red.Clear(Red);
        var blue = new PixelImage(3, 2);
        blue.Clear(Blue);
        var sword = new AnimObject { Name = "Sword", Frames = [red, blue], FrameDurations = [100, 100] };
        var scene = new AnimScene { Fps = 24, PixelsPerUnit = 16, Objects = [sword] };
        scene.Action.Name = "Idle";
        sword.Tracks[AnimProperty.Clip] = Track(new AnimKey(0, 0, Clip: new AnimClip(AnimClipKind.Frame, From: 0)));
        scene.SelectAction(scene.AddAction("Hold"));
        sword.Tracks[AnimProperty.Clip] = Track(new AnimKey(0, 0, Clip: new AnimClip(AnimClipKind.Frame, From: 1)));
        sword.Tracks[AnimProperty.PositionX] = Track(new AnimKey(0, 8));
        scene.SelectAction(0);
        return scene;
    }

    [Fact]
    public void Unity_SortingOrderFollowsDepthLikeTheScene_ThenHierarchy()
    {
        using var dir = new TempDir();
        AnimEngineExport.Export(DepthScene(), dir.Path, "hero", AnimEngine.Unity);
        var prefab = File.ReadAllText(dir.File("hero.prefab"));
        string[] drawn = ["Body", "Head", "Sword"];
        Assert.Equal(drawn, drawn.OrderBy(n => SortingOrderOf(prefab, n)));
    }

    [Fact]
    public void Unity_ClipHoldsStillValuesThatDifferFromThePrefab()
    {
        using var dir = new TempDir();
        AnimEngineExport.Export(StillScene(), dir.Path, "hero", AnimEngine.Unity);
        var refs = ProjectExport.SpriteRefs(dir.File("hero.png"));
        var idle = File.ReadAllText(dir.File("hero_Idle.anim"));
        var hold = File.ReadAllText(dir.File("hero_Hold.anim"));
        Assert.Contains("m_PPtrCurves: []", idle);
        Assert.DoesNotContain("attribute: m_LocalPosition.x", idle);
        // Animator는 클립에 없는 값을 프리팹 값으로 되돌리므로 둘째 클립이 파랑 그림·옮긴 자리를 쥐고 있어야 한다
        Assert.Contains($"value: {{fileID: {refs["Sword_1"].FileId}, guid: {refs["Sword_1"].Guid}, type: 3}}", hold);
        Assert.DoesNotContain($"fileID: {refs["Sword_0"].FileId},", hold);
        int x = hold.IndexOf("attribute: m_LocalPosition.x", StringComparison.Ordinal);
        Assert.True(x > 0);
        Assert.Contains("value: 0.5\n", hold[..x]);
    }

    /// <summary>Godot 씬에서 그 애니메이션 리소스의 글.</summary>
    private static string GodotAnimation(string tscn, string name)
    {
        int at = tscn.IndexOf($"resource_name = \"{name}\"", StringComparison.Ordinal);
        Assert.True(at >= 0, name);
        int end = tscn.IndexOf("[sub_resource", at, StringComparison.Ordinal);
        return tscn[at..(end < 0 ? tscn.Length : end)];
    }

    /// <summary>애니메이션 글에서 그 경로 값 트랙의 값 목록(없으면 null).</summary>
    private static string? GodotValues(string animation, string path)
    {
        int at = animation.IndexOf($"NodePath(\"{path}\")", StringComparison.Ordinal);
        if (at < 0) return null;
        const string Key = "\"values\": [";
        int s = animation.IndexOf(Key, at, StringComparison.Ordinal) + Key.Length;
        return animation[s..animation.IndexOf("]\n", s, StringComparison.Ordinal)];
    }

    [Fact]
    public void Godot_ZIndexFollowsDepthLikeTheScene_KeyedWhenDepthChanges()
    {
        using var dir = new TempDir();
        var scene = DepthScene();
        // 둘째 애니메이션: 칼이 4프레임에 몸 뒤(위치 Z −1)로
        var sword = scene.Objects[0];
        scene.SelectAction(scene.AddAction("Tuck"));
        sword.Tracks[AnimProperty.PositionZ] = Track(new AnimKey(0, 1, AnimEase.Step), new AnimKey(4, -1, AnimEase.Step), new AnimKey(8, -1));
        scene.SelectAction(0);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        // 노드: 칼만 앞 칸(z_index 1), 모두 부모와 상관없는 z — 같은 칸 안은 계층 차례
        Assert.Contains("[node name=\"Sword\" type=\"Sprite2D\" parent=\".\"]\nz_index = 1\nz_as_relative = false\n", tscn);
        Assert.Contains("[node name=\"Body\" type=\"Sprite2D\" parent=\".\"]\nz_as_relative = false\n", tscn);
        // Tuck은 4프레임에 칼을 몸 아래 칸으로(몸·머리가 한 칸 위로), 첫 애니메이션도 같은 트랙을 고정 값으로 둬 Tuck 뒤에 남지 않음
        var tuck = GodotAnimation(tscn, "Tuck");
        Assert.Equal("1, 0", GodotValues(tuck, "Sword:z_index"));
        Assert.Equal("0, 1", GodotValues(tuck, "Body:z_index"));
        Assert.Equal("1", GodotValues(GodotAnimation(tscn, "Animation"), "Sword:z_index"));
    }

    [Fact]
    public void Godot_EveryAnimationHoldsValuesAnotherAnimationChanges()
    {
        using var dir = new TempDir();
        AnimEngineExport.Export(StillScene(), dir.Path, "hero", AnimEngine.Godot);
        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        int node = tscn.IndexOf("[node name=\"Sword\"", StringComparison.Ordinal);
        var red = System.Text.RegularExpressions.Regex.Match(tscn[node..], "texture = (SubResource\\(\"AtlasTexture_\\d+\"\\))").Groups[1].Value;
        Assert.NotEmpty(red);
        var idle = GodotAnimation(tscn, "Idle");
        var hold = GodotAnimation(tscn, "Hold");
        // AnimationPlayer는 트랙이 없는 값을 앞 애니메이션이 남긴 대로 두므로 두 애니메이션 모두 그림·자리를 쥔다
        var blue = GodotValues(hold, "Sword:texture");
        Assert.NotNull(blue);
        Assert.NotEqual(red, blue);
        Assert.Equal("8.0", GodotValues(hold, "Sword:position:x"));
        Assert.Equal(red, GodotValues(idle, "Sword:texture"));
        Assert.Equal("0.0", GodotValues(idle, "Sword:position:x"));
        // 어느 애니메이션에서도 바뀌지 않는 값은 트랙 없음
        Assert.Null(GodotValues(hold, "Sword:rotation"));
        Assert.DoesNotContain("z_index", tscn);
    }
}
