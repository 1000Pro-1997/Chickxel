// 영혼 빠져나가기: 쓰러질 때 반투명한 유령 사본이 몸에서 빠져나와 좌우로 흔들리며 위로 늘어나듯 떠오르다 사라진다. 몸은 잿빛으로, 유령 위에는 작은 천사 고리.
effect({
  name: "영혼 빠져나가기",
  language: "ko",
  description: "반투명한 유령 사본이 몸에서 빠져나와 흔들리며 떠오르다 사라집니다. 몸은 잿빛으로 바래고 천사 고리와 혼불이 따라갑니다. 쓰러짐·기절·사망 연출에 씁니다.",
  tags: ["ghost", "soul", "death", "knockout", "spirit"],
  translations: {
    en: {
      name: "Soul rise",
      description: "A translucent ghost copy leaves the body, wobbling upward until it fades, while the body turns grey and a halo and wisps follow. For knockouts, fainting and deaths.",
      labels: {
        style: "Ghost style", "style.filled": "Filled", "style.outline": "Outline only",
        opacity: "Ghost opacity", halo: "Halo", wisps: "Spirit wisps",
        rise: "Rise height", wobble: "Wobble", stretch: "Stretch (%)", grey: "Grey body",
        tint: "Ghost tint", outline: "Outline", haloColor: "Halo color", seed: "Seed",
        "group:모양": "Look", "group:움직임": "Motion", "group:색": "Colors",
      },
    },
    ja: {
      name: "魂が抜ける", description: "半透明の幽霊のコピーが体から抜け出し、揺れながら昇って消えます。体は灰色に褪せ、天使の輪と人魂が付いていきます。気絶・ダウン・死亡の演出に。",
      labels: {
        style: "幽霊の描き方", "style.filled": "塗り", "style.outline": "輪郭だけ",
        opacity: "幽霊の不透明度", halo: "天使の輪", wisps: "人魂",
        rise: "昇る高さ", wobble: "揺れ", stretch: "伸び（%）", grey: "体を灰色に",
        tint: "幽霊の色", outline: "輪郭", haloColor: "輪の色", seed: "シード",
        "group:모양": "見た目", "group:움직임": "動き", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "灵魂出窍", description: "半透明的幽灵分身离开身体，一边摇摆一边上升直到消失，身体褪成灰色，光环和鬼火随之而去。用于击倒、昏厥和死亡演出。",
      labels: {
        style: "幽灵样式", "style.filled": "填充", "style.outline": "仅轮廓",
        opacity: "幽灵不透明度", halo: "光环", wisps: "鬼火",
        rise: "上升高度", wobble: "摇摆", stretch: "拉长（%）", grey: "身体变灰",
        tint: "幽灵颜色", outline: "轮廓", haloColor: "光环颜色", seed: "随机种子",
        "group:모양": "外观", "group:움직임": "运动", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "靈魂出竅", description: "半透明的幽靈分身離開身體，一邊搖擺一邊上升直到消失，身體褪成灰色，光環與鬼火隨之而去。用於擊倒、昏厥與死亡演出。",
      labels: {
        style: "幽靈樣式", "style.filled": "填滿", "style.outline": "僅輪廓",
        opacity: "幽靈不透明度", halo: "光環", wisps: "鬼火",
        rise: "上升高度", wobble: "搖擺", stretch: "拉長（%）", grey: "身體變灰",
        tint: "幽靈顏色", outline: "輪廓", haloColor: "光環顏色", seed: "種子",
        "group:모양": "外觀", "group:움직임": "動態", "group:색": "顏色",
      },
    },
    es: {
      name: "Alma que sale", description: "Una copia fantasmal translúcida sale del cuerpo y sube ondeando hasta desvanecerse, mientras el cuerpo se vuelve gris y lo siguen un halo y fuegos fatuos. Para derrotas, desmayos y muertes.",
      labels: {
        style: "Estilo del fantasma", "style.filled": "Relleno", "style.outline": "Solo contorno",
        opacity: "Opacidad del fantasma", halo: "Halo", wisps: "Fuegos fatuos",
        rise: "Altura de subida", wobble: "Ondulación", stretch: "Estiramiento (%)", grey: "Cuerpo gris",
        tint: "Tono del fantasma", outline: "Contorno", haloColor: "Color del halo", seed: "Semilla",
        "group:모양": "Aspecto", "group:움직임": "Movimiento", "group:색": "Colores",
      },
    },
    fr: {
      name: "Âme qui s'envole", description: "Une copie fantomatique translucide quitte le corps et monte en ondulant jusqu'à disparaître ; le corps devient gris, suivi d'une auréole et de feux follets. Pour K.O., évanouissements et morts.",
      labels: {
        style: "Style du fantôme", "style.filled": "Plein", "style.outline": "Contour seul",
        opacity: "Opacité du fantôme", halo: "Auréole", wisps: "Feux follets",
        rise: "Hauteur de montée", wobble: "Ondulation", stretch: "Étirement (%)", grey: "Corps gris",
        tint: "Teinte du fantôme", outline: "Contour", haloColor: "Couleur de l'auréole", seed: "Graine",
        "group:모양": "Apparence", "group:움직임": "Mouvement", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Seele entweicht", description: "Eine durchscheinende Geisterkopie verlässt den Körper und schwebt schwankend nach oben, bis sie verblasst; der Körper wird grau, Heiligenschein und Irrlichter folgen. Für K.o., Ohnmacht und Tod.",
      labels: {
        style: "Geisterstil", "style.filled": "Gefüllt", "style.outline": "Nur Umriss",
        opacity: "Deckkraft des Geists", halo: "Heiligenschein", wisps: "Irrlichter",
        rise: "Steighöhe", wobble: "Schwanken", stretch: "Streckung (%)", grey: "Grauer Körper",
        tint: "Geisterfarbe", outline: "Umriss", haloColor: "Farbe des Scheins", seed: "Seed",
        "group:모양": "Aussehen", "group:움직임": "Bewegung", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Alma saindo", description: "Uma cópia fantasma translúcida sai do corpo e sobe balançando até sumir, enquanto o corpo fica cinza e uma auréola e fogos-fátuos a seguem. Para nocautes, desmaios e mortes.",
      labels: {
        style: "Estilo do fantasma", "style.filled": "Preenchido", "style.outline": "Só contorno",
        opacity: "Opacidade do fantasma", halo: "Auréola", wisps: "Fogos-fátuos",
        rise: "Altura da subida", wobble: "Balanço", stretch: "Esticar (%)", grey: "Corpo cinza",
        tint: "Tom do fantasma", outline: "Contorno", haloColor: "Cor da auréola", seed: "Semente",
        "group:모양": "Aparência", "group:움직임": "Movimento", "group:색": "Cores",
      },
    },
    ru: {
      name: "Душа покидает тело", description: "Полупрозрачная призрачная копия выходит из тела и, покачиваясь, поднимается и тает; тело сереет, за душой летят нимб и огоньки. Для нокаутов, обмороков и смерти.",
      labels: {
        style: "Вид призрака", "style.filled": "Заливка", "style.outline": "Только контур",
        opacity: "Непрозрачность призрака", halo: "Нимб", wisps: "Блуждающие огоньки",
        rise: "Высота подъёма", wobble: "Покачивание", stretch: "Вытягивание (%)", grey: "Серое тело",
        tint: "Цвет призрака", outline: "Контур", haloColor: "Цвет нимба", seed: "Зерно",
        "group:모양": "Вид", "group:움직임": "Движение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Ruh çıkışı", description: "Yarı saydam bir hayalet kopya bedenden çıkıp sallanarak yükselir ve kaybolur; beden griye döner, hale ve ruh ışıkları onu izler. Nakavt, bayılma ve ölüm sahneleri için.",
      labels: {
        style: "Hayalet stili", "style.filled": "Dolu", "style.outline": "Yalnız kontur",
        opacity: "Hayalet opaklığı", halo: "Hale", wisps: "Ruh ışıkları",
        rise: "Yükselme yüksekliği", wobble: "Sallanma", stretch: "Uzama (%)", grey: "Gri beden",
        tint: "Hayalet rengi", outline: "Kontur", haloColor: "Hale rengi", seed: "Tohum",
        "group:모양": "Görünüm", "group:움직임": "Hareket", "group:색": "Renkler",
      },
    },
    id: {
      name: "Jiwa keluar", description: "Salinan hantu tembus pandang keluar dari tubuh dan naik bergoyang hingga memudar, sementara tubuh menjadi kelabu dan lingkaran cahaya serta api arwah mengikutinya. Untuk KO, pingsan, dan kematian.",
      labels: {
        style: "Gaya hantu", "style.filled": "Terisi", "style.outline": "Hanya garis tepi",
        opacity: "Opasitas hantu", halo: "Lingkaran cahaya", wisps: "Api arwah",
        rise: "Tinggi naik", wobble: "Goyangan", stretch: "Peregangan (%)", grey: "Tubuh kelabu",
        tint: "Warna hantu", outline: "Garis tepi", haloColor: "Warna lingkaran", seed: "Seed",
        "group:모양": "Tampilan", "group:움직임": "Gerakan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Hồn lìa khỏi xác", description: "Bản sao hồn ma trong mờ rời khỏi cơ thể, lắc lư bay lên rồi tan biến; cơ thể hóa xám, vầng hào quang và ma trơi bay theo. Dùng cho hạ gục, ngất xỉu và cái chết.",
      labels: {
        style: "Kiểu hồn ma", "style.filled": "Tô đầy", "style.outline": "Chỉ viền",
        opacity: "Độ đục hồn ma", halo: "Vầng hào quang", wisps: "Ma trơi",
        rise: "Độ cao bay lên", wobble: "Lắc lư", stretch: "Kéo dài (%)", grey: "Cơ thể hóa xám",
        tint: "Màu hồn ma", outline: "Viền", haloColor: "Màu hào quang", seed: "Hạt giống",
        "group:모양": "Ngoại hình", "group:움직임": "Chuyển động", "group:색": "Màu",
      },
    },
    th: {
      name: "วิญญาณหลุดออกจากร่าง", description: "ร่างผีโปร่งแสงหลุดออกจากตัว ลอยขึ้นพลางส่ายไปมาจนจางหาย ตัวกลายเป็นสีเทา และมีวงแหวนเทวดากับผีไฟตามไป ใช้กับการน็อก เป็นลม และตาย",
      labels: {
        style: "แบบของผี", "style.filled": "เติมสี", "style.outline": "เฉพาะเส้นขอบ",
        opacity: "ความทึบของผี", halo: "วงแหวนเทวดา", wisps: "ผีไฟ",
        rise: "ความสูงที่ลอย", wobble: "การส่าย", stretch: "การยืด (%)", grey: "ตัวเป็นสีเทา",
        tint: "สีผี", outline: "เส้นขอบ", haloColor: "สีวงแหวน", seed: "ซีด",
        "group:모양": "ลักษณะ", "group:움직임": "การเคลื่อนไหว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "knight",
  previewFrames: 12,
  settings: [
    { key: "style", label: "유령 모양", type: "choice", default: "filled", group: "모양",
      choices: [{ value: "filled", label: "채움" }, { value: "outline", label: "윤곽만" }] },
    { key: "opacity", label: "유령 불투명도", type: "int", min: 10, max: 100, default: 70, group: "모양" },
    { key: "halo", label: "천사 고리", type: "bool", default: true, group: "모양" },
    { key: "wisps", label: "혼불", type: "int", min: 0, max: 8, default: 3, group: "모양" },
    { key: "rise", label: "떠오르는 높이", type: "int", min: 4, max: 64, default: 16, group: "움직임" },
    { key: "wobble", label: "흔들림", type: "int", min: 0, max: 8, default: 2, group: "움직임" },
    { key: "stretch", label: "늘어남(%)", type: "int", min: 0, max: 100, default: 25, group: "움직임" },
    { key: "grey", label: "몸이 잿빛으로", type: "bool", default: true, group: "움직임" },
    { key: "tint", label: "유령 색", type: "color", default: "#dcefff", group: "색" },
    { key: "outline", label: "윤곽", type: "color", default: "#7aa6e0", group: "색" },
    { key: "haloColor", label: "고리 색", type: "color", default: "#ffe07a", group: "색" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "움직임" },
  ],
  // 위: 떠오름 + 늘어남 + 고리, 옆: 흔들림
  padding(s, w, h) {
    const top = s.rise + Math.ceil(h * s.stretch / 100) + (s.halo ? 4 : 0);
    const side = s.wobble + 1;
    return [side, top, side, 0];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    let left = w, top = h, right = -1, bottom = -1;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        if (x < left) left = x;
        if (x > right) right = x;
        if (y < top) top = y;
        bottom = y;
      }
    }
    if (right < 0) return;
    const src = img.data.slice();
    const t = Math.min(1, Math.max(0, ctx.progress));
    const TAU = Math.PI * 2;
    const bw = right - left + 1, bh = bottom - top + 1;

    // 몸: 영혼이 빠지는 만큼 잿빛·조금 어둡게
    if (s.grey) {
      const g = Math.min(1, t / 0.45) * 0.9;
      for (let i = 0; i < w * h; i++) {
        const k = i * 4;
        if (src[k + 3] === 0) continue;
        const l = 0.3 * src[k] + 0.59 * src[k + 1] + 0.11 * src[k + 2];
        const gl = l * 0.82 + 12;
        d[k] = Math.round(src[k] + (gl - src[k]) * g);
        d[k + 1] = Math.round(src[k + 1] + (gl - src[k + 1]) * g);
        d[k + 2] = Math.round(src[k + 2] + (gl + 8 - src[k + 2]) * g);
      }
    }

    // 유령: 살짝 늦게 빠르게 솟았다가 천천히(감속) 오르며, 위로 갈수록 사라진다
    const ease = 1 - (1 - t) * (1 - t);
    const lift = s.rise * ease;
    const sy = 1 + s.stretch / 100 * t;
    const sx = 1 - s.stretch / 100 * 0.3 * t;
    const appear = Math.min(1, t / 0.12);
    const vanish = t < 0.55 ? 1 : Math.max(0, 1 - (t - 0.55) / 0.45);
    const op = s.opacity / 100 * appear * vanish;
    const outlineOnly = s.style === "outline";
    const footY = bottom + 1;
    const cxs = (left + right + 1) / 2;
    const wobAmp = s.wobble * Math.min(1, t * 3);
    const wobPh = TAU * 1.25 * t;
    // 유령이 차지하는 줄
    const gTop = Math.floor(footY - lift - bh * sy) - 1, gBot = Math.ceil(footY - lift) + 1;
    const gx0 = Math.max(0, Math.floor(cxs - bw / 2 * sx - s.wobble - 1)), gx1 = Math.min(w - 1, Math.ceil(cxs + bw / 2 * sx + s.wobble + 1));
    // 원본 좌표 샘플: 유령 픽셀 (x, y) → 원본 (u, v); 없으면 -1
    const sample = (x, y) => {
      const v = Math.floor(footY - (footY - lift - (y + 0.5)) / sy);
      if (v < top || v > bottom) return -1;
      const rel = (footY - 0.5 - v) / bh;
      const off = wobAmp * Math.sin(wobPh + rel * 2.6) * (0.55 + 0.45 * (1 - rel));
      const u = Math.floor(cxs + (x + 0.5 - cxs - off) / sx);
      if (u < left || u > right) return -1;
      const k = (v * w + u) * 4;
      return src[k + 3] > 0 ? k : -1;
    };
    const put = (x, y, r, g, b, a) => {
      const i = (y * w + x) * 4;
      const dA = d[i + 3] / 255;
      const outA = a + dA * (1 - a);
      if (outA <= 0) return;
      d[i] = Math.round((r * a + d[i] * dA * (1 - a)) / outA);
      d[i + 1] = Math.round((g * a + d[i + 1] * dA * (1 - a)) / outA);
      d[i + 2] = Math.round((b * a + d[i + 2] * dA * (1 - a)) / outA);
      d[i + 3] = Math.round(outA * 255);
    };
    if (op > 0) {
      for (let y = Math.max(0, gTop); y <= Math.min(h - 1, gBot); y++) {
        // 위쪽 끝일수록 조금 옅게, 아래 30%는 꼬리처럼 사라진다(처음엔 몸에서 솟아나는 모습)
        const rel = (footY - lift - (y + 0.5)) / (bh * sy);
        const rowFade = Math.max(0, Math.min(1, 1 - 0.3 * rel, rel / 0.3 + 0.1));
        for (let x = gx0; x <= gx1; x++) {
          const k = sample(x, y);
          if (k < 0) continue;
          const edge = sample(x - 1, y) < 0 || sample(x + 1, y) < 0 || sample(x, y - 1) < 0 || sample(x, y + 1) < 0;
          const l = (0.3 * src[k] + 0.59 * src[k + 1] + 0.11 * src[k + 2]) / 255;
          const dark = l < 0.3;
          if (outlineOnly && !edge && !dark) continue;
          const a = op * rowFade;
          // 투명도는 네 단계로 나누고 단계 사이는 Bayer 디더(가장자리·눈 같은 어두운 곳은 더 진하게)
          const keep = edge || dark ? Math.min(1, a * 1.4) : a;
          const lv = Math.floor(keep * 4 + ctx.bayer4(x, y) / 16) / 4;
          if (lv <= 0) continue;
          if (edge || dark) {
            const c = ctx.color("outline", x, y);
            put(x, y, c.r, c.g, c.b, lv * c.a / 255);
          } else {
            const c = ctx.color("tint", x, y);
            // 밝은 곳은 흰색 쪽으로
            const m = Math.max(0, l - 0.6) * 1.5;
            put(x, y, c.r + (255 - c.r) * m, c.g + (255 - c.g) * m, c.b + (255 - c.b) * m, lv * 0.9 * c.a / 255);
          }
        }
      }
      // 천사 고리: 유령 머리 바로 위, 옆에서 본 납작한 3줄 고리(위·아래 줄 + 양 끝)
      if (s.halo) {
        const hy = gTop - 1, hcx = cxs + wobAmp * Math.sin(wobPh + 2.6) * 0.55;
        const hrx = Math.max(2, bw * 0.22);
        const xl = Math.round(hcx - hrx), xr = Math.round(hcx + hrx) - 1;
        const ha = Math.min(1, op * 1.5);
        for (let y = hy - 1; y <= hy + 1; y++) {
          if (y < 0 || y >= h) continue;
          for (let x = xl; x <= xr; x++) {
            if (x < 0 || x >= w) continue;
            const end = x === xl || x === xr;
            if (y === hy ? !end : end) continue;
            if (ha * 16 <= ctx.bayer4(x, y)) continue;
            const c = ctx.color("haloColor", x, y);
            put(x, y, c.r, c.g, c.b, c.a / 255);
          }
        }
      }
    }

    // 혼불: 유령 둘레에서 솟아 흔들리며 사라지는 작은 빛
    const wispN = s.wisps;
    for (let k = 0; k < wispN; k++) {
      const start = 0.05 + ctx.hash(k, 0, s.seed, 1) * 0.35;
      const life = 0.45 + ctx.hash(k, 0, s.seed, 2) * 0.3;
      const p = (t - start) / life;
      if (p <= 0 || p >= 1) continue;
      const side = ctx.hash(k, 0, s.seed, 3) < 0.5 ? -1 : 1;
      const bx = cxs + side * (bw * 0.2 + ctx.hash(k, 0, s.seed, 4) * bw * 0.3);
      const by = top + bh * (0.35 + 0.5 * ctx.hash(k, 0, s.seed, 5));
      const climb = (s.rise + bh * 0.4) * p;
      const x = Math.floor(bx + Math.sin(p * TAU * 1.5 + k * 1.7) * 1.2);
      const y = Math.floor(by - climb);
      const fade = p < 0.2 ? p / 0.2 : 1 - (p - 0.2) / 0.8;
      for (let j = 0; j < 3; j++) {
        const yy = y + j;
        if (x < 0 || x >= w || yy < 0 || yy >= h) continue;
        const a = fade * (j === 0 ? 1 : j === 1 ? 0.7 : 0.35);
        if (a * 16 <= ctx.bayer4(x, yy)) continue;
        if (j === 0) {
          const c = ctx.color("tint", x, yy);
          put(x, yy, c.r, c.g, c.b, c.a / 255);
        } else {
          const c = ctx.color("outline", x, yy);
          put(x, yy, c.r, c.g, c.b, 0.8 * c.a / 255);
        }
      }
    }
  },
});
