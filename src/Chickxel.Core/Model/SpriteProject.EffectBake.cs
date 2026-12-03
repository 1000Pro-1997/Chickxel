using Chickxel.Core.Edit;

namespace Chickxel.Core.Model;

// 여러 레이어의 효과를 한꺼번에 영구 적용(타임라인 효과 줄 선택).
public sealed partial class SpriteProject
{
    /// <summary>레이어별로 고른 효과를 구우면 함께 구워지는 위(앞)의 켜진 효과 수(<see cref="LayerEffects.BakeSet"/> − 고른 수, 레이어 합).</summary>
    public static int ExtraBakedEffects(IEnumerable<(Layer Layer, int[] Indices)> targets)
        => targets.Sum(t => LayerEffects.BakeSet(t.Layer.Effects, t.Indices).Count - t.Indices.Length);

    /// <summary>
    /// 레이어마다 고른 효과를 차례로 영구 적용한다(모두 합쳐 실행취소 한 단계 — <see cref="PrepareBake"/>·<see cref="ApplyBake"/>).
    /// 무거운 계산(<see cref="PrepareBake"/>)은 <paramref name="prepare"/>가 받아서 돌린다(작업 스레드·진행 덮개 등). 하나라도 구울 수 없으면 예외로 모두 되돌린다.
    /// </summary>
    /// <returns>레이어마다 구운 결과(<see cref="ApplyBake"/>), <paramref name="targets"/> 순서.</returns>
    public List<(Layer Layer, (IReadOnlyList<LayerEffect> Baked, FrameRange? Frames, int Cels, bool Grown) Result)> BakeEffects(
        string label, IReadOnlyList<(Layer Layer, int[] Indices)> targets, Func<Func<BakePlan>, BakePlan> prepare)
    {
        var results = new List<(Layer, (IReadOnlyList<LayerEffect>, FrameRange?, int, bool))>();
        Edit(label, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            foreach (var (target, indices) in targets)
            {
                int index = IndexOf(target);
                var bake = prepare(() => PrepareBake(index, indices));
                results.Add((target, ApplyBake(bake)));
            }
        });
        return results;
    }
}
