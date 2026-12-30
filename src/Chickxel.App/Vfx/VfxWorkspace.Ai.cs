using Chickxel.Core.Vfx;
using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// VFX 탭의 AI 칸(<see cref="Ai.ToolAiPanel.ForVfx"/>): 사용자가 말로 부탁한 파티클 효과를 AI가 VFX 도구(<see cref="Ai.PixelTools"/>)로 이 화면의 효과에 만들고
/// 미리보기 띠를 보며 고친다. 칸은 창 오른쪽 끝에 위에서 아래까지 놓이고, 따로 뜬 창이면 아래 단추 줄 왼쪽의 AI 단추가, 본 창 탭 안이면 위 막대 AI 단추가 연다
/// (<see cref="IWorkspaceAi"/>).
/// </summary>
internal sealed partial class VfxWorkspace : IWorkspaceAi, Ai.IVfxTarget
{
    /// <summary>AI 칸 너비(DIP).</summary>
    private const int AiPanelWidth = 380;

    private ToggleButton _aiToggle = null!;
    /// <summary>AI 칸 자리(오른쪽 끝 기둥 — 미끄러져 열리고, 닫으면 숨김).</summary>
    private SlidePanel _aiColumn = null!;
    private Ai.ToolAiPanel? _aiPanel;
    /// <summary>AI 칸이 준비 중(편집기 MCP 서버를 시작하는 중).</summary>
    private bool _aiLoading;

    /// <summary>연 VFX가 받은 것(처음 고칠 때 내 사본이 됨) — AI 도구가 알림.</summary>
    internal bool IsReceived => _received;

    bool Ai.IVfxTarget.IsReceived => IsReceived;
    VfxMotion Ai.IVfxTarget.PreviewMotion { get => PreviewMotion; set => PreviewMotion = value; }
    double Ai.IVfxTarget.PreviewSpeed { get => PreviewSpeed; set => PreviewSpeed = value; }
    VfxPreviewProp Ai.IVfxTarget.PreviewProp { get => PreviewProp; set => PreviewProp = value; }
    VfxBakeOptions Ai.IVfxTarget.StripOptions(VfxMotion motion, double seconds, double fps) => StripOptions(motion, seconds, fps);

    /// <summary>AI 칸과 여는 단추를 만든다(생성자에서). 단추는 따로 뜬 창일 때만 보인다(탭 안이면 위 막대 AI 단추).</summary>
    private void BuildAi()
    {
        _aiToggle = new ToggleButton
        {
            Content = Ui.IconLabel(VectorIcon.Bot, UiStrings.EffectMakerAi_Button),
            Padding = new Thickness(8, 1),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        }.Tip(UiStrings.VfxAi_ButtonTip);
        _aiToggle.IsCheckedChanged += (_, _) =>
        {
            ShowAiPanel(_aiToggle.On());
            HostMain?.UpdateAiButton();
        };
        AiPanelMemory.Track(_aiToggle, AiPanelMemory.Vfx);
        _aiColumn = new SlidePanel { PanelWidth = AiPanelWidth, Padding = new Thickness(0, 4, 4, 4) };
        AddSidePanel(_aiColumn);
        AddFooterLeft(_aiToggle);
        // 처음 화면에 보일 때 AI 칸을 연다(사용자가 닫아 두었으면 그대로 — AiPanelMemory)
        bool autoOpened = false;
        OnScreenChanged += () =>
        {
            _aiToggle.IsVisible = IsHosted && (DockHost is null || _ownAiToggle);
            if (IsHosted && IsOnScreen && !autoOpened)
            {
                autoOpened = true;
                if (AiPanelMemory.ShouldOpen(AiPanelMemory.Vfx) && !_aiToggle.On()) _aiToggle.IsChecked = true;
            }
        };
        Closed += (_, _) => _aiPanel?.Shutdown();
    }

    /// <summary>기능 제작을 따로 뜬 창으로 써서 본 창 위 막대 AI 단추가 이 칸을 열지 못함(아래 줄에 이 화면의 AI 단추를 보임).</summary>
    private bool _ownAiToggle;

    /// <summary>아래 줄의 AI 단추를 보일지(기능 제작이 따로 뜬 창이면 true — 본 창 탭 안이면 위 막대 AI 단추가 엶).</summary>
    internal void SetOwnAiToggle(bool own)
    {
        _ownAiToggle = own;
        _aiToggle.IsVisible = IsHosted && (DockHost is null || own);
    }

    bool IWorkspaceAi.AiAvailable => IsHosted;

    bool IWorkspaceAi.AiOpen => _aiToggle.On();

    void IWorkspaceAi.ToggleAi() => _aiToggle.IsChecked = !_aiToggle.On();

    string IWorkspaceAi.AiButtonTip => UiStrings.VfxAi_ButtonTip;

    /// <summary>AI 칸을 열거나 닫는다. 칸은 처음 열 때 만든다(편집기 MCP 서버 시작은 백그라운드 — 그동안 준비 중 표시, 시작하지 못하면 닫음).</summary>
    private void ShowAiPanel(bool open)
    {
        if (open == _aiColumn.IsOpen) return;
        if (open && _aiPanel is null && !_aiLoading)
        {
            _aiColumn.Child = new Border { Background = AppTheme.PanelBrush, BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = BusySpinner.Busy(UiStrings.EffectMakerAi_Preparing) };
            _ = LoadAiPanelAsync();
        }
        _aiColumn.SetOpen(open);
        if (open) _aiPanel?.Activate();
    }

    private async Task LoadAiPanelAsync()
    {
        _aiLoading = true;
        Ai.McpServer? mcp;
        try
        {
            mcp = await _main.EnsureAiServerAsync(HostWindow);
        }
        finally
        {
            _aiLoading = false;
        }
        if (_shutDown || _aiPanel is not null) return;
        if (mcp is null)
        {
            _aiColumn.Child = null;
            AiPanelMemory.CloseQuietly(_aiToggle);
            return;
        }
        _aiPanel = Ai.ToolAiPanel.ForVfx(mcp, _settings, _main.ShowAiChat, () => _aiToggle.IsChecked = false,
            () => _ctx.Project is { Frames.Count: > 0 } p ? p.Flatten(Math.Clamp(_ctx.CurrentFrame, 0, p.Frames.Count - 1)) : null,
            PreviewForAi);
        _aiColumn.Child = _aiPanel;
        if (_aiColumn.IsOpen) _aiPanel.Activate();
    }

    /// <summary>"미리보기 첨부": 효과 한가운데 때의 한 장(어두운 바탕 — 빈 그림이면 null).</summary>
    private PixelImage? PreviewForAi()
    {
        var strip = PreviewStrip(5);
        var frame = strip[strip.Count / 2];
        if (frame.Pixels.All(c => c.A == 0)) return null;
        var image = new PixelImage(frame.Width, frame.Height);
        var back = new Color32(24, 24, 32, 255);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = Color32.BlendOver(back, frame.Pixels[i]);
        return image;
    }
}
