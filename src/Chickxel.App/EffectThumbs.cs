using System.Security.Cryptography;
using System.Text;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.Effects;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 효과 상자(<see cref="EffectTile"/>) 미리보기 칸을 그리고 간직한다. 상자를 만들 때 그리지 않고, 화면에 들어온 상자가 칸을 부탁하면
/// 뒤에서 일꾼 하나가 차례로(가장 최근 부탁 먼저 — 지금 보이는 곳부터) 그린다. 그린 칸은
/// <list type="bullet">
/// <item>메모리: 같은 효과(열쇠가 같음)를 보이는 상자들이 나눠 쓴다(효과 창·효과 목록 패널을 다시 열어도 다시 그리지 않음).</item>
/// <item>디스크: <c>Cache/thumbs/&lt;열쇠&gt;-&lt;칸&gt;.png</c> — 앱을 다시 켜도 다시 그리지 않는다. 넘으면(<see cref="MaxDiskBytes"/>) 오래 안 쓴 것부터 지운다.</item>
/// </list>
/// 열쇠 = 앱 빌드(효과 코드·병아리 그림이 바뀌면 달라짐) · 미리보기 병아리 · 칸 수 · 효과 묶음(값·스크립트 해시 — <see cref="EffectCodec.Write"/>)의 SHA-256이라
/// 에셋을 고치거나 업데이트하면 저절로 새로 그린다.
/// </summary>
internal static class EffectThumbs
{
    private const long MaxDiskBytes = 64L << 20;
    /// <summary>메모리에 이보다 많아지면 보이는 상자가 없는 묶음을 버린다.</summary>
    private const int MaxMemory = 300;

    /// <summary>효과 하나의 칸 묶음(UI 스레드에서만 고침 — 일꾼은 다 그린 칸을 UI 스레드로 넘김).</summary>
    internal sealed class Thumbs(string key, IReadOnlyList<LayerEffect> effects, string chick, int steps)
    {
        public string Key { get; } = key;
        public IReadOnlyList<LayerEffect> Effects { get; } = effects;
        public string Chick { get; } = chick;
        public WriteableBitmap?[] Frames { get; } = new WriteableBitmap?[steps];
        /// <summary>그리기를 부탁한 칸(다시 부탁하지 않음 — 그리다 실패한 칸도 그대로 둠).</summary>
        public bool[] Requested { get; } = new bool[steps];
        /// <summary>그리기에 실패한 칸(빈 칸으로 보임).</summary>
        public bool[] Failed { get; } = new bool[steps];
        /// <summary>이 묶음을 보이는 상자 수(0이면 그리기를 건너뜀 — 일꾼 스레드도 읽음).</summary>
        public volatile int Listeners;
        /// <summary>칸 하나가 준비됨(UI 스레드).</summary>
        public event Action? Changed;

        public void Raise() => Changed?.Invoke();
    }

    private sealed record Job(Thumbs Thumbs, int Step);

    private static readonly Dictionary<string, Thumbs> s_memory = new(StringComparer.Ordinal);
    private static readonly object s_lock = new();
    private static readonly List<Job> s_queue = [];
    private static readonly Dictionary<string, PixelImage> s_chicks = new(StringComparer.Ordinal);
    private static bool s_running, s_pruned;

    /// <summary>앱 빌드 표시: Core(효과·병아리)와 App 모듈 버전 id — 다시 빌드하면 바뀌어 디스크 칸을 새로 그림.</summary>
    private static readonly string Build = typeof(LayerEffects).Assembly.ManifestModule.ModuleVersionId.ToString("N")
        + typeof(EffectThumbs).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    private static string Folder => Path.Combine(AppAssets.Store.CacheDirectory, "thumbs");

