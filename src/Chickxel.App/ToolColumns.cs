namespace Chickxel.App;

/// <summary>
/// 세로 도구 막대의 칸: 위에서 아래로 늘어놓다가 높이가 모자라면 옆 줄(열)로 넘어간다(낮은 창·태블릿 — 스크롤하지 않고 모두 보이게).
/// 칸 하나는 쪼개지 않는다(묶음 칸도 통째로 넘어감). 줄 너비는 가장 넓은 칸에 맞춘다.
/// </summary>
public sealed class ToolColumns : Panel
{
    /// <summary>칸 사이 간격(DIP).</summary>
    public double Spacing { get; init; }

    protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
    {
        var item = new Avalonia.Size(double.PositiveInfinity, double.PositiveInfinity);
        foreach (var child in Children) child.Measure(item);
        var columns = Layout(availableSize.Height);
        double width = columns.Count * ColumnWidth();
        double height = columns.Count == 0 ? 0 : columns.Max(c => c.Height);
        return new Avalonia.Size(width, height);
    }

    protected override Avalonia.Size ArrangeOverride(Avalonia.Size finalSize)
    {
        double columnWidth = ColumnWidth();
        var columns = Layout(finalSize.Height);
        for (int i = 0; i < columns.Count; i++)
        {
            double y = 0;
            foreach (var child in columns[i].Items)
            {
                double h = child.DesiredSize.Height;
                child.Arrange(new Rect(i * columnWidth, y, columnWidth, h));
                y += h + Spacing;
            }
        }
        return finalSize;
    }

    private double ColumnWidth() => Children.Where(c => c.IsVisible).Select(c => c.DesiredSize.Width).DefaultIfEmpty(0).Max();

    /// <summary>보이는 칸을 높이 <paramref name="limit"/> 안에 들어가게 줄마다 나눈다(첫 칸은 넘쳐도 그 줄에 둠).</summary>
    private List<(List<Control> Items, double Height)> Layout(double limit)
    {
        var columns = new List<(List<Control> Items, double Height)>();
        List<Control>? items = null;
        double height = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            double h = child.DesiredSize.Height;
            double next = items is null || items.Count == 0 ? h : height + Spacing + h;
            if (items is null || (items.Count > 0 && next > limit))
            {
                if (items is not null) columns.Add((items, height));
                items = [];
                next = h;
            }
            items.Add(child);
            height = next;
        }
        if (items is { Count: > 0 }) columns.Add((items, height));
        return columns;
    }
}
