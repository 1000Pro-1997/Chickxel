namespace Chickxel.App;

/// <summary>
/// 돌아가는 로딩 아이콘(<see cref="VectorIcon.LoaderCircle"/>): 화면에 붙어 있는 동안만 돈다. 오래 걸리는 준비를 기다리는 자리에 둔다
/// (<see cref="Busy"/> — 아이콘과 안내 글을 가운데에).
/// </summary>
internal sealed class BusySpinner : Control
{
    private readonly DispatcherTimer _timer = new() { Interval = RenderOverlay.FrameInterval };
    private readonly IBrush _brush;

    public BusySpinner(double size = 22, IBrush? brush = null)
    {
        Width = Height = size;
        _brush = brush ?? AppTheme.AccentBrush;
        _timer.Tick += (_, _) => InvalidateVisual();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public override void Render(DrawingContext g)
    {
        var area = new Rect(Bounds.Size);
        double angle = Environment.TickCount64 % 900 / 900.0 * 2 * Math.PI;
        var c = area.Center;
        using (g.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(c.X, c.Y)))
            VectorIcons.Draw(g, VectorIcon.LoaderCircle, area, Math.Min(area.Width, area.Height), _brush, 2.5);
    }

    /// <summary>가운데에 도는 아이콘과 그 아래 안내 글.</summary>
    public static Control Busy(string text) => new StackPanel
    {
        Spacing = 10,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new BusySpinner { HorizontalAlignment = HorizontalAlignment.Center },
            new TextBlock { Text = text, Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 260 },
        },
    };
}
