using Chickxel.App.Localization;
using Chickxel.Core.Cli;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;

namespace Chickxel.App;

/// <summary>일괄 내보내기가 앱에서 받는 것(이 설치의 경로 암호, ffmpeg로 MP4 쓰기) — 명령줄(<c>export</c>)과 폴더 일괄 내보내기 창이 같이 쓴다.</summary>
internal static class BatchExportHosts
{
    public static BatchExportHost Create()
    {
        var ffmpeg = new Lazy<string?>(() => FfmpegTool.Locate(App.Settings));
        return new BatchExportHost(App.PathCipher, (frames, frameMs, path, background, token) =>
            FfmpegTool.WriteMp4(ffmpeg.Value ?? throw new IOException(DomainStrings.Cli_Error_NoFfmpeg), frames, frameMs, path, background, token));
    }
}

/// <summary>
/// 파일 &gt; 폴더 일괄 내보내기: 폴더(하위 폴더 포함 여부)에서 프로젝트·애니메이션 문서를 찾아 목록으로 보이고(저장된 내보내기 목록이 있는 것만 고를 수 있음),
/// 고른 파일마다 저장된 내보내기 목록을 그대로 만든다 — 명령줄 <c>export</c>와 같은 실행기(<see cref="BatchExport"/>). 찾기와 내보내기는 작업 스레드에서 돌고,
/// 진행 막대·취소·결과 요약과 실패 목록을 보인다. 디스크의 파일을 읽으므로 열어 둔 문서의 저장하지 않은 변경은 들어가지 않는다.
/// </summary>
public sealed class BatchExportDialog : DialogBase
{
    private const int ListWidth = 620, ListHeight = 240, NameWidth = 400;

    private sealed record Row(BatchInput Input, BatchExportInfo Info, CheckBox Check, TextBlock State);

    private readonly BatchExportHost _host = BatchExportHosts.Create();
    private readonly TextBox _folder;
    private readonly CheckBox _recursive, _onSave, _outside;
    private readonly StackPanel _list = new() { Spacing = 1 };
    private readonly TextBlock _count, _status;
    private readonly SelectableTextBlock _report;
    private readonly ProgressBar _bar;
    private readonly Button _browse, _all, _none;
    private readonly List<Row> _rows = [];
    private readonly List<string> _written = [];
    /// <summary>진행 막대를 맞추는 타이머(기본 우선순위 — 입력을 밀지 않음). 내보내는 동안만 돈다.</summary>
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private CancellationTokenSource? _cancel;
    /// <summary>찾기 차례(바뀌면 앞서 시작한 찾기의 결과는 버림).</summary>
    private int _scan;
    /// <summary>지금 내보내는 파일(작업 스레드가 적고 타이머가 읽음): 번호, 고른 수, 그 파일의 진행.</summary>
    private volatile Running? _running;

    private sealed record Running(int Index, int Count, string Path, WorkProgress Work);

    /// <summary>이번에 쓴 파일들(창을 닫은 뒤 파일 목록을 새로 고칠 때).</summary>
    public IReadOnlyList<string> Written => _written;

