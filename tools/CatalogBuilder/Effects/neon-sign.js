// 네온사인: 그림의 윤곽(가장자리 픽셀 또는 바깥 한 줄)을 밝은 네온관으로 바꾸고 둘레에 디더 빛을 두른다. 안쪽은 어두운 판·투명·어둡게 남긴 원본 중에서 고르고, 관은 가끔 깜빡이거나 꺼진다.
effect({
  name: "네온사인",
  language: "ko",
  description: "그림의 윤곽을 빛나는 네온관으로 바꾸고 둘레에 빛 번짐을 두릅니다. 안쪽은 어두운 판으로 바뀌고 관이 가끔 지직거리며 깜빡입니다. 간판·밤거리·사이버펑크 연출에 씁니다.",
  tags: ["neon", "glow", "sign", "outline", "cyberpunk", "flicker"],
  translations: {
    en: {
      name: "Neon sign",
      description: "Turns the image's outline into glowing neon tubes with a halo, darkens the inside like a sign board, and makes the tubes buzz and flicker now and then. For signs, night streets and cyberpunk.",
      labels: {
        tubePos: "Tube position", "tubePos.edge": "Edge pixels", "tubePos.outer": "Outer ring",
        details: "Dark inner lines become tubes",
        interior: "Inside", "interior.plate": "Dark plate", "interior.clear": "Transparent", "interior.dim": "Dimmed original",
        source: "Tube color", "source.fixed": "Fixed color", "source.sprite": "From the image's colors",
        glowRadius: "Glow radius", glowStrength: "Glow strength", flicker: "Flicker amount",
        tube: "Tube", core: "Hot core", plate: "Plate", seed: "Seed",
        "group:모양": "Shape", "group:빛": "Light", "group:색": "Colors",
      },
    },
    ja: {
      name: "ネオンサイン", description: "画像の輪郭を光るネオン管に変え、周りに光のにじみを付けます。内側は暗い板になり、管がときどきジジッと点滅します。看板・夜の街・サイバーパンクに。",
      labels: {
        tubePos: "管の位置", "tubePos.edge": "縁のピクセル", "tubePos.outer": "外側の1列",
        details: "内側の暗い線も管にする",
        interior: "内側", "interior.plate": "暗い板", "interior.clear": "透明", "interior.dim": "暗くした元の絵",
        source: "管の色", "source.fixed": "固定の色", "source.sprite": "画像の色から",
        glowRadius: "光の半径", glowStrength: "光の強さ", flicker: "点滅の量",
        tube: "管", core: "芯の光", plate: "板", seed: "シード",
        "group:모양": "形", "group:빛": "光", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "霓虹招牌", description: "把图像轮廓变成发光的霓虹灯管并加上光晕，内部变成暗色底板，灯管不时滋滋闪烁。用于招牌、夜晚街道和赛博朋克。",
      labels: {
        tubePos: "灯管位置", "tubePos.edge": "边缘像素", "tubePos.outer": "外侧一圈",
        details: "内部深色线条也变成灯管",
        interior: "内部", "interior.plate": "暗色底板", "interior.clear": "透明", "interior.dim": "调暗的原图",
        source: "灯管颜色", "source.fixed": "固定颜色", "source.sprite": "取自图像颜色",
        glowRadius: "光晕半径", glowStrength: "光晕强度", flicker: "闪烁程度",
        tube: "灯管", core: "灯芯", plate: "底板", seed: "随机种子",
        "group:모양": "形状", "group:빛": "光", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "霓虹招牌", description: "把圖像輪廓變成發光的霓虹燈管並加上光暈，內部變成暗色底板，燈管不時滋滋閃爍。用於招牌、夜晚街道與賽博龐克。",
      labels: {
        tubePos: "燈管位置", "tubePos.edge": "邊緣像素", "tubePos.outer": "外側一圈",
        details: "內部深色線條也變成燈管",
        interior: "內部", "interior.plate": "暗色底板", "interior.clear": "透明", "interior.dim": "調暗的原圖",
        source: "燈管顏色", "source.fixed": "固定顏色", "source.sprite": "取自圖像顏色",
        glowRadius: "光暈半徑", glowStrength: "光暈強度", flicker: "閃爍程度",
        tube: "燈管", core: "燈芯", plate: "底板", seed: "種子",
        "group:모양": "形狀", "group:빛": "光", "group:색": "顏色",
      },
    },
    es: {
      name: "Letrero de neón", description: "Convierte el contorno en tubos de neón con halo, oscurece el interior como un cartel y hace que los tubos zumben y parpadeen a ratos. Para letreros, noches urbanas y cyberpunk.",
      labels: {
        tubePos: "Posición del tubo", "tubePos.edge": "Píxeles del borde", "tubePos.outer": "Anillo exterior",
        details: "Las líneas oscuras interiores también son tubos",
        interior: "Interior", "interior.plate": "Placa oscura", "interior.clear": "Transparente", "interior.dim": "Original atenuado",
        source: "Color del tubo", "source.fixed": "Color fijo", "source.sprite": "De los colores de la imagen",
        glowRadius: "Radio del brillo", glowStrength: "Intensidad del brillo", flicker: "Cantidad de parpadeo",
        tube: "Tubo", core: "Núcleo", plate: "Placa", seed: "Semilla",
        "group:모양": "Forma", "group:빛": "Luz", "group:색": "Colores",
      },
    },
    fr: {
      name: "Enseigne néon", description: "Change le contour en tubes néon avec halo, assombrit l'intérieur comme une enseigne et fait parfois grésiller et clignoter les tubes. Pour enseignes, rues de nuit et cyberpunk.",
      labels: {
        tubePos: "Position du tube", "tubePos.edge": "Pixels du bord", "tubePos.outer": "Anneau extérieur",
        details: "Les lignes sombres intérieures deviennent des tubes",
        interior: "Intérieur", "interior.plate": "Plaque sombre", "interior.clear": "Transparent", "interior.dim": "Original assombri",
        source: "Couleur du tube", "source.fixed": "Couleur fixe", "source.sprite": "Couleurs de l'image",
        glowRadius: "Rayon de la lueur", glowStrength: "Intensité de la lueur", flicker: "Quantité de clignotement",
        tube: "Tube", core: "Cœur", plate: "Plaque", seed: "Graine",
        "group:모양": "Forme", "group:빛": "Lumière", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Neonschild", description: "Macht die Kontur zu leuchtenden Neonröhren mit Schein, dunkelt das Innere wie ein Schild ab und lässt die Röhren ab und zu flackern. Für Schilder, Nachtstraßen und Cyberpunk.",
      labels: {
        tubePos: "Röhrenposition", "tubePos.edge": "Randpixel", "tubePos.outer": "Äußerer Ring",
        details: "Dunkle Innenlinien werden auch Röhren",
        interior: "Innen", "interior.plate": "Dunkle Platte", "interior.clear": "Transparent", "interior.dim": "Abgedunkeltes Original",
        source: "Röhrenfarbe", "source.fixed": "Feste Farbe", "source.sprite": "Aus den Bildfarben",
        glowRadius: "Leuchtradius", glowStrength: "Leuchtstärke", flicker: "Flackern",
        tube: "Röhre", core: "Glühkern", plate: "Platte", seed: "Seed",
        "group:모양": "Form", "group:빛": "Licht", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Letreiro neon", description: "Transforma o contorno da imagem em tubos de neon brilhantes com halo, escurece o interior como uma placa e faz os tubos zumbirem e piscarem de vez em quando. Para letreiros, ruas à noite e cyberpunk.",
      labels: {
        tubePos: "Posição do tubo", "tubePos.edge": "Pixels da borda", "tubePos.outer": "Anel externo",
        details: "Linhas escuras internas também viram tubos",
        interior: "Interior", "interior.plate": "Placa escura", "interior.clear": "Transparente", "interior.dim": "Original escurecido",
        source: "Cor do tubo", "source.fixed": "Cor fixa", "source.sprite": "Das cores da imagem",
        glowRadius: "Raio do brilho", glowStrength: "Força do brilho", flicker: "Quantidade de piscadas",
        tube: "Tubo", core: "Núcleo", plate: "Placa", seed: "Semente",
        "group:모양": "Forma", "group:빛": "Luz", "group:색": "Cores",
      },
    },
    ru: {
      name: "Неоновая вывеска", description: "Превращает контур изображения в светящиеся неоновые трубки с ореолом, затемняет середину, как у вывески, и заставляет трубки иногда гудеть и мигать. Для вывесок, ночных улиц и киберпанка.",
      labels: {
        tubePos: "Положение трубки", "tubePos.edge": "Краевые пиксели", "tubePos.outer": "Внешнее кольцо",
        details: "Тёмные внутренние линии тоже трубки",
        interior: "Внутри", "interior.plate": "Тёмная панель", "interior.clear": "Прозрачно", "interior.dim": "Затемнённый оригинал",
        source: "Цвет трубки", "source.fixed": "Заданный цвет", "source.sprite": "Из цветов изображения",
        glowRadius: "Радиус свечения", glowStrength: "Сила свечения", flicker: "Мигание",
        tube: "Трубка", core: "Яркая сердцевина", plate: "Панель", seed: "Зерно",
        "group:모양": "Форма", "group:빛": "Свет", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Neon tabela", description: "Resmin konturunu haleli parlak neon tüplere çevirir, içini tabela gibi karartır ve tüplerin ara sıra cızırdayıp titremesini sağlar. Tabelalar, gece sokakları ve siberpunk için.",
      labels: {
        tubePos: "Tüp konumu", "tubePos.edge": "Kenar pikselleri", "tubePos.outer": "Dış halka",
        details: "İçteki koyu çizgiler de tüp olsun",
        interior: "İç kısım", "interior.plate": "Koyu pano", "interior.clear": "Saydam", "interior.dim": "Karartılmış orijinal",
        source: "Tüp rengi", "source.fixed": "Sabit renk", "source.sprite": "Resmin renklerinden",
        glowRadius: "Parıltı yarıçapı", glowStrength: "Parıltı gücü", flicker: "Titreme miktarı",
        tube: "Tüp", core: "Sıcak çekirdek", plate: "Pano", seed: "Tohum",
        "group:모양": "Şekil", "group:빛": "Işık", "group:색": "Renkler",
      },
    },
    id: {
      name: "Papan neon", description: "Mengubah garis tepi menjadi tabung neon berpendar, menggelapkan bagian dalam seperti papan nama, dan membuat tabung sesekali berkedip. Untuk papan nama, jalanan malam, dan cyberpunk.",
      labels: {
        tubePos: "Posisi tabung", "tubePos.edge": "Piksel tepi", "tubePos.outer": "Cincin luar",
        details: "Garis gelap di dalam juga jadi tabung",
        interior: "Bagian dalam", "interior.plate": "Papan gelap", "interior.clear": "Transparan", "interior.dim": "Asli diredupkan",
        source: "Warna tabung", "source.fixed": "Warna tetap", "source.sprite": "Dari warna gambar",
        glowRadius: "Jari-jari pendar", glowStrength: "Kekuatan pendar", flicker: "Jumlah kedipan",
        tube: "Tabung", core: "Inti panas", plate: "Papan", seed: "Seed",
        "group:모양": "Bentuk", "group:빛": "Cahaya", "group:색": "Warna",
      },
    },
    vi: {
      name: "Biển hiệu neon", description: "Biến viền của hình thành ống neon phát sáng có quầng sáng, làm tối phần bên trong như tấm biển và thỉnh thoảng khiến ống rè rè nhấp nháy. Dùng cho biển hiệu, phố đêm và cyberpunk.",
      labels: {
        tubePos: "Vị trí ống", "tubePos.edge": "Điểm ảnh ở mép", "tubePos.outer": "Vòng bên ngoài",
        details: "Nét tối bên trong cũng thành ống",
        interior: "Bên trong", "interior.plate": "Tấm nền tối", "interior.clear": "Trong suốt", "interior.dim": "Hình gốc làm tối",
        source: "Màu ống", "source.fixed": "Màu cố định", "source.sprite": "Lấy từ màu của hình",
        glowRadius: "Bán kính quầng sáng", glowStrength: "Độ mạnh quầng sáng", flicker: "Mức nhấp nháy",
        tube: "Ống", core: "Lõi sáng", plate: "Tấm nền", seed: "Hạt giống",
        "group:모양": "Hình dạng", "group:빛": "Ánh sáng", "group:색": "Màu",
      },
    },
    th: {
      name: "ป้ายนีออน", description: "เปลี่ยนเส้นขอบของภาพเป็นหลอดนีออนเรืองแสงพร้อมแสงฟุ้ง ทำด้านในให้มืดเหมือนแผ่นป้าย และให้หลอดกะพริบซ่า ๆ เป็นระยะ ใช้กับป้ายร้าน ถนนยามค่ำ และไซเบอร์พังก์",
      labels: {
        tubePos: "ตำแหน่งหลอด", "tubePos.edge": "พิกเซลขอบ", "tubePos.outer": "วงด้านนอก",
        details: "เส้นมืดด้านในก็เป็นหลอดด้วย",
        interior: "ด้านใน", "interior.plate": "แผ่นป้ายมืด", "interior.clear": "โปร่งใส", "interior.dim": "ภาพเดิมแบบหรี่",
        source: "สีหลอด", "source.fixed": "สีคงที่", "source.sprite": "จากสีของภาพ",
        glowRadius: "รัศมีแสงฟุ้ง", glowStrength: "ความแรงแสงฟุ้ง", flicker: "ปริมาณการกะพริบ",
        tube: "หลอด", core: "แกนร้อน", plate: "แผ่นป้าย", seed: "ซีด",
        "group:모양": "รูปทรง", "group:빛": "แสง", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "original",
  previewFrames: 12,
  settings: [
    { key: "tubePos", label: "관 위치", type: "choice", default: "edge", group: "모양",
      choices: [{ value: "edge", label: "가장자리 픽셀" }, { value: "outer", label: "바깥 한 줄" }] },
    { key: "details", label: "안쪽 어두운 선도 관으로", type: "bool", default: true, group: "모양" },
    { key: "interior", label: "안쪽", type: "choice", default: "plate", group: "모양",
      choices: [{ value: "plate", label: "어두운 판" }, { value: "clear", label: "투명" }, { value: "dim", label: "어둡게 남긴 원본" }] },
    { key: "source", label: "관 색", type: "choice", default: "fixed", group: "빛",
      choices: [{ value: "fixed", label: "정한 색" }, { value: "sprite", label: "그림 색에서" }] },
    { key: "glowRadius", label: "빛 반지름", type: "int", min: 1, max: 4, default: 2, group: "빛" },
    { key: "glowStrength", label: "빛 세기", type: "int", min: 0, max: 100, default: 80, group: "빛" },
    { key: "flicker", label: "깜빡임 정도", type: "int", min: 0, max: 100, default: 40, group: "빛" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "빛" },
    { key: "tube", label: "관", type: "color", default: "#ff3de8", group: "색" },
    { key: "core", label: "뜨거운 심", type: "color", default: "#fff6fd", group: "색" },
    { key: "plate", label: "판", type: "color", default: "#1b1226", group: "색" },
  ],
  padding(s) {
    const p = s.glowRadius + (s.tubePos === "outer" ? 1 : 0);
    return [p, p, p, p];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data, n = w * h;
    const src = img.data.slice();
    const TAU = Math.PI * 2;
    const outer = s.tubePos === "outer";
    // 0 투명, 1 안쪽, 2 관
    const cell = new Uint8Array(n);
    let any = false;
    let left = w, right = -1;
    for (let i = 0; i < n; i++) {
      if (src[i * 4 + 3] > 0) {
        cell[i] = 1;
        any = true;
        const x = i % w;
        if (x < left) left = x;
        if (x > right) right = x;
      }
    }
    if (!any) return;
    const solid = (x, y) => x >= 0 && y >= 0 && x < w && y < h && src[(y * w + x) * 4 + 3] > 0;
    // 밝은(어둡지 않은) 보이는 픽셀인지: 어두운 선은 밝은 면과 닿은 칸만 관이 된다(검은 덩어리 전체가 빛나지 않게)
    const lit = (x, y) => {
      if (!solid(x, y)) return false;
      const q = (y * w + x) * 4;
      return 0.3 * src[q] + 0.59 * src[q + 1] + 0.11 * src[q + 2] >= 70;
    };
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = y * w + x;
        const k = i * 4;
        const me = src[k + 3] > 0;
        const rim = me
          ? !(solid(x - 1, y) && solid(x + 1, y) && solid(x, y - 1) && solid(x, y + 1))
          : solid(x - 1, y) || solid(x + 1, y) || solid(x, y - 1) || solid(x, y + 1);
        if (outer ? (!me && rim) : (me && rim)) cell[i] = 3;
        else if (me && !rim && s.details && 0.3 * src[k] + 0.59 * src[k + 1] + 0.11 * src[k + 2] < 70 &&
          (lit(x - 1, y) || lit(x + 1, y) || lit(x, y - 1) || lit(x, y + 1))) cell[i] = 3;
      }
    }
    for (let i = 0; i < n; i++) if (cell[i] === 3) cell[i] = 2;

    // 관 색: 정한 색, 또는 둘레 5×5에서 가장 또렷한 색의 색상을 살려 채도·밝기를 올린다(회색 둘레는 정한 색)
    const fromSprite = s.source === "sprite";
    const tr = new Uint8Array(n), tg = new Uint8Array(n), tb = new Uint8Array(n);
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = y * w + x;
        if (cell[i] !== 2) continue;
        let done = false;
        if (fromSprite) {
          let best = 0, br = 0, bg = 0, bb = 0;
          for (let oy = -2; oy <= 2; oy++) {
            const yy = y + oy;
            if (yy < 0 || yy >= h) continue;
            for (let ox = -2; ox <= 2; ox++) {
              const xx = x + ox;
              if (xx < 0 || xx >= w) continue;
              const k = (yy * w + xx) * 4;
              if (src[k + 3] === 0) continue;
              const mx = Math.max(src[k], src[k + 1], src[k + 2]), mn = Math.min(src[k], src[k + 1], src[k + 2]);
              const score = (mx - mn) * (mx + 40) / (1 + Math.abs(ox) + Math.abs(oy));
              if (score > best) {
                best = score;
                br = src[k];
                bg = src[k + 1];
                bb = src[k + 2];
              }
            }
          }
          const mx = Math.max(br, bg, bb), mn = Math.min(br, bg, bb);
          if (mx > 0 && (mx - mn) / mx >= 0.18) {
            // 색상 유지, 채도 ≥ 0.8, 밝기 1
            const c = mx - mn;
            let hue = 0;
            if (mx === br) hue = ((bg - bb) / c) % 6;
            else if (mx === bg) hue = (bb - br) / c + 2;
            else hue = (br - bg) / c + 4;
            if (hue < 0) hue += 6;
            const sat = Math.max(0.8, c / mx);
            const f = hue - Math.floor(hue), sec = Math.floor(hue) % 6;
            const p = 255 * (1 - sat), q = 255 * (1 - sat * f), u = 255 * (1 - sat * (1 - f));
            let r = 255, g = 255, b = 255;
            if (sec === 0) { r = 255; g = u; b = p; }
            else if (sec === 1) { r = q; g = 255; b = p; }
            else if (sec === 2) { r = p; g = 255; b = u; }
            else if (sec === 3) { r = p; g = q; b = 255; }
            else if (sec === 4) { r = u; g = p; b = 255; }
            else { r = 255; g = p; b = q; }
            tr[i] = Math.round(r);
            tg[i] = Math.round(g);
            tb[i] = Math.round(b);
            done = true;
          }
        }
        if (!done) {
          const c = ctx.color("tube", x, y);
          tr[i] = c.r;
          tg[i] = c.g;
          tb[i] = c.b;
        }
      }
    }

    // 빛 고리: 관에서 8방향으로 몇 칸 떨어졌는지와 가장 가까운 관
    const R = s.glowRadius;
    const dist = new Int32Array(n), near = new Int32Array(n);
    for (let i = 0; i < n; i++) {
      dist[i] = cell[i] === 2 ? 0 : 99;
      near[i] = i;
    }
    for (let ring = 1; ring <= R; ring++) {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const i = y * w + x;
          if (dist[i] !== 99) continue;
          let from = -1;
          for (let oy = -1; oy <= 1 && from < 0; oy++) {
            const yy = y + oy;
            if (yy < 0 || yy >= h) continue;
            for (let ox = -1; ox <= 1; ox++) {
              const xx = x + ox;
              if (xx < 0 || xx >= w) continue;
              const j = yy * w + xx;
              if (dist[j] === ring - 1) { from = near[j]; break; }
            }
          }
          if (from >= 0) {
            dist[i] = 1000 + ring;
            near[i] = from;
          }
        }
      }
      for (let i = 0; i < n; i++) if (dist[i] >= 1000) dist[i] -= 1000;
    }

    // 깜빡임: 범위를 12칸으로 나눠 칸마다 시드로 정한다(1칸은 반드시 깜빡임). 0 = 전체, 1 = 왼쪽 절반, 2 = 오른쪽 절반
    const t = ctx.progress;
    const slots = 12;
    const slot = ((Math.floor(t * slots) % slots) + slots) % slots;
    const amount = s.flicker / 100;
    let dimL = 1, dimR = 1;
    if (amount > 0) {
      const must = Math.floor(ctx.hash(0, 0, s.seed, 20) * slots);
      const roll = ctx.hash(slot, 0, s.seed, 21);
      if (slot === must || roll < amount * 0.3) {
        const part = Math.floor(ctx.hash(slot, 0, s.seed, 22) * 3);
        // 꺼짐(0.1) 또는 흐려짐(0.45)
        const lvl = ctx.hash(slot, 0, s.seed, 23) < 0.5 ? 0.1 : 0.45;
        const v = 1 - (1 - lvl) * Math.min(1, amount * 1.6);
        if (part !== 2) dimL = v;
        if (part !== 1) dimR = v;
      }
      // 웅웅거림: 살짝 밝기가 흔들린다
      const buzz = 1 - amount * 0.12 * (0.5 + 0.5 * Math.sin(TAU * 5 * t)) - amount * 0.08 * ctx.hash(slot, 1, s.seed, 24);
      dimL *= buzz;
      dimR *= buzz;
    }
    const midX = (left + right + 1) / 2;

    const interior = s.interior === "plate" ? 0 : s.interior === "clear" ? 1 : 2;
    const gs = s.glowStrength / 100;
    const put = (i, r, g, b, a) => {
      const k = i * 4;
      const dA = d[k + 3] / 255;
      const outA = a + dA * (1 - a);
      if (outA <= 0) return;
      d[k] = Math.round((r * a + d[k] * dA * (1 - a)) / outA);
      d[k + 1] = Math.round((g * a + d[k + 1] * dA * (1 - a)) / outA);
      d[k + 2] = Math.round((b * a + d[k + 2] * dA * (1 - a)) / outA);
      d[k + 3] = Math.round(outA * 255);
    };
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = y * w + x, k = i * 4;
        const bright = x + 0.5 < midX ? dimL : dimR;
        // 안쪽 바탕
        if (cell[i] === 1) {
          if (interior === 0) {
            const c = ctx.color("plate", x, y);
            d[k] = c.r;
            d[k + 1] = c.g;
            d[k + 2] = c.b;
            d[k + 3] = Math.round(src[k + 3] * c.a / 255);
          } else if (interior === 1) {
            d[k] = 0;
            d[k + 1] = 0;
            d[k + 2] = 0;
            d[k + 3] = 0;
          } else {
            // 꺼진 유리: 원본을 거의 회색으로 바래고 판 색 쪽으로 어둡게(명암만 희미하게 남는다)
            const c = ctx.color("plate", x, y);
            const l = 0.3 * src[k] + 0.59 * src[k + 1] + 0.11 * src[k + 2];
            const vr = l + (src[k] - l) * 0.15, vg = l + (src[k + 1] - l) * 0.15, vb = l + (src[k + 2] - l) * 0.15;
            d[k] = Math.round(c.r + (vr - c.r) * 0.22);
            d[k + 1] = Math.round(c.g + (vg - c.g) * 0.22);
            d[k + 2] = Math.round(c.b + (vb - c.b) * 0.22);
          }
        }
        const j = near[i];
        if (cell[i] === 2) {
          // 관: 켜지면 관 색 → 뜨거운 심 쪽으로, 꺼지면 어두운 유리
          const c = ctx.color("core", x, y);
          const hot = 0.72;
          const lr = tr[i] + (c.r - tr[i]) * hot, lg = tg[i] + (c.g - tg[i]) * hot, lb = tb[i] + (c.b - tb[i]) * hot;
          const off = 0.28;
          const m = Math.max(0, Math.min(1, bright));
          d[k] = Math.round(tr[i] * off + (lr - tr[i] * off) * m);
          d[k + 1] = Math.round(tg[i] * off + (lg - tg[i] * off) * m);
          d[k + 2] = Math.round(tb[i] * off + (lb - tb[i] * off) * m);
          d[k + 3] = 255;
        } else if (dist[i] >= 1 && dist[i] <= R && gs > 0) {
          // 빛: 바깥은 첫 칸 반투명 관 색, 그 밖은 Bayer 디더로 옅어진다. 안쪽 판에는 첫 칸만 옅게 번진다
          const ring = dist[i];
          const inside = cell[i] === 1;
          if (inside && ring > 1) continue;
          const fall = 1 - (ring - 1) / R;
          const a = gs * bright * (inside ? 0.3 : ring === 1 ? 0.85 : 0.6);
          if (a <= 0.02) continue;
          if (ring > 1 && fall * gs * bright * 10 <= ctx.bayer4(x, y) + 0.5) continue;
          put(i, tr[j], tg[j], tb[j], Math.min(1, a));
        }
      }
    }
  },
});
