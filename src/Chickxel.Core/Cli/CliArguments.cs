using System.Globalization;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Cli;

/// <summary>모든 명령에 붙는 출력 옵션: 조용히(<c>--quiet</c>), 결과를 JSON으로(<c>--json</c>), 출력 사본 파일(<c>--log</c>).</summary>
public sealed record CliOutputOptions(bool Quiet = false, bool Json = false, string? LogPath = null);

/// <summary>해석한 명령 하나.</summary>
public abstract record CliCommand(CliOutputOptions Output);

/// <summary><c>--help</c>·<c>&lt;명령&gt; --help</c>: <paramref name="Topic"/> = 명령 이름(null이면 전체 도움말).</summary>
public sealed record CliHelpCommand(string? Topic, CliOutputOptions Output) : CliCommand(Output);

/// <summary><c>--version</c>.</summary>
public sealed record CliVersionCommand(CliOutputOptions Output) : CliCommand(Output);

/// <summary><c>export</c>: 프로젝트(<c>.chickxel</c>)·애니메이션(<c>.chickxel-anim</c>) 파일과 폴더를 내보낸다.</summary>
public sealed record CliExportCommand(IReadOnlyList<string> Inputs, bool Recursive, BatchExportOptions Options, CliOutputOptions Output) : CliCommand(Output);

/// <summary>
/// <c>pixelate</c>: 그림 파일과 폴더를 픽셀로 정리 프리셋으로 바꾼다. <paramref name="ListPresets"/>면 프리셋 이름만 보이고,
/// <paramref name="ExportPreset"/>가 있으면 고른 프리셋을 그 파일에 쓰고 끝낸다.
/// </summary>
public sealed record CliPixelateCommand(IReadOnlyList<string> Inputs, bool Recursive, string? Preset, bool ListPresets, string? ExportPreset,
    BatchPixelateOptions Options, CliOutputOptions Output) : CliCommand(Output);

/// <summary>명령줄 해석 결과: 명령 또는 쓰는 법 오류(<paramref name="Error"/> — 종료 코드 2, <paramref name="Topic"/>은 안내할 도움말의 명령 이름).</summary>
public sealed record CliParseResult(CliCommand? Command, string? Error = null, string? Topic = null);

/// <summary>
/// 창 없이 도는 명령줄 해석(<c>export</c>·<c>pixelate</c>·<c>--help</c>·<c>--version</c>). 옵션 값은 <c>--out 폴더</c>와 <c>--out=폴더</c> 둘 다 받고,
/// <c>--</c> 뒤는 모두 입력 경로다. 모르는 옵션·빠진 값·맞지 않는 조합은 오류로 돌려준다(아무것도 실행하지 않음).
/// </summary>
public static class CliArguments
{
    public const string ExportName = "export";
    public const string PixelateName = "pixelate";

    /// <summary>명령줄이 창 없는 명령인지(첫 인자가 명령 이름·<c>--help</c>·<c>-h</c>·<c>--version</c>). 아니면 앱은 평소처럼 창을 띄운다.</summary>
    public static bool IsCommand(IReadOnlyList<string> args)
        => args.Count > 0 && args[0] is ExportName or PixelateName or "help" or "--help" or "-h" or "--version";

