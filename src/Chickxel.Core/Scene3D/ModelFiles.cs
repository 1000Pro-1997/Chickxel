using System.Text;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 모델 읽기들(glTF·OBJ·FBX)이 모델 파일과 옆 파일(.bin·.mtl·텍스처)을 여는 길. 보통은 디스크 그대로이고,
/// 지금 흐름(<see cref="AsyncLocal{T}"/>)에 범위를 열면 바뀐다:
/// <list type="bullet">
/// <item><see cref="Record"/> — 디스크에서 읽으며 읽은 파일(전체 경로)을 모은다(프로젝트에 담을 파일 묶음 만들기).</item>
/// <item><see cref="Serve"/> — 디스크 대신 담아 둔 파일(가짜 폴더 아래 전체 경로 → 내용)에서 읽는다(프로젝트에 담은 모델 다시 읽기).</item>
/// </list>
/// </summary>
internal static class ModelFiles
{
    private static readonly AsyncLocal<Scope?> s_scope = new();

    /// <summary>열어 둔 범위. 닫으면(Dispose) 앞 범위로 돌아간다.</summary>
    internal sealed class Scope : IDisposable
    {
        private readonly Scope? _outer;
        /// <summary>읽은 파일(전체 경로, 처음 읽은 차례) — 기록 범위만.</summary>
        public List<string>? Read { get; }
        /// <summary>담아 둔 파일(전체 경로 → 내용) — 담은 파일 범위만.</summary>
        public IReadOnlyDictionary<string, byte[]>? Files { get; }

        internal Scope(List<string>? read, IReadOnlyDictionary<string, byte[]>? files)
        {
            _outer = s_scope.Value;
            Read = read;
            Files = files;
            s_scope.Value = this;
        }

        public void Dispose() => s_scope.Value = _outer;
    }

    /// <summary>읽은 파일을 <paramref name="read"/>에 모으는 범위를 연다.</summary>
    public static Scope Record(List<string> read) => new(read, null);

    /// <summary>디스크 대신 <paramref name="files"/>(전체 경로 → 내용, 경로 비교는 대소문자 무시)에서 읽는 범위를 연다.</summary>
    public static Scope Serve(IReadOnlyDictionary<string, byte[]> files) => new(null, files);

    private static string Full(string path) => Path.GetFullPath(path);

    public static bool Exists(string path)
    {
        if (s_scope.Value is { Files: { } files }) return files.ContainsKey(Full(path));
        return File.Exists(path);
    }

    public static byte[] ReadAllBytes(string path)
    {
        var scope = s_scope.Value;
        if (scope is { Files: { } files })
            return files.TryGetValue(Full(path), out var bytes) ? bytes : throw new FileNotFoundException(null, path);
        var data = File.ReadAllBytes(path);
        if (scope?.Read is { } read)
        {
            var full = Full(path);
            if (!read.Contains(full, StringComparer.OrdinalIgnoreCase)) read.Add(full);
        }
        return data;
    }

    /// <summary>글 파일의 줄(<see cref="File.ReadLines(string)"/>처럼 UTF-8, BOM이 있으면 그 인코딩).</summary>
    public static IEnumerable<string> ReadLines(string path)
    {
        if (s_scope.Value is null) return File.ReadLines(path);
        return Lines(ReadAllBytes(path));
    }

    private static IEnumerable<string> Lines(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        while (reader.ReadLine() is { } line) yield return line;
    }
}
