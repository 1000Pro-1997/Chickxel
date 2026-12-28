using System.Numerics;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Animation;

/// <summary>
/// 엔진 파일을 연 결과: 장면(클립의 이벤트·메서드 트랙·소리는 애니메이션마다 이벤트 마커 <see cref="AnimAction.Events"/>로 들어 있음), 옮기지 못한 것의 알림(화면 언어 문장),
/// 마커로 옮기지 못하고 건너뛴 이벤트 수(함수 이름이 없는 이벤트, 소리 파일을 찾지 못한 소리 키).
/// </summary>
public sealed class AnimEngineImportResult
{
    public required AnimScene Scene { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public required int SkippedEvents { get; init; }
}

/// <summary>
/// 게임 엔진의 애니메이션 파일 → 애니메이션 장면(<see cref="AnimEngineExport"/>의 반대): Unity 프리팹·클립·Controller(YAML로 저장한 것)와 Godot 4 씬(<c>.tscn</c>).
/// 계층·처음 값은 프리팹/씬의 노드에서, 애니메이션은 클립/Animation 리소스에서(하나마다 <see cref="AnimAction"/>), 그림은 스프라이트 칸을 텍스처에서 잘라 프레임으로 만든다.
/// 원본 파일은 읽기만 한다. 옮길 수 없는 것(뼈대 스키닝·파티클·스크립트 값 등)은 건너뛰고 알림에 적는다.
/// </summary>
public static partial class AnimEngineImport
{
    /// <summary>Unity에서 여는 파일(프리팹, 클립, Controller).</summary>
    public static readonly IReadOnlyList<string> UnityExtensions = [ProjectExport.PrefabExtension, ProjectExport.ClipExtension, ProjectExport.ControllerExtension];

    /// <summary>Godot에서 여는 파일(텍스트 씬).</summary>
    public static readonly IReadOnlyList<string> GodotExtensions = [ProjectExport.GodotSceneExtension];

    /// <summary>파일 목록에 보이는 엔진 파일(Controller는 열기 창에서만 고름 — 프리팹·클립과 늘 같이 있음).</summary>
    public static readonly IReadOnlyList<string> ListedExtensions = [ProjectExport.PrefabExtension, ProjectExport.ClipExtension, ProjectExport.GodotSceneExtension];

    /// <summary>여는 엔진 파일 모두(열기 창의 거르개).</summary>
    public static readonly IReadOnlyList<string> AllExtensions = [.. UnityExtensions, .. GodotExtensions];

