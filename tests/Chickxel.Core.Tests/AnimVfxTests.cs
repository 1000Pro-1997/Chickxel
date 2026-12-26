using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>애니메이션 장면의 VFX: 효과 줄과 VFX 오브젝트 — 같은 프레임은 늘 같게, 움직임을 따름, 방출 구간·켜짐, 깊이, 파일 왕복.</summary>
public class AnimVfxTests
{
    private static readonly Color32 Red = new(255, 0, 0);
    private static readonly AnimView View = new(1, 50, 50);

    /// <summary>점 모양에서 초당 30개, 수명 0.5초, 흰 2px(사라지지 않음). <paramref name="speed"/>면 오른쪽으로.</summary>
    private static VfxEffect Dust(double speed = 0, bool world = true, bool loop = true, double duration = 1, string texture = "builtin:pixel") => new()
    {
        Duration = duration,
        Loop = loop,
        Emitters =
        [
            new VfxEmitter
            {
                Rate = 30, Lifetime = new(0.5), Speed = new(speed), Direction = 0, Spread = 0, WorldSpace = world, Texture = texture,
                StartSize = new(1), ColorOverLife = VfxGradient.Solid(Color32.White), StartColor = VfxGradient.Solid(Color32.White),
            },
        ],
    };

    /// <summary>보이지 않는 1px 오브젝트(효과가 붙는 자리 — 파티클만 보이게).</summary>
    private static AnimObject Anchor() => new() { Name = "a", Frames = [new PixelImage(1, 1)], FrameDurations = [100] };

    private static AnimScene Scene(params AnimObject[] objects)
    {
        var scene = new AnimScene { Fps = 10, Perspective = false };
        scene.Objects.AddRange(objects);
        return scene;
    }

    private static PixelImage Render(AnimScene scene, double frame)
    {
        var image = new PixelImage(100, 100);
        AnimRenderer.Render(scene, frame, image, View);
        return image;
    }

