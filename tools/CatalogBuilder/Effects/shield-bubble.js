// 보호막: 그림을 감싸는 반투명 방패 거품. 육각 무늬에 빛 물결이 지나가고, 가장자리가 밝게 빛나며, 반사광이 돌고, 맞은 자리에서 물결 고리가 퍼진다.
effect({
  name: "보호막",
  language: "ko",
  description: "그림을 반투명 보호막 거품으로 감쌉니다. 육각 무늬에 빛이 흐르고 테두리가 빛나며 반사광이 돌고, 맞은 자리에서 물결이 퍼집니다. 방어·무적·버프 표시에 씁니다.",
  tags: ["shield", "bubble", "barrier", "buff", "hexagon"],
  translations: {
    en: {
      name: "Shield bubble",
      description: "Wraps the image in a translucent shield bubble with shimmering hex cells, a glowing rim, a circling highlight and hit ripples. For defense, invincibility and buffs.",
      labels: {
        shape: "Shape", "shape.circle": "Circle", "shape.ellipse": "Ellipse (fit to image)",
        margin: "Margin", fillOpacity: "Fill opacity", hex: "Hex pattern", hexSize: "Hex cell size",
        rimWidth: "Rim width", highlightSpeed: "Highlight speed (laps per range)",
        ripple: "Hit ripples", rippleAngle: "Hit angle",
        main: "Main color", rim: "Rim light",
        "group:모양": "Shape", "group:무늬": "Pattern", "group:움직임": "Motion", "group:색": "Colors",
      },
    },
    ja: {
      name: "シールド", description: "画像を半透明のシールドの泡で包みます。六角模様に光が流れ、縁が輝き、反射光が回り、当たった所から波紋が広がります。防御・無敵・バフ表示に。",
      labels: {
        shape: "形", "shape.circle": "円", "shape.ellipse": "楕円（画像に合わせる）",
        margin: "余白", fillOpacity: "塗りの不透明度", hex: "六角模様", hexSize: "六角の大きさ",
        rimWidth: "縁の太さ", highlightSpeed: "反射光の速さ（範囲内の周回数）",
        ripple: "被弾の波紋", rippleAngle: "被弾の角度",
        main: "メインの色", rim: "縁の光",
        "group:모양": "形", "group:무늬": "模様", "group:움직임": "動き", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "护盾", description: "用半透明护盾气泡包住图像：六边形纹路上有光流动，边缘发光，高光环绕旋转，受击处扩散出波纹。用于防御、无敌和增益状态。",
      labels: {
        shape: "形状", "shape.circle": "圆形", "shape.ellipse": "椭圆（贴合图像）",
        margin: "边距", fillOpacity: "填充不透明度", hex: "六边形纹路", hexSize: "六边形大小",
        rimWidth: "边缘宽度", highlightSpeed: "高光速度（范围内圈数）",
        ripple: "受击波纹", rippleAngle: "受击角度",
        main: "主色", rim: "边缘光",
        "group:모양": "形状", "group:무늬": "纹路", "group:움직임": "运动", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "護盾", description: "用半透明護盾氣泡包住圖像：六角形紋路上有光流動，邊緣發光，高光環繞旋轉，受擊處擴散出波紋。用於防禦、無敵與增益狀態。",
      labels: {
        shape: "形狀", "shape.circle": "圓形", "shape.ellipse": "橢圓（貼合圖像）",
        margin: "邊距", fillOpacity: "填充不透明度", hex: "六角形紋路", hexSize: "六角形大小",
        rimWidth: "邊緣寬度", highlightSpeed: "高光速度（範圍內圈數）",
        ripple: "受擊波紋", rippleAngle: "受擊角度",
        main: "主色", rim: "邊緣光",
        "group:모양": "形狀", "group:무늬": "紋路", "group:움직임": "動態", "group:색": "顏色",
      },
    },
    es: {
      name: "Burbuja escudo", description: "Envuelve la imagen en una burbuja de escudo translúcida con celdas hexagonales brillantes, borde luminoso, reflejo giratorio y ondas de impacto. Para defensa, invencibilidad y mejoras.",
      labels: {
        shape: "Forma", "shape.circle": "Círculo", "shape.ellipse": "Elipse (ajustada a la imagen)",
        margin: "Margen", fillOpacity: "Opacidad del relleno", hex: "Patrón hexagonal", hexSize: "Tamaño de celda",
        rimWidth: "Ancho del borde", highlightSpeed: "Velocidad del reflejo (vueltas por rango)",
        ripple: "Ondas de impacto", rippleAngle: "Ángulo del impacto",
        main: "Color principal", rim: "Luz del borde",
        "group:모양": "Forma", "group:무늬": "Patrón", "group:움직임": "Movimiento", "group:색": "Colores",
      },
    },
    fr: {
      name: "Bulle bouclier", description: "Enveloppe l'image d'une bulle bouclier translucide : cellules hexagonales scintillantes, bord lumineux, reflet tournant et ondes d'impact. Pour la défense, l'invincibilité et les bonus.",
      labels: {
        shape: "Forme", "shape.circle": "Cercle", "shape.ellipse": "Ellipse (ajustée à l'image)",
        margin: "Marge", fillOpacity: "Opacité du remplissage", hex: "Motif hexagonal", hexSize: "Taille des cellules",
        rimWidth: "Largeur du bord", highlightSpeed: "Vitesse du reflet (tours par plage)",
        ripple: "Ondes d'impact", rippleAngle: "Angle d'impact",
        main: "Couleur principale", rim: "Lumière du bord",
        "group:모양": "Forme", "group:무늬": "Motif", "group:움직임": "Mouvement", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Schildblase", description: "Hüllt das Bild in eine durchscheinende Schildblase mit schimmernden Sechseckzellen, leuchtendem Rand, kreisendem Glanzlicht und Trefferwellen. Für Abwehr, Unverwundbarkeit und Buffs.",
      labels: {
        shape: "Form", "shape.circle": "Kreis", "shape.ellipse": "Ellipse (ans Bild angepasst)",
        margin: "Abstand", fillOpacity: "Deckkraft der Füllung", hex: "Sechseckmuster", hexSize: "Zellgröße",
        rimWidth: "Randbreite", highlightSpeed: "Glanzlicht-Tempo (Runden pro Bereich)",
        ripple: "Trefferwellen", rippleAngle: "Trefferwinkel",
        main: "Hauptfarbe", rim: "Randlicht",
        "group:모양": "Form", "group:무늬": "Muster", "group:움직임": "Bewegung", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Bolha de escudo", description: "Envolve a imagem numa bolha de escudo translúcida com células hexagonais cintilantes, borda brilhante, reflexo girando e ondas de impacto. Para defesa, invencibilidade e buffs.",
      labels: {
        shape: "Forma", "shape.circle": "Círculo", "shape.ellipse": "Elipse (ajustada à imagem)",
        margin: "Margem", fillOpacity: "Opacidade do preenchimento", hex: "Padrão hexagonal", hexSize: "Tamanho da célula",
        rimWidth: "Largura da borda", highlightSpeed: "Velocidade do reflexo (voltas por intervalo)",
        ripple: "Ondas de impacto", rippleAngle: "Ângulo do impacto",
        main: "Cor principal", rim: "Luz da borda",
        "group:모양": "Forma", "group:무늬": "Padrão", "group:움직임": "Movimento", "group:색": "Cores",
      },
    },
    ru: {
      name: "Защитный пузырь", description: "Окружает изображение полупрозрачным защитным пузырём: мерцающие шестиугольники, светящийся край, бегущий блик и волны от ударов. Для защиты, неуязвимости и баффов.",
      labels: {
        shape: "Форма", "shape.circle": "Круг", "shape.ellipse": "Эллипс (по изображению)",
        margin: "Отступ", fillOpacity: "Непрозрачность заливки", hex: "Шестиугольный узор", hexSize: "Размер ячейки",
        rimWidth: "Ширина края", highlightSpeed: "Скорость блика (кругов за диапазон)",
        ripple: "Волны от ударов", rippleAngle: "Угол удара",
        main: "Основной цвет", rim: "Свет края",
        "group:모양": "Форма", "group:무늬": "Узор", "group:움직임": "Движение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Kalkan balonu", description: "Resmi yarı saydam bir kalkan balonuyla sarar: parıldayan altıgen hücreler, parlayan kenar, dönen yansıma ve darbe dalgaları. Savunma, dokunulmazlık ve güçlendirmeler için.",
      labels: {
        shape: "Şekil", "shape.circle": "Daire", "shape.ellipse": "Elips (resme uygun)",
        margin: "Boşluk", fillOpacity: "Dolgu opaklığı", hex: "Altıgen desen", hexSize: "Hücre boyutu",
        rimWidth: "Kenar genişliği", highlightSpeed: "Yansıma hızı (aralıktaki tur)",
        ripple: "Darbe dalgaları", rippleAngle: "Darbe açısı",
        main: "Ana renk", rim: "Kenar ışığı",
        "group:모양": "Şekil", "group:무늬": "Desen", "group:움직임": "Hareket", "group:색": "Renkler",
      },
    },
    id: {
      name: "Gelembung perisai", description: "Membungkus gambar dengan gelembung perisai tembus pandang: sel heksagon berkilau, tepi bercahaya, kilau yang berputar, dan riak benturan. Untuk pertahanan, kebal, dan buff.",
      labels: {
        shape: "Bentuk", "shape.circle": "Lingkaran", "shape.ellipse": "Elips (sesuai gambar)",
        margin: "Jarak tepi", fillOpacity: "Opasitas isian", hex: "Pola heksagon", hexSize: "Ukuran sel",
        rimWidth: "Lebar tepi", highlightSpeed: "Kecepatan kilau (putaran per rentang)",
        ripple: "Riak benturan", rippleAngle: "Sudut benturan",
        main: "Warna utama", rim: "Cahaya tepi",
        "group:모양": "Bentuk", "group:무늬": "Pola", "group:움직임": "Gerakan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Bong bóng khiên", description: "Bao hình trong bong bóng khiên trong mờ với ô lục giác lấp lánh, viền phát sáng, vệt sáng xoay quanh và gợn sóng khi trúng đòn. Dùng cho phòng thủ, bất tử và buff.",
      labels: {
        shape: "Hình dạng", "shape.circle": "Tròn", "shape.ellipse": "Elip (vừa với hình)",
        margin: "Khoảng cách", fillOpacity: "Độ đục phần tô", hex: "Họa tiết lục giác", hexSize: "Kích thước ô",
        rimWidth: "Độ rộng viền", highlightSpeed: "Tốc độ vệt sáng (số vòng trong khoảng)",
        ripple: "Gợn sóng trúng đòn", rippleAngle: "Góc trúng đòn",
        main: "Màu chính", rim: "Ánh sáng viền",
        "group:모양": "Hình dạng", "group:무늬": "Họa tiết", "group:움직임": "Chuyển động", "group:색": "Màu",
      },
    },
    th: {
      name: "โล่ฟองพลัง", description: "ห่อภาพด้วยฟองโล่โปร่งแสง มีช่องหกเหลี่ยมระยิบระยับ ขอบเรืองแสง แสงสะท้อนหมุนรอบ และระลอกคลื่นเมื่อถูกโจมตี ใช้แสดงการป้องกัน อมตะ และบัฟ",
      labels: {
        shape: "รูปทรง", "shape.circle": "วงกลม", "shape.ellipse": "วงรี (พอดีกับภาพ)",
        margin: "ระยะขอบ", fillOpacity: "ความทึบของพื้น", hex: "ลายหกเหลี่ยม", hexSize: "ขนาดช่อง",
        rimWidth: "ความกว้างขอบ", highlightSpeed: "ความเร็วแสงสะท้อน (รอบต่อช่วง)",
        ripple: "ระลอกเมื่อถูกโจมตี", rippleAngle: "มุมที่ถูกโจมตี",
        main: "สีหลัก", rim: "แสงขอบ",
        "group:모양": "รูปทรง", "group:무늬": "ลวดลาย", "group:움직임": "การเคลื่อนไหว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "knight",
  previewFrames: 12,
  settings: [
    { key: "shape", label: "모양", type: "choice", default: "circle", group: "모양",
      choices: [{ value: "circle", label: "원" }, { value: "ellipse", label: "타원(그림에 맞춤)" }] },
    { key: "margin", label: "여백", type: "int", min: 0, max: 8, default: 2, group: "모양" },
    { key: "rimWidth", label: "테두리 두께", type: "int", min: 1, max: 3, default: 1, group: "모양" },
    { key: "fillOpacity", label: "채움 불투명도", type: "int", min: 0, max: 60, default: 16, group: "무늬" },
    { key: "hex", label: "육각 무늬", type: "bool", default: true, group: "무늬" },
    { key: "hexSize", label: "육각 칸 크기", type: "int", min: 4, max: 12, default: 6, group: "무늬", when: { hex: true } },
    { key: "highlightSpeed", label: "반사광 빠르기(범위 동안 도는 바퀴 수)", type: "int", min: 0, max: 4, default: 1, group: "움직임" },
    { key: "ripple", label: "맞은 자리 물결", type: "bool", default: true, group: "움직임" },
    { key: "rippleAngle", label: "맞는 각도", type: "int", min: 0, max: 359, default: 30, widget: "angle", group: "움직임", when: { ripple: true } },
    { key: "main", label: "주 색", type: "color", default: "#3ad2ff", group: "색" },
    { key: "rim", label: "테두리 빛", type: "color", default: "#d9fbff", group: "색" },
  ],
  // 보이는 범위가 원본을 채운다고 보고 반지름만큼; 치우친 그림은 render에서 반지름을 줄여 잘리지 않게 한다
  padding(s, w, h) {
    if (s.shape === "ellipse") return [s.margin, s.margin, s.margin, s.margin];
    const r = Math.max(w, h) / 2 + s.margin;
    const px = Math.max(0, Math.ceil(r - w / 2)), py = Math.max(0, Math.ceil(r - h / 2));
    return [px, py, px, py];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    // 보이는 범위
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
    const bw = right - left + 1, bh = bottom - top + 1;
    const cx = (left + right + 1) / 2, cy = (top + bottom + 1) / 2;
    let rx = 0, ry = 0;
    if (s.shape === "ellipse") {
      rx = bw / 2 + s.margin;
      ry = bh / 2 + s.margin;
    } else {
      rx = Math.max(bw, bh) / 2 + s.margin;
      ry = rx;
    }
    // 캔버스 안에 다 들어가게
    const fitX = Math.min(cx, w - cx), fitY = Math.min(cy, h - cy);
    if (s.shape === "ellipse") {
      rx = Math.min(rx, fitX);
      ry = Math.min(ry, fitY);
    } else {
      rx = Math.min(rx, fitX, fitY);
      ry = rx;
    }
    if (rx < 2 || ry < 2) return;

    const x0 = Math.max(0, Math.floor(cx - rx)), x1 = Math.min(w - 1, Math.ceil(cx + rx));
    const y0 = Math.max(0, Math.floor(cy - ry)), y1 = Math.min(h - 1, Math.ceil(cy + ry));
    const bwid = x1 - x0 + 1, bhei = y1 - y0 + 1;
    // 안쪽 표시 후 테두리에서 몇 번째 고리인지(4방향) — 0 = 바깥
    const layer = new Int32Array(bwid * bhei);
    for (let y = y0; y <= y1; y++) {
      for (let x = x0; x <= x1; x++) {
        const nx = (x + 0.5 - cx) / rx, ny = (y + 0.5 - cy) / ry;
        layer[(y - y0) * bwid + (x - x0)] = nx * nx + ny * ny <= 1 ? 99 : 0;
      }
    }
    const rimW = s.rimWidth;
    const maxLayer = rimW + 3;
    for (let k = 1; k <= maxLayer; k++) {
      for (let y = 0; y < bhei; y++) {
        for (let x = 0; x < bwid; x++) {
          const i = y * bwid + x;
          if (layer[i] !== 99) continue;
          const edge = x === 0 || y === 0 || x === bwid - 1 || y === bhei - 1;
          if ((k === 1 && edge) ||
            (x > 0 && layer[i - 1] === k - 1) || (x < bwid - 1 && layer[i + 1] === k - 1) ||
            (y > 0 && layer[i - bwid] === k - 1) || (y < bhei - 1 && layer[i + bwid] === k - 1)) layer[i] = 1000 + k;
        }
      }
      for (let i = 0; i < layer.length; i++) if (layer[i] > 1000) layer[i] -= 1000;
    }

    const t = ctx.progress;
    const TAU = Math.PI * 2;
    const fill = s.fillOpacity / 100;
    const hexOn = s.hex;
    // 뾰족한 위쪽 육각: 칸 폭(마주 보는 변 사이) = hexSize
    const hs = s.hexSize / Math.sqrt(3);
    const inR = s.hexSize / 2;
    const rMean = (rx + ry) / 2;
    // 반사광 각도(화면 기준, 0 = 오른쪽, 위가 +)
    const hiA = Math.PI * 0.75 + TAU * s.highlightSpeed * t;
    const rippleOn = s.ripple;
    const ra = s.rippleAngle * Math.PI / 180;
    const hitX = cx + Math.cos(ra) * (rx - 0.5), hitY = cy - Math.sin(ra) * (ry - 0.5);
    const rippleR = t * rMean * 2.4;
    const rippleFade = 1 - t;

    for (let y = y0; y <= y1; y++) {
      for (let x = x0; x <= x1; x++) {
        const L = layer[(y - y0) * bwid + (x - x0)];
        if (L === 0) continue;
        const px = x + 0.5 - cx, py = y + 0.5 - cy;
        const nx = px / rx, ny = py / ry;
        const q = Math.sqrt(nx * nx + ny * ny);
        // 각도 차이(반사광)
        const ang = Math.atan2(-py / ry, px / rx);
        let da = ang - hiA;
        da = da - TAU * Math.floor(da / TAU + 0.5);
        let db = da + Math.PI;
        db = db - TAU * Math.floor(db / TAU + 0.5);
        const adA = Math.abs(da), adB = Math.abs(db);
        const bay = (ctx.bayer4(x, y) + 0.5) / 16;

        // 0 = 주 색, 1 = 테두리 빛, 2 = 흰색
        let tone = 0;
        let a = fill;
        let mixv = 1;
        if (L <= rimW) {
          tone = 1;
          a = L === 1 ? 0.92 : 0.75;
          mixv = L === 1 ? 0.15 : 0.45;
          if (adA < 0.9) mixv = 0;
        } else {
          // 프레넬: 가장자리로 갈수록 진하게
          const f = q * q * q * q * q * q;
          a = fill + (0.45 - fill * 0.5) * f;
          if (L === rimW + 1) a = Math.max(a, 0.6);
          if (hexOn) {
            // 픽셀 → 육각 좌표 → 가장 가까운 칸 중심
            const qf = (Math.sqrt(3) / 3 * px - py / 3) / hs, rf = (2 / 3 * py) / hs;
            const sf = -qf - rf;
            let qi = Math.round(qf), ri = Math.round(rf), si = Math.round(sf);
            const dq = Math.abs(qi - qf), dr = Math.abs(ri - rf), ds = Math.abs(si - sf);
            if (dq > dr && dq > ds) qi = -ri - si;
            else if (dr > ds) ri = -qi - si;
            const hcx = hs * Math.sqrt(3) * (qi + ri / 2), hcy = hs * 1.5 * ri;
            const lx = px - hcx, ly = py - hcy;
            // 뾰족한 위쪽 육각의 변 법선: 0°, 60°, 120°
            const e1 = Math.abs(lx), e2 = Math.abs(lx * 0.5 + ly * 0.8660254), e3 = Math.abs(-lx * 0.5 + ly * 0.8660254);
            const he = Math.max(e1, e2, e3);
            // 빛 물결: 칸 중심이 대각선 방향으로 흐르는 띠 안에 있으면 밝게
            const proj = (hcx * 0.8 + hcy * 0.6) / (rMean * 2.2);
            const wv = Math.cos(TAU * (proj - t));
            const glow = wv > 0 ? wv * wv * wv : 0;
            const edgeW = inR - he;
            const near = 0.35 + 0.65 * q * q;
            if (edgeW < 0.75) {
              a = Math.max(a, (0.16 + 0.7 * glow) * near + fill * 0.5);
              mixv = 0.85 - 0.75 * glow;
              tone = 1;
            } else if (glow > 0.3) {
              a = a + 0.22 * glow * near;
              mixv = 1 - 0.5 * glow;
              tone = 1;
            }
          }
          // 반사광: 테두리 바로 안쪽 호
          if (L === rimW + 1 || (L === rimW + 2 && adA < 0.35)) {
            const span = L === rimW + 1 ? 0.75 : 0.35;
            if (adA < span && (adA < span * 0.55 || bay < 0.5)) {
              tone = 2;
              a = 0.92;
            } else if (L === rimW + 1 && adB < 0.3) {
              tone = 2;
              a = 0.6;
            }
          }
        }
        // 맞은 자리 물결
        if (rippleOn && rippleFade > 0) {
          const dh = Math.hypot(x + 0.5 - hitX, y + 0.5 - hitY);
          for (let k = 0; k < 2; k++) {
            const rr = rippleR - k * 3;
            if (rr < 0) continue;
            if (Math.abs(dh - rr) < 0.6) {
              const ra2 = rippleFade * (k === 0 ? 0.85 : 0.5);
              if (ra2 > bay * 0.6) {
                a = Math.max(a, ra2);
                if (tone < 2) {
                  tone = 1;
                  mixv = 0;
                }
              }
            }
          }
          // 맞은 순간 테두리가 번쩍
          if (L <= rimW && dh < rippleR + 1.5 && t < 0.3) {
            tone = 2;
            a = 0.95;
          }
        }
        if (a <= 0.003) continue;
        a = Math.min(1, a);
        const i = (y * w + x) * 4;
        // 그림 위의 안쪽 막은 더 옅게 해서 그림이 잘 보이게
        if (L > rimW + 1 && tone < 2 && d[i + 3] > 0) a *= 0.5;

        let r = 0, g = 0, b = 0;
        if (tone === 2) {
          r = 255; g = 255; b = 255;
        } else {
          const cm = ctx.color("main", x, y);
          if (tone === 1) {
            // mixv 0 = 테두리 빛, 1 = 주 색
            const cr = ctx.color("rim", x, y);
            r = cr.r * (1 - mixv) + cm.r * mixv;
            g = cr.g * (1 - mixv) + cm.g * mixv;
            b = cr.b * (1 - mixv) + cm.b * mixv;
            a = a * cr.a / 255;
          } else {
            r = cm.r; g = cm.g; b = cm.b;
            a = a * cm.a / 255;
          }
        }
        const dA = d[i + 3] / 255;
        const outA = a + dA * (1 - a);
        if (outA <= 0) continue;
        d[i] = Math.round((r * a + d[i] * dA * (1 - a)) / outA);
        d[i + 1] = Math.round((g * a + d[i + 1] * dA * (1 - a)) / outA);
        d[i + 2] = Math.round((b * a + d[i + 2] * dA * (1 - a)) / outA);
        d[i + 3] = Math.round(outA * 255);
      }
    }
  },
});
