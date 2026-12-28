using System.Buffers.Binary;
using System.Drawing;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>PSD 색 모드(머리의 번호 그대로).</summary>
public enum PsdColorMode
{
    Bitmap = 0,
    Grayscale = 1,
    Indexed = 2,
    Rgb = 3,
    Cmyk = 4,
    Multichannel = 7,
    Duotone = 8,
    Lab = 9,
}

/// <summary>레이어 기록의 구역 구분('lsct'·'lsdk').</summary>
public enum PsdSection
{
    /// <summary>보통 레이어.</summary>
    Layer = 0,
    /// <summary>펼친 그룹(그룹의 이름·보임·불투명도·블렌드를 가진 기록 — 자식들 바로 위).</summary>
    OpenGroup = 1,
    /// <summary>접은 그룹.</summary>
    ClosedGroup = 2,
    /// <summary>그룹의 아래 끝을 알리는 숨은 기록(자식들 바로 아래).</summary>
    GroupEnd = 3,
}

/// <summary>레이어 내용의 종류(추가 정보 블록으로 판단).</summary>
public enum PsdLayerKind
{
    /// <summary>픽셀 레이어.</summary>
    Pixels,
    /// <summary>글자 레이어('TySh' — 파일에 그려 둔 픽셀이 있다).</summary>
    Text,
    /// <summary>스마트 오브젝트('SoLd'·'SoLE'·'PlLd' — 파일에 그려 둔 픽셀이 있다).</summary>
    SmartObject,
    /// <summary>채우기 레이어(단색·그라데이션·무늬 — 보통 픽셀이 없다).</summary>
    Fill,
    /// <summary>조정 레이어(레벨·곡선 … — 픽셀 채널의 내용은 정해져 있지 않다).</summary>
    Adjustment,
}

/// <summary>블렌드 모드(레이어 기록의 4글자 키).</summary>
public enum PsdBlendMode
{
    Unknown,
    PassThrough,
    Normal,
    Dissolve,
    Darken,
    Multiply,
    ColorBurn,
    LinearBurn,
    DarkerColor,
    Lighten,
    Screen,
    ColorDodge,
    LinearDodge,
    LighterColor,
    Overlay,
    SoftLight,
    HardLight,
    VividLight,
    LinearLight,
    PinLight,
    HardMix,
    Difference,
    Exclusion,
    Subtract,
    Divide,
    Hue,
    Saturation,
    Color,
    Luminosity,
}

/// <summary>
/// 레이어 마스크(레이어 기록의 마스크 데이터 한 벌 — <see cref="PsdLayer.Mask"/>·<see cref="PsdLayer.UserMask"/>). 그림은 <see cref="PsdFile.ReadMask(PsdLayer, PsdMask, Rectangle, CancellationToken)"/>로 읽는다.
/// </summary>
/// <param name="Rect">마스크 그림이 덮는 영역(문서 좌표 — 레이어와의 연결을 끊은 마스크도 문서 좌표). 이 밖은 <paramref name="DefaultColor"/>.</param>
/// <param name="DefaultColor">영역 밖의 값(0 = 가림, 255 = 보임).</param>
/// <param name="Disabled">마스크를 꺼 두었는지.</param>
/// <param name="RelativeToLayer">플래그 비트 0(사양의 "position relative to layer"). Photoshop 2021은 레이어와의 연결을 끊은 마스크에 세운다.</param>
/// <param name="Invert">합성할 때 뒤집는지(예전 플래그).</param>
/// <param name="FromVector">벡터 마스크를 그려 만든 그림인지(벡터 마스크만 있거나, 사용자 마스크와 합쳐 그린 것).</param>
/// <param name="Density">사용자 마스크 농도(0~255, 255 = 그대로). 그림에는 입혀 있지 않다: 보이는 값 = 255 − (255 − 값) × 농도 ÷ 255.</param>
public sealed record PsdMask(Rectangle Rect, byte DefaultColor, bool Disabled, bool RelativeToLayer, bool Invert, bool FromVector, byte Density)
{
    /// <summary>벡터 마스크 농도(0~255, 255 = 그대로 — <see cref="Density"/>와 같은 식). 그림에는 입혀 있지 않다.</summary>
    public byte VectorDensity { get; init; } = 255;
    /// <summary>사용자 마스크 페더(가장자리를 흐리는 반지름, 픽셀 — 0 = 없음). 그림에는 입혀 있지 않다.</summary>
    public double Feather { get; init; }
    /// <summary>벡터 마스크 페더(픽셀 — 0 = 없음). 그림에는 입혀 있지 않다.</summary>
    public double VectorFeather { get; init; }

    internal PsdFile.ChannelRef? Channel { get; init; }

    /// <summary>마스크 그림 데이터가 파일에 있는지.</summary>
    public bool HasData => Channel is not null && Rect is { Width: > 0, Height: > 0 };
}

/// <summary>PSD 레이어 기록 하나(파일 순서 = 아래 → 위). 그림은 <see cref="PsdFile.ReadLayerImage"/>로 읽는다.</summary>
public sealed class PsdLayer
{
    internal PsdLayer(string name) => Name = name;

    /// <summary>이름(유니코드 이름 'luni'가 있으면 그것, 없으면 파스칼 이름).</summary>
    public string Name { get; internal set; }
    /// <summary>그림이 덮는 영역(문서 좌표 — 문서 밖으로 나가도 됨). 픽셀이 없으면 빈 사각형.</summary>
    public Rectangle Rect { get; internal set; }
    public PsdSection Section { get; internal set; }
    public PsdLayerKind Kind { get; internal set; }
    /// <summary>블렌드 키 4글자(그룹은 'lsct'의 키).</summary>
    public string BlendKey { get; internal set; } = "norm";
    public PsdBlendMode BlendMode { get; internal set; } = PsdBlendMode.Normal;
    /// <summary>불투명도 0~255.</summary>
    public byte Opacity { get; internal set; } = 255;
    /// <summary>칠 불투명도('iOpa', 0~255) — 레이어 스타일을 뺀 그림에만 곱한다.</summary>
    public byte FillOpacity { get; internal set; } = 255;
    /// <summary>아래 레이어에 클리핑하는지(기록의 클리핑 = 1).</summary>
    public bool Clipping { get; internal set; }
    public bool Visible { get; internal set; } = true;
    /// <summary>투명 픽셀 잠금.</summary>
    public bool TransparencyProtected { get; internal set; }
    /// <summary>
    /// 레이어 마스크(Photoshop이 레이어에 적용하는 그대로의 그림 — 채널 -2). 사용자 마스크만 있으면 그것, 벡터 마스크만 있으면 그것을 그려 둔 그림,
    /// 둘 다 있으면 둘을 합쳐(곱해) 그려 둔 그림이다(뒤의 두 경우 <see cref="PsdMask.FromVector"/>). 그룹 기록에도 있을 수 있다. 없으면 null.
    /// </summary>
    public PsdMask? Mask { get; internal set; }
    /// <summary>벡터 마스크와 함께 쓰인 사용자 마스크만 따로(채널 -3). 벡터 마스크가 없는 레이어는 null(<see cref="Mask"/>가 곧 사용자 마스크).</summary>
    public PsdMask? UserMask { get; internal set; }
    /// <summary>벡터 마스크('vmsk'·'vsms')가 있는지.</summary>
    public bool HasVectorMask { get; internal set; }
    /// <summary>레이어 스타일('lfx2'·'lmfx')이 있는지.</summary>
    public bool HasEffects { get; internal set; }

