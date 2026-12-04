using System.Drawing;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>3D 레이어에서 넣어 온 애니메이션 오브젝트: 자기 회전은 모델을 돌려 다시 그린다.</summary>
public class AnimModelTests
{
    private static AnimScene SceneWithBox(TempDir tmp)
    {
        var p = new SpriteProject(48, 48);
        p.AddModelLayer(Model3DLayerTests.BoxModel(tmp), new Size(32, 32));
        return new AnimScene { Perspective = false, Objects = AnimProjectImport.FromProject(p) };
    }

    /// <summary>상자 오브젝트(새 문서의 빈 레이어는 그림 없는 오브젝트).</summary>
    private static AnimObject Box(AnimScene scene) => scene.Objects.Single(o => o.Frames.Count > 0);

    private static PixelImage Render(AnimScene scene)
    {
        var image = new PixelImage(96, 96);
        AnimRenderer.Render(scene, 0, image, new AnimView(1, 48, 48));
        return image;
    }

    [Fact]
    public void Unrotated_model_object_draws_imported_picture()
    {
        using var tmp = new TempDir();
        var scene = SceneWithBox(tmp);
        var o = Box(scene);
        Assert.True(o.IsModel);
        var quad = Assert.Single(AnimRenderer.Layout(scene, 0, new AnimView(1, 0, 0)));
        Assert.Same(o.Frames[0], quad.Image);
    }

    [Fact]
    public void Edge_on_rotation_rerenders_model_instead_of_flattening_plane()
    {
        using var tmp = new TempDir();
        var scene = SceneWithBox(tmp);
        var o = Box(scene);
        o.Values[AnimProperty.RotationY] = 90;
        // 평면이었다면 옆으로 서서 사라지지만, 상자는 돌려 그려 그대로 보인다
        var quad = Assert.Single(AnimRenderer.Layout(scene, 0, new AnimView(1, 0, 0)));
        Assert.NotSame(o.Frames[0], quad.Image);
        Assert.True(Render(scene).GetOpaqueBounds().Width > 4);
    }

    [Fact]
    public void Roll_turns_the_same_way_as_a_flat_picture()
    {
        using var tmp = new TempDir();
        var model = SceneWithBox(tmp);
        var flat = model.Clone();
        Box(flat).Model = null;
        Box(flat).Values[AnimProperty.RotationZ] = 30;
        var expected = Render(flat);

        double Overlap(float degrees)
        {
            Box(model).Values[AnimProperty.RotationZ] = degrees;
            var actual = Render(model);
            int both = 0, either = 0;
            for (int i = 0; i < actual.Pixels.Length; i++)
            {
                bool a = actual.Pixels[i].A > 0, b = expected.Pixels[i].A > 0;
                if (a && b) both++;
                if (a || b) either++;
            }
            return (double)both / either;
        }
        Assert.True(Overlap(30) > Overlap(-30));
    }

    [Fact]
    public void File_round_trip_keeps_model()
    {
        using var tmp = new TempDir();
        var scene = SceneWithBox(tmp);
        Box(scene).Values[AnimProperty.RotationY] = 60;
        var expected = Render(scene);
        var path = tmp.File("a" + AnimSceneFile.Extension);
        AnimSceneFile.Save(scene, path);
        var loaded = AnimSceneFile.Load(path);
        Assert.True(Box(loaded).IsModel);
        Assert.Equal(expected.Pixels.ToArray(), Render(loaded).Pixels.ToArray());
    }

    [Fact]
    public void Engine_export_bakes_turning_model_into_frames()
    {
        using var tmp = new TempDir();
        var scene = SceneWithBox(tmp);
        var o = Box(scene);
        o.Set(AnimProperty.RotationY, 0, 0);
        o.Set(AnimProperty.RotationY, 90, 3);
        var baked = AnimModelBake.Baked(scene);
        var b = Box(baked);
        Assert.False(b.IsModel);
        Assert.Equal(4, b.Frames.Count);
        Assert.Null(b.TrackOf(AnimProperty.RotationY));
        // 굳힌 장면이 원래 장면과 같은 모습
        for (int f = 0; f < 4; f++)
        {
            var want = new PixelImage(96, 96);
            var got = new PixelImage(96, 96);
            AnimRenderer.Render(scene, f, want, new AnimView(1, 48, 48));
            AnimRenderer.Render(baked, f, got, new AnimView(1, 48, 48));
            Assert.Equal(want.Pixels.ToArray(), got.Pixels.ToArray());
        }
        // 원래 장면은 그대로
        Assert.True(o.IsModel);
    }

