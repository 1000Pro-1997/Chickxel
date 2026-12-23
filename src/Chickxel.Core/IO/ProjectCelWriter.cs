using System.IO.Compression;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// 프로젝트 파일(<see cref="ProjectIO"/>)의 셀 PNG 쓰기. PNG는 여러 코어에서 묶음씩 만들고 ZIP에는 정한 차례대로 쓴다(파일 내용은 차례대로 만든 것과 같다).
/// 묶음만큼만 메모리에 둔다. 링크된 셀(같은 그림)은 한 번만 만들고 같은 바이트를 셀마다 쓴다. 빈 셀은 쓰지 않는다.
/// </summary>
internal static class ProjectCelWriter
{
    /// <param name="cels">(항목 이름, 그림) — 이 차례대로 쓴다.</param>
    /// <param name="stage">진행(단위: 셀 픽셀 — 쓰지 않은 빈 셀·링크된 셀도 셈).</param>
    public static void Write(ZipArchive zip, IReadOnlyList<(string Name, PixelImage Cel)> cels, WorkStage? stage)
    {
        var firstOf = new int[cels.Count];
        var seen = new Dictionary<PixelImage, int>(ReferenceEqualityComparer.Instance);
        var reused = new HashSet<int>();
        for (int i = 0; i < cels.Count; i++)
        {
            firstOf[i] = seen.TryAdd(cels[i].Cel, i) ? i : seen[cels[i].Cel];
            if (firstOf[i] != i) reused.Add(firstOf[i]);
        }
        var shared = new Dictionary<int, ReadOnlyMemory<byte>?>();
        int batch = Math.Max(1, Environment.ProcessorCount * 2);
        var encoded = new ReadOnlyMemory<byte>?[Math.Min(batch, cels.Count)];
        for (int start = 0; start < cels.Count; start += batch)
        {
            stage?.Cancellation.ThrowIfCancellationRequested();
            int count = Math.Min(batch, cels.Count - start), first = start;
            Parallel.For(0, count, i =>
            {
                var cel = cels[first + i].Cel;
                if (firstOf[first + i] == first + i) encoded[i] = Encode(cel, stage);
                else stage?.Step((long)cel.Width * cel.Height);
            });
            for (int i = 0; i < count; i++)
            {
                int index = first + i;
                var png = firstOf[index] == index ? encoded[i] : shared[firstOf[index]];
                if (reused.Contains(index)) shared[index] = png;
                if (png is { } bytes)
                {
                    // PNG는 이미 압축되어 있으므로 ZIP 압축은 하지 않는다.
                    var entry = zip.CreateEntry(cels[index].Name, CompressionLevel.NoCompression);
                    using var es = entry.Open();
                    es.Write(bytes.Span);
                }
                encoded[i] = null;
            }
        }
    }

    /// <summary>셀 PNG 바이트(복사하지 않고 쓴 버퍼의 앞부분). 빈 셀은 null(저장하지 않음).</summary>
    private static ReadOnlyMemory<byte>? Encode(PixelImage cel, WorkStage? stage)
    {
        if (cel.IsRegionEmpty(cel.Bounds))
        {
            stage?.Step((long)cel.Width * cel.Height);
            return null;
        }
        using var ms = new MemoryStream();
        PngIO.Save(cel, ms, stage);
        return ms.GetBuffer().AsMemory(0, (int)ms.Length);
    }
}
