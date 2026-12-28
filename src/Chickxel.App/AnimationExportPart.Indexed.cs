using System.Globalization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

// 인덱스 색 모드 문서의 애니메이션 내보내기: 프레임마다 PNG는 "인덱스 PNG로 쓰기"(기본 켜짐)를 고를 수 있고, GIF는 문서 팔레트를 전역 팔레트로 쓴다.
// 합성 결과에 팔레트 밖 색(레이어 효과·불투명도·타일·배경색)이 있으면 가장 가까운 팔레트 색으로 맞춰 쓰인다는 것을 정보 줄에 알린다.
public sealed partial class AnimationExportPart
{
    private CheckBox _indexedPng = null!;
    private GroupBox _indexedGroup = null!;

    private GroupBox BuildIndexedGroup()
    {
        _indexedPng = Ui.Check(UiStrings.Export_IndexedPng, true).Tip(UiStrings.Export_IndexedPngTip);
        _indexedPng.IsCheckedChanged += (_, _) =>
        {
            Store();
            UpdateInfo();
        };
        _indexedGroup = Ui.Group(UiStrings.Export_PngGroup, Ui.Stack(_indexedPng));
        _indexedGroup.Background = Brushes.Transparent;
        _indexedGroup.IsVisible = false;
        return _indexedGroup;
    }

    /// <summary>프레임마다 PNG를 인덱스 PNG로 쓸 팔레트(인덱스 색 모드 문서이고 선택이 켜져 있을 때). 아니면 null(RGBA).</summary>
    private IReadOnlyList<Color32>? FramePngPalette => _project.IsIndexed && _indexedPng.On() ? _project.Palette : null;

    /// <summary>GIF의 전역 팔레트로 쓸 문서 팔레트(인덱스 색 모드 문서일 때). 아니면 null.</summary>
    private IReadOnlyList<Color32>? GifDocumentPalette => _project.IsIndexed ? _project.Palette : null;

    /// <summary>정보 줄 끝에 붙일 인덱스 색 모드 알림(줄바꿈으로 시작, 알릴 것이 없으면 빈 글).</summary>
    private string IndexedInfo(List<GifFrame> frames)
    {
        if (_format == ExportFormat.Gif) return GifDocumentPalette is null ? "" : "\n" + UiStrings.Export_GifDocumentPalette;
        if (_format != ExportFormat.Frames || FramePngPalette is not { } palette) return "";
        var bg = BackgroundColor;
        var check = ProjectExport.CheckIndexedPng(
            frames.Select(f => f.Image).Distinct(ReferenceEqualityComparer.Instance).Cast<PixelImage>().Select(image => Prepared(image, bg)), palette);
        string text = "";
        // 배율만큼 키워 쓰므로 픽셀 수도 그만큼.
        long scale = (long)Scale * Scale;
        if (check.Snapped > 0) text += "\n" + UiStrings.FormatExport_IndexedPngSnapped(count: (check.Snapped * scale).ToString("N0", CultureInfo.CurrentCulture));
        if (check.NoRoom) text += "\n" + UiStrings.Export_IndexedPngNoRoom;
        return text;
    }
}
