// 마법진: 발밑에 납작한 타원으로 도는 마법진. 두 겹 고리 사이에 룬이 돌고, 안쪽 별 도형은 반대로 돈다. 선 둘레에 디더 빛, 선택으로 그리며 나타나기·떠오르는 빛 알갱이.
effect({
  name: "마법진",
  language: "ko",
  description: "발밑에 룬과 별 도형이 새겨진 마법진이 돌며 빛납니다. 고리가 그려지며 나타나고 빛 알갱이가 떠오르게 할 수 있습니다. 주문 시전·소환·버프에 씁니다.",
  tags: ["magic", "magic-circle", "rune", "spell", "summon"],
  translations: {
    en: {
      name: "Magic circle",
      description: "A glowing magic circle with runes and a star spins under the feet. It can trace itself in and send up light motes. For spellcasting, summoning and buffs.",
      labels: {
        radius: "Radius", squash: "Perspective squash (%)", offsetY: "Y offset",
        star: "Inner figure", "star.pentagram": "Pentagram", "star.hexagram": "Hexagram", "star.square": "Square", "star.none": "None",
        runes: "Rune count", front: "Draw near half in front",
        spin: "Spin (laps per range)", intro: "Trace-in intro", motes: "Rising light motes",
        main: "Main color", bright: "Bright color", seed: "Seed",
        "group:모양": "Shape", "group:움직임": "Motion", "group:색": "Colors",
      },
    },
    ja: {
      name: "魔法陣", description: "足元でルーンと星形が刻まれた魔法陣が回りながら光ります。円が描かれながら現れ、光の粒が立ち昇るようにもできます。呪文・召喚・バフに。",
      labels: {
        radius: "半径", squash: "遠近のつぶれ（%）", offsetY: "Y のずれ",
        star: "内側の図形", "star.pentagram": "五芒星", "star.hexagram": "六芒星", "star.square": "四角形", "star.none": "なし",
        runes: "ルーンの数", front: "手前半分を前に描く",
        spin: "回転（範囲内の周回数）", intro: "描かれながら現れる", motes: "立ち昇る光の粒",
        main: "メインの色", bright: "明るい色", seed: "シード",
        "group:모양": "形", "group:움직임": "動き", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "魔法阵", description: "脚下刻有符文和星形的魔法阵一边旋转一边发光。可以让圆环一笔画出现身，并升起光点。用于施法、召唤和增益。",
      labels: {
        radius: "半径", squash: "透视压扁（%）", offsetY: "Y 偏移",
        star: "内部图形", "star.pentagram": "五芒星", "star.hexagram": "六芒星", "star.square": "正方形", "star.none": "无",
        runes: "符文数量", front: "前半部分画在前面",
        spin: "旋转（范围内圈数）", intro: "画出登场", motes: "上升光点",
        main: "主色", bright: "亮色", seed: "随机种子",
        "group:모양": "形状", "group:움직임": "运动", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "魔法陣", description: "腳下刻有符文與星形的魔法陣一邊旋轉一邊發光。可讓圓環一筆畫出登場，並升起光點。用於施法、召喚與增益。",
      labels: {
        radius: "半徑", squash: "透視壓扁（%）", offsetY: "Y 位移",
        star: "內部圖形", "star.pentagram": "五芒星", "star.hexagram": "六芒星", "star.square": "正方形", "star.none": "無",
        runes: "符文數量", front: "前半部畫在前面",
        spin: "旋轉（範圍內圈數）", intro: "畫出登場", motes: "上升光點",
        main: "主色", bright: "亮色", seed: "種子",
        "group:모양": "形狀", "group:움직임": "動態", "group:색": "顏色",
      },
    },
    es: {
      name: "Círculo mágico", description: "Un círculo mágico con runas y una estrella gira y brilla bajo los pies. Puede trazarse al aparecer y soltar motas de luz. Para hechizos, invocaciones y mejoras.",
      labels: {
        radius: "Radio", squash: "Aplastado por perspectiva (%)", offsetY: "Desplazamiento Y",
        star: "Figura interior", "star.pentagram": "Pentagrama", "star.hexagram": "Hexagrama", "star.square": "Cuadrado", "star.none": "Ninguna",
        runes: "Número de runas", front: "Mitad cercana delante",
        spin: "Giro (vueltas por rango)", intro: "Aparecer trazándose", motes: "Motas de luz ascendentes",
        main: "Color principal", bright: "Color brillante", seed: "Semilla",
        "group:모양": "Forma", "group:움직임": "Movimiento", "group:색": "Colores",
      },
    },
    fr: {
      name: "Cercle magique", description: "Un cercle magique orné de runes et d'une étoile tourne et brille sous les pieds. Il peut se tracer en apparaissant et faire monter des grains de lumière. Pour sorts, invocations et bonus.",
      labels: {
        radius: "Rayon", squash: "Écrasement perspective (%)", offsetY: "Décalage Y",
        star: "Figure intérieure", "star.pentagram": "Pentagramme", "star.hexagram": "Hexagramme", "star.square": "Carré", "star.none": "Aucune",
        runes: "Nombre de runes", front: "Moitié proche devant",
        spin: "Rotation (tours par plage)", intro: "Apparition tracée", motes: "Grains de lumière montants",
        main: "Couleur principale", bright: "Couleur claire", seed: "Graine",
        "group:모양": "Forme", "group:움직임": "Mouvement", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Magischer Kreis", description: "Ein leuchtender magischer Kreis mit Runen und Stern dreht sich unter den Füßen. Er kann sich einzeichnen und Lichtfunken aufsteigen lassen. Für Zauber, Beschwörungen und Buffs.",
      labels: {
        radius: "Radius", squash: "Perspektivische Stauchung (%)", offsetY: "Y-Versatz",
        star: "Innere Figur", "star.pentagram": "Pentagramm", "star.hexagram": "Hexagramm", "star.square": "Quadrat", "star.none": "Keine",
        runes: "Anzahl Runen", front: "Vordere Hälfte davor zeichnen",
        spin: "Drehung (Runden pro Bereich)", intro: "Einzeichnen zu Beginn", motes: "Aufsteigende Lichtfunken",
        main: "Hauptfarbe", bright: "Helle Farbe", seed: "Seed",
        "group:모양": "Form", "group:움직임": "Bewegung", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Círculo mágico", description: "Um círculo mágico com runas e uma estrela gira e brilha sob os pés. Pode se desenhar ao surgir e soltar partículas de luz. Para feitiços, invocações e buffs.",
      labels: {
        radius: "Raio", squash: "Achatamento de perspectiva (%)", offsetY: "Deslocamento Y",
        star: "Figura interna", "star.pentagram": "Pentagrama", "star.hexagram": "Hexagrama", "star.square": "Quadrado", "star.none": "Nenhuma",
        runes: "Número de runas", front: "Metade próxima na frente",
        spin: "Giro (voltas por intervalo)", intro: "Surgir desenhando", motes: "Partículas de luz subindo",
        main: "Cor principal", bright: "Cor clara", seed: "Semente",
        "group:모양": "Forma", "group:움직임": "Movimento", "group:색": "Cores",
      },
    },
    ru: {
      name: "Магический круг", description: "Под ногами вращается и светится магический круг с рунами и звездой. Может прорисовываться при появлении и выпускать искры света. Для заклинаний, призыва и баффов.",
      labels: {
        radius: "Радиус", squash: "Сжатие перспективы (%)", offsetY: "Сдвиг по Y",
        star: "Внутренняя фигура", "star.pentagram": "Пентаграмма", "star.hexagram": "Гексаграмма", "star.square": "Квадрат", "star.none": "Нет",
        runes: "Число рун", front: "Ближняя половина спереди",
        spin: "Вращение (кругов за диапазон)", intro: "Появление с прорисовкой", motes: "Поднимающиеся искры",
        main: "Основной цвет", bright: "Яркий цвет", seed: "Зерно",
        "group:모양": "Форма", "group:움직임": "Движение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Büyü çemberi", description: "Ayakların altında rünler ve yıldız işli bir büyü çemberi dönerek parlar. Çizilerek belirebilir ve yükselen ışık zerreleri saçabilir. Büyü, çağırma ve güçlendirmeler için.",
      labels: {
        radius: "Yarıçap", squash: "Perspektif basıklığı (%)", offsetY: "Y kayması",
        star: "İç şekil", "star.pentagram": "Pentagram", "star.hexagram": "Heksagram", "star.square": "Kare", "star.none": "Yok",
        runes: "Rün sayısı", front: "Yakın yarıyı önde çiz",
        spin: "Dönüş (aralıktaki tur)", intro: "Çizilerek belirme", motes: "Yükselen ışık zerreleri",
        main: "Ana renk", bright: "Parlak renk", seed: "Tohum",
        "group:모양": "Şekil", "group:움직임": "Hareket", "group:색": "Renkler",
      },
    },
    id: {
      name: "Lingkaran sihir", description: "Lingkaran sihir berhias rune dan bintang berputar dan bersinar di bawah kaki. Bisa muncul sambil tergambar dan memunculkan butir cahaya yang naik. Untuk merapal mantra, memanggil, dan buff.",
      labels: {
        radius: "Jari-jari", squash: "Pipih perspektif (%)", offsetY: "Geser Y",
        star: "Bentuk dalam", "star.pentagram": "Pentagram", "star.hexagram": "Heksagram", "star.square": "Persegi", "star.none": "Tidak ada",
        runes: "Jumlah rune", front: "Separuh dekat di depan",
        spin: "Putaran (per rentang)", intro: "Muncul sambil tergambar", motes: "Butir cahaya naik",
        main: "Warna utama", bright: "Warna terang", seed: "Seed",
        "group:모양": "Bentuk", "group:움직임": "Gerakan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Vòng phép thuật", description: "Vòng phép khắc rune và ngôi sao xoay và phát sáng dưới chân. Có thể hiện ra bằng nét vẽ và làm các hạt sáng bay lên. Dùng cho niệm phép, triệu hồi và buff.",
      labels: {
        radius: "Bán kính", squash: "Độ dẹt phối cảnh (%)", offsetY: "Lệch Y",
        star: "Hình bên trong", "star.pentagram": "Ngôi sao năm cánh", "star.hexagram": "Ngôi sao sáu cánh", "star.square": "Hình vuông", "star.none": "Không",
        runes: "Số rune", front: "Vẽ nửa gần phía trước",
        spin: "Xoay (số vòng trong khoảng)", intro: "Hiện ra bằng nét vẽ", motes: "Hạt sáng bay lên",
        main: "Màu chính", bright: "Màu sáng", seed: "Hạt giống",
        "group:모양": "Hình dạng", "group:움직임": "Chuyển động", "group:색": "Màu",
      },
    },
    th: {
      name: "วงเวทมนตร์", description: "วงเวทที่สลักรูนและดาวหมุนเรืองแสงอยู่ใต้เท้า ให้ค่อย ๆ วาดตัวเองปรากฏและมีละอองแสงลอยขึ้นได้ ใช้กับการร่ายเวท อัญเชิญ และบัฟ",
      labels: {
        radius: "รัศมี", squash: "ความแบนตามมุมมอง (%)", offsetY: "เลื่อน Y",
        star: "รูปด้านใน", "star.pentagram": "ดาวห้าแฉก", "star.hexagram": "ดาวหกแฉก", "star.square": "สี่เหลี่ยม", "star.none": "ไม่มี",
        runes: "จำนวนรูน", front: "วาดครึ่งด้านหน้าไว้ข้างหน้า",
        spin: "การหมุน (รอบต่อช่วง)", intro: "ปรากฏด้วยการวาด", motes: "ละอองแสงลอยขึ้น",
        main: "สีหลัก", bright: "สีสว่าง", seed: "ซีด",
        "group:모양": "รูปทรง", "group:움직임": "การเคลื่อนไหว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "wizard",
  previewFrames: 12,
  settings: [
    { key: "radius", label: "반지름", type: "int", min: 4, max: 40, default: 13, group: "모양" },
    { key: "squash", label: "원근 납작함(%)", type: "int", min: 20, max: 100, default: 48, group: "모양" },
    { key: "offsetY", label: "Y 위치 조정", type: "int", min: -30, max: 30, default: 0, group: "모양" },
    { key: "star", label: "안쪽 도형", type: "choice", default: "pentagram", group: "모양",
      choices: [
        { value: "pentagram", label: "오각별" }, { value: "hexagram", label: "육각별" },
        { value: "square", label: "사각형" }, { value: "none", label: "없음" },
      ] },
    { key: "runes", label: "룬 개수", type: "int", min: 0, max: 24, default: 10, group: "모양" },
    { key: "front", label: "앞쪽 절반은 그림 앞에", type: "bool", default: true, group: "모양" },
    { key: "spin", label: "회전(범위 동안 도는 바퀴 수)", type: "int", min: 0, max: 4, default: 1, group: "움직임" },
    { key: "intro", label: "그려지며 나타나기", type: "bool", default: false, group: "움직임" },
    { key: "motes", label: "떠오르는 빛 알갱이", type: "bool", default: true, group: "움직임" },
    { key: "main", label: "주 색", type: "color", default: "#9a5cff", group: "색" },
    { key: "bright", label: "밝은 색", type: "color", default: "#f1dcff", group: "색" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "움직임" },
  ],
  // 보이는 범위가 원본을 채운다고 보고 발밑(아래 가운데) 기준 타원 + 빛 1px
  padding(s, w, h) {
    const rx = s.radius + 1, ry = s.radius * s.squash / 100 + 1;
    const cy = h - 0.5 + s.offsetY;
    const side = Math.max(0, Math.ceil(rx - w / 2));
    return [side, Math.max(0, Math.ceil(ry - cy)), side, Math.max(0, Math.ceil(cy + ry - h))];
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
    const TAU = Math.PI * 2;
    const t = ctx.progress;
    const R = s.radius, sq = s.squash / 100, RY = R * sq;
    const cx = (left + right + 1) / 2, cy = bottom + 0.5 + s.offsetY;
    const x0 = Math.max(0, Math.floor(cx - R - 2)), x1 = Math.min(w - 1, Math.ceil(cx + R + 2));
    const y0 = Math.max(0, Math.floor(cy - RY - 2)), y1 = Math.min(h - 1, Math.ceil(cy + RY + 2));
    if (x1 < x0 || y1 < y0) return;
    const bw = x1 - x0 + 1, bh = y1 - y0 + 1, n = bw * bh;

    // 원 공간 반지름(1 = 바깥 고리)과 각도
    const rad = new Float64Array(n), ang = new Float64Array(n);
    for (let y = 0; y < bh; y++) {
      for (let x = 0; x < bw; x++) {
        const u = (x0 + x + 0.5 - cx) / R, v = (y0 + y + 0.5 - cy) / RY;
        rad[y * bw + x] = Math.sqrt(u * u + v * v);
        ang[y * bw + x] = Math.atan2(v, u);
      }
    }
    const R_IN = R >= 9 ? 0.76 : 0.7;
    const R_CORE = 0.26;
    const coreOn = RY * R_CORE >= 1.2;

    // 나타나기: 범위 앞 25% 동안 고리를 그리고, 룬·도형은 그 뒤를 따라 나타난다
    const introOn = s.intro;
    const trace = introOn ? Math.min(1, t / 0.25) : 1;
    const figure = introOn ? Math.min(1, Math.max(0, (t - 0.15) / 0.15)) : 1;
    const spin = TAU * s.spin * t;

    // 선 종류: 0 없음, 1 바깥 고리, 2 안쪽 고리, 3 룬, 4 도형, 5 가운데 고리, 6 빛
    const kind = new Uint8Array(n);
    const onRing = (i, x, y, r0) => {
      if (rad[i] > r0) return false;
      return (x === 0 || rad[i - 1] > r0) || (x === bw - 1 || rad[i + 1] > r0) ||
        (y === 0 || rad[i - bw] > r0) || (y === bh - 1 || rad[i + bw] > r0);
    };
    for (let y = 0; y < bh; y++) {
      for (let x = 0; x < bw; x++) {
        const i = y * bw + x;
        // 위(뒤)에서 시작해 바깥은 시계 방향, 안쪽은 반대 방향으로 그린다
        let f = (ang[i] + Math.PI / 2) / TAU;
        f = f - Math.floor(f);
        if (onRing(i, x, y, 1)) {
          if (f <= trace) kind[i] = 1;
        } else if (onRing(i, x, y, R_IN)) {
          if (1 - f <= trace || f === 0) kind[i] = 2;
        } else if (coreOn && onRing(i, x, y, R_CORE)) {
          if (figure * 16 > ctx.bayer4(x0 + x, y0 + y)) kind[i] = 5;
        }
      }
    }

    // 안쪽 도형: 안쪽 고리에 꼭짓점이 닿는 별, 반대로 돈다
    const starKind = s.star === "pentagram" ? 1 : s.star === "hexagram" ? 2 : s.star === "square" ? 3 : 0;
    if (starKind > 0 && figure > 0) {
      const count = starKind === 1 ? 5 : starKind === 2 ? 6 : 4;
      const jump = starKind === 3 ? 1 : 2;
      const vx = new Float64Array(count), vy = new Float64Array(count);
      const turn = -spin - Math.PI / 2;
      for (let k = 0; k < count; k++) {
        const a = turn + TAU * k / count;
        vx[k] = cx + Math.cos(a) * R * R_IN;
        vy[k] = cy + Math.sin(a) * RY * R_IN;
      }
      for (let y = 0; y < bh; y++) {
        for (let x = 0; x < bw; x++) {
          const i = y * bw + x;
          if (kind[i] !== 0 || rad[i] >= R_IN) continue;
          const px = x0 + x + 0.5, py = y0 + y + 0.5;
          let best = 99;
          for (let k = 0; k < count; k++) {
            const k2 = (k + jump) % count;
            const ax = vx[k], ay = vy[k], ex = vx[k2] - ax, ey = vy[k2] - ay;
            const ll = ex * ex + ey * ey;
            let u = ll > 0 ? ((px - ax) * ex + (py - ay) * ey) / ll : 0;
            u = Math.min(1, Math.max(0, u));
            const dx = px - ax - ex * u, dy = py - ay - ey * u;
            const dd = dx * dx + dy * dy;
            if (dd < best) best = dd;
          }
          if (best <= 0.3 && figure * 16 > ctx.bayer4(x0 + x, y0 + y)) kind[i] = 4;
        }
      }
    }

    // 룬: 두 고리 사이에 같은 간격으로, 고리 방향으로 3칸짜리 획 무늬(넓은 곳은 두 줄)
    const runeCount = s.runes;
    const rMid = (1 + R_IN) / 2;
    for (let k = 0; k < runeCount; k++) {
      const base = TAU * k / runeCount;
      let f = (base + spin) / TAU + 0.25;
      f = f - Math.floor(f);
      if (introOn && f > trace) continue;
      if (figure <= 0 && introOn) continue;
      const a = base + spin;
      const ca = Math.cos(a), sa = Math.sin(a);
      const pcx = cx + ca * R * rMid, pcy = cy + sa * RY * rMid;
      // 고리 방향(접선)과 바깥 방향의 픽셀 단위 방향
      let tx = -sa * R, ty = ca * RY;
      const tl = Math.hypot(tx, ty);
      tx /= tl; ty /= tl;
      let ox = ca * R, oy = sa * RY;
      const ol = Math.hypot(ox, oy);
      ox /= ol; oy /= ol;
      const band = ol * (1 - R_IN);
      const m1 = 1 + Math.floor(ctx.hash(k, 0, s.seed, 3) * 7);
      const m2 = band >= 3 ? Math.floor(ctx.hash(k, 0, s.seed, 4) * 8) : 0;
      for (let row = 0; row < 2; row++) {
        const mask = row === 0 ? m1 : m2;
        if (mask === 0) continue;
        const off = row === 0 ? (m2 > 0 ? -0.55 : 0) : 0.55;
        for (let j = -1; j <= 1; j++) {
          if (((mask >> (j + 1)) & 1) === 0) continue;
          const gx = Math.floor(pcx + tx * j + ox * off), gy = Math.floor(pcy + ty * j + oy * off);
          const lx = gx - x0, ly = gy - y0;
          if (lx < 0 || ly < 0 || lx >= bw || ly >= bh) continue;
          const i = ly * bw + lx;
          if (kind[i] !== 0 || rad[i] >= 1 || rad[i] <= R_IN) continue;
          kind[i] = 3;
        }
      }
    }

    // 선 둘레 빛(8방향 1px)
    for (let y = 0; y < bh; y++) {
      for (let x = 0; x < bw; x++) {
        const i = y * bw + x;
        if (kind[i] !== 0 || rad[i] <= 1) continue;
        let near = false;
        for (let oy = -1; oy <= 1 && !near; oy++) {
          const yy = y + oy;
          if (yy < 0 || yy >= bh) continue;
          for (let ox = -1; ox <= 1; ox++) {
            const xx = x + ox;
            if (xx < 0 || xx >= bw) continue;
            const kk = kind[yy * bw + xx];
            if (kk > 0 && kk < 6) { near = true; break; }
          }
        }
        if (near) kind[i] = 6;
      }
    }

    // 맥동(범위 동안 두 번) + 바깥 고리를 달리는 빛
    const pulse = 0.5 + 0.5 * Math.cos(TAU * 2 * t);
    const runA = spin * 2 - Math.PI / 2;
    const front = s.front;
    const put = (x, y, r, g, b, a, over) => {
      const i = (y * w + x) * 4;
      const dA = d[i + 3] / 255;
      if (dA > 0 && !over) return;
      const outA = a + dA * (1 - a);
      if (outA <= 0) return;
      d[i] = Math.round((r * a + d[i] * dA * (1 - a)) / outA);
      d[i + 1] = Math.round((g * a + d[i + 1] * dA * (1 - a)) / outA);
      d[i + 2] = Math.round((b * a + d[i + 2] * dA * (1 - a)) / outA);
      d[i + 3] = Math.round(outA * 255);
    };
    for (let y = 0; y < bh; y++) {
      const py = y0 + y;
      const over = front && py + 0.5 > cy;
      for (let x = 0; x < bw; x++) {
        const i = y * bw + x;
        const k = kind[i];
        const px = x0 + x;
        if (k === 0) {
          // 고리 안 바닥은 옅게 물든다(맥동)
          if (rad[i] < 1 && figure > 0) {
            const c = ctx.color("main", px, py);
            put(px, py, c.r, c.g, c.b, (0.1 + 0.08 * pulse) * figure * c.a / 255, over);
          }
          continue;
        }
        if (k === 6) {
          // 빛: 디더로 반쯤, 맥동에 따라 조금 더
          const th = 3 + pulse * 5;
          if (ctx.bayer4(px, py) < th) {
            const c = ctx.color("main", px, py);
            put(px, py, c.r, c.g, c.b, 0.55 * c.a / 255, over);
          }
          continue;
        }
        let hot = false;
        if (k === 1) {
          let da = ang[i] - runA;
          da = da - TAU * Math.floor(da / TAU + 0.5);
          hot = Math.abs(da) < 0.45;
        }
        if (hot) {
          put(px, py, 255, 255, 255, 1, over);
        } else if (k === 3) {
          const c = ctx.color("bright", px, py);
          put(px, py, c.r, c.g, c.b, c.a / 255, over);
        } else {
          const c = ctx.color("main", px, py);
          put(px, py, c.r, c.g, c.b, c.a / 255, over);
        }
      }
    }

    // 떠오르는 빛 알갱이: 원 안 곳곳에서 솟아 흐려진다(범위 동안 2번, 주기마다 자리 바뀜)
    if (s.motes) {
      const rise = Math.max(6, (bottom - top + 1) * 0.9);
      const cycles = 2;
      const fade = introOn ? Math.min(1, Math.max(0, (t - 0.2) / 0.15)) : 1;
      const count = Math.max(4, Math.round(R * 0.7));
      for (let k = 0; k < count; k++) {
        const lifeT = t * cycles + ctx.hash(k, 0, s.seed, 10);
        const cyc = Math.floor(lifeT) % cycles;
        const ph = lifeT - Math.floor(lifeT);
        const a = TAU * ctx.hash(k, cyc, s.seed, 11);
        const rr = 0.25 + 0.7 * Math.sqrt(ctx.hash(k, cyc, s.seed, 12));
        const sx = cx + Math.cos(a) * R * rr, sy = cy + Math.sin(a) * RY * rr;
        const mx = Math.floor(sx + Math.sin(ph * TAU + k) * 0.8), my = Math.floor(sy - ph * rise);
        const life = (ph < 0.15 ? ph / 0.15 : 1 - (ph - 0.15) / 0.85) * fade;
        if (life <= 0) continue;
        // 앞쪽 절반에서 솟은 알갱이는 그림 앞에
        const over = sy > cy;
        for (let tail = 0; tail < 2; tail++) {
          const yy = my + tail;
          if (mx < 0 || mx >= w || yy < 0 || yy >= h) continue;
          if (tail === 0) {
            if (life * 16 <= ctx.bayer4(mx, yy) * 0.7) continue;
            const c = ctx.color("bright", mx, yy);
            put(mx, yy, c.r, c.g, c.b, c.a / 255, over);
          } else {
            if (life < 0.35) continue;
            const c = ctx.color("main", mx, yy);
            put(mx, yy, c.r, c.g, c.b, 0.7 * c.a / 255, over);
          }
        }
      }
    }
  },
});
