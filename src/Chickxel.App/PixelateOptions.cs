using System.Text.Json;
using System.Text.Json.Serialization;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Pixelate;

namespace Chickxel.App;

/// <summary>AI 그림 픽셀로 정리 창의 화면 설정(설정 파일에 기억 — 단계 설정은 <see cref="AppSettings.PixelateSettings"/>).</summary>
public sealed class PixelateOptions
{
    public bool NewDocument { get; set; }
    /// <summary>적용·새 탭에 추가할 때 캔버스를 결과 그림 크기만큼 늘릴지(줄이지는 않음, 기본 끔 — 끄면 캔버스 밖 픽셀은 캔버스 밖 그림으로 남음).</summary>
    public bool GrowCanvas { get; set; }
    public int FrameDurationMs { get; set; } = 100;
    public int Fps { get; set; } = 8;
    public bool SavePalette { get; set; }
    public bool AiTouchUp { get; set; }
    /// <summary>AI 다듬기 부탁 글(null = 화면 언어의 기본 글).</summary>
    public string? AiPrompt { get; set; }
    public string AiProvider { get; set; } = "claude";
    public bool AddReference { get; set; }
    public int AiRankCount { get; set; } = 4;
    /// <summary>
    /// 픽셀로 정리 프리셋(목록 순서 = 왼쪽 프리셋 목록·자동 최적화가 도는 순서). 프리셋마다 단계 설정·칸별 최적화 켜기·예산·점수 기준을 갖고,
    /// 자동 최적화는 체크한(<see cref="OptimizePreset.Enabled"/>) 프리셋을 모두 차례로 돌린다. <see cref="Migrate"/> 뒤에는 비어 있지 않다.
    /// </summary>
    public List<OptimizePreset> OptimizePresets { get; set; } = [];
    /// <summary>왼쪽에서 마지막으로 고른 프리셋 이름(창을 다시 열면 그 프리셋을 고름 — 없으면 고르지 않은 상태).</summary>
    public string? SelectedPreset { get; set; }
    /// <summary>원본을 넣은 뒤 자동 최적화를 돌릴지(기본 끔, 사용자가 켜면 열기·끌어 놓기·붙여 넣기·바꾸기에 적용).</summary>
    public bool AutoOptimizeOnLoad { get; set; }
    /// <summary>왼쪽 설정 칸을 펼쳐 두었는지(기본 접힘 — 미리보기·후보가 넓게).</summary>
    public bool SettingsExpanded { get; set; }
    /// <summary>큰 미리보기 색 칸 묶음의 견본 최대 높이(미리보기 패널 높이 비율, 기본 ½ — 손잡이를 끌어 바꿈).</summary>
    public double ColorsHeight { get; set; } = 0.5;
    /// <summary>크게 보기 색 칸 묶음의 견본 최대 높이(크게 보기 판 높이 비율, 기본 ½).</summary>
    public double ZoomColorsHeight { get; set; } = 0.5;
    /// <summary>옵션 판(<see cref="Migrate"/>): 0 = 옛 설정 또는 새 옵션.</summary>
    public int Version { get; set; }
    public bool ShowGrid { get; set; } = true;
    /// <summary>원본 외곽선 붓의 반지름(원본 px, 0~64 — 원본 아래 막대).</summary>
    public int OutlineBrush { get; set; } = 4;
    public int Width { get; set; } = 1320;
    public int Height { get; set; } = 860;

    /// <summary>
    /// 판 4 전에 저장한 설정 파일에만 있는 낱개 자동 최적화 값(OptimizeParams·OptimizeTrials·OptimizeSeconds·Weight*·ScoreColorDistance·ScoreHueWeight)을
    /// 읽어 두는 자리. <see cref="Migrate"/>가 첫 프리셋으로 옮긴 뒤 비우므로 다시 저장되지 않는다(그 밖의 모르는 값도 함께 버림).
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Legacy { get; set; }

    /// <summary>판 9 전의 기본 프리셋 OKLCH1000 id(판 9가 직접 만든 프리셋으로 바꿈 — 기본 프리셋에서 빠짐).</summary>
    private const string RemovedOkLch1000 = "oklch1000";

    /// <summary>지금 옵션 판.</summary>
    public const int CurrentVersion = 14;

