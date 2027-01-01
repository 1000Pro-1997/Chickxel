// 레트로 팔레트: 모든 불투명 픽셀을 고전 게임기·컴퓨터 팔레트의 가장 가까운 색으로 바꾼다(OKLab·가중 RGB·밝기 맞춤, 순서 디더).
const PICO8 = [0x000000, 0x1d2b53, 0x7e2553, 0x008751, 0xab5236, 0x5f574f, 0xc2c3c7, 0xfff1e8,
  0xff004d, 0xffa300, 0xffec27, 0x00e436, 0x29adff, 0x83769c, 0xff77a8, 0xffccaa];
const NES = [0x000000, 0xfcfcfc, 0xbcbcbc, 0x7c7c7c, 0xa4e4fc, 0x3cbcfc, 0x0078f8, 0x0000fc,
  0xb8b8f8, 0x6888fc, 0x0058f8, 0x0000bc, 0xd8b8f8, 0x9878f8, 0x6844fc, 0x4428bc,
  0xf8b8f8, 0xf878f8, 0xd800cc, 0x940084, 0xf8a4c0, 0xf85898, 0xe40058, 0xa80020,
  0xf0d0b0, 0xf87858, 0xf83800, 0xa81000, 0xfce0a8, 0xfca044, 0xe45c10, 0x881400,
  0xf8d878, 0xf8b800, 0xac7c00, 0x503000, 0xd8f878, 0xb8f818, 0x00b800, 0x007800,
  0xb8f8b8, 0x58d854, 0x00a800, 0x006800, 0xb8f8d8, 0x58f898, 0x00a844, 0x005800,
  0x00fcfc, 0x00e8d8, 0x008888, 0x004058, 0xf8d8f8, 0x787878];
const GAMEBOY = [0x0f380f, 0x306230, 0x8bac0f, 0x9bbc0f];
const POCKET = [0x1f1f1f, 0x4d533c, 0x8b956d, 0xc4cfa1];
const CGA4 = [0x000000, 0x55ffff, 0xff55ff, 0xffffff];
const CGA16 = [0x000000, 0x0000aa, 0x00aa00, 0x00aaaa, 0xaa0000, 0xaa00aa, 0xaa5500, 0xaaaaaa,
  0x555555, 0x5555ff, 0x55ff55, 0x55ffff, 0xff5555, 0xff55ff, 0xffff55, 0xffffff];
const C64 = [0x000000, 0xffffff, 0x68372b, 0x70a4b2, 0x6f3d86, 0x588d43, 0x352879, 0xb8c76f,
  0x6f4f25, 0x433900, 0x9a6759, 0x444444, 0x6c6c6c, 0x9ad284, 0x6c5eb5, 0x959595];
const ZX = [0x000000, 0x0000d7, 0xd70000, 0xd700d7, 0x00d700, 0x00d7d7, 0xd7d700, 0xd7d7d7,
  0x0000ff, 0xff0000, 0xff00ff, 0x00ff00, 0x00ffff, 0xffff00, 0xffffff];
const SWEETIE16 = [0x1a1c2c, 0x5d275d, 0xb13e53, 0xef7d57, 0xffcd75, 0xa7f070, 0x38b764, 0x257179,
  0x29366f, 0x3b5dc9, 0x41a6f6, 0x73eff7, 0xf4f4f4, 0x94b0c2, 0x566c86, 0x333c57];

