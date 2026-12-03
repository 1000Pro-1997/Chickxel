using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.IO;

// 프로젝트 파일 안의 3D 오브젝트 레이어: 모델 models/L<레이어>.bin(ModelObjectCodec), 프레임마다 변형(프레임의 modelPoses).
// 셀은 다른 자리 있는 레이어처럼 PNG로 저장하므로 3D를 모르는 판도 그림은 그대로 연다.
public static partial class ProjectIO
{
    private static string ModelEntryName(int layerIndex) => string.Create(CultureInfo.InvariantCulture, $"models/L{layerIndex}.bin");

    /// <summary>3D 오브젝트 레이어의 모델을 ZIP에 쓴다.</summary>
    private static void WriteModels(ZipArchive zip, SpriteProject project)
    {
        for (int li = 0; li < project.Layers.Count; li++)
        {
            if (project.Layers[li].Model is not { } model) continue;
            // 안에서 이미 압축했으므로 다시 압축하지 않는다.
            var entry = zip.CreateEntry(ModelEntryName(li), CompressionLevel.NoCompression);
            using var s = entry.Open();
            s.Write(ModelObjectCodec.ToBytes(model));
        }
    }

    /// <summary>
    /// 3D 오브젝트 레이어의 모델을 읽는다(<see cref="FromDto"/> 뒤). 자리 있는 레이어만 받고, 읽지 못하면 그 레이어는 그림만 남은 자리 있는 레이어로 연다(알림).
    /// 모델이 없는 레이어의 프레임 변형은 버린다.
    /// </summary>
    private static void ReadModels(ZipArchive zip, IReadOnlyList<Layer> fileLayers, SpriteProject project, ICollection<string>? warnings)
    {
        for (int li = 0; li < fileLayers.Count; li++)
        {
            var layer = fileLayers[li];
            if (!layer.IsPart || zip.GetEntry(ModelEntryName(li)) is not { } entry) continue;
            try
            {
                using var s = entry.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                layer.Model = ModelObjectCodec.FromBytes(ms.ToArray());
            }
            catch (InvalidDataException ex)
            {
                warnings?.Add(DomainStrings.FormatModel3D_Unreadable(layer: layer.Name, error: ex.Message));
            }
        }
        foreach (var frame in project.Frames)
            foreach (var layer in frame.ModelPoses.Keys.Where(l => !l.IsModel).ToList())
                frame.ModelPoses.Remove(layer);
    }
}

/// <summary>3D 오브젝트 레이어 하나의 한 프레임 변형(프로젝트 파일은 레이어 번호, 편집 기록은 기록 번호).</summary>
internal sealed class ModelPoseDto
{
    public int Layer { get; set; }
    /// <summary>[이동 X, Y, Z, 회전 X, Y, Z(도), 크기 X, Y, Z](예전 파일은 크기 하나 — 세 축 같음).</summary>
    public float[] T { get; set; } = [];

    public static ModelPoseDto From(int layer, ModelTransform t)
        => new() { Layer = layer, T = [t.Position.X, t.Position.Y, t.Position.Z, t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Scale.X, t.Scale.Y, t.Scale.Z] };

    /// <summary>변형(값 개수가 틀리면 null).</summary>
    public ModelTransform? ToTransform()
        => T switch
        {
            [var px, var py, var pz, var rx, var ry, var rz, var sx, var sy, var sz]
                => new ModelTransform(new Vector3(px, py, pz), new Vector3(rx, ry, rz), new Vector3(sx, sy, sz)).Sanitized(),
            [var px, var py, var pz, var rx, var ry, var rz, var s]
                => new ModelTransform(new Vector3(px, py, pz), new Vector3(rx, ry, rz), new Vector3(s)).Sanitized(),
            _ => null,
        };
}
