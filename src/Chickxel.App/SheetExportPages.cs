using System.Globalization;
using Avalonia.Media.Immutable;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 내보내기 창(<see cref="ExportDialog"/>)의 이미지 형식(PNG·JPG 등) 부분. 바꾸면 바로 프로젝트에 적용된다(설정 하나마다 실행취소 1단계).
/// <see cref="FormatOptions"/>(형식 묶음 안, 형식 콤보 아래) = "Unity용으로 내보내기(.meta)" 체크(<see cref="ExportSettings.WriteMeta"/>) + JPG면 품질.
/// <see cref="SettingsColumn"/>(왼쪽, 형식 묶음 아래) = 위에서 아래로 접을 수 있는 묶음: 공통(내보낼 결과 + 두 결과가 같이 쓰는 시트 설정 <see cref="ExportSettings.Common"/>)
/// → 파일(저장 시 내보내기·폴더) → 프레임 시트(이름·Single 프레임·경로) → 부위 아틀라스(이름·원래 위치 유지·Sprite Library·경로)
/// → 고급("시트별 다르게" — <see cref="ExportSettings.PartsOverride"/>, 켜면 시트 설정 칸이 한 벌 더)
/// → Unity Import Settings(Unity Texture Importer 인스펙터와 같은 항목·이름, Unity 체크가 켜졌을 때만, 처음엔 접힘).
/// <see cref="Preview"/>(오른쪽) = 만들어질 결과 파일(① 프레임 시트, ② 부위 아틀라스 — 파일마다 이름 + 칸 너비에 맞춘 시트 + 칸 목록).
/// <see cref="SaveCopy"/> = 다른 이름으로 저장: 같은 시트를 프로젝트와 상관없는 독립 파일로(.meta·기록 없음, <see cref="ProjectExport.PlanCopy"/>).
/// 형식 묶음 제목 줄 오른쪽 "프리셋 ▾" = <see cref="PresetButton"/>(<see cref="ExportPresetBar"/>).
/// 프로젝트 이벤트는 <see cref="Attach"/>~<see cref="Detach"/> 사이에만 듣고, 미리보기는 <see cref="PreviewShown"/>일 때만 만든다. 접은 묶음은 <see cref="AppSettings"/>에 기억한다.
/// </summary>
public sealed partial class SheetExportPages
{
    /// <summary>Import Settings 이름표 너비(Unity 항목 이름).</summary>
    private const int LabelWidth = 160;
    /// <summary>시트 설정·파일 묶음 이름표 너비.</summary>
    private const int SettingLabelWidth = 118;
    /// <summary>대상 도움말(F1) 가이드 쪽("내보내기 창").</summary>
    public const string GuidePage = "screen-export";
    private static readonly IImmutableSolidColorBrush CellPenColor = new ImmutableSolidColorBrush(Color.FromArgb(200, 230, 200, 90));
    private static readonly string[] PivotNames = ["Center", "Top Left", "Top", "Top Right", "Left", "Right", "Bottom Left", "Bottom", "Bottom Right", "Custom"];

    private readonly EditorContext _ctx;
    private readonly AppSettings _settings;
    /// <summary>폴더·스킨 고르기 창과 진행 덮개를 띄울 창.</summary>
    private readonly Window _owner;
    private readonly Action<float>? _ppuChanged;
    /// <summary>파일을 썼음(경로들, 상태 표시줄 문구).</summary>
    private readonly Action<IReadOnlyList<string>, string> _exported;
    /// <summary>프로젝트 → 화면 갱신(설정 칸마다 하나).</summary>
    private readonly List<Action<SpriteProject>> _refresh = new();
    /// <summary>창을 열 때(또는 프로젝트가 바뀔 때) 기억해 둘 값(칸 이름 규칙 경고·예전 설정 안내).</summary>
    private readonly List<Action<SpriteProject>> _atOpen = new();
    /// <summary>글자 칸의 아직 반영하지 않은 값을 반영(창을 닫을 때).</summary>
    private readonly List<Action> _commitTexts = new();
    private readonly StackPanel _settingsColumn, _formatOptions;
    private readonly Expander _advanced, _importSettings;
    private readonly PreviewSection _framesSection, _partsSection;
    private readonly TextBlock _copyResult;
    private readonly UiDebouncer _rebuild;
    private readonly EventHandler _onReplaced, _onCurrent;
    private readonly EventHandler<ProjectChangedEventArgs> _onChanged;
    private bool _updating, _previewDirty = true, _customPivot, _attached, _previewShown;

    /// <param name="ctx">편집기 상태(현재 프로젝트).</param>
    /// <param name="settings">접은 묶음·마지막 폴더를 기억할 앱 설정.</param>
    /// <param name="owner">이 부분을 담은 창(저장·폴더·스킨 고르기 창, 진행 덮개, 프리셋 알림의 주인).</param>
    /// <param name="exported">다른 이름으로 저장으로 파일을 썼음(경로들, 상태 표시줄 문구).</param>
    /// <param name="ppuChanged">사용자가 PPU를 바꿨을 때(마지막 PPU 기억용).</param>
    public SheetExportPages(EditorContext ctx, AppSettings settings, Window owner, Action<IReadOnlyList<string>, string> exported, Action<float>? ppuChanged = null)
    {
        _rebuild = new UiDebouncer(TimeSpan.FromMilliseconds(300), RebuildPreview);
        _ctx = ctx;
        _settings = settings;
        _owner = owner;
        _exported = exported;
        _ppuChanged = ppuChanged;

        // ── 오른쪽: 미리보기 ──
        _framesSection = BuildSection("① ", null);
        // 부위 아틀라스가 따로 설정을 쓰면 그 설정이 있는 곳 안내(설정 칸은 왼쪽 "고급"에만 둔다).
        var overrideLine = Beside(Note(UiStrings.S_UnityExportDialog_UnityExportDialog_97F3AEFCEC),
            Ui.Button(UiStrings.S_UnityExportDialog_UnityExportDialog_777398C2AE, (_, _) => ShowAdvanced()).Tip(UiStrings.S_UnityExportDialog_UnityExportDialog_A76A76E0B6))
            .HelpAt("screen-export-sheet", anchor: "Turning on Advanced > Per sheet");
        _refresh.Add(p => overrideLine.IsVisible = X(p).PartsOverride is not null);
        _partsSection = BuildSection("② ", overrideLine);
        Preview = Ui.ScrollHost(Ui.Stack(_framesSection.Panel, _partsSection.Panel)).HelpAt(GuidePage, anchor: "The output preview lists each file");

        // ── 형식 묶음 안: 게임 엔진(없음 / Unity / Godot / JSON) — 고른 엔진의 옵션이 그 아래에 + JPG 품질 ──
        var prefab = Toggle(UiStrings.Export_UnityPrefab, p => X(p).WritePrefab, (p, v) => X(p).WritePrefab = v, UiStrings.Export_UnityPrefab)
            .Tip(UiStrings.Export_UnityPrefabTip);
        var animations = Toggle(UiStrings.Export_UnityAnimations, p => X(p).WriteAnimations, (p, v) => X(p).WriteAnimations = v, UiStrings.Export_UnityAnimations)
            .Tip(UiStrings.Export_UnityAnimationsTip);
        var unityAssets = Note("");
        var unityOptions = Ui.Stack(prefab, animations, unityAssets);
        _refresh.Add(p =>
        {
            unityAssets.IsVisible = X(p).WritePrefab || X(p).WriteAnimations;
            if (!unityAssets.IsVisible || p.Path is null) { unityAssets.Text = ""; return; }
            var paths = ProjectExport.GetUnityAssetPaths(p, p.Path, assumePartContent: true);
            unityAssets.Text = paths.Count == 0 ? UiStrings.Export_UnityAssetsNone : "→ " + string.Join(", ", paths.Select(Path.GetFileName)) + " (+ .meta)";
        });
        var godotScene = Toggle(UiStrings.Export_GodotScene, p => X(p).GodotScene, (p, v) => X(p).GodotScene = v, UiStrings.Export_GodotScene)
            .Tip(UiStrings.Export_GodotSceneTip);
        var godotFiles = Note("");
        var godotOptions = Ui.Stack(godotScene, godotFiles);
        var jsonFiles = Note("");
        var jsonOptions = Ui.Stack(jsonFiles);
        unityOptions.Children.Add(TileOptions(ExportEngine.Unity));
        godotOptions.Children.Add(TileOptions(ExportEngine.Godot));
        _refresh.Add(p =>
        {
            var files = p.Path is null ? [] : ProjectExport.GetEngineDataPaths(p, p.Path);
            var text = !X(p).ExportFrames ? UiStrings.Export_EngineNeedsFrames
                : files.Count == 0 ? "" : "→ " + string.Join(", ", files.Take(4).Select(Path.GetFileName)) + (files.Count > 4 ? ", …" : "");
            godotFiles.Text = jsonFiles.Text = text;
            godotFiles.IsVisible = jsonFiles.IsVisible = text.Length > 0;
        });
        var engineTitle = new TextBlock { Text = UiStrings.Export_Engine, Foreground = AppTheme.TextBrush, Margin = new Thickness(0, 6, 0, 2) };
        var engines = Ui.Stack(engineTitle,
            EngineChoice(ExportEngine.None, UiStrings.Export_EngineNone, UiStrings.Export_EngineNoneTip, null),
            EngineChoice(ExportEngine.Unity, UiStrings.Export_EngineUnity, UiStrings.Export_EngineUnityTip, unityOptions),
            EngineChoice(ExportEngine.Godot, UiStrings.Export_EngineGodot, UiStrings.Export_EngineGodotTip, godotOptions),
            EngineChoice(ExportEngine.Json, UiStrings.Export_EngineJson, UiStrings.Export_EngineJsonTip, jsonOptions),
            EngineChoice(ExportEngine.Tiled, UiStrings.Export_EngineTiled, UiStrings.Export_EngineTiledTip, TileOptions(ExportEngine.Tiled)));
        // 색 바꾸기용(흰색 명암): 엔진에서 스프라이트 색을 골라 칠할 바탕으로
        var tint = Toggle(UiStrings.Export_TintBase, p => X(p).TintBase, (p, v) => X(p).TintBase = v, UiStrings.Export_TintBase).Tip(UiStrings.Export_TintBaseTip);
        var tintLine = Line(tint, Ui.InfoBadge(UiStrings.Export_TintBaseInfo, TintBaseExample));
        tintLine.Margin = new Thickness(0, 6, 0, 0);
        _formatOptions = Ui.Stack(engines, JpegQualityLine(), tintLine, IndexedPngOptions());
        _formatOptions.Margin = new Thickness(0, 2, 0, 0);

        // ── 왼쪽: 설정(위에서 아래로) ──
        var commonTitle = SectionTitle();
        var (files, frames, parts, advanced) = BuildExportSections();
        var framesBox = Section("frames", SectionTitle(UiStrings.S_UnityExportDialog_UnityExportDialog_D2793FD9C8), frames).HelpAt("screen-export-sheet", anchor: "Frame sheet section");
        var partsBox = Section("parts", SectionTitle(UiStrings.S_UnityExportDialog_UnityExportDialog_B18F4A0368), parts).HelpAt("screen-export-sheet", anchor: "Layer atlas section");
        _advanced = Section("advanced", SectionTitle(UiStrings.S_UnityExportDialog_UnityExportDialog_6A9E6CDC2F), advanced).HelpAt("screen-export-sheet", anchor: "Turning on Advanced > Per sheet");
        // Unity Import Settings는 .meta를 쓸 때만 의미가 있다(처음엔 접힘).
        _importSettings = Section("import", SectionTitle("Unity Import Settings"), BuildImportTab(), expandedByDefault: false).HelpAt("screen-export-unity-import", anchor: "Import Settings");
        _refresh.Add(p =>
        {
            // 고른 결과의 묶음만 보인다(둘 다 꺼진 예전 설정이면 프레임 시트 묶음).
            framesBox.IsVisible = FramesShown(p);
            partsBox.IsVisible = _advanced.IsVisible = PartsShown(p);
            _importSettings.IsVisible = X(p).Engine == ExportEngine.Unity;
        });
        _settingsColumn = Ui.Stack(
            Section("common", commonTitle, BuildCommonBlock(commonTitle)).HelpAt("screen-export-sheet", anchor: "Common section"),
            Section("files", SectionTitle(UiStrings.S_UnityExportDialog_UnityExportDialog_F066DF325B), files).HelpAt("screen-export-sheet", anchor: "Files section"),
            framesBox,
            partsBox,
            _advanced,
            _importSettings);
        _settingsColumn.HelpAt(GuidePage, anchor: "Middle = settings");

        _copyResult = new TextBlock
        {
            Foreground = AppTheme.AccentBrush,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            IsVisible = false,
        };

        // 형식 묶음 제목 줄 오른쪽: 프리셋 단추(누르면 저장·불러오기·관리·기본 설정 창).
        var presetBar = new ExportPresetBar(ctx, owner, X);
        var presetFlyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedRight,
            Content = new Border { Width = 320, Padding = new Thickness(4), Child = presetBar },
        };
        var presetButton = new Button
        {
            Content = Ui.IconLabel(VectorIcon.ChevronDown, UiStrings.S_UnityExportDialog_UnityExportDialog_DF3C668D29, iconAfter: true),
            Padding = new Thickness(10, 1),
        }.Tip(UiStrings.S_UnityExportDialog_UnityExportDialog_73AC3FD6C5).HelpAt("screen-export-sheet", anchor: "Preset (right end of the Format title row");
        presetButton.Click += (_, _) => PopupMenus.Show(presetButton, presetFlyout);
        PresetButton = presetButton;

