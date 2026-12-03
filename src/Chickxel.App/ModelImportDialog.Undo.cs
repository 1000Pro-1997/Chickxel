using System.Text.Json;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

// 3D 모델 창의 설정 실행 취소: 그리기·프레임 설정(카메라·빛·픽셀 다듬기·외곽선·출력)을 바꾸고 잠시 멈추면 그 전 모습을 한 단계로 남긴다
// (끄는 동안·숫자를 굴리는 동안의 변경은 한 단계로 모음). Ctrl(⌘)+Z = 되돌리기, Ctrl(⌘)+Shift+Z·Ctrl+Y = 다시 — 이 창(탭)이 키를 받을 때만.
public sealed partial class ModelImportDialog : IWorkspaceUndo
{
    /// <summary>설정 한 모습(비교는 JSON 글로 — 목록 값도 내용으로 비교).</summary>
    private sealed record SettingsState(ModelRenderSettings Render, ModelFrameOptions Frames, string Key);

    private const int MaxSettingsUndo = 100;
    /// <summary>바꾼 뒤 이만큼 멈추면 한 단계로 묶는다(ms).</summary>
    private const int SettleMs = 500;

    private readonly List<SettingsState> _settingsUndo = [], _settingsRedo = [];
    /// <summary>마지막으로 한 단계로 남긴(멈춘) 설정 — 다음 변경이 멈추면 이 모습이 되돌릴 단계가 된다.</summary>
    private SettingsState? _settled;
    private DispatcherTimer? _settleTimer;
    private bool _restoringSettings;

    /// <summary>창을 다 만든 뒤: 지금 설정을 시작 모습으로 두고 실행 취소 키를 받는다.</summary>
    private void InitSettingsUndo()
    {
        _settled = CaptureSettings();
        AddRootHandler(KeyDownEvent, OnUndoKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    /// <summary>실행 취소 목록을 비우고 지금 설정을 시작 모습으로(다른 창에서 넘겨받은 모습으로 새로 시작할 때).</summary>
    private void ResetSettingsUndo()
    {
        if (_settled is null) return;
        _settleTimer?.Stop();
        _settingsUndo.Clear();
        _settingsRedo.Clear();
        _settled = CaptureSettings();
    }

    private SettingsState CaptureSettings()
    {
        var (render, frames) = (RenderSettings, FrameOptions);
        return new SettingsState(render, frames, JsonSerializer.Serialize(render) + "\n" + JsonSerializer.Serialize(frames));
    }

    /// <summary>설정이 바뀜(<see cref="Sync"/> 끝): 잠시 멈추면 그 전 모습을 실행 취소 단계로.</summary>
    private void SettingsChanged()
    {
        if (_restoringSettings || _settled is null) return;
        _settleTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(SettleMs), DispatcherPriority.Background, (_, _) => SettleSettings());
        _settleTimer.Stop();
        _settleTimer.Start();
    }

    /// <summary>바뀐 설정을 한 단계로 남긴다(그대로면 아무것도 안 함).</summary>
    private void SettleSettings()
    {
        _settleTimer?.Stop();
        if (_settled is not { } before) return;
        var now = CaptureSettings();
        if (now.Key == before.Key) return;
        _settingsUndo.Add(before);
        if (_settingsUndo.Count > MaxSettingsUndo) _settingsUndo.RemoveAt(0);
        _settingsRedo.Clear();
        _settled = now;
    }

    public bool UndoStep() => StepSettings(_settingsUndo, _settingsRedo);

    public bool RedoStep() => StepSettings(_settingsRedo, _settingsUndo);

    private bool StepSettings(List<SettingsState> from, List<SettingsState> to)
    {
        SettleSettings();
        if (from.Count == 0) return false;
        var state = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(CaptureSettings());
        _restoringSettings = true;
        try
        {
            Load(state.Render, state.Frames);
        }
        finally
        {
            _restoringSettings = false;
        }
        _settled = CaptureSettings();
        return true;
    }

    /// <summary>되돌리기·다시 키(숫자 칸 안에서도 — 그 칸의 글자 되돌리기 대신 설정을). 다른 글자 입력란은 그 칸이 받는다.</summary>
    private void OnUndoKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !Ui.HasCommand(e.KeyModifiers)) return;
        if (e.Source is TextBox box && Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<NumericUpDown>(box) is null) return;
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool? undo = e.Key switch
        {
            Key.Z => !shift,
            Key.Y when !shift => false,
            _ => null,
        };
        if (undo is not { } u) return;
        if (u) UndoStep();
        else RedoStep();
        e.Handled = true;
    }
}
