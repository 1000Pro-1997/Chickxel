using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;

namespace CatalogBuilder;

/// <summary>
/// 상점에 올리는 공식 브러시(<c>--brushes &lt;폴더&gt;</c>): 앱의 기본 브러시 여섯 가지(<see cref="BrushPreset.Defaults"/>와 같은 값)와 앱에 넣지 않는 브러시.
/// 브러시마다 패키지(<c>chickxel.brushes.&lt;ID&gt;-&lt;버전&gt;.chickxel-asset</c> — 획 미리보기, 앱의 모든 언어로 이름·요약)와, 서버의 공식 패키지 올리기
/// (<c>chick up --catalog &lt;폴더&gt;</c>)가 읽는 목록 <c>index.json</c>을 쓴다. 쓴 뒤 앱의 패키지 검사(엄격)로 다시 읽어 같은 브러시인지 본다.
/// </summary>
internal static class LocalBrushes
{
    private const string Prefix = "chickxel.brushes.";
    private const string Version = "1.0.0";

    private static readonly string[] Languages = ["ko", "ja", "zh-Hans", "zh-Hant", "es", "fr", "de", "pt-BR", "ru", "tr", "id", "vi", "th"];

    /// <summary>브러시 하나: ID, 영어 이름·설명, 언어마다 (이름, 요약)(<see cref="Languages"/> 차례), 꼬리표, 브러시 값(이름은 영어 이름으로 채움).</summary>
    private sealed record Item(string Id, string Name, string Description, (string Name, string Summary)[] Translations, string[] Tags, BrushPreset Brush);

    /// <summary>언어마다 "이름|요약"(<see cref="Languages"/> 차례).</summary>
    private static (string Name, string Summary)[] T(params string[] items)
        => [.. items.Select(item => item.IndexOf('|') is var bar and > 0 ? (item[..bar], item[(bar + 1)..]) : throw new ArgumentException(item))];

    private static readonly IReadOnlyList<BrushPreset> Defaults = BrushPreset.Defaults(["", "", "", "", "", ""]);

