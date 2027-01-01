using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scripting;

namespace CatalogBuilder;

/// <summary>
/// 상점에 올리는 공식 스크립트 효과 중 앱에 넣지 않는 것(<c>--effects &lt;폴더&gt; [ID …]</c>): <c>tools/CatalogBuilder/Effects/&lt;ID&gt;.js</c> 원문마다
/// 패키지(<c>chickxel.effects.&lt;ID&gt;-&lt;버전&gt;.chickxel-asset</c> — 선언의 영어 이름·설명, 선언의 다른 언어 번역)와 서버의 공식 패키지 올리기
/// (<c>chick up --catalog &lt;폴더&gt;</c>)가 읽는 목록 <c>index.json</c>을 쓴다. ID를 주면 그 효과만.
/// 쓰기 전에 효과 만들기의 검증과 같은 검사를 한다: 원문 검사(설치와 같음), 이름·설명·태그, 앱의 모든 화면 언어 번역, 빠른 경로, 견본 병아리 20마리 × 미리보기 칸
/// 실행 오류, 설정을 하나씩 바꾼 값(고르기의 다른 항목, 켜고 끔의 반대, 숫자의 최솟값·최댓값)으로 병아리 둘에 돌린 실행 오류, 그라데이션 안내, 옮긴 거리 알림. 검토용으로 칸 띠 그림(<c>&lt;폴더&gt;/sheets/&lt;ID&gt;.png</c> — 줄마다 병아리, 첫 칸은 효과 없는 원본)과
/// 걸린 시간(병아리 칸의 가운데값·95% 값, 병아리를 세 배로 키운 그림의 한 칸)을 남긴다. 쓴 패키지는 앱의 패키지 검사(엄격)로 다시 읽어 같은 원문인지 본다.
/// </summary>
internal static class LocalEffects
{
    /// <summary>원문을 고치면 그 효과의 버전을 올린다(서버는 같은 버전을 다시 받지 않음). 없으면 1.0.0.</summary>
    private static readonly Dictionary<string, string> Versions = new(StringComparer.Ordinal);

    /// <summary>이 효과들이 부르는 스크립트 API가 모두 든 배포(예전 앱은 숫자 배열 리터럴을 Jint로 돌려 결과는 같음).</summary>
    private const string MinAppVersion = "1.14.178";

    private const int SheetScale = 4;

    public static int Write(string directory, IReadOnlyList<string> only)
    {
        string folder = Path.Combine(Program.RepoRoot(), "tools", "CatalogBuilder", "Effects");
        var files = Directory.GetFiles(folder, "*.js").OrderBy(path => path, StringComparer.Ordinal).ToList();
        var unknown = only.Where(id => !files.Any(path => Path.GetFileNameWithoutExtension(path) == id)).ToList();
        if (unknown.Count > 0)
        {
            Console.Error.WriteLine("no such effect: " + string.Join(", ", unknown));
            return 2;
        }
        if (only.Count > 0) files = files.Where(path => only.Contains(Path.GetFileNameWithoutExtension(path))).ToList();
        Directory.CreateDirectory(directory);
        Directory.CreateDirectory(Path.Combine(directory, "sheets"));
        var chicks = PreviewChicks.Ids.Select(PreviewChicks.Load).ToList();
        int failed = 0;
        var listed = new JsonArray();
        foreach (var path in files)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var problems = new List<string>();
            var notes = new List<string>();
            var entry = Build(id, File.ReadAllText(path), directory, chicks, problems, notes);
            foreach (var note in notes) Console.WriteLine($"  {id}: {note}");
            if (problems.Count > 0)
            {
                foreach (var problem in problems) Console.Error.WriteLine($"{id}: {problem}");
                failed++;
                continue;
            }
            listed.Add(entry);
        }
        File.WriteAllText(Path.Combine(directory, "index.json"), new JsonObject
        {
            ["schemaVersion"] = 1, ["page"] = 1, ["pageCount"] = 1, ["totalCount"] = listed.Count, ["next"] = null, ["packages"] = listed,
        }.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{files.Count - failed} of {files.Count} effect(s) written to {directory} (index.json lists them for upload, sheets/ for review).");
        return failed == 0 ? 0 : 1;
    }

