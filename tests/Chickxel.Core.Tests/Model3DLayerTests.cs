using System.Drawing;
using System.Numerics;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Tests;

public class Model3DLayerTests
{
    private static readonly Size CelSize = new(32, 32);
    private static readonly ModelTransform Turned = new(Vector3.Zero, new Vector3(0, 45, 0), Vector3.One);

    /// <summary>바깥 .bin을 쓰는 glTF 상자(한 변 2, 가운데 원점)를 <paramref name="folder"/>에 쓰고 .gltf 경로를 돌려준다.</summary>
    internal static string WriteBox(string folder)
    {
        Directory.CreateDirectory(folder);
        float[] positions = [-1, -1, -1, 1, -1, -1, 1, 1, -1, -1, 1, -1, -1, -1, 1, 1, -1, 1, 1, 1, 1, -1, 1, 1];
        ushort[] indices =
        [
            0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4,
            3, 6, 2, 3, 7, 6, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5,
        ];
        var bin = new byte[positions.Length * 4 + indices.Length * 2];
        Buffer.BlockCopy(positions, 0, bin, 0, positions.Length * 4);
        Buffer.BlockCopy(indices, 0, bin, positions.Length * 4, indices.Length * 2);
        File.WriteAllBytes(Path.Combine(folder, "box.bin"), bin);
        var path = Path.Combine(folder, "box.gltf");
        File.WriteAllText(path, $$"""
            {
              "asset": { "version": "2.0" },
              "scene": 0,
              "scenes": [ { "nodes": [ 0 ] } ],
              "nodes": [ { "mesh": 0 } ],
              "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] } ],
              "buffers": [ { "uri": "box.bin", "byteLength": {{bin.Length}} } ],
              "bufferViews": [
                { "buffer": 0, "byteOffset": 0, "byteLength": {{positions.Length * 4}} },
                { "buffer": 0, "byteOffset": {{positions.Length * 4}}, "byteLength": {{indices.Length * 2}} }
              ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 8, "type": "VEC3", "min": [ -1, -1, -1 ], "max": [ 1, 1, 1 ] },
                { "bufferView": 1, "componentType": 5123, "count": {{indices.Length}}, "type": "SCALAR" }
              ]
            }
            """);
        return path;
    }

    internal static ModelObject BoxModel(TempDir tmp) => ModelObject.Create(ModelSource.FromFile(WriteBox(tmp.File("box"))), new ModelRenderSettings());

    private static (SpriteProject Project, Layer Layer) ProjectWithBox(ModelObject model, int frames = 2)
    {
        var p = new SpriteProject(48, 48);
        while (p.Frames.Count < frames) p.AddFrame();
        var layer = p.AddModelLayer(model, CelSize);
        return (p, layer);
    }

    private static Color32[] Pixels(SpriteProject p, Layer layer, int frame) => p.GetCel(layer, p.Frames[frame])!.Pixels.ToArray();

    [Fact]
    public void Layers_copied_from_another_document_paste_as_new_layers()
    {
        using var tmp = new TempDir();
        var (src, model) = ProjectWithBox(BoxModel(tmp));
        src.SetModelTransform(model, 1, Turned);
        var paint = src.AddLayer(name: "paint");
        var dot = new PixelImage(48, 48);
        dot.Set(3, 4, new Color32(10, 20, 30, 255));
        src.PlaceCel(src.IndexOf(paint), 0, dot);
        var clip = src.CopyCelBlock([src.IndexOf(model), src.IndexOf(paint)], [0, 1], sourceLayers: [model, paint]);

        // 다른 문서(크기·프레임 수 다름): 덮어쓰지 않고 새 레이어 둘, 3D 레이어는 3D 그대로(모델·변형·그림)
        var dst = new SpriteProject(64, 64);
        var first = dst.Layers[0];
        Assert.Null(dst.ClipLayers(clip));
        var made = dst.PasteLayerCopies("paste", clip, 1)!;
        Assert.Equal(3, dst.Layers.Count);
        Assert.Same(first, dst.Layers[0]);
        Assert.Equal(2, dst.Frames.Count);
        var pastedModel = made.Single(l => l.IsModel);
        Assert.Same(model.Model, pastedModel.Model);
        Assert.Equal(model.PartSize, pastedModel.PartSize);
        Assert.Equal(Turned, dst.GetModelTransform(pastedModel, 1));
        Assert.Equal(Pixels(src, model, 1), Pixels(dst, pastedModel, 1));
        var pastedPaint = made.Single(l => l.Name == "paint");
        Assert.Equal(new Color32(10, 20, 30, 255), dst.GetCel(pastedPaint, dst.Frames[0])!.Get(3, 4));
        Assert.True(dst.IsCelEmpty(0, 0));

        dst.Undo();
        Assert.Single(dst.Layers);
        Assert.Single(dst.Frames);
    }

