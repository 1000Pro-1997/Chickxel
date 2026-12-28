using System.Drawing;
using System.Numerics;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using IndexedPalette = Chickxel.Core.Edit.IndexedPalette;

namespace Chickxel.Core.IO;

/// <summary>
/// Aseprite 파일을 문서로 옮긴 결과.
/// </summary>
/// <param name="Project">새 문서(경로 없음, 실행취소 기록 없음).</param>
/// <param name="Warnings">그대로 옮기지 못한 것(화면이 한 번 알림). 없으면 빈 목록.</param>
/// <param name="Source">읽은 파일 내용 그대로(문서에 자리가 없어 옮기지 못한 값 — 셀 z-index·셀 사용자 데이터·팔레트 색 이름 등 — 도 여기 있다).</param>
/// <param name="Layers">파일의 레이어 번호 → 문서의 레이어(가져오지 않은 참조 레이어·모르는 종류는 null).</param>
public sealed record AsepriteImportResult(SpriteProject Project, IReadOnlyList<string> Warnings, AsepriteFile Source, IReadOnlyList<Layer?> Layers);

/// <summary>
/// Aseprite 파일(<see cref="AsepriteFile"/>) → 문서(<see cref="SpriteProject"/>).
/// <list type="bullet">
/// <item>레이어 나무: 그룹 → 그림 없는 부모 레이어(자리 있는 레이어, 캔버스 크기), 그룹 안의 레이어 → 자식(모든 프레임 그림을 감싸는 영역의 자리 있는 레이어),
/// 최상위 레이어 → 일반 레이어. 그리는 차례(아래 → 위)는 Aseprite와 같다.</item>
/// <item>셀: 캔버스 좌표 그대로(음수·캔버스 밖은 캔버스 밖 그림으로 남음), 셀 불투명도는 픽셀 알파에 곱하고, 링크 셀은 같은 그림을 같이 쓴다.</item>
/// <item>색 모드: 인덱스 색 파일은 인덱스 문서(문서 팔레트 = 파일 팔레트, 칸 차례 그대로)가 되고, RGBA 파일은 RGB 문서에 파일 팔레트를 문서 팔레트(색 목록)로 들인다.
/// 회색은 RGBA로 바꾼다(R=G=B). 셀 픽셀은 그 프레임의 팔레트 색이고 배경 레이어가 아니면 투명 번호는 투명이다.</item>
/// <item>타일맵 레이어는 타일셋 그림으로 펼친 보통 레이어 픽셀이 된다(뒤집기·대각선 뒤집기 비트 포함).</item>
/// <item>보이기·잠금·레이어 불투명도·블렌드 모드(그룹은 부모 레이어의 불투명도·블렌드 모드)·프레임 길이·태그(이름·범위·방향·되풀이·색)를 옮긴다.</item>
/// <item>슬라이스 → 영역(상자: 이름·색·프레임별 키·9-slice 가운데 칸·피벗), 레이어·태그·슬라이스의 사용자 데이터(글) → 레이어·태그·영역의 사용자 데이터.</item>
/// <item>참조 레이어는 가져오지 않고, z-index·왕복 역방향·되풀이 횟수·모르는 블렌드 모드·자리가 없는 사용자 데이터(문서·셀의 글, 색, 속성 표)처럼
/// 옮기지 못한 것은 경고로 돌려준다.</item>
/// </list>
/// </summary>
public static class AsepriteImport
{
    /// <summary>
    /// 문서에 남는 셀 픽셀 합 한도(가장 큰 캔버스 한 장): 일반 레이어 셀은 캔버스 크기라 작은 셀 여러 개가 큰 캔버스에서 수 GB로 불어나지 않게 한다.
    /// </summary>
    public const long MaxDocumentPixels = (long)PixelImage.MaxSize * PixelImage.MaxSize;

    /// <summary>파일을 읽어 문서로 옮긴다. 읽을 수 없으면 <see cref="InvalidDataException"/>.</summary>
    public static AsepriteImportResult Load(string path)
        => ImportGuard.Run(() => ToProject(AsepriteReader.Load(path)), () => CoreStrings.Aseprite_Truncated);

    /// <summary>
    /// 프레임마다 보이는 레이어를 합친 그림과 길이(<paramref name="maxFrames"/>까지 — 썸네일은 1, 그림으로만 쓸 때). 문서로 연 뒤 합친 것과 같은 그림이다
    /// (블렌드 모드·그룹 불투명도 반영, 인덱스 색 파일은 인덱스 문서의 색).
    /// 프레임마다 캔버스 크기 그림이 생기므로 그 합(프레임 수 × 캔버스 — 합칠 때 따로 모아 얹는 그룹이 겹친 단계마다 잡는 작업 그림도 한 장씩 셈)이
    /// <see cref="MaxDocumentPixels"/>를 넘으면 <see cref="InvalidDataException"/>(셀이 없거나 작아도 캔버스가 크고 프레임이 많은 작은 파일이 수십 GB를 잡지 않게).
    /// </summary>
    public static DecodedAnimation Decode(string path, int maxFrames = int.MaxValue)
        => ImportGuard.Run(() => Decode(AsepriteReader.Load(path, maxFrames)), () => CoreStrings.Aseprite_Truncated);

