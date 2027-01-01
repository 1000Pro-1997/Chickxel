// 쿨쿨 Zzz: 머리 위 한쪽에서 작은→큰 Z 글자가 사인으로 흔들리며 비스듬히 떠올라 디더로 사라진다. 숨쉬기(윗부분이 날숨에 1px 가라앉기)를 곁들일 수 있다.
// 글리프 칸(SLOT = 7): [너비, 높이, 행 비트마스크 5개(왼쪽이 높은 비트)]
const SLOT = 7;
const GL = [
  3, 3, 0b110, 0b010, 0b011, 0, 0, // 0 작은 z
  4, 4, 0b1111, 0b0010, 0b0100, 0b1111, 0, // 1 중간 Z
  5, 5, 0b11111, 0b00010, 0b00100, 0b01000, 0b11111, // 2 큰 Z
];

effect({
  name: "쿨쿨 Zzz",
  language: "ko",
  description: "머리 위 한쪽에서 작은 Z부터 큰 Z까지 살랑살랑 흔들리며 떠올라 사라집니다. 잠든 캐릭터에 쓰며, 숨쉬듯 윗부분이 살짝 가라앉게 할 수 있습니다.",
  tags: ["sleep", "zzz", "status", "snore", "idle"],
  translations: {
    en: {
      name: "Sleepy Zzz",
      description: "Z letters rise from one side of the head, swaying and growing from small to big before fading away. For sleeping characters, with optional gentle breathing.",
      labels: {
        side: "Side", "side.right": "Right", "side.left": "Left",
        count: "Letters in flight", scale: "Scale", outline: "Edge", "outline.shadow": "Shadow", "outline.outline": "Outline", "outline.none": "None", breathing: "Breathing",
        rise: "Rise height", sway: "Sway", gap: "Gap above head", offsetX: "Horizontal offset", loops: "Cycles per range",
        zColor: "Z color", outlineColor: "Outline color",
        "group:모양": "Shape", "group:움직임": "Motion", "group:색": "Colors",
      },
    },
    ja: {
      name: "すやすや Zzz", description: "頭の上の片側から小さなZが大きくなりながらゆらゆらと昇って消えます。眠っているキャラに。寝息のように上半分を少し沈めることもできます。",
      labels: {
        side: "向き", "side.right": "右", "side.left": "左",
        count: "同時に浮かぶ数", scale: "倍率", outline: "縁", "outline.shadow": "影", "outline.outline": "縁取り", "outline.none": "なし", breathing: "寝息",
        rise: "昇る高さ", sway: "揺れ", gap: "頭からの間隔", offsetX: "横のずれ", loops: "範囲内の周期数",
        zColor: "Zの色", outlineColor: "縁取りの色",
        "group:모양": "形", "group:움직임": "動き", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "呼呼 Zzz", description: "Z 字母从头顶一侧由小变大、轻轻摇摆着升起并消失。用于睡着的角色，还可以让上半身像呼吸一样轻轻下沉。",
      labels: {
        side: "方向", "side.right": "右", "side.left": "左",
        count: "同时飘出的数量", scale: "倍数", outline: "边缘", "outline.shadow": "阴影", "outline.outline": "描边", "outline.none": "无", breathing: "呼吸",
        rise: "上升高度", sway: "摇摆", gap: "距头顶间隔", offsetX: "水平偏移", loops: "范围内循环次数",
        zColor: "Z 颜色", outlineColor: "描边颜色",
        "group:모양": "形状", "group:움직임": "运动", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "呼呼 Zzz", description: "Z 字母從頭頂一側由小變大、輕輕搖擺著升起並消失。用於睡著的角色，還可以讓上半身像呼吸一樣輕輕下沉。",
      labels: {
        side: "方向", "side.right": "右", "side.left": "左",
        count: "同時飄出的數量", scale: "倍數", outline: "邊緣", "outline.shadow": "陰影", "outline.outline": "描邊", "outline.none": "無", breathing: "呼吸",
        rise: "上升高度", sway: "搖擺", gap: "距頭頂間隔", offsetX: "水平偏移", loops: "範圍內循環次數",
        zColor: "Z 顏色", outlineColor: "描邊顏色",
        "group:모양": "形狀", "group:움직임": "動態", "group:색": "顏色",
      },
    },
    es: {
      name: "Zzz dormido", description: "Letras Z suben desde un lado de la cabeza, balanceándose y creciendo antes de desvanecerse. Para personajes dormidos, con respiración suave opcional.",
      labels: {
        side: "Lado", "side.right": "Derecha", "side.left": "Izquierda",
        count: "Letras en el aire", scale: "Escala", outline: "Borde", "outline.shadow": "Sombra", "outline.outline": "Contorno", "outline.none": "Ninguno", breathing: "Respiración",
        rise: "Altura de subida", sway: "Balanceo", gap: "Separación de la cabeza", offsetX: "Desplazamiento horizontal", loops: "Ciclos por rango",
        zColor: "Color de la Z", outlineColor: "Color del contorno",
        "group:모양": "Forma", "group:움직임": "Movimiento", "group:색": "Colores",
      },
    },
    fr: {
      name: "Zzz endormi", description: "Des lettres Z montent d'un côté de la tête en se balançant et en grandissant avant de s'effacer. Pour les personnages endormis, avec respiration douce en option.",
      labels: {
        side: "Côté", "side.right": "Droite", "side.left": "Gauche",
        count: "Lettres en vol", scale: "Échelle", outline: "Bord", "outline.shadow": "Ombre", "outline.outline": "Contour", "outline.none": "Aucun", breathing: "Respiration",
        rise: "Hauteur de montée", sway: "Balancement", gap: "Écart au-dessus de la tête", offsetX: "Décalage horizontal", loops: "Cycles par plage",
        zColor: "Couleur des Z", outlineColor: "Couleur du contour",
        "group:모양": "Forme", "group:움직임": "Mouvement", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Schlafende Zzz", description: "Z-Buchstaben steigen an einer Kopfseite schaukelnd auf, werden größer und verblassen. Für schlafende Figuren, optional mit sanftem Atmen.",
      labels: {
        side: "Seite", "side.right": "Rechts", "side.left": "Links",
        count: "Buchstaben gleichzeitig", scale: "Skalierung", outline: "Rand", "outline.shadow": "Schatten", "outline.outline": "Kontur", "outline.none": "Keiner", breathing: "Atmen",
        rise: "Steighöhe", sway: "Schaukeln", gap: "Abstand über dem Kopf", offsetX: "Horizontaler Versatz", loops: "Zyklen pro Bereich",
        zColor: "Z-Farbe", outlineColor: "Konturfarbe",
        "group:모양": "Form", "group:움직임": "Bewegung", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Zzz dormindo", description: "Letras Z sobem de um lado da cabeça, balançando e crescendo antes de sumir. Para personagens dormindo, com respiração suave opcional.",
      labels: {
        side: "Lado", "side.right": "Direita", "side.left": "Esquerda",
        count: "Letras no ar", scale: "Escala", outline: "Borda", "outline.shadow": "Sombra", "outline.outline": "Contorno", "outline.none": "Nenhuma", breathing: "Respiração",
        rise: "Altura da subida", sway: "Balanço", gap: "Distância da cabeça", offsetX: "Deslocamento horizontal", loops: "Ciclos por intervalo",
        zColor: "Cor do Z", outlineColor: "Cor do contorno",
        "group:모양": "Forma", "group:움직임": "Movimento", "group:색": "Cores",
      },
    },
    ru: {
      name: "Сонные Zzz", description: "Буквы Z поднимаются с одной стороны головы, покачиваясь и вырастая, и тают. Для спящих персонажей, с необязательным мягким дыханием.",
      labels: {
        side: "Сторона", "side.right": "Справа", "side.left": "Слева",
        count: "Букв в полёте", scale: "Масштаб", outline: "Край", "outline.shadow": "Тень", "outline.outline": "Обводка", "outline.none": "Нет", breathing: "Дыхание",
        rise: "Высота подъёма", sway: "Покачивание", gap: "Отступ над головой", offsetX: "Сдвиг по горизонтали", loops: "Циклов за диапазон",
        zColor: "Цвет Z", outlineColor: "Цвет обводки",
        "group:모양": "Форма", "group:움직임": "Движение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Uykulu Zzz", description: "Z harfleri başın bir yanından sallanıp büyüyerek yükselir ve kaybolur. Uyuyan karakterler için; isteğe bağlı hafif nefes alma da var.",
      labels: {
        side: "Taraf", "side.right": "Sağ", "side.left": "Sol",
        count: "Havadaki harf sayısı", scale: "Ölçek", outline: "Kenar", "outline.shadow": "Gölge", "outline.outline": "Kontur", "outline.none": "Yok", breathing: "Nefes",
        rise: "Yükselme yüksekliği", sway: "Salınım", gap: "Baş üstü boşluk", offsetX: "Yatay kaydırma", loops: "Aralık başına döngü",
        zColor: "Z rengi", outlineColor: "Kontur rengi",
        "group:모양": "Şekil", "group:움직임": "Hareket", "group:색": "Renkler",
      },
    },
    id: {
      name: "Zzz tidur", description: "Huruf Z naik dari satu sisi kepala, bergoyang dan membesar lalu memudar. Untuk karakter yang tidur, dengan napas lembut opsional.",
      labels: {
        side: "Sisi", "side.right": "Kanan", "side.left": "Kiri",
        count: "Huruf yang melayang", scale: "Skala", outline: "Tepi", "outline.shadow": "Bayangan", "outline.outline": "Garis tepi", "outline.none": "Tidak ada", breathing: "Bernapas",
        rise: "Tinggi naik", sway: "Goyangan", gap: "Jarak di atas kepala", offsetX: "Geser horizontal", loops: "Siklus per rentang",
        zColor: "Warna Z", outlineColor: "Warna garis tepi",
        "group:모양": "Bentuk", "group:움직임": "Gerakan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Ngủ khò Zzz", description: "Chữ Z bay lên từ một bên đầu, lắc lư và lớn dần rồi mờ đi. Dùng cho nhân vật đang ngủ, có thể thêm nhịp thở nhẹ.",
      labels: {
        side: "Bên", "side.right": "Phải", "side.left": "Trái",
        count: "Số chữ đang bay", scale: "Tỉ lệ", outline: "Viền chữ", "outline.shadow": "Bóng", "outline.outline": "Viền", "outline.none": "Không", breathing: "Nhịp thở",
        rise: "Độ cao bay lên", sway: "Lắc lư", gap: "Khoảng cách trên đầu", offsetX: "Lệch ngang", loops: "Số chu kỳ trong khoảng",
        zColor: "Màu chữ Z", outlineColor: "Màu viền",
        "group:모양": "Hình dạng", "group:움직임": "Chuyển động", "group:색": "Màu",
      },
    },
    th: {
      name: "หลับปุ๋ย Zzz", description: "ตัว Z ลอยขึ้นจากข้างหนึ่งของหัว โยกเบา ๆ และใหญ่ขึ้นก่อนจางหาย ใช้กับตัวละครที่กำลังหลับ เลือกให้หายใจเบา ๆ ได้",
      labels: {
        side: "ด้าน", "side.right": "ขวา", "side.left": "ซ้าย",
        count: "จำนวนตัวที่ลอยพร้อมกัน", scale: "ขนาดเท่า", outline: "ขอบ", "outline.shadow": "เงา", "outline.outline": "เส้นขอบ", "outline.none": "ไม่มี", breathing: "หายใจ",
        rise: "ความสูงที่ลอยขึ้น", sway: "การโยก", gap: "ระยะเหนือหัว", offsetX: "เลื่อนแนวนอน", loops: "จำนวนรอบต่อช่วง",
        zColor: "สีตัว Z", outlineColor: "สีเส้นขอบ",
        "group:모양": "รูปทรง", "group:움직임": "การเคลื่อนไหว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "original",
  previewFrames: 12,
  settings: [
    { key: "side", label: "방향", type: "choice", default: "right", group: "모양",
      choices: [{ value: "right", label: "오른쪽" }, { value: "left", label: "왼쪽" }] },
    { key: "count", label: "한꺼번에 떠 있는 개수", type: "int", min: 1, max: 5, default: 3, group: "모양" },
    { key: "scale", label: "배율", type: "int", min: 1, max: 2, default: 1, group: "모양" },
    { key: "outline", label: "테두리", type: "choice", default: "shadow", group: "모양",
      choices: [{ value: "shadow", label: "그림자" }, { value: "outline", label: "외곽선" }, { value: "none", label: "없음" }] },
    { key: "breathing", label: "숨쉬기", type: "bool", default: true, group: "모양" },
    { key: "rise", label: "떠오르는 높이", type: "int", min: 4, max: 32, default: 16, group: "움직임" },
    { key: "sway", label: "흔들림", type: "number", min: 0, max: 4, step: 0.5, default: 1.5, group: "움직임" },
    { key: "gap", label: "머리 위 간격", type: "int", min: -4, max: 8, default: 0, group: "움직임" },
    { key: "offsetX", label: "가로 위치", type: "int", min: -8, max: 8, default: 0, group: "움직임" },
    { key: "loops", label: "범위 동안 반복 횟수", type: "int", min: 1, max: 4, default: 1, group: "움직임" },
    { key: "zColor", label: "Z 색", type: "color", default: "#e6f2ff", group: "색" },
    { key: "outlineColor", label: "외곽선 색", type: "color", default: "#27304f", group: "색" },
  ],
  padding(s, w) {
    const sc = s.scale;
    const drift = s.rise * 0.6;
    const top = Math.max(0, Math.ceil(s.gap + s.rise + 2.5 * sc + 2));
    const out = Math.max(0, Math.ceil(0.8 * w + Math.abs(s.offsetX) + drift + s.sway + 2.5 * sc + 2 - w));
    return s.side === "left" ? [out, top, 0, 0] : [0, top, out, 0];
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
    const bh = bottom - top + 1;
    // 머리: 위쪽 40% 행의 픽셀 평균 x와 좌우 끝
    const headRows = Math.max(2, Math.round(bh * 0.4));
    let sum = 0, cnt = 0, hl = w, hr = -1;
    for (let y = top; y < top + headRows; y++) {
      for (let x = left; x <= right; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        sum += x; cnt++;
        if (x < hl) hl = x;
        if (x > hr) hr = x;
      }
    }
    const hx = sum / cnt + 0.5;
    const half = (hr - hl + 1) / 2;
    const side = s.side === "left" ? -1 : 1;
    const sx = hx + side * (half * 0.6 + s.offsetX);
    const sy = top - s.gap;

    // 숨쉬기: 날숨 반 동안 윗부분이 1px 가라앉는다(아래 몸은 그대로). 가운데 띠에서 바로 위 행과 가장 닮은 행을
    // 경계로 골라 그 행만 덮이게 해서 눈·볼 같은 무늬가 사라지지 않게 한다
    if (s.breathing && bh >= 4 && ((ctx.progress * s.loops) % 1) >= 0.5) {
      let edge = top + 1, best = 1e12;
      const e0 = top + Math.max(1, Math.floor(bh * 0.35)), e1 = top + Math.max(1, Math.floor(bh * 0.75));
      for (let e = e0; e <= e1; e++) {
        let diff = 0;
        for (let x = left; x <= right; x++) {
          const i = (e * w + x) * 4, j = i - w * 4;
          diff += Math.abs(d[i] - d[j]) + Math.abs(d[i + 1] - d[j + 1]) + Math.abs(d[i + 2] - d[j + 2]) + Math.abs(d[i + 3] - d[j + 3]) * 2;
        }
        if (diff < best) { best = diff; edge = e; }
      }
      for (let x = left; x <= right; x++) {
        // 경계 행: 위 픽셀이 있을 때만 덮는다(옆구리에 구멍이 나지 않게)
        const ie = (edge * w + x) * 4, iu = ie - w * 4;
        if (d[iu + 3] > 0) {
          d[ie] = d[iu]; d[ie + 1] = d[iu + 1]; d[ie + 2] = d[iu + 2]; d[ie + 3] = d[iu + 3];
        }
        for (let y = edge - 1; y > top; y--) {
          const i = (y * w + x) * 4, j = i - w * 4;
          d[i] = d[j]; d[i + 1] = d[j + 1]; d[i + 2] = d[j + 2]; d[i + 3] = d[j + 3];
        }
        const it = (top * w + x) * 4;
        d[it] = 0; d[it + 1] = 0; d[it + 2] = 0; d[it + 3] = 0;
      }
    }

    const sc = s.scale;
    const mode = s.outline === "outline" ? 2 : s.outline === "shadow" ? 1 : 0;
    const bit = (g, ox, oy) => {
      const gx = Math.floor(ox / sc), gy = Math.floor(oy / sc);
      if (ox < 0 || oy < 0 || gx >= GL[g] || gy >= GL[g + 1]) return 0;
      return (GL[g + 2 + gy] >> (GL[g] - 1 - gx)) & 1;
    };
    const put = (x, y, r, g, b, a) => {
      const i = (y * w + x) * 4;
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

    const n = s.count;
    const drift = s.rise * 0.6;
    for (let i = 0; i < n; i++) {
      const p = (ctx.progress * s.loops + i / n) % 1;
      // 작은 z → 중간 Z → 큰 Z
      const g = (p < 0.3 ? 0 : p < 0.62 ? 1 : 2) * SLOT;
      // 나타날 때 잠깐, 위쪽 30%에서 디더로 사라진다(0-16 단계)
      let level = 16;
      if (p < 0.08) level = Math.round(16 * p / 0.08);
      else if (p > 0.7) level = Math.round(16 * (1 - (p - 0.7) / 0.3));
      if (level <= 0) continue;
      const cx = sx + side * p * drift + s.sway * Math.sin(2 * Math.PI * p * 1.5);
      const cy = sy - 1.5 * sc - p * s.rise;
      const W = GL[g] * sc, H = GL[g + 1] * sc;
      const x0 = Math.round(cx - W / 2), y0 = Math.round(cy - H / 2);
      for (let oy = -1; oy <= H; oy++) {
        const y = y0 + oy;
        if (y < 0 || y >= h) continue;
        for (let ox = -1; ox <= W; ox++) {
          const x = x0 + ox;
          if (x < 0 || x >= w) continue;
          if (ctx.bayer4(x, y) >= level) continue;
          if (bit(g, ox, oy)) {
            const c = ctx.color("zColor", x, y);
            put(x, y, c.r, c.g, c.b, c.a);
          } else if ((mode === 2 && (bit(g, ox - 1, oy) || bit(g, ox + 1, oy) || bit(g, ox, oy - 1) || bit(g, ox, oy + 1)))
            || (mode === 1 && (bit(g, ox - 1, oy) || bit(g, ox, oy - 1) || bit(g, ox - 1, oy - 1)))) {
            const c = ctx.color("outlineColor", x, y);
            put(x, y, c.r, c.g, c.b, c.a);
          }
        }
      }
    }
  },
});
