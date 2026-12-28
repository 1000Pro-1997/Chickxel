using Chickxel.Core.IO;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Cli;

/// <summary>일괄 작업의 입력 파일 하나. <paramref name="Root"/> = 폴더로 준 입력이면 그 폴더(결과 폴더 아래에 같은 하위 폴더 구조로 쓸 때의 기준), 파일로 줬으면 null.</summary>
public sealed record BatchInput(string Path, string? Root = null);

/// <summary>입력 하나의 결과 상태.</summary>
public enum BatchItemStatus
{
    /// <summary>모두 씀.</summary>
    Done,
    /// <summary>쓰지 않고 계획만 세움(<c>--dry-run</c>).</summary>
    Planned,
    /// <summary>일부만 씀: 목록의 줄 하나가 실패함(나머지는 씀).</summary>
    Partial,
    /// <summary>내보낼 설정이 없어 아무것도 하지 않음(실패 아님).</summary>
    Nothing,
    /// <summary>실패(<see cref="BatchItemResult.Error"/>).</summary>
    Failed,
    /// <summary>취소해 끝내지 못함.</summary>
    Cancelled,
}

/// <summary>쓰지 않고 건너뛴 결과 하나와 까닭. <paramref name="Outside"/> = 기준 폴더 밖을 가리켜 건너뜀(밖에 쓰기를 허용하면 쓰는 것).</summary>
public sealed record BatchSkip(string Path, string Reason, bool Outside = false);

/// <summary>입력 하나의 결과: 쓴(계획한) 파일, 건너뛴 결과, 알림, 실패 글.</summary>
public sealed record BatchItemResult(string Input, BatchItemStatus Status, IReadOnlyList<string> Outputs, IReadOnlyList<BatchSkip> Skipped,
    IReadOnlyList<string> Warnings, string? Error = null)
{
    public static BatchItemResult Fail(string input, string error, IReadOnlyList<string>? warnings = null) => new(input, BatchItemStatus.Failed, [], [], warnings ?? [], error);

    /// <summary>종료 코드를 1로 만드는 결과인지(실패·일부만·취소, 또는 건너뛴 결과가 있음).</summary>
    public bool IsProblem => Status is BatchItemStatus.Failed or BatchItemStatus.Partial or BatchItemStatus.Cancelled || Skipped.Count > 0;
}

/// <summary>일괄 작업 전체 결과(입력 차례).</summary>
public sealed record BatchResult(IReadOnlyList<BatchItemResult> Items, bool Cancelled)
{
    /// <summary>종료 코드: 0 = 모두 성공(할 일이 없던 입력 포함), 1 = 실패·일부만·취소가 하나라도 있음.</summary>
    public int ExitCode => Cancelled || Items.Any(i => i.IsProblem) ? 1 : 0;
}

/// <summary>일괄 작업 결과를 사람이 읽는 글로(화면 언어) — 명령줄 출력과 폴더 일괄 내보내기 창이 같이 쓴다.</summary>
public static class BatchText
{
    /// <summary>입력 하나의 문제 줄들: 취소, 실패 글, 건너뛴 결과마다 한 줄(없으면 빈 목록). <paramref name="shown"/>은 경로를 보일 모양(null이면 그대로).</summary>
    public static IReadOnlyList<string> Problems(BatchItemResult item, Func<string, string>? shown = null)
    {
        var lines = new List<string>();
        lines.AddRange(item.Skipped.Select(s => DomainStrings.FormatCli_Line_Skipped(path: shown?.Invoke(s.Path) ?? s.Path, reason: s.Reason)));
        if (item.Status == BatchItemStatus.Cancelled) lines.Add(DomainStrings.Cli_Line_Cancelled);
        if (item.Error is { } message) lines.Add(DomainStrings.FormatCli_Line_Failed(message: message));
        return lines;
    }

    /// <summary>끝난 뒤 한 줄 요약: 성공·실패(<paramref name="missing"/> = 없던 입력 경로 수 포함)·할 일 없음·쓴 파일·건너뛴 파일 수.</summary>
    public static string Summary(BatchResult result, bool dryRun = false, int missing = 0)
    {
        var (ok, failed, nothing, files, skipped) = Counts(result, missing);
        return dryRun
            ? DomainStrings.FormatCli_Summary_DryRun(ok: ok, failed: failed, nothing: nothing, files: files, skipped: skipped)
            : DomainStrings.FormatCli_Summary(ok: ok, failed: failed, nothing: nothing, files: files, skipped: skipped);
    }

