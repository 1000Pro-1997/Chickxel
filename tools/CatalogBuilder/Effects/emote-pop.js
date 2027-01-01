// 감정 표현: 머리 위에 감정 아이콘이 0 → 1.3 → 1로 튀어나오고(글리프 최근접 확대) 살짝 흔들리다 사라진다. 말풍선 배경을 켤 수 있다.
// 글리프 칸(SLOT = 9): [너비, 높이, 행 비트마스크 7개(왼쪽이 높은 비트)]. GM = 본색, GA = 그늘/받침, GH = 하이라이트
const SLOT = 9;
const GM = [
  2, 6, 0b11, 0b11, 0b11, 0b11, 0b00, 0b11, 0, // 0 느낌표
  5, 7, 0b01110, 0b11011, 0b00011, 0b00110, 0b00100, 0b00000, 0b00100, // 1 물음표
  7, 6, 0b0110110, 0b1111111, 0b1111111, 0b0111110, 0b0011100, 0b0001000, 0, // 2 하트
  7, 7, 0b0010100, 0b0010100, 0b1100011, 0b0000000, 0b1100011, 0b0010100, 0b0010100, // 3 화남(핏대)
  5, 6, 0b00100, 0b01110, 0b01110, 0b11111, 0b11111, 0b01110, 0, // 4 땀방울
  5, 6, 0b00110, 0b00101, 0b00100, 0b00100, 0b11100, 0b11100, 0, // 5 음표
  5, 7, 0b01110, 0b11111, 0b11111, 0b11111, 0b01110, 0b01110, 0b00100, // 6 전구
  8, 2, 0b11011011, 0b11011011, 0, 0, 0, 0, 0, // 7 말줄임(점 셋)
];
const GA = [
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0b0000001, 0b0000010, 0b0000100, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0b00001, 0b00010, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0b01110, 0b00100,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
];
const GH = [
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0b1000000, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0b01000, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
  0, 0, 0, 0b01000, 0, 0, 0, 0, 0,
  0, 0, 0, 0, 0, 0, 0, 0, 0,
];
// 자동 색: 아이콘마다 [본색 rgb, 그늘 rgb, 하이라이트 rgb]
const PAL = [
  255, 59, 59, 176, 30, 46, 255, 208, 200,
  74, 168, 255, 42, 111, 208, 216, 238, 255,
  255, 77, 109, 194, 42, 74, 255, 214, 222,
  255, 53, 53, 176, 30, 46, 255, 192, 184,
  98, 200, 255, 47, 143, 224, 240, 252, 255,
  181, 124, 255, 123, 74, 214, 232, 216, 255,
  255, 225, 74, 154, 160, 180, 255, 251, 224,
  255, 255, 255, 200, 200, 210, 255, 255, 255,
];

