// 점선 테두리(개미 행렬): 그림 둘레에 두 색 점선이 흐르며 도는 선택 표시. 바깥 테두리 또는 가장자리 픽셀에 그린다.
effect({
  name: "점선 테두리",
  language: "ko",
  description: "그림 둘레에 두 색 점선이 흘러가며 도는 선택 표시(개미 행렬)를 그립니다. 유닛 선택·목표 지정·강조에 씁니다.",
  tags: ["selection", "outline", "dashed", "marching-ants", "highlight"],
  translations: {
    en: {
      name: "Marching ants",
      description: "Draws a two-color dashed outline that flows around the image like a selection marquee. For selected units, targets and highlights.",
      labels: {
        side: "Position", "side.outside": "Outside", "side.inside": "Inside edge",
        pattern: "Pattern", "pattern.diagonal": "Diagonal", "pattern.around": "Around the shape",
        thickness: "Thickness", dash: "Dash length", speed: "Speed (dash cycles per range)", reverse: "Reverse direction",
        colorA: "Color 1", colorB: "Color 2",
        "group:모양": "Shape", "group:움직임": "Motion", "group:색": "Colors",
      },
    },
    ja: {
      name: "点線の枠", description: "画像の周りに2色の点線が流れながら回る選択表示（アリの行進）を描きます。ユニット選択・ターゲット・強調に。",
      labels: {
        side: "位置", "side.outside": "外側", "side.inside": "内側の縁",
        pattern: "模様", "pattern.diagonal": "斜め", "pattern.around": "形に沿って",
        thickness: "太さ", dash: "点線の長さ", speed: "速さ（範囲内の周期数）", reverse: "逆方向",
        colorA: "色 1", colorB: "色 2", "group:모양": "形", "group:움직임": "動き", "group:색": "色",
      },
    },
    "zh-Hans": {
      name: "虚线边框", description: "在图像周围绘制双色虚线，像选区蚂蚁线一样流动环绕。用于选中单位、目标和强调。",
      labels: {
        side: "位置", "side.outside": "外侧", "side.inside": "内侧边缘",
        pattern: "图案", "pattern.diagonal": "斜线", "pattern.around": "沿形状",
        thickness: "粗细", dash: "虚线长度", speed: "速度（范围内循环次数）", reverse: "反方向",
        colorA: "颜色 1", colorB: "颜色 2", "group:모양": "形状", "group:움직임": "运动", "group:색": "颜色",
      },
    },
    "zh-Hant": {
      name: "虛線邊框", description: "在圖像周圍繪製雙色虛線，像選取範圍螞蟻線一樣流動環繞。用於選取單位、目標和強調。",
      labels: {
        side: "位置", "side.outside": "外側", "side.inside": "內側邊緣",
        pattern: "圖案", "pattern.diagonal": "斜線", "pattern.around": "沿形狀",
        thickness: "粗細", dash: "虛線長度", speed: "速度（範圍內循環次數）", reverse: "反方向",
        colorA: "顏色 1", colorB: "顏色 2", "group:모양": "形狀", "group:움직임": "動態", "group:색": "顏色",
      },
    },
    es: {
      name: "Hormigas en marcha", description: "Dibuja un contorno discontinuo de dos colores que fluye alrededor de la imagen como una selección. Para unidades seleccionadas, objetivos y resaltados.",
      labels: {
        side: "Posición", "side.outside": "Fuera", "side.inside": "Borde interior",
        pattern: "Patrón", "pattern.diagonal": "Diagonal", "pattern.around": "Alrededor de la forma",
        thickness: "Grosor", dash: "Longitud del trazo", speed: "Velocidad (ciclos por rango)", reverse: "Dirección inversa",
        colorA: "Color 1", colorB: "Color 2", "group:모양": "Forma", "group:움직임": "Movimiento", "group:색": "Colores",
      },
    },
    fr: {
      name: "Pointillés animés", description: "Dessine un contour pointillé bicolore qui tourne autour de l'image comme une sélection. Pour les unités sélectionnées, cibles et mises en avant.",
      labels: {
        side: "Position", "side.outside": "Extérieur", "side.inside": "Bord intérieur",
        pattern: "Motif", "pattern.diagonal": "Diagonal", "pattern.around": "Autour de la forme",
        thickness: "Épaisseur", dash: "Longueur des tirets", speed: "Vitesse (cycles par plage)", reverse: "Sens inverse",
        colorA: "Couleur 1", colorB: "Couleur 2", "group:모양": "Forme", "group:움직임": "Mouvement", "group:색": "Couleurs",
      },
    },
    de: {
      name: "Laufende Ameisen", description: "Zeichnet eine zweifarbige gestrichelte Kontur, die wie eine Auswahl um das Bild läuft. Für ausgewählte Einheiten, Ziele und Hervorhebungen.",
      labels: {
        side: "Position", "side.outside": "Außen", "side.inside": "Innenkante",
        pattern: "Muster", "pattern.diagonal": "Diagonal", "pattern.around": "Um die Form",
        thickness: "Dicke", dash: "Strichlänge", speed: "Tempo (Zyklen pro Bereich)", reverse: "Umgekehrte Richtung",
        colorA: "Farbe 1", colorB: "Farbe 2", "group:모양": "Form", "group:움직임": "Bewegung", "group:색": "Farben",
      },
    },
    "pt-BR": {
      name: "Formigas marchando", description: "Desenha um contorno tracejado de duas cores que gira em volta da imagem como uma seleção. Para unidades selecionadas, alvos e destaques.",
      labels: {
        side: "Posição", "side.outside": "Fora", "side.inside": "Borda interna",
        pattern: "Padrão", "pattern.diagonal": "Diagonal", "pattern.around": "Em volta da forma",
        thickness: "Espessura", dash: "Comprimento do traço", speed: "Velocidade (ciclos por intervalo)", reverse: "Direção inversa",
        colorA: "Cor 1", colorB: "Cor 2", "group:모양": "Forma", "group:움직임": "Movimento", "group:색": "Cores",
      },
    },
    ru: {
      name: "Бегущий пунктир", description: "Рисует двухцветный пунктирный контур, который бежит вокруг изображения, как выделение. Для выбранных юнитов, целей и подсветки.",
      labels: {
        side: "Положение", "side.outside": "Снаружи", "side.inside": "Внутренний край",
        pattern: "Узор", "pattern.diagonal": "Диагональ", "pattern.around": "Вокруг формы",
        thickness: "Толщина", dash: "Длина штриха", speed: "Скорость (циклов за диапазон)", reverse: "Обратное направление",
        colorA: "Цвет 1", colorB: "Цвет 2", "group:모양": "Форма", "group:움직임": "Движение", "group:색": "Цвета",
      },
    },
    tr: {
      name: "Yürüyen karıncalar", description: "Resmin çevresinde seçim çerçevesi gibi akan iki renkli kesikli bir kontur çizer. Seçili birimler, hedefler ve vurgular için.",
      labels: {
        side: "Konum", "side.outside": "Dışarıda", "side.inside": "İç kenar",
        pattern: "Desen", "pattern.diagonal": "Çapraz", "pattern.around": "Şeklin çevresinde",
        thickness: "Kalınlık", dash: "Çizgi uzunluğu", speed: "Hız (aralıktaki döngü)", reverse: "Ters yön",
        colorA: "Renk 1", colorB: "Renk 2", "group:모양": "Şekil", "group:움직임": "Hareket", "group:색": "Renkler",
      },
    },
    id: {
      name: "Semut berbaris", description: "Menggambar garis putus-putus dua warna yang mengalir mengelilingi gambar seperti seleksi. Untuk unit terpilih, target, dan sorotan.",
      labels: {
        side: "Posisi", "side.outside": "Luar", "side.inside": "Tepi dalam",
        pattern: "Pola", "pattern.diagonal": "Diagonal", "pattern.around": "Mengikuti bentuk",
        thickness: "Ketebalan", dash: "Panjang garis", speed: "Kecepatan (siklus per rentang)", reverse: "Arah terbalik",
        colorA: "Warna 1", colorB: "Warna 2", "group:모양": "Bentuk", "group:움직임": "Gerakan", "group:색": "Warna",
      },
    },
    vi: {
      name: "Viền nét đứt chạy", description: "Vẽ viền nét đứt hai màu chạy quanh hình như vùng chọn. Dùng cho đơn vị được chọn, mục tiêu và làm nổi bật.",
      labels: {
        side: "Vị trí", "side.outside": "Bên ngoài", "side.inside": "Mép trong",
        pattern: "Họa tiết", "pattern.diagonal": "Chéo", "pattern.around": "Quanh hình",
        thickness: "Độ dày", dash: "Độ dài nét", speed: "Tốc độ (số chu kỳ trong khoảng)", reverse: "Đảo chiều",
        colorA: "Màu 1", colorB: "Màu 2", "group:모양": "Hình dạng", "group:움직임": "Chuyển động", "group:색": "Màu",
      },
    },
    th: {
      name: "เส้นประวิ่ง", description: "วาดเส้นขอบประสองสีที่ไหลวนรอบภาพเหมือนกรอบเลือก ใช้กับยูนิตที่เลือก เป้าหมาย และการเน้น",
      labels: {
        side: "ตำแหน่ง", "side.outside": "ด้านนอก", "side.inside": "ขอบด้านใน",
        pattern: "ลวดลาย", "pattern.diagonal": "แนวทแยง", "pattern.around": "รอบรูปทรง",
        thickness: "ความหนา", dash: "ความยาวเส้นประ", speed: "ความเร็ว (รอบต่อช่วง)", reverse: "กลับทิศทาง",
        colorA: "สี 1", colorB: "สี 2", "group:모양": "รูปทรง", "group:움직임": "การเคลื่อนไหว", "group:색": "สี",
      },
    },
  },
  animated: true,
  repeat: "Loop",
  previewChick: "cursor",
  previewFrames: 8,
  settings: [
    { key: "side", label: "위치", type: "choice", default: "outside", group: "모양",
      choices: [{ value: "outside", label: "바깥" }, { value: "inside", label: "안쪽 가장자리" }] },
    { key: "pattern", label: "무늬", type: "choice", default: "diagonal", group: "모양",
      choices: [{ value: "diagonal", label: "사선" }, { value: "around", label: "모양 따라 돌기" }] },
    { key: "thickness", label: "두께", type: "int", min: 1, max: 4, default: 1, group: "모양" },
    { key: "dash", label: "점선 길이", type: "int", min: 1, max: 8, default: 2, group: "모양" },
    { key: "speed", label: "빠르기(범위 동안 무늬가 지나가는 번 수)", type: "int", min: 1, max: 8, default: 1, group: "움직임" },
    { key: "reverse", label: "반대 방향", type: "bool", default: false, group: "움직임" },
    { key: "colorA", label: "색 1", type: "color", default: "#101018", group: "색" },
    { key: "colorB", label: "색 2", type: "color", default: "#ffffff", group: "색" },
  ],
  padding(s) {
    const p = s.side === "outside" ? s.thickness : 0;
    return [p, p, p, p];
  },
  render(img, ctx, s) {
    const w = img.width, h = img.height, d = img.data;
    const n = w * h;
    // 거리 칸: 0 = 그림 픽셀(바깥 모드) 또는 투명(안쪽 모드), k = 그 둘레 k번째 고리(8방향)
    const inside = s.side === "inside";
    const dist = new Int32Array(n);
    let any = false;
    for (let i = 0; i < n; i++) {
      const solid = d[i * 4 + 3] > 0;
      if (solid) any = true;
      dist[i] = (inside ? !solid : solid) ? 0 : 99;
    }
    if (!any) return;
    const t = s.thickness;
    for (let ring = 1; ring <= t; ring++) {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const i = y * w + x;
          if (dist[i] !== 99) continue;
          let near = false;
          for (let oy = -1; oy <= 1 && !near; oy++) {
            const yy = y + oy;
            if (yy < 0 || yy >= h) continue;
            for (let ox = -1; ox <= 1; ox++) {
              const xx = x + ox;
              if (xx < 0 || xx >= w) continue;
              if (dist[yy * w + xx] === ring - 1) { near = true; break; }
            }
          }
          // 안쪽 모드: 그림 가장자리에서 캔버스 끝도 바깥으로 본다
          if (!near && inside && ring === 1 && (x === 0 || y === 0 || x === w - 1 || y === h - 1)) near = true;
          if (near) dist[i] = ring + 1000;
        }
      }
      for (let i = 0; i < n; i++) if (dist[i] >= 1000) dist[i] -= 1000;
    }

    const period = s.dash * 2;
    const shift = ctx.progress * period * s.speed * (s.reverse ? -1 : 1);
    const around = s.pattern === "around";
    const cx = ctx.center.x, cy = ctx.center.y;
    // 모양 따라 돌기: 가운데에서 본 각도를 둘레 길이로 바꾼 값(둘레 길이는 그림 크기로 어림해 점선 길이가 고르게)
    const radius = Math.max(2, (ctx.source.w + ctx.source.h) / 4 + t);
    const perimeter = Math.max(period, Math.round(2 * Math.PI * radius / period) * period);
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        const k = dist[y * w + x];
        if (k < 1 || k > t) continue;
        let along = x + y;
        if (around) along = (Math.atan2(y + 0.5 - cy, x + 0.5 - cx) / (2 * Math.PI) + 0.5) * perimeter;
        const i = (y * w + x) * 4;
        if (((Math.floor((along - shift) / s.dash) % 2) + 2) % 2 === 0) {
          const c = ctx.color("colorA", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        } else {
          const c = ctx.color("colorB", x, y);
          d[i] = c.r; d[i + 1] = c.g; d[i + 2] = c.b; d[i + 3] = c.a;
        }
      }
    }
  },
});
