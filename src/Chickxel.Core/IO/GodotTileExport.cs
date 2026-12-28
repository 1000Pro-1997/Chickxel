using System.Buffers.Binary;
using System.Drawing;
using System.Globalization;
using System.Text;
using Chickxel.Core.Localization;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.IO;

/// <summary>Godot 타일 파일 글: TileSet(<c>.tres</c>)마다 하나, 씬(<c>.tscn</c>, 타일셋만 내보내면 null).</summary>
public sealed record GodotTileFiles(IReadOnlyList<string> TileSets, string? Scene);

/// <summary>
/// Godot 4.3 이상(<c>TileMapLayer</c>) 타일 내보내기: TileSet 리소스(<c>.tres</c>)와 타일맵 씬(<c>.tscn</c>).
/// <list type="bullet">
/// <item>TileSet: 시트 한 장이 <c>TileSetAtlasSource</c> 하나(<c>texture_region_size</c> = 시트 칸, <c>margins</c>·<c>separation</c> = 시트 여백). 타일마다 아틀라스 좌표 = 시트 칸의 (열, 줄),
/// 그림 자리는 <c>texture_origin</c>, 그리는 차례의 기준선은 <c>y_sort_origin</c>, 움직이는 타일은 <c>animation_frame_*</c>. 큰 타일도 시트 칸 하나라 <c>size_in_atlas</c>는 늘 1이고
/// 차지 칸의 왼쪽 아래 칸에 놓는다.</item>
/// <item>씬: 타일맵 레이어마다 Node2D(자리 = 격자 원점, 숨김·불투명도), 그 아래 층마다 <c>TileMapLayer</c>(<c>tile_map_data</c>). 뒤집기·회전은 alternative 비트
/// (좌우 4096·상하 8192·전치 16384 — 시계 방향 90° = 전치 + 좌우). Godot는 칸 그림을 그 자리에서 뒤집으므로, 그렇게 해서는 같은 자리에 오지 않는 칸
/// (차지 칸 가운데에 맞지 않는 그림, 기준선이 뒤집히는 타일)은 그 뒤집기와 자리를 담은 alternative 타일(Id = 1~7)로 나간다.</item>
/// <item>그림이 제 칸 밖으로 나오는 타일이 있는 층은 <c>y_sort_enabled</c>로 Chickxel과 같은 차례(기준선 → 왼쪽부터)로 그린다. 위치로 그리는 타일셋의 세운 것 묶음은
/// <c>y_sort_enabled</c> Node2D 아래에 모아 층과 상관없이 기준선 차례로 섞인다.</item>
/// <item>자유 층: 층마다 Node2D, 타일마다 <c>Sprite2D</c>(움직이는 타일은 <c>AnimatedSprite2D</c>) — 시트 칸을 자른 <c>AtlasTexture</c>.</item>
/// </list>
/// </summary>
public static class GodotTileExport
{
    public const int FlipH = 1 << 12, FlipV = 1 << 13, Transpose = 1 << 14;

    /// <summary>
    /// 만들 TileSet들: 레이어가 쓰는 타일셋 목록(자리 차례)이 같으면 한 TileSet을 같이 쓴다. 레이어가 없으면(타일셋만 내보내기) 타일셋마다 하나.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Tileset>> TileSets(TileExportScene scene)
    {
        if (scene.Layers.Count == 0) return scene.Tilesets.Select(t => (IReadOnlyList<Tileset>)[t]).ToList();
        var list = new List<IReadOnlyList<Tileset>>();
        foreach (var layer in scene.Layers)
            if (!list.Any(l => l.SequenceEqual(layer.Sources))) list.Add(layer.Sources);
        return list;
    }

    /// <summary>alternative 비트(뒤집기·회전).</summary>
    internal static int Bits(TileTransform transform)
    {
        var (h, v, t) = TileExportMath.Flags(transform);
        return (h ? FlipH : 0) | (v ? FlipV : 0) | (t ? Transpose : 0);
    }

    private sealed record TileInfo(TileDef Def, TileSheet Sheet, TileSheetTile Tile, int Source, Point Origin, int YSort);

    private sealed record Alternative(TileTransform Transform, Point Origin, int YSort);