    // 효과 하나: 검사하고 패키지·검토 그림을 쓴 뒤 목록 항목(문제가 있으면 problems에 적고 null)
    private static JsonObject? Build(string id, string source, string directory, IReadOnlyList<PixelImage> chicks, List<string> problems, List<string> notes)
    {
        string packageId = OfficialEffectPackages.PackageId(id);
        if (!AssetManifest.IsValidId(packageId) || OfficialEffects.Ids.Contains(id, StringComparer.Ordinal))
        {
            problems.Add("id is not a free official effect id");
            return null;
        }
        var issues = new List<AssetIssue>();
        if (ScriptAssetFormat.Check(source, "source", new AssetReadContext(AssetKinds.EffectScript, strict: true, AssetPackageLimits.Default, issues)) is null)
        {
            var parsed = ScriptEffectProgram.Parse(source, ScriptAssetFormat.CheckLimits);
            problems.AddRange(parsed.Errors.Select(e => $"{e.Line}:{e.Column} {e.Message}"));
            problems.AddRange(issues.Select(issue => issue.Message));
            if (problems.Count == 0) problems.Add("source rejected");
            return null;
        }
        var program = ScriptEffectProgram.Parse(source).Program!;
        if (!AssetManifest.IsValidName(program.Name)) problems.Add("name");
        if (program.Language != "ko") problems.Add("language must be \"ko\" (Korean declaration, translations for the others)");
        if (string.IsNullOrWhiteSpace(program.Description)) problems.Add("description missing");
        if (program.Tags.Count is < 3 or > 6) problems.Add($"{program.Tags.Count} tags (3-6)");
        problems.AddRange(ScriptTranslationCheck.Missing(program).Select(line => "translation " + line));
        var path = program.ExecutionPath;
        if (!path.Compiled) problems.Add($"runs on Jint: {path.Line}:{path.Column} {path.Reason}");
        if (problems.Count > 0) return null;

        // 효과 만들기의 검증: 견본 병아리마다 미리보기 칸을 기본 설정으로 직접 돌린다
        var end = AssetPreview.EndChick(program.PreviewEndChick);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var times = new List<double>();
        // 처음 한 번은 컴파일하는 시간이 들어가므로 재지 않는다
        var (warm, warmContext) = AssetPreview.ScriptFrame(chicks[0], end, program.PreviewMotion, 0, program.PreviewFrames, program.PreviewPlacement);
        try { program.Render(warm.Clone(), new Rectangle(0, 0, warm.Width, warm.Height), warmContext); }
        catch (ScriptEffectException) { }
        for (int c = 0; c < chicks.Count; c++)
            for (int step = 0; step < program.PreviewFrames; step++)
            {
                var (sample, context) = AssetPreview.ScriptFrame(chicks[c], end, program.PreviewMotion, step, program.PreviewFrames, program.PreviewPlacement);
                var image = sample.Clone();
                var watch = Stopwatch.StartNew();
                try
                {
                    program.Render(image, new Rectangle(0, 0, image.Width, image.Height), context);
                    times.Add(watch.Elapsed.TotalMilliseconds);
                }
                catch (ScriptEffectException ex)
                {
                    if (seen.Add(ex.Error.Message)) problems.Add($"chick {c + 1} frame {step + 1}: {ex.Error.Line}:{ex.Error.Column} {ex.Error.Message}");
                }
            }
        if (problems.Count > 0) return null;
        string hash = ScriptLibrary.Add(program.Source);
        // 설정 바꿔 보기: 고르기 값마다, 켜고 끔은 반대로, 숫자는 최솟값·최댓값으로 하나씩 바꿔 기본 병아리·기사의 칸마다 돌린다(실행 오류와 여백)
        int widest = 0;
        foreach (var (label, values) in Variants(program))
        {
            var pad = LayerEffects.Padding([program.CreateEffect(values) with { ScriptHash = hash }], chicks[0].Width, chicks[0].Height);
            widest = Math.Max(widest, Math.Max(Math.Max(pad.Left, pad.Right), Math.Max(pad.Top, pad.Bottom)));
            foreach (var chick in new[] { chicks[0], chicks[10] })
                for (int step = 0; step < program.PreviewFrames; step++)
                {
                    var (sample, context) = AssetPreview.ScriptFrame(chick, end, program.PreviewMotion, step, program.PreviewFrames, program.PreviewPlacement);
                    try
                    {
                        program.Render(sample.Clone(), new Rectangle(0, 0, sample.Width, sample.Height), context, values);
                    }
                    catch (ScriptEffectException ex)
                    {
                        if (seen.Add(label + ex.Error.Message)) problems.Add($"{label}, frame {step + 1}: {ex.Error.Line}:{ex.Error.Column} {ex.Error.Message}");
                    }
                }
        }
        if (problems.Count > 0) return null;
        foreach (var hint in ScriptGradientCheck.Render(program, chicks, end)) notes.Add("gradient: " + hint.Message);
        IReadOnlyList<LayerEffect> template = [program.CreateEffect() with { ScriptHash = hash }];
        if (MovesWithoutReporting(program, hash, template, chicks[0], end)) problems.Add("moves the image without ctx.movePivot");
        notes.Add(string.Create(CultureInfo.InvariantCulture,
            $"fast path; chick frames median {Percentile(times, 0.5):0.00} ms, 95% {Percentile(times, 0.95):0.00} ms; 3x chick frame {BigFrameMs(program, template, chicks[0]):0.0} ms; widest padding with one setting changed {widest} px"));

        string version = Versions.GetValueOrDefault(id, OfficialEffectPackages.FirstVersion);
        var asset = ScriptAsset.From(OfficialEffectPackages.AssetId(id), program);
        var preview = AssetPreview.Package(asset);
        if (preview is null || AssetPublishCheck.IsBlankPng(preview.Png)) problems.Add("blank preview");
        var forced = asset.Tags.Except(program.Tags).ToList();
        var tags = program.Tags.Concat(forced).Append("official").Append("effect").Distinct(StringComparer.Ordinal).Take(RemoteCatalogFormat.MaxTags).ToList();
        if (forced.Any(tag => !tags.Contains(tag)) || !AssetPublishCheck.IsValidTags(tags)) problems.Add("tags: " + string.Join(", ", tags));
        if (problems.Count > 0) return null;

        var builder = new AssetPackageBuilder(new AssetManifest
        {
            Id = packageId, Version = version, Name = OfficialEffectPackages.NameOf(program), Description = OfficialEffectPackages.DescriptionOf(program),
            Translations = OfficialEffectPackages.TranslationsOf(program), Author = OfficialEffectPackages.Author, License = OfficialEffectPackages.License,
            MinAppVersion = MinAppVersion,
        });
        builder.Add(AssetKinds.EffectScript, asset, preview, segment: id);
        builder.AddDocument("LICENSE.txt", OfficialEffectPackages.LicenseText);
        builder.AddDocument("README.md", $"# {OfficialEffectPackages.NameOf(program)}\n\n{OfficialEffectPackages.DescriptionOf(program)} Official Chickxel effect.\n");
        string packageFile = $"{packageId}-{version}{AssetPackage.Extension}";
        string packagePath = Path.Combine(directory, packageFile);
        using (var output = File.Create(packagePath)) builder.Write(output);
        try
        {
            var read = AssetPackageValidator.Read(packagePath);
            if (read.Items is not [{ Data: ScriptAsset back }] || back.Hash != asset.Hash || read.Manifest.Translations.Count < ScriptTranslationCheck.AppLanguages.Count - 1)
                problems.Add("package differs from the source");
        }
        catch (AssetPackageException ex)
        {
            problems.Add("package rejected: " + string.Join("; ", ex.Issues.Select(issue => issue.Message)));
        }
        if (problems.Count > 0) return null;
        PngIO.Save(Sheet(program, template, end), Path.Combine(directory, "sheets", id + ".png"));
        return new JsonObject
        {
            ["id"] = packageId, ["version"] = version, ["name"] = OfficialEffectPackages.NameOf(program), ["summary"] = OfficialEffectPackages.SummaryOf(program),
            ["tags"] = new JsonArray([.. tags.Select(tag => (JsonNode)JsonValue.Create(tag)!)]),
            ["kinds"] = new JsonObject { [AssetKinds.EffectScript] = 1 },
            ["package"] = new JsonObject { ["url"] = packageFile },
        };
    }