    /// <summary>흰(파티클) 픽셀의 x(출력).</summary>
    private static List<int> WhiteXs(PixelImage image)
    {
        var xs = new List<int>();
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.Pixels[y * image.Width + x] == Color32.White) xs.Add(x);
        return xs;
    }

    /// <summary>0 → 10프레임에 x 0 → 40으로 걸어가는 오브젝트에 붙은 먼지.</summary>
    private static (AnimScene Scene, AnimObject Owner, AnimEffect Effect) Walking(bool world = true)
    {
        var owner = Anchor();
        owner.Set(AnimProperty.PositionX, 0, 0);
        owner.Set(AnimProperty.PositionX, 40, 10);
        var scene = Scene(owner);
        var e = new AnimEffect { Kind = AnimEffectKind.Vfx, ObjectId = owner.Id, From = 0, To = 20, Vfx = Dust(world: world) };
        scene.Action.Effects.Add(e);
        return (scene, owner, e);
    }

    [Fact]
    public void SameFrame_IsIdentical_RenderedTwice_AfterSeekingBack_AndFresh()
    {
        var (scene, owner, _) = Walking();
        var first = Render(scene, 8);
        Assert.NotEmpty(WhiteXs(first));
        Assert.Equal(first.Pixels, Render(scene, 8).Pixels);
        _ = Render(scene, 3);
        Assert.Equal(first.Pixels, Render(scene, 8).Pixels);
        // 소수 프레임을 거쳐 앞으로 가도(이어 그리기) 같음
        _ = Render(scene, 5.5);
        Assert.Equal(first.Pixels, Render(scene, 8).Pixels);
        Assert.Equal(first.Pixels, Render(scene.Clone(), 8).Pixels);
        // 키를 바꾸면 맡아 둔 시뮬레이션을 버리고 바뀐 움직임으로
        owner.Set(AnimProperty.PositionX, 0, 10);
        var moved = Render(scene, 8);
        Assert.Equal(Render(scene.Clone(), 8).Pixels, moved.Pixels);
        Assert.NotEqual(first.Pixels, moved.Pixels);
        // 부모를 붙이거나 부모 키를 바꿔도(효과 오브젝트 자신은 그대로)
        var parent = new AnimObject { Name = "p" };
        scene.Objects.Add(parent);
        owner.ParentId = parent.Id;
        parent.Set(AnimProperty.PositionY, 0, 0);
        parent.Set(AnimProperty.PositionY, 20, 10);
        var carried = Render(scene, 8);
        Assert.Equal(Render(scene.Clone(), 8).Pixels, carried.Pixels);
        Assert.NotEqual(moved.Pixels, carried.Pixels);
        parent.Set(AnimProperty.PositionY, -20, 10);
        Assert.Equal(Render(scene.Clone(), 8).Pixels, Render(scene, 8).Pixels);
    }

    [Fact]
    public void Effect_FollowsMovingOwner_WorldParticlesStayBehind()
    {
        // 8프레임: 오브젝트는 x 32, 0.5초(5프레임) 안에 태어난 파티클이 x 12 → 32에 남아 있음
        var xs = WhiteXs(Render(Walking().Scene, 8));
        Assert.NotEmpty(xs);
        Assert.InRange(xs.Min(), 50 + 9, 50 + 16);
        Assert.InRange(xs.Max(), 50 + 30, 50 + 34);
        // 로컬 공간이면 모두 오브젝트와 함께
        var local = WhiteXs(Render(Walking(world: false).Scene, 8));
        Assert.NotEmpty(local);
        Assert.InRange(local.Min(), 50 + 29, 50 + 34);
    }

    [Fact]
    public void Emission_StopsAfterTo_TailRendersUntilTailSeconds()
    {
        var owner = Anchor();
        var scene = Scene(owner);
        // 0~4프레임(0.5초) 방출, 파티클은 오른쪽으로 20px/s
        var e = new AnimEffect { Kind = AnimEffectKind.Vfx, ObjectId = owner.Id, From = 0, To = 4, Vfx = Dust(speed: 20) };
        scene.Action.Effects.Add(e);
        Assert.Equal(0.5, VfxSimulation.TailSeconds(e.Vfx!), 6);
        Assert.Equal(5, e.TailFrames(scene.Fps), 6);
        // 방출 중: 붙은 점에 막 태어난 것
        Assert.Contains(WhiteXs(Render(scene, 4)), x => x <= 51);
        // 끝난 뒤: 새로 태어나지 않음(가장 어린 것도 0.2초 = 4px 감), 남은 것은 보임
        var after = WhiteXs(Render(scene, 7));
        Assert.NotEmpty(after);
        Assert.True(after.Min() >= 52, $"min {after.Min()}");
        Assert.NotEmpty(WhiteXs(Render(scene, 9.5)));
        // 남은 것이 사라지는 시간(5프레임) 뒤로는 그리지 않음 — 길이도 거기까지
        Assert.True(e.VisibleAt(10, scene.Fps));
        Assert.False(e.VisibleAt(10.5, scene.Fps));
        Assert.Empty(WhiteXs(Render(scene, 10.5)));
        Assert.Equal(10, scene.Length);
    }

    [Fact]
    public void VfxObject_ActiveGatesEmission_StartsWhenShown_LengthIncludesTail()
    {
        var o = new AnimObject { Name = "fx", Vfx = Dust(speed: 20) };
        o.Set(AnimProperty.Active, 0, 5);
        var scene = Scene(o);
        // 그림 없는 오브젝트도 파티클을 그림
        Assert.Contains(WhiteXs(Render(scene, 4)), x => x <= 51);
        // 꺼진 뒤: 방출은 멈추고 남은 파티클은 사라질 때까지 보임
        var after = WhiteXs(Render(scene, 7));
        Assert.NotEmpty(after);
        Assert.True(after.Min() >= 52, $"min {after.Min()}");
        Assert.Empty(WhiteXs(Render(scene, 10.5)));
        Assert.Equal((0, 10.0), scene.VfxSpan(o)!.Value);
        Assert.Equal(10, scene.Length);
        // 파티클은 눌러 고를 수 없음
        var quads = AnimRenderer.Layout(scene, 4, View);
        Assert.All(quads, q => Assert.True(q.IsEffect));
        Assert.Null(AnimRenderer.HitTest(quads, 50, 50));

        // 3프레임에 처음 켜지면 거기서 시작, 한 번 효과면 길이(0.3초) + 남는 시간(0.5초) 뒤 끝남
        var late = new AnimObject { Name = "late", Vfx = Dust(loop: false, duration: 0.3), Visible = false };
        late.Set(AnimProperty.Active, 1, 3);
        var lateScene = Scene(late);
        Assert.Equal((3, 11.0), lateScene.VfxSpan(late)!.Value);
        Assert.Equal(11, lateScene.Length);
        Assert.Empty(WhiteXs(Render(lateScene, 2)));
        Assert.NotEmpty(WhiteXs(Render(lateScene, 4)));
    }

    [Fact]
    public void Depth_EffectBehindOrInFrontOfOwner_VfxObjectAtItsOwnDepth()
    {
        var owner = new AnimObject { Name = "body", Frames = [new PixelImage(4, 4)], FrameDurations = [100] };
        owner.Frames[0].Clear(Red);
        var scene = Scene(owner);
        var e = new AnimEffect { Kind = AnimEffectKind.Vfx, ObjectId = owner.Id, From = 0, To = 10, Vfx = Dust() };
        scene.Action.Effects.Add(e);
        int OwnerAt(List<AnimQuad> q) => q.FindIndex(x => !x.IsEffect);
        var behind = AnimRenderer.Layout(scene, 3, View);
        Assert.Equal(2, behind.Count);
        Assert.True(behind[0].IsEffect);
        Assert.Equal(1, OwnerAt(behind));
        // 뒤에 있으면 오브젝트 그림에 가려짐
        Assert.Equal(Red, Render(scene, 3).Pixels[50 * 100 + 50]);
        e.Front = true;
        var front = AnimRenderer.Layout(scene, 3, View);
        Assert.Equal(0, OwnerAt(front));
        Assert.True(front[1].IsEffect);
        Assert.Equal(Color32.White, Render(scene, 3).Pixels[50 * 100 + 50]);

        // VFX 오브젝트: 깊이(z)가 다른 그림 사이에 자기 깊이로
        scene.Action.Effects.Clear();
        var near = new AnimObject { Name = "near", Frames = [new PixelImage(1, 1)], FrameDurations = [100] };
        near.Set(AnimProperty.PositionZ, 10, 0);
        var fx = new AnimObject { Name = "fx", Vfx = Dust() };
        fx.Set(AnimProperty.PositionZ, 5, 0);
        scene.Objects.Insert(0, near);
        scene.Objects.Add(fx);
        var quads = AnimRenderer.Layout(scene, 3, View);
        Assert.Equal(new[] { "body", "fx", "near" }, quads.Select(q => q.Object.Name));
        Assert.True(quads[1].IsEffect);
    }

    [Fact]
    public void Afterimage_CopiesOwnerPicture_LeftBehindWhileMoving()
    {
        var owner = new AnimObject { Name = "body", Frames = [new PixelImage(2, 2)], FrameDurations = [100], PivotX = 1, PivotY = 1 };
        owner.Frames[0].Clear(Red);
        owner.Set(AnimProperty.PositionX, 0, 0);
        owner.Set(AnimProperty.PositionX, 40, 10);
        var scene = Scene(owner);
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = owner.Id, From = 0, To = 20, Vfx = Dust(texture: VfxBuiltinTextures.Actor),
        });
        var image = Render(scene, 8);
        var reds = new List<int>();
        for (int x = 0; x < 100; x++)
            if (image.Pixels[50 * 100 + x].R > 128 && image.Pixels[50 * 100 + x].A > 0) reds.Add(x);
        // 오브젝트(x 32) 뒤로 지나온 자리에 붉은 잔상
        Assert.Contains(reds, x => x < 50 + 25);
        Assert.Contains(reds, x => x >= 50 + 31);
    }

    [Fact]
    public void File_RoundTripsVfxWithEmbeddedTextures()
    {
        var sheet = new PixelImage(2, 2, [Red, Color32.White, new Color32(0, 255, 0), new Color32(0, 0, 255)]);
        var vfx = Dust(texture: "tex1");
        vfx.Textures.Add(VfxTexture.FromFrames("tex1", "Mine", [sheet]));
        var owner = Anchor();
        var child = new AnimObject { Name = "fx", ParentId = owner.Id, Vfx = vfx, VfxAssetId = "asset-2", VfxSeed = 3 };
        var scene = Scene(owner, child);
        scene.Action.Effects.Add(new AnimEffect
        {
            Kind = AnimEffectKind.Vfx, ObjectId = owner.Id, From = 2, To = 9, Front = true, Vfx = vfx, VfxAssetId = "asset-1", Seed = 7,
            OffsetX = 1.5, OffsetY = -2, FollowRotation = false,
        });
        var back = AnimSceneFile.FromJson(AnimSceneFile.ToJson(scene));
        var e = back.Action.Effects.Single();
        Assert.Equal(AnimEffectKind.Vfx, e.Kind);
        Assert.Equal((2, 9, true, "asset-1", 7, 1.5, -2.0, false), (e.From, e.To, e.Front, e.VfxAssetId, e.Seed, e.OffsetX, e.OffsetY, e.FollowRotation));
        Assert.Equal("tex1", e.Vfx!.Emitters.Single().Texture);
        Assert.True(e.Vfx.Textures.Single().Sheet.ContentEquals(sheet));
        var o = back.Find(child.Id)!;
        Assert.Equal(("asset-2", 3, owner.Id), (o.VfxAssetId, o.VfxSeed, o.ParentId));
        Assert.True(o.Vfx!.Textures.Single().Sheet.ContentEquals(sheet));
        Assert.Empty(o.Frames);
        // 읽은 장면도 같은 그림
        Assert.Equal(Render(scene, 6).Pixels, Render(back, 6).Pixels);
        // 사본은 효과를 나눠 씀(바꿔 넣어 고침)
        Assert.Same(child.Vfx, child.Clone().Vfx);
    }

    [Fact]
    public void OldFile_WithoutVfx_Loads_AndDropsTheOldSlashTrail()
    {
        var sword = new AnimObject { Name = "Sword", Frames = [new PixelImage(3, 1)], FrameDurations = [100] };
        var scene = Scene(sword);
        scene.Action.Effects.Add(new AnimEffect { ObjectId = sword.Id, From = 0, To = 4 });
        var json = AnimSceneFile.ToJson(scene);
        // 예전 파일: VFX 칸이 아예 없음
        string[] added = ["vfx", "vfxAssetId", "seed", "offsetX", "offsetY", "followRotation"];
        foreach (var node in json["objects"]!.AsArray().Concat(json["actions"]!.AsArray().SelectMany(a => a!["effects"]!.AsArray())))
            foreach (var key in added) node!.AsObject().Remove(key);
        // 예전 베기 궤적(없어진 효과 종류)은 빼고 읽는다
        json["actions"]![0]!["effects"]![0]!["kind"] = "Slash";
        var back = AnimSceneFile.FromJson(json);
        Assert.Empty(back.Action.Effects);
        Assert.Null(back.Objects.Single().Vfx);
    }
}
