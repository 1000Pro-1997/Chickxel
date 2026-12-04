using System.Drawing;
using System.Numerics;
using Chickxel.Core.Localization;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Model;

// 3D 오브젝트 레이어: 모델을 담은 자리 있는 레이어. 셀은 프레임마다 그 프레임의 변형으로 모델을 그린 그림이라 합성·내보내기·저장은 다른 자리 있는 레이어와 같다(2D 픽셀).
// 변형·모델을 바꾸면 그린 그림을 셀로 바꿔 넣는다(실행취소됨). 그리기는 무거우므로 앱은 작업 스레드에서 그려 그림을 넘긴다(그림 없이 부르면 여기서 그림).
public sealed partial class SpriteProject
{
    /// <summary>끄는 중 미리 보기: 이 레이어·프레임의 셀 대신 보이는 그림(실행취소·저장 대상 아님).</summary>
    private (Layer Layer, Frame Frame, PixelImage Image)? _modelPreview;

    /// <summary>3D 오브젝트 레이어 <paramref name="layer"/>의 프레임 <paramref name="frameIndex"/> 변형(그 프레임에 없으면 <see cref="ModelTransform.Identity"/>).</summary>
    public ModelTransform GetModelTransform(Layer layer, int frameIndex)
        => (uint)frameIndex < (uint)_frames.Count && _frames[frameIndex].ModelPoses.TryGetValue(layer, out var t) ? t : ModelTransform.Identity;

    /// <summary>모든 프레임의 변형(프레임 차례) — 작업 스레드에서 모든 프레임을 다시 그릴 때 넘긴다.</summary>
    public ModelTransform[] GetModelTransforms(Layer layer) => [.. Enumerable.Range(0, _frames.Count).Select(f => GetModelTransform(layer, f))];

    private void RequireModelLayer(Layer layer)
    {
        if (IndexOfReference(_layers, layer) < 0) throw new ArgumentException(DomainStrings.Project_LayerNotInProject, nameof(layer));
        if (!layer.IsModel) throw new ArgumentException(DomainStrings.Model3D_NotModelLayer, nameof(layer));
    }

    private static void RequireSize(PixelImage image, Size size)
    {
        if (image.Size != size) throw new ArgumentException(DomainStrings.Project_PartCelSizeMismatch, nameof(image));
    }