    internal PsdFile.ChannelRef[] Channels { get; set; } = [];

    /// <summary>그룹 기록(펼친·접은)인지.</summary>
    public bool IsGroup => Section is PsdSection.OpenGroup or PsdSection.ClosedGroup;

    /// <summary>색 채널 그림이 있는지(영역이 비지 않고 색 채널이 하나라도 있음).</summary>
    public bool HasPixels => Rect is { Width: > 0, Height: > 0 } && Array.Exists(Channels, c => c.Id >= 0);
}

/// <summary>
/// Photoshop 문서(PSD 버전 1, 큰 문서 PSB 버전 2) 읽기 — Adobe "Photoshop File Formats Specification"대로.
/// 여는 때에 머리·색 모드 데이터(인덱스 팔레트)·이미지 리소스(필요한 것만)·레이어 기록을 읽고, 그림은 달라는 것만 그때 푼다
/// (레이어 <see cref="ReadLayerImage"/>, 마스크 <see cref="ReadMask(PsdLayer, Rectangle, CancellationToken)"/>, 합성 그림 <see cref="ReadComposite"/>·<see cref="ReadCompositePreview"/>).
/// <para>색: RGB·회색·인덱스·비트맵은 그대로, CMYK·Lab은 프로필 없이 근사 변환, 듀오톤은 회색으로 읽는다(멀티채널은 읽지 않음).
/// 16비트는 8비트로 반올림, 32비트는 0~1로 자르고(선형 프로필이거나 프로필이 없으면 sRGB 곡선을 입혀) 8비트로 줄인다.</para>
/// <para>압축: 그대로·RLE(PackBits)·ZIP·예측 있는 ZIP. 남이 준 파일이므로 선언된 크기를 믿지 않는다: 그림 크기는 <see cref="PixelImage.MaxSize"/>까지,
/// 레이어 수는 <see cref="MaxLayers"/>까지, 구역·채널 길이는 파일 길이 안이어야 하고, 풀 때는 줄마다 정해진 길이만큼만 푼다(압축 폭탄이 메모리를 잡지 못함).
/// 틀린 값은 <see cref="InvalidDataException"/>으로 끝낸다.</para>
/// </summary>
public sealed class PsdFile : IDisposable
{
    /// <summary>읽는 레이어 기록 수 한도(Photoshop의 레이어 수 한도와 같음).</summary>
    public const int MaxLayers = 8000;

    /// <summary>레이어 기록 하나의 채널 수 한도(문서 채널 56 + 투명·마스크).</summary>
    private const int MaxLayerChannels = 64;

    /// <summary>레이어 영역 한 변의 한도(PSB 문서 크기 한도).</summary>
    private const int MaxLayerSide = 300_000;

    /// <summary>읽어 두는 ICC 프로필 길이 한도.</summary>
    private const int MaxProfileBytes = 16 << 20;

    private static readonly string[] LargeKeys = ["LMsk", "Lr16", "Lr32", "Layr", "Mt16", "Mt32", "Mtrn", "Alph", "FMsk", "lnk2", "FEid", "FXid", "PxSD", "cinf"];

    private static readonly string[] AdjustmentKeys =
        ["brit", "levl", "curv", "expA", "vibA", "hue ", "hue2", "blnc", "blwh", "phfl", "mixr", "clrL", "nvrt", "post", "thrs", "grdm", "selc"];

    internal sealed record ChannelRef(int Id, long Offset, long Length);

    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly long _length;
    private readonly List<PsdLayer> _layers = [];
    private readonly List<ZLibStream> _inflaters = [];
    private byte[]? _palette;
    private int _transparentIndex = -1;
    private bool _linearProfile = true;
    private long _imageData;

    /// <summary>큰 문서 형식(PSB, 버전 2)인지.</summary>
    public bool IsLargeDocument { get; private set; }
    /// <summary>문서 채널 수(알파·스폿 채널 포함).</summary>
    public int Channels { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    /// <summary>채널당 비트 수(1·8·16·32).</summary>
    public int Depth { get; private set; }
    public PsdColorMode ColorMode { get; private set; }
    /// <summary>레이어 기록들(파일 순서 = 아래 → 위, 그룹 구분 기록 포함).</summary>
    public IReadOnlyList<PsdLayer> Layers => _layers;
    /// <summary>합성 그림의 첫 알파 채널이 투명도인지(레이어 수가 음수로 적혔거나 'Mtrn'·'Mt16'·'Mt32' 블록이 있는 파일).</summary>
    public bool HasTransparency { get; private set; }
    /// <summary>합성 그림이 진짜인지(버전 정보 리소스의 hasRealMergedData — "호환성 최대화"를 끈 파일은 false). 리소스가 없으면 true.</summary>
    public bool HasRealComposite { get; private set; } = true;
    /// <summary>합성 그림 데이터가 파일에 있는지.</summary>
    public bool HasComposite => _imageData > 0 && _length - _imageData >= 2;

    /// <summary>색 모드의 색 채널 수(알파 제외).</summary>
    public int ColorChannels => ColorMode switch
    {
        PsdColorMode.Rgb or PsdColorMode.Lab => 3,
        PsdColorMode.Cmyk => 4,
        _ => 1,
    };

    /// <summary>색도 투명도도 아닌 문서 채널 수(저장한 선택 영역·스폿 색 — 읽지 않는다).</summary>
    public int ExtraChannels => Math.Max(0, Channels - ColorChannels - (HasTransparency ? 1 : 0));

    /// <summary>첫 바이트가 PSD 서명인지.</summary>
    public static bool IsPsd(ReadOnlySpan<byte> header) => header.Length >= 4 && header[..4].SequenceEqual("8BPS"u8);

    public static PsdFile Open(string path)
    {
        var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try { return new PsdFile(fs, leaveOpen: false); }
        catch
        {
            fs.Dispose();
            throw;
        }
    }

    /// <summary>찾기(Seek)가 되는 스트림에서 읽는다.</summary>
    public static PsdFile Open(Stream stream, bool leaveOpen = false) => new(stream, leaveOpen);

    private PsdFile(Stream stream, bool leaveOpen)
    {
        if (!stream.CanSeek) throw new ArgumentException(null, nameof(stream));
        _stream = stream is MemoryStream or BufferedStream ? stream : new BufferedStream(stream, 1 << 16);
        _leaveOpen = leaveOpen;
        _length = stream.Length;
        ReadStructure();
    }

    public void Dispose()
    {
        CloseInflaters();
        if (!_leaveOpen) _stream.Dispose();
    }

    /// <summary>그림 하나를 읽는 동안 연 ZIP 풀기를 닫는다.</summary>
    private void CloseInflaters()
    {
        foreach (var inflater in _inflaters) inflater.Dispose();
        _inflaters.Clear();
    }

    private ZLibStream Inflate(long data, long length)
    {
        var inflater = new ZLibStream(new Slice(this, data, length), CompressionMode.Decompress);
        _inflaters.Add(inflater);
        return inflater;
    }

    // ───────────── 기본 읽기 ─────────────

    private static InvalidDataException Truncated() => new(CoreStrings.Psd_Truncated);

    private long Pos => _stream.Position;

    private void Seek(long pos)
    {
        if (pos < 0 || pos > _length) throw Truncated();
        _stream.Position = pos;
    }

    private void Read(Span<byte> buffer)
    {
        if (_stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) < buffer.Length) throw Truncated();
    }

