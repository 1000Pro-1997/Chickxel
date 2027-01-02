using System.Drawing;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace GuideShots;

/// <summary>
/// 파일 장 PSD 열기(files-psd) 예시 문서: 기사 병아리를 레이어로 나눈 Photoshop 문서(8비트 RGB, 압축 없음)를 직접 쓴다.
/// 레이어(위에서부터): 그룹 Knight(Sword · Helmet · Body) · Shadow(곱하기, 불투명도 45%) · Background(하늘색으로 채움). 합성 그림도 함께 쓴다(파일 목록 썸네일용).
/// </summary>
internal static class PsdSample
{
    /// <summary>캔버스 크기와 병아리(투구 포함 14×16)의 왼쪽 위 자리 — <see cref="ChangelogClips.ChickDocument"/>의 기사 병아리와 같다.</summary>
    private const int W = 24, H = 20, ChickX = 3, ChickY = 2;

    private sealed record LayerRec(string Name, Rectangle Rect, PixelImage? Image, string Blend = "norm", byte Opacity = 255, int? Section = null);

    /// <summary><paramref name="path"/>에 PSD를 쓴다.</summary>
    public static void Write(string path)
    {
        string Mascot(string name) => Path.Combine(ShotKit.Root, "docs", "assets", "mascot", name + ".png");
        var body = PngIO.Load(Mascot("chick-original"));
        var helmet = PngIO.Load(Mascot("chick-knight")).Crop(new Rectangle(0, 0, body.Width, 7));
        var sword = ChangelogClips.DrawSword();
        var background = new PixelImage(W, H);
        Array.Fill(background.Pixels, new Color32(0xBF, 0xE3, 0xF2));
        // 발밑 그림자: 두 줄짜리 납작한 타원(곱하기로 바탕을 어둡게)
        var shadow = new PixelImage(12, 2);
        for (int x = 1; x < 11; x++) shadow.Set(x, 0, new Color32(0x5A, 0x3D, 0x00));
        for (int x = 0; x < 12; x++) shadow.Set(x, 1, new Color32(0x5A, 0x3D, 0x00));

        var bodyRect = new Rectangle(ChickX, ChickY + 3, body.Width, body.Height);
        var shadowRect = new Rectangle(ChickX + 1, bodyRect.Bottom - 1, shadow.Width, shadow.Height);
        // PSD 레이어 기록은 아래에서 위로: 그룹은 끝 표시(</Layer group>)가 먼저, 그룹 이름 기록이 자식들 위에 온다.
        LayerRec[] layers =
        [
            new("Background", new Rectangle(0, 0, W, H), background),
            new("Shadow", shadowRect, shadow, "mul ", 115),
            new("</Layer group>", Rectangle.Empty, null, Section: 3),
            new("Body", bodyRect, body),
            new("Helmet", new Rectangle(ChickX, ChickY, helmet.Width, helmet.Height), helmet),
            new("Sword", new Rectangle(ChickX + body.Width, ChickY + 1, sword.Width, sword.Height), sword),
            new("Knight", Rectangle.Empty, null, Section: 1),
        ];

        var b = new Big();
        b.Text("8BPS").U16(1).Bytes(new byte[6]).U16(3).U32(H).U32(W).U16(8).U16(3); // RGB 8비트, 채널 3개(합성 그림)
        b.U32(0); // 색 모드 데이터
        b.U32(0); // 이미지 리소스
        var info = LayerInfo(layers);
        var section = new Big();
        section.U32(info.Length).Bytes(info).U32(0); // 레이어 정보 + 전역 레이어 마스크(없음)
        b.U32(section.Length).Bytes(section.ToArray());
        // 합성 그림: 압축 없음, 채널별(R·G·B) 평면
        var flat = Composite(layers);
        b.U16(0);
        for (int c = 0; c < 3; c++)
            foreach (var px in flat.Pixels)
                b.U8(c switch { 0 => px.R, 1 => px.G, _ => px.B });
        File.WriteAllBytes(path, b.ToArray());
    }