    /// <summary>확장자로 본 엔진(엔진 파일이 아니면 null).</summary>
    public static AnimEngine? EngineOf(string path)
    {
        var ext = Path.GetExtension(path);
        if (UnityExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)) return AnimEngine.Unity;
        return GodotExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase) ? AnimEngine.Godot : null;
    }

    /// <summary>애니메이션 탭이 여는 엔진 파일인지(확장자).</summary>
    public static bool IsEngineFile(string path) => EngineOf(path) is not null;

    /// <summary>파일 목록에 보일 엔진 파일인지.</summary>
    public static bool IsListed(string path) => ListedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    // ───────────── 한도(남이 준 파일 — 적힌 크기를 믿지 않음) ─────────────

    /// <summary>글 파일(프리팹·클립·씬) 하나의 최대 크기.</summary>
    private const long MaxTextBytes = 64L * 1024 * 1024;

    /// <summary>텍스처 파일 하나의 최대 크기.</summary>
    private const long MaxTextureBytes = 256L * 1024 * 1024;

    /// <summary>오브젝트(노드)·계층 깊이·애니메이션·애니메이션 하나의 프레임·곡선 하나의 키·그림 프레임 수와 그림 픽셀 합의 한도.</summary>
    private const int MaxNodes = 4096, MaxDepth = 128, MaxActions = 256, MaxFrames = 36000, MaxKeys = 200000, MaxPictures = 4096;
    private const long MaxPicturePixels = 128L * 1024 * 1024;

    /// <summary>
    /// 엔진 파일을 연다(<see cref="EngineOf"/>). <paramref name="progress"/>는 Unity 프로젝트에서 스프라이트를 찾으며 훑은 파일 수.
    /// 읽을 수 없으면 <see cref="InvalidDataException"/>(까닭은 화면 언어 문장), 파일을 못 읽으면 <see cref="IOException"/>, 취소하면 <see cref="OperationCanceledException"/>.
    /// </summary>
    public static AnimEngineImportResult Import(string path, IProgress<int>? progress = null, CancellationToken token = default)
    {
        path = Path.GetFullPath(path);
        try
        {
            // 망가지거나 조작된 파일 때문에 판독 중에 난 예상 밖 예외는 "읽을 수 없음"으로 바꾼다(여는 자리는 IO·InvalidData만 잡는다 — 취소는 그대로).
            return ImportGuard.Run(() =>
            {
                var job = new Job(progress, token);
                var scene = EngineOf(path) switch
                {
                    AnimEngine.Unity => ImportUnity(path, job),
                    AnimEngine.Godot => ImportGodot(path, job),
                    _ => throw new InvalidDataException(CoreStrings.FormatEngineImport_UnknownFile(name: Path.GetFileName(path))),
                };
                return new AnimEngineImportResult { Scene = scene, Warnings = job.Warnings, SkippedEvents = job.SkippedEvents };
            }, () => EngineOf(path) == AnimEngine.Godot
                ? CoreStrings.FormatEngineImport_GodotUnreadable(name: Path.GetFileName(path))
                : CoreStrings.FormatEngineImport_UnityUnreadable(name: Path.GetFileName(path)));
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    /// <summary>가져오기 한 번의 상태: 진행·취소, 알림(같은 글은 한 번), 건너뛴 이벤트 수, 읽어 둔 텍스처와 만든 그림의 크기 합.</summary>
    private sealed class Job(IProgress<int>? progress, CancellationToken token)
    {
        public List<string> Warnings { get; } = [];
        public int SkippedEvents { get; set; }
        private readonly Dictionary<string, PixelImage?> _textures = new(StringComparer.OrdinalIgnoreCase);
        private long _pixels;
        private int _pictures;

        public void Check() => token.ThrowIfCancellationRequested();
        public void Report(int count) => progress?.Report(count);

        public void Warn(string message)
        {
            if (!Warnings.Contains(message)) Warnings.Add(message);
        }

        /// <summary>텍스처 그림(한 번만 읽음). 없거나 풀 수 없으면 알리고 null.</summary>
        public PixelImage? Texture(string path)
        {
            if (_textures.TryGetValue(path, out var known)) return known;
            Check();
            PixelImage? image = null;
            var name = Path.GetFileName(path);
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) Warn(CoreStrings.FormatEngineImport_Warning_TextureMissing(name: name));
                else if (info.Length > MaxTextureBytes) Warn(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: name));
                else if (Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)) image = PngIO.Load(path);
                else
                {
                    var notes = new List<string>();
                    image = ModelTexture.Decode(File.ReadAllBytes(path), name, notes);
                    if (image is null) Warn(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: name));
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                Warn(CoreStrings.FormatEngineImport_Warning_TextureUnreadable(name: name));
            }
            return _textures[path] = image;
        }

        /// <summary>그림 프레임 하나를 만들기 전에 한도를 본다(넘으면 <see cref="InvalidDataException"/>).</summary>
        public void CountPicture(long width, long height)
        {
            _pixels += width * height;
            if (++_pictures > MaxPictures || _pixels > MaxPicturePixels || width > PixelImage.MaxSize || height > PixelImage.MaxSize)
                throw new InvalidDataException(CoreStrings.EngineImport_TooManyPictures);
        }
    }

    /// <summary>글 파일을 읽는다(크기 한도). 없으면 <see cref="FileNotFoundException"/>.</summary>
    private static string ReadText(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException(CoreStrings.FormatEngineImport_FileMissing(name: Path.GetFileName(path)), path);
        if (info.Length > MaxTextBytes) throw new InvalidDataException(CoreStrings.FormatEngineImport_FileTooLarge(name: Path.GetFileName(path)));
        return File.ReadAllText(path);
    }

    /// <summary><paramref name="path"/>가 <paramref name="root"/> 폴더 안(아래)인지 — 프로젝트 밖 파일을 읽지 않게.</summary>
    private static bool IsInside(string root, string path)
    {
        var full = Path.GetFullPath(path);
        var rootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        return full.StartsWith(rootFull, OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    // ───────────── 그림(스프라이트 → 오브젝트 프레임) ─────────────

    /// <summary>
    /// 스프라이트 하나의 모습: 그림(잘라 낸 칸)과 그 안의 피벗 픽셀(왼쪽 위 원점 — 이 점이 오브젝트 원점에 놓임).
    /// 같은 그림·피벗은 같은 것으로 본다(<see cref="Key"/>).
    /// </summary>
    private sealed record Look(string Key, PixelImage Image, double PivotX, double PivotY);

    /// <summary>
    /// 오브젝트 하나가 쓰는 모습들 → 프레임(모든 프레임의 피벗이 같은 픽셀 자리에 오게 왼쪽·위를 투명으로 채움 — 피벗은 첫 모습 기준, 다른 모습은 가장 가까운 픽셀).
    /// 빈 모습(null — 스프라이트 없음·렌더러 꺼짐)은 투명한 1×1.
    /// </summary>
    private static void SetPictures(AnimObject o, IReadOnlyList<Look?> looks, int msPerFrame, Job job)
    {
        if (looks.Count == 0) return;
        var real = looks.OfType<Look>().ToList();
        double pivotX = 0, pivotY = 0;
        if (real.Count > 0)
        {
            // 첫 모습의 피벗에서 정수만큼 옮겨, 모든 모습의 피벗보다 오른쪽·아래가 되게
            pivotX = real[0].PivotX + Math.Max(0, Math.Ceiling(real.Max(l => l.PivotX - real[0].PivotX) - 1e-6));
            pivotY = real[0].PivotY + Math.Max(0, Math.Ceiling(real.Max(l => l.PivotY - real[0].PivotY) - 1e-6));
        }
        var made = new Dictionary<string, PixelImage>(StringComparer.Ordinal);
        foreach (var look in looks)
        {
            PixelImage frame;
            if (look is null) frame = new PixelImage(1, 1);
            else if (!made.TryGetValue(look.Key, out frame!))
            {
                int dx = (int)Math.Round(pivotX - look.PivotX), dy = (int)Math.Round(pivotY - look.PivotY);
                if (dx == 0 && dy == 0) frame = look.Image;
                else
                {
                    job.CountPicture(look.Image.Width + (long)dx, look.Image.Height + (long)dy);
                    frame = new PixelImage(look.Image.Width + dx, look.Image.Height + dy);
                    frame.Blit(look.Image, dx, dy);
                }
                made[look.Key] = frame;
            }
            o.Frames.Add(frame);
            o.FrameDurations.Add(msPerFrame);
        }
        o.PivotX = (float)pivotX;
        o.PivotY = (float)pivotY;
    }

    /// <summary>장면 프레임 하나 길이의 그림 프레임 길이(ms — 한 프레임짜리 그림 재생이 장면 길이를 한 칸 넘지 않게 내림).</summary>
    private static int FrameMs(int fps) => Math.Max(1, 1000 / Math.Max(1, fps));

    /// <summary>그림을 가장 가까운 픽셀로 <paramref name="scale"/>배 한 것(스프라이트의 유닛당 픽셀이 장면과 다를 때 — 크기가 한도를 넘으면 null).</summary>
    private static PixelImage? Resized(PixelImage image, double scale, Job job)
    {
        long w = Math.Max(1, (long)Math.Round(image.Width * scale)), h = Math.Max(1, (long)Math.Round(image.Height * scale));
        if (w > PixelImage.MaxSize || h > PixelImage.MaxSize) return null;
        job.CountPicture(w, h);
        var result = new PixelImage((int)w, (int)h);
        for (int y = 0; y < h; y++)
        {
            int sy = Math.Min(image.Height - 1, (int)((y + 0.5) / scale));
            for (int x = 0; x < w; x++) result.Pixels[y * (int)w + x] = image.Pixels[sy * image.Width + Math.Min(image.Width - 1, (int)((x + 0.5) / scale))];
        }
        return result;
    }

    /// <summary>그림을 뒤집은 것(가로·세로).</summary>
    private static PixelImage Flipped(PixelImage image, bool flipX, bool flipY)
    {
        var result = new PixelImage(image.Width, image.Height);
        for (int y = 0; y < image.Height; y++)
        {
            int sy = flipY ? image.Height - 1 - y : y;
            for (int x = 0; x < image.Width; x++) result.Pixels[y * image.Width + x] = image.Pixels[sy * image.Width + (flipX ? image.Width - 1 - x : x)];
        }
        return result;
    }

    // ───────────── 트랙 ─────────────

    /// <summary>
    /// 끊어 바뀌는 값(켜짐·보이는 그림)의 키: 0과 <paramref name="frames"/>(값이 바뀔 수 있는 프레임)에서 값이 바뀌는 곳마다.
    /// <paramref name="keep"/> 프레임에는 바뀌지 않아도 키를 둔다(엔진 클립의 마지막 키 — 애니메이션 길이).
    /// </summary>
    private static List<(int Frame, int Value)> StepKeys(IEnumerable<int> frames, Func<int, int> valueAt, int keep = -1)
    {
        var keys = new List<(int Frame, int Value)>();
        foreach (int f in frames.Append(0).Where(f => f >= 0).Distinct().Order())
        {
            int v = valueAt(f);
            if (keys.Count == 0 || keys[^1].Value != v || f == keep) keys.Add((f, v));
        }
        return keys;
    }

    /// <summary>시각(초)이 든 프레임: 그 시각부터 값이 바뀌므로 그 시각이거나 바로 뒤의 프레임.</summary>
    private static int FrameFrom(double seconds, double fps) => (int)Math.Clamp(Math.Ceiling(seconds * fps - 1e-3), 0, MaxFrames);

    /// <summary>오브젝트에 트랙을 넣는다(키가 없으면 넣지 않음).</summary>
    private static void SetTrack(AnimObject o, AnimProperty p, AnimTrack? track)
    {
        if (track is { Keys.Count: > 0 }) o.Tracks[p] = track;
    }

    /// <summary>곡선 → 그 값의 트랙(움직이지 않고 기본값과 같으면 넣지 않음).</summary>
    private static void SetCurve(AnimObject o, AnimProperty p, EngineCurve? curve, double fps, int lastFrame)
    {
        if (curve is null || curve.Times.Count == 0) return;
        SetTrack(o, p, AnimEngineCurves.Trim(AnimEngineCurves.ToTrack(curve, fps, lastFrame), o.BaseValue(p)));
    }

    /// <summary>기본값을 넣는다(값의 기본과 같으면 적지 않음).</summary>
    private static void SetBase(AnimObject o, AnimProperty p, double value)
    {
        float v = AnimEngineCurves.Clean(value);
        if (v == AnimObject.DefaultValue(p)) o.Values.Remove(p);
        else o.Values[p] = v;
    }

    /// <summary>
    /// 고른 애니메이션의 길이가 엔진 클립 길이(<paramref name="frames"/> 프레임)보다 짧으면(끝까지 그대로 있는 값뿐이라 키가 일찍 끝남) 마지막 프레임에 키를 하나 둔다:
    /// 키가 가장 늦게 끝나는 트랙에 그 값 그대로(트랙이 없으면 <paramref name="fallback"/> 오브젝트의 위치 X에 처음·끝 키).
    /// </summary>
    private static void HoldLength(AnimScene scene, int frames, AnimObject? fallback)
    {
        frames = Math.Min(frames, MaxFrames);
        if (frames <= 1 || scene.Length >= frames) return;
        (AnimObject Object, AnimProperty Property, AnimTrack Track)? latest = null;
        foreach (var o in scene.Objects)
            foreach (var (p, t) in o.Tracks)
                if (p is not (AnimProperty.Clip or AnimProperty.Active) && t.Keys.Count > 0 && (latest is not { } l || t.Keys[^1].Frame > l.Track.Keys[^1].Frame))
                    latest = (o, p, t);
        if (latest is { } found)
        {
            found.Track.Set(new AnimKey(frames - 1, found.Track.Keys[^1].Value));
            return;
        }
        if (fallback is null) return;
        var track = new AnimTrack();
        float value = fallback.BaseValue(AnimProperty.PositionX);
        track.Set(new AnimKey(0, value));
        track.Set(new AnimKey(frames - 1, value));
        fallback.Tracks[AnimProperty.PositionX] = track;
    }

    /// <summary>
    /// 그리는 차례를 엔진과 같게: <paramref name="order"/>(엔진이 그리는 차례 — 뒤에서 앞으로)대로 그려지도록 고친다. 장면의 차례(깊이 다음 계층 차례)와 이미 같으면 그대로,
    /// 다르면 먼저 형제끼리의 계층 차례를 엔진 차례로 바꾸고, 그래도 어긋나는 오브젝트(부모보다 뒤에 그려지는 자식 등)는 깊이(위치 Z)를 앞 오브젝트 바로 앞으로 옮긴다
    /// (정사영에서는 그리는 차례만 바뀜).
    /// </summary>
    private static void MatchDrawOrder(AnimScene scene, IReadOnlyList<AnimObject> order)
    {
        if (order.Count < 2) return;
        var depth = scene.Objects.ToDictionary(o => o, o => (double)Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), scene.WorldMatrix(o, 0)).Z);
        Dictionary<AnimObject, int> TreeIndex() => scene.Tree().Select((t, i) => (t.Object, i)).ToDictionary(x => x.Object, x => x.i);
        bool InOrder(Dictionary<AnimObject, int> tree)
        {
            for (int i = 1; i < order.Count; i++)
                if (depth[order[i]] < depth[order[i - 1]] || (depth[order[i]] == depth[order[i - 1]] && tree[order[i]] < tree[order[i - 1]])) return false;
            return true;
        }
        var tree = TreeIndex();
        if (InOrder(tree)) return;

        // 형제 차례: 자기와 자손 가운데 가장 먼저 그려지는 것의 차례대로(그림이 없는 가지는 뒤로). 이미 그 차례인 형제들은 그대로
        var rank = order.Select((o, i) => (o, i)).ToDictionary(x => x.o, x => x.i);
        var children = scene.Objects.ToLookup(o => scene.Find(o.ParentId));
        var first = new Dictionary<AnimObject, int>();
        int First(AnimObject o)
        {
            int best = rank.GetValueOrDefault(o, int.MaxValue);
            foreach (var c in children[o]) best = Math.Min(best, First(c));
            return first[o] = best;
        }
        foreach (var o in children[null]) First(o);
        var sorted = new List<AnimObject>(scene.Objects.Count);
        void Place(AnimObject? parent)
        {
            var siblings = children[parent].ToList();
            var drawn = siblings.Where(s => first[s] != int.MaxValue).Select(s => first[s]).ToList();
            if (!drawn.SequenceEqual(drawn.Order())) siblings = [.. siblings.Select((o, i) => (o, i)).OrderBy(x => first[x.o]).ThenBy(x => x.i).Select(x => x.o)];
            foreach (var s in siblings)
            {
                sorted.Add(s);
                Place(s);
            }
        }
        Place(null);
        scene.Objects.Clear();
        scene.Objects.AddRange(sorted);
        tree = TreeIndex();
        if (InOrder(tree)) return;

        var wanted = new Dictionary<AnimObject, double>();
        AnimObject? previous = null;
        foreach (var o in order)
        {
            double z = depth[o];
            if (previous is not null)
            {
                z = Math.Max(z, wanted[previous]);
                if (z == wanted[previous] && tree[o] < tree[previous]) z = Math.Floor(z) + 1;
            }
            wanted[o] = z;
            previous = o;
        }
        // 계층 차례(부모 먼저)로 자기 Z를 고친다: 부모가 옮겨진 만큼은 빼고
        var shift = new Dictionary<AnimObject, double>();
        foreach (var (o, _) in scene.Tree())
        {
            double parentShift = scene.Find(o.ParentId) is { } parent ? shift.GetValueOrDefault(parent) : 0;
            double own = wanted.TryGetValue(o, out var z) ? z - depth[o] : 0;
            shift[o] = own;
            float delta = (float)(own - parentShift);
            if (delta == 0) continue;
            AnimScene.Offset(o, AnimProperty.PositionZ, delta);
            foreach (var action in scene.Actions)
                if (action.Stored is { } stored && stored.TryGetValue(o.Id, out var tracks) && tracks.TryGetValue(AnimProperty.PositionZ, out var track))
                    foreach (var k in track.Keys.ToList()) track.Set(k with { Value = k.Value + delta });
        }
    }


    /// <summary>회전 행렬(X → Y → Z 차례 — <see cref="AnimObject.LocalMatrix"/>)을 만드는 도.</summary>
    private static Vector3 EulerOf(Quaternion rotation)
        => AnimScene.Euler(Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(rotation)));

    /// <summary>각을 앞 프레임 값에 가깝게 이어 붙인다(±180°를 넘어도 한 바퀴 튀지 않게).</summary>
    private static double Unwrap(double angle, double previous) => angle + 360 * Math.Round((previous - angle) / 360);
}
