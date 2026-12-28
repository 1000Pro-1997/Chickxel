using System.Drawing;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Model;

// 영역(히트박스·액션 포인트·이름 붙인 영역)과 사용자 데이터(영역·태그·레이어의 글).
// 영역 목록은 바뀌지 않는 값의 목록이라 고칠 때마다 새 목록으로 바꿔 넣고, 실행취소 상태는 그 목록 참조만 담는다.
// 프레임을 더하기·지우기·옮기기·복제·늘리기 하면 프레임마다 보이던 모양이 그 프레임을 따라가게 키를 다시 놓고(FollowRegionFrames),
// 캔버스 크기 바꾸기·뒤집기·회전에서는 키의 모양을 같은 대응으로 옮긴다(MapRegionRects).
public sealed partial class SpriteProject
{
    private IReadOnlyList<Region> _regions = [];

    /// <summary>영역 목록(목록 차례 = 화면 목록·내보내기 차례). 바꿀 때는 <see cref="AddRegion"/>·<see cref="SetRegion"/> 등으로(실행취소됨).</summary>
    public IReadOnlyList<Region> Regions => _regions;

    public Region? FindRegion(string name) => _regions.FirstOrDefault(r => r.Name == name);

    /// <summary>겹치지 않는 영역 이름(<paramref name="baseName"/>이 비면 "region", 이미 있으면 번호를 붙임).</summary>
    public string UniqueRegionName(string baseName, Region? self = null)
    {
        baseName = CleanRegionName(baseName);
        if (baseName.Length == 0) baseName = "region";
        bool Taken(string n) => _regions.Any(r => !ReferenceEquals(r, self) && r.Name == n);
        if (!Taken(baseName)) return baseName;
        return NextNumberedName(baseName, Taken);
    }

    private static string CleanRegionName(string? name)
    {
        name = (name ?? "").Trim();
        return name.Length > Region.MaxNameLength ? name[..Region.MaxNameLength].TrimEnd() : name;
    }

