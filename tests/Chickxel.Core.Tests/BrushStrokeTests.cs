using System.Drawing;
using System.Text;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

public class BrushStrokeTests
{
    private static readonly Color32 Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static BrushStroke Line(BrushPreset preset, double length, uint seed = 1)
    {
        var stroke = new BrushStroke(preset, seed);
        stroke.MoveTo(new BrushInput(0.5, 0.5));
        stroke.MoveTo(new BrushInput(0.5 + length, 0.5));
        return stroke;
    }

    [Fact]
    public void Dabs_are_placed_every_spacing_pixels_along_the_path()
    {
        Assert.Equal(Enumerable.Range(0, 11).Select(x => new Point(x, 0)), Line(new BrushPreset { Spacing = 1 }, 10).Dabs.Select(d => d.Center));
        Assert.Equal([new Point(0, 0), new Point(4, 0), new Point(8, 0)], Line(new BrushPreset { Spacing = 4 }, 10).Dabs.Select(d => d.Center));
    }

    [Fact]
    public void Spacing_carries_over_between_short_moves()
    {
        var stroke = new BrushStroke(new BrushPreset { Spacing = 3 }, 1);
        stroke.MoveTo(new BrushInput(0.5, 0.5));
        for (int i = 1; i <= 9; i++) stroke.MoveTo(new BrushInput(0.5 + i, 0.5));
        Assert.Equal([0, 3, 6, 9], stroke.Dabs.Select(d => d.Center.X));
    }

    [Fact]
    public void Start_taper_grows_from_the_minimum_to_full_size()
    {
        var stroke = Line(new BrushPreset { Size = 9, StartTaper = 8, TaperMinSize = 0 }, 16);
        int SizeAt(int i) => stroke.Resolve(stroke.Dabs[i], Red, Blue, null).Size;
        Assert.Equal(1, SizeAt(0));
        Assert.True(SizeAt(4) is > 1 and < 9);
        Assert.Equal(9, SizeAt(8));
        Assert.Equal(9, SizeAt(16));
    }

    [Fact]
    public void End_taper_applies_only_once_the_stroke_length_is_known()
    {
        var stroke = Line(new BrushPreset { Size = 8, EndTaper = 6, TaperMinSize = 25, TaperOpacity = true }, 12);
        var last = stroke.Dabs[^1];
        Assert.Equal(8, stroke.Resolve(last, Red, Blue, null).Size);
        var finished = stroke.Resolve(last, Red, Blue, stroke.Length);
        Assert.Equal(2, finished.Size);
        Assert.Equal(0f, finished.Alpha);
        Assert.True(stroke.Preset.NeedsFinish);
    }

    [Fact]
    public void Count_places_several_dabs_per_spot_with_their_own_jitter()
    {
        var stroke = Line(new BrushPreset { Spacing = 4, Count = 3, PositionJitter = 5 }, 8, seed: 7);
        Assert.Equal(9, stroke.Dabs.Count);
        Assert.Equal([0, 0, 0, 4, 4, 4, 8, 8, 8], stroke.Dabs.Select(d => d.Center.X));
        var centers = stroke.Dabs.Take(3).Select(d => stroke.Resolve(d, Red, Blue, null).Center).Distinct().Count();
        Assert.True(centers > 1);
    }

    [Fact]
    public void Flat_tip_is_thin_across_its_angle_and_follows_the_stroke_direction()
    {
        static (int W, int H) Extent(BrushPreset preset, double dx, double dy)
        {
            var stroke = new BrushStroke(preset, 1);
            stroke.MoveTo(new BrushInput(20.5, 20.5));
            stroke.MoveTo(new BrushInput(20.5 + dx, 20.5 + dy));
            var cells = new List<(Point Cell, float Coverage)>();
            stroke.Cells(stroke.Resolve(stroke.Dabs[0], Red, Blue, null), cells);
            return (cells.Max(c => c.Cell.X) - cells.Min(c => c.Cell.X) + 1, cells.Max(c => c.Cell.Y) - cells.Min(c => c.Cell.Y) + 1);
        }
        var flat = new BrushPreset { Size = 11, Roundness = 20, Spacing = 50 };
        var (w, h) = Extent(flat, 10, 0);
        Assert.Equal(11, w);
        Assert.True(h <= 3, $"height {h}");
        // 90° 돌리면 세로로 길다
        var (w90, h90) = Extent(flat with { Angle = 90 }, 10, 0);
        Assert.True(w90 <= 3 && h90 == 11, $"{w90}×{h90}");
        // 획 방향 따라 돌기: 아래로 그으면 세로로 길다(첫 도장도 첫 구간 방향으로 맞춤)
        var (wf, hf) = Extent(flat with { FollowStroke = true }, 0, 10);
        Assert.True(wf <= 3 && hf == 11, $"{wf}×{hf}");
        // 각도 0·둥글기 100이면 예전 픽셀 아트 도장 그대로
        Assert.False(new BrushPreset().Transforms);
    }

