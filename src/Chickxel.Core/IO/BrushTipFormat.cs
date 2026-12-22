using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;

namespace Chickxel.Core.IO;

/// <summary>브러시 모양 에셋(<c>brush-tip</c>): 영구 ID, 이름, 모양 그림.</summary>
public sealed record BrushTipAsset(string Id, string Name, BrushTip Tip) : IAssetData;

/// <summary>
/// 브러시 모양 에셋 파일(<c>assets/brush-tips/*.json</c>): <c>{ "format": "chickxel-brush-tip", "version": 1, "tip": { "name": "…", "png": "&lt;base64 PNG&gt;" } }</c>.
/// PNG는 한 변 <see cref="BrushTip.MaxSide"/>px까지. 엄격하게 읽으면 모르는 키·틀린 이름·그림을 문제로 남긴다.
/// </summary>
public static class BrushTipFormat
{
    public const string FileFormat = "chickxel-brush-tip";
    public const int FileVersion = 1;

    public static ReadOnlyMemory<byte> Write(BrushTipAsset asset)
        => Encoding.UTF8.GetBytes(new JsonObject
        {
            ["format"] = FileFormat,
            ["version"] = FileVersion,
            ["tip"] = new JsonObject { ["name"] = asset.Name.Trim(), ["png"] = Convert.ToBase64String(asset.Tip.Png) },
        }.ToJsonString(BrushFormat.Indented));

    public static BrushTipAsset? Read(ReadOnlyMemory<byte> data, AssetReadContext context)
    {
        var span = data.Span;
        if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) span = span[3..];
        JsonNode? node;
        try { node = JsonNode.Parse(span, documentOptions: new JsonDocumentOptions { MaxDepth = context.Limits.MaxJsonDepth }); }
        catch (JsonException)
        {
            context.Add(AssetIssueCode.InvalidJson);
            return null;
        }
        if (node is not JsonObject o || AssetJson.String(o["format"]) != FileFormat)
        {
            context.Bad("format");
            return null;
        }
        if (!AssetJson.TryInt(o["version"], out int version) || version < 1)
        {
            context.Bad("version");
            return null;
        }
        if (version > FileVersion)
        {
            context.Add(AssetIssueCode.FutureSchema, version.ToString(CultureInfo.InvariantCulture));
            return null;
        }
        if (o["tip"] is not JsonObject tip)
        {
            context.Bad("tip");
            return null;
        }
        int before = context.Issues.Count;
        if (context.Strict)
        {
            foreach (var (key, _) in o)
                if (key is not ("format" or "version" or "tip")) context.Bad(key);
            foreach (var (key, _) in tip)
                if (key is not ("name" or "png")) context.Bad("tip." + key);
        }
        var name = (AssetJson.String(tip["name"]) ?? "").Trim();
        if (context.Strict && !AssetManifest.IsValidName(name)) context.Bad("tip.name");
        var image = tip["png"] is { } png ? BrushFormat.ReadTip(png) : null;
        if (image is null) context.Bad("tip.png");
        return context.Issues.Count > before || image is null ? null : new BrushTipAsset(context.AssetId, name, image);
    }

    /// <summary>에셋으로 저장·게시할 수 있는 모양인지(이름 1~100자). 틀리면 <see cref="InvalidDataException"/>.</summary>
    public static void Validate(BrushTipAsset asset)
    {
        var context = new AssetReadContext(asset.Name, strict: true);
        if (Read(Write(asset), context) is null)
            throw new InvalidDataException(string.Join("; ", context.Issues.Select(issue => issue.Message)));
    }
}
