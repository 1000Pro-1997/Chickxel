using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace CatalogBuilder;

/// <summary>
/// 상점에 올리는 공식 그라데이션 중 앱에 넣지 않는 것(<c>--gradients &lt;폴더&gt;</c>): 기본 그라데이션 여덟 가지(<see cref="OfficialGradientPackages"/>)와 겹치지 않는
/// 테마 그라데이션. 그라데이션마다 패키지(<c>chickxel.gradients.&lt;ID&gt;-&lt;버전&gt;.chickxel-asset</c> — 앱의 모든 언어로 이름·요약)와, 서버의 공식 패키지 올리기
/// (<c>chick up --catalog &lt;폴더&gt;</c>)가 읽는 목록 <c>index.json</c>을 쓴다. 쓴 뒤 앱의 패키지 검사(엄격)로 다시 읽어 같은지 본다.
/// </summary>
internal static class LocalGradients
{
    private const string Version = "1.0.0";
    /// <summary>그라데이션 에셋을 읽는 첫 판(기본 그라데이션 패키지와 같음).</summary>
    private const string MinAppVersion = "1.14.55";

    private static readonly string[] Languages = ["ko", "ja", "zh-Hans", "zh-Hant", "es", "fr", "de", "pt-BR", "ru", "tr", "id", "vi", "th"];

    /// <summary>
    /// 그라데이션 하나: ID, 영어 이름·설명, 언어마다 (이름, 요약)(<see cref="Languages"/> 차례), 꼬리표, 그라데이션.
    /// </summary>
    private sealed record Item(string Id, string Name, string Description, (string Name, string Summary)[] Translations, string[] Tags, GradientPreset Gradient);