effect({
  name: "레트로 팔레트",
  language: "ko",
  description: "그림의 모든 색을 PICO-8·NES·게임보이·CGA·C64·ZX 스펙트럼 같은 고전 팔레트의 가장 가까운 색으로 바꿉니다. 순서 디더로 중간색을 표현합니다.",
  tags: ["palette", "retro", "gameboy", "pico-8", "dither", "color-reduction"],
  translations: {
    en: {
      name: "Retro palette",
      description: "Maps every color to the nearest color of a classic palette: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum and more. Ordered dither fakes in-between shades.",
      labels: {
        palette: "Palette", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 greens)",
        "palette.pocket": "Game Boy Pocket (4 greys)", "palette.cga4": "CGA 4 colors (cyan/magenta)", "palette.cga16": "CGA 16 colors",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Custom",
        match: "Color matching", "match.auto": "Auto (brightness for 4-shade palettes)", "match.oklab": "Perceptual (OKLab)", "match.rgb": "Weighted RGB", "match.luma": "Brightness (stretched to the palette)",
        colors: "Custom palette colors",
        dither: "Dither", "dither.none": "None", "dither.bayer2": "2x2 ordered", "dither.bayer4": "4x4 ordered",
        strength: "Dither strength (%)", brightness: "Brightness", contrast: "Contrast", mix: "Mix with original (%)",
        "group:팔레트": "Palette", "group:디더": "Dither", "group:보정": "Adjust", "group:색": "Colors",
      },
    },
    ja: {
      name: "レトロパレット", description: "すべての色をPICO-8・NES・ゲームボーイ・CGA・C64・ZXスペクトラムなどの定番パレットの最も近い色に置き換えます。組織的ディザで中間色を表します。",
      labels: {
        palette: "パレット", "palette.pico8": "PICO-8（16色）", "palette.nes": "NES（54色）", "palette.gameboy": "ゲームボーイ（緑4色）",
        "palette.pocket": "ゲームボーイポケット（灰4色）", "palette.cga4": "CGA 4色（シアン/マゼンタ）", "palette.cga16": "CGA 16色",
        "palette.c64": "コモドール64（16色）", "palette.zx": "ZXスペクトラム（15色）", "palette.sweetie16": "Sweetie 16", "palette.custom": "カスタム",
        match: "色の合わせ方", "match.auto": "自動（4階調パレットは明るさ）", "match.oklab": "知覚（OKLab）", "match.rgb": "重み付きRGB", "match.luma": "明るさのみ",
        colors: "カスタムパレットの色",
        dither: "ディザ", "dither.none": "なし", "dither.bayer2": "2x2 組織的", "dither.bayer4": "4x4 組織的",
        strength: "ディザの強さ（%）", brightness: "明るさ", contrast: "コントラスト", mix: "元の色と混ぜる（%）",
        "group:팔레트": "パレット", "group:디더": "ディザ", "group:보정": "補正", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "复古调色板", description: "把所有颜色换成经典调色板中最接近的颜色：PICO-8、NES、Game Boy、CGA、C64、ZX Spectrum 等。用有序抖动表现中间色。",
      labels: {
        palette: "调色板", "palette.pico8": "PICO-8（16 色）", "palette.nes": "NES（54 色）", "palette.gameboy": "Game Boy（4 种绿）",
        "palette.pocket": "Game Boy Pocket（4 种灰）", "palette.cga4": "CGA 4 色（青/品红）", "palette.cga16": "CGA 16 色",
        "palette.c64": "Commodore 64（16 色）", "palette.zx": "ZX Spectrum（15 色）", "palette.sweetie16": "Sweetie 16", "palette.custom": "自定义",
        match: "颜色匹配", "match.auto": "自动（4 阶调色板按亮度）", "match.oklab": "感知（OKLab）", "match.rgb": "加权 RGB", "match.luma": "仅亮度",
        colors: "自定义调色板颜色",
        dither: "抖动", "dither.none": "无", "dither.bayer2": "2x2 有序", "dither.bayer4": "4x4 有序",
        strength: "抖动强度（%）", brightness: "亮度", contrast: "对比度", mix: "与原色混合（%）",
        "group:팔레트": "调色板", "group:디더": "抖动", "group:보정": "校正", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "復古調色盤", description: "把所有顏色換成經典調色盤中最接近的顏色：PICO-8、NES、Game Boy、CGA、C64、ZX Spectrum 等。以有序抖色表現中間色。",
      labels: {
        palette: "調色盤", "palette.pico8": "PICO-8（16 色）", "palette.nes": "NES（54 色）", "palette.gameboy": "Game Boy（4 種綠）",
        "palette.pocket": "Game Boy Pocket（4 種灰）", "palette.cga4": "CGA 4 色（青/洋紅）", "palette.cga16": "CGA 16 色",
        "palette.c64": "Commodore 64（16 色）", "palette.zx": "ZX Spectrum（15 色）", "palette.sweetie16": "Sweetie 16", "palette.custom": "自訂",
        match: "顏色比對", "match.auto": "自動（4 階調色盤依亮度）", "match.oklab": "感知（OKLab）", "match.rgb": "加權 RGB", "match.luma": "僅亮度",
        colors: "自訂調色盤顏色",
        dither: "抖色", "dither.none": "無", "dither.bayer2": "2x2 有序", "dither.bayer4": "4x4 有序",
        strength: "抖色強度（%）", brightness: "亮度", contrast: "對比", mix: "與原色混合（%）",
        "group:팔레트": "調色盤", "group:디더": "抖色", "group:보정": "校正", "group:색": "顏色",
      },
    },
    es: {
      name: "Paleta retro", description: "Cambia cada color por el más cercano de una paleta clásica: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum y más. El tramado ordenado simula tonos intermedios.",
      labels: {
        palette: "Paleta", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 verdes)",
        "palette.pocket": "Game Boy Pocket (4 grises)", "palette.cga4": "CGA 4 colores (cian/magenta)", "palette.cga16": "CGA 16 colores",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Personalizada",
        match: "Ajuste de color", "match.auto": "Automático (brillo en paletas de 4 tonos)", "match.oklab": "Perceptual (OKLab)", "match.rgb": "RGB ponderado", "match.luma": "Solo brillo",
        colors: "Colores de la paleta personalizada",
        dither: "Tramado", "dither.none": "Ninguno", "dither.bayer2": "Ordenado 2x2", "dither.bayer4": "Ordenado 4x4",
        strength: "Intensidad del tramado (%)", brightness: "Brillo", contrast: "Contraste", mix: "Mezcla con el original (%)",
        "group:팔레트": "Paleta", "group:디더": "Tramado", "group:보정": "Ajustes", "group:색": "Colores",
      },
    },
    fr: {
      name: "Palette rétro", description: "Remplace chaque couleur par la plus proche d'une palette classique : PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum et d'autres. Le tramage ordonné simule les teintes intermédiaires.",
      labels: {
        palette: "Palette", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 verts)",
        "palette.pocket": "Game Boy Pocket (4 gris)", "palette.cga4": "CGA 4 couleurs (cyan/magenta)", "palette.cga16": "CGA 16 couleurs",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Personnalisée",
        match: "Correspondance", "match.auto": "Auto (luminosité pour les palettes à 4 tons)", "match.oklab": "Perceptuelle (OKLab)", "match.rgb": "RVB pondéré", "match.luma": "Luminosité seule",
        colors: "Couleurs de la palette personnalisée",
        dither: "Tramage", "dither.none": "Aucun", "dither.bayer2": "Ordonné 2x2", "dither.bayer4": "Ordonné 4x4",
        strength: "Force du tramage (%)", brightness: "Luminosité", contrast: "Contraste", mix: "Mélange avec l'original (%)",
        "group:팔레트": "Palette", "group:디더": "Tramage", "group:보정": "Réglages", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Retro-Palette", description: "Ersetzt jede Farbe durch die nächste einer klassischen Palette: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum und mehr. Geordnetes Dithering deutet Zwischentöne an.",
      labels: {
        palette: "Palette", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 Grüntöne)",
        "palette.pocket": "Game Boy Pocket (4 Grautöne)", "palette.cga4": "CGA 4 Farben (Cyan/Magenta)", "palette.cga16": "CGA 16 Farben",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Eigene",
        match: "Farbabgleich", "match.auto": "Automatisch (Helligkeit bei 4-Stufen-Paletten)", "match.oklab": "Wahrnehmung (OKLab)", "match.rgb": "Gewichtetes RGB", "match.luma": "Nur Helligkeit",
        colors: "Farben der eigenen Palette",
        dither: "Dithering", "dither.none": "Keins", "dither.bayer2": "Geordnet 2x2", "dither.bayer4": "Geordnet 4x4",
        strength: "Dither-Stärke (%)", brightness: "Helligkeit", contrast: "Kontrast", mix: "Mit Original mischen (%)",
        "group:팔레트": "Palette", "group:디더": "Dithering", "group:보정": "Anpassen", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Paleta retrô", description: "Troca cada cor pela mais próxima de uma paleta clássica: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum e outras. O pontilhado ordenado simula tons intermediários.",
      labels: {
        palette: "Paleta", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 verdes)",
        "palette.pocket": "Game Boy Pocket (4 cinzas)", "palette.cga4": "CGA 4 cores (ciano/magenta)", "palette.cga16": "CGA 16 cores",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Personalizada",
        match: "Correspondência de cor", "match.auto": "Automático (brilho nas paletas de 4 tons)", "match.oklab": "Perceptual (OKLab)", "match.rgb": "RGB ponderado", "match.luma": "Só brilho",
        colors: "Cores da paleta personalizada",
        dither: "Pontilhado", "dither.none": "Nenhum", "dither.bayer2": "Ordenado 2x2", "dither.bayer4": "Ordenado 4x4",
        strength: "Força do pontilhado (%)", brightness: "Brilho", contrast: "Contraste", mix: "Mistura com o original (%)",
        "group:팔레트": "Paleta", "group:디더": "Pontilhado", "group:보정": "Ajustes", "group:색": "Cores",
      },
    },
    ru: {
      name: "Ретро-палитра", description: "Заменяет каждый цвет ближайшим из классической палитры: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum и других. Упорядоченный дизеринг передаёт промежуточные оттенки.",
      labels: {
        palette: "Палитра", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 зелёных)",
        "palette.pocket": "Game Boy Pocket (4 серых)", "palette.cga4": "CGA 4 цвета (голубой/пурпурный)", "palette.cga16": "CGA 16 цветов",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Своя",
        match: "Подбор цвета", "match.auto": "Авто (яркость для 4-тоновых палитр)", "match.oklab": "По восприятию (OKLab)", "match.rgb": "Взвешенный RGB", "match.luma": "Только яркость",
        colors: "Цвета своей палитры",
        dither: "Дизеринг", "dither.none": "Нет", "dither.bayer2": "Упорядоченный 2x2", "dither.bayer4": "Упорядоченный 4x4",
        strength: "Сила дизеринга (%)", brightness: "Яркость", contrast: "Контраст", mix: "Смешать с оригиналом (%)",
        "group:팔레트": "Палитра", "group:디더": "Дизеринг", "group:보정": "Коррекция", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Retro palet", description: "Her rengi klasik bir paletin en yakın rengiyle değiştirir: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum ve dahası. Düzenli titreklik ara tonları taklit eder.",
      labels: {
        palette: "Palet", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 yeşil)",
        "palette.pocket": "Game Boy Pocket (4 gri)", "palette.cga4": "CGA 4 renk (camgöbeği/eflatun)", "palette.cga16": "CGA 16 renk",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Özel",
        match: "Renk eşleme", "match.auto": "Otomatik (4 tonlu paletlerde parlaklık)", "match.oklab": "Algısal (OKLab)", "match.rgb": "Ağırlıklı RGB", "match.luma": "Yalnızca parlaklık",
        colors: "Özel palet renkleri",
        dither: "Titreklik", "dither.none": "Yok", "dither.bayer2": "2x2 düzenli", "dither.bayer4": "4x4 düzenli",
        strength: "Titreklik gücü (%)", brightness: "Parlaklık", contrast: "Kontrast", mix: "Orijinalle karıştır (%)",
        "group:팔레트": "Palet", "group:디더": "Titreklik", "group:보정": "Ayar", "group:색": "Renkler",
      },
    },
    id: {
      name: "Palet retro", description: "Mengganti setiap warna dengan warna terdekat dari palet klasik: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum, dan lainnya. Dither berurutan meniru warna antara.",
      labels: {
        palette: "Palet", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 hijau)",
        "palette.pocket": "Game Boy Pocket (4 abu-abu)", "palette.cga4": "CGA 4 warna (sian/magenta)", "palette.cga16": "CGA 16 warna",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Kustom",
        match: "Pencocokan warna", "match.auto": "Otomatis (kecerahan untuk palet 4 tingkat)", "match.oklab": "Perseptual (OKLab)", "match.rgb": "RGB berbobot", "match.luma": "Hanya kecerahan",
        colors: "Warna palet kustom",
        dither: "Dither", "dither.none": "Tidak ada", "dither.bayer2": "Berurutan 2x2", "dither.bayer4": "Berurutan 4x4",
        strength: "Kekuatan dither (%)", brightness: "Kecerahan", contrast: "Kontras", mix: "Campur dengan asli (%)",
        "group:팔레트": "Palet", "group:디더": "Dither", "group:보정": "Penyesuaian", "group:색": "Warna",
      },
    },
    vi: {
      name: "Bảng màu cổ điển", description: "Đổi mọi màu sang màu gần nhất của một bảng màu kinh điển: PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum và hơn nữa. Dither có thứ tự tạo cảm giác màu trung gian.",
      labels: {
        palette: "Bảng màu", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (4 sắc xanh lá)",
        "palette.pocket": "Game Boy Pocket (4 sắc xám)", "palette.cga4": "CGA 4 màu (lục lam/hồng cánh sen)", "palette.cga16": "CGA 16 màu",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "Tùy chỉnh",
        match: "Cách khớp màu", "match.auto": "Tự động (theo độ sáng với bảng 4 sắc độ)", "match.oklab": "Theo cảm nhận (OKLab)", "match.rgb": "RGB có trọng số", "match.luma": "Chỉ độ sáng",
        colors: "Màu của bảng màu tùy chỉnh",
        dither: "Dither", "dither.none": "Không", "dither.bayer2": "Thứ tự 2x2", "dither.bayer4": "Thứ tự 4x4",
        strength: "Độ mạnh dither (%)", brightness: "Độ sáng", contrast: "Tương phản", mix: "Trộn với bản gốc (%)",
        "group:팔레트": "Bảng màu", "group:디더": "Dither", "group:보정": "Điều chỉnh", "group:색": "Màu",
      },
    },
    th: {
      name: "จานสีเรโทร", description: "เปลี่ยนทุกสีเป็นสีที่ใกล้ที่สุดในจานสีคลาสสิก เช่น PICO-8, NES, Game Boy, CGA, C64, ZX Spectrum และอื่น ๆ พร้อมดิเธอร์แบบเป็นระเบียบเพื่อแทนสีกลาง",
      labels: {
        palette: "จานสี", "palette.pico8": "PICO-8 (16)", "palette.nes": "NES (54)", "palette.gameboy": "Game Boy (เขียว 4 สี)",
        "palette.pocket": "Game Boy Pocket (เทา 4 สี)", "palette.cga4": "CGA 4 สี (ฟ้าอมเขียว/ม่วงแดง)", "palette.cga16": "CGA 16 สี",
        "palette.c64": "Commodore 64 (16)", "palette.zx": "ZX Spectrum (15)", "palette.sweetie16": "Sweetie 16", "palette.custom": "กำหนดเอง",
        match: "วิธีจับคู่สี", "match.auto": "อัตโนมัติ (ใช้ความสว่างกับจานสี 4 ระดับ)", "match.oklab": "ตามการรับรู้ (OKLab)", "match.rgb": "RGB ถ่วงน้ำหนัก", "match.luma": "ความสว่างอย่างเดียว",
        colors: "สีของจานสีกำหนดเอง",
        dither: "ดิเธอร์", "dither.none": "ไม่มี", "dither.bayer2": "แบบเป็นระเบียบ 2x2", "dither.bayer4": "แบบเป็นระเบียบ 4x4",
        strength: "ความแรงดิเธอร์ (%)", brightness: "ความสว่าง", contrast: "คอนทราสต์", mix: "ผสมกับต้นฉบับ (%)",
        "group:팔레트": "จานสี", "group:디더": "ดิเธอร์", "group:보정": "ปรับแต่ง", "group:색": "สี",
      },
    },
  },
  animated: false,
  previewChick: "palette",
  settings: [
    { key: "palette", label: "팔레트", type: "choice", default: "gameboy", group: "팔레트",
      choices: [
        { value: "pico8", label: "PICO-8 (16색)" }, { value: "nes", label: "NES (54색)" },
        { value: "gameboy", label: "게임보이 (초록 4색)" }, { value: "pocket", label: "게임보이 포켓 (회색 4색)" },
        { value: "cga4", label: "CGA 4색 (청록/자홍)" }, { value: "cga16", label: "CGA 16색" },
        { value: "c64", label: "코모도어 64 (16색)" }, { value: "zx", label: "ZX 스펙트럼 (15색)" },
        { value: "sweetie16", label: "Sweetie 16" }, { value: "custom", label: "직접 고르기" },
      ] },
    { key: "match", label: "색 맞춤", type: "choice", default: "auto", group: "팔레트",
      choices: [{ value: "auto", label: "자동 (4단계 팔레트는 밝기로)" }, { value: "oklab", label: "눈에 가깝게 (OKLab)" },
        { value: "rgb", label: "가중 RGB" }, { value: "luma", label: "밝기만 (팔레트 범위로 늘림)" }] },
    { key: "dither", label: "디더", type: "choice", default: "none", group: "디더",
      choices: [{ value: "none", label: "없음" }, { value: "bayer2", label: "2x2 순서 디더" }, { value: "bayer4", label: "4x4 순서 디더" }] },
    { key: "strength", label: "디더 세기(%)", type: "int", min: 0, max: 200, default: 100, group: "디더", when: { dither: ["bayer2", "bayer4"] } },
    { key: "brightness", label: "밝기", type: "int", min: -50, max: 50, default: 0, group: "보정" },
    { key: "contrast", label: "대비", type: "int", min: -50, max: 100, default: 0, group: "보정" },
    { key: "mix", label: "원래 색과 섞기(%)", type: "int", min: 0, max: 100, default: 100, group: "보정" },
    { key: "colors", label: "직접 고른 팔레트 색", type: "colorList", min: 2, max: 64, alpha: false, group: "색", when: { palette: "custom" },
      default: ["#1b1b2f", "#5a3a6e", "#c0567a", "#f0a860", "#f8f0d0"] },
  ],
  render(img, ctx, s) {
    const d = img.data, w = img.width, h = img.height;
    const pal = s.palette === "nes" ? 1 : s.palette === "gameboy" ? 2 : s.palette === "pocket" ? 3 : s.palette === "cga4" ? 4
      : s.palette === "cga16" ? 5 : s.palette === "c64" ? 6 : s.palette === "zx" ? 7 : s.palette === "sweetie16" ? 8
      : s.palette === "custom" ? 9 : 0;
    // 0 = OKLab, 1 = 가중 RGB, 2 = 밝기(그림의 밝기 범위를 팔레트 범위로 늘려 맞춤). 자동은 4색 명암 팔레트만 밝기로
    const mode = s.match === "rgb" ? 1 : s.match === "luma" ? 2
      : s.match === "auto" && (s.palette === "gameboy" || s.palette === "pocket") ? 2 : 0;
    const dith = s.dither === "bayer2" ? 1 : s.dither === "bayer4" ? 2 : 0;
    const str = s.strength / 100;
    const mix = s.mix / 100;
    if (mix <= 0) return;

    // 팔레트 색(0xRRGGBB)
    const rgb = new Int32Array(64);
    let m = 0;
    if (pal === 0) { for (let i = 0; i < PICO8.length; i++) rgb[m++] = PICO8[i]; }
    else if (pal === 1) { for (let i = 0; i < NES.length; i++) rgb[m++] = NES[i]; }
    else if (pal === 2) { for (let i = 0; i < GAMEBOY.length; i++) rgb[m++] = GAMEBOY[i]; }
    else if (pal === 3) { for (let i = 0; i < POCKET.length; i++) rgb[m++] = POCKET[i]; }
    else if (pal === 4) { for (let i = 0; i < CGA4.length; i++) rgb[m++] = CGA4[i]; }
    else if (pal === 5) { for (let i = 0; i < CGA16.length; i++) rgb[m++] = CGA16[i]; }
    else if (pal === 6) { for (let i = 0; i < C64.length; i++) rgb[m++] = C64[i]; }
    else if (pal === 7) { for (let i = 0; i < ZX.length; i++) rgb[m++] = ZX[i]; }
    else if (pal === 8) { for (let i = 0; i < SWEETIE16.length; i++) rgb[m++] = SWEETIE16[i]; }
    let grad = false;
    if (pal === 9) {
      m = Math.min(64, s.colors.length);
      for (let i = 0; i < m; i++) {
        if (ctx.hasGradient("colors", i)) grad = true;
        const c = ctx.colorAt("colors", i, 0, 0);
        rgb[i] = (c.r << 16) | (c.g << 8) | c.b;
      }
    }
    if (m === 0) return;

    // 팔레트의 비교용 좌표(OKLab 또는 RGB)를 한 번만 계산(그라데이션 색이면 픽셀마다 다시)
    const key = new Float64Array(m * 3);
    const build = () => {
      for (let k = 0; k < m; k++) {
        const r = (rgb[k] >> 16) & 255, g = (rgb[k] >> 8) & 255, b = rgb[k] & 255;
        if (mode === 1) { key[k * 3] = r; key[k * 3 + 1] = g; key[k * 3 + 2] = b; }
        else {
          const o = rgbToOklab(r, g, b);
          key[k * 3] = o.l; key[k * 3 + 1] = o.a; key[k * 3 + 2] = o.b;
        }
      }
    };
    build();
    if (mode === 2) grad = false; // 밝기 맞춤은 팔레트 범위를 한 번에 정하므로 그라데이션 색은 첫 색으로

    const con = 1 + s.contrast / 100, bri = s.brightness * 2.55;
    const adj = (v) => Math.max(0, Math.min(255, (v - 128) * con + 128 + bri));

    // 밝기 맞춤: 그림의 밝기 범위 → 팔레트의 밝기 범위
    let lo = 1, hi = 0, plo = 1, phi = 0;
    if (mode === 2) {
      for (let k = 0; k < m; k++) { plo = Math.min(plo, key[k * 3]); phi = Math.max(phi, key[k * 3]); }
      for (let i = 0; i < d.length; i += 4) {
        if (d[i + 3] === 0) continue;
        const l = rgbToOklab(adj(d[i]), adj(d[i + 1]), adj(d[i + 2])).l;
        lo = Math.min(lo, l); hi = Math.max(hi, l);
      }
    }
    const span = hi - lo > 0.001 ? (phi - plo) / (hi - lo) : 0;

    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = (y * w + x) * 4;
        if (d[i + 3] === 0) continue;
        if (grad && mode !== 2) {
          for (let k = 0; k < m; k++) {
            const c = ctx.colorAt("colors", k, x, y);
            rgb[k] = (c.r << 16) | (c.g << 8) | c.b;
          }
          build();
        }
        const r0 = d[i], g0 = d[i + 1], b0 = d[i + 2];
        const r = adj(r0), g = adj(g0), b = adj(b0);
        let p0 = r, p1 = g, p2 = b;
        if (mode !== 1) {
          const o = rgbToOklab(r, g, b);
          p0 = mode === 2 ? (span > 0 ? plo + (o.l - lo) * span : (plo + phi) * 0.5) : o.l;
          p1 = o.a; p2 = o.b;
        }
        // 가장 가까운 색과 두 번째로 가까운 색
        let best = 0, second = 0, d1 = 1e30, d2 = 1e30;
        for (let k = 0; k < m; k++) {
          const e0 = p0 - key[k * 3], e1 = p1 - key[k * 3 + 1], e2 = p2 - key[k * 3 + 2];
          let dist = 0;
          if (mode === 0) dist = e0 * e0 + e1 * e1 + e2 * e2;
          else if (mode === 2) dist = e0 * e0 + 0.01 * (e1 * e1 + e2 * e2);
          else {
            const rm = (p0 + key[k * 3]) * 0.5;
            dist = (2 + rm / 256) * e0 * e0 + 4 * e1 * e1 + (2 + (255 - rm) / 256) * e2 * e2;
          }
          if (dist < d1) { d2 = d1; second = best; d1 = dist; best = k; }
          else if (dist < d2) { d2 = dist; second = k; }
        }
        let pick = best;
        if (dith > 0 && m > 1 && str > 0) {
          const a = Math.sqrt(d1), c = Math.sqrt(d2);
          const ratio = a + c > 0 ? a / (a + c) : 0; // 0 = 딱 맞음, 0.5 = 두 색 한가운데
          const th = dith === 1 ? (ctx.bayer2(x, y) + 0.5) / 4 : (ctx.bayer4(x, y) + 0.5) / 16;
          if (ratio * str > th) pick = second;
        }
        const c = rgb[pick];
        const nr = (c >> 16) & 255, ng = (c >> 8) & 255, nb = c & 255;
        d[i] = Math.round(r0 + (nr - r0) * mix);
        d[i + 1] = Math.round(g0 + (ng - g0) * mix);
        d[i + 2] = Math.round(b0 + (nb - b0) * mix);
      }
    }
  },
});
