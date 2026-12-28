using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 남이 준 파일 가져오기(Aseprite·PSD·Unity·Godot)에 망가뜨린 입력 넣기: 실제 프로그램이 쓴 fixture를 고정 시드로 자르고, 바이트를 바꾸고,
/// 길이·개수 칸을 0xFFFFFFFF·0x7FFFFFFF·음수로 바꾼 파일 수백 개를 가져오기 진입점에 넣는다. 열리거나 <see cref="InvalidDataException"/>·<see cref="IOException"/>으로
/// 끝나야 하고(앱의 여는 자리가 잡는 것 — 다른 예외는 앱을 일반 오류로 터뜨린다), 입력 하나가 오래 걸리거나 큰 메모리를 잡지 않아야 한다.
/// </summary>
public class ImportFuzzTests
{
    /// <summary>입력 하나(진입점 하나)에 허용하는 시간. 실제로는 수십 ms 안이고, 다른 빌드·테스트가 함께 도는 기계에서도 흔들리지 않게 넉넉히 둔다.</summary>
    private const int MaxMilliseconds = 5000;

    /// <summary>입력 하나(진입점 하나)가 잡아도 되는 메모리(바이트): fixture는 모두 작은 그림이다.</summary>
    private const long MaxAllocatedBytes = 256L * 1024 * 1024;

    private static readonly byte[][] Extremes =
    [
        [0xFF, 0xFF, 0xFF, 0xFF], [0x7F, 0xFF, 0xFF, 0xFF], [0xFF, 0xFF, 0xFF, 0x7F], [0x80, 0x00, 0x00, 0x00], [0x00, 0x00, 0x00, 0x80],
        [0xFF, 0xFF, 0xFF, 0xFE], [0xFE, 0xFF, 0xFF, 0xFF], [0x00, 0x00, 0x00, 0x00], [0x00, 0x00, 0x40, 0x00], [0x00, 0x40, 0x00, 0x00],
    ];

    private static readonly string[] ExtremeNumbers =
        ["4294967295", "2147483647", "-2147483648", "-1", "0", "NaN", "inf", "-inf", "1e308", "-1e38", "99999999999999999999", "0.0000001", "1e-320", ""];

    /// <summary>바이트를 망가뜨린 사본(자르기 · 무작위 바이트 바꾸기 · 4바이트·2바이트 칸을 극단값으로).</summary>
    private static byte[] Mutate(byte[] source, Random random, int kind)
    {
        var bytes = (byte[])source.Clone();
        switch (kind % 5)
        {
            case 0:
                return bytes[..random.Next(bytes.Length)];
            case 1:
                for (int n = random.Next(1, 9); n > 0; n--) bytes[random.Next(bytes.Length)] = (byte)random.Next(256);
                return bytes;
            case 2:
                for (int n = random.Next(1, 4); n > 0; n--)
                    Extremes[random.Next(Extremes.Length)].CopyTo(bytes, random.Next(bytes.Length - 4));
                return bytes;
            case 3:
            {
                // 2바이트 칸(Aseprite의 크기·개수, PSD의 채널 수·레이어 수)
                int at = random.Next(bytes.Length - 2);
                (bytes[at], bytes[at + 1]) = random.Next(3) switch { 0 => ((byte)0xFF, (byte)0xFF), 1 => ((byte)0x7F, (byte)0xFF), _ => ((byte)0xFF, (byte)0x7F) };
                return bytes;
            }
            default:
            {
                // 앞쪽(머리·구조)에 몰아서: 극단값 하나와 무작위 바이트 몇 개
                int head = Math.Min(bytes.Length - 4, 512);
                Extremes[random.Next(Extremes.Length)].CopyTo(bytes, random.Next(head));
                for (int n = random.Next(0, 4); n > 0; n--) bytes[random.Next(head)] = (byte)random.Next(256);
                return bytes;
            }
        }
    }

    private static readonly Regex Number = new(@"-?\d+(\.\d+)?(e[+-]?\d+)?", RegexOptions.Compiled);

