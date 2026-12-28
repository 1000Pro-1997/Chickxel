using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>타임랩스 내보내기 창에서 마지막으로 쓴 설정(앱 전체 — 배율은 캔버스 크기에 따라 달라 담지 않는다).</summary>
public sealed class TimelapseExportSettings
{
    public TimelapseFormat Format { get; set; }
    /// <summary>전체 길이에 맞춤(꺼짐 = 장면마다 시간).</summary>
    public bool FitDuration { get; set; } = true;
    public double Seconds { get; set; } = 10;
    public int FrameMs { get; set; } = 100;
    public double HoldSeconds { get; set; } = 2;
    /// <summary>배경색 위에 합성(꺼짐 = 투명 배경).</summary>
    public bool UseBackground { get; set; } = true;
    /// <summary>배경색(#RRGGBB, 투명으로 돌려도 기억).</summary>
    public string BackgroundColor { get; set; } = "#FFFFFF";
}

/// <summary>
/// 타임랩스 내보내기 창(파일 &gt; 타임랩스 내보내기… — 애니메이션 내보내기 창과 같은 모양): 왼쪽에 이 문서의 기록(켜고 끄기·장 수·지우기)과
/// 형식(GIF·APNG·MP4)·속도(전체 길이 또는 장면마다)·배율·마지막 장면 멈춤·배경, 오른쪽에 재생 미리보기와 장면 수·크기·길이.
/// 파란 [내보내기]는 저장할 곳을 물어 바로 쓰고 창은 열어 둔다(왼쪽 아래 결과 줄). 지금 그림이 마지막으로 찍은 장과 다르면 마지막 장면으로 덧붙인다.
/// </summary>
internal sealed class TimelapseExportDialog : DialogBase
{
    private static readonly TimelapseFormat[] Formats = [TimelapseFormat.Gif, TimelapseFormat.Apng, TimelapseFormat.Mp4];

