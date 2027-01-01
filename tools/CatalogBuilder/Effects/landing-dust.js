// 착지 먼지: 그림의 가장 아래 줄(땅에 닿는 줄)과 그 좌우 끝을 찾아 발밑에 먼지를 그린다.
// 착지 = 양옆으로 터져 굴러가며 흩어지는 먼지 한 번, 달리기 = 뒷발에서 먼지가 계속 생겨 뒤로 흐르는 반복.
effect({
  name: "착지 먼지",
  language: "ko",
  description: "발밑에서 먼지가 피어오릅니다. 착지하면 양옆으로 먼지가 터져 굴러가며 흩어지고, 달리기 모드는 뒷발에서 먼지가 계속 뒤로 흩날립니다. 점프·착지·달리기 동작에 씁니다.",
  tags: ["dust", "landing", "run", "jump", "footstep", "ground"],
  translations: {
    en: {
      name: "Landing dust",
      description: "Dust puffs up at the feet. Landing bursts dust out to both sides where it rolls and scatters; run modes keep kicking dust back from the rear foot. For jumps, landings and running.",
      labels: {
        mode: "Mode", "mode.land": "Land", "mode.run-left": "Run left", "mode.run-right": "Run right",
        amount: "Amount", spread: "Spread distance", size: "Puff size", height: "Rise height", pebbles: "Pebbles", seed: "Seed",
        dustColor: "Dust color", shadeColor: "Shade color",
        "group:동작": "Behavior", "group:모양": "Shape", "group:색": "Colors",
      },
    },
    ja: {
      name: "着地の土ぼこり", description: "足元から土ぼこりが舞い上がります。着地では左右へ弾けて転がりながら散り、走りモードでは後ろ足から土ぼこりが後ろへ舞い続けます。ジャンプ・着地・走りに。",
      labels: {
        mode: "モード", "mode.land": "着地", "mode.run-left": "左へ走る", "mode.run-right": "右へ走る",
        amount: "量", spread: "広がる距離", size: "ほこりの大きさ", height: "舞い上がる高さ", pebbles: "小石", seed: "シード",
        dustColor: "ほこりの色", shadeColor: "影の色",
        "group:동작": "動作", "group:모양": "形", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "落地尘土", description: "脚下扬起尘土。落地时尘土向两侧炸开、翻滚散去；奔跑模式下后脚不断向后扬起尘土。用于跳跃、落地和奔跑。",
      labels: {
        mode: "模式", "mode.land": "落地", "mode.run-left": "向左跑", "mode.run-right": "向右跑",
        amount: "数量", spread: "扩散距离", size: "尘团大小", height: "扬起高度", pebbles: "小石子", seed: "随机种子",
        dustColor: "尘土颜色", shadeColor: "阴影颜色",
        "group:동작": "行为", "group:모양": "形状", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "落地塵土", description: "腳下揚起塵土。落地時塵土向兩側炸開、翻滾散去；奔跑模式下後腳不斷向後揚起塵土。用於跳躍、落地與奔跑。",
      labels: {
        mode: "模式", "mode.land": "落地", "mode.run-left": "向左跑", "mode.run-right": "向右跑",
        amount: "數量", spread: "擴散距離", size: "塵團大小", height: "揚起高度", pebbles: "小石子", seed: "種子",
        dustColor: "塵土顏色", shadeColor: "陰影顏色",
        "group:동작": "行為", "group:모양": "形狀", "group:색": "顏色",
      },
    },
    es: {
      name: "Polvo de aterrizaje", description: "Se levanta polvo a los pies. Al aterrizar el polvo sale a ambos lados, rueda y se dispersa; en modo carrera el pie trasero no deja de levantar polvo. Para saltos, aterrizajes y carreras.",
      labels: {
        mode: "Modo", "mode.land": "Aterrizar", "mode.run-left": "Correr a la izquierda", "mode.run-right": "Correr a la derecha",
        amount: "Cantidad", spread: "Distancia de dispersión", size: "Tamaño de nubes", height: "Altura", pebbles: "Piedritas", seed: "Semilla",
        dustColor: "Color del polvo", shadeColor: "Color de sombra",
        "group:동작": "Comportamiento", "group:모양": "Forma", "group:색": "Colores",
      },
    },
    fr: {
      name: "Poussière d'atterrissage", description: "La poussière s'élève aux pieds : à l'atterrissage elle jaillit des deux côtés, roule et se disperse ; en course, le pied arrière en soulève sans cesse. Pour sauts, atterrissages et courses.",
      labels: {
        mode: "Mode", "mode.land": "Atterrissage", "mode.run-left": "Course vers la gauche", "mode.run-right": "Course vers la droite",
        amount: "Quantité", spread: "Distance d'étalement", size: "Taille des nuages", height: "Hauteur", pebbles: "Cailloux", seed: "Graine",
        dustColor: "Couleur de poussière", shadeColor: "Couleur d'ombre",
        "group:동작": "Comportement", "group:모양": "Forme", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Landestaub", description: "An den Füßen wirbelt Staub auf. Bei der Landung stiebt er zu beiden Seiten, rollt und verweht; im Laufmodus wirbelt der hintere Fuß ständig Staub nach hinten. Für Sprünge, Landungen und Laufen.",
      labels: {
        mode: "Modus", "mode.land": "Landung", "mode.run-left": "Nach links laufen", "mode.run-right": "Nach rechts laufen",
        amount: "Menge", spread: "Ausbreitung", size: "Wölkchengröße", height: "Steighöhe", pebbles: "Steinchen", seed: "Seed",
        dustColor: "Staubfarbe", shadeColor: "Schattenfarbe",
        "group:동작": "Verhalten", "group:모양": "Form", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Poeira de aterrissagem", description: "A poeira sobe dos pés. Ao aterrissar ela se espalha para os dois lados, rola e se dissipa; no modo corrida o pé de trás levanta poeira sem parar. Para pulos, aterrissagens e corridas.",
      labels: {
        mode: "Modo", "mode.land": "Aterrissar", "mode.run-left": "Correr para a esquerda", "mode.run-right": "Correr para a direita",
        amount: "Quantidade", spread: "Distância de espalhamento", size: "Tamanho das nuvens", height: "Altura", pebbles: "Pedrinhas", seed: "Semente",
        dustColor: "Cor da poeira", shadeColor: "Cor da sombra",
        "group:동작": "Comportamento", "group:모양": "Forma", "group:색": "Cores",
      },
    },
    ru: {
      name: "Пыль при приземлении", description: "Под ногами поднимается пыль. При приземлении она разлетается в обе стороны, катится и рассеивается; в режиме бега задняя нога всё время взбивает пыль назад. Для прыжков, приземлений и бега.",
      labels: {
        mode: "Режим", "mode.land": "Приземление", "mode.run-left": "Бег влево", "mode.run-right": "Бег вправо",
        amount: "Количество", spread: "Дальность разлёта", size: "Размер клубов", height: "Высота подъёма", pebbles: "Камешки", seed: "Зерно",
        dustColor: "Цвет пыли", shadeColor: "Цвет тени",
        "group:동작": "Поведение", "group:모양": "Форма", "group:색": "Цвета",
      },
    },
    tr: {
      name: "İniş tozu", description: "Ayakların dibinden toz kalkar. İnişte toz iki yana fırlar, yuvarlanıp dağılır; koşu modlarında arka ayak sürekli geriye toz savurur. Zıplama, iniş ve koşu için.",
      labels: {
        mode: "Mod", "mode.land": "İniş", "mode.run-left": "Sola koşu", "mode.run-right": "Sağa koşu",
        amount: "Miktar", spread: "Yayılma mesafesi", size: "Toz bulutu boyutu", height: "Yükselme", pebbles: "Çakıllar", seed: "Tohum",
        dustColor: "Toz rengi", shadeColor: "Gölge rengi",
        "group:동작": "Davranış", "group:모양": "Şekil", "group:색": "Renkler",
      },
    },
    id: {
      name: "Debu mendarat", description: "Debu mengepul di kaki. Saat mendarat debu menyembur ke kedua sisi, bergulir, lalu buyar; mode lari terus menendang debu ke belakang dari kaki belakang. Untuk lompat, mendarat, dan berlari.",
      labels: {
        mode: "Mode", "mode.land": "Mendarat", "mode.run-left": "Lari ke kiri", "mode.run-right": "Lari ke kanan",
        amount: "Jumlah", spread: "Jarak sebaran", size: "Ukuran gumpalan", height: "Tinggi naik", pebbles: "Kerikil", seed: "Seed",
        dustColor: "Warna debu", shadeColor: "Warna bayangan",
        "group:동작": "Perilaku", "group:모양": "Bentuk", "group:색": "Warna",
      },
    },
    vi: {
      name: "Bụi tiếp đất", description: "Bụi bốc lên dưới chân. Khi tiếp đất bụi bung ra hai bên, lăn đi rồi tan; chế độ chạy thì chân sau liên tục tung bụi về phía sau. Dùng cho nhảy, tiếp đất và chạy.",
      labels: {
        mode: "Chế độ", "mode.land": "Tiếp đất", "mode.run-left": "Chạy sang trái", "mode.run-right": "Chạy sang phải",
        amount: "Số lượng", spread: "Khoảng lan", size: "Kích thước cụm bụi", height: "Độ cao bốc lên", pebbles: "Sỏi nhỏ", seed: "Hạt giống",
        dustColor: "Màu bụi", shadeColor: "Màu bóng",
        "group:동작": "Hành vi", "group:모양": "Hình dạng", "group:색": "Màu",
      },
    },
    th: {
      name: "ฝุ่นตอนลงพื้น", description: "ฝุ่นฟุ้งขึ้นที่เท้า ตอนลงพื้นฝุ่นพุ่งออกสองข้าง กลิ้งแล้วจางไป ส่วนโหมดวิ่งเท้าหลังจะเตะฝุ่นไปข้างหลังต่อเนื่อง ใช้กับการกระโดด ลงพื้น และวิ่ง",
      labels: {
        mode: "โหมด", "mode.land": "ลงพื้น", "mode.run-left": "วิ่งไปซ้าย", "mode.run-right": "วิ่งไปขวา",
        amount: "ปริมาณ", spread: "ระยะกระจาย", size: "ขนาดก้อนฝุ่น", height: "ความสูงที่ฟุ้ง", pebbles: "กรวดเล็ก", seed: "ซีด",
        dustColor: "สีฝุ่น", shadeColor: "สีเงา",
        "group:동작": "การทำงาน", "group:모양": "รูปทรง", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "original",
  previewFrames: 10,
  settings: [
    { key: "mode", label: "모드", type: "choice", default: "land", group: "동작",
      choices: [{ value: "land", label: "착지" }, { value: "run-left", label: "왼쪽으로 달리기" }, { value: "run-right", label: "오른쪽으로 달리기" }] },
    { key: "pebbles", label: "돌멩이", type: "bool", default: true, group: "동작" },
    { key: "amount", label: "양", type: "int", min: 1, max: 8, default: 3, group: "모양" },
    { key: "spread", label: "퍼지는 거리", type: "int", min: 2, max: 32, default: 6, group: "모양" },
    { key: "size", label: "먼지 크기", type: "int", min: 1, max: 8, default: 4, group: "모양" },
    { key: "height", label: "떠오르는 높이", type: "int", min: 0, max: 16, default: 3, group: "모양" },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "모양" },
    { key: "dustColor", label: "먼지 색", type: "color", default: "#f3ecdc", group: "색" },
    { key: "shadeColor", label: "그늘 색", type: "color", default: "#a58d6b", group: "색" },
  ],
  // 옆으로는 발끝에서 퍼지는 거리 + 먼지 크기만큼, 위로는 떠오르는 높이가 그림 높이를 넘는 만큼
  padding(s, w, h) {
    const side = s.spread + Math.ceil(s.size * 1.55) + 2;
    const up = Math.max(0, s.height + s.size * 2 + 2 - h);
    return [side, up, side, 0];
  },
  render(img, ctx, s) {
    const p = Math.min(Math.max(ctx.progress, 0), 1);
    const w = img.width, h = img.height, d = img.data;
    const mode = s.mode === "run-left" ? 1 : s.mode === "run-right" ? 2 : 0;
    if (mode === 0 && p >= 1) return;

    // 땅에 닿는 줄: 가장 아래 보이는 줄과 그 줄의 좌우 끝
    let ground = -1;
    for (let y = h - 1; y >= 0 && ground < 0; y--) {
      for (let x = 0; x < w; x++) if (d[(y * w + x) * 4 + 3] > 0) { ground = y; break; }
    }
    if (ground < 0) return;
    let footL = w, footR = -1;
    for (let x = 0; x < w; x++) {
      if (d[(ground * w + x) * 4 + 3] === 0) continue;
      if (x < footL) footL = x;
      footR = x;
    }

    const clamp01 = (v) => Math.min(Math.max(v, 0), 1);
    const easeOut = (v) => 1 - (1 - v) * (1 - v);
    // 칸 표시: 0 = 없음, 1 = 테두리(그늘 색), 2 = 먼지, 3 = 중간 그늘(먼지·그늘 색 반반), 4 = 돌멩이(그늘 색)
    const mask = new Uint8Array(w * h);
    // 먼지 동그라미: 아래쪽은 중간 그늘, 바깥은 1칸 테두리, density(0~1)로 규칙 디더링하며 옅어진다
    const circle = (px, py, r, density) => {
      if (r < 0.5 || density <= 0) return;
      const x0 = Math.max(0, Math.floor(px - r - 2)), x1 = Math.min(w - 1, Math.ceil(px + r + 2));
      const y0 = Math.max(0, Math.floor(py - r - 2)), y1 = Math.min(ground, Math.ceil(py + r + 2));
      const level = density * 16;
      for (let y = y0; y <= y1; y++) {
        for (let x = x0; x <= x1; x++) {
          const dx = x + 0.5 - px, dy = y + 0.5 - py;
          const dist = Math.sqrt(dx * dx + dy * dy);
          if (dist > r + 1) continue;
          if (ctx.bayer4(x, y) >= level) continue;
          const j = y * w + x;
          if (dist <= r) mask[j] = r >= 1.5 && dy > r * 0.25 - dx * 0.3 ? 3 : 2;
          else if (mask[j] === 0) mask[j] = 1;
        }
      }
    };
    // 먼지 뭉치 = 큰 동그라미 + 나아가는 쪽 아래에 작은 동그라미(구르는 먼지 모양)
    const puff = (px, py, r, density, sgn) => {
      circle(px, py, r, density);
      if (r >= 1.5) circle(px + sgn * r * 0.95, py + r * 0.4, r * 0.6, density);
    };
    const pebble = (x, y) => {
      if (x >= 0 && y >= 0 && x < w && y <= ground) mask[y * w + x] = 4;
    };

    if (mode === 0) {
      // 착지: 땅에 닿는 순간 발 양옆으로 납작한 먼지 줄이 튀고
      if (p < 0.3) {
        const reach = Math.round(s.spread * 0.8 * easeOut(p / 0.3)) + 1;
        const level = (1 - p / 0.3) * 16;
        for (let k = 1; k <= reach; k++) {
          if (ctx.bayer4(k, ground) >= level + 4 - k) continue;
          if (footL - k >= 0) mask[ground * w + footL - k] = 2;
          if (footR + k < w) mask[ground * w + footR + k] = 2;
        }
      }
      // 양옆으로 뭉치가 굴러 나가며 커졌다가 흩어진다(멀리 가는 뭉치일수록 작고 조금씩 늦게 출발)
      for (let side = 0; side < 2; side++) {
        const sgn = side === 0 ? -1 : 1;
        const edge = side === 0 ? footL + 0.5 : footR + 0.5;
        for (let j = 0; j < s.amount; j++) {
          const key = side * 16 + j;
          const delay = j * 0.07;
          const q = clamp01((p - delay) / (1 - delay));
          if (q <= 0 && p > 0) continue;
          const order = s.amount > 1 ? j / (s.amount - 1) : 0;
          const far = Math.min(1, (0.3 + 0.7 * (j + 1) / s.amount) * (0.85 + 0.3 * ctx.hash(key, 0, s.seed, 1)));
          const r = s.size * (1 - 0.4 * order) * (0.85 + 0.15 * ctx.hash(key, 0, s.seed, 2)) * (0.45 + 0.55 * easeOut(clamp01(q / 0.45))) * (1 - 0.3 * q);
          const dist = s.spread * far * easeOut(q);
          const rise = s.height * (0.3 + 0.7 * ctx.hash(key, 0, s.seed, 3)) * easeOut(q);
          puff(edge + sgn * (dist + r * 0.2), ground + 1 - r - rise, r, 1 - clamp01((q - 0.3) / 0.62), sgn);
        }
        // 돌멩이: 발끝에서 포물선으로 톡 튄다
        if (s.pebbles) {
          for (let j = 0; j < 2; j++) {
            const key = side * 16 + j + 8;
            const life = 0.45 + 0.3 * ctx.hash(key, 0, s.seed, 4);
            const q = p / life;
            if (q >= 1) continue;
            const dist = (s.spread + s.size) * (0.6 + 0.4 * ctx.hash(key, 0, s.seed, 5)) * q;
            const hop = (s.height + 2) * (0.6 + 0.4 * ctx.hash(key, 0, s.seed, 6)) * 4 * q * (1 - q);
            pebble(Math.floor(edge + sgn * (dist + 1)), Math.floor(ground + 0.5 - hop));
          }
        }
      }
    } else {
      // 달리기: 뒷발에서 뭉치가 번갈아 생겨 뒤로 흐르며 떠올라 흩어진다(범위 동안 정수 번 돌아 끊김 없이 반복)
      const sgn = mode === 2 ? -1 : 1;
      const edge = mode === 2 ? footL + 0.5 : footR + 0.5;
      const cycles = 2;
      const m = s.amount + 1;
      for (let j = 0; j < m; j++) {
        const phase = p * cycles + j / m;
        const age = phase - Math.floor(phase);
        const key = (Math.floor(phase) % cycles) * m + j;
        const r = s.size * (0.55 + 0.45 * ctx.hash(key, 0, s.seed, 2)) * (0.5 + 0.5 * easeOut(age));
        const dist = s.spread * (0.5 + 0.5 * ctx.hash(key, 0, s.seed, 1)) * easeOut(age);
        const rise = s.height * (0.4 + 0.6 * ctx.hash(key, 0, s.seed, 3)) * age;
        puff(edge + sgn * (dist + r * 0.2), ground + 1 - r - rise, r, 1 - clamp01((age - 0.25) / 0.7), sgn);
      }
      if (s.pebbles) {
        for (let j = 0; j < 2; j++) {
          const phase = p * cycles + j * 0.5 + 0.2;
          const age = phase - Math.floor(phase);
          if (age >= 0.6) continue;
          const q = age / 0.6;
          const key = (Math.floor(phase) % cycles) * 2 + j;
          const dist = (s.spread * 0.8 + 1) * (0.6 + 0.4 * ctx.hash(key, 0, s.seed, 5)) * q;
          const hop = (s.height + 1) * (0.5 + 0.5 * ctx.hash(key, 0, s.seed, 6)) * 4 * q * (1 - q);
          pebble(Math.floor(edge + sgn * (dist + 1)), Math.floor(ground + 0.5 - hop));
        }
      }
    }

    for (let y = 0; y <= ground; y++) {
      for (let x = 0; x < w; x++) {
        const m = mask[y * w + x];
        const i = (y * w + x) * 4;
        // 먼지는 그림 뒤에(비어 있는 칸에만)
        if (m === 0 || d[i + 3] !== 0) continue;
        if (m === 2) {
          const c = ctx.color("dustColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else if (m === 3) {
          const a = ctx.color("dustColor", x, y);
          const b = ctx.color("shadeColor", x, y);
          d[i] = (a.r + b.r) >> 1; d[i + 1] = (a.g + b.g) >> 1; d[i + 2] = (a.b + b.b) >> 1; d[i + 3] = (a.a + b.a) >> 1;
        } else {
          const c = ctx.color("shadeColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        }
      }
    }
  },
});
