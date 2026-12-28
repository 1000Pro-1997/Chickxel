using System.Buffers.Binary;
using System.Drawing;
using System.IO.Compression;
using System.Text;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// Aseprite 파일(.ase·.aseprite) 읽기(순수 C#, 공식 사양 <c>docs/ase-file-specs.md</c>): 머리·프레임·덩어리를 읽어 <see cref="AsepriteFile"/>로 돌려준다.
/// 레이어(보통·그룹·타일맵), 셀(raw·링크·압축 그림·압축 타일맵)과 셀 extra, 색 프로필, 팔레트(0x2019와 옛 4·11), 태그, 사용자 데이터(글·색),
/// 슬라이스, 타일셋을 읽고, 옛 판의 차이(프레임 길이 0 = 머리의 speed, 옛 덩어리 수 칸, 색 수 0 = 256, 불투명도 플래그 없는 레이어, 태그 덩어리의 색,
/// 빈 칸이 0xFFFFFFFF인 타일셋)도 다룬다. 마스크(0x2016)·경로(0x2017)·모르는 덩어리는 길이만큼 건너뛴다.
/// <para>
/// 남이 준 파일을 읽으므로 파일에 적힌 크기를 믿지 않는다: 프레임·덩어리 길이는 실제로 남은 바이트 안이어야 하고, 캔버스·셀·타일 크기는
/// <see cref="PixelImage.MaxSize"/> 이하, 압축 푼 크기는 압축 데이터로 만들 수 있는 것 이하이며 모두 합쳐 <see cref="MaxDecodedBytes"/>를 넘지 못한다.
/// 어기거나 중간에 끊긴 파일은 <see cref="InvalidDataException"/>(알기 쉬운 문구)이다.
/// </para>
/// </summary>
public static class AsepriteReader
{
    public const int HeaderSize = 128;
    private const int FrameHeaderSize = 16;
    private const int ChunkHeaderSize = 6;
    private const ushort FileMagic = 0xA5E0;
    private const ushort FrameMagic = 0xF1FA;

    /// <summary>레이어 수 한도.</summary>
    public const int MaxLayers = 4096;
    /// <summary>그룹 깊이 한도(최상위 = 0).</summary>
    public const int MaxGroupDepth = 64;
    /// <summary>팔레트 색 수 한도.</summary>
    public const int MaxPaletteSize = 65536;
    /// <summary>압축을 푼 그림·타일 데이터의 합 한도(바이트): 가장 큰 캔버스(<see cref="PixelImage.MaxSize"/>²) RGBA 한 장.</summary>
    public const long MaxDecodedBytes = 4L * PixelImage.MaxSize * PixelImage.MaxSize;
    /// <summary>DEFLATE가 낼 수 있는 가장 큰 압축률(1032:1)에 머리·꼬리 여유를 더한 것: 압축 데이터가 이보다 작으면 선언한 크기만큼 풀릴 수 없다.</summary>
    private const long MaxInflateRatio = 1032;

    /// <summary>첫 바이트들이 Aseprite 파일 머리인지(5~6번째 바이트가 0xA5E0).</summary>
    public static bool IsAseprite(ReadOnlySpan<byte> header) => header.Length >= 6 && header[4] == 0xE0 && header[5] == 0xA5;

