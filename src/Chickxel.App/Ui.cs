using System.Text.RegularExpressions;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>대화상자 결과(WinForms와 같은 이름).</summary>
public enum DialogResult
{
    None,
    OK,
    Cancel,
    Yes,
    No,
}

public enum MessageButtons
{
    OK,
    OKCancel,
    YesNo,
    YesNoCancel,
}

public enum MessageIcon
{
    None,
    Info,
    Warning,
    Error,
    Question,
}

/// <summary>파일 대화상자 필터 한 줄. <paramref name="Patterns"/>는 "*.png" 형식.</summary>
public sealed record FileFilter(string Name, params string[] Patterns);

/// <summary>코드로 UI를 만들 때 쓰는 작은 도우미들.</summary>
public static class Ui
{
    public static TextBlock Label(string text, bool bold = false) => new()
    {
        Text = text,
        FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
        Foreground = AppTheme.TextBrush,
        Margin = new Thickness(3, 3, 3, 3),
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.NoWrap,
    };

    /// <summary>정보박스(<see cref="App.InfoBadge"/>): 긴 설명을 담는 작은 "i" — 마우스를 올리거나 누르면 풍선.</summary>
    public static InfoBadge InfoBadge(string tip) => new(tip);

    /// <summary>글 아래에 예시 그림(<paramref name="picture"/>가 만듦)이 함께 뜨는 정보박스.</summary>
    public static InfoBadge InfoBadge(string tip, Func<Control> picture) => new(tip, picture);

    /// <summary>패널 위쪽 제목 줄(DockPanel 위에 붙임).</summary>
    public static Border Header(string text)
    {
        var b = new Border
        {
            Height = 24,
            Background = AppTheme.BackBrush,
            Padding = new Thickness(6, 0, 0, 0),
            Child = new TextBlock { Text = text, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center },
        };
        DockPanel.SetDock(b, Dock.Top);
        return b;
    }

