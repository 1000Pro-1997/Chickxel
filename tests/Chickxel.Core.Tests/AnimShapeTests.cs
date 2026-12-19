using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>직접 다듬은 구간 모양(<see cref="AnimShape"/>): 정해진 모양에서 옮겨도 곡선이 그대로, 저장·엔진 곡선·키 넣기에서 모양 유지.</summary>
public class AnimShapeTests
{
    private static AnimTrack Track(params AnimKey[] keys)
    {
        var t = new AnimTrack();
        foreach (var k in keys) t.Set(k);
        return t;
    }

    [Theory]
    [InlineData(AnimEase.Linear, 1e-9)]
    [InlineData(AnimEase.EaseIn, 1e-9)]
    [InlineData(AnimEase.EaseOut, 1e-9)]
    [InlineData(AnimEase.EaseInOut, 1e-9)]
    [InlineData(AnimEase.BackIn, 1e-9)]
    [InlineData(AnimEase.BackOut, 1e-9)]
    [InlineData(AnimEase.BounceOut, 1e-9)]
    [InlineData(AnimEase.ElasticOut, 0.01)]
    [InlineData(AnimEase.CubicIn, 1e-9)]
    [InlineData(AnimEase.CubicOut, 1e-9)]
    [InlineData(AnimEase.CubicInOut, 1e-9)]
    [InlineData(AnimEase.BackInOut, 1e-9)]
    [InlineData(AnimEase.BounceIn, 1e-9)]
    [InlineData(AnimEase.ElasticIn, 0.01)]
    public void FromEaseFollowsPreset(AnimEase ease, double tolerance)
    {
        var shape = AnimShape.FromEase(ease)!;
        for (int i = 0; i <= 400; i++)
        {
            double t = i / 400.0;
            Assert.Equal(AnimTrack.Ease(ease, t), shape.Evaluate(t), tolerance);
        }
    }

    [Fact]
    public void EaseSlopeMatchesNumericDerivative()
    {
        const double h = 1e-6;
        foreach (var ease in Enum.GetValues<AnimEase>().Where(e => e != AnimEase.Step))
            for (int i = 1; i < 200; i++)
            {
                double t = i / 200.0;
                if (AnimCurves.Kinks(ease).Any(k => Math.Abs(k - t) < 1e-3)) continue;
                double numeric = (AnimTrack.Ease(ease, t + h) - AnimTrack.Ease(ease, t - h)) / (2 * h);
                Assert.True(Math.Abs(numeric - AnimCurves.EaseSlope(ease, t, fromLeft: false)) < 1e-4, $"{ease} at {t}");
            }
    }

    [Fact]
    public void StepHasNoShape() => Assert.Null(AnimShape.FromEase(AnimEase.Step));

    [Fact]
    public void MovedPointIsPassedThroughKeepsHandlesAndIsClampedBetweenNeighbors()
    {
        var shape = AnimShape.FromEase(AnimEase.BounceOut)!.Move(1, 0.5, 0.2);
        Assert.Equal(0.2, shape.Evaluate(0.5), 1e-9);
        // 바닥 점은 핸들(기울기 0)을 그대로 가지고 옮겨짐
        Assert.Equal(0, shape.Slope(0.5), 1e-9);
        var squeezed = shape.Move(1, 0.99, 0.2);
        Assert.True(squeezed.Points[1].T < squeezed.Points[2].T);
    }

    /// <summary>긴 핸들(베지어 길이)이 곡선을 바꾸되 점과 끝은 그대로 지나고, 맞춤이면 반대쪽은 방향만 따라간다.</summary>
    [Fact]
    public void HandleLengthBendsCurveButKeepsPoints()
    {
        var plain = new AnimShape([new AnimShapePoint(0.5, 0.5, 1, 1, Mode: AnimHandleMode.Aligned)], 0, 0);
        var longOut = plain.WithHandle(1, outSide: true, slope: 1, weight: 1);
        Assert.Equal(0.5, longOut.Evaluate(0.5), 1e-9);
        Assert.Equal(1, longOut.Evaluate(1), 1e-12);
        Assert.Equal(1, longOut.Points[0].In, 1e-12);
        Assert.Equal(AnimShape.DefaultWeight, longOut.Points[0].InWeight, 1e-12);
        Assert.True(Math.Abs(longOut.Evaluate(0.75) - plain.Evaluate(0.75)) > 0.005);
        for (int i = 0; i <= 400; i++) Assert.True(double.IsFinite(longOut.Evaluate(i / 400.0)));
    }

    [Fact]
    public void MirroredKeepsTimeLengthOnBothSidesAndFreeBreaksThePair()
    {
        var shape = new AnimShape([new AnimShapePoint(0.25, 0.5, 1, 1, Mode: AnimHandleMode.Mirrored)], 0, 0);
        // 왼쪽 0.25, 오른쪽 0.75 — 나가는 핸들 길이 0.2(시간 0.15) → 들어오는 쪽도 시간 0.15 = 길이 0.6
        var mirrored = shape.WithHandle(1, outSide: true, slope: 2, weight: 0.2);
        Assert.Equal(2, mirrored.Points[0].In, 1e-12);
        Assert.Equal(0.6, mirrored.Points[0].InWeight, 1e-9);
        var broken = shape.WithHandle(1, outSide: true, slope: 2, weight: 0.2, breakPair: true);
        Assert.Equal(AnimHandleMode.Free, broken.Points[0].Mode);
        Assert.Equal(1, broken.Points[0].In, 1e-12);
    }

