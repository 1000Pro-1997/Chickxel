using System.Drawing;
using Avalonia.Controls;
using Chickxel.App;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace GuideShots;

/// <summary>
/// 내보내기 장의 폴더 일괄 내보내기 쪽(screen-batch-export): 예시 폴더 Sprites에 병아리 프로젝트 넷(시트 + GIF 줄 · 시트만 · 내보내기 목록 없음 · 읽을 수 없는 파일)을 두고
/// 창을 열어 내보내기를 돌린 뒤 찍는다. ① 폴더 ② 찾은 파일 ③ 설정 ④ 진행 ⑤ 내보내기 단추.
/// </summary>
internal static class ExportCliGuideShots
{
    [Shot("screen-batch-export")]
    public static void BatchExport(ShotKit k)
    {
        var folder = Path.Combine(k.WorkDir, "Sprites");
        Directory.CreateDirectory(Path.Combine(folder, "Enemies"));
        Chick(Path.Combine(folder, "chick knight.chickxel"), "chick-knight", gif: true);
        Chick(Path.Combine(folder, "chick archer.chickxel"), "chick-archer", gif: false);
        Chick(Path.Combine(folder, "Enemies", "chick ninja.chickxel"), "chick-ninja", gif: false, rows: false);
        File.WriteAllText(Path.Combine(folder, "Enemies", "broken.chickxel"), "not a project");

        var main = k.Main(folder: k.WorkDir);
        k.Dialog(() => new BatchExportDialog(folder).ShowDialog(main), w =>
        {
            ShotKit.Pump(1200);
            var run = ShotKit.All<Button>(w).Last(b => b.IsEffectivelyVisible && b.Content is "Export");
            k.Click(run);
            // 내보내기가 끝나 결과 요약이 보일 때까지
            for (int i = 0; i < 100 && !run.IsEnabled; i++) ShotKit.Pump(100);
            ShotKit.Pump(800);
            var groups = ShotKit.All<GroupBox>(w).Where(g => g.IsEffectivelyVisible).ToList();
            k.Save(w, "screen-batch-export", marks: [groups[0], groups[1], groups[2], groups[3], run]);
        }, settleMs: 700);
    }

    /// <summary>마스코트 그림 한 장짜리 프로젝트: 프레임 시트 줄(+ <paramref name="gif"/>면 GIF 줄). <paramref name="rows"/>가 false면 내보내기 목록이 빈 프로젝트.</summary>
    private static void Chick(string path, string mascot, bool gif, bool rows = true)
    {
        var image = PngIO.Load(Path.Combine(ShotKit.Root, "docs", "assets", "mascot", mascot + ".png"));
        var p = new SpriteProject(image.Width, image.Height);
        p.SetCel(p.IndexOf(p.Layers.First(l => l.Kind == LayerKind.Normal)), 0, image);
        p.Export.ExportFrames = rows;
        if (gif)
            p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport
            {
                Format = AnimationExportFormat.Gif,
                Path = Path.GetFileNameWithoutExtension(path) + ".gif",
                Scale = 4,
                OnSave = true,
            }));
        ProjectIO.Save(p, path, null);
    }
}
