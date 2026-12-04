using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

/// <summary>3D 오브젝트 레이어를 고르면 쓰는 캔버스 도구.</summary>
public enum ModelTool
{
    /// <summary>끌어 옮기기(X·Y·Z 축 화살표, 가운데 네모·빈 곳 = 화면 평면).</summary>
    Move,
    /// <summary>끌어 돌리기와 빛(3D 미리보기와 같은 손잡이 — 모델과 함께 도는 X·Y 고리, 바깥 Z 고리, 고리 밖 = 자유 회전, 축 표시, 해·빛 앞뒤 막대).</summary>
    Rotate,
    /// <summary>끌어 크기 바꾸기(모델 X·Y·Z 축 손잡이, 가운데 네모·빈 곳 = 고르게).</summary>
    Scale,
    /// <summary>끌어 회전·크기 중심 옮기기(오브젝트는 제자리).</summary>
    Pivot,
}

/// <summary>3D 오브젝트 변형을 고칠 때(도구 설정 숫자·초기화·앞 프레임 값, 캔버스 3D 도구) 바꿀 프레임.</summary>
public enum ModelFrameScope
{
    /// <summary>지금 프레임만.</summary>
    Current,
    /// <summary>모든 프레임.</summary>
    All,
    /// <summary>지금 프레임부터 마지막 프레임까지.</summary>
    FromHere,
    /// <summary>첫 프레임부터 지금 프레임까지.</summary>
    UpToHere,
}

// 3D 오브젝트 레이어 모드: 그 레이어를 고르면 도구 막대가 3D 도구(옮기기·돌리기·크기)로 바뀌고, 캔버스에서 끌면 '적용할 프레임'의 변형이 바뀐다.
public sealed partial class EditorContext
{
    private ModelTool _modelTool = ModelTool.Rotate;

    /// <summary>3D 변형을 고칠 때 바꿀 프레임(보기 상태 — 실행취소 대상 아님).</summary>
    public ModelFrameScope ModelScope { get; set; }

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

    /// <summary>'적용할 프레임'(<see cref="ModelScope"/>)의 프레임 번호(차례대로).</summary>
    public IReadOnlyList<int> ModelScopeFrames
    {
        get
        {
            int count = Project?.Frames.Count ?? 0, now = Math.Clamp(_frame, 0, Math.Max(0, count - 1));
            if (count == 0) return [];
            return ModelScope switch
            {
                ModelFrameScope.All => [.. Enumerable.Range(0, count)],
                ModelFrameScope.FromHere => [.. Enumerable.Range(now, count - now)],
                ModelFrameScope.UpToHere => [.. Enumerable.Range(0, now + 1)],
                _ => [now],
            };
        }
    }

    /// <summary>
    /// 현재 3D 오브젝트 레이어에서 '적용할 프레임'마다 변형을 <paramref name="edit"/>(프레임 번호, 그 프레임 변형 → 새 변형)으로 바꾼다
    /// (그림을 다시 그림, 실행취소 한 단계 — 레이어 밖으로 나가면 레이어를 넓힘). 잠긴 레이어면 하지 않고 false.
    /// </summary>
    public bool EditModelTransforms(Func<int, ModelTransform, ModelTransform> edit)
    {
        if (Project is not { } p || CurrentModelLayer is not { } layer || p.IsLayerLocked(layer)) return false;
        var changes = new List<(int Frame, ModelTransform Transform)>();
        foreach (int f in ModelScopeFrames)
        {
            var old = p.GetModelTransform(layer, f);
            var t = edit(f, old).Sanitized();
            if (t != old) changes.Add((f, t));
        }
        if (changes.Count == 0) return true;
        int frame = _frame;
        Structural(() => p.SetModelTransformsFitted(layer, changes, frame));
        return true;
    }

    /// <summary>현재 3D 오브젝트 레이어의 회전·크기 중심을 바꾼다(그림은 그대로, 실행취소됨). 잠긴 레이어면 하지 않고 false.</summary>
    public bool SetCurrentModelPivot(Vector3 pivot)
    {
        if (Project is not { } p || CurrentModelLayer is not { } layer || p.IsLayerLocked(layer)) return false;
        Structural(() => p.SetModelPivot(layer, pivot));
        return true;
    }

    /// <summary>현재 3D 오브젝트 레이어의 빛 쓰는 방식을 바꾼다(다시 그림, 실행취소됨). 잠긴 레이어면 하지 않고 false.</summary>
    public bool SetCurrentModelLightMode(ModelLightMode mode)
    {
        if (Project is not { } p || CurrentModelLayer is not { } layer || p.IsLayerLocked(layer)) return false;
        if (layer.Model!.Render.LightMode != mode) Structural(() => p.SetModelLightMode(layer, mode));
        return true;
    }
}
