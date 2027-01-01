// 덩굴 자라기: 그림 바닥에서 덩굴이 돋아 실루엣을 감으며(또는 그림 위를 누비며) 위로 자라고, 번갈아 잎이 돋고 끝에 꽃이 핀다.
const DX8 = [-1, -1, 0, 1, 1, 1, 0, -1];
const DY8 = [0, -1, -1, -1, 0, 1, 1, 1];
// (dy + 1) * 3 + (dx + 1) → 위 DX8/DY8의 방향 번호 (가운데는 -1)
const DIR_OF = [1, 2, 3, 0, -1, 4, 7, 6, 5];

effect({
  name: "덩굴 자라기",
  language: "ko",
  description: "바닥에서 덩굴이 돋아 그림 테두리를 감거나 그림 위를 누비며 자라고, 번갈아 잎이 돋아 끝에 꽃이 핍니다. 자연·회복·봄 연출에 씁니다.",
  tags: ["vine", "plant", "grow", "nature", "flower", "leaves"],
  translations: {
    en: {
      name: "Vine growth",
      description: "Vines sprout from the bottom and climb, wrapping the outline or weaving over the image, with alternating leaves and flowers opening at the tips. For nature, healing and spring.",
      labels: {
        where: "Where", "where.around": "Around the outline", "where.surface": "Over the image",
        count: "Vines", length: "Length (%)", thickness: "Thickness",
        leafSpacing: "Leaf spacing", leafSize: "Leaf size", flowers: "Flowers at the tips", seed: "Seed",
        stemColor: "Stem", leafColor: "Leaf", flowerColor: "Petals", centerColor: "Flower center",
        "group:덩굴": "Vines", "group:잎과 꽃": "Leaves and flowers", "group:색": "Colors",
      },
    },
    ja: {
      name: "つるが伸びる",
      description: "下からつるが芽を出し、輪郭に巻き付いたり画像の上を這ったりしながら伸び、交互に葉が出て先に花が咲きます。自然・回復・春の演出に。",
      labels: {
        where: "場所", "where.around": "輪郭に巻き付く", "where.surface": "画像の上",
        count: "つるの数", length: "長さ（%）", thickness: "太さ",
        leafSpacing: "葉の間隔", leafSize: "葉の大きさ", flowers: "先に花を咲かせる", seed: "シード",
        stemColor: "茎", leafColor: "葉", flowerColor: "花びら", centerColor: "花の中心",
        "group:덩굴": "つる", "group:잎과 꽃": "葉と花", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "藤蔓生长",
      description: "藤蔓从底部长出，缠绕轮廓或在图像上蜿蜒向上，交替长出叶子，末端开花。用于自然、治愈和春天的表现。",
      labels: {
        where: "位置", "where.around": "缠绕轮廓", "where.surface": "在图像上",
        count: "藤蔓数量", length: "长度（%）", thickness: "粗细",
        leafSpacing: "叶子间距", leafSize: "叶子大小", flowers: "末端开花", seed: "种子",
        stemColor: "茎", leafColor: "叶子", flowerColor: "花瓣", centerColor: "花心",
        "group:덩굴": "藤蔓", "group:잎과 꽃": "叶子与花", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "藤蔓生長",
      description: "藤蔓從底部長出，纏繞輪廓或在圖像上蜿蜒向上，交替長出葉子，末端開花。用於自然、治癒和春天的表現。",
      labels: {
        where: "位置", "where.around": "纏繞輪廓", "where.surface": "在圖像上",
        count: "藤蔓數量", length: "長度（%）", thickness: "粗細",
        leafSpacing: "葉子間距", leafSize: "葉子大小", flowers: "末端開花", seed: "種子",
        stemColor: "莖", leafColor: "葉子", flowerColor: "花瓣", centerColor: "花心",
        "group:덩굴": "藤蔓", "group:잎과 꽃": "葉子與花", "group:색": "顏色",
      },
    },
    es: {
      name: "Enredadera creciente",
      description: "Brotan enredaderas desde abajo que trepan rodeando el contorno o sobre la imagen, con hojas alternas y flores que se abren en las puntas. Para naturaleza, curación y primavera.",
      labels: {
        where: "Dónde", "where.around": "Alrededor del contorno", "where.surface": "Sobre la imagen",
        count: "Enredaderas", length: "Longitud (%)", thickness: "Grosor",
        leafSpacing: "Separación de hojas", leafSize: "Tamaño de hoja", flowers: "Flores en las puntas", seed: "Semilla",
        stemColor: "Tallo", leafColor: "Hoja", flowerColor: "Pétalos", centerColor: "Centro de la flor",
        "group:덩굴": "Enredaderas", "group:잎과 꽃": "Hojas y flores", "group:색": "Colores",
      },
    },
    fr: {
      name: "Lianes qui poussent",
      description: "Des lianes poussent depuis le bas et grimpent en entourant le contour ou sur l'image, avec des feuilles alternées et des fleurs qui s'ouvrent au bout. Pour la nature, le soin et le printemps.",
      labels: {
        where: "Où", "where.around": "Autour du contour", "where.surface": "Sur l'image",
        count: "Lianes", length: "Longueur (%)", thickness: "Épaisseur",
        leafSpacing: "Espacement des feuilles", leafSize: "Taille des feuilles", flowers: "Fleurs au bout", seed: "Graine",
        stemColor: "Tige", leafColor: "Feuille", flowerColor: "Pétales", centerColor: "Cœur de la fleur",
        "group:덩굴": "Lianes", "group:잎과 꽃": "Feuilles et fleurs", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Rankenwuchs",
      description: "Ranken sprießen von unten und klettern um die Kontur oder über das Bild, mit wechselständigen Blättern und Blüten, die sich an den Spitzen öffnen. Für Natur, Heilung und Frühling.",
      labels: {
        where: "Wo", "where.around": "Um die Kontur", "where.surface": "Über das Bild",
        count: "Ranken", length: "Länge (%)", thickness: "Dicke",
        leafSpacing: "Blattabstand", leafSize: "Blattgröße", flowers: "Blüten an den Spitzen", seed: "Seed",
        stemColor: "Stängel", leafColor: "Blatt", flowerColor: "Blütenblätter", centerColor: "Blütenmitte",
        "group:덩굴": "Ranken", "group:잎과 꽃": "Blätter und Blüten", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Trepadeira crescendo",
      description: "Trepadeiras brotam de baixo e sobem contornando a silhueta ou sobre a imagem, com folhas alternadas e flores que se abrem nas pontas. Para natureza, cura e primavera.",
      labels: {
        where: "Onde", "where.around": "Em volta do contorno", "where.surface": "Sobre a imagem",
        count: "Trepadeiras", length: "Comprimento (%)", thickness: "Espessura",
        leafSpacing: "Espaço entre folhas", leafSize: "Tamanho da folha", flowers: "Flores nas pontas", seed: "Semente",
        stemColor: "Caule", leafColor: "Folha", flowerColor: "Pétalas", centerColor: "Miolo da flor",
        "group:덩굴": "Trepadeiras", "group:잎과 꽃": "Folhas e flores", "group:색": "Cores",
      },
    },
    ru: {
      name: "Растущая лоза",
      description: "Лозы прорастают снизу и карабкаются вверх, обвивая контур или по самому изображению, с поочерёдными листьями и цветами на концах. Для природы, лечения и весны.",
      labels: {
        where: "Где", "where.around": "Вокруг контура", "where.surface": "По изображению",
        count: "Лозы", length: "Длина (%)", thickness: "Толщина",
        leafSpacing: "Шаг листьев", leafSize: "Размер листа", flowers: "Цветы на концах", seed: "Сид",
        stemColor: "Стебель", leafColor: "Лист", flowerColor: "Лепестки", centerColor: "Серединка цветка",
        "group:덩굴": "Лозы", "group:잎과 꽃": "Листья и цветы", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Büyüyen sarmaşık",
      description: "Sarmaşıklar alttan filizlenip konturu sararak ya da resmin üzerinden tırmanır; sırayla yapraklar çıkar ve uçlarda çiçekler açar. Doğa, iyileşme ve bahar için.",
      labels: {
        where: "Yer", "where.around": "Konturun çevresi", "where.surface": "Resmin üzeri",
        count: "Sarmaşık sayısı", length: "Uzunluk (%)", thickness: "Kalınlık",
        leafSpacing: "Yaprak aralığı", leafSize: "Yaprak boyutu", flowers: "Uçlarda çiçek", seed: "Tohum",
        stemColor: "Gövde", leafColor: "Yaprak", flowerColor: "Taç yaprakları", centerColor: "Çiçek ortası",
        "group:덩굴": "Sarmaşıklar", "group:잎과 꽃": "Yapraklar ve çiçekler", "group:색": "Renkler",
      },
    },
    id: {
      name: "Sulur tumbuh",
      description: "Sulur tumbuh dari bawah dan merambat melilit garis tepi atau di atas gambar, dengan daun berselang-seling dan bunga mekar di ujungnya. Untuk alam, penyembuhan, dan musim semi.",
      labels: {
        where: "Letak", "where.around": "Melilit garis tepi", "where.surface": "Di atas gambar",
        count: "Jumlah sulur", length: "Panjang (%)", thickness: "Ketebalan",
        leafSpacing: "Jarak daun", leafSize: "Ukuran daun", flowers: "Bunga di ujung", seed: "Seed",
        stemColor: "Batang", leafColor: "Daun", flowerColor: "Kelopak", centerColor: "Tengah bunga",
        "group:덩굴": "Sulur", "group:잎과 꽃": "Daun dan bunga", "group:색": "Warna",
      },
    },
    vi: {
      name: "Dây leo mọc",
      description: "Dây leo mọc từ dưới lên, quấn quanh đường viền hoặc bò trên hình, lá mọc so le và hoa nở ở ngọn. Dùng cho thiên nhiên, hồi phục và mùa xuân.",
      labels: {
        where: "Vị trí", "where.around": "Quấn quanh viền", "where.surface": "Trên hình",
        count: "Số dây leo", length: "Độ dài (%)", thickness: "Độ dày",
        leafSpacing: "Khoảng cách lá", leafSize: "Cỡ lá", flowers: "Hoa ở ngọn", seed: "Hạt giống",
        stemColor: "Thân", leafColor: "Lá", flowerColor: "Cánh hoa", centerColor: "Nhụy hoa",
        "group:덩굴": "Dây leo", "group:잎과 꽃": "Lá và hoa", "group:색": "Màu",
      },
    },
    th: {
      name: "เถาวัลย์งอก",
      description: "เถาวัลย์งอกจากด้านล่างแล้วเลื้อยขึ้นพันรอบขอบหรือบนภาพ มีใบแตกสลับกันและดอกบานที่ปลาย ใช้กับธรรมชาติ การฟื้นฟู และฤดูใบไม้ผลิ",
      labels: {
        where: "ตำแหน่ง", "where.around": "พันรอบขอบ", "where.surface": "บนภาพ",
        count: "จำนวนเถา", length: "ความยาว (%)", thickness: "ความหนา",
        leafSpacing: "ระยะห่างใบ", leafSize: "ขนาดใบ", flowers: "ดอกที่ปลาย", seed: "ซีด",
        stemColor: "ลำต้น", leafColor: "ใบ", flowerColor: "กลีบดอก", centerColor: "เกสรดอก",
        "group:덩굴": "เถาวัลย์", "group:잎과 꽃": "ใบและดอก", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "healer",
  previewFrames: 12,
  settings: [
    { key: "where", label: "자라는 곳", type: "choice", default: "around", group: "덩굴",
      choices: [{ value: "around", label: "테두리 감기" }, { value: "surface", label: "그림 위" }] },
    { key: "count", label: "덩굴 수", type: "int", min: 1, max: 4, default: 2, group: "덩굴" },
    { key: "length", label: "길이(%)", type: "int", min: 20, max: 150, default: 90, group: "덩굴" },
    { key: "thickness", label: "두께", type: "int", min: 1, max: 2, default: 1, group: "덩굴" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "덩굴" },
    { key: "leafSpacing", label: "잎 간격", type: "int", min: 2, max: 8, default: 3, group: "잎과 꽃" },
    { key: "leafSize", label: "잎 크기", type: "int", min: 2, max: 3, default: 2, group: "잎과 꽃" },
    { key: "flowers", label: "끝에 꽃 피우기", type: "bool", default: true, group: "잎과 꽃" },
    { key: "stemColor", label: "줄기", type: "color", default: "#2f8f3c", group: "색" },
    { key: "leafColor", label: "잎", type: "color", default: "#86de5a", group: "색" },
    { key: "flowerColor", label: "꽃잎", type: "color", default: "#ff7fbf", group: "색", when: { flowers: true } },
    { key: "centerColor", label: "꽃술", type: "color", default: "#fff27a", group: "색", when: { flowers: true } },
  ],
  padding(s) {
    const p = s.where === "surface" ? 2 : 3;
    return [p, p, p, p];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const n = w * h;
    const solid = new Uint8Array(n);
    let minX = w, maxX = -1, minY = h, maxY = -1;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        solid[y * w + x] = 1;
        if (x < minX) minX = x;
        if (x > maxX) maxX = x;
        if (y < minY) minY = y;
        if (y > maxY) maxY = y;
      }
    }
    if (maxX < 0) return;

    const around = s.where !== "surface";
    const count = s.count;
    const seed = s.seed;
    const lenFrac = s.length / 100;
    const midX = (minX + maxX) / 2;
    // 고리 길이 상한(둘레의 두 배쯤; 이상한 모양이면 그만큼만 따라간다)과 덩굴 하나의 점 수 상한
    const lcap = 4 * (w + h) + 16;
    const V = 2 * lcap + 16;
    const PX = new Int32Array(count * V), PY = new Int32Array(count * V);
    const NX = new Int32Array(count * V), NY = new Int32Array(count * V);
    const VM = new Int32Array(count);
    const TAU = Math.PI * 2;

    if (around) {
      // 1칸 넓힌 실루엣의 바깥 경계를 시계 방향으로 따라 도는 고리(그림 바로 바깥 한 칸)
      const D = new Uint8Array(n);
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          let hit = 0;
          for (let oy = -1; oy <= 1 && hit === 0; oy++) {
            const yy = y + oy;
            if (yy < 0 || yy >= h) continue;
            for (let ox = -1; ox <= 1; ox++) {
              const xx = x + ox;
              if (xx >= 0 && xx < w && solid[yy * w + xx] === 1) { hit = 1; break; }
            }
          }
          D[y * w + x] = hit;
        }
      }
      // 뿌리: 맨 아랫줄 그림 칸 바로 왼쪽/오른쪽 바깥 칸
      let blx = -1, brx = -1;
      for (let x = 0; x < w; x++) {
        if (D[maxY * w + x] === 1 && solid[maxY * w + x] === 0) {
          if (blx < 0) blx = x;
          brx = x;
        }
      }
      if (blx < 0) return;
      const LX = new Int32Array(lcap + 1), LY = new Int32Array(lcap + 1);
      const IX = new Int32Array(lcap + 1), IY = new Int32Array(lcap + 1);
      const flip = ctx.hash(0, 0, seed, 7) < 0.5 ? 0 : 1;
      const period = 7;
      for (let v = 0; v < count; v++) {
        const side = (v + flip) & 1;
        const lane = v >> 1;
        // 뿌리에서 시작해 그 덩어리의 바깥 고리를 시계 방향으로 따라간다(무어 이웃 추적)
        const sx = side === 0 ? blx : brx, sy = maxY;
        let bd = -1;
        for (let dd = 0; dd < 8 && bd < 0; dd++) {
          const xx = sx + DX8[dd], yy = sy + DY8[dd];
          if (xx < 0 || xx >= w || yy < 0 || yy >= h || D[yy * w + xx] === 0) bd = dd;
        }
        if (bd < 0) continue;
        let L = 1;
        LX[0] = sx; LY[0] = sy;
        let cx = sx, cy = sy;
        while (L < lcap) {
          let found = -1;
          for (let k = 1; k <= 8; k++) {
            const dd = (bd + k) & 7;
            const nx = cx + DX8[dd], ny = cy + DY8[dd];
            if (nx >= 0 && nx < w && ny >= 0 && ny < h && D[ny * w + nx] === 1) { found = dd; break; }
          }
          if (found < 0) break;
          const nx = cx + DX8[found], ny = cy + DY8[found];
          if (cx === sx && cy === sy && L > 2 && nx === LX[1] && ny === LY[1]) { L--; break; }
          const pd = (found + 7) & 7;
          bd = DIR_OF[(cy + DY8[pd] - ny + 1) * 3 + (cx + DX8[pd] - nx + 1)];
          cx = nx; cy = ny;
          LX[L] = cx; LY[L] = cy; L++;
        }
        if (L < 3) continue;
        // 고리 칸마다 안쪽(그림) 이웃, 그리고 돌아가는 방향(부호 있는 넓이)
        let area = 0;
        let top = 0;
        for (let li = 0; li < L; li++) {
          const x = LX[li], y = LY[li];
          let bx = x, by = y, got = false;
          for (let k = 0; k < 8 && !got; k++) {
            // 4방향 먼저(짝수 번호 = W, N, E, S), 그다음 대각선
            const dd = k < 4 ? k * 2 : (k - 4) * 2 + 1;
            const xx = x + DX8[dd], yy = y + DY8[dd];
            if (xx >= 0 && xx < w && yy >= 0 && yy < h && solid[yy * w + xx] === 1) { bx = xx; by = yy; got = true; }
          }
          IX[li] = bx; IY[li] = by;
          const nl = li + 1 < L ? li + 1 : 0;
          area += LX[li] * LY[nl] - LX[nl] * LY[li];
          if (y < LY[top] || (y === LY[top] && Math.abs(x - midX) < Math.abs(LX[top] - midX))) top = li;
        }
        const cwStep = area >= 0 ? 1 : -1;
        // 왼쪽 뿌리는 시계 방향(왼쪽 옆으로 올라감), 오른쪽 뿌리는 반시계 방향
        const step = side === 0 ? cwStep : -cwStep;
        const start = 0;
        const full = (((top * step) % L) + L) % L;
        const M = Math.max(2, Math.min(L - 1, Math.round(full * lenFrac)));
        const phase = ctx.hash(v, 0, seed, 2) * period + lane * period * 0.5;
        const o = v * V;
        let k = 0;
        let prevInner = false;
        let prevLi = start;
        for (let j = 0; j < M && k < V - 3; j++) {
          const li = (((start + step * j) % L) + L) % L;
          const inner = j > 1 && Math.sin(TAU * (j + phase) / period) > 0.6;
          const ox = LX[li] - IX[li], oy = LY[li] - IY[li];
          if (inner !== prevInner) {
            // 안팎이 바뀌는 곳은 바깥 칸을 한 번 더 찍어 줄기가 끊기지 않게
            const bi = inner ? li : prevLi;
            PX[o + k] = LX[bi]; PY[o + k] = LY[bi];
            NX[o + k] = LX[bi] - IX[bi]; NY[o + k] = LY[bi] - IY[bi]; k++;
            if (!inner && bi !== li) {
              PX[o + k] = LX[li]; PY[o + k] = LY[li]; NX[o + k] = ox; NY[o + k] = oy; k++;
            }
            if (inner) {
              PX[o + k] = IX[li]; PY[o + k] = IY[li]; NX[o + k] = ox; NY[o + k] = oy; k++;
            }
          } else {
            PX[o + k] = inner ? IX[li] : LX[li];
            PY[o + k] = inner ? IY[li] : LY[li];
            NX[o + k] = ox; NY[o + k] = oy; k++;
          }
          prevInner = inner;
          prevLi = li;
        }
        VM[v] = k;
      }
    } else {
      // 그림 위: 바닥에서 한 줄씩 올라가며 사인 곡선으로 좌우로 흔들리고, 그 줄의 가장 가까운 그림 칸을 밟는다
      const bw = maxX - minX + 1;
      for (let v = 0; v < count; v++) {
        const xs = minX + (v + 0.5 + (ctx.hash(v, 0, seed, 0) - 0.5) * 0.6) / count * bw;
        const amp = 1.2 + ctx.hash(v, 0, seed, 1) * 1.6;
        const per = 6 + ctx.hash(v, 0, seed, 2) * 5;
        const ph = ctx.hash(v, 0, seed, 3) * TAU;
        const o = v * V;
        let k = 0;
        let px = -1;
        for (let y = maxY; y >= minY && k < V - w - 2; y--) {
          const tx = Math.round(xs + amp * Math.sin(TAU * (maxY - y) / per + ph));
          let nx = -1;
          for (let r = 0; r < w && nx < 0; r++) {
            if (tx - r >= 0 && tx - r < w && solid[y * w + tx - r] === 1) nx = tx - r;
            else if (tx + r >= 0 && tx + r < w && solid[y * w + tx + r] === 1) nx = tx + r;
          }
          if (nx < 0) continue;
          // 목표가 멀리 떨어진 다른 덩어리면 이어지는 가까운 칸을 먼저 밟아 허공을 가로지르지 않게
          let gap = false;
          if (px >= 0) {
            const a0 = Math.min(px, nx), a1 = Math.max(px, nx);
            for (let x = a0; x <= a1 && !gap; x++) if (solid[y * w + x] === 0) gap = true;
          }
          if (gap) {
            let nx2 = -1;
            for (let r = 0; r <= 2 && nx2 < 0; r++) {
              if (px - r >= 0 && px - r < w && solid[y * w + px - r] === 1) nx2 = px - r;
              else if (px + r >= 0 && px + r < w && solid[y * w + px + r] === 1) nx2 = px + r;
            }
            if (nx2 >= 0) nx = nx2;
          }
          if (px < 0) {
            PX[o + k] = nx; PY[o + k] = y; k++;
          } else {
            const sg = nx > px ? 1 : nx < px ? -1 : 0;
            let x = px + sg;
            if (sg === 0) x = px;
            PX[o + k] = x; PY[o + k] = y; k++;
            while (x !== nx) {
              x += sg;
              PX[o + k] = x; PY[o + k] = y; k++;
            }
          }
          px = nx;
        }
        for (let j = 0; j < k; j++) { NX[o + j] = 1; NY[o + j] = 0; }
        VM[v] = Math.max(1, Math.round(k * Math.min(1, lenFrac)));
      }
    }

    const flowers = s.flowers;
    const growEnd = flowers ? 0.75 : 1;
    const pr = ctx.progress;
    const g = Math.min(1, pr / growEnd);
    const q = flowers && pr > growEnd ? (pr - growEnd) / (1 - growEnd) : 0;
    const thick = s.thickness;
    const spacing = s.leafSpacing;
    const leafBig = s.leafSize >= 3;

    // 칸마다 무엇을 그릴지(1 줄기, 2 잎, 3 꽃잎, 4 꽃술; 나중 것이 덮음) 적어 두고 마지막에 한 번에 칠한다
    const lay = new Uint8Array(n);
    const mark = (x, y, code) => {
      if (x >= 0 && x < w && y >= 0 && y < h) lay[y * w + x] = code;
    };

    // 줄기
    for (let v = 0; v < count; v++) {
      const o = v * V;
      const K = Math.floor(g * VM[v] + 1e-6);
      for (let k = 0; k < K; k++) {
        mark(PX[o + k], PY[o + k], 1);
        if (thick > 1) mark(PX[o + k] + NX[o + k], PY[o + k] + NY[o + k], 1);
      }
    }
    // 잎: 간격마다 좌우(안팎) 번갈아, 줄기 끝이 지나가면 한 칸씩 돋는다
    for (let v = 0; v < count; v++) {
      const o = v * V;
      const M = VM[v];
      const K = Math.floor(g * M + 1e-6);
      const lph = Math.floor(ctx.hash(v, 0, seed, 4) * spacing);
      for (let k = 2; k < K - 1; k++) {
        if ((k + lph) % spacing !== 0) continue;
        const li = Math.floor((k + lph) / spacing);
        // 테두리 감기: 잎은 늘 바깥으로(그림 위 연두 잎은 지저분해 보임), 그림 위: 좌우 번갈아
        const sg = around || ((li + v) & 1) === 0 ? 1 : -1;
        const ka = k + 1 < M ? k + 1 : k;
        let fx = Math.sign(PX[o + ka] - PX[o + k - 1]);
        let fy = Math.sign(PY[o + ka] - PY[o + k - 1]);
        if (fx === 0 && fy === 0) fy = -1;
        const nx = NX[o + k] * sg, ny = NY[o + k] * sg;
        const x = PX[o + k], y = PY[o + k];
        // 잎 = 줄기 옆 칸 + 거기서 바깥·위쪽 사이 방향으로 한 칸(어느 방향이든 붙어 있게)
        const bx = Math.sign(nx + fx), by = Math.sign(ny + fy);
        mark(x + nx, y + ny, 2);
        if (K > k + 2) mark(x + nx + bx, y + ny + by, 2);
        if (leafBig && K > k + 3) {
          if (bx === fx && by === fy) mark(x + 2 * nx, y + 2 * ny, 2);
          else mark(x + nx + fx, y + ny + fy, 2);
        }
      }
    }
    // 꽃: 다 자란 뒤 끝에서 봉오리 → 활짝
    if (q > 0) {
      for (let v = 0; v < count; v++) {
        const o = v * V;
        const K = VM[v];
        if (K < 1) continue;
        const x = PX[o + K - 1], y = PY[o + K - 1];
        if (q < 0.5) {
          mark(x, y, 3);
        } else {
          mark(x - 1, y, 3); mark(x + 1, y, 3); mark(x, y - 1, 3); mark(x, y + 1, 3);
          mark(x, y, 4);
        }
      }
    }
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const code = lay[y * w + x];
        if (code === 0) continue;
        const i = (y * w + x) * 4;
        if (code === 1) {
          const c = ctx.color("stemColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else if (code === 2) {
          const c = ctx.color("leafColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else if (code === 3) {
          const c = ctx.color("flowerColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else {
          const c = ctx.color("centerColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        }
      }
    }
  },
});
