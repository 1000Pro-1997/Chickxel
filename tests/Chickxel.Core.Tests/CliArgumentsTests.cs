using Chickxel.Core.Cli;

namespace Chickxel.Core.Tests;

public class CliArgumentsTests
{
    private static CliParseResult Parse(params string[] args) => CliArguments.Parse(args);

    [Theory]
    [InlineData(true, "export", "a.chickxel")]
    [InlineData(true, "pixelate", "--list-presets")]
    [InlineData(true, "--help")]
    [InlineData(true, "-h")]
    [InlineData(true, "--version")]
    [InlineData(true, "help", "export")]
    [InlineData(false)]
    [InlineData(false, "--mcp")]
    [InlineData(false, "hero.chickxel")]
    [InlineData(false, "--open", "export")]
    [InlineData(false, "--open-folder", "art")]
    [InlineData(false, "chickxel://asset/1")]
    public void OnlyCommandWordsAndHelpAreCommands_OtherArgumentsStillOpenTheWindow(bool expected, params string[] args)
        => Assert.Equal(expected, CliArguments.IsCommand(args));

    [Fact]
    public void Export_WithoutFormat_RunsSavedListWithDefaults()
    {
        var c = Assert.IsType<CliExportCommand>(Parse("export", "a.chickxel", "art").Command);
        Assert.Equal(["a.chickxel", "art"], c.Inputs);
        Assert.False(c.Recursive);
        Assert.Null(c.Options.Format);
        Assert.Null(c.Options.OutFolder);
        Assert.False(c.Options.DryRun);
        Assert.False(c.Options.AllowOutside);
        Assert.False(c.Options.OnSaveOnly);
        Assert.Equal(new CliOutputOptions(), c.Output);
    }

    [Fact]
    public void Export_ReadsEveryOption_InBothValueForms()
    {
        var c = Assert.IsType<CliExportCommand>(Parse("export", "-r", "--out=build/out", "art", "--format", "GIF", "--scale", "3", "--tag=walk",
            "--dry-run", "--allow-outside", "--quiet", "--json", "--log", "run.log").Command);
        Assert.True(c.Recursive);
        Assert.Equal("build/out", c.Options.OutFolder);
        Assert.Equal(BatchExportFormat.Gif, c.Options.Format);
        Assert.Equal(3, c.Options.Scale);
        Assert.Equal("walk", c.Options.Tag);
        Assert.True(c.Options.DryRun);
        Assert.True(c.Options.AllowOutside);
        Assert.Equal(new CliOutputOptions(Quiet: true, Json: true, LogPath: "run.log"), c.Output);
        Assert.Equal(["art"], c.Inputs);
    }

    [Theory]
    [InlineData("3-8", 3, 8)]
    [InlineData("5", 5, 5)]
    [InlineData("1-1", 1, 1)]
    public void Export_FrameRange_IsOneBasedInclusive(string text, int from, int to)
    {
        var c = Assert.IsType<CliExportCommand>(Parse("export", "a.chickxel", "--format", "frames", "--frames", text).Command);
        Assert.Equal((from, to), c.Options.Frames);
    }

    [Fact]
    public void DoubleDash_EndsOptions_SoDashNamesAreInputs()
    {
        var c = Assert.IsType<CliExportCommand>(Parse("export", "--dry-run", "--", "-weird.chickxel", "--out").Command);
        Assert.Equal(["-weird.chickxel", "--out"], c.Inputs);
        Assert.True(c.Options.DryRun);
    }

