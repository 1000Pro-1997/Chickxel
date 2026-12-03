using System.Drawing;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;
using Xunit;

namespace Chickxel.Core.Tests;

public class PixelateSourceSessionTests
{
    /// <summary>32×32 불투명 바둑판(8px 칸, 두 색).</summary>
    private static PixelImage Blocks(int size = 32)
    {
        var img = new PixelImage(size, size);
        for (int by = 0; by < size / 8; by++)
            for (int bx = 0; bx < size / 8; bx++)
                img.FillRect(new Rectangle(bx * 8, by * 8, 8, 8), (bx + by) % 2 == 0 ? new Color32(200, 40, 40) : new Color32(40, 60, 180));
        return img;
    }

    /// <summary>배경 지우지 않음·한 장 나누기. <paramref name="alpha"/>만 바꾸면 준비 결과 열쇠가 달라진다.</summary>
    private static PixelateSettings Settings(int alpha = 128) => new()
    {
        Background = new BackgroundSettings { Mode = BackgroundMode.None, AlphaThreshold = alpha },
        Frames = new FrameSettings { Mode = FrameSplitMode.Single },
    };

    /// <summary>준비 횟수를 세는 세션.</summary>
    private static PixelateSourceSession Counting(out Func<int> count, int capacity = PixelateSourceSession.DefaultCapacity)
    {
        int n = 0;
        count = () => Volatile.Read(ref n);
        return new PixelateSourceSession(capacity, (image, s) =>
        {
            Interlocked.Increment(ref n);
            return PixelateSource.Prepare(image, s);
        });
    }

    /// <summary>배경·나누기가 같으면(맞추기·공통 캔버스만 다름) 준비한 결과를 다시 쓴다.</summary>
    [Fact]
    public void GetReusesSourceForSameBackgroundAndSplit()
    {
        var session = Counting(out var count);
        var image = Blocks();
        var s = Settings();
        var first = session.Get(image, s);
        var again = session.Get(image, s with { Frames = s.Frames with { Align = FrameAlign.Center, CommonCanvas = false } });

        Assert.Same(first, again);
        Assert.Same(first, session.Find(image, s));
        Assert.Equal(1, count());
        // 다른 원본(같은 픽셀이라도 다른 그림)은 따로 준비한다.
        Assert.Null(session.Find(Blocks(), s));
    }

    /// <summary>기억할 수를 넘으면 가장 오래 안 쓴 것부터 버린다 — 찾기(Find)도 '썼음'으로 친다.</summary>
    [Fact]
    public void GetEvictsLeastRecentlyUsed()
    {
        var session = Counting(out var count, capacity: 2);
        var image = Blocks();
        var a = session.Get(image, Settings(10));
        session.Get(image, Settings(20));
        Assert.Same(a, session.Find(image, Settings(10)));
        session.Get(image, Settings(30));

        Assert.Same(a, session.Find(image, Settings(10)));
        Assert.Null(session.Find(image, Settings(20)));
        Assert.NotNull(session.Find(image, Settings(30)));
        // 버린 설정은 다시 준비한다.
        session.Get(image, Settings(20));
        Assert.Equal(4, count());
    }

    /// <summary>같은 설정을 동시에 찾으면 준비는 한 번이고 모두 같은 결과를 받는다.</summary>
    [Fact]
    public async Task ConcurrentGetsPrepareOnce()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int n = 0;
        var session = new PixelateSourceSession(prepare: (image, s) =>
        {
            Interlocked.Increment(ref n);
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            return PixelateSource.Prepare(image, s);
        });
        var image = Blocks();
        var first = Task.Run(() => session.Get(image, Settings()));
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        var second = Task.Run(() => session.Get(image, Settings()));
        await Task.Delay(50);
        release.Set();

