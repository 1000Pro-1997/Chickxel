using System.Text;
using System.Text.Json;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Cli;

/// <summary>
/// <c>pixelate --list-presets</c>에 보일 프리셋 하나: 이름, 자동 최적화까지 도는지, 기본 프리셋이면 화면 언어와 상관없는 고정 이름(<c>--preset</c>에 이름 대신 쓸 수 있음),
/// 자동 최적화의 제한 시간(초, 0 = 없음). 제한 시간이 있으면 그 시간 안에 돌린 시도까지만 보므로 같은 그림도 실행마다 결과가 다를 수 있고,
/// 없으면 시도 수로만 끝나 같은 그림에 같은 결과가 나온다.
/// </summary>
public sealed record CliPresetInfo(string Name, bool Optimizes, string? Id = null, int TimeLimitSeconds = 0);

/// <summary>
/// 명령을 돌리는 쪽(앱)이 넘기는 것: 도움말에 보일 실행 파일 이름과 버전, 내보내기에 쓸 암호·MP4 쓰기, 픽셀로 정리 프리셋 목록·찾기·파일로 쓰기와 그림 풀기.
/// 앱의 설정·열쇠 파일·ffmpeg 위치는 Core가 모르므로 모두 여기로 받는다.
/// </summary>
public sealed class CliHost
{
    /// <summary>도움말의 쓰는 법에 보일 실행 파일 이름(예: <c>Chickxel.exe</c>).</summary>
    public required string Program { get; init; }
    public required string Version { get; init; }
    public BatchExportHost Export { get; init; } = new();
    /// <summary>픽셀로 정리 프리셋 목록(앱에 저장된 차례).</summary>
    public Func<IReadOnlyList<CliPresetInfo>> Presets { get; init; } = () => [];
    /// <summary>이름(대소문자 무시) 또는 프리셋 파일 경로로 프리셋을 찾는다. 없으면 null, 파일이 깨졌으면 <see cref="InvalidDataException"/>.</summary>
    public Func<string, PixelatePresetSpec?> FindPreset { get; init; } = _ => null;
    /// <summary>그 이름의 프리셋을 파일로 쓴다(<c>--preset 파일</c>로 다시 읽는 모양). 그런 프리셋이 없으면 false.</summary>
    public Func<string, string, bool> SavePreset { get; init; } = (_, _) => false;
    public required BatchPixelateHost Pixelate { get; init; }
}

/// <summary>
/// 창 없는 명령 실행: 인자를 해석해(<see cref="CliArguments"/>) 일괄 실행기를 돌리고 진행·결과를 글 또는 JSON으로 쓴다.
/// 종료 코드: 0 = 모두 성공, 1 = 실패·건너뛴 결과·없는 입력이 있음, 2 = 쓰는 법이 틀림(아무것도 하지 않음).
/// </summary>
public static class CliRunner
{
    public const int ExitOk = 0, ExitFailed = 1, ExitUsage = 2;

