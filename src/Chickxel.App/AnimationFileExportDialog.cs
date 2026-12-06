using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

/// <summary>애니메이션 파일 내보내기에서 고른 것: 애니메이션 번호들, 형식, 폴더, 이름(파일 이름 앞부분).</summary>
internal sealed record AnimationFileExportChoice(IReadOnlyList<int> Actions, AnimFileFormat Format, string Folder, string BaseName);

/// <summary>
/// 애니메이션 내보내기 창: 내보낼 애니메이션(체크), 형식(GIF·APNG·프레임마다 PNG·MP4 — MP4는 ffmpeg가 있을 때만), 저장할 곳(폴더·이름)과 만들 파일 이름.
/// 고른 것은 창을 닫은 뒤 <see cref="Choice"/>로 읽는다.
/// </summary>
internal sealed class AnimationFileExportDialog : DialogBase
{
    private readonly AnimScene _scene;
    private readonly List<CheckBox> _actions = [];
    private readonly RadioButton _gif, _apng, _frames, _mp4;
    private readonly TextBox _folder, _name;
    private readonly TextBlock _files;

    public AnimationFileExportDialog(AnimScene scene, string folder, string baseName, bool hasFfmpeg, AnimFileFormat last)
        : base(UiStrings.Anim_FileExportTitle, UiStrings.Anim_FileExportOk)
    {
        _scene = scene;
        OkButton.Width = double.NaN;
        OkButton.MinWidth = 90;

        // ── 애니메이션: 모두 켬(하나뿐이면 그것만 — 끌 수 없음) ──
        var actions = new StackPanel { Spacing = 2 };
        for (int i = 0; i < scene.Actions.Count; i++)
        {
            var a = scene.Actions[i];
            var check = Ui.Check(string.IsNullOrWhiteSpace(a.Name) ? UiStrings.Anim_ActionDefault : a.Name, true);
            check.IsEnabled = scene.Actions.Count > 1;
            check.IsCheckedChanged += (_, _) => Refresh();
            _actions.Add(check);
            actions.Children.Add(check);
        }

        // ── 형식 ──
        RadioButton Radio(string text, bool on) => new() { GroupName = "animFormat", Content = text, IsChecked = on, Foreground = AppTheme.TextBrush };
        _gif = Radio(UiStrings.Anim_FormatGif, last == AnimFileFormat.Gif);
        _apng = Radio(UiStrings.Anim_FormatApng, last == AnimFileFormat.Apng);
        _frames = Radio(UiStrings.Anim_FormatFrames, last == AnimFileFormat.FramePngs);
        _mp4 = Radio(UiStrings.Anim_FormatMp4, hasFfmpeg && last == AnimFileFormat.Mp4);
        _mp4.IsEnabled = hasFfmpeg;
        if (!hasFfmpeg && last == AnimFileFormat.Mp4) _gif.IsChecked = true;
        foreach (var r in new[] { _gif, _apng, _frames, _mp4 }) r.IsCheckedChanged += (_, _) => Refresh();
        var formats = new StackPanel { Spacing = 2, Children = { _gif, _apng, _frames, Ui.Row(_mp4, Ui.InfoBadge(UiStrings.Anim_FormatMp4Info)) } };

        // ── 저장할 곳: 폴더 | 찾아보기, 이름 — 이름 칸 폭을 맞춤 ──
        _folder = Ui.Text(folder, 280);
        _name = Ui.Text(baseName, 180);
        _folder.TextChanged += (_, _) => Refresh();
        _name.TextChanged += (_, _) => Refresh();
        var browse = Ui.Button(UiStrings.Ffmpeg_Prefs_Browse, (_, _) =>
        {
            if (Ui.PickFolder(this, UiStrings.Anim_FileExportFolder, _folder.Text) is { } picked) _folder.Text = picked;
        });
        var place = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), RowSpacing = 4, ColumnSpacing = 6 };
        void Put(Control c, int row, int col)
        {
            Grid.SetRow(c, row);
            Grid.SetColumn(c, col);
            c.VerticalAlignment = VerticalAlignment.Center;
            place.Children.Add(c);
        }
        Put(Ui.Label(UiStrings.Anim_FileExportFolder), 0, 0);
        Put(Ui.Row(_folder, browse), 0, 1);
        Put(Ui.Label(UiStrings.Anim_FileExportName), 1, 0);
        Put(_name, 1, 1);
        _files = new TextBlock { Foreground = AppTheme.DimTextBrush, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 380 };
        Put(_files, 2, 1);

        var left = new StackPanel { Children = { Ui.Group(UiStrings.Anim_FileExportActions, actions), Ui.Group(UiStrings.Anim_FileExportFormat, formats) } };
        Body.Children.Add(left);
        Body.Children.Add(Ui.Group(UiStrings.Anim_FileExportPlace, place));
        Refresh();
    }

    private AnimFileFormat Format => _apng.IsChecked == true ? AnimFileFormat.Apng
        : _frames.IsChecked == true ? AnimFileFormat.FramePngs
        : _mp4.IsChecked == true ? AnimFileFormat.Mp4
        : AnimFileFormat.Gif;

    private IReadOnlyList<int> Picked => [.. _actions.Select((c, i) => (c, i)).Where(t => t.c.IsChecked == true).Select(t => t.i)];

    private string BaseName => string.Concat((_name.Text ?? "").Split(Path.GetInvalidFileNameChars())).Trim();

    /// <summary>만들 파일 이름을 보이고, 고른 애니메이션·폴더·이름이 없으면 내보내기 단추를 끈다.</summary>
    private void Refresh()
    {
        var names = AnimFileExport.OutputNames(_scene, BaseName.Length == 0 ? "?" : BaseName);
        var ext = AnimFileExport.Extension(Format);
        _files.Text = string.Join(", ", Picked.Select(i => names[i] + (ext.Length == 0 ? "/" : ext)));
        OkButton.IsEnabled = Picked.Count > 0 && BaseName.Length > 0 && !string.IsNullOrWhiteSpace(_folder.Text);
    }

    public AnimationFileExportChoice Choice => new(Picked, Format, (_folder.Text ?? "").Trim(), BaseName);
}
