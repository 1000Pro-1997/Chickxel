using System.IO.Compression;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 앱에 든 기본 동작(걷기·달리기·공격 등)과 그 동작을 보여 줄 마네킹. 동작 파일을 따로 구하지 않아도 사람 모양 캐릭터를 걷게 할 수 있다.
/// 원본은 Quaternius Universal Animation Library 1·2(CC0) — <c>tools/build-motion-library.py</c>가 만든 glTF 하나(<c>Scene3D/Motions/motions.glb.gz</c>)를 처음 쓸 때 읽는다.
/// </summary>
public static class MotionLibrary
{
    private static readonly Lazy<ModelScene> Loaded = new(Read);

    /// <summary>모든 동작이 든 마네킹 장면.</summary>
    public static ModelScene Mannequin => Loaded.Value;

    /// <summary>동작 이름들(파일에 든 이름 = 붙인 애니메이션·프레임 태그 이름, 화면에는 <see cref="DisplayName"/>). 이동 → 점프 → 싸움 → 그 밖 차례.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Groups { get; } =
    [
        ["Idle", "Walk", "WalkProud", "Run", "Sprint", "Sneak", "Carry", "ZombieWalk"],
        ["JumpStart", "JumpAir", "JumpLand", "Roll"],
        ["Slash", "SlashCombo", "Block", "Punch", "Cast", "Throw", "Hit", "Death"],
        ["PickUp", "Chop", "Push", "Swim", "Sit", "Dance"],
    ];

    /// <summary>화면 언어로 쓴 동작 이름.</summary>
    public static string DisplayName(string id) => CoreStrings.GetResourceString("Motion_" + id) ?? id;

    /// <summary>마네킹에 동작 하나만 든 장면.</summary>
    public static ModelScene MannequinWith(string id) => ModelAnimationImport.WithAnimations(Mannequin, [Clip(id)]);

    /// <summary>
    /// 동작 하나를 캐릭터에 붙인다. 마네킹과 같은 뼈대가 아니면 이름이 같아도 쉬는 자세를 맞춰 옮긴다(<see cref="HumanoidRetarget"/> — 마네킹의 쉬는 자세는 믿을 수 있음).
    /// 캐릭터가 사람 뼈대가 아니면 <see cref="InvalidDataException"/>.
    /// </summary>
    public static AnimationImportResult Attach(ModelScene target, string id)
    {
        ArgumentNullException.ThrowIfNull(target);
        var source = MannequinWith(id);
        // 엉덩이·팔·다리 가운데 키를 받을 수 없는(행렬로 놓인) 뼈가 있으면 걷는 모양이 나오지 않는다
        if (!HumanoidRetarget.CanPose(target)) throw new InvalidDataException(CoreStrings.AnimImport_NoMatchingBones);
        return HumanoidRetarget.SameSkeleton(target, source) ? ModelAnimationImport.Attach(target, source, id)
            : ModelAnimationImport.Retarget(target, source, id, source.Animations[0].Channels.Select(c => c.Node).Distinct().Count());
    }

    /// <summary>되풀이하는 동작(나머지는 한 번 하고 끝남 — 공격은 처음 자세로 돌아와도 되풀이가 아님).</summary>
    private static readonly HashSet<string> Repeating =
        ["Idle", "Walk", "WalkProud", "Run", "Sprint", "Sneak", "Carry", "ZombieWalk", "JumpAir", "Chop", "Push", "Swim", "Sit", "Dance"];

    private static ModelAnimation Clip(string id)
        => Mannequin.Animations.FirstOrDefault(a => a.Name == id) ?? throw new ArgumentException($"unknown motion \"{id}\"", nameof(id));

    private static ModelScene Read()
    {
        using var stream = typeof(MotionLibrary).Assembly.GetManifestResourceStream("Chickxel.Motions.motions.glb.gz")
            ?? throw new InvalidOperationException("motion library is missing");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        var scene = GltfReader.Read(bytes.ToArray(), null, "Mannequin");
        return ModelAnimationImport.WithAnimations(scene,
            [.. scene.Animations.Select(a => new ModelAnimation { Name = a.Name, Channels = a.Channels, Repeats = Repeating.Contains(a.Name) })]);
    }
}
