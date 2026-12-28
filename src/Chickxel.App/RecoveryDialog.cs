using Avalonia.VisualTree;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 복구 저장 문서(파일 &gt; 복구 저장 문서 보기…, 갑자기 꺼진 뒤 켜면 저절로): 보관함(<see cref="RecoveryStore.Kept"/>)의 사본을
/// 갑자기 꺼졌을 때 열려 있던 문서 · 저장하지 않고 닫은 문서로 나눠 보이고, 체크한 것을 되살리거나(결과 OK — <see cref="Checked"/>) 지운다.
/// 켤 때 묻는 창이면 방금 찾은(이번에 갑자기 꺼진) 문서만 미리 체크해 둔다. Enter는 어떤 단추에도 연결하지 않는다(<see cref="DialogBase"/>).
/// </summary>
internal sealed class RecoveryDialog : DialogBase
{
    private const int ThumbSize = 40, TextWidth = 400;

    private readonly RecoveryStore _store;
    private readonly StackPanel _list = new() { Orientation = Orientation.Vertical, Spacing = 6 };
    private readonly List<(RecoveryEntry Entry, CheckBox Box)> _rows = new();
    private readonly List<WriteableBitmap> _thumbs = new();
    private readonly Button _delete;

    /// <param name="justCrashed">켤 때 묻는 창이면 방금 찾은 사본의 id(미리 체크하고 안내 글을 보임). 메뉴로 열었으면 null.</param>
    /// <param name="keepDays">보관 기간(일, 0 = 제한 없음) — 안내 글에 쓴다.</param>
    public RecoveryDialog(RecoveryStore store, IReadOnlySet<string>? justCrashed, int keepDays) : base(UiStrings.Recovery_Title, UiStrings.S_TrashDialog_TrashDialog_2C94038691)
    {
        _store = store;
        CancelButtonControl.Content = UiStrings.S_Ui_CloseOnly_11312F9A81;
        _delete = Ui.ActionButton(VectorIcon.Trash, UiStrings.Recovery_Delete, (_, _) => DeleteChecked()).Tip(UiStrings.Recovery_DeleteTip);
        AddFooterLeft(_delete);
        if (justCrashed is not null) Body.Children.Add(Note(UiStrings.Recovery_CrashedIntro, bold: true));
        Body.Children.Add(new ScrollViewer
        {
            Content = _list,
            MaxHeight = 420,
            MinWidth = ThumbSize + TextWidth + 60,
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });
        var keep = Note(keepDays > 0 ? UiStrings.FormatRecovery_KeepNote(days: keepDays) : UiStrings.Recovery_KeepNoteForever);
        keep.Foreground = AppTheme.DimTextBrush;
        keep.Margin = new Thickness(0, 8, 0, 0);
        Body.Children.Add(keep);
        Closed += (_, _) => DisposeThumbs();
        Reload(justCrashed);
    }

    /// <summary>체크한(되살리거나 지울) 사본들(보인 순서대로).</summary>
    public IReadOnlyList<RecoveryEntry> Checked => _rows.Where(r => r.Box.On()).Select(r => r.Entry).ToList();

    /// <summary>사본의 보일 이름(이름을 모르면 "새 프로젝트").</summary>
    public static string TitleOf(RecoveryInfo info) => info.Title.Length > 0 ? info.Title : SpriteProject.UntitledName;

    private static TextBlock Note(string text, bool bold = false)
    {
        var label = Ui.Label(text, bold);
        label.TextWrapping = TextWrapping.Wrap;
        label.MaxWidth = ThumbSize + TextWidth + 60;
        label.HorizontalAlignment = HorizontalAlignment.Left;
        return label;
    }

    private void DisposeThumbs()
    {
        foreach (var t in _thumbs) t.Dispose();
        _thumbs.Clear();
    }