    private readonly SpriteProject _project;
    private readonly AppSettings _settings;
    private readonly string? _folder;
    private readonly CheckBox _record = Ui.Check(UiStrings.Timelapse_RecordThis);
    private readonly TextBlock _shotsLabel = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _clear;
    private readonly ComboBox _format;
    private readonly Control _mp4Info, _gifInfo;
    private readonly RadioButton _fit = Radio("speed", UiStrings.Timelapse_SpeedTotal), _each = Radio("speed", UiStrings.Timelapse_SpeedEach);
    private readonly NumericUpDown _seconds, _frameMs, _scale, _hold;
    private readonly RadioButton _bgTransparent = Radio("bg", UiStrings.Timelapse_BgTransparent), _bgColor = Radio("bg", UiStrings.Timelapse_BgColor);
    private readonly ColorField _color;
    private readonly TextBlock _summary = new() { Foreground = AppTheme.TextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 4, 2, 0) };
    private readonly TextBlock _result = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 520 };
    private readonly Player _preview = new() { MinWidth = 320, MinHeight = 300 };
    /// <summary>지금 그림(찍어 둔 마지막 장과 다르면 마지막 장면으로 덧붙임). 아직 만들지 않았으면 null.</summary>
    private TimelapseShot? _current;
    private IReadOnlyList<TimelapseShot> _shots = [];
    private bool _syncing;

    /// <param name="frame">편집 중인 프레임(마지막 장면으로 덧붙일 지금 그림).</param>
    /// <param name="folder">저장 창이 처음 열릴 폴더.</param>
    public TimelapseExportDialog(SpriteProject project, int frame, AppSettings settings, string? folder)
        : base(UiStrings.Timelapse_ExportTitle, UiStrings.Anim_FileExportOk)
    {
        _project = project;
        _settings = settings;
        _folder = folder;
        var saved = settings.TimelapseExport;
        CancelButtonControl.Content = UiStrings.S_Ui_CloseOnly_11312F9A81;
        OkButton.Background = AppTheme.AccentBrush;
        OkButton.Foreground = Brushes.White;
        OkButton.FontWeight = FontWeight.Bold;
        OkButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 880;
        Height = 600;
        MinWidth = 700;
        MinHeight = 460;

        // ── 기록(이 문서) ──
        var recorder = project.Timelapse;
        _record.IsChecked = recorder.Enabled;
        _record.IsCheckedChanged += (_, _) =>
        {
            if (_syncing || recorder.Enabled == _record.On()) return;
            recorder.Enabled = _record.On();
            _project.IsDirty = true;
        };
        _clear = Ui.ActionButton(VectorIcon.Trash, UiStrings.Timelapse_Clear, (_, _) => Dispatcher.UIThread.Post(ClearRecording)).Tip(UiStrings.Timelapse_ClearTip);
        string megabytes = (TimelapseRecorder.MaxBytes >> 20).ToString(CultureInfo.CurrentCulture);
        var recordGroup = Ui.Group(UiStrings.Timelapse_RecordGroup, Ui.Stack(
            Ui.Row(_record, Ui.InfoBadge(UiStrings.FormatTimelapse_RecordInfo(shots: TimelapseRecorder.MaxShots.ToString("N0", CultureInfo.CurrentCulture), megabytes: megabytes))),
            Ui.Row(_shotsLabel, _clear)));

        // ── 형식 ──
        _format = Ui.Combo(0, UiStrings.Anim_FormatGif, UiStrings.Anim_FormatApng, UiStrings.Anim_FormatMp4);
        _format.Width = double.NaN;
        _format.HorizontalAlignment = HorizontalAlignment.Stretch;
        _format.SelectedIndex = Math.Max(0, Array.IndexOf(Formats, saved.Format));
        _mp4Info = Ui.InfoBadge(UiStrings.Timelapse_Mp4Info);
        _gifInfo = Ui.InfoBadge(UiStrings.Timelapse_GifInfo);
        var infos = Ui.Row(_gifInfo, _mp4Info);
        DockPanel.SetDock(infos, Dock.Right);
        var formatGroup = Ui.Group(UiStrings.Anim_FileExportFormat, new DockPanel { Children = { infos, _format } });

        // ── 속도 ──
        _seconds = Ui.Num((decimal)TimelapseOptions.MinSeconds, (decimal)TimelapseOptions.MaxSeconds,
            (decimal)Math.Clamp(saved.Seconds, TimelapseOptions.MinSeconds, TimelapseOptions.MaxSeconds), 70, decimals: 1)
            .Presets(3, 5, 10, 15, 30, 60).Unit(UiStrings.Timelapse_Seconds).RecentKey("timelapse.seconds");
        _frameMs = Ui.Num(TimelapseOptions.MinFrameMs, TimelapseOptions.MaxFrameMs, Math.Clamp(saved.FrameMs, TimelapseOptions.MinFrameMs, TimelapseOptions.MaxFrameMs), 70)
            .Presets(20, 30, 50, 100, 200, 500).Unit("ms").RecentKey("timelapse.frameMs");
        (saved.FitDuration ? _fit : _each).IsChecked = true;
        var speedGroup = Ui.Group(UiStrings.Timelapse_SpeedGroup, Ui.Stack(
            Ui.Row(_fit, _seconds, Ui.Label(UiStrings.Timelapse_Seconds), Ui.InfoBadge(UiStrings.FormatTimelapse_SpeedInfo(min: TimelapseOptions.MinFrameMs))),
            Ui.Row(_each, _frameMs, Ui.Label("ms"))));

        // ── 그림: 배율, 마지막 장면 멈춤 ──
        int side = Math.Max(project.Width, project.Height);
        _scale = Ui.Num(1, GifOptions.MaxScale, Math.Clamp((int)Math.Round(256.0 / side), 1, TimelapseFilm.MaxScale(project.Width, project.Height)), 70)
            .Presets(1, 2, 3, 4, 5, 6, 8, 10).Unit("×").Tip(UiStrings.FormatTimelapse_ScaleTip(max: TimelapseOptions.MaxOutputSide));
        _hold = Ui.Num(0, (decimal)TimelapseOptions.MaxHoldSeconds, (decimal)Math.Clamp(saved.HoldSeconds, 0, TimelapseOptions.MaxHoldSeconds), 70, decimals: 1, increment: 0.5m)
            .Presets(0, 1, 2, 3, 5).Unit(UiStrings.Timelapse_Seconds).Tip(UiStrings.Timelapse_HoldTip);
        var lookGroup = Ui.Group(UiStrings.Anim_FileExportLook, Lines(
            (UiStrings.Timelapse_Scale, Ui.Row(_scale, Ui.Label("×"))),
            (UiStrings.Timelapse_Hold, Ui.Row(_hold, Ui.Label(UiStrings.Timelapse_Seconds)))));

        // ── 배경 ──
        _color = new ColorField(Color32.TryParseHex(saved.BackgroundColor, out var bg) ? bg.WithAlpha(255) : Color32.White);
        (saved.UseBackground ? _bgColor : _bgTransparent).IsChecked = true;
        var backgroundGroup = Ui.Group(UiStrings.Timelapse_Background, Ui.Stack(_bgTransparent, Ui.Row(_bgColor, _color)));

        var left = Ui.ScrollHost(Ui.Stack(recordGroup, formatGroup, speedGroup, lookGroup, backgroundGroup));

        // ── 설정 | 나눔줄 | 미리보기(아래에 장면 수·크기·길이) ──
        var columns = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(340, GridUnitType.Pixel) { MinWidth = 300 },
                new ColumnDefinition(6, GridUnitType.Pixel),
                new ColumnDefinition(1, GridUnitType.Star) { MinWidth = 260 },
            },
        };
        var splitter = new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Background = AppTheme.BorderBrush, Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        _preview.Margin = new Thickness(10, 4, 0, 2);
        DockPanel.SetDock(_summary, Dock.Bottom);
        var right = new DockPanel { Children = { _summary, _preview } };
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(right, 2);
        columns.Children.AddRange([left, splitter, right]);
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        root.Children.Add(columns);
        AddFooterLeft(_result);

        _format.SelectionChanged += (_, _) => Refresh();
        foreach (var r in new[] { _fit, _each, _bgTransparent, _bgColor }) r.IsCheckedChanged += (_, _) => { if (r.On()) Refresh(); };
        foreach (var n in new[] { _seconds, _frameMs, _scale, _hold }) n.ValueChanged += (_, _) => Refresh();
        _color.ColorChanged += (_, _) => Refresh();

        // 파란 내보내기: 바로 쓰고 창은 열어 둔다
        OkButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.None;
            Dispatcher.UIThread.Post(Export);
        };
        // 기록기는 작업 스레드에서도 알린다(켜는 순간 찍는 첫 장의 압축이 끝났을 때 등)
        void OnRecorderChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(Reload, DispatcherPriority.Background);
        recorder.Changed += OnRecorderChanged;
        Closed += (_, _) =>
        {
            recorder.Changed -= OnRecorderChanged;
            _preview.Show(null, null);
            Remember();
        };

        // 지금 그림: 순서표만 여기서 만들고 합성·압축은 작업 스레드에서(무거운 효과가 있어도 창이 멈추지 않게)
        recorder.WaitIdle();
        var plan = project.PlanFrame(Math.Clamp(frame, 0, project.Frames.Count - 1));
        Task.Run(() => TimelapseShot.Of(plan.Render())).ContinueWith(t =>
        {
            if (!t.IsCompletedSuccessfully) return;
            Dispatcher.UIThread.Post(() =>
            {
                _current = t.Result;
                Reload();
            }, DispatcherPriority.Background);
        }, TaskScheduler.Default);
        Reload();
    }

    private static RadioButton Radio(string group, string text) => new() { GroupName = group, Content = text, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>"이름 | 내용" 줄들(이름 칸 폭을 맞춤).</summary>
    private static Grid Lines(params (string Label, Control Field)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto") };
        for (int i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = rows[i].Label, Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 10, 0) };
            rows[i].Field.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetRow(label, i);
            Grid.SetRow(rows[i].Field, i);
            Grid.SetColumn(rows[i].Field, 1);
            grid.Children.Add(label);
            grid.Children.Add(rows[i].Field);
        }
        return grid;
    }

    private TimelapseFormat Format => Formats[Math.Max(0, _format.SelectedIndex)];

    /// <summary>배경색(투명이면 null). 영상에는 투명이 없어 MP4는 늘 색이다.</summary>
    private Color32? Background => _bgColor.On() || Format == TimelapseFormat.Mp4 ? _color.Color.WithAlpha(255) : null;

    private TimelapseOptions Options => new()
    {
        Format = Format,
        FitDuration = _fit.On(),
        Seconds = (double)_seconds.NumValue(),
        FrameMs = (int)_frameMs.NumValue(),
        Scale = (int)_scale.NumValue(),
        HoldSeconds = (double)_hold.NumValue(),
        Background = Background,
    };

    /// <summary>기록한 장을 다시 읽는다: 지금 그림이 마지막 장과 다르면(간격·솎기로 안 찍혔거나 기록을 꺼 둔 동안 그림) 끝에 덧붙인다.</summary>
    private void Reload()
    {
        var recorder = _project.Timelapse;
        var shots = recorder.Snapshot();
        _syncing = true;
        _record.IsChecked = recorder.Enabled;
        _syncing = false;
        _shotsLabel.Text = UiStrings.FormatTimelapse_Shots(count: shots.Length.ToString("N0", CultureInfo.CurrentCulture), size: AppTrash.FormatSize(recorder.ByteCount));
        _clear.IsEnabled = shots.Length > 0;
        _shots = shots.Length > 0 && _current is { } now && (now.Hash != shots[^1].Hash || now.Width != shots[^1].Width || now.Height != shots[^1].Height)
            ? [.. shots, now]
            : shots;
        Refresh();
    }

    /// <summary>설정대로 장면을 다시 고르고 미리보기·요약·단추를 맞춘다.</summary>
    private void Refresh()
    {
        bool mp4 = Format == TimelapseFormat.Mp4;
        _mp4Info.IsVisible = mp4;
        _gifInfo.IsVisible = Format == TimelapseFormat.Gif;
        // 영상에는 투명이 없다
        _bgTransparent.IsEnabled = !mp4;
        if (mp4 && _bgTransparent.On()) _bgColor.IsChecked = true;
        _seconds.IsEnabled = _fit.On();
        _frameMs.IsEnabled = _each.On();
        _color.IsEnabled = _bgColor.On();
        OkButton.IsEnabled = _shots.Count > 0;
        if (_shots.Count == 0)
        {
            _summary.Text = UiStrings.Timelapse_Empty;
            _preview.Show(null, null);
            return;
        }
        var film = TimelapseFilm.Plan(_shots, Options);
        _scale.Maximum = TimelapseFilm.MaxScale(film.Width, film.Height);
        _summary.Text = UiStrings.FormatTimelapse_Summary(
            frames: film.FrameCount.ToString("N0", CultureInfo.CurrentCulture), shots: _shots.Count.ToString("N0", CultureInfo.CurrentCulture),
            width: film.OutputWidth, height: film.OutputHeight, seconds: (film.TotalMs / 1000.0).ToString("0.#", CultureInfo.CurrentCulture));
        _preview.Show(film, Background);
    }

    private void ClearRecording()
    {
        var recorder = _project.Timelapse;
        if (Ui.Ask(this, UiStrings.FormatTimelapse_ClearAsk(count: recorder.ShotCount.ToString("N0", CultureInfo.CurrentCulture)), UiStrings.Timelapse_Clear,
                MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK) return;
        recorder.Clear();
        _project.IsDirty = true;
    }

    /// <summary>마지막으로 쓴 설정을 앱 설정에 담는다.</summary>
    private void Remember()
    {
        var s = _settings.TimelapseExport;
        s.Format = Format;
        s.FitDuration = _fit.On();
        s.Seconds = (double)_seconds.NumValue();
        s.FrameMs = (int)_frameMs.NumValue();
        s.HoldSeconds = (double)_hold.NumValue();
        s.UseBackground = _bgColor.On();
        s.BackgroundColor = _color.Color.WithAlpha(255).ToHex();
        _settings.Save();
    }

    /// <summary>파란 내보내기: 저장할 곳을 물어 쓰고(진행 창, 취소할 수 있음) 왼쪽 아래에 결과를 보인다.</summary>
    private void Export()
    {
        if (_shots.Count == 0) return;
        var options = Options;
        var film = TimelapseFilm.Plan(_shots, options);
        string? ffmpeg = null;
        if (options.Format == TimelapseFormat.Mp4 && (ffmpeg = FfmpegTool.Locate(_settings)) is null)
        {
            Ui.Error(this, UiStrings.Timelapse_Mp4Info);
            return;
        }
        var (extension, name) = options.Format switch
        {
            TimelapseFormat.Apng => (".png", UiStrings.Anim_FormatApng),
            TimelapseFormat.Mp4 => (".mp4", UiStrings.Anim_FormatMp4),
            _ => (".gif", UiStrings.Anim_FormatGif),
        };
        var path = Ui.SaveFile(this, UiStrings.Timelapse_ExportTitle, _folder, _project.BaseName + "-timelapse" + extension, extension, new FileFilter(name, "*" + extension));
        if (path is null) return;
        var background = options.Background ?? Color32.White;
        int total = options.Format == TimelapseFormat.Mp4 ? film.VideoFrames().Count + 1 : film.WriteSteps;
        string? written;
        try
        {
            written = ProgressDialog<string>.Run(this, UiStrings.Timelapse_ExportTitle, UiStrings.Timelapse_Progress, total, (progress, token) =>
            {
                int done = 0;
                void Step() => progress.Report(++done);
                switch (options.Format)
                {
                    case TimelapseFormat.Mp4: FfmpegTool.WriteMp4(ffmpeg!, film.VideoFrames(Step), film.FrameMs, path, background, token, film.Scale); break;
                    case TimelapseFormat.Apng: film.WriteApng(path, Step, token); break;
                    default: film.WriteGif(path, Step, token); break;
                }
                // 있던 파일을 덮어쓰면 옛 NFD 이름(macOS)이 남을 수 있어 NFC로 바꿈
                FileNames.FixStored([path]);
                return path;
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportFailed, ex.Message));
            return;
        }
        if (written is null) return;
        Remember();
        var text = string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportResult, Path.GetFileName(written));
        if (film.UnreadableShots is > 0 and var unreadable) text += " · " + UiStrings.FormatTimelapse_Unreadable(count: unreadable);
        _result.Text = text;
        ToolTip.SetTip(_result, written);
    }

    /// <summary>
    /// 재생 미리보기: 장면을 실제 시간대로(마지막 장면 멈춤 포함) 되풀이해 보인다. 장면은 보일 때 하나씩 작업 스레드에서 풀어 그림 한 장만 들고 있다
    /// (수천 장을 미리 풀어 두지 않음). 칸에 들어가는 가장 큰 정수 배율(작으면 맞춤)로 체커 또는 배경색 위에 그린다.
    /// </summary>
    private sealed class Player : Control
    {
        // 상시 타이머는 기본 우선순위(Background) — 입력보다 앞서 돌지 않게
        private readonly DispatcherTimer _timer = new();
        private readonly Stopwatch _clock = new();
        private TimelapseFilm? _film;
        private Color32? _background;
        private WriteableBitmap? _bitmap;
        private int _shown = -1, _generation;
        private bool _decoding;

        public Player() => _timer.Tick += (_, _) => Advance();

        /// <summary>보일 타임랩스를 바꾼다(null이면 비움).</summary>
        public void Show(TimelapseFilm? film, Color32? background)
        {
            _film = film;
            _background = background;
            _generation++;
            _shown = -1;
            _timer.Stop();
            if (film is null)
            {
                _bitmap?.Dispose();
                _bitmap = null;
                InvalidateVisual();
                return;
            }
            _clock.Restart();
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(film.FrameMs, TimelapseOptions.MinFrameMs, 100));
            _timer.Start();
            Advance();
        }

        /// <summary>지금 시각의 장면이 보이는 것과 다르면 풀어서 바꾼다(푸는 중이면 다음 틱에).</summary>
        private void Advance()
        {
            if (_film is not { } film || _decoding) return;
            int index = (int)Math.Min(film.FrameCount - 1, _clock.ElapsedMilliseconds % film.TotalMs / film.FrameMs);
            if (index == _shown) return;
            _decoding = true;
            int generation = _generation;
            Task.Run(() => film.Frame(index)).ContinueWith(t => Dispatcher.UIThread.Post(() =>
            {
                _decoding = false;
                if (generation != _generation || !t.IsCompletedSuccessfully) return;
                _bitmap?.Dispose();
                _bitmap = ImageUtil.ToBitmap(t.Result);
                _shown = index;
                InvalidateVisual();
            }, DispatcherPriority.Background), TaskScheduler.Default);
        }

        public override void Render(DrawingContext g)
        {
            var bounds = new Rect(Bounds.Size);
            g.FillRectangle(AppTheme.BackBrush, bounds);
            if (_bitmap is not { } bmp) return;
            int w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
            double s = Math.Floor(Math.Min(bounds.Width / w, bounds.Height / h));
            if (s < 1) s = Math.Min(bounds.Width / w, bounds.Height / h);
            var dest = new Rect(Math.Floor((bounds.Width - w * s) / 2), Math.Floor((bounds.Height - h * s) / 2), w * s, h * s);
            if (_background is { } bg) g.FillRectangle(new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B)), dest);
            else AppTheme.DrawChecker(g, dest, 8);
            using (ImageUtil.Pixelated(g))
                g.DrawImage(bmp, new Rect(0, 0, w, h), dest);
            g.DrawRectangle(null, AppTheme.Pen(AppTheme.BorderColor), dest.Inflate(0.5));
        }
    }
}