    [Fact]
    public void Opacity_jitter_only_lowers_opacity()
    {
        var stroke = Line(new BrushPreset { Opacity = 80, OpacityJitter = 100 }, 30, seed: 3);
        var alphas = stroke.Dabs.Select(d => stroke.Resolve(d, Red, Blue, null).Alpha).ToList();
        Assert.All(alphas, a => Assert.InRange(a, 0f, 0.8f));
        Assert.True(alphas.Distinct().Count() > 5);
    }

    [Fact]
    public void Pressure_and_speed_scale_size_and_opacity()
    {
        var preset = new BrushPreset { Size = 10, PressureSize = 100, PressureOpacity = 50, SpeedSize = -50 };
        var stroke = new BrushStroke(preset, 1);
        stroke.MoveTo(new BrushInput(0.5, 0.5, Pressure: 0.5f));
        var light = stroke.Resolve(stroke.Dabs[0], Red, Blue, null);
        Assert.Equal(5, light.Size);
        Assert.Equal(0.75f, light.Alpha, 3);

        var fast = new BrushStroke(preset with { PressureSize = 0, PressureOpacity = 0 }, 1);
        fast.MoveTo(new BrushInput(0.5, 0.5, Speed: BrushStroke.FastSpeed * 2));
        Assert.Equal(5, fast.Resolve(fast.Dabs[0], Red, Blue, null).Size);
    }

    [Fact]
    public void Jitter_is_deterministic_per_seed_and_stays_in_range()
    {
        var preset = new BrushPreset { Size = 6, PositionJitter = 3, SizeJitter = 50, HueJitter = 30, BrightnessJitter = 20, Spacing = 1 };
        var a = Line(preset, 40, seed: 7);
        var b = Line(preset, 40, seed: 7);
        var resolvedA = a.Dabs.Select(d => a.Resolve(d, Red, Blue, null)).ToList();
        Assert.Equal(resolvedA, b.Dabs.Select(d => b.Resolve(d, Red, Blue, null)));
        Assert.All(resolvedA.Zip(a.Dabs), p =>
        {
            Assert.InRange(p.First.Center.X - p.Second.Center.X, -3, 3);
            Assert.InRange(p.First.Center.Y - p.Second.Center.Y, -3, 3);
            Assert.InRange(p.First.Size, 3, 6);
        });
        Assert.True(resolvedA.Select(r => r.Color).Distinct().Count() > 1);
        Assert.True(resolvedA.Select(r => r.Center).Distinct().Count() > a.Dabs.Select(d => d.Center).Distinct().Count() / 2);
    }

    [Fact]
    public void Color_sources_pick_primary_secondary_random_or_along_the_stroke()
    {
        Color32 At(BrushColorSource source, int dab, int period = 32)
        {
            var stroke = Line(new BrushPreset { ColorSource = source, ColorPeriod = period }, 64);
            return stroke.Resolve(stroke.Dabs[dab], Red, Blue, null).Color;
        }
        Assert.Equal(Red, At(BrushColorSource.Primary, 10));
        Assert.Equal(Blue, At(BrushColorSource.Secondary, 10));
        Assert.Equal(Red, At(BrushColorSource.AlongStroke, 0));
        Assert.Equal(Blue, At(BrushColorSource.AlongStroke, 32));
        Assert.Equal(Red, At(BrushColorSource.AlongStroke, 64));
        var random = Enumerable.Range(0, 60).Select(i => At(BrushColorSource.Random, i)).ToHashSet();
        Assert.True(random.SetEquals([Red, Blue]));
    }

    [Fact]
    public void Soft_edge_fades_outward_and_textures_thin_out_the_tip()
    {
        var soft = new BrushStroke(new BrushPreset { Shape = BrushShape.Square, Size = 7, Softness = 100 }, 1);
        var cells = new List<(Point Cell, float Coverage)>();
        soft.Cells(new ResolvedDab(new Point(10, 10), 7, 1f, Red, 1), cells);
        float CoverageAt(int x, int y) => cells.FirstOrDefault(c => c.Cell == new Point(x, y)).Coverage;
        Assert.True(CoverageAt(10, 10) > CoverageAt(12, 10));
        Assert.True(CoverageAt(12, 10) > CoverageAt(13, 10));

        var ordered = new BrushStroke(new BrushPreset { Shape = BrushShape.Square, Size = 8, Texture = BrushTexture.Ordered, Density = 50 }, 1);
        ordered.Cells(new ResolvedDab(new Point(4, 4), 8, 1f, Red, 1), cells);
        Assert.Equal(32, cells.Count);
        var again = new List<(Point Cell, float Coverage)>();
        ordered.Cells(new ResolvedDab(new Point(4, 4), 8, 1f, Red, 99), again);
        Assert.Equal(cells, again);

        var noise = new BrushStroke(new BrushPreset { Shape = BrushShape.Square, Size = 32, Texture = BrushTexture.Noise, Density = 25 }, 1);
        noise.Cells(new ResolvedDab(new Point(16, 16), 32, 1f, Red, 5), cells);
        Assert.InRange(cells.Count, 1024 * 0.18, 1024 * 0.32);
    }