    [Fact]
    public void InsertingPointKeepsWeightedCurve()
    {
        var shape = AnimShape.FromEase(AnimEase.EaseInOut)!.WithHandle(0, outSide: true, slope: 0, weight: 0.9).WithHandle(2, outSide: false, slope: 0, weight: 0.05);
        var (inserted, index) = shape.Insert(0.3)!.Value;
        Assert.Equal(0, index);
        for (int i = 0; i <= 200; i++) Assert.Equal(shape.Evaluate(i / 200.0), inserted.Evaluate(i / 200.0), 1e-9);
    }

    [Fact]
    public void ShapeSurvivesSaveLoad()
    {
        var o = new AnimObject { Name = "s", Frames = [new PixelImage(1, 1, [new Color32(255, 0, 0)])], FrameDurations = [100] };
        var shape = AnimShape.FromEase(AnimEase.ElasticOut)!.Move(0, 0.12, 1.6).Insert(0.8)!.Value.Shape.WithHandle(1, true, 3, 0.7);
        o.Tracks[AnimProperty.PositionX] = Track(new AnimKey(0, 0, Shape: shape), new AnimKey(20, 50, Handle: AnimHandleMode.Mirrored));
        var scene = new AnimScene();
        scene.Objects.Add(o);
        var back = AnimSceneFile.FromJson(AnimSceneFile.ToJson(scene)).Objects[0].TrackOf(AnimProperty.PositionX)!;
        for (double f = 0; f <= 20; f += 0.5)
            Assert.Equal(o.TrackOf(AnimProperty.PositionX)!.Evaluate(f)!.Value, back.Evaluate(f)!.Value, 1e-3);
        Assert.Equal(AnimHandleMode.Mirrored, back.Keys[1].Handle);
    }

    [Fact]
    public void EngineCurveMatchesShapeWithLongHandles()
    {
        var shape = AnimShape.FromEase(AnimEase.BounceOut)!.Move(2, 0.6, 0.4).WithHandle(3, true, 0, 0.9).WithHandle(0, true, 2, 0.05);
        var track = Track(new AnimKey(0, 10, Shape: shape), new AnimKey(24, -30, AnimEase.EaseOut));
        var keys = AnimCurves.FromTrack(track, 24);
        for (double f = 0; f <= 24; f += 0.25)
            Assert.Equal(track.Evaluate(f)!.Value, AnimCurves.Evaluate(keys, f / 24), 0.01);
    }

    [Fact]
    public void InsertingKeySplitsShapeWithoutChangingCurve()
    {
        var shape = AnimShape.FromEase(AnimEase.ElasticOut)!.Move(1, 0.3, 0.6).WithHandle(2, false, 1, 0.8);
        var track = Track(new AnimKey(0, 0, AnimEase.ElasticOut, Shape: shape), new AnimKey(30, 100));
        var before = Enumerable.Range(0, 121).Select(i => track.Evaluate(i / 4.0)!.Value).ToList();
        track.Insert(11, track.Evaluate(11)!.Value);
        Assert.Equal(3, track.Keys.Count);
        Assert.Equal(AnimHandleMode.Aligned, track.Keys[1].Handle);
        for (int i = 0; i <= 120; i++) Assert.Equal(before[i], track.Evaluate(i / 4.0)!.Value, 1e-3);
    }

    /// <summary>키 핸들: 맞춤이면 반대쪽 구간도 같은 기울기(값 ÷ 프레임), 대칭이면 같은 길이(프레임), 따로면 이쪽만.</summary>
    [Fact]
    public void KeyHandlesFollowKeyMode()
    {
        var track = Track(new AnimKey(0, 0), new AnimKey(10, 10, AnimEase.EaseOut), new AnimKey(30, 0));
        track.SetKeyHandle(1, outSide: true, slope: 0.5, length: 4);
        Assert.Equal(1.0, track.KeyHandle(1, false)!.Value.Slope, 1e-9);
        track.SetKeyMode(1, AnimHandleMode.Aligned);
        track.SetKeyHandle(1, outSide: true, slope: -0.25, length: 4);
        Assert.Equal(-0.25, track.KeyHandle(1, false)!.Value.Slope, 1e-9);
        track.SetKeyMode(1, AnimHandleMode.Mirrored);
        track.SetKeyHandle(1, outSide: false, slope: 0.3, length: 2);
        Assert.Equal(0.3, track.KeyHandle(1, true)!.Value.Slope, 1e-9);
        Assert.Equal(2, track.KeyHandle(1, true)!.Value.Length, 1e-9);
        // 꼭대기 키를 부드럽게 = 평평(넘치지 않게)
        track.SmoothKey(1);
        Assert.Equal(0, track.KeyHandle(1, true)!.Value.Slope, 1e-9);
        Assert.Equal(10, track.Evaluate(10)!.Value, 1e-4);
    }
}
