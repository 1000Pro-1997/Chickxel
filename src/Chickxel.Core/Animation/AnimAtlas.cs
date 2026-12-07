using System.Drawing;
using System.Runtime.InteropServices;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Slicing;

namespace Chickxel.Core.Animation;

/// <summary>
/// 게임 엔진으로 내보낼 장면 그림 아틀라스: 오브젝트 프레임마다 투명 가장자리를 잘라 내고(모두 투명이면 스프라이트 없음), 같은 그림은 하나로 묶어
/// 한 장(간격 2px)에 모은다. 차례는 계층 차례·프레임 차례라 같은 장면이면 결과도 같다.
/// </summary>
internal sealed class AnimAtlas
{
    /// <summary>
    /// 아틀라스의 스프라이트 하나: 이름(<c>{오브젝트}_{프레임}</c>, 겹치지 않게), 아틀라스 안 칸(왼쪽 위 원점), 잘라 낸 그림 기준 피벗 픽셀(왼쪽 위 원점 —
    /// 피벗을 묶음 기준에 넣지 않았으면 처음 나온 프레임의 피벗).
    /// </summary>
    public sealed record Sprite(string Name, Rectangle Rect, float PivotX, float PivotY);

    /// <summary>프레임 하나가 쓰는 스프라이트 번호와 잘라 낸 칸이 원래 프레임 안에서 시작하는 자리(픽셀).</summary>
    public readonly record struct Placement(int Sprite, int OffsetX, int OffsetY);

    public PixelImage Image { get; }
    public IReadOnlyList<Sprite> Sprites { get; }
    private readonly Dictionary<(AnimObject, int), Placement> _placements;

    private AnimAtlas(PixelImage image, IReadOnlyList<Sprite> sprites, Dictionary<(AnimObject, int), Placement> placements)
    {
        Image = image;
        Sprites = sprites;
        _placements = placements;
    }

    /// <summary>오브젝트 프레임의 스프라이트(모두 투명한 프레임이면 null).</summary>
    public Placement? At(AnimObject o, int frame) => _placements.TryGetValue((o, frame), out var p) ? p : null;

    /// <summary>
    /// 아틀라스를 만든다. <paramref name="pivotInKey"/>면 그림이 같아도 잘라 낸 그림 기준 피벗이 다르면 다른 스프라이트(Unity — 피벗이 스프라이트에 들어감),
    /// 아니면 그림만 같으면 하나(Godot — 피벗은 노드의 offset). <paramref name="skip"/>이 true인 프레임(오브젝트, 프레임 번호)은 넣지 않는다
    /// (다른 곳의 스프라이트를 쓰는 프레임 — <see cref="AnimSourceSprites"/>). <paramref name="pivotShift"/>는 오브젝트마다 스프라이트 피벗에 더할 양(픽셀 —
    /// 그 오브젝트의 SpriteRenderer를 그만큼 옮겨 쓰는 경우, 원본 스프라이트와 같은 차이).
    /// </summary>
    public static AnimAtlas Build(IEnumerable<AnimObject> objects, bool pivotInKey, Func<AnimObject, int, bool>? skip = null,
        Func<AnimObject, (float X, float Y)>? pivotShift = null)
    {
        var images = new List<PixelImage>();
        var sprites = new List<(string Name, float PivotX, float PivotY)>();
        var byHash = new Dictionary<int, List<int>>();
        var placements = new Dictionary<(AnimObject, int), Placement>();
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var o in objects)
        {
            var shift = pivotShift?.Invoke(o) ?? (0, 0);
            for (int f = 0; f < o.Frames.Count; f++)
            {
                if (skip?.Invoke(o, f) == true) continue;
                var frame = o.Frames[f];
                var bounds = frame.GetOpaqueBounds();
                if (bounds.IsEmpty) continue;
                var trimmed = bounds == frame.Bounds ? frame : frame.Crop(bounds);
                float pivotX = o.PivotX - bounds.X + shift.X, pivotY = o.PivotY - bounds.Y + shift.Y;
                var hash = new HashCode();
                hash.Add(trimmed.Width);
                hash.Add(trimmed.Height);
                hash.AddBytes(MemoryMarshal.AsBytes(trimmed.Pixels.AsSpan()));
                if (pivotInKey)
                {
                    hash.Add(pivotX);
                    hash.Add(pivotY);
                }
                int key = hash.ToHashCode();
                if (!byHash.TryGetValue(key, out var candidates)) byHash[key] = candidates = [];
                int index = candidates.FindIndex(i => images[i].ContentEquals(trimmed)
                    && (!pivotInKey || (sprites[i].PivotX == pivotX && sprites[i].PivotY == pivotY)));
                if (index >= 0) index = candidates[index];
                else
                {
                    index = images.Count;
                    images.Add(trimmed);
                    sprites.Add((ProjectExport.Unique(names, $"{ProjectExport.CleanSpriteName(o.Name)}_{f}"), pivotX, pivotY));
                    candidates.Add(index);
                }
                placements[(o, f)] = new Placement(index, bounds.X, bounds.Y);
            }
        }

        if (images.Count == 0) return new AnimAtlas(new PixelImage(1, 1), [], placements);
        var pack = AtlasPacker.Pack(images.Select(i => i.Size).ToList(), new AtlasPackOptions(Spacing: 2, Order: AtlasPackOrder.LargestFirst));
        var atlas = new PixelImage(pack.Size.Width, pack.Size.Height);
        for (int i = 0; i < images.Count; i++)
            atlas.Blit(images[i], images[i].Bounds, pack.Rects[i].X, pack.Rects[i].Y);
        var result = sprites.Select((s, i) => new Sprite(s.Name, pack.Rects[i], s.PivotX, s.PivotY)).ToList();
        return new AnimAtlas(atlas, result, placements);
    }
}
