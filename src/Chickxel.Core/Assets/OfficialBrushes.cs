using Chickxel.Core.Edit;
using Chickxel.Core.IO;

namespace Chickxel.Core.Assets;

/// <summary>
/// 공식 기본 브러시(<c>chickxel.brushes.&lt;ID&gt;</c>, 작성자 <c>chickxel</c>, MIT — 값은 <see cref="BrushPreset.Defaults"/> 그대로): 상점에도 있고(<c>tools/CatalogBuilder --brushes</c>),
/// 앱은 처음 실행에 받은 브러시로 넣는다(<see cref="BundledPackages"/> — 지우면 "기본 브러시 되돌리기"로 다시 넣음). 같은 코드·버전이면 같은 바이트다.
/// 예전처럼 내 브러시 모음에 들어 있던 기본 브러시(고치지 않은 것)는 앱이 이 받은 브러시로 바꾼다(<see cref="MatchesDefault"/>).
/// </summary>
public static class OfficialBrushes
{
    public const string Prefix = "chickxel.brushes.";
    /// <summary>패키지 버전(올리면 고치지 않은 설치본이 업데이트된다).</summary>
    public const string Version = "1.0.0";

    /// <summary>패키지 번역 언어(<see cref="Item.Translations"/> 차례).</summary>
    public static readonly string[] Languages = ["ko", "ja", "zh-Hans", "zh-Hant", "es", "fr", "de", "pt-BR", "ru", "tr", "id", "vi", "th"];

    /// <summary>브러시 하나: ID, 영어 이름·설명, 언어마다 (이름, 요약)(<see cref="Languages"/> 차례), 꼬리표, 브러시 값(이름은 영어 이름으로 채움).</summary>
    public sealed record Item(string Id, string Name, string Description, (string Name, string Summary)[] Translations, string[] Tags, BrushPreset Brush);

    /// <summary>언어마다 "이름|요약"(<see cref="Languages"/> 차례).</summary>
    public static (string Name, string Summary)[] T(params string[] items)
        => [.. items.Select(item => item.IndexOf('|') is var bar and > 0 ? (item[..bar], item[(bar + 1)..]) : throw new ArgumentException(item))];

    private static readonly IReadOnlyList<BrushPreset> Defaults = BrushPreset.Defaults(["", "", "", "", "", "", ""]);

