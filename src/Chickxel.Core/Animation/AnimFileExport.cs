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
    /// <paramref name="progress"/>는 그린 프레임 수.
    /// </summary>
    public static AnimFrames? Render(AnimScene scene, int action, Action<int>? progress = null, CancellationToken token = default)
    {
        var s = scene.ActiveAction == action ? scene : scene.WithAction(action);
        if (Area(s, s.ActiveAction, out bool tooLarge) is not { } area || tooLarge) return null;
        int scale = s.ExportScale, w = area.Width * scale, h = area.Height * scale;
        var view = AnimView.Of(area, scale);
        int steps = Steps(s), count = s.Length * steps;
        var list = new List<PixelImage>(count);
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = new PixelImage(w, h);
            AnimRenderer.Render(s, f / (double)steps, image, view, s.ExportSmooth ? 3 : 1, snap: true);
            list.Add(image);
            progress?.Invoke(f + 1);
        }
        return new AnimFrames(list, Math.Max(1, (int)Math.Round(1000.0 / (Math.Max(1, s.Fps) * steps))));
    }

    /// <summary>이어 그릴 때 초당 장 수(GIF는 1/100초 단위라 20ms = 50장이 가장 잘게 맞음).</summary>
    public const int InBetweenFps = 50;

    /// <summary>장면 프레임 하나를 몇 장으로 그리는지(키 사이를 이어 그리지 않거나 장면 FPS가 이미 높으면 1).</summary>
    public static int Steps(AnimScene scene) => scene.ExportInBetween ? Math.Max(1, (int)Math.Round(InBetweenFps / (double)Math.Max(1, scene.Fps))) : 1;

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
