using System.Globalization;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Slicing;

namespace Chickxel.App.Ai;

/// <summary>
/// 그림 파일을 레이어의 스킨으로 넣는 도구(<c>import_image_as_skin</c>): 낱장 그림은 프레임 하나로, 스프라이트 시트는 칸으로 잘라(나누기 창의 '자동 찾기'와 같은 짐작,
/// 또는 칸 크기·칸 수·덩어리) 프레임 차례로, 움직이는 그림(GIF 등)은 그 프레임대로. 여러 파일(물고기 종류, 도구 아이콘)을 한 문서의 한 레이어 스킨들로 모을 때 쓴다.
/// 칸이 캔버스보다 크면 캔버스를 키우고(가운데 기준), 프레임이 모자라면 늘린다. 한 호출 = 실행취소 한 단계.
/// </summary>
public sealed partial class PixelTools
{
    private const string ImportSkinTool = "import_image_as_skin";
    /// <summary>한 파일에서 넣을 프레임 수 상한.</summary>
    private const int MaxImportFrames = 512;

    private static IEnumerable<JsonObject> ImportSkinToolDefinitions()
    {
        yield return Tool(ImportSkinTool,
            "Put a picture file into a layer of the open document as one skin (a layer's skins share its frames; switch them with set_skin). Use it to gather many separate files " +
            "into one document, e.g. one skin per fish species or per tool icon: new_project (any size; the canvas grows to fit), then call this once per file on the same layer. " +
            "A single picture becomes frame `start_frame`; a sprite sheet is cut into cells that go into frames start_frame, start_frame+1, ... in reading order; an animated file (GIF, WebP, APNG) keeps its frames. " +
            "split: auto (default) = cut into a grid only when the picture clearly is a grid sheet with at least 3 filled cells (same detection as the Split window's Auto detect), otherwise keep it whole; " +
            "none = keep the picture whole; grid = cells of cell_width x cell_height (with offset and spacing); count = columns x rows; blobs = one cell per separate shape. " +
            "Cells smaller than the canvas are placed by `align`. Missing frames are added; a canvas smaller than the cells is enlarged around its center. " +
            "If the layer is still empty with its only skin, that skin is renamed and used. One undo step. Check the result with get_image (and set_skin to see other skins).",
            new JsonObject
            {
                ["path"] = Str("Picture file: a path from list_folder_images, a path relative to the current folder, or a full path."),
                ["layer"] = Int("Layer index (normal or part layer; default: current).", 0),
                ["skin"] = Str("Skin name (default: the file name without extension)."),
                ["replace"] = Bool("If the layer already has a skin with this name, replace its pictures from start_frame on (otherwise that is an error)."),
                ["split"] = Enum("How to cut the picture into frames (default auto).", "auto", "none", "grid", "count", "blobs"),
                ["cell_width"] = Int("Cell width (split grid).", 1, PixelImage.MaxSize),
                ["cell_height"] = Int("Cell height (split grid).", 1, PixelImage.MaxSize),
                ["offset_x"] = Int("Left margin before the first cell (split grid).", 0),
                ["offset_y"] = Int("Top margin before the first cell (split grid).", 0),
                ["spacing_x"] = Int("Gap between cells (split grid).", 0),
                ["spacing_y"] = Int("Gap between rows (split grid).", 0),
                ["columns"] = Int("Columns (split count).", 1),
                ["rows"] = Int("Rows (split count).", 1),
                ["skip_empty"] = Bool("Leave out fully transparent cells (default true)."),
                ["align"] = Enum("Where a cell smaller than the canvas goes (default center; bottom = bottom center, good for characters standing on the ground).", "center", "bottom", "top_left"),
                ["start_frame"] = Int("First frame to fill (default 0).", 0),
                ["fill"] = Enum("Frames after the last cell up to the document's last frame: empty (default), repeat_last (hold the last cell) or loop (play the cells again).", "empty", "repeat_last", "loop"),
            },
            "path");
    }

    /// <summary>파일 경로: 맨 위 폴더 기준(list_folder_images), 지금 폴더 기준, 전체 경로 차례로 있는 것.</summary>
    private string ResolvePicturePath(string text)
    {
        if (Path.IsPathRooted(text)) return text;
        foreach (var folder in new[] { _host.RootFolder, _host.CurrentFolder })
        {
            if (folder is null) continue;
            var candidate = Path.GetFullPath(Path.Combine(folder, text));
            if (File.Exists(candidate)) return candidate;
        }
        return Path.GetFullPath(text);
    }