    private static DecodedAnimation Decode(AsepriteFile file)
    {
        long canvas = (long)file.Width * file.Height;
        if (file.Frames.Count * canvas > MaxDocumentPixels)
            throw new InvalidDataException(CoreStrings.FormatAseprite_TooMuchData(limit: MaxDocumentPixels * 4 / (1024 * 1024)));
        var project = ToProject(file).Project;
        if ((file.Frames.Count + ImportGuard.ScratchLevels(project)) * canvas > MaxDocumentPixels)
            throw new InvalidDataException(CoreStrings.FormatAseprite_TooMuchData(limit: MaxDocumentPixels * 4 / (1024 * 1024)));
        var images = new List<PixelImage>(project.Frames.Count);
        for (int f = 0; f < project.Frames.Count; f++) images.Add(project.Flatten(f));
        return new DecodedAnimation(project.Width, project.Height, images, [.. project.Frames.Select(f => f.DurationMs)]);
    }

    /// <summary>
    /// 셀 하나가 실제로 그려지는 모양: 픽셀을 가진 셀(<paramref name="Data"/>)과 자리·불투명도·팔레트. 링크 셀은 가리키는 셀과 같은 객체를 같이 쓴다
    /// (그림은 놓을 때마다 풀어 쓰고 버린다 — 파일의 모든 셀 그림을 한꺼번에 들고 있지 않게).
    /// </summary>
    private sealed class Placement(AsepriteCel data, int x, int y, byte opacity, IReadOnlyList<Color32> palette)
    {
        public AsepriteCel Data { get; } = data;
        public int X { get; } = x;
        public int Y { get; } = y;
        public byte Opacity { get; } = opacity;
        public IReadOnlyList<Color32> Palette { get; } = palette;
    }

    public static AsepriteImportResult ToProject(AsepriteFile file)
    {
        var project = SpriteProject.CreateBlank(file.Width, file.Height);
        foreach (var f in file.Frames) project.AddFrameRaw(new Frame { DurationMs = f.DurationMs });
        var notes = new Notes();
        var names = new ImportLayerNames();

        // 레이어(파일 차례 = 아래 → 위). 참조 레이어·모르는 종류는 만들지 않는다.
        var layers = new Layer?[file.Layers.Count];
        foreach (var source in file.Layers)
        {
            if (source.Kind == AsepriteLayerKind.Unknown)
            {
                notes.UnknownLayers++;
                continue;
            }
            if (source.Reference && source.Kind != AsepriteLayerKind.Group)
            {
                notes.ReferenceLayers++;
                continue;
            }
            var name = source.Name.Trim();
            var layer = new Layer(names.Unique(name.Length == 0 ? names.Next() : name))
            {
                Visible = source.Visible,
                Locked = !source.Editable,
                Opacity = source.Opacity,
                BlendMode = ToBlendMode(source.BlendMode),
            };
            if (source.Kind == AsepriteLayerKind.Group)
            {
                layer.Kind = LayerKind.Part;
                layer.PartSize = project.Size;
                layer.PartOffset = Point.Empty;
                layer.Collapsed = source.Collapsed;
            }
            if (source.UnknownBlendMode) notes.Blended.Add(layer.Name);
            if (!string.IsNullOrEmpty(source.UserData?.Text))
            {
                layer.UserData = Region.TrimUserData(source.UserData.Text);
                notes.PlacedTexts++;
            }
            if (source.Kind == AsepriteLayerKind.Tilemap) notes.Tilemaps++;
            layers[source.Index] = layer;
            project.AddLayerRaw(layer);
        }
        for (int i = 0; i < layers.Length; i++)
            if (layers[i] is { } layer && file.Layers[i].ParentIndex is >= 0 and var parent) layer.Parent = layers[parent];
        // 불투명도·블렌드 모드가 있는 그룹은 합칠 때 겹친 단계마다 캔버스 크기 작업 그림을 잡는다: 큰 캔버스에서 그 합이 한도를 넘으면 그림을 풀기 전에 끝낸다.
        if (ImportGuard.MaxScratchLevels(project, MaxDocumentPixels) is var allowed && ImportGuard.ScratchLevels(project) > allowed)
            throw new InvalidDataException(CoreStrings.FormatAseprite_TooDeep(max: allowed));
        // 그룹을 따로 합치는 파일(머리 플래그 2): Aseprite는 그룹마다 따로 합친 뒤 얹으므로 그룹 안의 블렌드 모드는 그룹 안 그림과만 섞인다.
        // 문서의 부모 레이어는 불투명도·블렌드 모드가 있을 때만 따로 합친다 — 보통 모드·불투명도 255인 그룹 안의 블렌드 모드 레이어는 그룹 밖 그림과도 섞인다.
        if ((file.Flags & 2) != 0)
            foreach (var layer in layers)
                if (layer is { BlendMode: not LayerBlendMode.Normal, Parent: { Opacity: 255, BlendMode: LayerBlendMode.Normal } }) notes.GroupBlended.Add(layer.Name);

        // 셀을 레이어마다 프레임 차례로 모은다(링크는 같은 레이어의 앞 프레임 셀을 가리킨다).
        var rows = new Dictionary<int, List<(int Frame, Placement Cel)>>();
        var placed = new Dictionary<(int Layer, int Frame), Placement>();
        for (int f = 0; f < file.Frames.Count; f++)
            foreach (var cel in file.Frames[f].Cels)
            {
                if (layers[cel.LayerIndex] is null) continue;
                if (cel.ZIndex != 0) notes.ZIndex = true;
                if (Resolve(file, cel, f, placed) is not { } placement)
                {
                    notes.BrokenLinks++;
                    continue;
                }
                placed[(cel.LayerIndex, f)] = placement;
                if (!rows.TryGetValue(cel.LayerIndex, out var row)) rows[cel.LayerIndex] = row = [];
                // 같은 칸에 셀 덩어리가 둘이면 나중 것(줄은 프레임 차례로 쌓이므로 같은 칸의 앞 것은 줄의 맨 끝이다)
                if (row.Count > 0 && row[^1].Frame == f) row[^1] = (f, placement);
                else row.Add((f, placement));
            }

        // 문서에 남을 셀 픽셀을 그림을 풀기 전에 어림해(셀 영역 기준 — 실제보다 작지 않음) 한도를 넘으면 아무것도 잡지 않고 끝낸다.
        var canvas = project.Bounds;
        var keep = project.OverflowBounds;
        long pixels = 0;
        foreach (var (index, row) in rows)
        {
            pixels += layers[index]!.Parent is null ? NormalPixels(file, row, canvas, keep) : PartPixels(file, row, keep);
            if (pixels > MaxDocumentPixels)
                throw new InvalidDataException(CoreStrings.FormatAseprite_DocumentTooLarge(width: file.Width, height: file.Height, limit: MaxDocumentPixels * 4 / (1024 * 1024)));
        }

        var renderer = new Renderer(file, notes);
        foreach (var (index, row) in rows)
        {
            var layer = layers[index]!;
            if (layer.Parent is null) PlaceNormal(project, layer, row, renderer);
            else PlacePart(project, layer, row, renderer);
            project.ColorLinksRaw(layer);
        }
        // 그룹 안의 빈 레이어도 자리 있는 레이어여야 나무에 든다(그림이 없으면 캔버스 크기).
        foreach (var layer in layers)
            if (layer is { Parent: not null, Kind: LayerKind.Normal })
            {
                layer.Kind = LayerKind.Part;
                layer.PartSize = project.Size;
                layer.PartOffset = Point.Empty;
            }
        project.NormalizeHierarchy();

        AddTags(project, file, notes);
        AddRegions(project, file, notes);
        ApplyColorMode(project, file, notes);
        return new AsepriteImportResult(project, notes.Build(file), file, layers);
    }

