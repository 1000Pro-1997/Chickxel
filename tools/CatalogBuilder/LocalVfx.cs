using System.Text.Json.Nodes;
using Chickxel.Core.Assets;

namespace CatalogBuilder;

/// <summary>
/// 상점에 올리는 공식 기본 VFX(<c>--vfx &lt;폴더&gt;</c>, 효과는 <see cref="OfficialVfx"/> — 앱에 든 기본 VFX와 같은 바이트): VFX마다 패키지
/// (<c>chickxel.vfx.&lt;ID&gt;-&lt;버전&gt;.chickxel-asset</c>)와 서버의 공식 패키지 올리기(<c>chick up --catalog &lt;폴더&gt;</c>)가 읽는 목록 <c>index.json</c>을 쓴다.
/// 쓴 뒤 앱의 패키지 검사(엄격)로 다시 읽어 VFX 하나가 든 패키지인지 본다.
/// </summary>
internal static class LocalVfx
{
    public static int Write(string directory)
    {
        Directory.CreateDirectory(directory);
        int problems = 0;
        var listed = new JsonArray();
        foreach (var item in OfficialVfx.Items)
        {
            string packageId = OfficialVfx.PackageId(item);
            byte[] bytes;
            try { bytes = OfficialVfx.Build(item); }
            catch (InvalidDataException ex)
            {
                Console.Error.WriteLine(ex.Message);
                problems++;
                continue;
            }
            string packageFile = $"{packageId}-{OfficialVfx.Version}{AssetPackage.Extension}";
            string packagePath = Path.Combine(directory, packageFile);
            File.WriteAllBytes(packagePath, bytes);
            try
            {
                var read = AssetPackageValidator.Read(packagePath);
                if (read.Items is not [{ Data: Chickxel.Core.Vfx.VfxAsset back }] || back.Effect.Name != item.Name) throw new InvalidDataException("package VFX differs");
            }
            catch (Exception ex) when (ex is AssetPackageException or InvalidDataException)
            {
                Console.Error.WriteLine($"{packageId}: {ex.Message}");
                problems++;
                continue;
            }
            listed.Add(new JsonObject
            {
                ["id"] = packageId, ["version"] = OfficialVfx.Version, ["name"] = item.Name, ["summary"] = item.Description,
                ["tags"] = new JsonArray([.. item.Tags.Append("vfx").Append("official").Distinct().Take(8).Select(t => (JsonNode)JsonValue.Create(t)!)]),
                ["kinds"] = new JsonObject { [AssetKinds.Vfx] = 1 },
                ["package"] = new JsonObject { ["url"] = packageFile },
            });
            Console.WriteLine($"wrote: {packageFile} ({bytes.Length / 1024} KiB)");
        }
        File.WriteAllText(Path.Combine(directory, "index.json"), new JsonObject
        {
            ["schemaVersion"] = 1, ["page"] = 1, ["pageCount"] = 1, ["totalCount"] = listed.Count, ["next"] = null, ["packages"] = listed,
        }.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{OfficialVfx.Items.Count - problems} of {OfficialVfx.Items.Count} VFX written to {directory}.");
        return problems == 0 ? 0 : 1;
    }
}
