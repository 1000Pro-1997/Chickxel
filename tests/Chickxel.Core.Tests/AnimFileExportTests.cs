using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>애니메이션 → 그림 파일: 애니메이션마다 이름·길이·되풀이, 파일 목록 묶음.</summary>
public class AnimFileExportTests
{
    private static AnimScene TwoAnimations()
    {
        var image = new PixelImage(2, 2);
        image.Clear(new Color32(255, 0, 0));
        var o = new AnimObject { Name = "Hero", Frames = [image], FrameDurations = [100] };
        var scene = new AnimScene { Fps = 10, Objects = [o] };
        scene.Action.Name = "Walk";
        o.Set(AnimProperty.PositionX, 0, 0);
        o.Set(AnimProperty.PositionX, 4, 3);
        scene.SelectAction(scene.AddAction("Attack / heavy"));
        scene.Action.Loop = false;
        o.Set(AnimProperty.PositionY, 0, 0);
        o.Set(AnimProperty.PositionY, 6, 5);
        scene.SelectAction(0);
        return scene;
    }

    [Fact]
    public void EachAnimation_IsRenderedAndWritten_UnderTheAnimationFileName()
    {
        using var dir = new TempDir();
        var scene = TwoAnimations();
        Assert.Equal(["hero@Walk", "hero@Attack _ heavy"], AnimFileExport.OutputNames(scene, "hero"));

        // 키 사이 이어 그리기(기본): 10 FPS 장면 프레임 하나를 5장으로 — 초당 50장, 걷기 4프레임 = 20장
        var smooth = AnimFileExport.Render(scene, 0)!;
        Assert.Equal((20, 20), (smooth.Images.Count, smooth.FrameMs));
        Assert.Equal(20, AnimFileExport.FrameCount(scene, 0));

        scene.ExportInBetween = false;
        var walk = AnimFileExport.Render(scene, 0)!;
        var attack = AnimFileExport.Render(scene, 1)!;
        Assert.Equal((4, 100), (walk.Images.Count, walk.FrameMs));
        Assert.Equal(6, attack.Images.Count);
        // 그 애니메이션이 닿는 범위만큼: 걷기는 옆으로 4칸, 공격은 아래로 6칸
        Assert.Equal((6, 2), (walk.Images[0].Width, walk.Images[0].Height));
        Assert.Equal((2, 8), (attack.Images[0].Width, attack.Images[0].Height));
        Assert.Equal(0, scene.ActiveAction);

        var gif = AnimFileExport.OutputPath(scene, 1, dir.Path, "hero", AnimFileFormat.Gif);
        AnimFileExport.Write(attack, AnimFileFormat.Gif, gif, scene.Actions[1].Loop);
        Assert.Equal("hero@Attack _ heavy.gif", Path.GetFileName(gif));
        Assert.True(File.Exists(gif));
        var frames = AnimFileExport.OutputPath(scene, 0, dir.Path, "hero", AnimFileFormat.FramePngs);
        AnimFileExport.Write(walk, AnimFileFormat.FramePngs, frames, true);
        Assert.Equal(4, Directory.GetFiles(frames, "*.png").Length);

        // 파일 목록: 애니메이션 파일 옆의 결과물은 그 아래로 묶임
        var anim = Path.Combine(dir.Path, "hero" + AnimSceneFile.Extension);
        var family = ProjectFamily.Group([anim], [gif, Path.Combine(dir.Path, "other.png")], _ => [], _ => true);
        Assert.Equal([gif], family[anim]);
    }

    [Fact]
    public void EnginePreview_MovesBetweenPixelCells_WhileFileFramesSnap()
    {
        // 4칸을 3프레임(키 사이 이어 그려 15장)에 걸쳐 옮김: 픽셀 칸에 맞추면 자리가 5가지뿐, 엔진 미리보기는 장마다 다른 자리
        var scene = TwoAnimations();
        static int Left(PixelImage image)
        {
            for (int x = 0; x < image.Width; x++)
                for (int y = 0; y < image.Height; y++)
                    if (image[x, y].A > 0) return x;
            return -1;
        }
        var snapped = AnimFileExport.Render(scene, 0)!;
        var preview = AnimFileExport.RenderPreview(scene, 0, 800, 800, long.MaxValue)!;
        Assert.Equal(snapped.FrameMs, preview.FrameMs);
        int scale = preview.Images[0].Height / 4; // 2칸 + 위아래 여유 한 칸씩
        Assert.True(scale > 1);
        var steps = preview.Images.Take(16).Select(Left).ToList();
        Assert.True(steps.Distinct().Count() > snapped.Images.Take(16).Select(Left).Distinct().Count());
        Assert.True(steps.Zip(steps.Skip(1)).All(p => p.Second >= p.First), "keeps moving one way");
        // 한도가 작으면 배율을 낮춤(그래도 1 이상)
        Assert.Equal(4, AnimFileExport.RenderPreview(scene, 0, 800, 800, 1)!.Images[0].Height);
    }

    [Fact]
    public void OneAnimation_UsesThePlainName()
    {
        var scene = TwoAnimations();
        scene.RemoveAction(1);
        Assert.Equal(["hero"], AnimFileExport.OutputNames(scene, "hero"));
        Assert.Null(AnimFileExport.Render(new AnimScene(), 0));
    }

