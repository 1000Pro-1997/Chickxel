using Chickxel.App.Localization;

namespace Chickxel.App;

// 편집 > 색 모드: RGB 색 / 인덱스 색…(지금 모드에 체크) / 팔레트 정리…. 실제 일은 색 패널의 문서 팔레트 쪽이 한다(문서 팔레트 메뉴와 같은 동작).
public sealed partial class MainForm
{
    private MenuItem BuildColorModeMenu()
    {
        var rgb = Checkable(DocCmd("색 모드: RGB 색", MainStrings.Menu_Edit_ColorMode_Rgb, _colors.ConvertDocumentToRgb));
        var indexed = Checkable(DocCmd("색 모드: 인덱스 색…", MainStrings.Menu_Edit_ColorMode_Indexed, _colors.ConvertDocumentToIndexed));
        var cleanup = DocCmd("팔레트 정리…", MainStrings.Menu_Edit_ColorMode_Cleanup, _colors.OpenPaletteCleanup);
        var menu = new MenuItem { Header = MenuHeader(MainStrings.Menu_Edit_ColorMode, null) };
        menu.Items.Add(rgb);
        menu.Items.Add(indexed);
        menu.Items.Add(new Separator());
        menu.Items.Add(cleanup);
        // 누르면 체크가 저절로 뒤집히므로(전환 창을 취소해도) 열 때마다 지금 문서의 모드로 맞춘다.
        menu.SubmenuOpened += (_, _) =>
        {
            bool isIndexed = _ctx.Project is { IsIndexed: true };
            rgb.IsChecked = _ctx.HasProject && !isIndexed;
            indexed.IsChecked = isIndexed;
            cleanup.IsEnabled = _ctx.Project is { Palette.Count: > 0 };
        };
        return menu;
    }
}
