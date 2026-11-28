// 칙셀 마을(후원자 마을, village.html — 위 막대의 노란 "칙셀 마을" 메뉴 항목으로 온다).
// 지도는 앱의 village-unified.chickxel을 tools/VillageExport가 내보낸 world.json·world.png: 앱과 같은 차례(바닥 → 기준선 순서로 세운 것 → 머리 위)로
// 그린다. 바닥은 움직이는 장(물·물가·폭포)마다 한 번씩 미리 그려 두고, 세운 것·작물·병아리·나비는 발 자리(기준선) 순서로 겹친다.
// 내 병아리(이 브라우저의 방문자): 누르면 그리로 걸어가 도착한 곳 근처에서 할 수 있는 것을 하나 골라 하고, 가까이 있는 것은 머리 위 단추로 고른다
// (키보드: 방향키·WASD로 걷기, 스페이스로 첫 단추). 가만히 두면 알아서 논다. 할 수 있는 것: 다리 끝에서 낚시, 뜰채로 나비 잡기, 밭에 심기·물 주기·수확,
// 들고 가서 상자에 넣기, 의자에 앉기, 침대에 눕기, 뛰어놀기. 밭(울타리 묶음)마다 작물 한 종류(처음 심을 때 무작위)이고, 밭·상자는 이 브라우저에 저장한다.
// 후원자 병아리(공개 주민 목록)는 마을 곳곳을 알아서 다니며 논다. 끌어서 옮기고 휠·두 손가락·단추로 확대하며, 주민 이름을 누르면 따라간다.
(async function (script) {
  'use strict';
  var screen = document.getElementById('world');
  if (!screen) return;

  // ---------------------------------------------------------------- 도구
  function hash(a, b) { var h = (a * 374761393 + b * 668265263) | 0; h = (h ^ (h >>> 13)) * 1274126177; return ((h ^ (h >>> 16)) >>> 0) / 4294967296; }
  function canvas(w, h) { var c = document.createElement('canvas'); c.width = w; c.height = h; return c; }
  function pick(list) { return list[Math.floor(Math.random() * list.length)]; }
  function between(a, b) { return a + Math.random() * (b - a); }
  function dist(ax, ay, bx, by) { return Math.hypot(ax - bx, ay - by); }
  var textEl = document.getElementById('play-text');
  function say(key, item) { var s = (textEl && textEl.dataset[key]) || key; return item === undefined ? s : s.replace('{item}', item); }

  // ---------------------------------------------------------------- 그림·지도 읽기
  var world, atlas = new Image(), frames = [];
  try {
    atlas.src = new URL(script.dataset.atlas, document.baseURI).href;
    var loaded = await Promise.all([
      fetch(new URL(script.dataset.world, document.baseURI)).then(function (r) {
        if (!r.ok) throw Error('Could not load the village map.');
        return r.json();
      }),
      atlas.decode()
    ]);
    world = loaded[0];
    if (world.version !== 2 || atlas.naturalWidth !== world.size[0] || atlas.naturalHeight !== world.size[1])
      throw Error('Village sprite sheet does not match the map.');
  } catch (error) {
    document.getElementById('village-art-error').hidden = false;
    console.error(error);
    return;
  }
  var WW = world.width, WH = world.height, T = world.cell, G = world.grid, STEP = world.step, SAMPLES = world.samples;
  var sprites = world.sprites, anims = world.anims, art = world.art;
  // 그림 번호: 0 이상 = 그 그림, 음수 = 움직이는 그림(장 차례 frame)
  function spriteAt(id, frame) { return id >= 0 ? id : anims[-id - 1][frame % anims[-id - 1].length]; }
  function paint(ctx, id, x, y) { var r = sprites[id]; ctx.drawImage(atlas, r[0], r[1], r[2], r[3], x, y, r[2], r[3]); }
  for (var f = 0; f < SAMPLES; f++) {
    var c = canvas(WW, WH), g = c.getContext('2d');
    world.ground.forEach(function (d) { paint(g, spriteAt(d[0], f), d[1], d[2]); });
    frames.push(c);
  }
  // 세운 것(기준선 순서 그대로) — 문은 병아리가 가까이 오면 열린다(문 그림을 치워 문간이 보이게)
  var standing = world.sorted.map(function (d) { return { id: d[0], x: d[1], y: d[2], base: d[3] }; });
  var door = world.door && world.door.draw >= 0 ? { draw: standing[world.door.draw], x: world.door.x + T / 2, y: world.door.y + T / 2, open: 0 } : null;

  // ---------------------------------------------------------------- 걸을 수 있는 곳(4px 칸) · 길 찾기
  var GW = WW / G, GH = WH / G, blocked = new Uint8Array(GW * GH);
  world.walk.forEach(function (row, y) { for (var x = 0; x < GW; x++) blocked[y * GW + x] = row.charCodeAt(x) === 49; });
  function free(x, y) {
    var gx = Math.floor(x / G), gy = Math.floor(y / G);
    return gx >= 0 && gy >= 0 && gx < GW && gy < GH && !blocked[gy * GW + gx];
  }
  // 가장 가까운 걸을 수 있는 칸(번호)
  function nearestFree(x, y) {
    var gx = Math.max(0, Math.min(GW - 1, Math.floor(x / G))), gy = Math.max(0, Math.min(GH - 1, Math.floor(y / G)));
    for (var r = 0; r < 24; r++)
      for (var dy = -r; dy <= r; dy++)
        for (var dx = -r; dx <= r; dx++) {
          if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
          var ax = gx + dx, ay = gy + dy;
          if (ax >= 0 && ay >= 0 && ax < GW && ay < GH && !blocked[ay * GW + ax]) return ay * GW + ax;
        }
    return -1;
  }
  var cost = new Float32Array(GW * GH), came = new Int32Array(GW * GH), stamp = new Uint32Array(GW * GH), closedAt = new Uint32Array(GW * GH), search = 0;
  // A*(8방향, 모서리 질러가기 없음) → 세상 px 점들(곧게 보이는 구간은 줄임). 못 가면 null
  function findPath(sx, sy, tx, ty) {
    var start = nearestFree(sx, sy), goal = nearestFree(tx, ty);
    if (start < 0 || goal < 0) return null;
    search++;
    var heap = [start], gxGoal = goal % GW, gyGoal = Math.floor(goal / GW);
    function h(i) { var dx = Math.abs(i % GW - gxGoal), dy = Math.abs(Math.floor(i / GW) - gyGoal); return Math.max(dx, dy) + 0.414 * Math.min(dx, dy); }
    var score = {}; score[start] = h(start);
    cost[start] = 0; came[start] = -1; stamp[start] = search;
    function push(i, s) { score[i] = s; heap.push(i); var k = heap.length - 1; while (k > 0) { var p = (k - 1) >> 1; if (score[heap[p]] <= s) break; heap[k] = heap[p]; heap[p] = i; k = p; } }
    function pop() {
      var top = heap[0], last = heap.pop();
      if (heap.length) {
        heap[0] = last; var k = 0;
        for (;;) {
          var l = k * 2 + 1, r = l + 1, m = k;
          if (l < heap.length && score[heap[l]] < score[heap[m]]) m = l;
          if (r < heap.length && score[heap[r]] < score[heap[m]]) m = r;
          if (m === k) break;
          var tmp = heap[m]; heap[m] = heap[k]; heap[k] = tmp; k = m;
        }
      }
      return top;
    }
    var found = false, guard = 0;
    while (heap.length && guard++ < 40000) {
      var cur = pop();
      if (closedAt[cur] === search) continue;
      closedAt[cur] = search;
      if (cur === goal) { found = true; break; }
      var cx = cur % GW, cy = Math.floor(cur / GW);
      for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++) {
          if (!dx && !dy) continue;
          var nx = cx + dx, ny = cy + dy;
          if (nx < 0 || ny < 0 || nx >= GW || ny >= GH) continue;
          var n = ny * GW + nx;
          if (blocked[n] || closedAt[n] === search) continue;
          if (dx && dy && (blocked[cy * GW + nx] || blocked[ny * GW + cx])) continue;
          var nc = cost[cur] + (dx && dy ? 1.414 : 1);
          if (stamp[n] === search && nc >= cost[n]) continue;
          stamp[n] = search; cost[n] = nc; came[n] = cur;
          push(n, nc + h(n));
        }
    }
    if (!found) return null;
    var cells = [];
    for (var i = goal; i >= 0; i = came[i]) cells.push(i);
    cells.reverse();
    var pts = cells.map(function (i) { return { x: i % GW * G + G / 2, y: Math.floor(i / GW) * G + G / 2 }; });
    if (free(tx, ty)) pts[pts.length - 1] = { x: tx, y: ty };
    // 보이는 곳까지 곧게: 앞 점에서 막힘 없이 닿는 마지막 점만 남긴다
    var out = [pts[0]], k = 0;
    while (k < pts.length - 1) {
      var j = pts.length - 1;
      while (j > k + 1 && !clear(pts[k], pts[j])) j--;
      out.push(pts[j]); k = j;
    }
    return out;
  }
  function clear(a, b) {
    var n = Math.ceil(dist(a.x, a.y, b.x, b.y) / 2);
    for (var i = 1; i < n; i++) if (!free(a.x + (b.x - a.x) * i / n, a.y + (b.y - a.y) * i / n)) return false;
    return true;
  }
  function randomFreePoint() {
    for (var k = 0; k < 200; k++) {
      var x = between(8, WW - 8), y = between(8, WH - 8);
      if (free(x, y)) return { x: x, y: y };
    }
    return { x: world.spawn[0], y: world.spawn[1] };
  }

  // ---------------------------------------------------------------- 밭·상자(이 브라우저에 저장)
  var CROPS = Object.keys(art.crops);
  var SAVE_KEY = 'chickxel.village.farm.v1';
  var GROW = [25, 60, 105]; // 심고 나서 새싹·큰 새싹·다 자람까지(초)
  var farm = load();
  function load() {
    var saved = null;
    try { saved = JSON.parse(localStorage.getItem(SAVE_KEY) || 'null'); } catch (e) { /* 처음부터 */ }
    var ok = saved && saved.plots && saved.plots.length === world.plots.length &&
      saved.plots.every(function (p, i) { return p.cells.length === world.plots[i].cells.length; });
    if (ok) return saved;
    return {
      plots: world.plots.map(function (p) {
        return { crop: p.crop, cells: p.planted.map(function (planted) { return planted ? 1 : 0; }) };
      }),
      chest: {}, carry: null
    };
  }
  function save() { try { localStorage.setItem(SAVE_KEY, JSON.stringify(farm)); } catch (e) { /* 저장 못 해도 놀 수는 있음 */ } }
  // 밭 칸 하나: 0 = 빈 흙, 그 밖은 심은 시각(ms, 1 = 처음부터 다 자람)
  var plotCells = [];
  world.plots.forEach(function (p, pi) {
    p.cells.forEach(function (c, ci) { plotCells.push({ plot: pi, index: ci, x: c[0], y: c[1], cx: c[0] + T / 2, cy: c[1] + T / 2, seed: hash(c[0], c[1]) }); });
  });
  // 심은 시각은 벽시계(Date.now)로 — 페이지를 다시 열어도 그만큼 자라 있다
  function stageOf(cell) {
    var t = farm.plots[cell.plot].cells[cell.index];
    if (!t) return -1;
    var age = (Date.now() - t) / 1000;
    return age >= GROW[2] ? 3 : age >= GROW[1] ? 2 : age >= GROW[0] ? 1 : 0;
  }
  function cropName(key) { return say(key); }
  function itemName(item) { return item.kind === 'fish' ? say(['carp', 'goldfish', 'sweetfish'][item.type]) : item.kind === 'butterfly' ? say('butterfly') : cropName(item.type); }
  function itemKey(item) { return item.kind === 'crop' ? item.type : item.kind === 'fish' ? ['carp', 'goldfish', 'sweetfish'][item.type] : 'butterfly'; }

  // ---------------------------------------------------------------- 나비
  var flowers = world.flowers.length ? world.flowers : [world.spawn];
  var BUTTERFLY_COLORS = ['#ffe36b', '#ffb3c1', '#ffffff', '#9fd4ff', '#ffa94d'];
  var butterflies = [];
  for (var b = 0; b < Math.min(7, flowers.length + 2); b++) butterflies.push(newButterfly(b));
  function newButterfly(k) {
    var home = pick(flowers);
    return { home: home, phase: Math.random() * 10, color: BUTTERFLY_COLORS[k % BUTTERFLY_COLORS.length], gone: 0, x: home[0], y: home[1] };
  }
  function moveButterflies(t) {
    butterflies.forEach(function (f, k) {
      if (f.gone) { if (t > f.gone) Object.assign(f, newButterfly(k)); return; }
      var a = t / 2400 + f.phase;
      f.x = f.home[0] + Math.sin(a) * 22 + Math.sin(a * 2.7) * 6;
      f.y = f.home[1] - 10 + Math.sin(a * 1.9) * 12;
    });
  }
  function drawButterfly(ctx, f, t) {
    var x = Math.round(f.x), y = Math.round(f.y), open = Math.floor((t + f.phase * 300) / 140) % 2;
    ctx.fillStyle = 'rgba(12,28,8,0.25)'; ctx.fillRect(x - 1, y + 12, 3, 1);
    ctx.fillStyle = '#1c2a14'; ctx.fillRect(x, y, 1, 2);
    ctx.fillStyle = f.color;
    if (open) { ctx.fillRect(x - 2, y - 1, 2, 2); ctx.fillRect(x + 1, y - 1, 2, 2); } else { ctx.fillRect(x - 1, y, 1, 2); ctx.fillRect(x + 1, y, 1, 2); }
  }

  // ---------------------------------------------------------------- 병아리
  var SOUTH = 0, EAST = 1, NORTH = 2, WEST = 3;
  var CW = 16, CH = 14, sheet = sprites[art.chicks];
  var DIR = [[0, 1], [1, 0], [0, -1], [-1, 0]];
  function faceOf(dx, dy) { return Math.abs(dx) > Math.abs(dy) ? (dx < 0 ? WEST : EAST) : (dy < 0 ? NORTH : SOUTH); }
  function makeChick(name, me) {
    var p = me && farm.pos && free(farm.pos[0], farm.pos[1]) ? { x: farm.pos[0], y: farm.pos[1] } : nearSpawn();
    return { name: name, me: me, x: p.x, y: p.y, face: SOUTH, walked: 0, path: null, speed: me ? 26 : 16, act: null, rest: me ? 0 : between(0, 4),
      carry: me ? farm.carry : null, seat: null, hop: 0, label: null, then: null };
  }
  function nearSpawn() {
    for (var k = 0; k < 60; k++) {
      var x = world.spawn[0] + between(-24, 24), y = world.spawn[1] + between(2, 26);
      if (free(x, y)) return { x: x, y: y };
    }
    return randomFreePoint();
  }
  var me = makeChick(say('me'), true);
  var residents = [];
  function chicks() { return [me].concat(residents); }

  // 지금 서 있는 곳 근처에서 할 수 있는 것들
  var NEAR = 20;
  function seatTaken(seat, who) { return chicks().some(function (c) { return c !== who && c.seat === seat; }); }
  function options(c, now) {
    var list = [];
    if (c.seat) { list.push({ kind: 'up' }); return list; }
    world.chests.forEach(function (s) {
      if (dist(c.x, c.y, s[0], s[1] + 10) < NEAR + 4) list.push(c.carry ? { kind: 'store', spot: s } : c.me ? { kind: 'open', spot: s } : null);
    });
    plotCells.forEach(function (cell) {
      if (Math.abs(c.x - cell.cx) > 11 || Math.abs(c.y - cell.cy) > 11) return;
      var stage = stageOf(cell);
      if (stage < 0) list.push({ kind: 'plant', cell: cell });
      else if (stage < 3) list.push({ kind: 'water', cell: cell });
      else if (!c.carry) list.push({ kind: 'harvest', cell: cell });
    });
    if (!c.carry) {
      world.fish.forEach(function (s) { if (dist(c.x, c.y, s[0], s[1]) < NEAR) list.push({ kind: 'fish', spot: s }); });
      butterflies.forEach(function (f) { if (!f.gone && dist(c.x, c.y - 6, f.x, f.y) < 26) list.push({ kind: 'net', butterfly: f }); });
    }
    world.chairs.forEach(function (s) { if (dist(c.x, c.y, s[0], s[1]) < NEAR && !seatTaken(s, c)) list.push({ kind: 'sit', spot: s }); });
    world.beds.forEach(function (s) { if (dist(c.x, c.y, s[0], s[1]) < NEAR + 6 && !seatTaken(s, c)) list.push({ kind: 'sleep', spot: s }); });
    list = list.filter(Boolean);
    // 같은 종류는 하나만(가장 가까운 것)
    var seen = {};
    list = list.filter(function (o) { if (seen[o.kind]) return false; seen[o.kind] = 1; return true; });
    list.push({ kind: 'hop' });
    return list;
  }

  var RESIDENT_SKIP = ['plant', 'water', 'harvest', 'store', 'open'];
  function startAct(c, o, now) {
    // 주민은 밭 일·상자는 하지 않는다(이 브라우저의 밭·상자는 내 것) — 대신 제자리에서 논다
    if (!c.me && RESIDENT_SKIP.indexOf(o.kind) >= 0) o = { kind: 'hop' };
    c.path = null;
    var dur = { plant: 0.9, water: 1.6, harvest: 0.6, store: 0.5, open: 0.3, fish: between(2.4, 5), net: 0.55, hop: 1.2, up: 0.2,
      sit: c.me ? 1e9 : between(6, 12), sleep: c.me ? 1e9 : between(8, 16) }[o.kind];
    c.act = { kind: o.kind, o: o, start: now, end: now + dur * 1000 };
    if (o.spot) c.face = faceOf(o.spot[0] - c.x, o.spot[1] - c.y);
    if (o.cell) c.face = faceOf(o.cell.cx - c.x, o.cell.cy - c.y) || SOUTH;
    if (o.butterfly) c.face = faceOf(o.butterfly.x - c.x, o.butterfly.y + 6 - c.y);
    if (o.kind === 'fish') c.face = o.spot[2];
    if (o.kind === 'sit' || o.kind === 'sleep') {
      c.seat = o.spot; c.back = { x: c.x, y: c.y };
      c.x = o.spot[0]; c.y = o.spot[1]; c.face = SOUTH;
    }
    if (o.kind === 'up') standUp(c);
  }
  function standUp(c) {
    if (!c.seat) return;
    var back = c.back && free(c.back.x, c.back.y) ? c.back : nearestPoint(c.seat[0], c.seat[1] + 12);
    c.seat = null; c.x = back.x; c.y = back.y; c.act = null;
  }
  function nearestPoint(x, y) { var i = nearestFree(x, y); return i < 0 ? { x: x, y: y } : { x: i % GW * G + G / 2, y: Math.floor(i / GW) * G + G / 2 }; }
  function finishAct(c, now) {
    var a = c.act, o = a.o;
    c.act = null;
    c.rest = now + (c.me ? 600 : between(1500, 4500));
    if (o.kind === 'plant') {
      var plot = farm.plots[o.cell.plot];
      if (!plot.crop) plot.crop = pick(CROPS);
      plot.cells[o.cell.index] = Date.now();
      if (c.me) save();
    } else if (o.kind === 'water') {
      var cells = farm.plots[o.cell.plot].cells;
      if (cells[o.cell.index] > 1) cells[o.cell.index] -= 20000;
      if (c.me) save();
    } else if (o.kind === 'harvest') {
      var p = farm.plots[o.cell.plot];
      p.cells[o.cell.index] = 0;
      c.carry = { kind: 'crop', type: p.crop || 'carrot' };
      if (c.me) { farm.carry = c.carry; save(); toast(say('harvested', itemName(c.carry))); }
    } else if (o.kind === 'store') {
      if (c.me) {
        var key = itemKey(c.carry);
        farm.chest[key] = (farm.chest[key] || 0) + 1;
        toast(say('stored', itemName(c.carry)));
        farm.carry = null; save();
      }
      c.carry = null;
    } else if (o.kind === 'open') {
      toast(chestText());
    } else if (o.kind === 'fish') {
      if (Math.random() < 0.7) {
        c.carry = { kind: 'fish', type: Math.floor(Math.random() * art.fish.length) };
        c.splash = { at: now, x: o.spot[0] + DIR[o.spot[2]][0] * 14, y: o.spot[1] + DIR[o.spot[2]][1] * 14 };
        if (c.me) { farm.carry = c.carry; save(); toast(say('caught', itemName(c.carry))); }
        else c.release = now + 2500;
      } else if (c.me) toast(say('missed'));
    } else if (o.kind === 'net') {
      var f = o.butterfly;
      if (!f.gone && dist(c.x, c.y - 6, f.x, f.y) < 30 && Math.random() < 0.8) {
        f.gone = now + 20000;
        c.carry = { kind: 'butterfly', color: f.color };
        if (c.me) { farm.carry = c.carry; save(); toast(say('caught', itemName(c.carry))); }
        else c.release = now + 2000;
      } else if (c.me) toast(say('missed'));
    } else if (o.kind === 'sit' || o.kind === 'sleep') standUp(c);
  }
  function chestText() {
    var keys = Object.keys(farm.chest).filter(function (k) { return farm.chest[k] > 0; });
    if (!keys.length) return say('chestEmpty');
    return say('chest') + ': ' + keys.map(function (k) { return say(k) + ' ' + farm.chest[k]; }).join(' · ');
  }

  // 걸어가서 할 것: then = 도착하면 할 것(없으면 근처에서 무작위)
  function walkTo(c, x, y, then) {
    if (c.seat) standUp(c);
    c.act = null;
    var path = findPath(c.x, c.y, x, y);
    c.path = path && path.length > 1 ? path.slice(1) : null;
    c.then = then || null;
    if (!c.path) arrive(c, performance.now());
  }
  function arrive(c, now) {
    var list = options(c, now);
    var want = c.then;
    c.then = null;
    if (want === 'any') {
      var real = list.filter(function (o) { return o.kind !== 'hop' && o.kind !== 'open' && o.kind !== 'up'; });
      startAct(c, real.length ? pick(real) : list[list.length - 1], now);
    } else if (want) {
      var match = list.filter(function (o) { return o.kind === want; })[0];
      if (match) startAct(c, match, now);
    }
  }

  // 알아서 놀기: 할 거리 자리 하나를 골라 가거나, 아무 데나 걷거나, 제자리에서 논다
  function autonomous(c, now) {
    var r = Math.random(), target = null, then = 'any';
    function spotOf(list, dy) { var s = pick(list); return s && { x: s[0], y: s[1] + (dy || 0) }; }
    if (r < 0.12 && world.fish.length && !c.carry) target = spotOf(world.fish);
    else if (r < 0.22 && world.chairs.length) target = spotOf(world.chairs, 10);
    else if (r < 0.28 && world.beds.length) target = spotOf(world.beds, 14);
    else if (r < 0.42 && !c.carry) { var f = pick(butterflies.filter(function (x) { return !x.gone; })); if (f) target = { x: f.x, y: f.y + 8 }; }
    else if (r < 0.6 && plotCells.length) {
      var cell = c.me ? pick(plotCells.filter(function (p) { var s = stageOf(p); return s < 3 || !c.carry; })) : pick(plotCells);
      if (cell) target = { x: cell.cx, y: cell.cy };
      if (!c.me) then = null;
    } else if (r < 0.7 && c.carry && c.me && world.chests.length) target = spotOf(world.chests, 12);
    else if (r < 0.9) { target = randomFreePoint(); then = Math.random() < 0.3 ? 'hop' : null; }
    if (!target) { startAct(c, { kind: 'hop' }, now); return; }
    walkTo(c, target.x, target.y, then);
  }

  function update(c, now, dt) {
    if (c.release && now > c.release) { c.carry = null; c.release = 0; }
    c.stepping = false;
    if (c.me && keysMove(c, dt)) return;
    if (c.act) {
      if (now >= c.act.end) finishAct(c, now);
      return;
    }
    if (c.path) {
      var target = c.path[0], dx = target.x - c.x, dy = target.y - c.y, d = Math.hypot(dx, dy), stepLen = c.speed * dt;
      if (d > 0.01) c.face = faceOf(dx, dy);
      if (d <= stepLen) {
        c.x = target.x; c.y = target.y; c.walked += d;
        c.path.shift();
        if (!c.path.length) { c.path = null; arrive(c, now); }
      } else { c.x += dx / d * stepLen; c.y += dy / d * stepLen; c.walked += stepLen; }
      return;
    }
    if (c.me ? now - lastInput > 15000 && now > c.rest : now > c.rest) autonomous(c, now);
  }
  // ---------------------------------------------------------------- 그리기
  function drawChick(ctx, c, t) {
    var x = c.x, y = c.y, lying = c.seat && c.act && c.act.kind === 'sleep', sitting = c.seat && !lying;
    var hop = c.act && c.act.kind === 'hop' ? Math.abs(Math.sin((t - c.act.start) / 1000 * Math.PI * 3)) * 4 : 0;
    if (!c.seat) {
      ctx.fillStyle = 'rgba(12,28,8,0.4)';
      ctx.fillRect(x - 5, y - 1, 10, 2);
      ctx.fillRect(x - 4, y, 8, 1);
    }
    var pose = c.path || c.stepping ? 1 + Math.floor(c.walked / 2) % 4 : (t + (c.me ? 0 : hash(c.x | 0, 3) * 3000)) % 3400 < 120 || lying ? 5 : 0;
    var sy = y - CH - hop - (sitting ? 3 : 0) - (lying ? 4 : 0); // 누우면 얼굴이 베개 위(이불 위)로 오게
    ctx.drawImage(atlas, sheet[0] + pose * CW, sheet[1] + c.face * CH, CW, CH, x - CW / 2, sy, CW, CH);
    // 침대에 누우면 이불(침대 그림의 이불 줄 아래)을 병아리 위에 덮는다
    if (lying && c.seat[3] >= 0 && c.seat[4] >= 0) {
      var bed = standing[c.seat[3]], br = sprites[spriteAt(bed.id, 0)], row = c.seat[4];
      ctx.drawImage(atlas, br[0], br[1] + row, br[2], br[3] - row, bed.x, bed.y + row, br[2], br[3] - row);
    }
    // 들고 있는 것: 머리 위
    if (c.carry) drawItem(ctx, c.carry, x, sy - 2, t);
    var a = c.act;
    if (!a) return;
    var p = (t - a.start) / (a.end - a.start);
    if (a.kind === 'water') {
      var wx = x + (c.face === WEST ? -12 : 4), wy = y - 8;
      paint(ctx, art.can, wx, wy);
      ctx.fillStyle = '#bfe6ff';
      var dstep = Math.floor(t / 120) % 4;
      ctx.fillRect(wx + (c.face === WEST ? -1 : 8), wy + 3 + dstep, 1, 1);
      ctx.fillRect(wx + (c.face === WEST ? 0 : 9), wy + 3 + (dstep + 2) % 4, 1, 1);
    } else if (a.kind === 'fish') {
      var d = DIR[a.o.spot[2]], tipX = x + d[0] * 8, tipY = y - 10 + d[1] * 2;
      var bobX = x + d[0] * 18, bobY = y + d[1] * 18 - 2 + (Math.floor(t / 400) % 2);
      ctx.fillStyle = '#6b4a2a'; line(ctx, x + d[0] * 2, y - 6, tipX, tipY - 4);
      ctx.fillStyle = 'rgba(240,240,230,0.8)'; line(ctx, tipX, tipY - 4, bobX, bobY);
      ctx.fillStyle = '#e8483c'; ctx.fillRect(bobX, bobY, 2, 1);
      ctx.fillStyle = '#ffffff'; ctx.fillRect(bobX, bobY + 1, 2, 1);
    } else if (a.kind === 'net') {
      var swing = Math.sin(p * Math.PI) * (c.face === WEST ? -1 : 1), hx = x + (c.face === WEST ? -4 : 4), hy = y - 8;
      var nx = hx + swing * 9, ny = hy - 8 + Math.abs(swing) * 3;
      ctx.fillStyle = '#8a5a32'; line(ctx, hx, hy, nx, ny);
      ctx.fillStyle = 'rgba(235,245,255,0.85)';
      ctx.fillRect(nx - 2, ny - 3, 5, 1); ctx.fillRect(nx - 2, ny + 1, 5, 1); ctx.fillRect(nx - 3, ny - 2, 1, 3); ctx.fillRect(nx + 3, ny - 2, 1, 3);
    } else if (a.kind === 'plant' || a.kind === 'harvest') {
      ctx.fillStyle = '#6e4126';
      var k = Math.floor(t / 150) % 2;
      ctx.fillRect(x + (c.face === WEST ? -7 : 5), y - 2 - k, 2, 1);
    } else if (lying) {
      ctx.fillStyle = '#ffffff';
      for (var z = 0; z < 3; z++) {
        var age = ((t / 900) + z / 3) % 1, zx = Math.round(x + 4 + age * 6 + z), zy = Math.round(sy - age * 10);
        ctx.globalAlpha = 1 - age;
        ctx.fillRect(zx, zy, 3, 1); ctx.fillRect(zx + 1, zy + 1, 1, 1); ctx.fillRect(zx, zy + 2, 3, 1);
      }
      ctx.globalAlpha = 1;
    }
    if (c.splash && t - c.splash.at < 600) {
      var s = (t - c.splash.at) / 600;
      ctx.fillStyle = 'rgba(227,244,255,' + (1 - s) + ')';
      ctx.fillRect(c.splash.x - 3 - s * 3, c.splash.y, 2, 1); ctx.fillRect(c.splash.x + 2 + s * 3, c.splash.y, 2, 1);
    }
  }
  function line(ctx, x0, y0, x1, y1) {
    var n = Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0)) | 0;
    for (var i = 0; i <= n; i++) ctx.fillRect(Math.round(x0 + (x1 - x0) * i / (n || 1)), Math.round(y0 + (y1 - y0) * i / (n || 1)), 1, 1);
  }
  function drawItem(ctx, item, x, y, t) {
    var bob = Math.floor(t / 300) % 2;
    if (item.kind === 'butterfly') {
      var open = Math.floor(t / 140) % 2;
      ctx.fillStyle = '#1c2a14'; ctx.fillRect(x, y - 3 - bob, 1, 2);
      ctx.fillStyle = item.color;
      if (open) { ctx.fillRect(x - 2, y - 4 - bob, 2, 2); ctx.fillRect(x + 1, y - 4 - bob, 2, 2); } else { ctx.fillRect(x - 1, y - 3 - bob, 1, 2); ctx.fillRect(x + 1, y - 3 - bob, 1, 2); }
      return;
    }
    var id = item.kind === 'fish' ? art.fish[item.type] : art.crops[item.type][0], r = sprites[id];
    paint(ctx, id, Math.round(x - r[2] / 2), Math.round(y - r[3] - bob));
  }
  // 작물: 밭 칸마다 하나(발 자리 = 칸 아래쪽)
  function cropDraws(now, t, out) {
    plotCells.forEach(function (cell) {
      var stage = stageOf(cell);
      if (stage < 0) return;
      var crop = farm.plots[cell.plot].crop || 'carrot', base = cell.y + 14, id, x, y;
      if (stage < 3) {
        id = art.stages[stage]; var r = sprites[id];
        x = cell.x + Math.floor((T - r[2]) / 2); y = base - r[3];
      } else if (crop === 'wheat') {
        var list = art.crops.wheat; id = list[Math.floor(cell.seed * list.length)];
        var rw = sprites[id]; x = cell.x + Math.floor((T - rw[2]) / 2); y = cell.y + T - rw[3];
      } else {
        var art2 = art.crops[crop]; id = art2[Math.floor(t / 700 + cell.seed * 4) % art2.length];
        var rc = sprites[id]; x = cell.x + Math.floor((T - rc[2]) / 2); y = base - rc[3] + 1;
      }
      out.push({ base: base, draw: function (ctx) { paint(ctx, id, x, y); } });
    });
  }

  // ---------------------------------------------------------------- 카메라·화면
  var namesHost = document.getElementById('world-names');
  var sctx = screen.getContext('2d');
  var cam = { x: me.x, y: me.y, z: 4 }, goal = null, follow = 'me';
  var vw = 0, vh = 0, dpr = 1, offX = 0, offY = 0;
  var still = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var last = 0, lastInput = -1e9, framePending = false;
  function requestDraw() { if (framePending) return; framePending = true; requestAnimationFrame(frame); }
  function minZoom() { return Math.max(vw / WW, vh / WH); }
  function fitZoom() { return Math.min(8, Math.max(minZoom(), Math.min(vw / WW, vh / WH) * 1.02)); }
  function clamp() {
    cam.z = Math.min(8, Math.max(minZoom(), cam.z));
    var hw = vw / 2 / cam.z, hh = vh / 2 / cam.z;
    cam.x = Math.min(WW - hw, Math.max(hw, cam.x));
    cam.y = Math.min(WH - hh, Math.max(hh, cam.y));
  }
  function resize() {
    dpr = window.devicePixelRatio || 1;
    var rect = screen.getBoundingClientRect();
    vw = rect.width; vh = rect.height; offX = rect.left; offY = rect.top;
    screen.width = Math.round(vw * dpr); screen.height = Math.round(vh * dpr);
    clamp();
    requestDraw();
  }
  window.addEventListener('resize', resize);
  resize();
  var stage = document.getElementById('stage');
  var fullBtn = document.getElementById('zoom-full');
  var canFull = !!(stage.requestFullscreen || stage.webkitRequestFullscreen);
  fullBtn.hidden = !canFull;
  function fullElement() { return document.fullscreenElement || document.webkitFullscreenElement || null; }
  fullBtn.addEventListener('click', function () {
    if (fullElement()) (document.exitFullscreen || document.webkitExitFullscreen).call(document);
    else (stage.requestFullscreen || stage.webkitRequestFullscreen).call(stage);
  });
  function onFull() { fullBtn.setAttribute('aria-pressed', String(fullElement() === stage)); resize(); }
  document.addEventListener('fullscreenchange', onFull);
  document.addEventListener('webkitfullscreenchange', onFull);
  clamp();

  function fit() { follow = null; goal = { x: WW / 2, y: WH / 2, z: fitZoom() }; markActive(); requestDraw(); }
  function zoomAt(factor, sx, sy) {
    var wx = cam.x + (sx - vw / 2) / cam.z, wy = cam.y + (sy - vh / 2) / cam.z;
    cam.z = Math.min(8, Math.max(minZoom(), cam.z * factor));
    if (follow === null) { cam.x = wx - (sx - vw / 2) / cam.z; cam.y = wy - (sy - vh / 2) / cam.z; }
    goal = null;
    clamp();
    requestDraw();
  }
  function toWorld(clientX, clientY) { return { x: cam.x + (clientX - offX - vw / 2) / cam.z, y: cam.y + (clientY - offY - vh / 2) / cam.z }; }

  // 끌기 · 두 손가락 확대 · 누르기(조금도 끌지 않고 뗌 = 그리로 가기)
  var pointers = new Map(), pinch = 0, tap = null;
  screen.addEventListener('pointerdown', function (e) {
    screen.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    tap = pointers.size === 1 ? { x: e.clientX, y: e.clientY, at: e.timeStamp } : null;
    if (pointers.size === 2) { var p = Array.from(pointers.values()); pinch = Math.hypot(p[0].x - p[1].x, p[0].y - p[1].y); }
  });
  screen.addEventListener('pointermove', function (e) {
    var prev = pointers.get(e.pointerId);
    if (!prev) return;
    if (tap && Math.hypot(e.clientX - tap.x, e.clientY - tap.y) > 6) tap = null;
    if (pointers.size === 1 && !tap && Math.hypot(e.clientX - prev.x, e.clientY - prev.y) > 0) {
      screen.classList.add('dragging');
      follow = null; goal = null; markActive();
      cam.x -= (e.clientX - prev.x) / cam.z; cam.y -= (e.clientY - prev.y) / cam.z;
      clamp();
      requestDraw();
    }
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (pointers.size === 2) {
      var p = Array.from(pointers.values()), d = Math.hypot(p[0].x - p[1].x, p[0].y - p[1].y);
      if (pinch > 0) zoomAt(d / pinch, (p[0].x + p[1].x) / 2 - offX, (p[0].y + p[1].y) / 2 - offY);
      pinch = d;
    }
  });
  function release(e) {
    pointers.delete(e.pointerId); pinch = 0;
    if (pointers.size === 0) screen.classList.remove('dragging');
    if (tap && e.type === 'pointerup' && e.timeStamp - tap.at < 600) {
      var w = toWorld(e.clientX, e.clientY);
      lastInput = performance.now();
      follow = 'me'; markActive();
      walkTo(me, w.x, w.y, 'any');
    }
    tap = null;
  }
  screen.addEventListener('pointerup', release);
  screen.addEventListener('pointercancel', release);
  screen.addEventListener('wheel', function (e) { e.preventDefault(); zoomAt(Math.pow(1.0015, -e.deltaY), e.clientX - offX, e.clientY - offY); }, { passive: false });
  document.getElementById('zoom-in').addEventListener('click', function () { zoomAt(1.4, vw / 2, vh / 2); });
  document.getElementById('zoom-out').addEventListener('click', function () { zoomAt(1 / 1.4, vw / 2, vh / 2); });
  document.getElementById('zoom-fit').addEventListener('click', fit);

  // 키보드: 방향키·WASD로 걷기(벽을 따라 미끄러짐), 스페이스·Enter = 첫 단추. 입력 칸에서는 쓰지 않는다
  var held = {};
  function typing(e) { return e.target && (e.target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName)); }
  var KEY = { ArrowLeft: 'l', a: 'l', A: 'l', ArrowRight: 'r', d: 'r', D: 'r', ArrowUp: 'u', w: 'u', W: 'u', ArrowDown: 'd', s: 'd', S: 'd' };
  window.addEventListener('keydown', function (e) {
    if (typing(e) || document.querySelector('dialog[open]')) return;
    if (KEY[e.key]) { held[KEY[e.key]] = true; lastInput = performance.now(); follow = 'me'; markActive(); e.preventDefault(); requestDraw(); return; }
    if (e.key === ' ') {
      var first = actionsHost.querySelector('button');
      if (first) { first.click(); e.preventDefault(); }
    }
  });
  window.addEventListener('keyup', function (e) { if (KEY[e.key]) held[KEY[e.key]] = false; });
  window.addEventListener('blur', function () { held = {}; });
  function keysMove(c, dt) {
    var dx = (held.r ? 1 : 0) - (held.l ? 1 : 0), dy = (held.d ? 1 : 0) - (held.u ? 1 : 0);
    if (!dx && !dy) return false;
    if (c.seat) standUp(c);
    c.act = null; c.path = null;
    var len = Math.hypot(dx, dy), s = c.speed * 1.15 * dt;
    var nx = c.x + dx / len * s, ny = c.y + dy / len * s;
    // 키로 걸으면 이번 장에 실제로 움직였을 때만 걷는 그림(벽에 막혀 제자리면 서 있는 그림)
    var ox = c.x, oy = c.y;
    if (free(nx, c.y)) { c.walked += Math.abs(nx - c.x); c.x = nx; }
    if (free(c.x, ny)) { c.walked += Math.abs(ny - c.y); c.y = ny; }
    c.stepping = c.x !== ox || c.y !== oy;
    c.face = faceOf(dx, dy);
    lastInput = performance.now();
    return true;
  }

  // 머리 위 단추(가까이 할 수 있는 것) · 알림 · 들고 있는 것
  var actionsHost = document.getElementById('play-actions');
  var toastEl = document.getElementById('play-toast'), toastTimer = 0;
  var bag = document.getElementById('play-bag'), bagText = document.getElementById('play-bag-text');
  function toast(text) {
    toastEl.textContent = text; toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { toastEl.hidden = true; }, 2600);
  }
  bag.addEventListener('click', function () { toast(chestText()); });
  var shownKey = '';
  function updateActions(now) {
    var list = me.act || me.path ? (me.seat ? [{ kind: 'up' }] : []) : options(me, now);
    var key = list.map(function (o) { return o.kind; }).join(',');
    if (key !== shownKey) {
      shownKey = key;
      actionsHost.textContent = '';
      list.forEach(function (o) {
        var btn = document.createElement('button');
        btn.type = 'button';
        btn.textContent = say(o.kind === 'net' ? 'net' : o.kind);
        btn.dataset.kind = o.kind;
        btn.addEventListener('click', function () {
          lastInput = performance.now();
          var fresh = options(me, performance.now()).filter(function (x) { return x.kind === btn.dataset.kind; })[0];
          if (fresh) startAct(me, fresh, performance.now());
          shownKey = '';
          requestDraw();
        });
        actionsHost.appendChild(btn);
      });
    }
    actionsHost.style.transform = 'translate(' + ((me.x - cam.x) * cam.z + vw / 2) + 'px,' + ((me.y - CH - 4 - cam.y) * cam.z + vh / 2 - 24) + 'px) translate(-50%,-100%)';
    actionsHost.hidden = list.length === 0;
    var carrying = me.carry ? say('carrying') + ': ' + itemName(me.carry) : '';
    var total = Object.keys(farm.chest).reduce(function (s, k) { return s + farm.chest[k]; }, 0);
    var text = [carrying, total ? say('chest') + ' ' + total : ''].filter(Boolean).join(' · ');
    bag.hidden = !text;
    if (bagText.textContent !== text) bagText.textContent = text;
  }

  // ---------------------------------------------------------------- 주민 목록(접기·펴기, 이름 찾기, 누르면 따라가기)
  var list = document.getElementById('resident-list');
  var searchBox = document.getElementById('resident-search');
  var panel = document.getElementById('residents');
  var toggle = document.getElementById('residents-toggle');
  var body = document.getElementById('residents-body');
  function setFolded(folded) {
    body.hidden = folded;
    panel.classList.toggle('folded', folded);
    toggle.setAttribute('aria-expanded', String(!folded));
    try { localStorage.setItem('chickxel.village.open', folded ? '0' : '1'); } catch (e) { /* 기억 못 해도 됨 */ }
  }
  toggle.addEventListener('click', function () { setFolded(!body.hidden); });
  try { if (localStorage.getItem('chickxel.village.open') === '1') setFolded(false); } catch (e) { /* 기본은 접힘 */ }
  function filter() {
    var q = searchBox.value.trim().toLowerCase(), shown = 0;
    [].forEach.call(list.children, function (li, i) {
      var hit = !q || residents[i].name.toLowerCase().indexOf(q) >= 0;
      li.hidden = !hit;
      if (hit) shown++;
    });
    document.getElementById('residents-none').hidden = shown > 0 || residents.length === 0;
  }
  searchBox.addEventListener('input', filter);
  searchBox.addEventListener('keydown', function (e) {
    if (e.key !== 'Enter') return;
    var first = [].find.call(list.children, function (li) { return !li.hidden; });
    if (first) first.firstChild.click();
  });
  function markActive() {
    [].forEach.call(list.children, function (li, i) { li.firstChild.setAttribute('aria-pressed', String(follow === i)); });
  }
  function label(text, mine) {
    var el = document.createElement('span');
    el.className = 'village-name' + (mine ? ' me' : '');
    el.textContent = text;
    namesHost.appendChild(el);
    return el;
  }
  me.label = label(me.name, true);
  function showResidents(entries) {
    residents.forEach(function (r) { r.label.remove(); });
    if (typeof follow === 'number') follow = 'me';
    residents = entries.map(function (entry) { var r = makeChick(entry.name, false); r.label = label(entry.name, false); return r; });
    list.textContent = '';
    residents.forEach(function (r, i) {
      var li = document.createElement('li');
      var btn = document.createElement('button');
      btn.type = 'button';
      btn.textContent = r.name;
      btn.addEventListener('click', function () {
        follow = follow === i ? 'me' : i; goal = null; markActive();
        requestDraw();
      });
      li.appendChild(btn);
      list.appendChild(li);
    });
    document.getElementById('resident-count').textContent = String(entries.length);
    document.getElementById('residents-empty').hidden = entries.length > 0;
    markActive();
    filter();
    requestDraw();
  }
  async function loadResidents() {
    try {
      var response = await fetch('/api/village/residents', { headers: { Accept: 'application/json' } });
      if (!response.ok) throw Error('Could not load village residents.');
      showResidents((await response.json()).residents);
      document.getElementById('residents-error').hidden = true;
    } catch (e) {
      document.getElementById('residents-error').hidden = false;
    }
  }
  loadResidents();
  document.addEventListener('chickxel:residents-changed', loadResidents);
  window.addEventListener('pagehide', function () { farm.pos = [Math.round(me.x), Math.round(me.y)]; farm.carry = me.carry; save(); });

  // ---------------------------------------------------------------- 한 장
  function frame(now) {
    framePending = false;
    var t = still ? 0 : now;
    var dt = last ? Math.min(0.1, (now - last) / 1000) : 0;
    last = now;
    var all = chicks();
    all.forEach(function (c) { update(c, now, dt); });
    moveButterflies(t);
    if (door) {
      var near = all.some(function (c) { return dist(c.x, c.y, door.x, door.y) < 20; });
      door.open = Math.max(0, Math.min(1, door.open + (near ? 4 : -3) * dt));
    }
    // 카메라: 따라가는 병아리 쪽으로(가까이), 또는 '전체 보기' 쪽으로 — 지수 감속
    var target = goal, rate = 4, who = follow === 'me' ? me : typeof follow === 'number' ? residents[follow] : null;
    if (who) { target = { x: who.x, y: who.y - 6, z: Math.max(cam.z, follow === 'me' ? cam.z : 5) }; rate = 2.6; }
    if (target) {
      var a = still ? 1 : 1 - Math.exp(-rate * dt), az = still ? 1 : 1 - Math.exp(-2.2 * dt);
      cam.x += (target.x - cam.x) * a; cam.y += (target.y - cam.y) * a; cam.z += (target.z - cam.z) * az;
      if (goal && Math.abs(goal.z - cam.z) < 0.01 && Math.hypot(goal.x - cam.x, goal.y - cam.y) < 0.5) goal = null;
      clamp();
    }
    var k = cam.z * dpr;
    sctx.setTransform(1, 0, 0, 1, 0, 0);
    sctx.fillStyle = '#101a22';
    sctx.fillRect(0, 0, screen.width, screen.height);
    sctx.imageSmoothingEnabled = false;
    sctx.setTransform(k, 0, 0, k, (vw / 2 - cam.x * cam.z) * dpr, (vh / 2 - cam.y * cam.z) * dpr);
    var hw = vw / 2 / cam.z, hh = vh / 2 / cam.z;
    var view = { x0: cam.x - hw - 2, x1: cam.x + hw + 2, y0: cam.y - hh - 2, y1: cam.y + hh + 2 };
    var step = Math.floor(t / STEP) % SAMPLES;
    sctx.drawImage(frames[step], 0, 0);
    // 세운 것과 움직이는 것: 발 자리가 위인 것부터(같으면 움직이는 것이 앞)
    var moving = [];
    cropDraws(now, t, moving);
    all.forEach(function (c) {
      var base = c.seat ? c.seat[1] + 8 : c.y;
      moving.push({ base: base + 0.5, draw: function (ctx) { drawChick(ctx, c, t); } });
    });
    moving.sort(function (p, q) { return p.base - q.base; });
    var mi = 0;
    for (var i = 0; i < standing.length; i++) {
      var o = standing[i];
      while (mi < moving.length && moving[mi].base <= o.base) moving[mi++].draw(sctx);
      if (door && o === door.draw && door.open > 0.5) continue;
      var id = spriteAt(o.id, step), r = sprites[id];
      if (o.x + r[2] < view.x0 || o.x > view.x1 || o.y + r[3] < view.y0 || o.y > view.y1) continue;
      paint(sctx, id, o.x, o.y);
    }
    for (; mi < moving.length; mi++) moving[mi].draw(sctx);
    world.overhead.forEach(function (d) { paint(sctx, spriteAt(d[0], step), d[1], d[2]); });
    butterflies.forEach(function (f) { if (!f.gone) drawButterfly(sctx, f, t); });
    // 이름표(HTML): 병아리 머리 위
    all.forEach(function (c, i) {
      c.label.style.transform = 'translate(' + ((c.x - cam.x) * cam.z + vw / 2) + 'px,' + ((c.y - CH - 2 - cam.y) * cam.z + vh / 2) + 'px) translate(-50%,-100%)';
      c.label.classList.toggle('active', i > 0 && follow === i - 1);
    });
    updateActions(now);
    requestDraw();
  }
})(document.currentScript);
