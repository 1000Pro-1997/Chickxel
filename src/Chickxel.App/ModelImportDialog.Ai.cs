using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

/// <summary>
/// 3D 모델 탭의 AI 칸(<see cref="Ai.ToolAiPanel.ForModelMaker"/>): 사용자가 말로 부탁한 3D 모델을 AI가 직접 만들어(OBJ + 재질 색) 이 탭에 불러오고 픽셀 결과를 보며 고친다.
/// 칸은 창 오른쪽 끝에 위에서 아래까지 놓이고, 여는 단추는 '모델 열기…' 줄 오른쪽의 AI 단추다. 본 창 탭 안에 넣었을 때는 그 단추를 숨기고 위 막대 AI 단추가 칸을 연다
/// (<see cref="IWorkspaceAi"/>). 맡겨 연 것(<see cref="DialogBase.Host"/> — '3D 모델' 탭)에만 있다(파일 열기의 모달 창에는 없음).
/// AI 도구(<see cref="Ai.PixelTools"/>의 3D 모델 도구)가 쓰는 모델 바꾸기·보기 바꾸기·그려 보기도 여기 둔다.
/// </summary>
public sealed partial class ModelImportDialog : IWorkspaceAi
{
    /// <summary>AI 칸 너비(DIP).</summary>
    private const int AiPanelWidth = 380;

    private ToggleButton _aiToggle = null!;
    /// <summary>AI 칸 자리(오른쪽 끝 기둥 — 미끄러져 열리고, 닫으면 숨김).</summary>
    private SlidePanel _aiColumn = null!;
    private Ai.ToolAiPanel? _aiPanel;
    /// <summary>AI 칸이 준비 중(편집기 MCP 서버를 시작하는 중).</summary>
    private bool _aiLoading;
    /// <summary>처음 화면에 보일 때 AI가 연결돼 있으면 칸을 저절로 여는 확인을 시작했음(한 번만).</summary>
    private bool _aiAutoOpenChecked;
    /// <summary>AI 단추를 켜고 끈 횟수 — 저절로 열기 확인 중에 사용자가 직접 열고 닫았으면 건드리지 않게.</summary>
    private int _aiToggleCount;

