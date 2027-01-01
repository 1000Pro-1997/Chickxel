// 픽셀 정렬: 줄마다 밝기 범위 안의 불투명 픽셀 구간을 찾아 밝기나 색상 순으로 정렬하는 글리치 아트. 구간을 그림 밖으로 늘여 흘러내리는 자국도 낸다.
effect({
  name: "픽셀 정렬",
  language: "ko",
  description: "줄마다 밝기 범위 안의 픽셀을 밝기나 색상 순으로 정렬하는 글리치 아트입니다. 정렬된 구간이 그림 밖으로 흘러내리고, 훑고 지나가거나 숨 쉬듯 움직일 수 있습니다.",
  tags: ["pixel-sort", "glitch", "databending", "distortion", "drip"],
  translations: {
    en: {
      name: "Pixel sort",
      description: "Glitch-art pixel sorting: in each line, pixels within a brightness range are sorted by brightness or hue. Sorted runs drip out of the shape; a sweep or pulse animates it.",
      labels: {
        direction: "Direction", "direction.vertical": "Vertical", "direction.horizontal": "Horizontal",
        reverse: "Reverse order", sortKey: "Sort by", "sortKey.brightness": "Brightness", "sortKey.hue": "Hue",
        low: "Lower brightness limit (%)", high: "Upper brightness limit (%)",
        streak: "Drip length (px)", animation: "Animation", "animation.static": "Static",
        "animation.sweep": "Sweep (a band sorts as it passes)", "animation.pulse": "Pulse (range breathes)",
        scanline: "Highlight the sweep line", seed: "Seed",
        "group:정렬": "Sorting", "group:흘러내림": "Drips", "group:움직임": "Motion",
      },
    },
    ja: {
      name: "ピクセルソート", description: "各ラインで明るさの範囲内のピクセルを明るさか色相の順に並べ替えるグリッチアートです。並んだ区間が形の外へ垂れ、スイープや脈動で動かせます。",
      labels: {
        direction: "方向", "direction.vertical": "縦", "direction.horizontal": "横",
        reverse: "順序を逆に", sortKey: "並べ替えの基準", "sortKey.brightness": "明るさ", "sortKey.hue": "色相",
        low: "明るさの下限（%）", high: "明るさの上限（%）",
        streak: "垂れる長さ（px）", animation: "アニメーション", "animation.static": "静止",
        "animation.sweep": "スイープ（帯が通った所を並べ替え）", "animation.pulse": "脈動（範囲が呼吸する）",
        scanline: "スイープの線を光らせる", seed: "シード",
        "group:정렬": "並べ替え", "group:흘러내림": "垂れ", "group:움직임": "動き",
      },
    },
    "zh-Hans": {
      name: "像素排序", description: "故障艺术像素排序：在每一行中把亮度范围内的像素按亮度或色相排序。排序后的区段会流出形状外，还可用扫描或脉动制作动画。",
      labels: {
        direction: "方向", "direction.vertical": "竖向", "direction.horizontal": "横向",
        reverse: "反向排序", sortKey: "排序依据", "sortKey.brightness": "亮度", "sortKey.hue": "色相",
        low: "亮度下限（%）", high: "亮度上限（%）",
        streak: "流淌长度（px）", animation: "动画", "animation.static": "静止",
        "animation.sweep": "扫描（光带经过处被排序）", "animation.pulse": "脉动（范围呼吸）",
        scanline: "高亮扫描线", seed: "种子",
        "group:정렬": "排序", "group:흘러내림": "流淌", "group:움직임": "运动",
      },
    },
    "zh-Hant": {
      name: "像素排序", description: "故障藝術像素排序：在每一行中把亮度範圍內的像素依亮度或色相排序。排序後的區段會流出形狀外，也能以掃描或脈動製作動畫。",
      labels: {
        direction: "方向", "direction.vertical": "直向", "direction.horizontal": "橫向",
        reverse: "反向排序", sortKey: "排序依據", "sortKey.brightness": "亮度", "sortKey.hue": "色相",
        low: "亮度下限（%）", high: "亮度上限（%）",
        streak: "流淌長度（px）", animation: "動畫", "animation.static": "靜止",
        "animation.sweep": "掃描（光帶經過處被排序）", "animation.pulse": "脈動（範圍呼吸）",
        scanline: "強調掃描線", seed: "種子",
        "group:정렬": "排序", "group:흘러내림": "流淌", "group:움직임": "動態",
      },
    },
    es: {
      name: "Ordenar píxeles", description: "Pixel sorting de glitch art: en cada línea, los píxeles dentro de un rango de brillo se ordenan por brillo o tono. Los tramos gotean fuera de la forma; barrido o pulso lo animan.",
      labels: {
        direction: "Dirección", "direction.vertical": "Vertical", "direction.horizontal": "Horizontal",
        reverse: "Orden inverso", sortKey: "Ordenar por", "sortKey.brightness": "Brillo", "sortKey.hue": "Tono",
        low: "Límite inferior de brillo (%)", high: "Límite superior de brillo (%)",
        streak: "Longitud del goteo (px)", animation: "Animación", "animation.static": "Estática",
        "animation.sweep": "Barrido (una franja ordena al pasar)", "animation.pulse": "Pulso (el rango respira)",
        scanline: "Resaltar la línea de barrido", seed: "Semilla",
        "group:정렬": "Ordenación", "group:흘러내림": "Goteo", "group:움직임": "Movimiento",
      },
    },
    fr: {
      name: "Tri de pixels", description: "Tri de pixels façon glitch art : dans chaque ligne, les pixels d'une plage de luminosité sont triés par luminosité ou teinte. Les segments coulent hors de la forme ; balayage ou pulsation.",
      labels: {
        direction: "Direction", "direction.vertical": "Verticale", "direction.horizontal": "Horizontale",
        reverse: "Ordre inversé", sortKey: "Trier par", "sortKey.brightness": "Luminosité", "sortKey.hue": "Teinte",
        low: "Seuil bas de luminosité (%)", high: "Seuil haut de luminosité (%)",
        streak: "Longueur des coulures (px)", animation: "Animation", "animation.static": "Fixe",
        "animation.sweep": "Balayage (une bande trie à son passage)", "animation.pulse": "Pulsation (la plage respire)",
        scanline: "Surligner la ligne de balayage", seed: "Graine",
        "group:정렬": "Tri", "group:흘러내림": "Coulures", "group:움직임": "Mouvement",
      },
    },
    de: {
      name: "Pixel-Sortierung", description: "Glitch-Art-Pixelsortierung: In jeder Zeile werden Pixel eines Helligkeitsbereichs nach Helligkeit oder Farbton sortiert. Sortierte Abschnitte tropfen aus der Form; Sweep oder Puls animiert.",
      labels: {
        direction: "Richtung", "direction.vertical": "Vertikal", "direction.horizontal": "Horizontal",
        reverse: "Umgekehrte Reihenfolge", sortKey: "Sortieren nach", "sortKey.brightness": "Helligkeit", "sortKey.hue": "Farbton",
        low: "Untere Helligkeitsgrenze (%)", high: "Obere Helligkeitsgrenze (%)",
        streak: "Tropfenlänge (px)", animation: "Animation", "animation.static": "Statisch",
        "animation.sweep": "Sweep (ein Band sortiert beim Vorbeiziehen)", "animation.pulse": "Puls (Bereich atmet)",
        scanline: "Sweep-Linie hervorheben", seed: "Seed",
        "group:정렬": "Sortierung", "group:흘러내림": "Tropfen", "group:움직임": "Bewegung",
      },
    },
    "pt-BR": {
      name: "Ordenação de pixels", description: "Pixel sorting de glitch art: em cada linha, os pixels numa faixa de brilho são ordenados por brilho ou matiz. Os trechos escorrem para fora da forma; varredura ou pulso animam.",
      labels: {
        direction: "Direção", "direction.vertical": "Vertical", "direction.horizontal": "Horizontal",
        reverse: "Ordem inversa", sortKey: "Ordenar por", "sortKey.brightness": "Brilho", "sortKey.hue": "Matiz",
        low: "Limite inferior de brilho (%)", high: "Limite superior de brilho (%)",
        streak: "Comprimento do escorrido (px)", animation: "Animação", "animation.static": "Parada",
        "animation.sweep": "Varredura (uma faixa ordena ao passar)", "animation.pulse": "Pulso (a faixa respira)",
        scanline: "Destacar a linha de varredura", seed: "Semente",
        "group:정렬": "Ordenação", "group:흘러내림": "Escorrido", "group:움직임": "Movimento",
      },
    },
    ru: {
      name: "Сортировка пикселей", description: "Глитч-арт сортировка пикселей: в каждой линии пиксели из диапазона яркости сортируются по яркости или тону. Отрезки стекают за контур; есть развёртка и пульсация.",
      labels: {
        direction: "Направление", "direction.vertical": "Вертикально", "direction.horizontal": "Горизонтально",
        reverse: "Обратный порядок", sortKey: "Сортировать по", "sortKey.brightness": "Яркости", "sortKey.hue": "Тону",
        low: "Нижний порог яркости (%)", high: "Верхний порог яркости (%)",
        streak: "Длина потёков (px)", animation: "Анимация", "animation.static": "Статично",
        "animation.sweep": "Развёртка (полоса сортирует на ходу)", "animation.pulse": "Пульсация (диапазон дышит)",
        scanline: "Подсветить линию развёртки", seed: "Зерно",
        "group:정렬": "Сортировка", "group:흘러내림": "Потёки", "group:움직임": "Движение",
      },
    },
    tr: {
      name: "Piksel sıralama", description: "Glitch art piksel sıralama: her çizgide bir parlaklık aralığındaki pikseller parlaklığa veya tona göre sıralanır. Sıralı parçalar şeklin dışına akar; tarama veya nabızla hareketlenir.",
      labels: {
        direction: "Yön", "direction.vertical": "Dikey", "direction.horizontal": "Yatay",
        reverse: "Ters sıra", sortKey: "Sıralama ölçütü", "sortKey.brightness": "Parlaklık", "sortKey.hue": "Renk tonu",
        low: "Alt parlaklık sınırı (%)", high: "Üst parlaklık sınırı (%)",
        streak: "Akıntı uzunluğu (px)", animation: "Animasyon", "animation.static": "Sabit",
        "animation.sweep": "Tarama (bant geçtiği yeri sıralar)", "animation.pulse": "Nabız (aralık nefes alır)",
        scanline: "Tarama çizgisini vurgula", seed: "Tohum",
        "group:정렬": "Sıralama", "group:흘러내림": "Akıntı", "group:움직임": "Hareket",
      },
    },
    id: {
      name: "Urutkan piksel", description: "Pixel sorting ala glitch art: di tiap garis, piksel dalam rentang kecerahan diurutkan menurut kecerahan atau rona. Potongan terurut meleleh keluar bentuk; bisa disapu atau berdenyut.",
      labels: {
        direction: "Arah", "direction.vertical": "Vertikal", "direction.horizontal": "Horizontal",
        reverse: "Urutan terbalik", sortKey: "Urutkan menurut", "sortKey.brightness": "Kecerahan", "sortKey.hue": "Rona",
        low: "Batas bawah kecerahan (%)", high: "Batas atas kecerahan (%)",
        streak: "Panjang lelehan (px)", animation: "Animasi", "animation.static": "Diam",
        "animation.sweep": "Sapuan (pita mengurutkan saat lewat)", "animation.pulse": "Denyut (rentang bernapas)",
        scanline: "Sorot garis sapuan", seed: "Seed",
        "group:정렬": "Pengurutan", "group:흘러내림": "Lelehan", "group:움직임": "Gerakan",
      },
    },
    vi: {
      name: "Sắp xếp điểm ảnh", description: "Pixel sorting kiểu glitch art: trên mỗi đường, các điểm ảnh trong khoảng độ sáng được xếp theo độ sáng hoặc sắc độ. Các đoạn chảy ra ngoài hình; có thể quét hoặc nhịp đập.",
      labels: {
        direction: "Hướng", "direction.vertical": "Dọc", "direction.horizontal": "Ngang",
        reverse: "Đảo thứ tự", sortKey: "Xếp theo", "sortKey.brightness": "Độ sáng", "sortKey.hue": "Sắc độ",
        low: "Ngưỡng sáng dưới (%)", high: "Ngưỡng sáng trên (%)",
        streak: "Độ dài vệt chảy (px)", animation: "Hoạt ảnh", "animation.static": "Đứng yên",
        "animation.sweep": "Quét (dải đi qua đâu xếp đó)", "animation.pulse": "Nhịp đập (khoảng co giãn)",
        scanline: "Làm sáng đường quét", seed: "Hạt giống",
        "group:정렬": "Sắp xếp", "group:흘러내림": "Vệt chảy", "group:움직임": "Chuyển động",
      },
    },
    th: {
      name: "เรียงพิกเซล", description: "ศิลปะกลิตช์แบบเรียงพิกเซล ในแต่ละแถวจะเรียงพิกเซลที่อยู่ในช่วงความสว่างตามความสว่างหรือเฉดสี ช่วงที่เรียงแล้วไหลย้อยออกนอกรูป และเคลื่อนไหวแบบกวาดหรือเต้นได้",
      labels: {
        direction: "ทิศทาง", "direction.vertical": "แนวตั้ง", "direction.horizontal": "แนวนอน",
        reverse: "กลับลำดับ", sortKey: "เรียงตาม", "sortKey.brightness": "ความสว่าง", "sortKey.hue": "เฉดสี",
        low: "ขีดล่างความสว่าง (%)", high: "ขีดบนความสว่าง (%)",
        streak: "ความยาวที่ไหลย้อย (px)", animation: "แอนิเมชัน", "animation.static": "นิ่ง",
        "animation.sweep": "กวาด (แถบผ่านตรงไหนก็เรียงตรงนั้น)", "animation.pulse": "เต้น (ช่วงขยายหด)",
        scanline: "เน้นเส้นกวาด", seed: "ซีด",
        "group:정렬": "การเรียง", "group:흘러내림": "การไหลย้อย", "group:움직임": "การเคลื่อนไหว",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "painter",
  previewFrames: 12,
  settings: [
    { key: "direction", label: "방향", type: "choice", default: "vertical", group: "정렬",
      choices: [{ value: "vertical", label: "세로" }, { value: "horizontal", label: "가로" }] },
    { key: "reverse", label: "순서 뒤집기", type: "bool", default: false, group: "정렬" },
    { key: "sortKey", label: "정렬 기준", type: "choice", default: "brightness", group: "정렬",
      choices: [{ value: "brightness", label: "밝기" }, { value: "hue", label: "색상" }] },
    { key: "low", label: "밝기 하한(%)", type: "int", min: 0, max: 100, default: 20, group: "정렬" },
    { key: "high", label: "밝기 상한(%)", type: "int", min: 0, max: 100, default: 95, group: "정렬" },
    { key: "streak", label: "흘러내림 길이(px)", type: "int", min: 0, max: 16, default: 5, group: "흘러내림" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "흘러내림" },
    { key: "animation", label: "움직임", type: "choice", default: "sweep", group: "움직임",
      choices: [{ value: "static", label: "멈춤" }, { value: "sweep", label: "훑기 (띠가 지나간 곳을 정렬)" }, { value: "pulse", label: "숨쉬기 (범위가 늘었다 줄었다)" }] },
    { key: "scanline", label: "훑는 선 밝히기", type: "bool", default: true, group: "움직임", when: { animation: "sweep" } },
  ],
  padding(s) {
    const n = s.streak;
    if (s.direction === "horizontal") return s.reverse ? [n, 0, 0, 0] : [0, 0, n, 0];
    return s.reverse ? [0, n, 0, 0] : [0, 0, 0, n];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const src = img.data.slice();
    const vert = s.direction === "vertical";
    const rev = s.reverse;
    const byHue = s.sortKey === "hue";
    const anim = s.animation === "sweep" ? 1 : s.animation === "pulse" ? 2 : 0;
    // 첫 칸부터 정렬이 보이도록 훑기·숨쉬기는 한 바퀴의 1/4 지점(띠가 가운데)에서 시작한다
    const t = (ctx.progress + 0.25) % 1;

    // 그림 범위(훑기의 시작·끝)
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

    // 숨쉬기: 0 → 1 → 0. 범위와 흘러내림이 함께 늘었다 준다
    const breath = anim === 2 ? 0.5 - 0.5 * Math.cos(t * Math.PI * 2) : 1;
    let lo = s.low / 100, hi = s.high / 100;
    if (lo > hi) { const tmp = lo; lo = hi; hi = tmp; }
    hi = lo + (hi - lo) * breath;
    const streakMax = s.streak * breath;

    // 줄(line) = 정렬 방향의 한 줄. 세로면 열, 가로면 행. 훑기는 줄 번호를 따라 지나간다
    const lines = vert ? w : h;
    const len = vert ? h : w;
    const first = vert ? minX : minY, last = vert ? maxX : maxY;
    // 훑기: 앞 절반은 띠의 앞쪽이 지나가며 정렬, 뒤 절반은 뒤쪽이 지나가며 되돌림 → 0과 1에서 원래 그림
    let sortFrom = -1e9, sortTo = 1e9, edge = -1e9;
    if (anim === 1) {
      const span = last - first + 3;
      if (t < 0.5) { sortFrom = -1e9; sortTo = first - 1 + Math.floor(t * 2 * span); edge = sortTo; }
      else { sortFrom = first - 1 + Math.floor((t - 0.5) * 2 * span); sortTo = 1e9; edge = sortFrom; }
    }

    const keyArr = new Float64Array(len);
    const runKey = new Float64Array(len);
    const runIdx = new Int32Array(len);
    const order = new Int32Array(len);

    // 픽셀 좌표 → data 위치
    const at = (line, k) => (vert ? (k * w + line) : (line * w + k)) * 4;

    for (let line = 0; line < lines; line++) {
      const active = line >= sortFrom && line < sortTo;
      if (anim === 1 && s.scanline && line === edge) {
        // 훑는 선: 그림 위에만 밝은 줄
        for (let k = 0; k < len; k++) {
          const i = at(line, k);
          if (src[i + 3] === 0) continue;
          d[i] = Math.round(src[i] + (255 - src[i]) * 0.6);
          d[i + 1] = Math.round(src[i + 1] + (255 - src[i + 1]) * 0.6);
          d[i + 2] = Math.round(src[i + 2] + (255 - src[i + 2]) * 0.6);
        }
        continue;
      }
      if (!active) continue;
      // 밝기와 정렬 키
      for (let k = 0; k < len; k++) {
        const i = at(line, k);
        const lum = (0.299 * src[i] + 0.587 * src[i + 1] + 0.114 * src[i + 2]) / 255;
        keyArr[k] = src[i + 3] > 0 && lum >= lo && lum <= hi ? lum : -1;
      }
      // 정렬 방향으로 걸으며 구간을 찾는다(뒤집기면 끝에서부터 걷는다)
      let k = 0;
      while (k < len) {
        const kk = rev ? len - 1 - k : k;
        if (keyArr[kk] < 0) { k++; continue; }
        let n = 0;
        while (k < len) {
          const p = rev ? len - 1 - k : k;
          if (keyArr[p] < 0) break;
          const i = at(line, p);
          let key = keyArr[p];
          if (byHue) {
            const r = src[i], g = src[i + 1], b = src[i + 2];
            const mx = Math.max(r, g, b), mn = Math.min(r, g, b);
            let hue = 0;
            if (mx > mn) {
              if (mx === r) hue = ((g - b) / (mx - mn) + 6) % 6;
              else if (mx === g) hue = (b - r) / (mx - mn) + 2;
              else hue = (r - g) / (mx - mn) + 4;
            }
            key = hue + (mx - mn) / 255 * 0.001;
          }
          runKey[n] = key; runIdx[n] = p; order[n] = i; n++;
          k++;
        }
        // 삽입 정렬(구간이 짧다): order(data 위치)를 키 오름차순으로
        for (let a = 1; a < n; a++) {
          const kv = runKey[a], ov = order[a];
          let b = a - 1;
          while (b >= 0 && runKey[b] > kv) { runKey[b + 1] = runKey[b]; order[b + 1] = order[b]; b--; }
          runKey[b + 1] = kv; order[b + 1] = ov;
        }
        // 흘러내림: 구간 끝 다음이 투명이면 구간을 그림 밖으로 늘인다(끝 색의 밝기만큼 길게)
        let ext = 0;
        if (streakMax > 0 && n >= 2) {
          const endI = order[n - 1];
          const endLum = (0.299 * src[endI] + 0.587 * src[endI + 1] + 0.114 * src[endI + 2]) / 255;
          const jit = 0.45 + 0.55 * ctx.hash(line, 0, s.seed, 1);
          const want = Math.round(streakMax * (0.35 + 0.65 * endLum) * jit);
          let step = k; // 구간 바로 다음(정렬 방향 기준)
          while (ext < want && step < len) {
            const p = rev ? len - 1 - step : step;
            if (src[at(line, p) + 3] !== 0) break;
            ext++; step++;
          }
        }
        // 정렬한 색을 구간(+늘인 칸)에 고르게 펼쳐 쓴다
        const total = n + ext;
        for (let q = 0; q < total; q++) {
          const from = order[Math.min(n - 1, Math.floor(q * n / total))];
          const p0 = runIdx[0];
          const p = rev ? p0 - q : p0 + q;
          const i = at(line, p);
          // 늘인 자국의 끝 칸은 한 단계 어둡게(방울 끝)
          const dim = q >= n && q === total - 1 && ext >= 2 ? 0.78 : 1;
          d[i] = Math.round(src[from] * dim); d[i + 1] = Math.round(src[from + 1] * dim); d[i + 2] = Math.round(src[from + 2] * dim);
          d[i + 3] = src[from + 3];
        }
      }
    }
  },
});
