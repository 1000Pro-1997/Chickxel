using Chickxel.App.Localization;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>VFX 설정 칸에 쓰는 작은 숫자 입력 도우미(값은 double, 상자는 앱 공용 숫자 상자 — 우클릭 예시·끌어 바꾸기 그대로).</summary>
internal static class VfxFields
{
    /// <summary>숫자 상자 하나: 값이 바뀌면 <paramref name="set"/>(코드에서 넣은 값은 알리지 않음 — <see cref="SetQuiet"/>). 단위는 우클릭 메뉴와 <see cref="WithUnit"/>의 글.</summary>
    public static NumericUpDown Num(double min, double max, double value, int decimals, decimal increment, Action<double> set, int width = 64, string? unit = null)
    {
        var box = Ui.Num((decimal)min, (decimal)max, Dec(value), width, decimals, increment);
        if (unit is not null)
        {
            box.Unit(unit);
            Units.AddOrUpdate(box, unit);
        }
        box.ValueChanged += (_, _) =>
        {
            if (QuietBoxes.Contains(box)) return;
            set((double)box.NumValue());
        };
        return box;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NumericUpDown, string> Units = new();

    /// <summary>단위가 있는 상자면 [상자] 단위 줄, 아니면 상자 그대로.</summary>
    public static Control WithUnit(Control c)
        => c is NumericUpDown box && Units.TryGetValue(box, out var unit) ? Ui.Row(box, UnitText(unit)) : c;

    public static TextBlock UnitText(string unit)
        => new() { Text = unit, VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(1, 0, 4, 0) };

    /// <summary>알리지 않고 값을 넣는다.</summary>
    public static void SetQuiet(NumericUpDown box, double value)
    {
        QuietBoxes.Add(box);
        try { box.Value = Math.Clamp(Dec(value), box.Minimum, box.Maximum); }
        finally { QuietBoxes.Remove(box); }
    }

    public static decimal Dec(double v) => double.IsFinite(v) ? (decimal)Math.Clamp(v, -1e9, 1e9) : 0;

    /// <summary>목록 칸 테두리·안쪽 여백·펼침 화살표 칸을 더한 폭(글 폭 밖).</summary>
    private const double ComboChrome = 50;

    /// <summary>
    /// 목록(콤보) 칸 폭을 가장 긴 항목 글(지금 화면 언어)이 잘리지 않게 넓힌다(주어진 폭보다 좁히지 않음, 최대 <paramref name="max"/>).
    /// 언어마다 문구 길이가 달라 고정 폭이면 긴 번역이 잘린다.
    /// </summary>
    public static T Fit<T>(T combo, double max = 280) where T : ComboBox
    {
        double text = 0;
        foreach (var item in combo.Items)
            if (item is string s) text = Math.Max(text, AppTheme.MeasureText(s).Width);
        double w = Math.Min(max, Math.Ceiling(text + ComboChrome));
        if (double.IsNaN(combo.Width) || combo.Width < w) combo.Width = w;
        return combo;
    }

    /// <summary>코드에서 값을 넣는 중인 상자(그 바뀜은 알리지 않음).</summary>
    private static readonly HashSet<NumericUpDown> QuietBoxes = [];
}

/// <summary>
/// 범위 입력: [최소] ~ [최대]. 한 값(최소 = 최대)일 때 최소를 고치면 최대도 따라가 한 값으로 남고, 최대를 따로 고치면 범위가 된다.
/// 최대를 최소보다 작게 넣으면 최소가 따라 내려간다. 바뀌면 <see cref="Changed"/>.
/// </summary>
internal sealed class VfxRangeField : StackPanel
{
    private readonly NumericUpDown _min, _max;
    private VfxRange _value;

    public VfxRangeField(double low, double high, VfxRange value, int decimals, decimal increment, string? unit = null, int boxWidth = 60)
    {
        Orientation = Orientation.Horizontal;
        Spacing = 0;
        _value = value;
        _min = VfxFields.Num(low, high, value.Min, decimals, increment, OnMin, boxWidth);
        _max = VfxFields.Num(low, high, value.Max, decimals, increment, OnMax, boxWidth);
        if (unit is not null) _max.Unit(unit);
        _min.Tip(UiStrings.Vfx_RangeMinTip);
        _max.Tip(UiStrings.Vfx_RangeMaxTip);
        Children.Add(_min);
        Children.Add(new TextBlock { Text = "~", VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(1, 0) });
        Children.Add(_max);
        if (unit is not null)
            Children.Add(new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(2, 0, 0, 0) });
    }

