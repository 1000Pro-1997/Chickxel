#if !MOBILE
using System.Text;
using Chickxel.App.Localization;
using Chickxel.Core.Cli;
using Chickxel.Core.IO;
using SkiaSharp;

namespace Chickxel.App;

/// <summary>
/// 인자 없이 <c>chickxel</c>을 치면 뜨는 터미널 화면. 화면을 비우고 병아리·워드마크 머리, 시작 안내, 아래쪽 입력 상자를 그린 뒤
/// <c>/export</c>·<c>/pixelate</c> 같은 명령을 받아 기존 명령줄 실행기로 넘긴다. 바탕은 칠하지 않고 터미널 바탕을 그대로 쓴다.
/// </summary>
internal static class TerminalHome
{
    public const string Name = "tui";
    private static string Reset => _color ? "\x1b[0m" : "";
    private static string Dim => _color ? "\x1b[2m" : "";
    private static string Bold => _color ? "\x1b[1m" : "";

    // 칙셀 병아리 팔레트: 몸 #FFD84A → 부리 #FF8A2A, 그림자는 외곽선 #5A3D00 쪽.
    private static readonly (int R, int G, int B) GradientFrom = (255, 216, 74), GradientTo = (255, 138, 42);
    private static readonly (int R, int G, int B) Shadow = (150, 104, 30), Muted = (150, 140, 160), Accent = (255, 196, 64);
    private static readonly (int R, int G, int B) Good = (120, 200, 120), Bad = (240, 110, 100);

    // 6줄 그림자 글꼴의 CHICKXEL. 꽉 찬 칸은 그라데이션, 선 문자는 그림자 색.
    private static readonly string[] Wordmark =
    [
        " ██████╗██╗  ██╗██╗ ██████╗██╗  ██╗██╗  ██╗███████╗██╗     ",
        "██╔════╝██║  ██║██║██╔════╝██║ ██╔╝╚██╗██╔╝██╔════╝██║     ",
        "██║     ███████║██║██║     █████╔╝  ╚███╔╝ █████╗  ██║     ",
        "██║     ██╔══██║██║██║     ██╔═██╗  ██╔██╗ ██╔══╝  ██║     ",
        "╚██████╗██║  ██║██║╚██████╗██║  ██╗██╔╝ ██╗███████╗███████╗",
        " ╚═════╝╚═╝  ╚═╝╚═╝ ╚═════╝╚═╝  ╚═╝╚═╝  ╚═╝╚══════╝╚══════╝",
    ];

    private static bool _color;

    public static int Run(string[] args, CliHost host, TextReader input, TextWriter output, TextWriter error,
        Func<string[], int> runCommand)
    {
        if (args is [Name, "--help" or "-h"])
        {
            output.WriteLine(UiStrings.FormatTerminal_Usage(program: host.Program));
            return CliRunner.ExitOk;
        }
        if (args is not ([Name] or [Name, "--preview"]))
        {
            error.WriteLine(UiStrings.FormatTerminal_Usage(program: host.Program));
            return CliRunner.ExitUsage;
        }

        bool preview = args.Length == 2 || Console.IsInputRedirected || Console.IsOutputRedirected;
        _color = CommandLine.TryEnableTerminalColor(out var restore);
        try
        {
            if (!preview) Clear(output);
            DrawHeader(output, host.Version);
            DrawTips(output);
            output.Flush();
            if (!preview) Interact(input, output, runCommand);
        }
        finally
        {
            output.Write(Reset);
            output.Flush();
            restore();
        }
        return CliRunner.ExitOk;
    }

    // ───────────── 입력 ─────────────

