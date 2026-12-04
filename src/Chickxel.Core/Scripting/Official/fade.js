// 페이드 인·아웃(FadeRender)을 JS로 옮긴 공식 스크립트 효과. 같은 설정이면 C# 결과와 픽셀 단위로 같아야 한다.
effect({
  name: "페이드 인·아웃",
  language: "ko",
  description: "프레임 범위 동안 그림 전체의 투명도를 점차 높이거나 낮춥니다.",
  translations: {
    ko: {
      name: "페이드 인·아웃",
      description: "프레임 범위 동안 그림 전체의 투명도를 점차 높이거나 낮춥니다.",
      labels: { fadeOut: "페이드 아웃" },
    },
    en: {
      name: "Fade in · out",
      description: "Gradually raises or lowers the opacity of the whole image over the frame range.",
      labels: { fadeOut: "Fade out" },
    },
    ja: { name: "フェードイン・アウト", description: "フレーム範囲にわたって画像全体の不透明度を徐々に上げ下げします。", labels: { fadeOut: "フェードアウト" } },
    "zh-Hans": { name: "淡入 · 淡出", description: "在帧范围内逐渐提高或降低整个图像的不透明度。", labels: { fadeOut: "淡出" } },
    "zh-Hant": { name: "淡入·淡出", description: "在影格範圍內逐漸提高或降低整張圖片的不透明度。", labels: { fadeOut: "淡出" } },
    es: { name: "Aparecer · desvanecer", description: "Sube o baja gradualmente la opacidad de toda la imagen a lo largo del rango de frames.", labels: { fadeOut: "Desvanecerse" } },
    fr: { name: "Fondu entrant · sortant", description: "Augmente ou réduit progressivement l'opacité de toute l'image sur la plage de frames.", labels: { fadeOut: "Fondu sortant" } },
    de: { name: "Ein- · Ausblenden", description: "Erhöht oder senkt die Deckkraft des ganzen Bildes allmählich über den Frame-Bereich.", labels: { fadeOut: "Ausblenden" } },
    "pt-BR": { name: "Aparecer · Sumir", description: "Aumenta ou diminui gradualmente a opacidade da imagem inteira ao longo do intervalo de quadros.", labels: { fadeOut: "Esmaecer" } },
    ru: { name: "Появление · исчезновение", description: "Плавно повышает или понижает непрозрачность всего изображения в диапазоне кадров.", labels: { fadeOut: "Исчезание" } },
    tr: { name: "Belirme · solma", description: "Kare aralığı boyunca tüm resmin opaklığını kademeli olarak artırır veya azaltır.", labels: { fadeOut: "Solarak kaybol" } },
  },
  animated: true,
  easing: "Linear",
  previewChick: "original",
  settings: [
    { key: "fadeOut", label: "페이드 아웃", type: "bool", default: false },
  ],
  render(img, ctx, s) {
    // 보이는 정도: 페이드 인은 진행 그대로, 페이드 아웃은 1 − 진행
    const visibility = s.fadeOut ? 1 - ctx.progress : ctx.progress;
    if (visibility >= 1) return;
    const d = img.data;
    if (visibility <= 0) {
      for (let i = 0; i < d.length; i++) d[i] = 0;
      return;
    }
    for (let i = 0; i < d.length; i += 4) {
      const a = d[i + 3];
      if (a === 0) continue;
      // C#의 AwayFromZero 반올림: 양수에서는 Math.round(.5는 위로)와 같다. 0이 되면 완전 투명(RGB도 0)
      const alpha = Math.round(a * visibility);
      if (alpha === 0) {
        d[i] = 0;
        d[i + 1] = 0;
        d[i + 2] = 0;
      }
      d[i + 3] = alpha;
    }
  },
});
