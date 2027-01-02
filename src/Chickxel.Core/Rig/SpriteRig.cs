using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>뼈를 심을 그림의 생김새(옆모습).</summary>
public enum RigKind
{
    /// <summary>네발 동물: 척추(꼬리 끝 → 머리)와 다리 넷(마디 셋 + 발).</summary>
    Quadruped,
    /// <summary>두 발로 선 캐릭터: 척추(골반 → 머리), 다리 둘(마디 둘 + 발), 팔 둘.</summary>
    Biped,
}

/// <summary>그림을 가른 부위. 값의 순서는 저장·칠하기용 번호이고 그리는 차례는 <see cref="SpriteRig.DrawOrder"/>.</summary>
public enum RigPart : byte
{
    None,
    /// <summary>몸통과 머리(척추를 따라 움직임).</summary>
    Body,
    Tail,
    /// <summary>가까운 뒷다리(두 발이면 가까운 다리).</summary>
    NearHind,
    /// <summary>가까운 앞다리(두 발이면 가까운 팔).</summary>
    NearFore,
    FarHind,
    FarFore,
}

/// <summary>
/// 부위 하나의 뼈 사슬: 이어진 관절 자리(픽셀 좌표, 픽셀 가운데 = +0.5, 아래가 +Y). 몸통은 골반 → 가슴 → 머리, 꼬리는 뿌리 → 끝,
/// 다리는 엉덩이(어깨) → … → 발목(발볼) → 발끝, 팔은 어깨 → 팔꿈치 → 손.
/// </summary>
public sealed record RigChain(RigPart Part, IReadOnlyList<Vector2> Joints)
{
    public RigChain With(int joint, Vector2 at)
    {
        var joints = Joints.ToArray();
        joints[joint] = at;
        return this with { Joints = joints };
    }
}

/// <summary>
/// 그림 한 장에 심은 뼈대: 부위마다 뼈 사슬 하나와, 픽셀마다 어느 부위인지. 오른쪽을 보는 그림을 기준으로 하고 왼쪽을 보면(<see cref="FacesLeft"/>) 만들 때 뒤집어 계산한 뒤 되돌린다 —
/// 그래도 관절·부위 지도는 원래 그림 좌표다. 먼 다리의 사슬이 있는데 그 부위 픽셀이 하나도 없으면 가까운 다리를 베껴(어둡게) 그린다.
/// </summary>
public sealed record SpriteRig
{
    public required RigKind Kind { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public bool FacesLeft { get; init; }
    public required IReadOnlyList<RigChain> Chains { get; init; }
    /// <summary>픽셀마다 부위(y × 너비 + x, 투명한 곳은 <see cref="RigPart.None"/>).</summary>
    public required IReadOnlyList<RigPart> Parts { get; init; }
    /// <summary>픽셀마다 그 자리 뒤에 몸통이 이어져 있는지(다리 아래 가려진 배·가슴 — 다리가 움직이면 드러나는 곳).</summary>
    public required IReadOnlyList<bool> BodyUnder { get; init; }

    /// <summary>뒤에서 앞으로 그리는 차례.</summary>
    public static IReadOnlyList<RigPart> DrawOrder { get; } = [RigPart.FarFore, RigPart.FarHind, RigPart.Tail, RigPart.Body, RigPart.NearHind, RigPart.NearFore];

    public RigChain? Chain(RigPart part) => Chains.FirstOrDefault(c => c.Part == part);

    public SpriteRig With(RigChain chain) => this with { Chains = [.. Chains.Select(c => c.Part == chain.Part ? chain : c)] };

    /// <summary>부위가 그림에 있는지(픽셀이 하나라도).</summary>
    public bool IsDrawn(RigPart part) => Parts.Contains(part);

    /// <summary>뼈가 없는 부위의 픽셀은 몸으로 본다(칠만 하고 뼈를 만들 수 없을 만큼 작은 부위가 사라지지 않게).</summary>
    internal SpriteRig Boned()
    {
        var lost = Enum.GetValues<RigPart>().Where(p => p is not (RigPart.None or RigPart.Body) && Chain(p) is null && IsDrawn(p)).ToHashSet();
        return lost.Count == 0 ? this : this with { Parts = [.. Parts.Select(p => lost.Contains(p) ? RigPart.Body : p)] };
    }

    /// <summary>걷기에 그려지는 부위인지: 그림에 있거나, 없어도 가까운 쪽을 베껴 그리는 먼 다리·팔.</summary>
    public bool IsUsed(RigPart part) => IsDrawn(part) || part == RigPart.FarHind && IsDrawn(RigPart.NearHind) || part == RigPart.FarFore && IsDrawn(RigPart.NearFore);

    /// <summary>좌우로 뒤집은 뼈대.</summary>
    public SpriteRig Mirror()
    {
        var parts = new RigPart[Parts.Count];
        var under = new bool[Parts.Count];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) (parts[y * Width + x], under[y * Width + x]) = (Parts[y * Width + Width - 1 - x], BodyUnder[y * Width + Width - 1 - x]);
        return this with
        {
            FacesLeft = !FacesLeft,
            Parts = parts,
            BodyUnder = under,
            Chains = [.. Chains.Select(c => c with { Joints = [.. c.Joints.Select(j => new Vector2(Width - j.X, j.Y))] })],
        };
    }

    /// <summary>그림의 <paramref name="box"/>만 잘라 낸 그림에 맞춘 뼈대.</summary>
    internal SpriteRig Crop(System.Drawing.Rectangle box)
    {
        var cells = Enumerable.Range(0, box.Width * box.Height).Select(i => (box.Y + i / box.Width) * Width + box.X + i % box.Width).ToArray();
        return this with
        {
            Width = box.Width, Height = box.Height, Parts = [.. cells.Select(i => Parts[i])], BodyUnder = [.. cells.Select(i => BodyUnder[i])],
            Chains = [.. Chains.Select(c => c with { Joints = [.. c.Joints.Select(j => j - new Vector2(box.X, box.Y))] })],
        };
    }

    internal static PixelImage Mirror(PixelImage image)
    {
        var result = new PixelImage(image.Width, image.Height);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++) result.Pixels[y * image.Width + x] = image.Pixels[y * image.Width + image.Width - 1 - x];
        return result;
    }
}