    public static NumericUpDown Num(decimal min, decimal max, decimal value, int width = 60, int decimals = 0, decimal increment = 1)
        => new()
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            Width = width,
            Increment = increment,
            FormatString = decimals > 0 ? "F" + decimals : "0",
            Margin = new Thickness(3),
            ClipValueToMinMax = true,
            ShowButtonSpinner = false, // 테마 단추 대신 NumberScrub의 위/아래 단추
        };

    /// <summary>숫자 상자 값(비었으면 최소값).</summary>
    public static decimal NumValue(this NumericUpDown n) => n.Value ?? n.Minimum;

    /// <summary>0 = 제한 없음인 숫자 상자에서 0 대신 보이는 글자(입력해도 0).</summary>
    public const string UnlimitedText = "∞";

    /// <summary>
    /// 0이 '제한 없음'인 숫자 상자(최적화 시도 수·초 등): 값이 0이면 <see cref="UnlimitedText"/>로 보이고, 그 글자나 0을 입력하면 0.
    /// 우클릭 예시 값 목록에도 0 대신 그 글자로(<paramref name="presets"/>).
    /// </summary>
    public static NumericUpDown ZeroIsUnlimited(this NumericUpDown n, params decimal[] presets)
    {
        n.TextConverter = new UnlimitedConverter(n);
        // ∞ 글자는 숫자보다 작게 그려져, 0일 때만 글자를 키운다. 키운 글자로 상자가 높아지지 않게 키우기 전(보통 글자일 때 잰) 높이로 묶는다.
        void Size()
        {
            bool unlimited = n.Value == 0;
            if (unlimited && double.IsNaN(n.Height) && n.Bounds.Height > 0) n.Height = n.Bounds.Height;
            n.ClearValue(TemplatedControl.FontSizeProperty);
            if (unlimited) n.FontSize = Math.Round(n.FontSize * UnlimitedScale);
            else n.ClearValue(Layoutable.HeightProperty);
        }
        n.ValueChanged += (_, _) => Size();
        // 처음 붙을 때는 보통 글자로 한 번 잰 뒤(높이가 정해진 뒤) 맞춘다.
        n.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(Size, DispatcherPriority.Loaded);
        return n.Presets(presets, [], v => v == 0 ? UnlimitedText : v.ToString(n.FormatString, System.Globalization.CultureInfo.CurrentCulture));
    }

    /// <summary><see cref="UnlimitedText"/>을 보일 때 글자 크기 배율.</summary>
    private const double UnlimitedScale = 1.5;

    /// <summary>숫자 상자 글자 변환(Convert = 글자 → 값, ConvertBack = 값 → 글자): "∞" ↔ 0, 나머지는 보통 숫자(식은 NumberExpression이 풂).</summary>
    private sealed class UnlimitedConverter(NumericUpDown box) : Avalonia.Data.Converters.IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        {
            var text = (value as string)?.Trim();
            if (text == UnlimitedText) return 0m;
            return decimal.TryParse(text, box.ParsingNumberStyle, box.NumberFormat ?? culture.NumberFormat, out var d) ? d : null;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
            => value is decimal d ? d == 0 ? UnlimitedText : d.ToString(box.FormatString, box.NumberFormat ?? culture.NumberFormat) : "";
    }

    // 숫자 상자 우클릭 예시 값(NumberPresets.Presets)에 여러 곳에서 쓰는 목록.
    /// <summary>스프라이트·캔버스 가로·세로(px).</summary>
    public static readonly decimal[] SpriteSizes = [8, 16, 24, 32, 48, 64, 96, 128, 256, 512, 1024];
    /// <summary>부위(머리·몸·팔·다리) 가로·세로(px).</summary>
    public static readonly decimal[] PartSizes = [4, 6, 8, 10, 12, 16, 20, 24, 32, 48, 64];
    /// <summary>타일 격자 칸(px).</summary>
    public static readonly decimal[] TileSizes = [8, 12, 16, 24, 32, 48, 64, 128];
    /// <summary>위치 옮김·오프셋(px, 음수 포함).</summary>
    public static readonly decimal[] Offsets = [-16, -8, -4, -2, -1, 0, 1, 2, 4, 8, 16];
    /// <summary>프레임 번호(1부터) 예시: 12개 이하면 전부, 많으면 앞쪽 몇 개·고른 간격·마지막 프레임.</summary>
    public static decimal[] FrameNumbers(int count)
        => count <= 12
            ? [.. Enumerable.Range(1, Math.Max(1, count)).Select(i => (decimal)i)]
            : [.. new decimal[] { 1, 2, 3, 4, 6, 8, 12, 16, 24, 32, 48 }.Where(v => v < count).Take(11).Append(count)];
    /// <summary>여백·간격 같은 짧은 거리(px).</summary>
    public static readonly decimal[] Spacings = [0, 1, 2, 3, 4, 6, 8, 12, 16, 24, 32];
    /// <summary>비율·세기·불투명도(%).</summary>
    public static readonly decimal[] Percents = [0, 10, 25, 33, 50, 66, 75, 90, 100];

    public static Button Button(string text, EventHandler<RoutedEventArgs>? onClick = null, int width = 0)
    {
        var b = new Button { Content = text, Margin = new Thickness(2) };
        if (width > 0) b.Width = width;
        if (onClick is not null) b.Click += onClick;
        return b;
    }

    /// <summary>선 아이콘 하나(붓을 주지 않으면 둘레 글자색을 물려받음). <paramref name="filled"/>면 도형 안을 채운다.</summary>
    public static IconView Icon(VectorIcon icon, double size = 13, bool filled = false) => new(icon)
    {
        Width = size,
        Height = size,
        Filled = filled,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>글 줄(TextBlock.Inlines) 안에 넣는 선 아이콘(글자 가운데 높이).</summary>
    public static Avalonia.Controls.Documents.InlineUIContainer InlineIcon(VectorIcon icon, IBrush brush, double size, bool filled = false)
        => new(new IconView(icon, brush) { Width = size, Height = size, Filled = filled }) { BaselineAlignment = BaselineAlignment.Center };

    /// <summary>
    /// 선 아이콘 + 글자 한 줄(단추·체크 상자·메뉴 내용). 아이콘은 글자색을 물려받아 꺼짐·올림 색을 따른다.
    /// <paramref name="iconAfter"/>면 아이콘이 글자 뒤(메뉴를 여는 단추의 아래 화살표처럼).
    /// </summary>
    public static StackPanel IconLabel(VectorIcon icon, string text, double size = 13, bool iconAfter = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (!iconAfter) row.Children.Add(Icon(icon, size));
        row.Children.Add(label);
        if (iconAfter) row.Children.Add(Icon(icon, size - 2));
        return row;
    }

    /// <summary>아이콘 + 글자 단추. 뜻이 있는 아이콘(삭제·온라인·즐겨찾기)이면 그 색으로 칠한다(<see cref="ToneOf"/>).</summary>
    public static Button Button(VectorIcon icon, string text, EventHandler<RoutedEventArgs>? onClick = null, int width = 0, bool iconAfter = false)
    {
        var b = Button(text, onClick, width);
        b.Content = IconLabel(icon, text, iconAfter: iconAfter);
        return b.Tone(ToneOf(icon));
    }

    /// <summary>
    /// 단추 색 뜻 — 앱의 모든 단추가 같은 규칙: 삭제·지우기·빼기(쓰레기통) = 빨강, 온라인(올리기·새 버전 올리기·웹에서 보기 — 지구·바깥 링크) = 청록,
    /// 즐겨찾기(별) = 노랑, 새로 만들기·더하기(더하기·새 파일) = 초록. 아이콘 + 글자 단추(<c>Ui.Button</c>)·<see cref="ActionButton"/>·<see cref="IconButton"/>가 아이콘으로 정해 칠한다.
    /// </summary>
    public enum ButtonTone { None, Danger, Online, Favorite, Create }

    public static ButtonTone ToneOf(VectorIcon icon) => icon switch
    {
        VectorIcon.Trash => ButtonTone.Danger,
        VectorIcon.Globe or VectorIcon.ExternalLink => ButtonTone.Online,
        VectorIcon.Star => ButtonTone.Favorite,
        VectorIcon.Plus or VectorIcon.FilePlus => ButtonTone.Create,
        _ => ButtonTone.None,
    };

    public static Color ToneColor(ButtonTone tone) => tone switch
    {
        ButtonTone.Danger => AppTheme.UnsavedColor,
        ButtonTone.Online => Color.FromRgb(56, 196, 196),
        ButtonTone.Favorite => AppTheme.FavoriteColor,
        ButtonTone.Create => Color.FromRgb(96, 196, 110),
        _ => AppTheme.TextColor,
    };

    /// <summary>
    /// 기호만 있는 동작 단추(뜻이 아이콘으로 바로 보이는 것 — 새로 만들기·복제·이름 바꾸기·가져오기·내보내기·올리기·즐겨찾기·삭제 등).
    /// 글자가 없어 언어마다 단추 폭이 바뀌지 않는다. 마우스를 올리면 풍선 맨 위에 <paramref name="name"/>을 파란 굵은 글씨로, 그 아래에
    /// 설명(<see cref="Tip{T}"/>로 붙임)을 보통 글씨로 보인다. 색은 아이콘 뜻대로(<see cref="ToneOf"/>). 글자 단추와 높이가 같다.
    /// </summary>
    public static Button ActionButton(VectorIcon icon, string name, EventHandler<RoutedEventArgs>? onClick = null)
    {
        var b = Button("", onClick);
        b.Content = Icon(icon, 15);
        b.Padding = new Thickness(7, 4);
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        b.VerticalContentAlignment = VerticalAlignment.Center;
        return b.Named(name).Tone(ToneOf(icon)).Tip(null);
    }

    /// <summary>기호만 있는 컨트롤의 이름(<see cref="Named{T}"/> — 풍선 맨 위 굵은 줄).</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, string> TipTitles = new();

    /// <summary>
    /// 기호만 있는 컨트롤(동작 단추·그림만 있는 탭)에 이름을 붙인다: 화면 읽기 이름이자 풍선 맨 위의 파란 굵은 줄.
    /// 설명은 이 뒤에 <see cref="Tip{T}"/>로 붙인다(설명이 없어도 <c>Tip(null)</c>을 불러야 이름 풍선이 뜬다).
    /// </summary>
    public static T Named<T>(this T control, string name) where T : Control
    {
        Avalonia.Automation.AutomationProperties.SetName(control, name);
        TipTitles.AddOrUpdate(control, name);
        return control;
    }

    /// <summary>풍선 내용: 파란 굵은 이름 줄 + (있으면) 보통 글씨 설명.</summary>
    private static Control TitledTip(string title, string? text)
    {
        var stack = new StackPanel { Spacing = 3, MaxWidth = 360 };
        stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold, Foreground = AppTheme.AccentBrush, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrEmpty(text)) stack.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        return stack;
    }

    /// <summary>
    /// 단추를 뜻 색으로 칠한다: 아이콘은 그 색(나중에 내용을 바꿔도 따라감), <paramref name="fill"/>이면 옅은 바탕·테두리도(마우스를 올려도 유지, 꺼지면 테마의 꺼짐 색).
    /// 글자는 읽기 쉽게 그대로 둔다.
    /// </summary>
    public static T Tone<T>(this T button, ButtonTone tone, bool fill = true) where T : Button
    {
        if (tone == ButtonTone.None) return button;
        var c = ToneColor(tone);
        // 꺼진 단추는 아이콘도 테마의 꺼짐 색을 따른다
        button.Styles.Add(new Avalonia.Styling.Style(x => x.OfType<Button>().Not(y => y.Class(":disabled")).Descendant().OfType<IconView>())
        {
            Setters = { new Avalonia.Styling.Setter(IconView.ForegroundProperty, AppTheme.Brush(c)) },
        });
        if (!fill) return button;
        button.Background = AppTheme.Brush(Color.FromArgb(46, c.R, c.G, c.B));
        button.BorderBrush = AppTheme.Brush(Color.FromArgb(150, c.R, c.G, c.B));
        button.BorderThickness = new Thickness(1);
        KeepFillOnHover(button);
        return button;
    }

    /// <summary>Discord 로고(브랜드색) + 글자 단추. 풍선 도움말은 초대 링크.</summary>
    public static Button DiscordButton(string text, EventHandler<RoutedEventArgs> onClick)
    {
        var b = Button(text, onClick);
        var row = IconLabel(VectorIcon.Discord, text);
        ((IconView)row.Children[0]).Foreground = AppTheme.DiscordBrush;
        b.Content = row;
        return b.Tip(AppInfo.DiscordUrl);
    }

    /// <summary>칙셀 마을 가기 단추(후원 자리): 집 아이콘, 눈에 띄는 노랑 바탕 + 어두운 글자·아이콘(마우스를 올려도 색 유지), 누르면 홈페이지의 칙셀 마을.</summary>
    public static Button VillageButton(Window owner)
    {
        var ink = AppTheme.Brush(Color.FromRgb(0x23, 0x1A, 0x0E));
        var b = Button(VectorIcon.House, UiStrings.About_Village, (_, _) => Updater.OpenUrl(owner, AppInfo.VillageUrl));
        b.Background = AppTheme.Brush(Color.FromRgb(0xFF, 0xD2, 0x3F));
        b.Foreground = ink;
        if (b.Content is StackPanel { Children: [IconView view, ..] }) view.Foreground = ink;
        KeepFillOnHover(b);
        return b.Tip(AppInfo.VillageUrl);
    }

    /// <summary>아이콘만 있는 단추(뜻은 풍선 <paramref name="tip"/>으로). 뜻이 있는 아이콘이면 아이콘만 그 색(<see cref="ToneOf"/>).</summary>
    public static Button IconButton(VectorIcon icon, string? tip, EventHandler<RoutedEventArgs>? onClick = null, int width = 0, double size = 14)
    {
        var b = Button("", onClick, width);
        var iv = Icon(icon, size);
        iv.Margin = new Thickness(0, Math.Max(0, (16 - size) / 2));
        b.Content = iv;
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        b.VerticalContentAlignment = VerticalAlignment.Center;
        return b.Tone(ToneOf(icon), fill: false).Tip(tip);
    }

    /// <summary>
    /// 단추에 직접 칠한 바탕·글자·테두리 색(초록 '대표', 빨간 '초기화'·'취소'·저장 안 한 '저장')을 마우스를 올리거나 누를 때도 유지한다(테마의 회색 대신 — 조금 흐려져 눌린 느낌만 줌).
    /// <paramref name="onlyClass"/>가 있으면 단추에 그 클래스가 붙어 있을 때만(색을 칠했다 지웠다 하는 단추).
    /// </summary>
    public static void KeepFillOnHover(Button button, string? onlyClass = null)
    {
        foreach (var state in new[] { ":pointerover", ":pressed" })
            button.Styles.Add(new Avalonia.Styling.Style(x => (onlyClass is null ? x.OfType<Button>() : x.OfType<Button>().Class(onlyClass)).Class(state).Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Name("PART_ContentPresenter"))
            {
                Setters =
                {
                    new Avalonia.Styling.Setter(Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, new Avalonia.Data.TemplateBinding(TemplatedControl.BackgroundProperty)),
                    new Avalonia.Styling.Setter(Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, new Avalonia.Data.TemplateBinding(TemplatedControl.ForegroundProperty)),
                    new Avalonia.Styling.Setter(Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, new Avalonia.Data.TemplateBinding(TemplatedControl.BorderBrushProperty)),
                    new Avalonia.Styling.Setter(Visual.OpacityProperty, state == ":pressed" ? 0.7 : 0.85),
                },
            });
    }

    /// <summary>
    /// 단추 바탕을 <paramref name="from"/>에서 <paramref name="to"/>로 천천히(0.9초씩, 끝없이) 오가게 해 눌러야 할 것이 있음을 알린다(정리하기·저장 단추).
    /// <paramref name="token"/>을 취소하면 멈추고 원래 바탕으로 돌아간다. 마우스를 올려도 반짝임이 보이려면 <see cref="KeepFillOnHover"/>를 함께 쓴다.
    /// </summary>
    public static void PulseBackground(Button button, IBrush from, IBrush to, CancellationToken token)
    {
        var pulse = new Avalonia.Animation.Animation
        {
            Duration = TimeSpan.FromSeconds(0.9),
            IterationCount = Avalonia.Animation.IterationCount.Infinite,
            PlaybackDirection = Avalonia.Animation.PlaybackDirection.Alternate,
            Easing = new Avalonia.Animation.Easings.SineEaseInOut(),
            Children =
            {
                new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(0), Setters = { new Setter(TemplatedControl.BackgroundProperty, from) } },
                new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(1), Setters = { new Setter(TemplatedControl.BackgroundProperty, to) } },
            },
        };
        _ = pulse.RunAsync(button, token);
    }

    /// <summary>
    /// 단추 <paramref name="button"/> 오른쪽 끝에 작은 아래 화살표 칸을 붙여 한 단추처럼 보이는 묶음을 만든다(사이는 가는 나눔선만). 화살표를 누르면
    /// <paramref name="open"/>(묶음을 받아 그 아래에 메뉴·팝업을 엶). 켜고 끄는 단추면 켜졌을 때 화살표 칸도 같은 색으로 칠한다. 단추의 바깥 여백은 묶음으로 옮긴다.
    /// 우클릭으로도 같은 것이 열린다는 것을 화살표로 보이기 위한 모양 — 우클릭 연결은 부르는 쪽이 한다.
    /// </summary>
    public static StackPanel WithMenuArrow(Button button, string tip, Action<Control> open)
    {
        var margin = button.Margin;
        button.Margin = default;
        button.CornerRadius = new CornerRadius(4, 0, 0, 4);
        var arrow = new Button
        {
            Content = Icon(VectorIcon.ChevronDown, 9),
            Padding = new Thickness(2, 0, 3, 0),
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(1, 0, 0, 0),
            BorderBrush = AppTheme.BackBrush,
            CornerRadius = new CornerRadius(0, 4, 4, 0),
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Tip(tip);
        var group = new StackPanel { Orientation = Orientation.Horizontal, Margin = margin, VerticalAlignment = button.VerticalAlignment, Children = { button, arrow } };
        arrow.Click += (_, _) => open(group);
        if (button is ToggleButton toggle)
            toggle.IsCheckedChanged += (_, _) =>
            {
                if (toggle.IsChecked == true) arrow.Background = AppTheme.AccentBrush;
                else arrow.ClearValue(TemplatedControl.BackgroundProperty);
            };
        return group;
    }

    public static CheckBox Check(string text, bool value = false) => new()
    {
        Content = text,
        IsChecked = value,
        Margin = new Thickness(3, 2, 3, 2),
        MinHeight = 22,
    };

    /// <summary>체크 상자가 켜졌는지.</summary>
    public static bool On(this ToggleButton t) => t.IsChecked == true;

    public static TextBox Text(string value = "", int width = 120) => new()
    {
        Text = value,
        Width = width,
        Margin = new Thickness(3),
    };

    public static ComboBox Combo(int width, params string[] items)
    {
        var c = new ComboBox { Width = width, Margin = new Thickness(3) };
        foreach (var it in items) c.Items.Add(it);
        if (items.Length > 0) c.SelectedIndex = 0;
        return c;
    }

    /// <summary>자식들을 한 줄로 늘어놓는 패널.</summary>
    public static StackPanel Row(params Control[] controls)
    {
        var f = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var c in controls)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            f.Children.Add(c);
        }
        return f;
    }

    /// <summary>자식들을 위에서 아래로 쌓는 패널.</summary>
    public static StackPanel Stack(params Control[] controls)
    {
        var f = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(4), Spacing = 2 };
        f.Children.AddRange(controls);
        return f;
    }

    /// <summary>제목이 테두리 윗변에 걸린 묶음 상자(<see cref="GroupBox"/> — 윗변은 제목 줄 가운데를 지나고 제목 줄 항목 자리에서 끊김).</summary>
    public static GroupBox Group(string title, Control content)
    {
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, Margin = new Thickness(2, 0, 0, 2) });
        stack.Children.Add(content);
        return new GroupBox
        {
            Padding = new Thickness(6, 0, 6, 6),
            Margin = new Thickness(2, 4, 2, 2),
            Child = stack,
        };
    }

    /// <summary>
    /// <see cref="Group"/> 묶음 상자의 제목 줄 오른쪽에 접기 화살표를 달아, 제목 줄을 누르면 내용이 부드럽게 접히고 펴지게 한다(<see cref="FoldBody"/>).
    /// 접으면 화살표가 오른쪽을, 펴면 아래를 가리킨다. 같은 상자를 돌려준다.
    /// </summary>
    public static GroupBox Foldable(GroupBox group)
    {
        var stack = (StackPanel)group.Child!;
        var head = stack.Children[0];
        var content = stack.Children[1];
        stack.Children.Clear();
        var body = new FoldBody(content);
        stack.Children.Add(FoldHeader(head, body));
        stack.Children.Add(body);
        return group;
    }

    /// <summary>
    /// 패널 제목 줄(<see cref="Header"/>)에 <see cref="Foldable"/>과 같은 접기 화살표를 달아, 제목 줄을 누르면 <paramref name="content"/>가 접히고 펴지게 한다.
    /// 돌려준 칸(내용을 담은 <see cref="FoldBody"/>)을 제목 줄 아래 놓는다.
    /// </summary>
    public static Control FoldableHeader(Border header, Control content)
    {
        var body = new FoldBody(content);
        var head = header.Child!;
        header.Child = null;
        var row = FoldHeader(head, body);
        row.Margin = new Thickness(0, 0, 6, 0);
        header.Child = row;
        return body;
    }

    /// <summary>오른쪽에 접기 화살표를 단 제목 줄: 누르면 <paramref name="body"/>를 접고 편다. 접으면 화살표가 오른쪽을, 펴면 아래를 가리킨다.</summary>
    private static DockPanel FoldHeader(Control head, FoldBody body)
    {
        var turn = new RotateTransform();
        var arrow = Icon(VectorIcon.ChevronDown, 12);
        arrow.Foreground = AppTheme.DimTextBrush;
        arrow.RenderTransform = turn;
        arrow.Margin = new Thickness(6, 0, 0, 0);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(arrow, Dock.Right);
        var header = new DockPanel { Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        header.Children.Add(arrow);
        header.Children.Add(head);
        ToolTip.SetTip(arrow, UiStrings.Fold_Collapse);
        body.OpennessChanged += () => turn.Angle = -90 * (1 - body.Openness);
        header.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(header).Properties.IsLeftButtonPressed) return;
            body.SetOpen(!body.IsOpen, animate: true);
            ToolTip.SetTip(arrow, body.IsOpen ? UiStrings.Fold_Collapse : UiStrings.Fold_Expand);
            e.Handled = true;
        };
        return header;
    }

    /// <summary>내용을 세로로 스크롤해 보여 주는 패널.</summary>
    public static ScrollViewer ScrollHost(Control content) => new()
    {
        Content = content,
        Background = AppTheme.PanelBrush,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    /// <summary>도움말 풍선. 이름을 붙인 기호만 있는 컨트롤(<see cref="Named{T}"/> — <see cref="ActionButton"/>·그림만 있는 탭)이면 이름 줄(파란 굵은 글씨) 아래에 붙인다.</summary>
    public static T Tip<T>(this T control, string? tip) where T : Control
    {
        string? text = tip is null ? null : Shortcut(tip);
        ToolTip.SetTip(control, TipTitles.TryGetValue(control, out var title) ? TitledTip(title, text) : text);
        return control;
    }

    // ───────────── 단축키 표기 ─────────────

    private static readonly Regex ModifierToken = new(@"\b(Ctrl|Shift|Alt)\+", RegexOptions.Compiled);

    /// <summary>
    /// 단축키 문구("Ctrl+Shift+S")를 이 OS 표기로 바꾼다. macOS는 ⌘⇧⌥ 기호(Ctrl 자리 = ⌘), 그 밖은 그대로.
    /// 문장 안에 섞인 단축키도 바꾼다.
    /// </summary>
    public static string Shortcut(string text)
    {
        if (!Platform.IsMac) return text;
        return ModifierToken.Replace(text, m => m.Groups[1].Value switch
        {
            "Ctrl" => "⌘",
            "Shift" => "⇧",
            _ => "⌥",
        });
    }

    /// <summary>"Ctrl" 자리 수정자(macOS = ⌘)가 눌렸는지.</summary>
    public static bool HasCommand(KeyModifiers m) => (m & Platform.CommandModifier) != 0;

    // ───────────── 창 찾기 ─────────────

    /// <summary>본 창(앱 창 — 모바일은 한 화면 틀의 본 창).</summary>
    public static Window? MainWindow
#if MOBILE
        => MobileShell.Current?.Main;
#else
        => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
#endif

    /// <summary>떠 있는 창 전부(본 창 포함).</summary>
    public static IEnumerable<Window> Windows
#if MOBILE
        => MobileShell.Current?.Windows ?? [];
#else
        => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];
