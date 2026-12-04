// 색조 보정(ColorAdjustRender)을 JS로 옮긴 공식 스크립트 효과. 같은 설정이면 C# 결과와 픽셀 단위로 같아야 한다.
effect({
  name: "색조 보정",
  language: "ko",
  description: "흑백·세피아·색조 이동·밝기·대비·채도로 색을 바꿉니다(그림은 그대로).",
  translations: {
    ko: {
      name: "색조 보정",
      description: "흑백·세피아·색조 이동·밝기·대비·채도로 색을 바꿉니다(그림은 그대로).",
      labels: {
        mode: "방식", "mode.Grayscale": "흑백", "mode.Sepia": "세피아", "mode.HueShift": "색조 이동", "mode.BrightnessContrast": "밝기·대비",
        "mode.Saturation": "채도", amount: "양", hue: "색상", brightness: "밝기", contrast: "대비", saturation: "채도",
      },
    },
    en: {
      name: "Color adjustment",
      description: "Changes colors with grayscale, sepia, hue shift, brightness, contrast, and saturation (image unchanged).",
      labels: {
        mode: "Style", "mode.Grayscale": "Grayscale", "mode.Sepia": "Sepia", "mode.HueShift": "Hue shift", "mode.BrightnessContrast": "Brightness/contrast",
        "mode.Saturation": "Saturation", amount: "Amount", hue: "Hue", brightness: "Brightness", contrast: "Contrast", saturation: "Saturation",
      },
    },
    ja: { name: "色調補正", description: "グレースケール、セピア、色相シフト、明るさ、コントラスト、彩度で色を変えます（画像の形は変わりません）。", labels: { mode: "スタイル", "mode.Grayscale": "グレースケール", "mode.Sepia": "セピア", "mode.HueShift": "色相シフト", "mode.BrightnessContrast": "明るさ/コントラスト", "mode.Saturation": "彩度", amount: "量", hue: "色相", brightness: "明るさ", contrast: "コントラスト", saturation: "彩度" } },
    "zh-Hans": { name: "颜色调整", description: "通过灰度、褐色调、色相偏移、亮度、对比度和饱和度改变颜色（图像不变）。", labels: { mode: "样式", "mode.Grayscale": "灰度", "mode.Sepia": "褐色调", "mode.HueShift": "色相偏移", "mode.BrightnessContrast": "亮度/对比度", "mode.Saturation": "饱和度", amount: "量", hue: "色相", brightness: "亮度", contrast: "对比度", saturation: "饱和度" } },
    "zh-Hant": { name: "色彩調整", description: "以灰階、懷舊、色相偏移、亮度、對比與飽和度改變顏色（圖片本身不變）。", labels: { mode: "樣式", "mode.Grayscale": "灰階", "mode.Sepia": "懷舊", "mode.HueShift": "色相偏移", "mode.BrightnessContrast": "亮度／對比", "mode.Saturation": "飽和度", amount: "量", hue: "色相", brightness: "亮度", contrast: "對比", saturation: "飽和度" } },
    es: { name: "Ajuste de color", description: "Cambia los colores con escala de grises, sepia, cambio de tono, brillo, contraste y saturación (la imagen no cambia).", labels: { mode: "Estilo", "mode.Grayscale": "Escala de grises", "mode.Sepia": "Sepia", "mode.HueShift": "Cambio de tono", "mode.BrightnessContrast": "Brillo/contraste", "mode.Saturation": "Saturación", amount: "Cantidad", hue: "Tono", brightness: "Brillo", contrast: "Contraste", saturation: "Saturación" } },
    fr: { name: "Réglage des couleurs", description: "Modifie les couleurs : niveaux de gris, sépia, décalage de teinte, luminosité, contraste et saturation (image inchangée).", labels: { mode: "Style", "mode.Grayscale": "Niveaux de gris", "mode.Sepia": "Sépia", "mode.HueShift": "Décalage de teinte", "mode.BrightnessContrast": "Luminosité/contraste", "mode.Saturation": "Saturation", amount: "Quantité", hue: "Teinte", brightness: "Luminosité", contrast: "Contraste", saturation: "Saturation" } },
    de: { name: "Farbanpassung", description: "Ändert Farben per Graustufen, Sepia, Farbtonverschiebung, Helligkeit, Kontrast und Sättigung (Bild unverändert).", labels: { mode: "Stil", "mode.Grayscale": "Graustufen", "mode.Sepia": "Sepia", "mode.HueShift": "Farbtonverschiebung", "mode.BrightnessContrast": "Helligkeit/Kontrast", "mode.Saturation": "Sättigung", amount: "Menge", hue: "Farbton", brightness: "Helligkeit", contrast: "Kontrast", saturation: "Sättigung" } },
    "pt-BR": { name: "Ajuste de Cor", description: "Altera as cores com escala de cinza, sépia, matiz, brilho, contraste e saturação (imagem inalterada).", labels: { mode: "Estilo", "mode.Grayscale": "Escala de cinza", "mode.Sepia": "Sépia", "mode.HueShift": "Deslocar matiz", "mode.BrightnessContrast": "Brilho/contraste", "mode.Saturation": "Saturação", amount: "Quantidade", hue: "Matiz", brightness: "Brilho", contrast: "Contraste", saturation: "Saturação" } },
    ru: { name: "Коррекция цвета", description: "Меняет цвета: оттенки серого, сепия, сдвиг тона, яркость, контраст и насыщенность (изображение не меняется).", labels: { mode: "Стиль", "mode.Grayscale": "Оттенки серого", "mode.Sepia": "Сепия", "mode.HueShift": "Сдвиг тона", "mode.BrightnessContrast": "Яркость/контраст", "mode.Saturation": "Насыщенность", amount: "Количество", hue: "Тон", brightness: "Яркость", contrast: "Контраст", saturation: "Насыщенность" } },
    tr: { name: "Renk ayarı", description: "Gri tonlama, sepya, ton kaydırma, parlaklık, kontrast ve doygunlukla renkleri değiştirir (resim değişmez).", labels: { mode: "Stil", "mode.Grayscale": "Gri tonlama", "mode.Sepia": "Sepya", "mode.HueShift": "Ton kaydırma", "mode.BrightnessContrast": "Parlaklık/kontrast", "mode.Saturation": "Doygunluk", amount: "Miktar", hue: "Renk tonu", brightness: "Parlaklık", contrast: "Kontrast", saturation: "Doygunluk" } },
  },
  animated: false,
  previewChick: "palette",
  settings: [
    {
      key: "mode", label: "방식", type: "choice", default: "Grayscale",
      choices: [
        { value: "Grayscale", label: "흑백" }, { value: "Sepia", label: "세피아" }, { value: "HueShift", label: "색조 이동" },
        { value: "BrightnessContrast", label: "밝기·대비" }, { value: "Saturation", label: "채도" },
      ],
    },
    { key: "amount", label: "양", type: "int", min: 0, max: 100, default: 100 },
    { key: "hue", label: "색상", type: "int", min: -180, max: 180, default: 30 },
    { key: "brightness", label: "밝기", type: "int", min: -100, max: 100, default: 0 },
    { key: "contrast", label: "대비", type: "int", min: -100, max: 100, default: 0 },
    { key: "saturation", label: "채도", type: "int", min: -100, max: 100, default: 50 },
  ],
  render(img, ctx, s) {
    // 방식마다 쓰는 값만 쓴다. 바뀌지 않는 값이면 그대로
    const gray = s.mode === "Grayscale", sepia = s.mode === "Sepia", hueShift = s.mode === "HueShift";
    const brightnessContrast = s.mode === "BrightnessContrast";
    if ((gray || sepia) && s.amount <= 0) return;
    if (hueShift && s.hue % 360 === 0) return;
    if (brightnessContrast && s.brightness === 0 && s.contrast === 0) return;
    if (!gray && !sepia && !hueShift && !brightnessContrast && s.saturation === 0) return;

    // 흑백·세피아 쪽으로 섞는 양(C# 정수 나눗셈 = 버림, 모두 0 이상)
    const amount = Math.trunc((s.amount * 255 + 50) / 100);
    const mix = (v, c) => Math.trunc((v * (255 - amount) + c * amount + 127) / 255);
    // C#의 AwayFromZero 반올림 뒤 0~255: 음수 쪽 차이는 0으로 잘려 사라진다
    const clamp = (v) => Math.min(255, Math.max(0, Math.round(v)));
    const contrast = 1 + s.contrast / 100, add = s.brightness * 255 / 100, saturation = 1 + s.saturation / 100;
    const d = img.data;
    for (let i = 0; i < d.length; i += 4) {
      if (d[i + 3] === 0) continue;
      const r = d[i], g = d[i + 1], b = d[i + 2];
      if (gray) {
        const l = clamp(0.299 * r + 0.587 * g + 0.114 * b);
        d[i] = mix(r, l);
        d[i + 1] = mix(g, l);
        d[i + 2] = mix(b, l);
      } else if (sepia) {
        d[i] = mix(r, clamp(0.393 * r + 0.769 * g + 0.189 * b));
        d[i + 1] = mix(g, clamp(0.349 * r + 0.686 * g + 0.168 * b));
        d[i + 2] = mix(b, clamp(0.272 * r + 0.534 * g + 0.131 * b));
      } else if (hueShift) {
        // Color32.ToHsv/FromHsv와 같은 float 계산
        const hsv = rgbToHsv(r, g, b);
        const c = hsvToRgb(hsv.h + s.hue, hsv.s, hsv.v);
        d[i] = c.r;
        d[i + 1] = c.g;
        d[i + 2] = c.b;
      } else if (brightnessContrast) {
        d[i] = clamp((r - 128) * contrast + 128 + add);
        d[i + 1] = clamp((g - 128) * contrast + 128 + add);
        d[i + 2] = clamp((b - 128) * contrast + 128 + add);
      } else {
        const l = 0.299 * r + 0.587 * g + 0.114 * b;
        d[i] = clamp(l + (r - l) * saturation);
        d[i + 1] = clamp(l + (g - l) * saturation);
        d[i + 2] = clamp(l + (b - l) * saturation);
      }
    }
  },
});