        Assert.Same(await first, await second);
        Assert.Equal(1, n);
    }

    /// <summary>준비하다 실패하면 기억하지 않고, 다음에 부르면 다시 준비한다.</summary>
    [Fact]
    public void FailedPrepareIsRetried()
    {
        int n = 0;
        var session = new PixelateSourceSession(prepare: (image, s) =>
            ++n == 1 ? throw new InvalidOperationException("boom") : PixelateSource.Prepare(image, s));
        var image = Blocks();

        Assert.Equal("boom", Assert.Throws<InvalidOperationException>(() => session.Get(image, Settings())).Message);
        Assert.Null(session.Find(image, Settings()));
        Assert.NotNull(session.Get(image, Settings()));
        Assert.Equal(2, n);
    }

    /// <summary>원본을 바꾼(Reset) 동안 끝난 준비는 부른 쪽에는 돌려주지만 기억하지 않는다.</summary>
    [Fact]
    public async Task ResetForgetsInFlightPreparation()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var session = new PixelateSourceSession(prepare: (image, s) =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            return PixelateSource.Prepare(image, s);
        });
        var image = Blocks();
        var pending = Task.Run(() => session.Get(image, Settings()));
        Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
        session.Reset();
        release.Set();

        Assert.NotNull(await pending);
        Assert.Null(session.Find(image, Settings()));
    }

    /// <summary>고친 외곽선은 크기가 같은 준비 결과에만 붙고(이미 준비한 것·새로 준비하는 것 모두), 지우면 모두에서 뗀다.</summary>
    [Fact]
    public void OutlineEditsAttachToMatchingSizeOnly()
    {
        var session = new PixelateSourceSession();
        var image = Blocks();
        var before = session.Get(image, Settings(10));
        var small = session.Get(Blocks(16), Settings(10));
        session.Prepared = before;

        Assert.True(session.PaintOutline([(4, 4)], 1, 1));
        var edits = session.OutlineEdits;
        Assert.NotNull(edits);
        Assert.Same(edits, before.OutlineEdits);
        Assert.Null(small.OutlineEdits);
        Assert.Same(edits, session.Get(image, Settings(20)).OutlineEdits);

        // 같은 자리를 자동으로 되돌리면 고친 것이 없어 null.
        Assert.True(session.PaintOutline([(4, 4)], 1, 0));
        Assert.Null(session.OutlineEdits);
        Assert.Null(before.OutlineEdits);

        session.Prepared = null;
        Assert.False(session.PaintOutline([(4, 4)], 1, 1));
    }

    /// <summary>첫 준비 결과의 나눈 자리가 적용한 나누기가 되고(그 뒤 준비로는 바뀌지 않음), 슬롯 고치기·나누기 다시 적용·원본 바꾸기가 그 상태를 맞춘다.</summary>
    [Fact]
    public void AppliedFramesFollowPreparedSourceAndEdits()
    {
        var session = new PixelateSourceSession();
        var image = Blocks();
        Assert.Equal(0, session.AppliedFrameCount);
        Assert.Empty(session.AppliedRects());
        Assert.False(session.EditFrame(0, new Rectangle(0, 0, 8, 8)));

        var src = session.Get(image, Settings());
        session.SetPrepared(src);
        var slot = src.Split.Frames[0].Slot;
        Assert.Same(src, session.Prepared);
        Assert.Equal(FrameSplitMode.Single, session.AppliedFrames!.Mode);
        Assert.Equal([new FrameSlot(slot.X, slot.Y, slot.Width, slot.Height)], session.AppliedFrames.ManualRegions!);
        Assert.Equal([slot], session.AppliedRects());
        Assert.Equal(1, session.AppliedFrameCount);
        Assert.Null(session.ManualRegions);

        var applied = session.AppliedFrames;
        session.SetPrepared(session.Get(image, Settings(20)));
        Assert.Same(applied, session.AppliedFrames);

        Assert.False(session.EditFrame(1, new Rectangle(0, 0, 8, 8)));
        Assert.True(session.EditFrame(0, new Rectangle(2, 3, 20, 21)));
        Assert.Equal([new FrameSlot(2, 3, 20, 21)], session.ManualRegions!);
        Assert.Same(session.ManualRegions, session.AppliedFrames!.ManualRegions);

        session.ResetFrames();
        Assert.Null(session.Prepared);
        Assert.Null(session.AppliedFrames);
        Assert.Null(session.ManualRegions);
        // 기억한 준비 결과는 남는다(나누기만 다시).
        Assert.NotNull(session.Find(image, Settings()));

        session.SetPrepared(src);
        session.Reset();
        Assert.Null(session.Prepared);
        Assert.Null(session.AppliedFrames);
        Assert.Null(session.Find(image, Settings()));
    }

    /// <summary>준비·최적화에 넘길 설정: 적용한 슬롯을 쓰되 맞추기·공통 캔버스는 화면 값 그대로. 적용한 나누기가 없으면 설정 그대로.</summary>
    [Fact]
    public void WithAppliedFramesKeepsAlignAndCanvas()
    {
        var session = new PixelateSourceSession();
        var image = Blocks();
        var screen = Settings() with { Frames = new FrameSettings { Mode = FrameSplitMode.Grid, Columns = 3, Align = FrameAlign.Center, CommonCanvas = false } };
        Assert.Same(screen, session.WithAppliedFrames(screen));

        session.SetPrepared(session.Get(image, Settings()));
        var run = session.WithAppliedFrames(screen);

        Assert.Equal(FrameSplitMode.Single, run.Frames.Mode);
        Assert.Same(session.AppliedFrames!.ManualRegions, run.Frames.ManualRegions);
        Assert.Equal(FrameAlign.Center, run.Frames.Align);
        Assert.False(run.Frames.CommonCanvas);
        Assert.Equal(screen.Background, run.Background);
    }
}