#endif

    /// <summary>컨트롤이 들어 있는 창(창 자신 포함, 없으면 null). 모바일은 창이 TopLevel이 아니라 조상(팝업 안이면 논리 조상)에서 찾는다.</summary>
    public static Window? WindowOf(Visual? visual)
#if MOBILE
        => visual is null ? null
            : Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Window>(visual, includeSelf: true)
              ?? Avalonia.LogicalTree.LogicalExtensions.FindLogicalAncestorOfType<Window>(visual, includeSelf: true);
#else
        => visual is null ? null : TopLevel.GetTopLevel(visual) as Window;
#endif

    /// <summary>창 단위 키·포인터 처리기를 달 뿌리(데스크톱 = TopLevel, 모바일 = 들어 있는 창).</summary>
    public static WindowRoot? RootOf(Visual? visual)
#if MOBILE
        => WindowOf(visual);
#else
        => visual is null ? null : TopLevel.GetTopLevel(visual);
#endif

    /// <summary>컨트롤이 들어 있는 창(없으면 활성 창, 그다음 메인 창).</summary>
    public static Window? Owner(Visual? visual)
    {
        // 본 창 작업 화면 탭 안에 넣은 대화상자(창은 숨어 있음)면 본 창
        if (visual is DialogBase { DockHost: { } host }) return host;
        if (visual is Window w) return w;
        if (WindowOf(visual) is { } top) return top;
        return Windows.FirstOrDefault(x => x.IsActive) ?? MainWindow;
    }

    // ───────────── 동기 대기(모달) ─────────────

    /// <summary>
    /// 작업이 끝날 때까지 UI 메시지를 돌리며 기다린다(중첩 디스패처 프레임). 대화상자를 WinForms처럼 동기로 쓰기 위한 것.
    /// UI 스레드에서만 부른다. 프레임 밖으로 던져진 예외(macOS 창 이벤트 예외)는 <see cref="CrashGuard.Recover"/>가 알린 뒤 계속 기다린다.
    /// </summary>
    public static T Wait<T>(Task<T> task)
    {
        while (!task.IsCompleted)
        {
            try
            {
#if MOBILE
                // 모바일: Avalonia 디스패처가 중첩 프레임을 돌리지 못해 플랫폼 메시지 고리를 직접 중첩해 돌린다(실행 프로젝트가 넣어 줌).
                (MobileShell.RunNestedLoop ?? throw new PlatformNotSupportedException("No nested message loop."))(task);
#else
                var frame = new DispatcherFrame();
                task.ContinueWith(_ => Dispatcher.UIThread.Post(() => frame.Continue = false), TaskScheduler.Default);
                Dispatcher.UIThread.PushFrame(frame);
#endif
                break;
            }
            catch (Exception e) when (CrashGuard.Recover(e, UiStrings.S_Ui_Wait_69BB057E0C))
            {
                // 알렸으니 대화상자를 계속 돌린다.
            }
        }
        return task.GetAwaiter().GetResult();
    }

    public static void Wait(Task task) => Wait(task.ContinueWith(t => { t.GetAwaiter().GetResult(); return 0; }, TaskScheduler.Default));

    /// <summary>
    /// 창을 모달로 띄우고 닫힐 때까지 기다린다(주인 창이 없으면 그냥 띄움). <see cref="DialogBase"/>는 닫힘 처리기(Closed)가 예외를 내
    /// 결과가 오지 않아도(<see cref="CrashGuard"/>가 알림 — 그 뒤 처리기와 결과 알림이 건너뛰어짐) 창이 닫혔으면 더 기다리지 않는다(기본값).
    /// </summary>
    public static T? ShowModal<T>(Window dialog, Visual? owner)
    {
        var o = Owner(owner);
        Task<T?> result;
        if (o is { IsVisible: true } && !ReferenceEquals(o, dialog)) result = dialog.ShowDialog<T?>(o);
        else
        {
            var tcs = new TaskCompletionSource<T?>();
            T? value = default;
            dialog.Closed += (_, _) => tcs.TrySetResult(value);
            dialog.Closing += (_, _) => { if (dialog is DialogBase db && db.DialogResult is var r && r is T t) value = t; };
            dialog.Show();
            result = tcs.Task;
        }
        if (dialog is not DialogBase closing) return Wait(result);
        Wait(Task.WhenAny(result, closing.ClosedTask));
        return result.IsCompleted ? result.GetAwaiter().GetResult() : default;
    }

    // ───────────── 알림 ─────────────

    /// <summary>오류 대화상자.</summary>
    public static void Error(Visual? owner, string message, string? title = null)
        => Ask(owner, message, title ?? UiStrings.S_Ui_Error_D70BCF2886, MessageButtons.OK, MessageIcon.Error);

    public static void Info(Visual? owner, string message, string title = "Chickxel")
        => Ask(owner, message, title, MessageButtons.OK, MessageIcon.Info);

    public static void Warn(Visual? owner, string message, string? title = null)
        => Ask(owner, message, title ?? UiStrings.S_Ui_Warn_A8228BB7D9, MessageButtons.OK, MessageIcon.Warning);

    /// <summary>
    /// 메시지 상자(WinForms MessageBox.Show 대신). 창 닫기 단추는 취소(YesNo는 아니요)다. Enter = 확인(예), Esc = 취소(아니요).
    /// <paramref name="okText"/>·<paramref name="cancelText"/> = 확인(예)·취소(아니요) 단추 글자를 바꿀 때.
    /// <paramref name="noText"/> = <see cref="MessageButtons.YesNoCancel"/>의 아니요 단추 글자를 바꿀 때.
    /// </summary>
    public static DialogResult Ask(Visual? owner, string message, string title, MessageButtons buttons, MessageIcon icon = MessageIcon.None,
        string? okText = null, string? cancelText = null, string? noText = null)
    {
        var dialog = new MessageDialog(message, title, buttons, icon);
        if (okText is not null) dialog.SetOkText(okText);
        if (cancelText is not null) dialog.SetCancelText(cancelText);
        if (noText is not null) dialog.SetNoText(noText);
        return dialog.ShowDialog(owner);
    }

    // ───────────── 파일 대화상자 ─────────────

    private static IStorageProvider? Storage(Visual? owner) => Owner(owner)?.StorageProvider;

    private static IStorageFolder? Folder(IStorageProvider sp, string? dir)