    private static void Interact(TextReader input, TextWriter output, Func<string[], int> run)
    {
        while (true)
        {
            string? line = Prompt(input, output);
            if (line is null) return;
            if (line.Length == 0) continue;

            var words = Split(line);
            string head = words[0].ToLowerInvariant();
            string[] rest = [.. words.Skip(1)];
            switch (head)
            {
                case "/quit" or "/exit" or "/q" or "quit" or "exit" or "q":
                    return;
                case "/clear" or "/cls" or "clear" or "cls":
                    Clear(output);
                    DrawHeader(output, AppInfo.VersionText);
                    DrawTips(output);
                    continue;
                case "/help" or "/h" or "/?" or "help" or "h":
                    // /help = 묶음 상자로 모든 명령, /help <명령> = 그 명령의 자세한 쓰는 법, /help all = 명령줄 전체 도움말.
                    string topic = rest.Length > 0 ? rest[0].TrimStart('/', '-').ToLowerInvariant() : "";
                    if (topic.Length == 0) DrawHelp(output);
                    else if (topic == "all") run(["--help"]);
                    else if (topic is CliArguments.ExportName or CliArguments.PixelateName || HeadlessCommands.IsCommand([topic])) run([topic, "--help"]);
                    else output.WriteLine("  " + Paint(UiStrings.FormatTerminal_Unknown(command: rest[0]), Bad));
                    break;
                case "/presets" or "presets" or "3":
                    run([CliArguments.PixelateName, "--list-presets"]);
                    break;
                case "/export" or "export" or "1" or "/pixelate" or "pixelate" or "2":
                    bool export = head is "/export" or "export" or "1";
                    string[]? command = rest.Length > 0
                        ? [export ? CliArguments.ExportName : CliArguments.PixelateName, .. rest]
                        : AskForJob(input, output, export);
                    if (command is null) break;
                    int code = run(command);
                    output.WriteLine();
                    output.WriteLine(code == CliRunner.ExitOk
                        ? "  " + Paint(UiStrings.Terminal_Done, Good)
                        : "  " + Paint(UiStrings.Terminal_CheckOutput, Bad));
                    break;
                default:
                    // 창 없이 보고 고치는 명령(call·view·tools …)은 / 없이도, / 붙여도 그대로 넘긴다.
                    string bare = head.TrimStart('/');
                    if (HeadlessCommands.IsCommand([bare])) run([bare, .. rest]);
                    else if (head.StartsWith('-')) run(words);
                    else output.WriteLine("  " + Paint(UiStrings.FormatTerminal_Unknown(command: words[0]), Bad));
                    break;
            }
            output.WriteLine();
        }
    }

    /// <summary>
    /// 아래쪽 입력 상자(위·아래 가는 줄 사이의 <c>&gt;</c> 줄과 그 아래 안내)를 그리고 한 줄을 받는다.
    /// 받은 뒤에는 상자를 지우고 그 자리에 보낸 명령만 남겨, 위로 대화처럼 쌓인다.
    /// </summary>
    private static string? Prompt(TextReader input, TextWriter output)
    {
        int width = Math.Max(20, SafeWidth() - 1);
        string rule = Paint(new string('─', width), Muted);
        if (!_color)
        {
            output.Write("> ");
            output.Flush();
            return input.ReadLine()?.Trim();
        }

        output.WriteLine(rule);
        output.WriteLine(Paint(">", Accent));
        output.WriteLine(rule);
        output.Write(Dim + "  " + UiStrings.Terminal_Footer + Reset);
        // 입력 줄로 올라가 > 뒤에 커서를 둔다.
        output.Write("\x1b[2A\r\x1b[2C");
        output.Flush();
        string? line = input.ReadLine();

        // 입력이 여러 줄로 감겼으면 그만큼 더 올라가 상자를 통째로 지운다.
        int wrapped = line is null ? 0 : (2 + Cells(line)) / (width + 1);
        output.Write($"\x1b[{2 + wrapped}A\r\x1b[J");
        if (line is null) return null;
        line = line.Trim();
        if (line.Length > 0)
        {
            output.WriteLine(Paint("> ", Accent) + Bold + line + Reset);
            output.WriteLine();
        }
        output.Flush();
        return line;
    }

    private static string[]? AskForJob(TextReader input, TextWriter output, bool export)
    {
        string? source = Unquote(Ask(input, output, UiStrings.Terminal_Input));
        if (string.IsNullOrEmpty(source)) return null;

        string? option = Ask(input, output, export ? UiStrings.Terminal_Format : UiStrings.Terminal_Preset);
        if (option is null || (!export && option.Length == 0)) return null;
        string? destination = Unquote(Ask(input, output, UiStrings.Terminal_Output));
        if (destination is null) return null;
        output.WriteLine();

        var args = new List<string> { export ? CliArguments.ExportName : CliArguments.PixelateName };
        if (option.Length > 0) args.Add((export ? "--format=" : "--preset=") + Unquote(option));
        if (destination.Length > 0) args.Add("--out=" + destination);
        args.AddRange(["--", source]);
        return [.. args];
    }

