namespace Chickxel.Core.Vfx;

/// <summary>엔진 내보내기 안내의 종류(화면 글은 UI가 언어별로 고른다).</summary>
public enum VfxExportNoteKind
{
    /// <summary>대상 그림(잔상, <see cref="VfxBuiltinTextures.Actor"/>)을 쓰는 방출기는 엔진에 없는 기능이라 빠졌다(Unity·Godot).</summary>
    ActorSkipped,
    /// <summary>움직인 거리로 방출(<see cref="VfxEmitter.RateOverDistance"/>)은 Godot에 없어 시간으로만 방출한다.</summary>
    DistanceIgnored,
    /// <summary>움직인 거리로 방출은 Unity에서 월드 공간에서만 되므로 그 방출기는 월드 공간으로 바뀌었다.</summary>
    DistanceForcesWorld,
    /// <summary>리본은 Godot Line2D + 지나온 자리를 적는 짧은 스크립트(씬 안에 들어 있음)로 그린다.</summary>
    RibbonScript,
    /// <summary>Unity TrailRenderer는 늘 월드에 자국을 남겨, 월드 공간을 끈 리본도 효과를 따라 움직이지 않는다.</summary>
    RibbonWorldOnly,
    /// <summary>Godot에는 "태어날 때" 하위 방출이 없어 대상이 부모의 방출을 따라 하는 노드로 근사했다(부모 파티클 자리에 모이지 않음).</summary>
    BirthSubEmitterApprox,
    /// <summary>Godot 파티클 꼬리는 Forward+·Mobile 렌더러에서만 보이고 머리 그림 대신 띠를 그린다.</summary>
    TrailNeedsForward,
    /// <summary>Godot 씬의 방출은 AnimationPlayer가 켠다(자동 재생 — 편집기에서는 AnimationPlayer를 재생해 미리 봄). 효과 전체 안내라 방출기 이름은 빈칸.</summary>
    AnimationPlayerStarts,
}

/// <summary>내보내기 안내 하나: 종류와 해당 방출기 이름(효과 전체면 빈칸).</summary>
public sealed record VfxExportNote(VfxExportNoteKind Kind, string Emitter);