#if MOBILE
        // 모바일 고르기 창은 앱 안 경로에서 열 수 없다(OS 문서 고르기가 지난번 자리를 기억함).
        => null;
#else
        => string.IsNullOrEmpty(dir) || !Directory.Exists(dir) ? null : Wait(sp.TryGetFolderFromPathAsync(dir));
#endif

    /// <summary>고른 파일의 경로(모바일은 OS 문서 저장소의 파일을 앱 안으로 복사한 경로 — <see cref="MobileFiles.Import"/>).</summary>
    private static string? LocalPath(IStorageFile file)
#if MOBILE
        => MobileFiles.Import(file);
#else
        => file.TryGetLocalPath();
#endif

    private static List<FilePickerFileType> Types(FileFilter[] filters)
        => filters.Select(f => new FilePickerFileType(f.Name) { Patterns = f.Patterns }).ToList();

    /// <summary>
    /// 파일 고르기 창을 띄우고 결과를 기다린다. OS가 창을 열지 못하면(리눅스: 데스크톱 포털 백엔드가 없거나 데스크톱 환경을 바꾼 뒤 꼬임)
    /// 오류 문구와 확인할 것을 알리고 <paramref name="cancelled"/>를 돌려준다(취소처럼).
    /// </summary>
    private static T Pick<T>(Visual? owner, Task<T> picker, T cancelled)
    {
        try
        {
            return Wait(picker);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            var message = UiStrings.FormatUi_FilePickerFailed(message: e.Message);
            Error(owner, OperatingSystem.IsLinux() ? message + "\n\n" + UiStrings.Ui_FilePickerFailedLinux : message);
            return cancelled;
        }
    }

    /// <summary>파일 하나 열기. 취소하면 null.</summary>
    public static string? OpenFile(Visual? owner, string title, string? initialDir, params FileFilter[] filters)
    {
        if (Storage(owner) is not { } sp) return null;
        var files = Pick(owner, sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = filters.Length > 0 ? Types(filters) : null,
            SuggestedStartLocation = Folder(sp, initialDir),
        }), []);
        return files.Count > 0 ? LocalPath(files[0]) : null;
    }

    /// <summary>파일 여러 개 열기. 취소하면 빈 목록.</summary>
    public static IReadOnlyList<string> OpenFiles(Visual? owner, string title, string? initialDir, params FileFilter[] filters)
    {
        if (Storage(owner) is not { } sp) return [];
        var files = Pick(owner, sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
            FileTypeFilter = filters.Length > 0 ? Types(filters) : null,
            SuggestedStartLocation = Folder(sp, initialDir),
        }), []);
        return [.. files.Select(LocalPath).OfType<string>()];
    }

    /// <summary>저장할 파일 고르기(덮어쓰기 확인은 OS 대화상자가 함). 취소하면 null.</summary>
    public static string? SaveFile(Visual? owner, string title, string? initialDir, string? suggestedName, string defaultExtension,
        params FileFilter[] filters)
    {
        if (Storage(owner) is not { } sp) return null;
        var file = Pick(owner, sp.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = defaultExtension.TrimStart('.'),
            FileTypeChoices = filters.Length > 0 ? Types(filters) : null,
            SuggestedStartLocation = Folder(sp, initialDir),
            ShowOverwritePrompt = true,
        }), null);
        // macOS는 NFD(한글 자모가 풀린 이름)로 주므로 새 파일 이름은 NFC로 — Unity 등에서 글자가 흩어져 보이지 않게
