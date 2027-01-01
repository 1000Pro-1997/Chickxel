// 펑 연기: 그림 가운데에서 외곽선 두른 동글동글한 연기 뭉치가 둥글게 터져 나와 커지고 퍼지다 작아져 사라진다.
// 사라지기/나타나기 모드는 연기가 그림을 덮은 순간 그림을 지우거나 보여 준다.
effect({
  name: "펑 연기",
  language: "ko",
  description: "그림 가운데에서 만화 같은 동글동글한 연기가 펑 터져 퍼지다 사라집니다. 연기 속에서 그림이 사라지거나 나타나게 할 수 있어 등장·퇴장·변신에 씁니다.",
  tags: ["smoke", "poof", "cartoon", "vanish", "appear", "teleport"],
  translations: {
    en: {
      name: "Cartoon poof",
      description: "Round cartoon smoke puffs burst from the center of the image, spread and vanish. The image can disappear or appear inside the smoke, for entrances, exits and transformations.",
      labels: {
        mode: "Mode", "mode.disappear": "Disappear", "mode.appear": "Appear", "mode.puff": "Smoke only",
        count: "Puff count", size: "Puff size", spread: "Spread distance", rise: "Drift up", stars: "Twinkle stars", seed: "Seed",
        fillColor: "Smoke color", shadeColor: "Shade color", outlineColor: "Outline color", starColor: "Star color",
        "group:동작": "Behavior", "group:모양": "Shape", "group:색": "Colors",
      },
    },
    ja: {
      name: "ボワン煙", description: "画像の中心から漫画風の丸い煙がボワンと弾けて広がり、消えます。煙の中で画像を消したり出したりでき、登場・退場・変身に。",
      labels: {
        mode: "モード", "mode.disappear": "消える", "mode.appear": "現れる", "mode.puff": "煙だけ",
        count: "煙の数", size: "煙の大きさ", spread: "広がる距離", rise: "上へ流れる", stars: "キラキラ星", seed: "シード",
        fillColor: "煙の色", shadeColor: "影の色", outlineColor: "輪郭の色", starColor: "星の色",
        "group:동작": "動作", "group:모양": "形", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "卡通噗烟", description: "从图像中心噗地冒出圆滚滚的卡通烟团，扩散后消失。可让图像在烟中消失或出现，用于登场、退场和变身。",
      labels: {
        mode: "模式", "mode.disappear": "消失", "mode.appear": "出现", "mode.puff": "仅烟雾",
        count: "烟团数量", size: "烟团大小", spread: "扩散距离", rise: "向上飘", stars: "闪烁星星", seed: "随机种子",
        fillColor: "烟雾颜色", shadeColor: "阴影颜色", outlineColor: "轮廓颜色", starColor: "星星颜色",
        "group:동작": "行为", "group:모양": "形状", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "卡通噗煙", description: "從圖像中心噗地冒出圓滾滾的卡通煙團，擴散後消失。可讓圖像在煙中消失或出現，用於登場、退場與變身。",
      labels: {
        mode: "模式", "mode.disappear": "消失", "mode.appear": "出現", "mode.puff": "僅煙霧",
        count: "煙團數量", size: "煙團大小", spread: "擴散距離", rise: "向上飄", stars: "閃爍星星", seed: "種子",
        fillColor: "煙霧顏色", shadeColor: "陰影顏色", outlineColor: "輪廓顏色", starColor: "星星顏色",
        "group:동작": "行為", "group:모양": "形狀", "group:색": "顏色",
      },
    },
    es: {
      name: "Puf de humo", description: "Bolitas de humo de dibujo animado estallan desde el centro de la imagen, se esparcen y desaparecen. La imagen puede esfumarse o aparecer en el humo, para entradas, salidas y transformaciones.",
      labels: {
        mode: "Modo", "mode.disappear": "Desaparecer", "mode.appear": "Aparecer", "mode.puff": "Solo humo",
        count: "Número de bolitas", size: "Tamaño de bolitas", spread: "Distancia de dispersión", rise: "Subir", stars: "Estrellitas", seed: "Semilla",
        fillColor: "Color del humo", shadeColor: "Color de sombra", outlineColor: "Color del contorno", starColor: "Color de estrellas",
        "group:동작": "Comportamiento", "group:모양": "Forma", "group:색": "Colores",
      },
    },
    fr: {
      name: "Pouf de fumée", description: "Des boules de fumée façon dessin animé jaillissent du centre de l'image, s'étalent et disparaissent. L'image peut disparaître ou apparaître dans la fumée, pour entrées, sorties et transformations.",
      labels: {
        mode: "Mode", "mode.disappear": "Disparaître", "mode.appear": "Apparaître", "mode.puff": "Fumée seule",
        count: "Nombre de boules", size: "Taille des boules", spread: "Distance d'étalement", rise: "Monter", stars: "Étoiles scintillantes", seed: "Graine",
        fillColor: "Couleur de fumée", shadeColor: "Couleur d'ombre", outlineColor: "Couleur du contour", starColor: "Couleur des étoiles",
        "group:동작": "Comportement", "group:모양": "Forme", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Cartoon-Puff", description: "Runde Cartoon-Rauchwolken puffen aus der Bildmitte, breiten sich aus und verschwinden. Das Bild kann im Rauch verschwinden oder erscheinen – für Auftritte, Abgänge und Verwandlungen.",
      labels: {
        mode: "Modus", "mode.disappear": "Verschwinden", "mode.appear": "Erscheinen", "mode.puff": "Nur Rauch",
        count: "Anzahl Wölkchen", size: "Wölkchengröße", spread: "Ausbreitung", rise: "Aufsteigen", stars: "Funkelsterne", seed: "Seed",
        fillColor: "Rauchfarbe", shadeColor: "Schattenfarbe", outlineColor: "Konturfarbe", starColor: "Sternfarbe",
        "group:동작": "Verhalten", "group:모양": "Form", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Puf de fumaça", description: "Bolinhas de fumaça de desenho animado estouram do centro da imagem, se espalham e somem. A imagem pode sumir ou aparecer na fumaça, para entradas, saídas e transformações.",
      labels: {
        mode: "Modo", "mode.disappear": "Sumir", "mode.appear": "Aparecer", "mode.puff": "Só fumaça",
        count: "Número de bolinhas", size: "Tamanho das bolinhas", spread: "Distância de espalhamento", rise: "Subir", stars: "Estrelinhas", seed: "Semente",
        fillColor: "Cor da fumaça", shadeColor: "Cor da sombra", outlineColor: "Cor do contorno", starColor: "Cor das estrelas",
        "group:동작": "Comportamento", "group:모양": "Forma", "group:색": "Cores",
      },
    },
    ru: {
      name: "Мультяшный пуф", description: "Из центра изображения с хлопком вылетают круглые мультяшные клубы дыма, расходятся и исчезают. Изображение может исчезнуть или появиться в дыму — для появлений, уходов и превращений.",
      labels: {
        mode: "Режим", "mode.disappear": "Исчезнуть", "mode.appear": "Появиться", "mode.puff": "Только дым",
        count: "Число клубов", size: "Размер клубов", spread: "Дальность разлёта", rise: "Подъём вверх", stars: "Звёздочки", seed: "Зерно",
        fillColor: "Цвет дыма", shadeColor: "Цвет тени", outlineColor: "Цвет контура", starColor: "Цвет звёзд",
        "group:동작": "Поведение", "group:모양": "Форма", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Çizgi film pufu", description: "Resmin ortasından yuvarlak çizgi film duman topları puf diye fırlar, yayılır ve kaybolur. Resim dumanın içinde kaybolabilir ya da belirebilir; giriş, çıkış ve dönüşümler için.",
      labels: {
        mode: "Mod", "mode.disappear": "Kaybol", "mode.appear": "Belir", "mode.puff": "Yalnız duman",
        count: "Duman topu sayısı", size: "Duman topu boyutu", spread: "Yayılma mesafesi", rise: "Yukarı süzülme", stars: "Parıldayan yıldızlar", seed: "Tohum",
        fillColor: "Duman rengi", shadeColor: "Gölge rengi", outlineColor: "Kontur rengi", starColor: "Yıldız rengi",
        "group:동작": "Davranış", "group:모양": "Şekil", "group:색": "Renkler",
      },
    },
    id: {
      name: "Asap puf kartun", description: "Gumpalan asap bulat bergaya kartun meletup dari tengah gambar, menyebar, lalu hilang. Gambar bisa lenyap atau muncul di dalam asap, untuk masuk, keluar, dan berubah wujud.",
      labels: {
        mode: "Mode", "mode.disappear": "Lenyap", "mode.appear": "Muncul", "mode.puff": "Asap saja",
        count: "Jumlah gumpalan", size: "Ukuran gumpalan", spread: "Jarak sebaran", rise: "Melayang naik", stars: "Bintang berkelip", seed: "Seed",
        fillColor: "Warna asap", shadeColor: "Warna bayangan", outlineColor: "Warna garis tepi", starColor: "Warna bintang",
        "group:동작": "Perilaku", "group:모양": "Bentuk", "group:색": "Warna",
      },
    },
    vi: {
      name: "Khói bụp hoạt hình", description: "Những cụm khói tròn kiểu hoạt hình bụp ra từ giữa hình, lan rộng rồi biến mất. Hình có thể biến mất hoặc xuất hiện trong làn khói, dùng cho lúc xuất hiện, rời đi và biến hình.",
      labels: {
        mode: "Chế độ", "mode.disappear": "Biến mất", "mode.appear": "Xuất hiện", "mode.puff": "Chỉ có khói",
        count: "Số cụm khói", size: "Kích thước cụm khói", spread: "Khoảng lan", rise: "Bay lên", stars: "Sao lấp lánh", seed: "Hạt giống",
        fillColor: "Màu khói", shadeColor: "Màu bóng", outlineColor: "Màu viền", starColor: "Màu sao",
        "group:동작": "Hành vi", "group:모양": "Hình dạng", "group:색": "Màu",
      },
    },
    th: {
      name: "ควันปุ๊การ์ตูน", description: "ก้อนควันกลมแบบการ์ตูนพุ่งปุ๊ออกจากกลางภาพ กระจายออกแล้วหายไป ให้ภาพหายไปหรือปรากฏในควันได้ ใช้กับการเข้าฉาก ออกฉาก และการแปลงร่าง",
      labels: {
        mode: "โหมด", "mode.disappear": "หายไป", "mode.appear": "ปรากฏ", "mode.puff": "ควันอย่างเดียว",
        count: "จำนวนก้อนควัน", size: "ขนาดก้อนควัน", spread: "ระยะกระจาย", rise: "ลอยขึ้น", stars: "ดาวระยิบ", seed: "ซีด",
        fillColor: "สีควัน", shadeColor: "สีเงา", outlineColor: "สีเส้นขอบ", starColor: "สีดาว",
        "group:동작": "การทำงาน", "group:모양": "รูปทรง", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "ninja",
  previewFrames: 10,
  settings: [
    { key: "mode", label: "모드", type: "choice", default: "disappear", group: "동작",
      choices: [{ value: "disappear", label: "사라지기" }, { value: "appear", label: "나타나기" }, { value: "puff", label: "연기만" }] },
    { key: "stars", label: "반짝이 별", type: "bool", default: true, group: "동작" },
    { key: "count", label: "연기 뭉치 수", type: "int", min: 3, max: 12, default: 7, group: "모양" },
    { key: "size", label: "뭉치 크기", type: "int", min: 2, max: 12, default: 4, group: "모양" },
    { key: "spread", label: "퍼지는 거리", type: "int", min: 0, max: 32, default: 10, group: "모양" },
    { key: "rise", label: "위로 떠오름", type: "int", min: 0, max: 16, default: 3, group: "모양" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "모양" },
    { key: "fillColor", label: "연기 색", type: "color", default: "#f4f1ea", group: "색" },
    { key: "shadeColor", label: "그늘 색", type: "color", default: "#aca5bd", group: "색" },
    { key: "outlineColor", label: "외곽선 색", type: "color", default: "#3a3346", group: "색" },
    { key: "starColor", label: "별 색", type: "color", default: "#ffe066", group: "색" },
  ],
  // 가운데(그림 중심)에서 퍼지는 거리 + 뭉치 크기(+외곽선)만큼, 위로는 떠오름만큼 더
  padding(s, w, h) {
    const reach = s.spread + Math.ceil(s.size * 1.2) + 2;
    const sx = Math.max(0, reach - Math.floor(w / 2));
    const sy = Math.max(0, reach - Math.floor(h / 2));
    return [sx, sy + s.rise, sx, sy];
  },
  render(img, ctx, s) {
    const p = Math.min(Math.max(ctx.progress, 0), 1);
    const w = img.width, h = img.height, d = img.data;
    const mode = s.mode === "appear" ? 1 : s.mode === "puff" ? 2 : 0;
    const cover = 0.2;

    // 가운데: 보이는 픽셀 범위의 중심(비면 원본 중심)
    let left = w, top = h, right = -1, bottom = -1;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        if (x < left) left = x;
        if (x > right) right = x;
        if (y < top) top = y;
        if (y > bottom) bottom = y;
      }
    }
    let cx = ctx.source.x + ctx.source.w / 2, cy = ctx.source.y + ctx.source.h / 2;
    if (right >= 0) { cx = (left + right + 1) / 2; cy = (top + bottom + 1) / 2; }

    // 연기가 덮는 순간 그림을 지우거나(사라지기) 그 전까지 숨긴다(나타나기)
    if ((mode === 0 && p >= cover) || (mode === 1 && p < cover)) for (let i = 0; i < d.length; i++) d[i] = 0;
    if (p >= 1) return;

    const clamp01 = (v) => Math.min(Math.max(v, 0), 1);
    const easeOut = (v) => 1 - (1 - v) * (1 - v);
    // 0 = 없음, 1 = 외곽선, 2 = 연기, 3 = 그늘. 외곽선은 뭉치 덩어리 바깥에만, 그늘은 뭉치마다 오른쪽 아래 초승달
    const mask = new Uint8Array(w * h);
    const grow = easeOut(clamp01(p / cover));
    const lift = s.rise * easeOut(p);
    const n = s.count;
    const rot = ctx.hash(0, 0, s.seed, 0) * 2 * Math.PI;

    const puff = (px, py, r) => {
      if (r < 0.6) return;
      const x0 = Math.max(0, Math.floor(px - r - 1.5)), x1 = Math.min(w - 1, Math.ceil(px + r + 1.5));
      const y0 = Math.max(0, Math.floor(py - r - 1.5)), y1 = Math.min(h - 1, Math.ceil(py + r + 1.5));
      const hx = px - r * 0.45, hy = py - r * 0.5;
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = x + 0.5 - px, dy = y + 0.5 - py;
          const dist = Math.sqrt(dx * dx + dy * dy);
          const j = y * w + x;
          if (dist <= r) {
            const sx = x + 0.5 - hx, sy = y + 0.5 - hy;
            mask[j] = r >= 1.8 && Math.sqrt(sx * sx + sy * sy) > r * 0.98 ? 3 : 2;
          } else if (dist <= r + 1) {
            // 바깥은 외곽선, 먼저 그린(위쪽) 뭉치 위로는 윗쪽 테두리를 그늘 선으로 그어 뭉치를 나눈다
            if (mask[j] === 0) mask[j] = 1;
            else if (mask[j] === 2 && dy < -0.3 * r && r >= 1.8) mask[j] = 3;
          }
        }
      }
    };

    // 뭉치 자리: 0..n-1 = 바깥 뭉치(고리 모양으로 터져 나가 바깥·위로 흐르며 작아진다, 뭉치마다 끝나는 때가 다르다),
    // n = 가운데 큰 뭉치(그림을 덮었다가 먼저 걷힌다)
    const bx = new Float64Array(n + 1), by = new Float64Array(n + 1), br = new Float64Array(n + 1);
    for (let i = 0; i < n; i++) {
      const ang = rot + ((i + (ctx.hash(i, 0, s.seed, 1) - 0.5) * 0.6) / n) * 2 * Math.PI;
      const rmax = s.size * (0.8 + 0.4 * ctx.hash(i, 0, s.seed, 2));
      const reach = s.spread * (0.8 + 0.2 * ctx.hash(i, 0, s.seed, 3));
      const end = 0.72 + 0.28 * ctx.hash(i, 0, s.seed, 4);
      const life = Math.min(1, p / end);
      const shrink = clamp01((p - cover) / (end - cover));
      const dist = reach * (0.3 + 0.7 * easeOut(life));
      bx[i] = cx + Math.cos(ang) * dist;
      by[i] = cy - Math.sin(ang) * dist * 0.85 - lift * (0.6 + 0.4 * life);
      br[i] = rmax * (0.3 + 0.7 * grow) * (1 - shrink * shrink);
    }
    const shrinkC = clamp01((p - cover) / 0.42);
    bx[n] = cx; by[n] = cy - lift * 0.5;
    br[n] = s.size * 1.1 * (0.35 + 0.65 * grow) * (1 - shrinkC * shrinkC);
    // 위쪽 뭉치부터 그려 아래 뭉치가 위 뭉치의 그늘을 덮게 한다(동글동글 겹쳐 보인다)
    const done = new Uint8Array(n + 1);
    for (let k = 0; k <= n; k++) {
      let best = -1;
      for (let i = 0; i <= n; i++) if (done[i] === 0 && (best < 0 || by[i] < by[best])) best = i;
      done[best] = 1;
      puff(bx[best], by[best], br[best]);
    }
    // 겹치다 남은 외톨이 그늘 점은 연기 색으로 정리
    for (let y = 1; y < h - 1; y++) {
      for (let x = 1; x < w - 1; x++) {
        const j = y * w + x;
        if (mask[j] !== 3) continue;
        if (mask[j - 1] !== 3 && mask[j + 1] !== 3 && mask[j - w] !== 3 && mask[j + w] !== 3
          && mask[j - w - 1] !== 3 && mask[j - w + 1] !== 3 && mask[j + w - 1] !== 3 && mask[j + w + 1] !== 3) mask[j] = 2;
      }
    }

    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const m = mask[y * w + x];
        if (m === 0) continue;
        const i = (y * w + x) * 4;
        if (m === 1) {
          const c = ctx.color("outlineColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else if (m === 2) {
          const c = ctx.color("fillColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else {
          const c = ctx.color("shadeColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        }
      }
    }

    // 반짝이 별: 연기 둘레에서 잠깐 점 → 십자 → 점으로 반짝인다
    if (s.stars) {
      for (let k = 0; k < 5; k++) {
        const t0 = 0.22 + 0.5 * ctx.hash(k, 0, s.seed, 20);
        const q = (p - t0) / 0.24;
        if (q < 0 || q >= 1) continue;
        const ang = ctx.hash(k, 0, s.seed, 21) * 2 * Math.PI;
        const dist = s.spread * (0.55 + 0.45 * ctx.hash(k, 0, s.seed, 22)) + s.size * 0.6;
        const sx = Math.floor(cx + Math.cos(ang) * dist), sy = Math.floor(cy - Math.sin(ang) * dist * 0.85 - lift);
        const arm = q > 0.25 && q < 0.75 ? 1 : 0;
        for (let a = -arm; a <= arm; a++) {
          for (let b = -arm; b <= arm; b++) {
            if (a !== 0 && b !== 0) continue;
            const x = sx + a, y = sy + b;
            if (x < 0 || y < 0 || x >= w || y >= h) continue;
            const i = (y * w + x) * 4;
            const c = ctx.color("starColor", x, y);
            d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
          }
        }
      }
    }
  },
});
