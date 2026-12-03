using System.Collections.Concurrent;
using System.Globalization;
using Acornima.Ast;
using Chickxel.Core.Edit;
using Jint;

namespace Chickxel.Core.Scripting;

/// <summary>
/// 실행하지 않고 원문만 읽어 안 정보(목록 이름용). 선언에 글자 그대로 적은 값만 읽는다.
/// 읽기 표시는 원문에 그 이름이 나오는지로 정한다(<see cref="ScriptSourceLocator.Mentions"/>): <see cref="ReadsOtherFrames"/> = <c>ctx.frameSource</c>,
/// <see cref="ReadsRenderedFrames"/> = <c>ctx.renderedFrameSource</c>,
/// <see cref="ReadsOtherLayers"/> = 다른 레이어 함수(<see cref="OtherLayerNames"/> — <c>layer</c>는 흔한 이름이라 속성 이름으로 나올 때만,
/// <see cref="ScriptSourceLocator.MentionsProperty"/>), <see cref="ReadsRenderedLayers"/> = 그중 효과까지 입힌 그림을 보는 함수
/// (<see cref="RenderedLayerNames"/>), <see cref="ReadsSlice"/> = <c>ctx.slice</c>(배열의 <c>slice</c>도 같은 이름이라 함께 걸린다 — 더 주기만 할 뿐 결과는 같다),
/// <see cref="ReadsFrameTag"/> = <c>ctx.frameTag</c>.
/// </summary>
public sealed record ScriptInfo(string? Name, string? Author, bool ReadsOtherFrames, bool ReadsOtherLayers = false, bool ReadsRenderedLayers = false,
    bool ReadsSlice = false)
{
    /// <summary>선언 <c>translations</c>의 언어별 이름(글자 그대로 적은 문자열만 — 설명·설정 이름은 읽지 않음). 해석 전 화면 이름에 쓴다.</summary>
    public IReadOnlyDictionary<string, ScriptTranslation> Translations { get; init; } = ScriptTranslations.Empty;

    /// <summary>선언 <c>language</c>(글자 그대로 적은 언어 코드 문자열만, 없거나 틀리면 null). 해석 전 화면 이름에 쓴다.</summary>
    public string? Language { get; init; }

    /// <summary>
    /// 원문에 <c>renderedFrameSource</c>가 나오는지: 미루는 스크립트(<c>deferred: true</c>)면 그릴 때 다른 프레임 원본과 그 프레임에 다른 효과를 입힌 그림을
    /// 넘긴다(잔상과 같은 캐시·무효화).
    /// </summary>
    public bool ReadsRenderedFrames { get; init; }

    /// <summary>원문에 <c>frameTag</c>가 나오는지: 그릴 때 그 프레임이 든 태그 이름을 넘긴다(<see cref="Model.AnimatedEffect.FrameTag"/>).</summary>
    public bool ReadsFrameTag { get; init; }

    /// <summary>원문에 <c>movePivot</c>이 나오는지: 그림을 옮긴 거리를 알릴 수 있는 효과(<c>ctx.movePivot</c>) — 아니면 피벗 이동을 재지 않는다.</summary>
    public bool MovesPivot { get; init; }

    /// <summary>
    /// 다른 레이어를 읽는 <c>ctx</c> 함수 이름. 모두 레이어 고르기 설정(<c>type: "layer"</c>)의 키를 받아 그 설정으로 고른 레이어를 읽는다
    /// (<see cref="Model.ScriptLayerContext"/> — 그릴 때 고른 이름의 레이어만 담는다).
    /// </summary>
    public static IReadOnlyList<string> OtherLayerNames { get; } = ["layer", "layerWithEffects", "layerEffects"];

    /// <summary>다른 레이어를 효과까지 입혀 읽는 <c>ctx</c> 함수 이름(겹쳐 그릴 때 건너뛰는 효과 — <see cref="Model.ScriptLayerContext"/>).</summary>
    public static IReadOnlyList<string> RenderedLayerNames { get; } = ["layerWithEffects"];
}

