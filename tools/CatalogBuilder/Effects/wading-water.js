// 물에 잠기기: 그림이 물에 서 있다. 수면 아래는 물색으로 물들고 디더로 비치며 줄마다 물결에 어긋나 보이고, 수면에는 거품·물띠·퍼지는 파문이 돈다.
effect({
  name: "물에 잠기기",
  language: "ko",
  description: "그림이 물속에 서 있는 모습을 만듭니다. 수면 아래는 물색으로 비쳐 일렁이고, 수면에 거품과 퍼지는 파문이 반복됩니다. 물가·늪·바다 장면에 씁니다.",
  tags: ["water", "wading", "ripple", "swim", "refraction", "loop"],
  translations: {
    en: {
      name: "Wading in water",
      description: "Makes the image stand in water: the part below the surface is tinted, see-through and wavy, with foam at the waterline and ripples spreading in a loop. For shores, swamps and seas.",
      labels: {
        level: "Water level (% of height)", bob: "Bobbing (px)",
        tint: "Tint strength", transparency: "Transparency", wave: "Refraction wave (px)", cutDepth: "Hide deeper than (px, 0 = off)",
        foam: "Foam", waterBand: "Water band", ripples: "Ripples", spread: "Ripple spread (px)", seed: "Seed",
        waterColor: "Water", foamColor: "Foam", rippleColor: "Ripples and surface",
        "group:물": "Water", "group:물속": "Underwater", "group:수면": "Surface", "group:색": "Colors",
      },
    },
    ja: {
      name: "水に浸かる",
      description: "画像が水の中に立っている様子にします。水面下は水の色に染まって透けて揺らぎ、水際に泡、広がる波紋がループします。水辺・沼・海のシーンに。",
      labels: {
        level: "水位（高さの%）", bob: "上下の揺れ（px）",
        tint: "色の強さ", transparency: "透明度", wave: "屈折の揺れ（px）", cutDepth: "これより深い部分を隠す（px、0 = オフ）",
        foam: "泡", waterBand: "水面の帯", ripples: "波紋の数", spread: "波紋の広がり（px）", seed: "シード",
        waterColor: "水", foamColor: "泡", rippleColor: "波紋と水面",
        "group:물": "水", "group:물속": "水中", "group:수면": "水面", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "涉水",
      description: "让图像站在水中：水面以下染上水色、半透明并随波晃动，水线处有泡沫，涟漪循环扩散。用于岸边、沼泽和海面场景。",
      labels: {
        level: "水位（高度的%）", bob: "上下浮动（px）",
        tint: "染色强度", transparency: "透明度", wave: "折射波动（px）", cutDepth: "隐藏更深的部分（px，0 = 关）",
        foam: "泡沫", waterBand: "水面带", ripples: "涟漪数量", spread: "涟漪扩散（px）", seed: "种子",
        waterColor: "水", foamColor: "泡沫", rippleColor: "涟漪与水面",
        "group:물": "水", "group:물속": "水下", "group:수면": "水面", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "涉水",
      description: "讓圖像站在水中：水面以下染上水色、半透明並隨波晃動，水線處有泡沫，漣漪循環擴散。用於岸邊、沼澤和海面場景。",
      labels: {
        level: "水位（高度的%）", bob: "上下浮動（px）",
        tint: "染色強度", transparency: "透明度", wave: "折射波動（px）", cutDepth: "隱藏更深的部分（px，0 = 關）",
        foam: "泡沫", waterBand: "水面帶", ripples: "漣漪數量", spread: "漣漪擴散（px）", seed: "種子",
        waterColor: "水", foamColor: "泡沫", rippleColor: "漣漪與水面",
        "group:물": "水", "group:물속": "水下", "group:수면": "水面", "group:색": "顏色",
      },
    },
    es: {
      name: "Metido en el agua",
      description: "Pone la imagen de pie en el agua: lo que queda bajo la superficie se tiñe, se transparenta y ondula, con espuma en la línea del agua y ondas que se expanden en bucle. Para orillas, pantanos y mares.",
      labels: {
        level: "Nivel del agua (% de la altura)", bob: "Vaivén (px)",
        tint: "Intensidad del tinte", transparency: "Transparencia", wave: "Onda de refracción (px)", cutDepth: "Ocultar más abajo de (px, 0 = no)",
        foam: "Espuma", waterBand: "Franja de agua", ripples: "Ondas", spread: "Alcance de las ondas (px)", seed: "Semilla",
        waterColor: "Agua", foamColor: "Espuma", rippleColor: "Ondas y superficie",
        "group:물": "Agua", "group:물속": "Bajo el agua", "group:수면": "Superficie", "group:색": "Colores",
      },
    },
    fr: {
      name: "Les pieds dans l'eau",
      description: "Place l'image debout dans l'eau : sous la surface elle est teintée, translucide et ondulante, avec de l'écume à la ligne d'eau et des ronds qui s'élargissent en boucle. Pour rivages, marais et mers.",
      labels: {
        level: "Niveau de l'eau (% de la hauteur)", bob: "Balancement (px)",
        tint: "Force de la teinte", transparency: "Transparence", wave: "Ondulation de réfraction (px)", cutDepth: "Masquer plus bas que (px, 0 = non)",
        foam: "Écume", waterBand: "Bande d'eau", ripples: "Ronds dans l'eau", spread: "Portée des ronds (px)", seed: "Graine",
        waterColor: "Eau", foamColor: "Écume", rippleColor: "Ronds et surface",
        "group:물": "Eau", "group:물속": "Sous l'eau", "group:수면": "Surface", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Im Wasser stehen",
      description: "Lässt das Bild im Wasser stehen: Unter der Oberfläche ist es getönt, durchscheinend und gewellt, mit Schaum an der Wasserlinie und sich ausbreitenden Ringen als Loop. Für Ufer, Sümpfe und Meere.",
      labels: {
        level: "Wasserstand (% der Höhe)", bob: "Auf und ab (px)",
        tint: "Tönungsstärke", transparency: "Transparenz", wave: "Brechungswelle (px)", cutDepth: "Tiefer als das ausblenden (px, 0 = aus)",
        foam: "Schaum", waterBand: "Wasserband", ripples: "Wellenringe", spread: "Reichweite der Ringe (px)", seed: "Seed",
        waterColor: "Wasser", foamColor: "Schaum", rippleColor: "Ringe und Oberfläche",
        "group:물": "Wasser", "group:물속": "Unter Wasser", "group:수면": "Oberfläche", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Dentro d'água",
      description: "Coloca a imagem em pé na água: abaixo da superfície ela fica tingida, translúcida e ondulada, com espuma na linha d'água e ondas que se espalham em loop. Para margens, pântanos e mares.",
      labels: {
        level: "Nível da água (% da altura)", bob: "Balanço (px)",
        tint: "Força da tinta", transparency: "Transparência", wave: "Onda de refração (px)", cutDepth: "Esconder abaixo de (px, 0 = não)",
        foam: "Espuma", waterBand: "Faixa de água", ripples: "Ondulações", spread: "Alcance das ondulações (px)", seed: "Semente",
        waterColor: "Água", foamColor: "Espuma", rippleColor: "Ondulações e superfície",
        "group:물": "Água", "group:물속": "Debaixo d'água", "group:수면": "Superfície", "group:색": "Cores",
      },
    },
    ru: {
      name: "По колено в воде",
      description: "Ставит изображение в воду: часть под поверхностью окрашена, просвечивает и колышется, у кромки пена, а круги на воде расходятся по циклу. Для берегов, болот и моря.",
      labels: {
        level: "Уровень воды (% высоты)", bob: "Покачивание (px)",
        tint: "Сила оттенка", transparency: "Прозрачность", wave: "Волна преломления (px)", cutDepth: "Скрыть глубже (px, 0 = выкл.)",
        foam: "Пена", waterBand: "Полоса воды", ripples: "Круги", spread: "Размах кругов (px)", seed: "Сид",
        waterColor: "Вода", foamColor: "Пена", rippleColor: "Круги и поверхность",
        "group:물": "Вода", "group:물속": "Под водой", "group:수면": "Поверхность", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Suya girmiş",
      description: "Resmi suyun içinde durur gibi gösterir: yüzeyin altı su rengine boyanır, saydamlaşır ve dalgalanır; su çizgisinde köpük, yayılan halkalar döngüde tekrarlanır. Kıyı, bataklık ve deniz sahneleri için.",
      labels: {
        level: "Su seviyesi (yüksekliğin %)", bob: "İnip çıkma (px)",
        tint: "Renk gücü", transparency: "Saydamlık", wave: "Kırılma dalgası (px)", cutDepth: "Daha derini gizle (px, 0 = kapalı)",
        foam: "Köpük", waterBand: "Su bandı", ripples: "Halkalar", spread: "Halka yayılımı (px)", seed: "Tohum",
        waterColor: "Su", foamColor: "Köpük", rippleColor: "Halkalar ve yüzey",
        "group:물": "Su", "group:물속": "Su altı", "group:수면": "Yüzey", "group:색": "Renkler",
      },
    },
    id: {
      name: "Berendam di air",
      description: "Membuat gambar berdiri di air: bagian di bawah permukaan diwarnai, tembus pandang, dan bergelombang, dengan buih di garis air dan riak yang menyebar berulang. Untuk tepi air, rawa, dan laut.",
      labels: {
        level: "Tinggi air (% tinggi)", bob: "Naik turun (px)",
        tint: "Kekuatan warna", transparency: "Transparansi", wave: "Gelombang refraksi (px)", cutDepth: "Sembunyikan lebih dalam dari (px, 0 = mati)",
        foam: "Buih", waterBand: "Pita air", ripples: "Riak", spread: "Jangkauan riak (px)", seed: "Seed",
        waterColor: "Air", foamColor: "Buih", rippleColor: "Riak dan permukaan",
        "group:물": "Air", "group:물속": "Bawah air", "group:수면": "Permukaan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Lội nước",
      description: "Đặt hình đứng trong nước: phần dưới mặt nước nhuốm màu, trong suốt và gợn sóng, có bọt ở mép nước và vòng sóng lan ra lặp lại. Dùng cho bờ nước, đầm lầy và biển.",
      labels: {
        level: "Mực nước (% chiều cao)", bob: "Nhấp nhô (px)",
        tint: "Độ nhuốm màu", transparency: "Độ trong suốt", wave: "Sóng khúc xạ (px)", cutDepth: "Ẩn phần sâu hơn (px, 0 = tắt)",
        foam: "Bọt", waterBand: "Dải nước", ripples: "Vòng sóng", spread: "Độ lan vòng sóng (px)", seed: "Hạt giống",
        waterColor: "Nước", foamColor: "Bọt", rippleColor: "Vòng sóng và mặt nước",
        "group:물": "Nước", "group:물속": "Dưới nước", "group:수면": "Mặt nước", "group:색": "Màu",
      },
    },
    th: {
      name: "ยืนในน้ำ",
      description: "ทำให้ภาพยืนอยู่ในน้ำ ส่วนใต้ผิวน้ำถูกย้อมสี โปร่งใสและพลิ้วตามคลื่น มีฟองที่แนวน้ำและวงคลื่นแผ่ออกวนซ้ำ ใช้กับฉากริมน้ำ หนองน้ำ และทะเล",
      labels: {
        level: "ระดับน้ำ (% ของความสูง)", bob: "โคลงขึ้นลง (px)",
        tint: "ความเข้มสีน้ำ", transparency: "ความโปร่งใส", wave: "คลื่นหักเห (px)", cutDepth: "ซ่อนส่วนที่ลึกกว่า (px, 0 = ปิด)",
        foam: "ฟอง", waterBand: "แถบน้ำ", ripples: "วงคลื่น", spread: "ระยะแผ่ของวงคลื่น (px)", seed: "ซีด",
        waterColor: "น้ำ", foamColor: "ฟอง", rippleColor: "วงคลื่นและผิวน้ำ",
        "group:물": "น้ำ", "group:물속": "ใต้น้ำ", "group:수면": "ผิวน้ำ", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "pirate",
  previewFrames: 12,
  settings: [
    { key: "level", label: "물 높이(그림 높이의 %)", type: "int", min: 5, max: 95, default: 40, group: "물" },
    { key: "bob", label: "출렁임(px)", type: "int", min: 0, max: 3, default: 1, group: "물" },
    { key: "tint", label: "물색 세기", type: "number", min: 0, max: 1, step: 0.05, default: 0.75, group: "물속" },
    { key: "transparency", label: "비침", type: "number", min: 0, max: 1, step: 0.05, default: 0.35, group: "물속" },
    { key: "wave", label: "굴절 물결(px)", type: "int", min: 0, max: 3, default: 1, group: "물속" },
    { key: "cutDepth", label: "이보다 깊으면 숨김(px, 0 = 끔)", type: "int", min: 0, max: 32, default: 0, group: "물속" },
    { key: "foam", label: "거품", type: "bool", default: true, group: "수면" },
    { key: "waterBand", label: "물띠", type: "bool", default: true, group: "수면" },
    { key: "ripples", label: "파문 수", type: "int", min: 0, max: 4, default: 2, group: "수면" },
    { key: "spread", label: "파문 퍼짐(px)", type: "int", min: 2, max: 16, default: 6, group: "수면" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "수면" },
    { key: "waterColor", label: "물", type: "color", default: "#2f7fd0", group: "색" },
    { key: "foamColor", label: "거품", type: "color", default: "#ffffff", group: "색", when: { foam: true } },
    { key: "rippleColor", label: "파문·수면", type: "color", default: "#a8e4ff", group: "색" },
  ],
  padding(s) {
    const side = (s.ripples > 0 ? s.spread + 1 : 0) + 6;
    const v = s.bob + 3;
    return [side, v, side, v];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const src = img.data.slice();
    let minX = w, maxX = -1, minY = h, maxY = -1;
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
    const TAU = Math.PI * 2;
    const t = ctx.progress;
    const seed = s.seed;
    const H = maxY - minY + 1;
    const bobOff = Math.round(s.bob * Math.sin(TAU * t));
    // 수면 줄(이 줄이 물 표면, 아래 줄부터 물속)
    const yl = maxY + 1 - Math.max(1, Math.round(H * s.level / 100)) + bobOff;

    // 수면 줄에서 그림이 걸친 폭
    let l = -1, r = -1;
    if (yl >= 0 && yl < h) {
      for (let x = 0; x < w; x++) {
        if (src[(yl * w + x) * 4 + 3] > 0) {
          if (l < 0) l = x;
          r = x;
        }
      }
    }
    if (l < 0) { l = minX; r = maxX; }
    const bcx = (l + r + 1) / 2;
    // 물띠 가로 반지름: 거품(양끝 2칸) 바깥으로 물이 3칸쯤 보이게
    const rxb = (r - l + 1) / 2 + 5;

    // 물속: 줄마다 물결로 옆으로 어긋나고, 물색으로 물들고, 디더로 비친다
    const wave = s.wave;
    const cut = s.cutDepth;
    for (let y = Math.max(0, yl + 1); y < h; y++) {
      const depth = y - yl;
      const shift = Math.round(wave * Math.sin(TAU * (depth / 5 - 2 * t)));
      const dropTh = s.transparency * 16 * Math.min(1, 0.55 + 0.15 * depth);
      const tk = s.tint * Math.min(1, 0.85 + 0.05 * depth);
      const hidden = cut > 0 && depth > cut;
      for (let x = 0; x < w; x++) {
        const i = (y * w + x) * 4;
        d[i] = 0; d[i + 1] = 0; d[i + 2] = 0; d[i + 3] = 0;
        if (hidden) continue;
        const sx = x - shift;
        if (sx < 0 || sx >= w) continue;
        const si = (y * w + sx) * 4;
        if (src[si + 3] === 0) continue;
        if (ctx.bayer4(x, y) < dropTh) continue;
        // 물색 듀오톤: 밝기를 물색 명암으로 바꾼 색 쪽으로 섞는다(노랑+파랑이 탁한 초록이 되지 않게)
        const c = ctx.color("waterColor", x, y);
        const lum = (0.3 * src[si] + 0.59 * src[si + 1] + 0.11 * src[si + 2]) / 255;
        const shade = 0.5 + 0.8 * lum;
        const k = tk * c.a / 255;
        d[i] = Math.round(src[si] * (1 - k) + Math.min(255, c.r * shade) * k);
        d[i + 1] = Math.round(src[si + 1] * (1 - k) + Math.min(255, c.g * shade) * k);
        d[i + 2] = Math.round(src[si + 2] * (1 - k) + Math.min(255, c.b * shade) * k);
        d[i + 3] = src[si + 3];
      }
    }

    // 물띠: 그림 둘레 수면의 납작한 타원(그림 뒤에만)
    if (s.waterBand) {
      for (let dy = -1; dy <= 2; dy++) {
        const y = yl + dy;
        if (y < 0 || y >= h) continue;
        const xe = rxb * (dy === 0 ? 1 : dy === 1 ? 0.92 : dy === 2 ? 0.62 : 0.78);
        const x0 = Math.max(0, Math.floor(bcx - xe)), x1 = Math.min(w - 1, Math.ceil(bcx + xe) - 1);
        for (let x = x0; x <= x1; x++) {
          const i = (y * w + x) * 4;
          if (d[i + 3] !== 0) continue;
          const u = Math.abs(x + 0.5 - bcx) / xe;
          if (u > 1) continue;
          // 끝으로 갈수록 디더로 옅어짐
          if (u > 0.8 && ctx.bayer4(x, y) < (u - 0.8) / 0.2 * 16) continue;
          if (dy === 0) {
            const c = ctx.color("rippleColor", x, y);
            d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
          } else {
            const c = ctx.color("waterColor", x, y);
            d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
          }
        }
      }
    }

    // 파문: 퍼지며 사라지는 타원 고리. 뒤쪽 반은 그림 뒤, 앞쪽 반은 그림 앞
    const R = s.ripples;
    for (let k = 0; k < R; k++) {
      const ph = (t + (k + ctx.hash(k, 0, seed, 1) * 0.4) / R) % 1;
      const rx = rxb + 0.5 + ph * s.spread;
      const ry = Math.min(2.5, Math.max(1, rx * 0.17));
      const fade = 1 - ph;
      const steps = Math.ceil(TAU * rx) * 2 + 8;
      for (let m = 0; m < steps; m++) {
        const a = TAU * m / steps;
        const sn = Math.sin(a);
        const x = Math.floor(bcx + rx * Math.cos(a));
        const y = Math.floor(yl + 0.5 + ry * sn);
        if (x < 0 || x >= w || y < 0 || y >= h) continue;
        if (ctx.bayer4(x, y) >= fade * 17) continue;
        const i = (y * w + x) * 4;
        if (sn < 0 && d[i + 3] !== 0) continue;
        const c = ctx.color("rippleColor", x, y);
        d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
      }
    }

    // 수면 줄: 그림 위로 밝은 물선, 그림이 수면을 뚫는 양끝에 거품
    if (yl >= 0 && yl < h) {
      const foam = s.foam;
      const fq = Math.floor(t * 4) % 4;
      for (let x = 0; x < w; x++) {
        const si = (yl * w + x) * 4;
        if (src[si + 3] === 0) continue;
        const i = si;
        if (foam && ctx.hash(x, fq, seed, 2) > 0.8) {
          const c = ctx.color("foamColor", x, yl);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = 255;
        } else {
          const c = ctx.color("rippleColor", x, yl);
          const k = 0.55 * c.a / 255;
          d[i] = Math.round(src[si] * (1 - k) + c.r * k);
          d[i + 1] = Math.round(src[si + 1] * (1 - k) + c.g * k);
          d[i + 2] = Math.round(src[si + 2] * (1 - k) + c.b * k);
        }
        if (!foam) continue;
        // 덩어리 양끝: 바깥 1칸은 늘, 2칸째와 한 줄 위 물보라는 번갈아
        const leftEdge = x === 0 || src[si - 1] === 0;
        const rightEdge = x === w - 1 || src[si + 7] === 0;
        if (leftEdge || rightEdge) {
          const dir = leftEdge ? -1 : 1;
          const wob = Math.sin(TAU * 2 * t + (leftEdge ? 0 : Math.PI) + x);
          const fx1 = x + dir, fx2 = x + dir * 2;
          if (fx1 >= 0 && fx1 < w) {
            const c = ctx.color("foamColor", fx1, yl);
            const j = (yl * w + fx1) * 4;
            d[j] = c.r; d[j + 1] = c.g; d[j + 2] = c.b; d[j + 3] = c.a;
            if (wob > 0.3 && yl > 0 && src[j - w * 4 + 3] === 0) {
              const c2 = ctx.color("foamColor", fx1, yl - 1);
              const j2 = j - w * 4;
              d[j2] = c2.r; d[j2 + 1] = c2.g; d[j2 + 2] = c2.b; d[j2 + 3] = c2.a;
            }
          }
          if (wob < 0.2 && fx2 >= 0 && fx2 < w) {
            const c = ctx.color("foamColor", fx2, yl);
            const j = (yl * w + fx2) * 4;
            d[j] = c.r; d[j + 1] = c.g; d[j + 2] = c.b; d[j + 3] = c.a;
          }
        }
      }
    }
  },
});