    /// <summary>글 파일(YAML·tscn)을 망가뜨린 사본(자르기 · 글자 바꾸기 · 수를 극단값으로 · 줄 지우기 · 줄 되풀이 · 괄호 넣기).</summary>
    private static string MutateText(string source, Random random, int kind)
    {
        switch (kind % 6)
        {
            case 0:
                return source[..random.Next(source.Length)];
            case 1:
            {
                var chars = source.ToCharArray();
                for (int n = random.Next(1, 9); n > 0; n--) chars[random.Next(chars.Length)] = (char)random.Next(32, 127);
                return new string(chars);
            }
            case 2:
            {
                // 수 몇 개를 극단값으로
                var matches = Number.Matches(source);
                if (matches.Count == 0) return source;
                var sb = new StringBuilder(source);
                foreach (var m in Enumerable.Range(0, random.Next(1, 6)).Select(_ => matches[random.Next(matches.Count)]).DistinctBy(m => m.Index).OrderByDescending(m => m.Index))
                    sb.Remove(m.Index, m.Length).Insert(m.Index, ExtremeNumbers[random.Next(ExtremeNumbers.Length)]);
                return sb.ToString();
            }
            case 3:
            {
                var lines = source.Split('\n').ToList();
                for (int n = random.Next(1, 6); n > 0 && lines.Count > 1; n--) lines.RemoveAt(random.Next(lines.Count));
                return string.Join('\n', lines);
            }
            case 4:
            {
                var lines = source.Split('\n').ToList();
                int at = random.Next(lines.Count);
                lines.InsertRange(at, Enumerable.Repeat(lines[at], random.Next(2, 40)));
                return string.Join('\n', lines);
            }
            default:
            {
                string[] tokens = ["{", "}", "[", "]", ":", "- ", "\"", "&", "(", ")", ",", "=", "\t", "  ", "{fileID: 0}", "SubResource(\"x\")", "ExtResource(\"9\")"];
                var sb = new StringBuilder(source);
                for (int n = random.Next(1, 6); n > 0; n--) sb.Insert(random.Next(sb.Length), tokens[random.Next(tokens.Length)]);
                return sb.ToString();
            }
        }
    }

    /// <summary>
    /// 진입점 하나를 돌려 허용하는 끝(정상 · InvalidData · IO)이 아니거나 시간·메모리가 한도를 넘으면 <paramref name="failures"/>에 적는다.
    /// </summary>
    private static void Run(string id, Action read, List<string> failures)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        try
        {
            read();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
        }
        catch (Exception ex)
        {
            failures.Add($"{id}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (watch.ElapsedMilliseconds > MaxMilliseconds) failures.Add($"{id}: took {watch.ElapsedMilliseconds} ms");
        if (allocated > MaxAllocatedBytes) failures.Add($"{id}: allocated {allocated / (1024 * 1024)} MB");
    }

    private static void AssertNone(List<string> failures)
        => Assert.True(failures.Count == 0, $"{failures.Count} failures:\n" + string.Join("\n", failures.Take(12)));

    /// <summary>열린 문서를 한 번 그려 본다(작은 캔버스만 — 열린 뒤 화면이 그릴 때 터지는 문서가 아니어야 한다).</summary>
    private static void Render(SpriteProject project)
    {
        if ((long)project.Width * project.Height > 1024 * 1024) return;
        for (int f = 0; f < Math.Min(project.Frames.Count, 3); f++) project.PlanFrame(f).Render();
        project.DrawOrder();
    }

    public static TheoryData<string> AsepriteFixtures()
        => [.. Directory.GetFiles(TestUtil.Fixture("aseprite"), "*.aseprite").Select(f => new FileInfo(f).Name).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(AsepriteFixtures))]
    public void Aseprite_MangledFiles_OpenOrFailCleanly(string name)
    {
        var source = File.ReadAllBytes(TestUtil.Fixture(Path.Combine("aseprite", name)));
        using var dir = new TempDir();
        var path = dir.File("fuzz.aseprite");
        var failures = new List<string>();
        var random = new Random(20261227 + name.Length * 131 + source.Length);
        for (int i = 0; i < 60; i++)
        {
            File.WriteAllBytes(path, Mutate(source, random, i));
            string id = $"{name}#{i}";
            Run(id + " info", () => AsepriteReader.ReadInfo(path), failures);
            Run(id + " load", () => Render(AsepriteImport.Load(path).Project), failures);
            Run(id + " decode", () => AsepriteImport.Decode(path), failures);
            Run(id + " thumb", () => AsepriteImport.Decode(path, 1), failures);
        }
        AssertNone(failures);
    }