    /// <summary>앱의 기본 브러시(넣는 차례 = 목록 차례, <see cref="BrushPreset.Defaults"/> 차례).</summary>
    public static IReadOnlyList<Item> Items { get; } =
    [
        new("round", "Round Brush", "A plain solid round brush, 3 px. The starting point for your own brushes.", T(
            "둥근 브러시|3px 꽉 찬 둥근 브러시 — 내 브러시를 만드는 출발점.",
            "丸ブラシ|3px の塗りつぶしの丸いブラシ。自分のブラシ作りの出発点に。",
            "圆形画笔|3px 实心圆形画笔，自制画笔的起点。",
            "圓形筆刷|3px 實心圓形筆刷，自製筆刷的起點。",
            "Pincel redondo|Pincel redondo sólido de 3 px; punto de partida para tus pinceles.",
            "Pinceau rond|Pinceau rond plein de 3 px, point de départ de vos pinceaux.",
            "Runder Pinsel|Voller runder Pinsel mit 3 px – Ausgangspunkt für eigene Pinsel.",
            "Pincel redondo|Pincel redondo sólido de 3 px, ponto de partida para seus pincéis.",
            "Круглая кисть|Сплошная круглая кисть 3 px — основа для своих кистей.",
            "Yuvarlak Fırça|3 px dolu yuvarlak fırça; kendi fırçalarınız için başlangıç.",
            "Kuas Bulat|Kuas bulat padat 3 px, titik awal untuk kuas Anda.",
            "Cọ tròn|Cọ tròn đặc 3 px, điểm khởi đầu cho cọ của bạn.",
            "แปรงกลม|แปรงกลมทึบ 3px จุดเริ่มต้นสำหรับแปรงของคุณ"),
            ["basic", "round"], Defaults[0]),
        new("tapered-pen", "Tapered Pen", "Thin at the start and end of each stroke; pen pressure sets the width.", T(
            "가늘어지는 펜|획의 처음과 끝이 가늘어지고, 펜 필압으로 굵기가 바뀝니다.",
            "入り抜きペン|ストロークの始めと終わりが細くなり、筆圧で太さが変わります。",
            "渐细钢笔|笔画首尾渐细，笔压控制粗细。",
            "漸細鋼筆|筆畫首尾漸細，筆壓控制粗細。",
            "Pluma afilada|Fina al inicio y al final del trazo; la presión fija el grosor.",
            "Plume effilée|Fine au début et à la fin du trait ; la pression règle l'épaisseur.",
            "Spitz zulaufender Stift|Am Anfang und Ende dünn; der Stiftdruck bestimmt die Breite.",
            "Caneta afilada|Fina no início e no fim do traço; a pressão define a largura.",
            "Сужающееся перо|Тонкое в начале и конце штриха; нажим задаёт толщину.",
            "İncelen Kalem|Çizginin başı ve sonu incelir; kalem basıncı kalınlığı belirler.",
            "Pena Runcing|Tipis di awal dan akhir goresan; tekanan pena mengatur tebal.",
            "Bút thon|Mảnh ở đầu và cuối nét; lực nhấn bút quyết định độ dày.",
            "ปากกาเรียว|เส้นเรียวที่ต้นและปลาย แรงกดปากกากำหนดความหนา"),
            ["pen", "lineart", "pressure"], Defaults[1]),
        new("spray", "Spray", "Random speckles in a 9 px circle, like a spray can.", T(
            "스프레이|9px 원 안에 무작위 점을 뿌리는 스프레이.",
            "スプレー|9px の円の中にランダムな点を吹き付けます。",
            "喷枪|在 9px 圆内喷洒随机斑点。",
            "噴槍|在 9px 圓內噴灑隨機斑點。",
            "Aerosol|Motas aleatorias en un círculo de 9 px, como un aerosol.",
            "Bombe|Points aléatoires dans un cercle de 9 px, comme une bombe de peinture.",
            "Sprühdose|Zufällige Sprenkel in einem 9-px-Kreis wie aus der Sprühdose.",
            "Spray|Pontinhos aleatórios em um círculo de 9 px, como spray.",
            "Баллончик|Случайные крапинки в круге 9 px, как из баллончика.",
            "Sprey|9 px'lik daire içinde rastgele benekler.",
            "Semprot|Bintik acak dalam lingkaran 9 px seperti cat semprot.",
            "Bình xịt|Chấm ngẫu nhiên trong vòng tròn 9 px như bình sơn xịt.",
            "สเปรย์|จุดสุ่มในวงกลม 9px เหมือนกระป๋องสเปรย์"),
            ["spray", "texture"], Defaults[2]),
        new("textured", "Textured Brush", "Square brush with a fixed 50% checker dither for pixel-art shading.", T(
            "질감 붓|50% 고정 바둑판 디더로 칠하는 사각 붓 — 픽셀 아트 명암에.",
            "テクスチャブラシ|50% 固定の市松ディザで塗る四角ブラシ。ドット絵の陰影に。",
            "纹理画笔|以固定 50% 棋盘抖动绘制的方形画笔，用于像素画明暗。",
            "紋理筆刷|以固定 50% 棋盤抖動繪製的方形筆刷，用於像素畫明暗。",
            "Pincel texturizado|Pincel cuadrado con tramado de damero fijo al 50 % para sombrear.",
            "Pinceau texturé|Pinceau carré à tramage en damier fixe de 50 % pour ombrer.",
            "Strukturpinsel|Eckiger Pinsel mit festem 50-%-Schachbrett-Dithering zum Schattieren.",
            "Pincel texturizado|Pincel quadrado com pontilhado xadrez fixo de 50% para sombrear.",
            "Текстурная кисть|Квадратная кисть с фиксированным шахматным дизерингом 50 % для теней.",
            "Dokulu Fırça|Gölgelendirme için sabit %50 dama desenli kare fırça.",
            "Kuas Tekstur|Kuas kotak dengan dither papan catur 50% tetap untuk bayangan.",
            "Cọ vân|Cọ vuông với dither ô bàn cờ cố định 50% để đổ bóng.",
            "แปรงพื้นผิว|แปรงสี่เหลี่ยมที่ลงดิเธอร์ตารางหมากรุก 50% คงที่ สำหรับลงเงา"),
            ["dither", "shading", "texture"], Defaults[3]),
        new("soft", "Soft Brush", "Soft-edged 8 px brush at 70% opacity; lighter with less pen pressure.", T(
            "부드러운 붓|가장자리가 흐린 8px 붓(불투명도 70%), 살살 누르면 더 옅게.",
            "やわらかブラシ|縁がぼけた 8px ブラシ(不透明度 70%)、軽く押すと薄く。",
            "柔边画笔|8px 柔边画笔，不透明度 70%，轻压更淡。",
            "柔邊筆刷|8px 柔邊筆刷，不透明度 70%，輕壓更淡。",
            "Pincel suave|Pincel de 8 px con borde suave al 70 %; más claro con menos presión.",
            "Pinceau doux|Pinceau de 8 px à bord doux, opacité 70 % ; plus léger en appuyant moins.",
            "Weicher Pinsel|Weicher 8-px-Pinsel mit 70 % Deckkraft; heller bei weniger Druck.",
            "Pincel suave|Pincel de 8 px com borda suave a 70%; mais claro com menos pressão.",
            "Мягкая кисть|Кисть 8 px с мягким краем, непрозрачность 70 %; светлее при слабом нажиме.",
            "Yumuşak Fırça|%70 opaklıkta yumuşak kenarlı 8 px fırça; az basınçta daha açık.",
            "Kuas Lembut|Kuas 8 px bertepi lembut, opasitas 70%; lebih tipis bila ditekan ringan.",
            "Cọ mềm|Cọ 8 px viền mềm, độ mờ đục 70%; nhạt hơn khi nhấn nhẹ.",
            "แปรงนุ่ม|แปรง 8px ขอบนุ่ม ความทึบ 70% กดเบาจะจางลง"),
            ["soft", "blend", "pressure"], Defaults[4]),
        new("color-scatter", "Color Scatter", "Scatters small diamonds with random size, hue and brightness along the stroke.", T(
            "색 흩뿌리기|크기·색조·밝기가 제각각인 작은 마름모를 획을 따라 흩뿌립니다.",
            "カラー散布|大きさ・色相・明るさがばらばらの小さなひし形をストロークに沿って散らします。",
            "彩色散布|沿笔画散布大小、色相和亮度各异的小菱形。",
            "彩色散布|沿筆畫散布大小、色相和亮度各異的小菱形。",
            "Dispersión de color|Esparce rombos con tamaño, tono y brillo aleatorios a lo largo del trazo.",
            "Dispersion de couleurs|Disperse de petits losanges de taille, teinte et luminosité aléatoires.",
            "Farbstreuung|Streut kleine Rauten mit zufälliger Größe, Farbton und Helligkeit.",
            "Dispersão de cor|Espalha losangos com tamanho, matiz e brilho aleatórios ao longo do traço.",
            "Цветной разброс|Разбрасывает ромбики случайного размера, оттенка и яркости.",
            "Renk Saçma|Çizgi boyunca rastgele boyut, ton ve parlaklıkta küçük eşkenar dörtgenler saçar.",
            "Tabur Warna|Menabur belah ketupat kecil dengan ukuran, rona, dan kecerahan acak.",
            "Rải màu|Rải các hình thoi nhỏ với kích thước, sắc độ và độ sáng ngẫu nhiên.",
            "โปรยสี|โปรยข้าวหลามตัดเล็กขนาด สี และความสว่างสุ่มไปตามเส้น"),
            ["scatter", "color", "jitter"], Defaults[5]),
        new("flat-pen", "Flat Pen", "A flat 45° nib, 9 px: wide one way and thin the other, like a calligraphy pen; pen pressure sets the width.", T(
            "납작 펜|45° 기운 9px 납작한 펜촉 — 서예 펜처럼 한쪽은 굵고 한쪽은 가늘며, 필압으로 굵기가 바뀝니다.",
            "平筆ペン|45° に傾いた 9px の平たいペン先。カリグラフィーペンのように一方は太く一方は細く、筆圧で太さが変わります。",
            "扁头笔|倾斜 45° 的 9px 扁平笔尖，像书法笔一样一边粗一边细，笔压控制粗细。",
            "扁頭筆|傾斜 45° 的 9px 扁平筆尖，像書法筆一樣一邊粗一邊細，筆壓控制粗細。",
            "Pluma plana|Plumilla plana de 9 px a 45°: ancha en un sentido y fina en el otro, como caligrafía; la presión fija el grosor.",
            "Plume plate|Bec plat de 9 px à 45° : large dans un sens, fin dans l'autre, comme en calligraphie ; la pression règle l'épaisseur.",
            "Flache Feder|Flache 9-px-Feder in 45°: in eine Richtung breit, in die andere dünn wie beim Kalligrafieren; Druck bestimmt die Breite.",
            "Pena chata|Pena chata de 9 px a 45°: larga num sentido e fina no outro, como caligrafia; a pressão define a largura.",
            "Плоское перо|Плоское перо 9 px под 45°: широкое в одну сторону и тонкое в другую, как в каллиграфии; нажим задаёт толщину.",
            "Yassı Kalem|45° eğik 9 px yassı uç: hat kalemi gibi bir yönde kalın, diğerinde ince; basınç kalınlığı belirler.",
            "Pena Pipih|Mata pena pipih 9 px miring 45°: lebar ke satu arah dan tipis ke arah lain seperti kaligrafi; tekanan mengatur tebal.",
            "Bút dẹt|Ngòi dẹt 9 px nghiêng 45°: một chiều dày, chiều kia mảnh như bút thư pháp; lực nhấn quyết định độ dày.",
            "ปากกาหัวแบน|หัวปากกาแบน 9px เอียง 45° ด้านหนึ่งหนา อีกด้านบาง แบบปากกาคัดลายมือ แรงกดกำหนดความหนา"),
            ["pen", "calligraphy", "pressure"], Defaults[6]),
    ];

