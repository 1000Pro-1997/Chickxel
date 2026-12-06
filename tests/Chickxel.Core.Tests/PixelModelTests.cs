using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Xunit;

namespace Chickxel.Core.Tests;

public class PixelModelTests
{
    private static readonly Color32 Red = new(200, 40, 40), Blue = new(40, 40, 200), Green = new(40, 200, 40);

    /// <summary>문자 그림 → 정면('#' = 빨강).</summary>
    private static PixelImage Front(params string[] rows)
    {
        var img = new PixelImage(rows[0].Length, rows.Length);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] == '#') img.Set(x, y, Red);
        return img;
    }

    /// <summary>n 모양 아치: 맨 위 두 줄은 다리, 아래 세 줄은 두 다리.</summary>
    private static PixelImage Arch() => Front(
        "######",
        "######",
        "##..##",
        "##..##",
        "##..##");

    private static void FillFace(PixelModelFace face, int depthFrom, int depthTo, Color32 color)
    {
        for (int line = 0; line < face.Covers.Length; line++)
        {
            if (!face.Covers[line]) continue;
            for (int z = depthFrom; z <= depthTo; z++)
            {
                var (x, y) = face.CanvasPoint(line, z);
                face.Canvas.Set(x, y, color);
            }
        }
    }

    [Fact]
    public void Rendering_the_built_scene_in_the_cell_box_matches_the_editor_preview()
    {
        // '3D로 그리기': 3D 모델 가져오기가 만든 장면을 칸 상자 범위로 그리면 만들기 미리보기(덩어리 메시)와 픽셀 하나까지 같다.
        // 그림이 캔버스를 다 채우지 않아 덩어리 범위가 칸 상자보다 작다(그 범위로 맞추면 더 크게·다른 자리에 그려짐)
        var model = new PixelModel(Front(
            "........",
            ".######.",
            ".##..##.",
            ".##..##.",
            "........"), 4);
        var solid = model.Build();
        var box = new ModelBounds(new System.Numerics.Vector3(-model.Width / 2f, -model.Height / 2f, -model.Depth / 2f),
            new System.Numerics.Vector3(model.Width / 2f, model.Height / 2f, model.Depth / 2f));
        var look = new ModelRenderSettings
        {
            Width = 48, Height = 48, Yaw = 21.5f, Pitch = 5.5f, LightYaw = 0, LightPitch = 63, Ambient = 0.5f, LightStrength = 0.7f,
            Supersample = 1, OutlineOuter = true,
        };
        var preview = ModelRenderer.Render(solid.Mesh(), look, box);
        var rendered = ModelFrames.Render(solid.Scene("arch"), look, new ModelFrameOptions(), fit: box).Images[0];
        Assert.Equal(preview.Pixels, rendered.Pixels);
        Assert.NotEqual(preview.Pixels, ModelFrames.Render(solid.Scene("arch"), look, new ModelFrameOptions()).Images[0].Pixels);
    }

    [Fact]
    public void Arch_has_two_faces_from_each_side_and_one_from_the_top()
    {
        var model = new PixelModel(Arch(), 4);
        var left = model.FacesOf(PixelModelSide.Left).ToList();
        var right = model.FacesOf(PixelModelSide.Right).ToList();
        Assert.Equal(2, left.Count);
        Assert.Equal(2, right.Count);
        Assert.Single(model.FacesOf(PixelModelSide.Top));
        // 바깥 면은 모든 줄, 안쪽 면(다른 다리)은 다리 줄만
        Assert.Equal(0, left[0].Layer);
        Assert.Equal(5, left[0].LineCount);
        Assert.Equal(1, left[1].Layer);
        Assert.Equal((2, 4), (left[1].First, left[1].Last));
        Assert.Equal([(4, 2), (4, 3), (4, 4)], model.EdgeCells(left[1]));
    }

    [Fact]
    public void Undrawn_views_extrude_straight_through_the_whole_depth()
    {
        var model = new PixelModel(Arch(), 3);
        var solid = model.Build();
        Assert.Equal(24 * 3, solid.Count);
        Assert.False(solid.Filled(2, 3, 1));
    }

    [Fact]
    public void Omitted_faces_follow_a_face_drawn_on_the_same_rows()
    {
        var model = new PixelModel(Arch(), 6);
        var outerLeft = model.FacesOf(PixelModelSide.Left).First();
        FillFace(outerLeft, 1, 2, Blue);
        var solid = model.Build();
        // 그린 다리와 생략한 오른쪽 다리 모두 깊이 1~2만
        foreach (int x in new[] { 0, 5 })
        {
            Assert.False(solid.Filled(x, 4, 0));
            Assert.True(solid.Filled(x, 4, 1));
            Assert.True(solid.Filled(x, 4, 2));
            Assert.False(solid.Filled(x, 4, 3));
        }
        // 오른쪽 바깥 면 색도 그린 왼쪽 면을 따름, 정면은 정면 색
        Assert.Equal(Blue, solid.FaceColor(5, 4, 1, 1));
        Assert.Equal(Red, solid.FaceColor(5, 4, 1, 4));
        // 위에서 본 모습도 깎인 깊이만
        var top = model.FacesOf(PixelModelSide.Top).Single();
        var view = model.View(solid, top);
        var (fx, fy) = top.CanvasPoint(0, 0);
        Assert.Equal(0, view.Get(fx, fy).A);
        (fx, fy) = top.CanvasPoint(0, 1);
        Assert.Equal(Red, view.Get(fx, fy));
    }

    [Fact]
    public void Max_thickness_limits_omitted_faces_to_the_middle_of_the_depth()
    {
        var model = new PixelModel(Front("##", "##"), 8) { AutoDepth = 2 };
        var solid = model.Build();
        Assert.Equal(4 * 2, solid.Count);
        Assert.True(solid.Filled(0, 0, 3));
        Assert.True(solid.Filled(0, 0, 4));
        Assert.False(solid.Filled(0, 0, 2));
        // 그린 옆면은 한도와 상관없음
        FillFace(model.FacesOf(PixelModelSide.Left).Single(), 0, 6, Blue);
        Assert.Equal(4 * 7, model.Build().Count);
    }

    [Fact]
    public void Pick_finds_the_cell_a_canvas_cell_points_at()
    {
        var model = new PixelModel(Arch(), 4);
        var solid = model.Build();
        // 정면: 가장 앞 칸, 빈 칸은 없음
        Assert.Equal((1, 0, 0), model.Pick(solid, null, 1, 0));
        Assert.Null(model.Pick(solid, null, 2, 3));
        // 왼쪽 안쪽 면(오른쪽 다리의 안쪽): 그 줄·깊이에서 왼쪽에서 처음 닿는 칸
        var inner = model.FacesOf(PixelModelSide.Left).ElementAt(1);
        var (cx, cy) = inner.CanvasPoint(3, 2);
        Assert.Equal((4, 3, 2), model.Pick(solid, inner, cx, cy));
        // 이 면이 지나지 않는 줄
        (cx, cy) = inner.CanvasPoint(0, 2);
        Assert.Null(model.Pick(solid, inner, cx, cy));
    }

    [Fact]
    public void Linked_cells_follow_the_same_row_and_depth_onto_the_chosen_faces()
    {
        var model = new PixelModel(Arch(), 4);
        var solid = model.Build();
        int Index(PixelModelFace f) => model.Faces.ToList().IndexOf(f);
        var left = model.FacesOf(PixelModelSide.Left).First();
        var right = model.FacesOf(PixelModelSide.Right).First();
        var top = model.FacesOf(PixelModelSide.Top).First();
        var back = model.FacesOf(PixelModelSide.Back).First();
        // 옆면: 정면 모서리 칸 (0, 0) → 3D 칸 (0, 0, 0)은 왼쪽·위에서도 보임(모서리를 돌아 이어짐), 오른쪽·뒤에서는 안 보임
        var sides = model.LinkedCells(solid, null, 0, 0, PixelModelPaintLink.Sides).ToList();
        Assert.Contains((Index(left), left.CanvasPoint(0, 0).X, left.CanvasPoint(0, 0).Y), sides);
        Assert.Contains((Index(top), top.CanvasPoint(0, 0).X, top.CanvasPoint(0, 0).Y), sides);
        Assert.DoesNotContain(sides, c => c.Face == Index(right) || c.Face == Index(back));
        // 둘레가 다 막힌 칸 (1, 1)은 정면에서만 보이므로 옆면은 없음
        Assert.Empty(model.LinkedCells(solid, null, 1, 1, PixelModelPaintLink.Sides));
        // 반대면: 같은 줄을 뒤로 — 뒷면 (가로줄 0, 정면 x 0)
        var opposite = Assert.Single(model.LinkedCells(solid, null, 0, 0, PixelModelPaintLink.Opposite));
        Assert.Equal((Index(back), back.CanvasPoint(0, 0).X, back.CanvasPoint(0, 0).Y), opposite);
        Assert.Empty(model.LinkedCells(solid, null, 0, 0, PixelModelPaintLink.Visible));
        // 모든 면: 막힌 칸이어도 그 칸을 지나는 줄이 닿는 면 — 가로줄 1의 왼쪽·오른쪽, 세로줄 1의 위, 뒤
        var through = model.LinkedCells(solid, null, 1, 1, PixelModelPaintLink.All).ToList();
        Assert.Contains((Index(left), left.CanvasPoint(1, 0).X, left.CanvasPoint(1, 0).Y), through);
        Assert.Contains((Index(right), right.CanvasPoint(1, 0).X, right.CanvasPoint(1, 0).Y), through);
        Assert.Contains((Index(top), top.CanvasPoint(1, 0).X, top.CanvasPoint(1, 0).Y), through);
        Assert.Contains(through, c => c.Face == Index(back));
        // 왼쪽 면에서 칠하면 반대면은 오른쪽(같은 줄·깊이), 옆면에는 정면의 그 칸
        var (lx, ly) = left.CanvasPoint(0, 0);
        Assert.Equal((Index(right), right.CanvasPoint(0, 0).X, right.CanvasPoint(0, 0).Y), Assert.Single(model.LinkedCells(solid, left, lx, ly, PixelModelPaintLink.Opposite)));
        Assert.Contains((-1, 0, 0), model.LinkedCells(solid, left, lx, ly, PixelModelPaintLink.Sides));
        // 모든 면: 아치 다리 사이의 숨은 왼쪽 면(줄 3)까지 — 오른쪽 다리 바닥 칸 (4, 3)에서
        var hidden = model.FacesOf(PixelModelSide.Left).ElementAt(1);
        var all = model.LinkedCells(solid, null, 4, 3, PixelModelPaintLink.All).ToList();
        Assert.Contains(all, c => c.Face == Index(hidden));
        Assert.Contains(all, c => c.Face == Index(model.FacesOf(PixelModelSide.Left).First()));
    }

    [Fact]
    public void Block_mesh_merges_flat_same_colored_faces_without_cracks()
    {
        // 칸마다 색이 조금씩 다른 정면(가운데 구멍) — 같은 색이 이어진 평면만 합쳐짐
        var front = new PixelImage(10, 8);
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 10; x++)
                if (!(x is >= 4 and <= 5 && y is >= 3 and <= 5)) front.Set(x, y, x < 5 ? Red : y < 4 ? Blue : Green);
        var model = new PixelModel(front, 5);
        var solid = model.Build();
        var mesh = solid.Mesh();
        var body = mesh.Primitives[0];

        // 칸 면마다 네모 하나였던 때보다 꼭짓점이 훨씬 적음
        int faces = 0;
        for (int z = 0; z < solid.Depth; z++)
            for (int y = 0; y < solid.Height; y++)
                for (int x = 0; x < solid.Width; x++)
                    if (solid.Filled(x, y, z))
                        foreach (var (dx, dy, dz) in new[] { (-1, 0, 0), (1, 0, 0), (0, -1, 0), (0, 1, 0), (0, 0, -1), (0, 0, 1) })
                            if (!solid.Filled(x + dx, y + dy, z + dz)) faces++;
        Assert.True(body.Positions.Length * 4 < faces * 4 / 2, $"{body.Positions.Length} vs {faces * 4}");

        // 틈 없음: 모든 변(자리 둘)이 정확히 두 삼각형에 — 한 번은 이쪽, 한 번은 저쪽 방향으로
        var edges = new Dictionary<(System.Numerics.Vector3, System.Numerics.Vector3), int>();
        var idx = body.Indices;
        for (int t = 0; t < idx.Length; t += 3)
            for (int e = 0; e < 3; e++)
            {
                var a = body.Positions[idx[t + e]];
                var b = body.Positions[idx[t + (e + 1) % 3]];
                edges[(a, b)] = edges.GetValueOrDefault((a, b)) + 1;
            }
        Assert.All(edges, kv => Assert.Equal(1, edges.GetValueOrDefault((kv.Key.Item2, kv.Key.Item1))));

        // 바깥을 보게 감김: 삼각형 넓이 방향 = 꼭짓점 법선
        for (int t = 0; t < idx.Length; t += 3)
        {
            var n = System.Numerics.Vector3.Cross(body.Positions[idx[t + 1]] - body.Positions[idx[t]], body.Positions[idx[t + 2]] - body.Positions[idx[t]]);
            Assert.True(System.Numerics.Vector3.Dot(n, body.Normals[idx[t]]) > 0);
        }
    }

    [Fact]
    public void A_stepped_ring_outline_has_one_canvas_per_layer_on_each_side()
    {
        // 1px 원 테두리: 줄마다 바깥 칸이 계단처럼 옮겨 가 위아래 줄 덩어리가 겹치지 않아도 왼쪽에서 한꺼번에 보인다
        var ring = Front(
            "..###..",
            ".#...#.",
            "#.....#",
            "#.....#",
            ".#...#.",
            "..###..");
        var model = new PixelModel(ring, 4);
        var left = model.FacesOf(PixelModelSide.Left).ToList();
        Assert.Equal(2, left.Count);
        Assert.Equal(6, left[0].LineCount);
        Assert.Equal((1, 4), (left[1].First, left[1].Last));
        Assert.Equal(2, model.FacesOf(PixelModelSide.Top).Count());
    }

    [Fact]
    public void Drawn_side_and_top_both_carve_the_solid()
    {
        var model = new PixelModel(Front("####", "####"), 4);
        FillFace(model.FacesOf(PixelModelSide.Left).Single(), 0, 1, Blue);
        var top = model.FacesOf(PixelModelSide.Top).Single();
        // 윗면은 왼쪽 두 세로줄만 깊이 0~3, 나머지는 깊이 0
        for (int x = 0; x < 4; x++)
            for (int z = 0; z <= (x < 2 ? 3 : 0); z++)
            {
                var (cx, cy) = top.CanvasPoint(x, z);
                top.Canvas.Set(cx, cy, Green);
            }
        var solid = model.Build();
        Assert.True(solid.Filled(0, 0, 1));
        Assert.False(solid.Filled(0, 0, 2));
        Assert.False(solid.Filled(3, 0, 1));
        Assert.Equal(Green, solid.FaceColor(0, 0, 0, 2));
    }

    [Fact]
    public void Round_fronts_become_round_and_square_fronts_stay_straight()
    {
        var disc = new PixelImage(9, 9);
        for (int y = 0; y < 9; y++)
            for (int x = 0; x < 9; x++)
                if ((x - 4) * (x - 4) + (y - 4) * (y - 4) <= 20) disc.Set(x, y, Red);
        var model = new PixelModel(disc, 9) { Shape = PixelModelShape.Auto };
        Assert.True(model.IsRoundAt(4, 4));
        var solid = model.Build();
        // 가운데 줄 가운데는 앞에서 뒤까지, 가장자리 칸은 가운데 깊이만
        Assert.True(solid.Filled(4, 4, 0));
        Assert.True(solid.Filled(4, 4, 8));
        Assert.False(solid.Filled(0, 4, 0));
        Assert.True(solid.Filled(0, 4, 4));

        var square = new PixelModel(Front("#####", "#####", "#####", "#####", "#####"), 5);
        Assert.False(square.IsRoundAt(2, 2));
        Assert.Equal(125, square.Build().Count);
        square.Shape = PixelModelShape.Round;
        Assert.True(square.Build().Count < 125);
    }

    [Fact]
    public void Editing_the_front_keeps_drawings_on_the_matching_face()
    {
        var model = new PixelModel(Arch(), 4);
        var inner = model.FacesOf(PixelModelSide.Left).ElementAt(1);
        FillFace(inner, 0, 0, Blue);
        // 오른쪽 다리를 한 줄 늘려도(그림 크기 그대로) 안쪽 면 그림은 남음
        model.Front.Set(3, 2, Red);
        model.FrontChanged();
        var moved = model.FacesOf(PixelModelSide.Left).ElementAt(1);
        Assert.True(moved.IsDrawn);
        Assert.Equal(Blue, moved.At(2, 0));
    }

    [Fact]
    public void Depth_change_keeps_depth_positions_from_the_front()
    {
        var model = new PixelModel(Front("##", "##"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        FillFace(left, 0, 0, Blue);
        model.SetDepth(6);
        left = model.FacesOf(PixelModelSide.Left).Single();
        Assert.Equal(6, left.Canvas.Width);
        Assert.Equal(Blue, left.At(0, 0));
        Assert.Equal(0, left.At(0, 1).A);
    }

    [Fact]
    public void Mesh_has_only_exposed_faces()
    {
        var model = new PixelModel(Front("##"), 1);
        var mesh = model.Build().Mesh();
        // 칸 두 개가 맞붙은 같은 색 상자: 같은 평면의 칸 면은 하나로 합쳐 겉면 6개 × 삼각형 2개, 꼭짓점은 면마다 넷
        Assert.Equal(12, mesh.TriangleCount);
        Assert.Equal(24, mesh.Primitives[0].Positions.Length);
        var scene = model.Build().Scene("test");
        Assert.Equal(36, scene.Meshes[0].Primitives[0].Indices.Length);
    }

    [Fact]
    public void File_round_trip_keeps_front_depth_shape_and_drawn_faces()
    {
        var model = new PixelModel(Arch(), 5) { Shape = PixelModelShape.Round, AutoDepth = 3 };
        FillFace(model.FacesOf(PixelModelSide.Right).First(), 1, 3, Green);
        model.FacesOf(PixelModelSide.Right).First().Reach = 2;
        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            var loaded = PixelModelFile.Load(path);
            Assert.True(loaded.Front.ContentEquals(model.Front));
            Assert.Equal(5, loaded.Depth);
            Assert.Equal(PixelModelShape.Round, loaded.Shape);
            Assert.Equal(3, loaded.AutoDepth);
            Assert.True(loaded.FacesOf(PixelModelSide.Right).First().Canvas.ContentEquals(model.FacesOf(PixelModelSide.Right).First().Canvas));
            Assert.Equal(2, loaded.FacesOf(PixelModelSide.Right).First().Reach);
            Assert.False(loaded.FacesOf(PixelModelSide.Left).First().IsDrawn);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Primitives_add_cells_outside_the_drawing_in_their_own_color()
    {
        // 빈 정면(8×8, 깊이 8)에 구 하나: 가운데 칸은 차고 상자 모서리는 비고, 면 색은 도형 색
        var model = new PixelModel(new PixelImage(8, 8), 8);
        model.Primitives.Add(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Sphere, Width = 8, Height = 8, Thickness = 8, Color = Blue });
        var solid = model.Build();
        Assert.True(solid.Occupied(4, 4, 4));
        Assert.False(solid.Occupied(0, 0, 0));
        Assert.False(solid.Filled(4, 4, 4));
        Assert.Equal(Blue, solid.FaceColor(4, 0, 4, 2));
        // 구 부피 ≈ π/6 × 8³ ≈ 268
        Assert.InRange(solid.Count, 230, 300);
        // 매끈한 겉면: 캔버스 덩어리(빈 묶음) 뒤에 도형 묶음 하나, 칸 면(축 방향 법선)이 아닌 비스듬한 법선이 있음
        var mesh = solid.Mesh();
        Assert.Equal(2, mesh.Primitives.Count);
        Assert.Empty(mesh.Primitives[0].Indices);
        Assert.Contains(mesh.Primitives[1].Normals, n => Math.Abs(n.X) > 0.3f && Math.Abs(n.Y) > 0.3f);

        // 위를 향한 반구: 바닥 줄은 가득, 맨 위 줄은 가운데만
        model.Primitives[0] = model.Primitives[0] with { Kind = PixelModelPrimitiveKind.Hemisphere, Direction = PixelModelDirection.Up };
        solid = model.Build();
        Assert.True(solid.Occupied(0, 7, 4) && solid.Occupied(7, 7, 4));
        Assert.False(solid.Occupied(0, 0, 4));
        Assert.True(solid.Occupied(4, 0, 4));

        // 앞을 향한 도넛: 가운데 구멍은 비고 고리는 참
        model.Primitives[0] = model.Primitives[0] with { Kind = PixelModelPrimitiveKind.Torus, Direction = PixelModelDirection.Front, Tube = 40 };
        solid = model.Build();
        Assert.False(solid.Occupied(4, 4, 4));
        Assert.True(solid.Occupied(1, 4, 4));
    }

    [Fact]
    public void Sides_rounding_and_solids_shape_the_cells()
    {
        var model = new PixelModel(new PixelImage(8, 8), 8);
        PixelModelSolid Build(PixelModelPrimitive shape)
        {
            model.Primitives.Clear();
            model.Primitives.Add(shape with { Width = 8, Height = 8, Thickness = 8, Color = Blue });
            return model.Build();
        }

        // 변 4개 각뿔 = 예전 사각뿔: 위를 향하면 바닥 줄 귀퉁이가 참
        var s = Build(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Pyramid, Direction = PixelModelDirection.Up });
        Assert.True(s.Occupied(0, 7, 0) && s.Occupied(7, 7, 7));
        // 삼각뿔: 바닥 삼각형의 가로 변이 뒤쪽이라 바닥 줄 뒤는 차고 앞 귀퉁이는 빔
        s = Build(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Pyramid, Sides = 3, Direction = PixelModelDirection.Up });
        Assert.True(s.Occupied(1, 7, 7));
        Assert.False(s.Occupied(1, 7, 0));

        // 앞을 향한 사각기둥: 둥글기 0이면 앞에서 본 귀퉁이가 차고, 100이면 원이라 귀퉁이는 비고 변 가운데는 참
        s = Build(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Prism, Direction = PixelModelDirection.Front });
        Assert.Equal(8 * 8 * 8, s.Count);
        s = Build(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Prism, Round = 100, Direction = PixelModelDirection.Front });
        Assert.False(s.Occupied(0, 0, 4));
        Assert.True(s.Occupied(0, 4, 4));
        // 둥글기 100인 정육면체 상자 = 구
        s = Build(new PixelModelPrimitive { Round = 100 });
        Assert.False(s.Occupied(0, 0, 0));
        Assert.False(s.Occupied(0, 0, 4));
        Assert.True(s.Occupied(4, 4, 0));

        // 정다면체: 가운데는 차고 상자 귀퉁이는 비며, 면 수마다 모양이 다름
        var counts = new HashSet<int>();
        foreach (int faces in PixelModelPrimitive.SolidFaceCounts)
        {
            s = Build(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Polyhedron, Faces = faces });
            Assert.True(s.Occupied(4, 4, 4));
            Assert.False(s.Occupied(0, 0, 0));
            counts.Add(s.Count);
        }
        Assert.Equal(PixelModelPrimitive.SolidFaceCounts.Length, counts.Count);

        // 앞을 향한 파이프: 가운데 축은 비고 벽은 참
        s = Build(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Pipe, Tube = 50, Direction = PixelModelDirection.Front });
        Assert.False(s.Occupied(4, 4, 4));
        Assert.True(s.Occupied(0, 4, 4));
    }

    [Fact]
    public void New_shape_surfaces_are_closed_and_match_their_cells()
    {
        // 매끈한 겉면의 부피(겉면이 닫혀 있고 바깥을 향해야 맞음)가 칸 수와 비슷함 — 상자는 가로·세로·두께가 모두 다름
        PixelModelPrimitive[] shapes =
        [
            new() { Round = 50 },
            new() { Kind = PixelModelPrimitiveKind.Pyramid, Sides = 3, Direction = PixelModelDirection.Right },
            new() { Kind = PixelModelPrimitiveKind.Pyramid, Sides = 6, Top = 40, Direction = PixelModelDirection.Back },
            new() { Kind = PixelModelPrimitiveKind.Prism, Sides = 5, Direction = PixelModelDirection.Up },
            new() { Kind = PixelModelPrimitiveKind.Prism, Sides = 4, Round = 100, Direction = PixelModelDirection.Front },
            new() { Kind = PixelModelPrimitiveKind.Prism, Sides = 6, Round = 40, Direction = PixelModelDirection.Left },
            new() { Kind = PixelModelPrimitiveKind.Polyhedron, Faces = 4, Direction = PixelModelDirection.Down },
            new() { Kind = PixelModelPrimitiveKind.Polyhedron, Faces = 8 },
            new() { Kind = PixelModelPrimitiveKind.Polyhedron, Faces = 12, Direction = PixelModelDirection.Front },
            new() { Kind = PixelModelPrimitiveKind.Polyhedron, Faces = 20 },
            new() { Kind = PixelModelPrimitiveKind.Capsule, Direction = PixelModelDirection.Up },
            new() { Kind = PixelModelPrimitiveKind.Pipe, Tube = 50, Direction = PixelModelDirection.Front },
        ];
        foreach (var shape in shapes)
        {
            var model = new PixelModel(new PixelImage(24, 30), 16);
            model.Primitives.Add(shape with { X = 2, Y = 1, Width = 20, Height = 28, Z = 1, Thickness = 14, Color = Blue });
            var solid = model.Build();
            var mesh = solid.Mesh().Primitives[1];
            double volume = 0;
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                Vector3 a = mesh.Positions[mesh.Indices[i]], b = mesh.Positions[mesh.Indices[i + 1]], c = mesh.Positions[mesh.Indices[i + 2]];
                volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
            }
            double ratio = volume / solid.Count;
            Assert.True(ratio is > 0.9 and < 1.1, $"{shape.Kind} sides {shape.Sides} faces {shape.Faces}: surface volume {volume:F0}, cells {solid.Count}");
        }
    }

    [Fact]
    public void Primitives_survive_file_round_trip_clone_and_front_resize()
    {
        var model = new PixelModel(Arch(), 5);
        var cone = new PixelModelPrimitive
        {
            Kind = PixelModelPrimitiveKind.Cone, X = 1, Y = 2, Width = 4, Height = 3, Z = 1, Thickness = 3,
            Direction = PixelModelDirection.Left, Top = 25, Tube = 60, Sides = 7, Round = 30, Faces = 12, Color = Green,
        };
        model.Primitives.Add(cone);
        Assert.Equal(cone, model.Clone().Primitives.Single());
        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            Assert.Equal(cone, PixelModelFile.Load(path).Primitives.Single());
        }
        finally
        {
            File.Delete(path);
        }
        // 정면을 오른쪽 아래로 붙여 늘리면(예전 그림이 (2, 2)에 놓임) 도형도 같이 옮김
        model.SetFront(model.Front.ResizeCanvas(8, 7, Anchor.BottomRight), 2, 2);
        Assert.Equal((3, 4), (model.Primitives[0].X, model.Primitives[0].Y));
    }

    [Fact]
    public void Erased_primitive_cell_cuts_a_square_hole_through_the_shape()
    {
        // 8×8×8 구의 가운데 칸 (4, 4)를 뚫음: 그 칸은 앞뒤로 비고, 겉면 조각은 그 칸 안에 하나도 없고, 둘레에 벽이 선다
        var model = new PixelModel(new PixelImage(8, 8), 8);
        var holes = new PixelImage(8, 8);
        holes.Set(4, 4, Color32.Black);
        model.Primitives.Add(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Sphere, Width = 8, Height = 8, Thickness = 8, Color = Blue, Holes = holes });
        var solid = model.Build();
        Assert.All(Enumerable.Range(0, 8), z => Assert.False(solid.Occupied(4, 4, z)));
        Assert.True(solid.Occupied(3, 4, 4));
        var prim = solid.Mesh().Primitives[1];
        // 메시 x·y = 칸 x − 4, 4 − 칸 y: 뚫은 칸 안쪽은 x ∈ (0, 1), y ∈ (−1, 0)
        for (int t = 0; t < prim.Indices.Length; t += 3)
        {
            var c = (prim.Positions[prim.Indices[t]] + prim.Positions[prim.Indices[t + 1]] + prim.Positions[prim.Indices[t + 2]]) / 3;
            Assert.False(c.X > 0.01f && c.X < 0.99f && c.Y < -0.01f && c.Y > -0.99f);
        }
        Assert.Contains(prim.Normals, n => n == System.Numerics.Vector3.UnitX);

        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            Assert.True(PixelModelFile.Load(path).Primitives.Single().HoleAt(4, 4));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Painted_primitive_colors_its_cells_and_surface_texture_and_survives_the_file()
    {
        // 4×4 상자 도형의 왼쪽 위 칸만 초록으로 칠함: 그 칸은 초록, 나머지는 도형 색, 겉면은 칠한 그림을 입힌 묶음
        var model = new PixelModel(new PixelImage(6, 6), 4);
        var paint = new PixelImage(4, 4);
        paint.Set(0, 0, Green);
        model.Primitives.Add(new PixelModelPrimitive { X = 1, Y = 1, Width = 4, Height = 4, Thickness = 4, Color = Blue, Paint = paint });
        Assert.Equal(Green, model.Primitives[0].ColorAt(1, 1));
        Assert.Equal(Blue, model.Primitives[0].ColorAt(2, 1));
        var shape = model.Build().Mesh().Primitives[^1];
        Assert.NotNull(shape.Uvs);
        Assert.True(shape.Material.Texture is { } tex && tex.Get(0, 0) == Green && tex.Get(1, 0) == Blue);
        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            Assert.True(PixelModelFile.Load(path).Primitives.Single().Paint!.ContentEquals(paint));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Left_and_right_faces_drawn_on_the_same_row_split_the_width()
    {
        // 폭 6 상자: 왼쪽 면은 깊이 전체, 오른쪽 면은 깊이 1~2를 비움(구멍)
        var model = new PixelModel(Front("######"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var right = model.FacesOf(PixelModelSide.Right).Single();
        FillFace(left, 0, 3, Blue);
        FillFace(right, 0, 0, Green);
        FillFace(right, 3, 3, Green);
        bool Hole(PixelModelSolid s, int x) => !s.Filled(x, 0, 1) && !s.Filled(x, 0, 2) && s.Filled(x, 0, 0) && s.Filled(x, 0, 3);

        // 기본: 반씩 — 왼쪽 세 칸은 왼쪽 면(꽉 참), 오른쪽 세 칸은 오른쪽 면(구멍)
        var solid = model.Build();
        Assert.All([0, 1, 2], x => Assert.True(solid.Filled(x, 0, 1) && solid.Filled(x, 0, 2)));
        Assert.All([3, 4, 5], x => Assert.True(Hole(solid, x)));
        Assert.Equal((3, 3), (model.Share(left), model.Share(right)));

        // 왼쪽이 한 칸만 맡으면 나머지 다섯 칸은 오른쪽 면
        left.Reach = 1;
        solid = model.Build();
        Assert.True(solid.Filled(0, 0, 1));
        Assert.All([1, 2, 3, 4, 5], x => Assert.True(Hole(solid, x)));
        Assert.Equal((1, 5), (model.Share(left), model.Share(right)));

        // 둘 다 정해 사이가 남으면 그 칸은 두 면이 겹치는 곳(구멍)
        right.Reach = 2;
        solid = model.Build();
        Assert.True(solid.Filled(0, 0, 1));
        Assert.All([1, 2, 3, 4, 5], x => Assert.True(Hole(solid, x)));
        Assert.Equal((1, 2), (model.Share(left), model.Share(right)));
    }

    [Fact]
    public void Shape_edits_reach_the_opposite_face_only_where_both_faces_cover_the_same_cells()
    {
        var model = new PixelModel(Front("######"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var right = model.FacesOf(PixelModelSide.Right).Single();
        FillFace(left, 0, 3, Blue);
        FillFace(right, 0, 3, Green);

        // 기본(반씩): 왼쪽 면의 깊이 2를 지우면 왼쪽 몫만 비고 오른쪽 면·몫은 그대로
        var (lx, ly) = left.CanvasPoint(0, 2);
        left.Canvas.Set(lx, ly, Color32.Transparent);
        Assert.False(model.LinkOpposite(left, [(lx, ly, Color32.Transparent)]));
        Assert.Equal(Green, right.At(0, 2));
        var solid = model.Build();
        Assert.All([0, 1, 2], x => Assert.False(solid.Filled(x, 0, 2)));
        Assert.All([3, 4, 5], x => Assert.True(solid.Filled(x, 0, 2)));

        // 둘 다 한 칸씩만 맡아 사이 네 칸을 두 면이 같이 따르면: 지우기·채우기가 맞은편에도 옮겨져 마지막에 고친 모양이 남음
        left.Reach = right.Reach = 1;
        (lx, ly) = left.CanvasPoint(0, 1);
        left.Canvas.Set(lx, ly, Color32.Transparent);
        model.LinkOpposite(left, [(lx, ly, Color32.Transparent)]);
        Assert.Equal(0, right.At(0, 1).A);
        Assert.All(Enumerable.Range(0, 6), x => Assert.False(model.Build().Filled(x, 0, 1)));
        left.Canvas.Set(lx, ly, Blue);
        model.LinkOpposite(left, [(lx, ly, Blue)]);
        Assert.Equal(Blue, right.At(0, 1));
        Assert.Equal(Green, right.At(0, 0));

        // 정면 ↔ 뒷면: 반씩이면 정면 칸을 지워도 뒷면은 그대로, 사이가 남게 정하면 뒷면도 같이 비움
        var back = model.FacesOf(PixelModelSide.Back).Single();
        FillFace(back, 0, 5, Red);
        model.Front.Set(0, 0, Color32.Transparent);
        Assert.False(model.LinkOpposite(null, [(0, 0, Color32.Transparent)]));
        Assert.Equal(Red, back.At(0, 0));
        model.FrontReach = 1;
        back.Reach = 1;
        model.Front.Set(1, 0, Color32.Transparent);
        Assert.False(model.LinkOpposite(null, [(1, 0, Color32.Transparent)]));
        Assert.Equal(0, back.At(0, 1).A);
    }

    [Fact]
    public void Painting_the_bottom_face_keeps_the_hole_dug_from_the_top_in_the_top_share()
    {
        // 폭 3 · 높이 6 기둥: 윗면 가운데 세로줄 깊이 1~2를 파고, 아랫면을 꽉 칠해도 위쪽 반에는 구멍이 남아야 한다
        var model = new PixelModel(Front("###", "###", "###", "###", "###", "###"), 4);
        var top = model.FacesOf(PixelModelSide.Top).Single();
        var bottom = model.FacesOf(PixelModelSide.Bottom).Single();
        FillFace(top, 0, 3, Blue);
        foreach (int z in new[] { 1, 2 })
        {
            var (tx, ty) = top.CanvasPoint(1, z);
            top.Canvas.Set(tx, ty, Color32.Transparent);
        }
        var full = new PixelImage(bottom.Canvas.Width, bottom.Canvas.Height);
        for (int y = 0; y < full.Height; y++)
            for (int x = 0; x < full.Width; x++)
                full.Set(x, y, Green);

        Assert.True(model.ApplyCanvas(bottom, full));

        Assert.Equal(0, top.At(1, 1).A);
        var solid = model.Build();
        Assert.All([0, 1, 2], y => Assert.False(solid.Filled(1, y, 1)));
        Assert.All([3, 4, 5], y => Assert.True(solid.Filled(1, y, 1)));
    }

    [Fact]
    public void ApplyCanvas_copies_the_drawn_cel_drops_uncovered_cells_and_links_the_opposite_face()
    {
        var model = new PixelModel(Front("######"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var right = model.FacesOf(PixelModelSide.Right).Single();
        FillFace(left, 0, 3, Blue);
        FillFace(right, 0, 3, Green);
        // 그대로인 그림이면 바뀐 것 없음
        Assert.False(model.ApplyCanvas(left, left.Canvas.Clone()));

        // 둘 다 한 칸씩만 맡아 사이를 같이 따를 때 왼쪽 면에서 깊이 2를 지우면 맞은편 오른쪽 면도 같이 지움(나머지는 그대로)
        left.Reach = right.Reach = 1;
        var cel = left.Canvas.Clone();
        var (lx, ly) = left.CanvasPoint(0, 2);
        cel.Set(lx, ly, Color32.Transparent);
        Assert.True(model.ApplyCanvas(left, cel));
        Assert.Equal(0, left.At(0, 2).A);
        Assert.Equal(0, right.At(0, 2).A);
        Assert.Equal(Green, right.At(0, 1));

        // 면이 지나지 않는 줄에 그린 것은 쓰지 않는다
        var tall = new PixelModel(Front("##", ".."), 2);
        var side = tall.FacesOf(PixelModelSide.Left).Single();
        Assert.Contains(false, side.Covers);
        var full = new PixelImage(side.Canvas.Width, side.Canvas.Height);
        for (int y = 0; y < full.Height; y++)
            for (int x = 0; x < full.Width; x++)
                full.Set(x, y, Blue);
        Assert.True(tall.ApplyCanvas(side, full));
        for (int y = 0; y < full.Height; y++)
            for (int x = 0; x < full.Width; x++)
                Assert.Equal(side.Accepts(x, y), side.Canvas.Get(x, y).A > 0);
    }

    [Fact]
    public void ApplyCanvas_compares_a_first_edited_auto_face_with_its_auto_shape()
    {
        // 오른쪽 면은 그리지 않음(자동) — 칠해 둔 자동 모양(꽉 참)에서 깊이 2만 지우면 그 칸만 맞은편에서도 지운다(두 면이 사이를 같이 따를 때)
        var model = new PixelModel(Front("######"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var right = model.FacesOf(PixelModelSide.Right).Single();
        FillFace(left, 0, 3, Blue);
        left.Reach = right.Reach = 1;
        var ghost = new PixelImage(right.Canvas.Width, right.Canvas.Height);
        for (int z = 0; z < 4; z++)
        {
            var (gx, gy) = right.CanvasPoint(0, z);
            ghost.Set(gx, gy, Green);
        }
        var cel = ghost.Clone();
        var (rx, ry) = right.CanvasPoint(0, 2);
        cel.Set(rx, ry, Color32.Transparent);
        Assert.True(model.ApplyCanvas(right, cel, ghost));
        Assert.Equal(Green, right.At(0, 1));
        Assert.Equal(0, left.At(0, 2).A);
        Assert.Equal(Blue, left.At(0, 1));
    }

    [Fact]
    public void SameCanvas_compares_the_chosen_canvas_with_the_committed_copy()
    {
        var model = new PixelModel(Front("######"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var committed = model.Clone();
        Assert.True(model.SameCanvas(committed, null));
        Assert.True(model.SameCanvas(committed, left));

        left.Canvas.Set(0, 0, Blue);
        Assert.False(model.SameCanvas(committed, left));
        Assert.True(model.SameCanvas(committed, null));
        model.Front.Set(0, 0, Blue);
        Assert.False(model.SameCanvas(committed, null));
    }

    [Fact]
    public void ShareDivider_marks_where_opposite_faces_split_a_run()
    {
        // 폭 6 상자, 왼쪽·오른쪽 다 그림: 기본 반씩 → x = 3 경계(메시 x = 3 − 6/2 = 0)의 세로 판 한 칸(앞·뒤 끝 변 + 위·아래 변)
        var model = new PixelModel(Front("######"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        FillFace(left, 0, 3, Blue);
        FillFace(model.FacesOf(PixelModelSide.Right).Single(), 0, 3, Green);
        int li = model.Faces.ToList().IndexOf(left);
        var segs = model.ShareDivider(li);
        Assert.Equal(4, segs.Count);
        Assert.All(segs, s => Assert.True(s.A.X == 0 && s.B.X == 0));
        // 왼쪽이 한 칸만 맡으면 경계도 x = 1(메시 −2)로
        left.Reach = 1;
        Assert.All(model.ShareDivider(li), s => Assert.True(s.A.X == -2 && s.B.X == -2));
        // 맞은편을 그리지 않았으면 나누는 곳 없음
        Assert.Empty(new PixelModel(Front("######"), 4).ShareDivider(0));
    }

    [Fact]
    public void Flat_split_cuts_every_run_at_one_place_and_follow_edge_cuts_each_run_from_its_ends()
    {
        // 비스듬한 띠: 줄마다 덩어리가 한 칸씩 오른쪽으로 밀림. 왼쪽 면은 꽉 참, 오른쪽 면은 깊이 1~2를 비움(구멍)
        var model = new PixelModel(Front(
            "####..",
            ".####.",
            "..####"), 4);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var right = model.FacesOf(PixelModelSide.Right).Single();
        FillFace(left, 0, 3, Blue);
        FillFace(right, 0, 0, Green);
        FillFace(right, 3, 3, Green);
        int li = model.Faces.ToList().IndexOf(left);

        // 평평하게(기본): 함께 그린 범위 x 0~5의 가운데 x = 3에서 모든 줄을 자름 — 판은 한 자리(메시 x = 0)
        var solid = model.Build();
        Assert.True(solid.Filled(2, 0, 1) && solid.Filled(2, 2, 1));
        Assert.False(solid.Filled(3, 0, 1) || solid.Filled(3, 2, 1));
        Assert.All(model.ShareDivider(li), s => Assert.True(s.A.X == 0 && s.B.X == 0));

        // 면 끝 따라: 줄마다 그 덩어리 가운데에서 — 첫 줄은 x = 2, 셋째 줄은 x = 4에서 자름
        left.FollowEdge = right.FollowEdge = true;
        solid = model.Build();
        Assert.False(solid.Filled(2, 0, 1));
        Assert.True(solid.Filled(3, 2, 1));
        Assert.Equal(3, model.ShareDivider(li).Select(s => s.A.X).Distinct().Count());
    }

    [Fact]
    public void Top_and_bottom_split_the_height_and_back_splits_the_depth_with_the_front()
    {
        // 높이 4 기둥 한 줄: 윗면은 깊이 전체, 아랫면은 깊이 1~2를 비움
        var model = new PixelModel(Front("#", "#", "#", "#"), 4);
        var top = model.FacesOf(PixelModelSide.Top).Single();
        var bottom = model.FacesOf(PixelModelSide.Bottom).Single();
        FillFace(top, 0, 3, Blue);
        FillFace(bottom, 0, 0, Green);
        FillFace(bottom, 3, 3, Green);
        var solid = model.Build();
        Assert.All([0, 1], y => Assert.True(solid.Filled(0, y, 1)));
        Assert.All([2, 3], y => Assert.False(solid.Filled(0, y, 1)));
        Assert.Equal((2, 2), (model.Share(top), model.Share(bottom)));

        // 뒷면: 정면 그림 크기, 좌우가 뒤집힘 — 비운 칸은 뒤쪽 깊이(기본 반)만 깎임
        var box = new PixelModel(Front("###"), 4);
        var back = box.FacesOf(PixelModelSide.Back).Single();
        Assert.Equal((3, 1), (back.Canvas.Width, back.Canvas.Height));
        back.Canvas.Set(0, 0, Green); // 뒤에서 본 왼쪽 = 정면 x 2
        back.Canvas.Set(1, 0, Green);
        solid = box.Build();
        Assert.True(solid.Filled(0, 0, 1) && !solid.Filled(0, 0, 2) && !solid.Filled(0, 0, 3));
        Assert.True(solid.Filled(2, 0, 3));
        Assert.Equal(Green, solid.FaceColor(2, 0, 3, 5));
        Assert.Equal((2, 2), (box.FrontShare(), box.Share(back)));
        box.FrontReach = 3;
        Assert.False(box.Build().Filled(0, 0, 3));
        Assert.True(box.Build().Filled(0, 0, 2));

        // 뒷면은 정면 밖에도 그려 뒤쪽 깊이에 덩어리를 늘린다(옆면도 합친 모양으로 나뉨)
        var grow = new PixelModel(Front("#.."), 4);
        var growBack = grow.FacesOf(PixelModelSide.Back).Single();
        for (int x = 0; x < 3; x++) growBack.Canvas.Set(x, 0, Green);
        grow.FrontChanged();
        solid = grow.Build();
        Assert.True(solid.Filled(0, 0, 0) && solid.Filled(0, 0, 3));
        Assert.True(!solid.Filled(2, 0, 1) && solid.Filled(2, 0, 2) && solid.Filled(2, 0, 3));
        Assert.Equal(Green, solid.FaceColor(2, 0, 2, 4));
        Assert.Equal([(2, 0)], grow.EdgeCells(grow.FacesOf(PixelModelSide.Right).Single()));
        // 뒷면에서 보면 같은 평면이지만 정면까지 오는 칸(x 0)과 뒤쪽 깊이에만 있는 칸(x 1·2)은 다른 층 — 뒷면 캔버스는 좌우가 뒤집힘
        var layers = grow.Layers(solid, grow.FacesOf(PixelModelSide.Back).Single());
        Assert.Equal(2, layers.Count);
        Assert.Contains(layers, l => l[2] && !l[0] && !l[1]);
        Assert.Empty(new PixelModel(Front("###"), 4).Layers(new PixelModel(Front("###"), 4).Build(), null));
        // 떨어진 칸이라도 두께가 같으면 한 층(대각선으로만 닿는 원호 칸들)
        var apart = new PixelModel(Front("#.", ".#"), 4);
        Assert.Empty(apart.Layers(apart.Build(), null));

        // 정면과 뒷면이 나눠 맡으면 그 쌍이 몫 태그 묶음(정면 = −1)
        Assert.Contains((-1, grow.Faces.ToList().IndexOf(grow.FacesOf(PixelModelSide.Back).Single())), grow.SharePairs());
    }

    [Fact]
    public void Surfaces_split_a_canvas_where_the_exposed_face_jumps()
    {
        // 망치: 머리 아래(y 1)와 손잡이 아래(y 3)는 아랫면 한 캔버스지만 다른 면 — 떨어진 머리 양쪽 아래는 높이가 같아 한 면
        var model = new PixelModel(Front(
            "######",
            "######",
            "..##..",
            "..##.."), 4);
        var bottom = model.Surfaces(model.FacesOf(PixelModelSide.Bottom).Single());
        Assert.Equal(2, bottom.Count);
        Assert.Equal([0, 1, 4, 5], Enumerable.Range(0, 6).Where(x => bottom[0][x]));
        Assert.Equal([2, 3], Enumerable.Range(0, 6).Where(x => bottom[1][x]));
        Assert.Equal(2, model.Surfaces(model.FacesOf(PixelModelSide.Left).Single()).Count);
        // 평평한 윗면은 한 면(묶음 없음), 한 칸씩 계단지는 둘레도 높이가 다르면 다른 면 — 같은 높이(맨 위·아래 줄)는 떨어져도 한 묶음
        Assert.Empty(model.Surfaces(model.FacesOf(PixelModelSide.Top).Single()));
        var round = new PixelModel(Front(".##.", "####", "####", ".##."), 4);
        var sides = round.Surfaces(round.FacesOf(PixelModelSide.Left).Single());
        Assert.Equal(2, sides.Count);
        Assert.Equal([0, 3], Enumerable.Range(0, 4).Where(y => sides[0][y]));
        Assert.Equal([1, 2], Enumerable.Range(0, 4).Where(y => sides[1][y]));
    }

    [Fact]
    public void FaceOutline_traces_each_height_of_a_face_on_its_own_plane()
    {
        // 왼쪽 면: 맨 위·아래 줄은 x 1, 가운데 두 줄은 x 0 — 줄마다 깊이 4칸 띠, 높이가 같은 띠끼리 같은 묶음
        var round = new PixelModel(Front(".##.", "####", "####", ".##."), 4);
        var lines = round.FaceOutline(round.Build(), round.FacesOf(PixelModelSide.Left).Single());
        // 메시 좌표 x = 칸 x − 너비/2: x 1 면은 −1, x 0 면은 −2
        Assert.All(lines.Where(l => l.Group == 0), l => Assert.True(l.A.X == -1 && l.B.X == -1));
        Assert.All(lines.Where(l => l.Group == 1), l => Assert.True(l.A.X == -2 && l.B.X == -2));
        // 떨어진 띠 둘(1 × 4, 둘레 10씩)과 가운데 2 × 4(둘레 12)
        Assert.Equal(20, lines.Count(l => l.Group == 0));
        Assert.Equal(12, lines.Count(l => l.Group == 1));
        // 묶음이 하나면 −1: 네모의 왼쪽 면은 2 × 3 한 장
        var box = new PixelModel(Front("##", "##"), 3);
        var single = box.FaceOutline(box.Build(), box.FacesOf(PixelModelSide.Left).Single());
        Assert.Equal(10, single.Count);
        Assert.All(single, l => Assert.Equal(-1, l.Group));
    }

    /// <summary>매끈한 표면의 옆 둘레 꼭짓점(앞·뒤 판 위가 아닌 것)의 정면 좌표 (x, y) — 메시 좌표는 가운데 원점·위가 +Y.</summary>
    private static List<System.Numerics.Vector2> Rim(PixelModel model)
    {
        // 옆 둘레 = 법선이 옆을 보는 꼭짓점(모서리는 각지므로 앞뒤 면과 꼭짓점을 따로 씀)
        var prim = model.Build().Mesh().Primitives[0];
        return [.. prim.Positions.Where((p, i) => Math.Abs(prim.Normals![i].Z) < 0.3f).Select(p => new System.Numerics.Vector2(p.X, p.Y))];
    }

    /// <summary>정면에 곧은 선을 더한다.</summary>
    private static PixelModel Guide(PixelModel model, params PixelModelGuide[] guides)
    {
        model.FrontGuides.AddRange(guides);
        return model;
    }

    /// <summary>칸 (x0, y0)에서 45° 대각선 칸 <paramref name="length"/>개와 그 곧은 선(양 끝 칸 가운데).</summary>
    private static (List<(int X, int Y)> Cells, PixelModelGuide Line) Diagonal(PixelImage front, int x0, int y0, int length)
    {
        var cells = new List<(int X, int Y)>();
        for (int k = 0; k < length; k++)
        {
            front.Set(x0 + k, y0 + k, Blue);
            cells.Add((x0 + k, y0 + k));
        }
        return (cells, new PixelModelGuide(new(x0 + 0.5f, y0 + 0.5f), new(x0 + length - 0.5f, y0 + length - 0.5f), 1, cells));
    }

    /// <summary>점에서 볼록 다각형 둘레까지의 거리.</summary>
    private static float ToOutline(IReadOnlyList<System.Numerics.Vector2> poly, System.Numerics.Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var ab = poly[(i + 1) % poly.Count] - a;
            float t = Math.Clamp(System.Numerics.Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0, 1);
            best = Math.Min(best, System.Numerics.Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    [Fact]
    public void Straight_line_turns_its_staircase_into_the_hexagon_joining_its_end_cells()
    {
        // 1칸 두께 45° 대각선 칸 8개: 양 끝 칸 사각형을 잇는 육각형 (0,0)(1,0)(8,7)(8,8)(7,8)(0,1)
        var front = new PixelImage(8, 8);
        var (_, line) = Diagonal(front, 0, 0, 8);
        var hexagon = line.Outline();
        Assert.Equal(6, hexagon.Count);
        var model = Guide(new PixelModel(front, 3), line);
        // 메시 x = 그림 x − 4, y = 4 − 그림 y: 옆 둘레 꼭짓점은 모두 육각형 둘레 위(칸 계단 모서리가 아님)
        var rim = Rim(model).Select(p => new System.Numerics.Vector2(p.X + 4, 4 - p.Y)).ToList();
        Assert.NotEmpty(rim);
        Assert.All(rim, p => Assert.True(ToOutline(hexagon, p) < 0.2f, $"{p}"));
        // 비스듬한 두 변(그림 x − y = ±1)은 곧은 비탈 한 면씩: 꼭짓점은 비탈 양 끝에, 법선은 45° 두 쪽
        Assert.Contains(rim, p => MathF.Abs(p.X - p.Y - 1) < 0.2f);
        Assert.Contains(rim, p => MathF.Abs(p.Y - p.X - 1) < 0.2f);
        var sides = model.Build().Mesh().Primitives[0].Normals!;
        Assert.Contains(sides, n => MathF.Abs(n.X - 0.7071f) < 0.02f && MathF.Abs(n.Y - 0.7071f) < 0.02f);
        Assert.Contains(sides, n => MathF.Abs(n.X + 0.7071f) < 0.02f && MathF.Abs(n.Y + 0.7071f) < 0.02f);

        // 곧은 선이 없으면 칸 그대로의 덩어리(꼭짓점이 모두 반 칸 격자 위)
        var blocky = new PixelModel(front, 3).Build().Mesh().Primitives[0].Positions;
        Assert.All(blocky, p => Assert.True(OffGrid(p.X * 2) + OffGrid(p.Y * 2) + OffGrid(p.Z * 2) < 1e-4f));

        // 그림 안을 지나는 선(양쪽이 다 칠해짐)은 모양을 바꾸지 않음: 네모는 각진 채로
        var box = Guide(new PixelModel(Front("######", "######", "######", "######"), 3), new PixelModelGuide(new(1.5f, 2.5f), new(4.5f, 2.5f)));
        var pos = box.Build().Mesh().Primitives[0].Positions;
        Assert.All(pos, p => Assert.True(Math.Abs(p.X) <= 3.01f && Math.Abs(p.Y) <= 2.01f && Math.Abs(p.Z) <= 1.51f));
        Assert.Contains(pos, p => Math.Abs(p.X - 3) < 0.3f && Math.Abs(p.Y - 2) < 0.3f);

        static float OffGrid(float v) => Math.Abs(v - MathF.Round(v));
    }

    [Fact]
    public void Lined_model_keeps_square_corners_and_few_vertices()
    {
        // 곧은 선이 있어도 칸 덩어리의 모서리·꼭짓점은 각지게(둥글게 깎이지 않음), 평평한 면은 꼭짓점을 합쳐 적게
        var box = Guide(new PixelModel(Front("######", "######", "######", "######"), 3), new PixelModelGuide(new(1.5f, 2.5f), new(4.5f, 2.5f)));
        var body = box.Build().Mesh().Primitives[0];
        foreach (var corner in new[] { new System.Numerics.Vector3(3, 2, 1.5f), new System.Numerics.Vector3(-3, -2, -1.5f), new System.Numerics.Vector3(-3, 2, 1.5f) })
            Assert.Contains(body.Positions, p => System.Numerics.Vector3.Distance(p, corner) < 1e-3f);
        Assert.All(body.Positions, p => Assert.True(MathF.Abs(MathF.Abs(p.X) - 3) < 1e-3f || MathF.Abs(MathF.Abs(p.Y) - 2) < 1e-3f || MathF.Abs(MathF.Abs(p.Z) - 1.5f) < 1e-3f, $"{p}"));
        Assert.True(body.Positions.Length <= 6 * 8, $"{body.Positions.Length}");
        // 면 법선은 축 방향 그대로(모서리에서 섞이지 않음)
        Assert.All(body.Normals!, n => Assert.True(MathF.Max(MathF.Abs(n.X), MathF.Max(MathF.Abs(n.Y), MathF.Abs(n.Z))) > 0.999f, $"{n}"));
    }

    /// <summary>점이 닫힌 메시 안인지(살짝 비스듬한 반직선이 삼각형을 홀수 번 지나는지).</summary>
    private static bool InsideMesh(PosedPrimitive prim, System.Numerics.Vector3 p)
    {
        var dir = System.Numerics.Vector3.Normalize(new(1, 0.0123f, 0.0071f));
        int hits = 0;
        var idx = prim.Indices;
        for (int t = 0; t < idx.Length; t += 3)
        {
            var a = prim.Positions[idx[t]];
            var e1 = prim.Positions[idx[t + 1]] - a;
            var e2 = prim.Positions[idx[t + 2]] - a;
            var q = System.Numerics.Vector3.Cross(dir, e2);
            float det = System.Numerics.Vector3.Dot(e1, q);
            if (MathF.Abs(det) < 1e-9f) continue;
            var s = p - a;
            float u = System.Numerics.Vector3.Dot(s, q) / det;
            if (u < 0 || u > 1) continue;
            var r = System.Numerics.Vector3.Cross(s, e1);
            float v = System.Numerics.Vector3.Dot(dir, r) / det;
            if (v < 0 || u + v > 1) continue;
            if (System.Numerics.Vector3.Dot(e2, r) / det > 0) hits++;
        }
        return hits % 2 == 1;
    }

    [Fact]
    public void Lined_model_follows_its_pixels_without_holes()
    {
        // 픽셀이 곧 3D: 선이 칠한 칸이 아닌 칠한 칸은 모두 3D 안, 선에서 먼 빈 칸은 모두 밖 — 선이 바꾸는 곳은 선 칸뿐
        var shapes = new List<(PixelImage Front, List<(int X, int Y)> Cells, PixelModelGuide Line)>();
        // 오른쪽 위를 계단으로 깎은 덩어리, 계단 칸을 따라 45° 선
        var stair = new PixelImage(12, 10);
        var stairCells = new List<(int X, int Y)>();
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 12; x++)
                if (x <= y + 2) stair.Set(x, y, Red);
        for (int k = 0; k < 8; k++) stairCells.Add((k + 2, k));
        shapes.Add((stair, stairCells, new PixelModelGuide(new(2.5f, 0.5f), new(9.5f, 7.5f), 1, stairCells)));
        // 윗변이 완만한 계단(두 칸씩)인 덩어리, 그 계단을 따라 완만한 선
        var shallow = new PixelImage(14, 9);
        var shallowCells = new List<(int X, int Y)>();
        for (int x = 0; x < 14; x++)
        {
            int top = 7 - x / 2;
            shallowCells.Add((x, top));
            for (int y = top; y < 9; y++) shallow.Set(x, y, x % 3 == 0 ? Blue : Red);
        }
        shapes.Add((shallow, shallowCells, new PixelModelGuide(new(0.5f, 7.5f), new(13.5f, 1.5f), 1, shallowCells)));
        // 떨어진 두 덩어리 + 따로 그은 한 칸 두께 대각선
        var apart = new PixelImage(16, 12);
        for (int y = 2; y < 10; y++)
            for (int x = 10; x < 15; x++) apart.Set(x, y, Green);
        var (diagCells, diag) = Diagonal(apart, 0, 2, 8);
        shapes.Add((apart, diagCells, diag));

        foreach (var (front, cells, line) in shapes)
        {
            var model = Guide(new PixelModel(front, 4), line);
            var solid = model.Build();
            var body = solid.Mesh().Primitives[0];
            var lineCells = cells.ToHashSet();
            for (int z = 0; z < solid.Depth; z++)
                for (int y = 0; y < solid.Height; y++)
                    for (int x = 0; x < solid.Width; x++)
                    {
                        var center = new System.Numerics.Vector3(x + 0.5f - solid.Width / 2f, solid.Height / 2f - y - 0.5f, solid.Depth / 2f - z - 0.5f);
                        bool nearLine = lineCells.Any(c => Math.Max(Math.Abs(c.X - x), Math.Abs(c.Y - y)) <= 1);
                        if (solid.Filled(x, y, z) && !lineCells.Contains((x, y)))
                            Assert.True(InsideMesh(body, center), $"구멍: 칸 ({x}, {y}, {z})");
                        else if (front.Get(x, y).A == 0 && !nearLine)
                            Assert.False(InsideMesh(body, center), $"빈 칸이 참: ({x}, {y}, {z})");
                    }
        }
    }

    [Fact]
    public void Lined_model_mesh_is_closed()
    {
        // 비탈이 있는 모양도 틈 없이 닫힘(모든 변이 반대 방향으로 한 번씩)
        var front = new PixelImage(8, 8);
        var (_, line) = Diagonal(front, 0, 0, 8);
        var slope = Guide(new PixelModel(front, 3), line).Build().Mesh().Primitives[0];
        var edges = new HashSet<(System.Numerics.Vector3, System.Numerics.Vector3)>();
        for (int t = 0; t < slope.Indices.Length; t += 3)
            for (int e = 0; e < 3; e++)
                Assert.True(edges.Add((slope.Positions[slope.Indices[t + e]], slope.Positions[slope.Indices[t + (e + 1) % 3]])));
        Assert.All(edges, e => Assert.Contains((e.Item2, e.Item1), edges));
    }

    [Fact]
    public void Line_along_a_staircase_edge_makes_that_edge_a_straight_slope()
    {
        // 한 칸씩 계단진 아래 왼쪽 반 삼각형의 빗변 칸(x = y)에 곧은 선: 빗변 바깥이 육각형의 비스듬한 변(그림 x − y = 1)
        var rows = Enumerable.Range(0, 10).Select(y => new string([.. Enumerable.Range(0, 10).Select(x => x <= y ? '#' : '.')])).ToArray();
        var cells = Enumerable.Range(0, 10).Select(k => (k, k)).ToList();
        var model = Guide(new PixelModel(Front(rows), 3), new PixelModelGuide(new(0.5f, 0.5f), new(9.5f, 9.5f), 1, cells));
        // 메시 x = 그림 x − 5, y = 5 − 그림 y
        var slope = Rim(model).Select(p => new System.Numerics.Vector2(p.X + 5, 5 - p.Y)).Where(p => p.X > 0.5f && p.X < 9.5f && p.X - p.Y > 0.5f).ToList();
        Assert.NotEmpty(slope);
        Assert.All(slope, p => Assert.InRange(p.X - p.Y, 1 - 0.2, 1 + 0.2));
        // 계단이 아닌 곧은 비탈 한 면(45°)
        Assert.Contains(model.Build().Mesh().Primitives[0].Normals!, n => MathF.Abs(n.X - 0.7071f) < 0.02f && MathF.Abs(n.Y - 0.7071f) < 0.02f);
    }

    [Fact]
    public void Painted_cells_on_the_filled_side_of_a_shallow_line_stay_solid()
    {
        // 완만한 곧은 선(ㄱ자로 이은 칸)을 아래 가장자리로 둔 덩어리: 선 안쪽(위)의 칠한 칸은 빈틈 없이 안이어야(선 띠 밖이어도)
        var front = new PixelImage(12, 14);
        var (a, b) = ((X: 1, Y: 6), (X: 9, Y: 9));
        var cells = new List<(int X, int Y)> { a };
        for (var at = a; at != b;)
        {
            // ㄱ자 잇기: 선에 더 가까워지는 쪽으로 가로나 세로 한 칸
            (int X, int Y) right = (at.X + 1, at.Y), down = (at.X, at.Y + 1);
            at = at.X == b.X ? down : at.Y == b.Y ? right : Off(right) <= Off(down) ? right : down;
            cells.Add(at);
        }
        foreach (var (x, y) in cells)
            for (int yy = 1; yy <= y; yy++) front.Set(x, yy, Red);
        var guide = new PixelModelGuide(new(a.X + 0.5f, a.Y + 0.5f), new(b.X + 0.5f, b.Y + 0.5f), 1, cells);

        var field = ProfileField.From(front, null, [guide], 4);

        var ab = guide.B - guide.A;
        var n = System.Numerics.Vector2.Normalize(new System.Numerics.Vector2(ab.Y, -ab.X)); // 선에서 위(칠한 쪽)
        for (int y = 0; y < front.Height; y++)
            for (int x = 0; x < front.Width; x++)
                for (float sy = 0.15f; sy < 1; sy += 0.35f)
                    for (float sx = 0.15f; sx < 1; sx += 0.35f)
                    {
                        var p = new System.Numerics.Vector2(x + sx, y + sy);
                        // 칠한 칸 안이고 선 띠 바깥 가장자리보다 안쪽이면 안
                        if (front.Get(x, y).A == 0 || System.Numerics.Vector2.Dot(p - guide.A, n) < -0.45f) continue;
                        Assert.True(field.Sample(p.X, p.Y) < 0, $"({p.X}, {p.Y})");
                    }

        float Off((int X, int Y) c) => Math.Abs((c.X - a.X) * (b.Y - a.Y) - (c.Y - a.Y) * (b.X - a.X));
    }

    [Fact]
    public void Erased_cells_cut_the_line_for_good()
    {
        var front = new PixelImage(8, 8);
        var (cells, line) = Diagonal(front, 0, 0, 8);
        // 칸 x ≥ 5를 지우면 3D도 캔버스의 선도 남은 끝 칸(4, 4) 둘레에서 끊김
        for (int k = 5; k < 8; k++) front.Set(k, k, Color32.Transparent);
        var cut = Guide(new PixelModel(front, 3), line);
        Assert.All(cut.Build().Mesh().Primitives[0].Positions, p => Assert.True(p.X + 4 < 6.3f, $"{p}"));
        bool Painted(int x, int y) => front.Get(x, y).A > 0;
        var shown = Assert.Single(line.Remaining(Painted));
        Assert.Equal(0.5f, shown.From.X, 3);
        Assert.InRange(shown.To.X, 4.4f, 5.6f);

        // 한 번 지운 칸은 그 선에서 빠짐: 다른 그림으로 다시 칠해도 이어지지 않고, 다 지우면 선이 없어짐
        var pruned = line.Pruned(Painted)!;
        foreach (var (x, y) in cells) front.Set(x, y, Red);
        Assert.InRange(Assert.Single(pruned.Remaining(Painted)).To.X, 4.4f, 5.6f);
        Assert.Null(pruned.Pruned((_, _) => false));
        Assert.Same(line, line.Pruned((_, _) => true));
    }

    [Fact]
    public void PruneGuides_drops_erased_lines_and_keeps_the_chosen_index_on_the_same_line()
    {
        var front = new PixelImage(8, 8);
        var (aCells, a) = Diagonal(front, 0, 0, 4);
        var (_, b) = Diagonal(front, 4, 0, 4);
        var (cCells, c) = Diagonal(front, 0, 4, 4);
        var model = Guide(new PixelModel(front, 2), a, b, c);

        // a는 다 지우고 c는 끝 칸만 지움: a는 없어지고, 고른 b(1)는 0이 되고, c는 지운 칸을 뺀 선
        foreach (var (x, y) in aCells) model.Front.Set(x, y, Color32.Transparent);
        model.Front.Set(cCells[^1].X, cCells[^1].Y, Color32.Transparent);
        Assert.Equal(0, model.PruneGuides(null, 1));
        Assert.Equal(2, model.FrontGuides.Count);
        Assert.Same(b, model.FrontGuides[0]);
        Assert.NotSame(c, model.FrontGuides[1]);

        // 고른 선을 지우면 고른 것 없음(−1)
        model.Front.Set(4, 0, Color32.Transparent);
        model.Front.Set(5, 1, Color32.Transparent);
        model.Front.Set(6, 2, Color32.Transparent);
        model.Front.Set(7, 3, Color32.Transparent);
        Assert.Equal(-1, model.PruneGuides(null, 0));
        Assert.Single(model.FrontGuides);
    }

    [Fact]
    public void Guides_follow_canvas_moves_and_survive_the_file()
    {
        var front = new PixelImage(14, 14);
        var (_, line) = Diagonal(front, 2, 2, 10);
        var model = Guide(new PixelModel(front, 4), line);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        FillFace(left, 0, 3, Green);
        left.Guides.Add(new PixelModelGuide(new(0.5f, 2.5f), new(3.5f, 5.5f)));
        // 깊이를 늘리면 왼쪽 면은 정면(오른쪽 끝)에서 잰 자리를 지키므로 선도 오른쪽으로
        model.SetDepth(6);
        Assert.Equal(2.5f, model.FacesOf(PixelModelSide.Left).Single().Guides[0].A.X);
        // 정면을 왼쪽에 두 칸 늘리면 정면 선도 두 칸 오른쪽
        var wider = new PixelImage(16, 14);
        wider.Blit(model.Front, 2, 0);
        model.SetFront(wider, 2, 0);
        Assert.Equal(4.5f, model.FrontGuides[0].A.X, 3);
        Assert.Equal((4, 2), model.FrontGuides[0].Cells[0]);
        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            var loaded = PixelModelFile.Load(path);
            var g = loaded.FrontGuides.Single();
            Assert.Equal((model.FrontGuides[0].A, model.FrontGuides[0].B, 10), (g.A, g.B, g.Cells.Count));
            var side = loaded.FacesOf(PixelModelSide.Left).Single().Guides.Single();
            Assert.Equal((2.5f, 2.5f), (side.A.X, side.A.Y));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Carving_the_middle_of_the_depth_adds_inner_front_and_back_faces_for_color()
    {
        // 윗면에서 깊이 2만 비우면 칸 줄이 앞(0~1)·뒤(3~4) 두 토막: 뒤 토막의 앞면 = 정면 · 안쪽 1, 앞 토막의 뒷면 = 뒤 · 안쪽 1
        var model = new PixelModel(Front("###", "###"), 5);
        var top = model.FacesOf(PixelModelSide.Top).Single();
        FillFace(top, 0, 1, Green);
        FillFace(top, 3, 4, Green);
        var solid = model.Build();
        var layers = model.InnerLayers(solid);
        Assert.Equal([(PixelModelSide.Front, 1), (PixelModelSide.Back, 1)], layers.Select(l => (l.Side, l.Layer)));
        Assert.All(layers, l => Assert.All(l.Mask, m => Assert.True(m)));
        Assert.True(model.ApplyInner(layers));
        Assert.False(model.ApplyInner(layers));
        var front = model.Faces.Single(f => f.Side == PixelModelSide.Front);
        var back = model.Faces.Single(f => f.Side == PixelModelSide.Back && f.Layer == 1);
        Assert.True(front.IsInner && back.IsInner && !back.IsBack);
        // 모양은 그대로, 색만: 칠한 안쪽 면 칸이 그 숨은 면 색(뒤 안쪽은 좌우 뒤집힘)
        front.Canvas.Set(0, 0, Blue);
        back.Canvas.Set(2, 1, Red);
        solid = model.Build();
        Assert.Equal(3 * 2 * 4, solid.Count);
        Assert.Equal(Blue, solid.FaceColor(0, 0, 3, PixelModelSolid.FrontDir));
        Assert.Equal(Red, solid.FaceColor(0, 1, 1, PixelModelSolid.Back));
        Assert.NotEqual(Blue, solid.FaceColor(0, 0, 0, PixelModelSolid.FrontDir));
        Assert.Equal(Blue, model.View(solid, front).Get(0, 0));

        // 되돌리기 사본·파일에도 칠한 안쪽 면이 남음
        Assert.Equal(Blue, model.Clone().Build().FaceColor(0, 0, 3, PixelModelSolid.FrontDir));
        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            var loaded = PixelModelFile.Load(path);
            var built = loaded.Build();
            Assert.True(loaded.ApplyInner(loaded.InnerLayers(built)));
            Assert.Equal(Blue, loaded.Build().FaceColor(0, 0, 3, PixelModelSolid.FrontDir));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
