using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

/// <summary>애니메이션을 그림 파일로 내보낼 형식(영상은 ffmpeg가 있어야 해서 앱에서 따로 씀 — <see cref="AnimFileFormat.Mp4"/>).</summary>
public enum AnimFileFormat { Gif, Apng, FramePngs, Mp4 }

/// <summary>애니메이션 하나를 그린 결과: 프레임(모두 같은 크기)과 한 프레임 길이(ms).</summary>
public sealed record AnimFrames(IReadOnlyList<PixelImage> Images, int FrameMs);

/// <summary>
/// 애니메이션 장면 → 그림 파일. 애니메이션(<see cref="AnimScene.Actions"/>)마다 따로 그리고, 파일 이름은 하나뿐이면 <c>{이름}</c>, 여럿이면
/// <c>{이름}@{애니메이션}</c>(파일 목록이 <c>.chickxel-anim</c> 아래에 묶어 보임 — 문서의 <c>@스킨</c> 출력과 같은 규칙).
/// 캔버스가 없으니 그 애니메이션의 모든 프레임에서 그림이 닿는 범위 크기로, 장면의 그림 배율·가장자리 부드럽게 그대로.
/// </summary>
public static class AnimFileExport
{
    /// <summary>형식의 확장자(프레임 PNG는 폴더라 없음).</summary>
    public static string Extension(AnimFileFormat format) => format switch
    {
        AnimFileFormat.Gif => ".gif",
        AnimFileFormat.Apng => ".png",
        AnimFileFormat.Mp4 => ".mp4",
        _ => "",
    };