    /// <summary>브러시의 패키지 ID.</summary>
    public static string PackageId(Item item) => Prefix + item.Id;

    /// <summary>패키지에 넣는 브러시 값(이름 = 영어 이름, 바로잡은 값).</summary>
    public static BrushPreset PackagedBrush(Item item) => (item.Brush with { Id = "", Name = item.Name }).Normalized();

    /// <summary>
    /// 브러시 패키지 바이트(<c>.chickxel-asset</c>, 미리보기는 견본 획, 앱의 모든 언어로 이름·요약, 최소 앱 버전은 쓰는 값에 맞춤 — <see cref="BrushFormat.RequiredAppVersion"/>).
    /// 번역 수가 틀리면 <see cref="InvalidDataException"/>.
    /// </summary>
    public static byte[] Build(Item item, string version = Version)
    {
        if (item.Translations.Length != Languages.Length)
            throw new InvalidDataException($"{PackageId(item)}: {item.Translations.Length} translations, expected {Languages.Length}");
        var brush = PackagedBrush(item);
        var translations = new Dictionary<string, AssetTranslation>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Languages.Length; i++) translations[Languages[i]] = new AssetTranslation(item.Translations[i].Name, item.Translations[i].Summary);
        var builder = new AssetPackageBuilder(new AssetManifest
        {
            Id = PackageId(item), Version = version, Name = item.Name, Description = item.Description, Translations = translations,
            Author = OfficialEffectPackages.Author, License = OfficialEffectPackages.License, MinAppVersion = BrushFormat.RequiredAppVersion(brush),
        });
        var asset = new BrushAsset("", brush);
        builder.Add(AssetKinds.Brush, asset, AssetPreview.Package(asset), segment: item.Id);
        builder.AddDocument("LICENSE.txt", OfficialEffectPackages.LicenseText);
        builder.AddDocument("README.md", $"# {item.Name}\n\n{item.Description} Official Chickxel brush for the Brush tool.\n");
        using var output = new MemoryStream();
        builder.Write(output);
        return output.ToArray();
    }

    /// <summary>앱에 든 기본 브러시 패키지(<see cref="Items"/> 차례).</summary>
    public static IEnumerable<BundledPackage> Bundled
        => Items.Select(item => new BundledPackage(AssetKinds.Brush, PackageId(item), Version, () => Build(item), entry => entry.Kind == AssetKinds.Brush));

    /// <summary>
    /// 내 브러시 모음의 <paramref name="preset"/>이 예전에 앱이 넣은 기본 브러시 <paramref name="item"/> 그대로인지: 값이 같고(이름표·이름 빼고)
    /// 이름이 <paramref name="appName"/>(그 기본 브러시의 지금 화면 언어 이름) 또는 패키지의 이름(영어·번역)이다.
    /// </summary>
    public static bool MatchesDefault(BrushPreset preset, Item item, string appName)
    {
        var a = preset.Normalized();
        var b = item.Brush.Normalized();
        if (a with { Id = "", Name = "" } != b with { Id = "", Name = "" }) return false;
        return preset.Name == appName || preset.Name == item.Name || item.Translations.Any(t => t.Name == preset.Name);
    }
}