    /// <summary>보관함을 다시 읽어 목록을 채운다(묶음 상자 둘 — 비어 있는 쪽은 빼고, 둘 다 비면 안내 한 줄). <paramref name="check"/>의 사본은 체크해 둔다.</summary>
    private void Reload(IReadOnlySet<string>? check = null)
    {
        DisposeThumbs();
        _rows.Clear();
        _list.Children.Clear();
        var entries = _store.Kept();
        AddGroup(UiStrings.Recovery_GroupCrashed, entries.Where(e => e.Info.Crashed), check);
        AddGroup(UiStrings.Recovery_GroupClosed, entries.Where(e => !e.Info.Crashed), check);
        if (entries.Count == 0)
        {
            var empty = Note(UiStrings.Recovery_Empty);
            empty.Foreground = AppTheme.DimTextBrush;
            _list.Children.Add(empty);
        }
        UpdateButtons();
    }

    private void AddGroup(string title, IEnumerable<RecoveryEntry> entries, IReadOnlySet<string>? check)
    {
        var rows = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };
        foreach (var entry in entries) rows.Children.Add(MakeRow(entry, check?.Contains(entry.Id) == true));
        if (rows.Children.Count > 0) _list.Children.Add(Ui.Group(title, rows));
    }

    private Control MakeRow(RecoveryEntry entry, bool check)
    {
        var info = entry.Info;
        var box = new CheckBox { IsChecked = check, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
        box.IsCheckedChanged += (_, _) => UpdateButtons();
        _rows.Add((entry, box));
        var thumb = new Image
        {
            Width = ThumbSize,
            Height = ThumbSize,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        RenderOptions.SetBitmapInterpolationMode(thumb, BitmapInterpolationMode.None);
        if (RecoveryStore.ReadThumbnail(entry.FilePath) is { } image)
        {
            var bitmap = ImageUtil.MakeThumbnail(image, ThumbSize);
            _thumbs.Add(bitmap);
            thumb.Source = bitmap;
        }
        var time = info.SavedUtc.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture);
        var text = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = TitleOf(info), FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = TextWidth,
        });
        text.Children.Add(new TextBlock
        {
            Text = info.Width > 0
                ? UiStrings.FormatRecovery_RowInfo(width: info.Width, height: info.Height, frames: info.Frames, time: time) + " · " + AppTrash.FormatSize(entry.Bytes)
                : time + " · " + AppTrash.FormatSize(entry.Bytes),
            Foreground = AppTheme.DimTextBrush,
        });
        if (info.OriginalPath is { } original)
            text.Children.Add(new TextBlock
            {
                Text = UiStrings.FormatRecovery_RowOriginal(path: original), Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = TextWidth,
            });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { box, thumb, text } };
        // 줄 아무 곳이나 누르면 체크를 바꾼다.
        var host = new Border { Child = row, Background = Brushes.Transparent, Padding = new Thickness(2) };
        host.PointerPressed += (_, e) =>
        {
            if (e.Source is Visual v && v.FindAncestorOfType<CheckBox>(includeSelf: true) is not null) return;
            box.IsChecked = !box.On();
        };
        if (info.OriginalPath is not null) ToolTip.SetTip(host, info.OriginalPath);
        return host;
    }

    private void UpdateButtons() => OkButton.IsEnabled = _delete.IsEnabled = _rows.Any(r => r.Box.On());

    /// <summary>체크한 사본을 확인한 뒤 지운다(되돌릴 수 없음). 지우지 못한 것은 알리고 목록에 남는다.</summary>
    private void DeleteChecked()
    {
        var picked = Checked;
        if (picked.Count == 0) return;
        if (Ui.Ask(this, UiStrings.FormatRecovery_DeleteAsk(count: picked.Count), UiStrings.Recovery_Title, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK)
            return;
        var errors = new List<string>();
        foreach (var entry in picked)
        {
            try
            {
                _store.Delete(entry);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{TitleOf(entry.Info)}: {ex.Message}");
            }
        }
        if (errors.Count > 0) Ui.Error(this, string.Join("\n", errors));
        Reload();
    }
}
