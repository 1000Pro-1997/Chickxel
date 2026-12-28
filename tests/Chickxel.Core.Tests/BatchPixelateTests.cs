using System.Text.Json;
using Chickxel.Core.Cli;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Tests;

public class BatchPixelateTests
{
    /// <summary>16×16 그림을 8배로 키운 원본(칸 크기 8의 "AI 그림" 흉내): 투명 바탕 위 여러 색 덩어리.</summary>
    private static PixelImage Source(int seed = 1)
    {
        var rng = new Random(seed);
        Color32[] colors = [new(200, 40, 40), new(40, 160, 220), new(240, 220, 80), new(30, 30, 40)];
        var small = new PixelImage(16, 16);
        for (int y = 2; y < 14; y++)
            for (int x = 2; x < 14; x++)
                small[x, y] = colors[(x / 3 + y / 3 + rng.Next(2)) % colors.Length];
        return Chickxel.Core.Edit.ImageTransform.ScaleNearest(small, 128, 128);
    }

    /// <summary>설정 그대로 한 번 도는 프리셋(최적화하는 칸 없음).</summary>
    private static PixelatePresetSpec Manual()
        => new("manual", new PixelateSettings { Background = new BackgroundSettings { Mode = BackgroundMode.None } },
            new PixelateOptimizeOptions { Params = OptimizeParam.None, MaxTrials = 1, MaxTime = TimeSpan.Zero });

    private static readonly BatchPixelateHost Host = new(path => new PixelateBatchSource(PngIO.Load(path)));

    private static string Write(PixelImage image, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        PngIO.Save(image, path);
        return path;
    }

    private static BatchResult Run(BatchPixelateOptions options, bool recursive, params string[] inputs)
    {
        var missing = new List<string>();
        var found = BatchPixelate.Find(inputs, recursive, options.OutFolder, missing);
        Assert.Empty(missing);
        return BatchPixelate.Run(found, Manual(), options, Host);
    }

    [Fact]
    public void Folder_IsConverted_WithTheSameResultAsRunningThePresetDirectly()
    {
        using var dir = new TempDir();
        var a = Write(Source(1), dir.File("art/a.png"));
        Write(Source(2), dir.File("art/sub/b.png"));
        File.WriteAllText(dir.File("art/notes.txt"), "not an image");
        var before = File.ReadAllBytes(a);

        var result = Run(new BatchPixelateOptions { OutFolder = dir.File("out") }, recursive: true, dir.File("art"));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(2, result.Items.Count);
        var settings = Manual().Start;
        var expected = Pixelator.Run(Source(1), settings).CommonFrames()[0];
        var actual = PngIO.Load(dir.File("out/a.png"));
        Assert.True(actual.ContentEquals(expected));
        Assert.True(actual.Width < 64, $"정리한 그림은 원본(128)보다 훨씬 작아야 함: {actual.Width}");
        Assert.True(File.Exists(dir.File("out/sub/b.png")));
        Assert.True(before.AsSpan().SequenceEqual(File.ReadAllBytes(a))); // 원본은 그대로
    }

    [Fact]
    public void DefaultFolder_IsBesideTheSource_AndIsNotReadAgain()
    {
        using var dir = new TempDir();
        Write(Source(), dir.File("art/a.png"));

        var first = Run(new BatchPixelateOptions(), recursive: true, dir.File("art"));
        var second = Run(new BatchPixelateOptions(), recursive: true, dir.File("art"));

        Assert.Equal((0, 0), (first.ExitCode, second.ExitCode));
        Assert.True(File.Exists(dir.File("art/pixelated/a.png")));
        Assert.Single(second.Items); // 지난 결과를 원본으로 읽지 않음
        Assert.False(Directory.Exists(dir.File("art/pixelated/pixelated")));
    }

    [Fact]
    public void ResultThatWouldOverwriteItsSource_IsRefused()
    {
        using var dir = new TempDir();
        var a = Write(Source(), dir.File("a.png"));
        var before = File.ReadAllBytes(a);

        var result = BatchPixelate.Run([new BatchInput(a)], Manual(), new BatchPixelateOptions { OutFolder = dir.Path }, Host);

        Assert.Equal((1, BatchItemStatus.Failed), (result.ExitCode, result.Items[0].Status));
        Assert.True(before.AsSpan().SequenceEqual(File.ReadAllBytes(a)));
    }