    private static byte[] LayerInfo(IReadOnlyList<LayerRec> layers)
    {
        var b = new Big();
        b.U16(layers.Count);
        var channelData = new List<byte[]>();
        foreach (var l in layers)
        {
            var r = l.Rect;
            b.U32(r.Top).U32(r.Left).U32(r.Bottom).U32(r.Right).U16(4);
            foreach (int id in new[] { -1, 0, 1, 2 })
            {
                var data = Channel(l.Image, id);
                channelData.Add(data);
                b.U16(id & 0xFFFF).U32(data.Length);
            }
            // 플래그: 그룹 기록은 '픽셀 데이터 없음'(비트 3·4)
            b.Text("8BIM").Text(l.Blend).U8(l.Opacity).U8(0).U8(l.Section is null ? 0 : 0x18).U8(0);
            var extra = new Big();
            extra.U32(0).U32(0); // 레이어 마스크 없음, 섞기 범위 없음
            var name = Encoding.ASCII.GetBytes(l.Name);
            extra.U8(name.Length).Bytes(name).Bytes(new byte[(4 - ((name.Length + 1) & 3)) & 3]);
            if (l.Section is { } kind)
            {
                var lsct = new Big().U32(kind).Text("8BIM").Text("pass").ToArray();
                extra.Text("8BIM").Text("lsct").U32(lsct.Length).Bytes(lsct);
            }
            b.U32(extra.Length).Bytes(extra.ToArray());
        }
        foreach (var data in channelData) b.Bytes(data);
        if (b.Length % 2 != 0) b.U8(0);
        return b.ToArray();
    }

    /// <summary>채널 하나: 압축 방식(0 = 없음) + 줄마다 바이트. 그림이 없는 기록은 압축 방식만.</summary>
    private static byte[] Channel(PixelImage? image, int id)
    {
        var o = new List<byte> { 0, 0 };
        if (image is null) return [.. o];
        foreach (var px in image.Pixels)
            o.Add(id switch { -1 => px.A, 0 => px.R, 1 => px.G, _ => px.B });
        return [.. o];
    }

    /// <summary>합성 그림(바탕이 불투명하므로 결과도 불투명): 보통 = 알파 섞기, 곱하기 = 바탕 × 색.</summary>
    private static PixelImage Composite(IReadOnlyList<LayerRec> layers)
    {
        var flat = new PixelImage(W, H);
        foreach (var l in layers)
        {
            if (l.Image is not { } img) continue;
            for (int y = 0; y < img.Height; y++)
                for (int x = 0; x < img.Width; x++)
                {
                    var s = img.Get(x, y);
                    int fx = l.Rect.X + x, fy = l.Rect.Y + y;
                    if (s.A == 0 || !flat.Contains(fx, fy)) continue;
                    var d = flat.Get(fx, fy);
                    double a = s.A / 255.0 * (l.Opacity / 255.0);
                    byte Mix(byte dst, byte src)
                    {
                        double top = l.Blend == "mul " ? dst * src / 255.0 : src;
                        return (byte)Math.Round(dst + (top - dst) * a);
                    }
                    flat.Set(fx, fy, d.A == 0 ? s : new Color32(Mix(d.R, s.R), Mix(d.G, s.G), Mix(d.B, s.B)));
                }
        }
        return flat;
    }

    /// <summary>큰 끝(big-endian) 바이트 쓰기.</summary>
    private sealed class Big
    {
        private readonly MemoryStream _stream = new();

        public long Length => _stream.Length;

        public Big U8(int v)
        {
            _stream.WriteByte((byte)v);
            return this;
        }

        public Big U16(int v) => U8(v >> 8).U8(v);
        public Big U32(long v) => U16((int)(v >> 16) & 0xFFFF).U16((int)v & 0xFFFF);
        public Big Text(string s) => Bytes(Encoding.Latin1.GetBytes(s));

        public Big Bytes(ReadOnlySpan<byte> bytes)
        {
            _stream.Write(bytes);
            return this;
        }

        public byte[] ToArray() => _stream.ToArray();
    }
}
