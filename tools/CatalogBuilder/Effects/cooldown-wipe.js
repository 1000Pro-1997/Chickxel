// 쿨다운 시계: 중심점을 축으로 시계 바늘처럼 도는 원형 와이프. 스킬 쿨다운 덮개가 걷힌 뒤 '준비' 번쩍임, 또는 그림 지우기/드러내기.
effect({
  name: "쿨다운 시계",
  language: "ko",
  description: "중심을 축으로 시계 바늘처럼 도는 원형 와이프입니다. 스킬 쿨다운 덮개가 걷힌 뒤 '준비' 번쩍임을 주거나, 그림을 지우거나 드러냅니다.",
  tags: ["cooldown", "wipe", "radial", "clock", "transition", "ui"],
  translations: {
    en: {
      name: "Cooldown clock",
      description: "A radial clock wipe around a center: a skill-style cooldown overlay sweeps away and ends with a 'ready' flash, or the sweep erases or reveals the image.",
      labels: {
        mode: "Mode", "mode.cooldown": "Cooldown", "mode.hide": "Erase", "mode.reveal": "Reveal",
        direction: "Direction", "direction.cw": "Clockwise", "direction.ccw": "Counterclockwise",
        startAngle: "Start angle", center: "Center",
        opacity: "Overlay opacity", desaturate: "Desaturate covered part",
        ditherEdge: "Dithered edge", edgeLine: "Edge line", flash: "Ready flash",
        overlayColor: "Overlay", edgeColor: "Edge line", flashColor: "Flash",
        "group:동작": "Wipe", "group:덮개": "Overlay", "group:모양": "Look", "group:색": "Colors",
      },
    },
    ja: {
      name: "クールダウン時計",
      description: "中心を軸に時計の針のように回る円形ワイプ。スキルのクールダウン表示が消えて「準備完了」の光が出たり、画像を消したり表示したりします。",
      labels: {
        mode: "モード", "mode.cooldown": "クールダウン", "mode.hide": "消す", "mode.reveal": "表示する",
        direction: "向き", "direction.cw": "時計回り", "direction.ccw": "反時計回り",
        startAngle: "開始角度", center: "中心",
        opacity: "カバーの不透明度", desaturate: "覆われた部分をモノクロに",
        ditherEdge: "ディザの縁", edgeLine: "縁の線", flash: "準備完了の光",
        overlayColor: "カバー", edgeColor: "縁の線", flashColor: "光",
        "group:동작": "ワイプ", "group:덮개": "カバー", "group:모양": "見た目", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "冷却时钟",
      description: "绕中心像时钟指针一样旋转的径向擦除。技能冷却遮罩转走后闪出“就绪”光，或用扫动擦除、显现图像。",
      labels: {
        mode: "模式", "mode.cooldown": "冷却", "mode.hide": "擦除", "mode.reveal": "显现",
        direction: "方向", "direction.cw": "顺时针", "direction.ccw": "逆时针",
        startAngle: "起始角度", center: "中心",
        opacity: "遮罩不透明度", desaturate: "遮住部分去色",
        ditherEdge: "抖动边缘", edgeLine: "边缘线", flash: "就绪闪光",
        overlayColor: "遮罩", edgeColor: "边缘线", flashColor: "闪光",
        "group:동작": "擦除", "group:덮개": "遮罩", "group:모양": "外观", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "冷卻時鐘",
      description: "繞中心像時鐘指針一樣旋轉的放射狀擦除。技能冷卻遮罩轉走後閃出「就緒」光，或用掃動擦除、顯現圖像。",
      labels: {
        mode: "模式", "mode.cooldown": "冷卻", "mode.hide": "擦除", "mode.reveal": "顯現",
        direction: "方向", "direction.cw": "順時針", "direction.ccw": "逆時針",
        startAngle: "起始角度", center: "中心",
        opacity: "遮罩不透明度", desaturate: "遮住部分去色",
        ditherEdge: "抖動邊緣", edgeLine: "邊緣線", flash: "就緒閃光",
        overlayColor: "遮罩", edgeColor: "邊緣線", flashColor: "閃光",
        "group:동작": "擦除", "group:덮개": "遮罩", "group:모양": "外觀", "group:색": "顏色",
      },
    },
    es: {
      name: "Reloj de recarga",
      description: "Barrido radial como la aguja de un reloj: la capa de recarga de una habilidad se retira y termina con un destello de 'listo', o el barrido borra o revela la imagen.",
      labels: {
        mode: "Modo", "mode.cooldown": "Recarga", "mode.hide": "Borrar", "mode.reveal": "Revelar",
        direction: "Dirección", "direction.cw": "Horario", "direction.ccw": "Antihorario",
        startAngle: "Ángulo inicial", center: "Centro",
        opacity: "Opacidad de la capa", desaturate: "Desaturar la parte cubierta",
        ditherEdge: "Borde con tramado", edgeLine: "Línea del borde", flash: "Destello de listo",
        overlayColor: "Capa", edgeColor: "Línea del borde", flashColor: "Destello",
        "group:동작": "Barrido", "group:덮개": "Capa", "group:모양": "Aspecto", "group:색": "Colores",
      },
    },
    fr: {
      name: "Horloge de recharge",
      description: "Balayage radial comme une aiguille d'horloge : le voile de recharge d'une compétence se retire et finit par un éclat « prêt », ou le balayage efface ou révèle l'image.",
      labels: {
        mode: "Mode", "mode.cooldown": "Recharge", "mode.hide": "Effacer", "mode.reveal": "Révéler",
        direction: "Sens", "direction.cw": "Horaire", "direction.ccw": "Antihoraire",
        startAngle: "Angle de départ", center: "Centre",
        opacity: "Opacité du voile", desaturate: "Désaturer la partie couverte",
        ditherEdge: "Bord tramé", edgeLine: "Ligne du bord", flash: "Éclat « prêt »",
        overlayColor: "Voile", edgeColor: "Ligne du bord", flashColor: "Éclat",
        "group:동작": "Balayage", "group:덮개": "Voile", "group:모양": "Apparence", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Abklingzeit-Uhr",
      description: "Radialer Uhrzeiger-Wischeffekt um einen Mittelpunkt: Eine Abklingzeit-Abdeckung wie bei Skills dreht sich weg und endet mit einem „Bereit“-Blitz, oder das Bild wird gelöscht oder aufgedeckt.",
      labels: {
        mode: "Modus", "mode.cooldown": "Abklingzeit", "mode.hide": "Löschen", "mode.reveal": "Aufdecken",
        direction: "Richtung", "direction.cw": "Im Uhrzeigersinn", "direction.ccw": "Gegen den Uhrzeigersinn",
        startAngle: "Startwinkel", center: "Mittelpunkt",
        opacity: "Deckkraft der Abdeckung", desaturate: "Abgedeckten Teil entsättigen",
        ditherEdge: "Gerasterte Kante", edgeLine: "Kantenlinie", flash: "Bereit-Blitz",
        overlayColor: "Abdeckung", edgeColor: "Kantenlinie", flashColor: "Blitz",
        "group:동작": "Wischen", "group:덮개": "Abdeckung", "group:모양": "Aussehen", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Relógio de recarga",
      description: "Varredura radial como o ponteiro de um relógio: a camada de recarga de uma habilidade gira e some com um brilho de 'pronto', ou a varredura apaga ou revela a imagem.",
      labels: {
        mode: "Modo", "mode.cooldown": "Recarga", "mode.hide": "Apagar", "mode.reveal": "Revelar",
        direction: "Direção", "direction.cw": "Horário", "direction.ccw": "Anti-horário",
        startAngle: "Ângulo inicial", center: "Centro",
        opacity: "Opacidade da camada", desaturate: "Dessaturar a parte coberta",
        ditherEdge: "Borda pontilhada", edgeLine: "Linha da borda", flash: "Brilho de pronto",
        overlayColor: "Camada", edgeColor: "Linha da borda", flashColor: "Brilho",
        "group:동작": "Varredura", "group:덮개": "Camada", "group:모양": "Aparência", "group:색": "Cores",
      },
    },
    ru: {
      name: "Часы перезарядки",
      description: "Радиальная шторка, идущая как стрелка часов: затемнение перезарядки умения уходит и завершается вспышкой «готово», либо стрелка стирает или открывает изображение.",
      labels: {
        mode: "Режим", "mode.cooldown": "Перезарядка", "mode.hide": "Стереть", "mode.reveal": "Открыть",
        direction: "Направление", "direction.cw": "По часовой", "direction.ccw": "Против часовой",
        startAngle: "Начальный угол", center: "Центр",
        opacity: "Непрозрачность затемнения", desaturate: "Обесцветить закрытую часть",
        ditherEdge: "Край с дизерингом", edgeLine: "Линия края", flash: "Вспышка готовности",
        overlayColor: "Затемнение", edgeColor: "Линия края", flashColor: "Вспышка",
        "group:동작": "Шторка", "group:덮개": "Затемнение", "group:모양": "Вид", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Bekleme saati",
      description: "Merkez etrafında saat ibresi gibi dönen dairesel silme: yetenek bekleme örtüsü dönerek kalkar ve 'hazır' parlamasıyla biter ya da süpürme resmi siler veya gösterir.",
      labels: {
        mode: "Mod", "mode.cooldown": "Bekleme süresi", "mode.hide": "Sil", "mode.reveal": "Göster",
        direction: "Yön", "direction.cw": "Saat yönü", "direction.ccw": "Saat yönünün tersi",
        startAngle: "Başlangıç açısı", center: "Merkez",
        opacity: "Örtü opaklığı", desaturate: "Örtülü kısmı soldur",
        ditherEdge: "Titreşimli kenar", edgeLine: "Kenar çizgisi", flash: "Hazır parlaması",
        overlayColor: "Örtü", edgeColor: "Kenar çizgisi", flashColor: "Parlama",
        "group:동작": "Silme", "group:덮개": "Örtü", "group:모양": "Görünüm", "group:색": "Renkler",
      },
    },
    id: {
      name: "Jam cooldown",
      description: "Sapuan radial seperti jarum jam di sekitar titik pusat: lapisan cooldown skill berputar hilang lalu berkilat 'siap', atau sapuan menghapus atau memunculkan gambar.",
      labels: {
        mode: "Mode", "mode.cooldown": "Cooldown", "mode.hide": "Hapus", "mode.reveal": "Munculkan",
        direction: "Arah", "direction.cw": "Searah jarum jam", "direction.ccw": "Berlawanan jarum jam",
        startAngle: "Sudut awal", center: "Pusat",
        opacity: "Opasitas lapisan", desaturate: "Pudarkan warna bagian tertutup",
        ditherEdge: "Tepi dither", edgeLine: "Garis tepi", flash: "Kilat siap",
        overlayColor: "Lapisan", edgeColor: "Garis tepi", flashColor: "Kilat",
        "group:동작": "Sapuan", "group:덮개": "Lapisan", "group:모양": "Tampilan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Đồng hồ hồi chiêu",
      description: "Hiệu ứng quét tròn như kim đồng hồ quanh một tâm: lớp phủ hồi chiêu kỹ năng quay đi rồi lóe sáng 'sẵn sàng', hoặc đường quét xóa hay hiện dần hình.",
      labels: {
        mode: "Chế độ", "mode.cooldown": "Hồi chiêu", "mode.hide": "Xóa", "mode.reveal": "Hiện ra",
        direction: "Hướng", "direction.cw": "Theo chiều kim đồng hồ", "direction.ccw": "Ngược chiều kim đồng hồ",
        startAngle: "Góc bắt đầu", center: "Tâm",
        opacity: "Độ đục lớp phủ", desaturate: "Khử màu phần bị phủ",
        ditherEdge: "Mép dither", edgeLine: "Đường mép", flash: "Lóe sáng sẵn sàng",
        overlayColor: "Lớp phủ", edgeColor: "Đường mép", flashColor: "Lóe sáng",
        "group:동작": "Quét", "group:덮개": "Lớp phủ", "group:모양": "Kiểu dáng", "group:색": "Màu",
      },
    },
    th: {
      name: "นาฬิกาคูลดาวน์",
      description: "การกวาดแบบวงกลมหมุนรอบจุดศูนย์กลางเหมือนเข็มนาฬิกา ม่านคูลดาวน์สกิลหมุนหายไปแล้วมีแสงวาบ 'พร้อม' หรือใช้ลบหรือเผยภาพ",
      labels: {
        mode: "โหมด", "mode.cooldown": "คูลดาวน์", "mode.hide": "ลบ", "mode.reveal": "เผยภาพ",
        direction: "ทิศทาง", "direction.cw": "ตามเข็มนาฬิกา", "direction.ccw": "ทวนเข็มนาฬิกา",
        startAngle: "มุมเริ่มต้น", center: "จุดศูนย์กลาง",
        opacity: "ความทึบของม่าน", desaturate: "ลดสีส่วนที่ถูกบัง",
        ditherEdge: "ขอบแบบดิทเทอร์", edgeLine: "เส้นขอบ", flash: "แสงวาบพร้อม",
        overlayColor: "ม่าน", edgeColor: "เส้นขอบ", flashColor: "แสงวาบ",
        "group:동작": "การกวาด", "group:덮개": "ม่าน", "group:모양": "รูปลักษณ์", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Once",
  previewChick: "gamer",
  previewFrames: 12,
  settings: [
    { key: "mode", label: "방식", type: "choice", default: "cooldown", group: "동작",
      choices: [{ value: "cooldown", label: "쿨다운" }, { value: "hide", label: "지우기" }, { value: "reveal", label: "드러내기" }] },
    { key: "direction", label: "방향", type: "choice", default: "cw", group: "동작",
      choices: [{ value: "cw", label: "시계 방향" }, { value: "ccw", label: "반시계 방향" }] },
    { key: "startAngle", label: "시작 각도", type: "int", min: 0, max: 359, default: 90, widget: "angle", group: "동작" },
    { key: "center", label: "중심", type: "position", min: -64, max: 256, default: { anchor: "content", x: 0, y: 0 }, group: "동작" },
    { key: "opacity", label: "덮개 불투명도", type: "number", min: 0, max: 1, step: 0.05, default: 0.55, group: "덮개", when: { mode: "cooldown" } },
    { key: "desaturate", label: "덮인 부분 흑백", type: "bool", default: true, group: "덮개", when: { mode: "cooldown" } },
    { key: "ditherEdge", label: "픽셀 디더 가장자리", type: "bool", default: false, group: "모양" },
    { key: "edgeLine", label: "가장자리 선", type: "bool", default: true, group: "모양" },
    { key: "flash", label: "준비 번쩍임", type: "bool", default: true, group: "모양", when: { mode: "cooldown" } },
    { key: "overlayColor", label: "덮개", type: "color", default: "#141a2e", group: "색", when: { mode: "cooldown" } },
    { key: "edgeColor", label: "가장자리 선", type: "color", default: "#ffffff", group: "색", when: { edgeLine: true } },
    { key: "flashColor", label: "번쩍임", type: "color", default: "#ffffff", group: "색", when: { mode: "cooldown", flash: true } },
  ],
  padding(s) {
    const p = s.mode === "cooldown" && s.flash ? 3 : 0;
    return [p, p, p, p];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const n = w * h;
    const mode = s.mode === "hide" ? 1 : s.mode === "reveal" ? 2 : 0;
    const pos = ctx.position("center");
    const cx = pos.x, cy = pos.y;
    const flashOn = mode === 0 && s.flash;
    const sweepEnd = flashOn ? 0.7 : 1;
    const pr = ctx.progress;
    const sweep = Math.min(1, pr / sweepEnd);
    const q = flashOn && pr > sweepEnd ? Math.min(1, (pr - sweepEnd) / (1 - sweepEnd)) : 0;
    const dir = s.direction === "ccw" ? -1 : 1;
    const TAU = Math.PI * 2;
    const a0 = s.startAngle * Math.PI / 180;
    const band = s.ditherEdge ? 0.14 : 0;
    // 지금 바늘 방향(화면 좌표, y 아래로)
    const a = a0 - dir * sweep * TAU;
    const ux = Math.cos(a), uy = -Math.sin(a);
    const lineHalf = 0.5 * Math.max(Math.abs(ux), Math.abs(uy));
    const drawLine = s.edgeLine && sweep > 0 && sweep < 1;
    const opacity = s.opacity;
    const desat = s.desaturate;

    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const i = (y * w + x) * 4;
        if (d[i + 3] === 0) continue;
        const dx = x + 0.5 - cx, dy = y + 0.5 - cy;
        let f = dir * (a0 - Math.atan2(-dy, dx)) / TAU;
        f -= Math.floor(f);
        const th = band > 0 ? f * (1 - band) + band * (ctx.bayer4(x, y) + 0.5) / 16 : f;
        const covered = th >= sweep;
        if (mode === 1) {
          if (!covered) { d[i + 3] = 0; continue; }
        } else if (mode === 2) {
          if (covered) { d[i + 3] = 0; continue; }
        } else if (covered) {
          let r = d[i], g = d[i + 1], b = d[i + 2];
          if (desat) {
            const l = 0.3 * r + 0.59 * g + 0.11 * b;
            r = l; g = l; b = l;
          }
          const c = ctx.color("overlayColor", x, y);
          const k = opacity * c.a / 255;
          d[i] = Math.round(c.r * k + r * (1 - k));
          d[i + 1] = Math.round(c.g * k + g * (1 - k));
          d[i + 2] = Math.round(c.b * k + b * (1 - k));
        }
        if (drawLine) {
          const along = dx * ux + dy * uy;
          const cross = dx * uy - dy * ux;
          // 선은 바늘 옆 보이는 쪽(쿨다운은 덮인 쪽)에 한 칸
          if ((mode === 2 ? !covered : covered) && along > 0 && Math.abs(cross) < 2 * lineHalf) {
            const c = ctx.color("edgeColor", x, y);
            const k = c.a / 255;
            d[i] = Math.round(c.r * k + d[i] * (1 - k));
            d[i + 1] = Math.round(c.g * k + d[i + 1] * (1 - k));
            d[i + 2] = Math.round(c.b * k + d[i + 2] * (1 - k));
            d[i + 3] = Math.round(255 * k + d[i + 3] * (1 - k));
          }
        }
      }
    }

    if (q > 0 && q < 1) {
      // 준비 번쩍임: 그림이 밝게 번쩍이고 실루엣을 따라 고리가 1→3칸 밖으로 퍼지며 사라진다
      const k = 1 - q;
      const ring = 1 + Math.floor(q * 3);
      const dist = new Int32Array(n);
      for (let j = 0; j < n; j++) dist[j] = d[j * 4 + 3] > 0 ? 0 : 99;
      for (let r = 1; r <= ring; r++) {
        for (let y = 0; y < h; y++) {
          for (let x = 0; x < w; x++) {
            const j = y * w + x;
            if (dist[j] !== 99) continue;
            let near = false;
            for (let oy = -1; oy <= 1 && !near; oy++) {
              const yy = y + oy;
              if (yy < 0 || yy >= h) continue;
              for (let ox = -1; ox <= 1; ox++) {
                const xx = x + ox;
                if (xx < 0 || xx >= w) continue;
                // 홀수 고리는 4방향, 짝수 고리는 8방향으로 넓혀 팔각형처럼 둥글게
                if ((r & 1) === 1 && ox !== 0 && oy !== 0) continue;
                if (dist[yy * w + xx] === r - 1) { near = true; break; }
              }
            }
            if (near) dist[j] = r + 1000;
          }
        }
        for (let j = 0; j < n; j++) if (dist[j] >= 1000) dist[j] -= 1000;
      }
      const glow = 0.8 * k * k;
      const ringCut = 16 * Math.min(1, k * 1.4);
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const j = y * w + x;
          const i = j * 4;
          const dj = dist[j];
          if (dj === 0) {
            const c = ctx.color("flashColor", x, y);
            const g = glow * c.a / 255;
            d[i] = Math.round(c.r * g + d[i] * (1 - g));
            d[i + 1] = Math.round(c.g * g + d[i + 1] * (1 - g));
            d[i + 2] = Math.round(c.b * g + d[i + 2] * (1 - g));
          } else if (dj === ring && ctx.bayer4(x, y) < ringCut) {
            const c = ctx.color("flashColor", x, y);
            d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
          }
        }
      }
    }
  },
});
