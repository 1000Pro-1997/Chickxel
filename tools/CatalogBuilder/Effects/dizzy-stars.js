// 기절 별: 머리 위 납작한 타원 궤도를 작은 픽셀 별(반짝이·새)이 돈다. 뒤쪽 반 바퀴는 그림 뒤(투명한 곳만)에 조금 어둡고 작게, 앞쪽은 그림 위에 그린다.
// 글리프 칸(SLOT = 10): [너비, 높이, 행 비트마스크 8개(왼쪽이 높은 비트)]
const SLOT = 10;
const GL = [
  5, 5, 0b00100, 0b01110, 0b11111, 0b01110, 0b01010, 0, 0, 0, // 0 별(앞)
  3, 3, 0b010, 0b111, 0b101, 0, 0, 0, 0, 0, // 1 별(뒤)
  5, 5, 0b00100, 0b01110, 0b11111, 0b01110, 0b00100, 0, 0, 0, // 2 반짝이(앞)
  3, 3, 0b010, 0b111, 0b010, 0, 0, 0, 0, 0, // 3 반짝이(뒤)
  6, 4, 0b000110, 0b101111, 0b111110, 0b011100, 0, 0, 0, 0, // 4 새(앞, 오른쪽 보기)
  5, 3, 0b00110, 0b11111, 0b01110, 0, 0, 0, 0, 0, // 5 새(뒤)
  6, 4, 0b000110, 0b111111, 0b011110, 0b001100, 0, 0, 0, 0, // 6 새 날갯짓(앞)
];
// 새의 눈(외곽선 색)
const GD = [
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0b000000, 0b000010, 0, 0, 0, 0, 0, 0,
  0, 0, 0b0000, 0b0000, 0, 0, 0, 0, 0, 0,
  0, 0, 0b000000, 0b000010, 0, 0, 0, 0, 0, 0,
];
// 새의 부리(주황)
const GA = [
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0b000001, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0b00001, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0b000001, 0, 0, 0, 0, 0, 0,
];

