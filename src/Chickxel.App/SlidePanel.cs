using System.Diagnostics;

namespace Chickxel.App;

/// <summary>
/// 오른쪽 끝에서 미끄러져 열리고 닫히는 칸(AI 칸): 펼친 정도(<see cref="Openness"/>, 0~1)만큼의 너비만 차지하고, 내용은 늘 제 너비(<see cref="PanelWidth"/>)로
/// 칸 오른쪽 끝에 붙여 놓아 왼쪽 넘치는 부분은 잘라 보인다 — 옆 내용이 그만큼 좁아지며 칸이 밀려 나오는 모양.
/// <see cref="Decorator.Padding"/>(칸 둘레 여백)도 펼친 정도만큼만 차지한다. 다 닫히면 숨겨 자리와 Tab 이동에서 빠진다.
/// </summary>
internal sealed class SlidePanel : Decorator
{
    private const double AnimMs = 200;

    private readonly Stopwatch _clock = new();
    private double _from, _to;
    /// <summary>다음 화면 그리기에 <see cref="Step"/>을 부탁해 둠.</summary>
    private bool _animating;

    public SlidePanel()
    {
        ClipToBounds = true;
        IsVisible = false;
    }

    /// <summary>내용 너비(DIP, 여백 뺌).</summary>
    public double PanelWidth { get; init; }

    /// <summary>
    /// 자기 높이를 내세우지 않고 받은 높이만 채운다(내용에 맞춰 크기가 정해지는 창에서 대화가 길어져도 창이 길어지지 않게 — 높이를 모르면 지금 높이로).
    /// </summary>
    public bool FillHeightOnly { get; init; }

    /// <summary>열려 있거나 열리는 중인지.</summary>
    public bool IsOpen => _to >= 1;

    /// <summary>지금 펼친 정도(0 = 다 닫힘, 1 = 다 열림).</summary>
    public double Openness { get; private set; }

    /// <summary>여백을 넣은 다 열린 너비.</summary>
    public double FullWidth => PanelWidth + Padding.Left + Padding.Right;

    /// <summary>연다·닫는다. <paramref name="animate"/>면 화면에 붙어 있을 때 <see cref="AnimMs"/> 동안 화면 그리기마다(끝으로 갈수록 느리게) 펼치고 접는다.</summary>
    public void SetOpen(bool open, bool animate = true)
    {
        _to = open ? 1 : 0;
        if (open) IsVisible = true;
        var top = animate ? TopLevel.GetTopLevel(this) : null;
        if (top is null)
        {
            _animating = false;
            Apply(_to);
            return;
        }
        _from = Openness;
        _clock.Restart();
        if (_animating) return;
        _animating = true;
        top.RequestAnimationFrame(Step);
    }

    private void Step(TimeSpan _)
    {
        if (!_animating) return;
        double t = Math.Min(1, _clock.Elapsed.TotalMilliseconds / AnimMs);
        double eased = 1 - Math.Pow(1 - t, 3);
        Apply(_from + (_to - _from) * eased);
        if (t < 1 && TopLevel.GetTopLevel(this) is { } top) top.RequestAnimationFrame(Step);
        else
        {
            _animating = false;
            if (t < 1) Apply(_to);
        }
    }

    private void Apply(double openness)
    {
        Openness = openness;
        if (openness <= 0) IsVisible = false;
        InvalidateMeasure();
    }

    protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
    {
        var pad = Padding;
        double height = FillHeightOnly && !double.IsFinite(availableSize.Height) ? Bounds.Height : availableSize.Height;
        Child?.Measure(new Avalonia.Size(PanelWidth, Math.Max(0, height - pad.Top - pad.Bottom)));
        double desired = FillHeightOnly || Child is null ? 0 : Child.DesiredSize.Height + pad.Top + pad.Bottom;
        return new Avalonia.Size(FullWidth * Openness, desired);
    }

    protected override Avalonia.Size ArrangeOverride(Avalonia.Size finalSize)
    {
        // 내용은 늘 제 너비로 오른쪽 끝에 놓고, 칸 밖(아직 덜 열린 만큼 왼쪽)은 ClipToBounds로 잘린다.
        var pad = Padding;
        Child?.Arrange(new Rect(finalSize.Width - FullWidth + pad.Left, pad.Top, PanelWidth, Math.Max(0, finalSize.Height - pad.Top - pad.Bottom)));
        return finalSize;
    }
}