#if MOBILE
        // 모바일: 앱 안 임시 파일에 쓰게 하고, 다 써지면 고른 곳으로 복사한다.
        var path = file is null ? null : MobileFiles.Export(file, defaultExtension);
#else
        var path = file?.TryGetLocalPath() is { } local ? Chickxel.Core.IO.FileNames.Nfc(local) : null;
#endif
        if (path is not null && Path.GetExtension(path).Length == 0 && defaultExtension.Length > 0)
            path += "." + defaultExtension.TrimStart('.');
        return path;
    }

    /// <summary>폴더 고르기. 취소하면 null.</summary>
    public static string? PickFolder(Visual? owner, string title, string? initialDir = null)
    {
        if (Storage(owner) is not { } sp) return null;
        var folders = Pick(owner, sp.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = Folder(sp, initialDir),
        }), []);
#if MOBILE
        return folders.Count > 0 ? MobileFiles.FolderPath(folders[0]) : null;
#else
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
#endif
    }

    /// <summary>색 고르기 대화상자(알파 포함). 취소하면 null. 미리보기 콜백은 색을 고르는 동안에도 호출된다.</summary>
    public static Color32? PickColor(Visual? owner, Color32 initial, string? title = null, Action<Color32>? onPreview = null)
    {
        var dlg = new ColorPickDialog(title ?? UiStrings.S_Ui_PickColor_83B9DBA5AF, initial, onPreview);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.Value : null;
    }
}

/// <summary>
/// 어두운 테마의 확인/취소 대화상자 바탕. <see cref="ShowDialog"/>는 닫힐 때까지 기다리는 동기 모달이다.
/// 결과가 정해진 단추(<see cref="OkButton"/>·<see cref="CancelButtonControl"/>·<see cref="AddButton"/>)를 누르면 그 결과로 닫히는데,
/// 그 단추의 Click 처리기에서 <c>DialogResult = DialogResult.None</c>으로 하면 닫지 않는다(입력 검사용).
/// 코드에서 <see cref="DialogResult"/>를 None 아닌 값으로 정하면 바로 그 결과로 닫힌다.
/// 창은 그 화면의 작업 영역(작업 표시줄 제외)을 넘지 않게 열리고, 내용이 더 길면 본문(<see cref="Body"/>)만 세로로 스크롤된다(단추 줄은 늘 보임).
/// Enter는 어떤 단추에도 연결하지 않는다(확인·적용·닫기는 단추로만, Esc = 취소). 알림 상자(<see cref="MessageDialog"/>의 확인 하나)만 확인 단추에 초점을 둬 Enter로 닫힌다.
/// </summary>
public class DialogBase : Window
{
    /// <summary>창을 띄우기 전 제목 줄·테두리 높이를 모를 때 어림하는 값(DIP) — 띄운 뒤 실제 값으로 다시 맞춘다.</summary>
    private const double EstimatedChrome = 40;

