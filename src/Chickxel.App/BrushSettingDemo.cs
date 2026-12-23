using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 브러시 설정 한 줄의 움직이는 예시(정보박스 풍선 안 — <see cref="Ui.InfoBadge(string, Func{Control})"/>): 지금 브러시에서 그 값만
/// <see cref="_values"/> 차례로 바꿔 가며 미리보기 물결 획(필압이 약했다 강했다 약해지고 가운데가 빠름 — <see cref="BrushPreview.Render"/>)을 그리고,
/// 0.8초마다 다음 값으로 넘어간다(끝에서 처음으로). 획 아래에 "이름 값"과, 값이 잘 보이게 함께 바꾼 다른 값(<see cref="_also"/>)을 적는다.
/// 획은 풍선이 뜰 때 지금 브러시로 다시 그리고, 풍선이 닫히면 타이머를 멈춘다.
/// </summary>
internal sealed class BrushSettingDemo : StackPanel
{
    private const int StrokeWidth = 160, StrokeHeight = 52, Zoom = 2;

    private readonly Func<BrushPreset> _current;
    private readonly Func<BrushPreset, int, BrushPreset> _apply;
    private readonly int[] _values;
    private readonly Func<int, string> _text;
    private readonly Func<BrushPreset, BrushPreset>? _prepare;
    private readonly Func<BrushPreset, PixelImage> _render;
    private readonly string? _also;
    private readonly ToolOptionsPanel.StampView _view = new() { Width = StrokeWidth * Zoom, Height = StrokeHeight * Zoom, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _label = new() { FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(800) };
    private PixelImage[] _frames = [];
    private int _index;

    /// <param name="current">지금 브러시.</param>
    /// <param name="apply">브러시에 값 하나를 넣은 사본.</param>
    /// <param name="values">차례로 보일 값.</param>
    /// <param name="text">값의 글("6px", "켬" …) — 앞에 설정 이름이 붙는다.</param>
    /// <param name="prepare">값이 잘 보이게 먼저 바꿀 것(예: 각도는 납작하게). 없으면 null.</param>
    /// <param name="also">그때 바꾼 것을 적는 글(예: "둥글기 30%"). 없으면 null.</param>
    /// <param name="render">획을 그리는 방법(null = 투명한 바탕에 물결 획 — <see cref="BrushPreview.Render"/>; 섞기는 <see cref="OnColors"/>, 에어브러시는 <see cref="Held"/>).</param>
    public BrushSettingDemo(string name, Func<BrushPreset> current, Func<BrushPreset, int, BrushPreset> apply, int[] values, Func<int, string> text,
        Func<BrushPreset, BrushPreset>? prepare = null, string? also = null, Func<BrushPreset, PixelImage>? render = null)
    {
        _current = current;
        _apply = apply;
        _values = values;
        _text = v => name + " " + text(v);
        _prepare = prepare;
        _render = render ?? (p => BrushPreview.Render(p, StrokeWidth, StrokeHeight));
        _also = also;
        Spacing = 4;
        RenderOptions.SetBitmapInterpolationMode(_view, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
        Children.Add(_view);
        Children.Add(_label);
        if (also is not null)
            Children.Add(new TextBlock
            {
                Text = UiStrings.FormatBrush_DemoAlso(values: also), Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
                TextWrapping = TextWrapping.Wrap, MaxWidth = StrokeWidth * Zoom,
            });
        _timer.Tick += (_, _) => Show(_index + 1);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var basis = _current();
        if (_prepare is not null) basis = _prepare(basis);
        _frames = [.. _values.Select(v => _render(_apply(basis, v)))];
        Show(0);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void Show(int index)
    {
        if (_frames.Length == 0) return;
        _index = index % _frames.Length;
        _view.Image = _frames[_index];
        _view.InvalidateVisual();
        _label.Text = _text(_values[_index]);
    }

    /// <summary>색 띠(투명 · 밝은 회색 · 노랑 · 짙은 남색) 위에 그은 물결 획 — 섞기 모드·물감 섞기는 밑색이 있어야 보인다.</summary>
    public static PixelImage OnColors(BrushPreset preset)
    {
        var image = new PixelImage(StrokeWidth, StrokeHeight);
        Color32[] bands = [Color32.Transparent, new(232, 232, 232), new(244, 196, 60), new(46, 56, 108)];
        for (int y = 0; y < StrokeHeight; y++)
            for (int x = 0; x < StrokeWidth; x++)
                image.Set(x, y, bands[x * bands.Length / StrokeWidth]);
        Wave(image, preset, hold: false);
        return image;
    }

    /// <summary>획 가운데에서 1초 멈춘 물결 획(에어브러시면 멈춘 자리에 초당 뿌리는 수만큼 더 뿌림).</summary>
    public static PixelImage Held(BrushPreset preset)
    {
        var image = new PixelImage(StrokeWidth, StrokeHeight);
        Wave(image, preset, hold: true);
        return image;
    }

    /// <summary>미리보기(<see cref="BrushPreview.Render"/>)와 같은 물결 획을 그림 위에 칠한다.</summary>
    private static void Wave(PixelImage image, BrushPreset preset, bool hold)
    {
        var stroke = new BrushStroke(preset, seed: 12345);
        var p = stroke.Preset;
        int width = image.Width, height = image.Height;
        double margin = Math.Min(Math.Min(width, height) / 2.0 - 1, p.Size / 2.0 + p.PositionJitter + 1);
        double x0 = margin, x1 = width - margin, mid = height / 2.0, amp = Math.Max(0, height / 2.0 - margin) * 0.8;
        int steps = Math.Max(2, (int)Math.Ceiling((x1 - x0) * 2));
        for (int i = 0; i <= steps; i++)
        {
            double t = i / (double)steps;
            float pressure = (float)(0.3 + 0.7 * Math.Sin(t * Math.PI));
            double speed = BrushStroke.FastSpeed * Math.Sin(t * Math.PI);
            stroke.MoveTo(new BrushInput(x0 + (x1 - x0) * t, mid - Math.Sin(t * Math.PI * 2) * amp, pressure, speed));
            if (hold && p.Airbrush && i == steps / 2) stroke.Hold(p.AirbrushRate);
        }
        BrushPaint.Paint(image, stroke, BrushPreview.DefaultPrimary, BrushPreview.DefaultSecondary);
    }
}
