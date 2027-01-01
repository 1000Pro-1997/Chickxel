// 회복: 몸 아래·가운데에서 픽셀 십자(하트·반짝이)가 머리 위로 떠오르며 디더로 사라지고, 그림은 초록빛으로 맥박치며 가장자리가 밝게 빛난다.
// 글리프 칸(SLOT = 7): [너비, 높이, 행 비트마스크 5개(왼쪽이 높은 비트)]. 큰 글리프 = 짝수 번, 작은 글리프 = 홀수 번
const SLOT = 7;
const GL = [
  5, 5, 0b00100, 0b00100, 0b11111, 0b00100, 0b00100, // 0 십자(큰)
  3, 3, 0b010, 0b111, 0b010, 0, 0, // 1 십자(작은)
  5, 4, 0b01010, 0b11111, 0b01110, 0b00100, 0, // 2 하트(큰)
  3, 3, 0b101, 0b111, 0b010, 0, 0, // 3 하트(작은)
  5, 5, 0b00100, 0b00100, 0b11011, 0b00100, 0b00100, // 4 반짝이(큰)
  3, 3, 0b010, 0b101, 0b010, 0, 0, // 5 반짝이(작은)
];
// 밝은 색으로 칠할 칸(하이라이트)
const GH = [
  0, 0, 0, 0, 0b00100, 0, 0,
  0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0b01000, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0,
];

