// 타격 불꽃: 맞은 자리에 하얀 섬광, 뻗었다 가늘어지는 가시, 퍼지며 부서지는 고리, 튀는 파편을 한 번 그린다.
effect({
  name: "타격 불꽃",
  language: "ko",
  description: "맞은 자리에서 하얀 섬광과 날카로운 가시가 튀어나오고, 얇은 고리가 퍼지며 부서지고 파편이 날아갑니다. 공격·피격 순간 연출에 씁니다.",
  tags: ["hit", "impact", "spark", "attack", "combat"],
  translations: {
    en: {
      name: "Hit spark",
      description: "A white flash bursts at the hit point, sharp spikes shoot out and thin away, a thin ring spreads and breaks up, and debris flies. For attack and hit moments.",
      labels: {
        point: "Hit point", size: "Size",
        style: "Spike style", "style.sharp": "Sharp (random)", "style.star": "Star", "style.cross": "Cross",
        spikes: "Spike count", ring: "Ring", debris: "Debris", flash: "Flash the image", seed: "Seed",
        coreColor: "Core color", spikeColor: "Spike color", ringColor: "Ring color",
        "group:위치": "Position", "group:모양": "Shape", "group:색": "Colors",
      },
    },
    ja: {
      name: "ヒットスパーク", description: "当たった場所で白い閃光と鋭いトゲが飛び出し、細いリングが広がって砕け、破片が飛び散ります。攻撃・被弾の瞬間の演出に。",
      labels: {
        point: "当たった位置", size: "大きさ",
        style: "トゲの形", "style.sharp": "鋭い（ランダム）", "style.star": "星", "style.cross": "十字",
        spikes: "トゲの数", ring: "リング", debris: "破片の数", flash: "画像を光らせる", seed: "シード",
        coreColor: "中心の色", spikeColor: "トゲの色", ringColor: "リングの色",
        "group:위치": "位置", "group:모양": "形", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "打击火花", description: "在击中点爆出白色闪光和尖锐的尖刺，细环扩散并碎裂，碎屑四散飞出。用于攻击与受击瞬间。",
      labels: {
        point: "击中点", size: "大小",
        style: "尖刺样式", "style.sharp": "尖锐（随机）", "style.star": "星形", "style.cross": "十字",
        spikes: "尖刺数量", ring: "圆环", debris: "碎屑数量", flash: "图像闪白", seed: "随机种子",
        coreColor: "核心颜色", spikeColor: "尖刺颜色", ringColor: "圆环颜色",
        "group:위치": "位置", "group:모양": "形状", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "打擊火花", description: "在擊中點爆出白色閃光與尖銳的尖刺，細環擴散並碎裂，碎屑四散飛出。用於攻擊與受擊瞬間。",
      labels: {
        point: "擊中點", size: "大小",
        style: "尖刺樣式", "style.sharp": "尖銳（隨機）", "style.star": "星形", "style.cross": "十字",
        spikes: "尖刺數量", ring: "圓環", debris: "碎屑數量", flash: "圖像閃白", seed: "種子",
        coreColor: "核心顏色", spikeColor: "尖刺顏色", ringColor: "圓環顏色",
        "group:위치": "位置", "group:모양": "形狀", "group:색": "顏色",
      },
    },
    es: {
      name: "Chispa de impacto", description: "En el punto de impacto estalla un destello blanco, salen púas afiladas que se afinan, un anillo fino se expande y se rompe, y vuelan escombros. Para ataques y golpes.",
      labels: {
        point: "Punto de impacto", size: "Tamaño",
        style: "Estilo de púas", "style.sharp": "Afiladas (aleatorias)", "style.star": "Estrella", "style.cross": "Cruz",
        spikes: "Número de púas", ring: "Anillo", debris: "Escombros", flash: "Destellar la imagen", seed: "Semilla",
        coreColor: "Color del núcleo", spikeColor: "Color de las púas", ringColor: "Color del anillo",
        "group:위치": "Posición", "group:모양": "Forma", "group:색": "Colores",
      },
    },
    fr: {
      name: "Étincelle d'impact", description: "Un éclair blanc jaillit au point d'impact, des pointes acérées fusent puis s'affinent, un anneau fin s'étend et se brise, des débris volent. Pour les attaques et les coups.",
      labels: {
        point: "Point d'impact", size: "Taille",
        style: "Style des pointes", "style.sharp": "Acérées (aléatoires)", "style.star": "Étoile", "style.cross": "Croix",
        spikes: "Nombre de pointes", ring: "Anneau", debris: "Débris", flash: "Faire flasher l'image", seed: "Graine",
        coreColor: "Couleur du cœur", spikeColor: "Couleur des pointes", ringColor: "Couleur de l'anneau",
        "group:위치": "Position", "group:모양": "Forme", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Trefferfunke", description: "Am Trefferpunkt blitzt es weiß, spitze Zacken schießen heraus und werden dünn, ein feiner Ring breitet sich aus und zerfällt, Splitter fliegen. Für Angriffe und Treffer.",
      labels: {
        point: "Trefferpunkt", size: "Größe",
        style: "Zackenform", "style.sharp": "Spitz (zufällig)", "style.star": "Stern", "style.cross": "Kreuz",
        spikes: "Anzahl Zacken", ring: "Ring", debris: "Splitter", flash: "Bild aufblitzen", seed: "Seed",
        coreColor: "Kernfarbe", spikeColor: "Zackenfarbe", ringColor: "Ringfarbe",
        "group:위치": "Position", "group:모양": "Form", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Faísca de impacto", description: "No ponto do golpe explode um clarão branco, espinhos afiados saltam e afinam, um anel fino se espalha e se parte e detritos voam. Para ataques e golpes.",
      labels: {
        point: "Ponto do golpe", size: "Tamanho",
        style: "Estilo dos espinhos", "style.sharp": "Afiados (aleatórios)", "style.star": "Estrela", "style.cross": "Cruz",
        spikes: "Número de espinhos", ring: "Anel", debris: "Detritos", flash: "Piscar a imagem", seed: "Semente",
        coreColor: "Cor do núcleo", spikeColor: "Cor dos espinhos", ringColor: "Cor do anel",
        "group:위치": "Posição", "group:모양": "Forma", "group:색": "Cores",
      },
    },
    ru: {
      name: "Искра удара", description: "В точке удара вспыхивает белая вспышка, вылетают острые шипы и истончаются, тонкое кольцо расходится и рвётся, летят осколки. Для атак и попаданий.",
      labels: {
        point: "Точка удара", size: "Размер",
        style: "Форма шипов", "style.sharp": "Острые (случайно)", "style.star": "Звезда", "style.cross": "Крест",
        spikes: "Число шипов", ring: "Кольцо", debris: "Осколки", flash: "Вспышка изображения", seed: "Зерно",
        coreColor: "Цвет ядра", spikeColor: "Цвет шипов", ringColor: "Цвет кольца",
        "group:위치": "Положение", "group:모양": "Форма", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Vuruş kıvılcımı", description: "Vuruş noktasında beyaz bir parlama patlar, keskin dikenler fırlayıp incelir, ince bir halka yayılıp dağılır ve kırıntılar uçar. Saldırı ve darbe anları için.",
      labels: {
        point: "Vuruş noktası", size: "Boyut",
        style: "Diken stili", "style.sharp": "Keskin (rastgele)", "style.star": "Yıldız", "style.cross": "Artı",
        spikes: "Diken sayısı", ring: "Halka", debris: "Kırıntı", flash: "Resmi parlat", seed: "Tohum",
        coreColor: "Çekirdek rengi", spikeColor: "Diken rengi", ringColor: "Halka rengi",
        "group:위치": "Konum", "group:모양": "Şekil", "group:색": "Renkler",
      },
    },
    id: {
      name: "Percikan pukulan", description: "Kilatan putih meledak di titik pukulan, duri tajam melesat lalu menipis, cincin tipis melebar dan pecah, serpihan beterbangan. Untuk momen serangan dan terkena pukulan.",
      labels: {
        point: "Titik pukulan", size: "Ukuran",
        style: "Gaya duri", "style.sharp": "Tajam (acak)", "style.star": "Bintang", "style.cross": "Silang",
        spikes: "Jumlah duri", ring: "Cincin", debris: "Serpihan", flash: "Kilatkan gambar", seed: "Seed",
        coreColor: "Warna inti", spikeColor: "Warna duri", ringColor: "Warna cincin",
        "group:위치": "Posisi", "group:모양": "Bentuk", "group:색": "Warna",
      },
    },
    vi: {
      name: "Tia lửa va chạm", description: "Tại điểm trúng đòn lóe lên chớp trắng, các gai nhọn bắn ra rồi mảnh dần, một vòng mảnh lan ra và vỡ vụn, mảnh vụn văng đi. Dùng cho khoảnh khắc tấn công và trúng đòn.",
      labels: {
        point: "Điểm trúng", size: "Kích thước",
        style: "Kiểu gai", "style.sharp": "Nhọn (ngẫu nhiên)", "style.star": "Ngôi sao", "style.cross": "Chữ thập",
        spikes: "Số gai", ring: "Vòng", debris: "Mảnh vụn", flash: "Lóe sáng hình", seed: "Hạt giống",
        coreColor: "Màu lõi", spikeColor: "Màu gai", ringColor: "Màu vòng",
        "group:위치": "Vị trí", "group:모양": "Hình dạng", "group:색": "Màu",
      },
    },
    th: {
      name: "ประกายการโจมตี", description: "แสงวาบสีขาวระเบิดที่จุดกระทบ หนามแหลมพุ่งออกแล้วเรียวลง วงแหวนบางขยายออกแล้วแตก และเศษกระเด็น ใช้กับจังหวะโจมตีและโดนตี",
      labels: {
        point: "จุดกระทบ", size: "ขนาด",
        style: "แบบหนาม", "style.sharp": "แหลม (สุ่ม)", "style.star": "ดาว", "style.cross": "กากบาท",
        spikes: "จำนวนหนาม", ring: "วงแหวน", debris: "เศษ", flash: "ให้ภาพวาบ", seed: "ซีด",
        coreColor: "สีแกนกลาง", spikeColor: "สีหนาม", ringColor: "สีวงแหวน",
        "group:위치": "ตำแหน่ง", "group:모양": "รูปทรง", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "knight",
  previewFrames: 8,
  settings: [
    { key: "point", label: "맞은 자리", type: "position", min: -256, max: 256, default: { anchor: "content", x: 0, y: 0 }, group: "위치" },
    { key: "size", label: "크기", type: "int", min: 3, max: 32, default: 12, group: "모양" },
    { key: "style", label: "가시 모양", type: "choice", default: "sharp", group: "모양",
      choices: [{ value: "sharp", label: "날카롭게(무작위)" }, { value: "star", label: "별" }, { value: "cross", label: "십자" }] },
    { key: "spikes", label: "가시 수", type: "int", min: 4, max: 8, default: 6, group: "모양", when: { style: ["sharp", "star"] } },
    { key: "ring", label: "고리", type: "bool", default: true, group: "모양" },
    { key: "debris", label: "파편 수", type: "int", min: 0, max: 16, default: 6, group: "모양" },
    { key: "flash", label: "그림 번쩍임", type: "bool", default: false, group: "모양" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "모양" },
    { key: "coreColor", label: "가운데 색", type: "color", default: "#ffffff", group: "색" },
    { key: "spikeColor", label: "가시 색", type: "color", default: "#ffa01f", group: "색" },
    { key: "ringColor", label: "고리 색", type: "color", default: "#ff5436", group: "색" },
  ],
  // 맞은 자리가 원본 어디에 있어도 크기만큼 닿는다
  padding(s) {
    const p = s.size + 1;
    return [p, p, p, p];
  },
  render(img, ctx, s) {
    const p = Math.min(Math.max(ctx.progress, 0), 1);
    if (p >= 1) return;
    const w = img.width, h = img.height, d = img.data;
    const R = s.size;
    const pt = ctx.position("point");
    const cx = Math.floor(pt.x) + 0.5, cy = Math.floor(pt.y) + 0.5;
    const clamp01 = (v) => Math.min(Math.max(v, 0), 1);
    const easeOut = (v) => 1 - (1 - v) * (1 - v);

    const plot = (x, y, r, g, b, a) => {
      if (x < 0 || y < 0 || x >= w || y >= h || a <= 0) return;
      const i = (y * w + x) * 4;
      const sa = a / 255, da = d[i + 3] / 255;
      const oa = sa + da * (1 - sa);
      d[i] = Math.round((r * sa + d[i] * da * (1 - sa)) / oa);
      d[i + 1] = Math.round((g * sa + d[i + 1] * da * (1 - sa)) / oa);
      d[i + 2] = Math.round((b * sa + d[i + 2] * da * (1 - sa)) / oa);
      d[i + 3] = Math.round(oa * 255);
    };
    const plotCore = (x, y) => { const c = ctx.color("coreColor", x, y); plot(x, y, c.r, c.g, c.b, c.a); };
    const plotSpike = (x, y) => { const c = ctx.color("spikeColor", x, y); plot(x, y, c.r, c.g, c.b, c.a); };
    const plotRing = (x, y) => { const c = ctx.color("ringColor", x, y); plot(x, y, c.r, c.g, c.b, c.a); };

    // 그림 번쩍임: 처음 두 프레임 남짓 그림을 가운데 색으로
    if (s.flash && p < 0.2) {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const i = (y * w + x) * 4;
          if (d[i + 3] === 0) continue;
          const c = ctx.color("coreColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b;
        }
      }
    }

    // 고리: 퍼지면서 조각 단위로 끊어진다
    if (s.ring && p >= 0.2 && p < 0.9) {
      const q = (p - 0.2) / 0.7;
      const rr = R * (0.3 + 0.7 * easeOut(q));
      const cut = q * 1.25 - 0.25;
      const x0 = Math.floor(cx - rr - 2), x1 = Math.ceil(cx + rr + 2);
      const y0 = Math.floor(cy - rr - 2), y1 = Math.ceil(cy + rr + 2);
      const target = Math.round(rr);
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = x + 0.5 - cx, dy = y + 0.5 - cy;
          if (Math.round(Math.sqrt(dx * dx + dy * dy)) !== target) continue;
          const seg = Math.floor((Math.atan2(dy, dx) / (2 * Math.PI) + 0.5) * 14) % 14;
          if (ctx.hash(seg, 0, s.seed, 5) < cut) continue;
          plotRing(x, y);
        }
      }
    }

    // 가시: 뿌리는 넓고 끝은 뾰족한 삼각형. 끝이 먼저 뻗고 뿌리가 따라 나가며 가늘어진다.
    // 첫 패스는 1칸 테두리(가시 색, 식으면 고리 색), 두 번째 패스는 속(뜨거울 땐 가운데 색, 식으면 가시 색)
    const style = s.style === "star" ? 1 : s.style === "cross" ? 2 : 0;
    const count = style === 2 ? 8 : s.spikes;
    const rot = style === 2 ? 0 : ctx.hash(0, 0, s.seed, 0) * 2 * Math.PI;
    for (let pass = 0; pass < 2; pass++) for (let k = 0; k < count; k++) {
      let ang = (k / count) * 2 * Math.PI + rot;
      let lf = 1, wf = 0.16, delay = 0;
      if (style === 0) {
        ang += (ctx.hash(k, 0, s.seed, 1) - 0.5) * (Math.PI / count) * 1.2;
        lf = 0.6 + 0.4 * ctx.hash(k, 0, s.seed, 2);
        delay = ctx.hash(k, 0, s.seed, 3) * 0.05;
      } else if (style === 1) {
        lf = k % 2 === 0 ? 1 : 0.62;
        wf = k % 2 === 0 ? 0.22 : 0.17;
      } else {
        lf = k % 2 === 0 ? 1 : 0.5;
        wf = k % 2 === 0 ? 0.1 : 0.05;
      }
      const pk = Math.max(0, p - delay);
      const tip = R * lf * (0.6 + 0.4 * easeOut(clamp01(pk / 0.15)));
      const sb = clamp01((pk - 0.14) / 0.55);
      const base = R * lf * (0.08 + 0.92 * sb * sb * (3 - 2 * sb));
      if (tip - base < 0.75) continue;
      const hw = R * wf * (1 - clamp01((pk - 0.1) / 0.7) * 0.7);
      const ux = Math.cos(ang), uy = -Math.sin(ang);
      const line = 0.5 * Math.max(Math.abs(ux), Math.abs(uy));
      const ex = hw + 2.5;
      const x0 = Math.floor(cx + Math.min(ux * base, ux * tip) - ex), x1 = Math.ceil(cx + Math.max(ux * base, ux * tip) + ex);
      const y0 = Math.floor(cy + Math.min(uy * base, uy * tip) - ex), y1 = Math.ceil(cy + Math.max(uy * base, uy * tip) + ex);
      const hot = pk < 0.4;
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = x + 0.5 - cx, dy = y + 0.5 - cy;
          const along = dx * ux + dy * uy;
          if (along < base - 0.8 || along > tip + 0.8) continue;
          const perp = Math.abs(dx * uy - dy * ux);
          const u = clamp01((along - base) / (tip - base));
          const wid = Math.max(line, hw * (1 - u));
          const inner = along >= base && along <= tip && perp <= wid;
          if (pass === 1) {
            if (!inner) continue;
            if (hot) plotCore(x, y);
            else plotSpike(x, y);
          } else {
            if (inner || perp > wid + 1) continue;
            if (hot) plotSpike(x, y);
            else plotRing(x, y);
          }
        }
      }
    }

    // 가운데 섬광: 가시 색 테두리를 두른 하얀 원이 빠르게 줄어든다
    if (p < 0.25) {
      const rc = R * 0.24 * (1 - p / 0.25);
      const ro = rc + 1;
      const x0 = Math.floor(cx - ro - 1), x1 = Math.ceil(cx + ro + 1);
      const y0 = Math.floor(cy - ro - 1), y1 = Math.ceil(cy + ro + 1);
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = x + 0.5 - cx, dy = y + 0.5 - cy;
          const dist = Math.sqrt(dx * dx + dy * dy);
          if (dist <= rc) plotCore(x, y);
          else if (dist <= ro && rc >= 1) plotSpike(x, y);
        }
      }
    }

    // 파편: 바깥으로 튀며 조금 떨어지고, 빠를 때는 꼬리 한 칸
    const start = 0.2;
    for (let j = 0; j < s.debris; j++) {
      const life = 0.65 + 0.35 * ctx.hash(j, 0, s.seed, 12);
      if (p < start || p > life) continue;
      const ang = ctx.hash(j, 0, s.seed, 10) * 2 * Math.PI;
      const spd = 0.5 + 0.5 * ctx.hash(j, 0, s.seed, 11);
      const q = (p - start) / (1 - start);
      const e = easeOut(q);
      const dist = R * (0.4 + 0.45 * spd * e);
      const ux = Math.cos(ang), uy = -Math.sin(ang);
      const px = cx + ux * dist, py = cy + uy * dist + R * 0.2 * q * q;
      const x = Math.floor(px), y = Math.floor(py);
      const kind = j % 3;
      if (kind === 0) plotCore(x, y);
      else if (kind === 1) plotSpike(x, y);
      else plotRing(x, y);
      if (q < 0.45) {
        const tx = Math.floor(px - ux * 1.2), ty = Math.floor(py - uy * 1.2);
        if (tx !== x || ty !== y) plotRing(tx, ty);
      }
    }
  },
});
