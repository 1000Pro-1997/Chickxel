// 칙셀 마을(후원자 마을, village.html — 위 막대의 노란 "칙셀 마을" 메뉴 항목으로 온다). 모두가 같은 마을을 본다.
// 지도: 앱의 village-unified.chickxel을 tools/VillageExport가 내보낸 world.json·world.png(앱과 같은 그리는 차례, 걸을 수 있는 곳, 놀 거리 자리, 지을 것 그림).
// 마을 상태(나무·새싹·덤불·작물·길·건물·후원자 땅)와 내 창고·코인은 서버(/api/village/*): 처음과 10초마다 받고, 행동할 때마다 그 결과로 고친다.
// 조작: 방향키·WASD(휴대폰은 화면을 끌면 조이스틱)로 걷고, 물건·타일을 누르면 무엇인지와 할 수 있는 일이 뜬다 — 고르면 걸어가서 한다.
// 내 병아리를 누르면 창고(칸마다 10개, 버릴 수 없고 하루 한 번 모두 팔기), 상점, 알아서 할 일(낚시·농사·나무 캐기·채집), 짓기가 나온다.
// 짓기: 게스트는 못 하고, 로그인하면 남의 땅이 아닌 곳에 흙길·돌길, 후원자는 고른 내 땅 안에서 무엇이든. 후원자 병아리(공개 주민)는 알아서 돌아다닌다.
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
  function el(tag, cls, text) { var e = document.createElement(tag); if (cls) e.className = cls; if (text !== undefined) e.textContent = text; return e; }
  var TEXT = {};
  try { TEXT = JSON.parse(document.getElementById('play-text').textContent); } catch (e) { /* 글 없이도 돌아감 */ }
  function say(key, item) { var s = TEXT[key] || key; return item === undefined ? s : s.replace('{item}', item); }
  function itemName(id) { return TEXT['item.' + id] || TEXT['crop.' + id] || id; }
  function duration(ms) {
    var s = Math.max(0, Math.ceil(ms / 1000));
    if (s >= 86400) return Math.floor(s / 86400) + 'd ' + Math.floor(s % 86400 / 3600) + 'h';
    if (s >= 3600) return Math.floor(s / 3600) + ':' + String(Math.floor(s % 3600 / 60)).padStart(2, '0') + ':' + String(s % 60).padStart(2, '0');
    return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0');
  }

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
  var COLS = WW / T, ROWS = WH / T;
  var sprites = world.sprites, anims = world.anims, art = world.art;
  function spriteAt(id, frame) { return id >= 0 ? id : anims[-id - 1][frame % anims[-id - 1].length]; }
  function paint(ctx, id, x, y) { var r = sprites[id]; ctx.drawImage(atlas, r[0], r[1], r[2], r[3], x, y, r[2], r[3]); }
  for (var f = 0; f < SAMPLES; f++) {
    var fc = canvas(WW, WH), fg = fc.getContext('2d');
    world.ground.forEach(function (d) { paint(fg, spriteAt(d[0], f), d[1], d[2]); });
    frames.push(fc);
  }
  var standing = world.sorted.map(function (d) { return { id: d[0], x: d[1], y: d[2], base: d[3] }; });
  var door = world.door && world.door.draw >= 0 ? { draw: standing[world.door.draw], x: world.door.x + T / 2, y: world.door.y + T / 2, open: 0 } : null;
  // 세운 것 번호 → 나무·덤불·침대·의자·상자·표지판
  var treeOfDraw = {}, bushOfDraw = {};
  world.trees.forEach(function (t, i) { treeOfDraw[t[0]] = i; });
  world.bushes.forEach(function (b, i) { bushOfDraw[b[0]] = i; });

  // ---------------------------------------------------------------- 걸을 수 있는 곳(4px 칸) · 길 찾기
  var GW = WW / G, GH = WH / G, baseBlocked = new Uint8Array(GW * GH), blocked = new Uint8Array(GW * GH);
  world.walk.forEach(function (row, y) { for (var x = 0; x < GW; x++) baseBlocked[y * GW + x] = row.charCodeAt(x) === 49; });
  blocked.set(baseBlocked);
  function blockCell(cx, cy, inset) {
    for (var gy = cy * T / G; gy < (cy + 1) * T / G; gy++)
      for (var gx = cx * T / G; gx < (cx + 1) * T / G; gx++) {
        var lx = gx * G - cx * T, ly = gy * G - cy * T;
        if (lx + G <= inset || ly + G <= inset || lx >= T - inset || ly >= T - inset) continue;
        blocked[gy * GW + gx] = 1;
      }
  }
  function free(x, y) {
    var gx = Math.floor(x / G), gy = Math.floor(y / G);
    return gx >= 0 && gy >= 0 && gx < GW && gy < GH && !blocked[gy * GW + gx];
  }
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
  // 마을 입구(spawn)에서 걸어서 갈 수 있는 칸(4방향): 주민이 갈 곳은 여기서만 고른다
  var reach = new Uint8Array(GW * GH);
  function computeReach() {
    reach.fill(0);
    var s = nearestFree(world.spawn[0], world.spawn[1]);
    if (s < 0) return;
    var queue = new Int32Array(GW * GH), head = 0, tail = 0;
    queue[tail++] = s; reach[s] = 1;
    while (head < tail) {
      var i = queue[head++], x = i % GW;
      [x > 0 ? i - 1 : -1, x < GW - 1 ? i + 1 : -1, i - GW, i + GW].forEach(function (n) {
        if (n >= 0 && n < GW * GH && !reach[n] && !blocked[n]) { reach[n] = 1; queue[tail++] = n; }
      });
    }
  }
  function reachable(x, y) { var gx = Math.floor(x / G), gy = Math.floor(y / G); return gx >= 0 && gy >= 0 && gx < GW && gy < GH && reach[gy * GW + gx] === 1; }
  computeReach();
  var cost = new Float32Array(GW * GH), came = new Int32Array(GW * GH), stamp = new Uint32Array(GW * GH), closedAt = new Uint32Array(GW * GH), search = 0;
  // A*(8방향, 모서리 질러가기 없음) → 세상 px 점들(곧게 보이는 구간은 줄임). 못 가면 null
  function findPath(sx, sy, tx, ty) {
    var start = nearestFree(sx, sy), goal = nearestFree(tx, ty);
    if (start < 0 || goal < 0) return null;
    search++;
    var heap = [start], score = new Map(), gxGoal = goal % GW, gyGoal = Math.floor(goal / GW);
    function h(i) { var dx = Math.abs(i % GW - gxGoal), dy = Math.abs(Math.floor(i / GW) - gyGoal); return Math.max(dx, dy) + 0.414 * Math.min(dx, dy); }
    function sc(i) { return score.get(i); }
    function push(i, s) { score.set(i, s); heap.push(i); var k = heap.length - 1; while (k > 0) { var p = (k - 1) >> 1; if (sc(heap[p]) <= s) break; heap[k] = heap[p]; heap[p] = i; k = p; } }
    function pop() {
      var top = heap[0], lastItem = heap.pop();
      if (heap.length) {
        heap[0] = lastItem; var k = 0;
        for (;;) {
          var l = k * 2 + 1, r = l + 1, m = k;
          if (l < heap.length && sc(heap[l]) < sc(heap[m])) m = l;
          if (r < heap.length && sc(heap[r]) < sc(heap[m])) m = r;
          if (m === k) break;
          var tmp = heap[m]; heap[m] = heap[k]; heap[k] = tmp; k = m;
        }
      }
      return top;
    }
    score.set(start, h(start)); cost[start] = 0; came[start] = -1; stamp[start] = search;
    var found = false, guard = 0;
    while (heap.length && guard++ < 60000) {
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

  // ---------------------------------------------------------------- 서버: 마을 상태 · 내 창고
  var S = { me: null, lots: {}, builds: {}, crops: {}, trees: {}, bushes: {}, jobs: [], catalog: null, offset: 0 };
  function serverNow() { return Date.now() + S.offset; }
  function key(x, y) { return x + ',' + y; }
  async function api(path, body) {
    var init = { credentials: 'same-origin', headers: { Accept: 'application/json' } };
    if (body) { init.method = 'POST'; init.headers['Content-Type'] = 'application/json'; init.headers['X-Requested-With'] = 'chickxel'; init.body = JSON.stringify(body); }
    var res;
    try { res = await fetch(path, init); } catch (e) { throw { code: 'offline' }; }
    var data = null;
    try { data = await res.json(); } catch (e) { /* 빈 응답 */ }
    if (!res.ok) {
      var d = data && data.detail, code = d && (d.code || d[0] && d[0].code) || data && data.error || 'offline';
      throw { code: code, error: data && data.error };
    }
    return data;
  }
  // 서버 오류 → 알림 글. 그새 다른 사람이 바꾼 것(벤 나무·딴 덤불·거둔 작물 …)이면 마을을 다시 받는다
  var STALE = ['chopped', 'not_grown', 'not_ready', 'no_crop', 'watered', 'not_ripe', 'busy', 'not_found', 'lot_taken'];
  function errorText(e) {
    var code = e && (e.code || e.error);
    if (STALE.indexOf(code) >= 0) { refresh(); return say('play.wait'); }
    return say({ storage_full: 'play.full', no_coins: 'play.noCoins', no_items: 'play.noItems', guest_build: 'play.guestBuild', lot_only: 'play.lotOnly',
      not_supporter: 'play.lotOnly', not_your_lot: 'play.notYourLot', not_yours: 'play.notYourLot', no_lot: 'play.noLot', blocked: 'play.blocked',
      occupied: 'play.blocked', not_plot: 'play.blocked', sold_today: 'play.soldToday', rate_limited: 'play.wait', offline: 'play.offline' }[code] || 'play.offline');
  }
  function applyWorld(data) {
    S.offset = data.now - Date.now();
    S.catalog = data.catalog;
    S.lots = {}; data.lots.forEach(function (l) { S.lots[l.id] = l; });
    S.builds = {}; data.builds.forEach(function (b) { S.builds[b.layer + ':' + key(b.x, b.y)] = b; });
    S.crops = {}; data.crops.forEach(function (c) { S.crops[key(c.x, c.y)] = c; });
    S.trees = {}; data.trees.forEach(function (t) { S.trees[t.id] = t; });
    S.bushes = {}; data.bushes.forEach(function (b) { S.bushes[b.id] = b; });
    S.jobs = data.jobs || [];
    applyMe(data.me);
    // 후원자: 자리를 비운 동안 서버가 대신 한 알아서 할 일
    var away = data.me && data.me.offline_gained || [];
    if (away.length) toast(say('play.away') + ' ' + away.map(function (g) { return itemName(g.item) + ' ×' + g.count; }).join(', '));
    worldChanged();
  }
  // 창고가 꽉 찼는지(얻으려다 서버가 storage_full이라 한 뒤 ~ 빈 칸이나 덜 찬 칸이 생길 때까지): 꽉 차면 알아서 할 일 대신 돌아다닌다
  var storageFull = false;
  function applyMe(m) {
    if (!m) return;
    S.me = m;
    task = m.task || 'none';
    if (m.slots.some(function (s) { return !s || s.count < 10; })) storageFull = false;
    renderPanel();
  }
  var online = false;
  async function refresh() {
    try {
      applyWorld(await api('/api/village/world'));
      online = true;
    } catch (e) {
      if (online || !S.me) toast(errorText(e));
      online = false;
    }
  }
  refresh();
  setInterval(function () { if (!document.hidden) refresh(); }, 10000);
  document.addEventListener('visibilitychange', function () { if (!document.hidden) refresh(); });

  // 땅 주인: 칸 → 후원자 땅(world.lots + 서버의 주인)
  function lotAt(x, y) {
    for (var i = 0; i < world.lots.length; i++) {
      var l = world.lots[i];
      if (x >= l.x && y >= l.y && x < l.x + l.w && y < l.y + l.h) return l;
    }
    return null;
  }
  function lotInfo(l) { return l && S.lots[l.id] || null; }
  function othersLot(x, y) { var l = lotAt(x, y), s = lotInfo(l); return !!(l && !(s && s.mine)); }
  function myLotCell(x, y) { var s = lotInfo(lotAt(x, y)); return !!(s && s.mine); }

  // ---------------------------------------------------------------- 지을 것 그리기(바닥 층은 한 장에 미리, 세운 것은 기준선 순서)
  var buildGround = canvas(WW, WH), dynamicStanding = [];
  var GROUND_LAYERS = ['ground', 'deco'];
  function has(layer, kind, x, y) { var b = S.builds[layer + ':' + key(x, y)]; return !!(b && b.kind === kind); }
  function layerOf(kind) { var b = S.catalog && S.catalog.builds.filter(function (c) { return c.id === kind; })[0]; return b ? b.layer : 'object'; }
  function worldChanged() {
    var g = buildGround.getContext('2d');
    g.clearRect(0, 0, WW, WH);
    blocked.set(baseBlocked);
    dynamicStanding = [];
    var list = Object.keys(S.builds).map(function (k) { return S.builds[k]; });
    GROUND_LAYERS.forEach(function (layer) {
      var kinds = {};
      list.forEach(function (b) { if (b.layer === layer) (kinds[b.kind] = kinds[b.kind] || []).push(b); });
      Object.keys(kinds).forEach(function (kind) {
        var a = world.builds[kind];
        if (!a) return;
        if (a.type === 'corner') {
          var corners = {};
          kinds[kind].forEach(function (b) { [[0, 0], [1, 0], [0, 1], [1, 1]].forEach(function (d) { corners[key(b.x + d[0], b.y + d[1])] = [b.x + d[0], b.y + d[1]]; }); });
          Object.keys(corners).forEach(function (k) {
            var cx = corners[k][0], cy = corners[k][1];
            var mask = (has(layer, kind, cx - 1, cy - 1) ? 8 : 0) | (has(layer, kind, cx, cy - 1) ? 4 : 0) | (has(layer, kind, cx - 1, cy) ? 2 : 0) | (has(layer, kind, cx, cy) ? 1 : 0);
            var tile = a.tiles[mask];
            if (tile) paint(g, tile[0], cx * T + tile[1], cy * T + tile[2]);
          });
        } else {
          kinds[kind].forEach(function (b) {
            var tile = a.type === 'edge' ? a.tiles[edgeMask(layer, kind, b.x, b.y)] : a.tile;
            if (tile) paint(g, tile[0], b.x * T + tile[1], b.y * T + tile[2]);
          });
        }
      });
    });
    list.forEach(function (b) {
      if (b.layer !== 'object') return;
      var a = world.builds[b.kind];
      if (!a) return;
      var tile = a.type === 'edge' ? a.tiles[edgeMask('object', b.kind, b.x, b.y)] : a.tile;
      if (!tile) return;
      dynamicStanding.push({ base: b.y * T + T, draw: function (ctx) { paint(ctx, tile[0], b.x * T + tile[1], b.y * T + tile[2]); } });
      blockCell(b.x, b.y, b.kind === 'chair' ? 3 : 1);
    });
    // 새싹·자란 나무(서버): 줄기 자리 막기
    Object.keys(S.trees).forEach(function (id) {
      var t = S.trees[id];
      if (id.charAt(0) !== 's') return;
      var cx = t.x * T + T / 2, base = t.y * T + T - 2;
      var id2 = t.state === 'tree' ? art.trees[Math.floor(hash(t.x, t.y) * art.trees.length)] : art.sapling, r = sprites[id2];
      dynamicStanding.push({ base: base, tree: id, draw: function (ctx) { paint(ctx, id2, Math.round(cx - r[2] / 2), base - r[3] + 1); } });
      if (t.state === 'tree') for (var gx = Math.floor((cx - 4) / G); gx <= Math.floor((cx + 3) / G); gx++) blocked[Math.floor((base - 3) / G) * GW + gx] = 1;
    });
    computeReach();
  }
  function edgeMask(layer, kind, x, y) {
    return (has(layer, kind, x, y - 1) ? 1 : 0) | (has(layer, kind, x + 1, y) ? 2 : 0) | (has(layer, kind, x, y + 1) ? 4 : 0) | (has(layer, kind, x - 1, y) ? 8 : 0);
  }

  // ---------------------------------------------------------------- 나비
  var flowers = world.flowers.length ? world.flowers : [world.spawn];
  var BUTTERFLY = [['yellow', '#ffe36b'], ['pink', '#ffb3c1'], ['white', '#ffffff'], ['blue', '#9fd4ff'], ['orange', '#ffa94d']];
  var butterflies = [];
  for (var bi = 0; bi < Math.min(10, flowers.length + 2); bi++) butterflies.push(newButterfly(bi));
  function newButterfly(k) {
    var home = pick(flowers), kind = BUTTERFLY[Math.floor(Math.random() * BUTTERFLY.length)];
    return { home: home, phase: Math.random() * 10, name: kind[0], color: kind[1], gone: 0, x: home[0], y: home[1] };
  }
  function moveButterflies(t) {
    butterflies.forEach(function (b, k) {
      if (b.gone) { if (t > b.gone) Object.assign(b, newButterfly(k)); return; }
      var a = t / 2400 + b.phase;
      b.x = b.home[0] + Math.sin(a) * 22 + Math.sin(a * 2.7) * 6;
      b.y = b.home[1] - 10 + Math.sin(a * 1.9) * 12;
    });
  }
  function drawButterfly(ctx, b, t, x, y) {
    x = Math.round(x === undefined ? b.x : x); y = Math.round(y === undefined ? b.y : y);
    var open = Math.floor((t + b.phase * 300) / 140) % 2;
    ctx.fillStyle = '#1c2a14'; ctx.fillRect(x, y, 1, 2);
    ctx.fillStyle = b.color;
    if (open) { ctx.fillRect(x - 2, y - 1, 2, 2); ctx.fillRect(x + 1, y - 1, 2, 2); } else { ctx.fillRect(x - 1, y, 1, 2); ctx.fillRect(x + 1, y, 1, 2); }
  }

  // ---------------------------------------------------------------- 작물(서버): 칸마다 하나
  var STAGE_MS = [30000, 90000, 180000];
  // 물을 주면 서버가 심은 시각을 30초 당긴다 — 단계는 심은 시각부터 지난 시간만으로
  function cropStage(c) {
    var age = serverNow() - c.planted_ms;
    return age >= STAGE_MS[2] ? 3 : age >= STAGE_MS[1] ? 2 : age >= STAGE_MS[0] ? 1 : 0;
  }
  function cropLeft(c) { return STAGE_MS[2] - (serverNow() - c.planted_ms); }
  var plotSet = {};
  world.plots.forEach(function (p) { p.cells.forEach(function (c) { plotSet[key(c[0] / T, c[1] / T)] = true; }); });
  function isPlot(x, y) { return plotSet[key(x, y)] || has('ground', 'farm_plot', x, y); }
  // 작물은 밭 칸 가운데에 심은 것처럼: 줄기 밑동(그림 아래 끝)이 칸 가운데에 오고, 위로는 윗칸까지 자란다
  function cropDraws(t, out) {
    Object.keys(S.crops).forEach(function (k) {
      var c = S.crops[k], stage = cropStage(c), cx = c.x * T, cy = c.y * T, base = cy + Math.floor(T / 2) + 1, id, x, y, r;
      if (stage < 3) id = art.stages[stage];
      else if (c.kind === 'wheat') { var list = art.crops.wheat; id = list[Math.floor(hash(c.x, c.y) * list.length)]; }
      else { var frs = art.crops[c.kind] || art.crops.carrot; id = frs[Math.floor(t / 700 + hash(c.x, c.y) * 4) % frs.length]; }
      r = sprites[id]; x = cx + Math.floor((T - r[2]) / 2); y = base - r[3];
      out.push({ base: base, draw: function (ctx) { paint(ctx, id, x, y); } });
    });
  }

  // ---------------------------------------------------------------- 병아리
  var SOUTH = 0, EAST = 1, NORTH = 2, WEST = 3;
  var CW = 16, CH = 14, sheet = sprites[art.chicks];
  var DIR = [[0, 1], [1, 0], [0, -1], [-1, 0]];
  function faceOf(dx, dy) { return Math.abs(dx) > Math.abs(dy) ? (dx < 0 ? WEST : EAST) : (dy < 0 ? NORTH : SOUTH); }
  function makeChick(name, isMe) {
    var p = isMe && savedSpot() || nearSpawn();
    return { name: name, me: isMe, x: p.x, y: p.y, face: SOUTH, walked: 0, path: null, speed: isMe ? 30 : 16, act: null, rest: isMe ? 0 : between(0, 4),
      seat: null, label: null, then: null, stepping: false, seed: nameSeed(name), k: null, plan: null };
  }
  // 내 병아리 자리는 브라우저에 남겨 새로고침해도 그 자리에서 다시 시작
  var SPOT_KEY = 'chickxel.village.me';
  function savedSpot() {
    try { var v = JSON.parse(localStorage.getItem(SPOT_KEY)); if (v && reachable(v[0], v[1])) return { x: v[0], y: v[1] }; } catch (e) { /* 처음 */ }
    return null;
  }
  function saveSpot() {
    var p = me.seat && me.back ? me.back : me;
    try { localStorage.setItem(SPOT_KEY, JSON.stringify([Math.round(p.x), Math.round(p.y)])); } catch (e) { /* 저장 못 하면 다음엔 입구에서 */ }
  }
  window.addEventListener('pagehide', saveSpot);
  function nearSpawn() {
    for (var k = 0; k < 60; k++) {
      var x = world.spawn[0] + between(-24, 24), y = world.spawn[1] + between(2, 26);
      if (free(x, y)) return { x: x, y: y };
    }
    return randomFreePoint();
  }
  var me = makeChick(say('play.me'), true);
  var residents = [];
  function chicks() { return [me].concat(residents); }
  function seatTaken(seat, who) { return chicks().some(function (c) { return c !== who && c.seat === seat; }); }

  // 할 일 하나: 걸어가서(approach) 그림(kind, 시간)을 보인 뒤 서버에 알린다(server) — 내 병아리만 서버, 주민은 흉내만
  var ACT_MS = { fish: [2400, 5000], net: [500, 500], plant: [900, 900], water: [1500, 1500], harvest: [600, 600], chop: [1800, 1800], gather: [1000, 1000],
    hop: [1200, 1200], sit: [6000, 12000], sleep: [8000, 16000] };
  function walkTo(c, x, y, then) {
    if (c.seat) standUp(c);
    c.act = null;
    var path = findPath(c.x, c.y, x, y);
    c.path = path && path.length > 1 ? path.slice(1) : null;
    c.then = then || null;
    if (!c.path) arrive(c);
  }
  function arrive(c) { var then = c.then; c.then = null; if (then) then(); }
  function startAct(c, kind, opts) {
    c.path = null;
    var range = ACT_MS[kind], ms = between(range[0], range[1]);
    if (c.me && (kind === 'sit' || kind === 'sleep')) ms = 1e9;
    c.act = { kind: kind, start: performance.now(), end: performance.now() + ms, opts: opts || {} };
    if (opts && opts.face !== undefined) c.face = opts.face;
    if (kind === 'sit' || kind === 'sleep') {
      c.seat = opts.spot; c.back = { x: c.x, y: c.y };
      c.x = opts.spot[0]; c.y = opts.spot[1]; c.face = SOUTH;
    }
  }
  function standUp(c) {
    if (!c.seat) return;
    var back = c.back && free(c.back.x, c.back.y) ? c.back : nearestPoint(c.seat[0], c.seat[1] + 12);
    c.seat = null; c.x = back.x; c.y = back.y; c.act = null;
  }
  function nearestPoint(x, y) { var i = nearestFree(x, y); return i < 0 ? { x: x, y: y } : { x: i % GW * G + G / 2, y: Math.floor(i / GW) * G + G / 2 }; }
  function finishAct(c) {
    var a = c.act;
    c.act = null;
    c.rest = performance.now() + (c.me ? 400 : between(1500, 4500));
    if (a.kind === 'sit' || a.kind === 'sleep') standUp(c);
    if (a.opts.done) a.opts.done();
  }

  // 서버에 행동 알리기(내 병아리): 얻은 것은 창고로, 바뀐 것은 그 자리로
  var busy = false;
  async function serverAct(body) {
    if (busy) return null;
    busy = true;
    try {
      var res = await api('/api/village/act', body);
      applyMe(res.me);
      if (res.change) applyChangeFor(body, res.change);
      (res.gained || []).forEach(function (g) { toast(say('play.got', itemName(g.item) + (g.count > 1 ? ' ×' + g.count : ''))); });
      return res;
    } catch (e) {
      toast(errorText(e));
      if (e.code === 'storage_full' || e.error === 'storage_full') storageFull = true;
      return null;
    } finally { busy = false; }
  }
  function applyChangeFor(body, change) {
    if (body.kind === 'plant' || body.kind === 'water') S.crops[key(body.x, body.y)] = change;
    else if (body.kind === 'harvest') delete S.crops[key(body.x, body.y)];
    else if (body.kind === 'chop') { if (change.state === 'gone') delete S.trees[body.tree]; else S.trees[body.tree] = change; }
    else if (body.kind === 'gather') S.bushes[body.bush] = change;
    worldChanged();
  }

  // ---------------------------------------------------------------- 누를 수 있는 것 찾기(세상 점 → 대상)
  function treeState(i) { return S.trees['m' + i]; }
  function bushLeft(i) { var b = S.bushes[i]; return b ? b.ready_ms - serverNow() : 0; }
  function targetAt(wx, wy) {
    if (dist(wx, wy, me.x, me.y - 7) < 9) return { type: 'me' };
    for (var k = 0; k < butterflies.length; k++) { var b = butterflies[k]; if (!b.gone && dist(wx, wy, b.x, b.y) < 6) return { type: 'butterfly', b: b }; }
    // 세운 것(그림 사각형 안, 앞에 그려지는 것 먼저)
    for (var i = standing.length - 1; i >= 0; i--) {
      var o = standing[i], r = sprites[spriteAt(o.id, 0)];
      if (wx < o.x || wy < o.y || wx >= o.x + r[2] || wy >= o.y + r[3]) continue;
      if (treeOfDraw[i] !== undefined) return { type: 'tree', id: 'm' + treeOfDraw[i], tree: world.trees[treeOfDraw[i]] };
      if (bushOfDraw[i] !== undefined) return { type: 'bush', id: bushOfDraw[i], bush: world.bushes[bushOfDraw[i]] };
      var spot = [].concat(world.beds.map(function (s) { return ['bed', s]; }), world.chairs.map(function (s) { return ['chair', s]; }), world.chests.map(function (s) { return ['chest', s]; }))
        .filter(function (p) { return Math.floor(p[1][0] / T) === Math.floor((o.x + r[2] / 2) / T) && Math.abs(p[1][1] - o.base) < 20; })[0];
      if (spot) return { type: spot[0], spot: spot[1] };
      var lot = world.lots.filter(function (l) { return l.sign[0] === Math.floor((o.x + r[2] / 2) / T) && l.sign[1] === Math.floor((o.base - 1) / T); })[0];
      if (lot) return { type: 'sign', lot: lot };
      break;
    }
    for (var s = 0; s < dynamicStanding.length; s++) {
      var d = dynamicStanding[s];
      if (d.tree && Math.abs(wx - (S.trees[d.tree].x * T + T / 2)) < 7 && wy < d.base && wy > d.base - 24) return { type: 'tree', id: d.tree };
    }
    var cx = Math.floor(wx / T), cy = Math.floor(wy / T);
    var jb = jobAt(cx, cy);
    if (jb) return { type: 'job', job: jb, x: cx, y: cy };
    for (var f = 0; f < world.fish.length; f++) {
      var fs = world.fish[f], tx = fs[0] + DIR[fs[2]][0] * 14, ty = fs[1] + DIR[fs[2]][1] * 14;
      if (dist(wx, wy, fs[0], fs[1]) < 10 || dist(wx, wy, tx, ty) < 12) return { type: 'fish', i: f, spot: fs };
    }
    if (isPlot(cx, cy)) return { type: 'plot', x: cx, y: cy };
    return { type: 'tile', x: cx, y: cy };
  }

  // 대상마다 이름·상태 줄과 할 수 있는 일([글, 할 것])
  function describe(t) {
    var lines = [], acts = [], now = serverNow();
    if (t.type === 'job') {
      var j = t.job;
      lines.push(jobLine(j), ownerOfJob(j));
      if (j.mine) acts.push([say('play.cancel'), function () { cancelJob(j); }]);
      return { title: say('play.blueprint') + ' · ' + say('build.' + j.kind), lines: lines, acts: acts };
    }
    function owner(x, y) {
      var l = lotAt(x, y), s = lotInfo(l);
      return !l ? say('play.public') : s && s.mine ? say('play.myLot') : s && s.owner ? say('play.lotOf', s.owner) : say('play.lotFree');
    }
    if (t.type === 'tree') {
      var st = t.id.charAt(0) === 'm' ? treeState(t.id.slice(1)) : S.trees[t.id], tx = t.tree ? t.tree[3] : st.x, ty = t.tree ? t.tree[4] : st.y;
      if (st && st.state === 'stump') return { title: say('play.stump'), lines: [owner(tx, ty)], acts: [] };
      if (st && st.state === 'sapling') return { title: say('play.tree'), lines: [say('play.sapling', duration(st.since_ms + 2 * 86400000 - now)), owner(tx, ty)], acts: [] };
      lines.push(owner(tx, ty));
      if (!othersLot(tx, ty)) acts.push([say('play.chop'), function () { doTree(t); }]);
      return { title: say('play.tree'), lines: lines, acts: acts };
    }
    if (t.type === 'bush') {
      var left = bushLeft(t.id);
      lines.push(left > 0 ? say('play.regrow', duration(left)) : '', owner(t.bush[1], t.bush[2]));
      if (left <= 0 && !othersLot(t.bush[1], t.bush[2])) acts.push([say('play.gather'), function () { doBush(t); }]);
      return { title: say('play.bush'), lines: lines.filter(Boolean), acts: acts };
    }
    if (t.type === 'plot') {
      var c = S.crops[key(t.x, t.y)], mine = !othersLot(t.x, t.y);
      if (!c) { lines.push(say('play.emptyPlot')); if (mine) acts.push([say('play.plant'), function () { doPlot(t, 'plant'); }]); }
      else {
        var stage = cropStage(c);
        lines.push(itemName(c.kind) + ' — ' + (stage === 3 ? say('play.ripe') : say('play.growing', duration(cropLeft(c)))));
        if (mine && stage === 3) acts.push([say('play.harvest'), function () { doPlot(t, 'harvest'); }]);
        if (mine && stage < 3 && c.watered_stage < stage) acts.push([say('play.water'), function () { doPlot(t, 'water'); }]);
      }
      lines.push(owner(t.x, t.y));
      return { title: say('play.emptyPlot').split(' ').pop(), lines: lines, acts: acts };
    }
    if (t.type === 'fish') return { title: say('play.fishSpot'), lines: [owner(Math.floor(t.spot[0] / T), Math.floor(t.spot[1] / T))], acts: [[say('play.fish'), function () { doFish(t); }]] };
    if (t.type === 'butterfly') return { title: itemName('butterfly_' + t.b.name), lines: [], acts: [[say('play.net'), function () { doNet(t.b); }]] };
    if (t.type === 'chest') return { title: say('play.chest'), lines: [], acts: [[say('play.open'), function () { walkTo(me, t.spot[0], t.spot[1] + 12, function () { openPanel(); }); }]] };
    if (t.type === 'bed') return { title: say('play.bed'), lines: [], acts: seatTaken(t.spot, me) ? [] : [[say('play.sleep'), function () { doSeat(t.spot, 'sleep'); }]] };
    if (t.type === 'chair') return { title: say('play.chair'), lines: [], acts: seatTaken(t.spot, me) ? [] : [[say('play.sit'), function () { doSeat(t.spot, 'sit'); }]] };
    if (t.type === 'sign') {
      var s = lotInfo(t.lot);
      lines.push(s && s.owner ? say('play.lotOf', s.owner) : say('play.lotFree'));
      if (S.me && S.me.supporter && !S.me.lot && !(s && s.owner)) acts.push([say('play.pickLot'), function () { claimLot(t.lot); }]);
      return { title: say('play.sign'), lines: lines, acts: acts };
    }
    var b = ['object', 'deco', 'ground'].map(function (layer) { return S.builds[layer + ':' + key(t.x, t.y)]; }).filter(Boolean)[0];
    return { title: b ? say('build.' + b.kind) : owner(t.x, t.y), lines: b ? [owner(t.x, t.y)] : [], acts: [] };
  }

  // ---------------------------------------------------------------- 청사진(짓기·허물기 하나에 1시간, 사람마다 차례대로)
  function jobAt(x, y) { for (var i = 0; i < S.jobs.length; i++) if (S.jobs[i].x === x && S.jobs[i].y === y) return S.jobs[i]; return null; }
  function jobLine(j) {
    var now = serverNow();
    if (now < j.start_ms) return say('play.queued', duration(j.start_ms - now));
    return say(j.op === 'remove' ? 'play.removeLeft' : 'play.buildLeft', duration(Math.max(0, j.end_ms - now)));
  }
  function ownerOfJob(j) {
    var l = lotAt(j.x, j.y), s = lotInfo(l);
    return !l ? say('play.public') : s && s.mine ? say('play.myLot') : s && s.owner ? say('play.lotOf', s.owner) : say('play.lotFree');
  }
  async function cancelJob(j) {
    try {
      var r = await api('/api/village/cancel', { id: j.id });
      S.jobs = S.jobs.filter(function (q) { return q.id !== j.id; });
      applyMe(r.me);
    } catch (e) { toast(errorText(e)); }
  }
  // 그 짓는 것의 그림 하나(이어 붙는 바닥 종류는 그림 대신 칸만 칠함)
  function jobTile(kind) {
    var a = world.builds[kind];
    if (!a || a.type === 'corner') return null;
    return a.type === 'edge' ? a.tiles[0] : a.tile;
  }
  var blueCache = {};
  function blueSprite(id) {
    if (blueCache[id]) return blueCache[id];
    var r = sprites[id], c = document.createElement('canvas');
    c.width = r[2]; c.height = r[3];
    var g = c.getContext('2d');
    g.drawImage(atlas, r[0], r[1], r[2], r[3], 0, 0, r[2], r[3]);
    g.globalCompositeOperation = 'source-atop';
    g.fillStyle = 'rgba(90,170,255,0.8)';
    g.fillRect(0, 0, r[2], r[3]);
    return (blueCache[id] = c);
  }
  function drawJobs(ctx) {
    var now = serverNow(), lw = 1 / cam.z;
    S.jobs.forEach(function (j) {
      var x = j.x * T, y = j.y * T, tile = jobTile(j.kind);
      // 파란 모눈 바탕 + 점선 테두리, 지을 것은 파랗게 비친 그림, 허물 것은 X
      ctx.fillStyle = 'rgba(60,140,255,0.28)'; ctx.fillRect(x, y, T, T);
      ctx.fillStyle = 'rgba(200,230,255,0.35)';
      for (var k = 4; k < T; k += 4) { ctx.fillRect(x + k, y, lw, T); ctx.fillRect(x, y + k, T, lw); }
      if (j.op === 'build' && tile) { ctx.globalAlpha = 0.7; ctx.drawImage(blueSprite(tile[0]), x + tile[1], y + tile[2]); ctx.globalAlpha = 1; }
      ctx.strokeStyle = 'rgba(200,230,255,0.95)'; ctx.lineWidth = lw * 1.5; ctx.setLineDash([2, 2]);
      ctx.strokeRect(x + lw, y + lw, T - 2 * lw, T - 2 * lw);
      ctx.setLineDash([]);
      if (j.op === 'remove') { ctx.beginPath(); ctx.moveTo(x + 3, y + 3); ctx.lineTo(x + T - 3, y + T - 3); ctx.moveTo(x + T - 3, y + 3); ctx.lineTo(x + 3, y + T - 3); ctx.stroke(); }
      if (now >= j.start_ms) {
        var p = Math.max(0, Math.min(1, (now - j.start_ms) / (j.end_ms - j.start_ms)));
        ctx.fillStyle = 'rgba(10,20,40,0.75)'; ctx.fillRect(x + 1, y + T - 3, T - 2, 2);
        ctx.fillStyle = '#8fd0ff'; ctx.fillRect(x + 1, y + T - 3, (T - 2) * p, 2);
      }
    });
  }

  // 대상으로 가서 하기
  function doTree(t) {
    var st = t.tree ? null : S.trees[t.id], cx = t.tree ? t.tree[1] : st.x * T + T / 2, base = t.tree ? t.tree[2] : st.y * T + T - 2;
    walkTo(me, cx + (me.x < cx ? -8 : 8), base + 2, function () {
      startAct(me, 'chop', { face: me.x < cx ? EAST : WEST, done: function () { serverAct({ kind: 'chop', tree: t.id }); } });
    });
  }
  function doBush(t) {
    var cx = t.bush[1] * T + T / 2, cy = t.bush[2] * T + T;
    walkTo(me, cx, cy + 4, function () { startAct(me, 'gather', { face: NORTH, done: function () { serverAct({ kind: 'gather', bush: t.id }); } }); });
  }
  function doPlot(t, kind) {
    walkTo(me, t.x * T + T / 2, t.y * T + T / 2 + 6, function () {
      startAct(me, kind, { face: NORTH, done: function () { serverAct({ kind: kind, x: t.x, y: t.y }); } });
    });
  }
  function doFish(t) {
    walkTo(me, t.spot[0], t.spot[1], function () {
      startAct(me, 'fish', { face: t.spot[2], spot: t.spot, done: function () { serverAct({ kind: 'fish', spot: t.i }).then(function (r) { if (r) me.splash = { at: performance.now(), x: t.spot[0] + DIR[t.spot[2]][0] * 14, y: t.spot[1] + DIR[t.spot[2]][1] * 14 }; }); } });
    });
  }
  function doNet(b) {
    walkTo(me, b.x, b.y + 10, function () {
      startAct(me, 'net', { face: faceOf(b.x - me.x, b.y + 6 - me.y), done: function () {
        if (b.gone || dist(me.x, me.y - 6, b.x, b.y) > 32) { toast(say('play.missed')); return; }
        b.gone = performance.now() + 20000;
        serverAct({ kind: 'butterfly', color: b.name });
      } });
    });
  }
  function doSeat(spot, kind) { walkTo(me, spot[0], spot[1] + (kind === 'sleep' ? 14 : 10), function () { if (!seatTaken(spot, me)) startAct(me, kind, { spot: spot }); }); }
  async function claimLot(lot) {
    try { await api('/api/me/village/lot', { lot: lot.id }); await refresh(); toast(say('play.myLot')); }
    catch (e) { toast(errorText(e)); }
  }

  // ---------------------------------------------------------------- 알아서 할 일(내 병아리를 누른 메뉴에서 고름)
  // 알아서 할 일(서버에 저장 — 후원자만 쉬기 말고 고를 수 있고, 자리를 비운 동안에도 서버가 창고가 찰 때까지 대신 함)
  var task = 'none';
  function nearest(list, f) { var best = null, bd = 1e9; list.forEach(function (x) { var p = f(x); if (!p) return; var d = dist(me.x, me.y, p[0], p[1]); if (d < bd) { bd = d; best = x; } }); return best; }
  function runTask() {
    if (!S.me) return false;
    var now = serverNow();
    if (task === 'fish' && world.fish.length) { var i = Math.floor(Math.random() * world.fish.length); doFish({ i: i, spot: world.fish[i] }); return true; }
    if (task === 'wood') {
      var tr = nearest(world.trees.map(function (t, k) { return k; }), function (k) {
        var st = treeState(k), t = world.trees[k];
        return st && st.state !== 'tree' || othersLot(t[3], t[4]) ? null : [t[1], t[2]];
      });
      if (tr !== null) { doTree({ id: 'm' + tr, tree: world.trees[tr] }); return true; }
    }
    if (task === 'gather') {
      var bu = nearest(world.bushes.map(function (b, k) { return k; }), function (k) { var b = world.bushes[k]; return bushLeft(k) > 0 || othersLot(b[1], b[2]) ? null : [b[1] * T + 8, b[2] * T + 8]; });
      if (bu !== null) { doBush({ id: bu, bush: world.bushes[bu] }); return true; }
    }
    if (task === 'farm') {
      var cells = Object.keys(plotSet).map(function (k) { var p = k.split(','); return [+p[0], +p[1]]; })
        .concat(Object.keys(S.builds).filter(function (k) { return S.builds[k].kind === 'farm_plot' && S.builds[k].mine; }).map(function (k) { return [S.builds[k].x, S.builds[k].y]; }))
        .filter(function (p) { return !othersLot(p[0], p[1]); });
      function want(p) { var c = S.crops[key(p[0], p[1])]; if (!c) return 'plant'; var s = cropStage(c); return s === 3 ? 'harvest' : c.watered_stage < s ? 'water' : null; }
      var ripe = cells.filter(function (p) { return want(p) === 'harvest'; }), todo = ripe.length ? ripe : cells.filter(function (p) { return want(p); });
      var cell = nearest(todo, function (p) { return [p[0] * T + 8, p[1] * T + 8]; });
      if (cell) { doPlot({ x: cell[0], y: cell[1] }, want(cell)); return true; }
    }
    return false;
  }

  // 주민(공개 후원자): 이름과 서버 시각만으로 정해지는 일정 — 새로고침해도, 다른 사람 화면에서도 같은 자리에 있다.
  // SLOT마다 앞 칸의 목적지에서 새 목적지로 걸어가(늦으면 빨리 걸음) 앉기·자기·낚시·뛰기·서 있기를 한다. 동네(home)는 한 시간마다 바뀐다.
  var SLOT = 30000;
  function nameSeed(name) { var h = 2166136261; for (var i = 0; i < name.length; i++) h = Math.imul(h ^ name.charCodeAt(i), 16777619); return h >>> 0; }
  function seeded(seed) {
    var s = seed >>> 0;
    return function () { s = (s + 0x6D2B79F5) | 0; var t = Math.imul(s ^ (s >>> 15), 1 | s); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  }
  function seededPoint(rand, x, y, rad) {
    for (var k = 0; k < 60; k++) {
      var px = rad ? x + (rand() * 2 - 1) * rad : 8 + rand() * (WW - 16), py = rad ? y + (rand() * 2 - 1) * rad : 8 + rand() * (WH - 16);
      if (reachable(px, py)) return { x: Math.round(px), y: Math.round(py) };
    }
    return { x: world.spawn[0], y: world.spawn[1] };
  }
  function homeOf(c, hour) { return seededPoint(seeded(c.seed ^ Math.imul(hour + 7, 0x9E3779B1)), 0, 0, 0); }
  function planOf(c, k) {
    var r = seeded(c.seed ^ Math.imul(k, 0x85EBCA6B)), roll = r();
    var near = function (list, dy) { var s = list[Math.floor(r() * list.length)]; return s && reachable(s[0], s[1] + dy) ? s : null; };
    var s;
    if (roll < 0.08 && (s = near(world.fish, 0))) return { x: s[0], y: s[1], kind: 'fish', spot: s };
    if (roll < 0.16 && (s = near(world.chairs, 10))) return { x: s[0], y: s[1] + 10, kind: 'sit', spot: s };
    if (roll < 0.2 && (s = near(world.beds, 14))) return { x: s[0], y: s[1] + 14, kind: 'sleep', spot: s };
    var home = homeOf(c, Math.floor(k * SLOT / 3600000)), p = seededPoint(r, home.x, home.y, 90);
    return { x: p.x, y: p.y, kind: r() < 0.35 ? 'hop' : 'idle' };
  }
  function perfAt(ms) { return performance.now() - (serverNow() - ms); }
  function residentAt(c) {
    var st = serverNow(), k = Math.floor(st / SLOT);
    if (c.k !== k) {
      var from = planOf(c, k - 1), to = planOf(c, k), pts = findPath(from.x, from.y, to.x, to.y) || [];
      pts = [{ x: from.x, y: from.y }].concat(pts, [{ x: to.x, y: to.y }]);
      var cum = [0];
      for (var i = 1; i < pts.length; i++) cum.push(cum[i - 1] + dist(pts[i - 1].x, pts[i - 1].y, pts[i].x, pts[i].y));
      var len = cum[cum.length - 1];
      c.k = k; c.plan = { to: to, pts: pts, cum: cum, len: len, speed: Math.max(16, len / (SLOT * 0.6 / 1000)) };
      if (c.seat) { c.seat = null; } c.act = null;
    }
    var pl = c.plan, start = k * SLOT, d = (st - start) / 1000 * pl.speed;
    if (d < pl.len) {
      var j = 1; while (j < pl.cum.length - 1 && pl.cum[j] < d) j++;
      var a = pl.pts[j - 1], b = pl.pts[j], seg = pl.cum[j] - pl.cum[j - 1], f = seg > 0 ? (d - pl.cum[j - 1]) / seg : 1;
      c.x = a.x + (b.x - a.x) * f; c.y = a.y + (b.y - a.y) * f;
      if (seg > 0) c.face = faceOf(b.x - a.x, b.y - a.y);
      c.walked = d; c.stepping = true; c.seat = null; c.act = null;
      return;
    }
    var to2 = pl.to, arrived = start + pl.len / pl.speed * 1000, end = start + SLOT;
    c.x = to2.x; c.y = to2.y;
    if (to2.kind === 'sit' || to2.kind === 'sleep') {
      if (!c.seat && !seatTaken(to2.spot, c)) { c.seat = to2.spot; c.back = { x: to2.x, y: to2.y }; c.act = { kind: to2.kind, start: perfAt(arrived), end: perfAt(end) + 1e9, opts: { spot: to2.spot } }; }
      if (c.seat) { c.x = c.seat[0]; c.y = c.seat[1]; c.face = SOUTH; }
    } else if (to2.kind === 'fish') {
      c.face = to2.spot[2];
      if (!c.act) c.act = { kind: 'fish', start: perfAt(arrived), end: perfAt(end) + 1e9, opts: { spot: to2.spot } };
    } else if (to2.kind === 'hop' && st < arrived + 1200) {
      if (!c.act) c.act = { kind: 'hop', start: perfAt(arrived), end: perfAt(arrived + 1200), opts: {} };
    } else c.act = null;
  }
  // 내 병아리(창고가 꽉 차 알아서 할 일을 못 할 때): 마을을 걷고, 앉고, 뛰어놀기
  function residentTurn(c) {
    var r = Math.random();
    if (r < 0.15 && world.chairs.length) { var ch = pick(world.chairs); walkTo(c, ch[0], ch[1] + 10, function () { if (!seatTaken(ch, c)) startAct(c, 'sit', { spot: ch }); }); }
    else if (r < 0.75) { var p = randomFreePoint(); walkTo(c, p.x, p.y, Math.random() < 0.3 ? function () { startAct(c, 'hop'); } : null); }
    else startAct(c, 'hop');
  }

  function update(c, now, dt) {
    c.stepping = false;
    if (!c.me) { residentAt(c); return; }
    if (keysMove(c, dt)) return;
    if (c.act) { if (now >= c.act.end) finishAct(c); return; }
    if (c.path) {
      var target = c.path[0], dx = target.x - c.x, dy = target.y - c.y, d = Math.hypot(dx, dy), stepLen = c.speed * dt;
      if (d > 0.01) c.face = faceOf(dx, dy);
      if (d <= stepLen) {
        c.x = target.x; c.y = target.y; c.walked += d;
        c.path.shift();
        if (!c.path.length) { c.path = null; arrive(c); }
      } else { c.x += dx / d * stepLen; c.y += dy / d * stepLen; c.walked += stepLen; }
      return;
    }
    if (now < c.rest) return;
    if (task !== 'none' && storageFull) { residentTurn(c); return; }
    if (task !== 'none' && !busy && runTask()) return;
    c.rest = now + 3000;
  }

  // ---------------------------------------------------------------- 그리기
  var ghostCanvas = document.createElement('canvas'); ghostCanvas.width = CW; ghostCanvas.height = CH;
  function drawChick(ctx, c, t) {
    var x = c.x, y = c.y, lying = c.seat && c.act && c.act.kind === 'sleep', sitting = c.seat && !lying;
    var hop = c.act && c.act.kind === 'hop' ? Math.abs(Math.sin((t - c.act.start) / 1000 * Math.PI * 3)) * 4 : 0;
    // 게스트의 내 병아리: 유령처럼 반투명·푸르스름하게 둥둥 떠다닌다(다리 안 움직임, 그림자 옅게)
    var ghost = c.me && S.me && S.me.actor === 'g';
    var float = ghost ? 3 + Math.sin(t / 450) * 1.5 : 0;
    if (!c.seat) {
      ctx.fillStyle = ghost ? 'rgba(12,28,8,0.18)' : 'rgba(12,28,8,0.4)';
      ctx.fillRect(x - 5, y - 1, 10, 2);
      ctx.fillRect(x - 4, y, 8, 1);
    }
    var pose = ghost ? 0 : c.path || c.stepping ? 1 + Math.floor(c.walked / 2) % 4 : (t + (c.me ? 0 : hash(c.x | 0, 3) * 3000)) % 3400 < 120 || lying ? 5 : 0;
    var sy = y - CH - hop - float - (sitting ? 3 : 0) - (lying ? 4 : 0);
    if (ghost) {
      var g = ghostCanvas.getContext('2d');
      g.globalCompositeOperation = 'copy';
      g.drawImage(atlas, sheet[0] + pose * CW, sheet[1] + c.face * CH, CW, CH, 0, 0, CW, CH);
      g.globalCompositeOperation = 'source-atop';
      g.fillStyle = 'rgba(215,235,255,0.4)';
      g.fillRect(0, 0, CW, CH);
      ctx.globalAlpha = 0.68 + Math.sin(t / 700) * 0.08;
      ctx.drawImage(ghostCanvas, Math.round(x - CW / 2), Math.round(sy));
      ctx.globalAlpha = 1;
    } else ctx.drawImage(atlas, sheet[0] + pose * CW, sheet[1] + c.face * CH, CW, CH, x - CW / 2, sy, CW, CH);
    if (lying && c.seat[3] >= 0 && c.seat[4] >= 0) {
      var bed = standing[c.seat[3]], br = sprites[spriteAt(bed.id, 0)], row = c.seat[4];
      ctx.drawImage(atlas, br[0], br[1] + row, br[2], br[3] - row, bed.x, bed.y + row, br[2], br[3] - row);
    }
    var a = c.act;
    if (!a) return;
    var p = (t - a.start) / (a.end - a.start);
    if (a.kind === 'water') {
      var wx = x + (c.face === WEST ? -12 : 4), wy = y - 8;
      paint(ctx, art.can, wx, wy);
      ctx.fillStyle = '#bfe6ff';
      var ds = Math.floor(t / 120) % 4;
      ctx.fillRect(wx + (c.face === WEST ? -1 : 8), wy + 3 + ds, 1, 1);
      ctx.fillRect(wx + (c.face === WEST ? 0 : 9), wy + 3 + (ds + 2) % 4, 1, 1);
    } else if (a.kind === 'fish' && a.opts.spot) {
      var d = DIR[a.opts.spot[2]], tipX = x + d[0] * 8, tipY = y - 10 + d[1] * 2;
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
    } else if (a.kind === 'chop') {
      // 도끼: 손잡이 + 날, 장마다 위아래로
      var up = Math.floor(t / 220) % 2, ax = x + (c.face === WEST ? -7 : 5), ay = y - 9 + up * 3;
      ctx.fillStyle = '#8a5a32'; line(ctx, x + (c.face === WEST ? -2 : 2), y - 5, ax, ay);
      ctx.fillStyle = '#c8ced6'; ctx.fillRect(ax - 1, ay - 2, 3, 3);
    } else if (a.kind === 'plant' || a.kind === 'harvest' || a.kind === 'gather') {
      ctx.fillStyle = a.kind === 'gather' ? '#c8364a' : '#6e4126';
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
  // 아이템 그림(창고 칸): 그림이 있으면 그 그림, 없으면 간단한 픽셀 그림
  function itemIcon(id) {
    var c = canvas(20, 20), g = c.getContext('2d');
    g.imageSmoothingEnabled = false;
    function sprite(sid) { var r = sprites[sid]; var s = Math.min(1, 18 / Math.max(r[2], r[3])); g.drawImage(atlas, r[0], r[1], r[2], r[3], Math.round((20 - r[2] * s) / 2), Math.round((20 - r[3] * s) / 2), r[2] * s, r[3] * s); }
    var crop = art.crops[id], fishIndex = ['fish_carp', 'fish_goldfish', 'fish_sweetfish'].indexOf(id), b = BUTTERFLY.filter(function (x) { return 'butterfly_' + x[0] === id; })[0];
    var buildPic = world.builds[id] && (world.builds[id].tile || world.builds[id].tiles && world.builds[id].tiles[15] || world.builds[id].tiles && world.builds[id].tiles[0]);
    if (crop) sprite(crop[0]);
    else if (fishIndex >= 0) sprite(art.fish[fishIndex]);
    else if (b) { g.fillStyle = '#1c2a14'; g.fillRect(9, 7, 2, 6); g.fillStyle = b[1]; g.fillRect(4, 5, 5, 5); g.fillRect(11, 5, 5, 5); g.fillRect(5, 11, 4, 3); g.fillRect(11, 11, 4, 3); }
    else if (id === 'wood') { g.fillStyle = '#6e4126'; g.fillRect(3, 7, 14, 6); g.fillStyle = '#a5683b'; g.fillRect(3, 7, 14, 2); g.fillStyle = '#e0b880'; g.fillRect(14, 8, 3, 4); }
    else if (id === 'stone') { g.fillStyle = '#6b7280'; g.fillRect(4, 7, 12, 8); g.fillStyle = '#9aa3ad'; g.fillRect(5, 6, 8, 4); }
    else if (id === 'berry') { g.fillStyle = '#c8364a'; [[5, 7], [10, 6], [8, 11], [13, 10]].forEach(function (p) { g.fillRect(p[0], p[1], 3, 3); }); }
    else if (buildPic) sprite(buildPic[0]);
    return c;
  }

  // ---------------------------------------------------------------- 카메라·화면
  var namesHost = document.getElementById('world-names');
  var sctx = screen.getContext('2d');
  var cam = { x: me.x, y: me.y, z: 4 }, goal = null, follow = 'me', followZoom = null;
  var vw = 0, vh = 0, dpr = 1, offX = 0, offY = 0;
  var still = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var last = 0;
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
  function fit() { follow = null; goal = { x: WW / 2, y: WH / 2, z: fitZoom() }; markActive(); }
  function zoomAt(factor, sx, sy) {
    var wx = cam.x + (sx - vw / 2) / cam.z, wy = cam.y + (sy - vh / 2) / cam.z;
    cam.z = Math.min(8, Math.max(minZoom(), cam.z * factor));
    if (follow === null) { cam.x = wx - (sx - vw / 2) / cam.z; cam.y = wy - (sy - vh / 2) / cam.z; }
    goal = null; followZoom = null;
    clamp();
  }
  function toWorld(clientX, clientY) { return { x: cam.x + (clientX - offX - vw / 2) / cam.z, y: cam.y + (clientY - offY - vh / 2) / cam.z }; }
  function toScreen(wx, wy) { return { x: (wx - cam.x) * cam.z + vw / 2, y: (wy - cam.y) * cam.z + vh / 2 }; }

  // ---------------------------------------------------------------- 누르기·끌기: 마우스는 끌면 화면 옮기기, 손가락은 끌면 조이스틱, 조금도 안 끌고 떼면 누르기
  var pointers = new Map(), pinch = 0, tap = null, stick = null;
  var joystick = document.getElementById('play-joystick'), knob = joystick.firstElementChild;
  // PC 우클릭: 내 병아리가 그곳으로 걸어간다(알아서 할 일은 잠깐 쉬었다가 다시)
  screen.addEventListener('contextmenu', function (e) { e.preventDefault(); });
  screen.addEventListener('pointerdown', function (e) {
    if (e.pointerType === 'mouse' && e.button === 2) {
      var w = toWorld(e.clientX, e.clientY);
      closeInfo(); closePanel();
      lastInput = performance.now(); follow = 'me'; markActive();
      me.rest = performance.now() + MANUAL_PAUSE;
      walkTo(me, w.x, w.y, function () { me.rest = performance.now() + MANUAL_PAUSE; });
      return;
    }
    screen.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    tap = pointers.size === 1 ? { x: e.clientX, y: e.clientY, at: e.timeStamp, touch: e.pointerType !== 'mouse' } : null;
    if (pointers.size === 2) { stopStick(); var p = Array.from(pointers.values()); pinch = Math.hypot(p[0].x - p[1].x, p[0].y - p[1].y); }
  });
  screen.addEventListener('pointermove', function (e) {
    var prev = pointers.get(e.pointerId);
    if (buildMode && e.pointerType === 'mouse') hover = toWorld(e.clientX, e.clientY);
    if (!prev) return;
    if (tap && Math.hypot(e.clientX - tap.x, e.clientY - tap.y) > 8) {
      if (tap.touch && pointers.size === 1 && !buildMode) startStick(tap.x, tap.y);
      tap = null;
    }
    if (stick) moveStick(e.clientX, e.clientY);
    else if (pointers.size === 1 && !tap && (e.pointerType === 'mouse' || buildMode)) {
      screen.classList.add('dragging');
      follow = null; goal = null; markActive();
      cam.x -= (e.clientX - prev.x) / cam.z; cam.y -= (e.clientY - prev.y) / cam.z;
      clamp();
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
    if (pointers.size === 0) { screen.classList.remove('dragging'); stopStick(); }
    if (tap && e.type === 'pointerup' && e.timeStamp - tap.at < 600) {
      var w = toWorld(e.clientX, e.clientY);
      lastInput = performance.now();
      // 내 병아리 창이 떠 있으면 바깥(마을)을 누를 때 닫기만 한다
      if (!panel.hidden) closePanel();
      else if (buildMode) buildAt(w); else pressed(w, e.clientX, e.clientY);
    }
    tap = null;
  }
  screen.addEventListener('pointerup', release);
  screen.addEventListener('pointercancel', release);
  screen.addEventListener('wheel', function (e) { e.preventDefault(); zoomAt(Math.pow(1.0015, -e.deltaY), e.clientX - offX, e.clientY - offY); }, { passive: false });
  document.getElementById('zoom-in').addEventListener('click', function () { zoomAt(1.4, vw / 2, vh / 2); });
  document.getElementById('zoom-out').addEventListener('click', function () { zoomAt(1 / 1.4, vw / 2, vh / 2); });
  document.getElementById('zoom-fit').addEventListener('click', fit);
  function startStick(x, y) { stick = { x: x, y: y, dx: 0, dy: 0 }; joystick.hidden = false; joystick.style.transform = 'translate(' + (x - offX) + 'px,' + (y - offY) + 'px)'; knob.style.transform = ''; follow = 'me'; }
  function moveStick(x, y) {
    var dx = x - stick.x, dy = y - stick.y, len = Math.hypot(dx, dy), max = 40;
    if (len > max) { dx = dx / len * max; dy = dy / len * max; }
    stick.dx = dx / max; stick.dy = dy / max;
    knob.style.transform = 'translate(' + dx + 'px,' + dy + 'px)';
    lastInput = performance.now();
  }
  function stopStick() { stick = null; joystick.hidden = true; }

  // 키보드: 방향키·WASD로 걷기(벽을 따라 미끄러짐). 입력 칸·창이 열렸을 때는 쓰지 않는다
  // 직접 움직인 뒤(키·조이스틱·우클릭) 이만큼 지나야 알아서 할 일을 다시 한다
  var held = {}, lastInput = 0, MANUAL_PAUSE = 8000;
  function typing(e) { return e.target && (e.target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName)); }
  var KEY = { ArrowLeft: 'l', a: 'l', A: 'l', ArrowRight: 'r', d: 'r', D: 'r', ArrowUp: 'u', w: 'u', W: 'u', ArrowDown: 'd', s: 'd', S: 'd' };
  window.addEventListener('keydown', function (e) {
    if (typing(e) || document.querySelector('dialog[open]')) return;
    if (e.key === 'Escape') { closeInfo(); closePanel(); setBuild(null); return; }
    if (KEY[e.key]) { held[KEY[e.key]] = true; lastInput = performance.now(); follow = 'me'; markActive(); e.preventDefault(); }
  });
  window.addEventListener('keyup', function (e) { if (KEY[e.key]) held[KEY[e.key]] = false; });
  window.addEventListener('blur', function () { held = {}; });
  function keysMove(c, dt) {
    var dx = (held.r ? 1 : 0) - (held.l ? 1 : 0), dy = (held.d ? 1 : 0) - (held.u ? 1 : 0);
    if (stick && (Math.abs(stick.dx) > 0.15 || Math.abs(stick.dy) > 0.15)) { dx = stick.dx; dy = stick.dy; }
    if (!dx && !dy) return false;
    if (c.seat) standUp(c);
    c.act = null; c.path = null; c.then = null; c.rest = performance.now() + MANUAL_PAUSE;
    var len = Math.hypot(dx, dy), s = c.speed * 1.15 * dt * Math.min(1, len);
    var nx = c.x + dx / len * s, ny = c.y + dy / len * s, ox = c.x, oy = c.y;
    if (free(nx, c.y)) { c.walked += Math.abs(nx - c.x); c.x = nx; }
    if (free(c.x, ny)) { c.walked += Math.abs(ny - c.y); c.y = ny; }
    c.stepping = c.x !== ox || c.y !== oy;
    c.face = faceOf(dx, dy);
    return true;
  }

  // ---------------------------------------------------------------- 누른 것 보기(이름·상태·할 수 있는 일)
  var info = document.getElementById('play-info'), infoTarget = null, infoAt = null;
  function pressed(w, sx, sy) {
    var t = targetAt(w.x, w.y);
    if (t.type === 'me') { closeInfo(); openPanel(); return; }
    showInfo(t, w);
  }
  // 누른 타일에 네모를 두르고, 설명은 그 타일 위 가운데에 붙인다
  function showInfo(t, w) {
    infoTarget = t;
    infoAt = { x: Math.floor(w.x / T), y: Math.floor(w.y / T) };
    renderInfo();
    info.hidden = false;
  }
  function renderInfo() {
    if (!infoTarget) return;
    var d = describe(infoTarget);
    info.textContent = '';
    info.appendChild(el('strong', '', d.title));
    d.lines.forEach(function (l) { info.appendChild(el('p', '', l)); });
    if (d.acts.length) {
      var row = el('div', 'play-info-acts');
      d.acts.forEach(function (a) {
        var b = el('button', '', a[0]);
        b.type = 'button';
        b.addEventListener('click', function () { closeInfo(); lastInput = performance.now(); follow = 'me'; a[1](); });
        row.appendChild(b);
      });
      info.appendChild(row);
    }
  }
  function closeInfo() { info.hidden = true; infoTarget = null; }

  // ---------------------------------------------------------------- 내 병아리 창: 창고·코인·팔기·상점·알아서 할 일·짓기
  var panel = document.getElementById('play-panel'), panelTab = 'storage';
  // 카드의 "내 병아리" 단추·마을에서 내 병아리를 누르면 화면 가운데에 크게 뜬다(Esc·닫기·바깥 누르기로 닫음)
  function openPanel(tab) { panelTab = tab || 'storage'; panel.hidden = false; closeInfo(); renderPanel(); }
  document.getElementById('play-open').addEventListener('click', function () { openPanel(); });
  function closePanel() { panel.hidden = true; }
  function renderPanel() {
    if (panel.hidden) return;
    panel.textContent = '';
    var head = el('div', 'play-panel-head');
    head.appendChild(el('strong', '', panel.dataset.title || say('play.me')));
    var close = el('button', 'play-panel-close', say('play.close'));
    close.type = 'button'; close.addEventListener('click', closePanel);
    head.appendChild(close);
    panel.appendChild(head);
    var tabs = el('div', 'play-tabs');
    [['storage', 'play.storage'], ['shop', 'play.shop'], ['task', 'play.task'], ['build', 'play.build']].forEach(function (p) {
      var b = el('button', '', say(p[1]));
      b.type = 'button'; b.setAttribute('aria-pressed', String(panelTab === p[0]));
      b.addEventListener('click', function () { panelTab = p[0]; renderPanel(); });
      tabs.appendChild(b);
    });
    panel.appendChild(tabs);
    if (!S.me) { panel.appendChild(el('p', 'play-note', say('play.offline'))); return; }
    var body = el('div', 'play-panel-body');
    panel.appendChild(body);
    if (panelTab === 'storage') {
      body.appendChild(el('p', 'play-coins', say('play.coins') + ' ' + S.me.coins));
      var grid = el('div', 'play-slots');
      S.me.slots.forEach(function (s) {
        var cell = el('div', 'play-slot' + (s ? '' : ' empty'));
        if (s) { cell.appendChild(itemIcon(s.item)); cell.appendChild(el('span', 'play-count', String(s.count))); cell.title = itemName(s.item) + ' ×' + s.count; }
        else cell.title = say('play.emptySlot');
        grid.appendChild(cell);
      });
      body.appendChild(grid);
      var sell = el('button', 'play-primary', say('play.sell'));
      sell.type = 'button';
      sell.disabled = S.me.sold_today || !S.me.slots.some(Boolean);
      sell.addEventListener('click', async function () {
        try { var r = await api('/api/village/sell', {}); applyMe(r.me); toast(say('play.sold', r.earned)); } catch (e) { toast(errorText(e)); }
      });
      body.appendChild(sell);
      if (S.me.sold_today) body.appendChild(el('p', 'play-note', say('play.soldToday')));
      // 후원 인증·꾸미기(예전 "내 병아리" 창)
      var support = el('button', 'play-support', panel.dataset.support || '');
      support.type = 'button';
      support.addEventListener('click', function () { closePanel(); document.getElementById('my-chick-open').click(); });
      body.appendChild(support);
    } else if (panelTab === 'shop') {
      body.appendChild(el('p', 'play-coins', say('play.coins') + ' ' + S.me.coins));
      var list = S.catalog.shop.map(function (s) { return { id: s.id, price: s.price, name: itemName(s.id) }; });
      if (S.me.slot_count < 12) list.push({ id: 'slot', price: S.catalog.slot_price !== undefined ? S.catalog.slot_price : 300 * Math.pow(2, S.me.slot_count - 4), name: say('play.slot') });
      list.forEach(function (s) {
        var row = el('div', 'play-row');
        if (s.id !== 'slot') row.appendChild(itemIcon(s.id));
        row.appendChild(el('span', 'play-row-name', s.name));
        row.appendChild(el('span', 'play-row-price', say('play.price', s.price)));
        var b = el('button', '', say('play.buy'));
        b.type = 'button'; b.disabled = S.me.coins < s.price;
        b.addEventListener('click', async function () { try { var r = await api('/api/village/buy', { item: s.id }); applyMe(r.me); } catch (e) { toast(errorText(e)); } });
        row.appendChild(b);
        body.appendChild(row);
      });
    } else if (panelTab === 'task') {
      var resident = !!S.me.supporter;
      ['none', 'fish', 'farm', 'wood', 'gather'].forEach(function (k) {
        var b = el('button', 'play-task', say('task.' + k));
        b.type = 'button'; b.setAttribute('aria-pressed', String(task === k));
        b.disabled = k !== 'none' && !resident;
        b.addEventListener('click', async function () {
          try { var r = await api('/api/village/task', { task: k }); applyMe(r.me); me.rest = 0; }
          catch (e) { toast(errorText(e)); }
        });
        body.appendChild(b);
        if (k === 'none' && !resident) body.appendChild(el('p', 'play-note', say('play.residentsOnly')));
      });
      if (resident && storageFull && task !== 'none') body.appendChild(el('p', 'play-note', say('play.full')));
    } else {
      var note = buildNote();
      if (note) body.appendChild(el('p', 'play-note', note));
      if (S.me.actor !== 'g' && !S.me.supporter) body.appendChild(el('p', 'play-note', say('play.leaveNote')));
      S.catalog.builds.forEach(function (b) {
        var row = el('div', 'play-row');
        row.appendChild(itemIcon(b.id));
        row.appendChild(el('span', 'play-row-name', say('build.' + b.id)));
        var costText = Object.keys(b.cost || {}).map(function (k) { return itemName(k) + ' ' + b.cost[k]; }).join(', ');
        row.appendChild(el('span', 'play-row-price', costText));
        var btn = el('button', '', say('play.build'));
        btn.type = 'button'; btn.disabled = !canBuild(b);
        btn.addEventListener('click', function () { setBuild(b.id); closePanel(); });
        row.appendChild(btn);
        body.appendChild(row);
      });
      var rm = el('button', '', say('play.remove'));
      rm.type = 'button'; rm.disabled = S.me.actor === 'g';
      rm.addEventListener('click', function () { setBuild('remove'); closePanel(); });
      body.appendChild(rm);
    }
  }
  function buildNote() {
    if (S.me.actor === 'g') return say('play.guestBuild');
    if (!S.me.supporter) return say('play.lotOnly');
    if (!S.me.lot) return say('play.noLot');
    return '';
  }
  function canBuild(b) {
    if (S.me.actor === 'g') return false;
    if (b.where === 'anywhere') return true;
    return !!(S.me.supporter && S.me.lot);
  }

  // 짓기 모드: 고른 것을 누르는 칸에(허물기면 그 칸 맨 위 것을 허묾), 아래 막대에 고른 것과 끝내기
  var buildMode = null, hover = null, buildBar = document.getElementById('play-build-bar');
  function setBuild(kind) {
    buildMode = kind;
    buildBar.hidden = !kind;
    buildBar.textContent = '';
    if (!kind) return;
    buildBar.appendChild(el('span', '', kind === 'remove' ? say('play.remove') : say('build.' + kind)));
    var done = el('button', '', say('play.close'));
    done.type = 'button'; done.addEventListener('click', function () { setBuild(null); });
    buildBar.appendChild(done);
  }
  // 누르면 바로 지어지지 않고 청사진이 놓인다(하나에 1시간, 내 차례대로). 허물기 모드에서 내 청사진을 누르면 취소
  async function buildAt(w) {
    var x = Math.floor(w.x / T), y = Math.floor(w.y / T);
    try {
      var mine = jobAt(x, y);
      if (buildMode === 'remove') {
        if (mine && mine.mine) { await cancelJob(mine); return; }
        var top = ['object', 'deco', 'ground'].filter(function (l) { return S.builds[l + ':' + key(x, y)]; })[0];
        if (!top) return;
        var r = await api('/api/village/remove', { x: x, y: y, layer: top });
        if (r.job) S.jobs.push(Object.assign({ mine: true }, r.job));
        applyMe(r.me);
        toast(say('play.removing'));
      } else {
        var res = await api('/api/village/build', { x: x, y: y, kind: buildMode });
        if (res.job) S.jobs.push(Object.assign({ mine: true }, res.job));
        applyMe(res.me);
        toast(say('play.placed'));
      }
    } catch (e) { toast(errorText(e)); }
  }

  // ---------------------------------------------------------------- 알림
  var toastEl = document.getElementById('play-toast'), toastTimer = 0;
  function toast(text) {
    toastEl.textContent = text; toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { toastEl.hidden = true; }, 2800);
  }

  // ---------------------------------------------------------------- 주민 목록(접기·펴기, 이름 찾기, 누르면 따라가기)
  var list = document.getElementById('resident-list');
  var searchBox = document.getElementById('resident-search');
  var residentsPanel = document.getElementById('residents');
  var toggle = document.getElementById('residents-toggle');
  var residentsBody = document.getElementById('residents-body');
  function setFolded(folded) {
    residentsBody.hidden = folded;
    residentsPanel.classList.toggle('folded', folded);
    toggle.setAttribute('aria-expanded', String(!folded));
    try { localStorage.setItem('chickxel.village.open', folded ? '0' : '1'); } catch (e) { /* 기억 못 해도 됨 */ }
  }
  toggle.addEventListener('click', function () { setFolded(!residentsBody.hidden); });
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
  function markActive() { [].forEach.call(list.children, function (li, i) { li.firstChild.setAttribute('aria-pressed', String(follow === i)); }); }
  function label(text, mine) {
    var e = el('span', 'village-name' + (mine ? ' me' : ''), text);
    namesHost.appendChild(e);
    return e;
  }
  me.label = label(me.name, true);
  var signLabels = world.lots.map(function (l) { var e = label('', false); e.classList.add('lot'); return { lot: l, el: e }; });
  function showResidents(entries) {
    residents.forEach(function (r) { r.label.remove(); });
    if (typeof follow === 'number') follow = 'me';
    residents = entries.map(function (entry) { var r = makeChick(entry.name, false); r.label = label(entry.name, false); return r; });
    list.textContent = '';
    residents.forEach(function (r, i) {
      var li = document.createElement('li'), b = document.createElement('button');
      b.type = 'button'; b.textContent = r.name;
      // 주민을 고르면 처음 한 번만 가까이(배율 5까지) 다가가고, 그 뒤로는 따라가기만 해서 확대·축소는 그대로 된다
      b.addEventListener('click', function () { follow = follow === i ? 'me' : i; goal = null; followZoom = follow === i ? Math.max(cam.z, 5) : null; markActive(); });
      li.appendChild(b);
      list.appendChild(li);
    });
    document.getElementById('resident-count').textContent = String(entries.length);
    document.getElementById('residents-empty').hidden = entries.length > 0;
    markActive();
    filter();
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
  document.addEventListener('chickxel:residents-changed', function () { loadResidents(); refresh(); });

  // ---------------------------------------------------------------- 한 장
  function frame(now) {
    var t = still ? 0 : now;
    var dt = last ? Math.min(0.1, (now - last) / 1000) : 0;
    last = now;
    var all = chicks();
    all.forEach(function (c) { update(c, now, dt); });
    moveButterflies(now);
    if (door) {
      var near = all.some(function (c) { return dist(c.x, c.y, door.x, door.y) < 20; });
      door.open = Math.max(0, Math.min(1, door.open + (near ? 4 : -3) * dt));
    }
    var target = goal, rate = 4, who = follow === 'me' ? me : typeof follow === 'number' ? residents[follow] : null;
    if (who) { target = { x: who.x, y: who.y - 6, z: typeof follow === 'number' && followZoom ? followZoom : cam.z }; rate = 2.6; }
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
    sctx.drawImage(buildGround, 0, 0);
    // 세운 것과 움직이는 것: 발 자리가 위인 것부터(같으면 움직이는 것이 앞)
    var moving = dynamicStanding.slice();
    cropDraws(t, moving);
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
      var tree = treeOfDraw[i];
      if (tree !== undefined && treeState(tree)) {
        // 벤 나무: 그 자리에 그루터기
        var ts = sprites[art.stump], tr = world.trees[tree];
        paint(sctx, art.stump, Math.round(tr[1] - ts[2] / 2), tr[2] - ts[3]);
        continue;
      }
      var bush = bushOfDraw[i];
      if (bush !== undefined && bushLeft(bush) > 0) id = world.bushes[bush][3];
      paint(sctx, id, o.x, o.y);
    }
    for (; mi < moving.length; mi++) moving[mi].draw(sctx);
    drawJobs(sctx);
    // 다 된 청사진이 있으면 서버에서 새로 받기(몇 초에 한 번)
    if (S.jobs.length && now - jobRefreshAt > 3000 && S.jobs.some(function (j) { return j.end_ms <= serverNow(); })) { jobRefreshAt = now; refresh(); }
    world.overhead.forEach(function (d) { paint(sctx, spriteAt(d[0], step), d[1], d[2]); });
    butterflies.forEach(function (b) { if (!b.gone) drawButterfly(sctx, b, now); });
    // 누른 타일 표시
    if (infoTarget && !info.hidden) {
      sctx.lineWidth = 2 / cam.z;
      sctx.strokeStyle = 'rgba(20,16,8,0.55)'; sctx.strokeRect(infoAt.x * T - 1 / cam.z, infoAt.y * T - 1 / cam.z, T + 2 / cam.z, T + 2 / cam.z);
      sctx.strokeStyle = 'rgba(255,255,255,0.95)'; sctx.strokeRect(infoAt.x * T + 1 / cam.z, infoAt.y * T + 1 / cam.z, T - 2 / cam.z, T - 2 / cam.z);
    }
    // 짓기 모드: 마우스 밑 칸 테두리, 내 땅 테두리
    if (buildMode) {
      sctx.strokeStyle = 'rgba(255,204,51,0.9)'; sctx.lineWidth = 1 / cam.z * 2;
      world.lots.forEach(function (l) { if (myLotCell(l.x, l.y)) sctx.strokeRect(l.x * T, l.y * T, l.w * T, l.h * T); });
      if (hover) { sctx.strokeStyle = buildMode === 'remove' ? 'rgba(255,90,90,0.95)' : 'rgba(255,255,255,0.95)'; sctx.strokeRect(Math.floor(hover.x / T) * T, Math.floor(hover.y / T) * T, T, T); }
    }
    // 이름표(HTML): 병아리 머리 위, 땅 표지판 위
    all.forEach(function (c, i) {
      var p = toScreen(c.x, c.y - CH - 2);
      c.label.style.transform = 'translate(' + p.x + 'px,' + p.y + 'px) translate(-50%,-100%)';
      c.label.classList.toggle('active', i > 0 && follow === i - 1);
    });
    signLabels.forEach(function (s) {
      var info2 = lotInfo(s.lot), text = info2 && info2.owner ? say('play.lotOf', info2.owner) : '';
      if (s.el.textContent !== text) s.el.textContent = text;
      s.el.hidden = !text;
      var p = toScreen(s.lot.sign[0] * T + T / 2, s.lot.sign[1] * T - 8);
      s.el.style.transform = 'translate(' + p.x + 'px,' + p.y + 'px) translate(-50%,-100%)';
    });
    if (infoTarget && !info.hidden) {
      var ip = toScreen(infoAt.x * T + T / 2, infoAt.y * T);
      info.style.transform = 'translate(' + Math.round(ip.x) + 'px,' + Math.round(ip.y - 6) + 'px) translate(-50%,-100%)';
      if (Math.floor(now / 1000) !== infoTick) { infoTick = Math.floor(now / 1000); renderInfo(); }
    }
    if (now - spotSavedAt > 2000) { spotSavedAt = now; saveSpot(); }
    requestAnimationFrame(frame);
  }
  var infoTick = 0, spotSavedAt = 0, jobRefreshAt = 0;
  requestAnimationFrame(frame);
})(document.currentScript);