effect({
  name: "회복",
  language: "ko",
  description: "몸 아래에서 초록 십자·하트·반짝이가 머리 위로 떠올라 사라지고, 그림이 초록빛으로 맥박치며 가장자리가 밝게 빛납니다. 회복·치유 상태에 씁니다.",
  tags: ["heal", "healing", "regen", "status", "buff", "aura"],
  translations: {
    en: {
      name: "Heal aura",
      description: "Green pixel crosses, hearts or sparkles rise from the body past the head and fade, while the sprite pulses green with a glowing rim. For healing and regeneration.",
      labels: {
        shape: "Shape", "shape.plus": "Cross", "shape.heart": "Heart", "shape.sparkle": "Sparkle",
        amount: "Amount", scale: "Particle size", outline: "Outline", seed: "Seed",
        rise: "Rise above head", loops: "Cycles per range",
        tint: "Tint strength", pulses: "Pulses per range", rim: "Bright rim", sparkles: "Sparkle dots",
        mainColor: "Main color", lightColor: "Light color", outlineColor: "Outline color",
        "group:모양": "Shape", "group:움직임": "Motion", "group:빛": "Glow", "group:색": "Colors",
      },
    },
    ja: {
      name: "回復オーラ", description: "緑の十字・ハート・きらめきが体から頭の上へ昇って消え、スプライトは緑に脈打ち縁が明るく光ります。回復・治癒状態に。",
      labels: {
        shape: "形", "shape.plus": "十字", "shape.heart": "ハート", "shape.sparkle": "きらめき",
        amount: "量", scale: "粒の大きさ", outline: "縁取り", seed: "シード",
        rise: "頭の上まで昇る高さ", loops: "範囲内の周期数",
        tint: "色づきの強さ", pulses: "範囲内の脈動回数", rim: "明るい縁", sparkles: "きらめく点",
        mainColor: "メインの色", lightColor: "明るい色", outlineColor: "縁取りの色",
        "group:모양": "形", "group:움직임": "動き", "group:빛": "光", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "治疗光环", description: "绿色像素十字、爱心或闪光从身体升到头顶上方并消失，同时角色泛起绿色脉动，边缘发亮。用于治疗和回复状态。",
      labels: {
        shape: "形状", "shape.plus": "十字", "shape.heart": "爱心", "shape.sparkle": "闪光",
        amount: "数量", scale: "粒子大小", outline: "描边", seed: "种子",
        rise: "升到头顶上方的高度", loops: "范围内循环次数",
        tint: "着色强度", pulses: "范围内脉动次数", rim: "明亮边缘", sparkles: "闪烁光点",
        mainColor: "主色", lightColor: "亮色", outlineColor: "描边颜色",
        "group:모양": "形状", "group:움직임": "运动", "group:빛": "光效", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "治療光環", description: "綠色像素十字、愛心或閃光從身體升到頭頂上方並消失，同時角色泛起綠色脈動，邊緣發亮。用於治療和回復狀態。",
      labels: {
        shape: "形狀", "shape.plus": "十字", "shape.heart": "愛心", "shape.sparkle": "閃光",
        amount: "數量", scale: "粒子大小", outline: "描邊", seed: "種子",
        rise: "升到頭頂上方的高度", loops: "範圍內循環次數",
        tint: "著色強度", pulses: "範圍內脈動次數", rim: "明亮邊緣", sparkles: "閃爍光點",
        mainColor: "主色", lightColor: "亮色", outlineColor: "描邊顏色",
        "group:모양": "形狀", "group:움직임": "動態", "group:빛": "光效", "group:색": "顏色",
      },
    },
    es: {
      name: "Aura de curación", description: "Cruces, corazones o destellos verdes suben del cuerpo por encima de la cabeza y se desvanecen, mientras el sprite late en verde con un borde brillante. Para curación y regeneración.",
      labels: {
        shape: "Forma", "shape.plus": "Cruz", "shape.heart": "Corazón", "shape.sparkle": "Destello",
        amount: "Cantidad", scale: "Tamaño de partícula", outline: "Contorno", seed: "Semilla",
        rise: "Subida sobre la cabeza", loops: "Ciclos por rango",
        tint: "Intensidad del tinte", pulses: "Pulsos por rango", rim: "Borde brillante", sparkles: "Puntos brillantes",
        mainColor: "Color principal", lightColor: "Color claro", outlineColor: "Color del contorno",
        "group:모양": "Forma", "group:움직임": "Movimiento", "group:빛": "Brillo", "group:색": "Colores",
      },
    },
    fr: {
      name: "Aura de soin", description: "Des croix, cœurs ou éclats verts montent du corps au-dessus de la tête et s'effacent, tandis que le sprite pulse en vert avec un contour lumineux. Pour les soins et la régénération.",
      labels: {
        shape: "Forme", "shape.plus": "Croix", "shape.heart": "Cœur", "shape.sparkle": "Éclat",
        amount: "Quantité", scale: "Taille des particules", outline: "Contour", seed: "Graine",
        rise: "Montée au-dessus de la tête", loops: "Cycles par plage",
        tint: "Force de la teinte", pulses: "Pulsations par plage", rim: "Bord lumineux", sparkles: "Points scintillants",
        mainColor: "Couleur principale", lightColor: "Couleur claire", outlineColor: "Couleur du contour",
        "group:모양": "Forme", "group:움직임": "Mouvement", "group:빛": "Lueur", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Heilaura", description: "Grüne Pixelkreuze, Herzen oder Funkel steigen vom Körper über den Kopf auf und verblassen, während das Sprite grün pulsiert und der Rand leuchtet. Für Heilung und Regeneration.",
      labels: {
        shape: "Form", "shape.plus": "Kreuz", "shape.heart": "Herz", "shape.sparkle": "Funkeln",
        amount: "Menge", scale: "Partikelgröße", outline: "Kontur", seed: "Seed",
        rise: "Steighöhe über dem Kopf", loops: "Zyklen pro Bereich",
        tint: "Tönungsstärke", pulses: "Pulse pro Bereich", rim: "Heller Rand", sparkles: "Funkelpunkte",
        mainColor: "Hauptfarbe", lightColor: "Helle Farbe", outlineColor: "Konturfarbe",
        "group:모양": "Form", "group:움직임": "Bewegung", "group:빛": "Leuchten", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Aura de cura", description: "Cruzes, corações ou brilhos verdes sobem do corpo até acima da cabeça e somem, enquanto o sprite pulsa em verde com a borda brilhando. Para cura e regeneração.",
      labels: {
        shape: "Forma", "shape.plus": "Cruz", "shape.heart": "Coração", "shape.sparkle": "Brilho",
        amount: "Quantidade", scale: "Tamanho das partículas", outline: "Contorno", seed: "Semente",
        rise: "Subida acima da cabeça", loops: "Ciclos por intervalo",
        tint: "Força do tom", pulses: "Pulsos por intervalo", rim: "Borda brilhante", sparkles: "Pontos cintilantes",
        mainColor: "Cor principal", lightColor: "Cor clara", outlineColor: "Cor do contorno",
        "group:모양": "Forma", "group:움직임": "Movimento", "group:빛": "Brilho", "group:색": "Cores",
      },
    },
    ru: {
      name: "Аура исцеления", description: "Зелёные пиксельные крестики, сердечки или искры поднимаются от тела выше головы и тают, а спрайт пульсирует зелёным со светящимся краем. Для лечения и регенерации.",
      labels: {
        shape: "Форма", "shape.plus": "Крестик", "shape.heart": "Сердечко", "shape.sparkle": "Искра",
        amount: "Количество", scale: "Размер частиц", outline: "Обводка", seed: "Зерно",
        rise: "Подъём над головой", loops: "Циклов за диапазон",
        tint: "Сила оттенка", pulses: "Пульсаций за диапазон", rim: "Светлый край", sparkles: "Мерцающие точки",
        mainColor: "Основной цвет", lightColor: "Светлый цвет", outlineColor: "Цвет обводки",
        "group:모양": "Форма", "group:움직임": "Движение", "group:빛": "Свечение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "İyileşme aurası", description: "Yeşil piksel artılar, kalpler ya da parıltılar gövdeden başın üstüne yükselip kaybolur; sprite yeşil nabız gibi atar ve kenarı parlar. İyileşme ve yenilenme için.",
      labels: {
        shape: "Şekil", "shape.plus": "Artı", "shape.heart": "Kalp", "shape.sparkle": "Parıltı",
        amount: "Miktar", scale: "Parçacık boyutu", outline: "Kontur", seed: "Tohum",
        rise: "Baş üstüne yükselme", loops: "Aralık başına döngü",
        tint: "Renk tonu gücü", pulses: "Aralık başına nabız", rim: "Parlak kenar", sparkles: "Parıltı noktaları",
        mainColor: "Ana renk", lightColor: "Açık renk", outlineColor: "Kontur rengi",
        "group:모양": "Şekil", "group:움직임": "Hareket", "group:빛": "Işıma", "group:색": "Renkler",
      },
    },
    id: {
      name: "Aura penyembuhan", description: "Salib, hati, atau kilau piksel hijau naik dari tubuh melewati kepala lalu memudar, sementara sprite berdenyut hijau dengan tepi bercahaya. Untuk penyembuhan dan regenerasi.",
      labels: {
        shape: "Bentuk", "shape.plus": "Salib", "shape.heart": "Hati", "shape.sparkle": "Kilau",
        amount: "Jumlah", scale: "Ukuran partikel", outline: "Garis tepi", seed: "Seed",
        rise: "Naik di atas kepala", loops: "Siklus per rentang",
        tint: "Kekuatan warna", pulses: "Denyut per rentang", rim: "Tepi terang", sparkles: "Titik berkilau",
        mainColor: "Warna utama", lightColor: "Warna terang", outlineColor: "Warna garis tepi",
        "group:모양": "Bentuk", "group:움직임": "Gerakan", "group:빛": "Cahaya", "group:색": "Warna",
      },
    },
    vi: {
      name: "Hào quang hồi máu", description: "Dấu cộng, trái tim hoặc tia lấp lánh xanh lá bay từ thân lên quá đầu rồi mờ đi, còn sprite nhấp nháy xanh với viền sáng. Dùng cho hồi máu và hồi phục.",
      labels: {
        shape: "Hình dạng", "shape.plus": "Dấu cộng", "shape.heart": "Trái tim", "shape.sparkle": "Lấp lánh",
        amount: "Số lượng", scale: "Cỡ hạt", outline: "Viền", seed: "Hạt giống",
        rise: "Độ cao bay quá đầu", loops: "Số chu kỳ trong khoảng",
        tint: "Độ đậm màu phủ", pulses: "Số nhịp trong khoảng", rim: "Viền sáng", sparkles: "Chấm lấp lánh",
        mainColor: "Màu chính", lightColor: "Màu sáng", outlineColor: "Màu viền",
        "group:모양": "Hình dạng", "group:움직임": "Chuyển động", "group:빛": "Ánh sáng", "group:색": "Màu",
      },
    },
    th: {
      name: "ออร่าฟื้นฟู", description: "กากบาท หัวใจ หรือประกายพิกเซลสีเขียวลอยจากตัวขึ้นเหนือหัวแล้วจางหาย ขณะที่สไปรต์เต้นเป็นจังหวะสีเขียวและขอบเรืองแสง ใช้กับสถานะฟื้นฟูและรักษา",
      labels: {
        shape: "รูปทรง", "shape.plus": "กากบาท", "shape.heart": "หัวใจ", "shape.sparkle": "ประกาย",
        amount: "จำนวน", scale: "ขนาดอนุภาค", outline: "เส้นขอบ", seed: "ซีด",
        rise: "ความสูงเหนือหัว", loops: "จำนวนรอบต่อช่วง",
        tint: "ความเข้มของสี", pulses: "จำนวนจังหวะต่อช่วง", rim: "ขอบสว่าง", sparkles: "จุดประกาย",
        mainColor: "สีหลัก", lightColor: "สีสว่าง", outlineColor: "สีเส้นขอบ",
        "group:모양": "รูปทรง", "group:움직임": "การเคลื่อนไหว", "group:빛": "แสง", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "healer",
  previewFrames: 12,
  settings: [
    { key: "shape", label: "모양", type: "choice", default: "plus", group: "모양",
      choices: [{ value: "plus", label: "십자" }, { value: "heart", label: "하트" }, { value: "sparkle", label: "반짝이" }] },
    { key: "amount", label: "개수", type: "int", min: 1, max: 20, default: 6, group: "모양" },
    { key: "scale", label: "알갱이 크기", type: "int", min: 1, max: 2, default: 1, group: "모양" },
    { key: "outline", label: "외곽선", type: "bool", default: true, group: "모양" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "모양" },
    { key: "rise", label: "머리 위로 오르는 높이", type: "int", min: 0, max: 24, default: 7, group: "움직임" },
    { key: "loops", label: "범위 동안 반복 횟수", type: "int", min: 1, max: 4, default: 1, group: "움직임" },
    { key: "tint", label: "물드는 세기", type: "number", min: 0, max: 1, step: 0.05, default: 0.3, group: "빛" },
    { key: "pulses", label: "범위 동안 맥박 수", type: "int", min: 1, max: 4, default: 2, group: "빛" },
    { key: "rim", label: "밝은 가장자리", type: "bool", default: true, group: "빛" },
    { key: "sparkles", label: "반짝이는 점", type: "bool", default: true, group: "빛" },
    { key: "mainColor", label: "주 색", type: "color", default: "#5cff7a", group: "색" },
    { key: "lightColor", label: "밝은 색", type: "color", default: "#e2ffe6", group: "색" },
    { key: "outlineColor", label: "외곽선 색", type: "color", default: "#1a6634", group: "색" },
  ],
  padding(s) {
    const sc = s.scale;
    const reach = Math.ceil(2.5 * sc + 1.5);
    return [reach, Math.ceil(s.rise + 2.5 * sc + 2), reach, s.rim ? 1 : 0];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    let top = -1, bottom = -1, left = w, right = -1;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        if (top < 0) top = y;
        bottom = y;
        if (x < left) left = x;
        if (x > right) right = x;
      }
    }
    if (top < 0) return;
    const bw = right - left + 1, bh = bottom - top + 1;
    const src = d.slice();
    const t = ctx.progress;
    // 맥박 0-1: 범위 동안 정수 번
    const pulse = 0.5 - 0.5 * Math.cos(2 * Math.PI * s.pulses * t);

    // 그림: 초록빛 스크린(밝게) 물들이기 + 가장자리 빛(원본 알파로 가장자리를 찾는다). 위가 빈 가장자리 픽셀은
    // 밝은 색으로 빛나고(옆·아래 외곽선은 남는다), 바로 바깥 1px에는 맥박 따라 짙어지는 초록 빛 테두리를 두른다
    const amt = s.tint * (0.3 + 0.7 * pulse);
    const rimK = s.rim ? 0.2 + 0.5 * pulse : 0;
    const glow = s.rim ? 0.15 + 0.5 * pulse : 0;
    const op = (x, y) => x >= 0 && y >= 0 && x < w && y < h && src[(y * w + x) * 4 + 3] > 0;
    for (let y = Math.max(0, top - 1); y <= Math.min(h - 1, bottom + 1); y++) {
      for (let x = Math.max(0, left - 1); x <= Math.min(w - 1, right + 1); x++) {
        const i = (y * w + x) * 4;
        if (src[i + 3] === 0) {
          if (glow > 0 && (op(x - 1, y) || op(x + 1, y) || op(x, y - 1) || op(x, y + 1))) {
            const c = ctx.color("mainColor", x, y);
            d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = Math.round(c.a * glow);
          }
          continue;
        }
        if (amt > 0) {
          const c = ctx.color("mainColor", x, y);
          // 초록으로 조금 섞고(색조) 스크린으로 밝힌다(칙칙해지지 않게)
          const k = amt * c.a / 255, km = k * 0.55, ks = k * 0.9;
          const r = d[i] + (c.r - d[i]) * km, gg = d[i + 1] + (c.g - d[i + 1]) * km, b = d[i + 2] + (c.b - d[i + 2]) * km;
          d[i] = Math.round(r + (255 - r) * c.r / 255 * ks);
          d[i + 1] = Math.round(gg + (255 - gg) * c.g / 255 * ks);
          d[i + 2] = Math.round(b + (255 - b) * c.b / 255 * ks);
        }
        if (rimK > 0 && !op(x, y - 1)) {
          const c = ctx.color("lightColor", x, y);
          const k = rimK * c.a / 255;
          d[i] = Math.round(d[i] + (c.r - d[i]) * k);
          d[i + 1] = Math.round(d[i + 1] + (c.g - d[i + 1]) * k);
          d[i + 2] = Math.round(d[i + 2] + (c.b - d[i + 2]) * k);
        }
      }
    }

    const sc = s.scale;
    const outline = s.outline;
    const kind = s.shape === "heart" ? 1 : s.shape === "sparkle" ? 2 : 0;
    const bit = (g, ox, oy) => {
      if (ox < 0 || oy < 0) return 0;
      const gx = Math.floor(ox / sc), gy = Math.floor(oy / sc);
      if (gx >= GL[g] || gy >= GL[g + 1]) return 0;
      return (GL[g + 2 + gy] >> (GL[g] - 1 - gx)) & 1;
    };
    // 외곽선 칸: 4방향 이웃 중 정확히 하나가 글리프(오목한 모서리는 비워 십자 모양이 살아 있게)
    const edge = (g, ox, oy) => bit(g, ox - 1, oy) + bit(g, ox + 1, oy) + bit(g, ox, oy - 1) + bit(g, ox, oy + 1) === 1;
    const put = (x, y, r, g, b, a, behind) => {
      const i = (y * w + x) * 4;
      if (behind && src[i + 3] > 0) return;
      if (a >= 255) {
        d[i] = r; d[i + 1] = g; d[i + 2] = b; d[i + 3] = 255;
        return;
      }
      const k = a / 255, da = d[i + 3] / 255;
      const oa = k + da * (1 - k);
      if (oa <= 0) return;
      d[i] = Math.round((r * k + d[i] * da * (1 - k)) / oa);
      d[i + 1] = Math.round((g * k + d[i + 1] * da * (1 - k)) / oa);
      d[i + 2] = Math.round((b * k + d[i + 2] * da * (1 - k)) / oa);
      d[i + 3] = Math.round(oa * 255);
    };

    // 떠오르는 알갱이: 알갱이마다 시작 위상이 달라 고르게 흩어진다. 돌 때마다(정수 번) 다른 자리에서 나온다
    const n = s.amount, loops = s.loops, seed = s.seed;
    const yEnd = top - s.rise;
    for (let i = 0; i < n; i++) {
      const off = (i + 0.5 * ctx.hash(i, 0, seed, 0)) / n;
      const u = t * loops + off;
      const p = u % 1;
      const cyc = Math.floor(u) % loops;
      const hx = ctx.hash(i, cyc, seed, 1), hy = ctx.hash(i, cyc, seed, 2), hs = ctx.hash(i, cyc, seed, 3);
      const big = hs < 0.35;
      const behind = hs > 0.75;
      const g = (kind * 2 + (big ? 0 : 1)) * SLOT;
      const W = GL[g] * sc, H = GL[g + 1] * sc;
      // 가로 자리: 황금비로 번호마다 고르게 벌리고 조금 흔든다(위상이 이웃한 알갱이끼리 겹치지 않게)
      const fx = (i * 0.618034 + cyc * 0.381966 + 0.25 * hx) % 1;
      const x0c = left + 1 + fx * Math.max(1, bw - 2);
      const y0c = top + bh * (0.4 + 0.5 * hy);
      // 처음엔 빠르게, 위에서 느려지며(ease-out) 살짝 좌우로
      const e = 1 - (1 - p) * (1 - p);
      const cx = x0c + 0.7 * Math.sin(2 * Math.PI * (p + hx));
      const cy = y0c + (yEnd - y0c) * e;
      let level = 16;
      if (p < 0.12) level = Math.round(16 * p / 0.12);
      else if (p > 0.55) level = Math.round(16 * (1 - (p - 0.55) / 0.45));
      if (level <= 0) continue;
      const x0 = Math.round(cx - W / 2), y0 = Math.round(cy - H / 2);
      for (let oy = -1; oy <= H; oy++) {
        const y = y0 + oy;
        if (y < 0 || y >= h) continue;
        for (let ox = -1; ox <= W; ox++) {
          const x = x0 + ox;
          if (x < 0 || x >= w) continue;
          if (ctx.bayer4(x, y) >= level) continue;
          if (bit(g, ox, oy)) {
            const gx = Math.floor(ox / sc), gy = Math.floor(oy / sc);
            if ((GH[g + 2 + gy] >> (GL[g] - 1 - gx)) & 1) {
              const c = ctx.color("lightColor", x, y);
              put(x, y, c.r, c.g, c.b, c.a, behind);
            } else {
              const c = ctx.color("mainColor", x, y);
              put(x, y, c.r, c.g, c.b, c.a, behind);
            }
          } else if (outline && edge(g, ox, oy)) {
            const c = ctx.color("outlineColor", x, y);
            put(x, y, c.r, c.g, c.b, c.a, behind);
          }
        }
      }
    }

    // 반짝이는 점: 그림 둘레에 잠깐씩 켜지는 1px 점(가장 밝을 때 작은 십자)
    if (s.sparkles) {
      const m = Math.max(2, Math.round(n * 0.6));
      for (let i = 0; i < m; i++) {
        const u = t * 2 * loops + ctx.hash(i, 7, seed, 4);
        const q = u % 1;
        if (q > 0.3) continue;
        const cyc = Math.floor(u) % (2 * loops);
        const x = left - 1 + Math.floor(ctx.hash(i, cyc, seed, 5) * (bw + 2));
        const y = top - 2 + Math.floor(ctx.hash(i, cyc, seed, 6) * (bh * 0.8 + 2));
        const cross = q > 0.08 && q < 0.2;
        for (let k = 0; k < 5; k++) {
          if (k > 0 && !cross) break;
          const px = x + (k === 1 ? -1 : k === 2 ? 1 : 0), py = y + (k === 3 ? -1 : k === 4 ? 1 : 0);
          if (px < 0 || py < 0 || px >= w || py >= h) continue;
          const c = ctx.color("lightColor", px, py);
          put(px, py, c.r, c.g, c.b, c.a, false);
        }
      }
    }
  },
});