    [Fact]
    public void Fixed_patterns_follow_canvas_rows_columns_and_diagonals()
    {
        HashSet<Point> Painted(BrushTexture texture, int density, uint seed = 1)
        {
            var stroke = new BrushStroke(new BrushPreset { Shape = BrushShape.Square, Size = 8, Texture = texture, Density = density }, 1);
            var cells = new List<(Point Cell, float Coverage)>();
            stroke.Cells(new ResolvedDab(new Point(4, 4), 8, 1f, Red, seed), cells);
            return [.. cells.Select(c => c.Cell)];
        }
        // 25% = 4줄마다 한 줄, 50% = 한 줄 건너 한 줄
        Assert.All(Painted(BrushTexture.HorizontalLines, 25), c => Assert.Equal(0, c.Y & 3));
        Assert.All(Painted(BrushTexture.HorizontalLines, 50), c => Assert.Equal(0, c.Y & 1));
        Assert.Equal(16, Painted(BrushTexture.HorizontalLines, 25).Count);
        Assert.All(Painted(BrushTexture.VerticalLines, 25), c => Assert.Equal(0, c.X & 3));
        Assert.All(Painted(BrushTexture.DiagonalLines, 25), c => Assert.Equal(0, (c.X + c.Y) & 3));
        Assert.All(Painted(BrushTexture.Grid, 25), c => Assert.True((c.X & 3) == 0 || (c.Y & 3) == 0));
        Assert.Equal(28, Painted(BrushTexture.Grid, 25).Count);
        // 망점은 4×4 칸 가운데부터 커진다
        Assert.All(Painted(BrushTexture.Halftone, 25), c => Assert.InRange(c.X & 3, 1, 2));
        Assert.Equal(16, Painted(BrushTexture.Halftone, 25).Count);
        // 종이 결은 무작위지만 도장(씨앗)이 달라도 같은 칸
        var grain = Painted(BrushTexture.Grain, 30, 1);
        Assert.Equal(grain, Painted(BrushTexture.Grain, 30, 77));
        Assert.InRange(grain.Count, 64 * 0.15, 64 * 0.45);
        Assert.Equal(64, Painted(BrushTexture.Grid, 100).Count);
    }

    [Fact]
    public void Blend_rainbow_and_once_color_sources()
    {
        Color32 At(BrushColorSource source, int dab, Color32 primary, int period = 32)
        {
            var stroke = Line(new BrushPreset { ColorSource = source, ColorPeriod = period }, 96);
            return stroke.Resolve(stroke.Dabs[dab], primary, Blue, null).Color;
        }
        // 한 번 바뀜: 처음 기본색 → 주기 끝에서 보조색, 그 뒤로 보조색 그대로
        Assert.Equal(Red, At(BrushColorSource.AlongOnce, 0, Red));
        Assert.Equal(Blue, At(BrushColorSource.AlongOnce, 32, Red));
        Assert.Equal(Blue, At(BrushColorSource.AlongOnce, 90, Red));
        // 무지개: 주기마다 색조 한 바퀴(반 바퀴 = 빨강의 반대 청록)
        Assert.Equal(Red, At(BrushColorSource.Rainbow, 32, Red));
        Assert.Equal(new Color32(0, 255, 255), At(BrushColorSource.Rainbow, 16, Red));
        // 회색 기본색이면 선명한 색에서 시작
        var (_, s, _) = At(BrushColorSource.Rainbow, 8, new Color32(128, 128, 128)).ToHsv();
        Assert.True(s > 0.5f);
        // 무작위 섞임: 두 색 사이 중간 색이 나온다(두 끝 색만 나오지 않음)
        var mixed = Enumerable.Range(0, 60).Select(i => At(BrushColorSource.RandomBlend, i, Red)).ToList();
        Assert.Contains(mixed, c => c.R is > 20 and < 235 && c.B is > 20 and < 235);
        Assert.All(mixed, c => Assert.Equal(0, c.G));
    }

