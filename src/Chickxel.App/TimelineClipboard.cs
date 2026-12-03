using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 타임라인 복사본(타임라인에 포커스가 있을 때 Ctrl/⌘+C·X·V): 셀·프레임 복사(<see cref="Cels"/>)와 효과 복사(<see cref="Effects"/>)는 같은 클립보드라
/// 마지막에 복사한 것 하나만 남는다. 모든 타임라인 패널이 같이 쓴다.
/// </summary>
internal static class TimelineClipboard
{
    /// <summary>복사한 셀/프레임(없으면 null).</summary>
    public static CelClip? Cels { get; private set; }

    /// <summary>복사한 효과(효과 줄로 골라 Ctrl/⌘+C, 없으면 null).</summary>
    public static IReadOnlyList<LayerEffect>? Effects { get; private set; }

    /// <summary>셀/프레임을 복사해 둔다(효과 복사는 비움).</summary>
    public static void CopyCels(CelClip clip)
    {
        Cels = clip;
        Effects = null;
    }

    /// <summary>효과를 복사해 둔다(셀/프레임 복사는 비움).</summary>
    public static void CopyEffects(IReadOnlyList<LayerEffect> effects)
    {
        Effects = effects;
        Cels = null;
    }

    /// <summary>효과 복사만 비운다(셀/프레임 복사는 그대로).</summary>
    public static void ForgetEffects() => Effects = null;

    /// <summary>모두 비운다(다른 곳에서 그림을 복사했으면 다음 붙여넣기가 그 그림이 되게).</summary>
    public static void Clear()
    {
        Cels = null;
        Effects = null;
    }
}