    protected readonly StackPanel Body;
    protected readonly Button OkButton;
    protected readonly Button CancelButtonControl;
    private readonly StackPanel _buttons;
    /// <summary>단추 줄(왼쪽 끝 단추 자리 + 오른쪽 결과 단추들).</summary>
    private readonly DockPanel _footer;
    /// <summary>본문을 감싼 스크롤: 내용에 맞춰 크기가 정해지는 창이면 화면보다 길 때 세로로 스크롤, 크기를 정해 둔 창이면 본문을 창 높이에 맞춤(스크롤 없음).</summary>
    private readonly ScrollViewer _bodyScroll;
    private readonly Dictionary<Button, DialogResult> _results = new();
    private DialogResult _result;
    private bool _vetoed;

    public DialogBase(string title, string? okText = null)
    {
        okText ??= UiStrings.S_Ui_DialogBase_3713D24337;
        Title = title;
        CanResize = false;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        Body = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
        OkButton = Ui.Button(okText, width: 90);
        CancelButtonControl = Ui.Button(UiStrings.S_Ui_DialogBase_A9649D1FA1, width: 90);
        CancelButtonControl.IsCancel = true;
        _results[OkButton] = DialogResult.OK;
        _results[CancelButtonControl] = DialogResult.Cancel;
        _buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 4,
        };
        _buttons.Children.Add(OkButton);
        _buttons.Children.Add(CancelButtonControl);
        _footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0), Children = { _buttons } };
        _bodyScroll = new ScrollViewer
        {
            Content = Body,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var root = new DockPanel { Margin = new Thickness(12), LastChildFill = true };
        DockPanel.SetDock(_footer, Dock.Bottom);
        root.Children.Add(_footer);
        root.Children.Add(_bodyScroll);
        Content = root;
        // 단추 자신의 Click 처리기가 모두 끝난 뒤(창까지 올라온 뒤) 결과를 정한다(탭 안에 넣으면 그 탭 틀에서 — AddRootHandler).
        AddRootHandler(Button.ClickEvent, OnAnyButtonClick);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // 크기를 정해 둔 창(직접 정한 크기·사용자가 끌어 바꾼 크기)은 본문이 창 높이를 채우는 배치(안쪽 목록 스크롤 등)를 쓰므로 바깥 스크롤을 끈다.
        if (change.Property == SizeToContentProperty && _bodyScroll is not null)
            _bodyScroll.VerticalScrollBarVisibility = SizeToContent.HasFlag(SizeToContent.Height) ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        // 띄운 뒤 내용이 늘어 창이 커지면(효과를 넣는 등) 아래가 작업 영역 밖으로 나가지 않게 다시 옮긴다.
        else if (change.Property == ClientSizeProperty && IsVisible) Dispatcher.UIThread.Post(ClampPosition, DispatcherPriority.Background);
    }

    /// <summary>본문이 창에 다 들어가지 못해 스크롤로 가려진 높이(DIP, 들어가면 0).</summary>
    protected double BodyOverflow => Math.Max(0, _bodyScroll.Extent.Height - _bodyScroll.Viewport.Height);

    /// <summary>띄우기 전에 그 화면의 작업 영역으로 최대 크기를 어림해 둔다(가운데 맞춤이 줄어든 크기로 되게).</summary>
    internal void LimitToScreen(Avalonia.Platform.Screen? screen)
    {
        if (screen is null) return;
        double scale = screen.Scaling;
        MaxWidth = Math.Max(MinWidth, Math.Min(MaxWidth, screen.WorkingArea.Width / scale - EstimatedChrome / 2));
        MaxHeight = Math.Max(MinHeight, Math.Min(MaxHeight, screen.WorkingArea.Height / scale - EstimatedChrome));
    }

    protected override void OnOpened(EventArgs e)
    {
        _everOpened = true;
        base.OnOpened(e);
        if (!_docked) KeepOnScreen();
    }

    /// <summary>띄운 뒤: 실제 제목 줄·테두리 크기로 최대 크기를 다시 맞추고, 창이 작업 영역 밖으로 나가 있으면 안으로 옮긴다.</summary>
    private void KeepOnScreen()
    {
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen) return;
        var area = screen.WorkingArea;
        double scale = screen.Scaling;
        if (FrameSize is { } frame)
        {
            double chromeW = Math.Max(0, frame.Width - ClientSize.Width), chromeH = Math.Max(0, frame.Height - ClientSize.Height);
            MaxWidth = Math.Max(MinWidth, area.Width / scale - chromeW);
            MaxHeight = Math.Max(MinHeight, area.Height / scale - chromeH);
        }
        // 줄어든 크기가 배치된 뒤에 자리를 맞춘다.
        Dispatcher.UIThread.Post(ClampPosition, DispatcherPriority.Background);
    }

    /// <summary>창(제목 줄 포함)이 그 화면의 작업 영역 밖으로 나가 있으면 안으로 옮긴다 — 작업 영역보다 크면 위·왼쪽을 맞춘다.</summary>
    private void ClampPosition()
    {
        if (!IsVisible || FrameSize is not { } size || (Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen) return;
        var area = screen.WorkingArea;
        double scale = screen.Scaling;
        int w = (int)Math.Ceiling(size.Width * scale), h = (int)Math.Ceiling(size.Height * scale);
        int x = Math.Clamp(Position.X, area.X, Math.Max(area.X, area.Right - w));
        int y = Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, area.Bottom - h));
        if (x != Position.X || y != Position.Y) Position = new PixelPoint(x, y);
    }

    /// <summary>결과. None 아닌 값을 넣으면 그 결과로 닫히고, 단추 Click 처리기 안에서 None을 넣으면 닫기를 취소한다.</summary>
    public DialogResult DialogResult
    {
        get => _result;
        set
        {
            if (value == DialogResult.None)
            {
                _vetoed = true;
                _result = DialogResult.None;
                return;
            }
            _result = value;
            Finish(value);
        }
    }

    private void OnAnyButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button b || !_results.TryGetValue(b, out var r)) return;
        bool vetoed = _vetoed;
        _vetoed = false;
        if (vetoed) return;
        _result = r;
        Finish(r);
    }

    /// <summary>모달로 떠 있는지(<see cref="ShowDialog"/> 중) — 튜토리얼은 말풍선이 없는 모달 창을 어둡게 막지 않는다(막으면 앱 전체가 멈춤).</summary>
    public bool IsModal { get; private set; }

    /// <summary>닫힐 때까지 기다리는 모달 대화상자. 창 닫기 단추로 닫으면 Cancel.</summary>
    public DialogResult ShowDialog(Visual? owner)
    {
        _vetoed = false;
        if (Ui.Owner(owner) is { } o) LimitToScreen(o.Screens.ScreenFromWindow(o));
        IsModal = true;
        DialogResult r;
        try
        {
            r = Ui.ShowModal<DialogResult>(this, owner);
        }
        finally
        {
            IsModal = false;
        }
        return r == DialogResult.None ? (_result == DialogResult.None ? DialogResult.Cancel : _result) : r;
    }

    /// <summary>단추를 누르면 이 결과로 닫히게 한다(WinForms Button.DialogResult 대신).</summary>
    protected void SetButtonResult(Button button, DialogResult result) => _results[button] = result;

    /// <summary>확인 버튼 없이 닫기 버튼만 둔다.</summary>
    protected void CloseOnly()
    {
        OkButton.IsVisible = false;
        CancelButtonControl.Content = UiStrings.S_Ui_CloseOnly_11312F9A81;
    }

    /// <summary>
    /// 결과 단추를 하나 더 둔다(누르면 그 결과로 닫힘): 기본은 확인·취소 사이, <paramref name="beforeOk"/>면 확인 앞.
    /// </summary>
    protected Button AddButton(string text, DialogResult result, bool beforeOk = false)
    {
        var b = Ui.Button(text, width: 90);
        _results[b] = result;
        _buttons.Children.Insert(_buttons.Children.IndexOf(beforeOk ? OkButton : CancelButtonControl), b);
        return b;
    }

    /// <summary>단추 줄에 단추 아닌 것(체크 상자 등)을 <paramref name="before"/> 앞에 둔다(누르면 닫히지 않음).</summary>
    protected void AddFooter(Control control, Control before) => _buttons.Children.Insert(_buttons.Children.IndexOf(before), control);

    /// <summary>둘레 여백 없이 내용을 창 끝까지 채운다(메인 창처럼 칸을 나눈 화면 — 단추 줄만 안쪽 여백). 생성자에서 <see cref="Window.Content"/>를 바꾸기 전에 부른다.</summary>
    protected void UseEdgeToEdgeLayout()
    {
        if (Content is DockPanel root) root.Margin = new Thickness(0);
        _footer.Margin = new Thickness(8, 6, 8, 8);
    }

    /// <summary>단추 줄 왼쪽 끝에 둔다(누르면 닫히지 않음 — 웹 쪽 열기 같은 곁 동작).</summary>
    protected void AddFooterLeft(Control control)
    {
        DockPanel.SetDock(control, Dock.Left);
        _footer.Children.Insert(0, control);
    }

    /// <summary>
    /// 창 오른쪽 끝에 위에서 아래까지(단추 줄 옆까지) 칸을 둔다(AI 칸 등 — 본문 스크롤 밖이라 칸이 스스로 스크롤). 탭 안에 넣어도 같은 자리.
    /// 생성자에서 부른다.
    /// </summary>
    protected void AddSidePanel(Control panel)
    {
        if (Content is not DockPanel root) return;
        DockPanel.SetDock(panel, Dock.Right);
        root.Children.Insert(0, panel);
    }

    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>창이 닫히면 끝나는 작업 — Closed 처리기보다 먼저 끝나므로 처리기가 예외를 내도 끝난다(<see cref="Ui.ShowModal{T}"/>).</summary>
    internal Task ClosedTask => _closed.Task;

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // 하위 클래스가 base 다음에 Cancel을 정해도 끝 값을 볼 수 있게 인자를 남긴다(CloseHosted)
        _lastClosing = e;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_closedRaised) return;
        _closedRaised = true;
        _closed.TrySetResult();
        base.OnClosed(e);
    }

    // ───────────── 본 창 작업 화면 탭(MainForm.Workspaces) ─────────────
    // 큰 도구 창은 모달 대신 '맡겨 열기'(Host)로 연다: 결과 단추는 창을 닫지 않고 onResult를 부르고(참이면 닫음), 내용은 본 창의 작업 화면 탭 안(DockIn)
    // 이나 따로 뜨는 창(PopOut)에 둔다. 탭 안이면 창은 숨긴 채 내용만 본 창으로 옮기고, 창에 단 처리기(AddRootHandler)는 탭 틀로 옮겨 단다.

    private MainForm? _hostMain;
    private MainForm.Workspace _workspace;
    private Func<DialogResult, bool>? _onHostedResult;
    /// <summary>탭 안에 넣을 때 내용을 감싸는 틀(포커스를 받아 키가 내용으로 가게 — 창에 단 처리기를 여기에 단다).</summary>
    private Border? _dockFrame;
    private bool _docked, _everOpened, _closedRaised, _cancelIsEsc;
    private WindowClosingEventArgs? _lastClosing;
    private readonly List<(RoutedEvent Event, Delegate Handler, RoutingStrategies Routes, bool HandledToo)> _rootHandlers = new();

    /// <summary>본 창 작업 화면 탭 안에 넣었으면 그 본 창(창은 숨어 있음).</summary>
    internal MainForm? DockHost => _docked ? _hostMain : null;

    /// <summary>맡겨 연 본 창(<see cref="Host"/> — 탭 안이든 따로 뜬 창이든, 맡겨 열지 않았으면 null).</summary>
    internal MainForm? HostMain => _hostMain;

    /// <summary>맡겨 열었는지(<see cref="Host"/> — 탭 안이든 따로 뜬 창이든).</summary>
    internal bool IsHosted => _onHostedResult is not null;

    /// <summary>묻는 상자·하위 창의 주인: 탭 안이면 본 창, 아니면 이 창.</summary>
    protected Window HostWindow => DockHost ?? (Window)this;

    /// <summary>화면에 보이는지: 창이면 떠 있는지, 탭 안이면 그 탭을 보고 있는지.</summary>
    internal bool IsOnScreen => _docked ? _dockFrame!.IsEffectivelyVisible : IsVisible;

    /// <summary><see cref="IsOnScreen"/>가 바뀌었을 수 있음(작업 화면 탭이 바뀜, 탭에 넣음·창으로 뗌) — 도구에 딸린 작은 창을 숨기고 보일 때.</summary>
    protected event Action? OnScreenChanged;

    private void RaiseOnScreenChanged() => OnScreenChanged?.Invoke();

    /// <summary>창 전체에 다는 처리기: 탭 안에 넣으면 내용 틀에도 단다(창은 숨어 있어 이벤트가 오지 않음).</summary>
    protected void AddRootHandler<TArgs>(RoutedEvent<TArgs> routedEvent, EventHandler<TArgs> handler,
        RoutingStrategies routes = RoutingStrategies.Direct | RoutingStrategies.Bubble, bool handledEventsToo = false) where TArgs : RoutedEventArgs
    {
        AddHandler(routedEvent, handler, routes, handledEventsToo);
        _rootHandlers.Add((routedEvent, handler, routes, handledEventsToo));
        if (_docked) _dockFrame!.AddHandler(routedEvent, handler, routes, handledEventsToo);
    }

    /// <summary>
    /// 모달 대신 맡겨 연다: 결과 단추(확인·취소 등)를 누르면 <paramref name="onResult"/>가 받고, 참을 돌려주면 닫는다(거짓이면 그대로 열려 있음).
    /// <paramref name="docked"/>: 본 창 탭 안(true)·따로 뜨는 창(false)·지난번 방식(null). 창 닫기 단추로 닫으면 onResult 없이 닫힌다(정리는 Closed에서).
    /// <paramref name="close"/>: 탭의 닫기 단추가 할 일(기본 <see cref="CloseHosted"/>).
    /// </summary>
    internal void Host(MainForm main, MainForm.Workspace workspace, Func<DialogResult, bool> onResult, bool? docked = null, Action? close = null)
    {
        _hostMain = main;
        _workspace = workspace;
        _onHostedResult = onResult;
        _cancelIsEsc = CancelButtonControl.IsCancel;
        // 닫기·취소 단추는 숨긴다: 끄기(도구 초기화)와 창으로 떼기·본 창에 넣기는 작업 화면 탭 우클릭 메뉴, 따로 뜬 창은 창 닫기 단추로
        CancelButtonControl.IsVisible = false;
        main.RegisterTool(workspace, this, close ?? CloseHosted, PopOut, DockIn);
        main.WorkspaceChanged += RaiseOnScreenChanged;
        Closed += (_, _) =>
        {
            main.WorkspaceChanged -= RaiseOnScreenChanged;
            if (_docked) Undock();
            main.ToolClosed(workspace, this);
        };
        if (docked ?? !main.InWindow(workspace)) DockIn();
        else PopOut();
    }

    /// <summary>내용을 본 창의 작업 화면 탭 안으로 옮기고 그 탭을 보인다(창은 숨김). 다음에도 탭 안으로 연다.</summary>
    internal void DockIn()
    {
        if (_hostMain is not { } main) return;
        if (_docked)
        {
            main.ShowWorkspace(_workspace);
            return;
        }
        var content = (Control?)Content;
        Content = null;
        // 떼어 낸 내용의 배치 대기를 이 창에서 먼저 비운다(본 창에 붙인 뒤 이 창의 배치가 돌면 "wrong LayoutManager"로 멈춤).
        // 한 번도 띄우지 않은 창도 — 만들면서 칸 값을 넣으면 이 창에 배치 대기가 쌓이고, 그 배치는 창을 띄우지 않아도 다음 그리기 때 돈다
        UpdateLayout();
        if (IsVisible) Hide();
        _dockFrame ??= new Border { Focusable = true, Background = AppTheme.BackBrush };
        _dockFrame.Child = content;
        DragDrop.SetAllowDrop(_dockFrame, DragDrop.GetAllowDrop(this));
        foreach (var h in _rootHandlers) _dockFrame.AddHandler(h.Event, h.Handler, h.Routes, h.HandledToo);
        // 탭 안에서 Esc는 도구를 닫지 않는다(본 창의 Esc — 선택 풀기 등 — 와 겹침)
        CancelButtonControl.IsCancel = false;
        _docked = true;
        main.SetWorkspaceInWindow(_workspace, false);
        main.DockWorkspace(_workspace, _dockFrame);
        // 창을 띄운 적이 없으면 열림 처리(Opened 처리기 — 처음 계산 등)를 지금 한다
        if (!_everOpened) OnOpened(EventArgs.Empty);
        RaiseOnScreenChanged();
    }

    /// <summary>탭 안의 내용을 이 창으로 되돌린다(창은 아직 숨김).</summary>
    private void Undock()
    {
        if (!_docked || _hostMain is not { } main) return;
        foreach (var h in _rootHandlers) _dockFrame!.RemoveHandler(h.Event, h.Handler);
        var content = _dockFrame!.Child;
        _dockFrame.Child = null;
        main.UndockWorkspace(_workspace);
        main.UpdateLayout();
        CancelButtonControl.IsCancel = _cancelIsEsc;
        _docked = false;
        Content = content;
    }

    /// <summary>따로 뜨는 창으로 옮겨 띄운다(모달 아님). 다음에도 창으로 연다.</summary>
    internal void PopOut()
    {
        if (_hostMain is not { } main) return;
        Undock();
        main.SetWorkspaceInWindow(_workspace, true);
        if (!IsVisible)
        {
            LimitToScreen(main.Screens.ScreenFromWindow(main));
            Show(main);
        }
        Activate();
        RaiseOnScreenChanged();
    }

    /// <summary>열려 있는 도구를 앞으로: 탭 안이면 그 탭으로 바꾸고, 창이면 띄워 앞으로.</summary>
    internal void BringToFront()
    {
        if (_docked) _hostMain?.ShowWorkspace(_workspace);
        else if (_hostMain is { } main)
        {
            if (!IsVisible) Show(main);
            Activate();
        }
    }

    /// <summary>결과 단추·DialogResult: 맡겨 연 것이면 onResult가 닫을지 정하고, 아니면 그 결과로 창을 닫는다.</summary>
    private void Finish(DialogResult r)
    {
        if (_onHostedResult is not { } onResult)
        {
            Close(r);
            return;
        }
        _result = r;
        if (onResult(r)) CloseHosted();
    }

    /// <summary>
    /// 맡겨 연 도구를 닫는다(탭 안이든 창이든 — 닫기 처리기가 물릴 수 있음). 띄운 적 없는 창은 플랫폼에 따라 닫힘 알림이 오지 않을 수 있어,
    /// 닫기가 물려지지 않았는데 닫힘이 오지 않으면 직접 닫힘 처리를 한다.
    /// </summary>
    internal void CloseHosted()
    {
        if (_closedRaised) return;
        _lastClosing = null;
        Close();
        if (_closedRaised || _lastClosing is { Cancel: true }) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_closedRaised) OnClosed(EventArgs.Empty);
        }, DispatcherPriority.Background);
    }

    /// <summary>마지막 <see cref="CloseHosted"/>가 닫기로 갔는지(닫혔거나 닫힘 처리를 기다리는 중 — 닫기 처리기가 물렸으면 false).</summary>
    internal bool CloseAccepted => _closedRaised || _lastClosing is not { Cancel: true };
}