    [Fact]
    public void Color_curves_and_secondary_side_opacity()
    {
        ResolvedDab At(BrushColorCurve curve, BrushColorSource source, int dab, int secondaryOpacity = 100)
        {
            var stroke = Line(new BrushPreset { ColorSource = source, ColorPeriod = 32, ColorCurve = curve, Opacity = 80, SecondaryOpacity = secondaryOpacity }, 96);
            return stroke.Resolve(stroke.Dabs[dab], Red, Blue, null);
        }
        // 딱딱 바뀜: 섞인 색 없이 주기마다 번갈아
        Assert.Equal(Red, At(BrushColorCurve.Step, BrushColorSource.AlongStroke, 31).Color);
        Assert.Equal(Blue, At(BrushColorCurve.Step, BrushColorSource.AlongStroke, 32).Color);
        Assert.Equal(Red, At(BrushColorCurve.Step, BrushColorSource.AlongStroke, 64).Color);
        // 되풀이: 주기 끝에서 보조색에 가까웠다가 다시 기본색에서
        Assert.True(At(BrushColorCurve.Repeat, BrushColorSource.AlongStroke, 31).Color.B > 200);
        Assert.Equal(Red, At(BrushColorCurve.Repeat, BrushColorSource.AlongStroke, 32).Color);
        // 부드럽게: 반 주기 지점은 고르게와 같고(반올림 차이만) 4분의 1 지점은 기본색 쪽에 더 가깝다
        Assert.InRange(At(BrushColorCurve.Smooth, BrushColorSource.AlongStroke, 16).Color.R - At(BrushColorCurve.PingPong, BrushColorSource.AlongStroke, 16).Color.R, -1, 1);
        Assert.True(At(BrushColorCurve.Smooth, BrushColorSource.AlongStroke, 8).Color.R > At(BrushColorCurve.PingPong, BrushColorSource.AlongStroke, 8).Color.R);
        // 한 번 바뀜 + 딱딱: 주기 끝에서 바로 보조색
        Assert.Equal(Red, At(BrushColorCurve.Step, BrushColorSource.AlongOnce, 31).Color);
        Assert.Equal(Blue, At(BrushColorCurve.Step, BrushColorSource.AlongOnce, 32).Color);

        // 보조색 쪽 불투명도는 불투명도에 곱하고, 기본색 쪽은 그대로
        Assert.Equal(0.8f, At(BrushColorCurve.PingPong, BrushColorSource.AlongStroke, 0, 25).Alpha, 3);
        Assert.Equal(0.2f, At(BrushColorCurve.PingPong, BrushColorSource.AlongStroke, 32, 25).Alpha, 3);
        Assert.Equal(0.5f, At(BrushColorCurve.PingPong, BrushColorSource.AlongStroke, 16, 25).Alpha, 3);
        Assert.Equal(0.2f, At(BrushColorCurve.PingPong, BrushColorSource.Secondary, 5, 25).Alpha, 3);
        Assert.Equal(0.8f, At(BrushColorCurve.PingPong, BrushColorSource.Primary, 5, 25).Alpha, 3);
    }

    [Fact]
    public void Soft_edge_shapes_change_the_falloff()
    {
        Dictionary<Point, float> Coverage(BrushSoftEdge mode)
        {
            var stroke = new BrushStroke(new BrushPreset { Shape = BrushShape.Square, Size = 9, Softness = 100, SoftEdge = mode }, 1);
            var cells = new List<(Point Cell, float Coverage)>();
            stroke.Cells(new ResolvedDab(new Point(8, 8), 9, 1f, Red, 1), cells);
            return cells.ToDictionary(c => c.Cell, c => c.Coverage);
        }
        var linear = Coverage(BrushSoftEdge.Linear);
        var edge = Coverage(BrushSoftEdge.Edge);
        var smooth = Coverage(BrushSoftEdge.Smooth);
        var near = new Point(10, 8);
        Assert.True(edge[near] > linear[near]);
        Assert.True(smooth[new Point(9, 8)] > linear[new Point(9, 8)]);
        Assert.True(smooth[new Point(11, 8)] < linear[new Point(11, 8)]);
        // 점으로: 반투명 칸 없이 칠하거나 말거나, 바깥으로 갈수록 성글게
        var dither = Coverage(BrushSoftEdge.Dither);
        Assert.All(dither.Values, v => Assert.Equal(1f, v));
        Assert.True(dither.Count < linear.Count);
        Assert.Contains(new Point(8, 8), dither.Keys);
    }

    [Fact]
    public void Composite_replaces_at_full_coverage_blends_partial_and_erases_with_transparent()
    {
        var under = new Color32(0, 255, 0);
        Assert.Equal(Red, BrushComposite.Apply(under, Red, 255));
        var half = BrushComposite.Apply(Color32.Transparent, Red, 128);
        Assert.Equal((255, 0, 0, 128), ((int)half.R, (int)half.G, (int)half.B, (int)half.A));
        Assert.Equal(Color32.Transparent, BrushComposite.Apply(under, Color32.Transparent, 255));
        Assert.Equal(under.WithAlpha(127), BrushComposite.Apply(under, Color32.Transparent, 128));
    }

    [Fact]
    public void Preview_draws_inside_the_image()
    {
        var image = BrushPreview.Render(new BrushPreset { Size = 32, PositionJitter = 32 }, 128, 48);
        Assert.Contains(image.Pixels, c => c.A > 0);
    }