    /// <summary>
    /// 3D 오브젝트 레이어를 최상위 맨 위(또는 <paramref name="index"/> 자리)에 넣는다: 크기 <paramref name="size"/>, 자리는 안 주면 캔버스 가운데,
    /// 모든 프레임이 변형 없이(<see cref="ModelTransform.Identity"/>) 같은 그림 <paramref name="image"/>(null이면 여기서 그림)로 시작한다.
    /// 문서 공통 빛을 쓰면 같은 방식의 다른 3D 레이어도 이 빛으로 다시 그린다(같은 단계).
    /// </summary>
    public Layer AddModelLayer(ModelObject model, Size size, PixelImage? image = null, string? name = null, Point? offset = null, int? index = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ValidatePartSize(size.Width, size.Height);
        image ??= model.RenderFrame(ModelTransform.Identity, size);
        RequireSize(image, size);
        int at = TopLevelInsertIndex(index ?? _layers.Count);
        var layer = new Layer(string.IsNullOrWhiteSpace(name) ? UniqueLayerName(model.Source.Name.Length > 0 ? model.Source.Name : NextLayerName()) : UniqueLayerName(name.Trim()))
        {
            Kind = LayerKind.Part,
            PartSize = size,
            PartOffset = offset ?? new Point((_width - size.Width) / 2, (_height - size.Height) / 2),
            Model = model,
        };
        var others = SharedLightUpdates(layer, model.Render);
        Edit(DomainStrings.Model3D_AddLayer, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            _layers.Insert(at, layer);
            for (int f = 0; f < _frames.Count; f++) _cels[new CelKey(layer, _frames[f], null)] = f == 0 ? image : image.Clone();
            foreach (var (other, m, otherImages) in others) PutModel(other, m, otherImages);
        });
        return layer;
    }

    /// <summary>
    /// <paramref name="render"/>가 문서 공통 빛을 쓰면, 같은 방식의 다른 3D 레이어(<paramref name="self"/> 빼고) 중 빛이 다른 것을 그 빛으로 바꾼 모델과
    /// 다시 그린 그림(프레임 차례). Edit 밖에서 부르고 결과는 Edit 안에서 <see cref="PutModel"/>로 넣는다.
    /// </summary>
    private List<(Layer Layer, ModelObject Model, PixelImage[] Images)> SharedLightUpdates(Layer self, ModelRenderSettings render)
    {
        var others = new List<(Layer, ModelObject, PixelImage[])>();
        if (render.LightMode != ModelLightMode.Global) return others;
        foreach (var other in _layers)
        {
            if (ReferenceEquals(other, self) || other.Model is not { Render.LightMode: ModelLightMode.Global } m || SameLight(m.Render, render)) continue;
            var lit = m with { Render = WithLight(m.Render, render) };
            others.Add((other, lit, lit.RenderFrames(GetModelTransforms(other), other.PartSize)));
        }
        return others;
    }

    /// <summary>모델과 다시 그린 그림을 넣는다(지운 — 안 보이는 — 프레임은 그대로 비워 둠). Edit 안에서.</summary>
    private void PutModel(Layer target, ModelObject model, IReadOnlyList<PixelImage> frames)
    {
        target.Model = model;
        for (int f = 0; f < _frames.Count; f++)
        {
            var key = new CelKey(target, _frames[f], ActiveKey(target));
            if (_cels.ContainsKey(key)) _cels[key] = frames[f];
        }
    }

    /// <summary>
    /// 프레임들의 변형과 그 변형으로 그린 그림을 넣는다(실행취소 한 단계). 그림 크기는 레이어 크기와 같아야 한다. 끄는 중 미리 보기는 지운다.
    /// </summary>
    public void SetModelTransforms(Layer layer, IReadOnlyList<(int Frame, ModelTransform Transform, PixelImage Image)> frames, string? label = null)
    {
        RequireModelLayer(layer);
        foreach (var (f, _, image) in frames)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)f, (uint)_frames.Count, nameof(frames));
            RequireSize(image, layer.PartSize);
        }
        _modelPreview = null;
        Edit(label ?? DomainStrings.Model3D_Transform, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            foreach (var (f, transform, image) in frames)
            {
                var frame = _frames[f];
                var t = transform.Sanitized();
                if (t == ModelTransform.Identity) frame.ModelPoses.Remove(layer);
                else frame.ModelPoses[layer] = t;
                _cels[new CelKey(layer, frame, ActiveKey(layer))] = image;
            }
        });
    }

    /// <summary>프레임 하나의 변형을 바꾼다(여기서 그림, 실행취소됨).</summary>
    public void SetModelTransform(Layer layer, int frameIndex, ModelTransform transform)
    {
        RequireModelLayer(layer);
        var t = transform.Sanitized();
        SetModelTransforms(layer, [(frameIndex, t, layer.Model!.RenderFrame(t, layer.PartSize))]);
    }

    /// <summary>
    /// 프레임 여러 개의 변형을 바꾼다(실행취소 한 단계 — 도구 설정의 '적용할 프레임'). 바뀐 모습이 레이어 밖으로 나가면 레이어를 그만큼 넓히고
    /// (오브젝트는 제자리·제 픽셀 크기 — <see cref="ModelObject.Expand"/>) 모든 프레임을 새 크기로 다시 그린다 — 2D 그림처럼 밖으로 나가도 잘리지 않게.
    /// 레이어를 줄이지는 않는다. 셀을 지운(안 보이는) 프레임은 변형만 바꾸고 비워 두되, <paramref name="shown"/> 프레임(지금 고치는 프레임)은 보이게 그린다.
    /// </summary>
    public void SetModelTransformsFitted(Layer layer, IReadOnlyList<(int Frame, ModelTransform Transform)> changes, int shown, string? label = null)
    {
        RequireModelLayer(layer);
        foreach (var (f, _) in changes) ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)f, (uint)_frames.Count, nameof(changes));
        if (changes.Count == 0) return;
        var model = layer.Model!;
        var size = layer.PartSize;
        var list = changes.Select(c => (c.Frame, Transform: c.Transform.Sanitized())).ToList();
        var whole = new Rectangle(Point.Empty, size);
        var area = whole;
        foreach (var (_, t) in list) area = Rectangle.Union(area, model.FitArea(t, size));
        // 붙이기 전 모습으로: 그림이 있는(보이는) 프레임과 지금 고치는 프레임만 그린다
        var visible = Enumerable.Range(0, _frames.Count).Where(f => f == shown || _cels.ContainsKey(new CelKey(layer, _frames[f], ActiveKey(layer)))).ToHashSet();
        _modelPreview = null;
        if (area == whole)
        {
            var drawn = list.Where(c => visible.Contains(c.Frame)).ToList();
            var images = model.RenderFrames([.. drawn.Select(c => c.Transform)], size);
            Edit(label ?? DomainStrings.Model3D_Transform, ProjectChange.Layers | ProjectChange.Pixels, () =>
            {
                foreach (var (f, t) in list) SetPose(_frames[f], t);
                for (int i = 0; i < drawn.Count; i++) _cels[new CelKey(layer, _frames[drawn[i].Frame], ActiveKey(layer))] = images[i];
            });
            return;
        }
        var grown = model.Expand(size, area);
        var transforms = GetModelTransforms(layer);
        foreach (var (f, t) in list) transforms[f] = t;
        var all = grown.RenderFrames(transforms, area.Size);
        Edit(label ?? DomainStrings.Model3D_Transform, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            layer.Model = grown;
            layer.PartOffset = new Point(layer.PartOffset.X + area.X, layer.PartOffset.Y + area.Y);
            layer.PartSize = area.Size;
            foreach (var (f, t) in list) SetPose(_frames[f], t);
            // 지운(안 보이는) 프레임은 그대로 비워 둔다
            foreach (int f in visible) _cels[new CelKey(layer, _frames[f], ActiveKey(layer))] = all[f];
        });

        void SetPose(Frame frame, ModelTransform t)
        {
            if (t == ModelTransform.Identity) frame.ModelPoses.Remove(layer);
            else frame.ModelPoses[layer] = t;
        }
    }

    /// <summary>
    /// 모델·그리기 설정·크기를 바꾸고 모든 프레임을 다시 그린 그림 <paramref name="images"/>(프레임 차례, 크기 = <paramref name="size"/>, null이면 여기서 그림)로 바꾼다
    /// (실행취소 한 단계, 지운 — 안 보이는 — 프레임은 그대로 비워 둠). 크기가 바뀌면 레이어 가운데가 제자리에 남는다. 프레임 변형은 그대로.
    /// 문서 공통 빛(<see cref="ModelLightMode.Global"/>)을 쓰면 같은 방식의 다른 3D 레이어도 이 빛으로 다시 그린다(같은 단계).
    /// </summary>
    public void SetModelObject(Layer layer, ModelObject model, Size size, IReadOnlyList<PixelImage>? images = null, string? label = null)
    {
        RequireModelLayer(layer);
        ArgumentNullException.ThrowIfNull(model);
        ValidatePartSize(size.Width, size.Height);
        images ??= model.RenderFrames(GetModelTransforms(layer), size);
        if (images.Count != _frames.Count) throw new ArgumentException(null, nameof(images));
        foreach (var image in images) RequireSize(image, size);
        var others = SharedLightUpdates(layer, model.Render);
        _modelPreview = null;
        Edit(label ?? DomainStrings.Model3D_ChangeModel, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            if (layer.PartSize != size)
            {
                var old = layer.PartSize;
                layer.PartOffset = new Point(layer.PartOffset.X + (old.Width - size.Width) / 2, layer.PartOffset.Y + (old.Height - size.Height) / 2);
                layer.PartSize = size;
            }
            PutModel(layer, model, images);
            foreach (var (other, m, otherImages) in others) PutModel(other, m, otherImages);
        });
    }

    /// <summary>문서 공통 빛(<see cref="ModelLightMode.Global"/>을 쓰는 첫 3D 레이어의 그리기 설정 — <paramref name="except"/>는 빼고), 없으면 null.</summary>
    public ModelRenderSettings? GlobalModelLight(Layer? except = null)
        => _layers.FirstOrDefault(l => !ReferenceEquals(l, except) && l.Model is { Render.LightMode: ModelLightMode.Global })?.Model!.Render;

    /// <summary>
    /// 3D 레이어의 빛 쓰는 방식을 바꾸고 다시 그린다(실행취소 한 단계). 문서 공통 빛으로 바꾸면 이미 있는 공통 빛(다른 레이어의 것)을 받고,
    /// 없으면 이 레이어의 빛이 공통 빛이 된다.
    /// </summary>
    public void SetModelLightMode(Layer layer, ModelLightMode mode)
    {
        RequireModelLayer(layer);
        var model = layer.Model!;
        if (model.Render.LightMode == mode) return;
        var render = model.Render with { LightMode = mode };
        if (mode == ModelLightMode.Global && GlobalModelLight(layer) is { } shared) render = WithLight(render, shared);
        SetModelObject(layer, model with { Render = render }, layer.PartSize, label: DomainStrings.Model3D_ChangeModel);
    }

    /// <summary><paramref name="target"/>에 <paramref name="light"/>의 빛(방향·뒤쪽·주변광·세기)을 넣은 설정.</summary>
    public static ModelRenderSettings WithLight(ModelRenderSettings target, ModelRenderSettings light) => target with
    {
        LightYaw = light.LightYaw,
        LightPitch = light.LightPitch,
        LightBack = light.LightBack,
        Ambient = light.Ambient,
        LightStrength = light.LightStrength,
    };

    private static bool SameLight(ModelRenderSettings a, ModelRenderSettings b)
        => a.LightYaw == b.LightYaw && a.LightPitch == b.LightPitch && a.LightBack == b.LightBack && a.Ambient == b.Ambient && a.LightStrength == b.LightStrength;

    /// <summary>
    /// 회전·크기 중심을 <paramref name="pivot"/>(맞춤 범위 가운데에서, 월드 단위)로 옮긴다(실행취소 한 단계). 그림은 그대로 — 프레임마다 변형의 이동을
    /// 그만큼 고쳐 오브젝트가 제자리에 남는다(새 중심 기준으로 같은 모습).
    /// </summary>
    public void SetModelPivot(Layer layer, Vector3 pivot)
    {
        RequireModelLayer(layer);
        var model = layer.Model!;
        if (!float.IsFinite(pivot.X) || !float.IsFinite(pivot.Y) || !float.IsFinite(pivot.Z) || pivot == model.Pivot) return;
        var shift = pivot - model.Pivot;
        _modelPreview = null;
        Edit(DomainStrings.Model3D_Pivot, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            layer.Model = model with { Pivot = pivot };
            // 중심 기준 변형 M(v − c) + c + T가 같게: T' = T + M·d − d (d = 옮긴 만큼)
            foreach (var frame in _frames)
            {
                if (!frame.ModelPoses.TryGetValue(layer, out var t)) continue;
                frame.ModelPoses[layer] = t with { Position = t.Position + Vector3.Transform(shift, t.Linear) - shift };
            }
        });
    }

    /// <summary>
    /// 3D 오브젝트 레이어를 그림만 남은 자리 있는 레이어로 바꾼다(실행취소됨): 지금 셀 그림은 그대로이고 모델·프레임 변형은 버린다 — 바꾼 뒤에는 픽셀로 그릴 수 있다.
    /// </summary>
    public void ConvertModelToPixels(Layer layer)
    {
        RequireModelLayer(layer);
        _modelPreview = null;
        Edit(DomainStrings.Model3D_ToPixels, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            layer.Model = null;
            foreach (var f in _frames) f.ModelPoses.Remove(layer);
        });
    }

    /// <summary>
    /// 끄는 중 미리 보기: 3D 오브젝트 레이어 프레임의 셀 대신 <paramref name="image"/>를 보인다(null = 끝, 실행취소·수정됨 표시 없음).
    /// 다음 <see cref="SetModelTransforms"/>·<see cref="SetModelObject"/>·실행취소·다른 편집에서 지워진다.
    /// </summary>
    public void SetModelPreview(Layer layer, int frameIndex, PixelImage? image)
    {
        if (image is null)
        {
            if (_modelPreview is null) return;
            _modelPreview = null;
        }
        else
        {
            RequireModelLayer(layer);
            RequireSize(image, layer.PartSize);
            _modelPreview = (layer, _frames[frameIndex], image);
        }
        NotifyChanged(ProjectChange.Pixels, markDirty: false);
    }

    /// <summary>미리 보기 그림(그 레이어·프레임이 아니거나 레이어가 3D가 아니면 null).</summary>
    private PixelImage? ModelPreviewOf(Layer layer, int frameIndex)
        => _modelPreview is { } p && ReferenceEquals(p.Layer, layer) && layer.IsModel && (uint)frameIndex < (uint)_frames.Count && ReferenceEquals(p.Frame, _frames[frameIndex])
            ? p.Image
            : null;

    /// <summary>새 빈 프레임 <paramref name="frame"/>에 3D 오브젝트 레이어마다 이웃 프레임 <paramref name="from"/>의 변형과 그림(사본)을 넣는다. Edit 안에서.</summary>
    private void FillModelFrame(Frame frame, Frame from)
    {
        foreach (var layer in _layers)
        {
            if (!layer.IsModel) continue;
            if (from.ModelPoses.TryGetValue(layer, out var pose)) frame.ModelPoses[layer] = pose;
            var key = new CelKey(layer, from, ActiveKey(layer));
            if (_cels.TryGetValue(key, out var cel)) _cels[key with { Frame = frame }] = cel.Clone();
        }
    }

    /// <summary>
    /// 프레임 <paramref name="frame"/>에서 3D 레이어 <paramref name="layer"/>를 안 보이게(셀을 지움) 하고 변형 <paramref name="pose"/>를 넣는다
    /// (셀을 지운 칸을 복사한 프레임 붙이기 — <see cref="CelCopy.Hidden"/>, 3D가 아니게 된 레이어는 건너뜀). Edit 안에서.
    /// </summary>
    private void PutHiddenModel(Layer layer, Frame frame, ModelTransform pose)
    {
        if (!layer.IsModel) return;
        if (pose == ModelTransform.Identity) frame.ModelPoses.Remove(layer);
        else frame.ModelPoses[layer] = pose;
        _cels.Remove(new CelKey(layer, frame, ActiveKey(layer)));
    }

    /// <summary>
    /// 들어온(다른 문서에서 붙인·합친) 레이어 <paramref name="arrived"/> 중 문서 공통 빛을 쓰는 3D 레이어를 공통 빛 <paramref name="shared"/>(들어오기 전 이 문서의 것 —
    /// null이면 들어온 첫 레이어의 빛이 공통 빛이 됨)로 바꾸고 다시 그린다(지운 — 안 보이는 — 프레임은 그대로 비워 둠).
    /// <see cref="Edit(string, ProjectChange, Action)"/> 안에서(또는 기록 없는 새 프로젝트에) 부른다.
    /// </summary>
    internal void AdoptSharedLight(IEnumerable<Layer> arrived, ModelRenderSettings? shared)
    {
        foreach (var layer in arrived)
        {
            if (layer.Model is not { Render.LightMode: ModelLightMode.Global } m) continue;
            shared ??= m.Render;
            if (SameLight(m.Render, shared)) continue;
            var lit = m with { Render = WithLight(m.Render, shared) };
            PutModel(layer, lit, lit.RenderFrames(GetModelTransforms(layer), layer.PartSize));
        }
    }
}
