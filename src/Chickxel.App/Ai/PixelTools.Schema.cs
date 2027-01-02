using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

// 도구 설명(tools/list): 이름·설명·입력 스키마. 모델이 읽으므로 영어다.
public sealed partial class PixelTools
{
    /// <summary>tools/list용 도구 설명: { name, description, inputSchema }. 부를 때마다 새 배열을 만든다(노드는 부모가 하나뿐).</summary>
    public JsonArray ListTools() => new([
        Tool("get_document",
            "Describe the open document as JSON: file path (null for a never-saved new project), tempTitle (never-saved projects only: temporary title or null, see set_document_title), " +
            "canvas (frame) width/height, frames [{index,durationMs,name}], " +
            "layers [{index,name,kind (normal/part/tilemap; part = positioned layer with its own size and position),parent (index of the parent layer, only for child layers)," +
            "children (indices of the direct children, bottom to top, only when it has any),collapsed (only with children),visible,locked (also true under a locked ancestor; locked layers are never changed),opacity," +
            "partWidth,partHeight,partX,partY (part layers only),model3d (true for a 3D object layer: a part drawn from a 3D model; turn/move it per frame with get_model_layer and set_model_transform, never draw pixels on it),autoLayout (parts whose children are auto-arranged),skins,activeSkin (only when the layer has more than one skin)," +
            "effects (layer effect type ids in stack order, only when the layer has effects; see get_effects)," +
            "links (linked cels: [{frames, color}] — frames that share one drawing, only when the layer has links; see link_cels)," +
            "pivot {x,y} (the layer's own base pivot, 0..1, origin bottom-left; parts: part-local, other layers: canvas; used by its effects and, for parts, the part export), " +
            "pivotPx {x,y} (that pivot in the current frame as canvas pixels, origin top-left), framePivots ([{from,to,x,y}] runs of frames with their own pivot, only when any)}] " +
            "(bottom to top; a layer's descendants are the layers directly below it, and children draw ABOVE their parent's own picture), canvasPivot {pivot (the canvas's own base pivot), framePivots, representative ({layer,name} " +
            "whose pivot is the canvas pivot, or null), effective {x,y,frame,px} (the export pivot of the current frame)}, " +
            "tags, current {frame,layer}, editScope (only when the user limited this turn to the current file: change only this document, never open or create other files), " +
            "primary/secondary color, palette (only when the user limited drawing to palette colors), dirty flag, selection bounds, current folder, " +
            "colorMode (\"rgb\" or \"indexed\") and documentPalette (the palette saved in the document, slot order, only when it has colors). In indexed color mode every pixel you draw is " +
            "stored as the nearest documentPalette color (alpha below 128 becomes transparent, otherwise opaque), so pick colors from documentPalette. " +
            "Call this first. Works without an open project.",
            new JsonObject()),
        Tool("get_image",
            "Render a frame as a PNG so you can look at it. Omit `layer` for the composite of ALL visible layers: inspect this whole image after assembling parts to catch misaligned limbs, proportions and overall style before replying. " +
            "Pass a layer index to see that layer's own picture alone, without its children (a part renders at its own size). " +
            "Pixels are enlarged with nearest neighbor; transparent areas are drawn over a light gray checkerboard that is NOT part of the image.",
            new JsonObject
            {
                ["frame"] = FrameProp(),
                ["layer"] = Int("Layer index (0 = bottom) to render alone. Omit for the composite of visible layers."),
                ["scale"] = Int("Integer zoom factor. Default: the largest factor <= 16 that keeps the long side <= 512 px.", 1, 16),
            }),
        Tool("get_pixels",
            "Read exact pixel colors of a rectangle (default: whole canvas or whole part; at most 128x128) as text: legend lines `A = #RRGGBB` " +
            "('.' = transparent), then `rows:` with x ruler lines (the column's x in canvas coordinates: hundreds/tens/units digits, top to bottom) and one line per " +
            "pixel row: its y, `|`, then one character per pixel. Use the rulers to locate pixels instead of counting characters. The characters after `|` are exactly " +
            "what draw_pixels rows take. Omit `layer` to read the visible composite. With a part layer, coordinates are part-local (0,0 = the part's top-left).",
            new JsonObject
            {
                ["x"] = Int("Left edge (default 0)."),
                ["y"] = Int("Top edge (default 0)."),
                ["width"] = Int("Region width (default: to the right edge).", 1),
                ["height"] = Int("Region height (default: to the bottom edge).", 1),
                ["frame"] = FrameProp(),
                ["layer"] = Int("Layer index (0 = bottom) to read alone: its own picture without children (part: part-local coordinates). Omit for the visible composite."),
            }),
        Tool("draw_pixels",
            "Main drawing tool. Paints a block of pixels whose top-left corner is (x, y). Each string in `rows` is one " +
            "row of pixels; each character is looked up in `legend` (single character -> color). A space ' ' or a character that " +
            "is not in the legend leaves that pixel unchanged; map a character to \"transparent\" to erase " +
            "(e.g. \".\": \"transparent\"). Pixels outside the canvas (or outside the part) are ignored. Rows copied from get_pixels may keep their `y|` prefix " +
            "(it is removed when every row has one). " +
            "Example: x=4, y=2, rows [\" KK \", \"KRRK\", \" KK \"], legend {\"K\": \"#000000\", \"R\": \"#FF0000\"}.",
            new JsonObject
            {
                ["x"] = Int("Canvas x of the first character of each row."),
                ["y"] = Int("Canvas y of the first row."),
                ["rows"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "One string per pixel row, top to bottom.",
                },
                ["legend"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Map of single character -> color (" + ColorFormat + ").",
                },
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            },
            "x", "y", "rows", "legend"),
        Tool("set_pixels",
            "Set individual pixels to colors. Prefer draw_pixels for anything larger than a few pixels.",
            new JsonObject
            {
                ["pixels"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["x"] = Int("Canvas x."),
                            ["y"] = Int("Canvas y."),
                            ["color"] = ColorProp("Pixel color."),
                        },
                        ["required"] = Strings("x", "y", "color"),
                    },
                    ["description"] = "Pixels to set.",
                },
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            },
            "pixels"),
        Tool("draw_shape",
            "Draw a 1-pixel line from (x1,y1) to (x2,y2), or a rectangle/ellipse (outline or filled) inside the box whose " +
            "opposite corners are (x1,y1) and (x2,y2), both inclusive.",
            new JsonObject
            {
                ["shape"] = Enum("Shape to draw.", "line", "rect", "ellipse"),
                ["x1"] = Int("First point / corner x."),
                ["y1"] = Int("First point / corner y."),
                ["x2"] = Int("Second point / corner x."),
                ["y2"] = Int("Second point / corner y."),
                ["color"] = ColorProp("Shape color."),
                ["filled"] = Bool("Fill the rectangle/ellipse instead of drawing its outline (default false)."),
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            },
            "shape", "x1", "y1", "x2", "y2", "color"),
        Tool("fill",
            "Flood fill (paint bucket) starting at (x, y). contiguous=true (default) fills the 4-connected area of the same color; " +
            "false replaces that color everywhere in the cel.",
            new JsonObject
            {
                ["x"] = Int("Start x (inside the canvas)."),
                ["y"] = Int("Start y (inside the canvas)."),
                ["color"] = ColorProp("Fill color."),
                ["contiguous"] = Bool("Fill only the connected area (default true)."),
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            },
            "x", "y", "color"),
        Tool("clear",
            "Make a rectangle of the cel transparent (default: the whole cel).",
            new JsonObject
            {
                ["x"] = Int("Left edge (default 0)."),
                ["y"] = Int("Top edge (default 0)."),
                ["width"] = Int("Width (default: to the right edge).", 1),
                ["height"] = Int("Height (default: to the bottom edge).", 1),
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            }),
        Tool("replace_color",
            "Replace every pixel of one exact color with another color in a cel.",
            new JsonObject
            {
                ["from"] = ColorProp("Color to replace."),
                ["to"] = ColorProp("New color."),
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            },
            "from", "to"),
        Tool("add_frame",
            "Insert a new frame right after frame `after` (default: current frame; -1 = at the start). " +
            "duplicate=true copies the pixels of frame `after`. The new frame becomes current. Returns its index.",
            new JsonObject
            {
                ["after"] = Int("Insert after this frame index (default: current; -1 = at the start).", -1),
                ["duplicate"] = Bool("Copy the `after` frame instead of adding an empty one (default false)."),
                ["duration_ms"] = Int("Frame duration in milliseconds (default: same as the previous frame).", 1, MaxDurationMs),
            }),
        Tool("delete_frame",
            "Delete a frame (all layers and parts of that frame). The last remaining frame cannot be deleted.",
            new JsonObject { ["frame"] = Int("Frame index.", 0) },
            "frame"),
        Tool("set_frame_duration",
            "Set how long a frame is shown, in milliseconds.",
            new JsonObject
            {
                ["frame"] = Int("Frame index.", 0),
                ["duration_ms"] = Int("Duration in milliseconds.", 1, MaxDurationMs),
            },
            "frame", "duration_ms"),
        Tool("add_layer",
            "Add an empty normal layer on top of all layers; it becomes the current layer. Returns its index.",
            new JsonObject { ["name"] = Str("Layer name (default: automatic).") }),
        Tool("set_layer",
            "Change a layer's name, visibility, opacity, blend mode, clipping, mask role and/or pivot (any layer kind). pivot_x/pivot_y set the base pivot " +
            "(frames without their own pivot), or with pivot_from_frame the pivot from that frame on. The export (canvas) pivot is set with set_canvas_pivot. One undo step.",
            WithLayerPivotProps(new JsonObject
            {
                ["layer"] = Int("Layer index (0 = bottom).", 0),
                ["name"] = Str("New name."),
                ["visible"] = Bool("Show or hide the layer."),
                ["opacity"] = Int("Opacity 0-255.", 0, 255),
                ["blend"] = Enum("Blend mode: how the layer (with its children) mixes with the picture below (default normal).", BlendNames),
                ["clip"] = Bool("Clip to the layer below: show only where the nearest non-clipped sibling below (or the parent's own picture) is drawn."),
                ["mask"] = Bool("Mask layer: not drawn; the sibling right below it shows only where this layer has opaque pixels."),
            }),
            "layer"),
        Tool("set_current",
            "Select the current frame and/or layer shown to the user in the editor.",
            new JsonObject
            {
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            }),
        Tool("add_tag",
            "Add a named animation tag (clip) spanning frames from..to (inclusive).",
            new JsonObject
            {
                ["name"] = Str("Tag name, unique (e.g. idle, walk_left)."),
                ["from"] = Int("First frame index.", 0),
                ["to"] = Int("Last frame index (inclusive).", 0),
                ["direction"] = Enum("Playback direction (default forward).", "forward", "reverse", "pingpong"),
                ["loop"] = Bool("Loop playback (default true)."),
            },
            "name", "from", "to"),
        Tool("add_empty_layer",
            "Add an empty layer: a canvas-size part layer at (0,0) with no drawing, meant as a parent that holds child layers (e.g. a character whose " +
            "children are head, body, arms, legs). Moving a parent moves all its children; children draw above the parent's own picture. " +
            "It becomes the current layer. Returns its index; then use add_part(parent=...) or move_layer to give it children.",
            new JsonObject
            {
                ["name"] = Str("Layer name (default: automatic)."),
                ["parent"] = ParentProp(),
                ["position"] = Int("Place among the parent's children: number of siblings below it (0 = bottom; default: on top).", 0),
            }),
        Tool("add_part",
            "Add a part layer (positioned layer) at the top level or as a child of `parent`. A part has its own size and its own drawing in every frame, and one position (x, y = its " +
            "top-left inside the frame canvas) shared by all frames. It becomes the current layer. Children draw above their parent's own picture, and moving a parent moves its children. " +
            "Drawing tools on a part use part-local coordinates (0,0 = the part's top-left). A child is inserted directly below its parent in the layer list, " +
            "so the indices of the parent and of layers above it grow by 1 (the result tells the parent's new index). A normal parent becomes a part layer (its pixels stay in place). " +
            "If the parent has auto layout (get_document `autoLayout`), x/y are ignored and its children are re-arranged.",
            new JsonObject
            {
                ["parent"] = ParentProp(),
                ["name"] = Str("Layer name, e.g. Head (made unique automatically)."),
                ["width"] = Int("Width in pixels.", 1, PixelImage.MaxSize),
                ["height"] = Int("Height in pixels.", 1, PixelImage.MaxSize),
                ["x"] = Int("Left edge inside the frame canvas (default: centered)."),
                ["y"] = Int("Top edge inside the frame canvas (default: centered)."),
                ["position"] = Int("Place among the parent's children: number of siblings below it (0 = bottom; default: on top).", 0),
            },
            "name", "width", "height"),
        Tool("set_part",
            "Change a part (positioned) layer: its position (x, y inside the frame canvas, shared by all frames; its children move along by the same amount) and/or its size (width/height; " +
            "every frame's drawing stays attached to `anchor` and the position is adjusted so pixels stay where they are on the canvas; children don't move). " +
            "Set its pivot with set_layer. A child of a parent with auto layout (get_document `autoLayout`) " +
            "cannot be moved with x/y (error) — its position is computed automatically; resizing re-arranges the parent's children. " +
            UiStrings.S_PixelTools_ListTools_72B03826BE,
            new JsonObject
            {
                ["layer"] = Int("Part layer index.", 0),
                ["x"] = Int("New left edge inside the frame canvas."),
                ["y"] = Int("New top edge inside the frame canvas."),
                ["width"] = Int("New width.", 1, PixelImage.MaxSize),
                ["height"] = Int("New height.", 1, PixelImage.MaxSize),
                ["anchor"] = Enum("Where the existing drawing is kept when resizing (default center).",
                    "top-left", "top", "top-right", "left", "center", "right", "bottom-left", "bottom", "bottom-right"),
            },
            "layer"),
        Tool("move_layer",
            "Move a layer together with all its children under another parent (or to the top level), undoable. Pixels stay where they are on the canvas; " +
            "a normal layer moved under a parent becomes a part layer. A layer can't be moved into itself or its own descendants. Layer indices change: the result tells the new index.",
            new JsonObject
            {
                ["layer"] = Int("Index of the layer to move.", 0),
                ["parent"] = ParentProp(),
                ["position"] = Int("Place among the new siblings: number of siblings below it (0 = bottom; default: on top).", 0),
            },
            "layer"),
        Tool("list_skins",
            "List every layer that has more than one skin (top to bottom like the timeline). Every normal or part layer has its own skin list: " +
            "alternative drawings of that layer (e.g. outfits, expressions, or variants of one kind such as crop species, items or monsters). Only the active skin is visible and edited; the first skin is the base. " +
            "Each skin shows only its own cels (nothing is borrowed from another skin). All reading and drawing tools work on the layer's active skin.",
            new JsonObject()),
        Tool("add_skin",
            "Add a skin to a layer; it becomes that layer's active skin, so following drawing on the layer goes to the new skin. " +
            "A layer's skins share its frames: draw the new skin on the same frames, frame N being the same stage or moment as in the other skins (e.g. one skin per crop species over 4 growth-stage frames). " +
            "copy_active=true copies the active skin's drawings; otherwise it starts empty. " +
            "include_children=true adds a same-name skin to the layer and every descendant (all become active) and saves a skin preset of that name.",
            new JsonObject
            {
                ["layer"] = Int("Layer index (default: current).", 0),
                ["name"] = Str("Skin name (default: automatic; made unique within the layer)."),
                ["copy_active"] = Bool("Copy each layer's active skin drawings (default false)."),
                ["include_children"] = Bool("Also add the skin to every descendant layer and save a skin preset (default false)."),
            }),
        Tool("set_skin",
            "Choose which skin of a layer is visible and edited. Other layers keep their skins. Not recorded in undo history.",
            new JsonObject
            {
                ["layer"] = Int("Layer index (default: current).", 0),
                ["skin"] = Str("Skin name (see list_skins)."),
            },
            "skin"),
        Tool("edit_skin",
            "Change an existing skin of a layer (undoable, one step): rename it (`name`), reorder it (`position`: 0-based place in the layer's skins — 0 makes it the base " +
            "skin), or delete it (`delete`=true, alone; deletes its drawings; a layer's last skin can't be deleted). " +
            "Pass at least one change. Use list_skins for the names.",
            new JsonObject
            {
                ["layer"] = Int("Layer index (default: current).", 0),
                ["skin"] = Str("Current skin name (see list_skins)."),
                ["name"] = Str("New skin name (must be unique within the layer)."),
                ["position"] = Int("New 0-based position (clamped to the list).", 0),
                ["delete"] = Bool("Delete the skin and its drawings (cannot be combined with other changes)."),
            },
            "skin"),
        Tool("list_skin_presets",
            "List skin presets: named sets of (layer → skin) entries. Each entry lists its layers and skins, whether applying it would change nothing now (`current`), " +
            "and entries that no longer exist (deleted layer/skin, skipped on apply).",
            new JsonObject()),
        Tool("save_skin_preset",
            "Save the active skin of every layer that has more than one skin as a new skin preset (undoable). " +
            "Skin presets can also be exported as extra frame sheets ({sheet}@{preset}).",
            new JsonObject
            {
                ["name"] = Str(UiStrings.S_PixelTools_ListTools_9ECBDEAA4B),
            }),
        Tool("apply_skin_preset",
            "Apply a skin preset: set the active skin of each layer listed in it (see list_skin_presets). Layers not in the preset keep their skins. " +
            "Not recorded in undo history (like set_skin).",
            new JsonObject
            {
                ["name"] = Str("Skin preset name."),
            },
            "name"),
        Tool("resize_canvas",
            "Change the frame canvas size. Normal layers keep their pixels attached to `anchor` (parts that fall outside are cropped); " +
            "part layers keep their size and are shifted with the anchor. To resize a part use set_part.",
            new JsonObject
            {
                ["width"] = Int("New width in pixels.", 1, PixelImage.MaxSize),
                ["height"] = Int("New height in pixels.", 1, PixelImage.MaxSize),
                ["anchor"] = Enum("Where the existing image is kept (default center).",
                    "top-left", "top", "top-right", "left", "center", "right", "bottom-left", "bottom", "bottom-right"),
            },
            "width", "height"),
        Tool("set_palette",
            "Replace the colors of the active palette (the last clicked/edited one) in the editor's color panel.",
            new JsonObject
            {
                ["colors"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = ColorProp("Palette color."),
                    ["description"] = "Palette colors in order (1-256).",
                },
            },
            "colors"),
        Tool("set_colors",
            "Set the editor's primary and/or secondary drawing color.",
            new JsonObject
            {
                ["primary"] = ColorProp("Primary color."),
                ["secondary"] = ColorProp("Secondary color."),
            }),
        Tool("new_project",
            "Create a new empty project and open it (the previous document stays open with its edits; fails only if it is a never-saved new project with changes). With file_name the project " +
            "is saved as a .chickxel file in the current folder (fails if that file exists). Without file_name it stays unsaved; pass `title` to give it a temporary title " +
            "shown on its tab and suggested as the file name when the user first saves it.",
            new JsonObject
            {
                ["width"] = Int("Canvas width in pixels.", 1, PixelImage.MaxSize),
                ["height"] = Int("Canvas height in pixels.", 1, PixelImage.MaxSize),
                ["file_name"] = Str("File name to save in the current folder (optional)."),
                ["title"] = Str("Temporary title of the unsaved project, short and in the user's language (optional; ignored with file_name)."),
                ["background"] = ColorProp("Background fill color (default transparent)."),
            },
            "width", "height"),
        Tool("set_document_title",
            "Set the temporary title of the open document: a never-saved new project shows it on its tab instead of \"New project\", and it is suggested as the file name " +
            "when the user first saves it. An empty title clears it. Fails if the document already has a file (saved or opened from a file); then its name is the file name.",
            new JsonObject { ["title"] = Str("Short title in the user's language (empty = clear).") },
            "title"),
        Tool("save_project",
            "Save the open project to its file (and export the sheet if the project is set up to). Fails if it has never been saved.",
            new JsonObject()),
        Tool("open_file",
            "Open a file in a new tab: a .chickxel project, a .png image, or another image/animation (JPG, BMP, GIF, WebP, APNG, ICO — one frame per image frame), " +
            "an Aseprite document (.aseprite, .ase — layers, groups, linked cels, frame durations, tags, blend modes, the palette (indexed files open as indexed documents), " +
            "slices (as regions) and layer/tag/slice user data are kept; the result lists what could not be kept, such as cel z-index) " +
            "or video (MP4, WebM, MOV, MKV, AVI; needs ffmpeg, default import settings) as a new unsaved document. Relative paths are resolved against the current folder.",
            new JsonObject { ["path"] = Str("File path.") },
            "path"),
        .. LinkToolDefinitions(),
        .. RigToolDefinitions(),
        .. EffectToolDefinitions(),
        .. EffectMakerToolDefinitions(),
        .. ModelMakerToolDefinitions(),
        .. TipMakerToolDefinitions(),
        .. BrushMakerToolDefinitions(),
        .. Model3DToolDefinitions(),
        .. ImportSkinToolDefinitions(),
        .. AnimationToolDefinitions(),
        .. VfxToolDefinitions(),
        .. ReferenceToolDefinitions(),
        .. GenerateToolDefinitions(),
        .. FolderToolDefinitions(),
        .. StoreToolDefinitions(),
        .. PivotToolDefinitions(),
        .. TilemapToolDefinitions()]);

    private static JsonObject Tool(string name, string description, JsonObject properties, params string[] required)
    {
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required.Length > 0) schema["required"] = Strings(required);
        return new JsonObject { ["name"] = name, ["description"] = description, ["inputSchema"] = schema };
    }

    private static JsonArray Strings(params string[] values) => new(values.Select(v => (JsonNode?)v).ToArray());

    private static JsonObject Int(string description, int? minimum = null, int? maximum = null)
    {
        var o = new JsonObject { ["type"] = "integer", ["description"] = description };
        if (minimum is { } min) o["minimum"] = min;
        if (maximum is { } max) o["maximum"] = max;
        return o;
    }

    private static JsonObject Str(string description) => new() { ["type"] = "string", ["description"] = description };

    private static JsonObject Bool(string description) => new() { ["type"] = "boolean", ["description"] = description };

    private static JsonObject Enum(string description, params string[] values)
        => new() { ["type"] = "string", ["enum"] = Strings(values), ["description"] = description };

    private static JsonObject ColorProp(string description) => Str(description + " " + ColorFormat + ".");

    private static JsonObject FrameProp() => Int("Frame index. Default: current.", 0);

    private static JsonObject LayerProp() => Int("Layer index (0 = bottom; a part layer uses part-local coordinates). Default: current.", 0);

    /// <summary>부모 레이어 인자: 번호 또는 이름, -1·없음 = 맨 위 단계.</summary>
    private static JsonObject ParentProp() => new()
    {
        ["type"] = new JsonArray("integer", "string"),
        ["description"] = "Parent layer: its index or its exact name. -1 or omitted = top level (no parent).",
    };
}
