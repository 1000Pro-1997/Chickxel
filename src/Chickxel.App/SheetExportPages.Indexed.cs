using System.Globalization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

// 인덱스 색 모드 문서의 시트 내보내기: "인덱스 PNG로 쓰기" 선택(형식이 PNG일 때만 보임, 기본 켜짐)과, 미리보기 시트에 팔레트 밖 색(레이어 효과·불투명도·타일)이
// 있으면 가장 가까운 팔레트 색으로 맞춰 쓰인다는 알림. 256색 + 투명이라 RGBA로 쓰이는 경우도 알린다.
public sealed partial class SheetExportPages
{
    /// <summary>지금 미리보기에 만든 시트 그림들(인덱스 PNG로 쓸 때 달라지는 픽셀을 셈).</summary>
    private readonly List<PixelImage> _indexedImages = [];
    private TextBlock _indexedNote = null!;

    private Control IndexedPngOptions()
    {
        var toggle = Toggle(UiStrings.Export_IndexedPng, p => X(p).IndexedPng, (p, v) => X(p).IndexedPng = v, UiStrings.Export_IndexedPng).Tip(UiStrings.Export_IndexedPngTip);
        _indexedNote = Note("");
        _indexedNote.MaxWidth = 360;
        _indexedNote.HorizontalAlignment = HorizontalAlignment.Left;
        _indexedNote.IsVisible = false;
        var box = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Spacing = 2, Children = { toggle, _indexedNote } };
        _refresh.Add(p =>
        {
            box.IsVisible = p.IsIndexed && X(p).ImageFormat == ExportImageFormat.Png;
            // 색 바꾸기용(흰색 명암)은 팔레트와 다른 색을 만들므로 RGBA로 쓴다.
            toggle.IsEnabled = !X(p).TintBase;
        });
        return box;
    }

    /// <summary>미리보기 시트를 인덱스 PNG로 쓸 때 달라지는 것(팔레트에 맞춰지는 픽셀 수, RGBA로 쓰이는 그림)을 알린다. 달라지는 것이 없으면 숨긴다.</summary>
    private void SyncIndexedNote(SpriteProject p)
    {
        string text = "";
        if (ProjectExport.IndexedPngPalette(p, X(p)) is { } palette && _indexedImages.Count > 0)
        {
            var check = ProjectExport.CheckIndexedPng(_indexedImages, palette);
            var lines = new List<string>();
            if (check.Snapped > 0) lines.Add(UiStrings.FormatExport_IndexedPngSnapped(count: check.Snapped.ToString("N0", CultureInfo.CurrentCulture)));
            if (check.NoRoom) lines.Add(UiStrings.Export_IndexedPngNoRoom);
            text = string.Join("\n", lines);
        }
        _indexedImages.Clear();
        _indexedNote.Text = text;
        _indexedNote.IsVisible = text.Length > 0;
    }
}
