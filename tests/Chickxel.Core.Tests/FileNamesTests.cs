using System.Text;
using Chickxel.Core.IO;

namespace Chickxel.Core.Tests;

public class FileNamesTests
{
    private static readonly string Nfc = "레이어 1.png";
    private static readonly string Nfd = Nfc.Normalize(NormalizationForm.FormD);

    [Fact]
    public void FixStored_RenamesAnNfdNameAndItsMeta_ToNfc_WhenTheFileSystemSeesThemAsOne()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, Nfd), "png");
        File.WriteAllText(Path.Combine(dir.Path, Nfd + ".meta"), "meta");
        bool insensitive = File.Exists(Path.Combine(dir.Path, Nfc)); // macOS APFS: 정규화를 가리지 않음

        FileNames.FixStored([Path.Combine(dir.Path, Nfd)]);

        var names = Directory.GetFiles(dir.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        // 가리지 않는 파일 시스템이면 NFC로 바뀌고(내용 그대로), 가리는 파일 시스템이면 다른 파일이라 그대로
        Assert.Equal(insensitive ? [Nfc, Nfc + ".meta"] : [Nfd, Nfd + ".meta"], names);
        Assert.Equal("png", File.ReadAllText(Path.Combine(dir.Path, insensitive ? Nfc : Nfd)));
    }

    [Fact]
    public void Nfc_NormalizesOnlyTheFileName()
    {
        var folder = Path.Combine("폴더".Normalize(NormalizationForm.FormD), "x");
        Assert.Equal(Path.Combine(folder, Nfc), FileNames.Nfc(Path.Combine(folder, Nfd)));
        Assert.Equal("레이어 1", FileNames.Stem(Nfd));
    }
}
