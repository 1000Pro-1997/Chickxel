using System.Drawing;
using System.IO.Compression;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// Aseprite 읽기의 경계·악성 사례: 손으로 만든 바이트(아래 작은 작성기)로 잘린 파일, 과대 크기 선언, 과대 압축 해제, 모르는 덩어리, 옛 판 형식
/// (옛 팔레트·speed·덩어리 수 칸·raw 셀·불투명도 플래그·옛 타일셋), 틀린 링크, 한도를 본다. 실제 Aseprite가 만든 파일은 <see cref="AsepriteFixtureTests"/>.
/// </summary>
public class AsepriteReaderTests
{
    private static readonly Color32 Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255), None = Color32.Transparent;

    // ───────────── 작성기 ─────────────

    private sealed record FrameSpec(int Duration, params byte[][] Chunks)
    {
        /// <summary>옛 덩어리 수 칸(null = 실제 수)·새 칸(null = 실제 수).</summary>
        public int? OldCount { get; init; }
        public uint? NewCount { get; init; }
    }

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true)) write(w);
        return ms.ToArray();
    }

    private static void Text(BinaryWriter w, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        w.Write((ushort)bytes.Length);
        w.Write(bytes);
    }

    private static byte[] Chunk(int type, Action<BinaryWriter> body)
    {
        var data = Bytes(body);
        return Bytes(w =>
        {
            w.Write((uint)(data.Length + 6));
            w.Write((ushort)type);
            w.Write(data);
        });
    }

    private static byte[] BuildFile(int width, int height, int depth, uint flags, FrameSpec[] frames, int speed = 100, int? declaredFrames = null,
        int transparent = 0, int colors = 0)
        => Bytes(w =>
        {
            var body = Bytes(b =>
            {
                foreach (var f in frames)
                {
                    int size = 16 + f.Chunks.Sum(c => c.Length);
                    b.Write((uint)size);
                    b.Write((ushort)0xF1FA);
                    b.Write((ushort)(f.OldCount ?? f.Chunks.Length));
                    b.Write((ushort)f.Duration);
                    b.Write((ushort)0);
                    b.Write(f.NewCount ?? (uint)f.Chunks.Length);
                    foreach (var c in f.Chunks) b.Write(c);
                }
            });
            w.Write((uint)(128 + body.Length));
            w.Write((ushort)0xA5E0);
            w.Write((ushort)(declaredFrames ?? frames.Length));
            w.Write((ushort)width);
            w.Write((ushort)height);
            w.Write((ushort)depth);
            w.Write(flags);
            w.Write((ushort)speed);
            w.Write(0u);
            w.Write(0u);
            w.Write((byte)transparent);
            w.Write(new byte[3]);
            w.Write((ushort)colors);
            w.Write(new byte[128 - 34]);
            w.Write(body);
        });

    private static byte[] Layer(string name, int flags = 3, int type = 0, int level = 0, int blend = 0, int opacity = 255, uint? tileset = null)
        => Chunk(0x2004, w =>
        {
            w.Write((ushort)flags);
            w.Write((ushort)type);
            w.Write((ushort)level);
            w.Write((ushort)0);
            w.Write((ushort)0);
            w.Write((ushort)blend);
            w.Write((byte)opacity);
            w.Write(new byte[3]);
            Text(w, name);
            if (tileset is { } t) w.Write(t);
        });

    private static void CelHead(BinaryWriter w, int layer, int x, int y, int opacity, int type, int z)
    {
        w.Write((ushort)layer);
        w.Write((short)x);
        w.Write((short)y);
        w.Write((byte)opacity);
        w.Write((ushort)type);
        w.Write((short)z);
        w.Write(new byte[5]);
    }

    private static byte[] Zlib(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
        return ms.ToArray();
    }

    /// <summary>그림 셀: <paramref name="data"/>는 파일 픽셀 형식 그대로(<paramref name="compressed"/>면 zlib로 싸서, <paramref name="rawData"/>면 싸지 않고 그대로).</summary>
    private static byte[] Cel(int layer, int x, int y, int w, int h, byte[] data, int opacity = 255, bool compressed = true, int z = 0, bool rawData = false)
        => Chunk(0x2005, b =>
        {
            CelHead(b, layer, x, y, opacity, compressed ? 2 : 0, z);
            b.Write((ushort)w);
            b.Write((ushort)h);
            b.Write(compressed && !rawData ? Zlib(data) : data);
        });

    private static byte[] LinkCel(int layer, int x, int y, int frame, int opacity = 255)
        => Chunk(0x2005, b =>
        {
            CelHead(b, layer, x, y, opacity, 1, 0);
            b.Write((ushort)frame);
        });

    private static byte[] TilemapCel(int layer, int x, int y, int w, int h, uint[] tiles, int bits = 32)
        => Chunk(0x2005, b =>
        {
            CelHead(b, layer, x, y, 255, 3, 0);
            b.Write((ushort)w);
            b.Write((ushort)h);
            b.Write((ushort)bits);
            b.Write(0x1FFFFFFFu);
            b.Write(0x80000000u);
            b.Write(0x40000000u);
            b.Write(0x20000000u);
            b.Write(new byte[10]);
            b.Write(Zlib(Bytes(t =>
            {
                foreach (var v in tiles) t.Write(v);
            })));
        });

    private static byte[] Tileset(uint id, uint flags, int count, int tw, int th, byte[]? pixels, string name = "tiles")
        => Chunk(0x2023, w =>
        {
            w.Write(id);
            w.Write(flags);
            w.Write((uint)count);
            w.Write((ushort)tw);
            w.Write((ushort)th);
            w.Write((short)1);
            w.Write(new byte[14]);
            Text(w, name);
            if ((flags & 1) != 0)
            {
                w.Write(7u);
                w.Write(0u);
            }
            if ((flags & 2) != 0 && pixels is not null)
            {
                var z = Zlib(pixels);
                w.Write((uint)z.Length);
                w.Write(z);
            }
        });

    private static byte[] UserData(string? text = null, Color32? color = null, byte[]? properties = null)
        => Chunk(0x2020, w =>
        {
            w.Write((uint)((text is null ? 0 : 1) | (color is null ? 0 : 2) | (properties is null ? 0 : 4)));
            if (text is not null) Text(w, text);
            if (color is { } c) w.Write([c.R, c.G, c.B, c.A]);
            if (properties is not null) w.Write(properties);
        });

    private static byte[] Tags(params (int From, int To, int Direction, int Repeat, Color32 Color, string Name)[] tags)
        => Chunk(0x2018, w =>
        {
            w.Write((ushort)tags.Length);
            w.Write(new byte[8]);
            foreach (var t in tags)
            {
                w.Write((ushort)t.From);
                w.Write((ushort)t.To);
                w.Write((byte)t.Direction);
                w.Write((ushort)t.Repeat);
                w.Write(new byte[6]);
                w.Write([t.Color.R, t.Color.G, t.Color.B, 0]);
                Text(w, t.Name);
            }
        });

    /// <summary>새 팔레트 덩어리(0x2019): 0번 칸부터 <paramref name="colors"/>.</summary>
    private static byte[] PaletteChunk(params Color32[] colors)
        => Chunk(0x2019, w =>
        {
            w.Write((uint)colors.Length);
            w.Write(0u);
            w.Write((uint)(colors.Length - 1));
            w.Write(new byte[8]);
            foreach (var c in colors)
            {
                w.Write((ushort)0);
                w.Write([c.R, c.G, c.B, c.A]);
            }
        });

    /// <summary>슬라이스 덩어리(0x2022): 키마다 프레임과 영역 — <paramref name="center"/>(9-slice 가운데 칸)·<paramref name="pivot"/>을 주면 모든 키에 같은 값.</summary>
    private static byte[] Slice(string name, (int Frame, Rectangle Bounds)[] keys, Rectangle? center = null, Point? pivot = null)
        => Chunk(0x2022, w =>
        {
            static void Rect(BinaryWriter w, Rectangle r)
            {
                w.Write(r.X);
                w.Write(r.Y);
                w.Write((uint)r.Width);
                w.Write((uint)r.Height);
            }
            w.Write((uint)keys.Length);
            w.Write((uint)((center is null ? 0 : 1) | (pivot is null ? 0 : 2)));
            w.Write(0u);
            Text(w, name);
            foreach (var (frame, bounds) in keys)
            {
                w.Write((uint)frame);
                Rect(w, bounds);
                if (center is { } c) Rect(w, c);
                if (pivot is { } p)
                {
                    w.Write(p.X);
                    w.Write(p.Y);
                }
            }
        });

    private static byte[] Rgba(params Color32[] colors) => [.. colors.SelectMany(c => new[] { c.R, c.G, c.B, c.A })];

    private static AsepriteFile Read(byte[] file, int maxFrames = int.MaxValue) => AsepriteReader.Read(new MemoryStream(file), maxFrames);

    private static AsepriteImportResult Import(byte[] file) => AsepriteImport.ToProject(Read(file));

    /// <summary>레이어 하나 · 2×1 빨강·초록 셀 하나짜리 파일.</summary>
    private static byte[] Simple(bool compressed = true)
        => BuildFile(4, 3, 32, 1, [new FrameSpec(120, Layer("ink"), Cel(0, 1, 1, 2, 1, Rgba(Red, Green), compressed: compressed))]);

    // ───────────── 기본 ─────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Read_CompressedAndRawCels_GiveSamePixels(bool compressed)
    {
        var result = Import(Simple(compressed));
        var p = result.Project;
        Assert.Equal(new Size(4, 3), p.Size);
        Assert.Equal("ink", Assert.Single(p.Layers).Name);
        Assert.Equal(120, Assert.Single(p.Frames).DurationMs);
        var image = p.Flatten(0);
        Assert.Equal(Red, image[1, 1]);
        Assert.Equal(Green, image[2, 1]);
        Assert.Equal(2, image.Pixels.Count(c => c.A != 0));
        Assert.Empty(result.Warnings);
        Assert.Equal(compressed ? AsepriteCelKind.CompressedImage : AsepriteCelKind.Raw, result.Source.Frames[0].Cels[0].Kind);
    }

    [Fact]
    public void Read_NonSeekableStream_Works()
    {
        using var pipe = new DeflateStream(new MemoryStream(Deflate(Simple())), CompressionMode.Decompress);
        Assert.False(pipe.CanSeek);
        Assert.Equal(4, AsepriteReader.Read(pipe).Width);

        static byte[] Deflate(byte[] data)
        {
            using var ms = new MemoryStream();
            using (var d = new DeflateStream(ms, CompressionLevel.Fastest, leaveOpen: true)) d.Write(data);
            return ms.ToArray();
        }
    }

    [Fact]
    public void IsAseprite_ChecksMagic()
    {
        Assert.True(AsepriteReader.IsAseprite(Simple()));
        Assert.False(AsepriteReader.IsAseprite("GIF89a"u8));
        Assert.False(AsepriteReader.IsAseprite([1, 2, 3]));
    }

    // ───────────── 잘린 파일·틀린 머리 ─────────────

    [Fact]
    public void Read_EveryTruncation_IsInvalidData()
    {
        var file = BuildFile(4, 3, 32, 1,
        [
            new FrameSpec(100, Layer("a"), UserData("note"), Tags((0, 1, 0, 0, Red, "t")), Cel(0, 0, 0, 2, 1, Rgba(Red, Green))),
            new FrameSpec(100, LinkCel(0, 0, 0, 0)),
        ]);
        Assert.Equal(2, Read(file).Frames.Count);
        for (int length = 0; length < file.Length; length++)
            Assert.Throws<InvalidDataException>(() => Read(file[..length]));
    }

    [Theory]
    [InlineData(0, 3, 32)]
    [InlineData(4, 0, 32)]
    [InlineData(PixelImage.MaxSize + 1, 3, 32)]
    [InlineData(4, 65535, 32)]
    [InlineData(4, 3, 24)]
    [InlineData(4, 3, 0)]
    public void Read_BadCanvasOrDepth_IsInvalidData(int width, int height, int depth)
        => Assert.Throws<InvalidDataException>(() => Read(BuildFile(width, height, depth, 1, [new FrameSpec(100, Layer("a"))])));

    [Fact]
    public void Read_ZeroFrames_IsInvalidData()
        => Assert.Throws<InvalidDataException>(() => Read(BuildFile(4, 3, 32, 1, [])));

    [Fact]
    public void Read_NotAseprite_IsInvalidData()
    {
        var file = Simple();
        file[4] = 0;
        Assert.Throws<InvalidDataException>(() => Read(file));
        Assert.Throws<InvalidDataException>(() => Read([]));
    }

    [Fact]
    public void Read_MoreFramesDeclaredThanPresent_IsInvalidData()
        => Assert.Throws<InvalidDataException>(() => Read(BuildFile(4, 3, 32, 1, [new FrameSpec(100, Layer("a"))], declaredFrames: 3)));

    [Fact]
    public void Read_BadFrameMagic_IsInvalidData()
    {
        var file = Simple();
        file[128 + 4] = 0;
        Assert.Throws<InvalidDataException>(() => Read(file));
    }

    [Theory]
    [InlineData(0xFFFFFFF0u)] // 파일보다 큰 프레임: 그만큼 잡지 않고 끝내야 한다
    [InlineData(8u)]          // 프레임 머리보다 작은 길이
    public void Read_BadFrameSize_IsInvalidData(uint size)
    {
        var file = Simple();
        BitConverter.TryWriteBytes(file.AsSpan(128), size);
        Assert.Throws<InvalidDataException>(() => Read(file));
    }

    [Theory]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(5u)]
    [InlineData(0u)]
    public void Read_BadChunkSize_IsInvalidData(uint size)
    {
        var file = Simple();
        BitConverter.TryWriteBytes(file.AsSpan(128 + 16), size);
        Assert.Throws<InvalidDataException>(() => Read(file));
    }

    // ───────────── 과대 선언·과대 압축 해제 ─────────────

    [Fact]
    public void Read_HugeCelDeclaredOverTinyData_FailsWithoutAllocating()
    {
        // 16384×16384(1 GiB) 셀이라면서 압축 데이터는 몇 바이트: 그 크기를 만들 수 없으므로 잡기 전에 끝낸다.
        var file = BuildFile(8, 8, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, PixelImage.MaxSize, PixelImage.MaxSize, Rgba(Red)))]);
        long before = GC.GetTotalAllocatedBytes(precise: true);
        Assert.Throws<InvalidDataException>(() => Read(file));
        Assert.True(GC.GetTotalAllocatedBytes(precise: true) - before < 8 * 1024 * 1024);
    }

    [Fact]
    public void Read_CelLargerThanLimit_IsInvalidData()
        => Assert.Throws<InvalidDataException>(() => Read(BuildFile(8, 8, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, PixelImage.MaxSize + 1, 1, Rgba(Red)))])));

    [Fact]
    public void Read_CompressedDataShorterThanDeclared_IsInvalidData()
    {
        // 4×4라면서 2픽셀만 든 압축 데이터
        var file = BuildFile(8, 8, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, 4, 4, Rgba(Red, Green)))]);
        Assert.Throws<InvalidDataException>(() => Read(file));
    }

    [Fact]
    public void Read_CorruptZlib_IsInvalidData()
    {
        var garbage = Enumerable.Range(0, 64).Select(i => (byte)(i * 37 + 11)).ToArray();
        var file = BuildFile(8, 8, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, 2, 2, garbage, rawData: true))]);
        Assert.Throws<InvalidDataException>(() => Read(file));
    }

    [Fact]
    public void Read_RawCelShorterThanDeclared_IsInvalidData()
        => Assert.Throws<InvalidDataException>(() => Read(BuildFile(8, 8, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, 4, 4, Rgba(Red), compressed: false))])));

    [Fact]
    public void Read_ExtraCompressedData_IsIgnored()
    {
        // 선언보다 많이 풀리는 데이터는 선언한 만큼만 읽는다.
        var file = BuildFile(8, 8, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, 1, 1, Rgba(Red, Green, Blue)))]);
        Assert.Equal(4, Read(file).Frames[0].Cels[0].Pixels!.Length);
    }

    [Fact]
    public void Read_TilesetDeclaringAbsurdTileCount_FailsWithoutAllocating()
    {
        var file = BuildFile(8, 8, 32, 1, [new FrameSpec(100, Tileset(0, 2 | 4, int.MaxValue, 4096, 4096, Rgba(Red)))]);
        long before = GC.GetTotalAllocatedBytes(precise: true);
        Assert.Throws<InvalidDataException>(() => Read(file));
        Assert.True(GC.GetTotalAllocatedBytes(precise: true) - before < 8 * 1024 * 1024);
    }

    [Fact]
    public void Import_SmallCelsOnHugeCanvas_FailBeforeAllocatingCanvasCels()
    {
        // 가장 큰 캔버스에 1픽셀 셀이 프레임마다: 일반 레이어 셀은 캔버스 크기라 그대로 옮기면 프레임마다 1 GiB다.
        var frames = Enumerable.Range(0, 3).Select(f => f == 0
            ? new FrameSpec(100, Layer("a"), Cel(0, f, 0, 1, 1, Rgba(Red)))
            : new FrameSpec(100, Cel(0, f, 0, 1, 1, Rgba(Red)))).ToArray();
        var file = Read(BuildFile(PixelImage.MaxSize, PixelImage.MaxSize, 32, 1, frames));
        long before = GC.GetTotalAllocatedBytes(precise: true);
        Assert.Throws<InvalidDataException>(() => AsepriteImport.ToProject(file));
        Assert.True(GC.GetTotalAllocatedBytes(precise: true) - before < 8 * 1024 * 1024);
    }

    [Fact]
    public void Import_TilemapExpandingPastLimit_IsInvalidData()
    {
        // 타일 3000×1칸 × 타일 8px = 24000px
        var tiles = new uint[3000];
        Array.Fill(tiles, 1u);
        var file = BuildFile(8, 8, 32, 1, [new FrameSpec(100, Tileset(0, 2 | 4, 2, 8, 8, new byte[8 * 16 * 4]), Layer("map", type: 2, tileset: 0), TilemapCel(0, 0, 0, 3000, 1, tiles))]);
        Assert.Throws<InvalidDataException>(() => Import(file));
    }

    [Fact]
    public void Read_TooManyLayers_IsInvalidData()
    {
        var chunks = Enumerable.Range(0, AsepriteReader.MaxLayers + 1).Select(i => Layer("l")).ToArray();
        Assert.Throws<InvalidDataException>(() => Read(BuildFile(4, 4, 32, 1, [new FrameSpec(100, chunks) { OldCount = 0xFFFF }])));
    }

    [Fact]
    public void Read_GroupsNestedTooDeep_IsInvalidData()
    {
        var chunks = Enumerable.Range(0, AsepriteReader.MaxGroupDepth + 2).Select(i => Layer("g", type: 1, level: i)).ToArray();
        Assert.Throws<InvalidDataException>(() => Read(BuildFile(4, 4, 32, 1, [new FrameSpec(100, chunks)])));
    }

    [Fact]
    public void Read_PaletteDeclaringTooManyColors_IsInvalidData()
    {
        var palette = Chunk(0x2019, w =>
        {
            w.Write(0x00FFFFFFu);
            w.Write(0u);
            w.Write(0u);
            w.Write(new byte[8]);
            w.Write(new byte[6]);
        });
        Assert.Throws<InvalidDataException>(() => Read(BuildFile(4, 4, 8, 1, [new FrameSpec(100, palette)])));
    }

    // ───────────── 모르는 덩어리·옛 판 ─────────────

    [Fact]
    public void Read_UnknownMaskAndPathChunks_AreSkipped()
    {
        var file = BuildFile(4, 3, 32, 1,
        [
            new FrameSpec(100,
                Chunk(0x7777, w => w.Write(new byte[13])),
                Layer("ink"),
                Chunk(0x2016, w => w.Write(new byte[20])),
                Chunk(0x2017, _ => { }),
                Chunk(0x7777, _ => { }),
                Chunk(0x7778, w => w.Write(0xDEADBEEFu)),
                Cel(0, 0, 0, 1, 1, Rgba(Blue))),
        ]);
        var read = Read(file);
        Assert.Equal([0x7777, 0x7778], read.UnknownChunkTypes);
        Assert.Equal(Blue, AsepriteImport.ToProject(read).Project.Flatten(0)[0, 0]);
    }

    [Fact]
    public void Read_OldFile_UsesSpeedOldChunkCountAndIgnoresLayerOpacity()
    {
        // 머리 플래그 0(레이어 불투명도 칸이 유효하지 않음), 프레임 길이 0(머리의 speed), 새 덩어리 수 칸 0(옛 칸), 색 수 0(256)
        var file = BuildFile(2, 1, 32, 0,
        [
            new FrameSpec(0, Layer("old", opacity: 0), Cel(0, 0, 0, 1, 1, Rgba(Red), compressed: false)) { NewCount = 0 },
            new FrameSpec(40) { NewCount = 0 },
        ], speed: 70);
        var read = Read(file);
        Assert.Equal(256, read.ColorCount);
        Assert.Equal(255, read.Layers[0].Opacity);
        Assert.Equal([70, 40], read.Frames.Select(f => f.DurationMs));
        Assert.Equal(Red, AsepriteImport.ToProject(read).Project.Flatten(0)[0, 0]);
    }

    [Fact]
    public void Read_NewChunkCountIsUsedWhenOldFieldIsFull()
    {
        // 옛 칸 0xFFFF + 새 칸이 더 크면 새 칸: 여기서는 실제 덩어리가 프레임 길이에서 끝나므로 선언이 더 커도 프레임 안의 것만 읽는다.
        var file = BuildFile(2, 1, 32, 1, [new FrameSpec(100, Layer("a"), Layer("b"), Layer("c")) { OldCount = 0xFFFF, NewCount = 70000 }]);
        Assert.Equal(3, Read(file).Layers.Count);
        // 덩어리 수가 실제보다 적으면 그만큼만 읽는다.
        file = BuildFile(2, 1, 32, 1, [new FrameSpec(100, Layer("a"), Layer("b"), Layer("c")) { OldCount = 2, NewCount = 2 }]);
        Assert.Equal(2, Read(file).Layers.Count);
    }

    [Fact]
    public void Read_OldPaletteChunks_FillIndexedColors()
    {
        // 0x0004: 묶음 둘(건너뛰기 1·색 2, 건너뛰기 2·색 1) — 건너뛰기는 묶음 시작 번호에 쌓인다(Aseprite와 같음).
        var color2 = Chunk(0x0004, w =>
        {
            w.Write((ushort)2);
            w.Write([1, 2, 10, 20, 30, 40, 50, 60]);
            w.Write([2, 1, 70, 80, 90]);
        });
        // 11(0~63 값): 63 → 255, 32 → 130
        var color = Chunk(0x000B, w =>
        {
            w.Write((ushort)1);
            w.Write([0, 1, 63, 32, 0]);
        });
        var file = BuildFile(4, 1, 8, 1, [new FrameSpec(100, color2, color, Layer("i"), Cel(0, 0, 0, 4, 1, [0, 1, 3, 9]))], transparent: 2);
        var read = Read(file);
        Assert.Equal(AsepriteColorMode.Indexed, read.ColorMode);
        Assert.Equal(4, read.Palette.Count);
        Assert.Equal(new Color32(255, 130, 0), read.Palette[0]);
        Assert.Equal(new Color32(10, 20, 30), read.Palette[1]);
        Assert.Equal(new Color32(40, 50, 60), read.Palette[2]);
        Assert.Equal(new Color32(70, 80, 90), read.Palette[3]);
        var image = AsepriteImport.ToProject(read).Project.Flatten(0);
        // 팔레트에 없는 번호(9)는 투명
        Assert.Equal([new Color32(255, 130, 0), new Color32(10, 20, 30), new Color32(70, 80, 90), None], image.Pixels);
    }

    [Fact]
    public void Read_NewPaletteChunk_WinsOverOldOnes()
    {
        var old = Chunk(0x0004, w =>
        {
            w.Write((ushort)1);
            w.Write([0, 1, 1, 1, 1]);
        });
        var palette = Chunk(0x2019, w =>
        {
            w.Write(2u);
            w.Write(0u);
            w.Write(1u);
            w.Write(new byte[8]);
            w.Write((ushort)0);
            w.Write([9, 8, 7, 255]);
            w.Write((ushort)1);
            w.Write([200, 100, 50, 128]);
            Text(w, "skin");
        });
        var read = Read(BuildFile(2, 1, 8, 1, [new FrameSpec(100, palette, old), new FrameSpec(100, old)]));
        Assert.Equal([new Color32(9, 8, 7), new Color32(200, 100, 50, 128)], read.Palette);
        Assert.Equal("skin", read.PaletteNames[1]);
        Assert.Same(read.Frames[0].Palette, read.Frames[1].Palette);
    }

    [Fact]
    public void Read_PaletteChangeInLaterFrame_AppliesFromThatFrame()
    {
        static byte[] Palette(byte red) => Chunk(0x2019, w =>
        {
            w.Write(2u);
            w.Write(1u);
            w.Write(1u);
            w.Write(new byte[8]);
            w.Write((ushort)0);
            w.Write([red, 0, 0, 255]);
        });
        var file = BuildFile(1, 1, 8, 1,
        [
            new FrameSpec(100, Palette(100), Layer("i"), Cel(0, 0, 0, 1, 1, [1])),
            new FrameSpec(100, Palette(200), LinkCel(0, 0, 0, 0)),
        ], transparent: 0);
        var result = Import(file);
        var p = result.Project;
        Assert.Equal(new Color32(100, 0, 0), p.Flatten(0)[0, 0]);
        // 링크 셀이어도 팔레트가 바뀐 프레임은 그 프레임의 색으로 따로 그린다.
        Assert.Equal(new Color32(200, 0, 0), p.Flatten(1)[0, 0]);
        Assert.False(p.IsCelLinked(0, 1));
        // 프레임마다 팔레트가 바뀌는 파일은 문서 팔레트 하나에 담을 수 없어 RGBA 문서로 둔다
        Assert.False(p.IsIndexed);
        Assert.Empty(p.Palette);
        Assert.Equal([CoreStrings.FormatAseprite_Warn_Indexed(count: 2)], result.Warnings);
    }

    [Fact]
    public void Read_Grayscale_BecomesGrayRgba()
    {
        var file = BuildFile(2, 1, 16, 1, [new FrameSpec(100, Layer("g"), Cel(0, 0, 0, 2, 1, [200, 255, 90, 128]))]);
        Assert.Equal([new Color32(200, 200, 200), new Color32(90, 90, 90, 128)], Import(file).Project.Flatten(0).Pixels);
    }

    // ───────────── 레이어 ─────────────

    [Fact]
    public void Import_GroupOpacityNeedsHeaderFlag()
    {
        byte[][] chunks = [Layer("g", type: 1, opacity: 100, blend: 1), Layer("child", level: 1, opacity: 200)];
        var without = Read(BuildFile(2, 2, 32, 1, [new FrameSpec(100, chunks)]));
        Assert.Equal(255, without.Layers[0].Opacity);
        Assert.Equal(AsepriteBlendMode.Normal, without.Layers[0].BlendMode);
        Assert.Equal(200, without.Layers[1].Opacity);
        var with = Read(BuildFile(2, 2, 32, 1 | 2, [new FrameSpec(100, chunks)]));
        Assert.Equal(100, with.Layers[0].Opacity);
        Assert.Equal(AsepriteBlendMode.Multiply, with.Layers[0].BlendMode);
        Assert.Equal(1, with.Layers[0].BlendModeValue);
        var project = AsepriteImport.ToProject(with).Project;
        Assert.Equal(100, project.Layers.Single(l => l.Name == "g").Opacity);
        Assert.Equal(LayerBlendMode.Multiply, project.Layers.Single(l => l.Name == "g").BlendMode);
        Assert.Equal(LayerBlendMode.Normal, AsepriteImport.ToProject(without).Project.Layers.Single(l => l.Name == "g").BlendMode);
    }

    [Fact]
    public void Import_ChildLevels_BuildTheTree()
    {
        // a / g1 { b, g2 { c }, d } / e — 수준이 한 번에 둘 내려가도(c → e) 맞는 조상으로 돌아간다
        var file = BuildFile(2, 2, 32, 1,
        [
            new FrameSpec(100, Layer("a"), Layer("g1", type: 1), Layer("b", level: 1), Layer("g2", type: 1, level: 1), Layer("c", level: 2),
                Layer("d", level: 1), Layer("g3", type: 1), Layer("g4", type: 1, level: 1), Layer("f", level: 2), Layer("e")),
        ]);
        var result = Import(file);
        var p = result.Project;
        string? Parent(string name) => p.Layers.Single(l => l.Name == name).Parent?.Name;
        Assert.Null(Parent("a"));
        Assert.Null(Parent("g1"));
        Assert.Equal("g1", Parent("b"));
        Assert.Equal("g1", Parent("g2"));
        Assert.Equal("g2", Parent("c"));
        Assert.Equal("g1", Parent("d"));
        Assert.Equal("g4", Parent("f"));
        Assert.Null(Parent("e"));
        // 목록: 자손은 부모 바로 아래, 형제는 파일 차례
        Assert.Equal(["a", "b", "c", "g2", "d", "g1", "f", "g4", "g3", "e"], p.Layers.Select(l => l.Name));
        // 그리는 차례는 Aseprite의 파일 차례에서 그룹만 뺀 것과 같다
        Assert.Equal(["a", "b", "c", "d", "f", "e"], p.DrawOrder().Where(l => !p.HasChildren(l)).Select(l => l.Name));
        Assert.Same(p.Layers.Single(l => l.Name == "c"), result.Layers[4]);
    }

    [Fact]
    public void Import_ChildOfNonGroup_BecomesSibling()
    {
        // 그룹이 아닌 레이어보다 깊은 수준: 그 레이어의 형제로 둔다(망가진 파일)
        var p = Import(BuildFile(2, 2, 32, 1, [new FrameSpec(100, Layer("a"), Layer("b", level: 3))])).Project;
        Assert.All(p.Layers, l => Assert.Null(l.Parent));
    }

    [Fact]
    public void Import_ReferenceBackgroundHiddenAndLockedFlags()
    {
        var file = BuildFile(2, 1, 8, 1,
        [
            new FrameSpec(100,
                Chunk(0x2019, w =>
                {
                    w.Write(2u);
                    w.Write(0u);
                    w.Write(1u);
                    w.Write(new byte[8]);
                    w.Write((ushort)0);
                    w.Write([10, 10, 10, 255]);
                    w.Write((ushort)0);
                    w.Write([20, 20, 20, 255]);
                }),
                Layer("bg", flags: 1 | 2 | 8, opacity: 50, blend: 3), Layer("ref", flags: 1 | 2 | 64), Layer("hidden", flags: 2), Layer("locked", flags: 1),
                Cel(0, 0, 0, 2, 1, [0, 1]), Cel(1, 0, 0, 2, 1, [1, 1]), Cel(2, 0, 0, 2, 1, [0, 1])),
        ], transparent: 0);
        var result = Import(file);
        var p = result.Project;
        Assert.Equal(["bg", "hidden", "locked"], p.Layers.Select(l => l.Name));
        Assert.Null(result.Layers[1]);
        // 배경 레이어: 투명 번호도 색, 불투명도·블렌드 모드 없음
        Assert.True(result.Source.Layers[0].Background);
        Assert.Equal(255, p.Layers[0].Opacity);
        Assert.Equal(AsepriteBlendMode.Normal, result.Source.Layers[0].BlendMode);
        Assert.Equal([new Color32(10, 10, 10), new Color32(20, 20, 20)], p.Flatten(0).Pixels);
        Assert.False(p.Layers[1].Visible);
        Assert.True(p.Layers[2].Locked);
        // 숨긴 레이어의 그림도 가져온다(투명 번호 0은 투명)
        Assert.Equal([None, new Color32(20, 20, 20)], p.GetCel(1, 0)!.Pixels);
        // 인덱스 색 파일 → 인덱스 문서(문서 팔레트 = 파일 팔레트)
        Assert.True(p.IsIndexed);
        Assert.Equal([new Color32(10, 10, 10), new Color32(20, 20, 20)], p.Palette);
        Assert.Equal([CoreStrings.FormatAseprite_Warn_ReferenceLayers(count: 1)], result.Warnings);
    }

    [Fact]
    public void Import_DuplicateAndEmptyLayerNames_BecomeUnique()
    {
        var p = Import(BuildFile(2, 2, 32, 1, [new FrameSpec(100, Layer("ink"), Layer("ink"), Layer(""), Layer("ink"))])).Project;
        Assert.Equal(4, p.Layers.Select(l => l.Name).Distinct().Count());
        Assert.All(p.Layers, l => Assert.NotEqual("", l.Name));
    }

    [Fact]
    public void Import_UnknownLayerTypeAndCelsOnMissingLayers_AreSkippedWithWarning()
    {
        var file = BuildFile(2, 1, 32, 1,
        [
            new FrameSpec(100, Layer("future", type: 9), Layer("ink"), Cel(0, 0, 0, 1, 1, Rgba(Red)), Cel(1, 0, 0, 1, 1, Rgba(Green)), Cel(7, 0, 0, 1, 1, Rgba(Blue))),
        ]);
        var result = Import(file);
        Assert.Equal("ink", Assert.Single(result.Project.Layers).Name);
        Assert.Equal(Green, result.Project.Flatten(0)[0, 0]);
        Assert.Equal(2, result.Source.SkippedCels);
        Assert.Single(result.Warnings);
    }

    // ───────────── 셀 ─────────────

    [Fact]
    public void Import_CelOpacity_MultipliesAlpha()
    {
        var file = BuildFile(2, 1, 32, 1, [new FrameSpec(100, Layer("a"), Cel(0, 0, 0, 2, 1, Rgba(Red, new Color32(0, 0, 255, 100)), opacity: 128))]);
        var cel = Import(file).Project.GetCel(0, 0)!;
        Assert.Equal(new Color32(255, 0, 0, 128), cel[0, 0]);
        Assert.Equal(new Color32(0, 0, 255, 50), cel[1, 0]);
    }

    [Fact]
    public void Import_CelsOutsideCanvas_KeepOverflow()
    {
        var file = BuildFile(2, 2, 32, 1,
        [
            new FrameSpec(100, Layer("a"), Cel(0, -1, -1, 2, 2, Rgba(Red, Green, Blue, Red))),
            new FrameSpec(100, Cel(0, 5, 5, 1, 1, Rgba(Green))),
        ]);
        var p = Import(file).Project;
        // 캔버스 안에는 오른쪽 아래 픽셀만
        Assert.Equal(Red, p.Flatten(0)[0, 0]);
        Assert.Equal(1, p.Flatten(0).Pixels.Count(c => c.A != 0));
        var (image, origin) = p.GetFullCel(0, 0);
        Assert.Equal(new Point(-1, -1), origin);
        Assert.Equal(Red, image[0, 0]);
        Assert.Equal(Green, image[1, 0]);
        Assert.Equal(Blue, image[0, 1]);
        // 완전히 밖에 있는 셀: 캔버스 안 셀은 없고 캔버스 밖 그림만
        Assert.True(p.IsCelEmpty(0, 1));
        Assert.Equal(new Point(5, 5), p.GetCelOverflow(0, 1)!.Value.Origin);
    }

    [Fact]
    public void Import_Links_ShareOneDrawing()
    {
        var file = BuildFile(2, 1, 32, 1,
        [
            new FrameSpec(100, Layer("a"), Cel(0, 0, 0, 1, 1, Rgba(Red))),
            new FrameSpec(100, LinkCel(0, 0, 0, 0)),
            new FrameSpec(100, LinkCel(0, 0, 0, 1)),        // 링크를 가리키는 링크
            new FrameSpec(100, LinkCel(0, 1, 0, 0)),        // 자리가 다른 링크(옛 베타): 따로 그린다
            new FrameSpec(100, LinkCel(0, 0, 0, 0, opacity: 128)),
        ]);
        var result = Import(file);
        var p = result.Project;
        Assert.Equal([0, 1, 2], p.LinkedFrames(0, 0));
        Assert.Same(p.GetCel(0, 0), p.GetCel(0, 2));
        Assert.False(p.IsCelLinked(0, 3));
        Assert.Equal(Red, p.Flatten(3)[1, 0]);
        Assert.Equal(new Color32(255, 0, 0, 128), p.Flatten(4)[0, 0]);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Import_BrokenLinks_AreLeftEmptyWithWarning()
    {
        var file = BuildFile(2, 1, 32, 1,
        [
            new FrameSpec(100, Layer("a"), Layer("b"), LinkCel(0, 0, 0, 0), Cel(1, 0, 0, 1, 1, Rgba(Red))), // 자기 자신
            new FrameSpec(100, LinkCel(0, 0, 0, 3)),                                                           // 뒤 프레임
            new FrameSpec(100, LinkCel(0, 0, 0, 999)),                                                         // 범위 밖
            new FrameSpec(100, LinkCel(0, 0, 0, 1), Cel(1, 1, 0, 1, 1, Rgba(Green))),                          // 비어 있는 칸(끊긴 링크)을 가리킴
        ]);
        var result = Import(file);
        var p = result.Project;
        for (int f = 0; f < 4; f++) Assert.True(p.IsCelEmpty(0, f));
        Assert.Equal(Red, p.Flatten(0)[0, 0]);
        Assert.Equal(Green, p.Flatten(3)[1, 0]);
        Assert.Contains(result.Warnings, w => w.Contains('4'));
    }

    [Fact]
    public void Import_ZIndex_IsReportedNotApplied()
    {
        var file = BuildFile(1, 1, 32, 1,
        [
            new FrameSpec(100, Layer("a"), Layer("b"), Cel(0, 0, 0, 1, 1, Rgba(Red), z: 1), Cel(1, 0, 0, 1, 1, Rgba(Green))),
        ]);
        var result = Import(file);
        Assert.Equal(1, result.Source.Frames[0].Cels[0].ZIndex);
        Assert.Equal(Green, result.Project.Flatten(0)[0, 0]);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void Read_CelExtra_GivesPreciseBounds()
    {
        var extra = Chunk(0x2006, w =>
        {
            w.Write(1u);
            w.Write(3 << 15);        // 1.5
            w.Write(-(1 << 16));     // -1
            w.Write(10 << 16);
            w.Write(5 << 16);
            w.Write(new byte[16]);
        });
        var read = Read(BuildFile(4, 4, 32, 1, [new FrameSpec(100, Layer("ref", flags: 67), Cel(0, 0, 0, 1, 1, Rgba(Red)), extra)]));
        Assert.Equal(new RectangleF(1.5f, -1, 10, 5), read.Frames[0].Cels[0].PreciseBounds);
    }

    // ───────────── 태그·사용자 데이터·슬라이스 ─────────────

    [Fact]
    public void Import_Tags_MapDirectionRepeatAndColor()
    {
        FrameSpec[] frames =
        [
            new FrameSpec(100, Layer("a"),
                Tags((0, 1, 0, 0, None, "idle"), (1, 2, 1, 1, Red, "back"), (0, 3, 2, 5, Green, "sway"), (2, 3, 3, 0, Blue, "sway"), (3, 9, 7, 0, None, ""), (8, 9, 0, 0, None, "late")),
                UserData(color: new Color32(1, 2, 3, 200)), UserData("second"), UserData()),
            new FrameSpec(100), new FrameSpec(100), new FrameSpec(100),
        ];
        var result = Import(BuildFile(1, 1, 32, 1, frames));
        var tags = result.Project.Tags;
        Assert.Equal(["idle", "back", "sway", "sway_1", "tag"], tags.Select(t => t.Name));
        Assert.Equal([TagDirection.Forward, TagDirection.Reverse, TagDirection.PingPong, TagDirection.PingPong, TagDirection.Forward], tags.Select(t => t.Direction));
        Assert.Equal([true, false, false, true, true], tags.Select(t => t.Loop));
        Assert.Equal([(0, 1), (1, 2), (0, 3), (2, 3), (3, 3)], tags.Select(t => (t.From, t.To)));
        // 사용자 데이터의 색(새 방식)이 태그 덩어리의 색보다 먼저, 알파는 255로. 색 없는(검정) 태그는 차례 색.
        Assert.Equal(new Color32(1, 2, 3), tags[0].Color);
        Assert.Equal(Red, tags[1].Color);
        Assert.Equal(AnimationTag.DefaultColors[4 % AnimationTag.DefaultColors.Count], tags[4].Color);
        // 사용자 데이터는 태그 차례대로 붙는다
        Assert.Equal("second", result.Source.Tags[1].UserData!.Text);
        Assert.NotNull(result.Source.Tags[2].UserData);
        Assert.Null(result.Source.Tags[3].UserData);
        Assert.Equal(AsepriteTagDirection.PingPongReverse, result.Source.Tags[3].Direction);
        Assert.Equal(5, result.Source.Tags[2].Repeat);
        // 태그의 글은 태그의 사용자 데이터로(색은 태그 색으로) 옮겨진다
        Assert.Equal(["", "second", "", "", ""], tags.Select(t => t.UserData));
        // 왕복 역방향 · 되풀이 횟수
        Assert.Equal(2, result.Warnings.Count);
    }

    [Fact]
    public void Read_UserData_AttachesToThePreviousObjectAndSkipsProperties()
    {
        // 속성 표: 길이 칸(자신 포함) 뒤는 읽지 않는다 — 덩어리 끝까지 쓰레기여도 다음 덩어리는 제대로 읽힌다.
        var properties = Bytes(w =>
        {
            w.Write(0xFFFFFFFFu);
            w.Write(0xFFFFFFFFu);
            w.Write(new byte[9]);
        });
        var slice = Chunk(0x2022, w =>
        {
            w.Write(2u);
            w.Write(3u);
            w.Write(0u);
            Text(w, "hit");
            foreach (var (frame, x) in new[] { (0u, -3), (2u, 4) })
            {
                w.Write(frame);
                w.Write(x);
                w.Write(1);
                w.Write(8u);
                w.Write(6u);
                w.Write(1);
                w.Write(2);
                w.Write(3u);
                w.Write(4u);
                w.Write(-5);
                w.Write(7);
            }
        });
        var file = BuildFile(4, 4, 32, 1,
        [
            new FrameSpec(100, UserData("sprite", Blue), Layer("a"), UserData("layer", properties: properties), Layer("b"), Cel(0, 0, 0, 1, 1, Rgba(Red)),
                UserData("cel"), Cel(1, 0, 0, 1, 1, Rgba(Red)), slice, UserData("slice", Green)),
        ]);
        var read = Read(file);
        Assert.Equal(new AsepriteUserData("sprite", Blue, false), read.UserData);
        Assert.Equal(new AsepriteUserData("layer", null, true), read.Layers[0].UserData);
        Assert.Null(read.Layers[1].UserData);
        Assert.Equal("cel", read.Frames[0].Cels[0].UserData!.Text);
        Assert.Null(read.Frames[0].Cels[1].UserData);
        var s = Assert.Single(read.Slices);
        Assert.Equal(new AsepriteUserData("slice", Green, false), s.UserData);
        Assert.True(s.IsNinePatch);
        Assert.True(s.HasPivot);
        Assert.Equal(
        [
            new AsepriteSliceKey(0, new Rectangle(-3, 1, 8, 6), new Rectangle(1, 2, 3, 4), new Point(-5, 7)),
            new AsepriteSliceKey(2, new Rectangle(4, 1, 8, 6), new Rectangle(1, 2, 3, 4), new Point(-5, 7)),
        ], s.Keys);
    }

    [Fact]
    public void Read_SliceWithoutCenterOrPivot_AndOldSlicesChunk()
    {
        static void Body(BinaryWriter w, string name)
        {
            w.Write(1u);
            w.Write(0u);
            w.Write(0u);
            Text(w, name);
            w.Write(0u);
            w.Write(1);
            w.Write(2);
            w.Write(3u);
            w.Write(4u);
        }
        var old = Chunk(0x2021, w =>
        {
            w.Write(2u);
            w.Write(new byte[8]);
            Body(w, "a");
            Body(w, "b");
        });
        var read = Read(BuildFile(4, 4, 32, 1, [new FrameSpec(100, old, Chunk(0x2022, w => Body(w, "c")))]));
        Assert.Equal(["a", "b", "c"], read.Slices.Select(s => s.Name));
        Assert.All(read.Slices, s => Assert.Equal(new AsepriteSliceKey(0, new Rectangle(1, 2, 3, 4), null, null), Assert.Single(s.Keys)));
    }

    [Fact]
    public void Read_ColorProfileAndExternalFiles()
    {
        var profile = Chunk(0x2007, w =>
        {
            w.Write((ushort)2);
            w.Write((ushort)1);
            w.Write(1 << 16);
            w.Write(new byte[8]);
            w.Write(5u);
            w.Write(new byte[5]);
        });
        var external = Chunk(0x2008, w =>
        {
            w.Write(1u);
            w.Write(new byte[8]);
            w.Write(7u);
            w.Write((byte)1);
            w.Write(new byte[7]);
            Text(w, "tiles.aseprite");
        });
        var result = Import(BuildFile(4, 4, 32, 1, [new FrameSpec(100, external, profile, Layer("a"))]));
        Assert.Equal(new AsepriteColorProfile(2, 1.0, 5), result.Source.ColorProfile);
        Assert.Equal(new AsepriteExternalFile(7, 1, "tiles.aseprite"), Assert.Single(result.Source.ExternalFiles));
        Assert.Single(result.Warnings);
    }

    // ───────────── 블렌드 모드 · 인덱스 색 · 영역 · 사용자 데이터를 문서로 ─────────────

    [Fact]
    public void Import_BlendModes_MapToLayerBlendModes_AndUnknownValuesBecomeNormalWithWarning()
    {
        // 파일 값 0~18(문서의 열거형과 값 차례가 다르다 — 이름으로 대응), 99 = 모르는 값. 배경 레이어(플래그 8)의 값은 쓰이지 않는다.
        var modes = Enum.GetValues<AsepriteBlendMode>();
        byte[][] chunks = [Layer("bg", flags: 1 | 2 | 8, blend: 99), .. modes.Select(m => Layer(m.ToString(), blend: (int)m)), Layer("new", blend: 99)];
        var result = Import(BuildFile(2, 2, 32, 1, [new FrameSpec(100, chunks)]));
        var layers = result.Project.Layers;
        Assert.Equal(19, modes.Length);
        Assert.Equal(LayerBlendMode.Normal, layers[0].BlendMode);
        Assert.Equal(modes.Select(m => Enum.Parse<LayerBlendMode>(m.ToString())), layers.Skip(1).Take(19).Select(l => l.BlendMode));
        Assert.Equal(LayerBlendMode.Addition, layers.Single(l => l.Name == "Addition").BlendMode);
        Assert.Equal(LayerBlendMode.Hue, layers.Single(l => l.Name == "Hue").BlendMode);
        Assert.Equal(LayerBlendMode.Normal, layers[^1].BlendMode);
        Assert.Equal([CoreStrings.FormatAseprite_Warn_BlendModes(count: 1, names: "new")], result.Warnings);
    }

    [Fact]
    public void Import_GroupBlendAndOpacity_ApplyToTheWholeGroup()
    {
        // 그룹을 따로 합치는 파일(머리 플래그 2): 그룹 g(곱하기, 불투명도 128) 안의 빨강이 그룹째 아래 바탕과 섞인다.
        byte[][] chunks =
        [
            Layer("base"), Layer("g", type: 1, blend: 1, opacity: 128), Layer("child", level: 1),
            Cel(0, 0, 0, 1, 1, Rgba(new Color32(200, 100, 50))), Cel(2, 0, 0, 1, 1, Rgba(Red)),
        ];
        var result = Import(BuildFile(1, 1, 32, 1 | 2, [new FrameSpec(100, chunks)]));
        var g = result.Project.Layers.Single(l => l.Name == "g");
        Assert.Equal((LayerBlendMode.Multiply, (byte)128), (g.BlendMode, g.Opacity));
        Assert.Empty(result.Warnings);
        // 곱하기 결과 (200, 0, 0)을 불투명도 128/255로 바탕 (200, 100, 50)에 섞은 값
        var c = result.Project.Flatten(0)[0, 0];
        Assert.Equal((200, 255), (c.R, c.A));
        Assert.InRange(c.G, 49, 51);
        Assert.InRange(c.B, 24, 26);
        // 플래그가 없는 파일(Aseprite 1.3.18까지)은 그룹의 값을 쓰지 않는다: 빨강이 그대로 덮는다
        var plain = Import(BuildFile(1, 1, 32, 1, [new FrameSpec(100, chunks)]));
        Assert.Equal((LayerBlendMode.Normal, (byte)255), (plain.Project.Layers.Single(l => l.Name == "g").BlendMode, plain.Project.Layers.Single(l => l.Name == "g").Opacity));
        Assert.Equal(Red, plain.Project.Flatten(0)[0, 0]);
    }

    [Fact]
    public void Import_BlendLayerInsidePlainGroup_IsReportedOnlyWhenTheFileCompositesGroups()
    {
        // Aseprite(플래그 2)는 그룹마다 따로 합친다. 문서의 부모 레이어는 불투명도·블렌드 모드가 있을 때만 따로 합치므로
        // 보통 그룹 g 안의 glow는 그룹 밖과도 섞이고(알림), 불투명도 100인 dim 안의 inner는 Aseprite처럼 그룹 안에서만 섞인다.
        byte[][] chunks = [Layer("g", type: 1), Layer("glow", level: 1, blend: 2), Layer("dim", type: 1, level: 1, opacity: 100), Layer("inner", level: 2, blend: 1)];
        Assert.Equal([CoreStrings.FormatAseprite_Warn_GroupBlending(names: "glow")], Import(BuildFile(2, 2, 32, 1 | 2, [new FrameSpec(100, chunks)])).Warnings);
        Assert.Empty(Import(BuildFile(2, 2, 32, 1, [new FrameSpec(100, chunks)])).Warnings);
    }

    [Fact]
    public void Import_Indexed_BecomesIndexedDocumentKeepingPaletteOrder()
    {
        // 투명 번호 1(그 칸도 색으로 남아 칸 번호가 파일과 같다). 3번 칸은 0번과 같은 색이라 문서 팔레트에 둘 수 없다 → 4번 칸이 3번으로 당겨진다(알림).
        // 끝에 몰린 겹치는 칸은 다른 칸의 번호를 바꾸지 않으므로 세지 않는다.
        Color32 a = new(10, 20, 30), b = new(40, 50, 60), faint = new(70, 80, 90, 100), strong = new(200, 0, 0, 200);
        var file = BuildFile(6, 1, 8, 1, [new FrameSpec(100, PaletteChunk(a, b, faint, a, strong, b, a), Layer("i"), Cel(0, 0, 0, 6, 1, [0, 1, 2, 3, 4, 9]))], transparent: 1);
        var result = Import(file);
        var p = result.Project;
        Assert.True(p.IsIndexed);
        Assert.Equal([a, b, faint.WithAlpha(255), strong.WithAlpha(255)], p.Palette);
        // 알파 100(문턱 128 아래) → 투명, 알파 200 → 불투명. 투명 번호와 팔레트에 없는 번호는 투명.
        Assert.Equal([a, None, None, a, strong.WithAlpha(255), None], p.Flatten(0).Pixels);
        Assert.Equal(0, p.CountIndexedViolations());
        Assert.Equal([CoreStrings.FormatAseprite_Warn_IndexedAlpha(count: 2), CoreStrings.FormatAseprite_Warn_PaletteDuplicates(count: 1)], result.Warnings);
    }

    [Fact]
    public void Import_Indexed_CelOpacityIsSnappedToOpaqueOrTransparent()
    {
        var file = BuildFile(2, 1, 8, 1,
        [
            new FrameSpec(100, PaletteChunk(Red, Green, Blue), Layer("i"), Layer("j"), Cel(0, 0, 0, 1, 1, [1], opacity: 200), Cel(1, 1, 0, 1, 1, [2], opacity: 100)),
        ]);
        var result = Import(file);
        Assert.True(result.Project.IsIndexed);
        Assert.Equal([Green, None], result.Project.Flatten(0).Pixels);
        Assert.Equal([CoreStrings.FormatAseprite_Warn_IndexedAlpha(count: 2)], result.Warnings);
    }

    [Fact]
    public void Import_Palette_IsCutToTheFirst256Entries()
    {
        var colors = Enumerable.Range(0, 300).Select(i => new Color32((byte)(i % 256), (byte)(i / 256), 7)).ToArray();
        // 인덱스 색: 셀 픽셀(1바이트)이 가리킬 수 있는 첫 256칸이 문서 팔레트
        var indexed = Import(BuildFile(1, 1, 8, 1, [new FrameSpec(100, PaletteChunk(colors), Layer("i"), Cel(0, 0, 0, 1, 1, [255]))]));
        Assert.True(indexed.Project.IsIndexed);
        Assert.Equal(colors.Take(256), indexed.Project.Palette);
        Assert.Equal(colors[255], indexed.Project.Flatten(0)[0, 0]);
        Assert.Empty(indexed.Warnings);
        // RGBA: 파일 팔레트는 문서의 색 목록일 뿐이다(투명에 가까운 칸·겹치는 칸은 빼고 256색까지) — 그림은 그대로
        var rgba = Import(BuildFile(1, 1, 32, 1,
            [new FrameSpec(100, PaletteChunk([Red, Red, new Color32(1, 2, 3, 0), .. colors]), Layer("i"), Cel(0, 0, 0, 1, 1, Rgba(new Color32(9, 9, 9, 99))))]));
        Assert.Equal(ColorMode.Rgba, rgba.Project.ColorMode);
        Assert.Equal([Red, .. colors.Take(255)], rgba.Project.Palette);
        Assert.Equal(new Color32(9, 9, 9, 99), rgba.Project.Flatten(0)[0, 0]);
        Assert.Empty(rgba.Warnings);
    }

    [Fact]
    public void Import_Slices_BecomeRegionsWithKeysAndUserData()
    {
        Rectangle none = default, box = new(1, 1, 2, 2);
        FrameSpec[] frames =
        [
            // 파일 차례는 Aseprite 목록의 거꾸로다: 목록은 hit(큰 것), hit(둘째), gone
            new FrameSpec(100, Layer("a"),
                Slice("gone", [(1, none), (9, box)]),
                Slice("hit", [(0, box)]), UserData("second"),
                Slice("hit", [(1, new Rectangle(0, 0, 0, 5)), (0, new Rectangle(-3, 1, 8, 6)), (2, new Rectangle(4, 1, 8, 6)), (3, none), (7, box)],
                    center: new Rectangle(1, 2, 3, 4), pivot: new Point(-5, 7)),
                UserData("damage=3", new Color32(0, 255, 0, 128))),
            new FrameSpec(100), new FrameSpec(100), new FrameSpec(100),
        ];
        var result = Import(BuildFile(8, 8, 32, 1, frames));
        var regions = result.Project.Regions;
        Assert.Equal(2, regions.Count);
        var hit = regions[0];
        Assert.Equal(("hit", RegionKind.Box, new Color32(0, 255, 0, 128), "damage=3"), (hit.Name, hit.Kind, hit.Color, hit.UserData));
        // 키는 프레임 차례로, 크기 0인 키는 '없음' 키, 프레임 범위 밖의 키는 버린다. 9-slice 가운데 칸·피벗은 그대로.
        Rectangle center = new(1, 2, 3, 4);
        Point pivot = new(-5, 7);
        Assert.Equal(
        [
            new RegionKey(0, new RegionShape(new Rectangle(-3, 1, 8, 6), center, pivot)),
            new RegionKey(1, null),
            new RegionKey(2, new RegionShape(new Rectangle(4, 1, 8, 6), center, pivot)),
            new RegionKey(3, null),
        ], hit.Keys);
        Assert.Null(hit.ShapeAt(1));
        Assert.Equal(new Rectangle(4, 1, 8, 6), hit.ShapeAt(2)!.Value.Bounds);
        // 이름이 겹치면 고유 이름, 색이 없으면 차례 색
        var second = regions[1];
        Assert.StartsWith("hit", second.Name);
        Assert.NotEqual("hit", second.Name);
        Assert.Equal((Region.DefaultColors[1], "second"), (second.Color, second.UserData));
        Assert.Equal([new RegionKey(0, new RegionShape(box))], second.Keys);
        // 어느 프레임에도 모양이 없는 슬라이스(gone)는 넣지 않고 알린다
        Assert.Equal([CoreStrings.FormatAseprite_Warn_Slices(count: 1)], result.Warnings);

        using var stream = new MemoryStream();
        ProjectIO.Save(result.Project, stream, null);
        stream.Position = 0;
        Assert.Equal(regions, ProjectIO.Load(stream, null).Regions);
    }

    [Fact]
    public void Import_UserData_GoesToLayersAndTags_AndTheRestIsReported()
    {
        var properties = Bytes(w =>
        {
            w.Write(8u);
            w.Write(0u);
        });
        var file = BuildFile(1, 1, 32, 1,
        [
            new FrameSpec(100, UserData("sprite", Blue), Layer("a"), UserData("layer a", Green, properties), Layer("ref", flags: 1 | 2 | 64), UserData("lost"),
                Tags((0, 0, 0, 0, Red, "t")), UserData("tag t"), Cel(0, 0, 0, 1, 1, Rgba(Red)), UserData("cel", Red)),
        ]);
        var result = Import(file);
        Assert.Equal("layer a", Assert.Single(result.Project.Layers).UserData);
        Assert.Equal("tag t", Assert.Single(result.Project.Tags).UserData);
        // 자리가 없는 글: 문서 · 가져오지 않은 참조 레이어 · 셀 / 색: 문서 · 레이어 · 셀 / 속성 표: 레이어
        Assert.Equal(
        [
            CoreStrings.FormatAseprite_Warn_ReferenceLayers(count: 1),
            CoreStrings.FormatAseprite_Warn_UserData(count: 3),
            CoreStrings.FormatAseprite_Warn_UserDataColors(count: 3),
            CoreStrings.FormatAseprite_Warn_UserDataProperties(count: 1),
        ], result.Warnings);
    }

    // ───────────── 타일맵 ─────────────

    /// <summary>2×2 타일 둘(0번은 빈 타일, 1번은 빨강·초록 / 파랑·흰색).</summary>
    private static byte[] TilePixels(bool emptyFirst = true)
        => Rgba([.. (emptyFirst ? new[] { None, None, None, None } : []), Red, Green, Blue, Color32.White]);

    [Fact]
    public void Import_Tilemap_ExpandsTilesWithFlips()
    {
        const uint X = 0x80000000, Y = 0x40000000, D = 0x20000000;
        var file = BuildFile(8, 4, 32, 1,
        [
            new FrameSpec(100, Tileset(3, 2 | 4, 2, 2, 2, TilePixels()), UserData("set"), UserData("tile0"), UserData("tile1"), Layer("map", type: 2, tileset: 3),
                TilemapCel(0, 0, 0, 4, 2, [1, 1 | X, 1 | Y, 1 | D, 0, 1 | X | Y, 9, 1 | D | X])),
        ]);
        var result = Import(file);
        var image = result.Project.Flatten(0);
        Color32[] row0 = [Red, Green, Green, Red, Blue, Color32.White, Red, Blue];
        Color32[] row1 = [Blue, Color32.White, Color32.White, Blue, Red, Green, Green, Color32.White];
        // 둘째 줄: 빈 칸 / 가로세로 뒤집기 / 타일셋에 없는 번호(빈 칸) / 대각선 + 가로
        Color32[] row2 = [None, None, Color32.White, Blue, None, None, Blue, Red];
        Color32[] row3 = [None, None, Green, Red, None, None, Color32.White, Green];
        Assert.Equal([.. row0, .. row1, .. row2, .. row3], image.Pixels);
        Assert.Equal(LayerKind.Normal, result.Project.Layers[0].Kind);
        var tileset = Assert.Single(result.Source.Tilesets);
        Assert.Equal("set", tileset.UserData!.Text);
        Assert.Equal(["tile0", "tile1"], tileset.TileUserData.Select(d => d!.Text));
        Assert.Equal(2, result.Warnings.Count); // 타일맵을 펼침, 사용자 데이터 글
    }

    [Fact]
    public void Import_OldTileset_UsesAllOnesAsEmptyTile()
    {
        // 플래그 4가 없는 옛 형식: 빈 칸은 0xFFFFFFFF이고 번호 0도 타일이다.
        var file = BuildFile(4, 2, 32, 1,
        [
            new FrameSpec(100, Tileset(0, 2, 1, 2, 2, TilePixels(emptyFirst: false)), Layer("map", type: 2, tileset: 0), TilemapCel(0, 0, 0, 2, 1, [0xFFFFFFFF, 0])),
        ]);
        Assert.Equal([None, None, Red, Green, None, None, Blue, Color32.White], Import(file).Project.Flatten(0).Pixels);
    }

    [Fact]
    public void Import_ExternalTilesetAndUnsupportedTileBits_LeaveLayerEmptyWithWarnings()
    {
        var file = BuildFile(4, 2, 32, 1,
        [
            new FrameSpec(100, Tileset(0, 1, 4, 2, 2, null), Tileset(1, 2 | 4, 2, 2, 2, TilePixels()), Layer("outside", type: 2, tileset: 0), Layer("narrow", type: 2, tileset: 1),
                TilemapCel(0, 0, 0, 1, 1, [1]), TilemapCel(1, 0, 0, 1, 1, [1], bits: 16)),
        ]);
        var result = Import(file);
        Assert.Equal(2, result.Project.Layers.Count);
        Assert.True(result.Project.Flatten(0).IsBlank());
        Assert.Equal((7, 0), result.Source.Tilesets[0].External);
        Assert.Equal(1, result.Source.SkippedCels);
        Assert.Contains(result.Warnings, w => w.Contains("outside"));
        Assert.Equal(3, result.Warnings.Count); // 타일맵 펼침, 타일셋 없음, 모르는 형식
    }

    // ───────────── 앞쪽 프레임만 ─────────────

    [Fact]
    public void Read_MaxFrames_StopsEarlyEvenIfTheRestIsDamaged()
    {
        var file = BuildFile(2, 1, 32, 1,
        [
            new FrameSpec(100, Layer("a"), Tags((0, 0, 0, 0, Red, "first"), (1, 2, 0, 0, Red, "later")), Cel(0, 0, 0, 1, 1, Rgba(Red))),
            new FrameSpec(100, Cel(0, 0, 0, 1, 1, Rgba(Green))),
            new FrameSpec(100),
        ]);
        // 첫 프레임 뒤를 잘라도 첫 프레임만 읽으면 된다(파일 목록 썸네일).
        int firstFrameEnd = 128 + BitConverter.ToInt32(file, 128);
        var read = Read(file[..(firstFrameEnd + 3)], maxFrames: 1);
        Assert.Single(read.Frames);
        Assert.Equal(3, read.DeclaredFrames);
        var p = AsepriteImport.ToProject(read).Project;
        Assert.Equal("first", Assert.Single(p.Tags).Name);
        Assert.Equal(Red, p.Flatten(0)[0, 0]);
    }

    [Fact]
    public void Decode_FlattensFramesWithDurations()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"chickxel-ase-{Guid.NewGuid():N}.ase");
        try
        {
            File.WriteAllBytes(path, BuildFile(2, 1, 32, 1,
            [
                new FrameSpec(30, Layer("a"), Layer("hidden", flags: 2), Cel(0, 0, 0, 1, 1, Rgba(Red)), Cel(1, 1, 0, 1, 1, Rgba(Blue))),
                new FrameSpec(60, Cel(0, 1, 0, 1, 1, Rgba(Green))),
            ]));
            Assert.True(AsepriteReader.IsAsepriteFile(path));
            Assert.Equal((2, 1, 2), AsepriteReader.ReadInfo(path));
            var anim = AsepriteImport.Decode(path);
            Assert.Equal([30, 60], anim.DurationsMs);
            Assert.Equal([Red, None], anim.Images[0].Pixels);
            Assert.Equal([None, Green], anim.Images[1].Pixels);
            Assert.Single(AsepriteImport.Decode(path, maxFrames: 1).Images);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ───────────── 깊은 그룹·큰 합친 그림·같은 이름(남이 준 파일 방어) ─────────────

    /// <summary>그룹을 <paramref name="depth"/>단계 겹치고 맨 안에 그림 레이어 하나를 둔 덩어리들(레이어 번호 = <paramref name="depth"/>).</summary>
    private static byte[][] NestedLayers(int depth, int opacity = 255)
        => [.. Enumerable.Range(0, depth).Select(i => Layer("g" + i, type: 1, level: i, opacity: opacity)), Layer("leaf", level: depth)];

    [Fact]
    public void Import_GroupsNestedToTheLimit_OpenAndRender()
    {
        int depth = AsepriteReader.MaxGroupDepth;
        var project = Import(BuildFile(2, 1, 32, 3, [new FrameSpec(100, [.. NestedLayers(depth, opacity: 254), Cel(depth, 0, 0, 2, 1, Rgba(Red, Green))])])).Project;
        Assert.Equal(depth + 1, project.Layers.Count);
        Assert.Equal(depth, project.Layers.Max(project.DepthOf));
        var rendered = project.PlanFrame(0).Render();
        Assert.Equal(new Size(2, 1), rendered.Size);
        Assert.True(rendered.Pixels[0].A > 0 && rendered.Pixels[0].R == 255);
        Assert.Equal(project.Layers.Count, project.DrawOrder().Count);
        // 머리 플래그 2가 없으면 그룹 불투명도는 쓰이지 않는다: 그림 그대로
        var plain = Import(BuildFile(2, 1, 32, 1, [new FrameSpec(100, [.. NestedLayers(depth), Cel(depth, 0, 0, 2, 1, Rgba(Red, Green))])])).Project;
        Assert.Equal([Red, Green], plain.Flatten(0).Pixels);
    }

    [Fact]
    public void Import_IsolatedGroupsNestedOnAHugeCanvas_AreRefusedBeforeRenderingNeedsGigabytes()
    {
        // 가장 큰 캔버스에서는 불투명도가 있는 그룹이 겹친 단계마다 1GB 작업 그림이 든다: 4단계까지만
        int side = PixelImage.MaxSize;
        Assert.Equal(5, Import(BuildFile(side, side, 32, 3, [new FrameSpec(100, NestedLayers(4, opacity: 128))])).Project.Layers.Count);
        var ex = Assert.Throws<InvalidDataException>(() => Import(BuildFile(side, side, 32, 3, [new FrameSpec(100, NestedLayers(5, opacity: 128))])));
        Assert.Equal(CoreStrings.FormatAseprite_TooDeep(max: 4), ex.Message);
        // 보통 그룹(불투명도 255)은 작업 그림을 잡지 않으므로 깊어도 된다
        Assert.Equal(AsepriteReader.MaxGroupDepth + 1,
            Import(BuildFile(side, side, 32, 3, [new FrameSpec(100, NestedLayers(AsepriteReader.MaxGroupDepth))])).Project.Layers.Count);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    public void Decode_ManyEmptyFramesOnALargeCanvas_IsRefusedBeforeAllocating(int depth)
    {
        // 셀이 하나도 없는 1MB 파일: 문서로는 열리지만(셀 그림이 없음) 프레임마다 합친 그림은 65535 × 16384² 픽셀이다
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"chickxel-ase-{Guid.NewGuid():N}.ase");
        try
        {
            int side = PixelImage.MaxSize;
            File.WriteAllBytes(path, BuildFile(side, side, depth, 1, [.. Enumerable.Range(0, 65535).Select(i => new FrameSpec(100, i == 0 ? [Layer("a")] : []))]));
            string message = CoreStrings.FormatAseprite_TooMuchData(limit: AsepriteImport.MaxDocumentPixels * 4 / (1024 * 1024));
            long before = GC.GetAllocatedBytesForCurrentThread();
            Assert.Equal(message, Assert.Throws<InvalidDataException>(() => AsepriteImport.Decode(path)).Message);
            // 두 장만 읽어도 한도(가장 큰 캔버스 한 장)를 넘는다
            Assert.Equal(message, Assert.Throws<InvalidDataException>(() => AsepriteImport.Decode(path, maxFrames: 2)).Message);
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 128L * 1024 * 1024);
            Assert.Equal(65535, AsepriteImport.Load(path).Project.Frames.Count);
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 256L * 1024 * 1024);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Import_ThousandsOfLayersWithTheSameName_OpenQuickly()
    {
        var chunks = Enumerable.Range(0, AsepriteReader.MaxLayers).Select(_ => Layer("same")).ToArray();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var project = Import(BuildFile(2, 2, 32, 1, [new FrameSpec(100, chunks) { OldCount = 0xFFFF }])).Project;
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
        Assert.Equal(AsepriteReader.MaxLayers, project.Layers.Count);
        Assert.Equal("same", project.Layers[0].Name);
        Assert.Equal("same 2", project.Layers[1].Name);
        Assert.Equal($"same {AsepriteReader.MaxLayers}", project.Layers[^1].Name);
    }
}