    /// <summary>애니메이션마다 파일 이름(확장자 없이 — 목록 차례, 이름이 겹치면 숫자, NFC — <see cref="FileNames.Stem"/>).</summary>
    public static IReadOnlyList<string> OutputNames(AnimScene scene, string baseName)
    {
        baseName = baseName.Normalize();
        if (scene.Actions.Count <= 1) return [baseName];
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. scene.Actions.Select((a, i) => ProjectExport.Unique(used,
            baseName + ProjectExport.SkinSeparator + ProjectExport.CleanFileName(string.IsNullOrWhiteSpace(a.Name) ? "Animation" : a.Name.Trim())))];
    }

    /// <summary>애니메이션 <paramref name="action"/>을 쓸 경로(프레임 PNG는 폴더 — 그 안에 <c>{이름}_000.png</c>…).</summary>
    public static string OutputPath(AnimScene scene, int action, string folder, string baseName, AnimFileFormat format)
        => Path.Combine(folder, OutputNames(scene, baseName)[action] + Extension(format));

    /// <summary>
    /// 그 애니메이션을 그릴 범위(장면 픽셀 — 그림 배율 전). 그릴 것이 없으면 null. 배율을 곱한 크기가 <see cref="PixelImage.MaxSize"/>를 넘으면 <paramref name="tooLarge"/>.
    /// </summary>
    public static System.Drawing.Rectangle? Area(AnimScene scene, int action, out bool tooLarge)
    {
        var s = scene.ActiveAction == action ? scene : scene.WithAction(action);
        var area = AnimRenderer.ContentBounds(s, snap: true);
        tooLarge = area is { } a && (a.Width * s.ExportScale > PixelImage.MaxSize || a.Height * s.ExportScale > PixelImage.MaxSize);
        return area;
    }

    /// <summary>
    /// 애니메이션 <paramref name="action"/>의 모든 프레임을 그린다(장면은 바꾸지 않음). 그릴 것이 없거나 너무 크면 null.
    /// <paramref name="progress"/>는 그린 프레임 수. <paramref name="steps"/>는 장면 프레임 하나를 몇 장으로 그릴지(null = 장면 설정 — <see cref="Steps"/>).
    /// </summary>
    public static AnimFrames? Render(AnimScene scene, int action, Action<int>? progress = null, CancellationToken token = default, int? steps = null)
    {
        var s = scene.ActiveAction == action ? scene : scene.WithAction(action);
        if (Area(s, s.ActiveAction, out bool tooLarge) is not { } area || tooLarge) return null;
        int scale = s.ExportScale, w = area.Width * scale, h = area.Height * scale;
        var view = AnimView.Of(area, scale);
        int per = Math.Max(1, steps ?? Steps(s)), count = s.Length * per;
        var list = new List<PixelImage>(count);
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = new PixelImage(w, h);
            AnimRenderer.Render(s, f / (double)per, image, view, s.ExportSmooth ? 3 : 1, snap: true);
            list.Add(image);
            progress?.Invoke(f + 1);
        }
        return new AnimFrames(list, Math.Max(1, (int)Math.Round(1000.0 / (Math.Max(1, s.Fps) * per))));
    }

    /// <summary>
    /// 게임 엔진에서 돌 모습 그대로 미리보기용으로 그린다: 엔진은 그림을 옮기고 돌리고 키울 뿐 픽셀 칸에 맞추지 않으므로(픽셀 칸에 맞추는 <see cref="Render"/>와 달리)
    /// <paramref name="boxWidth"/>×<paramref name="boxHeight"/> 칸에 들어가는 가장 큰 정수 배로 그림 픽셀을 나눠 반 픽셀 자리까지 그리고(최근접 — 그림은 또렷하게),
    /// 키 사이를 늘 <see cref="InBetweenFps"/>로 이어 그린다. 모든 장의 크기 합이 <paramref name="maxBytes"/>를 넘으면 배율을 낮춘다(최소 1). 그릴 것이 없거나 너무 크면 null.
    /// </summary>
    public static AnimFrames? RenderPreview(AnimScene scene, int action, int boxWidth, int boxHeight, long maxBytes, CancellationToken token = default)
    {
        var s = scene.ActiveAction == action ? scene : scene.WithAction(action);
        if (AnimRenderer.ContentBounds(s) is not { } bounds) return null;
        // 반 픽셀 자리로 그리면 끝 픽셀이 한 칸 넘칠 수 있다
        var area = new System.Drawing.Rectangle(bounds.X - 1, bounds.Y - 1, bounds.Width + 2, bounds.Height + 2);
        int per = InBetweenSteps(s), count = Math.Max(1, s.Length * per);
        long perScale = (long)area.Width * area.Height * 4 * count;
        int maxScale = PixelImage.MaxSize / Math.Max(area.Width, area.Height);
        if (maxScale < 1) return null;
        int fit = Math.Min(boxWidth / area.Width, boxHeight / area.Height);
        int scale = (int)Math.Clamp(Math.Min(fit, Math.Floor(Math.Sqrt(maxBytes / (double)Math.Max(1, perScale)))), 1, maxScale);
        var view = AnimView.Of(area, scale);
        var list = new List<PixelImage>(count);
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = new PixelImage(area.Width * scale, area.Height * scale);
            AnimRenderer.Render(s, f / (double)per, image, view);
            list.Add(image);
        }
        return new AnimFrames(list, Math.Max(1, (int)Math.Round(1000.0 / (Math.Max(1, s.Fps) * per))));
    }

    /// <summary>이어 그릴 때 초당 장 수(GIF는 1/100초 단위라 20ms = 50장이 가장 잘게 맞음).</summary>
    public const int InBetweenFps = 50;

    /// <summary>장면 프레임 하나를 몇 장으로 그리는지(키 사이를 이어 그리지 않거나 장면 FPS가 이미 높으면 1).</summary>
    public static int Steps(AnimScene scene) => scene.ExportInBetween ? InBetweenSteps(scene) : 1;

    /// <summary>키 사이를 이어 그려 <see cref="InBetweenFps"/>에 가깝게 되는 장면 프레임당 장 수(장면 FPS가 이미 높으면 1).</summary>
    private static int InBetweenSteps(AnimScene scene) => Math.Max(1, (int)Math.Round(InBetweenFps / (double)Math.Max(1, scene.Fps)));

    /// <summary>
    /// 애니메이션 <paramref name="action"/>을 부드럽게(장면 설정과 상관없이 키 사이를 이어 그려 <see cref="InBetweenFps"/>로) 그릴 때 장면 프레임당 장 수.
    /// 모든 장이 <paramref name="maxFrames"/> 안에 들도록 줄인다(뒤 프레임을 버리지 않고 초당 장 수를 낮춤 — 최소 1, 그래도 넘으면 부른 쪽이 알림).
    /// </summary>
    public static int SmoothSteps(AnimScene scene, int action, int maxFrames)
    {
        var s = scene.ActiveAction == action ? scene : scene.WithAction(action);
        return Math.Clamp(maxFrames / Math.Max(1, s.Length), 1, InBetweenSteps(s));
    }

    /// <summary>애니메이션 <paramref name="action"/>을 그리면 나오는 장 수(진행 표시용 — <see cref="Render"/>와 같음).</summary>
    public static int FrameCount(AnimScene scene, int action)
    {
        var s = scene.ActiveAction == action ? scene : scene.WithAction(action);
        return s.Length * Steps(s);
    }

    /// <summary>
    /// 그린 애니메이션을 GIF·APNG·프레임 PNG(폴더)로 쓴다(되풀이 = 애니메이션의 <see cref="AnimAction.Loop"/>). MP4는 여기서 쓰지 않는다.
    /// </summary>
    public static void Write(AnimFrames frames, AnimFileFormat format, string path, bool loop)
    {
        int playCount = loop ? 0 : 1;
        switch (format)
        {
            case AnimFileFormat.Gif:
                GifWriter.Save([.. frames.Images.Select(i => new GifFrame(i, frames.FrameMs))], path, new GifOptions { PlayCount = playCount });
                break;
            case AnimFileFormat.Apng:
                PngIO.SaveAnimated([.. frames.Images.Select(i => new PngFrame(i, frames.FrameMs))], path, playCount);
                break;
            case AnimFileFormat.FramePngs:
                Directory.CreateDirectory(path);
                var name = Path.GetFileName(path);
                for (int i = 0; i < frames.Images.Count; i++)
                    PngIO.Save(frames.Images[i], Path.Combine(path, $"{name}_{i:000}.png"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format));
        }
    }
}