/// <summary>
/// 이 앱 프로세스가 아는 스크립트 원문(해시 → 원문)과 해석 결과. 여러 스레드에서 같이 쓴다.
/// <para>
/// 원문 해시가 스크립트 정체이므로 열린 프로젝트끼리 같이 써도 된다. 프로젝트의 스크립트 표(<see cref="Model.SpriteProject.Scripts"/>)는
/// 파일에 저장할 원문이고, 여기는 렌더러가 해시로 원문과 해석 결과를 찾는 곳이다. 원문은 버리지 않는다(렌더러가 해시로 다시 찾음).
/// </para>
/// <para>
/// 해석 결과(문법 트리·Jint 준비·빠른 경로 코드)는 크고 효과 만들기에서 고칠 때마다 새 해시가 생기므로, 최근에 쓴 <see cref="MaxRetainedPrograms"/>개만
/// 붙잡고 나머지는 약한 참조로 둔다: 누가 아직 들고 있으면(쓰는 중) 같은 결과를 다시 쓰고, 버려졌으면 다음에 원문에서 다시 해석한다(같은 결과 — 결정론적).
/// 해석 실패는 작고 상태 표시(<see cref="ScriptEffectRuntime.StatusOf"/>)가 읽으므로 늘 붙잡는다.
/// </para>
/// </summary>
public static class ScriptLibrary
{
    /// <summary>스크립트 하나가 기억하는 여백 계산 결과 수(넘으면 비우고 다시 셈).</summary>
    private const int MaxPaddings = 256;

    /// <summary>강하게 붙잡는 해석 성공 결과 수(공식 효과 23개 + 프로젝트 스크립트 여유).</summary>
    private const int MaxRetainedPrograms = 64;

    private sealed class Entry(string source, ScriptInfo info)
    {
        private readonly Lock _gate = new();
        private ScriptParseResult? _strong;
        private WeakReference<ScriptParseResult>? _weak;

        public string Source { get; } = source;
        public ScriptInfo Info { get; } = info;

        /// <summary>마지막으로 해석 결과를 찾은 때(<see cref="Environment.TickCount64"/>) — 오래 안 쓴 것부터 약한 참조로 내린다.</summary>
        public long LastUsed;

        /// <summary>한 번이라도 해석에 성공했으면 선언의 이름·번역·언어(결과를 내려도 <see cref="NameOf"/>가 같은 이름을 내게).</summary>
        public DeclaredName? Declared => Volatile.Read(ref _declared);
        private DeclaredName? _declared;

        /// <summary>해석 결과를 강하게 붙잡고 있는지(해석 성공만 — 실패는 내리지 않는다).</summary>
        public bool RetainsProgram => Volatile.Read(ref _strong) is { Success: true };

        /// <summary>해석 결과(없으면 이 스레드에서 해석 — 같은 원문은 한 번에 한 스레드만). 새로 붙잡았으면 <paramref name="retained"/>.</summary>
        public ScriptParseResult Parsed(out bool retained)
        {
            Touch();
            retained = false;
            if (Volatile.Read(ref _strong) is { } strong) return strong;
            lock (_gate)
            {
                if (_strong is { } again) return again;
                if (_weak is null || !_weak.TryGetTarget(out var result))
                {
                    result = ScriptEffectProgram.Parse(Source);
                    if (result.Program is { } program) Volatile.Write(ref _declared, new DeclaredName(program.Name, program.Translations, program.Language));
                }
                Volatile.Write(ref _strong, result);
                _weak = null;
                retained = result.Success;
                return result;
            }
        }

        /// <summary>이미 해석했고 아직 살아 있으면 그 결과(해석을 시작하지 않고 해석 중이어도 기다리지 않음 — 화면 스레드에서 부름).</summary>
        public ScriptParseResult? TryGetParsed()
            => Volatile.Read(ref _strong) ?? (Volatile.Read(ref _weak) is { } weak && weak.TryGetTarget(out var alive) ? alive : null);

        /// <summary>해석 성공 결과를 약한 참조로 내린다(들고 있는 쪽이 있으면 살아 있음).</summary>
        public void Release()
        {
            lock (_gate)
            {
                if (_strong is not { Success: true } strong) return;
                // 약한 참조를 먼저 둔다(잠그지 않고 읽는 TryGetParsed가 그 사이에 둘 다 비어 보지 않게)
                Volatile.Write(ref _weak, new WeakReference<ScriptParseResult>(strong));
                Volatile.Write(ref _strong, null);
            }
        }

        // 1ms 안에 여러 번 찾으면 한 번만 쓴다(여러 작업 스레드가 같은 칸을 계속 쓰지 않게)
        private void Touch()
        {
            long now = Environment.TickCount64;
            if (Volatile.Read(ref LastUsed) != now) Volatile.Write(ref LastUsed, now);
        }