    /// <summary>
    /// 예전 판에서 저장한 값을 한 번만 옮기고 프리셋이 하나 이상 있게 한다. 판 1 = 자동 최적화 항목·예산을 새 기본값(외곽선 맞추기 방식만 빼고 모두, 2000번, 120초)으로.
    /// 판 2 = 새 자동 최적화 항목(색 거리·다른 색상 지키기)을 켠다. 판 3 = 명암 계열 우선 항목을 켠다.
    /// 판 4 = 낱개로 저장하던 항목·예산·점수 기준(<see cref="Legacy"/>)을 '기본' 프리셋 하나로 옮긴다.
    /// 판 5 = 기본 프리셋(<see cref="OptimizePreset.BuiltIns"/>) 중 같은 이름이 없는 것을 뒤에 더한다(한 번만 — 그 뒤 지운 기본 프리셋은 되살리지 않음).
    /// 판 6 = 프리셋 하나로 합침: 최적화 프리셋의 바꿔 볼 항목(Params)을 칸별 최적화(<see cref="OptimizePreset.Sections"/>)로 바꾸고 시작 설정은
    /// <paramref name="lastSettings"/>(예전에는 지금 설정에서 시작했음), 앞에 기본 설정 프리셋(기본·작은 스프라이트·색 적게·원본 색 유지)을, 뒤에 예전
    /// 수동 프리셋 파일(<paramref name="manualPresetsPath"/>)의 프리셋을 체크 없이 더한다.
    /// 단계 설정 JSON(마지막 설정·프리셋)은 빠진 값이 기본값이라 예전에 저장한 설정도 새 기본값(OKLCh 색상 가중·다른 색상 지키기·명암 계열 우선 켬)으로 읽힌다.
    /// 판 7 = 이미지 붙여넣기를 포함해 원본을 넣을 때의 자동 최적화를 기본으로 끈다(사용자가 다시 켜면 이후에는 그대로 기억한다).
    /// 판 8 = 프리셋 단계 설정에서 그림마다 다른 격자 값('자동 칸 크기에 더하기'·수동 격자 시작 X·Y — 예전 최적화가 써 넣은 값)을 지운다(<see cref="OptimizePreset.Canonical"/>).
    /// 판 9 = 기본 프리셋에서 빠진 OKLCH1000은 지우지 않고 직접 만든 프리셋으로 바꾼다(값 그대로 — 초기화하면 지워짐).
    /// 판 10 = 기본 프리셋의 디더링을 새 처음 값 '없음'으로(예전 처음 값 Bayer 2×2이거나 최적화가 써 넣은 디더). 디더링 '최적화 제외'(<see cref="OptimizePreset.KeepDither"/>)는
    /// 저장된 값이 없는 예전 프리셋이면 모두 켬으로 읽힌다.
    /// 판 11 = 기본 프리셋 '같은 색상 계열'을 '기본' 바로 뒤로 옮긴다(둘 다 있을 때 — 후보 줄도 이 차례).
    /// 판 12 = 배경 지우기의 처음 값이 '지우지 않음'이 되어, 프리셋의 배경 방식이 예전 처음 값 '자동'이면 '지우지 않음'으로(색 고르기로 정한 프리셋은 그대로).
    /// 판 13 = 기본 프리셋의 예전 기본 제한 시간(120초)을 300초로(빠른 확인의 30초와 사용자 지정 시간은 유지).
    /// 판 14 = 기본 프리셋의 기본 제한 시간을 무제한(0 — 시도 수로만 끝남)으로: 예전 처음 값 120초·300초인 것만(빠른 확인의 30초와 사용자 지정 시간은 유지).
    /// </summary>
    public void Migrate(string? lastSettings = null, string? manualPresetsPath = null)
    {
        if (Version < CurrentVersion)
        {
            bool fresh = OptimizePresets.Count == 0 && Legacy is null && Version == 0;
            if (OptimizePresets.Count == 0 && !fresh) OptimizePresets.Add(LegacyPreset());
            if (Version < 6)
            {
                var start = PixelatePresets.ParseSettings(lastSettings) is { } last ? OptimizePreset.Serialize(last) : null;
                foreach (var p in OptimizePresets)
                {
                    p.Sections = (int)OptimizeSections.From((OptimizeParam)(p.Params ?? (int)OptimizePreset.DefaultParams));
                    p.Params = null;
                    p.Settings ??= start;
                }
            }
            OptimizePreset.LocalizeBuiltIns(OptimizePresets);
            var builtIns = OptimizePreset.BuiltIns();
            int front = OptimizePreset.FrontCount(builtIns), insertAt = 0;
            for (int i = 0; i < builtIns.Count; i++)
            {
                var builtIn = builtIns[i];
                if (OptimizePresets.Any(p => p.BuiltIn == builtIn.BuiltIn || string.Equals(p.Name, builtIn.Name, StringComparison.OrdinalIgnoreCase))) continue;
                // 기본 프리셋 앞 묶음(설정 프리셋과 그 사이의 같은 색상 계열)은 앞에, 나머지 최적화 프리셋은 뒤에.
                if (i < front) OptimizePresets.Insert(insertAt++, builtIn);
                else OptimizePresets.Add(builtIn);
            }
            if (Version < 6 && manualPresetsPath is not null)
            {
                List<PixelatePreset> manual;
                try { manual = PixelatePresets.Load(manualPresetsPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { manual = []; }
                foreach (var m in manual)
                {
                    string name = m.Name;
                    for (int i = 2; OptimizePresets.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); i++) name = $"{m.Name} {i}";
                    OptimizePresets.Add(new OptimizePreset { Name = name, Enabled = false, Sections = 0, Settings = OptimizePreset.Serialize(m.Settings) });
                }
            }
            if (Version < 7) AutoOptimizeOnLoad = false;
            if (Version < 8)
                foreach (var p in OptimizePresets.Where(p => p.Settings is not null))
                    p.Settings = OptimizePreset.Serialize(p.StartSettings());
            if (Version < 9 && OptimizePresets.FirstOrDefault(p => p.BuiltIn == RemovedOkLch1000) is { } oklch)
                oklch.BuiltIn = null;
            if (Version < 10)
                foreach (var p in OptimizePresets.Where(p => p.BuiltIn is not null && p.Settings is not null))
                {
                    var start = p.StartSettings();
                    if (start.Palette.Dither != PaletteDither.None)
                        p.Settings = OptimizePreset.Serialize(start with { Palette = start.Palette with { Dither = PaletteDither.None } });
                }
            if (Version < 11 && OptimizePresets.FirstOrDefault(p => p.BuiltIn == "shade") is { } moved && OptimizePresets.Any(p => p.BuiltIn == "plain"))
            {
                OptimizePresets.Remove(moved);
                OptimizePresets.Insert(OptimizePresets.FindIndex(p => p.BuiltIn == "plain") + 1, moved);
            }
            if (Version < 12)
                foreach (var p in OptimizePresets.Where(p => p.Settings is not null))
                {
                    var start = p.StartSettings();
                    if (start.Background.Mode == BackgroundMode.Auto)
                        p.Settings = OptimizePreset.Serialize(start with { Background = start.Background with { Mode = BackgroundMode.None } });
                }
            if (Version < 14)
            {
                // 판 13(120 → 300초)과 판 14(→ 무제한)를 한 번에: 지금 처음 값이 무제한인 기본 프리셋에서 예전 처음 값 그대로인 것만.
                var unlimitedIds = OptimizePreset.BuiltIns().Where(p => p.Seconds == 0).Select(p => p.BuiltIn).ToHashSet();
                foreach (var p in OptimizePresets.Where(p => p.Seconds is 120 or 300 && unlimitedIds.Contains(p.BuiltIn)))
                    p.Seconds = 0;
            }
            Version = CurrentVersion;
        }
        Legacy = null;
        OptimizePresets.RemoveAll(p => p is null);
        if (OptimizePresets.Count == 0) OptimizePresets.AddRange(OptimizePreset.BuiltIns());
        OptimizePreset.LocalizeBuiltIns(OptimizePresets);
    }

    /// <summary><see cref="Migrate(string?, string?)"/>에 이 앱의 마지막 단계 설정과 예전 수동 프리셋 파일을 넘긴다(모든 호출은 이것으로).</summary>
    public void Migrate(AppSettings app) => Migrate(app.PixelateSettings, ManualPresetsPath);

    /// <summary>판 6 전의 수동 프리셋 파일(판 6이 프리셋 목록으로 옮김 — 그 뒤로는 읽거나 쓰지 않음).</summary>
    public static string ManualPresetsPath => Path.Combine(Platform.AppFolder, "Pixelate", PixelatePresets.FileName);

    /// <summary>판 4 전의 낱개 값으로 만든 '기본' 프리셋(판 1 전이면 항목·예산은 기본값, 판 2·3에서 더한 항목은 켬).</summary>
    private OptimizePreset LegacyPreset()
    {
        var preset = new OptimizePreset { Name = UiStrings.OptimizePreset_DefaultName };
        if (Legacy is not { } old) return preset;
        double Real(string key, double fallback)
            => old.TryGetValue(key, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var v) ? v : fallback;
        int Whole(string key, int fallback)
            => old.TryGetValue(key, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var v) ? v : fallback;
        var w = preset.Weights;
        preset.Weights = new ScoreWeights
        {
            Fidelity = Real("WeightFidelity", w.Fidelity),
            Orphans = Real("WeightOrphans", w.Orphans),
            OutlineGaps = Real("WeightOutlineGaps", w.OutlineGaps),
            Colors = Real("WeightColors", w.Colors),
            Consistency = Real("WeightConsistency", w.Consistency),
            Grid = Real("WeightGrid", w.Grid),
            OutlineThin = Real("WeightOutlineThin", w.OutlineThin),
            LineRegularity = Real("WeightLineRegularity", w.LineRegularity),
            ColorShift = Real("WeightColorShift", w.ColorShift),
            BlockRepetition = Real("WeightBlockRepetition", w.BlockRepetition),
        };
        int distance = Whole("ScoreColorDistance", (int)preset.ScoreColorDistance);
        if (Enum.IsDefined((ColorDistanceMode)distance)) preset.ScoreColorDistance = (ColorDistanceMode)distance;
        preset.ScoreHueWeight = PixelateRanges.HueWeight.Clamp(Real("ScoreHueWeight", preset.ScoreHueWeight));
        if (Version >= 1)
        {
            preset.Params = Whole("OptimizeParams", preset.Params ?? (int)OptimizePreset.DefaultParams) & (int)OptimizeParam.All;
            preset.Trials = Whole("OptimizeTrials", preset.Trials);
            preset.Seconds = Whole("OptimizeSeconds", preset.Seconds);
        }
        preset.Params ??= (int)OptimizePreset.DefaultParams;
        if (Version < 2) preset.Params |= (int)(OptimizeParam.ColorDistance | OptimizeParam.DistinctHues);
        if (Version < 3) preset.Params |= (int)OptimizeParam.ShadeFamily;
        return preset;
    }
}
