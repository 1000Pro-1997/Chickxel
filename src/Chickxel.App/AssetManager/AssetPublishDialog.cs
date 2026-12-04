using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Community;
using Chickxel.Core.IO;
using Chickxel.Core.Scripting;

namespace Chickxel.App;

/// <summary>
/// 에셋 게시 창(계획 8.4, 9.3, 14장 5단계): 내 에셋 하나를 공개 패키지로 Chickxel 커뮤니티 서비스에 올린다(로그인 필요).
/// 왼쪽은 작성자(로그인한 계정의 프로필 배지 — 이름·@핸들, 고칠 수 없음), 패키지 묶음 맨 위의 모드 줄(서버에 물어 "새 패키지" / "이름 업데이트: 1.0.0 → 1.0.1"),
/// 이름·짧은 설명(화면 언어가 기본 언어와 다르면 화면 언어의 번역 — 효과 만들기 정보 칸과 같음, 기본 언어와 다른 언어는 언어 설정 창),
/// 고칠 수 없는 패키지 ID(<see cref="AssetPublishCheck.ResolveTarget"/> — 내가 올린 에셋이면 그 상점 ID, 아니면 핸들.이름 조각),
/// 버전(이미 올린 버전에서 다음 수 버전 제안)·태그(<see cref="TagChipEditor"/>), 고정 라이선스(<see cref="AssetPublishCheck.License"/>),
/// 오른쪽은 올릴 에셋, 목록 미리보기(에셋 미리보기나 고른 PNG), 올리기 전 검사 결과.
/// 내가 올린 에셋은 그 상점 목록 정보로, 스크립트 효과는 선언의 이름·설명·번역·태그로, 그라데이션은 전에 올린 기록(없으면 에셋 이름)으로 채운다.
/// 다른 레이어·프레임을 읽는 스크립트 효과는 <see cref="ScriptAsset.LayerReferenceTag"/>·<see cref="ScriptAsset.FrameReferenceTag"/> 태그 칩을 미리 넣고 뺄 수 없다(빼면 다시 넣음 — 태그 8개 한도에 셈).
/// 입력이 바뀔 때마다 <see cref="AssetPublishCheck.Check"/>로 다시 검사하고, 오류가 없을 때만 올린다(진행 막대·취소).
/// 서버가 거절하면 그 까닭을 검사 목록에 보이고, 올리면 에셋을 그 상점 ID에 연결하고(<see cref="AssetStore.MarkPublished"/>) 브라우저로 패키지 쪽(<c>/packages/&lt;ID&gt;</c>)을 연다.
/// </summary>
public sealed class AssetPublishDialog : DialogBase
{
    private const int FieldWidth = 300;

