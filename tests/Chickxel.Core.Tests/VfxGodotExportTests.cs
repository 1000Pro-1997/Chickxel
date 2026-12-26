using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>Godot 4 씬(.tscn) 내보내기: 노드·재질·때(AnimationPlayer)·하위 방출·그림.</summary>
public class VfxGodotExportTests
{
    private static VfxEffect Effect(bool loop, params VfxEmitter[] emitters) => new() { Name = "fx", Duration = 1, Loop = loop, Emitters = [.. emitters] };

    /// <summary>씬의 한 덩어리([머리] ~ 다음 덩어리 앞): 머리가 <paramref name="head"/>로 시작하는 첫 것.</summary>
    private static string Block(string scene, string head)
    {
        int i = scene.IndexOf("\n" + head, StringComparison.Ordinal);
        Assert.True(i >= 0, "no block " + head);
        int end = scene.IndexOf("\n[", i + 1, StringComparison.Ordinal);
        return end < 0 ? scene[(i + 1)..] : scene[(i + 1)..end];
    }

    private static string NodeBlock(string scene, string name) => Block(scene, $"[node name=\"{name}\"");

    /// <summary>노드가 가리키는 ParticleProcessMaterial 덩어리.</summary>
    private static string MaterialOf(string scene, string node)
    {
        var id = NodeBlock(scene, node).Split('\n').First(l => l.StartsWith("process_material = ", StringComparison.Ordinal))["process_material = SubResource(\"".Length..^2];
        return Block(scene, $"[sub_resource type=\"ParticleProcessMaterial\" id=\"{id}\"]");
    }

    [Fact]
    public void Burst_WritesSceneTextureAndRestartTrack_FlippingY()
    {
        using var dir = new TempDir();
        var fx = Effect(false, new VfxEmitter
        {
            Name = "Blast", Rate = 0, Bursts = [new(0.25, 30)], Direction = 90, GravityY = -100, Speed = new(10, 20), Texture = "builtin:spark",
            Shape = new VfxShape { OffsetX = 5, OffsetY = 7 },
        });
        var written = VfxGodotExport.Write(fx, dir.Path, "boom");

        Assert.Equal(VfxGodotExport.OutputPaths(fx, dir.Path, "boom"), written);
        Assert.Equal(["boom.tscn", "boom_spark.png"], written.Select(Path.GetFileName));
        var spark = PngIO.Load(dir.File("boom_spark.png"));
        Assert.Equal((7, 3), (spark.Width, spark.Height));
        var scene = File.ReadAllText(dir.File("boom.tscn"));
        Assert.StartsWith("[gd_scene", scene);
        Assert.Contains("path=\"boom_spark.png\"", scene);
        var node = NodeBlock(scene, "Blast Burst 1");
        Assert.Contains("type=\"GPUParticles2D\"", node);
        Assert.Contains("amount = 30\n", node);
        Assert.Contains("one_shot = true\n", node);
        Assert.Contains("explosiveness = 1.0\n", node);
        Assert.Contains("position = Vector2(5.0, -7.0)\n", node); // 모양 중심, y 뒤집음
        var material = MaterialOf(scene, "Blast Burst 1");
        Assert.Contains("direction = Vector3(0.0, -1.0, 0.0)\n", material); // 위 = Godot −y
        Assert.Contains("gravity = Vector3(0.0, 100.0, 0.0)\n", material);
        Assert.Contains("particle_flag_disable_z = true\n", material);
        // 순간 방출은 Delay + Time에 restart, 한 번 효과는 "play" 자동 재생
        Assert.Contains("\"times\": PackedFloat32Array(0.25)", scene);
        Assert.Contains("\"method\": &\"restart\"", scene);
        Assert.Contains("autoplay = \"play\"", scene);
    }

