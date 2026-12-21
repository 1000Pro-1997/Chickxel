using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>문지르기 도구의 방식.</summary>
public enum SmudgeMode
{
    /// <summary>문지르기(포토샵 손가락 도구처럼): 붓에 묻은 색을 끄는 곳에 섞어 펴 바른다(세기만큼, 중간 색이 생김).</summary>
    Blend = 0,
    /// <summary>픽셀 밀기: 도장 안 픽셀을 끄는 방향으로 그대로 옮긴다(새 색이 생기지 않음 — 리퀴파이처럼 모양 다듬기).</summary>
    Push = 1,
}

/// <summary>문지르기 셈.</summary>
public static class Smudge
{
    public const int DefaultStrength = 60;
    public const int DefaultSize = 8;

    /// <summary>
    /// 한 칸 옮길 때마다 붓 색을 섞는 양(0~1). 포토샵처럼 도장 간격(크기의 1/4, 1px 이상)마다 <paramref name="strength"/>%씩 섞는 것과 같게 칸마다로 나눈다 —
    /// 큰 붓일수록 색이 멀리 번진다. 필압(펜, 0~1)이 세기를 줄인다.
    /// </summary>
    public static float StepAmount(int strength, int size, float pressure = 1f)
    {
        double s = Math.Clamp(strength / 100.0 * Math.Clamp(pressure, 0f, 1f), 0, 1);
        double spacing = Math.Max(1, size / 4.0);
        return (float)Math.Pow(s, 1 / spacing);
    }

    /// <summary>
    /// 둥근 붓 칸의 세기 배율(가운데 1 → 가장자리로 갈수록 0에 가까움, 크기 2 이하는 1): 가장자리가 부드럽게 섞인다.
    /// <paramref name="dx"/>·<paramref name="dy"/>는 도장 가운데에서 칸 가운데까지(px).
    /// </summary>
    public static float Falloff(double dx, double dy, int size)
    {
        if (size <= 2) return 1;
        double r = size / 2.0;
        double d = Math.Sqrt(dx * dx + dy * dy) / r;
        return (float)Math.Clamp(1 - d * d, 0.15, 1);
    }

    /// <summary>
    /// <paramref name="under"/>에 붓 색 <paramref name="carried"/>를 <paramref name="amount"/>(0~1)만큼 섞은 색. 알파를 곱해 섞으므로 투명한 곳을 문질러도 검게 물들지 않는다.
    /// </summary>
    public static Color32 Mix(Color32 under, Color32 carried, float amount) => Gradient.Lerp(under, carried, Math.Clamp(amount, 0f, 1f));
}
