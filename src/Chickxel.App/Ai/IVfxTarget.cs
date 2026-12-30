using Chickxel.Core.Vfx;

namespace Chickxel.App.Ai;

/// <summary>
/// AI의 VFX 도구가 고치는 효과: 앱에서는 VFX 탭(<see cref="VfxWorkspace"/>), 창 없이 도는 명령에서는 VFX 파일·내 VFX 에셋(<see cref="HeadlessVfx"/>).
/// </summary>
internal interface IVfxTarget
{
    /// <summary>지금 고치는 효과.</summary>
    VfxEffect Current { get; }

    /// <summary>남에게 받은 VFX라 처음 고칠 때 내 사본을 만드는지.</summary>
    bool IsReceived { get; }

    VfxMotion PreviewMotion { get; set; }
    double PreviewSpeed { get; set; }
    VfxPreviewProp PreviewProp { get; set; }

    /// <summary>AI가 만든 효과로 바꾼다(값은 허용 범위로 맞춤).</summary>
    void ApplyFromAi(VfxEffect fx);

    /// <summary>미리보기 띠 굽기 설정(움직임 길·빠르기·소품·대상 그림).</summary>
    VfxBakeOptions StripOptions(VfxMotion motion, double seconds, double fps);
}

/// <summary>AI 도구에 VFX 대상을 건네는 쪽(메인 창의 VFX 탭, 창 없이 도는 명령).</summary>
internal interface IVfxHost
{
    /// <summary>고칠 VFX(열린 것이 없으면 null).</summary>
    IVfxTarget? Vfx { get; }
}
