namespace Chickxel.Core.IO;

/// <summary>
/// 파일 이름의 유니코드 정규화. macOS 파일 대화상자·디스크는 한글을 자모로 푼 NFD로 주는데, 그 이름으로 쓴 파일은 Unity 등에서 자모가 흩어져 보인다 —
/// 만드는 파일 이름은 늘 NFC로 하고, 디스크에 NFD로 남은 이름은 쓸 때 NFC로 바꾼다.
/// </summary>
public static class FileNames
{
    /// <summary>경로의 파일 이름(확장자 뺀)을 NFC로.</summary>
    public static string Stem(string path) => Path.GetFileNameWithoutExtension(path).Normalize();

    /// <summary>경로의 마지막 이름(파일 이름)만 NFC로(폴더는 있는 그대로).</summary>
    public static string Nfc(string path)
    {
        var name = Path.GetFileName(path);
        return name.IsNormalized() ? path : Path.Combine(Path.GetDirectoryName(path) ?? "", name.Normalize());
    }

    /// <summary>
    /// 파일들(과 옆의 Unity <c>.meta</c>)이 디스크에 NFD 등 NFC가 아닌 이름으로 들어 있으면 NFC 이름으로 바꾼다 — 정규화를 가리지 않는 파일 시스템(macOS APFS)에서
    /// 같은 파일을 NFC 경로로 덮어써도 옛 이름이 남는 경우(내용이 같아 쓰지 않음, <c>.meta</c>). 정규화를 가리는 파일 시스템에서 두 이름이 따로 있으면 건드리지 않는다.
    /// ASCII 이름은 보지 않는다. 바꾸지 못하면(권한·사용 중) 그대로 둔다.
    /// </summary>
    public static void FixStored(IEnumerable<string> paths)
    {
        foreach (var group in paths.Select(Nfc).Where(p => !Path.GetFileName(p).All(char.IsAscii)).GroupBy(p => Path.GetDirectoryName(p) ?? "", StringComparer.Ordinal))
        {
            List<string> stored;
            try
            {
                stored = [.. Directory.EnumerateFiles(group.Key).Select(Path.GetFileName).OfType<string>().Where(n => !n.IsNormalized())];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            if (stored.Count == 0) continue;
            var wanted = group.SelectMany(p => new[] { Path.GetFileName(p), Path.GetFileName(UnityMeta.GetMetaPath(p)) }).ToHashSet(StringComparer.Ordinal);
            foreach (var name in stored)
            {
                var nfc = name.Normalize();
                if (!wanted.Contains(nfc)) continue;
                var from = Path.Combine(group.Key, name);
                var to = Path.Combine(group.Key, nfc);
                try
                {
                    // 정규화를 가리지 않는 파일 시스템이면 NFC 경로도 같은 파일 — 그때만 이름을 바꿈
                    if (File.Exists(to) && SameFile(from, to)) File.Move(from, to);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    /// <summary>두 경로가 같은 파일인지(같은 크기·수정 시각·내용 — 파일 시스템이 정규화를 가리지 않아 한 파일을 두 이름으로 볼 때).</summary>
    private static bool SameFile(string a, string b)
    {
        var fa = new FileInfo(a);
        var fb = new FileInfo(b);
        if (fa.Length != fb.Length || fa.LastWriteTimeUtc != fb.LastWriteTimeUtc) return false;
        return File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));
    }
}
