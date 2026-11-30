// 칙셀 마을(후원자 마을, village.html — 위 막대의 노란 "칙셀 마을" 메뉴 항목으로 온다). 모두가 같은 마을을 본다.
// 지도: 앱의 village-unified.chickxel을 tools/VillageExport가 내보낸 world.json·world.png(앱과 같은 그리는 차례, 걸을 수 있는 곳, 놀 거리 자리, 지을 것 그림).
// 마을 상태(나무·새싹·덤불·작물·길·건물·후원자 땅)와 내 창고·코인은 서버(/api/village/*): 처음과 10초마다 받고, 행동할 때마다 그 결과로 고친다.
// 조작: 방향키·WASD(휴대폰은 화면을 끌면 조이스틱)로 걷고, 물건·타일을 누르면 무엇인지와 할 수 있는 일이 뜬다 — 고르면 걸어가서 한다.
// 내 병아리를 누르면 창고(칸마다 10개, 버릴 수 없고 하루 한 번 모두 팔기 — 도구는 남김, 요리는 눌러서 먹기), 상점(원재료·도구), 알아서 할 일(낚시·농사·나무 캐기·채집), 짓기, 도감이 나온다.
// 짓기: 게스트는 못 하고, 로그인하면 남의 땅이 아닌 곳에 흙길·돌길, 후원자는 고른 내 땅 안에서 무엇이든. 후원자 병아리(공개 주민)는 알아서 돌아다닌다.
// 목장에는 양·닭 무리, 북쪽 들판에는 슬라임(칼이 있어야 잡음)이 돌아다니고, 솥·모닥불에 젤로 불을 피워 재료 넷으로 요리한다.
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
  // 아이템 이름 더하기·설명(마우스를 올리면 뜨는 풍선)은 따로 적은 묶음에서
  try { Object.assign(TEXT, JSON.parse(document.getElementById('item-text').textContent)); } catch (e) { /* 설명 없이 */ }
  function say(key, item) { var s = TEXT[key] || key; return item === undefined ? s : s.replace('{item}', item); }
  function itemName(id) { return TEXT['item.' + id] || TEXT['crop.' + id] || TEXT['build.' + id] || id; }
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
  var S = { me: null, lots: {}, builds: {}, crops: {}, trees: {}, bushes: {}, jobs: [], catalog: null, items: {}, creatures: {}, fires: {}, offset: 0 };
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
    // 잡힌 동물·꺼진 불: 알림은 그대로, 마을은 새로 받아 화면을 맞춘다
    if (code === 'dead' || code === 'no_fire') refresh();
    return say({ storage_full: 'play.full', no_coins: 'play.noCoins', no_items: 'play.noItems', guest_build: 'play.guestBuild', lot_only: 'play.lotOnly',
      not_supporter: 'play.lotOnly', not_your_lot: 'play.notYourLot', not_yours: 'play.notYourLot', no_lot: 'play.noLot', blocked: 'play.blocked',
      occupied: 'play.blocked', not_plot: 'play.blocked', sold_today: 'play.soldToday', rate_limited: 'play.wait', offline: 'play.offline',
      dead: 'play.dead', no_sword: 'play.needSword', no_fire: 'play.noFire', not_food: 'play.notFood', not_cook: 'play.notCook' }[code] || 'play.offline');
  }
  function applyWorld(data) {
    S.offset = data.now - Date.now();
    S.catalog = data.catalog;
    S.items = {}; (data.catalog.items || []).forEach(function (i) { S.items[i.id] = i; });
    S.lots = {}; data.lots.forEach(function (l) { S.lots[l.id] = l; });
    S.builds = {}; data.builds.forEach(function (b) { S.builds[b.layer + ':' + key(b.x, b.y)] = b; });
    S.crops = {}; data.crops.forEach(function (c) { S.crops[key(c.x, c.y)] = c; });
    S.trees = {}; data.trees.forEach(function (t) { S.trees[t.id] = t; });
    S.bushes = {}; data.bushes.forEach(function (b) { S.bushes[b.id] = b; });
    S.jobs = data.jobs || [];
    // 잡혀서 아직 안 나타난 동물(id → 다시 나타나는 시각), 붙어 있는 불(칸 → 꺼지는 시각)
    S.creatures = data.creatures || {};
    S.fires = {}; (data.fires || []).forEach(function (f) { S.fires[key(f.x, f.y)] = f.until_ms; });
    setupBeasts(data.catalog.creatures);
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
      if (b.layer !== 'object' || b.kind === 'cook_pot') return;
      var a = world.builds[b.kind];
      if (!a) return;
      var tile = a.type === 'edge' ? a.tiles[edgeMask('object', b.kind, b.x, b.y)] : a.tile;
      if (!tile) return;
      dynamicStanding.push({ base: b.y * T + T, draw: function (ctx) { paint(ctx, tile[0], b.x * T + tile[1], b.y * T + tile[2]); } });
      blockCell(b.x, b.y, b.kind === 'chair' ? 3 : 1);
    });
    // 솥·모닥불(지도의 공용 자리 + 지은 cook_pot)은 코드로 그린다. 금바닥 칸은 반짝이 자리
    cooks = (world.cooks || []).map(function (c) { return { x: c[0], y: c[1] }; })
      .concat(list.filter(function (b) { return b.kind === 'cook_pot'; }).map(function (b) { return { x: b.x, y: b.y, built: true }; }));
    cooks.forEach(function (s) {
      dynamicStanding.push({ base: s.y * T + T - 1, draw: function (ctx, t) { drawCook(ctx, s.x * T + 8, s.y * T + 14, fireLeft(s) > 0, t); } });
      blockCell(s.x, s.y, 2);
    });
    goldCells = list.filter(function (b) { return b.kind === 'gold_floor'; }).map(function (b) { return [b.x, b.y]; });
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

  // ---------------------------------------------------------------- 양·닭·슬라임(서버는 잡힌 것만 안다)
  // 자리는 id와 서버 시각만으로 정해진다(주민 일정 residentAt처럼) — 새로고침해도, 다른 사람 화면에서도 같은 자리.
  // 양·닭은 몇 마리씩 무리 지어 제 목장 한 곳(zones.meadow의 네모 하나)을 아주 천천히 걷다 멈춰 풀을 뜯고(무리 가운데는 5분마다 그 목장 안에서 옮김),
  // 슬라임은 북쪽 들판(zones.wild)의 제 동네에서 느릿느릿 튄다. 모두 길 찾기로 걸을 수 있는 땅만 지난다(물·나무 위로 가지 않음)
  var BEAST = { sheep: { slot: 30000, flock: 3, rad: 22, walk: 0.5, speed: 5 }, chicken: { slot: 24000, flock: 4, rad: 18, walk: 0.4, speed: 6 }, slime: { slot: 20000, rad: 36, speed: 5 } };
  var HERD_MS = 300000, HOP_MS = 900;
  var beasts = [], beastSig = '', herdCache = new Map(), poofs = [];
  function zoneRects(name) { return world.zones && world.zones[name] || []; }
  function inZone(rects, x, y) { return rects.some(function (r) { return x >= r[0] * T && y >= r[1] * T && x < (r[0] + r[2]) * T && y < (r[1] + r[3]) * T; }); }
  // 지도에서 막힌 곳만 본다(지은 것은 안 봄 — 누구 화면에서나 같게)
  function openGround(x, y) { var gx = Math.floor(x / G), gy = Math.floor(y / G); return gx >= 0 && gy >= 0 && gx < GW && gy < GH && !baseBlocked[gy * GW + gx]; }
  // 구역 안의 빈 점: rad가 있으면 (x, y) 둘레, 없으면 구역 어디든(넓은 네모일수록 자주). 못 찾으면 null
  function zonePoint(rand, rects, x, y, rad) {
    var area = 0;
    rects.forEach(function (r) { area += r[2] * r[3]; });
    for (var k = 0; area && k < 40; k++) {
      var px, py;
      if (rad) { px = x + (rand() * 2 - 1) * rad; py = y + (rand() * 2 - 1) * rad; }
      else {
        var a = rand() * area, r = rects[0];
        for (var i = 0; i < rects.length; i++) { r = rects[i]; a -= r[2] * r[3]; if (a < 0) break; }
        px = (r[0] + 0.5 + rand() * (r[2] - 1)) * T; py = (r[1] + 0.5 + rand() * (r[3] - 1)) * T;
      }
      // 둘레에서 고를 때는 가운데에서 곧게 걸어갈 수 있는 점만(무리가 울타리·통나무를 뚫고 지나가지 않게)
      if (inZone(rects, px, py) && openGround(px - 5, py) && openGround(px + 5, py) && openGround(px, py - 4) && (!rad || lineOpen(x, y, px, py)))
        return { x: Math.round(px), y: Math.round(py) };
    }
    return null;
  }
  function lineOpen(ax, ay, bx, by) {
    var n = Math.ceil(dist(ax, ay, bx, by) / 2);
    for (var i = 1; i < n; i++) if (!openGround(ax + (bx - ax) * i / n, ay + (by - ay) * i / n)) return false;
    return true;
  }
  // catalog.creatures(종류·구역·마릿수) → 한 마리씩. 구역이 지도에 없거나 그릴 줄 모르는 종류는 뺀다
  function setupBeasts(list) {
    var sig = JSON.stringify((list || []).map(function (c) { return [c.kind, c.zone, c.count]; }));
    if (sig === beastSig) return;
    beastSig = sig; beasts = []; herdCache.clear();
    (list || []).forEach(function (c) {
      var o = BEAST[c.kind], rects = zoneRects(c.zone);
      if (!o || !rects.length) return;
      for (var n = 0; n < c.count; n++) {
        // 무리는 목장 네모 하나에만 산다(네모 사이를 가로지르지 않게)
        var flock = o.flock ? Math.floor(n / o.flock) : n, own = o.flock ? [rects[flock % rects.length]] : rects;
        beasts.push({ id: c.kind + ':' + n, kind: c.kind, rects: own, flock: flock, seed: nameSeed(c.kind + ':' + n),
          k: null, from: null, to: null, path: null, x: 0, y: 0, face: -1, moving: false, lift: 0, squash: 0, hidden: true });
      }
    });
  }
  // 무리 가운데(h번째 2분): 무리마다 구역 어디든
  function herdCenter(b, h) {
    var k = b.kind + ':' + b.flock + ':' + h;
    if (!herdCache.has(k)) {
      if (herdCache.size > 200) herdCache.clear();
      herdCache.set(k, zonePoint(seeded(nameSeed(b.kind) ^ Math.imul(b.flock + 1, 0x27D4EB2D) ^ Math.imul(h + 1, 0x165667B1)), b.rects, 0, 0, 0));
    }
    return herdCache.get(k);
  }
  // k번째 칸의 목적지: 양·닭은 제 무리 가운데 둘레, 슬라임은 제 동네(늘 같음) 둘레
  function beastPoint(b, k) {
    var o = BEAST[b.kind], home = b.kind === 'slime'
      ? (b.home || (b.home = zonePoint(seeded(b.seed ^ 0x9E3779B1), b.rects, 0, 0, 0)))
      : herdCenter(b, Math.floor(k * o.slot / HERD_MS));
    return home && (zonePoint(seeded(b.seed ^ Math.imul(k, 0x85EBCA6B)), b.rects, home.x, home.y, o.rad) || home);
  }
  // from → to 길(걸을 수 있는 칸만): 점들과 누적 거리
  function beastPath(from, to) {
    var mid = findPath(from.x, from.y, to.x, to.y);
    // 길이 없고 곧게도 못 가면(물 건너편 등) 제자리
    if (!mid && !lineOpen(from.x, from.y, to.x, to.y)) to = from;
    var pts = [{ x: from.x, y: from.y }].concat(mid || [], [{ x: to.x, y: to.y }]), cum = [0];
    for (var i = 1; i < pts.length; i++) cum.push(cum[i - 1] + dist(pts[i - 1].x, pts[i - 1].y, pts[i].x, pts[i].y));
    return { pts: pts, cum: cum, len: cum[cum.length - 1], to: to };
  }
  function alongPath(pa, d) {
    var j = 1;
    while (j < pa.cum.length - 1 && pa.cum[j] < d) j++;
    var a = pa.pts[j - 1], c = pa.pts[j], seg = pa.cum[j] - pa.cum[j - 1], f = seg > 0 ? Math.max(0, Math.min(1, (d - pa.cum[j - 1]) / seg)) : 1;
    return { x: a.x + (c.x - a.x) * f, y: a.y + (c.y - a.y) * f, dx: c.x - a.x };
  }
  // 서버 시각 st의 자리·모습: 칸 앞쪽에 아주 천천히 걷고(슬라임은 몇 번 뛰어) 나머지는 그 자리에서 쉰다
  function beastAt(b, st) {
    var o = BEAST[b.kind], k = Math.floor(st / o.slot);
    if (b.k !== k) {
      b.from = beastPoint(b, k - 1); b.to = beastPoint(b, k); b.k = k;
      b.path = b.from && b.to ? beastPath(b.from, b.to) : null;
    }
    b.hidden = !b.path || (S.creatures[b.id] || 0) > st;
    if (b.hidden) return;
    var ms = st - k * o.slot, len = b.path.len, p;
    b.lift = 0; b.squash = 0; b.moving = false;
    // 걷는 시간: 정한 속도로 걸리는 만큼(칸의 95%까지)
    var walkMs = Math.min(o.slot * 0.95, Math.max(o.slot * ((o.walk || 0.3) + hash(b.seed & 0xffff, k) * 0.1), len / o.speed * 1000));
    if (b.kind === 'slime') {
      var hops = Math.max(1, Math.min(Math.floor(walkMs / HOP_MS), Math.ceil(len / 6))), i = Math.floor(ms / HOP_MS), q = ms % HOP_MS / HOP_MS;
      if (i >= hops || len < 1) { b.x = b.path.to.x; b.y = b.path.to.y; b.squash = (ms + b.seed % 1400) % 1400 < 180 ? 1 : 0; return; }
      var s = Math.max(0, Math.min(1, (q - 0.2) / 0.6));
      p = (i + s) / hops; b.lift = Math.sin(s * Math.PI) * 4; b.squash = s <= 0 || s >= 1 ? 1 : -1; b.moving = true;
    } else {
      p = Math.min(1, ms / walkMs);
      b.moving = p < 1 && len > 1;
    }
    var at = alongPath(b.path, p * len);
    b.x = at.x; b.y = at.y;
    if (at.dx) b.face = at.dx < 0 ? -1 : 1;
  }
  // 그림: 왼쪽을 보는 모습으로 짜고 오른쪽을 보면 뒤집는다. (x, y) = 발 밑 가운데
  function pixels(ctx, ox, oy, w, face) {
    return function (color, dx, dy, pw, ph) { pw = pw || 1; ctx.fillStyle = color; ctx.fillRect(face < 0 ? ox + dx : ox + w - dx - pw, oy + dy, pw, ph || 1); };
  }
  // step: 걸을 때 0·1(다리 번갈아 듦), 서 있으면 -1. graze = 고개 숙여 풀 뜯기
  function drawSheep(ctx, x, y, face, step, graze) {
    var p = pixels(ctx, x - 7, y - 11, 14, face), wool = '#f4f0e6', shade = '#cfc7b6', dark = '#3f352f', hy = graze ? 3 : 0;
    p(dark, 4, 9, 1, step === 0 ? 1 : 2); p(dark, 6, 9, 1, step === 1 ? 1 : 2); p(dark, 9, 9, 1, step === 0 ? 1 : 2); p(dark, 11, 9, 1, step === 1 ? 1 : 2);
    p(wool, 4, 3, 8); p(wool, 3, 4, 10, 4); p(shade, 4, 8, 8); p(shade, 10, 6, 3, 2); p('#ffffff', 5, 4, 4); p(wool, 13, 4, 1, 2);
    p(dark, 0, 3 + hy, 4, 3); p(dark, 1, 6 + hy, 2); p(wool, 1, 2 + hy, 3); p('#6b5d52', 3, 3 + hy); p('#ffffff', 1, 4 + hy);
  }
  // peck = 고개 숙여 모이 쪼기
  function drawHen(ctx, x, y, face, step, peck) {
    var p = pixels(ctx, x - 5, y - 10, 10, face), white = '#fbfaf4', shade = '#dcd7c8', red = '#e0453a', hx = peck ? -1 : 0, hy = peck ? 3 : 0;
    p('#e8a33c', 4, 8, 1, step === 0 ? 1 : 2); p('#e8a33c', 6, 8, 1, step === 1 ? 1 : 2);
    p(white, 8, 1); p(white, 7, 2, 2, 3); p(shade, 8, 4);
    p(white, 3, 4, 6); p(white, 2, 5, 7, 2); p(shade, 3, 7, 5); p('#e9e4d6', 4, 5, 3); p('#e9e4d6', 5, 6, 2);
    p(white, 2, 4, 2); p(white, 1 + hx, 1 + hy, 3, 3); p(red, 1 + hx, hy, 2); p('#f0a030', hx, 2 + hy); p('#2a2a2a', 2 + hx, 2 + hy); p(red, 1 + hx, 3 + hy);
  }
  // squash: 1 = 납작(뛰기 전·내려앉을 때), -1 = 길쭉(공중), lift = 뜬 높이
  function drawSlime(ctx, x, y, lift, squash) {
    var w = squash > 0 ? 14 : squash < 0 ? 10 : 12, h = squash > 0 ? 7 : squash < 0 ? 11 : 9, top = Math.round(y - lift) - h, sw = Math.round(10 - lift);
    ctx.fillStyle = 'rgba(12,28,8,0.35)'; ctx.fillRect(x - (sw >> 1), y - 1, sw, 2);
    for (var r = 0; r < h; r++) {
      var hw = Math.max(1, Math.round(w / 2 * Math.sqrt(1 - Math.pow((h - 1 - r) / h, 2))));
      ctx.fillStyle = '#2f7d32'; ctx.fillRect(x - hw, top + r, hw * 2, 1);
      if (r > 0 && r < h - 1 && hw > 1) { ctx.fillStyle = r >= h - 3 ? '#5cbf4a' : '#74d45e'; ctx.fillRect(x - hw + 1, top + r, hw * 2 - 2, 1); }
    }
    ctx.fillStyle = '#d8ffc8'; ctx.fillRect(x - Math.round(w / 4) - 1, top + 2, 2, 1);
    var ey = top + Math.round(h * 0.5) - 1;
    ctx.fillStyle = '#1a2a14'; ctx.fillRect(x - 3, ey, 1, 2); ctx.fillRect(x + 2, ey, 1, 2);
  }
  function drawBeast(ctx, b, t) {
    var x = Math.round(b.x), y = Math.round(b.y);
    if (b.kind === 'slime') { drawSlime(ctx, x, y, b.lift, b.squash); return; }
    ctx.fillStyle = 'rgba(12,28,8,0.35)'; ctx.fillRect(x - 5, y - 1, 10, 2);
    var step = b.moving ? Math.floor(t / 150) % 2 : -1, rest = !b.moving && (t + b.seed % 5000) % 5000 < (b.kind === 'sheep' ? 2200 : 700);
    (b.kind === 'sheep' ? drawSheep : drawHen)(ctx, x, y, b.face, step, rest);
  }
  function creatureIcon(kind) {
    var c = canvas(20, 20), g = c.getContext('2d');
    if (kind === 'slime') drawSlime(g, 10, 17, 0, 0); else if (kind === 'sheep') drawSheep(g, 10, 16, -1, -1, false); else drawHen(g, 10, 16, -1, -1, false);
    return c;
  }
  // 잡은 자리에 흩어지는 흰 연기
  function drawPoofs(ctx, now) {
    poofs = poofs.filter(function (f) { return now - f.at < 500; });
    poofs.forEach(function (f) {
      var s = (now - f.at) / 500, r = 3 + s * 6;
      ctx.fillStyle = 'rgba(255,255,255,' + (1 - s).toFixed(2) + ')';
      for (var i = 0; i < 8; i++) ctx.fillRect(Math.round(f.x + Math.cos(i * Math.PI / 4) * r), Math.round(f.y - 5 + Math.sin(i * Math.PI / 4) * r * 0.7), 2, 2);
    });
  }

  // ---------------------------------------------------------------- 솥·모닥불: 지도의 공용 자리(world.cooks) + 내 땅에 지은 cook_pot. 젤 하나로 10분 불이 붙고, 그동안 식재료 넷으로 요리
  var cooks = [], goldCells = [];
  function fireLeft(s) { return (S.fires[key(s.x, s.y)] || 0) - serverNow(); }
  // (bx, by) = 모닥불 밑 가운데. 삼발이·장작·솥·앞쪽 돌, 불이 붙으면 흔들리는 불꽃과 김
  function drawCook(ctx, bx, by, lit, t) {
    if (lit) { ctx.fillStyle = 'rgba(255,150,60,0.25)'; ctx.fillRect(bx - 8, by - 4, 16, 6); }
    ctx.fillStyle = '#3a2a1c'; line(ctx, bx - 6, by - 1, bx - 1, by - 15); line(ctx, bx + 5, by - 1, bx, by - 15);
    ctx.fillStyle = lit ? '#5a3a22' : '#4a3a2e'; ctx.fillRect(bx - 5, by - 3, 10, 2);
    ctx.fillStyle = lit ? '#8a5a32' : '#5e5048'; ctx.fillRect(bx - 4, by - 4, 3, 1); ctx.fillRect(bx + 1, by - 4, 3, 1);
    if (lit) {
      var fr = Math.floor(t / 110);
      for (var i = -3; i <= 3; i++) {
        var h = Math.max(1, 4 - Math.abs(i) + Math.floor(hash(fr * 7 + i, 31) * 3));
        for (var j = 0; j < h; j++) {
          ctx.fillStyle = j === h - 1 ? '#e8483c' : j === h - 2 ? '#ff8a3d' : Math.abs(i) <= 1 ? '#ffe36b' : '#ffa94d';
          ctx.fillRect(bx + i, by - 4 - j, 1, 1);
        }
      }
    } else { ctx.fillStyle = '#a3a19a'; ctx.fillRect(bx - 2, by - 4, 4, 1); }
    ctx.fillStyle = '#5a606a'; ctx.fillRect(bx - 6, by - 14, 12, 1);
    ctx.fillStyle = lit ? '#c8783a' : '#1c1f24'; ctx.fillRect(bx - 5, by - 13, 10, 1);
    ctx.fillStyle = '#2b2f36'; ctx.fillRect(bx - 5, by - 12, 10, 4); ctx.fillRect(bx - 4, by - 8, 8, 1); ctx.fillRect(bx - 7, by - 13, 1, 2); ctx.fillRect(bx + 6, by - 13, 1, 2);
    ctx.fillStyle = '#6b7280'; ctx.fillRect(bx - 4, by - 12, 1, 2);
    if (lit) for (var z = 0; z < 3; z++) {
      var age = (t / 1400 + z / 3) % 1;
      ctx.fillStyle = 'rgba(255,255,255,' + (0.55 * (1 - age)).toFixed(2) + ')';
      ctx.fillRect(Math.round(bx - 3 + z * 3 + Math.sin(age * 6 + z) * 1.2), Math.round(by - 15 - age * 9), 1, 1);
    }
    [-7, -4, -1, 2, 5].forEach(function (sx) { ctx.fillStyle = '#7d828b'; ctx.fillRect(bx + sx, by - 1, 2, 2); ctx.fillStyle = '#b0b5bd'; ctx.fillRect(bx + sx, by - 1, 2, 1); });
  }
  // 금바닥: 칸마다 몇 초에 한 번, 칸 안 아무 데서나 반짝
  function drawSparkles(ctx, t, view) {
    goldCells.forEach(function (c) {
      var x = c[0] * T, y = c[1] * T;
      if (x + T < view.x0 || x > view.x1 || y + T < view.y0 || y > view.y1) return;
      var period = 2600 + hash(c[0], c[1]) * 3000, shifted = t + hash(c[1], c[0]) * period, n = Math.floor(shifted / period), ph = (shifted - n * period) / 480;
      if (ph >= 1) return;
      var sx = x + 3 + Math.floor(hash(n, c[0] * 97 + c[1]) * 10), sy = y + 3 + Math.floor(hash(c[0] * 97 + c[1], n) * 10), arm = ph < 0.25 || ph > 0.75 ? 0 : ph < 0.4 || ph > 0.6 ? 1 : 2;
      ctx.fillStyle = 'rgba(255,255,255,0.95)'; ctx.fillRect(sx, sy, 1, 1);
      if (arm) { ctx.fillStyle = 'rgba(255,240,160,0.9)'; ctx.fillRect(sx - arm, sy, arm, 1); ctx.fillRect(sx + 1, sy, arm, 1); ctx.fillRect(sx, sy - arm, 1, arm); ctx.fillRect(sx, sy + 1, 1, arm); }
    });
  }

  // ---------------------------------------------------------------- 아이템 종류(catalog.items의 tags)·요리법(catalog.recipes)·도감
  function itemTags(id) { var it = S.items[id]; return it && it.tags || []; }
  function isFood(id) { return itemTags(id).indexOf('food') >= 0; }
  function isMeal(id) { return itemTags(id).indexOf('meal') >= 0; }
  function recipes() { return S.catalog && S.catalog.recipes || []; }
  function recipeOf(id) { return recipes().filter(function (r) { return r.id === id; })[0] || null; }
  function hasCodex(k) { return !!(S.me && S.me.codex && S.me.codex.indexOf(k) >= 0); }
  function countOf(id) { return S.me ? S.me.slots.reduce(function (n, s) { return n + (s && s.item === id ? s.count : 0); }, 0) : 0; }
  function creatureSpec(kind) { return (S.catalog && S.catalog.creatures || []).filter(function (c) { return c.kind === kind; })[0] || null; }
  // 재료 넷 → 요리(서버와 같은 차례: 처음 맞는 요리법, 없으면 쓰레기죽). needs의 이름은 종류(tag)이거나 아이템 id
  function recipeFor(items) {
    function count(t) { return items.filter(function (id) { return id === t || itemTags(id).indexOf(t) >= 0; }).length; }
    var r = recipes().filter(function (r) {
      return (r.needs || []).every(function (n) { return count(n[0]) >= n[1]; }) && (r.without || []).every(function (w) { return count(w) === 0; });
    })[0];
    return r ? r.id : 'junk_porridge';
  }
  function tagName(t) { return TEXT['tag.' + t] ? say('tag.' + t) : itemName(t); }
  function recipeText(r) {
    return (r.needs || []).map(function (n) { return say('codex.need', tagName(n[0]) + ' ' + n[1]); })
      .concat((r.without || []).map(function (w) { return say('codex.without', tagName(w)); })).join(', ');
  }
  function buffLine(r) { return say('buff.' + r.buff) + ' · ' + say('play.minutes', r.minutes) + ' — ' + say('buffDesc.' + r.buff); }
  function buffLeft(id) { return (S.me && S.me.buffs && S.me.buffs[id] || 0) - serverNow(); }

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
  // 내 병아리 자리는 브라우저에 남겨 새로고침해도 그 자리에서 다시 시작(지도 크기가 바뀌면 키를 바꿔 예전 자리를 버림: 북쪽 들판을 붙여 60줄)
  var SPOT_KEY = 'chickxel.village.me.' + world.height;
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
    hop: [1200, 1200], sit: [6000, 12000], sleep: [8000, 16000], attack: [700, 700], light: [900, 900], cook: [1800, 1800] };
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
  async function serverAct(body, path) {
    if (busy) return null;
    busy = true;
    try {
      var res = await api(path || '/api/village/act', body);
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
    for (var q = beasts.length - 1; q >= 0; q--) {
      var bt = beasts[q];
      if (!bt.hidden && Math.abs(wx - bt.x) < 8 && wy < bt.y + 2 && wy > bt.y - 12 - bt.lift) return { type: 'creature', b: bt };
    }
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
    for (var ci = 0; ci < cooks.length; ci++) if (cooks[ci].x === cx && cooks[ci].y === cy) return { type: 'cook', spot: cooks[ci] };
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
    if (t.type === 'creature') {
      var bt = t.b, gone = (S.creatures[bt.id] || 0) - now, spec = creatureSpec(bt.kind);
      if (gone > 0) lines.push(say('play.respawn', duration(gone)));
      else if (spec && spec.needs && !countOf(spec.needs)) lines.push(say('play.needSword'));
      else acts.push([say('play.hunt'), function () { doHunt(bt); }]);
      return { title: say('creature.' + bt.kind), lines: lines, acts: acts };
    }
    if (t.type === 'cook') {
      var fire = fireLeft(t.spot);
      lines.push(fire > 0 ? say('play.fireLeft', duration(fire)) : say('play.fireOut'), owner(t.spot.x, t.spot.y));
      if (!othersLot(t.spot.x, t.spot.y)) {
        acts.push([say('play.light'), function () { doLight(t.spot); }]);
        if (fire > 0) acts.push([say('play.cook'), function () { openCook(t.spot); }]);
      }
      return { title: say('build.cook_pot'), lines: lines, acts: acts };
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
      var berry = world.bushes[t.id] && world.bushes[t.id][4] === 1 ? 'berry_blue' : 'berry_red';
      return { title: say('play.bushOf', itemName(berry)), lines: lines.filter(Boolean), acts: acts };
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
  // 사냥: 움직이는 동물 옆까지 걸어가(멀어졌으면 몇 번 더 쫓아감) 칼을 휘두르거나 쪼고 서버에 알린다
  function doHunt(b, tries) {
    tries = tries || 0;
    walkTo(me, b.x + (me.x < b.x ? -10 : 10), b.y, function () {
      if (b.hidden) { toast(say('play.dead')); return; }
      if (dist(me.x, me.y, b.x, b.y) > 18) { if (tries < 4) doHunt(b, tries + 1); else toast(say('play.missed')); return; }
      startAct(me, 'attack', { face: me.x < b.x ? EAST : WEST, sword: countOf('sword') > 0, done: function () {
        serverAct({ kind: 'hunt', creature: b.id }).then(function (r) {
          if (!r) return;
          var ch = r.change, spec = creatureSpec(b.kind), until = typeof ch === 'number' ? ch : ch && (ch.dead_until_ms || ch.until_ms);
          S.creatures[b.id] = until || serverNow() + (spec ? spec.respawn_ms : 300000);
          poofs.push({ x: b.x, y: b.y, at: performance.now() });
        });
      } });
    });
  }
  // 솥 옆(왼쪽이나 오른쪽)에 서서 솥을 본다
  function nearCook(s, kind, done) {
    var bx = s.x * T + 8, side = me.x < bx ? -12 : 12;
    walkTo(me, bx + side, s.y * T + 14, function () { startAct(me, kind, { face: side < 0 ? EAST : WEST, done: done }); });
  }
  function doLight(s) {
    if (!countOf('gel')) { toast(say('play.noGel')); return; }
    nearCook(s, 'light', function () {
      serverAct({ x: s.x, y: s.y }, '/api/village/light').then(function (r) {
        if (r && r.fire) { S.fires[key(r.fire.x, r.fire.y)] = r.fire.until_ms; toast(say('play.lit')); }
      });
    });
  }
  function doCook(s, items) {
    nearCook(s, 'cook', function () {
      serverAct({ x: s.x, y: s.y, items: items }, '/api/village/cook').then(function (r) {
        var made = r && (r.recipe || r.gained && r.gained[0] && r.gained[0].item);
        if (made) toast(say('play.cooked', itemName(made)));
      });
    });
  }
  function doEat(id) { serverAct({ item: id }, '/api/village/eat').then(function (r) { if (r) toast(say('play.ate', itemName(id))); }); }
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
  // 주민마다 사는 동네(이름으로 정해져 늘 같음): 걸어갈 곳은 모두 그 동네 안이라 한 칸(30초) 안에 보통 걸음으로 닿는다
  var HOME_R = 110;
  function homeOf(c) { return c.home || (c.home = seededPoint(seeded(c.seed ^ 0x9E3779B1), 0, 0, 0)); }
  function planOf(c, k) {
    var r = seeded(c.seed ^ Math.imul(k, 0x85EBCA6B)), roll = r(), home = homeOf(c);
    // 낚시터·의자·침대는 동네에서 가까운 것만
    var near = function (list, dy) {
      var close = list.filter(function (s) { return dist(s[0], s[1], home.x, home.y) < HOME_R * 1.5 && reachable(s[0], s[1] + dy); });
      return close.length ? close[Math.floor(r() * close.length)] : null;
    };
    var s;
    if (roll < 0.08 && (s = near(world.fish, 0))) return { x: s[0], y: s[1], kind: 'fish', spot: s };
    if (roll < 0.16 && (s = near(world.chairs, 10))) return { x: s[0], y: s[1] + 10, kind: 'sit', spot: s };
    if (roll < 0.2 && (s = near(world.beds, 14))) return { x: s[0], y: s[1] + 14, kind: 'sleep', spot: s };
    var p = seededPoint(r, home.x, home.y, HOME_R);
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
      // 걸음: 보통 16px/초, 길이 멀면 조금만 빨리(최대 28px/초)
      c.k = k; c.plan = { to: to, pts: pts, cum: cum, len: len, speed: Math.min(28, Math.max(16, len / (SLOT * 0.85 / 1000))) };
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
    // 열매잼(swift)을 먹은 동안 1.5배 빨리 걷는다
    c.speed = buffLeft('swift') > 0 ? 45 : 30;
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
    // 칼 없이 사냥: 앞으로 콕 쪼기
    var a0 = c.act;
    if (a0 && a0.kind === 'attack' && !a0.opts.sword) x += Math.round(Math.sin(Math.min(1, (t - a0.start) / (a0.end - a0.start)) * Math.PI) * 3) * (c.face === WEST ? -1 : 1);
    // 마을 주민(후원자)이 아닌 사람(게스트·로그인만 한 사람)의 내 병아리: 유령처럼 반투명·푸르스름하게 둥둥 떠다닌다(다리 안 움직임, 그림자 옅게)
    var ghost = c.me && S.me && !S.me.supporter;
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
    } else if (a.kind === 'attack') {
      // 칼: 위에서 앞으로 휘두름. 맞는 순간 앞쪽에 반짝
      var dir = c.face === WEST ? -1 : 1;
      if (a.opts.sword) {
        var ang = (-80 + Math.min(1, p) * 130) * Math.PI / 180, hx = x + dir * 3, hy = y - 6;
        ctx.fillStyle = '#dfe5ec'; line(ctx, hx + dir * Math.cos(ang) * 2, hy + Math.sin(ang) * 2, hx + dir * Math.cos(ang) * 8, hy + Math.sin(ang) * 8);
        ctx.fillStyle = '#c8a040'; ctx.fillRect(Math.round(hx + dir * Math.cos(ang) * 2), Math.round(hy + Math.sin(ang) * 2), 1, 1);
        ctx.fillStyle = '#6e4126'; ctx.fillRect(Math.round(hx), Math.round(hy), 1, 1);
      }
      if (p > 0.45 && p < 0.75) {
        var ix = Math.round(x + dir * 11), iy = Math.round(y - 6);
        ctx.fillStyle = '#ffffff'; ctx.fillRect(ix, iy - 2, 1, 5); ctx.fillRect(ix - 2, iy, 5, 1);
        ctx.fillStyle = '#ffe36b'; ctx.fillRect(ix - 1, iy - 1, 1, 1); ctx.fillRect(ix + 1, iy + 1, 1, 1);
      }
    } else if (a.kind === 'light' || a.kind === 'cook') {
      var fd = c.face === WEST ? -1 : 1;
      if (a.kind === 'light') {
        // 부싯돌 불똥
        var sp = Math.floor(t / 90) % 3;
        ctx.fillStyle = sp ? '#ffe36b' : '#ff8a3d';
        ctx.fillRect(Math.round(x + fd * (6 + sp)), Math.round(y - 4 - sp), 1, 1); ctx.fillRect(Math.round(x + fd * (8 - sp)), Math.round(y - 6 + sp), 1, 1);
      } else {
        // 국자로 젓기
        var stir = Math.round(Math.sin(t / 160) * 1.5);
        ctx.fillStyle = '#8a5a32'; line(ctx, x + fd * 3, y - 7, x + fd * 8 + stir, y - 14);
      }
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
    else if (id === 'berry_red' || id === 'berry_blue') {
      var dark = id === 'berry_red' ? '#8a1a2a' : '#1e3a8a', mid = id === 'berry_red' ? '#c8364a' : '#3b6fd8', hi = id === 'berry_red' ? '#ff9aa8' : '#a8c8ff';
      g.fillStyle = '#2f6a2a'; g.fillRect(9, 3, 2, 3); g.fillStyle = '#4a8a2a'; g.fillRect(11, 3, 3, 2);
      [[4, 7], [10, 6], [7, 11], [12, 11]].forEach(function (p) { g.fillStyle = dark; g.fillRect(p[0], p[1], 4, 4); g.fillStyle = mid; g.fillRect(p[0], p[1], 3, 3); g.fillStyle = hi; g.fillRect(p[0], p[1], 1, 1); });
    }
    else if (ICON[id]) ICON[id](function (color, x, y, w, h) { g.fillStyle = color; g.fillRect(x, y, w || 1, h || 1); }, function (color, cx, cy, r) {
      g.fillStyle = color;
      for (var dy = -r; dy <= r; dy++) { var hw = Math.round(Math.sqrt(r * r - dy * dy)); g.fillRect(cx - hw, cy + dy, hw * 2 + 1, 1); }
    }, g);
    else if (buildPic) sprite(buildPic[0]);
    c.dataset.item = id;
    return c;
  }
  // 새 아이템 그림(20×20): p(색, x, y, 너비, 높이) = 네모, o(색, 가운데 x, y, 반지름) = 둥근 덩이
  function ingot(p, base, light, dark) {
    p(dark, 7, 5, 7); p(dark, 6, 6); p(dark, 5, 7); p(dark, 4, 8); p(dark, 14, 6); p(dark, 15, 7); p(dark, 16, 8);
    p(light, 7, 6, 7); p(light, 6, 7, 9); p(light, 5, 8, 11);
    p(base, 4, 9, 13, 5); p(dark, 3, 9, 1, 5); p(dark, 17, 9, 1, 5); p(dark, 4, 14, 13); p('#ffffff', 8, 7, 3);
  }
  // 나무 그릇에 담긴 국: bits = 건더기 [색, x, y, 너비]
  function bowl(p, soup, bits) {
    [[7, 2], [8, 1], [12, 3], [13, 2]].forEach(function (q) { p('rgba(255,255,255,0.7)', q[0], q[1]); });
    p(soup, 5, 6, 10); p(soup, 4, 7, 12);
    bits.forEach(function (b) { p(b[0], b[1], b[2], b[3] || 1); });
    p('#c08a52', 3, 8, 14); p('#8a5a32', 3, 9, 14, 3); p('#8a5a32', 4, 12, 12, 2); p('#8a5a32', 6, 14, 8); p('#6e4126', 7, 15, 6); p('#a8703e', 5, 10, 3);
  }
  var ICON = {
    compost: function (p) {
      p('#5fae4a', 10, 0, 1, 3); p('#7ccf5e', 11, 1, 2); p('#7ccf5e', 8, 1, 2);
      p('#4a3020', 8, 2, 4); p('#4a3020', 7, 3, 6, 2); p('#8a6a40', 7, 5, 6, 2); p('#e0c080', 8, 6, 4);
      p('#b08a5a', 5, 7, 10); p('#b08a5a', 4, 8, 12, 9); p('#b08a5a', 5, 17, 10); p('#8a6a40', 13, 9, 2, 8); p('#8a6a40', 5, 16, 10);
      p('#4a3020', 7, 11, 2, 2); p('#4a3020', 10, 12, 2, 2); p('#4a3020', 8, 14);
    },
    cotton: function (p, o) {
      p('#7a5a3a', 9, 14, 2, 4); p('#5fae4a', 7, 15, 2); p('#5fae4a', 11, 15, 2);
      o('#d6dbe6', 7, 9, 4); o('#d6dbe6', 13, 8, 4); o('#d6dbe6', 10, 12, 4);
      o('#ffffff', 7, 8, 3); o('#ffffff', 13, 7, 3); o('#ffffff', 10, 11, 3); o('#ffffff', 10, 5, 3);
    },
    leather: function (p) {
      p('#6e4126', 5, 3, 10); p('#6e4126', 3, 5, 14, 10); p('#6e4126', 4, 4, 12, 12); p('#6e4126', 5, 16, 10);
      p('#a0663a', 5, 4, 10); p('#a0663a', 4, 5, 12, 10); p('#a0663a', 5, 15, 10); p('#b8804e', 5, 5, 4, 2);
      [6, 8, 10, 12].forEach(function (x) { p('#ecd29c', x, 6); p('#ecd29c', x + 1, 13); });
      [8, 10].forEach(function (y) { p('#ecd29c', 6, y + 1); p('#ecd29c', 13, y); });
    },
    iron: function (p) { ingot(p, '#7d838c', '#b4bac2', '#3d424a'); },
    silver: function (p) { ingot(p, '#c3cad4', '#eef2f7', '#6b7380'); },
    gold: function (p) { ingot(p, '#e0a820', '#ffe27a', '#8a6010'); },
    sword: function (p) {
      for (var i = 0; i < 10; i++) { p('#eef2f6', 7 + i, 12 - i); p('#9aa3ad', 7 + i, 13 - i); }
      p('#ffffff', 17, 2);
      [[4, 11], [5, 12], [6, 13], [7, 14], [8, 15]].forEach(function (q) { p('#c8a040', q[0], q[1]); });
      p('#6e4126', 5, 14); p('#6e4126', 4, 15); p('#6e4126', 3, 16); p('#e0b84a', 2, 17, 2);
    },
    mutton: function (p, o) {
      p('#f4efe6', 13, 13, 2, 2); p('#f4efe6', 14, 14, 2, 2); p('#f4efe6', 16, 15, 3, 2); p('#f4efe6', 15, 16, 2, 3); p('#d6cfc2', 17, 17);
      o('#f4d6c8', 9, 9, 6); o('#c8505a', 9, 9, 5); o('#9a3640', 11, 11, 3); o('#c8505a', 10, 10, 2); p('#f0a0a8', 7, 7, 2); p('#f0a0a8', 9, 11, 2);
    },
    chicken_meat: function (p, o) {
      p('#f4efe6', 12, 12, 2, 2); p('#f4efe6', 13, 13, 2, 2); p('#f4efe6', 15, 14, 3, 2); p('#f4efe6', 14, 15, 2, 3);
      o('#d88a7a', 8, 8, 5); o('#f2b4a4', 8, 8, 4); p('#ffd8cc', 6, 5, 3); p('#d88a7a', 10, 11, 2);
    },
    feather: function (p) {
      for (var i = 0; i < 12; i++) {
        var x = 5 + Math.round(i * 0.8), y = 17 - i, w = i < 3 ? 0 : i < 9 ? 2 : 1;
        if (w) { p('#ffffff', x - w, y, w); p('#e3e7ee', x + 1, y, w); }
        p('#8a8f98', x, y);
      }
    },
    gel: function (p, o) { o('#2f7d32', 10, 12, 6); o('#74d45e', 10, 12, 5); p('#2f7d32', 4, 17, 13); p('#d8ffc8', 7, 9, 2); p('#2f7d32', 14, 3, 2, 3); p('#74d45e', 14, 4, 1); },
    meat_stew: function (p) { bowl(p, '#9a5a2a', [['#5a2a12', 6, 6, 2], ['#5a2a12', 10, 6, 2], ['#f08a30', 13, 7], ['#5fae4a', 8, 7]]); },
    veggie_soup: function (p) { bowl(p, '#a8cf52', [['#f08a30', 6, 6, 2], ['#e04a3a', 11, 7], ['#4a8a2a', 9, 6, 2], ['#f08a30', 13, 7]]); },
    junk_porridge: function (p) { bowl(p, '#8a8a68', [['#5c5c44', 6, 7, 2], ['#b4b494', 9, 6], ['#b4b494', 12, 7, 2], ['#5c5c44', 11, 6]]); },
    grilled_fish: function (p) {
      p('#d8b070', 0, 10, 20);
      p('#7a4a22', 6, 7, 7); p('#7a4a22', 4, 8, 11, 5); p('#7a4a22', 6, 13, 7);
      p('#c8823a', 5, 8, 9, 3); p('#e8b070', 5, 11, 9); p('#e8b070', 6, 12, 7); p('#5a2a12', 8, 8, 1, 4); p('#5a2a12', 11, 8, 1, 4);
      p('#7a4a22', 15, 9, 1, 3); p('#c8823a', 16, 8, 1, 5); p('#7a4a22', 17, 7, 1, 2); p('#7a4a22', 17, 12, 1, 2); p('#f4efe6', 6, 9);
    },
    berry_jam: function (p) {
      p('#dfe8ee', 4, 8, 12, 10); p('#c8364a', 5, 9, 10, 8); p('#8a1a2a', 5, 16, 10); p('#ffd0d8', 6, 10, 1, 4);
      p('#f6ead0', 8, 11, 5, 3); p('#c8364a', 9, 12, 3);
      p('#f4efe6', 3, 4, 14, 3); [5, 9, 13].forEach(function (x) { p('#e04a5a', x, 4, 2); p('#e04a5a', x - 2, 5, 2); }); p('#e04a5a', 15, 5, 2);
      p('#8a5a32', 4, 7, 12);
    },
    pumpkin_pie: function (p) {
      p('#9aa3ad', 2, 13, 16, 2); p('#6b7280', 3, 15, 14);
      p('#b07a30', 3, 6, 14, 8); p('#b07a30', 4, 5, 12); p('#b07a30', 4, 14, 12);
      p('#d8a050', 4, 6, 12, 7); p('#e8782a', 6, 7, 8, 5); p('#f4a050', 7, 7, 3); p('#fff8ec', 9, 8, 3, 2); p('#ffffff', 10, 8);
      [3, 6, 9, 12, 15].forEach(function (x) { p('#f0c070', x, 5); });
    },
    seed_cookie: function (p, o) {
      o('#9a6a32', 10, 10, 7); o('#d8a860', 10, 10, 6); p('#f0c888', 6, 5, 4); p('#b88848', 12, 14, 3);
      [[7, 8], [11, 6], [13, 10], [8, 12], [10, 9], [5, 10], [12, 13]].forEach(function (q) { p('#3a2a1c', q[0], q[1], 1, 2); });
    },
    cook_pot: function (p, o, g) { drawCook(g, 10, 18, true, 0); }
  };
  function silhouette(c) {
    var g = c.getContext('2d');
    g.globalCompositeOperation = 'source-atop'; g.fillStyle = '#3b2a1a'; g.fillRect(0, 0, c.width, c.height);
    delete c.dataset.item;
    return c;
  }
  // 도감 단추의 작은 책
  function bookIcon() {
    var c = canvas(12, 12), g = c.getContext('2d');
    [['#3b2a06', 1, 1, 10, 10], ['#a0522d', 2, 2, 8, 8], ['#7a3a1a', 2, 2, 1, 8], ['#f6ead0', 3, 9, 7, 1], ['#ffcc33', 5, 4, 3, 2]].forEach(function (r) { g.fillStyle = r[0]; g.fillRect(r[1], r[2], r[3], r[4]); });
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
  var slotPick = null, buffChips = [];
  function renderPanel() {
    if (panel.hidden) return;
    panel.textContent = '';
    buffChips = [];
    var head = el('div', 'play-panel-head');
    head.appendChild(el('strong', '', panel.dataset.title || say('play.me')));
    var headBtns = el('div', 'play-panel-btns');
    var book = el('button', 'play-panel-codex');
    book.type = 'button'; book.appendChild(bookIcon()); book.appendChild(el('span', '', say('codex.title')));
    book.addEventListener('click', openCodex);
    headBtns.appendChild(book);
    var close = el('button', 'play-panel-close', say('play.close'));
    close.type = 'button'; close.addEventListener('click', closePanel);
    headBtns.appendChild(close);
    head.appendChild(headBtns);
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
      renderBuffs(body);
      // 칸을 누르면 아래에 그 아이템 설명(요리면 먹은 효과와 먹기)
      var grid = el('div', 'play-slots');
      S.me.slots.forEach(function (s, i) {
        if (!s) { var empty = el('div', 'play-slot empty'); empty.title = say('play.emptySlot'); grid.appendChild(empty); return; }
        var cell = el('button', 'play-slot');
        cell.type = 'button'; cell.title = itemName(s.item) + ' ×' + s.count; cell.setAttribute('aria-pressed', String(slotPick === i));
        cell.appendChild(itemIcon(s.item)); cell.appendChild(el('span', 'play-count', String(s.count)));
        cell.addEventListener('click', function () { slotPick = slotPick === i ? null : i; renderPanel(); });
        grid.appendChild(cell);
      });
      body.appendChild(grid);
      var picked = slotPick !== null && S.me.slots[slotPick];
      if (picked) body.appendChild(slotInfo(picked));
      var sell = el('button', 'play-primary', say('play.sell'));
      sell.type = 'button';
      sell.disabled = S.me.sold_today || !S.me.slots.some(Boolean);
      sell.addEventListener('click', async function () {
        try { var r = await api('/api/village/sell', {}); applyMe(r.me); toast(say('play.sold', r.earned)); } catch (e) { toast(errorText(e)); }
      });
      body.appendChild(sell);
      body.appendChild(el('p', 'play-note', say('play.keepTools')));
      if (S.me.sold_today) body.appendChild(el('p', 'play-note', say('play.soldToday')));
      // 후원 인증·꾸미기(예전 "내 병아리" 창)
      var support = el('button', 'play-support', panel.dataset.support || '');
      support.type = 'button';
      support.addEventListener('click', function () { closePanel(); document.getElementById('my-chick-open').click(); });
      body.appendChild(support);
    } else if (panelTab === 'shop') {
      body.appendChild(el('p', 'play-coins', say('play.coins') + ' ' + S.me.coins));
      // 도구(기본 칼)는 하나면 된다: 가지고 있으면 사기 대신 "가지고 있음"
      var list = S.catalog.shop.map(function (s) { return { id: s.id, price: s.price, name: itemName(s.id), owned: itemTags(s.id).indexOf('tool') >= 0 && countOf(s.id) > 0 }; });
      if (S.me.slot_count < 12) list.push({ id: 'slot', price: S.catalog.slot_price !== undefined ? S.catalog.slot_price : 300 * Math.pow(2, S.me.slot_count - 4), name: say('play.slot') });
      list.forEach(function (s) {
        var row = el('div', 'play-row');
        if (s.id !== 'slot') row.appendChild(itemIcon(s.id));
        row.appendChild(el('span', 'play-row-name', s.name));
        row.appendChild(el('span', 'play-row-price', s.owned ? say('play.owned') : say('play.price', s.price)));
        var b = el('button', '', say('play.buy'));
        b.type = 'button'; b.disabled = s.owned || S.me.coins < s.price;
        b.addEventListener('click', async function () { try { var r = await api('/api/village/buy', { item: s.id }); applyMe(r.me); } catch (e) { toast(errorText(e)); } });
        row.appendChild(b);
        body.appendChild(row);
      });
      body.appendChild(el('p', 'play-note', say('play.shopNote')));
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
    } else if (panelTab === 'cook') {
      if (cookSpot) renderCook(body);
    } else {
      // 허물기는 맨 위, 지을 수 없는 줄은 반투명 검정 + 자물쇠(후원자 전용 / 로그인 필요 / 땅 먼저 고르기)
      var rm = el('button', 'play-remove', say('play.remove'));
      rm.type = 'button'; rm.disabled = S.me.actor === 'g';
      rm.addEventListener('click', function () { setBuild('remove'); closePanel(); });
      body.appendChild(rm);
      body.appendChild(el('p', 'play-note', say('play.removeNote')));
      S.catalog.builds.forEach(function (b) {
        var row = el('div', 'play-row'), lock = lockReason(b);
        row.appendChild(itemIcon(b.id));
        row.appendChild(el('span', 'play-row-name', say('build.' + b.id)));
        var costText = Object.keys(b.cost || {}).map(function (k) { return itemName(k) + ' ' + b.cost[k]; }).join(', ');
        row.appendChild(el('span', 'play-row-price', costText));
        if (lock) {
          row.classList.add('locked');
          var veil = el('span', 'play-lock');
          veil.appendChild(lockIcon());
          veil.appendChild(el('span', '', say(lock)));
          row.appendChild(veil);
        } else {
          var btn = el('button', '', say('play.build'));
          btn.type = 'button';
          btn.addEventListener('click', function () { setBuild(b.id); closePanel(); });
          row.appendChild(btn);
        }
        body.appendChild(row);
      });
    }
  }
  // 지을 수 없는 까닭(글 키), 지을 수 있으면 null
  function lockReason(b) {
    if (b.where === 'anywhere') return S.me.actor === 'g' ? 'play.lockLogin' : null;
    if (!S.me.supporter) return 'play.lockSupporter';
    return S.me.lot ? null : 'play.lockLot';
  }
  // 자물쇠(24×24 선 아이콘, Lucide lock)
  function lockIcon() {
    var ns = 'http://www.w3.org/2000/svg', svg = document.createElementNS(ns, 'svg');
    svg.setAttribute('viewBox', '0 0 24 24'); svg.setAttribute('class', 'icon'); svg.setAttribute('aria-hidden', 'true');
    [['rect', { x: 3, y: 11, width: 18, height: 11, rx: 2 }], ['path', { d: 'M7 11V7a5 5 0 0 1 10 0v4' }]].forEach(function (p) {
      var e = document.createElementNS(ns, p[0]);
      Object.keys(p[1]).forEach(function (k) { e.setAttribute(k, p[1][k]); });
      svg.appendChild(e);
    });
    return svg;
  }
  function slotInfo(s) {
    var box = el('div', 'play-slot-info'), it = S.items[s.item], rc = recipeOf(s.item);
    box.appendChild(el('strong', '', itemName(s.item) + ' ×' + s.count));
    if (isMeal(s.item)) {
      var eat = el('button', '', say('play.eat'));
      eat.type = 'button'; eat.addEventListener('click', function () { doEat(s.item); });
      box.appendChild(eat);
      box.appendChild(el('p', 'play-note', rc && rc.buff ? buffLine(rc) : say('play.noBuff')));
    } else if (it) box.appendChild(el('p', 'play-note', itemTags(s.item).indexOf('tool') >= 0 ? say('codex.notSold') : say('codex.sell', it.sell)));
    return box;
  }
  // 먹은 효과: 칩마다 그 효과를 주는 요리 그림과 남은 시간(1초마다 글만 고침, 끝나면 창을 다시 그림)
  function renderBuffs(host) {
    var buffs = S.me.buffs || {}, now = serverNow(), ids = Object.keys(buffs).filter(function (k) { return buffs[k] > now; });
    if (!ids.length) return;
    var row = el('div', 'play-buffs');
    ids.forEach(function (id) {
      var chip = el('span', 'play-buff'), from = recipes().filter(function (r) { return r.buff === id; })[0], text = el('span', '');
      chip.title = say('buffDesc.' + id);
      if (from) chip.appendChild(itemIcon(from.id));
      chip.appendChild(text);
      buffChips.push({ el: text, id: id, until: buffs[id] });
      row.appendChild(chip);
    });
    host.appendChild(row);
    updateBuffChips();
  }
  function updateBuffChips() {
    var now = serverNow(), over = false;
    buffChips.forEach(function (c) { if (c.until <= now) over = true; c.el.textContent = say('buff.' + c.id) + ' ' + duration(c.until - now); });
    if (over) renderPanel();
  }

  // 요리 고르기(솥을 누르고 "요리하기"): 창고의 식재료 중 넷을 솥 칸에 넣고 요리하면 솥 옆으로 걸어가 젓는다. 만들어 본 요리면 이름을 미리 알려 준다
  var cookSpot = null, cookPicked = [];
  function openCook(s) { cookSpot = s; cookPicked = []; openPanel('cook'); }
  function renderCook(body) {
    var s = cookSpot, left = fireLeft(s), have = {};
    body.appendChild(el('p', 'play-cook-head', say('build.cook_pot') + ' · ' + (left > 0 ? say('play.fireLeft', duration(left)) : say('play.fireOut'))));
    body.appendChild(el('p', 'play-note', say('play.cookPick')));
    var pot = el('div', 'play-cook-slots');
    for (var i = 0; i < 4; i++) pot.appendChild(cookSlot(i));
    body.appendChild(pot);
    var guess = cookPicked.length === 4 ? recipeFor(cookPicked) : null;
    if (guess && (hasCodex('food:' + guess) || hasCodex('item:' + guess))) body.appendChild(el('p', 'play-note', say('play.willMake', itemName(guess))));
    S.me.slots.forEach(function (sl) { if (sl && isFood(sl.item)) have[sl.item] = (have[sl.item] || 0) + sl.count; });
    cookPicked.forEach(function (id) { have[id]--; });
    var ids = Object.keys(have);
    if (!ids.length) body.appendChild(el('p', 'play-note', say('play.noFood')));
    var grid = el('div', 'play-slots play-food');
    ids.forEach(function (id) {
      var b = el('button', 'play-slot');
      b.type = 'button'; b.title = itemName(id); b.disabled = have[id] <= 0 || cookPicked.length >= 4;
      b.appendChild(itemIcon(id)); b.appendChild(el('span', 'play-count', String(have[id])));
      b.addEventListener('click', function () { cookPicked.push(id); renderPanel(); });
      grid.appendChild(b);
    });
    body.appendChild(grid);
    if (left <= 0) body.appendChild(el('p', 'play-note', say('play.needFire')));
    var go = el('button', 'play-primary', say('play.cook'));
    go.type = 'button'; go.disabled = cookPicked.length < 4 || left <= 0;
    go.addEventListener('click', function () { var items = cookPicked.slice(); cookPicked = []; closePanel(); doCook(s, items); });
    body.appendChild(go);
  }
  // 솥 칸 하나: 넣은 것을 누르면 뺀다
  function cookSlot(i) {
    var id = cookPicked[i], b = el('button', 'play-slot' + (id ? '' : ' empty'));
    b.type = 'button'; b.disabled = !id; b.title = id ? itemName(id) : say('play.emptySlot');
    if (id) { b.appendChild(itemIcon(id)); b.addEventListener('click', function () { cookPicked.splice(i, 1); renderPanel(); }); }
    return b;
  }

  // ---------------------------------------------------------------- 도감(내 병아리 창의 단추): 픽셀 책. 왼쪽 쪽은 칸 목록, 오른쪽 쪽은 고른 것의 설명
  // 모은 적 있는 것(me.codex)만 그림·이름이 보이고, 못 찾은 것은 검은 그림자와 ???. 요리는 못 만들어 봤어도 재료 힌트 하나는 보인다
  var codexEl = document.getElementById('village-codex'), codexTab = 'items', codexPick = 0;
  var CODEX_TABS = [['items', 'codex.items', '#b8323f'], ['meals', 'codex.meals', '#c98a12'], ['creatures', 'codex.creatures', '#3f7f46']];
  // 책 테두리 그림(9조각 border-image): n×n 칸마다 색. e = 가장자리에서 몇 칸, cx·cy = 가까운 모서리에서 가로·세로 몇 칸
  function frameImage(n, colorAt) {
    var c = canvas(n, n), g = c.getContext('2d');
    for (var y = 0; y < n; y++)
      for (var x = 0; x < n; x++) {
        var cx = Math.min(x, n - 1 - x), cy = Math.min(y, n - 1 - y), col = colorAt(Math.min(cx, cy), cx, cy, cy <= cx ? y < n / 2 : x < n / 2);
        if (col) { g.fillStyle = col; g.fillRect(x, y, 1, 1); }
      }
    return 'url("' + c.toDataURL() + '")';
  }
  // 가죽 표지: 깎은 모서리·검은 테두리·밝은 위/왼쪽 어두운 아래/오른쪽·안쪽 홈·모서리 금장식
  codexEl.style.setProperty('--codex-cover', frameImage(24, function (e, cx, cy, lit) {
    if (cx + cy < 2) return null;
    if (e === 0 || cx + cy === 2) return '#2a170b';
    if (cx >= 2 && cx <= 5 && cy >= 2 && cy <= 5) return cx === 2 || cy === 2 || cx === 5 || cy === 5 ? '#8a6010' : cx === 3 && cy === 3 ? '#fff0a0' : '#e0b040';
    if (e === 1) return lit ? '#a8703e' : '#55321a';
    if (e === 6) return '#4a2a14';
    return e === 7 ? '#8a5634' : '#7a4a2a';
  }));
  // 종이 쪽: 갈색 테두리, 안쪽으로 한 칸 누런 그림자
  codexEl.style.setProperty('--codex-paper', frameImage(12, function (e, cx, cy) {
    if (cx + cy < 1) return null;
    return e === 0 ? '#7a5a30' : e === 1 ? '#e6d2a4' : '#f6ead0';
  }));
  codexEl.addEventListener('click', function (e) { if (e.target === codexEl) codexEl.close(); });
  function codexEntries(tab) {
    if (tab === 'creatures') return (S.catalog && S.catalog.creatures || []).map(function (c) {
      return { keys: ['creature:' + c.kind], name: say('creature.' + c.kind), icon: function () { return creatureIcon(c.kind); }, creature: c };
    });
    return (S.catalog && S.catalog.items || []).filter(function (i) { return (tab === 'meals') === ((i.tags || []).indexOf('meal') >= 0); }).map(function (i) {
      return { keys: tab === 'meals' ? ['food:' + i.id, 'item:' + i.id] : ['item:' + i.id], name: itemName(i.id), icon: function () { return itemIcon(i.id); }, item: i };
    });
  }
  function codexKnown(e) { return e.keys.some(hasCodex); }
  function openCodex() { codexPick = 0; renderCodex(); if (!codexEl.open) codexEl.showModal(); }
  // focus: 다시 그린 뒤 눌린 갈래('.codex-tabs')나 칸('.codex-grid')으로 초점을 돌려놓기
  function renderCodex(focus) {
    codexEl.textContent = '';
    var book = el('div', 'codex-book'), tabs = el('div', 'codex-tabs');
    CODEX_TABS.forEach(function (tb) {
      var b = el('button', '', say(tb[1]));
      b.type = 'button'; b.style.setProperty('--ribbon', tb[2]); b.setAttribute('aria-pressed', String(codexTab === tb[0]));
      b.addEventListener('click', function () { codexTab = tb[0]; codexPick = 0; renderCodex('.codex-tabs'); });
      tabs.appendChild(b);
    });
    var close = el('button', 'codex-close', say('play.close'));
    close.type = 'button'; close.addEventListener('click', function () { codexEl.close(); });
    var entries = codexEntries(codexTab), found = entries.filter(codexKnown).length;
    var left = el('section', 'codex-page'), right = el('section', 'codex-page codex-detail');
    var title = el('h2', '', say('codex.title'));
    title.id = 'codex-title';
    left.appendChild(title);
    left.appendChild(el('p', 'codex-progress', say(CODEX_TABS.filter(function (tb) { return tb[0] === codexTab; })[0][1]) + ' · ' + say('codex.progress', found + ' / ' + entries.length)));
    var grid = el('div', 'codex-grid');
    entries.forEach(function (e, i) {
      var known = codexKnown(e), b = el('button');
      b.type = 'button'; if (known) b.setAttribute('aria-label', e.name); else b.title = say('codex.unknown'); b.setAttribute('aria-pressed', String(i === codexPick));
      b.appendChild(known ? e.icon() : silhouette(e.icon()));
      b.addEventListener('click', function () { codexPick = i; renderCodex('.codex-grid'); });
      grid.appendChild(b);
    });
    left.appendChild(grid);
    if (!entries.length) left.appendChild(el('p', 'codex-locked', say('play.offline')));
    if (entries[codexPick]) codexDetail(right, entries[codexPick]);
    var spread = el('div', 'codex-spread');
    spread.appendChild(left); spread.appendChild(right);
    book.appendChild(spread); book.appendChild(tabs); book.appendChild(close);
    codexEl.appendChild(book);
    var f = focus && codexEl.querySelector(focus + ' [aria-pressed="true"]');
    if (f) f.focus();
  }
  function codexDetail(host, e) {
    var known = codexKnown(e);
    function box(label, text) { var b = el('div', 'codex-box'); b.appendChild(el('strong', '', label)); b.appendChild(el('p', '', text)); host.appendChild(b); }
    host.appendChild(known ? e.icon() : silhouette(e.icon()));
    host.appendChild(el('h3', '', known ? e.name : say('codex.unknown')));
    if (e.item) {
      var tags = e.item.tags || [], rc = recipeOf(e.item.id);
      if (known && tags.length) { var row = el('div', 'codex-tags'); tags.forEach(function (t) { row.appendChild(el('span', '', say('tag.' + t))); }); host.appendChild(row); }
      if (codexTab === 'meals') {
        box(say('codex.recipe'), !rc ? say('codex.junk') : known ? recipeText(rc) : rc.needs && rc.needs.length ? say('codex.hint', tagName(rc.needs[0][0])) : say('codex.unknown'));
        if (known) box(say('codex.effect'), rc && rc.buff ? buffLine(rc) : say('play.noBuff'));
      }
      if (known) host.appendChild(el('p', '', tags.indexOf('tool') >= 0 ? say('codex.notSold') : say('codex.sell', e.item.sell)));
    } else {
      var c = e.creature;
      box(say('codex.zone'), say('zone.' + c.zone));
      box(say('codex.drops'), (c.drops || []).map(function (d) { return hasCodex('item:' + d[0]) ? itemName(d[0]) : say('codex.unknown'); }).join(', '));
      if (c.needs) host.appendChild(el('p', '', say('codex.needs', itemName(c.needs))));
      if (known) host.appendChild(el('p', '', say('creatureDesc.' + c.kind)));
    }
    if (!known) host.appendChild(el('p', 'codex-locked', say('codex.locked')));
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

  // ---------------------------------------------------------------- 아이템 풍선: 마우스를 아이템 그림(또는 그 칸) 위에 올리면 이름과 한 줄 설명
  var tip = el('div', 'item-tip');
  tip.hidden = true;
  document.body.appendChild(tip);
  function itemUnder(target) {
    if (!target || !target.closest) return null;
    var hit = target.closest('[data-item]');
    if (hit) return hit;
    var cellEl = target.closest('button, .play-row, .play-slot');
    return cellEl ? cellEl.querySelector('canvas[data-item]') : null;
  }
  function placeTip(e) {
    var w = tip.offsetWidth, h = tip.offsetHeight, x = e.clientX + 14, y = e.clientY + 16;
    if (x + w > innerWidth - 8) x = e.clientX - w - 10;
    if (y + h > innerHeight - 8) y = e.clientY - h - 10;
    tip.style.transform = 'translate(' + Math.max(8, x) + 'px,' + Math.max(8, y) + 'px)';
  }
  document.addEventListener('pointerover', function (e) {
    if (e.pointerType !== 'mouse') return;
    var hit = itemUnder(e.target);
    if (!hit) { tip.hidden = true; return; }
    var id = hit.dataset.item, desc = TEXT['desc.' + id];
    // 열린 창(도감 등 dialog)은 맨 위 층이라 풍선도 그 안에 넣어야 위에 보인다
    var host = hit.closest('dialog[open]') || document.body;
    if (tip.parentNode !== host) host.appendChild(tip);
    tip.textContent = '';
    tip.appendChild(el('strong', '', itemName(id)));
    if (desc) tip.appendChild(el('span', '', desc));
    tip.hidden = false;
    placeTip(e);
  });
  document.addEventListener('pointermove', function (e) { if (!tip.hidden) { if (!itemUnder(e.target)) tip.hidden = true; else placeTip(e); } });
  document.addEventListener('pointerdown', function () { tip.hidden = true; });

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
    if (!still) drawSparkles(sctx, now, view);
    // 세운 것과 움직이는 것: 발 자리가 위인 것부터(같으면 움직이는 것이 앞). 동물 자리는 화면 밖이어도 매번 셈(누를 때 씀)
    var moving = dynamicStanding.slice(), st = serverNow();
    cropDraws(t, moving);
    beasts.forEach(function (b) {
      beastAt(b, st);
      if (b.hidden || b.x < view.x0 - 10 || b.x > view.x1 + 10 || b.y < view.y0 || b.y > view.y1 + 16) return;
      moving.push({ base: b.y, draw: function (ctx) { drawBeast(ctx, b, t); } });
    });
    all.forEach(function (c) {
      var base = c.seat ? c.seat[1] + 8 : c.y;
      moving.push({ base: base + 0.5, draw: function (ctx) { drawChick(ctx, c, t); } });
    });
    moving.sort(function (p, q) { return p.base - q.base; });
    var mi = 0;
    for (var i = 0; i < standing.length; i++) {
      var o = standing[i];
      while (mi < moving.length && moving[mi].base <= o.base) moving[mi++].draw(sctx, t);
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
    for (; mi < moving.length; mi++) moving[mi].draw(sctx, t);
    drawJobs(sctx);
    // 다 된 청사진이 있으면 서버에서 새로 받기(몇 초에 한 번)
    if (S.jobs.length && now - jobRefreshAt > 3000 && S.jobs.some(function (j) { return j.end_ms <= serverNow(); })) { jobRefreshAt = now; refresh(); }
    world.overhead.forEach(function (d) { paint(sctx, spriteAt(d[0], step), d[1], d[2]); });
    butterflies.forEach(function (b) { if (!b.gone) drawButterfly(sctx, b, now); });
    drawPoofs(sctx, now);
    // 누른 타일 표시(동물은 움직이니 타일 대신 설명만 따라다님)
    var heldBeast = infoTarget && !info.hidden && infoTarget.type === 'creature' ? infoTarget.b : null;
    if (infoTarget && !info.hidden && !heldBeast) {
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
      var ip = heldBeast ? toScreen(heldBeast.x, heldBeast.y - 12 - heldBeast.lift) : toScreen(infoAt.x * T + T / 2, infoAt.y * T);
      info.style.transform = 'translate(' + Math.round(ip.x) + 'px,' + Math.round(ip.y - 6) + 'px) translate(-50%,-100%)';
      if (Math.floor(now / 1000) !== infoTick) { infoTick = Math.floor(now / 1000); renderInfo(); }
    }
    if (Math.floor(now / 1000) !== chipTick) { chipTick = Math.floor(now / 1000); if (!panel.hidden && buffChips.length) updateBuffChips(); }
    if (now - spotSavedAt > 2000) { spotSavedAt = now; saveSpot(); }
    requestAnimationFrame(frame);
  }
  var infoTick = 0, chipTick = 0, spotSavedAt = 0, jobRefreshAt = 0;
  requestAnimationFrame(frame);
})(document.currentScript);