    /// <param name="folder">처음 보일 폴더(파일 브라우저의 폴더).</param>
    public BatchExportDialog(string? folder) : base(UiStrings.BatchExport_Title, UiStrings.BatchExport_Run)
    {
        CancelButtonControl.Content = UiStrings.S_Ui_CloseOnly_11312F9A81;

        // ── 폴더
        _folder = Ui.Text(folder ?? "", NameWidth + 60);
        _folder.KeyDown += (_, e) =>
        {
            // 입력 칸의 Enter = 적은 폴더 확정(창의 확인과 상관없음)
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Scan();
        };
        _folder.LostFocus += (_, _) => Scan();
        _browse = Ui.ActionButton(VectorIcon.FolderOpen, UiStrings.BatchExport_Browse, (_, _) => Browse()).Tip(UiStrings.BatchExport_PickTitle);
        _recursive = Ui.Check(UiStrings.BatchExport_Recursive, true);
        _recursive.IsCheckedChanged += (_, _) => Scan(force: true);
        Body.Children.Add(Ui.Group(UiStrings.BatchExport_GroupFolder, Ui.Stack(Ui.Row(_folder, _browse), _recursive)));

        // ── 찾은 파일
        _count = Ui.Label("");
        _count.Foreground = AppTheme.DimTextBrush;
        _count.VerticalAlignment = VerticalAlignment.Center;
        _all = Ui.Button(UiStrings.BatchExport_SelectAll, (_, _) => CheckAll(true));
        _none = Ui.Button(UiStrings.BatchExport_SelectNone, (_, _) => CheckAll(false));
        var listBox = new Border
        {
            Width = ListWidth,
            Height = ListHeight,
            Background = AppTheme.InputBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = _list, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        };
        Body.Children.Add(Ui.Group(UiStrings.BatchExport_GroupFiles, Ui.Stack(Ui.Row(_all, _none, _count), listBox)));

        // ── 설정
        _onSave = Ui.Check(UiStrings.BatchExport_OnSave);
        _outside = Ui.Check(UiStrings.BatchExport_Outside);
        Body.Children.Add(Ui.Group(UiStrings.BatchExport_GroupOptions,
            Ui.Stack(Ui.Row(_onSave, Ui.InfoBadge(UiStrings.BatchExport_Info)), Ui.Row(_outside, Ui.InfoBadge(UiStrings.BatchExport_OutsideInfo)))));

        // ── 진행·결과
        _bar = new ProgressBar { Minimum = 0, Maximum = 1, Width = ListWidth, Height = 8, Margin = new Thickness(0, 2, 0, 2) };
        _status = Ui.Label("");
        _status.Foreground = AppTheme.DimTextBrush;
        _status.Width = ListWidth;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _report = new SelectableTextBlock { Foreground = AppTheme.TextBrush, TextWrapping = TextWrapping.Wrap, Width = ListWidth - 20, IsVisible = false };
        var reportScroll = new ScrollViewer { Content = _report, MaxHeight = 110, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Body.Children.Add(Ui.Group(UiStrings.BatchExport_GroupProgress, Ui.Stack(_bar, _status, reportScroll)));

        OkButton.Click += (_, _) =>
        {
            // 내보내기는 창을 닫지 않는다
            DialogResult = DialogResult.None;
            Start();
        };
        CancelButtonControl.Click += (_, _) =>
        {
            // 내보내는 중이면 닫지 않고 취소만
            if (_cancel is not { } running) return;
            running.Cancel();
            _status.Text = UiStrings.BatchExport_Cancelling;
            DialogResult = DialogResult.None;
        };
        Closing += (_, _) => _cancel?.Cancel();
        _timer.Tick += (_, _) => ShowProgress();
        Scan(force: true);
    }

    private void Browse()
    {
        var start = Directory.Exists(_folder.Text) ? _folder.Text : null;
        if (Ui.PickFolder(this, UiStrings.BatchExport_PickTitle, start) is not { } picked) return;
        _folder.Text = picked;
        Scan();
    }

    // ───────────── 찾기 ─────────────

    private string? _scanned;

    /// <summary>폴더에서 내보낼 파일을 찾아 목록을 채운다(작업 스레드에서 — 파일마다 내보내기 목록의 줄 수만 읽음). 같은 폴더면 <paramref name="force"/>일 때만 다시.</summary>
    private void Scan(bool force = false)
    {
        var folder = _folder.Text?.Trim() ?? "";
        if (_cancel is not null || !force && folder == _scanned) return;
        _scanned = folder;
        int scan = ++_scan;
        _rows.Clear();
        _list.Children.Clear();
        if (folder.Length == 0 || !Directory.Exists(folder))
        {
            _count.Text = folder.Length == 0 ? UiStrings.BatchExport_PickFolderHint : UiStrings.BatchExport_NoFolder;
            UpdateButtons();
            return;
        }
        _count.Text = UiStrings.BatchExport_Scanning;
        UpdateButtons();
        bool recursive = _recursive.On();
        var host = _host;
        Task.Run(() =>
        {
            List<BatchInput> found;
            string? error = null;
            try
            {
                found = BatchExport.Find([folder], recursive, []);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                found = [];
                error = ex.Message;
            }
            var infos = found.Select(i => BatchExport.Inspect(i.Path, host)).ToList();
            Dispatcher.UIThread.Post(() =>
            {
                if (scan == _scan) Fill(folder, found, infos, error);
            }, DispatcherPriority.Background);
        });
    }

    private void Fill(string folder, List<BatchInput> found, List<BatchExportInfo> infos, string? error)
    {
        for (int i = 0; i < found.Count; i++)
        {
            var info = infos[i];
            bool usable = info.Error is null && info.Rows > 0;
            var check = Ui.Check(Path.GetRelativePath(folder, found[i].Path), usable);
            check.IsEnabled = usable;
            check.Width = NameWidth;
            check.IsCheckedChanged += (_, _) => UpdateButtons();
            var state = Ui.Label(info.Error is not null ? UiStrings.BatchExport_Unreadable
                : info.Rows == 0 ? UiStrings.BatchExport_NoRows
                : UiStrings.FormatBatchExport_Rows(count: info.Rows, onSave: info.OnSaveRows));
            state.Foreground = info.Error is not null ? AppTheme.WarningBrush : AppTheme.DimTextBrush;
            state.VerticalAlignment = VerticalAlignment.Center;
            state.TextTrimming = TextTrimming.CharacterEllipsis;
            state.Width = ListWidth - NameWidth - 36;
            if (info.Error is { } message) state.Tip(message);
            _rows.Add(new Row(found[i], info, check, state));
            _list.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 1, 0, 1), Children = { check, state } }.Tip(found[i].Path));
        }
        if (error is not null) _count.Text = error;
        UpdateButtons(error is null);
    }

    private void CheckAll(bool on)
    {
        foreach (var r in _rows.Where(r => r.Check.IsEnabled)) r.Check.IsChecked = on;
    }

    private void UpdateButtons(bool count = false)
    {
        bool running = _cancel is not null;
        int chosen = _rows.Count(r => r.Check.On());
        if (count || _rows.Count > 0)
            _count.Text = _rows.Count == 0 ? UiStrings.BatchExport_NoneFound : UiStrings.FormatBatchExport_Count(chosen: chosen, total: _rows.Count);
        OkButton.IsEnabled = !running && chosen > 0;
        _folder.IsEnabled = _browse.IsEnabled = _recursive.IsEnabled = _onSave.IsEnabled = _outside.IsEnabled = !running;
        _all.IsEnabled = _none.IsEnabled = !running && _rows.Any(r => r.Check.IsEnabled);
        _list.IsEnabled = !running;
        CancelButtonControl.Content = running ? UiStrings.S_Ui_DialogBase_A9649D1FA1 : UiStrings.S_Ui_CloseOnly_11312F9A81;
    }

    // ───────────── 내보내기 ─────────────

    private void Start()
    {
        var chosen = _rows.Where(r => r.Check.On()).ToList();
        if (chosen.Count == 0 || _cancel is not null) return;
        var cancel = _cancel = new CancellationTokenSource();
        var options = new BatchExportOptions { OnSaveOnly = _onSave.On(), AllowOutside = _outside.On() };
        var host = _host;
        _report.IsVisible = false;
        _bar.Value = 0;
        _status.Text = "";
        UpdateButtons();
        _timer.Start();
        var observer = new Observer(this, chosen);
        Task.Run(() =>
        {
            BatchResult? result = null;
            Exception? failure = null;
            try
            {
                result = BatchExport.Run([.. chosen.Select(r => r.Input)], options, host, observer, cancel.Token);
            }
            catch (Exception ex)
            {
                // 실행기가 입력의 실패로 적지 못한 예외는 화면 스레드에서 다시 던져 오류 기록에 남긴다.
                failure = ex;
            }
            Dispatcher.UIThread.Post(() =>
            {
                Finish(result);
                if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            }, DispatcherPriority.Background);
        });
    }

    /// <summary>실행기의 알림(작업 스레드)을 화면으로 넘긴다: 지금 파일은 타이머가 읽고, 끝난 파일은 그 줄의 상태로.</summary>
    private sealed class Observer(BatchExportDialog owner, List<Row> rows) : IBatchObserver
    {
        public void Started(int index, int count, string path, WorkProgress work) => owner._running = new Running(index, count, path, work);

        public void Finished(int index, int count, BatchItemResult result)
            => Dispatcher.UIThread.Post(() => owner.ShowResult(rows[index], result), DispatcherPriority.Background);
    }

    private void ShowProgress()
    {
        if (_running is not { } now || _cancel is null) return;
        _bar.Value = (now.Index + now.Work.Fraction) / now.Count;
        if (!_cancel.IsCancellationRequested) _status.Text = $"[{now.Index + 1}/{now.Count}] {Path.GetFileName(now.Path)}";
    }

    private void ShowResult(Row row, BatchItemResult r)
    {
        _written.AddRange(r.Outputs);
        row.State.Text = r.Status switch
        {
            BatchItemStatus.Failed => UiStrings.BatchExport_Failed,
            BatchItemStatus.Cancelled => UiStrings.BatchExport_Cancelled,
            BatchItemStatus.Nothing => UiStrings.BatchExport_Nothing,
            _ => r.Skipped.Count > 0 || r.Error is not null
                ? UiStrings.FormatBatchExport_DoneSkipped(count: r.Outputs.Count, skipped: r.Skipped.Count + (r.Error is null ? 0 : 1))
                : UiStrings.FormatBatchExport_Done(count: r.Outputs.Count),
        };
        row.State.Foreground = r.IsProblem ? AppTheme.WarningBrush : r.Status == BatchItemStatus.Nothing ? AppTheme.DimTextBrush : AppTheme.SavedBrush;
        row.State.Tip(BatchText.Problems(r) is { Count: > 0 } problems ? string.Join("\n", problems) : null);
    }

    private void Finish(BatchResult? result)
    {
        _timer.Stop();
        _running = null;
        _cancel?.Dispose();
        _cancel = null;
        UpdateButtons();
        if (result is null) return;
        _bar.Value = result.Cancelled ? _bar.Value : 1;
        _status.Text = BatchText.Summary(result);
        // 실패·건너뜀 목록(파일마다 까닭)
        var lines = result.Items.SelectMany(i => BatchText.Problems(i).Select(line => $"{Path.GetFileName(i.Input)}: {line}")).ToList();
        if (result.Items.Any(i => i.Skipped.Any(s => s.Outside))) lines.Add(UiStrings.BatchExport_OutsideHint);
        _report.Text = string.Join("\n", lines);
        _report.IsVisible = lines.Count > 0;
    }
}
