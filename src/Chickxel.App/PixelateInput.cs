using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.App;

/// <summary>
/// 정리할 그림: 픽셀, 이름(레이어·팔레트 이름에 씀), 파일 경로(파일에서 왔으면), 프레임 수.
/// <paramref name="Frames"/>가 2 이상이면 같은 크기 프레임을 가로 <paramref name="Columns"/> × 세로 <paramref name="Rows"/> 칸에 행 우선으로 한 칸씩 이어 붙인 그림이고
/// (<see cref="FromFrames"/>), 창은 프레임 나누기를 그 격자로 맞춘다.
/// </summary>
public sealed record PixelateInput(PixelImage Image, string Name, string? Path, int Frames = 1, int Columns = 1, int Rows = 1)
{
    /// <summary>프레임 격자의 가로·세로 칸 수 최대(프레임 나누기 칸 수의 최대와 같음).</summary>
    public const int MaxGridCells = 64;

    /// <summary>프레임 크기가 <paramref name="width"/> × <paramref name="height"/>일 때 격자에 들어가는 프레임 수(1 이상) — 그보다 많이 풀 필요가 없다.</summary>
    public static int MaxFrames(int width, int height)
        => Math.Max(1, Math.Min(MaxGridCells, PixelImage.MaxSize / Math.Max(1, width)) * Math.Min(MaxGridCells, PixelImage.MaxSize / Math.Max(1, height)));

    /// <summary>
    /// 같은 크기 프레임들(움직이는 그림·레이어의 프레임)을 가로세로 길이가 비슷한 격자로 이어 붙인다(행 우선, 프레임마다 한 칸). 한 장이면 그대로.
    /// 격자(칸 수 <see cref="MaxGridCells"/>, 크기 <see cref="PixelImage.MaxSize"/>)에 다 들어가지 않으면 앞쪽 프레임만 넣는다(<see cref="Frames"/> = 넣은 수).
    /// </summary>
    public static PixelateInput FromFrames(IReadOnlyList<PixelImage> frames, string name, string? path)
    {
        if (frames.Count == 1) return new PixelateInput(frames[0], name, path);
        int w = frames[0].Width, h = frames[0].Height;
        int maxCols = Math.Min(MaxGridCells, PixelImage.MaxSize / w), maxRows = Math.Min(MaxGridCells, PixelImage.MaxSize / h);
        int count = Math.Min(frames.Count, maxCols * maxRows);
        int cols = Math.Clamp((int)Math.Round(Math.Sqrt(count * (double)h / w)), 1, Math.Min(count, maxCols));
        int rows = (count + cols - 1) / cols;
        if (rows > maxRows)
        {
            // 세로가 넘치면 열을 늘린다(count ≤ maxCols × maxRows라 열은 넘치지 않음).
            cols = (count + maxRows - 1) / maxRows;
            rows = (count + cols - 1) / cols;
        }
        var sheet = new PixelImage(cols * w, rows * h);
        for (int i = 0; i < count; i++) sheet.Blit(frames[i], i % cols * w, i / cols * h);
        return new PixelateInput(sheet, name, path, count, cols, rows);
    }
}

/// <summary>적용: 고른 결과와 넣는 방법·AI 다듬기 설정.</summary>
public sealed record PixelateOutcome(
    PixelateInput Input,
    PixelateResult Result,
    bool NewDocument,
    bool GrowCanvas,
    int FrameDurationMs,
    bool SavePalette,
    bool AiTouchUp,
    string AiPrompt,
    string AiProvider,
    bool AddReference);
