namespace Chickxel.Core.Model;

/// <summary>
/// 타임라인에서 복사한 셀/프레임(<see cref="SpriteProject.CopyFrames"/>·<see cref="SpriteProject.CopyCelBlock"/>). <see cref="WholeFrames"/>면 프레임 전체
/// (모든 레이어 셀 사본 + 길이, <see cref="Frames"/>), 아니면 고른 행 × 프레임 묶음(<see cref="Rows"/> = 행마다(위→아래) 프레임별 셀 사본
/// (<see cref="SpriteProject.CopyCels"/> — 링크째 복사했으면 링크 묶음도 담겨 붙일 때 묶음을 지킨다), 붙일 때 클릭한 셀이 왼쪽 위).
/// 레이어 선택을 복사했으면 <see cref="SourceLayers"/> = 그 레이어들(붙이면 같은 프로젝트에 남아 있는 한 새 레이어로 복제 — <see cref="SpriteProject.ClipLayers"/>),
/// <see cref="LayerCopies"/> = 그 레이어 덩어리(자손째)의 모든 프레임 셀 사본(다른 문서에 붙이면 이것으로 새 레이어를 만듦 — <see cref="SpriteProject.PasteLayerCopies"/>).
/// </summary>
public sealed record CelClip(bool WholeFrames, int FrameCount, IReadOnlyList<IReadOnlyDictionary<Layer, CelCopy>> Frames, IReadOnlyList<int> Durations,
    IReadOnlyList<CelCopy?[]> Rows, IReadOnlyList<Layer>? SourceLayers = null, IReadOnlyList<LayerCopy>? LayerCopies = null);

/// <summary>
/// 통째로 복사한 레이어 하나: 원래 레이어(설정을 본뜸), 같은 복사본 목록 안의 부모 차례(-1 = 덩어리 맨 위), 프레임 차례대로 셀 사본(지금 스킨),
/// 타일맵이면 그 레이어가 쓰는 타일셋. <see cref="Flat"/>이면 이미지만 복사한 것(덩어리를 보이는 그대로 합친 캔버스 크기 그림 — 붙이면 일반 레이어 하나).
/// </summary>
public sealed record LayerCopy(Layer Source, int Parent, CelCopy?[] Cels, IReadOnlyList<Tiles.Tileset> Tilesets, bool Flat = false);

// 타임라인 셀 묶음(행 × 프레임) 옮기기·복사·붙여넣기와 프레임·레이어 붙여넣기 규칙. 행은 레이어 번호(위→아래), 놓을 자리는 보이는 행 목록의 차례.
public sealed partial class SpriteProject
{
    /// <summary>고른 레이어 중 고른 조상이 없는 것만(조상과 함께 움직이거나 지워지므로 자손을 따로 다루지 않게), 처음 순서대로.</summary>
    public List<Layer> TopmostLayers(IEnumerable<Layer> chosen)
    {
        var list = chosen.Distinct().ToList();
        var set = new HashSet<Layer>(list);
        return [.. list.Where(l => !AncestorsOf(l).Any(set.Contains))];
    }

    /// <summary>앞쪽에서 가장 가까운, 그림이 있는 같은 레이어의 프레임(없으면 -1).</summary>
    public int PreviousCelFrame(int layer, int frame)
    {
        for (int f = frame - 1; f >= 0; f--)
            if (!IsCelEmpty(layer, f)) return f;
        return -1;
    }

    /// <summary>칸들에 지울 그림이 있는지.</summary>
    public bool HasCelContent(IEnumerable<(int Layer, int Frame)> cels)
        => cels.Any(c => !IsCelEmpty(c.Layer, c.Frame));

    /// <summary>
    /// 고른 칸에 링크할 것이 있는지: 한 레이어에서 두 프레임 이상이고 그중 그림이 있는 칸이 있어야 한다(<see cref="LinkCels"/>).
    /// </summary>
    public bool CanLinkCels(IReadOnlyList<(int Layer, int Frame)> cels)
        => cels.GroupBy(c => c.Layer).Any(row => row.Select(c => c.Frame).Distinct().Count() > 1 && row.Any(c => !IsCelEmpty(c.Layer, c.Frame)));

    /// <summary>고른 칸 중 링크된 칸이 있는지.</summary>
    public bool AnyCelLinked(IReadOnlyList<(int Layer, int Frame)> cels)
        => cels.Any(c => IsCelLinked(c.Layer, c.Frame));

