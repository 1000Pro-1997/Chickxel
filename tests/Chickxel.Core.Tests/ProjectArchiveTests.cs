using System.IO.Compression;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 프로젝트 파일 쓰기 차례(project.json → 셀 → 썸네일, 셀 PNG는 압축 없이·링크된 셀은 같은 바이트)와
/// 부모 번호 읽기(버전 7·버전 6 이하 이행)가 나뉜 뒤에도 같은지.
/// </summary>
public class ProjectArchiveTests
{
    private static readonly Color32 Red = new(255, 0, 0);

    private static MemoryStream Zip(string json)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        using (var w = new StreamWriter(zip.CreateEntry(ProjectIO.ProjectEntryName).Open()))
            w.Write(json);
        ms.Position = 0;
        return ms;
    }

    private static byte[] Bytes(ZipArchive zip, string name)
    {
        using var s = zip.GetEntry(name)!.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    [Fact]
    public void CelWriter_WritesNonEmptyCelsInOrder_ReusingLinkedCelsAcrossBatches_Uncompressed()
    {
        int batch = Math.Max(1, Environment.ProcessorCount * 2);
        var a = TestUtil.RandomImage(3, 2, seed: 1, opaque: true);
        var b = TestUtil.RandomImage(3, 2, seed: 2, opaque: true);
        var empty = new PixelImage(3, 2);
        var cels = new List<(string Name, PixelImage Cel)> { ("c0", a), ("c1", empty), ("c2", b) };
        // 묶음 경계를 넘은 뒤에 같은 그림(링크된 셀)을 다시 쓴다
        for (int i = 0; i < batch; i++) cels.Add(($"empty{i}", empty));
        cels.Add(("c3", a));
        cels.Add(("c4", b));

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            ProjectCelWriter.Write(zip, cels, null);

        ms.Position = 0;
        using var read = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal(["c0", "c2", "c3", "c4"], read.Entries.Select(e => e.FullName));
        Assert.All(read.Entries, e => Assert.Equal(e.Length, e.CompressedLength));
        Assert.Equal(Bytes(read, "c0"), Bytes(read, "c3"));
        Assert.Equal(Bytes(read, "c2"), Bytes(read, "c4"));
        Assert.True(PngIO.Load(new MemoryStream(Bytes(read, "c3"))).ContentEquals(a));
        Assert.True(PngIO.Load(new MemoryStream(Bytes(read, "c4"))).ContentEquals(b));
    }

    [Fact]
    public void Save_WritesProjectJsonFirst_CelsInLayerFrameOrder_ThumbnailLast()
    {
        var p = new SpriteProject(4, 4);
        p.AddLayer(name: "위");
        p.AddFrame();
        var cel = new PixelImage(4, 4);
        cel.Set(1, 1, Red);
        p.SetCel(1, 0, cel.Clone());
        p.SetCel(0, 1, cel.Clone());
        p.SetCel(0, 0, cel.Clone());

        using var ms = new MemoryStream();
        ProjectIO.Save(p, ms, null);
        ms.Position = 0;
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal([ProjectIO.ProjectEntryName, "cels/L0_F0.png", "cels/L0_F1.png", "cels/L1_F0.png", ProjectIO.ThumbnailEntryName],
            zip.Entries.Select(e => e.FullName));
        Assert.All(zip.Entries.Skip(1), e => Assert.Equal(e.Length, e.CompressedLength));
    }

    [Fact]
    public void Version7Parents_LinkValidIndex_AndRepairMissingIndex()
    {
        var warnings = new List<string>();
        var p = ProjectIO.Load(Zip("""
            { "version": 7, "width": 4, "height": 4, "frames": [ {} ],
              "layers": [
                { "name": "c", "kind": "Part", "parent": 1, "partWidth": 2, "partHeight": 2 },
                { "name": "p", "kind": "Part", "partWidth": 4, "partHeight": 4 },
                { "name": "x", "kind": "Part", "parent": 9, "partWidth": 2, "partHeight": 2 } ] }
            """), null, warnings);
        Layer Named(string name) => p.Layers.Single(l => l.Name == name);
        Assert.Same(Named("p"), Named("c").Parent);
        Assert.Null(Named("x").Parent);
        Assert.Contains(DomainStrings.Project_RepairedHierarchy, warnings);
        Assert.Null(p.ConvertedFromVersion);

        var clean = new List<string>();
        ProjectIO.Load(Zip("""
            { "version": 7, "width": 4, "height": 4, "frames": [ {} ],
              "layers": [
                { "name": "c", "kind": "Part", "parent": 1, "partWidth": 2, "partHeight": 2 },
                { "name": "p", "kind": "Part", "partWidth": 4, "partHeight": 4 } ] }
            """), null, clean);
        Assert.DoesNotContain(DomainStrings.Project_RepairedHierarchy, clean);
    }

    [Fact]
    public void Version6Parents_KeepOnlyPartInGroup_OtherParentsBecomeTopLevel()
    {
        var warnings = new List<string>();
        var p = ProjectIO.Load(Zip("""
            { "version": 6, "width": 4, "height": 4, "frames": [ {} ],
              "layers": [
                { "name": "a", "kind": "Part", "parent": 1, "partWidth": 2, "partHeight": 2 },
                { "name": "g", "kind": "Group" },
                { "name": "b", "kind": "Part", "parent": 3, "partWidth": 2, "partHeight": 2 },
                { "name": "n" } ] }
            """), null, warnings);
        Layer Named(string name) => p.Layers.Single(l => l.Name == name);
        Assert.Equal(6, p.ConvertedFromVersion);
        // 그룹 → 캔버스 크기 빈 부모, 그 부위 → 자식
        Assert.True(Named("g").IsPart);
        Assert.Same(Named("g"), Named("a").Parent);
        // 일반 레이어를 부모로 적은 부위는 최상위로(바로잡음 알림)
        Assert.Null(Named("b").Parent);
        Assert.Contains(DomainStrings.Project_RepairedHierarchy, warnings);
    }
}
