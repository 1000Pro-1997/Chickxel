using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

/// <summary>3D 오브젝트 레이어를 고르면 쓰는 캔버스 도구.</summary>
public enum ModelTool
{
    /// <summary>끌어 옮기기(화면 평면, Shift = 앞뒤).</summary>
    Move,
    /// <summary>끌어 돌리기(좌우 = 세로축, 위아래 = 가로축, Shift = 시선축).</summary>
    Rotate,
    /// <summary>끌어 크기 바꾸기(오른쪽·위 = 크게).</summary>
    Scale,
}

// 3D 오브젝트 레이어 모드: 그 레이어를 고르면 도구 막대가 3D 도구(옮기기·돌리기·크기)로 바뀌고, 캔버스에서 끌면 지금 프레임의 변형이 바뀐다.
public sealed partial class EditorContext
{
    private ModelTool _modelTool = ModelTool.Rotate;

    /// <summary>3D 도구(보기 상태 — 실행취소 대상 아님).</summary>
    public ModelTool ModelTool
    {
        get => _modelTool;
        set
        {
            if (_modelTool == value) return;
            _modelTool = value;
            ToolChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>현재 레이어가 3D 오브젝트 레이어인지(도구 막대·도구 설정·캔버스가 3D 조작으로 바뀜).</summary>
    public bool IsModelSelected => CurrentLayerObject?.IsModel == true;

    /// <summary>현재 3D 오브젝트 레이어(아니면 null).</summary>
    public Layer? CurrentModelLayer => CurrentLayerObject is { IsModel: true } l ? l : null;

    /// <summary>현재 3D 오브젝트 레이어의 지금 프레임 변형(3D 레이어가 아니면 <see cref="ModelTransform.Identity"/>).</summary>
    public ModelTransform CurrentModelTransform
        => Project is { } p && CurrentModelLayer is { } l ? p.GetModelTransform(l, _frame) : ModelTransform.Identity;

    /// <summary>현재 3D 오브젝트 레이어의 지금 프레임 변형을 바꾼다(그림을 다시 그림, 실행취소됨). 잠긴 레이어면 하지 않고 false.</summary>
    public bool SetCurrentModelTransform(ModelTransform transform)
    {
        if (Project is not { } p || CurrentModelLayer is not { } layer || p.IsLayerLocked(layer)) return false;
        var t = transform.Sanitized();
        if (t == p.GetModelTransform(layer, _frame)) return true;
        int frame = _frame;
        Structural(() => p.SetModelTransforms(layer, [(frame, t, layer.Model!.RenderFrame(t, layer.PartSize))]));
        return true;
    }
}