    /// <summary>
    /// 프레임 <paramref name="frames"/> 전체(모든 레이어의 그림 있는 셀 사본 + 길이)를 복사한다. <paramref name="links"/>면 링크 묶음도(<see cref="CopyCels"/>).
    /// 3D 레이어는 셀이 있으면 늘 담고, 셀을 지운(안 보이는) 칸은 그 변형만 담은 사본(<see cref="CelCopy.Hidden"/>)으로 담는다.
    /// </summary>
    public CelClip CopyFrames(IReadOnlyList<int> frames, bool links = true)
    {
        var data = frames.Select(_ => new Dictionary<Layer, CelCopy>()).ToList();
        for (int l = 0; l < _layers.Count; l++)
        {
            var layer = _layers[l];
            var copies = CopyCels(layer, frames, links);
            for (int i = 0; i < frames.Count; i++)
            {
                if (copies[i] is { } copy && (layer.IsModel || !IsCelEmpty(l, frames[i]))) data[i][layer] = copy;
                else if (layer.Model is { } model) data[i][layer] = CelCopy.HiddenModel(model, GetModelTransform(layer, frames[i]));
            }
        }
        return new CelClip(true, frames.Count, data, [.. frames.Select(f => _frames[f].DurationMs)], []);
    }

    /// <summary>
    /// 행(레이어 번호, 위→아래) × 프레임 셀 묶음을 복사한다. <paramref name="links"/>면 링크 묶음도(<see cref="CopyCels"/>).
    /// <paramref name="sourceLayers"/> = 레이어 통째 복사면 그 레이어들(붙일 때 새 레이어로 복제).
    /// </summary>
    public CelClip CopyCelBlock(IReadOnlyList<int> rowLayers, IReadOnlyList<int> frames, bool links = true, IReadOnlyList<Layer>? sourceLayers = null)
        => new(false, frames.Count, [], [.. frames.Select(f => _frames[f].DurationMs)], CopyCelRows(rowLayers, frames, links), sourceLayers,
            sourceLayers is { Count: > 0 } ? CopyLayerBlocks(sourceLayers, links) : null);

    /// <summary>
    /// 레이어 덩어리들(자손째, 목록 순서)을 모든 프레임 셀까지 담는다(<see cref="LayerCopy"/>). <paramref name="links"/>가 아니면(이미지만 복사)
    /// 덩어리마다 프레임별로 보이는 그대로 합친 캔버스 크기 그림 하나(3D·자리 있는 레이어도 따로 크기 없는 일반 그림으로).
    /// </summary>
    private List<LayerCopy> CopyLayerBlocks(IReadOnlyList<Layer> sources, bool links)
    {
        var frames = Enumerable.Range(0, _frames.Count).ToList();
        var list = new List<LayerCopy>();
        foreach (var top in sources)
        {
            if (!links)
            {
                var include = SubtreeOf(top).ToHashSet(ReferenceEqualityComparer.Instance);
                var flat = new CelCopy?[_frames.Count];
                for (int f = 0; f < flat.Length; f++)
                {
                    var image = new PixelImage(_width, _height);
                    FlattenInto(image, f, layerFilter: include.Contains);
                    if (!image.IsRegionEmpty(new System.Drawing.Rectangle(0, 0, _width, _height))) flat[f] = new CelCopy(image, null, -1, null);
                }
                list.Add(new LayerCopy(top, -1, flat, [], Flat: true));
                continue;
            }
            var block = SubtreeOf(top);
            int first = list.Count;
            foreach (var layer in block)
            {
                int parent = ReferenceEquals(layer, top) || layer.Parent is null ? -1 : first + IndexOfReference(block, layer.Parent);
                var tilesets = layer.Tiles is { } tiles ? tiles.TilesetKeys.Where(_tilesets.ContainsKey).Select(k => _tilesets[k]).ToList() : [];
                list.Add(new LayerCopy(layer, parent, CopyCels(layer, frames, links), tilesets));
            }
        }
        return list;
    }