/// <summary>메시지 상자.</summary>
internal sealed class MessageDialog : DialogBase
{
    public MessageDialog(string message, string title, MessageButtons buttons, MessageIcon icon) : base(title)
    {
        Body.Children.Add(MessageRow(message, icon));
        Body.MinWidth = 280;
        switch (buttons)
        {
            case MessageButtons.OK:
                OkButton.IsVisible = true;
                OkButton.IsCancel = true; // Esc로도 닫힌다(Windows MessageBox와 같게).
                CancelButtonControl.IsVisible = false;
                break;
            case MessageButtons.OKCancel:
                break;
            case MessageButtons.YesNo:
                OkButton.Content = UiStrings.S_Ui_MessageDialog_76C4BD0F9B;
                SetButtonResult(OkButton, DialogResult.Yes);
                CancelButtonControl.Content = UiStrings.S_Ui_MessageDialog_6922C2357A;
                SetButtonResult(CancelButtonControl, DialogResult.No);
                break;
            case MessageButtons.YesNoCancel:
                OkButton.Content = UiStrings.S_Ui_MessageDialog_76C4BD0F9B;
                SetButtonResult(OkButton, DialogResult.Yes);
                _noButton = AddButton(UiStrings.S_Ui_MessageDialog_6922C2357A, DialogResult.No);
                break;
        }
        _noOnClose = buttons == MessageButtons.YesNo;
        // 확인(예)에 초점을 둬 Enter = 확인(예), Esc = 취소(아니요 — 알림은 확인). Tab으로 다른 단추에 옮기면 Enter는 그 단추.
        Opened += (_, _) => OkButton.Focus();
    }