    [Fact]
    public void SameNameFromTwoFormats_TheSecondFails_InsteadOfOverwriting()
    {
        using var dir = new TempDir();
        var png = Write(Source(1), dir.File("in/a.png"));
        var bmp = dir.File("in/a.bmp");
        File.Copy(png, bmp);

        var result = BatchPixelate.Run([new BatchInput(bmp), new BatchInput(png)], Manual(), new BatchPixelateOptions { OutFolder = dir.File("out") }, Host);

        Assert.Equal([BatchItemStatus.Done, BatchItemStatus.Failed], result.Items.Select(i => i.Status));
    }

    [Fact]
    public void ChickxelFormat_WritesAProject_WithOneFramePerSourceFrame()
    {
        using var dir = new TempDir();
        // 두 프레임을 가로로 이어 붙인 원본(앱이 움직이는 그림을 넘기는 모양)
        var sheet = new PixelImage(256, 128);
        sheet.Blit(Source(1), 0, 0);
        sheet.Blit(Source(2), 128, 0);
        var path = Write(sheet, dir.File("walk.png"));
        var host = new BatchPixelateHost(p => new PixelateBatchSource(PngIO.Load(p), Frames: 2, Columns: 2, Rows: 1), FrameDurationMs: 80);

        var result = BatchPixelate.Run([new BatchInput(path)], Manual(), new BatchPixelateOptions { OutFolder = dir.File("out"), Format = PixelateOutputFormat.Chickxel }, host);
        var png = BatchPixelate.Run([new BatchInput(path)], Manual(), new BatchPixelateOptions { OutFolder = dir.File("png") }, host);

        Assert.Equal((0, 0), (result.ExitCode, png.ExitCode));
        var project = ProjectIO.Load(dir.File("out/walk.chickxel"), null);
        Assert.Equal(2, project.Frames.Count);
        Assert.Equal(80, project.Frames[1].DurationMs);
        Assert.False(project.IsCelEmpty(0, 0));
        Assert.Equal(["walk_001.png", "walk_002.png"], Directory.GetFiles(dir.File("png")).Select(Path.GetFileName).Order());
        Assert.True(PngIO.Load(dir.File("png/walk_002.png")).ContentEquals(project.Flatten(1)));
    }

    [Fact]
    public void UnreadableOrEmptyImage_FailsAlone_AndDryRunWritesNothing()
    {
        using var dir = new TempDir();
        var good = Write(Source(), dir.File("good.png"));
        var blank = Write(new PixelImage(32, 32), dir.File("blank.png"));
        var broken = dir.File("broken.png");
        File.WriteAllText(broken, "x");
        var host = new BatchPixelateHost(p => p == broken ? null : PngIO.Load(p) is var i ? new PixelateBatchSource(i) : null);
        var inputs = new[] { new BatchInput(blank), new BatchInput(broken), new BatchInput(good) };

        var dry = BatchPixelate.Run(inputs, Manual(), new BatchPixelateOptions { OutFolder = dir.File("out"), DryRun = true }, host);
        Assert.False(Directory.Exists(dir.File("out")));
        Assert.All(dry.Items, i => Assert.Equal(BatchItemStatus.Planned, i.Status));

        var result = BatchPixelate.Run(inputs, Manual(), new BatchPixelateOptions { OutFolder = dir.File("out") }, host);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal([BatchItemStatus.Failed, BatchItemStatus.Failed, BatchItemStatus.Done], result.Items.Select(i => i.Status));
        Assert.Equal(["good.png"], Directory.GetFiles(dir.File("out")).Select(Path.GetFileName));
    }