    [Fact]
    public void Layers_copied_as_images_only_paste_as_one_plain_canvas_layer()
    {
        using var tmp = new TempDir();
        var (src, model) = ProjectWithBox(BoxModel(tmp));
        var clip = src.CopyCelBlock([src.IndexOf(model)], [0, 1], links: false, sourceLayers: [model]);
        var canvas = src.Flatten(0);

        // 같은 문서에서도 3D 레이어 복제가 아닌 캔버스 크기 일반 레이어 하나(보이는 그대로의 그림)
        Assert.Null(src.ClipLayers(clip));
        var made = src.PasteLayerCopies("paste", clip, src.Layers.Count)!;
        var pasted = Assert.Single(made);
        Assert.False(pasted.IsModel);
        Assert.False(pasted.IsPart);
        Assert.Equal(src.Size, src.GetCel(pasted, src.Frames[0])!.Size);
        Assert.Equal(canvas.Pixels.ToArray(), src.GetCel(pasted, src.Frames[0])!.Pixels.ToArray());
    }

    [Fact]
    public void Pasting_a_3d_cel_into_another_frame_copies_its_pose()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        p.SetModelTransform(layer, 0, Turned);
        int row = p.IndexOf(layer);
        var clip = p.CopyCelBlock([row], [0]);

        p.PasteCelBlock("paste", clip.Rows, clip.FrameCount, [row], 0, 1);

