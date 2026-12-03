using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Chickxel.App.Localization;
using Chickxel.Core.Pixelate;

namespace Chickxel.App;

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