effect({
  name: "감정 표현",
  language: "ko",
  description: "머리 위에 느낌표·물음표·하트·핏대·땀방울·음표·전구·말줄임 아이콘이 통통 튀어나왔다가 사라집니다. 대화나 반응 연출에 쓰며 말풍선을 붙일 수 있습니다.",
  tags: ["emote", "emoji", "icon", "reaction", "speech-bubble", "status"],
  translations: {
    en: {
      name: "Emote pop",
      description: "An exclamation, question, heart, anger, sweat, music, idea or ellipsis icon pops up above the head with a bounce, then fades. For reactions and dialogue; can sit in a speech bubble.",
      labels: {
        icon: "Icon", "icon.exclamation": "Exclamation", "icon.question": "Question", "icon.heart": "Heart", "icon.anger": "Anger vein",
        "icon.sweat": "Sweat drop", "icon.note": "Music note", "icon.idea": "Light bulb", "icon.ellipsis": "Ellipsis",
        bubble: "Speech bubble", scale: "Scale", outline: "Outline",
        popLength: "Pop length (% of range)", idle: "Idle motion", fadeOut: "Fade out at the end", gap: "Gap above head", offsetX: "Horizontal offset",
        autoColor: "Icon's own colors", color: "Icon color", bubbleColor: "Bubble color", outlineColor: "Outline color",
        "group:모양": "Shape", "group:움직임": "Motion", "group:색": "Colors",
      },
    },
    ja: {
      name: "エモート", description: "頭の上に！・？・ハート・怒りマーク・汗・音符・電球・…のアイコンがぴょんと飛び出して消えます。リアクションや会話の演出に。吹き出しも付けられます。",
      labels: {
        icon: "アイコン", "icon.exclamation": "びっくり", "icon.question": "はてな", "icon.heart": "ハート", "icon.anger": "怒りマーク",
        "icon.sweat": "汗", "icon.note": "音符", "icon.idea": "電球", "icon.ellipsis": "三点リーダー",
        bubble: "吹き出し", scale: "倍率", outline: "縁取り",
        popLength: "飛び出す長さ（範囲の%）", idle: "待機中の動き", fadeOut: "最後に消える", gap: "頭からの間隔", offsetX: "横のずれ",
        autoColor: "アイコンごとの色", color: "アイコンの色", bubbleColor: "吹き出しの色", outlineColor: "縁取りの色",
        "group:모양": "形", "group:움직임": "動き", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "表情气泡", description: "头顶弹出感叹号、问号、爱心、生气符号、汗滴、音符、灯泡或省略号图标，弹跳后消失。用于反应和对话演出，可加对话气泡。",
      labels: {
        icon: "图标", "icon.exclamation": "感叹号", "icon.question": "问号", "icon.heart": "爱心", "icon.anger": "生气符号",
        "icon.sweat": "汗滴", "icon.note": "音符", "icon.idea": "灯泡", "icon.ellipsis": "省略号",
        bubble: "对话气泡", scale: "倍数", outline: "描边",
        popLength: "弹出时长（范围的%）", idle: "待机动作", fadeOut: "结尾淡出", gap: "距头顶间隔", offsetX: "水平偏移",
        autoColor: "图标自带颜色", color: "图标颜色", bubbleColor: "气泡颜色", outlineColor: "描边颜色",
        "group:모양": "形状", "group:움직임": "运动", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "表情氣泡", description: "頭頂彈出驚嘆號、問號、愛心、生氣符號、汗滴、音符、燈泡或省略號圖示，彈跳後消失。用於反應和對話演出，可加對話氣泡。",
      labels: {
        icon: "圖示", "icon.exclamation": "驚嘆號", "icon.question": "問號", "icon.heart": "愛心", "icon.anger": "生氣符號",
        "icon.sweat": "汗滴", "icon.note": "音符", "icon.idea": "燈泡", "icon.ellipsis": "省略號",
        bubble: "對話氣泡", scale: "倍數", outline: "描邊",
        popLength: "彈出時長（範圍的%）", idle: "待機動作", fadeOut: "結尾淡出", gap: "距頭頂間隔", offsetX: "水平偏移",
        autoColor: "圖示自帶顏色", color: "圖示顏色", bubbleColor: "氣泡顏色", outlineColor: "描邊顏色",
        "group:모양": "形狀", "group:움직임": "動態", "group:색": "顏色",
      },
    },
    es: {
      name: "Emote emergente", description: "Un icono de exclamación, pregunta, corazón, enfado, sudor, nota, idea o puntos suspensivos salta sobre la cabeza y se desvanece. Para reacciones y diálogos, con bocadillo opcional.",
      labels: {
        icon: "Icono", "icon.exclamation": "Exclamación", "icon.question": "Pregunta", "icon.heart": "Corazón", "icon.anger": "Vena de enfado",
        "icon.sweat": "Gota de sudor", "icon.note": "Nota musical", "icon.idea": "Bombilla", "icon.ellipsis": "Puntos suspensivos",
        bubble: "Bocadillo", scale: "Escala", outline: "Contorno",
        popLength: "Duración del salto (% del rango)", idle: "Movimiento en reposo", fadeOut: "Desvanecer al final", gap: "Separación de la cabeza", offsetX: "Desplazamiento horizontal",
        autoColor: "Colores propios del icono", color: "Color del icono", bubbleColor: "Color del bocadillo", outlineColor: "Color del contorno",
        "group:모양": "Forma", "group:움직임": "Movimiento", "group:색": "Colores",
      },
    },
    fr: {
      name: "Émote surgissante", description: "Une icône exclamation, question, cœur, colère, goutte de sueur, note, ampoule ou points de suspension surgit au-dessus de la tête puis s'efface. Pour réactions et dialogues, avec bulle en option.",
      labels: {
        icon: "Icône", "icon.exclamation": "Exclamation", "icon.question": "Question", "icon.heart": "Cœur", "icon.anger": "Veine de colère",
        "icon.sweat": "Goutte de sueur", "icon.note": "Note de musique", "icon.idea": "Ampoule", "icon.ellipsis": "Points de suspension",
        bubble: "Bulle de dialogue", scale: "Échelle", outline: "Contour",
        popLength: "Durée d'apparition (% de la plage)", idle: "Mouvement au repos", fadeOut: "Disparaître à la fin", gap: "Écart au-dessus de la tête", offsetX: "Décalage horizontal",
        autoColor: "Couleurs propres à l'icône", color: "Couleur de l'icône", bubbleColor: "Couleur de la bulle", outlineColor: "Couleur du contour",
        "group:모양": "Forme", "group:움직임": "Mouvement", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Emote-Pop", description: "Ein Ausrufe-, Frage-, Herz-, Wut-, Schweiß-, Noten-, Glühbirnen- oder Pünktchen-Symbol springt über dem Kopf auf und verblasst. Für Reaktionen und Dialoge, optional in einer Sprechblase.",
      labels: {
        icon: "Symbol", "icon.exclamation": "Ausrufezeichen", "icon.question": "Fragezeichen", "icon.heart": "Herz", "icon.anger": "Wutader",
        "icon.sweat": "Schweißtropfen", "icon.note": "Musiknote", "icon.idea": "Glühbirne", "icon.ellipsis": "Pünktchen",
        bubble: "Sprechblase", scale: "Skalierung", outline: "Kontur",
        popLength: "Aufspringdauer (% des Bereichs)", idle: "Bewegung im Stillstand", fadeOut: "Am Ende ausblenden", gap: "Abstand über dem Kopf", offsetX: "Horizontaler Versatz",
        autoColor: "Eigene Farben des Symbols", color: "Symbolfarbe", bubbleColor: "Blasenfarbe", outlineColor: "Konturfarbe",
        "group:모양": "Form", "group:움직임": "Bewegung", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Emote saltitante", description: "Um ícone de exclamação, pergunta, coração, raiva, suor, nota, ideia ou reticências salta acima da cabeça e some. Para reações e diálogos, com balão de fala opcional.",
      labels: {
        icon: "Ícone", "icon.exclamation": "Exclamação", "icon.question": "Interrogação", "icon.heart": "Coração", "icon.anger": "Veia de raiva",
        "icon.sweat": "Gota de suor", "icon.note": "Nota musical", "icon.idea": "Lâmpada", "icon.ellipsis": "Reticências",
        bubble: "Balão de fala", scale: "Escala", outline: "Contorno",
        popLength: "Duração do salto (% do intervalo)", idle: "Movimento parado", fadeOut: "Sumir no final", gap: "Distância da cabeça", offsetX: "Deslocamento horizontal",
        autoColor: "Cores próprias do ícone", color: "Cor do ícone", bubbleColor: "Cor do balão", outlineColor: "Cor do contorno",
        "group:모양": "Forma", "group:움직임": "Movimento", "group:색": "Cores",
      },
    },
    ru: {
      name: "Всплывающая эмоция", description: "Над головой с подскоком выскакивает значок: восклицание, вопрос, сердце, злость, капля пота, нота, лампочка или многоточие, затем тает. Для реакций и диалогов, можно в облачке.",
      labels: {
        icon: "Значок", "icon.exclamation": "Восклицание", "icon.question": "Вопрос", "icon.heart": "Сердце", "icon.anger": "Знак злости",
        "icon.sweat": "Капля пота", "icon.note": "Нота", "icon.idea": "Лампочка", "icon.ellipsis": "Многоточие",
        bubble: "Облачко реплики", scale: "Масштаб", outline: "Обводка",
        popLength: "Длительность появления (% диапазона)", idle: "Движение в покое", fadeOut: "Растаять в конце", gap: "Отступ над головой", offsetX: "Сдвиг по горизонтали",
        autoColor: "Собственные цвета значка", color: "Цвет значка", bubbleColor: "Цвет облачка", outlineColor: "Цвет обводки",
        "group:모양": "Форма", "group:움직임": "Движение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Duygu simgesi", description: "Başın üstünde ünlem, soru, kalp, öfke, ter damlası, nota, ampul ya da üç nokta simgesi zıplayarak belirir ve kaybolur. Tepkiler ve diyaloglar için; konuşma balonu eklenebilir.",
      labels: {
        icon: "Simge", "icon.exclamation": "Ünlem", "icon.question": "Soru", "icon.heart": "Kalp", "icon.anger": "Öfke damarı",
        "icon.sweat": "Ter damlası", "icon.note": "Nota", "icon.idea": "Ampul", "icon.ellipsis": "Üç nokta",
        bubble: "Konuşma balonu", scale: "Ölçek", outline: "Kontur",
        popLength: "Belirme süresi (aralığın %)", idle: "Bekleme hareketi", fadeOut: "Sonunda kaybol", gap: "Baş üstü boşluk", offsetX: "Yatay kaydırma",
        autoColor: "Simgenin kendi renkleri", color: "Simge rengi", bubbleColor: "Balon rengi", outlineColor: "Kontur rengi",
        "group:모양": "Şekil", "group:움직임": "Hareket", "group:색": "Renkler",
      },
    },
    id: {
      name: "Emote muncul", description: "Ikon seru, tanya, hati, marah, keringat, not musik, lampu, atau elipsis melompat muncul di atas kepala lalu memudar. Untuk reaksi dan dialog, bisa dengan balon bicara.",
      labels: {
        icon: "Ikon", "icon.exclamation": "Tanda seru", "icon.question": "Tanda tanya", "icon.heart": "Hati", "icon.anger": "Urat marah",
        "icon.sweat": "Tetes keringat", "icon.note": "Not musik", "icon.idea": "Bola lampu", "icon.ellipsis": "Elipsis",
        bubble: "Balon bicara", scale: "Skala", outline: "Garis tepi",
        popLength: "Lama muncul (% rentang)", idle: "Gerakan diam", fadeOut: "Memudar di akhir", gap: "Jarak di atas kepala", offsetX: "Geser horizontal",
        autoColor: "Warna bawaan ikon", color: "Warna ikon", bubbleColor: "Warna balon", outlineColor: "Warna garis tepi",
        "group:모양": "Bentuk", "group:움직임": "Gerakan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Biểu cảm bật lên", description: "Biểu tượng chấm than, chấm hỏi, trái tim, giận, giọt mồ hôi, nốt nhạc, bóng đèn hoặc ba chấm nảy lên trên đầu rồi mờ đi. Dùng cho phản ứng và hội thoại, có thể kèm bong bóng thoại.",
      labels: {
        icon: "Biểu tượng", "icon.exclamation": "Chấm than", "icon.question": "Chấm hỏi", "icon.heart": "Trái tim", "icon.anger": "Dấu giận",
        "icon.sweat": "Giọt mồ hôi", "icon.note": "Nốt nhạc", "icon.idea": "Bóng đèn", "icon.ellipsis": "Ba chấm",
        bubble: "Bong bóng thoại", scale: "Tỉ lệ", outline: "Viền",
        popLength: "Thời gian bật (% khoảng)", idle: "Chuyển động khi chờ", fadeOut: "Mờ dần ở cuối", gap: "Khoảng cách trên đầu", offsetX: "Lệch ngang",
        autoColor: "Màu riêng của biểu tượng", color: "Màu biểu tượng", bubbleColor: "Màu bong bóng", outlineColor: "Màu viền",
        "group:모양": "Hình dạng", "group:움직임": "Chuyển động", "group:색": "Màu",
      },
    },
    th: {
      name: "อีโมตเด้ง", description: "ไอคอนตกใจ คำถาม หัวใจ โกรธ เหงื่อ โน้ตดนตรี หลอดไฟ หรือจุดสามจุด เด้งขึ้นเหนือหัวแล้วจางหาย ใช้แสดงปฏิกิริยาและบทสนทนา ใส่กรอบคำพูดได้",
      labels: {
        icon: "ไอคอน", "icon.exclamation": "ตกใจ", "icon.question": "คำถาม", "icon.heart": "หัวใจ", "icon.anger": "เส้นเลือดโกรธ",
        "icon.sweat": "หยดเหงื่อ", "icon.note": "โน้ตดนตรี", "icon.idea": "หลอดไฟ", "icon.ellipsis": "จุดสามจุด",
        bubble: "กรอบคำพูด", scale: "ขนาดเท่า", outline: "เส้นขอบ",
        popLength: "ระยะเด้ง (% ของช่วง)", idle: "การขยับตอนนิ่ง", fadeOut: "จางหายตอนท้าย", gap: "ระยะเหนือหัว", offsetX: "เลื่อนแนวนอน",
        autoColor: "สีประจำไอคอน", color: "สีไอคอน", bubbleColor: "สีกรอบคำพูด", outlineColor: "สีเส้นขอบ",
        "group:모양": "รูปทรง", "group:움직임": "การเคลื่อนไหว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "original",
  previewFrames: 10,
  settings: [
    { key: "icon", label: "아이콘", type: "choice", default: "exclamation", group: "모양",
      choices: [
        { value: "exclamation", label: "느낌표" }, { value: "question", label: "물음표" }, { value: "heart", label: "하트" },
        { value: "anger", label: "화남(핏대)" }, { value: "sweat", label: "땀방울" }, { value: "note", label: "음표" },
        { value: "idea", label: "전구(아이디어)" }, { value: "ellipsis", label: "말줄임(…)" },
      ] },
    { key: "bubble", label: "말풍선", type: "bool", default: false, group: "모양" },
    { key: "scale", label: "배율", type: "int", min: 1, max: 2, default: 1, group: "모양" },
    { key: "outline", label: "외곽선", type: "bool", default: true, group: "모양", when: { bubble: false } },
    { key: "popLength", label: "튀어나오는 길이(범위의 %)", type: "int", min: 10, max: 60, default: 30, group: "움직임" },
    { key: "idle", label: "가만히 있을 때 움직임", type: "bool", default: true, group: "움직임" },
    { key: "fadeOut", label: "끝에 사라지기", type: "bool", default: true, group: "움직임" },
    { key: "gap", label: "머리 위 간격", type: "int", min: -4, max: 12, default: 2, group: "움직임" },
    { key: "offsetX", label: "가로 위치", type: "int", min: -16, max: 16, default: 0, group: "움직임" },
    { key: "autoColor", label: "아이콘별 색", type: "bool", default: true, group: "색" },
    { key: "color", label: "아이콘 색", type: "color", default: "#ff3b3b", group: "색", when: { autoColor: false } },
    { key: "bubbleColor", label: "말풍선 색", type: "color", default: "#ffffff", group: "색", when: { bubble: true } },
    { key: "outlineColor", label: "외곽선 색", type: "color", default: "#1f1a2e", group: "색" },
  ],
  padding(s, w) {
    const sc = s.scale;
    // 아이콘별 크기(말풍선·전구 빛살 포함)
    let gw = 7, gh = 7;
    if (s.icon === "exclamation") { gw = 2; gh = 6; }
    else if (s.icon === "question") { gw = 5; gh = 7; }
    else if (s.icon === "heart") { gw = 7; gh = 6; }
    else if (s.icon === "sweat") { gw = 5; gh = 6; }
    else if (s.icon === "note") { gw = 5; gh = 6; }
    else if (s.icon === "idea") { gw = 5; gh = 7; }
    else if (s.icon === "ellipsis") { gw = 8; gh = 2; }
    let lw = gw, lh = gh;
    if (s.bubble) { lw = Math.max(gw + 2, 7); lh = Math.max(gh + 2, 6) + 2; }
    else if (s.icon === "idea") { lw = gw + 4; lh = gh + 2; }
    const peak = 1.3;
    const top = Math.max(0, Math.ceil(s.gap + lh * sc * peak + 2));
    const side = Math.max(0, Math.ceil(lw * sc * peak / 2 + 2 + Math.abs(s.offsetX) - w / 2));
    // 땀방울(말풍선 없이)은 머리 오른쪽 가장자리에 붙는다
    if (s.icon === "sweat" && !s.bubble) {
      const reach = lw * sc * peak / 2 + 2;
      return [Math.max(0, Math.ceil(reach - s.offsetX - w / 2)), top, Math.max(0, Math.ceil(reach + s.offsetX)), 0];
    }
    return [side, top, side, 0];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    let top = -1, bottom = -1, left = w, right = -1;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        if (top < 0) top = y;
        bottom = y;
        if (x < left) left = x;
        if (x > right) right = x;
      }
    }
    if (top < 0) return;
    const bh = bottom - top + 1;
    const headRows = Math.max(2, Math.round(bh * 0.4));
    let sum = 0, cnt = 0, hr = -1;
    for (let y = top; y < top + headRows; y++) {
      for (let x = left; x <= right; x++) {
        if (d[(y * w + x) * 4 + 3] === 0) continue;
        sum += x; cnt++;
        if (x > hr) hr = x;
      }
    }
    const hx = sum / cnt + 0.5;

    const icon = s.icon === "exclamation" ? 0 : s.icon === "question" ? 1 : s.icon === "heart" ? 2 : s.icon === "anger" ? 3
      : s.icon === "sweat" ? 4 : s.icon === "note" ? 5 : s.icon === "idea" ? 6 : 7;
    const bubble = s.bubble;
    const t = Math.min(1, Math.max(0, ctx.progress));
    const pl = s.popLength / 100;
    const idleMotion = s.idle;

    // 라벨 지도(1배): 0 빈칸, 1 말풍선, 2 본색, 3 그늘, 4 하이라이트, 5 빛살(외곽선 없음)
    const MW = 16;
    const lm = new Uint8Array(MW * MW);
    const g = icon * SLOT;
    const gw = GM[g], gh = GM[g + 1];
    let lw = gw, lh = gh, mx = 0, my = 0;
    const idle = t < pl ? 0 : (t - pl) / Math.max(1e-6, 1 - pl);
    if (bubble) {
      lw = Math.max(gw + 2, 7);
      const bbh = Math.max(gh + 2, 6);
      lh = bbh + 2;
      mx = Math.floor((lw - gw) / 2);
      my = Math.floor((bbh - gh) / 2);
      for (let y = 0; y < bbh; y++) {
        for (let x = 0; x < lw; x++) {
          // 둥근 모서리: 모서리마다 세 칸을 깎는다
          const ex = Math.min(x, lw - 1 - x), ey = Math.min(y, bbh - 1 - y);
          if (ex + ey < 2) continue;
          lm[y * MW + x] = 1;
        }
      }
      // 꼬리: 가운데에서 왼쪽 아래로
      const tx = Math.floor(lw / 2) - 1;
      lm[bbh * MW + tx] = 1;
      lm[bbh * MW + tx + 1] = 1;
      lm[(bbh + 1) * MW + tx] = 1;
    } else if (icon === 6) {
      lw = gw + 4; lh = gh + 2; mx = 2; my = 2;
      // 빛살: 가만히 있을 때 깜빡인다
      if (t >= pl && (!idleMotion || Math.floor(idle * 6) % 2 === 0)) {
        lm[0 * MW + mx + 2] = 5;
        lm[1 * MW + mx - 1] = 5; lm[1 * MW + mx + 5] = 5;
        lm[(my + 2) * MW + 0] = 5; lm[(my + 2) * MW + lw - 1] = 5;
      }
    }
    for (let y = 0; y < gh; y++) {
      for (let x = 0; x < gw; x++) {
        const sh = gw - 1 - x;
        if (((GM[g + 2 + y] >> sh) & 1) === 0) continue;
        // 말줄임: 점이 하나씩 나타난다
        if (icon === 7) {
          const dot = Math.floor(x / 3);
          const start = bubble ? pl * 0.9 + dot * 0.13 : dot * 0.13;
          if (t < start) continue;
        }
        let l = 2;
        if ((GA[g + 2 + y] >> sh) & 1) l = 3;
        if ((GH[g + 2 + y] >> sh) & 1) l = 4;
        lm[(y + my) * MW + x + mx] = l;
      }
    }

    // 튀어나오기: 0 → 1.3 → 1 (앞 절반에 1.3까지 빠르게, 뒤 절반에 1로)
    let f = 1;
    if (t < pl) {
      const u = t / pl;
      f = u < 0.5 ? 1.3 * (1 - (1 - u / 0.5) * (1 - u / 0.5)) : 1.3 - 0.3 * (u - 0.5) / 0.5;
    }
    // 가만히 있을 때: 통통(기본), 땀은 흘러내림, 음표는 좌우로, 핏대는 두근
    let dx = 0, dy = 0;
    if (t >= pl && idleMotion) {
      if (icon === 4 && !bubble) dy = Math.min(2, Math.floor(idle * 3));
      else if (icon === 5) dx = Math.round(Math.sin(2 * Math.PI * idle * 2));
      else if (icon === 3) f = Math.floor(idle * 8) % 2 === 1 ? 1.2 : 1;
      else dy = -Math.round(Math.max(0, Math.sin(2 * Math.PI * idle * 2)));
    }
    // 끝에 사라지기: 마지막 25%를 디더로(0-16 단계)
    let level = 16;
    if (s.fadeOut && t > 0.75) level = Math.round(16 * (1 - (t - 0.75) / 0.25));
    if (level <= 0) return;

    const sc = s.scale;
    const sw = Math.round(lw * sc * f), shh = Math.round(lh * sc * f);
    if (sw < 1 || shh < 1) return;
    let ax = hx + s.offsetX, ay = top - s.gap;
    if (icon === 4 && !bubble) {
      // 땀방울: 머리 오른쪽 위 가장자리에 붙는다
      ax = hr + 1 + s.offsetX;
      ay = top + Math.round(bh * 0.35) - s.gap;
    }
    const x0 = Math.round(ax - sw / 2) + dx, y0 = ay - shh + dy;
    const lab = (ox, oy) => (ox < 0 || oy < 0 || ox >= sw || oy >= shh) ? 0 : lm[Math.floor(oy * lh / shh) * MW + Math.floor(ox * lw / sw)];
    const solid = (ox, oy) => {
      const l = lab(ox, oy);
      return l >= 1 && l <= 4;
    };
    const outline = bubble || s.outline;
    const auto = s.autoColor;
    const pi = icon * 9;
    // 말줄임의 점: 말풍선 안이면 어두운 회색
    const dark = icon === 7 && bubble;
    const put = (x, y, r, gg, b, a) => {
      const i = (y * w + x) * 4;
      if (a >= 255) {
        d[i] = r; d[i + 1] = gg; d[i + 2] = b; d[i + 3] = 255;
        return;
      }
      const k = a / 255, da = d[i + 3] / 255;
      const oa = k + da * (1 - k);
      if (oa <= 0) return;
      d[i] = Math.round((r * k + d[i] * da * (1 - k)) / oa);
      d[i + 1] = Math.round((gg * k + d[i + 1] * da * (1 - k)) / oa);
      d[i + 2] = Math.round((b * k + d[i + 2] * da * (1 - k)) / oa);
      d[i + 3] = Math.round(oa * 255);
    };

    for (let oy = -1; oy <= shh; oy++) {
      const y = y0 + oy;
      if (y < 0 || y >= h) continue;
      for (let ox = -1; ox <= sw; ox++) {
        const x = x0 + ox;
        if (x < 0 || x >= w) continue;
        if (ctx.bayer4(x, y) >= level) continue;
        const l = lab(ox, oy);
        if (l === 0) {
          if (outline && (solid(ox - 1, oy) || solid(ox + 1, oy) || solid(ox, oy - 1) || solid(ox, oy + 1))) {
            const c = ctx.color("outlineColor", x, y);
            put(x, y, c.r, c.g, c.b, c.a);
          }
          continue;
        }
        if (l === 1) {
          const c = ctx.color("bubbleColor", x, y);
          put(x, y, c.r, c.g, c.b, c.a);
          continue;
        }
        if (auto) {
          if (dark && l === 2) { put(x, y, 74, 74, 94, 255); continue; }
          const o = pi + (l === 3 ? 3 : l === 2 ? 0 : 6);
          put(x, y, PAL[o], PAL[o + 1], PAL[o + 2], 255);
        } else {
          const c = ctx.color("color", x, y);
          if (l === 2) put(x, y, c.r, c.g, c.b, c.a);
          else if (l === 3) {
            // 전구 받침은 회색 그대로, 나머지 그늘은 본색을 어둡게
            if (icon === 6) put(x, y, PAL[pi + 3], PAL[pi + 4], PAL[pi + 5], 255);
            else put(x, y, Math.round(c.r * 0.68), Math.round(c.g * 0.68), Math.round(c.b * 0.68), c.a);
          } else put(x, y, Math.round(c.r + (255 - c.r) * 0.7), Math.round(c.g + (255 - c.g) * 0.7), Math.round(c.b + (255 - c.b) * 0.7), c.a);
        }
      }
    }
  },
});