    [Fact]
    public void GalleryUpload_RendersSmoothly_AndLowersTheRateInsteadOfDroppingFrames()
    {
        var scene = TwoAnimations();
        scene.ExportInBetween = false; // 장면 설정과 상관없이 이어 그림
        Assert.Equal(5, AnimFileExport.SmoothSteps(scene, 0, 1000));
        var gif = AnimFileExport.Render(scene, 0, steps: AnimFileExport.SmoothSteps(scene, 0, 1000))!;
        Assert.Equal((20, 20), (gif.Images.Count, gif.FrameMs));
        // 한도(장 수)가 모자라면 초당 장 수를 낮춰 모든 프레임이 들어가게: 걷기 4프레임, 한도 10장 → 2장씩(8장, 50ms)
        int steps = AnimFileExport.SmoothSteps(scene, 0, 10);
        Assert.Equal(2, steps);
        var capped = AnimFileExport.Render(scene, 0, steps: steps)!;
        Assert.Equal((8, 50), (capped.Images.Count, capped.FrameMs));
        // 한 장씩으로도 넘으면 1(뒤를 자르지 않음 — 올리기 창이 알림)
        Assert.Equal(1, AnimFileExport.SmoothSteps(scene, 0, 3));
    }

    [Fact]
    public void SharingBytes_KeepTheScene_WithoutLocalPaths()
    {
        var scene = TwoAnimations();
        scene.Objects[0].Source = Path.Combine("C:", "Users", "me", "hero.chickxel");
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Gif, Name = "hero", Folder = Path.Combine("C:", "Users", "me", "out") });
        var shared = AnimSceneFile.FromJson(System.Text.Json.Nodes.JsonNode.Parse(AnimSceneFile.ToSharingBytes(scene))!);
        Assert.Equal("hero.chickxel", shared.Objects[0].Source);
        Assert.Null(Assert.Single(shared.Exports).Folder);
        Assert.Equal(["Walk", "Attack / heavy"], shared.Actions.Select(a => a.Name));
    }

    [Fact]
    public void ExportList_IsSavedInTheFile_AndPicksItsAnimationsAndFolder()
    {
        using var dir = new TempDir();
        var scene = TwoAnimations();
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Apng, Name = "hero", Folder = "out", Actions = ["Attack / heavy"], OnSave = true });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Godot, Name = "rig" });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Unity, Name = "rig", VfxMode = AnimVfxMode.Particles });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Unity, Name = "baked", VfxMode = AnimVfxMode.Pixels });
        var path = Path.Combine(dir.Path, "hero" + AnimSceneFile.Extension);
        AnimSceneFile.Save(scene, path);
        var loaded = AnimSceneFile.Load(path);

        var apng = loaded.Exports[0];
        Assert.Equal((AnimExportKind.Apng, "hero", "out", true), (apng.Kind, apng.Name, apng.Folder, apng.OnSave));
        // 고른 애니메이션만, 위치는 애니메이션 파일 폴더 기준
        Assert.Equal([Path.Combine(dir.Path, "out", "hero@Attack _ heavy.png")], apng.OutputPaths(loaded, dir.Path));
        // 엔진은 고른 것과 상관없이 모든 애니메이션(Godot: 아틀라스 + 씬), 위치가 없으면 파일 옆
        Assert.Equal(AnimExportKind.Godot, loaded.Exports[1].Kind);
        Assert.Equal([0, 1], loaded.Exports[1].ActionIndices(loaded));
        Assert.All(loaded.Exports[1].OutputPaths(loaded, dir.Path), f => Assert.Equal(dir.Path, Path.GetDirectoryName(f)));
        // VFX 방식: 고른 대로(고르지 않은 줄은 치킥셀 런타임)
        AnimVfxMode[] chosen = [AnimVfxMode.Runtime, AnimVfxMode.Particles, AnimVfxMode.Pixels];
        Assert.Equal(chosen, loaded.Exports.Skip(1).Select(e => e.VfxMode));
        // 치킥셀 런타임이 생기기 전 파일("vfx" 키): 그때의 기본값이던 픽셀 프레임은 지금 기본값으로, 고른 엔진 파티클은 그대로. 값이 없는 줄도 기본값
        var old = AnimSceneFile.ToJson(scene);
        foreach (var e in old["exports"]!.AsArray())
        {
            var entry = e!.AsObject();
            string? mode = (string?)entry["vfxMode"];
            entry.Remove("vfxMode");
            if (mode is nameof(AnimVfxMode.Particles) or nameof(AnimVfxMode.Pixels)) entry["vfx"] = mode;
        }
        Assert.Equal([AnimVfxMode.Runtime, AnimVfxMode.Particles, AnimVfxMode.Runtime], AnimSceneFile.FromJson(old).Exports.Skip(1).Select(e => e.VfxMode));

        // 사본은 따로 고침(실행취소 스냅숏)
        var clone = loaded.Clone();
        clone.Exports[0].Actions!.Add("Walk");
        Assert.Single(loaded.Exports[0].Actions!);
    }
}