    public static TheoryData<string> PsdFixtures()
        => [.. Directory.GetFiles(TestUtil.Fixture("psd"), "*.ps?").Select(f => new FileInfo(f).Name).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(PsdFixtures))]
    public void Psd_MangledFiles_OpenOrFailCleanly(string name)
    {
        var source = File.ReadAllBytes(TestUtil.Fixture(Path.Combine("psd", name)));
        using var dir = new TempDir();
        var path = dir.File("fuzz" + Path.GetExtension(name));
        var failures = new List<string>();
        var random = new Random(20261227 + name.Length * 131 + source.Length);
        for (int i = 0; i < 30; i++)
        {
            File.WriteAllBytes(path, Mutate(source, random, i));
            string id = $"{name}#{i}";
            Run(id + " size", () => PsdImport.ReadSize(path), failures);
            Run(id + " import", () => Render(PsdImport.Import(path).Project), failures);
            Run(id + " flat", () => PsdImport.LoadFlat(path), failures);
            Run(id + " preview", () => PsdImport.LoadPreview(path, 128), failures);
        }
        AssertNone(failures);
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var sub in Directory.GetDirectories(from)) CopyFolder(sub, Path.Combine(to, Path.GetFileName(sub)));
    }

    /// <summary>
    /// fixture 폴더의 사본에서 <paramref name="mangled"/> 파일만 망가뜨려 가며 <paramref name="opened"/>를 연다(프리팹이 읽는 클립·컨트롤러·스프라이트 메타 포함).
    /// </summary>
    private static void FuzzEngine(string folder, string opened, string mangled, int count)
    {
        using var dir = new TempDir();
        var root = dir.File("project");
        CopyFolder(TestUtil.Fixture(folder), root);
        var target = Path.Combine(root, mangled);
        var source = File.ReadAllText(target);
        var path = Path.Combine(root, opened);
        var failures = new List<string>();
        var random = new Random(20261227 + mangled.Length * 131 + source.Length);
        // 고치지 않은 파일은 열린다(사본이 온전한지)
        Assert.NotEmpty(AnimEngineImport.Import(path).Scene.Objects);
        for (int i = 0; i < count; i++)
        {
            File.WriteAllText(target, MutateText(source, random, i));
            Run($"{mangled}#{i}", () => AnimEngineImport.Import(path), failures);
        }
        AssertNone(failures);
    }

    [Theory]
    [InlineData("Hero.prefab", "Hero.prefab", 90)]
    [InlineData("Hero.prefab", "Hero.controller", 90)]
    [InlineData("Hero.prefab", "Move.anim", 90)]
    [InlineData("Hero.prefab", "parts.png.meta", 120)]
    [InlineData("Hero.prefab", "single.png.meta", 60)]
    [InlineData("Move.anim", "Move.anim", 90)]
    [InlineData("Spin.anim", "Spin.anim", 90)]
    public void Unity_MangledFiles_OpenOrFailCleanly(string opened, string mangled, int count) => FuzzEngine("unity-anim", opened, mangled, count);

    [Fact]
    public void Godot_MangledScenes_OpenOrFailCleanly() => FuzzEngine("godot-anim", "hero.tscn", "hero.tscn", 360);

    /// <summary>
    /// 판독기 안에서 난 예상 밖 예외는 진입점에서 "파일이 망가짐"(<see cref="InvalidDataException"/>)으로 바뀌고 원래 예외가 안에 남는다. 취소는 그대로 나간다.
    /// </summary>
    [Fact]
    public void Guard_TurnsReaderBugsIntoInvalidData_AndLetsCancellationThrough()
    {
        foreach (var bug in (Exception[])[new IndexOutOfRangeException(), new OverflowException(), new ArgumentException("x"), new ArgumentOutOfRangeException("x"),
                     new InvalidCastException(), new FormatException(), new KeyNotFoundException(), new NullReferenceException(), new DivideByZeroException()])
        {
            var ex = Assert.Throws<InvalidDataException>(() => ImportGuard.Run<int>(() => throw bug, () => "damaged"));
            Assert.Equal("damaged", ex.Message);
            Assert.Same(bug, ex.InnerException);
        }
        Assert.Throws<OperationCanceledException>(() => ImportGuard.Run<int>(() => throw new OperationCanceledException(), () => "damaged"));
        Assert.Throws<OutOfMemoryException>(() => ImportGuard.Run<int>(() => throw new OutOfMemoryException(), () => "damaged"));
        Assert.Throws<FileNotFoundException>(() => ImportGuard.Run<int>(() => throw new FileNotFoundException(), () => "damaged"));
        var kept = new InvalidDataException("why");
        Assert.Same(kept, Assert.Throws<InvalidDataException>(() => ImportGuard.Run<int>(() => throw kept, () => "damaged")));
        Assert.Equal(7, ImportGuard.Run(() => 7, () => "damaged"));
    }
}