    private byte U8()
    {
        int b = _stream.ReadByte();
        return b < 0 ? throw Truncated() : (byte)b;
    }

    private ushort U16()
    {
        Span<byte> b = stackalloc byte[2];
        Read(b);
        return BinaryPrimitives.ReadUInt16BigEndian(b);
    }

    private short I16() => (short)U16();

    private uint U32()
    {
        Span<byte> b = stackalloc byte[4];
        Read(b);
        return BinaryPrimitives.ReadUInt32BigEndian(b);
    }

    private int I32() => (int)U32();

    /// <summary>길이 칸: PSD는 4바이트, PSB에서 <paramref name="wide"/>인 칸은 8바이트. 파일보다 긴 값은 잘린 파일로 본다.</summary>
    private long Len(bool wide)
    {
        if (!wide) return U32();
        Span<byte> b = stackalloc byte[8];
        Read(b);
        ulong v = BinaryPrimitives.ReadUInt64BigEndian(b);
        return v > (ulong)_length ? throw Truncated() : (long)v;
    }

    /// <summary>지금 자리에서 <paramref name="length"/>바이트짜리 구역의 끝. <paramref name="limit"/>를 넘으면 잘린 파일.</summary>
    private long EndOf(long length, long limit)
    {
        long start = Pos;
        if (length < 0 || length > limit - start) throw Truncated();
        return start + length;
    }

    private string Key()
    {
        Span<byte> b = stackalloc byte[4];
        Read(b);
        return Encoding.Latin1.GetString(b);
    }

    // ───────────── 구조 ─────────────

