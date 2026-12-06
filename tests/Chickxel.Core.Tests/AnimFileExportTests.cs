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
    public void OneAnimation_UsesThePlainName()
    {
        var scene = TwoAnimations();
        scene.RemoveAction(1);
        Assert.Equal(["hero"], AnimFileExport.OutputNames(scene, "hero"));
        Assert.Null(AnimFileExport.Render(new AnimScene(), 0));
    }

    [Fact]
    public void ExportList_IsSavedInTheFile_AndPicksItsAnimationsAndFolder()
    {
        using var dir = new TempDir();
        var scene = TwoAnimations();
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Apng, Name = "hero", Folder = "out", Actions = ["Attack / heavy"], OnSave = true });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Godot, Name = "rig" });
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

        // 사본은 따로 고침(실행취소 스냅숏)
        var clone = loaded.Clone();
        clone.Exports[0].Actions!.Add("Walk");
        Assert.Single(loaded.Exports[0].Actions!);
    }
}
