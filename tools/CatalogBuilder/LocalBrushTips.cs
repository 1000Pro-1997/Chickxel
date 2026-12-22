using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace CatalogBuilder;

/// <summary>
/// 상점에 올리는 공식 브러시 모양(<c>--brush-tips &lt;폴더&gt;</c>): 코드로 그린 도장 그림(투명도 포함). 모양마다 패키지(<c>chickxel.brush-tips.&lt;ID&gt;-&lt;버전&gt;.chickxel-asset</c>
/// — 모양 획 미리보기, 앱의 모든 언어로 이름·요약)와 서버의 공식 패키지 올리기(<c>chick up --catalog &lt;폴더&gt;</c>)가 읽는 목록 <c>index.json</c>을 쓴다.
/// 쓴 뒤 앱의 패키지 검사(엄격)로 다시 읽어 같은 모양인지 본다.
/// </summary>
internal static class LocalBrushTips
{
    private const string Prefix = "chickxel.brush-tips.";
    private const string Version = "1.0.0";

    private static readonly string[] Languages = ["ko", "ja", "zh-Hans", "zh-Hant", "es", "fr", "de", "pt-BR", "ru", "tr", "id", "vi", "th"];

    private sealed record Item(string Id, string Name, string Description, string[] Translations, string[] Tags, Func<PixelImage> Draw);

    private static readonly Color32 Ink = new(0, 0, 0);

    /// <summary>크기 <paramref name="w"/>×<paramref name="h"/> 그림에 칸마다 불투명도(0~1)를 칠한다.</summary>
    private static PixelImage Paint(int w, int h, Func<double, double, double> alpha)
    {
        var img = new PixelImage(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double a = Math.Clamp(alpha(x + 0.5, y + 0.5), 0, 1);
                if (a > 0.02) img.Set(x, y, Ink.WithAlpha((byte)Math.Round(a * 255)));
            }
        return img;
    }