    /// <summary>40×20 그림에 (10.5, 10.5)에서 오른쪽으로 <paramref name="length"/>px 그은 획의 가운데 칸 색.</summary>
    private static Color32 Center(BrushPreset preset, Color32? background = null, Color32? color = null, int length = 20)
    {
        var image = new PixelImage(40, 20);
        if (background is { } bg) Array.Fill(image.Pixels, bg);
        var stroke = new BrushStroke(preset, 7);
        stroke.MoveTo(new BrushInput(10.5, 10.5));
        stroke.MoveTo(new BrushInput(10.5 + length, 10.5));
        BrushPaint.Paint(image, stroke, color ?? Red, Blue);
        return image.Get(10 + length / 2, 10);
    }

    [Fact]
    public void Build_up_stacks_flow_up_to_the_opacity_cap()
    {
        var plain = Center(new BrushPreset { Shape = BrushShape.Square, Size = 5, Opacity = 60 });
        var built = Center(new BrushPreset { Shape = BrushShape.Square, Size = 5, Opacity = 60, Flow = 30, BuildUp = true });
        var once = Center(new BrushPreset { Shape = BrushShape.Square, Size = 5, Opacity = 60, Flow = 10, BuildUp = true }, length: 0);
        Assert.Equal(plain.A, built.A);
        Assert.InRange((int)once.A, 20, 30);
    }

    [Fact]
    public void Blend_modes_mix_with_the_color_below()
    {
        var gray = new Color32(128, 128, 128);
        Assert.Equal(new Color32(128, 0, 0), Center(new BrushPreset { Size = 3, Blend = BrushBlend.Multiply }, gray));
        Assert.Equal(new Color32(255, 128, 128), Center(new BrushPreset { Size = 3, Blend = BrushBlend.Screen }, gray));
        Assert.Equal(gray, Center(new BrushPreset { Size = 3, Blend = BrushBlend.Behind }, gray));
        Assert.Equal(Red, Center(new BrushPreset { Size = 3, Blend = BrushBlend.Behind }));
        Assert.Equal(Color32.Transparent, Center(new BrushPreset { Size = 3, Blend = BrushBlend.Recolor }));
        Assert.Equal(new Color32(255, 0, 0, 128), Center(new BrushPreset { Size = 3, Blend = BrushBlend.Recolor }, gray.WithAlpha(128)));
    }

    [Fact]
    public void Paint_mixing_picks_up_the_canvas_color()
    {
        var green = new Color32(0, 200, 0);
        var mixed = Center(new BrushPreset { Size = 3, Mix = 60 }, green);
        Assert.True(mixed.G > 60 && mixed.R < 200, mixed.ToString());
        Assert.Equal(Red, Center(new BrushPreset { Size = 3 }, green));
    }

    [Fact]
    public void Dynamics_map_inputs_through_curves()
    {
        var fade = new BrushPreset
        {
            Size = 16,
            Dynamics = new([new BrushDynamic { Input = BrushInputKind.Fade, Target = BrushTarget.Size, Min = 10, Max = 100, Length = 20 }]),
        };
        var stroke = Line(fade, 40);
        int SizeAt(int i) => stroke.Resolve(stroke.Dabs[i], Red, Blue, null).Size;
        Assert.Equal(2, SizeAt(0));
        Assert.Equal(16, SizeAt(20));
        Assert.Equal(16, SizeAt(40));

        var curve = BrushCurve.From([(0, 0), (50, 100), (100, 0)]);
        Assert.Equal(1, curve.Evaluate(0.5), 3);
        Assert.Equal(0.5, curve.Evaluate(0.25), 3);
        Assert.Equal(curve, BrushCurve.Parse(curve.ToString()));
        Assert.Null(BrushCurve.Parse("0,0 150,5"));

        // 방향 입력 → 색조: 아래로 그은 획은 4분의 1 바퀴(180° × 0.25 = 45°)
        var hue = new BrushPreset { Dynamics = new([new BrushDynamic { Input = BrushInputKind.Direction, Target = BrushTarget.Hue, Min = 0, Max = 180 }]) };
        var down = new BrushStroke(hue, 1);
        down.MoveTo(new BrushInput(0.5, 0.5));
        down.MoveTo(new BrushInput(0.5, 10.5));
        var (h, _, _) = down.Resolve(down.Dabs[5], Red, Blue, null).Color.ToHsv();
        Assert.InRange(h, 44, 46);
    }