    /// <summary>TileSet 하나: 합친 타일셋의 타일마다 아틀라스 자리와, 맵이 쓴 alternative 타일.</summary>
    private sealed class TileSetPlan
    {
        public TileSetPlan(IReadOnlyList<Tileset> sources, Tileset combined, IReadOnlyDictionary<Tileset, TileSheetSet> sheets)
        {
            Sources = sources;
            Combined = combined;
            for (int slot = 0; slot < sources.Count; slot++)
            {
                if (sources[slot].CellSize != combined.CellSize || !sheets.TryGetValue(sources[slot], out var set)) continue;
                foreach (var sheet in set.Sheets)
                {
                    int id = Sheets.Count;
                    Sheets.Add(sheet);
                    foreach (var tile in sheet.Tiles)
                    {
                        // 합친 타일셋의 타일(층·그리기 묶음은 합친 것 기준)
                        if (combined.Find(TileSources.Global(slot, tile.Def.Id)) is not { } def) continue;
                        Tiles[def.Id] = new TileInfo(def, sheet, tile, id, OriginOf(tile.Slot, def.Height), LineOf(def) - AnchorCenterY(def.Height));
                    }
                }
            }
        }

        public IReadOnlyList<Tileset> Sources { get; }
        public Tileset Combined { get; }
        public List<TileSheet> Sheets { get; } = [];
        public Dictionary<int, TileInfo> Tiles { get; } = [];
        public SortedDictionary<(int Source, int Index, int Alt), Alternative> Alternatives { get; } = [];

        private int Cw => Combined.CellWidth;
        private int Ch => Combined.CellHeight;

        /// <summary>왼쪽 아래 칸(차지 칸 세로 <paramref name="footHeight"/>칸) 가운데의 y(차지 칸 위 기준 px, 홀수 칸은 내림 — 모든 타일이 같은 만큼 어긋나 차례는 같다).</summary>
        private int AnchorCenterY(int footHeight) => (footHeight - 1) * Ch + Ch / 2;

        /// <summary>시트 칸 가운데가 왼쪽 아래 칸 가운데에서 떨어진 거리의 반대(<c>texture_origin</c>).</summary>
        private Point OriginOf(Rectangle slot, int footHeight)
            => new((Cw - (2 * slot.X + slot.Width)) / 2, (2 * (footHeight - 1) * Ch + Ch - (2 * slot.Y + slot.Height)) / 2);

        /// <summary>돌리지 않은 타일의 기준선(차지 칸 위 기준 px): 위치로 그리는 타일셋은 타일의 기준선, 층 차례 타일셋은 차지 칸 아래.</summary>
        private int LineOf(TileDef def) => Combined.SortMode == TileSortMode.ByPosition && def.SortY is { } s ? s : def.Height * Ch;

        /// <summary>놓인 칸의 기준선(격자 원점 기준 px).</summary>
        public int Line(Point at, TileCell cell, bool free)
            => Combined.SortMode == TileSortMode.ByPosition
                ? Combined.SortLineAt(at, cell, free)
                : (free ? at.Y : at.Y * Ch) + Combined.Footprint(cell).Height * Ch;

        /// <summary>격자 칸 하나를 놓는다: Godot 칸 좌표, alternative 값(비트 또는 alternative 타일 Id), Godot가 그릴 때 쓰는 기준선.</summary>
        public (Point Anchor, int Alternative, int Line) Place(TileInfo info, Point at, TileCell cell)
        {
            var slot = info.Tile.Slot;
            var after = TileExportMath.SlotAfter(Combined, info.Def, slot, cell.Transform);
            int line = Line(at, cell, free: false);
            // 그 자리에서 뒤집기: 칸 가운데가 칸 크기의 배수만큼만 옮겨 가면 비트로 된다
            int dx = 2 * after.X + after.Width - (2 * slot.X + slot.Width), dy = 2 * after.Y + after.Height - (2 * slot.Y + slot.Height);
            if (dx % (2 * Cw) == 0 && dy % (2 * Ch) == 0)
            {
                var anchor = new Point(at.X + dx / (2 * Cw), at.Y + info.Def.Height - 1 + dy / (2 * Ch));
                if (anchor.Y * Ch + Ch / 2 + info.YSort == line) return (anchor, Bits(cell.Transform), line);
            }
            var foot = Combined.Footprint(cell);
            var corner = new Point(at.X, at.Y + foot.Height - 1);
            int alt = (int)cell.Transform & 7;
            Alternatives[(info.Source, info.Tile.Index, alt)] = new Alternative(cell.Transform, OriginOf(after, foot.Height), line - (corner.Y * Ch + Ch / 2));
            return (corner, alt, line);
        }
    }