        /// <summary>여백 계산 결과(실패도 — 시간 한도에 걸리는 <c>padding</c>을 프레임마다 다시 부르지 않게).</summary>
        public ConcurrentDictionary<(ScriptSettingValues Settings, int Width, int Height), (EffectPadding Padding, ScriptError? Error)> Paddings { get; } = new();
        /// <summary>설정값마다 마지막 여백 실패(렌더러가 그 효과의 실패로 센다).</summary>
        public ConcurrentDictionary<ScriptSettingValues, ScriptError> PaddingErrors { get; } = new();
    }

    private sealed record DeclaredName(string Name, IReadOnlyDictionary<string, ScriptTranslation> Translations, string? Language);

    private static readonly ConcurrentDictionary<string, Entry> s_entries = new(StringComparer.Ordinal);
    private static readonly Lock s_trimGate = new();

    /// <summary>
    /// 실행 상태가 바뀌어 같은 효과 값의 결과가 달라질 수 있음(아무 스레드에서나 불림). 받는 쪽은 효과 결과 캐시를 버리고 다시 그린다.
    /// </summary>
    public static event Action? Changed;

    /// <summary>원문을 더하고 해시를 돌려준다(이미 있으면 그대로). 줄바꿈·BOM은 <see cref="ScriptEffectProgram.NormalizeSource"/>로 정리한다.</summary>
    public static string Add(string source)
    {
        var text = ScriptEffectProgram.NormalizeSource(source);
        var hash = ScriptEffectProgram.HashOf(text);
        s_entries.GetOrAdd(hash, _ => new Entry(text, ReadInfo(text)));
        return hash;
    }

    /// <summary>해시 모양(SHA-256 소문자 16진수 64자)인지.</summary>
    public static bool IsHash(string? hash)
        => hash is { Length: 64 } && hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>정리한 원문(모르면 null).</summary>
    public static string? SourceOf(string hash) => s_entries.TryGetValue(hash, out var e) ? e.Source : null;

    /// <summary>실행하지 않고 읽은 정보(원문을 모르면 null).</summary>
    public static ScriptInfo? InfoOf(string hash) => s_entries.TryGetValue(hash, out var e) ? e.Info : null;

    /// <summary>
    /// 화면 이름: 해석했으면 선언의 이름, 아니면 원문에 글자로 적힌 이름(모르면 null) — 둘 다 화면 언어(<see cref="CultureInfo.CurrentUICulture"/>)의
    /// 번역이 있으면 그것(<see cref="ScriptEffectProgram.NameFor"/>). 해석을 시작하지 않는다.
    /// </summary>
    public static string? NameOf(string hash)
    {
        if (!s_entries.TryGetValue(hash, out var e)) return null;
        var culture = CultureInfo.CurrentUICulture;
        if (e.Declared is { } declared) return ScriptTranslations.NameFor(declared.Translations, declared.Name, culture, declared.Language);
        return e.Info.Name is { } name ? ScriptTranslations.NameFor(e.Info.Translations, name, culture, e.Info.Language) : null;
    }

    /// <summary>
    /// 해석 결과(원문을 모르면 null). 처음 부르면 그 스레드에서 해석한다 — 오래 걸릴 수 있어 화면 스레드에서는
    /// <see cref="TryGetParsed"/>를 쓴다.
    /// </summary>
    public static ScriptParseResult? Parse(string hash)
    {
        if (!s_entries.TryGetValue(hash, out var e)) return null;
        var result = e.Parsed(out bool retained);
        if (retained) Trim();
        return result;
    }

    /// <summary>이미 해석했으면 그 결과(해석을 시작하지 않음 — 내린 결과가 버려졌으면 null).</summary>
    public static ScriptParseResult? TryGetParsed(string hash)
        => s_entries.TryGetValue(hash, out var e) ? e.TryGetParsed() : null;

    /// <summary>실행할 수 있는 해석 결과(원문을 알고 오류 없이 해석됨). 아니면 null.</summary>
    public static ScriptEffectProgram? Runnable(string hash) => Parse(hash)?.Program;

    // 붙잡은 해석 성공 결과가 MaxRetainedPrograms개를 넘으면 오래 안 쓴 것부터 약한 참조로 내린다(새로 붙잡을 때만 — 해석보다 훨씬 싸다)
    private static void Trim()
    {
        lock (s_trimGate)
        {
            var retained = new List<(long LastUsed, Entry Entry)>();
            foreach (var entry in s_entries.Values)
                if (entry.RetainsProgram) retained.Add((Volatile.Read(ref entry.LastUsed), entry));
            if (retained.Count <= MaxRetainedPrograms) return;
            retained.Sort((a, b) => b.LastUsed.CompareTo(a.LastUsed));
            for (int i = MaxRetainedPrograms; i < retained.Count; i++) retained[i].Entry.Release();
        }
    }

