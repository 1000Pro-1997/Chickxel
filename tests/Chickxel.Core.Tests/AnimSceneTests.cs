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
        var scene = new AnimScene { Perspective = true, CameraDistance = 100 };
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

    [Fact]
    public void Animations_KeepTheirOwnKeys_ShareObjects_AndRoundTripThroughTheFile()
    {
        var o = Sprite(Red);
        o.Values[AnimProperty.ScaleX] = 2;
        var scene = new AnimScene { Objects = [o] };
        scene.Action.Name = "Walk";
        o.Set(AnimProperty.PositionX, 0, 0);
        o.Set(AnimProperty.PositionX, 10, 6);
        int attack = scene.AddAction("Attack");
        Assert.Equal(0, scene.ActiveAction);

        // 새 애니메이션: 키 없음(기본값은 같이 씀), 길이도 따로
        scene.SelectAction(attack);
        Assert.Null(o.TrackOf(AnimProperty.PositionX));
        Assert.Equal(2, o.Evaluate(AnimProperty.ScaleX, 0));
        o.Set(AnimProperty.RotationZ, 0, 0);
        o.Set(AnimProperty.RotationZ, 90, 2);
        scene.Action.Loop = false;
        Assert.Equal(3, scene.Length);

        // 되돌아가면 그 키 그대로
        scene.SelectAction(0);
        Assert.Equal(7, scene.Length);
        Assert.Null(o.TrackOf(AnimProperty.RotationZ));
        Assert.Equal(10, o.Evaluate(AnimProperty.PositionX, 6));

        // 복제는 키 사본(고쳐도 원래 것은 그대로)
        int copy = scene.AddAction("Walk 2", copyCurrent: true);
        scene.SelectAction(copy);
        o.Set(AnimProperty.PositionX, 50, 6);
        scene.SelectAction(0);
        Assert.Equal(10, o.Evaluate(AnimProperty.PositionX, 6));

        // 실행 취소용 사본은 따로 움직임
        var snapshot = scene.Clone();
        scene.SelectAction(attack);
        Assert.Equal(0, snapshot.ActiveAction);
        Assert.Equal(10, snapshot.Objects[0].Evaluate(AnimProperty.PositionX, 6));

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + AnimSceneFile.Extension);
        try
        {
            AnimSceneFile.Save(scene, path);
            var back = AnimSceneFile.Load(path);
            var b = back.Objects[0];
            Assert.Equal(["Walk", "Attack", "Walk 2"], back.Actions.Select(a => a.Name));
            Assert.Equal((attack, false), (back.ActiveAction, back.Action.Loop));
            Assert.Equal(90, b.Evaluate(AnimProperty.RotationZ, 2));
            back.SelectAction(0);
            Assert.Equal(10, b.Evaluate(AnimProperty.PositionX, 6));
            Assert.Null(b.TrackOf(AnimProperty.RotationZ));
            back.SelectAction(2);
            Assert.Equal(50, b.Evaluate(AnimProperty.PositionX, 6));
        }
        finally
        {
            File.Delete(path);
        }

        // 지우기: 고른 것을 지우면 앞 것을 고름, 하나뿐이면 지우지 않음
        Assert.True(scene.RemoveAction(attack));
        Assert.Equal(0, scene.ActiveAction);
        Assert.Equal(10, o.Evaluate(AnimProperty.PositionX, 6));
        Assert.True(scene.RemoveAction(1));
        Assert.False(scene.RemoveAction(0));
    }

    [Fact]
    public void Active_SwitchesAtKeys_HidesChildren_AndRoundTrips()
    {
        var parent = Sprite(Red);
        var child = Sprite(Blue);
        child.ParentId = parent.Id;
        var scene = new AnimScene { Objects = [parent, child] };
        // 끄기 키: 0프레임에 켬(바꾸기 전 값), 4프레임에 끔 — 사이는 끊어 바꿈(선형 모양 키여도)
        parent.Set(AnimProperty.Active, 0, 4);
        Assert.Equal(AnimEase.Step, parent.TrackOf(AnimProperty.Active)!.Keys[^1].Ease);
        parent.TrackOf(AnimProperty.Active)!.Set(new AnimKey(8, 1, AnimEase.Linear));
        Assert.True(parent.IsActiveAt(3.9));
        Assert.False(parent.IsActiveAt(4));
        Assert.False(parent.IsActiveAt(7.5));
        Assert.True(parent.IsActiveAt(8));
        Assert.False(scene.IsShown(child, 5));
        Assert.True(scene.IsShown(child, 2));
        Assert.Empty(AnimRenderer.Layout(scene, 5, AnimView.Of(new System.Drawing.Rectangle(-4, -4, 8, 8), 1)));

        // 키 없는 켜짐은 Visible(예전 파일의 "visible": false도)
        child.Visible = false;
        Assert.False(child.IsActiveAt(0));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + AnimSceneFile.Extension);
        try
        {
            AnimSceneFile.Save(scene, path);
            var back = AnimSceneFile.Load(path);
            Assert.False(back.Objects[1].Visible);
            Assert.False(back.Objects[0].IsActiveAt(5));
            Assert.True(back.Objects[0].IsActiveAt(8));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LayerSkins_ComeInAsSwitchableSkins_AndRoundTrip()
    {
        var p = new SpriteProject(8, 8);
        var hair = p.AddPart(p.AddEmptyParent("body"), "Hair", 8, 8, new System.Drawing.Point(0, 0));
        var red = new PixelImage(8, 8);
        red[1, 1] = Red;
        p.SetCel(p.IndexOf(hair), 0, red);
        p.AddSkin(hair, "curly");
        var blue = new PixelImage(8, 8);
        blue[3, 2] = Blue;
        p.SetCel(p.IndexOf(hair), 0, blue);
        p.SetActiveSkin(hair, hair.Skins[0]);

        var o = AnimProjectImport.FromProject(p).Single(x => x.Name == "Hair");
        // 두 스킨이 칠한 자리를 합친 (1,1)–(3,2) 3×2로 같은 자리에서 잘림, 문서에서 보던 첫 스킨을 입음(문서 스킨은 그대로)
        Assert.Equal([hair.Skins[0].Name, "curly"], o.Skins.Select(k => k.Name));
        Assert.Equal(0, o.SkinIndex);
        Assert.Same(hair.Skins[0], hair.ActiveSkin);
        Assert.Equal((3, 2), (o.Frames[0].Width, o.Frames[0].Height));
        Assert.Equal(Red, o.Frames[0][0, 0]);
        o.SetSkin(1);
        Assert.Equal(Blue, o.Frames[0][2, 1]);
        Assert.Equal(0, o.Frames[0][0, 0].A);

        var scene = new AnimScene { Objects = [o] };
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + AnimSceneFile.Extension);
        try
        {
            AnimSceneFile.Save(scene, path);
            var back = AnimSceneFile.Load(path).Objects[0];
            Assert.Equal(1, back.SkinIndex);
            Assert.Equal(Blue, back.Frames[0][2, 1]);
            back.SetSkin(0);
            Assert.Equal(Red, back.Frames[0][0, 0]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>부모 아래 오브젝트(부모: 자리·Z 회전·크기·불투명도, 피벗 있음).</summary>
    private static (AnimScene Scene, AnimObject Child, AnimObject Parent) Family(float parentX, float parentY)
    {
        var parent = Sprite(Red, Red);
        parent.PivotX = 1;
        parent.Values[AnimProperty.PositionX] = 10;
        parent.Values[AnimProperty.PositionY] = 5;
        parent.Values[AnimProperty.RotationX] = parentX;
        parent.Values[AnimProperty.RotationY] = parentY;
        parent.Values[AnimProperty.RotationZ] = 90;
        parent.Values[AnimProperty.ScaleX] = 2;
        parent.Values[AnimProperty.ScaleY] = 3;
        parent.Values[AnimProperty.Opacity] = 0.5f;
        var child = Sprite(Blue);
        child.ParentId = parent.Id;
        child.Values[AnimProperty.PositionX] = 4;
        child.Values[AnimProperty.RotationZ] = 30;
        return (new AnimScene { Objects = [parent, child] }, child, parent);
    }

    [Fact]
    public void GlobalPosition_IsPivotInSceneAndRoundTrips()
    {
        var (scene, child, _) = Family(20, 35);
        var pivot = System.Numerics.Vector3.Transform(new(child.PivotX, child.PivotY, 0), scene.WorldMatrix(child, 0));
        var global = scene.GlobalPosition(child, 0);
        Assert.Equal(pivot.X, global.X, 3);
        Assert.Equal(pivot.Y, global.Y, 3);
        Assert.Equal(pivot.Z, global.Z, 3);
        // 장면 자리를 정하면 그 자리에 피벗이 오는 위치 값
        var target = new System.Numerics.Vector3(-7, 12, 3);
        var local = scene.LocalPosition(child, target, 0);
        child.Values[AnimProperty.PositionX] = local.X;
        child.Values[AnimProperty.PositionY] = local.Y;
        child.Values[AnimProperty.PositionZ] = local.Z;
        var moved = System.Numerics.Vector3.Transform(new(child.PivotX, child.PivotY, 0), scene.WorldMatrix(child, 0));
        Assert.Equal(-7, moved.X, 3);
        Assert.Equal(12, moved.Y, 3);
        Assert.Equal(3, moved.Z, 3);
    }

    [Fact]
    public void GlobalRotation_AddsParentZTurnAndRoundTripsThroughTiltedParent()
    {
        // 부모가 Z로만 돌면 Z를 더한 값 그대로(접지 않음)
        var (flat, flatChild, _) = Family(0, 0);
        flatChild.Values[AnimProperty.RotationZ] = 300;
        Assert.Equal(390, flat.GlobalRotation(flatChild, 0).Z, 3);
        Assert.Equal(-90, flat.LocalRotation(flatChild, new(0, 0, 0), 0).Z, 3);

        // 기운 부모: 글로벌로 정한 방향이 다시 읽혀야 한다
        var (scene, child, _) = Family(20, 35);
        var target = new System.Numerics.Vector3(10, -25, 60);
        var local = scene.LocalRotation(child, target, 0);
        child.Values[AnimProperty.RotationX] = local.X;
        child.Values[AnimProperty.RotationY] = local.Y;
        child.Values[AnimProperty.RotationZ] = local.Z;
        var back = scene.GlobalRotation(child, 0);
        Assert.Equal(10, back.X, 2);
        Assert.Equal(-25, back.Y, 2);
        Assert.Equal(60, back.Z, 2);
    }

    [Fact]
    public void GlobalScaleAndOpacity_MultiplyParentsAndRoundTrip()
    {
        var (scene, child, _) = Family(0, 0);
        child.Values[AnimProperty.ScaleX] = 1.5f;
        Assert.Equal(3, scene.GlobalScale(child, 0).X, 3);
        Assert.Equal(3, scene.GlobalScale(child, 0).Y, 3);
        var local = scene.LocalScale(child, new(1, 6), 0);
        Assert.Equal(0.5f, local.X, 3);
        Assert.Equal(2, local.Y, 3);
        Assert.Equal(0.8f, scene.LocalOpacity(child, 0.4f, 0), 3);
        // 부모보다 진하게는 못 함(1에서 멈춤)
        Assert.Equal(1, scene.LocalOpacity(child, 0.9f, 0), 3);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Export_SnapsUnrotatedPicturesToWholePixels(int scale)
    {
        // 반 픽셀 가까이 비킨 그림도 그림으로 만들면 칸에 맞아 크기 그대로·번짐 없이
        var o = Sprite(Red, Blue);
        o.Values[AnimProperty.PositionX] = 3.4f;
        o.Values[AnimProperty.PositionY] = -0.6f;
        var scene = new AnimScene { Objects = [o] };
        var area = AnimRenderer.ContentBounds(scene, snap: true)!.Value;
        Assert.Equal((3, -1, 2, 1), (area.X, area.Y, area.Width, area.Height));
        var image = new PixelImage(area.Width * scale, area.Height * scale);
        AnimRenderer.Render(scene, 0, image, AnimView.Of(area, scale), supersample: 3, snap: true);
        for (int y = 0; y < scale; y++)
            for (int x = 0; x < 2 * scale; x++)
                Assert.Equal(x < scale ? Red : Blue, image[x, y]);
    }

    [Fact]
    public void DocumentChanges_ComeIn_WithPicturesAndChildrenKeptInPlace()
    {
        var p = new SpriteProject(8, 8);
        var top = p.AddLayer(name: "top");
        var cel = new PixelImage(8, 8);
        cel.Set(5, 6, Blue);
        p.SetCel(p.IndexOf(top), 0, cel);
        p.SetLayerPivot(p.IndexOf(top), new Pivot(5.5f / 8, 1 - 6.5f / 8));
        var scene = new AnimScene { Perspective = false };
        scene.Objects.AddRange(AnimProjectImport.FromProject(p));
        var o = scene.Objects.Single(x => x.SourceLayer == "top");
        var dot = new PixelImage(1, 1);
        dot.Set(0, 0, Red);
        var child = new AnimObject { Name = "child", ParentId = o.Id, Frames = [dot], FrameDurations = [100] };
        child.Values[AnimProperty.PositionX] = -3;
        scene.Objects.Add(child);
        // 다른 애니메이션은 위치 키로 옮겨 둠
        scene.SelectAction(scene.AddAction("Walk"));
        o.Set(AnimProperty.PositionX, o.BaseValue(AnimProperty.PositionX) + 1, 0);
        scene.SelectAction(0);
        var canvasPivot = p.GetFramePivot(0);
        var view = new AnimView(1, canvasPivot.X * 8, (1 - canvasPivot.Y) * 8);
        PixelImage Render(int action)
        {
            scene.SelectAction(action);
            var image = new PixelImage(8, 8);
            AnimRenderer.Render(scene, 0, image, view);
            scene.SelectAction(0);
            return image;
        }
        var before = (Render(0), Render(1));

        // 문서에서 피벗만 옮김: 피벗은 따라오고 그림·자식은 두 애니메이션 모두 제자리
        p.SetLayerPivot(p.IndexOf(top), new Pivot(2.5f / 8, 1 - 2.5f / 8));
        Assert.True(scene.UpdateFromSource(o, AnimProjectImport.LayerImage(p, top)));
        Assert.True(Render(0).ContentEquals(before.Item1));
        Assert.True(Render(1).ContentEquals(before.Item2));
        // 여기서 본 피벗을 레이어 피벗으로 되돌리면 문서와 같음
        var back = AnimProjectImport.LayerPivotOf(p, top, o);
        Assert.Equal(p.GetLayerPivot(top, 0).X, back.X, 4);
        Assert.Equal(p.GetLayerPivot(top, 0).Y, back.Y, 4);

        // 문서에 더 그림: 잘라 낸 범위가 넓어져도 문서와 같은 그림
        cel = cel.Clone();
        cel.Set(1, 1, Red);
        p.SetCel(p.IndexOf(top), 0, cel);
        Assert.True(scene.UpdateFromSource(o, AnimProjectImport.LayerImage(p, top)));
        child.Visible = false;
        Assert.True(Render(0).ContentEquals(p.Flatten(0)));
        // 바뀐 것이 없으면 그대로
        Assert.False(scene.UpdateFromSource(o, AnimProjectImport.LayerImage(p, top)));
    }

    [Fact]
    public void ParentOutline_IsSplitAmongTheParts_LikeTheDocument_AndFollowsThem()
    {
        var black = new Color32(0, 0, 0);
        var p = new SpriteProject(12, 12);
        var g = p.AddEmptyParent("Character");
        var head = p.AddPart(g, "Head", 2, 2, new System.Drawing.Point(3, 3));
        var hand = p.AddPart(g, "Hand", 1, 1, new System.Drawing.Point(7, 4));
        var red = new PixelImage(2, 2);
        red.Clear(Red);
        p.SetCel(p.IndexOf(head), 0, red);
        var blue = new PixelImage(1, 1);
        blue.Clear(Blue);
        p.SetCel(p.IndexOf(hand), 0, blue);
        p.SetLayerEffects(p.IndexOf(g), [new OutlineEffect { Color = black, IncludeChildren = true }]);

        var scene = new AnimScene { Perspective = false };
        scene.Objects.AddRange(AnimProjectImport.FromProject(p));
        // 부모 외곽선은 픽셀마다 가장 가까운 부품 그림에 나눠 들어감(사람이 부품마다 그려 넣은 것처럼)
        Assert.Contains(black, scene.Objects.Single(o => o.Name == "Head").Frames[0].Pixels);
        Assert.Contains(black, scene.Objects.Single(o => o.Name == "Hand").Frames[0].Pixels);
        var pivot = p.GetFramePivot(0);
        var view = new AnimView(1, pivot.X * 12, (1 - pivot.Y) * 12);
        PixelImage Render()
        {
            var image = new PixelImage(12, 12);
            AnimRenderer.Render(scene, 0, image, view, snap: true);
            return image;
        }
        // 문서와 같은 모습
        Assert.True(Render().ContentEquals(p.Flatten(0)));
        // 손을 옮기면 외곽선이 따라감(옛 자리 옆은 비고 새 자리 옆에 외곽선)
        var handObject = scene.Objects.Single(o => o.Name == "Hand");
        handObject.Values[AnimProperty.PositionX] = handObject.BaseValue(AnimProperty.PositionX) + 3;
        var moved = Render();
        Assert.Equal(Blue, moved[10, 4]);
        Assert.Equal(black, moved[11, 4]);
        Assert.Equal(0, moved[8, 4].A);

        // 부모를 돌리면 부품에 나뉜 외곽선도 함께 돈다(90°면 칸 수 그대로, 그림 옆에 빈틈 없이)
        handObject.Values[AnimProperty.PositionX] = handObject.BaseValue(AnimProperty.PositionX) - 3;
        var wide = new AnimView(1, 24, 24);
        int Outline(PixelImage image) => image.Pixels.Count(c => c == black);
        var still = new PixelImage(48, 48);
        AnimRenderer.Render(scene, 0, still, wide);
        scene.Objects.Single(o => o.Name == "Character").Values[AnimProperty.RotationZ] = 90;
        var turned = new PixelImage(48, 48);
        AnimRenderer.Render(scene, 0, turned, wide);
        Assert.Equal(Outline(still), Outline(turned));
        Assert.Equal(still.Pixels.Count(c => c.A > 0), turned.Pixels.Count(c => c.A > 0));
    }

    [Fact]
    public void SlashEffect_PaintsWhereTheBladeSwept_FadesAfterItsEnd_AndRoundTrips()
    {
        // 칼: 피벗(손잡이)이 왼쪽 끝, 오른쪽으로 10픽셀 — 0 → 4 프레임에 90° 휘두름
        var blade = new PixelImage(10, 1);
        blade.Clear(Red);
        var sword = new AnimObject { Name = "Sword", PivotX = 0, PivotY = 0.5f };
        sword.Frames.Add(blade);
        sword.Set(AnimProperty.RotationZ, 0, 0);
        sword.Set(AnimProperty.RotationZ, 90, 4);
        var scene = new AnimScene { Perspective = false };
        scene.Objects.Add(sword);
        var fx = new AnimEffect { ObjectId = sword.Id, From = 0, To = 4, Trail = 3, Dither = false, Color = Blue, Edge = Color32.White, Pixel = true };
        scene.Action.Effects.Add(fx);
        var view = new AnimView(1, 20, 20);
        PixelImage Render(double frame)
        {
            var image = new PixelImage(40, 40);
            AnimRenderer.Render(scene, frame, image, view, snap: true);
            return image;
        }
        // 휘두르는 중: 칼날 뒤(지나온 쪽)에 궤적 — 그림 픽셀로 칠하면 비치는 정도가 세 단계(35 · 65 · 100%, 픽셀 아트)
        var mid = Render(2);
        var trail = mid.Pixels.Where(c => c.A > 0 && c != Red).ToList();
        Assert.NotEmpty(trail);
        Assert.All(trail, c => Assert.Contains(c.A, new byte[] { 89, 166, 255 }));
        Assert.Contains(Color32.White, trail);
        // 칼날은 그대로 앞에 보임(궤적은 뒤)
        fx.Enabled = false;
        Assert.Equal(Render(2).Pixels.Count(c => c == Red), mid.Pixels.Count(c => c == Red));
        fx.Enabled = true;
        // 부드럽게(픽셀 칸에 맞추지 않음): 가장자리가 반투명으로 이어지고 칼날은 그대로
        fx.Pixel = false;
        var smooth = Render(2);
        Assert.Contains(smooth.Pixels, c => c.A is > 0 and < 255);
        Assert.Equal(mid.Pixels.Count(c => c == Red), smooth.Pixels.Count(c => c == Red));
        fx.Pixel = true;
        // 끝 프레임 뒤 궤적 길이만큼 지나면 사라짐, 길이는 궤적이 사라질 때까지
        Assert.Equal(8, scene.Length);
        Assert.DoesNotContain(Blue, Render(7.5).Pixels);
        // 그라데이션 띠(머리 → 꼬리): 일반색이 아닌 그라데이션 색이 칠해짐
        var green = new Color32(0, 255, 0);
        fx.Gradient = new EffectColorGradient { Stops = [new Chickxel.Core.Edit.GradientStop(0, green), new Chickxel.Core.Edit.GradientStop(1, green)] };
        Assert.Contains(Render(2).Pixels, c => c.A > 0 && c.G > c.B && c != Red);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + AnimSceneFile.Extension);
        try
        {
            AnimSceneFile.Save(scene, path);
            var back = AnimSceneFile.Load(path).Action.Effects.Single();
            Assert.True(back.Pixel);
            Assert.Equal(green, back.Gradient!.Stops[0].Color);
            Assert.Equal((fx.Id, sword.Id, 0, 4, 3f, false, Blue, Color32.White), (back.Id, back.ObjectId, back.From, back.To, back.Trail, back.Dither, back.Color, back.Edge));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
