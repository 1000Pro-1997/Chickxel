using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.IO;

// 타일맵을 엔진·Tiled 파일로 내보내기(ExportSettings.WritesTilemap): 타일 시트 PNG + Tiled(.tmj·.tsj) / Godot(.tres·.tscn) / Unity(.meta·.asset·.prefab).
public static partial class ProjectExport
{
    /// <summary>타일맵 씬·프리팹 이름 끝(<c>{시트}_tilemap.tscn</c>, <c>{시트}_tilemap.prefab</c>).</summary>
    public const string TilemapSuffix = "_tilemap";

    /// <summary>Godot TileSet 이름 끝(<c>{시트}_tileset.tres</c>, 둘째부터 <c>_tileset_2</c> …).</summary>
    public const string TilesetSuffix = "_tileset";

    /// <summary>Unity 타일 에셋 확장자.</summary>
    public const string TileAssetExtension = ".asset";

    /// <summary>타일 시트 그림 확장자(시트 이미지 형식과 상관없이 늘 PNG — 투명이 있어야 함).</summary>
    public const string TileSheetExtension = ".png";

    /// <summary>타일셋 하나의 결과 파일: 시트 그림들(<see cref="TileSheetSet.Sheets"/> 차례)과, 엔진에 따라 시트마다 <c>.tsj</c> 또는 타일셋의 <c>.asset</c>.</summary>
    private sealed record TilesetFiles(Tileset Tileset, string Name, IReadOnlyList<string> Images, IReadOnlyList<string> TiledSets, string? UnityAsset);

    /// <summary>타일 내보내기의 결과 파일: 맵(없으면 null — 타일셋만), 타일셋마다 파일, Godot TileSet들.</summary>
    private sealed record TileFiles(string? Map, IReadOnlyList<TilesetFiles> Tilesets, IReadOnlyList<string> GodotSets)
    {
        /// <summary>모든 결과 파일(맵 먼저). Unity면 <c>.meta</c>도.</summary>
        public IEnumerable<string> All(ExportEngine engine)
        {
            IEnumerable<string> files = (Map is null ? [] : new[] { Map })
                .Concat(GodotSets)
                .Concat(Tilesets.SelectMany(t => t.TiledSets.Concat(t.UnityAsset is null ? [] : [t.UnityAsset]).Concat(t.Images)));
            return engine == ExportEngine.Unity ? files.SelectMany(f => new[] { f, UnityMeta.GetMetaPath(f) }) : files;
        }
    }