    /// <summary>
    /// 이 스레드에서 스크립트를 미리 해석하고 Jint 실행기를 띄운다(13.4: 첫 실행이 느리므로 프로젝트를 열 때 작업 스레드에서).
    /// </summary>
    public static void Prewarm(IEnumerable<string> hashes)
    {
        foreach (var hash in hashes)
            if (Runnable(hash) is { } program)
                ScriptSandbox.Run(program.Limits, CancellationToken.None, _ => true);
    }

    /// <summary>
    /// 설정 <paramref name="settings"/>로 <paramref name="width"/>×<paramref name="height"/>에 더하는 여백(같은 입력은 다시 계산하지 않음).
    /// <c>padding</c>이 실패하면 넓히지 않고(0) 그 실패를 같은 열쇠로 기억하며, 렌더러가 그 효과의 실패로 세도록 설정값별로도 남긴다
    /// (<see cref="PaddingErrorOf"/> — 다시 실행하면 지움).
    /// </summary>
    internal static EffectPadding Padding(string hash, ScriptEffectProgram program, ScriptSettingValues settings, int width, int height)
    {
        var entry = s_entries[hash];
        var key = (settings, width, height);
        if (entry.Paddings.TryGetValue(key, out var known)) return known.Padding;
        (EffectPadding Padding, ScriptError? Error) result;
        try
        {
            result = (program.Padding(settings, width, height), null);
        }
        catch (ScriptEffectException ex)
        {
            result = (default, ex.Error);
            entry.PaddingErrors[settings] = ex.Error;
        }
        if (entry.Paddings.Count >= MaxPaddings) entry.Paddings.Clear();
        entry.Paddings[key] = result;
        return result.Padding;
    }

    /// <summary>설정값 <paramref name="settings"/>로 부른 <c>padding</c>의 실패(없으면 null).</summary>
    internal static ScriptError? PaddingErrorOf(string hash, ScriptSettingValues settings)
        => s_entries.TryGetValue(hash, out var e) && e.PaddingErrors.TryGetValue(settings, out var error) ? error : null;

    /// <summary>기억한 여백 실패를 지운다(사용자가 다시 실행 — 다음 계산에서 <c>padding</c>을 다시 부름).</summary>
    internal static void ForgetPaddingFailures(string hash)
    {
        if (!s_entries.TryGetValue(hash, out var e)) return;
        foreach (var (key, value) in e.Paddings)
            if (value.Error is not null) e.Paddings.TryRemove(key, out _);
        e.PaddingErrors.Clear();
    }

    /// <summary>실행 상태가 바뀌어 결과를 다시 그려야 함(<see cref="ScriptEffectRuntime.Resume"/>).</summary>
    internal static void NotifyChanged() => Changed?.Invoke();

    // 문법 트리만 읽는다(실행 없음). 문법 오류면 아무것도 모른다
    private static ScriptInfo ReadInfo(string text)
    {
        Script program;
        try
        {
            program = ScriptSandbox.Prepare(text).Program!;
        }
        catch (ScriptPreparationException)
        {
            return new ScriptInfo(null, null, false);
        }
        return new ScriptInfo(ScriptSourceLocator.DeclaredString(program, "name")?.Trim() is { Length: > 0 } name ? name : null,
            ScriptSourceLocator.DeclaredString(program, "author")?.Trim() is { Length: > 0 } author ? author : null,
            ScriptSourceLocator.Mentions(program, "frameSource"),
            ScriptInfo.OtherLayerNames.Any(n => n == "layer" ? ScriptSourceLocator.MentionsProperty(program, n) : ScriptSourceLocator.Mentions(program, n)),
            ScriptInfo.RenderedLayerNames.Any(n => ScriptSourceLocator.Mentions(program, n)),
            ScriptSourceLocator.Mentions(program, "slice"))
        {
            Translations = ScriptSourceLocator.DeclaredTranslatedNames(program),
            Language = ScriptSourceLocator.DeclaredString(program, "language") is { } language && ScriptTranslations.IsLanguageCode(language) ? language : null,
            ReadsRenderedFrames = ScriptSourceLocator.Mentions(program, "renderedFrameSource"),
            ReadsFrameTag = ScriptSourceLocator.Mentions(program, "frameTag"),
            // ctx.movePivot 호출만 센다(선언의 movePivot: false 같은 키는 아님)
            MovesPivot = ScriptSourceLocator.MentionsProperty(program, "movePivot"),
        };
    }
}
