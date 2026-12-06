namespace Chickxel.App;

/// <summary>
/// 늘 한 줄로 놓는 가로 줄: 자리가 넉넉하면 칸마다 원하는 너비, 모자라면 가장 넓은 칸부터 같은 너비가 될 때까지 줄인다(좁은 칸은 그대로 — 단추 글자는 줄임표로 잘림).
/// </summary>
internal sealed class ShrinkRow : Panel
{
    /// <summary>칸 사이 간격.</summary>
    public double Spacing { get; init; } = 4;

    private double[] _widths = [];

    protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
    {
        var kids = Children.Where(c => c.IsVisible).ToList();
        double height = 0;
        var desired = new double[kids.Count];
        for (int i = 0; i < kids.Count; i++)
        {
            kids[i].Measure(new Avalonia.Size(double.PositiveInfinity, availableSize.Height));
            desired[i] = kids[i].DesiredSize.Width;
        }
        double room = Math.Max(0, availableSize.Width - Spacing * Math.Max(0, kids.Count - 1));
        _widths = Fit(desired, room);
        for (int i = 0; i < kids.Count; i++)
        {
            kids[i].Measure(new Avalonia.Size(_widths[i], availableSize.Height));
            height = Math.Max(height, kids[i].DesiredSize.Height);
        }
        return new Avalonia.Size(Math.Min(availableSize.Width, _widths.Sum() + Spacing * Math.Max(0, kids.Count - 1)), height);
    }

    protected override Avalonia.Size ArrangeOverride(Avalonia.Size finalSize)
    {
        var kids = Children.Where(c => c.IsVisible).ToList();
        double x = 0;
        for (int i = 0; i < kids.Count && i < _widths.Length; i++)
        {
            kids[i].Arrange(new Rect(x, 0, _widths[i], finalSize.Height));
            x += _widths[i] + Spacing;
        }
        return finalSize;
    }

    /// <summary>원하는 너비들을 <paramref name="room"/>에 맞춘다: 넘치면 너비 상한을 낮춰 상한보다 넓은 칸만 상한으로.</summary>
    private static double[] Fit(double[] desired, double room)
    {
        if (desired.Sum() <= room) return desired;
        var sorted = desired.OrderBy(d => d).ToArray();
        double used = 0, cap = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            // 남은 칸(i번째부터)을 모두 같은 상한으로 두면 맞는지
            cap = (room - used) / (sorted.Length - i);
            if (cap <= sorted[i]) break;
            used += sorted[i];
        }
        cap = Math.Max(0, cap);
        return [.. desired.Select(d => Math.Min(d, cap))];
    }
}