    /// <summary>
    /// 셀이 그려지는 모양을 정한다. 링크 셀은 가리키는 앞 프레임 셀과 같은 객체를 돌려주고(자리·불투명도·팔레트가 같을 때 — 다르면 그 그림으로 따로),
    /// 가리키는 셀이 없으면(뒤 프레임·자기 자신·빈 칸) null.
    /// </summary>
    private static Placement? Resolve(AsepriteFile file, AsepriteCel cel, int frame, Dictionary<(int Layer, int Frame), Placement> placed)
    {
        var palette = file.Frames[frame].Palette;
        if (cel.Kind != AsepriteCelKind.Linked) return new Placement(cel, cel.X, cel.Y, cel.Opacity, palette);
        if (cel.LinkedFrame >= frame || !placed.TryGetValue((cel.LayerIndex, cel.LinkedFrame), out var target)) return null;
        bool samePalette = file.ColorMode != AsepriteColorMode.Indexed || ReferenceEquals(target.Palette, palette);
        return target.X == cel.X && target.Y == cel.Y && target.Opacity == cel.Opacity && samePalette
            ? target
            : new Placement(target.Data, cel.X, cel.Y, cel.Opacity, palette);
    }

    /// <summary>셀이 차지하는 캔버스 영역(그림 셀은 픽셀 크기, 타일맵 셀은 칸 수 × 타일 크기 — 타일셋 그림이 없으면 빈 영역).</summary>
    private static Rectangle CelRect(AsepriteFile file, Placement cel)
    {
        var data = cel.Data;
        long w = data.Width, h = data.Height;
        if (data.Pixels is null)
        {
            if (file.FindTileset(file.Layers[data.LayerIndex].TilesetId) is not { Pixels: not null } tileset) return Rectangle.Empty;
            // 타일셋 그림은 펼칠 때 통째로 RGBA로 바꿔 둔다(인덱스·회색은 파일의 4·2배): 문서 한도보다 큰 타일셋은 잡기 전에 끝낸다.
            if ((long)tileset.TileWidth * tileset.TileHeight * tileset.TileCount > MaxDocumentPixels)
                throw new InvalidDataException(CoreStrings.FormatAseprite_TooMuchData(limit: MaxDocumentPixels * 4 / (1024 * 1024)));
            w *= tileset.TileWidth;
            h *= tileset.TileHeight;
            if (w > PixelImage.MaxSize || h > PixelImage.MaxSize)
                throw new InvalidDataException(CoreStrings.FormatAseprite_CelTooLarge(width: w, height: h, max: PixelImage.MaxSize));
        }
        return new Rectangle(cel.X, cel.Y, (int)w, (int)h);
    }