    [Fact]
    public void Engines_draw_lines_between_places()
    {
        int Painted(BrushPreset p, bool bent = false)
        {
            var image = new PixelImage(60, 40);
            var stroke = new BrushStroke(p, 3);
            stroke.MoveTo(new BrushInput(10.5, 20.5));
            if (bent) stroke.MoveTo(new BrushInput(30.5, 5.5));
            stroke.MoveTo(new BrushInput(50.5, 20.5));
            BrushPaint.Paint(image, stroke, Red, Blue);
            return image.Pixels.Count(c => c.A > 0);
        }
        // 털 붓: 굵기 8 안에 털이 여러 줄(가로로 이어진 줄)
        var bristle = new BrushPreset { Engine = BrushEngine.Bristle, Size = 8, Hairs = 6, Spacing = 4 };
        int hairs = Painted(bristle);
        Assert.InRange(hairs, 41 * 3, 41 * 8);
        // 마르는 길이가 짧으면 털이 일찍 끊긴다
        Assert.True(Painted(bristle with { InkLength = 10 }) < hairs);
        // 리본은 꽉 찬 띠(세로 축 각도 90°)
        Assert.InRange(Painted(new BrushPreset { Engine = BrushEngine.Ribbon, Size = 6, Angle = 90, Spacing = 3 }), 41 * 6, 41 * 8);
        // 스케치는 가까운 앞 자리로 선을 더 긋는다(굽은 획에서 1px 선보다 많이), 입자는 흩어진 선
        var bend = new BrushPreset { Size = 1, Spacing = 3 };
        Assert.True(Painted(bend with { Engine = BrushEngine.Sketch, Reach = 16, SketchDensity = 80 }, bent: true) > Painted(bend, bent: true) + 20);
        Assert.True(Painted(new BrushPreset { Engine = BrushEngine.Particle, Size = 3, Spacing = 8, Hairs = 6, Reach = 10 }) > 41);
    }

    [Fact]
    public void Dual_brush_extra_tips_texture_transform_and_airbrush()
    {
        var cells = new List<(Point Cell, float Coverage)>();
        int Count(BrushPreset p, ResolvedDab dab)
        {
            new BrushStroke(p, 1).Cells(dab, cells);
            return cells.Count;
        }
        var dab = new ResolvedDab(new Point(10, 10), 9, 1f, Red, 4);
        int full = Count(new BrushPreset { Shape = BrushShape.Square, Size = 9 }, dab);
        int inside = Count(new BrushPreset { Shape = BrushShape.Square, Size = 9, DualMode = BrushDualMode.Intersect, DualSize = 3, DualCount = 2, DualScatter = 2 }, dab);
        int outside = Count(new BrushPreset { Shape = BrushShape.Square, Size = 9, DualMode = BrushDualMode.Subtract, DualSize = 3, DualCount = 2, DualScatter = 2 }, dab);
        Assert.Equal(full, inside + outside);
        Assert.InRange(inside, 1, full - 1);

        // 무늬 각도 90°면 가로 줄이 세로 줄이 된다(8칸 도장에 세로 줄 두 개)
        Assert.Equal(16, Count(new BrushPreset { Shape = BrushShape.Square, Size = 8, Texture = BrushTexture.HorizontalLines, Density = 25, TextureAngle = 90 },
            new ResolvedDab(new Point(4, 4), 8, 1f, Red, 1)));
        Assert.Equal(2, cells.Select(c => c.Cell.X).Distinct().Count());

        // 그림 무늬: 흰 칸만 칠함(바둑판 그림이면 절반)
        var checker = new PixelImage(2, 2);
        checker.Pixels[0] = checker.Pixels[3] = new Color32(255, 255, 255);
        checker.Pixels[1] = checker.Pixels[2] = new Color32(0, 0, 0);
        var texture = BrushTip.FromImage(checker)!;
        Assert.Equal(32, Count(new BrushPreset { Shape = BrushShape.Square, Size = 8, Texture = BrushTexture.Image, TextureImage = texture, Density = 50 },
            new ResolvedDab(new Point(4, 4), 8, 1f, Red, 1)));

        // 모양 여럿: 차례대로 돌아가며
        var tips = new BrushPreset { Tip = BrushFormatTests.Tip(3, 3), ExtraTips = new([BrushFormatTests.Tip(5, 5), BrushFormatTests.Tip(7, 7)]), Size = 8 };
        var stroke = Line(tips, 5);
        Assert.Equal([0, 1, 2, 0, 1, 2], stroke.Dabs.Select(d => stroke.Resolve(d, Red, Blue, null).TipIndex));

        // 에어브러시: 멈춘 자리에 도장을 더 놓고 길이는 그대로
        var air = Line(new BrushPreset { Airbrush = true, Count = 2 }, 3);
        int before = air.Dabs.Count;
        Assert.Equal(6, air.Hold(3));
        Assert.Equal(before + 6, air.Dabs.Count);
        Assert.Equal(3, air.Length);
        Assert.All(air.Dabs.Skip(before), d => Assert.Equal(new Point(3, 0), d.Center));
    }
}

public class StrokeStabilizerTests
{
    [Fact]
    public void Strength_zero_follows_the_pointer_exactly()
    {
        var s = new StrokeStabilizer(0, 0, 0, 0);
        Assert.Equal((7.5, 3.25), s.Update(7.5, 3.25, 0));
    }

    [Fact]
    public void Smoothed_point_lags_then_converges_independent_of_event_rate()
    {
        var coarse = new StrokeStabilizer(5, 0, 0, 0);
        var fine = new StrokeStabilizer(5, 0, 0, 0);
        var first = coarse.Update(10, 0, 40);
        Assert.InRange(first.X, 0.1, 9.9);
        for (int t = 10; t <= 40; t += 10) fine.Update(10, 0, t);
        Assert.Equal(first.X, fine.X, 6);
        Assert.True(coarse.Update(10, 0, 2000).X > 9.99);
    }

