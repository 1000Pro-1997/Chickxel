using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>애니메이션 장면: 키 보간, 그리기(위치·회전·부모·원근), 파일 왕복.</summary>
public class AnimSceneTests
{
    private static readonly Color32 Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static AnimObject Sprite(params Color32[] row)
    {
        var image = new PixelImage(row.Length, 1, row);
        return new AnimObject { Name = "s", Frames = [image], FrameDurations = [100] };
    }

    [Fact]
    public void Track_EvaluatesEasesAndHoldsEnds()
    {
        var t = new AnimTrack();
        t.Set(new AnimKey(10, 0));
        t.Set(new AnimKey(20, 100, AnimEase.Step));
        t.Set(new AnimKey(30, 0));
        Assert.Equal(0, t.Evaluate(0));
        Assert.Equal(50, t.Evaluate(15)!.Value, 3);
        // 계단: 다음 키 전까지 그대로
        Assert.Equal(100, t.Evaluate(29)!.Value, 3);
        Assert.Equal(0, t.Evaluate(30));
        Assert.Equal(0, t.Evaluate(99));
        t.Set(new AnimKey(10, 0, AnimEase.EaseIn));
        Assert.Equal(25, t.Evaluate(15)!.Value, 3);
        Assert.True(t.Move(30, 40));
        Assert.Equal(new[] { 10, 20, 40 }, t.Keys.Select(k => k.Frame));
    }

    [Fact]
    public void Set_KeysAndAddsStartKeyFromOldValue()
    {
        var o = Sprite(Red);
        o.Values[AnimProperty.PositionX] = 2;
        o.Set(AnimProperty.PositionX, 5, frame: 4);
        // 처음 키를 0이 아닌 프레임에 넣으면 0 프레임에 바꾸기 전 값 키가 먼저 생겨 그 사이가 바뀌어 감
        Assert.Equal(new[] { 0, 4 }, o.TrackOf(AnimProperty.PositionX)!.Keys.Select(k => k.Frame));
        Assert.Equal(3.5f, o.Evaluate(AnimProperty.PositionX, 2), 3);
        o.Set(AnimProperty.PositionX, 9, frame: 6);
        Assert.Equal(new[] { 0, 4, 6 }, o.TrackOf(AnimProperty.PositionX)!.Keys.Select(k => k.Frame));
        o.Set(AnimProperty.RotationZ, 30, frame: 0);
        Assert.Equal(new[] { 0 }, o.TrackOf(AnimProperty.RotationZ)!.Keys.Select(k => k.Frame));
        // 길이 = 마지막 키(6) 다음 칸까지
        Assert.Equal(7, new AnimScene { Objects = [o] }.Length);
    }

    [Fact]
    public void Render_PlacesRotatesAndFollowsParent()
    {
        var scene = new AnimScene { Perspective = false };
        var o = Sprite(Red, Blue);
        scene.Objects.Add(o);
        var target = new PixelImage(6, 6);
        // 피벗(0,0)이 장면 원점, 원점을 출력 (3,3)에
        var view = new AnimView(1, 3, 3);
        AnimRenderer.Render(scene, 0, target, view);
        Assert.Equal(Red, target.Get(3, 3));
        Assert.Equal(Blue, target.Get(4, 3));
        // 90° 돌리면(y가 아래) 오른쪽 픽셀이 아래로
        o.Values[AnimProperty.RotationZ] = 90;
        AnimRenderer.Render(scene, 0, target, view);
        Assert.Equal(Blue, target.Get(2, 4));
        Assert.Equal(Color32.Transparent, target.Get(4, 3));
        // 부모를 옮기면 따라간다
        o.Values[AnimProperty.RotationZ] = 0;
        var parent = Sprite(Color32.Transparent);
        parent.Values[AnimProperty.PositionY] = -2;
        scene.Objects.Insert(0, parent);
        o.ParentId = parent.Id;
        AnimRenderer.Render(scene, 0, target, view);
        Assert.Equal(Red, target.Get(3, 1));
        var quads = AnimRenderer.Layout(scene, 0, view);
        Assert.Same(o, AnimRenderer.HitTest(quads, 4.5, 1.5));
        Assert.Null(AnimRenderer.HitTest(quads, 0.5, 0.5));
    }

    [Fact]
    public void Perspective_NearerIsBiggerAndBehindCameraIsHidden()
    {
        var scene = new AnimScene { CameraDistance = 100 };
        var view = new AnimView(1, 50, 50);
        var o = Sprite(Red);
        scene.Objects.Add(o);
        double Size() => AnimRenderer.Layout(scene, 0, view) is [var q] ? q.Corners[1].X - q.Corners[0].X : 0;
        Assert.Equal(1, Size(), 3);
        o.Values[AnimProperty.PositionZ] = 50;
        Assert.Equal(2, Size(), 3);
        o.Values[AnimProperty.PositionZ] = 150;
        Assert.Empty(AnimRenderer.Layout(scene, 0, view));
    }

