// 색 바꾸기(PaletteSwapRender)를 JS로 옮긴 공식 스크립트 효과. 같은 설정·그라데이션이면 C# 결과와 픽셀 단위로 같아야 한다.
effect({
  name: "색 바꾸기",
  language: "ko",
  description: "고른 색을 다른 색으로 바꿉니다(팔레트 스왑 — 같은 그림의 색만 다른 버전).",
  translations: {
    ko: {
      name: "색 바꾸기",
      description: "고른 색을 다른 색으로 바꿉니다(팔레트 스왑 — 같은 그림의 색만 다른 버전).",
      labels: { pairs: "원본 → 대상", tolerance: "허용 차이" },
    },
    en: {
      name: "Palette swap",
      description: "Swaps chosen colors for other colors (palette swap — the same image in different colors).",
      labels: { pairs: "Source → target", tolerance: "Tolerance" },
    },
    ja: { name: "パレットスワップ", description: "選んだ色を別の色に入れ替えます（パレットスワップ — 同じ画像を別の色で）。", labels: { pairs: "元の色 → 置換後の色", tolerance: "許容範囲" } },
    "zh-Hans": { name: "调色板替换", description: "将所选颜色换成其他颜色（调色板替换，同一图像换色）。", labels: { pairs: "原色 → 目标色", tolerance: "容差" } },
    "zh-Hant": { name: "調色盤替換", description: "將所選顏色換成其他顏色（調色盤替換，同一張圖換不同配色）。", labels: { pairs: "來源 → 目標", tolerance: "容差" } },
    es: { name: "Cambio de paleta", description: "Cambia los colores elegidos por otros (cambio de paleta: la misma imagen en otros colores).", labels: { pairs: "Origen → destino", tolerance: "Tolerancia" } },
    fr: { name: "Échange de palette", description: "Remplace les couleurs choisies par d'autres (échange de palette : la même image en d'autres couleurs).", labels: { pairs: "Source → cible", tolerance: "Tolérance" } },
    de: { name: "Farbtausch", description: "Tauscht gewählte Farben gegen andere (Palette-Swap – dasselbe Bild in anderen Farben).", labels: { pairs: "Quelle → Ziel", tolerance: "Toleranz" } },
    "pt-BR": { name: "Troca de Paleta", description: "Troca as cores escolhidas por outras (troca de paleta — a mesma imagem em cores diferentes).", labels: { pairs: "Origem → destino", tolerance: "Tolerância" } },
    ru: { name: "Замена палитры", description: "Заменяет выбранные цвета другими (замена палитры — то же изображение в других цветах).", labels: { pairs: "Источник → цель", tolerance: "Допуск" } },
    tr: { name: "Palet değiştirme", description: "Seçilen renkleri başka renklerle değiştirir (palet değiştirme — aynı resim farklı renklerde).", labels: { pairs: "Kaynak → hedef", tolerance: "Tolerans" } },
  },
  animated: false,
  previewChick: "original",
  settings: [
    { key: "pairs", label: "원본 → 대상", type: "colorPairs", min: 0, max: 64, default: [] },
    { key: "tolerance", label: "허용 차이", type: "int", min: 0, max: 255, default: 0 },
  ],
  render(img, ctx, s) {
    const n = s.pairs.length;
    if (n === 0) return;
    const tol = s.tolerance, d = img.data, w = img.width, h = img.height;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = (y * w + x) * 4;
        const a = d[i + 3];
        if (a === 0) continue;
        const r = d[i], g = d[i + 1], b = d[i + 2];
        // 위의 쌍부터 처음 맞는 쌍 하나만(바꾼 색을 다시 바꾸지 않음)
        for (let j = 0; j < n; j++) {
          const from = ctx.pairColor("pairs", j, "from", x, y);
          // 그라데이션에서 고른 알파 0 = 그 자리는 맞추지 않음(단색 알파는 보지 않음)
          if (from.a === 0 && ctx.hasGradient("pairs", j, "from")) continue;
          if (Math.abs(r - from.r) > tol || Math.abs(g - from.g) > tol || Math.abs(b - from.b) > tol) continue;
          const to = ctx.pairColor("pairs", j, "to", x, y);
          if (ctx.hasGradient("pairs", j, "to")) {
            // 그라데이션: 고른 알파만큼 RGB를 섞는다(픽셀 알파는 그대로)
            const k = to.a;
            if (k > 0) {
              d[i] = Math.trunc((r * (255 - k) + to.r * k + 127) / 255);
              d[i + 1] = Math.trunc((g * (255 - k) + to.g * k + 127) / 255);
              d[i + 2] = Math.trunc((b * (255 - k) + to.b * k + 127) / 255);
            }
          } else {
            // 단색: RGB = 대상, 알파 = 픽셀 알파 × 대상 알파 / 255(대상 알파 0 = 지우기)
            d[i] = to.r;
            d[i + 1] = to.g;
            d[i + 2] = to.b;
            d[i + 3] = Math.trunc((a * to.a + 127) / 255);
          }
          break;
        }
      }
    }
  },
});