    [Fact]
    public void Catch_up_ends_exactly_at_the_pointer()
    {
        var s = new StrokeStabilizer(10, 0, 0, 0);
        s.Update(20, 5, 16);
        var path = s.CatchUp(20, 5).ToList();
        Assert.True(path.Count > 2);
        Assert.Equal((20.0, 5.0), path[^1]);
        Assert.True(path.Zip(path.Skip(1)).All(p => p.Second.X >= p.First.X));
    }
}

public class SmudgeTests
{
    [Fact]
    public void Mixing_into_transparent_keeps_the_color_instead_of_darkening()
    {
        var mixed = Smudge.Mix(Color32.Transparent, new Color32(200, 100, 50), 0.5f);
        Assert.Equal((200, 100, 50), ((int)mixed.R, (int)mixed.G, (int)mixed.B));
        Assert.InRange((int)mixed.A, 127, 128);
        Assert.Equal(new Color32(200, 100, 50), Smudge.Mix(Color32.Black, new Color32(200, 100, 50), 1f));
    }

    [Fact]
    public void Bigger_brushes_carry_color_farther_and_pressure_weakens_it()
    {
        Assert.Equal(0.5f, Smudge.StepAmount(50, 4), 3);
        float big = Smudge.StepAmount(50, 16);
        Assert.Equal(0.5, Math.Pow(big, 4), 3);
        Assert.True(Smudge.StepAmount(50, 16, pressure: 0.5f) < big);
        Assert.Equal(1f, Smudge.StepAmount(100, 8), 3);
    }

    [Fact]
    public void Falloff_is_full_in_the_center_and_soft_at_the_edge()
    {
        Assert.Equal(1f, Smudge.Falloff(0, 0, 9));
        Assert.True(Smudge.Falloff(4, 0, 9) < Smudge.Falloff(2, 0, 9));
        Assert.Equal(1f, Smudge.Falloff(1, 1, 2));
    }
}

public class BrushFormatTests
{
    private static readonly BrushPreset Sample = new()
    {
        Name = "Ink", Shape = BrushShape.Diamond, Size = 5, Spacing = 2, Texture = BrushTexture.Ordered, Density = 40, Opacity = 80, Softness = 30,
        StartTaper = 10, EndTaper = 20, TaperMinSize = 15, TaperOpacity = true, PressureSize = 70, PressureOpacity = 20, SpeedSize = -30,
        PositionJitter = 2, SizeJitter = 10, HueJitter = 15, SaturationJitter = 5, BrightnessJitter = 8, ColorSource = BrushColorSource.AlongStroke, ColorPeriod = 48,
    };

    internal static BrushTip Tip(int w, int h)
    {
        var image = new PixelImage(w, h);
        Array.Fill(image.Pixels, new Color32(255, 255, 255));
        return BrushTip.FromImage(image)!;
    }

    [Fact]
    public void Brush_file_round_trips_every_setting()
    {
        var read = BrushFormat.ParseFile(BrushFormat.SerializeFile(Sample), "fallback");
        Assert.NotNull(read);
        Assert.NotEqual(Sample.Id, read.Id);
        Assert.Equal(Sample with { Id = read.Id }, read);
    }

    [Fact]
    public void Tip_shape_settings_round_trip_and_are_left_out_at_their_defaults()
    {
        var shaped = Sample with
        {
            Angle = 30, FollowStroke = true, Roundness = 40, Count = 3, AngleJitter = 20, OpacityJitter = 50, FlipJitter = true,
            Texture = BrushTexture.Halftone, ColorSource = BrushColorSource.Rainbow, ColorCurve = BrushColorCurve.Step, SecondaryOpacity = 40, SoftEdge = BrushSoftEdge.Dither,
        };
        var read = BrushFormat.ParseFile(BrushFormat.SerializeFile(shaped), "x");
        Assert.Equal(shaped with { Id = read!.Id }, read);
        Assert.Equal("halftone", BrushFormat.Write(shaped)["texture"]!.GetValue<string>());
        // 기본값 그대로인 브러시는 예전 앱(1.14.172 이하)이 모르는 키를 쓰지 않는다
        var plain = BrushFormat.Write(Sample);
        foreach (var key in new[] { "angle", "followStroke", "roundness", "count", "angleJitter", "opacityJitter", "flipJitter", "colorCurve", "softEdge", "secondaryOpacity" })
            Assert.False(plain.ContainsKey(key), key);
    }