    /// <summary>
    /// 다른 문서에서 통째로 복사한 레이어(<see cref="CelClip.LayerCopies"/>)를 새 레이어로 붙인다(실행취소 한 단계): <paramref name="index"/> 자리
    /// (덩어리 안이면 그 최상위 레이어 위)에 최상위로, 자식째·설정(종류·크기·자리·효과·3D 모델·타일맵)째, 이름은 겹치지 않게. 셀은 프레임 차례 그대로
    /// (모자라는 프레임은 붙임, 일반 레이어는 복사한 문서의 캔버스 좌표 그대로 — <see cref="PasteCels"/>). 3D 레이어는 이 문서의 남는 프레임에도 마지막 프레임 모습을 둔다.
    /// 이미지만 복사한 것(<see cref="LayerCopy.Flat"/>)은 같은 문서여도 이렇게 붙고, 덩어리마다 그 그림의 일반 레이어 하나가 된다.
    /// 만든 덩어리 맨 위 레이어들을 돌려준다(복사본이 없으면 null).
    /// </summary>
    public List<Layer>? PasteLayerCopies(string label, CelClip clip, int index)
    {
        if (clip.LayerCopies is not { Count: > 0 } items) return null;
        var made = new List<Layer>(items.Count);
        var tops = new List<Layer>();
        Edit(label, ProjectChange.Layers | ProjectChange.Pixels | ProjectChange.Frames, () =>
        {
            int frameCount = items.Max(i => i.Cels.Length);
            while (_frames.Count < frameCount) AddFrame(_frames.Count);
            int at = TopLevelInsertIndex(index);
            foreach (var item in items)
            {
                var src = item.Source;
                var layer = item.Flat ? new Layer(UniqueLayerName(src.Name)) { Visible = src.Visible, Pivot = Sprite.DefaultPivot } : new Layer(UniqueLayerName(src.Name))
                {
                    Visible = src.Visible,
                    Opacity = src.Opacity,
                    BlendMode = src.BlendMode,
                    ClipToBelow = src.ClipToBelow,
                    IsMask = src.IsMask,
                    Kind = src.Kind,
                    Parent = item.Parent >= 0 ? made[item.Parent] : null,
                    Collapsed = src.Collapsed,
                    EffectsCollapsed = src.EffectsCollapsed,
                    AutoLayout = src.AutoLayout,
                    PartSize = src.PartSize,
                    PartOffset = src.PartOffset,
                    Pivot = src.Pivot,
                    PartBorder = src.PartBorder,
                    Effects = src.Effects,
                    Tiles = src.Tiles,
                    Model = src.Model,
                };
                foreach (var tileset in item.Tilesets) _tilesets.TryAdd(tileset.Key, tileset);
                _layers.Insert(at++, layer);
                made.Add(layer);
                if (item.Parent < 0) tops.Add(layer);
            }
            var cels = new List<(int Layer, int Frame, CelCopy? Cel)>();
            for (int i = 0; i < items.Count; i++)
            {
                var copies = items[i].Cels;
                if (copies.Length == 0) continue;
                int li = IndexOfReference(_layers, made[i]);
                for (int f = 0; f < _frames.Count; f++)
                    if ((f < copies.Length ? copies[f] : made[i].IsModel ? copies[^1] : null) is { } cel) cels.Add((li, f, cel));
            }
            if (cels.Count > 0) PasteCels(cels);
        });
        return tops;
    }

    /// <summary>레이어 통째 복사본이고 그 레이어들이 모두 이 프로젝트에 남아 있으면 그 레이어들(새 레이어로 복제해 붙임 — <see cref="DuplicateLayers"/>), 아니면 null.</summary>
    public IReadOnlyList<Layer>? ClipLayers(CelClip clip)
        => clip.SourceLayers is { Count: > 0 } sources && sources.All(l => IndexOf(l) >= 0) && clip.LayerCopies?.Any(c => c.Flat) != true ? sources : null;