    /// <summary>
    /// 영역을 더한다(<paramref name="index"/> 기본: 맨 끝): 프레임 <paramref name="frame"/>에 <paramref name="shape"/> 키 하나, 색은 차례대로.
    /// 이름이 비었거나 이미 있으면 <see cref="ArgumentException"/>(<see cref="UniqueRegionName"/> 사용), 한도(<see cref="Region.MaxCount"/>)를 넘으면 <see cref="InvalidOperationException"/>.
    /// </summary>
    public Region AddRegion(string name, RegionKind kind, int frame, RegionShape shape, Color32? color = null, int? index = null)
    {
        if (_regions.Count >= Region.MaxCount) throw new InvalidOperationException(DomainStrings.FormatRegion_TooMany(max: Region.MaxCount));
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, _frames.Count);
        var region = new Region(CleanRegionName(name), kind) { Color = color ?? Region.DefaultColors[_regions.Count % Region.DefaultColors.Count] }
            .WithKey(frame, shape);
        ValidateRegionName(region.Name, null);
        int at = Math.Clamp(index ?? _regions.Count, 0, _regions.Count);
        Edit(DomainStrings.Region_Add, ProjectChange.Regions, () =>
        {
            var list = _regions.ToList();
            list.Insert(at, region);
            _regions = list;
        });
        return region;
    }

    /// <summary>
    /// 영역 <paramref name="index"/>를 <paramref name="region"/>으로 바꿔 넣는다(이름·종류·색·사용자 데이터·키). 키는 프레임 범위 안으로, 모양은 종류에 맞게 고친다.
    /// 이름이 비었거나 다른 영역과 겹치면 <see cref="ArgumentException"/>. 같은 값이면 아무것도 하지 않는다.
    /// </summary>
    public void SetRegion(int index, Region region, string? label = null)
    {
        var old = _regions[index];
        var next = (region with { Name = CleanRegionName(region.Name) }).Normalized(_frames.Count);
        ValidateRegionName(next.Name, old);
        if (next.Equals(old)) return;
        Edit(label ?? DomainStrings.Region_Edit, ProjectChange.Regions, () =>
        {
            var list = _regions.ToList();
            list[index] = next;
            _regions = list;
        });
    }

    public void RemoveRegion(int index)
    {
        _ = _regions[index];
        Edit(DomainStrings.Region_Delete, ProjectChange.Regions, () =>
        {
            var list = _regions.ToList();
            list.RemoveAt(index);
            _regions = list;
        });
    }

    /// <summary>영역 차례 바꾸기(<paramref name="to"/> = 옮긴 뒤 자리).</summary>
    public void MoveRegion(int from, int to)
    {
        var region = _regions[from];
        to = Math.Clamp(to, 0, _regions.Count - 1);
        if (from == to) return;
        Edit(DomainStrings.Region_Move, ProjectChange.Regions, () =>
        {
            var list = _regions.ToList();
            list.RemoveAt(from);
            list.Insert(to, region);
            _regions = list;
        });
    }

    /// <summary>프레임 <paramref name="frame"/>에 키를 넣거나 바꾼다(<paramref name="shape"/> null = '없음' 키 — 그 프레임부터 영역이 없음).</summary>
    public void SetRegionKey(int index, int frame, RegionShape? shape)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, _frames.Count);
        SetRegion(index, _regions[index].WithKey(frame, shape), DomainStrings.Region_SetKey);
    }

    /// <summary>프레임 <paramref name="frame"/>의 키를 뺀다(그 프레임부터는 앞 키의 모양이 이어지고, 앞 키가 없으면 영역이 없음).</summary>
    public void RemoveRegionKey(int index, int frame) => SetRegion(index, _regions[index].WithoutKey(frame), DomainStrings.Region_RemoveKey);

    /// <summary>
    /// 프레임 <paramref name="frame"/>에서 보이는 모양을 바꾼다(캔버스에서 끌기·숫자 입력): 그 프레임의 모양을 정하는 키를 고치고
    /// (<see cref="Region.WithShapeAt"/> — 그 키가 이어지는 프레임이 함께 바뀜), 영역이 없는 프레임이면 그 프레임에 키를 넣는다.
    /// </summary>
    public void SetRegionShape(int index, int frame, RegionShape shape)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, _frames.Count);
        SetRegion(index, _regions[index].WithShapeAt(frame, shape), DomainStrings.Region_Shape);
    }

    private void ValidateRegionName(string name, Region? self)
    {
        if (name.Length == 0) throw new ArgumentException(DomainStrings.Region_EmptyName, nameof(name));
        if (_regions.Any(r => !ReferenceEquals(r, self) && r.Name == name))
            throw new ArgumentException(DomainStrings.FormatRegion_DuplicateName(name: name), nameof(name));
    }

    /// <summary>파일 읽기용: 영역 목록을 그대로 넣는다(값은 부르는 쪽이 바르게 고친 것).</summary>
    internal void SetRegionsRaw(IReadOnlyList<Region> regions) => _regions = regions;

    // ───────────── 사용자 데이터 ─────────────

    /// <summary>레이어의 사용자 데이터(게임 코드가 읽을 자유로운 글 — Aseprite 형식 JSON <c>meta.layers</c>의 <c>data</c>)를 바꾼다. null·빈 글이면 없앤다.</summary>
    public void SetLayerUserData(int layerIndex, string? text)
    {
        var layer = _layers[layerIndex];
        text = Region.TrimUserData(text);
        if (layer.UserData == text) return;
        Edit(DomainStrings.Region_UserData, ProjectChange.Layers, () => layer.UserData = text);
    }

    /// <summary>태그의 사용자 데이터(Aseprite 형식 JSON <c>meta.frameTags</c>의 <c>data</c>)를 바꾼다. null·빈 글이면 없앤다.</summary>
    public void SetTagUserData(int tagIndex, string? text)
    {
        var tag = _tags[tagIndex];
        text = Region.TrimUserData(text);
        if (tag.UserData == text) return;
        Edit(DomainStrings.Region_UserData, ProjectChange.Tags, () => tag.UserData = text);
    }

    // ───────────── 프레임·캔버스 변경을 따라가기 ─────────────

    /// <summary>편집 전 프레임 차례(영역이 있을 때만 — 없으면 null). <see cref="FollowRegionFrames"/>에 넘긴다.</summary>
    private Frame[]? RegionFrameOrder() => _regions.Count > 0 ? _frames.ToArray() : null;

    /// <summary>
    /// 편집으로 프레임 차례가 바뀌었으면(더하기·지우기·옮기기·복제·늘리기) 프레임마다 보이던 영역 모양이 그 프레임을 따라가게 키를 다시 놓는다:
    /// 남은 프레임과 사본(<see cref="Frame.CopiedFrom"/>)은 원래 프레임에서 보이던 모양 그대로, 새 빈 프레임은 앞 프레임의 모양이 이어진다.
    /// 원래 키가 있던 프레임은 키를 그대로 두고, 앞 프레임과 모양이 달라지는 자리에만 키를 더 넣는다.
    /// </summary>
    private void FollowRegionFrames(Frame[]? before)
    {
        if (before is not null && _regions.Count > 0 && !before.AsSpan().SequenceEqual(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_frames)))
        {
            var oldIndex = new Dictionary<Frame, int>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < before.Length; i++) oldIndex[before[i]] = i;
            // 새 자리 → 그 프레임(사본이면 원본)의 예전 번호(새 빈 프레임은 −1), 원래 프레임 그대로인지
            var source = new (int Index, bool Original)[_frames.Count];
            for (int i = 0; i < source.Length; i++)
            {
                var frame = _frames[i];
                bool original = true;
                while (frame is not null && !oldIndex.ContainsKey(frame))
                {
                    frame = frame.CopiedFrom;
                    original = false;
                }
                source[i] = (frame is null ? -1 : oldIndex[frame], original);
            }
            _regions = _regions.Select(r => FollowFrames(r, source)).ToArray();
        }
        foreach (var frame in _frames) frame.CopiedFrom = null;
    }

    private static Region FollowFrames(Region region, (int Index, bool Original)[] source)
    {
        var keys = new List<RegionKey>();
        RegionShape? shown = null;
        for (int i = 0; i < source.Length; i++)
        {
            var (old, original) = source[i];
            if (old < 0) continue;
            var want = region.ShapeAt(old);
            bool own = original && region.HasKey(old);
            if (!own && want == shown) continue;
            // 이미 없는데 또 '없음'인 키는 두지 않는다
            if (want is not null || shown is not null) keys.Add(new RegionKey(i, want));
            shown = want;
        }
        return region with { Keys = keys };
    }

    /// <summary>
    /// 모든 영역 키의 모양을 <paramref name="map"/>(변환 전 캔버스 사각형 → 변환 뒤 — 점·피벗은 크기 0인 사각형)으로 옮긴다
    /// (캔버스 크기 바꾸기·자르기·뒤집기·회전). 상자는 가로·세로 1 이상으로 남는다. Edit 안에서.
    /// </summary>
    private void MapRegionRects(Func<Rectangle, Rectangle> map)
    {
        if (_regions.Count == 0) return;
        RegionShape Map(RegionShape s, RegionKind kind)
        {
            var b = map(s.Bounds);
            Rectangle? center = null;
            Point? pivot = null;
            if (s.Center is { } c)
            {
                var moved = map(new Rectangle(s.Bounds.X + c.X, s.Bounds.Y + c.Y, c.Width, c.Height));
                center = new Rectangle(moved.X - b.X, moved.Y - b.Y, moved.Width, moved.Height);
            }
            if (s.Pivot is { } p)
            {
                var moved = map(new Rectangle(s.Bounds.X + p.X, s.Bounds.Y + p.Y, 0, 0));
                pivot = new Point(moved.X - b.X, moved.Y - b.Y);
            }
            return new RegionShape(b, center, pivot).Normalized(kind);
        }
        _regions = _regions.Select(r => r with { Keys = r.Keys.Select(k => k.Shape is { } s ? new RegionKey(k.Frame, Map(s, r.Kind)) : k).ToArray() }).ToArray();
    }

    // ───────────── 실행취소 상태 ─────────────

    /// <summary>실행취소 상태에 담는 영역 목록과 사용자 데이터(빈 글은 담지 않음).</summary>
    private sealed record AnnotationState(IReadOnlyList<Region> Regions, (Layer Layer, string Data)[] LayerData, (AnimationTag Tag, string Data)[] TagData)
    {
        public static readonly AnnotationState Empty = new([], [], []);

        public static AnnotationState Capture(SpriteProject p)
        {
            var layers = p._layers.Where(l => l.UserData.Length > 0).Select(l => (l, l.UserData)).ToArray();
            var tags = p._tags.Where(t => t.UserData.Length > 0).Select(t => (t, t.UserData)).ToArray();
            return p._regions.Count == 0 && layers.Length == 0 && tags.Length == 0 ? Empty : new(p._regions, layers, tags);
        }

        /// <summary>되돌린다(레이어·태그 목록을 되돌린 뒤에 부름).</summary>
        public void Restore(SpriteProject p)
        {
            p._regions = Regions;
            foreach (var layer in p._layers) layer.UserData = "";
            foreach (var (layer, data) in LayerData) layer.UserData = data;
            foreach (var tag in p._tags) tag.UserData = "";
            foreach (var (tag, data) in TagData) tag.UserData = data;
        }

        public HistoryAnnotationsDto? ToDto(HistoryIdTable ids) => ReferenceEquals(this, Empty) ? null : new()
        {
            Regions = ProjectIO.RegionDto.From(Regions),
            LayerData = LayerData.Length == 0 ? null : LayerData.Select(d => new HistoryUserDataDto { Id = ids.Of(d.Layer), Data = d.Data }).OrderBy(d => d.Id).ToList(),
            TagData = TagData.Length == 0 ? null : TagData.Select(d => new HistoryUserDataDto { Id = ids.Of(d.Tag), Data = d.Data }).OrderBy(d => d.Id).ToList(),
        };

        public static AnnotationState FromDto(HistoryAnnotationsDto? d, HistoryResolver r, int frameCount)
        {
            if (d is null) return Empty;
            return new(
                ProjectIO.RegionDto.Read(d.Regions, frameCount, null),
                (d.LayerData ?? []).Select(x => (r.Layer(x.Id), Region.TrimUserData(x.Data))).ToArray(),
                (d.TagData ?? []).Select(x => (r.Tag(x.Id), Region.TrimUserData(x.Data))).ToArray());
        }
    }

    private sealed partial class Snapshot
    {
        /// <summary>영역 목록과 사용자 데이터.</summary>
        private AnnotationState _annotations = AnnotationState.Empty;
    }
}

/// <summary>기록 상태의 영역 목록과 사용자 데이터(없으면 상태에서 생략 — 예전 기록).</summary>
internal sealed class HistoryAnnotationsDto
{
    public List<ProjectIO.RegionDto>? Regions { get; set; }
    /// <summary>사용자 데이터가 있는 레이어(번호, 글).</summary>
    public List<HistoryUserDataDto>? LayerData { get; set; }
    /// <summary>사용자 데이터가 있는 태그(번호, 글).</summary>
    public List<HistoryUserDataDto>? TagData { get; set; }
}

internal sealed class HistoryUserDataDto
{
    public int Id { get; set; }
    public string Data { get; set; } = "";
}
