// 속도선: 움직이는 방향의 반대쪽 가장자리에서 줄(또는 칸)마다 곧은 선을 뒤로 긋는다. 선은 시드·프레임 칸마다 길이가 바뀌어 깜빡이고,
// 그림 가까이는 진하고 끝은 디더링으로 흐려진다. 실루엣 1픽셀 번짐과 앞으로 기울기를 더할 수 있다.
effect({
  name: "속도선",
  language: "ko",
  description: "움직이는 반대쪽 가장자리에서 뒤로 곧은 속도선이 뻗어 나가며 프레임마다 길이가 바뀌어 깜빡입니다. 달리기·돌진·낙하 같은 빠른 움직임에 씁니다.",
  tags: ["speed", "motion", "lines", "dash", "running", "anime"],
  translations: {
    en: {
      name: "Speed lines",
      description: "Straight speed lines stream back from the trailing edge and flicker as their lengths change every frame. For running, dashing, falling and other fast moves.",
      labels: {
        direction: "Motion direction", "direction.right": "Right", "direction.left": "Left", "direction.up": "Up", "direction.down": "Down",
        density: "Density (%)", length: "Length", variance: "Length variation (%)", flicker: "Flicker (changes per range)",
        source: "Line color", "source.sprite": "From the image edge", "source.color": "Set color",
        smear: "Edge smear", lean: "Forward lean (left/right)", color: "Color", seed: "Seed",
        "group:움직임": "Motion", "group:선": "Lines", "group:색": "Colors",
      },
    },
    ja: {
      name: "スピード線", description: "動く向きと反対側の縁から後ろへまっすぐなスピード線が伸び、毎フレーム長さが変わってちらつきます。走り・突進・落下など速い動きに。",
      labels: {
        direction: "動く向き", "direction.right": "右", "direction.left": "左", "direction.up": "上", "direction.down": "下",
        density: "密度（%）", length: "長さ", variance: "長さのばらつき（%）", flicker: "ちらつき（範囲内の変化回数）",
        source: "線の色", "source.sprite": "画像の縁の色", "source.color": "指定色",
        smear: "縁のにじみ", lean: "前傾（左右のみ）", color: "色", seed: "シード",
        "group:움직임": "動き", "group:선": "線", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "速度线", description: "从运动方向反侧的边缘向后拉出笔直的速度线，每帧长度变化而闪动。用于奔跑、冲刺、坠落等快速动作。",
      labels: {
        direction: "运动方向", "direction.right": "右", "direction.left": "左", "direction.up": "上", "direction.down": "下",
        density: "密度（%）", length: "长度", variance: "长度变化（%）", flicker: "闪动（范围内变化次数）",
        source: "线条颜色", "source.sprite": "取图像边缘颜色", "source.color": "指定颜色",
        smear: "边缘拖影", lean: "前倾（仅左右）", color: "颜色", seed: "随机种子",
        "group:움직임": "运动", "group:선": "线条", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "速度線", description: "從運動方向反側的邊緣向後拉出筆直的速度線，每格長度變化而閃動。用於奔跑、衝刺、墜落等快速動作。",
      labels: {
        direction: "運動方向", "direction.right": "右", "direction.left": "左", "direction.up": "上", "direction.down": "下",
        density: "密度（%）", length: "長度", variance: "長度變化（%）", flicker: "閃動（範圍內變化次數）",
        source: "線條顏色", "source.sprite": "取圖像邊緣顏色", "source.color": "指定顏色",
        smear: "邊緣拖影", lean: "前傾（僅左右）", color: "顏色", seed: "種子",
        "group:움직임": "動態", "group:선": "線條", "group:색": "顏色",
      },
    },
    es: {
      name: "Líneas de velocidad", description: "Líneas rectas de velocidad salen hacia atrás desde el borde trasero y parpadean porque su largo cambia en cada frame. Para correr, embestir, caer y otros movimientos rápidos.",
      labels: {
        direction: "Dirección del movimiento", "direction.right": "Derecha", "direction.left": "Izquierda", "direction.up": "Arriba", "direction.down": "Abajo",
        density: "Densidad (%)", length: "Longitud", variance: "Variación de longitud (%)", flicker: "Parpadeo (cambios por rango)",
        source: "Color de las líneas", "source.sprite": "Del borde de la imagen", "source.color": "Color fijo",
        smear: "Estela del borde", lean: "Inclinación hacia delante (izq./der.)", color: "Color", seed: "Semilla",
        "group:움직임": "Movimiento", "group:선": "Líneas", "group:색": "Colores",
      },
    },
    fr: {
      name: "Lignes de vitesse", description: "Des lignes de vitesse droites filent vers l'arrière depuis le bord arrière et scintillent, leur longueur changeant à chaque frame. Pour courses, charges, chutes et mouvements rapides.",
      labels: {
        direction: "Sens du mouvement", "direction.right": "Droite", "direction.left": "Gauche", "direction.up": "Haut", "direction.down": "Bas",
        density: "Densité (%)", length: "Longueur", variance: "Variation de longueur (%)", flicker: "Scintillement (changements par plage)",
        source: "Couleur des lignes", "source.sprite": "Bord de l'image", "source.color": "Couleur choisie",
        smear: "Traînée du bord", lean: "Inclinaison avant (gauche/droite)", color: "Couleur", seed: "Graine",
        "group:움직임": "Mouvement", "group:선": "Lignes", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Speedlines", description: "Gerade Speedlines ziehen von der hinteren Kante nach hinten und flackern, weil sich ihre Länge jedes Frame ändert. Für Laufen, Sprinten, Fallen und andere schnelle Bewegungen.",
      labels: {
        direction: "Bewegungsrichtung", "direction.right": "Rechts", "direction.left": "Links", "direction.up": "Oben", "direction.down": "Unten",
        density: "Dichte (%)", length: "Länge", variance: "Längenvariation (%)", flicker: "Flackern (Wechsel pro Bereich)",
        source: "Linienfarbe", "source.sprite": "Vom Bildrand", "source.color": "Feste Farbe",
        smear: "Kantenschmiere", lean: "Vorlage (nur links/rechts)", color: "Farbe", seed: "Seed",
        "group:움직임": "Bewegung", "group:선": "Linien", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Linhas de velocidade", description: "Linhas retas de velocidade saem para trás a partir da borda traseira e piscam porque o comprimento muda a cada quadro. Para correr, investir, cair e outros movimentos rápidos.",
      labels: {
        direction: "Direção do movimento", "direction.right": "Direita", "direction.left": "Esquerda", "direction.up": "Cima", "direction.down": "Baixo",
        density: "Densidade (%)", length: "Comprimento", variance: "Variação do comprimento (%)", flicker: "Piscar (mudanças por intervalo)",
        source: "Cor das linhas", "source.sprite": "Da borda da imagem", "source.color": "Cor definida",
        smear: "Rastro da borda", lean: "Inclinação para frente (esq./dir.)", color: "Cor", seed: "Semente",
        "group:움직임": "Movimento", "group:선": "Linhas", "group:색": "Cores",
      },
    },
    ru: {
      name: "Линии скорости", description: "От заднего края назад тянутся прямые линии скорости и мерцают, меняя длину каждый кадр. Для бега, рывков, падений и других быстрых движений.",
      labels: {
        direction: "Направление движения", "direction.right": "Вправо", "direction.left": "Влево", "direction.up": "Вверх", "direction.down": "Вниз",
        density: "Плотность (%)", length: "Длина", variance: "Разброс длины (%)", flicker: "Мерцание (смен за диапазон)",
        source: "Цвет линий", "source.sprite": "С края изображения", "source.color": "Заданный цвет",
        smear: "Смаз края", lean: "Наклон вперёд (влево/вправо)", color: "Цвет", seed: "Зерно",
        "group:움직임": "Движение", "group:선": "Линии", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Hız çizgileri", description: "Arka kenardan geriye düz hız çizgileri uzanır ve uzunlukları her karede değiştiği için titreşir. Koşma, atılma, düşme gibi hızlı hareketler için.",
      labels: {
        direction: "Hareket yönü", "direction.right": "Sağ", "direction.left": "Sol", "direction.up": "Yukarı", "direction.down": "Aşağı",
        density: "Yoğunluk (%)", length: "Uzunluk", variance: "Uzunluk değişimi (%)", flicker: "Titreşim (aralıktaki değişim)",
        source: "Çizgi rengi", "source.sprite": "Resim kenarından", "source.color": "Belirlenen renk",
        smear: "Kenar bulanıklığı", lean: "Öne eğilme (sağ/sol)", color: "Renk", seed: "Tohum",
        "group:움직임": "Hareket", "group:선": "Çizgiler", "group:색": "Renkler",
      },
    },
    id: {
      name: "Garis kecepatan", description: "Garis kecepatan lurus memanjang ke belakang dari tepi belakang dan berkedip karena panjangnya berubah tiap frame. Untuk berlari, menerjang, jatuh, dan gerakan cepat lain.",
      labels: {
        direction: "Arah gerak", "direction.right": "Kanan", "direction.left": "Kiri", "direction.up": "Atas", "direction.down": "Bawah",
        density: "Kepadatan (%)", length: "Panjang", variance: "Variasi panjang (%)", flicker: "Kedip (perubahan per rentang)",
        source: "Warna garis", "source.sprite": "Dari tepi gambar", "source.color": "Warna pilihan",
        smear: "Jejak tepi", lean: "Condong ke depan (kiri/kanan)", color: "Warna", seed: "Seed",
        "group:움직임": "Gerakan", "group:선": "Garis", "group:색": "Warna",
      },
    },
    vi: {
      name: "Vệt tốc độ", description: "Các vệt tốc độ thẳng kéo về phía sau từ mép sau và nhấp nháy vì độ dài đổi mỗi khung hình. Dùng cho chạy, lao tới, rơi và các chuyển động nhanh khác.",
      labels: {
        direction: "Hướng chuyển động", "direction.right": "Phải", "direction.left": "Trái", "direction.up": "Lên", "direction.down": "Xuống",
        density: "Mật độ (%)", length: "Độ dài", variance: "Độ dao động độ dài (%)", flicker: "Nhấp nháy (số lần đổi trong khoảng)",
        source: "Màu vệt", "source.sprite": "Lấy từ mép hình", "source.color": "Màu chọn",
        smear: "Nhòe mép", lean: "Nghiêng về trước (trái/phải)", color: "Màu", seed: "Hạt giống",
        "group:움직임": "Chuyển động", "group:선": "Vệt", "group:색": "Màu",
      },
    },
    th: {
      name: "เส้นความเร็ว", description: "เส้นความเร็วตรงๆ ลากไปข้างหลังจากขอบด้านหลัง และกะพริบเพราะความยาวเปลี่ยนทุกเฟรม ใช้กับการวิ่ง พุ่งชน ตกลง และท่าเร็วอื่นๆ",
      labels: {
        direction: "ทิศการเคลื่อนที่", "direction.right": "ขวา", "direction.left": "ซ้าย", "direction.up": "ขึ้น", "direction.down": "ลง",
        density: "ความหนาแน่น (%)", length: "ความยาว", variance: "ความต่างของความยาว (%)", flicker: "การกะพริบ (ครั้งที่เปลี่ยนต่อช่วง)",
        source: "สีเส้น", "source.sprite": "จากขอบภาพ", "source.color": "สีที่กำหนด",
        smear: "รอยเบลอขอบ", lean: "เอนไปข้างหน้า (ซ้าย/ขวา)", color: "สี", seed: "ซีด",
        "group:움직임": "การเคลื่อนไหว", "group:선": "เส้น", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "ninja",
  previewFrames: 8,
  settings: [
    { key: "direction", label: "움직이는 방향", type: "choice", default: "right", group: "움직임",
      choices: [{ value: "right", label: "오른쪽" }, { value: "left", label: "왼쪽" }, { value: "up", label: "위" }, { value: "down", label: "아래" }] },
    { key: "flicker", label: "깜빡임(범위 동안 바뀌는 번 수)", type: "int", min: 1, max: 32, default: 8, group: "움직임" },
    { key: "lean", label: "앞으로 기울기(좌우일 때)", type: "int", min: 0, max: 3, default: 1, group: "움직임", when: { direction: ["right", "left"] } },
    { key: "density", label: "빽빽함(%)", type: "int", min: 10, max: 100, default: 60, group: "선" },
    { key: "length", label: "길이", type: "int", min: 2, max: 48, default: 10, group: "선" },
    { key: "variance", label: "길이 차이(%)", type: "int", min: 0, max: 100, default: 65, group: "선" },
    { key: "smear", label: "가장자리 번짐", type: "bool", default: true, group: "선" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "선" },
    { key: "source", label: "선 색", type: "choice", default: "sprite", group: "색",
      choices: [{ value: "sprite", label: "그림 가장자리 색" }, { value: "color", label: "지정한 색" }] },
    { key: "color", label: "색", type: "color", default: "#ffffff", group: "색", when: { source: "color" } },
  ],
  // 뒤쪽으로 선 길이 + 번짐 1칸, 앞쪽으로 기울기만큼
  padding(s) {
    const back = s.length + 1;
    const lean = s.direction === "right" || s.direction === "left" ? s.lean : 0;
    if (s.direction === "right") return [back, 0, lean, 0];
    if (s.direction === "left") return [lean, 0, back, 0];
    if (s.direction === "up") return [0, 0, 0, back];
    return [0, back, 0, 0];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const dir = s.direction === "left" ? 1 : s.direction === "up" ? 2 : s.direction === "down" ? 3 : 0;
    const horiz = dir <= 1;
    // 선이 뻗는 쪽(뒤쪽): 오른쪽·아래로 움직이면 좌표가 작아지는 쪽
    const back = dir === 0 || dir === 3 ? -1 : 1;
    const fromColor = s.source === "color";

    // 앞으로 기울기: 아래(발)는 그대로 두고 위로 갈수록 움직이는 쪽으로 최대 lean칸 민다
    const lean = horiz ? s.lean : 0;
    if (lean > 0) {
      const src = img.data.slice();
      let top = h, bottom = -1;
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) if (src[(y * w + x) * 4 + 3] > 0) { if (y < top) top = y; bottom = y; break; }
      }
      const span = Math.max(1, bottom - top);
      for (let y = 0; y < h; y++) {
        const shift = Math.round(lean * (bottom - y) / span) * -back;
        if (shift === 0) continue;
        for (let x = 0; x < w; x++) {
          const sx = x - shift;
          const i = (y * w + x) * 4;
          if (sx < 0 || sx >= w) { d[i] = 0; d[i + 1] = 0; d[i + 2] = 0; d[i + 3] = 0; continue; }
          const j = (y * w + sx) * 4;
          d[i] = src[j]; d[i + 1] = src[j + 1]; d[i + 2] = src[j + 2]; d[i + 3] = src[j + 3];
        }
      }
    }

    // 줄(가로) 또는 칸(세로): v = 줄 번호, u = 선을 따라가는 좌표
    const lanes = horiz ? h : w, along = horiz ? w : h;
    const pix = (u, v) => (horiz ? v * w + u : u * w + v) * 4;
    const steps = Math.max(1, s.flicker);
    const slot = Math.floor(Math.min(Math.max(ctx.progress, 0), 1) * steps) % steps;
    const density = s.density / 100, variance = s.variance / 100;
    const base = img.data.slice();

    // 가장자리 번짐: 뒤쪽 가장자리 바로 바깥 1칸에 가장자리 색을 체크 무늬로
    if (s.smear) {
      for (let v = 0; v < lanes; v++) {
        for (let u = 0; u < along; u++) {
          const un = u - back;
          if (un < 0 || un >= along) continue;
          const i = pix(u, v), j = pix(un, v);
          if (base[i + 3] !== 0 || base[j + 3] === 0) continue;
          const x = horiz ? u : v, y = horiz ? v : u;
          if (((x + y + slot) & 1) !== 0) continue;
          d[i] = base[j]; d[i + 1] = base[j + 1]; d[i + 2] = base[j + 2]; d[i + 3] = base[j + 3];
        }
      }
    }

    let prev = false;
    for (let v = 0; v < lanes; v++) {
      // 뒤쪽에서 처음 만나는 보이는 픽셀 = 가장자리
      let edge = -1;
      if (back < 0) { for (let u = 0; u < along; u++) if (base[pix(u, v) + 3] > 0) { edge = u; break; } }
      else { for (let u = along - 1; u >= 0; u--) if (base[pix(u, v) + 3] > 0) { edge = u; break; } }
      if (edge < 0) { prev = false; continue; }
      // 바로 옆 줄과 붙지 않게 한 줄 띄우고, 줄마다 프레임 칸마다 있고 없음·길이가 바뀐다
      const on = !prev && ctx.hash(v, slot, s.seed, 0) < density;
      prev = on;
      if (!on) continue;
      const len = Math.max(1, Math.round(s.length * (1 - variance * ctx.hash(v, slot, s.seed, 1))));
      const gap = ctx.hash(v, slot, s.seed, 2) < 0.3 ? 1 : 0;
      // 가장자리가 어두운 외곽선이면 한 칸 안쪽(몸통) 색을 쓴다
      let e = pix(edge, v);
      const inner = edge - back;
      if (inner >= 0 && inner < along) {
        const n = pix(inner, v);
        if (base[n + 3] > 0 && base[e] * 0.3 + base[e + 1] * 0.59 + base[e + 2] * 0.11 < 80
          && base[n] * 0.3 + base[n + 1] * 0.59 + base[n + 2] * 0.11 >= 80) e = n;
      }
      const er = base[e], eg = base[e + 1], eb = base[e + 2];
      for (let k = 1 + gap; k <= len + gap; k++) {
        const u = edge + back * k;
        if (u < 0 || u >= along) break;
        const i = pix(u, v);
        if (base[i + 3] !== 0) continue;
        const x = horiz ? u : v, y = horiz ? v : u;
        // 가까이는 꽉 차게, 끝쪽 절반은 점점 성기게(규칙 디더링)
        const t = (k - gap) / (len + 1);
        if (t > 0.45 && ctx.bayer4(x, y) >= 16 * (1 - (t - 0.45) / 0.55)) continue;
        let r = er, g = eg, b = eb, a = 255;
        if (fromColor) {
          const c = ctx.color("color", x, y);
          r = c.r; g = c.g; b = c.b; a = c.a;
        }
        // 그림에 붙은 첫 칸들은 조금 밝게
        const lift = t < 0.3 ? 0.35 * (1 - t / 0.3) : 0;
        d[i] = Math.round(r + (255 - r) * lift);
        d[i + 1] = Math.round(g + (255 - g) * lift);
        d[i + 2] = Math.round(b + (255 - b) * lift);
        d[i + 3] = a;
      }
    }
  },
});