    public event Action<VfxRange>? Changed;

    public VfxRange Value
    {
        get => _value;
        set
        {
            _value = value;
            VfxFields.SetQuiet(_min, value.Min);
            VfxFields.SetQuiet(_max, value.Max);
        }
    }

    private void OnMin(double v)
    {
        double max = _value.IsConstant || v > _value.Max ? v : _value.Max;
        if (max != _value.Max) VfxFields.SetQuiet(_max, max);
        Set(new VfxRange(v, max));
    }

    private void OnMax(double v)
    {
        double min = v < _value.Min ? v : _value.Min;
        if (min != _value.Min) VfxFields.SetQuiet(_min, min);
        Set(new VfxRange(min, v));
    }

    private void Set(VfxRange r)
    {
        if (r == _value) return;
        _value = r;
        Changed?.Invoke(r);
    }
}

/// <summary>
/// 방향 원판: 바늘 = 나아갈 방향(0° = 오른쪽, 90° = 위, 반시계 +), 옅은 부채꼴 = 퍼짐(양쪽으로). 누르거나 끌면 그쪽으로 방향을 바꾼다(Shift = 15° 단위).
/// 끄는 동안 바뀔 때마다 <see cref="Changed"/>.
/// </summary>
internal sealed class VfxDirectionDial : Control
{
    private static readonly IPen RimPen = AppTheme.Pen(AppTheme.BorderColor, 1.5);
    private static readonly IPen NeedlePen = AppTheme.Pen(AppTheme.AccentColor, 2);
    private static readonly IBrush WedgeBrush = AppTheme.Brush(Color.FromArgb(70, AppTheme.AccentColor.R, AppTheme.AccentColor.G, AppTheme.AccentColor.B));
    private double _direction = 90, _spread = 15;
    private bool _dragging;

    public VfxDirectionDial()
    {
        Width = 44;
        Height = 44;
        Cursor = new Cursor(StandardCursorType.Hand);
        Margin = new Thickness(3);
    }

    public event Action<double>? Changed;

    public double Direction
    {
        get => _direction;
        set
        {
            _direction = value;
            InvalidateVisual();
        }
    }

    public double Spread
    {
        get => _spread;
        set
        {
            _spread = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext g)
    {
        var c = new Avalonia.Point(Bounds.Width / 2, Bounds.Height / 2);
        double r = Math.Min(Bounds.Width, Bounds.Height) / 2 - 2;
        g.DrawEllipse(AppTheme.InputBrush, RimPen, c, r, r);
        if (_spread >= 179.5) g.DrawEllipse(WedgeBrush, null, c, r - 1, r - 1);
        else if (_spread > 0.5)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                double a0 = (_direction - _spread) * Math.PI / 180, a1 = (_direction + _spread) * Math.PI / 180;
                ctx.BeginFigure(c, true);
                ctx.LineTo(At(c, r - 1, a0));
                ctx.ArcTo(At(c, r - 1, a1), new Avalonia.Size(r - 1, r - 1), 0, _spread * 2 > 180, SweepDirection.CounterClockwise);
                ctx.EndFigure(true);
            }
            g.DrawGeometry(WedgeBrush, null, geo);
        }
        g.DrawLine(NeedlePen, c, At(c, r - 2, _direction * Math.PI / 180));
        g.DrawEllipse(AppTheme.AccentBrush, null, c, 2, 2);
    }

    /// <summary>화면은 y가 아래로 늘어 각도의 사인을 뒤집는다(위 = 90°).</summary>
    private static Avalonia.Point At(Avalonia.Point c, double r, double rad) => new(c.X + Math.Cos(rad) * r, c.Y - Math.Sin(rad) * r);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _dragging = true;
        e.Pointer.Capture(this);
        Aim(e);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging) Aim(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = false;
        e.Pointer.Capture(null);
    }

    private void Aim(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        double dx = p.X - Bounds.Width / 2, dy = Bounds.Height / 2 - p.Y;
        if (dx * dx + dy * dy < 4) return;
        double deg = Math.Atan2(dy, dx) * 180 / Math.PI;
        deg = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? Math.Round(deg / 15) * 15 : Math.Round(deg);
        if (deg < 0) deg += 360;
        if (deg >= 360) deg -= 360;
        if (deg == _direction) return;
        Direction = deg;
        Changed?.Invoke(deg);
    }
}
