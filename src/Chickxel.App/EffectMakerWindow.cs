using System.Diagnostics;
using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scripting;

namespace Chickxel.App;

/// <summary>기능 제작의 쪽(탭 차례).</summary>
public enum MakerPage
{
    /// <summary>스크립트 효과.</summary>
    Effects,
    /// <summary>파티클 VFX(<see cref="VfxWorkspace"/> — 본 창이 이 쪽에 넣음).</summary>
    Vfx,
    /// <summary>붓 모양(브러시 모양 그리기).</summary>
    BrushTips,
    /// <summary>브러시 도구의 브러시.</summary>
    Brushes,
    /// <summary>모양 펜 세트.</summary>
    ShapeSets,
    /// <summary>그라데이션 프리셋.</summary>
    Gradients,
}

/// <summary>
/// 효과 만들기(설계 <c>효과-만들기-설계.md</c>): 스크립트 효과(JS)를 만들고, 올릴 때 굽는 것과 같은 미리보기(<see cref="AssetPreview.Render"/>,
/// 병아리 견본, 선언의 <c>previewFrames</c>칸 — 미리보기 아래 칸 띠에서 칸마다 볼 수 있음)로 확인하고, 내 스크립트 에셋으로 저장·지금 레이어에 넣기·검증·올리기(게시 창으로 이어짐)를 한다.
/// 세 칸: 왼쪽은 내 효과 목록(모두 보기를 켜면 복사본·받은 에셋의 스크립트도)과 제목·설명 칸, 가운데는 원문, 오른쪽은 미리보기와 미리보기 장면.
/// 아래 줄 저장·넣기 옆의 상태 단추는 상태를 색(초록 = 문제 없음, 빨강 = 오류, 노랑 = 경고만)과 짧은 글로 보이고, 누르면 자세한 상태(오류 줄 — 누르면 원문의 그 자리로)를 띄운다.
/// 제목·설명·병아리·끝 그림 병아리·프레임 수 칸과 미리보기 움직임·자리·피벗 창은 원문 선언의 <c>name</c>·<c>description</c>·<c>previewChick</c>·<c>previewEndChick</c>·<c>previewFrames</c>·
/// <c>previewMotion</c>·<c>previewPivot</c>·<c>previewEndOffset</c>·<c>previewEndPivot</c>을 고친다(원문 하나가 효과 하나 — 어느 앱에서나 같은 효과).
/// 미리보기 설정 값의 "기본값으로"는 지금 값을 선언 settings의 <c>default</c>로 쓰고, "초기화"는 값을 원문의 기본값으로 되돌린다.
/// 기본 효과를 합친 레시피는 여기서 만들지 않는다(효과 창의 "전체 효과 저장" — 내 컴퓨터에서만 쓰고 온라인에 올리지 않음).
/// 창은 하나만 열리고(모달이 아님) 메인 편집기와 함께 쓴다.
/// 미리보기 장면(<see cref="PreviewScene"/>): 병아리 둘레의 레이어(부딪힐 바닥, 따라갈 길 등). 다른 레이어를 읽는 스크립트(또는 장면이 있는 효과)면 보이는 장면 줄에서
/// 메인 편집기의 저장하지 않는 탭으로 열어 고치고(고치면 곧바로 다시 읽어 그림), 효과를 저장할 때 함께 저장한다. 미리보기·검증·AI 미리보기는 장면이 있으면 장면 위에서 그린다.
/// "정보" 옆 규칙 단추는 효과 규칙·API 창(<see cref="Ai.ScriptGuideWindow"/> — 복사해 다른 AI에 붙여 넣음)을, "미리보기" 옆 AI 단추는 창 오른쪽에
/// AI 칸(<see cref="Ai.ToolAiPanel.ForEffectMaker"/>)을 연다. AI는 효과 만들기 도구(<c>get_effect_maker_source</c> 등)로 이 창의 원문만 고친다.
/// </summary>
public sealed class EffectMakerWindow : Window, IWorkspaceAi, IWorkspacePublish, IWorkspaceUndo
{
    private const int PreviewBox = 300;
    /// <summary>대상 도움말(F1) 가이드 쪽.</summary>
    private const string HelpPage = "screen-effect-maker";
    private const int ChickScale = 2;
    /// <summary>AI 칸 너비(창 오른쪽에 한 칸 더 — 여는 만큼 창이 넓어짐).</summary>
    private const int AiPanelWidth = 380;
    /// <summary>AI 칸을 닫았을 때의 창 최소 너비(열면 칸 너비만큼 더함).</summary>
    private const int BaseMinWidth = 980;
    /// <summary>작게 보기의 미리보기 크기(메인 편집기에서 장면을 고치는 동안).</summary>
    private const int CompactPreviewBox = 200;
    private static EffectMakerWindow? s_window;