    private static double Percentile(List<double> values, double q)
    {
        if (values.Count == 0) return 0;
        var sorted = values.Order().ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
    }

    // 설정 하나만 바꾼 값들(이름 = "키=값"): 고르기의 다른 항목, 켜고 끔의 반대, 정수·실수의 최솟값·최댓값
    private static IEnumerable<(string Label, Dictionary<string, object> Values)> Variants(ScriptEffectProgram program)
    {
        foreach (var setting in program.Settings)
        {
            IEnumerable<object> values = setting.Type switch
            {
                ScriptSettingType.Choice => setting.Choices.Select(choice => (object)choice.Value),
                ScriptSettingType.Bool => [!(bool)setting.Default],
                ScriptSettingType.Int when setting is { Min: { } lo, Max: { } hi } => [(int)lo, (int)hi],
                ScriptSettingType.Number when setting is { Min: { } lo, Max: { } hi } => [lo, hi],
                _ => [],
            };
            foreach (var value in values)
                if (!Equals(value, setting.Default))
                    yield return (string.Create(CultureInfo.InvariantCulture, $"{setting.Key}={value}"), new Dictionary<string, object> { [setting.Key] = value });
        }
    }

    // 효과 만들기 검증의 "옮긴 거리를 알리지 않음": 불투명 범위가 크기는 거의 그대로 2px 이상 옮겨 가는데 원문이 ctx.movePivot을 부르지 않음
    private static bool MovesWithoutReporting(ScriptEffectProgram program, string hash, IReadOnlyList<LayerEffect> template, PixelImage chick, PixelImage? end)
    {
        if (ScriptLibrary.InfoOf(hash) is not { MovesPivot: false }) return false;
        for (int step = 0; step < program.PreviewFrames; step++)
        {
            var before = AssetPreview.Original(template, chick, step, program.PreviewFrames, end, program.PreviewMotion, program.PreviewPlacement).GetOpaqueBounds();
            var after = AssetPreview.Render(template, chick, step, program.PreviewFrames, end, program.PreviewMotion, program.PreviewPlacement).GetOpaqueBounds();
            if (before.IsEmpty || after.IsEmpty || Math.Abs(after.Width - before.Width) > 2 || Math.Abs(after.Height - before.Height) > 2) continue;
            float dx = (after.Left + after.Right - before.Left - before.Right) / 2f, dy = (after.Top + after.Bottom - before.Top - before.Bottom) / 2f;
            if (Math.Abs(dx) >= 2 || Math.Abs(dy) >= 2) return true;
        }
        return false;
    }