    [Fact]
    public void InsideGodotProject_UsesResPath()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("project.godot"), "");
        VfxGodotExport.Write(Effect(true, new VfxEmitter { Name = "A" }), dir.File("vfx"), "fire");
        Assert.Contains("path=\"res://vfx/fire_dot.png\"", File.ReadAllText(dir.File("vfx/fire.tscn")));
    }

    [Fact]
    public void Rate_AmountFromLifetime_StartsAfterFirstInterval_StopsAfterDuration()
    {
        using var dir = new TempDir();
        var fx = Effect(false, new VfxEmitter { Name = "Smoke", Rate = 10, Lifetime = new(0.5, 0.75), Delay = 0.5 });
        VfxGodotExport.Write(fx, dir.Path, "smoke");
        var scene = File.ReadAllText(dir.File("smoke.tscn"));

        var node = NodeBlock(scene, "Smoke");
        Assert.Contains("amount = 8\n", node); // 10/s × 0.75s = 7.5 → 8칸에 0.9375
        Assert.Contains("amount_ratio = 0.9375\n", node);
        Assert.Contains("lifetime = 0.75\n", node);
        Assert.Contains("emitting = false\n", node);
        Assert.Contains("lifetime_randomness = 0.33333333\n", MaterialOf(scene, "Smoke"));
        // 우리 첫 파티클(Delay + 1/Rate)에 켜고 Delay + Duration(+ 반 간격) 뒤 끔
        Assert.Contains("\"times\": PackedFloat32Array(0.6, 1.55)", scene);
    }

    [Fact]
    public void Rate_CappedByMaxParticles()
    {
        using var dir = new TempDir();
        VfxGodotExport.Write(Effect(true, new VfxEmitter { Name = "A", Rate = 500, Lifetime = new(2), MaxParticles = 100 }), dir.Path, "a");
        var node = NodeBlock(File.ReadAllText(dir.File("a.tscn")), "A");
        Assert.Contains("amount = 100\n", node);
        Assert.DoesNotContain("amount_ratio", node);
    }

    [Fact]
    public void Loop_WithDelay_PlaysStartThenLoop_AndRotatesBurstCopiesWhenLifetimeOutlastsCycle()
    {
        using var dir = new TempDir();
        var fx = Effect(true,
            new VfxEmitter { Name = "Pulse", Rate = 0, Bursts = [new(0.25, 5)], Lifetime = new(1.5) },
            new VfxEmitter { Name = "Late", Rate = 0, Delay = 0.5, Bursts = [new(0, 5)], Lifetime = new(0.5) });
        VfxGodotExport.Write(fx, dir.Path, "pulse");
        var scene = File.ReadAllText(dir.File("pulse.tscn"));

        // 수명 1.5 > Duration 1 → 두 벌(살아 있는 파티클을 restart가 지우지 않게), "loop" = 2바퀴
        Assert.Contains("[node name=\"Pulse Burst 1-1\"", scene);
        Assert.Contains("[node name=\"Pulse Burst 1-2\"", scene);
        Assert.DoesNotContain("Pulse Burst 1-3", scene);
        var start = Block(scene, "[sub_resource type=\"Animation\" id=\"Animation_1\"]");
        Assert.Contains("resource_name = \"start\"\nlength = 0.5\n", start);
        Assert.DoesNotContain("loop_mode", start);
        Assert.Contains("NodePath(\"Pulse Burst 1-1\")", start); // 0.25초
        var loop = Block(scene, "[sub_resource type=\"Animation\" id=\"Animation_2\"]");
        Assert.Contains("resource_name = \"loop\"\nlength = 2.0\nloop_mode = 1\n", loop);
        Assert.Contains("autoplay = \"start\"\nnext/start = &\"loop\"", scene);
    }

    [Fact]
    public void SubEmitterDeath_EachParentNodeGetsOwnTargetThatNeverEmitsAlone()
    {
        using var dir = new TempDir();
        var fx = Effect(false,
            new VfxEmitter { Name = "Rocket", Rate = 2, Bursts = [new(0, 3)], Lifetime = new(1), WorldSpace = false, SubEmitter = "Pop", SubCount = 12 },
            new VfxEmitter { Name = "Pop", Rate = 50, Lifetime = new(0.5), MaxParticles = 300 });
        VfxGodotExport.Write(fx, dir.Path, "fw");
        var scene = File.ReadAllText(dir.File("fw.tscn"));

        Assert.DoesNotContain("[node name=\"Pop\"", scene); // 스스로 방출하지 않음
        foreach (var parent in new[] { "Rocket", "Rocket Burst 1" })
        {
            var target = $"Pop ({parent})";
            Assert.Contains($"sub_emitter = NodePath(\"../{target}\")", NodeBlock(scene, parent));
            var material = MaterialOf(scene, parent);
            Assert.Contains("sub_emitter_mode = 2\n", material);
            Assert.Contains("sub_emitter_amount_at_end = 12\n", material);
            var node = NodeBlock(scene, target);
            Assert.Contains("emitting = false\n", node);
            Assert.Contains("local_coords = true\n", node); // 부모 좌표계를 따름
            Assert.DoesNotContain($"NodePath(\"{target}\")", scene); // 때 트랙 없음
        }
        Assert.Contains("amount = 36\n", NodeBlock(scene, "Pop (Rocket Burst 1)")); // 3 × 12
    }

    [Fact]
    public void SubEmitterBirth_TargetFollowsParentEmission()
    {
        using var dir = new TempDir();
        var fx = Effect(true,
            new VfxEmitter { Name = "Smoke", Rate = 10, Bursts = [new(0.5, 4)], Lifetime = new(1), SubEmitter = "Puff", SubTrigger = VfxSubTrigger.Birth, SubCount = 3,
                Shape = new VfxShape { Kind = VfxShapeKind.Box, Width = 40, Height = 10, OffsetY = 20 } },
            new VfxEmitter { Name = "Puff", Rate = 0, Lifetime = new(0.5) });
        VfxGodotExport.Write(fx, dir.Path, "s");
        var scene = File.ReadAllText(dir.File("s.tscn"));

        Assert.DoesNotContain("sub_emitter", scene);
        var rate = NodeBlock(scene, "Puff (Smoke)");
        Assert.Contains("amount = 15\n", rate); // 10/s × 3 × 0.5s
        Assert.Contains("position = Vector2(0.0, -20.0)\n", rate); // 부모 모양 중심
        Assert.Contains("emission_box_extents = Vector3(20.0, 5.0, 0.0)\n", MaterialOf(scene, "Puff (Smoke)"));
        Assert.Contains("amount = 12\n", NodeBlock(scene, "Puff (Smoke) Burst 1"));
    }

    [Fact]
    public void Shapes_RingCircleBoxLine_AndPointsForArcsAndTiltedLines()
    {
        using var dir = new TempDir();
        var fx = Effect(true,
            new VfxEmitter { Name = "Ring", Shape = new VfxShape { Kind = VfxShapeKind.Ring, Radius = 20, Thickness = 0.25 } },
            new VfxEmitter { Name = "Disc", Shape = new VfxShape { Kind = VfxShapeKind.Circle, Radius = 10 } },
            new VfxEmitter { Name = "Upright", Shape = new VfxShape { Kind = VfxShapeKind.Box, Width = 30, Height = 10, Angle = 90 } },
            new VfxEmitter { Name = "Flat", Shape = new VfxShape { Kind = VfxShapeKind.Line, Width = 50 } },
            new VfxEmitter { Name = "Tilted", Shape = new VfxShape { Kind = VfxShapeKind.Line, Width = 50, Angle = 30 } },
            new VfxEmitter { Name = "Half", Shape = new VfxShape { Kind = VfxShapeKind.Circle, Radius = 10, Arc = 180 } });
        VfxGodotExport.Write(fx, dir.Path, "shapes");
        var scene = File.ReadAllText(dir.File("shapes.tscn"));

        var ring = MaterialOf(scene, "Ring");
        Assert.Contains("emission_shape = 6\n", ring);
        Assert.Contains("emission_ring_height = 0.0\n", ring);
        Assert.Contains("emission_ring_radius = 20.0\nemission_ring_inner_radius = 15.0\n", ring);
        Assert.Contains("emission_ring_inner_radius = 0.0\n", MaterialOf(scene, "Disc"));
        Assert.Contains("emission_box_extents = Vector3(5.0, 15.0, 0.0)\n", MaterialOf(scene, "Upright"));
        Assert.Contains("emission_box_extents = Vector3(25.0, 0.0, 0.0)\n", MaterialOf(scene, "Flat"));
        foreach (var name in new[] { "Tilted", "Half" })
        {
            var m = MaterialOf(scene, name);
            Assert.Contains("emission_shape = 4\n", m);
            Assert.Contains("emission_point_count = 1024\n", m);
        }
        Assert.Contains("\"format\": \"RGFloat\"", scene);
    }

    [Fact]
    public void Look_RotationAlignColorsAndBlend()
    {
        using var dir = new TempDir();
        var fx = Effect(true,
            new VfxEmitter
            {
                Name = "Spin", StartRotation = new(10, 30), AngularVelocity = new(-90), TangentialAccel = new(20, 40), Blend = VfxBlend.Additive,
                StartColor = VfxGradient.Solid(new Color32(255, 0, 0)), ColorOverLife = VfxGradient.Solid(Color32.White),
                SizeOverLife = VfxCurve.Line(1, 0),
            },
            new VfxEmitter { Name = "Aligned", AlignToVelocity = true, Texture = "builtin:streak", StartRotation = new(45) });
        VfxGodotExport.Write(fx, dir.Path, "look");
        var scene = File.ReadAllText(dir.File("look.tscn"));

        var spin = MaterialOf(scene, "Spin");
        Assert.Contains("angle_min = 10.0\nangle_max = 30.0\n", spin); // Godot 2D 파티클 각도 +도 화면 반시계
        Assert.Contains("angular_velocity_min = -90.0\nangular_velocity_max = -90.0\n", spin);
        Assert.Contains("tangential_accel_min = -40.0\ntangential_accel_max = -20.0\n", spin); // Godot +는 시계 방향
        // 처음 색은 한 색이어도 그라데이션(Godot color는 Forward+ 2D에서 선형으로 바뀌어 어둡게 보임)
        Assert.DoesNotContain("\ncolor = ", spin);
        Assert.Contains("color_initial_ramp = ", spin);
        Assert.DoesNotContain("color_ramp = ", spin.Replace("color_initial_ramp", ""));
        Assert.Contains("scale_curve = ", spin);
        Assert.Contains("blend_mode = 1\n", scene);

        var aligned = MaterialOf(scene, "Aligned");
        Assert.Contains("particle_flag_align_y = true\n", aligned);
        Assert.DoesNotContain("angle_min", aligned);
        // align_y는 그림 아래쪽이 나아가는 쪽 → 그림을 시계 방향 90°(줄무늬의 밝은 오른쪽 끝이 아래로)
        var png = PngIO.Load(dir.File("look_streak_aligned.png"));
        Assert.Equal((1, 8), (png.Width, png.Height));
        Assert.True(png.Get(0, 7).A > png.Get(0, 0).A);
    }

    [Fact]
    public void Frames_RepackedToExactCellCount()
    {
        using var dir = new TempDir();
        var frames = Enumerable.Range(0, 5).Select(i =>
        {
            var img = new PixelImage(3, 2);
            Array.Fill(img.Pixels, new Color32((byte)(i * 50), 0, 0));
            return img;
        }).ToList();
        var tex = VfxTexture.FromFrames("t", "anim", frames); // 3 × 2 칸에 5프레임
        var fx = Effect(true,
            new VfxEmitter { Name = "Life", Texture = "t" },
            new VfxEmitter { Name = "Fps", Texture = "t", FrameMode = VfxFrameMode.Fps, FrameRate = 10, Lifetime = new(1) });
        fx.Textures.Add(tex);
        VfxGodotExport.Write(fx, dir.Path, "f");
        var scene = File.ReadAllText(dir.File("f.tscn"));

        var png = PngIO.Load(dir.File("f_anim.png"));
        Assert.Equal((15, 2), (png.Width, png.Height)); // 5 × 1 — 빈 칸 없음
        Assert.Equal(new Color32(200, 0, 0), png.Get(12, 0));
        Assert.Contains("particles_anim_h_frames = 5\nparticles_anim_v_frames = 1\nparticles_anim_loop = false\n", scene);
        Assert.Contains("particles_anim_loop = true\n", scene);
        Assert.Contains("anim_speed_min = 1.0\n", MaterialOf(scene, "Life"));
        Assert.Contains("anim_speed_min = 2.0\n", MaterialOf(scene, "Fps")); // 수명 1초 × 10fps ÷ 5칸
    }

    [Fact]
    public void Trail_UsesRibbonTextureAndAlign()
    {
        using var dir = new TempDir();
        var fx = Effect(true, new VfxEmitter { Name = "Comet", Trail = true, TrailLifetime = 0.4, TrailWidth = 6, StartSize = new(3) });
        var written = VfxGodotExport.Write(fx, dir.Path, "c");
        var scene = File.ReadAllText(dir.File("c.tscn"));

        Assert.Contains(dir.File("c_Comet_trail.png"), written);
        var node = NodeBlock(scene, "Comet");
        Assert.Contains("trail_enabled = true\ntrail_lifetime = 0.4\n", node);
        var material = MaterialOf(scene, "Comet");
        Assert.Contains("particle_flag_align_y = true\n", material);
        Assert.DoesNotContain("scale_min", material); // 띠 굵기는 그림 가로
        var ribbon = PngIO.Load(dir.File("c_Comet_trail.png"));
        int Opaque(int y) => Enumerable.Range(0, ribbon.Width).Count(x => ribbon.Get(x, y).A > 128);
        Assert.InRange(Opaque(0), 5, 7); // 머리 = TrailWidth
        int Ink(int y) => Enumerable.Range(0, ribbon.Width).Sum(x => ribbon.Get(x, y).A);
        Assert.True(Ink(0) > Ink(ribbon.Height / 2) && Ink(ribbon.Height / 2) > Ink(ribbon.Height - 1)); // 끝으로 가늘어지고 흐려짐
    }

    [Fact]
    public void Rewrite_SameEffect_LeavesFilesUntouched()
    {
        using var dir = new TempDir();
        var fx = Effect(true, new VfxEmitter { Name = "A" });
        var written = VfxGodotExport.Write(fx, dir.Path, "a");
        var old = DateTime.UtcNow.AddDays(-1);
        foreach (var p in written) File.SetLastWriteTimeUtc(p, old);
        VfxGodotExport.Write(fx, dir.Path, "a");
        Assert.All(written, p => Assert.Equal(old, File.GetLastWriteTimeUtc(p)));
    }

    [Fact]
    public void Ribbon_IsLine2DWithPathScript_NoTexture()
    {
        using var dir = new TempDir();
        var fx = Effect(false, new VfxEmitter
        {
            Name = "Swing", Kind = VfxEmitterKind.Ribbon, TrailLifetime = 0.25, TrailWidth = 6, Delay = 0.1, Blend = VfxBlend.Additive, WorldSpace = true,
            Shape = new VfxShape { OffsetX = 10, OffsetY = 4 }, StartColor = VfxGradient.Solid(new Color32(255, 0, 0, 255)),
            ColorOverLife = VfxGradient.Of(new(0, Color32.White), new(1, new Color32(255, 255, 255, 0))),
        });
        var written = VfxGodotExport.Write(fx, dir.Path, "s");
        var scene = File.ReadAllText(dir.File("s.tscn"));

        Assert.Equal(["s.tscn"], written.Select(Path.GetFileName));
        var node = NodeBlock(scene, "Swing");
        Assert.Contains("type=\"Line2D\"", node);
        Assert.Contains("width = 6.0\n", node);
        Assert.Contains("joint_mode = 2\n", node);
        Assert.DoesNotContain("cap_mode", node); // 우리 리본처럼 끝을 막지 않음(기본 0)
        Assert.Contains("process_priority = 100\n", node); // 부모를 옮기는 AnimationPlayer 뒤에 돌아 한 프레임 늦은 자리를 잇지 않음
        Assert.Contains("lifetime = 0.25\ndelay = 0.1\nduration = 1.0\nloop = false\nworld = true\nhead = Vector2(10.0, -4.0)\n", node);
        // 머리 빨강 → 끝 투명 빨강, 더하기
        Assert.Contains("colors = PackedColorArray(1.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0, 0.0)", scene);
        Assert.Contains("blend_mode = 1", scene);
        Assert.Contains("[sub_resource type=\"GDScript\"", scene);
        Assert.Contains("extends Line2D", scene);
        // 파티클이 없으면 AnimationPlayer도 없음
        Assert.DoesNotContain("type=\"AnimationPlayer\"", scene);
        Assert.Equal([new VfxExportNote(VfxExportNoteKind.RibbonScript, "Swing")], VfxGodotExport.Notes(fx));
    }

    [Fact]
    public void Notes_ListSkippedAndApproximatedFeatures_ActorEmitterHasNoNode()
    {
        using var dir = new TempDir();
        var fx = Effect(true,
            new VfxEmitter { Name = "Ghost", Texture = VfxBuiltinTextures.Actor },
            new VfxEmitter { Name = "Dust", RateOverDistance = 0.5, Trail = true },
            new VfxEmitter { Name = "Smoke", SubEmitter = "Puff", SubTrigger = VfxSubTrigger.Birth },
            new VfxEmitter { Name = "Puff" });
        VfxGodotExport.Write(fx, dir.Path, "n");

        Assert.DoesNotContain("Ghost", File.ReadAllText(dir.File("n.tscn")));
        Assert.Equal(
        [
            new VfxExportNote(VfxExportNoteKind.ActorSkipped, "Ghost"),
            new VfxExportNote(VfxExportNoteKind.DistanceIgnored, "Dust"),
            new VfxExportNote(VfxExportNoteKind.TrailNeedsForward, "Dust"),
            new VfxExportNote(VfxExportNoteKind.BirthSubEmitterApprox, "Smoke"),
            new VfxExportNote(VfxExportNoteKind.AnimationPlayerStarts, ""),
        ], VfxGodotExport.Notes(fx));
    }
}