    private readonly EditorContext _ctx;
    private readonly ListBox _list = new() { Margin = new Thickness(3) };
    private readonly CheckBox _showAll;
    private readonly TextBox _title, _description;
    /// <summary>제목·설명 칸이 고치는 언어 이름(기본 선언 값이 아닌 번역을 고칠 때, 또는 선언에 <c>language</c>가 있을 때).</summary>
    private readonly TextBlock _titleLanguage = LanguageCaption(), _descriptionLanguage = LanguageCaption();
    /// <summary>정보 제목 옆의 현재 효과 개발자 배지(선택이 없을 때는 숨김).</summary>
    private readonly ContentControl _authorBadge = new() { IsVisible = false, VerticalAlignment = VerticalAlignment.Center };
    /// <summary>선언 <c>tags</c>(올릴 때 태그) 칩 편집기.</summary>
    private readonly TagChipEditor _tags = new(double.NaN);
    /// <summary>제목·설명 칸이 고치는 번역 언어(<see cref="ScriptTranslations.EditLanguage"/>). null이면 선언의 기본 name·description.</summary>
    private string? _infoLanguage;
    private readonly ContentControl _center = new();
    private readonly ScriptCodeEditor _code = new();
    private readonly StackPanel _scriptSettings = new() { Spacing = 2 };
    private readonly Control _scriptPanel, _emptyPanel;
    private readonly MakerPreview _preview = new() { Width = PreviewBox, Height = PreviewBox };
    private readonly ComboBox _chick = new() { Width = 180, Margin = new Thickness(3) };
    /// <summary>끝 그림 병아리(원문 선언의 <c>previewEndChick</c>): 첫 항목 = 없음, 그다음 <see cref="PreviewChicks.Ids"/> 차례.</summary>
    private readonly ComboBox _endChick = new() { Width = 180, Margin = new Thickness(3) };
    private readonly Button _play, _resetValues, _setDefaults, _languages;
    /// <summary>효과 없이 보기(아이콘만 있는 켜고 끄기 단추).</summary>
    private readonly ToggleButton _original;
    /// <summary>미리보기 칸 수(선언의 <c>previewFrames</c>를 고침).</summary>
    private readonly NumericUpDown _frameCount;
    /// <summary>미리보기 움직임 창을 여는 단추(선언의 <c>previewMotion</c>을 고침, 풍선에 지금 움직임).</summary>
    private readonly Button _previewMotion;
    /// <summary>미리보기 자리·피벗 창을 여는 단추(선언의 <c>previewPivot</c>·<c>previewEndOffset</c>·<c>previewEndPivot</c>을 고침, 풍선에 지금 값).</summary>
    private readonly Button _previewPlacement;
    /// <summary>미리보기 아래 칸 띠: 그려 둔 칸마다 작은 그림과 번호(누르면 멈추고 그 칸을 봄).</summary>
    private readonly StackPanel _strip = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    private readonly ScrollViewer _stripScroll;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, MaxWidth = PreviewBox };
    private readonly StackPanel _errors = new() { Spacing = 2 };
    private readonly Button _undo, _copy, _insert, _validate, _upload;
    /// <summary>아래 줄의 상태 단추(아이콘 + 짧은 글, 상태 색). 누르면 <see cref="_statusFlyout"/>에 자세한 상태(<see cref="_status"/>·<see cref="_errors"/>).</summary>
    private readonly Button _statusButton;
    private readonly IconView _statusIcon = Ui.Icon(VectorIcon.Info, 14);
    private readonly TextBlock _statusLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Flyout _statusFlyout;
    /// <summary>상태 칸의 오류 줄 수와 경고 줄 수(상태 단추의 색·글).</summary>
    private int _errorCount, _warningCount;
    /// <summary>상태 글: 그리거나 검증하는 중 / 글 자체가 문제(오류 줄이 없어도 빨강) / 검증 통과.</summary>
    private bool _statusBusy, _statusProblem, _statusPassed;
    /// <summary>미리보기 장면 줄(다른 레이어를 읽는 스크립트이거나 장면이 있을 때만 보임): 고치기·빼기 단추와 장면 레이어 이름.</summary>
    private readonly Control _sceneRow;
    private readonly Button _sceneEdit, _sceneRemove;
    private readonly TextBlock _sceneLayers = new()
    {
        TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, MaxWidth = PreviewBox, Margin = new Thickness(3, 0),
    };
    /// <summary>원문·장면·값을 고친 뒤 조용해지면(300ms) 다시 그린다(고치던 장면이 있으면 먼저 다시 읽음).</summary>
    private readonly UiDebouncer _debounce;
    /// <summary>다시 그린 뒤 더 고치지 않으면(<see cref="AutoSaveDelay"/>) 저절로 저장한다(<see cref="AutoSave"/>).</summary>
    private readonly UiDebouncer _autosave;
    /// <summary>자동 저장까지 기다리는 시간: 치는 동안 저장(과 효과 상자 다시 만들기)이 이어지지 않게.</summary>
    private static readonly TimeSpan AutoSaveDelay = TimeSpan.FromSeconds(1.5);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(AssetPreview.PackageFrameMs) };
    private readonly Action _onAssetsChanged, _onAccountsChanged;
    /// <summary>창을 닫으면 취소(올린 효과 목록 받기·내려받기).</summary>
    private readonly CancellationTokenSource _closing = new();
    /// <summary>이 계정으로 올렸지만 이 컴퓨터에 설치하지 않은 스크립트 효과(온라인 목록에서, 목록 아래 회색 줄).</summary>
    private IReadOnlyList<RemoteCatalogEntry> _uploads = [];
    /// <summary>마지막으로 읽은 온라인 목록(패키지 ID → 최신 버전 줄). 웹과 다른 효과 표시(<see cref="WebDifference"/>)와 <see cref="_uploads"/>에 쓴다.</summary>
    private RemoteCatalogSnapshot _remote = RemoteCatalogSnapshot.Empty(null);
    private IReadOnlyDictionary<string, RemoteCatalogEntry> _remoteById = new Dictionary<string, RemoteCatalogEntry>();
    /// <summary>지금 내려받는 올린 효과의 패키지 ID(그 줄의 단추를 끔).</summary>
    private string? _downloadingId;
    /// <summary>"AI" 단추(켜짐 = AI 칸 열림)와 AI 칸 자리(미끄러져 열림). 칸은 처음 열 때 만들고 창을 닫을 때까지 둔다(대화·세션 유지).</summary>
    private readonly ToggleButton _aiToggle;
    private readonly SlidePanel _aiHost;
    private Ai.ToolAiPanel? _aiPanel;
    /// <summary>쪽 탭(차례 = <see cref="MakerPage"/>)과 쪽마다의 내용.</summary>
    private readonly TabStrip _pages = new(TabStripKind.Page);
    private readonly BrushTipMakerView _tipMaker;
    private readonly BrushMakerView _brushMaker;
    private readonly ShapeSetMakerView _shapeMaker;
    private readonly GradientMakerView _gradientMaker;
    private Control _effectsPage = null!;
    /// <summary>VFX 쪽 자리: VFX 만들기(<see cref="VfxWorkspace"/>)의 내용을 본 창이 넣는다(<see cref="EmbedVfx"/> — 처음 이 쪽을 볼 때 만듦).</summary>
    private readonly Border _vfxPage = new() { Background = AppTheme.BackBrush };
    private Control[] _pageViews = [];
    /// <summary>효과 쪽 올리기 단추의 반짝임(새로 만든 효과를 손으로 저장하면 올리기를 권함).</summary>
    private readonly PublishNudge _uploadNudge;
    /// <summary>이번 실행에서 이 창이 새로 만든 효과(처음 저장한 에셋 ID).</summary>
    private readonly HashSet<string> _madeHere = new(StringComparer.Ordinal);

    /// <summary>효과 쪽을 보고 있는지.</summary>
    private bool OnEffectsPage => _pages.SelectedIndex == (int)MakerPage.Effects;

    /// <summary>VFX 쪽을 보고 있는지.</summary>
    private bool OnVfxPage => _pages.SelectedIndex == (int)MakerPage.Vfx;

    /// <summary>VFX 쪽에 넣은 VFX 만들기(아직 만들지 않았으면 null).</summary>
    private VfxWorkspace? Vfx => _vfxPage.Child is not null ? _workspaceHost?.CurrentVfxWorkspace : null;

    /// <summary>붓 모양 쪽을 보고 있는지.</summary>
    private bool OnTipPage => _pages.SelectedIndex == (int)MakerPage.BrushTips;

    /// <summary>브러시 쪽을 보고 있는지.</summary>
    private bool OnBrushPage => _pages.SelectedIndex == (int)MakerPage.Brushes;

    /// <summary>지금 쪽의 AI 칸 단추(효과 쪽이 아니고 AI 칸이 있는 쪽 — 붓 모양·브러시, 없으면 null).</summary>
    private ToggleButton? PageAiToggle => OnTipPage ? _tipMaker.AiToggle : OnBrushPage ? _brushMaker.AiToggle : null;

    /// <summary>쪽을 바꾼다(<see cref="MakerPage"/> 차례): 보이는 내용과 위 막대 AI 단추를 맞춘다.</summary>
    private void ShowPage(int index)
    {
        if (_pages.SelectedIndex != index) _pages.SelectedIndex = index;
        for (int i = 0; i < _pageViews.Length; i++) _pageViews[i].IsVisible = i == index;
        if (index > 0 && index < _pageViews.Length) _pageViews[index].Focus();
        // VFX 쪽을 처음 보면 VFX 만들기를 만든다(본 창이 이 쪽에 넣음 — 쪽이 먼저 그려지게 미룸)
        if (index == (int)MakerPage.Vfx && _vfxPage.Child is null && _workspaceHost is { } host)
            Dispatcher.UIThread.Post(() => { if (OnVfxPage && _vfxPage.Child is null && !_shutDown) host.OpenVfxTab(); }, DispatcherPriority.Background);
        // VFX가 화면에 보이는지 다시 보게(미리보기 재생·AI 칸 처음 열기)
        _workspaceHost?.ToolPageChanged();
        _dock?.UpdateGalleryButton();
        // 붓 모양·브러시 쪽을 처음 볼 때 AI 칸을 연다(사용자가 닫아 두었으면 그대로)
        if (index == (int)MakerPage.BrushTips) OpenAiOnFirstShow(_tipMaker.AiToggle, AiPanelMemory.TipMaker);
        else if (index == (int)MakerPage.Brushes) OpenAiOnFirstShow(_brushMaker.AiToggle, AiPanelMemory.BrushMaker);
        _dock?.UpdateAiButton();
    }

    /// <summary>지금 쪽의 올리기 단추(효과·붓 모양·브러시 — 다른 쪽은 없음): 본 창 탭이면 메뉴 줄 갤러리 단추가 대신 누른다.</summary>
    Button? IWorkspacePublish.PublishButton => OnEffectsPage ? _upload : OnVfxPage ? (Vfx as IWorkspacePublish)?.PublishButton
        : OnTipPage ? _tipMaker.PublishButton : OnBrushPage ? _brushMaker.PublishButton : null;

    string IWorkspacePublish.PublishTip => OnVfxPage ? UiStrings.Vfx_PublishTip : OnTipPage ? UiStrings.TipMaker_PublishTip : OnBrushPage ? UiStrings.Brush_PublishTip : UiStrings.EffectMaker_UploadTip;

    /// <summary>편집 > 실행 취소·다시 실행(본 창 탭 안): VFX 쪽이면 VFX의 것(다른 쪽은 각 칸의 입력란이 맡음).</summary>
    bool IWorkspaceUndo.UndoStep() => OnVfxPage && Vfx is IWorkspaceUndo vfx && vfx.UndoStep();

    bool IWorkspaceUndo.RedoStep() => OnVfxPage && Vfx is IWorkspaceUndo vfx && vfx.RedoStep();

    /// <summary>본 창이 VFX 만들기의 내용을 VFX 쪽에 넣었다: 그 쪽을 보인다.</summary>
    internal void EmbedVfx(Control content)
    {
        _vfxPage.Child = content;
        Vfx?.SetOwnAiToggle(_dock is null);
        ShowPage((int)MakerPage.Vfx);
    }

    /// <summary>VFX 만들기가 닫혀 내용을 뺀다(다시 이 쪽을 보면 새로 만듦).</summary>
    internal void RemoveVfx(Control content)
    {
        if (ReferenceEquals(_vfxPage.Child, content)) _vfxPage.Child = null;
        if (OnVfxPage) _dock?.UpdateAiButton();
    }

    /// <summary>VFX 쪽을 보인다(본 창이 VFX를 앞으로 가져올 때 — 따로 뜬 창이면 창도 앞으로).</summary>
    internal void ShowVfxPage()
    {
        if (!OnVfxPage) ShowPage((int)MakerPage.Vfx);
        if (_dock is null && IsVisible) Activate();
    }

    /// <summary>이미 처음 보일 때 AI 칸 열기를 마친 쪽의 AI 단추.</summary>
    private readonly HashSet<ToggleButton> _aiShownOnce = [];

    private void OpenAiOnFirstShow(ToggleButton toggle, string key)
    {
        if (_aiShownOnce.Add(toggle) && AiPanelMemory.ShouldOpen(key) && !toggle.On()) toggle.IsChecked = true;
    }

    /// <summary>붓 모양 쪽을 보이고 그 칸을 돌려준다(AI 도구가 부름).</summary>
    internal BrushTipMakerView ShowTipMaker()
    {
        if (!OnTipPage) ShowPage((int)MakerPage.BrushTips);
        return _tipMaker;
    }

    /// <summary>브러시 쪽을 보이고 그 칸을 돌려준다(AI 도구가 부름).</summary>
    internal BrushMakerView ShowBrushMaker()
    {
        if (!OnBrushPage) ShowPage((int)MakerPage.Brushes);
        return _brushMaker;
    }

    /// <summary>AI 칸을 열며 창을 넓힌 너비(닫을 때 그만큼 줄임, 최대화 중이면 0).</summary>
    private double _aiGrowth;
    /// <summary>창을 처음 띄울 때 AI 칸 너비를 미리 넣어 두었음(<see cref="ShowAiPanel"/>가 다시 넓히지 않음).</summary>
    private bool _aiPreSized;
    private Ai.ScriptGuideWindow? _rules;
    /// <summary>창 전체 내용과 작게 보기 내용(미리보기만 — <see cref="Compact"/>). 미리보기는 둘 사이를 옮겨 다닌다.</summary>
    private readonly Control _fullContent, _compactContent;
    private readonly StackPanel _previewSlot;
    private readonly Border _compactPreviewHost = new();
    /// <summary>작게 보기 중이면 크게 돌아갈 때의 창 크기·자리·상태·최소 크기(크게 보기면 null).</summary>
    private (double Width, double Height, PixelPoint Position, WindowState State, double MinWidth, double MinHeight)? _fullBounds;
    /// <summary>본 창의 '효과 만들기' 탭 안에 넣었으면 그 본 창(창은 숨김), 따로 뜬 창이면 null.</summary>
    private MainForm? _dock;
    /// <summary>본 창 탭 안에서 장면을 고치러 그리기 화면으로 옮겨 갔음(<see cref="Expand"/>가 효과 만들기 화면으로 되돌림 — 창의 작게 보기 대신).</summary>
    private bool _awayForScene;
    /// <summary>창을 한 번이라도 띄웠음(닫을 때 창 닫기로 정리할지).</summary>
    private bool _everShown;
    /// <summary>고친 것을 버릴지 이미 물었음(창 닫힘에서 다시 묻지 않음)·정리를 마침.</summary>
    private bool _discardConfirmed, _shutDown;
    /// <summary>'효과 만들기' 탭이 있는 본 창(열 때 알린 곳 — 닫으면 그 탭에 알림).</summary>
    private MainForm? _workspaceHost;

    /// <summary>스크립트를 열어 두었는지(목록에서 고르거나 새로 만듦).</summary>
    private bool _open;
    /// <summary>목록에서 고른 항목(에셋 ID, 새 스크립트면 null).</summary>
    private string? _shownId;
    /// <summary>저장할 때 덮어쓸 내 스크립트 에셋(새 스크립트면 null).</summary>
    private string? _entryId;
    private string? _shownVersion, _shownPackageId;
    private string _source = "";
    private ScriptEffectProgram? _program;
    private string? _parsedSource; // 오류 없이 해석된 원문(_program을 만든 것, 아니면 null) — 같은 원문을 화면 스레드에서 다시 해석하지 않게
    private readonly Dictionary<string, object> _previewValues = new(StringComparer.Ordinal);
    /// <summary>
    /// 미리보기 효과의 색 그라데이션 중 원문 선언의 <c>gradients</c>(<see cref="ScriptEffectProgram.DefaultGradients"/>)와 다르게 고른 슬롯(슬롯 = <see cref="ScriptColorSlots"/>,
    /// null = 선언에 있는 그라데이션을 빼고 단색). 고르지 않은 슬롯은 선언을 따른다(<see cref="PreviewGradients"/>). 미리보기·지금 레이어에 넣기에 쓰고,
    /// 원문에는 "기본값으로"를 눌러야 쓴다(<see cref="ScriptDeclarationEdit.SetGradients"/>).
    /// </summary>
    private readonly Dictionary<string, EffectColorGradient?> _previewGradients = new(StringComparer.Ordinal);
    /// <summary>
    /// 미리보기 효과의 공통 값(빠르기 곡선·반복·반복 횟수·피벗 같이 옮기기) 중 원문 선언과 다르게 고른 것(null = 선언 값을 따름).
    /// 미리보기·지금 레이어에 넣기에 쓰고, 원문에는 "기본값으로"를 눌러야 쓴다(<see cref="ScriptDeclarationEdit.SetEffectDefaults"/>).
    /// </summary>
    private (EffectEasing? Easing, EffectRepeat? Repeat, int? RepeatCount, bool? MovePivot) _previewCommon;
    private bool _loading, _syncingList, _syncingInfo, _syncingFrames;
    /// <summary>
    /// 마지막으로 불러오거나 저장한 원문(새 스크립트면 null, 손대지 않은 새 스크립트 뼈대면 그 뼈대 — 잃을 것이 없어 묻지 않음).
    /// 고친 것이 있는지는 이것과 견줘 정한다 — 편집기의 TextChanged는 값을 넣은 뒤에 늦게 올 수 있어 "불러오는 중" 표시로는 막을 수 없다.
    /// </summary>
    private string? _savedSource;
    private CancellationTokenSource? _render, _check;
    /// <summary>
    /// 미리보기 장면(없으면 null)과 마지막으로 불러오거나 저장한 장면. 장면은 고칠 때마다 새 인스턴스라 같은 인스턴스인지로 고친 것이 있는지 본다.
    /// </summary>
    private PreviewScene? _scene, _savedScene;
    /// <summary>미리보기 설정의 레이어 고르기 칸이 마지막으로 본 장면 레이어 이름(장면이 없으면 null) — 바뀌면 설정 칸을 다시 만든다.</summary>
    private string[]? _sceneChoices;
    /// <summary>메인 편집기 탭에서 고치는 장면 문서와 그 병아리 레이어(탭이 없으면 null).</summary>
    private (SpriteProject Project, Layer ChickLayer)? _sceneDoc;
    /// <summary>장면 문서가 바뀌었는데 아직 장면을 다시 읽지 않음(다음 다시 그리기 전에 읽음).</summary>
    private bool _sceneStale;
    /// <summary>마지막으로 해석한 원문이 다른 레이어를 읽는지(장면 줄을 보일지).</summary>
    private bool _readsLayers;

    private bool Dirty => _open && (_savedSource is null || _source != _savedSource || _sceneStale || !ReferenceEquals(_scene, _savedScene));
    private bool Foreign => _shownId is { } id && AppAssets.Catalog.Find(id) is { } entry && !AppAssets.IsMine(entry);

    /// <summary>튜토리얼 '효과 만들기'가 비추는 곳: 오른쪽 AI 칸(닫혀 있으면 여는 AI 단추), 가운데 코드 칸, 미리보기, 왼쪽 내 효과 목록.</summary>
    internal Control TutorialAi => _aiHost.IsOpen ? _aiHost : _dock is { } main ? main.AiButton : _aiToggle;
    internal Control TutorialCode => _code;
    internal Control TutorialPreview => _preview;
    internal Control TutorialList => _list;

    /// <summary>메인 창에 딸린 효과 만들기를 연다(효과 창 커스텀 탭·에셋 관리자처럼 메인 창 밖에서).</summary>
    public static void OpenFromAnywhere(string? assetId)
    {
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: MainForm main })
            Open(main, ((Ai.IAiHost)main).Context, assetId);
    }

    /// <summary>메인 창에 딸린 기능 제작을 <paramref name="page"/> 쪽으로 연다(도구 설정의 "브러시 제작…"·"붓 모양 제작…" 등).</summary>
    public static void OpenPage(MakerPage page)
    {
        if (Ui.MainWindow is not MainForm main) return;
        Open(main, ((Ai.IAiHost)main).Context);
        s_window?.ShowPage((int)page);
    }

    /// <summary>
    /// 효과 만들기를 연다(이미 열려 있으면 앞으로). <paramref name="assetId"/>가 스크립트 효과면 그것을 연다.
    /// <paramref name="docked"/>: true면 본 창의 '효과 만들기' 탭 안에(창으로 쓰고 있었으면 들여옴), null이면 마지막에 쓴 방식(<see cref="MainForm.InWindow"/>).
    /// </summary>
    public static void Open(Window owner, EditorContext ctx, string? assetId = null, bool? docked = null)
    {
        var main = owner as MainForm ?? MainWindow();
        if (s_window is { } open)
        {
            if (docked == true && open._dock is null && main is not null) open.DockInto(main);
            else if (open._dock is { } host) host.ShowWorkspace(MainForm.Workspace.EffectMaker);
            else
            {
                open.Expand();
                open.Activate();
            }
            if (assetId is not null && open.ConfirmDiscard()) open.TryOpen(assetId);
            return;
        }
        AppAssets.ShowProblems(owner);
        var window = new EffectMakerWindow(ctx);
        s_window = window;
        window._workspaceHost = main;
        main?.RegisterTool(MainForm.Workspace.EffectMaker, window, window.RequestClose, window.PopOut, () =>
        {
            if (window._workspaceHost is { } host) window.DockInto(host);
        });
        double step = window._aiHost.FullWidth;
        if ((docked ?? main?.InWindow(MainForm.Workspace.EffectMaker) != true) && main is not null)
        {
            window.DockInto(main);
            window._timer.Start();
        }
        else
        {
            // AI 칸은 처음부터 열어 두므로 그 너비까지 넣은 크기로 띄운다(띄운 뒤 넓히면 화면 밖으로 잘림). 주인 창 화면의 작업 영역에 맞춘다.
            window.Width += step;
            window.MinWidth = BaseMinWidth + step;
            window._aiPreSized = true;
            if (owner.Screens.ScreenFromWindow(owner) is { } screen)
            {
                window.Width = Math.Min(window.Width, screen.WorkingArea.Width / screen.Scaling);
                window.Height = Math.Min(window.Height, screen.WorkingArea.Height / screen.Scaling);
            }
            window.Show(owner);
        }
        // 따로 고른 효과가 없으면 새 스크립트로 시작한다(들어가자마자 만들 수 있게).
        if (assetId is not null) window.TryOpen(assetId);
        else window.NewScript(ScriptTemplates.Starter);
        // 고칠 수 있는 효과를 열었으면 AI 칸을 연다(사용자가 닫아 두었으면 그대로). 열지 않았으면(닫아 둠·단추가 꺼짐·AI 서버 실패) 넣어 둔 너비를 되돌린다.
        if (window._aiToggle.IsEnabled && AiPanelMemory.ShouldOpen(AiPanelMemory.EffectMaker)) window._aiToggle.IsChecked = true;
        if (window._aiPreSized)
        {
            window._aiPreSized = false;
            window.MinWidth = BaseMinWidth;
            window.Width = Math.Max(BaseMinWidth, window.Width - step);
        }
    }

    private static MainForm? MainWindow()
        => (Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainForm;

    /// <summary>본 창의 '효과 만들기' 탭 안에 들어가 있는지(창은 숨김).</summary>
    internal bool IsDocked => _dock is not null;

    /// <summary>화면에 보이게 열려 있는지(따로 뜬 창이거나 본 창 탭 안).</summary>
    internal bool IsShown => _dock is not null || IsVisible;

    /// <summary>알림·묻는 상자·파일 고르기 창의 주인: 본 창 안에 넣었으면 본 창, 아니면 이 창.</summary>
    private Window DialogOwner => (Window?)_dock ?? this;

    /// <summary>
    /// 창 내용을 본 창의 '효과 만들기' 탭으로 옮기고 창은 숨긴다(작게 보기였으면 먼저 원래대로). 다음에 열 때도 탭 안으로 연다.
    /// </summary>
    private void DockInto(MainForm main)
    {
        Expand();
        _dock = main;
        // 탭 안에서는 위 막대의 AI 단추가 이 AI 칸을 연다(제목 줄의 AI 단추는 숨김)
        _aiToggle.IsVisible = false;
        _tipMaker.AiToggle.IsVisible = false;
        _brushMaker.AiToggle.IsVisible = false;
        Vfx?.SetOwnAiToggle(false);
        _awayForScene = false;
        Content = null;
        // 떼어 낸 내용의 배치 대기를 이 창에서 먼저 비운다(다른 창에 붙인 뒤 이 창의 배치가 돌면 "wrong LayoutManager"로 멈춤).
        // 띄운 적 없는 창도 — 만들 때 쌓인 배치 대기가 창을 띄우지 않아도 다음 그리기 때 돈다
        UpdateLayout();
        main.DockWorkspace(MainForm.Workspace.EffectMaker, _fullContent);
        main.UpdateAiButton();
        if (IsVisible) Hide();
        main.SetWorkspaceInWindow(MainForm.Workspace.EffectMaker, false);
    }

    /// <summary>본 창 탭 안의 내용을 따로 뜨는 창으로 옮긴다. 다음에 열 때도 창으로 연다.</summary>
    private void PopOut()
    {
        if (_dock is not { } main) return;
        main.UndockWorkspace(MainForm.Workspace.EffectMaker);
        main.UpdateLayout();
        _dock = null;
        _aiToggle.IsVisible = true;
        _tipMaker.AiToggle.IsVisible = true;
        _brushMaker.AiToggle.IsVisible = true;
        Vfx?.SetOwnAiToggle(true);
        main.UpdateAiButton();
        _awayForScene = false;
        Content = _fullContent;
        // 탭 안에서 연 AI 칸은 창 너비를 넓히지 않았으므로, 열려 있으면 그만큼 넣어 띄운다
        double step = _aiHost.FullWidth;
        _aiGrowth = 0;
        MinWidth = BaseMinWidth + (_aiHost.IsOpen ? step : 0);
        if (Width < MinWidth) Width = MinWidth;
        if (main.Screens.ScreenFromWindow(main) is { } screen)
        {
            Width = Math.Min(Width, screen.WorkingArea.Width / screen.Scaling);
            Height = Math.Min(Height, screen.WorkingArea.Height / screen.Scaling);
        }
        Show(main);
        Activate();
        main.SetWorkspaceInWindow(MainForm.Workspace.EffectMaker, true);
    }

    /// <summary>AI 칸을 열 수 있는지(효과 쪽에서 고칠 수 있는 효과가 열려 있거나 붓 모양·브러시 쪽 — 위 막대 AI 단추가 이 칸을 열지 정함). 다른 쪽에는 AI 칸이 없다.</summary>
    bool IWorkspaceAi.AiAvailable => OnVfxPage ? Vfx is IWorkspaceAi { AiAvailable: true } : PageAiToggle is not null || OnEffectsPage && _aiToggle.IsEnabled;

    /// <summary>AI 칸이 열려 있는지.</summary>
    bool IWorkspaceAi.AiOpen => OnVfxPage ? Vfx is IWorkspaceAi { AiOpen: true } : PageAiToggle is { } page ? page.On() : OnEffectsPage && _aiToggle.On();

    /// <summary>AI 칸을 열고 닫는다(탭 안에 넣었을 때 위 막대 AI 단추).</summary>
    void IWorkspaceAi.ToggleAi()
    {
        if (OnVfxPage)
        {
            if (Vfx is IWorkspaceAi vfx) vfx.ToggleAi();
            return;
        }
        if (PageAiToggle is null && !OnEffectsPage) return;
        var toggle = PageAiToggle ?? _aiToggle;
        toggle.IsChecked = !toggle.On();
    }

    string IWorkspaceAi.AiButtonTip => OnVfxPage ? UiStrings.VfxAi_ButtonTip : OnTipPage ? UiStrings.TipMakerAi_ButtonTip : OnBrushPage ? UiStrings.BrushMakerAi_ButtonTip : UiStrings.EffectMakerAi_ButtonTip;

    /// <summary>끄기(작업 화면 탭 우클릭 '도구 초기화'): 고친 것을 버릴지 물은 뒤 닫는다(창이면 창 닫기와 같음).</summary>
    private void RequestClose()
    {
        if (_dock is null) Close();
        else CloseDocked();
    }

    /// <summary>본 창 탭 안의 효과 만들기를 닫는다(고친 것을 버릴지 물음). 물리면 false.</summary>
    internal bool CloseDocked()
    {
        if (_dock is not { } main) return true;
        if (!main.CloseVfxTool() || !ConfirmDiscard()) return false;
        _discardConfirmed = true;
        main.UndockWorkspace(MainForm.Workspace.EffectMaker);
        _dock = null;
        // 한 번이라도 띄운 창이면 창 닫기로(닫힘 처리에서 정리), 아니면 바로 정리
        if (_everShown) Close();
        else Shutdown();
        return true;
    }

    private EffectMakerWindow(EditorContext ctx)
    {
        _ctx = ctx;
        _autosave = new UiDebouncer(AutoSaveDelay, AutoSave);
        _debounce = new UiDebouncer(TimeSpan.FromMilliseconds(300), () =>
        {
            // 고치던 장면이 있으면 먼저 다시 읽는다(못 읽으면 앞 장면으로 그리고 까닭을 상태 칸에)
            string? sceneError = _sceneStale ? RebuildScene() : null;
            Rerender();
            if (sceneError is not null) AddNote(sceneError, warning: true);
            if (Dirty) _autosave.Restart();
        });
        Title = UiStrings.EffectMaker_Title;
        Width = 1240;
        Height = 780;
        MinWidth = BaseMinWidth;
        MinHeight = 600;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        // 대상 도움말(F1): 창 = "효과 만들기" 쪽, 칸마다 창 그림 ①~⑬ 항목과 아래 절(미리보기 움직임·끝 그림·장면·상태·받은 효과)
        this.HelpAt(HelpPage);

        // ── 왼쪽: 내 효과 목록, 아래 제목·설명
        _list.SelectionChanged += (_, _) => OnListSelection();
        _list.ContextMenu = ListMenu();
        _showAll = Ui.Check(UiStrings.EffectMaker_ShowAll);
        ToolTip.SetTip(_showAll, UiStrings.EffectMaker_ShowAllTip);
        _showAll.IsCheckedChanged += (_, _) => RebuildList();
        var newScript = Ui.Button(VectorIcon.Plus, UiStrings.EffectMaker_NewScript, (_, _) => NewScript(ScriptTemplates.Starter));
        var openJs = Ui.Button(VectorIcon.FolderOpen, UiStrings.ScriptEffect_OpenFile, (_, _) => OpenScriptFile());
        var header = new DockPanel();
        DockPanel.SetDock(_showAll, Dock.Right);
        header.Children.Add(_showAll);
        header.Children.Add(Ui.Label(UiStrings.EffectMaker_MyEffects, bold: true));
        header.HelpAt(HelpPage, anchor: "My effects:");
        _list.HelpAt(HelpPage, anchor: "My effects:");
        _title = new TextBox { Margin = new Thickness(3), MaxLength = 100, Watermark = UiStrings.EffectMaker_TitleHint };
        _title.TextChanged += (_, _) => InfoEdited("name", _title.Text?.Trim() is { Length: > 0 } t ? t : _infoLanguage is null ? "" : null);
        _description = new TextBox
        {
            Height = 72, Margin = new Thickness(3), AcceptsReturn = false, TextWrapping = TextWrapping.Wrap,
            MaxLength = ScriptEffectProgram.MaxDescriptionLength, Watermark = UiStrings.EffectMaker_DescriptionHint,
        };
        _description.TextChanged += (_, _) => InfoEdited("description", _description.Text?.Trim() is { Length: > 0 } d ? d : null);
        _tags.TagsChanged += (_, _) => TagsEdited();
        // 제목·설명 아래: 다른 언어의 제목·설명·설정 이름(선언의 translations)
        _languages = Ui.Button(VectorIcon.Languages, UiStrings.EffectMaker_Languages, (_, _) => EditTranslations()).Tip(UiStrings.EffectMaker_LanguagesTip);
        var info = Ui.Group(UiStrings.EffectMaker_Info, Ui.Stack(
            InfoLabel(UiStrings.EffectMaker_TitleLabel, _titleLanguage), _title,
            InfoLabel(UiStrings.EffectMaker_DescriptionLabel, _descriptionLanguage), _description,
            Ui.Row(Ui.Label(UiStrings.EffectMaker_TagsLabel), Ui.InfoBadge(UiStrings.EffectMaker_TagsTip)), _tags,
            _languages));
        var infoStack = (StackPanel)info.Child!;
        var infoTitle = infoStack.Children[0];
        infoStack.Children.RemoveAt(0);
        infoStack.Children.Insert(0, Ui.Row(infoTitle, _authorBadge));
        info.HelpAt("screen-effect-maker-info", anchor: "Title, description and tags");
        _authorBadge.HelpAt("screen-effect-maker-info", anchor: "The header shows the developer");
        _languages.HelpAt("screen-effect-maker-info", anchor: "Languages");
        // "정보" 제목 줄 오른쪽에 규칙 단추(효과를 만들 때 지킬 규칙·API — 복사해 다른 AI에 붙여 넣음)
        var rules = Ui.Button(VectorIcon.BookOpen, UiStrings.EffectMaker_Rules, (_, _) => ShowRules()).Tip(UiStrings.EffectMaker_RulesTip)
            .HelpAt(HelpPage, anchor: "Rules (right of the Info header");
        rules.Padding = new Thickness(6, 1);
        HeaderButtons(info, rules);
        var left = new DockPanel { Width = 260, LastChildFill = true };
        var leftTop = Ui.Stack(header, Ui.Row(newScript, openJs).HelpAt(HelpPage, anchor: "New script starts from a short skeleton"));
        DockPanel.SetDock(leftTop, Dock.Top);
        DockPanel.SetDock(info, Dock.Bottom);
        left.Children.Add(leftTop);
        left.Children.Add(info);
        left.Children.Add(_list);

        // ── 가운데: 원문과 미리보기 설정 값
        _code.TextChanged += (_, _) => Edited();
        _code.HelpAt(HelpPage, anchor: "The code editor is the same as the script editor");
        // 색 그라데이션·색 목록 칸이 들어가도록 넉넉히(넘치면 스크롤)
        var settingsBox = Ui.Group(UiStrings.EffectMaker_PreviewSettings, new ScrollViewer { Content = _scriptSettings, MaxHeight = 220 })
            .HelpAt(HelpPage, anchor: "Preview setting values: pick");
        // 제목 줄 오른쪽: 미리보기 값을 원문 기본값으로 되돌리기 / 지금 값을 원문 기본값으로 쓰기
        _resetValues = Ui.Button(VectorIcon.Undo2, UiStrings.EffectMaker_ResetValues, (_, _) => ResetValues()).Tip(UiStrings.EffectMaker_ResetValuesTip);
        _setDefaults = Ui.Button(VectorIcon.Pencil, UiStrings.EffectMaker_SetDefaults, (_, _) => SetDefaults()).Tip(UiStrings.EffectMaker_SetDefaultsTip);
        _resetValues.Padding = _setDefaults.Padding = new Thickness(6, 1);
        HeaderButtons(settingsBox, Ui.Row(_resetValues, _setDefaults));
        DockPanel.SetDock(settingsBox, Dock.Bottom);
        var script = new DockPanel { LastChildFill = true };
        script.Children.Add(settingsBox);
        script.Children.Add(_code);
        _scriptPanel = script;
        _emptyPanel = Ui.Stack(Hint(UiStrings.EffectMaker_Empty)).HelpAt(HelpPage, anchor: "Basic workflow");
        _center.Content = _emptyPanel;
        _center.Margin = new Thickness(8, 0);

        // ── 오른쪽: 미리보기·상태
        _chick.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = UiStrings.EffectPreset_PreviewChickNone, VerticalAlignment = VerticalAlignment.Center } });
        for (int i = 0; i < PreviewChicks.Ids.Count; i++) _chick.Items.Add(ChickItem(PreviewChicks.Ids[i], i + 1));
        _chick.SelectionChanged += (_, _) => ChickChanged();
        _endChick.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = UiStrings.EffectMaker_EndChickNone, VerticalAlignment = VerticalAlignment.Center } });
        for (int i = 0; i < PreviewChicks.Ids.Count; i++) _endChick.Items.Add(ChickItem(PreviewChicks.Ids[i], i + 1));
        _endChick.SelectedIndex = 0;
        _endChick.SelectionChanged += (_, _) => EndChickChanged();
        ToolTip.SetTip(_preview, UiStrings.EffectMaker_PreviewHint);
        _play = Ui.IconButton(VectorIcon.Pause, UiStrings.EffectMaker_Pause, (_, _) => TogglePlay());
        var eye = Ui.Icon(VectorIcon.EyeOff, 14);
        eye.Margin = new Thickness(0, 1);
        _original = new ToggleButton
        {
            Content = eye, Margin = new Thickness(2), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        }.Tip(UiStrings.EffectMaker_ShowOriginal);
        _original.IsCheckedChanged += (_, _) => _preview.ShowOriginal = _original.On();
        _timer.Tick += (_, _) => _preview.Step();
        _preview.FramesChanged += RebuildStrip;
        _preview.IndexChanged += HighlightStrip;
        _stripScroll = new ScrollViewer
        {
            Content = _strip, Width = PreviewBox, Margin = new Thickness(0, 2),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, IsVisible = false,
        };
        _strip.Margin = new Thickness(0, 0, 0, 10); // 아래 여백: 겹쳐 뜨는 가로 스크롤 막대가 번호를 가리지 않게
        _frameCount = Ui.Num(ScriptEffectProgram.MinPreviewFrames, ScriptEffectProgram.MaxPreviewFrames, AssetPreview.PackageFrames, 64).Tip(UiStrings.EffectMaker_FrameCountTip);
        _frameCount.ValueChanged += (_, _) => FrameCountChanged();
        var frameLabel = Ui.Label(UiStrings.EffectMaker_FrameCount).Tip(UiStrings.EffectMaker_FrameCountTip);
        frameLabel.VerticalAlignment = VerticalAlignment.Center;
        frameLabel.Margin = new Thickness(10, 0, 2, 0);
        _previewMotion = Ui.IconButton(VectorIcon.Settings, UiStrings.EffectMaker_PreviewMotion, (_, _) => EditPreviewMotion());
        _previewPlacement = Ui.IconButton(VectorIcon.Crosshair, UiStrings.EffectMaker_PreviewPlacement, (_, _) => EditPreviewPlacement());
        // 재생·효과 없이 보기(아이콘 단추)와 프레임 수·미리보기 움직임·자리·피벗을 한 줄에
        var playRow = Ui.Row(_play, _original, frameLabel, _frameCount, _previewMotion, _previewPlacement);
        foreach (var child in playRow.Children) child.VerticalAlignment = VerticalAlignment.Center;
        // "미리보기" 제목 줄 오른쪽에 AI 단추: 누르면 창 오른쪽에 AI 칸이 열린다
        _aiToggle = new ToggleButton
        {
            Content = Ui.IconLabel(VectorIcon.Bot, UiStrings.EffectMakerAi_Button),
            Padding = new Thickness(8, 1),
            VerticalAlignment = VerticalAlignment.Center,
        }.Tip(UiStrings.EffectMakerAi_ButtonTip);
        _aiToggle.IsCheckedChanged += (_, _) =>
        {
            ShowAiPanel(_aiToggle.On());
            _dock?.UpdateAiButton();
        };
        AiPanelMemory.Track(_aiToggle, AiPanelMemory.EffectMaker);
        _aiToggle.HelpAt(HelpPage, anchor: "AI (right of the Preview header");
        var previewHeader = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_aiToggle, Dock.Right);
        previewHeader.Children.Add(_aiToggle);
        var previewTitle = Ui.Label(UiStrings.EffectMaker_Preview, bold: true);
        previewTitle.VerticalAlignment = VerticalAlignment.Center;
        previewHeader.Children.Add(previewTitle);
        // 미리보기 장면 줄: 메인 편집기에서 고치기·빼기, 장면 레이어 이름(아래에서 위로, 병아리 자리 포함)
        _sceneEdit = Ui.Button(VectorIcon.Pencil, UiStrings.EffectMaker_SceneEdit, (_, _) => EditScene()).Tip(UiStrings.EffectMaker_SceneEditTip);
        _sceneRemove = Ui.Button(VectorIcon.Trash, UiStrings.EffectMaker_SceneRemove, (_, _) => RemoveScene()).Tip(UiStrings.EffectMaker_SceneRemoveTip);
        var sceneTitle = Ui.Label(UiStrings.EffectMaker_Scene, bold: true);
        sceneTitle.VerticalAlignment = VerticalAlignment.Center;
        _sceneRow = new StackPanel
        {
            Spacing = 2, Margin = new Thickness(0, 6, 0, 0), IsVisible = false,
            Children = { Ui.Row(sceneTitle, Ui.InfoBadge(UiStrings.EffectMaker_SceneTip)), Ui.Row(_sceneEdit, _sceneRemove), _sceneLayers },
        }.HelpAt("screen-effect-maker-scene", anchor: "Preview scene row");
        _sceneEdit.HelpAt("screen-effect-maker-scene", anchor: "Click Edit in main editor");
        _preview.HelpAt(HelpPage, anchor: "The preview is the same image");
        _stripScroll.HelpAt(HelpPage, anchor: "The preview is the same image");
        _previewMotion.HelpAt("screen-effect-maker-preview", anchor: "Preview motion");
        _previewPlacement.HelpAt("screen-effect-maker-preview");
        var right = Ui.Stack(
            previewHeader.HelpAt(HelpPage, anchor: "The preview is the same image"),
            _preview,
            _stripScroll,
            ChickRows(),
            playRow.HelpAt(HelpPage, anchor: "Play/pause icon button"),
            _sceneRow);
        right.Width = PreviewBox + 24;
        _previewSlot = right;

        // ── 아래 줄
        _copy = Ui.Button(VectorIcon.Copy, UiStrings.Assets_CopyToPersonal, (_, _) => CopySelected()).Tip(UiStrings.Assets_CopyToPersonalTip)
            .HelpAt("screen-effect-maker-list", anchor: "Editing a received effect");
        // 효과는 고칠 때마다 저절로 저장하므로 저장 단추 대신 빨간 되돌리기(원문 고침 하나씩, Ctrl+Z와 같은 기록 — ScriptCodeEditor.UndoLimit번까지)
        _undo = Ui.Button(VectorIcon.Undo2, UiStrings.EffectMaker_Undo, (_, _) => _code.Undo())
            .Tip(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_UndoTip, ScriptCodeEditor.UndoLimit)).HelpAt(HelpPage, anchor: "steps back through source edits");
        _undo.Background = AppTheme.UnsavedBrush;
        _undo.Foreground = Brushes.White;
        if (_undo.Content is StackPanel { Children: [IconView undoIcon, ..] }) undoIcon.Foreground = Brushes.White;
        Ui.KeepFillOnHover(_undo);
        ToolTip.SetShowOnDisabled(_undo, true);
        _insert = Ui.Button(VectorIcon.Plus, UiStrings.EffectMaker_Insert, (_, _) => InsertIntoLayer()).Tip(UiStrings.EffectMaker_InsertTip).HelpAt(HelpPage, anchor: "steps back through source edits");
        _validate = Ui.Button(VectorIcon.Check, UiStrings.EffectMaker_Validate, async (_, _) => await ValidateAsync()).Tip(UiStrings.EffectMaker_ValidateTip)
            .HelpAt("screen-effect-maker-check", anchor: "Check: runs the install-time");
        _upload = Ui.Button(VectorIcon.Globe, UiStrings.EffectMaker_Upload, (_, _) => Upload()).Tip(UiStrings.EffectMaker_UploadTip).HelpAt("screen-effect-maker-check", anchor: "Upload…: saves");
        _upload.Background = AppTheme.AccentBrush;
        _upload.Foreground = Brushes.White;
        _uploadNudge = new PublishNudge(_upload, UiStrings.EffectMaker_UploadTip);
        // 상태 단추: 누르면 자세한 상태(상태 글과 오류·실행 경로·안내 줄)를 띄운다
        _statusButton = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { _statusIcon, _statusLabel } },
            Margin = new Thickness(8, 2, 2, 2),
        }.Tip(UiStrings.EffectMaker_StatusTip).HelpAt("screen-effect-maker-check", anchor: "Status button: green");
        _statusFlyout = new Flyout
        {
            Placement = PlacementMode.TopEdgeAlignedLeft,
            Content = new Border
            {
                Width = PreviewBox + 24, Padding = new Thickness(4),
                Child = new ScrollViewer { MaxHeight = 360, Content = Ui.Stack(Ui.Label(UiStrings.EffectMaker_Status, bold: true), _status, _errors) },
            },
        };
        _statusButton.Click += (_, _) => PopupMenus.Show(_statusButton, _statusFlyout);
        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var rightButtons = Ui.Row(_validate, _upload);
        DockPanel.SetDock(rightButtons, Dock.Right);
        bottom.Children.Add(rightButtons);
        bottom.Children.Add(Ui.Row(_undo, _copy, _insert, _statusButton));

        _aiHost = new SlidePanel { PanelWidth = AiPanelWidth, Padding = new Thickness(8, 0, 0, 0) };
        var columns = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(_aiHost, Dock.Right);
        DockPanel.SetDock(right, Dock.Right);
        columns.Children.Add(left);
        columns.Children.Add(_aiHost);
        columns.Children.Add(right);
        columns.Children.Add(_center);
        var root = new DockPanel { Margin = new Thickness(10) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(columns);
        // 본 창 탭 안에서도 대상 도움말(F1)이 이 화면 쪽을 찾게 창과 같은 쪽을 내용에도 붙인다. 탭으로 바꿀 때 포커스를 받아 키(Ctrl+S)가 여기로 온다.
        root.Focusable = true;
        root.HelpAt(HelpPage);
        // 기능 제작: 위 쪽 탭 = 효과(이 창의 원래 내용) · VFX(본 창이 VFX 만들기를 넣음) · 붓 모양 · 브러시 · 모양 펜 세트 · 그라데이션(차례 = MakerPage)
        _tipMaker = new BrushTipMakerView(ctx, () => DialogOwner, MainEditor);
        _tipMaker.AiChanged += () => _dock?.UpdateAiButton();
        _brushMaker = new BrushMakerView(ctx, () => DialogOwner, MainEditor);
        _brushMaker.AiChanged += () => _dock?.UpdateAiButton();
        _shapeMaker = new ShapeSetMakerView(ctx, () => DialogOwner, MainEditor);
        _gradientMaker = new GradientMakerView(ctx, () => DialogOwner, MainEditor);
        _pages.Add(UiStrings.AiMaker_Effects, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Sparkles, r, 14, b), UiStrings.AiMaker_EffectsTip);
        _pages.Add(UiStrings.Workspace_Vfx, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Flame, r, 14, b), UiStrings.Workspace_VfxTip);
        _pages.Add(UiStrings.AiMaker_BrushTips, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Grid3x3, r, 14, b), UiStrings.AiMaker_BrushTipsTip);
        _pages.Add(UiStrings.AiMaker_Brushes, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Brush, r, 14, b), UiStrings.AiMaker_BrushesTip);
        _pages.Add(UiStrings.AiMaker_ShapeSets, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Star, r, 14, b), UiStrings.AiMaker_ShapeSetsTip);
        _pages.Add(UiStrings.AiMaker_Gradients, (g, r, b) => VectorIcons.Draw(g, VectorIcon.Palette, r, 14, b), UiStrings.AiMaker_GradientsTip);
        _pages.SelectedIndex = 0;
        _pages.SelectionChanged += (_, _) => ShowPage(_pages.SelectedIndex);
        var pages = new DockPanel();
        DockPanel.SetDock(_pages, Dock.Top);
        pages.Children.Add(_pages);
        _effectsPage = root;
        _pageViews = [root, _vfxPage, _tipMaker, _brushMaker, _shapeMaker, _gradientMaker];
        foreach (var page in _pageViews) page.IsVisible = page == root;
        pages.Children.Add(new Panel { Children = { root, _vfxPage, _tipMaker, _brushMaker, _shapeMaker, _gradientMaker } });
        // 따로 뜬 창이면 VFX 쪽의 실행 취소·다시 실행을 여기서(본 창 탭 안이면 본 창의 편집 메뉴가 IWorkspaceUndo로 보냄)
        _vfxPage.KeyDown += (_, e) =>
        {
            if (_dock is not null || e.Handled || !Ui.HasCommand(e.KeyModifiers) || e.Key is not (Key.Z or Key.Y) || e.Source is TextBox || Vfx is not IWorkspaceUndo vfx) return;
            if (e.Key == Key.Y || e.KeyModifiers.HasFlag(KeyModifiers.Shift)) vfx.RedoStep();
            else vfx.UndoStep();
            e.Handled = true;
        };
        Content = _fullContent = pages;

        // ── 작게 보기(메인 편집기에서 장면을 고치는 동안): 미리보기와 크게 보기 단추만. 미리보기를 누르거나 단추를 누르면 원래 크기로
        var expand = Ui.IconButton(VectorIcon.Maximize2, UiStrings.EffectMaker_ExpandTip, (_, _) => Expand());
        var compactTitle = Ui.Label(UiStrings.EffectMaker_Preview, bold: true);
        compactTitle.VerticalAlignment = VerticalAlignment.Center;
        var compactHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(expand, Dock.Right);
        compactHeader.Children.Add(expand);
        compactHeader.Children.Add(compactTitle);
        _compactPreviewHost.Cursor = new Cursor(StandardCursorType.Hand);
        _compactPreviewHost.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            Expand();
        };
        var compact = new DockPanel { Margin = new Thickness(8) }.HelpAt("screen-effect-maker-scene", shot: "screen-effect-maker-6");
        DockPanel.SetDock(compactHeader, Dock.Top);
        compact.Children.Add(compactHeader);
        compact.Children.Add(_compactPreviewHost);
        _compactContent = compact;

        // 창에 붙이지 않고 내용에 붙인다(본 창 탭 안에 넣어도 받음)
        root.KeyDown += (_, e) =>
        {
            if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                e.Handled = true;
                // 새로 만든 효과를 손으로 저장하면(자동 저장은 아님) 올리기를 권한다
                if (Save() && _entryId is { } id && _madeHere.Contains(id) && AppAssets.Catalog.Find(id) is { } saved)
                    _uploadNudge.Saved(id, published: saved.Store is not null);
            }
        };
        _onAssetsChanged = () => Dispatcher.UIThread.Post(() =>
        {
            if (_shownId is { } id && _shownPackageId is { } packageId && _shownVersion is { } version
                && SemVersion.TryParse(version, out var previous))
            {
                var updated = AppAssets.Catalog.Find(id) ?? AppAssets.Catalog.FromPackage(packageId).FirstOrDefault();
                if (updated?.Store is { } link && link.SemanticVersion > previous) TryOpen(updated.Id);
            }
            RebuildList();
            UpdateButtons();
        });
        AppAssets.Changed += _onAssetsChanged;
        // 계정을 바꾸거나 로그인하면 "내가 올린 효과"가 달라진다(온라인 목록은 이미 받아 둠).
        _onAccountsChanged = () => Dispatcher.UIThread.Post(() =>
        {
            ShowRemote(_remote);
            if (_shownId is { } id && AppAssets.Catalog.Find(id) is { } entry)
                _entryId = AppAssets.IsMine(entry) ? id : null;
            UpdateButtons();
        });
        AppCommunity.Client.AccountsChanged += _onAccountsChanged;
        Closing += (_, e) =>
        {
            if (!_discardConfirmed && (_workspaceHost?.CloseVfxTool() == false || !ConfirmDiscard())) e.Cancel = true;
        };
        Closed += (_, _) => Shutdown();
        RebuildList();
        LoadRemote();
        UpdateButtons();
    }

    /// <summary>닫을 때 정리(창 닫힘, 또는 띄운 적 없이 본 창 탭 안에서만 쓰다 닫음). 한 번만 한다.</summary>
    private void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        AppAssets.Changed -= _onAssetsChanged;
        AppCommunity.Client.AccountsChanged -= _onAccountsChanged;
        _closing.Cancel();
        _render?.Cancel();
        _check?.Cancel();
        _timer.Stop();
        _debounce.Cancel();
        _autosave.Cancel();
        DetachScene(closeTab: true);
        _aiPanel?.Shutdown();
        _tipMaker.Shutdown();
        _brushMaker.Shutdown();
        _shapeMaker.Shutdown();
        _gradientMaker.Shutdown();
        _rules?.Close();
        s_window = null;
        _workspaceHost?.ToolClosed(MainForm.Workspace.EffectMaker, this);
    }

    // ───────────── 목록 ─────────────

    /// <summary>
    /// 목록 항목: 기본은 내 스크립트 에셋(받은 에셋의 원문을 그대로 복사한 것은 뺌), 모두 보기면 스크립트 에셋 전부.
    /// </summary>
    private IEnumerable<AssetEntry> Entries()
    {
        var all = AppAssets.Catalog.Available(AssetKinds.EffectScript);
        if (_showAll.On() == true) return all;
        var received = all.Where(e => !AppAssets.IsMine(e)).Select(e => e.Script!.Hash).ToHashSet(StringComparer.Ordinal);
        return all.Where(e => AppAssets.IsMine(e) && !(e.Author is null && e.Store is null && received.Contains(e.Script!.Hash)));
    }

    private void RebuildList()
    {
        _syncingList = true;
        _list.Items.Clear();
        foreach (var entry in Entries())
        {
            Control content;
            if (AppAssets.IsMine(entry) && entry.Store is null) content = Ui.IconLabel(VectorIcon.Code, entry.DisplayName);
            else
            {
                bool mine = AppAssets.IsMine(entry);
                var label = Ui.IconLabel(mine ? VectorIcon.Code : VectorIcon.Package, entry.DisplayName);
                Control by = entry.Author is { } author
                    ? IdentityBadge.Author(author, 20, dim: true)
                    : new TextBlock
                    {
                        Text = mine ? entry.Modified ? UiStrings.EffectMaker_UploadedModified : UiStrings.EffectMaker_Uploaded : "",
                        Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center,
                    };
                content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { label, by } };
            }
            var item = new ListBoxItem { Content = content, Tag = entry.Id };
            // 웹에 올라간 것과 다르면(새 버전이 있음·올린 새 버전이 아직 없음·받거나 올린 뒤 고침) 이름을 주황색으로, 까닭은 풍선 도움말로.
            if (WebDifference(entry) is { } difference)
            {
                var name = content is StackPanel { Children: [StackPanel inner, ..] } ? inner : content;
                name.SetValue(Avalonia.Controls.Documents.TextElement.ForegroundProperty, AppTheme.WarningBrush);
                ToolTip.SetTip(item, difference);
            }
            _list.Items.Add(item);
        }
        // 올렸지만 이 컴퓨터에 없는 효과: 회색 줄 + 오른쪽 내려받기 단추(누르면 설치하고 연다).
        foreach (var upload in _uploads)
        {
            if (AppAssets.Catalog.FromPackage(upload.Id).Count > 0) continue;
            var download = Ui.IconButton(VectorIcon.Download, UiStrings.EffectMaker_DownloadUploadedTip, (_, _) => DownloadUpload(upload), size: 13);
            download.IsEnabled = _downloadingId is null;
            download.Padding = new Thickness(5, 2);
            download.MinHeight = 0;
            download.VerticalAlignment = VerticalAlignment.Center;
            var label = Ui.IconLabel(VectorIcon.Package, upload.DisplayName);
            label.VerticalAlignment = VerticalAlignment.Center;
            var row = new DockPanel { Opacity = _downloadingId == upload.Id ? 0.8 : 0.5 }.HelpAt("screen-effect-maker-list", anchor: "Effects published with the current account that aren't");
            DockPanel.SetDock(download, Dock.Right);
            row.Children.Add(download);
            row.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6, Children = { label, IdentityBadge.Author(upload.Author, 20, dim: true) },
            });
            ToolTip.SetTip(row, UiStrings.EffectMaker_DownloadUploadedTip);
            _list.Items.Add(new ListBoxItem { Content = row, Tag = upload, HorizontalContentAlignment = HorizontalAlignment.Stretch });
        }
        SelectInList(_shownId);
        UpdateAuthorIdentity();
        _syncingList = false;
    }

    /// <summary>
    /// 웹(온라인 목록)에 올라간 것과 이 컴퓨터의 효과가 다른 까닭(목록 이름을 주황색으로, 풍선 도움말). 같거나 온라인 목록에 없으면(올리지 않음·목록을 못 받음) null.
    /// 버전이 다르면 두 버전을(온라인이 새것 = 업데이트할 수 있음, 이 컴퓨터가 새것 = 올린 새 버전이 아직 목록에 없음), 받거나 올린 뒤 고쳤으면 그것을 적는다.
    /// </summary>
    private string? WebDifference(AssetEntry entry)
    {
        if (entry.Store is not { } store || !_remoteById.TryGetValue(store.PackageId, out var web)) return null;
        var reasons = new List<string>(2);
        if (web.SemanticVersion > store.SemanticVersion)
            reasons.Add(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_WebNewer, web.Version, store.Version));
        else if (web.SemanticVersion < store.SemanticVersion)
            reasons.Add(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_WebOlder, web.Version, store.Version));
        if (entry.Modified) reasons.Add(UiStrings.EffectMaker_WebModified);
        return reasons.Count == 0 ? null : string.Join("\n", reasons);
    }

    /// <summary>
    /// 온라인 목록을 읽는다: 앱이 함께 쓰는 상점 업데이트 목록(<see cref="StoreUpdates.Snapshot"/> — 받아 둔 목록)으로 보이고, 마지막 확인에서 하루가 지났을 때만
    /// 목록을 새로 받아 다시 보인다(<see cref="StoreUpdates.CheckAsync"/> — 받지 못하면 받아 둔 목록 그대로).
    /// 웹과 다른 효과 표시와 이 계정으로 올렸지만 이 컴퓨터에 없는 효과 줄에 쓴다.
    /// </summary>
    private async void LoadRemote()
    {
        ShowRemote(StoreUpdates.Snapshot);
        if (!StoreUpdates.IsDue) return;
        try
        {
            ShowRemote(await StoreUpdates.CheckAsync(force: false, _closing.Token));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ShowRemote(RemoteCatalogSnapshot snapshot)
    {
        if (_closing.IsCancellationRequested) return;
        _remote = snapshot;
        _remoteById = snapshot.Packages.ToDictionary(e => e.Id, StringComparer.Ordinal);
        string? handle = AppAssets.MyHandle;
        _uploads = handle is null ? [] : snapshot.Packages
            .Where(e => e.Author.Id == handle && e.Kinds.ContainsKey(AssetKinds.EffectScript))
            .OrderBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        RebuildList();
    }

    /// <summary>올린 효과를 내려받아 설치하고(온라인 목록의 크기·SHA-256 확인) 연다(저장하지 않은 고침이 있으면 먼저 물음).</summary>
    private async void DownloadUpload(RemoteCatalogEntry entry)
    {
        if (_downloadingId is not null) return;
        if (entry.IncompatibleReason(AppAssets.Options.AppVersion) is { } reason)
        {
            Ui.Warn(DialogOwner, reason, UiStrings.EffectMaker_Title);
            return;
        }
        _downloadingId = entry.Id;
        RebuildList();
        IReadOnlyList<AssetEntry>? installed;
        try
        {
            installed = await AppAssets.InstallRemoteAsync(DialogOwner, entry, null, _closing.Token);
        }
        finally
        {
            _downloadingId = null;
        }
        if (_closing.IsCancellationRequested) return;
        RebuildList();
        if (installed?.FirstOrDefault(e => e.Kind == AssetKinds.EffectScript) is { } script && ConfirmDiscard()) TryOpen(script.Id);
    }

    /// <summary>목록에서 효과 <paramref name="id"/>의 줄(없거나 null이면 null). 올렸지만 이 컴퓨터에 없는 효과 줄은 Tag가 <see cref="RemoteCatalogEntry"/>라 건너뛴다.</summary>
    private ListBoxItem? ListItem(string? id)
        => id is null ? null : _list.Items.OfType<ListBoxItem>().FirstOrDefault(item => item.Tag is string tag && tag == id);

    private void SelectInList(string? id)
    {
        bool was = _syncingList;
        _syncingList = true;
        _list.SelectedItem = ListItem(id);
        _syncingList = was;
    }

    private void OnListSelection()
    {
        if (_syncingList) return;
        // 올렸지만 이 컴퓨터에 없는 효과 줄은 열 수 없다(오른쪽 단추로 내려받음) — 고른 것을 되돌린다.
        if (_list.SelectedItem is ListBoxItem { Tag: RemoteCatalogEntry })
        {
            SelectInList(_shownId);
            return;
        }
        if (_list.SelectedItem is not ListBoxItem { Tag: string id } || id == _shownId) return;
        if (!ConfirmDiscard())
        {
            SelectInList(_shownId);
            return;
        }
        TryOpen(id);
    }

    private ContextMenu ListMenu()
    {
        var delete = new MenuItem { Header = UiStrings.EffectMaker_Delete, Icon = Ui.Icon(VectorIcon.Trash, 14) };
        delete.Click += (_, _) => DeleteSelected();
        var manager = new MenuItem { Header = UiStrings.EffectPreset_ShowInManager, Icon = Ui.Icon(VectorIcon.Package, 14) };
        manager.Click += (_, _) =>
        {
            if (_list.SelectedItem is ListBoxItem { Tag: string id }) AssetManagerWindow.Open(DialogOwner, null, id);
        };
        var revert = new MenuItem { Header = UiStrings.EffectMaker_RevertToOriginal, Icon = Ui.Icon(VectorIcon.Undo2, 14) };
        revert.Click += (_, _) => RevertSelected();
        var menu = new ContextMenu { Items = { delete, revert, manager } };
        menu.Opening += (_, _) =>
        {
            var entry = _list.SelectedItem is ListBoxItem { Tag: string id } ? AppAssets.Catalog.Find(id) : null;
            // 받은 에셋은 여기서 지우지 않는다(에셋 관리자에서)
            delete.IsEnabled = entry is not null && AppAssets.IsMine(entry);
            // 원본으로 되돌리기는 상점 최신 버전과 다른 상점 효과에만(직접 만든 것·원본 그대로인 것은 숨김), 무언가 내려받는 동안은 끔
            revert.IsVisible = entry is not null && RevertTarget(entry) is not null;
            revert.IsEnabled = _downloadingId is null;
        };
        return menu;
    }

    /// <summary>
    /// <paramref name="entry"/>를 되돌릴 원본(온라인 목록의 최신 버전 줄). 원본과 같은지는 목록 표시(<see cref="WebDifference"/>)와 같은 기준이다:
    /// 최신 버전이 받은(올린) 버전보다 새것이거나, 같은 버전인데 받거나 올린 뒤 고쳤으면(<see cref="AssetEntry.Modified"/>) 다르다.
    /// 스크립트가 아니거나 상점 연결이 없거나(직접 만든 것·복사본), 온라인 목록에 없거나(목록을 못 받음), 이 컴퓨터가 더 새 버전이면(올린 새 버전이 아직 목록에 없음 — 원본을 모름) null.
    /// </summary>
    private RemoteCatalogEntry? RevertTarget(AssetEntry entry)
    {
        if (entry.Script is null || entry.Store is not { } store || !_remoteById.TryGetValue(store.PackageId, out var web)) return null;
        int order = web.SemanticVersion.CompareTo(store.SemanticVersion);
        return order > 0 || (order == 0 && entry.Modified) ? web : null;
    }

    /// <summary>
    /// 고른 상점 효과를 원본(온라인 목록의 최신 버전)으로 되돌린다(이름을 넣어 묻고, 열어 둔 효과면 저장하지 않은 고침도 물음 — 전환과 같이).
    /// 받는 동안 다른 내려받기는 끄고, 끝나면 목록을 다시 그리며 열어 둔 효과면 저장소의 지금 원문으로 다시 연다. 받기·설치 실패는 <see cref="AppAssets.RevertScriptToRemoteAsync"/>가 알린다.
    /// </summary>
    private async void RevertSelected()
    {
        if (_downloadingId is not null || _list.SelectedItem is not ListBoxItem { Tag: string id } || AppAssets.Catalog.Find(id) is not { } entry
            || RevertTarget(entry) is not { } web) return;
        if (web.IncompatibleReason(AppAssets.Options.AppVersion) is { } reason)
        {
            Ui.Warn(DialogOwner, reason, UiStrings.EffectMaker_Title);
            return;
        }
        if (Ui.Ask(DialogOwner, string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_RevertQuestion, entry.DisplayName, web.Version), UiStrings.EffectMaker_Title,
                MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return;
        if (id == _shownId && !ConfirmDiscard()) return;
        _downloadingId = web.Id;
        RebuildList();
        AssetEntry? reverted;
        try
        {
            reverted = await AppAssets.RevertScriptToRemoteAsync(DialogOwner, entry, web, _closing.Token);
        }
        finally
        {
            _downloadingId = null;
        }
        if (_closing.IsCancellationRequested) return;
        RebuildList();
        // 받는 동안 다시 고쳤으면 그대로 둔다(버리지 않음). 실패했어도 다시 연다 — 저장하지 않은 고침을 버렸으면 편집기를 저장된 원문으로.
        if (id == _shownId && !Dirty) TryOpen(reverted?.Id ?? id);
        UpdateButtons();
    }

    private void DeleteSelected()
    {
        if (_list.SelectedItem is not ListBoxItem { Tag: string id } || AppAssets.Catalog.Find(id) is not { } entry || !AppAssets.IsMine(entry)) return;
        if (Ui.Ask(DialogOwner, string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_DeleteQuestion, entry.DisplayName), UiStrings.EffectMaker_Title,
                MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return;
        if (!AppAssets.Try(DialogOwner, () => AppAssets.Store.Remove(id), UiStrings.EffectMaker_SaveError)) return;
        if (id == _shownId) CloseScript();
    }

    /// <summary>
    /// 스크립트 효과를 연다(저장하지 않은 고침은 부르는 쪽이 이미 확인함). 남의 에셋은 읽기 전용이며 명시적으로 복사해야 편집할 수 있다.
    /// 목록에 보이지 않는 항목(모두 보기를 끈 채 복사본·받은 효과를 열 때)이면 모두 보기를 켠다.
    /// </summary>
    private void TryOpen(string id)
    {
        if (AppAssets.Catalog.Find(id) is not { Data: ScriptAsset script } entry) return;
        _shownId = id;
        _entryId = AppAssets.IsMine(entry) ? id : null;
        Load(script.Source, saved: true, script.Scene);
        UpdateAuthorIdentity();
        (_shownVersion, _shownPackageId) = (entry.Store?.Version, entry.Store?.PackageId);
        if (ListItem(id) is null) _showAll.IsChecked = true;
        SelectInList(id);
    }
    private void CopySelected()
    {
        if (!Foreign || AppAssets.Catalog.Find(_shownId!) is not { } entry) return;
        if (AppAssets.CopyAsMine(DialogOwner, entry) is { } copy) TryOpen(copy.Id);
    }


    // ───────────── 새로 만들기·불러오기 ─────────────

    private void NewScript(string source)
    {
        if (!ConfirmDiscard()) return;
        _shownId = null;
        _entryId = null;
        Load(source, saved: false);
        UpdateAuthorIdentity();
        SelectInList(null);
    }

    private void OpenScriptFile()
    {
        var path = Ui.OpenFile(DialogOwner, UiStrings.ScriptEffect_OpenFileTitle, null, new FileFilter(UiStrings.ScriptEffect_FileFilter, "*.js"));
        if (path is null) return;
        try
        {
            NewScript(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(DialogOwner, UiStrings.FormatScriptEffect_ReadError(message: ex.Message));
        }
    }

    /// <summary>
    /// 원문을 연다. <paramref name="saved"/>면 그 원문(과 미리보기 장면 <paramref name="scene"/>)을 저장한 상태로 본다(목록에서 연 것), 아니면 새 효과(저장 전).
    /// 고치던 장면 탭은 닫는다.
    /// </summary>
    private void Load(string source, bool saved, PreviewScene? scene = null, bool parseNow = false)
    {
        _loading = true;
        DropCheck();
        DetachScene(closeTab: true);
        Expand();
        _source = ScriptEffectProgram.NormalizeSource(source);
        _code.Text = _source;
        _previewValues.Clear();
        _previewGradients.Clear();
        _previewCommon = default;
        _program = null;
        _parsedSource = null;
        _loading = false;
        _savedSource = saved || source == ScriptTemplates.Starter ? _source : null;
        _scene = scene;
        _savedScene = saved ? scene : null;
        _readsLayers = false;
        _open = true;
        _center.Content = _scriptPanel;
        UpdateButtons();
        Rerender(parseNow);
    }

    /// <summary>열어 둔 스크립트를 닫고 빈 화면으로(지운 스크립트를 보고 있었을 때).</summary>
    private void CloseScript()
    {
        _open = false;
        _shownId = null;
        _entryId = null;
        _shownVersion = _shownPackageId = null;
        _savedSource = null;
        _render?.Cancel();
        DropCheck();
        DetachScene(closeTab: true);
        _scene = _savedScene = null;
        _readsLayers = false;
        _center.Content = _emptyPanel;
        _preview.SetFrames([], null);
        SetStatus("");
        ClearStatusLines();
        UpdateAuthorIdentity();
        SetInfo(null);
        SelectInList(null);
        UpdateSceneRow();
        UpdateButtons();
    }

    /// <summary>게시된 효과만 게시자 그림을 쓰고, 로컬 효과는 출처와 기본 사람 그림을 보인다.</summary>
    private void UpdateAuthorIdentity()
    {
        _authorBadge.IsVisible = _open;
        if (!_open)
        {
            _authorBadge.Content = null;
            return;
        }
        var entry = _shownId is { } id ? AppAssets.Catalog.Find(id) : null;
        var author = entry?.Store is not null ? entry.Author : null;
        _authorBadge.Content = IdentityBadge.Author(author, 18,
            fallback: entry?.Store is not null ? UiStrings.EffectMaker_Uploaded : UiStrings.Assets_SourceLocal, dim: true, maxWidth: 113);
    }

    private void UpdateButtons()
    {
        bool editable = _open && !Foreign;
        _code.IsReadOnly = !editable;
        _undo.IsEnabled = _code.CanUndo;
        _copy.IsVisible = Foreign;
        _insert.IsEnabled = _open && _ctx.Project is not null;
        _validate.IsEnabled = _open;
        _upload.IsEnabled = editable;
        _title.IsEnabled = _description.IsEnabled = _tags.IsEnabled = editable;
        _frameCount.IsEnabled = _languages.IsEnabled = _previewMotion.IsEnabled = _previewPlacement.IsEnabled = editable && _program is not null;
        _chick.IsEnabled = _endChick.IsEnabled = editable;
        ToolTip.SetTip(_previewMotion, _program is { } shown
            ? UiStrings.FormatEffectMaker_PreviewMotionTip(motion: PreviewMotionDialog.Describe(shown.PreviewMotion))
            : UiStrings.EffectMaker_PreviewMotion);
        ToolTip.SetTip(_previewPlacement, _program is { } placed
            ? UiStrings.FormatEffectMaker_PreviewPlacementTip(placement: PreviewPlacementDialog.Describe(placed.PreviewPlacement))
            : UiStrings.EffectMaker_PreviewPlacement);
        _statusButton.IsEnabled = _open;
        UpdateValueButtons();
        _sceneEdit.IsEnabled = editable;
        _sceneRemove.IsEnabled = editable && _scene is not null;
        _aiToggle.IsEnabled = editable;
        _dock?.UpdateAiButton();
        UpdateStatusButton();
        Title = _open ? string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_TitleWith, CurrentName() + (Dirty ? " *" : "")) : UiStrings.EffectMaker_Title;
    }

    /// <summary>"초기화"·"기본값으로"는 미리보기 설정 값·공통 값·그라데이션이 원문의 기본값과 하나라도 다를 때만 켠다("기본값으로"는 받은 효과에서 끔).</summary>
    private void UpdateValueButtons()
    {
        bool differs = _open && _program is { } program && program.NormalizeSettings(_previewValues) is var values
                       && (program.Settings.Any(s => !ScriptSetting.SameValue(values[s.Key], s.Default)) || CommonDiffers(program, PreviewEffect(program))
                           || _previewGradients.Count > 0);
        _setDefaults.IsEnabled = differs && !Foreign;
        _resetValues.IsEnabled = differs;
    }

    /// <summary>미리보기 효과의 공통 값이 원문 선언의 처음 값과 다른지.</summary>
    private static bool CommonDiffers(ScriptEffectProgram program, ScriptEffect effect)
        => effect.Easing != program.Easing || effect.Repeat != program.Repeat || effect.RepeatCount != program.RepeatCount || effect.MovePivot != program.MovePivot;

    /// <summary>창 제목·묻는 글에 보일 이름: 화면 언어의 번역(없으면 선언의 <c>name</c>).</summary>
    private string CurrentName() => _program?.NameFor(CultureInfo.CurrentUICulture) ?? UiStrings.ScriptEffect_Name;

    private void Edited()
    {
        if (_loading) return;
        _source = _code.Text;
        DropCheck(); // 원문이 바뀌면 검증 결과는 낡음
        UpdateButtons();
        _debounce.Restart();
    }

    /// <summary>검증(진행 중이거나 보이는 결과)을 버린다. 다음 다시 그리기가 상태 칸을 채운다.</summary>
    private void DropCheck()
    {
        _check?.Cancel();
        _check = null;
    }

    // ───────────── 제목·설명 ─────────────

    /// <summary>
    /// 제목·설명 칸을 고치면 원문 선언의 그 값을 고친다(편집기는 달라진 곳만 바뀜). 선언을 찾지 못하는 원문이면 원문 오류를 보인다.
    /// 화면 언어가 선언의 기본 언어(<c>language</c>)와 다르면 기본 값 대신 그 언어의 번역(<c>translations[화면 언어]</c>)을 고친다 — 비우면 그 번역 값을 뺀다.
    /// 칸 값이 지금 선언과 같으면 아무것도 하지 않는다 — 글 상자의 TextChanged는 값을 넣은 뒤 늦게 올 수 있어(<see cref="SetInfo"/>가 넣은 값),
    /// 그때 원문을 다시 쓰면 따옴표 모양만 바뀌어도 고친 것으로 보인다.
    /// </summary>
    private void InfoEdited(string key, string? value)
    {
        if (_syncingInfo || _loading || !_open || Foreign) return;
        if (_program is not null && value == InfoValue(_program, _infoLanguage, key)) return;
        string? edited = _infoLanguage is { } language
            ? ScriptDeclarationEdit.SetTranslationField(_source, language, key, value)
            : ScriptDeclarationEdit.SetString(_source, key, value);
        if (edited is null)
        {
            SetStatus(UiStrings.EffectMaker_FixSourceFirst, problem: true);
            return;
        }
        _code.Replace(edited); // TextChanged → Edited → 다시 그리기
    }

    /// <summary>선언에서 제목·설명 칸이 보이는 값: <paramref name="language"/>가 null이면 기본 name·description, 아니면 그 언어 번역(없으면 null).</summary>
    private static string? InfoValue(ScriptEffectProgram program, string? language, string key)
    {
        if (language is null) return key == "name" ? program.Name.Trim() : program.Description;
        if (!program.Translations.TryGetValue(language, out var translation)) return null;
        return key == "name" ? translation.Name : translation.Description;
    }

    /// <summary>
    /// 해석한 선언 값을 제목·설명·태그 칸에 보인다(그 칸에서 치는 중이면 건드리지 않음 — 커서가 튀지 않게). 화면 언어가 기본 언어와 다르면
    /// 그 언어 번역을 보이고(없으면 빈 칸 — 흐린 글로 기본 값), 칸 이름 옆에 고치는 언어를 적는다. <paramref name="program"/>이 null이면 비운다.
    /// </summary>
    private void SetInfo(ScriptEffectProgram? program)
    {
        _syncingInfo = true;
        _infoLanguage = program is null ? null : ScriptTranslations.EditLanguage(program.Language, program.Translations, CultureInfo.CurrentUICulture);
        string? name = program is null ? null : InfoValue(program, _infoLanguage, "name");
        string? description = program is null ? null : InfoValue(program, _infoLanguage, "description");
        if (!_title.IsFocused && (_title.Text ?? "") != (name ?? "")) _title.Text = name ?? "";
        if (!_description.IsFocused && (_description.Text ?? "") != (description ?? "")) _description.Text = description ?? "";
        bool translating = _infoLanguage is not null;
        _title.Watermark = translating ? program!.Name : UiStrings.EffectMaker_TitleHint;
        _description.Watermark = translating && program!.Description is { Length: > 0 } baseDescription ? baseDescription : UiStrings.EffectMaker_DescriptionHint;
        // 고치는 언어는 늘 적는다: 번역이면 그 언어, 선언 값이면 선언의 language(없으면 "기본(언어 미지정)").
        string? caption = program is null ? null
            : (_infoLanguage ?? program.Language) is { } code ? LanguagePicker.NativeName(code) : UiStrings.EffectMaker_BaseLanguageUnknown;
        foreach (var label in new[] { _titleLanguage, _descriptionLanguage })
        {
            label.Text = caption ?? "";
            label.IsVisible = caption is not null;
        }
        if (!_tags.IsKeyboardFocusWithin) _tags.SetTags(program?.Tags ?? []);
        _syncingInfo = false;
    }

    /// <summary>태그 칩을 바꾸면 선언의 <c>tags</c>를 고친다(규칙에 맞지 않는 태그가 있으면 칩 아래 까닭만 보이고 원문은 그대로).</summary>
    private void TagsEdited()
    {
        if (_syncingInfo || _loading || !_open || Foreign || !_tags.IsValid) return;
        if (_program is not null && _program.Tags.SequenceEqual(_tags.Tags)) return;
        if (ScriptDeclarationEdit.SetTags(_source, _tags.Tags) is not { } edited)
        {
            SetStatus(UiStrings.EffectMaker_FixSourceFirst, problem: true);
            return;
        }
        _code.Replace(edited);
    }

    /// <summary>정보 칸 이름 줄: 이름 + 고치는 언어(작은 흐린 글).</summary>
    private static Control InfoLabel(string text, TextBlock language)
    {
        var label = Ui.Label(text);
        label.VerticalAlignment = language.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Row(label, language);
    }

    private static TextBlock LanguageCaption() => new()
    {
        Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, Margin = new Thickness(4, 0, 0, 0), IsVisible = false,
    };

    // ───────────── 미리보기 ─────────────

    /// <summary>미리보기에 그릴 효과(해석이 되면 미리보기 설정 값·그라데이션의 스크립트 효과 하나). 그릴 것이 없으면 빈 목록.</summary>
    internal IReadOnlyList<LayerEffect> PreviewEffects()
    {
        if (!_open || _program is null) return [];
        return [PreviewEffect(_program) with { ScriptHash = ScriptLibrary.Add(_source) }];
    }

    /// <summary><paramref name="program"/>으로 만든 미리보기 설정 값·그라데이션·공통 값의 새 효과(고르지 않은 값은 선언의 처음 값).</summary>
    private ScriptEffect PreviewEffect(ScriptEffectProgram program)
    {
        var effect = program.CreateEffect(_previewValues);
        return effect with
        {
            ColorGradients = PreviewGradients(program),
            Easing = _previewCommon.Easing ?? effect.Easing,
            Repeat = _previewCommon.Repeat ?? effect.Repeat,
            RepeatCount = _previewCommon.RepeatCount ?? effect.RepeatCount,
            MovePivot = _previewCommon.MovePivot ?? effect.MovePivot,
        };
    }

    /// <summary>미리보기 그라데이션: 선언의 <c>gradients</c>에 고른 슬롯(<see cref="_previewGradients"/>)을 덮은 것.</summary>
    private IReadOnlyDictionary<string, EffectColorGradient> PreviewGradients(ScriptEffectProgram program)
    {
        if (_previewGradients.Count == 0) return program.DefaultGradients;
        var gradients = new Dictionary<string, EffectColorGradient>(program.DefaultGradients, StringComparer.Ordinal);
        foreach (var (slot, gradient) in _previewGradients)
        {
            if (gradient is null) gradients.Remove(slot);
            else gradients[slot] = gradient;
        }
        return gradients;
    }

    /// <summary>
    /// 미리보기 설정 칸의 고치기(오른쪽 독과 같은 줄 — <see cref="LayerEffectsDialog.AddScriptEffectRows"/>): 미리보기 효과에 <paramref name="change"/>를 입혀
    /// 바뀐 설정 값·그라데이션·공통 값을 미리보기 값으로 옮기고 잠시 뒤 다시 그린다.
    /// </summary>
    private void ChangePreview(Func<LayerEffect, LayerEffect> change)
    {
        if (_program is not { } program || change(PreviewEffect(program)) is not ScriptEffect after) return;
        var before = program.NormalizeSettings(_previewValues);
        var now = program.NormalizeSettings(after.Settings);
        // 고친 키만 넣는다(나머지는 원문 기본값을 그대로 따름)
        foreach (var setting in program.Settings)
            if (!ScriptSetting.SameValue(before[setting.Key], now[setting.Key])) _previewValues[setting.Key] = now[setting.Key];
        // 선언과 다른 슬롯만 넣는다(선언에 있는데 빠진 슬롯 = 단색으로 고름)
        _previewGradients.Clear();
        foreach (var (slot, gradient) in after.ColorGradients)
            if (!program.DefaultGradients.TryGetValue(slot, out var declared) || !declared.Equals(gradient)) _previewGradients[slot] = gradient;
        foreach (var slot in program.DefaultGradients.Keys)
            if (!after.ColorGradients.ContainsKey(slot)) _previewGradients[slot] = null;
        _previewCommon = (Unless(after.Easing, program.Easing), Unless(after.Repeat, program.Repeat), Unless(after.RepeatCount, program.RepeatCount),
            Unless(after.MovePivot, program.MovePivot));
        UpdateValueButtons();
        _debounce.Restart();
    }

    /// <summary>선언 값과 같으면 null(선언을 따름), 다르면 그 값.</summary>
    private static T? Unless<T>(T value, T declared) where T : struct => EqualityComparer<T>.Default.Equals(value, declared) ? null : value;

    /// <summary>
    /// 원문을 해석하고 미리보기 칸들을 작업 스레드에서 다시 그린다(미리보기 장면이 있으면 장면 위에서). 앞 계산은 취소한다.
    /// 해석(Jint로 맨 위 실행)도 작업 스레드에서 하고 끝나면 화면 스레드에서 칸을 맞춘다. <paramref name="parseNow"/>면 화면 스레드에서 바로 해석한다
    /// (AI 도구가 돌아오자마자 새 원문의 미리보기 효과를 읽음).
    /// </summary>
    private void Rerender(bool parseNow = false)
    {
        _render?.Cancel();
        // 검증 결과를 보이는 중이면(원문은 그대로 — 원문이 바뀌면 DropCheck) 상태 칸은 두고 그림만 다시 그린다
        bool report = _check is null;
        if (report) ClearStatusLines();
        if (!_open) return;
        var cancel = new CancellationTokenSource();
        _render = cancel;
        string source = _source;
        if (parseNow)
        {
            RenderParsed(source, ScriptEffectProgram.Parse(source), report, cancel);
            return;
        }
        Task.Run(() =>
        {
            var parsed = ScriptEffectProgram.Parse(source);
            // 미리보기 효과가 해시로 찾을 원문(원문 읽기도 문법 트리를 만든다)
            if (parsed.Success) ScriptLibrary.Add(source);
            return parsed;
        }, cancel.Token).ContinueWith(task =>
        {
            // 그 사이 원문이 바뀌었으면 고침이 다시 그리기를 다시 부른다
            if (cancel.IsCancellationRequested || task.IsCanceled || !ReferenceEquals(_render, cancel) || !_open || _source != source) return;
            if (task.IsFaulted)
            {
                if (_check is null)
                    SetStatus(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_RenderFailed, task.Exception!.GetBaseException().Message), problem: true);
                return;
            }
            // 해석하는 동안 검증이 시작됐으면 상태 칸은 검증 것
            RenderParsed(source, task.Result, report && _check is null, cancel);
            // 해석이 자동 저장 대기보다 늦게 끝나면 자동 저장은 앞 해석(오류면 _program 없음)을 보고 그냥 지나갔으므로 다시 잡는다
            if (task.Result.Success && Dirty) _autosave.Restart();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>원문 <paramref name="source"/>의 해석 결과로 칸을 맞추고 미리보기 칸들을 작업 스레드에서 그린다(<paramref name="cancel"/>은 이 다시 그리기의 것).</summary>
    private void RenderParsed(string source, ScriptParseResult parsed, bool report, CancellationTokenSource cancel)
    {
        ParseScript(source, parsed, report);
        var effects = PreviewEffects();
        if (effects.Count == 0)
        {
            _preview.SetFrames([], null);
            UpdateSceneRow();
            return;
        }
        // 다른 레이어를 읽는 스크립트면 장면 줄을 보인다(장면이 없어도 만들 수 있게)
        _readsLayers = ScriptLibrary.InfoOf(((ScriptEffect)effects[0]).ScriptHash) is { ReadsOtherLayers: true };
        UpdateSceneRow();
        var chickId = _program!.PreviewChick;
        var endId = _program.PreviewEndChick;
        var program = _program;
        var motion = program.PreviewMotion;
        var placement = program.PreviewPlacement;
        var scene = _scene;
        int steps = program.PreviewFrames;
        var values = new Dictionary<string, object>(_previewValues, StringComparer.Ordinal);
        if (report) SetStatus(UiStrings.EffectMaker_Rendering, busy: true);
        Task.Run(() =>
        {
            var chick = PreviewChicks.Load(chickId);
            var end = AssetPreview.EndChick(endId);
            ScriptError? runError = null;
            double? msPerFrame = null;
            // 빠른 경로 판정(첫 읽기에 변환·컴파일)을 먼저 해 두어 아래 시간에 컴파일이 섞이지 않게 한다
            var path = program.ExecutionPath;
            var frames = new List<PixelImage>();
            PixelImage original;
            Rectangle? canvas = null;
            if (scene is not null)
            {
                // 장면 위: 병아리 레이어에 효과를 입혀 장면 레이어와 함께 그린다. 실행 오류·시간은 같은 img·ctx(레이어 포함)로 직접 돌려 본다
                var render = new PreviewSceneRender(scene, effects, chick, steps, end, motion, placement);
                var probe = render.Probe(program, values, steps / 2, cancel.Token);
                if (ProbeError(probe) is { } error) runError = error;
                else msPerFrame = probe.Elapsed.TotalMilliseconds;
                for (int step = 0; step < steps && !cancel.IsCancellationRequested; step++)
                    frames.Add(render.Render(step));
                original = render.Original(0);
            }
            else
            {
                // 실행 오류·시간은 효과를 거치지 않고 직접 한 번 돌려 본다(효과 렌더러는 오류를 삼키고 효과를 건너뛴다). 원본·다른 프레임 원본은 미리보기와 같다
                var (sample, context) = AssetPreview.ScriptFrame(chick, end, motion, steps / 2, steps, placement);
                var probe = sample.Clone();
                var watch = Stopwatch.StartNew();
                try
                {
                    program.Render(probe, new Rectangle(0, 0, probe.Width, probe.Height), context, values, cancel.Token);
                    msPerFrame = watch.Elapsed.TotalMilliseconds;
                }
                catch (ScriptEffectException ex)
                {
                    runError = ex.Error;
                }
                for (int step = 0; step < steps && !cancel.IsCancellationRequested; step++)
                    frames.Add(AssetPreview.Render(effects, chick, step, steps, end, motion, placement));
                original = AssetPreview.Original(effects, chick, 0, steps, end, motion, placement);
                // 레이어에 넣으면 병아리 캔버스 밖은 잘릴 부분이라 효과 창처럼 흐리게 보인다(장면은 이미 장면 캔버스로 잘림)
                canvas = AssetPreview.Canvas(effects, chick, steps, end, motion, placement);
            }
            return (frames, original, canvas, runError, msPerFrame, path);
        }, cancel.Token).ContinueWith(task =>
        {
            if (cancel.IsCancellationRequested || task.IsCanceled || !ReferenceEquals(_render, cancel)) return;
            if (task.IsFaulted)
            {
                // 그리기 자체가 실패함(장면 렌더 등): 앞 그림은 두고 까닭을 보인다
                if (_check is null)
                    SetStatus(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_RenderFailed, task.Exception!.GetBaseException().Message), problem: true);
                return;
            }
            var (frames, original, canvas, runError, ms, path) = task.Result;
            _preview.SetFrames(frames, original, canvas);
            if (_check is not null) return;
            SetStatus(runError is not null ? UiStrings.EffectMaker_RunFailed
                : ms is { } t ? string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_FrameTime, t.ToString("0.00", CultureInfo.CurrentCulture))
                : UiStrings.EffectMaker_Ready, problem: runError is not null);
            AddPath(path);
            if (runError is not null)
            {
                AddError(runError, null);
                _code.SetErrors([runError]);
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>장면 진단(<see cref="PreviewSceneRender.Probe"/>)의 실행 오류(없으면 null). 스크립트 오류가 아닌 예외는 실행 오류 하나로 본다.</summary>
    internal static ScriptError? ProbeError(ScriptProbeResult probe) => probe.Error switch
    {
        null => null,
        ScriptEffectException e => e.Error,
        var other => new ScriptError(ScriptErrorKind.Runtime, other.Message, 0, 0),
    };

    /// <summary>
    /// 실행 경로 줄: 빠른 경로(변환해 컴파일한 코드)인지, Jint로 도는지와 그 까닭(누르면 그 줄로). 작성자가 빠른 경로에 맞게 고칠 수 있게 보인다(설계 8장).
    /// </summary>
    private void AddPath(ScriptExecutionPath path)
    {
        var text = new SelectableTextBlock
        {
            Text = path.Compiled ? UiStrings.EffectMaker_PathFast
                : path.Line > 0 ? string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_PathJintAt, path.Line, path.Reason)
                : string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_PathJint, path.Reason),
            TextWrapping = TextWrapping.Wrap,
            Foreground = path.Compiled ? AppTheme.DimTextBrush : AppTheme.WarningBrush,
            MaxWidth = PreviewBox,
        };
        ToolTip.SetTip(text, UiStrings.EffectMaker_PathTip);
        if (!path.Compiled && path.Line > 0)
        {
            text.Cursor = new Cursor(StandardCursorType.Hand);
            text.PointerPressed += (_, _) => GoToSource(path.Line, Math.Max(1, path.Column));
        }
        // Jint로 도는 것은 경고(상태 단추 노랑)
        if (!path.Compiled) _warningCount++;
        _errors.Children.Add(text);
        UpdateStatusButton();
    }

    /// <summary>원문 <paramref name="source"/>의 해석 결과로(<paramref name="report"/>면 오류를 상태 칸에 보이고) 되면 제목·설명·병아리·프레임 수·설정 칸을 맞춘다.</summary>
    private void ParseScript(string source, ScriptParseResult parsed, bool report)
    {
        if (report)
        {
            _code.SetErrors(parsed.Errors);
            foreach (var error in parsed.Errors) AddError(error, null);
        }
        if (!parsed.Success)
        {
            if (report) SetStatus(UiStrings.EffectMaker_ParseFailed, problem: true);
            _program = null;
            _parsedSource = null;
            _preview.SetFrames([], null);
            UpdateButtons();
            return;
        }
        // 설정이나 번역(설정 이름)이나 선언의 그라데이션이 바뀌면 칸을 다시 만든다
        bool schemaChanged = _program is null || !_program.Settings.SequenceEqual(parsed.Program.Settings)
                             || _program.Translations.Count != parsed.Program.Translations.Count
                             || _program.Translations.Any(t => !parsed.Program.Translations.TryGetValue(t.Key, out var other) || !t.Value.SameAs(other))
                             || !SameGradients(_program.DefaultGradients, parsed.Program.DefaultGradients);
        // 공통 줄(빠르기 곡선·반복·피벗 같이 옮기기)이 생기거나 없어지거나 선언의 처음 값이 바뀌어도
        var rows = CommonRows(parsed.Program);
        schemaChanged |= rows != _commonRows;
        _commonRows = rows;
        _program = parsed.Program;
        _parsedSource = source;
        // 선언에 없는 색 슬롯(지운 설정·줄어든 최대 항목 수)의 그라데이션과 새 선언과 같아진 고른 그라데이션은 버린다
        foreach (var (slot, gradient) in _previewGradients.ToList())
            if (!ScriptColorSlots.TryParse(_program.Settings, slot, out _, out _, out _)
                || (_program.DefaultGradients.TryGetValue(slot, out var declared) ? declared.Equals(gradient) : gradient is null))
                _previewGradients.Remove(slot);
        SetInfo(_program);
        _loading = true;
        _chick.SelectedIndex = ChickIndex(_program.PreviewChick);
        _endChick.SelectedIndex = EndChickIndex(_program.PreviewEndChick);
        _loading = false;
        _syncingFrames = true;
        _frameCount.Value = _program.PreviewFrames;
        _syncingFrames = false;
        if (schemaChanged) BuildScriptSettings();
        UpdateButtons();
    }

    /// <summary>미리보기 설정 칸의 공통 줄을 정하는 선언 값(바뀌면 칸을 다시 만듦 — <see cref="ParseScript"/>).</summary>
    private (bool Animated, bool Motion, EffectEasing Easing, EffectRepeat Repeat, int RepeatCount, bool MovePivot, bool Reports) _commonRows;

    private (bool, bool, EffectEasing, EffectRepeat, int, bool, bool) CommonRows(ScriptEffectProgram program)
        => (program.Animated, program.Motion, program.Easing, program.Repeat, program.RepeatCount, program.MovePivot,
            Chickxel.Core.Edit.LayerEffects.CanMovePivot(new ScriptEffect { ScriptHash = ScriptLibrary.Add(_source) }));

    /// <summary>
    /// 미리보기 설정 칸: 효과를 넣었을 때 오른쪽 독에 보이는 줄과 같은 줄·차례(<see cref="LayerEffectsDialog.AddScriptEffectRows"/> — 선언의 settings,
    /// 움직이는 효과의 빠르기 곡선·반복, 옮긴 거리를 알리는 효과의 피벗 같이 옮기기, 끝 모습 이어 가기)를 둔다.
    /// 값은 미리보기·지금 레이어에 넣기에만 쓰고 원문의 처음 값은 "기본값으로"를 눌러야 바뀐다. 끝 모습 이어 가기는 새로 넣는 효과(모든 프레임)처럼 꺼진 채 고칠 수 없다.
    /// </summary>
    private void BuildScriptSettings()
    {
        _scriptSettings.Children.Clear();
        if (_program is not { } program) return;
        if (program.Settings.Count == 0) _scriptSettings.Children.Add(Hint(UiStrings.ScriptEffect_NoSettings));
        // 줄을 고를 때 원문 정보(피벗을 옮기는지 등)를 보므로 스크립트 목록에 올린 해시로
        LayerEffectsDialog.AddScriptEffectRows(new EffectForm(_scriptSettings, _scriptSettings), program, PreviewEffect(program) with { ScriptHash = ScriptLibrary.Add(_source) },
            ChangePreview, BuildScriptSettings, SceneLayerChoices());
    }

    /// <summary>
    /// 미리보기 설정의 레이어 고르기 칸에 보일 이름: 미리보기 장면 레이어(위→아래, 병아리 레이어는 빼고, 같은 이름은 한 번만).
    /// 장면이 없으면 고를 이름 없이 "장면을 더하라"는 안내를 보인다.
    /// </summary>
    private ScriptLayerChoices SceneLayerChoices()
        => _scene is { } scene
            ? new ScriptLayerChoices(SceneChoiceNames(scene))
            : new ScriptLayerChoices([], UiStrings.EffectMaker_LayerSettingNeedsScene);

    private static string[] SceneChoiceNames(PreviewScene scene)
        => [.. scene.Layers.Select(l => l.Name).Reverse().Where(n => ScriptSetting.LayerName(n) is { Length: > 0 } name && name == n).Distinct(StringComparer.Ordinal)];

    /// <summary>미리보기 설정 값·공통 값과 그라데이션을 원문의 기본값(그라데이션 없음)으로 되돌린다(원문은 그대로).</summary>
    private void ResetValues()
    {
        if (_program is null) return;
        _previewValues.Clear();
        _previewGradients.Clear();
        _previewCommon = default;
        BuildScriptSettings();
        UpdateValueButtons();
        _debounce.Cancel();
        Rerender();
    }

    /// <summary>
    /// 지금 미리보기 설정 값 중 기본값과 다른 것을 원문 선언의 각 설정 <c>default</c>로, 다른 공통 값은 선언의 <c>easing</c>·<c>repeat</c>·<c>repeatCount</c>·<c>movePivot</c>으로,
    /// 고른 그라데이션이 있으면 미리보기 그라데이션 전체를 선언의 <c>gradients</c>로 쓴다(편집기 실행취소 한 단계). 쓴 뒤 미리보기 값은 새 기본값과 같으므로 칸은 그대로 보인다.
    /// 선언을 고칠 수 없는 원문이면 원문 오류를 안내한다.
    /// </summary>
    private void SetDefaults()
    {
        if (!_open || _program is not { } program) return;
        var values = program.NormalizeSettings(_previewValues);
        var changed = program.Settings.Where(s => !ScriptSetting.SameValue(values[s.Key], s.Default))
            .Select(s => new KeyValuePair<string, object>(s.Key, values[s.Key])).ToList();
        var effect = PreviewEffect(program);
        bool common = CommonDiffers(program, effect);
        bool gradients = _previewGradients.Count > 0;
        if (changed.Count == 0 && !common && !gradients) return;
        string? edited = changed.Count == 0 ? _source : ScriptDeclarationEdit.SetSettingDefaults(_source, changed);
        if (edited is not null && common)
            edited = ScriptDeclarationEdit.SetEffectDefaults(edited, Unless(effect.Easing, program.Easing), Unless(effect.Repeat, program.Repeat),
                Unless(effect.RepeatCount, program.RepeatCount), Unless(effect.MovePivot, program.MovePivot));
        if (edited is not null && gradients) edited = ScriptDeclarationEdit.SetGradients(edited, effect.ColorGradients);
        if (edited is null)
        {
            SetStatus(UiStrings.EffectMaker_FixSourceFirst, problem: true);
            return;
        }
        _previewValues.Clear(); // 새 기본값 = 지금 값
        _previewGradients.Clear();
        _previewCommon = default;
        ApplyDeclarationEdit(edited);
    }

    /// <summary>두 그라데이션 표가 같은 슬롯에 같은 그라데이션을 두는지.</summary>
    private static bool SameGradients(IReadOnlyDictionary<string, EffectColorGradient> a, IReadOnlyDictionary<string, EffectColorGradient> b)
        => a.Count == b.Count && a.All(e => b.TryGetValue(e.Key, out var other) && e.Value.Equals(other));

    /// <summary>프레임 수 칸을 바꾸면 선언의 <c>previewFrames</c>를 고치고 곧바로 다시 그린다(원문 오류면 칸을 되돌리고 안내).</summary>
    private void FrameCountChanged()
    {
        if (_syncingFrames || _loading || !_open) return;
        int frames = (int)_frameCount.NumValue();
        if (_program is null || _program.PreviewFrames == frames) return;
        if (ScriptDeclarationEdit.SetPreviewFrames(_source, frames) is not { } edited)
        {
            SetStatus(UiStrings.EffectMaker_FixSourceFirst, problem: true);
            _syncingFrames = true;
            _frameCount.Value = _program.PreviewFrames;
            _syncingFrames = false;
            return;
        }
        ApplyDeclarationEdit(edited);
    }

    /// <summary>
    /// "미리보기 움직임": 창에서 고른 움직임을 선언의 <c>previewMotion</c>으로 쓴다(실행취소 한 단계, 없음이면 그 속성을 지움). 미리보기 칸마다 자리가 지금과 같으면
    /// 원문을 그대로 둔다. 선언을 고칠 수 없는 원문이면 원문 오류를 안내한다.
    /// </summary>
    private void EditPreviewMotion()
    {
        if (!_open || _program is not { } program) return;
        if (PreviewMotionDialog.Ask(DialogOwner, program.PreviewMotion, program.PreviewFrames) is not { } motion
            || motion.SameAs(program.PreviewMotion, program.PreviewFrames)) return;
        if (ScriptDeclarationEdit.SetPreviewMotion(_source, motion) is not { } edited)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            return;
        }
        if (edited != _source) ApplyDeclarationEdit(edited);
    }

    /// <summary>
    /// "미리보기 자리·피벗": 창의 값을 선언의 <c>previewPivot</c>·<c>previewEndOffset</c>·<c>previewEndPivot</c>으로 쓴다(실행취소 한 단계, 0인 값은 그 속성을 지움).
    /// 값이 지금과 같으면 원문을 그대로 둔다. 선언을 고칠 수 없는 원문이면 원문 오류를 안내한다.
    /// </summary>
    private void EditPreviewPlacement()
    {
        if (!_open || _program is not { } program) return;
        if (PreviewPlacementDialog.Ask(DialogOwner, program.PreviewPlacement, program.PreviewEndChick is not null) is not { } placement
            || placement == program.PreviewPlacement) return;
        if (ScriptDeclarationEdit.SetPreviewPlacement(_source, placement) is not { } edited)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            return;
        }
        if (edited != _source) ApplyDeclarationEdit(edited);
    }

    /// <summary>
    /// "언어 설정": 기본 언어(선언 <c>language</c>)와 다른 언어의 제목·설명·설정 이름을 고치는 창을 열고, 확인하면 선언의 <c>translations</c>와
    /// <c>language</c>를 바꾼다(달라진 것만 고침 — 실행취소 한 단계). <c>language</c>가 없던 원문은 확인하면 고른(짐작한) 언어를 적는다.
    /// </summary>
    private void EditTranslations()
    {
        if (!_open || _program is not { } program) return;
        if (ScriptTranslationsDialog.Ask(DialogOwner, program) is not { } answer) return;
        string? edited = ScriptDeclarationEdit.SetTranslations(_source, answer.Translations);
        if (edited is not null && !string.Equals(program.Language, answer.Language, StringComparison.Ordinal))
            edited = ScriptDeclarationEdit.SetLanguage(edited, answer.Language);
        if (edited is null)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            return;
        }
        if (edited != _source) ApplyDeclarationEdit(edited);
    }

    /// <summary>창이 고친 선언을 편집기에 넣고(달라진 곳만, 실행취소 한 단계) 입력 기다림 없이 다시 그린다.</summary>
    private void ApplyDeclarationEdit(string edited)
    {
        _code.Replace(edited);
        if (_source != _code.Text) Edited(); // 편집기의 TextChanged가 늦게 오는 경우
        _debounce.Cancel();
        Rerender();
    }

    /// <summary>묶음 상자(<see cref="Ui.Group"/>)의 제목 줄 오른쪽에 <paramref name="buttons"/>를 둔다.</summary>
    private static void HeaderButtons(GroupBox group, Control buttons)
    {
        var stack = (StackPanel)group.Child!;
        var title = stack.Children[0];
        stack.Children.RemoveAt(0);
        var header = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(buttons, Dock.Right);
        header.Children.Add(buttons);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);
        stack.Children.Insert(0, header);
    }

    /// <summary>오류 줄(누르면 원문의 그 자리로). <paramref name="where"/>는 앞에 붙일 곳(검증에서 병아리·칸).</summary>
    private void AddError(ScriptError error, string? where)
    {
        var text = new SelectableTextBlock
        {
            Text = where is null ? ScriptStatusText.Error(error) : where + " " + ScriptStatusText.Error(error),
            TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.UnsavedBrush, MaxWidth = PreviewBox,
        };
        if (error.Line > 0)
        {
            text.Cursor = new Cursor(StandardCursorType.Hand);
            text.PointerPressed += (_, _) => GoToSource(error.Line, error.Column);
        }
        _errorCount++;
        _errors.Children.Add(text);
        UpdateStatusButton();
    }

    /// <summary>상태 칸의 안내 줄. <paramref name="warning"/>면 경고 색(상태 단추 노랑), 아니면 흐린 글.</summary>
    private void AddNote(string message, bool warning = false)
    {
        _errors.Children.Add(new SelectableTextBlock
        {
            Text = message, TextWrapping = TextWrapping.Wrap, Foreground = warning ? AppTheme.WarningBrush : AppTheme.DimTextBrush, MaxWidth = PreviewBox,
        });
        if (warning) _warningCount++;
        UpdateStatusButton();
    }

    /// <summary>상태 칸의 줄을 눌렀을 때: 상태 창을 닫고 원문의 그 자리로.</summary>
    private void GoToSource(int line, int column)
    {
        _statusFlyout.Hide();
        _code.GoTo(line, column);
    }

    /// <summary>
    /// 상태 글을 바꾼다. <paramref name="busy"/> = 그리거나 검증하는 중, <paramref name="problem"/> = 글 자체가 문제(오류 줄이 없어도 빨강),
    /// <paramref name="passed"/> = 검증 통과.
    /// </summary>
    private void SetStatus(string text, bool busy = false, bool problem = false, bool passed = false)
    {
        _status.Text = text;
        _statusBusy = busy;
        _statusProblem = problem;
        _statusPassed = passed;
        UpdateStatusButton();
    }

    /// <summary>상태 칸의 오류·경로·안내 줄을 비운다.</summary>
    private void ClearStatusLines()
    {
        _errors.Children.Clear();
        _errorCount = _warningCount = 0;
        UpdateStatusButton();
    }

    /// <summary>
    /// 상태 단추를 맞춘다: 그리는·검증하는 중 = 흐린 색, 오류(오류 줄이나 문제 글) = 빨강과 개수, 경고만(Jint로 돎·그라데이션 안내·장면 못 읽음) = 노랑과 개수,
    /// 문제 없음(그림·검증 통과) = 초록. 열린 스크립트가 없거나 아직 그린 것이 없으면 흐린 "상태".
    /// </summary>
    private void UpdateStatusButton()
    {
        (VectorIcon icon, IBrush brush, string text) = !_open ? (VectorIcon.Info, AppTheme.DimTextBrush, UiStrings.EffectMaker_Status)
            : _statusBusy ? (VectorIcon.LoaderCircle, AppTheme.DimTextBrush, _status.Text ?? "")
            : _errorCount > 0 || _statusProblem ? (VectorIcon.CircleAlert, AppTheme.UnsavedBrush,
                _errorCount > 0 ? string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_StatusErrors, _errorCount) : UiStrings.EffectMaker_StatusError)
            : _warningCount > 0 ? (VectorIcon.CircleAlert, AppTheme.WarningBrush, string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_StatusWarnings, _warningCount))
            : _program is null ? (VectorIcon.Info, AppTheme.DimTextBrush, UiStrings.EffectMaker_Status)
            : (VectorIcon.Check, AppTheme.SavedBrush, _statusPassed ? UiStrings.EffectMaker_StatusPassed : UiStrings.EffectMaker_StatusOk);
        _statusIcon.Icon = icon;
        _statusIcon.Foreground = _statusLabel.Foreground = brush;
        _statusLabel.Text = text;
    }

    /// <summary>병아리는 원문 선언의 <c>previewChick</c>이 정한다: 고르면 원문을 고친다(원문에 오류가 있으면 되돌리고 안내).</summary>
    private void ChickChanged()
    {
        if (_loading || _chick.SelectedIndex < 0 || !_open || Foreign) return;
        string id = _chick.SelectedIndex == 0 ? PreviewChicks.None : PreviewChicks.Ids[_chick.SelectedIndex - 1];
        if (_program?.PreviewChick == id) return;
        if (ScriptDeclarationEdit.SetPreviewChick(_source, id) is not { } edited)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            _loading = true;
            _chick.SelectedIndex = ChickIndex(_program?.PreviewChick ?? PreviewChicks.Default);
            _loading = false;
            return;
        }
        _code.Replace(edited); // TextChanged → Edited → 다시 그리기
    }

    /// <summary>
    /// 끝 그림 병아리는 원문 선언의 <c>previewEndChick</c>이 정한다: 고르면 원문을 고치고 "없음"이면 그 속성을 지운다(원문에 오류가 있으면 되돌리고 안내).
    /// </summary>
    private void EndChickChanged()
    {
        if (_loading || _endChick.SelectedIndex < 0 || !_open || Foreign) return;
        string? id = _endChick.SelectedIndex == 0 ? null : PreviewChicks.Ids[_endChick.SelectedIndex - 1];
        if (_program is not null && _program.PreviewEndChick == id) return;
        if (ScriptDeclarationEdit.SetPreviewEndChick(_source, id) is not { } edited)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            _loading = true;
            _endChick.SelectedIndex = EndChickIndex(_program?.PreviewEndChick);
            _loading = false;
            return;
        }
        _code.Replace(edited); // TextChanged → Edited → 다시 그리기
    }

    /// <summary>미리보기 병아리 칸의 차례(0 = 없음, 모르는 ID는 기본 병아리처럼 그리므로 기본 병아리).</summary>
    private static int ChickIndex(string id) => id == PreviewChicks.None ? 0 : Math.Max(0, PreviewChicks.Ids.ToList().IndexOf(id)) + 1;

    /// <summary>끝 그림 병아리 칸의 차례(없거나 모르는 ID면 0 = 없음).</summary>
    private static int EndChickIndex(string? id) => id is null ? 0 : PreviewChicks.Ids.ToList().IndexOf(id) + 1;

    /// <summary>미리보기 병아리·끝 그림 병아리 두 줄(이름 칸 폭을 맞춰 고르기 칸이 나란히).</summary>
    private Grid ChickRows()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        var endLabel = Ui.Row(Ui.Label(UiStrings.EffectMaker_EndChick), Ui.InfoBadge(UiStrings.EffectMaker_EndChickTip));
        endLabel.VerticalAlignment = VerticalAlignment.Center;
        Control[] cells = [Ui.Label(UiStrings.EffectPreset_PreviewChick), _chick, endLabel, _endChick];
        for (int i = 0; i < cells.Length; i++)
        {
            Grid.SetRow(cells[i], i / 2);
            Grid.SetColumn(cells[i], i % 2);
            // 대상 도움말(F1): 미리보기 병아리 줄 = ⑨ 항목, 끝 그림 줄 = 끝 그림 병아리 절
            grid.Children.Add(cells[i].HelpAt(HelpPage, anchor: i < 2 ? "Preview chick: pick one of 20" : "End chick (transform effects)"));
        }
        return grid;
    }

    /// <summary>병아리 고르기 칸의 항목: 병아리 그림(2배)과 번호.</summary>
    private static ComboBoxItem ChickItem(string id, int number)
    {
        var image = PreviewChicks.Load(id);
        var view = new Image
        {
            Source = ImageUtil.ToBitmap(image), Width = image.Width * ChickScale, Height = image.Height * ChickScale, Stretch = Stretch.Fill,
            VerticalAlignment = VerticalAlignment.Center,
        };
        RenderOptions.SetBitmapInterpolationMode(view, BitmapInterpolationMode.None);
        string label = string.Format(CultureInfo.CurrentCulture, UiStrings.EffectPreset_PreviewChickTip, number);
        return new ComboBoxItem
        {
            Content = Ui.Row(view, new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center }),
        };
    }

    /// <summary>재생·멈춤. 단추는 누르면 할 일을 아이콘과 풍선으로 보인다(재생 중이면 멈춤).</summary>
    private void TogglePlay()
    {
        bool play = !_timer.IsEnabled;
        if (play) _timer.Start();
        else _timer.Stop();
        ((IconView)_play.Content!).Icon = play ? VectorIcon.Pause : VectorIcon.Play;
        _play.Tip(play ? UiStrings.EffectMaker_Pause : UiStrings.EffectMaker_Play);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _everShown = true;
        _timer.Start();
    }

    // ───────────── 미리보기 장면 ─────────────

    /// <summary>메인 창: 효과 만들기를 넣어 둔 본 창이나 연 주인(보통 메인 창), 아니면 앱의 메인 창.</summary>
    private MainForm? MainEditor() => _dock ?? Owner as MainForm ?? MainWindow();

    /// <summary>장면 줄을 맞춘다: 다른 레이어를 읽는 스크립트이거나 장면이 있을 때만 보이고, 장면 레이어 이름(아래에서 위로, 병아리 자리 포함)을 적는다.</summary>
    private void UpdateSceneRow()
    {
        _sceneRow.IsVisible = _open && (_scene is not null || _readsLayers);
        _sceneRemove.IsEnabled = _scene is not null && !Foreign;
        _sceneLayers.Text = _scene is { } scene
            ? string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_SceneLayers, string.Join(", ", SceneLayerNames(scene, "[" + UiStrings.EffectMaker_SceneChickLayer + "]")))
            : UiStrings.EffectMaker_SceneNone;
        // 장면 레이어 이름이 바뀌면(장면을 더하거나 빼거나 레이어 이름을 고침) 레이어 고르기 칸도 다시 만든다
        var choices = _scene is { } current ? SceneChoiceNames(current) : null;
        bool changed = choices is null ? _sceneChoices is not null : _sceneChoices is null || !choices.SequenceEqual(_sceneChoices);
        _sceneChoices = choices;
        if (changed && _program is { } program && program.Settings.Any(s => s.Type == ScriptSettingType.Layer)) BuildScriptSettings();
    }

    /// <summary>장면 레이어 이름(아래에서 위로)과 그 사이 병아리 자리(<paramref name="chick"/>).</summary>
    internal static IEnumerable<string> SceneLayerNames(PreviewScene scene, string chick)
    {
        for (int i = 0; i <= scene.Layers.Count; i++)
        {
            if (i == scene.ChickIndex) yield return chick;
            if (i < scene.Layers.Count) yield return scene.Layers[i].Name;
        }
    }

    /// <summary>
    /// "메인 편집기에서 고치기": 장면(없으면 기본 장면을 만듦 — 고친 것으로 셈)을 지금 병아리와 함께 문서로 만들어 메인 편집기의 저장하지 않는 새 탭으로 연다.
    /// 그 문서가 바뀌면 장면을 다시 읽어 그린다. 이미 탭이 열려 있으면 그 탭을 고른다. 고치는 동안 메인 편집기를 가리지 않게 이 창은 작게 보기(<see cref="Compact"/>)가 된다.
    /// </summary>
    private void EditScene()
    {
        if (!_open || Foreign || MainEditor() is not { } main) return;
        if (_sceneDoc is { } open && main.ShowDetachedDocument(open.Project))
        {
            LeaveForScene(main);
            return;
        }
        var chick = PreviewChicks.Load(_program?.PreviewChick ?? PreviewChicks.Default);
        bool created = _scene is null;
        var scene = _scene ??= PreviewScene.CreateDefault(chick);
        var (project, chickLayer) = scene.ToProject(chick, UiStrings.EffectMaker_SceneChickLayer);
        _sceneDoc = (project, chickLayer);
        project.Changed += OnSceneChanged;
        main.OpenDetachedDocument(project, string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_SceneTab, CurrentName()), () => SceneTabClosed(project));
        UpdateSceneRow();
        UpdateButtons();
        if (created)
        {
            _debounce.Cancel();
            Rerender();
        }
        LeaveForScene(main);
    }

    /// <summary>
    /// 장면을 고치러 메인 편집기로 간다: 따로 뜬 창이면 작게 보기(<see cref="Compact"/>), 본 창 탭 안이면 그리기 화면으로 바꾼다
    /// (장면 탭을 닫거나 효과 만들기 탭을 누르면 돌아옴 — <see cref="Expand"/>).
    /// </summary>
    private void LeaveForScene(MainForm main)
    {
        if (_dock is null)
        {
            Compact(main);
            return;
        }
        _awayForScene = true;
        main.ShowWorkspace(MainForm.Workspace.Draw);
    }

    /// <summary>
    /// 작게 보기: 창 내용을 미리보기만으로 바꾸고 메인 편집기 오른쪽 위 구석의 작은 창이 된다(장면을 고치면 바로 다시 그려짐). 메인 편집기로 초점을 돌린다.
    /// 미리보기나 크게 보기 단추를 누르거나 장면 탭을 닫으면 <see cref="Expand"/>로 돌아간다.
    /// </summary>
    private void Compact(MainForm main)
    {
        if (_fullBounds is null)
        {
            _fullBounds = (Width, Height, Position, WindowState, MinWidth, MinHeight);
            if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
            Content = _compactContent;
            _previewSlot.Children.Remove(_preview);
            _preview.Width = _preview.Height = CompactPreviewBox;
            _compactPreviewHost.Child = _preview;
            ToolTip.SetTip(_preview, UiStrings.EffectMaker_CompactTip);
            MinWidth = MinHeight = 0;
            Width = CompactPreviewBox + 16;
            Height = CompactPreviewBox + 52;
            CanResize = false;
        }
        double scale = main.DesktopScaling;
        Position = new PixelPoint(main.Position.X + (int)((main.Bounds.Width - Width - 16) * scale), main.Position.Y + (int)(72 * scale));
        main.Activate();
    }

    /// <summary>
    /// 작게 보기에서 원래 창(크기·자리·최대화 상태)으로 돌아간다. 본 창 탭 안이면 장면을 고치러 그리기 화면으로 옮겨 갔을 때 효과 만들기 화면으로 돌아간다.
    /// 둘 다 아니면 아무것도 하지 않는다.
    /// </summary>
    private void Expand()
    {
        if (_dock is { } host)
        {
            if (!_awayForScene) return;
            _awayForScene = false;
            host.ShowWorkspace(MainForm.Workspace.EffectMaker);
            return;
        }
        if (_fullBounds is not { } full) return;
        _fullBounds = null;
        Content = _fullContent;
        _compactPreviewHost.Child = null;
        _preview.Width = _preview.Height = PreviewBox;
        _previewSlot.Children.Insert(1, _preview); // 미리보기 제목 줄 바로 아래(만들 때의 자리)
        ToolTip.SetTip(_preview, UiStrings.EffectMaker_PreviewHint);
        CanResize = true;
        MinWidth = full.MinWidth;
        MinHeight = full.MinHeight;
        Width = full.Width;
        Height = full.Height;
        Position = full.Position;
        WindowState = full.State;
        Activate();
    }

    /// <summary>장면 문서가 바뀜: 고친 것으로 보이고 잠시 뒤 장면을 다시 읽어 그린다(그리는 중 붓질마다 다시 읽지 않게).</summary>
    private void OnSceneChanged(object? sender, ProjectChangedEventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnSceneChanged(sender, e));
            return;
        }
        if (_sceneDoc is not { } doc || !ReferenceEquals(sender, doc.Project)) return;
        _sceneStale = true;
        UpdateButtons();
        _debounce.Restart();
    }

    /// <summary>장면 문서에서 장면을 다시 읽는다. 못 읽으면 앞 장면을 그대로 두고 까닭(상태 칸에 보일 글)을 돌려준다.</summary>
    private string? RebuildScene()
    {
        _sceneStale = false;
        if (_sceneDoc is not { } doc) return null;
        try
        {
            // 병아리 없음이면 병아리 레이어가 비어 있으므로 앞 장면의 발 자리를 쓴다
            _scene = PreviewScene.FromProject(doc.Project, doc.ChickLayer, _program?.PreviewChick == PreviewChicks.None ? _scene?.ChickAnchor : null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or InvalidDataException)
        {
            UpdateButtons();
            return string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_SceneReadFailed, ex.Message);
        }
        UpdateSceneRow();
        UpdateButtons();
        return null;
    }

    /// <summary>장면 탭이 닫힘: 마지막 고침까지 장면에 담고 문서 알림을 끊고, 작게 보기였으면 원래 창으로 돌아간다.</summary>
    private void SceneTabClosed(SpriteProject project)
    {
        if (_sceneDoc is not { } doc || !ReferenceEquals(doc.Project, project)) return;
        string? error = _sceneStale ? RebuildScene() : null;
        project.Changed -= OnSceneChanged;
        _sceneDoc = null;
        Expand();
        if (error is not null) AddNote(error, warning: true);
    }

    /// <summary>장면 문서 알림을 끊는다(다른 효과를 열거나 창을 닫을 때). <paramref name="closeTab"/>면 메인 편집기의 장면 탭도 닫는다.</summary>
    private void DetachScene(bool closeTab)
    {
        if (_sceneDoc is not { } doc) return;
        doc.Project.Changed -= OnSceneChanged;
        _sceneDoc = null;
        _sceneStale = false;
        if (closeTab) MainEditor()?.CloseDetachedDocument(doc.Project);
    }

    /// <summary>"장면 빼기": 묻고 장면을 뺀다(열린 장면 탭도 닫음 — 저장하면 효과에서도 빠짐).</summary>
    private void RemoveScene()
    {
        if (!_open || Foreign || _scene is null) return;
        if (Ui.Ask(DialogOwner, UiStrings.EffectMaker_SceneRemoveQuestion, UiStrings.EffectMaker_Title, MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes) return;
        DetachScene(closeTab: true);
        _scene = null;
        UpdateSceneRow();
        UpdateButtons();
        _debounce.Cancel();
        Rerender();
    }

    // ───────────── 검증 ─────────────

    /// <summary>검증을 돌려 통과하면 true(취소·새로 고침이면 false). 검증 단추와 올리기가 쓴다.</summary>
    private async Task<bool> ValidateAsync() => await CheckAsync() is { Problems.Count: 0 };

    /// <summary>
    /// 올리기 전 검사: 설치와 같은 원문 검사(크기·문법·선언, 맨 위 실행 한도)와 제목, 그리고 선언의 기본 설정으로 모든 병아리 견본 × 올릴 때 미리보기 칸마다
    /// 직접 돌려 실행 오류(같은 오류는 처음 한 번만)와 가장 느린 칸을 본다(미리보기 장면이 있으면 장면 위에서 — <see cref="PreviewSceneRender.Probe"/>).
    /// 실행 오류가 없으면 색 설정마다 그라데이션이 픽셀마다 보이는지도 본다
    /// (<see cref="ScriptGradientCheck.Render"/> — 권장 안내라 문제 수에 넣지 않고 올리기를 막지 않는다).
    /// 결과는 상태 칸에 보이고 돌려준다(열린 스크립트가 없거나, 끝나기 전에 원문이 바뀌어 취소되거나 검증이 실패하면 null).
    /// 검증 단추와 AI 도구 <c>check_effect_maker</c>가 같이 쓴다.
    /// </summary>
    internal async Task<ValidationResult?> CheckAsync()
    {
        if (!_open) return null;
        // 미뤄 둔 다시 그리기가 있으면 먼저(미리보기를 지금 원문·장면에 맞춤 — 검증 중이라 상태 칸은 건드리지 않음)
        bool pending = _debounce.IsPending;
        _debounce.Cancel();
        _check?.Cancel();
        var cancel = new CancellationTokenSource();
        _check = cancel;
        string? sceneError = _sceneStale ? RebuildScene() : null;
        if (pending) Rerender();
        ClearStatusLines();
        SetStatus(UiStrings.EffectMaker_Validating, busy: true);
        string source = _source;
        var scene = _scene;
        if (scene is not null) ScriptLibrary.Add(source); // 장면 렌더러가 이 원문을 찾도록
        var task = Task.Run(() => Validate(source, scene, cancel.Token), cancel.Token);
        // 끝나기만 기다린다(취소·실패는 아래에서 task로 가림)
        await task.ContinueWith(_ => { }, TaskScheduler.Default);
        if (cancel.IsCancellationRequested || !ReferenceEquals(_check, cancel)) return null;
        if (!task.IsCompletedSuccessfully)
        {
            ClearStatusLines();
            SetStatus(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_ValidateError, task.Exception?.GetBaseException().Message ?? ""), problem: true);
            return null;
        }
        var result = task.Result;

        ClearStatusLines();
        foreach (var problem in result.Problems) AddError(problem.Error, problem.Where);
        if (result.Path is { } path) AddPath(path);
        int errors = result.Problems.Count;
        SetStatus(errors > 0 ? string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_ValidateFailed, errors)
            : string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_ValidateOk, result.Runs,
                result.SlowestMs.ToString("0.00", CultureInfo.CurrentCulture), result.SlowestChick), problem: errors > 0, passed: errors == 0);
        if (errors == 0) AddNote(UiStrings.EffectMaker_ValidateOkNote);
        foreach (var hint in result.Hints) AddNote(hint, warning: true);
        if (sceneError is not null) AddNote(sceneError, warning: true);
        _code.SetErrors(result.Problems.Select(p => p.Error));
        return result;
    }

    internal sealed record ValidationProblem(ScriptError Error, string? Where);

    /// <param name="Hints">권장 안내(<see cref="ScriptGradientCheck"/> — 문제가 아니라 올리기를 막지 않음).</param>
    internal sealed record ValidationResult(IReadOnlyList<ValidationProblem> Problems, ScriptExecutionPath? Path, int Runs, double SlowestMs, int SlowestChick,
        IReadOnlyList<string> Hints);

    private static ValidationResult Validate(string source, PreviewScene? scene, CancellationToken cancel)
    {
        var problems = new List<ValidationProblem>();
        var issues = new List<AssetIssue>();
        var context = new AssetReadContext(AssetKinds.EffectScript, strict: true, AssetPackageLimits.Default, issues);
        if (ScriptAssetFormat.Check(source, "source", context) is null)
        {
            // 원문 검사 실패: 해석 오류는 줄·칸이 있는 오류로 다시 받아 보인다
            var parsed = ScriptEffectProgram.Parse(source, ScriptAssetFormat.CheckLimits);
            problems.AddRange(parsed.Errors.Select(e => new ValidationProblem(e, null)));
            if (problems.Count == 0) problems.AddRange(issues.Select(i => new ValidationProblem(new ScriptError(ScriptErrorKind.Declaration, i.Message, 0, 0), null)));
            return new ValidationResult(problems, null, 0, 0, 0, []);
        }
        var program = ScriptEffectProgram.Parse(source).Program!;
        if (!AssetManifest.IsValidName(program.Name))
            problems.Add(new ValidationProblem(new ScriptError(ScriptErrorKind.Declaration, UiStrings.EffectMaker_ValidateName, 0, 0), null));

        var seen = new HashSet<(string, int, int)>();
        var chicks = PreviewChicks.Ids.Select(PreviewChicks.Load).ToList();
        // 끝 그림 병아리(선언의 previewEndChick)가 있으면 견본 병아리마다 마지막 칸이 그 병아리고, 움직임(previewMotion)이 있으면 병아리가 칸마다 옮겨 가며
        // 자리·피벗(previewEndOffset·previewPivot·previewEndPivot)이 끝 그림 병아리 자리와 칸마다 피벗을 옮긴다(미리보기와 같음)
        var end = AssetPreview.EndChick(program.PreviewEndChick);
        // 장면이 있으면 병아리 레이어에 기본 설정의 이 효과를 입힌 장면 위에서 돌린다(다른 레이어 함수가 장면 레이어를 읽음)
        IReadOnlyList<LayerEffect> effects = scene is null ? [] : [program.CreateEffect() with { ScriptHash = ScriptLibrary.Add(source) }];
        int runs = 0, slowestChick = 1;
        bool runFailed = false;
        double slowest = 0;
        for (int c = 0; c < chicks.Count; c++)
        {
            var chick = chicks[c];
            var render = scene is null ? null
                : new PreviewSceneRender(scene, effects, chick, program.PreviewFrames, end, program.PreviewMotion, program.PreviewPlacement);
            for (int step = 0; step < program.PreviewFrames; step++)
            {
                cancel.ThrowIfCancellationRequested();
                var (error, ms) = render is null ? RunOnChick(program, chick, end, step, cancel) : RunInScene(render, program, step, cancel);
                if (error is null)
                {
                    if (ms > slowest)
                    {
                        slowest = ms;
                        slowestChick = c + 1;
                    }
                }
                else
                {
                    runFailed = true;
                    if (seen.Add((error.Message, error.Line, error.Column)))
                        problems.Add(new ValidationProblem(error, string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_ValidateWhere, c + 1, step + 1)));
                }
                runs++;
            }
        }
        List<string> hints = runFailed ? [] : ScriptGradientCheck.Render(program, chicks, end, cancel).Select(h => h.Message).ToList();
        if (!runFailed && MovesWithoutReporting(program, source, chicks[0], end, cancel)) hints.Add(UiStrings.EffectMaker_MoveNotReported);
        return new ValidationResult(problems, program.ExecutionPath, runs, slowest, slowestChick, hints);
    }

    /// <summary>
    /// 효과가 그림을 옮기는데(어느 칸에서 불투명 범위가 크기는 거의 그대로 2px 이상 옮겨 감 — 외곽선·빛처럼 둘레로 번지는 효과는 아님) 원문이
    /// <c>ctx.movePivot</c>으로 옮긴 거리를 알리지 않는지(검증 안내 — 알려야 뒤 효과 중심이 따라오고 여백 밖으로 옮긴 그림도 잘리지 않음).
    /// </summary>
    private static bool MovesWithoutReporting(ScriptEffectProgram program, string source, PixelImage chick, PixelImage? end, CancellationToken cancel)
    {
        string hash = ScriptLibrary.Add(source);
        if (ScriptLibrary.InfoOf(hash) is not { MovesPivot: false }) return false;
        IReadOnlyList<LayerEffect> template = [program.CreateEffect() with { ScriptHash = hash }];
        for (int step = 0; step < program.PreviewFrames; step++)
        {
            cancel.ThrowIfCancellationRequested();
            var before = AssetPreview.Original(template, chick, step, program.PreviewFrames, end, program.PreviewMotion, program.PreviewPlacement).GetOpaqueBounds();
            var after = AssetPreview.Render(template, chick, step, program.PreviewFrames, end, program.PreviewMotion, program.PreviewPlacement).GetOpaqueBounds();
            if (before.IsEmpty || after.IsEmpty || Math.Abs(after.Width - before.Width) > 2 || Math.Abs(after.Height - before.Height) > 2) continue;
            float dx = (after.Left + after.Right - before.Left - before.Right) / 2f, dy = (after.Top + after.Bottom - before.Top - before.Bottom) / 2f;
            if (Math.Abs(dx) >= 2 || Math.Abs(dy) >= 2) return true;
        }
        return false;
    }

    /// <summary>
    /// 병아리 견본 하나(끝 그림 병아리 <paramref name="end"/>, 선언의 움직임·자리·피벗 — <see cref="AssetPreview.ScriptFrame"/>)에 한 칸을 직접 돌린다: 실행 오류(없으면 null)와 걸린 시간(ms).
    /// </summary>
    private static (ScriptError? Error, double Ms) RunOnChick(ScriptEffectProgram program, PixelImage chick, PixelImage? end, int step, CancellationToken cancel)
    {
        var (sample, context) = AssetPreview.ScriptFrame(chick, end, program.PreviewMotion, step, program.PreviewFrames, program.PreviewPlacement);
        var image = sample.Clone();
        var watch = Stopwatch.StartNew();
        try
        {
            program.Render(image, new Rectangle(0, 0, image.Width, image.Height), context, null, cancel);
            return (null, watch.Elapsed.TotalMilliseconds);
        }
        catch (ScriptEffectException ex)
        {
            return (ex.Error, 0);
        }
    }

    /// <summary>장면 위의 병아리 레이어에서 한 칸을 직접 돌린다(기본 설정): 실행 오류(없으면 null)와 걸린 시간(ms).</summary>
    private static (ScriptError? Error, double Ms) RunInScene(PreviewSceneRender render, ScriptEffectProgram program, int step, CancellationToken cancel)
    {
        var probe = render.Probe(program, null, step, cancel);
        cancel.ThrowIfCancellationRequested();
        return (ProbeError(probe), probe.Elapsed.TotalMilliseconds);
    }

    // ───────────── 저장·넣기·올리기 ─────────────

    /// <summary>
    /// 내 스크립트 에셋으로 저장한다(지금 원문이 오류 없이 해석될 때만, 미리보기 장면도 함께 — 고치던 장면 탭이 있으면 마지막 고침까지 읽어서).
    /// 받은 에셋은 먼저 내 에셋으로 복사해야 한다. 되면 true. 고칠 때마다 저절로 부르고(<see cref="AutoSave"/>), Ctrl+S·올리기·창 닫기도 부른다.
    /// </summary>
    private bool Save()
    {
        if (!_open || Foreign) return false;
        if (!SourceParses())
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            return false;
        }
        return SaveParsed();
    }

    /// <summary>지금 원문이 오류 없이 해석되는지(다시 그리기가 이미 해석한 원문이면 다시 해석하지 않는다).</summary>
    private bool SourceParses() => _parsedSource == _source || ScriptEffectProgram.Parse(_source).Success;

    // 오류 없이 해석되는 것을 확인한 지금 원문을 저장한다(Save의 나머지)
    private bool SaveParsed()
    {
        if (_sceneStale && RebuildScene() is { } sceneError) AddNote(sceneError, warning: true);
        var scene = _scene;
        ScriptLibrary.Add(_source);
        AssetEntry? saved = null;
        if (!AppAssets.Try(DialogOwner, () => saved = AppAssets.Store.SaveScript(_source, _entryId, scene), UiStrings.EffectMaker_SaveError) || saved is null)
            return false;
        if (_entryId is null) _madeHere.Add(saved.Id);
        _entryId = _shownId = saved.Id;
        _savedSource = _source;
        _savedScene = scene;
        RebuildList();
        if (ListItem(saved.Id) is null) _showAll.IsChecked = true;
        SelectInList(saved.Id);
        UpdateButtons();
        return true;
    }

    /// <summary>
    /// 자동 저장: 고칠 수 있는 효과를 고쳤고 지금 원문이 오류 없이 해석되면 저장한다. 다시 그리기가 남았으면 그 뒤로 미루고(그때 다시 잡음),
    /// 원문에 오류가 있으면 고칠 때까지 저장하지 않는다(마지막으로 저장한 원문이 남음).
    /// </summary>
    private void AutoSave()
    {
        if (!_open || Foreign || !Dirty || _debounce.IsPending || _program is null) return;
        if (_parsedSource == _source)
        {
            SaveParsed();
            return;
        }
        // 아직 해석하지 않은 원문: 해석(Jint)은 작업 스레드에서 한다. 에셋 저장소는 화면 스레드에서만 바꾸므로(저장소에 스레드 잠금이 없음) 저장은 돌아와서
        string source = _source;
        Task.Run(() => ScriptEffectProgram.Parse(source).Success).ContinueWith(task =>
        {
            // 그 사이 원문이 바뀌었으면 고침이 자동 저장을 다시 잡는다(창을 닫았으면 닫기가 이미 저장을 물었다)
            if (task.IsCompletedSuccessfully && task.Result && !_shutDown && _source == source && _open && !Foreign && Dirty && !_debounce.IsPending) SaveParsed();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>지금 메인 편집기의 레이어 끝에 미리보기 설정 값·그라데이션의 스크립트 효과를 넣는다(모든 프레임, 실행취소 한 단계).</summary>
    private void InsertIntoLayer()
    {
        if (_ctx.Project is not { } project) return;
        int index = _ctx.CurrentLayer;
        if (index < 0 || index >= project.Layers.Count) return;
        if (LayerEffectsDialog.OpenCount > 0)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_CloseEffectsFirst, UiStrings.EffectMaker_Title);
            return;
        }
        if (project.IsLayerLocked(index))
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_LayerLocked, UiStrings.EffectMaker_Title);
            return;
        }
        if (_program is null)
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_FixSourceFirst, UiStrings.EffectMaker_Title);
            return;
        }
        var hash = project.AddScript(_source);
        var effect = PreviewEffect(_program) with { ScriptHash = hash };
        var list = project.Layers[index].Effects.Append(effect).ToList();
        project.Edit(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_InsertUndo, CurrentName()), ProjectChange.Layers,
            () => project.SetLayerEffects(index, list));
        _ctx.SetCurrentLayer(index);
    }

    /// <summary>저장하고 검증을 통과하면 이 스크립트 하나를 고른 게시 창을 연다(태그·라이선스·버전을 거기서 적고 올림 — 미리보기는 저절로 구움).</summary>
    private async void Upload()
    {
        if (!Save() || _entryId is not { } id) return;
        if (!await ValidateAsync())
        {
            Ui.Info(DialogOwner, UiStrings.EffectMaker_ValidateFirst, UiStrings.EffectMaker_Title);
            return;
        }
        await AssetPublishDialog.RunAsync(DialogOwner, id);
    }

    /// <summary>
    /// 다른 효과로 바꾸거나 창을 닫기 전: 고친 것이 있으면 먼저 저장하고, 원문에 오류가 있어 저장할 수 없으면 저장·버림·취소를 묻는다. 계속해도 되면 true.
    /// </summary>
    private bool ConfirmDiscard()
    {
        _autosave.Cancel();
        if (Dirty && !Foreign && SourceParses() && Save()) return true;
        if (!Dirty) return true;
        var answer = Ui.Ask(DialogOwner, string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_UnsavedQuestion, CurrentName()), UiStrings.EffectMaker_Title,
            MessageButtons.YesNoCancel, MessageIcon.Question, okText: UiStrings.EffectMaker_Save, noText: UiStrings.EffectMaker_Discard);
        if (answer == DialogResult.Cancel || answer == DialogResult.None) return false;
        if (answer == DialogResult.Yes) return Save();
        // 버림: 다음 확인(창 닫기)에서 다시 묻지 않게
        _savedSource = _source;
        _savedScene = _scene;
        _sceneStale = false;
        return true;
    }

    // ───────────── 규칙·AI 칸 ─────────────

    /// <summary>규칙 창을 연다(이미 열려 있으면 앞으로). 열린 스크립트가 있으면 그 원문을 붙여 복사할 수 있다.</summary>
    private void ShowRules()
    {
        if (_rules is { } open)
        {
            open.Activate();
            return;
        }
        var window = new Ai.ScriptGuideWindow(() => _open ? _source : null);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_rules, window)) _rules = null;
        };
        _rules = window;
        window.Show(DialogOwner);
    }

    /// <summary>
    /// AI 칸을 열거나 닫는다. 보통 창이면 칸 너비만큼 창을 넓히고(화면 오른쪽을 넘으면 왼쪽으로 옮김) 닫으면 그만큼 줄인다 — 창 크기가 바뀌므로 칸은 바로 열고 닫는다.
    /// 본 창 탭 안·최대화·전체 화면이면 창 크기는 그대로 두고, 칸이 미끄러지듯 열리고 닫히며 가운데 원문 칸이 그만큼 좁아지고 넓어진다. 칸은 처음 열 때 만든다 —
    /// 편집기 MCP 서버 시작(처음 한 번, 몇 초 걸릴 수 있음)은 백그라운드에서 하고 그동안 칸에 준비 중 표시(<see cref="LoadAiPanelAsync"/>). 시작하지 못하면 칸을 닫는다.
    /// </summary>
    private void ShowAiPanel(bool open)
    {
        if (open == _aiHost.IsOpen) return;
        if (open && _aiPanel is null && !_aiLoading)
        {
            if (MainEditor() is not { } main)
            {
                AiPanelMemory.CloseQuietly(_aiToggle);
                return;
            }
            _aiHost.Child = new Border { Background = AppTheme.PanelBrush, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = BusySpinner.Busy(UiStrings.EffectMakerAi_Preparing) };
            _ = LoadAiPanelAsync(main);
        }
        double step = _aiHost.FullWidth;
        // 창 너비를 바꾸면(보통 창) 칸도 바로 — 미끄러지게 하면 넓어진 창 안에서 원문 칸이 넓어졌다가 다시 좁아진다
        bool animate = _dock is not null || WindowState != WindowState.Normal;
        // 본 창 탭 안에서는 창 크기를 건드리지 않는다(칸만 보이고 숨김 — 창으로 뗄 때 PopOut이 너비를 맞춤)
        if (_dock is not null) _aiGrowth = 0;
        else if (open)
        {
            _aiGrowth = WindowState == WindowState.Normal ? step : 0;
            MinWidth = BaseMinWidth + step;
            // 처음 띄울 때 이미 넓혀 두었으면 그대로(닫을 때 줄일 너비만 기억)
            if (_aiPreSized) _aiPreSized = false;
            else if (_aiGrowth > 0)
            {
                Width += _aiGrowth;
                if (Screens.ScreenFromWindow(this) is { } screen)
                {
                    int over = Position.X + (int)Math.Ceiling(Width * screen.Scaling) - screen.WorkingArea.Right;
                    if (over > 0) Position = new PixelPoint(Math.Max(screen.WorkingArea.X, Position.X - over), Position.Y);
                }
            }
        }
        else
        {
            MinWidth = BaseMinWidth;
            if (_aiGrowth > 0 && WindowState == WindowState.Normal) Width = Math.Max(BaseMinWidth, Width - _aiGrowth);
            _aiGrowth = 0;
        }
        _aiHost.SetOpen(open, animate);
        if (open) _aiPanel?.Activate();
    }

    /// <summary>AI 칸이 준비 중(편집기 MCP 서버를 시작하는 중).</summary>
    private bool _aiLoading;

    /// <summary>편집기 MCP 서버를 백그라운드에서 시작한 뒤 AI 칸을 만든다. 그 사이 창을 닫았으면 그만두고, 시작하지 못하면 칸을 닫는다.</summary>
    private async Task LoadAiPanelAsync(MainForm main)
    {
        _aiLoading = true;
        Ai.McpServer? mcp;
        try
        {
            mcp = await main.EnsureAiServerAsync(DialogOwner);
        }
        finally
        {
            _aiLoading = false;
        }
        if (_shutDown || _aiPanel is not null) return;
        if (mcp is null)
        {
            _aiHost.Child = null;
            AiPanelMemory.CloseQuietly(_aiToggle);
            return;
        }
        _aiPanel = Ai.ToolAiPanel.ForEffectMaker(mcp, ((Ai.IAiHost)main).Settings, main.ShowAiChat, () => _aiToggle.IsChecked = false, CanvasImage, PreviewFrame);
        _aiHost.Child = _aiPanel;
        if (_aiHost.IsOpen) _aiPanel.Activate();
    }

    // ───────────── AI 도구(PixelTools의 효과 만들기 도구가 부름) ─────────────

    /// <summary>열려 있는 효과 만들기(없으면 null).</summary>
    internal static EffectMakerWindow? Current => s_window;

    /// <summary>열린 스크립트가 있는지(목록에서 골랐거나 새로 만듦).</summary>
    internal bool HasScript => _open;

    /// <summary>열어 둔 스크립트의 에셋 ID(목록에서 연 것, 새 스크립트·열린 것이 없으면 null).</summary>
    internal string? ShownId => _open ? _shownId : null;

    /// <summary>열린 문서의 지금 프레임 합성(없으면 null) — AI 칸의 "캔버스 첨부".</summary>
    private PixelImage? CanvasImage()
        => _ctx.Project is { Frames.Count: > 0 } p ? p.Flatten(Math.Clamp(_ctx.CurrentFrame, 0, p.Frames.Count - 1)) : null;

    /// <summary>미리보기에 지금 보이는 칸(원본 보기면 효과 없는 견본, 장면이 있으면 장면 위, 그릴 것이 없으면 null) — AI 칸의 "미리보기 첨부".</summary>
    private PixelImage? PreviewFrame()
    {
        if (PreviewEffects() is not { Count: > 0 } effects || _program is null) return null;
        var chick = PreviewChicks.Load(_program.PreviewChick);
        var end = AssetPreview.EndChick(_program.PreviewEndChick);
        int steps = _program.PreviewFrames;
        int step = Math.Clamp(_preview.Index, 0, steps - 1);
        if (_scene is { } scene)
        {
            var render = new PreviewSceneRender(scene, effects, chick, steps, end, _program.PreviewMotion, _program.PreviewPlacement);
            return _original.On() ? render.Original(0) : render.Render(step);
        }
        return _original.On()
            ? AssetPreview.Original(effects, chick, 0, steps, end, _program.PreviewMotion, _program.PreviewPlacement)
            : AssetPreview.Render(effects, chick, step, steps, end, _program.PreviewMotion, _program.PreviewPlacement);
    }

    /// <summary>편집기의 지금 원문(줄바꿈을 정리한 것).</summary>
    internal string Source => _source;

    /// <summary>마지막으로 불러오거나 저장한 뒤 고친 것이 있는지.</summary>
    internal bool IsDirty => Dirty;

    /// <summary>열린 스크립트의 미리보기 장면(없으면 null) — AI 미리보기·실행 오류 확인이 장면 위에서 돌린다.</summary>
    internal PreviewScene? Scene => _open ? _scene : null;

    /// <summary>
    /// AI가 고친 미리보기 효과(<see cref="PreviewEffects"/>의 효과에 설정·그라데이션·공통 값을 덮은 것)를 미리보기 설정 값으로 옮긴다(설정 칸을 손으로 고친 것과 같음 —
    /// 원문·문서는 그대로 — 받은 효과도 손으로처럼 고칠 수 있음). 설정 칸을 다시 만들고 입력 기다림 없이 곧바로 다시 그린다.
    /// </summary>
    internal void SetPreviewFromAi(ScriptEffect effect)
    {
        ChangePreview(_ => effect);
        BuildScriptSettings();
        _debounce.Cancel();
        Rerender();
    }

    /// <summary>
    /// AI가 쓴 원문을 편집기에 넣는다: 열린 스크립트가 있으면 달라진 곳만 바꾸고(편집기 실행취소 한 단계, 커서·스크롤 유지 — 저장 전 상태가 됨),
    /// 없으면 새 스크립트(저장 전)로 연다. 미리보기·상태 칸은 입력 기다림 없이 곧바로 다시 그린다 — 해석은 바로(화면 스레드에서) 해서 돌아오면
    /// <see cref="PreviewEffects"/>가 새 원문의 효과다. 문서(프로젝트)는 건드리지 않는다.
    /// </summary>
    internal void SetSourceFromAi(string source)
    {
        if (Foreign) throw new InvalidOperationException(UiStrings.Assets_CopyToPersonalTip);
        source = ScriptEffectProgram.NormalizeSource(source);
        if (!_open)
        {
            _shownId = null;
            _entryId = null;
            Load(source, saved: false, parseNow: true);
            SelectInList(null);
            return;
        }
        _code.Replace(source);
        if (_source != _code.Text) Edited(); // 편집기의 TextChanged가 늦게 오는 경우
        _debounce.Cancel();
        Rerender(parseNow: true);
    }

    // ───────────── 조각 ─────────────

    private static TextBlock Hint(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, Margin = new Thickness(3, 2, 3, 4),
    };

    /// <summary>
    /// 칸 띠를 다시 만든다: 미리보기가 그려 둔 칸마다 작은 그림(같은 비트맵을 함께 씀 — 따로 그리지 않음)과 번호. 누르면 재생을 멈추고 그 칸을 본다.
    /// </summary>
    private void RebuildStrip()
    {
        _strip.Children.Clear();
        var frames = _preview.Frames;
        for (int i = 0; i < frames.Count; i++)
        {
            int index = i;
            var number = new TextBlock
            {
                Text = (i + 1).ToString(CultureInfo.CurrentCulture), FontSize = AppTheme.SmallFontSize, Foreground = AppTheme.DimTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var thumb = new Border
            {
                Child = new StackPanel { Children = { new FrameThumb(frames[i]) { Width = ThumbSize, Height = ThumbSize }, number } },
                BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3), Padding = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand),
            }.Tip(string.Format(CultureInfo.CurrentCulture, UiStrings.EffectMaker_FrameThumbTip, i + 1));
            thumb.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                ShowStep(index);
            };
            _strip.Children.Add(thumb);
        }
        _stripScroll.IsVisible = frames.Count > 0;
        HighlightStrip();
    }

    /// <summary>
    /// 보이는 칸의 작은 그림에 테두리를 두른다(재생 중이면 따라감). 띠는 저절로 밀지 않는다 — 재생 중에 띠가 움직이면 누르려던 칸이 달아난다.
    /// </summary>
    private void HighlightStrip()
    {
        for (int i = 0; i < _strip.Children.Count; i++)
        {
            var thumb = (Border)_strip.Children[i];
            bool shown = i == _preview.Index;
            thumb.BorderBrush = shown ? AppTheme.AccentBrush : Brushes.Transparent;
        }
    }

    /// <summary>칸 띠에서 고른 칸: 재생을 멈추고(효과 없이 보기도 끔) 그 칸을 보인다.</summary>
    private void ShowStep(int step)
    {
        if (_timer.IsEnabled) TogglePlay();
        if (_original.On()) _original.IsChecked = false;
        _preview.ShowStep(step);
    }

    private const int ThumbSize = 40;

    /// <summary>
    /// 미리보기: 체크무늬 위에 정수 배로 키운 칸(재생은 창의 타이머가 넘김), 원본 보기면 효과 없는 견본. 잘릴 캔버스가 있으면 그 밖은 효과 창처럼 흐리게
    /// (<see cref="LayerEffectsDialog.DrawWithCanvas"/>).
    /// </summary>
    private sealed class MakerPreview : Control
    {
        private WriteableBitmap?[] _frames = [];
        private WriteableBitmap? _original;
        private int _index;
        /// <summary>레이어에 넣으면 잘릴 캔버스(그림 좌표 — 병아리 캔버스). null이면 그림 전체를 그대로 그린다(장면).</summary>
        private Rectangle? _canvas;

        /// <summary>그린 칸들이 바뀜(칸 띠를 다시 만듦).</summary>
        public event Action? FramesChanged;

        /// <summary>보이는 칸 번호가 바뀜(재생으로 넘어가거나 고름).</summary>
        public event Action? IndexChanged;

        /// <summary>보이는 칸 번호(재생 중이면 넘어가는 칸).</summary>
        public int Index => _index;

        /// <summary>그려 둔 칸들(칸 띠가 같은 비트맵을 보임 — 다음 <see cref="SetFrames"/>에서 버림).</summary>
        public IReadOnlyList<WriteableBitmap?> Frames => _frames;

        private bool _showOriginal;

        public bool ShowOriginal
        {
            get => _showOriginal;
            set
            {
                _showOriginal = value;
                InvalidateVisual();
            }
        }

        /// <summary>
        /// 새 칸들로 바꾼다. 보던 칸 번호는 새 칸 수 안에서 그대로 둔다(멈춰 둔 칸에서 설정을 바꿔 볼 수 있게).
        /// <paramref name="canvas"/>가 있으면 그 밖은 흐리게 그린다.
        /// </summary>
        public void SetFrames(IReadOnlyList<PixelImage> frames, PixelImage? original, Rectangle? canvas = null)
        {
            var old = _frames;
            _canvas = canvas;
            _original?.Dispose();
            _frames = frames.Select(ImageUtil.ToBitmap).ToArray<WriteableBitmap?>();
            _original = original is null ? null : ImageUtil.ToBitmap(original);
            _index = Math.Clamp(_index, 0, Math.Max(0, _frames.Length - 1));
            FramesChanged?.Invoke();
            foreach (var frame in old) frame?.Dispose(); // 칸 띠가 새 비트맵으로 바뀐 뒤에 버린다
            InvalidateVisual();
        }

        public void Step()
        {
            if (_frames.Length <= 1 || _showOriginal) return;
            _index = (_index + 1) % _frames.Length;
            IndexChanged?.Invoke();
            InvalidateVisual();
        }

        /// <summary><paramref name="step"/>번째 칸을 보인다(칸 수 밖이면 무시).</summary>
        public void ShowStep(int step)
        {
            if (step < 0 || step >= _frames.Length) return;
            _index = step;
            IndexChanged?.Invoke();
            InvalidateVisual();
        }

        public override void Render(DrawingContext g)
        {
            var b = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.PanelBrush, b);
            g.DrawRectangle(new Pen(AppTheme.BorderBrush, 1), b.Deflate(0.5));
            var bmp = _showOriginal ? _original : _frames.Length > 0 ? _frames[Math.Min(_index, _frames.Length - 1)] : null;
            if (bmp is null) return;
            var area = b.Deflate(10);
            if (_canvas is { } canvas)
            {
                LayerEffectsDialog.DrawWithCanvas(g, bmp, new Size(bmp.PixelSize.Width, bmp.PixelSize.Height), area, canvas);
                return;
            }
            var src = new Rectangle(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height);
            double fit = Math.Min(area.Width / src.Width, area.Height / src.Height);
            ImageUtil.DrawFitted(g, bmp, src, area, fit >= 1 ? (int)Math.Floor(fit) : 0, checker: true);
        }
    }

    /// <summary>칸 띠의 작은 그림: 미리보기가 그려 둔 비트맵을 체크무늬 위에 맞춰 그린다.</summary>
    private sealed class FrameThumb(WriteableBitmap? bitmap) : Control
    {
        public override void Render(DrawingContext g)
        {
            var b = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.PanelBrush, b);
            if (bitmap is null) return;
            var src = new Rectangle(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height);
            double fit = Math.Min(b.Width / src.Width, b.Height / src.Height);
            ImageUtil.DrawFitted(g, bitmap, src, b, fit >= 1 ? (int)Math.Floor(fit) : 0, checker: true);
        }
    }
}
