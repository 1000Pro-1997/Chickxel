using System.IO.Compression;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

public class LocalPathCipherTests
{
    [Fact]
    public void Protected_path_reads_back_on_the_same_install_even_after_restart()
    {
        using var dir = new TempDir();
        var keyPath = dir.File("local-path-key.bin");
        const string folder = @"C:\Users\someone\Game\Assets\Sprites";

        var sealedValue = new LocalPathCipher(keyPath).Protect(folder);

        Assert.True(LocalPathCipher.IsProtected(sealedValue));
        Assert.DoesNotContain("someone", sealedValue);
        // 다시 켠 앱(새 인스턴스)도 같은 열쇠 파일로 푼다.
        Assert.Equal(folder, new LocalPathCipher(keyPath).Unprotect(sealedValue));
    }

    [Fact]
    public void Another_install_cannot_read_the_path_and_gets_nothing()
    {
        using var dir = new TempDir();
        var sealedValue = new LocalPathCipher(dir.File("mine.bin")).Protect("../sheets");

        // 열쇠가 없는 설치는 열쇠를 만들지 않고 비운다.
        var stranger = dir.File("theirs.bin");
        Assert.Null(new LocalPathCipher(stranger).Unprotect(sealedValue));
        Assert.False(File.Exists(stranger));

        // 다른 열쇠가 있는 설치도 비운다.
        var other = new LocalPathCipher(stranger);
        other.Protect("x");
        Assert.Null(other.Unprotect(sealedValue));
    }

    [Fact]
    public void Same_value_seals_to_the_same_text_so_resaving_does_not_change_the_file()
    {
        using var dir = new TempDir();
        var cipher = new LocalPathCipher(dir.File("key.bin"));

        Assert.Equal(cipher.Protect("out"), cipher.Protect("out"));
        Assert.NotEqual(cipher.Protect("out"), cipher.Protect("out2"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Empty_values_stay_empty_and_plain_values_from_older_files_pass_through(string? empty)
    {
        using var dir = new TempDir();
        var cipher = new LocalPathCipher(dir.File("key.bin"));

        Assert.Equal(empty, cipher.Protect(empty));
        Assert.Equal("sheets", cipher.Unprotect("sheets"));
        Assert.Null(cipher.Unprotect(LocalPathCipher.Prefix + "not base64!"));
    }

    private static string ProjectJson(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var reader = new StreamReader(zip.GetEntry(ProjectIO.ProjectEntryName)!.Open());
        return reader.ReadToEnd();
    }

    private static SpriteProject WithExportPaths(string folder)
    {
        var p = new SpriteProject(4, 4);
        p.Export.Folder = folder;
        p.Export.FileName = Path.Combine(folder, "hero_sheet");
        return p;
    }

    [Fact]
    public void Project_saved_with_a_cipher_hides_export_paths_and_loads_back_with_the_same_cipher()
    {
        using var dir = new TempDir();
        var cipher = new LocalPathCipher(dir.File("key.bin"));
        var folder = Path.Combine(dir.Path, "someone", "Sprites");
        var path = dir.File("hero.chickxel");

        ProjectIO.Save(WithExportPaths(folder), path, cipher);

        var json = ProjectJson(path);
        Assert.Contains(LocalPathCipher.Prefix, json);
        Assert.DoesNotContain("someone", json);
        var loaded = ProjectIO.Load(path, cipher);
        Assert.Equal(folder, loaded.Export.Folder);
        Assert.Equal(Path.Combine(folder, "hero_sheet"), loaded.Export.FileName);
        // 같은 열쇠 파일을 쓰는 새 인스턴스(다시 켠 앱)도 푼다
        Assert.Equal(folder, ProjectIO.Load(path, new LocalPathCipher(dir.File("key.bin"))).Export.Folder);
    }

    [Fact]
    public void Project_loaded_without_or_with_another_cipher_falls_back_to_default_export_paths()
    {
        using var dir = new TempDir();
        var path = dir.File("hero.chickxel");
        ProjectIO.Save(WithExportPaths(Path.Combine(dir.Path, "out")), path, new LocalPathCipher(dir.File("mine.bin")));

        Assert.Null(ProjectIO.Load(path, null).Export.Folder);
        Assert.Null(ProjectIO.Load(path, new LocalPathCipher(dir.File("theirs.bin"))).Export.Folder);
    }

    [Fact]
    public void Project_saved_without_a_cipher_keeps_plain_paths_that_any_reader_gets_back()
    {
        using var dir = new TempDir();
        var folder = Path.Combine(dir.Path, "out");
        var path = dir.File("hero.chickxel");

        ProjectIO.Save(WithExportPaths(folder), path, null);

        Assert.DoesNotContain(LocalPathCipher.Prefix, ProjectJson(path));
        Assert.Equal(folder, ProjectIO.Load(path, null).Export.Folder);
        Assert.Equal(folder, ProjectIO.Load(path, new LocalPathCipher(dir.File("key.bin"))).Export.Folder);
    }
}
