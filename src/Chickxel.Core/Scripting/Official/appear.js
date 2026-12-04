// 나타나기·사라지기(AppearRender)를 JS로 옮긴 공식 스크립트 효과. 같은 설정이면 C# 결과와 픽셀 단위로 같아야 한다.
effect({
  name: "나타나기 / 사라지기",
  language: "ko",
  description: "디더·흩어짐·쓸기·투명도로 그림이 나타나거나 사라집니다.",
  translations: {
    ko: {
      name: "나타나기 / 사라지기",
      description: "디더·흩어짐·쓸기·투명도로 그림이 나타나거나 사라집니다.",
      labels: {
        disappear: "사라지기",
        style: "방식", "style.Fade": "투명도", "style.Dither": "디더 (4×4 Bayer)", "style.Wipe": "쓸기", "style.Scatter": "픽셀 흩어짐",
        from: "쓸기 시작", "from.Top": "위", "from.Bottom": "아래", "from.Left": "왼쪽", "from.Right": "오른쪽",
        edge: "가장자리", seed: "시드",
      },
    },
    en: {
      name: "Appear / disappear",
      description: "The image appears or disappears via dither, scatter, wipe or opacity.",
      labels: {
        disappear: "Disappear",
        style: "Style", "style.Fade": "Opacity", "style.Dither": "Dither (4×4 Bayer)", "style.Wipe": "Wipe", "style.Scatter": "Pixel scatter",
        from: "Wipe from", "from.Top": "Top", "from.Bottom": "Bottom", "from.Left": "Left", "from.Right": "Right",
        edge: "Edge", seed: "Seed",
      },
    },
    ja: { name: "出現 / 消滅", description: "ディザー、散らばり、ワイプ、不透明度で画像が現れたり消えたりします。", labels: { disappear: "消滅", style: "スタイル", "style.Fade": "不透明度", "style.Dither": "ディザー（4×4 ベイヤー）", "style.Wipe": "ワイプ", "style.Scatter": "ピクセルの散らばり", from: "ワイプの開始側", "from.Top": "上", "from.Bottom": "下", "from.Left": "左", "from.Right": "右", edge: "縁", seed: "シード" } },
    "zh-Hans": { name: "出现 / 消失", description: "图像通过抖动、散开、擦除或不透明度出现或消失。", labels: { disappear: "消失", style: "样式", "style.Fade": "不透明度", "style.Dither": "抖动（4×4 Bayer）", "style.Wipe": "擦除", "style.Scatter": "像素散开", from: "擦除起始方向", "from.Top": "上", "from.Bottom": "下", "from.Left": "左", "from.Right": "右", edge: "边缘", seed: "随机种子" } },
    "zh-Hant": { name: "出現／消失", description: "圖片以遞色、散開、擦除或不透明度出現或消失。", labels: { disappear: "消失", style: "樣式", "style.Fade": "不透明度", "style.Dither": "遞色（4×4 Bayer）", "style.Wipe": "擦除", "style.Scatter": "像素散開", from: "擦除起點", "from.Top": "上方", "from.Bottom": "下方", "from.Left": "左", "from.Right": "右", edge: "邊緣", seed: "種子" } },
    es: { name: "Aparecer / desaparecer", description: "La imagen aparece o desaparece mediante tramado, dispersión, barrido u opacidad.", labels: { disappear: "Desaparecer", style: "Estilo", "style.Fade": "Opacidad", "style.Dither": "Tramado (Bayer 4×4)", "style.Wipe": "Barrido", "style.Scatter": "Dispersión de píxeles", from: "Barrer desde", "from.Top": "Arriba", "from.Bottom": "Abajo", "from.Left": "Izquierda", "from.Right": "Derecha", edge: "Borde", seed: "Semilla" } },
    fr: { name: "Apparition / disparition", description: "L'image apparaît ou disparaît par tramage, dispersion, balayage ou opacité.", labels: { disappear: "Disparition", style: "Style", "style.Fade": "Opacité", "style.Dither": "Tramage (Bayer 4×4)", "style.Wipe": "Balayage", "style.Scatter": "Dispersion de pixels", from: "Balayer depuis", "from.Top": "Haut", "from.Bottom": "Bas", "from.Left": "Gauche", "from.Right": "Droite", edge: "Bord", seed: "Graine" } },
    de: { name: "Erscheinen / Verschwinden", description: "Das Bild erscheint oder verschwindet per Dither, Streuung, Wischen oder Deckkraft.", labels: { disappear: "Verschwinden", style: "Stil", "style.Fade": "Deckkraft", "style.Dither": "Dither (4×4 Bayer)", "style.Wipe": "Wischen", "style.Scatter": "Pixel-Streuung", from: "Wischen von", "from.Top": "Oben", "from.Bottom": "Unten", "from.Left": "Links", "from.Right": "Rechts", edge: "Rand", seed: "Seed" } },
    "pt-BR": { name: "Aparecer / Desaparecer", description: "A imagem aparece ou desaparece via pontilhado, dispersão, cortina ou opacidade.", labels: { disappear: "Desaparecer", style: "Estilo", "style.Fade": "Opacidade", "style.Dither": "Pontilhado (Bayer 4×4)", "style.Wipe": "Cortina", "style.Scatter": "Dispersão de pixels", from: "Cortina a partir de", "from.Top": "Topo", "from.Bottom": "Base", "from.Left": "Esquerda", "from.Right": "Direita", edge: "Borda", seed: "Semente" } },
    ru: { name: "Появление / исчезновение", description: "Изображение появляется или исчезает через дизеринг, разброс, вытеснение или непрозрачность.", labels: { disappear: "Исчезновение", style: "Стиль", "style.Fade": "Непрозрачность", "style.Dither": "Дизеринг (Байер 4×4)", "style.Wipe": "Вытеснение", "style.Scatter": "Разброс пикселей", from: "Вытеснение от", "from.Top": "Верх", "from.Bottom": "Низ", "from.Left": "Слева", "from.Right": "Справа", edge: "Край", seed: "Зерно" } },
    tr: { name: "Belirme / kaybolma", description: "Resim dither, saçılma, silme veya opaklıkla belirir ya da kaybolur.", labels: { disappear: "Kaybol", style: "Stil", "style.Fade": "Opaklık", "style.Dither": "Dither (4×4 Bayer)", "style.Wipe": "Silme", "style.Scatter": "Piksel saçılması", from: "Silme başlangıcı", "from.Top": "Üst", "from.Bottom": "Alt", "from.Left": "Sol", "from.Right": "Sağ", edge: "Kenar", seed: "Tohum" } },
  },
  animated: true,
  easing: "Linear",
  previewChick: "original",
  settings: [
    { key: "disappear", label: "사라지기", type: "bool", default: false },
    {
      key: "style", label: "방식", type: "choice", default: "Dither",
      choices: [
        { value: "Fade", label: "투명도" }, { value: "Dither", label: "디더 (4×4 Bayer)" },
        { value: "Wipe", label: "쓸기" }, { value: "Scatter", label: "픽셀 흩어짐" },
      ],
    },
    {
      key: "from", label: "쓸기 시작", type: "choice", default: "Top",
      choices: [{ value: "Top", label: "위" }, { value: "Bottom", label: "아래" }, { value: "Left", label: "왼쪽" }, { value: "Right", label: "오른쪽" }],
    },
    { key: "edge", label: "가장자리", type: "int", min: 0, max: 2, default: 1 },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1 },
  ],
  render(img, ctx, s) {
    // 보임: 나타나기는 진행 그대로, 사라지기는 1 − 진행
    const v = Math.min(1, Math.max(0, s.disappear ? 1 - ctx.progress : ctx.progress));
    if (v >= 1) return;
    const w = img.width, h = img.height, d = img.data;
    if (v <= 0) {
      for (let i = 0; i < d.length; i++) d[i] = 0;
      return;
    }
    // 무늬·무작위는 원본 왼쪽 위 기준 자리(여백과 관계없음)
    const left = ctx.source.x, top = ctx.source.y;

    if (s.style === "Fade") {
      for (let i = 0; i < d.length; i += 4) {
        const a = d[i + 3];
        if (a === 0) continue;
        // C#의 AwayFromZero 반올림(양수라 Math.round와 같음). 0이 되면 완전 투명
        const alpha = Math.round(a * v);
        if (alpha === 0) {
          d[i] = 0;
          d[i + 1] = 0;
          d[i + 2] = 0;
        }
        d[i + 3] = alpha;
      }
      return;
    }

    if (s.style === "Dither") {
      // 4×4 Bayer 문턱 (b + ½)/16이 보임 이상인 칸은 지운다(투명한 칸도)
      for (let y = 0; y < h; y++)
        for (let x = 0; x < w; x++)
          if ((ctx.bayer4(x - left, y - top) + 0.5) / 16 >= v) {
            const i = (y * w + x) * 4;
            d[i] = 0;
            d[i + 1] = 0;
            d[i + 2] = 0;
            d[i + 3] = 0;
          }
      return;
    }

    if (s.style === "Scatter") {
      const seed = s.seed;
      for (let y = 0; y < h; y++)
        for (let x = 0; x < w; x++) {
          const i = (y * w + x) * 4;
          if (d[i + 3] !== 0 && ctx.hash(x - left, y - top, seed, 31) >= v) {
            d[i] = 0;
            d[i + 1] = 0;
            d[i + 2] = 0;
            d[i + 3] = 0;
          }
        }
      return;
    }

    // 쓸기: 보이는 그림 범위
    let bl = w, bt = h, br = 0, bb = 0;
    for (let y = 0; y < h; y++) {
      const row = y * w * 4 + 3;
      let first = 0;
      while (first < w && d[row + first * 4] === 0) first++;
      if (first === w) continue;
      let last = w - 1;
      while (d[row + last * 4] === 0) last--;
      if (first < bl) bl = first;
      if (last + 1 > br) br = last + 1;
      if (y < bt) bt = y;
      bb = y + 1;
    }
    if (br <= bl) return;
    // 시작 쪽부터 잰 자리 p, 선 c = v × (길이 + 가장자리). p + ½ < c − 가장자리면 보임, 가장자리 안이면 2×2 디더, 그 밖은 지움
    const vertical = s.from === "Top" || s.from === "Bottom";
    const length = vertical ? bb - bt : br - bl, edge = s.edge;
    const c = v * (length + edge);
    for (let y = bt; y < bb; y++)
      for (let x = bl; x < br; x++) {
        const i = (y * w + x) * 4;
        if (d[i + 3] === 0) continue;
        let p = 0;
        if (s.from === "Top") p = y - bt;
        else if (s.from === "Bottom") p = bb - 1 - y;
        else if (s.from === "Left") p = x - bl;
        else p = br - 1 - x;
        if (s.disappear) p = length - 1 - p;
        const inside = c - (p + 0.5); // 선에서 안쪽으로 얼마나(px)
        if (inside > edge) continue;
        if (inside > 0) {
          // 가장자리 1px = 50%, 2px = 선 쪽 25%·안쪽 75%
          const level = edge === 1 ? 0.5 : inside > 1 ? 0.75 : 0.25;
          if (ctx.bayer2(x - left, y - top) + 0.5 < level * 4) continue;
        }
        d[i] = 0;
        d[i + 1] = 0;
        d[i + 2] = 0;
        d[i + 3] = 0;
      }
  },
});