effect({
  name: "기절 별",
  language: "ko",
  description: "머리 위 납작한 궤도를 작은 픽셀 별이나 새가 빙글빙글 돌아 기절·어지러움 상태를 보여 줍니다. 뒤쪽 별은 캐릭터 뒤로 지나갑니다.",
  tags: ["dizzy", "stun", "stars", "status", "orbit"],
  translations: {
    en: {
      name: "Dizzy stars",
      description: "Tiny pixel stars or birds circle a flat orbit above the head to show a stunned or dizzy state. Stars on the far side pass behind the character.",
      labels: {
        shape: "Shape", "shape.star": "Star", "shape.spark": "Spark", "shape.bird": "Bird", "shape.mixed": "Mixed",
        count: "Count", scale: "Scale", outline: "Outline", twinkle: "Twinkle", seed: "Seed",
        width: "Orbit width (% of sprite width)", squash: "Orbit flatness", height: "Height above head", offsetX: "Horizontal offset",
        laps: "Laps per range", reverse: "Reverse direction",
        colors: "Star colors", outlineColor: "Outline color",
        "group:모양": "Shape", "group:궤도": "Orbit", "group:색": "Colors",
      },
    },
    ja: {
      name: "気絶の星", description: "頭の上の平たい軌道を小さなピクセルの星や鳥がぐるぐる回り、気絶・めまい状態を表します。奥側の星はキャラの後ろを通ります。",
      labels: {
        shape: "形", "shape.star": "星", "shape.spark": "きらめき", "shape.bird": "小鳥", "shape.mixed": "ミックス",
        count: "数", scale: "倍率", outline: "縁取り", twinkle: "きらめかせる", seed: "シード",
        width: "軌道の幅（スプライト幅の%）", squash: "軌道の平たさ", height: "頭からの高さ", offsetX: "横のずれ",
        laps: "範囲内の周回数", reverse: "逆回り",
        colors: "星の色", outlineColor: "縁取りの色",
        "group:모양": "形", "group:궤도": "軌道", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "眩晕星星", description: "小像素星星或小鸟在头顶扁平轨道上绕圈，表现被击晕或头晕的状态。后方的星星会从角色背后经过。",
      labels: {
        shape: "形状", "shape.star": "星星", "shape.spark": "闪光", "shape.bird": "小鸟", "shape.mixed": "混合",
        count: "数量", scale: "倍数", outline: "描边", twinkle: "闪烁", seed: "种子",
        width: "轨道宽度（精灵宽度的%）", squash: "轨道扁平度", height: "距头顶高度", offsetX: "水平偏移",
        laps: "范围内圈数", reverse: "反向",
        colors: "星星颜色", outlineColor: "描边颜色",
        "group:모양": "形状", "group:궤도": "轨道", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "暈眩星星", description: "小像素星星或小鳥在頭頂扁平軌道上繞圈，表現被擊暈或頭暈的狀態。後方的星星會從角色背後經過。",
      labels: {
        shape: "形狀", "shape.star": "星星", "shape.spark": "閃光", "shape.bird": "小鳥", "shape.mixed": "混合",
        count: "數量", scale: "倍數", outline: "描邊", twinkle: "閃爍", seed: "種子",
        width: "軌道寬度（精靈寬度的%）", squash: "軌道扁平度", height: "距頭頂高度", offsetX: "水平偏移",
        laps: "範圍內圈數", reverse: "反向",
        colors: "星星顏色", outlineColor: "描邊顏色",
        "group:모양": "形狀", "group:궤도": "軌道", "group:색": "顏色",
      },
    },
    es: {
      name: "Estrellas de mareo", description: "Pequeñas estrellas o pájaros de píxeles giran en una órbita plana sobre la cabeza para mostrar aturdimiento o mareo. Las del fondo pasan por detrás.",
      labels: {
        shape: "Forma", "shape.star": "Estrella", "shape.spark": "Destello", "shape.bird": "Pájaro", "shape.mixed": "Mezcla",
        count: "Cantidad", scale: "Escala", outline: "Contorno", twinkle: "Centelleo", seed: "Semilla",
        width: "Ancho de órbita (% del sprite)", squash: "Achatamiento de órbita", height: "Altura sobre la cabeza", offsetX: "Desplazamiento horizontal",
        laps: "Vueltas por rango", reverse: "Sentido inverso",
        colors: "Colores de estrellas", outlineColor: "Color del contorno",
        "group:모양": "Forma", "group:궤도": "Órbita", "group:색": "Colores",
      },
    },
    fr: {
      name: "Étoiles d'étourdissement", description: "De petites étoiles ou oiseaux en pixels tournent sur une orbite plate au-dessus de la tête pour montrer un personnage sonné. Ceux du fond passent derrière.",
      labels: {
        shape: "Forme", "shape.star": "Étoile", "shape.spark": "Éclat", "shape.bird": "Oiseau", "shape.mixed": "Mélange",
        count: "Nombre", scale: "Échelle", outline: "Contour", twinkle: "Scintillement", seed: "Graine",
        width: "Largeur d'orbite (% du sprite)", squash: "Aplatissement de l'orbite", height: "Hauteur au-dessus de la tête", offsetX: "Décalage horizontal",
        laps: "Tours par plage", reverse: "Sens inverse",
        colors: "Couleurs des étoiles", outlineColor: "Couleur du contour",
        "group:모양": "Forme", "group:궤도": "Orbite", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Schwindelsterne", description: "Kleine Pixelsterne oder Vögel kreisen auf einer flachen Bahn über dem Kopf und zeigen Betäubung oder Schwindel. Die hinteren ziehen hinter der Figur vorbei.",
      labels: {
        shape: "Form", "shape.star": "Stern", "shape.spark": "Funke", "shape.bird": "Vogel", "shape.mixed": "Gemischt",
        count: "Anzahl", scale: "Skalierung", outline: "Kontur", twinkle: "Funkeln", seed: "Seed",
        width: "Bahnbreite (% der Spritebreite)", squash: "Abflachung der Bahn", height: "Höhe über dem Kopf", offsetX: "Horizontaler Versatz",
        laps: "Runden pro Bereich", reverse: "Umgekehrte Richtung",
        colors: "Sternfarben", outlineColor: "Konturfarbe",
        "group:모양": "Form", "group:궤도": "Bahn", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Estrelas de tontura", description: "Pequenas estrelas ou passarinhos de pixel giram numa órbita achatada acima da cabeça para mostrar atordoamento ou tontura. Os do fundo passam por trás.",
      labels: {
        shape: "Forma", "shape.star": "Estrela", "shape.spark": "Brilho", "shape.bird": "Passarinho", "shape.mixed": "Misto",
        count: "Quantidade", scale: "Escala", outline: "Contorno", twinkle: "Cintilar", seed: "Semente",
        width: "Largura da órbita (% do sprite)", squash: "Achatamento da órbita", height: "Altura acima da cabeça", offsetX: "Deslocamento horizontal",
        laps: "Voltas por intervalo", reverse: "Sentido inverso",
        colors: "Cores das estrelas", outlineColor: "Cor do contorno",
        "group:모양": "Forma", "group:궤도": "Órbita", "group:색": "Cores",
      },
    },
    ru: {
      name: "Звёздочки оглушения", description: "Крошечные пиксельные звёзды или птички кружат по плоской орбите над головой, показывая оглушение или головокружение. Дальние проходят за персонажем.",
      labels: {
        shape: "Форма", "shape.star": "Звезда", "shape.spark": "Искра", "shape.bird": "Птичка", "shape.mixed": "Вперемешку",
        count: "Количество", scale: "Масштаб", outline: "Обводка", twinkle: "Мерцание", seed: "Зерно",
        width: "Ширина орбиты (% ширины спрайта)", squash: "Сплющенность орбиты", height: "Высота над головой", offsetX: "Сдвиг по горизонтали",
        laps: "Оборотов за диапазон", reverse: "Обратное направление",
        colors: "Цвета звёзд", outlineColor: "Цвет обводки",
        "group:모양": "Форма", "group:궤도": "Орбита", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Sersemlik yıldızları", description: "Küçük piksel yıldızlar ya da kuşlar başın üstünde yassı bir yörüngede döner ve sersemlemeyi gösterir. Arkadakiler karakterin arkasından geçer.",
      labels: {
        shape: "Şekil", "shape.star": "Yıldız", "shape.spark": "Kıvılcım", "shape.bird": "Kuş", "shape.mixed": "Karışık",
        count: "Sayı", scale: "Ölçek", outline: "Kontur", twinkle: "Parıldama", seed: "Tohum",
        width: "Yörünge genişliği (sprite genişliğinin %)", squash: "Yörünge basıklığı", height: "Başın üstündeki yükseklik", offsetX: "Yatay kaydırma",
        laps: "Aralık başına tur", reverse: "Ters yön",
        colors: "Yıldız renkleri", outlineColor: "Kontur rengi",
        "group:모양": "Şekil", "group:궤도": "Yörünge", "group:색": "Renkler",
      },
    },
    id: {
      name: "Bintang pusing", description: "Bintang atau burung piksel kecil berputar di orbit pipih di atas kepala untuk menunjukkan pingsan atau pusing. Yang di belakang lewat di balik karakter.",
      labels: {
        shape: "Bentuk", "shape.star": "Bintang", "shape.spark": "Kilau", "shape.bird": "Burung", "shape.mixed": "Campuran",
        count: "Jumlah", scale: "Skala", outline: "Garis tepi", twinkle: "Berkelip", seed: "Seed",
        width: "Lebar orbit (% lebar sprite)", squash: "Kepipihan orbit", height: "Tinggi di atas kepala", offsetX: "Geser horizontal",
        laps: "Putaran per rentang", reverse: "Arah terbalik",
        colors: "Warna bintang", outlineColor: "Warna garis tepi",
        "group:모양": "Bentuk", "group:궤도": "Orbit", "group:색": "Warna",
      },
    },
    vi: {
      name: "Sao choáng váng", description: "Những ngôi sao hoặc chú chim pixel nhỏ bay vòng trên quỹ đạo dẹt trên đầu để thể hiện trạng thái choáng. Những cái phía sau đi qua sau nhân vật.",
      labels: {
        shape: "Hình dạng", "shape.star": "Ngôi sao", "shape.spark": "Tia lấp lánh", "shape.bird": "Chim nhỏ", "shape.mixed": "Trộn",
        count: "Số lượng", scale: "Tỉ lệ", outline: "Viền", twinkle: "Lấp lánh", seed: "Hạt giống",
        width: "Độ rộng quỹ đạo (% chiều rộng sprite)", squash: "Độ dẹt quỹ đạo", height: "Độ cao trên đầu", offsetX: "Lệch ngang",
        laps: "Số vòng trong khoảng", reverse: "Đảo chiều",
        colors: "Màu sao", outlineColor: "Màu viền",
        "group:모양": "Hình dạng", "group:궤도": "Quỹ đạo", "group:색": "Màu",
      },
    },
    th: {
      name: "ดาวมึนงง", description: "ดาวหรือนกพิกเซลเล็ก ๆ บินวนเป็นวงรีแบนเหนือหัว แสดงอาการมึนหรือสลบ ดวงที่อยู่ด้านหลังจะผ่านไปหลังตัวละคร",
      labels: {
        shape: "รูปทรง", "shape.star": "ดาว", "shape.spark": "ประกาย", "shape.bird": "นกน้อย", "shape.mixed": "ผสม",
        count: "จำนวน", scale: "ขนาดเท่า", outline: "เส้นขอบ", twinkle: "กะพริบ", seed: "ซีด",
        width: "ความกว้างวงโคจร (% ของความกว้างสไปรต์)", squash: "ความแบนของวงโคจร", height: "ความสูงเหนือหัว", offsetX: "เลื่อนแนวนอน",
        laps: "จำนวนรอบต่อช่วง", reverse: "กลับทิศทาง",
        colors: "สีดาว", outlineColor: "สีเส้นขอบ",
        "group:모양": "รูปทรง", "group:궤도": "วงโคจร", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "knight",
  previewFrames: 12,
  settings: [
    { key: "shape", label: "모양", type: "choice", default: "star", group: "모양",
      choices: [{ value: "star", label: "별" }, { value: "spark", label: "반짝이" }, { value: "bird", label: "작은 새" }, { value: "mixed", label: "섞기" }] },
    { key: "count", label: "개수", type: "int", min: 2, max: 8, default: 3, group: "모양" },
    { key: "scale", label: "배율", type: "int", min: 1, max: 2, default: 1, group: "모양" },
    { key: "outline", label: "외곽선", type: "bool", default: true, group: "모양" },
    { key: "twinkle", label: "반짝임", type: "bool", default: true, group: "모양" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "모양", when: { shape: "mixed" } },
    { key: "width", label: "궤도 폭(그림 폭의 %)", type: "int", min: 40, max: 200, default: 100, group: "궤도" },
    { key: "squash", label: "궤도 납작함", type: "number", min: 0.15, max: 1, step: 0.05, default: 0.35, group: "궤도" },
    { key: "height", label: "머리 위 높이", type: "int", min: -4, max: 16, default: 1, group: "궤도" },
    { key: "offsetX", label: "가로 위치", type: "int", min: -16, max: 16, default: 0, group: "궤도" },
    { key: "laps", label: "범위 동안 도는 바퀴 수", type: "int", min: 1, max: 4, default: 1, group: "궤도" },
    { key: "reverse", label: "반대로 돌기", type: "bool", default: false, group: "궤도" },
    { key: "colors", label: "별 색", type: "colorList", min: 1, max: 8, default: ["#ffe14a", "#ffffff", "#ffa53a"], group: "색" },
    { key: "outlineColor", label: "외곽선 색", type: "color", default: "#2b1d3a", group: "색" },
  ],
  padding(s, w) {
    const sc = s.scale;
    const rx = Math.max(2, w * s.width / 200);
    const ry = rx * s.squash;
    const top = Math.max(0, Math.ceil(s.height + ry + 2.5 * sc + 2));
    const side = Math.max(0, Math.ceil(rx + 3 * sc + 2 + Math.abs(s.offsetX) - w / 2));
    return [side, top, side, 0];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    // 보이는 픽셀의 범위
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
    // 머리 가운데: 위쪽 40% 행에 있는 픽셀의 평균 x(칼·깃털 같은 가는 장식에 덜 끌린다)
    const headRows = Math.max(2, Math.round(bh * 0.4));
    let sum = 0, cnt = 0;
    for (let y = top; y < top + headRows; y++) {
      for (let x = left; x <= right; x++) {
        if (d[(y * w + x) * 4 + 3] > 0) { sum += x; cnt++; }
      }
    }
    const hx = sum / cnt + 0.5 + s.offsetX;
    const src = d.slice();

    const sc = s.scale;
    const rx = Math.max(2, bw * s.width / 200);
    const ry = rx * s.squash;
    const cy = top - s.height;
    const n = s.count;
    const nc = s.colors.length;
    if (nc < 1) return;
    const kind = s.shape === "star" ? 0 : s.shape === "spark" ? 1 : s.shape === "bird" ? 2 : 3;
    const outline = s.outline, twinkle = s.twinkle;
    const dir = s.reverse ? -1 : 1;
    const laps = s.laps;

    const bit = (g, gx, gy) => (gx < 0 || gy < 0 || gx >= GL[g] || gy >= GL[g + 1]) ? 0 : (GL[g + 2 + gy] >> (GL[g] - 1 - gx)) & 1;
    const dbit = (g, gx, gy) => (GD[g + 2 + gy] >> (GL[g] - 1 - gx)) & 1;
    const abit = (g, gx, gy) => (GA[g + 2 + gy] >> (GL[g] - 1 - gx)) & 1;
    const sbit = (g, ox, oy, flip) => {
      let gx = Math.floor(ox / sc);
      if (flip) gx = GL[g] - 1 - gx;
      return bit(g, gx, Math.floor(oy / sc));
    };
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
    // 글리프 하나: 칠하기 + 1px 외곽선(4방향). dim = 밝기 배수, core = 가운데 흰 반짝임
    const stamp = (g, cxp, cyp, flip, ci, dim, core, behind) => {
      const W = GL[g] * sc, H = GL[g + 1] * sc;
      const x0 = Math.round(cxp - W / 2), y0 = Math.round(cyp - H / 2);
      const mx = Math.floor(GL[g] / 2), my = Math.floor(GL[g + 1] / 2);
      for (let oy = -1; oy <= H; oy++) {
        const y = y0 + oy;
        if (y < 0 || y >= h) continue;
        for (let ox = -1; ox <= W; ox++) {
          const x = x0 + ox;
          if (x < 0 || x >= w) continue;
          if (sbit(g, ox, oy, flip)) {
            let gx = Math.floor(ox / sc);
            if (flip) gx = GL[g] - 1 - gx;
            const gy = Math.floor(oy / sc);
            if (dbit(g, gx, gy)) {
              const c = ctx.color("outlineColor", x, y);
              put(x, y, c.r, c.g, c.b, c.a, behind);
            } else if (abit(g, gx, gy)) {
              put(x, y, Math.round(255 * dim), Math.round(150 * dim), Math.round(40 * dim), 255, behind);
            } else {
              const c = ctx.colorAt("colors", ci, x, y);
              let r = c.r * dim, gg = c.g * dim, b = c.b * dim;
              if (core && gx === mx && gy === my) {
                r = r + (255 - r) * 0.85; gg = gg + (255 - gg) * 0.85; b = b + (255 - b) * 0.85;
              }
              put(x, y, Math.round(r), Math.round(gg), Math.round(b), c.a, behind);
            }
          } else if (outline && (sbit(g, ox - 1, oy, flip) || sbit(g, ox + 1, oy, flip) || sbit(g, ox, oy - 1, flip) || sbit(g, ox, oy + 1, flip))) {
            // 뒤쪽 작은 별의 외곽선은 반투명(멀리 있는 느낌, 작은 별이 테두리에 묻히지 않게)
            const c = ctx.color("outlineColor", x, y);
            put(x, y, c.r, c.g, c.b, behind ? Math.round(c.a * 0.5) : c.a, behind);
          }
        }
      }
    };

    // 뒤쪽(먼 쪽) 먼저, 그다음 앞쪽
    for (let pass = 0; pass < 2; pass++) {
      for (let i = 0; i < n; i++) {
        const th = 2 * Math.PI * (dir * laps * ctx.progress + i / n);
        const sn = Math.sin(th);
        const near = sn >= 0;
        if ((pass === 1) !== near) continue;
        let k = kind;
        if (kind === 3) k = Math.floor(ctx.hash(i, 0, s.seed, 1) * 3) % 3;
        const px = hx + rx * Math.cos(th);
        const py = cy + ry * sn;
        // 새는 도는 쪽을 본다: 앞쪽에서 오른쪽(+x)으로 갈 때 dir > 0이면 sin' 부호
        const movingRight = -Math.sin(th) * dir > 0;
        let g = k * 2 * SLOT + (near ? 0 : SLOT);
        // 새 날갯짓: 앞쪽 새는 한 바퀴에 네 번 날개를 친다
        if (k === 2 && near && ((Math.floor(th / (2 * Math.PI) * 8) % 2) + 2) % 2 === 1) g = 6 * SLOT;
        const tw = twinkle && k !== 2 && Math.sin(2 * Math.PI * (2 * laps * ctx.progress + ctx.hash(i, 1, 7, 2))) > 0.55;
        stamp(g, px, py, !movingRight, i % nc, near ? 1 : 0.82, tw, !near);
      }
    }
  },
});
