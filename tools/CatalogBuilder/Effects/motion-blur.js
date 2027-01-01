// 움직임 흐림: 한 방향·확대(줌)·회전 흐림. 샘플을 미리곱한 알파로 평균하고, 원본을 위에 남기거나 알파를 디더로 딱 끊어 픽셀 느낌을 지킨다.
effect({
  name: "움직임 흐림",
  language: "ko",
  description: "빠르게 움직이는 듯한 흐림 자국을 만듭니다. 한 방향·확대(줌)·회전 흐림이 있고, 원본을 선명하게 남기거나 디더로 픽셀 느낌을 지킬 수 있습니다.",
  tags: ["motion-blur", "speed", "blur", "zoom", "spin", "trail"],
  translations: {
    en: {
      name: "Motion blur",
      description: "Adds a fast-motion blur trail: directional, zoom or spin. Keep the original sharp on top, or dither the alpha so the trail stays crisp pixel art.",
      labels: {
        mode: "Blur type", "mode.directional": "Directional", "mode.zoom": "Zoom", "mode.spin": "Spin",
        angle: "Motion direction", length: "Trail length (px)", zoom: "Zoom amount (%, minus = inward)", spin: "Spin angle (°, minus = clockwise)",
        center: "Center", samples: "Samples", falloff: "Tail fade (%)",
        keepSharp: "Keep sharp on top", pixelAlpha: "Pixel alpha (dithered)",
        pattern: "Pixel pattern", "pattern.bayer": "Bayer dither", "pattern.lines": "Speed lines", seed: "Seed",
        "group:흐림": "Blur", "group:표현": "Look",
      },
    },
    ja: {
      name: "モーションブラー", description: "高速で動いたようなブラーの跡を付けます。方向・ズーム・回転の3種類。元の絵をくっきり残したり、アルファをディザでドットらしく保てます。",
      labels: {
        mode: "ブラーの種類", "mode.directional": "方向", "mode.zoom": "ズーム", "mode.spin": "回転",
        angle: "動く方向", length: "跡の長さ（px）", zoom: "ズーム量（%、マイナス = 内向き）", spin: "回転角（°、マイナス = 時計回り）",
        center: "中心", samples: "サンプル数", falloff: "尾のフェード（%）",
        keepSharp: "元の絵を上にくっきり残す", pixelAlpha: "ドットのアルファ（ディザ）",
        pattern: "ドットの模様", "pattern.bayer": "ベイヤーディザ", "pattern.lines": "スピード線", seed: "シード",
        "group:흐림": "ブラー", "group:표현": "見た目",
      },
    },
    "zh-Hans": {
      name: "动态模糊", description: "添加快速移动般的模糊拖影：定向、缩放或旋转。可让原图清晰地留在上面，或用抖动处理透明度以保持像素风。",
      labels: {
        mode: "模糊类型", "mode.directional": "定向", "mode.zoom": "缩放", "mode.spin": "旋转",
        angle: "运动方向", length: "拖影长度（px）", zoom: "缩放量（%，负数 = 向内）", spin: "旋转角度（°，负数 = 顺时针）",
        center: "中心", samples: "采样数", falloff: "尾部渐隐（%）",
        keepSharp: "原图清晰地保留在上面", pixelAlpha: "像素透明度（抖动）",
        pattern: "像素图案", "pattern.bayer": "拜耳抖动", "pattern.lines": "速度线", seed: "种子",
        "group:흐림": "模糊", "group:표현": "外观",
      },
    },
    "zh-Hant": {
      name: "動態模糊", description: "加上快速移動般的模糊拖影：定向、縮放或旋轉。可讓原圖清晰留在上方，或以抖色處理透明度以保持像素風。",
      labels: {
        mode: "模糊類型", "mode.directional": "定向", "mode.zoom": "縮放", "mode.spin": "旋轉",
        angle: "移動方向", length: "拖影長度（px）", zoom: "縮放量（%，負數 = 向內）", spin: "旋轉角度（°，負數 = 順時針）",
        center: "中心", samples: "取樣數", falloff: "尾端淡出（%）",
        keepSharp: "原圖清晰保留在上方", pixelAlpha: "像素透明度（抖色）",
        pattern: "像素圖案", "pattern.bayer": "拜耳抖色", "pattern.lines": "速度線", seed: "種子",
        "group:흐림": "模糊", "group:표현": "外觀",
      },
    },
    es: {
      name: "Desenfoque de movimiento", description: "Añade una estela de desenfoque de movimiento rápido: direccional, zoom o giro. Deja el original nítido encima o trama la opacidad para mantener el pixel art limpio.",
      labels: {
        mode: "Tipo de desenfoque", "mode.directional": "Direccional", "mode.zoom": "Zoom", "mode.spin": "Giro",
        angle: "Dirección del movimiento", length: "Longitud de la estela (px)", zoom: "Cantidad de zoom (%, negativo = hacia dentro)", spin: "Ángulo de giro (°, negativo = horario)",
        center: "Centro", samples: "Muestras", falloff: "Desvanecer la cola (%)",
        keepSharp: "Original nítido encima", pixelAlpha: "Opacidad pixelada (tramado)",
        pattern: "Patrón de píxeles", "pattern.bayer": "Tramado Bayer", "pattern.lines": "Líneas de velocidad", seed: "Semilla",
        "group:흐림": "Desenfoque", "group:표현": "Aspecto",
      },
    },
    fr: {
      name: "Flou de mouvement", description: "Ajoute une traînée de flou de mouvement rapide : directionnel, zoom ou rotation. Garde l'original net par-dessus ou trame l'opacité pour un pixel art net.",
      labels: {
        mode: "Type de flou", "mode.directional": "Directionnel", "mode.zoom": "Zoom", "mode.spin": "Rotation",
        angle: "Direction du mouvement", length: "Longueur de la traînée (px)", zoom: "Force du zoom (%, négatif = vers l'intérieur)", spin: "Angle de rotation (°, négatif = sens horaire)",
        center: "Centre", samples: "Échantillons", falloff: "Fondu de la queue (%)",
        keepSharp: "Original net par-dessus", pixelAlpha: "Opacité pixel (tramée)",
        pattern: "Motif de pixels", "pattern.bayer": "Tramage Bayer", "pattern.lines": "Lignes de vitesse", seed: "Graine",
        "group:흐림": "Flou", "group:표현": "Apparence",
      },
    },
    de: {
      name: "Bewegungsunschärfe", description: "Fügt eine Unschärfespur schneller Bewegung hinzu: gerichtet, Zoom oder Drehung. Original scharf obenauf lassen oder Deckkraft dithern, damit Pixel-Art knackig bleibt.",
      labels: {
        mode: "Unschärfeart", "mode.directional": "Gerichtet", "mode.zoom": "Zoom", "mode.spin": "Drehung",
        angle: "Bewegungsrichtung", length: "Spurlänge (px)", zoom: "Zoomstärke (%, minus = nach innen)", spin: "Drehwinkel (°, minus = im Uhrzeigersinn)",
        center: "Mitte", samples: "Samples", falloff: "Ausblenden des Schweifs (%)",
        keepSharp: "Original scharf obenauf", pixelAlpha: "Pixel-Deckkraft (gedithert)",
        pattern: "Pixelmuster", "pattern.bayer": "Bayer-Dithering", "pattern.lines": "Speedlines", seed: "Seed",
        "group:흐림": "Unschärfe", "group:표현": "Aussehen",
      },
    },
    "pt-BR": {
      name: "Desfoque de movimento", description: "Adiciona um rastro de desfoque de movimento rápido: direcional, zoom ou giro. Mantenha o original nítido por cima ou pontilhe a opacidade para um pixel art limpo.",
      labels: {
        mode: "Tipo de desfoque", "mode.directional": "Direcional", "mode.zoom": "Zoom", "mode.spin": "Giro",
        angle: "Direção do movimento", length: "Comprimento do rastro (px)", zoom: "Intensidade do zoom (%, negativo = para dentro)", spin: "Ângulo do giro (°, negativo = horário)",
        center: "Centro", samples: "Amostras", falloff: "Esmaecer a cauda (%)",
        keepSharp: "Original nítido por cima", pixelAlpha: "Opacidade em pixel (pontilhada)",
        pattern: "Padrão de pixels", "pattern.bayer": "Pontilhado Bayer", "pattern.lines": "Linhas de velocidade", seed: "Semente",
        "group:흐림": "Desfoque", "group:표현": "Aparência",
      },
    },
    ru: {
      name: "Размытие движения", description: "Добавляет смазанный след быстрого движения: направленный, зум или вращение. Оригинал можно оставить чётким поверх или дизерить прозрачность для чёткого пиксель-арта.",
      labels: {
        mode: "Тип размытия", "mode.directional": "Направленное", "mode.zoom": "Зум", "mode.spin": "Вращение",
        angle: "Направление движения", length: "Длина следа (px)", zoom: "Сила зума (%, минус = внутрь)", spin: "Угол вращения (°, минус = по часовой)",
        center: "Центр", samples: "Сэмплы", falloff: "Затухание хвоста (%)",
        keepSharp: "Чёткий оригинал поверх", pixelAlpha: "Пиксельная прозрачность (дизеринг)",
        pattern: "Пиксельный узор", "pattern.bayer": "Дизеринг Байера", "pattern.lines": "Линии скорости", seed: "Зерно",
        "group:흐림": "Размытие", "group:표현": "Вид",
      },
    },
    tr: {
      name: "Hareket bulanıklığı", description: "Hızlı hareket bulanıklığı izi ekler: yönlü, yakınlaştırma veya dönme. Orijinali üstte net bırakın ya da pikselli görünüm için saydamlığı titreklikle işleyin.",
      labels: {
        mode: "Bulanıklık türü", "mode.directional": "Yönlü", "mode.zoom": "Yakınlaştırma", "mode.spin": "Dönme",
        angle: "Hareket yönü", length: "İz uzunluğu (px)", zoom: "Yakınlaştırma miktarı (%, eksi = içe)", spin: "Dönme açısı (°, eksi = saat yönü)",
        center: "Merkez", samples: "Örnek sayısı", falloff: "Kuyruk solması (%)",
        keepSharp: "Orijinal üstte net kalsın", pixelAlpha: "Piksel saydamlık (titreklik)",
        pattern: "Piksel deseni", "pattern.bayer": "Bayer titreklik", "pattern.lines": "Hız çizgileri", seed: "Tohum",
        "group:흐림": "Bulanıklık", "group:표현": "Görünüm",
      },
    },
    id: {
      name: "Blur gerak", description: "Menambahkan jejak blur gerakan cepat: searah, zoom, atau putar. Biarkan gambar asli tetap tajam di atas, atau dither transparansinya agar piksel tetap tegas.",
      labels: {
        mode: "Jenis blur", "mode.directional": "Searah", "mode.zoom": "Zoom", "mode.spin": "Putar",
        angle: "Arah gerak", length: "Panjang jejak (px)", zoom: "Besar zoom (%, minus = ke dalam)", spin: "Sudut putar (°, minus = searah jarum jam)",
        center: "Pusat", samples: "Sampel", falloff: "Pudar ekor (%)",
        keepSharp: "Gambar asli tajam di atas", pixelAlpha: "Alfa piksel (dither)",
        pattern: "Pola piksel", "pattern.bayer": "Dither Bayer", "pattern.lines": "Garis kecepatan", seed: "Seed",
        "group:흐림": "Blur", "group:표현": "Tampilan",
      },
    },
    vi: {
      name: "Làm mờ chuyển động", description: "Thêm vệt mờ như đang di chuyển nhanh: theo hướng, phóng to hoặc xoay. Có thể giữ hình gốc sắc nét ở trên hoặc dither độ trong suốt để giữ nét pixel.",
      labels: {
        mode: "Kiểu làm mờ", "mode.directional": "Theo hướng", "mode.zoom": "Phóng", "mode.spin": "Xoay",
        angle: "Hướng chuyển động", length: "Độ dài vệt (px)", zoom: "Mức phóng (%, âm = vào trong)", spin: "Góc xoay (°, âm = theo chiều kim đồng hồ)",
        center: "Tâm", samples: "Số mẫu", falloff: "Mờ dần đuôi (%)",
        keepSharp: "Giữ hình gốc sắc nét ở trên", pixelAlpha: "Alpha kiểu pixel (dither)",
        pattern: "Mẫu điểm ảnh", "pattern.bayer": "Dither Bayer", "pattern.lines": "Vệt tốc độ", seed: "Hạt giống",
        "group:흐림": "Làm mờ", "group:표현": "Hiển thị",
      },
    },
    th: {
      name: "เบลอการเคลื่อนไหว", description: "เพิ่มรอยเบลอเหมือนเคลื่อนที่เร็ว แบบทิศทาง ซูม หรือหมุน เลือกให้ภาพต้นฉบับคมอยู่ด้านบน หรือดิเธอร์ความโปร่งใสให้ยังเป็นพิกเซลคมชัด",
      labels: {
        mode: "ชนิดการเบลอ", "mode.directional": "ตามทิศทาง", "mode.zoom": "ซูม", "mode.spin": "หมุน",
        angle: "ทิศทางการเคลื่อนที่", length: "ความยาวรอย (px)", zoom: "ระดับซูม (%, ลบ = เข้าด้านใน)", spin: "มุมหมุน (°, ลบ = ตามเข็มนาฬิกา)",
        center: "จุดศูนย์กลาง", samples: "จำนวนตัวอย่าง", falloff: "ปลายหางจางลง (%)",
        keepSharp: "คงต้นฉบับคมชัดไว้ด้านบน", pixelAlpha: "ความโปร่งใสแบบพิกเซล (ดิเธอร์)",
        pattern: "ลายพิกเซล", "pattern.bayer": "ดิเธอร์แบบ Bayer", "pattern.lines": "เส้นความเร็ว", seed: "ซีด",
        "group:흐림": "เบลอ", "group:표현": "รูปลักษณ์",
      },
    },
  },
  animated: false,
  previewChick: "archer",
  settings: [
    { key: "mode", label: "흐림 종류", type: "choice", default: "directional", group: "흐림",
      choices: [{ value: "directional", label: "한 방향" }, { value: "zoom", label: "확대(줌)" }, { value: "spin", label: "회전" }] },
    { key: "angle", label: "움직이는 방향", type: "int", min: 0, max: 359, default: 0, widget: "angle", group: "흐림", when: { mode: "directional" } },
    { key: "length", label: "자국 길이(px)", type: "int", min: 1, max: 32, default: 7, group: "흐림", when: { mode: "directional" } },
    { key: "zoom", label: "확대 정도(%, 음수 = 안쪽으로)", type: "int", min: -60, max: 60, default: 25, group: "흐림", when: { mode: "zoom" } },
    { key: "spin", label: "회전 각도(°, 음수 = 시계 방향)", type: "int", min: -90, max: 90, default: 25, group: "흐림", when: { mode: "spin" } },
    { key: "center", label: "중심", type: "position", min: -64, max: 256, default: { anchor: "content", x: 0, y: 0 }, group: "흐림", when: { mode: ["zoom", "spin"] } },
    { key: "samples", label: "샘플 수", type: "int", min: 2, max: 16, default: 10, group: "흐림" },
    { key: "falloff", label: "꼬리 흐려짐(%)", type: "int", min: 0, max: 100, default: 70, group: "흐림" },
    { key: "keepSharp", label: "원본을 위에 선명하게", type: "bool", default: true, group: "표현" },
    { key: "pixelAlpha", label: "픽셀 알파(디더)", type: "bool", default: true, group: "표현" },
    { key: "pattern", label: "픽셀 무늬", type: "choice", default: "lines", group: "표현", when: { pixelAlpha: true },
      choices: [{ value: "lines", label: "속도선" }, { value: "bayer", label: "베이어 디더" }] },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "표현", when: { pixelAlpha: true, pattern: "lines" } },
  ],
  padding(s, w, h) {
    if (s.mode === "zoom") {
      const z = Math.max(0, s.zoom) / 100;
      const p = Math.ceil(Math.max(w, h) * z / (1 - z));
      return [p, p, p, p];
    }
    if (s.mode === "spin") {
      const r = Math.hypot(w, h) / 2;
      const p = Math.ceil(Math.min(r, r * Math.sin(Math.min(90, Math.abs(s.spin)) * Math.PI / 180)));
      return [p, p, p, p];
    }
    const a = s.angle * Math.PI / 180;
    const cx = Math.cos(a) * s.length, cy = -Math.sin(a) * s.length;
    // 자국은 움직이는 방향의 반대쪽으로 남는다
    return [Math.ceil(Math.max(0, cx) - 0.001), Math.ceil(Math.max(0, cy) - 0.001), Math.ceil(Math.max(0, -cx) - 0.001), Math.ceil(Math.max(0, -cy) - 0.001)];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const src = img.data.slice();
    const kind = s.mode === "zoom" ? 1 : s.mode === "spin" ? 2 : 0;
    const n = s.samples;
    const fall = s.falloff / 100;
    // 한 방향: 움직이는 쪽으로 샘플을 모은다(그래서 자국이 뒤로 남는다). 화면 각도(0 = 오른쪽, 90 = 위)
    const ang = s.angle * Math.PI / 180;
    const ux = Math.cos(ang) * s.length, uy = -Math.sin(ang) * s.length;
    const z = s.zoom / 100;
    const sp = s.spin * Math.PI / 180;
    const c = ctx.position("center");
    const cx = c.x, cy = c.y;
    const lines = s.pattern === "lines";
    const ulen = Math.max(0.001, Math.hypot(ux, uy));
    const nx = ux / ulen, ny = uy / ulen;

    // 그림이 있는 범위(샘플이 닿을 수 없는 픽셀은 건너뛴다)
    let minX = w, minY = h, maxX = -1, maxY = -1;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (src[(y * w + x) * 4 + 3] === 0) continue;
        if (x < minX) minX = x;
        if (x > maxX) maxX = x;
        if (y < minY) minY = y;
        if (y > maxY) maxY = y;
      }
    }
    if (maxX < 0) return;

    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        let sa = 0, sr = 0, sg = 0, sb = 0, sw = 0;
        for (let k = 0; k < n; k++) {
          const t = k / (n - 1);
          const wt = 1 - fall * t;
          sw += wt;
          let px = x, py = y;
          if (kind === 0) { px = x + ux * t; py = y + uy * t; }
          else if (kind === 1) { const f = 1 - z * t; px = cx + (x + 0.5 - cx) * f - 0.5; py = cy + (y + 0.5 - cy) * f - 0.5; }
          else {
            const a = sp * t, co = Math.cos(a), si = Math.sin(a);
            const dx = x + 0.5 - cx, dy = y + 0.5 - cy;
            px = cx + dx * co + dy * si - 0.5; py = cy - dx * si + dy * co - 0.5;
          }
          const ix = Math.round(px), iy = Math.round(py);
          if (ix < minX || iy < minY || ix > maxX || iy > maxY) continue;
          const j = (iy * w + ix) * 4;
          const a = src[j + 3] * wt;
          if (a === 0) continue;
          sa += a; sr += src[j] * a; sg += src[j + 1] * a; sb += src[j + 2] * a;
        }
        const i = (y * w + x) * 4;
        let outA = sw > 0 ? sa / sw : 0; // 0-255
        let r = 0, g = 0, b = 0;
        if (sa > 0) { r = sr / sa; g = sg / sa; b = sb / sa; }
        if (s.pixelAlpha && outA > 0) {
          let th = 0;
          if (lines) {
            // 속도선: 움직임에 수직인 줄마다 끊기는 자리가 달라서 길이가 제각각인 선이 된다
            let q = 0;
            if (kind === 0) q = Math.round(x * ny - y * nx);
            else if (kind === 1) q = Math.round(Math.atan2(y + 0.5 - cy, x + 0.5 - cx) * 8);
            else q = Math.round(Math.hypot(x + 0.5 - cx, y + 0.5 - cy));
            th = 0.08 + 0.84 * ctx.hash(q, 0, s.seed, 7);
          } else th = (ctx.bayer4(x, y) + 0.5) / 16;
          outA = outA / 255 > th ? 255 : 0;
        }
        const oa = src[i + 3];
        if (s.keepSharp && oa > 0) {
          // 원본을 흐림 위에 덮는다
          const fa = oa / 255, ba = outA / 255;
          const ra = fa + ba * (1 - fa);
          d[i] = Math.round((src[i] * fa + r * ba * (1 - fa)) / ra);
          d[i + 1] = Math.round((src[i + 1] * fa + g * ba * (1 - fa)) / ra);
          d[i + 2] = Math.round((src[i + 2] * fa + b * ba * (1 - fa)) / ra);
          d[i + 3] = Math.round(ra * 255);
        } else {
          d[i] = Math.round(r); d[i + 1] = Math.round(g); d[i + 2] = Math.round(b);
          d[i + 3] = Math.round(outA);
        }
      }
    }
  },
});