        _onReplaced = (_, _) => { _customPivot = false; RememberAtOpen(); RefreshAll(); ScheduleRebuild(); };
        _onChanged = (_, e) =>
        {
            RefreshAll();
            if (!(e.Change == ProjectChange.Pixels && _ctx.Project?.IsStrokeActive == true)) ScheduleRebuild();
        };
        _onCurrent = (_, _) => { RefreshAll(); HighlightCurrent(); };
        RememberAtOpen();
        RefreshAll();
    }

    /// <summary>형식 묶음 안(형식 콤보 아래): Unity용으로 내보내기 체크 + JPG 품질.</summary>
    public Control FormatOptions => _formatOptions;
    /// <summary>왼쪽 설정 묶음들(형식 묶음 아래).</summary>
    public Control SettingsColumn => _settingsColumn;
    /// <summary>오른쪽: 만들어질 결과 파일 미리보기.</summary>
    public Control Preview { get; }
    /// <summary>형식 묶음 제목 줄 오른쪽 "프리셋 ▾" 단추.</summary>
    public Control PresetButton { get; }
    /// <summary>다른 이름으로 저장 결과 줄(단추 줄 왼쪽).</summary>
    public Control CopyResult => _copyResult;

    /// <summary>고친 시트의 내보내기 이미지 형식(프로젝트가 없으면 PNG).</summary>
    public ExportImageFormat ImageFormat => _ctx.Project is { } project ? X(project).ImageFormat : ExportImageFormat.Png;

    /// <summary>프로젝트 값을 화면에 다시 채움(형식 콤보를 맞출 때).</summary>
    public event Action? Refreshed;

    /// <summary>고치는 시트: 내보내기 목록의 다른 시트 줄이면 그 설정, null이면 프로젝트의 시트(목록 첫 줄).</summary>
    public ExportSettings? Sheet { get; private set; }

    /// <summary>고칠 시트를 바꾸고 칸·미리보기를 다시 채운다.</summary>
    public void SetSheet(ExportSettings? sheet)
    {
        Sheet = sheet;
        RefreshAll();
        if (_previewShown) RebuildPreview();
        else ScheduleRebuild();
    }

    private ExportSettings X(SpriteProject p) => Sheet ?? p.Export;

    /// <summary>시트 계산(<see cref="ProjectExport"/>)이 고친 시트를 쓰게 하는 범위(이 스레드만).</summary>
    private IDisposable? Scope() => Sheet is { } s ? ProjectExport.UseSheet(s) : null;

    /// <summary>프로젝트의 내보내기 이미지 형식을 바꾼다(실행취소 1단계, 같으면 아무것도 안 함).</summary>
    public void SetImageFormat(ExportImageFormat format)
        => EditSettings(UiStrings.S_UnityExportDialog_BuildExportSections_F80B388117, p => X(p).ImageFormat != format, p => X(p).ImageFormat = format);

    /// <summary>미리보기가 보이는지. 보이게 되면 (설정이 바뀌었으면) 다시 만들고, 숨기면 그림을 버린다.</summary>
    public bool PreviewShown
    {
        get => _previewShown;
        set
        {
            if (_previewShown == value) return;
            _previewShown = value;
            if (!value)
            {
                _rebuild.Cancel();
                _previewDirty = true;
                ClearPreviews();
            }
            else if (_attached && _previewDirty) RebuildPreview();
        }
    }

    /// <summary>창이 열림: 프로젝트 이벤트를 듣고, 보이면 미리보기를 만든다.</summary>
    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _ctx.ProjectReplaced += _onReplaced;
        _ctx.ProjectChanged += _onChanged;
        _ctx.CurrentChanged += _onCurrent;
        if (_previewShown) RebuildPreview();
    }

    /// <summary>창이 닫힘: 입력 중이던 이름·폴더를 반영한 뒤, 이벤트를 끊고 미리보기 그림을 버린다.</summary>
    public void Detach()
    {
        foreach (var commit in _commitTexts) commit();
        if (!_attached) return;
        _attached = false;
        _ctx.ProjectReplaced -= _onReplaced;
        _ctx.ProjectChanged -= _onChanged;
        _ctx.CurrentChanged -= _onCurrent;
        _rebuild.Cancel();
        ClearPreviews();
    }

    private void RememberAtOpen()
    {
        if (_ctx.Project is not { } p) return;
        foreach (var remember in _atOpen) remember(p);
    }

    /// <summary>고급 묶음을 펼치고 그리로 스크롤한다.</summary>
    private void ShowAdvanced()
    {
        _advanced.IsExpanded = true;
        Dispatcher.UIThread.Post(() => _advanced.BringIntoView(), DispatcherPriority.Background);
    }

    // ───────────── 다른 이름으로 저장 ─────────────

    /// <summary>
    /// 다른 이름으로 저장…: 저장 창(지금 형식의 확장자, 기본 이름 = 시트 이름)에서 고른 이름으로 지금 설정이 만드는 시트를 독립 파일로 쓴다
    /// (파일이 여럿이면 그 이름이 앞부분, 이미 있는 파일은 묻고 덮어씀). .meta·기록 없이, 프로젝트는 그대로. 창은 열린 채 결과를 보인다.
    /// </summary>
    public void SaveCopy()
    {
        if (_ctx.Project is not { } p) return;
        foreach (var commit in _commitTexts) commit();
        using var scope = Scope();
        var format = X(p).ImageFormat;
        var ext = format.Extension();
        string name = p.Path is null ? p.BaseName
            : Path.GetFileNameWithoutExtension(FramesShown(p) ? ProjectExport.GetExportImagePath(p) : ProjectExport.GetPartsImagePath(p));
        var dir = p.Path is { } projectPath ? Path.GetDirectoryName(projectPath) : _settings.LastFolder;
        if (Ui.SaveFile(_owner, UiStrings.Export_SaveCopy.TrimEnd('…'), dir, name + ext, ext, new FileFilter(FormatName(format), ["*" + ext])) is not { } path) return;
        SaveCopyTo(p, Path.GetFullPath(Path.ChangeExtension(path, ext)));
    }

    /// <summary>
    /// 지금 설정이 만드는 시트를 <paramref name="target"/>(이름이 앞부분) 기준 독립 파일로 쓰고 결과 줄을 보인다.
    /// <paramref name="target"/> 자체는 저장 창이 이미 덮어쓸지 물었으므로 함께 만들어지는 다른 파일만 묻는다.
    /// </summary>
    private void SaveCopyTo(SpriteProject p, string target)
    {
        var title = UiStrings.Export_SaveCopy.TrimEnd('…');
        try
        {
            ExportPlan plan;
            using (Scope()) plan = ProjectExport.PlanCopy(p, target);
            var sheet = Sheet;
            var paths = plan.FramePaths.Concat(plan.PartPaths).ToList();
            if (paths.Count == 0)
            {
                Ui.Warn(_owner, UiStrings.Export_CopyNothing, title);
                return;
            }
            var existing = paths.Where(f => File.Exists(f) && !string.Equals(f, target, StringComparison.OrdinalIgnoreCase)).ToList();
            if (existing.Count > 0 && Ui.Ask(_owner, UiStrings.FormatExport_Overwrite(count: existing.Count, first: Path.GetFileName(existing[0])),
                    title, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK) return;
            // 작업 스레드에서 쓰므로 그 안에서 고친 시트를 쓰게 한다
            WorkOverlay.Run(_owner, UiStrings.Busy_Exporting, progress =>
            {
                using var _ = sheet is null ? null : ProjectExport.UseSheet(sheet);
                return ProjectExport.Write(p, plan, progress);
            });
            long bytes = paths.Sum(f => new FileInfo(f).Length);
            var files = paths.Count == 1 ? Path.GetFileName(paths[0]) : UiStrings.FormatExport_CopyFiles(first: Path.GetFileName(paths[0]), more: paths.Count - 1);
            var size = AppTrash.FormatSize(bytes);
            _copyResult.Text = UiStrings.FormatExport_CopySaved(files: files, size: size);
            _copyResult.IsVisible = true;
            _exported(paths, UiStrings.FormatExport_CopyDone(files: files, size: size, folder: Path.GetDirectoryName(paths[0])));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Ui.Error(_owner, UiStrings.FormatExport_WriteFailed(message: ex.Message), UiStrings.Export_Failed);
        }
    }

    /// <summary>목록 줄 이름 뒤에 붙이는 게임 엔진(" + Unity" 등, 없음이면 빈 글자).</summary>
    public static string EngineSuffix(ExportEngine engine) => engine switch
    {
        ExportEngine.Unity => " + Unity",
        ExportEngine.Godot => " + Godot",
        ExportEngine.Json => " + JSON",
        ExportEngine.Tiled => " + Tiled",
        _ => "",
    };

    /// <summary>형식 콤보·저장 창에 쓰는 이미지 형식 이름(PNG·JPG는 설명 포함).</summary>
    public static string FormatName(ExportImageFormat format) => format switch
    {
        ExportImageFormat.Png => UiStrings.S_UnityExportDialog_BuildExportSections_2653689DDE,
        ExportImageFormat.Jpg => UiStrings.S_UnityExportDialog_BuildExportSections_59AD7EA467,
        _ => format.Extension().TrimStart('.').ToUpperInvariant(),
    };

    // ───────────── Import Settings ─────────────

    private Control BuildImportTab()
    {
        var mode = Choice(UiStrings.S_UnityExportDialog_BuildImportTab_803A527AC5, [SpriteMode.Single, SpriteMode.Multiple], ["Single", "Multiple"], p => p.Sprite.Mode, (p, v) => p.Sprite.Mode = v);
        var ppu = Ui.Num(1, 10000, 16, 80).Presets(1, 8, 16, 24, 32, 48, 64, 100, 128, 256).RecentKey("unity.ppu");
        ppu.ValueChanged += (_, _) =>
        {
            float v = (float)ppu.NumValue();
            if (EditSettings("PPU", p => Math.Abs(p.Sprite.PixelsPerUnit - v) > 0.0001f, p => p.Sprite.PixelsPerUnit = v)) _ppuChanged?.Invoke(v);
        };
        _refresh.Add(p => ppu.Value = (decimal)Math.Clamp(p.Sprite.PixelsPerUnit, 1, 10000));
        var mesh = Choice(UiStrings.S_UnityExportDialog_BuildImportTab_A9228F6E80, [true, false], ["Full Rect", "Tight"], p => p.Sprite.FullRectMesh, (p, v) => p.Sprite.FullRectMesh = v);
        var extrudeRow = Field("Extrude Edges", UiStrings.S_UnityExportDialog_BuildImportTab_E5A971BA01,
            IntSlider("Extrude Edges", 0, 32, [0, 1, 2, 3, 4, 6, 8, 16, 32], "px", "unity.extrude", p => p.Sprite.ExtrudeEdges, (p, v) => p.Sprite.ExtrudeEdges = v)).HelpAt("screen-export-unity-import", anchor: "Mesh Type · Extrude Edges");
        _refresh.Add(p => SetEnabled(extrudeRow, !p.Sprite.FullRectMesh));

        // 피벗(Single 모드만): 프리셋 또는 Custom(X/Y). 피벗 도구(K)와 같은 프로젝트 기본 피벗.
        var pivot = Ui.Combo(220, PivotNames);
        var pivotX = Ui.Num(0, 1, 0.5m, 60, 3, 0.05m).Presets(0, 0.25m, 0.5m, 0.75m, 1).RecentKey("unity.pivot");
        var pivotY = Ui.Num(0, 1, 0.5m, 60, 3, 0.05m).Presets(0, 0.25m, 0.5m, 0.75m, 1).RecentKey("unity.pivot");
        var pivotRow = Field("Pivot", UiStrings.S_UnityExportDialog_BuildImportTab_11ED340A24, pivot).HelpAt("screen-export-unity-import", anchor: "Pivot");
        var customRow = Field("Custom Pivot", UiStrings.S_UnityExportDialog_BuildImportTab_FD5172C338, Ui.Row(Ui.Label("X"), pivotX, Ui.Label("Y"), pivotY)).HelpAt("screen-export-unity-import", anchor: "Pivot");
        pivot.SelectionChanged += (_, _) =>
        {
            if (_updating || pivot.SelectedIndex < 0) return;
            var preset = (PivotPreset)pivot.SelectedIndex;
            _customPivot = preset == PivotPreset.Custom;
            if (_customPivot)
            {
                customRow.IsVisible = true;
                return;
            }
            var v = Pivot.FromPreset(preset);
            if (!EditSettings(UiStrings.S_UnityExportDialog_BuildImportTab_9DE48FB914, p => p.Sprite.DefaultPivot != v, p => p.Sprite.DefaultPivot = v)) RefreshAll();
        };
        void ApplyCustomPivot()
        {
            var v = new Pivot((float)pivotX.NumValue(), (float)pivotY.NumValue());
            EditSettings(UiStrings.S_UnityExportDialog_BuildImportTab_9DE48FB914, p => p.Sprite.DefaultPivot != v, p => p.Sprite.DefaultPivot = v);
        }
        pivotX.ValueChanged += (_, _) => ApplyCustomPivot();
        pivotY.ValueChanged += (_, _) => ApplyCustomPivot();
        _refresh.Add(p =>
        {
            var v = p.Sprite.DefaultPivot;
            bool single = p.Sprite.Mode == SpriteMode.Single;
            bool custom = _customPivot || v.Preset == PivotPreset.Custom;
            pivot.SelectedIndex = custom ? (int)PivotPreset.Custom : (int)v.Preset;
            pivotX.Value = (decimal)Math.Clamp(v.X, 0, 1);
            pivotY.Value = (decimal)Math.Clamp(v.Y, 0, 1);
            pivotRow.IsVisible = single;
            customRow.IsVisible = single && custom;
        });

        var alphaTransparencyRow = Field("Alpha Is Transparency", UiStrings.S_UnityExportDialog_BuildImportTab_4E85B1FB7D,
            Toggle("Alpha Is Transparency", p => p.Sprite.AlphaIsTransparency, (p, v) => p.Sprite.AlphaIsTransparency = v));
        _refresh.Add(p => SetEnabled(alphaTransparencyRow, p.Sprite.AlphaSource != SpriteAlphaSource.None));
        // Import Settings의 Advanced 줄은 앞의 "⑪ 고급"(설정 묶음 표)과 이름이 같아 자리 글로는 못 가리키므로 Import Settings 그림으로.
        var advanced = new Expander
        {
            Header = "Advanced",
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 6, 0, 2),
            Content = Ui.Stack(
                Field("sRGB (Color Texture)", UiStrings.S_UnityExportDialog_BuildImportTab_4E7381E325,
                    Toggle("sRGB", p => p.Sprite.SRgb, (p, v) => p.Sprite.SRgb = v)),
                Field("Alpha Source", UiStrings.S_UnityExportDialog_BuildImportTab_5D08A65AE0,
                    Choice("Alpha Source", [SpriteAlphaSource.None, SpriteAlphaSource.InputTextureAlpha, SpriteAlphaSource.FromGrayScale],
                        ["None", "Input Texture Alpha", "From Gray Scale"], p => p.Sprite.AlphaSource, (p, v) => p.Sprite.AlphaSource = v)),
                alphaTransparencyRow,
                Field("Read/Write", UiStrings.S_UnityExportDialog_BuildImportTab_F4B1F5514C,
                    Toggle("Read/Write", p => p.Sprite.Readable, (p, v) => p.Sprite.Readable = v)),
                Field("Generate Mip Maps", UiStrings.S_UnityExportDialog_BuildImportTab_D8CF27C662,
                    Toggle(UiStrings.S_UnityExportDialog_BuildImportTab_8C05EBC81F, p => p.Sprite.GenerateMipMaps, (p, v) => p.Sprite.GenerateMipMaps = v))),
        }.HelpAt("screen-export-unity-import", shot: "screen-export-5");

        // 플랫폼(Default) 설정
        int[] maxSizes = [0, .. SpriteSettings.MaxTextureSizes];
        string[] maxSizeNames = ["Auto (fit)", .. SpriteSettings.MaxTextureSizes.Select(s => s.ToString(CultureInfo.InvariantCulture))];
        var qualityRow = Field("Compressor Quality", UiStrings.S_UnityExportDialog_BuildImportTab_DA56805EBD,
            IntSlider("Compressor Quality", 0, 100, [0, 25, 50, 75, 90, 100], "%", "unity.crunch", p => p.Sprite.CompressionQuality, (p, v) => p.Sprite.CompressionQuality = v));
        _refresh.Add(p => SetEnabled(qualityRow, p.Sprite.CrunchCompression));
        var platform = Ui.Group("Default", Ui.Stack(
            Field("Max Size", UiStrings.S_UnityExportDialog_BuildImportTab_293AA29819,
                Choice("Max Size", maxSizes, maxSizeNames, p => p.Sprite.MaxTextureSize, (p, v) => p.Sprite.MaxTextureSize = v)),
            Field("Resize Algorithm", UiStrings.S_UnityExportDialog_BuildImportTab_BC6EA477A1,
                Choice("Resize Algorithm", [TextureResize.Mitchell, TextureResize.Bilinear], ["Mitchell", "Bilinear"],
                    p => p.Sprite.ResizeAlgorithm, (p, v) => p.Sprite.ResizeAlgorithm = v)),
            Field("Format", UiStrings.S_UnityExportDialog_BuildImportTab_3CC18E00F9,
                Choice("Format", [TextureFormatChoice.Automatic, TextureFormatChoice.RGBA32, TextureFormatChoice.RGB24], ["Automatic", "RGBA 32 bit", "RGB 24 bit"],
                    p => p.Sprite.Format, (p, v) => p.Sprite.Format = v)),
            Field("Compression", UiStrings.S_UnityExportDialog_BuildImportTab_CB8D53E11F,
                Choice("Compression", [TextureCompressionChoice.None, TextureCompressionChoice.LowQuality, TextureCompressionChoice.NormalQuality, TextureCompressionChoice.HighQuality],
                    ["None", "Low Quality", "Normal Quality", "High Quality"], p => p.Sprite.Compression, (p, v) => p.Sprite.Compression = v)),
            Field("Use Crunch Compression", UiStrings.S_UnityExportDialog_BuildImportTab_10E5A1675F,
                Toggle(UiStrings.S_UnityExportDialog_BuildImportTab_14113A283A, p => p.Sprite.CrunchCompression, (p, v) => p.Sprite.CrunchCompression = v)),
            qualityRow)).HelpAt("screen-export-unity-import", anchor: "Default platform");
        platform.Background = Brushes.Transparent;

        var note = Ui.Label(UiStrings.S_UnityExportDialog_BuildImportTab_1D025CB8E9);
        note.Foreground = AppTheme.DimTextBrush;
        note.TextWrapping = TextWrapping.Wrap;

        return Ui.Stack(
            note,
            Field("Texture Type", UiStrings.S_UnityExportDialog_BuildImportTab_7223CFD811, ReadOnlyCombo("Sprite (2D and UI)")),
            Field("Texture Shape", UiStrings.S_UnityExportDialog_BuildImportTab_59FAD55BAB, ReadOnlyCombo("2D")),
            Rule(),
            Field("Sprite Mode", UiStrings.S_UnityExportDialog_BuildImportTab_97B943F75D, mode).HelpAt("screen-export-unity-import", anchor: "Sprite Mode"),
            Field("Pixels Per Unit", UiStrings.S_UnityExportDialog_BuildImportTab_732DC45A45, ppu).HelpAt("screen-export-unity-import", anchor: "Pixels Per Unit"),
            Field("Mesh Type", UiStrings.S_UnityExportDialog_BuildImportTab_A9E5086574, mesh).HelpAt("screen-export-unity-import", anchor: "Mesh Type · Extrude Edges"),
            extrudeRow,
            pivotRow,
            customRow,
            Field("Generate Physics Shape", UiStrings.S_UnityExportDialog_BuildImportTab_B36C666A23,
                Toggle("Physics Shape", p => p.Sprite.GeneratePhysicsShape, (p, v) => p.Sprite.GeneratePhysicsShape = v)).HelpAt("screen-export-unity-import", anchor: "Generate Physics Shape"),
            advanced,
            Rule(),
            Field("Wrap Mode", UiStrings.S_UnityExportDialog_BuildImportTab_E72E67B19F,
                Choice("Wrap Mode", [TextureWrap.Repeat, TextureWrap.Clamp, TextureWrap.Mirror, TextureWrap.MirrorOnce], ["Repeat", "Clamp", "Mirror", "Mirror Once"],
                    p => p.Sprite.WrapMode, (p, v) => p.Sprite.WrapMode = v)).HelpAt("screen-export-unity-import", anchor: "Wrap · Filter · Aniso"),
            Field("Filter Mode", UiStrings.S_UnityExportDialog_BuildImportTab_B2432FCBD9,
                Choice("Filter Mode", [TextureFilter.Point, TextureFilter.Bilinear, TextureFilter.Trilinear], ["Point (no filter)", "Bilinear", "Trilinear"],
                    p => p.Sprite.FilterMode, (p, v) => p.Sprite.FilterMode = v)).HelpAt("screen-export-unity-import", anchor: "Wrap · Filter · Aniso"),
            Field("Aniso Level", UiStrings.S_UnityExportDialog_BuildImportTab_1AD908EBD2,
                IntSlider("Aniso Level", 0, 16, [0, 1, 2, 4, 8, 16], "", "unity.aniso", p => p.Sprite.AnisoLevel, (p, v) => p.Sprite.AnisoLevel = v)).HelpAt("screen-export-unity-import", anchor: "Wrap · Filter · Aniso"),
            platform);
    }

    // ───────────── 내보내기 ─────────────

    /// <summary>
    /// 왼쪽 설정 칸의 묶음 내용: 파일(두 결과 공통 — 저장 시 내보내기·폴더·형식·.meta), 프레임 시트(이름·Single 프레임·경로),
    /// 부위 아틀라스(이름·원래 위치 유지·Sprite Library·경로), 고급(시트별 다르게 + 따로 쓰는 시트 설정).
    /// </summary>
    private (Control Files, Control Frames, Control Parts, Control Advanced) BuildExportSections()
    {
        // ── 파일(두 결과 공통) ──
        var folder = NameText(UiStrings.S_UnityExportDialog_BuildExportSections_526698768E, UiStrings.S_UnityExportDialog_BuildExportSections_28B6043259, 240, p => X(p).Folder, (p, v) => X(p).Folder = v);
        var browse = Ui.Button("…", (_, _) => BrowseFolder(folder), 26).Tip(UiStrings.S_UnityExportDialog_BuildExportSections_987E11A4E7);
        var fileBox = Ui.Stack(
            Setting(UiStrings.S_UnityExportDialog_BuildExportSections_2508675F56, UiStrings.S_UnityExportDialog_BuildExportSections_0E4510EAD7,
                OnOff(UiStrings.S_UnityExportDialog_BuildExportSections_2508675F56, p => X(p).ExportOnSave, (p, v) => X(p).ExportOnSave = v)),
            Setting(UiStrings.S_UnityExportDialog_BuildExportSections_6D98D40F29, UiStrings.S_UnityExportDialog_BuildExportSections_5E17111839, Line(folder, browse)));

        // ── 프레임 시트 ──
        var singleFrame = Ui.Num(1, 9999, 1, 54).RecentKey("export.frame");
        singleFrame.ValueChanged += (_, _) =>
        {
            int v = (int)singleFrame.NumValue() - 1;
            EditSettings(UiStrings.S_UnityExportDialog_BuildExportSections_130FEEBB20, p => X(p).SingleFrameIndex != v, p => X(p).SingleFrameIndex = v);
        };
        var singleRow = Setting(UiStrings.S_UnityExportDialog_BuildExportSections_130FEEBB20, UiStrings.S_UnityExportDialog_BuildExportSections_8F1FF0667F, singleFrame).HelpAt("screen-export-sheet", anchor: "Frame sheet section");
        _refresh.Add(p =>
        {
            singleFrame.Maximum = Math.Max(1, p.Frames.Count);
            singleFrame.Presets(Ui.FrameNumbers(p.Frames.Count));
            singleFrame.Value = Math.Clamp(X(p).SingleFrameIndex + 1, 1, Math.Max(1, p.Frames.Count));
            singleRow.IsVisible = p.Sprite.Mode == SpriteMode.Single;
        });
        var exportPath = PathLabel();
        var framesBox = Ui.Stack(
            Setting(UiStrings.S_UnityExportDialog_BuildExportSections_BE408B1AB8, UiStrings.S_UnityExportDialog_BuildExportSections_BCF7ED2A02,
                NameText(UiStrings.S_UnityExportDialog_BuildExportSections_83949D2A49, UiStrings.S_UnityExportDialog_BuildExportSections_AE9A23DCD2, 220, p => X(p).FileName, (p, v) => X(p).FileName = v)),
            singleRow,
            exportPath);

        // ── 부위 아틀라스 ──
        var keepRow = Setting(UiStrings.S_UnityExportDialog_BuildExportSections_90263CB3CF, UiStrings.S_UnityExportDialog_BuildExportSections_543B1162BD,
            OnOff(UiStrings.S_UnityExportDialog_BuildExportSections_90263CB3CF, p => X(p).KeepImportedRects, (p, v) => X(p).KeepImportedRects = v));
        // Sprite Library 줄·안내·결과 경로 = "Unity Sprite Library" 쪽 그림(① 켜기 · ② 만들어지는 .spriteLib)
        var libraryRow = Setting("Sprite Library", null, Line(
            OnOff("Sprite Library", p => X(p).WriteSpriteLibrary, (p, v) => X(p).WriteSpriteLibrary = v),
            Ui.InfoBadge(UiStrings.S_UnityExportDialog_BuildExportSections_44908E5316 +
                 UiStrings.S_UnityExportDialog_BuildExportSections_87AC546C92 +
                 UiStrings.S_UnityExportDialog_BuildExportSections_EF4A7BEB35 +
                 UiStrings.S_UnityExportDialog_BuildExportSections_9119F759EB +
                 UiStrings.S_UnityExportDialog_BuildExportSections_6C1F44F368 +
                 UiStrings.S_UnityExportDialog_BuildExportSections_8C604F71D0))).HelpAt("parts-sprite-library", shot: "parts-sprite-library");
        var libraryNote = Setting("", null, Note(UiStrings.S_UnityExportDialog_BuildExportSections_B3B5CB7352)).HelpAt("parts-sprite-library", shot: "parts-sprite-library");
        var partsPath = PathLabel();
        var libraryPath = PathLabel().HelpAt("parts-sprite-library", shot: "parts-sprite-library");

        var overrideRow = Setting(UiStrings.S_UnityExportDialog_BuildExportSections_ADA96235D6, null, Line(
            Seg(UiStrings.S_UnityExportDialog_BuildExportSections_ADA96235D6, [false, true], [UiStrings.S_UnityExportDialog_BuildExportSections_F059194EC7, UiStrings.S_UnityExportDialog_BuildExportSections_810DBA0E4E], p => X(p).PartsOverride is not null,
                    (p, v) => X(p).PartsOverride = v ? X(p).Common.Clone() : null)
                .SetTip(0, UiStrings.S_UnityExportDialog_BuildExportSections_7E8861FA23)
                .SetTip(1, UiStrings.S_UnityExportDialog_BuildExportSections_30370BD8DD),
            Ui.InfoBadge(UiStrings.S_UnityExportDialog_BuildExportSections_2816B7AEDB +
                 UiStrings.S_UnityExportDialog_BuildExportSections_56D4255A96)));
        // 파일을 열 때부터 따로 설정이 있었으면(예전 파일을 옮긴 경우 등) 그 까닭과 되돌리는 단추.
        bool overrideAtOpen = false;
        _atOpen.Add(p => overrideAtOpen = X(p).PartsOverride is not null);
        var migrated = Beside(
            Note(UiStrings.S_UnityExportDialog_BuildExportSections_C5222F3E88),
            Ui.Button(UiStrings.S_UnityExportDialog_BuildExportSections_E3C647CE07, (_, _) => EditSettings(UiStrings.S_UnityExportDialog_BuildExportSections_E3C647CE07, p => X(p).PartsOverride is not null, p => X(p).PartsOverride = null))
                .Tip(UiStrings.S_UnityExportDialog_BuildExportSections_D05205E66E));
        var overrideRows = SheetRows(p => X(p).PartsOverride, overrideBlock: true);
        overrideRows.Margin = new Thickness(10, 2, 0, 0);
        _refresh.Add(p =>
        {
            migrated.IsVisible = overrideAtOpen && X(p).PartsOverride is not null;
            overrideRows.IsVisible = X(p).PartsOverride is not null;
        });
        var partsBox = Ui.Stack(
            Setting(UiStrings.S_UnityExportDialog_BuildExportSections_BE408B1AB8, UiStrings.S_UnityExportDialog_BuildExportSections_B18FB8517E,
                NameText(UiStrings.S_UnityExportDialog_BuildExportSections_924DFE7AE7, UiStrings.S_UnityExportDialog_BuildExportSections_8C3B4A4899, 220, p => X(p).PartsFileName, (p, v) => X(p).PartsFileName = v))
                .HelpAt("parts-export", anchor: "If ④ the name is empty"),
            keepRow,
            libraryRow,
            libraryNote,
            partsPath,
            libraryPath);
        var advancedBox = Ui.Stack(overrideRow, migrated, overrideRows);

        _refresh.Add(p =>
        {
            var parts = X(p).Parts;
            keepRow.IsVisible = parts.Layout == SheetLayout.Packed;
            SetEnabled(keepRow, !parts.SplitParts);
            // Sprite Library는 Unity 파일이라 엔진이 Unity일 때만
            bool unity = X(p).Engine == ExportEngine.Unity;
            libraryRow.IsVisible = unity;
            libraryNote.IsVisible = unity && X(p).WriteSpriteLibrary;
            if (p.Path is null)
            {
                exportPath.Text = UiStrings.S_UnityExportDialog_BuildExportSections_DB40109609;
                partsPath.Text = "";
                libraryPath.Text = "";
                return;
            }
            // 셀 내용은 보지 않는다(설정을 바꿀 때마다 불리므로 가볍게) — 그린 것이 없는 부위도 셈.
            var (frames, partPaths) = ProjectExport.GetOutputPaths(p, p.Path, assumePartContent: true);
            exportPath.Text = OutputText(p, frames, UiStrings.S_UnityExportDialog_BuildExportSections_6B06887D1E);
            partsPath.Text = OutputText(p, partPaths, UiStrings.S_UnityExportDialog_BuildExportSections_C0FA3B7B99);
            var libraries = ProjectExport.GetLibraryPaths(p, p.Path, assumePartContent: true);
            libraryPath.IsVisible = unity && X(p).WriteSpriteLibrary;
            libraryPath.Text = libraries.Count == 0 ? UiStrings.S_UnityExportDialog_BuildExportSections_E5B4608A6B
                : $"→ {libraries[0]}" + (libraries.Count > 1 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_BuildExportSections_46BC96CB04,libraries.Count - 1) : "") + " (+ .meta)" +
                  (parts.Skins == SkinSource.Selected ? UiStrings.S_UnityExportDialog_BuildExportSections_DC750ED123 : "");
        });

        return (fileBox, framesBox, partsBox, advancedBox);
    }

    /// <summary>JPG 품질 줄(형식이 JPG일 때만 보임).</summary>
    private WrapPanel JpegQualityLine()
    {
        var jpegQuality = IntNum(UiStrings.S_UnityExportDialog_BuildExportSections_0FBC1AB03F, 1, 100, 54, p => X(p).JpegQuality, (p, v) => X(p).JpegQuality = v)
            .Presets(50, 60, 70, 75, 80, 85, 90, 95, 100).Unit("%").RecentKey("export.jpeg");
        jpegQuality.Tip(UiStrings.S_UnityExportDialog_BuildExportSections_801EC51603);
        var line = Line(Ui.Label(UiStrings.S_UnityExportDialog_BuildExportSections_0FBC1AB03F), jpegQuality, Ui.Label("%"));
        _refresh.Add(p => line.IsVisible = X(p).ImageFormat == ExportImageFormat.Jpg);
        return line;
    }

    /// <summary>
    /// "공통" 묶음 내용: 내보낼 결과 + 두 결과가 같이 쓰는 시트 설정(<see cref="ExportSettings.Common"/>).
    /// 제목 <paramref name="title"/>은 지금 이 설정을 어느 결과가 쓰는지 알려 준다(부위 아틀라스가 따로 설정을 쓰면 프레임 시트만).
    /// </summary>
    private Control BuildCommonBlock(TextBlock title)
    {
        var output = Setting(UiStrings.S_UnityExportDialog_BuildCommonBlock_FE8EEAD4AB, null, OutputChoice()).HelpAt("parts-export", anchor: "turn each on or off in ③ Output");
        _refresh.Add(p =>
        {
            output.IsVisible = HasParts(p) || !X(p).ExportFrames;
            bool parts = PartsShown(p), frames = FramesShown(p), partsCommon = parts && X(p).PartsOverride is null;
            title.Text = frames && partsCommon ? UiStrings.S_UnityExportDialog_BuildCommonBlock_2AD6FF8A7C
                : frames ? (parts ? UiStrings.S_UnityExportDialog_BuildCommonBlock_273B7FFE21 : UiStrings.S_UnityExportDialog_BuildCommonBlock_C139B30E27)
                : partsCommon ? UiStrings.S_UnityExportDialog_BuildCommonBlock_AB2884C1DF
                : UiStrings.S_UnityExportDialog_BuildCommonBlock_D98FB679E2;
        });
        return Ui.Stack(output, SheetRows(p => X(p).Common, overrideBlock: false));
    }

    /// <summary>
    /// 내보낼 결과(프레임 시트 / 부위 아틀라스 / 둘 다). 저장 값은 <see cref="ExportSettings.ExportFrames"/>·<see cref="ExportSettings.ExportParts"/> 두 개
    /// (둘 다 꺼진 예전 설정이면 아무것도 고르지 않은 모양).
    /// </summary>
    private TabStrip OutputChoice() => Seg(UiStrings.S_UnityExportDialog_OutputChoice_AB62772949, [0, 1, 2], [UiStrings.S_UnityExportDialog_OutputChoice_F37E64C73E, UiStrings.S_UnityExportDialog_OutputChoice_93F369B5AE, UiStrings.S_UnityExportDialog_OutputChoice_88366455B1],
            p => X(p).ExportFrames && X(p).ExportParts ? 2 : X(p).ExportParts ? 1 : X(p).ExportFrames ? 0 : -1,
            (p, v) =>
            {
                X(p).ExportFrames = v != 1;
                X(p).ExportParts = v != 0;
            })
        .SetTip(0, UiStrings.S_UnityExportDialog_OutputChoice_C4EC679FE3)
        .SetTip(1, UiStrings.S_UnityExportDialog_OutputChoice_08EC141D30)
        .SetTip(2, UiStrings.S_UnityExportDialog_OutputChoice_593A305BCD);

    /// <summary>부위 레이어가 있는지.</summary>
    private static bool HasParts(SpriteProject p) => p.Layers.Any(l => l.IsPart);

    /// <summary>부위 아틀라스를 만드는지(부위가 있고 켜짐).</summary>
    private bool PartsShown(SpriteProject p) => HasParts(p) && X(p).ExportParts;

    /// <summary>프레임 시트를 보이는지(켜짐, 또는 부위 아틀라스도 만들지 않는 예전 설정).</summary>
    private bool FramesShown(SpriteProject p) => X(p).ExportFrames || !PartsShown(p);

    /// <summary>내보낼 경로 줄(파일이 여러 개면 첫 파일 + 개수), Unity면 .meta도.</summary>
    private static string OutputText(SpriteProject p, IReadOnlyList<string> paths, string none)
    {
        if (paths.Count == 0) return $"→ ({none})";
        var shown = paths.Count == 1
            ? paths[0]
            : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_OutputText_D443DAA729,paths[0],paths.Count - 1,string.Join(", ", paths.Skip(1).Take(3).Select(Path.GetFileName)),(paths.Count > 4 ? ", …" : ""));
        return $"→ {shown}" + (ProjectExport.ShouldWriteMeta(p, paths[0]) ? " (+ .meta)" : "");
    }

    private void BrowseFolder(TextBox box)
    {
        if (_ctx.Project is not { } p) return;
        string? initial = null;
        if (p.Path is { } projectPath)
        {
            var baseDir = Path.GetDirectoryName(projectPath)!;
            initial = X(p).Folder is { } f ? Path.GetFullPath(Path.Combine(baseDir, f)) : baseDir;
            if (!Directory.Exists(initial)) initial = baseDir;
        }
        if (Ui.PickFolder(_owner, UiStrings.S_UnityExportDialog_BrowseFolder_7E04D74D15, initial) is not { } folder) return;
        if (p.Path is { } path)
        {
            var rel = Path.GetRelativePath(Path.GetDirectoryName(path)!, folder);
            if (!rel.StartsWith("..", StringComparison.Ordinal) || rel.Count(c => c == Path.DirectorySeparatorChar) < 3) folder = rel;
        }
        box.Text = folder == "." ? "" : folder;
        var v = NullIfEmpty(box.Text);
        EditSettings(UiStrings.S_UnityExportDialog_BrowseFolder_4ED7A7A3C1, pr => X(pr).Folder != v, pr => X(pr).Folder = v);
    }

    // ───────────── 설정 칸 만들기(바꾸면 실행취소 단위 편집, 프로젝트가 바뀌면 다시 읽음) ─────────────

    /// <summary>설정을 바꾸는 실행취소 단위 편집. 값이 같거나 화면 갱신 중이면 하지 않는다.</summary>
    private bool EditSettings(string label, Func<SpriteProject, bool> differs, Action<SpriteProject> apply)
    {
        if (_updating || _ctx.Project is not { } p || !differs(p)) return false;
        _ctx.Structural(() => p.Edit(label, ProjectChange.Settings, () => apply(p)));
        return true;
    }

    // ───────────── 시트 설정 칸(공통 / 부위 아틀라스 따로) ─────────────

    /// <summary>
    /// 시트 설정 칸 한 벌: 스킨(+ 스킨 고르기 창)·스킨 담기·배치·정렬·줄바꿈·칸 수·최대 가로·넣는 순서·따로 파일·칸 이름·간격·잘라내기·2의 거듭제곱.
    /// <paramref name="options"/>가 편집할 설정(공통 = <see cref="ExportSettings.Common"/>, 따로 = <see cref="ExportSettings.PartsOverride"/> — null이면 칸을 숨기므로 공통 값으로 채워 둠).
    /// <paramref name="overrideBlock"/>이면 레이어 아틀라스만 쓰는 설정(스킨 프리셋 없음, 실행취소 이름에 "레이어 아틀라스").
    /// 한쪽 결과에만 의미 있는 칸(부위마다 따로 파일, 정렬의 부위 기준)은 그 결과가 이 설정을 쓸 때만 보인다.
    /// </summary>
    private StackPanel SheetRows(Func<SpriteProject, SheetOptions?> options, bool overrideBlock)
    {
        SheetOptions O(SpriteProject p) => options(p) ?? X(p).Common;
        bool PartsUse(SpriteProject p) => overrideBlock || (PartsShown(p) && X(p).PartsOverride is null);
        bool FramesUse(SpriteProject p) => !overrideBlock && FramesShown(p);
        string u = overrideBlock ? UiStrings.S_UnityExportDialog_SheetRows_6930EA0067 : "";

        // ── 스킨 ──
        var skins = Seg(u + UiStrings.S_UnityExportDialog_SheetRows_CC3A3FCB2F, [SkinSource.Current, SkinSource.Selected], [UiStrings.S_UnityExportDialog_SheetRows_1543B3F118, UiStrings.S_UnityExportDialog_SheetRows_BB56BA3E03], p => O(p).Skins, (p, v) => O(p).Skins = v)
            .SetTip(0, UiStrings.S_UnityExportDialog_SheetRows_20795363BC)
            .SetTip(1, overrideBlock
                ? UiStrings.S_UnityExportDialog_SheetRows_F2F5553CF3
                : UiStrings.S_UnityExportDialog_SheetRows_7899007C04);
        var pick = Ui.Button(UiStrings.S_UnityExportDialog_SheetRows_464CB34F8D, (_, _) => PickSkins(options, overrideBlock)).HelpAt("parts-skin-export", anchor: "Choose skins dialog");
        pick.Tip(UiStrings.S_UnityExportDialog_SheetRows_6FEB1E8831);
        // 스킨 줄 = "스킨 내보내기" 그림(① 지금 스킨 · ② 고른 스킨 · ③ 스킨 고르기), 스킨 담기 = 고른 스킨 표 줄(④ 한 이미지 · ⑤ 따로 파일)
        var skinRow = Setting(UiStrings.S_UnityExportDialog_SheetRows_4EAC72F29F, UiStrings.S_UnityExportDialog_SheetRows_2ADE7F7827, Line(skins, pick)).HelpAt("parts-skin-export", shot: "parts-skin-export");
        var skinLabel = RowLabel(skinRow);
        _refresh.Add(p =>
        {
            var o = O(p);
            bool anySkin = p.Layers.Any(l => l.Skins.Count > 1 && (!overrideBlock || l.IsPart)) || (!overrideBlock && p.SkinPresets.Count > 0) || o.Skins != SkinSource.Current;
            int excluded = p.Layers.Count(o.ExcludedLayers.Contains);
            skins.IsVisible = anySkin;
            skinLabel.Text = anySkin ? UiStrings.S_UnityExportDialog_SheetRows_4EAC72F29F : UiStrings.S_UnityExportDialog_SheetRows_ED3CFCD2B9;
            pick.Content = (anySkin ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_SheetRows_4125CFA2B0,SkinPickerWindow.SelectedCount(p, o, partsOnly: overrideBlock)) : UiStrings.S_UnityExportDialog_SheetRows_5CB8E8AD24)
                           + (excluded > 0 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_SheetRows_B57003BD68,excluded) : "");
            skinRow.IsVisible = anySkin || p.Layers.Count > 1 || excluded > 0;
        });
        var splitSkins = Setting(UiStrings.S_UnityExportDialog_SheetRows_F65F934352, UiStrings.S_UnityExportDialog_SheetRows_EF7328D2A3,
            Seg(u + UiStrings.S_UnityExportDialog_SheetRows_960330D064, [false, true], [UiStrings.S_UnityExportDialog_SheetRows_FDB5482E0D, UiStrings.S_UnityExportDialog_SheetRows_2F498E0DBD], p => O(p).SplitSkins, (p, v) => O(p).SplitSkins = v)
                .SetTip(0, UiStrings.S_UnityExportDialog_SheetRows_633C0A1A7E)
                .SetTip(1, UiStrings.S_UnityExportDialog_SheetRows_C243699911)).HelpAt("parts-skin-export", anchor: "Selected skins");
        _refresh.Add(p => splitSkins.IsVisible = O(p).Skins == SkinSource.Selected);

        // ── 배치 ──
        var layout = Setting(UiStrings.S_UnityExportDialog_SheetRows_9F7B4168D5, null,
            Seg(u + UiStrings.S_UnityExportDialog_SheetRows_7595356F17, [SheetLayout.Grid, SheetLayout.Packed], [UiStrings.S_UnityExportDialog_SheetRows_FAA35616D9, UiStrings.S_UnityExportDialog_SheetRows_51579C6814], p => O(p).Layout, (p, v) => O(p).Layout = v)
                .SetTip(0, UiStrings.S_UnityExportDialog_SheetRows_D5A4FBD978)
                .SetTip(1, UiStrings.S_UnityExportDialog_SheetRows_45F33B13CA)).HelpAt("screen-export-sheet", anchor: "Layout");
        var order = OrderRow(O, PartsUse, u).HelpAt("screen-export-sheet", anchor: "Sort order");
        var gridMode = Seg(u + UiStrings.S_UnityExportDialog_SheetRows_C060144CBD, [SheetGrid.Auto, SheetGrid.Columns, SheetGrid.Rows], [UiStrings.S_UnityExportDialog_SheetRows_B4F569F8B2, UiStrings.S_UnityExportDialog_SheetRows_265CCB0B30, UiStrings.S_UnityExportDialog_SheetRows_E451F865FA], p => O(p).Grid, (p, v) => O(p).Grid = v)
            .SetTip(0, UiStrings.S_UnityExportDialog_SheetRows_5D0E463631)
            .SetTip(1, UiStrings.S_UnityExportDialog_SheetRows_4D7C715814)
            .SetTip(2, UiStrings.S_UnityExportDialog_SheetRows_7C6D9F2388);
        var gridCount = IntNum(u + UiStrings.S_UnityExportDialog_SheetRows_C060144CBD, 1, SheetOptions.MaxGridCount, 60, p => O(p).GridCount, (p, v) => O(p).GridCount = v)
            .Presets(1, 2, 3, 4, 5, 6, 8, 10, 12, 16).Unit(UiStrings.S_UnityExportDialog_SheetRows_1EF56C7D67).RecentKey("export.grid.count");
        var gridRow = Setting(UiStrings.S_UnityExportDialog_SheetRows_C060144CBD, UiStrings.S_UnityExportDialog_SheetRows_C46F34C2EF, Line(gridMode, gridCount)).HelpAt("screen-export-sheet", anchor: "Cell count");
        var maxWidthRow = Setting(UiStrings.S_UnityExportDialog_SheetRows_D0C0CFBF0A, UiStrings.S_UnityExportDialog_SheetRows_DF2E272C7F,
            Line(IntNum(u + UiStrings.S_UnityExportDialog_SheetRows_D0C0CFBF0A, 0, PixelImage.MaxSize, 64, p => O(p).MaxWidth, (p, v) => O(p).MaxWidth = v)
                .Presets([0, 128, 256, 512, 1024, 2048, 4096], [], v => v == 0 ? UiStrings.S_UnityExportDialog_SheetRows_E7664692A5 : $"{v:0} px").RecentKey("export.maxwidth"), Ui.Label(UiStrings.S_UnityExportDialog_SheetRows_779AC4B31C))).HelpAt("screen-export-sheet", anchor: "Max width and packing order");
        var packOrder = Setting(UiStrings.S_UnityExportDialog_SheetRows_EDAD9AFF8D, null,
            Seg(u + UiStrings.S_UnityExportDialog_SheetRows_EDAD9AFF8D, [AtlasPackOrder.KeepOrder, AtlasPackOrder.LargestFirst], [UiStrings.S_UnityExportDialog_SheetRows_83CAF1B991, UiStrings.S_UnityExportDialog_SheetRows_E287743C3B], p => O(p).PackOrder, (p, v) => O(p).PackOrder = v)
                .SetTip(0, UiStrings.S_UnityExportDialog_SheetRows_47D5F16C63)
                .SetTip(1, UiStrings.S_UnityExportDialog_SheetRows_2B1F42EE49)).HelpAt("screen-export-sheet", anchor: "Max width and packing order");
        _refresh.Add(p =>
        {
            var o = O(p);
            bool grid = o.Layout == SheetLayout.Grid;
            order.IsVisible = grid || o.PackOrder == AtlasPackOrder.KeepOrder;
            gridRow.IsVisible = grid;
            gridCount.IsVisible = o.Grid != SheetGrid.Auto;
            maxWidthRow.IsVisible = !grid;
            packOrder.IsVisible = !grid;
        });

        // ── 따로 파일(태그·부위 — 스킨은 위 "스킨 담기") ──
        var tagsSplit = Line(Ui.Label(UiStrings.S_UnityExportDialog_SheetRows_6FF563E16C), OnOff(u + UiStrings.S_UnityExportDialog_SheetRows_B9C89F5570, p => O(p).SplitTags, (p, v) => O(p).SplitTags = v))
            .Tip(UiStrings.S_UnityExportDialog_SheetRows_39B41ACDA5);
        tagsSplit.Margin = new Thickness(0, 0, 12, 0);
        var partsSplit = Line(Ui.Label(UiStrings.S_UnityExportDialog_SheetRows_2FD0706089), OnOff(u + UiStrings.S_UnityExportDialog_SheetRows_D02E3A264C, p => O(p).SplitParts, (p, v) => O(p).SplitParts = v))
            .Tip(UiStrings.S_UnityExportDialog_SheetRows_87AFE7E2DF);
        var split = Setting(UiStrings.S_UnityExportDialog_SheetRows_2F498E0DBD, UiStrings.S_UnityExportDialog_SheetRows_62FC29D723,
            Line(tagsSplit, partsSplit)).HelpAt("screen-export-sheet", anchor: "Separate files");
        _refresh.Add(p => partsSplit.IsVisible = PartsUse(p));

        // ── 칸 이름 ──
        var naming = Setting(UiStrings.S_UnityExportDialog_SheetRows_76CF081665, UiStrings.S_UnityExportDialog_SheetRows_92FFEFEAFD,
            Seg(u + UiStrings.S_UnityExportDialog_SheetRows_67ADFFC0B2, [SpriteNaming.FrameNumber, SpriteNaming.ByTag], [UiStrings.S_UnityExportDialog_SheetRows_B9859A455B, UiStrings.S_UnityExportDialog_SheetRows_28A0B72DEC], p => O(p).Naming, (p, v) => O(p).Naming = v)
                .SetTip(0, UiStrings.S_UnityExportDialog_SheetRows_6080E49509)
                .SetTip(1, UiStrings.S_UnityExportDialog_SheetRows_30EC589AAC)).HelpAt("files-cell-names", anchor: "Naming rules");
        var namingWarning = Warning(UiStrings.S_UnityExportDialog_SheetRows_0A17492980 +
                                    UiStrings.S_UnityExportDialog_SheetRows_AD38083975).HelpAt("files-cell-names", anchor: "Cell names in Unity");
        SpriteNaming? namingAtOpen = null;
        _atOpen.Add(p => namingAtOpen = O(p).Naming);
        _refresh.Add(p => namingWarning.IsVisible = namingAtOpen is { } n && O(p).Naming != n);

        var spacing = Setting(UiStrings.S_UnityExportDialog_SheetRows_B3349939E8, UiStrings.S_UnityExportDialog_SheetRows_D967A479A6,
            Line(IntNum(u + UiStrings.S_UnityExportDialog_SheetRows_E0A76444ED, 0, 64, 54, p => O(p).Spacing, (p, v) => O(p).Spacing = v)
                .Presets(0, 1, 2, 3, 4, 8, 16).Unit("px").RecentKey("export.spacing"), Ui.Label("px"))).HelpAt("screen-export-sheet", anchor: "Spacing between cells");
        var trim = Setting(UiStrings.S_UnityExportDialog_SheetRows_0032A9731C, UiStrings.S_UnityExportDialog_SheetRows_07C4949BB7,
            OnOff(u + UiStrings.S_UnityExportDialog_SheetRows_0032A9731C, p => O(p).Trim, (p, v) => O(p).Trim = v)).HelpAt("screen-export-sheet", anchor: "Trim borders");
        var pot = Setting(UiStrings.S_UnityExportDialog_SheetRows_8BCD5F0C5E, UiStrings.S_UnityExportDialog_SheetRows_B34DD4CFD6,
            OnOff(u + UiStrings.S_UnityExportDialog_SheetRows_8BCD5F0C5E, p => O(p).PowerOfTwo, (p, v) => O(p).PowerOfTwo = v)).HelpAt("screen-export-sheet", anchor: "Power of two");
        // Single 모드 프레임 시트도 키우므로 배치 설정 묶음 밖에 둔다.
        var scale = Setting(UiStrings.ExportSheet_Scale, UiStrings.ExportSheet_ScaleTip,
            Line(IntNum(u + UiStrings.ExportSheet_Scale, 1, SheetOptions.MaxScale, 54, p => O(p).Scale, (p, v) => O(p).Scale = v)
                .Presets(1, 2, 3, 4, 6, 8).Unit("×").RecentKey("export.scale"), Ui.Label("×"))).HelpAt("screen-export-sheet", anchor: "Scale");

        // 프레임 시트만 이 설정을 쓰는데 Single 모드면 배치 설정은 쓰이지 않는다(프레임 하나를 캔버스 크기 그대로).
        var layoutRows = Ui.Stack(layout, order, gridRow, maxWidthRow, packOrder, split, naming, namingWarning, spacing, trim, pot);
        layoutRows.Margin = new Thickness(0);
        var singleNote = Note(UiStrings.S_UnityExportDialog_SheetRows_E25EA4BF34);
        _refresh.Add(p =>
        {
            bool applies = PartsUse(p) || (FramesUse(p) && p.Sprite.Mode == SpriteMode.Multiple);
            SetEnabled(layoutRows, applies);
            singleNote.IsVisible = !applies && FramesUse(p);
        });
        var rows = Ui.Stack(skinRow, splitSkins, singleNote, layoutRows, scale);
        rows.Margin = new Thickness(0);
        return rows;
    }

    /// <summary>스킨 고르기 창을 열고, 확인하면 고른 것을 한 번에 반영(실행취소 1단계).</summary>
    private void PickSkins(Func<SpriteProject, SheetOptions?> options, bool overrideBlock)
    {
        if (_ctx.Project is not { } p || options(p) is not { } o) return;
        var picker = new SkinPickerWindow(p, o, partsOnly: overrideBlock, _ctx.CurrentFrame);
        if (picker.ShowDialog(_owner) != DialogResult.OK) return;
        EditSettings(overrideBlock ? UiStrings.S_UnityExportDialog_PickSkins_4F2869B2C4 : UiStrings.S_UnityExportDialog_PickSkins_3F9745EFAF,
            pr => options(pr) is { } x && picker.Differs(x), pr => picker.ApplyTo(options(pr)!));
    }

    /// <summary>
    /// 정렬 줄: 기준 세로 목록(<see cref="SortOrderList"/> — 끌어 놓기·▲▼·Alt+↑/↓, 태그 끔/켬, 줄 사이 "여기서 새 줄"로 줄바꿈 단위).
    /// 바꿀 때마다 실행취소 1단계. 그 설정을 프레임 시트만 쓰면 부위 기준은 흐리게, 자동 배치면 줄바꿈 칸을 숨긴다.
    /// </summary>
    private Grid OrderRow(Func<SpriteProject, SheetOptions> o, Func<SpriteProject, bool> partsUse, string u)
    {
        var list = new SortOrderList();
        list.Changed += (label, order) => EditSettings(u + label, p => o(p).Order != order, p => o(p).Order = order);
        _refresh.Add(p => list.Show(o(p).Order, partsUse(p), o(p).Layout == SheetLayout.Grid));
        return Setting(UiStrings.S_UnityExportDialog_OrderRow_4741236FF2, UiStrings.S_UnityExportDialog_OrderRow_7C550C3038 +
                               UiStrings.S_UnityExportDialog_OrderRow_BE3BD0187B +
                               UiStrings.S_UnityExportDialog_OrderRow_8372486881, list);
    }

    /// <summary>작은 선택(2~4개) 단추 묶음(<see cref="Choice"/>의 <see cref="TabStripKind.Segmented"/> 꼴). 값이 목록에 없으면 아무것도 고르지 않은 모양.</summary>
    private TabStrip Seg<T>(string undo, T[] values, string[] labels, Func<SpriteProject, T> get, Action<SpriteProject, T> set)
    {
        var s = new TabStrip(TabStripKind.Segmented, labels);
        s.SelectionChanged += (_, _) =>
        {
            if (s.SelectedIndex < 0) return;
            var v = values[s.SelectedIndex];
            EditSettings(undo, p => !EqualityComparer<T>.Default.Equals(get(p), v), p => set(p, v));
        };
        _refresh.Add(p => s.SelectedIndex = Array.IndexOf(values, get(p)));
        return s;
    }

    /// <summary>끔 / 켬.</summary>
    private TabStrip OnOff(string undo, Func<SpriteProject, bool> get, Action<SpriteProject, bool> set)
        => Seg(undo, [false, true], [UiStrings.S_UnityExportDialog_OnOff_10E314E54F, UiStrings.S_UnityExportDialog_OnOff_9809816CE8], get, set);

    /// <summary>값 목록 중 하나를 고르는 콤보.</summary>
    private ComboBox Choice<T>(string undo, T[] values, string[] labels, Func<SpriteProject, T> get, Action<SpriteProject, T> set, int width = 220)
    {
        var c = Ui.Combo(width, labels);
        c.SelectionChanged += (_, _) =>
        {
            if (c.SelectedIndex < 0) return;
            var v = values[c.SelectedIndex];
            EditSettings(undo, p => !EqualityComparer<T>.Default.Equals(get(p), v), p => set(p, v));
        };
        _refresh.Add(p => c.SelectedIndex = Array.IndexOf(values, get(p)));
        return c;
    }

    /// <summary>켜고 끄는 체크 상자(<paramref name="text"/>가 비면 왼쪽 이름표만 씀).</summary>
    /// <summary>게임 엔진 고르기 한 줄: 라디오(고르면 실행취소 1단계), 고른 동안만 그 아래 옵션(<paramref name="options"/>, 들여 씀).</summary>
    private Control EngineChoice(ExportEngine engine, string text, string tip, Control? options)
    {
        var radio = new RadioButton { Content = text, GroupName = "engine" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this), Margin = new Thickness(0, 1) }.Tip(tip);
        radio.IsCheckedChanged += (_, _) =>
        {
            if (radio.On()) EditSettings(UiStrings.Export_Engine, p => X(p).Engine != engine, p => X(p).Engine = engine);
        };
        _refresh.Add(p => radio.IsChecked = X(p).Engine == engine);
        if (options is null) return radio;
        options.Margin = new Thickness(22, 0, 0, 2);
        _refresh.Add(p => options.IsVisible = X(p).Engine == engine);
        return new StackPanel { Children = { radio, options } };
    }

    private CheckBox Toggle(string undo, Func<SpriteProject, bool> get, Action<SpriteProject, bool> set, string text = "")
    {
        var c = Ui.Check(text);
        c.IsCheckedChanged += (_, _) => { bool v = c.On(); EditSettings(undo, p => get(p) != v, p => set(p, v)); };
        _refresh.Add(p => c.IsChecked = get(p));
        return c;
    }

    private NumericUpDown IntNum(string undo, int min, int max, int width, Func<SpriteProject, int> get, Action<SpriteProject, int> set)
    {
        var n = Ui.Num(min, max, min, width);
        n.ValueChanged += (_, _) => { int v = (int)n.NumValue(); EditSettings(undo, p => get(p) != v, p => set(p, v)); };
        _refresh.Add(p => n.Value = Math.Clamp(get(p), min, max));
        return n;
    }

    /// <summary>
    /// Unity처럼 슬라이더 + 숫자 칸. 끄는 동안에는 숫자만 따라가고 놓을 때 한 번 반영한다(실행취소 1단계).
    /// </summary>
    private Control IntSlider(string undo, int min, int max, decimal[] presets, string unit, string recentKey, Func<SpriteProject, int> get, Action<SpriteProject, int> set)
    {
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = 1,
            LargeChange = Math.Max(1, (max - min) / 8),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(3, 0),
        };
        var num = Ui.Num(min, max, min, 40).Presets(presets).Unit(unit).RecentKey(recentKey);
        bool syncing = false, pressed = false;
        void Commit(int v) => EditSettings(undo, p => get(p) != v, p => set(p, v));
        num.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            int v = (int)num.NumValue();
            syncing = true;
            slider.Value = v;
            syncing = false;
            Commit(v);
        };
        slider.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            int v = (int)Math.Round(slider.Value);
            syncing = true;
            num.Value = v;
            syncing = false;
            if (!pressed) Commit(v);
        };
        void Release()
        {
            if (!pressed) return;
            pressed = false;
            Commit((int)Math.Round(slider.Value));
        }
        slider.AddHandler(InputElement.PointerPressedEvent, (_, _) => pressed = true, RoutingStrategies.Tunnel, handledEventsToo: true);
        slider.AddHandler(InputElement.PointerReleasedEvent, (_, _) => Release(), RoutingStrategies.Bubble, handledEventsToo: true);
        slider.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => Release(), RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);
        _refresh.Add(p =>
        {
            int v = Math.Clamp(get(p), min, max);
            syncing = true;
            slider.Value = v;
            num.Value = v;
            syncing = false;
        });
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(num, 1);
        g.Children.Add(slider);
        g.Children.Add(num);
        return g;
    }

    /// <summary>이름·폴더 칸: 포커스를 잃을 때(또는 창을 닫을 때) 반영, 비우면 기본값(null).</summary>
    private TextBox NameText(string undo, string watermark, int width, Func<SpriteProject, string?> get, Action<SpriteProject, string?> set)
    {
        var t = Ui.Text("", width);
        t.Watermark = watermark;
        void Commit() { var v = NullIfEmpty(t.Text); EditSettings(undo, p => get(p) != v, p => set(p, v)); }
        t.LostFocus += (_, _) => Commit();
        t.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Commit();
            e.Handled = true;
        };
        _commitTexts.Add(Commit);
        _refresh.Add(p => { if (!t.IsFocused) t.Text = get(p) ?? ""; });
        return t;
    }

    /// <summary>
    /// 왼쪽 이름표(고정 너비 <paramref name="labelWidth"/>, 길면 줄바꿈) + 오른쪽 편집 칸 한 줄(표처럼). <paramref name="tip"/>은 이름표·편집 칸 도움말.
    /// 기본 너비는 Import Settings(Unity 항목 이름) — 시트 설정 묶음은 <see cref="Setting"/>.
    /// </summary>
    private static Grid Field(string label, string? tip, Control editor, int labelWidth = LabelWidth)
    {
        // 투명 배경: 이름표와 편집 칸 사이 빈 곳도 그 줄로 눌린다(대상 도움말 F1이 줄 전체를 고름).
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions($"{labelWidth},*"), Margin = new Thickness(0, 1), Background = Brushes.Transparent };
        var l = Ui.Label(label);
        l.TextWrapping = TextWrapping.Wrap;
        editor.VerticalAlignment = VerticalAlignment.Center;
        if (editor is not Grid) editor.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumn(editor, 1);
        g.Children.Add(l);
        g.Children.Add(editor);
        if (tip is not null)
        {
            l.Tip(tip);
            editor.Tip(tip);
        }
        return g;
    }

    /// <summary>시트 설정 묶음의 한 줄(이름표 너비 <see cref="SettingLabelWidth"/>).</summary>
    private static Grid Setting(string label, string? tip, Control editor) => Field(label, tip, editor, SettingLabelWidth);

    /// <summary><see cref="Field"/> 줄의 이름표.</summary>
    private static TextBlock RowLabel(Grid row) => (TextBlock)row.Children[0];

    /// <summary>바꿀 수 없는 값(Unity에서는 드롭다운).</summary>
    private static ComboBox ReadOnlyCombo(string value)
    {
        var c = Ui.Combo(220, value);
        c.IsEnabled = false;
        return c;
    }

    private static Border Rule() => new() { Height = 1, Background = AppTheme.BorderBrush, Margin = new Thickness(0, 6) };

    /// <summary>쓰지 않는 줄은 흐리게(이름표까지).</summary>
    private static void SetEnabled(Control row, bool on)
    {
        row.IsEnabled = on;
        row.Opacity = on ? 1 : 0.5;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static TextBlock PathLabel()
    {
        var t = Ui.Label("");
        t.Foreground = AppTheme.DimTextBrush;
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    /// <summary>편집 칸 여러 개를 한 줄에(좁으면 다음 줄로 넘김).</summary>
    private static WrapPanel Line(params Control[] controls)
    {
        var w = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var c in controls)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            w.Children.Add(c);
        }
        return w;
    }

    /// <summary>줄바꿈되는 글(왼쪽, 남은 너비) + 오른쪽에 붙는 단추·정보박스.</summary>
    private static Grid Beside(Control main, params Control[] right)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*" + string.Concat(right.Select(_ => ",Auto"))) };
        g.Children.Add(main);
        for (int i = 0; i < right.Length; i++)
        {
            right[i].VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right[i], i + 1);
            g.Children.Add(right[i]);
        }
        return g;
    }

    /// <summary>흐린 안내 글(줄바꿈).</summary>
    private static TextBlock Note(string text)
    {
        var t = Ui.Label(text);
        t.Foreground = AppTheme.DimTextBrush;
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    /// <summary>경고 글(줄바꿈).</summary>
    private static TextBlock Warning(string text)
    {
        var t = Note(text);
        t.Foreground = AppTheme.WarningBrush;
        return t;
    }

    /// <summary>묶음 제목(바꿀 수 있는 글).</summary>
    private static TextBlock SectionTitle(string text = "")
    {
        var t = new TextBlock { Text = text, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 0, 2) };
        return t;
    }

    /// <summary>
    /// 접을 수 있는 설정 묶음(제목 줄 + 내용). 처음 상태(<paramref name="expandedByDefault"/>)와 다르게 접거나 편 묶음은
    /// <see cref="AppSettings.ExportCollapsed"/>에 <paramref name="id"/>로 기억한다.
    /// </summary>
    private Expander Section(string id, TextBlock title, Control content, bool expandedByDefault = true)
    {
        content.Margin = new Thickness(0, 2, 0, 0);
        var e = new Expander
        {
            Header = title,
            Content = content,
            IsExpanded = expandedByDefault != _settings.ExportCollapsed.Contains(id),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(2, 3, 2, 3),
        };
        e.PropertyChanged += (_, change) =>
        {
            if (change.Property != Expander.IsExpandedProperty) return;
            _settings.ExportCollapsed.Remove(id);
            if (e.IsExpanded != expandedByDefault) _settings.ExportCollapsed.Add(id);
        };
        return e;
    }

    // ───────────── 프로젝트 → 화면 ─────────────

    private void RefreshAll()
    {
        _updating = true;
        try
        {
            // 프로젝트가 없으면 칸만 끈다(프리셋 단추의 "관리"는 프로젝트 없이도 쓴다).
            _settingsColumn.IsEnabled = _formatOptions.IsEnabled = _ctx.HasProject;
            if (_ctx.Project is not { } p) return;
            using var scope = Scope();
            foreach (var refresh in _refresh) refresh(p);
            _framesSection.Panel.IsVisible = FramesShown(p);
            _partsSection.Panel.IsVisible = PartsShown(p);
        }
        finally
        {
            _updating = false;
        }
        Refreshed?.Invoke();
    }

    // ───────────── 시트 미리보기 ─────────────

    /// <summary>오른쪽 미리보기의 한 부분(① 프레임 시트 / ② 부위 아틀라스): 제목, 안내 줄, 결과 파일마다 이름 + 시트 + 칸 목록.</summary>
    private sealed class PreviewSection(string number, TextBlock title, StackPanel files, Control panel)
    {
        /// <summary>제목 앞 번호("① ").</summary>
        public string Number { get; } = number;
        public TextBlock Title { get; } = title;
        public StackPanel Files { get; } = files;
        public Control Panel { get; } = panel;
        /// <summary>지금 보이는 파일별 시트(강조 표시용).</summary>
        public List<SheetPreview> Sheets { get; } = new();

        public void Clear()
        {
            foreach (var s in Sheets) s.SetSheet(null);
            Sheets.Clear();
            Files.Children.Clear();
        }
    }

    /// <summary>제목 + <paramref name="extra"/>(안내 줄, 없으면 null) + 결과 파일들이 들어갈 자리.</summary>
    private static PreviewSection BuildSection(string number, Control? extra)
    {
        var title = Ui.Label("", bold: true);
        title.TextWrapping = TextWrapping.Wrap;
        title.Margin = new Thickness(3, 8, 3, 2);
        var files = new StackPanel { Spacing = 2 };
        var panel = Ui.Stack(title);
        if (extra is not null) panel.Children.Add(extra);
        panel.Children.Add(files);
        return new PreviewSection(number, title, files, panel);
    }

    /// <summary>
    /// 파일마다 이름(프레임 시트 스킨 항목이면 그 항목도) + 칸 너비에 맞춘 시트 미리보기 + 칸 목록(고르면 <paramref name="select"/>)을 쌓는다.
    /// </summary>
    private static void FillSection(PreviewSection section, IReadOnlyList<SheetFile> files, string ext, bool showNames, string numberHeader, Action<SheetEntry> select)
    {
        section.Clear();
        bool many = files.Count > 1;
        foreach (var file in files)
        {
            var name = Ui.Label(file.Name + ext + (file.Variant is { IsCurrent: false } v ? $" — {v.Label}" : ""), bold: true);
            name.TextWrapping = TextWrapping.Wrap;
            name.Margin = new Thickness(3, 8, 3, 0);
            section.Files.Children.Add(name);
            var sheet = new SheetPreview { Margin = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Stretch };
            sheet.SetSheet(file.Sheet, showNames);
            section.Files.Children.Add(sheet);
            section.Sheets.Add(sheet);
            var header = EntryRow(UiStrings.S_UnityExportDialog_FillSection_A33ACD4239, numberHeader, UiStrings.S_UnityExportDialog_FillSection_9F6AD2B46B);
            foreach (var t in header.Children.OfType<TextBlock>()) t.Foreground = AppTheme.DimTextBrush;
            header.Margin = new Thickness(6, 3, 6, 0);
            var entries = new ListBox
            {
                Height = many ? 140 : 200,
                Background = AppTheme.InputBrush,
                Foreground = AppTheme.TextBrush,
                BorderThickness = new Thickness(0),
                SelectionMode = SelectionMode.Single,
                Margin = new Thickness(3, 0, 3, 3),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            entries.SelectionChanged += (_, _) =>
            {
                if (entries.SelectedItem is ListBoxItem { Tag: SheetEntry e })
                {
                    sheet.Highlight = e.Rect;
                    select(e);
                }
            };
            FillEntries(entries, file.Sheet);
            section.Files.Children.Add(header);
            section.Files.Children.Add(entries);
        }
    }

    /// <summary>제목에 쓸 결과 파일 이름(여러 개면 개수 + 앞의 몇 개).</summary>
    private static string FileNames(IReadOnlyList<SheetFile> files, string ext)
        => files.Count == 1
            ? files[0].Name + ext
            : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_FileNames_83F9DDF23F,files.Count) + string.Join(", ", files.Take(4).Select(f => f.Name + ext)) + (files.Count > 4 ? ", …" : "");

    /// <summary>레이어 아틀라스 칸 → 그 레이어·프레임을 현재로(다른 스킨 칸이면 그 레이어의 지금 스킨도 그 스킨으로).</summary>
    private void SelectPartEntry(SheetEntry e)
    {
        if (_ctx.Project is not { } p) return;
        int layer = PartLayerOf(p, e);
        if (layer >= 0 && p.Layers[layer] is var part && (e.Skin ?? part.BaseSkin) is { } skin) _ctx.SetActiveSkin(part, skin);
        if (layer >= 0) _ctx.SetCurrent(layer, e.FrameIndex);
        else _ctx.SetCurrentFrame(e.FrameIndex);
    }

    /// <summary>레이어 아틀라스 칸의 레이어 번호(없으면 -1).</summary>
    private static int PartLayerOf(SpriteProject p, SheetEntry e) => e.Part is { } part ? p.IndexOf(part) : -1;

    /// <summary>칸이 그 레이어의 지금 스킨 것인지(첫 스킨 칸은 <see cref="SheetEntry.Skin"/>이 null).</summary>
    private static bool IsActiveSkinEntry(SheetEntry e)
        => e.Part is not { } part || ReferenceEquals(e.Skin ?? part.BaseSkin, part.ActiveSkin);

    /// <summary>칸 목록의 한 줄(이름 · 번호 60 · 위치 130).</summary>
    private static Grid EntryRow(string name, string number, string rect)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,60,130") };
        string[] texts = [name, number, rect];
        for (int i = 0; i < 3; i++)
        {
            var t = new TextBlock { Text = texts[i], TextTrimming = TextTrimming.CharacterEllipsis, Foreground = AppTheme.TextBrush, FontSize = AppTheme.SmallFontSize };
            Grid.SetColumn(t, i);
            g.Children.Add(t);
        }
        return g;
    }

    /// <summary>미리보기가 보이면 잠시 뒤 다시 만들고, 아니면 다시 보일 때 만든다.</summary>
    private void ScheduleRebuild()
    {
        _previewDirty = true;
        if (!_attached || !_previewShown) return;
        _rebuild.Restart();
    }

    /// <summary>만들어질 시트(파일 이름 줄 + 파일마다 시트·칸 목록)를 지금 설정으로 다시 만든다.</summary>
    private void RebuildPreview()
    {
        _rebuild.Cancel();
        _previewDirty = false;
        if (_ctx.Project is not { } p)
        {
            ClearPreviews();
            return;
        }
        using var scope = Scope();
        var baseName = p.Path is null ? p.BaseName : Path.GetFileNameWithoutExtension(ProjectExport.GetExportImagePath(p));
        // 제목: 결과 파일 이름 + 저장할 때 실제로 내보내는지.
        string ext = X(p).ImageFormat.Extension();
        string Off(bool on) => !X(p).ExportOnSave ? UiStrings.S_UnityExportDialog_RebuildPreview_B223C99C7E : on ? "" : UiStrings.S_UnityExportDialog_RebuildPreview_27C575FC02;
        // 최종 결과만 보인다: 고른 결과(프레임 시트 / 부위 아틀라스 / 둘 다)의 미리보기. 둘 다 꺼져 있으면 프레임 시트(꺼짐 표시).
        bool showParts = PartsShown(p), showFrames = FramesShown(p);
        _framesSection.Panel.IsVisible = showFrames;
        _partsSection.Panel.IsVisible = showParts;
        if (showFrames)
        {
            var frameFiles = ProjectExport.BuildFrameSheets(p, baseName);
            _indexedImages.AddRange(frameFiles.Select(f => f.Sheet.Image));
            string splitNote = !X(p).Frames.SplitTags || frameFiles.Count > 1 ? ""
                : p.Sprite.Mode == SpriteMode.Single ? UiStrings.S_UnityExportDialog_RebuildPreview_B622FBC7F1 : p.Tags.Count == 0 ? UiStrings.S_UnityExportDialog_RebuildPreview_DEE196AED0 : "";
            _framesSection.Title.Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_RebuildPreview_9735FBD681,_framesSection.Number,FileNames(frameFiles, ext),splitNote,Off(X(p).ExportFrames));
            FillSection(_framesSection, frameFiles, ext, showNames: false, UiStrings.S_UnityExportDialog_RebuildPreview_49980BDB2F, e => _ctx.SetCurrentFrame(e.FrameIndex));
        }
        else _framesSection.Clear();
        if (showParts)
        {
            var partsName = p.Path is null ? X(p).PartsFileName ?? baseName + "_parts" : Path.GetFileNameWithoutExtension(ProjectExport.GetPartsImagePath(p));
            var partFiles = ProjectExport.BuildPartsSheets(p, partsName);
            _indexedImages.AddRange(partFiles.Select(f => f.Sheet.Image));
            _partsSection.Title.Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_RebuildPreview_FFABCA970A,_partsSection.Number,FileNames(partFiles, ext),Off(X(p).ExportParts));
            FillSection(_partsSection, partFiles, ext, showNames: true, UiStrings.S_UnityExportDialog_RebuildPreview_84CC456F81, SelectPartEntry);
        }
        else _partsSection.Clear();
        SyncIndexedNote(p);
        HighlightCurrent();
    }

    private void ClearPreviews()
    {
        _framesSection.Clear();
        _partsSection.Clear();
    }

    private static void FillEntries(ListBox list, SheetResult sheet)
    {
        list.Items.Clear();
        foreach (var e in sheet.Entries)
            list.Items.Add(new ListBoxItem
            {
                Content = EntryRow(e.Name, (e.FrameIndex + 1).ToString(CultureInfo.InvariantCulture), $"{e.Rect.X},{e.Rect.Y} {e.Rect.Width}×{e.Rect.Height}"),
                Tag = e,
                Padding = new Thickness(3, 1),
                MinHeight = 0,
            });
    }

    /// <summary>미리보기에서 현재 프레임 칸(부위 아틀라스는 현재 부위·프레임 칸)을 강조한다(파일마다).</summary>
    private void HighlightCurrent()
    {
        int frame = _ctx.CurrentFrame;
        foreach (var preview in _framesSection.Sheets)
        {
            // 스킨 항목이 한 이미지에 여럿이면 지금 보이는 스킨 항목 칸
            var entries = preview.Sheet?.Entries.Where(e => e.FrameIndex == frame).ToList() ?? [];
            preview.Highlight = (entries.FirstOrDefault(IsShownVariant) ?? entries.FirstOrDefault())?.Rect;
        }
        if (_ctx.Project is not { } p) return;
        int layer = _ctx.CurrentLayer;
        foreach (var preview in _partsSection.Sheets)
        {
            // 지금 스킨 칸
            var entries = _ctx.CurrentPart is null ? [] : preview.Sheet?.Entries.Where(e => e.FrameIndex == frame && PartLayerOf(p, e) == layer).ToList() ?? [];
            preview.Highlight = entries.FirstOrDefault(IsActiveSkinEntry)?.Rect;
        }
    }

    /// <summary>프레임 시트 칸이 지금 보이는 스킨의 것인지(지금 스킨 항목, 또는 그 레이어가 지금 그 스킨인 항목).</summary>
    private static bool IsShownVariant(SheetEntry e)
        => e.Variant is not { } v || v.IsCurrent || (v.Layer is { } l && ReferenceEquals(l.ActiveSkin, v.Skin));

    /// <summary>만들어질 시트와 칸 테두리(부위 아틀라스면 칸 이름도)를 보여 준다. 높이는 받은 너비에 시트 비율을 맞춘다(최소 120, 최대 720).</summary>
    private sealed class SheetPreview : Control
    {
        private static readonly IImmutableSolidColorBrush LabelBack = new ImmutableSolidColorBrush(Color.FromArgb(170, 0, 0, 0));
        private static readonly ImmutablePen CellPen = new(CellPenColor, 1);
        private static readonly ImmutablePen HighlightPen = AppTheme.Pen(AppTheme.AccentColor, 2);
        private WriteableBitmap? _bmp;
        private SheetResult? _sheet;
        private Rectangle? _highlight;
        private bool _showNames;

        public SheetResult? Sheet => _sheet;

        public Rectangle? Highlight { get => _highlight; set { _highlight = value; InvalidateVisual(); } }

        public void SetSheet(SheetResult? sheet, bool showNames = false)
        {
            _bmp?.Dispose();
            _sheet = sheet;
            _showNames = showNames;
            _bmp = sheet is null ? null : ImageUtil.ToBitmap(sheet.Image);
            _highlight = null;
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
        {
            double w = double.IsFinite(availableSize.Width) ? availableSize.Width : 400;
            if (_bmp is null) return new Avalonia.Size(w, 120);
            int bw = Math.Max(1, _bmp.PixelSize.Width), bh = Math.Max(1, _bmp.PixelSize.Height);
            return new Avalonia.Size(w, Math.Clamp(Math.Max(0, w - 8) * bh / bw + 28, 120, 720));
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.InputBrush, bounds);
            if (_bmp is null || _sheet is null) return;
            int bw = _bmp.PixelSize.Width, bh = _bmp.PixelSize.Height;
            var area = new Rect(4, 14, Math.Max(0, bounds.Width - 8), Math.Max(0, bounds.Height - 28));
            var dest = ImageUtil.DrawFitted(g, _bmp, new Rectangle(0, 0, bw, bh), area, checker: true);
            double scale = dest.Width / bw;
            double small = AppTheme.SmallFontSize;
            foreach (var entry in _sheet.Entries)
            {
                var r = entry.Rect;
                bool hl = entry.Rect == _highlight;
                var sr = new Rect(dest.X + r.X * scale, dest.Y + r.Y * scale, r.Width * scale, r.Height * scale);
                g.DrawRectangle(null, hl ? HighlightPen : CellPen, new Rect(Math.Floor(sr.X) + 0.5, Math.Floor(sr.Y) + 0.5, Math.Max(0, Math.Floor(sr.Width)), Math.Max(0, Math.Floor(sr.Height))));
                if (!_showNames) continue;
                var size = AppTheme.MeasureText(entry.Name, small);
                var lr = new Rect(Math.Floor(sr.X) + 1, Math.Floor(sr.Y) + 1, Math.Min(Math.Ceiling(size.Width), Math.Max(12, Math.Floor(sr.Width) - 2)), Math.Ceiling(size.Height));
                g.FillRectangle(LabelBack, lr);
                AppTheme.DrawTextIn(g, entry.Name, lr, hl ? AppTheme.AccentBrush : Brushes.White, small);
            }
            AppTheme.DrawTextIn(g, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_UnityExportDialog_Render_16815EEA0C,bw,bh,_sheet.Entries.Count), new Rect(2, bounds.Height - 14, Math.Max(1, bounds.Width - 4), 14), AppTheme.DimTextBrush, small);
        }
    }

    /// <summary>
    /// 색 바꾸기용 내보내기 정보박스의 예시: 16×13 초록 슬라임 원본 → 내보낸 흰색 명암(<see cref="Chickxel.Core.Edit.TintBase"/>) → 엔진에서 빨강·파랑을 곱한 모습
    /// (엔진처럼 선형광에서 곱함). 픽셀은 3배 최근접으로 키운다.
    /// </summary>
    private static Control TintBaseExample()
    {
        const int w = 16, h = 13;
        var original = new PixelImage(w, h);
        bool Inside(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return false;
            double dx = (x + 0.5 - w / 2.0) / (w / 2.0), dy = (y + 0.5 - 8.5) / (y < 8.5 ? 8.0 : 4.6);
            return dx * dx + dy * dy <= 1;
        }
        Color32 outline = new(28, 66, 34), shade = new(52, 120, 48), mid = new(86, 176, 66), light = new(150, 222, 104), shine = new(236, 252, 220);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Inside(x, y)) continue;
                bool edge = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);
                // 왼쪽 위가 밝고 오른쪽 아래가 어두운 둥근 몸
                double t = (x - 4.0) / w + (y - 3.0) / h;
                original.Set(x, y, edge ? outline : t < 0.25 ? light : t < 0.8 ? mid : shade);
            }
        original.Set(4, 4, shine);
        original.Set(5, 4, shine);
        original.Set(4, 5, shine);
        foreach (var (ex, ey) in new[] { (5, 7), (5, 8), (10, 7), (10, 8) }) original.Set(ex, ey, outline);

        var white = original.Clone();
        Chickxel.Core.Edit.TintBase.Apply(white);
        static byte Srgb(double linear) => (byte)Math.Clamp((int)Math.Round(255 * (linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055)), 0, 255);
        static byte Mul(byte g, byte t) => Srgb(Chickxel.Core.Pixelate.OkLab.ToLinear(g) * Chickxel.Core.Pixelate.OkLab.ToLinear(t));
        PixelImage Tinted(Color32 tint)
        {
            var img = white.Clone();
            for (int i = 0; i < img.Pixels.Length; i++)
                if (img.Pixels[i] is { A: > 0 } c) img.Pixels[i] = new Color32(Mul(c.R, tint.R), Mul(c.G, tint.G), Mul(c.B, tint.B), c.A);
            return img;
        }
        Control Card(PixelImage image, string caption)
        {
            var picture = new Image { Source = ImageUtil.ToBitmap(image), Width = w * 3, Height = h * 3, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapInterpolationMode(picture, BitmapInterpolationMode.None);
            return new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    picture,
                    new TextBlock { Text = caption, FontSize = AppTheme.SmallFontSize, HorizontalAlignment = HorizontalAlignment.Center },
                },
            };
        }
        Control Arrow() => new IconView(VectorIcon.ArrowRight, AppTheme.DimTextBrush) { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, h * 1.5 - 7, 0, 0) };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                Card(original, UiStrings.Export_TintBaseExample_Original),
                Arrow(),
                Card(white, UiStrings.Export_TintBaseExample_Exported),
                Arrow(),
                Card(Tinted(new Color32(232, 72, 72)), UiStrings.Export_TintBaseExample_Red),
                Card(Tinted(new Color32(80, 140, 245)), UiStrings.Export_TintBaseExample_Blue),
            },
        };
    }
}