    private static double Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65536.0;
        }
    }

    private static bool InPolygon(double x, double y, (double X, double Y)[] p)
    {
        bool inside = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if ((p[i].Y > y) != (p[j].Y > y) && x < (p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
        return inside;
    }

    private static PixelImage Star()
    {
        var pts = Enumerable.Range(0, 10).Select(i =>
        {
            double r = i % 2 == 0 ? 7.6 : 3.2, a = -Math.PI / 2 + i * Math.PI / 5;
            return (8 + r * Math.Cos(a), 8.3 + r * Math.Sin(a));
        }).ToArray();
        return Paint(16, 16, (x, y) => InPolygon(x, y, pts) ? 1 : 0);
    }

    private static PixelImage Heart() => Paint(15, 14, (x, y) =>
    {
        if ((x - 4.3) * (x - 4.3) + (y - 4.6) * (y - 4.6) <= 13.5 || (x - 10.7) * (x - 10.7) + (y - 4.6) * (y - 4.6) <= 13.5) return 1;
        return InPolygon(x, y, [(0.9, 5.6), (14.1, 5.6), (7.5, 13.6)]) ? 1 : 0;
    });

    private static PixelImage Leaf() => Paint(10, 16, (x, y) =>
    {
        double t = (y - 0.5) / 15, half = Math.Sin(Math.PI * Math.Clamp(t, 0, 1)) * 4.4;
        if (Math.Abs(x - 5) <= half) return Math.Abs(x - 5) < 0.6 && t > 0.15 ? 0.55 : 1;
        return Math.Abs(x - 5) < 0.6 && y > 13 ? 1 : 0;
    });

    private static PixelImage Grass() => Paint(13, 16, (x, y) =>
    {
        foreach (var (bx, lean, len) in new[] { (3.0, -2.5, 12.0), (6.5, 0.5, 15.0), (9.5, 2.5, 11.0) })
        {
            double t = (16 - y) / len;
            if (t < 0 || t > 1) continue;
            double cx = bx + lean * t * t, w = 1.3 * (1 - t) + 0.3;
            if (Math.Abs(x - cx) <= w) return 1;
        }
        return 0;
    });

    private static PixelImage Splatter() => Paint(16, 16, (x, y) =>
    {
        double d = Math.Sqrt((x - 8) * (x - 8) + (y - 8) * (y - 8));
        if (d < 3.6 + Hash((int)(Math.Atan2(y - 8, x - 8) * 3), 0, 3) * 1.8) return 1;
        foreach (var (dx, dy, r) in new[] { (2.5, 3.0, 1.2), (13.0, 4.0, 1.0), (12.5, 12.5, 1.4), (3.5, 13.0, 0.9), (8.0, 1.5, 0.8), (14.5, 9.0, 0.7) })
            if ((x - dx) * (x - dx) + (y - dy) * (y - dy) <= r * r + 0.3) return 1;
        return 0;
    });

    private static PixelImage Cloud() => Paint(16, 12, (x, y) =>
    {
        double v = 0;
        foreach (var (cx, cy, r) in new[] { (5.0, 7.0, 4.2), (9.5, 5.5, 4.8), (12.5, 8.0, 3.2) })
            v = Math.Max(v, 1 - Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r);
        return Math.Clamp(v * 2.2, 0, 1);
    });

    private static PixelImage Sparkle() => Paint(15, 15, (x, y) =>
    {
        double dx = Math.Abs(x - 7.5), dy = Math.Abs(y - 7.5);
        double cross = Math.Max(1 - dx / 1.1 - dy / 7.5, 1 - dy / 1.1 - dx / 7.5);
        double glow = 1 - Math.Sqrt(dx * dx + dy * dy) / 3.2;
        return Math.Max(cross * 1.6, glow * 0.8);
    });

    private static PixelImage Bristle() => Paint(16, 9, (x, y) =>
    {
        int col = (int)x;
        if (col % 2 == 1) return 0;
        double top = 1 + Hash(col, 1, 9) * 3, bottom = 8 - Hash(col, 2, 9) * 3;
        return y >= top && y <= bottom ? 0.6 + Hash(col, 3, 9) * 0.4 : 0;
    });

    private static PixelImage Chalk() => Paint(12, 12, (x, y) =>
    {
        double d = Math.Sqrt((x - 6) * (x - 6) + (y - 6) * (y - 6));
        if (d > 5.8) return 0;
        return Hash((int)x, (int)y, 21) < 0.55 ? 0.35 + Hash((int)x, (int)y, 22) * 0.65 : 0;
    });

    private static PixelImage Ring() => Paint(13, 13, (x, y) =>
    {
        double d = Math.Sqrt((x - 6.5) * (x - 6.5) + (y - 6.5) * (y - 6.5));
        return d is >= 4.2 and <= 6.3 ? 1 : 0;
    });

    private static PixelImage Raindrop() => Paint(9, 14, (x, y) =>
    {
        double cy = 9.5, r = 3.8;
        if ((x - 4.5) * (x - 4.5) + (y - cy) * (y - cy) <= r * r) return y < cy - 1 ? 0.85 : 1;
        double t = (cy - y) / (cy - 0.5);
        return t is > 0 and <= 1 && Math.Abs(x - 4.5) <= r * (1 - t) ? 0.85 : 0;
    });

    private static PixelImage Snowflake() => Paint(15, 15, (x, y) =>
    {
        double dx = x - 7.5, dy = y - 7.5, d = Math.Sqrt(dx * dx + dy * dy);
        if (d > 7.2) return 0;
        for (int k = 0; k < 6; k++)
        {
            double a = k * Math.PI / 3, ux = Math.Cos(a), uy = Math.Sin(a);
            double along = dx * ux + dy * uy, across = Math.Abs(dy * ux - dx * uy);
            if (along >= 0 && across < 0.7) return 1;
            if (along is > 3.5 and < 5.5 && across < 2.2 && Math.Abs(across - (along - 3.5)) < 0.8) return 1;
        }
        return 0;
    });

    private static string[] T(params string[] items) => items;

    private static IReadOnlyList<Item> Items { get; } =
    [
        new("star", "Star", "A crisp five-pointed star stamp.", T("별|또렷한 오각 별 도장.", "星|くっきりした五角星のスタンプ。", "星形|清晰的五角星印章。", "星形|清晰的五角星印章。", "Estrella|Sello de estrella de cinco puntas nítida.", "Étoile|Tampon d'étoile à cinq branches net.", "Stern|Klarer fünfzackiger Sternstempel.", "Estrela|Carimbo de estrela de cinco pontas nítida.", "Звезда|Чёткий штамп пятиконечной звезды.", "Yıldız|Net beş köşeli yıldız damgası.", "Bintang|Cap bintang lima sudut yang tegas.", "Ngôi sao|Dấu ngôi sao năm cánh sắc nét.", "ดาว|ตราประทับดาวห้าแฉกคมชัด"), ["star", "decoration"], Star),
        new("heart", "Heart", "A solid heart stamp.", T("하트|꽉 찬 하트 도장.", "ハート|塗りつぶしたハートのスタンプ。", "爱心|实心爱心印章。", "愛心|實心愛心印章。", "Corazón|Sello de corazón sólido.", "Cœur|Tampon de cœur plein.", "Herz|Gefüllter Herzstempel.", "Coração|Carimbo de coração sólido.", "Сердце|Сплошной штамп сердца.", "Kalp|Dolu kalp damgası.", "Hati|Cap hati penuh.", "Trái tim|Dấu trái tim đặc.", "หัวใจ|ตราประทับหัวใจทึบ"), ["love", "decoration"], Heart),
        new("leaf", "Leaf", "A pointed leaf with a lighter midrib and a short stem.", T("잎|가운데 잎맥이 옅은 뾰족한 잎과 짧은 줄기.", "葉|中央の葉脈が薄いとがった葉と短い茎。", "叶子|带浅色叶脉和短茎的尖叶。", "葉子|帶淺色葉脈和短莖的尖葉。", "Hoja|Hoja puntiaguda con nervio claro y tallo corto.", "Feuille|Feuille pointue à nervure claire et courte tige.", "Blatt|Spitzes Blatt mit heller Mittelrippe und kurzem Stiel.", "Folha|Folha pontuda com nervura clara e talo curto.", "Лист|Острый лист со светлой жилкой и коротким черешком.", "Yaprak|Açık orta damarlı, kısa saplı sivri yaprak.", "Daun|Daun runcing dengan tulang daun terang dan tangkai pendek.", "Lá|Lá nhọn có gân giữa nhạt và cuống ngắn.", "ใบไม้|ใบแหลมมีเส้นกลางจางและก้านสั้น"), ["nature", "leaves"], Leaf),
        new("grass", "Grass Tuft", "Three curved grass blades from one root, for meadows.", T("풀 포기|한 뿌리에서 난 휘어진 풀잎 세 개 — 풀밭에.", "草むら|1 つの根から伸びる曲がった 3 本の草。草原に。", "草丛|从一个根部长出的三片弯曲草叶，适合草地。", "草叢|從一個根部長出的三片彎曲草葉，適合草地。", "Mata de hierba|Tres briznas curvas de una raíz, para praderas.", "Touffe d'herbe|Trois brins courbes d'une même racine, pour les prés.", "Grasbüschel|Drei gebogene Halme aus einer Wurzel, für Wiesen.", "Tufo de grama|Três folhas curvas de uma raiz, para campos.", "Пучок травы|Три изогнутые травинки из одного корня — для лугов.", "Çimen Tutamı|Tek kökten üç kıvrık çimen; çayırlar için.", "Rumpun Rumput|Tiga helai rumput melengkung dari satu akar, untuk padang.", "Bụi cỏ|Ba lá cỏ cong từ một gốc, cho đồng cỏ.", "กอหญ้า|ใบหญ้าโค้งสามใบจากรากเดียว สำหรับทุ่งหญ้า"), ["nature", "grass"], Grass),
        new("splatter", "Splatter", "A paint splat with flying droplets.", T("물감 튀김|튀는 물방울이 있는 물감 자국.", "飛び散り|しずくが飛んだ絵の具のしみ。", "泼溅|带飞溅水滴的颜料痕迹。", "潑濺|帶飛濺水滴的顏料痕跡。", "Salpicadura|Mancha de pintura con gotas volando.", "Éclaboussure|Tache de peinture avec gouttelettes.", "Spritzer|Farbklecks mit fliegenden Tropfen.", "Respingo|Mancha de tinta com gotinhas voando.", "Брызги|Клякса краски с разлетающимися каплями.", "Sıçrama|Uçuşan damlacıklı boya lekesi.", "Cipratan|Noda cat dengan tetesan beterbangan.", "Vết bắn|Vết sơn có giọt bắn ra.", "สาดกระเซ็น|รอยสีที่มีหยดกระเด็น"), ["paint", "texture"], Splatter),
        new("cloud-puff", "Cloud Puff", "A soft puff that fades at the edges (uses transparency).", T("구름 뭉치|가장자리가 옅어지는 부드러운 뭉치(투명도 사용).", "雲のかたまり|縁が薄くなるやわらかなかたまり(透明度を使う)。", "云团|边缘渐淡的柔和云团（使用透明度）。", "雲團|邊緣漸淡的柔和雲團（使用透明度）。", "Nube suave|Bola suave que se desvanece en los bordes (usa transparencia).", "Nuage doux|Boule douce qui s'estompe sur les bords (transparence).", "Wolkenbausch|Weicher Bausch mit ausblendenden Rändern (nutzt Transparenz).", "Nuvem fofa|Bolinha suave que esmaece nas bordas (usa transparência).", "Облачко|Мягкий клубок с тающими краями (с прозрачностью).", "Bulut Topağı|Kenarları solan yumuşak topak (saydamlık kullanır).", "Gumpalan Awan|Gumpalan lembut yang memudar di tepi (pakai transparansi).", "Cụm mây|Cụm mềm nhạt dần ở mép (dùng độ trong suốt).", "ก้อนเมฆ|ก้อนนุ่มที่จางที่ขอบ (ใช้ความโปร่งใส)"), ["sky", "soft"], Cloud),
        new("sparkle", "Sparkle", "A four-pointed twinkle with a soft glow.", T("반짝임|부드러운 빛을 두른 네 갈래 반짝임.", "きらめき|やわらかな光をまとった 4 方向のきらめき。", "闪光|带柔光的四芒星闪光。", "閃光|帶柔光的四芒星閃光。", "Destello|Centelleo de cuatro puntas con brillo suave.", "Scintillement|Éclat à quatre branches avec halo doux.", "Funkeln|Vierzackiges Funkeln mit weichem Schein.", "Brilho|Cintilar de quatro pontas com brilho suave.", "Искра|Четырёхлучевой блик с мягким свечением.", "Pırıltı|Yumuşak ışıltılı dört uçlu parıltı.", "Kilauan|Kilau empat sudut dengan cahaya lembut.", "Lấp lánh|Đốm sáng bốn cánh có quầng mềm.", "ประกาย|ประกายสี่แฉกพร้อมแสงนุ่ม"), ["sparkle", "magic"], Sparkle),
        new("bristle", "Bristles", "A row of uneven bristle dots for dry-brush strokes.", T("붓털|들쭉날쭉한 붓털 점 한 줄 — 마른 붓 느낌.", "毛先|不ぞろいな毛先の点の列。かすれ筆に。", "刷毛|一排参差的刷毛点，用于干笔效果。", "刷毛|一排參差的刷毛點，用於乾筆效果。", "Cerdas|Fila de puntos de cerdas irregulares para pincel seco.", "Poils|Rangée de poils irréguliers pour un effet pinceau sec.", "Borsten|Reihe ungleicher Borstenpunkte für Trockenpinsel.", "Cerdas|Fileira de cerdas irregulares para pincel seco.", "Щетина|Ряд неровных щетинок для сухой кисти.", "Kıllar|Kuru fırça izi için düzensiz kıl noktaları.", "Bulu Kuas|Deretan titik bulu tak rata untuk sapuan kuas kering.", "Lông cọ|Một hàng chấm lông cọ không đều cho nét cọ khô.", "ขนแปรง|แถวจุดขนแปรงไม่เสมอ สำหรับเส้นพู่กันแห้ง"), ["texture", "paint"], Bristle),
        new("chalk-grain", "Chalk Grain", "A round patch of grainy, partly transparent specks.", T("분필 알갱이|반투명한 알갱이가 섞인 둥근 자국.", "チョークの粒|半透明の粒が混じった丸い跡。", "粉笔颗粒|夹杂半透明颗粒的圆形痕迹。", "粉筆顆粒|夾雜半透明顆粒的圓形痕跡。", "Grano de tiza|Mancha redonda de motas granuladas semitransparentes.", "Grain de craie|Tache ronde de grains en partie translucides.", "Kreidekörnung|Runde Fläche körniger, teils transparenter Flecken.", "Grão de giz|Mancha redonda de grãos semitransparentes.", "Меловое зерно|Круглое пятно зернистых полупрозрачных точек.", "Tebeşir Tanesi|Yarı saydam tanelerden yuvarlak leke.", "Butir Kapur|Bercak bulat berbintik kasar sebagian transparan.", "Hạt phấn|Mảng tròn lấm tấm hạt, một phần trong suốt.", "เม็ดชอล์ก|รอยกลมเม็ดหยาบโปร่งแสงบางส่วน"), ["texture", "rough"], Chalk),
        new("ring", "Ring", "A hollow ring for bubbles and outlines.", T("고리|속이 빈 고리 — 거품·테두리에.", "リング|中が空いた輪。泡や縁取りに。", "圆环|空心圆环，适合气泡和轮廓。", "圓環|空心圓環，適合氣泡和輪廓。", "Anillo|Anillo hueco para burbujas y contornos.", "Anneau|Anneau creux pour bulles et contours.", "Ring|Hohler Ring für Blasen und Umrisse.", "Anel|Anel vazado para bolhas e contornos.", "Кольцо|Полое кольцо для пузырей и обводок.", "Halka|Kabarcık ve dış hatlar için boş halka.", "Cincin|Cincin berongga untuk gelembung dan garis tepi.", "Vòng|Vòng rỗng cho bong bóng và viền.", "วงแหวน|วงแหวนกลวงสำหรับฟองและขอบ"), ["shape", "bubbles"], Ring),
        new("raindrop", "Raindrop", "A falling raindrop with a lighter top.", T("빗방울|윗부분이 옅은 떨어지는 빗방울.", "雨粒|上が薄い落ちる雨粒。", "雨滴|顶部较淡的下落雨滴。", "雨滴|頂部較淡的下落雨滴。", "Gota de lluvia|Gota que cae con la parte superior más clara.", "Goutte de pluie|Goutte qui tombe au sommet plus clair.", "Regentropfen|Fallender Tropfen mit hellerer Spitze.", "Gota de chuva|Gota caindo com topo mais claro.", "Капля дождя|Падающая капля со светлым верхом.", "Yağmur Damlası|Üstü daha açık düşen damla.", "Tetes Hujan|Tetesan jatuh dengan bagian atas lebih terang.", "Giọt mưa|Giọt mưa rơi có phần trên nhạt hơn.", "หยดฝน|หยดฝนที่ตกโดยด้านบนจางกว่า"), ["weather", "water"], Raindrop),
        new("snowflake", "Snowflake", "A six-armed snowflake with little branches.", T("눈송이|작은 가지가 달린 여섯 갈래 눈송이.", "雪の結晶|小枝のある 6 本腕の雪の結晶。", "雪花|带小分枝的六臂雪花。", "雪花|帶小分枝的六臂雪花。", "Copo de nieve|Copo de seis brazos con ramitas.", "Flocon|Flocon à six branches avec ramifications.", "Schneeflocke|Sechsarmige Flocke mit kleinen Ästen.", "Floco de neve|Floco de seis braços com raminhos.", "Снежинка|Шестилучевая снежинка с веточками.", "Kar Tanesi|Küçük dallı altı kollu kar tanesi.", "Kepingan Salju|Kepingan enam lengan dengan cabang kecil.", "Bông tuyết|Bông tuyết sáu cánh có nhánh nhỏ.", "เกล็ดหิมะ|เกล็ดหิมะหกแฉกมีกิ่งเล็ก"), ["weather", "winter"], Snowflake),
    ];

    public static int Write(string directory)
    {
        Directory.CreateDirectory(directory);
        int problems = 0;
        var listed = new JsonArray();
        foreach (var item in Items)
        {
            string packageId = Prefix + item.Id;
            if (item.Translations.Length != Languages.Length || BrushTip.FromImage(item.Draw()) is not { } tip)
            {
                Console.Error.WriteLine($"{packageId}: bad translations or empty picture");
                problems++;
                continue;
            }
            var translations = new Dictionary<string, AssetTranslation>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Languages.Length; i++)
            {
                var parts = item.Translations[i].Split('|', 2);
                translations[Languages[i]] = new AssetTranslation(parts[0], parts[1]);
            }
            var builder = new AssetPackageBuilder(new AssetManifest
            {
                Id = packageId, Version = Version, Name = item.Name, Description = item.Description, Translations = translations,
                Author = OfficialEffectPackages.Author, License = OfficialEffectPackages.License, MinAppVersion = AssetKinds.BrushTipMinAppVersion,
            });
            var asset = new BrushTipAsset("", item.Name, tip);
            builder.Add(AssetKinds.BrushTip, asset, AssetPreview.Package(asset), segment: item.Id);
            builder.AddDocument("LICENSE.txt", OfficialEffectPackages.LicenseText);
            builder.AddDocument("README.md", $"# {item.Name}\n\n{item.Description} Official Chickxel brush shape for the Brush tool's Custom tip.\n");
            string packageFile = $"{packageId}-{Version}{AssetPackage.Extension}";
            string packagePath = Path.Combine(directory, packageFile);
            using (var output = File.Create(packagePath)) builder.Write(output);
            try
            {
                var read = AssetPackageValidator.Read(packagePath);
                if (read.Items is not [{ Data: BrushTipAsset back }] || !back.Tip.Equals(tip)) throw new InvalidDataException("package tip differs");
            }
            catch (Exception ex) when (ex is AssetPackageException or InvalidDataException)
            {
                Console.Error.WriteLine($"{packageId}: {ex.Message}");
                problems++;
                continue;
            }
            listed.Add(new JsonObject
            {
                ["id"] = packageId, ["version"] = Version, ["name"] = item.Name, ["summary"] = item.Description,
                ["tags"] = new JsonArray([.. item.Tags.Append("brush-tip").Append("official").Take(8).Select(t => (JsonNode)JsonValue.Create(t)!)]),
                ["kinds"] = new JsonObject { [AssetKinds.BrushTip] = 1 },
                ["package"] = new JsonObject { ["url"] = packageFile },
            });
            Console.WriteLine($"wrote: {packageFile} ({tip.Image.Width}x{tip.Image.Height})");
        }
        File.WriteAllText(Path.Combine(directory, "index.json"), new JsonObject
        {
            ["schemaVersion"] = 1, ["page"] = 1, ["pageCount"] = 1, ["totalCount"] = listed.Count, ["next"] = null, ["packages"] = listed,
        }.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{Items.Count - problems} of {Items.Count} brush shape(s) written to {directory}.");
        return problems == 0 ? 0 : 1;
    }
}
