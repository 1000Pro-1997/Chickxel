using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Tests;

/// <summary>기본 동작 라이브러리·방향별 걷기 시트·사람 뼈대 맞추기(<see cref="HumanoidRetarget"/>).</summary>
public class MotionLibraryTests
{
    private static readonly ModelRenderSettings Small = new() { Width = 32, Height = 32, Yaw = 0, Pitch = 30, Supersample = 1, HardAlpha = true };

    private static ModelFrameOptions Cycle(int frames, int directions = 1) => new() { Mode = ModelFrameMode.Animation, CycleFrames = frames, Directions = directions };

    /// <summary>목록의 모든 동작이 파일에 들어 있고(이름이 같고), 경고 없이 읽히며, 화면 이름이 있다.</summary>
    [Fact]
    public void EveryListedMotionIsInTheLibrary()
    {
        var ids = MotionLibrary.Groups.SelectMany(g => g).ToList();
        Assert.Equal(ids.Order(), MotionLibrary.Mannequin.Animations.Select(a => a.Name).Order());
        Assert.Empty(MotionLibrary.Mannequin.Warnings);
        Assert.All(ids, id => Assert.NotEqual(id, MotionLibrary.DisplayName(id)));
        foreach (var id in new[] { "Idle", "Walk", "WalkProud", "Run", "Sprint", "Sneak", "Carry", "ZombieWalk", "Swim", "Push" })
            Assert.True(ModelFrames.Loops(MotionLibrary.MannequinWith(id), 0), id);
        // 준비 자세로 돌아오는 공격도 되풀이가 아니다.
        foreach (var id in new[] { "Death", "Slash", "Punch", "Cast", "PickUp" }) Assert.False(ModelFrames.Loops(MotionLibrary.MannequinWith(id), 0), id);
    }

    /// <summary>되풀이인지 모르는 파일: 높이가 제자리로 돌아오지 않으면 되풀이가 아니라 마지막 자세까지 뽑는다.</summary>
    [Fact]
    public void RisingWithoutReturningIsNotALoop()
    {
        ModelScene Lift(float end) => new()
        {
            Nodes = [new ModelNode { Name = "Box" }], Roots = [0], Meshes = [],
            Animations = [new ModelAnimation { Name = "up", Channels = [new AnimationChannel { Node = 0, Path = AnimationPath.Translation, Times = [0, 1], Values = [0, 0, 0, 0, end, 0] }] }],
        };
        Assert.Equal(1f, ModelFrames.Plan(Lift(1), Cycle(8))[^1].Time, 4);
        Assert.Equal(0.875f, ModelFrames.Plan(Lift(0), Cycle(8))[^1].Time, 4);
    }

    /// <summary>장 수로 나눌 때는 (꺼져 있는) 최대 프레임 수가 끼어들지 않는다.</summary>
    [Fact]
    public void CycleFramesIgnoreTheFrameLimit() => Assert.Equal(8, ModelFrames.Plan(MotionLibrary.MannequinWith("Walk"), Cycle(8) with { MaxFrames = 4 }).Count);

