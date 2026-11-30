using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 픽셀로 3D 만들기 파일(.chickxel-3d): JSON 하나에 정면·깊이·자동 모양과 그린 면 캔버스(쪽·겹 차례·지나는 줄·그림)를 담는다.
/// 그림은 픽셀마다 ARGB 4바이트(리틀 엔디언)를 deflate로 줄여 base64로 적는다.
/// </summary>
public static class PixelModelFile
{
    public const string Extension = ".chickxel-3d";
    private const string Format = "chickxel-pixel-3d";
    private const int Version = 1;

    public static void Save(PixelModel model, string path)
    {
        ArgumentNullException.ThrowIfNull(model);
        var faces = new JsonArray();
        foreach (var f in model.SavedFaces)
            faces.Add(new JsonObject
            {
                ["side"] = f.Side.ToString().ToLowerInvariant(),
                ["layer"] = f.Layer,
                ["lines"] = new JsonArray([.. Enumerable.Range(0, f.Covers.Length).Where(i => f.Covers[i]).Select(i => (JsonNode)i)]),
                ["canvas"] = Encode(f.Canvas),
                ["guides"] = Guides(f.Guides),
                ["reach"] = f.Reach,
            });
        var root = new JsonObject
        {
            ["format"] = Format,
            ["version"] = Version,
            ["width"] = model.Width,
            ["height"] = model.Height,
            ["depth"] = model.Depth,
            ["shape"] = model.Shape.ToString().ToLowerInvariant(),
            ["frontGuides"] = Guides(model.FrontGuides),
            ["autoDepth"] = model.AutoDepth,
            ["frontReach"] = model.FrontReach,
            ["front"] = Encode(model.Front),
            ["faces"] = faces,
        };
        AtomicFile.WriteText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <exception cref="InvalidDataException">형식이 다르거나 더 새 판이거나 값이 맞지 않음.</exception>
    public static PixelModel Load(string path)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(path));
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
        try
        {
            if (root?["format"]?.GetValue<string>() != Format) throw new InvalidDataException(Format);
            if (root["version"]!.GetValue<int>() > Version) throw new InvalidDataException($"{Format} v{root["version"]}");
            int w = root["width"]!.GetValue<int>(), h = root["height"]!.GetValue<int>(), d = root["depth"]!.GetValue<int>();
            if (w < 1 || h < 1 || d < 1 || w > PixelModel.MaxSize || h > PixelModel.MaxSize || d > PixelModel.MaxSize) throw new InvalidDataException("size");
            var model = new PixelModel(Decode(root["front"]!.GetValue<string>(), w, h), d);
            if (Enum.TryParse<PixelModelShape>(root["shape"]?.GetValue<string>(), true, out var shape)) model.Shape = shape;
            model.RestoreFrontGuides(ReadGuides(root["frontGuides"]));
            model.AutoDepth = Math.Clamp(root["autoDepth"]?.GetValue<int>() ?? 0, 0, PixelModel.MaxSize);
            model.FrontReach = root["frontReach"]?.GetValue<int>();
            var saved = new List<(PixelModelSide, int, bool[], PixelImage, List<PixelModelGuide>, int?)>();
            foreach (var node in root["faces"]?.AsArray() ?? [])
            {
                if (node is null || !Enum.TryParse<PixelModelSide>(node["side"]?.GetValue<string>(), true, out var side)) continue;
                bool vertical = side is PixelModelSide.Top or PixelModelSide.Bottom;
                var covers = new bool[vertical ? w : h];
                foreach (var line in node["lines"]?.AsArray() ?? [])
                    if (line?.GetValue<int>() is int l && (uint)l < (uint)covers.Length) covers[l] = true;
                var (cw, ch) = side switch
                {
                    PixelModelSide.Top or PixelModelSide.Bottom => (w, d),
                    PixelModelSide.Back or PixelModelSide.Front => (w, h),
                    _ => (d, h),
                };
                var canvas = Decode(node["canvas"]!.GetValue<string>(), cw, ch);
                saved.Add((side, node["layer"]?.GetValue<int>() ?? 0, covers, canvas, ReadGuides(node["guides"]), node["reach"]?.GetValue<int>()));
            }
            model.Restore(saved);
            return model;
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or NullReferenceException or ArgumentException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    /// <summary>곧은 선들: 양 끝 칸 가운데(x, y), 두께, 남은 칸(x, y를 번갈아).</summary>
    private static JsonArray? Guides(List<PixelModelGuide> guides)
    {
        if (guides.Count == 0) return null;
        static JsonNode R(float v) => Math.Round(v, 4);
        var list = new JsonArray();
        foreach (var g in guides)
            list.Add(new JsonObject
            {
                ["a"] = new JsonArray(R(g.A.X), R(g.A.Y)),
                ["b"] = new JsonArray(R(g.B.X), R(g.B.Y)),
                ["width"] = g.Width,
                ["cells"] = new JsonArray([.. g.Cells.SelectMany(c => new[] { (JsonNode)c.X, c.Y })]),
            });
        return list;
    }

    private static List<PixelModelGuide> ReadGuides(JsonNode? node)
    {
        var list = new List<PixelModelGuide>();
        foreach (var g in node?.AsArray() ?? [])
        {
            if (g?["a"] is not JsonArray a || g["b"] is not JsonArray b || a.Count < 2 || b.Count < 2) continue;
            var c = (g["cells"]?.AsArray() ?? []).Select(n => n!.GetValue<int>()).ToArray();
            var cells = new (int, int)[c.Length / 2];
            for (int i = 0; i < cells.Length; i++) cells[i] = (c[2 * i], c[2 * i + 1]);
            list.Add(new PixelModelGuide(new(a[0]!.GetValue<float>(), a[1]!.GetValue<float>()), new(b[0]!.GetValue<float>(), b[1]!.GetValue<float>()),
                g["width"]?.GetValue<float>() ?? 1, cells));
        }
        return list;
    }

    private static string Encode(PixelImage image)
    {
        var raw = new byte[image.Pixels.Length * 4];
        for (int i = 0; i < image.Pixels.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(i * 4), image.Pixels[i].Argb);
        using var ms = new MemoryStream();
        using (var z = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);
        return Convert.ToBase64String(ms.ToArray());
    }

    private static PixelImage Decode(string data, int width, int height)
    {
        using var src = new DeflateStream(new MemoryStream(Convert.FromBase64String(data)), CompressionMode.Decompress);
        using var ms = new MemoryStream();
        src.CopyTo(ms);
        var raw = ms.ToArray();
        if (raw.Length != width * height * 4) throw new InvalidDataException("pixels");
        var px = new Color32[width * height];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(i * 4)));
        return new PixelImage(width, height, px);
    }
}