    private static GradientStop S(double at, int rgb) => new(at, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF)));

    private static readonly GradientAlphaStop[] Opaque = [new(0, 255), new(1, 255)];

    /// <summary>언어마다 "이름|요약"(<see cref="Languages"/> 차례).</summary>
    private static (string Name, string Summary)[] T(params string[] items)
        => [.. items.Select(item => item.IndexOf('|') is var bar and > 0 ? (item[..bar], item[(bar + 1)..]) : throw new ArgumentException(item))];

    private static GradientPreset G(string name, GradientStop[] stops, GradientInterpolation interpolation = GradientInterpolation.Smooth,
        GradientAlphaStop[]? alpha = null, GradientColorSpace space = GradientColorSpace.OkLch)
        => new() { Name = name, Stops = stops, AlphaStops = alpha ?? Opaque, Interpolation = interpolation, ColorSpace = space };

    private static IReadOnlyList<Item> Items { get; } =
    [
        new("aurora", "Aurora", "Night-sky aurora from deep navy through teal and green to violet.",
        [
            ("오로라", "짙은 남색에서 청록·초록을 지나 보라로 번지는 밤하늘 오로라입니다."),
            ("オーロラ", "深い紺から青緑・緑を経て紫へと広がる夜空のオーロラです。"),
            ("极光", "从深藏青经青绿、绿色到紫色的夜空极光。"),
            ("極光", "從深藏青經青綠、綠色到紫色的夜空極光。"),
            ("Aurora", "Aurora del cielo nocturno: de azul marino profundo a verde azulado, verde y violeta."),
            ("Aurore boréale", "Aurore du ciel nocturne, du bleu marine profond au turquoise, au vert puis au violet."),
            ("Polarlicht", "Polarlicht am Nachthimmel von tiefem Marineblau über Türkis und Grün bis Violett."),
            ("Aurora", "Aurora no céu noturno, do azul-marinho profundo ao verde-azulado, verde e violeta."),
            ("Северное сияние", "Северное сияние: от тёмно-синего через бирюзовый и зелёный к фиолетовому."),
            ("Kutup Işıkları", "Koyu laciverten turkuaz ve yeşile, oradan mora uzanan gece gökyüzü ışıkları."),
            ("Aurora", "Aurora langit malam dari biru tua lewat hijau toska dan hijau ke ungu."),
            ("Cực quang", "Cực quang bầu trời đêm từ xanh hải quân đậm qua xanh mòng két, xanh lá đến tím."),
            ("แสงเหนือ", "แสงเหนือบนฟ้ากลางคืน จากน้ำเงินเข้มผ่านเขียวอมฟ้าและเขียวไปจนถึงม่วง"),
        ], ["sky", "night", "magic"],
            G("Aurora", [S(0, 0x0B1033), S(0.3, 0x0E5A6B), S(0.55, 0x2BC48A), S(0.8, 0x7A5CD6), S(1, 0xC77DFF)])),

        new("cotton-candy", "Cotton Candy", "Soft pastel pink, lavender and sky blue.",
        [
            ("솜사탕", "부드러운 파스텔 분홍·연보라·하늘색입니다."),
            ("わたあめ", "やわらかなパステルピンク・ラベンダー・空色です。"),
            ("棉花糖", "柔和的粉彩粉红、薰衣草紫和天蓝。"),
            ("棉花糖", "柔和的粉彩粉紅、薰衣草紫和天藍。"),
            ("Algodón de azúcar", "Rosa, lavanda y celeste pastel suaves."),
            ("Barbe à papa", "Rose, lavande et bleu ciel pastel tout doux."),
            ("Zuckerwatte", "Sanftes Pastellrosa, Lavendel und Himmelblau."),
            ("Algodão-doce", "Rosa, lavanda e azul-céu em tons pastel suaves."),
            ("Сахарная вата", "Мягкие пастельные розовый, лавандовый и небесно-голубой."),
            ("Pamuk Şeker", "Yumuşak pastel pembe, lavanta ve gök mavisi."),
            ("Gulali", "Merah muda, lavender, dan biru langit pastel yang lembut."),
            ("Kẹo bông", "Hồng, tím oải hương và xanh da trời màu pastel dịu."),
            ("สายไหม", "ชมพู ม่วงลาเวนเดอร์ และฟ้าโทนพาสเทลอ่อนนุ่ม"),
        ], ["pastel", "cute", "candy"],
            G("Cotton Candy", [S(0, 0xFFB3D9), S(0.5, 0xD7B8FF), S(1, 0xA8E4FF)])),

        new("toxic-slime", "Toxic Slime", "Murky dark green to glowing acid green for slime, poison and goo.",
        [
            ("독성 슬라임", "탁한 진초록에서 빛나는 형광 초록까지 — 슬라임·독·끈적이에."),
            ("毒スライム", "濁った深緑から光る蛍光グリーンまで。スライム・毒・粘液に。"),
            ("毒液史莱姆", "从浑浊深绿到发光的荧光绿，适合史莱姆、毒液和黏液。"),
            ("毒液史萊姆", "從混濁深綠到發光的螢光綠，適合史萊姆、毒液和黏液。"),
            ("Baba tóxica", "De verde oscuro turbio a verde ácido brillante, para slimes, veneno y babas."),
            ("Slime toxique", "Du vert sombre trouble au vert acide lumineux, pour slimes, poison et bave."),
            ("Giftschleim", "Von trübem Dunkelgrün bis leuchtendem Säuregrün – für Schleim, Gift und Glibber."),
            ("Gosma tóxica", "Do verde-escuro turvo ao verde-ácido brilhante, para slimes, veneno e gosma."),
            ("Ядовитая слизь", "От мутного тёмно-зелёного до светящегося кислотного — для слизи, яда и жижи."),
            ("Zehirli Balçık", "Bulanık koyu yeşilden parlayan asit yeşiline; balçık, zehir ve yapışkanlar için."),
            ("Lendir Beracun", "Hijau tua keruh hingga hijau asam menyala untuk lendir, racun, dan cairan."),
            ("Chất nhờn độc", "Từ xanh đậm đục đến xanh axit phát sáng, cho slime, chất độc và chất nhầy."),
            ("สไลม์พิษ", "จากเขียวเข้มขุ่นไปจนถึงเขียวกรดเรืองแสง สำหรับสไลม์ พิษ และของเหนียว"),
        ], ["slime", "poison", "game"],
            G("Toxic Slime", [S(0, 0x14240F), S(0.4, 0x2E6B1F), S(0.75, 0x7BD62B), S(1, 0xE4FF6B)])),

        new("ice", "Ice", "Frozen deep blue to cyan and frosty white for ice, crystals and snow.",
        [
            ("얼음", "깊은 얼음 파랑에서 청록·서리 흰색까지 — 얼음·수정·눈에."),
            ("氷", "深い氷の青からシアン、霜の白まで。氷・クリスタル・雪に。"),
            ("冰", "从深冰蓝到青色和霜白，适合冰、水晶和雪。"),
            ("冰", "從深冰藍到青色和霜白，適合冰、水晶和雪。"),
            ("Hielo", "De azul profundo helado a cian y blanco escarcha, para hielo, cristales y nieve."),
            ("Glace", "Du bleu profond gelé au cyan et au blanc givré, pour glace, cristaux et neige."),
            ("Eis", "Von gefrorenem Tiefblau über Cyan bis Frostweiß – für Eis, Kristalle und Schnee."),
            ("Gelo", "Do azul profundo congelado ao ciano e branco gélido, para gelo, cristais e neve."),
            ("Лёд", "От ледяного тёмно-синего к голубому и инеевому белому — для льда, кристаллов и снега."),
            ("Buz", "Donmuş koyu maviden camgöbeği ve kırağı beyazına; buz, kristal ve kar için."),
            ("Es", "Biru tua beku ke sian dan putih beku untuk es, kristal, dan salju."),
            ("Băng", "Từ xanh đậm băng giá đến xanh lơ và trắng sương, cho băng, pha lê và tuyết."),
            ("น้ำแข็ง", "จากน้ำเงินเข้มเยือกแข็งไปจนถึงฟ้าอมเขียวและขาวน้ำค้างแข็ง สำหรับน้ำแข็ง คริสตัล และหิมะ"),
        ], ["ice", "winter", "crystal"],
            G("Ice", [S(0, 0x1B3A6B), S(0.45, 0x3F8FD2), S(0.8, 0x9BE7F5), S(1, 0xF4FDFF)])),

        new("gold", "Gold", "Metallic gold with a dark rim, a bright shine and a warm falloff, for coins, crowns and trims.",
        [
            ("황금", "어두운 가장자리·밝은 광택·따뜻한 그늘이 있는 금속 금색 — 동전·왕관·장식 테두리에."),
            ("ゴールド", "暗い縁・明るいつや・暖かい陰のある金属の金色。コイン・王冠・縁飾りに。"),
            ("黄金", "带暗边、亮光和暖色过渡的金属金色，适合金币、王冠和镶边。"),
            ("黃金", "帶暗邊、亮光和暖色過渡的金屬金色，適合金幣、王冠和鑲邊。"),
            ("Oro", "Oro metálico con borde oscuro, brillo intenso y caída cálida, para monedas, coronas y adornos."),
            ("Or", "Or métallique avec un bord sombre, un reflet vif et un dégradé chaud, pour pièces, couronnes et bordures."),
            ("Gold", "Metallisches Gold mit dunklem Rand, hellem Glanz und warmem Verlauf – für Münzen, Kronen und Zierränder."),
            ("Ouro", "Ouro metálico com borda escura, brilho intenso e transição quente, para moedas, coroas e acabamentos."),
            ("Золото", "Металлическое золото с тёмным краем, ярким бликом и тёплым спадом — для монет, корон и окантовок."),
            ("Altın", "Koyu kenarlı, parlak yansımalı ve sıcak geçişli metalik altın; para, taç ve süslemeler için."),
            ("Emas", "Emas metalik dengan tepi gelap, kilau terang, dan peralihan hangat untuk koin, mahkota, dan hiasan."),
            ("Vàng kim", "Vàng kim loại với viền tối, ánh sáng bóng và chuyển ấm, cho đồng xu, vương miện và viền trang trí."),
            ("ทอง", "ทองเมทัลลิกที่มีขอบเข้ม ประกายสว่าง และไล่สีอุ่น สำหรับเหรียญ มงกุฎ และขอบตกแต่ง"),
        ], ["metal", "treasure", "shine"],
            G("Gold", [S(0, 0x5A3300), S(0.3, 0xB7791F), S(0.5, 0xFFF1A6), S(0.7, 0xE0A72E), S(1, 0x7A4A0A)])),

        new("steel", "Steel", "Cool metallic gray-blue with a bright band in the middle, for blades, armor and machines.",
        [
            ("강철", "가운데에 밝은 띠가 있는 차가운 금속 회청색 — 칼날·갑옷·기계에."),
            ("鋼鉄", "中央に明るい帯がある冷たい金属のグレーブルー。刃・鎧・機械に。"),
            ("钢铁", "中间有亮带的冷调金属灰蓝，适合刀刃、盔甲和机械。"),
            ("鋼鐵", "中間有亮帶的冷調金屬灰藍，適合刀刃、盔甲和機械。"),
            ("Acero", "Gris azulado metálico frío con una franja brillante en el centro, para hojas, armaduras y máquinas."),
            ("Acier", "Gris-bleu métallique froid avec une bande claire au centre, pour lames, armures et machines."),
            ("Stahl", "Kühles metallisches Graublau mit hellem Streifen in der Mitte – für Klingen, Rüstungen und Maschinen."),
            ("Aço", "Cinza-azulado metálico frio com uma faixa clara no meio, para lâminas, armaduras e máquinas."),
            ("Сталь", "Холодный металлический серо-синий со светлой полосой посередине — для клинков, доспехов и машин."),
            ("Çelik", "Ortasında parlak bant olan soğuk metalik gri mavi; bıçaklar, zırhlar ve makineler için."),
            ("Baja", "Abu-abu kebiruan metalik yang sejuk dengan pita terang di tengah untuk bilah, zirah, dan mesin."),
            ("Thép", "Xám xanh kim loại lạnh với dải sáng ở giữa, cho lưỡi kiếm, áo giáp và máy móc."),
            ("เหล็กกล้า", "เทาอมน้ำเงินเมทัลลิกโทนเย็นที่มีแถบสว่างตรงกลาง สำหรับใบมีด ชุดเกราะ และเครื่องจักร"),
        ], ["metal", "weapon", "armor"],
            G("Steel", [S(0, 0x2B3340), S(0.35, 0x7A8799), S(0.5, 0xE8EEF5), S(0.65, 0x8D99AB), S(1, 0x3A4352)])),

        new("galaxy", "Galaxy", "Deep space from black through indigo and magenta to a cyan glow.",
        [
            ("은하", "검은 우주에서 남색·자홍을 지나 청록 빛으로 — 깊은 우주."),
            ("銀河", "黒い宇宙から藍・マゼンタを経てシアンの光へ。深い宇宙です。"),
            ("银河", "从漆黑经靛蓝、洋红到青色光芒的深邃宇宙。"),
            ("銀河", "從漆黑經靛藍、洋紅到青色光芒的深邃宇宙。"),
            ("Galaxia", "Espacio profundo del negro al índigo y magenta hasta un brillo cian."),
            ("Galaxie", "L'espace profond, du noir à l'indigo et au magenta jusqu'à une lueur cyan."),
            ("Galaxie", "Tiefer Weltraum von Schwarz über Indigo und Magenta bis zu einem cyanfarbenen Leuchten."),
            ("Galáxia", "Espaço profundo do preto ao índigo e magenta até um brilho ciano."),
            ("Галактика", "Глубокий космос: от чёрного через индиго и пурпурный к голубому свечению."),
            ("Galaksi", "Siyahtan çivit ve macentaya, oradan camgöbeği ışıltıya derin uzay."),
            ("Galaksi", "Luar angkasa dalam dari hitam lewat nila dan magenta ke cahaya sian."),
            ("Thiên hà", "Không gian sâu từ đen qua chàm và đỏ tía đến ánh xanh lơ."),
            ("กาแล็กซี", "ห้วงอวกาศลึกจากดำผ่านคราม ม่วงแดง ไปจนถึงแสงฟ้าอมเขียว"),
        ], ["space", "night", "sky"],
            G("Galaxy", [S(0, 0x05030F), S(0.3, 0x2A1B6E), S(0.6, 0xB0279E), S(0.85, 0x4FA9E8), S(1, 0xC9F6FF)])),

        new("desert-sand", "Desert Sand", "Warm dune browns from shadowed sand to sunlit pale sand.",
        [
            ("사막 모래", "그늘진 모래에서 햇빛 받은 옅은 모래까지 따뜻한 모래언덕 갈색입니다."),
            ("砂漠の砂", "日陰の砂から日なたの淡い砂まで、暖かな砂丘の茶色です。"),
            ("沙漠沙", "从背阴的沙到阳光下的浅沙，温暖的沙丘棕色。"),
            ("沙漠沙", "從背陰的沙到陽光下的淺沙，溫暖的沙丘棕色。"),
            ("Arena del desierto", "Marrones cálidos de duna, de la arena en sombra a la arena clara al sol."),
            ("Sable du désert", "Bruns chauds de dune, du sable à l'ombre au sable clair au soleil."),
            ("Wüstensand", "Warme Dünenbrauntöne von schattigem bis zu sonnenhellem Sand."),
            ("Areia do deserto", "Marrons quentes de duna, da areia na sombra à areia clara ao sol."),
            ("Песок пустыни", "Тёплые коричневые тона дюн — от песка в тени до светлого песка на солнце."),
            ("Çöl Kumu", "Gölgedeki kumdan güneşli açık kuma sıcak kum tepesi kahverengileri."),
            ("Pasir Gurun", "Cokelat bukit pasir yang hangat dari pasir teduh hingga pasir pucat tersinar matahari."),
            ("Cát sa mạc", "Sắc nâu cồn cát ấm từ cát trong bóng râm đến cát nhạt dưới nắng."),
            ("ทรายทะเลทราย", "น้ำตาลเนินทรายโทนอุ่น จากทรายในเงาไปจนถึงทรายสีอ่อนกลางแดด"),
        ], ["nature", "ground", "desert"],
            G("Desert Sand", [S(0, 0x6B3F24), S(0.35, 0xB0703A), S(0.7, 0xE2B36B), S(1, 0xFFF0C4)])),

        new("skin-tones", "Skin Tones", "Five stepped skin shading colors from shadow to highlight, ready to use as a pixel-art ramp.",
        [
            ("피부톤", "그림자에서 밝은 곳까지 다섯 단계로 끊긴 피부 명암 색 — 그대로 픽셀 아트 색 단계로."),
            ("肌トーン", "影からハイライトまで 5 段階に区切った肌の陰影色。そのままドット絵のランプに。"),
            ("肤色", "从阴影到高光分成五级的肤色明暗，可直接用作像素画色阶。"),
            ("膚色", "從陰影到高光分成五級的膚色明暗，可直接用作像素畫色階。"),
            ("Tonos de piel", "Cinco tonos de piel escalonados de sombra a luz, listos como rampa de pixel art."),
            ("Tons de peau", "Cinq tons de peau en paliers, de l'ombre à la lumière, prêts comme rampe de pixel art."),
            ("Hauttöne", "Fünf gestufte Hautschattierungen von Schatten bis Glanzlicht – direkt als Pixel-Art-Farbrampe."),
            ("Tons de pele", "Cinco tons de pele em degraus, da sombra à luz, prontos como rampa de pixel art."),
            ("Тона кожи", "Пять ступенчатых оттенков кожи от тени до блика — готовая рампа для пиксель-арта."),
            ("Ten Tonları", "Gölgeden ışığa beş kademeli ten tonu; doğrudan piksel sanat renk rampası olarak."),
            ("Warna Kulit", "Lima tingkat warna kulit dari bayangan ke sorotan, siap dipakai sebagai ramp pixel art."),
            ("Tông da", "Năm bậc màu da từ bóng tối đến vùng sáng, dùng ngay làm dải màu pixel art."),
            ("โทนสีผิว", "สีผิวห้าระดับจากเงาถึงจุดสว่าง ใช้เป็นไล่สีพิกเซลอาร์ตได้ทันที"),
        ], ["character", "skin", "ramp"],
            G("Skin Tones", [S(0, 0x5C2E2A), S(0.25, 0x9A5440), S(0.5, 0xD08B66), S(0.75, 0xF2BC95), S(1, 0xFFE3CC)], GradientInterpolation.Steps)),

        new("neon", "Neon", "Synthwave hot pink, electric purple and cyan.",
        [
            ("네온", "신스웨이브 느낌의 핫핑크·전기 보라·청록입니다."),
            ("ネオン", "シンセウェイブ風のホットピンク・エレクトリックパープル・シアンです。"),
            ("霓虹", "合成波风格的亮粉、电光紫和青色。"),
            ("霓虹", "合成波風格的亮粉、電光紫和青色。"),
            ("Neón", "Rosa intenso, morado eléctrico y cian al estilo synthwave."),
            ("Néon", "Rose vif, violet électrique et cyan façon synthwave."),
            ("Neon", "Synthwave-Pink, Elektrolila und Cyan."),
            ("Neon", "Rosa-choque, roxo elétrico e ciano no estilo synthwave."),
            ("Неон", "Ярко-розовый, электрический фиолетовый и голубой в стиле синтвейв."),
            ("Neon", "Synthwave havasında canlı pembe, elektrik moru ve camgöbeği."),
            ("Neon", "Merah muda terang, ungu listrik, dan sian ala synthwave."),
            ("Neon", "Hồng rực, tím điện và xanh lơ phong cách synthwave."),
            ("นีออน", "ชมพูสด ม่วงไฟฟ้า และฟ้าอมเขียวสไตล์ซินธ์เวฟ"),
        ], ["neon", "retro", "glow"],
            G("Neon", [S(0, 0xFF2E97), S(0.5, 0x8A2BE2), S(1, 0x00E5FF)])),
        // ── 두 번째 묶음(30가지): 자연·보석·금속·재질·기분 ──
        new("cherry-blossom", "Cherry Blossom", "White to soft pink to deep pink petals.", T(
            "벚꽃|흰색에서 연분홍을 지나 진분홍으로 — 봄 꽃잎.", "桜|白から淡いピンク、濃いピンクへ。春の花びら。", "樱花|从白色经浅粉到深粉的春日花瓣。", "櫻花|從白色經淺粉到深粉的春日花瓣。",
            "Flor de cerezo|De blanco a rosa suave y rosa intenso: pétalos de primavera.", "Fleur de cerisier|Du blanc au rose doux puis au rose profond : pétales de printemps.",
            "Kirschblüte|Von Weiß über Zartrosa zu Tiefrosa – Frühlingsblüten.", "Flor de cerejeira|Do branco ao rosa suave e rosa intenso: pétalas de primavera.",
            "Сакура|От белого через нежно-розовый к насыщенно-розовому — весенние лепестки.", "Kiraz Çiçeği|Beyazdan açık pembeye, oradan koyu pembeye bahar yaprakları.",
            "Bunga Sakura|Putih ke merah muda lembut hingga merah muda tua, kelopak musim semi.", "Hoa anh đào|Trắng sang hồng nhạt rồi hồng đậm — cánh hoa mùa xuân.", "ซากุระ|จากขาวผ่านชมพูอ่อนไปชมพูเข้ม กลีบดอกไม้ฤดูใบไม้ผลิ"),
            ["flowers", "spring", "pink"], G("Cherry Blossom", [S(0, 0xFFF7FA), S(0.45, 0xFFC2D8), S(1, 0xE0457B)])),
        new("autumn-leaves", "Autumn Leaves", "Yellow, orange, red and brown fall foliage.", T(
            "단풍|노랑·주황·빨강·갈색 가을 잎.", "紅葉|黄・オレンジ・赤・茶色の秋の葉。", "秋叶|黄、橙、红、棕的秋日落叶。", "秋葉|黃、橙、紅、棕的秋日落葉。",
            "Hojas de otoño|Follaje otoñal amarillo, naranja, rojo y marrón.", "Feuilles d'automne|Feuillage d'automne jaune, orange, rouge et brun.",
            "Herbstlaub|Gelbes, oranges, rotes und braunes Herbstlaub.", "Folhas de outono|Folhagem de outono amarela, laranja, vermelha e marrom.",
            "Осенние листья|Жёлтая, оранжевая, красная и коричневая осенняя листва.", "Sonbahar Yaprakları|Sarı, turuncu, kırmızı ve kahverengi güz yaprakları.",
            "Daun Musim Gugur|Dedaunan musim gugur kuning, oranye, merah, dan cokelat.", "Lá mùa thu|Lá thu vàng, cam, đỏ và nâu.", "ใบไม้ร่วง|ใบไม้ฤดูใบไม้ร่วงสีเหลือง ส้ม แดง และน้ำตาล"),
            ["nature", "autumn", "leaves"], G("Autumn Leaves", [S(0, 0xF6D13A), S(0.35, 0xF08A24), S(0.7, 0xC2361F), S(1, 0x5E2A14)])),
        new("lavender", "Lavender", "Pale lilac to purple to deep violet.", T(
            "라벤더|옅은 연보라에서 보라를 지나 짙은 보라로.", "ラベンダー|淡いライラックから紫、深いバイオレットへ。", "薰衣草|从淡丁香紫经紫色到深紫罗兰。", "薰衣草|從淡丁香紫經紫色到深紫羅蘭。",
            "Lavanda|De lila pálido a morado y violeta profundo.", "Lavande|Du lilas pâle au violet puis au violet profond.",
            "Lavendel|Von blassem Flieder über Lila zu tiefem Violett.", "Lavanda|Do lilás claro ao roxo e violeta profundo.",
            "Лаванда|От бледно-сиреневого через фиолетовый к глубокому фиолетовому.", "Lavanta|Soluk leylaktan mora, oradan koyu menekşeye.",
            "Lavender|Ungu muda pucat ke ungu hingga violet tua.", "Oải hương|Từ tím hoa cà nhạt qua tím đến tím đậm.", "ลาเวนเดอร์|จากม่วงไลแลคอ่อนผ่านม่วงไปม่วงเข้ม"),
            ["flowers", "purple", "pastel"], G("Lavender", [S(0, 0xEFE4FF), S(0.5, 0xA77BE0), S(1, 0x4A2380)])),
        new("mint", "Mint", "Fresh white to mint green to teal.", T(
            "민트|상큼한 흰색에서 민트 초록을 지나 청록으로.", "ミント|爽やかな白からミントグリーン、ティールへ。", "薄荷|从清爽的白经薄荷绿到青绿。", "薄荷|從清爽的白經薄荷綠到青綠。",
            "Menta|De blanco fresco a verde menta y verde azulado.", "Menthe|Du blanc frais au vert menthe puis au bleu-vert.",
            "Minze|Von frischem Weiß über Mintgrün zu Petrol.", "Menta|Do branco fresco ao verde-menta e verde-azulado.",
            "Мята|От свежего белого через мятный к бирюзовому.", "Nane|Taze beyazdan nane yeşiline, oradan turkuaza.",
            "Mint|Putih segar ke hijau mint hingga hijau toska.", "Bạc hà|Trắng tươi mát sang xanh bạc hà rồi xanh mòng két.", "มินต์|จากขาวสดชื่นผ่านเขียวมินต์ไปเขียวอมฟ้า"),
            ["pastel", "fresh", "green"], G("Mint", [S(0, 0xF2FFF8), S(0.5, 0x8FE3C0), S(1, 0x1F8A82)])),
        new("peach", "Peach", "Cream to peach to coral.", T(
            "복숭아|크림색에서 복숭아색을 지나 산호색으로.", "ピーチ|クリームからピーチ、コーラルへ。", "蜜桃|从奶油色经蜜桃色到珊瑚色。", "蜜桃|從奶油色經蜜桃色到珊瑚色。",
            "Melocotón|De crema a melocotón y coral.", "Pêche|Du crème à la pêche puis au corail.",
            "Pfirsich|Von Creme über Pfirsich zu Koralle.", "Pêssego|Do creme ao pêssego e coral.",
            "Персик|От кремового через персиковый к коралловому.", "Şeftali|Kremden şeftaliye, oradan mercana.",
            "Persik|Krem ke warna persik hingga koral.", "Đào|Kem sang màu đào rồi san hô.", "พีช|จากครีมผ่านสีพีชไปสีปะการัง"),
            ["pastel", "warm", "cute"], G("Peach", [S(0, 0xFFF3DF), S(0.5, 0xFFC09A), S(1, 0xF2726B)])),
        new("storm", "Storm", "Dark slate clouds to stormy blue-gray to pale mist.", T(
            "폭풍|짙은 먹구름에서 폭풍 회청색을 지나 옅은 안개로.", "嵐|暗い雲から嵐の灰青、淡い霧へ。", "暴风雨|从深灰乌云经暴风雨灰蓝到淡雾。", "暴風雨|從深灰烏雲經暴風雨灰藍到淡霧。",
            "Tormenta|De nubes pizarra oscuras a gris azulado tormentoso y niebla pálida.", "Orage|Des nuages ardoise sombres au gris-bleu orageux puis à la brume pâle.",
            "Sturm|Von dunklen Schieferwolken über sturmgraues Blau zu blassem Nebel.", "Tempestade|De nuvens ardósia escuras ao cinza-azulado tempestuoso e névoa clara.",
            "Шторм|От тёмных грифельных туч через грозовой серо-синий к бледной дымке.", "Fırtına|Koyu arduvaz bulutlarından fırtınalı gri maviye, soluk sise.",
            "Badai|Awan kelabu gelap ke abu-abu kebiruan badai hingga kabut pucat.", "Bão|Mây xám đá đậm sang xám xanh giông bão rồi sương nhạt.", "พายุ|จากเมฆเทาเข้มผ่านเทาอมน้ำเงินพายุไปหมอกจาง"),
            ["sky", "weather", "dark"], G("Storm", [S(0, 0x1C2230), S(0.45, 0x4E5F75), S(1, 0xC9D3DD)])),
        new("thunder", "Thunder", "Dark purple to electric blue to a white flash.", T(
            "번개|짙은 보라에서 전기 파랑을 지나 흰 섬광으로.", "雷|濃い紫から電気の青、白い閃光へ。", "雷电|从深紫经电光蓝到白色闪光。", "雷電|從深紫經電光藍到白色閃光。",
            "Trueno|De morado oscuro a azul eléctrico y un destello blanco.", "Tonnerre|Du violet sombre au bleu électrique jusqu'à un éclair blanc.",
            "Donner|Von Dunkellila über Elektroblau zu einem weißen Blitz.", "Trovão|Do roxo escuro ao azul elétrico e um clarão branco.",
            "Гром|От тёмно-фиолетового через электрический синий к белой вспышке.", "Gök Gürültüsü|Koyu mordan elektrik mavisine, beyaz bir çakmaya.",
            "Petir|Ungu tua ke biru listrik hingga kilatan putih.", "Sấm sét|Tím đậm sang xanh điện rồi tia chớp trắng.", "สายฟ้า|จากม่วงเข้มผ่านน้ำเงินไฟฟ้าไปแสงวาบสีขาว"),
            ["magic", "electric", "effects"], G("Thunder", [S(0, 0x1A0B3D), S(0.5, 0x3D6BFF), S(0.85, 0x9EE8FF), S(1, 0xFFFFFF)])),
        new("copper", "Copper", "Dark brown to shiny copper to a pale glint.", T(
            "구리|짙은 갈색에서 반짝이는 구리색을 지나 옅은 광택으로.", "銅|濃い茶色から光る銅色、淡い輝きへ。", "紫铜|从深棕经闪亮铜色到淡淡光泽。", "紫銅|從深棕經閃亮銅色到淡淡光澤。",
            "Cobre|De marrón oscuro a cobre brillante y un destello pálido.", "Cuivre|Du brun foncé au cuivre brillant puis à un reflet pâle.",
            "Kupfer|Von Dunkelbraun über glänzendes Kupfer zu hellem Schimmer.", "Cobre|Do marrom-escuro ao cobre brilhante e um reflexo claro.",
            "Медь|От тёмно-коричневого через блестящую медь к бледному блику.", "Bakır|Koyu kahveden parlak bakıra, soluk bir parıltıya.",
            "Tembaga|Cokelat tua ke tembaga mengilap hingga kilau pucat.", "Đồng đỏ|Nâu đậm sang đồng sáng bóng rồi ánh nhạt.", "ทองแดง|จากน้ำตาลเข้มผ่านทองแดงเงาวาวไปประกายอ่อน"),
            ["metal", "shine"], G("Copper", [S(0, 0x3B1A0E), S(0.45, 0xB3592C), S(0.75, 0xE89A6B), S(1, 0xFFE2C8)])),
        new("rose-gold", "Rose Gold", "Soft metallic pink gold.", T(
            "로즈골드|부드러운 금속 분홍 금색.", "ローズゴールド|やわらかな金属のピンクゴールド。", "玫瑰金|柔和的金属粉金色。", "玫瑰金|柔和的金屬粉金色。",
            "Oro rosa|Oro rosado metálico suave.", "Or rose|Or rosé métallique tout doux.",
            "Roségold|Sanftes metallisches Rosagold.", "Ouro rosé|Ouro rosado metálico suave.",
            "Розовое золото|Мягкое металлическое розовое золото.", "Rose Altın|Yumuşak metalik pembe altın.",
            "Emas Mawar|Emas merah muda metalik yang lembut.", "Vàng hồng|Vàng hồng ánh kim dịu.", "โรสโกลด์|ทองชมพูเมทัลลิกอ่อนนุ่ม"),
            ["metal", "pink", "shine"], G("Rose Gold", [S(0, 0x6E3B3B), S(0.4, 0xC98A82), S(0.6, 0xF7D6CC), S(1, 0xB06F68)])),
        new("emerald", "Emerald", "Deep green gem with a bright facet glint.", T(
            "에메랄드|밝은 면 광택이 있는 짙은 초록 보석.", "エメラルド|明るい面のきらめきがある深緑の宝石。", "祖母绿|带明亮切面光泽的深绿宝石。", "祖母綠|帶明亮切面光澤的深綠寶石。",
            "Esmeralda|Gema verde profunda con un destello brillante.", "Émeraude|Gemme vert profond avec un éclat lumineux.",
            "Smaragd|Tiefgrüner Edelstein mit hellem Facettenglanz.", "Esmeralda|Gema verde profunda com um brilho intenso.",
            "Изумруд|Тёмно-зелёный камень с ярким бликом грани.", "Zümrüt|Parlak yüzey ışıltılı koyu yeşil mücevher.",
            "Zamrud|Permata hijau tua dengan kilau faset terang.", "Ngọc lục bảo|Viên ngọc xanh đậm với ánh mặt cắt sáng.", "มรกต|อัญมณีเขียวเข้มที่มีประกายเหลี่ยมสว่าง"),
            ["gem", "treasure", "green"], G("Emerald", [S(0, 0x03261A), S(0.45, 0x0F8A55), S(0.8, 0x5FE3A1), S(1, 0xE6FFF2)])),
        new("ruby", "Ruby", "Dark crimson gem with a pink highlight.", T(
            "루비|분홍 하이라이트가 있는 짙은 진홍 보석.", "ルビー|ピンクのハイライトがある深紅の宝石。", "红宝石|带粉色高光的深红宝石。", "紅寶石|帶粉色高光的深紅寶石。",
            "Rubí|Gema carmesí oscura con un brillo rosado.", "Rubis|Gemme cramoisie sombre avec un reflet rose.",
            "Rubin|Dunkelroter Edelstein mit rosa Glanzlicht.", "Rubi|Gema carmesim escura com um brilho rosado.",
            "Рубин|Тёмно-малиновый камень с розовым бликом.", "Yakut|Pembe parlamalı koyu kızıl mücevher.",
            "Rubi|Permata merah tua dengan sorotan merah muda.", "Hồng ngọc|Viên ngọc đỏ thẫm với điểm sáng hồng.", "ทับทิม|อัญมณีแดงเข้มที่มีไฮไลต์สีชมพู"),
            ["gem", "treasure", "red"], G("Ruby", [S(0, 0x2E0410), S(0.45, 0xA3122F), S(0.8, 0xF0456B), S(1, 0xFFD6E0)])),
        new("sapphire", "Sapphire", "Dark navy gem to royal blue to light blue.", T(
            "사파이어|짙은 남색 보석에서 로열 블루를 지나 연파랑으로.", "サファイア|濃紺の宝石からロイヤルブルー、淡い青へ。", "蓝宝石|从深藏青宝石经宝蓝到浅蓝。", "藍寶石|從深藏青寶石經寶藍到淺藍。",
            "Zafiro|Gema azul marino oscura a azul real y azul claro.", "Saphir|Gemme bleu nuit au bleu roi puis au bleu clair.",
            "Saphir|Dunkler Marineblau-Edelstein über Königsblau zu Hellblau.", "Safira|Gema azul-marinho escura ao azul royal e azul-claro.",
            "Сапфир|От тёмно-синего камня через королевский синий к светло-голубому.", "Safir|Koyu lacivert mücevherden kraliyet mavisine, açık maviye.",
            "Safir|Permata biru dongker ke biru royal hingga biru muda.", "Ngọc bích|Viên ngọc xanh hải quân đậm sang xanh hoàng gia rồi xanh nhạt.", "ไพลิน|จากอัญมณีน้ำเงินเข้มผ่านน้ำเงินรอยัลไปฟ้าอ่อน"),
            ["gem", "treasure", "blue"], G("Sapphire", [S(0, 0x050C33), S(0.45, 0x1E3FBF), S(0.8, 0x6FA6FF), S(1, 0xE3F0FF)])),
        new("amethyst", "Amethyst", "Dark purple gem to purple to soft lilac.", T(
            "자수정|짙은 보라 보석에서 보라를 지나 연한 라일락으로.", "アメジスト|濃い紫の宝石から紫、淡いライラックへ。", "紫水晶|从深紫宝石经紫色到柔和丁香紫。", "紫水晶|從深紫寶石經紫色到柔和丁香紫。",
            "Amatista|Gema morada oscura a morado y lila suave.", "Améthyste|Gemme violet sombre au violet puis au lilas doux.",
            "Amethyst|Dunkellila Edelstein über Lila zu sanftem Flieder.", "Ametista|Gema roxo-escura ao roxo e lilás suave.",
            "Аметист|От тёмно-фиолетового камня через фиолетовый к мягкому сиреневому.", "Ametist|Koyu mor mücevherden mora, yumuşak leylağa.",
            "Kecubung|Permata ungu tua ke ungu hingga lilac lembut.", "Thạch anh tím|Viên ngọc tím đậm sang tím rồi tím hoa cà dịu.", "อเมทิสต์|จากอัญมณีม่วงเข้มผ่านม่วงไปไลแลคอ่อน"),
            ["gem", "treasure", "purple"], G("Amethyst", [S(0, 0x1E0833), S(0.45, 0x6A2BB0), S(0.8, 0xB98AF0), S(1, 0xF3E8FF)])),
        new("blood", "Blood", "Near-black red to deep red to bright red, for wounds and danger.", T(
            "피|거의 검은 빨강에서 짙은 빨강을 지나 밝은 빨강으로 — 상처·위험.", "血|黒に近い赤から深紅、鮮やかな赤へ。傷や危険に。", "鲜血|从近黑的红经深红到亮红，适合伤口和危险。", "鮮血|從近黑的紅經深紅到亮紅，適合傷口和危險。",
            "Sangre|De rojo casi negro a rojo profundo y rojo vivo, para heridas y peligro.", "Sang|Du rouge presque noir au rouge profond puis au rouge vif, pour blessures et danger.",
            "Blut|Von fast schwarzem Rot über Tiefrot zu hellem Rot – für Wunden und Gefahr.", "Sangue|Do vermelho quase preto ao vermelho profundo e vivo, para ferimentos e perigo.",
            "Кровь|От почти чёрного красного через тёмно-красный к яркому — для ран и опасности.", "Kan|Neredeyse siyah kırmızıdan koyu ve parlak kırmızıya; yaralar ve tehlike için.",
            "Darah|Merah nyaris hitam ke merah tua hingga merah terang, untuk luka dan bahaya.", "Máu|Đỏ gần đen sang đỏ thẫm rồi đỏ tươi, cho vết thương và nguy hiểm.", "เลือด|จากแดงเกือบดำผ่านแดงเข้มไปแดงสด สำหรับบาดแผลและอันตราย"),
            ["red", "game", "effects"], G("Blood", [S(0, 0x1A0000), S(0.5, 0x8A0B0B), S(1, 0xE52222)])),
        new("clear-sky", "Clear Sky", "Deep daytime blue fading to a pale horizon.", T(
            "맑은 하늘|짙은 낮 하늘 파랑에서 옅은 지평선으로.", "青空|深い昼の青から淡い地平線へ。", "晴空|从深邃的白天蓝渐变到浅色地平线。", "晴空|從深邃的白天藍漸變到淺色地平線。",
            "Cielo despejado|Azul diurno profundo que se aclara hacia el horizonte.", "Ciel dégagé|Bleu de jour profond qui pâlit vers l'horizon.",
            "Klarer Himmel|Tiefes Tagesblau, das zum Horizont hin verblasst.", "Céu limpo|Azul diurno profundo clareando até o horizonte.",
            "Ясное небо|Глубокий дневной синий, светлеющий к горизонту.", "Açık Gökyüzü|Koyu gündüz mavisinden soluk ufka.",
            "Langit Cerah|Biru siang yang pekat memudar ke cakrawala pucat.", "Trời quang|Xanh trời ban ngày đậm nhạt dần về đường chân trời.", "ฟ้าใส|น้ำเงินฟ้ากลางวันเข้มจางไปถึงขอบฟ้าสีอ่อน"),
            ["sky", "day", "background"], G("Clear Sky", [S(0, 0x1F5FD6), S(0.6, 0x6FB4F5), S(1, 0xE6F6FF)])),
        new("wood", "Wood", "Four stepped wood browns from dark grain to light plank.", T(
            "나무|어두운 결에서 밝은 판자까지 네 단계로 끊긴 나무 갈색.", "木|暗い木目から明るい板まで 4 段階の木の茶色。", "木头|从深色木纹到浅色木板的四级木棕色。", "木頭|從深色木紋到淺色木板的四級木棕色。",
            "Madera|Cuatro marrones de madera escalonados, de veta oscura a tabla clara.", "Bois|Quatre bruns de bois en paliers, du veinage sombre à la planche claire.",
            "Holz|Vier gestufte Holzbrauntöne von dunkler Maserung bis zu hellem Brett.", "Madeira|Quatro marrons de madeira em degraus, do veio escuro à tábua clara.",
            "Дерево|Четыре ступени древесного коричневого — от тёмных волокон до светлой доски.", "Ahşap|Koyu damardan açık tahtaya dört kademeli ahşap kahvesi.",
            "Kayu|Empat tingkat cokelat kayu dari serat gelap ke papan terang.", "Gỗ|Bốn bậc nâu gỗ từ vân tối đến tấm ván sáng.", "ไม้|น้ำตาลไม้สี่ระดับ จากลายไม้เข้มถึงแผ่นไม้สว่าง"),
            ["texture", "wood", "ramp"], G("Wood", [S(0, 0x3D2214), S(0.33, 0x6E4127), S(0.66, 0xA4693D), S(1, 0xD4A06A)], GradientInterpolation.Steps)),
        new("stone", "Stone", "Four stepped stone grays from shadow to light.", T(
            "돌|그림자에서 밝은 곳까지 네 단계로 끊긴 돌 회색.", "石|影から明るい面まで 4 段階の石の灰色。", "石头|从阴影到亮面的四级石灰色。", "石頭|從陰影到亮面的四級石灰色。",
            "Piedra|Cuatro grises de piedra escalonados, de sombra a luz.", "Pierre|Quatre gris de pierre en paliers, de l'ombre à la lumière.",
            "Stein|Vier gestufte Steingrautöne von Schatten bis Licht.", "Pedra|Quatro cinzas de pedra em degraus, da sombra à luz.",
            "Камень|Четыре ступени серого камня — от тени к свету.", "Taş|Gölgeden ışığa dört kademeli taş grisi.",
            "Batu|Empat tingkat abu-abu batu dari bayangan ke terang.", "Đá|Bốn bậc xám đá từ bóng tối đến sáng.", "หิน|เทาหินสี่ระดับ จากเงาถึงส่วนสว่าง"),
            ["texture", "stone", "ramp"], G("Stone", [S(0, 0x2E3036), S(0.33, 0x55585F), S(0.66, 0x868A90), S(1, 0xBFC2C4)], GradientInterpolation.Steps)),
        new("brick", "Brick", "Four stepped brick reds from mortar shadow to sunlit brick.", T(
            "벽돌|줄눈 그늘에서 햇빛 받은 벽돌까지 네 단계로 끊긴 벽돌 빨강.", "レンガ|目地の影から日なたのレンガまで 4 段階のレンガ色。", "砖块|从砖缝阴影到阳光下砖面的四级砖红。", "磚塊|從磚縫陰影到陽光下磚面的四級磚紅。",
            "Ladrillo|Cuatro rojos ladrillo escalonados, de la sombra del mortero al ladrillo al sol.", "Brique|Quatre rouges brique en paliers, de l'ombre du joint à la brique au soleil.",
            "Ziegel|Vier gestufte Ziegelrottöne vom Fugenschatten bis zum sonnigen Ziegel.", "Tijolo|Quatro vermelhos de tijolo em degraus, da sombra da argamassa ao tijolo ao sol.",
            "Кирпич|Четыре ступени кирпично-красного — от тени шва до освещённого кирпича.", "Tuğla|Derz gölgesinden güneşli tuğlaya dört kademeli tuğla kırmızısı.",
            "Bata|Empat tingkat merah bata dari bayangan nat ke bata tersinar matahari.", "Gạch|Bốn bậc đỏ gạch từ bóng mạch vữa đến viên gạch dưới nắng.", "อิฐ|แดงอิฐสี่ระดับ จากเงาร่องปูนถึงอิฐโดนแดด"),
            ["texture", "building", "ramp"], G("Brick", [S(0, 0x3A1610), S(0.33, 0x7A2E1F), S(0.66, 0xB24A2E), S(1, 0xD9805A)], GradientInterpolation.Steps)),
        new("lagoon", "Lagoon", "Tropical turquoise water to aquamarine to sandy shallows.", T(
            "석호|열대 청록 물에서 아쿠아마린을 지나 모래 얕은 물로.", "ラグーン|南国のターコイズからアクアマリン、砂浜の浅瀬へ。", "泻湖|从热带绿松石色海水经海蓝到沙色浅滩。", "瀉湖|從熱帶綠松石色海水經海藍到沙色淺灘。",
            "Laguna|Agua turquesa tropical a aguamarina y bajíos arenosos.", "Lagon|Eau turquoise tropicale, aigue-marine puis hauts-fonds sableux.",
            "Lagune|Tropisches Türkiswasser über Aquamarin zu sandigem Flachwasser.", "Lagoa|Água turquesa tropical ao água-marinha e águas rasas arenosas.",
            "Лагуна|Тропическая бирюзовая вода, аквамарин и песчаное мелководье.", "Lagün|Tropik turkuaz sudan akuamarine, kumlu sığlıklara.",
            "Laguna|Air toska tropis ke biru laut muda hingga perairan dangkal berpasir.", "Đầm phá|Nước ngọc lam nhiệt đới sang xanh ngọc biển rồi vùng nước cạn cát.", "ลากูน|น้ำสีเทอร์ควอยซ์เขตร้อนผ่านอะความารีนไปน้ำตื้นพื้นทราย"),
            ["water", "tropical", "nature"], G("Lagoon", [S(0, 0x00708A), S(0.45, 0x1CC7C1), S(0.8, 0x9EF0D9), S(1, 0xF3E3B3)])),
        new("heat-map", "Heat Map", "Cold blue through cyan, green and yellow to hot red.", T(
            "열지도|차가운 파랑에서 청록·초록·노랑을 지나 뜨거운 빨강으로.", "ヒートマップ|冷たい青からシアン・緑・黄を経て熱い赤へ。", "热力图|从冷蓝经青、绿、黄到炽热的红。", "熱力圖|從冷藍經青、綠、黃到熾熱的紅。",
            "Mapa de calor|Del azul frío pasando por cian, verde y amarillo al rojo caliente.", "Carte de chaleur|Du bleu froid au cyan, vert et jaune jusqu'au rouge brûlant.",
            "Wärmekarte|Von kaltem Blau über Cyan, Grün und Gelb zu heißem Rot.", "Mapa de calor|Do azul frio passando por ciano, verde e amarelo ao vermelho quente.",
            "Тепловая карта|От холодного синего через голубой, зелёный и жёлтый к горячему красному.", "Isı Haritası|Soğuk maviden camgöbeği, yeşil ve sarıdan sıcak kırmızıya.",
            "Peta Panas|Biru dingin lewat sian, hijau, dan kuning ke merah panas.", "Bản đồ nhiệt|Xanh lạnh qua xanh lơ, xanh lá, vàng đến đỏ nóng.", "แผนที่ความร้อน|จากน้ำเงินเย็นผ่านฟ้า เขียว เหลือง ไปแดงร้อน"),
            ["data", "temperature", "effects"], G("Heat Map", [S(0, 0x0A1A8C), S(0.25, 0x0A9BE0), S(0.5, 0x2ED158), S(0.75, 0xFFD21F), S(1, 0xE0141E)])),
        new("handheld-green", "Handheld Green", "The classic four greens of an old handheld game screen, stepped.", T(
            "휴대용 게임기 초록|옛 휴대용 게임기 화면의 네 가지 초록(단계로 끊김).", "携帯ゲーム機グリーン|昔の携帯ゲーム機画面の 4 色の緑（段階）。", "掌机绿|老式掌机屏幕的经典四种绿色（分级）。", "掌機綠|老式掌機螢幕的經典四種綠色（分級）。",
            "Verde portátil|Los cuatro verdes clásicos de una vieja consola portátil, escalonados.", "Vert console portable|Les quatre verts classiques d'un vieil écran de console portable, en paliers.",
            "Handheld-Grün|Die klassischen vier Grüntöne eines alten Handheld-Bildschirms, gestuft.", "Verde portátil|Os quatro verdes clássicos de uma tela de videogame portátil antigo, em degraus.",
            "Зелёный экран|Четыре классических зелёных старой портативной консоли, ступенями.", "Avuç Konsolu Yeşili|Eski el konsolu ekranının dört klasik yeşili, kademeli.",
            "Hijau Konsol Genggam|Empat hijau klasik layar konsol genggam lama, bertingkat.", "Xanh máy chơi game cầm tay|Bốn sắc xanh kinh điển của màn hình máy chơi game cầm tay cũ, theo bậc.", "เขียวเครื่องเกมพกพา|เขียวสี่สีคลาสสิกของจอเครื่องเกมพกพารุ่นเก่า แบบขั้น"),
            ["retro", "palette", "ramp"], G("Handheld Green", [S(0, 0x0F380F), S(0.33, 0x306230), S(0.66, 0x8BAC0F), S(1, 0x9BBC0F)], GradientInterpolation.Steps, space: GradientColorSpace.Rgb)),
        new("sepia", "Sepia", "Old photo browns from dark umber to cream.", T(
            "세피아|짙은 암갈색에서 크림색까지 옛 사진 갈색.", "セピア|濃いアンバーからクリームまでの古い写真の茶色。", "棕褐色|从深褐到奶油色的老照片色调。", "棕褐色|從深褐到奶油色的老照片色調。",
            "Sepia|Marrones de foto antigua, de umbra oscura a crema.", "Sépia|Bruns de vieille photo, de la terre d'ombre au crème.",
            "Sepia|Altfoto-Brauntöne von dunkler Umbra bis Creme.", "Sépia|Marrons de foto antiga, do âmbar-escuro ao creme.",
            "Сепия|Коричневые тона старого фото — от тёмной умбры до кремового.", "Sepya|Koyu umbradan kreme eski fotoğraf kahvesi.",
            "Sepia|Cokelat foto lama dari umber gelap ke krem.", "Nâu đỏ cổ điển|Sắc nâu ảnh cũ từ nâu đất đậm đến kem.", "ซีเปีย|น้ำตาลภาพถ่ายเก่า จากน้ำตาลเข้มถึงสีครีม"),
            ["retro", "photo", "vintage"], G("Sepia", [S(0, 0x2A1A0E), S(0.5, 0x8C6239), S(1, 0xF5E6C8)], space: GradientColorSpace.Rgb)),
        new("shadow-fade", "Shadow Fade", "Soft black shadow fading to transparent, for drop shadows and vignettes.", T(
            "그림자 페이드|부드러운 검은 그림자에서 투명으로 — 그림자·비네트에.", "影フェード|やわらかな黒い影から透明へ。ドロップシャドウ・周辺減光に。", "阴影渐隐|从柔和的黑色阴影渐变为透明，适合投影和暗角。", "陰影漸隱|從柔和的黑色陰影漸變為透明，適合投影和暗角。",
            "Desvanecido de sombra|Sombra negra suave que se vuelve transparente, para sombras y viñetas.", "Fondu d'ombre|Ombre noire douce qui devient transparente, pour ombres portées et vignettes.",
            "Schattenverlauf|Weicher schwarzer Schatten, der transparent wird – für Schlagschatten und Vignetten.", "Esmaecer sombra|Sombra preta suave que fica transparente, para sombras e vinhetas.",
            "Затухание тени|Мягкая чёрная тень, переходящая в прозрачность, — для теней и виньеток.", "Gölge Solması|Yumuşak siyah gölgeden saydama; gölgeler ve vinyetler için.",
            "Pudar Bayangan|Bayangan hitam lembut memudar ke transparan untuk bayangan jatuh dan vinyet.", "Bóng mờ dần|Bóng đen dịu chuyển dần sang trong suốt, cho đổ bóng và viền tối.", "เงาจาง|เงาดำนุ่มที่จางเป็นโปร่งใส สำหรับเงาตกและขอบมืด"),
            ["shadow", "transparent", "effects"], G("Shadow Fade", [S(0, 0x000000), S(1, 0x000000)], alpha: [new(0, 170), new(1, 0)], space: GradientColorSpace.Rgb)),
        new("glow-fade", "Glow Fade", "Warm white-gold light fading to transparent, for glows and light beams.", T(
            "빛 페이드|따뜻한 흰 금빛에서 투명으로 — 빛 번짐·빛줄기에.", "光フェード|暖かな白金の光から透明へ。光のにじみ・光線に。", "光晕渐隐|温暖的白金色光渐变为透明，适合光晕和光束。", "光暈漸隱|溫暖的白金色光漸變為透明，適合光暈和光束。",
            "Desvanecido de brillo|Luz blanca dorada cálida que se vuelve transparente, para brillos y haces.", "Fondu lumineux|Lumière blanc doré chaude qui devient transparente, pour halos et faisceaux.",
            "Lichtverlauf|Warmes weißgoldenes Licht, das transparent wird – für Leuchten und Lichtstrahlen.", "Esmaecer brilho|Luz branco-dourada quente que fica transparente, para brilhos e feixes.",
            "Затухание свечения|Тёплый бело-золотой свет, переходящий в прозрачность, — для свечений и лучей.", "Işıltı Solması|Sıcak beyaz altın ışıktan saydama; ışıltılar ve ışık huzmeleri için.",
            "Pudar Cahaya|Cahaya putih keemasan hangat memudar ke transparan untuk pendar dan berkas cahaya.", "Ánh sáng mờ dần|Ánh trắng vàng ấm chuyển dần sang trong suốt, cho quầng sáng và tia sáng.", "แสงจาง|แสงขาวทองอบอุ่นที่จางเป็นโปร่งใส สำหรับแสงเรืองและลำแสง"),
            ["light", "transparent", "effects"], G("Glow Fade", [S(0, 0xFFFBE6), S(0.4, 0xFFE08A), S(1, 0xFFB347)], alpha: [new(0, 255), new(0.4, 200), new(1, 0)])),
        new("swamp", "Swamp", "Murky olive water to moss green to muddy brown.", T(
            "늪|탁한 올리브 물에서 이끼 초록을 지나 진흙 갈색으로.", "沼|濁ったオリーブ色の水から苔の緑、泥の茶色へ。", "沼泽|从浑浊橄榄色水经苔绿到泥棕。", "沼澤|從混濁橄欖色水經苔綠到泥棕。",
            "Pantano|Agua oliva turbia a verde musgo y marrón fangoso.", "Marais|Eau olive trouble, vert mousse puis brun boueux.",
            "Sumpf|Trübes olivfarbenes Wasser über Moosgrün zu schlammigem Braun.", "Pântano|Água oliva turva ao verde-musgo e marrom lamacento.",
            "Болото|Мутная оливковая вода, моховой зелёный и грязно-коричневый.", "Bataklık|Bulanık zeytin suyundan yosun yeşiline, çamur kahvesine.",
            "Rawa|Air zaitun keruh ke hijau lumut hingga cokelat lumpur.", "Đầm lầy|Nước ô liu đục sang xanh rêu rồi nâu bùn.", "หนองน้ำ|น้ำสีมะกอกขุ่นผ่านเขียวตะไคร่ไปน้ำตาลโคลน"),
            ["nature", "water", "dark"], G("Swamp", [S(0, 0x1C2414), S(0.4, 0x4A5A26), S(0.75, 0x7D8A3C), S(1, 0x6B5434)])),
        new("coral-reef", "Coral Reef", "Coral pink and orange into tropical turquoise.", T(
            "산호초|산호 분홍·주황에서 열대 청록으로.", "サンゴ礁|コーラルピンク・オレンジから南国のターコイズへ。", "珊瑚礁|从珊瑚粉、橙到热带绿松石色。", "珊瑚礁|從珊瑚粉、橙到熱帶綠松石色。",
            "Arrecife de coral|Rosa y naranja coral hacia el turquesa tropical.", "Récif corallien|Rose et orange corail vers le turquoise tropical.",
            "Korallenriff|Korallrosa und Orange bis zu tropischem Türkis.", "Recife de coral|Rosa e laranja coral até o turquesa tropical.",
            "Коралловый риф|Коралловые розовый и оранжевый, переходящие в тропическую бирюзу.", "Mercan Resifi|Mercan pembesi ve turuncudan tropik turkuaza.",
            "Terumbu Karang|Merah muda dan oranye koral menuju toska tropis.", "Rạn san hô|Hồng và cam san hô chuyển sang ngọc lam nhiệt đới.", "แนวปะการัง|ชมพูและส้มปะการังไปสู่สีเทอร์ควอยซ์เขตร้อน"),
            ["water", "tropical", "colorful"], G("Coral Reef", [S(0, 0xFF6F61), S(0.35, 0xFFA45C), S(0.7, 0x2EC4B6), S(1, 0x0B6E8A)])),
        new("chocolate", "Chocolate", "Dark chocolate to milk chocolate to cream.", T(
            "초콜릿|다크 초콜릿에서 밀크 초콜릿을 지나 크림으로.", "チョコレート|ダークからミルクチョコ、クリームへ。", "巧克力|从黑巧克力经牛奶巧克力到奶油。", "巧克力|從黑巧克力經牛奶巧克力到奶油。",
            "Chocolate|De chocolate negro a chocolate con leche y crema.", "Chocolat|Du chocolat noir au chocolat au lait puis à la crème.",
            "Schokolade|Von Zartbitter über Vollmilch zu Sahne.", "Chocolate|Do chocolate amargo ao ao leite e creme.",
            "Шоколад|От тёмного шоколада через молочный к сливкам.", "Çikolata|Bitter çikolatadan sütlü çikolataya, kremaya.",
            "Cokelat|Cokelat hitam ke cokelat susu hingga krim.", "Sô-cô-la|Sô-cô-la đen sang sô-cô-la sữa rồi kem.", "ช็อกโกแลต|จากดาร์กช็อกโกแลตผ่านมิลค์ช็อกโกแลตไปครีม"),
            ["food", "brown", "sweet"], G("Chocolate", [S(0, 0x2B140A), S(0.5, 0x7B4A2D), S(1, 0xF2DDC2)])),
        new("lemon-lime", "Lemon Lime", "Bright lemon yellow to fresh lime green.", T(
            "레몬라임|밝은 레몬 노랑에서 상큼한 라임 초록으로.", "レモンライム|明るいレモンイエローから爽やかなライムグリーンへ。", "柠檬青柠|从明亮的柠檬黄到清新的青柠绿。", "檸檬萊姆|從明亮的檸檬黃到清新的萊姆綠。",
            "Limón y lima|De amarillo limón brillante a verde lima fresco.", "Citron vert|Du jaune citron vif au vert citron frais.",
            "Zitrone-Limette|Von leuchtendem Zitronengelb zu frischem Limettengrün.", "Limão-siciliano e limão|Do amarelo-limão vivo ao verde-limão fresco.",
            "Лимон-лайм|От яркого лимонно-жёлтого к свежему лаймовому.", "Limon Misket|Parlak limon sarısından taze misket limonu yeşiline.",
            "Lemon Jeruk Nipis|Kuning lemon cerah ke hijau jeruk nipis segar.", "Chanh vàng chanh xanh|Vàng chanh tươi sáng sang xanh chanh mát.", "เลมอนไลม์|จากเหลืองเลมอนสดใสไปเขียวมะนาวสดชื่น"),
            ["fresh", "bright", "food"], G("Lemon Lime", [S(0, 0xFFF35C), S(0.5, 0xD4F542), S(1, 0x5ACB2E)])),
        new("hologram", "Hologram", "Iridescent pastel pink, cyan, yellow and lilac.", T(
            "홀로그램|무지갯빛 파스텔 분홍·청록·노랑·연보라.", "ホログラム|虹色に光るパステルのピンク・シアン・黄・ライラック。", "全息|彩虹光泽的粉彩粉、青、黄和丁香紫。", "全像|彩虹光澤的粉彩粉、青、黃和丁香紫。",
            "Holograma|Rosa, cian, amarillo y lila pastel iridiscentes.", "Hologramme|Rose, cyan, jaune et lilas pastel irisés.",
            "Hologramm|Schillerndes Pastellrosa, Cyan, Gelb und Flieder.", "Holograma|Rosa, ciano, amarelo e lilás pastel iridescentes.",
            "Голограмма|Переливчатые пастельные розовый, голубой, жёлтый и сиреневый.", "Hologram|Yanardöner pastel pembe, camgöbeği, sarı ve leylak.",
            "Hologram|Merah muda, sian, kuning, dan lilac pastel berkilau pelangi.", "Ảnh ba chiều|Hồng, xanh lơ, vàng và tím hoa cà pastel óng ánh.", "โฮโลแกรม|ชมพู ฟ้าอมเขียว เหลือง และไลแลคพาสเทลแวววาวสีรุ้ง"),
            ["shine", "pastel", "magic"], G("Hologram", [S(0, 0xFFB8E6), S(0.33, 0xA8F0FF), S(0.66, 0xFFF5A8), S(1, 0xD4B8FF)])),
        new("midnight", "Midnight", "Black to deep navy to a dim night blue.", T(
            "한밤|검정에서 짙은 남색을 지나 희미한 밤 파랑으로.", "真夜中|黒から濃紺、ほの暗い夜の青へ。", "午夜|从黑色经深藏青到昏暗的夜蓝。", "午夜|從黑色經深藏青到昏暗的夜藍。",
            "Medianoche|De negro a azul marino profundo y un azul nocturno tenue.", "Minuit|Du noir au bleu marine profond puis à un bleu nuit sombre.",
            "Mitternacht|Von Schwarz über tiefes Marineblau zu gedämpftem Nachtblau.", "Meia-noite|Do preto ao azul-marinho profundo e um azul noturno suave.",
            "Полночь|От чёрного через глубокий тёмно-синий к тусклому ночному синему.", "Gece Yarısı|Siyahtan koyu laciverte, loş gece mavisine.",
            "Tengah Malam|Hitam ke biru dongker pekat hingga biru malam redup.", "Nửa đêm|Đen sang xanh hải quân đậm rồi xanh đêm mờ.", "เที่ยงคืน|จากดำผ่านน้ำเงินเข้มไปน้ำเงินกลางคืนสลัว"),
            ["night", "dark", "background"], G("Midnight", [S(0, 0x020308), S(0.5, 0x0B1638), S(1, 0x2A3F7A)])),
    ];

    /// <summary><paramref name="directory"/>에 그라데이션마다 패키지와 올리기 목록(<c>index.json</c>)을 쓰고 다시 읽어 본다. 문제가 있으면 문제마다 한 줄을 남기고 1.</summary>
    public static int Write(string directory)
    {
        Directory.CreateDirectory(directory);
        int problems = 0;
        var listed = new JsonArray();
        var builtIn = OfficialGradientPackages.Ids.ToHashSet(StringComparer.Ordinal);
        foreach (var item in Items)
        {
            string packageId = OfficialGradientPackages.PackageId(item.Id);
            if (builtIn.Contains(item.Id) || Items.Count(i => i.Id == item.Id) > 1)
            {
                Console.Error.WriteLine($"{packageId}: id already used");
                problems++;
                continue;
            }
            if (item.Translations.Length != Languages.Length)
            {
                Console.Error.WriteLine($"{packageId}: {item.Translations.Length} translations, expected {Languages.Length}");
                problems++;
                continue;
            }
            var translations = new Dictionary<string, AssetTranslation>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Languages.Length; i++) translations[Languages[i]] = new AssetTranslation(item.Translations[i].Name, item.Translations[i].Summary);
            var builder = new AssetPackageBuilder(new AssetManifest
            {
                Id = packageId, Version = Version, Name = item.Name, Description = item.Description, Translations = translations,
                Author = OfficialEffectPackages.Author, License = OfficialEffectPackages.License, MinAppVersion = MinAppVersion,
            });
            builder.Add(AssetKinds.Gradient, new GradientAsset("", item.Gradient), AssetPreview.Package(new GradientAsset("", item.Gradient)), segment: item.Id);
            builder.AddDocument("LICENSE.txt", OfficialEffectPackages.LicenseText);
            builder.AddDocument("README.md", $"# {item.Name}\n\n{item.Description} Official Chickxel gradient.\n");
            string packageFile = $"{packageId}-{Version}{AssetPackage.Extension}";
            string packagePath = Path.Combine(directory, packageFile);
            using (var output = File.Create(packagePath)) builder.Write(output);
            if (Check(packageId, item, packagePath) is { } problem)
            {
                Console.Error.WriteLine($"{packageId}: {problem}");
                problems++;
                continue;
            }
            listed.Add(new JsonObject
            {
                ["id"] = packageId, ["version"] = Version, ["name"] = item.Name, ["summary"] = item.Description,
                ["tags"] = new JsonArray([.. item.Tags.Append("gradient").Append("official").Take(8).Select(tag => (JsonNode)JsonValue.Create(tag)!)]),
                ["kinds"] = new JsonObject { [AssetKinds.Gradient] = 1 },
                ["package"] = new JsonObject { ["url"] = packageFile },
            });
            Console.WriteLine($"wrote: {packageFile}");
        }
        var index = new JsonObject
        {
            ["schemaVersion"] = 1, ["page"] = 1, ["pageCount"] = 1, ["totalCount"] = listed.Count, ["next"] = null, ["packages"] = listed,
        };
        File.WriteAllText(Path.Combine(directory, "index.json"), index.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{Items.Count - problems} of {Items.Count} gradient(s) written to {directory} (index.json lists them for upload).");
        return problems == 0 ? 0 : 1;
    }

    // 쓴 파일을 앱처럼 읽어 같은 그라데이션인지(다르면 까닭)
    private static string? Check(string packageId, Item item, string packagePath)
    {
        AssetPackage read;
        try { read = AssetPackageValidator.Read(packagePath); }
        catch (AssetPackageException ex) { return "package rejected: " + string.Join("; ", ex.Issues.Select(issue => issue.Message)); }
        if (read.Manifest.Id != packageId || read.Manifest.Version != Version || read.Manifest.Translations.Count != Languages.Length) return "unexpected manifest";
        if (read.Items is not [{ Data: GradientAsset asset }]) return "unexpected assets";
        var g = asset.Gradient;
        if (g.Name != item.Gradient.Name || !g.Stops.SequenceEqual(item.Gradient.Stops) || !g.AlphaStops.SequenceEqual(item.Gradient.AlphaStops)
            || g.Interpolation != item.Gradient.Interpolation) return "package gradient differs";
        if (item.Description.Length > 200 || item.Translations.Any(t => t.Summary.Length > 200)) return "summary longer than 200 characters";
        return null;
    }
}