    /// <summary>움직이는 뼈가 적어도 이름이 모두 맞으면 키를 그대로 옮긴다(정지한 뼈까지 센 구실 수에 밀려 쉬는 자세 계산으로 가지 않음).</summary>
    [Fact]
    public void FewAnimatedBonesWithMatchingNamesStillCopyKeys()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        int thigh = At(source, "thigh_l");
        var key = source.Animations[0].Channels.Single(c => c.Node == thigh);
        var few = ModelAnimationImport.WithAnimations(source, [new ModelAnimation { Name = "few", Channels = [key] }]);
        var copied = Assert.Single(ModelAnimationImport.Attach(Rerolled(source, "upperarm_l"), few, "few").Scene.Animations[^1].Channels);
        Assert.Same(key.Values, copied.Values);
    }

    /// <summary>뼈 이름이 모두 같아도 로컬 축이 다르면 기본 동작은 쉬는 자세를 맞춰 옮긴다 — 팔이 원본과 같은 쪽을 가리킨다.</summary>
    [Fact]
    public void BuiltInMotionsHandleSameNamesWithDifferentAxes()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        var target = Rerolled(source, "upperarm_l");
        var scene = MotionLibrary.Attach(target, "Walk").Scene;
        int a = At(source, "lowerarm_l"), b = At(source, "upperarm_l");
        Assert.Equal("Walk 2", scene.Animations[^1].Name);
        Assert.Equal("Walk", scene.Animations[^1].TagName);
        // 이름이 겹쳐도 방향 태그는 플레이 테스트가 찾는 이름
        var sheet = ModelFrames.Render(scene, new ModelRenderSettings { Width = 16, Height = 16, Yaw = 0 }, new ModelFrameOptions { Mode = ModelFrameMode.Animation, Animation = scene.Animations.Count - 1, CycleFrames = 2, Directions = 4 });
        Assert.Equal(["walk_down", "walk_left", "walk_up", "walk_right"], sheet.Tags.Select(t => t.Name));
        for (int k = 0; k < 6; k++)
        {
            float t = source.Animations[0].Duration * k / 6;
            var (got, want) = (ModelPose.NodeWorlds(scene, scene.Animations.Count - 1, t), ModelPose.NodeWorlds(source, 0, t));
            var (g, w) = (Vector3.Normalize(got[a].Translation - got[b].Translation), Vector3.Normalize(want[a].Translation - want[b].Translation));
            Assert.True(Vector3.Dot(g, w) > 0.9999f, $"{k}: {g} {w}");
        }
    }

    /// <summary>사람 뼈대가 아니면(이름 하나가 우연히 맞아도) 기본 동작을 붙이지 않는다.</summary>
    [Fact]
    public void BuiltInMotionsNeedAHumanoid()
        => Assert.Throws<InvalidDataException>(() => MotionLibrary.Attach(new ModelScene { Nodes = [new ModelNode { Name = "Head" }], Roots = [0], Meshes = [] }, "Slash"));

    /// <summary>엉덩이·팔·다리가 행렬로 놓여 키를 받을 수 없으면 붙이지 않는다(손가락만 움직이는 걷기가 되지 않게).</summary>
    [Fact]
    public void BuiltInMotionsNeedMovableLimbs()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        int shin = At(source, "calf_l");
        var nodes = source.Nodes.Select((n, i) => i != shin ? n : new ModelNode
        {
            Name = n.Name, Parent = n.Parent, Children = n.Children,
            Matrix = Matrix4x4.CreateFromQuaternion(n.Rotation) * Matrix4x4.CreateTranslation(n.Translation),
        }).ToList();
        var stuck = new ModelScene { Nodes = nodes, Roots = source.Roots, Meshes = source.Meshes, Materials = source.Materials, Skins = source.Skins };
        Assert.Throws<InvalidDataException>(() => MotionLibrary.Attach(stuck, "Walk"));
    }

    /// <summary>뿌리 노드의 회전이 보조 부모로 옮겨진 뼈대: 이름이 같아도 그대로 베끼지 않아 몸이 눕지 않는다.</summary>
    [Fact]
    public void BuiltInMotionsIgnoreTheLibrarysRootRotation()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        int root = At(source, "root");
        var old = source.Nodes[root];
        var nodes = source.Nodes.Select((n, i) => i != root ? n : new ModelNode { Name = n.Name, Parent = source.Nodes.Count, Children = n.Children, Scale = n.Scale }).ToList();
        nodes.Add(new ModelNode { Name = "Holder", Parent = old.Parent, Children = [root], Translation = old.Translation, Rotation = old.Rotation });
        if (old.Parent >= 0) nodes[old.Parent] = new ModelNode { Name = nodes[old.Parent].Name, Parent = nodes[old.Parent].Parent, Children = [source.Nodes.Count], Rotation = nodes[old.Parent].Rotation, Translation = nodes[old.Parent].Translation };
        var target = new ModelScene { Nodes = nodes, Roots = [.. source.Roots.Select(r => r == root ? source.Nodes.Count : r)], Meshes = source.Meshes, Materials = source.Materials, Skins = source.Skins };
        var scene = MotionLibrary.Attach(target, "Walk").Scene;
        int head = At(source, "Head"), hips = At(source, "pelvis");
        var (got, want) = (ModelPose.NodeWorlds(scene, 0, 0.3f), ModelPose.NodeWorlds(source, 0, 0.3f));
        Assert.True(Vector3.Dot(Vector3.Normalize(got[head].Translation - got[hips].Translation), Vector3.Normalize(want[head].Translation - want[hips].Translation)) > 0.999f);
    }

    /// <summary>한 번 하고 처음 자세로 돌아오는 공격: 끝 자세(첫 장과 같음)를 뽑지 않아 두 장이어도 서로 다르고, 태그는 되풀이가 아니다.</summary>
    [Fact]
    public void ReturningAttackSkipsTheDuplicateLastPose()
    {
        var scene = MotionLibrary.MannequinWith("Slash");
        Assert.Equal(scene.Animations[0].Duration / 2, ModelFrames.Plan(scene, Cycle(2))[1].Time, 4);
        var anim = ModelFrames.Render(scene, Small, Cycle(2, 2));
        Assert.NotEqual(anim.Images[0].Pixels, anim.Images[1].Pixels);
        Assert.False(anim.Tags[0].Loop);
    }

    /// <summary>방향 이름은 몸이 보는 쪽에서 잰다: +X를 보는 캐릭터는 카메라 0°에서 화면 오른쪽(right)을 본다.</summary>
    [Fact]
    public void DirectionNamesFollowTheCharactersFront()
    {
        var side = OtherSkeleton(MathF.PI / 2, 1);
        Assert.Equal(90, HumanoidRetarget.FacingOf(side)!.Value, 1);
        Assert.Equal("right", ModelFrames.DirectionName(ModelFrames.ViewYaw(side, 0)));
        Assert.Equal("down", ModelFrames.DirectionName(ModelFrames.ViewYaw(side, 90)));
        Assert.Equal("down", ModelFrames.DirectionName(ModelFrames.ViewYaw(MotionLibrary.Mannequin, 0)));
        Assert.Equal("023", ModelFrames.DirectionName(22.5f));
        Assert.Equal("down", ModelFrames.DirectionName(ModelFrames.ViewYaw(OtherSkeleton(14 * MathF.PI / 180, 1), 14)));
    }

    /// <summary>계단 키는 다른 뼈대로 옮겨도 바뀌기 직전까지 그대로다.</summary>
    [Fact]
    public void RetargetKeepsStepKeys()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        int arm = At(source, "upperarm_l");
        var q = source.Nodes[arm].Rotation;
        var r = q * Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        var step = ModelAnimationImport.WithAnimations(source, [new ModelAnimation
        {
            Name = "step", Channels = [new AnimationChannel { Node = arm, Path = AnimationPath.Rotation, Interpolation = AnimationInterpolation.Step, Times = [0, 1], Values = [q.X, q.Y, q.Z, q.W, r.X, r.Y, r.Z, r.W] }],
        }]);
        var target = OtherSkeleton(0, 1);
        var scene = ModelAnimationImport.Attach(target, step, "step").Scene;
        Vector3 Arm(float t)
        {
            var w = ModelPose.NodeWorlds(scene, 0, t);
            return Vector3.Normalize(w[At(target, "LeftForeArm")].Translation - w[At(target, "LeftArm")].Translation);
        }
        Assert.True(Vector3.Dot(Arm(0), Arm(0.998f)) > 0.99999f);
        Assert.True(Vector3.Dot(Arm(0), Arm(0.99998f)) > 0.99999f);
        Assert.True(Vector3.Dot(Arm(0), Arm(1)) < 0.9f);
    }

    /// <summary>고른 장 수로 나눠도 끝 시각에서 한 번에 바뀌는 자세가 마지막 장에 들어간다(0.9초는 반올림하면 끝에 못 미침).</summary>
    [Fact]
    public void FixedFrameCountReachesTheLastKey()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        int arm = At(source, "upperarm_l");
        var q = source.Nodes[arm].Rotation;
        var r = q * Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        var scene = ModelAnimationImport.WithAnimations(source, [new ModelAnimation
        {
            Name = "step", Channels = [new AnimationChannel { Node = arm, Path = AnimationPath.Rotation, Interpolation = AnimationInterpolation.Step, Times = [0, 0.9f], Values = [q.X, q.Y, q.Z, q.W, r.X, r.Y, r.Z, r.W] }],
        }]);
        var frames = ModelFrames.Plan(scene, new ModelFrameOptions { Mode = ModelFrameMode.Animation, CycleFrames = 4 });
        Assert.Equal(0.9f, frames[^1].Time);
    }

    /// <summary>한 뼈의 로컬 축만 90° 돌린 같은 모습의 뼈대(자식은 제자리에 있게 되돌림).</summary>
    private static ModelScene Rerolled(ModelScene scene, string bone)
    {
        int at = At(scene, bone);
        var roll = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), MathF.PI / 2);
        var back = Quaternion.Inverse(roll);
        var nodes = scene.Nodes.Select((n, i) => i == at ? Copy(n, n.Translation, n.Rotation * roll)
            : n.Parent == at ? Copy(n, Vector3.Transform(n.Translation, back), back * n.Rotation) : n).ToList();
        return new ModelScene { Name = scene.Name, Nodes = nodes, Roots = scene.Roots, Meshes = scene.Meshes, Materials = scene.Materials, Skins = scene.Skins, Animations = scene.Animations };

        static ModelNode Copy(ModelNode n, Vector3 t, Quaternion r) => new()
        {
            Name = n.Name, Parent = n.Parent, Children = n.Children, Translation = t, Rotation = r, Scale = n.Scale, Mesh = n.Mesh, Skin = n.Skin,
        };
    }

    /// <summary>8방향 × 8장: 방향끼리 모인 64장, 방향마다 같은 시각에서 시작하고, 태그·시트 줄이 방향과 맞으며, 한 방향의 길이 합은 동작 길이와 같다.</summary>
    [Fact]
    public void EightDirectionWalkIsTaggedPerDirection()
    {
        var scene = MotionLibrary.MannequinWith("Walk");
        var anim = ModelFrames.Render(scene, Small, Cycle(8, 8));
        Assert.Equal(64, anim.FrameCount);
        Assert.Equal(["walk_down", "walk_down_left", "walk_left", "walk_up_left", "walk_up", "walk_up_right", "walk_right", "walk_down_right"], anim.Tags.Select(t => t.Name));
        Assert.All(anim.Tags, t => Assert.Equal((8, true), (t.Count, t.Loop)));
        Assert.Equal((int)Math.Round(1000 * scene.Animations[0].Duration), anim.DurationsMs.Take(8).Sum());

        var frames = ModelFrames.Plan(scene, Cycle(8, 8));
        for (int d = 0; d < 8; d++) Assert.Equal((45f * d, 0f, d), (frames[d * 8].YawOffset, frames[d * 8].Time, frames[d * 8].Direction));
        // 되풀이 동작은 끝 시각(첫 자세와 같음)을 뽑지 않는다.
        Assert.True(frames[7].Time < scene.Animations[0].Duration - 0.01f);

        var project = SpriteProject.FromFrames(anim.Images, anim.DurationsMs, "walk", anim.Tags);
        Assert.Equal(8, project.Tags.Count);
        // 플레이 테스트가 이름만 보고 네 방향 걷기를 찾는다
        foreach (var facing in Enum.GetValues<Play.Facing>())
            Assert.Equal(new Play.AnimationChoice("walk_" + Play.AnimationSelector.DirectionName(facing), false), Play.AnimationSelector.Resolve(["walk"], facing, n => project.Tags.Any(t => t.Name == n)));
        Assert.Equal((GridOrder.ByPartTag, SheetGrid.Columns, 8), (project.Export.Common.Order, project.Export.Common.Grid, project.Export.Common.GridCount));
        Assert.Equal(8, project.Tags.Select(t => t.Color).Distinct().Count());
        Assert.False(project.History.CanUndo);
    }

    /// <summary>여러 방향을 한꺼번에 그린 줄은 그 방향만 따로 그린 것과 픽셀까지 같다(명암 흔들림 막기·선 지우기가 방향을 넘어 섞이지 않음).</summary>
    [Fact]
    public void EachDirectionMatchesASeparateRender()
    {
        var scene = MotionLibrary.MannequinWith("Walk");
        var settings = Small with { ShadeSteps = 3, StableShading = true, StableLines = true, OutlineOuter = true, OutlineInner = true };
        var fit = ModelFrames.Fit(ModelFrames.Pose(scene, ModelFrames.Plan(scene, Cycle(6))));
        var all = ModelFrames.Render(scene, settings, Cycle(6, 4), fit: fit);
        for (int d = 0; d < 4; d++)
        {
            var one = ModelFrames.Render(scene, settings with { Yaw = 90 * d }, Cycle(6), fit: fit);
            for (int i = 0; i < 6; i++) Assert.Equal(one.Images[i].Pixels, all.Images[d * 6 + i].Pixels);
        }
    }

    /// <summary>한 번 하는 동작은 마지막 자세까지 뽑는다.</summary>
    [Fact]
    public void OneShotMotionEndsOnItsLastPose()
    {
        var scene = MotionLibrary.MannequinWith("Death");
        var frames = ModelFrames.Plan(scene, Cycle(6));
        Assert.Equal(scene.Animations[0].Duration, frames[^1].Time, 4);
        Assert.False(ModelFrames.Render(scene, Small, Cycle(6, 2)).Tags[0].Loop);
    }

    /// <summary>앞으로 나아가는 걷기는 '제자리'로 처음·끝의 수평 자리가 같아지고, 들썩임은 남는다.</summary>
    [Fact]
    public void InPlaceRemovesTravelButKeepsTheBob()
    {
        var walk = MotionLibrary.MannequinWith("Walk");
        int hips = HumanoidRetarget.HipsOf(walk)!.Value;
        var clip = walk.Animations[0];
        var move = clip.Channels.Single(c => c.Node == hips && c.Path == AnimationPath.Translation);
        // 골반 로컬이 어느 축이든 월드 앞쪽으로 1.5m 나아가게 이동 키를 고친다.
        Assert.True(Matrix4x4.Invert(ModelPose.NodeWorlds(walk)[walk.Nodes[hips].Parent], out var inverse));
        var forward = Vector3.TransformNormal(new Vector3(0, 0, 1.5f), inverse);
        var values = (float[])move.Values.Clone();
        for (int k = 0; k < move.Times.Length; k++)
            for (int c = 0; c < 3; c++) values[k * 3 + c] += forward[c] * move.Times[k] / clip.Duration;
        var travelling = ModelAnimationImport.WithAnimations(walk,
            [new ModelAnimation { Name = "Walk", Channels = [.. clip.Channels.Where(c => c != move), new AnimationChannel { Node = hips, Path = AnimationPath.Translation, Times = move.Times, Values = values }] }]);

        Assert.Equal(1.5f, ModelFrames.Travel(travelling, 0).Length(), 2);
        Assert.True(ModelFrames.Travel(walk, 0).Length() < 0.02f);
        var still = ModelFrames.Render(walk, Small, Cycle(8) with { InPlace = true });
        var fixedWalk = ModelFrames.Render(travelling, Small, Cycle(8) with { InPlace = true });
        int different = Enumerable.Range(0, 8).Sum(i => still.Images[i].Pixels.Zip(fixedWalk.Images[i].Pixels).Count(p => p.First != p.Second));
        Assert.True(different < 8 * 12, $"{different} pixels differ");
        Assert.True(ModelFrames.Render(travelling, Small, Cycle(8)).Images[0].GetOpaqueBounds().Width < still.Images[0].GetOpaqueBounds().Width);
    }

    /// <summary>방향 수를 곱해 너무 큰 요청은 그리기 전에 막는다.</summary>
    [Fact]
    public void TooLargeRequestsAreRefusedBeforeDrawing()
    {
        var scene = MotionLibrary.MannequinWith("Walk");
        Assert.Throws<InvalidDataException>(() => ModelFrames.Render(scene, Small with { Width = 2048, Height = 2048 }, Cycle(64, 16)));
        Assert.False(ModelFrames.TooLarge(128, 128, 96));
    }

    [Theory]
    [InlineData("mixamorig:LeftUpLeg", "thigh.l")]
    [InlineData("mixamorig1:RightLeg", "shin.r")]
    [InlineData("thigh_l", "thigh.l")]
    [InlineData("calf_r", "shin.r")]
    [InlineData("LeftForeArm", "forearm.l")]
    [InlineData("lowerarm_r", "forearm.r")]
    [InlineData("LeftArm", "upperarm.l")]
    [InlineData("LeftShoulder", "clavicle.l")]
    [InlineData("UpperLeg.L", "thigh.l")]
    [InlineData("LeftHandIndex2", "index2.l")]
    [InlineData("middle_03_r", "middle3.r")]
    [InlineData("LeftToeBase", "toe.l")]
    [InlineData("ball_r", "toe.r")]
    [InlineData("pelvis", "hips")]
    [InlineData("Spine2", "spine")]
    [InlineData("Head", "head")]
    [InlineData("HeadTop_End", null)]
    [InlineData("upperarm_twist_01_l", null)]
    [InlineData("Armature", null)]
    [InlineData("LeftHandIndex4", null)]
    // 조종용 뼈는 팔다리가 아니다
    [InlineData("LegIK.L", null)]
    [InlineData("FootIK_R", null)]
    [InlineData("IKHand_L", null)]
    [InlineData("ik_foot_l", null)]
    [InlineData("KneePole.L", null)]
    [InlineData("upper_arm_fk.R", null)]
    [InlineData("MCH-thigh.L", null)]
    [InlineData("CTRL_Hand_R", null)]
    // 여러 도구의 이름
    [InlineData("DEF-thigh.L", "thigh.l")]
    [InlineData("DEF-upper_arm.R", "upperarm.r")]
    [InlineData("DEF-upper_arm.L.001", null)]
    [InlineData("DEF-spine.001", "spine")]
    [InlineData("Bip01 L Thigh", "thigh.l")]
    [InlineData("Bip001 R UpperArm", "upperarm.r")]
    [InlineData("Bip01 Pelvis", "hips")]
    [InlineData("J_Bip_C_Hips", "hips")]
    [InlineData("J_Bip_L_LowerLeg", "shin.l")]
    [InlineData("J_Bip_R_Index1", "index1.r")]
    [InlineData("L_Hip", "thigh.l")]
    [InlineData("L_Knee", "shin.l")]
    [InlineData("R_Elbow", "forearm.r")]
    [InlineData("leftarm", "upperarm.l")]
    public void BoneRolesComeFromNames(string name, string? role) => Assert.Equal(role, HumanoidRetarget.RoleOf(name));

    /// <summary>
    /// 이름·로컬 축·쉬는 자세(팔을 아래로 내림)·보는 쪽·크기가 모두 다르고 위팔에 꼬임 뼈가 낀 뼈대에 걷기를 옮기면,
    /// 팔·다리 마디가 뻗은 쪽이 원본(보는 쪽만큼 돌린 것)과 모든 시각에 같다.
    /// </summary>
    [Fact]
    public void RetargetKeepsLimbDirectionsAcrossDifferentSkeletons()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        var target = OtherSkeleton(MathF.PI / 2, 0.4f);
        var result = ModelAnimationImport.Attach(target, source, "Walk");
        Assert.Equal(1, result.Added);
        Assert.NotEmpty(result.Warnings);
        var turn = Matrix4x4.CreateRotationY(MathF.PI / 2);
        (string, string, string, string)[] limbs =
        [
            ("LeftArm", "LeftForeArm", "upperarm_l", "lowerarm_l"), ("LeftForeArm", "LeftHand", "lowerarm_l", "hand_l"),
            ("RightArm", "RightForeArm", "upperarm_r", "lowerarm_r"), ("LeftUpLeg", "LeftLeg", "thigh_l", "calf_l"),
            ("RightUpLeg", "RightLeg", "thigh_r", "calf_r"), ("RightLeg", "RightFoot", "calf_r", "foot_r"),
        ];
        float duration = source.Animations[0].Duration;
        for (int k = 0; k <= 10; k++)
        {
            var t = ModelPose.NodeWorlds(result.Scene, 0, duration * k / 10);
            var s = ModelPose.NodeWorlds(source, 0, duration * k / 10);
            foreach (var (a, b, c, d) in limbs)
            {
                var got = Vector3.Normalize(t[At(target, b)].Translation - t[At(target, a)].Translation);
                var want = Vector3.Normalize(Vector3.TransformNormal(s[At(source, d)].Translation - s[At(source, c)].Translation, turn));
                Assert.True(Vector3.Dot(got, want) > MathF.Cos(0.6f * MathF.PI / 180), $"{a} at {k}: {MathF.Acos(Math.Clamp(Vector3.Dot(got, want), -1, 1)) * 180 / MathF.PI:0.00} deg");
            }
        }
        // 골반 들썩임은 다리 길이 비만큼 줄어든다.
        var hips = Enumerable.Range(0, 11).Select(k => ModelPose.NodeWorlds(result.Scene, 0, duration * k / 10)[At(target, "Hips")].M42).ToList();
        Assert.InRange(hips.Max() - hips.Min(), 0.001f, 0.05f);
    }

    /// <summary>이름을 바꾸고 뼈를 더해도 종아리가 원본과 같은 쪽으로 움직이는지.</summary>
    private static void AssertLegsFollow(ModelScene target, string thigh, string shin, string foot, string arm, string forearm)
    {
        var source = MotionLibrary.MannequinWith("Walk");
        Assert.True(HumanoidRetarget.CanPose(target));
        var scene = MotionLibrary.Attach(target, "Walk").Scene;
        for (int k = 0; k < 5; k++)
        {
            float t = source.Animations[0].Duration * k / 5;
            var (got, want) = (ModelPose.NodeWorlds(scene, 0, t), ModelPose.NodeWorlds(source, 0, t));
            foreach (var (a, b, c, d) in new[] { (thigh, shin, "thigh_l", "calf_l"), (shin, foot, "calf_l", "foot_l"), (arm, forearm, "upperarm_l", "lowerarm_l") })
            {
                var g = Vector3.Normalize(got[At(target, b)].Translation - got[At(target, a)].Translation);
                var w = Vector3.Normalize(want[At(source, d)].Translation - want[At(source, c)].Translation);
                Assert.True(Vector3.Dot(g, w) > 0.9999f, $"{a} {k}: {g} {w}");
            }
        }
    }

    private static ModelScene Renamed(ModelScene scene, Func<string, string> name, params (string Name, string Parent)[] extra)
    {
        var nodes = scene.Nodes.Select(n => new ModelNode { Name = name(n.Name), Parent = n.Parent, Children = [.. n.Children], Translation = n.Translation, Rotation = n.Rotation, Scale = n.Scale }).ToList();
        foreach (var (added, parent) in extra)
        {
            int p = nodes.FindIndex(n => n.Name == parent);
            nodes[p] = new ModelNode { Name = nodes[p].Name, Parent = nodes[p].Parent, Children = [.. nodes[p].Children, nodes.Count], Translation = nodes[p].Translation, Rotation = nodes[p].Rotation, Scale = nodes[p].Scale };
            nodes.Add(new ModelNode { Name = added, Parent = p, Translation = new(0.3f, 0.1f, 0.2f) });
        }
        return new ModelScene { Name = "renamed", Nodes = nodes, Roots = scene.Roots, Meshes = [] };
    }

    /// <summary>뿌리 가까이에 이름이 비슷한 뼈(베낀 것·조종용)가 있어도 몸에서 이어진 진짜 팔다리에 붙인다.</summary>
    [Fact]
    public void LooseBonesWithLimbNamesAreNotPicked()
        => AssertLegsFollow(Renamed(OtherSkeleton(0, 1), n => n, ("LegIK.L", "Hips"), ("Leg.L", "Hips"), ("Foot.L", "Hips"), ("UpperArm.L", "Hips"), ("LeftLegTarget", "Hips")), "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftArm", "LeftForeArm");

    /// <summary>골반 이름이 없는 Rigify식 뼈대: 두 허벅지가 매달린 척추 맨 아래가 골반이다.</summary>
    [Fact]
    public void RigifyNamesWorkWithoutAPelvis()
    {
        var names = new Dictionary<string, string>
        {
            ["Hips"] = "DEF-spine", ["Spine"] = "DEF-spine.001", ["Spine1"] = "DEF-spine.002", ["Neck"] = "DEF-neck", ["Head"] = "DEF-head",
            ["LeftShoulder"] = "DEF-shoulder.L", ["LeftArm"] = "DEF-upper_arm.L", ["LeftArmTwist"] = "DEF-upper_arm.L.001", ["LeftForeArm"] = "DEF-forearm.L", ["LeftHand"] = "DEF-hand.L",
            ["RightShoulder"] = "DEF-shoulder.R", ["RightArm"] = "DEF-upper_arm.R", ["RightForeArm"] = "DEF-forearm.R", ["RightHand"] = "DEF-hand.R",
            ["LeftUpLeg"] = "DEF-thigh.L", ["LeftLeg"] = "DEF-shin.L", ["LeftFoot"] = "DEF-foot.L", ["RightUpLeg"] = "DEF-thigh.R", ["RightLeg"] = "DEF-shin.R", ["RightFoot"] = "DEF-foot.R",
        };
        var target = Renamed(OtherSkeleton(0, 1), n => names[n], ("thigh_ik.L", "DEF-spine"), ("ORG-shin.L", "DEF-spine"));
        Assert.Equal(At(target, "DEF-spine"), HumanoidRetarget.HipsOf(target));
        AssertLegsFollow(target, "DEF-thigh.L", "DEF-shin.L", "DEF-foot.L", "DEF-upper_arm.L", "DEF-forearm.L");
    }

    /// <summary>관절 이름으로만 부르는 뼈대(L_Collar · L_Shoulder · L_Elbow, L_Hip · L_Knee): 팔꿈치 위의 어깨가 위팔이다.</summary>
    [Fact]
    public void JointNamedSkeletonsWork()
    {
        string Name(string n)
        {
            string side = n.StartsWith("Left") ? "L_" : n.StartsWith("Right") ? "R_" : "";
            return side + n.Replace("Left", "").Replace("Right", "") switch
            {
                "Hips" => "Pelvis", "Shoulder" => "Collar", "Arm" => "Shoulder", "ArmTwist" => "Roll", "ForeArm" => "Elbow", "Hand" => "Wrist", "UpLeg" => "Hip", "Leg" => "Knee", "Foot" => "Ankle", var other => other,
            };
        }
        AssertLegsFollow(Renamed(OtherSkeleton(0, 1), Name), "L_Hip", "L_Knee", "L_Ankle", "L_Shoulder", "L_Elbow");
    }

    /// <summary>자세 하나뿐인(길이 0) 애니메이션은 몇 장으로 나눠도 방향마다 한 장이다.</summary>
    [Fact]
    public void SinglePoseClipsGiveOneFramePerDirection()
    {
        var scene = new ModelScene
        {
            Nodes = [new ModelNode { Name = "Box" }], Roots = [0], Meshes = [],
            Animations = [new ModelAnimation { Name = "pose", Channels = [new AnimationChannel { Node = 0, Path = AnimationPath.Rotation, Times = [0], Values = [0, 0, 0, 1] }] }],
        };
        var frames = ModelFrames.Plan(scene, Cycle(8, 8));
        Assert.Equal(8, frames.Count);
        Assert.Equal(8, frames.Select(f => f.Direction).Distinct().Count());
        Assert.Single(ModelFrames.Plan(scene, Cycle(0)));
    }

    /// <summary>가져오기 창의 처음 값과 애니메이션 프리셋은 제자리에서 움직인다.</summary>
    [Fact]
    public void AnimationPresetsStayInPlace()
    {
        Assert.True(ModelPresets.Standard.Frames.InPlace);
        Assert.All(ModelPresets.BuiltIns.Where(p => p.Frames.Mode == ModelFrameMode.Animation), p => Assert.True(p.Frames.InPlace, p.Name));
    }

    /// <summary>뼈 이름이 같은 파일은 예전처럼 키를 그대로 옮긴다(이름이 더 많이 맞음).</summary>
    [Fact]
    public void SameNamedSkeletonsStillCopyKeys()
    {
        var source = MotionLibrary.MannequinWith("Walk");
        var result = ModelAnimationImport.Attach(source, source, "copy");
        Assert.Equal(result.SourceBones, result.MatchedBones);
        Assert.Equal(source.Animations[0].Channels.Count(c => c.Path == AnimationPath.Rotation), result.Scene.Animations[1].Channels.Count(c => c.Path == AnimationPath.Rotation));
        Assert.Throws<InvalidDataException>(() => MotionLibrary.Attach(new ModelScene { Nodes = [new ModelNode { Name = "Box" }], Roots = [0], Meshes = [] }, "Walk"));
    }

    private static int At(ModelScene scene, string name) => scene.Nodes.ToList().FindIndex(n => n.Name == name);

    /// <summary>Mixamo식 이름의 작은 뼈대: 뼈마다 로컬 축을 제멋대로 돌리고, 팔을 비스듬히 내린 자세로, <paramref name="yaw"/>만큼 돌아서 있다.</summary>
    private static ModelScene OtherSkeleton(float yaw, float scale)
    {
        // (이름, 부모, 월드 자리 — 왼쪽 = +X, 앞 = +Z)
        (string Name, int Parent, Vector3 At)[] bones =
        [
            ("Hips", -1, new(0, 1, 0)), ("Spine", 0, new(0, 1.15f, 0)), ("Spine1", 1, new(0, 1.3f, 0)), ("Neck", 2, new(0, 1.5f, 0)), ("Head", 3, new(0, 1.6f, 0)),
            ("LeftShoulder", 2, new(0.05f, 1.45f, 0)), ("LeftArm", 5, new(0.2f, 1.45f, 0)), ("LeftArmTwist", 6, new(0.25f, 1.33f, 0)), ("LeftForeArm", 7, new(0.3f, 1.2f, 0)), ("LeftHand", 8, new(0.4f, 0.95f, 0.05f)),
            ("RightShoulder", 2, new(-0.05f, 1.45f, 0)), ("RightArm", 10, new(-0.2f, 1.45f, 0)), ("RightForeArm", 11, new(-0.3f, 1.2f, 0)), ("RightHand", 12, new(-0.4f, 0.95f, 0.05f)),
            ("LeftUpLeg", 0, new(0.1f, 0.95f, 0)), ("LeftLeg", 14, new(0.1f, 0.5f, 0.03f)), ("LeftFoot", 15, new(0.1f, 0.08f, 0)),
            ("RightUpLeg", 0, new(-0.1f, 0.95f, 0)), ("RightLeg", 17, new(-0.1f, 0.5f, 0.03f)), ("RightFoot", 18, new(-0.1f, 0.08f, 0)),
        ];
        var turn = Matrix4x4.CreateRotationY(yaw);
        var world = new Matrix4x4[bones.Length];
        var nodes = new ModelNode[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            var roll = Quaternion.CreateFromYawPitchRoll(i * 1.3f, i * 0.7f, i * 2.1f);
            world[i] = Matrix4x4.CreateFromQuaternion(roll) * Matrix4x4.CreateTranslation(Vector3.Transform(bones[i].At * scale, turn));
            var local = world[i];
            if (bones[i].Parent >= 0)
            {
                Matrix4x4.Invert(world[bones[i].Parent], out var inverse);
                local = world[i] * inverse;
            }
            nodes[i] = new ModelNode
            {
                Name = bones[i].Name, Parent = bones[i].Parent, Translation = local.Translation, Rotation = Quaternion.CreateFromRotationMatrix(local),
                Children = [.. Enumerable.Range(0, bones.Length).Where(k => bones[k].Parent == i)],
            };
        }
        return new ModelScene { Name = "other", Nodes = nodes, Roots = [0], Meshes = [] };
    }
}
