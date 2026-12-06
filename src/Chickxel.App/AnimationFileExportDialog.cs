using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;

namespace Chickxel.App;

/// <summary>애니메이션 내보내기에서 고른 것: 애니메이션 번호들, 그림 형식(게임 엔진이면 무시), 게임 엔진(그림 파일이면 null), 폴더, 이름(파일 이름 앞부분).</summary>
internal sealed record AnimationFileExportChoice(IReadOnlyList<int> Actions, AnimFileFormat Format, AnimEngine? Engine, string Folder, string BaseName);

/// <summary>
/// 애니메이션 내보내기 창(Ctrl+E): 내보낼 애니메이션(체크), 형식(GIF·APNG·프레임마다 PNG·MP4 — MP4는 ffmpeg가 있을 때만 · Unity·Godot — 엔진은 모든 애니메이션을 한 번에),
/// 저장할 곳(폴더·이름)과 만들 파일 이름.
/// 고른 것은 창을 닫은 뒤 <see cref="Choice"/>로 읽는다.
/// </summary>
internal sealed class AnimationFileExportDialog : DialogBase
{
    private readonly AnimScene _scene;
    private readonly List<CheckBox> _actions = [];
    private readonly RadioButton _gif, _apng, _frames, _mp4, _unity, _godot;
    private readonly TextBox _folder, _name;
    private readonly TextBlock _files;

    public AnimationFileExportDialog(AnimScene scene, string folder, string baseName, bool hasFfmpeg, AnimFileFormat last, AnimEngine? lastEngine)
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
        bool image = lastEngine is null;
        _gif = Radio(UiStrings.Anim_FormatGif, image && last == AnimFileFormat.Gif);
        _apng = Radio(UiStrings.Anim_FormatApng, image && last == AnimFileFormat.Apng);
        _frames = Radio(UiStrings.Anim_FormatFrames, image && last == AnimFileFormat.FramePngs);
        _mp4 = Radio(UiStrings.Anim_FormatMp4, image && hasFfmpeg && last == AnimFileFormat.Mp4);
        _mp4.IsEnabled = hasFfmpeg;
        if (image && !hasFfmpeg && last == AnimFileFormat.Mp4) _gif.IsChecked = true;
        _unity = Radio(UiStrings.Anim_FormatUnity, lastEngine == AnimEngine.Unity);
        _godot = Radio(UiStrings.Anim_FormatGodot, lastEngine == AnimEngine.Godot);
        foreach (var r in new[] { _gif, _apng, _frames, _mp4, _unity, _godot }) r.IsCheckedChanged += (_, _) => Refresh();
        var formats = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                _gif, _apng, _frames, Ui.Row(_mp4, Ui.InfoBadge(UiStrings.Anim_FormatMp4Info)),
                new Border { Height = 1, Margin = new Thickness(0, 3), Background = AppTheme.BorderBrush },
                Ui.Row(_unity, Ui.InfoBadge(UiStrings.Anim_EngineInfo)), _godot,
            },
        };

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

    private AnimEngine? Engine => _unity.IsChecked == true ? AnimEngine.Unity : _godot.IsChecked == true ? AnimEngine.Godot : null;

    private IReadOnlyList<int> Picked => [.. _actions.Select((c, i) => (c, i)).Where(t => t.c.IsChecked == true).Select(t => t.i)];

    private string BaseName => string.Concat((_name.Text ?? "").Split(Path.GetInvalidFileNameChars())).Trim();

    /// <summary>만들 파일 이름을 보이고, 고른 애니메이션·폴더·이름이 없으면 내보내기 단추를 끈다.</summary>
    private void Refresh()
    {
        var name = BaseName.Length == 0 ? "?" : BaseName;
        // 게임 엔진은 모든 애니메이션을 한 번에(애니메이션마다 클립) — 고르기 칸은 쓰지 않음
        var engine = Engine;
        foreach (var c in _actions) c.IsEnabled = engine is null && _scene.Actions.Count > 1;
        if (engine is { } e)
            _files.Text = string.Join(", ", AnimEngineExport.OutputPaths(_scene, "", name, e).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)));
        else
        {
            var names = AnimFileExport.OutputNames(_scene, name);
            var ext = AnimFileExport.Extension(Format);
            _files.Text = string.Join(", ", Picked.Select(i => names[i] + (ext.Length == 0 ? "/" : ext)));
        }
        OkButton.IsEnabled = (engine is not null || Picked.Count > 0) && BaseName.Length > 0 && !string.IsNullOrWhiteSpace(_folder.Text);
    }

    public AnimationFileExportChoice Choice => new(Picked, Format, Engine, (_folder.Text ?? "").Trim(), BaseName);
}