    /// <summary>파일 앞부분이 Aseprite 파일 머리인지(없거나 읽을 수 없으면 false).</summary>
    public static bool IsAsepriteFile(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            Span<byte> head = stackalloc byte[6];
            return fs.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && IsAseprite(head);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>머리만 읽은 캔버스 크기와 프레임 수(픽셀은 풀지 않음). Aseprite 파일이 아니거나 값이 틀리면 <see cref="InvalidDataException"/>.</summary>
    public static (int Width, int Height, int Frames) ReadInfo(string path)
        => ImportGuard.Run(() =>
        {
            using var fs = File.OpenRead(path);
            Span<byte> head = stackalloc byte[HeaderSize];
            var file = ReadHeader(fs, head);
            return (file.Width, file.Height, file.DeclaredFrames);
        }, () => CoreStrings.Aseprite_Truncated);

    /// <summary><paramref name="maxFrames"/>까지의 프레임을 읽는다(썸네일은 1).</summary>
    public static AsepriteFile Load(string path, int maxFrames = int.MaxValue)
        => ImportGuard.Run(() =>
        {
            using var fs = File.OpenRead(path);
            return Read(fs, maxFrames);
        }, () => CoreStrings.Aseprite_Truncated);

    /// <summary>
    /// 스트림의 지금 자리부터 Aseprite 파일을 읽는다(<paramref name="maxFrames"/>까지의 프레임). 형식이 틀리거나 끊겼거나 한도를 넘으면 <see cref="InvalidDataException"/>.
    /// </summary>
    public static AsepriteFile Read(Stream stream, int maxFrames = int.MaxValue)
    {
        if (!stream.CanSeek)
        {
            // 길이를 알아야 선언된 프레임 길이를 확인할 수 있다: 실제로 온 만큼만 메모리에 담는다.
            var copy = new MemoryStream();
            stream.CopyTo(copy);
            copy.Position = 0;
            stream = copy;
        }
        Span<byte> head = stackalloc byte[HeaderSize];
        var file = ReadHeader(stream, head);
        var parser = new Parser(file);
        int count = Math.Min(file.DeclaredFrames, Math.Max(1, maxFrames));
        Span<byte> frameHead = stackalloc byte[FrameHeaderSize];
        for (int f = 0; f < count; f++)
        {
            if (stream.ReadAtLeast(frameHead, FrameHeaderSize, throwOnEndOfStream: false) < FrameHeaderSize)
                throw new InvalidDataException(CoreStrings.Aseprite_Truncated);
            long size = BinaryPrimitives.ReadUInt32LittleEndian(frameHead);
            if (BinaryPrimitives.ReadUInt16LittleEndian(frameHead[4..]) != FrameMagic || size < FrameHeaderSize)
                throw new InvalidDataException(CoreStrings.FormatAseprite_InvalidFrame(frame: f + 1));
            long bodySize = size - FrameHeaderSize;
            // 선언된 길이만큼 잡기 전에 실제로 그만큼 남았는지 본다.
            if (bodySize > stream.Length - stream.Position) throw new InvalidDataException(CoreStrings.Aseprite_Truncated);
            if (bodySize > Array.MaxLength) throw new InvalidDataException(CoreStrings.FormatAseprite_InvalidFrame(frame: f + 1));
            long oldChunks = BinaryPrimitives.ReadUInt16LittleEndian(frameHead[6..]);
            int duration = BinaryPrimitives.ReadUInt16LittleEndian(frameHead[8..]);
            long newChunks = BinaryPrimitives.ReadUInt32LittleEndian(frameHead[12..]);
            long chunks = oldChunks == 0xFFFF && newChunks > oldChunks ? newChunks : oldChunks;
            var body = new byte[(int)bodySize];
            stream.ReadExactly(body);
            parser.ReadFrame(f, body, chunks, duration > 0 ? duration : file.Speed > 0 ? file.Speed : Frame.DefaultDurationMs);
        }
        return file;
    }

    private static AsepriteFile ReadHeader(Stream stream, Span<byte> head)
    {
        int read = stream.ReadAtLeast(head, HeaderSize, throwOnEndOfStream: false);
        if (!IsAseprite(head[..read])) throw new InvalidDataException(CoreStrings.Aseprite_InvalidFile);
        if (read < HeaderSize) throw new InvalidDataException(CoreStrings.Aseprite_Truncated);
        int frames = BinaryPrimitives.ReadUInt16LittleEndian(head[6..]);
        int width = BinaryPrimitives.ReadUInt16LittleEndian(head[8..]);
        int height = BinaryPrimitives.ReadUInt16LittleEndian(head[10..]);
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(head[12..]);
        if (depth is not (32 or 16 or 8)) throw new InvalidDataException(CoreStrings.FormatAseprite_UnsupportedDepth(depth: depth));
        if (width < 1 || height < 1 || width > PixelImage.MaxSize || height > PixelImage.MaxSize)
            throw new InvalidDataException(CoreStrings.FormatAseprite_InvalidSize(width: width, height: height, max: PixelImage.MaxSize));
        if (frames < 1) throw new InvalidDataException(CoreStrings.Aseprite_NoFrames);
        int colors = BinaryPrimitives.ReadUInt16LittleEndian(head[32..]);
        int pixelWidth = head[34], pixelHeight = head[35];
        return new AsepriteFile
        {
            Width = width,
            Height = height,
            ColorMode = depth == 32 ? AsepriteColorMode.Rgba : depth == 16 ? AsepriteColorMode.Grayscale : AsepriteColorMode.Indexed,
            Flags = BinaryPrimitives.ReadUInt32LittleEndian(head[14..]),
            DeclaredFrames = frames,
            Speed = BinaryPrimitives.ReadUInt16LittleEndian(head[18..]),
            TransparentIndex = depth == 8 ? head[28] : 0,
            ColorCount = colors == 0 ? 256 : colors,
            PixelRatio = pixelWidth == 0 || pixelHeight == 0 ? new Size(1, 1) : new Size(pixelWidth, pixelHeight),
            Grid = new Rectangle(BinaryPrimitives.ReadInt16LittleEndian(head[36..]), BinaryPrimitives.ReadInt16LittleEndian(head[38..]),
                BinaryPrimitives.ReadUInt16LittleEndian(head[40..]), BinaryPrimitives.ReadUInt16LittleEndian(head[42..])),
        };
    }

    /// <summary>덩어리 하나를 읽는 자리: 덩어리 끝을 넘겨 읽으면 <see cref="InvalidDataException"/>.</summary>
    private ref struct ChunkReader(byte[] buffer, int start, int end, int frame)
    {
        private readonly byte[] _buffer = buffer;
        private readonly int _frame = frame;
        public int Position = start;
        public readonly int End = end;

        public readonly int Remaining => End - Position;
        public readonly byte[] Buffer => _buffer;

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count < 0 || count > End - Position) throw new InvalidDataException(CoreStrings.FormatAseprite_InvalidChunk(frame: _frame + 1));
            var span = _buffer.AsSpan(Position, count);
            Position += count;
            return span;
        }