    /// <param name="output">보통 글(진행·결과·도움말).</param>
    /// <param name="error">오류 글.</param>
    public static int Run(IReadOnlyList<string> args, CliHost host, TextWriter output, TextWriter error, CancellationToken token = default)
    {
        var parsed = CliArguments.Parse(args);
        if (parsed.Command is not { } command)
        {
            error.WriteLine(DomainStrings.FormatCli_Error(message: parsed.Error ?? ""));
            error.WriteLine(DomainStrings.FormatCli_SeeHelp(command: parsed.Topic is { } topic ? $"{host.Program} {topic} --help" : $"{host.Program} --help"));
            return ExitUsage;
        }
        StreamWriter? log = null;
        if (command.Output.LogPath is { } logPath)
        {
            try
            {
                var full = Path.GetFullPath(logPath);
                if (Path.GetDirectoryName(full) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
                log = new StreamWriter(full, append: false, new UTF8Encoding(false)) { AutoFlush = true };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                error.WriteLine(DomainStrings.FormatCli_Error(message: DomainStrings.FormatCli_LogFailed(path: logPath, error: ex.Message)));
                return ExitUsage;
            }
            output = new TeeWriter(output, log);
            error = new TeeWriter(error, log);
        }
        using (log)
        {
            return command switch
            {
                CliHelpCommand help => Help(help, host, output),
                CliVersionCommand => Version(host, output),
                CliExportCommand export => Export(export, host, output, error, token),
                CliPixelateCommand pixelate => Pixelate(pixelate, host, output, error, token),
                _ => ExitUsage,
            };
        }
    }

    private static int Help(CliHelpCommand help, CliHost host, TextWriter output)
    {
        output.WriteLine(CliHelp.Text(help.Topic, host.Program, host.Version));
        return ExitOk;
    }

    private static int Version(CliHost host, TextWriter output)
    {
        output.WriteLine($"Chickxel {host.Version}");
        return ExitOk;
    }

    private static int Export(CliExportCommand command, CliHost host, TextWriter output, TextWriter error, CancellationToken token)
    {
        var missing = new List<string>();
        var inputs = BatchExport.Find(command.Inputs, command.Recursive, missing);
        var report = new Report(CliArguments.ExportName, command.Output, command.Options.DryRun, output, error);
        report.Missing(missing);
        if (inputs.Count == 0 && missing.Count == 0) report.Problem(DomainStrings.Cli_NoFilesFound);
        var result = BatchExport.Run(inputs, command.Options, host.Export, report, token);
        return report.Finish(result);
    }

    private static int Pixelate(CliPixelateCommand command, CliHost host, TextWriter output, TextWriter error, CancellationToken token)
    {
        if (command.ListPresets)
        {
            var presets = host.Presets();
            if (command.Output.Json)
                output.WriteLine(Json(w =>
                {
                    w.WriteStartArray("presets");
                    foreach (var p in presets)
                    {
                        w.WriteStartObject();
                        w.WriteString("name", p.Name);
                        if (p.Id is null) w.WriteNull("id");
                        else w.WriteString("id", p.Id);
                        w.WriteBoolean("optimizes", p.Optimizes);
                        w.WriteNumber("timeLimitSeconds", p.TimeLimitSeconds);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }));
            else
                foreach (var p in presets)
                    output.WriteLine(p.Name + (p.Id is { } id ? $"  [{id}]" : "") + (p.Optimizes ? "  " + DomainStrings.Cli_PresetOptimizes : "")
                        + (p.TimeLimitSeconds > 0 ? "  " + DomainStrings.FormatCli_PresetTimeLimit(seconds: p.TimeLimitSeconds) : ""));
            return ExitOk;
        }
        int Usage(string message)
        {
            error.WriteLine(DomainStrings.FormatCli_Error(message: message));
            error.WriteLine(DomainStrings.FormatCli_SeeHelp(command: $"{host.Program} {CliArguments.PixelateName} --help"));
            return ExitUsage;
        }
        PixelatePresetSpec? preset;
        try
        {
            if (command.ExportPreset is { } file)
            {
                if (!host.SavePreset(command.Preset!, file)) return Usage(DomainStrings.FormatCli_Error_NoPreset(name: command.Preset!));
                if (!command.Output.Quiet && !command.Output.Json) output.WriteLine(DomainStrings.FormatCli_PresetSaved(path: Path.GetFullPath(file)));
                return ExitOk;
            }
            preset = host.FindPreset(command.Preset!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return Usage(DomainStrings.FormatCli_Error_PresetUnreadable(name: command.Preset!, error: ex.Message));
        }
        if (preset is null) return Usage(DomainStrings.FormatCli_Error_NoPreset(name: command.Preset!));

        var missing = new List<string>();
        var inputs = BatchPixelate.Find(command.Inputs, command.Recursive, command.Options.OutFolder, missing);
        var report = new Report(CliArguments.PixelateName, command.Output, command.Options.DryRun, output, error);
        report.Missing(missing);
        if (inputs.Count == 0 && missing.Count == 0) report.Problem(DomainStrings.Cli_NoFilesFound);
        var result = BatchPixelate.Run(inputs, preset, command.Options, host.Pixelate, report, token);
        return report.Finish(result);
    }

    /// <summary>JSON 글. ASCII가 아닌 글자는 \\uXXXX로 적어, 받는 쪽이 출력 인코딩(콘솔 코드 페이지·UTF-8)을 몰라도 읽을 수 있다.</summary>
    private static string Json(Action<Utf8JsonWriter> body)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            body(w);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>진행·결과를 글로 쓰거나(입력마다) 모아서 JSON 한 덩어리로 쓴다. 오류 글은 늘 오류 출력으로(조용히 해도).</summary>
    private sealed class Report(string command, CliOutputOptions options, bool dryRun, TextWriter output, TextWriter error) : IBatchObserver
    {
        private readonly List<string> _missing = [];
        private readonly List<string> _problems = [];
        private bool Text => !options.Quiet && !options.Json;

        public void Missing(IReadOnlyList<string> paths)
        {
            _missing.AddRange(paths);
            foreach (var p in paths) error.WriteLine(DomainStrings.FormatCli_Error(message: DomainStrings.FormatCli_MissingInput(path: p)));
        }

        /// <summary>입력과 상관없는 문제(찾은 파일 없음) — 종료 코드 1.</summary>
        public void Problem(string message)
        {
            _problems.Add(message);
            error.WriteLine(DomainStrings.FormatCli_Error(message: message));
        }

        public void Started(int index, int count, string path, WorkProgress work)
        {
            if (Text) output.WriteLine($"[{index + 1}/{count}] {Shown(path)}");
        }

        public void Finished(int index, int count, BatchItemResult r)
        {
            if (Text)
            {
                foreach (var file in r.Outputs) output.WriteLine("  " + DomainStrings.FormatCli_Line_Output(path: Shown(file)));
                foreach (var w in r.Warnings) output.WriteLine("  " + DomainStrings.FormatCli_Line_Warning(message: w));
                if (r.Status == BatchItemStatus.Nothing) output.WriteLine("  " + DomainStrings.Cli_Line_Nothing);
            }
            // 건너뜀·실패는 조용히 해도 알린다(JSON이면 글은 오류 출력으로만).
            var problems = Text ? output : error;
            string indent = Text ? "  " : Shown(r.Input) + ": ";
            foreach (var line in BatchText.Problems(r, Shown)) problems.WriteLine(indent + line);
        }

        public int Finish(BatchResult result)
        {
            int exit = result.ExitCode != 0 || _missing.Count > 0 || _problems.Count > 0 ? ExitFailed : ExitOk;
            var (ok, failed, nothing, files, skipped) = BatchText.Counts(result, _missing.Count);
            if (options.Json)
            {
                output.WriteLine(Json(w =>
                {
                    w.WriteString("command", command);
                    w.WriteBoolean("dryRun", dryRun);
                    w.WriteNumber("exitCode", exit);
                    w.WriteBoolean("cancelled", result.Cancelled);
                    w.WriteStartObject("summary");
                    w.WriteNumber("ok", ok);
                    w.WriteNumber("failed", failed);
                    w.WriteNumber("nothingToDo", nothing);
                    w.WriteNumber("files", files);
                    w.WriteNumber("skippedFiles", skipped);
                    w.WriteEndObject();
                    w.WriteStartArray("missing");
                    foreach (var m in _missing) w.WriteStringValue(m);
                    w.WriteEndArray();
                    w.WriteStartArray("items");
                    foreach (var i in result.Items)
                    {
                        w.WriteStartObject();
                        w.WriteString("input", i.Input);
                        w.WriteString("status", StatusName(i));
                        w.WriteStartArray("outputs");
                        foreach (var f in i.Outputs) w.WriteStringValue(f);
                        w.WriteEndArray();
                        w.WriteStartArray("skipped");
                        foreach (var s in i.Skipped)
                        {
                            w.WriteStartObject();
                            w.WriteString("path", s.Path);
                            w.WriteString("reason", s.Reason);
                            w.WriteBoolean("outside", s.Outside);
                            w.WriteEndObject();
                        }
                        w.WriteEndArray();
                        w.WriteStartArray("warnings");
                        foreach (var m in i.Warnings) w.WriteStringValue(m);
                        w.WriteEndArray();
                        if (i.Error is null) w.WriteNull("error");
                        else w.WriteString("error", i.Error);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }));
            }
            else if (!options.Quiet) output.WriteLine(BatchText.Summary(result, dryRun, _missing.Count));
            // 밖을 가리켜 건너뛴 줄이 있으면 쓰는 방법을 한 번 알린다(조용히 해도 — 건너뜀 글과 같은 자리).
            if (result.Items.Any(i => i.Skipped.Any(s => s.Outside))) (options.Json ? error : output).WriteLine(DomainStrings.Cli_Hint_AllowOutside);
            return exit;
        }

        /// <summary>JSON의 상태 이름(언어와 무관).</summary>
        private static string StatusName(BatchItemResult i) => i.Status switch
        {
            BatchItemStatus.Done => i.Skipped.Count > 0 ? "partial" : "ok",
            BatchItemStatus.Planned => "planned",
            BatchItemStatus.Partial => "partial",
            BatchItemStatus.Nothing => "nothing",
            BatchItemStatus.Cancelled => "cancelled",
            _ => "failed",
        };

        /// <summary>글에 보일 경로: 지금 폴더 안이면 상대 경로, 밖이면 전체 경로.</summary>
        private static string Shown(string path)
        {
            var relative = Path.GetRelativePath(Environment.CurrentDirectory, path);
            return Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal) ? path : relative;
        }
    }

    /// <summary>쓴 글을 두 곳에 같이 쓴다(화면 + <c>--log</c> 파일).</summary>
    private sealed class TeeWriter(TextWriter first, TextWriter second) : TextWriter
    {
        public override Encoding Encoding => first.Encoding;

        public override void Write(char value)
        {
            first.Write(value);
            second.Write(value);
        }

        public override void Write(string? value)
        {
            first.Write(value);
            second.Write(value);
        }

        public override void WriteLine(string? value)
        {
            first.WriteLine(value);
            second.WriteLine(value);
        }

        public override void Flush()
        {
            first.Flush();
            second.Flush();
        }
    }
}
