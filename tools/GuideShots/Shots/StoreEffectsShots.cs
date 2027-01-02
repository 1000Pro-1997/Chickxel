using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Chickxel.App;
using Chickxel.Core.Assets;
using Chickxel.Core.Effects;
using Chickxel.Core.Model;
using Chickxel.Core.Scripting;

namespace GuideShots;

/// <summary>
/// 상점 공식 효과(<c>tools/CatalogBuilder/Effects/&lt;ID&gt;.js</c> — 상점에 올린 원문) 몇 개를 어울리는 병아리에 입혀 한 판에 나란히 돌리는 움짤.
/// 칸마다 그림은 상점 카드·효과 창 상자와 같은 <see cref="AssetPreview.Render"/>(효과의 미리보기 움직임·자리 선언 그대로, 기본 설정)로 그리고,
/// 모든 효과를 같은 칸 수(<see cref="Steps"/>)로 한 바퀴 돌린다. 병아리는 칸마다 가로 가운데·같은 바닥 줄에 놓는다. 이름은 영어(상점 패키지 이름).
/// </summary>
internal static class StoreEffectsShots
{
    private const int Steps = 24, FrameMs = 70, Zoom = 5, Loops = 2;

    /// <summary>(효과 ID, 병아리) — 장면에 맞는 병아리: 타격 = 기사, 마법진 = 마법사, 회복 = 치유사 …</summary>
    private static readonly (string Id, string Chick)[] Picks =
    [
        ("hit-spark", "knight"), ("magic-circle", "wizard"), ("heal-aura", "healer"), ("shield-bubble", "viking"),
        ("dizzy-stars", "pirate"), ("sleep-zzz", "original"), ("cartoon-poof", "ninja"), ("emote-pop", "gamer"),
    ];

    /// <summary>가이드 효과 장의 상점 공식 효과 쪽(<c>docs/assets/guide/effects-store.webp</c>, F1 사본 <c>src/Chickxel.App/Assets/Help/media/</c>).</summary>
    [Shot("clip-effects-store")]
    public static void Guide(ShotKit k)
    {
        Record(k, rec =>
        {
            rec.Save("docs/assets/guide/effects-store", ClipFormat.WebP);
            var media = Path.Combine(ShotKit.Root, "src", "Chickxel.App", "Assets", "Help", "media");
            Directory.CreateDirectory(media);
            File.Copy(Path.Combine(ShotKit.OutDir, "effects-store.webp"), Path.Combine(media, "effects-store.webp"), overwrite: true);
            k.Saved.Add("src/Chickxel.App/Assets/Help/media/effects-store.webp");
        });
    }

    /// <summary>업데이트 내역의 같은 움짤(<c>docs/assets/changelog/store-effects.gif</c>).</summary>
    [Shot("clip-changelog-store-effects")]
    public static void Changelog(ShotKit k) => Record(k, rec => rec.Save("docs/assets/changelog/store-effects", ClipFormat.Gif));

    private static void Record(ShotKit k, Action<ClipRecorder> save)
    {
        var folder = Path.Combine(ShotKit.Root, "tools", "CatalogBuilder", "Effects");
        var effects = Picks.Select(pick =>
        {
            string hash = ScriptLibrary.Add(File.ReadAllText(Path.Combine(folder, pick.Id + ".js")));
            var program = ScriptLibrary.Runnable(hash) ?? throw new InvalidOperationException(pick.Id + " didn't parse");
            IReadOnlyList<LayerEffect> template = [program.CreateEffect() with { ScriptHash = hash }];
            var chick = PreviewChicks.Load(pick.Chick);
            var end = AssetPreview.EndChick(program.PreviewEndChick);
            var frames = Enumerable.Range(0, Steps)
                .Select(step => AssetPreview.Render(template, chick, step, Steps, end, program.PreviewMotion, program.PreviewPlacement)).ToList();
            var canvas = AssetPreview.Canvas(template, chick, Steps, end, program.PreviewMotion, program.PreviewPlacement);
            return (Name: OfficialEffectPackages.NameOf(program), Frames: frames, Canvas: canvas);
        }).ToList();

        // 칸: 병아리 캔버스의 가로 가운데와 바닥을 모든 효과에서 같은 자리에 두고, 모든 칸에서 그려진 픽셀이 닿는 범위만큼(둘레 여백 3px)
        int left = 0, right = 0, above = 0, below = 0;
        foreach (var (_, frames, canvas) in effects)
        {
            int cx = canvas.X + canvas.Width / 2, bottom = canvas.Bottom;
            foreach (var frame in frames)
                for (int y = 0; y < frame.Height; y++)
                    for (int x = 0; x < frame.Width; x++)
                    {
                        if (frame[x, y].A == 0) continue;
                        left = Math.Max(left, cx - x);
                        right = Math.Max(right, x - cx + 1);
                        above = Math.Max(above, bottom - y);
                        below = Math.Max(below, y - bottom + 1);
                    }
        }
        const int margin = 3;
        int half = Math.Max(left, right) + margin, cellW = half * 2, cellH = above + below + margin * 2;
        List<Bitmap> Cells(int step) => [.. effects.Select(e =>
        {
            var cell = new PixelImage(cellW, cellH);
            cell.Blit(e.Frames[step], half - (e.Canvas.X + e.Canvas.Width / 2), margin + above - e.Canvas.Bottom);
            return (Bitmap)ImageUtil.ToBitmap(Scale(cell, Zoom));
        })];
        var steps = Enumerable.Range(0, Steps).Select(Cells).ToList();

        const int columns = 4, gap = 12;
        var grid = new Grid { Margin = new Thickness(gap) };
        for (int c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        int rows = (effects.Count + columns - 1) / columns;
        for (int r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var images = new List<Image>();
        for (int i = 0; i < effects.Count; i++)
        {
            var image = new Image { Stretch = Stretch.None, Width = cellW * Zoom, Height = cellH * Zoom, Source = steps[0][i] };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            images.Add(image);
            var tile = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(52, 52, 60)),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(gap / 2.0),
                Padding = new Thickness(0, 0, 0, 8),
                Child = new StackPanel
                {
                    Children =
                    {
                        image,
                        new TextBlock
                        {
                            Text = effects[i].Name, Foreground = AppTheme.TextBrush, FontSize = 15, FontWeight = FontWeight.SemiBold,
                            HorizontalAlignment = HorizontalAlignment.Center,
                        },
                    },
                },
            };
            Grid.SetColumn(tile, i % columns);
            Grid.SetRow(tile, i / columns);
            grid.Children.Add(tile);
        }
        var window = new Window
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 30, 35)),
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = grid,
        };
        window.Show();
        k.Settle(300);
        var size = window.ClientSize;
        using var rec = new ClipRecorder(k, window, new Rect(0, 0, size.Width, size.Height), frameMs: FrameMs)
        {
            Cursor = ClipCursor.None,
        };
        for (int loop = 0; loop < Loops; loop++)
            for (int step = 0; step < Steps; step++)
            {
                for (int i = 0; i < images.Count; i++) images[i].Source = steps[step][i];
                rec.Hold(FrameMs);
            }
        save(rec);
        window.Close();
        foreach (var bitmap in steps.SelectMany(s => s)) bitmap.Dispose();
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