    private static string? Ask(TextReader input, TextWriter output, string label)
    {
        output.Write("  " + Paint(label, Muted) + Paint("  > ", Accent));
        output.Flush();
        return input.ReadLine()?.Trim();
    }

    /// <summary>빈칸으로 나누되 따옴표로 묶은 것은 한 낱말로(Windows 경로의 \는 그대로).</summary>
    private static string[] Split(string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        char quote = '\0';
        bool any = false;
        foreach (char c in line)
        {
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                else word.Append(c);
            }
            else if (c is '"' or '\'') { quote = c; any = true; }
            else if (char.IsWhiteSpace(c))
            {
                if (any || word.Length > 0) words.Add(word.ToString());
                word.Clear();
                any = false;
            }
            else word.Append(c);
        }
        if (any || word.Length > 0) words.Add(word.ToString());
        return [.. words];
    }

    private static string? Unquote(string? text)
        => text is { Length: >= 2 } && text[0] is '"' or '\'' && text[0] == text[^1] ? text[1..^1] : text;

    // ───────────── 그리기 ─────────────

    private static void Clear(TextWriter output)
    {
        if (_color) output.Write("\x1b[2J\x1b[3J\x1b[H");
    }

    private static void DrawHeader(TextWriter output, string version)
    {
        output.WriteLine();
        if (!_color)
        {
            output.WriteLine($"  CHICKXEL  v{version}");
            output.WriteLine("  " + UiStrings.Terminal_Subtitle);
            output.WriteLine();
            return;
        }

        var chick = ChickRows();
        int wordmarkWidth = Wordmark[0].Length;
        bool wide = SafeWidth() >= 2 + 14 + 3 + wordmarkWidth + 2;
        bool showWordmark = SafeWidth() >= wordmarkWidth + 4;
        string caption = Paint("v" + version, Accent) + Dim + "  ·  " + UiStrings.Terminal_Subtitle + Reset;

        if (wide)
        {
            // 병아리(왼쪽, 7줄)와 워드마크(오른쪽 6줄 + 판 줄)를 나란히.
            int rows = Math.Max(chick.Count, Wordmark.Length + 1);
            for (int y = 0; y < rows; y++)
            {
                string left = y < chick.Count ? chick[y] : new string(' ', 14);
                string right = y < Wordmark.Length ? WordmarkRow(y) : y == Wordmark.Length ? caption : "";
                output.WriteLine("  " + left + "   " + right);
            }
        }
        else
        {
            foreach (var row in chick) output.WriteLine("  " + row);
            output.WriteLine();
            if (showWordmark)
                for (int y = 0; y < Wordmark.Length; y++) output.WriteLine("  " + WordmarkRow(y));
            else
                output.WriteLine("  " + Bold + Paint("CHICKXEL", GradientFrom));
            output.WriteLine("  " + caption);
        }
        output.WriteLine();
        output.WriteLine("  " + Dim + Environment.CurrentDirectory + Reset);
        output.WriteLine();
    }

    private static void DrawTips(TextWriter output)
    {
        if (!_color)
        {
            output.WriteLine("  " + UiStrings.Terminal_Tips);
            DrawCommands(output);
            output.WriteLine();
            foreach (var link in Links) output.WriteLine($"  {link.Name}  {link.Url}");
            output.WriteLine();
            return;
        }

        // 왼쪽 = 시작하기(명령), 오른쪽 = 링크(픽셀 아이콘 + 이름 + 주소). 폭이 모자라면 위아래로.
        var commands = CommandRows();
        int commandColumn = commands.Max(c => Cells(c.Command)) + 3;
        var left = commands.Select(c => (Paint(Pad(c.Command, commandColumn), Accent) + Dim + c.Detail + Reset, commandColumn + Cells(c.Detail))).ToList();
        left.Add(("", 0));
        foreach (var tip in UiStrings.Terminal_Hints.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            left.Add((Dim + tip + Reset, Cells(tip)));
        var right = new List<(string Text, int Cells)>();
        foreach (var link in Links)
        {
            var icon = TerminalImage.Lines(IconImage(link.Icon), checker: false, maxColumns: IconSize, maxLines: 3);
            string name = Bold + link.Name + Reset, url = Hyperlink(link.Url, Dim + Short(link.Url) + Reset);
            right.Add((icon[0] + "  " + name, IconSize + 2 + Cells(link.Name)));
            right.Add((icon[1] + "  " + url, IconSize + 2 + Short(link.Url).Length));
            right.Add((icon[2], IconSize));
        }

        int leftWidth = left.Max(l => l.Item2), rightWidth = Math.Max(right.Max(r => r.Cells), Cells(UiStrings.Terminal_Links) + 4);
        int width = SafeWidth();
        if (2 + leftWidth + 4 + 2 + rightWidth + 4 <= width)
        {
            if (right.Count > 0 && right[^1].Cells == IconSize) right.RemoveAt(right.Count - 1);
            int height = Math.Max(left.Count, right.Count);
            var a = Box(UiStrings.Terminal_Tips, left, leftWidth, height);
            var b = Box(UiStrings.Terminal_Links, right, rightWidth, height);
            for (int i = 0; i < a.Count; i++) output.WriteLine("  " + a[i] + "  " + b[i]);
        }
        else
        {
            foreach (var line in Box(UiStrings.Terminal_Tips, left, leftWidth, left.Count)) output.WriteLine("  " + line);
            foreach (var line in Box(UiStrings.Terminal_Links, right, rightWidth, right.Count)) output.WriteLine("  " + line);
        }
        output.WriteLine();

        // 보이는 주소는 짧게(누르면 전체 주소로 열림): GitHub는 저장소 이름만.
        static string Short(string url) => url.Replace("https://", "").Replace("github.com/", "").TrimEnd('/');
    }

    /// <summary>둥근 모서리 상자(윗변에 제목). 줄은 (색 글, 칸 수) — 안쪽 폭에 맞춰 채우고 높이만큼 빈 줄을 더한다.</summary>
    private static List<string> Box(string title, List<(string Text, int Cells)> rows, int inner, int height)
    {
        string edge(string s) => Paint(s, Muted);
        var lines = new List<string>
        {
            edge("╭─ ") + Bold + Paint(title, Accent) + edge(" " + new string('─', Math.Max(0, inner - Cells(title) - 1)) + "╮"),
        };
        for (int i = 0; i < height; i++)
        {
            var (text, cells) = i < rows.Count ? rows[i] : ("", 0);
            lines.Add(edge("│") + " " + text + new string(' ', Math.Max(0, inner - cells)) + " " + edge("│"));
        }
        lines.Add(edge("╰" + new string('─', inner + 2) + "╯"));
        return lines;
    }

    /// <summary>터미널이 지원하면 누를 수 있는 링크(OSC 8 — 지원하지 않는 터미널은 글만 보인다).</summary>
    private static string Hyperlink(string url, string text) => $"\x1b]8;;{url}\x1b\\{text}\x1b]8;;\x1b\\";

    private enum LinkIcon { Globe, Discord, GitHub, Store }

    private static readonly (string Name, string Url, LinkIcon Icon)[] Links =
    [
        (UiStrings.Terminal_LinkSite, AppInfo.WebsiteUrl, LinkIcon.Globe),
        (UiStrings.Terminal_LinkDiscord, AppInfo.DiscordUrl, LinkIcon.Discord),
        ("GitHub", AppUpdate.RepoUrl, LinkIcon.GitHub),
        (UiStrings.Terminal_LinkStore, AppInfo.StoreUrl, LinkIcon.Store),
    ];

    private const int IconSize = 8;

    /// <summary>8×6 픽셀 아이콘(반 칸 블록으로 8칸·3줄, 맨 아래 줄은 비워 링크 사이를 띄움). 색: 온라인 = 청록, 디스코드 = 보라, GitHub = 밝은 회색, 상점 = 노랑.</summary>
    private static Chickxel.Core.Model.PixelImage IconImage(LinkIcon icon)
    {
        (string[] Rows, (int R, int G, int B) Color) art = icon switch
        {
            LinkIcon.Globe => (["..####..", ".##WW##.", "#WWWWWW#", ".##WW##.", "..####.."], (64, 200, 190)),
            LinkIcon.Discord => ([".##..##.", "########", "#WW##WW#", "########", ".#....#."], (110, 120, 245)),
            LinkIcon.GitHub => ([".#....#.", "########", "#W####W#", "########", ".##..##."], (225, 225, 230)),
            _ => (["..####..", "..#..#..", "########", "########", ".######."], (255, 196, 64)),
        };
        var image = new Chickxel.Core.Model.PixelImage(IconSize, 6);
        for (int y = 0; y < art.Rows.Length; y++)
            for (int x = 0; x < IconSize; x++)
                image.Set(x, y, art.Rows[y][x] switch
                {
                    '#' => new Chickxel.Core.Model.Color32((byte)art.Color.R, (byte)art.Color.G, (byte)art.Color.B),
                    'W' => new Chickxel.Core.Model.Color32(30, 30, 40),
                    _ => Chickxel.Core.Model.Color32.Transparent,
                });
        return image;
    }

    /// <summary>/help: 명령을 묶음마다 둥근 상자로(명령 칸 폭은 상자끼리 맞춤), 그 아래 대상 설명.</summary>
    private static void DrawHelp(TextWriter output)
    {
        string file = UiStrings.Terminal_FilePlaceholder, target = UiStrings.Terminal_Target, command = UiStrings.Terminal_Command;
        (string Title, (string Command, string Detail)[] Rows)[] groups =
        [
            (UiStrings.Terminal_GroupExport,
            [
                ($"/export [{file}]", UiStrings.Terminal_TipExport),
                ($"/pixelate [{file}]", UiStrings.Terminal_TipPixelate),
                ("/presets", UiStrings.Terminal_TipPresets),
            ]),
            (UiStrings.Terminal_GroupEdit,
            [
                ($"/view <{target}>", UiStrings.Terminal_TipView),
                ($"/call <{target}> <tool> [JSON]", UiStrings.Terminal_TipCall),
                ($"/batch <{target}> <{file}.json>", UiStrings.Terminal_TipBatch),
                ($"/new <{file}>", UiStrings.Terminal_TipNew),
                ("/tools [tool]", UiStrings.Terminal_TipToolsFind),
                ("/vfx-list", UiStrings.Terminal_TipVfxList),
            ]),
            (UiStrings.Terminal_GroupTerminal,
            [
                ($"/help <{command}>", UiStrings.Terminal_TipHelpCommand),
                ("/help all", UiStrings.Terminal_TipHelpAll),
                ("/clear", UiStrings.Terminal_TipClear),
                ("/quit", UiStrings.Terminal_TipQuit),
            ]),
        ];
        int column = groups.SelectMany(g => g.Rows).Max(r => Cells(r.Command)) + 3;
        var notes = UiStrings.Headless_HelpTargets.Split('\n').Select(l => l.TrimEnd()).Append("").Append(UiStrings.Terminal_HelpOutside).ToList();

        if (!_color)
        {
            foreach (var (title, rows) in groups)
            {
                output.WriteLine("  " + title);
                foreach (var (c, d) in rows) output.WriteLine("    " + Pad(c, column) + d);
                output.WriteLine();
            }
            foreach (var note in notes) output.WriteLine("  " + note);
            return;
        }

        int inner = Math.Max(groups.SelectMany(g => g.Rows).Max(r => column + Cells(r.Detail)), groups.Max(g => Cells(g.Title) + 4));
        foreach (var (title, rows) in groups)
        {
            var lines = rows.Select(r => (Paint(Pad(r.Command, column), Accent) + Dim + r.Detail + Reset, column + Cells(r.Detail))).ToList();
            foreach (var line in Box(title, lines, inner, lines.Count)) output.WriteLine("  " + line);
        }
        output.WriteLine();
        foreach (var note in notes) output.WriteLine("  " + Dim + note + Reset);
    }

    private static void DrawCommands(TextWriter output)
    {
        var items = CommandRows();
        int column = items.Max(i => Cells(i.Command)) + 3;
        foreach (var (command, detail) in items)
            output.WriteLine("  " + Paint(Pad(command, column), Accent) + Dim + detail + Reset);
    }

    private static (string Command, string Detail)[] CommandRows()
    {
        string file = UiStrings.Terminal_FilePlaceholder;
        return
        [
            ($"/export [{file}]", UiStrings.Terminal_TipExport),
            ($"/pixelate [{file}]", UiStrings.Terminal_TipPixelate),
            ("/presets", UiStrings.Terminal_TipPresets),
            ($"/view <{UiStrings.Terminal_Target}>", UiStrings.Terminal_TipView),
            ($"/call <{UiStrings.Terminal_Target}> <tool>", UiStrings.Terminal_TipCall),
            ("/tools", UiStrings.Terminal_TipTools),
            ("/help", UiStrings.Terminal_TipHelp),
        ];
    }

    /// <summary>병아리 그림을 반 칸 블록(▀·▄)으로: 한 글자 칸에 위아래 두 픽셀. 빈 픽셀은 터미널 바탕 그대로.</summary>
    private static List<string> ChickRows()
    {
        using var stream = typeof(TerminalHome).Assembly.GetManifestResourceStream("Chickxel.Terminal.Chick.png")
            ?? throw new InvalidOperationException("Missing Chickxel terminal mascot.");
        using var bitmap = SKBitmap.Decode(stream);
        var rows = new List<string>();
        for (int y = 0; y < bitmap.Height; y += 2)
        {
            var line = new StringBuilder();
            for (int x = 0; x < bitmap.Width; x++)
            {
                var top = bitmap.GetPixel(x, y);
                var bottom = y + 1 < bitmap.Height ? bitmap.GetPixel(x, y + 1) : SKColors.Transparent;
                bool t = top.Alpha > 127, b = bottom.Alpha > 127;
                if (t && b) line.Append($"\x1b[38;2;{top.Red};{top.Green};{top.Blue};48;2;{bottom.Red};{bottom.Green};{bottom.Blue}m▀");
                else if (t) line.Append($"\x1b[49;38;2;{top.Red};{top.Green};{top.Blue}m▀");
                else if (b) line.Append($"\x1b[49;38;2;{bottom.Red};{bottom.Green};{bottom.Blue}m▄");
                else line.Append("\x1b[0m ");
            }
            line.Append(Reset);
            rows.Add(line.ToString());
        }
        return rows;
    }

    private static string WordmarkRow(int row)
    {
        string text = Wordmark[row];
        var line = new StringBuilder();
        for (int x = 0; x < text.Length; x++)
        {
            char c = text[x];
            if (c == ' ') { line.Append(' '); continue; }
            double t = (double)x / (text.Length - 1);
            var color = c == '█' ? Mix(GradientFrom, GradientTo, t) : Shadow;
            line.Append($"\x1b[38;2;{color.R};{color.G};{color.B}m{c}");
        }
        return line.Append(Reset).ToString();
    }

    private static (int R, int G, int B) Mix((int R, int G, int B) a, (int R, int G, int B) b, double t)
        => ((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    private static string Paint(string text, (int R, int G, int B) color)
        => _color ? $"\x1b[38;2;{color.R};{color.G};{color.B}m{text}{Reset}" : text;

    private static int SafeWidth()
    {
        try { if (Console.WindowWidth > 0) return Console.WindowWidth; }
        catch (IOException) { }
        // 콘솔이 아니면(파이프 등) COLUMNS(유닉스 관례), 없으면 80칸.
        return int.TryParse(Environment.GetEnvironmentVariable("COLUMNS"), out int columns) && columns > 0 ? columns : 80;
    }

    // 터미널 문구는 영문·한글만 쓴다. 한글 음절은 두 칸이다.
    /// <summary>터미널에서 차지하는 칸 수: 한글·한자·가나·전각 기호는 두 칸, 타이 등의 결합 부호는 0칸.</summary>
    private static int Cells(string text)
    {
        int cells = 0;
        foreach (char c in text)
            cells += c switch
            {
                >= '\u1100' and <= '\u115f' or >= '\u2e80' and <= '\u303e' or >= '\u3041' and <= '\ua4cf'
                    or >= '\uac00' and <= '\ud7a3' or >= '\uf900' and <= '\ufaff' or >= '\ufe30' and <= '\ufe4f'
                    or >= '\uff00' and <= '\uff60' or >= '\uffe0' and <= '\uffe6' => 2,
                _ when char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark
                    or System.Globalization.UnicodeCategory.EnclosingMark => 0,
                _ => 1,
            };
        return cells;
    }
    private static string Pad(string text, int width) => text + new string(' ', Math.Max(0, width - Cells(text)));
}
#endif