    /// <summary>
    /// TileSet·씬 글을 만든다. <paramref name="sheets"/> = 타일셋마다 시트, <paramref name="imagePath"/> = 시트 그림의 전체 경로,
    /// <paramref name="tileSetPaths"/> = <see cref="TileSets"/> 차례의 <c>.tres</c> 전체 경로, <paramref name="scenePath"/> = <c>.tscn</c> 전체 경로(레이어가 없으면 쓰지 않음).
    /// 칸 좌표가 Godot의 한도(−32768~32767)를 넘으면 <see cref="InvalidOperationException"/>.
    /// </summary>
    public static GodotTileFiles Build(TileExportScene scene, IReadOnlyDictionary<Tileset, TileSheetSet> sheets, Func<TileSheet, string> imagePath,
        IReadOnlyList<string> tileSetPaths, string? scenePath)
    {
        var groups = TileSets(scene);
        var plans = new List<TileSetPlan>();
        foreach (var sources in groups)
        {
            var layer = scene.Layers.FirstOrDefault(l => l.Sources.SequenceEqual(sources));
            plans.Add(new TileSetPlan(sources, layer?.Tileset ?? sources[0], sheets));
        }
        string? sceneText = scene.Layers.Count > 0 && scenePath is not null ? Scene(scene, plans, imagePath, tileSetPaths, scenePath) : null;
        // 씬을 만들며 alternative 타일이 정해진 뒤에 TileSet을 쓴다
        var tileSets = plans.Select((p, i) => TileSet(p, imagePath, tileSetPaths[i])).ToList();
        return new GodotTileFiles(tileSets, sceneText);
    }

    private static string V2i(int x, int y) => FormattableString.Invariant($"Vector2i({x}, {y})");