    [Theory]
    [InlineData("export")]                                                    // 입력 없음
    [InlineData("export", "a.chickxel", "--bogus")]                          // 모르는 옵션
    [InlineData("export", "a.chickxel", "--out")]                            // 값 없음
    [InlineData("export", "a.chickxel", "--format", "psd")]                  // 모르는 형식
    [InlineData("export", "a.chickxel", "--scale", "2")]                     // 형식 없이 배율
    [InlineData("export", "a.chickxel", "--tag", "walk")]                    // 형식 없이 태그
    [InlineData("export", "a.chickxel", "--format", "gif", "--scale", "11")] // GIF 배율은 10까지
    [InlineData("export", "a.chickxel", "--format", "png", "--scale", "17")] // 시트 배율은 16까지
    [InlineData("export", "a.chickxel", "--format", "png", "--scale", "0")]
    [InlineData("export", "a.chickxel", "--format", "png", "--scale", "x")]
    [InlineData("export", "a.chickxel", "--format", "png", "--frames", "0-2")]
    [InlineData("export", "a.chickxel", "--format", "png", "--frames", "8-3")]
    [InlineData("export", "a.chickxel", "--format", "png", "--frames", "1-2-3")]
    [InlineData("export", "a.chickxel", "--format", "png", "--tag", "a", "--frames", "1-2")]
    [InlineData("export", "a.chickxel", "--format", "png", "--on-save")]
    [InlineData("export", "a.chickxel", "--dry-run=yes")]                    // 값을 받지 않는 옵션
    [InlineData("export", "a.chickxel", "--quiet=1")]
    [InlineData("pixelate", "a.png")]                                        // 프리셋 없음
    [InlineData("pixelate", "--preset", "p")]                                // 입력 없음
    [InlineData("pixelate", "a.png", "--preset", "p", "--format", "gif")]
    [InlineData("help", "nothing")]
    public void WrongUsage_IsAnError_NotACommand(params string[] args)
    {
        var r = Parse(args);
        Assert.Null(r.Command);
        Assert.False(string.IsNullOrWhiteSpace(r.Error));
    }

    [Fact]
    public void ErrorsNameTheCommand_SoTheHintPointsAtItsHelp()
    {
        Assert.Equal("export", Parse("export", "--bogus").Topic);
        Assert.Equal("pixelate", Parse("pixelate", "a.png").Topic);
        Assert.Contains("--bogus", Parse("export", "--bogus").Error);
    }

    [Fact]
    public void GodotScaleLimit_IsTheSheetLimit_AndSixteenIsAccepted()
    {
        var c = Assert.IsType<CliExportCommand>(Parse("export", "a.chickxel", "-f", "godot-scene", "--scale", "16").Command);
        Assert.Equal((BatchExportFormat.GodotScene, 16), (c.Options.Format, c.Options.Scale));
        Assert.IsType<CliExportCommand>(Parse("export", "a.chickxel", "-f", "jpeg").Command);
    }

    [Fact]
    public void Help_AndVersion()
    {
        Assert.Null(Assert.IsType<CliHelpCommand>(Parse("--help").Command).Topic);
        Assert.Null(Assert.IsType<CliHelpCommand>(Parse("help").Command).Topic);
        Assert.Equal("export", Assert.IsType<CliHelpCommand>(Parse("export", "--help").Command).Topic);
        Assert.Equal("export", Assert.IsType<CliHelpCommand>(Parse("export", "a.chickxel", "--format", "gif", "-h").Command).Topic);
        Assert.Equal("pixelate", Assert.IsType<CliHelpCommand>(Parse("help", "pixelate").Command).Topic);
        Assert.IsType<CliVersionCommand>(Parse("--version").Command);
    }

    [Fact]
    public void Pixelate_Options()
    {
        var c = Assert.IsType<CliPixelateCommand>(Parse("pixelate", "art", "-p", "Quick", "-r", "-o", "out", "-f", "chickxel").Command);
        Assert.Equal(["art"], c.Inputs);
        Assert.Equal("Quick", c.Preset);
        Assert.True(c.Recursive);
        Assert.Equal("out", c.Options.OutFolder);
        Assert.Equal(PixelateOutputFormat.Chickxel, c.Options.Format);

        var list = Assert.IsType<CliPixelateCommand>(Parse("pixelate", "--list-presets").Command);
        Assert.True(list.ListPresets);

        var save = Assert.IsType<CliPixelateCommand>(Parse("pixelate", "--preset", "Quick", "--export-preset", "quick.json").Command);
        Assert.Equal(("Quick", "quick.json"), (save.Preset, save.ExportPreset));
    }
}
