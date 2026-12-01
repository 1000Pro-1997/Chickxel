using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Chickxel.Core.IO;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 장면(<see cref="ModelScene"/>)을 GLB(glTF 2.0 바이너리 한 파일)로 쓴다: 노드(이동·회전·크기 또는 행렬)·메시(위치·법선·꼭짓점 색·UV·삼각형)·
/// 재질(바탕 색·바탕 색 텍스처 PNG — 텍스처는 칸이 번지지 않게 최근접으로 거르고, 반복하지 않는 재질은 가장자리에 붙임·알파 방식·스스로 내는 빛·빛 없음).
/// 뼈대와 애니메이션은 쓰지 않는다(픽셀로 3D 만들기 모델에는 없음). 꼭짓점 색은 장면과 같은 선형광 그대로(glTF COLOR_0 규칙).
/// </summary>
public static class GltfWriter
{
    public const string Extension = ".glb";

    private const uint GlbMagic = 0x46546C67, ChunkJson = 0x4E4F534A, ChunkBin = 0x004E4942;
    private const int ArrayBuffer = 34962, ElementArrayBuffer = 34963;
    private const int Float = 5126, UnsignedInt = 5125;
    private const int Nearest = 9728, ClampToEdge = 33071, Repeat = 10497;

    public static void Write(ModelScene scene, string path)
    {
        using var file = File.Create(path);
        Write(scene, file);
    }

