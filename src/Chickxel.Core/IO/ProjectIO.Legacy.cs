using System.Drawing;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 예전 판 파일 이행: 판 확인, 버전 1 아틀라스, 버전 4 이하 피벗, 버전 6 이하 그룹·부위·착장, 예전 시트 설정·엔진 자동. 읽을 때만 쓴다.
public static partial class ProjectIO
{
    // ───────────── 판 ─────────────

    /// <summary>읽을 수 있는 판인지 확인한다: 이 판이 쓰는 가장 새 판(<see cref="LayerBlendVersion"/>)보다 새 파일은 열지 않는다.</summary>
    private static void EnsureReadableVersion(int version)
    {
        if (version > LayerBlendVersion)
            throw new InvalidDataException(
                Chickxel.Core.Localization.DomainStrings.FormatProject_NewerVersion(version: version, current: LayerBlendVersion));
    }

    /// <summary>버전 4 이하: 부위만 피벗이 있었다(일반 레이어·그룹은 캔버스 피벗을 옮겨 받음 — <see cref="MigrateCanvasPivots"/>).</summary>
    private static bool HasLegacyPivots(int version) => version < 5;

    /// <summary>버전 6 이하: 그룹·부위 형식 — 레이어 나무로 바꿔 읽는다(<see cref="FileIndex.Legacy"/>).</summary>
    private static bool IsLegacyTree(int version) => version < 7;

    /// <summary>
    /// 엔진이 없고 Unity .meta가 "자동"이던 예전 파일: 그때처럼 Unity 파일(Sprite Library·프리팹·애니메이션)을 쓰거나 Unity 프로젝트 Assets 안이거나
    /// 시트 .meta가 이미 있으면 Unity, 아니면 없음.
    /// </summary>
    private static void LegacyAutoEngine(SpriteProject project, ProjectDto dto, string fullPath)
    {
        if (dto.Export is not { Engine: null, WriteMeta: null }) return;
        var x = project.Export;
        var image = ProjectExport.GetExportImagePath(x, fullPath);
        var parts = ProjectExport.GetPartsImagePath(x, fullPath);
        if (x.WriteSpriteLibrary || x.WritePrefab || x.WriteAnimations || UnityProjectLocator.IsInUnityAssets(image)
            || File.Exists(UnityMeta.GetMetaPath(image)) || File.Exists(UnityMeta.GetMetaPath(parts)))
            x.Engine = ExportEngine.Unity;
    }

    // ───────────── 버전 1 아틀라스 변환 ─────────────

    [GeneratedRegex(@"^atlas/S(\d+)_L(\d+)\.png$", RegexOptions.IgnoreCase)]
    private static partial Regex AtlasEntry();

