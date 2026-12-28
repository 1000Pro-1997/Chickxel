using System.IO.Compression;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 내보내기 목록 훑어보기(일괄 내보내기 목록 — 셀은 풀지 않음).
public static partial class ProjectIO
{
    /// <summary>
    /// 프로젝트 파일에 저장된 내보내기 목록의 줄 수(프로젝트의 시트 + 목록의 줄)와 그중 저장할 때 만드는 줄 수. project.json만 읽는다.
    /// 읽을 수 없으면 <see cref="IOException"/>·<see cref="InvalidDataException"/>.
    /// </summary>
    /// <param name="cipher">프로젝트 파일에 암호화해 적은 경로를 풀 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 풀지 않는다.</param>
    public static (int Rows, int OnSave) ReadExportListSize(string projectPath, LocalPathCipher? cipher)
    {
        ProjectDto dto;
        using (var zip = ZipFile.OpenRead(projectPath))
            dto = ReadDto(zip);
        if (dto.Width < 1 || dto.Height < 1 || dto.Width > PixelImage.MaxSize || dto.Height > PixelImage.MaxSize)
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatProject_InvalidCanvas(width: dto.Width, height: dto.Height));
        var export = FromDto(dto, null, cipher).Project.Export;
        int sheet = export.SheetListed ? 1 : 0;
        return (sheet + export.Entries.Count, (sheet == 1 && export.ExportOnSave ? 1 : 0) + export.Entries.Count(e => e.OnSave));
    }
}
