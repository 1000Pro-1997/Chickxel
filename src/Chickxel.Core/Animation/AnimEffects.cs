using System.Numerics;
using System.Runtime.CompilerServices;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Animation;

/// <summary>애니메이션 효과 종류(지금은 VFX 하나 — 장면 파일의 <c>kind</c>).</summary>
public enum AnimEffectKind
{
    /// <summary>VFX(파티클 효과 — 이동 먼지·잔상·칼 궤적 등): <see cref="AnimEffect.Vfx"/>를 오브젝트의 붙는 점에서 From..To 동안 방출, 그 뒤 남은 파티클이 사라질 때까지.</summary>
    Vfx,
}

/// <summary>
/// 애니메이션 하나에 넣은 효과 한 줄: 어느 오브젝트에, 몇 프레임부터 몇 프레임까지(타임라인 띠), 어떤 VFX를.
/// 애니메이션마다 따로(공격 애니메이션에만 칼 궤적 — <see cref="AnimAction.Effects"/>).
/// </summary>
public sealed class AnimEffect
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public string ObjectId { get; set; } = "";
    public AnimEffectKind Kind { get; set; } = AnimEffectKind.Vfx;
    /// <summary>켜지는 첫 프레임.</summary>
    public int From { get; set; }
    /// <summary>마지막 프레임(포함): 이 프레임 끝까지 방출한 뒤 남은 파티클이 사라진다.</summary>
    public int To { get; set; }
    public bool Enabled { get; set; } = true;
    /// <summary>오브젝트 앞에 그리는지(아니면 뒤 — 칼날 뒤로 궤적).</summary>
    public bool Front { get; set; }

    /// <summary>넣어 둔 VFX 사본(장면 파일에 그림까지). 고칠 때는 새 객체로 바꿔 넣는다(사본끼리 나눠 씀 — 그리기 캐시도 이 참조로 앎).</summary>
    public VfxEffect? Vfx { get; set; }
    /// <summary>VFX를 가져온 에셋 id('에셋에서 다시 가져오기'용, 없으면 null).</summary>
    public string? VfxAssetId { get; set; }
    /// <summary>VFX 무작위 시드.</summary>
    public int Seed { get; set; } = 1;
    /// <summary>VFX가 붙는 점: 오브젝트 피벗 기준 그림 픽셀(y 아래 — 그림처럼).</summary>
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
    /// <summary>VFX가 오브젝트 회전을 따라 도는지(방출 모양·방향·로컬 파티클).</summary>
    public bool FollowRotation { get; set; } = true;

    /// <summary>끝 프레임 뒤로 남은 파티클이 사라지는 데 걸리는 프레임 수(<see cref="VfxSimulation.TailSeconds"/> × fps, <see cref="To"/>+1부터).</summary>
    public double TailFrames(int fps) => Vfx is { } fx ? VfxSimulation.TailSeconds(fx) * Math.Max(1, fps) : 0;

    /// <summary>프레임 <paramref name="frame"/>에 보이는지(켜진 동안과 그 뒤 남은 것이 사라지는 동안).</summary>
    public bool VisibleAt(double frame, int fps) => Enabled && frame >= From && frame <= To + 1 + TailFrames(fps);

    /// <summary>같은 id의 사본(<see cref="Vfx"/>는 나눠 씀 — 고치지 않고 바꿔 넣음).</summary>
    public AnimEffect Clone() => (AnimEffect)MemberwiseClone();

    /// <summary>같은 설정의 새 효과(새 id — 복제·붙여 넣기).</summary>
    public AnimEffect Copy() => new()
    {
        ObjectId = ObjectId, Kind = Kind, From = From, To = To, Enabled = Enabled, Front = Front,
        Vfx = Vfx, VfxAssetId = VfxAssetId, Seed = Seed, OffsetX = OffsetX, OffsetY = OffsetY, FollowRotation = FollowRotation,
    };
}

/// <summary>오브젝트 그림의 무기 끝(피벗에서 가장 먼 불투명 픽셀) — 칼 궤적 VFX의 기본 붙는 자리.</summary>
public static class AnimWeaponTip
{
    /// <summary>그림마다 피벗에서 가장 먼 불투명 픽셀 가운데(그림 픽셀 — 무기 끝).</summary>
    private static readonly ConditionalWeakTable<PixelImage, Tuple<float, float, Vector2>> Tips = new();

    /// <summary>오브젝트 첫 프레임에서 피벗으로부터 가장 먼 불투명 픽셀 가운데의 피벗 기준 자리(그림 픽셀, y 아래 — 무기 끝). 그림이 없거나 비었으면 (0, 0).</summary>
    public static Vector2 Offset(AnimObject o)
        => o.Frames.Count == 0 ? Vector2.Zero : TipOf(o.Frames[0], o.PivotX, o.PivotY) - new Vector2(o.PivotX, o.PivotY);

    /// <summary>그림에서 (<paramref name="px"/>, <paramref name="py"/>)(그림 픽셀)로부터 가장 먼 불투명 픽셀 가운데. 그림이 비었으면 그 점.</summary>
    private static Vector2 TipOf(PixelImage image, float px, float py)
    {
        if (Tips.TryGetValue(image, out var hit) && hit.Item1 == px && hit.Item2 == py) return hit.Item3;
        var best = new Vector2(px, py);
        float far = -1;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                if (image.Pixels[y * image.Width + x].A == 0) continue;
                float dx = x + 0.5f - px, dy = y + 0.5f - py, d = dx * dx + dy * dy;
                if (d <= far) continue;
                far = d;
                best = new Vector2(x + 0.5f, y + 0.5f);
            }
        Tips.AddOrUpdate(image, Tuple.Create(px, py, best));
        return best;
    }
}