    public static CliParseResult Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return new CliParseResult(new CliHelpCommand(null, new CliOutputOptions()));
        var rest = new Reader(args, 1);
        switch (args[0])
        {
            case "--version":
                return new CliParseResult(new CliVersionCommand(new CliOutputOptions()));
            case "--help" or "-h":
                return new CliParseResult(new CliHelpCommand(null, new CliOutputOptions()));
            case "help":
                return args.Count == 1 ? new CliParseResult(new CliHelpCommand(null, new CliOutputOptions()))
                    : args[1] is ExportName or PixelateName ? new CliParseResult(new CliHelpCommand(args[1], new CliOutputOptions()))
                    : Fail(DomainStrings.FormatCli_UnknownCommand(name: args[1]), null);
            case ExportName:
                return ParseExport(rest);
            case PixelateName:
                return ParsePixelate(rest);
            default:
                return Fail(DomainStrings.FormatCli_UnknownCommand(name: args[0]), null);
        }
    }

    private static CliParseResult Fail(string message, string? topic) => new(null, message, topic);

    /// <summary>인자를 왼쪽부터 읽는다: 옵션 이름과 값(<c>--이름=값</c> 또는 다음 인자).</summary>
    private sealed class Reader(IReadOnlyList<string> args, int start)
    {
        private int _next = start;
        private string? _inline;
        private bool _onlyInputs;

        /// <summary>다음 인자. 옵션이면 <paramref name="option"/>에 이름(값을 붙여 썼으면 <see cref="Value"/>가 그 값), 입력 경로면 <paramref name="input"/>.</summary>
        public bool Next(out string? option, out string? input)
        {
            option = input = null;
            _inline = null;
            if (_next >= args.Count) return false;
            var a = args[_next++];
            if (_onlyInputs || !a.StartsWith('-') || a.Length == 1)
            {
                input = a;
                return true;
            }
            if (a == "--")
            {
                _onlyInputs = true;
                return Next(out option, out input);
            }
            int eq = a.StartsWith("--", StringComparison.Ordinal) ? a.IndexOf('=') : -1;
            option = eq < 0 ? a : a[..eq];
            if (eq >= 0) _inline = a[(eq + 1)..];
            return true;
        }

        /// <summary>방금 읽은 옵션의 값(붙여 쓴 값 또는 다음 인자). 없으면 null.</summary>
        public string? Value()
        {
            if (_inline is { } v)
            {
                _inline = null;
                return v;
            }
            return _next < args.Count ? args[_next++] : null;
        }

        /// <summary>값을 받지 않는 옵션에 <c>=값</c>을 붙였는지.</summary>
        public bool HasInline => _inline is not null;
    }

    /// <summary>모든 명령이 받는 옵션. 받았으면 true(<paramref name="error"/>가 있으면 쓰는 법 오류).</summary>
    private static bool Common(Reader r, string option, ref CliOutputOptions output, ref bool help, out string? error)
    {
        error = null;
        switch (option)
        {
            case "--help" or "-h":
                help = true;
                return true;
            case "--quiet" or "-q":
                output = output with { Quiet = true };
                return true;
            case "--json":
                output = output with { Json = true };
                return true;
            case "--log":
                if (r.Value() is { Length: > 0 } path) output = output with { LogPath = path };
                else error = DomainStrings.FormatCli_MissingValue(option: option);
                return true;
            default:
                return false;
        }
    }

    private static CliParseResult ParseExport(Reader r)
    {
        var inputs = new List<string>();
        var output = new CliOutputOptions();
        bool help = false, recursive = false, dryRun = false, allowOutside = false, onSave = false;
        string? outFolder = null, tag = null;
        BatchExportFormat? format = null;
        int? scale = null;
        (int From, int To)? frames = null;
        while (r.Next(out var option, out var input))
        {
            if (input is not null)
            {
                inputs.Add(input);
                continue;
            }
            if (Common(r, option!, ref output, ref help, out var error))
            {
                if (error is not null) return Fail(error, ExportName);
                if (r.HasInline) return Fail(DomainStrings.FormatCli_NoValueExpected(option: option!), ExportName);
                continue;
            }
            switch (option)
            {
                case "--recursive" or "-r":
                    recursive = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--allow-outside":
                    allowOutside = true;
                    break;
                case "--on-save":
                    onSave = true;
                    break;
                case "--out" or "-o":
                    if (r.Value() is not { Length: > 0 } o) return Fail(DomainStrings.FormatCli_MissingValue(option: option), ExportName);
                    outFolder = o;
                    break;
                case "--format" or "-f":
                    if (r.Value() is not { Length: > 0 } f) return Fail(DomainStrings.FormatCli_MissingValue(option: option), ExportName);
                    if (!BatchExportFormats.TryParse(f, out var parsed))
                        return Fail(DomainStrings.FormatCli_BadFormat(value: f, formats: string.Join(", ", BatchExportFormats.Names)), ExportName);
                    format = parsed;
                    break;
                case "--scale":
                    if (r.Value() is not { Length: > 0 } s) return Fail(DomainStrings.FormatCli_MissingValue(option: option), ExportName);
                    if (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1)
                        return Fail(DomainStrings.FormatCli_BadScale(value: s, max: SheetOptions.MaxScale), ExportName);
                    scale = n;
                    break;
                case "--tag":
                    if (r.Value() is not { Length: > 0 } t) return Fail(DomainStrings.FormatCli_MissingValue(option: option), ExportName);
                    tag = t;
                    break;
                case "--frames":
                    if (r.Value() is not { Length: > 0 } range) return Fail(DomainStrings.FormatCli_MissingValue(option: option), ExportName);
                    if (ParseRange(range) is not { } fr) return Fail(DomainStrings.FormatCli_BadFrames(value: range), ExportName);
                    frames = fr;
                    break;
                default:
                    return Fail(DomainStrings.FormatCli_UnknownOption(option: option!), ExportName);
            }
            if (r.HasInline) return Fail(DomainStrings.FormatCli_NoValueExpected(option: option!), ExportName);
        }
        if (help) return new CliParseResult(new CliHelpCommand(ExportName, output));
        if (inputs.Count == 0) return Fail(DomainStrings.Cli_NoInputs, ExportName);
        if (format is null && (scale is not null || tag is not null || frames is not null))
            return Fail(DomainStrings.Cli_NeedsFormat, ExportName);
        if (format is not null && onSave) return Fail(DomainStrings.Cli_OnSaveWithFormat, ExportName);
        if (tag is not null && frames is not null) return Fail(DomainStrings.Cli_TagAndFrames, ExportName);
        if (format is { } chosen && scale is { } wanted && wanted > BatchExportFormats.MaxScale(chosen))
            return Fail(DomainStrings.FormatCli_BadScale(value: wanted, max: BatchExportFormats.MaxScale(chosen)), ExportName);
        var options = new BatchExportOptions
        {
            Format = format,
            OutFolder = outFolder,
            Scale = scale,
            Tag = tag,
            Frames = frames,
            DryRun = dryRun,
            AllowOutside = allowOutside,
            OnSaveOnly = onSave,
        };
        return new CliParseResult(new CliExportCommand(inputs, recursive, options, output));
    }

    /// <summary>프레임 범위 <c>a-b</c> 또는 <c>a</c>(1부터, 끝 포함). 틀리면 null.</summary>
    private static (int From, int To)? ParseRange(string text)
    {
        var parts = text.Split('-');
        if (parts.Length is < 1 or > 2) return null;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int from) || from < 1) return null;
        int to = from;
        if (parts.Length == 2 && (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out to) || to < from)) return null;
        return (from, to);
    }

    private static CliParseResult ParsePixelate(Reader r)
    {
        var inputs = new List<string>();
        var output = new CliOutputOptions();
        bool help = false, recursive = false, dryRun = false, list = false;
        string? outFolder = null, preset = null, exportPreset = null;
        var format = PixelateOutputFormat.Png;
        while (r.Next(out var option, out var input))
        {
            if (input is not null)
            {
                inputs.Add(input);
                continue;
            }
            if (Common(r, option!, ref output, ref help, out var error))
            {
                if (error is not null) return Fail(error, PixelateName);
                if (r.HasInline) return Fail(DomainStrings.FormatCli_NoValueExpected(option: option!), PixelateName);
                continue;
            }
            switch (option)
            {
                case "--recursive" or "-r":
                    recursive = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--list-presets":
                    list = true;
                    break;
                case "--out" or "-o":
                    if (r.Value() is not { Length: > 0 } o) return Fail(DomainStrings.FormatCli_MissingValue(option: option), PixelateName);
                    outFolder = o;
                    break;
                case "--preset" or "-p":
                    if (r.Value() is not { Length: > 0 } p) return Fail(DomainStrings.FormatCli_MissingValue(option: option), PixelateName);
                    preset = p;
                    break;
                case "--export-preset":
                    if (r.Value() is not { Length: > 0 } e) return Fail(DomainStrings.FormatCli_MissingValue(option: option), PixelateName);
                    exportPreset = e;
                    break;
                case "--format" or "-f":
                    if (r.Value() is not { Length: > 0 } f) return Fail(DomainStrings.FormatCli_MissingValue(option: option), PixelateName);
                    if (f.Equals("png", StringComparison.OrdinalIgnoreCase)) format = PixelateOutputFormat.Png;
                    else if (f.Equals("chickxel", StringComparison.OrdinalIgnoreCase)) format = PixelateOutputFormat.Chickxel;
                    else return Fail(DomainStrings.FormatCli_BadFormat(value: f, formats: "png, chickxel"), PixelateName);
                    break;
                default:
                    return Fail(DomainStrings.FormatCli_UnknownOption(option: option!), PixelateName);
            }
            if (r.HasInline) return Fail(DomainStrings.FormatCli_NoValueExpected(option: option!), PixelateName);
        }
        if (help) return new CliParseResult(new CliHelpCommand(PixelateName, output));
        var options = new BatchPixelateOptions { OutFolder = outFolder, Format = format, DryRun = dryRun };
        if (list) return new CliParseResult(new CliPixelateCommand([], false, null, true, null, options, output));
        if (preset is null) return Fail(DomainStrings.Cli_NeedsPreset, PixelateName);
        if (exportPreset is null && inputs.Count == 0) return Fail(DomainStrings.Cli_NoInputs, PixelateName);
        return new CliParseResult(new CliPixelateCommand(inputs, recursive, preset, false, exportPreset, options, output));
    }
}
