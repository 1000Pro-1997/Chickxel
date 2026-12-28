using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Effects;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

// 문서 도구(읽기·픽셀·프레임·레이어 나무·스킨·캔버스·색·파일): 인자를 읽어 편집 명령(AiEditorCommands)을 부르고 결과 글을 만든다.
public sealed partial class PixelTools
{
    // ───────────── 읽기 도구 ─────────────

    private JsonObject GetDocument()
    {
        var ctx = Ctx;
        var doc = new JsonObject();
        if (ctx.Project is not { } p)
        {
            doc["open"] = false;
            doc["message"] = UiStrings.S_PixelTools_GetDocument_AF683C7E03;
        }
        else
        {
            doc["open"] = true;
            doc["path"] = p.Path;
            doc["name"] = p.DisplayName;
            if (p.Path is null) doc["tempTitle"] = p.TempTitle;
            doc["width"] = p.Width;
            doc["height"] = p.Height;
            doc["colorMode"] = p.IsIndexed ? "indexed" : "rgb";
            if (p.Palette.Count > 0) doc["documentPalette"] = Strings(p.Palette.Select(c => c.ToHex()).ToArray());
            var frames = new JsonArray();
            for (int i = 0; i < p.Frames.Count; i++)
            {
                var f = p.Frames[i];
                frames.Add(new JsonObject { ["index"] = i, ["durationMs"] = f.DurationMs, ["name"] = f.Name });
            }
            doc["frames"] = frames;
            var layers = new JsonArray();
            for (int i = 0; i < p.Layers.Count; i++)
            {
                var l = p.Layers[i];
                var o = new JsonObject
                {
                    ["index"] = i, ["name"] = l.Name, ["kind"] = KindName(l.Kind),
                    ["visible"] = l.Visible, ["locked"] = p.IsLayerLocked(i), ["opacity"] = (int)l.Opacity,
                };
                AddBlending(o, l);
                if (l.Parent is { } parent) o["parent"] = p.IndexOf(parent);
                if (p.HasChildren(l))
                {
                    o["children"] = new JsonArray([.. p.ChildrenOf(l).Select(c => (JsonNode)p.IndexOf(c))]);
                    o["collapsed"] = l.Collapsed;
                }
                if (l.IsPart)
                {
                    o["partWidth"] = l.PartSize.Width;
                    o["partHeight"] = l.PartSize.Height;
                    o["partX"] = l.PartOffset.X;
                    o["partY"] = l.PartOffset.Y;
                    if (l.AutoLayout is { } al) o["autoLayout"] = LayoutText(al);
                }
                if (l.IsModel) o["model3d"] = true;
                if (l.Skins.Count > 1)
                {
                    o["skins"] = Strings(l.Skins.Select(s => s.Name).ToArray());
                    o["activeSkin"] = l.ActiveSkin?.Name;
                }
                if (l.Effects.Count > 0) o["effects"] = Strings(l.Effects.Select(EffectRegistry.TypeIdOf).ToArray());
                if (LinksJson(p, i) is { } links) o["links"] = links;
                AddLayerPivotJson(o, p, l, ctx.CurrentFrame);
                layers.Add(o);
            }
            doc["layers"] = layers;
            doc["canvasPivot"] = CanvasPivotJson(p, ctx.CurrentFrame);
            var tags = new JsonArray();
            foreach (var t in p.Tags)
            {
                tags.Add(new JsonObject
                {
                    ["name"] = t.Name, ["from"] = t.From, ["to"] = t.To, ["direction"] = DirectionName(t.Direction), ["loop"] = t.Loop,
                });
            }
            doc["tags"] = tags;
            doc["current"] = new JsonObject { ["frame"] = ctx.CurrentFrame, ["layer"] = ctx.CurrentLayer };
            if (CallScope is { } scope)
                doc["editScope"] = ReferenceEquals(scope.Project, p)
                    ? new JsonObject
                    {
                        ["file"] = p.Path ?? p.DisplayName,
                        ["note"] = "Only this open document may be changed; do not open or create other files. Locked layers are never changed.",
                    }
                    : new JsonObject { ["note"] = "Read-only: the document open when this turn started is no longer open." };
            doc["dirty"] = p.IsDirty;
            var sel = ctx.Selection;
            doc["selection"] = sel.HasSelection
                ? new JsonObject
                {
                    ["x"] = sel.Bounds.X, ["y"] = sel.Bounds.Y, ["width"] = sel.Bounds.Width, ["height"] = sel.Bounds.Height,
                    // 원·자유·스마트 선택은 사각형 안의 일부 픽셀만 선택된다.
                    ["shape"] = sel.IsRectangle ? "rectangle" : "mask",
                    ["pixels"] = sel.Region.Count,
                }
                : null;
        }
        doc["primary"] = ctx.Primary.ToHex();
        doc["secondary"] = ctx.Secondary.ToHex();
        // 팔레트는 "팔레트 색만 사용"을 켰을 때만 보인다 — 끄면 AI가 팔레트에 끌려가지 않고 마음대로 색을 고른다.
        if (_host.Settings.AiDraw.PaletteOnly) doc["palette"] = Strings(_host.Palette.Select(c => c.ToHex()).ToArray());
        doc["currentFolder"] = _host.CurrentFolder;
        return TextResult(doc.ToJsonString(JsonOptions));
    }