    private static string F(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    private static string TileSet(TileSetPlan plan, Func<TileSheet, string> imagePath, string tresPath)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"[gd_resource type=\"TileSet\" load_steps={plan.Sheets.Count * 2 + 1} format=3]\n\n");
        for (int i = 0; i < plan.Sheets.Count; i++)
            sb.Append(CultureInfo.InvariantCulture,
                $"[ext_resource type=\"Texture2D\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tresPath, imagePath(plan.Sheets[i])))} id=\"{i + 1}\"]\n");
        if (plan.Sheets.Count > 0) sb.Append('\n');
        var byIndex = plan.Tiles.Values.GroupBy(t => t.Source).ToDictionary(g => g.Key, g => g.OrderBy(t => t.Tile.Index).ToList());
        for (int i = 0; i < plan.Sheets.Count; i++)
        {
            var sheet = plan.Sheets[i];
            sb.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"TileSetAtlasSource\" id=\"TileSetAtlasSource_{i}\"]\n");
            sb.Append(CultureInfo.InvariantCulture, $"texture = ExtResource(\"{i + 1}\")\n");
            if (sheet.Margin != 0) sb.Append("margins = ").Append(V2i(sheet.Margin, sheet.Margin)).Append('\n');
            if (sheet.Spacing != 0) sb.Append("separation = ").Append(V2i(sheet.Spacing, sheet.Spacing)).Append('\n');
            sb.Append("texture_region_size = ").Append(V2i(sheet.SlotSize.Width, sheet.SlotSize.Height)).Append('\n');
            foreach (var info in byIndex.GetValueOrDefault(i) ?? [])
            {
                var at = sheet.SlotCell(info.Tile.Index);
                string key = FormattableString.Invariant($"{at.X}:{at.Y}");
                if (info.Def.IsAnimated)
                {
                    double seconds = Math.Max(TileDef.MinFrameMs, info.Def.FrameMs) / 1000.0;
                    for (int f = 0; f < info.Def.FrameCount; f++)
                        sb.Append(CultureInfo.InvariantCulture, $"{key}/animation_frame_{f}/duration = {F(seconds)}\n");
                }
                void Tile(int alt, Point origin, int ySort)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt} = {alt}\n");
                    if (!origin.IsEmpty) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/texture_origin = {V2i(origin.X, origin.Y)}\n");
                    if (ySort != 0) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/y_sort_origin = {ySort}\n");
                }
                Tile(0, info.Origin, info.YSort);
                for (int alt = 1; alt < 8; alt++)
                {
                    if (!plan.Alternatives.TryGetValue((i, info.Tile.Index, alt), out var a)) continue;
                    var (h, v, t) = TileExportMath.Flags(a.Transform);
                    sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt} = {alt}\n");
                    if (h) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/flip_h = true\n");
                    if (v) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/flip_v = true\n");
                    if (t) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/transpose = true\n");
                    if (!a.Origin.IsEmpty) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/texture_origin = {V2i(a.Origin.X, a.Origin.Y)}\n");
                    if (a.YSort != 0) sb.Append(CultureInfo.InvariantCulture, $"{key}/{alt}/y_sort_origin = {a.YSort}\n");
                }
            }
            sb.Append('\n');
        }
        sb.Append("[resource]\n");
        sb.Append("tile_size = ").Append(V2i(plan.Combined.CellWidth, plan.Combined.CellHeight)).Append('\n');
        for (int i = 0; i < plan.Sheets.Count; i++)
            sb.Append(CultureInfo.InvariantCulture, $"sources/{i} = SubResource(\"TileSetAtlasSource_{i}\")\n");
        return sb.ToString();
    }

    private static readonly char[] BadNodeChars = ['.', ':', '@', '/', '"', '%'];

    /// <summary>노드 이름으로 정리(Godot가 못 쓰는 <c>. : @ / " %</c>와 제어 문자는 <c>_</c>, 비면 "Node")하고 형제 안에서 겹치지 않게 한다.</summary>
    private static string NodeName(HashSet<string> used, string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name) sb.Append(char.IsControl(ch) || Array.IndexOf(BadNodeChars, ch) >= 0 ? '_' : ch);
        var clean = sb.ToString().Trim();
        return ProjectExport.Unique(used, clean.Length == 0 ? "Node" : clean);
    }

    private static string Scene(TileExportScene scene, List<TileSetPlan> plans, Func<TileSheet, string> imagePath, IReadOnlyList<string> tileSetPaths, string tscnPath)
    {
        var ext = new StringBuilder();
        var sub = new StringBuilder();
        var nodes = new StringBuilder();
        int extCount = 0, subCount = 0;
        var tileSetIds = new Dictionary<TileSetPlan, int>();
        var textureIds = new Dictionary<TileSheet, int>();
        var atlasIds = new Dictionary<(TileSheet, int), string>();
        var frameIds = new Dictionary<(TileSheet, int), string>();

        int TileSetId(TileSetPlan plan)
        {
            if (tileSetIds.TryGetValue(plan, out int id)) return id;
            id = ++extCount;
            ext.Append(CultureInfo.InvariantCulture,
                $"[ext_resource type=\"TileSet\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscnPath, tileSetPaths[plans.IndexOf(plan)]))} id=\"{id}\"]\n");
            return tileSetIds[plan] = id;
        }
        int TextureId(TileSheet sheet)
        {
            if (textureIds.TryGetValue(sheet, out int id)) return id;
            id = ++extCount;
            ext.Append(CultureInfo.InvariantCulture,
                $"[ext_resource type=\"Texture2D\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscnPath, imagePath(sheet)))} id=\"{id}\"]\n");
            return textureIds[sheet] = id;
        }
        string Atlas(TileSheet sheet, int index)
        {
            if (atlasIds.TryGetValue((sheet, index), out var id)) return id;
            id = FormattableString.Invariant($"AtlasTexture_{atlasIds.Count}");
            var r = sheet.SlotRect(index);
            subCount++;
            sub.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"AtlasTexture\" id=\"{id}\"]\n");
            sub.Append(CultureInfo.InvariantCulture, $"atlas = ExtResource(\"{TextureId(sheet)}\")\n");
            sub.Append(CultureInfo.InvariantCulture, $"region = Rect2({r.X}, {r.Y}, {r.Width}, {r.Height})\n\n");
            return atlasIds[(sheet, index)] = id;
        }
        string Frames(TileSheet sheet, TileSheetTile tile)
        {
            if (frameIds.TryGetValue((sheet, tile.Index), out var id)) return id;
            var textures = Enumerable.Range(0, tile.Def.FrameCount).Select(f => Atlas(sheet, tile.Index + f)).ToList();
            id = FormattableString.Invariant($"SpriteFrames_{frameIds.Count}");
            subCount++;
            sub.Append(CultureInfo.InvariantCulture, $"[sub_resource type=\"SpriteFrames\" id=\"{id}\"]\n");
            sub.Append("animations = [{\n\"frames\": [");
            for (int f = 0; f < textures.Count; f++)
            {
                if (f > 0) sub.Append(", ");
                sub.Append(CultureInfo.InvariantCulture, $"{{\n\"duration\": 1.0,\n\"texture\": SubResource(\"{textures[f]}\")\n}}");
            }
            sub.Append(CultureInfo.InvariantCulture,
                $"],\n\"loop\": true,\n\"name\": &\"default\",\n\"speed\": {F(1000.0 / Math.Max(TileDef.MinFrameMs, tile.Def.FrameMs))}\n}}]\n\n");
            return frameIds[(sheet, tile.Index)] = id;
        }

        var rootUsed = new HashSet<string>(StringComparer.Ordinal);
        string rootName = NodeName(rootUsed, Path.GetFileNameWithoutExtension(tscnPath));
        nodes.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(rootName)} type=\"Node2D\"]\n");
        nodes.Append("texture_filter = 1\n");
        var layerUsed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in scene.Layers)
        {
            var plan = plans.First(p => p.Sources.SequenceEqual(layer.Sources));
            var ts = layer.Tileset;
            string layerName = NodeName(layerUsed, layer.Name);
            nodes.Append(CultureInfo.InvariantCulture, $"\n[node name={ProjectExport.GodotString(layerName)} type=\"Node2D\" parent=\".\"]\n");
            if (!layer.Visible) nodes.Append("visible = false\n");
            if (layer.Opacity != 255) nodes.Append(CultureInfo.InvariantCulture, $"modulate = Color(1, 1, 1, {F(layer.Opacity / 255.0)})\n");
            if (!layer.Origin.IsEmpty) nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({layer.Origin.X}, {layer.Origin.Y})\n");
            var used = new HashSet<string>(StringComparer.Ordinal);
            string? sortedName = null;
            var sortedUsed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in layer.Parts)
            {
                // 세운 것 묶음은 기준선 차례로 섞이게 y_sort_enabled 부모 하나에 모은다
                string parent = layerName;
                var siblings = used;
                if (part.YSort)
                {
                    if (sortedName is null)
                    {
                        sortedName = NodeName(used, DomainStrings.Tile_PartSorted);
                        nodes.Append(CultureInfo.InvariantCulture, $"\n[node name={ProjectExport.GodotString(sortedName)} type=\"Node2D\" parent={ProjectExport.GodotString(layerName)}]\n");
                        nodes.Append("y_sort_enabled = true\n");
                    }
                    parent = layerName + "/" + sortedName;
                    siblings = sortedUsed;
                }
                if (part.Free)
                {
                    string name = NodeName(siblings, part.Name);
                    nodes.Append(CultureInfo.InvariantCulture, $"\n[node name={ProjectExport.GodotString(name)} type=\"Node2D\" parent={ProjectExport.GodotString(parent)}]\n");
                    if (!part.Visible) nodes.Append("visible = false\n");
                    if (part.YSort) nodes.Append("y_sort_enabled = true\n");
                    var spriteUsed = new HashSet<string>(StringComparer.Ordinal);
                    int n = 0;
                    foreach (var c in part.Cells)
                    {
                        if (!plan.Tiles.TryGetValue(c.Cell.Tile, out var info)) continue;
                        var t = c.Cell.Transform;
                        var dest = TileExportMath.SlotAfter(ts, info.Def, info.Tile.Slot, t);
                        dest.Offset(TileExportMath.PixelAt(ts, c.At, free: true));
                        double cx = dest.X + dest.Width / 2.0, cy = dest.Y + dest.Height / 2.0;
                        bool rotated = (t & TileTransform.Rotate90) != 0, fx = (t & TileTransform.FlipX) != 0, fy = (t & TileTransform.FlipY) != 0;
                        string spriteName = NodeName(spriteUsed, FormattableString.Invariant($"{(info.Def.Name.Length > 0 ? info.Def.Name : "Tile")}_{++n}"));
                        nodes.Append(CultureInfo.InvariantCulture,
                            $"\n[node name={ProjectExport.GodotString(spriteName)} type=\"{(info.Def.IsAnimated ? "AnimatedSprite2D" : "Sprite2D")}\" parent={ProjectExport.GodotString(parent + "/" + name)}]\n");
                        // 세운 것은 노드 자리의 y가 기준선이 되게 하고 그림은 offset으로 제자리에(offset은 돌리기 전 좌표)
                        double py = part.YSort ? plan.Line(c.At, c.Cell, free: true) : cy, shift = cy - py;
                        nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({F(cx)}, {F(py)})\n");
                        if (rotated) nodes.Append("rotation = 1.5707964\n");
                        if (info.Def.IsAnimated)
                        {
                            nodes.Append(CultureInfo.InvariantCulture, $"sprite_frames = SubResource(\"{Frames(info.Sheet, info.Tile)}\")\n");
                            nodes.Append("autoplay = \"default\"\n");
                        }
                        else nodes.Append(CultureInfo.InvariantCulture, $"texture = SubResource(\"{Atlas(info.Sheet, info.Tile.Index)}\")\n");
                        if (shift != 0) nodes.Append(CultureInfo.InvariantCulture, $"offset = Vector2({F(rotated ? shift : 0)}, {F(rotated ? 0 : shift)})\n");
                        // 돌린 뒤 뒤집기 = (상하 → 좌우, 좌우 → 상하로) 뒤집은 뒤 돌리기
                        if (rotated ? fy : fx) nodes.Append("flip_h = true\n");
                        if (rotated ? fx : fy) nodes.Append("flip_v = true\n");
                    }
                    continue;
                }

                var placed = new List<TilePlaced<(TileInfo Info, int Alternative)>>();
                bool overflow = false;
                foreach (var c in part.Cells)
                {
                    if (!plan.Tiles.TryGetValue(c.Cell.Tile, out var info) || ts.PlacementAt(part.Floor, c.At, c.Cell) is not { } image) continue;
                    var (anchor, alt, line) = plan.Place(info, c.At, c.Cell);
                    if (anchor.X is < short.MinValue or > short.MaxValue || anchor.Y is < short.MinValue or > short.MaxValue)
                        throw new InvalidOperationException(DomainStrings.FormatTileExport_GodotRange(layer: layer.Name));
                    overflow |= !new Rectangle(anchor.X * ts.CellWidth, anchor.Y * ts.CellHeight, ts.CellWidth, ts.CellHeight).Contains(image.Rect);
                    placed.Add(new TilePlaced<(TileInfo, int)>
                    {
                        Cell = c, Def = info.Def, Anchor = anchor, ImageRect = image.Rect, OrderA = line, OrderB = anchor.X, OrderC = anchor.Y, Data = (info, alt),
                    });
                }
                var split = TileExportMath.Split(ts, placed);
                for (int i = 0; i < split.Count; i++)
                {
                    string name = NodeName(siblings, TileExportMath.SplitName(part.Name, i));
                    nodes.Append(CultureInfo.InvariantCulture, $"\n[node name={ProjectExport.GodotString(name)} type=\"TileMapLayer\" parent={ProjectExport.GodotString(parent)}]\n");
                    if (!part.Visible) nodes.Append("visible = false\n");
                    if (part.YSort || overflow) nodes.Append("y_sort_enabled = true\n");
                    var cells = new SortedDictionary<(int Y, int X), (TileInfo Info, int Alternative)>();
                    foreach (var p in split[i]) cells[(p.Anchor.Y, p.Anchor.X)] = p.Data;
                    var data = new byte[2 + cells.Count * 12];
                    int o = 2;
                    foreach (var ((y, x), (info, alt)) in cells)
                    {
                        var at = info.Sheet.SlotCell(info.Tile.Index);
                        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(o), (short)x);
                        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(o + 2), (short)y);
                        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(o + 4), (ushort)info.Source);
                        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(o + 6), (ushort)at.X);
                        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(o + 8), (ushort)at.Y);
                        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(o + 10), (ushort)alt);
                        o += 12;
                    }
                    nodes.Append(CultureInfo.InvariantCulture, $"tile_map_data = PackedByteArray(\"{Convert.ToBase64String(data)}\")\n");
                    nodes.Append(CultureInfo.InvariantCulture, $"tile_set = ExtResource(\"{TileSetId(plan)}\")\n");
                }
            }
        }

        var head = new StringBuilder();
        head.Append(CultureInfo.InvariantCulture, $"[gd_scene load_steps={extCount + subCount + 1} format=3]\n\n");
        head.Append(ext);
        if (extCount > 0) head.Append('\n');
        return head.Append(sub).Append(nodes).ToString();
    }
}
