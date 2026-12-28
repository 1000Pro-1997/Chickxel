using System.Globalization;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 문서 팔레트 정리: 칸마다 쓰인 픽셀 수(저장된 모든 셀 — 링크된 셀이 같이 쓰는 그림은 한 번)를 보이고, 안 쓰는 색 지우기 · 비슷한 색 합치기(문턱 = OKLab 거리 × 100) ·
/// 색상 순 정렬을 한다. 단추를 누르면 바로 문서에 반영되고 한 일마다 실행취소 한 단계다(창은 닫기만 있음).
/// </summary>
public sealed class PaletteCleanupDialog : DialogBase
{
    private const int DefaultThreshold = 2;

    private readonly EditorContext _ctx;
    private readonly SpriteProject _project;
    private readonly StackPanel _rows = new() { Spacing = 1 };
    private readonly TextBlock _summary, _status;
    private readonly Button _removeUnused, _merge, _sort;
    private readonly NumericUpDown _threshold;

    public PaletteCleanupDialog(EditorContext ctx) : base(UiStrings.PaletteCleanup_Title)
    {
        _ctx = ctx;
        _project = ctx.Project ?? throw new InvalidOperationException();
        CloseOnly();

        _summary = new TextBlock { Foreground = AppTheme.TextBrush, Margin = new Thickness(2, 0, 2, 4) };
        _status = new TextBlock { Foreground = AppTheme.DimTextBrush, Margin = new Thickness(4, 6, 2, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 340 };
        var list = new ScrollViewer
        {
            Content = _rows,
            Height = 260,
            Width = 340,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Body.Children.Add(Ui.Group(UiStrings.PaletteCleanup_ColorsGroup, new StackPanel { Children = { _summary, list } }));

        _removeUnused = Ui.Button(VectorIcon.Trash, "", (_, _) => Act(p => p.RemoveUnusedPaletteColors(), n => UiStrings.FormatPaletteCleanup_Removed(count: n)))
            .Tip(UiStrings.PaletteCleanup_RemoveUnusedTip);
        _threshold = Ui.Num(1, 50, DefaultThreshold, 60);
        _merge = Ui.Button("", (_, _) => Act(p => p.MergeSimilarPaletteColors(Threshold), n => UiStrings.FormatPaletteCleanup_Merged(count: n)));
        _sort = Ui.Button(UiStrings.PaletteCleanup_Sort, (_, _) => Act(
            p => p.SetPalette(ColorPanel.SortedColors(p.Palette), UiStrings.DocPalette_SortLabel) ? 1 : 0, _ => UiStrings.PaletteCleanup_Sorted))
            .Tip(UiStrings.PaletteCleanup_SortTip);
        _threshold.ValueChanged += (_, _) => SyncButtons();
        var actions = new StackPanel { Spacing = 4 };
        actions.Children.Add(Ui.Row(_removeUnused));
        actions.Children.Add(Ui.Row(_merge, Ui.Label(UiStrings.PaletteCleanup_Threshold), _threshold, Ui.InfoBadge(UiStrings.PaletteCleanup_MergeTip)));
        actions.Children.Add(Ui.Row(_sort));
        Body.Children.Add(Ui.Group(UiStrings.PaletteCleanup_CleanGroup, actions));
        _status.Text = UiStrings.PaletteCleanup_Undo;
        Body.Children.Add(_status);
        Rebuild();
    }

    /// <summary>비슷한 색 합치기의 문턱(OKLab 거리).</summary>
    private double Threshold => (double)_threshold.NumValue() / 100;

    /// <summary>정리 한 가지를 문서에 하고(실행취소 한 단계) 목록을 다시 센다. <paramref name="edit"/>는 바꾼 칸 수를 돌려준다(0이면 한 일 없음).</summary>
    private void Act(Func<SpriteProject, int> edit, Func<int, string> done)
    {
        if (!ReferenceEquals(_ctx.Project, _project)) return;
        int n = 0;
        try
        {
            _ctx.Structural(() => n = edit(_project));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            _status.Text = ex.Message;
            return;
        }
        if (n > 0) _status.Text = done(n);
        Rebuild();
    }

    /// <summary>칸 목록(번호·색·쓰인 픽셀 수)과 요약을 지금 문서로 다시 만든다.</summary>
    private void Rebuild()
    {
        var palette = _project.Palette;
        var (counts, other) = _project.PaletteUsage();
        var culture = CultureInfo.CurrentCulture;
        _rows.Children.Clear();
        for (int i = 0; i < palette.Count; i++)
        {
            bool used = counts[i] > 0;
            var brush = used ? AppTheme.TextBrush : AppTheme.DimTextBrush;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,40,84,*"), Height = 20 };
            var swatch = new Border
            {
                Width = 16,
                Height = 16,
                BorderBrush = AppTheme.BorderBrush,
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(palette[i].ToColor()),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var index = Cell(i.ToString(culture), brush, HorizontalAlignment.Right);
            index.Margin = new Thickness(0, 0, 10, 0);
            var hex = Cell(palette[i].ToHex(), brush, HorizontalAlignment.Left);
            var count = Cell(used ? UiStrings.FormatPaletteCleanup_RowUsed(count: counts[i].ToString("N0", culture)) : UiStrings.PaletteCleanup_RowUnused, brush, HorizontalAlignment.Right);
            count.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(index, 1);
            Grid.SetColumn(hex, 2);
            Grid.SetColumn(count, 3);
            row.Children.Add(swatch);
            row.Children.Add(index);
            row.Children.Add(hex);
            row.Children.Add(count);
            _rows.Children.Add(row);
        }
        int unused = counts.Count(c => c == 0);
        _summary.Text = other > 0
            ? UiStrings.FormatPaletteCleanup_SummaryOther(count: palette.Count, unused: unused, other: other.ToString("N0", culture))
            : UiStrings.FormatPaletteCleanup_Summary(count: palette.Count, unused: unused);
        // 인덱스 색 모드에서 모든 칸이 안 쓰이면 첫 칸은 남는다(팔레트는 한 색 이상).
        int removable = _project.IsIndexed && unused == palette.Count ? Math.Max(0, unused - 1) : unused;
        _removeUnused.Content = Ui.IconLabel(VectorIcon.Trash, UiStrings.FormatPaletteCleanup_RemoveUnused(count: removable));
        _removeUnused.IsEnabled = removable > 0;
        _sort.IsEnabled = palette.Count > 1;
        SyncButtons();
    }

    private void SyncButtons()
    {
        int n = SpriteProject.SimilarPaletteColors(_project.Palette, Threshold).Count;
        _merge.Content = UiStrings.FormatPaletteCleanup_MergeSimilar(count: n);
        _merge.IsEnabled = n > 0;
    }

    private static TextBlock Cell(string text, IBrush brush, HorizontalAlignment align) => new()
    {
        Text = text,
        Foreground = brush,
        HorizontalAlignment = align,
        VerticalAlignment = VerticalAlignment.Center,
    };
}
