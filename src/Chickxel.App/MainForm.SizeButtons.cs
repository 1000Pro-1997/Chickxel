using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Chickxel.App.Localization;

namespace Chickxel.App;

// 왼쪽 도구 막대의 캔버스 크기·레이어 전체 변형 단추: 도구 칸 아래에 자리가 남을 때만 보인다(스크롤을 만들지 않음).
public sealed partial class MainForm
{
    private const string CanvasSizeCommand = "편집/캔버스 크기…", LayerSizeCommand = "편집/레이어 크기…";

    private ToggleButton _tbCanvasSize = null!, _tbLayerSize = null!;

    /// <summary>캔버스 크기·레이어 전체 변형 단추 묶음. 그 모드에 있는 동안 눌린 모양이다(끝내기는 Enter·Esc나 도구 설정의 단추).</summary>
    private StackPanel BuildSizeButtons()
    {
        _tbCanvasSize = ToolBarButton(Icons.CanvasSize, "");
        _tbLayerSize = ToolBarButton(Icons.LayerSize, "");
        _tbCanvasSize.Click += (_, _) => { BeginCanvasResize(); SyncSizeButtons(); };
        _tbLayerSize.Click += (_, _) => { BeginLayerTransform(); SyncSizeButtons(); };
        ToolTip.SetShowOnDisabled(_tbCanvasSize, true);
        ToolTip.SetShowOnDisabled(_tbLayerSize, true);
        _ctx.CanvasResizeChanged += (_, _) => SyncSizeButtons();
        _ctx.TransformChanged += (_, _) => SyncSizeButtons();
        return new StackPanel { Spacing = 1, Margin = new Thickness(0, 6, 0, 0), Children = { _tbCanvasSize, _tbLayerSize } };
    }

    /// <summary>
    /// 도구 칸(<paramref name="tools"/>)이 스크롤 없이 다 보이고도 <paramref name="group"/>이 들어갈 높이가 남을 때만 보인다.
    /// 묶음을 뺀 높이로 재므로 보이고 숨는 일이 되풀이되지 않는다.
    /// </summary>
    private static void ShowWhenRoom(StackPanel tools, Control group)
    {
        double height = 0;
        void Update()
        {
            if (tools.Parent is not Control { Bounds.Height: > 0 } view) return;
            if (group.IsVisible && group.DesiredSize.Height > 0) height = group.DesiredSize.Height + tools.Spacing;
            if (height <= 0) return;
            double rest = tools.DesiredSize.Height - (group.IsVisible ? height : 0);
            bool room = rest + height <= view.Bounds.Height;
            if (group.IsVisible != room) group.IsVisible = room;
        }
        tools.LayoutUpdated += (_, _) => Update();
    }

    /// <summary>눌림(그 모드에 있는지)과 켜짐(레이어 단추는 편집 메뉴 항목처럼 타일맵·3D 레이어에서 꺼짐)을 맞춘다.</summary>
    private void SyncSizeButtons()
    {
        _tbCanvasSize.IsChecked = _ctx.IsCanvasResizing;
        _tbLayerSize.IsChecked = _ctx.IsLayerTransform;
        SetSizeButtonEnabled(_tbCanvasSize, _ctx.HasProject);
        SetSizeButtonEnabled(_tbLayerSize, _ctx.HasProject && !_ctx.IsTilemapSelected && !_ctx.IsModelSelected);

        static void SetSizeButtonEnabled(ToggleButton b, bool on)
        {
            b.IsEnabled = on;
            if (b.Content is Image icon) icon.Opacity = on ? 1 : 0.35;
        }
    }

    /// <summary>우클릭 메뉴(미리보기·문서 탭)의 "캔버스 크기…" 글자와 지금 단축키.</summary>
    private string CanvasResizeMenuText => KeyHint(MainStrings.Menu_Edit_BeginCanvasResize_121, CanvasSizeCommand);

    /// <summary>풍선: 메뉴 이름 (단축키) + 하는 일. 단축키를 바꾸면 다시 부른다.</summary>
    private void RefreshSizeButtonTips()
    {
        _tbCanvasSize.Tip(KeyHint(MainStrings.Menu_Edit_BeginCanvasResize_121.TrimEnd('…'), CanvasSizeCommand) + "\n" + UiStrings.ToolBar_CanvasSizeTip);
        _tbLayerSize.Tip(KeyHint(MainStrings.Menu_Edit_BeginLayerResize.TrimEnd('…'), LayerSizeCommand) + "\n" + UiStrings.ToolBar_LayerSizeTip);
    }
}