    private static IReadOnlyList<Item> Items { get; } =
    [
        // ── 앱의 기본 브러시 여섯 가지(값은 BrushPreset.Defaults 그대로)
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

        // ── 앱에 넣지 않는 브러시
        new("ink-liner", "Ink Liner", "Fine 2 px line-art pen: strong pressure response, tapered ends, thinner when you move fast.", T(
            "잉크 라이너|2px 선화용 펜 — 필압을 크게 받고, 끝이 가늘고, 빨리 그으면 가늘어집니다.",
            "インクライナー|2px の線画ペン。筆圧に強く反応し、入り抜きあり、速く引くと細くなります。",
            "针管笔|2px 线稿笔：笔压响应强，首尾渐细，快速画时变细。",
            "針管筆|2px 線稿筆：筆壓反應強，首尾漸細，快速畫時變細。",
            "Rotulador fino|Pluma de 2 px para lineart: mucha presión, puntas afiladas, más fina rápida.",
            "Feutre fin|Stylo de 2 px pour l'encrage : très sensible à la pression, pointes effilées.",
            "Fineliner|2-px-Linienstift: starke Druckreaktion, spitze Enden, schnell gezogen dünner.",
            "Caneta nanquim|Caneta de 2 px para lineart: muita pressão, pontas finas, mais fina rápida.",
            "Линер|Перо 2 px для лайнарта: сильный нажим, острые концы, тоньше на скорости.",
            "Çizim Kalemi|2 px çizgi kalemi: güçlü basınç tepkisi, sivri uçlar, hızlıda incelir.",
            "Pena Tinta|Pena garis 2 px: respons tekanan kuat, ujung runcing, menipis bila cepat.",
            "Bút kim|Bút nét 2 px: nhạy lực nhấn, đầu nét thon, vẽ nhanh thì mảnh hơn.",
            "ปากกาตัดเส้น|ปากกาเส้น 2px ตอบสนองแรงกดมาก ปลายเรียว ลากเร็วแล้วบางลง"),
            ["pen", "lineart", "pressure"],
            new() { Shape = BrushShape.Circle, Size = 2, StartTaper = 6, EndTaper = 10, PressureSize = 100, SpeedSize = -40 }),
        new("marker", "Marker", "Flat 4 px square marker at 80% opacity; one stroke never builds up over itself.", T(
            "마커|4px 사각 마커(불투명도 80%) — 한 획 안에서는 겹쳐도 진해지지 않습니다.",
            "マーカー|4px の四角いマーカー(不透明度 80%)。1 回のストロークでは重ねても濃くなりません。",
            "马克笔|4px 方头马克笔，不透明度 80%，同一笔内重叠不会加深。",
            "麥克筆|4px 方頭麥克筆，不透明度 80%，同一筆內重疊不會加深。",
            "Marcador|Marcador cuadrado de 4 px al 80 %; un trazo no se oscurece sobre sí mismo.",
            "Marqueur|Marqueur carré de 4 px à 80 % ; un même trait ne fonce pas en se croisant.",
            "Marker|Flacher 4-px-Marker mit 80 %; ein Strich dunkelt sich selbst nicht nach.",
            "Marcador|Marcador quadrado de 4 px a 80%; o traço não escurece sobre si mesmo.",
            "Маркер|Плоский квадратный маркер 4 px, 80 %; штрих не темнеет сам на себе.",
            "Keçeli Kalem|%80 opaklıkta 4 px kare uç; tek çizgi kendi üstünde koyulaşmaz.",
            "Spidol|Spidol kotak 4 px opasitas 80%; satu goresan tidak menebal sendiri.",
            "Bút dạ|Bút dạ vuông 4 px, 80%; một nét chồng lên chính nó không đậm thêm.",
            "มาร์กเกอร์|มาร์กเกอร์หัวเหลี่ยม 4px ความทึบ 80% เส้นเดียวทับตัวเองไม่เข้มขึ้น"),
            ["marker", "flat"],
            new() { Shape = BrushShape.Square, Size = 4, Opacity = 80 }),
        new("highlighter", "Highlighter", "Wide 6 px see-through stroke at 40% opacity for glazing and quick tints.", T(
            "형광펜|넓은 6px 반투명 획(불투명도 40%) — 색 덧입히기·빠른 물들이기에.",
            "蛍光ペン|幅 6px の半透明ストローク(不透明度 40%)。色の重ね塗りに。",
            "荧光笔|6px 宽的半透明笔画，不透明度 40%，用于罩色和快速着色。",
            "螢光筆|6px 寬的半透明筆畫，不透明度 40%，用於罩色和快速著色。",
            "Resaltador|Trazo translúcido de 6 px al 40 % para veladuras y tintes rápidos.",
            "Surligneur|Trait translucide de 6 px à 40 % pour glacis et teintes rapides.",
            "Textmarker|Breiter, durchscheinender 6-px-Strich mit 40 % zum Lasieren.",
            "Marca-texto|Traço translúcido de 6 px a 40% para veladuras e tons rápidos.",
            "Текстовыделитель|Широкий полупрозрачный штрих 6 px, 40 %, для лессировки.",
            "Fosforlu Kalem|%40 opaklıkta 6 px yarı saydam çizgi; sır ve hızlı renk için.",
            "Stabilo|Goresan tembus 6 px opasitas 40% untuk lapisan warna cepat.",
            "Bút dạ quang|Nét trong suốt 6 px, 40%, để phủ màu và nhuộm nhanh.",
            "ปากกาเน้นข้อความ|เส้นโปร่ง 6px ความทึบ 40% สำหรับเคลือบสีและแต้มสีเร็ว"),
            ["marker", "transparent"],
            new() { Shape = BrushShape.Square, Size = 6, Opacity = 40 }),
        new("chalk", "Chalk", "Grainy 5 px chalk: about half the pixels land, with slight wobble and brightness grain.", T(
            "분필|5px 거친 분필 — 칸의 절반쯤만 칠해지고, 조금 흔들리며 밝기가 들쭉날쭉합니다.",
            "チョーク|5px のざらついたチョーク。半分ほどのピクセルに乗り、少し揺れて明るさがばらつきます。",
            "粉笔|5px 颗粒粉笔：约一半像素上色，略有抖动和明暗颗粒。",
            "粉筆|5px 顆粒粉筆：約一半像素上色，略有抖動和明暗顆粒。",
            "Tiza|Tiza granulada de 5 px: pinta la mitad de los píxeles, con temblor y grano.",
            "Craie|Craie granuleuse de 5 px : la moitié des pixels, léger tremblé et grain.",
            "Kreide|Körnige 5-px-Kreide: etwa die Hälfte der Pixel, leichtes Zittern und Körnung.",
            "Giz|Giz granulado de 5 px: metade dos pixels, leve tremor e granulação de brilho.",
            "Мел|Зернистый мел 5 px: примерно половина пикселей, лёгкое дрожание и зерно.",
            "Tebeşir|5 px pürüzlü tebeşir: piksellerin yarısı, hafif titreme ve parlaklık tanesi.",
            "Kapur|Kapur kasar 5 px: sekitar separuh piksel, sedikit goyang dan butiran.",
            "Phấn|Phấn sần 5 px: khoảng nửa số điểm ảnh, hơi rung và lấm tấm độ sáng.",
            "ชอล์ก|ชอล์กหยาบ 5px ลงราวครึ่งหนึ่งของพิกเซล สั่นเล็กน้อยและมีเม็ดความสว่าง"),
            ["texture", "rough", "chalk"],
            new() { Shape = BrushShape.Circle, Size = 5, Texture = BrushTexture.Noise, Density = 55, PositionJitter = 1, BrightnessJitter = 8 }),
        new("charcoal", "Charcoal", "Soft square charcoal with a 50% ordered texture; press harder for darker marks.", T(
            "목탄|50% 규칙 무늬의 부드러운 사각 목탄 — 세게 누를수록 진하게.",
            "木炭|50% の規則模様のやわらかな四角い木炭。強く押すほど濃く。",
            "炭笔|带 50% 规则纹理的柔和方形炭笔，用力越大越深。",
            "炭筆|帶 50% 規則紋理的柔和方形炭筆，用力越大越深。",
            "Carboncillo|Carboncillo cuadrado suave con textura ordenada del 50 %; más oscuro al presionar.",
            "Fusain|Fusain carré doux à texture ordonnée de 50 % ; plus sombre en appuyant.",
            "Kohle|Weiche eckige Kohle mit 50-%-Rastertextur; dunkler bei mehr Druck.",
            "Carvão|Carvão quadrado suave com textura ordenada de 50%; mais escuro ao pressionar.",
            "Уголь|Мягкий квадратный уголь с упорядоченной текстурой 50 %; темнее при нажиме.",
            "Kömür Kalem|%50 düzenli dokulu yumuşak kare kömür; bastıkça koyulaşır.",
            "Arang|Arang kotak lembut dengan tekstur teratur 50%; makin gelap bila ditekan.",
            "Than chì|Than vuông mềm với vân đều 50%; nhấn mạnh thì đậm hơn.",
            "ถ่าน|ถ่านสี่เหลี่ยมนุ่มลายเป็นระเบียบ 50% กดแรงแล้วเข้มขึ้น"),
            ["texture", "shading", "pressure"],
            new() { Shape = BrushShape.Square, Size = 6, Texture = BrushTexture.Ordered, Density = 50, Softness = 20, PressureOpacity = 50 }),
        new("airbrush", "Airbrush", "Large 12 px fully soft brush at 35% opacity for glows and gentle gradients.", T(
            "에어브러시|큰 12px 아주 흐린 붓(불투명도 35%) — 빛 번짐과 부드러운 그라데이션에.",
            "エアブラシ|大きな 12px の完全にぼけたブラシ(不透明度 35%)。光やなめらかなグラデーションに。",
            "喷笔|12px 全柔边大画笔，不透明度 35%，用于光晕和柔和渐变。",
            "噴筆|12px 全柔邊大筆刷，不透明度 35%，用於光暈和柔和漸層。",
            "Aerógrafo|Pincel grande de 12 px totalmente suave al 35 % para brillos y degradados.",
            "Aérographe|Grand pinceau de 12 px très doux à 35 % pour halos et dégradés doux.",
            "Airbrush|Großer, ganz weicher 12-px-Pinsel mit 35 % für Leuchten und sanfte Verläufe.",
            "Aerógrafo|Pincel grande de 12 px bem suave a 35% para brilhos e degradês suaves.",
            "Аэрограф|Большая очень мягкая кисть 12 px, 35 %, для свечения и плавных переходов.",
            "Hava Fırçası|%35 opaklıkta 12 px tamamen yumuşak fırça; parıltı ve yumuşak geçişler.",
            "Airbrush|Kuas besar 12 px sangat lembut opasitas 35% untuk pendar dan gradasi halus.",
            "Cọ phun|Cọ lớn 12 px mềm hoàn toàn, 35%, cho quầng sáng và chuyển màu dịu.",
            "แอร์บรัช|แปรงใหญ่ 12px นุ่มสุด ความทึบ 35% สำหรับแสงเรืองและไล่สีนุ่ม"),
            ["soft", "glow", "pressure"],
            new() { Shape = BrushShape.Circle, Size = 12, Opacity = 35, Softness = 100, PressureOpacity = 80 }),
        new("dither-25", "Dither 25%", "Square 6 px brush that fills a quarter of the pixels in a fixed Bayer pattern.", T(
            "디더 25%|고정 Bayer 무늬로 칸의 4분의 1만 칠하는 6px 사각 붓.",
            "ディザ 25%|固定 Bayer 模様でピクセルの 4 分の 1 だけ塗る 6px の四角ブラシ。",
            "抖动 25%|以固定 Bayer 图案只填四分之一像素的 6px 方形画笔。",
            "抖動 25%|以固定 Bayer 圖案只填四分之一像素的 6px 方形筆刷。",
            "Tramado 25 %|Pincel cuadrado de 6 px que rellena un cuarto de los píxeles con patrón Bayer.",
            "Tramage 25 %|Pinceau carré de 6 px qui remplit un quart des pixels en motif Bayer fixe.",
            "Dither 25 %|Eckiger 6-px-Pinsel, der ein Viertel der Pixel im festen Bayer-Muster füllt.",
            "Pontilhado 25%|Pincel quadrado de 6 px que preenche um quarto dos pixels em padrão Bayer.",
            "Дизеринг 25 %|Квадратная кисть 6 px, закрашивает четверть пикселей узором Байера.",
            "Dither %25|Piksellerin dörtte birini sabit Bayer deseniyle dolduran 6 px kare fırça.",
            "Dither 25%|Kuas kotak 6 px yang mengisi seperempat piksel dengan pola Bayer tetap.",
            "Dither 25%|Cọ vuông 6 px tô một phần tư số điểm ảnh theo mẫu Bayer cố định.",
            "ดิเธอร์ 25%|แปรงสี่เหลี่ยม 6px ที่ลงหนึ่งในสี่ของพิกเซลด้วยลาย Bayer คงที่"),
            ["dither", "shading"],
            new() { Shape = BrushShape.Square, Size = 6, Texture = BrushTexture.Ordered, Density = 25 }),
        new("dither-75", "Dither 75%", "Square 6 px brush that fills three quarters of the pixels in a fixed Bayer pattern.", T(
            "디더 75%|고정 Bayer 무늬로 칸의 4분의 3을 칠하는 6px 사각 붓.",
            "ディザ 75%|固定 Bayer 模様でピクセルの 4 分の 3 を塗る 6px の四角ブラシ。",
            "抖动 75%|以固定 Bayer 图案填四分之三像素的 6px 方形画笔。",
            "抖動 75%|以固定 Bayer 圖案填四分之三像素的 6px 方形筆刷。",
            "Tramado 75 %|Pincel cuadrado de 6 px que rellena tres cuartos de los píxeles con patrón Bayer.",
            "Tramage 75 %|Pinceau carré de 6 px qui remplit trois quarts des pixels en motif Bayer fixe.",
            "Dither 75 %|Eckiger 6-px-Pinsel, der drei Viertel der Pixel im festen Bayer-Muster füllt.",
            "Pontilhado 75%|Pincel quadrado de 6 px que preenche três quartos dos pixels em padrão Bayer.",
            "Дизеринг 75 %|Квадратная кисть 6 px, закрашивает три четверти пикселей узором Байера.",
            "Dither %75|Piksellerin dörtte üçünü sabit Bayer deseniyle dolduran 6 px kare fırça.",
            "Dither 75%|Kuas kotak 6 px yang mengisi tiga perempat piksel dengan pola Bayer tetap.",
            "Dither 75%|Cọ vuông 6 px tô ba phần tư số điểm ảnh theo mẫu Bayer cố định.",
            "ดิเธอร์ 75%|แปรงสี่เหลี่ยม 6px ที่ลงสามในสี่ของพิกเซลด้วยลาย Bayer คงที่"),
            ["dither", "shading"],
            new() { Shape = BrushShape.Square, Size = 6, Texture = BrushTexture.Ordered, Density = 75 }),
        new("two-color-dither", "Two-Color Dither", "Ordered 50% dither that mixes your primary and secondary colors dab by dab.", T(
            "두 색 디더|50% 규칙 무늬로 기본색과 보조색을 도장마다 섞어 칠합니다.",
            "2 色ディザ|50% の規則模様で基本色と補助色をスタンプごとに混ぜて塗ります。",
            "双色抖动|以 50% 规则抖动逐笔混合主色和副色。",
            "雙色抖動|以 50% 規則抖動逐筆混合主色和副色。",
            "Tramado bicolor|Tramado ordenado al 50 % que mezcla los colores principal y secundario.",
            "Tramage bicolore|Tramage ordonné à 50 % qui mélange couleurs principale et secondaire.",
            "Zweifarben-Dither|Geordnetes 50-%-Dithering, das Primär- und Sekundärfarbe mischt.",
            "Pontilhado bicolor|Pontilhado ordenado de 50% que mistura as cores primária e secundária.",
            "Двухцветный дизеринг|Упорядоченный дизеринг 50 %, смешивающий основной и дополнительный цвет.",
            "İki Renkli Dither|Ana ve ikincil rengi damga damga karıştıran %50 düzenli dither.",
            "Dither Dua Warna|Dither teratur 50% yang mencampur warna utama dan sekunder.",
            "Dither hai màu|Dither đều 50% trộn màu chính và màu phụ theo từng dấu.",
            "ดิเธอร์สองสี|ดิเธอร์เป็นระเบียบ 50% ผสมสีหลักกับสีรองทีละรอยประทับ"),
            ["dither", "color"],
            new() { Shape = BrushShape.Circle, Size = 6, Texture = BrushTexture.Ordered, Density = 50, ColorSource = BrushColorSource.Random }),
        new("grass-scatter", "Grass Scatter", "Tiny dots scattered from both colors with hue and brightness variation, for grass and foliage.", T(
            "풀 흩뿌리기|두 색에서 고른 작은 점을 색조·밝기를 바꿔 흩뿌립니다 — 풀·덤불에.",
            "草散布|2 色から選んだ小さな点を色相・明るさを変えて散らします。草や茂みに。",
            "草地散布|从两种颜色中取小点散布，色相和亮度有变化，适合草丛。",
            "草地散布|從兩種顏色中取小點散布，色相和亮度有變化，適合草叢。",
            "Dispersión de hierba|Puntos de ambos colores con variación de tono y brillo, para hierba.",
            "Dispersion d'herbe|Petits points des deux couleurs, teinte et luminosité variées, pour l'herbe.",
            "Grasstreuung|Kleine Punkte aus beiden Farben mit Farbton- und Helligkeitsvariation für Gras.",
            "Dispersão de grama|Pontinhos das duas cores com variação de matiz e brilho, para grama.",
            "Разброс травы|Мелкие точки обоих цветов с разным оттенком и яркостью — для травы.",
            "Çimen Saçma|İki renkten ton ve parlaklığı değişen küçük noktalar; çimen ve yapraklık için.",
            "Tabur Rumput|Titik kecil dari dua warna dengan variasi rona dan kecerahan untuk rumput.",
            "Rải cỏ|Chấm nhỏ từ hai màu, đổi sắc độ và độ sáng, cho cỏ và bụi cây.",
            "โปรยหญ้า|จุดเล็กจากสองสีที่สีและความสว่างต่างกัน สำหรับหญ้าและพุ่มไม้"),
            ["nature", "grass", "scatter"],
            new() { Shape = BrushShape.Circle, Size = 2, Spacing = 3, PositionJitter = 3, SizeJitter = 50, HueJitter = 12, BrightnessJitter = 15, ColorSource = BrushColorSource.Random }),
        new("leaf-scatter", "Leaf Scatter", "Small diamonds scattered from both colors with strong hue variation, for leaves and petals.", T(
            "잎 흩뿌리기|두 색에서 고른 작은 마름모를 색조를 크게 바꿔 흩뿌립니다 — 잎·꽃잎에.",
            "葉散布|2 色から選んだ小さなひし形を色相を大きく変えて散らします。葉や花びらに。",
            "树叶散布|从两种颜色中取小菱形散布，色相变化大，适合树叶和花瓣。",
            "樹葉散布|從兩種顏色中取小菱形散布，色相變化大，適合樹葉和花瓣。",
            "Dispersión de hojas|Rombos de ambos colores con mucha variación de tono, para hojas y pétalos.",
            "Dispersion de feuilles|Petits losanges des deux couleurs, teinte très variée, pour feuilles et pétales.",
            "Blattstreuung|Kleine Rauten aus beiden Farben mit starker Farbtonvariation für Blätter.",
            "Dispersão de folhas|Losangos das duas cores com muita variação de matiz, para folhas e pétalas.",
            "Разброс листьев|Ромбики обоих цветов с сильным разбросом оттенка — для листьев.",
            "Yaprak Saçma|İki renkten tonu çok değişen küçük eşkenar dörtgenler; yaprak ve taç yaprak için.",
            "Tabur Daun|Belah ketupat kecil dari dua warna dengan variasi rona besar untuk daun.",
            "Rải lá|Hình thoi nhỏ từ hai màu, sắc độ thay đổi nhiều, cho lá và cánh hoa.",
            "โปรยใบไม้|ข้าวหลามตัดเล็กจากสองสีที่สีต่างกันมาก สำหรับใบไม้และกลีบดอก"),
            ["nature", "leaves", "scatter"],
            new() { Shape = BrushShape.Diamond, Size = 3, Spacing = 5, PositionJitter = 4, SizeJitter = 40, HueJitter = 25, BrightnessJitter = 10, ColorSource = BrushColorSource.Random }),
        new("snow-dots", "Snow Dots", "Sparse soft dots of different sizes drifting around the stroke, for snow and dust.", T(
            "눈 점|크기가 다른 옅은 점이 획 둘레에 드문드문 — 눈·먼지에.",
            "雪の点|大きさの違う淡い点がストロークの周りにまばらに。雪やほこりに。",
            "雪点|大小不一的淡点稀疏散在笔画周围，适合雪和灰尘。",
            "雪點|大小不一的淡點稀疏散在筆畫周圍，適合雪和灰塵。",
            "Puntos de nieve|Puntos suaves y dispersos de varios tamaños, para nieve y polvo.",
            "Points de neige|Points doux épars de tailles variées autour du trait, pour neige et poussière.",
            "Schneepunkte|Lockere weiche Punkte verschiedener Größe für Schnee und Staub.",
            "Pontos de neve|Pontos suaves e esparsos de vários tamanhos, para neve e poeira.",
            "Снежные точки|Редкие мягкие точки разного размера — для снега и пыли.",
            "Kar Noktaları|Çizgi çevresinde seyrek, farklı boyutlarda yumuşak noktalar; kar ve toz.",
            "Titik Salju|Titik lembut jarang berbagai ukuran di sekitar goresan, untuk salju dan debu.",
            "Chấm tuyết|Chấm mềm thưa nhiều cỡ quanh nét, cho tuyết và bụi.",
            "จุดหิมะ|จุดนุ่มกระจายห่างหลายขนาดรอบเส้น สำหรับหิมะและฝุ่น"),
            ["weather", "snow", "scatter"],
            new() { Shape = BrushShape.Circle, Size = 4, Spacing = 4, PositionJitter = 5, SizeJitter = 60, Opacity = 90, Softness = 25 }),
        new("sparkles", "Sparkles", "Bright diamond twinkles spaced along the stroke with random size and brightness.", T(
            "반짝이|크기·밝기가 제각각인 마름모 반짝임을 획을 따라 띄엄띄엄.",
            "きらめき|大きさ・明るさがばらばらのひし形のきらめきをストロークに沿って点々と。",
            "闪光|沿笔画间隔点缀大小、亮度各异的菱形闪光。",
            "閃光|沿筆畫間隔點綴大小、亮度各異的菱形閃光。",
            "Destellos|Destellos en rombo espaciados a lo largo del trazo, con tamaño y brillo aleatorios.",
            "Étincelles|Scintillements en losange espacés le long du trait, taille et éclat aléatoires.",
            "Funkeln|Rautenförmiges Funkeln entlang des Strichs mit zufälliger Größe und Helligkeit.",
            "Brilhos|Brilhos em losango espaçados ao longo do traço, com tamanho e brilho aleatórios.",
            "Искорки|Ромбовидные искорки вдоль штриха со случайным размером и яркостью.",
            "Pırıltılar|Çizgi boyunca aralıklı, boyut ve parlaklığı rastgele eşkenar dörtgen pırıltılar.",
            "Kilauan|Kilau belah ketupat berjarak di sepanjang goresan, ukuran dan terang acak.",
            "Lấp lánh|Đốm sáng hình thoi cách quãng dọc nét, cỡ và độ sáng ngẫu nhiên.",
            "ประกายแสง|ประกายรูปข้าวหลามตัดเว้นระยะตามเส้น ขนาดและความสว่างสุ่ม"),
            ["sparkle", "magic", "scatter"],
            new() { Shape = BrushShape.Diamond, Size = 5, Spacing = 8, PositionJitter = 5, SizeJitter = 60, BrightnessJitter = 20 }),
        new("confetti", "Confetti", "Tiny squares in every hue scattered around the stroke.", T(
            "색종이|온갖 색조의 작은 네모를 획 둘레에 흩뿌립니다.",
            "紙吹雪|あらゆる色相の小さな四角をストロークの周りに散らします。",
            "彩纸屑|在笔画周围撒满各种色相的小方块。",
            "彩紙屑|在筆畫周圍撒滿各種色相的小方塊。",
            "Confeti|Cuadraditos de todos los tonos esparcidos alrededor del trazo.",
            "Confettis|Petits carrés de toutes les teintes dispersés autour du trait.",
            "Konfetti|Winzige Quadrate in allen Farbtönen rund um den Strich.",
            "Confete|Quadradinhos de todas as cores espalhados ao redor do traço.",
            "Конфетти|Крошечные квадраты всех оттенков вокруг штриха.",
            "Konfeti|Çizgi çevresine saçılan her tonda küçük kareler.",
            "Konfeti|Kotak mungil beragam rona ditaburkan di sekitar goresan.",
            "Hoa giấy|Ô vuông nhỏ đủ sắc màu rải quanh nét.",
            "กระดาษสี|สี่เหลี่ยมจิ๋วหลากสีโปรยรอบเส้น"),
            ["party", "color", "scatter"],
            new() { Shape = BrushShape.Square, Size = 2, Spacing = 4, PositionJitter = 6, HueJitter = 180, SaturationJitter = 20 }),
        new("color-fade-line", "Color Fade Line", "Solid 3 px line that shifts from your primary to your secondary color and back every 24 px.", T(
            "색 바뀌는 선|3px 선이 24px마다 기본색에서 보조색으로 갔다가 돌아옵니다.",
            "色が変わる線|3px の線が 24px ごとに基本色から補助色へ移り、また戻ります。",
            "渐变色线|3px 实线每 24px 在主色和副色之间往返变化。",
            "漸變色線|3px 實線每 24px 在主色和副色之間往返變化。",
            "Línea degradada|Línea de 3 px que pasa del color principal al secundario y vuelve cada 24 px.",
            "Ligne dégradée|Ligne de 3 px qui passe de la couleur principale à la secondaire tous les 24 px.",
            "Farbverlaufslinie|3-px-Linie, die alle 24 px zwischen Primär- und Sekundärfarbe wechselt.",
            "Linha degradê|Linha de 3 px que vai da cor primária à secundária e volta a cada 24 px.",
            "Градиентная линия|Линия 3 px, переходящая между основным и дополнительным цветом каждые 24 px.",
            "Renk Geçişli Çizgi|Her 24 px'de ana renkten ikincil renge gidip dönen 3 px çizgi.",
            "Garis Gradasi|Garis 3 px yang berganti dari warna utama ke sekunder dan kembali tiap 24 px.",
            "Đường chuyển màu|Đường 3 px đổi từ màu chính sang màu phụ rồi quay lại mỗi 24 px.",
            "เส้นไล่สี|เส้น 3px ที่ไล่จากสีหลักไปสีรองแล้วกลับทุก 24px"),
            ["color", "line", "gradient"],
            new() { Shape = BrushShape.Circle, Size = 3, ColorSource = BrushColorSource.AlongStroke, ColorPeriod = 24 }),
        new("grainy", "Grainy Brush", "Square 3 px brush whose every dab is a little lighter or darker, for subtle grain.", T(
            "거친 붓|도장마다 조금씩 밝거나 어두워지는 3px 사각 붓 — 은은한 거친 느낌.",
            "ざらつきブラシ|スタンプごとに少し明るく・暗くなる 3px の四角ブラシ。ほのかなざらつきに。",
            "颗粒画笔|每个笔印亮度略有变化的 3px 方形画笔，带来细微颗粒感。",
            "顆粒筆刷|每個筆印亮度略有變化的 3px 方形筆刷，帶來細微顆粒感。",
            "Pincel granulado|Pincel cuadrado de 3 px con cada toque algo más claro u oscuro.",
            "Pinceau granuleux|Pinceau carré de 3 px dont chaque touche est un peu plus claire ou sombre.",
            "Körniger Pinsel|Eckiger 3-px-Pinsel, jeder Abdruck etwas heller oder dunkler.",
            "Pincel granulado|Pincel quadrado de 3 px com cada toque um pouco mais claro ou escuro.",
            "Зернистая кисть|Квадратная кисть 3 px, каждый отпечаток чуть светлее или темнее.",
            "Grenli Fırça|Her damgası biraz açık ya da koyu olan 3 px kare fırça.",
            "Kuas Berbutir|Kuas kotak 3 px yang tiap capnya sedikit lebih terang atau gelap.",
            "Cọ hạt|Cọ vuông 3 px, mỗi dấu sáng hoặc tối hơn một chút.",
            "แปรงเม็ดหยาบ|แปรงสี่เหลี่ยม 3px ที่แต่ละรอยสว่างหรือเข้มขึ้นเล็กน้อย"),
            ["texture", "grain"],
            new() { Shape = BrushShape.Square, Size = 3, BrightnessJitter = 12 }),
        new("sponge", "Sponge", "Porous 8 px dabs spaced apart with a 35% noise texture, like a dabbing sponge.", T(
            "스펀지|35% 무작위 무늬의 구멍 숭숭한 8px 도장을 띄엄띄엄 — 스펀지로 두드리듯.",
            "スポンジ|35% ランダム模様の穴だらけな 8px スタンプを間隔をあけて。スポンジで叩くように。",
            "海绵|带 35% 随机纹理的多孔 8px 笔印间隔落下，像用海绵拍打。",
            "海綿|帶 35% 隨機紋理的多孔 8px 筆印間隔落下，像用海綿拍打。",
            "Esponja|Toques porosos de 8 px separados con textura de ruido del 35 %, como una esponja.",
            "Éponge|Touches poreuses de 8 px espacées, texture de bruit 35 %, comme une éponge.",
            "Schwamm|Poröse 8-px-Tupfer mit Abstand und 35-%-Rauschtextur wie ein Schwamm.",
            "Esponja|Toques porosos de 8 px espaçados com textura de ruído de 35%, como esponja.",
            "Губка|Пористые отпечатки 8 px с промежутками и шумом 35 %, как губкой.",
            "Sünger|Aralıklı, %35 gürültü dokulu gözenekli 8 px damgalar; sünger gibi.",
            "Spons|Cap berpori 8 px berjarak dengan tekstur derau 35%, seperti spons.",
            "Bọt biển|Dấu 8 px lỗ chỗ cách quãng với vân nhiễu 35%, như chấm bọt biển.",
            "ฟองน้ำ|รอยพรุน 8px เว้นระยะ ลายสุ่ม 35% เหมือนแต้มด้วยฟองน้ำ"),
            ["texture", "foliage", "rough"],
            new() { Shape = BrushShape.Circle, Size = 8, Spacing = 3, Texture = BrushTexture.Noise, Density = 35, Opacity = 85, PositionJitter = 1, BrightnessJitter = 10 }),
        new("calligraphy", "Calligraphy", "Diamond nib with long tapers that thins out when you move fast.", T(
            "캘리그래피|길게 가늘어지는 마름모 펜촉 — 빨리 그으면 가늘어집니다.",
            "カリグラフィー|長い入り抜きのひし形ペン先。速く引くと細くなります。",
            "书法笔|带长渐细的菱形笔尖，快速画时变细。",
            "書法筆|帶長漸細的菱形筆尖，快速畫時變細。",
            "Caligrafía|Plumilla en rombo con afilado largo que adelgaza al moverse rápido.",
            "Calligraphie|Bec losange à longues pointes, plus fin quand on va vite.",
            "Kalligrafie|Rautenförmige Feder mit langen Spitzen, schnell gezogen dünner.",
            "Caligrafia|Pena em losango com pontas longas que afina ao mover rápido.",
            "Каллиграфия|Ромбовидное перо с длинным сужением, тоньше на скорости.",
            "Kaligrafi|Uzun incelen eşkenar dörtgen uç; hızlı çizince incelir.",
            "Kaligrafi|Mata pena belah ketupat dengan runcing panjang, menipis bila cepat.",
            "Thư pháp|Ngòi hình thoi thon dài, vẽ nhanh thì mảnh hơn.",
            "คัลลิกราฟี|ปลายปากกาข้าวหลามตัดเรียวยาว ลากเร็วแล้วบางลง"),
            ["pen", "lettering", "speed"],
            new() { Shape = BrushShape.Diamond, Size = 5, StartTaper = 8, EndTaper = 12, TaperMinSize = 20, SpeedSize = -50 }),
        new("speed-brush", "Speed Brush", "2 px line that grows up to 4 px the faster you move — no pen needed.", T(
            "속도 붓|빨리 그을수록 굵어지는 2px 선 — 펜 없이 마우스로도.",
            "スピードブラシ|速く引くほど太くなる 2px の線。ペンなしでもマウスで。",
            "速度画笔|画得越快越粗的 2px 线条，用鼠标也可以。",
            "速度筆刷|畫得越快越粗的 2px 線條，用滑鼠也可以。",
            "Pincel de velocidad|Línea de 2 px que engrosa cuanto más rápido vas, sin tableta.",
            "Pinceau vitesse|Ligne de 2 px qui s'épaissit avec la vitesse, sans stylet.",
            "Tempo-Pinsel|2-px-Linie, die mit der Geschwindigkeit dicker wird – auch mit der Maus.",
            "Pincel de velocidade|Linha de 2 px que engrossa quanto mais rápido, sem caneta.",
            "Скоростная кисть|Линия 2 px, толще при быстром движении — можно мышью.",
            "Hız Fırçası|Hızlandıkça kalınlaşan 2 px çizgi; kalem gerekmez.",
            "Kuas Kecepatan|Garis 2 px yang menebal makin cepat Anda bergerak, tanpa pena.",
            "Cọ tốc độ|Đường 2 px càng vẽ nhanh càng dày, không cần bút.",
            "แปรงความเร็ว|เส้น 2px ที่หนาขึ้นเมื่อลากเร็ว ใช้เมาส์ได้"),
            ["pen", "speed", "mouse"],
            new() { Shape = BrushShape.Circle, Size = 2, SpeedSize = 100 }),
        new("fuzzy-fur", "Fuzzy Fur", "Small 1–2 px dots jittered around the stroke with brightness variation, for fur and hair.", T(
            "보송한 털|1~2px 점이 획 둘레로 흔들리며 밝기가 달라집니다 — 털·머리카락에.",
            "ふわふわ毛|1〜2px の点がストロークの周りで揺れ、明るさが変わります。毛並みや髪に。",
            "毛绒|1~2px 小点在笔画周围抖动并变化亮度，适合毛发。",
            "毛絨|1~2px 小點在筆畫周圍抖動並變化亮度，適合毛髮。",
            "Pelaje|Puntos de 1–2 px que tiemblan alrededor del trazo con brillo variable, para pelo.",
            "Fourrure|Points de 1 à 2 px agités autour du trait, luminosité variée, pour poils et cheveux.",
            "Flauschiges Fell|1–2-px-Punkte zittern um den Strich, Helligkeit variiert – für Fell und Haar.",
            "Pelagem|Pontos de 1–2 px que tremem ao redor do traço com brilho variado, para pelos.",
            "Пушистый мех|Точки 1–2 px дрожат вокруг штриха с разной яркостью — для меха и волос.",
            "Kabarık Tüy|Çizgi çevresinde titreyen, parlaklığı değişen 1–2 px noktalar; tüy ve saç için.",
            "Bulu Halus|Titik 1–2 px bergetar di sekitar goresan dengan kecerahan beragam, untuk bulu.",
            "Lông xù|Chấm 1–2 px rung quanh nét, độ sáng thay đổi, cho lông và tóc.",
            "ขนฟู|จุด 1–2px สั่นรอบเส้นและความสว่างต่างกัน สำหรับขนและผม"),
            ["fur", "hair", "texture"],
            new() { Shape = BrushShape.Square, Size = 2, Spacing = 1, PositionJitter = 2, SizeJitter = 50, BrightnessJitter = 14 }),
    ];

