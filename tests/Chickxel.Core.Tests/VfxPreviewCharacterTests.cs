using System.Text.Json.Nodes;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>VFX 미리보기 병아리(마을 병아리): 길에 맞춘 그림 고르기, 소품 쥔 자리, 빠르기, 새 JSON 키, 썸네일.</summary>
public class VfxPreviewCharacterTests
{
    private const double Size = VfxMotionPath.DefaultSize;

    [Fact]
    public void WalkPose_StepsOneFramePerTwoPixels_LikeTheVillage()
    {
        Assert.Equal(1, VfxPreviewCharacter.WalkPose(0));
        Assert.Equal(1, VfxPreviewCharacter.WalkPose(1.99));
        Assert.Equal(2, VfxPreviewCharacter.WalkPose(2));
        Assert.Equal(4, VfxPreviewCharacter.WalkPose(7.9));
        Assert.Equal(1, VfxPreviewCharacter.WalkPose(8));
    }

    [Fact]
    public void Frame_FacesTheTravelDirection_AndPicksThePoseByDistance()
    {
        // 걷기: 오른쪽으로 초당 32px → 0.1초에 3.2px = 걷기 2번째 그림, 중심점 = 발밑 가운데
        var walk = VfxPreviewCharacter.Frame(VfxMotion.Walk, 0.1);
        Assert.Same(VfxPreviewCharacter.Pose(VfxFacing.East, 2), walk);
        Assert.Equal((8.0, 14.0), (walk.PivotX, walk.PivotY));
        Assert.Equal((16, 14), (walk.Image.Width, walk.Image.Height));
        Assert.Equal(0, walk.Rotation);
        // 두 배 빠르면 절반 시간에 같은 자리·같은 걸음(발이 거리를 따름)
        Assert.Same(walk, VfxPreviewCharacter.Frame(VfxMotion.Walk, 0.05, speed: 2));
        Assert.Equal(VfxMotionPath.At(VfxMotion.Walk, 0.1, Size), VfxMotionPath.At(VfxMotion.Walk, 0.05, Size, 2));
        Assert.Equal(VfxMotionPath.Period(VfxMotion.Walk) / 2, VfxMotionPath.Period(VfxMotion.Walk, 2), 9);

        // 대시는 멈춘 뒤 서 있는 그림, 원은 위(북)로 출발해 꼭대기에서 왼쪽(서)으로, 제자리는 남쪽 서 있기
        Assert.Same(VfxPreviewCharacter.Pose(VfxFacing.East, 0), VfxPreviewCharacter.Frame(VfxMotion.Dash, 0.6));
        Assert.Equal(VfxFacing.East, FacingOf(VfxPreviewCharacter.Frame(VfxMotion.Dash, 0.1)));
        Assert.Equal(VfxFacing.North, FacingOf(VfxPreviewCharacter.Frame(VfxMotion.Circle, 0.01)));
        Assert.Equal(VfxFacing.West, FacingOf(VfxPreviewCharacter.Frame(VfxMotion.Circle, VfxMotionPath.Period(VfxMotion.Circle) / 4)));
        Assert.Same(VfxPreviewCharacter.Pose(VfxFacing.South, 0), VfxPreviewCharacter.Frame(VfxMotion.None, 3));
    }

    private static VfxFacing FacingOf(VfxActorFrame frame)
    {
        foreach (var facing in Enum.GetValues<VfxFacing>())
            for (int pose = 0; pose < 6; pose++)
                if (ReferenceEquals(VfxPreviewCharacter.Pose(facing, pose), frame)) return facing;
        throw new InvalidOperationException("not a sheet frame");
    }

    [Fact]
    public void Step_WithCharacter_PutsTheChickFrameOfEachStepOnTheSimulation()
    {
        var sim = new VfxSimulation(new VfxEffect { Emitters = [new VfxEmitter { Name = "A", Texture = VfxBuiltinTextures.Actor, RateOverDistance = 0.2 }] });
        for (int i = 0; i < 9; i++) VfxMotionPath.Step(sim, VfxMotion.Walk, Size, 1.0 / 60, 0, 0, 1.5, VfxPreviewProp.None);
        Assert.Same(VfxPreviewCharacter.Frame(VfxMotion.Walk, sim.Time, 1.5), sim.Actor);
        Assert.True(sim.ParticleCount > 0);
    }