    [Fact]
    public void Move_ReparentsKeepingScreenPlaceAndOrdersTree()
    {
        var scene = new AnimScene { Perspective = false };
        var parent = Sprite(Red);
        parent.Name = "parent";
        parent.Values[AnimProperty.PositionX] = 10;
        parent.Values[AnimProperty.RotationZ] = 90;
        var child = Sprite(Blue);
        child.Name = "child";
        child.Values[AnimProperty.PositionX] = 5;
        child.Values[AnimProperty.PositionY] = 3;
        child.Tracks[AnimProperty.PositionX] = new AnimTrack();
        child.Tracks[AnimProperty.PositionX].Set(new AnimKey(10, 8));
        scene.Objects.AddRange([child, parent]);
        var before = scene.WorldMatrix(child, 0).Translation;
        Assert.True(scene.Move(child, parent, null, 0));
        var after = scene.WorldMatrix(child, 0).Translation;
        Assert.Equal(before.X, after.X, 2);
        Assert.Equal(before.Y, after.Y, 2);
        // 계층: 부모 다음 자식(목록 차례와 상관없이), 자기 자손 아래로는 못 옮김
        Assert.Equal(["parent", "child"], scene.Tree().Select(t => t.Object.Name));
        Assert.Equal(1, scene.Tree()[1].Depth);
        Assert.False(scene.Move(parent, child, null, 0));
    }

    [Fact]
    public void ProjectImport_KeepsLayersAndLooksLikeTheDocument()
    {
        var p = new SpriteProject(8, 8);
        var top = p.AddLayer(name: "top");
        var bottomCel = new PixelImage(8, 8);
        bottomCel.Set(1, 1, Red);
        p.SetCel(0, 0, bottomCel);
        var topCel = new PixelImage(8, 8);
        topCel.Set(5, 6, Blue);
        p.SetCel(p.IndexOf(top), 0, topCel);
        // 위 레이어 피벗 = 파란 픽셀 가운데(아래 왼쪽 원점 0~1)
        p.SetLayerPivot(p.IndexOf(top), new Pivot(5.5f / 8, 1 - 6.5f / 8));
        var objects = AnimProjectImport.FromProject(p);
        // 문서 파일은 오브젝트가 되지 않고 맨 위 단계 레이어마다 뿌리
        Assert.Equal(2, objects.Count);
        Assert.All(objects, o => Assert.Null(o.ParentId));
        var topObject = objects.Single(o => o.Name == "top");
        // 그림은 그림이 있는 범위(1×1)로 잘리고 피벗은 그 안 가운데
        Assert.Equal((1, 1, 0.5f, 0.5f), (topObject.Frames[0].Width, topObject.Frames[0].Height, topObject.PivotX, topObject.PivotY));
        // 캔버스 피벗이 장면 원점: 원점을 캔버스 피벗 픽셀 자리에 둔 보기로 그리면 문서와 같은 그림
        var scene = new AnimScene { Perspective = false };
        scene.Objects.AddRange(objects);
        var canvasPivot = p.GetFramePivot(0);
        var target = new PixelImage(8, 8);
        AnimRenderer.Render(scene, 0, target, new AnimView(1, canvasPivot.X * 8, (1 - canvasPivot.Y) * 8));
        Assert.True(target.ContentEquals(p.Flatten(0)));
    }

    [Fact]
    public void File_RoundTrips()
    {
        var scene = new AnimScene { Fps = 12, PixelsPerUnit = 32, Perspective = false, Background = Blue };
        var parent = Sprite(Red, Blue);
        var child = Sprite(Blue);
        child.ParentId = parent.Id;
        child.PivotX = 0.5f;
        child.Values[AnimProperty.Opacity] = 0.5f;
        child.Set(AnimProperty.RotationZ, 45, 4);
        child.TrackOf(AnimProperty.RotationZ)!.Set(new AnimKey(8, 90, AnimEase.EaseOut));
        scene.Objects.AddRange([parent, child]);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + AnimSceneFile.Extension);
        try
        {
            AnimSceneFile.Save(scene, path);
            var back = AnimSceneFile.Load(path);
            Assert.Equal((12, 9, 32f, false, Blue), (back.Fps, back.Length, back.PixelsPerUnit, back.Perspective, back.Background));
            var c = back.Objects[1];
            Assert.Equal(back.Objects[0].Id, c.ParentId);
            Assert.Equal(0.5f, c.PivotX);
            Assert.Equal(0.5f, c.BaseValue(AnimProperty.Opacity));
            Assert.Equal(new[] { (0, 0f, AnimEase.Linear), (4, 45f, AnimEase.Linear), (8, 90f, AnimEase.EaseOut) }, c.TrackOf(AnimProperty.RotationZ)!.Keys.Select(k => (k.Frame, k.Value, k.Ease)));
            Assert.True(back.Objects[0].Frames[0].ContentEquals(parent.Frames[0]));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
