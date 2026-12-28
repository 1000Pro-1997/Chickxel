using System.Collections;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>타임랩스 파일 형식.</summary>
public enum TimelapseFormat
{
    Gif,
    Apng,
    /// <summary>MP4(H.264) — 앱이 ffmpeg로 쓴다(<see cref="TimelapseFilm.VideoFrames"/>).</summary>
    Mp4,
}

/// <summary>타임랩스 내보내기 설정.</summary>
public sealed record TimelapseOptions
{
    /// <summary>장면 하나의 가장 짧은 시간(ms) — GIF 지연의 하한(<see cref="GifWriter.MinDelayCs"/>)과 같다.</summary>
    public const int MinFrameMs = 20;
    public const int MaxFrameMs = 5000;
    public const double MinSeconds = 1, MaxSeconds = 600, MaxHoldSeconds = 30;

    /// <summary>배율을 곱한 결과의 긴 변 한도(px) — 넘는 배율은 쓰지 않는다(<see cref="TimelapseFilm.MaxScale"/>).</summary>
    public const int MaxOutputSide = 4096;

    public TimelapseFormat Format { get; init; }

    /// <summary>true면 전체 길이를 <see cref="Seconds"/>에 맞추고(장이 많으면 고르게 골라 씀), false면 모든 장을 <see cref="FrameMs"/>씩 보인다.</summary>
    public bool FitDuration { get; init; } = true;

    /// <summary>전체 길이(초, 마지막 장면 멈춤은 빼고).</summary>
    public double Seconds { get; init; } = 10;

    /// <summary>장면 하나의 시간(ms).</summary>
    public int FrameMs { get; init; } = 100;

    /// <summary>정수 배율(최근접).</summary>
    public int Scale { get; init; } = 1;

    /// <summary>마지막 장면을 더 보여 주는 시간(초).</summary>
    public double HoldSeconds { get; init; } = 2;

    /// <summary>배경색. null이면 투명(MP4는 흰색).</summary>
    public Color32? Background { get; init; }
}

/// <summary>
/// 타임랩스 한 편: 기록한 장(<see cref="TimelapseShot"/>)에서 설정대로 고른 장면들과 시간. 장면은 쓸 때 하나씩 풀어 만든다(모두를 메모리에 두지 않음).
/// 캔버스 크기가 중간에 바뀐 기록은 가장 큰 가로·세로에 맞춰 장마다 가운데에 놓는다.
/// </summary>
public sealed class TimelapseFilm
{
    private readonly IReadOnlyList<TimelapseShot> _shots;
    private readonly int[] _picks;
    private readonly TimelapseOptions _options;
    private readonly HashSet<int> _unreadable = [];

    private TimelapseFilm(IReadOnlyList<TimelapseShot> shots, int[] picks, int frameMs, TimelapseOptions options)
    {
        _shots = shots;
        _picks = picks;
        _options = options;
        FrameMs = frameMs;
        Width = shots.Max(s => s.Width);
        Height = shots.Max(s => s.Height);
        Scale = Math.Clamp(options.Scale, 1, MaxScale(Width, Height));
        HoldMs = (int)Math.Round(Math.Clamp(options.HoldSeconds, 0, TimelapseOptions.MaxHoldSeconds) * 1000);
    }

    /// <summary>장면 크기(1배): 기록한 장들의 가장 큰 가로·세로.</summary>
    public int Width { get; }
    public int Height { get; }

    /// <summary>실제 배율(<see cref="MaxScale"/>로 맞춘 값).</summary>
    public int Scale { get; }

    public int OutputWidth => Width * Scale;
    public int OutputHeight => Height * Scale;

    /// <summary>장면 수(마지막 장면 멈춤은 장면을 늘리지 않음 — 영상은 <see cref="VideoFrames"/>가 되풀이해 채움).</summary>
    public int FrameCount => _picks.Length;

    /// <summary>장면 하나의 시간(ms).</summary>
    public int FrameMs { get; }

    /// <summary>마지막 장면을 더 보여 주는 시간(ms).</summary>
    public int HoldMs { get; }

    /// <summary>전체 길이(ms, 멈춤 포함).</summary>
    public int TotalMs => FrameCount * FrameMs + HoldMs;

    /// <summary>풀지 못해 앞 장면으로 대신한 장 수(지금까지 만든 장면 가운데).</summary>
    public int UnreadableShots
    {
        get { lock (_unreadable) return _unreadable.Count; }
    }

    /// <summary>캔버스(1배) 크기에서 쓸 수 있는 가장 큰 배율: 결과의 긴 변이 <see cref="TimelapseOptions.MaxOutputSide"/> 이하(1배는 늘 됨).</summary>
    public static int MaxScale(int width, int height)
        => Math.Clamp(TimelapseOptions.MaxOutputSide / Math.Max(1, Math.Max(width, height)), 1, GifOptions.MaxScale);

