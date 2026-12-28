using Chickxel.Core.Localization;

namespace Chickxel.Core.Cli;

/// <summary>명령줄 도움말 글(화면 언어 — <see cref="DomainStrings"/>). 실행 파일 이름과 형식 이름 목록을 채운다.</summary>
public static class CliHelp
{
    /// <param name="topic">명령 이름(<c>export</c>·<c>pixelate</c>). null이면 전체 도움말(명령 목록·공통 옵션·종료 코드·운영체제별 실행 방법).</param>
    public static string Text(string? topic, string program, string version) => topic switch
    {
        CliArguments.ExportName => DomainStrings.FormatCli_Help_Export(program: program, formats: string.Join(", ", BatchExportFormats.Names)),
        CliArguments.PixelateName => DomainStrings.FormatCli_Help_Pixelate(program: program, folder: BatchPixelate.DefaultFolderName)
            + Environment.NewLine + Environment.NewLine + DomainStrings.Cli_Help_PixelateRepeat,
        _ => DomainStrings.FormatCli_Help_Main(program: program, version: version) + Environment.NewLine + Environment.NewLine + DomainStrings.Cli_Help_Platforms,
    };
}
