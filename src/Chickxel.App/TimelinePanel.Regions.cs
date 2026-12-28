using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 타임라인의 영역·사용자 데이터 관련: 레이어 메뉴의 "사용자 데이터…", 프레임 머리글의 영역 키 표시.
public sealed partial class TimelinePanel
{
    /// <summary>레이어 메뉴: 그 레이어의 사용자 데이터(게임 코드가 읽을 글)를 고친다. 이미 있으면 체크 표시.</summary>
    private MenuItem UserDataItem(SpriteProject p, int index)
    {
        var item = Item(UiStrings.UserData_LayerMenu, () => EditLayerUserData(index));
        if (p.Layers[index].UserData.Length > 0)
        {
            item.ToggleType = MenuItemToggleType.CheckBox;
            item.IsChecked = true;
        }
        return item;
    }

    private void EditLayerUserData(int index)
    {
        if (P is not { } p || index >= p.Layers.Count) return;
        var layer = p.Layers[index];
        var title = string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.UserData_LayerTitle, layer.Name);
        if (UserDataDialog.Ask(this, title, layer.UserData) is not { } text) return;
        int at = p.IndexOf(layer);
        if (at >= 0) _ctx.Structural(() => p.SetLayerUserData(at, text));
    }

    private sealed partial class TimelineGrid
    {
        /// <summary>
        /// 프레임 머리글의 영역 키 표시(왼쪽 위 작은 마름모): 고른 영역이 그 프레임에 키를 두었으면 그 영역 색으로(모양 키는 채운 마름모, '없음' 키는 빈 마름모),
        /// 영역 도구인데 고른 영역이 없으면 어느 영역이든 키가 있는 프레임에 흐린 마름모.
        /// </summary>
        private void DrawRegionKeyMark(DrawingContext g, SpriteProject p, int frame, double x)
        {
            if (p.Regions.Count == 0) return;
            IBrush brush;
            bool filled = true;
            if (Ctx.SelectedRegionObject is { } region)
            {
                if (region.KeyAt(frame) is not { } key) return;
                brush = AppTheme.Brush(region.Color.ToColor());
                filled = key.Shape is not null;
            }
            else
            {
                if (Ctx.Tool != ToolKind.Region || !p.Regions.Any(r => r.HasKey(frame))) return;
                brush = AppTheme.DimTextBrush;
            }
            var at = _thumbnails ? new Rect(x + 2, TagH + 2, 10, 10) : new Rect(x + 1, TagH + 19, 8, 8);
            VectorIcons.Draw(g, VectorIcon.Diamond, at, at.Width - 1, brush, strokeWidth: 1.5, filled: filled);
        }
    }
}