    /// <summary><paramref name="directory"/>에 브러시마다 패키지와 올리기 목록(<c>index.json</c>)을 쓰고 다시 읽어 본다. 문제가 있으면 문제마다 한 줄을 남기고 1.</summary>
    public static int Write(string directory)
    {
        Directory.CreateDirectory(directory);
        int problems = 0;
        var listed = new JsonArray();
        foreach (var item in Items)
        {
            string packageId = Prefix + item.Id;
            if (Items.Count(i => i.Id == item.Id) > 1 || Items.Count(i => i.Name == item.Name) > 1)
            {
                Console.Error.WriteLine($"{packageId}: id or name already used");
                problems++;
                continue;
            }
            if (item.Translations.Length != Languages.Length)
            {
                Console.Error.WriteLine($"{packageId}: {item.Translations.Length} translations, expected {Languages.Length}");
                problems++;
                continue;
            }
            var brush = (item.Brush with { Id = "", Name = item.Name }).Normalized();
            var translations = new Dictionary<string, AssetTranslation>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Languages.Length; i++) translations[Languages[i]] = new AssetTranslation(item.Translations[i].Name, item.Translations[i].Summary);
            var builder = new AssetPackageBuilder(new AssetManifest
            {
                Id = packageId, Version = Version, Name = item.Name, Description = item.Description, Translations = translations,
                Author = OfficialEffectPackages.Author, License = OfficialEffectPackages.License, MinAppVersion = AssetKinds.BrushMinAppVersion,
            });
            var asset = new BrushAsset("", brush);
            builder.Add(AssetKinds.Brush, asset, AssetPreview.Package(asset), segment: item.Id);
            builder.AddDocument("LICENSE.txt", OfficialEffectPackages.LicenseText);
            builder.AddDocument("README.md", $"# {item.Name}\n\n{item.Description} Official Chickxel brush for the Brush tool.\n");
            string packageFile = $"{packageId}-{Version}{AssetPackage.Extension}";
            string packagePath = Path.Combine(directory, packageFile);
            using (var output = File.Create(packagePath)) builder.Write(output);
            if (Check(packageId, item, brush, packagePath) is { } problem)
            {
                Console.Error.WriteLine($"{packageId}: {problem}");
                problems++;
                continue;
            }
            listed.Add(new JsonObject
            {
                ["id"] = packageId, ["version"] = Version, ["name"] = item.Name, ["summary"] = item.Description,
                ["tags"] = new JsonArray([.. item.Tags.Append("brush").Append("official").Take(8).Select(tag => (JsonNode)JsonValue.Create(tag)!)]),
                ["kinds"] = new JsonObject { [AssetKinds.Brush] = 1 },
                ["package"] = new JsonObject { ["url"] = packageFile },
            });
            Console.WriteLine($"wrote: {packageFile}");
        }
        var index = new JsonObject
        {
            ["schemaVersion"] = 1, ["page"] = 1, ["pageCount"] = 1, ["totalCount"] = listed.Count, ["next"] = null, ["packages"] = listed,
        };
        File.WriteAllText(Path.Combine(directory, "index.json"), index.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{Items.Count - problems} of {Items.Count} brush(es) written to {directory} (index.json lists them for upload).");
        return problems == 0 ? 0 : 1;
    }

    // 쓴 파일을 앱처럼 읽어 같은 브러시인지(다르면 까닭)
    private static string? Check(string packageId, Item item, BrushPreset brush, string packagePath)
    {
        AssetPackage read;
        try { read = AssetPackageValidator.Read(packagePath); }
        catch (AssetPackageException ex) { return "package rejected: " + string.Join("; ", ex.Issues.Select(issue => issue.Message)); }
        if (read.Manifest.Id != packageId || read.Manifest.Version != Version || read.Manifest.Translations.Count != Languages.Length) return "unexpected manifest";
        if (read.Items is not [{ Data: BrushAsset asset }]) return "unexpected assets";
        if (asset.Preset with { Id = brush.Id } != brush) return "package brush differs";
        if (item.Description.Length > 200 || item.Translations.Any(t => t.Summary.Length > 200)) return "summary longer than 200 characters";
        return null;
    }
}
