using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// 남이 준 파일을 읽는 가져오기(Aseprite·PSD·엔진 애니메이션)가 함께 쓰는 방어.
/// </summary>
internal static class ImportGuard
{
    /// <summary>
    /// 가져온 문서를 합칠 때 잡는 작업 그림(캔버스 크기 — 따로 모아 얹는 덩어리가 겹친 단계마다 한 장, <see cref="ScratchLevels"/>)의 픽셀 합 한도 배수:
    /// 풀어 둘 그림 한도의 이 배수까지. 캔버스가 4096×4096 이하면 그룹 깊이 한도(64단계)를 다 써도 걸리지 않는다.
    /// </summary>
    public const int ScratchFactor = 4;

    /// <summary>
    /// <paramref name="read"/>를 돌리되, 조작되거나 망가진 파일 때문에 판독기 안에서 난 예상 밖 예외(범위 밖 접근·넘침·틀린 인자·형 변환·없는 키 등)를
    /// <see cref="InvalidDataException"/>(<paramref name="corrupt"/>의 문구, 원래 예외는 InnerException)으로 바꿔 던진다 — 여는 자리들은 IO·InvalidData만 잡는다.
    /// <see cref="IOException"/>·<see cref="UnauthorizedAccessException"/>·<see cref="InvalidDataException"/>·<see cref="OperationCanceledException"/>·
    /// <see cref="OutOfMemoryException"/>은 그대로 나간다.
    /// </summary>
    public static T Run<T>(Func<T> read, Func<string> corrupt)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is ArgumentException or ArithmeticException or IndexOutOfRangeException or InvalidCastException or FormatException
            or KeyNotFoundException or NullReferenceException or InvalidOperationException or NotSupportedException or ArrayTypeMismatchException or RankException)
        {
            throw new InvalidDataException(corrupt(), ex);
        }
    }

    /// <summary>
    /// 문서를 합칠 때 동시에 잡히는 캔버스 크기 작업 그림 수의 어림(실제보다 작지 않음): 자식이 있는 레이어가 불투명도 255 미만·보통이 아닌 블렌드 모드·클리핑이면
    /// 그 덩어리를 따로 모으느라 한 장, 형제 줄에 클리핑·마스크 레이어가 있으면 그 줄을 모으는 그림과 마스크 모양으로 두 장 — 나무를 따라 내려가며 더한 값의 최대.
    /// </summary>
    public static int ScratchLevels(SpriteProject project)
    {
        var stacked = new HashSet<Layer>(ReferenceEqualityComparer.Instance);
        var parents = new HashSet<Layer>(ReferenceEqualityComparer.Instance);
        int roots = 0;
        foreach (var layer in project.Layers)
        {
            if (layer.Parent is { } parent) parents.Add(parent);
            if (!layer.ClipToBelow && !layer.IsMask) continue;
            if (layer.Parent is null) roots = 2;
            else stacked.Add(layer.Parent);
        }
        int max = roots;
        foreach (var parent in parents)
        {
            int levels = roots;
            for (var at = parent; at is not null; at = at.Parent)
            {
                if (at.Opacity < 255 || at.BlendMode != LayerBlendMode.Normal || at.ClipToBelow) levels++;
                if (stacked.Contains(at)) levels += 2;
            }
            max = Math.Max(max, levels);
        }
        return max;
    }

    /// <summary>
    /// 합칠 때의 작업 그림이 <paramref name="budget"/>픽셀 × <see cref="ScratchFactor"/>를 넘지 않는 단계 수(<see cref="ScratchLevels"/>의 한도).
    /// </summary>
    public static long MaxScratchLevels(SpriteProject project, long budget) => budget * ScratchFactor / Math.Max(1L, (long)project.Width * project.Height);
}

/// <summary>
/// 가져오는 레이어의 이름을 겹치지 않게 짓는다(<see cref="SpriteProject.UniqueLayerName"/>·<see cref="SpriteProject.NextLayerName"/>과 같은 이름 —
/// 그 둘은 부를 때마다 모든 레이어를 훑어, 같은 이름의 레이어 수천 개가 든 파일에서 끝나지 않는다). 새 문서의 레이어 이름을 모두 이것으로 지을 때만 쓴다.
/// </summary>
internal sealed class ImportLayerNames
{
    private readonly HashSet<string> _used = [];
    /// <summary>이름마다 다음에 붙여 볼 번호(그 앞 번호는 모두 쓰였다).</summary>
    private readonly Dictionary<string, int> _next = [];

    /// <summary><paramref name="baseName"/>이 쓰이지 않았으면 그대로, 쓰였으면 "이름 2", "이름 3" … 중 처음 비는 것.</summary>
    public string Unique(string baseName)
    {
        if (_used.Add(baseName)) return baseName;
        int i = _next.GetValueOrDefault(baseName, 2);
        string name;
        while (!_used.Add(name = $"{baseName} {i}")) i++;
        _next[baseName] = i + 1;
        return name;
    }

    /// <summary>이름 없는 레이어의 기본 이름(레이어 수 + 1번부터 처음 비는 것). 쓰려면 <see cref="Unique"/>에 넘긴다.</summary>
    public string Next()
    {
        for (int i = _used.Count + 1; ; i++)
        {
            var candidate = DomainStrings.FormatProject_DefaultLayerName(number: i);
            if (!_used.Contains(candidate)) return candidate;
        }
    }
}
