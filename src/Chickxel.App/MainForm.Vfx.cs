namespace Chickxel.App;

public sealed partial class MainForm : Ai.IVfxHost
{
    /// <summary>
    /// VFX 만들기를 연다: 기능 제작의 'VFX' 쪽 안에(기능 제작이 닫혀 있으면 함께 연다 — VFX는 따로 탭·창을 두지 않음). 이미 열려 있으면 그 쪽을 보인다.
    /// </summary>
    private VfxWorkspace OpenVfxWorkspace()
    {
        if (WorkspaceTool(Workspace.Vfx) is VfxWorkspace open)
        {
            open.DockIn();
            return open;
        }
        var workspace = new VfxWorkspace(this, _ctx, _settings);
        workspace.Host(this, Workspace.Vfx, _ => false, docked: true);
        return workspace;
    }

    /// <summary>에셋 관리자의 'VFX에서 열기': 기능 제작의 VFX 쪽을 열고 그 VFX 에셋을 연다.</summary>
    public void OpenVfx(string assetId) => OpenVfxWorkspace().OpenAsset(assetId);

    /// <summary>애니메이션 효과 칸의 'VFX 탭 열기'·기능 제작의 VFX 쪽: VFX 만들기를 연다.</summary>
    internal void OpenVfxTab() => OpenVfxWorkspace();

    /// <summary>열려 있는 VFX 작업 화면(AI 도구가 씀 — 닫혀 있으면 null).</summary>
    internal VfxWorkspace? CurrentVfxWorkspace => WorkspaceTool(Workspace.Vfx) as VfxWorkspace;

    Ai.IVfxTarget? Ai.IVfxHost.Vfx => CurrentVfxWorkspace;

    bool Ai.IAiHost.VfxTabShown => CurrentVfxWorkspace is { IsOnScreen: true };
}
