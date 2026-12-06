using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Chickxel.App.Ai;

/// <summary>
/// AI API 키 보관(AI id → 키): 설정 폴더의 <c>ai-keys.json</c>. 설정 파일(<see cref="AppSettings"/>)과 따로 두어 설정을 옮기거나 보여 줄 때 섞이지 않게 하고,
/// macOS·Linux에서는 본인만 읽을 수 있게 만든다(Windows는 사용자 폴더). 키는 그 AI를 부를 때만 읽는다(CLI는 환경 변수, API는 요청 머리).
/// </summary>
internal static class AiKeys
{
    private static readonly object Gate = new();
    private static Dictionary<string, string>? s_keys;

    private static string FilePath => Path.Combine(Platform.AppFolder, "ai-keys.json");

    /// <summary>저장한 키(없으면 null).</summary>
    public static string? Get(string providerId)
    {
        lock (Gate) return Load().GetValueOrDefault(providerId);
    }

    /// <summary>키를 저장하거나(<paramref name="key"/>) 지운다(null·빈 글). 쓰지 못하면 예외(IOException 등).</summary>
    public static void Set(string providerId, string? key)
    {
        lock (Gate)
        {
            var keys = Load();
            key = key?.Trim();
            if (string.IsNullOrEmpty(key)) keys.Remove(providerId);
            else keys[providerId] = key;
            Write(keys);
        }
    }

    private static Dictionary<string, string> Load()
    {
        if (s_keys is not null) return s_keys;
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            if (File.Exists(FilePath) && JsonNode.Parse(File.ReadAllText(FilePath)) is JsonObject o)
                foreach (var (id, value) in o)
                    if (value is JsonValue v && v.TryGetValue(out string? key) && key.Length > 0) keys[id] = key;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // 읽지 못하면 키가 없는 것으로 본다(다시 넣으면 새로 씀).
        }
        return s_keys = keys;
    }

    private static void Write(Dictionary<string, string> keys)
    {
        var json = new JsonObject();
        foreach (var (id, key) in keys) json[id] = key;
        Directory.CreateDirectory(Platform.AppFolder);
        var temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var fs = new FileStream(temp, options)) fs.Write(Encoding.UTF8.GetBytes(json.ToJsonString()));
        File.Move(temp, FilePath, overwrite: true);
    }
}
