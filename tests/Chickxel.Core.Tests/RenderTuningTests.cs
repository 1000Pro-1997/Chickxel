using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Scripting;

namespace Chickxel.Core.Tests;

public class RenderTuningTests
{
    // 64×64 그림이면 img.data(16384칸)가 큰 객체 영역 크기라 빠른 경로가 배열을 다시 쓴다
    private const string ArrayScript = """
        effect({ name: 'pool', render(img, ctx, s) {
          const d = img.data;
          const a = new Float64Array(d.length);
          const b = new Float64Array(d);
          let sum = 0;
          for (let i = 0; i < a.length; i++) { sum += a[i]; a[i] = 7; b[i] = 9; }
          d[0] = sum === 0 ? 1 : 2;
          d[1] = b.length === d.length ? 1 : 2;
        } });
        """;

    [Fact]
    public void Reused_arrays_start_zeroed_and_keep_their_length_across_calls()
    {
        var program = ScriptEffectProgram.Parse(ArrayScript).Program!;
        Assert.True(program.ExecutionPath.Compiled);
        for (int call = 0; call < 3; call++)
        {
            var image = new PixelImage(64, 64);
            image.Clear(new Color32(50, 60, 70, 255));
            program.Render(image, image.Bounds, ScriptFrameContext.Still);
            Assert.Equal((1, 1), (image[0, 0].R, image[0, 0].G));
        }
    }

    [Fact]
    public void Disk_cache_returns_the_same_pixels_once_and_drops_the_oldest_over_its_limit()
    {
        var folder = Path.Combine(Path.GetTempPath(), "chickxel-test-" + Guid.NewGuid().ToString("N"));
        var cache = new RenderDiskCache(folder);
        int before = RenderTuning.DiskCacheMegabytes;
        try
        {
            var image = new PixelImage(300, 200);
            for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = new Color32((byte)i, (byte)(i >> 8), (byte)(i * 7), (byte)(255 - i % 256));
            var token = cache.Put(image)!;
            var back = cache.Take(token);
            Assert.NotNull(back);
            Assert.True(back.ContentEquals(image));
            Assert.Null(cache.Take(token));
            Assert.Equal(0, cache.Bytes);

            // 1MB 상한(MinDiskCacheMegabytes보다 작게 직접 넣음)에 약 0.5MB 그림 셋: 가장 오래된 것부터 지워짐
            RenderTuning.DiskCacheMegabytes = 1;
            var big = new PixelImage(400, 330);
            var first = cache.Put(big)!;
            var second = cache.Put(big)!;
            var third = cache.Put(big)!;
            Assert.Null(cache.Take(first));
            Assert.NotNull(cache.Take(third));
            cache.Remove(second);
            Assert.Null(cache.Take(second));
            Assert.Equal(0, cache.Bytes);
        }
        finally
        {
            RenderTuning.DiskCacheMegabytes = before;
            cache.DeleteFolder();
        }
        Assert.False(Directory.Exists(folder));
    }

    [Theory]
    [InlineData(16, 64L << 30, 8)]
    [InlineData(8, 8L << 30, 4)]
    [InlineData(16, 4L << 30, 2)]
    [InlineData(2, 1L << 30, 1)]
    public void Automatic_workers_take_the_smaller_of_half_the_cores_and_one_per_2GB(int processors, long memory, int expected)
        => Assert.Equal(expected, RenderTuning.AutoWorkers(processors, memory));
}
