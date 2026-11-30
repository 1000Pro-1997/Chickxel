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
        var model = new PixelModel(disc, 9);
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
        // 칸 두 개가 맞붙은 상자: 겉면 10개 × 삼각형 2개
        Assert.Equal(20, mesh.TriangleCount);
        var scene = model.Build().Scene("test");
        Assert.Equal(60, scene.Meshes[0].Primitives[0].Indices.Length);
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
}