    /// <summary>
    /// 버전 1 아틀라스 → 빈 부모 레이어 "부위"(캔버스 크기, 자리 (0,0)) + 스프라이트마다 자식 레이어 하나(첫 스프라이트 = 맨 위), 프레임 1개.
    /// 자식 셀 = 그 스프라이트의 보이는 레이어 합성. 모든 스프라이트에 원래 칸이 있으면 캔버스 = 원래 시트 크기, 위치 = 원래 칸,
    /// 아니면 왼쪽부터 1px 간격으로 늘어놓는다. 내보내기: 레이어 아틀라스 = 예전 이름, 프레임 시트 = <c>{예전 이름}_frames</c>.
    /// </summary>
    private static SpriteProject ConvertV1Atlas(ZipArchive zip, ProjectDto dto, ICollection<string>? warnings, string baseName, LocalPathCipher? cipher)
    {
        // 파일의 스프라이트 번호 → 유효한 스프라이트
        var sprites = new List<(SpriteDto Dto, int FileIndex)>();
        var spriteDtos = dto.Sprites ?? [];
        for (int i = 0; i < spriteDtos.Count; i++)
        {
            var sd = spriteDtos[i];
            if (sd.Width < 1 || sd.Height < 1 || sd.Width > PixelImage.MaxSize || sd.Height > PixelImage.MaxSize) continue;
            sprites.Add((sd, i));
        }
        if (sprites.Count == 0) sprites.Add((new SpriteDto { Name = "sprite", Width = dto.Width, Height = dto.Height }, 0));

        var layerDtos = dto.Layers ?? [];
        int layerCount = Math.Max(1, layerDtos.Count);
        var cels = new Dictionary<(int Sprite, int Layer), PixelImage>();
        foreach (var e in zip.Entries)
        {
            if (AtlasEntry().Match(e.FullName.Replace('\\', '/')) is not { Success: true } m) continue;
            int si = -1;
            if (TryIndex(m, 1, spriteDtos.Count == 0 ? 1 : spriteDtos.Count, out var fileSprite))
                si = sprites.FindIndex(s => s.FileIndex == fileSprite);
            if (si < 0 || !TryIndex(m, 2, layerCount, out var li))
            {
                warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_UnusedCell(name: e.FullName));
                continue;
            }
            var size = new Size(sprites[si].Dto.Width, sprites[si].Dto.Height);
            if (ReadCel(e, size, warnings) is { } img && !img.IsRegionEmpty(img.Bounds)) cels[(si, li)] = img;
        }
        int layersWithContent = cels.Keys.Select(k => k.Layer).Distinct().Count();
        if (layersWithContent > 1)
            warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_CombinedLayers(count: layersWithContent));

        // 캔버스·위치
        Rectangle? Source(SpriteDto s) => s.Source is { Length: >= 4 } r && r[2] > 0 && r[3] > 0 ? new Rectangle(r[0], r[1], r[2], r[3]) : null;
        var offsets = new List<Point>(sprites.Count);
        int canvasW, canvasH;
        if (sprites.All(s => Source(s.Dto) is not null))
        {
            offsets.AddRange(sprites.Select(s => Source(s.Dto)!.Value.Location));
            bool hasSheet = dto.AtlasSourceWidth is > 0 && dto.AtlasSourceHeight is > 0;
            canvasW = hasSheet ? dto.AtlasSourceWidth!.Value : sprites.Max(s => Source(s.Dto)!.Value.Right);
            canvasH = hasSheet ? dto.AtlasSourceHeight!.Value : sprites.Max(s => Source(s.Dto)!.Value.Bottom);
        }
        else
        {
            int x = 0;
            foreach (var (sd, _) in sprites)
            {
                offsets.Add(new Point(x, 0));
                x += sd.Width + 1;
            }
            canvasW = x - 1;
            canvasH = sprites.Max(s => s.Dto.Height);
        }
        canvasW = Math.Clamp(canvasW, 1, PixelImage.MaxSize);
        canvasH = Math.Clamp(canvasH, 1, PixelImage.MaxSize);

        var project = SpriteProject.CreateBlank(canvasW, canvasH);
        var frame = new Frame();
        project.AddFrameRaw(frame);
        ApplySettings(project, dto, cipher);
        var visible = Enumerable.Range(0, layerCount)
            .Select(i => i < layerDtos.Count ? (layerDtos[i].Visible, (byte)Math.Clamp(layerDtos[i].Opacity, 0, 255)) : (true, (byte)255))
            .ToList();

        var parts = new List<Layer>(sprites.Count);
        for (int si = 0; si < sprites.Count; si++)
        {
            var sd = sprites[si].Dto;
            var part = new Layer(project.UniqueLayerName(string.IsNullOrWhiteSpace(sd.Name) ? "sprite" : sd.Name.Trim()))
            {
                Kind = LayerKind.Part,
                PartSize = new Size(sd.Width, sd.Height),
                PartOffset = offsets[si],
                Pivot = sd.Pivot?.ToPivot() ?? project.Sprite.DefaultPivot,
                PartBorder = sd.Border is { Length: >= 4 } b ? new SpriteBorder(b[0], b[1], b[2], b[3]) : SpriteBorder.None,
                PartSourceRect = Source(sd),
            };
            parts.Add(part);
            project.AddLayerRaw(part); // 이름 중복 검사용(순서는 아래에서 다시)

            var flat = new PixelImage(sd.Width, sd.Height);
            for (int li = 0; li < layerCount; li++)
                if (visible[li].Item1 && cels.TryGetValue((si, li), out var cel)) flat.Composite(cel, 0, 0, visible[li].Item2);
            if (!flat.IsRegionEmpty(flat.Bounds)) project.SetCelRaw(part, frame, flat);
        }
        // 스프라이트들을 담는 빈 부모 레이어(캔버스 크기, 자리 (0,0) — 피벗은 캔버스 기준이던 예전 그룹 피벗과 같은 점)
        var parent = new Layer(project.UniqueLayerName(Localization.DomainStrings.Project_LegacyPartsLayerName))
        {
            Kind = LayerKind.Part,
            PartSize = new Size(canvasW, canvasH),
            Pivot = project.Sprite.DefaultPivot,
        };
        project.ConvertedFromVersion = dto.Version;
        foreach (var part in parts) part.Parent = parent;
        project.ReplaceLayersRaw([.. Enumerable.Reverse(parts), parent]);

        var oldName = project.Export.FileName ?? baseName;
        project.Export.ExportParts = true;
        project.Export.PartsFileName = oldName;
        project.Export.ExportFrames = true;
        project.Export.FileName = oldName + "_frames";
        ApplySheets(project, dto.Export ?? new ExportDto(), new FileIndex(legacy: true), warnings);
        return project;
    }

    // ───────────── 버전 6 이하 레이어 나무 ─────────────

    /// <summary>버전 6 이하 부모: 부위의 그룹만 잇는다(그룹 없는 부위는 최상위, 그 밖의 부모는 버림). 바로잡은 것이 있으면 true.</summary>
    private static bool LinkLegacyParents(FileIndex files, List<LayerDto> layerDtos)
    {
        bool repaired = false;
        for (int i = 0; i < layerDtos.Count; i++)
        {
            int pi = layerDtos[i].Parent ?? -1;
            var parent = files.LayerAt(pi);
            if (files.Kinds[i] == FileLayerKind.Part && parent is not null && files.KindAt(pi) == FileLayerKind.Group) files.Layers[i].Parent = parent;
            else if (files.Kinds[i] == FileLayerKind.Part || layerDtos[i].Parent is not null) repaired = true;
        }
        return repaired;
    }

    /// <summary>
    /// 버전 6 이하 그룹(바꿔 읽은 빈 부모 레이어): 부위들(파일 번호, 목록 차례), 그룹 스킨마다 부위 전용 스킨의 주인 부위 파일 번호(−1 = 전체 스킨),
    /// 전체 스킨마다 만든 스킨 프리셋(전체 스킨이 둘 이상일 때).
    /// </summary>
    private sealed class LegacyGroup(List<int> children, int[] owners)
    {
        public List<int> Children { get; } = children;
        public int[] Owners { get; } = owners;
        public SkinPreset?[] Presets { get; } = new SkinPreset?[owners.Length];
    }

    /// <summary>
    /// 버전 4 이하 파일 바꾸기: 일반 레이어·그룹의 효과는 캔버스 피벗을 썼으므로 캔버스 피벗(기본 = 레이어 피벗, 프레임마다 = 그 프레임만의 피벗)을
    /// 일반 레이어·바꿔 읽은 그룹(캔버스 크기, 자리 (0,0)이라 캔버스 기준과 같은 점)마다 옮겨 받아 그림이 같게 한다(캔버스 피벗은 그대로, 대표 레이어 없음).
    /// </summary>
    private static void MigrateCanvasPivots(SpriteProject p, FileIndex files)
    {
        foreach (var layer in p.Layers)
        {
            if (files.KindOf(layer) == FileLayerKind.Part) continue;
            layer.Pivot = p.Sprite.DefaultPivot;
            foreach (var frame in p.Frames)
                if (frame.Pivot is { } own) frame.LayerPivots[layer] = own;
        }
    }

    /// <summary>
    /// 버전 6 이하 스킨 바꾸기: 그룹 스킨 목록(전체 스킨 + <c>skinOwners</c>의 부위 전용 스킨)을 부위마다의 스킨으로 나눈다 — 부위마다 그룹 전체 스킨을
    /// 같은 이름·차례로(첫 스킨 = 기본), 그다음 그 부위 전용 스킨. 부위의 지금 스킨 = 재정의(<c>skin</c>), 없으면 그룹의 지금 스킨.
    /// 셀 파일·링크·참조의 그룹 스킨 번호는 부위마다의 표(<see cref="FileIndex.Skins"/>)로 새 스킨에 잇는다. 그룹 자신(빈 부모 레이어)은 "기본" 하나.
    /// </summary>
    private static void ConvertLegacySkins(FileIndex files, List<LayerDto> dtos)
    {
        for (int gi = 0; gi < files.Layers.Count; gi++)
        {
            if (files.Kinds[gi] != FileLayerKind.Group) continue;
            var group = files.Layers[gi];
            var d = dtos[gi];
            List<string> names = d.Skins is { Count: > 0 } named ? UniqueSkinNames(named) : [Layer.DefaultSkinName];
            var children = Enumerable.Range(0, files.Layers.Count).Where(i => ReferenceEquals(files.Layers[i].Parent, group)).ToList();
            // 부위 전용 스킨의 주인(그 그룹의 부위가 아니면 전체 스킨, 첫 스킨은 늘 전체 스킨)
            var owners = new int[names.Count];
            Array.Fill(owners, -1);
            for (int k = 1; k < names.Count && k < (d.SkinOwners?.Count ?? 0); k++)
                if (children.Contains(d.SkinOwners![k])) owners[k] = d.SkinOwners[k];
            // 그룹의 지금 스킨은 전체 스킨만(아니면 첫 스킨)
            int active = d.ActiveSkin is int ai && ai >= 0 && ai < names.Count && owners[ai] < 0 ? ai : 0;
            foreach (var c in children)
            {
                var table = new Skin?[names.Count];
                var skins = new List<Skin>(names.Count);
                for (int k = 0; k < names.Count; k++)
                    if (owners[k] < 0) skins.Add(table[k] = new Skin(names[k]));
                for (int k = 0; k < names.Count; k++)
                    if (owners[k] == c) skins.Add(table[k] = new Skin(names[k]));
                var part = files.Layers[c];
                part.ReplaceSkinsRaw(skins);
                // 재정의는 그룹 전체 스킨이나 이 부위 전용 스킨만 유효
                int shown = dtos[c].Skin is int si && si >= 0 && si < names.Count && table[si] is not null ? si : active;
                part.SetActiveSkinRaw(table[shown]);
                files.Skins[c] = table;
            }
            files.AddGroup(group, new LegacyGroup(children, owners));
        }
    }

    /// <summary>버전 6 이하 스킨 프리셋(<see cref="ReadSkinPresets"/>): 그룹 전체 스킨마다의 프리셋 + 착장 프리셋.</summary>
    private static void ReadLegacySkinPresets(SpriteProject p, ProjectDto dto, FileIndex files)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var outfits = (dto.Outfits ?? []).Select(o => new SkinPreset(UniquePresetName(o.Name, taken), OutfitEntries(o, files))).ToList();
        var groupPresets = new List<SkinPreset>();
        foreach (var g in files.GroupsTopFirst(p))
        {
            if (g.Children.Count == 0 || g.Owners.Count(o => o < 0) < 2) continue;
            for (int k = 0; k < g.Owners.Length; k++)
            {
                if (g.Owners[k] >= 0) continue;
                var entries = new List<SkinPresetEntry>(g.Children.Count);
                for (int c = g.Children.Count - 1; c >= 0; c--)
                    entries.Add(new SkinPresetEntry(files.Layers[g.Children[c]], files.Skins[g.Children[c]][k]!));
                var preset = new SkinPreset(UniquePresetName(entries[0].Skin.Name, taken), entries);
                g.Presets[k] = preset;
                groupPresets.Add(preset);
            }
        }
        foreach (var preset in groupPresets.Concat(outfits)) p.AddSkinPresetRaw(preset);
        files.Presets.AddRange(outfits);
    }

    /// <summary>버전 6 이하 착장의 항목: 그룹마다(처음 것만) 그 부위들(위 부위부터) → 같은 그룹 스킨, 그다음 부위 재정의가 그 부위 항목을 덮는다.</summary>
    private static List<SkinPresetEntry> OutfitEntries(OutfitDto o, FileIndex files)
    {
        var entries = new List<SkinPresetEntry>();
        var groups = new HashSet<LegacyGroup>();
        foreach (var s in o.Slots ?? [])
        {
            if (files.GroupAt(s.Layer) is not { } g || s.Skin < 0 || s.Skin >= g.Owners.Length || !groups.Add(g)) continue;
            // 부위 전용 스킨을 그룹에 입힌 착장은 예전에도 첫 스킨으로 보였다
            int k = g.Owners[s.Skin] < 0 ? s.Skin : 0;
            for (int c = g.Children.Count - 1; c >= 0; c--)
                if (files.Skins[g.Children[c]][k] is { } skin) PutEntry(entries, new SkinPresetEntry(files.Layers[g.Children[c]], skin));
        }
        foreach (var s in o.Parts ?? [])
            if (files.KindAt(s.Layer) == FileLayerKind.Part && files.Layers[s.Layer].Parent is not null && files.TrySkin(s.Layer, s.Skin, out var skin))
                PutEntry(entries, new SkinPresetEntry(files.Layers[s.Layer], skin));
        return entries;
    }

    /// <summary>겹치지 않는 프리셋 이름(<see cref="SpriteProject.UniqueSkinPresetName"/>과 같은 규칙 — 겹치면 " 2", " 3" …, 비면 "프리셋")을 정해 <paramref name="taken"/>에 넣는다.</summary>
    private static string UniquePresetName(string? baseName, HashSet<string> taken)
    {
        var name = baseName?.Trim() is { Length: > 0 } trimmed ? trimmed : Chickxel.Core.Localization.DomainStrings.Project_DefaultPresetName;
        var unique = name;
        for (int i = 2; !taken.Add(unique); i++) unique = $"{name} {i}";
        return unique;
    }

    // 버전 6 이하 그룹 표와 예전 스킨 참조 풀기
    private sealed partial class FileIndex
    {
        private readonly Dictionary<Layer, LegacyGroup> _groups = new();

        public void AddGroup(Layer layer, LegacyGroup group) => _groups[layer] = group;

        /// <summary>버전 6 이하 그룹 번호 → 그 그룹.</summary>
        public LegacyGroup? GroupAt(int index) => LayerAt(index) is { } l && _groups.TryGetValue(l, out var g) ? g : null;

        /// <summary>버전 6 이하 스킨 참조의 그룹: 그룹 번호면 그 그룹, 부위 번호면 그 부위의 그룹(예전에는 부위 참조도 그룹 스킨을 가리켰다).</summary>
        private LegacyGroup? GroupOfRef(int index)
            => GroupAt(index) ?? (KindAt(index) == FileLayerKind.Part && Layers[index].Parent is { } parent && _groups.TryGetValue(parent, out var g) ? g : null);

        /// <summary>버전 6 이하 그룹들(위 그룹부터).</summary>
        public IEnumerable<LegacyGroup> GroupsTopFirst(SpriteProject p)
        {
            for (int i = p.Layers.Count - 1; i >= 0; i--)
                if (_groups.TryGetValue(p.Layers[i], out var g)) yield return g;
        }

        /// <summary>
        /// 버전 6 이하 "고른 스킨" 바꾸기. <paramref name="refs"/> = 뺀 그룹 스킨(<paramref name="allWholeExcluded"/>면 무시하고 모든 그룹 전체 스킨을 뺀 것으로).
        /// <c>Excluded</c> = 뺀 그룹 스킨마다 부위들의 그 스킨(부위 전용 스킨은 그 부위의 스킨). <paramref name="selected"/>면 빼지 않은 그룹 전체 스킨마다(첫 스킨 포함,
        /// 위 그룹부터 그룹 스킨 차례) <c>Presets</c>에 그 스킨 프리셋, 첫 스킨이 아니면 <c>FrameOnly</c>에 부위들의 그 스킨(프레임 시트에서 레이어마다의 항목으로 또 나오지 않게 —
        /// 첫 스킨은 프레임 시트 항목이 아님).
        /// </summary>
        public (Skin[] Excluded, Skin[] FrameOnly, SkinPreset[] Presets) LegacySkinChoice(SpriteProject p, List<SkinRefDto>? refs, bool allWholeExcluded, bool selected)
        {
            var off = new HashSet<(LegacyGroup, int)>();
            foreach (var r in refs ?? [])
                if (GroupOfRef(r.Layer) is { } g && r.Skin >= 0 && r.Skin < g.Owners.Length) off.Add((g, r.Skin));
            var excluded = new List<Skin>();
            var frameOnly = new List<Skin>();
            var presets = new List<SkinPreset>();
            foreach (var g in GroupsTopFirst(p))
                for (int k = 0; k < g.Owners.Length; k++)
                {
                    bool whole = g.Owners[k] < 0;
                    var skins = g.Children.Select(c => Skins[c][k]).OfType<Skin>();
                    if (allWholeExcluded ? whole : off.Contains((g, k))) excluded.AddRange(skins);
                    else if (whole && selected && g.Presets[k] is { } preset)
                    {
                        presets.Add(preset);
                        if (k > 0) frameOnly.AddRange(skins);
                    }
                }
            return ([.. excluded.Distinct()], [.. frameOnly.Distinct()], [.. presets]);
        }
    }

    // ───────────── 예전 시트 설정 ─────────────

    /// <summary>
    /// 예전 시트 설정(<c>sheet</c>가 없던 형식 — 프레임 시트·부위 아틀라스 설정이 따로 있음)을 공통 설정으로 옮긴다(<see cref="ApplySheets"/>).
    /// </summary>
    private static void ApplyLegacySheets(SpriteProject p, ExportDto e, FileIndex files, ICollection<string>? warnings)
    {
        var x = p.Export;
        var frames = new SheetOptions
        {
            Layout = SheetLayout.Grid,
            Spacing = e.Spacing ?? 0,
            Trim = e.Trim == true,
            MaxWidth = e.AtlasMaxWidth ?? 0,
            PackOrder = e.AtlasOrder ?? AtlasPackOrder.KeepOrder,
            SplitTags = e.SplitFrames == true,
            SplitParts = e.SplitParts == true,
            Naming = SpriteNaming.ByTag,
            ExcludedLayers = files.ExcludableLayers(e.FrameExcludedLayers),
        };
        // 예전 프레임 시트: 태그마다 한 줄(줄바꿈 없음, 태그가 없던 파일은 격자와 같았음) / 격자(프레임 순, 칸 수 설정 — 설정이 없던 파일은 열 수 > 0 = 가로 N칸, 0 = 한 줄)
        if (string.Equals(e.Layout, "RowPerTag", StringComparison.OrdinalIgnoreCase) && p.Tags.Count > 0)
        {
            frames.Order = GridOrder.ByPartTag;
            frames.Grid = SheetGrid.Columns;
            frames.GridCount = SheetOptions.MaxGridCount;
        }
        else if (e.FrameGrid is { } fg && Enum.IsDefined(fg))
        {
            frames.Grid = fg;
            frames.GridCount = e.FrameGridCount ?? 1;
        }
        else if (e.Columns is > 0 and var columns)
        {
            frames.Grid = SheetGrid.Columns;
            frames.GridCount = columns;
        }
        else
        {
            frames.Grid = SheetGrid.Rows;
            frames.GridCount = 1;
        }
        var outfits = files.PresetsAt(e.FrameOutfits);
        if (outfits.Length > 0)
        {
            // 예전 "착장마다 따로 파일" → 고른 스킨(착장이던 프리셋 + 부위 전용 스킨 — 그룹 전체 스킨이던 스킨은 모두 뺌) + 스킨마다 따로 파일
            frames.Skins = SkinSource.Selected;
            frames.Presets = outfits;
            frames.ExcludedSkins = files.LegacySkinChoice(p, null, allWholeExcluded: true, selected: true).Excluded;
            frames.SplitSkins = true;
            if (e.FrameCurrentOutfit != false)
                warnings?.Add(Chickxel.Core.Localization.DomainStrings.Project_MigratedLegacyOutfit);
        }

        var legacyParts = e.PartsLayout ?? "Packed";
        var parts = new SheetOptions
        {
            Layout = string.Equals(legacyParts, "Packed", StringComparison.OrdinalIgnoreCase) ? SheetLayout.Packed : SheetLayout.Grid,
            Order = legacyParts.ToLowerInvariant() switch
            {
                "rowperframe" => GridOrder.ByFrame,
                "rowperparttag" => GridOrder.ByPartTag,
                _ => GridOrder.ByPart,
            },
            Grid = e.PartsGrid is { } pg && Enum.IsDefined(pg) ? pg : SheetGrid.Auto,
            GridCount = e.PartsGrid is { } pg2 && Enum.IsDefined(pg2) ? e.PartsGridCount ?? 1 : 1,
            Spacing = frames.Spacing,
            PowerOfTwo = e.AtlasPowerOfTwo == true,
            MaxWidth = frames.MaxWidth,
            PackOrder = frames.PackOrder,
            SplitSkins = e.SplitSkins == true,
            SplitParts = e.SplitParts == true,
            // 이름 규칙이 없던 파일은 프레임 번호(이름이 바뀌면 Unity 참조가 끊김).
            Naming = e.PartsNaming is { } pn && Enum.IsDefined(pn) ? pn : SpriteNaming.FrameNumber,
            Skins = SkinSource.Selected,
            // 레이어 아틀라스에는 프레임 시트 항목이 없으므로 그룹 전체 스킨을 프리셋으로 옮기지 않는다(뺀 스킨만 부위마다 뺌)
            ExcludedSkins = files.LegacySkinChoice(p, e.ExcludedSkins, allWholeExcluded: false, selected: false).Excluded,
            Presets = frames.Presets,
        };

        bool partsMatter = x.ExportParts && p.Layers.Any(l => l.IsPart);
        if (!x.ExportFrames && partsMatter) x.Common.CopyFrom(parts);
        else
        {
            x.Common.CopyFrom(frames);
            if (partsMatter && !SameForParts(p, frames, parts)) x.PartsOverride = parts;
        }
    }

    /// <summary>버전 6 이하 시트 설정의 스킨 참조(<see cref="ApplySheetRefs"/>). 돌려주는 것 = 프레임 시트에서만 더 뺄 스킨.</summary>
    private static Skin[] ApplyLegacySheetRefs(SheetDto d, SheetOptions o, SpriteProject p, FileIndex files)
    {
        var (excluded, frameOnly, groupPresets) = files.LegacySkinChoice(p, d.ExcludedSkins, allWholeExcluded: false, selected: o.Skins == SkinSource.Selected);
        o.ExcludedSkins = excluded;
        o.Presets = [.. groupPresets.Concat(files.PresetsAt(d.Outfits)).Distinct()];
        return frameOnly;
    }

    /// <summary>레이어 아틀라스 결과가 두 설정에서 같은지(이 프로젝트에서 뜻이 있는 항목만 비교 — 예전 파일 이행용).</summary>
    internal static bool SameForParts(SpriteProject p, SheetOptions a, SheetOptions b)
    {
        bool tags = p.Tags.Count > 0;
        bool skins = p.Layers.Any(l => l.Skins.Count > 1);
        GridOrder Effective(GridOrder o)
        {
            if (tags || !o.Keys.Contains(GridKey.Tag)) return o;
            int at = o.Keys.ToList().IndexOf(GridKey.Tag);
            return new GridOrder(o.Keys.Where(k => k != GridKey.Tag).ToList(), o.RowBreak - (at < o.RowBreak ? 1 : 0)).Normalized();
        }
        if (a.Layout != b.Layout || a.Spacing != b.Spacing || a.Trim != b.Trim || a.PowerOfTwo != b.PowerOfTwo || a.Scale != b.Scale || a.SplitParts != b.SplitParts) return false;
        if (Effective(a.Order) != Effective(b.Order)) return false;
        if (a.Layout == SheetLayout.Grid && (a.Grid != b.Grid || (a.Grid != SheetGrid.Auto && a.GridCount != b.GridCount))) return false;
        if (a.Layout == SheetLayout.Packed && (a.MaxWidth != b.MaxWidth || a.PackOrder != b.PackOrder)) return false;
        if (tags && (a.SplitTags != b.SplitTags || a.Naming != b.Naming)) return false;
        if (!a.ExcludedLayers.SequenceEqual(b.ExcludedLayers)) return false;
        if (skins)
        {
            if (a.SplitSkins != b.SplitSkins || a.Skins != b.Skins) return false;
            if (a.Skins == SkinSource.Selected && !a.ExcludedSkins.ToHashSet().SetEquals(b.ExcludedSkins)) return false;
        }
        return true;
    }

    // ───────────── 예전 판 전용 형식(읽기만) ─────────────

    /// <summary>버전 1 프로젝트 종류(읽기 전용, 아틀라스면 부위 레이어로 변환).</summary>
    private enum V1Kind
    {
        Animation,
        Atlas,
    }

    /// <summary>버전 6 이하 전용(읽기만) 착장 프리셋: 이름, 그룹마다 스킨(레이어 = 그룹 번호), 부위 재정의(레이어 = 부위 번호, 스킨 = 그 그룹의 스킨 번호).</summary>
    private sealed class OutfitDto
    {
        public string? Name { get; set; }
        public List<SkinRefDto>? Slots { get; set; }
        public List<SkinRefDto>? Parts { get; set; }
    }

    /// <summary>버전 1 아틀라스 스프라이트(읽기 전용).</summary>
    private sealed class SpriteDto
    {
        public string Name { get; set; } = "sprite";
        public int Width { get; set; }
        public int Height { get; set; }
        public PivotDto? Pivot { get; set; }
        /// <summary>테두리 [왼쪽, 위, 오른쪽, 아래].</summary>
        public int[]? Border { get; set; }
        /// <summary>가져온 원래 칸 [x, y, w, h](왼쪽 위 원점).</summary>
        public int[]? Source { get; set; }
    }
}
