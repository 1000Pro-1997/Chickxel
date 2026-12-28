using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.App;

// 내보내기 창의 타일맵 내보내기 설정(엔진 고르기 아래): Unity·Godot는 "타일맵도 내보내기" 체크, Tiled는 늘. 타일 시트 여백과 만들어질 파일 이름.
public sealed partial class SheetExportPages
{
    /// <summary>파일 이름 미리보기에 보이는 수(넘으면 "외 N개").</summary>
    private const int TileFilesShown = 4;

    /// <summary>
    /// 엔진 하나의 타일맵 묶음 상자. 타일맵 레이어가 없는 문서에서는 꺼져 있고(안내 글), 켜져 있으면 타일 시트 여백 설정과 결과 파일 이름이 보인다.
    /// </summary>
    private Control TileOptions(ExportEngine engine)
    {
        bool tiled = engine == ExportEngine.Tiled;
        var toggle = Toggle(UiStrings.Export_Tilemap, p => X(p).ExportTilemap, (p, v) => X(p).ExportTilemap = v, UiStrings.Export_Tilemap)
            .Tip(engine == ExportEngine.Unity ? UiStrings.Export_TilemapUnityTip : UiStrings.Export_TilemapGodotTip);
        toggle.IsVisible = !tiled;
        var none = Note(UiStrings.Export_TilemapNone);
        var padding = IntNum(UiStrings.Export_TilePadding, 0, TileSheetOptions.MaxPadding, 54, p => X(p).TilePadding, (p, v) => X(p).TilePadding = v)
            .Presets(0, 1, 2, 4).Unit("px");
        var extrude = Toggle(UiStrings.Export_TileExtrude, p => X(p).TileExtrude, (p, v) => X(p).TileExtrude = v, UiStrings.Export_TileExtrude)
            .Tip(UiStrings.Export_TileExtrudeTip);
        extrude.Margin = new Thickness(8, 0, 0, 0);
        var paddingLabel = Ui.Label(UiStrings.Export_TilePadding);
        paddingLabel.Margin = new Thickness(0, 0, 6, 0);
        var sheetLine = Line(paddingLabel, padding, extrude, Ui.InfoBadge(UiStrings.Export_TilePaddingInfo));
        var files = Note("");
        var note = Note(engine switch
        {
            ExportEngine.Unity => UiStrings.Export_TilemapUnityNote,
            ExportEngine.Godot => UiStrings.Export_TilemapGodotNote,
            _ => UiStrings.Export_TilemapTiledNote,
        });
        note.MaxWidth = 420;
        note.HorizontalAlignment = HorizontalAlignment.Left;
        var settings = Ui.Stack(sheetLine, files, note);
        var box = Ui.Group(UiStrings.Export_TilemapGroup, Ui.Stack(toggle, none, settings));
        box.Margin = new Thickness(0, 4, 0, 2);
        _refresh.Add(p =>
        {
            bool has = TileExportScene.Has(p);
            none.IsVisible = !has;
            SetEnabled(toggle, has);
            bool on = has && (tiled || X(p).ExportTilemap);
            settings.IsVisible = on;
            SetEnabled(extrude, X(p).TilePadding > 0);
            if (!on || p.Path is null || X(p).Engine != engine)
            {
                files.Text = "";
                files.IsVisible = false;
                return;
            }
            var paths = ProjectExport.GetTilePaths(p, p.Path).Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName).ToList();
            files.IsVisible = paths.Count > 0;
            files.Text = "→ " + string.Join(", ", paths.Take(TileFilesShown))
                + (paths.Count > TileFilesShown ? " " + UiStrings.FormatExport_TilemapMoreFiles(count: paths.Count - TileFilesShown) : "")
                + (engine == ExportEngine.Unity ? " (+ .meta)" : "");
        });
        return box;
    }
}