    private void ReadStructure()
    {
        Seek(0);
        Span<byte> head = stackalloc byte[26];
        int read = _stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        if (!IsPsd(head[..read])) throw new InvalidDataException(CoreStrings.Psd_InvalidFile);
        if (read < head.Length) throw Truncated();
        int version = BinaryPrimitives.ReadUInt16BigEndian(head[4..]);
        if (version is not (1 or 2)) throw new InvalidDataException(CoreStrings.FormatPsd_UnsupportedVersion(version: version));
        IsLargeDocument = version == 2;
        Channels = BinaryPrimitives.ReadUInt16BigEndian(head[12..]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(head[14..]), width = BinaryPrimitives.ReadUInt32BigEndian(head[18..]);
        Depth = BinaryPrimitives.ReadUInt16BigEndian(head[22..]);
        int mode = BinaryPrimitives.ReadUInt16BigEndian(head[24..]);
        if (width < 1 || height < 1 || Channels is < 1 or > 56) throw new InvalidDataException(CoreStrings.Psd_InvalidHeader);
        if (width > PixelImage.MaxSize || height > PixelImage.MaxSize)
            throw new InvalidDataException(CoreStrings.FormatPsd_ImageTooLarge(width: width, height: height, max: PixelImage.MaxSize));
        (Width, Height) = ((int)width, (int)height);
        if (mode is not (0 or 1 or 2 or 3 or 4 or 8 or 9))
            throw new InvalidDataException(CoreStrings.FormatPsd_UnsupportedColorMode(mode: mode == 7 ? "Multichannel" : mode.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        ColorMode = (PsdColorMode)mode;
        // 비트맵은 1비트뿐이고, 인덱스는 8비트뿐이다.
        bool depthFits = ColorMode switch
        {
            PsdColorMode.Bitmap => Depth == 1,
            PsdColorMode.Indexed => Depth == 8,
            _ => Depth is 8 or 16 or 32,
        };
        if (!depthFits) throw new InvalidDataException(CoreStrings.FormatPsd_UnsupportedDepth(depth: Depth));
        if (Channels < ColorChannels) throw new InvalidDataException(CoreStrings.Psd_InvalidHeader);

        // 색 모드 데이터: 인덱스 팔레트(빨강 256 · 초록 256 · 파랑 256).
        long end = EndOf(U32(), _length);
        if (ColorMode == PsdColorMode.Indexed)
        {
            if (end - Pos < 768) throw new InvalidDataException(CoreStrings.Psd_InvalidHeader);
            _palette = new byte[768];
            Read(_palette);
        }
        Seek(end);

        end = EndOf(U32(), _length);
        ReadResources(end);
        Seek(end);

        end = EndOf(Len(IsLargeDocument), _length);
        if (end > Pos) ReadLayerSection(end);
        _imageData = end;
    }

    /// <summary>이미지 리소스: 버전 정보(합성 그림이 진짜인지)·투명 인덱스·ICC 프로필만 읽고 나머지는 길이로 건너뛴다. 망가진 블록에서 멈춘다.</summary>
    private void ReadResources(long end)
    {
        Span<byte> sig = stackalloc byte[4];
        while (end - Pos >= 12)
        {
            Read(sig);
            if (!sig.SequenceEqual("8BIM"u8)) return;
            int id = U16();
            int nameLength = U8();
            long afterName = Pos + nameLength + ((nameLength & 1) == 0 ? 1 : 0);
            if (afterName + 4 > end) return;
            Seek(afterName);
            long size = U32(), data = Pos;
            if (size > end - data) return;
            switch (id)
            {
                case 1057 when size >= 5:
                    U32();
                    HasRealComposite = U8() != 0;
                    break;
                case 1047 when size >= 2:
                    _transparentIndex = U16();
                    break;
                case 1039 when size is >= 132 and <= MaxProfileBytes:
                    var profile = new byte[size];
                    Read(profile);
                    _linearProfile = IccIsLinear(profile);
                    break;
            }
            Seek(data + size + (size & 1));
            if (Pos > end) return;
        }
    }

    private void ReadLayerSection(long end)
    {
        long infoEnd = EndOf(Len(IsLargeDocument), end);
        if (infoEnd > Pos) ReadLayerInfo(infoEnd);
        Seek(infoEnd);
        if (end - Pos < 4) return;
        // 전역 레이어 마스크 정보(길이로 건너뜀)
        long maskLength = U32();
        if (maskLength > end - Pos) return;
        Seek(Pos + maskLength);
        // 추가 정보 블록: 16·32비트 문서의 레이어는 여기('Lr16'·'Lr32')에 있다.
        long at = Pos;
        while (TryBlock(at, end, out var key, out long data, out long length))
        {
            if (_layers.Count == 0 && key is "Lr16" or "Lr32" or "Layr" && length > 0)
            {
                Seek(data);
                ReadLayerInfo(data + length);
            }
            // 16·32비트 문서는 합성 그림의 투명도를 레이어 수의 부호 대신 이 블록으로 알린다.
            else if (key is "Mtrn" or "Mt16" or "Mt32") HasTransparency = true;
            if (NextBlock(data + length, end) is not { } next) break;
            at = next;
        }
    }

    /// <summary><paramref name="at"/>에 추가 정보 블록이 있으면 키와 데이터 범위를 돌려준다(범위가 <paramref name="end"/>를 넘으면 없는 것으로).</summary>
    private bool TryBlock(long at, long end, out string key, out long data, out long length)
    {
        (key, data, length) = ("", 0, 0);
        if (end - at < 12) return false;
        Seek(at);
        Span<byte> sig = stackalloc byte[4];
        Read(sig);
        if (!sig.SequenceEqual("8BIM"u8) && !sig.SequenceEqual("8B64"u8)) return false;
        key = Key();
        bool wide = IsLargeDocument && Array.IndexOf(LargeKeys, key) >= 0;
        if (wide && end - Pos < 8) return false;
        if (wide)
        {
            Span<byte> b = stackalloc byte[8];
            Read(b);
            ulong v = BinaryPrimitives.ReadUInt64BigEndian(b);
            if (v > (ulong)(end - Pos)) return false;
            length = (long)v;
        }
        else length = U32();
        data = Pos;
        return length <= end - data;
    }

    /// <summary>
    /// 블록 데이터 끝(<paramref name="after"/>) 뒤의 다음 블록 자리: 쓰는 프로그램마다 채움이 달라서(4바이트·짝수·없음) 서명이 있는 자리를 고른다. 없으면 null.
    /// </summary>
    private long? NextBlock(long after, long end)
    {
        Span<byte> sig = stackalloc byte[4];
        foreach (long at in (ReadOnlySpan<long>)[(after + 3) & ~3L, (after + 1) & ~1L, after])
        {
            if (end - at < 12) continue;
            Seek(at);
            Read(sig);
            if (sig.SequenceEqual("8BIM"u8) || sig.SequenceEqual("8B64"u8)) return at;
        }
        return null;
    }

    /// <summary>레이어 정보(레이어 수 · 기록들 · 채널 그림 데이터). 지금 자리에서 <paramref name="end"/>까지.</summary>
    private void ReadLayerInfo(long end)
    {
        if (end - Pos < 2) return;
        int count = I16();
        if (count < 0)
        {
            // 음수면 절댓값이 레이어 수이고 합성 그림의 첫 알파 채널이 투명도다.
            HasTransparency = true;
            count = -count;
        }
        if (count > MaxLayers) throw new InvalidDataException(CoreStrings.FormatPsd_TooManyLayers(count: count, max: MaxLayers));
        var lengths = new List<(int Id, long Length)>[count];
        var masks = new (PsdMask? First, PsdMask? Real)[count];
        Span<byte> sig = stackalloc byte[4];
        for (int i = 0; i < count; i++)
        {
            if (end - Pos < 34) throw Truncated();
            long top = I32(), left = I32(), bottom = I32(), right = I32();
            int channels = U16();
            if (bottom < top || right < left || bottom - top > MaxLayerSide || right - left > MaxLayerSide || channels > MaxLayerChannels)
                throw new InvalidDataException(CoreStrings.FormatPsd_InvalidLayer(index: i + 1));
            var layer = new PsdLayer("") { Rect = new Rectangle((int)left, (int)top, (int)(right - left), (int)(bottom - top)) };
            var list = lengths[i] = new List<(int, long)>(channels);
            for (int c = 0; c < channels; c++)
            {
                int id = I16();
                list.Add((id, Len(IsLargeDocument)));
            }
            Read(sig);
            if (!sig.SequenceEqual("8BIM"u8)) throw new InvalidDataException(CoreStrings.FormatPsd_InvalidLayer(index: i + 1));
            SetBlend(layer, Key());
            layer.Opacity = U8();
            layer.Clipping = U8() != 0;
            int flags = U8();
            layer.TransparencyProtected = (flags & 1) != 0;
            layer.Visible = (flags & 2) == 0;
            U8();
            long extraEnd = EndOf(U32(), end);
            masks[i] = ReadMaskData(extraEnd);
            // 블렌딩 범위(길이로 건너뜀)
            Seek(EndOf(U32(), extraEnd));
            layer.Name = ReadPascalName(extraEnd);
            ReadLayerBlocks(layer, extraEnd);
            Seek(extraEnd);
            _layers.Add(layer);
        }
        // 채널 그림 데이터는 기록들 뒤에 레이어 순서 · 채널 순서대로 이어진다. 길이의 합이 구역을 넘으면 틀린 파일.
        long at = Pos;
        for (int i = 0; i < count; i++)
        {
            var layer = _layers[_layers.Count - count + i];
            var refs = new ChannelRef[lengths[i].Count];
            for (int c = 0; c < refs.Length; c++)
            {
                var (id, length) = lengths[i][c];
                if (length > end - at) throw new InvalidDataException(CoreStrings.FormatPsd_ChannelLength(name: layer.Name));
                refs[c] = new ChannelRef(id, at, length);
                at += length;
            }
            layer.Channels = refs;
            // 채널 -2 = 적용되는 마스크(앞쪽 사각형), 벡터 마스크와 함께 쓰인 사용자 마스크는 따로 채널 -3과 뒤쪽 사각형이다.
            var (first, real) = masks[i];
            if (first is not null) layer.Mask = first with { Channel = Array.Find(refs, r => r.Id == -2) };
            if (real is not null) layer.UserMask = real with { Channel = Array.Find(refs, r => r.Id == -3) };
        }
    }

    /// <summary>
    /// 레이어 마스크 데이터(길이 0·20·36 이상): 사각형 · 기본색 · 플래그, 길이가 20이 아니면 따로 둔 사용자 마스크(플래그 · 기본색 · 사각형), 그 뒤에 마스크 매개변수(농도·페더).
    /// 사양 문서는 매개변수를 따로 둔 사용자 마스크 앞에 적어 놓았지만 Photoshop이 쓴 파일에는 뒤에 있다(Photoshop 2021이 쓴 파일로 확인 — 길이 20이면 채움 2바이트 자리).
    /// </summary>
    private (PsdMask? First, PsdMask? Real) ReadMaskData(long extraEnd)
    {
        long size = U32();
        if (size == 0) return default;
        long end = EndOf(size, extraEnd);
        if (size < 18)
        {
            Seek(end);
            return default;
        }
        var rect = ReadMaskRect();
        byte color = U8();
        int flags = U8();
        (Rectangle Rect, byte Color, int Flags)? real = null;
        if (size != 20 && end - Pos >= 18)
        {
            int realFlags = U8();
            byte realColor = U8();
            real = (ReadMaskRect(), realColor, realFlags);
        }
        byte density = 255, vectorDensity = 255;
        double feather = 0, vectorFeather = 0;
        if ((flags & 16) != 0 && end - Pos >= 1)
        {
            // 매개변수: 사용자 마스크 농도(1) · 페더(실수 8) · 벡터 마스크 농도(1) · 페더(실수 8) — 플래그가 선 것만 이 차례로
            int parameters = U8();
            if ((parameters & 1) != 0 && end - Pos >= 1) density = U8();
            if ((parameters & 2) != 0 && end - Pos >= 8) feather = Feather();
            if ((parameters & 4) != 0 && end - Pos >= 1) vectorDensity = U8();
            if ((parameters & 8) != 0 && end - Pos >= 8) vectorFeather = Feather();
        }
        Seek(end);
        PsdMask MaskOf(Rectangle area, byte background, int bits)
            => new(area, background, (bits & 2) != 0, (bits & 1) != 0, (bits & 4) != 0, (bits & 8) != 0, density)
            {
                VectorDensity = vectorDensity,
                Feather = feather,
                VectorFeather = vectorFeather,
            };
        return (MaskOf(rect, color, flags), real is { } r ? MaskOf(r.Rect, r.Color, r.Flags) : null);
    }

    /// <summary>마스크 페더(큰 끝 8바이트 실수, 픽셀): 수가 아니거나 음수면 0, 터무니없이 크면 1000으로 읽는다.</summary>
    private double Feather()
    {
        Span<byte> b = stackalloc byte[8];
        Read(b);
        double v = BinaryPrimitives.ReadDoubleBigEndian(b);
        return double.IsNaN(v) || v <= 0 ? 0 : Math.Min(v, 1000);
    }

    /// <summary>마스크 사각형(위·왼쪽·아래·오른쪽). 뒤집혔거나 너무 큰 값은 빈 사각형으로 읽는다(그림 없음).</summary>
    private Rectangle ReadMaskRect()
    {
        long top = I32(), left = I32(), bottom = I32(), right = I32();
        return bottom < top || right < left || bottom - top > MaxLayerSide || right - left > MaxLayerSide
            ? Rectangle.Empty
            : new Rectangle((int)left, (int)top, (int)(right - left), (int)(bottom - top));
    }

    /// <summary>파스칼 이름(길이 1바이트 + 글자, 4바이트 배수로 채움). UTF-8로 읽히지 않으면 Latin-1.</summary>
    private string ReadPascalName(long extraEnd)
    {
        if (extraEnd - Pos < 1) return "";
        int length = U8();
        if (length > extraEnd - Pos) throw Truncated();
        Span<byte> bytes = stackalloc byte[length];
        Read(bytes);
        long padded = Pos + ((4 - ((length + 1) & 3)) & 3);
        Seek(Math.Min(padded, extraEnd));
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
    }

    /// <summary>레이어 기록의 추가 정보 블록: 유니코드 이름·그룹 구분·칠 불투명도와 레이어 종류를 알리는 키. 나머지는 길이로 건너뛴다.</summary>
    private void ReadLayerBlocks(PsdLayer layer, long extraEnd)
    {
        long at = Pos;
        while (TryBlock(at, extraEnd, out var key, out long data, out long length))
        {
            switch (key)
            {
                case "luni" when length >= 4:
                    long units = U32();
                    if (units <= (length - 4) / 2)
                    {
                        var chars = new byte[units * 2];
                        Read(chars);
                        layer.Name = Encoding.BigEndianUnicode.GetString(chars);
                    }
                    break;
                case "lsct" or "lsdk" when length >= 4:
                    uint type = U32();
                    if (type <= 3) layer.Section = (PsdSection)type;
                    if (length >= 12)
                    {
                        Key();
                        SetBlend(layer, Key());
                    }
                    break;
                case "iOpa" when length >= 1:
                    layer.FillOpacity = U8();
                    break;
                case "TySh" or "tySh":
                    layer.Kind = PsdLayerKind.Text;
                    break;
                case "SoLd" or "SoLE" or "PlLd":
                    if (layer.Kind == PsdLayerKind.Pixels) layer.Kind = PsdLayerKind.SmartObject;
                    break;
                case "SoCo" or "GdFl" or "PtFl":
                    layer.Kind = PsdLayerKind.Fill;
                    break;
                case "vmsk" or "vsms":
                    layer.HasVectorMask = true;
                    break;
                case "lfx2" or "lmfx":
                    layer.HasEffects = true;
                    break;
                default:
                    if (Array.IndexOf(AdjustmentKeys, key) >= 0) layer.Kind = PsdLayerKind.Adjustment;
                    break;
            }
            if (NextBlock(data + length, extraEnd) is not { } next) break;
            at = next;
        }
        layer.Name = CleanName(layer.Name);
    }

    /// <summary>이름에서 제어 문자를 빼고 255자까지만 남긴다.</summary>
    private static string CleanName(string name)
    {
        var sb = new StringBuilder(Math.Min(name.Length, 255));
        foreach (char c in name)
        {
            if (sb.Length >= 255) break;
            if (!char.IsControl(c)) sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    private static void SetBlend(PsdLayer layer, string key)
    {
        layer.BlendKey = key;
        layer.BlendMode = key switch
        {
            "pass" => PsdBlendMode.PassThrough,
            "norm" => PsdBlendMode.Normal,
            "diss" => PsdBlendMode.Dissolve,
            "dark" => PsdBlendMode.Darken,
            "mul " => PsdBlendMode.Multiply,
            "idiv" => PsdBlendMode.ColorBurn,
            "lbrn" => PsdBlendMode.LinearBurn,
            "dkCl" => PsdBlendMode.DarkerColor,
            "lite" => PsdBlendMode.Lighten,
            "scrn" => PsdBlendMode.Screen,
            "div " => PsdBlendMode.ColorDodge,
            "lddg" => PsdBlendMode.LinearDodge,
            "lgCl" => PsdBlendMode.LighterColor,
            "over" => PsdBlendMode.Overlay,
            "sLit" => PsdBlendMode.SoftLight,
            "hLit" => PsdBlendMode.HardLight,
            "vLit" => PsdBlendMode.VividLight,
            "lLit" => PsdBlendMode.LinearLight,
            "pLit" => PsdBlendMode.PinLight,
            "hMix" => PsdBlendMode.HardMix,
            "diff" => PsdBlendMode.Difference,
            "smud" => PsdBlendMode.Exclusion,
            "fsub" => PsdBlendMode.Subtract,
            "fdiv" => PsdBlendMode.Divide,
            "hue " => PsdBlendMode.Hue,
            "sat " => PsdBlendMode.Saturation,
            "colr" => PsdBlendMode.Color,
            "lum " => PsdBlendMode.Luminosity,
            _ => PsdBlendMode.Unknown,
        };
    }

    /// <summary>ICC 프로필의 빨강(회색) 톤 곡선이 직선(감마 1)인지. 곡선을 찾지 못하면 false.</summary>
    private static bool IccIsLinear(ReadOnlySpan<byte> profile)
    {
        uint count = BinaryPrimitives.ReadUInt32BigEndian(profile[128..]);
        for (uint i = 0; i < count && 132 + (i + 1) * 12 <= (uint)profile.Length; i++)
        {
            var entry = profile.Slice((int)(132 + i * 12), 12);
            if (!entry[..4].SequenceEqual("rTRC"u8) && !entry[..4].SequenceEqual("kTRC"u8)) continue;
            uint offset = BinaryPrimitives.ReadUInt32BigEndian(entry[4..]), size = BinaryPrimitives.ReadUInt32BigEndian(entry[8..]);
            if (size < 12 || offset > (uint)profile.Length || size > (uint)profile.Length - offset) return false;
            var tag = profile.Slice((int)offset, (int)size);
            if (tag[..4].SequenceEqual("curv"u8))
            {
                uint points = BinaryPrimitives.ReadUInt32BigEndian(tag[8..]);
                return points == 0 || (points == 1 && size >= 14 && BinaryPrimitives.ReadUInt16BigEndian(tag[12..]) == 0x0100);
            }
            if (tag[..4].SequenceEqual("para"u8))
                return size >= 16 && BinaryPrimitives.ReadUInt16BigEndian(tag[8..]) == 0 && BinaryPrimitives.ReadUInt32BigEndian(tag[12..]) == 0x00010000;
            return false;
        }
        return false;
    }

    // ───────────── 그림 읽기 ─────────────

    /// <summary>
    /// 레이어 그림에서 <paramref name="keep"/>(문서 좌표)와 겹치는 부분(RGBA, 미리 곱하지 않은 알파). 왼쪽 위는 <c>Rectangle.Intersect(layer.Rect, keep)</c>의 자리다.
    /// 겹치는 곳이 없거나 색 채널이 없으면 null. <paramref name="keep"/>은 한 변이 <see cref="PixelImage.MaxSize"/> 이하여야 한다.
    /// </summary>
    public PixelImage? ReadLayerImage(PsdLayer layer, Rectangle keep, CancellationToken token = default)
    {
        var area = Rectangle.Intersect(layer.Rect, keep);
        if (area.Width < 1 || area.Height < 1 || !layer.HasPixels) return null;
        var part = new Rectangle(area.X - layer.Rect.X, area.Y - layer.Rect.Y, area.Width, area.Height);
        try
        {
            // 그림을 잡기 전에 채널들을 열어 길이를 본다(큰 영역을 선언하고 데이터가 없는 파일이 메모리를 잡지 못하게).
            var rows = new Dictionary<int, Rows>();
            foreach (var channel in layer.Channels)
                if (channel.Id is >= -1 and < 4) rows.TryAdd(channel.Id, OpenChannel(channel, layer.Rect.Width, layer.Rect.Height, layer.Name));
            var image = new PixelImage(area.Width, area.Height);
            Fill(MemoryMarshal.Cast<Color32, uint>(image.Pixels.AsSpan()), part, 1, layer.Rect.Width, rows.GetValueOrDefault, token);
            return image;
        }
        finally
        {
            CloseInflaters();
        }
    }

    /// <summary>
    /// 레이어 마스크(<see cref="PsdLayer.Mask"/>) 그림에서 <paramref name="keep"/>(문서 좌표)와 겹치는 부분(줄 순서 8비트 값, 0 = 가림)과 그 영역.
    /// 마스크 그림이 없거나 겹치지 않으면 null. 영역 밖은 <see cref="PsdMask.DefaultColor"/>다.
    /// </summary>
    public (Rectangle Rect, byte[] Data)? ReadMask(PsdLayer layer, Rectangle keep, CancellationToken token = default)
        => layer.Mask is { } mask ? ReadMask(layer, mask, keep, token) : null;

    /// <summary><paramref name="layer"/>의 마스크 한 벌(<see cref="PsdLayer.Mask"/> 또는 <see cref="PsdLayer.UserMask"/>)의 그림을 같은 방식으로 읽는다.</summary>
    public (Rectangle Rect, byte[] Data)? ReadMask(PsdLayer layer, PsdMask mask, Rectangle keep, CancellationToken token = default)
    {
        if (mask is not { HasData: true, Channel: { } channel }) return null;
        var area = Rectangle.Intersect(mask.Rect, keep);
        if (area.Width < 1 || area.Height < 1 || area.Width > PixelImage.MaxSize || area.Height > PixelImage.MaxSize) return null;
        try
        {
            var rows = OpenChannel(channel, mask.Rect.Width, mask.Rect.Height, layer.Name);
            var data = new byte[area.Width * area.Height];
            var raw = new byte[RowBytes(mask.Rect.Width)];
            var samples = Depth == 8 ? raw : new byte[mask.Rect.Width];
            for (int j = 0; j < area.Height; j++)
            {
                if ((j & 63) == 0) token.ThrowIfCancellationRequested();
                rows.Read(area.Y - mask.Rect.Y + j, raw);
                ToSamples(raw, samples, gamma: false);
                samples.AsSpan(area.X - mask.Rect.X, area.Width).CopyTo(data.AsSpan(j * area.Width));
            }
            return (area, data);
        }
        finally
        {
            CloseInflaters();
        }
    }

    /// <summary>
    /// 합성 그림(파일 끝의 그림 데이터 — 문서 크기, RGBA). 투명도가 있는 문서는 Photoshop이 흰 바탕에 섞어 둔 색을 원래 색으로 되돌린다.
    /// 합성 그림이 없으면 <see cref="InvalidDataException"/>.
    /// </summary>
    public PixelImage ReadComposite(CancellationToken token = default) => ReadCompositeScaled(1, token);

    /// <summary>
    /// 합성 그림을 긴 변이 <paramref name="maxSide"/> 이하가 되게 정수 간격으로 건너뛰며 읽은 그림(가장 가까운 픽셀 — 목록 썸네일용).
    /// 그대로·RLE로 적힌 파일은 필요한 줄만 읽는다.
    /// </summary>
    public PixelImage ReadCompositePreview(int maxSide, CancellationToken token = default)
        => ReadCompositeScaled(Math.Max(1, (Math.Max(Width, Height) + Math.Max(1, maxSide) - 1) / Math.Max(1, maxSide)), token);

    private PixelImage ReadCompositeScaled(int step, CancellationToken token)
    {
        if (!HasComposite) throw new InvalidDataException(CoreStrings.Psd_NoImage);
        PixelImage image;
        Span<uint> pixels;
        try
        {
            var planes = OpenComposite();
            image = new PixelImage((Width + step - 1) / step, (Height + step - 1) / step);
            pixels = MemoryMarshal.Cast<Color32, uint>(image.Pixels.AsSpan());
            Fill(pixels, new Rectangle(0, 0, Width, Height), step, Width,
                plane => plane >= 0 ? planes(plane) : HasTransparency && Channels > ColorChannels ? planes(ColorChannels) : null, token);
        }
        finally
        {
            CloseInflaters();
        }
        if (HasTransparency && Channels > ColorChannels && ColorMode != PsdColorMode.Indexed) RemoveWhiteMatte(pixels);
        return image;
    }

    /// <summary>
    /// 흰 바탕에 섞인 색을 되돌린다: 섞인 값 = 색 × 알파 + 흰색 × (1 − 알파). 모든 픽셀이 그 식을 만족할 때만(값 ≥ 255 − 알파) 되돌린다 —
    /// 색을 섞지 않고 적는 프로그램의 파일은 그대로 둔다.
    /// </summary>
    private static void RemoveWhiteMatte(Span<uint> pixels)
    {
        foreach (uint p in pixels)
        {
            int floor = 254 - (int)(p >> 24);
            if ((int)(p >> 16 & 255) < floor || (int)(p >> 8 & 255) < floor || (int)(p & 255) < floor) return;
        }
        for (int i = 0; i < pixels.Length; i++)
        {
            uint p = pixels[i];
            int a = (int)(p >> 24);
            if (a == 255) continue;
            if (a == 0)
            {
                pixels[i] = 0;
                continue;
            }
            int Back(uint v) => Math.Clamp((((int)v - 255) * 255 + a * 255 + a / 2) / a, 0, 255);
            pixels[i] = (uint)a << 24 | (uint)Back(p >> 16 & 255) << 16 | (uint)Back(p >> 8 & 255) << 8 | (uint)Back(p & 255);
        }
    }

    /// <summary>한 줄의 바이트 수(그대로일 때).</summary>
    private int RowBytes(int width) => Depth == 1 ? (width + 7) / 8 : checked(width * (Depth / 8));

    /// <summary>
    /// 색 채널들과 알파를 읽어 <paramref name="dest"/>(0xAARRGGBB)에 채운다. <paramref name="part"/>는 채널 그림(가로 <paramref name="width"/>) 안에서
    /// 읽을 영역, <paramref name="step"/>은 건너뛰는 간격, <paramref name="open"/>은 채널 번호(색 0…, 알파 -1) → 줄 읽기(없으면 null).
    /// 채널은 번호 순서로 읽는다(ZIP 합성 그림은 앞에서부터만 풀 수 있다).
    /// </summary>
    private void Fill(Span<uint> dest, Rectangle part, int step, int width, Func<int, Rows?> open, CancellationToken token)
    {
        int destWidth = (part.Width + step - 1) / step, destHeight = (part.Height + step - 1) / step;
        dest.Fill(0xFF000000);
        var raw = new byte[RowBytes(width)];
        var samples = Depth == 8 ? raw : new byte[width];
        int colors = ColorChannels;
        for (int plane = 0; plane <= colors; plane++)
        {
            bool alpha = plane == colors;
            if (open(alpha ? -1 : plane) is not { } rows) continue;
            for (int j = 0; j < destHeight; j++)
            {
                if ((j & 63) == 0) token.ThrowIfCancellationRequested();
                rows.Read(part.Y + j * step, raw);
                ToSamples(raw, samples, gamma: !alpha && Depth == 32 && _linearProfile);
                Store(samples.AsSpan(part.X), step, dest.Slice(j * destWidth, destWidth), alpha ? -1 : plane);
            }
        }
        if (ColorMode == PsdColorMode.Lab)
            for (int i = 0; i < dest.Length; i++) dest[i] = LabToRgb(dest[i]);
    }

    /// <summary>한 줄의 8비트 값들을 색 모드에 맞는 자리에 넣는다(<paramref name="plane"/>: 색 채널 번호, 알파는 -1).</summary>
    private void Store(ReadOnlySpan<byte> samples, int step, Span<uint> row, int plane)
    {
        if (plane < 0)
        {
            for (int i = 0, x = 0; i < row.Length; i++, x += step) row[i] = (row[i] & 0x00FFFFFF) | (uint)samples[x] << 24;
            return;
        }
        switch (ColorMode)
        {
            case PsdColorMode.Rgb or PsdColorMode.Lab:
            case PsdColorMode.Cmyk when plane < 3:
                int shift = 16 - 8 * plane;
                for (int i = 0, x = 0; i < row.Length; i++, x += step) row[i] |= (uint)samples[x] << shift;
                break;
            case PsdColorMode.Cmyk:
                // 파일의 CMYK 값은 뒤집혀 있어(255 = 잉크 없음) 색 × 검정 / 255가 RGB 근삿값이다.
                for (int i = 0, x = 0; i < row.Length; i++, x += step)
                {
                    uint p = row[i], k = samples[x];
                    row[i] = (p & 0xFF000000) | ((p >> 16 & 255) * k + 127) / 255 << 16 | ((p >> 8 & 255) * k + 127) / 255 << 8 | ((p & 255) * k + 127) / 255;
                }
                break;
            case PsdColorMode.Indexed:
                for (int i = 0, x = 0; i < row.Length; i++, x += step)
                {
                    int index = samples[x];
                    row[i] = index == _transparentIndex ? 0 : 0xFF000000 | (uint)_palette![index] << 16 | (uint)_palette[256 + index] << 8 | _palette[512 + index];
                }
                break;
            default:
                for (int i = 0, x = 0; i < row.Length; i++, x += step) row[i] |= samples[x] * 0x010101u;
                break;
        }
    }

    /// <summary>파일의 한 줄(큰 끝 16비트·32비트 실수·1비트)을 8비트 값으로 줄인다. 8비트면 같은 배열이라 아무것도 하지 않는다.</summary>
    private void ToSamples(byte[] raw, byte[] samples, bool gamma)
    {
        switch (Depth)
        {
            case 16:
                for (int x = 0; x < samples.Length; x++) samples[x] = (byte)(((raw[2 * x] << 8 | raw[2 * x + 1]) + 128) / 257);
                break;
            case 32:
                for (int x = 0; x < samples.Length; x++)
                {
                    float v = BinaryPrimitives.ReadSingleBigEndian(raw.AsSpan(4 * x));
                    v = float.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
                    if (gamma) v = v <= 0.0031308f ? 12.92f * v : 1.055f * MathF.Pow(v, 1 / 2.4f) - 0.055f;
                    samples[x] = (byte)(v * 255 + 0.5f);
                }
                break;
            case 1:
                // 비트맵: 1 = 검정
                for (int x = 0; x < samples.Length; x++) samples[x] = (raw[x >> 3] & 0x80 >> (x & 7)) != 0 ? (byte)0 : (byte)255;
                break;
        }
    }

    /// <summary>R·G·B 자리에 넣어 둔 L·a·b(8비트)를 sRGB로(D50 기준 Lab, 프로필 없이 근사).</summary>
    private static uint LabToRgb(uint p)
    {
        double l = (p >> 16 & 255) * 100.0 / 255, a = (int)(p >> 8 & 255) - 128, b = (int)(p & 255) - 128;
        double fy = (l + 16) / 116, fx = fy + a / 500, fz = fy - b / 200;
        static double Inverse(double f) => f * f * f > 0.008856 ? f * f * f : (116 * f - 16) / 903.3;
        double x = Inverse(fx) * 0.96422, y = Inverse(fy), z = Inverse(fz) * 0.82521;
        static uint Channel(double v)
        {
            v = Math.Clamp(v, 0, 1);
            v = v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (uint)(v * 255 + 0.5);
        }
        return (p & 0xFF000000)
            | Channel(3.1338561 * x - 1.6168667 * y - 0.4906146 * z) << 16
            | Channel(-0.9787684 * x + 1.9161415 * y + 0.0334540 * z) << 8
            | Channel(0.0719453 * x - 0.2289914 * y + 1.4052427 * z);
    }

    // ───────────── 채널 데이터(그대로·RLE·ZIP) ─────────────

    /// <summary>채널 그림의 줄 읽기. 줄 번호는 늘어나는 순서로만 부른다(ZIP은 앞에서부터 푼다).</summary>
    private abstract class Rows
    {
        public abstract void Read(int y, Span<byte> row);
    }

    private sealed class RawRows(PsdFile file, long start, int rowBytes) : Rows
    {
        public override void Read(int y, Span<byte> row)
        {
            file.Seek(start + (long)y * rowBytes);
            file.Read(row);
        }
    }

    /// <summary>RLE(PackBits): 줄마다 따로 압축돼 있어 필요한 줄만 푼다. <paramref name="offsets"/>[y] ~ [y + 1]이 그 줄의 압축 데이터.</summary>
    private sealed class RleRows(PsdFile file, long[] offsets, int first) : Rows
    {
        private byte[] _packed = [];

        public override void Read(int y, Span<byte> row)
        {
            long start = offsets[first + y];
            int length = (int)(offsets[first + y + 1] - start);
            if (_packed.Length < length) _packed = new byte[length];
            file.Seek(start);
            file.Read(_packed.AsSpan(0, length));
            if (!Unpack(_packed.AsSpan(0, length), row)) throw new InvalidDataException(CoreStrings.Psd_BadRle);
        }
    }

    /// <summary>ZIP(zlib) 스트림 하나를 줄 단위로 앞에서부터 푸는 상태. 여러 채널이 한 스트림에 이어져 있으면(합성 그림) 함께 쓴다.</summary>
    private sealed class ZipState(Stream inflate, int rowBytes, bool predict, int depth)
    {
        private long _next;
        private byte[]? _planar;

        public void Read(long row, Span<byte> dest)
        {
            try
            {
                for (; _next <= row; _next++)
                    if (inflate.ReadAtLeast(dest[..rowBytes], rowBytes, throwOnEndOfStream: false) < rowBytes) throw new InvalidDataException(CoreStrings.Psd_BadZip);
            }
            catch (InvalidDataException ex) when (ex.Message != CoreStrings.Psd_BadZip)
            {
                throw new InvalidDataException(CoreStrings.Psd_BadZip, ex);
            }
            if (!predict) return;
            switch (depth)
            {
                case 16:
                    for (int i = 2; i < rowBytes; i += 2)
                    {
                        int v = (dest[i] << 8 | dest[i + 1]) + (dest[i - 2] << 8 | dest[i - 1]);
                        dest[i] = (byte)(v >> 8);
                        dest[i + 1] = (byte)v;
                    }
                    break;
                case 32:
                    // 바이트 단위 차분을 되돌린 뒤, 자릿수별로 모아 둔 바이트(모든 값의 첫 바이트 … 넷째 바이트)를 값마다 다시 엮는다.
                    for (int i = 1; i < rowBytes; i++) dest[i] += dest[i - 1];
                    _planar ??= new byte[rowBytes];
                    dest[..rowBytes].CopyTo(_planar);
                    int width = rowBytes / 4;
                    for (int x = 0; x < width; x++)
                    {
                        dest[4 * x] = _planar[x];
                        dest[4 * x + 1] = _planar[width + x];
                        dest[4 * x + 2] = _planar[2 * width + x];
                        dest[4 * x + 3] = _planar[3 * width + x];
                    }
                    break;
                default:
                    for (int i = 1; i < rowBytes; i++) dest[i] += dest[i - 1];
                    break;
            }
        }
    }

    private sealed class ZipRows(ZipState state, long firstRow) : Rows
    {
        public override void Read(int y, Span<byte> row) => state.Read(firstRow + y, row);
    }

    /// <summary>파일의 한 구간만 읽는 스트림(ZIP 풀기에 넘김).</summary>
    private sealed class Slice(PsdFile file, long start, long length) : Stream
    {
        private long _at;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get => _at; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            int n = (int)Math.Min(buffer.Length, length - _at);
            if (n <= 0) return 0;
            file._stream.Position = start + _at;
            n = file._stream.Read(buffer[..n]);
            _at += n;
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>PackBits 한 줄을 푼다: <paramref name="row"/>를 정확히 채워야 한다(모자라거나 넘치면 false). 줄 끝의 채움 바이트는 무시한다.</summary>
    internal static bool Unpack(ReadOnlySpan<byte> packed, Span<byte> row)
    {
        int s = 0, d = 0;
        while (d < row.Length)
        {
            if (s >= packed.Length) return false;
            int n = (sbyte)packed[s++];
            if (n >= 0)
            {
                int count = n + 1;
                if (count > packed.Length - s || count > row.Length - d) return false;
                packed.Slice(s, count).CopyTo(row[d..]);
                s += count;
                d += count;
            }
            else if (n != -128)
            {
                int count = 1 - n;
                if (s >= packed.Length || count > row.Length - d) return false;
                row.Slice(d, count).Fill(packed[s++]);
                d += count;
            }
        }
        return true;
    }

    /// <summary>
    /// 레이어 채널(압축 방식 2바이트 + 데이터)의 줄 읽기. 그대로면 길이가 그림 크기와 맞아야 하고, RLE면 줄 길이 표가 채널 길이 안이어야 한다.
    /// </summary>
    private Rows OpenChannel(ChannelRef channel, int width, int height, string layerName)
    {
        InvalidDataException Mismatch() => new(CoreStrings.FormatPsd_ChannelLength(name: layerName));
        if (channel.Length < 2) throw Mismatch();
        Seek(channel.Offset);
        int compression = U16();
        long data = channel.Offset + 2, length = channel.Length - 2;
        int rowBytes = RowBytes(width);
        switch (compression)
        {
            case 0:
                if (length < (long)rowBytes * height) throw Mismatch();
                return new RawRows(this, data, rowBytes);
            case 1:
                return new RleRows(this, RleOffsets(data, length, height, rowBytes, Mismatch), 0);
            case 2 or 3:
                CheckZipRatio(length, (long)rowBytes * height);
                return new ZipRows(new ZipState(Inflate(data, length), rowBytes, compression == 3, Depth), 0);
            default:
                throw new InvalidDataException(CoreStrings.FormatPsd_BadCompression(value: compression));
        }
    }

    /// <summary>
    /// RLE 줄 길이 표(<paramref name="rows"/>줄, PSD 2바이트 · PSB 4바이트)를 읽어 줄마다의 시작 자리(끝 포함 rows + 1개)로 바꾼다.
    /// 표와 줄들이 <paramref name="length"/> 안에 들어가지 않거나 줄 하나가 풀 크기에 견줘 터무니없이 길거나 짧으면(PackBits는 2바이트로 128바이트까지만 낸다) 틀린 파일.
    /// </summary>
    private long[] RleOffsets(long data, long length, long rows, int rowBytes, Func<InvalidDataException> mismatch)
    {
        int width = IsLargeDocument ? 4 : 2;
        if (length < rows * width) throw mismatch();
        var table = new byte[rows * width];
        Seek(data);
        Read(table);
        var offsets = new long[rows + 1];
        long at = data + table.Length, end = data + length, longest = 2L * rowBytes + 2, shortest = 2L * ((rowBytes + 127) / 128);
        for (int y = 0; y < rows; y++)
        {
            offsets[y] = at;
            long n = width == 4 ? BinaryPrimitives.ReadUInt32BigEndian(table.AsSpan(4 * y)) : BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(2 * y));
            if (n > longest || n < shortest) throw new InvalidDataException(CoreStrings.Psd_BadRle);
            at += n;
            if (at > end) throw mismatch();
        }
        offsets[rows] = at;
        return offsets;
    }

    /// <summary>ZIP 데이터가 풀 크기를 낼 수 있는 길이인지(deflate는 1032배까지만 줄인다). 그림을 잡기 전에 압축 폭탄을 거른다.</summary>
    private static void CheckZipRatio(long packed, long unpacked)
    {
        if (packed * 1032 < unpacked) throw new InvalidDataException(CoreStrings.Psd_BadZip);
    }

    /// <summary>합성 그림(압축 방식 2바이트 + 모든 채널이 차례로)의 채널 번호 → 줄 읽기. 채널은 번호가 늘어나는 순서로만 연다.</summary>
    private Func<int, Rows> OpenComposite()
    {
        Seek(_imageData);
        int compression = U16();
        long data = _imageData + 2, length = _length - data;
        int rowBytes = RowBytes(Width);
        switch (compression)
        {
            case 0:
                if (length < (long)rowBytes * Height * ColorChannels) throw Truncated();
                return plane => (long)rowBytes * Height * (plane + 1) > length ? throw Truncated() : new RawRows(this, data + (long)rowBytes * Height * plane, rowBytes);
            case 1:
                var offsets = RleOffsets(data, length, (long)Height * Channels, rowBytes, Truncated);
                return plane => new RleRows(this, offsets, plane * Height);
            case 2 or 3:
                CheckZipRatio(length, (long)rowBytes * Height * ColorChannels);
                var state = new ZipState(Inflate(data, length), rowBytes, compression == 3, Depth);
                return plane => new ZipRows(state, (long)plane * Height);
            default:
                throw new InvalidDataException(CoreStrings.FormatPsd_BadCompression(value: compression));
        }
    }
}