    /// <summary>
    /// AI 칸과 여는 단추를 만든다(생성자에서): <paramref name="openModel"/>('모델 열기…') 줄 오른쪽에 AI 단추를 둔 줄을 돌려주고, 칸은 창 오른쪽 끝에 붙인다.
    /// 단추는 맡겨 열어 따로 뜬 창일 때만 보인다(탭 안이면 위 막대 AI 단추).
    /// </summary>
    private Control BuildAi(Control openModel)
    {
        _aiToggle = new ToggleButton
        {
            Content = Ui.IconLabel(VectorIcon.Bot, UiStrings.EffectMakerAi_Button),
            Padding = new Thickness(8, 1),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        }.Tip(UiStrings.ModelAi_ButtonTip);
        _aiToggle.IsCheckedChanged += (_, _) =>
        {
            _aiToggleCount++;
            ShowAiPanel(_aiToggle.On());
            HostMain?.UpdateAiButton();
        };
        // 높이는 받은 만큼만 채운다(내용에 맞춰 크기가 정해지는 따로 뜬 창에서 대화가 길어져도 창이 길어지지 않게)
        _aiColumn = new SlidePanel { PanelWidth = AiPanelWidth, Padding = new Thickness(12), FillHeightOnly = true };
        AddSidePanel(_aiColumn);
        OnScreenChanged += () =>
        {
            _aiToggle.IsVisible = IsHosted && DockHost is null;
            if (IsHosted && IsOnScreen && !_aiAutoOpenChecked)
            {
                _aiAutoOpenChecked = true;
                _ = OpenAiIfConnectedAsync();
            }
        };
        Closed += (_, _) => _aiPanel?.Shutdown();

        var row = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_aiToggle, Dock.Right);
        row.Children.Add(_aiToggle);
        row.Children.Add(openModel);
        return row;
    }

    /// <summary>AI 칸을 열 수 있는지: 맡겨 연 것('3D 모델' 탭)이면 늘(모델이 없어도 AI가 만들 수 있음).</summary>
    bool IWorkspaceAi.AiAvailable => IsHosted;

    bool IWorkspaceAi.AiOpen => _aiToggle.On();

    void IWorkspaceAi.ToggleAi() => _aiToggle.IsChecked = !_aiToggle.On();

    string IWorkspaceAi.AiButtonTip => UiStrings.ModelAi_ButtonTip;

    /// <summary>
    /// 처음 화면에 보일 때: 고른 AI(AI 채팅 창과 같은 설정)의 CLI가 있고 로그인돼 있으면 AI 칸을 연다(효과 만들기가 AI 칸을 열고 시작하듯).
    /// 로그인 확인은 CLI를 돌려 잠깐 걸리므로 기다리지 않고, 그 사이 사용자가 AI 단추를 켜거나 껐거나 창을 닫았으면 그대로 둔다. 연결돼 있지 않으면 아무것도 하지 않는다.
    /// </summary>
    private async Task OpenAiIfConnectedAsync()
    {
        if (HostMain is not Ai.IAiHost host) return;
        int toggles = _aiToggleCount;
        var provider = Ai.AiProvider.FromId(host.Settings.ChatProvider);
        if (provider.Locate(host.Settings) is not { } path) return;
        var status = await provider.GetAuthStatusAsync(path);
        if (!status.LoggedIn || !IsHosted || toggles != _aiToggleCount || _aiToggle.On()) return;
        _aiToggle.IsChecked = true;
    }

    /// <summary>
    /// AI 칸을 열거나 닫는다(미끄러지듯 — 옆 설정·미리보기가 그만큼 좁아짐). 칸은 처음 열 때 만든다 — 편집기 MCP 서버 시작(처음 한 번, 몇 초 걸릴 수 있음)은
    /// 백그라운드에서 하고 그동안 칸에 준비 중 표시(<see cref="LoadAiPanelAsync"/>). 시작하지 못하면 칸을 닫는다. 따로 뜬 창은 내용에 맞춰 크기가 정해지므로 칸만큼
    /// 저절로 넓어진다.
    /// </summary>
    private void ShowAiPanel(bool open)
    {
        if (open == _aiColumn.IsOpen) return;
        if (open && _aiPanel is null && !_aiLoading)
        {
            if (HostMain is not { } main)
            {
                _aiToggle.IsChecked = false;
                return;
            }
            _aiColumn.Child = new Border { Background = AppTheme.PanelBrush, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = BusySpinner.Busy(UiStrings.EffectMakerAi_Preparing) };
            _ = LoadAiPanelAsync(main);
        }
        _aiColumn.SetOpen(open);
        if (open) _aiPanel?.Activate();
    }

    /// <summary>편집기 MCP 서버를 백그라운드에서 시작한 뒤 AI 칸을 만든다. 그 사이 닫혔으면 그만두고, 시작하지 못하면 칸을 닫는다.</summary>
    private async Task LoadAiPanelAsync(MainForm main)
    {
        _aiLoading = true;
        Ai.McpServer? mcp;
        try
        {
            mcp = await main.EnsureAiServerAsync(HostWindow);
        }
        finally
        {
            _aiLoading = false;
        }
        if (!IsHosted || _aiPanel is not null) return;
        if (mcp is null)
        {
            _aiColumn.Child = null;
            _aiToggle.IsChecked = false;
            return;
        }
        var context = ((Ai.IAiHost)main).Context;
        _aiPanel = Ai.ToolAiPanel.ForModelMaker(mcp, ((Ai.IAiHost)main).Settings, main.ShowAiChat, () => _aiToggle.IsChecked = false,
            () => context.Project is { Frames.Count: > 0 } p ? p.Flatten(Math.Clamp(context.CurrentFrame, 0, p.Frames.Count - 1)) : null,
            () => _scene is null ? null : _lastPixel);
        _aiColumn.Child = _aiPanel;
        if (_aiColumn.IsOpen) _aiPanel.Activate();
    }

    // ───────────── AI 도구(PixelTools의 3D 모델 도구가 부름) ─────────────

    /// <summary>지금 모델의 이름(파일 이름, 파일 없이 받은 장면이면 장면 이름).</summary>
    internal string ModelName => _fileName;

    /// <summary>읽은 장면(원본 색 바꾸기 전, 모델이 없으면 null).</summary>
    internal ModelScene? LoadedScene => _baseScene;

    /// <summary>원본 칸에서 바꾼 색 수(원래 바탕 색 → 새 색).</summary>
    internal int ChangedColors => _colorMap.Count;

    /// <summary>
    /// AI가 만든 모델 파일(<paramref name="path"/> — 이미 읽은 <paramref name="scene"/>)로 바꾼다: 사용자가 그 파일을 연 것과 같다(요약·파일 이름·픽셀 결과가 새 모델로,
    /// 크기·카메라·빛·프리셋 같은 설정은 그대로, 원본 색 바꾸기는 비움).
    /// </summary>
    internal void ShowAiModel(string path, ModelScene scene) => UseScene(scene, path);

    /// <summary>AI가 정한 보기(카메라·빛·밝기·크기)로 바꾼다 — 맞춤 범위와 프레임 설정은 그대로.</summary>
    internal void ApplyAiView(ModelRenderSettings look) => ApplyLook(look, FitOverride);

    /// <summary>
    /// 지금 설정·프레임 막대 자리의 원본 칸(부드럽게, 긴 변 <paramref name="smoothSide"/>)과 픽셀 결과를 작업 스레드에서 그린다(미리보기와 같은 그림).
    /// 모델이 없으면 <see cref="InvalidOperationException"/>.
    /// </summary>
    internal Task<(PixelImage Original, PixelImage Pixel, ModelRenderSettings View)> RenderForAiAsync(int smoothSide)
    {
        var scene = _scene ?? throw new InvalidOperationException("no model");
        var options = FrameOptions;
        var settings = RenderSettings;
        var fitOverride = FitOverride;
        int index = (int)_frame.Value;
        bool free = FreeTurn;
        var posed = _posed is { } p && p.Options == options && ReferenceEquals(p.Scene, scene) ? p : ((ModelScene, ModelFrameOptions, IReadOnlyList<ModelFrame>, PosedMesh[], ModelBounds)?)null;
        return Task.Run(() =>
        {
            var (_, _, frames, poses, fit) = posed ?? Pose(scene, options, fitOverride, CancellationToken.None);
            var (pixel, original, view) = RenderFrame(poses, frames, fit, settings, index, free, smoothSide, 4, CancellationToken.None);
            return (original.Image, pixel, view);
        });
    }
}
