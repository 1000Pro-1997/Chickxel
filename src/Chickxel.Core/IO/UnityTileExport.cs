using System.Drawing;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.IO;

/// <summary>
/// Unity 타일 내보내기(Unity 6 기준 — 2D Tilemap 모듈): 타일 시트 <c>.meta</c>(스프라이트), 타일 에셋(<c>.asset</c>), Grid·Tilemap 프리팹(<c>.prefab</c>).
/// <list type="bullet">
/// <item>시트 <c>.meta</c>: 시트 칸마다 스프라이트(<c>{타일셋}_{타일 Id}</c>, 움직이는 타일의 그림은 <c>_{차례}</c>). 피벗 = 차지 칸의 왼쪽 아래 칸 가운데
/// (그림이 칸보다 크거나 어긋나 있으면 0~1 밖일 수 있음) — Tilemap이 스프라이트를 칸 가운데에 놓으므로 그림이 Chickxel과 같은 자리에 온다.</item>
/// <item>타일 에셋: 타일셋마다 파일 하나에 타일마다 오브젝트 하나(내장 <c>UnityEngine.Tilemaps.Tile</c>, fileID = 타일 Id에서 계산 — 다시 내보내도 같음).
/// 움직이는 타일은 2D Tilemap Extras의 <c>AnimatedTile</c>(<see cref="AnimatedTileScriptGuid"/>). 내보내는 폴더가 Unity 프로젝트 안인데 그 패키지가 없으면
/// 첫 그림만 쓰는 보통 <c>Tile</c>로 낸다(스크립트 없음 오류가 나지 않게 — 패키지를 넣고 다시 내보내면 같은 fileID의 AnimatedTile로 바뀜).</item>
/// <item>프리팹: 맨 위 오브젝트(자리 = 캔버스 피벗) 아래 타일맵 레이어마다 Grid 오브젝트(자리 = 격자 원점, 칸 크기 = 칸 px ÷ PPU), 그 아래 층마다 Tilemap + TilemapRenderer.
/// 칸 (x, y) → Unity 칸 (x, −y − 1), 뒤집기·회전은 칸의 변환 행렬(시계 방향 90° → 좌우 → 상하), 큰 타일은 차지 칸의 왼쪽 아래 칸.
/// 정렬 순서(Order in Layer)는 아래 → 위로 0, 1, 2 …, 한 Tilemap 안에서는 위 줄 → 아래 줄, 왼쪽 → 오른쪽 차례(<see cref="SortOrderTopLeft"/>).
/// Unity는 텍스처가 다른 타일끼리는 그 차례를 지키지 않으므로, 서로 겹치는 다른 시트의 타일은 Tilemap을 나눈다(<c>{층} 2</c> …).
/// 모드는 Chunk, 위치로 그리는 타일셋의 세운 것 묶음만 Individual.
/// 자유 층은 오브젝트 아래 타일마다 SpriteRenderer(그리는 차례대로 정렬 순서).</item>
/// </list>
/// </summary>
public static class UnityTileExport
{
    /// <summary>2D Tilemap Extras(com.unity.2d.tilemap.extras) <c>AnimatedTile.cs</c>의 guid(6.0.1에서 확인 — 패키지 안 <c>.meta</c>에 고정).</summary>
    public const string AnimatedTileScriptGuid = "13b75c95f34a00d4e8c04f76b73312e6";

    public const string TilemapExtrasPackage = "com.unity.2d.tilemap.extras";

    /// <summary>내장 <c>UnityEngine.Tilemaps.Tile</c> 스크립트 참조.</summary>
    private const string TileScript = "{fileID: 13312, guid: 0000000000000000e000000000000000, type: 0}";

    /// <summary>TilemapRenderer.SortOrder.TopLeft.</summary>
    public const int SortOrderTopLeft = 2;

    /// <summary>TilemapRenderer.Mode.Chunk(기본 — 묶어서 그림).</summary>
    public const int ModeChunk = 0;