    private JsonObject GetImage(JsonObject? a)
    {
        var p = _editor.RequireProject();
        int frame = Frame(a);
        int? layer = OptLayer(a);
        int? requested = OptInt(a, "scale", 1, 16);
        var (w, h) = AiEditorCommands.SourceSize(p, layer);
        var (png, zoom) = Enlarge(AiEditorCommands.Source(p, frame, layer), requested);
        var text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_GetImage_19E8EA70BE,w,h,zoom,frame,(layer is { } l ? $"layer {l}" : UiStrings.S_PixelTools_GetImage_D66933B71D));
        return ImageResult(png, text);
    }

    private JsonObject GetPixels(JsonObject? a)
    {
        var p = _editor.RequireProject();
        int frame = Frame(a);
        int? layer = OptLayer(a);
        var (w, h) = AiEditorCommands.SourceSize(p, layer);
        var r = Region(a, w, h);
        if (r.Width > MaxPixelRegion || r.Height > MaxPixelRegion)
            throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_GetPixels_253D7F232C,r.Width,r.Height,MaxPixelRegion,MaxPixelRegion));
        var src = AiEditorCommands.Source(p, frame, layer);
        var header = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_GetPixels_E9751A4291,r.X,r.Y,r.Width,r.Height,frame,(layer is { } l ? $"layer {l}" : UiStrings.S_PixelTools_GetPixels_B41D2BDA18));
        return TextResult(header + PixelRows(src, r, Point.Empty));
    }

    // ───────────── 픽셀 도구 ─────────────

    private JsonObject DrawPixels(string tool, JsonObject? a)
    {
        var t = EditTarget(a);
        var (x0, y0, rows, legend) = RowsArgs(a);
        var (changed, outside) = _editor.DrawRows(tool, t, x0, y0, rows, legend);
        return Done(tool, changed, t, outside > 0 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_DrawPixels_E040619801,outside) : "");
    }

    private JsonObject SetPixels(string tool, JsonObject? a)
    {
        var t = EditTarget(a);
        var nodes = ReqArray(a, "pixels");
        if (nodes.Count > 65536) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPixels_FB1F744072,nodes.Count));
        var pixels = new List<(int X, int Y, Color32 Color)>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] is not JsonObject o) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPixels_92568A434D,i));
            try
            {
                pixels.Add((ReqInt(o, "x", -CoordLimit, CoordLimit), ReqInt(o, "y", -CoordLimit, CoordLimit), Paint(ReqColor(o, "color"))));
            }
            catch (ToolError e)
            {
                throw new ToolError($"pixels[{i}].{e.Message}");
            }
        }
        var (changed, outside) = _editor.SetPixels(tool, t, pixels);
        return Done(tool, changed, t, outside > 0 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPixels_87EB8FF2FA,outside) : "");
    }

    private JsonObject DrawShape(string tool, JsonObject? a)
    {
        var t = EditTarget(a);
        var shape = ReqEnum(a, "shape", "line", "rect", "ellipse") switch
        {
            "line" => ShapeKind.Line,
            "rect" => ShapeKind.Rectangle,
            _ => ShapeKind.Ellipse,
        };
        int x1 = Coord(a, "x1", t.Width), y1 = Coord(a, "y1", t.Height);
        int x2 = Coord(a, "x2", t.Width), y2 = Coord(a, "y2", t.Height);
        var color = Paint(ReqColor(a, "color"));
        bool filled = OptBool(a, "filled") ?? false;
        int changed = _editor.DrawShape(tool, t, shape, new Point(x1, y1), new Point(x2, y2), color, filled);
        return Done(tool, changed, t);
    }

    private JsonObject Fill(string tool, JsonObject? a)
    {
        var t = EditTarget(a);
        int x = ReqInt(a, "x", 0, t.Width - 1), y = ReqInt(a, "y", 0, t.Height - 1);
        var color = Paint(ReqColor(a, "color"));
        bool contiguous = OptBool(a, "contiguous") ?? true;
        int changed = _editor.Fill(tool, t, x, y, color, contiguous);
        return Done(tool, changed, t);
    }

    private JsonObject Clear(string tool, JsonObject? a)
    {
        var t = EditTarget(a);
        var r = Region(a, t.Width, t.Height);
        int changed = _editor.Clear(tool, t, r);
        return Done(tool, changed, t);
    }

    private JsonObject ReplaceColor(string tool, JsonObject? a)
    {
        var t = EditTarget(a);
        var from = ReqColor(a, "from");
        var to = Paint(ReqColor(a, "to"));
        int changed = _editor.ReplaceColor(tool, t, from, to);
        return Done(tool, changed, t);
    }

    // ───────────── 구조 도구 ─────────────

    private JsonObject AddFrame(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        bool duplicate = OptBool(a, "duplicate") ?? false;
        int after = OptInt(a, "after", duplicate ? 0 : -1, p.Frames.Count - 1) ?? Ctx.CurrentFrame;
        int? duration = OptInt(a, "duration_ms", 1, MaxDurationMs);
        int index = _editor.AddFrame(tool, p, after, duplicate, duration);
        var copied = duplicate ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddFrame_2D747F44EA,after) : "";
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddFrame_12226322D1,tool,index,copied,p.Frames[index].DurationMs,index,p.Frames.Count));
    }

    private JsonObject DeleteFrame(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int frame = ReqIndex(a, "frame", p.Frames.Count, UiStrings.S_PixelTools_DeleteFrame_EBFF79A82B);
        int current = _editor.DeleteFrame(tool, p, frame);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_DeleteFrame_9F9A023B3D,tool,frame,p.Frames.Count,current));
    }

    private JsonObject SetFrameDuration(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int frame = ReqIndex(a, "frame", p.Frames.Count, UiStrings.S_PixelTools_SetFrameDuration_D6FFD433A4);
        int duration = ReqInt(a, "duration_ms", 1, MaxDurationMs);
        _editor.SetFrameDuration(tool, p, frame, duration);
        return TextResult($"{tool}: frame {frame} = {duration}ms");
    }

    private JsonObject AddLayer(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var name = OptString(a, "name");
        var (layer, index) = _editor.AddLayer(tool, p, name);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddLayer_7D353B4074,tool,index,layer.Name,index));
    }

    private JsonObject SetLayer(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int index = ReqIndex(a, "layer", p.Layers.Count, UiStrings.S_PixelTools_SetLayer_09E271A6D6);
        var name = OptString(a, "name");
        bool? visible = OptBool(a, "visible");
        int? opacity = OptInt(a, "opacity", 0, 255);
        if (string.IsNullOrWhiteSpace(name)) name = null;
        var pivotArgs = ReadPivotArgs(a, p.Frames.Count);
        var blend = ParseBlend(a);
        bool? clip = OptBool(a, "clip"), mask = OptBool(a, "mask");
        if (name is null && visible is null && opacity is null && blend is null && clip is null && mask is null && pivotArgs is null)
            throw new ToolError(UiStrings.S_PixelTools_SetLayer_F617978E39);
        var layer = p.Layers[index];
        var pivotEdit = pivotArgs is { } pa ? LayerPivotEdit(p, index, pa) : null;
        int frame = pivotArgs?.From ?? Ctx.CurrentFrame;
        if (!_editor.SetLayer(tool, p, index, name, visible, opacity, pivotEdit, pivotArgs?.From, blend, clip, mask))
            return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetLayer_A108A37060,tool,index,layer.Name)
                              + (pivotArgs is null ? "" : "; " + LayerPivotText(p, layer, frame)));
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetLayer_6917D3B1D2,tool,index,layer.Name,(layer.Visible ? UiStrings.S_PixelTools_SetLayer_E13C63FCCD : UiStrings.S_PixelTools_SetLayer_2CB582875D),layer.Opacity)
                          + BlendingText(layer) + (pivotArgs is null ? "" : "; " + LayerPivotText(p, layer, frame)));
    }

    private JsonObject SetCurrent(string tool, JsonObject? a)
    {
        var p = _editor.RequireProject();
        int frame = Frame(a), layer = LayerIndex(a);
        _editor.SetCurrent(layer, frame);
        var ctx = Ctx;
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetCurrent_A7FC6EA86C,tool,ctx.CurrentFrame,ctx.CurrentLayer,p.Layers[ctx.CurrentLayer].Name));
    }

    private JsonObject AddTag(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var name = (ReqString(a, "name")).Trim();
        if (name.Length == 0) throw new ToolError(UiStrings.S_PixelTools_AddTag_ED4C6C4C7A);
        if (p.HasTag(name)) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddTag_539E903F42,name));
        int last = p.Frames.Count - 1;
        int from = ReqInt(a, "from", 0, last), to = ReqInt(a, "to", 0, last);
        if (from > to) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddTag_0FAD02A9A1,from,to));
        var direction = OptString(a, "direction")?.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "") switch
        {
            null or "forward" => TagDirection.Forward,
            "reverse" => TagDirection.Reverse,
            "pingpong" => TagDirection.PingPong,
            _ => throw new ToolError(UiStrings.S_PixelTools_AddTag_991B0871CA),
        };
        bool loop = OptBool(a, "loop") ?? true;
        var tag = _editor.AddTag(tool, p, name, from, to, direction, loop);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddTag_863CFC4389,tool,tag.Name,from,to,DirectionName(direction),(loop ? UiStrings.S_PixelTools_AddTag_EAF043AC5F : UiStrings.S_PixelTools_AddTag_3AE2286F4B)));
    }

    private JsonObject AddEmptyLayer(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var name = OptString(a, "name");
        if (string.IsNullOrWhiteSpace(name)) name = null;
        var parent = ParentArg(p, a);
        AiEditorCommands.RequireParentOpen(p, parent);
        int? slot = OptInt(a, "position", 0, int.MaxValue);
        var (layer, index) = _editor.AddEmptyLayer(tool, p, parent, name?.Trim(), slot);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddGroup_E09E45483A,tool,index,layer.Name,index)
                          + ParentText(p, parent));
    }

    private JsonObject AddPart(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var parent = ParentArg(p, a);
        AiEditorCommands.RequireParentOpen(p, parent);
        var name = ReqString(a, "name").Trim();
        if (name.Length == 0) throw new ToolError(UiStrings.S_PixelTools_AddPart_09DD29C130);
        int width = ReqInt(a, "width", 1, PixelImage.MaxSize), height = ReqInt(a, "height", 1, PixelImage.MaxSize);
        int? x = OptInt(a, "x", -CoordLimit, CoordLimit), y = OptInt(a, "y", -CoordLimit, CoordLimit);
        Point? offset = x is null && y is null ? null
            : new Point(x ?? (p.Width - width) / 2, y ?? (p.Height - height) / 2);
        int? slot = OptInt(a, "position", 0, int.MaxValue);
        var (part, index) = _editor.AddPart(tool, p, parent, name, width, height, offset, slot);
        var laidOut = parent?.AutoLayout is not { } layout ? "" : offset is null ? $" — parent auto layout ({LayoutText(layout)}) re-arranged its children"
            : $" — x/y ignored: parent has auto layout ({LayoutText(layout)}), its children were re-arranged";
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddPart_3061D4B6E3,tool,index,part.Name,width,height,part.PartOffset.X,part.PartOffset.Y,index)
                          + ParentText(p, parent) + laidOut);
    }

    /// <summary>레이어를 (자식과 함께) 다른 부모 아래로 옮긴다. 일반 레이어는 같은 단계에서 위치 레이어로 바뀐다.</summary>
    private JsonObject MoveLayer(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int index = ReqIndex(a, "layer", p.Layers.Count, UiStrings.S_PixelTools_SetPart_9A098737D8);
        var layer = p.Layers[index];
        AiEditorCommands.RequireUnlocked(p, index);
        var parent = ParentArg(p, a);
        AiEditorCommands.RequireMovable(p, index, layer, parent);
        int siblings = (parent is null ? p.Layers.Count(l => l.Parent is null) : p.ChildrenOf(parent).Count)
                       - (ReferenceEquals(layer.Parent, parent) ? 1 : 0);
        int slot = Math.Clamp(OptInt(a, "position", 0, int.MaxValue) ?? siblings, 0, siblings);
        int now = _editor.MoveLayer(tool, p, layer, parent, slot);
        return TextResult(UiStrings.FormatAiTree_MoveLayer_Result(tool: tool, name: layer.Name, index: now, position: slot,
            descendants: p.DescendantCount(layer)) + ParentText(p, parent));
    }

    /// <summary>결과 문구의 부모 설명(맨 위 단계 또는 부모 이름·번호).</summary>
    private static string ParentText(SpriteProject p, Layer? parent)
        => parent is null ? UiStrings.AiTree_TopLevel
            : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddPart_A07448527C,parent.Name,p.IndexOf(parent));

    /// <summary>자동 배치 설정 한 줄 요약(AI에게 알려 줌).</summary>
    private static string LayoutText(GroupLayout l)
        => $"{l.Direction.ToString().ToLowerInvariant()}{(l.Direction == GroupLayoutDirection.Grid ? $" {l.Columns} columns" : "")}, " +
           $"align {l.Align.ToString().ToLowerInvariant()}, distribution {l.Distribution.ToString().ToLowerInvariant()}, gap {l.Gap}, margin {l.Margin}, " +
           $"order {(l.Order == GroupLayoutOrder.TopFirst ? "top child first" : "bottom child first")}" +
           (l.IncludeHidden ? "" : ", hidden children excluded") + (l.Area is { } a ? $", area ({a.X},{a.Y}) {a.Width}x{a.Height}" : "");

    private JsonObject SetPart(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int index = ReqIndex(a, "layer", p.Layers.Count, UiStrings.S_PixelTools_SetPart_9A098737D8);
        var part = p.Layers[index];
        if (!part.IsPart) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPart_E4221AFE6B,index,part.Name));
        AiEditorCommands.RequireUnlocked(p, index);
        int? x = OptInt(a, "x", -CoordLimit, CoordLimit), y = OptInt(a, "y", -CoordLimit, CoordLimit);
        int? width = OptInt(a, "width", 1, PixelImage.MaxSize), height = OptInt(a, "height", 1, PixelImage.MaxSize);
        var anchor = ParseAnchor(a);
        if (x is null && y is null && width is null && height is null)
            throw new ToolError(UiStrings.S_PixelTools_SetPart_DC2B0B514A);

        if ((x is not null || y is not null) && part.IsAutoLaidOut)
            throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPart_F85DAA9BD6,index,part.Name,part.Parent!.Name,LayoutText(part.Parent.AutoLayout!)) +
                                UiStrings.S_PixelTools_SetPart_5D875D42AD +
                                UiStrings.S_PixelTools_SetPart_CAF27E7871);
        _editor.SetPart(tool, p, index, x, y, width, height, anchor);
        var r = part.PartRect;
        return TextResult($"{tool}: layer {index} \"{part.Name}\" {r.Width}x{r.Height} @({r.X},{r.Y}), pivot ({part.Pivot.X:0.###},{part.Pivot.Y:0.###})");
    }

    // ───────────── 스킨(레이어마다) · 스킨 프리셋 ─────────────

    /// <summary>스킨 도구의 레이어: <c>layer</c> 인자, 없으면 지금 레이어. 타일맵이면 도구 오류.</summary>
    private Layer SkinLayer(SpriteProject p, JsonObject? a)
    {
        int index = LayerIndex(a);
        var layer = p.Layers[index];
        if (layer.IsTilemap) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SkinGroup_D5D19F5AF0,index,layer.Name));
        return layer;
    }

    private static string SkinNames(Layer layer) => string.Join(", ", layer.Skins.Select(s => s.Name));

    private JsonObject ListSkins()
    {
        var p = _editor.RequireProject();
        var layers = new JsonArray();
        for (int i = p.Layers.Count - 1; i >= 0; i--)
        {
            var l = p.Layers[i];
            if (l.Skins.Count < 2) continue;
            layers.Add(new JsonObject
            {
                ["layer"] = i, ["name"] = l.Name, ["visible"] = l.Visible,
                ["skins"] = Strings(l.Skins.Select(s => s.Name).ToArray()),
                ["active"] = l.ActiveSkin?.Name,
            });
        }
        return TextResult(layers.Count == 0 ? UiStrings.S_PixelTools_ListSkins_8CD8E58EBF : layers.ToJsonString(JsonOptions));
    }

    private JsonObject AddSkin(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var name = OptString(a, "name");
        if (string.IsNullOrWhiteSpace(name)) name = null;
        var layer = SkinLayer(p, a);
        int index = p.IndexOf(layer);
        AiEditorCommands.RequireUnlocked(p, index);
        bool copy = OptBool(a, "copy_active") ?? false;
        if (OptBool(a, "include_children") == true && p.HasChildren(layer))
        {
            var preset = _editor.AddSkinToSubtree(tool, p, layer, name?.Trim(), copy);
            return TextResult(UiStrings.FormatAiTree_AddSkinSubtree(tool: tool, index: p.IndexOf(layer), name: layer.Name, skin: layer.ActiveSkin?.Name ?? "",
                count: p.DescendantCount(layer), preset: preset.Name));
        }
        var from = copy ? layer.ActiveSkin : null;
        var skin = _editor.AddSkin(tool, p, layer, name?.Trim(), from);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddSkin_54FCA02E4C,tool,p.IndexOf(layer),layer.Name,skin.Name,(from is null ? "" : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_AddSkin_F888789A15,from.Name)),SkinNames(layer)));
    }

    /// <summary>레이어의 스킨을 이름으로(대소문자 무시 대비) 찾는다. 없으면 도구 오류.</summary>
    private static Skin FindSkin(Layer layer, string name)
        => layer.Skins.FirstOrDefault(s => s.Name == name)
           ?? layer.Skins.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
           ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_FindSkin_0757E1B5D3,layer.Name,name,SkinNames(layer)));

    private JsonObject SetSkin(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var name = OptString(a, "skin")?.Trim() ?? "";
        if (name.Length == 0) throw new ToolError(UiStrings.S_PixelTools_SetSkin_5A7BD93C92);
        var layer = SkinLayer(p, a);
        AiEditorCommands.RequireUnlocked(p, p.IndexOf(layer));
        var skin = FindSkin(layer, name);
        _editor.SetActiveSkin(layer, skin);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetSkin_EF3CA69B88,tool,p.IndexOf(layer),layer.Name,skin.Name));
    }

    /// <summary>
    /// 있는 스킨 고치기(이름·순서·삭제)를 실행취소 한 단계로. 삭제는 다른 변경과 같이 쓸 수 없다.
    /// 순서는 이름 → 위치. 중간에 실패하면 모델이 전부 되돌린다.
    /// </summary>
    private JsonObject EditSkin(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var skinName = OptString(a, "skin")?.Trim() ?? "";
        if (skinName.Length == 0) throw new ToolError(UiStrings.S_PixelTools_SetSkin_5A7BD93C92);
        var layer = SkinLayer(p, a);
        AiEditorCommands.RequireUnlocked(p, p.IndexOf(layer));
        var skin = FindSkin(layer, skinName);
        var newName = OptString(a, "name")?.Trim();
        if (newName?.Length == 0) newName = null;
        int? position = OptInt(a, "position", 0, int.MaxValue);
        bool delete = OptBool(a, "delete") ?? false;
        if (delete && (newName is not null || position is not null)) throw new ToolError(UiStrings.AiSkin_Edit_DeleteAlone);
        if (!delete && newName is null && position is null) throw new ToolError(UiStrings.AiSkin_Edit_Nothing);

        var oldName = skin.Name;
        var changes = new List<string>();
        if (delete)
        {
            _editor.DeleteSkin(tool, p, layer, skin);
            changes.Add(UiStrings.FormatAiSkin_Edit_Deleted(skin: oldName));
        }
        else
        {
            var (renamed, movedTo) = _editor.EditSkin(tool, p, layer, skin, newName, position);
            if (renamed) changes.Add(UiStrings.FormatAiSkin_Edit_Renamed(from: oldName, to: skin.Name));
            if (movedTo is { } target) changes.Add(UiStrings.FormatAiSkin_Edit_Moved(skin: skin.Name, position: target));
        }
        var summary = changes.Count == 0 ? UiStrings.AiSkin_Edit_Unchanged : string.Join("; ", changes);
        return TextResult(UiStrings.FormatAiSkin_Edit_Result(tool: tool, index: p.IndexOf(layer), layer: layer.Name, changes: summary,
            skins: SkinNames(layer), active: layer.ActiveSkin?.Name ?? ""));
    }

    private JsonObject ListSkinPresets()
    {
        var p = _editor.RequireProject();
        var presets = new JsonArray();
        foreach (var preset in p.SkinPresets)
        {
            var entries = new JsonArray();
            foreach (var (layer, skin) in preset.Entries)
                if (p.Layers.Contains(layer))
                    entries.Add(new JsonObject { ["layer"] = p.IndexOf(layer), ["name"] = layer.Name, ["skin"] = skin.Name });
            var o = new JsonObject { ["name"] = preset.Name, ["entries"] = entries, ["current"] = SkinManagerWindow.IsCurrentPreset(p, preset) };
            var missing = p.MissingSkinPresetEntries(preset);
            if (missing.Count > 0) o["missing"] = Strings(missing.ToArray());
            presets.Add(o);
        }
        return TextResult(presets.Count == 0 ? UiStrings.S_PixelTools_ListOutfits_AC348035B4 : presets.ToJsonString(JsonOptions));
    }

    private JsonObject SaveSkinPreset(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        if (p.CurrentSkinEntries().Count == 0) throw new ToolError(UiStrings.S_PixelTools_SaveOutfit_F985F9316F);
        var name = OptString(a, "name")?.Trim();
        var preset = _editor.SaveSkinPreset(tool, p, string.IsNullOrEmpty(name) ? null : name);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SaveOutfit_852122358E,tool,preset.Name,preset.Entries.Count,string.Join(", ", p.SkinPresets.Select(o => o.Name))));
    }

    private JsonObject ApplySkinPreset(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var name = OptString(a, "name")?.Trim() ?? "";
        if (name.Length == 0) throw new ToolError(UiStrings.S_PixelTools_ApplyOutfit_CBD0035EE8);
        var preset = p.SkinPresets.FirstOrDefault(o => o.Name == name)
                     ?? p.SkinPresets.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase))
                     ?? throw new ToolError(p.SkinPresets.Count == 0
                         ? UiStrings.S_PixelTools_ApplyOutfit_F6B996D5D3
                         : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ApplyOutfit_2BAE4914BE,name,string.Join(", ", p.SkinPresets.Select(o => o.Name))));
        var missing = _editor.ApplySkinPreset(p, preset);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ApplyOutfit_F49A169E48,tool,preset.Name) + (missing.Count == 0 ? "" : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ApplyOutfit_4168EF87C1,string.Join(", ", missing))));
    }

    // ───────────── 캔버스 ─────────────

    private JsonObject ResizeCanvas(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int width = ReqInt(a, "width", 1, PixelImage.MaxSize), height = ReqInt(a, "height", 1, PixelImage.MaxSize);
        var anchor = ParseAnchor(a);
        int oldW = p.Width, oldH = p.Height;
        if (!_editor.ResizeCanvas(tool, p, width, height, anchor)) return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ResizeCanvas_432D915165,tool,width,height));
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ResizeCanvas_B4587312A5,tool,oldW,oldH,width,height));
    }

    // ───────────── 색·파일 도구 ─────────────

    private JsonObject SetPalette(string tool, JsonObject? a)
    {
        _editor.RequireProject();
        var nodes = ReqArray(a, "colors");
        if (nodes.Count is < 1 or > 256) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPalette_A5313A3F06,nodes.Count));
        var colors = new List<Color32>(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
        {
            var text = AsString(nodes[i]) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPalette_FD99906145,i));
            colors.Add(ParseColor(text, $"colors[{i}]"));
        }
        _host.SetPalette(colors);
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetPalette_72B3137A75,tool,colors.Count));
    }

    private JsonObject SetColors(string tool, JsonObject? a)
    {
        _editor.RequireProject();
        var primary = OptColor(a, "primary");
        var secondary = OptColor(a, "secondary");
        if (primary is null && secondary is null) throw new ToolError(UiStrings.S_PixelTools_SetColors_6BD8E48BBD);
        _editor.SetColors(primary, secondary);
        var ctx = Ctx;
        return TextResult(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_SetColors_FAA64284B1,tool,ctx.Primary.ToHex(),ctx.Secondary.ToHex()));
    }

    private JsonObject NewProject(string tool, JsonObject? a)
    {
        int width = ReqInt(a, "width", 1, PixelImage.MaxSize), height = ReqInt(a, "height", 1, PixelImage.MaxSize);
        var fileName = OptString(a, "file_name");
        if (string.IsNullOrWhiteSpace(fileName)) fileName = null;
        Color32? background = OptColor(a, "background") is { A: > 0 } bg ? Paint(bg) : null;
        bool ok = _host.CreateProject(width, height, fileName?.Trim(), OptString(a, "title"), background, out var message);
        return TextResult($"{tool}: {message}", isError: !ok);
    }

    private JsonObject SetDocumentTitle(string tool, JsonObject? a)
    {
        _editor.RequireProject();
        bool ok = _host.SetDocumentTitle(ReqString(a, "title"), out var message);
        return TextResult($"{tool}: {message}", isError: !ok);
    }

    private JsonObject SaveProject(string tool)
    {
        _editor.RequireProject();
        bool ok = _editor.SaveProject(out var message);
        return TextResult($"{tool}: {message}", isError: !ok);
    }

    private JsonObject OpenFile(string tool, JsonObject? a)
    {
        var path = ReqString(a, "path").Trim();
        if (path.Length == 0) throw new ToolError(UiStrings.S_PixelTools_OpenFile_DED3780569);
        if (path == "~" || path.StartsWith("~/", StringComparison.Ordinal))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path.TrimStart('~').TrimStart('/'));
        else if (!Path.IsPathRooted(path) && _host.CurrentFolder is { } folder)
            path = Path.Combine(folder, path);
        bool ok = _host.OpenFile(path, out var message);
        return TextResult($"{tool}: {message}", isError: !ok);
    }
}