        Assert.Equal(Turned, p.GetModelTransform(layer, 1));
        Assert.Equal(Pixels(p, layer, 0), Pixels(p, layer, 1));
        p.Undo();
        Assert.Equal(ModelTransform.Identity, p.GetModelTransform(layer, 1));
    }

    [Fact]
    public void Erasing_a_3d_cel_hides_only_that_frame_and_redraws_keep_it_hidden()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp), frames: 3);
        int row = p.IndexOf(layer);

        Assert.Equal(1, p.EraseCels([(row, 1)]));

        Assert.Null(p.GetCel(layer, p.Frames[1]));
        Assert.NotNull(p.GetCel(layer, p.Frames[0]));
        // 다른 프레임을 돌리거나 그리기 설정을 바꿔도(모든 프레임 다시 그림) 지운 프레임은 그대로 비어 있다
        p.SetModelTransformsFitted(layer, [(0, Turned)], 0);
        p.SetModelObject(layer, layer.Model! with { Render = layer.Model.Render with { Ambient = 0.9f } }, layer.PartSize);
        Assert.Null(p.GetCel(layer, p.Frames[1]));
        Assert.NotNull(p.GetCel(layer, p.Frames[2]));
        // 그 프레임을 돌리면 다시 보인다
        p.SetModelTransform(layer, 1, Turned);
        Assert.NotNull(p.GetCel(layer, p.Frames[1]));
    }

    [Fact]
    public void Transforms_for_several_frames_go_in_as_one_step_and_keep_hidden_frames_hidden()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp), frames: 3);
        p.EraseCels([(p.IndexOf(layer), 2)]);

        p.SetModelTransformsFitted(layer, [(0, Turned), (1, Turned), (2, Turned)], 0);

        Assert.All(new[] { 0, 1, 2 }, f => Assert.Equal(Turned, p.GetModelTransform(layer, f)));
        Assert.Equal(Pixels(p, layer, 0), Pixels(p, layer, 1));
        Assert.Null(p.GetCel(layer, p.Frames[2]));
        p.Undo();
        Assert.All(new[] { 0, 1, 2 }, f => Assert.Equal(ModelTransform.Identity, p.GetModelTransform(layer, f)));
    }

    [Fact]
    public void Embedded_file_model_reads_its_side_files_without_the_originals()
    {
        using var tmp = new TempDir();
        var model = BoxModel(tmp);
        Assert.Equal(["box.bin", "box.gltf"], model.Source.Files.Keys.Order(StringComparer.Ordinal));
        var expected = model.RenderFrame(Turned, CelSize).Pixels.ToArray();
        var bytes = ModelObjectCodec.ToBytes(model);
        Directory.Delete(tmp.File("box"), recursive: true);

        var back = ModelObjectCodec.FromBytes(bytes);

        Assert.Equal(model.Source.Hash, back.Source.Hash);
        Assert.Equal(model.Fit, back.Fit);
        Assert.Equal(12, back.Source.RestPose.TriangleCount);
        Assert.Equal(expected, back.RenderFrame(Turned, CelSize).Pixels);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(30, -120, 45)]
    [InlineData(-80, 170, -175)]
    [InlineData(10, 90, 0)]
    public void Rotation_survives_a_round_trip_through_the_orientation(float x, float y, float z)
    {
        var t = new ModelTransform(Vector3.Zero, new Vector3(x, y, z), Vector3.One);
        var back = t.WithOrientation(t.Orientation);
        Assert.Equal(x, back.Rotation.X, 0.01f);
        Assert.Equal(y, back.Rotation.Y, 0.01f);
        Assert.Equal(z, back.Rotation.Z, 0.01f);
    }

    [Fact]
    public void Each_frame_keeps_its_own_transform_and_undo_restores_the_picture()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        var still = Pixels(p, layer, 1);

        p.SetModelTransform(layer, 1, Turned);

        Assert.Equal(ModelTransform.Identity, p.GetModelTransform(layer, 0));
        Assert.Equal(Turned, p.GetModelTransform(layer, 1));
        Assert.NotEqual(still, Pixels(p, layer, 1));
        Assert.Equal(still, Pixels(p, layer, 0));

        // 새 프레임은 앞 프레임의 변형·그림을 이어받는다(사이를 채우지 않음)
        p.AddFrame();
        Assert.Equal(Turned, p.GetModelTransform(layer, 2));
        Assert.Equal(Pixels(p, layer, 1), Pixels(p, layer, 2));

        p.Undo();
        p.Undo();
        Assert.Equal(ModelTransform.Identity, p.GetModelTransform(layer, 1));
        Assert.Equal(still, Pixels(p, layer, 1));
        p.Redo();
        Assert.Equal(Turned, p.GetModelTransform(layer, 1));
    }

    [Fact]
    public void Changing_the_model_redraws_every_frame_at_the_new_size_around_the_same_center()
    {
        using var tmp = new TempDir();
        var model = BoxModel(tmp);
        var (p, layer) = ProjectWithBox(model);
        p.SetModelTransform(layer, 1, Turned);
        var before = layer.PartRect;
        var flat = model with { Render = model.Render with { Ambient = 1, LightStrength = 0 } };
        var bigger = new Size(40, 40);

        p.SetModelObject(layer, flat, bigger);

        Assert.Same(flat, layer.Model);
        Assert.Equal(bigger, layer.PartSize);
        Assert.Equal(new Point(before.X - 4, before.Y - 4), layer.PartOffset);
        Assert.Equal(Turned, p.GetModelTransform(layer, 1));
        Assert.Equal(flat.RenderFrame(ModelTransform.Identity, bigger).Pixels, Pixels(p, layer, 0));
        Assert.Equal(flat.RenderFrame(Turned, bigger).Pixels, Pixels(p, layer, 1));
        p.Undo();
        Assert.Same(model, layer.Model);
        Assert.Equal(before, layer.PartRect);
    }

    [Fact]
    public void Model_layer_cannot_be_painted_until_converted_to_pixels()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        p.SetModelTransform(layer, 1, Turned);
        var turned = Pixels(p, layer, 1);
        int index = p.IndexOf(layer);
        Assert.Throws<InvalidOperationException>(() => p.BeginCelStroke(index, 0));

        p.ConvertModelToPixels(layer);

        Assert.False(layer.IsModel);
        Assert.Equal(ModelTransform.Identity, p.GetModelTransform(layer, 1));
        Assert.Equal(turned, Pixels(p, layer, 1));
        p.BeginCelStroke(index, 0)[0, 0] = Color32.Black;
        Assert.True(p.CommitCelStroke("획"));
        p.Undo();
        p.Undo();
        Assert.True(layer.IsModel);
        Assert.Equal(Turned, p.GetModelTransform(layer, 1));
    }

    [Fact]
    public void Project_file_keeps_the_model_and_per_frame_transforms()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        p.SetModelTransform(layer, 1, Turned with { Position = new Vector3(0.5f, 0, 0), Scale = new Vector3(0.75f, 1.25f, 1) });
        p.SetModelPivot(layer, new Vector3(0.25f, -0.5f, 0));
        var expected = p.GetModelTransform(layer, 1);
        using var stream = new MemoryStream();
        ProjectIO.Save(p, stream, null);
        stream.Position = 0;

        var q = ProjectIO.Load(stream, null);

        var loaded = Assert.Single(q.Layers, l => l.IsModel);
        Assert.Equal(CelSize, loaded.PartSize);
        Assert.Equal(p.Layers[p.IndexOf(layer)].Model!.Source.Hash, loaded.Model!.Source.Hash);
        Assert.Equal(ModelTransform.Identity, q.GetModelTransform(loaded, 0));
        Assert.Equal(expected, q.GetModelTransform(loaded, 1));
        Assert.Equal(new Vector3(0.25f, -0.5f, 0), loaded.Model.Pivot);
        Assert.Equal(Pixels(p, layer, 1), Pixels(q, loaded, 1));
        // 담은 모델로 다시 그려도 같은 그림
        Assert.Equal(Pixels(p, layer, 1), loaded.Model.RenderFrame(expected, CelSize).Pixels);
    }

    [Fact]
    public void Background_save_snapshot_keeps_the_model_and_transforms()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        p.SetModelTransform(layer, 1, Turned);
        var file = tmp.File("a.chickxel");

        var job = ProjectIO.BeginSave(p, null, file, snapshot: true);
        job.Run();
        job.Finish();
        var q = ProjectIO.Load(file, null);

        var loaded = Assert.Single(q.Layers, l => l.IsModel);
        Assert.Equal(Turned, q.GetModelTransform(loaded, 1));
    }

    [Fact]
    public void No_light_draws_flat_material_color_and_survives_save()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        p.SetModelLightMode(layer, ModelLightMode.None);

        // 빛이 없으면 보이는 면이 모두 같은 색(명암 없음)
        var colors = Pixels(p, layer, 0).Where(c => c.A == 255).Distinct().ToList();
        Assert.Single(colors);
        var back = ModelObjectCodec.FromBytes(ModelObjectCodec.ToBytes(layer.Model!));
        Assert.Equal(ModelLightMode.None, back.Render.LightMode);
    }

    [Fact]
    public void Global_light_is_shared_by_every_layer_that_uses_it()
    {
        using var tmp = new TempDir();
        var (p, first) = ProjectWithBox(BoxModel(tmp));
        var second = p.AddModelLayer(BoxModel(tmp), CelSize);
        p.SetModelLightMode(first, ModelLightMode.Global);
        var firstLight = first.Model!.Render;
        p.SetModelObject(second, second.Model! with { Render = second.Model.Render with { LightYaw = 70, Ambient = 0.1f } }, CelSize);

        // 공통 빛으로 바꾸면 이미 있는 공통 빛을 받는다
        p.SetModelLightMode(second, ModelLightMode.Global);
        Assert.Equal(firstLight.LightYaw, second.Model!.Render.LightYaw);
        Assert.Equal(firstLight.Ambient, second.Model.Render.Ambient);

        // 한 레이어의 빛을 바꾸면 공통 빛을 쓰는 다른 레이어도 같이 바뀌고, 실행취소 한 번에 둘 다 돌아온다
        p.SetModelObject(first, first.Model with { Render = first.Model.Render with { LightYaw = 10 } }, CelSize);
        Assert.Equal(10, second.Model!.Render.LightYaw);
        Assert.Equal(Pixels(p, first, 0), Pixels(p, second, 0));
        p.Undo();
        Assert.Equal(firstLight.LightYaw, first.Model!.Render.LightYaw);
        Assert.Equal(firstLight.LightYaw, second.Model!.Render.LightYaw);
    }

    [Fact]
    public void Pasting_copied_frames_keeps_the_3d_object_hidden_and_its_transform()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp), frames: 3);
        p.SetModelTransform(layer, 1, Turned);
        p.EraseCels([(p.IndexOf(layer), 1)]);
        var clip = p.CopyFrames([1]);

        // 붙일 자리의 이웃 프레임(2)은 보이고 변형이 없다 — 복사한 프레임처럼 안 보이고 돌린 그대로여야 한다
        p.PasteFrames("프레임 붙이기", clip, 3);

        Assert.Equal(4, p.Frames.Count);
        Assert.Null(p.GetCel(layer, p.Frames[3]));
        Assert.Equal(Turned, p.GetModelTransform(layer, 3));
        p.Undo();
        Assert.Equal(3, p.Frames.Count);
        Assert.Null(p.GetCel(layer, p.Frames[1]));
    }

    /// <summary>공통 빛을 쓰고 빛이 기본과 다른 3D 레이어 하나짜리 문서.</summary>
    private static (SpriteProject Project, Layer Layer) ProjectWithOtherGlobalLight(TempDir tmp)
    {
        var (q, layer) = ProjectWithBox(BoxModel(tmp));
        q.SetModelLightMode(layer, ModelLightMode.Global);
        q.SetModelObject(layer, layer.Model! with { Render = layer.Model.Render with { LightYaw = 70, Ambient = 0.1f } }, CelSize);
        return (q, layer);
    }

    [Fact]
    public void Merging_documents_makes_global_light_layers_share_one_light()
    {
        using var tmp = new TempDir();
        var (p, mine) = ProjectWithBox(BoxModel(tmp));
        p.SetModelLightMode(mine, ModelLightMode.Global);
        var (q, _) = ProjectWithOtherGlobalLight(tmp);

        var merged = ProjectMerge.Merge([new MergeSource("a", p), new MergeSource("b", q)], new MergeOptions(MergeMode.Layers, 48, 48, Anchor.TopLeft, "x"));

        var models = merged.Layers.Where(l => l.IsModel).ToList();
        Assert.Equal(2, models.Count);
        Assert.Equal(models[0].Model!.Render.LightYaw, models[1].Model!.Render.LightYaw);
        Assert.Equal(Pixels(merged, models[0], 0), Pixels(merged, models[1], 0));
    }

    [Fact]
    public void Moving_the_pivot_keeps_the_object_in_place_and_turns_around_the_new_pivot()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        var stretched = new ModelTransform(new Vector3(0.2f, 0, 0), new Vector3(10, 45, -20), new Vector3(1.5f, 0.75f, 1));
        p.SetModelTransform(layer, 1, stretched);
        var corner = new Vector3(1, 1, 1);
        var before = Vector3.Transform(corner, stretched.Matrix(layer.Model!.PivotPoint));
        var picture = Pixels(p, layer, 1);

        p.SetModelPivot(layer, new Vector3(1, 0, 0));

        var moved = p.GetModelTransform(layer, 1);
        var after = Vector3.Transform(corner, moved.Matrix(layer.Model!.PivotPoint));
        Assert.True(Vector3.Distance(before, after) < 1e-4f);
        Assert.Equal(picture, Pixels(p, layer, 1));
        // 변형 없는 프레임은 그대로(중심만 바뀜)
        Assert.Equal(ModelTransform.Identity, p.GetModelTransform(layer, 0));
        // 새 중심은 돌려도 제자리(그릴 때 픽셀에 맞추는 반 픽셀 안)
        var pivotAt = layer.Model.ProjectPivot(moved, CelSize);
        Assert.True(Vector2.Distance(pivotAt, layer.Model.ProjectPivot(moved.WithOrientation(Quaternion.CreateFromYawPitchRoll(1, 0.3f, 0)), CelSize)) < 1);
        Assert.Equal(new Vector3(1, 0, 0), layer.Model.Pivot);

        p.Undo();
        Assert.Equal(Vector3.Zero, layer.Model!.Pivot);
        Assert.Equal(stretched, p.GetModelTransform(layer, 1));
    }

    [Fact]
    public void Expanding_the_render_area_keeps_the_object_at_the_same_pixels()
    {
        using var tmp = new TempDir();
        var model = BoxModel(tmp) with { Render = new ModelRenderSettings { Zoom = 0.8f, PanX = 0.1f, OutlineOuter = true } };
        var picture = model.RenderFrame(Turned, CelSize);
        var area = new Rectangle(-7, -20, CelSize.Width + 30, CelSize.Height + 25);

        var wide = model.Expand(CelSize, area).RenderFrame(Turned, area.Size);

        Assert.Equal(picture.Pixels.ToArray(), wide.Crop(new Rectangle(7, 20, CelSize.Width, CelSize.Height)).Pixels.ToArray());
    }

    [Fact]
    public void Moving_the_object_out_of_the_layer_grows_the_layer_instead_of_cutting_it()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        var model = layer.Model!;
        var offset = layer.PartOffset;
        var still = Pixels(p, layer, 0);
        var aside = ModelTransform.Identity with { Position = new Vector3(1.5f, 0, 0) };
        var whole = model.RenderOverflow(aside, CelSize).Image;
        int opaque = whole.Pixels.ToArray().Count(c => c.A > 0);

        p.SetModelTransformsFitted(layer, [(1, aside)], 1);

        Assert.True(layer.PartSize.Width > CelSize.Width);
        Assert.Equal(offset, layer.PartOffset);
        Assert.Equal(opaque, Pixels(p, layer, 1).Count(c => c.A > 0));
        // 다른 프레임은 같은 자리·같은 모습(넓힌 만큼 빈자리만 생김)
        Assert.Equal(still, p.GetCel(layer, p.Frames[0])!.Crop(new Rectangle(Point.Empty, CelSize)).Pixels.ToArray());

        p.Undo();
        Assert.Equal(CelSize, layer.PartSize);
        Assert.Equal(still, Pixels(p, layer, 0));
    }

    [Fact]
    public void A_scene_made_in_the_app_is_stored_as_glb_and_draws_the_same_shape()
    {
        var front = new PixelImage(6, 6);
        for (int y = 1; y < 5; y++)
            for (int x = 1; x < 5; x++) front.Set(x, y, new Color32(200, 60, 60));
        var scene = new PixelModel(front, 4).Build().Scene("box");
        var direct = ModelObject.Create(ModelSource.FromPixelModel(new PixelModel(front, 4), "box"), new ModelRenderSettings());

        var source = ModelSource.FromScene(scene, "box");
        var model = ModelObject.Create(source, new ModelRenderSettings());

        Assert.Equal(ModelSourceKind.File, source.Kind);
        Assert.True(source.Files.ContainsKey(source.MainFile));
        // 담은 GLB를 다시 읽어 그려도 같은 자리에 같은 수의 칸이 칠해짐
        var a = model.RenderFrame(ModelTransform.Identity, CelSize).Pixels.ToArray().Select(c => c.A > 0).ToArray();
        var b = direct.RenderFrame(ModelTransform.Identity, CelSize).Pixels.ToArray().Select(c => c.A > 0).ToArray();
        Assert.Contains(true, a);
        Assert.Equal(b, a);
        // 프로젝트에 담았다 읽어도 같은 원본
        var back = ModelObjectCodec.FromBytes(ModelObjectCodec.ToBytes(model));
        Assert.Equal(source.Hash, back.Source.Hash);
    }

    [Theory]
    [InlineData(3.4f, -2.2f)]
    [InlineData(2.6f, 1.5f)]
    [InlineData(-1.45f, 0.3f)]
    public void Moving_by_a_fraction_of_a_pixel_only_shifts_the_picture_by_whole_pixels(float px, float py)
    {
        using var tmp = new TempDir();
        var model = BoxModel(tmp) with { Render = new ModelRenderSettings { Yaw = 30, Pitch = 20, Zoom = 0.6f } };
        var size = new Size(40, 40);
        var (right, up, back, ppu) = model.ScreenAxes(size);
        var still = model.RenderFrame(ModelTransform.Identity, size);
        // 화면으로 (px, py)픽셀 + 앞뒤로 조금 옮김 — 그림은 반올림한 온 픽셀만큼만 밀리고 모양은 같음
        var moved = model.RenderFrame(ModelTransform.Identity with { Position = (right * px + up * -py) / ppu + back * 0.3f }, size);
        int sx = (int)MathF.Round(px), sy = (int)MathF.Round(py);
        Assert.Contains(still.Pixels.ToArray(), c => c.A > 0);
        for (int y = 0; y < size.Height; y++)
            for (int x = 0; x < size.Width; x++)
            {
                int tx = x + sx, ty = y + sy;
                if ((uint)tx >= (uint)size.Width || (uint)ty >= (uint)size.Height) continue;
                Assert.Equal(still.Get(x, y), moved.Get(tx, ty));
            }
    }

    [Fact]
    public void Undo_history_file_restores_model_layer_states()
    {
        using var tmp = new TempDir();
        var file = tmp.File("a.chickxel");
        var dir = tmp.File("history");
        var (p, layer) = ProjectWithBox(BoxModel(tmp));
        p.SetModelTransform(layer, 1, Turned);
        ProjectIO.Save(p, file, null);
        UndoHistoryIO.Write(UndoHistoryIO.Capture(p, 1000)!, dir);

        var q = ProjectIO.Load(file, null);
        UndoHistoryIO.Read(q, dir);
        var loaded = Assert.Single(q.Layers, l => l.IsModel);

        q.Undo();
        Assert.Equal(ModelTransform.Identity, q.GetModelTransform(loaded, 1));
        q.Undo();
        Assert.DoesNotContain(q.Layers, l => l.IsModel);
        q.Redo();
        Assert.True(Assert.Single(q.Layers, l => l.IsModel).Model!.Source.Files.ContainsKey("box.bin"));
    }

    [Fact]
    public void ResizingTheLayerCanvas_KeepsTheObjectSize_LikeAPixelLayer()
    {
        using var tmp = new TempDir();
        var (p, layer) = ProjectWithBox(BoxModel(tmp), frames: 1);
        p.SetModelTransform(layer, 0, Turned);
        var before = p.GetCel(layer, p.Frames[0])!;
        var bounds = before.GetOpaqueBounds();
        var at = layer.PartOffset;

        // 여백만 넓힘(Ctrl+Alt+C 우클릭 끌기): 오브젝트는 제 픽셀 크기·화면 제자리, 다시 그려도 그대로
        p.ResizePartScaled(p.IndexOf(layer), new Rectangle(-10, -6, 60, 50), new Rectangle(10, 6, 32, 32));
        Assert.Equal(new Size(60, 50), layer.PartSize);
        Assert.Equal(new Point(at.X - 10, at.Y - 6), layer.PartOffset);
        void SameAsBefore()
        {
            var cel = p.GetCel(layer, p.Frames[0])!;
            for (int y = 0; y < before.Height; y++)
                for (int x = 0; x < before.Width; x++)
                    Assert.Equal(before[x, y], cel[x + 10, y + 6]);
        }
        SameAsBefore();
        p.SetModelTransform(layer, 0, Turned with { Position = new Vector3(0, 0, 0.001f) });
        Assert.Equal(new Size(bounds.Width, bounds.Height), p.GetCel(layer, p.Frames[0])!.GetOpaqueBounds().Size);

        // 문서 캔버스만 넓힘: 그대로
        p.ResizeCanvas(96, 96, Anchor.Center);
        Assert.Equal(new Size(60, 50), layer.PartSize);
        Assert.Equal(new Size(bounds.Width, bounds.Height), p.GetCel(layer, p.Frames[0])!.GetOpaqueBounds().Size);

        // 그림까지 2배로 늘림: 오브젝트도 2배(픽셀 몇 개 차이까지)
        p.ResizeCanvasAndScale(192, 192, new Rectangle(0, 0, 192, 192));
        var grown = p.GetCel(layer, p.Frames[0])!.GetOpaqueBounds();
        Assert.InRange(grown.Width, bounds.Width * 2 - 3, bounds.Width * 2 + 3);
        Assert.InRange(grown.Height, bounds.Height * 2 - 3, bounds.Height * 2 + 3);
    }
}
