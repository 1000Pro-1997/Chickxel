using System.Runtime.InteropServices;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using SpriteRef = Chickxel.Core.IO.SpriteLibraryAssetWriter.SpriteRef;

namespace Chickxel.Core.Animation;

/// <summary>
/// 원본 문서가 Unity로 내보낸 스프라이트(레이어 아틀라스·프레임 시트 PNG + <c>.meta</c>) 모음: 애니메이션을 Unity로 내보낼 때 그림을 따로 모으지 않고 이 스프라이트를 가리킨다.
/// 칸마다 투명 가장자리를 잘라 낸 그림으로 찾는다 — 그림이 같으면 피벗이 달라도 쓰고(애니메이션에서 피벗을 옮김), 그 차이는 내보낼 때 SpriteRenderer를 옮겨 메운다
/// (<see cref="Match"/>). 원본을 고친 뒤 다시 내보내지 않았으면 그림이 달라 쓰지 않는다.
/// 배율을 키워 내보낸 시트(텍스처 PPU = 장면 PPU × 정수배)는 그 배율로 줄여 견준다.
/// </summary>
public sealed class AnimSourceSprites
{
    private sealed record Entry(PixelImage Image, float PivotX, float PivotY, SpriteRef Ref);

    private readonly Dictionary<int, List<Entry>> _byHash = [];

    /// <summary>모은 스프라이트 수.</summary>
    public int Count { get; private set; }

    /// <summary>
    /// 문서가 Unity(<c>.meta</c>)로 내보내는 PNG 이미지 경로들(프로젝트 시트와 목록의 시트 줄 — 레이어 아틀라스와 프레임 시트, 아직 없는 파일도).
    /// <paramref name="unityRoot"/>(애니메이션을 내보낼 Unity 프로젝트)와 다른 프로젝트에 있는 이미지는 뺀다.
    /// </summary>
    public static IEnumerable<string> UnityImages(SpriteProject project, string path, string? unityRoot)
    {
        var paths = new List<string>();
        foreach (var sheet in project.Export.AllSheets)
        {
            if (sheet.Engine != ExportEngine.Unity || sheet.ImageFormat != ExportImageFormat.Png) continue;
            using var _ = ProjectExport.UseSheet(sheet);
            var (frames, parts) = ProjectExport.GetOutputPaths(project, path);
            paths.AddRange(parts.Concat(frames).Where(p => SameUnityProject(p, unityRoot)));
        }
        return paths;
    }