    [Fact]
    public void Swing_HoldsThePropAtTheGrip_TipAlongTheRotation_ChickStaysPut()
    {
        var sword = VfxPreviewProps.Get(VfxPreviewProps.Default)!;
        // 칼 궤적 프리셋의 리본은 기본 칼의 끝을 따른다
        var trail = VfxPresets.Find("sword-trail")!.Create();
        Assert.All(trail.Emitters.Where(e => e.Kind == VfxEmitterKind.Ribbon), e => Assert.Equal(sword.Reach, e.Shape.OffsetX));

        var eye = VfxPreviewCharacter.Pose(VfxFacing.East, 0).Image[10, 5];
        Assert.NotEqual(0, eye.A);
        bool checkedEye = false;
        foreach (double t in new[] { 0.0, 0.1, 0.12, 0.5 })
        {
            var (_, _, rot) = VfxMotionPath.At(VfxMotion.Swing, t, Size);
            var f = VfxPreviewCharacter.Frame(VfxMotion.Swing, t, prop: VfxPreviewProps.Default);
            Assert.Equal(0, f.Rotation);
            double rad = rot * Math.PI / 180;
            // 날 방향 띠 안에서 가장 먼 그린 픽셀 = 끝: 쥔 점(중심점)에서 회전 방향으로 Reach px
            double far = 0;
            for (int y = 0; y < f.Image.Height; y++)
                for (int x = 0; x < f.Image.Width; x++)
                {
                    if (f.Image[x, y].A == 0) continue;
                    double dx = x + 0.5 - f.PivotX, dy = f.PivotY - (y + 0.5);
                    double along = dx * Math.Cos(rad) + dy * Math.Sin(rad), across = -dx * Math.Sin(rad) + dy * Math.Cos(rad);
                    if (Math.Abs(across) < 2) far = Math.Max(far, along);
                }
            Assert.InRange(far, sword.Reach - 1, sword.Reach + 1);
            int bx = (int)Math.Floor(f.PivotX + Math.Cos(rad) * (sword.Reach + 2)), by = (int)Math.Floor(f.PivotY - Math.Sin(rad) * (sword.Reach + 2));
            Assert.True(bx < 0 || by < 0 || bx >= f.Image.Width || by >= f.Image.Height || f.Image[bx, by].A == 0);
            // 병아리 발밑 = 쥔 점 − (손 + 내민 거리): 효과 자리(쥔 점)가 손을 따라 돌아도 몸은 길의 기준 자리에 선다 — 칼이 덮지 않는 눈으로 확인
            double reach = VfxMotionPath.SwingReach(Size);
            double fx = f.PivotX - (VfxPreviewCharacter.HandX + Math.Cos(rad) * reach), fy = f.PivotY + (VfxPreviewCharacter.HandY + Math.Sin(rad) * reach);
            if (rot >= 0) continue;
            Assert.Equal(eye, f.Image[(int)Math.Round(fx) - 8 + 10, (int)Math.Round(fy) - 14 + 5]);
            checkedEye = true;
        }
        Assert.True(checkedEye);

        // 빈손이면 병아리만(중심점은 여전히 손)
        var empty = VfxPreviewCharacter.Frame(VfxMotion.Swing, 0.5, prop: VfxPreviewProp.None);
        Assert.Equal((16, 14), (empty.Image.Width, empty.Image.Height));
    }

    [Fact]
    public void Props_AllDrawWithinTheirReach_AndHaveIcons()
    {
        foreach (var prop in Enum.GetValues<VfxPreviewProp>())
        {
            var sprite = VfxPreviewProps.Get(prop);
            if (prop == VfxPreviewProp.None)
            {
                Assert.Null(sprite);
                Assert.Null(VfxPreviewProps.Icon(prop));
                continue;
            }
            Assert.NotNull(sprite);
            Assert.InRange(sprite!.Reach, 8, 20);
            Assert.NotEqual(0, sprite.Image[(int)sprite.GripX, (int)sprite.GripY].A);
            Assert.False(VfxPreviewProps.Icon(prop)!.IsBlank());
        }
    }

    [Fact]
    public void Json_RoundtripsSpeedAndProp_OldFilesDefault_OutOfRangeClamped()
    {
        var fx = VfxPresets.Find("sword-trail")!.Create();
        fx.PreviewSpeed = 2.5;
        fx.PreviewProp = VfxPreviewProp.Spear;
        string json = VfxJson.Serialize(fx);
        var warnings = new List<string>();
        var back = VfxJson.Parse(json, warnings)!;
        Assert.Empty(warnings);
        Assert.Equal(json, VfxJson.Serialize(back));
        Assert.Equal((2.5, VfxPreviewProp.Spear), (back.PreviewSpeed, back.PreviewProp));
        Assert.Equal((2.5, VfxPreviewProp.Spear), (back.Clone().PreviewSpeed, back.Clone().PreviewProp));
        VfxAssetFormat.Validate(back);

        var root = JsonNode.Parse(json)!.AsObject();
        root.Remove("previewSpeed");
        root.Remove("previewProp");
        var old = VfxJson.Read(root, warnings);
        Assert.Empty(warnings);
        Assert.Equal((1.0, VfxPreviewProps.Default), (old.PreviewSpeed, old.PreviewProp));

        root["previewSpeed"] = 9;
        root["previewProp"] = "Banana";
        var bad = VfxJson.Read(root, warnings);
        Assert.Equal(VfxMotionPath.MaxSpeed, bad.PreviewSpeed);
        Assert.Equal(VfxPreviewProps.Default, bad.PreviewProp);
        Assert.Contains(warnings, w => w.Contains("previewSpeed"));
        Assert.Contains(warnings, w => w.Contains("Banana"));
    }

    [Theory]
    [InlineData("dash-afterimage", 0.5, VfxPreviewProp.Sword)]
    [InlineData("dash-afterimage", 3, VfxPreviewProp.Sword)]
    [InlineData("sword-trail", 2, VfxPreviewProp.Katana)]
    [InlineData("sword-trail", 1, VfxPreviewProp.None)]
    [InlineData("footstep-sparks", 0.25, VfxPreviewProp.Sword)]
    public void Still_FollowsSpeedAndProp_AndShowsSomething(string id, double speed, VfxPreviewProp prop)
    {
        var fx = VfxPresets.Find(id)!.Create();
        fx.PreviewSpeed = speed;
        fx.PreviewProp = prop;
        Assert.False(VfxAssetFormat.Still(fx).IsBlank());
    }
}
