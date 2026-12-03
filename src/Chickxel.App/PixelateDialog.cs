using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Avalonia.Automation;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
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

/// <summary>
/// 왼쪽 설정 칸의 최적화 켜기(칸 머리의 '최적화' — <see cref="OptimizePreset.Sections"/>). 켠 칸의 값은 자동 최적화가 바꿔 보고, 끈 칸은 적은 값 그대로 쓴다.
/// </summary>
[Flags]
public enum OptimizeSection
{
    None = 0,
    Background = 1,
    Grid = 2,
    Downsample = 4,
    Palette = 8,
    Cleanup = 16,
    All = Background | Grid | Downsample | Palette | Cleanup,
}

/// <summary>칸별 최적화 ↔ 자동 최적화 항목(<see cref="OptimizeParam"/>).</summary>
public static class OptimizeSections
{
    /// <summary>
    /// 칸마다 바꿔 보는 항목 — 그 칸에서 바꿔 볼 수 있는 것은 모두(팔레트 방식도 모든 방식 사이에서, 정리 칸은 외곽선 맞추기 방식까지).
    /// 방식에 딸린 항목은 그 방식인 시도에서만 바뀐다(<see cref="PixelateOptimizer.Applicable"/>).
    /// </summary>
    public static readonly (OptimizeSection Section, OptimizeParam Params)[] Map =
    [
        (OptimizeSection.Background, OptimizeParam.StickerBorder),
        (OptimizeSection.Grid, OptimizeParam.Grid),
        (OptimizeSection.Downsample, OptimizeParam.DownsampleMode | OptimizeParam.BorderFraction | OptimizeParam.AlphaThreshold | OptimizeParam.SnapStep),
        (OptimizeSection.Palette, OptimizeParam.Colors | OptimizeParam.PaletteColorSource | OptimizeParam.PaletteMethod | OptimizeParam.EdgeWeight | OptimizeParam.ColorDistance
            | OptimizeParam.DistinctHues | OptimizeParam.ShadeFamily | OptimizeParam.Dither | OptimizeParam.SnapOutline | OptimizeParam.OutlineDarkness | OptimizeParam.GroupRange),
        (OptimizeSection.Cleanup, OptimizeParam.Cleanup | OptimizeParam.OutlineFit | OptimizeParam.VectorTolerance | OptimizeParam.VectorBlob | OptimizeParam.VectorCornerAngle),
    ];

    public static OptimizeParam Params(OptimizeSection sections)
        => Map.Where(m => sections.HasFlag(m.Section)).Aggregate(OptimizeParam.None, (a, m) => a | m.Params);

    /// <summary>예전 항목 체크에서 칸별 최적화로: 칸의 항목이 하나라도 켜져 있었으면 그 칸을 켠다.</summary>
    public static OptimizeSection From(OptimizeParam p)
        => Map.Where(m => (p & m.Params) != 0).Aggregate(OptimizeSection.None, (a, m) => a | m.Section);
}

/// <summary>
/// 픽셀로 정리 프리셋: 이름, 체크(자동 최적화를 누르면 함께 돌림), 시작 단계 설정(<see cref="Settings"/>), 칸별 최적화(<see cref="Sections"/>)·예산과 고정 점수 기준
/// (점수용 주요 색 변화 거리·항목별 비중). 최적화하는 칸이 없으면 적은 설정 그대로인 수동 프리셋이다.
/// </summary>
public sealed class OptimizePreset
{
    /// <summary>예전(판 6 전) 기본 바꿔 볼 항목 — 판 6이 칸별 최적화로 옮길 때만 쓴다.</summary>
    public const OptimizeParam DefaultParams = OptimizeParam.SelectAll;
    public const int DefaultTrials = 2000;
    /// <summary>새 프리셋의 제한 시간(초) — 0 = 무제한(시도 수로만 끝남).</summary>
    public const int DefaultSeconds = 0;
    /// <summary>시도 수·초 칸의 최소. 0은 해당 예산 제한 없음.</summary>
    public const int MinBudget = 0;
    public const int MaxTrials = 10000;
    public const int MaxSeconds = 600;

    public string Name { get; set; } = "";
    /// <summary>
    /// 기본 프리셋의 고정 id(<see cref="BuiltIns"/>) — 있으면 <see cref="Name"/>은 화면 언어의 이름으로 바뀐다(번역이 없는 언어는 영어).
    /// 이름을 바꾸면 null(사용자 프리셋)이 된다.
    /// </summary>
    public string? BuiltIn { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Favorite { get; set; }
    /// <summary>시작 단계 설정 JSON(<see cref="PixelatePresets.SerializeSettings"/> — 고정 색·뺀 색은 넣지 않음). null = 기본 설정.</summary>
    public string? Settings { get; set; }
    /// <summary>최적화할 칸(<see cref="OptimizeSection"/> 비트).</summary>
    public int Sections { get; set; } = (int)OptimizeSection.All;
    /// <summary>판 6 전에 저장한 바꿔 볼 항목(<see cref="OptimizeParam"/> 비트) — 읽기만, <see cref="PixelateOptions.Migrate"/>가 <see cref="Sections"/>로 옮기고 비운다.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Params { get; set; }
    public int Trials { get; set; } = DefaultTrials;
    public int Seconds { get; set; } = DefaultSeconds;
    /// <summary>후보 설정과 별도로 고정하는 점수용 주요 색 변화 거리.</summary>
    public ColorDistanceMode ScoreColorDistance { get; set; } = ColorDistanceMode.OkLchHue;
    /// <summary>점수용 OKLCh 가중 거리의 색상(H)·밝기(L)·채도(C) 가중치(<see cref="ScoreColorDistance"/>가 OKLCh 색상 가중일 때만 씀).</summary>
    public double ScoreHueWeight { get; set; } = 2;
    public double ScoreLightWeight { get; set; } = 1;
    public double ScoreChromaWeight { get; set; } = 1;
    /// <summary>점수의 목표 색 수(결과 색이 목표보다 많으면 '색 수' 감점 — <see cref="ScoreTargetStrict"/>면 적어도). 0 = 자동(색 수를 점수에서 보지 않음).</summary>
    public int ScoreTargetColors { get; set; }
    /// <summary>목표 색 수 '강제': 결과 색이 목표보다 적어도 감점(기본 끔 — 적은 쪽은 감점 없음).</summary>
    public bool ScoreTargetStrict { get; set; }
    public ScoreWeights Weights { get; set; } = new();
    /// <summary>'원본과 닮음' 색 차이 판정(기본 칸끼리·우세 색 묶음 — 저장된 값이 없는 예전 프리셋도 이 기본값).</summary>
    public FidelityJudge Fidelity { get; set; } = new();
    /// <summary>팔레트 칸을 최적화해도 팔레트 방식은 바꾸지 않는다(팔레트 '방식' 옆 '최적화 제외' — 그 방식의 다른 항목은 바꿔 봄).</summary>
    public bool KeepPaletteMethod { get; set; }
    /// <summary>
    /// 팔레트 칸을 최적화해도 디더링은 바꾸지 않는다(팔레트 '디더링' 옆 '최적화 제외', 기본 켬 — 저장된 값이 없는 예전 프리셋도 켬). 디더 무늬는 평균 색이 원본에
    /// 가까워 점수가 오르므로, 켜 두지 않으면 최적화가 확대하면 바둑판·엉뚱한 색 점이 보이는 디더를 고르곤 했다.
    /// </summary>
    public bool KeepDither { get; set; } = true;
    /// <summary>
    /// 칸 맞추기 따로 최적화(픽셀 격자 칸의 체크 — <see cref="PixelateOptimizeOptions.GridFirst"/>): 격자 칸 머리의 '최적화'와 상관없이 격자 항목을 먼저 따로 찾고,
    /// 그 격자 그대로 켠 칸의 항목을 찾는다.
    /// </summary>
    public bool GridFirst { get; set; }
    /// <summary>칸 경계를 줄·열마다 ±30% 안에서 맞추고, 그 격자만 최적화에서 고정(<see cref="PixelateOptimizeOptions.LockGrid"/>).</summary>
    public bool LockGrid { get; set; }
    /// <summary>
    /// 뽑아서 찾을 프레임 수(0 = 모든 프레임 — <see cref="PixelateOptimizeOptions.SampleFrames"/>): 프레임이 많은 원본은 처음·끝을 넣어 고르게 이만큼만 뽑아 찾고,
    /// 찾은 설정을 모든 프레임에 적용한다.
    /// </summary>
    public int SampleFrames { get; set; } = DefaultSampleFrames;
    public const int DefaultSampleFrames = 5;
    public const int MaxSampleFrames = 64;

    /// <summary>최적화가 팔레트 색 거리를 바꿔도 모든 후보를 재는 '주요 색 변화'의 고정 기준.</summary>
    [JsonIgnore]
    public ColorMetric ScoreMetric => new(ScoreColorDistance, ScoreHueWeight, lightWeight: ScoreLightWeight, chromaWeight: ScoreChromaWeight);

    /// <summary>켠 칸에서 바꿔 볼 항목(격자 고정·팔레트 방식·디더링 제외를 적용).</summary>
    [JsonIgnore]
    public OptimizeParam OptimizeParams => OptimizeSections.Params((OptimizeSection)Sections | (GridFirst && !LockGrid ? OptimizeSection.Grid : OptimizeSection.None))
        & ~(LockGrid ? OptimizeParam.Grid | OptimizeParam.OutlineDarkness | OptimizeParam.OutlineFit | OptimizeParam.StickerBorder : OptimizeParam.None)
        & ~(KeepPaletteMethod ? OptimizeParam.PaletteMethod : OptimizeParam.None)
        & ~(KeepDither ? OptimizeParam.Dither : OptimizeParam.None);

    /// <summary>시작 단계 설정(없거나 읽을 수 없으면 기본 설정 — <see cref="Canonical"/> 모양이라 예전에 저장한 그림별 격자 값은 빠짐).</summary>
    public PixelateSettings StartSettings()
    {
        var s = Canonical(PixelatePresets.ParseSettings(Settings) ?? DefaultSettings);
        return LockGrid ? s with { Grid = RowGrid(s.Grid) } : s;
    }
    /// <summary>균일한 전체 격자에서 시작해 한 줄·한 열씩 경계를 ±30% 안에서 보정한다.</summary>
    public static PixelGridSettings RowGrid(PixelGridSettings grid) => grid with
    {
        Jitter = 0,
        LocalCorrection = true,
        LocalShift = 0.30,
        LocalBand = 1,
        LocalMinCell = 4,
    };

    /// <summary>픽셀로 정리 창의 처음 단계 설정: 엔진 기본값에서 배경 지우기만 '지우지 않음'(배경은 사용자가 켤 때만 지움 — 원본 아래 막대의 지우개 토글이나 1. 배경).</summary>
    public static PixelateSettings DefaultSettings => new() { Background = new BackgroundSettings { Mode = BackgroundMode.None } };

    /// <summary>
    /// 프리셋에 담는 모양: 고정 색·뺀 색은 그 그림의 뒤처리라 빼고, 기존 팔레트 색·이름은 '기존 팔레트' 방식일 때만 남긴다(다른 방식에서는 쓰지 않음 —
    /// 예전 설정은 방식과 관계없이 고른 팔레트를 담아, 같은 설정인데 저장하지 않은 변경으로 보였음).
    /// 격자의 그림마다 다른 값도 뺀다(<see cref="WithoutImageGrid"/>). 정리하기에서는 왼쪽에 적힌 값을 그대로 쓰지만 프리셋에는 저장하지 않는다.
    /// </summary>
    public static PixelateSettings Canonical(PixelateSettings s) => WithoutImageGrid(s) with
    {
        Palette = s.Palette.Method == PaletteMethod.Existing
            ? s.Palette with { PinnedColors = [], ExcludedColors = [] }
            : s.Palette with { PinnedColors = [], ExcludedColors = [], ExistingColors = [], ExistingName = null },
    };

    /// <summary>
    /// 격자의 '자동 칸 크기에 더하기'와 수동 격자 시작 X·Y를 0으로: 원본 px로 잰 그 그림만의 값이라 프리셋이나 다른 그림에 남기면 엉뚱한 칸 크기가 된다
    /// (예전에는 최적화가 찾은 값을 프리셋에 써 넣어 +20~+45px가 쌓였고, 다음 그림이 5×10 덩어리로 나왔다).
    /// </summary>
    public static PixelateSettings WithoutImageGrid(PixelateSettings s) => s with { Grid = s.Grid with { ScaleAdjust = 0, OffsetX = 0, OffsetY = 0 } };

    /// <summary>프리셋에 넣을 설정 JSON(<see cref="Canonical"/> 모양, 줄바꿈 없이).</summary>
    public static string Serialize(PixelateSettings s) => PixelatePresets.SerializeSettings(Canonical(s), indented: false);

    /// <summary>이 프리셋으로 돌릴 자동 최적화 설정(예산은 칸 범위 안으로).</summary>
    public PixelateOptimizeOptions Options() => new()
    {
        Params = OptimizeParams,
        MaxTrials = Math.Clamp(Trials, MinBudget, MaxTrials),
        MaxTime = TimeSpan.FromSeconds(Math.Clamp(Seconds, MinBudget, MaxSeconds)),
        Weights = Weights,
        ScoreMetric = ScoreMetric,
        Fidelity = Fidelity,
        TargetColors = Math.Max(0, ScoreTargetColors),
        StrictTargetColors = ScoreTargetStrict,
        GridFirst = GridFirst && !LockGrid,
        LockGrid = LockGrid,
        SampleFrames = Math.Clamp(SampleFrames, 0, MaxSampleFrames),
    };

    /// <summary>이름만 <paramref name="name"/>인 사본(사용자 프리셋 — 기본 프리셋 id 없음, 체크 없음).</summary>
    public OptimizePreset Clone(string name)
    {
        var copy = (OptimizePreset)MemberwiseClone();
        copy.Name = name;
        copy.BuiltIn = null;
        copy.Favorite = false;
        return copy;
    }

    /// <summary>저장하는 값(설정·칸별 최적화·예산·점수 기준)이 같은지 — 이름·체크·즐겨찾기는 보지 않는다.</summary>
    public bool SameValues(OptimizePreset other)
        => Canonical(StartSettings()).Key() == Canonical(other.StartSettings()).Key()
           && Sections == other.Sections && KeepPaletteMethod == other.KeepPaletteMethod && KeepDither == other.KeepDither && GridFirst == other.GridFirst && LockGrid == other.LockGrid
           && Trials == other.Trials && Seconds == other.Seconds && SampleFrames == other.SampleFrames
           && ScoreColorDistance == other.ScoreColorDistance && ScoreHueWeight.Equals(other.ScoreHueWeight) && ScoreLightWeight.Equals(other.ScoreLightWeight)
           && ScoreChromaWeight.Equals(other.ScoreChromaWeight) && ScoreTargetColors == other.ScoreTargetColors && ScoreTargetStrict == other.ScoreTargetStrict
           && Weights == other.Weights && Fidelity == other.Fidelity;

    /// <summary>값(설정·칸별 최적화·예산·점수 기준)을 <paramref name="from"/>에서 가져온다.</summary>
    public void CopyValues(OptimizePreset from)
    {
        Settings = from.Settings;
        Sections = from.Sections;
        KeepPaletteMethod = from.KeepPaletteMethod;
        KeepDither = from.KeepDither;
        GridFirst = from.GridFirst;
        LockGrid = from.LockGrid;
        Trials = from.Trials;
        Seconds = from.Seconds;
        SampleFrames = from.SampleFrames;
        ScoreColorDistance = from.ScoreColorDistance;
        ScoreHueWeight = from.ScoreHueWeight;
        ScoreLightWeight = from.ScoreLightWeight;
        ScoreChromaWeight = from.ScoreChromaWeight;
        ScoreTargetColors = from.ScoreTargetColors;
        ScoreTargetStrict = from.ScoreTargetStrict;
        Weights = from.Weights;
        Fidelity = from.Fidelity;
    }

    /// <summary>
    /// 기본 프리셋 id → 이름 문구 키(null = 언어와 무관한 이름 그대로), 이름으로 찾아 id를 붙일지(설정 프리셋 '기본'은 예전 최적화 프리셋 '기본'과 이름이 같아
    /// 이름으로 찾지 않는다).
    /// </summary>
    private static readonly (string Id, string? Key, string Fixed, bool MatchName)[] BuiltInIds =
    [
        ("plain", nameof(UiStrings.Pixelate_Preset_Default), "", false),
        ("small32", nameof(UiStrings.Pixelate_Preset_Small32), "", false),
        ("colors16", nameof(UiStrings.Pixelate_Preset_Colors16), "", false),
        ("keepcolors", nameof(UiStrings.Pixelate_Preset_KeepColors), "", false),
        ("oklab", null, "OKLab", true),
        ("quick", nameof(UiStrings.OptimizePreset_BuiltInQuick), "", true),
        ("faithful", nameof(UiStrings.OptimizePreset_BuiltInFaithful), "", true),
        ("clean", nameof(UiStrings.OptimizePreset_BuiltInClean), "", true),
        ("shade", nameof(UiStrings.OptimizePreset_BuiltInShade), "", true),
    ];

    /// <summary>화면 언어의 기본 프리셋 이름(번역이 없으면 영어 — <see cref="UiStrings"/>의 대체 규칙).</summary>
    private static string BuiltInName(string id)
    {
        var entry = BuiltInIds.First(e => e.Id == id);
        return entry.Key is null ? entry.Fixed : UiStrings.GetResourceString(entry.Key) ?? entry.Fixed;
    }

    /// <summary>내장 언어(한국어·영어)와 지금 화면 언어에서 그 기본 프리셋이 가질 수 있는 이름들.</summary>
    private static IEnumerable<string> KnownNames(string id)
    {
        var entry = BuiltInIds.First(e => e.Id == id);
        if (entry.Key is null) return [entry.Fixed];
        return new[] { CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("en") }
            .Select(c => UiStrings.ResourceManager.GetString(entry.Key, c))
            .Append(BuiltInName(id))
            .OfType<string>();
    }

    /// <summary>
    /// id가 없는 예전 기본 최적화 프리셋을 이름으로 찾아 id를 붙이고(같은 id는 하나에만), id가 있는 프리셋의 이름을 지금 화면 언어로 바꾼다.
    /// </summary>
    public static void LocalizeBuiltIns(List<OptimizePreset> presets)
    {
        foreach (var (id, _, _, matchName) in BuiltInIds)
        {
            if (!matchName || presets.Any(p => p.BuiltIn == id)) continue;
            var names = KnownNames(id).ToList();
            if (presets.FirstOrDefault(p => p.BuiltIn is null && names.Contains(p.Name, StringComparer.OrdinalIgnoreCase)) is { } match)
                match.BuiltIn = id;
        }
        foreach (var preset in presets)
            if (preset.BuiltIn is { } id && BuiltInIds.Any(e => e.Id == id)) preset.Name = BuiltInName(id);
    }

    /// <summary>
    /// 기본 프리셋(처음 설치·'기본값으로 초기화' — 목록에서 지워도 되돌림): 앱에 들어 있는 <c>Assets/Pixelate/default-presets.json</c>(BuiltIn id·체크·칸별 최적화·예산·
    /// 점수 기준·단계 설정 JSON 객체)을 그 차례로 읽는다. 이름은 화면 언어로(<see cref="BuiltInName"/>). 최적화하는 칸이 없는 것이 설정 프리셋이고,
    /// 마지막 설정 프리셋까지가 목록 앞 묶음(<see cref="FrontCount"/> — '기본' 바로 뒤의 '같은 색상 계열'도 여기).
    /// </summary>
    public static List<OptimizePreset> BuiltIns()
    {
        using var stream = typeof(OptimizePreset).Assembly.GetManifestResourceStream("Chickxel.Pixelate.default-presets.json")
            ?? throw new InvalidOperationException("default-presets.json resource is missing");
        var entries = JsonNode.Parse(stream)!.AsArray();
        var presets = new List<OptimizePreset>();
        foreach (var entry in entries)
        {
            var obj = entry!.AsObject();
            // 단계 설정은 읽기 쉽게 객체로 두고, 프리셋에는 한 줄 JSON 문자열로(Serialize와 같은 모양).
            var settings = obj["Settings"] is JsonObject s ? PixelatePresets.ParseSettings(s.ToJsonString()) : null;
            obj.Remove("Settings");
            var preset = obj.Deserialize<OptimizePreset>()!;
            preset.Settings = Serialize(settings ?? DefaultSettings);
            preset.Name = BuiltInName(preset.BuiltIn!);
            presets.Add(preset);
        }
        return presets;
    }

    /// <summary><paramref name="builtIns"/>(<see cref="BuiltIns"/> 차례)에서 목록 앞에 둘 것의 수: 마지막 설정 프리셋(최적화하는 칸 없음)까지.</summary>
    public static int FrontCount(List<OptimizePreset> builtIns) => builtIns.FindLastIndex(p => p.Sections == 0) + 1;

    /// <summary>
    /// 기본 프리셋을 처음 값(체크 포함)으로 되돌리고 지운 것은 다시 넣는다(앞 묶음(<see cref="FrontCount"/>)은 앞, 나머지 최적화 프리셋은 뒤).
    /// 직접 만든 프리셋과 즐겨찾기 표시는 그대로 둔다.
    /// </summary>
    public static void RestoreBuiltIns(List<OptimizePreset> presets)
    {
        LocalizeBuiltIns(presets);
        var builtIns = BuiltIns();
        int front = FrontCount(builtIns), insertAt = 0;
        for (int i = 0; i < builtIns.Count; i++)
        {
            var builtIn = builtIns[i];
            int index = presets.FindIndex(p => p.BuiltIn == builtIn.BuiltIn);
            if (index < 0)
            {
                if (i < front) presets.Insert(insertAt++, builtIn);
                else presets.Add(builtIn);
            }
            else
            {
                builtIn.Favorite = presets[index].Favorite;
                presets[index] = builtIn;
                if (i < front) insertAt = Math.Max(insertAt, index + 1);
            }
        }
    }
}

/// <summary>
/// 정리할 그림: 픽셀, 이름(레이어·팔레트 이름에 씀), 파일 경로(파일에서 왔으면), 프레임 수.
/// <paramref name="Frames"/>가 2 이상이면 같은 크기 프레임을 가로 <paramref name="Columns"/> × 세로 <paramref name="Rows"/> 칸에 행 우선으로 한 칸씩 이어 붙인 그림이고
/// (<see cref="FromFrames"/>), 창은 프레임 나누기를 그 격자로 맞춘다.
/// </summary>
public sealed record PixelateInput(PixelImage Image, string Name, string? Path, int Frames = 1, int Columns = 1, int Rows = 1)
{
    /// <summary>프레임 격자의 가로·세로 칸 수 최대(프레임 나누기 칸 수의 최대와 같음).</summary>
    public const int MaxGridCells = 64;

    /// <summary>
    /// 같은 크기 프레임들(움직이는 그림·레이어의 프레임)을 가로세로 길이가 비슷한 격자로 이어 붙인다(행 우선, 프레임마다 한 칸). 한 장이면 그대로.
    /// 격자(칸 수 <see cref="MaxGridCells"/>, 크기 <see cref="PixelImage.MaxSize"/>)에 다 들어가지 않으면 앞쪽 프레임만 넣는다(<see cref="Frames"/> = 넣은 수).
    /// </summary>
    public static PixelateInput FromFrames(IReadOnlyList<PixelImage> frames, string name, string? path)
    {
        if (frames.Count == 1) return new PixelateInput(frames[0], name, path);
        int w = frames[0].Width, h = frames[0].Height;
        int maxCols = Math.Min(MaxGridCells, PixelImage.MaxSize / w), maxRows = Math.Min(MaxGridCells, PixelImage.MaxSize / h);
        int count = Math.Min(frames.Count, maxCols * maxRows);
        int cols = Math.Clamp((int)Math.Round(Math.Sqrt(count * (double)h / w)), 1, Math.Min(count, maxCols));
        int rows = (count + cols - 1) / cols;
        if (rows > maxRows)
        {
            // 세로가 넘치면 열을 늘린다(count ≤ maxCols × maxRows라 열은 넘치지 않음).
            cols = (count + maxRows - 1) / maxRows;
            rows = (count + cols - 1) / cols;
        }
        var sheet = new PixelImage(cols * w, rows * h);
        for (int i = 0; i < count; i++) sheet.Blit(frames[i], i % cols * w, i / cols * h);
        return new PixelateInput(sheet, name, path, count, cols, rows);
    }
}

/// <summary>적용: 고른 결과와 넣는 방법·AI 다듬기 설정.</summary>
public sealed record PixelateOutcome(
    PixelateInput Input,
    PixelateResult Result,
    bool NewDocument,
    bool GrowCanvas,
    int FrameDurationMs,
    bool SavePalette,
    bool AiTouchUp,
    string AiPrompt,
    string AiProvider,
    bool AddReference);

/// <summary>
/// AI 그림 픽셀로 정리: 왼쪽은 프리셋 줄과 단계별 설정(배경 → 프레임 → 격자 → 크기 → 칸 색 → 팔레트 → 정리 → 프레임 맞추기 — '정리하기'를 눌러야 돌림,
/// 기본은 얇은 막대로 접혀 있고 눌러 펼침), 오른쪽은 원본(확대·이동, 찾은 격자·배경 지운 모습), 고른 후보의 큰 미리보기(프레임 재생 + 같은 프레임 원본), 프리셋 후보 줄.
/// 원본을 넣으면 체크한 프리셋을 설정 그대로 한 번씩 돌려 프리셋마다 칸 하나를 보이고(<see cref="StartLineup"/>), 정리하기·자동 최적화가 칸을 바꾸거나 더한다.
/// 창은 모달이 아니다(채팅에 후보 평가를 부탁하며 열어 둘 수 있음).
/// 원본 없이 열 수 있고(AI 메뉴), 창에 그림 파일 끌어 놓기·Ctrl+V 붙여 넣기·파일 찾기로 원본을 넣거나 바꾼다(<see cref="SetSource"/>).
/// </summary>
public sealed partial class PixelateDialog : DialogBase
{
    /// <summary>원본으로 넣을 수 있는 파일: 그림(움직이는 것 포함), 영상(ffmpeg로 프레임을 뽑음), 3D 모델(각도·프레임을 정해 그림) — 주 창 열기와 같은 길.</summary>
    private static readonly string[] SourceExtensions = [.. MediaFormats.ImageExtensions, .. MediaFormats.VideoExtensions, .. MediaFormats.ModelExtensions];

    private readonly AppSettings _settings;
    private readonly PixelateOptions _opt;
    /// <summary>원본(null = 아직 없음 — 빈 화면에서 끌어 놓기·붙여 넣기·파일 찾기를 기다림).</summary>
    private PixelateInput? _input;
    private bool _canInsertLayer;
    /// <summary>
    /// 정말 닫는 중(<see cref="CloseForGood"/>·주 창 닫기·앱 끝내기). 아니면 닫기(적용·취소·창 닫기 단추·Esc)는 창을 숨기기만 해 원본·후보·고른 칸·
    /// 돌던 최적화가 그대로 남고, 원본 없이 다시 열면(<see cref="Reopen"/>) 이어진다.
    /// </summary>
    private bool _closeForGood;
    /// <summary>처음 띄웠는지(다시 띄울 때 처음 후보 줄을 다시 돌리지 않게).</summary>
    private bool _openedOnce;
    private readonly Action<PixelateOutcome> _apply;
    /// <summary>"새 탭에 추가": 고른 결과 크기의 새 문서를 새 탭에(넣기 설정과 관계없이) 만들고 닫는다.</summary>
    private readonly Button _newTab;
    /// <summary>"이미지 크기만큼 늘리기": 적용할 때 지금 캔버스를 결과 그림 크기까지 늘린다(새 탭은 늘 결과 크기).</summary>
    private readonly CheckBox _growCanvas;
    /// <summary>"프리셋 정리": 넣은 원본은 두고 후보 줄을 처음 열었을 때처럼 되돌린다(<see cref="ResetCandidates"/>).</summary>
    private readonly Button _resetCandidates;
    private readonly Action<string, string, IReadOnlyList<PixelImage>> _askAi;
    /// <summary>파일 찾기의 처음 폴더(주 창 파일 브라우저의 폴더, 없으면 마지막 폴더).</summary>
    private readonly Func<string?> _browseFolder;
    /// <summary>그림 파일을 원본으로 풀기(주 창의 캔버스 끌어 놓기와 같은 길 — 움직이는 그림은 프레임마다 한 칸, 못 읽으면 알리고 null). 인자 = 알림 창 주인, 경로.</summary>
    private readonly Func<Visual, string, PixelateInput?> _loadSource;
    /// <summary>클립보드 그림 읽기(주 창의 붙여넣기와 같은 길 — PNG·비트맵, 없으면 앱 안 클립보드).</summary>
    private readonly Func<PixelImage?> _readClipboardImage;
    /// <summary>그림 복사(주 창의 복사와 같은 길 — 앱 안 클립보드와 시스템 클립보드에 PNG로).</summary>
    private readonly Action<PixelImage> _copyImage;
    /// <summary>여러 프레임을 이은 원본이면 기억한 프레임 나누기 설정(닫거나 원본을 바꿀 때 되돌림).</summary>
    private FrameSettings? _restoreFrames;
    private readonly List<(string Name, IReadOnlyList<Color32> Colors)> _palettes;
    private readonly DispatcherTimer _play = new();
    private CancellationTokenSource? _cts;
    private int _generation;
    private bool _loading;
    private PixelateSource? _prepared;
    /// <summary>
    /// 지금 원본으로 준비한 결과들(배경 지우기·프레임 나누기 설정마다 하나, <see cref="SourceFor"/>): 후보 준비·최적화·색 판정이 같은 설정이면 다시 쓰고,
    /// 큰 미리보기의 원본 쪽은 고른 후보의 설정과 맞는 것을 보인다. 작업 스레드도 더하므로 잠가서 쓴다. 원본을 바꾸면 비운다.
    /// 가장 오래 안 쓴 것이 앞(<see cref="MaxSources"/>개 넘으면 앞에서 버림 — 버린 설정은 다시 준비).
    /// </summary>
    private readonly List<PixelateSource> _sources = [];
    /// <summary>준비 결과를 기억해 둘 수(원본 크기 배열 여러 벌씩이라 많이 두지 않음).</summary>
    private const int MaxSources = 8;
    /// <summary>준비 중인 일(<see cref="PixelateSource.KeyFor"/>마다 하나 — 같은 설정을 동시에 찾으면 먼저 시작한 준비를 기다림). <see cref="_sources"/>로 잠근다.</summary>
    private readonly Dictionary<(PixelImage Image, BackgroundSettings Background, FrameSettings Frames), Lazy<PixelateSource>> _preparing = [];
    /// <summary>큰 미리보기의 원본 쪽을 위해 준비 중인 배경·나누기 설정(같은 설정을 겹쳐 준비하지 않게), 없으면 null.</summary>
    private (BackgroundSettings Background, FrameSettings Frames)? _previewSourcePending;
    /// <summary>현재 원본에 마지막으로 적용한 나누기(슬롯은 원본 px). 화면의 나누기 입력과 별개이며 원본 교체·'프레임 나누기 적용'에서만 새로 만든다.</summary>
    private FrameSettings? _appliedFrames;
    /// <summary>화면 설정에 남길 직접 편집한 슬롯(null = 프레임 나누기 입력값만 저장).</summary>
    private IReadOnlyList<FrameSlot>? _manualRegions;
    private readonly List<PixelateCandidate> _candidates = new();
    private PixelateCandidate? _selected;
    private bool _userPicked;
    /// <summary>
    /// 누른 '돌리지 않음' 칸의 프리셋 이름(그 프리셋을 왼쪽에 불러온 채 칸만 고른 상태 — 결과가 없어 미리보기는 그대로). 후보 칸을 고르면 null.
    /// </summary>
    private string? _idlePicked;

    // 미리보기
    private readonly ZoomImageView _sourceView;
    private readonly FramePreview _preview;
    /// <summary>크게 보기 겹판(<see cref="OpenZoom"/>).</summary>
    private readonly ZoomOverlay _zoom;
    private readonly WrapPanel _tiles;
    private readonly TextBlock _status, _selectedInfo, _breakdown, _largeWarning;
    /// <summary>원본 아래 막대의 격자 보기 토글.</summary>
    private readonly ToggleButton _showGrid;
    /// <summary>
    /// 간편 설정의 배경 지우기(1단계 배경 방식과 같은 설정 — 끄면 '지우지 않음', 켜면 마지막으로 쓴 지우는 방식, 켜져 있으면 원본 보기에 배경을 지운 모습)를
    /// 다시 켤 때 돌아갈 방식(마지막으로 쓴, 지우지 않음이 아닌 방식). 1단계 칸(불러오기 포함)이 바뀌면 <see cref="SyncBarBackground"/>가 맞춘다.
    /// </summary>
    private BackgroundMode _barBgMode = BackgroundMode.Auto;
    /// <summary>
    /// 원본 아래 막대의 원본 외곽선: 보기·붓 켜기(<see cref="ZoomImageView.OutlineMode"/>), 붓 반지름(원본 px, <see cref="PixelateOptions.OutlineBrush"/>),
    /// 고친 것 모두 지우기(고친 것이 있을 때만). 시험 기능이라 <see cref="OutlineEditing"/>가 false인 동안 막대에 보이지 않는다(켤 수 없으니 고친 것도 생기지 않음).
    /// </summary>
    private const bool OutlineEditing = false;
    private readonly ToggleButton _outlineEdit;
    private readonly NumericUpDown _outlineBrush;
    private readonly Button _outlineReset;
    /// <summary>
    /// 지금 원본에서 붓으로 고친 외곽선(원본 px, null = 없음). 준비한 모든 <see cref="PixelateSource"/>에 붙이고(<see cref="SourceFor"/>·<see cref="ApplyOutlineEdits"/>),
    /// 원본을 바꾸면 비운다. 작업 스레드는 참조만 읽는다.
    /// </summary>
    private volatile OutlineEdits? _outlineEdits;
    /// <summary>원본 보기의 외곽선을 뒤에서 구하는 차례(늦게 끝난 옛 계산은 버림).</summary>
    private int _outlineGen;
    /// <summary>
    /// 설정 칸 '간편 설정'(0번 다음)의 결과 크기: 자동(= 4단계 방식이 고정 크기가 아님) · 가로 × 세로(사슬 = 비율 유지).
    /// 4단계 칸과 같은 설정을 함께 쓴다 — 간편 설정을 바꾸면 4단계 칸에 적고, 4단계 칸(불러오기 포함)이 바뀌면 <see cref="SyncQuickSettings"/>가 간편 설정을 맞춘다.
    /// </summary>
    private readonly CheckBox _quickAuto;
    private readonly SizeField _quickSize;
    /// <summary>간편 설정의 '모든 프레임이 한 팔레트' — 6단계 <see cref="_palShared"/>와 같은 설정.</summary>
    private readonly CheckBox _quickShared;
    /// <summary>간편 설정의 배경 지우기(원본 아래 막대의 배경 지우기 단추와 같은 값).</summary>
    private readonly CheckBox _quickBg;
    /// <summary>간편 설정의 목표 색 수·자동·강제 — 0. 최적화 기준 <see cref="_crTargetColors"/>·<see cref="_crTargetAuto"/>·<see cref="_crTargetStrict"/>와 같은 설정.</summary>
    private readonly NumericUpDown _quickTargetColors;
    private readonly CheckBox _quickTargetAuto, _quickTargetStrict;
    /// <summary>간편 설정의 뽑아서 찾을 프레임(0. 최적화 기준의 <see cref="_crSampleFrames"/>와 같은 값).</summary>
    private readonly NumericUpDown _quickSampleFrames;
    /// <summary>원본 아래 막대·간편 설정을 설정에 맞추는 중(그쪽 이벤트 무시).</summary>
    private bool _barSyncing;
    /// <summary>자동을 다시 켤 때 돌아갈 방식(마지막으로 쓴, 고정 크기가 아닌 방식).</summary>
    private OutputSizeMode _quickAutoMode = OutputSizeMode.FromScale;
    private readonly NumericUpDown _fps;
    /// <summary>프레임 띠(큰 미리보기·크게 보기 — 썸네일 <see cref="_thumbs"/>를 함께 씀).</summary>
    private readonly FrameStrip _strip, _zoomStrip;
    /// <summary>크게 보기의 프레임 띠 스크롤(프레임이 하나면 숨김).</summary>
    private readonly ScrollViewer _zoomStripScroll;
    private List<WriteableBitmap> _thumbs = [];
    private readonly Button _playButton;
    /// <summary>색 칸 묶음(큰 미리보기·크게 보기 — 같은 뺀 색·고정 색으로 함께 채움, <see cref="ShowColors"/>).</summary>
    private readonly ColorsBlock _colors, _zoomColors;
    /// <summary>크게 보기의 색 판정 줄(<see cref="ShowTrace"/>)과 그 계산 취소, 판정에 쓴 준비 결과(같은 설정이면 다시 씀).</summary>
    private readonly PixelTraceRow _trace = new();
    private CancellationTokenSource? _traceCts;
    /// <summary>
    /// 뺀 색(<see cref="PaletteSettings.ExcludedColors"/> — 왼쪽 칸에 없는 설정이라 불러오기·읽기로 함께 다닌다). 지금 결과의 뒤처리라 바꿔도 다시 돌리지 않고
    /// 후보마다 다시 뺀다(<see cref="ApplyPaletteEdits"/>).
    /// </summary>
    private IReadOnlyList<string> _excluded = [];
    /// <summary>고정 색(<see cref="PaletteSettings.PinnedColors"/> — 원본 칸에서 집음). 뺀 색처럼 지금 결과의 뒤처리라 바꿔도 다시 돌리지 않는다(<see cref="ApplyPaletteEdits"/>).</summary>
    private IReadOnlyList<string> _pinned = [];
    /// <summary>원본에서 색 추가(스포이드) 중: 원본 보기들에서 칸을 누르면 그 칸 색을 고정 색으로(<see cref="PickCell"/>).</summary>
    private bool _picking;
    /// <summary>재생을 사용자가 멈췄는지(후보를 바꿔도 멈춘 채).</summary>
    private bool _paused;

    // 프리셋(설정 칸 맨 위에 고정)
    private readonly ComboBox _preset;
    private readonly Button _presetSave, _presetSettings, _runButton;
    /// <summary>지금 고른 프리셋(목록의 것 또는 아직 저장하지 않은 새 프리셋 <see cref="_draft"/>) — null = 고르지 않음(왼쪽 값은 어느 프리셋도 아님).</summary>
    private OptimizePreset? _current;
    /// <summary>'새 프리셋'으로 만든, 아직 목록에 없는 프리셋(저장을 누르면 목록에 들어감).</summary>
    private OptimizePreset? _draft;
    /// <summary>칸 머리의 '최적화' 켜기(<see cref="OptimizeSection"/>마다).</summary>
    private readonly Dictionary<OptimizeSection, CheckBox> _sectionToggles = new();
    // 0. 최적화 기준
    private readonly NumericUpDown _crTrials, _crSeconds, _crSampleFrames, _crLightWeight, _crChromaWeight, _crHueWeight, _crTargetColors;
    /// <summary>목표 색 수 '자동'(팔레트 크기를 따름)·'강제'(목표보다 적어도 감점).</summary>
    private readonly CheckBox _crTargetAuto, _crTargetStrict;
    /// <summary>'원본과 닮음' 판정(<see cref="FidelityJudge"/>): 칸끼리·주변과 섞어 보기, 칸 대표 색, 묶음 범위, 가운데 가중.</summary>
    private readonly ComboBox _crFidelity, _crCellRef;
    private readonly NumericUpDown _crGroupRadius;
    private readonly CheckBox _crCenter;
    private readonly ComboBox _crDistance;
    private readonly NumericUpDown[] _crWeights;

    // 1. 배경
    private readonly ComboBox _bgMode;
    private readonly Button _bgColor;
    private Color32 _bgColorValue = Color32.Black;
    private readonly NumericUpDown _bgTol, _bgAlpha, _bgSpecks;
    private readonly CheckBox _bgAutoTol, _bgConnected, _bgKeepAlpha, _bgSticker, _bgKeep;
    private readonly TextBlock _bgInfo;
    // 2. 프레임
    private readonly ComboBox _frMode, _frAlign;
    private readonly NumericUpDown _frCols, _frRows, _frMerge, _frMergeDist;
    private readonly CheckBox _frCommon;
    private readonly TextBlock _frInfo;
    private readonly Button _frApply;
    // 3. 격자
    private readonly ComboBox _grMode;
    private readonly NumericUpDown _grScale, _grOffX, _grOffY, _grJitter, _grAdjust;
    private readonly CheckBox _grLocal;
    /// <summary>칸 경계 지역 보정: 최대 이동(칸 %)·띠 너비(칸)·최소 평균 칸 크기(px).</summary>
    private readonly NumericUpDown _grLocalShift, _grLocalBand, _grLocalMinCell;
    private readonly ComboBox _grSource;
    /// <summary>간편 설정의 줄별 칸 맞추기(<see cref="OptimizePreset.LockGrid"/>)와 격자 칸의 먼저 최적화(<see cref="OptimizePreset.GridFirst"/>).</summary>
    private readonly CheckBox _grLock, _grFirst;
    private readonly Button _grPreview;
    private readonly TextBlock _grInfo;
    private GridFit? _detected;
    // 4. 크기
    private readonly ComboBox _szMode;
    private readonly NumericUpDown _szPad, _szFactor;
    /// <summary>4단계 고정 크기(가로 × 세로, 사슬 = 비율 유지 — 지금 결과(없으면 원본) 비율대로 따라 바꾸고 그림도 비율을 지켜 맞춤).</summary>
    private readonly SizeField _szSize;
    /// <summary>4단계의 "자동" — 원본 아래 막대의 "자동"(<see cref="_barAuto"/>)과 같은 값(한쪽을 바꾸면 다른 쪽도).</summary>
    private readonly CheckBox _szAuto;
    private readonly TextBlock _szInfo;
    // 5. 칸 색
    private readonly ComboBox _dsMode;
    private readonly NumericUpDown _dsBorder, _dsAlpha, _dsSnap;
    // 6. 팔레트
    private readonly ComboBox _palMethod, _palWhich, _palDither, _palSource, _palDistance;
    private readonly NumericUpDown _palColors, _palDark, _palEdge, _palHueWeight, _palHueChroma, _palHueMin, _palHueArea, _palOkL, _palOkC, _palOkH, _palRadius;
    private readonly CheckBox _palAuto, _palShared, _palSnap, _palDistinct, _palShade;
    /// <summary>팔레트 '방식'·'디더링' 옆 '최적화 제외': 켜면 최적화가 그 값을 바꾸지 않는다(<see cref="OptimizePreset.KeepPaletteMethod"/>·<see cref="OptimizePreset.KeepDither"/> — 프리셋에 저장).</summary>
    private readonly CheckBox _palMethodKeep, _palDitherKeep;
    private readonly TextBlock _palInfo;
    // 7. 정리
    private readonly CheckBox _clOrphans, _clHoles, _clJaggies, _clVecClean, _clSourceOutline;
    private readonly ComboBox _clFit;
    private readonly NumericUpDown _clContrast, _clVecTol, _clVecBlob, _clVecCorner;
    private readonly ComboBox _clOutline;
    // 8. 프레임 맞추기
    private readonly CheckBox _coTemporal;
    private readonly NumericUpDown _coContrast;
    // 넣기·AI
    private readonly RadioButton _outLayer, _outDoc;
    private readonly NumericUpDown _outDuration;
    private readonly CheckBox _outPalette;
    private readonly CheckBox _aiTouch, _aiReference;
    private readonly ComboBox _aiProvider;
    private readonly TextBox _aiPrompt;
    private readonly NumericUpDown _aiRankCount;
    // 자동 최적화
    /// <summary>자동 최적화 설정 창(돌릴 프리셋 체크 목록, '불러오면 자동 최적화', 시도 기록 — 열려 있을 때만).</summary>
    private Window? _optSettingsWindow;
    /// <summary>설정 창의 프리셋 체크 목록(창이 열려 있을 때만 — 고른 줄의 시도 기록을 보임).</summary>
    private ListBox? _optPresetList;
    /// <summary>설정 창의 '초기화' 단추(창이 열려 있을 때만 — 도는 동안 끔).</summary>
    private Button? _optResetButton;
    /// <summary>설정 창의 프리셋 단추(이름 바꾸기·복사·지우기)를 고른 줄·최적화 상태에 맞춤(창이 열려 있을 때만).</summary>
    private Action? _optPresetButtonsUpdate;
    /// <summary>"자동 최적화"(누르면 체크한 프리셋을 모두 차례로 돌림) ↔ 도는 동안 "취소".</summary>
    private readonly Button _optRun;
    /// <summary>최적화 전 설정으로 되돌리기(한 번 돌린 뒤 그래프 옆).</summary>
    private readonly Button _optRevert;
    /// <summary>고른 후보가 시간·시도 예산에서 멈췄을 때 그래프 오른쪽에서 그 후보의 1위로 새 예산을 시작한다.</summary>
    private readonly Button _optContinue;
    /// <summary>그래프 옆 한 줄: 도는 동안 진행(프리셋 이름·k/n·돌림 번호), 끝나면 "프리셋 k/n개 · t초"(풍선에 프리셋마다 결과 한 줄).</summary>
    private readonly TextBlock _optText;
    /// <summary>지금 도는 프리셋의 시도마다 최고 점수(프리셋이 바뀌면 새로).</summary>
    private readonly OptimizeGraph _optGraph;
    /// <summary>설정 창에서 고른 프리셋의 마지막 시도 기록 표.</summary>
    private readonly Grid _optTable;
    private CancellationTokenSource? _optCts;
    private int _optGeneration;
    /// <summary>지금 도는 프리셋의 끝난 시도 수(진행 알림은 순서가 섞일 수 있어 가장 큰 값).</summary>
    private int _optDone;
    /// <summary>지금 도는 프리셋: 이름, 번호(1부터), 돌리는 프리셋 수.</summary>
    private (string Name, int Index, int Count) _optRunning;
    /// <summary>마지막 최적화에서 프리셋마다 결과와 그때 바꿔 본 항목(시도 기록 표).</summary>
    private readonly Dictionary<OptimizePreset, (PixelateOptimizeResult Result, OptimizeParam Params)> _optResults = new(ReferenceEqualityComparer.Instance);
    /// <summary>'불러오면 자동 최적화'(<see cref="PixelateOptions.AutoOptimizeOnLoad"/> — 설정 창에 올림).</summary>
    private readonly CheckBox _optAuto;
    /// <summary>원본을 넣었으면 준비가 끝난 뒤 처음 후보 줄 대신 자동 최적화를 돌릴 차례(<see cref="StartLineup"/>에서 한 번만).</summary>
    private bool _autoOptimizePending;
    /// <summary>최적화 전 설정(되돌리기).</summary>
    private PixelateSettings? _optRevertTo;
    /// <summary>최적화가 값을 써 넣은 프리셋의 최적화 전 설정 JSON(되돌리기에서 프리셋도 되돌림).</summary>
    private readonly Dictionary<OptimizePreset, string?> _optPresetBackup = new(ReferenceEqualityComparer.Instance);
    /// <summary>지금 도는 프리셋의 결과를 써 넣을 목록의 프리셋(저장한 그대로 돌린 프리셋, 없으면 null)과 그동안 써 넣은 최고 점수.</summary>
    private OptimizePreset? _optRunningTarget;
    private double _optLiveBest = double.NegativeInfinity;
    /// <summary>지금 진행 알림이 칸 맞추기 먼저의 격자 단계(칸 나누기 점수)인지 — 단계가 바뀌면 점수 기준이 달라 그래프·실시간 1위를 새로 시작한다.</summary>
    private bool _optGridStage;
    /// <summary>왼쪽 값을 마지막으로 불러오거나(프리셋·후보 고르기) 정리하기로 돌린 뒤 손으로 고쳤는지(후보를 고를 때 저장할지 묻고, 최적화가 끝나도 덮지 않음).</summary>
    private bool _panelEdited;
    /// <summary>
    /// 손으로 고친 값이 아직 결과에 없음(고친 뒤 정리하기·최적화·격자 미리보기를 돌리지 않았고 후보·프리셋도 다시 불러오지 않음) — 정리하기 단추를 반짝인다
    /// (<see cref="SetRunPending"/>, 누를 수 있을 때만). <see cref="_runPulse"/>는 반짝임을 멈출 토큰(null = 멈춤).
    /// </summary>
    private bool _runPending;
    private CancellationTokenSource? _runPulse;
    /// <summary>
    /// 프리셋을 돌려 넣은 후보와 그 돌림(칸 제목 = 프리셋 이름, 저장하지 않고 고친 값이면 "이름(변경)", 아래에 "최적화(점수)"·"시간초과(점수)" 같은 표시,
    /// 고르면 그 프리셋·값을 왼쪽에 불러옴, 우클릭 = 이 설정만 다시 돌리기).
    /// </summary>
    private readonly Dictionary<PixelateCandidate, OptimizedTile> _optimized = new(ReferenceEqualityComparer.Instance);
    /// <summary>모든 프리셋을 돌리는 동안 아직 끝나지 않은 프리셋 이름(첫 번째 = 도는 중). 후보 줄에 순위 대신 프리셋 칸으로 보인다. 돌지 않으면 null.</summary>
    private List<string>? _optPending;
    /// <summary>돌림마다 따로 멈추는 토큰(프리셋 순서, 모두 <see cref="_optCts"/>에 이어짐)과 지금 도는 돌림 번호(0부터). 돌지 않으면 null.</summary>
    private List<CancellationTokenSource>? _optRunCts;
    private int _optRunIndex;
    /// <summary>모든 프리셋을 돌리기 전의 후보 칸과 그 돌림(결과 없이 끝나면 되돌림).</summary>
    private List<(PixelateCandidate Candidate, OptimizedTile Tile)>? _optRankBackup;
    /// <summary>도는 프리셋 칸의 "최적화 중(점수)" 글(진행마다 바꿈).</summary>
    private TextBlock? _optRunningMarker;
    /// <summary>하나만 돌리는데(정리하기·다시 돌리기) 같은 이름 칸이 없을 때 맨 앞에 미리 만드는 빈 칸의 이름(끝나면 그 자리에 결과). 없으면 null.</summary>
    private string? _singlePending;
    /// <summary>지금 도는 칸 이름(그 칸 테두리를 노란 선이 돎). 돌지 않으면 null.</summary>
    private string? _runningName;
    /// <summary>이어 돌리는 동안 이름 대신 정확히 표시할 후보 칸.</summary>
    private OptimizedTile? _runningTile;
    /// <summary>도는 칸 테두리의 노란 선 시계와 한 바퀴 시간(초).</summary>
    private readonly DispatcherTimer _spin = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _spinClock = new();
    private const double SpinPeriod = 2.0;
    /// <summary>도는 칸에 보일 지금까지의 1위 후보(돌기 전·프리셋이 바뀌면 null), 아직 그리지 않았는지, 마지막으로 그린 뒤 시간(0.2초에 한 번까지).</summary>
    private PixelateCandidate? _livePreview;
    private bool _livePreviewDirty;
    private readonly Stopwatch _livePreviewClock = Stopwatch.StartNew();
    private const double LivePreviewSeconds = 0.2;
    /// <summary>지금 도는 프리셋을 시작한 뒤 흐른 시간(크게 보기의 최적화 정보).</summary>
    private readonly Stopwatch _optPresetClock = new();
    /// <summary>
    /// 도는 칸을 눌러 그 칸의 지금까지 1위 결과를 위 미리보기에 보는 중인지(<see cref="WatchLive"/> — 1위가 바뀌면 따라 바뀌고, 색 빼기·고정 색은 막음),
    /// 그리고 보기 전에 고른 후보(결과 없이 끝나면 되돌림).
    /// </summary>
    private bool _watchingLive;
    private PixelateCandidate? _beforeLive;

    // 원본 넣기·설정 칸 접기
    /// <summary>원본이 없을 때 가운데 안내(끌어 놓기·붙여 넣기·파일 찾기).</summary>
    private readonly Control _emptyState;
    private readonly Button _replaceSource;
    /// <summary>왼쪽 설정 칸(펼친 너비 <see cref="SettingsWidth"/> + 접기 막대 <see cref="SettingsBarWidth"/>).</summary>
    private readonly ColumnDefinition _settingsColumn;
    private readonly Control _settingsHost;
    private readonly Button _settingsToggle;
    private readonly IconView _settingsChevron;
    private readonly DispatcherTimer _settingsAnim = new() { Interval = TimeSpan.FromMilliseconds(15) };
    private readonly Stopwatch _settingsClock = new();
    private double _settingsFrom, _settingsTo;
    private bool _settingsExpanded;
    private const double SettingsWidth = 380, SettingsBarWidth = 24, SettingsAnimMs = 200;

    /// <param name="input">원본(null = 빈 창 — 끌어 놓기·붙여 넣기·파일 찾기로 넣음).</param>
    /// <param name="browseFolder">파일 찾기의 처음 폴더.</param>
    /// <param name="loadSource">그림 파일을 원본으로 풀기(못 읽으면 알리고 null).</param>
    /// <param name="readClipboardImage">클립보드 그림(없으면 null).</param>
    public PixelateDialog(AppSettings settings, PixelateInput? input, IEnumerable<NamedPalette> palettes, bool canInsertLayer,
        Action<PixelateOutcome> apply, Action<string, string, IReadOnlyList<PixelImage>> askAi,
        Func<string?> browseFolder, Func<Visual, string, PixelateInput?> loadSource, Func<PixelImage?> readClipboardImage, Action<PixelImage> copyImage)
        : base(TitleFor(input), UiStrings.Pixelate_Apply)
    {
        _settings = settings;
        _opt = settings.Pixelate ??= new PixelateOptions();
        _opt.Migrate(settings);
        _input = input;
        _canInsertLayer = canInsertLayer;
        _apply = apply;
        _askAi = askAi;
        _browseFolder = browseFolder;
        _loadSource = loadSource;
        _readClipboardImage = readClipboardImage;
        _copyImage = copyImage;
        _palettes = BuildPalettes(palettes);

        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = Math.Max(900, _opt.Width);
        Height = Math.Max(600, _opt.Height);
        MinWidth = 900;
        MinHeight = 600;
        ShowInTaskbar = true;
        this.HelpAt("pixelate-open");

        // 기억한 마지막 설정은 다른 그림에 쓰므로 그림마다 다른 격자 값은 뺀다.
        var initial = (PixelatePresets.ParseSettings(settings.PixelateSettings) is { } last ? OptimizePreset.WithoutImageGrid(last) : null) ?? OptimizePreset.DefaultSettings;
        if (input is { Frames: > 1 })
        {
            // 여러 프레임을 이은 그림: 칸마다 한 프레임(기억한 나누기 설정은 닫을 때 되돌림).
            _restoreFrames = initial.Frames;
            initial = initial with { Frames = SourceGrid(initial.Frames, input) };
        }

        // ── 프리셋(설정 칸 맨 위에 고정): 고르기 · 저장(파랑 = 저장 안 된 변경, 저장한 그대로면 꺼짐) · 프리셋 설정(이름 바꾸기·복사·지우기가 든 자동 최적화 설정 창) · 정리하기(초록, 아이콘만)
        _preset = Ui.Combo(160);
        _preset.SelectionChanged += (_, _) => OnPresetChosen();
        _presetSave = Ui.IconButton(VectorIcon.Save, UiStrings.Pixelate_Preset_Save, (_, _) => SavePreset());
        ToolTip.SetShowOnDisabled(_presetSave, true);
        Ui.KeepFillOnHover(_presetSave, DirtyClass);
        _presetSettings = Ui.IconButton(VectorIcon.Settings, UiStrings.Pixelate_Preset_Settings, (_, _) => OpenOptimizeSettings());
        _runButton = Ui.IconButton(VectorIcon.Play, UiStrings.Pixelate_Run, (_, _) => RunCurrent());
        AutomationProperties.SetName(_runButton, UiStrings.Pixelate_Run);
        _runButton.Background = AppTheme.SavedBrush;
        _runButton.Foreground = Brushes.White;
        Ui.KeepFillOnHover(_runButton);
        ToolTip.SetShowOnDisabled(_runButton, true);
        // 대상 도움말(F1): 프리셋 줄 단추마다 "프리셋 줄" 표의 그 줄.
        _preset.HelpAt("pixelate-presets", anchor: "Preset list");
        _presetSave.HelpAt("pixelate-presets", anchor: "Save");
        _presetSettings.HelpAt("pixelate-presets", anchor: "Preset settings");
        _runButton.HelpAt("pixelate-presets", anchor: "Clean up");

        // ── 0. 최적화 기준(프리셋에 함께 저장): 예산·점수용 색 거리·점수 항목별 비중
        // 0 = 그 예산 제한 없음: 상자에 ∞로 보인다(∞를 입력해도 됨).
        _crTrials = Ui.Num(OptimizePreset.MinBudget, OptimizePreset.MaxTrials, OptimizePreset.DefaultTrials, 64, 0, 10).ZeroIsUnlimited(0, 100, 200, 500, 1000, 2000, 5000, 10000).Tip(UiStrings.Pixelate_Opt_UnlimitedTip);
        _crSeconds = Ui.Num(OptimizePreset.MinBudget, OptimizePreset.MaxSeconds, OptimizePreset.DefaultSeconds, 64, 0, 5).ZeroIsUnlimited(0, 15, 30, 60, 120, 300, 600).Tip(UiStrings.Pixelate_Opt_UnlimitedTip);
        _crSampleFrames = Ui.Num(0, OptimizePreset.MaxSampleFrames, OptimizePreset.DefaultSampleFrames, 64).Presets(0, 3, 5, 8, 12, 16).Tip(UiStrings.Pixelate_Opt_SampleFramesTip);
        _crDistance = Ui.Combo(170, UiStrings.Pixelate_Pal_Distance_OkLab, UiStrings.Pixelate_Pal_Distance_Ciede2000, UiStrings.Pixelate_Pal_Distance_OkLchHue);
        // OKLCh 색상 가중일 때 밝기·채도·색상 차마다 가중치(나머지 거리 방식에서는 흐리게).
        NumericUpDown LchWeight(decimal value, string tip) => Ui.Num((decimal)PixelateRanges.HueWeight.Min, (decimal)PixelateRanges.HueWeight.Max, value, 64, 2, 0.25m).Tip(tip);
        _crLightWeight = LchWeight(1, UiStrings.Pixelate_Opt_ScoreLightWeightTip);
        _crChromaWeight = LchWeight(1, UiStrings.Pixelate_Opt_ScoreChromaWeightTip);
        _crHueWeight = LchWeight(2, UiStrings.Pixelate_Opt_ScoreHueWeightTip);
        _crTargetColors = Ui.Num(2, 256, 16, 64, 0, 1).Presets(4, 8, 12, 16, 24, 32, 48, 64).Tip(UiStrings.Pixelate_Opt_TargetColorsTip);
        _crTargetAuto = Ui.Check(UiStrings.Pixelate_Auto, true).Tip(UiStrings.Pixelate_Opt_TargetColorsAutoTip);
        _crTargetStrict = Ui.Check(UiStrings.Pixelate_Opt_TargetStrict).Tip(UiStrings.Pixelate_Opt_TargetStrictTip);
        _crFidelity = Ui.Combo(150, UiStrings.Pixelate_Opt_Fidelity_Cell, UiStrings.Pixelate_Opt_Fidelity_Blended).Tip(UiStrings.Pixelate_Opt_FidelityModeTip);
        _crCellRef = Ui.Combo(140, UiStrings.Pixelate_Opt_CellRef_Dominant, UiStrings.Pixelate_Opt_CellRef_Mean).Tip(UiStrings.Pixelate_Opt_CellReferenceTip);
        _crGroupRadius = Ui.Num((decimal)PixelateRanges.FidelityGroupRadius.Min, (decimal)PixelateRanges.FidelityGroupRadius.Max, 0.06m, 64, 2, 0.01m)
            .Tip(UiStrings.Pixelate_Opt_GroupRadiusTip);
        _crCenter = Ui.Check(UiStrings.Pixelate_Opt_CenterWeighted, true).Tip(UiStrings.Pixelate_Opt_CenterWeightedTip);
        _crWeights = [.. WeightFields.Select(f => Ui.Num(0, 10, 1, 64, 1, 0.5m).Tip(f.Tip()))];
        var weightGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto"),
            RowDefinitions = new RowDefinitions(string.Join(",", Enumerable.Repeat("Auto", (WeightFields.Length + 1) / 2))),
            Margin = new Thickness(2),
        };
        for (int i = 0; i < _crWeights.Length; i++)
        {
            var label = Ui.Label(WeightFields[i].Label());
            Grid.SetRow(label, i / 2);
            Grid.SetColumn(label, i % 2 * 2);
            Grid.SetRow(_crWeights[i], i / 2);
            Grid.SetColumn(_crWeights[i], i % 2 * 2 + 1);
            weightGrid.Children.Add(label);
            weightGrid.Children.Add(_crWeights[i]);
            // 대상 도움말(F1): 이름+비중 칸 한 묶음 → 점수 항목 표의 그 항목 줄(칸 글이 앱 문구).
            HelpTargets.HelpGroup("pixelate-score", WeightFields[i].Label(), label, _crWeights[i]);
        }
        var crNote = new TextBlock { Text = UiStrings.Pixelate_Opt_Note, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, Margin = new Thickness(3, 0), TextWrapping = TextWrapping.Wrap };
        var trialsLabel = Ui.Label(UiStrings.Pixelate_Opt_Trials);
        var secondsLabel = Ui.Label(UiStrings.Pixelate_Opt_Seconds);
        var targetLabel = Ui.Label(UiStrings.Pixelate_Opt_TargetColors);
        var fidelityLabel = Ui.Label(UiStrings.Pixelate_Opt_FidelityMode);
        var cellRefLabel = Ui.Label(UiStrings.Pixelate_Opt_CellReference);
        var groupRadiusLabel = Ui.Label(UiStrings.Pixelate_Opt_GroupRadius);
        var scoreDistanceLabel = Ui.Label(UiStrings.Pixelate_Opt_ScoreDistance);
        var lightWeightLabel = Ui.Label("L");
        var chromaWeightLabel = Ui.Label("C");
        var hueWeightLabel = Ui.Label("H");
        var weightsLabel = Ui.Label(UiStrings.Pixelate_Opt_ScoreWeights, bold: true);
        var crBody = Ui.Stack(
            Ui.Row(trialsLabel, _crTrials, secondsLabel, _crSeconds),
            Ui.Row(Ui.Label(UiStrings.Pixelate_Opt_SampleFrames), _crSampleFrames),
            Ui.Row(targetLabel, _crTargetColors, _crTargetAuto, _crTargetStrict),
            Ui.Row(fidelityLabel, _crFidelity, _crCenter),
            Ui.Row(cellRefLabel, _crCellRef, groupRadiusLabel, _crGroupRadius),
            scoreDistanceLabel,
            _crDistance,
            Ui.Row(lightWeightLabel, _crLightWeight, chromaWeightLabel, _crChromaWeight, hueWeightLabel, _crHueWeight),
            crNote,
            weightsLabel,
            weightGrid);
        // 대상 도움말(F1): 이름 글+값 칸 한 묶음 → 0. 최적화 기준 표의 줄, 고르기 상자 → 고른 값의 줄.
        HelpTargets.HelpGroup("pixelate-criteria", "Trials", trialsLabel, _crTrials);
        HelpTargets.HelpGroup("pixelate-criteria", "Seconds", secondsLabel, _crSeconds);
        HelpTargets.HelpGroup("pixelate-criteria", "Target colors", targetLabel, _crTargetColors, _crTargetAuto, _crTargetStrict);
        HelpTargets.HelpGroup("pixelate-fidelity", "How Fidelity compares", fidelityLabel, _crFidelity);
        _crFidelity.HelpOptions("pixelate-fidelity", "Cell by cell", "Blended with neighbors");
        _crCenter.HelpAt("pixelate-fidelity", anchor: "Center weighted");
        HelpTargets.HelpGroup("pixelate-fidelity", "Representative cell color", cellRefLabel, _crCellRef);
        _crCellRef.HelpOptions("pixelate-fidelity", "Dominant group", "Cell average");
        HelpTargets.HelpGroup("pixelate-fidelity", "Group range", groupRadiusLabel, _crGroupRadius);
        HelpTargets.HelpGroup("pixelate-fidelity", "Scoring color distance", scoreDistanceLabel, _crDistance);
        _crDistance.HelpOptions("pixelate-fidelity", "OKLab", "CIEDE2000", "OKLCh hue-weighted");
        HelpTargets.HelpGroup("pixelate-fidelity", "L weight", lightWeightLabel, _crLightWeight);
        HelpTargets.HelpGroup("pixelate-fidelity", "C weight", chromaWeightLabel, _crChromaWeight);
        HelpTargets.HelpGroup("pixelate-fidelity", "H weight", hueWeightLabel, _crHueWeight);
        weightsLabel.HelpAt("pixelate-score", anchor: "Score weights");
        weightGrid.HelpAt("pixelate-score", anchor: "Score weights");

        // ── 1. 배경
        _bgMode = Ui.Combo(170, UiStrings.Pixelate_Bg_None, UiStrings.Pixelate_Bg_Auto, UiStrings.Pixelate_Bg_Pick);
        _bgColor = new Button { Width = 40, Height = 22, Margin = new Thickness(3) }.Tip(UiStrings.Pixelate_Bg_Color);
        _bgColor.Click += (_, _) =>
        {
            if (Ui.PickColor(this, _bgColorValue, UiStrings.Pixelate_Bg_Color) is { } c) { _bgColorValue = c.WithAlpha(255); UpdateColorButton(); Changed(); }
        };
        _bgTol = Num(0, 441, 24, 0);
        _bgAutoTol = Ui.Check(UiStrings.Pixelate_Auto);
        _bgConnected = Ui.Check(UiStrings.Pixelate_Bg_Connected).Tip(UiStrings.Pixelate_Bg_Connected_Tip);
        _bgKeepAlpha = Ui.Check(UiStrings.Pixelate_Bg_KeepAlpha);
        _bgSticker = Ui.Check(UiStrings.Pixelate_Bg_Sticker, true).Tip(UiStrings.Pixelate_Bg_Sticker_Tip);
        _bgKeep = Ui.Check(UiStrings.Pixelate_Bg_Keep).Tip(UiStrings.Pixelate_Bg_Keep_Tip);
        _bgAlpha = Num(1, 255, 128, 0);
        _bgSpecks = Num(0, 10000, 24, 0);
        _bgInfo = Info();
        var bgModeLabel = Ui.Label(UiStrings.Pixelate_Mode);
        var bgTolLabel = Ui.Label(UiStrings.Pixelate_Bg_Tolerance);
        var bgAlphaLabel = Ui.Label(UiStrings.Pixelate_Bg_AlphaThreshold);
        var bgSpecksLabel = Ui.Label(UiStrings.Pixelate_Bg_Specks);
        var bgBody = Ui.Stack(
            Ui.Row(bgModeLabel, _bgMode, _bgColor),
            Ui.Row(bgTolLabel, _bgTol, _bgAutoTol),
            _bgConnected, _bgKeepAlpha, _bgSticker, _bgKeep,
            Ui.Row(bgAlphaLabel, _bgAlpha, bgSpecksLabel, _bgSpecks),
            _bgInfo);
        // 대상 도움말(F1): 1. 배경 지우기 표의 줄, 방식 상자 → 방식 표의 고른 값.
        HelpTargets.HelpGroup("pixelate-background", "Mode", bgModeLabel, _bgMode);
        _bgMode.HelpOptions("pixelate-background", "Keep background", "Auto (border color)", "Pick color");
        _bgColor.HelpAt("pixelate-background", anchor: "Pick color");
        HelpTargets.HelpGroup("pixelate-background", "Tolerance", bgTolLabel, _bgTol, _bgAutoTol);
        _bgConnected.HelpAt("pixelate-background", anchor: "Only background connected to the border");
        _bgKeepAlpha.HelpAt("pixelate-background", anchor: "Use existing transparency");
        _bgSticker.HelpAt("pixelate-background", anchor: "Remove sticker border");
        _bgKeep.HelpAt("pixelate-background", anchor: "Keep background (one color)");
        HelpTargets.HelpGroup("pixelate-background", "Alpha threshold", bgAlphaLabel, _bgAlpha);
        HelpTargets.HelpGroup("pixelate-background", "Specks", bgSpecksLabel, _bgSpecks);

        // ── 2. 프레임
        _frMode = Ui.Combo(170, UiStrings.Pixelate_Frames_Single, UiStrings.Pixelate_Frames_Auto, UiStrings.Pixelate_Frames_Grid);
        _frCols = Num(1, PixelateInput.MaxGridCells, 4, 0);
        _frRows = Num(1, PixelateInput.MaxGridCells, 1, 0);
        _frMerge = Num(0, 100, 12, 0);
        _frMergeDist = Num(0, 4096, 48, 0);
        _frAlign = Ui.Combo(130, UiStrings.Pixelate_Align_BottomCenter, UiStrings.Pixelate_Align_Center, UiStrings.Pixelate_Align_Keep);
        _frCommon = Ui.Check(UiStrings.Pixelate_Frames_Common);
        _frApply = Ui.Button(UiStrings.Pixelate_Frames_Apply, (_, _) => ApplyFrameSplit());
        _frInfo = Info();
        var frModeLabel = Ui.Label(UiStrings.Pixelate_Mode);
        var frColsLabel = Ui.Label(UiStrings.Pixelate_Frames_Columns);
        var frRowsLabel = Ui.Label(UiStrings.Pixelate_Frames_Rows);
        var frMergeLabel = Ui.Label(UiStrings.Pixelate_Frames_Merge);
        var frMergeDistLabel = Ui.Label(UiStrings.Pixelate_Frames_MergeDistance);
        var frAlignLabel = Ui.Label(UiStrings.Pixelate_Frames_Align);
        var frBody = Ui.Stack(
            Ui.Row(frModeLabel, _frMode),
            Ui.Row(frColsLabel, _frCols, frRowsLabel, _frRows),
            Ui.Row(frMergeLabel, _frMerge, frMergeDistLabel, _frMergeDist),
            Ui.Row(frAlignLabel, _frAlign),
            _frCommon, _frApply, _frInfo);
        // 대상 도움말(F1): 2. 프레임 나누기의 방식 표·맞추기 표.
        HelpTargets.HelpGroup("pixelate-background", "2. Frames", frModeLabel, _frMode);
        _frMode.HelpOptions("pixelate-background", "Single image", "Auto (split by empty space)", "Grid");
        HelpTargets.HelpGroup("pixelate-background", "Grid", frColsLabel, _frCols);
        HelpTargets.HelpGroup("pixelate-background", "Grid", frRowsLabel, _frRows);
        HelpTargets.HelpGroup("pixelate-background", "Auto (split by empty space)", frMergeLabel, _frMerge);
        HelpTargets.HelpGroup("pixelate-background", "Auto (split by empty space)", frMergeDistLabel, _frMergeDist);
        HelpTargets.HelpGroup("pixelate-background", "Align", frAlignLabel, _frAlign);
        _frAlign.HelpOptions("pixelate-background", "Bottom center", "Center", "Keep offsets");
        _frCommon.HelpAt("pixelate-background", anchor: "Same canvas size for all frames");
        _frApply.HelpAt("pixelate-background", anchor: "Frames are split once");

        // ── 3. 격자
        _grMode = Ui.Combo(170, UiStrings.Pixelate_Grid_Auto, UiStrings.Pixelate_Grid_Manual);
        _grScale = Num(PixelateRanges.Scale, 8, 2, 0.25m);
        _grOffX = Num(PixelateRanges.Offset, 0, 1, 0.5m);
        _grOffY = Num(PixelateRanges.Offset, 0, 1, 0.5m);
        _grJitter = Num(PixelateRanges.Jitter, 15, 0, unit: 100);
        _grAdjust = Num(PixelateRanges.ScaleAdjust, 0, 2, 0.25m).Tip(UiStrings.Pixelate_Grid_Adjust_Tip);
        _grLocal = Ui.Check(UiStrings.Pixelate_Grid_Local, true).Tip(UiStrings.Pixelate_Grid_Local_Tip);
        _grLocalShift = Num(PixelateRanges.LocalShift, 35, 0, 5, unit: 100).Tip(UiStrings.Pixelate_Grid_LocalShift_Tip);
        _grLocalBand = Num(PixelateRanges.LocalBand, 2, 0).Tip(UiStrings.Pixelate_Grid_LocalBand_Tip);
        _grLocalMinCell = Num(PixelateRanges.LocalMinCell, 4, 2, 0.25m).Tip(UiStrings.Pixelate_Grid_LocalMinCell_Tip);
        _grSource = Ui.Combo(190, UiStrings.Pixelate_Grid_SourceAuto, UiStrings.Pixelate_Grid_SourceOutline, UiStrings.Pixelate_Grid_SourceEdges, UiStrings.Pixelate_Grid_SourceBlocks)
            .Tip(UiStrings.Pixelate_Grid_Source_Tip);
        _grInfo = Info();
        var useDetected = Ui.Button(UiStrings.Pixelate_Grid_UseDetected, (_, _) => UseDetectedGrid());
        _grFirst = Ui.Check(UiStrings.Pixelate_Grid_First).Tip(UiStrings.Pixelate_Grid_First_Tip);
        _grPreview = Ui.Button(UiStrings.Pixelate_Grid_Preview, (_, _) => PreviewGrid()).Tip(UiStrings.Pixelate_Grid_Preview_Tip);
        var grModeLabel = Ui.Label(UiStrings.Pixelate_Mode);
        var grScaleLabel = Ui.Label(UiStrings.Pixelate_Grid_Scale);
        var grOffsetLabel = Ui.Label(UiStrings.Pixelate_Grid_Offset);
        var grJitterLabel = Ui.Label(UiStrings.Pixelate_Grid_Jitter);
        var grAdjustLabel = Ui.Label(UiStrings.Pixelate_Grid_Adjust);
        var grSourceLabel = Ui.Label(UiStrings.Pixelate_Grid_Source);
        var grLocalShiftLabel = Ui.Label(UiStrings.Pixelate_Grid_LocalShift);
        var grLocalBandLabel = Ui.Label(UiStrings.Pixelate_Grid_LocalBand);
        var grLocalMinCellLabel = Ui.Label(UiStrings.Pixelate_Grid_LocalMinCell);
        var grBody = Ui.Stack(
            Ui.Row(_grFirst, _grPreview),
            Ui.Row(grModeLabel, _grMode, useDetected),
            Ui.Row(grScaleLabel, _grScale, grOffsetLabel, _grOffX, _grOffY),
            Ui.Row(grJitterLabel, _grJitter),
            Ui.Row(grAdjustLabel, _grAdjust),
            Ui.Row(grSourceLabel, _grSource),
            _grLocal,
            Ui.Row(grLocalShiftLabel, _grLocalShift, grLocalBandLabel, _grLocalBand),
            Ui.Row(grLocalMinCellLabel, _grLocalMinCell),
            _grInfo);
        // 대상 도움말(F1): 3. 픽셀 격자의 칸 크기 감지·수동 격자·지역 보정, 고르기 상자 → 고른 값의 줄.
        HelpTargets.HelpGroup("pixelate-grid", "Grid detection", grModeLabel, _grMode);
        _grMode.HelpOptions("pixelate-grid", "Auto (edge analysis)", "Manual");
        useDetected.HelpAt("pixelate-grid", anchor: "Manual · Pixel size (px) · Offset X·Y");
        HelpTargets.HelpGroup("pixelate-grid", "Manual · Pixel size (px) · Offset X·Y", grScaleLabel, _grScale);
        HelpTargets.HelpGroup("pixelate-grid", "Manual · Pixel size (px) · Offset X·Y", grOffsetLabel, _grOffX, _grOffY);
        HelpTargets.HelpGroup("pixelate-grid", "Allowed size jitter", grJitterLabel, _grJitter);
        HelpTargets.HelpGroup("pixelate-grid", "Add to auto pixel size", grAdjustLabel, _grAdjust);
        HelpTargets.HelpGroup("pixelate-grid", "Pixel size from", grSourceLabel, _grSource);
        _grSource.HelpOptions("pixelate-grid", "Auto (best edge match)", "Outline thickness", "Color edges", "Block edges");
        _grFirst.HelpAt("pixelate-grid", anchor: "Optimize grid fit first");
        _grPreview.HelpAt("pixelate-grid", anchor: "Preview cells");
        _grLocal.HelpAt("pixelate-grid-local", anchor: "Local cell correction");
        HelpTargets.HelpGroup("pixelate-grid-local", "Max shift (% of cell)", grLocalShiftLabel, _grLocalShift);
        HelpTargets.HelpGroup("pixelate-grid-local", "Band (cells)", grLocalBandLabel, _grLocalBand);
        HelpTargets.HelpGroup("pixelate-grid-local", "Minimum cell size (px)", grLocalMinCellLabel, _grLocalMinCell);
        _grInfo.HelpAt("pixelate-grid", anchor: "The info line under the settings");

        // ── 4. 크기
        _szMode = Ui.Combo(170, UiStrings.Pixelate_Size_FromScale, UiStrings.Pixelate_Size_Fixed, UiStrings.Pixelate_Size_Factor);
        _szSize = new SizeField(4, 1024, 32, 32, 64, unit: null).Presets(16, 24, 32, 48, 64, 96, 128).LinkTip(UiStrings.Pixelate_Size_KeepAspect);
        _szSize.RatioSource = AspectRatio;
        _szAuto = Ui.Check(UiStrings.Pixelate_Auto, true).Tip(UiStrings.Pixelate_Quick_AutoTip);
        _szAuto.IsCheckedChanged += (_, _) => { if (!_barSyncing) _quickAuto!.IsChecked = _szAuto.On(); };
        _szPad = Num(0, 64, 1, 0);
        _szFactor = Num(PixelateRanges.Factor, 0.125m, 3, 0.005m).Presets(0.0625m, 0.1m, 0.125m, 0.25m, 0.5m);
        _szInfo = Info();
        var szModeLabel = Ui.Label(UiStrings.Pixelate_Mode);
        var szSizeLabel = Ui.Label(UiStrings.Pixelate_Size_WH);
        var szFactorLabel = Ui.Label(UiStrings.Pixelate_Size_FactorLabel);
        var szPadLabel = Ui.Label(UiStrings.Pixelate_Size_Padding);
        var szBody = Ui.Stack(
            Ui.Row(szModeLabel, _szMode, _szAuto),
            Ui.Row(szSizeLabel, _szSize),
            Ui.Row(szFactorLabel, _szFactor, szPadLabel, _szPad),
            _szInfo);
        // 대상 도움말(F1): 4. 결과 크기 문단·방식 표의 줄.
        HelpTargets.HelpGroup("pixelate-grid", "4. Output size", szModeLabel, _szMode, _szAuto);
        _szMode.HelpOptions("pixelate-grid", "From pixel size", "Fit a fixed size", "Scale factor");
        HelpTargets.HelpGroup("pixelate-grid", "Fit a fixed size", szSizeLabel, _szSize);
        HelpTargets.HelpGroup("pixelate-grid", "Scale factor", szFactorLabel, _szFactor);
        HelpTargets.HelpGroup("pixelate-grid", "Fit a fixed size", szPadLabel, _szPad);

        // ── 5. 칸 색
        _dsMode = Ui.Combo(170, UiStrings.Pixelate_Ds_Mode, UiStrings.Pixelate_Ds_Median, UiStrings.Pixelate_Ds_Center,
            UiStrings.Pixelate_Ds_Mean, UiStrings.Pixelate_Ds_CenterWeighted, UiStrings.Pixelate_Ds_ClusterWeighted);
        _dsBorder = Num(PixelateRanges.BorderFraction, 20, 0, unit: 100);
        _dsAlpha = Num(PixelateRanges.AlphaThreshold, 50, 0, unit: 100);
        _dsSnap = Num(PixelateRanges.SnapStep, 20, 0);
        var dsModeLabel = Ui.Label(UiStrings.Pixelate_Mode);
        var dsBorderLabel = Ui.Label(UiStrings.Pixelate_Ds_Border);
        var dsAlphaLabel = Ui.Label(UiStrings.Pixelate_Ds_Alpha);
        var dsSnapLabel = Ui.Label(UiStrings.Pixelate_Ds_Snap);
        var dsBody = Ui.Stack(
            Ui.Row(dsModeLabel, _dsMode),
            Ui.Row(dsBorderLabel, _dsBorder),
            Ui.Row(dsAlphaLabel, _dsAlpha),
            Ui.Row(dsSnapLabel, _dsSnap));
        // 대상 도움말(F1): 5. 칸 색 고르기의 방식 표·설정 표.
        HelpTargets.HelpGroup("pixelate-palette", "5. Cell color", dsModeLabel, _dsMode);
        _dsMode.HelpOptions("pixelate-palette", "Most frequent color", "Median", "Center pixel", "Mean", "Center-weighted mean", "Dominant-color weighted mean");
        HelpTargets.HelpGroup("pixelate-palette", "Ignore cell border", dsBorderLabel, _dsBorder);
        HelpTargets.HelpGroup("pixelate-palette", "Transparency threshold", dsAlphaLabel, _dsAlpha);
        HelpTargets.HelpGroup("pixelate-palette", "Color snap step", dsSnapLabel, _dsSnap);

        // ── 6. 팔레트
        _palMethod = Ui.Combo(170, UiStrings.Pixelate_Pal_KMeans, UiStrings.Pixelate_Pal_MedianCut, UiStrings.Pixelate_Pal_Existing, UiStrings.Pixelate_Pal_Keep, UiStrings.Pixelate_Pal_OkLch,
            UiStrings.Pixelate_Pal_DistanceGroups);
        _palMethodKeep = Ui.Check(UiStrings.Pixelate_Pal_KeepMethod).Tip(UiStrings.Pixelate_Pal_KeepMethod_Tip);
        _palOkL = Num(PixelateRanges.OkLchMaxL, 0.1m, 3, 0.005m).Tip(UiStrings.Pixelate_Pal_OkLch_Tip);
        _palOkC = Num(PixelateRanges.OkLchMaxC, 0.1m, 3, 0.005m).Tip(UiStrings.Pixelate_Pal_OkLch_Tip);
        _palOkH = Num(PixelateRanges.OkLchMaxH, 20m, 1, 0.5m).Tip(UiStrings.Pixelate_Pal_OkLch_Tip);
        _palRadius = Num(PixelateRanges.GroupRadius, 0.04m, 3, 0.005m).Tip(UiStrings.Pixelate_Pal_GroupRadius_Tip);
        _palColors = Num(PixelateRanges.Colors, 16, 0).Presets(4, 8, 12, 16, 24, 32, 48, 64);
        _palAuto = Ui.Check(UiStrings.Pixelate_Auto);
        _palWhich = Ui.Combo(220);
        if (_palettes.Count == 0) _palWhich.Items.Add(UiStrings.Pixelate_Pal_NoPalettes);
        foreach (var p in _palettes) _palWhich.Items.Add(p.Name);
        _palWhich.SelectedIndex = 0;
        _palShared = Ui.Check(UiStrings.Pixelate_Pal_Shared);
        _palSource = Ui.Combo(150, UiStrings.Pixelate_Pal_Source_Original, UiStrings.Pixelate_Pal_Source_Mean).Tip(UiStrings.Pixelate_Pal_Source_Tip);
        _palEdge = Num(PixelateRanges.EdgeWeight, 0.25m, 2, 0.05m).Tip(UiStrings.Pixelate_Pal_EdgeWeight_Tip);
        _palDither = Ui.Combo(120, UiStrings.Pixelate_Dither_None, UiStrings.Pixelate_Dither_Bayer2, UiStrings.Pixelate_Dither_Bayer4);
        _palDitherKeep = Ui.Check(UiStrings.Pixelate_Pal_KeepMethod, true).Tip(UiStrings.Pixelate_Pal_KeepDither_Tip);
        _palSnap = Ui.Check(UiStrings.Pixelate_Pal_SnapOutline);
        _palDark = Num(PixelateRanges.OutlineDarkness, 0.24m, 2, 0.01m);
        _palDistance = Ui.Combo(170, UiStrings.Pixelate_Pal_Distance_OkLab, UiStrings.Pixelate_Pal_Distance_Ciede2000, UiStrings.Pixelate_Pal_Distance_OkLchHue)
            .Tip(UiStrings.Pixelate_Pal_Distance_Tip);
        _palHueWeight = Num(PixelateRanges.HueWeight, 2m, 2, 0.25m).Tip(UiStrings.Pixelate_Pal_HueWeight_Tip);
        _palShade = Ui.Check(UiStrings.Pixelate_Pal_ShadeFamily).Tip(UiStrings.Pixelate_Pal_ShadeFamily_Tip);
        _palDistinct = Ui.Check(UiStrings.Pixelate_Pal_Distinct).Tip(UiStrings.Pixelate_Pal_Distinct_Tip);
        _palHueChroma = Num(PixelateRanges.DistinctMinChroma, 0.04m, 2, 0.01m).Tip(UiStrings.Pixelate_Pal_DistinctChroma_Tip);
        _palHueMin = Num(PixelateRanges.DistinctMinHue, 20m, 0, 1m).Tip(UiStrings.Pixelate_Pal_DistinctHue_Tip);
        _palHueArea = Num(PixelateRanges.DistinctMinArea, 4m, 0, 1m).Tip(UiStrings.Pixelate_Pal_DistinctArea_Tip);
        _palInfo = Info();
        var palModeLabel = Ui.Label(UiStrings.Pixelate_Mode);
        var palColorsLabel = Ui.Label(UiStrings.Pixelate_Pal_Colors);
        var palRangeLabel = Ui.Label(UiStrings.Pixelate_Pal_OkLchRange);
        var palRangeL = Ui.Label("L");
        var palRangeC = Ui.Label("C");
        var palRangeH = Ui.Label("H°");
        var palRadiusLabel = Ui.Label(UiStrings.Pixelate_Pal_GroupRadius);
        var palWhichLabel = Ui.Label(UiStrings.Pixelate_Pal_Which);
        var palSourceLabel = Ui.Label(UiStrings.Pixelate_Pal_Source);
        var palEdgeLabel = Ui.Label(UiStrings.Pixelate_Pal_EdgeWeight);
        var palDitherLabel = Ui.Label(UiStrings.Pixelate_Pal_Dither);
        var palDistanceLabel = Ui.Label(UiStrings.Pixelate_Pal_Distance);
        var palChromaLabel = Ui.Label(UiStrings.Pixelate_Pal_DistinctChroma);
        var palHueLabel = Ui.Label(UiStrings.Pixelate_Pal_DistinctHue);
        var palAreaLabel = Ui.Label(UiStrings.Pixelate_Pal_DistinctArea);
        var palBody = Ui.Stack(
            Ui.Row(palModeLabel, _palMethod, _palMethodKeep),
            Ui.Row(palColorsLabel, _palColors, _palAuto),
            Ui.Row(palRangeLabel, palRangeL, _palOkL, palRangeC, _palOkC, palRangeH, _palOkH),
            Ui.Row(palRadiusLabel, _palRadius),
            Ui.Row(palWhichLabel, _palWhich),
            Ui.Row(palSourceLabel, _palSource),
            Ui.Row(palEdgeLabel, _palEdge),
            _palShared,
            Ui.Row(palDitherLabel, _palDither, _palDitherKeep),
            Ui.Row(palDistanceLabel, _palDistance, _palHueWeight),
            _palShade,
            _palDistinct,
            // 좁은 설정 칸에서 셋째 칸이 잘리지 않게 두 줄로.
            Ui.Row(palChromaLabel, _palHueChroma, palHueLabel, _palHueMin),
            Ui.Row(palAreaLabel, _palHueArea),
            Ui.Row(_palSnap, _palDark),
            _palInfo);
        // 대상 도움말(F1): 6. 팔레트의 방식 표·팔레트 색·색 거리·색 지키기·디더링, 고르기 상자 → 고른 값의 줄.
        HelpTargets.HelpGroup("pixelate-palette", "6. Palette method", palModeLabel, _palMethod);
        _palMethod.HelpOptions("pixelate-palette", "k-means (OKLab)", "Median cut", "Existing palette", "Keep original colors", "OKLCH grouping", "Distance grouping");
        _palMethodKeep.HelpAt("pixelate-palette", anchor: "Don't optimize next to the method");
        HelpTargets.HelpGroup("pixelate-palette", "Automatic color count", palColorsLabel, _palColors, _palAuto);
        HelpTargets.HelpGroup("pixelate-palette", "OKLCH grouping", palRangeLabel, palRangeL, _palOkL, palRangeC, _palOkC, palRangeH, _palOkH);
        HelpTargets.HelpGroup("pixelate-palette", "Distance grouping", palRadiusLabel, _palRadius);
        HelpTargets.HelpGroup("pixelate-palette", "Existing palette", palWhichLabel, _palWhich);
        HelpTargets.HelpGroup("pixelate-palette", "Palette colors", palSourceLabel, _palSource);
        _palSource.HelpOptions("pixelate-palette", "Original colors", "Average colors");
        HelpTargets.HelpGroup("pixelate-palette", "Edge cell weight", palEdgeLabel, _palEdge);
        _palShared.HelpAt("pixelate-palette", anchor: "With One palette for all frames");
        HelpTargets.HelpGroup("pixelate-distance", "Dithering", palDitherLabel, _palDither);
        _palDither.HelpOptions("pixelate-distance", "None", "Bayer 2×2", "Bayer 4×4");
        _palDitherKeep.HelpAt("pixelate-distance", anchor: "Don't optimize next to dithering");
        HelpTargets.HelpGroup("pixelate-distance", "Color distance", palDistanceLabel, _palDistance);
        _palDistance.HelpOptions("pixelate-distance", "OKLab", "CIEDE2000", "OKLCh hue-weighted");
        _palHueWeight.HelpAt("pixelate-distance", anchor: "Hue weight");
        _palShade.HelpAt("pixelate-distance", anchor: "Prefer shade family");
        _palDistinct.HelpAt("pixelate-distance", anchor: "Keep distinct hues");
        HelpTargets.HelpGroup("pixelate-distance", "Keep distinct hues", palChromaLabel, _palHueChroma);
        HelpTargets.HelpGroup("pixelate-distance", "Keep distinct hues", palHueLabel, _palHueMin);
        HelpTargets.HelpGroup("pixelate-distance", "Keep distinct hues", palAreaLabel, _palHueArea);
        HelpTargets.HelpGroup("pixelate-palette", "Snap near-black to one outline color", _palSnap, _palDark);

        // ── 7. 정리
        _clOrphans = Ui.Check(UiStrings.Pixelate_Clean_Orphans);
        _clContrast = Num(0, 1, 0.18m, 2, 0.01m).Tip(UiStrings.Pixelate_Clean_Orphans_Tip);
        _clHoles = Ui.Check(UiStrings.Pixelate_Clean_Holes);
        _clOutline = Ui.Combo(190, UiStrings.Pixelate_Outline_None, UiStrings.Pixelate_Outline_Unify, UiStrings.Pixelate_Outline_Closed);
        _clJaggies = Ui.Check(UiStrings.Pixelate_Clean_Jaggies);
        _clFit = Ui.Combo(170, UiStrings.Pixelate_Fit_Shrink, UiStrings.Pixelate_Fit_Thin, UiStrings.Pixelate_Fit_Off, UiStrings.Pixelate_Fit_Vector).Tip(UiStrings.Pixelate_Fit_Tip);
        _clVecTol = Num(PixelateRanges.VectorTolerance, 0.6m, 2, 0.05m).Tip(UiStrings.Pixelate_Clean_VectorTolerance_Tip);
        _clVecBlob = Num(PixelateRanges.VectorBlobCells, 6m, 0, 1m).Tip(UiStrings.Pixelate_Clean_VectorBlob_Tip);
        _clVecClean = Ui.Check(UiStrings.Pixelate_Clean_VectorClean);
        _clVecCorner = Num(PixelateRanges.VectorCornerAngle, 40m, 0, 1m).Tip(UiStrings.Pixelate_Clean_VectorCorner_Tip);
        _clSourceOutline = Ui.Check(UiStrings.Pixelate_Clean_SourceOutline).Tip(UiStrings.Pixelate_Clean_SourceOutlineTip);
        var clContrastLabel = Ui.Label(UiStrings.Pixelate_Clean_Contrast);
        var clFitLabel = Ui.Label(UiStrings.Pixelate_Fit);
        var clVecTolLabel = Ui.Label(UiStrings.Pixelate_Clean_VectorTolerance);
        var clVecBlobLabel = Ui.Label(UiStrings.Pixelate_Clean_VectorBlob);
        var clVecCornerLabel = Ui.Label(UiStrings.Pixelate_Clean_VectorCorner);
        var clOutlineLabel = Ui.Label(UiStrings.Pixelate_Clean_Outline);
        var clBody = Ui.Stack(
            Ui.Row(_clOrphans, clContrastLabel, _clContrast),
            _clHoles,
            Ui.Row(clFitLabel, _clFit),
            _clSourceOutline,
            Ui.Row(clVecTolLabel, _clVecTol, clVecBlobLabel, _clVecBlob),
            Ui.Row(_clVecClean, clVecCornerLabel, _clVecCorner),
            Ui.Row(clOutlineLabel, _clOutline),
            _clJaggies);
        // 대상 도움말(F1): 7. 정리 표의 줄, 고르기 상자 → 외곽선·외곽선 1px 맞추기 표의 고른 값.
        HelpTargets.HelpGroup("pixelate-cleanup", "Remove orphan pixels", _clOrphans, clContrastLabel, _clContrast);
        _clHoles.HelpAt("pixelate-cleanup", anchor: "Fill 1-px holes");
        HelpTargets.HelpGroup("pixelate-cleanup", "Fit outline to 1 px", clFitLabel, _clFit);
        _clSourceOutline.HelpAt("pixelate-cleanup", anchor: "Fit outline to 1 px");
        _clFit.HelpOptions("pixelate-cleanup", "By shrinking", "Thin outline only", "Off", "Redraw as vector");
        HelpTargets.HelpGroup("pixelate-cleanup", "Vector simplify", clVecTolLabel, _clVecTol);
        HelpTargets.HelpGroup("pixelate-cleanup", "Vector simplify", clVecBlobLabel, _clVecBlob);
        _clVecClean.HelpAt("pixelate-cleanup", anchor: "Clean lines and curves");
        HelpTargets.HelpGroup("pixelate-cleanup", "Corner angle", clVecCornerLabel, _clVecCorner);
        HelpTargets.HelpGroup("pixelate-cleanup", "Outline", clOutlineLabel, _clOutline);
        _clOutline.HelpOptions("pixelate-cleanup", "As is", "Unify to the darkest color", "Ensure a closed 1-px outline");
        _clJaggies.HelpAt("pixelate-cleanup", anchor: "Reduce L-corner doubles");

        // ── 8. 프레임 맞추기
        _coTemporal = Ui.Check(UiStrings.Pixelate_Cons_Temporal);
        _coContrast = Num(0, 1, 0.12m, 2, 0.01m);
        var coContrastLabel = Ui.Label(UiStrings.Pixelate_Clean_Contrast);
        var coBody = Ui.Stack(Ui.Row(_coTemporal, coContrastLabel, _coContrast));
        // 대상 도움말(F1): 8. 프레임 맞추기 문단.
        HelpTargets.HelpGroup("pixelate-cleanup", "Match neighbor frames", _coTemporal, coContrastLabel, _coContrast);

        // ── 넣기
        _outLayer = new RadioButton { GroupName = "pixelate-out", Content = UiStrings.Pixelate_Out_NewLayer, Foreground = AppTheme.TextBrush, IsEnabled = canInsertLayer };
        _outDoc = new RadioButton { GroupName = "pixelate-out", Content = UiStrings.Pixelate_Out_NewDocument, Foreground = AppTheme.TextBrush };
        (_opt.NewDocument || !canInsertLayer ? _outDoc : _outLayer).IsChecked = true;
        _outDuration = Num(10, 10000, _opt.FrameDurationMs, 0).Presets(50, 80, 100, 125, 150, 200);
        _outPalette = Ui.Check(UiStrings.Pixelate_Out_SavePalette, _opt.SavePalette);
        var outDurationLabel = Ui.Label(UiStrings.Pixelate_Out_Duration);
        var outBody = Ui.Stack(_outLayer, _outDoc, Ui.Row(outDurationLabel, _outDuration), _outPalette);
        // 대상 도움말(F1): 넣기 표의 줄.
        _outLayer.HelpAt("pixelate-output", anchor: "New layer");
        _outDoc.HelpAt("pixelate-output", anchor: "New document");
        HelpTargets.HelpGroup("pixelate-output", "Frame duration", outDurationLabel, _outDuration);
        _outPalette.HelpAt("pixelate-output", anchor: "Also save the colors as a new palette");

        // ── AI
        _aiTouch = Ui.Check(UiStrings.Pixelate_Ai_TouchUp, _opt.AiTouchUp);
        _aiProvider = Ui.Combo(130, [.. Ai.AiProvider.All.Select(p => p.DisplayName)]);
        _aiProvider.SelectedIndex = Math.Max(0, Ai.AiProvider.All.ToList().IndexOf(Ai.AiProvider.FromId(_opt.AiProvider)));
        _aiPrompt = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(_opt.AiPrompt) ? UiStrings.Pixelate_Ai_DefaultPrompt : _opt.AiPrompt,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 96,
            Margin = new Thickness(3),
        };
        _aiReference = Ui.Check(UiStrings.Pixelate_Ai_AddReference, _opt.AddReference);
        _aiRankCount = Num(1, 8, _opt.AiRankCount, 0);
        var rank = Ui.Button(VectorIcon.Sparkles, UiStrings.Pixelate_Ai_Rank, (_, _) => AskAiToRank());
        var resetPrompt = Ui.IconButton(VectorIcon.Refresh, UiStrings.Pixelate_Ai_ResetPrompt, (_, _) => _aiPrompt.Text = UiStrings.Pixelate_Ai_DefaultPrompt);
        var aiModelLabel = Ui.Label(UiStrings.Pixelate_Ai_Model);
        var aiPromptLabel = Ui.Label(UiStrings.Pixelate_Ai_Prompt);
        var aiRankLabel = Ui.Label(UiStrings.Pixelate_Ai_RankCount);
        var aiBody = Ui.Stack(
            Ui.Row(_aiTouch, aiModelLabel, _aiProvider),
            Ui.Row(aiPromptLabel, resetPrompt),
            _aiPrompt,
            _aiReference,
            Ui.Row(rank, aiRankLabel, _aiRankCount));
        // 대상 도움말(F1): AI(실험) 표의 줄.
        _aiTouch.HelpAt("pixelate-ai", anchor: "Touch up with AI after applying");
        HelpTargets.HelpGroup("pixelate-ai", "Model", aiModelLabel, _aiProvider);
        HelpTargets.HelpGroup("pixelate-ai", "Prompt", aiPromptLabel, resetPrompt, _aiPrompt);
        _aiReference.HelpAt("pixelate-ai", anchor: "Add the source to AI references");
        HelpTargets.HelpGroup("pixelate-ai", "Ask AI to rank candidates", rank, aiRankLabel, _aiRankCount);

        // ── 간편 설정: 자주 바꾸는 값(격자·결과 크기·팔레트)을 맨 위에 모은다.
        // 결과 크기: 자동이면 회색 숫자로 지금 결과 크기, 끄면 적은 가로×세로에 맞춤.
        _quickAuto = Ui.Check(UiStrings.Pixelate_Auto, true).Tip(UiStrings.Pixelate_Quick_AutoTip);
        _quickSize = new SizeField(4, 1024, 32, 32, 58, unit: null).Presets(16, 24, 32, 48, 64, 96, 128).LinkTip(UiStrings.Pixelate_Quick_KeepAspectTip);
        _quickSize.RatioSource = AspectRatio;
        _quickAuto.IsCheckedChanged += (_, _) => QuickAutoChanged();
        _quickSize.Changed += (_, width) => QuickSizeChanged(width);
        _quickSize.LinkChanged += _ => { if (!_barSyncing) _szSize.Linked = _quickSize.Linked; };
        _quickBg = Ui.Check(UiStrings.Pixelate_Quick_RemoveBg, true).Tip(UiStrings.Pixelate_RemoveBgTip);
        _quickBg.IsCheckedChanged += (_, _) => BarBackgroundChanged();
        _quickShared = Ui.Check(UiStrings.Pixelate_Pal_Shared).Tip(UiStrings.Pixelate_Quick_SharedTip);
        _quickShared.IsCheckedChanged += (_, _) => { if (!_barSyncing) _palShared.IsChecked = _quickShared.On(); };
        _grLock = Ui.Check(UiStrings.Pixelate_Grid_Lock).Tip(UiStrings.Pixelate_Grid_Lock_Tip);
        _grLock.IsCheckedChanged += (_, _) => QuickRowFitChanged();
        _quickTargetColors = Ui.Num(2, 256, 16, 64, 0, 1).Presets(4, 8, 12, 16, 24, 32, 48, 64).Tip(UiStrings.Pixelate_Opt_TargetColorsTip);
        _quickTargetAuto = Ui.Check(UiStrings.Pixelate_Auto, true).Tip(UiStrings.Pixelate_Opt_TargetColorsAutoTip);
        _quickTargetColors.ValueChanged += (_, _) => { if (!_barSyncing && _quickTargetColors.Value is { } v) _crTargetColors.Value = v; };
        _quickTargetAuto.IsCheckedChanged += (_, _) => { if (!_barSyncing) _crTargetAuto.IsChecked = _quickTargetAuto.On(); };
        _quickTargetStrict = Ui.Check(UiStrings.Pixelate_Opt_TargetStrict).Tip(UiStrings.Pixelate_Opt_TargetStrictTip);
        _quickTargetStrict.IsCheckedChanged += (_, _) => { if (!_barSyncing) _crTargetStrict.IsChecked = _quickTargetStrict.On(); };
        _quickSampleFrames = Ui.Num(0, OptimizePreset.MaxSampleFrames, OptimizePreset.DefaultSampleFrames, 64).Presets(0, 3, 5, 8, 12, 16).Tip(UiStrings.Pixelate_Opt_SampleFramesTip);
        _quickSampleFrames.ValueChanged += (_, _) => { if (!_barSyncing && _quickSampleFrames.Value is { } v) _crSampleFrames.Value = v; };
        var quickTargetLabel = Ui.Label(UiStrings.Pixelate_Opt_TargetColors);
        var quickSizeLabel = Ui.Label(UiStrings.Pixelate_Quick_Size);
        var quickBody = Ui.Stack(
            Ui.Row(quickSizeLabel, _quickAuto, _quickSize),
            _grLock,
            Ui.Row(quickTargetLabel, _quickTargetColors, _quickTargetAuto, _quickTargetStrict),
            Ui.Row(Ui.Label(UiStrings.Pixelate_Opt_SampleFrames), _quickSampleFrames),
            _quickBg,
            _quickShared);
        // 대상 도움말(F1): 간편 설정 목록의 항목.
        HelpTargets.HelpGroup("pixelate-settings", "In the output size row", quickSizeLabel, _quickAuto, _quickSize);
        _quickSize.LinkButton.HelpAt("pixelate-settings", anchor: "With the link button");
        _quickShared.HelpAt("pixelate-settings", anchor: "One palette for all frames");
        _quickBg.HelpAt("pixelate-settings", anchor: "The Remove background check");
        HelpTargets.HelpGroup("pixelate-settings", "In the target colors row", quickTargetLabel, _quickTargetColors, _quickTargetAuto, _quickTargetStrict);

        var left = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 8, 0) };
        // 설정 칸마다 그 단계를 설명하는 가이드 자리(안쪽 컨트롤에 따로 붙인 자리가 먼저).
        left.Children.Add(Section(UiStrings.Pixelate_Section_Criteria, crBody, false).HelpAt("pixelate-criteria", anchor: "0. Optimize criteria"));
        left.Children.Add(_quickSection = Section(UiStrings.Pixelate_Section_Quick, quickBody, true).HelpAt("pixelate-settings", anchor: "Quick settings"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Background, bgBody, true, OptimizeSection.Background).HelpAt("pixelate-background", anchor: "1. Background"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Frames, frBody, true).HelpAt("pixelate-background", anchor: "2. Frames"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Grid, grBody, true, OptimizeSection.Grid).HelpAt("pixelate-grid", shot: "pixelate-grid"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Size, szBody, true).HelpAt("pixelate-grid", anchor: "4. Output size"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Downsample, dsBody, false, OptimizeSection.Downsample).HelpAt("pixelate-palette", anchor: "5. Cell color"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Palette, palBody, true, OptimizeSection.Palette).HelpAt("pixelate-palette", anchor: "6. Palette method"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Cleanup, clBody, true, OptimizeSection.Cleanup).HelpAt("pixelate-cleanup", anchor: "7. Cleanup"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Consistency, coBody, false).HelpAt("pixelate-cleanup", anchor: "8. Frame consistency"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Output, outBody, true).HelpAt("pixelate-output", shot: "pixelate-output"));
        left.Children.Add(Section(UiStrings.Pixelate_Section_Ai, aiBody, false).HelpAt("pixelate-ai", shot: "pixelate-ai"));
        // 프리셋 줄은 설정을 굴려도 맨 위에 고정한다.
        var presetBar = Ui.Row(_preset, _presetSave, _presetSettings, _runButton).HelpAt("pixelate-presets", anchor: "The preset bar");
        presetBar.Margin = new Thickness(0, 0, 8, 4);
        DockPanel.SetDock(presetBar, Dock.Top);
        var leftScroll = new ScrollViewer
        {
            Content = left,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        // 너비를 묶어 두어 접고 펼치는 동안 내용이 다시 줄 바꿈되지 않고 잘려 보이게 한다.
        var leftColumn = new DockPanel { Width = SettingsWidth, HorizontalAlignment = HorizontalAlignment.Left, LastChildFill = true, Children = { presetBar, leftScroll } };
        _settingsHost = new Panel { ClipToBounds = true, Children = { leftColumn } };
        // 접기 막대(설정 칸 오른쪽 세로 단추): 설정 아이콘 + 펼침·접힘 방향 화살표.
        _settingsChevron = Ui.Icon(VectorIcon.ChevronRight, 14);
        _settingsToggle = new Button
        {
            Width = SettingsBarWidth - 6,
            Margin = new Thickness(0, 0, 6, 0),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = new StackPanel { Spacing = 8, Children = { Ui.Icon(VectorIcon.SlidersHorizontal, 14), _settingsChevron } },
        }.HelpAt("pixelate-settings", shot: "pixelate-settings");
        _settingsToggle.Click += (_, _) => SetSettingsExpanded(!_settingsExpanded, animate: true);
        _settingsAnim.Tick += (_, _) => StepSettingsAnimation();
        var settingsColumn = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_settingsToggle, Dock.Right);
        settingsColumn.Children.Add(_settingsToggle);
        settingsColumn.Children.Add(_settingsHost);

        // ── 오른쪽: 원본 | 고른 후보(재생 + 같은 프레임 원본, 아래에 프레임 띠·재생 조절)
        _sourceView = new ZoomImageView();
        _preview = new FramePreview();
        _strip = new FrameStrip();
        _zoomStrip = new FrameStrip();
        _showGrid = IconToggle(VectorIcon.Grid3x3, UiStrings.Pixelate_ShowGridTip, _opt.ShowGrid);
        _showGrid.IsCheckedChanged += (_, _) => { _sourceView.ShowGrid = _showGrid.On(); };
        _sourceView.ShowGrid = _showGrid.On();
        _sourceView.HoverChanged += h => _preview.SetHover(h);
        _sourceView.FrameEdited += OnFrameEdited;
        // 원본 외곽선 보기·붓: 켜면 원본 보기에 외곽선을 겹쳐 그리고 붓으로 고친다(스포이드는 끔). 붓질이 끝나면 고친 것에 담고 결과는 정리하기를 눌러야 바뀐다.
        _outlineEdit = IconToggle(VectorIcon.Brush, UiStrings.Pixelate_OutlineTip, false);
        _outlineBrush = Ui.Num(0, 64, Math.Clamp(_opt.OutlineBrush, 0, 64), 56).Tip(UiStrings.Pixelate_OutlineBrushTip);
        _outlineBrush.IsEnabled = false;
        _outlineReset = Ui.IconButton(VectorIcon.Undo2, UiStrings.Pixelate_OutlineResetTip, (_, _) => ResetOutlineEdits());
        _outlineReset.IsEnabled = false;
        _outlineEdit.IsVisible = _outlineBrush.IsVisible = _outlineReset.IsVisible = OutlineEditing;
        _sourceView.BrushRadius = (int)_outlineBrush.NumValue();
        _outlineBrush.ValueChanged += (_, _) => _sourceView.BrushRadius = (int)_outlineBrush.NumValue();
        _outlineEdit.IsCheckedChanged += (_, _) =>
        {
            bool on = _outlineEdit.On();
            if (on) SetPicking(false);
            _outlineBrush.IsEnabled = on;
            _sourceView.OutlineMode = on;
            RefreshOutline();
        };
        _sourceView.OutlinePainted += OnOutlinePainted;
        // 크게 보기: 큰 미리보기의 결과·원본 그림을 누르면 열림(대화상자를 덮는 겹판 — 같은 프레임 번호·재생·후보·격자 보기·뺀 색을 함께 씀).
        _zoomColors = new ColorsBlock(this) { Margin = new Thickness(0, 4, 0, 0), Fraction = _opt.ZoomColorsHeight };
        _zoomColors.FractionChanged += f => _opt.ZoomColorsHeight = f;
        _zoomStripScroll = StripScroll(_zoomStrip);
        _zoom = new ZoomOverlay(_preview, TogglePlay, StepFrame, CloseZoom, _trace, _zoomColors, _zoomStripScroll);
        _zoomStrip.Picked += i => PickFrame(i, _zoom);
        _zoom.GridButton.IsChecked = _showGrid.On();
        _showGrid.IsCheckedChanged += (_, _) => _zoom.GridButton.IsChecked = _showGrid.IsChecked;
        _zoom.GridButton.IsCheckedChanged += (_, _) => _showGrid.IsChecked = _zoom.GridButton.IsChecked;
        _preview.OpenRequested += OpenZoom;
        // 큰 미리보기(결과·원본) 좌클릭 = 크게 보기, 결과 우클릭 = 그 픽셀 색 빼기/되살리기. 크게 보기의 결과 픽셀 좌클릭 = 쓰인 곳 보기, 우클릭 = 빼기/되살리기,
        // 원본 칸 좌클릭 = 그 칸이 된 결과 색 보기(스포이드 중이면 색 추가). 색 칸도 같다(좌클릭 = 쓰인 곳, 우클릭 = 빼기/되살리기·고정 해제).
        _zoom.View.ResultPixelClicked += OnResultPixel;
        _zoom.View.ResultPixelRightClicked += OnResultPixelRight;
        _preview.ResultPixelRightClicked += OnResultPixelRight;
        _zoom.View.SourceCellClicked += OnSourceCell;
        _pickPulse.Tick += OnPickPulse;
        _spin.Tick += OnSpin;
        // 원본에서 색 추가(스포이드): 왼쪽 큰 원본·큰 미리보기의 원본 칸·크게 보기의 원본 칸에서 칸을 누르면 고정 색으로.
        _sourceView.CellPicked += PickCell;
        // 원본 우클릭: 보이는 모습(배경 지우기를 켰으면 배경 지운 모습) 복사·PNG로 저장. 스포이드 중에는 우클릭이 스포이드 취소라 메뉴 없음.
        PopupMenus.Attach(_sourceView, SourceMenu);
        // 대상 도움말(F1): 크게 보기 안의 색 판정 줄·색 칸·프레임 띠(겹판 자신의 자리는 ZoomOverlay가 붙임).
        _trace.HelpAt("pixelate-zoom", anchor: "Color decision");
        _zoomColors.HelpAt("pixelate-zoom", anchor: "Color swatches");
        _zoomStripScroll.HelpAt("pixelate-zoom", anchor: "Space · Left/Right");
        _preview.CellPicked += PickCell;
        _zoom.View.CellPicked += PickCell;
        _sourceView.PickCancelled += () => SetPicking(false);
        _preview.PickCancelled += () => SetPicking(false);
        _zoom.View.PickCancelled += () => SetPicking(false);
        ToolTip.SetTip(_preview, UiStrings.Pixelate_Zoom_OpenTip);
        _fps = Num(1, 60, _opt.Fps, 0).Presets(4, 6, 8, 10, 12, 15, 24);
        _fps.ValueChanged += (_, _) => { if (_play.IsEnabled) RestartPlayback(); };
        _playButton = Ui.IconButton(VectorIcon.Pause, UiStrings.Pixelate_Play, (_, _) => TogglePlay());
        var prevButton = Ui.IconButton(VectorIcon.ChevronLeft, UiStrings.Pixelate_PrevFrame, (_, _) => StepFrame(-1));
        var nextButton = Ui.IconButton(VectorIcon.ChevronRight, UiStrings.Pixelate_NextFrame, (_, _) => StepFrame(1));
        _play.Tick += (_, _) => _preview.Step();
        _preview.IndexChanged += i => { _strip.Selected = i; _zoomStrip.Selected = i; };
        _preview.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Space) TogglePlay();
            else if (e.Key == Key.Left) StepFrame(-1);
            else if (e.Key == Key.Right) StepFrame(1);
            else return;
            e.Handled = true;
        };
        _status = new TextBlock { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        // 상태 글이 막대 끝에서 잘리면 풍선으로 전부 보인다.
        _status.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty) ToolTip.SetTip(_status, string.IsNullOrEmpty(_status.Text) ? null : _status.Text);
        };
        _selectedInfo = new TextBlock { Foreground = AppTheme.TextBrush, Margin = new Thickness(4, 2), TextTrimming = TextTrimming.CharacterEllipsis };
        _largeWarning = new TextBlock { Foreground = AppTheme.WarningBrush, Margin = new Thickness(4, 0, 4, 2), TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = false };
        _breakdown = new TextBlock { Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, Margin = new Thickness(4, 0, 4, 2), TextWrapping = TextWrapping.Wrap };

        // 큰 미리보기 패널(같은 어두운 바탕): 위 = 결과·원본 그림, 아래 = 재생 조절 + 프레임 띠(가로 스크롤).
        var playRow = Ui.Row(prevButton, _playButton, nextButton, Ui.Label(UiStrings.Pixelate_Fps), _fps);
        playRow.Margin = new Thickness(4, 2, 4, 0);
        var stripScroll = StripScroll(_strip);
        _strip.Picked += i => PickFrame(i, _preview);
        _colors = new ColorsBlock(this) { Margin = new Thickness(6, 2, 6, 2), Fraction = _opt.ColorsHeight };
        _colors.FractionChanged += f => _opt.ColorsHeight = f;
        var previewPanel = new DockPanel { Background = AppTheme.BackBrush, LastChildFill = true };
        DockPanel.SetDock(stripScroll, Dock.Bottom);
        DockPanel.SetDock(playRow, Dock.Bottom);
        DockPanel.SetDock(_colors, Dock.Bottom);
        previewPanel.Children.Add(stripScroll);
        previewPanel.Children.Add(playRow);
        previewPanel.Children.Add(_colors);
        previewPanel.Children.Add(_preview);

        var views = new Grid { ColumnDefinitions = new ColumnDefinitions("*,6,*") };
        Grid.SetColumn(previewPanel, 2);
        views.Children.Add(_sourceView);
        views.Children.Add(previewPanel);
        // 대상 도움말(F1): "원본과 미리보기" 표의 영역(① 원본 보기 · ② 큰 미리보기 · ③ 색 칸 · ④ 재생과 프레임 띠).
        _sourceView.HelpAt("pixelate-view", anchor: "Source view");
        previewPanel.HelpAt("pixelate-view", anchor: "Large preview");
        _colors.HelpAt("pixelate-view", anchor: "Color swatches");
        foreach (var c in new Control[] { playRow, stripScroll }) c.HelpAt("pixelate-view", anchor: "Playback and frame strip");

        // 원본 바꾸기(원본이 있을 때): 파일 찾기 — 창에 끌어 놓거나 Ctrl+V로 붙여 넣어도 바뀐다.
        _replaceSource = Ui.IconButton(VectorIcon.FolderOpen, UiStrings.Pixelate_ReplaceSource + "\n" + UiStrings.Pixelate_ReplaceSourceTip, (_, _) => BrowseSource());
        var toolbar = Ui.Row(_replaceSource, _showGrid, _outlineEdit, _outlineBrush, _outlineReset);
        // 막대 빈 곳·상태 글도 "원본 아래 막대"로(투명 바탕 = 누를 수 있음).
        var statusRow = new DockPanel { Margin = new Thickness(0, 2), Background = Brushes.Transparent }.HelpAt("pixelate-view", anchor: "The bar under the source");
        DockPanel.SetDock(toolbar, Dock.Left);
        statusRow.Children.Add(toolbar);
        statusRow.Children.Add(_status);
        _replaceSource.HelpAt("pixelate-open", anchor: "Replace source");
        _showGrid.HelpAt("pixelate-view", anchor: "Show grid");
        foreach (var c in new Control[] { _outlineEdit, _outlineBrush, _outlineReset }) c.HelpAt("pixelate-view", anchor: "The bar under the source");

        // 원본이 없을 때 가운데 안내: 끌어 놓기·붙여 넣기·파일 찾기.
        var browse = Ui.Button(VectorIcon.FolderOpen, UiStrings.Pixelate_Browse, (_, _) => BrowseSource()).HelpAt("pixelate-open", anchor: "Browse");
        browse.HorizontalAlignment = HorizontalAlignment.Center;
        _emptyState = new Border
        {
            Background = AppTheme.BackBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new IconView(VectorIcon.Image, AppTheme.DimTextBrush) { Width = 48, Height = 48, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock
                    {
                        Text = Ui.Shortcut(UiStrings.Pixelate_Empty),
                        Foreground = AppTheme.TextBrush,
                        TextWrapping = TextWrapping.Wrap,
                        TextAlignment = TextAlignment.Center,
                        MaxWidth = 420,
                    },
                    browse,
                },
            },
        }.HelpAt("pixelate-open", shot: "pixelate-open-2");

        _tiles = new WrapPanel { Orientation = Orientation.Horizontal };
        var tileScroll = new ScrollViewer
        {
            Content = _tiles,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = AppTheme.InputBrush,
        }.HelpAt("pixelate-candidates", shot: "pixelate-candidates-2");

        // ── 자동 최적화(후보 위): 실행·진행만 남기고 프리셋(항목·예산·점수 기준)·시도 기록은 별도 창에서 편집한다.
        _optAuto = Ui.Check(UiStrings.Pixelate_Opt_AutoOnLoad, _opt.AutoOptimizeOnLoad).Tip(UiStrings.Pixelate_Opt_AutoOnLoadTip);
        _optRun = Ui.Button(VectorIcon.Sparkles, UiStrings.Pixelate_Opt_Toggle, (_, _) => OnOptimizeClicked()).Tip(UiStrings.Pixelate_Opt_ToggleTip);
        ToolTip.SetShowOnDisabled(_optRun, true);
        Ui.KeepFillOnHover(_optRun, DangerClass);
        // 도는 동안 우클릭: 남은 프리셋까지 모두 취소.
        PopupMenus.Attach(_optRun, () => _optCts is null ? null : [MenuCommand(UiStrings.Pixelate_Opt_CancelAll, VectorIcon.X, CancelAllOptimize)]);
        var optSettings = Ui.IconButton(VectorIcon.SlidersHorizontal, UiStrings.Pixelate_Opt_Settings, (_, _) => OpenOptimizeSettings());
        _optRevert = Ui.IconButton(VectorIcon.Undo2, UiStrings.Pixelate_Opt_RevertTip, (_, _) => RevertOptimize());
        _optText = new TextBlock { Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        _optGraph = new OptimizeGraph { Width = 180, Height = 26, Margin = new Thickness(3), VerticalAlignment = VerticalAlignment.Center };
        _optContinue = Ui.IconButton(VectorIcon.Refresh, UiStrings.Pixelate_Opt_ContinueTip, (_, _) => ContinueOptimize());
        AutomationProperties.SetName(_optContinue, UiStrings.Pixelate_Opt_ContinueName);
        _optContinue.Background = AppTheme.FavoriteBrush;
        _optContinue.Foreground = Brushes.Black;
        _optContinue.IsVisible = false;
        Ui.KeepFillOnHover(_optContinue);
        ToolTip.SetTip(_optGraph, UiStrings.Pixelate_Opt_GraphTip);
        _optTable = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), Margin = new Thickness(2) };
        // 대상 도움말(F1): 자동 최적화 막대 — "시작과 결과 읽기" 표의 그 줄(빈 곳은 쪽 맨 위).
        _optRun.HelpAt("pixelate-optimize", anchor: "Auto optimize");
        optSettings.HelpAt("pixelate-optimize", anchor: "Settings button");
        _optGraph.HelpAt("pixelate-optimize", anchor: "Best-score graph");
        _optContinue.HelpAt("pixelate-optimize", anchor: "Continue optimizing");
        _optRevert.HelpAt("pixelate-optimize", anchor: "Revert");
        _optText.HelpAt("pixelate-optimize", anchor: "One-line summary");
        _optAuto.HelpAt("pixelate-optimize-settings", anchor: "Auto optimize on load");
        var optBar = new DockPanel { LastChildFill = true, Background = Brushes.Transparent }.HelpAt("pixelate-optimize");
        foreach (var c in new Control[] { _optRun, optSettings, _optGraph, _optContinue, _optRevert })
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(c, Dock.Left);
            optBar.Children.Add(c);
        }
        optBar.Children.Add(_optText);
        var optBlock = optBar;

        var right = new Grid { RowDefinitions = new RowDefinitions("*,Auto,Auto,Auto,Auto,200") };
        right.RowDefinitions[0].MinHeight = 200;
        void Put(Control c, int row) { Grid.SetRow(c, row); right.Children.Add(c); }
        Put(views, 0);
        Put(_emptyState, 0);
        Put(statusRow, 1);
        Put(new StackPanel { Children = { _selectedInfo.HelpAt("pixelate-candidates", anchor: "The line under the preview"), _largeWarning.HelpAt("pixelate-candidates", anchor: "If the selected result's long side") } }, 2);
        Put(_breakdown.HelpAt("pixelate-score", anchor: "Score terms"), 3);
        Put(optBlock, 4);
        Put(tileScroll, 5);

        _settingsExpanded = _opt.SettingsExpanded;
        _settingsColumn = new ColumnDefinition(SettingsColumnWidth(_settingsExpanded), GridUnitType.Pixel);
        var body = new Grid();
        body.ColumnDefinitions.Add(_settingsColumn);
        body.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        Grid.SetColumn(right, 1);
        body.Children.Add(settingsColumn);
        body.Children.Add(right);
        SetSettingsExpanded(_settingsExpanded, animate: false);
        // 접혀 있어도 처음 한 번은 (잘린 채) 배치해 둔다 — 처음 펼칠 때 칸 수백 개의 템플릿을 한꺼번에 만드느라 애니메이션이 끊기지 않게(열린 뒤 숨김).
        _settingsHost.IsVisible = true;
        var root = (DockPanel)Content!;
        root.Children.Remove(Body);
        root.Children.Add(body);
        // 크게 보기 겹판은 대화상자 전체(확인·취소 단추까지)를 덮는다.
        Content = null;
        Content = new Panel { Children = { root, _zoom } };

        if (input is not null) _sourceView.SetImage(input.Image, null);

        // 원본 넣기: 창 어디에나(본 창 탭 안이면 그 탭 어디에나) 그림 파일 끌어 놓기, Ctrl+V(글 입력 칸 밖) 붙여 넣기.
        DragDrop.SetAllowDrop(this, true);
        AddRootHandler(DragDrop.DragEnterEvent, OnSourceDragOver);
        AddRootHandler(DragDrop.DragOverEvent, OnSourceDragOver);
        AddRootHandler(DragDrop.DropEvent, OnSourceDrop);
        AddRootHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Handled || e.Key != Key.V || e.KeyModifiers != Platform.CommandModifier || HostWindow.FocusManager?.GetFocusedElement() is TextBox) return;
            e.Handled = true;
            PasteSource();
        });
        // 스포이드 중 Esc는 스포이드만 끈다(크게 보기 닫기·대화상자 취소보다 먼저).
        AddRootHandler(KeyDownEvent, (_, e) =>
        {
            if (!_picking || e.Key != Key.Escape) return;
            e.Handled = true;
            SetPicking(false);
        }, RoutingStrategies.Tunnel);

        // 값이 바뀌면(불러오는 중이 아니면) 저장 단추 색만 맞춘다 — 다시 돌리는 것은 '정리하기'를 눌렀을 때만.
        foreach (var c in new Control[] { _bgMode, _frMode, _frAlign, _grMode, _grSource, _szMode, _dsMode, _palMethod, _palWhich, _palSource, _palDither, _palDistance, _clOutline, _clFit })
            ((ComboBox)c).SelectionChanged += (_, _) => Changed();
        foreach (var n in new[] { _bgTol, _bgAlpha, _bgSpecks, _frCols, _frRows, _frMerge, _frMergeDist, _grScale, _grOffX, _grOffY, _grJitter, _grAdjust, _grLocalShift, _grLocalBand, _grLocalMinCell,
                     _szPad, _szFactor, _dsBorder, _dsAlpha, _dsSnap, _palColors, _palEdge, _palDark, _palHueWeight, _palHueChroma, _palHueMin, _palHueArea, _palOkL, _palOkC, _palOkH, _palRadius,
                     _clContrast, _clVecTol, _clVecBlob, _clVecCorner, _coContrast, _crTrials, _crSeconds, _crSampleFrames, _crLightWeight, _crChromaWeight, _crHueWeight, _crTargetColors, _crGroupRadius }.Concat(_crWeights))
            n.ValueChanged += (_, _) => Changed();
        // 고정 크기는 사슬로 따라 바뀐 쪽까지 맞춘 뒤 한 번 알린다.
        _szSize.Changed += (_, _) => Changed();
        _szSize.LinkChanged += _ => Changed();
        // 나누기 조건이 바뀌면 이전 조건에서 편집한 슬롯은 버린다.
        _frMode.SelectionChanged += (_, _) => ResetManualFrames();
        foreach (var n in new[] { _frCols, _frRows, _frMerge, _frMergeDist })
            n.ValueChanged += (_, _) => ResetManualFrames();
        foreach (var c in new[] { _bgAutoTol, _bgConnected, _bgKeepAlpha, _bgSticker, _bgKeep, _frCommon, _grFirst, _grLocal, _palAuto, _palShared, _palSnap, _palDistinct, _palShade, _palMethodKeep, _palDitherKeep,
                     _clOrphans, _clHoles, _clJaggies, _clVecClean, _clSourceOutline, _coTemporal, _crTargetAuto, _crTargetStrict })
            c.IsCheckedChanged += (_, _) => Changed();
        foreach (var c in new[] { _crDistance, _crFidelity, _crCellRef }) c.SelectionChanged += (_, _) => Changed();
        _crCenter.IsCheckedChanged += (_, _) => Changed();

        OkButton.Click += (_, _) =>
        {
            if (_selected is null) { DialogResult = DialogResult.None; return; }
            Apply(_selected, newDocument: false);
        };
        _newTab = AddButton(UiStrings.Pixelate_AddToNewTab, DialogResult.OK, beforeOk: true);
        _newTab.Width = double.NaN;
        _newTab.Tip(UiStrings.Pixelate_AddToNewTabTip);
        _newTab.Click += (_, _) =>
        {
            if (_selected is null) { DialogResult = DialogResult.None; return; }
            Apply(_selected, newDocument: true);
        };
        _growCanvas = Ui.Check(UiStrings.Pixelate_GrowCanvas, _opt.GrowCanvas).Tip(UiStrings.Pixelate_GrowCanvasTip);
        _growCanvas.VerticalAlignment = VerticalAlignment.Center;
        _growCanvas.Margin = new Thickness(0, 0, 8, 0);
        AddFooter(_growCanvas, _newTab);
        _resetCandidates = Ui.Button(UiStrings.Pixelate_ResetCandidates, (_, _) => ResetCandidates()).Tip(UiStrings.Pixelate_ResetCandidatesTip);
        _resetCandidates.Width = double.NaN;
        _resetCandidates.Margin = new Thickness(0, 0, 8, 0);
        AddFooter(_resetCandidates, _growCanvas);
        // 대상 도움말(F1): 창 아래 단추 — 넣기 쪽의 ⑤~⑦ 그림·목록, 취소는 창 닫기 문단.
        _growCanvas.HelpAt("pixelate-output", anchor: "Grow to image size");
        _newTab.HelpAt("pixelate-output", anchor: "Add to new tab");
        OkButton.HelpAt("pixelate-output", shot: "pixelate-output-2");
        CancelButtonControl.HelpAt("pixelate-open", anchor: "Closing the window");

        // 처음: 기억한 설정, 칸별 최적화·최적화 기준은 마지막으로 고른 프리셋의 것.
        _current = _opt.OptimizePresets.FirstOrDefault(p => p.Name == _opt.SelectedPreset);
        LoadPresetValues(_current ?? new OptimizePreset { Sections = 0 }, settingsToo: false);
        LoadSettings(initial);
        FillPresets();
        UpdateSourceState();
        // 원본을 넣기 전에도 체크한 프리셋 칸을 자리 잡아 둔다.
        RebuildTiles();
        _autoOptimizePending = input is not null && _optAuto.On();
        Opened += (_, _) =>
        {
            if (_openedOnce) return;
            _openedOnce = true;
            Dispatcher.UIThread.Post(() => { if (!_settingsAnim.IsEnabled) _settingsHost.IsVisible = _settingsExpanded; }, DispatcherPriority.Background);
            Rerun(lineup: _autoOptimizePending);
        };
        Closed += (_, _) => OnClosedSave();
    }

    /// <summary>닫기를 숨기기로 바꾼다(<see cref="_closeForGood"/>가 아니고 이 창 자신을 닫을 때만 — 주 창 닫기·앱 끝내기는 정말 닫음). 숨길 때 화면 설정은 기억한다.</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || _closeForGood || e.CloseReason != WindowCloseReason.WindowClosing) return;
        e.Cancel = true;
        SaveOptions();
        Hide();
    }

    /// <summary>숨겨 둔 창을 정말 닫는다(새 원본으로 창을 다시 만들 때·작업 화면 탭의 닫기): 돌던 일을 멈추고 화면 설정을 기억한다.</summary>
    public void CloseForGood()
    {
        _closeForGood = true;
        if (IsHosted) CloseHosted();
        else Close();
    }

    /// <summary>
    /// 숨겨 둔(또는 열려 있는) 창을 다시 쓰기 전에: 원본·후보·고른 칸·돌던 최적화는 그대로 두고, 지금 문서에 새 레이어로 넣을 수 있는지
    /// (<paramref name="canInsertLayer"/>)만 다시 맞춘다(넣을 수 없으면 새 문서로). 띄우기는 부른 쪽(<see cref="DialogBase.BringToFront"/>).
    /// </summary>
    public void Reopen(bool canInsertLayer)
    {
        _canInsertLayer = canInsertLayer;
        _outLayer.IsEnabled = canInsertLayer;
        if (!canInsertLayer) _outDoc.IsChecked = true;
        else if (!_opt.NewDocument) _outLayer.IsChecked = true;
    }

    private static string TitleFor(PixelateInput? input) => input is null ? UiStrings.Pixelate_Title : $"{UiStrings.Pixelate_Title} — {input.Name}";

    // ───────────── 원본 넣기·바꾸기 ─────────────

    /// <summary>원본이 있는지에 따라 빈 화면 안내·원본 바꾸기·적용·자동 최적화 단추를 맞춘다.</summary>
    private void UpdateSourceState()
    {
        bool has = _input is not null;
        _emptyState.IsVisible = !has;
        _replaceSource.IsVisible = has;
        OkButton.IsEnabled = has;
        _newTab.IsEnabled = _resetCandidates.IsEnabled = has;
        _frApply.IsEnabled = has;
        UpdateOptimizeButtons();
    }

    /// <summary>
    /// 원본을 넣거나 바꾼다(끌어 놓기·붙여 넣기·파일 찾기): 돌던 일을 멈추고 원본에서 나온 모든 것(준비한 원본·후보·미리보기·최적화 결과·뺀 색)을 비운 뒤
    /// 다시 돌린다. 여러 프레임을 이은 원본이었으면 프레임 나누기를 기억한 설정으로 되돌리고, 새 원본이 여러 프레임이면 그 격자로 맞춘다.
    /// </summary>
    private void SetSource(PixelateInput input)
    {
        _cts?.Cancel();
        _generation++;
        StopOptimize();
        if (_restoreFrames is not null || input.Frames > 1)
        {
            var s = ReadSettings();
            if (_restoreFrames is { } frames) s = s with { Frames = frames with { ManualRegions = null } };
            _restoreFrames = null;
            if (input.Frames > 1)
            {
                _restoreFrames = s.Frames;
                s = s with { Frames = SourceGrid(s.Frames, input) };
            }
            LoadSettings(s);
        }
        _manualRegions = null;
        _appliedFrames = null;
        _input = input;
        _prepared = null;
        lock (_sources)
        {
            _sources.Clear();
            _preparing.Clear();
        }
        // 고친 외곽선은 그 원본의 것 — 원본을 바꾸면 비운다.
        _outlineEdits = null;
        _outlineReset.IsEnabled = false;
        _previewSourcePending = null;
        _detected = null;
        _excluded = [];
        _pinned = [];
        _optRevertTo = null;
        _optGraph.Clear();
        _optResults.Clear();
        FillOptimizeHistory();
        SetOptText("");
        CloseZoom();
        ClearResults();
        Title = TitleFor(input);
        _sourceView.SetImage(input.Image, null);
        RefreshOutline();
        UpdateSourceState();
        _autoOptimizePending = _optAuto.On();
        Rerun(lineup: _autoOptimizePending);
    }

    /// <summary>'프리셋 정리': 넣은 원본을 다시 넣은 것과 같게 — 후보·최적화 기록·뺀 색·고정 색을 비우고 처음 후보 줄을 다시 만든다(왼쪽 값은 그대로).</summary>
    private void ResetCandidates()
    {
        if (_input is { } input) SetSource(input);
    }

    /// <summary>후보·고른 후보의 미리보기·단계 안내 글을 비운다(원본을 바꿀 때).</summary>
    private void ClearResults()
    {
        _candidates.Clear();
        _optimized.Clear();
        RebuildTiles();
        _selected = null;
        UpdateContinueButton();
        ClearTrace();
        _watchingLive = false;
        _beforeLive = null;
        _userPicked = false;
        _selectedInfo.Text = _breakdown.Text = "";
        _largeWarning.IsVisible = false;
        _bgInfo.Text = _frInfo.Text = _grInfo.Text = _szInfo.Text = _palInfo.Text = "";
        SyncQuickSettings();
        _preview.SetFrames([], [], null, [], true);
        var oldThumbs = _thumbs;
        _thumbs = [];
        _strip.SetThumbs(_thumbs);
        _zoomStrip.SetThumbs(_thumbs);
        foreach (var b in oldThumbs) b.Dispose();
        _zoomStripScroll.IsVisible = false;
        SetPicking(false);
        _colors.Show([], _excluded, _pinned);
        _zoomColors.Show([], _excluded, _pinned);
        _sourceView.SetGrid([]);
        _sourceView.SetFrames([]);
        _play.Stop();
        UpdatePlayIcon();
    }

    /// <summary>그림 파일을 원본으로(움직이는 그림은 프레임마다 한 칸 — 못 읽으면 알림).</summary>
    private void LoadSourceFile(string path)
    {
        if (_loadSource(this, path) is { } input) SetSource(input);
    }

    /// <summary>여러 프레임을 이은 원본(<see cref="PixelateInput.FromFrames"/>)의 프레임 나누기: 그 격자의 칸마다 한 프레임.</summary>
    private static FrameSettings SourceGrid(FrameSettings frames, PixelateInput input)
        => frames with { Mode = FrameSplitMode.Grid, Columns = input.Columns, Rows = input.Rows, ManualRegions = null, SourceFrames = input.Frames };

    /// <summary>파일 찾기(처음 폴더 = 주 창 파일 브라우저의 폴더).</summary>
    private void BrowseSource()
    {
        if (Ui.OpenFile(this, UiStrings.Pixelate_OpenTitle, _browseFolder(),
                new FileFilter(UiStrings.Pixelate_ImageFilter, MediaFormats.Patterns(SourceExtensions))) is { } path)
            LoadSourceFile(path);
    }

    /// <summary>Ctrl+V: 클립보드의 그림 파일(복사한 파일·글로 된 경로)이 먼저, 없으면 그림(PNG·비트맵 — 주 창 붙여넣기와 같은 길).</summary>
    private void PasteSource()
    {
        if (ClipboardImagePath() is { } path) LoadSourceFile(path);
        else if (_readClipboardImage() is { } image) SetSource(new PixelateInput(image, UiStrings.Pixelate_PastedName, null));
        else _status.Text = UiStrings.Pixelate_Paste_Nothing;
    }

    private string? ClipboardImagePath()
    {
        if (HostWindow.Clipboard is not { } cb) return null;
        try
        {
            if (Ui.Wait(cb.TryGetFilesAsync()) is { } files)
                foreach (var f in files)
                    if (f.TryGetLocalPath() is { } p && IsSourceFile(p)) return p;
            if (Ui.Wait(cb.TryGetTextAsync())?.Trim().Trim('"') is { Length: > 0 } text && IsSourceFile(text) && File.Exists(text)) return text;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // 읽을 수 없는 클립보드 내용이면 그림으로 읽어 본다.
        }
        return null;
    }

    /// <summary>끌어 오는 내용의 첫 그림 파일(없으면 null).</summary>
    private static string? DraggedImage(IDataTransfer data)
        => data.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().FirstOrDefault(IsSourceFile);

    private void OnSourceDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DraggedImage(e.DataTransfer) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnSourceDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DraggedImage(e.DataTransfer) is not { } path)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }
        e.DragEffects = DragDropEffects.Copy;
        // 끌어 놓기가 끝난 뒤에 읽는다(오류 창이 끌기 도중에 뜨지 않게).
        Dispatcher.UIThread.Post(() => LoadSourceFile(path));
    }

    // ───────────── 설정 칸 접기 ─────────────

    private static double SettingsColumnWidth(bool expanded) => expanded ? SettingsWidth + SettingsBarWidth : SettingsBarWidth;

    /// <summary>왼쪽 설정 칸을 펼치거나 접는다(<paramref name="animate"/>면 열 너비를 0.2초 동안 부드럽게).</summary>
    private void SetSettingsExpanded(bool expanded, bool animate)
    {
        _settingsExpanded = expanded;
        _settingsChevron.Icon = expanded ? VectorIcon.ChevronLeft : VectorIcon.ChevronRight;
        _settingsToggle.Tip(expanded ? UiStrings.Pixelate_Settings_Hide : UiStrings.Pixelate_Settings_Show);
        _settingsTo = SettingsColumnWidth(expanded);
        if (!animate)
        {
            _settingsAnim.Stop();
            _settingsColumn.Width = new GridLength(_settingsTo);
            _settingsHost.IsVisible = expanded;
            return;
        }
        _settingsFrom = _settingsColumn.Width.Value;
        _settingsHost.IsVisible = true;
        _settingsClock.Restart();
        _settingsAnim.Start();
    }

    private void StepSettingsAnimation()
    {
        double t = Math.Min(1, _settingsClock.Elapsed.TotalMilliseconds / SettingsAnimMs);
        double eased = 1 - Math.Pow(1 - t, 3);
        _settingsColumn.Width = new GridLength(_settingsFrom + (_settingsTo - _settingsFrom) * eased);
        if (t < 1) return;
        _settingsAnim.Stop();
        _settingsHost.IsVisible = _settingsExpanded;
    }

    /// <summary>파일 확장자가 원본으로 넣을 수 있는 그림·영상인지.</summary>
    public static bool IsSourceFile(string path) => SourceExtensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>쓸 수 있는 팔레트: 팔레트 열의 팔레트와 Lospec 즐겨찾기(이름 앞에 "Lospec:").</summary>
    private static List<(string Name, IReadOnlyList<Color32> Colors)> BuildPalettes(IEnumerable<NamedPalette> palettes)
    {
        var list = palettes.Where(p => p.Colors.Any(c => c.A != 0)).Select(p => (p.Name, p.Colors)).ToList();
        try
        {
            foreach (var f in LospecFavoriteStore.Load(LospecPaletteDialog.FavoritesRoot).Items)
            {
                var colors = f.Colors.Select(h => Color32.TryParseHex(h, out var c) ? c : (Color32?)null).OfType<Color32>().ToList();
                if (colors.Count > 0) list.Add((UiStrings.FormatPixelate_Pal_Lospec(name: f.Title), colors));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 즐겨찾기를 읽지 못해도 팔레트 열의 팔레트는 쓸 수 있다.
        }
        return list;
    }

    private static NumericUpDown Num(decimal min, decimal max, decimal value, int decimals, decimal increment = 1)
        => Ui.Num(min, max, value, 64, decimals, increment);

    /// <summary>허용 범위(<see cref="PixelateRanges"/>)를 최소·최대로 쓰는 숫자 칸(<paramref name="unit"/> = 화면 배수, 예: 100 → %).</summary>
    private static NumericUpDown Num(PixelateRange range, decimal value, int decimals, decimal increment = 1, double unit = 1)
        => Num((decimal)(range.Min * unit), (decimal)(range.Max * unit), value, decimals, increment);

    /// <summary>불러올 값을 허용 범위 안으로(화면 단위).</summary>
    private static decimal In(PixelateRange range, double value, double unit = 1, int decimals = 3)
        => (decimal)Math.Round(range.Clamp(value) * unit, decimals);

    private static TextBlock Info() => new()
    {
        Foreground = AppTheme.AccentBrush,
        FontSize = AppTheme.SmallFontSize,
        Margin = new Thickness(3, 2),
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>
    /// 설정 칸 하나. <paramref name="optimize"/>가 있으면 머리 오른쪽에 '최적화' 켜기(<see cref="_sectionToggles"/>) — 켜면 자동 최적화·정리하기가 이 칸의 값을
    /// (적힌 값에서 시작해) 바꿔 보고, 끄면 적힌 값 그대로 쓴다.
    /// </summary>
    private Expander Section(string title, Control body, bool expanded, OptimizeSection? optimize = null)
    {
        var text = new TextBlock { Text = title, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center };
        Control header = text;
        if (optimize is { } section)
        {
            var toggle = new CheckBox { Content = UiStrings.Pixelate_Section_Optimize, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) }
                .Tip(UiStrings.Pixelate_Section_OptimizeTip).HelpAt("pixelate-criteria", anchor: "Per-step Optimize");
            toggle.IsCheckedChanged += (_, _) => Changed();
            _sectionToggles[section] = toggle;
            var dock = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(toggle, Dock.Right);
            dock.Children.Add(toggle);
            dock.Children.Add(text);
            header = dock;
        }
        return new Expander
        {
            Header = header,
            Content = body,
            IsExpanded = expanded,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 1),
        };
    }

    private void UpdateColorButton() => _bgColor.Background = new SolidColorBrush(_bgColorValue.ToColor());

    // ───────────── 설정 ↔ 화면 ─────────────

    private static int Index<T>(T value) where T : struct, Enum => Array.IndexOf(Enum.GetValues<T>(), value);

    private static T At<T>(ComboBox c) where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        return values[Math.Clamp(c.SelectedIndex, 0, values.Length - 1)];
    }

    private static int DitherIndex(PaletteDither d) => d switch { PaletteDither.Bayer2 => 1, PaletteDither.Bayer4 => 2, _ => 0 };

    private void LoadSettings(PixelateSettings s)
    {
        _loading = true;
        try
        {
            var bg = s.Background;
            _bgMode.SelectedIndex = Index(bg.Mode);
            _bgColorValue = PixelateColor(bg.Color);
            UpdateColorButton();
            _bgTol.Value = (decimal)Math.Clamp(bg.Tolerance, 0, 441);
            _bgAutoTol.IsChecked = bg.AutoTolerance;
            _bgConnected.IsChecked = bg.ConnectedOnly;
            _bgKeepAlpha.IsChecked = bg.KeepExistingAlpha;
            _bgSticker.IsChecked = bg.RemoveStickerBorder;
            _bgKeep.IsChecked = bg.KeepBackground;
            _bgAlpha.Value = Math.Clamp(bg.AlphaThreshold, 1, 255);
            _bgSpecks.Value = Math.Clamp(bg.RemoveSpecks, 0, 10000);

            var fr = s.Frames;
            _manualRegions = fr.ManualRegions;
            _frMode.SelectedIndex = Index(fr.Mode);
            _frCols.Value = Math.Clamp(fr.Columns, 1, PixelateInput.MaxGridCells);
            _frRows.Value = Math.Clamp(fr.Rows, 1, PixelateInput.MaxGridCells);
            _frMerge.Value = (decimal)Math.Clamp(fr.MergeSmallFraction * 100, 0, 100);
            _frMergeDist.Value = Math.Clamp(fr.MergeDistance, 0, 4096);
            _frAlign.SelectedIndex = Index(fr.Align);
            _frCommon.IsChecked = fr.CommonCanvas;

            var gr = s.Grid;
            _grMode.SelectedIndex = Index(gr.Mode);
            _grScale.Value = In(PixelateRanges.Scale, gr.Scale, decimals: 2);
            _grOffX.Value = In(PixelateRanges.Offset, gr.OffsetX, decimals: 1);
            _grOffY.Value = In(PixelateRanges.Offset, gr.OffsetY, decimals: 1);
            _grJitter.Value = In(PixelateRanges.Jitter, gr.Jitter, 100, 0);
            _grAdjust.Value = In(PixelateRanges.ScaleAdjust, gr.ScaleAdjust, decimals: 2);
            _grLocal.IsChecked = gr.LocalCorrection;
            _grLocalShift.Value = In(PixelateRanges.LocalShift, gr.LocalShift, 100, 0);
            _grLocalBand.Value = In(PixelateRanges.LocalBand, gr.LocalBand, decimals: 0);
            _grLocalMinCell.Value = In(PixelateRanges.LocalMinCell, gr.LocalMinCell, decimals: 2);
            _grSource.SelectedIndex = Index(gr.Source);

            var sz = s.Size;
            _szMode.SelectedIndex = Index(sz.Mode);
            _szSize.Size = new PixelSize(Math.Clamp(sz.Width, 4, 1024), Math.Clamp(sz.Height, 4, 1024));
            _szSize.Linked = sz.KeepAspect;
            _szPad.Value = Math.Clamp(sz.Padding, 0, 64);
            _szFactor.Value = In(PixelateRanges.Factor, sz.Factor);

            var ds = s.Downsample;
            _dsMode.SelectedIndex = Index(ds.Mode);
            _dsBorder.Value = In(PixelateRanges.BorderFraction, ds.BorderFraction, 100, 0);
            _dsAlpha.Value = In(PixelateRanges.AlphaThreshold, ds.AlphaThreshold, 100, 0);
            _dsSnap.Value = In(PixelateRanges.SnapStep, ds.SnapStep, decimals: 0);

            var pal = s.Palette;
            _palMethod.SelectedIndex = Index(pal.Method);
            _palAuto.IsChecked = pal.Colors <= 0;
            if (pal.Colors > 0) _palColors.Value = In(PixelateRanges.Colors, pal.Colors, decimals: 0);
            int which = pal.ExistingName is { } name ? _palettes.FindIndex(p => p.Name == name) : -1;
            if (which >= 0) _palWhich.SelectedIndex = which;
            _palShared.IsChecked = pal.Shared;
            _palSource.SelectedIndex = Index(pal.ColorSource);
            _palEdge.Value = In(PixelateRanges.EdgeWeight, pal.EdgeWeight, decimals: 2);
            _palDither.SelectedIndex = DitherIndex(pal.Dither);
            _palSnap.IsChecked = pal.SnapOutline;
            _palDark.Value = In(PixelateRanges.OutlineDarkness, pal.OutlineDarkness, decimals: 2);
            _palDistance.SelectedIndex = Index(pal.ColorDistance);
            _palHueWeight.Value = In(PixelateRanges.HueWeight, pal.HueWeight, decimals: 2);
            _palDistinct.IsChecked = pal.KeepDistinctHues;
            _palShade.IsChecked = pal.PreferShadeFamily;
            _palHueChroma.Value = In(PixelateRanges.DistinctMinChroma, pal.DistinctMinChroma, decimals: 2);
            _palHueMin.Value = In(PixelateRanges.DistinctMinHue, pal.DistinctMinHue, decimals: 0);
            _palHueArea.Value = In(PixelateRanges.DistinctMinArea, pal.DistinctMinArea, decimals: 0);
            _palOkL.Value = In(PixelateRanges.OkLchMaxL, pal.OkLchMaxL, decimals: 3);
            _palOkC.Value = In(PixelateRanges.OkLchMaxC, pal.OkLchMaxC, decimals: 3);
            _palOkH.Value = In(PixelateRanges.OkLchMaxH, pal.OkLchMaxH, decimals: 1);
            _palRadius.Value = In(PixelateRanges.GroupRadius, pal.GroupRadius, decimals: 3);
            _excluded = pal.ExcludedColors;
            _pinned = pal.PinnedColors;

            var cl = s.Cleanup;
            _clOrphans.IsChecked = cl.RemoveOrphans;
            _clContrast.Value = (decimal)Math.Clamp(cl.OrphanMaxContrast, 0, 1);
            _clHoles.IsChecked = cl.FillHoles;
            _clOutline.SelectedIndex = Index(cl.Outline);
            _clJaggies.IsChecked = cl.ReduceJaggies;
            _clFit.SelectedIndex = Index(cl.OutlineFit);
            _clVecTol.Value = In(PixelateRanges.VectorTolerance, cl.VectorTolerance, decimals: 2);
            _clVecBlob.Value = In(PixelateRanges.VectorBlobCells, cl.VectorBlobCells, decimals: 0);
            _clVecClean.IsChecked = cl.VectorCleanLines;
            _clSourceOutline.IsChecked = cl.SourceOutline;
            _clVecCorner.Value = In(PixelateRanges.VectorCornerAngle, cl.VectorCornerAngle, decimals: 0);

            _coTemporal.IsChecked = s.Consistency.TemporalMajority;
            _coContrast.Value = (decimal)Math.Clamp(s.Consistency.MaxContrast, 0, 1);
        }
        finally
        {
            _loading = false;
        }
        UpdateEnabled();
    }

    private static Color32 PixelateColor(string hex) => Color32.TryParseHex(hex, out var c) ? c.WithAlpha(255) : Color32.Black;

    /// <summary>화면 값으로 만든 설정.</summary>
    public PixelateSettings ReadSettings()
    {
        double D(NumericUpDown n) => (double)n.NumValue();
        int I(NumericUpDown n) => (int)Math.Round(n.NumValue());
        // 기존 팔레트 색은 '기존 팔레트' 방식일 때만 쓰므로 그때만 담는다(다른 방식의 프리셋이 고른 팔레트 때문에 달라 보이지 않게).
        bool usePalette = At<PaletteMethod>(_palMethod) == PaletteMethod.Existing && _palettes.Count > 0 && _palWhich.SelectedIndex >= 0 && _palWhich.SelectedIndex < _palettes.Count;
        var chosen = usePalette ? _palettes[_palWhich.SelectedIndex] : default;
        return new PixelateSettings
        {
            Background = new BackgroundSettings
            {
                Mode = At<BackgroundMode>(_bgMode),
                Color = _bgColorValue.ToHex(),
                Tolerance = D(_bgTol),
                AutoTolerance = _bgAutoTol.On(),
                ConnectedOnly = _bgConnected.On(),
                KeepExistingAlpha = _bgKeepAlpha.On(),
                RemoveStickerBorder = _bgSticker.On(),
                KeepBackground = _bgKeep.On(),
                AlphaThreshold = I(_bgAlpha),
                RemoveSpecks = I(_bgSpecks),
            },
            Frames = new FrameSettings
            {
                Mode = At<FrameSplitMode>(_frMode),
                Columns = I(_frCols),
                Rows = I(_frRows),
                MergeSmallFraction = D(_frMerge) / 100,
                MergeDistance = I(_frMergeDist),
                Align = At<FrameAlign>(_frAlign),
                CommonCanvas = _frCommon.On(),
                ManualRegions = _manualRegions,
                // 원본 격자(움직이는 그림·영상의 프레임) 그대로 나누면 프레임마다 칸 그대로·같은 칸 크기
                SourceFrames = _input is { Frames: > 1 } source && _manualRegions is null && At<FrameSplitMode>(_frMode) == FrameSplitMode.Grid
                               && I(_frCols) == source.Columns && I(_frRows) == source.Rows ? source.Frames : 0,
            },
            Grid = new PixelGridSettings
            {
                Mode = At<GridMode>(_grMode),
                Scale = D(_grScale),
                OffsetX = D(_grOffX),
                OffsetY = D(_grOffY),
                Jitter = _grLock.On() ? 0 : D(_grJitter) / 100,
                ScaleAdjust = D(_grAdjust),
                LocalCorrection = _grLock.On() || _grLocal.On(),
                LocalShift = _grLock.On() ? 0.30 : D(_grLocalShift) / 100,
                LocalBand = _grLock.On() ? 1 : (int)D(_grLocalBand),
                LocalMinCell = _grLock.On() ? 4 : D(_grLocalMinCell),
                Source = At<ScaleSource>(_grSource),
            },
            Size = new SizeSettings
            {
                Mode = At<OutputSizeMode>(_szMode),
                Width = I(_szSize.WidthBox),
                Height = I(_szSize.HeightBox),
                KeepAspect = _szSize.Linked,
                Padding = I(_szPad),
                Factor = D(_szFactor),
            },
            Downsample = new DownsampleSettings
            {
                Mode = At<DownsampleMode>(_dsMode),
                BorderFraction = D(_dsBorder) / 100,
                AlphaThreshold = D(_dsAlpha) / 100,
                SnapStep = I(_dsSnap),
            },
            Palette = new PaletteSettings
            {
                Method = At<PaletteMethod>(_palMethod),
                Colors = _palAuto.On() ? 0 : I(_palColors),
                ExistingColors = usePalette ? [.. chosen.Colors.Where(c => c.A != 0).Select(c => c.WithAlpha(255).ToHex())] : [],
                ExistingName = usePalette ? chosen.Name : null,
                Shared = _palShared.On(),
                Dither = _palDither.SelectedIndex switch { 1 => PaletteDither.Bayer2, 2 => PaletteDither.Bayer4, _ => PaletteDither.None },
                SnapOutline = _palSnap.On(),
                ColorSource = At<PaletteColorSource>(_palSource),
                EdgeWeight = D(_palEdge),
                OutlineDarkness = D(_palDark),
                ColorDistance = At<ColorDistanceMode>(_palDistance),
                HueWeight = D(_palHueWeight),
                KeepDistinctHues = _palDistinct.On(),
                PreferShadeFamily = _palShade.On(),
                DistinctMinChroma = D(_palHueChroma),
                DistinctMinHue = D(_palHueMin),
                DistinctMinArea = D(_palHueArea),
                OkLchMaxL = D(_palOkL),
                OkLchMaxC = D(_palOkC),
                OkLchMaxH = D(_palOkH),
                GroupRadius = D(_palRadius),
                ExcludedColors = _excluded,
                PinnedColors = _pinned,
            },
            Cleanup = new CleanupSettings
            {
                RemoveOrphans = _clOrphans.On(),
                OrphanMaxContrast = D(_clContrast),
                FillHoles = _clHoles.On(),
                Outline = At<OutlineMode>(_clOutline),
                ReduceJaggies = _clJaggies.On(),
                OutlineFit = At<OutlineFit>(_clFit),
                VectorTolerance = D(_clVecTol),
                VectorBlobCells = D(_clVecBlob),
                VectorCleanLines = _clVecClean.On(),
                SourceOutline = _clSourceOutline.On(),
                VectorCornerAngle = D(_clVecCorner),
            },
            Consistency = new ConsistencySettings { TemporalMajority = _coTemporal.On(), MaxContrast = D(_coContrast) },
        };
    }

    /// <summary>
    /// 방식(고르기 상자)에 해당하지 않는 칸은 숨기고, 체크로 켜고 끄는 하위 칸은 보인 채 끈다(<see cref="Applies"/>).
    /// </summary>
    private void UpdateEnabled()
    {
        var bg = At<BackgroundMode>(_bgMode);
        Applies(bg == BackgroundMode.PickColor, _bgColor);
        Applies(bg != BackgroundMode.None, _bgTol, _bgAutoTol, _bgConnected, _bgSticker, _bgKeep);
        Applies(bg == BackgroundMode.Auto, _bgKeepAlpha);
        _bgTol.IsEnabled = !_bgAutoTol.On();
        var fr = At<FrameSplitMode>(_frMode);
        Applies(fr == FrameSplitMode.Grid, _frCols, _frRows);
        Applies(fr == FrameSplitMode.Auto, _frMerge, _frMergeDist);
        bool manual = At<GridMode>(_grMode) == GridMode.Manual;
        Applies(manual, _grScale, _grOffX, _grOffY);
        Applies(!manual, _grJitter, _grAdjust, _grSource);
        // 외곽선 맞추기(7. 정리)가 "크기를 줄여서"면 칸 크기 기준은 외곽선 두께로 정해진다 — 다른 칸의 설정이라 숨기지 않고 끈다.
        _grSource.IsEnabled = At<OutlineFit>(_clFit) != OutlineFit.Shrink;
        var sz = At<OutputSizeMode>(_szMode);
        Applies(sz == OutputSizeMode.FixedSize, _szSize);
        Applies(sz == OutputSizeMode.ScaleFactor, _szFactor);
        var pm = At<PaletteMethod>(_palMethod);
        Applies(pm is PaletteMethod.KMeans or PaletteMethod.MedianCut, _palColors, _palAuto);
        _palColors.IsEnabled = !_palAuto.On();
        Applies(pm == PaletteMethod.Existing, _palWhich);
        _palWhich.IsEnabled = _palettes.Count > 0;
        bool extracts = pm is PaletteMethod.KMeans or PaletteMethod.MedianCut or PaletteMethod.OkLch or PaletteMethod.DistanceGroups;
        Applies(extracts, _palShared, _palSource, _palDistinct, _palHueChroma, _palHueMin, _palHueArea);
        Applies(pm == PaletteMethod.OkLch, _palOkL, _palOkC, _palOkH);
        Applies(pm == PaletteMethod.DistanceGroups, _palRadius);
        Applies(extracts && At<PaletteColorSource>(_palSource) == PaletteColorSource.Original, _palEdge);
        bool reduces = pm != PaletteMethod.KeepOriginal;
        Applies(reduces, _palDither, _palDitherKeep, _palDistance, _palShade);
        Applies(reduces && At<ColorDistanceMode>(_palDistance) == ColorDistanceMode.OkLchHue, _palHueWeight);
        _palDark.IsEnabled = _palSnap.On();
        _palHueChroma.IsEnabled = _palHueMin.IsEnabled = _palHueArea.IsEnabled = _palDistinct.On();
        _clContrast.IsEnabled = _clOrphans.On();
        Applies(At<OutlineFit>(_clFit) == OutlineFit.Vector, _clVecTol, _clVecBlob, _clVecClean, _clVecCorner);
        _clVecCorner.IsEnabled = _clVecClean.On();
        _coContrast.IsEnabled = _coTemporal.On();
        Applies(At<ColorDistanceMode>(_crDistance) == ColorDistanceMode.OkLchHue, _crLightWeight, _crChromaWeight, _crHueWeight);
        _crTargetColors.IsEnabled = _crTargetStrict.IsEnabled = !_crTargetAuto.On(); // 자동이면 색 수를 점수에서 보지 않는다.
        // 대표 색·묶음 범위·가운데 가중은 칸끼리일 때만, 묶음 범위는 우세 색 묶음일 때만.
        bool cellJudge = _crFidelity.SelectedIndex != 1;
        Applies(cellJudge, _crCellRef, _crCenter);
        Applies(cellJudge && _crCellRef.SelectedIndex != 1, _crGroupRadius);
        // 팔레트 칸을 최적화할 때만 뜻이 있다.
        _palMethodKeep.IsEnabled = _palDitherKeep.IsEnabled = _sectionToggles.TryGetValue(OptimizeSection.Palette, out var palToggle) && palToggle.On();
        // 줄별 칸 맞추기에서는 격자값을 고정해 다른 항목만 최적화한다.
        _grFirst.IsEnabled = !_grLock.On();
        if (_sectionToggles.TryGetValue(OptimizeSection.Grid, out var gridToggle)) gridToggle.IsEnabled = !_grFirst.On() && !_grLock.On();
        _grLocal.IsEnabled = _grJitter.IsEnabled = !_grLock.On();
        _grLocalShift.IsEnabled = _grLocalBand.IsEnabled = _grLocalMinCell.IsEnabled = _grLocal.On() && !_grLock.On();
        SyncQuickSettings();
        ShowSampledFrames();
        SyncBarBackground();
    }

    /// <summary>
    /// 지금 방식에 해당하는 칸만 보인다(해당하지 않는 칸이 설정 칸을 채우지 않게). 칸 바로 앞 이름표도 함께 숨기고,
    /// 줄(<see cref="Ui.Row"/>)에 이름표 말고 보이는 칸이 없으면 줄도 숨긴다.
    /// </summary>
    private static void Applies(bool applies, params Control[] controls)
    {
        foreach (var c in controls)
        {
            c.IsVisible = applies;
            if (c.Parent is not StackPanel { Orientation: Orientation.Horizontal } row) continue;
            int i = row.Children.IndexOf(c);
            if (i > 0 && row.Children[i - 1] is TextBlock label) label.IsVisible = applies;
            row.IsVisible = row.Children.Any(x => x.IsVisible && x is not TextBlock);
        }
    }

    /// <summary>간편 설정을 4단계·6단계 칸(설정)과 고른 결과에 맞춘다(간편 설정 이벤트는 무시).</summary>
    private void SyncQuickSettings()
    {
        var mode = At<OutputSizeMode>(_szMode);
        bool auto = mode != OutputSizeMode.FixedSize;
        if (auto) _quickAutoMode = mode;
        _barSyncing = true;
        try
        {
            _quickAuto.IsChecked = auto;
            _szAuto.IsChecked = auto;
            _quickSize.Linked = _szSize.Linked;
            var (qw, qh) = (_quickSize.WidthBox, _quickSize.HeightBox);
            qw.IsEnabled = qh.IsEnabled = _quickSize.LinkButton.IsEnabled = !auto;
            // 가로를 넣을 때 사슬로 세로가 잠깐 따라 바뀌어도 바로 세로를 넣으므로 결과는 같다.
            if (auto)
            {
                // 자동: 고른 결과의 실제 크기(4~1024 밖일 수도 있어 범위를 넓힘), 결과가 없으면 비움.
                var size = _selected?.Result.Size;
                qw.Minimum = qh.Minimum = 0;
                qw.Maximum = qh.Maximum = int.MaxValue;
                qw.Value = size is { Width: > 0 } s ? s.Width : null;
                qh.Value = size is { Height: > 0 } t ? t.Height : null;
            }
            else
            {
                qw.Minimum = qh.Minimum = _szSize.WidthBox.Minimum;
                qw.Maximum = qh.Maximum = _szSize.WidthBox.Maximum;
                qw.Value = _szSize.WidthBox.Value;
                qh.Value = _szSize.HeightBox.Value;
            }
            // 6단계와 같은 값·켜짐(팔레트 방식에 따라 꺼짐).
            _quickShared.IsChecked = _palShared.On();
            _quickShared.IsEnabled = _palShared.IsVisible;
            // 0. 최적화 기준과 같은 목표 색 수·자동·강제(자동이면 숫자·강제는 꺼짐).
            _quickTargetColors.Value = _crTargetColors.Value;
            _quickTargetAuto.IsChecked = _crTargetAuto.On();
            _quickTargetStrict.IsChecked = _crTargetStrict.On();
            _quickTargetColors.IsEnabled = _crTargetColors.IsEnabled;
            _quickTargetStrict.IsEnabled = _crTargetStrict.IsEnabled;
            _quickSampleFrames.Value = _crSampleFrames.Value;
        }
        finally
        {
            _barSyncing = false;
        }
    }

    /// <summary>
    /// 원본 보기에서 자동 최적화가 뽑아서 찾을 프레임(<see cref="PixelateOptimizer.SampleIndices"/> — 적용한 나누기 자리 기준, 엔진과 같은 규칙)의 테두리를 노랗게.
    /// 뽑을 수가 0이거나 프레임이 그보다 많지 않으면 모두 파랑.
    /// </summary>
    private void ShowSampledFrames()
    {
        int samples = (int)_crSampleFrames.NumValue();
        int count = 0;
        if (_appliedFrames?.ManualRegions is { } regions)
            count = _appliedFrames.SourceFrames > 0 ? Math.Min(_appliedFrames.SourceFrames, regions.Count) : regions.Count;
        _sourceView.SetSampled(samples > 0 && count > samples ? PixelateOptimizer.SampleIndices(count, samples) : []);
    }

    /// <summary>간편 설정의 배경 지우기를 1단계 배경 방식에 맞추고(그 이벤트는 무시), 켜져 있으면 원본 보기에 배경을 지운 모습을 보인다.</summary>
    private void SyncBarBackground()
    {
        var mode = At<BackgroundMode>(_bgMode);
        bool on = mode != BackgroundMode.None;
        if (on) _barBgMode = mode;
        _barSyncing = true;
        try
        {
            _quickBg.IsChecked = on;
        }
        finally
        {
            _barSyncing = false;
        }
        _sourceView.ShowAlt = on;
    }

    /// <summary>간편 설정: 줄·열마다 칸 경계를 따로 맞추되 각 칸 크기와 경계 이동을 최대 30%로 제한한다.</summary>
    private void QuickRowFitChanged()
    {
        if (_loading || _barSyncing) return;
        _loading = true;
        try
        {
            if (_grLock.On())
            {
                _grJitter.Value = 0;
                _grLocal.IsChecked = true;
                _grLocalShift.Value = 30;
                _grLocalBand.Value = 1;
                _grLocalMinCell.Value = 4;
            }
            else _grLocal.IsChecked = false;
        }
        finally { _loading = false; }
        Changed();
    }

    /// <summary>간편 설정의 배경 지우기를 바꿈: 켜면 마지막으로 쓴 지우는 방식(처음은 자동), 끄면 지우지 않음 — 1단계 배경 방식에 적는다(정리하기를 눌러야 결과에 반영).</summary>
    private void BarBackgroundChanged()
    {
        if (_barSyncing) return;
        _bgMode.SelectedIndex = Index(_quickBg.On() ? _barBgMode : BackgroundMode.None);
    }

    /// <summary>간편 설정의 "자동"을 바꿈: 켜면 마지막 자동 방식(칸 크기대로·배율), 끄면 지금 보이는 결과 크기에서 시작하는 고정 크기.</summary>
    private void QuickAutoChanged()
    {
        if (_barSyncing) return;
        if (_quickAuto.On())
        {
            _szMode.SelectedIndex = Index(_quickAutoMode);
            return;
        }
        if (_selected?.Result.Size is { Width: > 0, Height: > 0 } size)
        {
            _loading = true;
            _szSize.Size = new PixelSize(Math.Clamp(size.Width, 4, 1024), Math.Clamp(size.Height, 4, 1024));
            _loading = false;
        }
        _szMode.SelectedIndex = Index(OutputSizeMode.FixedSize);
    }

    /// <summary>
    /// 간편 설정의 가로·세로를 바꿈(고정 크기일 때): 고친 쪽을 4단계 칸에 적는다. 사슬이 켜져 있으면 간편 설정 칸이 이미
    /// 다른 쪽을 지금 결과(없으면 원본) 비율대로 맞췄으므로(<see cref="AspectRatio"/>) 그 값도 함께 적는다.
    /// </summary>
    private void QuickSizeChanged(bool width)
    {
        if (_barSyncing || _quickAuto.On()) return;
        var (qw, qh) = (_quickSize.WidthBox, _quickSize.HeightBox);
        if ((width ? qw : qh).Value is null) return;
        var size = _szSize.Size;
        bool linked = _quickSize.Linked;
        int w = (width || linked) && qw.Value is { } a ? (int)Math.Round(a) : size.Width;
        int h = (!width || linked) && qh.Value is { } b ? (int)Math.Round(b) : size.Height;
        _loading = true;
        _szSize.Size = new PixelSize(w, h);
        _loading = false;
        Changed();
    }

    /// <summary>사슬(비율 유지)이 지킬 가로 ÷ 세로: 고른 결과 크기, 없으면 원본 그림 크기(둘 다 없으면 null = 따라 바꾸지 않음).</summary>
    private double? AspectRatio()
    {
        if (_selected?.Result.Size is { Width: > 0, Height: > 0 } s) return s.Width / (double)s.Height;
        if (_input is { Image: { Width: > 0, Height: > 0 } img }) return img.Width / (double)img.Height;
        return null;
    }

    /// <summary>값이 바뀜(불러오는 중이 아니면): 켜고 끌 칸을 맞추고 저장 단추 색을 맞춘다. 다시 돌리지 않는다 — '정리하기'를 눌러야 돈다.</summary>
    private void Changed()
    {
        if (_loading) return;
        _panelEdited = true;
        SetRunPending(true);
        UpdateEnabled();
        UpdateSaveState();
    }

    /// <summary>준비·최적화에는 화면의 미적용 나누기 값 대신 마지막으로 적용한 슬롯을 사용한다.</summary>
    private PixelateSettings WithAppliedFrames(PixelateSettings settings)
        => _appliedFrames is { } applied
            ? settings with { Frames = applied with { Align = settings.Frames.Align, CommonCanvas = settings.Frames.CommonCanvas } }
            : settings;

    private void ApplyFrameSplit()
    {
        if (_input is null) return;
        _manualRegions = null;
        _appliedFrames = null;
        _prepared = null;
        RefreshOutline();
        UpdateSaveState();
        Rerun();
    }

    private void ResetManualFrames()
    {
        if (_loading || _manualRegions is null) return;
        _manualRegions = null;
        UpdateSaveState();
    }

    private void OnFrameEdited(int index, Rectangle rectangle)
    {
        if (_prepared is null || _appliedFrames?.ManualRegions is not { } active || index < 0 || index >= active.Count) return;
        // 편집 기준은 후보의 잘린 칸이 아닌 화면에 보이는 적용 슬롯이다.
        var slots = active.ToArray();
        slots[index] = new FrameSlot(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);
        _manualRegions = slots;
        _appliedFrames = _appliedFrames with { ManualRegions = slots };
        UpdateSaveState();
        Rerun();
    }

    /// <summary>고친 외곽선을 <paramref name="src"/>에 붙인다(크기가 다른 준비 결과면 뗀다). 작업 스레드에서도 부른다.</summary>
    private PixelateSource WithOutlineEdits(PixelateSource src)
    {
        var edits = _outlineEdits;
        src.OutlineEdits = edits is not null && edits.Width == src.Cleaned.Width && edits.Height == src.Cleaned.Height ? edits : null;
        return src;
    }

    /// <summary>고친 외곽선을 준비한 모든 원본에 붙이고 지우기 단추·원본 보기의 외곽선을 맞춘다.</summary>
    private void ApplyOutlineEdits()
    {
        lock (_sources)
            foreach (var s in _sources) WithOutlineEdits(s);
        _outlineReset.IsEnabled = _outlineEdits is not null;
        RefreshOutline();
    }

    /// <summary>
    /// 원본 보기의 붓질 하나(<see cref="ZoomImageView.OutlinePainted"/>): 보이는 준비 결과 크기의 고친 외곽선에 칠해 담고 모든 준비 결과에 붙인다.
    /// 결과는 바로 다시 돌리지 않는다 — 정리하기를 눌러야 바뀐다(상태 글로 알림).
    /// </summary>
    private void OnOutlinePainted(IReadOnlyList<(int X, int Y)> centers, int radius, sbyte value)
    {
        if (_prepared is not { } src) return;
        int width = src.Cleaned.Width, height = src.Cleaned.Height;
        var basis = _outlineEdits is { } old && old.Width == width && old.Height == height ? old : OutlineEdits.Empty(width, height);
        var edits = basis.Paint(centers, radius, value);
        _outlineEdits = edits.IsEmpty ? null : edits;
        ApplyOutlineEdits();
        _status.Text = UiStrings.Pixelate_OutlineEdited;
    }

    /// <summary>'외곽선 고친 것 모두 지우기': 자동으로 찾은 외곽선으로 되돌린다(정리하기를 눌러야 결과에 반영).</summary>
    private void ResetOutlineEdits()
    {
        if (_outlineEdits is null) return;
        _outlineEdits = null;
        ApplyOutlineEdits();
        _status.Text = UiStrings.Pixelate_OutlineEdited;
    }

    /// <summary>
    /// 원본 보기의 외곽선(붓이 켜 있을 때): 보이는 준비 결과에서 자동 외곽선과 고친 것까지의 외곽선(원본에서 잰 외곽선 밝기 — <see cref="PixelateSource.OutlineLightness"/>,
    /// 설정의 외곽선 밝기와 상관없음)을 뒤에서 구해(준비 결과가 기억해 둠) 겹쳐 그린다. 붓이 꺼져 있거나 준비 결과가 없으면 지운다. 늦게 끝난 옛 계산은 버린다.
    /// </summary>
    private void RefreshOutline()
    {
        int gen = ++_outlineGen;
        if (!_outlineEdit.On() || _prepared is not { } src)
        {
            _sourceView.SetOutline(null, null, 0, 0);
            return;
        }
        WithOutlineEdits(src);
        Task.Run(() =>
        {
            var auto = src.AutoOutline();
            var mask = src.Outline();
            Dispatcher.UIThread.Post(() =>
            {
                if (gen == _outlineGen && ReferenceEquals(_prepared, src))
                    _sourceView.SetOutline(auto, mask, src.Cleaned.Width, src.Cleaned.Height);
            });
        });
    }

    // ───────────── 후보 만들기 ─────────────

    /// <summary>
    /// 원본을 준비하고(배경 지우기·프레임 나누기·격자 찾기 — <see cref="OnPrepared"/>) 후보 줄을 새로 채운다: '불러오면 자동 최적화'가 기다리면 자동 최적화,
    /// 아니면 체크한 프리셋을 저장한 설정 그대로 한 번씩(<see cref="StartLineup"/>). 원본을 넣거나 바꿀 때·프레임 나누기를 적용할 때 부른다.
    /// <paramref name="lineup"/>이 false면(원본을 넣을 때 '불러오면 자동 최적화'가 꺼져 있음) 준비만 하고 아무것도 돌리지 않는다 — 후보 줄은 체크한 프리셋의
    /// '돌리지 않음' 칸만 남고, 정리하기·자동 최적화·칸 우클릭 '이 프리셋만 돌리기'로 돌린다.
    /// </summary>
    private void Rerun(bool lineup = true)
    {
        if (_input is not { } input) return;
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        int gen = ++_generation;
        var settings = WithAppliedFrames(ReadSettings());
        StopOptimize();
        _candidates.Clear();
        _optimized.Clear();
        _optGraph.Clear();
        _optGraph.IsVisible = false;
        UpdateContinueButton();
        RebuildTiles();
        _userPicked = false;
        _status.Text = UiStrings.Pixelate_Opt_Preparing;
        var image = input.Image;
        Task.Run(() =>
        {
            try
            {
                var src = SourceFor(image, settings);
                cts.Token.ThrowIfCancellationRequested();
                var auto = settings.Grid with { Mode = GridMode.Auto, ScaleAdjust = 0, Source = Pixelator.ScaleSourceFor(settings) };
                var detected = src.Split.Frames.Count == 0 ? null : Pixelator.DetectGrid(src, auto, settings.Palette.OutlineDarkness);
                var estimate = src.Split.Frames.Count == 0 ? default : src.EstimatedScale(-1, auto.Jitter, auto.Source, settings.Palette.OutlineDarkness);
                var fit = settings.Cleanup.OutlineFit;
                Dispatcher.UIThread.Post(() =>
                {
                    if (gen != _generation) return;
                    OnPrepared(src, detected, estimate, fit);
                    if (src.Split.Frames.Count == 0)
                    {
                        _autoOptimizePending = false;
                        _status.Text = UiStrings.Pixelate_Status_NoSprite;
                        return;
                    }
                    if (lineup) StartLineup();
                    else _status.Text = UiStrings.Pixelate_Status_NotRun;
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException or AggregateException)
            {
                var message = ex is AggregateException agg ? agg.Flatten().InnerExceptions[0].Message : ex.Message;
                Dispatcher.UIThread.Post(() => { if (gen == _generation) { _autoOptimizePending = false; _status.Text = UiStrings.FormatPixelate_Status_Error(message: message); } });
            }
        });
    }

    /// <summary>
    /// 원본을 준비한 뒤 처음 후보 줄: '불러오면 자동 최적화'가 기다리면 체크한 프리셋을 모두 최적화하고, 아니면 체크한 프리셋을 저장한 설정 그대로 한 번씩 돌려
    /// 프리셋마다 칸 하나("설정 그대로")로 채운다. 체크한 프리셋이 없으면 지금 왼쪽 설정 하나("지금 설정").
    /// </summary>
    private void StartLineup()
    {
        if (_autoOptimizePending)
        {
            _autoOptimizePending = false;
            StartOptimize();
            return;
        }
        var runs = _opt.OptimizePresets.Where(p => p.Enabled).Select(p => SavedRun(p) with { Target = null, AsIs = true }).ToList();
        if (runs.Count == 0)
        {
            var panel = PanelPreset();
            panel.Name = UiStrings.Pixelate_CurrentSettings;
            runs.Add(new PresetRun(panel, panel.Name, _current, null, WithAppliedFrames(ReadSettings()), Modified: true, AsIs: true));
        }
        StartOptimize(runs, single: false);
    }

    private void OnPrepared(PixelateSource src, GridFit? detected, ScaleEstimate estimate, OutlineFit fit)
    {
        _prepared = src;
        _appliedFrames ??= src.FrameSettings with { ManualRegions = src.Split.Frames.Select(f =>
        {
            var r = f.Slot;
            return new FrameSlot(r.X, r.Y, r.Width, r.Height);
        }).ToArray() };
        _detected = detected;
        _sourceView.SetImage(_input!.Image, src.Cleaned);
        RefreshOutline();
        _sourceView.SetFrames(_appliedFrames.ManualRegions!.Select(r => new Rectangle(r.X, r.Y, r.Width, r.Height)).ToArray());
        ShowSampledFrames();
        _bgInfo.Text = src.Background.UsedAlpha
            ? UiStrings.Pixelate_Bg_InfoAlpha
            : UiStrings.FormatPixelate_Bg_InfoColor(color: src.Background.Color?.ToHex() ?? "", tolerance: src.Background.Tolerance.ToString("0.#", CultureInfo.CurrentCulture));
        _frInfo.Text = UiStrings.FormatPixelate_Frames_Info(count: _appliedFrames.ManualRegions!.Count);
        _grInfo.Text = detected is null ? "" : UiStrings.FormatPixelate_Grid_Info(
            scale: detected.DetectedScale.ToString("0.##", CultureInfo.CurrentCulture),
            x: detected.Offset.X.ToString("0.#", CultureInfo.CurrentCulture),
            y: detected.Offset.Y.ToString("0.#", CultureInfo.CurrentCulture),
            confidence: Math.Round(detected.Confidence * 100))
            + "\n" + SourcesInfo(estimate)
            + (fit == OutlineFit.Shrink && estimate.Outline > 0 && !estimate.Exact && _grMode.SelectedIndex == Index(GridMode.Auto)
                ? "\n" + (estimate.ThinOutline ? UiStrings.FormatPixelate_Grid_ShrinkThinOutline(
                    outline: estimate.Outline.ToString("0.##", CultureInfo.CurrentCulture),
                    scale: detected.DetectedScale.ToString("0.##", CultureInfo.CurrentCulture)) : UiStrings.FormatPixelate_Grid_ShrinkInfo(
                    outline: estimate.Outline.ToString("0.##", CultureInfo.CurrentCulture),
                    scale: detected.DetectedScale.ToString("0.##", CultureInfo.CurrentCulture)))
                : "")
            + (fit is OutlineFit.Thin or OutlineFit.Vector ? DoubleOutlineHint(estimate) : "");
    }

    /// <summary>
    /// 세 방식의 칸 크기와 경계 일치, 고른 쪽과 까닭: 예) "색 경계 5.75px(26%) · 외곽선 24.75px(33%) · 덩어리 경계 19px(33%) → 외곽선 두께(경계 일치 33%)",
    /// 자동에서 덩어리 간격이 뚜렷해 바로 골랐으면 "→ 덩어리 경계(덩어리 간격이 뚜렷함 95%)". 깨끗한 그림의 정확한 정수 배면 그것을 고른 쪽으로.
    /// </summary>
    private static string SourcesInfo(ScaleEstimate e)
    {
        var ci = CultureInfo.CurrentCulture;
        string Px(double v) => v > 0 ? v.ToString("0.##", ci) : "-";
        string Pct(double v, double scale) => scale > 0 ? Math.Round(v * 100).ToString(ci) : "-";
        string reason;
        if (e.Exact) reason = e.Noisy ? UiStrings.FormatPixelate_Grid_ChosenNoisyExact(scale: Px(e.Scale)) : UiStrings.FormatPixelate_Grid_ChosenExact(scale: Px(e.Scale));
        else
        {
            string chosen = e.Used switch
            {
                ScaleSource.Outline => UiStrings.Pixelate_Grid_SourceOutline,
                ScaleSource.ColorEdges => UiStrings.Pixelate_Grid_SourceEdges,
                ScaleSource.EdgeLines => UiStrings.Pixelate_Grid_SourceBlocks,
                _ => "-",
            };
            reason = e.ClearBlocks
                ? UiStrings.FormatPixelate_Grid_ReasonClear(chosen: chosen, fit: Math.Round(e.BlocksFit * 100).ToString(ci))
                : UiStrings.FormatPixelate_Grid_ReasonMatch(chosen: chosen, match: e.Used == ScaleSource.Auto ? "-" : Math.Round(e.Match * 100).ToString(ci));
        }
        return UiStrings.FormatPixelate_Grid_Sources(
            edges: Px(e.Edges), edgesMatch: Pct(e.EdgesMatch, e.Edges),
            outline: Px(e.Outline), outlineMatch: Pct(e.OutlineMatch, e.Outline),
            blocks: Px(e.Blocks), blocksMatch: Pct(e.BlocksMatch, e.Blocks),
            reason: reason)
            + (e.MaxScale > 0 ? "\n" + UiStrings.FormatPixelate_Grid_Cap(cap: Px(e.MaxScale), cells: GridDetector.MinSpriteCells) : "");
    }

    /// <summary>칸 크기 기준 이름('칸 크기 기준' 목록과 같은 글).</summary>
    private static string SourceName(ScaleSource s) => s switch
    {
        ScaleSource.Outline => UiStrings.Pixelate_Grid_SourceOutline,
        ScaleSource.ColorEdges => UiStrings.Pixelate_Grid_SourceEdges,
        ScaleSource.EdgeLines => UiStrings.Pixelate_Grid_SourceBlocks,
        _ => UiStrings.Pixelate_Grid_SourceAuto,
    };

    /// <summary>실패한 결과의 까닭(<see cref="PixelateFailure"/>) — 대화상자와 AI 그리기 도구가 함께 쓴다.</summary>
    internal static string FailureReason(PixelateFailure f) => f switch
    {
        PixelateFailure.Empty => UiStrings.Pixelate_Failure_Empty,
        PixelateFailure.NearlyEmpty => UiStrings.Pixelate_Failure_NearlyEmpty,
        PixelateFailure.OneColor => UiStrings.Pixelate_Failure_OneColor,
        _ => UiStrings.Pixelate_Failure_TooSmall,
    };

    /// <summary>실패한 결과면 까닭과 칸 크기, 다른 어림으로 다시 정리한 결과면 그 안내, 아니면 null.</summary>
    private static string? FailureNote(PixelateResult r)
    {
        var ci = CultureInfo.CurrentCulture;
        if (r.Failed) return UiStrings.FormatPixelate_Result_Failed(reason: FailureReason(r.Failure), scale: r.DetectedScale.ToString("0.##", ci));
        return r.RetriedFrom > 0
            ? UiStrings.FormatPixelate_Result_Retried(from: r.RetriedFrom.ToString("0.##", ci), scale: r.DetectedScale.ToString("0.##", ci))
            : null;
    }

    /// <summary>외곽선 두께가 쓴 칸 크기의 2배 이상(정수배 근처)이면 "외곽선이 n픽셀 두께" 안내(앞에 줄바꿈), 아니면 빈 글.</summary>
    private static string DoubleOutlineHint(ScaleEstimate e)
    {
        if (e.Outline <= 0 || e.Scale <= 0) return "";
        double ratio = e.Outline / e.Scale;
        int n = (int)Math.Round(ratio);
        return n >= 2 && Math.Abs(ratio - n) <= 0.3 ? "\n" + UiStrings.FormatPixelate_Grid_DoubleOutline(thickness: n) : "";
    }

    private static string FitName(OutlineFit f) => f switch
    {
        OutlineFit.Shrink => UiStrings.Pixelate_Fit_Shrink,
        OutlineFit.Thin => UiStrings.Pixelate_Fit_Thin,
        OutlineFit.Vector => UiStrings.Pixelate_Fit_Vector,
        _ => UiStrings.Pixelate_Fit_Off,
    };

    /// <summary>
    /// 후보 줄을 다시 그린다: 하나만 돌리는데 같은 이름 칸이 없으면 맨 앞에 그 이름의 빈 칸(<see cref="_singlePending"/>), 후보 칸들, 모든 프리셋을 돌리는 중이면
    /// 아직 안 끝난 프리셋 칸(<see cref="_optPending"/>), 마지막에 체크했지만 아직 칸이 없는 프리셋의 빈 칸(<see cref="IdlePresets"/> — "돌리지 않음").
    /// 도는 칸(<see cref="_runningName"/>)은 테두리를 노란 선이 돈다(<see cref="MarkRunning"/>).
    /// </summary>
    private void RebuildTiles()
    {
        _tiles.Children.Clear();
        _optRunningMarker = null;
        if (_singlePending is { } fresh) _tiles.Children.Add(Pending(fresh, running: true));
        for (int i = 0; i < _candidates.Count; i++)
        {
            var c = _candidates[i];
            var optimized = _optimized.GetValueOrDefault(c);
            var tile = new CandidateTile(c, ReferenceEquals(c, _selected), optimized?.Name ?? UiStrings.Pixelate_CurrentSettings,
                optimized is null ? null : OptimizeMarker(optimized, c.Score.Total));
            PopupMenus.Attach(tile, () => CandidateMenu(c, optimized));
            tile.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed) return;
                // 다시 돌리는 중인 칸: 지금까지의 1위를 본다(설정은 불러오지 않음).
                if (tile.IsRunning)
                {
                    WatchLive();
                    return;
                }
                // 고른 후보의 설정을 왼쪽에 불러온다(손으로 고친 값이 남아 있으면 먼저 저장할지 묻고, 취소면 고르지 않음).
                if (_panelEdited && !AskSaveChanges()) return;
                LoadCandidatePanel(c);
                _userPicked = true;
                _watchingLive = false;
                Select(c);
                _tutorialTileClicks++;
            };
            tile.DoubleTapped += (_, _) =>
            {
                if (tile.IsRunning) return;
                Select(c);
                Apply(c, newDocument: false);
                Close(DialogResult.OK);
            };
            _tiles.Children.Add(tile);
        }
        // 모든 프리셋을 돌리는 중: 아직 안 끝난 프리셋도 이름 칸으로 자리를 잡아 둔다(첫 칸 = 도는 중).
        if (_optPending is { } pending)
            for (int i = 0; i < pending.Count; i++)
                _tiles.Children.Add(Pending(pending[i], running: i == 0));
        // 체크했지만 아직 칸이 없는 프리셋: 처음부터 자리를 잡아 두고 우클릭으로 그 프리셋만 돌린다.
        foreach (var preset in IdlePresets())
            _tiles.Children.Add(Idle(preset));
        MarkRunning();
    }

    /// <summary>결과가 아직 없는 프리셋 칸(도는 칸이면 누르면 지금까지의 1위를 봄 — <see cref="WatchLive"/>).</summary>
    private PendingTile Pending(string name, bool running, bool idle = false)
    {
        var tile = new PendingTile(name, RunningMarkerText(running, idle)) { Idle = idle };
        tile.PointerPressed += (_, e) =>
        {
            if (tile.IsRunning && e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed) WatchLive();
        };
        return tile;
    }

    /// <summary>
    /// 체크했지만 후보 줄에 아직 칸이 없는 프리셋(목록 순서): 같은 이름의 후보 칸, 모든 프리셋을 돌리는 중의 대기 칸, 하나만 돌릴 때 맨 앞에 만드는 빈 칸이 없는 것.
    /// </summary>
    private IEnumerable<OptimizePreset> IdlePresets() => _opt.OptimizePresets.Where(p => p.Enabled
        && p.Name != _singlePending
        && _optPending?.Contains(p.Name) != true
        && !_candidates.Any(c => _optimized.TryGetValue(c, out var o) && o.Name == p.Name));

    /// <summary>
    /// 아직 돌리지 않은 체크한 프리셋 칸: "돌리지 않음". 누르면 그 프리셋을 왼쪽에 불러오고 칸을 고른 것으로 보인다(결과가 없으니 미리보기는 그대로),
    /// 우클릭 '이 프리셋만 돌리기'(<see cref="SavedRun"/> — 첫 준비가 끝나고 돌지 않을 때만).
    /// 그 프리셋 하나만 돌리는 동안에는 이 칸이 도는 칸이 되고, 끝나면 결과가 후보 칸 끝(이 칸 자리)에 들어간다.
    /// </summary>
    private PendingTile Idle(OptimizePreset preset)
    {
        bool running = _optCts is not null && _singlePending is null && preset.Name == _runningName;
        var tile = Pending(preset.Name, running, idle: true);
        PopupMenus.Attach(tile, () => [MenuCommand(UiStrings.Pixelate_Opt_RunPreset, VectorIcon.Sparkles, () =>
        {
            if (_optCts is null && _appliedFrames is not null && _opt.OptimizePresets.Contains(preset)) StartOptimize([SavedRun(preset)], single: true);
        }, _optCts is null && _appliedFrames is not null)]);
        tile.PointerPressed += (_, e) =>
        {
            if (tile.IsRunning || !e.GetCurrentPoint(tile).Properties.IsLeftButtonPressed) return;
            int index = _opt.OptimizePresets.IndexOf(preset);
            if (index < 0) return;
            // 프리셋 줄에서 고른 것과 같다(저장하지 않은 변경은 먼저 묻고, 취소면 고르지 않음).
            _preset.SelectedIndex = index;
            if (!ReferenceEquals(_current, preset)) return;
            _idlePicked = preset.Name;
            _watchingLive = false;
            MarkSelectedTiles();
        };
        return tile;
    }

    /// <summary>빈 칸 아래 글: 도는 칸이면 "최적화 중(점수)"(진행마다 바꿈 — <see cref="_optRunningMarker"/>), 아직 돌리지 않은 프리셋이면 "돌리지 않음", 아니면 "대기".</summary>
    private TextBlock RunningMarkerText(bool running, bool idle = false)
    {
        var marker = new TextBlock
        {
            Text = running ? RunningMarker() : idle ? UiStrings.Pixelate_Opt_Marker_NotRun : UiStrings.Pixelate_Opt_Marker_Waiting,
            Foreground = running ? AppTheme.AccentBrush : AppTheme.DimTextBrush,
            FontSize = AppTheme.SmallFontSize,
            FontWeight = running ? FontWeight.Bold : FontWeight.Normal,
        };
        if (running) _optRunningMarker = marker;
        return marker;
    }

    /// <summary>
    /// 도는 칸(이름이 <see cref="_runningName"/>인 후보 칸 또는 빈 칸)만 노란 선이 돌게 표시하고, 도는 칸이 있으면 선 시계를 켜고 없으면 끈다
    /// (테두리는 고른 칸 파랑·보통 회색 그대로).
    /// </summary>
    private void MarkRunning()
    {
        bool any = false;
        foreach (var tile in _tiles.Children.OfType<TileBase>())
        {
            string? name = tile is CandidateTile ct ? _optimized.GetValueOrDefault(ct.Candidate)?.Name : ((PendingTile)tile).PresetName;
            tile.IsRunning = _runningName is not null && (_runningTile is { } selectedTile
                ? tile is CandidateTile selectedCandidate && ReferenceEquals(_optimized.GetValueOrDefault(selectedCandidate.Candidate), selectedTile)
                : name == _runningName && (tile is PendingTile || _singlePending is null));
            any |= tile.IsRunning;
            if (_watchingLive) tile.IsSelected = tile.IsRunning;
            if (tile is PendingTile pending)
            {
                tile.Cursor = tile.IsRunning || pending.Idle ? new Cursor(StandardCursorType.Hand) : null;
                ToolTip.SetTip(tile, tile.IsRunning ? UiStrings.Pixelate_Live_Tip : pending.Idle ? UiStrings.Pixelate_Opt_IdleTip : null);
            }
        }
        // 다시 그린 칸에도 지금까지의 1위 그림을 곧바로.
        if (any && _livePreview is not null) ShowLivePreview();
        if (any && !_spin.IsEnabled)
        {
            _spinClock.Restart();
            _spin.Start();
        }
        else if (!any) _spin.Stop();
    }

    /// <summary>선 시계 한 번: 도는 칸 테두리의 노란 선을 <see cref="SpinPeriod"/>초에 한 바퀴 돌리고, 미뤄 둔 1위 그림이 있으면 그린다.</summary>
    private void OnSpin(object? sender, EventArgs e)
    {
        double phase = _spinClock.Elapsed.TotalSeconds / SpinPeriod % 1;
        foreach (var tile in _tiles.Children.OfType<TileBase>())
            if (tile.IsRunning) tile.Phase = phase;
        if (_livePreviewDirty && _livePreviewClock.Elapsed.TotalSeconds >= LivePreviewSeconds) ShowLivePreview();
    }

    /// <summary>도는 칸 썸네일을 지금까지의 1위 결과(<see cref="_livePreview"/> — 고정 색·뺀 색 적용) 첫 프레임으로 바꾼다.</summary>
    private void ShowLivePreview()
    {
        _livePreviewDirty = false;
        _livePreviewClock.Restart();
        if (_livePreview is not { } best) return;
        var shown = WithColorEdits(best);
        var frame = shown.Result.Frames[0];
        foreach (var tile in _tiles.Children.OfType<TileBase>())
            if (tile.IsRunning) tile.ShowPreview(frame);
        if (!_watchingLive) return;
        // 뽑아서 찾는 중이면 1위는 뽑은 프레임 것뿐이라, 큰 미리보기에는 그 설정을 모든 프레임에 적용해 보인다(다 될 때까지는 앞서 보인 모든 프레임 그림 그대로).
        if (_optRunningFull is { } full && best.Result.Frames.Count < full.Source.Split.Frames.Count)
        {
            RequestFullLivePreview(best);
            if (!_fullLiveShown) Select(shown);
        }
        else Select(shown);
    }

    /// <summary>뽑아서 찾는 중 큰 미리보기에 모든 프레임으로 보일 1위(그리는 중이면 다 그린 뒤 이것을 다시 그림), 그리는 중인 일의 취소(그리는 중일 때만).</summary>
    private PixelateCandidate? _fullLiveWanted;
    private CancellationTokenSource? _fullLiveCts;
    /// <summary>보고 있는 도는 칸의 큰 미리보기에 이미 모든 프레임 그림을 보였는지(그 뒤로는 뽑은 프레임 그림으로 되돌리지 않음).</summary>
    private bool _fullLiveShown;
    /// <summary>지금 도는 프리셋의 모든 프레임 준비 결과와 시작 설정(뽑아서 찾을 때 미리보기를 모든 프레임으로 — <see cref="RequestFullLivePreview"/>).</summary>
    private (PixelateSource Source, PixelateSettings Settings)? _optRunningFull;

    /// <summary>
    /// 뽑은 프레임으로 찾은 1위 <paramref name="best"/>의 설정을 모든 프레임에 적용해 다른 스레드에서 그리고, 아직 그 칸을 보고 있으면 큰 미리보기에 보인다.
    /// 한 번에 하나만 그리고, 그리는 동안 1위가 바뀌면 끝난 뒤 마지막 1위를 다시 그린다(사이의 1위는 건너뜀). 최적화가 끝나거나 프리셋이 바뀌면 취소한다(<see cref="CancelFullLivePreview"/>).
    /// </summary>
    private void RequestFullLivePreview(PixelateCandidate best)
    {
        _fullLiveWanted = best;
        if (_fullLiveCts is not null || _optRunningFull is not { } full) return;
        var cts = _fullLiveCts = new CancellationTokenSource();
        var token = cts.Token;
        int gen = _optGeneration;
        var s = best.Settings;
        var settings = s with { Frames = s.Frames with { ManualRegions = full.Settings.Frames.ManualRegions, SourceFrames = full.Settings.Frames.SourceFrames } };
        var src = full.Source;
        Task.Run(() =>
        {
            PixelateResult? r = null;
            try
            {
                r = Pixelator.Run(src.Matches(settings) ? src : WithOutlineEdits(PixelateSource.Prepare(src.Original, settings)), settings, token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException)
            {
            }
            Dispatcher.UIThread.Post(() =>
            {
                cts.Dispose();
                // 그동안 취소했으면(최적화 끝·프리셋 바뀜) 버린다.
                if (!ReferenceEquals(_fullLiveCts, cts)) return;
                _fullLiveCts = null;
                if (gen != _optGeneration || _optCts is null || !_watchingLive || !ReferenceEquals(_optRunningFull?.Source, src)) return;
                if (r is not null)
                {
                    Select(WithColorEdits(best with { Settings = settings, Result = r }));
                    _fullLiveShown = true;
                }
                if (_fullLiveWanted is { } next && !ReferenceEquals(next, best)) RequestFullLivePreview(next);
            });
        });
    }

    /// <summary>모든 프레임 미리보기를 그리는 중이면 멈추고 기다리던 1위도 버린다.</summary>
    private void CancelFullLivePreview()
    {
        _fullLiveCts?.Cancel();
        _fullLiveCts = null;
        _fullLiveWanted = null;
    }

    /// <summary>
    /// 도는 칸을 누름: 큰 미리보기·크게 보기·원본의 칸 경계에 그 칸의 지금까지 1위 결과를 보이고, 1위가 바뀔 때마다(0.2초에 한 번까지) 따라 바꾼다
    /// (<see cref="ShowLivePreview"/> — 이미 만든 결과를 그리기만 함). 결과가 아직 정해지지 않았으므로 색 빼기·고정 색은 막고(<see cref="LiveEditBlocked"/>)
    /// 왼쪽 설정도 불러오지 않는다. 그 프리셋이 끝나면 그 결과 칸을, 결과 없이 끝나면 보기 전에 고른 후보를 고른다.
    /// </summary>
    private void WatchLive()
    {
        if (!_watchingLive) _beforeLive = _selected;
        _watchingLive = true;
        _userPicked = true;
        SetPicking(false);
        MarkSelectedTiles();
        _fullLiveShown = false;
        if (_livePreview is not null) ShowLivePreview();
        else _selectedInfo.Text = UiStrings.FormatPixelate_Live_Selected(name: _runningName ?? "") + " · " + UiStrings.Pixelate_Opt_Marker_Running;
        UpdateZoomOptInfo();
    }

    /// <summary>도는 칸을 보는 중(<see cref="_watchingLive"/>)이면 색 빼기·고정 색을 막고 상태 줄에 알린다(true = 막음).</summary>
    private bool LiveEditBlocked()
    {
        if (!_watchingLive) return false;
        _status.Text = UiStrings.Pixelate_Live_NoColorEdit;
        return true;
    }

    /// <summary>
    /// 도는 칸 보기를 그만둔다(그 프리셋이 결과 없이 끝남): 보기 전에 고른 후보가 아직 있으면 그것을, 없으면 첫 후보를 고른다(후보가 없으면 그대로).
    /// </summary>
    private void StopWatchingLive()
    {
        if (!_watchingLive) return;
        _watchingLive = false;
        var back = _beforeLive is { } b && _candidates.Contains(b) ? b : _candidates.FirstOrDefault();
        _beforeLive = null;
        if (back is not null) Select(back);
        else MarkSelectedTiles();
    }

    /// <summary>칸 테두리 파랑: 도는 칸을 보는 중이면 도는 칸(그 위로 노란 선이 돎), 누른 '돌리지 않음' 칸이 있으면 그 칸, 아니면 고른 후보의 칸.</summary>
    private void MarkSelectedTiles()
    {
        bool idlePicked = _idlePicked is { } name && _tiles.Children.OfType<PendingTile>().Any(t => t.Idle && t.PresetName == name);
        foreach (var t in _tiles.Children.OfType<TileBase>())
            t.IsSelected = _watchingLive ? t.IsRunning
                : idlePicked ? t is PendingTile { Idle: true } p && p.PresetName == _idlePicked
                : t is CandidateTile ct && ReferenceEquals(ct.Candidate, _selected);
    }

    /// <summary>도는 프리셋 칸의 표시: 아직 시도 전이면 "최적화 중…", 시도가 있으면 지금까지 최고 점수를 붙인다.</summary>
    private string RunningMarker() => _optDone > 0
        ? UiStrings.FormatPixelate_Opt_Marker_RunningScore(score: _optGraph.Best.ToString("0.0", CultureInfo.CurrentCulture))
        : UiStrings.Pixelate_Opt_Marker_Running;

    /// <summary>
    /// 후보 칸 우클릭 메뉴: 결과 첫 프레임 복사(1×·×4)·PNG로 저장, 프리셋 후보면 그 칸만 다시 돌리기(<see cref="RerunTile"/> —
    /// 도는 중이거나, 저장한 프리셋 그대로 돌린 칸인데 그 프리셋을 지웠으면 끔).
    /// </summary>
    private IEnumerable<object> CandidateMenu(PixelateCandidate c, OptimizedTile? optimized)
    {
        var image = c.Result.Frames[0];
        var name = ProjectExport.CleanFileName($"{SaveBaseName()}_{optimized?.Name ?? UiStrings.Pixelate_CurrentSettings}");
        var items = new List<object>
        {
            MenuCommand(UiStrings.Preview_Menu_CopyImage, VectorIcon.Copy, () => CopyImage(image)),
            MenuCommand(UiStrings.Preview_Menu_CopyEnlarged, VectorIcon.Maximize2, () => CopyImage(ImageTransform.ScaleNearest(image, image.Width * 4, image.Height * 4))),
            MenuCommand(UiStrings.Pixelate_Menu_SavePng, VectorIcon.ImageDown, () => SaveImage(image, name)),
        };
        if (optimized is not null)
        {
            items.Add(new Separator());
            items.Add(MenuCommand(UiStrings.Pixelate_Opt_RerunPreset, VectorIcon.Sparkles, () => RerunTile(optimized),
                _optCts is null && _input is not null && (optimized.Spec.Modified || _opt.OptimizePresets.Contains(optimized.Spec.Owner!))));
        }
        return items;
    }

    /// <summary>
    /// 원본 우클릭 메뉴: 보이는 모습(배경 지우기를 켰으면 배경을 지운 원본) 복사·PNG로 저장. 프레임 안을 오른쪽 클릭했으면 맨 위에 그 프레임만
    /// 잘라 복사·저장(파일 이름 끝에 프레임 번호)을 더한다. 원본이 없거나 스포이드 중이거나 외곽선 붓이 켜 있으면(오른쪽 끌기 = 외곽선 빼기) 없음.
    /// </summary>
    private IEnumerable<object>? SourceMenu()
    {
        if (_input is not { } input || _picking || _outlineEdit.On()) return null;
        bool cleaned = _sourceView.ShowAlt && _prepared?.Cleaned is not null;
        var image = cleaned ? _prepared!.Cleaned! : input.Image;
        var baseName = cleaned ? $"{SaveBaseName()}_{UiStrings.Pixelate_Save_CleanedSuffix}" : SaveBaseName();
        var items = new List<object>();
        // 메뉴 키로 열면 마지막 우클릭 자리를 쓰지 않도록 한 번 읽고 지운다.
        int? frame = _sourceView.ContextFrame;
        _sourceView.ClearContextFrame();
        if (frame is { } f && _sourceView.FrameRect(f) is { } rect)
        {
            var cut = image.Crop(Rectangle.Intersect(rect, new Rectangle(0, 0, image.Width, image.Height)));
            int number = f + 1;
            items.Add(MenuCommand(UiStrings.FormatPixelate_Menu_CopyFrame(index: number), VectorIcon.Copy, () => CopyImage(cut)));
            items.Add(MenuCommand(UiStrings.FormatPixelate_Menu_SaveFrame(index: number), VectorIcon.ImageDown,
                () => SaveImage(cut, ProjectExport.CleanFileName($"{baseName}_{number}"))));
            items.Add(new Separator());
        }
        items.Add(MenuCommand(UiStrings.Preview_Menu_CopyImage, VectorIcon.Copy, () => CopyImage(image)));
        items.Add(MenuCommand(UiStrings.Pixelate_Menu_SavePng, VectorIcon.ImageDown, () => SaveImage(image, ProjectExport.CleanFileName(baseName))));
        return items;
    }

    /// <summary>아이콘만 있는 켜고 끄는 단추(뜻은 풍선 <paramref name="tip"/>으로).</summary>
    private static ToggleButton IconToggle(VectorIcon icon, string tip, bool on)
    {
        var iconView = Ui.Icon(icon, 14);
        iconView.Margin = new Thickness(0, 1);
        return new ToggleButton
        {
            Content = iconView,
            IsChecked = on,
            Margin = new Thickness(2, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Tip(tip);
    }

    /// <summary>메뉴 항목: 누르면 메뉴가 닫힌 뒤에 한다(파일 대화상자가 메뉴 위에 뜨지 않게).</summary>
    private static MenuItem MenuCommand(string text, VectorIcon icon, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = text, Icon = Ui.Icon(icon, 14), IsEnabled = enabled };
        item.Click += (_, _) => Dispatcher.UIThread.Post(action);
        return item;
    }

    /// <summary>저장할 파일 이름의 앞부분: 원본 파일 이름(없으면 원본 이름).</summary>
    private string SaveBaseName()
        => _input?.Path is { } path ? Path.GetFileNameWithoutExtension(path) : _input?.Name ?? UiStrings.Pixelate_PastedName;

    private void CopyImage(PixelImage image)
    {
        _copyImage(image.Clone());
        _status.Text = UiStrings.FormatPixelate_Copied(width: image.Width, height: image.Height);
    }

    /// <summary>그림을 PNG로 저장(처음 폴더 = 원본 파일 폴더, 없으면 파일 브라우저 폴더). 실패하면 알린다.</summary>
    private void SaveImage(PixelImage image, string name)
    {
        var folder = _input?.Path is { } p ? Path.GetDirectoryName(p) : _browseFolder();
        var path = Ui.SaveFile(this, UiStrings.Pixelate_Save_Title, folder, name + ".png", ".png", new FileFilter(UiStrings.Preview_PngFilter, "*.png"));
        if (path is null) return;
        try
        {
            PngIO.Save(image, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Ui.Error(this, UiStrings.FormatPixelate_SaveFailed(message: ex.Message), UiStrings.Pixelate_Save_Title);
            return;
        }
        _status.Text = UiStrings.FormatPixelate_Saved(name: Path.GetFileName(path), width: image.Width, height: image.Height);
    }

    /// <summary>
    /// 프리셋 후보 칸의 표시와 괄호 안 점수: 최적화할 칸이 없으면 설정 그대로, 아니면 멈춘 까닭(나아지지 않아 끝남 = 최적화, 시간·시도 수를 다 씀, 취소).
    /// </summary>
    private static string OptimizeMarker(OptimizedTile tile, double score)
    {
        var s = score.ToString("0.0", CultureInfo.CurrentCulture);
        if (tile.Params == OptimizeParam.None) return UiStrings.FormatPixelate_Opt_Marker_AsIs(score: s);
        return tile.Reason switch
        {
            OptimizeStop.Time => UiStrings.FormatPixelate_Opt_Marker_Time(score: s),
            OptimizeStop.Trials => UiStrings.FormatPixelate_Opt_Marker_Trials(score: s),
            OptimizeStop.Cancelled => UiStrings.FormatPixelate_Opt_Marker_Cancelled(score: s),
            _ => UiStrings.FormatPixelate_Opt_Marker_Done(score: s),
        };
    }

    /// <summary>결과의 긴 쪽이 이보다 크면 "결과가 큽니다" 경고(보통 픽셀 그림 스프라이트는 이보다 작다).</summary>
    private const int LargeResultSide = 256;

    private void Select(PixelateCandidate c)
    {
        ClearTrace();
        _idlePicked = null;
        _selected = c;
        UpdateZoomOptInfo();
        MarkSelectedTiles();
        var r = c.Result;
        _selectedInfo.Text = UiStrings.FormatPixelate_Selected(
            name: _optimized.TryGetValue(c, out var tile) ? tile.Name
                : _watchingLive && _runningName is { } running ? UiStrings.FormatPixelate_Live_Selected(name: running)
                : UiStrings.Pixelate_CurrentSettings,
            score: c.Score.Total.ToString("0.0", CultureInfo.CurrentCulture),
            scale: r.Scale.ToString("0.##", CultureInfo.CurrentCulture),
            colors: r.Palette.Count,
            width: r.Size.Width,
            height: r.Size.Height,
            frames: r.Frames.Count);
        int locallyAdjusted = r.Maps.Count(m => m.Local is not null);
        string localState = !c.Settings.Grid.LocalCorrection ? UiStrings.Pixelate_Grid_LocalOff
            : locallyAdjusted > 0 ? UiStrings.FormatPixelate_Grid_LocalApplied(applied: locallyAdjusted, total: r.Maps.Count)
            : r.Maps.All(m => (m.XCuts[^1] - m.XCuts[0] + m.YCuts[^1] - m.YCuts[0]) /
                (double)(m.XCuts.Length + m.YCuts.Length - 2) < PixelateRanges.LocalMinCell.Clamp(c.Settings.Grid.LocalMinCell))
                ? UiStrings.FormatPixelate_Grid_LocalTooSmall(min: PixelateRanges.LocalMinCell.Clamp(c.Settings.Grid.LocalMinCell).ToString("0.##", CultureInfo.CurrentCulture))
            : UiStrings.Pixelate_Grid_LocalUnchanged;
        _selectedInfo.Text += " · " + localState;
        if (_watchingLive && !_optimized.ContainsKey(c)) _selectedInfo.Text += " · " + UiStrings.Pixelate_Live_Note;
        _breakdown.Text = string.Join("   ", c.Score.Parts.Select(p => UiStrings.FormatPixelate_Breakdown(
            name: TermName(p.Term),
            value: FormatValue(p),
            bad: Math.Round(p.Badness * 100),
            weight: p.Weight.ToString("0.#", CultureInfo.CurrentCulture))));
        _szInfo.Text = UiStrings.FormatPixelate_Size_Info(width: r.Size.Width, height: r.Size.Height);
        SyncQuickSettings();
        // 실패한 결과(칸 크기 감지가 잘못됨)·다시 정리한 결과면 그 안내, 아니면 결과의 긴 쪽이 클 때 칸 크기가 진짜 칸의 몇 분의 1일 수 있다(아직 확대된 그림).
        var note = FailureNote(r);
        _largeWarning.IsVisible = note is not null || Math.Max(r.Size.Width, r.Size.Height) > LargeResultSide;
        _largeWarning.Text = note ?? (_largeWarning.IsVisible ? UiStrings.FormatPixelate_Result_Large(width: r.Size.Width, height: r.Size.Height) : "");
        _palInfo.Text = UiStrings.FormatPixelate_Pal_Info(count: r.Palette.Count);
        var frames = r.CommonFrames();
        var source = _input is { } input ? FindSource(input.Image, r.Settings) : null;
        _preview.SetFrames(frames, r.CommonExcludedFrames(), source, r.Maps, r.Frames.All(f => f.Size == r.Size));
        if (source is null) LoadPreviewSource(r.Settings);
        // 썸네일은 한 번 만들어 두 띠가 함께 쓴다(옛 썸네일은 두 띠가 새것으로 바꾼 뒤 정리).
        var oldThumbs = _thumbs;
        _thumbs = frames.Select(f => ImageUtil.MakeThumbnail(f, FrameStrip.Thumb)).ToList();
        _strip.SetThumbs(_thumbs);
        _zoomStrip.SetThumbs(_thumbs);
        foreach (var b in oldThumbs) b.Dispose();
        _zoomStripScroll.IsVisible = _thumbs.Count > 1;
        _strip.Selected = _zoomStrip.Selected = _preview.Index;
        ShowColors(r);
        _sourceView.SetGrid(r.Maps);
        RestartPlayback();
    }

    private static string TermName(ScoreTerm t) => t switch
    {
        ScoreTerm.Fidelity => UiStrings.Pixelate_Score_Fidelity,
        ScoreTerm.Orphans => UiStrings.Pixelate_Score_Orphans,
        ScoreTerm.OutlineGaps => UiStrings.Pixelate_Score_OutlineGaps,
        ScoreTerm.Colors => UiStrings.Pixelate_Score_Colors,
        ScoreTerm.Consistency => UiStrings.Pixelate_Score_Consistency,
        ScoreTerm.OutlineThin => UiStrings.Pixelate_Score_OutlineThin,
        ScoreTerm.LineRegularity => UiStrings.Pixelate_Score_LineRegularity,
        ScoreTerm.ColorShift => UiStrings.Pixelate_Score_ColorShift,
        ScoreTerm.BlockRepetition => UiStrings.Pixelate_Score_BlockRepetition,
        ScoreTerm.GridEdges => UiStrings.Pixelate_Score_GridEdges,
        ScoreTerm.GridPurity => UiStrings.Pixelate_Score_GridPurity,
        _ => UiStrings.Pixelate_Score_Grid,
    };

    private static string FormatValue(ScorePart p) => p.Term switch
    {
        ScoreTerm.Orphans or ScoreTerm.Colors => p.Value.ToString("0", CultureInfo.CurrentCulture),
        ScoreTerm.Fidelity or ScoreTerm.ColorShift => p.Value.ToString("0.000", CultureInfo.CurrentCulture),
        _ => (p.Value * 100).ToString("0", CultureInfo.CurrentCulture) + "%",
    };

    private void RestartPlayback()
    {
        _play.Stop();
        _play.Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, (double)_fps.NumValue()));
        if (_preview.FrameCount > 1 && !_paused) _play.Start();
        UpdatePlayIcon();
    }

    private void StopPlayback()
    {
        _paused = true;
        _play.Stop();
        UpdatePlayIcon();
    }

    private void TogglePlay()
    {
        if (_play.IsEnabled) StopPlayback();
        else
        {
            _paused = false;
            RestartPlayback();
        }
    }

    /// <summary>이전·다음 프레임(재생은 멈춤).</summary>
    private void StepFrame(int delta)
    {
        StopPlayback();
        _preview.Index += delta;
    }

    private void UpdatePlayIcon()
    {
        var icon = _play.IsEnabled ? VectorIcon.Pause : VectorIcon.Play;
        if (_playButton.Content is IconView a) a.Icon = icon;
        if (_zoom.PlayButton.Content is IconView b) b.Icon = icon;
    }

    /// <summary>
    /// 크게 보기를 연다(큰 미리보기의 그림을 누름). 열린 동안은 Esc가 대화상자 취소로 가지 않게 취소 키를 끈다
    /// (Esc·바탕 누르기·닫기 단추 = 크게 보기만 닫기, Space·←→ = 재생·프레임 — 큰 미리보기와 같음).
    /// </summary>
    private void OpenZoom()
    {
        if (_zoom.IsVisible || _preview.FrameCount == 0) return;
        CancelButtonControl.IsCancel = false;
        _zoom.Open();
    }

    /// <summary>크게 보기를 닫고 키보드를 큰 미리보기로 돌려준다.</summary>
    private void CloseZoom()
    {
        if (!_zoom.IsVisible) return;
        _zoom.IsVisible = false;
        CancelButtonControl.IsCancel = true;
        _preview.Focus();
    }

    /// <summary>프레임 띠를 가로 스크롤에 넣는다.</summary>
    private static ScrollViewer StripScroll(FrameStrip strip) => new()
    {
        Content = strip,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Margin = new Thickness(0, 0, 0, 2),
    };

    /// <summary>프레임 띠에서 누른 프레임으로 가고 재생을 멈춘 뒤 <paramref name="focus"/>가 키보드 초점(Space·←→)을 받는다.</summary>
    private void PickFrame(int index, InputElement focus)
    {
        StopPlayback();
        _preview.Index = index;
        focus.Focus();
    }

    /// <summary>
    /// 고른 후보가 쓴 색(많이 쓴 색부터)과 고정 색·뺀 색을 두 색 칸 묶음(큰 미리보기·크게 보기)에 함께 보인다 — 어느 쪽에서 바꿔도 둘 다 바뀐다.
    /// </summary>
    private void ShowColors(PixelateResult r)
    {
        var counts = new Dictionary<uint, int>();
        foreach (var f in r.Frames)
            foreach (var c in f.Pixels)
                if (c.A != 0) counts[c.Argb] = counts.GetValueOrDefault(c.Argb) + 1;
        var used = counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => (new Color32(kv.Key), kv.Value)).ToList();
        _colors.Show(used, _excluded, _pinned);
        _zoomColors.Show(used, _excluded, _pinned);
    }

    /// <summary>
    /// 색 빼기 켜고 끄기(뺀 색이면 되살리기) — 다시 돌리지 않고 지금 후보들의 결과에서만 뺀다(<see cref="ApplyPaletteEdits"/>).
    /// 남는 색이 없게 되면(마지막 한 색) 빼지 않고 상태 줄에 알린다.
    /// </summary>
    private void ToggleExcluded(Color32 color)
    {
        if (LiveEditBlocked()) return;
        bool excluded = PaletteEdits.MatchesAny(_excluded, color);
        if (!excluded && _selected is { } sel
            && !sel.Result.Palette.Any(c => !PaletteEdits.Matches(c, color) && !PaletteEdits.MatchesAny(_excluded, c)))
        {
            _status.Text = UiStrings.Pixelate_Exclude_LastColor;
            return;
        }
        _excluded = PaletteEdits.Toggle(_excluded, color);
        ApplyPaletteEdits();
    }

    private void RestoreAllColors()
    {
        if (_excluded.Count == 0 || LiveEditBlocked()) return;
        _excluded = [];
        ApplyPaletteEdits();
    }

    /// <summary>
    /// 고정 색·뺀 색이 바뀜: 후보마다 뒤처리 전 결과에서 다시 고친다(<see cref="Pixelator.WithPaletteEdits"/> — 팔레트를 다시 만들지 않으므로 다른 색·순위·점수·
    /// 고른 후보·최적화 프리셋 칸 그대로). 돌고 있는 후보·최적화 결과는 들어올 때 같은 뒤처리를 받는다(<see cref="WithColorEdits"/>).
    /// </summary>
    private void ApplyPaletteEdits()
    {
        for (int i = 0; i < _candidates.Count; i++)
        {
            var c = _candidates[i];
            var n = WithColorEdits(c);
            if (ReferenceEquals(n, c)) continue;
            _candidates[i] = n;
            if (_optimized.Remove(c, out var preset)) _optimized[n] = preset;
            if (ReferenceEquals(_selected, c)) _selected = n;
        }
        RebuildTiles();
        if (_selected is { } s) Select(s);
    }

    /// <summary>후보에 지금 고정 색·뺀 색을 적용한 후보(이미 같으면 그대로).</summary>
    private PixelateCandidate WithColorEdits(PixelateCandidate c)
        => c.Settings.Palette.ExcludedColors.SequenceEqual(_excluded) && c.Settings.Palette.PinnedColors.SequenceEqual(_pinned) ? c : c with
        {
            Settings = c.Settings with { Palette = c.Settings.Palette with { ExcludedColors = _excluded, PinnedColors = _pinned } },
            Result = Pixelator.WithPaletteEdits(c.Result, _pinned, _excluded),
        };

    /// <summary>고정 색 풀기(다시 돌리지 않음 — 그 색으로 바꿨던 픽셀만 원래 결과 색으로).</summary>
    private void Unpin(Color32 color)
    {
        if (LiveEditBlocked()) return;
        _pinned = PaletteEdits.Toggle(_pinned, color);
        ApplyPaletteEdits();
    }

    private void ClearPins()
    {
        if (_pinned.Count == 0 || LiveEditBlocked()) return;
        _pinned = [];
        ApplyPaletteEdits();
    }

    /// <summary>
    /// 원본에서 색 추가(스포이드) 켜고 끄기: 켜면 원본 보기들이 스포이드 커서가 되고 왼쪽 클릭이 끌기 대신 칸 고르기(<see cref="PickCell"/>),
    /// 보이는 원본 그림 둘레가 강조색으로 천천히(<see cref="PickPulsePeriod"/>초 주기) 밝아졌다 어두워진다("여기서 고르기"). 끄면 바로 사라진다.
    /// </summary>
    private void SetPicking(bool on)
    {
        if (on && (_selected is null || LiveEditBlocked())) on = false;
        // 스포이드와 외곽선 붓은 같은 원본 보기 누르기를 쓰므로 하나만 켠다.
        if (on) _outlineEdit.IsChecked = false;
        if (_picking == on) return;
        _picking = on;
        _sourceView.Picking = _preview.Picking = _zoom.View.Picking = on;
        _colors.Picking = _zoomColors.Picking = on;
        if (on)
        {
            _status.Text = UiStrings.Pixelate_Pin_PickHint;
            _pickClock.Restart();
            OnPickPulse(null, EventArgs.Empty);
            _pickPulse.Start();
        }
        else
        {
            _pickPulse.Stop();
            _sourceView.PickPulse = _preview.PickPulse = _zoom.View.PickPulse = null;
        }
    }

    /// <summary>스포이드 중 원본 둘레 강조의 밝기 주기(초).</summary>
    private const double PickPulsePeriod = 1.2;
    private readonly DispatcherTimer _pickPulse = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch _pickClock = new();

    /// <summary>스포이드 중 원본 둘레 밝기: 0~1을 부드럽게(코사인) 오르내림. 대화상자가 숨으면 스포이드를 끈다.</summary>
    private void OnPickPulse(object? sender, EventArgs e)
    {
        if (!IsOnScreen) { SetPicking(false); return; }
        double level = 0.5 - 0.5 * Math.Cos(2 * Math.PI * _pickClock.Elapsed.TotalSeconds / PickPulsePeriod);
        _sourceView.PickPulse = _preview.PickPulse = level;
        _zoom.View.PickPulse = _zoom.IsVisible ? level : null;
    }

    /// <summary>
    /// 결과 픽셀을 좌클릭(크게 보기): 쓰인 곳 보기 — 그 색의 색 칸을 두 색 칸 묶음에서 강조(굵은 테두리·맥박·보이게 굴림), 누른 픽셀 표시와
    /// 같은 색 영역 둘레(색 칸 좌클릭과 같음)를 1.2초, 상태 줄에 HEX와 결과 좌표, 색 판정 줄에 그 픽셀의 판정 과정(<see cref="ShowTrace"/>).
    /// 투명 픽셀이면 아무것도 하지 않는다.
    /// </summary>
    private void OnResultPixel(int frame, int x, int y)
    {
        if (ShowResultColor(frame, x, y) is not { } c) return;
        _status.Text = $"{c.WithAlpha(255).ToHex()} · ({x}, {y})";
        if (_selected is { } sel && frame < sel.Result.Frames.Count)
        {
            // 보이는 그림은 같은 크기로 맞춘 프레임(CommonFrames) — 프레임 자체 좌표로.
            var r = sel.Result;
            var f = r.Frames[frame];
            var (ox, oy) = f.Size == r.Size ? (0, 0)
                : PixelImage.AnchorOffset(f.Width, f.Height, r.Size.Width, r.Size.Height, r.Settings.Frames.Align == FrameAlign.Center ? Anchor.Center : Anchor.BottomCenter);
            ShowTrace(frame, x - ox, y - oy);
        }
    }

    /// <summary>
    /// 결과 픽셀을 우클릭(큰 미리보기·크게 보기): 지금 그 자리에 보이는 색(뺀 색 대신 들어간 색이면 그 색)을 색 칸 우클릭처럼 <see cref="ToggleColor"/>.
    /// 투명 픽셀이거나 보이는 프레임이 아니면 아무것도 하지 않는다.
    /// </summary>
    private void OnResultPixelRight(int frame, int x, int y)
    {
        if (_preview.Index != frame || _preview.FrameImage is not { } img || !img.Contains(x, y)) return;
        var c = img[x, y];
        if (c.A == 0) return;
        _status.Text = $"{c.WithAlpha(255).ToHex()} · ({x}, {y})";
        ToggleColor(c);
    }

    /// <summary>색 칸 좌클릭: 쓰인 곳 보기 — 결과에서 그 색 픽셀(뺀 색이면 그 색이 있던 자리)을 잠깐 강조하고 두 색 칸 묶음에서 그 칸을 강조.</summary>
    private void ShowColorUse(Color32 color)
    {
        _preview.Flash(color);
        _colors.Highlight(color);
        _zoomColors.Highlight(color);
    }

    /// <summary>색 칸·결과 픽셀 우클릭: 고정 색이면 고정 해제, 아니면 이 색 빼기/되살리기(<see cref="ToggleExcluded"/> — 마지막 남은 색은 빼지 않음).</summary>
    private void ToggleColor(Color32 color)
    {
        if (PaletteEdits.MatchesAny(_pinned, color)) Unpin(color);
        else ToggleExcluded(color);
    }

    /// <summary>
    /// 크게 보기의 원본 칸을 누름(스포이드가 아닐 때): 그 칸이 된 결과 픽셀을 <see cref="OnResultPixel"/>처럼 강조하고, 상태 줄에
    /// "원본 칸 #대표색 → 결과 #결과색"(대표색 = 그 칸의 팔레트 전 색, <see cref="PixelateResult.SourceColors"/>), 색 판정 줄에 그 픽셀의 판정 과정.
    /// 결과가 투명이면 아무것도 하지 않는다.
    /// </summary>
    private void OnSourceCell(CellHover h)
    {
        if (_selected is not { } sel || h.Frame >= sel.Result.Maps.Count || h.Frame >= sel.Result.SourceColors.Count) return;
        var map = sel.Result.Maps[h.Frame];
        int x = h.Column + map.OffsetX, y = h.Row + map.OffsetY;
        if (ShowResultColor(h.Frame, x, y) is not { } c) return;
        var rep = sel.Result.SourceColors[h.Frame].Get(x, y);
        _status.Text = UiStrings.FormatPixelate_SourceCellResult(source: rep.A == 0 ? "—" : rep.WithAlpha(255).ToHex(), result: c.WithAlpha(255).ToHex());
        ShowTrace(h.Frame, x, y);
    }

    /// <summary>
    /// 색 판정 줄: 고른 후보 결과의 픽셀 (<paramref name="x"/>, <paramref name="y"/>)(프레임 좌표)을 같은 설정으로 다시 돌려 단계별 색을 모은다
    /// (<see cref="Pixelator.TracePixel"/> — 백그라운드, 새로 누르면 앞 계산은 취소). 준비 결과는 그 설정과 맞는 준비 결과(<see cref="SourceFor"/>), 없으면 새로 준비해 둔다.
    /// 끝났을 때 고른 후보 결과가 바뀌었으면 보이지 않는다.
    /// </summary>
    private void ShowTrace(int frame, int x, int y)
    {
        if (_selected is not { } sel || _input is not { } input) return;
        _traceCts?.Cancel();
        var cts = _traceCts = new CancellationTokenSource();
        var r = sel.Result;
        var image = input.Image;
        _trace.ShowBusy(x, y);
        Task.Run(() =>
        {
            try
            {
                var src = SourceFor(image, r.Settings);
                cts.Token.ThrowIfCancellationRequested();
                var trace = Pixelator.TracePixel(src, r, frame, x, y, cts.Token);
                Dispatcher.UIThread.Post(() =>
                {
                    if (cts.IsCancellationRequested || !ReferenceEquals(_selected?.Result, r)) return;
                    _trace.Show(trace, r.Settings, x, y);
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException or AggregateException)
            {
                Dispatcher.UIThread.Post(() => { if (!cts.IsCancellationRequested && ReferenceEquals(_selected?.Result, r)) _trace.Show(null, r.Settings, x, y); });
            }
        });
    }

    /// <summary>색 판정 줄을 숨기고 계산 중이면 취소(고른 후보·원본이 바뀜).</summary>
    private void ClearTrace()
    {
        _traceCts?.Cancel();
        _traceCts = null;
        _trace.Clear();
    }

    /// <summary><paramref name="image"/>(지금 원본)으로 <paramref name="s"/>의 배경 지우기·프레임 나누기 설정대로 준비한 결과(<see cref="_sources"/>), 없으면 null.</summary>
    private PixelateSource? FindSource(PixelImage image, PixelateSettings s)
    {
        lock (_sources) return FindSourceLocked(image, s);
    }

    /// <summary><see cref="FindSource"/>를 잠근 채로: 찾으면 가장 최근에 쓴 것으로(목록 끝으로) 옮긴다.</summary>
    private PixelateSource? FindSourceLocked(PixelImage image, PixelateSettings s)
    {
        int i = _sources.FindIndex(x => ReferenceEquals(x.Original, image) && x.Matches(s));
        if (i < 0) return null;
        var hit = _sources[i];
        if (i != _sources.Count - 1)
        {
            _sources.RemoveAt(i);
            _sources.Add(hit);
        }
        return hit;
    }

    /// <summary>
    /// <paramref name="s"/>에 쓸 준비 결과: 이미 준비한 것이 있으면 그것, 없으면 준비해 <see cref="_sources"/>에 더한다(작업 스레드에서 불러도 됨 — 준비는 잠그지 않고 하고,
    /// 같은 설정을 준비하는 중이면 그 준비를 기다려 같은 결과를 쓴다 — <see cref="_preparing"/>). 새로 더할 때 고친 외곽선(<see cref="_outlineEdits"/>)을 붙인다 —
    /// 이미 더한 것은 <see cref="ApplyOutlineEdits"/>가 맞춘다. 준비하다 실패하면 그 예외를 기다리던 쪽에도 던지고, 다음에 부르면 다시 준비한다.
    /// </summary>
    private PixelateSource SourceFor(PixelImage image, PixelateSettings s)
    {
        Lazy<PixelateSource> work;
        lock (_sources)
        {
            if (FindSourceLocked(image, s) is { } hit) return hit;
            var key = PixelateSource.KeyFor(image, s);
            if (!_preparing.TryGetValue(key, out var pending))
            {
                Lazy<PixelateSource>? mine = null;
                mine = new Lazy<PixelateSource>(() => Make(key, mine!), LazyThreadSafetyMode.ExecutionAndPublication);
                _preparing[key] = pending = mine;
            }
            work = pending;
        }
        return work.Value;

        PixelateSource Make((PixelImage Image, BackgroundSettings Background, FrameSettings Frames) key, Lazy<PixelateSource> mine)
        {
            // 준비 중 목록에서 뺀다(아직 이 준비가 들어 있을 때만 true — 그동안 원본을 바꿔 비웠으면 false).
            bool Forget()
            {
                if (!_preparing.TryGetValue(key, out var current) || !ReferenceEquals(current, mine)) return false;
                _preparing.Remove(key);
                return true;
            }
            PixelateSource made;
            try
            {
                made = PixelateSource.Prepare(image, s);
            }
            catch
            {
                lock (_sources) Forget();
                throw;
            }
            // 준비 중 목록에서 빼는 것과 결과 목록에 더하는 것을 한 번에 잠가, 그 사이에 같은 설정을 다시 준비하지 않게.
            lock (_sources)
            {
                WithOutlineEdits(made);
                if (Forget())
                {
                    _sources.Add(made);
                    if (_sources.Count > MaxSources) _sources.RemoveAt(0);
                }
            }
            return made;
        }
    }

    /// <summary>
    /// 고른 후보의 배경 지우기·프레임 나누기 설정으로 준비한 결과가 아직 없을 때(최적화가 스티커 테두리 등을 바꿔 다시 준비한 시도): 뒤에서 준비해, 끝났을 때 고른 후보가
    /// 여전히 그 설정이면 큰 미리보기의 원본 쪽을 그 그림으로 바꾼다. 그동안 원본 쪽은 비워 둔다(다른 설정의 원본을 보이지 않게).
    /// </summary>
    private void LoadPreviewSource(PixelateSettings s)
    {
        if (_input is not { } input || _previewSourcePending == (s.Background, s.Frames)) return;
        _previewSourcePending = (s.Background, s.Frames);
        var image = input.Image;
        Task.Run(() =>
        {
            try
            {
                var src = SourceFor(image, s);
                Dispatcher.UIThread.Post(() =>
                {
                    if (_previewSourcePending == (s.Background, s.Frames)) _previewSourcePending = null;
                    if (ReferenceEquals(_input?.Image, image) && _selected is { } sel && src.Matches(sel.Result.Settings)) _preview.SetSource(src);
                });
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException or AggregateException)
            {
                Dispatcher.UIThread.Post(() => { if (_previewSourcePending == (s.Background, s.Frames)) _previewSourcePending = null; });
            }
        });
    }

    /// <summary>보이는 결과 프레임의 픽셀 색을 강조(색 칸·같은 색 영역·누른 픽셀 표시)하고 그 색을 돌려준다(프레임이 다르거나 밖·투명이면 null).</summary>
    private Color32? ShowResultColor(int frame, int x, int y)
    {
        if (_preview.Index != frame || _preview.FrameImage is not { } img || !img.Contains(x, y)) return null;
        var c = img[x, y];
        if (c.A == 0) return null;
        _preview.Flash(c);
        _preview.Mark(frame, x, y);
        _colors.Highlight(c);
        _zoomColors.Highlight(c);
        return c;
    }

    /// <summary>
    /// 스포이드로 원본 칸을 누름: 고른 후보의 칸 경계·칸 색 고르기 방식으로 그 칸의 대표 색(<see cref="Pixelator.CellColor"/>)을 고정 색에 더한다(다시 돌리지 않고 지금 결과에 더함).
    /// 한 번 넣으면 스포이드를 끈다(<paramref name="keep"/> = Shift+클릭이면 그대로). 그 색과 맞는 뺀 색은 지운다(고정 색은 빠지지 않음).
    /// </summary>
    private void PickCell(CellHover h, bool keep)
    {
        if (LiveEditBlocked() || _selected is not { } sel || _prepared is not { } src || !src.Matches(sel.Result.Settings) || h.Frame >= sel.Result.Maps.Count) return;
        var color = Pixelator.CellColor(src, h.Frame, sel.Result.Maps[h.Frame].Layout(), h.Column, h.Row, sel.Result.Settings.Downsample);
        if (color.A == 0)
        {
            _status.Text = UiStrings.Pixelate_Pin_EmptyCell;
            return;
        }
        if (!keep) SetPicking(false);
        if (PaletteEdits.MatchesAny(_pinned, color))
        {
            _status.Text = UiStrings.Pixelate_Pin_Already;
            return;
        }
        _pinned = [.. _pinned, color.WithAlpha(255).ToHex()];
        _excluded = [.. _excluded.Where(hex => !(Color32.TryParseHex(hex, out var e) && PaletteEdits.Matches(e, color)))];
        ApplyPaletteEdits();
    }

    private void UseDetectedGrid()
    {
        if (_detected is not { } g) return;
        _loading = true;
        _grScale.Value = (decimal)Math.Round(g.Scale, 2);
        _grOffX.Value = (decimal)Math.Round(g.Offset.X, 1);
        _grOffY.Value = (decimal)Math.Round(g.Offset.Y, 1);
        _grMode.SelectedIndex = Index(GridMode.Manual);
        _loading = false;
        Changed();
    }

    // ───────────── 자동 최적화 ─────────────

    /// <summary>
    /// 프리셋 하나 돌리기: 돌릴 값(칸별 최적화·예산·점수 기준 — 돌릴 때의 사본), 후보 칸 이름, 속한 목록 프리셋(없으면 null), 결과 설정을 써 넣을 목록 프리셋
    /// (저장한 프리셋 그대로 돌릴 때만, 아니면 null), 시작 설정, 저장한 프리셋과 다른 값인지(<see cref="Values"/>로 다시 돌림), 설정 그대로 한 번인지,
    /// 격자 단계만인지(<see cref="PixelateOptimizer.RunGrid"/> — '칸 나눠보기').
    /// </summary>
    private sealed record PresetRun(OptimizePreset Values, string Name, OptimizePreset? Owner, OptimizePreset? Target, PixelateSettings Settings, bool Modified, bool AsIs = false,
        bool GridOnly = false)
    {
        /// <summary>시도 기록 표의 열쇠: 속한 목록 프리셋(없으면 돌린 값).</summary>
        public OptimizePreset HistoryKey => Owner ?? Values;
        /// <summary>이어 돌릴 때 바꿀 바로 그 칸(같은 이름의 다른 후보는 그대로 둔다).</summary>
        public OptimizedTile? Replace { get; init; }
    }

    /// <summary>끝난(취소면 그때까지 돈) 프리셋 하나의 최적화: 돌린 것, 바꿔 본 항목, 준비한 원본, 결과.</summary>
    private sealed record OptimizeRun(PresetRun Spec, OptimizeParam Params, PixelateSource Source, PixelateOptimizeResult Result);

    /// <summary>
    /// 프리셋 후보 칸: 돌린 것(이름·값·속한 프리셋), 멈춘 까닭, 바꿔 본 항목(없으면 설정 그대로 한 번),
    /// 최적화 결과 한 줄과 돌던 동안의 점수 그래프(설정 그대로면 둘 다 null).
    /// </summary>
    private sealed record OptimizedTile(PresetRun Spec, OptimizeStop Reason, OptimizeParam Params, string? Summary, GraphData? Graph)
    {
        public string Name => Spec.Name;

        public static OptimizedTile Of(OptimizeRun run, GraphData? graph)
        {
            var spec = run.Spec with { Replace = null };
            return spec.AsIs
                ? new(spec, run.Result.StoppedReason, run.Params, null, null)
                : new(spec, run.Result.StoppedReason, run.Params,
                    UiStrings.FormatPixelate_Opt_PresetLine(name: spec.Name, summary: OptimizeDone(run.Result)), graph);
        }
    }

    /// <summary>끝난 프리셋마다 돌던 동안의 점수 그래프(<see cref="OnOptimizePresetDone"/>가 남기고 <see cref="OnOptimizeFinished"/>가 칸에 붙인 뒤 비움).</summary>
    private readonly Dictionary<OptimizeRun, GraphData> _runGraphs = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// 크게 보기 위 줄 가운데의 최적화 정보: 도는 칸을 보는 중이면 진행 줄(돌림·시도·최고 점수)과 이 프리셋을 돈 시간, 점수 그래프(따라 그림),
    /// 최적화로 얻은 후보면 그 결과 한 줄(돌림·점수·시도·시간·까닭)과 돌던 동안의 그래프, 아니면 비움.
    /// </summary>
    /// <param name="reloadGraph">그래프도 다시 넣는지(아니면 글만 — 도는 동안 그래프는 <see cref="ZoomOverlay.AddGraphPoint"/>로 한 점씩).</param>
    private void UpdateZoomOptInfo(bool reloadGraph = true)
    {
        bool live = _watchingLive && _optCts is not null;
        var tile = !live && _selected is { } c ? _optimized.GetValueOrDefault(c) : null;
        string text = live
            ? UiStrings.FormatPixelate_Zoom_OptRunning(progress: _optText.Text ?? "",
                seconds: _optPresetClock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture))
            : tile?.Summary ?? "";
        // 바깥 그래프도 고른 후보의 그래프를 보인다. 진행 중에는 실행 그래프를 건드리지 않는다.
        if (_optCts is null)
        {
            var selectedGraph = _selected is { } chosen && _candidates.Contains(chosen)
                ? _optimized.GetValueOrDefault(chosen)?.Graph : null;
            if (selectedGraph is { } data) _optGraph.Load(data);
            else _optGraph.Clear();
            _optGraph.IsVisible = selectedGraph is not null;
        }
        UpdateContinueButton();
        _zoom.SetOptimizeInfo(text);
        if (reloadGraph) _zoom.SetGraph(live ? _optGraph.Snapshot() : tile?.Graph);
    }

    /// <summary>현재 원본에 속한 고른 후보가 실제 최적화 예산을 다 쓴 경우만 이어 돌릴 수 있다.</summary>
    private (PixelateCandidate Candidate, OptimizedTile Tile)? ContinueCandidate()
    {
        if (_input is null || _appliedFrames is null || _optCts is not null || _selected is not { } c
            || !_candidates.Contains(c) || !_optimized.TryGetValue(c, out var tile)
            || tile.Reason is not (OptimizeStop.Trials or OptimizeStop.Time)
            || tile.Params == OptimizeParam.None || tile.Spec.AsIs) return null;
        return (c, tile);
    }

    private void UpdateContinueButton()
    {
        _optContinue.IsVisible = _optContinue.IsEnabled = ContinueCandidate() is not null;
    }

    /// <summary>고른 후보의 1위 설정에서 동일한 프리셋의 최적화 항목·점수 기준·시간·시도 예산으로 새 돌림을 시작한다(이전 시도 캐시는 이어 쓰지 않음).</summary>
    private void ContinueOptimize()
    {
        if (ContinueCandidate() is not { } chosen) return;
        var (candidate, tile) = chosen;
        var spec = tile.Spec;
        // 목록 프리셋의 결과만 다시 저장한다. 변경한 후보와 지운 프리셋의 결과는 프리셋을 건드리지 않는다.
        var target = !spec.Modified && spec.Owner is { } owner && _opt.OptimizePresets.Contains(owner) ? owner : null;
        StartOptimize([spec with { Settings = candidate.Settings, Target = target, Replace = tile }], single: true);
    }

    /// <summary>
    /// 자동 최적화 설정 창: 일괄 최적화 체크, 고른 줄의 프리셋 이름 바꾸기·복사·지우기, 마지막 시도 기록,
    /// '불러오면 자동 최적화', 처음 설치 상태로 초기화. 도는 동안은 선택·프리셋을 바꿀 수 없다. 닫으면 설정 파일에 저장한다.
    /// </summary>
    private void OpenOptimizeSettings()
    {
        if (_optSettingsWindow is { } open)
        {
            open.Activate();
            return;
        }
        var popup = new Window
        {
            Title = UiStrings.Pixelate_Opt_SettingsTitle,
            Width = 420,
            Height = 520,
            MinWidth = 320,
            MinHeight = 320,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Background = AppTheme.BackBrush,
        }.HelpAt("pixelate-optimize-settings");
        var list = new ListBox { Background = AppTheme.InputBrush, Foreground = AppTheme.TextBrush, Margin = new Thickness(8, 0, 8, 4) }
            .HelpAt("pixelate-optimize-settings", anchor: "Preset checklist");
        void FillList(OptimizePreset? select = null)
        {
            list.Items.Clear();
            foreach (var preset in _opt.OptimizePresets)
            {
                var check = new CheckBox { IsChecked = preset.Enabled, VerticalAlignment = VerticalAlignment.Center }.Tip(UiStrings.OptimizePreset_EnabledTip);
                check.IsCheckedChanged += (_, _) =>
                {
                    preset.Enabled = check.On();
                    UpdateOptimizeButtons();
                    RebuildTiles();
                };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { check } };
                row.Children.Add(new TextBlock { Text = preset.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                list.Items.Add(new ListBoxItem { Content = row, Tag = preset });
            }
            // 처음 고른 줄: 넘겨받은 프리셋, 없으면 왼쪽에 열린 프리셋, 그것도 없으면 첫 줄.
            var chosen = select ?? _current;
            if (list.ItemCount > 0) list.SelectedIndex = Math.Max(0, chosen is null ? 0 : _opt.OptimizePresets.IndexOf(chosen));
        }
        FillList();
        // 고른 줄의 프리셋: 이름 바꾸기 · 복사 · 지우기(빨강, 마지막 하나는 못 지움). 도는 동안은 끔.
        OptimizePreset? Selected() => (list.SelectedItem as ListBoxItem)?.Tag as OptimizePreset;
        var rename = Ui.IconButton(VectorIcon.Pencil, UiStrings.Pixelate_Preset_Rename, (_, _) =>
        {
            if (Selected() is { } p && RenamePreset(popup, p)) FillList(p);
        });
        var copy = Ui.IconButton(VectorIcon.Copy, UiStrings.Pixelate_Preset_Copy, (_, _) =>
        {
            if (Selected() is { } p) FillList(CopyPreset(p));
        });
        var delete = Ui.IconButton(VectorIcon.Trash, UiStrings.Pixelate_Preset_Delete, (_, _) =>
        {
            if (Selected() is { } p && DeletePreset(popup, p)) FillList();
        });
        delete.Background = AppTheme.UnsavedBrush;
        delete.Foreground = Brushes.White;
        Ui.KeepFillOnHover(delete);
        foreach (var b in new[] { rename, copy, delete }) ToolTip.SetShowOnDisabled(b, true);
        void UpdatePresetButtons()
        {
            bool idle = _optCts is null && Selected() is not null;
            rename.IsEnabled = copy.IsEnabled = idle;
            delete.IsEnabled = idle && _opt.OptimizePresets.Count > 1;
        }
        list.SelectionChanged += (_, _) =>
        {
            FillOptimizeHistory();
            UpdatePresetButtons();
        };
        var presetButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(8, 0, 8, 6), Children = { rename, copy, delete } };
        var header = Ui.Label(UiStrings.OptimizePreset_List, bold: true);
        header.Margin = new Thickness(8, 8, 8, 4);
        header.TextWrapping = TextWrapping.Wrap;
        var historyScroll = new ScrollViewer { Content = _optTable, MaxHeight = 170, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var history = new Expander
        {
            Header = new TextBlock { Text = UiStrings.Pixelate_Opt_History, Foreground = AppTheme.TextBrush },
            Content = historyScroll,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(8, 0),
        };
        var close = Ui.Button(UiStrings.Pixelate_Opt_SettingsClose, (_, _) => popup.Close());
        var reset = Ui.Button(UiStrings.Pixelate_Opt_Reset, (_, _) =>
        {
            if (Ui.Ask(popup, UiStrings.Pixelate_Opt_ResetQuestion, UiStrings.Pixelate_Opt_Reset, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK) return;
            ResetOptimizeOptions();
            FillList();
            FillOptimizeHistory();
        }).Tip(UiStrings.Pixelate_Opt_ResetTip);
        reset.Background = AppTheme.UnsavedBrush;
        reset.Foreground = Brushes.White;
        Ui.KeepFillOnHover(reset);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { reset, close } };
        var bottom = new DockPanel { LastChildFill = true, Margin = new Thickness(8, 4, 8, 8) };
        DockPanel.SetDock(buttons, Dock.Right);
        bottom.Children.Add(buttons);
        _optAuto.VerticalAlignment = VerticalAlignment.Center;
        bottom.Children.Add(_optAuto);
        var content = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        DockPanel.SetDock(history, Dock.Bottom);
        DockPanel.SetDock(presetButtons, Dock.Bottom);
        content.Children.Add(header);
        content.Children.Add(bottom);
        content.Children.Add(history);
        content.Children.Add(presetButtons);
        content.Children.Add(list);
        // 대상 도움말(F1): 표의 그 줄('불러오면 자동 최적화'는 만들 때 붙임).
        header.HelpAt("pixelate-optimize-settings", anchor: "Preset checklist");
        history.HelpAt("pixelate-optimize-settings", anchor: "Trial history");
        reset.HelpAt("pixelate-optimize-settings", anchor: "Reset");
        presetButtons.HelpAt("pixelate-optimize-settings", anchor: "Rename");
        popup.Content = content;
        popup.Closed += (_, _) =>
        {
            popup.Content = null;
            bottom.Children.Remove(_optAuto);
            historyScroll.Content = null;
            _optPresetList = null;
            _optResetButton = null;
            _optPresetButtonsUpdate = null;
            _optSettingsWindow = null;
            _settings.Save();
        };
        _optPresetList = list;
        _optResetButton = reset;
        _optPresetButtonsUpdate = UpdatePresetButtons;
        _optSettingsWindow = popup;
        UpdateOptimizeButtons();
        FillOptimizeHistory();
        popup.Show(HostWindow);
    }

    /// <summary>
    /// 자동 최적화 설정을 처음 설치한 상태로: 프리셋 목록을 기본 프리셋으로 바꾸고(체크·대표·단계 설정·칸별 최적화·예산·점수 기준 모두 처음 값 —
    /// 직접 만든 프리셋과 저장하지 않은 새 프리셋은 지움) '불러오면 자동 최적화'를 끈다. 지난 시도 기록과 최적화 되돌리기도 지운다.
    /// 왼쪽에 열린 프리셋이 기본 프리셋이면 그 처음 값을 불러오고, 아니면 고르지 않은 상태로 둔다(후보 줄은 그대로).
    /// </summary>
    private void ResetOptimizeOptions()
    {
        var fresh = OptimizePreset.BuiltIns();
        string? openId = _current?.BuiltIn;
        _opt.OptimizePresets.Clear();
        _opt.OptimizePresets.AddRange(fresh);
        _opt.AutoOptimizeOnLoad = false;
        _optAuto.IsChecked = false;
        _optResults.Clear();
        _optPresetBackup.Clear();
        _optRevertTo = null;
        _draft = null;
        _current = openId is null ? null : fresh.FirstOrDefault(p => p.BuiltIn == openId);
        if (_current is not null)
        {
            LoadPresetValues(_current, settingsToo: true);
            _panelEdited = false;
            SetRunPending(false);
        }
        _settings.Save();
        FillPresets();
        UpdateOptimizeButtons();
        RebuildTiles();
    }

    /// <summary>
    /// 자동 최적화 단추: 도는 동안 "취소", 아니면 "자동 최적화"(원본이 없거나 체크한 프리셋이 없으면 꺼짐 — 풍선에 까닭). 그래프·결과 한 줄은 한 번 돌린 뒤부터,
    /// 되돌리기는 끝난 뒤에만. 도는 동안 설정 창의 프리셋 편집은 끈다.
    /// </summary>
    private void UpdateOptimizeButtons()
    {
        bool running = _optCts is not null;
        bool any = _opt.OptimizePresets.Any(p => p.Enabled);
        _optRun.Content = Ui.IconLabel(running ? VectorIcon.X : VectorIcon.Sparkles, running ? UiStrings.Pixelate_Opt_Cancel : UiStrings.Pixelate_Opt_Toggle);
        _optRun.IsEnabled = _input is not null && (running || any);
        _optRun.Tip(running ? UiStrings.Pixelate_Opt_CancelTip : any ? UiStrings.Pixelate_Opt_ToggleTip : UiStrings.Pixelate_Opt_NoPresetTip);
        // 도는 동안 '취소'는 빨간 단추.
        if (running)
        {
            _optRun.Classes.Add(DangerClass);
            _optRun.Background = AppTheme.UnsavedBrush;
            _optRun.Foreground = Brushes.White;
        }
        else
        {
            _optRun.Classes.Remove(DangerClass);
            _optRun.ClearValue(BackgroundProperty);
            _optRun.ClearValue(ForegroundProperty);
        }
        _optGraph.IsVisible = running || _optGraph.HasData;
        UpdateContinueButton();
        _optRevert.IsVisible = !running && _optRevertTo is not null;
        if (_optPresetList is not null) _optPresetList.IsEnabled = !running;
        if (_optResetButton is not null) _optResetButton.IsEnabled = !running;
        _optPresetButtonsUpdate?.Invoke();
        _runButton.IsEnabled = _grPreview.IsEnabled = _input is not null && !running;
        UpdateRunPulse();
        _runButton.Tip(UiStrings.Pixelate_Run + "\n" + (_input is null ? UiStrings.Pixelate_RunNoSourceTip : UiStrings.Pixelate_RunTip));
        _optAuto.IsEnabled = !running;
    }

    private void SetRunPending(bool pending)
    {
        _runPending = pending;
        UpdateRunPulse();
    }

    /// <summary>
    /// 정리하기 단추 반짝임을 맞춘다: 고친 값이 아직 결과에 없고(<see cref="_runPending"/>) 누를 수 있으면 초록 바탕을 밝은 초록으로 천천히 오가게(0.9초씩, 끝없이),
    /// 아니면 멈춰 원래 초록으로.
    /// </summary>
    private void UpdateRunPulse()
    {
        bool want = _runPending && _runButton.IsEnabled;
        if (want == (_runPulse is not null)) return;
        if (!want)
        {
            _runPulse!.Cancel();
            _runPulse = null;
            return;
        }
        _runPulse = new CancellationTokenSource();
        var bright = AppTheme.Brush(Color.FromRgb(
            (byte)(AppTheme.SavedColor.R + (255 - AppTheme.SavedColor.R) * 0.45),
            (byte)(AppTheme.SavedColor.G + (255 - AppTheme.SavedColor.G) * 0.45),
            (byte)(AppTheme.SavedColor.B + (255 - AppTheme.SavedColor.B) * 0.45)));
        Ui.PulseBackground(_runButton, AppTheme.SavedBrush, bright, _runPulse.Token);
    }

    /// <summary>빨간 '취소' 단추에 붙이는 클래스(그때만 마우스를 올려도 빨강 유지 — <see cref="KeepFillOnHover"/>).</summary>
    private const string DangerClass = "danger";
    /// <summary>저장할 변경이 있는 저장 단추(파랑 바탕을 올림·누름에도 유지).</summary>
    private const string DirtyClass = "dirty";

    /// <summary>
    /// 자동 최적화 단추: 돌지 않으면 시작, 돌면 지금 도는 프리셋만 멈춘다(그때까지 찾은 1위는 남기고 다음 프리셋으로 — 다음 프리셋이 시작할 때까지 단추를 끔).
    /// 모두 멈추기는 단추 우클릭 '모두 취소'(<see cref="CancelAllOptimize"/>).
    /// </summary>
    private void OnOptimizeClicked()
    {
        if (_optCts is null)
        {
            StartOptimize();
            return;
        }
        if (_optRunCts is { } runs && _optRunIndex >= 0 && _optRunIndex < runs.Count) runs[_optRunIndex].Cancel();
        else _optCts.Cancel();
        _optRun.IsEnabled = false;
    }

    /// <summary>남은 프리셋까지 모두 멈춘다(그때까지 돈 프리셋의 결과는 보임 — 끝나면 단추가 다시 켜짐).</summary>
    private void CancelAllOptimize()
    {
        if (_optCts is null) return;
        _optCts.Cancel();
        _optRun.IsEnabled = false;
    }

    /// <summary>그래프 옆 한 줄과 그 풍선(<paramref name="tip"/>이 없으면 같은 글).</summary>
    private void SetOptText(string text, string? tip = null)
    {
        _optText.Text = text;
        ToolTip.SetTip(_optText, string.IsNullOrEmpty(text) ? null : tip ?? text);
    }

    /// <summary>
    /// '정리하기': 왼쪽 값으로 지금 고른 프리셋 하나를 돌려 후보 줄의 그 칸만 바꾼다(다른 후보는 그대로, 칸이 없으면 맨 앞에 새로 — 최적화를 켠 칸이 없으면 설정 그대로 한 번).
    /// 저장한 프리셋 그대로면 '이 설정만 다시 돌리기'와 같다(칸 이름 = 프리셋 이름, 찾은 설정을 프리셋에 써 넣음). 저장하지 않고 고쳤으면 돌릴 때마다 "이름_1", "이름_2"…
    /// 새 칸으로 돌리고 프리셋은 그대로 둔다(저장하지 않은 새 프리셋은 그 이름, 프리셋을 고르지 않았으면 "지금 설정"에 번호). 첫 준비가 끝나기 전에는 하지 않는다.
    /// </summary>
    private void RunCurrent()
    {
        if (_input is null || _optCts is not null || _appliedFrames is null) return;
        var panel = PanelPreset();
        var settings = WithAppliedFrames(ReadSettings());
        _panelEdited = false;
        if (_current is { } saved && !ReferenceEquals(saved, _draft) && saved.SameValues(panel))
        {
            StartOptimize([new PresetRun(saved.Clone(saved.Name), saved.Name, saved, saved, settings, Modified: false)], single: true);
            return;
        }
        panel.Name = NextRunName(_current?.Name ?? UiStrings.Pixelate_CurrentSettings);
        StartOptimize([new PresetRun(panel, panel.Name, _current, null, settings, Modified: true)], single: true);
    }

    /// <summary>고친 값으로 돌린 칸 이름 "이름_N": N = 후보 줄의 그 이름 칸 번호 중 가장 큰 것 + 1(프리셋 정리하면 다시 1부터).</summary>
    private string NextRunName(string name)
    {
        var names = _optimized.Values.Select(o => o.Name).ToHashSet();
        int last = 0;
        for (int n = 1; n <= names.Count; n++)
            if (names.Contains(UiStrings.FormatPixelate_Opt_ModifiedPreset(name: name, number: n))) last = n;
        return UiStrings.FormatPixelate_Opt_ModifiedPreset(name: name, number: last + 1);
    }

    /// <summary>
    /// '칸 나눠보기': 왼쪽 값으로 '칸 나눠보기' 칸 하나를 돌려 고른다 — 원본 위에 그 칸 나누기가 보이게 격자 보기를 켠다. '칸 맞추기 따로 최적화'가 켜져 있으면 격자 단계만
    /// (<see cref="PixelateOptimizer.RunGrid"/> — 정리하기의 격자 단계와 같은 예산이라 같은 칸 나누기), 꺼져 있으면 적힌 값 그대로 한 번. 프리셋에는 써 넣지 않는다.
    /// </summary>
    private void PreviewGrid()
    {
        if (_input is null || _optCts is not null || _appliedFrames is null) return;
        var panel = PanelPreset();
        panel.Name = UiStrings.Pixelate_Grid_Preview;
        _panelEdited = false;
        _showGrid.IsChecked = true;
        bool gridFirst = panel.GridFirst && !panel.LockGrid;
        StartOptimize([new PresetRun(panel, panel.Name, _current, null, WithAppliedFrames(ReadSettings()), Modified: true, AsIs: !gridFirst, GridOnly: gridFirst)],
            single: true);
    }

    /// <summary>
    /// 후보 칸 하나만 다시 돌리기: 저장한 프리셋 그대로 돌린 칸이면 그 프리셋의 지금 저장된 시작 설정으로(찾은 설정을 프리셋에 써 넣음),
    /// 고친 값으로 돌린 칸이면 그때의 값(지금 고정 색·뺀 색, 적용한 나누기)으로 다시 돌린다.
    /// </summary>
    private void RerunTile(OptimizedTile tile)
    {
        var spec = tile.Spec;
        if (!spec.Modified)
        {
            if (spec.Owner is { } preset && _opt.OptimizePresets.Contains(preset)) StartOptimize([SavedRun(preset)], single: true);
            return;
        }
        var s = spec.Settings;
        StartOptimize([spec with { Target = null, Settings = WithAppliedFrames(s with { Palette = s.Palette with { PinnedColors = _pinned, ExcludedColors = _excluded } }) }], single: true);
    }

    /// <summary>목록 프리셋을 저장한 시작 설정 그대로 돌리기(찾은 설정을 그 프리셋에 써 넣음).</summary>
    private PresetRun SavedRun(OptimizePreset p) => new(p.Clone(p.Name), p.Name, p, p, WithAppliedFrames(p.StartSettings()), Modified: false);

    /// <summary>자동 최적화 단추: 체크한 프리셋을 모두 저장한 시작 설정으로 돌려 후보 줄을 프리셋마다 1위 하나로 새로 채운다.</summary>
    private void StartOptimize() => StartOptimize([.. _opt.OptimizePresets.Where(p => p.Enabled).Select(SavedRun)], single: false);

    /// <summary>
    /// 프리셋 최적화를 배경에서 하나씩 돌린다(<see cref="PresetRun"/>마다 자기 시작 설정·칸별 최적화·예산·점수 기준).
    /// <paramref name="single"/>(정리하기·다시 돌리기)이면 후보 줄은 그대로 두고 그 칸 테두리에 노란 선을 돌리며 돌린다 — 같은 이름 칸이 없으면 맨 앞에 빈 칸을 먼저 만들고
    /// 끝나면 그 자리에 결과, 있으면 끝나면 그 칸만 바꾼다.
    /// 아니면(자동 최적화) 돌던 후보 만들기를 멈추고(결과가 섞이지 않게), 후보 줄을 돌릴 프리셋 칸(대기·최적화 중)으로 바꿔 프리셋이 끝날 때마다 그 1위로 채운다.
    /// 다 끝나면 고른 후보의 설정을 왼쪽에 불러온다(손으로 고친 값이 있으면 두고, 다시 돌리지 않음). 취소하면 남은 프리셋은 건너뛰고 그때까지 돈 프리셋
    /// (도는 중이던 프리셋은 그때까지 찾은 1위)을 보인다.
    /// </summary>
    private void StartOptimize(List<PresetRun> runs, bool single)
    {
        if (_optCts is not null || _input is not { } input) return;
        SetRunPending(false);
        // 첫 준비가 아직 끝나지 않았다면 그 결과의 슬롯을 기다린다. 프리셋마다 독립적으로 최초 분할하지 않는다.
        if (_appliedFrames is null)
        {
            _autoOptimizePending = true;
            if (_cts is null || _cts.IsCancellationRequested) Rerun();
            return;
        }
        if (runs.Count == 0) return;
        // 설정 그대로(AsIs — 처음 후보 줄·칸 나눠보기)면 바꿔 볼 항목 없이 시작 설정 한 번만.
        var options = runs.Select(r => r.AsIs ? r.Values.Options() with { Params = OptimizeParam.None, GridFirst = false } : r.Values.Options()).ToList();
        _optPresetBackup.Clear();
        foreach (var r in runs)
            if (r.Target is { } t) _optPresetBackup.TryAdd(t, t.Settings);
        _cts?.Cancel();
        _generation++;
        var image = input.Image;
        var cts = _optCts = new CancellationTokenSource();
        // 프리셋마다 따로 멈출 수 있게(취소 단추 = 지금 도는 프리셋만, 모두 취소 = cts).
        var runCts = runs.Select(_ => CancellationTokenSource.CreateLinkedTokenSource(cts.Token)).ToList();
        _optRunCts = runCts;
        _optRunIndex = 0;
        int gen = ++_optGeneration;
        _optRevertTo = ReadSettings();
        _optGraph.Clear();
        _optDone = 0;
        if (!single) _optResults.Clear();
        else foreach (var r in runs) _optResults.Remove(r.HistoryKey);
        FillOptimizeHistory();
        SetOptText(UiStrings.Pixelate_Opt_Preparing);
        _status.Text = UiStrings.Pixelate_Opt_Preparing;
        UpdateOptimizeButtons();
        _runningName = runs[0].Name;
        _runningTile = runs[0].Replace;
        if (!single)
        {
            _optRankBackup = [.. _candidates.Where(_optimized.ContainsKey).Select(c => (c, _optimized[c]))];
            _candidates.Clear();
            _optimized.Clear();
            _userPicked = false;
            _optPending = [.. runs.Select(r => r.Name)];
        }
        // 하나만 돌리는데 같은 이름 칸이 없으면 맨 앞에 빈 칸을 먼저 만든다 — 체크한 프리셋의 '돌리지 않음' 칸이 있으면 그 칸이 돈다.
        else _singlePending = runs[0].Replace is not null
            || _candidates.Any(c => _optimized.TryGetValue(c, out var o) && o.Name == runs[0].Name) || IdlePresets().Any(p => p.Name == runs[0].Name)
            ? null : runs[0].Name;
        RebuildTiles();
        // 고른 칸을 다시 돌리면 그 칸을 누른 것과 같게 지금까지의 1위를 큰 미리보기에 따라 보인다(고른 채로 중간 결과가 안 보이지 않게).
        if (single && _tiles.Children.OfType<CandidateTile>().Any(t => t.IsRunning && ReferenceEquals(t.Candidate, _selected))) WatchLive();
        var clock = Stopwatch.StartNew();
        Task.Run(() =>
        {
            var done = new List<OptimizeRun>();
            // 프리셋마다 시작 설정이 다를 수 있다: 배경 지우기·프레임 나누기가 같으면 준비한 원본을 함께 쓴다(SourceFor).
            try
            {
                for (int k = 0; k < runs.Count && !cts.IsCancellationRequested; k++)
                {
                    var run = runs[k];
                    var token = runCts[k].Token;
                    var running = (run.Name, k + 1, runs.Count, run.Target);
                    Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) OnOptimizePresetStarted(running); });
                    PixelateSource src;
                    PixelateOptimizeResult result;
                    try
                    {
                        src = SourceFor(image, run.Settings);
                        token.ThrowIfCancellationRequested();
                        var full = (src, run.Settings);
                        Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) _optRunningFull = full; });
                        if (src.Split.Frames.Count == 0)
                        {
                            Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) EndOptimize(UiStrings.Pixelate_Status_NoSprite); });
                            return;
                        }
                        // 도중에 이 프리셋만 멈추면 그때까지 찾은 1위를 돌려준다(멈춤 까닭 = 취소).
                        result = run.GridOnly
                            ? PixelateOptimizer.RunGrid(src, run.Settings, options[k], p => Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) OnOptimizeProgress(p); }), token)
                            : PixelateOptimizer.Run(src, run.Settings, options[k], p => Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) OnOptimizeProgress(p); }), token);
                    }
                    catch (OperationCanceledException) when (!cts.IsCancellationRequested)
                    {
                        // 첫 시도 전(또는 뽑아서 찾은 1위를 모든 프레임에 적용하는 중)에 이 프리셋만 멈춤: 결과 없이 건너뛰고 다음 프리셋으로.
                        if (!single) Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) OnOptimizePresetSkipped(); });
                        continue;
                    }
                    var completed = new OptimizeRun(run, run.GridOnly ? options[k].Params & OptimizeParam.Grid : options[k].Params, src, result);
                    done.Add(completed);
                    if (!single) Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) OnOptimizePresetDone(completed); });
                }
                Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) OnOptimizeFinished(done, runs.Count, clock.Elapsed, single); });
            }
            catch (OperationCanceledException)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (gen != _optGeneration) return;
                    if (done.Count > 0) OnOptimizeFinished(done, runs.Count, clock.Elapsed, single);
                    else EndOptimize(UiStrings.Pixelate_Opt_Stop_Cancelled);
                });
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException or AggregateException)
            {
                var message = ex is AggregateException agg ? agg.Flatten().InnerExceptions[0].Message : ex.Message;
                Dispatcher.UIThread.Post(() => { if (gen == _optGeneration) EndOptimize(UiStrings.FormatPixelate_Status_Error(message: message)); });
            }
        });
    }

    /// <summary>돌던 최적화를 멈추고 결과는 버린다(설정을 바꿔 다시 돌릴 때·창을 닫을 때).</summary>
    private void StopOptimize()
    {
        if (_optCts is null) return;
        _optCts.Cancel();
        _optGeneration++;
        EndOptimize(UiStrings.Pixelate_Opt_Stop_Cancelled);
    }

    private void EndOptimize(string message, string? tip = null)
    {
        _optCts?.Dispose();
        _optCts = null;
        _optRunningFull = null;
        CancelFullLivePreview();
        _fullLiveShown = false;
        if (_optRunCts is { } runCts)
            foreach (var c in runCts) c.Dispose();
        _optRunCts = null;
        _runningName = null;
        _runningTile = null;
        UpdateZoomOptInfo();
        // 미리보기를 그렸던 칸은 다시 그려 원래 썸네일로(취소·오류로 결과 없이 끝난 경우).
        bool rebuild = _optPending is not null || _singlePending is not null || _livePreview is not null
            || _tiles.Children.OfType<PendingTile>().Any(t => t.IsRunning);
        _singlePending = null;
        _livePreview = null;
        _livePreviewDirty = false;
        // 프리셋 결과 없이 끝났으면(취소·오류) 돌리기 전 후보 칸을 되돌린다.
        if (_optPending is not null)
        {
            _optPending = null;
            if (_candidates.Count == 0 && _optRankBackup is { } backup)
                foreach (var (candidate, tile) in backup)
                {
                    _candidates.Add(candidate);
                    _optimized[candidate] = tile;
                }
        }
        if (rebuild) RebuildTiles();
        else MarkRunning();
        StopWatchingLive();
        _optRankBackup = null;
        SetOptText(message, tip);
        UpdateOptimizeButtons();
    }

    /// <summary>모든 프리셋을 돌리는 중 첫 시도 전에 그 프리셋만 취소함: 기다리던 칸을 결과 없이 지우고 다음 프리셋으로.</summary>
    private void OnOptimizePresetSkipped()
    {
        if (_optPending is not { Count: > 0 } pending) return;
        pending.RemoveAt(0);
        _runningName = pending.Count > 0 ? pending[0] : null;
        _livePreview = null;
        _livePreviewDirty = false;
        RebuildTiles();
        StopWatchingLive();
    }

    /// <summary>모든 프리셋을 돌리는 중 프리셋 하나가 끝남: 그 1위를 기다리던 칸 자리에 넣고(사용자가 고르지 않았으면 첫 결과를 고름) 그 설정을 프리셋에 써 넣는다.</summary>
    private void OnOptimizePresetDone(OptimizeRun run)
    {
        _runGraphs[run] = _optGraph.Snapshot();
        WriteOptimized(run.Spec.Target, run.Result.Best.Settings);
        if (_optPending is not { } pending) return;
        var c = WithColorEdits(run.Result.Best);
        _candidates.Add(c);
        _optimized[c] = OptimizedTile.Of(run, _runGraphs.GetValueOrDefault(run));
        if (pending.Count > 0) pending.RemoveAt(0);
        _runningName = pending.Count > 0 ? pending[0] : null;
        _livePreview = null;
        _livePreviewDirty = false;
        if (_watchingLive)
        {
            // 보던 도는 칸이 끝남: 그 결과 칸을 고른다.
            _watchingLive = false;
            _beforeLive = null;
            _selected = c;
        }
        else if (!_userPicked && _candidates.Count == 1) _selected = c;
        RebuildTiles();
        if (ReferenceEquals(_selected, c)) Select(c);
    }

    /// <summary>
    /// 최적화가 찾은 설정을 목록의 프리셋에 써 넣는다(<see cref="OptimizePreset.Canonical"/> 모양 — 고정 색·뺀 색과 그림마다 다른 격자 값은 빼고, 칸별 최적화·기준은
    /// 그대로라 최적화를 끄고 그 값에서 손으로 고치기 쉽다). 그 프리셋이 왼쪽에 열려 있으면 왼쪽 값도 바로 바꾼다(그림마다 다른 격자 값까지 — 저장 단추는 저장된 그대로).
    /// 파일 저장은 최적화가 끝날 때 한 번.
    /// </summary>
    private void WriteOptimized(OptimizePreset? target, PixelateSettings settings)
    {
        if (target is null) return;
        // 분할 슬롯은 실행용일 뿐이다. 저장할 프리셋의 미적용 나누기 입력은 덮지 않는다.
        settings = settings with { Frames = ReferenceEquals(target, _current) ? ReadSettings().Frames : target.StartSettings().Frames };
        target.Settings = OptimizePreset.Serialize(settings);
        if (!ReferenceEquals(target, _current)) return;
        var shown = settings with { Palette = settings.Palette with { PinnedColors = _pinned, ExcludedColors = _excluded } };
        if (shown.Key() == ReadSettings().Key()) return;
        // 왼쪽에는 단계 설정만 다시 불러온다(칸별 최적화·최적화 기준은 사용자가 고치던 값 그대로 — 저장하지 않은 기준 변경을 지우지 않게).
        LoadSettings(shown);
        UpdateEnabled();
        UpdateSaveState();
    }

    /// <summary>프리셋 하나를 돌리기 시작함: 그래프·시도 수를 새로(프리셋마다 점수 기준이 달라 이어 그리지 않음).</summary>
    private void OnOptimizePresetStarted((string Name, int Index, int Count, OptimizePreset? Target) running)
    {
        _optRunning = (running.Name, running.Index, running.Count);
        _optRunningTarget = running.Target;
        // 이 프리셋부터 취소 단추가 이 돌림을 멈춘다(앞 프리셋을 멈춘 뒤 꺼 둔 단추를 다시 켬).
        _optRunIndex = running.Index - 1;
        UpdateOptimizeButtons();
        // 새 프리셋은 빈 칸에서 시작(앞 프리셋의 1위 그림이 남지 않게).
        _livePreview = null;
        _livePreviewDirty = false;
        _fullLiveShown = false;
        CancelFullLivePreview();
        if (_runningName != running.Name)
        {
            _runningName = running.Name;
            MarkRunning();
        }
        _optLiveBest = double.NegativeInfinity;
        _optGridStage = false;
        _optDone = 0;
        _optPresetClock.Restart();
        _optGraph.Clear();
        var text = UiStrings.FormatPixelate_Opt_PresetLine(name: running.Name, summary: UiStrings.Pixelate_Opt_Preparing);
        SetOptText(text);
        _status.Text = text;
        if (_optRunningMarker is { } marker) marker.Text = RunningMarker();
    }

    private void OnOptimizeProgress(PixelateOptimizeProgress p)
    {
        _optDone = Math.Max(_optDone, p.Done);
        bool restarted = p.GridStage != _optGridStage;
        if (restarted)
        {
            _optGridStage = p.GridStage;
            _optLiveBest = double.NegativeInfinity;
            _optGraph.Clear();
        }
        _optGraph.Add(p.BestScore, p.Pass);
        // 이번 시도가 지금까지 1위면(점수가 최고 점수와 같고 칸 크기 범위 안) 그 설정을 바로 프리셋에 — 열려 있으면 왼쪽 값이 실시간으로 바뀐다.
        var latest = p.Latest.Candidate;
        if (p.Latest.InScale && p.BestScore > _optLiveBest && Math.Abs(latest.Score.Total - p.BestScore) < 1e-9)
        {
            _optLiveBest = p.BestScore;
            WriteOptimized(_optRunningTarget, latest.Settings);
            // 도는 칸에 지금까지의 1위 그림 — 1위가 바뀔 때만, 너무 자주면 선 시계가 미뤄 0.2초에 한 번.
            _livePreview = latest;
            _livePreviewDirty = true;
            if (_livePreviewClock.Elapsed.TotalSeconds >= LivePreviewSeconds) ShowLivePreview();
        }
        var text = UiStrings.FormatPixelate_Opt_Progress(
            name: _optRunning.Name,
            index: _optRunning.Index,
            count: _optRunning.Count,
            pass: _optGraph.Pass,
            done: _optDone,
            total: p.Budget == 0 ? UiStrings.Pixelate_Opt_Unlimited : p.Budget.ToString(CultureInfo.CurrentCulture),
            score: _optGraph.Best.ToString("0.0", CultureInfo.CurrentCulture));
        SetOptText(text);
        _status.Text = text;
        if (_optRunningMarker is { } marker) marker.Text = RunningMarker();
        if (_watchingLive)
        {
            UpdateZoomOptInfo(reloadGraph: restarted);
            if (!restarted) _zoom.AddGraphPoint(p.BestScore, p.Pass);
        }
    }

    /// <summary>
    /// 끝난 프리셋마다 1위 하나를 프리셋 순서대로 후보로 넣고(칸 제목 = 프리셋 이름), 고른 후보(보통 첫 후보)의 설정을 왼쪽에 불러와 고른다. 결과 한 줄 = 돈 프리셋 수·걸린 시간
    /// (풍선에 프리셋마다 결과), 시도 기록은 프리셋마다 기억한다(설정 창에서 고른 프리셋의 것을 보임).
    /// <paramref name="single"/>(정리하기·다시 돌리기)이면 다른 후보는 두고 같은 이름의 칸만 같은 자리에서 바꾼다(없으면 맨 앞에 — 돌기 시작할 때 만든 빈 칸 자리,
    /// '돌리지 않음' 칸을 돌렸으면 후보 칸 끝 — 그 칸 자리).
    /// </summary>
    private void OnOptimizeFinished(IReadOnlyList<OptimizeRun> runs, int count, TimeSpan elapsed, bool single = false)
    {
        if (runs.Count == 0)
        {
            EndOptimize(UiStrings.Pixelate_Opt_Stop_Cancelled);
            return;
        }
        // 도는 동안 사용자가 끝난 프리셋 칸을 골랐으면 다 끝난 뒤에도 그 칸(같은 자리)을 고른 채로 둔다.
        int picked = !single && _optPending is not null && _userPicked && _selected is { } sel ? _candidates.IndexOf(sel) : -1;
        _watchingLive = false;
        _beforeLive = null;
        _optPending = null;
        bool intoIdle = single && _singlePending is null;
        _singlePending = null;
        _runningName = null;
        _livePreview = null;
        _livePreviewDirty = false;
        if (!single)
        {
            _candidates.Clear();
            _optimized.Clear();
            _optResults.Clear();
        }
        var lines = new List<string>();
        PixelateCandidate? first = null;
        var sourceOf = new Dictionary<PixelateCandidate, PixelateSource>(ReferenceEqualityComparer.Instance);
        foreach (var run in runs)
        {
            WriteOptimized(run.Spec.Target, run.Result.Best.Settings);
            _optResults[run.Spec.HistoryKey] = (run.Result, run.Params);
            lines.Add(UiStrings.FormatPixelate_Opt_PresetLine(name: run.Spec.Name, summary: OptimizeDone(run.Result)));
            var c = WithColorEdits(run.Result.Best);
            int at = single && run.Spec.Replace is { } replacing
                ? _candidates.FindIndex(x => _optimized.TryGetValue(x, out var o) && ReferenceEquals(o, replacing))
                : single ? _candidates.FindIndex(x => _optimized.TryGetValue(x, out var o) && o.Name == run.Spec.Name) : -1;
            if (at >= 0)
            {
                _optimized.Remove(_candidates[at]);
                _candidates[at] = c;
            }
            // 새로 돌린 칸(같은 이름이 없음)은 맨 앞에('돌리지 않음' 칸을 돌렸으면 그 자리인 후보 끝에), 모든 프리셋을 돌릴 때는 프리셋 순서대로.
            else if (single && !intoIdle) _candidates.Insert(0, c);
            else _candidates.Add(c);
            sourceOf[c] = run.Source;
            first ??= c;
            _optimized[c] = OptimizedTile.Of(run, _runGraphs.Remove(run, out var graph) ? graph : _optGraph.Snapshot());
        }
        _runGraphs.Clear();
        // 고를 후보: 도는 동안 사용자가 고른 칸, 아니면 모든 프리셋을 돌렸으면 지금 열린 프리셋의 칸(없으면 첫 칸), 하나만 돌렸으면 그 칸.
        var opened = !single && _current is { } cur ? _candidates.FirstOrDefault(x => _optimized.TryGetValue(x, out var o) && ReferenceEquals(o.Spec.Owner, cur)) : null;
        var best = picked >= 0 && picked < _candidates.Count ? _candidates[picked] : opened ?? first!;
        // 하나만 돌린 칸(정리하기·다시 돌리기·이 프리셋만 돌리기)은 사용자가 직접 돌린 것이라 그 칸을 누른 것과 같게 고른 칸으로 친다.
        _userPicked = single;
        // 고른 후보의 준비한 원본(배경 지운 모습)을 불러온다.
        if (sourceOf.GetValueOrDefault(best) is { } src && !ReferenceEquals(_prepared, src))
        {
            _prepared = src;
            _sourceView.SetImage(_input!.Image, src.Cleaned);
            RefreshOutline();
            _sourceView.SetFrames(_appliedFrames!.ManualRegions!.Select(r => new Rectangle(r.X, r.Y, r.Width, r.Height)).ToArray());
            ShowSampledFrames();
        }
        // 왼쪽 값: 돌리는 동안 손으로 고친 값이 없으면 고른 후보의 프리셋·칸별 최적화·기준·설정을 불러온다(고친 값은 덮지 않음).
        if (!_panelEdited) LoadCandidatePanel(best);
        // 써 넣은 프리셋을 파일에 남긴다(아직 저장하지 않은 새 프리셋은 저장 단추를 눌러야 들어감).
        if (runs.Any(r => r.Spec.Target is { } t && !ReferenceEquals(t, _draft))) _settings.Save();
        UpdateSaveState();
        RebuildTiles();
        Select(best);

        // 프리셋 하나만 돌렸으면 그 프리셋의 결과 한 줄, 아니면 돈 프리셋 수·걸린 시간.
        var summary = single ? lines[0] : UiStrings.FormatPixelate_Opt_PresetsDone(
            done: runs.Count,
            count: count,
            seconds: elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture));
        if (runs.Count < count || runs[^1].Result.StoppedReason == OptimizeStop.Cancelled) summary += " · " + UiStrings.Pixelate_Opt_Stop_Cancelled;
        EndOptimize(summary, string.Join("\n", lines));
        _status.Text = best.Result.Failed ? summary + " · " + FailureNote(best.Result) : summary;
        FillOptimizeHistory();
    }

    /// <summary>프리셋 하나의 결과 한 줄: "돌림 k번 · a점 → b점 · 시도 n번 · t초 · 까닭".</summary>
    private static string OptimizeDone(PixelateOptimizeResult result)
    {
        string reason = result.StoppedReason switch
        {
            OptimizeStop.Trials => UiStrings.Pixelate_Opt_Stop_Trials,
            OptimizeStop.Time => UiStrings.Pixelate_Opt_Stop_Time,
            OptimizeStop.Cancelled => UiStrings.Pixelate_Opt_Stop_Cancelled,
            _ => UiStrings.Pixelate_Opt_Stop_Done,
        };
        var ci = CultureInfo.CurrentCulture;
        bool sampled = result.SampledFrames > 0;
        var line = UiStrings.FormatPixelate_Opt_Done(
            passes: result.Passes.Count,
            start: result.Start.Score.Total.ToString("0.0", ci),
            // 뽑아서 찾았으면 화살표는 같은 프레임끼리(뽑은 프레임 점수), 모든 프레임에 적용한 점수는 뒤에 따로.
            best: (sampled ? result.SampledBestScore : result.Best.Score.Total).ToString("0.0", ci),
            trials: result.Trials.Count,
            seconds: result.Elapsed.TotalSeconds.ToString("0.0", ci),
            reason: reason);
        return sampled
            ? line + " · " + UiStrings.FormatPixelate_Opt_Sampled(sampled: result.SampledFrames, total: result.TotalFrames, score: result.Best.Score.Total.ToString("0.0", ci))
            : line;
    }

    /// <summary>
    /// 시도 기록 표: 설정 창에서 고른 프리셋의 마지막 결과 한 줄과 점수 순 상위 50개(순위·점수·바꾼 값). 그 프리셋을 이번에 돌리지 않았으면 그 안내만.
    /// </summary>
    private void FillOptimizeHistory()
    {
        _optTable.Children.Clear();
        _optTable.RowDefinitions.Clear();
        if ((_optPresetList?.SelectedItem as ListBoxItem)?.Tag is not OptimizePreset preset || _optResults.Count == 0) return;
        void Cell(string text, int row, int col, bool bold, int span = 1)
        {
            var t = new TextBlock
            {
                Text = text,
                Foreground = bold ? AppTheme.TextBrush : AppTheme.DimTextBrush,
                FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
                FontSize = AppTheme.SmallFontSize,
                Margin = new Thickness(4, 1),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetRow(t, row);
            Grid.SetColumn(t, col);
            Grid.SetColumnSpan(t, span);
            _optTable.Children.Add(t);
        }
        _optTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        if (!_optResults.TryGetValue(preset, out var last))
        {
            Cell(UiStrings.Pixelate_Opt_HistoryEmpty, 0, 0, false, 3);
            return;
        }
        Cell(OptimizeDone(last.Result), 0, 0, false, 3);
        _optTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Cell(UiStrings.Pixelate_Opt_ColRank, 1, 0, true);
        Cell(UiStrings.Pixelate_Opt_ColScore, 1, 1, true);
        Cell(UiStrings.Pixelate_Opt_ColSettings, 1, 2, true);
        var rows = last.Result.Top(50);
        for (int i = 0; i < rows.Count; i++)
        {
            var t = rows[i];
            int row = i + 2;
            _optTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Cell((i + 1).ToString(CultureInfo.CurrentCulture), row, 0, false);
            Cell(t.Score.Total.ToString("0.0", CultureInfo.CurrentCulture), row, 1, false);
            Cell(OptimizeSummary(t, last.Params) + (t.Candidate.Index == 0 ? " · " + UiStrings.Pixelate_Opt_StartRow : ""), row, 2, false);
        }
    }

    /// <summary>시도 하나에서 고른 항목의 값(칸 크기는 실제로 쓴 크기).</summary>
    private static string OptimizeSummary(PixelateTrial t, OptimizeParam p)
    {
        var ci = CultureInfo.CurrentCulture;
        var s = t.Settings;
        var parts = new List<string>();
        string OnOff(bool on) => on ? UiStrings.Pixelate_Opt_On : UiStrings.Pixelate_Opt_Off;
        if (p.HasFlag(OptimizeParam.Scale)) parts.Add(UiStrings.FormatPixelate_Opt_SumScale(scale: t.Result.Scale.ToString("0.##", ci)));
        if ((p & (OptimizeParam.OffsetX | OptimizeParam.OffsetY)) != 0 && s.Grid.Mode == GridMode.Manual)
            parts.Add($"{UiStrings.Pixelate_Grid_Offset} {s.Grid.OffsetX.ToString("0.##", ci)}, {s.Grid.OffsetY.ToString("0.##", ci)}");
        if (p.HasFlag(OptimizeParam.GridJitter) && s.Grid.Mode == GridMode.Auto)
            parts.Add(UiStrings.FormatPixelate_Opt_SumJitter(percent: (s.Grid.Jitter * 100).ToString("0", ci)));
        if (p.HasFlag(OptimizeParam.GridSource) && s.Grid.Mode == GridMode.Auto)
            parts.Add($"{UiStrings.Pixelate_Grid_Source} {SourceName(s.Grid.Source)}");
        if (p.HasFlag(OptimizeParam.Colors)) parts.Add(UiStrings.FormatPixelate_Opt_SumColors(count: t.Result.ResolvedColors));
        if (p.HasFlag(OptimizeParam.DownsampleMode))
            parts.Add(s.Downsample.Mode switch
            {
                DownsampleMode.Median => UiStrings.Pixelate_Ds_Median,
                DownsampleMode.Center => UiStrings.Pixelate_Ds_Center,
                DownsampleMode.Mean => UiStrings.Pixelate_Ds_Mean,
                DownsampleMode.CenterWeighted => UiStrings.Pixelate_Ds_CenterWeighted,
                DownsampleMode.ClusterWeighted => UiStrings.Pixelate_Ds_ClusterWeighted,
                _ => UiStrings.Pixelate_Ds_Mode,
            });
        if (p.HasFlag(OptimizeParam.BorderFraction)) parts.Add($"{UiStrings.Pixelate_Opt_Border} {(s.Downsample.BorderFraction * 100).ToString("0", ci)}%");
        if (p.HasFlag(OptimizeParam.AlphaThreshold)) parts.Add($"{UiStrings.Pixelate_Opt_Alpha} {(s.Downsample.AlphaThreshold * 100).ToString("0", ci)}%");
        if (p.HasFlag(OptimizeParam.SnapStep)) parts.Add($"{UiStrings.Pixelate_Opt_Snap} {s.Downsample.SnapStep.ToString(ci)}");
        if (p.HasFlag(OptimizeParam.OutlineDarkness)) parts.Add($"{UiStrings.Pixelate_Opt_Darkness} {s.Palette.OutlineDarkness.ToString("0.00", ci)}");
        if (p.HasFlag(OptimizeParam.Cleanup))
            parts.Add($"{UiStrings.Pixelate_Opt_SumOrphans} {OnOff(s.Cleanup.RemoveOrphans)}, {UiStrings.Pixelate_Opt_SumHoles} {OnOff(s.Cleanup.FillHoles)}, {UiStrings.Pixelate_Opt_SumJaggies} {OnOff(s.Cleanup.ReduceJaggies)}");
        if (p.HasFlag(OptimizeParam.Dither))
            parts.Add(s.Palette.Dither switch
            {
                PaletteDither.Bayer2 => UiStrings.Pixelate_Dither_Bayer2,
                PaletteDither.Bayer4 => UiStrings.Pixelate_Dither_Bayer4,
                _ => UiStrings.Pixelate_Dither_None,
            });
        if (p.HasFlag(OptimizeParam.OutlineFit)) parts.Add(FitName(s.Cleanup.OutlineFit));
        if (p.HasFlag(OptimizeParam.PaletteMethod))
            parts.Add(s.Palette.Method switch
            {
                PaletteMethod.MedianCut => UiStrings.Pixelate_Pal_MedianCut,
                PaletteMethod.OkLch => UiStrings.Pixelate_Pal_OkLch,
                PaletteMethod.DistanceGroups => UiStrings.Pixelate_Pal_DistanceGroups,
                PaletteMethod.Existing => UiStrings.Pixelate_Pal_Existing,
                PaletteMethod.KeepOriginal => UiStrings.Pixelate_Pal_Keep,
                _ => UiStrings.Pixelate_Pal_KMeans,
            });
        if (p.HasFlag(OptimizeParam.GroupRange) && s.Palette.Method == PaletteMethod.OkLch)
            parts.Add($"{UiStrings.Pixelate_Pal_OkLchRange} L {s.Palette.OkLchMaxL.ToString("0.000", ci)} C {s.Palette.OkLchMaxC.ToString("0.000", ci)} H {s.Palette.OkLchMaxH.ToString("0.#", ci)}°");
        if (p.HasFlag(OptimizeParam.GroupRange) && s.Palette.Method == PaletteMethod.DistanceGroups)
            parts.Add($"{UiStrings.Pixelate_Pal_GroupRadius} {s.Palette.GroupRadius.ToString("0.000", ci)}");
        if (s.Palette.Method is PaletteMethod.KMeans or PaletteMethod.MedianCut or PaletteMethod.OkLch or PaletteMethod.DistanceGroups)
        {
            if (p.HasFlag(OptimizeParam.PaletteColorSource))
                parts.Add(s.Palette.ColorSource == PaletteColorSource.Mean ? UiStrings.Pixelate_Pal_Source_Mean : UiStrings.Pixelate_Pal_Source_Original);
            if (p.HasFlag(OptimizeParam.EdgeWeight) && s.Palette.ColorSource == PaletteColorSource.Original)
                parts.Add($"{UiStrings.Pixelate_Opt_EdgeWeight} {s.Palette.EdgeWeight.ToString("0.00", ci)}");
            if (p.HasFlag(OptimizeParam.DistinctHues))
                parts.Add(s.Palette.KeepDistinctHues
                    ? $"{UiStrings.Pixelate_Pal_Distinct} {s.Palette.DistinctMinHue.ToString("0", ci)}°"
                    : $"{UiStrings.Pixelate_Pal_Distinct} {OnOff(false)}");
        }
        if (p.HasFlag(OptimizeParam.ColorDistance) && s.Palette.Method != PaletteMethod.KeepOriginal)
        {
            parts.Add(s.Palette.ColorDistance switch
            {
                ColorDistanceMode.OkLab => UiStrings.Pixelate_Pal_Distance_OkLab,
                ColorDistanceMode.Ciede2000 => UiStrings.Pixelate_Pal_Distance_Ciede2000,
                _ => $"{UiStrings.Pixelate_Pal_Distance_OkLchHue} {s.Palette.HueWeight.ToString("0.##", ci)}",
            });
        }
        if (p.HasFlag(OptimizeParam.ShadeFamily) && s.Palette.Method != PaletteMethod.KeepOriginal)
            parts.Add($"{UiStrings.Pixelate_Pal_ShadeFamily} {OnOff(s.Palette.PreferShadeFamily)}");
        if (p.HasFlag(OptimizeParam.SnapOutline)) parts.Add($"{UiStrings.Pixelate_Opt_SnapOutline} {OnOff(s.Palette.SnapOutline)}");
        if (p.HasFlag(OptimizeParam.StickerBorder)) parts.Add($"{UiStrings.Pixelate_Bg_Sticker} {OnOff(s.Background.RemoveStickerBorder)}");
        if (s.Cleanup.OutlineFit == OutlineFit.Vector)
        {
            if (p.HasFlag(OptimizeParam.VectorTolerance)) parts.Add($"{UiStrings.Pixelate_Clean_VectorTolerance} {s.Cleanup.VectorTolerance.ToString("0.00", ci)}");
            if (p.HasFlag(OptimizeParam.VectorBlob)) parts.Add($"{UiStrings.Pixelate_Clean_VectorBlob} {s.Cleanup.VectorBlobCells.ToString("0", ci)}");
            if (p.HasFlag(OptimizeParam.VectorCornerAngle) && s.Cleanup.VectorCleanLines)
                parts.Add($"{UiStrings.Pixelate_Clean_VectorCorner} {s.Cleanup.VectorCornerAngle.ToString("0", ci)}°");
        }
        return string.Join(" · ", parts);
    }

    /// <summary>최적화 전으로 되돌린다: 최적화가 값을 써 넣은 프리셋은 그 전 설정으로, 왼쪽 값도 최적화 전으로(열린 프리셋을 되돌렸으면 그 값).</summary>
    private void RevertOptimize()
    {
        if (_optRevertTo is not { } s) return;
        StopOptimize();
        _optRevertTo = null;
        foreach (var (preset, settings) in _optPresetBackup) preset.Settings = settings;
        bool restoredCurrent = _current is { } cur && _optPresetBackup.ContainsKey(cur);
        if (_optPresetBackup.Keys.Any(p => !ReferenceEquals(p, _draft))) _settings.Save();
        _optPresetBackup.Clear();
        if (restoredCurrent) LoadPresetValues(_current!, settingsToo: true);
        else LoadSettings(s);
        UpdateOptimizeButtons();
        Changed();
    }

    // ───────────── 적용·AI ─────────────

    /// <summary>고른 후보를 넣는다. <paramref name="newDocument"/>면 넣기 설정과 관계없이 새 탭의 새 문서로(결과 크기·프레임·길이 그대로).</summary>
    private void Apply(PixelateCandidate c, bool newDocument)
    {
        if (_input is not { } input) return;
        SaveOptions();
        _apply(new PixelateOutcome(input, c.Result, newDocument || _outDoc.On() || !_canInsertLayer, _growCanvas.On(), (int)_outDuration.NumValue(), _outPalette.On(),
            _aiTouch.On(), _aiPrompt.Text ?? "", ProviderId, _aiReference.On()));
    }

    private string ProviderId => Ai.AiProvider.All[Math.Clamp(_aiProvider.SelectedIndex, 0, Ai.AiProvider.All.Count - 1)].Id;

    private void AskAiToRank()
    {
        if (_input is not { } input || _candidates.Count == 0) return;
        var top = _candidates.Take((int)_aiRankCount.NumValue()).ToList();
        var list = string.Join(", ", top.Select((c, i) => UiStrings.FormatPixelate_Ai_RankItem(
            index: i + 1,
            score: c.Score.Total.ToString("0.0", CultureInfo.CurrentCulture),
            colors: c.Result.Palette.Count,
            width: c.Result.Size.Width,
            height: c.Result.Size.Height)));
        var images = new List<PixelImage> { input.Image };
        images.AddRange(top.Select(c => Strip(c.Result.CommonFrames())));
        _askAi(ProviderId, UiStrings.FormatPixelate_Ai_RankPrompt(count: top.Count, list: list), images);
    }

    /// <summary>프레임을 1px 띄워 가로로 이은 그림(AI에 후보 하나를 한 장으로 보냄).</summary>
    private static PixelImage Strip(IReadOnlyList<PixelImage> frames)
    {
        int w = frames.Sum(f => f.Width) + Math.Max(0, frames.Count - 1), h = frames.Max(f => f.Height);
        var strip = new PixelImage(Math.Max(1, w), Math.Max(1, h));
        int x = 0;
        foreach (var f in frames)
        {
            strip.Blit(f, x, 0);
            x += f.Width + 1;
        }
        return strip;
    }

    // ───────────── 프리셋 ─────────────

    /// <summary>프리셋 목록을 다시 채우는 중(고름 바뀜을 프리셋 고르기로 보지 않음).</summary>
    private bool _presetFilling;

    /// <summary>점수 항목별 비중 칸: 이름, 풍선, 읽기, 바꾼 사본.</summary>
    private static readonly (Func<string> Label, Func<string?> Tip, Func<ScoreWeights, double> Get, Func<ScoreWeights, double, ScoreWeights> With)[] WeightFields =
    [
        (() => UiStrings.Pixelate_Score_Fidelity, () => null, w => w.Fidelity, (w, v) => w with { Fidelity = v }),
        (() => UiStrings.Pixelate_Score_Orphans, () => null, w => w.Orphans, (w, v) => w with { Orphans = v }),
        (() => UiStrings.Pixelate_Score_OutlineGaps, () => null, w => w.OutlineGaps, (w, v) => w with { OutlineGaps = v }),
        (() => UiStrings.Pixelate_Score_Colors, () => null, w => w.Colors, (w, v) => w with { Colors = v }),
        (() => UiStrings.Pixelate_Score_Consistency, () => null, w => w.Consistency, (w, v) => w with { Consistency = v }),
        (() => UiStrings.Pixelate_Score_Grid, () => null, w => w.Grid, (w, v) => w with { Grid = v }),
        (() => UiStrings.Pixelate_Score_OutlineThin, () => null, w => w.OutlineThin, (w, v) => w with { OutlineThin = v }),
        (() => UiStrings.Pixelate_Score_LineRegularity, () => null, w => w.LineRegularity, (w, v) => w with { LineRegularity = v }),
        (() => UiStrings.Pixelate_Score_ColorShift, () => UiStrings.Pixelate_Score_ColorShift_Tip, w => w.ColorShift, (w, v) => w with { ColorShift = v }),
        (() => UiStrings.Pixelate_Score_BlockRepetition, () => UiStrings.Pixelate_Score_BlockRepetition_Tip, w => w.BlockRepetition, (w, v) => w with { BlockRepetition = v }),
    ];

    /// <summary>지금 왼쪽 값으로 만든 프리셋(이름 없음): 단계 설정(고정 색·뺀 색 빼고)·칸별 최적화·'0. 최적화 기준'.</summary>
    private OptimizePreset PanelPreset()
    {
        var sections = _sectionToggles.Where(t => t.Value.On()).Aggregate(OptimizeSection.None, (a, t) => a | t.Key);
        var values = Enum.GetValues<ColorDistanceMode>();
        var w = new ScoreWeights();
        for (int i = 0; i < _crWeights.Length; i++) w = WeightFields[i].With(w, (double)_crWeights[i].NumValue());
        return new OptimizePreset
        {
            Enabled = false,
            Settings = OptimizePreset.Serialize(ReadSettings()),
            Sections = (int)sections,
            Trials = (int)_crTrials.NumValue(),
            Seconds = (int)_crSeconds.NumValue(),
            SampleFrames = (int)_crSampleFrames.NumValue(),
            ScoreColorDistance = values[Math.Clamp(_crDistance.SelectedIndex, 0, values.Length - 1)],
            ScoreHueWeight = (double)_crHueWeight.NumValue(),
            ScoreLightWeight = (double)_crLightWeight.NumValue(),
            ScoreChromaWeight = (double)_crChromaWeight.NumValue(),
            ScoreTargetColors = _crTargetAuto.On() ? 0 : (int)_crTargetColors.NumValue(),
            ScoreTargetStrict = _crTargetStrict.On(),
            KeepPaletteMethod = _palMethodKeep.On(),
            KeepDither = _palDitherKeep.On(),
            GridFirst = _grFirst.On(),
            LockGrid = _grLock.On(),
            Weights = w,
            Fidelity = new FidelityJudge
            {
                Mode = _crFidelity.SelectedIndex == 1 ? FidelityMode.Blended : FidelityMode.Cell,
                Reference = _crCellRef.SelectedIndex == 1 ? CellReference.Mean : CellReference.Dominant,
                GroupRadius = (double)_crGroupRadius.NumValue(),
                CenterWeighted = _crCenter.On(),
            },
        };
    }

    /// <summary>
    /// 프리셋 값을 왼쪽에 불러온다: 칸별 최적화·'0. 최적화 기준', <paramref name="settingsToo"/>면 단계 설정도(지금 고정 색·뺀 색은 그대로 — 그 그림의 뒤처리).
    /// 다시 돌리지 않는다.
    /// </summary>
    private void LoadPresetValues(OptimizePreset p, bool settingsToo)
    {
        bool was = _loading;
        _loading = true;
        try
        {
            foreach (var (section, toggle) in _sectionToggles) toggle.IsChecked = ((OptimizeSection)p.Sections).HasFlag(section);
            _crTrials.Value = Math.Clamp(p.Trials, OptimizePreset.MinBudget, OptimizePreset.MaxTrials);
            _crSeconds.Value = Math.Clamp(p.Seconds, OptimizePreset.MinBudget, OptimizePreset.MaxSeconds);
            _crSampleFrames.Value = Math.Clamp(p.SampleFrames, 0, OptimizePreset.MaxSampleFrames);
            _crDistance.SelectedIndex = Math.Max(0, Array.IndexOf(Enum.GetValues<ColorDistanceMode>(), p.ScoreColorDistance));
            _crHueWeight.Value = (decimal)Math.Round(PixelateRanges.HueWeight.Clamp(p.ScoreHueWeight), 2);
            _crLightWeight.Value = (decimal)Math.Round(PixelateRanges.HueWeight.Clamp(p.ScoreLightWeight), 2);
            _crChromaWeight.Value = (decimal)Math.Round(PixelateRanges.HueWeight.Clamp(p.ScoreChromaWeight), 2);
            _crTargetAuto.IsChecked = p.ScoreTargetColors <= 0;
            _crTargetStrict.IsChecked = p.ScoreTargetStrict;
            _crFidelity.SelectedIndex = p.Fidelity.Mode == FidelityMode.Blended ? 1 : 0;
            _crCellRef.SelectedIndex = p.Fidelity.Reference == CellReference.Mean ? 1 : 0;
            _crGroupRadius.Value = (decimal)Math.Round(PixelateRanges.FidelityGroupRadius.Clamp(p.Fidelity.GroupRadius), 2);
            _crCenter.IsChecked = p.Fidelity.CenterWeighted;
            _palMethodKeep.IsChecked = p.KeepPaletteMethod;
            _palDitherKeep.IsChecked = p.KeepDither;
            _grFirst.IsChecked = p.GridFirst;
            _grLock.IsChecked = p.LockGrid;
            if (p.ScoreTargetColors > 0) _crTargetColors.Value = Math.Clamp(p.ScoreTargetColors, 2, 256);
            for (int i = 0; i < _crWeights.Length; i++) _crWeights[i].Value = (decimal)Math.Clamp(WeightFields[i].Get(p.Weights), 0, 10);
        }
        finally { _loading = was; }
        if (settingsToo)
        {
            var s = p.StartSettings();
            LoadSettings(s with { Palette = s.Palette with { PinnedColors = _pinned, ExcludedColors = _excluded } });
        }
        UpdateEnabled();
        UpdateSaveState();
    }

    /// <summary>
    /// 후보의 설정을 왼쪽에 불러온다(다시 돌리지 않음): 프리셋 후보면 그 프리셋을 고른 프리셋으로(목록에서 지웠거나 프리셋 없이 돌린 칸이면 고르지 않은 상태)
    /// 그 칸을 돌릴 때의 칸별 최적화·'0. 최적화 기준'과 함께, 단계 설정은 후보의 설정(결과 크기 자동 여부 포함 — 나누기 입력은 지금 값).
    /// 저장한 프리셋 그대로 돌린 칸은 저장된 그대로, "이름(변경)" 칸은 저장하지 않은 변경으로 보인다.
    /// </summary>
    private void LoadCandidatePanel(PixelateCandidate c)
    {
        bool Listed(OptimizePreset? p) => p is not null && (_opt.OptimizePresets.Contains(p) || ReferenceEquals(p, _draft));
        var current = _optimized.TryGetValue(c, out var tile) ? tile.Spec.Owner : _current;
        if (!Listed(current)) current = null;
        if (tile is not null) LoadPresetValues(tile.Spec.Values, settingsToo: false);
        LoadSettings(c.Settings with { Frames = ReadSettings().Frames });
        if (!ReferenceEquals(current, _current))
        {
            _current = current;
            FillPresets();
        }
        _panelEdited = false;
        SetRunPending(false);
        UpdateSaveState();
    }

    /// <summary>목록 칸: 프리셋들, 저장하지 않은 새 프리셋(있으면), 맨 아래 '새 프리셋' 항목. 고른 것은 <see cref="_current"/>(없으면 비움).</summary>
    private void FillPresets()
    {
        _presetFilling = true;
        _preset.Items.Clear();
        foreach (var p in _opt.OptimizePresets) _preset.Items.Add(p.Name);
        if (_draft is not null) _preset.Items.Add(_draft.Name);
        _preset.Items.Add(Ui.IconLabel(VectorIcon.Plus, UiStrings.Pixelate_Preset_New));
        _preset.SelectedIndex = _current is null ? -1
            : ReferenceEquals(_current, _draft) ? _opt.OptimizePresets.Count
            : _opt.OptimizePresets.IndexOf(_current);
        _presetFilling = false;
        UpdateSaveState();
    }

    /// <summary>
    /// 목록에서 고름: 프리셋이면 그 값을 왼쪽에 불러오고(다시 돌리지 않음), '새 프리셋'이면 지금 왼쪽 값으로 새 프리셋을 만든다(저장을 눌러야 목록에 들어감 —
    /// 고른 프리셋의 저장하지 않은 변경은 새 프리셋으로 옮겨 가므로 묻지 않음). 목록은 고름 알림이 끝난 뒤 다시 채운다(알림 안에서 항목을 바꾸지 않게).
    /// </summary>
    private void OnPresetChosen()
    {
        if (_presetFilling || _preset.SelectedIndex < 0) return;
        int i = _preset.SelectedIndex;
        int count = _opt.OptimizePresets.Count;
        bool newItem = i == _preset.ItemCount - 1;
        var chosen = newItem ? null : i < count ? _opt.OptimizePresets[i] : _draft;
        if (!newItem && ReferenceEquals(chosen, _current)) return;
        if (newItem)
        {
            var draft = PanelPreset();
            draft.Name = UniquePresetName(UiStrings.OptimizePreset_NewName, _draft);
            _draft = draft;
            _current = draft;
        }
        // 저장하지 않은 변경은 바꾸기 전에 묻는다(취소면 고름을 되돌림).
        else if (AskSaveChanges())
        {
            if (!ReferenceEquals(chosen, _draft)) _draft = null;
            _current = chosen;
            LoadPresetValues(chosen!, settingsToo: true);
            _panelEdited = false;
            SetRunPending(false);
            // 다른 프리셋을 불러왔으면 누른 '돌리지 않음' 칸 고름은 풀린다(그 칸을 누른 경우는 누른 쪽이 다시 고름).
            if (_idlePicked is not null && _idlePicked != chosen!.Name)
            {
                _idlePicked = null;
                MarkSelectedTiles();
            }
        }
        Dispatcher.UIThread.Post(FillPresets);
    }

    /// <summary>
    /// 고른 프리셋에 저장하지 않은 변경이 있으면 저장할지 묻는다: 예 = 저장, 아니요 = 버림, 취소 = false(하던 일을 멈춤). 저장하지 않은 새 프리셋은 버리면 사라진다.
    /// </summary>
    private bool AskSaveChanges()
    {
        if (_current is null || !IsDirty()) return true;
        var answer = Ui.Ask(this, UiStrings.FormatPixelate_Preset_UnsavedQuestion(name: _current.Name), UiStrings.Pixelate_Preset_Save,
            MessageButtons.YesNoCancel, MessageIcon.Question);
        if (answer == DialogResult.Cancel) return false;
        if (answer == DialogResult.Yes) SavePreset();
        else if (ReferenceEquals(_current, _draft)) _draft = null;
        return true;
    }

    /// <summary>고른 프리셋과 왼쪽 값이 다른지(새 프리셋은 늘 저장 전, 고르지 않았으면 저장할 곳이 없으므로 다름).</summary>
    private bool IsDirty() => _current is null || ReferenceEquals(_current, _draft) || !_current.SameValues(PanelPreset());

    /// <summary>저장 단추: 저장할 변경이 있으면 파랑(누를 수 있음), 저장한 그대로면 꺼짐.</summary>
    private void UpdateSaveState()
    {
        if (_presetSave is null) return;
        bool dirty = IsDirty();
        _presetSave.IsEnabled = dirty;
        _presetSave.Classes.Set(DirtyClass, dirty);
        if (dirty)
        {
            _presetSave.Background = AppTheme.AccentBrush;
            _presetSave.Foreground = Brushes.White;
        }
        else
        {
            _presetSave.ClearValue(BackgroundProperty);
            _presetSave.ClearValue(ForegroundProperty);
        }
        _presetSave.Tip(dirty ? UiStrings.Pixelate_Preset_SaveDirty : UiStrings.Pixelate_Preset_SaveClean);
    }

    /// <summary>다른 프리셋과 겹치지 않는 이름: <paramref name="name"/>, 겹치면 "<paramref name="name"/> 2", "… 3"….</summary>
    private string UniquePresetName(string name, OptimizePreset? except = null)
    {
        bool Taken(string n) => _opt.OptimizePresets.Any(p => !ReferenceEquals(p, except) && string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase))
                                || (_draft is not null && !ReferenceEquals(_draft, except) && string.Equals(_draft.Name, n, StringComparison.OrdinalIgnoreCase));
        if (!Taken(name)) return name;
        for (int i = 2; ; i++)
            if ($"{name} {i}" is var candidate && !Taken(candidate)) return candidate;
    }

    /// <summary>이름을 묻는다(빈 이름·취소 = null). 다른 프리셋과 같은 이름(대소문자 무시)이면 알리고 다시 묻는다. 묻는 창은 <paramref name="owner"/> 위에.</summary>
    private string? AskPresetName(Window owner, string title, string initial, OptimizePreset? renaming)
    {
        while (true)
        {
            string? name = InputDialog.Ask(owner, title, UiStrings.OptimizePreset_NamePrompt, initial)?.Trim();
            if (string.IsNullOrEmpty(name)) return null;
            if (UniquePresetName(name, renaming) == name) return name;
            Ui.Warn(owner, UiStrings.FormatOptimizePreset_DuplicateName(name: name), title);
            initial = name;
        }
    }

    /// <summary>
    /// 저장: 고른 프리셋에 지금 왼쪽 값(설정·칸별 최적화·최적화 기준)을 쓴다. 새 프리셋이면 목록 끝에 넣고, 고른 프리셋이 없으면 이름을 물어 새로 만든다.
    /// </summary>
    private void SavePreset()
    {
        if (_current is null)
        {
            if (AskPresetName(this, UiStrings.Pixelate_Preset_Save, UniquePresetName(UiStrings.OptimizePreset_NewName), null) is not { } name) return;
            _current = new OptimizePreset { Name = name, Enabled = false };
            _opt.OptimizePresets.Add(_current);
        }
        else if (ReferenceEquals(_current, _draft))
        {
            _opt.OptimizePresets.Add(_draft);
            _draft = null;
        }
        _current.CopyValues(PanelPreset());
        _settings.Save();
        _panelEdited = false;
        FillPresets();
        RebuildTiles();
    }

    /// <summary>
    /// 복사(설정 창의 고른 줄): "이름 복사본 1"(겹치면 2, 3…) 프리셋을 그 프리셋 바로 뒤에 만들어 저장하고 돌려준다(체크 없음). 복사본을 다시 복사하면
    /// 원래 이름에 번호만 올린다("이름 복사본 2"). 왼쪽에 열린 프리셋이면 지금 왼쪽 값(저장하지 않은 변경 포함)으로 만들고 복사본을 고르며(원래 프리셋은
    /// 저장된 그대로), 아니면 그 프리셋에 저장된 값으로 만들고 왼쪽은 그대로 둔다.
    /// </summary>
    private OptimizePreset CopyPreset(OptimizePreset source)
    {
        string baseName = CopyBaseName(source.Name), name;
        for (int i = 1; ; i++)
            if (UniquePresetName(name = UiStrings.FormatPixelate_Preset_CopyName(name: baseName, index: i)) == name) break;
        var copy = new OptimizePreset { Name = name, Enabled = false };
        bool open = ReferenceEquals(source, _current);
        copy.CopyValues(open ? PanelPreset() : source);
        int at = _opt.OptimizePresets.IndexOf(source);
        _opt.OptimizePresets.Insert(at < 0 ? _opt.OptimizePresets.Count : at + 1, copy);
        if (open)
        {
            _current = copy;
            _panelEdited = false;
        }
        _settings.Save();
        FillPresets();
        RebuildTiles();
        return copy;
    }

    /// <summary>복사본 이름("이름 복사본 3")이면 원래 이름, 아니면 그대로.</summary>
    private static string CopyBaseName(string name)
    {
        var pattern = "^" + System.Text.RegularExpressions.Regex.Escape(UiStrings.Pixelate_Preset_CopyName)
            .Replace(System.Text.RegularExpressions.Regex.Escape("{name}"), "(?<name>.+)")
            .Replace(System.Text.RegularExpressions.Regex.Escape("{index}"), @"\d+") + "$";
        var m = System.Text.RegularExpressions.Regex.Match(name, pattern);
        return m.Success ? m.Groups["name"].Value : name;
    }

    /// <summary>프리셋 이름 바꾸기(설정 창의 고른 줄 — 바로 설정 파일에). 바꿨으면 true.</summary>
    private bool RenamePreset(Window owner, OptimizePreset preset)
    {
        if (AskPresetName(owner, UiStrings.Pixelate_Preset_Rename, preset.Name, preset) is not { } name || name == preset.Name) return false;
        preset.Name = name;
        preset.BuiltIn = null; // 직접 붙인 이름은 화면 언어를 바꿔도 그대로 둔다.
        _settings.Save();
        FillPresets();
        RebuildTiles();
        return true;
    }

    /// <summary>
    /// 프리셋 지우기(설정 창의 고른 줄 — 물어봄). 마지막 하나는 지우지 않는다. 왼쪽에 열린 프리셋이면 왼쪽 값은 그대로 두고 고르지 않은 상태가 된다. 지웠으면 true.
    /// </summary>
    private bool DeletePreset(Window owner, OptimizePreset preset)
    {
        if (_opt.OptimizePresets.Count <= 1) return false;
        if (Ui.Ask(owner, UiStrings.FormatOptimizePreset_DeleteQuestion(name: preset.Name), UiStrings.OptimizePreset_Delete,
                MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return false;
        _opt.OptimizePresets.Remove(preset);
        if (ReferenceEquals(_current, preset)) _current = null;
        _settings.Save();
        FillPresets();
        UpdateOptimizeButtons();
        RebuildTiles();
        return true;
    }

    // ───────────── 기억 ─────────────

    private void SaveOptions()
    {
        if (_canInsertLayer) _opt.NewDocument = _outDoc.On();
        _opt.GrowCanvas = _growCanvas.On();
        _opt.FrameDurationMs = (int)_outDuration.NumValue();
        _opt.Fps = (int)_fps.NumValue();
        _opt.SavePalette = _outPalette.On();
        _opt.AiTouchUp = _aiTouch.On();
        _opt.AiPrompt = _aiPrompt.Text == UiStrings.Pixelate_Ai_DefaultPrompt ? null : _aiPrompt.Text;
        _opt.AiProvider = ProviderId;
        _opt.AddReference = _aiReference.On();
        _opt.AiRankCount = (int)_aiRankCount.NumValue();
        _opt.AutoOptimizeOnLoad = _optAuto.On();
        _opt.ShowGrid = _showGrid.On();
        _opt.OutlineBrush = (int)_outlineBrush.NumValue();
        _opt.SettingsExpanded = _settingsExpanded;
        _opt.SelectedPreset = _current is { } chosen && !ReferenceEquals(chosen, _draft) ? chosen.Name : null;
        if (WindowState == WindowState.Normal)
        {
            _opt.Width = (int)Width;
            _opt.Height = (int)Height;
        }
        var s = ReadSettings();
        if (_restoreFrames is { } frames) s = s with { Frames = frames };
        _settings.PixelateSettings = PixelatePresets.SerializeSettings(s, indented: false);
        _settings.Save();
    }

    private void OnClosedSave()
    {
        _cts?.Cancel();
        StopOptimize();
        _pickPulse.Stop();
        _runPulse?.Cancel();
        _play.Stop();
        SaveOptions();
    }

    // ───────────── 보기 ─────────────

    /// <summary>원본에서 고른 칸 하나: 프레임 번호, 칸 열·행(결과 픽셀 = 열 + <see cref="PixelateFrameMap.OffsetX"/>, 행 + <see cref="PixelateFrameMap.OffsetY"/>).</summary>
    private readonly record struct CellHover(int Frame, int Column, int Row);

    /// <summary>
    /// 고른 후보가 실제로 쓴 칸 경계(프레임마다 동적 계획법으로 맞춘 들쭉날쭉한 경계 그대로 — 지역 보정이면 띠마다 꺾인 경계, 칸 사각형마다 왼쪽·위 변)를
    /// 원본 위에 그린다. 어두운 테두리 + 밝은 반투명 선이라 배경·그림 위 모두 보이고, 칸이 화면에서 3px 미만이면 숨기고 3~8px이면 흐리게.
    /// 크게 보기의 결과 칸에는 같은 모양으로 결과 픽셀마다 한 칸인 격자(<see cref="DrawPixels"/>)를 그린다.
    /// </summary>
    private static class CutOverlay
    {
        /// <summary>칸 선 펜(어두운 밑선 + 밝은 선): 칸이 화면에서 <paramref name="hide"/>px 미만이면 null, 그 위 5px 동안은 흐리게.</summary>
        private static (IPen Under, IPen Over)? Pens(double cell, double hide)
        {
            if (cell < hide) return null;
            double k = Math.Clamp((cell - hide) / 5, 0.25, 1);
            return (AppTheme.Pen(Color.FromArgb((byte)(110 * k), 0, 0, 0), 3), AppTheme.Pen(Color.FromArgb((byte)(170 * k), 235, 245, 255)));
        }

        /// <summary>
        /// 결과 픽셀마다 한 칸인 격자(<paramref name="dest"/> = 결과 그림의 화면 사각형, 픽셀 <paramref name="width"/>×<paramref name="height"/>) —
        /// 원본 칸 선과 같은 모양, 픽셀이 화면에서 4px 미만이면 숨긴다. 보이는 자리(<paramref name="clip"/>)의 선만 그린다.
        /// </summary>
        public static void DrawPixels(DrawingContext g, Rect dest, int width, int height, Rect clip)
        {
            if (width <= 0 || height <= 0) return;
            double z = dest.Width / width;
            if (Pens(z, 4) is not { } pens) return;
            var (under, over) = pens;
            double top = Math.Max(clip.Top, dest.Top), bottom = Math.Min(clip.Bottom, dest.Bottom);
            double left = Math.Max(clip.Left, dest.Left), right = Math.Min(clip.Right, dest.Right);
            if (top >= bottom || left >= right) return;
            int x0 = Math.Max(0, (int)Math.Floor((left - dest.X) / z)), x1 = Math.Min(width, (int)Math.Ceiling((right - dest.X) / z));
            int y0 = Math.Max(0, (int)Math.Floor((top - dest.Y) / z)), y1 = Math.Min(height, (int)Math.Ceiling((bottom - dest.Y) / z));
            foreach (var pen in new[] { under, over })
            {
                for (int x = x0; x <= x1; x++)
                {
                    double px = Math.Round(dest.X + x * z) + 0.5;
                    if (px >= clip.Left && px <= clip.Right) g.DrawLine(pen, new Avalonia.Point(px, top), new Avalonia.Point(px, bottom));
                }
                for (int y = y0; y <= y1; y++)
                {
                    double py = Math.Round(dest.Y + y * z) + 0.5;
                    if (py >= clip.Top && py <= clip.Bottom) g.DrawLine(pen, new Avalonia.Point(left, py), new Avalonia.Point(right, py));
                }
            }
        }

        public static void Draw(DrawingContext g, PixelateFrameMap m, Func<double, double> sx, Func<double, double> sy, double zoom, Rect clip)
        {
            double cell = m.XCuts.Length > 1 ? (m.XCuts[^1] - m.XCuts[0]) / (double)(m.XCuts.Length - 1) * zoom : 0;
            if (Pens(cell, 3) is not { } pens) return;
            var (under, over) = pens;
            double top = Math.Max(clip.Top, sy(m.YCuts[0])), bottom = Math.Min(clip.Bottom, sy(m.YCuts[^1]));
            double left = Math.Max(clip.Left, sx(m.XCuts[0])), right = Math.Min(clip.Right, sx(m.XCuts[^1]));
            if (top >= bottom || left >= right) return;
            if (m.Local is not null)
            {
                var geometry = LocalGeometry(m.Layout(), sx, sy, clip);
                g.DrawGeometry(null, under, geometry);
                g.DrawGeometry(null, over, geometry);
                return;
            }
            foreach (var pen in new[] { under, over })
            {
                foreach (int x in m.XCuts)
                {
                    double px = Math.Round(sx(x)) + 0.5;
                    if (px >= clip.Left && px <= clip.Right) g.DrawLine(pen, new Avalonia.Point(px, top), new Avalonia.Point(px, bottom));
                }
                foreach (int y in m.YCuts)
                {
                    double py = Math.Round(sy(y)) + 0.5;
                    if (py >= clip.Top && py <= clip.Bottom) g.DrawLine(pen, new Avalonia.Point(left, py), new Avalonia.Point(right, py));
                }
            }
        }

        /// <summary>지역 보정한 칸: 칸 사각형마다 왼쪽·위 변(끝 열·행은 오른쪽·아래 변도) — 화면 밖 칸은 뺌.</summary>
        private static StreamGeometry LocalGeometry(CellLayout layout, Func<double, double> sx, Func<double, double> sy, Rect clip)
        {
            var geometry = new StreamGeometry();
            using var ctx = geometry.Open();
            void Segment(double x0, double y0, double x1, double y1)
            {
                ctx.BeginFigure(new Avalonia.Point(x0, y0), false);
                ctx.LineTo(new Avalonia.Point(x1, y1));
                ctx.EndFigure(false);
            }
            for (int r = 0; r < layout.Rows; r++)
                for (int c = 0; c < layout.Columns; c++)
                {
                    var (cx0, cy0, cx1, cy1) = layout.Cell(c, r);
                    double l = Math.Round(sx(cx0)) + 0.5, t = Math.Round(sy(cy0)) + 0.5, rr = Math.Round(sx(cx1)) + 0.5, b = Math.Round(sy(cy1)) + 0.5;
                    if (rr < clip.Left || l > clip.Right || b < clip.Top || t > clip.Bottom) continue;
                    Segment(l, t, l, b);
                    Segment(l, t, rr, t);
                    if (c == layout.Columns - 1) Segment(rr, t, rr, b);
                    if (r == layout.Rows - 1) Segment(l, b, rr, b);
                }
            return geometry;
        }

        /// <summary>
        /// 원본 좌표의 칸(프레임 범위·칸 경계 밖이면 null). 지역 보정이면 그 자리의 꺾인 경계로 — 띠가 바뀌는 모서리의 작은 틈도 정리와 같은 칸
        /// (<see cref="CellLayout.Locate"/>)으로 가서 결과의 같은 픽셀이 강조된다.
        /// </summary>
        public static CellHover? Hit(IReadOnlyList<PixelateFrameMap> maps, double x, double y)
        {
            for (int f = 0; f < maps.Count; f++)
                if (HitFrame(maps[f], f, x, y) is { } h) return h;
            return null;
        }

        /// <summary>프레임 <paramref name="f"/>(칸 대응 <paramref name="m"/>)만 보고 <see cref="Hit"/>(그 프레임의 범위·칸 경계 밖이면 null).</summary>
        public static CellHover? HitFrame(PixelateFrameMap m, int f, double x, double y)
        {
            if (!m.SourceBounds.Contains((int)Math.Floor(x), (int)Math.Floor(y))) return null;
            if (x < m.XCuts[0] || x >= m.XCuts[^1] || y < m.YCuts[0] || y >= m.YCuts[^1]) return null;
            m.Layout().Locate(x, y, out int c, out int r);
            return new CellHover(f, c, r);
        }

        /// <summary>원본 보기들의 스포이드 커서(그림 편집의 스포이드 도구와 같음).</summary>
        public static Cursor PickerCursor => PixelCanvas.PickerCursor.Value;

        /// <summary>칸 (c, r)의 원본 사각형(지역 보정이면 그 칸의 띠 경계).</summary>
        public static (int X0, int Y0, int X1, int Y1) CellRect(PixelateFrameMap m, int c, int r) => m.Layout().Cell(c, r);

        public static Pen Highlight { get; } = new(new SolidColorBrush(Color.FromRgb(255, 210, 60)), 2);

        /// <summary>
        /// 스포이드 중 원본 그림 둘레: 강조색 테두리(3px)와 안쪽 흰 선(1px) — <paramref name="level"/>(0~1, 대화상자가 약 1.2초 주기로 오르내림)만큼 밝고 진하게.
        /// </summary>
        public static void DrawPickPulse(DrawingContext g, Rect r, double level)
        {
            if (r.Width <= 2 || r.Height <= 2) return;
            var accent = AppTheme.AccentColor;
            byte a = (byte)Math.Round(70 + 185 * Math.Clamp(level, 0, 1));
            g.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(a, accent.R, accent.G, accent.B)), 3), r.Deflate(1.5));
            g.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(a / 2), 255, 255, 255)), 1), r.Deflate(3.5));
        }

        private static readonly Pen MarkUnder = new(new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)), 4);
        private static readonly Pen MarkOver = new(AppTheme.AccentBrush, 2);

        /// <summary>누른 결과 픽셀 표시: 픽셀 둘레(어두운 밑선 위 강조색) — 픽셀이 작으면 적어도 8px 사각형.</summary>
        public static void DrawMark(DrawingContext g, Rect cell)
        {
            double grow = Math.Max(0, (8 - cell.Width) / 2);
            var r = cell.Inflate(grow + 1);
            g.DrawRectangle(null, MarkUnder, r);
            g.DrawRectangle(null, MarkOver, r);
        }
    }

    /// <summary>
    /// 원본 보기: 휠로 확대·축소(마우스 자리 기준), 빈 곳·가운데 버튼으로 이동.
    /// 프레임 슬롯은 격자 표시와 관계없이 보이며 왼쪽 끌기로 이동·크기 조절한다.
    /// 고른 후보의 칸 경계·배경 지운 모습을 겹쳐 보고, 올린 칸을 큰 미리보기에도 강조한다.
    /// 스포이드 중에는 왼쪽 클릭으로 칸을 고르고 오른쪽 클릭으로 끝낸다. 휠·가운데 끌기는 그대로.
    /// </summary>
    private sealed class ZoomImageView : Control
    {
        /// <summary>제목에 붙이는 그림 크기(원본 px 또는 결과 px).</summary>
        public static string SizeText(double width, double height) => $"{width:0}×{height:0}px";
        private WriteableBitmap? _image, _alt;
        private PixelImage? _imageData, _altData;
        private Size _size;
        private IReadOnlyList<PixelateFrameMap> _maps = [];
        private Rectangle[] _frames = [];
        private string[] _frameLabels = [];
        private double _zoom = 1;
        private Vector _offset;
        private bool _fitted;
        private Avalonia.Point? _drag;
        private int _frameDrag = -1;
        private FrameEdge _frameEdges;
        private Rectangle _frameStart;
        private Avalonia.Point _framePointer;
        private CellHover? _hover;
        private static readonly IPen FrameUnder = AppTheme.Pen(Color.FromArgb(230, 24, 24, 28), 4);
        private static readonly IPen FrameOver = AppTheme.Pen(Color.FromArgb(255, 110, 226, 255), 2);
        private static readonly IBrush FrameLabel = AppTheme.Brush(Color.FromArgb(230, 24, 24, 28));
        /// <summary>자동 최적화가 뽑아서 찾을 프레임(<see cref="SetSampled"/>)의 테두리 — 다른 프레임의 파란 테두리 대신 노란색.</summary>
        private static readonly IPen FrameSampled = AppTheme.Pen(Color.FromArgb(255, 255, 210, 60), 2);
        private bool[] _sampled = [];
        private static readonly Cursor MoveCursor = new(StandardCursorType.SizeAll);
        private static readonly Cursor HorizontalCursor = new(StandardCursorType.SizeWestEast);
        private static readonly Cursor VerticalCursor = new(StandardCursorType.SizeNorthSouth);
        private static readonly Cursor DiagonalCursor = new(StandardCursorType.TopLeftCorner);
        private static readonly Cursor OtherDiagonalCursor = new(StandardCursorType.TopRightCorner);
        private static readonly Cursor BrushCursor = new(StandardCursorType.Cross);
        // 원본 외곽선 겹쳐 그리기·붓(<see cref="OutlineMode"/>): 겹칠 그림(원본 px 크기), 자동 외곽선, 지금 보이는 외곽선(붓질 중에는 미리 칠한 모습).
        private WriteableBitmap? _outline;
        private bool[] _outlineAuto = [], _outlineMask = [];
        private int _outlineWidth, _outlineHeight;
        /// <summary>외곽선 겹침 색(BGRA 직선 알파 한 칸 = A·R·G·B 순 32비트): 밝은 분홍, 알파 140(약 55%).</summary>
        private const uint OutlineColor = 0x8CFF28DC;
        private static readonly IPen BrushUnder = AppTheme.Pen(Color.FromArgb(200, 20, 20, 24), 3);
        private static readonly IPen BrushOver = AppTheme.Pen(Color.FromArgb(255, 255, 255, 255), 1);
        private bool _painting;
        private sbyte _paintValue;
        private MouseButton _paintButton;
        private readonly List<(int X, int Y)> _stroke = [];
        private (int X, int Y) _paintLast;
        /// <summary>붓 동그라미를 그릴 포인터 자리(화면 좌표, 보기 밖이면 null).</summary>
        private Avalonia.Point? _brushAt;

        [Flags]
        private enum FrameEdge { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }
        public ZoomImageView()
        {
            ClipToBounds = true;
            Focusable = true;
        }

        public event Action<CellHover?>? HoverChanged;
        /// <summary>스포이드 중 칸을 왼쪽 클릭(두 번째 값 = Shift — 스포이드를 계속).</summary>
        public event Action<CellHover, bool>? CellPicked;
        /// <summary>스포이드 중 오른쪽 클릭.</summary>
        public event Action? PickCancelled;
        /// <summary>슬롯 드래그가 끝나고 실제 원본 px 사각형이 달라졌을 때.</summary>
        public event Action<int, System.Drawing.Rectangle>? FrameEdited;

        public bool Picking
        {
            get => field;
            set
            {
                field = value;
                Cursor = RestCursor;
                if (!value && !ShowGrid) SetHover(null);
                InvalidateVisual();
            }
        }

        public bool ShowGrid { get => field; set { field = value; InvalidateVisual(); } }
        public bool ShowAlt { get => field; set { field = value; InvalidateVisual(); } }
        /// <summary>스포이드 중 원본 둘레 강조 밝기(0~1, null = 그리지 않음 — <see cref="CutOverlay.DrawPickPulse"/>).</summary>
        public double? PickPulse { get => field; set { field = value; InvalidateVisual(); } }

        /// <summary>
        /// 원본 외곽선 보기·붓: 켜면 외곽선(<see cref="SetOutline"/>)을 원본 위에 겹쳐 그리고, 왼쪽 끌기 = 외곽선 더하기, 오른쪽 끌기 = 빼기, Shift+끌기 = 자동으로
        /// (<see cref="OutlinePainted"/>). 켜 있는 동안 프레임 끌기와 스포이드는 쉬고, 가운데 끌기(화면 이동)·휠(확대)은 그대로.
        /// </summary>
        public bool OutlineMode
        {
            get => field;
            set
            {
                if (field == value) return;
                field = value;
                if (!value)
                {
                    EndStroke();
                    _brushAt = null;
                }
                Cursor = RestCursor;
                InvalidateVisual();
            }
        }

        /// <summary>붓 반지름(원본 px, 0 = 한 점).</summary>
        public int BrushRadius { get => field; set { field = Math.Max(0, value); InvalidateVisual(); } }

        /// <summary>붓질 하나가 끝남: 칠한 중심들(원본 px, 빠른 끌기도 끊기지 않게 사이를 채움), 반지름, 값(1 = 외곽선, −1 = 외곽선 아님, 0 = 자동으로).</summary>
        public event Action<IReadOnlyList<(int X, int Y)>, int, sbyte>? OutlinePainted;

        /// <summary>누르지 않을 때의 커서: 붓이면 십자, 스포이드면 스포이드, 아니면 기본.</summary>
        private Cursor? RestCursor => OutlineMode ? BrushCursor : Picking ? CutOverlay.PickerCursor : null;

        /// <summary>지금 보이는 그림(배경 지우기를 켜 배경 지운 모습이 있으면 그것, 아니면 원본). 비었으면 null.</summary>
        public PixelImage? ShownImage => ShowAlt && _altData is not null ? _altData : _imageData;

        public void SetImage(PixelImage image, PixelImage? alt)
        {
            bool newImage = !ReferenceEquals(_imageData, image);
            _imageData = image;
            _altData = alt;
            if (_image is null || newImage || _size != image.Size)
            {
                _image?.Dispose();
                _image = ImageUtil.ToBitmap(image);
                _size = image.Size;
                _fitted = false;
            }
            _alt?.Dispose();
            _alt = alt is null ? null : ImageUtil.ToBitmap(alt);
            InvalidateVisual();
        }

        public void SetGrid(IReadOnlyList<PixelateFrameMap> maps)
        {
            _maps = maps;
            SetHover(null);
            InvalidateVisual();
        }

        /// <summary>마지막으로 오른쪽 클릭한 자리의 프레임 번호(0부터 — 프레임 밖이면 null). 우클릭 메뉴가 그 프레임 복사·저장을 보인다.</summary>
        public int? ContextFrame { get; private set; }

        /// <summary>우클릭 메뉴가 <see cref="ContextFrame"/>를 읽은 뒤 지운다(메뉴 키로 다시 열면 그림 전체 항목만).</summary>
        public void ClearContextFrame() => ContextFrame = null;

        /// <summary>프레임 <paramref name="index"/>의 원본 px 사각형(없으면 null).</summary>
        public Rectangle? FrameRect(int index) => index >= 0 && index < _frames.Length ? _frames[index] : null;

        public void SetFrames(IReadOnlyList<Rectangle> frames)
        {
            _frames = frames as Rectangle[] ?? [.. frames];
            _frameLabels = new string[_frames.Length];
            for (int i = 0; i < _frameLabels.Length; i++)
                _frameLabels[i] = (i + 1).ToString(CultureInfo.CurrentCulture);
            _frameDrag = -1;
            Cursor = RestCursor;
            InvalidateVisual();
        }

        /// <summary>뽑아서 찾을 프레임 번호(0부터 — 그 테두리를 노랗게, 비우면 모두 파랑).</summary>
        public void SetSampled(IReadOnlyCollection<int> frames)
        {
            _sampled = new bool[_frames.Length];
            foreach (int i in frames)
                if ((uint)i < (uint)_sampled.Length) _sampled[i] = true;
            InvalidateVisual();
        }

        /// <summary>
        /// 겹쳐 그릴 원본 외곽선: <paramref name="auto"/> = 자동으로 찾은 것(Shift 붓 미리보기용), <paramref name="mask"/> = 고친 것까지(원본 px, 줄 순서 — 둘 다 읽기만 함).
        /// 그림은 외곽선이 바뀔 때만 다시 만든다. 하나라도 null이거나 크기가 맞지 않으면 지운다.
        /// </summary>
        public void SetOutline(bool[]? auto, bool[]? mask, int width, int height)
        {
            if (auto is null || mask is null || width <= 0 || height <= 0 || mask.Length != width * height || auto.Length != mask.Length)
            {
                _outline?.Dispose();
                _outline = null;
                _outlineAuto = _outlineMask = [];
                _outlineWidth = _outlineHeight = 0;
                InvalidateVisual();
                return;
            }
            if (_outline is null || _outlineWidth != width || _outlineHeight != height)
            {
                _outline?.Dispose();
                _outline = ImageUtil.NewBitmap(width, height);
                _outlineWidth = width;
                _outlineHeight = height;
            }
            _outlineAuto = auto;
            _outlineMask = (bool[])mask.Clone();
            // 붓질 중에 새 외곽선이 오면 지금까지 칠한 것을 다시 얹는다(끝나면 고친 결과가 다시 옴).
            if (_painting)
                foreach (var c in _stroke) PaintDisc(c);
            WriteOutline(0, 0, width, height);
            InvalidateVisual();
        }

        /// <summary>보이는 외곽선(<see cref="_outlineMask"/>)의 사각형 [x0, x1)×[y0, y1)을 겹칠 그림에 옮긴다.</summary>
        private unsafe void WriteOutline(int x0, int y0, int x1, int y1)
        {
            if (_outline is null) return;
            using var fb = _outline.Lock();
            for (int y = y0; y < y1; y++)
            {
                var row = (uint*)((byte*)fb.Address + (long)y * fb.RowBytes);
                int i = y * _outlineWidth;
                for (int x = x0; x < x1; x++) row[x] = _outlineMask[i + x] ? OutlineColor : 0u;
            }
        }

        /// <summary>화면 좌표 → 원본 px.</summary>
        private (int X, int Y) SourcePixel(Avalonia.Point p)
            => ((int)Math.Floor((p.X - _offset.X) / _zoom), (int)Math.Floor((p.Y - _offset.Y) / _zoom));

        /// <summary>붓 동그라미 하나를 보이는 외곽선에 미리 칠하고 칠한 사각형을 돌려준다(겹칠 그림이 없거나 그림 밖이면 빈 사각형).</summary>
        private (int X0, int Y0, int X1, int Y1) PaintDisc((int X, int Y) c)
        {
            if (_outline is null) return default;
            int r = BrushRadius, w = _outlineWidth;
            int x0 = Math.Max(0, c.X - r), x1 = Math.Min(w, c.X + r + 1);
            int y0 = Math.Max(0, c.Y - r), y1 = Math.Min(_outlineHeight, c.Y + r + 1);
            var opaque = _altData is { } alt && alt.Width == w && alt.Height == _outlineHeight ? alt.Pixels : null;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int dx = x - c.X, dy = y - c.Y;
                    if (dx * dx + dy * dy > r * r + r) continue;
                    int i = y * w + x;
                    // 외곽선은 배경을 지운 원본의 불투명 픽셀에만 붙는다(엔진과 같게) — 투명한 곳에는 더하지 않는다.
                    if (_paintValue > 0 && opaque is not null && opaque[i].A == 0) continue;
                    _outlineMask[i] = _paintValue switch { > 0 => true, < 0 => false, _ => _outlineAuto[i] };
                }
            return x0 < x1 && y0 < y1 ? (x0, y0, x1, y1) : default;
        }

        /// <summary>
        /// 붓을 <paramref name="to"/>까지: 마지막 자리에서 반지름 절반(최소 1px) 간격으로 중심을 채워 빠르게 끌어도 끊기지 않게 하고, 그림에 닿는 중심만 붓질에 담는다.
        /// <paramref name="first"/>면 그 자리 하나만.
        /// </summary>
        private void PaintTo((int X, int Y) to, bool first)
        {
            var from = _paintLast;
            int dx = to.X - from.X, dy = to.Y - from.Y;
            int n = first ? 0 : (int)Math.Ceiling(Math.Sqrt((double)dx * dx + (double)dy * dy) / Math.Max(1, BrushRadius * 0.5));
            if (!first && n == 0) return;
            _paintLast = to;
            int r = BrushRadius, width = (int)_size.Width, height = (int)_size.Height;
            int bx0 = int.MaxValue, by0 = int.MaxValue, bx1 = int.MinValue, by1 = int.MinValue;
            for (int k = first ? 0 : 1; k <= n; k++)
            {
                (int X, int Y) c = n == 0 ? to : (from.X + (int)Math.Round(dx * (double)k / n), from.Y + (int)Math.Round(dy * (double)k / n));
                if (c.X + r < 0 || c.Y + r < 0 || c.X - r >= width || c.Y - r >= height) continue;
                if (_stroke.Count > 0 && _stroke[^1] == c) continue;
                _stroke.Add(c);
                var (x0, y0, x1, y1) = PaintDisc(c);
                if (x0 >= x1) continue;
                bx0 = Math.Min(bx0, x0);
                by0 = Math.Min(by0, y0);
                bx1 = Math.Max(bx1, x1);
                by1 = Math.Max(by1, y1);
            }
            if (bx0 < bx1) WriteOutline(bx0, by0, bx1, by1);
            InvalidateVisual();
        }

        /// <summary>붓질을 마치고 칠한 것이 있으면 알린다(<see cref="OutlinePainted"/>).</summary>
        private void EndStroke()
        {
            if (!_painting) return;
            _painting = false;
            if (_stroke.Count > 0) OutlinePainted?.Invoke([.. _stroke], BrushRadius, _paintValue);
            _stroke.Clear();
        }

        private void SetHover(CellHover? h)
        {
            if (h == _hover) return;
            _hover = h;
            InvalidateVisual();
            HoverChanged?.Invoke(h);
        }

        private void Fit()
        {
            if (_size.Width <= 0 || Bounds.Width <= 0) return;
            _zoom = Math.Min((Bounds.Width - 8) / _size.Width, (Bounds.Height - 26) / _size.Height);
            _offset = new Vector((Bounds.Width - _size.Width * _zoom) / 2, 20 + (Bounds.Height - 20 - _size.Height * _zoom) / 2);
            _fitted = true;
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            var p = e.GetPosition(this);
            double k = e.Delta.Y > 0 ? 1.25 : 1 / 1.25;
            double z = Math.Clamp(_zoom * k, 0.05, 64);
            _offset = new Vector(p.X - (p.X - _offset.X) * z / _zoom, p.Y - (p.Y - _offset.Y) * z / _zoom);
            _zoom = z;
            InvalidateVisual();
            e.Handled = true;
        }

        private (int Index, FrameEdge Edges)? FrameAt(Avalonia.Point p)
        {
            if (_size.Width <= 0 || _zoom <= 0) return null;
            // Keep resize handles usable even when a frame is just one source pixel wide.
            for (int i = _frames.Length - 1; i >= 0; i--)
            {
                var r = _frames[i];
                double l = _offset.X + r.Left * _zoom, t = _offset.Y + r.Top * _zoom;
                double right = _offset.X + r.Right * _zoom, bottom = _offset.Y + r.Bottom * _zoom;
                const double handle = 5;
                bool nearL = Math.Abs(p.X - l) <= handle, nearR = Math.Abs(p.X - right) <= handle;
                bool nearT = Math.Abs(p.Y - t) <= handle, nearB = Math.Abs(p.Y - bottom) <= handle;
                if (p.X < l - handle || p.X > right + handle || p.Y < t - handle || p.Y > bottom + handle) continue;
                var horizontal = nearL && nearR ? (Math.Abs(p.X - l) <= Math.Abs(p.X - right) ? FrameEdge.Left : FrameEdge.Right)
                    : nearL ? FrameEdge.Left : nearR ? FrameEdge.Right : FrameEdge.None;
                var vertical = nearT && nearB ? (Math.Abs(p.Y - t) <= Math.Abs(p.Y - bottom) ? FrameEdge.Top : FrameEdge.Bottom)
                    : nearT ? FrameEdge.Top : nearB ? FrameEdge.Bottom : FrameEdge.None;
                if (horizontal != FrameEdge.None || vertical != FrameEdge.None) return (i, horizontal | vertical);
            }
            for (int i = _frames.Length - 1; i >= 0; i--)
            {
                var r = _frames[i];
                double x = (p.X - _offset.X) / _zoom, y = (p.Y - _offset.Y) / _zoom;
                if (x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom) return (i, FrameEdge.None);
            }
            return null;
        }

        private void UpdateFrameCursor(Avalonia.Point p)
        {
            if (OutlineMode || Picking) { Cursor = RestCursor; return; }
            if (FrameAt(p) is not { } hit) { Cursor = null; return; }
            bool h = (hit.Edges & (FrameEdge.Left | FrameEdge.Right)) != 0;
            bool v = (hit.Edges & (FrameEdge.Top | FrameEdge.Bottom)) != 0;
            Cursor = h && v ? ((hit.Edges == (FrameEdge.Left | FrameEdge.Top) || hit.Edges == (FrameEdge.Right | FrameEdge.Bottom))
                    ? DiagonalCursor : OtherDiagonalCursor)
                : h ? HorizontalCursor : v ? VerticalCursor : MoveCursor;
        }

        private Rectangle DraggedFrame(Avalonia.Point p)
        {
            var r = _frameStart;
            int dx = (int)Math.Round((p.X - _framePointer.X) / _zoom);
            int dy = (int)Math.Round((p.Y - _framePointer.Y) / _zoom);
            int width = (int)_size.Width, height = (int)_size.Height;
            if (_frameEdges == FrameEdge.None)
                return new Rectangle(Math.Clamp(r.X + dx, 0, width - r.Width),
                    Math.Clamp(r.Y + dy, 0, height - r.Height), r.Width, r.Height);
            int l = r.Left, t = r.Top, right = r.Right, bottom = r.Bottom;
            if (_frameEdges.HasFlag(FrameEdge.Left)) l = Math.Clamp(l + dx, 0, right - 1);
            if (_frameEdges.HasFlag(FrameEdge.Right)) right = Math.Clamp(right + dx, l + 1, width);
            if (_frameEdges.HasFlag(FrameEdge.Top)) t = Math.Clamp(t + dy, 0, bottom - 1);
            if (_frameEdges.HasFlag(FrameEdge.Bottom)) bottom = Math.Clamp(bottom + dy, t + 1, height);
            return Rectangle.FromLTRB(l, t, right, bottom);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var point = e.GetCurrentPoint(this);
            // 붓: 왼쪽 = 외곽선 더하기, 오른쪽 = 빼기, Shift = 자동으로(스포이드·프레임 끌기보다 먼저 — 가운데 끌기는 아래 화면 이동 그대로).
            if (OutlineMode && (point.Properties.IsLeftButtonPressed || point.Properties.IsRightButtonPressed))
            {
                e.Handled = true;
                if (_painting || _image is null) return;
                _painting = true;
                _paintButton = point.Properties.IsLeftButtonPressed ? MouseButton.Left : MouseButton.Right;
                _paintValue = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? (sbyte)0 : _paintButton == MouseButton.Left ? (sbyte)1 : (sbyte)-1;
                _stroke.Clear();
                _brushAt = point.Position;
                PaintTo(SourcePixel(point.Position), first: true);
                e.Pointer.Capture(this);
                return;
            }
            if (Picking && (point.Properties.IsLeftButtonPressed || point.Properties.IsRightButtonPressed))
            {
                e.Handled = true;
                if (point.Properties.IsRightButtonPressed) { PickCancelled?.Invoke(); return; }
                var p = point.Position;
                if (CutOverlay.Hit(_maps, (p.X - _offset.X) / _zoom, (p.Y - _offset.Y) / _zoom) is { } h)
                    CellPicked?.Invoke(h, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                return;
            }
            // 오른쪽 클릭은 복사·저장 메뉴 — 그 자리의 프레임을 기억해 메뉴에 그 프레임 항목을 더한다(<see cref="ContextFrame"/>). 가운데 클릭은 어디서나 화면 이동.
            if (point.Properties.IsRightButtonPressed) ContextFrame = FrameAt(point.Position)?.Index;
            if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsMiddleButtonPressed) return;
            var position = point.Position;
            if (point.Properties.IsLeftButtonPressed && e.ClickCount != 2 && FrameAt(position) is { } hit)
            {
                _frameDrag = hit.Index;
                _frameEdges = hit.Edges;
                _frameStart = _frames[hit.Index];
                _framePointer = position;
                e.Pointer.Capture(this);
                e.Handled = true;
                return;
            }
            _drag = position;
            e.Pointer.Capture(this);
            if (e.ClickCount == 2) { Fit(); InvalidateVisual(); }
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var p = e.GetPosition(this);
            if (OutlineMode)
            {
                _brushAt = p;
                InvalidateVisual();
                if (_painting)
                {
                    PaintTo(SourcePixel(p), first: false);
                    return;
                }
            }
            if (_frameDrag >= 0)
            {
                var frame = DraggedFrame(p);
                if (_frames[_frameDrag] != frame)
                {
                    _frames[_frameDrag] = frame;
                    InvalidateVisual();
                }
                return;
            }
            if (_drag is { } start)
            {
                _offset += p - start;
                _drag = p;
                InvalidateVisual();
                return;
            }
            UpdateFrameCursor(p);
            SetHover(ShowGrid || Picking ? CutOverlay.Hit(_maps, (p.X - _offset.X) / _zoom, (p.Y - _offset.Y) / _zoom) : null);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            SetHover(null);
            if (_frameDrag < 0 && !Picking && !OutlineMode) Cursor = null;
            if (OutlineMode && !_painting)
            {
                _brushAt = null;
                InvalidateVisual();
            }
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            // 창이 비활성이 되는 등으로 붙잡기를 잃으면 거기까지 칠한 붓질을 마친다.
            EndStroke();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            // 기본 처리가 오른쪽 버튼을 놓을 때 우클릭 메뉴(ContextRequested)를 띄운다 — 빼먹으면 원본 우클릭 메뉴가 열리지 않았다.
            base.OnPointerReleased(e);
            if (_painting && e.InitialPressMouseButton == _paintButton)
            {
                EndStroke();
                e.Pointer.Capture(null);
                return;
            }
            if (_frameDrag >= 0)
            {
                int index = _frameDrag;
                _frameDrag = -1;
                if (_frames[index] != _frameStart) FrameEdited?.Invoke(index, _frames[index]);
            }
            _drag = null;
            if (!_painting) e.Pointer.Capture(null);
            UpdateFrameCursor(e.GetPosition(this));
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            if (!_fitted) Fit();
            var bmp = ShowAlt && _alt is not null ? _alt : _image;
            if (bmp is not null)
            {
                var dest = new Rect(_offset.X, _offset.Y, _size.Width * _zoom, _size.Height * _zoom);
                AppTheme.DrawChecker(g, dest.Intersect(bounds), 8);
                using (ImageUtil.Pixelated(g))
                {
                    g.DrawImage(bmp, new Rect(0, 0, _size.Width, _size.Height), dest);
                    if (OutlineMode && _outline is not null)
                        g.DrawImage(_outline, new Rect(0, 0, _outlineWidth, _outlineHeight),
                            new Rect(_offset.X, _offset.Y, _outlineWidth * _zoom, _outlineHeight * _zoom));
                }
                if (ShowGrid) DrawGrid(g, bounds);
                DrawFrames(g, bounds);
                DrawHover(g);
                if (OutlineMode) DrawBrush(g);
                if (PickPulse is { } level) CutOverlay.DrawPickPulse(g, dest.Intersect(new Rect(0, 18, bounds.Width, Math.Max(0, bounds.Height - 18))), level);
            }
            var caption = new Rect(0, 0, bounds.Width, 18);
            g.FillRectangle(AppTheme.BackBrush, caption);
            string size = _image is null ? "" : SizeText(_size.Width, _size.Height);
            var text = OutlineMode ? UiStrings.FormatPixelate_OutlineHint(size: size) : UiStrings.FormatPixelate_Source(size: size);
            AppTheme.DrawTextIn(g, text, new Rect(4, 0, bounds.Width - 8, 18), AppTheme.DimTextBrush, AppTheme.SmallFontSize);
        }

        /// <summary>붓 동그라미(포인터가 가리킨 원본 px 가운데, 반지름 + ½px — 너무 작으면 2px).</summary>
        private void DrawBrush(DrawingContext g)
        {
            if (_brushAt is not { } at || _image is null) return;
            var (x, y) = SourcePixel(at);
            var center = new Avalonia.Point(_offset.X + (x + 0.5) * _zoom, _offset.Y + (y + 0.5) * _zoom);
            double radius = Math.Max(2, (BrushRadius + 0.5) * _zoom);
            g.DrawEllipse(null, BrushUnder, center, radius, radius);
            g.DrawEllipse(null, BrushOver, center, radius, radius);
        }

        private void DrawFrames(DrawingContext g, Rect bounds)
        {
            Rect Box(Rectangle r) => new(_offset.X + r.Left * _zoom, _offset.Y + r.Top * _zoom, r.Width * _zoom, r.Height * _zoom);
            using (g.PushClip(bounds))
            {
                for (int i = 0; i < _frames.Length; i++)
                {
                    var box = Box(_frames[i]);
                    g.DrawRectangle(null, FrameUnder, box);
                    g.DrawRectangle(null, FrameOver, box);
                    var label = new Rect(box.X + 2, box.Y + 2, 26, 18);
                    if (label.Intersects(bounds))
                    {
                        g.FillRectangle(FrameLabel, label);
                        AppTheme.DrawTextIn(g, _frameLabels[i], label,
                            AppTheme.TextBrush, AppTheme.SmallFontSize);
                    }
                }
                // 뽑을 프레임은 다 그린 뒤 위에 다시 — 붙어 있는 이웃 칸의 파란 테두리가 노란 테두리를 덮지 않게.
                for (int i = 0; i < _frames.Length && i < _sampled.Length; i++)
                {
                    if (!_sampled[i]) continue;
                    var box = Box(_frames[i]);
                    g.DrawRectangle(null, FrameUnder, box);
                    g.DrawRectangle(null, FrameSampled, box);
                }
            }
        }

        private void DrawGrid(DrawingContext g, Rect bounds)
        {
            var box = AppTheme.Pen(Color.FromArgb(220, 255, 200, 70));
            double X(double x) => _offset.X + x * _zoom;
            double Y(double y) => _offset.Y + y * _zoom;
            foreach (var m in _maps)
            {
                var b = m.SourceBounds;
                g.DrawRectangle(null, box, new Rect(X(b.Left), Y(b.Top), b.Width * _zoom, b.Height * _zoom));
                CutOverlay.Draw(g, m, X, Y, _zoom, bounds);
            }
        }

        private void DrawHover(DrawingContext g)
        {
            if (_hover is not { } h || h.Frame >= _maps.Count) return;
            var (x0, y0, x1, y1) = CutOverlay.CellRect(_maps[h.Frame], h.Column, h.Row);
            g.DrawRectangle(null, CutOverlay.Highlight, new Rect(_offset.X + x0 * _zoom, _offset.Y + y0 * _zoom, (x1 - x0) * _zoom, (y1 - y0) * _zoom));
        }
    }

    /// <summary>
    /// 색 칸 하나(14×14): 색 + 테두리. 뺀 색이면 빨간 테두리와 왼쪽 위 → 오른쪽 아래 빗금(선으로 그림),
    /// 고정 색이면 파란 테두리와 오른쪽 위 모서리의 파란 삼각형(선·도형으로 그림).
    /// </summary>
    private sealed class ColorSwatch : Control
    {
        private static readonly IPen ExcludedPen = AppTheme.Pen(AppTheme.UnsavedColor, 1.5);
        private static readonly IPen ExcludedUnder = AppTheme.Pen(Color.FromArgb(200, 255, 255, 255), 3);
        private static readonly IPen NormalPen = AppTheme.Pen(AppTheme.BorderColor);
        private static readonly IPen PinnedPen = AppTheme.Pen(AppTheme.AccentColor, 1.5);
        private static readonly IPen CornerPen = AppTheme.Pen(Color.FromArgb(220, 20, 20, 24));
        private readonly IBrush _fill;
        private readonly bool _excluded, _pinned;
        private static readonly IPen HighlightUnder = AppTheme.Pen(Color.FromArgb(230, 255, 255, 255), 5);
        private static readonly IPen HighlightPen = AppTheme.Pen(AppTheme.AccentColor, 3);

        public ColorSwatch(Color32 color, bool excluded, bool pinned)
        {
            Value = color;
            _fill = new SolidColorBrush(color.WithAlpha(255).ToColor());
            _excluded = excluded;
            _pinned = pinned;
            Width = Height = 14;
        }

        public Color32 Value { get; }

        /// <summary>결과에서 누른 픽셀의 색: 굵은 강조색 테두리.</summary>
        public bool Highlighted { get => field; set { field = value; InvalidateVisual(); } }

        public override void Render(DrawingContext g)
        {
            DrawBody(g);
            if (!Highlighted) return;
            var r = new Rect(Bounds.Size);
            g.DrawRectangle(null, HighlightUnder, r.Inflate(1));
            g.DrawRectangle(null, HighlightPen, r.Inflate(1));
        }

        private void DrawBody(DrawingContext g)
        {
            var r = new Rect(Bounds.Size);
            g.FillRectangle(_fill, r);
            if (_pinned)
            {
                g.DrawRectangle(null, PinnedPen, r.Deflate(0.75));
                var corner = new StreamGeometry();
                using (var ctx = corner.Open())
                {
                    ctx.BeginFigure(new Avalonia.Point(r.Right - 7, r.Top), true);
                    ctx.LineTo(new Avalonia.Point(r.Right, r.Top));
                    ctx.LineTo(new Avalonia.Point(r.Right, r.Top + 7));
                    ctx.EndFigure(true);
                }
                g.DrawGeometry(AppTheme.AccentBrush, CornerPen, corner);
                return;
            }
            if (!_excluded)
            {
                g.DrawRectangle(null, NormalPen, r.Deflate(0.5));
                return;
            }
            using (g.PushClip(r))
            {
                g.DrawLine(ExcludedUnder, r.TopLeft, r.BottomRight);
                g.DrawLine(ExcludedPen, r.TopLeft, r.BottomRight);
            }
            g.DrawRectangle(null, ExcludedPen, r.Deflate(0.75));
        }
    }

    /// <summary>색 칸 줄 끝의 '+' 칸(색 칸과 같은 14×14): 원본에서 색 추가(스포이드). 스포이드 중에는 눌린 모양(파란 바탕).</summary>
    private sealed class PinAddCell : Control
    {
        private static readonly IPen BorderPen = AppTheme.Pen(AppTheme.BorderColor);
        private static readonly IPen PressedPen = AppTheme.Pen(AppTheme.AccentColor);

        public PinAddCell()
        {
            Width = Height = 14;
        }

        public bool Pressed { get => field; set { field = value; InvalidateVisual(); } }

        public override void Render(DrawingContext g)
        {
            var r = new Rect(Bounds.Size);
            g.FillRectangle(Pressed ? AppTheme.AccentBrush : AppTheme.PanelBrush, r);
            g.DrawRectangle(null, Pressed ? PressedPen : BorderPen, r.Deflate(0.5));
            VectorIcons.Draw(g, VectorIcon.Plus, r, 12, Pressed ? Brushes.White : AppTheme.TextBrush, 2.5);
        }
    }

    /// <summary>
    /// 색 칸 묶음: "색 N개"(결과가 실제로 쓴 색 수) + 고른 후보가 쓴 색 칸(많이 쓴 색부터), 결과에 없는 고정 색(흐리게), 결과에 없는 뺀 색(되살릴 수 있게 끝에 —
    /// 빗금·빨간 테두리, 흐리게)과 줄 끝의 '+' 칸(<see cref="PinAddCell"/> — 원본에서 색 추가). 풍선 = HEX·픽셀 수.
    /// 아래에 뺀 색이 있으면 "색 빼기 N개 적용 중 · 모두 되살리기", 고정 색이 있으면 "고정 색 N개 · 모두 해제".
    /// 좌클릭 = 쓰인 곳 보기(<see cref="PixelateDialog.ShowColorUse"/> — 뺀 색이면 있던 자리), 우클릭 = 고정 색이면 고정 해제, 아니면 이 색 빼기/되살리기(<see cref="PixelateDialog.ToggleColor"/>).
    /// 큰 미리보기와 크게 보기가 하나씩 두고, 대화상자가 같은 색·뺀 색·고정 색으로 함께 채운다(<see cref="PixelateDialog.ShowColors"/>).
    /// </summary>
    private sealed class ColorsBlock : StackPanel
    {
        /// <summary>결과에 없는 색 칸(뺀 색·쓰이지 않은 고정 색)의 불투명도.</summary>
        private const double AbsentOpacity = 0.5;
        private readonly PixelateDialog _owner;
        private readonly TextBlock _label, _excludeText, _pinText;
        private readonly WrapPanel _swatches;
        private readonly ScrollViewer _swatchScroll;
        private Control? _host;
        /// <summary>견본 칸의 최대 높이(들어 있는 패널 높이에 대한 비율, 기본 ½ — 위쪽 손잡이를 끌어 바꿈).</summary>
        private double _fraction = DefaultFraction;
        private double _dragStartY, _dragStartHeight;
        private bool _dragging;

        public const double DefaultFraction = 0.5;
        private const double MinFraction = 0.05, MaxFraction = 0.9;

        /// <summary>손잡이를 끌어 견본 칸 높이 비율을 바꿨을 때(놓을 때 한 번 — 설정에 기억).</summary>
        public event Action<double>? FractionChanged;

        /// <summary>견본 칸의 최대 높이 비율(<see cref="MinFraction"/>~<see cref="MaxFraction"/>, 기본 ½).</summary>
        public double Fraction
        {
            get => _fraction;
            set
            {
                _fraction = Math.Clamp(double.IsFinite(value) ? value : DefaultFraction, MinFraction, MaxFraction);
                FitSwatches();
            }
        }
        private readonly StackPanel _notice, _pinNotice;
        private readonly PinAddCell _add;

        public ColorsBlock(PixelateDialog owner)
        {
            _owner = owner;
            // 색 칸 사이 빈 곳도 대상 도움말(F1)에서 이 묶음으로 잡히게(투명 바탕 = 누를 수 있음).
            Background = Brushes.Transparent;
            _label = new TextBlock { Foreground = AppTheme.TextBrush, FontSize = AppTheme.SmallFontSize, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 2) };
            ToolTip.SetTip(_label, UiStrings.Pixelate_Colors_Tip);
            _swatches = new WrapPanel { Orientation = Orientation.Horizontal };
            _add = new PinAddCell { Margin = new Thickness(0, 0, 1, 1), Cursor = new Cursor(StandardCursorType.Hand) };
            ToolTip.SetTip(_add, UiStrings.Pixelate_Pin_Add);
            _add.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(_add).Properties.IsLeftButtonPressed) return;
                e.Handled = true;
                owner.SetPicking(!owner._picking);
            };
            _excludeText = new TextBlock { Foreground = AppTheme.WarningBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center };
            _notice = Notice(_excludeText, UiStrings.Pixelate_Exclude_RestoreAll, owner.RestoreAllColors);
            _pinText = new TextBlock { Foreground = AppTheme.AccentBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center };
            _pinNotice = Notice(_pinText, UiStrings.Pixelate_Pin_ClearAll, owner.ClearPins);
            // 대상 도움말(F1): '+'(원본에서 색 추가)·고정 색 알림은 "색 고정", 뺀 색 알림은 "색 빼기"(색 칸 자체는 묶음에 붙인 자리).
            _add.HelpAt("pixelate-color-edit", anchor: "Pinning a color");
            _pinNotice.HelpAt("pixelate-color-edit", anchor: "Pinning a color");
            _notice.HelpAt("pixelate-color-edit", anchor: "Excluding a color");
            // 색이 많아 견본이 들어 있는 패널의 절반을 넘으면 그 높이에서 자르고 세로로 스크롤한다(미리보기가 가려지지 않게).
            _swatchScroll = new ScrollViewer
            {
                Content = _swatches,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            Children.Add(ResizeGrip());
            Children.Add(_label);
            Children.Add(_swatchScroll);
            Children.Add(_notice);
            Children.Add(_pinNotice);
            _swatches.Children.Add(_add);
            AttachedToVisualTree += (_, _) =>
            {
                _host = Parent as Control;
                if (_host is null) return;
                _host.SizeChanged += OnHostSizeChanged;
                FitSwatches();
            };
            DetachedFromVisualTree += (_, _) =>
            {
                if (_host is not null) _host.SizeChanged -= OnHostSizeChanged;
                _host = null;
            };
        }

        private void OnHostSizeChanged(object? sender, SizeChangedEventArgs e) => FitSwatches();

        /// <summary>견본 칸의 최대 높이 = 들어 있는 패널 높이 × <see cref="Fraction"/>(높이를 아직 모르면 제한 없음). 색이 적으면 그보다 낮다.</summary>
        private void FitSwatches()
        {
            double h = _host?.Bounds.Height ?? 0;
            _swatchScroll.MaxHeight = h > 0 ? Math.Max(24, h * _fraction) : double.PositiveInfinity;
        }

        /// <summary>
        /// 맨 위 손잡이(가운데 짧은 선): 위아래로 끌면 견본 칸 최대 높이가 바뀐다(위로 = 크게, 묶음이 패널 아래에 붙어 있으므로). 두 번 누르면 기본(½)으로.
        /// </summary>
        private Border ResizeGrip()
        {
            var grip = new Border
            {
                Height = 8,
                Background = Brushes.Transparent,
                Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
                Child = new Border { Width = 36, Height = 3, CornerRadius = new CornerRadius(1.5), Background = AppTheme.BorderBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            ToolTip.SetTip(grip, UiStrings.Pixelate_Colors_ResizeTip);
            grip.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed) return;
                e.Handled = true;
                if (e.ClickCount >= 2)
                {
                    Fraction = DefaultFraction;
                    FractionChanged?.Invoke(_fraction);
                    return;
                }
                _dragging = true;
                _dragStartY = e.GetPosition(_host ?? this).Y;
                _dragStartHeight = _swatchScroll.Bounds.Height;
                e.Pointer.Capture(grip);
            };
            grip.PointerMoved += (_, e) =>
            {
                double h = _host?.Bounds.Height ?? 0;
                if (!_dragging || h <= 0) return;
                double height = _dragStartHeight - (e.GetPosition(_host).Y - _dragStartY);
                Fraction = height / h;
            };
            grip.PointerReleased += (_, e) =>
            {
                if (!_dragging) return;
                _dragging = false;
                e.Pointer.Capture(null);
                FractionChanged?.Invoke(_fraction);
            };
            grip.PointerCaptureLost += (_, _) => _dragging = false;
            return grip;
        }

        /// <summary>안내 한 줄: 글 · 밑줄 친 링크 단추(<paramref name="link"/>).</summary>
        private static StackPanel Notice(TextBlock text, string link, Action click)
        {
            var button = new Button
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand),
                Content = new TextBlock
                {
                    Text = link,
                    Foreground = AppTheme.AccentBrush,
                    FontSize = AppTheme.SmallFontSize,
                    TextDecorations = TextDecorations.Underline,
                },
            };
            button.Click += (_, _) => click();
            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Margin = new Thickness(0, 2, 0, 0),
                IsVisible = false,
                Children = { text, new TextBlock { Text = "·", Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, VerticalAlignment = VerticalAlignment.Center }, button },
            };
        }

        /// <summary>스포이드 중('+' 칸이 눌린 모양).</summary>
        public bool Picking { set => _add.Pressed = value; }

        /// <param name="used">결과가 쓴 색과 픽셀 수(보일 순서대로).</param>
        /// <param name="excluded">뺀 색(HEX).</param>
        /// <param name="pinned">고정 색(HEX).</param>
        public void Show(IReadOnlyList<(Color32 Color, int Count)> used, IReadOnlyList<string> excluded, IReadOnlyList<string> pinned)
        {
            _label.Text = UiStrings.FormatPixelate_Pal_Info(count: used.Count);
            EndHighlight();
            _swatches.Children.Clear();
            foreach (var (color, n) in used)
            {
                bool pin = PaletteEdits.MatchesAny(pinned, color);
                Add(color, !pin && PaletteEdits.MatchesAny(excluded, color), pin, false,
                    pin ? UiStrings.FormatPixelate_ColorTip_Pinned(hex: color.ToHex(), count: n) : UiStrings.FormatPixelate_ColorTip(hex: color.ToHex(), count: n));
            }
            foreach (var pin in PaletteEdits.Colors(pinned))
                if (!used.Any(u => PaletteEdits.Matches(u.Color, pin)))
                    Add(pin, false, true, true, UiStrings.FormatPixelate_ColorTip_PinnedUnused(hex: pin.ToHex()));
            foreach (var gone in PaletteEdits.Colors(excluded))
                if (!used.Any(u => PaletteEdits.Matches(u.Color, gone)) && !PaletteEdits.MatchesAny(pinned, gone))
                    Add(gone, true, false, true, UiStrings.FormatPixelate_ColorTip_Excluded(hex: gone.ToHex()));
            _swatches.Children.Add(_add);
            _excludeText.Text = UiStrings.FormatPixelate_Exclude_Notice(count: excluded.Count);
            _notice.IsVisible = excluded.Count > 0;
            _pinText.Text = UiStrings.FormatPixelate_Pin_Notice(count: pinned.Count);
            _pinNotice.IsVisible = pinned.Count > 0;
        }

        private ColorSwatch? _highlighted;
        private readonly DispatcherTimer _pulse = new() { Interval = TimeSpan.FromMilliseconds(16) };
        private readonly Stopwatch _pulseClock = new();
        /// <summary>강조 테두리를 두는 시간과 크기 맥박(커졌다 돌아옴) 시간.</summary>
        private const double HighlightSeconds = 2.4, PulseSeconds = 0.5;

        /// <summary>
        /// 결과에서 누른 픽셀의 색 칸 강조: 굵은 강조색 테두리(<see cref="HighlightSeconds"/>초) + 잠깐 커졌다 돌아오는 맥박, 목록이 넘치면 그 칸이 보이게 굴림.
        /// 같은 색 칸이 없으면(뺀 색 등) 아무것도 하지 않는다.
        /// </summary>
        public void Highlight(Color32 color)
        {
            EndHighlight();
            var swatch = _swatches.Children.OfType<ColorSwatch>().FirstOrDefault(s => s.Value.WithAlpha(255) == color.WithAlpha(255));
            if (swatch is null) return;
            _highlighted = swatch;
            swatch.Highlighted = true;
            swatch.BringIntoView(); // 견본 칸이 스크롤될 때 가려진 색도 보이게.
            swatch.ZIndex = 1;
            swatch.RenderTransform = new ScaleTransform(1, 1);
            swatch.BringIntoView();
            _pulseClock.Restart();
            _pulse.Tick -= OnPulse;
            _pulse.Tick += OnPulse;
            _pulse.Start();
        }

        private void OnPulse(object? sender, EventArgs e)
        {
            double t = _pulseClock.Elapsed.TotalSeconds;
            if (_highlighted is not { } s || t >= HighlightSeconds) { EndHighlight(); return; }
            double k = t < PulseSeconds ? 1 + 0.6 * Math.Sin(Math.PI * t / PulseSeconds) : 1;
            if (s.RenderTransform is ScaleTransform st && st.ScaleX != k) { st.ScaleX = k; st.ScaleY = k; }
        }

        private void EndHighlight()
        {
            _pulse.Stop();
            if (_highlighted is not { } s) return;
            s.Highlighted = false;
            s.ZIndex = 0;
            s.RenderTransform = null;
            _highlighted = null;
        }

        private void Add(Color32 color, bool excluded, bool pinned, bool absent, string tip)
        {
            var swatch = new ColorSwatch(color, excluded, pinned)
            {
                Margin = new Thickness(0, 0, 1, 1),
                Cursor = new Cursor(StandardCursorType.Hand),
                Opacity = absent ? AbsentOpacity : 1,
            };
            ToolTip.SetTip(swatch, tip + "\n" + (pinned ? UiStrings.Pixelate_ColorClick_Pinned : UiStrings.Pixelate_ColorClick));
            swatch.PointerPressed += (_, e) =>
            {
                var props = e.GetCurrentPoint(swatch).Properties;
                if (props.IsLeftButtonPressed) _owner.ShowColorUse(color);
                else if (props.IsRightButtonPressed) _owner.ToggleColor(color);
                else return;
                e.Handled = true;
            };
            _swatches.Children.Add(swatch);
        }
    }

    /// <summary>
    /// 크게 보기 겹판: 대화상자 전체를 덮는 어두운 바탕 위의 판 — 위 줄(제목, 이전·재생/멈춤·다음·격자 보기·그림 맞춤, 도움말, 닫기), 가운데 <see cref="ZoomPairView"/>(결과 | 원본),
    /// 아래 색 판정 줄(<see cref="PixelTraceRow"/> — 픽셀을 누르면 보임), 색 칸 묶음(<see cref="ColorsBlock"/>)과 프레임 띠(프레임이 하나면 숨김).
    /// 프레임 번호·재생·FPS·격자 보기·뺀 색은 큰 미리보기(<see cref="FramePreview"/>)와 같이 쓰고, 고른 후보(색 빼기 포함)가 바뀌면 함께 바뀐다.
    /// 판 밖(어두운 바탕)을 누르거나 Esc·닫기 단추로 닫고, Space = 재생/멈춤, ←→ = 이전·다음 프레임.
    /// </summary>
    private sealed class ZoomOverlay : Grid
    {
        private readonly ZoomPairView _view;
        private readonly Action _close;

        public ZoomOverlay(FramePreview preview, Action togglePlay, Action<int> step, Action close, Control trace, Control colors, Control strip)
        {
            _close = close;
            Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0));
            IsVisible = false;
            Focusable = true;
            _view = new ZoomPairView(preview);
            PlayButton = Ui.IconButton(VectorIcon.Pause, UiStrings.Pixelate_Play, (_, _) => togglePlay());
            var prev = Ui.IconButton(VectorIcon.ChevronLeft, UiStrings.Pixelate_PrevFrame, (_, _) => step(-1));
            var next = Ui.IconButton(VectorIcon.ChevronRight, UiStrings.Pixelate_NextFrame, (_, _) => step(1));
            var gridIcon = Ui.Icon(VectorIcon.Grid3x3, 14);
            gridIcon.Margin = new Thickness(0, 1);
            GridButton = new ToggleButton
            {
                Content = gridIcon,
                Margin = new Thickness(2),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            }.Tip(UiStrings.Pixelate_ShowGrid);
            GridButton.IsCheckedChanged += (_, _) => _view.ShowGrid = GridButton.On();
            var fitButton = Ui.IconButton(VectorIcon.Maximize2, UiStrings.Pixelate_Zoom_Fit, (_, _) => _view.FitToPane());
            var closeButton = Ui.IconButton(VectorIcon.X, UiStrings.Pixelate_Zoom_Close, (_, _) => close());
            var title = new TextBlock { Text = UiStrings.Pixelate_Zoom_Title, Foreground = AppTheme.TextBrush, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
            // 위 줄: 제목·재생 단추·격자 보기·그림 맞춤·정보박스(조작 안내 풍선) | 최적화 그래프와 그 바로 오른쪽 최적화 정보(도는 칸·최적화한 후보일 때, 왼쪽에 붙임) | 닫기.
            _optInfo = new TextBlock
            {
                Foreground = AppTheme.DimTextBrush,
                FontSize = AppTheme.SmallFontSize,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                TextAlignment = TextAlignment.Left,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 8, 0),
                IsVisible = false,
            };
            var bar = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(closeButton, Dock.Right);
            var controls = Ui.Row(title, prev, PlayButton, next, GridButton, fitButton, Ui.InfoBadge(UiStrings.Pixelate_Zoom_Hint));
            DockPanel.SetDock(controls, Dock.Left);
            bar.Children.Add(closeButton);
            bar.Children.Add(controls);
            var graphBox = new DockPanel { Margin = new Thickness(8, 0) };
            DockPanel.SetDock(_graph, Dock.Left);
            graphBox.Children.Add(_graph);
            graphBox.Children.Add(_optInfo);
            bar.Children.Add(graphBox);
            // 아래 = 색 판정 줄 + 색 칸 묶음 + 프레임 띠(큰 미리보기와 같은 상태), 남는 자리 = 두 칸 그림.
            var content = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(bar, Dock.Top);
            DockPanel.SetDock(strip, Dock.Bottom);
            DockPanel.SetDock(colors, Dock.Bottom);
            DockPanel.SetDock(trace, Dock.Bottom);
            content.Children.Add(bar);
            content.Children.Add(strip);
            content.Children.Add(colors);
            content.Children.Add(trace);
            content.Children.Add(_view);
            // 대상 도움말(F1): 판 = 크게 보기 쪽, 어두운 바탕 = 닫기 줄, 위 줄 단추·두 칸 그림·최적화 정보는 그 설명 자리.
            this.HelpAt("pixelate-zoom", anchor: "Esc · click outside");
            _view.HelpAt("pixelate-zoom", anchor: "Zooming and panning");
            foreach (var c in new Control[] { prev, PlayButton, next }) c.HelpAt("pixelate-zoom", anchor: "Space · Left/Right");
            GridButton.HelpAt("pixelate-zoom", anchor: "Show grid button");
            fitButton.HelpAt("pixelate-zoom", anchor: "Fit image");
            closeButton.HelpAt("pixelate-zoom", anchor: "Esc · click outside");
            graphBox.HelpAt("pixelate-zoom", anchor: "Optimization info");
            Children.Add(new Border
            {
                Child = content,
                Background = AppTheme.PanelBrush,
                BorderBrush = AppTheme.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6),
                Margin = new Thickness(28),
            }.HelpAt("pixelate-zoom", shot: "pixelate-zoom"));
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) close();
                else if (e.Key == Key.Space) togglePlay();
                else if (e.Key == Key.Left) step(-1);
                else if (e.Key == Key.Right) step(1);
                else return;
                e.Handled = true;
            };
        }

        /// <summary>두 칸 그림(스포이드 — 오른쪽 원본 칸에서 칸 고르기).</summary>
        public ZoomPairView View => _view;

        /// <summary>재생/멈춤 단추(아이콘은 대화상자가 큰 미리보기 단추와 함께 맞춤).</summary>
        public Button PlayButton { get; }

        /// <summary>격자 보기 단추(눌림 = 원본 칸 경계 + 결과 픽셀 격자 — 대화상자가 "격자 보기" 체크와 서로 맞춤).</summary>
        public ToggleButton GridButton { get; }

        private readonly TextBlock _optInfo;
        /// <summary>위 줄 최적화 점수 그래프(큰 미리보기 옆 그래프와 같은 모양 — 도는 칸은 따라 그리고, 최적화한 후보는 돌던 동안의 그래프).</summary>
        private readonly OptimizeGraph _graph = new() { Width = 180, Height = 26, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };

        /// <summary>위 줄 그래프 오른쪽 최적화 정보(빈 글이면 숨김, 잘리면 풍선에 전부).</summary>
        public void SetOptimizeInfo(string text)
        {
            _optInfo.Text = text;
            _optInfo.IsVisible = text.Length > 0;
            ToolTip.SetTip(_optInfo, text.Length > 0 ? text : null);
        }

        /// <summary>점수 그래프를 바꾼다(null이면 숨김).</summary>
        public void SetGraph(GraphData? data)
        {
            _graph.IsVisible = data is not null;
            if (data is not null) _graph.Load(data);
            else _graph.Clear();
        }

        /// <summary>도는 칸을 보는 중: 큰 미리보기 옆 그래프에 더한 점을 그대로 더한다.</summary>
        public void AddGraphPoint(double score, int pass)
        {
            if (_graph.IsVisible) _graph.Add(score, pass);
        }

        /// <summary>보이고 결과를 가장 큰 정수 배율로 맞춘 뒤 키보드 초점을 받는다.</summary>
        public void Open()
        {
            IsVisible = true;
            _view.Refit();
            Focus();
        }

        /// <summary>판 밖(어두운 바탕)을 누르면 닫는다.</summary>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (!ReferenceEquals(e.Source, this)) return;
            e.Handled = true;
            _close();
        }
    }

    /// <summary>
    /// 크게 보기의 두 칸: 왼쪽 = 지금 프레임 결과(처음엔 칸에 들어가는 가장 큰 정수 배율, 체커), 오른쪽 = 같은 프레임의 원본(배경 지운 모습)을 결과와 같은 화면 크기로
    /// — 결과 픽셀 하나 자리에 그 칸의 원본이 온다. 격자 보기면 결과엔 픽셀마다 한 칸인 격자, 원본엔 실제 칸 경계. 색 칸을 좌클릭하면 결과 칸에도 그 색이 쓰인 곳을 강조.
    /// 결과 픽셀 좌클릭 = 쓰인 곳 보기(<see cref="ResultPixelClicked"/>), 우클릭 = 그 색 빼기/되살리기(<see cref="ResultPixelRightClicked"/>), 원본 칸 좌클릭 = <see cref="SourceCellClicked"/>.
    /// 휠 = 포인터 자리를 축으로 세밀하게 확대·축소, 끌기 = 이동, 두 번 누르기 = 정수 배율로 다시 맞춤 — 두 칸이 함께 움직인다.
    /// 스포이드 중(<see cref="Picking"/>)이면 오른쪽 원본 칸이 스포이드 커서·올린 칸 강조, 왼쪽 클릭 = 그 칸 고르기(<see cref="CellPicked"/>), 오른쪽 클릭 = 그만.
    /// </summary>
    private sealed class ZoomPairView : Control
    {
        private const double Gap = 8, CaptionHeight = 20;
        private readonly FramePreview _preview;
        private double _zoom = 1;
        private Vector _offset;
        private bool _fitted;
        private bool _fitExact;
        private PixelSize _fittedSize;
        private Avalonia.Point? _drag;

        public ZoomPairView(FramePreview preview)
        {
            _preview = preview;
            ClipToBounds = true;
            Focusable = true;
            preview.IndexChanged += _ => InvalidateVisual();
            preview.FlashChanged += InvalidateVisual;
        }

        public bool ShowGrid { get => field; set { field = value; InvalidateVisual(); } }

        /// <summary>스포이드 중 원본 둘레 강조 밝기(0~1, null = 그리지 않음).</summary>
        public double? PickPulse { get => field; set { field = value; InvalidateVisual(); } }

        /// <summary>왼쪽 결과 칸의 픽셀을 끌지 않고 좌클릭(프레임, 결과 x, y).</summary>
        public event Action<int, int, int>? ResultPixelClicked;
        /// <summary>왼쪽 결과 칸의 픽셀을 끌지 않고 우클릭(프레임, 결과 x, y — 스포이드 중에는 <see cref="PickCancelled"/>).</summary>
        public event Action<int, int, int>? ResultPixelRightClicked;
        /// <summary>오른쪽 원본 칸의 칸을 끌지 않고 좌클릭(스포이드가 아닐 때 — 스포이드 중에는 <see cref="CellPicked"/>). 원본 칸 우클릭은 아무것도 하지 않는다.</summary>
        public event Action<CellHover>? SourceCellClicked;
        private Avalonia.Point? _click;
        /// <summary>누른 단추가 오른쪽인지(<see cref="_click"/>).</summary>
        private bool _clickRight;

        /// <summary>스포이드 중 오른쪽 원본 칸에서 칸을 왼쪽 클릭(두 번째 값 = Shift — 스포이드를 계속).</summary>
        public event Action<CellHover, bool>? CellPicked;
        /// <summary>스포이드 중 오른쪽 클릭.</summary>
        public event Action? PickCancelled;
        private CellHover? _pickHover;

        public bool Picking
        {
            get => field;
            set
            {
                field = value;
                if (!value) { _pickHover = null; Cursor = null; }
                InvalidateVisual();
            }
        }

        /// <summary>오른쪽 원본 칸의 배치: 화면 사각형(결과와 같은 자리)·원본 시작점·배율(화면 px / 원본 px). 그림이 없으면 null.</summary>
        private (Rect Dest, double Sx0, double Sy0, double Kx, double Ky)? SourceMapping()
        {
            var bmp = _preview.FrameBitmap;
            var map = _preview.Map;
            if (bmp is null || map is null) return null;
            var size = bmp.PixelSize;
            var left = LeftPane;
            var rdest = new Rect(RightPane.X + _offset.X, left.Y + _offset.Y, size.Width * _zoom, size.Height * _zoom);
            // 원본에서 결과 캔버스가 덮는 자리: 칸 (0,0) = 캔버스 (OffsetX, OffsetY), 칸 크기 = 평균 칸 크기(경계가 흔들리면 조금 어긋남).
            // 결과가 칸 대응과 다른 캔버스면(프레임 크기가 다름) 원본 범위를 같은 자리에 비율대로 맞춘다.
            double cw, ch, sx0, sy0;
            if (_preview.SameCanvas && map.XCuts.Length > 1 && map.YCuts.Length > 1)
            {
                cw = (map.XCuts[^1] - map.XCuts[0]) / (double)(map.XCuts.Length - 1);
                ch = (map.YCuts[^1] - map.YCuts[0]) / (double)(map.YCuts.Length - 1);
                sx0 = map.XCuts[0] - map.OffsetX * cw;
                sy0 = map.YCuts[0] - map.OffsetY * ch;
            }
            else
            {
                var b = map.SourceBounds;
                double k = Math.Max(b.Width / (double)size.Width, b.Height / (double)size.Height);
                cw = ch = Math.Max(k, 1e-6);
                sx0 = b.X - (size.Width * k - b.Width) / 2;
                sy0 = b.Y - (size.Height * k - b.Height) / 2;
            }
            return (rdest, sx0, sy0, rdest.Width / (size.Width * cw), rdest.Height / (size.Height * ch));
        }

        /// <summary>화면 점이 가리키는 지금 프레임의 원본 칸(오른쪽 칸 밖이거나 칸 경계 밖이면 null).</summary>
        private CellHover? SourceCellAt(Avalonia.Point p)
        {
            if (!RightPane.Contains(p) || SourceMapping() is not { } m || _preview.Map is not { } map) return null;
            return CutOverlay.HitFrame(map, _preview.Index, m.Sx0 + (p.X - m.Dest.X) / m.Kx, m.Sy0 + (p.Y - m.Dest.Y) / m.Ky);
        }

        /// <summary>처음 열 때·두 번 눌렀을 때의 정수 배율 맞춤.</summary>
        public void Refit()
        {
            _fitExact = false;
            _fitted = false;
            InvalidateVisual();
        }

        /// <summary>두 칸을 같은 배율로, 비율을 유지하며 칸의 가로나 세로에 딱 맞춘다.</summary>
        public void FitToPane()
        {
            _fitExact = true;
            _fitted = false;
            InvalidateVisual();
        }

        private Rect LeftPane => new(0, CaptionHeight, Math.Max(0, (Bounds.Width - Gap) / 2), Math.Max(0, Bounds.Height - CaptionHeight));
        private Rect RightPane => new(LeftPane.Right + Gap, CaptionHeight, LeftPane.Width, LeftPane.Height);

        /// <summary>오른쪽 원본 칸 자리(튜토리얼이 스포이드 중에 비춤).</summary>
        public Rect SourcePane => RightPane;

        private void Fit(PixelSize size)
        {
            var pane = LeftPane;
            if (size.Width <= 0 || size.Height <= 0 || pane.Width <= 0 || pane.Height <= 0) return;
            double fit = _fitExact
                ? Math.Min(pane.Width / size.Width, pane.Height / size.Height)
                : Math.Min((pane.Width - 8) / size.Width, (pane.Height - 8) / size.Height);
            if (fit <= 0) return;
            _zoom = _fitExact ? fit : fit >= 1 ? Math.Floor(fit) : Math.Max(0.05, fit);
            _offset = new Vector((pane.Width - size.Width * _zoom) / 2, (pane.Height - size.Height * _zoom) / 2);
            _fitted = true;
            _fittedSize = size;
        }

        /// <summary>포인터가 있는 칸 안 좌표(두 칸이 같은 배치).</summary>
        private Avalonia.Point PaneLocal(Avalonia.Point p)
        {
            var pane = p.X >= RightPane.X ? RightPane : LeftPane;
            return new Avalonia.Point(p.X - pane.X, p.Y - pane.Y);
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            var p = PaneLocal(e.GetPosition(this));
            double z = ImageUtil.ZoomWheelStep(_zoom, e.Delta.Y > 0, 128);
            if (z == _zoom) { e.Handled = true; return; }
            _fitExact = false;
            _offset = new Vector(p.X - (p.X - _offset.X) * z / _zoom, p.Y - (p.Y - _offset.Y) * z / _zoom);
            _zoom = z;
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            Focus();
            e.Handled = true;
            var point = e.GetCurrentPoint(this);
            if (Picking && point.Properties.IsRightButtonPressed) { PickCancelled?.Invoke(); return; }
            if (Picking && point.Properties.IsLeftButtonPressed && RightPane.Contains(point.Position))
            {
                if (SourceCellAt(point.Position) is { } h) CellPicked?.Invoke(h, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                return;
            }
            _drag = e.GetPosition(this);
            bool left = point.Properties.IsLeftButtonPressed, right = point.Properties.IsRightButtonPressed;
            _clickRight = right;
            // 좌클릭은 결과 칸·원본 칸, 우클릭은 결과 칸에서만(원본 칸 우클릭은 아무것도 하지 않음).
            _click = e.ClickCount == 1 && ((left && (LeftPane.Contains(point.Position) || RightPane.Contains(point.Position))) || (right && LeftPane.Contains(point.Position)))
                ? point.Position : null;
            e.Pointer.Capture(this);
            if (e.ClickCount == 2) Refit();
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var p = e.GetPosition(this);
            if (Picking && _drag is null)
            {
                Cursor = RightPane.Contains(p) ? CutOverlay.PickerCursor : null;
                var h = SourceCellAt(p);
                if (h != _pickHover) { _pickHover = h; InvalidateVisual(); }
            }
            if (_drag is not { } start) return;
            _offset += p - start;
            _drag = p;
            InvalidateVisual();
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (_pickHover is null) return;
            _pickHover = null;
            InvalidateVisual();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            _drag = null;
            e.Pointer.Capture(null);
            var p = e.GetPosition(this);
            if (_click is { } start && Math.Abs(p.X - start.X) <= 4 && Math.Abs(p.Y - start.Y) <= 4 && _preview.FrameBitmap is { } bmp)
            {
                var left = LeftPane;
                if (left.Contains(start))
                {
                    int x = (int)Math.Floor((start.X - left.X - _offset.X) / _zoom), y = (int)Math.Floor((start.Y - left.Y - _offset.Y) / _zoom);
                    if (x >= 0 && y >= 0 && x < bmp.PixelSize.Width && y < bmp.PixelSize.Height)
                        (_clickRight ? ResultPixelRightClicked : ResultPixelClicked)?.Invoke(_preview.Index, x, y);
                }
                else if (!_clickRight && SourceCellAt(start) is { } h) SourceCellClicked?.Invoke(h);
            }
            _click = null;
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            var bmp = _preview.FrameBitmap;
            if (bmp is null) return;
            var size = bmp.PixelSize;
            if (!_fitted || size != _fittedSize) Fit(size);
            var left = LeftPane;
            var right = RightPane;
            string zoom = "×" + _zoom.ToString("0.##", CultureInfo.CurrentCulture);
            AppTheme.DrawTextIn(g, UiStrings.FormatPixelate_Preview_Result(index: _preview.Index + 1, count: _preview.FrameCount)
                + " · " + ZoomImageView.SizeText(size.Width, size.Height) + "  " + zoom,
                new Rect(4, 0, left.Width - 8, 18), AppTheme.TextBrush, AppTheme.SmallFontSize, bold: true);
            var sourceLabel = _preview.Map is { } labelMap
                ? UiStrings.Pixelate_Preview_Source + " · " + ZoomImageView.SizeText(labelMap.SourceBounds.Width, labelMap.SourceBounds.Height)
                : UiStrings.Pixelate_Preview_Source;
            AppTheme.DrawTextIn(g, sourceLabel, new Rect(right.X + 4, 0, right.Width - 8, 18), AppTheme.TextBrush, AppTheme.SmallFontSize, bold: true);

            var dest = new Rect(left.X + _offset.X, left.Y + _offset.Y, size.Width * _zoom, size.Height * _zoom);
            using (g.PushClip(left))
            {
                AppTheme.DrawChecker(g, dest.Intersect(left), 8);
                using (ImageUtil.Pixelated(g))
                    g.DrawImage(bmp, new Rect(0, 0, size.Width, size.Height), dest);
                if (ShowGrid) CutOverlay.DrawPixels(g, dest, size.Width, size.Height, left);
                if (_preview.FlashMask is { } mask && _preview.FrameImage is { } image)
                    FramePreview.DrawColorRegions(g, image, mask, dest, _zoom);
                if (_preview.Marked is { } mk && mk.Frame == _preview.Index)
                    CutOverlay.DrawMark(g, new Rect(dest.X + mk.X * _zoom, dest.Y + mk.Y * _zoom, _zoom, _zoom));
            }

            var src = _preview.SourceBitmap;
            var map = _preview.Map;
            if (src is null || map is null || SourceMapping() is not { } sm) return;
            var (rdest, sx0, sy0, kx, ky) = sm;
            using (g.PushClip(right))
            {
                double ScreenX(double x) => rdest.X + (x - sx0) * kx;
                double ScreenY(double y) => rdest.Y + (y - sy0) * ky;
                // 원본 쪽 그림은 그 프레임 범위만(그림 (0,0) = 범위 왼쪽 위) — 범위 밖은 비워 두고, 원본 사각형이 그림을 넘으면 늘어나 그려지지 않게 잘라서 그린다.
                var origin = map.SourceBounds.Location;
                var full = new Rect(origin.X, origin.Y, src.PixelSize.Width, src.PixelSize.Height);
                var srcRect = new Rect(sx0, sy0, rdest.Width / kx, rdest.Height / ky).Intersect(full);
                AppTheme.DrawChecker(g, rdest.Intersect(right), 8);
                if (srcRect.Width > 0 && srcRect.Height > 0)
                {
                    var to = new Rect(ScreenX(srcRect.X), ScreenY(srcRect.Y), srcRect.Width * kx, srcRect.Height * ky);
                    using (ImageUtil.Pixelated(g))
                        g.DrawImage(src, srcRect.Translate(new Vector(-origin.X, -origin.Y)), to);
                }
                if (ShowGrid) CutOverlay.Draw(g, map, ScreenX, ScreenY, kx, right);
                if (_preview.Marked is { } marked && marked.Frame == _preview.Index)
                {
                    int column = marked.X - map.OffsetX, row = marked.Y - map.OffsetY;
                    var layout = map.Layout();
                    if (column >= 0 && column < layout.Columns && row >= 0 && row < layout.Rows)
                    {
                        var (x0, y0, x1, y1) = layout.Cell(column, row);
                        CutOverlay.DrawMark(g, new Rect(ScreenX(x0), ScreenY(y0), (x1 - x0) * kx, (y1 - y0) * ky));
                    }
                }
                if (Picking && _pickHover is { } h && h.Frame == _preview.Index)
                {
                    var (x0, y0, x1, y1) = CutOverlay.CellRect(map, h.Column, h.Row);
                    g.DrawRectangle(null, CutOverlay.Highlight, new Rect(ScreenX(x0), ScreenY(y0), (x1 - x0) * kx, (y1 - y0) * ky));
                }
                if (PickPulse is { } level)
                {
                    var shown = rdest.Intersect(new Rect(ScreenX(full.X), ScreenY(full.Y), full.Width * kx, full.Height * ky)).Intersect(right);
                    CutOverlay.DrawPickPulse(g, shown, level);
                }
            }
        }
    }

    /// <summary>
    /// 고른 후보 크게 보기: 왼쪽은 지금 프레임(휠로 세밀하게 확대, 체커), 오른쪽은 같은 프레임의 원본(배경 지운 모습에서 그 프레임 픽셀만 — 상자 밖·이웃 프레임·버린 잡티는 빼고,
    /// 칸 선은 왼쪽 큰 원본 보기에만).
    /// 원본 보기에서 칸에 마우스를 올리면 그 프레임에 멈추고 결과의 같은 픽셀을 강조한다. 프레임은 <see cref="Index"/>로 바꾼다.
    /// 누르면 키보드 초점(Space·←→)을 받고, 결과·원본 그림을 끌지 않고 좌클릭하면 <see cref="OpenRequested"/>(크게 보기 — <see cref="ZoomOverlay"/>),
    /// 결과 그림을 우클릭하면 <see cref="ResultPixelRightClicked"/>(그 픽셀 색 빼기/되살리기).
    /// 스포이드 중(<see cref="Picking"/>)이면 원본 그림이 스포이드 커서·올린 칸 강조(재생 멈춤), 왼쪽 클릭 = 그 칸 고르기(<see cref="CellPicked"/>), 오른쪽 클릭 = 그만.
    /// </summary>
    private sealed class FramePreview : Control
    {
        private List<WriteableBitmap> _frames = [];
        /// <summary>원본 쪽 준비 결과(null = 비움)와 프레임마다 그 프레임 픽셀만 남긴 원본 그림(<see cref="PixelateSource.FrameImage"/> — 처음 보일 때 만듦).</summary>
        private PixelateSource? _sourceData;
        private WriteableBitmap?[] _sources = [];
        private IReadOnlyList<PixelateFrameMap> _maps = [];
        private bool _sameCanvas;
        private int _index;
        private CellHover? _hover;

        public int FrameCount => _frames.Count;

        /// <summary>보이는 프레임이 바뀜(재생·띠·키·마우스 올림).</summary>
        public event Action<int>? IndexChanged;

        public FramePreview()
        {
            ClipToBounds = true;
            Focusable = true;
            _flashTimer = new UiDebouncer(TimeSpan.FromMilliseconds(1200), EndFlash);
        }

        public int Index
        {
            get => _index;
            set
            {
                int v = _frames.Count == 0 ? 0 : ((value % _frames.Count) + _frames.Count) % _frames.Count;
                if (v == _index) return;
                _index = v;
                InvalidateVisual();
                IndexChanged?.Invoke(v);
            }
        }

        /// <param name="excluded">색 빼기 전 색(<see cref="PixelateResult.CommonExcludedFrames"/>, 프레임과 같은 자리 — 없으면 빈 목록).</param>
        /// <param name="sameCanvas">결과 프레임이 칸 대응(<see cref="PixelateFrameMap"/>)과 같은 캔버스인지(아니면 결과 쪽 강조는 하지 않음).</param>
        public void SetFrames(IReadOnlyList<PixelImage> frames, IReadOnlyList<PixelImage> excluded, PixelateSource? source, IReadOnlyList<PixelateFrameMap> maps, bool sameCanvas)
        {
            foreach (var b in _frames) b.Dispose();
            _frames = frames.Select(ImageUtil.ToBitmap).ToList();
            _images = [.. frames];
            _excludedImages = excluded;
            _flashMasks = null;
            SetSource(source);
            _maps = maps;
            _sameCanvas = sameCanvas;
            _hover = null;
            Marked = null;
            _index = Math.Min(_index, Math.Max(0, _frames.Count - 1));
            InvalidateVisual();
            IndexChanged?.Invoke(_index);
        }

        /// <summary>원본 쪽 그림(고른 후보의 준비 결과 — 프레임마다 그 프레임 픽셀만, null = 비움)만 바꾼다.</summary>
        public void SetSource(PixelateSource? source)
        {
            if (ReferenceEquals(source, _sourceData)) return;
            foreach (var b in _sources) b?.Dispose();
            _sourceData = source;
            _sources = source is null ? [] : new WriteableBitmap?[source.Split.Frames.Count];
            InvalidateVisual();
        }

        public void SetHover(CellHover? h)
        {
            _hover = h;
            if (h is { } v && v.Frame < _frames.Count) Index = v.Frame;
            InvalidateVisual();
        }

        /// <summary>강조할 자리(프레임마다 픽셀 순서) — 없으면 강조하지 않음.</summary>
        private bool[][]? _flashMasks;
        private readonly UiDebouncer _flashTimer;
        private List<PixelImage> _images = [];
        private IReadOnlyList<PixelImage> _excludedImages = [];

        /// <summary>
        /// 결과에서 이 색을 쓴 픽셀과, 색 빼기 전에 이 색이었던(뺀 색과 맞는) 픽셀을 잠깐(1.2초) 강조한다 —
        /// 뺀 색은 결과에 없으므로 그 색이 있던 자리(지금은 다른 색)가 강조된다.
        /// </summary>
        public void Flash(Color32 color)
        {
            var was = new Dictionary<uint, bool>();
            _flashMasks = new bool[_images.Count][];
            for (int f = 0; f < _images.Count; f++)
            {
                var px = _images[f].Pixels;
                var ex = f < _excludedImages.Count ? _excludedImages[f].Pixels : null;
                var mask = new bool[px.Length];
                for (int i = 0; i < px.Length; i++)
                {
                    if (px[i] == color) mask[i] = true;
                    else if (ex is not null && ex[i].A != 0)
                    {
                        if (!was.TryGetValue(ex[i].Argb, out bool m)) was[ex[i].Argb] = m = PaletteEdits.Matches(ex[i], color);
                        mask[i] = m;
                    }
                }
                _flashMasks[f] = mask;
            }
            _flashTimer.Restart();
            InvalidateVisual();
            FlashChanged?.Invoke();
        }

        private void EndFlash()
        {
            _flashMasks = null;
            Marked = null;
            InvalidateVisual();
            FlashChanged?.Invoke();
        }

        /// <summary>결과에서 누른 픽셀(프레임, x, y) — 색 강조(<see cref="Flash"/>)가 끝나면 지워진다. 크게 보기도 같은 표시를 그린다.</summary>
        public (int Frame, int X, int Y)? Marked { get; private set; }

        /// <summary>누른 결과 픽셀 표시(<see cref="Flash"/> 다음에 — 같은 1.2초 뒤 함께 지워짐).</summary>
        public void Mark(int frame, int x, int y)
        {
            Marked = (frame, x, y);
            InvalidateVisual();
            FlashChanged?.Invoke();
        }

        /// <summary>스포이드 중 원본 둘레 강조 밝기(0~1, null = 그리지 않음).</summary>
        public double? PickPulse { get => field; set { field = value; InvalidateVisual(); } }

        /// <summary>재생 한 걸음(원본 칸에 마우스를 올린 동안은 멈춤).</summary>
        public void Step()
        {
            if (_frames.Count == 0 || _hover is not null || _pickHover is not null) return;
            Index = _index + 1;
        }

        /// <summary>보이는 프레임에서 강조 중인 자리(<see cref="Flash"/>, 없으면 null)와 그 프레임의 픽셀 — 크게 보기도 같은 강조를 그린다.</summary>
        public bool[]? FlashMask => _flashMasks is { } m && _index < m.Length ? m[_index] : null;
        public PixelImage? FrameImage => _index < _images.Count ? _images[_index] : null;
        /// <summary>색 강조가 시작되거나 끝남.</summary>
        public event Action? FlashChanged;

        /// <summary>보이는 프레임 그림(없으면 null) — 크게 보기가 같은 그림을 그린다.</summary>
        public WriteableBitmap? FrameBitmap => _frames.Count == 0 ? null : _frames[_index];
        /// <summary>
        /// 보이는 프레임의 원본 그림: 배경 지운 원본을 그 프레임 범위(<see cref="PixelateFrameMap.SourceBounds"/> — 그림 (0,0) = 범위 왼쪽 위)로 자르고 그 프레임 픽셀만 남긴 것.
        /// 범위 밖·버린 잡티·이웃 프레임은 그리지 않는다(결과에 들어갈 수 있는 원본만). 없으면 null.
        /// </summary>
        public WriteableBitmap? SourceBitmap => _sourceData is { } data && _index < _sources.Length
            ? _sources[_index] ??= ImageUtil.ToBitmap(data.FrameImage(_index))
            : null;
        /// <summary>보이는 프레임의 칸 대응(없으면 null).</summary>
        public PixelateFrameMap? Map => _index < _maps.Count ? _maps[_index] : null;
        /// <summary>결과 프레임이 칸 대응과 같은 캔버스인지.</summary>
        public bool SameCanvas => _sameCanvas;

        /// <summary>결과·원본 그림을 (끌지 않고) 좌클릭 — 크게 보기를 연다(쓰인 곳 보기·원본 칸 대응은 크게 보기에서).</summary>
        public event Action? OpenRequested;
        /// <summary>결과 그림의 픽셀을 (끌지 않고) 우클릭(프레임, 결과 x, y — 스포이드 중에는 <see cref="PickCancelled"/>).</summary>
        public event Action<int, int, int>? ResultPixelRightClicked;
        /// <summary>스포이드 중 원본 그림의 칸을 왼쪽 클릭(두 번째 값 = Shift — 스포이드를 계속).</summary>
        public event Action<CellHover, bool>? CellPicked;
        /// <summary>스포이드 중 오른쪽 클릭.</summary>
        public event Action? PickCancelled;

        private Rect _resultRect, _sourceRect;
        private Avalonia.Point? _press, _pressRight;
        /// <summary>스포이드 중 원본 그림에서 마우스를 올린 칸.</summary>
        private CellHover? _pickHover;

        public bool Picking
        {
            get => field;
            set
            {
                field = value;
                if (!value) _pickHover = null;
                InvalidateVisual();
            }
        }

        private bool OnImage(Avalonia.Point p) => _resultRect.Contains(p) || _sourceRect.Contains(p);

        /// <summary>원본 그림 위 화면 점이 가리키는 지금 프레임의 칸(원본 그림 밖·칸 경계 밖이면 null).</summary>
        private CellHover? SourceCellAt(Avalonia.Point p)
        {
            if (!_sourceRect.Contains(p) || _index >= _maps.Count) return null;
            var m = _maps[_index];
            var b = m.SourceBounds;
            if (b.Width <= 0) return null;
            double k = _sourceRect.Width / b.Width;
            return CutOverlay.HitFrame(m, _index, b.X + (p.X - _sourceRect.X) / k, b.Y + (p.Y - _sourceRect.Y) / k);
        }

        /// <summary>
        /// 누르면 늘 키보드 초점(Space·←→)을 받는다. 결과나 원본 그림을 좌클릭하고 제자리에서 떼면 크게 보기(스포이드 중 원본 칸 누르기는 색 추가),
        /// 결과 그림을 우클릭하고 제자리에서 떼면 그 픽셀 색 빼기/되살리기(<see cref="ResultPixelRightClicked"/>).
        /// </summary>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            Focus();
            var point = e.GetCurrentPoint(this);
            var p = point.Position;
            if (Picking && (point.Properties.IsRightButtonPressed || (point.Properties.IsLeftButtonPressed && _sourceRect.Contains(p))))
            {
                e.Handled = true;
                _press = _pressRight = null;
                if (point.Properties.IsRightButtonPressed) PickCancelled?.Invoke();
                else if (SourceCellAt(p) is { } h) CellPicked?.Invoke(h, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                return;
            }
            _press = point.Properties.IsLeftButtonPressed && OnImage(p) ? p : null;
            _pressRight = point.Properties.IsRightButtonPressed && _resultRect.Contains(p) ? p : null;
            base.OnPointerPressed(e);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            var p = e.GetPosition(this);
            if (_press is { } start && Math.Abs(p.X - start.X) <= 4 && Math.Abs(p.Y - start.Y) <= 4 && _frames.Count > 0) OpenRequested?.Invoke();
            if (_pressRight is { } r && Math.Abs(p.X - r.X) <= 4 && Math.Abs(p.Y - r.Y) <= 4 && FrameBitmap is { } bmp && _resultRect.Width > 0 && _resultRect.Height > 0)
            {
                var size = bmp.PixelSize;
                int x = (int)Math.Floor((r.X - _resultRect.X) * size.Width / _resultRect.Width), y = (int)Math.Floor((r.Y - _resultRect.Y) * size.Height / _resultRect.Height);
                if (x >= 0 && y >= 0 && x < size.Width && y < size.Height) ResultPixelRightClicked?.Invoke(_index, x, y);
            }
            _press = _pressRight = null;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var p = e.GetPosition(this);
            bool picker = Picking && _sourceRect.Contains(p);
            Cursor = picker ? CutOverlay.PickerCursor : OnImage(p) ? HandCursor : null;
            var h = picker ? SourceCellAt(p) : null;
            if (h == _pickHover) return;
            _pickHover = h;
            InvalidateVisual();
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (_pickHover is null) return;
            _pickHover = null;
            InvalidateVisual();
        }

        private static readonly Cursor HandCursor = new(StandardCursorType.Hand);

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            if (_frames.Count == 0) return;
            var bmp = _frames[_index];
            double half = Math.Floor(bounds.Width / 2);
            var size = bmp.PixelSize;
            var label = UiStrings.FormatPixelate_Preview_Result(index: _index + 1, count: _frames.Count) + " · " + ZoomImageView.SizeText(size.Width, size.Height);
            AppTheme.DrawTextIn(g, label, new Rect(4, 0, half - 8, 18), AppTheme.TextBrush, AppTheme.SmallFontSize, bold: true);
            var dest = ImageUtil.DrawFitted(g, bmp, new Rectangle(0, 0, size.Width, size.Height), new Rect(4, 20, half - 8, bounds.Height - 24), checker: true);
            _resultRect = dest;
            _sourceRect = default;
            if (FlashMask is { } mask && dest.Width > 0 && _index < _images.Count)
                DrawColorRegions(g, _images[_index], mask, dest, dest.Width / size.Width);
            var hover = (_pickHover ?? _hover) is { } h && h.Frame == _index && h.Frame < _maps.Count ? h : (CellHover?)null;
            if (hover is { } hv && _sameCanvas && dest.Width > 0)
            {
                var m = _maps[hv.Frame];
                double z = dest.Width / size.Width;
                g.DrawRectangle(null, CutOverlay.Highlight, new Rect(dest.X + (hv.Column + m.OffsetX) * z, dest.Y + (hv.Row + m.OffsetY) * z, z, z));
            }
            if (Marked is { } mk && mk.Frame == _index && dest.Width > 0)
            {
                double z = dest.Width / size.Width;
                CutOverlay.DrawMark(g, new Rect(dest.X + mk.X * z, dest.Y + mk.Y * z, z, z));
            }
            if (SourceBitmap is not { } source || _index >= _maps.Count) return;
            var sourceBounds = _maps[_index].SourceBounds;
            AppTheme.DrawTextIn(g, UiStrings.Pixelate_Preview_Source + " · " + ZoomImageView.SizeText(sourceBounds.Width, sourceBounds.Height),
                new Rect(half + 4, 0, bounds.Width - half - 8, 18), AppTheme.TextBrush, AppTheme.SmallFontSize, bold: true);
            _sourceRect = ImageUtil.DrawFitted(g, source, new Rectangle(0, 0, source.PixelSize.Width, source.PixelSize.Height),
                new Rect(half + 4, 20, bounds.Width - half - 8, bounds.Height - 24), checker: true);
            if (_pickHover is { } ph && ph.Frame == _index && _sourceRect.Width > 0)
            {
                var b = _maps[_index].SourceBounds;
                double k = _sourceRect.Width / b.Width;
                var (x0, y0, x1, y1) = CutOverlay.CellRect(_maps[_index], ph.Column, ph.Row);
                g.DrawRectangle(null, CutOverlay.Highlight, new Rect(_sourceRect.X + (x0 - b.X) * k, _sourceRect.Y + (y0 - b.Y) * k, (x1 - x0) * k, (y1 - y0) * k));
            }
            if (PickPulse is { } level && _sourceRect.Width > 0) CutOverlay.DrawPickPulse(g, _sourceRect.Inflate(3), level);
        }

        /// <summary>
        /// 색 강조: 강조 자리(<paramref name="mask"/>, 픽셀 순서)가 아닌 픽셀은 어둡게 덮고, 강조 자리 덩어리(4방향으로 이어진 영역)는 바깥 경계(구멍 둘레 포함)만 그린다 —
        /// 강조 자리와 아닌 픽셀(또는 그림 밖) 사이의 변만 모아, 바깥 어두운 선(4px) 위에 노란 선(2px)으로.
        /// </summary>
        public static void DrawColorRegions(DrawingContext g, PixelImage img, bool[] mask, Rect dest, double z)
        {
            var dim = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
            int w = img.Width, h = img.Height;
            bool On(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && mask[y * w + x];
            var edges = new List<(Avalonia.Point A, Avalonia.Point B)>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!mask[y * w + x])
                    {
                        if (img[x, y].A != 0) g.FillRectangle(dim, new Rect(dest.X + x * z, dest.Y + y * z, z, z));
                        continue;
                    }
                    double l = dest.X + x * z, t = dest.Y + y * z, r = l + z, b = t + z;
                    if (!On(x, y - 1)) edges.Add((new(l, t), new(r, t)));
                    if (!On(x, y + 1)) edges.Add((new(l, b), new(r, b)));
                    if (!On(x - 1, y)) edges.Add((new(l, t), new(l, b)));
                    if (!On(x + 1, y)) edges.Add((new(r, t), new(r, b)));
                }
            if (edges.Count == 0) return;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
                foreach (var (a, b) in edges)
                {
                    ctx.BeginFigure(a, false);
                    ctx.LineTo(b);
                    ctx.EndFigure(false);
                }
            g.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)), 4, lineCap: PenLineCap.Square), geometry);
            g.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(255, 210, 60)), 2, lineCap: PenLineCap.Square), geometry);
        }
    }

    /// <summary>
    /// 결과 프레임 띠: 썸네일(체커, 정수 배율)과 번호, 지금 프레임은 파란 테두리. 누르면 <see cref="Picked"/>.
    /// 썸네일은 대화상자가 만들어 두 띠(큰 미리보기·크게 보기)에 함께 넘기고 정리도 대화상자가 한다.
    /// </summary>
    private sealed class FrameStrip : Control
    {
        public const int Thumb = 56;
        private const int Gap = 4;
        private IReadOnlyList<WriteableBitmap> _thumbs = [];

        public FrameStrip()
        {
            Height = Thumb + 8;
            ClipToBounds = true;
        }

        public int Selected { get => field; set { field = value; InvalidateVisual(); } }

        public event Action<int>? Picked;

        /// <summary>프레임 썸네일(<see cref="Thumb"/> 크기, <see cref="ImageUtil.MakeThumbnail"/>) — 띠가 가지지 않는다.</summary>
        public void SetThumbs(IReadOnlyList<WriteableBitmap> thumbs)
        {
            _thumbs = thumbs;
            Width = Math.Max(1, _thumbs.Count * (Thumb + Gap) + Gap);
            InvalidateVisual();
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            int i = (int)((e.GetPosition(this).X - Gap / 2.0) / (Thumb + Gap));
            if (i >= 0 && i < _thumbs.Count) Picked?.Invoke(i);
        }

        public override void Render(DrawingContext g)
        {
            g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
            for (int i = 0; i < _thumbs.Count; i++)
            {
                var r = new Rect(Gap + i * (Thumb + Gap), 4, Thumb, Thumb);
                g.DrawImage(_thumbs[i], r);
                AppTheme.DrawTextIn(g, (i + 1).ToString(CultureInfo.CurrentCulture), new Rect(r.X + 3, r.Y + 1, Thumb - 6, 14), AppTheme.TextBrush, AppTheme.SmallFontSize, bold: true);
                g.DrawRectangle(null, i == Selected ? AppTheme.Pen(AppTheme.AccentColor, 2) : AppTheme.Pen(AppTheme.BorderColor), r.Inflate(i == Selected ? 1 : 0.5));
            }
        }
    }

    /// <summary>점수 그래프 한 장의 값(<see cref="OptimizeGraph.Snapshot"/> — 끝난 최적화 후보 칸에 붙여 크게 보기에서 다시 그림).</summary>
    private sealed record GraphData(double[] Best, int[] PassStarts, int Pass);

    /// <summary>
    /// 최적화 진행 그래프: 시도마다 지금까지의 최고 점수를 꺾은선으로(오른쪽 아래에 최고 점수 — 끝난 뒤에도 남음). 새 찾기 돌림이 시작된 곳에 옅은 세로 선.
    /// </summary>
    private sealed class OptimizeGraph : Control
    {
        private static readonly IPen PassPen = AppTheme.Pen(Color.FromArgb(110, AppTheme.DimTextColor.R, AppTheme.DimTextColor.G, AppTheme.DimTextColor.B));
        private readonly List<double> _best = [];
        /// <summary>새 돌림의 첫 점 번호(<see cref="_best"/> 안 — 첫 돌림은 빼고).</summary>
        private readonly List<int> _passStarts = [];

        public double Best => _best.Count == 0 ? 0 : _best[^1];

        /// <summary>지금까지 본 가장 큰 돌림 번호.</summary>
        public int Pass { get; private set; } = 1;

        public bool HasData => _best.Count > 0;

        /// <summary>지금 그래프 값의 사본.</summary>
        public GraphData Snapshot() => new([.. _best], [.. _passStarts], Pass);

        /// <summary><paramref name="data"/>를 그린다(앞 값은 버림).</summary>
        public void Load(GraphData data)
        {
            _best.Clear();
            _best.AddRange(data.Best);
            _passStarts.Clear();
            _passStarts.AddRange(data.PassStarts);
            Pass = data.Pass;
            InvalidateVisual();
        }

        public void Clear()
        {
            _best.Clear();
            _passStarts.Clear();
            Pass = 1;
            InvalidateVisual();
        }

        public void Add(double score, int pass)
        {
            if (pass > Pass)
            {
                if (_best.Count > 0) _passStarts.Add(_best.Count);
                Pass = pass;
            }
            _best.Add(_best.Count == 0 ? score : Math.Max(_best[^1], score));
            InvalidateVisual();
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            g.DrawRectangle(null, AppTheme.Pen(AppTheme.BorderColor), bounds.Deflate(0.5));
            if (_best.Count == 0) return;
            double lo = _best[0], hi = _best[^1];
            var label = new Rect(bounds.Width - 40, bounds.Height - 16, 36, 14);
            if (_best.Count == 1)
            {
                AppTheme.DrawTextIn(g, hi.ToString("0.0", CultureInfo.CurrentCulture), label, AppTheme.TextBrush, AppTheme.SmallFontSize);
                return;
            }
            if (hi - lo < 0.5) lo = hi - 0.5;
            double w = bounds.Width - 6, h = bounds.Height - 6;
            foreach (int start in _passStarts)
            {
                double x = Math.Round(3 + w * start / (_best.Count - 1)) + 0.5;
                g.DrawLine(PassPen, new Avalonia.Point(x, 1), new Avalonia.Point(x, bounds.Height - 1));
            }
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                for (int i = 0; i < _best.Count; i++)
                {
                    var pt = new Avalonia.Point(3 + w * i / (_best.Count - 1), 3 + h * (1 - (_best[i] - lo) / (hi - lo)));
                    if (i == 0) ctx.BeginFigure(pt, false);
                    else ctx.LineTo(pt);
                }
                ctx.EndFigure(false);
            }
            g.DrawGeometry(null, AppTheme.Pen(AppTheme.AccentColor, 1.5), geo);
            AppTheme.DrawTextIn(g, hi.ToString("0.0", CultureInfo.CurrentCulture), label, AppTheme.TextBrush, AppTheme.SmallFontSize);
        }
    }

    /// <summary>
    /// 후보 줄의 칸 바탕: 둥근 네모, 테두리 = 고른 칸 파랑, 보통 회색. 도는 중이면 그 위로 짧은 노란 선(꼬리는 흐림)이 테두리를 따라 시계 방향으로 돈다
    /// (<see cref="Phase"/> = 한 바퀴 중 머리 위치). <see cref="Border.Render"/>는 봉인이라 바탕·테두리를 직접 그린다.
    /// </summary>
    private abstract class TileBase : Decorator
    {
        /// <summary>테두리 두께, 바깥 모서리 반지름, 테두리 안쪽 여백.</summary>
        private const double Edge = 2, Radius = 3, Inset = 4;
        private static readonly IPen NormalPen = AppTheme.Pen(AppTheme.BorderColor, Edge);
        private static readonly IPen SelectedPen = AppTheme.Pen(AppTheme.AccentColor, Edge);
        /// <summary>도는 노란 선 길이(px, 둘레의 1/3까지)와 꼬리를 나눈 조각 수 — 조각마다 펜(꼬리 쪽일수록 흐림).</summary>
        private const double SpinLength = 100;
        private const int SpinPieces = 10;
        private static readonly IPen[] SpinPens = [.. Enumerable.Range(1, SpinPieces).Select(i =>
            AppTheme.Pen(Color.FromArgb((byte)Math.Round(255 * Math.Pow((double)i / SpinPieces, 1.5)), AppTheme.FavoriteColor.R, AppTheme.FavoriteColor.G, AppTheme.FavoriteColor.B), Edge))];
        private bool _selected, _running;
        private double _phase;

        protected TileBase()
        {
            Padding = new Thickness(Edge + Inset);
            Margin = new Thickness(3);
        }

        public bool IsSelected
        {
            get => _selected;
            set { _selected = value; InvalidateVisual(); }
        }

        public bool IsRunning
        {
            get => _running;
            set { if (_running == value) return; _running = value; InvalidateVisual(); }
        }

        /// <summary>도는 노란 선 머리의 위치(0~1 — 위 변 왼쪽 끝에서 시작해 시계 방향 한 바퀴).</summary>
        public double Phase
        {
            get => _phase;
            set { _phase = value; if (_running) InvalidateVisual(); }
        }

        public override void Render(DrawingContext g)
        {
            // 테두리 한가운데를 지나는 둥근 네모(바탕은 테두리 가운데까지, 테두리는 바깥 반지름 Radius).
            var r = new Rect(Bounds.Size).Deflate(Edge / 2);
            double rc = Radius - Edge / 2;
            g.DrawRectangle(AppTheme.PanelBrush, _selected ? SelectedPen : NormalPen, r, rc, rc);
            if (!_running) return;
            double a = r.Width - 2 * rc, b = r.Height - 2 * rc, arc = Math.PI * rc / 2;
            if (a <= 0 || b <= 0) return;
            double perimeter = 2 * (a + b) + 4 * arc;
            double length = Math.Min(SpinLength, perimeter / 3), head = _phase * perimeter;

            Avalonia.Point At(double s)
            {
                s %= perimeter;
                if (s < 0) s += perimeter;
                // 위 변 → 오른쪽 위 호 → 오른쪽 변 → 오른쪽 아래 호 → 아래 변 → 왼쪽 아래 호 → 왼쪽 변 → 왼쪽 위 호.
                if (s < a) return new(r.Left + rc + s, r.Top);
                s -= a;
                if (s < arc) return Corner(r.Right - rc, r.Top + rc, -Math.PI / 2, s);
                s -= arc;
                if (s < b) return new(r.Right, r.Top + rc + s);
                s -= b;
                if (s < arc) return Corner(r.Right - rc, r.Bottom - rc, 0, s);
                s -= arc;
                if (s < a) return new(r.Right - rc - s, r.Bottom);
                s -= a;
                if (s < arc) return Corner(r.Left + rc, r.Bottom - rc, Math.PI / 2, s);
                s -= arc;
                if (s < b) return new(r.Left, r.Bottom - rc - s);
                s -= b;
                return Corner(r.Left + rc, r.Top + rc, Math.PI, Math.Min(s, arc));
            }

            Avalonia.Point Corner(double cx, double cy, double start, double s)
            {
                double t = start + (rc > 0 ? s / rc : 0);
                return new(cx + rc * Math.Cos(t), cy + rc * Math.Sin(t));
            }

            // 꼬리(흐림)부터 머리(진함)까지 조각마다 1px 간격으로 둘레를 따라 잇는다.
            double piece = length / SpinPieces;
            for (int i = 0; i < SpinPieces; i++)
            {
                double from = head - length + i * piece;
                int steps = Math.Max(1, (int)Math.Ceiling(piece));
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(At(from), false);
                    for (int k = 1; k <= steps; k++) ctx.LineTo(At(from + piece * k / steps));
                    ctx.EndFigure(false);
                }
                g.DrawGeometry(null, SpinPens[i], geo);
            }
        }

        /// <summary>칸 썸네일(112×112, 정수 배율로 또렷하게).</summary>
        protected Image Thumb { get; } = CreateThumb();

        private WriteableBitmap? _preview;

        private static Image CreateThumb()
        {
            var image = new Image { Width = 112, Height = 112 };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            return image;
        }

        /// <summary>도는 중 지금까지의 1위 결과 첫 프레임으로 썸네일을 바꾼다(앞서 그린 미리보기는 버림).</summary>
        public void ShowPreview(PixelImage frame)
        {
            var old = _preview;
            _preview = ImageUtil.MakeThumbnail(frame, 112);
            Thumb.Source = _preview;
            old?.Dispose();
        }
    }

    /// <summary>
    /// 후보 칸: 첫 프레임 썸네일(체커, 정수 배율), 제목(프리셋 이름 — "이름(변경)"·"지금 설정"), 색 수·크기, 외곽선 맞추기 방식,
    /// 아래에 <paramref name="marker"/>("설정 그대로(70.1)"·"최적화(87.6)"·"시간초과(60.4)" 같은 까닭과 점수). 풍선은 제목(칸 폭에서 잘려도 전체)·까닭과 점수·
    /// 색 수와 크기·칸 크기 다음에 점수 항목별 내역. 누르면 고르고, 두 번 누르면 적용.
    /// </summary>
    private sealed class CandidateTile : TileBase
    {
        public CandidateTile(PixelateCandidate c, bool selected, string name, string? marker)
        {
            Candidate = c;
            var r = c.Result;
            Thumb.Source = ImageUtil.MakeThumbnail(r.Frames[0], 112);
            var title = new TextBlock
            {
                Text = name,
                MaxWidth = 112,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = AppTheme.TextBrush,
                FontWeight = FontWeight.Bold,
            };
            var info = new TextBlock
            {
                Text = UiStrings.FormatPixelate_TileInfo(colors: r.Palette.Count, width: r.Size.Width, height: r.Size.Height, frames: r.Frames.Count),
                Foreground = AppTheme.DimTextBrush,
                FontSize = AppTheme.SmallFontSize,
            };
            var fit = new TextBlock { Text = FitName(c.Settings.Cleanup.OutlineFit), Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
            var lines = new StackPanel { Spacing = 2, Children = { Thumb, title, info, fit } };
            if (marker is not null)
                lines.Children.Add(new TextBlock { Text = marker, Foreground = AppTheme.AccentBrush, FontSize = AppTheme.SmallFontSize, FontWeight = FontWeight.Bold }
                    .HelpAt("pixelate-candidates", anchor: "Blue line at the bottom"));
            Child = lines;
            // 대상 도움말(F1): "후보 칸 읽기" 표 — 칸 전체, 그 안의 썸네일·이름·색 수와 크기·외곽선 맞춤 줄.
            this.HelpAt("pixelate-candidates", anchor: "Reading a candidate tile");
            Thumb.HelpAt("pixelate-candidates", anchor: "Candidate tile thumbnail");
            title.HelpAt("pixelate-candidates", anchor: "Preset name");
            info.HelpAt("pixelate-candidates", anchor: "Colors · size · frames");
            fit.HelpAt("pixelate-candidates", anchor: "Outline fit mode");
            Cursor = new Cursor(StandardCursorType.Hand);
            ToolTip.SetTip(this, Tip(c, name, marker));
            IsSelected = selected;
        }

        public PixelateCandidate Candidate { get; }
    }

        /// <summary>풍선: 굵은 제목, 까닭과 점수(까닭이 없으면 점수만)·색 수와 크기·칸 크기(흐린 글), 빈 줄 뒤 점수 항목별 내역.</summary>
        private static Control Tip(PixelateCandidate c, string name, string? marker)
        {
            var r = c.Result;
            var ci = CultureInfo.CurrentCulture;
            var score = marker ?? UiStrings.FormatPixelate_TileScore(score: c.Score.Total.ToString("0.0", ci));
            var summary = string.Join("\n",
                score,
                UiStrings.FormatPixelate_TileInfo(colors: r.Palette.Count, width: r.Size.Width, height: r.Size.Height, frames: r.Frames.Count),
                UiStrings.FormatPixelate_TileScale(scale: r.Scale.ToString("0.##", ci)));
            var parts = string.Join("\n", c.Score.Parts.Select(p => UiStrings.FormatPixelate_Breakdown(
                name: TermName(p.Term), value: FormatValue(p), bad: Math.Round(p.Badness * 100), weight: p.Weight.ToString("0.#", ci))));
            return new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = name, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, MaxWidth = 360 },
                    new TextBlock { Text = summary, Foreground = AppTheme.DimTextBrush },
                    new TextBlock { Text = parts },
                },
            };
        }

    /// <summary>
    /// 아직 결과가 없는 프리셋 칸(모든 프리셋을 돌리는 중의 대기·도는 칸, 하나만 돌리는데 같은 이름 칸이 없을 때 맨 앞에 먼저 만드는 칸,
    /// 체크했지만 아직 돌리지 않은 프리셋 칸): 빈 썸네일 자리, 프리셋 이름, "대기"·"최적화 중(점수)"·"돌리지 않음".
    /// </summary>
    private sealed class PendingTile : TileBase
    {
        public PendingTile(string presetName, TextBlock marker)
        {
            PresetName = presetName;
            // 결과가 나오기 전에는 빈 자리, 도는 동안에는 지금까지의 1위 그림(<see cref="TileBase.ShowPreview"/>).
            var thumb = new Border { Width = 112, Height = 112, Background = AppTheme.BackBrush, CornerRadius = new CornerRadius(2), Child = Thumb };
            var title = new TextBlock
            {
                Text = presetName,
                MaxWidth = 112,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = AppTheme.DimTextBrush,
                FontWeight = FontWeight.Bold,
            };
            Child = new StackPanel { Spacing = 2, Children = { thumb, title, marker } };
            // 대상 도움말(F1): 도는 칸·기다리는 칸·돌리지 않은 칸.
            this.HelpAt("pixelate-candidates", anchor: "Running and not-run tiles");
        }

        public string PresetName { get; }
        /// <summary>체크했지만 아직 돌리지 않은 프리셋 칸(우클릭으로 그 프리셋만 돌림).</summary>
        public bool Idle { get; init; }
    }
}