    /// <summary>
    /// 설정대로 장면을 고른다. 전체 길이 맞춤: 장마다 <c>길이 ÷ 장 수</c>(<see cref="TimelapseOptions.MinFrameMs"/>보다 짧아지면 그 시간에 들어갈 만큼만
    /// 처음·끝을 포함해 고르게 고름). 장마다 시간: 모든 장을 그 시간씩. 장이 없으면 <see cref="ArgumentException"/>.
    /// </summary>
    public static TimelapseFilm Plan(IReadOnlyList<TimelapseShot> shots, TimelapseOptions options)
    {
        if (shots.Count == 0) throw new ArgumentException(null, nameof(shots));
        int n = shots.Count;
        if (!options.FitDuration)
            return new TimelapseFilm(shots, [.. Enumerable.Range(0, n)], Math.Clamp(options.FrameMs, TimelapseOptions.MinFrameMs, TimelapseOptions.MaxFrameMs), options);
        double total = Math.Clamp(options.Seconds, TimelapseOptions.MinSeconds, TimelapseOptions.MaxSeconds) * 1000;
        int count = (int)Math.Clamp(Math.Floor(total / TimelapseOptions.MinFrameMs), 1, n);
        var picks = new int[count];
        for (int i = 0; i < count; i++) picks[i] = count == 1 ? n - 1 : (int)Math.Round((double)i * (n - 1) / (count - 1));
        return new TimelapseFilm(shots, picks, Math.Max(TimelapseOptions.MinFrameMs, (int)Math.Round(total / count)), options);
    }

    /// <summary>
    /// 장면 <paramref name="index"/>의 그림(1배, 가운데 정렬, 배경 없이). 장을 풀지 못하면 앞 장면(없으면 빈 그림)으로 대신하고 <see cref="UnreadableShots"/>에 센다.
    /// </summary>
    public PixelImage Frame(int index)
    {
        for (int i = index; i >= 0; i--)
        {
            var shot = _shots[_picks[i]];
            PixelImage image;
            try
            {
                image = shot.Decode();
            }
            catch (InvalidDataException)
            {
                lock (_unreadable) _unreadable.Add(_picks[i]);
                continue;
            }
            if (image.Width == Width && image.Height == Height) return image;
            var canvas = new PixelImage(Width, Height);
            canvas.Blit(image, (Width - image.Width) / 2, (Height - image.Height) / 2);
            return canvas;
        }
        return new PixelImage(Width, Height);
    }

    /// <summary>장면 <paramref name="index"/>의 시간(ms): 마지막 장면은 멈춤까지.</summary>
    public int DurationMs(int index) => index == FrameCount - 1 ? FrameMs + HoldMs : FrameMs;

    /// <summary>GIF·APNG를 쓰는 동안 <c>step</c>이 불리는 횟수(진행 막대의 전체).</summary>
    public int WriteSteps => 2 * FrameCount;

    /// <summary>GIF로 쓴다(끝없이 되풀이, 배경색이 없으면 투명 — <see cref="GifWriter.SaveSequence"/>).</summary>
    public GifInfo WriteGif(string path, Action? step = null, CancellationToken cancel = default)
        => GifWriter.SaveSequence(FrameCount, Frame, DurationMs, path, new GifOptions { Scale = Scale, Background = _options.Background }, step, cancel);

    /// <summary>APNG로 쓴다(끝없이 되풀이, 배경색이 있으면 그 위에 합성 — <see cref="PngIO.SaveAnimated(IReadOnlyList{PngFrame}, string, int, WorkStage)"/>).</summary>
    public void WriteApng(string path, Action? step = null, CancellationToken cancel = default)
    {
        var frames = new OnDemand<PngFrame>(FrameCount, i =>
        {
            cancel.ThrowIfCancellationRequested();
            var image = Frame(i);
            if (_options.Background is { } background) image = GifWriter.Prepare(image, background);
            if (Scale > 1) image = ImageTransform.ScaleNearest(image, OutputWidth, OutputHeight);
            step?.Invoke();
            return new PngFrame(image, DurationMs(i));
        });
        PngIO.SaveAnimated(frames, path);
    }

    /// <summary>
    /// 영상(MP4)으로 쓸 프레임(1배, 배경 없이 — 배경 합성·배율은 영상을 쓰는 쪽이): 장면들 뒤에 마지막 장면을 멈춤 시간만큼 되풀이한다.
    /// 읽을 때마다 그 프레임만 풀어 만든다.
    /// </summary>
    public IReadOnlyList<PixelImage> VideoFrames(Action? step = null)
    {
        int hold = (int)Math.Round((double)HoldMs / FrameMs);
        return new OnDemand<PixelImage>(FrameCount + hold, i =>
        {
            step?.Invoke();
            return Frame(Math.Min(i, FrameCount - 1));
        });
    }

    /// <summary>번호로 읽을 때 만드는 목록(마지막으로 읽은 하나만 기억 — 같은 번호를 이어 읽어도 한 번만 만듦).</summary>
    private sealed class OnDemand<T>(int count, Func<int, T> make) : IReadOnlyList<T>
    {
        private int _index = -1;
        private T? _value;

        public int Count => count;

        public T this[int index]
        {
            get
            {
                if (index != _index)
                {
                    _value = make(index);
                    _index = index;
                }
                return _value!;
            }
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; i < count; i++) yield return this[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