    public void SetOkText(string text) => OkButton.Content = text;

    public void SetCancelText(string text) => CancelButtonControl.Content = text;

    /// <summary><see cref="MessageButtons.YesNoCancel"/>의 아니요 단추 글자(다른 단추 구성에서는 아무것도 하지 않음).</summary>
    public void SetNoText(string text)
    {
        if (_noButton is not null) _noButton.Content = text;
    }

    /// <summary>확인 앞에 단추를 하나 더 둔다(누르면 <paramref name="result"/>로 닫힘 — 알림이면 Enter·Esc는 그대로 확인).</summary>
    public void AddChoice(string text, DialogResult result) => AddButton(text, result, beforeOk: true);

    private Button? _noButton;

    /// <summary>메시지 상자 본문: 왼쪽 아이콘 동그라미(아이콘 없으면 생략) + 고를 수 있는 메시지 글.</summary>
    internal static Control MessageRow(string message, MessageIcon icon)
    {
        VectorIcon? mark = icon switch
        {
            MessageIcon.Error => VectorIcon.X,
            MessageIcon.Warning => VectorIcon.ExclamationMark,
            MessageIcon.Question => VectorIcon.QuestionMark,
            MessageIcon.Info => VectorIcon.InfoMark,
            _ => null,
        };
        var color = icon switch
        {
            MessageIcon.Error => Color.FromRgb(230, 90, 90),
            MessageIcon.Warning => AppTheme.WarningColor,
            _ => AppTheme.AccentColor,
        };
        var row = new DockPanel();
        if (mark is { } m)
        {
            var badge = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Background = AppTheme.Brush(color),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new IconView(m, Brushes.White, 3) { Width = 18, Height = 18 },
            };
            DockPanel.SetDock(badge, Dock.Left);
            row.Children.Add(badge);
        }
        row.Children.Add(new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 520, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private readonly bool _noOnClose;

    public new DialogResult ShowDialog(Visual? owner)
    {
        var r = base.ShowDialog(owner);
        return r == DialogResult.Cancel && _noOnClose ? DialogResult.No : r;
    }
}

/// <summary>확인·취소가 필요한 곳에서 재사용 색 편집기를 감싸는 대화상자.</summary>
internal sealed class ColorPickDialog : DialogBase
{
    private readonly ColorPickerEditor _editor;

    public ColorPickDialog(string title, Color32 initial, Action<Color32>? onPreview = null) : base(title)
    {
        // 대상 도움말(F1): 창 = "색 고르기"의 다른 창의 색 고르기 소제목(편집기 안은 편집기가 자리를 정함)
        this.HelpAt("screen-color-picker", anchor: "Color pickers in other windows");
        _editor = new ColorPickerEditor(initial);
        if (onPreview is not null) _editor.ColorChanged += (_, _) => onPreview(_editor.Color);
        Body.Children.Add(_editor);
    }

    public Color32 Value => _editor.Color;
}
