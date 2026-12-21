using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>문지르기 도구의 방식.</summary>
public enum SmudgeMode
{
    /// <summary>픽셀 밀기: 도장 안 픽셀을 끄는 방향으로 그대로 옮긴다(새 색이 생기지 않음).</summary>
    Push = 0,
    /// <summary>문지르기: 붓에 묻은 색을 끄는 곳에 섞어 펴 바른다(세기만큼, 중간 색이 생김).</summary>
    Blend = 1,
}

/// <summary>문지르기 셈.</summary>
public static class Smudge
{
    public const int DefaultStrength = 50;

    /// <summary>
    /// <paramref name="under"/>에 붓 색 <paramref name="carried"/>를 <paramref name="amount"/>(0~1)만큼 섞은 색. 알파를 곱해 섞으므로 투명한 곳을 문질러도 검게 물들지 않는다.
    /// </summary>
    public static Color32 Mix(Color32 under, Color32 carried, float amount) => Gradient.Lerp(under, carried, Math.Clamp(amount, 0f, 1f));
}