    /// <summary>타일셋 이름을 파일 이름 조각으로(비면 "tileset"), 타일셋들 사이에서 겹치지 않게.</summary>
    private static List<string> TilesetFileNames(IReadOnlyList<Tileset> tilesets)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return tilesets.Select(t => Unique(used, string.IsNullOrWhiteSpace(t.Name) ? "tileset" : CleanFileName(t.Name))).ToList();
    }

    /// <summary>
    /// 결과 파일 경로를 정한다: <paramref name="stem"/> = 폴더 + 이름 앞부분(맵이 있으면 <c>{시트}</c>, 타일셋만이면 폴더 — 이름은 타일셋 이름),
    /// 타일 시트 = <c>{앞}_{타일셋}{시트 끝}.png</c>, Tiled = 시트마다 같은 이름의 <c>.tsj</c>와 <c>{앞}.tmj</c>, Godot = <c>{앞}_tileset.tres</c>와 <c>{앞}_tilemap.tscn</c>,
    /// Unity = 타일셋마다 <c>{앞}_{타일셋}.asset</c>과 <c>{앞}_tilemap.prefab</c>.
    /// </summary>
    private static TileFiles PlanTileFiles(ExportEngine engine, string folder, string? baseName, IReadOnlyList<Tileset> tilesets, int godotSets, bool map)
    {
        string prefix = baseName is null ? "" : baseName + "_";
        var names = TilesetFileNames(tilesets);
        var sets = new List<TilesetFiles>();
        for (int i = 0; i < tilesets.Count; i++)
        {
            var stems = TileSheetSet.Suffixes(tilesets[i]).Select(s => Path.Combine(folder, prefix + names[i] + s)).ToList();
            sets.Add(new TilesetFiles(tilesets[i], names[i], stems.Select(s => s + TileSheetExtension).ToList(),
                engine == ExportEngine.Tiled ? stems.Select(s => s + TiledExport.TilesetExtension).ToList() : [],
                engine == ExportEngine.Unity ? Path.Combine(folder, prefix + names[i] + TileAssetExtension) : null));
        }
        var godot = new List<string>();
        if (engine == ExportEngine.Godot)
            for (int i = 0; i < godotSets; i++)
            {
                // 타일셋만 내보낼 때는 타일셋 이름, 맵과 함께면 {시트}_tileset(둘째부터 번호)
                string name = baseName is null ? names[i] : baseName + TilesetSuffix + (i == 0 ? "" : FormattableString.Invariant($"_{i + 1}"));
                godot.Add(Path.Combine(folder, name + GodotResourceExtension));
            }
        string? mapPath = !map || baseName is null ? null : engine switch
        {
            ExportEngine.Tiled => Path.Combine(folder, baseName + TiledExport.MapExtension),
            ExportEngine.Godot => Path.Combine(folder, baseName + TilemapSuffix + GodotSceneExtension),
            ExportEngine.Unity => Path.Combine(folder, baseName + TilemapSuffix + PrefabExtension),
            _ => null,
        };
        return new TileFiles(mapPath, sets, godot);
    }

    /// <summary>지금 시트 설정으로 타일맵을 내보내는지: 설정이 켜져 있고(<see cref="ExportSettings.WritesTilemap"/>) 문서에 타일셋이 있는 타일맵 레이어가 있음.</summary>
    public static bool WritesTiles(SpriteProject project) => Sheet(project).WritesTilemap && TileExportScene.Has(project);

    private static TileFiles ProjectTileFiles(SpriteProject project, string projectPath, TileExportScene scene)
    {
        var export = Sheet(project);
        return PlanTileFiles(export.Engine, GetExportFolder(export, projectPath), Path.GetFileNameWithoutExtension(GetExportImagePath(export, projectPath)),
            scene.Tilesets, export.Engine == ExportEngine.Godot ? GodotTileExport.TileSets(scene).Count : 0, map: true);
    }

    /// <summary>
    /// 타일맵 내보내기의 결과 파일 경로(맵·씬·프리팹이 맨 앞, Unity는 <c>.meta</c>도 — 존재 여부와 무관). 내보내지 않으면 빈 목록.
    /// </summary>
    public static IReadOnlyList<string> GetTilePaths(SpriteProject project, string projectPath)
    {
        if (!WritesTiles(project)) return [];
        return ProjectTileFiles(project, projectPath, TileExportScene.Build(project, cells: false)).All(Sheet(project).Engine).ToList();
    }

    /// <summary>계획의 타일 경로대로 타일 시트와 엔진·Tiled 파일을 쓴다(내용이 같으면 다시 쓰지 않음).</summary>
    private static List<ExportResult> WriteTiles(SpriteProject project, ExportPlan plan)
    {
        if ((plan.TilePaths?.Count ?? 0) == 0 || !WritesTiles(project)) return [];
        var export = Sheet(project);
        var scene = TileExportScene.Build(project);
        return WriteTileFiles(export.Engine, scene, ProjectTileFiles(project, plan.ProjectPath, scene), export.TileSheet, project.Sprite);
    }

    /// <summary>
    /// 타일셋만 내보낸다(맵 없이): <paramref name="folder"/>에 타일 시트 PNG와 <paramref name="engine"/>의 타일셋 파일
    /// (Tiled = 시트마다 <c>.tsj</c>, Godot = <c>{타일셋}.tres</c>, Unity = 시트 <c>.meta</c>와 <c>{타일셋}.asset</c>)을 쓰고 쓴 파일을 돌려준다.
    /// </summary>
    public static IReadOnlyList<ExportResult> ExportTileset(Tileset tileset, ExportEngine engine, string folder, TileSheetOptions options, SpriteSettings sprite)
    {
        if (engine is not (ExportEngine.Tiled or ExportEngine.Godot or ExportEngine.Unity)) throw new ArgumentOutOfRangeException(nameof(engine));
        var scene = TileExportScene.ForTileset(tileset);
        folder = Path.GetFullPath(folder);
        return WriteTileFiles(engine, scene, PlanTileFiles(engine, folder, null, scene.Tilesets, engine == ExportEngine.Godot ? 1 : 0, map: false), options, sprite);
    }

    /// <summary>타일셋만 내보낼 때 만들어지는 파일 경로(<see cref="ExportTileset"/>, Unity는 <c>.meta</c>도).</summary>
    public static IReadOnlyList<string> GetTilesetExportPaths(Tileset tileset, ExportEngine engine, string folder)
        => PlanTileFiles(engine, Path.GetFullPath(folder), null, [tileset], engine == ExportEngine.Godot ? 1 : 0, map: false).All(engine).ToList();

    private static List<ExportResult> WriteTileFiles(ExportEngine engine, TileExportScene scene, TileFiles files, TileSheetOptions options, SpriteSettings sprite)
    {
        var results = new List<ExportResult>();
        var sheets = new Dictionary<Tileset, TileSheetSet>();
        var imageOf = new Dictionary<TileSheet, string>();
        foreach (var f in files.Tilesets)
        {
            var set = TileSheetSet.Build(f.Tileset, options);
            sheets[f.Tileset] = set;
            for (int i = 0; i < set.Sheets.Count; i++) imageOf[set.Sheets[i]] = f.Images[i];
        }
        int cells = scene.Layers.Sum(l => l.Parts.Sum(p => p.Cells.Count));
        switch (engine)
        {
            case ExportEngine.Tiled:
            {
                var refs = new List<TiledTilesetRef>();
                foreach (var f in files.Tilesets)
                {
                    var set = sheets[f.Tileset];
                    for (int i = 0; i < set.Sheets.Count; i++)
                    {
                        WritePngIfChanged(f.Images[i], set.Sheets[i].Image);
                        WriteIfChanged(f.TiledSets[i], TiledExport.Tileset(set.Sheets[i], f.Tileset.Name + set.Sheets[i].Suffix.Replace('_', ' '), Path.GetFileName(f.Images[i])));
                    }
                    refs.Add(new TiledTilesetRef(set, f.TiledSets.Select(Path.GetFileName).ToList()!));
                }
                if (files.Map is { } map)
                {
                    WriteIfChanged(map, TiledExport.Map(scene, refs));
                    results.Add(new ExportResult(map, false, cells));
                }
                foreach (var f in files.Tilesets)
                    for (int i = 0; i < f.Images.Count; i++)
                    {
                        results.Add(new ExportResult(f.TiledSets[i], false, sheets[f.Tileset].Sheets[i].Tiles.Count));
                        results.Add(new ExportResult(f.Images[i], false, sheets[f.Tileset].Sheets[i].Tiles.Count));
                    }
                break;
            }
            case ExportEngine.Godot:
            {
                foreach (var f in files.Tilesets)
                    for (int i = 0; i < f.Images.Count; i++) WritePngIfChanged(f.Images[i], sheets[f.Tileset].Sheets[i].Image);
                var text = GodotTileExport.Build(scene, sheets, s => imageOf[s], files.GodotSets, files.Map);
                if (files.Map is { } map && text.Scene is { } sceneText)
                {
                    WriteIfChanged(map, sceneText);
                    results.Add(new ExportResult(map, false, cells));
                }
                for (int i = 0; i < files.GodotSets.Count; i++)
                {
                    WriteIfChanged(files.GodotSets[i], text.TileSets[i]);
                    results.Add(new ExportResult(files.GodotSets[i], false, 1));
                }
                foreach (var f in files.Tilesets)
                    for (int i = 0; i < f.Images.Count; i++) results.Add(new ExportResult(f.Images[i], false, sheets[f.Tileset].Sheets[i].Tiles.Count));
                break;
            }
            case ExportEngine.Unity:
                results.AddRange(UnityTileExport.Write(scene, sheets, files.Tilesets.Select(f => (f.Tileset, f.Name, f.Images, f.UnityAsset!)).ToList(), files.Map, sprite));
                break;
        }
        return results;
    }

    /// <summary>PNG로 쓴다. 이미 같은 바이트의 파일이 있으면 그대로 둔다(엔진이 다시 가져오지 않게).</summary>
    internal static void WritePngIfChanged(string path, PixelImage image)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var stream = new MemoryStream();
        PngIO.Save(image, stream);
        var bytes = stream.ToArray();
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length == bytes.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        }
        catch (IOException)
        {
        }
        AtomicFile.Write(path, bytes);
    }
}