    /// <summary>일반 레이어 한 줄이 문서에 남길 픽셀(어림): 그림마다(링크는 한 번) 캔버스에 걸치면 캔버스 한 장, 밖으로 나가면 남기는 범위 안의 그 영역만큼 더.</summary>
    private static long NormalPixels(AsepriteFile file, List<(int Frame, Placement Cel)> row, Rectangle canvas, Rectangle keep)
    {
        long pixels = 0;
        var seen = new HashSet<Placement>(ReferenceEqualityComparer.Instance);
        foreach (var (_, cel) in row)
        {
            if (!seen.Add(cel)) continue;
            var at = CelRect(file, cel);
            if (at.IsEmpty) continue;
            if (at.IntersectsWith(canvas)) pixels += (long)canvas.Width * canvas.Height;
            if (!canvas.Contains(at) && Rectangle.Intersect(at, keep) is { IsEmpty: false } outside) pixels += (long)outside.Width * outside.Height;
        }
        return pixels;
    }

    /// <summary>자리 있는 레이어 한 줄이 문서에 남길 픽셀(어림): 모든 셀 영역(남기는 범위 안)을 감싸는 영역 × 그림 수(링크는 한 번).</summary>
    private static long PartPixels(AsepriteFile file, List<(int Frame, Placement Cel)> row, Rectangle keep)
    {
        var area = Rectangle.Empty;
        var seen = new HashSet<Placement>(ReferenceEqualityComparer.Instance);
        foreach (var (_, cel) in row)
        {
            if (!seen.Add(cel)) continue;
            var at = Rectangle.Intersect(CelRect(file, cel), keep);
            if (!at.IsEmpty) area = area.IsEmpty ? at : Rectangle.Union(area, at);
        }
        return (long)area.Width * area.Height * seen.Count;
    }

    /// <summary>최상위 레이어 → 일반 레이어: 셀은 캔버스 크기, 캔버스 밖으로 나간 픽셀은 캔버스 밖 그림.</summary>
    private static void PlaceNormal(SpriteProject project, Layer layer, List<(int Frame, Placement Cel)> row, Renderer renderer)
    {
        var first = new Dictionary<Placement, int>(ReferenceEqualityComparer.Instance);
        foreach (var (f, cel) in row)
        {
            if (first.TryGetValue(cel, out int from)) project.ShareCelRaw(layer, project.Frames[from], project.Frames[f]);
            else
            {
                first[cel] = f;
                if (renderer.Render(cel) is { } image) project.SetFullCelRaw(layer, project.Frames[f], image, new Point(cel.X, cel.Y));
            }
        }
    }

    /// <summary>
    /// 그룹 안의 레이어 → 자리 있는 레이어: 모든 프레임 그림(남기는 범위 안)을 감싸는 영역이 레이어 크기·자리이고 셀은 그 크기다
    /// (앱에서 일반 레이어를 부모에 넣을 때와 같은 모양 — 그림이 없으면 캔버스 크기). 영역을 먼저 재고 그림은 놓을 때 다시 푼다.
    /// </summary>
    private static void PlacePart(SpriteProject project, Layer layer, List<(int Frame, Placement Cel)> row, Renderer renderer)
    {
        var keep = project.OverflowBounds;
        var area = Rectangle.Empty;
        var bounds = new Dictionary<Placement, Rectangle>(ReferenceEqualityComparer.Instance);
        foreach (var (_, cel) in row)
        {
            if (bounds.ContainsKey(cel)) continue;
            var opaque = Rectangle.Empty;
            if (renderer.Render(cel) is { } image)
            {
                opaque = image.GetOpaqueBounds();
                opaque.Offset(cel.X, cel.Y);
                opaque.Intersect(keep);
            }
            bounds[cel] = opaque;
            if (!opaque.IsEmpty) area = area.IsEmpty ? opaque : Rectangle.Union(area, opaque);
        }
        if (area.IsEmpty) area = project.Bounds;
        layer.Kind = LayerKind.Part;
        layer.PartSize = area.Size;
        layer.PartOffset = area.Location;
        var images = new Dictionary<Placement, PixelImage>(ReferenceEqualityComparer.Instance);
        foreach (var (f, cel) in row)
        {
            if (bounds[cel].IsEmpty) continue;
            if (!images.TryGetValue(cel, out var image))
            {
                image = new PixelImage(area.Width, area.Height);
                image.Blit(renderer.Render(cel)!, cel.X - area.X, cel.Y - area.Y);
                images[cel] = image;
            }
            project.SetCelRaw(layer, project.Frames[f], image);
        }
    }

    private static void AddTags(SpriteProject project, AsepriteFile file, Notes notes)
    {
        int count = project.Frames.Count;
        foreach (var tag in file.Tags)
        {
            int from = Math.Min(tag.From, tag.To), to = Math.Max(tag.From, tag.To);
            // 앞쪽 프레임만 읽었을 때(썸네일) 뒤쪽 태그는 건너뛴다.
            if (from >= count) continue;
            var added = new AnimationTag(project.UniqueTagName(tag.Name), from, Math.Min(to, count - 1))
            {
                Direction = tag.Direction switch
                {
                    AsepriteTagDirection.Reverse => TagDirection.Reverse,
                    AsepriteTagDirection.PingPong or AsepriteTagDirection.PingPongReverse => TagDirection.PingPong,
                    _ => TagDirection.Forward,
                },
                Loop = tag.Repeat == 0,
                // 색을 고르지 않은 Aseprite 태그는 검정이다: 그때는 새 태그처럼 차례 색을 준다.
                Color = tag.Color is { R: 0, G: 0, B: 0 } ? AnimationTag.DefaultColors[project.Tags.Count % AnimationTag.DefaultColors.Count] : tag.Color.WithAlpha(255),
            };
            if (!string.IsNullOrEmpty(tag.UserData?.Text))
            {
                added.UserData = Region.TrimUserData(tag.UserData.Text);
                notes.PlacedTexts++;
            }
            if (tag.Direction == AsepriteTagDirection.PingPongReverse) notes.PingPongReverse.Add(added.Name);
            if (tag.Repeat > 1) notes.Repeats.Add(added.Name);
            project.AddTagRaw(added);
        }
    }