    // 기본 병아리를 세 배로 키운 그림(여백 포함)의 가운데 칸 한 장을 그리는 시간(ms, 세 번 중 가장 빠른 것)
    private static double BigFrameMs(ScriptEffectProgram program, IReadOnlyList<LayerEffect> template, PixelImage chick)
    {
        var big = Scale(chick, 3);
        var pad = LayerEffects.Padding(template, big.Width, big.Height);
        double best = double.MaxValue;
        for (int run = 0; run < 3; run++)
        {
            var image = new PixelImage(big.Width + pad.Left + pad.Right, big.Height + pad.Top + pad.Bottom);
            image.Blit(big, pad.Left, pad.Top);
            var context = ScriptFrameContext.PreviewStep(program.PreviewFrames / 2, program.PreviewFrames);
            var watch = Stopwatch.StartNew();
            program.Render(image, new Rectangle(pad.Left, pad.Top, big.Width, big.Height), context);
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    // 검토용 칸 띠: 줄마다 병아리(선언의 병아리, 기사, 치유사), 첫 칸은 효과 없는 원본, 그다음 미리보기 칸 — 바둑판 바탕 위에 세 배로
    private static PixelImage Sheet(ScriptEffectProgram program, IReadOnlyList<LayerEffect> template, PixelImage? end)
    {
        var rows = new[] { program.PreviewChick, "knight", "healer" }.Distinct(StringComparer.Ordinal).ToList();
        int steps = program.PreviewFrames;
        var cells = rows.Select(chickId =>
        {
            var chick = PreviewChicks.Load(chickId);
            var row = new List<PixelImage> { AssetPreview.Original(template, chick, 0, steps, end, program.PreviewMotion, program.PreviewPlacement) };
            for (int step = 0; step < steps; step++) row.Add(AssetPreview.Render(template, chick, step, steps, end, program.PreviewMotion, program.PreviewPlacement));
            return row;
        }).ToList();
        int cw = cells.Max(row => row.Max(cell => cell.Width)) * SheetScale, ch = cells.Max(row => row.Max(cell => cell.Height)) * SheetScale;
        const int gap = 4;
        var sheet = new PixelImage((cw + gap) * (steps + 1) + gap, (ch + gap) * rows.Count + gap);
        sheet.Clear(new Color32(40, 40, 48));
        for (int r = 0; r < rows.Count; r++)
            for (int k = 0; k < cells[r].Count; k++)
            {
                int ox = gap + k * (cw + gap), oy = gap + r * (ch + gap);
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                        sheet[ox + x, oy + y] = ((x >> 3) + (y >> 3)) % 2 == 0 ? new Color32(200, 200, 204) : new Color32(168, 168, 176);
                var scaled = Scale(cells[r][k], SheetScale);
                sheet.Composite(scaled, ox, oy);
            }
        return sheet;
    }

    private static PixelImage Scale(PixelImage source, int factor)
    {
        var result = new PixelImage(source.Width * factor, source.Height * factor);
        for (int y = 0; y < result.Height; y++)
            for (int x = 0; x < result.Width; x++)
                result[x, y] = source[x / factor, y / factor];
        return result;
    }
}
