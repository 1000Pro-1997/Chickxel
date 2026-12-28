using System.Text.Json;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 환경 설정: 일반(화면 언어·번역 CSV 내보내기/언어 추가, 실행취소 횟수, 실행취소 기록 남기기·보관 기간·용량, 자동 저장, 앱 휴지통 보관 기간·용량, 업데이트 자동 확인, 설정 초기화) + 단축키(명령마다 바꾸기·추가·없음·기본값, 모두 기본값, JSON 내보내기·불러오기)
/// + AI(상태 창 열기) + AI 참고 자료(폴더 위치·열기, 기본 예시 보이기) + 프리셋(지운 기본 프리셋 되돌리기 — 자동 최적화·그라데이션) + 영상(ffmpeg 위치 — 영상·AVIF·HEIC 열기)
/// + 성능(큰 배열 다시 쓰기·남은 메모리 돌려주기, 동시 계산 작업 수, 디스크 캐시 — <see cref="RenderTuning"/>).
/// 외부 AI 연결은 AI 메뉴의 따로 창(<see cref="Ai.ExternalAiDialog"/>)에 있다.
/// 단축키는 키 또는 마우스 4·5번 단추(+ 수정자)이고, 서로 겹치지 않게 한다(이미 쓰는 키를 지정하면 그 명령에서 빼도 되는지 묻는다).
/// </summary>
public sealed class PreferencesDialog : DialogBase
{
    private readonly ComboBox _language;
    private IReadOnlyList<UiLanguageInfo> _languages = [];
    private readonly TextBlock _languageStatus;
    private readonly NumericUpDown _undo;
    private readonly CheckBox _historyOn;
    private readonly NumericUpDown _historyDays, _historyMb;
    private readonly TrashPolicyEditor _trash;
    private readonly CheckBox _autoSave;
    private readonly NumericUpDown _autoSaveDelay;
    private readonly CheckBox _recoveryOn;
    private readonly NumericUpDown _recoveryDays;
    private readonly CheckBox _updateCheck;
    private readonly CheckBox _discord, _usageStats;
    private readonly CheckBox _notify, _notifyWhenActive;
    private readonly ComboBox _notifySound;
    /// <summary>소리 칸의 차례(<see cref="ComboBox"/> 항목 순서) — 맨 앞은 소리 없음.</summary>
    private static readonly string[] NotifySoundIds = [NotificationSounds.None, .. NotificationSounds.Ids];
    private readonly IReadOnlyList<ShortcutCommand> _commands;
    private readonly Dictionary<string, List<KeyChord>> _keys;
    private readonly TextBox _search;
    private readonly StackPanel _rows = new() { Spacing = 1 };
    private readonly TextBlock _status;
    private readonly TextBox _refsFolderBox;
    private readonly CheckBox _refsExamples;
    /// <summary>고른 참고 자료 폴더(null = 기본 폴더).</summary>
    private string? _refsFolder;
    private readonly TextBox _ffmpegBox;
    private readonly CheckBox _releaseMemory, _workersAuto, _diskCache;
    private readonly CheckBox _recordTimelapse = Ui.Check(UiStrings.Timelapse_PrefsRecord, true);
    private readonly NumericUpDown _workers, _diskMb;
    /// <summary>키를 기다리는 명령과 방식(true = 바꾸기, false = 추가). 없으면 null.</summary>
    private (string Id, bool Replace)? _capture;