    [Fact]
    public void OptimizingPreset_WritesTheBestTrial_AndReportsProgress()
    {
        using var dir = new TempDir();
        var path = Write(Source(), dir.File("a.png"));
        var preset = Manual() with { Options = new PixelateOptimizeOptions { Params = OptimizeParam.Colors, MaxTrials = 6, MaxTime = TimeSpan.Zero, MaxDegreeOfParallelism = 1 } };
        var seen = new Progress();

        var result = BatchPixelate.Run([new BatchInput(path)], preset, new BatchPixelateOptions { OutFolder = dir.File("out") }, Host, seen);

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(dir.File("out/a.png")));
        Assert.Equal(1.0, seen.Work!.Fraction);
    }

    [Fact]
    public void OptimizingPreset_WithoutATimeLimit_WritesTheSameBytesEveryRun()
    {
        // 도움말이 알리는 것: 제한 시간이 없으면(시도 수로만 끝남) 작업 스레드가 여럿이어도 같은 그림에 같은 결과.
        using var dir = new TempDir();
        var path = Write(Source(), dir.File("a.png"));
        var preset = Manual() with
        {
            Options = new PixelateOptimizeOptions
            {
                Params = OptimizeParam.Colors | OptimizeParam.DownsampleMode | OptimizeParam.Cleanup,
                MaxTrials = 40,
                MaxTime = TimeSpan.Zero,
                MaxDegreeOfParallelism = 4,
            },
        };

        var first = BatchPixelate.Run([new BatchInput(path)], preset, new BatchPixelateOptions { OutFolder = dir.File("one") }, Host);
        var second = BatchPixelate.Run([new BatchInput(path)], preset, new BatchPixelateOptions { OutFolder = dir.File("two") }, Host);

        Assert.Equal((0, 0), (first.ExitCode, second.ExitCode));
        Assert.True(File.ReadAllBytes(dir.File("one/a.png")).AsSpan().SequenceEqual(File.ReadAllBytes(dir.File("two/a.png"))));
    }

    private sealed class Progress : IBatchObserver
    {
        public WorkProgress? Work { get; private set; }
        public void Started(int index, int count, string path, WorkProgress work) => Work = work;
        public void Finished(int index, int count, BatchItemResult result) { }
    }

    [Fact]
    public void Cli_Pixelate_ResolvesPresetsThroughTheHost()
    {
        using var dir = new TempDir();
        var path = Write(Source(), dir.File("a.png"));
        var saved = new List<(string, string)>();
        var host = new CliHost
        {
            Program = "Chickxel",
            Version = "1.0.0",
            Pixelate = Host,
            Presets = () => [new CliPresetInfo("Plain", false), new CliPresetInfo("Quick", true, TimeLimitSeconds: 30)],
            FindPreset = name => name.Equals("plain", StringComparison.OrdinalIgnoreCase) ? Manual()
                : name == "broken.json" ? throw new InvalidDataException("bad json") : null,
            SavePreset = (name, file) =>
            {
                saved.Add((name, file));
                return name == "Plain";
            },
        };
        (int Exit, string Out, string Err) Cli(params string[] args)
        {
            var output = new StringWriter();
            var error = new StringWriter();
            return (CliRunner.Run(args, host, output, error), output.ToString(), error.ToString());
        }

        var list = Cli("pixelate", "--list-presets");
        Assert.Equal(0, list.Exit);
        var lines = list.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["Plain", "Quick"], lines.Select(l => l.Trim().Split("  ")[0]));
        Assert.DoesNotContain("30", lines[0]);
        Assert.Contains("30", lines[1]); // 제한 시간이 있는 프리셋은 그 시간을 보임(실행마다 결과가 다를 수 있음)
        using (var json = JsonDocument.Parse(Cli("pixelate", "--list-presets", "--json").Out))
        {
            var presets = json.RootElement.GetProperty("presets");
            Assert.True(presets[1].GetProperty("optimizes").GetBoolean());
            Assert.Equal([0, 30], presets.EnumerateArray().Select(e => e.GetProperty("timeLimitSeconds").GetInt32()));
        }

        Assert.Equal(2, Cli("pixelate", path, "--preset", "Nope").Exit);        // 없는 프리셋 = 쓰는 법 오류
        Assert.Equal(2, Cli("pixelate", path, "--preset", "broken.json").Exit);
        Assert.Equal(0, Cli("pixelate", "--preset", "Plain", "--export-preset", dir.File("p.json")).Exit);
        Assert.Equal(2, Cli("pixelate", "--preset", "Other", "--export-preset", dir.File("p.json")).Exit);
        Assert.Equal(2, saved.Count);

        var run = Cli("pixelate", path, "--preset", "PLAIN", "--out", dir.File("out"));
        Assert.Equal(0, run.Exit);
        Assert.True(File.Exists(dir.File("out/a.png")));
        Assert.Contains("a.png", run.Out);
    }
}