    /// <summary>레이어들을 새 레이어로 복제한다(실행취소 한 단계, 원래 레이어 바로 위, 자식째, 이름 끝 숫자 +1). 만든 레이어를 처음 순서대로 돌려준다.</summary>
    public List<Layer> DuplicateLayers(string label, IReadOnlyList<Layer> sources)
    {
        var copies = new List<Layer>();
        Edit(label, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            foreach (var l in sources) copies.Add(DuplicateLayer(IndexOf(l)));
        });
        return copies;
    }

    /// <summary>
    /// 복사한 프레임 전체(<see cref="CopyFrames"/>)를 프레임 <paramref name="at"/>부터 끼워 넣는다(실행취소 한 단계, 길이도 복사한 그대로).
    /// 사라진 레이어의 셀과 놓을 수 없는 셀(<see cref="FitsCel"/>)은 뺀다. 링크째 복사한 셀은 같은 묶음(색)에 들어간다(묶음이 사라졌으면 붙인 프레임끼리 새 묶음).
    /// 3D 레이어는 복사한 프레임의 변형을 받고, 그 프레임에서 셀을 지웠으면(안 보임) 붙인 프레임에서도 안 보인다(<see cref="CelCopy.Hidden"/>).
    /// </summary>
    public void PasteFrames(string label, CelClip clip, int at)
    {
        Edit(label, ProjectChange.Frames | ProjectChange.Pixels | ProjectChange.Tags, () =>
        {
            var cels = new List<(int Layer, int Frame, CelCopy? Cel)>();
            for (int i = 0; i < clip.Frames.Count; i++)
            {
                AddFrame(at + i);
                SetFrameDuration(at + i, clip.Durations[i]);
                foreach (var (layer, cel) in clip.Frames[i])
                {
                    int l = IndexOf(layer);
                    if (l < 0) continue;
                    if (cel.Hidden) PutHiddenModel(layer, _frames[at + i], cel.ModelPose!.Value.Pose);
                    else if (FitsCel(layer, cel)) cels.Add((l, at + i, cel));
                }
            }
            if (cels.Count > 0) PasteCels(cels);
        });
    }

    /// <summary>
    /// 복사한 셀 묶음 <paramref name="rows"/>를 보이는 행 <paramref name="visibleRows"/>의 <paramref name="topRow"/>·프레임 <paramref name="start"/>부터 덮어쓴다
    /// (실행취소 한 단계, <see cref="WriteCelRows"/>). 쓴 칸 수를 돌려준다(0이어도 기록은 남는다).
    /// </summary>
    public int PasteCelBlock(string label, IReadOnlyList<CelCopy?[]> rows, int frameCount, IReadOnlyList<int> visibleRows, int topRow, int start)
        => Edit(label, ProjectChange.Pixels | ProjectChange.Frames, () => WriteCelRows(rows, frameCount, visibleRows, topRow, start));

    /// <summary>
    /// 셀 묶음(행 <paramref name="rowLayers"/>)을 보이는 행 <paramref name="visibleRows"/>의 <paramref name="toRow"/>부터 놓을 수 있는지: 행마다 놓을 자리가 있고
    /// 셀 크기가 같아야 한다(하나라도 안 맞으면 옮기지 않는다 — 그림이 사라지지 않게).
    /// </summary>
    public bool CanPlaceCelBlock(IReadOnlyList<int> rowLayers, IReadOnlyList<int> visibleRows, int toRow)
    {
        for (int i = 0; i < rowLayers.Count; i++)
        {
            int ti = toRow + i;
            if (ti >= visibleRows.Count || CelSize(_layers[rowLayers[i]]) != CelSize(_layers[visibleRows[ti]])) return false;
        }
        return true;
    }

    /// <summary>
    /// 셀 묶음(행 × 연속 프레임)을 보이는 행 <paramref name="toRow"/>·프레임 <paramref name="toFrame"/>로 옮기거나(<paramref name="copy"/>면 복사) 한다(실행취소 한 단계).
    /// 둘 다 링크 묶음을 지킨다(<see cref="WriteCelRows"/> — 같은 행이면 원래 묶음에 들어가고, 다른 행이면 옮긴 칸끼리 새 묶음). 놓을 수 있는지는 먼저 <see cref="CanPlaceCelBlock"/>로 본다.
    /// </summary>
    public void MoveCelBlock(string label, IReadOnlyList<int> rowLayers, int fromFrame, int frameCount, IReadOnlyList<int> visibleRows, int toRow, int toFrame, bool copy)
    {
        var frames = Enumerable.Range(fromFrame, frameCount).ToList();
        var data = CopyCelRows(rowLayers, frames);
        Edit(label, ProjectChange.Pixels | ProjectChange.Frames, () =>
        {
            if (!copy) ClearCels(BlockCels(rowLayers, frames));
            WriteCelRows(data, frameCount, visibleRows, toRow, toFrame);
        });
    }

    /// <summary>행(레이어 번호, 위→아래) × 프레임의 셀 사본을 담는다. <paramref name="links"/>면 링크 묶음도(<see cref="CopyCels"/>).</summary>
    private List<CelCopy?[]> CopyCelRows(IReadOnlyList<int> rowLayers, IReadOnlyList<int> frames, bool links = true)
        => [.. rowLayers.Select(l => CopyCels(_layers[l], frames, links))];

    /// <summary>행 × 프레임의 칸(겹친 행은 한 번).</summary>
    private static List<(int Layer, int Frame)> BlockCels(IReadOnlyList<int> rowLayers, IReadOnlyList<int> frames)
        => [.. rowLayers.Distinct().SelectMany(l => frames.Select(f => (l, f)))];

    /// <summary>칸들의 셀을 비운다(타일맵은 건너뜀, 3D 레이어는 그 프레임에서 안 보이게 — 변형은 그대로). <see cref="Edit(string, ProjectChange, Action)"/> 안에서 부른다.</summary>
    private void ClearCels(IEnumerable<(int Layer, int Frame)> cels)
    {
        foreach (var (l, f) in cels)
        {
            if (_layers[l].IsTilemap || IsCelEmpty(l, f)) continue;
            if (_layers[l].IsModel) _cels.Remove(new CelKey(_layers[l], _frames[f], ActiveKey(_layers[l])));
            else SetCel(l, f, null);
        }
    }

    /// <summary>
    /// 담아 둔 셀 묶음을 보이는 행 <paramref name="topRow"/>·프레임 <paramref name="start"/>부터 쓴다(빈 셀은 비움, 모자라는 프레임은 붙임).
    /// 놓는 칸은 그 셀만 갈아 끼우고, 링크째 담은 셀은 링크 묶음을 지킨다(<see cref="PasteCels"/> — 같은 행에 묶음이 남아 있으면 그 묶음에 들어감,
    /// 아니면 같은 묶음에서 온 칸끼리 새 묶음). 일반 레이어에는 크기가 다른 셀도 왼쪽 위를 맞춰 놓고(캔버스 밖으로 나간 픽셀은 캔버스 밖 그림),
    /// 레이어 크기가 다른 칸은 건너뛴다. 보이는 행 밖의 행도 건너뛴다. 쓴 칸 수를 돌려준다. <see cref="Edit(string, ProjectChange, Action)"/> 안에서 부른다.
    /// </summary>
    private int WriteCelRows(IReadOnlyList<CelCopy?[]> rows, int frameCount, IReadOnlyList<int> visibleRows, int topRow, int start)
    {
        while (_frames.Count < start + frameCount) AddFrame(_frames.Count);
        int written = 0;
        var place = new List<(int Layer, int Frame, CelCopy? Cel)>();
        for (int i = 0; i < rows.Count; i++)
        {
            int ti = topRow + i;
            if (ti < 0 || ti >= visibleRows.Count) continue;
            var target = _layers[visibleRows[ti]];
            int index = visibleRows[ti];
            var cels = rows[i];
            for (int k = 0; k < cels.Length; k++)
            {
                var cel = cels[k];
                if (cel is not null && !FitsCel(target, cel)) continue;
                written++;
                if (cel is not null || !IsCelEmpty(index, start + k)) place.Add((index, start + k, cel));
            }
        }
        if (place.Count > 0) PasteCels(place);
        return written;
    }

    /// <summary>
    /// 셀 사본을 레이어에 놓을 수 있는지: 일반 레이어는 크기가 달라도(캔버스 밖 그림으로 남음), 3D 레이어는 3D 셀 사본이면(크기가 달라도 다시 그림),
    /// 그 밖은 셀 크기가 같아야 한다.
    /// </summary>
    private bool FitsCel(Layer target, CelCopy cel)
        => target.IsModel ? cel.ModelPose is not null : target.Kind == LayerKind.Normal || cel.Image.Size == CelSize(target);

    /// <summary>복사한 효과를 효과 목록 끝에 붙일 모양으로: 맨 앞 효과는 앞 효과에 맞춰 자르기(<see cref="LayerEffect.ClipToPrevious"/>)를 끈다(붙일 자리의 앞 효과가 다르므로).</summary>
    public static LayerEffect[] EffectsForPaste(IReadOnlyList<LayerEffect> effects)
        => [.. effects.Select((effect, index) => index == 0 && effect.ClipToPrevious ? effect with { ClipToPrevious = false } : effect)];
}
