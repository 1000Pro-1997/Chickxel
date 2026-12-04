// 깜빡이기(BlinkRender)를 JS로 옮긴 공식 스크립트 효과. 같은 설정이면 C# 결과와 픽셀 단위로 같아야 한다.
effect({
  name: "깜빡이기",
  language: "ko",
  description: "보였다 숨었다를 되풀이합니다(무적 시간 표시 등).",
  translations: {
    ko: {
      name: "깜빡이기",
      description: "보였다 숨었다를 되풀이합니다(무적 시간 표시 등).",
      labels: {
        timing: "간격", "timing.Frames": "프레임 수로", "timing.Count": "범위 안 횟수로", onFrames: "보임 프레임", offFrames: "숨김 프레임",
        count: "횟수", hide: "숨김 방식", "hide.Transparent": "완전 투명", "hide.Translucent": "반투명", "hide.Dither": "디더 50%", opacity: "불투명도",
      },
    },
    en: {
      name: "Blink",
      description: "Repeatedly shows and hides (e.g. to indicate invincibility frames).",
      labels: {
        timing: "Interval", "timing.Frames": "By frame count", "timing.Count": "By count in range", onFrames: "Visible frames", offFrames: "Hidden frames",
        count: "Count", hide: "Hide style", "hide.Transparent": "Fully transparent", "hide.Translucent": "Translucent", "hide.Dither": "Dither 50%", opacity: "Opacity",
      },
    },
    ja: { name: "点滅", description: "表示と非表示を繰り返します（無敵時間の表現など）。", labels: { timing: "間隔", "timing.Frames": "フレーム数で", "timing.Count": "範囲内の回数で", onFrames: "表示フレーム数", offFrames: "非表示フレーム数", count: "回数", hide: "非表示の方法", "hide.Transparent": "完全に透明", "hide.Translucent": "半透明", "hide.Dither": "ディザー 50%", opacity: "不透明度" } },
    "zh-Hans": { name: "闪烁", description: "反复显示和隐藏（例如表示无敌帧）。", labels: { timing: "间隔", "timing.Frames": "按帧数", "timing.Count": "按范围内次数", onFrames: "显示帧数", offFrames: "隐藏帧数", count: "次数", hide: "隐藏方式", "hide.Transparent": "完全透明", "hide.Translucent": "半透明", "hide.Dither": "抖动 50%", opacity: "不透明度" } },
    "zh-Hant": { name: "閃爍", description: "反覆顯示與隱藏（例如表示無敵影格）。", labels: { timing: "間隔", "timing.Frames": "依影格數", "timing.Count": "依範圍內次數", onFrames: "顯示影格數", offFrames: "隱藏影格數", count: "數量", hide: "隱藏樣式", "hide.Transparent": "完全透明", "hide.Translucent": "半透明", "hide.Dither": "遞色 50%", opacity: "不透明度" } },
    es: { name: "Parpadeo", description: "Se muestra y oculta repetidamente (p. ej., para indicar frames de invencibilidad).", labels: { timing: "Intervalo", "timing.Frames": "Por número de frames", "timing.Count": "Por cantidad en el rango", onFrames: "Frames visibles", offFrames: "Frames ocultos", count: "Cantidad", hide: "Estilo de ocultación", "hide.Transparent": "Totalmente transparente", "hide.Translucent": "Translúcido", "hide.Dither": "Tramado 50%", opacity: "Opacidad" } },
    fr: { name: "Clignotement", description: "Affiche et masque en alternance (par ex. pour les frames d'invincibilité).", labels: { timing: "Intervalle", "timing.Frames": "Par nombre de frames", "timing.Count": "Par nombre dans la plage", onFrames: "Frames visibles", offFrames: "Frames masquées", count: "Nombre", hide: "Style de masquage", "hide.Transparent": "Totalement transparent", "hide.Translucent": "Translucide", "hide.Dither": "Tramage 50%", opacity: "Opacité" } },
    de: { name: "Blinken", description: "Wird wiederholt ein- und ausgeblendet (z. B. für Unverwundbarkeits-Frames).", labels: { timing: "Intervall", "timing.Frames": "Nach Frame-Anzahl", "timing.Count": "Nach Anzahl im Bereich", onFrames: "Sichtbare Frames", offFrames: "Versteckte Frames", count: "Anzahl", hide: "Versteckstil", "hide.Transparent": "Voll transparent", "hide.Translucent": "Durchscheinend", "hide.Dither": "Dither 50%", opacity: "Deckkraft" } },
    "pt-BR": { name: "Piscar", description: "Mostra e oculta repetidamente (ex.: para indicar quadros de invencibilidade).", labels: { timing: "Intervalo", "timing.Frames": "Por número de quadros", "timing.Count": "Por quantidade no intervalo", onFrames: "Quadros visíveis", offFrames: "Quadros ocultos", count: "Quantidade", hide: "Estilo de ocultação", "hide.Transparent": "Totalmente transparente", "hide.Translucent": "Translúcido", "hide.Dither": "Pontilhado 50%", opacity: "Opacidade" } },
    ru: { name: "Мигание", description: "Многократно показывает и скрывает (например, для кадров неуязвимости).", labels: { timing: "Интервал", "timing.Frames": "По числу кадров", "timing.Count": "По числу в диапазоне", onFrames: "Видимые кадры", offFrames: "Скрытые кадры", count: "Количество", hide: "Стиль скрытия", "hide.Transparent": "Полностью прозрачный", "hide.Translucent": "Полупрозрачный", "hide.Dither": "Дизеринг 50%", opacity: "Непрозрачность" } },
    tr: { name: "Yanıp sönme", description: "Tekrar tekrar gösterir ve gizler (örn. dokunulmazlık karelerini belirtmek için).", labels: { timing: "Aralık", "timing.Frames": "Kare sayısına göre", "timing.Count": "Aralıktaki sayıya göre", onFrames: "Görünür kareler", offFrames: "Gizli kareler", count: "Sayı", hide: "Gizleme stili", "hide.Transparent": "Tamamen saydam", "hide.Translucent": "Yarı saydam", "hide.Dither": "Dither %50", opacity: "Opaklık" } },
  },
  animated: true,
  easing: "Linear",
  previewChick: "ninja",
  // 숨는 프레임은 범위 안 프레임 번호로만 정한다(빠르기 곡선·반복을 쓰지 않음)
  motion: false,
  settings: [
    {
      key: "timing", label: "간격", type: "choice", default: "Frames",
      choices: [{ value: "Frames", label: "프레임 수로" }, { value: "Count", label: "범위 안 횟수로" }],
    },
    { key: "onFrames", label: "보임 프레임", type: "int", min: 1, max: 16, default: 1 },
    { key: "offFrames", label: "숨김 프레임", type: "int", min: 1, max: 16, default: 1 },
    { key: "count", label: "횟수", type: "int", min: 1, max: 16, default: 4 },
    {
      key: "hide", label: "숨김 방식", type: "choice", default: "Transparent",
      choices: [{ value: "Transparent", label: "완전 투명" }, { value: "Translucent", label: "반투명" }, { value: "Dither", label: "디더 50%" }],
    },
    { key: "opacity", label: "불투명도", type: "int", min: 0, max: 100, default: 40 },
  ],
  render(img, ctx, s) {
    // 프레임 수로: 범위 안 몇 번째 프레임 s에서 s mod (보임 + 숨김) ≥ 보임이면 숨김.
    // 횟수로: 범위의 프레임 n개를 2 × 횟수 칸으로 나눠 ⌊s × 2 × 횟수 / n⌋이 홀수면 숨김(빠르기 곡선·반복과 무관)
    const hidden = s.timing === "Frames"
      ? ctx.step % (s.onFrames + s.offFrames) >= s.onFrames
      : (Math.trunc(ctx.step * 2 * s.count / (ctx.span + 1)) & 1) === 1;
    if (!hidden) return;
    const w = img.width, h = img.height, d = img.data;
    if (s.hide === "Transparent") {
      for (let i = 0; i < d.length; i++) d[i] = 0;
    } else if (s.hide === "Translucent") {
      for (let i = 0; i < d.length; i += 4) {
        const a = d[i + 3];
        if (a === 0) continue;
        const alpha = Math.trunc((a * s.opacity + 50) / 100);
        if (alpha === 0) {
          d[i] = 0;
          d[i + 1] = 0;
          d[i + 2] = 0;
        }
        d[i + 3] = alpha;
      }
    } else {
      // 바둑판 칸만 남긴다. 원본 왼쪽 위 기준이라 앞 효과가 여백을 넓혀도 무늬가 그대로
      for (let y = 0; y < h; y++) {
        const offset = y - ctx.source.y - ctx.source.x;
        for (let x = 0; x < w; x++) {
          if (((x + offset) & 1) === 0) continue;
          const i = (y * w + x) * 4;
          d[i] = 0;
          d[i + 1] = 0;
          d[i + 2] = 0;
          d[i + 3] = 0;
        }
      }
    }
  },
});