    /// <summary>
    /// TilemapRenderer.Mode.Individual(타일마다 따로 정렬): 위치로 그리는 타일셋의 세운 것 묶음에 쓴다 — 같은 정렬 순서의 캐릭터 스프라이트와 타일이 y로 앞뒤가 갈리게
    /// (프로젝트의 Transparency Sort Axis가 (0, 1, 0)일 때).
    /// </summary>
    public const int ModeIndividual = 1;

    /// <summary>보통 타일의 칸 플래그(LockColor + 내부 비트 — Unity가 쓴 값 그대로), 움직이는 타일은 0.</summary>
    private const uint StaticTileFlags = 0x40000001;

    /// <summary>타일 에셋 안 타일 오브젝트의 fileID(타일 Id에서 계산).</summary>
    public static long TileFileId(int tileId) => UnityAssetWriter.Id("tile", tileId.ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// 움직이는 타일을 AnimatedTile로 낼지: 폴더가 Unity 프로젝트 밖이면 낸다(패키지가 있다고 봄), 안이면 <c>Packages/manifest.json</c>에
    /// 2D Tilemap Extras(또는 그것을 담은 2D 기능 묶음 <c>com.unity.feature.2d</c>)가 있을 때만.
    /// </summary>
    public static bool UsesAnimatedTile(string path)
    {
        if (UnityProjectLocator.FindProjectRoot(path) is not { } root) return true;
        var manifest = Path.Combine(root, "Packages", "manifest.json");
        try
        {
            if (!File.Exists(manifest)) return true;
            var text = File.ReadAllText(manifest);
            return text.Contains("\"" + TilemapExtrasPackage + "\"", StringComparison.Ordinal) || text.Contains("\"com.unity.feature.2d\"", StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return true;
        }
    }

    /// <summary>시트 스프라이트 이름: <c>{타일셋}_{타일 Id}</c>, 움직이는 타일은 그림마다 <c>_{차례}</c>.</summary>
    public static string SpriteName(string tileset, TileDef def, int frame)
        => def.IsAnimated ? FormattableString.Invariant($"{tileset}_{def.Id}_{frame}") : FormattableString.Invariant($"{tileset}_{def.Id}");

    /// <summary>시트 칸의 피벗: 차지 칸의 왼쪽 아래 칸 가운데(칸 기준 0~1, 아래 왼쪽 원점 — 밖일 수 있음).</summary>
    public static Pivot PivotOf(Tileset tileset, TileSheetTile tile)
    {
        float px = tileset.CellWidth / 2f - tile.Slot.X;
        float py = (tile.Def.Height - 1) * tileset.CellHeight + tileset.CellHeight / 2f - tile.Slot.Y;
        return new Pivot(px / tile.Slot.Width, 1f - py / tile.Slot.Height);
    }

    /// <summary>타일 시트의 스프라이트 문서(Multiple, 칸마다 스프라이트·피벗).</summary>
    public static Document SheetDocument(TileSheet sheet, string tilesetName, SpriteSettings sprite)
    {
        var doc = new Document(sheet.Image);
        doc.Sprite.CopyFrom(sprite);
        doc.Sprite.Mode = SpriteMode.Multiple;
        doc.Sprite.Border = default;
        doc.Grid = new GridSettings { CellW = sheet.SlotSize.Width, CellH = sheet.SlotSize.Height, PadX = sheet.Spacing, PadY = sheet.Spacing };
        foreach (var tile in sheet.Tiles)
        {
            var pivot = PivotOf(sheet.Tileset, tile);
            for (int f = 0; f < tile.Def.FrameCount; f++)
                doc.Slices.Add(new Slice(SpriteName(tilesetName, tile.Def, f), sheet.SlotRect(tile.Index + f), pivot));
        }
        doc.IsDirty = false;
        return doc;
    }

    /// <summary>
    /// 뒤집고 돌린 타일의 피벗(차지 칸의 왼쪽 아래 칸 가운데였던 점)이 가는 자리 × 2(뒤집고 돌린 차지 칸 왼쪽 위 기준 px의 두 배 — 반 픽셀을 정수로).
    /// </summary>
    internal static Point PivotAfter2(Tileset tileset, TileDef def, TileTransform transform)
    {
        var box = TileExportMath.Box(tileset, def);
        var p = new Rectangle(tileset.CellWidth, 2 * (def.Height - 1) * tileset.CellHeight + tileset.CellHeight, 0, 0);
        return transform.ApplyToRect(p, new Size(box.Width * 2, box.Height * 2)).Rect.Location;
    }

    /// <summary>
    /// 격자 칸 하나를 Unity 칸에 놓는다: Unity 칸 좌표(y 위로)와, 피벗이 그 칸 가운데에서 벗어난 만큼(px, x 오른쪽·y 위로 — 칸의 변환 행렬에 넣는 이동).
    /// </summary>
    internal static (Point Cell, PointF Shift) Place(Tileset tileset, TileDef def, Point at, TileTransform transform)
    {
        int cw = tileset.CellWidth, ch = tileset.CellHeight;
        var p = PivotAfter2(tileset, def, transform);
        int x2 = 2 * at.X * cw + p.X, y2 = 2 * at.Y * ch + p.Y;
        int cx = TileExportMath.FloorDiv(x2, 2 * cw), cy = TileExportMath.FloorDiv(y2, 2 * ch);
        return (new Point(cx, -cy - 1), new PointF((x2 - (2 * cx * cw + cw)) / 2f, -(y2 - (2 * cy * ch + ch)) / 2f));
    }

    private sealed record TileRef(long FileId, string Guid, bool Animated, IReadOnlyList<SpriteLibraryAssetWriter.SpriteRef> Sprites, float Speed);

    private sealed record UnityCell(TileRef Tile, TileTransform Transform, PointF Shift);

    /// <summary>
    /// 시트 PNG·<c>.meta</c>, 타일 에셋, (레이어가 있고 <paramref name="prefabPath"/>가 있으면) 프리팹을 쓴다. guid는 이미 있는 <c>.meta</c>의 것을 그대로 쓰고,
    /// 스프라이트 internalID는 이름으로, 타일·오브젝트 fileID는 Id·경로에서 계산해 다시 내보내도 같다. 내용이 같은 파일은 다시 쓰지 않는다.
    /// </summary>
    internal static List<ExportResult> Write(TileExportScene scene, IReadOnlyDictionary<Tileset, TileSheetSet> sheets,
        IReadOnlyList<(Tileset Tileset, string Name, IReadOnlyList<string> Images, string Asset)> files, string? prefabPath, SpriteSettings sprite)
    {
        var results = new List<ExportResult>();
        var tiles = new Dictionary<(Tileset, int), TileRef>();
        foreach (var (tileset, name, images, asset) in files)
        {
            var set = sheets[tileset];
            var spriteName = ProjectExport.CleanSpriteName(name);
            var sprites = new Dictionary<string, SpriteLibraryAssetWriter.SpriteRef>(StringComparer.Ordinal);
            for (int i = 0; i < set.Sheets.Count; i++)
            {
                ProjectExport.WritePngIfChanged(images[i], set.Sheets[i].Image);
                var metaPath = UnityMeta.GetMetaPath(images[i]);
                UnityAssetWriter.WriteIfChanged(metaPath, UnityMeta.Generate(SheetDocument(set.Sheets[i], spriteName, sprite), UnityMeta.TryRead(metaPath)));
                foreach (var (key, value) in ProjectExport.SpriteRefs(images[i])) sprites.TryAdd(key, value);
            }
            bool animatedTiles = UsesAnimatedTile(asset);
            var defs = set.Sheets.SelectMany(s => s.Tiles).Select(t => t.Def).OrderBy(d => d.Id).ToList();
            long main = defs.Count > 0 ? TileFileId(defs[0].Id) : 11400000;
            string guid = EnsureAssetMeta(asset, main);
            var sb = new StringBuilder("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            foreach (var def in defs)
            {
                var frames = Enumerable.Range(0, def.FrameCount).Select(f => sprites.GetValueOrDefault(SpriteName(spriteName, def, f)) ?? new SpriteLibraryAssetWriter.SpriteRef(0, "")).ToList();
                bool animated = def.IsAnimated && animatedTiles;
                float speed = 1000f / Math.Max(TileDef.MinFrameMs, def.FrameMs);
                long id = TileFileId(def.Id);
                string tileName = def.Name.Length > 0 ? ProjectExport.CleanSpriteName(def.Name) : FormattableString.Invariant($"{spriteName}_{def.Id}");
                AppendTile(sb, id, tileName, animated, frames, speed);
                tiles[(tileset, def.Id)] = new TileRef(id, guid, animated, animated ? frames : [frames[0]], speed);
            }
            UnityAssetWriter.WriteIfChanged(asset, sb.ToString());
            results.Add(new ExportResult(asset, false, defs.Count));
            for (int i = 0; i < set.Sheets.Count; i++) results.Add(new ExportResult(images[i], true, set.Sheets[i].Tiles.Sum(t => t.Def.FrameCount)));
        }

        if (prefabPath is null || scene.Layers.Count == 0) return results;
        UnityAssetWriter.EnsureMeta(prefabPath, UnityAssetWriter.PrefabMeta);
        UnityAssetWriter.WriteIfChanged(prefabPath, Prefab(scene, sheets, tiles, Path.GetFileNameWithoutExtension(prefabPath), ProjectExport.SpriteMaterial(prefabPath), sprite));
        results.Insert(0, new ExportResult(prefabPath, false, scene.Layers.Sum(l => l.Parts.Sum(p => p.Cells.Count))));
        return results;
    }

    private static readonly Regex MainObjectLine = new(@"(?m)^(\s*mainObjectFileID:\s*)-?\d+", RegexOptions.CultureInvariant);

    /// <summary>타일 에셋 <c>.meta</c>: 없으면 새 guid로 만들고, 있으면 guid는 그대로 두고 대표 오브젝트(첫 타일)만 맞춘다.</summary>
    private static string EnsureAssetMeta(string asset, long main)
    {
        string guid = UnityAssetWriter.EnsureMeta(asset, g => UnityAssetWriter.NativeMeta(g, main));
        var metaPath = UnityMeta.GetMetaPath(asset);
        var text = File.ReadAllText(metaPath);
        var fixedText = MainObjectLine.Replace(text, m => m.Groups[1].Value + main.ToString(CultureInfo.InvariantCulture), 1);
        if (fixedText != text) AtomicFile.WriteText(metaPath, fixedText);
        return guid;
    }

    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);

    private static string F(float v) => MathF.Abs(v) < 1e-7f ? "0" : v.ToString("0.#######", CultureInfo.InvariantCulture);

    private static string Ref(SpriteLibraryAssetWriter.SpriteRef sprite)
        => sprite.Guid.Length == 0 ? "{fileID: 0}" : $"{{fileID: {N(sprite.FileId)}, guid: {sprite.Guid}, type: 3}}";

    private static void AppendMatrix(StringBuilder sb, string indent, float e00, float e01, float e03, float e10, float e11, float e13)
    {
        void L(string s) => sb.Append(indent).Append(s).Append('\n');
        L($"e00: {F(e00)}");
        L($"e01: {F(e01)}");
        L("e02: 0");
        L($"e03: {F(e03)}");
        L($"e10: {F(e10)}");
        L($"e11: {F(e11)}");
        L("e12: 0");
        L($"e13: {F(e13)}");
        L("e20: 0");
        L("e21: 0");
        L("e22: 1");
        L("e23: 0");
        L("e30: 0");
        L("e31: 0");
        L("e32: 0");
        L("e33: 1");
    }

    private static void AppendTile(StringBuilder sb, long id, string name, bool animated, IReadOnlyList<SpriteLibraryAssetWriter.SpriteRef> frames, float speed)
    {
        void L(string s) => sb.Append(s).Append('\n');
        L($"--- !u!114 &{N(id)}");
        L("MonoBehaviour:");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L("  m_GameObject: {fileID: 0}");
        L("  m_Enabled: 1");
        L("  m_EditorHideFlags: 0");
        if (animated)
        {
            L($"  m_Script: {{fileID: 11500000, guid: {AnimatedTileScriptGuid}, type: 3}}");
            L($"  m_Name: {MiniYaml.QuoteIfNeeded(name)}");
            L("  m_EditorClassIdentifier: Unity.2D.Tilemap.Extras::UnityEngine.Tilemaps.AnimatedTile");
            L("  m_AnimatedSprites:");
            foreach (var f in frames) L($"  - {Ref(f)}");
            L($"  m_MinSpeed: {F(speed)}");
            L($"  m_MaxSpeed: {F(speed)}");
            L("  m_AnimationStartTime: 0");
            L("  m_AnimationStartFrame: 0");
            L("  m_TileColliderType: 0");
            L("  m_TileAnimationFlags: 0");
            return;
        }
        L($"  m_Script: {TileScript}");
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(name)}");
        L("  m_EditorClassIdentifier: UnityEngine.dll::UnityEngine.Tilemaps.Tile");
        L($"  m_Sprite: {Ref(frames[0])}");
        L("  m_Color: {r: 1, g: 1, b: 1, a: 1}");
        L("  m_Transform:");
        AppendMatrix(sb, "    ", 1, 0, 0, 0, 1, 0);
        L("  m_InstancedGameObject: {fileID: 0}");
        L("  m_Flags: 1");
        L("  m_ColliderType: 0");
    }

    /// <summary>칸의 변환 행렬 값(시계 방향 90° → 좌우 → 상하, Unity는 y가 위): (e00, e01, e10, e11).</summary>
    internal static (float E00, float E01, float E10, float E11) Matrix(TileTransform t)
    {
        float sx = (t & TileTransform.FlipX) != 0 ? -1 : 1, sy = (t & TileTransform.FlipY) != 0 ? -1 : 1;
        return (t & TileTransform.Rotate90) != 0 ? (0, sx, -sy, 0) : (sx, 0, 0, sy);
    }

    private static string Prefab(TileExportScene scene, IReadOnlyDictionary<Tileset, TileSheetSet> sheets, Dictionary<(Tileset, int), TileRef> tiles,
        string name, string material, SpriteSettings sprite)
    {
        float ppu = sprite.PixelsPerUnit;
        var (pivotX, pivotY) = sprite.DefaultPivot.ToLocalPixel(scene.Canvas.Width, scene.Canvas.Height);
        int order = 0;
        var layerNodes = new List<UnityAssetWriter.Node>();
        var layerUsed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in scene.Layers)
        {
            var ts = layer.Tileset;
            float alpha = layer.Opacity / 255f;
            var children = new List<UnityAssetWriter.Node>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in TileExportMath.MergeSorted(layer))
            {
                if (part.Free)
                {
                    var spriteNodes = new List<UnityAssetWriter.Node>();
                    var spriteUsed = new HashSet<string>(StringComparer.Ordinal);
                    int n = 0;
                    foreach (var c in part.Cells)
                    {
                        if (ts.Find(c.Cell.Tile) is not { } def || layer.SourceOf(c.Cell.Tile) is not { } source || !tiles.TryGetValue((source.Source, source.Id), out var tile)) continue;
                        var t = c.Cell.Transform;
                        var p = PivotAfter2(ts, def, t);
                        bool rotated = (t & TileTransform.Rotate90) != 0, fx = (t & TileTransform.FlipX) != 0, fy = (t & TileTransform.FlipY) != 0;
                        string spriteName = ProjectExport.Unique(spriteUsed, FormattableString.Invariant($"{(def.Name.Length > 0 ? ProjectExport.CleanSpriteName(def.Name) : "Tile")}_{++n}"));
                        // 돌린 뒤 뒤집기 = (상하 → 좌우, 좌우 → 상하로) 뒤집은 뒤 돌리기. 움직이는 타일은 첫 그림.
                        spriteNodes.Add(new UnityAssetWriter.Node(spriteName, true, (c.At.X + p.X / 2f) / ppu, -(c.At.Y + p.Y / 2f) / ppu, true, tile.Sprites[0], order++, [],
                            Rotation: rotated ? new Quaternion(0, 0, -0.70710677f, 0.70710677f) : null, EulerHint: rotated ? new Vector3(0, 0, -90) : null,
                            ScaleX: (rotated ? fy : fx) ? -1 : 1, ScaleY: (rotated ? fx : fy) ? -1 : 1, Alpha: alpha));
                    }
                    children.Add(new UnityAssetWriter.Node(ProjectExport.Unique(used, ProjectExport.CleanSpriteName(part.Name)), part.Visible, 0, 0, false, null, 0, spriteNodes));
                    continue;
                }

                var placed = new List<TilePlaced<UnityCell>>();
                foreach (var c in part.Cells)
                {
                    if (ts.Find(c.Cell.Tile) is not { } def || layer.SourceOf(c.Cell.Tile) is not { } source || !tiles.TryGetValue((source.Source, source.Id), out var tile)
                        || ts.PlacementAt(part.Floor, c.At, c.Cell) is not { } image) continue;
                    var (cell, shift) = Place(ts, def, c.At, c.Cell.Transform);
                    // 한 Tilemap 안에서 Unity가 그리는 차례(SortOrder.TopLeft): 위 줄 먼저, 같은 줄은 왼쪽 먼저 — 같은 텍스처(시트)의 타일끼리만.
                    // 텍스처가 다른 타일은 위치가 아니라 텍스처 묶음 차례로 그려지므로(Unity 6000.3에서 확인) 겹치면 다른 Tilemap으로 나눈다(Batch)
                    placed.Add(new TilePlaced<UnityCell>
                    {
                        Cell = c, Def = def, Anchor = cell, ImageRect = image.Rect, OrderA = -cell.Y, OrderB = cell.X, Batch = tile.Sprites[0].Guid, Data = new UnityCell(tile, c.Cell.Transform, shift),
                    });
                }
                var split = TileExportMath.Split(ts, placed);
                for (int i = 0; i < split.Count; i++)
                {
                    var components = new[]
                    {
                        new UnityAssetWriter.Component("tilemap", 1839735485, "Tilemap", TilemapBody(split[i], alpha, ppu)),
                        new UnityAssetWriter.Component("tilemaprenderer", 483693784, "TilemapRenderer", RendererBody(material, order++, part.YSort ? ModeIndividual : ModeChunk)),
                    };
                    children.Add(new UnityAssetWriter.Node(ProjectExport.Unique(used, ProjectExport.CleanSpriteName(TileExportMath.SplitName(part.Name, i))), part.Visible, 0, 0, false, null, 0, [],
                        Components: components));
                }
            }
            var grid = new UnityAssetWriter.Component("grid", 156049354, "Grid",
                "  m_Enabled: 1\n" +
                $"  m_CellSize: {{x: {F(ts.CellWidth / ppu)}, y: {F(ts.CellHeight / ppu)}, z: 0}}\n" +
                "  m_CellGap: {x: 0, y: 0, z: 0}\n" +
                "  m_CellLayout: 0\n" +
                "  m_CellSwizzle: 0\n");
            layerNodes.Add(new UnityAssetWriter.Node(ProjectExport.Unique(layerUsed, ProjectExport.CleanSpriteName(layer.Name)), layer.Visible,
                (layer.Origin.X - pivotX) / ppu, -(layer.Origin.Y - pivotY) / ppu, false, null, 0, children, Components: [grid]));
        }
        return UnityAssetWriter.GeneratePrefab(new UnityAssetWriter.Node(ProjectExport.CleanSpriteName(name), true, 0, 0, false, null, 0, layerNodes), material, null);
    }

    private static string TilemapBody(List<TilePlaced<UnityCell>> cells, float alpha, float ppu)
    {
        var sb = new StringBuilder();
        void L(string s) => sb.Append(s).Append('\n');
        var tileIndex = new Dictionary<TileRef, int>();
        var tileCount = new List<(TileRef Tile, int Count)>();
        var spriteIndex = new Dictionary<SpriteLibraryAssetWriter.SpriteRef, int>();
        var spriteCount = new List<(SpriteLibraryAssetWriter.SpriteRef Sprite, int Count)>();
        var matrixIndex = new Dictionary<(TileTransform, PointF), int>();
        var matrixCount = new List<((TileTransform Transform, PointF Shift) Matrix, int Count)>();
        int Index<T>(Dictionary<T, int> index, List<(T, int)> counts, T key) where T : notnull
        {
            if (!index.TryGetValue(key, out int i))
            {
                index[key] = i = counts.Count;
                counts.Add((key, 0));
            }
            counts[i] = (counts[i].Item1, counts[i].Item2 + 1);
            return i;
        }
        // 바꾸지 않은 칸의 행렬이 늘 0번(Unity가 쓰는 꼴)
        Index(matrixIndex, matrixCount, (TileTransform.None, PointF.Empty));
        matrixCount[0] = (matrixCount[0].Matrix, 0);

        var sorted = cells.OrderBy(c => c.Anchor.Y).ThenBy(c => c.Anchor.X).ToList();
        L("  m_Enabled: 1");
        L("  m_Tiles:");
        foreach (var c in sorted)
        {
            var d = c.Data;
            // 칸의 스프라이트: 보통 타일은 그 그림, AnimatedTile은 마지막 그림(패키지의 GetTileData와 같게)
            var shown = d.Tile.Sprites[^1];
            L($"  - first: {{x: {N(c.Anchor.X)}, y: {N(c.Anchor.Y)}, z: 0}}");
            L("    second:");
            L("      serializedVersion: 2");
            L($"      m_TileIndex: {N(Index(tileIndex, tileCount, d.Tile))}");
            L($"      m_TileSpriteIndex: {N(Index(spriteIndex, spriteCount, shown))}");
            L($"      m_TileMatrixIndex: {N(Index(matrixIndex, matrixCount, (d.Transform, d.Shift)))}");
            L("      m_TileColorIndex: 0");
            L("      m_TileObjectToInstantiateIndex: 65535");
            L("      dummyAlignment: 0");
            L($"      m_AllTileFlags: {(d.Tile.Animated ? "0" : StaticTileFlags.ToString(CultureInfo.InvariantCulture))}");
        }
        var animated = sorted.Where(c => c.Data.Tile.Animated).ToList();
        if (animated.Count == 0) L("  m_AnimatedTiles: {}");
        else
        {
            L("  m_AnimatedTiles:");
            foreach (var c in animated)
            {
                L($"  - first: {{x: {N(c.Anchor.X)}, y: {N(c.Anchor.Y)}, z: 0}}");
                L("    second:");
                L("      serializedVersion: 2");
                L("      m_AnimatedSprites:");
                foreach (var s in c.Data.Tile.Sprites) L($"      - {Ref(s)}");
                L($"      m_AnimationSpeed: {F(c.Data.Tile.Speed)}");
                L("      m_AnimationTimeOffset: 0");
                L("      m_Flags: 0");
            }
        }
        L("  m_TileAssetArray:");
        foreach (var (tile, count) in tileCount)
        {
            L($"  - m_RefCount: {N(count)}");
            L($"    m_Data: {{fileID: {N(tile.FileId)}, guid: {tile.Guid}, type: 2}}");
        }
        L("  m_TileSpriteArray:");
        foreach (var (s, count) in spriteCount)
        {
            L($"  - m_RefCount: {N(count)}");
            L($"    m_Data: {Ref(s)}");
        }
        L("  m_TileMatrixArray:");
        foreach (var ((transform, shift), count) in matrixCount)
        {
            var (e00, e01, e10, e11) = Matrix(transform);
            L($"  - m_RefCount: {N(count)}");
            L("    m_Data:");
            AppendMatrix(sb, "      ", e00, e01, shift.X / ppu, e10, e11, shift.Y / ppu);
        }
        L("  m_TileColorArray:");
        L($"  - m_RefCount: {N(sorted.Count)}");
        L("    m_Data: {r: 1, g: 1, b: 1, a: 1}");
        L("  m_TileObjectToInstantiateArray: []");
        L("  m_AnimationFrameRate: 1");
        L($"  m_Color: {{r: 1, g: 1, b: 1, a: {F(alpha)}}}");
        int x0 = sorted.Min(c => c.Anchor.X), x1 = sorted.Max(c => c.Anchor.X), y0 = sorted.Min(c => c.Anchor.Y), y1 = sorted.Max(c => c.Anchor.Y);
        L($"  m_Origin: {{x: {N(x0)}, y: {N(y0)}, z: 0}}");
        L($"  m_Size: {{x: {N(x1 - x0 + 1)}, y: {N(y1 - y0 + 1)}, z: 1}}");
        L("  m_TileAnchor: {x: 0.5, y: 0.5, z: 0}");
        L("  m_TileOrientation: 0");
        L("  m_TileOrientationMatrix:");
        AppendMatrix(sb, "    ", 1, 0, 0, 0, 1, 0);
        return sb.ToString();
    }

    private static string RendererBody(string material, int sortingOrder, int mode)
        => "  serializedVersion: 2\n" +
           "  m_Enabled: 1\n" +
           "  m_CastShadows: 0\n" +
           "  m_ReceiveShadows: 0\n" +
           "  m_DynamicOccludee: 1\n" +
           "  m_StaticShadowCaster: 0\n" +
           "  m_MotionVectors: 1\n" +
           "  m_LightProbeUsage: 0\n" +
           "  m_ReflectionProbeUsage: 0\n" +
           "  m_RenderingLayerMask: 1\n" +
           "  m_RendererPriority: 0\n" +
           "  m_Materials:\n" +
           $"  - {material}\n" +
           "  m_StaticBatchInfo:\n" +
           "    firstSubMesh: 0\n" +
           "    subMeshCount: 0\n" +
           "  m_StaticBatchRoot: {fileID: 0}\n" +
           "  m_ProbeAnchor: {fileID: 0}\n" +
           "  m_LightProbeVolumeOverride: {fileID: 0}\n" +
           "  m_SortingLayerID: 0\n" +
           "  m_SortingLayer: 0\n" +
           $"  m_SortingOrder: {N(sortingOrder)}\n" +
           "  m_MaskInteraction: 0\n" +
           "  m_ChunkSize: {x: 32, y: 32, z: 32}\n" +
           "  m_ChunkCullingBounds: {x: 0, y: 0, z: 0}\n" +
           "  m_MaxChunkCount: 16\n" +
           "  m_MaxFrameAge: 16\n" +
           $"  m_SortOrder: {N(SortOrderTopLeft)}\n" +
           $"  m_Mode: {N(mode)}\n" +
           "  m_DetectChunkCullingBounds: 0\n";
}