    [Fact]
    public void Rotation_y_turns_in_place_around_world_up_under_a_pitched_camera()
    {
        using var tmp = new TempDir();
        var o = Box(SceneWithBox(tmp));
        Assert.NotEqual(0, o.Model!.Model.Render.Pitch);
        // 정육면체는 세상 위축 둘레로 90° 돌면 윤곽이 그대로(화면 세로축으로 돌면 내려다보는 카메라에서 기울어 윤곽이 바뀜)
        var turned = o.Model.Render(0, new System.Numerics.Vector3(0, 90, 0), o.PivotX, o.PivotY).Image;
        var full = o.Model.Render(0, new System.Numerics.Vector3(0, 360, 0), o.PivotX, o.PivotY).Image;
        Assert.Equal((full.Width, full.Height), (turned.Width, turned.Height));
        Assert.Equal(full.Pixels.ToArray().Select(c => c.A > 0), turned.Pixels.ToArray().Select(c => c.A > 0));
    }

    [Fact]
    public void Rotated_model_keeps_layer_effects_and_saves_them()
    {
        using var tmp = new TempDir();
        var p = new SpriteProject(48, 48);
        var layer = p.AddModelLayer(Model3DLayerTests.BoxModel(tmp), new Size(32, 32));
        var red = new Color32(255, 0, 0, 255);
        p.SetLayerEffects(p.IndexOf(layer), [new ColorOverlayEffect { Color = red }]);
        var scene = new AnimScene { Perspective = false, Objects = AnimProjectImport.FromProject(p) };
        Box(scene).Values[AnimProperty.RotationY] = 45;
        var turned = Render(scene);
        Assert.True(turned.GetOpaqueBounds().Width > 4);
        Assert.All(turned.Pixels.ToArray().Where(c => c.A > 0), c => Assert.Equal((255, 0, 0), (c.R, c.G, c.B)));

        var path = tmp.File("e" + AnimSceneFile.Extension);
        AnimSceneFile.Save(scene, path);
        Assert.Equal(turned.Pixels.ToArray(), Render(AnimSceneFile.Load(path)).Pixels.ToArray());
    }

    [Fact]
    public void Engine_export_keeps_children_turning_with_a_baked_model_parent()
    {
        using var tmp = new TempDir();
        var scene = SceneWithBox(tmp);
        var box = Box(scene);
        box.Values[AnimProperty.ScaleX] = 1.5f;
        box.Set(AnimProperty.RotationZ, 0, 0);
        box.Set(AnimProperty.RotationZ, 90, 3);
        var dot = new PixelImage(4, 4);
        dot.FillRect(new Rectangle(0, 0, 4, 4), new Color32(0, 0, 255, 255));
        var child = new AnimObject { Name = "Child", ParentId = box.Id, Frames = [dot], FrameDurations = [100], PivotX = 2, PivotY = 2 };
        child.Values[AnimProperty.PositionX] = 14;
        scene.Objects.Add(child);

        var baked = AnimModelBake.Baked(scene);
        Assert.DoesNotContain(baked.Objects, o => o.IsModel);
        var bakedChild = baked.Objects.Single(o => o.Name == "Child");
        Assert.NotNull(baked.Find(bakedChild.ParentId)!.TrackOf(AnimProperty.RotationZ));
        for (int f = 0; f < 4; f++)
        {
            var want = new PixelImage(96, 96);
            var got = new PixelImage(96, 96);
            AnimRenderer.Render(scene, f, want, new AnimView(1, 48, 48));
            AnimRenderer.Render(baked, f, got, new AnimView(1, 48, 48));
            Assert.Equal(want.Pixels.ToArray(), got.Pixels.ToArray());
        }
    }
}