    public static void Write(ModelScene scene, Stream stream)
    {
        var bin = new MemoryStream();
        var views = new List<(int Offset, int Length, int? Target)>();
        var accessors = new List<Action<Utf8JsonWriter>>();

        int View(ReadOnlySpan<byte> bytes, int? target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            int offset = (int)bin.Length;
            bin.Write(bytes);
            views.Add((offset, bytes.Length, target));
            return views.Count - 1;
        }

        int Accessor(int view, int count, string type, int componentType, Vector3? min = null, Vector3? max = null)
        {
            accessors.Add(w =>
            {
                w.WriteStartObject();
                w.WriteNumber("bufferView", view);
                w.WriteNumber("componentType", componentType);
                w.WriteNumber("count", count);
                w.WriteString("type", type);
                if (min is { } lo && max is { } hi)
                {
                    WriteVector(w, "min", lo.X, lo.Y, lo.Z);
                    WriteVector(w, "max", hi.X, hi.Y, hi.Z);
                }
                w.WriteEndObject();
            });
            return accessors.Count - 1;
        }

        // 메시: 묶음마다 꼭짓점 자료와 삼각형을 따로 담는다.
        var meshPrimitives = new List<List<(Dictionary<string, int> Attributes, int Indices, int Material)>>();
        foreach (var mesh in scene.Meshes)
        {
            var list = new List<(Dictionary<string, int>, int, int)>();
            foreach (var p in mesh.Primitives)
            {
                if (p.Positions.Length == 0 || p.Indices.Length == 0) continue;
                var attributes = new Dictionary<string, int>();
                var lo = new Vector3(float.MaxValue);
                var hi = new Vector3(float.MinValue);
                foreach (var v in p.Positions)
                {
                    lo = Vector3.Min(lo, v);
                    hi = Vector3.Max(hi, v);
                }
                attributes["POSITION"] = Accessor(View(MemoryMarshal.AsBytes(p.Positions.AsSpan()), ArrayBuffer), p.Positions.Length, "VEC3", Float, lo, hi);
                if (p.Normals is { } normals && normals.Length == p.Positions.Length)
                    attributes["NORMAL"] = Accessor(View(MemoryMarshal.AsBytes(normals.AsSpan()), ArrayBuffer), normals.Length, "VEC3", Float);
                if (p.Colors is { } colors && colors.Length == p.Positions.Length)
                    attributes["COLOR_0"] = Accessor(View(MemoryMarshal.AsBytes(colors.AsSpan()), ArrayBuffer), colors.Length, "VEC4", Float);
                if (p.Uvs is { } uvs && uvs.Length == p.Positions.Length)
                    attributes["TEXCOORD_0"] = Accessor(View(MemoryMarshal.AsBytes(uvs.AsSpan()), ArrayBuffer), uvs.Length, "VEC2", Float);
                int indices = Accessor(View(MemoryMarshal.AsBytes(p.Indices.AsSpan()), ElementArrayBuffer), p.Indices.Length, "SCALAR", UnsignedInt);
                list.Add((attributes, indices, p.Material));
            }
            meshPrimitives.Add(list);
        }

        // 재질의 텍스처는 PNG로 버퍼에 넣는다(재질마다 그림·거르개 하나).
        var materialTexture = new int?[scene.Materials.Count];
        var images = new List<int>();
        var textureSamplers = new List<int>();
        for (int i = 0; i < scene.Materials.Count; i++)
        {
            if (scene.Materials[i].Texture is not { } texture) continue;
            using var png = new MemoryStream();
            PngIO.Save(texture, png);
            images.Add(View(png.ToArray(), null));
            textureSamplers.Add(scene.Materials[i].Repeat ? 0 : 1);
            materialTexture[i] = images.Count - 1;
        }
        bool unlit = scene.Materials.Any(m => m.Unlit);
        bool defaultMaterial = meshPrimitives.Any(l => l.Any(p => p.Material < 0 || p.Material >= scene.Materials.Count));
        int defaultIndex = scene.Materials.Count;

        var json = new MemoryStream();
        using (var w = new Utf8JsonWriter(json))
        {
            w.WriteStartObject();
            w.WriteStartObject("asset");
            w.WriteString("version", "2.0");
            w.WriteString("generator", "Chickxel");
            w.WriteEndObject();
            if (unlit)
            {
                w.WriteStartArray("extensionsUsed");
                w.WriteStringValue("KHR_materials_unlit");
                w.WriteEndArray();
            }
            w.WriteNumber("scene", 0);
            w.WriteStartArray("scenes");
            w.WriteStartObject();
            if (scene.Name.Length > 0) w.WriteString("name", scene.Name);
            w.WriteStartArray("nodes");
            foreach (var r in scene.Roots) w.WriteNumberValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
            w.WriteEndArray();

            w.WriteStartArray("nodes");
            foreach (var n in scene.Nodes) WriteNode(w, n);
            w.WriteEndArray();

            w.WriteStartArray("meshes");
            for (int m = 0; m < scene.Meshes.Count; m++)
            {
                w.WriteStartObject();
                if (scene.Meshes[m].Name.Length > 0) w.WriteString("name", scene.Meshes[m].Name);
                w.WriteStartArray("primitives");
                foreach (var (attributes, indices, material) in meshPrimitives[m])
                {
                    w.WriteStartObject();
                    w.WriteStartObject("attributes");
                    foreach (var (name, accessor) in attributes) w.WriteNumber(name, accessor);
                    w.WriteEndObject();
                    w.WriteNumber("indices", indices);
                    w.WriteNumber("material", material >= 0 && material < scene.Materials.Count ? material : defaultIndex);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("materials");
            for (int i = 0; i < scene.Materials.Count; i++) WriteMaterial(w, scene.Materials[i], materialTexture[i]);
            if (defaultMaterial) WriteMaterial(w, ModelMaterial.Default, null);
            w.WriteEndArray();

            if (images.Count > 0)
            {
                w.WriteStartArray("samplers");
                foreach (int wrap in new[] { Repeat, ClampToEdge })
                {
                    w.WriteStartObject();
                    w.WriteNumber("magFilter", Nearest);
                    w.WriteNumber("minFilter", Nearest);
                    w.WriteNumber("wrapS", wrap);
                    w.WriteNumber("wrapT", wrap);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteStartArray("images");
                foreach (int view in images)
                {
                    w.WriteStartObject();
                    w.WriteNumber("bufferView", view);
                    w.WriteString("mimeType", "image/png");
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteStartArray("textures");
                for (int i = 0; i < images.Count; i++)
                {
                    w.WriteStartObject();
                    w.WriteNumber("source", i);
                    w.WriteNumber("sampler", textureSamplers[i]);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }

            w.WriteStartArray("accessors");
            foreach (var a in accessors) a(w);
            w.WriteEndArray();

            w.WriteStartArray("bufferViews");
            foreach (var (offset, length, target) in views)
            {
                w.WriteStartObject();
                w.WriteNumber("buffer", 0);
                w.WriteNumber("byteOffset", offset);
                w.WriteNumber("byteLength", length);
                if (target is { } t) w.WriteNumber("target", t);
                w.WriteEndObject();
            }
            w.WriteEndArray();

            while (bin.Length % 4 != 0) bin.WriteByte(0);
            w.WriteStartArray("buffers");
            w.WriteStartObject();
            w.WriteNumber("byteLength", bin.Length);
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteEndObject();
        }
        // JSON 조각은 빈칸으로 4바이트에 맞춘다(GLB 규칙).
        while (json.Length % 4 != 0) json.WriteByte((byte)' ');

        var word = new byte[4];
        void U32(uint v)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(word, v);
            stream.Write(word);
        }
        U32(GlbMagic);
        U32(2);
        U32((uint)(12 + 8 + json.Length + 8 + bin.Length));
        U32((uint)json.Length);
        U32(ChunkJson);
        json.Position = 0;
        json.CopyTo(stream);
        U32((uint)bin.Length);
        U32(ChunkBin);
        bin.Position = 0;
        bin.CopyTo(stream);
    }

    private static void WriteNode(Utf8JsonWriter w, ModelNode n)
    {
        w.WriteStartObject();
        if (n.Name.Length > 0) w.WriteString("name", n.Name);
        if (n.Mesh >= 0) w.WriteNumber("mesh", n.Mesh);
        if (n.Children.Count > 0)
        {
            w.WriteStartArray("children");
            foreach (var c in n.Children) w.WriteNumberValue(c);
            w.WriteEndArray();
        }
        if (n.Matrix is { } m)
        {
            // 행 벡터 규칙 행렬을 행마다 이어 쓰면 glTF의 열 우선 배열이 된다(읽을 때의 반대).
            w.WriteStartArray("matrix");
            foreach (var v in new[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44 })
                w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        else
        {
            if (n.Translation != Vector3.Zero) WriteVector(w, "translation", n.Translation.X, n.Translation.Y, n.Translation.Z);
            if (n.Rotation != Quaternion.Identity)
            {
                w.WriteStartArray("rotation");
                w.WriteNumberValue(n.Rotation.X);
                w.WriteNumberValue(n.Rotation.Y);
                w.WriteNumberValue(n.Rotation.Z);
                w.WriteNumberValue(n.Rotation.W);
                w.WriteEndArray();
            }
            if (n.Scale != Vector3.One) WriteVector(w, "scale", n.Scale.X, n.Scale.Y, n.Scale.Z);
        }
        w.WriteEndObject();
    }

    private static void WriteMaterial(Utf8JsonWriter w, ModelMaterial m, int? texture)
    {
        w.WriteStartObject();
        if (m.Name.Length > 0) w.WriteString("name", m.Name);
        w.WriteStartObject("pbrMetallicRoughness");
        w.WriteStartArray("baseColorFactor");
        w.WriteNumberValue(m.BaseColor.X);
        w.WriteNumberValue(m.BaseColor.Y);
        w.WriteNumberValue(m.BaseColor.Z);
        w.WriteNumberValue(m.BaseColor.W);
        w.WriteEndArray();
        if (texture is { } t)
        {
            w.WriteStartObject("baseColorTexture");
            w.WriteNumber("index", t);
            w.WriteEndObject();
        }
        w.WriteNumber("metallicFactor", 0);
        w.WriteNumber("roughnessFactor", m.Roughness);
        w.WriteEndObject();
        if (m.Emissive != Vector3.Zero) WriteVector(w, "emissiveFactor", m.Emissive.X, m.Emissive.Y, m.Emissive.Z);
        if (m.AlphaMode != ModelAlphaMode.Opaque) w.WriteString("alphaMode", m.AlphaMode == ModelAlphaMode.Mask ? "MASK" : "BLEND");
        if (m.AlphaMode == ModelAlphaMode.Mask) w.WriteNumber("alphaCutoff", m.AlphaCutoff);
        if (m.Unlit)
        {
            w.WriteStartObject("extensions");
            w.WriteStartObject("KHR_materials_unlit");
            w.WriteEndObject();
            w.WriteEndObject();
        }
        w.WriteEndObject();
    }

    private static void WriteVector(Utf8JsonWriter w, string name, float x, float y, float z)
    {
        w.WriteStartArray(name);
        w.WriteNumberValue(x);
        w.WriteNumberValue(y);
        w.WriteNumberValue(z);
        w.WriteEndArray();
    }
}
