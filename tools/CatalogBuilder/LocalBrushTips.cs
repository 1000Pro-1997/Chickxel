using Chickxel.Core.IO;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;

namespace CatalogBuilder;

/// <summary>
/// 상점에 올리는 공식 브러시 모양(<c>--brush-tips &lt;폴더&gt;</c>, 모양은 <see cref="OfficialBrushTips"/> — 앱에 든 기본 모양과 같은 바이트): 모양마다 패키지
/// (<c>chickxel.brush-tips.&lt;ID&gt;-&lt;버전&gt;.chickxel-asset</c>)와 서버의 공식 패키지 올리기(<c>chick up --catalog &lt;폴더&gt;</c>)가 읽는 목록 <c>index.json</c>을 쓴다.
/// 쓴 뒤 앱의 패키지 검사(엄격)로 다시 읽어 같은 모양인지 본다.
/// </summary>
internal static class LocalBrushTips
{
    public static int Write(string directory)
    {
        Directory.CreateDirectory(directory);
        int problems = 0;
        var listed = new JsonArray();
        foreach (var item in OfficialBrushTips.Items)
        {
            string packageId = OfficialBrushTips.PackageId(item);
            var tip = BrushTip.FromImage(item.Draw())!;
            byte[] bytes;
            try { bytes = OfficialBrushTips.Build(item); }
            catch (InvalidDataException ex)
            {
                Console.Error.WriteLine(ex.Message);
                problems++;
                continue;
            }
            string packageFile = $"{packageId}-{OfficialBrushTips.Version}{AssetPackage.Extension}";
            string packagePath = Path.Combine(directory, packageFile);
            File.WriteAllBytes(packagePath, bytes);
            try
            {
                var read = AssetPackageValidator.Read(packagePath);
                if (read.Items is not [{ Data: BrushTipAsset back }] || !back.Tip.Equals(tip)) throw new InvalidDataException("package tip differs");
            }
            catch (Exception ex) when (ex is AssetPackageException or InvalidDataException)
            {
                Console.Error.WriteLine($"{packageId}: {ex.Message}");
                problems++;
                continue;
            }
            listed.Add(new JsonObject
            {
                ["id"] = packageId, ["version"] = OfficialBrushTips.Version, ["name"] = item.Name, ["summary"] = item.Description,
                ["tags"] = new JsonArray([.. item.Tags.Append("brush-tip").Append("official").Take(8).Select(t => (JsonNode)JsonValue.Create(t)!)]),
                ["kinds"] = new JsonObject { [AssetKinds.BrushTip] = 1 },
                ["package"] = new JsonObject { ["url"] = packageFile },
            });
            Console.WriteLine($"wrote: {packageFile} ({tip.Image.Width}x{tip.Image.Height})");
        }
        File.WriteAllText(Path.Combine(directory, "index.json"), new JsonObject
        {
            ["schemaVersion"] = 1, ["page"] = 1, ["pageCount"] = 1, ["totalCount"] = listed.Count, ["next"] = null, ["packages"] = listed,
        }.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{OfficialBrushTips.Items.Count - problems} of {OfficialBrushTips.Items.Count} brush shape(s) written to {directory}.");
        return problems == 0 ? 0 : 1;
    }
}
