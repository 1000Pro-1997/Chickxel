using System.Globalization;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// 사용량 원(머리줄 AI·모델 고르기 단추 옆): 지금 AI의 문맥을 쓴 비율을 원호로 채워 보인다(문맥을 모르면 가장 많이 쓴 사용 한도).
/// 80%를 넘으면 경고 색. 마우스를 올리면 문맥(토큰 수)과 사용 한도 창마다 쓴 비율·다시 차는 때를 풍선으로 보인다. 아는 것이 없으면 숨는다.
/// </summary>
internal sealed class UsageRing : Control
{
    private const double Stroke = 2.5;
    private double _fraction;

    public UsageRing()
    {
        Width = Height = 18;
        Margin = new Thickness(4, 0);
        VerticalAlignment = VerticalAlignment.Center;
        IsVisible = false;
    }

    /// <summary>보일 사용량(null = 모름 — 숨김).</summary>
    public void Show(AiUsage? usage)
    {
        double? fraction = usage?.ContextUsed ?? (usage is { Limits.Count: > 0 } u ? u.Limits.Max(l => l.Used) : null);
        IsVisible = fraction is not null;
        _fraction = Math.Clamp(fraction ?? 0, 0, 1);
        this.Tip(usage is null ? null : Describe(usage));
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var center = new Avalonia.Point(Bounds.Width / 2, Bounds.Height / 2);
        double r = Math.Min(Bounds.Width, Bounds.Height) / 2 - Stroke / 2;
        context.DrawEllipse(null, new Pen(AppTheme.BorderBrush, Stroke), center, r, r);
        if (_fraction <= 0) return;
        var pen = new Pen(_fraction >= 0.8 ? AppTheme.WarningBrush : AppTheme.AccentBrush, Stroke, lineCap: PenLineCap.Round);
        if (_fraction >= 0.999)
        {
            context.DrawEllipse(null, pen, center, r, r);
            return;
        }
        // 12시 방향에서 시계 방향으로
        double angle = _fraction * 2 * Math.PI;
        var start = new Avalonia.Point(center.X, center.Y - r);
        var end = new Avalonia.Point(center.X + r * Math.Sin(angle), center.Y - r * Math.Cos(angle));
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(start, false);
            g.ArcTo(end, new Avalonia.Size(r, r), 0, _fraction > 0.5, SweepDirection.Clockwise);
            g.EndFigure(false);
        }
        context.DrawGeometry(null, pen, geometry);
    }

    /// <summary>풍선 글: 문맥(쓴 비율·토큰 수, 모르면 첫 답 뒤에 보인다는 안내)과 사용 한도 창마다 한 줄.</summary>
    public static string Describe(AiUsage usage)
    {
        var lines = new List<string>();
        if (usage.ContextUsed is { } used)
            lines.Add(UiStrings.FormatUsage_Context(percent: Percent(used), used: Tokens(usage.ContextTokens!.Value), total: Tokens(usage.ContextWindow!.Value)));
        else lines.Add(UiStrings.Usage_ContextUnknown);
        foreach (var limit in usage.Limits)
        {
            var line = UiStrings.FormatUsage_Limit(name: LimitName(limit), percent: Percent(limit.Used));
            if (limit.ResetsAt is { } at) line += UiStrings.FormatUsage_LimitReset(time: ResetText(at));
            lines.Add(line);
        }
        return string.Join("\n", lines);
    }

    private static string Percent(double fraction) => Math.Round(fraction * 100).ToString(CultureInfo.CurrentCulture);

    /// <summary>토큰 수(1000 넘으면 K, 100만 넘으면 M).</summary>
    private static string Tokens(long n) => n switch
    {
        >= 1_000_000 => (n / 1_000_000.0).ToString("0.#", CultureInfo.CurrentCulture) + "M",
        >= 1_000 => (n / 1_000.0).ToString("0", CultureInfo.CurrentCulture) + "K",
        _ => n.ToString(CultureInfo.CurrentCulture),
    };

    /// <summary>한도 창 이름: Claude의 열쇠(five_hour·seven_day·seven_day_opus …) 또는 Codex의 창 길이(분).</summary>
    private static string LimitName(AiRateWindow limit)
    {
        if (limit.WindowMinutes is { } minutes)
            return minutes >= 7 * 24 * 60 ? UiStrings.Usage_Weekly : UiStrings.FormatUsage_Hours(hours: Math.Max(1, minutes / 60).ToString(CultureInfo.CurrentCulture));
        if (limit.Key == "five_hour") return UiStrings.FormatUsage_Hours(hours: "5");
        if (limit.Key.StartsWith("seven_day", StringComparison.Ordinal))
            return limit.Key.Length > "seven_day_".Length ? $"{UiStrings.Usage_Weekly} ({CultureInfo.InvariantCulture.TextInfo.ToTitleCase(limit.Key["seven_day_".Length..])})" : UiStrings.Usage_Weekly;
        return limit.Key;
    }

    /// <summary>다시 차는 때: 오늘이면 시각, 아니면 날짜와 시각(지역 시간).</summary>
    private static string ResetText(DateTimeOffset at)
    {
        var local = at.ToLocalTime();
        var time = local.ToString("t", CultureInfo.CurrentCulture);
        return local.Date == DateTime.Now.Date ? time : local.ToString("M", CultureInfo.CurrentCulture) + " " + time;
    }
}
