using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Xunit;

namespace Chickxel.Core.Tests;

public class GltfWriterTests
{
    [Fact]
    public void Pixel_model_glb_reads_back_with_same_triangles_positions_and_vertex_colors()
    {
        var front = new PixelImage(3, 2);
        for (int y = 0; y < 2; y++)
            for (int x = 0; x < 3; x++)
                front.Set(x, y, new Color32(200, 40, 40));
        var scene = new PixelModel(front, 2).Build().Scene("box");
        var expected = scene.Meshes[0].Primitives[0];

        using var glb = new MemoryStream();
        GltfWriter.Write(scene, glb);
        var read = GltfReader.Read(glb.ToArray(), null, "box");

        var p = Assert.Single(Assert.Single(read.Meshes).Primitives);
        Assert.Equal(expected.Indices, p.Indices);
        Assert.Equal(expected.Positions, p.Positions);
        Assert.Equal(expected.Colors, p.Colors);
        Assert.Equal(Vector4.One, read.Materials[p.Material].BaseColor);
        Assert.Equal("box", Assert.Single(read.Nodes).Name);
    }
}