    [Fact]
    public void New_engine_settings_round_trip_and_strict_reading_checks_links()
    {
        var full = Sample with
        {
            Flow = 30, BuildUp = true, Airbrush = true, AirbrushRate = 40, Blend = BrushBlend.Overlay, Mix = 25,
            Texture = BrushTexture.Image, TextureImage = Tip(4, 4), TextureScale = 3, TextureAngle = 45, TextureInvert = true,
            Tip = Tip(3, 3), ExtraTips = new([Tip(5, 5)]), TipOrder = BrushTipOrder.Random,
            DualMode = BrushDualMode.Subtract, DualShape = BrushShape.Diamond, DualSize = 6, DualScatter = 5, DualCount = 4,
            Engine = BrushEngine.Bristle, Hairs = 20, InkLength = 300, Reach = 40, SketchDensity = 55,
            Dynamics = new([
                new BrushDynamic { Input = BrushInputKind.Tilt, Target = BrushTarget.Angle, Min = -90, Max = 90, Curve = BrushCurve.From([(0, 0), (40, 70), (100, 100)]), Length = 80 },
                new BrushDynamic { Input = BrushInputKind.Random, Target = BrushTarget.ColorMix, Max = 60 },
            ]),
        };
        var read = BrushFormat.ParseFile(BrushFormat.SerializeFile(full), "x");
        Assert.Equal(full with { Id = read!.Id }, read);
        foreach (var key in new[] { "flow", "buildUp", "airbrush", "blend", "mix", "textureImage", "extraTips", "dualMode", "dynamics", "engine", "hairs", "reach" })
            Assert.False(BrushFormat.Write(Sample).ContainsKey(key), key);

        string bad = BrushFormat.SerializeFile(full).Replace("\"max\": 90", "\"max\": 900");
        var context = new AssetReadContext("assets/brushes/x.json", strict: true) { AssetId = "a.b" };
        Assert.Null(BrushFormat.ReadFile(Encoding.UTF8.GetBytes(bad), context, "a.b"));
        Assert.Equal(["brush.dynamics"], context.Issues.Select(i => i.Detail));
    }

    [Fact]
    public void Strict_reading_rejects_unknown_keys_and_out_of_range_values()
    {
        string json = BrushFormat.SerializeFile(Sample).Replace("\"size\": 5", "\"size\": 99").Replace("\"name\": \"Ink\"", "\"name\": \"Ink\", \"extra\": 1");
        var context = new AssetReadContext("assets/brushes/x.json", strict: true) { AssetId = "a.b" };
        Assert.Null(BrushFormat.ReadFile(Encoding.UTF8.GetBytes(json), context, "a.b"));
        Assert.Equal(["brush.extra", "brush.size"], context.Issues.Select(i => i.Detail).Order());

        var lenient = BrushFormat.ParseFile(json, "x");
        Assert.Equal(BrushFootprint.MaxSize, lenient!.Size);
    }

    [Fact]
    public void Files_that_are_not_brushes_are_refused()
    {
        Assert.Null(BrushFormat.ParseFile("{\"format\":\"chickxel-shapes\",\"version\":1,\"set\":{}}", "x"));
        Assert.Null(BrushFormat.ParseFile("not json", "x"));
        Assert.Null(BrushFormat.ParseFile("{\"format\":\"chickxel-brush\",\"version\":9,\"brush\":{}}", "x"));
    }

    [Fact]
    public void Library_round_trips_and_drops_duplicate_ids()
    {
        var library = new BrushLibrary();
        library.Presets.Add(Sample);
        library.Presets.Add(Sample with { Name = "Copy" });
        var read = BrushLibrary.Parse(library.Serialize());
        Assert.NotNull(read);
        Assert.Equal([Sample], read.Presets);
        Assert.Equal("ink (2)", read.UniqueName("ink"));
        Assert.Equal("Ink", read.UniqueName("Ink", Sample.Id));
    }

    [Fact]
    public void Missing_file_starts_with_defaults_and_broken_file_is_kept_aside()
    {
        string dir = Path.Combine(Path.GetTempPath(), "chickxel-brush-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, BrushLibrary.FileName);
            var defaults = BrushPreset.Defaults(["a", "b", "c", "d", "e", "f", "g"]);
            Assert.Equal(7, BrushLibrary.Load(path, defaults).Presets.Count);
            File.WriteAllText(path, "{ broken");
            Assert.Equal(7, BrushLibrary.Load(path, defaults).Presets.Count);
            Assert.True(File.Exists(path + ".bad"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Brush_asset_survives_a_package_round_trip_and_raises_the_minimum_app_version()
    {
        var builder = new AssetPackageBuilder(AssetSamples.Header());
        var asset = BrushAsset.From(Sample);
        builder.Add(AssetKinds.Brush, asset, AssetPreview.Package(asset));
        using var stream = new MemoryStream();
        var manifest = builder.Write(stream);
        Assert.Equal(AssetKinds.BrushMinAppVersion, manifest.MinAppVersion);

        var package = AssetPackageValidator.Read(new MemoryStream(stream.ToArray()));
        var item = Assert.Single(package.Items);
        var read = Assert.IsType<BrushAsset>(item.Data);
        Assert.Equal(Sample with { Id = item.Entry.Id }, read.Preset);
        Assert.StartsWith("assets/brushes/", item.Entry.Path);
    }
}
