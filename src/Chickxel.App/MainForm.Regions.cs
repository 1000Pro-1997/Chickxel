using Chickxel.App.Localization;

namespace Chickxel.App;

// 영역(히트박스·액션 포인트): 보기 메뉴·캔버스 막대의 "영역 표시", 프레임·레이어 메뉴의 "영역…"(영역 창).
public sealed partial class MainForm
{
    private ToggleButton _cbRegions = null!;
    private MenuItem _miRegions = null!;

    /// <summary>영역 명령을 메뉴에 넣는다: 보기 메뉴의 피벗 표시 바로 아래 "영역 표시", 프레임·레이어 메뉴 끝에 "영역…".</summary>
    private void AddRegionCommands(MenuItem view, MenuItem frame)
    {
        _miRegions = Checkable(Cmd("영역 표시", MainStrings.Menu_View_ShowRegions, () => SetShowRegions(!_canvas.ShowRegions)));
        view.Items.Insert(view.Items.IndexOf(_miPivot) + 1, _miRegions);
        AddItems(frame,
            new Separator(),
            WithIcon(DocCmd("영역(히트박스·액션 포인트)…", MainStrings.Menu_FrameLayer_Regions, ShowRegions), VectorIcon.Square));
    }

    private void SetShowRegions(bool on)
    {
        _canvas.ShowRegions = on;
        UpdateToolUi();
    }

    private void SyncRegionView() => _cbRegions.IsChecked = _miRegions.IsChecked = _canvas.ShowRegions;

    /// <summary>영역 창을 열고 영역 도구로 바꾼다(캔버스에서 바로 끌어 고칠 수 있게 — 타일맵·3D 레이어 화면에서는 도구를 바꾸지 않음).</summary>
    private void ShowRegions()
    {
        if (!_ctx.HasProject) return;
        if (!_ctx.IsTilemapSelected && !_ctx.IsModelSelected) PickTool(ToolKind.Region);
        RegionsWindow.Open(_ctx, this);
    }
}
