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
        Edit(DomainStrings.Model3D_AddLayer, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            _layers.Insert(at, layer);
            for (int f = 0; f < _frames.Count; f++) _cels[new CelKey(layer, _frames[f], null)] = f == 0 ? image : image.Clone();
        });
        return layer;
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
    /// 프레임 하나의 변형을 바꾼다(실행취소 한 단계). 그 모습이 레이어 밖으로 나가면 레이어를 그만큼 넓히고(오브젝트는 제자리·제 픽셀 크기 —
    /// <see cref="ModelObject.Expand"/>) 모든 프레임을 새 크기로 다시 그린다 — 2D 그림처럼 밖으로 나가도 잘리지 않게. 레이어를 줄이지는 않는다.
    /// </summary>
    public void SetModelTransformFitted(Layer layer, int frameIndex, ModelTransform transform, string? label = null)
    {
        RequireModelLayer(layer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)frameIndex, (uint)_frames.Count, nameof(frameIndex));
        var model = layer.Model!;
        var size = layer.PartSize;
        var t = transform.Sanitized();
        var area = model.FitArea(t, size);
        if (area == new Rectangle(Point.Empty, size))
        {
            SetModelTransforms(layer, [(frameIndex, t, model.RenderFrame(t, size))], label);
            return;
        }
        var grown = model.Expand(size, area);
        var transforms = GetModelTransforms(layer);
        transforms[frameIndex] = t;
        var images = grown.RenderFrames(transforms, area.Size);
        _modelPreview = null;
        Edit(label ?? DomainStrings.Model3D_Transform, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            layer.Model = grown;
            layer.PartOffset = new Point(layer.PartOffset.X + area.X, layer.PartOffset.Y + area.Y);
            layer.PartSize = area.Size;
            var frame = _frames[frameIndex];
            if (t == ModelTransform.Identity) frame.ModelPoses.Remove(layer);
            else frame.ModelPoses[layer] = t;
            for (int f = 0; f < _frames.Count; f++) _cels[new CelKey(layer, _frames[f], ActiveKey(layer))] = images[f];
        });
    }

    /// <summary>
    /// 모델·그리기 설정·크기를 바꾸고 모든 프레임을 다시 그린 그림 <paramref name="images"/>(프레임 차례, 크기 = <paramref name="size"/>, null이면 여기서 그림)로 바꾼다
    /// (실행취소 한 단계). 크기가 바뀌면 레이어 가운데가 제자리에 남는다. 프레임 변형은 그대로.
    /// </summary>
    public void SetModelObject(Layer layer, ModelObject model, Size size, IReadOnlyList<PixelImage>? images = null, string? label = null)
    {
        RequireModelLayer(layer);
        ArgumentNullException.ThrowIfNull(model);
        ValidatePartSize(size.Width, size.Height);
        images ??= model.RenderFrames(GetModelTransforms(layer), size);
        if (images.Count != _frames.Count) throw new ArgumentException(null, nameof(images));
        foreach (var image in images) RequireSize(image, size);
        _modelPreview = null;
        Edit(label ?? DomainStrings.Model3D_ChangeModel, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            if (layer.PartSize != size)
            {
                var old = layer.PartSize;
                layer.PartOffset = new Point(layer.PartOffset.X + (old.Width - size.Width) / 2, layer.PartOffset.Y + (old.Height - size.Height) / 2);
                layer.PartSize = size;
            }
            layer.Model = model;
            for (int f = 0; f < _frames.Count; f++) _cels[new CelKey(layer, _frames[f], ActiveKey(layer))] = images[f];
        });
    }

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
}