    private JsonObject ImportImageAsSkin(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var path = ResolvePicturePath(ReqString(a, "path").Trim());
        if (!File.Exists(path)) throw new ToolError(UiStrings.FormatAi_Animation_NoFile(path: path));
        int index = LayerIndex(a);
        var layer = p.Layers[index];
        if (layer.IsTilemap) throw new ToolError(string.Format(CultureInfo.CurrentCulture, UiStrings.S_PixelTools_SkinGroup_D5D19F5AF0, index, layer.Name));
        if (layer.IsModel) throw new ToolError(UiStrings.FormatAi_Skin_ModelLayer(index: index, name: layer.Name));
        AiEditorCommands.RequireUnlocked(p, index);
        var skinName = (OptString(a, "skin") ?? Path.GetFileNameWithoutExtension(path)).Trim();
        if (skinName.Length == 0) skinName = Path.GetFileNameWithoutExtension(path);
        bool replace = OptBool(a, "replace") == true, skipEmpty = OptBool(a, "skip_empty") ?? true;
        var split = OptEnum(a, "split", "auto", "none", "grid", "count", "blobs") ?? "auto";
        var align = OptEnum(a, "align", "center", "bottom", "top_left") ?? "center";
        var fill = OptEnum(a, "fill", "empty", "repeat_last", "loop") ?? "empty";
        int start = OptInt(a, "start_frame", 0, MaxImportFrames) ?? 0;

        // 그림 읽기(움직이는 그림은 그 프레임 — 그때는 자르지 않음)
        IReadOnlyList<PixelImage> source;
        try
        {
            source = SpriteProject.IsProjectFile(path)
                ? [ProjectIO.Load(path, App.PathCipher).Flatten(0)]
                : ImageUtil.DecodeFrames(path, MaxImportFrames)?.Images ?? throw new InvalidDataException(Path.GetFileName(path));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException
                                      or InvalidOperationException or FormatException or System.Text.Json.JsonException)
        {
            throw new ToolError(UiStrings.FormatAi_Animation_CantRead(path: path) + " " + e.Message);
        }
        if (source.Count == 0) throw new ToolError(UiStrings.Ai_Skin_NoCells);
        string used = split;
        List<PixelImage> cells;
        if (source.Count > 1)
        {
            cells = [.. source];
            used = "frames";
        }
        else
        {
            var image = source[0];
            List<Rectangle>? rects = split switch
            {
                "grid" => GridSlicer.Slice(image, new GridSettings
                {
                    CellW = ReqInt(a, "cell_width", 1, PixelImage.MaxSize), CellH = ReqInt(a, "cell_height", 1, PixelImage.MaxSize),
                    OffsetX = OptInt(a, "offset_x", 0, PixelImage.MaxSize) ?? 0, OffsetY = OptInt(a, "offset_y", 0, PixelImage.MaxSize) ?? 0,
                    PadX = OptInt(a, "spacing_x", 0, PixelImage.MaxSize) ?? 0, PadY = OptInt(a, "spacing_y", 0, PixelImage.MaxSize) ?? 0,
                }, skipEmpty),
                "count" => CountSlicer.Slice(image, ReqInt(a, "columns", 1, image.Width), ReqInt(a, "rows", 1, image.Height), skipEmpty),
                "blobs" => SliceOrder.Sort(AutoSlicer.Slice(image, 2)),
                // 자동은 칸이 셋 이상인 격자만(떨어진 조각이 둘인 낱장 그림 — 아이템과 그림자 — 을 둘로 자르지 않게)
                "auto" when SheetDetector.Guess(image) is { Grid: { } grid } && GridSlicer.Slice(image, grid, true) is { Count: >= 3 } => GridSlicer.Slice(image, grid, skipEmpty),
                _ => null,
            };
            if (split == "auto") used = rects is null ? "none" : "grid";
            cells = rects is null ? [image] : [.. rects.Select(r => image.Crop(r))];
        }
        if (cells.Count == 0) throw new ToolError(UiStrings.Ai_Skin_NoCells);
        if (start + cells.Count > MaxImportFrames) throw new ToolError(UiStrings.FormatAi_Animation_TooManyKeys(count: MaxImportFrames));
        int cellW = cells.Max(c => c.Width), cellH = cells.Max(c => c.Height);

        // 넣을 크기: 일반 레이어는 캔버스(작으면 키움), 자리 있는 레이어는 그 크기(작으면 오류)
        bool part = layer.IsPart;
        if (part && (cellW > layer.PartSize.Width || cellH > layer.PartSize.Height))
            throw new ToolError(UiStrings.FormatAi_Skin_PartTooSmall(width: cellW, height: cellH, partWidth: layer.PartSize.Width, partHeight: layer.PartSize.Height));
        int canvasW = Math.Max(p.Width, cellW), canvasH = Math.Max(p.Height, cellH);
        bool grow = !part && (canvasW != p.Width || canvasH != p.Height);
        if (grow && p.Layers.Where((_, i) => p.IsLayerLocked(i)).ToList() is { Count: > 0 } locked)
            throw new ToolError(UiStrings.FormatAi_Locked_ResizeCanvas(layers: AiEditorCommands.LayerList(p, locked)));

        // 스킨: 같은 이름이면(replace일 때만) 그것, 아직 빈 레이어의 하나뿐인 스킨이면 이름을 바꿔 그것, 아니면 새 스킨
        var existing = layer.Skins.FirstOrDefault(s => s.Name == skinName);
        if (existing is not null && !replace) throw new ToolError(UiStrings.FormatAi_Skin_Exists(name: skinName, layer: layer.Name));
        bool reuseOnly = existing is null && layer.Skins.Count == 1 && Enumerable.Range(0, p.Frames.Count).All(f => p.IsCelEmpty(index, f));
        if (existing is not null) p.SetActiveSkin(layer, existing);
        else if (reuseOnly && layer.ActiveSkin is { } only) p.SetActiveSkin(layer, only);

        int total = Math.Max(p.Frames.Count, start + cells.Count);
        p.Edit(AiEditorCommands.Label(tool), ProjectChange.Canvas | ProjectChange.Frames | ProjectChange.Layers | ProjectChange.Pixels | ProjectChange.Settings, () =>
        {
            if (grow) p.ResizeCanvas(canvasW, canvasH, Chickxel.Core.Model.Anchor.Center);
            while (p.Frames.Count < total) p.AddFrame();
            if (existing is null)
            {
                if (reuseOnly) p.RenameSkin(layer, layer.ActiveSkin!, skinName);
                else p.AddSkin(layer, skinName);
            }
            var size = p.CelSize(layer);
            int li = p.IndexOf(layer);
            for (int f = start; f < p.Frames.Count; f++)
            {
                int i = f - start;
                PixelImage? cell = i < cells.Count ? cells[i] : fill switch
                {
                    "repeat_last" => cells[^1],
                    "loop" => cells[i % cells.Count],
                    _ => null,
                };
                if (cell is null)
                {
                    // 바꿔 넣는 스킨의 남은 칸은 비운다(새 스킨은 이미 비어 있음)
                    if (existing is not null && !p.IsCelEmpty(li, f)) p.PlaceCel(li, f, null);
                    continue;
                }
                p.PlaceCel(li, f, Placed(cell, size, align));
            }
        });
        Ctx.SetCurrentLayer(p.IndexOf(layer));
        Ctx.SetCurrentFrame(start);
        var skin = layer.ActiveSkin!.Name;
        return TextResult(string.Format(CultureInfo.InvariantCulture,
            "{0}: layer {1} \"{2}\" skin \"{3}\" ← {4} ({5} frame(s) from frame {6}, split {7}, cells up to {8}x{9}{10}); canvas {11}x{12}, {13} frames. Skins: {14}. Check with get_image.",
            tool, p.IndexOf(layer), layer.Name, skin, Path.GetFileName(path), cells.Count, start, used, cellW, cellH,
            grow ? ", canvas enlarged" : "", p.Width, p.Height, p.Frames.Count, SkinNames(layer)));
    }

    /// <summary>칸 그림을 <paramref name="size"/> 크기 그림의 <paramref name="align"/> 자리에 놓은 새 그림.</summary>
    private static PixelImage Placed(PixelImage cell, Size size, string align)
    {
        if (cell.Width == size.Width && cell.Height == size.Height) return cell.Clone();
        int x = align == "top_left" ? 0 : (size.Width - cell.Width) / 2;
        int y = align switch
        {
            "top_left" => 0,
            "bottom" => size.Height - cell.Height,
            _ => (size.Height - cell.Height) / 2,
        };
        var image = new PixelImage(size.Width, size.Height);
        image.Blit(cell, x, y);
        return image;
    }
}