    /// <summary>Aseprite 블렌드 모드 → 문서의 블렌드 모드(19개가 하나씩 대응한다 — 두 열거형은 값 차례가 달라 이름으로 맞춘다).</summary>
    private static LayerBlendMode ToBlendMode(AsepriteBlendMode mode) => mode switch
    {
        AsepriteBlendMode.Multiply => LayerBlendMode.Multiply,
        AsepriteBlendMode.Screen => LayerBlendMode.Screen,
        AsepriteBlendMode.Overlay => LayerBlendMode.Overlay,
        AsepriteBlendMode.Darken => LayerBlendMode.Darken,
        AsepriteBlendMode.Lighten => LayerBlendMode.Lighten,
        AsepriteBlendMode.ColorDodge => LayerBlendMode.ColorDodge,
        AsepriteBlendMode.ColorBurn => LayerBlendMode.ColorBurn,
        AsepriteBlendMode.HardLight => LayerBlendMode.HardLight,
        AsepriteBlendMode.SoftLight => LayerBlendMode.SoftLight,
        AsepriteBlendMode.Difference => LayerBlendMode.Difference,
        AsepriteBlendMode.Exclusion => LayerBlendMode.Exclusion,
        AsepriteBlendMode.Hue => LayerBlendMode.Hue,
        AsepriteBlendMode.Saturation => LayerBlendMode.Saturation,
        AsepriteBlendMode.Color => LayerBlendMode.Color,
        AsepriteBlendMode.Luminosity => LayerBlendMode.Luminosity,
        AsepriteBlendMode.Addition => LayerBlendMode.Addition,
        AsepriteBlendMode.Subtract => LayerBlendMode.Subtract,
        AsepriteBlendMode.Divide => LayerBlendMode.Divide,
        _ => LayerBlendMode.Normal,
    };

    /// <summary>
    /// 슬라이스 → 영역(상자). 키는 프레임 번호 그대로(그 프레임부터 다음 키 앞까지), 크기 0인 키는 '없음' 키, 9-slice 가운데 칸·피벗은 영역 모양의 같은 자리로,
    /// 색은 슬라이스 색(없으면 차례 색 — 색 없는 슬라이스는 캔버스에서 보이지 않으므로), 글은 영역의 사용자 데이터로 간다.
    /// Aseprite는 슬라이스를 목록(화면·JSON 내보내기)의 거꾸로 차례로 파일에 적으므로 파일의 뒤에서부터 넣는다.
    /// 어느 프레임에도 모양이 없거나 영역 수 한도(<see cref="Region.MaxCount"/>)를 넘는 슬라이스는 넣지 않는다(경고).
    /// </summary>
    private static void AddRegions(SpriteProject project, AsepriteFile file, Notes notes)
    {
        for (int i = file.Slices.Count - 1; i >= 0; i--)
        {
            var slice = file.Slices[i];
            var keys = new RegionKey[slice.Keys.Count];
            for (int k = 0; k < keys.Length; k++)
            {
                var key = slice.Keys[k];
                keys[k] = new RegionKey(key.Frame, key.Bounds is { Width: > 0, Height: > 0 } ? new RegionShape(key.Bounds, key.Center, key.Pivot) : null);
            }
            var text = slice.UserData?.Text;
            var region = new Region(slice.Name, RegionKind.Box)
            {
                Color = slice.UserData?.Color is { A: > 0 } color ? color : Region.DefaultColors[project.Regions.Count % Region.DefaultColors.Count],
                UserData = text ?? "",
                Keys = keys,
            };
            if (project.AddRegionRaw(region) is null) notes.SkippedSlices++;
            else if (!string.IsNullOrEmpty(text)) notes.PlacedTexts++;
        }
    }

