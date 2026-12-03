using System.Drawing;
using System.Numerics;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Tests;

public class Model3DLayerTests
{
    private static readonly Size CelSize = new(32, 32);
    private static readonly ModelTransform Turned = new(Vector3.Zero, new Vector3(0, 45, 0), 1);

    /// <summary>바깥 .bin을 쓰는 glTF 상자(한 변 2, 가운데 원점)를 <paramref name="folder"/>에 쓰고 .gltf 경로를 돌려준다.</summary>
    private static string WriteBox(string folder)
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

    private static ModelObject BoxModel(TempDir tmp) => ModelObject.Create(ModelSource.FromFile(WriteBox(tmp.File("box"))), new ModelRenderSettings());

    private static (SpriteProject Project, Layer Layer) ProjectWithBox(ModelObject model, int frames = 2)
    {
        var p = new SpriteProject(48, 48);
        while (p.Frames.Count < frames) p.AddFrame();
        var layer = p.AddModelLayer(model, CelSize);
        return (p, layer);
    }

    private static Color32[] Pixels(SpriteProject p, Layer layer, int frame) => p.GetCel(layer, p.Frames[frame])!.Pixels.ToArray();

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
        var t = new ModelTransform(Vector3.Zero, new Vector3(x, y, z), 1);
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
        p.SetModelTransform(layer, 1, Turned with { Position = new Vector3(0.5f, 0, 0), Scale = 0.75f });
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
        Assert.Equal(Pixels(p, layer, 1), Pixels(q, loaded, 1));
        // 담은 모델로 다시 그려도 같은 그림
        Assert.Equal(Pixels(p, layer, 1), loaded.Model.RenderFrame(expected, CelSize).Pixels);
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
}
