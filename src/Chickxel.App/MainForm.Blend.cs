using Avalonia.Controls;
using Chickxel.App.Localization;

namespace Chickxel.App;

// 프레임·레이어 메뉴의 "블렌드·클리핑·마스크" 하위 메뉴(지금 레이어에): 블렌드·불투명도 창, 아래 레이어에 클리핑, 마스크 레이어로, 마스크 더하기.
public sealed partial class MainForm
{
    private MenuItem? _miClipToBelow, _miMaskLayer, _miAddMask;

    /// <summary>하위 메뉴를 만든다(명령은 <see cref="DocCmd"/>로 등록 — 단축키를 붙일 수 있음). 열 때마다 지금 레이어의 상태로 체크를 맞춘다.</summary>
    private MenuItem BuildBlendMenu()
    {
        var menu = new MenuItem { Header = MenuHeader(UiStrings.Blend_MenuGroup, null) };
        AddItems(menu,
            DocCmd("레이어 블렌드·불투명도…", UiStrings.Blend_MenuSettings, _timeline.EditLayerBlending),
            _miClipToBelow = Checkable(DocCmd("아래 레이어에 클리핑", UiStrings.Blend_MenuClip, _timeline.ToggleClipToBelow)),
            _miMaskLayer = Checkable(DocCmd("마스크 레이어로", UiStrings.Blend_MenuMask, _timeline.ToggleMaskLayer)),
            _miAddMask = DocCmd("마스크 더하기", UiStrings.Blend_MenuAddMask, _timeline.AddMaskLayer));
        menu.SubmenuOpened += (_, _) => UpdateBlendItems();
        _docItems.Add(menu);
        return menu;
    }

    /// <summary>지금 레이어에 맞춰 체크·쓸 수 있는지를 맞춘다(마스크 레이어에서는 클리핑·마스크 더하기를 끔).</summary>
    private void UpdateBlendItems()
    {
        if (_ctx.Project is not { } p || _ctx.CurrentLayer < 0 || _ctx.CurrentLayer >= p.Layers.Count) return;
        var layer = p.Layers[_ctx.CurrentLayer];
        _miClipToBelow!.IsChecked = layer.ClipToBelow;
        _miClipToBelow.IsEnabled = !layer.IsMask;
        _miMaskLayer!.IsChecked = layer.IsMask;
        _miAddMask!.IsEnabled = !layer.IsMask;
    }
}