    /// <summary>
    /// 문서의 색 모드와 문서 팔레트를 정한다(셀을 다 놓은 뒤).
    /// <list type="bullet">
    /// <item>인덱스 색 파일 → 인덱스 문서: 문서 팔레트 = 파일 팔레트의 첫 <see cref="SpriteProject.MaxPaletteColors"/>칸(셀 픽셀이 가리킬 수 있는 전부)을 칸 차례 그대로 —
    /// 투명 번호의 칸도 색으로 남겨 칸 번호가 파일과 같다. 문서 팔레트는 불투명한 서로 다른 색만 담으므로 알파는 255로 하고 앞 칸과 같은 색인 칸은 뺀다
    /// (그래서 뒤 칸의 번호가 당겨지면 경고). 반투명한 픽셀(반투명 팔레트 색·셀 불투명도)은 인덱스 문서의 규칙대로 알파
    /// <see cref="IndexedPalette.AlphaThreshold"/> 이상이면 불투명, 아니면 투명이 된다(경고).</item>
    /// <item>프레임마다 팔레트가 바뀌는 인덱스 파일은 문서 팔레트 하나에 담을 수 없어 RGBA 문서로 둔다(경고, 문서 팔레트 없음).</item>
    /// <item>RGBA 파일 → RGB 문서 + 파일 팔레트를 문서 팔레트(색 목록일 뿐 — 그림을 제한하지 않음)로: 투명에 가까운 칸·겹치는 칸은 빼고 256색까지.
    /// 남는 색이 하나뿐인 팔레트(스크립트로 만든 파일의 기본 팔레트 — 256칸 모두 검정)는 색 목록으로 쓸모가 없어 들이지 않는다.
    /// 회색 파일의 팔레트(밝기 256단계)도 들이지 않는다.</item>
    /// </list>
    /// </summary>
    private static void ApplyColorMode(SpriteProject project, AsepriteFile file, Notes notes)
    {
        var palette = file.Palette;
        switch (file.ColorMode)
        {
            case AsepriteColorMode.Rgba:
                if (IndexedPalette.Normalize(palette) is { Length: >= 2 } list) project.SetIndexedRaw(ColorMode.Rgba, list);
                break;
            case AsepriteColorMode.Indexed:
                notes.IndexedAsRgba = true;
                if (file.Frames.Any(f => !ReferenceEquals(f.Palette, palette) && !f.Palette.SequenceEqual(palette))) break;
                var colors = new List<Color32>(Math.Min(palette.Count, SpriteProject.MaxPaletteColors));
                var seen = new HashSet<uint>();
                int dropped = 0, pending = 0;
                for (int i = 0; i < palette.Count && i < SpriteProject.MaxPaletteColors; i++)
                {
                    var color = palette[i].WithAlpha(255);
                    if (!seen.Add(color.Argb))
                    {
                        pending++;
                        continue;
                    }
                    colors.Add(color);
                    // 끝에 몰린 겹치는 칸(쓰지 않는 검정 칸 등)은 다른 칸의 번호를 바꾸지 않으므로 세지 않는다.
                    dropped += pending;
                    pending = 0;
                }
                project.SetIndexedRaw(ColorMode.Indexed, colors);
                if (!project.IsIndexed) break;
                notes.IndexedAsRgba = false;
                notes.PaletteDuplicates = dropped;
                notes.SnappedPixels = project.CountIndexedViolations();
                if (notes.SnappedPixels > 0) project.ConformLoaded();
                break;
        }
    }

    // ───────────── 셀 그림 ─────────────

    /// <summary>
    /// 그림 셀 하나를 RGBA 그림으로 바꾼다(불투명도는 곱하지 않음): 회색은 R=G=B, 인덱스는 <paramref name="frame"/>의 팔레트 색(레이어가 배경이 아니면 투명 번호는 투명,
    /// 팔레트에 없는 번호는 투명). 타일맵·링크 셀이면 <see cref="ArgumentException"/>.
    /// </summary>
    public static PixelImage CelImage(AsepriteFile file, AsepriteFrame frame, AsepriteCel cel)
    {
        if (cel.Pixels is null) throw new ArgumentException(null, nameof(cel));
        bool background = file.Layers[cel.LayerIndex].Background;
        return new PixelImage(cel.Width, cel.Height, ToColors(file, cel.Pixels, cel.Width * cel.Height, Colors(frame.Palette), background, 255));
    }

    private static Color32[] Colors(IReadOnlyList<Color32> palette) => palette as Color32[] ?? [.. palette];

    /// <summary>Aseprite의 8비트 곱(반올림): a × b ÷ 255.</summary>
    private static byte Mul(int a, int b)
    {
        int t = a * b + 0x80;
        return (byte)(((t >> 8) + t) >> 8);
    }

    /// <summary>파일 픽셀 형식의 <paramref name="count"/>픽셀을 색으로(알파에 <paramref name="opacity"/>를 곱함, 알파 0은 완전 투명 값으로).</summary>
    private static Color32[] ToColors(AsepriteFile file, byte[] source, int count, Color32[] palette, bool background, byte opacity)
    {
        var result = new Color32[count];
        switch (file.ColorMode)
        {
            case AsepriteColorMode.Rgba:
                for (int i = 0, s = 0; i < count; i++, s += 4)
                {
                    byte a = opacity == 255 ? source[s + 3] : Mul(source[s + 3], opacity);
                    if (a != 0) result[i] = new Color32(source[s], source[s + 1], source[s + 2], a);
                }
                break;
            case AsepriteColorMode.Grayscale:
                for (int i = 0, s = 0; i < count; i++, s += 2)
                {
                    byte a = opacity == 255 ? source[s + 1] : Mul(source[s + 1], opacity);
                    if (a != 0) result[i] = new Color32(source[s], source[s], source[s], a);
                }
                break;
            default:
                int transparent = background ? -1 : file.TransparentIndex;
                for (int i = 0; i < count; i++)
                {
                    int index = source[i];
                    if (index == transparent || index >= palette.Length) continue;
                    var c = palette[index];
                    byte a = opacity == 255 ? c.A : Mul(c.A, opacity);
                    if (a != 0) result[i] = c.WithAlpha(a);
                }
                break;
        }
        return result;
    }

