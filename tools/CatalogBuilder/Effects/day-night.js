// 낮밤 순환: 범위 동안 낮 → 노을 → 밤 → 새벽 → 낮으로 색을 보정하는 순환(또는 한 시각 고정). 밤에는 불빛이 켜진 채 디더 빛무리를 내고 빈 곳에 별이 반짝인다.
// 열쇠 시각(낮, 노을, 밤, 새벽, 다시 낮)마다 물듦·밝기·채도·밤다움. 밤의 밝기는 "밤의 어둡기" 설정으로 정한다
const KEY_TINT = [0, 0.42, 0.62, 0.38, 0];
const KEY_BRIGHT = [1, 0.84, 0, 0.9, 1];
const KEY_SAT = [1, 1.05, 0.4, 0.85, 1];
const KEY_NIGHT = [0, 0.3, 1, 0.3, 0];

effect({
  name: "낮밤 순환",
  language: "ko",
  description: "낮 → 노을 → 밤 → 새벽으로 색이 바뀌며 자연스럽게 돌아옵니다(한 시각으로 고정도 가능). 밤에는 밝은 불빛이 켜진 채 빛무리를 내고 빈 곳에 별이 반짝입니다.",
  tags: ["day-night", "time-of-day", "lighting", "color-grading", "night", "stars"],
  translations: {
    en: {
      name: "Day-night cycle",
      description: "Grades colors from day to sunset, night and dawn and back in a seamless loop (or holds one time). At night bright lights stay lit with a dithered glow and stars twinkle.",
      labels: {
        mode: "Time", "mode.cycle": "Cycle (day → sunset → night → dawn)", "mode.day": "Day", "mode.sunset": "Sunset", "mode.night": "Night", "mode.dawn": "Dawn",
        offset: "Start point (%, 0 = day, 25 = sunset, 50 = night, 75 = dawn)", darkness: "Night darkness (%)", tint: "Tint strength (%)",
        sunsetColor: "Sunset tint", nightColor: "Night tint", dawnColor: "Dawn tint", starColor: "Star color", lightColors: "Light colors",
        lights: "Lights", "lights.auto": "Auto (small bright spots)", "lights.colors": "Chosen colors", "lights.off": "Off",
        lightSize: "Largest light (px)", tolerance: "Color tolerance (%)", glow: "Glow radius (px)", glowOutside: "Glow onto empty pixels",
        stars: "Stars", starDensity: "Star density (%)", seed: "Seed",
        "group:시간": "Time", "group:불빛": "Lights", "group:별": "Stars", "group:색": "Colors",
      },
    },
    ja: {
      name: "昼夜サイクル", description: "昼→夕焼け→夜→夜明け→昼と色が変わり、継ぎ目なくループします（時刻の固定も可）。夜は明るい灯りが点いたままディザの光をまとい、空いた所に星がまたたきます。",
      labels: {
        mode: "時刻", "mode.cycle": "サイクル（昼→夕焼け→夜→夜明け）", "mode.day": "昼", "mode.sunset": "夕焼け", "mode.night": "夜", "mode.dawn": "夜明け",
        offset: "開始位置（%、0 = 昼、25 = 夕焼け、50 = 夜、75 = 夜明け）", darkness: "夜の暗さ（%）", tint: "色味の強さ（%）",
        sunsetColor: "夕焼けの色", nightColor: "夜の色", dawnColor: "夜明けの色", starColor: "星の色", lightColors: "灯りの色",
        lights: "灯り", "lights.auto": "自動（小さな明るい点）", "lights.colors": "選んだ色", "lights.off": "オフ",
        lightSize: "灯りの最大サイズ（px）", tolerance: "色の許容範囲（%）", glow: "光の半径（px）", glowOutside: "空のピクセルにも光らせる",
        stars: "星", starDensity: "星の密度（%）", seed: "シード",
        "group:시간": "時刻", "group:불빛": "灯り", "group:별": "星", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "昼夜循环", description: "颜色按白天→日落→夜晚→黎明→白天变化并无缝循环（也可固定某一时刻）。夜里明亮的灯光保持点亮并带抖动光晕，空白处星星闪烁。",
      labels: {
        mode: "时刻", "mode.cycle": "循环（白天→日落→夜晚→黎明）", "mode.day": "白天", "mode.sunset": "日落", "mode.night": "夜晚", "mode.dawn": "黎明",
        offset: "起始位置（%，0 = 白天，25 = 日落，50 = 夜晚，75 = 黎明）", darkness: "夜晚暗度（%）", tint: "色调强度（%）",
        sunsetColor: "日落色调", nightColor: "夜晚色调", dawnColor: "黎明色调", starColor: "星星颜色", lightColors: "灯光颜色",
        lights: "灯光", "lights.auto": "自动（小块亮点）", "lights.colors": "指定颜色", "lights.off": "关闭",
        lightSize: "灯光最大尺寸（px）", tolerance: "颜色容差（%）", glow: "光晕半径（px）", glowOutside: "光晕延伸到空白像素",
        stars: "星星", starDensity: "星星密度（%）", seed: "种子",
        "group:시간": "时刻", "group:불빛": "灯光", "group:별": "星星", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "晝夜循環", description: "顏色依白天→日落→夜晚→黎明→白天變化並無縫循環（也可固定某一時刻）。夜裡明亮的燈光維持點亮並帶抖色光暈，空白處星星閃爍。",
      labels: {
        mode: "時刻", "mode.cycle": "循環（白天→日落→夜晚→黎明）", "mode.day": "白天", "mode.sunset": "日落", "mode.night": "夜晚", "mode.dawn": "黎明",
        offset: "起始位置（%，0 = 白天，25 = 日落，50 = 夜晚，75 = 黎明）", darkness: "夜晚暗度（%）", tint: "色調強度（%）",
        sunsetColor: "日落色調", nightColor: "夜晚色調", dawnColor: "黎明色調", starColor: "星星顏色", lightColors: "燈光顏色",
        lights: "燈光", "lights.auto": "自動（小塊亮點）", "lights.colors": "指定顏色", "lights.off": "關閉",
        lightSize: "燈光最大尺寸（px）", tolerance: "顏色容差（%）", glow: "光暈半徑（px）", glowOutside: "光暈延伸到空白像素",
        stars: "星星", starDensity: "星星密度（%）", seed: "種子",
        "group:시간": "時刻", "group:불빛": "燈光", "group:별": "星星", "group:색": "顏色",
      },
    },
    es: {
      name: "Ciclo día-noche", description: "Cambia los colores de día a atardecer, noche y amanecer y vuelve en bucle continuo (o fija una hora). De noche las luces siguen encendidas con un halo tramado y titilan estrellas.",
      labels: {
        mode: "Hora", "mode.cycle": "Ciclo (día → atardecer → noche → amanecer)", "mode.day": "Día", "mode.sunset": "Atardecer", "mode.night": "Noche", "mode.dawn": "Amanecer",
        offset: "Punto de inicio (%, 0 = día, 25 = atardecer, 50 = noche, 75 = amanecer)", darkness: "Oscuridad nocturna (%)", tint: "Intensidad del tinte (%)",
        sunsetColor: "Tinte del atardecer", nightColor: "Tinte de la noche", dawnColor: "Tinte del amanecer", starColor: "Color de las estrellas", lightColors: "Colores de las luces",
        lights: "Luces", "lights.auto": "Automático (puntos brillantes pequeños)", "lights.colors": "Colores elegidos", "lights.off": "Apagadas",
        lightSize: "Tamaño máximo de luz (px)", tolerance: "Tolerancia de color (%)", glow: "Radio del halo (px)", glowOutside: "Halo sobre píxeles vacíos",
        stars: "Estrellas", starDensity: "Densidad de estrellas (%)", seed: "Semilla",
        "group:시간": "Hora", "group:불빛": "Luces", "group:별": "Estrellas", "group:색": "Colores",
      },
    },
    fr: {
      name: "Cycle jour-nuit", description: "Passe du jour au coucher du soleil, à la nuit et à l'aube en boucle continue (ou fige une heure). La nuit, les lumières brillent avec un halo tramé et les étoiles scintillent.",
      labels: {
        mode: "Heure", "mode.cycle": "Cycle (jour → coucher → nuit → aube)", "mode.day": "Jour", "mode.sunset": "Coucher du soleil", "mode.night": "Nuit", "mode.dawn": "Aube",
        offset: "Point de départ (%, 0 = jour, 25 = coucher, 50 = nuit, 75 = aube)", darkness: "Obscurité de la nuit (%)", tint: "Force de la teinte (%)",
        sunsetColor: "Teinte du coucher", nightColor: "Teinte de la nuit", dawnColor: "Teinte de l'aube", starColor: "Couleur des étoiles", lightColors: "Couleurs des lumières",
        lights: "Lumières", "lights.auto": "Auto (petits points lumineux)", "lights.colors": "Couleurs choisies", "lights.off": "Éteintes",
        lightSize: "Taille max. d'une lumière (px)", tolerance: "Tolérance de couleur (%)", glow: "Rayon du halo (px)", glowOutside: "Halo sur les pixels vides",
        stars: "Étoiles", starDensity: "Densité d'étoiles (%)", seed: "Graine",
        "group:시간": "Heure", "group:불빛": "Lumières", "group:별": "Étoiles", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Tag-Nacht-Zyklus", description: "Färbt das Bild von Tag über Sonnenuntergang, Nacht und Morgengrauen nahtlos zurück zum Tag (oder hält eine Tageszeit). Nachts leuchten Lichter mit gedithertem Schein und Sterne funkeln.",
      labels: {
        mode: "Tageszeit", "mode.cycle": "Zyklus (Tag → Abend → Nacht → Morgen)", "mode.day": "Tag", "mode.sunset": "Sonnenuntergang", "mode.night": "Nacht", "mode.dawn": "Morgengrauen",
        offset: "Startpunkt (%, 0 = Tag, 25 = Abend, 50 = Nacht, 75 = Morgen)", darkness: "Dunkelheit der Nacht (%)", tint: "Tönungsstärke (%)",
        sunsetColor: "Abendtönung", nightColor: "Nachttönung", dawnColor: "Morgentönung", starColor: "Sternfarbe", lightColors: "Lichtfarben",
        lights: "Lichter", "lights.auto": "Automatisch (kleine helle Punkte)", "lights.colors": "Gewählte Farben", "lights.off": "Aus",
        lightSize: "Größtes Licht (px)", tolerance: "Farbtoleranz (%)", glow: "Scheinradius (px)", glowOutside: "Schein auf leere Pixel",
        stars: "Sterne", starDensity: "Sterndichte (%)", seed: "Seed",
        "group:시간": "Tageszeit", "group:불빛": "Lichter", "group:별": "Sterne", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Ciclo dia e noite", description: "Muda as cores de dia para pôr do sol, noite e amanhecer e volta em loop contínuo (ou fixa um horário). À noite as luzes ficam acesas com brilho pontilhado e estrelas cintilam.",
      labels: {
        mode: "Horário", "mode.cycle": "Ciclo (dia → pôr do sol → noite → amanhecer)", "mode.day": "Dia", "mode.sunset": "Pôr do sol", "mode.night": "Noite", "mode.dawn": "Amanhecer",
        offset: "Ponto inicial (%, 0 = dia, 25 = pôr do sol, 50 = noite, 75 = amanhecer)", darkness: "Escuridão da noite (%)", tint: "Força do tom (%)",
        sunsetColor: "Tom do pôr do sol", nightColor: "Tom da noite", dawnColor: "Tom do amanhecer", starColor: "Cor das estrelas", lightColors: "Cores das luzes",
        lights: "Luzes", "lights.auto": "Automático (pontos claros pequenos)", "lights.colors": "Cores escolhidas", "lights.off": "Desligadas",
        lightSize: "Tamanho máximo da luz (px)", tolerance: "Tolerância de cor (%)", glow: "Raio do brilho (px)", glowOutside: "Brilho sobre pixels vazios",
        stars: "Estrelas", starDensity: "Densidade de estrelas (%)", seed: "Semente",
        "group:시간": "Horário", "group:불빛": "Luzes", "group:별": "Estrelas", "group:색": "Cores",
      },
    },
    ru: {
      name: "Смена дня и ночи", description: "Меняет цвета от дня к закату, ночи и рассвету и бесшовно возвращается (или держит одно время суток). Ночью яркие огни горят с дизерным ореолом, мерцают звёзды.",
      labels: {
        mode: "Время суток", "mode.cycle": "Цикл (день → закат → ночь → рассвет)", "mode.day": "День", "mode.sunset": "Закат", "mode.night": "Ночь", "mode.dawn": "Рассвет",
        offset: "Начало (%, 0 = день, 25 = закат, 50 = ночь, 75 = рассвет)", darkness: "Темнота ночи (%)", tint: "Сила оттенка (%)",
        sunsetColor: "Оттенок заката", nightColor: "Оттенок ночи", dawnColor: "Оттенок рассвета", starColor: "Цвет звёзд", lightColors: "Цвета огней",
        lights: "Огни", "lights.auto": "Авто (маленькие яркие точки)", "lights.colors": "Выбранные цвета", "lights.off": "Выкл.",
        lightSize: "Наибольший огонь (px)", tolerance: "Допуск цвета (%)", glow: "Радиус ореола (px)", glowOutside: "Ореол на пустые пиксели",
        stars: "Звёзды", starDensity: "Плотность звёзд (%)", seed: "Зерно",
        "group:시간": "Время суток", "group:불빛": "Огни", "group:별": "Звёзды", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Gece-gündüz döngüsü", description: "Renkleri gündüzden gün batımına, geceye ve şafağa geçirip kesintisiz döngüyle geri getirir (veya bir saati sabitler). Gece ışıklar titrek bir hale ile yanar, yıldızlar parlar.",
      labels: {
        mode: "Zaman", "mode.cycle": "Döngü (gündüz → gün batımı → gece → şafak)", "mode.day": "Gündüz", "mode.sunset": "Gün batımı", "mode.night": "Gece", "mode.dawn": "Şafak",
        offset: "Başlangıç (%, 0 = gündüz, 25 = gün batımı, 50 = gece, 75 = şafak)", darkness: "Gece karanlığı (%)", tint: "Renk tonu gücü (%)",
        sunsetColor: "Gün batımı tonu", nightColor: "Gece tonu", dawnColor: "Şafak tonu", starColor: "Yıldız rengi", lightColors: "Işık renkleri",
        lights: "Işıklar", "lights.auto": "Otomatik (küçük parlak noktalar)", "lights.colors": "Seçilen renkler", "lights.off": "Kapalı",
        lightSize: "En büyük ışık (px)", tolerance: "Renk toleransı (%)", glow: "Hale yarıçapı (px)", glowOutside: "Haleyi boş piksellere taşı",
        stars: "Yıldızlar", starDensity: "Yıldız yoğunluğu (%)", seed: "Tohum",
        "group:시간": "Zaman", "group:불빛": "Işıklar", "group:별": "Yıldızlar", "group:색": "Renkler",
      },
    },
    id: {
      name: "Siklus siang-malam", description: "Mengubah warna dari siang ke senja, malam, dan fajar lalu kembali tanpa sambungan (atau tetap di satu waktu). Malam hari lampu tetap menyala dengan pendar dither dan bintang berkelip.",
      labels: {
        mode: "Waktu", "mode.cycle": "Siklus (siang → senja → malam → fajar)", "mode.day": "Siang", "mode.sunset": "Senja", "mode.night": "Malam", "mode.dawn": "Fajar",
        offset: "Titik awal (%, 0 = siang, 25 = senja, 50 = malam, 75 = fajar)", darkness: "Gelapnya malam (%)", tint: "Kekuatan rona (%)",
        sunsetColor: "Rona senja", nightColor: "Rona malam", dawnColor: "Rona fajar", starColor: "Warna bintang", lightColors: "Warna lampu",
        lights: "Lampu", "lights.auto": "Otomatis (titik terang kecil)", "lights.colors": "Warna pilihan", "lights.off": "Mati",
        lightSize: "Lampu terbesar (px)", tolerance: "Toleransi warna (%)", glow: "Radius pendar (px)", glowOutside: "Pendar ke piksel kosong",
        stars: "Bintang", starDensity: "Kerapatan bintang (%)", seed: "Seed",
        "group:시간": "Waktu", "group:불빛": "Lampu", "group:별": "Bintang", "group:색": "Warna",
      },
    },
    vi: {
      name: "Chu kỳ ngày đêm", description: "Đổi màu từ ngày sang hoàng hôn, đêm, bình minh rồi quay lại liền mạch (hoặc giữ một thời điểm). Ban đêm đèn sáng vẫn bật kèm quầng sáng dither và sao lấp lánh.",
      labels: {
        mode: "Thời điểm", "mode.cycle": "Chu kỳ (ngày → hoàng hôn → đêm → bình minh)", "mode.day": "Ngày", "mode.sunset": "Hoàng hôn", "mode.night": "Đêm", "mode.dawn": "Bình minh",
        offset: "Điểm bắt đầu (%, 0 = ngày, 25 = hoàng hôn, 50 = đêm, 75 = bình minh)", darkness: "Độ tối ban đêm (%)", tint: "Độ mạnh sắc màu (%)",
        sunsetColor: "Sắc hoàng hôn", nightColor: "Sắc đêm", dawnColor: "Sắc bình minh", starColor: "Màu sao", lightColors: "Màu đèn",
        lights: "Đèn", "lights.auto": "Tự động (điểm sáng nhỏ)", "lights.colors": "Màu đã chọn", "lights.off": "Tắt",
        lightSize: "Đèn lớn nhất (px)", tolerance: "Dung sai màu (%)", glow: "Bán kính quầng sáng (px)", glowOutside: "Quầng sáng lan ra điểm trống",
        stars: "Sao", starDensity: "Mật độ sao (%)", seed: "Hạt giống",
        "group:시간": "Thời điểm", "group:불빛": "Đèn", "group:별": "Sao", "group:색": "Màu",
      },
    },
    th: {
      name: "วงจรกลางวันกลางคืน", description: "ไล่สีจากกลางวันเป็นพระอาทิตย์ตก กลางคืน และรุ่งเช้า แล้ววนกลับอย่างต่อเนื่อง (หรือตรึงเวลาเดียว) ตอนกลางคืนไฟสว่างยังติดพร้อมแสงเรืองแบบดิเธอร์ และมีดาวระยิบระยับ",
      labels: {
        mode: "ช่วงเวลา", "mode.cycle": "วนรอบ (กลางวัน → ตะวันตก → กลางคืน → รุ่งเช้า)", "mode.day": "กลางวัน", "mode.sunset": "พระอาทิตย์ตก", "mode.night": "กลางคืน", "mode.dawn": "รุ่งเช้า",
        offset: "จุดเริ่ม (%, 0 = กลางวัน, 25 = ตะวันตก, 50 = กลางคืน, 75 = รุ่งเช้า)", darkness: "ความมืดตอนกลางคืน (%)", tint: "ความแรงของโทนสี (%)",
        sunsetColor: "โทนสีตะวันตก", nightColor: "โทนสีกลางคืน", dawnColor: "โทนสีรุ่งเช้า", starColor: "สีดาว", lightColors: "สีของไฟ",
        lights: "ไฟ", "lights.auto": "อัตโนมัติ (จุดสว่างเล็ก ๆ)", "lights.colors": "สีที่เลือก", "lights.off": "ปิด",
        lightSize: "ขนาดไฟใหญ่สุด (px)", tolerance: "ความคลาดเคลื่อนของสี (%)", glow: "รัศมีแสงเรือง (px)", glowOutside: "ให้แสงเรืองลงพิกเซลว่าง",
        stars: "ดาว", starDensity: "ความหนาแน่นของดาว (%)", seed: "ซีด",
        "group:시간": "ช่วงเวลา", "group:불빛": "ไฟ", "group:별": "ดาว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "wizard",
  previewFrames: 16,
  settings: [
    { key: "mode", label: "시각", type: "choice", default: "cycle", group: "시간",
      choices: [
        { value: "cycle", label: "순환 (낮 → 노을 → 밤 → 새벽)" }, { value: "day", label: "낮" }, { value: "sunset", label: "노을" },
        { value: "night", label: "밤" }, { value: "dawn", label: "새벽" },
      ] },
    { key: "offset", label: "시작 위치(%, 0 = 낮, 25 = 노을, 50 = 밤, 75 = 새벽)", type: "int", min: 0, max: 99, default: 50, group: "시간", when: { mode: "cycle" } },
    { key: "darkness", label: "밤의 어둡기(%)", type: "int", min: 0, max: 90, default: 62, group: "시간" },
    { key: "tint", label: "물드는 정도(%)", type: "int", min: 0, max: 100, default: 100, group: "시간" },
    { key: "lights", label: "불빛", type: "choice", default: "auto", group: "불빛",
      choices: [{ value: "auto", label: "자동 (작고 밝은 점)" }, { value: "colors", label: "고른 색" }, { value: "off", label: "끄기" }] },
    { key: "lightSize", label: "불빛 최대 크기(px)", type: "int", min: 1, max: 32, default: 4, group: "불빛", when: { lights: "auto" } },
    { key: "tolerance", label: "색 허용 범위(%)", type: "int", min: 0, max: 50, default: 8, group: "불빛", when: { lights: "colors" } },
    { key: "glow", label: "빛무리 반지름(px)", type: "int", min: 0, max: 3, default: 2, group: "불빛", when: { lights: ["auto", "colors"] } },
    { key: "glowOutside", label: "빈 픽셀에도 빛무리", type: "bool", default: true, group: "불빛", when: { lights: ["auto", "colors"] } },
    { key: "stars", label: "별", type: "bool", default: true, group: "별" },
    { key: "starDensity", label: "별 밀도(%)", type: "int", min: 1, max: 30, default: 6, group: "별", when: { stars: true } },
    { key: "seed", label: "시드", type: "int", min: 0, max: 9999, default: 1, group: "별", when: { stars: true } },
    { key: "sunsetColor", label: "노을 색", type: "color", default: "#ff7a3c", alpha: false, group: "색" },
    { key: "nightColor", label: "밤 색", type: "color", default: "#2a3c9a", alpha: false, group: "색" },
    { key: "dawnColor", label: "새벽 색", type: "color", default: "#d878c8", alpha: false, group: "색" },
    { key: "starColor", label: "별 색", type: "color", default: "#fff4c8", alpha: false, group: "색", when: { stars: true } },
    { key: "lightColors", label: "불빛 색", type: "colorList", min: 1, max: 16, alpha: false, default: ["#ffe27a", "#fffaf0"], group: "색", when: { lights: "colors" } },
  ],
  padding(s) {
    const p = s.lights !== "off" && s.glowOutside ? s.glow : 0;
    return [p, p, p, p];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data, n = w * h;
    const src = img.data.slice();

    // 시각(0 = 낮, 0.25 = 노을, 0.5 = 밤, 0.75 = 새벽)
    const phase = s.mode === "day" ? 0 : s.mode === "sunset" ? 0.25 : s.mode === "night" ? 0.5 : s.mode === "dawn" ? 0.75
      : (ctx.progress + s.offset / 100) % 1;
    const dark = s.darkness / 100, tintK = s.tint / 100;
    const kb = (k) => (k === 2 ? 1 - dark : KEY_BRIGHT[k]);
    const q = phase * 4;
    const seg = Math.min(3, Math.floor(q));
    const f0 = q - seg;
    const f = f0 * f0 * (3 - 2 * f0);
    const mTint = (KEY_TINT[seg] + (KEY_TINT[seg + 1] - KEY_TINT[seg]) * f) * tintK;
    const bright = kb(seg) + (kb(seg + 1) - kb(seg)) * f;
    const sat = KEY_SAT[seg] + (KEY_SAT[seg + 1] - KEY_SAT[seg]) * f;
    const night = KEY_NIGHT[seg] + (KEY_NIGHT[seg + 1] - KEY_NIGHT[seg]) * f;
    // 물드는 색의 비율(노을·밤·새벽). 낮 쪽 구간은 옆 시각의 색을 그대로 쓴다
    const wS = seg === 0 ? 1 : seg === 1 ? 1 - f : 0;
    const wN = seg === 1 ? f : seg === 2 ? 1 - f : 0;
    const wD = seg === 2 ? f : seg === 3 ? 1 : 0;
    const luma = (r, g, b) => 0.299 * r + 0.587 * g + 0.114 * b;

    // ---- 불빛 찾기 ----
    const lightMode = s.lights === "auto" ? 1 : s.lights === "colors" ? 2 : 0;
    const isLight = new Uint8Array(n);
    let lightCount = 0;
    if (lightMode !== 0 && night > 0.05) {
      if (lightMode === 2) {
        const m = s.lightColors.length;
        const tol = s.tolerance / 100 * 441.7;
        for (let p = 0; p < n; p++) {
          const i = p * 4;
          if (src[i + 3] === 0) continue;
          const x = p % w, y = Math.floor(p / w);
          for (let k = 0; k < m; k++) {
            const c = ctx.colorAt("lightColors", k, x, y);
            const dr = src[i] - c.r, dg = src[i + 1] - c.g, db = src[i + 2] - c.b;
            if (dr * dr + dg * dg + db * db <= tol * tol) { isLight[p] = 1; lightCount++; break; }
          }
        }
      } else {
        const maxSize = s.lightSize;
        // (가) 아주 밝은 점: 밝은 픽셀끼리 이어진 덩어리가 작을 때만(흰 모자 같은 넓은 면은 제외)
        // (나) 또렷한 원색 점: 같은 색이 그림 전체에 조금만 있을 때만(몸·부리처럼 여러 번 쓰인 색은 제외)
        const cand = new Uint8Array(n);
        for (let p = 0; p < n; p++) {
          const i = p * 4;
          if (src[i + 3] < 128) continue;
          const r = src[i], g = src[i + 1], b = src[i + 2];
          const mx = Math.max(r, g, b), mn = Math.min(r, g, b);
          if (luma(r, g, b) >= 217) cand[p] = 1;
          else if (mx >= 230 && (mx - mn) / mx >= 0.55) cand[p] = 2;
        }
        // (가) 덩어리 크기
        const queue = new Int32Array(n);
        const seen = new Uint8Array(n);
        for (let p = 0; p < n; p++) {
          if (cand[p] !== 1 || seen[p] === 1) continue;
          let head = 0, tail = 0;
          queue[tail++] = p; seen[p] = 1;
          while (head < tail) {
            const c = queue[head++];
            const cx = c % w, cy = Math.floor(c / w);
            for (let dir = 0; dir < 4; dir++) {
              const nx = cx + (dir === 0 ? 1 : dir === 1 ? -1 : 0), ny = cy + (dir === 2 ? 1 : dir === 3 ? -1 : 0);
              if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
              const np = ny * w + nx;
              if (cand[np] !== 1 || seen[np] === 1) continue;
              seen[np] = 1; queue[tail++] = np;
            }
          }
          if (tail <= maxSize) for (let k = 0; k < tail; k++) { isLight[queue[k]] = 1; lightCount++; }
        }
        // (나) 같은 색 개수(열린 주소 해시표)
        let cap = 64;
        while (cap < n * 2) cap *= 2;
        const keys = new Int32Array(cap).fill(-1);
        const counts = new Int32Array(cap);
        for (let p = 0; p < n; p++) {
          const i = p * 4;
          if (src[i + 3] === 0) continue;
          const key = (src[i] << 16) | (src[i + 1] << 8) | src[i + 2];
          let slot = ((key ^ (key >> 11)) * 31 + (key >> 5)) & (cap - 1);
          while (keys[slot] !== -1 && keys[slot] !== key) slot = (slot + 1) & (cap - 1);
          keys[slot] = key; counts[slot]++;
        }
        for (let p = 0; p < n; p++) {
          if (cand[p] !== 2) continue;
          const i = p * 4;
          const key = (src[i] << 16) | (src[i + 1] << 8) | src[i + 2];
          let slot = ((key ^ (key >> 11)) * 31 + (key >> 5)) & (cap - 1);
          while (keys[slot] !== key) slot = (slot + 1) & (cap - 1);
          if (counts[slot] <= maxSize) { isLight[p] = 1; lightCount++; }
        }
      }
    }

    // ---- 색 보정 ----
    // 물드는 색: 그라데이션이 없으면 한 번만 구한다
    const gradT = ctx.hasGradient("sunsetColor") || ctx.hasGradient("nightColor") || ctx.hasGradient("dawnColor");
    const cs0 = ctx.color("sunsetColor", 0, 0), cn0 = ctx.color("nightColor", 0, 0), cd0 = ctx.color("dawnColor", 0, 0);
    const tr0 = cs0.r * wS + cn0.r * wN + cd0.r * wD;
    const tg0 = cs0.g * wS + cn0.g * wN + cd0.g * wD;
    const tb0 = cs0.b * wS + cn0.b * wN + cd0.b * wD;
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = (y * w + x) * 4;
        if (src[i + 3] === 0) continue;
        const r0 = src[i], g0 = src[i + 1], b0 = src[i + 2];
        const l0 = luma(r0, g0, b0);
        const r1 = Math.max(0, l0 + (r0 - l0) * sat) * bright;
        const g1 = Math.max(0, l0 + (g0 - l0) * sat) * bright;
        const b1 = Math.max(0, l0 + (b0 - l0) * sat) * bright;
        let r = r1, g = g1, b = b1;
        if (mTint > 0) {
          let tr = tr0, tg = tg0, tb = tb0;
          if (gradT) {
            const cs = ctx.color("sunsetColor", x, y), cn = ctx.color("nightColor", x, y), cd = ctx.color("dawnColor", x, y);
            tr = cs.r * wS + cn.r * wN + cd.r * wD;
            tg = cs.g * wS + cn.g * wN + cd.g * wD;
            tb = cs.b * wS + cn.b * wN + cd.b * wD;
          }
          // 물드는 색을 그 픽셀의 밝기로 맞춰(명암은 그대로) 섞는다
          const k = luma(r1, g1, b1) / Math.max(8, luma(tr, tg, tb));
          r = r1 + (tr * k - r1) * mTint;
          g = g1 + (tg * k - g1) * mTint;
          b = b1 + (tb * k - b1) * mTint;
        }
        const p = y * w + x;
        if (isLight[p] === 1) {
          // 불빛은 밤다움만큼 원래 색으로(켜진 채) 남는다
          const on = Math.min(1, night * 1.3);
          r += (r0 - r) * on; g += (g0 - g) * on; b += (b0 - b) * on;
        }
        d[i] = Math.min(255, Math.round(r)); d[i + 1] = Math.min(255, Math.round(g)); d[i + 2] = Math.min(255, Math.round(b));
      }
    }

    // ---- 빛무리: 불빛 둘레에 디더로 번지는 빛(가장 센 불빛의 색) ----
    const R = s.glow;
    const outside = s.glowOutside;
    if (lightCount > 0 && R > 0) {
      const gI = new Float64Array(n);
      const gFrom = new Int32Array(n).fill(-1);
      for (let p = 0; p < n; p++) {
        if (isLight[p] !== 1) continue;
        const px = p % w, py = Math.floor(p / w);
        for (let oy = -R; oy <= R; oy++) {
          const yy = py + oy;
          if (yy < 0 || yy >= h) continue;
          for (let ox = -R; ox <= R; ox++) {
            const xx = px + ox;
            if (xx < 0 || xx >= w) continue;
            const np = yy * w + xx;
            if (isLight[np] === 1) continue;
            const dist = Math.sqrt(ox * ox + oy * oy);
            if (dist > R + 0.25) continue;
            const v = 1 - dist / (R + 1);
            if (v > gI[np]) { gI[np] = v; gFrom[np] = p; }
          }
        }
      }
      for (let p = 0; p < n; p++) {
        if (gFrom[p] < 0) continue;
        const x = p % w, y = Math.floor(p / w);
        const i = p * 4, j = gFrom[p] * 4;
        // 그림 위 빛무리는 옅게(작은 그림이 얼룩지지 않게), 빈 곳은 그대로
        const v = gI[p] * night * (src[i + 3] === 0 ? 1 : 0.6);
        if (v * 16 <= ctx.bayer4(x, y) + 0.5) continue;
        if (src[i + 3] === 0) {
          if (!outside) continue;
          d[i] = src[j]; d[i + 1] = src[j + 1]; d[i + 2] = src[j + 2]; d[i + 3] = 150;
        } else {
          d[i] = Math.round(d[i] + (src[j] - d[i]) * 0.42);
          d[i + 1] = Math.round(d[i + 1] + (src[j + 1] - d[i + 1]) * 0.42);
          d[i + 2] = Math.round(d[i + 2] + (src[j + 2] - d[i + 2]) * 0.42);
        }
      }
    }

    // ---- 별: 밤에 빈 픽셀에서 반짝인다(원본 기준 자리라 여백이 바뀌어도 그대로) ----
    if (s.stars && night > 0.3) {
      const dens = s.starDensity / 100;
      const sx = ctx.source.x, sy = ctx.source.y;
      const vis = (night - 0.3) / 0.7;
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const i = (y * w + x) * 4;
          if (d[i + 3] !== 0) continue;
          const hx = x - sx, hy = y - sy;
          if (ctx.hash(hx, hy, s.seed, 11) >= dens) continue;
          const cycles = 1 + Math.floor(ctx.hash(hx, hy, s.seed, 12) * 3);
          const ph = ctx.hash(hx, hy, s.seed, 13);
          const tw = 0.5 + 0.5 * Math.cos((ctx.progress * cycles + ph) * Math.PI * 2);
          const a = vis * (0.25 + 0.75 * tw);
          if (a < 0.2) continue;
          const c = ctx.color("starColor", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = Math.round(255 * Math.min(1, a));
        }
      }
    }
  },
});