    /// <summary><paramref name="path"/>가 Unity 프로젝트 <paramref name="unityRoot"/> 안에 있는지(둘 다 어느 Unity 프로젝트에도 없으면 같다고 봄).</summary>
    public static bool SameUnityProject(string path, string? unityRoot)
        => string.Equals(UnityProjectLocator.FindProjectRoot(path), unityRoot, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 이미지 파일들(그 옆 <c>.meta</c>가 있는 것만)의 스프라이트를 읽는다. <paramref name="scenePixelsPerUnit"/>는 애니메이션 장면의 유닛당 픽셀 —
    /// 텍스처 PPU가 그 정수배가 아니면 크기가 맞지 않아 그 파일은 쓰지 않는다. 읽지 못하는 파일은 건너뛴다.
    /// </summary>
    public static AnimSourceSprites Load(IEnumerable<string> imagePaths, double scenePixelsPerUnit)
    {
        var result = new AnimSourceSprites();
        foreach (var path in imagePaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path) || UnityMeta.TryRead(UnityMeta.GetMetaPath(path)) is not { Guid: { } guid } meta) continue;
            double ratio = meta.PixelsPerUnit / Math.Max(1e-6, scenePixelsPerUnit);
            int scale = (int)Math.Round(ratio);
            if (scale < 1 || Math.Abs(ratio - scale) > 0.01) continue;
            PixelImage sheet;
            try
            {
                sheet = PngIO.Load(path);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                continue;
            }
            if (meta.Sprites.Count == 0)
                result.Add(sheet, sheet.Bounds, meta.SpritePivot, scale, new SpriteRef(21300000, guid));
            else
                foreach (var s in meta.Sprites)
                    result.Add(sheet, s.ToTopLeftRect(sheet.Height), s.Pivot, scale, new SpriteRef(s.InternalId, guid));
        }
        return result;
    }

    private void Add(PixelImage sheet, System.Drawing.Rectangle rect, Pivot pivot, int scale, SpriteRef reference)
    {
        rect.Intersect(sheet.Bounds);
        if (rect.Width <= 0 || rect.Height <= 0 || rect.Width % scale != 0 || rect.Height % scale != 0) return;
        var cell = sheet.Crop(rect);
        if (scale > 1)
        {
            if (Shrink(cell, scale) is not { } shrunk) return;
            cell = shrunk;
        }
        var bounds = cell.GetOpaqueBounds();
        if (bounds.IsEmpty) return;
        var trimmed = bounds == cell.Bounds ? cell : cell.Crop(bounds);
        // Unity 피벗: 칸 기준 0~1, 아래 왼쪽 원점 → 잘라 낸 그림 기준 픽셀(왼쪽 위 원점)
        float px = pivot.X * cell.Width - bounds.X, py = (1 - pivot.Y) * cell.Height - bounds.Y;
        int key = Hash(trimmed);
        if (!_byHash.TryGetValue(key, out var list)) _byHash[key] = list = [];
        list.Add(new Entry(trimmed, px, py, reference));
        Count++;
    }

    /// <summary>
    /// 오브젝트 하나가 쓸 원본 스프라이트: 프레임 번호 → 스프라이트, 그 스프라이트들의 피벗이 오브젝트 피벗에서 떨어진 양(픽셀, 오른쪽·아래가 +).
    /// 떨어진 양은 오브젝트의 모든 프레임이 같다 — 엔진 쪽 SpriteRenderer를 그만큼 옮겨 한 번에 메우므로.
    /// </summary>
    public sealed record ObjectMatch(float ShiftX, float ShiftY, IReadOnlyDictionary<int, SpriteRef> Frames);

    /// <summary>
    /// 오브젝트 프레임들(투명 가장자리를 잘라 낸 그림)과 그림이 같은 스프라이트를 찾는다. 피벗 차이(<paramref name="shift"/>)를 주지 않으면 가장 많은 프레임이
    /// 같은 차이로 찾아지는 값(같으면 차이가 작은 쪽 — 피벗이 같은 것 먼저)을 고른다. 모두 투명한 프레임은 넣지 않는다. 잘라 내기는 엔진 아틀라스(<see cref="AnimAtlas"/>)와 같은 기준.
    /// </summary>
    public ObjectMatch Match(AnimObject o, (float X, float Y)? shift = null)
    {
        static (int, int) Key(float x, float y) => ((int)MathF.Round(x * 100), (int)MathF.Round(y * 100));
        var candidates = new List<(int Frame, List<(float X, float Y, SpriteRef Ref)> Found)>();
        for (int f = 0; f < o.Frames.Count; f++)
        {
            var frame = o.Frames[f];
            var bounds = frame.GetOpaqueBounds();
            if (bounds.IsEmpty) continue;
            var trimmed = bounds == frame.Bounds ? frame : frame.Crop(bounds);
            if (!_byHash.TryGetValue(Hash(trimmed), out var list)) continue;
            float px = o.PivotX - bounds.X, py = o.PivotY - bounds.Y;
            var found = list.Where(e => e.Image.ContentEquals(trimmed)).Select(e => (e.PivotX - px, e.PivotY - py, e.Ref)).ToList();
            if (found.Count > 0) candidates.Add((f, found));
        }
        (float X, float Y) chosen;
        if (shift is { } s) chosen = s;
        else if (candidates.Count == 0) chosen = (0, 0);
        else
            chosen = candidates.SelectMany(c => c.Found.Select(x => (x.X, x.Y)).DistinctBy(x => Key(x.X, x.Y)))
                .GroupBy(x => Key(x.X, x.Y))
                .OrderByDescending(g => g.Count()).ThenBy(g => g.First().X * g.First().X + g.First().Y * g.First().Y)
                .First().First();
        var key = Key(chosen.X, chosen.Y);
        var frames = new Dictionary<int, SpriteRef>();
        foreach (var (f, found) in candidates)
            foreach (var c in found)
                if (Key(c.X, c.Y) == key)
                {
                    frames[f] = c.Ref;
                    break;
                }
        return new ObjectMatch(chosen.X, chosen.Y, frames);
    }

    /// <summary>오브젝트들의 그림 있는 프레임을 모두 여기서 찾는지(<see cref="Match"/> — 오브젝트마다 한 피벗 차이로).</summary>
    public bool Covers(IEnumerable<AnimObject> objects)
        => objects.All(o => Match(o).Frames.Count == o.Frames.Count(f => !f.GetOpaqueBounds().IsEmpty));

    private static int Hash(PixelImage image)
    {
        var hash = new HashCode();
        hash.Add(image.Width);
        hash.Add(image.Height);
        hash.AddBytes(MemoryMarshal.AsBytes(image.Pixels.AsSpan()));
        return hash.ToHashCode();
    }

    /// <summary>정수배로 키운 그림을 원래 크기로(칸마다 모든 픽셀이 같을 때만 — 아니면 null).</summary>
    private static PixelImage? Shrink(PixelImage image, int scale)
    {
        int w = image.Width / scale, h = image.Height / scale;
        var result = new PixelImage(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = image.Pixels[y * scale * image.Width + x * scale];
                for (int dy = 0; dy < scale; dy++)
                    for (int dx = 0; dx < scale; dx++)
                        if (image.Pixels[(y * scale + dy) * image.Width + x * scale + dx] != c) return null;
                result.Pixels[y * w + x] = c;
            }
        return result;
    }
}