    /// <summary>셀이 그려지는 모양 → 그림(알파에 불투명도를 곱한 것).</summary>
    private sealed class Renderer(AsepriteFile file, Notes notes)
    {
        /// <summary>RGBA로 바꾼 타일셋 그림(타일셋 · 팔레트 · 배경 여부마다 한 번).</summary>
        private readonly Dictionary<(AsepriteTileset, IReadOnlyList<Color32>, bool), Color32[]> _tiles = [];

        /// <summary>보이는 픽셀이 없으면 null.</summary>
        public PixelImage? Render(Placement cel)
        {
            var data = cel.Data;
            var layer = file.Layers[data.LayerIndex];
            var image = data.Pixels is { } pixels
                ? new PixelImage(data.Width, data.Height, ToColors(file, pixels, data.Width * data.Height, Colors(cel.Palette), layer.Background, cel.Opacity))
                : RenderTilemap(data, layer, cel.Opacity, cel.Palette);
            return image is null || image.IsRegionEmpty(image.Bounds) ? null : image;
        }

        /// <summary>타일맵 셀을 타일셋 그림으로 펼친다(타일셋 그림이 파일 안에 없으면 null).</summary>
        private PixelImage? RenderTilemap(AsepriteCel cel, AsepriteLayer layer, byte opacity, IReadOnlyList<Color32> palette)
        {
            if (file.FindTileset(layer.TilesetId) is not { Pixels: { } source } tileset)
            {
                if (!notes.MissingTilesets.Contains(layer.Name)) notes.MissingTilesets.Add(layer.Name);
                return null;
            }
            int tw = tileset.TileWidth, th = tileset.TileHeight;
            // 펼친 크기는 놓기 전에(CelRect) 한도와 견줬다.
            int width = cel.Width * tw, height = cel.Height * th;
            if (!_tiles.TryGetValue((tileset, palette, layer.Background), out var tiles))
                _tiles[(tileset, palette, layer.Background)] = tiles = ToColors(file, source, tw * th * tileset.TileCount, Colors(palette), layer.Background, 255);

            var image = new PixelImage(width, height);
            int shift = cel.TileIdMask == 0 ? 0 : BitOperations.TrailingZeroCount(cel.TileIdMask);
            // 대각선 뒤집기는 가로·세로를 바꿔 읽는다: 정사각형이 아닌 타일은 짧은 변의 정사각형 안만 그려진다(Aseprite와 같음).
            int square = Math.Min(tw, th);
            for (int v = 0; v < cel.Height; v++)
                for (int u = 0; u < cel.Width; u++)
                {
                    uint value = cel.Tiles![v * cel.Width + u];
                    bool flipX = cel.TileXFlipMask != 0 && (value & cel.TileXFlipMask) == cel.TileXFlipMask;
                    bool flipY = cel.TileYFlipMask != 0 && (value & cel.TileYFlipMask) == cel.TileYFlipMask;
                    bool flipD = cel.TileDiagonalFlipMask != 0 && (value & cel.TileDiagonalFlipMask) == cel.TileDiagonalFlipMask;
                    long index = (value & cel.TileIdMask) >> shift;
                    // 빈 칸: 새 형식은 번호 0(뒤집기 없음), 옛 형식은 0xFFFFFFFF
                    if (tileset.ZeroIsEmpty ? index == 0 && !flipX && !flipY && !flipD : value == 0xFFFFFFFF) continue;
                    if (index >= tileset.TileCount) continue;
                    int tile = (int)index * tw * th;
                    int dst = v * th * image.Width + u * tw;
                    for (int y = 0; y < th; y++, dst += image.Width)
                        for (int x = 0; x < tw; x++)
                        {
                            int sx = flipX ? tw - 1 - x : x, sy = flipY ? th - 1 - y : y;
                            if (flipD)
                            {
                                (sx, sy) = (sy, sx);
                                if (sx >= square || sy >= square) continue;
                            }
                            var c = tiles[tile + sy * tw + sx];
                            if (opacity != 255) c = Mul(c.A, opacity) is var a and not 0 ? c.WithAlpha(a) : default;
                            image.Pixels[dst + x] = c;
                        }
                }
            return image;
        }
    }

    // ───────────── 경고 ─────────────

    /// <summary>옮기는 동안 모은 "그대로 옮기지 못한 것".</summary>
    private sealed class Notes
    {
        /// <summary>이 판독기가 모르는 블렌드 모드 값이라 보통 모드로 둔 레이어.</summary>
        public List<string> Blended { get; } = [];
        /// <summary>보통 모드·불투명도 255인 그룹 안에 있어 그룹 밖 그림과도 섞이게 된 블렌드 모드 레이어(그룹을 따로 합치는 파일).</summary>
        public List<string> GroupBlended { get; } = [];
        public List<string> PingPongReverse { get; } = [];
        public List<string> Repeats { get; } = [];
        public List<string> MissingTilesets { get; } = [];
        public int ReferenceLayers { get; set; }
        public int UnknownLayers { get; set; }
        public int Tilemaps { get; set; }
        public int BrokenLinks { get; set; }
        public bool ZIndex { get; set; }
        /// <summary>인덱스 색 파일을 인덱스 문서로 두지 못하고 RGBA 문서로 둠(프레임마다 팔레트가 바뀜 · 쓸 수 있는 팔레트 색이 없음).</summary>
        public bool IndexedAsRgba { get; set; }
        /// <summary>인덱스 문서에 둘 수 없어 불투명 또는 투명으로 바꾼 반투명 픽셀 수.</summary>
        public long SnappedPixels { get; set; }
        /// <summary>앞 칸과 같은 색이라 문서 팔레트에서 뺀 칸 수(그 뒤에 남은 칸이 있어 번호가 당겨진 것만).</summary>
        public int PaletteDuplicates { get; set; }
        /// <summary>영역으로 옮기지 못한 슬라이스 수.</summary>
        public int SkippedSlices { get; set; }
        /// <summary>문서로 옮긴 사용자 데이터 글 수(레이어·태그·슬라이스).</summary>
        public int PlacedTexts { get; set; }