    /// <summary>효과 묶음의 칸 묶음(같은 효과면 같은 것). UI 스레드.</summary>
    public static Thumbs Get(IReadOnlyList<LayerEffect> effects, string chick, int steps)
    {
        var text = new StringBuilder(Build).Append('|').Append(chick).Append('|').Append(steps);
        foreach (var effect in effects) text.Append('|').Append(EffectCodec.Write(effect).ToJsonString());
        string key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
        if (s_memory.TryGetValue(key, out var thumbs)) return thumbs;
        if (s_memory.Count >= MaxMemory)
            foreach (var idle in s_memory.Where(pair => pair.Value.Listeners == 0).Select(pair => pair.Key).ToList())
                s_memory.Remove(idle);
        return s_memory[key] = new Thumbs(key, effects, chick, steps);
    }

    /// <summary><paramref name="step"/>칸을 아직 없으면 뒤에서 그리게 한다(디스크에 있으면 읽음). UI 스레드.</summary>
    public static void Request(Thumbs thumbs, int step)
    {
        if (thumbs.Frames[step] is not null || thumbs.Requested[step]) return;
        thumbs.Requested[step] = true;
        lock (s_lock)
        {
            s_queue.Add(new Job(thumbs, step));
            if (s_running) return;
            s_running = true;
        }
        Task.Run(Work);
    }

    private static void Work()
    {
        while (true)
        {
            Job job;
            lock (s_lock)
            {
                if (s_queue.Count == 0)
                {
                    s_running = false;
                    return;
                }
                job = s_queue[^1];
                s_queue.RemoveAt(s_queue.Count - 1);
            }
            var (thumbs, step) = job;
            if (thumbs.Listeners == 0)
            {
                // 보이는 상자가 없어졌으면 그리지 않고 다음에 다시 부탁받게
                Dispatcher.UIThread.Post(() => thumbs.Requested[step] = false);
                continue;
            }
            WriteableBitmap? bitmap = null;
            try
            {
                bitmap = ImageUtil.ToBitmap(LoadOrRender(thumbs, step));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // 효과가 미리보기를 그리지 못함(스크립트 오류 등): 그 칸은 빈 칸으로
            }
            Dispatcher.UIThread.Post(() =>
            {
                if (bitmap is null) thumbs.Failed[step] = true;
                else thumbs.Frames[step] = bitmap;
                thumbs.Raise();
            });
        }
    }

    /// <summary>디스크 칸을 읽거나(쓴 시각을 지금으로 — 오래 안 쓴 것부터 지울 때 씀), 없으면 그려서 디스크에 둔다. 일꾼 스레드.</summary>
    private static PixelImage LoadOrRender(Thumbs thumbs, int step)
    {
        string path = Path.Combine(Folder, thumbs.Key + "-" + step.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png");
        try
        {
            if (File.Exists(path))
            {
                var cached = PngIO.Load(path);
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                return cached;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // 깨졌거나 읽지 못하면 다시 그림
        }
        var image = AssetPreview.Render(thumbs.Effects, Chick(thumbs.Chick), step, thumbs.Frames.Length);
        try
        {
            Directory.CreateDirectory(Folder);
            PngIO.Save(image, path);
            if (!s_pruned)
            {
                s_pruned = true;
                Prune();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 디스크에 두지 못해도 미리보기는 보임
        }
        return image;
    }

    /// <summary>디스크 칸이 <see cref="MaxDiskBytes"/>를 넘으면 오래 안 쓴 것부터 지운다(앱을 켤 때마다 처음 그릴 때 한 번).</summary>
    private static void Prune()
    {
        var files = new DirectoryInfo(Folder).GetFiles("*.png").OrderByDescending(f => f.LastWriteTimeUtc).ToList();
        long total = 0;
        foreach (var file in files)
        {
            total += file.Length;
            if (total <= MaxDiskBytes) continue;
            try { file.Delete(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static PixelImage Chick(string id)
    {
        lock (s_chicks)
        {
            if (!s_chicks.TryGetValue(id, out var image)) s_chicks[id] = image = PreviewChicks.Load(id);
            return image;
        }
    }
}