    private readonly AssetPublishSettings _settings = App.Settings.AssetPublish;
    private readonly IReadOnlyList<RemoteCatalogEntry> _catalog;
    private readonly AssetEntry _asset;
    private readonly PackagePreview? _assetPreview;
    private CommunityUser _user;
    private readonly TextBox _version, _name, _summary;
    private readonly TagChipEditor _tags;
    /// <summary>꼭 달아야 하는 태그: 다른 레이어를 읽으면 <see cref="ScriptAsset.LayerReferenceTag"/>, 다른 프레임을 읽으면 <see cref="ScriptAsset.FrameReferenceTag"/>.</summary>
    private readonly string[] _forcedTags;
    private readonly SelectableTextBlock _idText;
    /// <summary>작성자: 로그인한 계정의 프로필 배지(핸들이 작성자 ID, 이름이 표시 이름).</summary>
    private readonly ContentControl _author = new() { Margin = new Thickness(3, 4, 6, 4) };
    private readonly TextBlock _languages = Note(""), _checksSummary = Note(""), _previewNote = Note("");
    /// <summary>패키지 묶음 맨 위의 모드 줄(새 패키지 / 업데이트 / 확인 중 / 확인 못 함)과 그 아래 덧붙임.</summary>
    private readonly TextBlock _mode = new() { FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _modeNote = Note("");
    private readonly IconView _modeIcon = new(VectorIcon.LoaderCircle, AppTheme.DimTextBrush, 2.2) { Width = 15, Height = 15, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 6, 0) };
    private readonly Button _useSuggestion, _previewAuto;
    private readonly StackPanel _checks = new() { Spacing = 4 };
    private readonly PngView _preview = new() { Height = 170 };
    private readonly UiDebouncer _recheck;
    private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 1, Height = 4, MinHeight = 4, Width = 220, Foreground = AppTheme.AccentBrush };
    private readonly TextBlock _progressText = Note("");
    private readonly StackPanel _progressRow;
    private readonly Control _columns;
    /// <summary>언어별 이름·짧은 설명(언어 설정 창에서 고침, 언어 차례). <see cref="_fieldLanguage"/>의 번역은 빼고 이름·설명 칸에 둔다.</summary>
    private IReadOnlyList<KeyValuePair<string, AssetTranslation>> _translations;
    /// <summary>
    /// 이름·짧은 설명 칸이 고치는 번역 언어: 화면 언어가 기본 언어와 다르면 화면 언어(<see cref="FieldLanguage"/>), 같거나 기본 언어를 모르면 null(칸 = 기본 이름·설명).
    /// </summary>
    private readonly string? _fieldLanguage;
    /// <summary>기본 이름·설명의 언어(스크립트 선언의 <c>language</c>, 없으면 글자로 짐작 — 모르면 null).</summary>
    private readonly string? _baseLanguage;
    /// <summary><see cref="_fieldLanguage"/>가 있을 때의 기본 이름·짧은 설명(언어 설정 창의 기본 언어 칸에서 고침).</summary>
    private string _baseName, _baseSummary;
    private readonly TextBlock _fieldCaption = Note("");
    private byte[]? _customPreview;
    private bool _versionEdited, _filling = true;
    /// <summary>지금 이름으로 정한 패키지 ID와 그 출처(<see cref="AssetPublishCheck.ResolveTarget"/>).</summary>
    private PublishTarget _target = new("", PublishIdSource.Derived, null);
    /// <summary>ID별 서버 조회 결과: 끝나지 않았으면 없음, 실패면 <see cref="Lookup.Failed"/>.</summary>
    private readonly Dictionary<string, Lookup> _lookups = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _closing = new();
    private string _suggested = "1.0.0";
    private PublishResult? _result;
    private CancellationTokenSource? _upload;
    /// <summary>대상 도움말(F1)의 온라인 올리기 가이드 쪽.</summary>
    internal const string HelpPage = "screen-asset-publish";

    /// <summary>서버 조회 결과 하나: 올린 패키지(없으면 null — 새 패키지), 연결 실패면 <see cref="Failed"/>.</summary>
    private sealed record Lookup(CommunityPackage? Package, bool Failed);

    /// <summary>
    /// 에셋 <paramref name="assetId"/>(내 에셋만 — 받은 에셋은 먼저 내 에셋으로 복사)의 게시 창을 연다. 로그인하지 않았으면 먼저 계정 창.
    /// 효과 레시피(기본 효과를 합친 것)는 올리지 않는다(<see cref="PublishIssueCode.RecipeNotPublishable"/>, 서버도 거부).
    /// </summary>
    public static async Task RunAsync(Window owner, string assetId)
    {
        if (AppAssets.Catalog.Find(assetId) is not { } asset)
        {
            Ui.Info(owner, UiStrings.Publish_NoPersonal, UiStrings.Publish_Title);
            return;
        }
        if (asset.Kind == AssetKinds.EffectRecipe)
        {
            Ui.Info(owner, Chickxel.Core.Localization.DomainStrings.Publish_RecipeNotPublishable, UiStrings.Publish_Title);
            return;
        }
        if (await AppCommunity.RequireUserAsync(owner, UiStrings.Publish_LoginReason) is not { } user) return;
        if (!asset.IsOwnedBy(user.Handle))
        {
            Ui.Error(owner, UiStrings.Publish_NotMine, UiStrings.Publish_Title);
            return;
        }
        new AssetPublishDialog(asset, user).ShowDialog(owner);
    }

    private AssetPublishDialog(AssetEntry asset, CommunityUser user) : base(UiStrings.Publish_Title, UiStrings.Publish_Upload)
    {
        _recheck = new UiDebouncer(TimeSpan.FromMilliseconds(250), RunCheck);
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 980;
        Height = 740;
        MinWidth = 820;
        MinHeight = 560;
        OkButton.Width = double.NaN;
        OkButton.MinWidth = 90;
        OkButton.Background = AppTheme.AccentBrush;
        OkButton.Foreground = Brushes.White;
        OkButton.FontWeight = FontWeight.Bold;
        _catalog = AppAssets.Remote.LoadCache()?.Packages ?? [];
        _asset = asset;
        _user = user;
        _assetPreview = AssetPreview.Package(asset.Data);
        // 개인 내보내기의 작성자 이름(로그인하지 않았을 때)으로 계정 표시 이름을 기억한다.
        _settings.AuthorName = user.Name;

        // 채울 값: 내가 올린 에셋은 그 상점 목록 정보(이름·설명·번역), 스크립트 효과는 선언(이름·설명·번역·태그),
        // 그 밖은 전에 올린 기록이나 에셋 이름.
        var record = _settings.Saved.FirstOrDefault(r => r.Assets.Contains(asset.Id));
        string name, summary;
        string? declaredLanguage = null;
        IReadOnlyList<string> tags;
        if (AssetPublishCheck.IsOwnListed(asset, user.Handle))
        {
            var store = asset.Store!;
            name = store.Name;
            summary = store.Description ?? "";
            _translations = store.Translations.ToList();
            tags = asset.Script?.Tags.Count > 0 ? asset.Script.Tags : record?.Tags ?? [];
        }
        else if (asset.Script is { } script)
        {
            name = script.Name;
            summary = script.Description ?? "";
            _translations = ScriptTranslationsOf(script);
            declaredLanguage = script.Language;
            tags = script.Tags.Count > 0 ? script.Tags : record?.Tags ?? [];
        }
        else
        {
            name = record?.Name ?? asset.Name;
            summary = record?.Summary ?? "";
            _translations = record?.Translations.ToList() ?? [];
            tags = record?.Tags ?? [];
        }

        // ── 왼쪽: 작성자·패키지·라이선스 ──
        // 작성자 ID = 계정 핸들(서버가 패키지 ID 첫 조각·작성자 ID를 핸들과 맞춰 봄), 표시 이름 = 계정 이름. 둘 다 계정 창에서 바꾼다.
        _author.Content = AuthorBadge(user);
        // 화면 언어가 기본 언어와 다르면 이름·설명 칸은 화면 언어의 번역(빈 칸은 흐린 글로 기본 값), 기본 값은 언어 설정 창에서 고친다.
        _baseLanguage = declaredLanguage ?? ScriptTranslations.GuessLanguage(name, summary);
        _fieldLanguage = FieldLanguage(_baseLanguage, _translations, CultureInfo.CurrentUICulture);
        _baseName = name;
        _baseSummary = summary;
        AssetTranslation? own = null;
        if (_fieldLanguage is { } fieldLanguage)
        {
            own = _translations.FirstOrDefault(pair => SameLanguage(pair.Key, fieldLanguage)).Value;
            _translations = _translations.Where(pair => !SameLanguage(pair.Key, fieldLanguage)).ToList();
        }
        _name = Field(_fieldLanguage is null ? name : own?.Name ?? "");
        _name.MaxLength = AssetManifest.MaxNameLength;
        _summary = new TextBox
        {
            Text = _fieldLanguage is null ? summary : own?.Summary ?? "", Width = FieldWidth, Height = 56, Margin = new Thickness(3), TextWrapping = TextWrapping.Wrap,
            MaxLength = RemoteCatalogFormat.MaxSummaryLength,
        };
        ShowBaseWatermarks();
        string caption = (_fieldLanguage ?? _baseLanguage) is { } shownLanguage ? LanguagePicker.NativeName(shownLanguage) : "";
        _fieldCaption.Text = caption;
        _fieldCaption.IsVisible = caption.Length > 0;
        var languages = Ui.Button(VectorIcon.Languages, UiStrings.Publish_Languages, (_, _) => EditLanguages()).Tip(UiStrings.Publish_LanguagesTip);
        // 패키지 ID는 고칠 수 없다: 내가 올린 에셋이면 그 상점 ID, 아니면 "핸들.이름 조각"(UpdateTarget).
        _idText = new SelectableTextBlock { Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, Margin = new Thickness(3, 6, 3, 3) };
        _version = Field("1.0.0");
        _version.Width = 110;
        _tags = new TagChipEditor(FieldWidth);
        var forced = new List<string>(4);
        if (asset.Script is { ReadsOtherLayers: true }) forced.Add(ScriptAsset.LayerReferenceTag);
        if (asset.Script is { ReadsOtherFrames: true }) forced.Add(ScriptAsset.FrameReferenceTag);
        if (asset.Script is { MovesPivot: true }) forced.Add(ScriptAsset.PivotMoveTag);
        if (asset.Script is { TransformsModel: true }) forced.Add(ScriptAsset.Model3DTag);
        _forcedTags = [.. forced];
        _tags.SetTags(WithForcedTag(tags));
        var forcedTagNote = Note(string.Join("\n", _forcedTags.Select(tag => tag switch
        {
            ScriptAsset.LayerReferenceTag => UiStrings.Publish_LayerReferenceTag,
            ScriptAsset.FrameReferenceTag => UiStrings.Publish_FrameReferenceTag,
            ScriptAsset.Model3DTag => UiStrings.Publish_Model3DTag,
            _ => UiStrings.Publish_PivotMoveTag,
        })));
        forcedTagNote.IsVisible = _forcedTags.Length > 0;
        _useSuggestion = Ui.Button(UiStrings.Publish_UseSuggestion, (_, _) =>
        {
            _versionEdited = false;
            _version.Text = _suggested;
        });
        var mode = new Border
        {
            Background = AppTheme.PanelBrush, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 6), Margin = new Thickness(0, 0, 0, 4),
            Child = new StackPanel { Children = { new DockPanel { Children = { _modeIcon, _mode } }, _modeNote } },
        };
        DockPanel.SetDock(_modeIcon, Dock.Left);
        _modeNote.Margin = new Thickness(21, 2, 0, 0);

        var left = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                Note(UiStrings.Publish_Intro),
                Ui.Group(UiStrings.Publish_Author, Ui.Stack(
                    Ui.Row(_author, Ui.InfoBadge(UiStrings.Publish_AuthorIdTip)),
                    Note(UiStrings.Publish_AuthorFromAccount))).HelpAt(HelpPage, anchor: "Author: the profile picture"),
                Ui.Group(UiStrings.Publish_Package, Ui.Stack(
                    mode,
                    Rows((UiStrings.Publish_Name, _name, null),
                        (UiStrings.Publish_Summary, Ui.Stack(_summary, _fieldCaption), null),
                        (UiStrings.Publish_LanguagesLabel, Ui.Stack(languages, _languages), null),
                        (UiStrings.Publish_Id, _idText, UiStrings.Publish_IdTip),
                        (UiStrings.Publish_Version, Ui.Row(_version, _useSuggestion), null),
                        (UiStrings.Publish_Tags, new StackPanel { Children = { _tags.HelpAt(HelpPage, anchor: "Checks and tags"), forcedTagNote } }, UiStrings.Publish_TagsTip)))
                    ).HelpAt(HelpPage, anchor: "Package: the top line"),
                Ui.Group(UiStrings.Publish_License, Ui.Stack(
                    Ui.Row(Ui.Icon(VectorIcon.Check, 13), Ui.Label(AssetPublishCheck.License, bold: true)),
                    Note(UiStrings.Publish_LicenseFixed))).HelpAt(HelpPage, anchor: "License: always"),
            },
        };

        // ── 오른쪽: 에셋·미리보기·검사 ──
        var assetRow = Ui.Row(Ui.Icon(AssetManagerWindow.KindIcon(asset.Kind), 14),
            Ui.Label(asset.DisplayName, bold: true), Ui.Label("·  " + AssetManagerWindow.KindText(asset.Kind)));
        foreach (var child in assetRow.Children) child.VerticalAlignment = VerticalAlignment.Center;
        var replace = Ui.Button(VectorIcon.Image, UiStrings.Publish_PreviewReplace, (_, _) => ChoosePreview());
        _previewAuto = Ui.Button(UiStrings.Publish_PreviewAuto, (_, _) =>
        {
            _customPreview = null;
            ShowPreview();
            Changed();
        });
        var previewHeader = Ui.Row(Ui.Label(UiStrings.Publish_Preview, bold: true), Ui.InfoBadge(UiStrings.Publish_PreviewTip));

        var right = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                Ui.Group(UiStrings.Publish_Asset, Ui.Stack(assetRow)).HelpAt(HelpPage, anchor: "Asset: the name and kind"),
                new Border
                {
                    BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(6, 4, 6, 6), Margin = new Thickness(2, 4, 2, 2),
                    Child = new StackPanel { Spacing = 2, Children = { previewHeader, _preview, new WrapPanel { Children = { replace, _previewAuto } }, _previewNote } },
                }.HelpAt(HelpPage, anchor: "List preview: the picture"),
                Ui.Group(UiStrings.Publish_Checks, Ui.Stack(_checksSummary, _checks)).HelpAt(HelpPage, anchor: "Pre-upload check: checked as you type"),
            },
        };

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var leftScroll = Ui.ScrollHost(left);
        var rightScroll = Ui.ScrollHost(right);
        rightScroll.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(rightScroll, 1);
        columns.Children.Add(leftScroll);
        columns.Children.Add(rightScroll);
        _columns = columns;
        var cancelUpload = Ui.Button(VectorIcon.X, UiStrings.Publish_CancelUpload, (_, _) => _upload?.Cancel());
        _progress.VerticalAlignment = _progressText.VerticalAlignment = VerticalAlignment.Center;
        _progressRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), IsVisible = false, Children = { _progress, _progressText, cancelUpload } }
            .HelpAt(HelpPage, anchor: "While uploading");
        OkButton.HelpAt(HelpPage, anchor: "Uploading");
        this.HelpAt(HelpPage, shot: "screen-asset-manager-3");
        DockPanel.SetDock(_progressRow, Dock.Bottom);
        var root = (DockPanel)Content!;
        root.Children.Remove(Body);
        root.Children.Add(_progressRow);
        root.Children.Add(columns);

        _summary.TextChanged += (_, _) => Changed();
        _tags.TagsChanged += (_, _) =>
        {
            // 꼭 달아야 하는 태그를 빼면 다시 넣는다
            if (_forcedTags.Any(tag => !_tags.Tags.Contains(tag))) _tags.SetTags(WithForcedTag(_tags.Tags));
            Changed();
        };
        _name.TextChanged += (_, _) =>
        {
            UpdateTarget();
            Changed();
        };
        _version.TextChanged += (_, _) =>
        {
            _versionEdited = _version.Text != _suggested;
            _useSuggestion.IsVisible = _versionEdited;
            ShowMode();
            Changed();
        };
        OkButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.None; // 올린 뒤에 닫는다
            Dispatcher.UIThread.Post(Submit);
        };
        CancelButtonControl.Click += (_, _) =>
        {
            if (_upload is null) return;
            _upload.Cancel();
            DialogResult = DialogResult.None; // 올리기만 멈추고 창은 둔다
        };
        Closed += (_, _) =>
        {
            _recheck.Cancel();
            _upload?.Cancel();
            _closing.Cancel();
            App.Settings.Save();
        };

        ShowLanguages();
        ShowPreview();
        UpdateTarget();
        _filling = false;
        RunCheck();
    }

    /// <summary>꼭 달아야 하는 태그(<see cref="_forcedTags"/>) 중 없는 것을 끝에 더한 태그.</summary>
    private IReadOnlyList<string> WithForcedTag(IReadOnlyList<string> tags)
        => _forcedTags.All(tags.Contains) ? tags : [.. tags, .. _forcedTags.Where(tag => !tags.Contains(tag))];

    /// <summary>스크립트 선언의 번역에서 이름·설명이 있는 언어만(설정 이름만 있는 언어는 뺌, 패키지 규칙에 맞지 않는 값도 뺌).</summary>
    private static List<KeyValuePair<string, AssetTranslation>> ScriptTranslationsOf(ScriptAsset script)
        => script.Translations
            .Select(pair => new KeyValuePair<string, AssetTranslation>(pair.Key, new AssetTranslation(
                AssetManifest.IsValidName(pair.Value.Name) ? pair.Value.Name!.Trim() : null,
                RemoteCatalogFormat.IsValidSummary(pair.Value.Description) ? pair.Value.Description!.Trim() : null)))
            .Where(pair => pair.Value.Name is not null || pair.Value.Summary is not null)
            .Take(AssetTranslations.MaxLanguages)
            .ToList();

    /// <summary>
    /// 이름·짧은 설명 칸이 고칠 번역 언어(<see cref="_fieldLanguage"/>): 기본 언어를 모르거나 화면 언어가 기본 언어면 null, 아니면 화면 언어의 찾는 차례에 있는
    /// 번역 키(적힌 그대로), 없으면 화면 언어 코드(<see cref="ScriptTranslations.LanguageOf"/> — 고정 문화권이면 null).
    /// </summary>
    private static string? FieldLanguage(string? baseLanguage, IReadOnlyList<KeyValuePair<string, AssetTranslation>> translations, CultureInfo culture)
    {
        if (baseLanguage is null || ScriptTranslations.Matches(baseLanguage, culture)) return null;
        for (var c = culture; !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            string code = c.Name;
            if (translations.FirstOrDefault(pair => SameLanguage(pair.Key, code)).Key is { } key) return key;
        }
        return ScriptTranslations.LanguageOf(culture);
    }

    private static bool SameLanguage(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string? Trimmed(string? text) => text?.Trim() is { Length: > 0 } trimmed ? trimmed : null;

    /// <summary>패키지의 기본 이름·짧은 설명: 칸이 기본 값이면 칸, 번역을 고치면 언어 설정 창에서 고친 값.</summary>
    private string BaseName => _fieldLanguage is null ? _name.Text ?? "" : _baseName;

    private string BaseSummary => _fieldLanguage is null ? _summary.Text ?? "" : _baseSummary;

    /// <summary>올릴 번역: 언어 설정 창의 번역과 칸의 번역(<see cref="_fieldLanguage"/> — 두 칸이 모두 비었으면 뺌).</summary>
    private IEnumerable<KeyValuePair<string, AssetTranslation>> AllTranslations
    {
        get
        {
            foreach (var pair in _translations) yield return pair;
            if (_fieldLanguage is { } code && (Trimmed(_name.Text) is not null || Trimmed(_summary.Text) is not null))
                yield return new KeyValuePair<string, AssetTranslation>(code, new AssetTranslation(Trimmed(_name.Text), Trimmed(_summary.Text)));
        }
    }

    /// <summary>번역을 고치는 칸의 흐린 글은 기본 이름·설명(빈 칸이 그것으로 보임), 기본 값을 고치면 보통 안내.</summary>
    private void ShowBaseWatermarks()
    {
        _name.Watermark = _fieldLanguage is null ? null : _baseName;
        _summary.Watermark = _fieldLanguage is not null && _baseSummary.Length > 0 ? _baseSummary : UiStrings.Publish_SummaryHint;
    }

    // ───────────── 입력 ─────────────

    private static TextBox Field(string value, string? watermark = null)
        => new() { Text = value, Width = FieldWidth, Margin = new Thickness(3), Watermark = watermark };

    private static Control AuthorBadge(CommunityUser user)
        => IdentityBadge.User(user, 28, handle: IdentityHandle.Below, bold: true, maxWidth: FieldWidth);

    private static TextBlock Note(string text) => new()
    {
        Text = text, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(3, 2, 3, 4),
    };

    /// <summary>이름표 | 칸 표(이름표 옆 풍선 도움말 선택).</summary>
    private static Grid Rows(params (string Label, Control Field, string? Tip)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        for (int i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var text = Ui.Label(rows[i].Label);
            text.Margin = new Thickness(0);
            Control label = rows[i].Tip is { } tip ? Ui.Row(text, Ui.InfoBadge(tip)) : text;
            label.MinWidth = 96;
            label.VerticalAlignment = VerticalAlignment.Top;
            label.Margin = new Thickness(0, 6, 6, 0);
            rows[i].Field.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetRow(label, i);
            Grid.SetRow(rows[i].Field, i);
            Grid.SetColumn(rows[i].Field, 1);
            grid.Children.Add(label);
            grid.Children.Add(rows[i].Field);
        }
        return grid;
    }

    private static string F(string format, params object?[] args) => string.Format(CultureInfo.CurrentCulture, format, args);

    private void Changed()
    {
        if (_filling) return;
        _recheck.Restart();
    }

    /// <summary>
    /// 패키지 ID를 다시 정하고(이름·영어 이름·계정이 바뀔 때) 그 ID를 서버에 물어 모드(새 패키지 / 업데이트)와 다음 버전을 맞춘다.
    /// </summary>
    private void UpdateTarget()
    {
        string? english = AllTranslations.FirstOrDefault(pair => SameLanguage(pair.Key, "en")).Value?.Name;
        _target = AssetPublishCheck.ResolveTarget(_user.Handle, _asset, AppAssets.Catalog, BaseName, english, _asset.Name);
        _idText.Text = _target.Id;
        if (!_lookups.ContainsKey(_target.Id) && AssetManifest.IsValidId(_target.Id)) LookUp(_target.Id);
        UpdateVersion();
    }

    /// <summary>서버에 그 ID의 패키지를 묻는다(결과는 ID별로 기억, 지금 ID면 모드·버전을 다시 맞춤).</summary>
    private async void LookUp(string id)
    {
        Lookup result;
        try
        {
            result = new Lookup(await AppCommunity.Client.GetPackageAsync(id, _closing.Token), false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (CommunityException)
        {
            result = new Lookup(null, true);
        }
        _lookups[id] = result;
        if (id != _target.Id) return;
        UpdateVersion();
        Changed();
    }

    private IEnumerable<PublishedVersion> SavedVersions => _settings.Saved.Select(r => new PublishedVersion(r.Id, r.Version, r.Sha256));

    /// <summary>이미 올린 버전: 이 컴퓨터의 기록, 그 상점 ID에 연결된 내 에셋, 서버가 알려 준 최신 버전.</summary>
    private IEnumerable<PublishedVersion> KnownVersions
        => SavedVersions
            .Concat(_target.Existing?.Store is { } store ? [new PublishedVersion(_target.Id, store.Version, "")] : [])
            .Concat(_lookups.Where(pair => pair.Value.Package is not null).Select(pair => new PublishedVersion(pair.Key, pair.Value.Package!.Version, "")));

    /// <summary>같은 ID로 전에 게시한 버전(서버·온라인 목록·이 컴퓨터)에서 다음 버전을 제안하고, 손대지 않았으면 채운다.</summary>
    private void UpdateVersion()
    {
        string? latest = AssetPublishCheck.LatestVersion(_target.Id, _catalog, KnownVersions);
        _suggested = AssetPublishCheck.SuggestVersion(latest);
        if (!_versionEdited) _version.Text = _suggested;
        _useSuggestion.IsVisible = _version.Text != _suggested;
        ShowMode();
    }

    /// <summary>
    /// 모드 줄: 서버 조회가 끝나지 않았으면 "확인하는 중", 실패면 "확인하지 못함", 없으면 "새 패키지", 있으면 "이름 업데이트: 이전 → 새 버전".
    /// 업데이트인데 ID가 이름에서 나왔으면(내가 올린 에셋이 아님) 이름이 같아 업데이트가 된다고 덧붙인다.
    /// </summary>
    private void ShowMode()
    {
        string note = "";
        if (!_lookups.TryGetValue(_target.Id, out var lookup))
        {
            _modeIcon.Icon = VectorIcon.LoaderCircle;
            _modeIcon.Foreground = AppTheme.DimTextBrush;
            _mode.Text = UiStrings.Publish_ModeChecking;
        }
        else if (lookup.Failed)
        {
            _modeIcon.Icon = VectorIcon.CircleAlert;
            _modeIcon.Foreground = AppTheme.WarningBrush;
            _mode.Text = UiStrings.Publish_ModeUnknown;
        }
        else if (lookup.Package is not { } package)
        {
            _modeIcon.Icon = VectorIcon.Plus;
            _modeIcon.Foreground = AppTheme.AccentBrush;
            _mode.Text = UiStrings.Publish_ModeNew;
        }
        else
        {
            _modeIcon.Icon = VectorIcon.Refresh;
            _modeIcon.Foreground = AppTheme.SavedBrush;
            _mode.Text = F(UiStrings.Publish_ModeUpdate, package.Name.Length > 0 ? package.Name : _target.Id, package.Version, _version.Text?.Trim() ?? "");
            note = _target.Source == PublishIdSource.Derived ? UiStrings.Publish_ModeSameName : "";
        }
        _modeNote.Text = note;
        _modeNote.IsVisible = note.Length > 0;
    }

    /// <summary>언어 설정 창으로 언어별 이름·짧은 설명을 고친다.</summary>
    private void EditLanguages()
    {
        if (PackageTranslationsDialog.Ask(this, BaseName, BaseSummary, _translations, _baseLanguage, _fieldLanguage) is not { } edited) return;
        _translations = edited.Translations;
        if (_fieldLanguage is not null)
        {
            _baseName = edited.Name;
            _baseSummary = edited.Summary;
            ShowBaseWatermarks();
        }
        ShowLanguages();
        UpdateTarget();
        Changed();
    }

    /// <summary>다른 언어 줄: 칸이 번역을 고치면 맨 앞에 기본 언어, 그다음 언어 설정 창의 번역 언어.</summary>
    private void ShowLanguages()
    {
        var names = _translations.Select(pair => LanguagePicker.NativeName(pair.Key));
        if (_fieldLanguage is not null) names = names.Prepend(F(UiStrings.Publish_LanguageBase, LanguagePicker.NativeName(_baseLanguage!)));
        string text = string.Join(", ", names);
        _languages.Text = text.Length > 0 ? text : UiStrings.Publish_LanguagesNone;
    }

    // ───────────── 미리보기 ─────────────

    private void ShowPreview()
    {
        _previewNote.IsVisible = _previewAuto.IsVisible = _customPreview is not null;
        _preview.Show(_customPreview ?? _assetPreview?.Png);
    }

    private void ChoosePreview()
    {
        if (Ui.OpenFile(this, UiStrings.Publish_PreviewReplace, null, new FileFilter(UiStrings.Preview_PngFilter, "*.png")) is not { } path) return;
        try
        {
            // 한도보다 큰 그림도 읽어 검사 목록에 까닭(크기 한도)을 보인다. 아주 큰 파일은 읽지 않는다.
            if (new FileInfo(path).Length > AssetPackageLimits.Default.MaxPackageBytes) throw new IOException(Path.GetFileName(path));
            _customPreview = File.ReadAllBytes(path);
            _previewNote.Text = F(UiStrings.Publish_PreviewCustom, Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, F(UiStrings.Publish_PreviewError, ex.Message), UiStrings.Publish_Title);
            return;
        }
        ShowPreview();
        Changed();
    }

    // ───────────── 검사와 올리기 ─────────────

    private PublishRequest BuildRequest()
    {
        var translations = new Dictionary<string, AssetTranslation>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, translation) in AllTranslations) translations.TryAdd(code, translation);
        return new PublishRequest
        {
            Author = new AssetAuthor(_user.Handle, _user.Name, AvatarUrl: AppCommunity.PublishAvatarUrl(_user)),
            Id = _target.Id,
            Version = _version.Text?.Trim() ?? "",
            Name = BaseName,
            Summary = BaseSummary,
            Translations = translations,
            Tags = _tags.Tags,
            Asset = new PublishAsset(_asset.Kind, _asset.Data, _assetPreview),
            CustomPreview = _customPreview,
            MinAppVersion = AppInfo.IsDevBuild ? "0.0.0" : AppInfo.VersionText,
            AssetSegment = AssetPublishCheck.AssetSegmentOf(_target),
        };
    }

    private void RunCheck()
    {
        _result = AssetPublishCheck.Check(BuildRequest(), _catalog, KnownVersions);
        _checks.Children.Clear();
        foreach (var issue in _result.Issues.OrderBy(issue => issue.IsError ? 0 : 1))
            _checks.Children.Add(CheckRow(issue.IsError ? VectorIcon.X : VectorIcon.ExclamationMark,
                issue.IsError ? AppTheme.UnsavedBrush : AppTheme.WarningBrush, issue.Message));
        if (_result.Issues.Count == 0) _checks.Children.Add(CheckRow(VectorIcon.Check, AppTheme.AccentBrush, UiStrings.Publish_ChecksOk));
        _checksSummary.IsVisible = _result.Issues.Count > 0;
        _checksSummary.Text = _result.ErrorCount > 0 ? F(UiStrings.Publish_ChecksErrors, _result.ErrorCount, _result.WarningCount)
            : F(UiStrings.Publish_ChecksWarnings, _result.WarningCount);
        OkButton.IsEnabled = _result.Ok && _upload is null;
    }

    private static DockPanel CheckRow(VectorIcon icon, IBrush brush, string text)
    {
        var mark = new IconView(icon, brush, 2.6) { Width = 13, Height = 13, Margin = new Thickness(0, 2, 6, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(mark, Dock.Left);
        return new DockPanel
        {
            Children = { mark, new SelectableTextBlock { Text = text, Foreground = AppTheme.TextBrush, TextWrapping = TextWrapping.Wrap } },
        };
    }

    /// <summary>
    /// 다시 검사하고 오류가 없으면 패키지를 올린다(진행 막대·취소). 올리면 기록을 남기고 패키지 쪽을 연 뒤 닫는다.
    /// 서버가 거절한 까닭은 검사 목록 끝에, 세션이 끝났으면 계정 창을 연다.
    /// </summary>
    private async void Submit()
    {
        if (_upload is not null) return;
        _recheck.Cancel();
        _tags.Commit(); // 입력 중이던 태그까지
        RunCheck(); // 입력 중이던 값까지 다시 검사
        if (_result is not { Ok: true } result) return;
        var manifest = result.Manifest!;
        using var cancel = new CancellationTokenSource();
        _upload = cancel;
        SetUploading(true);
        try
        {
            var package = await AppCommunity.Client.UploadPackageAsync(result.Package!, result.PackageFileName!, manifest.Description ?? manifest.Name,
                result.Tags, new Progress<double>(ReportProgress), cancel.Token);
            Remember(result);
            Link(result);
            // 패키지 쪽은 바로 열지 않고, 보고 싶은 사람만 "홈페이지 열기"로 연다
            var done = new MessageDialog(F(UiStrings.Publish_Uploaded, package.Name.Length > 0 ? package.Name : manifest.Name, package.Version),
                UiStrings.Publish_Title, MessageButtons.OK, MessageIcon.Info);
            done.AddChoice(UiStrings.Publish_OpenPage, DialogResult.Yes);
            if (done.ShowDialog(this) == DialogResult.Yes) AppCommunity.Open(this, AppCommunity.Client.PackagePageUrl(package.Id));
            _upload = null;
            DialogResult = DialogResult.OK;
        }
        catch (OperationCanceledException)
        {
        }
        catch (CommunityException ex)
        {
            ShowServerIssues(ex);
            Ui.Error(this, ex.DisplayText, UiStrings.Publish_Title);
            if (ex.Code == CommunityErrorCode.Unauthorized && AccountDialog.Show(this, UiStrings.Publish_LoginReason)
                                                           && AppCommunity.Client.User is { } user)
                UseAccount(user);
        }
        finally
        {
            _upload = null;
            SetUploading(false);
        }
    }

    /// <summary>다시 로그인한 계정으로 작성자와 자동 패키지 ID를 바꾼다.</summary>
    private void UseAccount(CommunityUser user)
    {
        _user = user;
        _settings.AuthorName = user.Name;
        _author.Content = AuthorBadge(user);
        UpdateTarget();
        Changed();
    }

    /// <summary>서버가 거절한 까닭을 검사 목록 끝에 오류 줄로 더한다(다음 검사에서 지워짐).</summary>
    private void ShowServerIssues(CommunityException ex)
    {
        _checks.Children.Add(CheckRow(VectorIcon.X, AppTheme.UnsavedBrush, F(UiStrings.Publish_ServerRejected, ex.Message)));
        foreach (var issue in ex.Issues) _checks.Children.Add(CheckRow(VectorIcon.X, AppTheme.UnsavedBrush, issue));
    }

    /// <summary>
    /// 올리기 진행: 아래 진행 줄과 올리기 단추에 보낸 비율을 보인다. 다 보낸 뒤(서버가 패키지를 검사·저장하는 동안)에는 비율 대신 "서버에서 확인하는 중"과
    /// 끝을 모르는 막대.
    /// </summary>
    private void ReportProgress(double fraction)
    {
        bool sent = fraction >= 1;
        _progress.IsIndeterminate = sent;
        _progress.Value = fraction;
        var text = sent ? UiStrings.Publish_ServerChecking : F(UiStrings.Publish_Uploading, (int)Math.Round(fraction * 100));
        _progressText.Text = text;
        OkButton.Content = text;
    }

    private void SetUploading(bool on)
    {
        _columns.IsEnabled = !on;
        _progressRow.IsVisible = on;
        if (on) ReportProgress(0);
        else
        {
            _progress.IsIndeterminate = false;
            OkButton.Content = UiStrings.Publish_Upload;
        }
        // 올리는 동안 단추는 진행 글을 또렷하게 보이도록 끄지 않고 누름만 막는다(Enter로 눌려도 Submit이 무시함)
        OkButton.IsHitTestVisible = !on;
        OkButton.IsEnabled = on || _result is { Ok: true };
    }

    /// <summary>올린 기록을 남긴다(같은 에셋으로 다시 열 때 채우기, 다음 버전 제안, 같은 버전 내용 변경 경고).</summary>
    private void Remember(PublishResult result)
    {
        var manifest = result.Manifest!;
        _settings.Saved.RemoveAll(r => r.Id == manifest.Id && r.Version == manifest.Version);
        _settings.Saved.Insert(0, new AssetPublishRecord
        {
            Id = manifest.Id,
            Version = manifest.Version,
            Sha256 = result.Sha256!,
            Name = manifest.Name,
            Summary = manifest.Description ?? "",
            Tags = [.. result.Tags],
            Translations = new Dictionary<string, AssetTranslation>(manifest.Translations, StringComparer.OrdinalIgnoreCase),
            Assets = [_asset.Id],
            SavedUtc = DateTime.UtcNow,
        });
        if (_settings.Saved.Count > AssetPublishSettings.MaxSaved) _settings.Saved.RemoveRange(AssetPublishSettings.MaxSaved, _settings.Saved.Count - AssetPublishSettings.MaxSaved);
        App.Settings.Save();
    }

    /// <summary>올린 에셋을 그 상점 ID·버전에 연결하고 작성자·라이선스를 단다(창을 열 때의 에셋 내용 기준).</summary>
    private void Link(PublishResult result)
    {
        var manifest = result.Manifest!;
        AppAssets.Try(this, () => AppAssets.Store.MarkPublished(_asset.Id, manifest.Author, AssetPublishCheck.License,
            AssetStoreLink.FromManifest(manifest, manifest.Assets[0].Id, _asset.ContentHash)), UiStrings.Publish_LinkError);
    }

    /// <summary>PNG 바이트 하나를 정수 배로 키워 체커 위에 그린다(목록 미리보기).</summary>
    private sealed class PngView : Control
    {
        private WriteableBitmap? _bitmap;

        public void Show(byte[]? png)
        {
            _bitmap?.Dispose();
            _bitmap = null;
            if (png is not null)
            {
                try
                {
                    using var stream = new MemoryStream(png, writable: false);
                    _bitmap = ImageUtil.ToBitmap(PngIO.Load(stream));
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or EndOfStreamException) { }
            }
            InvalidateVisual();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _bitmap?.Dispose();
            _bitmap = null;
        }

        public override void Render(DrawingContext g)
        {
            var b = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.PanelBrush, b);
            g.DrawRectangle(new Pen(AppTheme.BorderBrush, 1), b.Deflate(0.5));
            if (_bitmap is not { } bmp) return;
            var area = b.Deflate(8);
            var src = new Rectangle(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height);
            double fit = Math.Min(area.Width / src.Width, area.Height / src.Height);
            ImageUtil.DrawFitted(g, bmp, src, area, fit >= 1 ? (int)Math.Floor(fit) : 0, checker: true);
        }
    }
}