        public IReadOnlyList<string> Build(AsepriteFile file)
        {
            var list = new List<string>();
            if (IndexedAsRgba) list.Add(CoreStrings.FormatAseprite_Warn_Indexed(count: file.Palette.Count));
            if (SnappedPixels > 0) list.Add(CoreStrings.FormatAseprite_Warn_IndexedAlpha(count: SnappedPixels));
            if (PaletteDuplicates > 0) list.Add(CoreStrings.FormatAseprite_Warn_PaletteDuplicates(count: PaletteDuplicates));
            if (Blended.Count > 0) list.Add(CoreStrings.FormatAseprite_Warn_BlendModes(count: Blended.Count, names: Names(Blended)));
            if (GroupBlended.Count > 0) list.Add(CoreStrings.FormatAseprite_Warn_GroupBlending(names: Names(GroupBlended)));
            if (Tilemaps > 0) list.Add(CoreStrings.FormatAseprite_Warn_Tilemaps(count: Tilemaps));
            if (MissingTilesets.Count > 0) list.Add(CoreStrings.FormatAseprite_Warn_MissingTilesets(names: Names(MissingTilesets)));
            if (ReferenceLayers > 0) list.Add(CoreStrings.FormatAseprite_Warn_ReferenceLayers(count: ReferenceLayers));
            if (ZIndex) list.Add(CoreStrings.Aseprite_Warn_ZIndex);
            if (PingPongReverse.Count > 0) list.Add(CoreStrings.FormatAseprite_Warn_PingPongReverse(names: Names(PingPongReverse)));
            if (Repeats.Count > 0) list.Add(CoreStrings.FormatAseprite_Warn_Repeats(names: Names(Repeats)));
            if (SkippedSlices > 0) list.Add(CoreStrings.FormatAseprite_Warn_Slices(count: SkippedSlices));
            var (texts, colors, properties) = UserData(file);
            if (texts > PlacedTexts) list.Add(CoreStrings.FormatAseprite_Warn_UserData(count: texts - PlacedTexts));
            if (colors > 0) list.Add(CoreStrings.FormatAseprite_Warn_UserDataColors(count: colors));
            if (properties > 0) list.Add(CoreStrings.FormatAseprite_Warn_UserDataProperties(count: properties));
            if (BrokenLinks > 0) list.Add(CoreStrings.FormatAseprite_Warn_BrokenLinks(count: BrokenLinks));
            if (file.SkippedCels + UnknownLayers > 0) list.Add(CoreStrings.FormatAseprite_Warn_Unsupported(count: file.SkippedCels + UnknownLayers));
            if (file.PixelRatio != new Size(1, 1)) list.Add(CoreStrings.FormatAseprite_Warn_PixelRatio(width: file.PixelRatio.Width, height: file.PixelRatio.Height));
            if (file.ColorProfile is { Type: 2 } or { Gamma: not null }) list.Add(CoreStrings.Aseprite_Warn_ColorProfile);
            return list;
        }

        /// <summary>이름 목록(많으면 앞의 몇 개와 "…").</summary>
        private static string Names(List<string> names) => names.Count <= 5 ? string.Join(", ", names) : string.Join(", ", names.Take(5)) + ", …";

        /// <summary>
        /// 파일의 사용자 데이터 수(문서·레이어·셀·태그·슬라이스·타일셋·타일): 글이 적힌 것, 문서에 자리가 없는 색(태그·슬라이스의 색은 태그·영역 색으로 옮겨지므로 빼고 센다),
        /// 속성 표가 있는 것.
        /// </summary>
        private static (int Texts, int Colors, int Properties) UserData(AsepriteFile file)
        {
            int texts = 0, colors = 0, properties = 0;
            void Count(AsepriteUserData? data, bool colorPlaced = false)
            {
                if (data is null) return;
                if (!string.IsNullOrEmpty(data.Text)) texts++;
                if (data.Color is not null && !colorPlaced) colors++;
                if (data.HasProperties) properties++;
            }
            Count(file.UserData);
            foreach (var layer in file.Layers) Count(layer.UserData);
            foreach (var frame in file.Frames)
                foreach (var cel in frame.Cels) Count(cel.UserData);
            foreach (var tag in file.Tags) Count(tag.UserData, colorPlaced: true);
            foreach (var slice in file.Slices) Count(slice.UserData, colorPlaced: true);
            foreach (var tileset in file.Tilesets)
            {
                Count(tileset.UserData);
                foreach (var tile in tileset.TileUserData) Count(tile);
            }
            return (texts, colors, properties);
        }
    }
}
