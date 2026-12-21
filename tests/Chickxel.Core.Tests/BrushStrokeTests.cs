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

    [Fact]
    public void Brush_file_round_trips_every_setting()
    {
        var read = BrushFormat.ParseFile(BrushFormat.SerializeFile(Sample), "fallback");
        Assert.NotNull(read);
        Assert.NotEqual(Sample.Id, read.Id);
        Assert.Equal(Sample with { Id = read.Id }, read);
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
            var defaults = BrushPreset.Defaults(["a", "b", "c", "d", "e", "f"]);
            Assert.Equal(6, BrushLibrary.Load(path, defaults).Presets.Count);
            File.WriteAllText(path, "{ broken");
            Assert.Equal(6, BrushLibrary.Load(path, defaults).Presets.Count);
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