        public byte Byte() => Take(1)[0];
        public int Word() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
        public int Short() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));
        public uint Dword() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        public int Long() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
        public void Skip(int count) => Take(count);
        public string String() => Encoding.UTF8.GetString(Take(Word()));
        public Guid Uuid() => new(Take(16), bigEndian: true);
        public Color32 Rgba()
        {
            var b = Take(4);
            return new Color32(b[0], b[1], b[2], b[3]);
        }
    }

    private sealed class Parser(AsepriteFile file)
    {
        private readonly AsepriteFile _file = file;
        private Color32[] _palette = [];
        private bool _ignoreOldPalette;
        private long _decoded;

        // 사용자 데이터가 붙을 곳(사양: 바로 앞에 읽은 것, 태그 덩어리 뒤에는 태그 차례대로, 타일셋 뒤에는 타일셋 다음 타일 차례대로)
        private IAsepriteUserDataHolder? _userDataTarget = file;
        private int _nextTag = -1;
        private AsepriteTileset? _tilesOf;
        private AsepriteCel? _lastCel;

        // 레이어 나무(자식 수준 → 부모): 바로 앞 레이어와 그 수준
        private int _previousLayer = -1;
        private int _level = -1;

        public void ReadFrame(int frameIndex, byte[] body, long chunks, int durationMs)
        {
            var frame = new AsepriteFrame { DurationMs = durationMs };
            _file.Frames.Add(frame);
            int pos = 0;
            for (long c = 0; c < chunks && pos < body.Length; c++)
            {
                if (body.Length - pos < ChunkHeaderSize) throw new InvalidDataException(CoreStrings.FormatAseprite_InvalidChunk(frame: frameIndex + 1));
                long size = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(pos));
                int type = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos + 4));
                if (size < ChunkHeaderSize || size > body.Length - pos) throw new InvalidDataException(CoreStrings.FormatAseprite_InvalidChunk(frame: frameIndex + 1));
                int end = pos + (int)size;
                var r = new ChunkReader(body, pos + ChunkHeaderSize, end, frameIndex);
                ReadChunk(type, ref r, frame, frameIndex);
                pos = end;
            }
            frame.Palette = _palette;
        }

        private void ReadChunk(int type, ref ChunkReader r, AsepriteFrame frame, int frameIndex)
        {
            // 타일셋의 사용자 데이터 뒤에 이어지는 사용자 데이터는 타일마다의 것이다(다른 덩어리가 나오면 끝).
            if (type != 0x2020) _tilesOf = null;
            switch (type)
            {
                case 0x0004:
                case 0x000B:
                case 0x0011: // 사양 문서에는 0x0011로 적혀 있다(실제 값은 FLI의 11)
                    if (!_ignoreOldPalette) ReadOldPalette(ref r, sixBit: type != 0x0004);
                    break;
                case 0x2019:
                    ReadPalette(ref r);
                    _ignoreOldPalette = true;
                    break;
                case 0x2004:
                    _userDataTarget = ReadLayer(ref r);
                    break;
                case 0x2005:
                    _lastCel = ReadCel(ref r, frame, frameIndex);
                    _userDataTarget = _lastCel;
                    break;
                case 0x2006:
                    ReadCelExtra(ref r);
                    break;
                case 0x2007:
                    ReadColorProfile(ref r);
                    break;
                case 0x2008:
                    ReadExternalFiles(ref r);
                    break;
                case 0x2016: // 마스크(쓰이지 않음)
                case 0x2017: // 경로(쓰인 적 없음)
                    break;
                case 0x2018:
                    ReadTags(ref r);
                    break;
                case 0x2020:
                    ReadUserData(ref r);
                    break;
                case 0x2021:
                    ReadOldSlices(ref r);
                    break;
                case 0x2022:
                    _userDataTarget = ReadSlice(ref r);
                    break;
                case 0x2023:
                    _userDataTarget = ReadTileset(ref r, frameIndex);
                    break;
                default:
                    if (!_file.UnknownChunkTypes.Contains(type)) _file.UnknownChunkTypes.Add(type);
                    break;
            }
        }

        // ───────────── 팔레트 ─────────────

        private void ResizePalette(int size)
        {
            if (size > MaxPaletteSize) throw new InvalidDataException(CoreStrings.FormatAseprite_PaletteTooLarge(count: size, max: MaxPaletteSize));
            // 늘 새 배열로 바꾼다(앞 프레임이 쓰는 배열을 고치지 않게).
            var next = new Color32[size];
            Array.Copy(_palette, next, Math.Min(size, _palette.Length));
            // 새 칸은 Aseprite처럼 불투명한 검정
            for (int i = _palette.Length; i < size; i++) next[i] = Color32.Black;
            _palette = next;
        }

        /// <summary>옛 팔레트 덩어리(4 = 0~255, 11 = 0~63): 묶음마다 건너뛸 수·색 수(0 = 256)·RGB.</summary>
        private void ReadOldPalette(ref ChunkReader r, bool sixBit)
        {
            int packets = r.Word();
            int skip = 0;
            // 앞 프레임이 쓰는 배열을 고치지 않게 사본에 쓴다.
            ResizePalette(_palette.Length);
            for (int i = 0; i < packets; i++)
            {
                skip += r.Byte();
                int size = r.Byte();
                if (size == 0) size = 256;
                if (r.Remaining < size * 3) throw new InvalidDataException(CoreStrings.Aseprite_Truncated);
                if (_palette.Length < skip + size) ResizePalette(skip + size);
                for (int c = skip; c < skip + size; c++)
                {
                    int red = r.Byte(), green = r.Byte(), blue = r.Byte();
                    _palette[c] = sixBit ? new Color32(Scale6(red), Scale6(green), Scale6(blue)) : new Color32((byte)red, (byte)green, (byte)blue);
                }
            }
        }

        /// <summary>6비트 색(0~63)을 8비트로(Aseprite와 같은 식).</summary>
        private static byte Scale6(int v) => (byte)(((v & 0x3F) << 2) | ((v & 0x3F) >> 4));

        private void ReadPalette(ref ChunkReader r)
        {
            long newSize = r.Dword();
            long from = r.Dword(), to = r.Dword();
            r.Skip(8);
            if (newSize > MaxPaletteSize) throw new InvalidDataException(CoreStrings.FormatAseprite_PaletteTooLarge(count: newSize, max: MaxPaletteSize));
            ResizePalette(newSize > 0 ? (int)newSize : _palette.Length);
            to = Math.Min(to, _palette.Length - 1);
            for (long c = from; c <= to; c++)
            {
                int flags = r.Word();
                _palette[c] = r.Rgba();
                if ((flags & 1) != 0) _file.PaletteNames[(int)c] = r.String();
            }
        }

        // ───────────── 레이어 ─────────────

        private AsepriteLayer? ReadLayer(ref ChunkReader r)
        {
            if (_file.Layers.Count >= MaxLayers) throw new InvalidDataException(CoreStrings.FormatAseprite_TooManyLayers(max: MaxLayers));
            int flags = r.Word();
            int type = r.Word();
            int childLevel = r.Word();
            r.Skip(4); // 기본 너비·높이(쓰이지 않음)
            int blend = r.Word();
            byte opacity = r.Byte();
            r.Skip(3);
            string name = r.String();
            long tileset = type == 2 ? r.Dword() : -1;
            Guid? uuid = (_file.Flags & 4) != 0 ? r.Uuid() : null;
            var kind = type switch { 0 => AsepriteLayerKind.Image, 1 => AsepriteLayerKind.Group, 2 => AsepriteLayerKind.Tilemap, _ => AsepriteLayerKind.Unknown };
            bool background = (flags & 8) != 0;
            // 블렌드 모드·불투명도는 그림·타일맵 레이어에(그룹은 머리 플래그 2가 있을 때만), 배경 레이어에는 없다. 불투명도는 머리 플래그 1이 있어야 유효하다.
            bool styled = !background && (kind is AsepriteLayerKind.Image or AsepriteLayerKind.Tilemap || (kind == AsepriteLayerKind.Group && (_file.Flags & 2) != 0));
            int parent = ParentFor(childLevel, kind);
            int depth = 0;
            for (int p = parent; p >= 0; p = _file.Layers[p].ParentIndex) depth++;
            if (depth > MaxGroupDepth) throw new InvalidDataException(CoreStrings.FormatAseprite_TooDeep(max: MaxGroupDepth));
            var layer = new AsepriteLayer
            {
                Index = _file.Layers.Count,
                Name = name,
                Kind = kind,
                ChildLevel = childLevel,
                ParentIndex = parent,
                Visible = (flags & 1) != 0,
                Editable = (flags & 2) != 0,
                LockMovement = (flags & 4) != 0,
                Background = background,
                PreferLinkedCels = (flags & 16) != 0,
                Collapsed = (flags & 32) != 0,
                Reference = (flags & 64) != 0,
                BlendModeValue = blend,
                BlendMode = styled && Enum.IsDefined((AsepriteBlendMode)blend) ? (AsepriteBlendMode)blend : AsepriteBlendMode.Normal,
                UnknownBlendMode = styled && !Enum.IsDefined((AsepriteBlendMode)blend),
                Opacity = styled && (_file.Flags & 1) != 0 ? opacity : (byte)255,
                TilesetId = tileset,
                Uuid = uuid,
            };
            _file.Layers.Add(layer);
            return layer;
        }

        /// <summary>
        /// 자식 수준으로 부모를 정한다(Aseprite 읽기와 같은 규칙): 앞 레이어와 같은 수준이면 그 형제, 더 깊으면 앞 레이어(그룹)의 자식,
        /// 얕으면 그만큼 위로 올라간 조상의 형제. 모르는 종류의 레이어는 나무에 들지 않고 앞 레이어로도 치지 않는다.
        /// </summary>
        private int ParentFor(int childLevel, AsepriteLayerKind kind)
        {
            if (kind == AsepriteLayerKind.Unknown) return -1;
            int ParentOf(int index) => index < 0 ? -1 : _file.Layers[index].ParentIndex;
            int parent;
            if (childLevel == _level) parent = ParentOf(_previousLayer);
            else if (childLevel > _level)
                parent = _previousLayer < 0 || _file.Layers[_previousLayer].Kind == AsepriteLayerKind.Group ? _previousLayer : ParentOf(_previousLayer);
            else
            {
                parent = ParentOf(_previousLayer);
                for (int up = _level - childLevel; up > 0 && parent >= 0; up--) parent = ParentOf(parent);
            }
            _previousLayer = _file.Layers.Count;
            _level = childLevel;
            return parent;
        }

        // ───────────── 셀 ─────────────

        private AsepriteCel? ReadCel(ref ChunkReader r, AsepriteFrame frame, int frameIndex)
        {
            int layerIndex = r.Word();
            int x = r.Short(), y = r.Short();
            byte opacity = r.Byte();
            int type = r.Word();
            int zIndex = r.Short();
            r.Skip(5);
            var layer = layerIndex < _file.Layers.Count ? _file.Layers[layerIndex] : null;
            if (layer is null || layer.Kind is not (AsepriteLayerKind.Image or AsepriteLayerKind.Tilemap) || type > 3)
            {
                _file.SkippedCels++;
                return null;
            }
            AsepriteCel cel;
            switch ((AsepriteCelKind)type)
            {
                case AsepriteCelKind.Linked:
                    cel = new AsepriteCel { LayerIndex = layerIndex, X = x, Y = y, Opacity = opacity, ZIndex = zIndex, Kind = AsepriteCelKind.Linked, LinkedFrame = r.Word() };
                    break;
                case AsepriteCelKind.CompressedTilemap:
                {
                    int w = r.Word(), h = r.Word();
                    int bits = r.Word();
                    uint idMask = r.Dword(), xFlip = r.Dword(), yFlip = r.Dword(), dFlip = r.Dword();
                    r.Skip(10);
                    // 지금은 타일마다 32비트만 쓰인다.
                    if (bits != 32 || layer.Kind != AsepriteLayerKind.Tilemap)
                    {
                        _file.SkippedCels++;
                        return null;
                    }
                    if (w == 0 || h == 0) return null;
                    var bytes = Inflate(ref r, (long)w * h * 4, frameIndex);
                    var tiles = new uint[w * h];
                    for (int i = 0; i < tiles.Length; i++) tiles[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4));
                    cel = new AsepriteCel
                    {
                        LayerIndex = layerIndex, X = x, Y = y, Opacity = opacity, ZIndex = zIndex, Kind = AsepriteCelKind.CompressedTilemap,
                        Width = w, Height = h, Tiles = tiles, TileIdMask = idMask, TileXFlipMask = xFlip, TileYFlipMask = yFlip, TileDiagonalFlipMask = dFlip,
                    };
                    break;
                }
                default:
                {
                    int w = r.Word(), h = r.Word();
                    if (layer.Kind != AsepriteLayerKind.Image)
                    {
                        _file.SkippedCels++;
                        return null;
                    }
                    if (w == 0 || h == 0) return null;
                    if (w > PixelImage.MaxSize || h > PixelImage.MaxSize)
                        throw new InvalidDataException(CoreStrings.FormatAseprite_CelTooLarge(width: w, height: h, max: PixelImage.MaxSize));
                    long size = (long)w * h * _file.BytesPerPixel;
                    byte[] pixels;
                    if (type == (int)AsepriteCelKind.Raw)
                    {
                        if (r.Remaining < size) throw new InvalidDataException(CoreStrings.Aseprite_Truncated);
                        Spend(size);
                        pixels = r.Buffer.AsSpan(r.Position, (int)size).ToArray();
                    }
                    else pixels = Inflate(ref r, size, frameIndex);
                    cel = new AsepriteCel
                    {
                        LayerIndex = layerIndex, X = x, Y = y, Opacity = opacity, ZIndex = zIndex, Kind = (AsepriteCelKind)type, Width = w, Height = h, Pixels = pixels,
                    };
                    break;
                }
            }
            frame.Cels.Add(cel);
            return cel;
        }

        /// <summary>풀어 둔 데이터 합에 더한다(한도를 넘으면 잡기 전에 끝낸다).</summary>
        private void Spend(long bytes)
        {
            _decoded += bytes;
            if (_decoded > MaxDecodedBytes)
                throw new InvalidDataException(CoreStrings.FormatAseprite_TooMuchData(limit: MaxDecodedBytes / (1024 * 1024)));
        }

        /// <summary>
        /// 덩어리의 남은 부분(zlib)을 정확히 <paramref name="size"/>바이트로 푼다. 압축 데이터가 그 크기를 만들 수 없을 만큼 작으면 잡지 않고 끝내고,
        /// 덜 풀리거나 zlib 데이터가 틀리면 <see cref="InvalidDataException"/>.
        /// </summary>
        private byte[] Inflate(ref ChunkReader r, long size, int frameIndex) => Inflate(r.Buffer, r.Position, r.Remaining, size, frameIndex);

        private byte[] Inflate(byte[] buffer, int offset, int count, long size, int frameIndex)
        {
            if (size > Array.MaxLength || size > count * MaxInflateRatio + 64)
                throw new InvalidDataException(CoreStrings.FormatAseprite_BadImageData(frame: frameIndex + 1));
            Spend(size);
            var result = new byte[(int)size];
            int read;
            try
            {
                using var zlib = new ZLibStream(new MemoryStream(buffer, offset, count, writable: false), CompressionMode.Decompress);
                read = zlib.ReadAtLeast(result, result.Length, throwOnEndOfStream: false);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException(CoreStrings.FormatAseprite_BadImageData(frame: frameIndex + 1), ex);
            }
            if (read < result.Length) throw new InvalidDataException(CoreStrings.FormatAseprite_BadImageData(frame: frameIndex + 1));
            return result;
        }

        private void ReadCelExtra(ref ChunkReader r)
        {
            uint flags = r.Dword();
            if ((flags & 1) == 0 || _lastCel is null) return;
            double x = r.Long() / 65536.0, y = r.Long() / 65536.0, w = r.Long() / 65536.0, h = r.Long() / 65536.0;
            if (w != 0 && h != 0) _lastCel.PreciseBounds = new RectangleF((float)x, (float)y, (float)w, (float)h);
        }

        // ───────────── 색 프로필·바깥 파일 ─────────────

        private void ReadColorProfile(ref ChunkReader r)
        {
            int type = r.Word();
            int flags = r.Word();
            double gamma = r.Long() / 65536.0;
            r.Skip(8);
            long icc = type == 2 ? r.Dword() : 0;
            // ICC 내용은 읽지 않는다(길이만) — 덩어리 끝까지 건너뛴다.
            _file.ColorProfile = new AsepriteColorProfile(type, (flags & 1) != 0 ? gamma : null, (int)Math.Min(icc, r.Remaining));
        }

        private void ReadExternalFiles(ref ChunkReader r)
        {
            long count = r.Dword();
            r.Skip(8);
            for (long i = 0; i < count && r.Remaining > 0; i++)
            {
                long id = r.Dword();
                int type = r.Byte();
                r.Skip(7);
                _file.ExternalFiles.Add(new AsepriteExternalFile(id, type, r.String()));
            }
        }

        // ───────────── 태그·슬라이스 ─────────────

        private void ReadTags(ref ChunkReader r)
        {
            int count = r.Word();
            r.Skip(8);
            int first = _file.Tags.Count;
            for (int i = 0; i < count && r.Remaining > 0; i++)
            {
                int from = r.Word(), to = r.Word();
                int direction = r.Byte();
                int repeat = r.Word();
                r.Skip(6);
                var color = new Color32(r.Byte(), r.Byte(), r.Byte());
                r.Skip(1);
                _file.Tags.Add(new AsepriteTag
                {
                    Name = r.String(),
                    From = from,
                    To = to,
                    Direction = direction is >= 0 and <= 3 ? (AsepriteTagDirection)direction : AsepriteTagDirection.Forward,
                    Repeat = repeat,
                    ChunkColor = color,
                });
            }
            // 이어지는 사용자 데이터는 태그 차례대로 하나씩
            _nextTag = first;
            _userDataTarget = first < _file.Tags.Count ? _file.Tags[first] : null;
        }

        private AsepriteSlice ReadSlice(ref ChunkReader r)
        {
            long keys = r.Dword();
            uint flags = r.Dword();
            r.Skip(4);
            var slice = new AsepriteSlice { Name = r.String(), IsNinePatch = (flags & 1) != 0, HasPivot = (flags & 2) != 0 };
            for (long k = 0; k < keys && r.Remaining > 0; k++)
            {
                long frame = r.Dword();
                var bounds = SliceRect(ref r);
                Rectangle? center = slice.IsNinePatch ? SliceRect(ref r) : null;
                Point? pivot = slice.HasPivot ? new Point(r.Long(), r.Long()) : null;
                slice.Keys.Add(new AsepriteSliceKey((int)Math.Min(frame, int.MaxValue), bounds, center, pivot));
            }
            _file.Slices.Add(slice);
            return slice;
        }

        /// <summary>자리(부호 있음)와 크기(부호 없음, int 범위로 자름).</summary>
        private static Rectangle SliceRect(ref ChunkReader r)
        {
            int x = r.Long(), y = r.Long();
            long w = r.Dword(), h = r.Dword();
            return new Rectangle(x, y, (int)Math.Min(w, int.MaxValue), (int)Math.Min(h, int.MaxValue));
        }

        /// <summary>옛 슬라이스 묶음 덩어리(0x2021): 슬라이스 수 뒤에 슬라이스 덩어리 내용이 이어진다.</summary>
        private void ReadOldSlices(ref ChunkReader r)
        {
            long count = r.Dword();
            r.Skip(8);
            for (long i = 0; i < count && r.Remaining > 0; i++) ReadSlice(ref r);
        }

        // ───────────── 사용자 데이터 ─────────────

        private void ReadUserData(ref ChunkReader r)
        {
            uint flags = r.Dword();
            string? text = (flags & 1) != 0 ? r.String() : null;
            Color32? color = (flags & 2) != 0 ? r.Rgba() : null;
            // 속성 표는 길이 칸만큼 건너뛴다(덩어리 끝이 그보다 앞이면 거기까지 — 읽지 않으므로 덩어리 밖으로 나가지 않는다).
            var data = new AsepriteUserData(text, color, (flags & 4) != 0);
            if (_tilesOf is { } tileset)
            {
                // 타일셋 자신의 것 다음부터는 타일 번호 차례
                tileset.TileUserData.Add(data);
                if (tileset.TileUserData.Count >= tileset.TileCount) _tilesOf = null;
                return;
            }
            if (_userDataTarget is not { } target) return;
            target.UserData = data;
            switch (target)
            {
                case AsepriteTag:
                    _nextTag++;
                    _userDataTarget = _nextTag < _file.Tags.Count ? _file.Tags[_nextTag] : null;
                    break;
                case AsepriteTileset ts:
                    _tilesOf = ts.TileCount > 0 ? ts : null;
                    _userDataTarget = null;
                    break;
            }
        }

        // ───────────── 타일셋 ─────────────

        private AsepriteTileset ReadTileset(ref ChunkReader r, int frameIndex)
        {
            long id = r.Dword();
            uint flags = r.Dword();
            long count = r.Dword();
            int w = r.Word(), h = r.Word();
            int baseIndex = r.Short();
            r.Skip(14);
            string name = r.String();
            (long, long)? external = (flags & 1) != 0 ? (r.Dword(), r.Dword()) : null;
            byte[]? pixels = null;
            if ((flags & 2) != 0 && count > 0)
            {
                if (w < 1 || h < 1 || w > PixelImage.MaxSize || h > PixelImage.MaxSize)
                    throw new InvalidDataException(CoreStrings.FormatAseprite_CelTooLarge(width: w, height: h, max: PixelImage.MaxSize));
                long length = r.Dword();
                if (length > r.Remaining) throw new InvalidDataException(CoreStrings.Aseprite_Truncated);
                long size = (long)w * h * _file.BytesPerPixel;
                // 타일 수 × 타일 크기가 long을 넘지 않게 먼저 한도와 견준다.
                if (count > MaxDecodedBytes / size) throw new InvalidDataException(CoreStrings.FormatAseprite_TooMuchData(limit: MaxDecodedBytes / (1024 * 1024)));
                pixels = Inflate(r.Buffer, r.Position, (int)length, size * count, frameIndex);
            }
            var tileset = new AsepriteTileset
            {
                Id = id, Flags = flags, TileCount = pixels is null ? 0 : (int)count, TileWidth = w, TileHeight = h, BaseIndex = baseIndex, Name = name,
                External = external, Pixels = pixels,
            };
            _file.Tilesets.Add(tileset);
            return tileset;
        }
    }
}
