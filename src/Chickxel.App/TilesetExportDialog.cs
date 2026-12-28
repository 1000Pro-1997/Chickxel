using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.App;

/// <summary>
/// 타일셋만 내보내기(맵 없이): 형식(Tiled · Godot · Unity), 타일 시트 여백, 폴더를 고르면 그 폴더에 타일 시트 PNG와 그 형식의 타일셋 파일을 쓴다
/// (<see cref="ProjectExport.ExportTileset"/>). 마지막으로 고른 형식·여백은 앱을 끌 때까지 기억한다.
/// </summary>
public sealed class TilesetExportDialog : DialogBase
{
    private static ExportEngine _lastEngine = ExportEngine.Tiled;
    private static int _lastPadding;
    private static bool _lastExtrude;
    private static string? _lastFolder;

    private static readonly ExportEngine[] Engines = [ExportEngine.Tiled, ExportEngine.Godot, ExportEngine.Unity];

    private readonly Tileset _tileset;
    private readonly RadioButton[] _engines;
    private readonly NumericUpDown _padding;
    private readonly CheckBox _extrude;
    private readonly TextBlock _folderText, _files;
    private string? _folder;

    private TilesetExportDialog(Tileset tileset, string? folder) : base(UiStrings.TilesetExport_Title, UiStrings.TilesetExport_Ok)
    {
        _tileset = tileset;
        _folder = _lastFolder is { } last && Directory.Exists(last) ? last : folder;
        string[] names = [UiStrings.TilesetExport_Tiled, UiStrings.TilesetExport_Godot, UiStrings.TilesetExport_Unity];
        string[] tips = [UiStrings.TilesetExport_TiledTip, UiStrings.TilesetExport_GodotTip, UiStrings.TilesetExport_UnityTip];
        _engines = new RadioButton[Engines.Length];
        for (int i = 0; i < Engines.Length; i++)
        {
            _engines[i] = new RadioButton { Content = names[i], GroupName = "tilesetExportEngine", IsChecked = Engines[i] == _lastEngine, Margin = new Thickness(0, 1) }.Tip(tips[i]);
            _engines[i].IsCheckedChanged += (_, _) => RefreshFiles();
        }
        _padding = Ui.Num(0, TileSheetOptions.MaxPadding, _lastPadding, 54).Presets(0, 1, 2, 4).Unit("px");
        _extrude = Ui.Check(UiStrings.Export_TileExtrude, _lastExtrude).Tip(UiStrings.Export_TileExtrudeTip);
        _padding.ValueChanged += (_, _) => RefreshFiles();
        _folderText = Ui.Label("");
        _folderText.TextTrimming = TextTrimming.CharacterEllipsis;
        _folderText.MaxWidth = 320;
        _folderText.VerticalAlignment = VerticalAlignment.Center;
        _files = Ui.Label("");
        _files.Foreground = AppTheme.DimTextBrush;
        _files.TextWrapping = TextWrapping.Wrap;
        _files.MaxWidth = 420;

        Body.Children.Add(Ui.Group(UiStrings.TilesetExport_Format, Ui.Stack(_engines)));
        Body.Children.Add(Ui.Group(UiStrings.TilesetExport_Sheet,
            Ui.Row(Ui.Label(UiStrings.Export_TilePadding), _padding, _extrude, Ui.InfoBadge(UiStrings.Export_TilePaddingInfo))));
        Body.Children.Add(Ui.Group(UiStrings.TilesetExport_Folder, Ui.Stack(
            Ui.Row(_folderText, Ui.Button(VectorIcon.FolderOpen, UiStrings.TilesetExport_Browse, (_, _) => Browse())),
            _files)));
        OkButton.Click += (_, _) =>
        {
            // 폴더를 고르지 않았으면 닫지 않는다
            if (_folder is null) DialogResult = DialogResult.None;
        };
        RefreshFiles();
    }

    private ExportEngine Engine => Engines[Math.Max(0, Array.FindIndex(_engines, r => r.On()))];

    private void Browse()
    {
        if (Ui.PickFolder(this, UiStrings.TilesetExport_Folder, _folder) is not { } folder) return;
        _folder = folder;
        RefreshFiles();
    }

    private void RefreshFiles()
    {
        _extrude.IsEnabled = _padding.NumValue() > 0;
        _folderText.Text = _folder ?? UiStrings.TilesetExport_NoFolder;
        OkButton.IsEnabled = _folder is not null;
        if (_folder is null)
        {
            _files.Text = "";
            return;
        }
        var engine = Engine;
        var names = ProjectExport.GetTilesetExportPaths(_tileset, engine, _folder).Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName).ToList();
        _files.Text = "→ " + string.Join(", ", names.Take(6)) + (names.Count > 6 ? " " + UiStrings.FormatExport_TilemapMoreFiles(count: names.Count - 6) : "")
            + (engine == ExportEngine.Unity ? " (+ .meta)" : "");
    }

    /// <summary>창을 띄워 타일셋을 내보낸다. 내보낸 파일 수(취소하면 null). 쓰기 오류는 알림 상자로 알린다.</summary>
    public static int? Run(Visual? owner, Tileset tileset, SpriteSettings sprite, string? folder)
    {
        var dlg = new TilesetExportDialog(tileset, folder);
        if (dlg.ShowDialog(owner) != DialogResult.OK || dlg._folder is not { } target) return null;
        _lastEngine = dlg.Engine;
        _lastPadding = (int)dlg._padding.NumValue();
        _lastExtrude = dlg._extrude.On();
        _lastFolder = target;
        try
        {
            var results = ProjectExport.ExportTileset(tileset, _lastEngine, target, new TileSheetOptions { Padding = _lastPadding, Extrude = _lastExtrude }, sprite);
            Ui.Info(owner, UiStrings.FormatTilesetExport_Done(count: results.Count, folder: target));
            return results.Count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Ui.Error(owner, UiStrings.FormatExport_WriteFailed(message: ex.Message), UiStrings.Export_Failed);
            return null;
        }
    }
}

public sealed partial class TilesetSettingsWindow
{
    /// <summary>이 타일셋만 Tiled·Godot·Unity 타일셋 파일로 내보낸다(폴더 처음 값 = 타일셋 파일 폴더, 없으면 프로젝트 폴더).</summary>
    private void ExportTileset()
    {
        if (_ctx.Project is not { } p || Ts is not { } ts) return;
        var dir = ts.SourcePath is { } sp ? Path.GetDirectoryName(sp) : p.Path is { } pp ? Path.GetDirectoryName(pp) : null;
        TilesetExportDialog.Run(this, ts, p.Sprite, dir);
    }
}