    /// <summary>요약에 쓰는 수: 문제없이 끝난 입력, 문제 있는 입력(+ 없던 경로), 할 일이 없던 입력, 쓴(쓸) 파일, 건너뛴 파일.</summary>
    public static (int Ok, int Failed, int Nothing, int Files, int Skipped) Counts(BatchResult result, int missing = 0)
        => (result.Items.Count(i => !i.IsProblem && i.Status != BatchItemStatus.Nothing), result.Items.Count(i => i.IsProblem) + missing,
            result.Items.Count(i => i.Status == BatchItemStatus.Nothing), result.Items.Sum(i => i.Outputs.Count), result.Items.Sum(i => i.Skipped.Count));
}

/// <summary>일괄 작업의 진행 알림(작업 스레드에서 부름). 입력마다 시작·끝을 한 번씩.</summary>
public interface IBatchObserver
{
    /// <param name="work">그 입력의 진행률(0~1 — 막대용). 취소는 실행기에 넘긴 토큰으로 한다.</param>
    void Started(int index, int count, string path, WorkProgress work);
    void Finished(int index, int count, BatchItemResult result);
}

/// <summary>일괄 실행기들이 같이 쓰는 경로 계산.</summary>
internal static class BatchPaths
{
    /// <summary><paramref name="path"/>가 <paramref name="folder"/> 안(그 폴더 자체나 하위)인지 — 전체 경로로 견준다(<c>..</c>·절대 경로로 밖을 가리키면 false).</summary>
    public static bool IsInside(string folder, string path)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(folder), Path.GetFullPath(path));
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
               && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }

    /// <summary>입력의 결과 폴더: <paramref name="outFolder"/>가 없으면 null(입력 옆), 폴더로 준 입력이면 그 폴더 기준 하위 폴더를 그대로 옮긴다.</summary>
    public static string? OutFolderFor(BatchInput input, string? outFolder)
    {
        if (outFolder is null) return null;
        var full = Path.GetFullPath(outFolder);
        if (input.Root is null) return full;
        var relative = Path.GetRelativePath(Path.GetFullPath(input.Root), Path.GetDirectoryName(Path.GetFullPath(input.Path))!);
        return relative == "." ? full : Path.Combine(full, relative);
    }

    /// <summary>
    /// 파일·폴더 입력을 파일 목록으로 편다: 파일은 그대로(없으면 <paramref name="missing"/>), 폴더는 <paramref name="accept"/>가 받는 파일을 이름순으로
    /// (<paramref name="recursive"/>면 하위 폴더까지 — 읽을 수 없는 폴더는 건너뜀). <paramref name="exclude"/> 폴더 안의 파일은 뺀다(결과 폴더를 다시 읽지 않게).
    /// </summary>
    public static List<BatchInput> Expand(IEnumerable<string> inputs, bool recursive, Func<string, bool> accept, List<string> missing, string? exclude = null)
    {
        var list = new List<BatchInput>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skip = exclude is null ? null : Path.GetFullPath(exclude);
        foreach (var input in inputs)
        {
            var full = Path.GetFullPath(input);
            if (File.Exists(full))
            {
                if (seen.Add(full)) list.Add(new BatchInput(full));
            }
            else if (Directory.Exists(full))
            {
                var options = new EnumerationOptions { RecurseSubdirectories = recursive, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
                foreach (var file in Directory.EnumerateFiles(full, "*", options).Where(accept).Order(StringComparer.OrdinalIgnoreCase))
                    if ((skip is null || !IsInside(skip, file)) && seen.Add(file)) list.Add(new BatchInput(file, full));
            }
            else missing.Add(input);
        }
        return list;
    }

    /// <summary>한 입력을 망가뜨린 예외 중 그 입력의 실패로 적고 다음 입력으로 넘어갈 것(읽기·쓰기·깨진 파일·맞지 않는 설정).</summary>
    public static bool IsItemFailure(Exception ex)
        => ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException or NotSupportedException
            or System.Text.Json.JsonException or FormatException or System.Security.SecurityException;
}