    /// <param name="keys">명령 Id → 지금 단축키.</param>
    /// <param name="history">남긴 실행취소 기록(지금 용량 표시·모두 지우기).</param>
    /// <param name="language">지금 화면 언어 코드.</param>
    public PreferencesDialog(string language, int undoSteps, bool historyEnabled, UndoHistoryPolicy historyPolicy, UndoHistoryKeeper history,
        bool autoSave, int autoSaveDelay, bool recoverySave, int recoveryKeepDays, TrashPolicy trashPolicy, bool updateCheck, bool discordPresence, bool usageStats,
        IReadOnlyList<ShortcutCommand> commands, IReadOnlyDictionary<string, List<KeyChord>> keys,
        string? referencesFolder, bool showReferenceExamples, string? ffmpegPath, Action<Window> showAiStatus,
        bool notify, string notifySound, bool notifyWhenActive)
        : base(UiStrings.S_PreferencesDialog_PreferencesDialog_0B1C3F663F)
    {
        // 대상 도움말(F1): 창 = "환경 설정", 탭 머리글 = 그 탭을 설명하는 표 줄·소제목, 탭 안의 묶음 = 그 설정을 자세히 설명하는 쪽
        // (언어 = 화면 언어 바꾸기·새 언어 만들기, 실행취소 기록, 자동 저장, 앱 휴지통, 업데이트, 단축키 = 단축키 바꾸기, AI 참고 자료, 영상 = ffmpeg 그림).
        const string page = "files-settings";
        this.HelpAt(page);
        _commands = commands;
        _keys = commands.ToDictionary(c => c.Id, c => keys.TryGetValue(c.Id, out var k) ? k.ToList() : c.Defaults.ToList());
        _language = Ui.Combo(220);
        FillLanguages(language);
        _languageStatus = Ui.Label("");
        _languageStatus.Foreground = AppTheme.DimTextBrush;
        _languageStatus.TextWrapping = TextWrapping.Wrap;
        var languageNote = Ui.Label(UiStrings.Language_Note);
        languageNote.Foreground = AppTheme.DimTextBrush;
        languageNote.TextWrapping = TextWrapping.Wrap;
        languageNote.MaxWidth = 640;
        languageNote.HorizontalAlignment = HorizontalAlignment.Left;

        _undo = Ui.Num(1, UndoStack.MaxCapacity, Math.Clamp(undoSteps, 1, UndoStack.MaxCapacity), 90)
            .Presets(50, 100, 200, 500, 1000, 2000, 5000, 10000).Unit(UiStrings.S_PreferencesDialog_PreferencesDialog_B8D956911B).RecentKey("undo.steps");
        _trash = new TrashPolicyEditor(trashPolicy);
        _historyOn = Ui.Check(UiStrings.S_PreferencesDialog_PreferencesDialog_3AC3D9A229, historyEnabled);
        _historyDays = Ui.Num(0, 3650, Math.Clamp(historyPolicy.Days, 0, 3650), 70)
            .Presets(0, 1, 3, 7, 14, 30, 60, 90, 180, 365).Unit(UiStrings.S_PreferencesDialog_PreferencesDialog_9D2E2327DF).RecentKey("history.days");
        _historyMb = Ui.Num(10, 100_000, Math.Clamp(historyPolicy.MaxMegabytes, 10, 100_000), 80)
            .Presets(50, 100, 200, 500, 1000, 2000, 5000, 10000).Unit("MB").RecentKey("history.mb");
        void SyncHistory() => _historyDays.IsEnabled = _historyMb.IsEnabled = _historyOn.On();
        _historyOn.IsCheckedChanged += (_, _) => SyncHistory();
        SyncHistory();
        var historyUsage = Ui.Label(history.DescribeUsage());
        historyUsage.Foreground = AppTheme.DimTextBrush;
        var historyClear = Ui.Button(UiStrings.S_PreferencesDialog_PreferencesDialog_A127858673, (_, _) =>
        {
            if (Ui.Ask(this, UiStrings.S_PreferencesDialog_PreferencesDialog_10A5B7FEA9, UiStrings.S_PreferencesDialog_PreferencesDialog_02113E25F5,
                    MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return;
            history.Clear();
            historyUsage.Text = history.DescribeUsage();
        });
        var historyNote = Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_BF42374CBC);
        Wrap(historyNote, ColumnText);
        historyNote.Foreground = AppTheme.DimTextBrush;
        _autoSave = Ui.Check(UiStrings.S_PreferencesDialog_PreferencesDialog_D3AF99B338, autoSave);
        _autoSaveDelay = Ui.Num(AppSettings.MinAutoSaveDelay, AppSettings.MaxAutoSaveDelay,
                Math.Clamp(autoSaveDelay, AppSettings.MinAutoSaveDelay, AppSettings.MaxAutoSaveDelay), 70)
            .Presets(1, 2, 3, 5, 10, 15, 30, 60, 120, 300, 600).Unit(UiStrings.S_PreferencesDialog_PreferencesDialog_681608AF43).RecentKey("autosave.delay");
        _autoSaveDelay.IsEnabled = autoSave;
        _autoSave.IsCheckedChanged += (_, _) => _autoSaveDelay.IsEnabled = _autoSave.On();
        var autoSaveNote = Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_0D594ECE55);
        Wrap(autoSaveNote, ColumnText);
        autoSaveNote.Foreground = AppTheme.DimTextBrush;
        _updateCheck = Ui.Check(UiStrings.S_PreferencesDialog_PreferencesDialog_20E707DCCA, updateCheck);
        var updateNote = Ui.Label(AppInfo.IsDevBuild
            ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_PreferencesDialog_4B32B49831,AppInfo.VersionText)
            : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_PreferencesDialog_80B1F80264,AppInfo.VersionText));
        Wrap(updateNote, ColumnText);
        updateNote.Foreground = AppTheme.DimTextBrush;
        _discord = Ui.Check(UiStrings.Prefs_Discord_Show, discordPresence);
        _usageStats = Ui.Check(UiStrings.Prefs_Usage_Send, usageStats);
        const string languagePage = "language-change", makePage = "language-make";
        // 묶음 상자: 위는 언어, 아래 왼쪽은 편집 기록(실행취소·기록), 오른쪽은 저장(자동 저장·복구 저장·휴지통)과 앱(업데이트·Discord·초기화).
        var languageGroup = Ui.Group(UiStrings.Language_Title, Ui.Stack(
            Ui.Row(Ui.Label(UiStrings.Language_Label), _language).HelpAt(languagePage, anchor: "Choose from the"),
            Ui.Row(
                Ui.Button(UiStrings.Language_Export, (_, _) => ExportLanguages()).HelpAt(makePage, anchor: "Save a CSV file with"),
                Ui.Button(UiStrings.Language_Import, (_, _) => ImportLanguages()).HelpAt(makePage, anchor: "Choose the file with"),
                Ui.Button(UiStrings.Language_OpenFolder, (_, _) =>
                {
                    Directory.CreateDirectory(UiLanguage.Folder);
                    Platform.OpenFolder(UiLanguage.Folder);
                }).HelpAt(page, anchor: "Languages/")),
            languageNote.HelpAt(languagePage, anchor: "Restarting to apply"),
            _languageStatus.HelpAt(makePage, anchor: "The number of strings added"))).HelpAt(languagePage, anchor: "Choosing a language");
        var undoGroup = Ui.Group(UiStrings.Language_UndoTitle, Ui.Stack(
            Ui.Row(Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_1F7416F7D9), _undo, Wrap(Ui.Label(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_PreferencesDialog_20DF2ED64F,UndoStack.DefaultCapacity,UndoStack.MaxCapacity)), 260))
                .HelpAt(page, anchor: "Undo steps"),
            Wrap(Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_D87D2E02E0), ColumnText).HelpAt(page, anchor: "Undo steps"))).HelpAt(page, anchor: "Undo steps");
        var historyGroup = Ui.Group(UiStrings.S_PreferencesDialog_PreferencesDialog_02113E25F5, Ui.Stack(
            _historyOn.HelpAt("files-history", shot: "files-history"),
            Ui.Row(Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_566552BAB9), _historyDays, Wrap(Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_8FA707928D), 250))
                .Tip(UiStrings.S_PreferencesDialog_PreferencesDialog_F8AA857BED).HelpAt("files-history", shot: "files-history"),
            Ui.Row(Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_AFE766F9E0), _historyMb, Wrap(Ui.Label(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_PreferencesDialog_F7A34332AC,UndoHistoryPolicy.DefaultMaxMegabytes)), 250))
                .HelpAt("files-history", shot: "files-history"),
            Ui.Row(historyUsage, historyClear).HelpAt("files-history", shot: "files-history"),
            historyNote.HelpAt("files-history", anchor: "When history is discarded"))).HelpAt("files-history", shot: "files-history");
        var autoSaveGroup = Ui.Group(UiStrings.S_PreferencesDialog_PreferencesDialog_06B0DD01B8, Ui.Stack(
            Ui.Row(_autoSave, _autoSaveDelay,
                Wrap(Ui.Label(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_PreferencesDialog_19CDB23584,AppSettings.DefaultAutoSaveDelay,AppSettings.MinAutoSaveDelay,AppSettings.MaxAutoSaveDelay)), 200))
                .HelpAt("files-autosave", anchor: "Turning it on/off and the wait time"),
            autoSaveNote.HelpAt("files-autosave", anchor: "When it saves and when it doesn't"))).HelpAt("files-autosave", anchor: "Turning it on/off and the wait time");
        // 복구 저장: 켜고 끄기(긴 설명은 정보박스) + 되살리지 않은 사본의 보관 기간(0 = 제한 없음).
        _recoveryOn = Ui.Check(UiStrings.Recovery_Prefs_Enable, recoverySave);
        _recoveryDays = Ui.Num(0, AppSettings.MaxRecoveryKeepDays, Math.Clamp(recoveryKeepDays, 0, AppSettings.MaxRecoveryKeepDays), 70)
            .ZeroIsUnlimited(0, 1, 3, 7, 14, 30, 90, 365).RecentKey("recovery.days");
        _recoveryDays.IsEnabled = recoverySave;
        _recoveryOn.IsCheckedChanged += (_, _) => _recoveryDays.IsEnabled = _recoveryOn.On();
        var recoveryGroup = Ui.Group(UiStrings.Recovery_Prefs_Title, Ui.Stack(
            Ui.Row(_recoveryOn, Ui.InfoBadge(UiStrings.Recovery_Prefs_Info)),
            Ui.Row(Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_566552BAB9), _recoveryDays,
                Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_9D2E2327DF))));
        var trashGroup = Ui.Group(UiStrings.S_PreferencesDialog_PreferencesDialog_B57D05987F,
            _trash.HelpAt("screen-file-browser-trash", anchor: "Retention policy")).HelpAt("screen-file-browser-trash", anchor: "Retention policy");
        var updateGroup = Ui.Group(UiStrings.S_PreferencesDialog_PreferencesDialog_B4D135E19E, Ui.Stack(
            _updateCheck.HelpAt("start-update", anchor: "Clear this checkbox"),
            updateNote.HelpAt("start-update", anchor: "Clear this checkbox"))).HelpAt("start-update", anchor: "Clear this checkbox");
        var discordGroup = Ui.Group(UiStrings.Prefs_Discord_Title,
            Ui.Row(_discord, Ui.InfoBadge(UiStrings.Prefs_Discord_Info)).HelpAt(page)).HelpAt(page);
        var resetGroup = Ui.Group(UiStrings.Prefs_ResetSettings_Title,
            Ui.Row(Ui.Button(VectorIcon.Undo2, UiStrings.Prefs_ResetSettings_Button, (_, _) => RequestReset()),
                Ui.InfoBadge(UiStrings.Prefs_ResetSettings_Info)).HelpAt(page, anchor: "Reset settings")).HelpAt(page, anchor: "Reset settings");
        var usageGroup = Ui.Group(UiStrings.Prefs_Usage_Title, Ui.Row(_usageStats, Ui.InfoBadge(UiStrings.Prefs_Usage_Info)).HelpAt(page)).HelpAt(page);
        var timelapseGroup = Ui.Group(UiStrings.Timelapse_Title, Ui.Row(_recordTimelapse, Ui.InfoBadge(UiStrings.FormatTimelapse_PrefsInfo(
            shots: Chickxel.Core.Model.TimelapseRecorder.MaxShots.ToString("N0", System.Globalization.CultureInfo.CurrentCulture),
            megabytes: Chickxel.Core.Model.TimelapseRecorder.MaxBytes >> 20))));
        // 오른쪽 칸이 왼쪽보다 길어지지 않게 타임랩스 묶음은 왼쪽 칸에 둔다(창이 화면 높이를 넘지 않게)
        var leftColumn = Ui.Stack(undoGroup, historyGroup, timelapseGroup, discordGroup, resetGroup);
        var rightColumn = Ui.Stack(autoSaveGroup, recoveryGroup, trashGroup, updateGroup, usageGroup);
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto") };
        Grid.SetColumn(rightColumn, 1);
        columns.Children.Add(leftColumn);
        columns.Children.Add(rightColumn);
        var general = Ui.Stack(languageGroup, columns);

        const string keysPage = "shortcuts-customize";
        _search = new TextBox { Watermark = UiStrings.S_PreferencesDialog_PreferencesDialog_3384322E72, Width = 260, Margin = new Thickness(2) }.HelpAt(keysPage, anchor: "Search by command");
        _search.TextChanged += (_, _) => RebuildRows();
        _status = Ui.Label("");
        _status.Foreground = AppTheme.DimTextBrush;
        var shortcuts = new DockPanel { LastChildFill = true };
        var top = Ui.Row(_search, Ui.Label(UiStrings.S_PreferencesDialog_PreferencesDialog_DAAB44E61A));
        DockPanel.SetDock(top, Dock.Top);
        var bottom = Ui.Stack(
            Ui.Row(
                Ui.Button(UiStrings.S_PreferencesDialog_PreferencesDialog_CAB27CF286, (_, _) => ResetAll()).HelpAt(keysPage, anchor: "Search by command"),
                Ui.Button(UiStrings.S_PreferencesDialog_PreferencesDialog_CC8999072A, (_, _) => Export()).HelpAt(keysPage, anchor: "Export (JSON)"),
                Ui.Button(UiStrings.S_PreferencesDialog_PreferencesDialog_1B59D72F85, (_, _) => Import()).HelpAt(keysPage, anchor: "Export (JSON)")),
            _status);
        DockPanel.SetDock(bottom, Dock.Bottom);
        shortcuts.Children.Add(top);
        shortcuts.Children.Add(bottom);
        // 명령 줄(다시 만들어짐)은 감싼 스크롤이 받는다: 줄마다 바꾸기·추가·없음·기본값 항목.
        shortcuts.Children.Add(new ScrollViewer { Content = _rows, Height = 420, Width = 720, Background = AppTheme.InputBrush }.HelpAt(keysPage, anchor: "For each row choose"));

        // AI 참고 자료
        _refsFolder = string.IsNullOrWhiteSpace(referencesFolder) ? null : referencesFolder;
        _refsFolderBox = new TextBox { IsReadOnly = true, Width = 460, Margin = new Thickness(2) };
        void SyncFolder() => _refsFolderBox.Text = _refsFolder ?? AppReferences.DefaultFolder;
        SyncFolder();
        _refsExamples = Ui.Check(UiStrings.Refs_Prefs_ShowExamples, showReferenceExamples);
        var refsNote = Ui.Label(UiStrings.Refs_Prefs_Note);
        refsNote.Foreground = AppTheme.DimTextBrush;
        refsNote.TextWrapping = TextWrapping.Wrap;
        refsNote.MaxWidth = 640;
        refsNote.HorizontalAlignment = HorizontalAlignment.Left;
        var references = Ui.Stack(Ui.Group(UiStrings.Refs_Prefs_Folder, Ui.Stack(
            _refsFolderBox.HelpAt("ai-references", anchor: "Folder (⑭)"),
            Ui.Row(
                Ui.Button(UiStrings.Refs_Prefs_ChangeFolder, (_, _) =>
                {
                    if (Ui.PickFolder(this, UiStrings.Refs_Prefs_ChangeFolder, _refsFolder ?? AppReferences.DefaultFolder) is not { } picked) return;
                    _refsFolder = string.Equals(Path.GetFullPath(picked), Path.GetFullPath(AppReferences.DefaultFolder), StringComparison.OrdinalIgnoreCase) ? null : picked;
                    SyncFolder();
                }),
                Ui.Button(UiStrings.Refs_Prefs_DefaultFolder, (_, _) =>
                {
                    _refsFolder = null;
                    SyncFolder();
                }),
                Ui.Button(VectorIcon.FolderOpen, UiStrings.Refs_OpenFolder, (_, _) =>
                {
                    var dir = _refsFolder ?? AppReferences.DefaultFolder;
                    try
                    {
                        Directory.CreateDirectory(dir);
                        Platform.OpenFolder(dir);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Ui.Error(this, ex.Message);
                    }
                })),
            _refsExamples.HelpAt("ai-references", anchor: "Built-in references (marked"),
            refsNote)).HelpAt("ai-references", anchor: "Folder (⑭)")).HelpAt("ai-references", anchor: "Preferences: in Edit");

        // 영상(ffmpeg)
        _ffmpegBox = new TextBox { Text = ffmpegPath ?? "", Watermark = UiStrings.Ffmpeg_Prefs_Auto, Width = 460, Margin = new Thickness(2) };
        var ffmpegStatus = Ui.Label("");
        ffmpegStatus.TextWrapping = TextWrapping.Wrap;
        ffmpegStatus.MaxWidth = 640;
        ffmpegStatus.HorizontalAlignment = HorizontalAlignment.Left;
        void SyncFfmpeg()
        {
            var custom = FfmpegPath;
            var found = FfmpegTool.Locate(custom);
            bool customMissing = custom is not null && !string.Equals(found, custom, StringComparison.OrdinalIgnoreCase);
            ffmpegStatus.Text = found is null ? UiStrings.Ffmpeg_Prefs_NotFound
                : customMissing ? UiStrings.FormatFfmpeg_Prefs_CustomMissing(path: found)
                : UiStrings.FormatFfmpeg_Prefs_Found(path: found);
            ffmpegStatus.Foreground = found is null || customMissing ? AppTheme.WarningBrush : AppTheme.DimTextBrush;
        }
        _ffmpegBox.LostFocus += (_, _) => SyncFfmpeg();
        SyncFfmpeg();
        var ffmpegNote = Ui.Label(UiStrings.Ffmpeg_Prefs_Note);
        ffmpegNote.Foreground = AppTheme.DimTextBrush;
        ffmpegNote.TextWrapping = TextWrapping.Wrap;
        ffmpegNote.MaxWidth = 640;
        ffmpegNote.HorizontalAlignment = HorizontalAlignment.Left;
        var video = Ui.Stack(Ui.Group(UiStrings.Ffmpeg_Prefs_Location, Ui.Stack(
            _ffmpegBox,
            Ui.Row(
                Ui.Button(UiStrings.Ffmpeg_Prefs_Browse, (_, _) =>
                {
                    if (Ui.OpenFile(this, UiStrings.Ffmpeg_Prefs_Browse, FfmpegPath is { } cur ? Path.GetDirectoryName(cur) : null,
                            new FileFilter("ffmpeg", OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg"), new FileFilter(UiStrings.Ffmpeg_Prefs_AllFiles, "*.*")) is not { } picked) return;
                    _ffmpegBox.Text = picked;
                    SyncFfmpeg();
                }),
                Ui.Button(UiStrings.Ffmpeg_Prefs_UseAuto, (_, _) =>
                {
                    _ffmpegBox.Text = "";
                    SyncFfmpeg();
                }),
                Ui.Button(UiStrings.Ffmpeg_OpenDownload, (_, _) => Updater.OpenUrl(this, FfmpegTool.DownloadUrl))),
            ffmpegStatus,
            ffmpegNote))).HelpAt("files-open-media", shot: "files-open-media-4");

        var aiStatusNote = Ui.Label(UiStrings.AiStatus_SettingsNote);
        aiStatusNote.TextWrapping = TextWrapping.Wrap;
        aiStatusNote.Foreground = AppTheme.DimTextBrush;
        aiStatusNote.MaxWidth = 640;
        aiStatusNote.HorizontalAlignment = HorizontalAlignment.Left;
        // 알림: 켜기 · 소리(고르기 + 미리 듣기) · 보고 있을 때도 알리기.
        _notify = Ui.Check(UiStrings.Notify_Enabled, notify);
        _notifySound = Ui.Combo(160, [.. NotifySoundIds.Select(NotificationSounds.Name)]);
        _notifySound.SelectedIndex = Math.Max(0, Array.IndexOf(NotifySoundIds, notifySound));
        // 고르면 그 소리를 들려준다.
        _notifySound.SelectionChanged += (_, _) => NotificationSounds.Play(NotifySound);
        var notifyPreview = Ui.Button(VectorIcon.Play, UiStrings.Notify_Preview, (_, _) => AppNotifications.Preview(this, NotifySound));
        _notifyWhenActive = Ui.Check(UiStrings.Notify_WhenActive, notifyWhenActive);
        void SyncNotify() => _notifySound.IsEnabled = notifyPreview.IsEnabled = _notifyWhenActive.IsEnabled = _notify.On();
        _notify.IsCheckedChanged += (_, _) => SyncNotify();
        SyncNotify();
        var ai = Ui.Stack(
            Ui.Group(UiStrings.AiStatus_SettingsTitle, Ui.Stack(
                aiStatusNote,
                Ui.Button(VectorIcon.Info, UiStrings.AiStatus_Open, (_, _) => showAiStatus(this)))).HelpAt("ai-setup-status", anchor: "Open AI status and settings in Preferences"),
            Ui.Group(UiStrings.Notify_Title, Ui.Stack(
                Ui.Row(_notify, Ui.InfoBadge(UiStrings.Notify_Info)),
                Ui.Row(Ui.Label(UiStrings.Notify_Sound), _notifySound, notifyPreview),
                _notifyWhenActive)));

        // 프리셋: 지운 기본 프리셋 되살리기(누르면 바로 저장 — 확인·취소와 무관).
        var presetsNote = Ui.Label(UiStrings.Presets_Prefs_Note);
        presetsNote.TextWrapping = TextWrapping.Wrap;
        presetsNote.Foreground = AppTheme.DimTextBrush;
        presetsNote.MaxWidth = 640;
        presetsNote.HorizontalAlignment = HorizontalAlignment.Left;
        var presetsStatus = Ui.Label("");
        presetsStatus.Foreground = AppTheme.DimTextBrush;
        var presets = Ui.Stack(Ui.Group(UiStrings.Presets_Prefs_Title, Ui.Stack(
            presetsNote,
            Ui.Button(VectorIcon.Undo2, UiStrings.Presets_RestoreOptimizer, (_, _) =>
            {
                if (Ui.Ask(this, UiStrings.Presets_RestoreOptimizerQuestion, UiStrings.Presets_RestoreOptimizer,
                        MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return;
                var options = App.Settings.Pixelate ??= new PixelateOptions();
                options.Migrate(App.Settings);
                OptimizePreset.RestoreBuiltIns(options.OptimizePresets);
                App.Settings.Save();
                presetsStatus.Text = UiStrings.Presets_Restored;
            }),
            Ui.Button(VectorIcon.Undo2, UiStrings.Presets_RestoreGradients,
                async (sender, _) => await AppAssets.RestoreDefaultsAsync(this, Chickxel.Core.Assets.AssetKinds.Gradient, UiStrings.Presets_RestoreGradients, (Control)sender!))
                .Tip(UiStrings.Assets_RestoreGradientsTip),
            presetsStatus))).HelpAt(page, anchor: "Presets");

        // 성능: 메모리 돌려주기 · 동시 계산 · 디스크 캐시(어느 값이든 결과 그림은 같음 — RenderTuning)
        var perf = App.Settings;
        _releaseMemory = Ui.Check(UiStrings.Prefs_Perf_Release, perf.RenderReleaseMemory);
        var memoryGroup = Ui.Group(UiStrings.Prefs_Perf_MemoryTitle, Ui.Row(_releaseMemory, Ui.InfoBadge(UiStrings.Prefs_Perf_ReleaseInfo)));
        int autoWorkers = RenderTuning.AutoWorkers(Environment.ProcessorCount, RenderTuning.MachineMemory);
        _workersAuto = Ui.Check(UiStrings.Prefs_Perf_WorkersAuto, perf.RenderWorkers <= 0);
        _workers = Ui.Num(1, RenderTuning.MaxWorkers, perf.RenderWorkers > 0 ? Math.Min(perf.RenderWorkers, RenderTuning.MaxWorkers) : autoWorkers, 70)
            .RecentKey("render.workers");
        void SyncWorkers() => _workers.IsEnabled = !_workersAuto.On();
        _workersAuto.IsCheckedChanged += (_, _) => SyncWorkers();
        SyncWorkers();
        var autoNote = Ui.Label(UiStrings.FormatPrefs_Perf_WorkersAutoNote(count: autoWorkers));
        autoNote.Foreground = AppTheme.DimTextBrush;
        var workersGroup = Ui.Group(UiStrings.Prefs_Perf_WorkersTitle,
            Ui.Row(Ui.Label(UiStrings.Prefs_Perf_WorkersCount), _workers, _workersAuto, autoNote, Ui.InfoBadge(UiStrings.Prefs_Perf_WorkersInfo)));
        _diskCache = Ui.Check(UiStrings.Prefs_Perf_DiskUse, perf.RenderDiskCache);
        _diskMb = Ui.Num(RenderTuning.MinDiskCacheMegabytes, RenderTuning.MaxDiskCacheMegabytes,
                Math.Clamp(perf.RenderDiskCacheMegabytes, RenderTuning.MinDiskCacheMegabytes, RenderTuning.MaxDiskCacheMegabytes), 90)
            .Presets(256, 512, 1024, 2048, 4096, 8192, 16384).Unit("MB").RecentKey("render.diskcache.mb");
        void SyncDisk() => _diskMb.IsEnabled = _diskCache.On();
        _diskCache.IsCheckedChanged += (_, _) => SyncDisk();
        SyncDisk();
        var diskUsage = Ui.Label("");
        diskUsage.Foreground = AppTheme.DimTextBrush;
        void ShowDiskUsage() => diskUsage.Text = UiStrings.FormatPrefs_Perf_DiskUsage(size: AppTrash.FormatSize(Chickxel.Core.Edit.RenderDiskCache.Shared.Bytes));
        ShowDiskUsage();
        var diskClear = Ui.ActionButton(VectorIcon.Trash, UiStrings.Prefs_Perf_DiskClear, (_, _) =>
        {
            Chickxel.Core.Edit.RenderDiskCache.Shared.Clear();
            ShowDiskUsage();
        }).Tip(UiStrings.Prefs_Perf_DiskClearTip);
        var diskGroup = Ui.Group(UiStrings.Prefs_Perf_DiskTitle, Ui.Stack(
            Ui.Row(_diskCache, Ui.InfoBadge(UiStrings.Prefs_Perf_DiskInfo)),
            Ui.Row(Ui.Label(UiStrings.Prefs_Perf_DiskLimit), _diskMb),
            Ui.Row(diskUsage, diskClear)));
        var performance = Ui.Stack(memoryGroup, workersGroup, diskGroup).HelpAt(page);

        var tabs = new TabView();
        tabs.AddPage(UiStrings.S_PreferencesDialog_PreferencesDialog_2626F2C3C7, general.HelpAt(page, anchor: "General tab"));
        tabs.AddPage(UiStrings.S_PreferencesDialog_PreferencesDialog_DA9395C360, shortcuts.HelpAt(keysPage, anchor: "Shortcuts tab"));
        tabs.AddPage(UiStrings.AiStatus_SettingsTab, ai);
        tabs.AddPage(UiStrings.Refs_Prefs_Tab, references);
        tabs.AddPage(UiStrings.Presets_Prefs_Tab, presets);
        tabs.AddPage(UiStrings.Ffmpeg_Prefs_Tab, video);
        tabs.AddPage(UiStrings.Prefs_Perf_Tab, performance);
        tabs.Strip.HelpAt(0, page, anchor: "General tab").HelpAt(1, keysPage, anchor: "Shortcuts tab").HelpAt(2, page, anchor: "AI Status")
            .HelpAt(3, page, anchor: "AI references").HelpAt(4, page, anchor: "Presets").HelpAt(5, page, anchor: "Video (ffmpeg)").HelpAt(6, page);
        // 탭 안의 빈 곳(줄 사이)도 그 탭의 자리로 가게 바탕을 칠한다(투명).
        foreach (var content in new Panel[] { general, shortcuts, ai, references, presets, video, performance }) content.Background = Brushes.Transparent;
        Body.Children.Add(tabs);
        RebuildRows();
        // 키를 기다리는 중이면 어떤 키든(Enter·Tab 포함) 단축키로 받는다. 마우스는 옆 단추(4·5번)만 받고 다른 단추·휠은 평소대로 둔다.
        AddHandler(KeyDownEvent, OnCaptureKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnCapturePointerPressed, RoutingStrategies.Tunnel);
    }

    /// <summary>"설정 초기화"를 확인했는지. 그러면 창은 취소로 닫히고 부른 쪽이 초기화한다(이 창에서 고친 값은 버림).</summary>
    public bool ResetRequested { get; private set; }

    private void RequestReset()
    {
        if (Ui.Ask(this, UiStrings.Prefs_ResetSettings_Confirm, UiStrings.Prefs_ResetSettings_Title,
                MessageButtons.YesNo, MessageIcon.Warning) != DialogResult.Yes) return;
        ResetRequested = true;
        DialogResult = DialogResult.Cancel;
    }

    /// <summary>고른 화면 언어 코드(다시 시작하면 적용).</summary>
    public string Language => _language.SelectedIndex >= 0 && _language.SelectedIndex < _languages.Count
        ? _languages[_language.SelectedIndex].Code
        : UiLanguage.Current;

    /// <summary>AI 참고 자료 폴더(null = 기본 폴더).</summary>
    public string? ReferencesFolder => _refsFolder;

    /// <summary>AI 참고 자료에 기본 예시를 보일지.</summary>
    public bool ReferencesShowExamples => _refsExamples.On();

    /// <summary>직접 정한 ffmpeg 경로(null = 자동으로 찾음).</summary>
    public string? FfmpegPath => (_ffmpegBox.Text ?? "").Trim().Trim('"') is { Length: > 0 } p ? p : null;

    /// <summary>지금 쓰는 언어의 CSV를 새로 넣었는지(같은 언어를 계속 써도 다시 시작해야 바뀜).</summary>
    public bool CurrentLanguageImported { get; private set; }

    private void FillLanguages(string select)
    {
        _languages = UiLanguage.Available();
        _language.Items.Clear();
        foreach (var l in _languages) _language.Items.Add(l.Label);
        int index = _languages.ToList().FindIndex(l => string.Equals(l.Code, select, StringComparison.OrdinalIgnoreCase));
        _language.SelectedIndex = index >= 0 ? index : _languages.ToList().FindIndex(l => l.Code == UiLanguage.English);
    }

    private void ExportLanguages()
    {
        var path = Ui.SaveFile(this, UiStrings.Language_Export, null, "chickxel-translations.csv", ".csv", new FileFilter("CSV", "*.csv"));
        if (path is null) return;
        try
        {
            UiLanguage.ExportCsv(path);
            _languageStatus.Text = UiStrings.FormatLanguage_Exported(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, UiStrings.FormatLanguage_Failed(ex.Message));
        }
    }

    private void ImportLanguages()
    {
        var path = Ui.OpenFile(this, UiStrings.Language_Import, null, new FileFilter("CSV", "*.csv"));
        if (path is null) return;
        UiLanguage.ImportResult result;
        try
        {
            result = UiLanguage.ImportCsv(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Ui.Error(this, UiStrings.FormatLanguage_Failed(ex.Message));
            return;
        }
        var lines = result.Languages.Select(l => UiStrings.FormatLanguage_Imported(l.Name, l.Code, l.Count)).ToList();
        if (result.Languages.Count == 0) lines.Add(UiStrings.Language_ImportNone);
        if (result.InvalidCodes.Count > 0) lines.Add(UiStrings.FormatLanguage_InvalidCodes(string.Join(", ", result.InvalidCodes)));
        if (result.UnknownKeys > 0) lines.Add(UiStrings.FormatLanguage_UnknownKeys(result.UnknownKeys));
        // 넣은 언어가 하나면 바로 고른다(내장 언어를 덮은 것이면 고른 것을 그대로 둠).
        var pick = result.Languages.Count == 1 && !UiLanguage.IsBuiltIn(result.Languages[0].Code) ? result.Languages[0].Code : Language;
        FillLanguages(pick);
        CurrentLanguageImported |= result.Languages.Any(l => string.Equals(l.Code, UiLanguage.Current, StringComparison.OrdinalIgnoreCase));
        _languageStatus.Text = string.Join("\n", lines);
    }

    public int UndoSteps => (int)_undo.NumValue();
    public bool AutoSave => _autoSave.On();

    /// <summary>새 문서에서 그리는 과정(타임랩스)을 기록할지.</summary>
    public bool RecordTimelapse
    {
        get => _recordTimelapse.On();
        set => _recordTimelapse.IsChecked = value;
    }

    public bool UndoHistoryEnabled => _historyOn.On();
    public UndoHistoryPolicy UndoHistoryPolicy => new((int)_historyDays.NumValue(), (int)_historyMb.NumValue());
    public int AutoSaveIdleSeconds => (int)_autoSaveDelay.NumValue();
    public bool RecoverySave => _recoveryOn.On();
    /// <summary>되살리지 않은 복구 저장 문서의 보관 기간(일, 0 = 제한 없음).</summary>
    public int RecoveryKeepDays => (int)_recoveryDays.NumValue();
    public TrashPolicy TrashPolicy => _trash.Policy;
    public bool UpdateCheck => _updateCheck.On();
    public bool DiscordPresence => _discord.On();
    public bool UsageStats => _usageStats.On();
    public bool Notify => _notify.On();
    /// <summary>고른 알림 소리 id(<see cref="NotificationSounds.None"/> = 소리 없음).</summary>
    public string NotifySound => NotifySoundIds[Math.Clamp(_notifySound.SelectedIndex, 0, NotifySoundIds.Length - 1)];
    public bool NotifyWhenActive => _notifyWhenActive.On();
    /// <summary>명령 Id → 정한 단축키(모든 명령).</summary>
    public IReadOnlyDictionary<string, List<KeyChord>> Keys => _keys;
    /// <summary>큰 배열 다시 쓰기·남은 메모리 돌려주기(성능 탭).</summary>
    public bool RenderReleaseMemory => _releaseMemory.On();
    /// <summary>동시 계산 작업 수(0 = 자동).</summary>
    public int RenderWorkers => _workersAuto.On() ? 0 : (int)_workers.NumValue();
    public bool RenderDiskCache => _diskCache.On();
    public int RenderDiskCacheMegabytes => (int)_diskMb.NumValue();

    /// <summary>일반 탭 두 칸(왼쪽·오른쪽) 안 설명 글의 최대 폭 — 창이 1000px 남짓을 넘지 않게.</summary>
    private const double ColumnText = 430;

    /// <summary>긴 글을 <paramref name="max"/> 폭에서 줄바꿈한다(가로 줄 안에서도 칸 폭을 넘지 않게).</summary>
    private static TextBlock Wrap(TextBlock text, double max)
    {
        text.TextWrapping = TextWrapping.Wrap;
        text.MaxWidth = max;
        text.HorizontalAlignment = HorizontalAlignment.Left;
        return text;
    }

    private void RebuildRows()
    {
        _rows.Children.Clear();
        var q = (_search.Text ?? "").Trim();
        // 분류마다 묶음 상자 하나(처음 나온 차례). 찾기로 다 빠진 분류는 상자를 만들지 않는다.
        foreach (var category in _commands.GroupBy(c => c.Category))
        {
            var list = Ui.Stack();
            list.Margin = new Thickness(0);
            foreach (var c in category)
            {
                var keys = _keys[c.Id];
                var keyText = string.Join(", ", keys.Select(k => Ui.Shortcut(Shortcuts.Format(k))));
                if (q.Length > 0 && !c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !c.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
                    && !keyText.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                bool changed = !keys.SequenceEqual(c.Defaults);
                bool capturing = _capture?.Id == c.Id;
                // 칸 너비를 고정해 상자끼리 이름·키·단추 칸이 줄 맞게 한다.
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("300,170,Auto") };
                var name = Ui.Label(c.Name, bold: changed);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                ToolTip.SetTip(name, $"{c.Category}/{c.Name}");
                var key = Ui.Label(capturing ? UiStrings.S_PreferencesDialog_RebuildRows_57377CDB79 : keyText.Length > 0 ? keyText : "—");
                if (capturing) key.Foreground = AppTheme.AccentBrush;
                key.TextTrimming = TextTrimming.CharacterEllipsis;
                var id = c.Id;
                var buttons = Ui.Row(
                    SmallButton(UiStrings.S_PreferencesDialog_RebuildRows_6C524CA777, () => StartCapture(id, replace: true)),
                    SmallButton(UiStrings.S_PreferencesDialog_RebuildRows_9004EC4503, () => StartCapture(id, replace: false)),
                    SmallButton(UiStrings.S_PreferencesDialog_RebuildRows_688679199B, () => { _keys[id] = new(); RebuildRows(); }),
                    SmallButton(UiStrings.S_PreferencesDialog_RebuildRows_49F151E4F2, () => SetKeys(id, c.Defaults.ToList())));
                Grid.SetColumn(key, 1);
                Grid.SetColumn(buttons, 2);
                row.Children.Add(name);
                row.Children.Add(key);
                row.Children.Add(buttons);
                list.Children.Add(row);
            }
            if (list.Children.Count > 0) _rows.Children.Add(Ui.Group(category.Key, list));
        }
    }

    private static Button SmallButton(string text, Action onClick)
    {
        var b = Ui.Button(text, (_, _) => onClick());
        b.Padding = new Thickness(6, 1);
        b.MinHeight = 0;
        b.Focusable = false;
        return b;
    }

    private void StartCapture(string id, bool replace)
    {
        _capture = (id, replace);
        RebuildRows();
    }

    private void OnCaptureKeyDown(object? sender, KeyEventArgs e)
    {
        if (_capture is not { } cap) return;
        e.Handled = true;
        if (Shortcuts.IsModifierKey(e.Key)) return;
        _capture = null;
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            RebuildRows();
            return;
        }
        AddCaptured(cap, new KeyChord(e.Key, Shortcuts.ChordMods(e.KeyModifiers)));
    }

    /// <summary>키를 기다리는 중에 마우스 4·5번 단추를 누르면 그 단추(+ 누르고 있는 수정자)를 단축키로 받는다.</summary>
    private void OnCapturePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_capture is not { } cap) return;
        var button = Shortcuts.BindableMouse(e.GetCurrentPoint(this).Properties.PointerUpdateKind);
        if (button == MouseButton.None) return;
        e.Handled = true;
        _capture = null;
        AddCaptured(cap, new KeyChord(Key.None, Shortcuts.ChordMods(e.KeyModifiers), button));
    }

    private void AddCaptured((string Id, bool Replace) cap, KeyChord chord)
    {
        var keys = cap.Replace ? new List<KeyChord>() : _keys[cap.Id].ToList();
        if (!keys.Contains(chord)) keys.Add(chord);
        SetKeys(cap.Id, keys);
    }

    /// <summary>명령의 단축키를 정한다. 다른 명령이 쓰는 키면 그쪽에서 빼도 되는지 묻는다(아니요면 그대로 둠).</summary>
    private void SetKeys(string id, List<KeyChord> keys)
    {
        var clashes = _commands.Where(c => c.Id != id && _keys[c.Id].Any(keys.Contains)).ToList();
        if (clashes.Count > 0)
        {
            var list = string.Join("\n", clashes.Select(c => $"· {c.Category}/{c.Name} ({string.Join(", ", _keys[c.Id].Where(keys.Contains).Select(k => Ui.Shortcut(Shortcuts.Format(k))))})"));
            if (Ui.Ask(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_SetKeys_B4AB7E77B7,list), UiStrings.S_PreferencesDialog_SetKeys_26698A6D77, MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes)
            {
                RebuildRows();
                return;
            }
            foreach (var c in clashes) _keys[c.Id] = _keys[c.Id].Where(k => !keys.Contains(k)).ToList();
        }
        _keys[id] = keys;
        _status.Text = "";
        RebuildRows();
    }

    private void ResetAll()
    {
        foreach (var c in _commands) _keys[c.Id] = c.Defaults.ToList();
        _status.Text = UiStrings.S_PreferencesDialog_ResetAll_28F401ED03;
        RebuildRows();
    }

    private void Export()
    {
        var path = Ui.SaveFile(this, UiStrings.S_PreferencesDialog_Export_545A631C51, null, "chickxel-shortcuts.json", ".json", new FileFilter("JSON", "*.json"));
        if (path is null) return;
        try
        {
            File.WriteAllText(path, Shortcuts.ToJson(_commands, _keys));
            _status.Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_Export_5710461F4B,path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_Export_CA2C8FC7D6,ex.Message));
        }
    }

    /// <summary>JSON의 명령은 그 단축키로 바꾸고(파일에 없는 명령은 그대로), 겹치는 키가 생기면 알린다.</summary>
    private void Import()
    {
        var path = Ui.OpenFile(this, UiStrings.S_PreferencesDialog_Import_C177CCAFE9, null, new FileFilter("JSON", "*.json"));
        if (path is null) return;
        var unknown = new List<string>();
        var invalid = new List<string>();
        Dictionary<string, List<KeyChord>> loaded;
        try
        {
            loaded = Shortcuts.FromJson(File.ReadAllText(path), _commands, unknown, invalid);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Ui.Error(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_Import_08B3AAE84F,ex.Message));
            return;
        }
        foreach (var (id, keys) in loaded) _keys[id] = keys;
        var dupes = _commands.SelectMany(c => _keys[c.Id].Select(k => (k, Name: $"{c.Category}/{c.Name}"))).GroupBy(x => x.k).Where(g => g.Count() > 1)
            .Select(g => $"{Ui.Shortcut(Shortcuts.Format(g.Key))}: {string.Join(", ", g.Select(x => x.Name))}").ToList();
        var notes = new List<string> { string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_Import_180B01420C,loaded.Count) };
        if (unknown.Count > 0) notes.Add(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_Import_B3C5D28F5F,unknown.Count));
        if (invalid.Count > 0) notes.Add(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PreferencesDialog_Import_8BE2475A32,invalid.Count));
        _status.Text = string.Join(" · ", notes) + UiStrings.S_PreferencesDialog_Import_E21914C069;
        if (dupes.Count > 0 || invalid.Count > 0)
            Ui.Info(this, string.Join("\n", (dupes.Count > 0 ? [UiStrings.S_PreferencesDialog_Import_509BBD7051, .. dupes] : Array.Empty<string>())
                .Concat(invalid.Count > 0 ? [UiStrings.S_PreferencesDialog_Import_BD2AAB15B7, .. invalid] : Array.Empty<string>())), UiStrings.S_PreferencesDialog_Import_C177CCAFE9);
        RebuildRows();
    }
}
