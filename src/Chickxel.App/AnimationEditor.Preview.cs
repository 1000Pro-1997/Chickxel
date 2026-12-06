using Avalonia.Controls;
using Chickxel.App.Localization;
using static Chickxel.App.EditorLayout;

namespace Chickxel.App;

// 미리보기 칸(늘 재생): 인스펙터 위 접는 칸 또는 무대 오른쪽 반쪽(탭 줄 오른쪽 끝 나눔 단추·미리보기 제목 줄 단추로 오감). 자리·접기·높이는 앱 설정에 남는다.
internal sealed partial class AnimationEditor
{
    private AnimationPreview _preview = null!;
    private readonly Border _previewRight = new(), _previewStage = new();
    private RowDefinition _previewRow = null!;
    private GridSplitter _previewRowSplitter = null!;
    private ColumnDefinition _previewColumn = null!;
    private GridSplitter _previewColumnSplitter = null!;

    /// <summary>무대와 그 오른쪽 미리보기 자리(무대에 놓았을 때만 반씩 나눔).</summary>
    private Control BuildStageArea(Control stage)
    {
        _preview = new AnimationPreview(this);
        _preview.DockRequested += () => PlacePreview(!App.Settings.AnimPreviewInStage);
        // 저장된 접기를 먼저(칸 나눔은 오른쪽 칸을 만든 뒤 PlacePreview가 맞춤)
        _preview.Folded = App.Settings.AnimPreviewFolded;
        _preview.FoldChanged += () =>
        {
            App.Settings.AnimPreviewFolded = _preview.Folded;
            LayoutPreview();
        };
        _tabStrip.SplitButtonVisible = true;
        _tabStrip.SetTips(MainStrings.Tabs_Close, UiStrings.Anim_NewTab, UiStrings.Anim_PreviewDockTip);
        _tabStrip.SplitRequested += () => PlacePreview(!App.Settings.AnimPreviewInStage);
        var (grid, column, splitter) = MakeColumnSplit(stage, _previewStage, fixedFirst: false, 300);
        _previewColumn = column;
        _previewColumnSplitter = splitter;
        return grid;
    }

    /// <summary>인스펙터 칸 위에 미리보기 자리를 둔 오른쪽 칸.</summary>
    private Control BuildRightColumn(Control inspector)
    {
        var (grid, row, splitter) = MakeRowSplit(_previewRight, inspector, fixedFirst: true, Math.Max(EditorLayout.MinPanelSize, App.Settings.AnimPreviewHeight));
        _previewRow = row;
        _previewRowSplitter = splitter;
        splitter.DragCompleted += (_, _) =>
        {
            if (row.Height.IsAbsolute) App.Settings.AnimPreviewHeight = (int)row.Height.Value;
        };
        PlacePreview(App.Settings.AnimPreviewInStage);
        return grid;
    }

    /// <summary>미리보기를 무대 옆(<paramref name="inStage"/>) 또는 인스펙터 위로 옮긴다.</summary>
    private void PlacePreview(bool inStage)
    {
        App.Settings.AnimPreviewInStage = inStage;
        _previewRight.Child = null;
        _previewStage.Child = null;
        (inStage ? _previewStage : _previewRight).Child = _preview;
        _preview.FoldButtonVisible = !inStage;
        LayoutPreview();
        _preview.Invalidate();
    }

    /// <summary>자리·접기에 맞춰 나눈 칸 크기를 정한다: 무대 옆이면 무대와 반씩, 위 칸이면 접었을 때 제목 줄 높이만.</summary>
    private void LayoutPreview()
    {
        bool inStage = App.Settings.AnimPreviewInStage;
        _previewColumn.Width = inStage ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        _previewColumn.MinWidth = inStage ? EditorLayout.MinPanelSize : 0;
        _previewColumnSplitter.IsVisible = inStage;
        bool open = !inStage && !_preview.Folded;
        _previewRow.MinHeight = open ? EditorLayout.MinPanelSize : 0;
        _previewRow.Height = inStage ? new GridLength(0) : open ? new GridLength(Math.Max(EditorLayout.MinPanelSize, App.Settings.AnimPreviewHeight)) : GridLength.Auto;
        _previewRowSplitter.IsVisible = open;
    }
}
