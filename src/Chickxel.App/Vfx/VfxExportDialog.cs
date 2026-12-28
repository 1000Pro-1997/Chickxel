using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>
/// VFX 내보내기 창: 대상(Unity 프리팹 · Godot 4 씬 · 스프라이트 시트), 폴더(대상마다 VFX별로 기억 — 처음에는 가장 최근 Unity·Godot 프로젝트 안, 없으면 문서/Chickxel/VFX,
/// Unity는 Unity Hub 프로젝트, Godot은 최근 프로젝트에서 고를 수 있음), 파일 이름, 픽셀 버전(Unity·Godot에 프레임마다 그린 스프라이트도 함께 — <see cref="VfxPixelExport"/>,
/// 기본 켬)과 굽는 초당 프레임, 만들 파일 목록(있는 파일은 덮어씀 표시), 대상에서 달라지는 점 안내(<see cref="VfxExportNote"/>)와 내보낸 뒤 폴더 열기.
/// Enter로 내보내지 않는다(단추로만).
/// </summary>
internal sealed class VfxExportDialog : DialogBase
{
    private const string Unity = "Unity", Godot = "Godot", Sheet = "Sheet";
    private readonly VfxEffect _fx;
    private readonly VfxExportSetting _setting;
    private readonly AppSettings _settings;
    private readonly RadioButton _unity, _godot, _sheet;
    private readonly TextBox _folder = new() { Width = 360, Margin = new Thickness(3) };
    private readonly TextBox _name = new() { Width = 200, Margin = new Thickness(3) };
    private readonly NumericUpDown _fps;
    private readonly CheckBox _open, _pixel;
    private readonly Button _unityProject, _godotProject;
    private readonly Control _pixelRow, _fpsRow;
    private IReadOnlyList<EngineProject>? _projects;
    private readonly TextBlock _files = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 520, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize };
    private readonly TextBlock _warning = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 520, Foreground = AppTheme.WarningBrush, IsVisible = false };
    private readonly TextBlock _notes = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 520 };
    private readonly Control _notesBox;
    private bool _loading;
    private string _target = Unity;

    public VfxExportDialog(VfxEffect fx, string assetId, AppSettings settings) : base(UiStrings.Vfx_ExportTitle, UiStrings.Vfx_ExportButton)
    {
        _fx = fx;
        _settings = settings;
        if (!settings.VfxExports.TryGetValue(assetId, out var setting)) settings.VfxExports[assetId] = setting = new VfxExportSetting();
        _setting = setting;
        this.HelpAt("vfx", anchor: "Export");

        _unity = new RadioButton { GroupName = "vfxTarget", Content = UiStrings.Vfx_TargetUnity, Margin = new Thickness(3) };
        _godot = new RadioButton { GroupName = "vfxTarget", Content = UiStrings.Vfx_TargetGodot, Margin = new Thickness(3) };
        _sheet = new RadioButton { GroupName = "vfxTarget", Content = UiStrings.Vfx_TargetSheet, Margin = new Thickness(3) };
        var targets = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                Ui.Row(_unity, Ui.InfoBadge(UiStrings.Vfx_TargetUnityInfo)),
                Ui.Row(_godot, Ui.InfoBadge(UiStrings.Vfx_TargetGodotInfo)),
                Ui.Row(_sheet, Ui.InfoBadge(UiStrings.Vfx_TargetSheetInfo)),
            },
        };
        // 고른 단추에서 대상을 정한다 — 새 단추가 켜졌다고 알릴 때는 앞 단추가 아직 켜져 있어 IsChecked로 읽으면 앞 대상이 됨
        foreach (var (r, t) in new[] { (_unity, Unity), (_godot, Godot), (_sheet, Sheet) })
            r.IsCheckedChanged += (_, _) =>
            {
                if (r.IsChecked != true) return;
                _target = t;
                TargetChanged();
            };

        var browse = Ui.IconButton(VectorIcon.FolderOpen, UiStrings.Vfx_ExportBrowse, (_, _) => Browse());
        _unityProject = Ui.Button(VectorIcon.Package, UiStrings.Vfx_UnityProject, (_, _) => PickUnityProject()).Tip(UiStrings.Vfx_UnityProjectTip);
        _godotProject = Ui.Button(VectorIcon.ChevronDown, UiStrings.Vfx_GodotProject, iconAfter: true).Tip(UiStrings.Vfx_GodotProjectTip);
        _godotProject.Click += (_, _) => ShowGodotProjects();
        _folder.TextChanged += (_, _) => { if (!_loading) FolderChanged(); };
        _name.TextChanged += (_, _) =>
        {
            if (_loading) return;
            _setting.BaseName = _name.Text?.Trim();
            UpdateFiles();
        };
        _fps = VfxFields.Num(1, 60, setting.SheetFps, 0, 1, v =>
        {
            _setting.SheetFps = v;
            UpdateFiles();
        }, 60, UiStrings.Vfx_UnitFps).Presets(8, 10, 12, 15, 24, 30, 60);
        _pixel = Ui.Check(UiStrings.Vfx_ExportPixel, setting.PixelVersion);
        _pixel.IsCheckedChanged += (_, _) =>
        {
            _setting.PixelVersion = _pixel.IsChecked == true;
            UpdateTargetParts();
        };
        _open = Ui.Check(UiStrings.Vfx_ExportOpenFolder, setting.OpenFolder);
        _open.IsCheckedChanged += (_, _) => _setting.OpenFolder = _open.IsChecked == true;

        var location = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) } };
        void Row(string label, Control content)
        {
            int row = location.RowDefinitions.Count;
            location.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var l = Ui.Label(label);
            l.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetRow(l, row);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            content.HorizontalAlignment = HorizontalAlignment.Left;
            location.Children.Add(l);
            location.Children.Add(content);
        }
        Row(UiStrings.Vfx_ExportFolder, Ui.Row(_folder, browse));
        Row("", Ui.Row(_unityProject, _godotProject));
        Row(UiStrings.Vfx_ExportName, _name);
        _pixelRow = Ui.Row(_pixel, Ui.InfoBadge(UiStrings.Vfx_ExportPixelInfo));
        _fpsRow = Ui.Row(Ui.Label(UiStrings.Vfx_ExportFps), VfxFields.WithUnit(_fps), Ui.InfoBadge(UiStrings.Vfx_ExportFpsInfo));

        Body.Children.Add(Ui.Group(UiStrings.Vfx_ExportTarget, targets));
        Body.Children.Add(Ui.Group(UiStrings.Vfx_ExportLocation, location));
        Body.Children.Add(Ui.Group(UiStrings.Vfx_ExportPixelTitle, Ui.Stack(_pixelRow, _fpsRow)));
        Body.Children.Add(Ui.Group(UiStrings.Vfx_ExportFiles, Ui.Stack(_files, _warning)));
        _notesBox = Ui.Group(UiStrings.Vfx_ExportNotes, _notes);
        Body.Children.Add(_notesBox);
        Body.Children.Add(_open);
        Body.MinWidth = 560;

        _loading = true;
        (setting.Target switch { Godot => _godot, Sheet => _sheet, _ => _unity }).IsChecked = true;
        _name.Text = setting.BaseName is { Length: > 0 } n ? n : SafeName(fx.Name);
        _loading = false;
        TargetChanged();
        OkButton.Click += (_, _) =>
        {
            if (!Run()) DialogResult = DialogResult.None;
        };
    }

    private string Target => _target;

    private string Folder => _folder.Text?.Trim() ?? "";

    private string BaseName => SafeName(_name.Text ?? "");

    /// <summary>파일 이름으로 쓸 수 있게(못 쓰는 글자 → _, 비면 vfx).</summary>
    private static string SafeName(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var s = new string(name.Trim().Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim('.', ' ');
        return s.Length == 0 ? "vfx" : s;
    }

    private void TargetChanged()
    {
        if (_loading) return;
        _setting.Target = Target;
        _loading = true;
        var remembered = Target switch { Godot => _setting.GodotFolder, Sheet => _setting.SheetFolder, _ => _setting.UnityFolder };
        _folder.Text = string.IsNullOrWhiteSpace(remembered) ? DefaultFolder() : remembered;
        _loading = false;
        _unityProject.IsVisible = Target == Unity;
        _godotProject.IsVisible = Target == Godot;
        UpdateTargetParts();
    }

    /// <summary>픽셀 버전을 쓰는지: 시트는 그 자체가 픽셀 버전, Unity·Godot은 체크를 켰을 때.</summary>
    private bool WritesPixel => Target != Sheet && _pixel.IsChecked == true;

    /// <summary>대상·픽셀 버전 체크에 따라 바뀌는 것: 체크 줄(시트면 숨김), 초당 프레임 줄(구울 때만), 달라지는 점, 파일 목록.</summary>
    private void UpdateTargetParts()
    {
        _pixelRow.IsVisible = Target != Sheet;
        _fpsRow.IsVisible = Target == Sheet || WritesPixel;
        UpdateNotes();
        UpdateFiles();
    }

    /// <summary>
    /// 기억한 폴더가 없을 때(처음 내보낼 때) 쓸 폴더: Unity = 가장 최근에 연 Unity 프로젝트의 <c>Assets/VFX</c>, Godot = 가장 최근 Godot 프로젝트의 <c>vfx</c>,
    /// 프로젝트가 없거나 시트면 <c>문서/Chickxel/VFX</c>. 폴더는 내보낼 때 만든다.
    /// </summary>
    private string DefaultFolder()
    {
        GameEngine? engine = Target switch { Unity => GameEngine.Unity, Godot => GameEngine.Godot, _ => null };
        if (engine is { } e && Projects().Where(p => p.Engine == e && p.Exists).MaxBy(p => p.LastModified ?? DateTimeOffset.MinValue) is { } recent)
            return e == GameEngine.Unity ? Path.Combine(recent.Root, "Assets", "VFX") : Path.Combine(recent.Root, "vfx");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Chickxel", "VFX");
    }

    private IReadOnlyList<EngineProject> Projects() => _projects ??= EngineProjects.Load();

    /// <summary>대상에서 미리보기와 달라지는 점(방출기 이름과 함께 — 없으면 상자를 숨김). 픽셀 버전도 쓰면 시트 굽기의 달라지는 점도.</summary>
    private void UpdateNotes()
    {
        var lines = new List<string>();
        if (Target != Sheet)
        {
            foreach (var n in Target == Godot ? VfxGodotExport.Notes(_fx) : VfxUnityExport.Notes(_fx))
                if (UiStrings.GetResourceString("Vfx_ExportNote_" + n.Kind) is { } text)
                    lines.Add(text.Replace("{emitter}", n.Emitter, StringComparison.Ordinal));
        }
        if (Target == Sheet || WritesPixel)
        {
            // 굽기는 제자리에서 해 대상 그림도 움직임도 없다
            foreach (var e in _fx.Emitters.Where(e => e.Enabled))
            {
                if (e.Kind == VfxEmitterKind.Particles && e.Texture == VfxBuiltinTextures.Actor) lines.Add(UiStrings.FormatVfx_ExportNote_SheetActor(emitter: e.Name));
                else if (e.Kind == VfxEmitterKind.Ribbon || e.RateOverDistance > 0) lines.Add(UiStrings.FormatVfx_ExportNote_SheetStill(emitter: e.Name));
            }
        }
        _notes.Text = string.Join("\n", lines.Distinct());
        _notesBox.IsVisible = lines.Count > 0;
    }

    private void FolderChanged()
    {
        Remember(Folder);
        UpdateFiles();
    }

    private void Remember(string folder)
    {
        switch (Target)
        {
            case Godot: _setting.GodotFolder = folder; break;
            case Sheet: _setting.SheetFolder = folder; break;
            default: _setting.UnityFolder = folder; break;
        }
    }

    private void SetFolder(string folder)
    {
        _folder.Text = folder;
        FolderChanged();
    }

    private void Browse()
    {
        string? start = Folder.Length > 0 && Directory.Exists(Folder) ? Folder : null;
        if (Ui.PickFolder(this, UiStrings.Vfx_ExportBrowse, start) is { } picked) SetFolder(picked);
    }

    /// <summary>Unity Hub 프로젝트를 고르면 그 Assets 폴더(고른 폴더 안에 VFX 폴더가 있으면 그 안).</summary>
    private void PickUnityProject()
    {
        var dlg = new UnityHubDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedFolder is not { } folder) return;
        string vfx = Path.Combine(folder, "VFX");
        SetFolder(Directory.Exists(vfx) ? vfx : folder);
    }

    /// <summary>Godot 프로젝트 관리자의 최근 프로젝트 메뉴(고르면 그 루트).</summary>
    private void ShowGodotProjects()
    {
        var projects = Projects().Where(p => p.Engine == GameEngine.Godot && p.Exists).ToList();
        var items = new List<object>();
        foreach (var p in projects)
        {
            var item = new MenuItem { Header = p.Title + "  —  " + p.Root };
            item.Click += (_, _) => SetFolder(p.Root);
            items.Add(item);
        }
        if (items.Count == 0) items.Add(new MenuItem { Header = UiStrings.Vfx_GodotNoProjects, IsEnabled = false });
        PopupMenus.Show(_godotProject, items, PlacementMode.BottomEdgeAlignedLeft);
    }

    /// <summary>만들 파일 목록(픽셀 버전 포함)과 경고(폴더 없음 · Unity 프로젝트의 Assets 밖 · Godot 프로젝트 밖).</summary>
    private void UpdateFiles()
    {
        string folder = Folder;
        _warning.IsVisible = false;
        if (folder.Length == 0)
        {
            _files.Text = "";
            ShowWarning(UiStrings.Vfx_ExportNoFolder);
            OkButton.IsEnabled = false;
            return;
        }
        OkButton.IsEnabled = true;
        IReadOnlyList<string> paths;
        try
        {
            paths = OutputPaths(folder, BaseName);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or InvalidOperationException)
        {
            _files.Text = "";
            ShowWarning(ex.Message);
            OkButton.IsEnabled = false;
            return;
        }
        _files.Text = string.Join("\n", paths.Select(p => Path.GetRelativePath(folder, p) + (File.Exists(p) ? "  " + UiStrings.Vfx_ExportOverwrite : "")));
        string? warning = Target switch
        {
            Unity when !InsideUnityAssets(folder) => UiStrings.Vfx_ExportNotUnity,
            Godot when FindUp(folder, "project.godot") is null => UiStrings.Vfx_ExportNotGodot,
            _ => null,
        };
        if (warning is not null) ShowWarning(warning);
    }

    private void ShowWarning(string text)
    {
        _warning.Text = text;
        _warning.IsVisible = true;
    }

    /// <summary>쓸 파일(<c>.meta</c> 빼고): 대상의 파일, 픽셀 버전도 쓰면 그 파일들. 파티클 파일과 이름이 겹치면 <see cref="InvalidOperationException"/>.</summary>
    private IReadOnlyList<string> OutputPaths(string folder, string name)
    {
        IReadOnlyList<string> paths = Target switch
        {
            Unity => VfxUnityExport.OutputPaths(_fx, folder, name),
            Godot => VfxGodotExport.OutputPaths(_fx, folder, name),
            _ => [Path.Combine(folder, name + ".png"), Path.Combine(folder, name + ".json")],
        };
        if (!WritesPixel) return paths;
        var pixel = VfxPixelExport.OutputPaths(_fx, PixelEngine, folder, name);
        VfxPixelExport.ThrowIfClash(pixel, paths);
        return [.. paths, .. pixel];
    }

    private ExportEngine PixelEngine => Target == Godot ? ExportEngine.Godot : ExportEngine.Unity;

    private VfxBakeOptions BakeOptions() => new() { Fps = _setting.SheetFps };

    /// <summary>Unity 프로젝트의 Assets 폴더(또는 그 안)인지: 위로 올라가며 이름이 Assets이고 옆에 ProjectSettings가 있는 폴더.</summary>
    private static bool InsideUnityAssets(string folder)
    {
        try
        {
            for (var d = new DirectoryInfo(folder); d is not null; d = d.Parent)
                if (string.Equals(d.Name, "Assets", StringComparison.OrdinalIgnoreCase) && d.Parent is { } root && Directory.Exists(Path.Combine(root.FullName, "ProjectSettings")))
                    return true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or System.Security.SecurityException) { }
        return false;
    }

    private static string? FindUp(string folder, string file)
    {
        try
        {
            for (var d = new DirectoryInfo(folder); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, file))) return d.FullName;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or System.Security.SecurityException) { }
        return null;
    }

    /// <summary>내보낸다. 실패하면 알리고 false(창은 열린 채).</summary>
    private bool Run()
    {
        string folder = Folder, name = BaseName;
        if (folder.Length == 0) return false;
        IReadOnlyList<string> written;
        try
        {
            OutputPaths(folder, name); // 이름 겹침을 쓰기 전에
            Directory.CreateDirectory(folder);
            written = Target switch
            {
                Unity => VfxUnityExport.Write(_fx, folder, name),
                Godot => VfxGodotExport.Write(_fx, folder, name),
                _ => VfxSheetBake.Export(_fx, folder, name, BakeOptions()),
            };
            if (WritesPixel) written = [.. written, .. VfxPixelExport.Write(_fx, PixelEngine, folder, name, BakeOptions())];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or NotSupportedException or InvalidOperationException)
        {
            Ui.Error(this, UiStrings.FormatVfx_ExportError(reason: ex.Message));
            return false;
        }
        Remember(folder);
        _settings.Save();
        if (_setting.OpenFolder) Platform.OpenFolder(folder);
        else Ui.Info(this, UiStrings.FormatVfx_ExportDone(count: written.Count, folder: folder), UiStrings.Vfx_ExportTitle);
        return true;
    }
}
