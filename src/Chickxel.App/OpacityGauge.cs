namespace Chickxel.App;

/// <summary>
/// 불투명도 게이지(붓 모양 만들기의 칠하는 불투명도): 체커 위에 투명 → 불투명 흰 띠, 25·50·75% 자리 눈금, 지금 값 자리에 표시.
/// 누르거나 끌면 그 자리 값(%), 휠은 5%씩(Shift면 1%씩). 값은 함께 놓인 숫자 칸과 같다(어느 쪽을 바꿔도 따라감).
/// </summary>
internal sealed class OpacityGauge : PickerPaint.DragControl
{
    private const double Pad = 4;
    private static readonly IBrush Ramp = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = [new Avalonia.Media.GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new Avalonia.Media.GradientStop(Colors.White, 1)],
    };
    private static readonly IPen Tick = AppTheme.Pen(Color.FromArgb(150, 20, 20, 24), 1);
    private readonly NumericUpDown _num;

    public OpacityGauge(NumericUpDown num)
    {
        _num = num;
        Width = 160;
        Height = 20;
        VerticalAlignment = VerticalAlignment.Center;
        num.ValueChanged += (_, _) => InvalidateVisual();
    }

    private Rect Bar => new(Pad, 3, Math.Max(1, Bounds.Width - 2 * Pad), Math.Max(1, Bounds.Height - 6));

    public override void Render(DrawingContext g)
    {
        PickerPaint.FillHitArea(g, Bounds);
        var bar = Bar;
        using (g.PushClip(bar)) AppTheme.DrawChecker(g, bar, 4);
        g.FillRectangle(Ramp, bar);
        foreach (double p in (ReadOnlySpan<double>)[0.25, 0.5, 0.75])
        {
            double tx = Math.Round(bar.X + p * (bar.Width - 1)) + 0.5;
            g.DrawLine(Tick, new Avalonia.Point(tx, bar.Bottom - bar.Height / 3), new Avalonia.Point(tx, bar.Bottom));
        }
        g.DrawRectangle(null, PickerPaint.BlackOutline, bar.Inflate(0.5));
        double x = Math.Round(bar.X + (double)_num.NumValue() / 100 * (bar.Width - 1));
        g.DrawRectangle(null, PickerPaint.BlackOutline, new Rect(x - 3, bar.Y - 2, 6, bar.Height + 4));
        g.DrawRectangle(null, PickerPaint.WhiteMarker, new Rect(x - 2, bar.Y - 1, 4, bar.Height + 2));
    }

    protected override bool Begin(Avalonia.Point p) => true;

    protected override void Drag(Avalonia.Point p)
    {
        var bar = Bar;
        Set(Math.Round(Math.Clamp((p.X - bar.X) / Math.Max(1, bar.Width - 1), 0, 1) * 100));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        // Shift+휠은 Windows에서 가로 휠(Delta.X)로 들어온다
        double delta = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
        if (delta == 0) return;
        int step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : 5;
        Set((double)_num.NumValue() + Math.Sign(delta) * step);
        e.Handled = true;
    }

    private void Set(double percent) => _num.Value = Math.Clamp((decimal)percent, _num.Minimum, _num.Maximum);
}
