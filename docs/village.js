// 칙셀 마을(후원자 마을, village.html — 위 막대의 노란 "칙셀 마을" 메뉴 항목으로 온다). 모두가 같은 마을을 본다.
// 지도: 앱의 village-unified.chickxel을 tools/VillageExport가 내보낸 world.json·world.png(앱과 같은 그리는 차례, 걸을 수 있는 곳, 놀 거리 자리, 지을 것 그림).
// 마을 상태(나무·새싹·덤불·작물·길·건물·후원자 땅)와 내 창고·코인은 서버(/api/village/*): 처음과 10초마다 받고, 행동할 때마다 그 결과로 고친다.
// 조작: 방향키·WASD(휴대폰은 화면을 끌면 조이스틱)로 걷고, 물건·타일을 누르면 무엇인지와 할 수 있는 일이 뜬다 — 고르면 걸어가서 한다.
// 내 병아리를 누르면 창고(칸마다 10개, 버릴 수 없고 하루 한 번 모두 팔기 — 도구는 남김, 요리는 눌러서 먹기), 상점(원재료·도구), 알아서 할 일(낚시·농사·나무 캐기·채집), 짓기, 도감이 나온다.
// 짓기: 게스트는 못 하고, 로그인하면 남의 땅이 아닌 곳에 흙길·돌길, 후원자는 고른 내 땅 안에서 무엇이든. 후원자 병아리(공개 주민)는 알아서 돌아다닌다.
// 목장에는 양·닭 무리가 돌아다니고, 솥·모닥불에 젤로 불을 피워 재료 넷으로 요리한다.
// 숲속 동굴(world.cave)로 들어가면 지하 던전: 물약·무기 상인, 승강기로 1~3층, 서버가 한 번에 셈한 싸움을 차례대로 다시 보여 준다.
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
  // 동굴 입구: {x, y(아래 가운데 입구 칸), door(병아리가 서서 들어가는 px 점)}. 없으면 동굴도 없다
  var cave = world.cave && world.cave.door ? world.cave : null;
  var mine = world.mine && world.mine.door ? world.mine : null;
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
      throw { code: code, error: data && data.error, detail: d };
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
      dead: 'play.dead', no_fire: 'play.noFire', not_food: 'play.notFood', not_cook: 'play.notCook', potion_full: 'dungeon.potionFull', floor_locked: 'dungeon.floorLocked',
      no_pickaxe: 'mine.noPickaxe', not_anvil: 'craft.notAnvil' }[code] || 'play.offline');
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
    // 마을에는 양·닭만(예전 서버가 슬라임을 보내도 그리지 않음 — 슬라임은 동굴에)
    setupBeasts((data.catalog.creatures || []).filter(function (c) { return BEAST[c.kind]; }));
    applyMe(data.me);
    // 후원자: 자리를 비운 동안 서버가 대신 한 알아서 할 일
    var away = data.me && data.me.offline_gained || [];
    if (away.length) toast(say('play.away') + ' ' + away.map(function (g) { return itemName(g.item) + ' ×' + g.count; }).join(', '));
    syncGhosts(data.ghosts || []);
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
    if (scene) dunMeChanged();
  }
  var online = false;
  async function refresh() {
    try {
      applyWorld(await api('/api/village/world'));
      online = true;
      // 게스트 쿠키를 받은 첫 응답 뒤에 "여기 있음"을 알리기 시작(먼저 보내면 쿠키가 둘로 갈림)
      if (!presenceStarted) { presenceStarted = true; heartbeat(); setInterval(heartbeat, HERE_MS); }
    } catch (e) {
      if (online || !S.me) toast(errorText(e));
      online = false;
    }
  }
  refresh();
  setInterval(function () { if (!document.hidden) refresh(); }, 10000);
  document.addEventListener('visibilitychange', function () { if (!document.hidden) refresh(); });

  // 마을에 있음 알리기: 1분마다 "여기 있음"(숨긴 탭에서도), 페이지를 닫으면 "나감", 12시간 동안 아무것도 안 하면(누르기·키·휠 없음) 나간 것으로.
  // 다른 사람 화면에는 주민이 아닌 사람이 유령 병아리로 보인다(서버는 3분 넘게 소식이 없으면 뺌)
  var HERE_MS = 60000, IDLE_MS = 12 * 3600000, activeAt = Date.now(), here = false, presenceStarted = false;
  function presence(on, keep) {
    here = on;
    fetch('/api/village/presence', { method: 'POST', keepalive: !!keep, credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'chickxel' }, body: JSON.stringify({ here: on }) }).catch(function () { /* 다음 번에 */ });
  }
  function heartbeat() {
    if (Date.now() - activeAt < IDLE_MS) presence(true);
    else if (here) presence(false);
  }
  ['pointerdown', 'keydown', 'wheel'].forEach(function (type) {
    window.addEventListener(type, function () { activeAt = Date.now(); if (presenceStarted && !here) presence(true); }, { passive: true });
  });
  window.addEventListener('pagehide', function () { if (here) presence(false, true); });
  window.addEventListener('pageshow', function (e) { if (e.persisted && presenceStarted) { activeAt = Date.now(); presence(true); } });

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
  // 마을이 바뀜: 동굴·광산 방 안이면 마을 지도로 잠깐 바꿔 끼워 고친 뒤 되돌린다
  function worldChanged() {
    if (!scene) { worldChangedVillage(); return; }
    var room = scene.map;
    useMap(villageMap); worldChangedVillage(); useMap(room);
  }
  function worldChangedVillage() {
    var g = buildGround.getContext('2d');
    g.clearRect(0, 0, WW, WH);
    blocked.set(baseBlocked);
    // 없어진 지도 나무(그루터기를 파냈거나 그 자리에 새싹이 남): 줄기 자리를 다시 걷게 연다(VillageExport가 막은 BlockRect(cx - 4, 기준선 - 5, 8, 5))
    world.trees.forEach(function (tr, k) {
      var st = treeState(k);
      if (!st || st.state !== 'gone') return;
      for (var gy = Math.floor((tr[2] - 5) / G); gy <= Math.floor((tr[2] - 1) / G); gy++) {
        for (var gx = Math.floor((tr[1] - 4) / G); gx <= Math.floor((tr[1] + 3) / G); gx++) blocked[gy * GW + gx] = 0;
      }
    });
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
      if (!a) {
        // 내보낸 그림이 아직 없는 것(모루)은 코드로 그린다
        if (CODE_BUILD[b.kind]) { dynamicStanding.push({ base: b.y * T + T - 1, draw: function (ctx) { CODE_BUILD[b.kind](ctx, b.x * T + 8, b.y * T + 14); } }); blockCell(b.x, b.y, 2); }
        return;
      }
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

  // ---------------------------------------------------------------- 양·닭(서버는 잡힌 것만 안다)
  // 자리는 id와 서버 시각만으로 정해진다(주민 일정 residentAt처럼) — 새로고침해도, 다른 사람 화면에서도 같은 자리.
  // 종류마다 사는 목장이 하나: 양은 가장 서쪽, 닭은 가장 남쪽 목장(zones.meadow의 네모). 한 종류는 모두 한 무리로 뭉쳐 아주 천천히 걷다 멈춰 풀을 뜯는다
  // (무리 가운데는 5분마다 그 목장 안에서 옮김). 모두 길 찾기로 걸을 수 있는 땅만 지난다(물·나무 위로 가지 않음). 슬라임은 동굴(던전)에만 산다
  var BEAST = { sheep: { slot: 30000, rad: 22, walk: 0.5, speed: 5, home: 'west' }, chicken: { slot: 24000, rad: 16, walk: 0.4, speed: 6, home: 'south' } };
  // 목장 네모들 중 한쪽 끝(west = 왼쪽 변이 가장 왼쪽, south = 아래 변이 가장 아래). 같으면 넓은 쪽
  function homeRect(rects, side) {
    var edge = function (r) { return side === 'west' ? r[0] : -(r[1] + r[3]); };
    return rects.slice().sort(function (p, q) { return edge(p) - edge(q) || q[2] * q[3] - p[2] * p[3]; })[0];
  }
  var HERD_MS = 300000;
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
      var own = [homeRect(rects, o.home)];
      for (var n = 0; n < c.count; n++)
        beasts.push({ id: c.kind + ':' + n, kind: c.kind, rects: own, flock: 0, seed: nameSeed(c.kind + ':' + n),
          k: null, from: null, to: null, path: null, x: 0, y: 0, face: -1, moving: false, hidden: true });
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
  // k번째 칸의 목적지: 제 무리 가운데 둘레
  function beastPoint(b, k) {
    var o = BEAST[b.kind], home = herdCenter(b, Math.floor(k * o.slot / HERD_MS));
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
  // 서버 시각 st의 자리·모습: 칸 앞쪽에 아주 천천히 걷고 나머지는 그 자리에서 쉰다
  function beastAt(b, st) {
    var o = BEAST[b.kind], k = Math.floor(st / o.slot);
    if (b.k !== k) {
      b.from = beastPoint(b, k - 1); b.to = beastPoint(b, k); b.k = k;
      b.path = b.from && b.to ? beastPath(b.from, b.to) : null;
    }
    b.hidden = !b.path || (S.creatures[b.id] || 0) > st;
    if (b.hidden) return;
    var ms = st - k * o.slot, len = b.path.len;
    // 걷는 시간: 정한 속도로 걸리는 만큼(칸의 95%까지)
    var walkMs = Math.min(o.slot * 0.95, Math.max(o.slot * ((o.walk || 0.3) + hash(b.seed & 0xffff, k) * 0.1), len / o.speed * 1000));
    var p = Math.min(1, ms / walkMs);
    b.moving = p < 1 && len > 1;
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
  // 동굴 몬스터(슬라임 셋): (x, y) = 발 밑 가운데, w·h = 몸 크기. o.squash 1 = 납작·-1 = 길쭉, o.lift = 뜬 높이, o.flash = 맞은 순간 하얗게
  // 슬라임은 초록, 독슬라임은 보라(점박이·찡그린 눈썹·올라가는 거품), 슬라임 왕은 크고 파랗고 왕관을 썼다
  var BLOB = { slime: ['#2f7d32', '#74d45e', '#5cbf4a', '#d8ffc8'], poison_slime: ['#4a2370', '#a46ad8', '#8a4fc0', '#f0d8ff'], king_slime: ['#1d4f8a', '#5fa8f0', '#4a8ad8', '#e0f0ff'] };
  function drawMonster(ctx, kind, x, y, w, h, o) {
    o = o || {};
    var c = BLOB[kind] || BLOB.slime, lift = o.lift || 0, t = o.t || 0;
    if (o.squash > 0) { w = Math.round(w * 1.15); h = Math.round(h * 0.8); } else if (o.squash < 0) { w = Math.round(w * 0.88); h = Math.round(h * 1.15); }
    var top = Math.round(y - lift) - h, sw = Math.max(4, Math.round(w * 0.8 - lift)), u = Math.max(1, Math.round(w / 12));
    function R(col, rx, ry, rw, rh) { ctx.fillStyle = col; ctx.fillRect(rx, ry, rw || 1, rh || 1); }
    R('rgba(12,10,8,0.35)', x - (sw >> 1), y - 1, sw, 2);
    for (var r = 0; r < h; r++) {
      var hw = Math.max(1, Math.round(w / 2 * Math.sqrt(1 - Math.pow((h - 1 - r) / h, 2))));
      R(o.flash ? '#ffffff' : c[0], x - hw, top + r, hw * 2, 1);
      if (r > 0 && r < h - 1 && hw > 1) R(o.flash ? '#ffffff' : r >= h - Math.max(3, Math.round(h / 4)) ? c[2] : c[1], x - hw + 1, top + r, hw * 2 - 2, 1);
    }
    var ey = top + Math.round(h * 0.5) - u, ex = Math.max(2, Math.round(w * 0.22));
    if (!o.flash) {
      R(c[3], x - Math.round(w / 4) - u, top + 2 * u, 2 * u, u);
      if (kind === 'poison_slime') [[-0.3, 0.75], [0.25, 0.8], [0.05, 0.35]].forEach(function (s) { R(c[0], x + Math.round(s[0] * w), top + Math.round(s[1] * h), u, u); });
    }
    R('#1a1a24', x - ex, ey, u, 2 * u); R('#1a1a24', x + ex - u, ey, u, 2 * u);
    if (kind === 'poison_slime') {
      R('#1a1a24', x - ex - u, ey - 2 * u, 2 * u, u); R('#1a1a24', x + ex - u, ey - 2 * u, 2 * u, u);
      for (var k = 0; k < 3; k++) {
        var age = (t / 1300 + k / 3) % 1;
        R('rgba(205,160,255,' + (0.9 * (1 - age)).toFixed(2) + ')', x + Math.round((k - 1) * w / 4 + Math.sin(age * 6 + k) * u), Math.round(top - age * 6 * u), u, u);
      }
    }
    if (kind === 'king_slime') {
      // 웃는 입과 왕관(띠 + 뾰족 셋 + 보석)
      R('#1a1a24', x - ex + u, ey + 3 * u, 2 * (ex - u), u);
      var cw = Math.max(7, Math.round(w * 0.5)), ch = Math.max(4, Math.round(h * 0.4)), cx0 = x - (cw >> 1), cy0 = top - ch + u;
      R('#8a6010', cx0, cy0 + ch - 2 * u, cw, 2 * u); R('#e0a820', cx0, cy0 + ch - 2 * u, cw, u);
      [cx0, x - (u >> 1), cx0 + cw - u].forEach(function (sx, i) {
        var sh = i === 1 ? ch : ch - u;
        R('#e0a820', sx, cy0 + ch - sh, u, sh - u); R('#ffe27a', sx, cy0 + ch - sh, u, u);
      });
      R('#e0453a', x - (u >> 1), cy0 + ch - 2 * u, u, u); R('#3b6fd8', cx0 + u, cy0 + ch - 2 * u, u, u); R('#3b6fd8', cx0 + cw - 2 * u, cy0 + ch - 2 * u, u, u);
    }
  }
  function drawBeast(ctx, b, t) {
    var x = Math.round(b.x), y = Math.round(b.y);
    ctx.fillStyle = 'rgba(12,28,8,0.35)'; ctx.fillRect(x - 5, y - 1, 10, 2);
    var step = b.moving ? Math.floor(t / 150) % 2 : -1, rest = !b.moving && (t + b.seed % 5000) % 5000 < (b.kind === 'sheep' ? 2200 : 700);
    (b.kind === 'sheep' ? drawSheep : drawHen)(ctx, x, y, b.face, step, rest);
  }
  function creatureIcon(kind) {
    var c = canvas(20, 20), g = c.getContext('2d');
    if (kind === 'sheep') drawSheep(g, 10, 16, -1, -1, false);
    else if (kind === 'chicken') drawHen(g, 10, 16, -1, -1, false);
    else if (kind === 'king_slime') drawMonster(g, kind, 10, 19, 17, 11);
    else drawMonster(g, kind, 10, 17, 13, 9, { t: 400 });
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
  // 모루(내보낸 그림이 없을 때 쓰는 코드 그림): (bx, by) = 밑 가운데. 나무 받침 위 쇠 모루, 뿔은 왼쪽
  function drawAnvil(ctx, bx, by) {
    function P(c, x, y, w, h) { ctx.fillStyle = c; ctx.fillRect(bx + x, by + y, w || 1, h || 1); }
    P('rgba(12,28,8,0.35)', -6, -1, 12, 2);
    P('#6e4126', -5, -6, 10, 5); P('#8a5a32', -5, -6, 10, 1); P('#4a2c16', -5, -2, 10, 1); P('#a5683b', -3, -5, 1, 3);
    P('#2b2f36', -3, -9, 6, 3);
    P('#3d424a', -6, -12, 12, 3); P('#7d838c', -6, -12, 12, 1); P('#3d424a', -8, -12, 2, 2); P('#3d424a', -9, -12, 1, 1); P('#5a606a', 4, -11, 2, 2);
  }
  // 코드로 그리는 지을 것: 서 있는 그림·청사진·아이콘에 쓴다(내보낸 그림이 오면 그쪽이 먼저)
  var CODE_BUILD = { anvil: drawAnvil, cook_pot: function (ctx, bx, by) { drawCook(ctx, bx, by, false, 0); } };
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
  // 내 병아리 자리는 브라우저에 남겨 새로고침해도 그 자리에서 다시 시작(지도 크기가 바뀌면 키를 바꿔 예전 자리를 버림)
  var SPOT_KEY = 'chickxel.village.me.' + world.height;
  function savedSpot() {
    try { var v = JSON.parse(localStorage.getItem(SPOT_KEY)); if (v && reachable(v[0], v[1])) return { x: v[0], y: v[1] }; } catch (e) { /* 처음 */ }
    return null;
  }
  function saveSpot() {
    // 동굴·광산 안이면 들어갔던 입구 앞을 남긴다
    var door = scene && (dun.place === 'mine' ? mine : cave).door, p = door ? { x: door[0], y: door[1] } : me.seat && me.back ? me.back : me;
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
  // 같이 있는 다른 방문자(주민 아님): 서버가 준 id마다 유령 병아리 하나, 주민처럼 id로 정해진 길을 마을 들어오는 곳 둘레에서 돌아다닌다(이름표 없음)
  var ghosts = [];
  function syncGhosts(ids) {
    var keep = ghosts.filter(function (g) { return ids.indexOf(g.id) >= 0; });
    ids.forEach(function (id) {
      if (keep.some(function (g) { return g.id === id; })) return;
      var g = makeChick('ghost:' + id, false);
      g.id = id; g.ghost = true; g.home = { x: world.spawn[0], y: world.spawn[1] };
      keep.push(g);
    });
    ghosts = keep;
  }
  function chicks() { return [me].concat(residents, ghosts); }
  function seatTaken(seat, who) { return chicks().some(function (c) { return c !== who && c.seat === seat; }); }

  // 할 일 하나: 걸어가서(approach) 그림(kind, 시간)을 보인 뒤 서버에 알린다(server) — 내 병아리만 서버, 주민은 흉내만
  var ACT_MS = { fish: [2400, 5000], net: [500, 500], plant: [900, 900], water: [1500, 1500], harvest: [600, 600], chop: [1800, 1800], gather: [1000, 1000],
    hop: [1200, 1200], sit: [6000, 12000], sleep: [8000, 16000], attack: [700, 700], light: [900, 900], cook: [1800, 1800], dig: [520, 520], shovel: [1500, 1500] };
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
    else if (body.kind === 'chop' || body.kind === 'dig') S.trees[body.tree] = change;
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
      if (!bt.hidden && Math.abs(wx - bt.x) < 8 && wy < bt.y + 2 && wy > bt.y - 12) return { type: 'creature', b: bt };
    }
    // 동굴 입구(2×2칸, cave.x·y = 왼쪽 아래 입구 칸; 그림은 왼쪽으로 4px 더 넓음): 세운 것보다 먼저 본다
    if (cave && wx >= cave.x * T - 4 && wx < (cave.x + 2) * T && wy >= (cave.y - 1) * T && wy < (cave.y + 1) * T) return { type: 'cave' };
    if (mine && wx >= mine.x * T - 4 && wx < (mine.x + 2) * T && wy >= (mine.y - 1) * T && wy < (mine.y + 1) * T) return { type: 'mine' };
    for (var k = 0; k < butterflies.length; k++) { var b = butterflies[k]; if (!b.gone && dist(wx, wy, b.x, b.y) < 6) return { type: 'butterfly', b: b }; }
    // 세운 것(그림 사각형 안, 앞에 그려지는 것 먼저)
    for (var i = standing.length - 1; i >= 0; i--) {
      var o = standing[i], r = sprites[spriteAt(o.id, 0)];
      if (wx < o.x || wy < o.y || wx >= o.x + r[2] || wy >= o.y + r[3]) continue;
      if (treeOfDraw[i] !== undefined) {
        var gone = treeState(treeOfDraw[i]);
        if (gone && gone.state === 'gone') continue;
        return { type: 'tree', id: 'm' + treeOfDraw[i], tree: world.trees[treeOfDraw[i]] };
      }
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
    var anvil = S.builds['object:' + key(cx, cy)];
    if (anvil && anvil.kind === 'anvil') return { type: 'anvil', build: anvil };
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
    if (t.type === 'room') return t.obj.info();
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
      var bt = t.b, gone = (S.creatures[bt.id] || 0) - now;
      if (gone > 0) lines.push(say('play.respawn', duration(gone)));
      else acts.push([say('play.hunt'), function () { doHunt(bt); }]);
      return { title: say('creature.' + bt.kind), lines: lines, acts: acts };
    }
    // 동굴·광산: 걸어가 입구 앞(door)에 서면 그 장면으로. 서버가 아직 안 알려 주면(catalog.dungeon·catalog.mine 없음) 닫혀 있다
    if (t.type === 'cave') {
      if (!S.catalog || !S.catalog.dungeon) return { title: say('dungeon.cave'), lines: [say('dungeon.closed')], acts: [] };
      return { title: say('dungeon.cave'), lines: [], acts: [[say('dungeon.enter'), function () { walkTo(me, cave.door[0], cave.door[1], function () { openScene('cave'); }); }]] };
    }
    if (t.type === 'mine') {
      if (!S.catalog || !S.catalog.mine) return { title: say('mine.title'), lines: [say('mine.closed')], acts: [] };
      return { title: say('mine.title'), lines: [], acts: [[say('dungeon.enter'), function () { walkTo(me, mine.door[0], mine.door[1], function () { openScene('mine'); }); }]] };
    }
    // 모루: 내 땅의 내 모루만 쓸 수 있다(옆에 서서 제작 창)
    if (t.type === 'anvil') {
      var ab = t.build, mineAnvil = ab.mine || myLotCell(ab.x, ab.y);
      lines.push(owner(ab.x, ab.y));
      if (mineAnvil) acts.push([say('craft.open'), function () { walkTo(me, ab.x * T + T / 2 + (me.x < ab.x * T + T / 2 ? -12 : 12), ab.y * T + 14, function () { openCraft(ab); }); }]);
      else lines.push(say('craft.notMine'));
      return { title: say('build.anvil'), lines: lines, acts: acts };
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
      if (st && st.state === 'stump') {
        if (!othersLot(tx, ty)) acts.push([say('play.dig'), function () { doStump(t); }]);
        return { title: say('play.stump'), lines: [owner(tx, ty)], acts: acts };
      }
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
      var c = S.crops[key(t.x, t.y)], canFarm = !othersLot(t.x, t.y);
      if (!c) { lines.push(say('play.emptyPlot')); if (canFarm) acts.push([say('play.plant'), function () { doPlot(t, 'plant'); }]); }
      else {
        var stage = cropStage(c);
        lines.push(itemName(c.kind) + ' — ' + (stage === 3 ? say('play.ripe') : say('play.growing', duration(cropLeft(c)))));
        if (canFarm && stage === 3) acts.push([say('play.harvest'), function () { doPlot(t, 'harvest'); }]);
        if (canFarm && stage < 3 && c.watered_stage < stage) acts.push([say('play.water'), function () { doPlot(t, 'water'); }]);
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
  // 코드로 그리는 지을 것의 파란 청사진 그림(16×16, 한 번 그려 둠)
  var codeBlueCache = {};
  function codeBlue(kind) {
    if (codeBlueCache[kind]) return codeBlueCache[kind];
    var c = canvas(T, T), g = c.getContext('2d');
    CODE_BUILD[kind](g, 8, 14);
    g.globalCompositeOperation = 'source-atop'; g.fillStyle = 'rgba(90,170,255,0.8)'; g.fillRect(0, 0, T, T);
    return (codeBlueCache[kind] = c);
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
      else if (j.op === 'build' && CODE_BUILD[j.kind]) { ctx.globalAlpha = 0.7; ctx.drawImage(codeBlue(j.kind), x, y); ctx.globalAlpha = 1; }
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
  function doStump(t) {
    var cx = t.tree[1], base = t.tree[2];
    walkTo(me, cx + (me.x < cx ? -8 : 8), base + 2, function () {
      startAct(me, 'shovel', { face: me.x < cx ? EAST : WEST, done: function () { serverAct({ kind: 'dig', tree: t.id }); } });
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
    // 동굴·광산 방에서 싸우거나 승강기가 움직이는 동안(scene.lock)은 직접 움직이지 못함
    if (!(scene && scene.lock) && keysMove(c, dt)) return;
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
    if (scene) return;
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
    // 마을 주민(후원자)이 아닌 사람(게스트·로그인만 한 사람)의 병아리(내 것과 같이 있는 방문자): 유령처럼 반투명·푸르스름하게 둥둥 떠다닌다(다리 안 움직임, 그림자 옅게)
    var ghost = c.ghost || c.me && S.me && !S.me.supporter;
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
    } else if (a.kind === 'shovel') {
      // 삽: 앞쪽 땅에 꽂았다 떠내기를 장마다 되풀이
      var sd = c.face === WEST ? -1 : 1, push = Math.floor(t / 250) % 2, bx = x + sd * 7, by = y - 1 + push * 2;
      ctx.fillStyle = '#8a5a32'; line(ctx, x + sd * 2, y - 9 + push * 2, bx, by - 3);
      ctx.fillStyle = '#9aa3ad'; ctx.fillRect(bx - 1, by - 3, 3, 3);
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
    } else if (a.kind === 'dig') {
      // 곡괭이: 머리 위로 들었다가 보는 쪽으로 내려찍기(60%에서 맞음)
      var dv = DIR[c.face], sw = Math.min(1, p / 0.6), side = dv[0] !== 0, hx2 = x + dv[0] * 3, hy2 = y - 7 + dv[1] * 2;
      var ex2 = hx2 + (side ? dv[0] * (2 + sw * 8) : (1 - sw) * -3), ey2 = hy2 - (1 - sw) * 10 + (side ? sw * 4 : dv[1] * sw * 8);
      ctx.fillStyle = '#8a5a32'; line(ctx, hx2, hy2, ex2, ey2);
      ctx.fillStyle = a.opts.head || '#9aa3ad';
      if (side) line(ctx, ex2, ey2 - 3, ex2 - dv[0], ey2 + 3); else line(ctx, ex2 - 3, ey2, ex2 + 3, ey2 + 1);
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
    else if (CODE_BUILD[id]) CODE_BUILD[id](g, 10, 17);
    c.dataset.item = id;
    return c;
  }
  // 새 아이템 그림(20×20): p(색, x, y, 너비, 높이) = 네모, o(색, 가운데 x, y, 반지름) = 둥근 덩이
  function ingot(p, base, light, dark) {
    p(dark, 7, 5, 7); p(dark, 6, 6); p(dark, 5, 7); p(dark, 4, 8); p(dark, 14, 6); p(dark, 15, 7); p(dark, 16, 8);
    p(light, 7, 6, 7); p(light, 6, 7, 9); p(light, 5, 8, 11);
    p(base, 4, 9, 13, 5); p(dark, 3, 9, 1, 5); p(dark, 17, 9, 1, 5); p(dark, 4, 14, 13); p('#ffffff', 8, 7, 3);
  }
  // 곡괭이: 왼쪽 아래에서 오른쪽 위로 자루, 끝에 휜 머리(head·light·dark = 머리 색)
  function pickaxe(p, head, light, dark) {
    for (var i = 0; i <= 10; i++) { p('#8a5a32', 3 + i, 17 - i); p('#5a3420', 4 + i, 17 - i); }
    [[4, 5], [5, 4], [6, 3], [7, 3], [8, 3], [9, 3], [10, 4], [11, 4], [12, 5], [13, 5], [14, 6], [15, 7], [15, 8], [16, 9], [16, 10], [17, 11], [17, 12]].forEach(function (q, k) {
      p(dark, q[0], q[1] + 1); p(head, q[0], q[1]); if (k > 3 && k < 9) p(light, q[0], q[1]);
    });
    p(dark, 12, 6, 2, 2);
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
    potion_small: function (p) {
      p('#8a5a32', 8, 3, 4, 2); p('#5a6a78', 8, 5, 4, 2); p('#c8d4dc', 9, 5, 2, 2);
      p('#5a6a78', 6, 7, 8, 11); p('#c8d4dc', 7, 8, 6, 9); p('#ff6b6b', 7, 11, 6, 6); p('#ffb0b0', 7, 11, 6, 1); p('#ffffff', 7, 9, 1, 4); p('#c8404a', 7, 16, 6, 1);
    },
    potion_medium: function (p, o) {
      p('#8a5a32', 8, 1, 4, 2); p('#5a6a78', 8, 3, 4, 4); p('#c8d4dc', 9, 3, 2, 4);
      o('#5a6a78', 10, 12, 7); o('#c8d4dc', 10, 12, 6); o('#e0303a', 10, 13, 5); p('#c8d4dc', 4, 8, 12, 3); p('#ff7a7a', 5, 11, 10, 1);
      p('#ffffff', 6, 9, 1, 4); p('#ffffff', 7, 8, 2, 1); p('#a01a28', 7, 17, 6, 1);
    },
    potion_large: function (p) {
      p('#6e4126', 7, 0, 6, 3); p('#a5683b', 8, 0, 4, 1); p('#5a6a78', 7, 3, 6, 3); p('#e0b040', 6, 5, 8, 2); p('#fff0a0', 7, 5, 2, 1);
      p('#5a6a78', 3, 7, 14, 12); p('#5a6a78', 4, 6, 12, 1); p('#c8d4dc', 4, 7, 12, 11); p('#b0103a', 4, 10, 12, 8); p('#e0405a', 4, 10, 12, 1);
      p('#ffffff', 5, 8, 1, 5); p('#ffffff', 13, 12, 1, 1); p('#ffe0e8', 12, 11, 1, 1); p('#ffe0e8', 14, 11, 1, 1); p('#ffe0e8', 13, 10, 1, 1); p('#ffe0e8', 13, 13, 1, 1);
    },
    poison_gel: function (p, o) {
      o('#4a2370', 10, 12, 6); o('#a46ad8', 10, 12, 5); p('#4a2370', 4, 17, 13); p('#f0d8ff', 7, 9, 2); p('#8a4fc0', 11, 14, 3, 2);
      p('#4a2370', 15, 2, 3, 3); p('#c79af0', 16, 3); p('#4a2370', 12, 4, 2, 2); p('#c79af0', 12, 4); p('#7a3ab0', 6, 18, 2, 2);
    },
    slime_crown: function (p) {
      [4, 9, 14].forEach(function (x, i) { var h = i === 1 ? 7 : 5; p('#8a6010', x - 1, 13 - h, 4, h); p('#e0a820', x, 13 - h, 2, h); p('#ffe27a', x, 12 - h, 2, 1); });
      p('#8a6010', 2, 12, 16, 6); p('#e0a820', 3, 12, 14, 5); p('#ffe27a', 3, 12, 14, 1);
      p('#e0453a', 5, 14, 2, 2); p('#3b6fd8', 9, 14, 2, 2); p('#e0453a', 13, 14, 2, 2); p('#ffffff', 9, 14);
      p('#74d45e', 6, 17, 4, 2); p('#74d45e', 7, 19, 2, 1); p('#2f7d32', 6, 18, 1, 1); p('#d8ffc8', 7, 17);
    },
    copper: function (p, o) {
      p('rgba(0,0,0,0.25)', 5, 17, 11, 1);
      o('#8a4a1a', 10, 11, 6); o('#c8743a', 10, 11, 5); o('#e08a4a', 9, 10, 3);
      p('#f0b070', 7, 7, 3, 2); p('#ffe0b8', 7, 7); p('#8a4a1a', 12, 13, 2, 1); p('#8a4a1a', 8, 14, 1, 1); p('#a85a2a', 13, 9, 1, 2);
    },
    diamond: function (p) {
      [[5, 7, 6], [6, 6, 8], [7, 5, 10], [8, 4, 12]].forEach(function (r) { p(r[0] < 8 ? '#c8f8ff' : '#6ae0f0', r[1], r[0], r[2]); });
      [[9, 4, 12], [10, 5, 10], [11, 6, 8], [12, 7, 6], [13, 8, 4], [14, 9, 2]].forEach(function (r) { p('#3ab8d0', r[1], r[0], r[2]); p('#6ae0f0', r[1], r[0], Math.max(1, r[2] >> 1)); });
      p('#2a8aa0', 4, 8, 12); p('#2a8aa0', 9, 9, 2, 6); p('#ffffff', 8, 5, 2); p('#ffffff', 6, 7); p('#ffffff', 16, 3); p('#ffffff', 15, 2, 3, 1); p('#ffffff', 16, 1, 1, 3);
    },
    wood_pickaxe: function (p) { pickaxe(p, '#c08a52', '#e0b880', '#6e4126'); },
    stone_pickaxe: function (p) { pickaxe(p, '#9aa3ad', '#c8ced6', '#5a606a'); },
    iron_pickaxe: function (p) { pickaxe(p, '#dfe5ec', '#ffffff', '#7d838c'); },
    diamond_pickaxe: function (p) { pickaxe(p, '#6ae0f0', '#c8f8ff', '#2a8aa0'); },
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
  // 마을: 화면이 지도 밖을 보지 않게(가장 멀리 = 지도가 화면을 꽉 채울 때). 동굴·광산 방: 방 전체가 화면에 들어올 때까지 멀리 볼 수 있고,
  // 방이 화면보다 작은 쪽은 가운데에 두고 바깥은 어두운 동굴 색으로 둔다
  function minZoom() { return scene ? Math.min(vw / WW, vh / WH) * 0.96 : Math.max(vw / WW, vh / WH); }
  function fitZoom() { return Math.min(8, Math.max(minZoom(), Math.min(vw / WW, vh / WH) * 1.02)); }
  function clamp() {
    cam.z = Math.min(8, Math.max(minZoom(), cam.z));
    var hw = vw / 2 / cam.z, hh = vh / 2 / cam.z;
    cam.x = hw * 2 >= WW ? WW / 2 : Math.min(WW - hw, Math.max(hw, cam.x));
    cam.y = hh * 2 >= WH ? WH / 2 : Math.min(WH - hh, Math.max(hh, cam.y));
  }
  function resize() {
    // 방 전체를 보던 중이면 화면 크기가 바뀌어도 계속 방 전체를 보게
    var wasFit = scene && cam.z <= minZoom() * 1.001;
    dpr = window.devicePixelRatio || 1;
    var rect = screen.getBoundingClientRect();
    vw = rect.width; vh = rect.height; offX = rect.left; offY = rect.top;
    screen.width = Math.round(vw * dpr); screen.height = Math.round(vh * dpr);
    if (wasFit) cam.z = minZoom();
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
  function fit() {
    if (scene) { cam.z = minZoom(); clamp(); return; }
    follow = null; goal = { x: WW / 2, y: WH / 2, z: fitZoom() }; markActive();
  }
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
      if (scene && scene.lock) return;
      var w = toWorld(e.clientX, e.clientY);
      closeInfo(); closePanel();
      lastInput = performance.now(); follow = 'me'; markActive();
      me.rest = performance.now() + MANUAL_PAUSE;
      walkTo(me, w.x, w.y, function () { me.rest = performance.now() + MANUAL_PAUSE; });
      // 가는 곳 표시: 길 끝(못 가는 곳이면 누른 자리에 빨갛게 잠깐)
      var end = me.path && me.path[me.path.length - 1];
      ping = { path: me.path, x: end ? end.x : w.x, y: end ? end.y : w.y, at: performance.now(), done: 0, bad: !end && dist(me.x, me.y, w.x, w.y) > 6 };
      return;
    }
    // 광산 바위: 누르는 순간 걸어가고, 누르고 있는 동안 계속 캔다
    if (scene && !scene.lock && !e.button) {
      var rock = boulderAt(toWorld(e.clientX, e.clientY));
      if (rock) { dun.hold = true; dun.downRock = true; closeInfo(); closeDunPanel(); goBoulder(rock); }
    }
    screen.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    tap = pointers.size === 1 ? { x: e.clientX, y: e.clientY, at: e.timeStamp, touch: e.pointerType !== 'mouse' } : null;
    if (pointers.size === 2) { stopStick(); var p = Array.from(pointers.values()); pinch = Math.hypot(p[0].x - p[1].x, p[0].y - p[1].y); }
  });
  // 우클릭으로 가는 곳: 땅에 고리(바깥 고리는 1초마다 퍼지며 옅어짐) + 위에서 통통 튀는 화살촉.
  // 도착하거나 다른 걸음으로 바뀌면 고리가 한 번 퍼지며 사라진다
  var ping = null;
  function ring(g, x, y, r, color) { g.strokeStyle = color; g.beginPath(); g.ellipse(x, y, r, r * 0.5, 0, 0, Math.PI * 2); g.stroke(); }
  function drawPing(g, now) {
    if (!ping) return;
    if (!ping.done && me.path !== ping.path) ping.done = now;
    var gone = ping.done ? (now - ping.done) / 400 : 0;
    if (gone >= 1) { ping = null; return; }
    var fade = 1 - gone, spread = 1 + gone * 0.8, age = (now - ping.at) / 1000, pulse = age % 1;
    var col = ping.bad ? '255,110,90' : '255,214,80', x = ping.x, y = ping.y;
    g.save();
    g.lineWidth = 1;
    ring(g, x, y + 0.5, 5 * spread + 0.6, 'rgba(20,16,8,' + 0.45 * fade + ')');
    ring(g, x, y, 5 * spread, 'rgba(' + col + ',' + 0.95 * fade + ')');
    ring(g, x, y, (5 + pulse * 6) * spread, 'rgba(' + col + ',' + (1 - pulse) * 0.7 * fade + ')');
    if (!ping.done) {
      var tip = y - 4 - Math.abs(Math.sin(age * Math.PI * 1.6)) * 3;
      g.beginPath(); g.moveTo(x - 3.5, tip - 4.5); g.lineTo(x + 3.5, tip - 4.5); g.lineTo(x, tip + 0.5); g.closePath();
      g.fillStyle = 'rgba(20,16,8,0.6)'; g.fill();
      g.beginPath(); g.moveTo(x - 2.5, tip - 4); g.lineTo(x + 2.5, tip - 4); g.lineTo(x, tip - 0.5); g.closePath();
      g.fillStyle = 'rgb(' + col + ')'; g.fill();
    }
    g.restore();
  }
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
    var rockTap = dun.downRock;
    dun.downRock = false; dun.hold = false;
    if (tap && e.type === 'pointerup' && e.timeStamp - tap.at < 600 && !rockTap) {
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
    if (e.key === 'Escape') { closeInfo(); closePanel(); setBuild(null); closeDunPanel(); return; }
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
    if (scene) { roomPressed(w); return; }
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
      // 칼은 이제 동굴의 무기 상인이 판다(예전 서버가 보내도 마을 상점에서는 뺌)
      var list = S.catalog.shop.filter(function (s) { return s.id !== 'sword'; }).map(function (s) { return { id: s.id, price: s.price, name: itemName(s.id) }; });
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
    } else if (panelTab === 'craft') {
      if (craftAnvil) renderCraft(body);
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

  // 모루 제작(내 모루를 누르고 "제작하기"): catalog.crafts마다 재료(창고에 있는 수/필요한 수)와 만들기. 모자라면 못 누르고, 이미 가진 도구는 "가지고 있음"
  var craftAnvil = null;
  function openCraft(b) { craftAnvil = b; openPanel('craft'); }
  function renderCraft(body) {
    var b = craftAnvil, crafts = S.catalog && S.catalog.crafts || [], picks = S.catalog && S.catalog.mine && S.catalog.mine.pickaxes || [];
    body.appendChild(el('p', 'play-cook-head', say('build.anvil') + ' · ' + say('craft.open')));
    if (!crafts.length) body.appendChild(el('p', 'play-note', say('play.offline')));
    crafts.forEach(function (c) {
      var row = el('div', 'play-row play-craft'), cost = c.cost || {}, ok = true, owned = itemTags(c.id).indexOf('tool') >= 0 && countOf(c.id) > 0;
      var pick = picks.filter(function (p) { return p.id === c.id; })[0];
      row.appendChild(itemIcon(c.id));
      var name = el('span', 'play-row-name', itemName(c.id));
      if (pick) name.appendChild(el('small', 'play-craft-sub', say('mine.chance', pct(pick.ore))));
      row.appendChild(name);
      var need = el('span', 'play-craft-cost');
      Object.keys(cost).forEach(function (k) {
        var have = countOf(k), chip = el('span', have >= cost[k] ? 'play-craft-mat' : 'play-craft-mat short');
        if (have < cost[k]) ok = false;
        chip.appendChild(itemIcon(k)); chip.appendChild(el('span', '', have + '/' + cost[k]));
        need.appendChild(chip);
      });
      row.appendChild(need);
      var btn = el('button', '', owned ? say('play.owned') : say('craft.make'));
      btn.type = 'button'; btn.disabled = owned || !ok;
      btn.addEventListener('click', async function () {
        try { var r = await api('/api/village/craft', { item: c.id, x: b.x, y: b.y }); applyMe(r.me); toast(say('craft.done', itemName(c.id))); }
        catch (e) { toast(errorText(e)); }
      });
      row.appendChild(btn);
      body.appendChild(row);
    });
    body.appendChild(el('p', 'play-note', say('craft.note')));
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
  // 몬스터·동물: 목장의 양·닭(catalog.creatures) 다음에 동굴 몬스터(catalog.dungeon.monsters, 사는 층과 함께)
  function codexEntries(tab) {
    if (tab === 'creatures') return (S.catalog && S.catalog.creatures || []).concat(dungeonMonsters()).map(function (c) {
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
      box(say('codex.zone'), c.floor ? say('zone.cave', c.floor) : say('zone.' + c.zone));
      if (c.floor && known) box(say('codex.stats'), say('dungeon.hp') + ' ' + c.hp + ' · ' + say('dungeon.atk') + ' ' + c.atk + (c.poison ? ' · ' + say('dungeon.poison') + ' ' + c.poison : ''));
      box(say('codex.drops'), (c.drops || []).map(function (d) { return hasCodex('item:' + d[0]) ? itemName(d[0]) : say('codex.unknown'); }).join(', '));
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

  // ---------------------------------------------------------------- 동굴·던전·광산: 마을과 똑같이 그리는 작은 방(16px 칸, 위에서 본 3/4 모습)
  // 방 = 글자 지도(# 바위, . 바닥, x 나가는 곳) + 걸을 수 있는 곳(4px 칸) + 놓인 것(상인·승강기·바위 …). 들어가면 마을의 지도 크기·걷기 칸·길 찾기 배열을
  // 이 방 것으로 바꿔 끼우고(useMap) 나오면 되돌린다 — 그래서 걷기·방향키·우클릭·조이스틱·카메라·누른 것 보기는 마을 코드를 그대로 쓴다.
  // 동굴 로비: 물약 상인 · 무기 상인 · 승강기(1~3층) · 나가기. 던전 층: 서버가 한 번에 셈한 싸움(events)을 그 방에서 600ms마다 하나씩 다시 보여 준다(누를 것 없음, 건너뛰기만).
  // 광산: 곡괭이 상인(두더지) · 흩어진 바위(눌러서 캐기) · 선로와 광차 · 나가기.
  var EVENT_MS = 600;
  var dunHost = document.getElementById('dungeon');
  if (!dunHost) cave = mine = null;
  var scene = null, villageMap = { w: WW, h: WH, gw: GW, gh: GH, blocked: blocked, cost: cost, came: came, stamp: stamp, closedAt: closedAt }, villageZoom = 4;
  var dun = { place: 'cave', panel: null, fight: null, fade: null, dark: 0, readyAt: 0, pending: false, dig: null, keep: false, hold: false, downRock: false, nextSwing: 0, swingAt: 0, chipped: false, floats: [], chips: [] };
  function useMap(m) { WW = m.w; WH = m.h; GW = m.gw; GH = m.gh; blocked = m.blocked; cost = m.cost; came = m.came; stamp = m.stamp; closedAt = m.closedAt; }
  function dungeonSpec() { return S.catalog && S.catalog.dungeon || null; }
  function dungeonFloors() { var d = dungeonSpec(); return d && d.floors || []; }
  function clearedFloor() { return S.me && S.me.dungeon && S.me.dungeon.cleared || 0; }
  function potionsOf() { return S.me && S.me.potions || {}; }
  function potionTotal(p) { return Object.keys(p).reduce(function (n, k) { return n + (p[k] || 0); }, 0); }
  function monsterSpec(kind) { var d = dungeonSpec(); return d && d.monsters && d.monsters[kind] || null; }
  // 도감용 동굴 몬스터: 처음 나오는 층과 함께
  function dungeonMonsters() {
    var d = dungeonSpec();
    if (!d || !d.monsters) return [];
    return Object.keys(d.monsters).map(function (kind) {
      var at = dungeonFloors().filter(function (f) { return (f.monsters || []).some(function (m) { return m[0] === kind; }); })[0];
      return Object.assign({ kind: kind, floor: at ? at.floor : 1 }, d.monsters[kind]);
    });
  }
  function mineSpec() { return S.catalog && S.catalog.mine || null; }
  // 창고에 있는 가장 좋은 곡괭이({id, ore}) — 없으면 null
  function bestPickaxe() {
    var list = (mineSpec() || {}).pickaxes || [];
    for (var i = list.length - 1; i >= 0; i--) if (countOf(list[i].id) > 0) return list[i];
    return null;
  }
  function pct(v) { return Math.round(v * 100) + '%'; }
  var PICK_HEAD = { wood_pickaxe: '#c08a52', stone_pickaxe: '#9aa3ad', iron_pickaxe: '#e4e8ee', diamond_pickaxe: '#6ae0f0' };
  var ORE_COLOR = { copper: '#e08a3a', iron: '#d8c8b0', diamond: '#8ff0ff', stone: '#9a948c' };
  function px(g, c, x, y, w, h) { g.fillStyle = c; g.fillRect(x, y, w || 1, h || 1); }
  function disc(g, cx, cy, r, col) { g.fillStyle = col; for (var dy = -r; dy <= r; dy++) { var hw = Math.round(Math.sqrt(r * r - dy * dy)); g.fillRect(cx - hw, cy + dy, hw * 2 + 1, 1); } }

  // ---- 덮개(HTML): 위 왼쪽 코인·물약/곡괭이, 상인·승강기 창, 싸움 결과 카드, 건너뛰기, 계속 캐기
  var dunHud, dunPanel, dunCard, dunSkip, dunKeep;
  if (cave || mine) {
    dunHud = el('div', 'dungeon-hud');
    dunPanel = el('div', 'dungeon-panel'); dunPanel.hidden = true; dunPanel.setAttribute('role', 'dialog');
    dunCard = el('div', 'dungeon-card'); dunCard.hidden = true; dunCard.setAttribute('role', 'dialog');
    dunSkip = el('button', 'dungeon-skip', say('dungeon.skip')); dunSkip.type = 'button'; dunSkip.hidden = true;
    dunSkip.addEventListener('click', skipFight);
    dunKeep = el('button', 'dungeon-keep', say('mine.keep')); dunKeep.type = 'button'; dunKeep.hidden = true;
    dunKeep.setAttribute('aria-pressed', 'false');
    dunKeep.addEventListener('click', function () { setKeep(!dun.keep); if (dun.keep && !dun.dig) { var b = nearestBoulder(); if (b) goBoulder(b); } });
    [dunHud, dunPanel, dunCard, dunSkip, dunKeep].forEach(function (e) { dunHost.appendChild(e); });
  }

  // ---- 방 만들기: 글자 지도 → 걷기 칸, 바탕 그림(CPU 캔버스에 한 번), 놓인 것
  var THEME = {
    lobby: { rock: '#3a2f27', rockHi: '#55463a', rockLo: '#211913', face: '#4a3c30', faceHi: '#5e4c3c', faceLo: '#2e241c', floor: '#5a4a3c', floorHi: '#6a5848', floorLo: '#463a2e' },
    1: { rock: '#2e3226', rockHi: '#454c3a', rockLo: '#1a1e16', face: '#3a3e30', faceHi: '#4c5240', faceLo: '#24281e', floor: '#4a4a36', floorHi: '#5a5a44', floorLo: '#38382a' },
    2: { rock: '#2c2434', rockHi: '#443a52', rockLo: '#18121e', face: '#382e44', faceHi: '#4a3e58', faceLo: '#221a2a', floor: '#3e3248', floorHi: '#4e4058', floorLo: '#2e2436' },
    3: { rock: '#28283a', rockHi: '#3e3e58', rockLo: '#151522', face: '#34344a', faceHi: '#46465e', faceLo: '#1e1e2c', floor: '#44405a', floorHi: '#55506c', floorLo: '#343048' },
    mine: { rock: '#3a3430', rockHi: '#524a42', rockLo: '#1c1815', face: '#463c32', faceHi: '#5a4c3e', faceLo: '#2a231c', floor: '#5a4632', floorHi: '#6a5440', floorLo: '#463624' }
  };
  // 동굴 로비·광산은 아래 벽 가운데가 트여 마을로 나가고, 던전 층은 막혀 있다(승강기로만 오감)
  var ROOM_ROWS = {
    cave: ['######################', '######################'].concat(Array(10).fill('#....................#'), ['##########xx##########', '##########xx##########']),
    floor: ['######################', '######################'].concat(Array(10).fill('#....................#'), ['######################', '######################']),
    mine: ['##########################', '##########################'].concat(Array(10).fill('#........................#'), ['###########xx#############', '###########xx#############'])
  };
  function blockRect(m, x, y, w, h) {
    for (var gy = Math.max(0, Math.floor(y / G)); gy < Math.min(m.gh, Math.ceil((y + h) / G)); gy++)
      for (var gx = Math.max(0, Math.floor(x / G)); gx < Math.min(m.gw, Math.ceil((x + w) / G)); gx++) m.blocked[gy * m.gw + gx] = 1;
  }
  // kind = 'lobby' | 'mine' | 층 번호. 방마다 놓인 것: draw(g, now) · base(앞뒤 순서) · hit(누를 네모) · info() · label
  function makeRoom(kind) {
    var rows = ROOM_ROWS[kind === 'mine' ? 'mine' : kind === 'lobby' ? 'cave' : 'floor'], cols = rows[0].length, w = cols * T, h = rows.length * T, gw = w / G, gh = h / G;
    var m = { w: w, h: h, gw: gw, gh: gh, blocked: new Uint8Array(gw * gh), cost: new Float32Array(gw * gh), came: new Int32Array(gw * gh), stamp: new Uint32Array(gw * gh), closedAt: new Uint32Array(gw * gh) };
    function cell(cx, cy) { return cy < 0 || cx < 0 || cy >= rows.length || cx >= cols ? '#' : rows[cy].charAt(cx); }
    for (var cy = 0; cy < rows.length; cy++) for (var cx = 0; cx < cols; cx++) if (cell(cx, cy) === '#') blockRect(m, cx * T, cy * T, T, T);
    var room = { kind: kind, map: m, rows: rows, cell: cell, cols: cols, objects: [], lights: [], theme: THEME[kind === 'mine' ? 'mine' : kind === 'lobby' ? 'lobby' : THEME[kind] ? kind : 1], ground: null, lock: false };
    function add(o) { room.objects.push(o); if (o.block) blockRect(m, o.block[0], o.block[1], o.block[2], o.block[3]); return o; }
    // 나가는 곳(아래 벽의 틈): 눌러서 마을로
    var gap = rows[rows.length - 1].indexOf('x');
    if (gap >= 0) {
      var exitX = gap * T + T;
      room.exit = { x: exitX, y: (rows.length - 2) * T + 6 };
      add({ id: 'exit', label: 'dungeon.exit', labelAt: [exitX, (rows.length - 2) * T - 2], hit: [exitX - T, (rows.length - 2) * T, 2 * T, 2 * T], base: 0, draw: null,
        info: function () { return { title: say('dungeon.exit'), lines: [], acts: [[say('dungeon.exit'), function () { walkTo(me, room.exit.x, room.exit.y + 8, leaveScene); }]] }; } });
    }
    if (kind === 'lobby') lobbyObjects(room, add);
    else if (kind === 'mine') mineObjects(room, add);
    else floorObjects(room, add);
    return room;
  }
  // 바탕(바위 윗면·벽 앞면·바닥·벽에 붙은 장식): CPU 캔버스에 한 번. 1초에 한 번 왼쪽 위 한 점(늘 불투명)을 보아 비었으면 다시 그린다
  function roomGround(room, now) {
    var gr = room.ground;
    if (gr && now - gr.checked > 1000) { gr.checked = now; if (gr.g.isContextLost && gr.g.isContextLost() || gr.g.getImageData(0, 0, 1, 1).data[3] < 255) gr = null; }
    if (gr) return gr.c;
    var c = canvas(room.map.w, room.map.h), g = c.getContext('2d', { willReadFrequently: true }), th = room.theme, rows = room.rows;
    for (var cy = 0; cy < rows.length; cy++)
      for (var cx = 0; cx < room.cols; cx++) {
        var x = cx * T, y = cy * T, ch = room.cell(cx, cy), seed = cx * 31 + cy * 17;
        if (ch === '#') {
          if (room.cell(cx, cy + 1) !== '#' && cy + 1 < rows.length) {
            // 벽 앞면: 세로 결, 위는 밝은 테, 아래는 그늘
            px(g, th.face, x, y, T, T);
            for (var s = 0; s < 4; s++) px(g, hash(seed, s) < 0.5 ? th.faceLo : th.faceHi, x + s * 4 + Math.floor(hash(s, seed) * 3), y + 2, 1, T - 4);
            px(g, th.rockHi, x, y, T, 1); px(g, th.faceLo, x, y + T - 2, T, 2);
          } else {
            px(g, th.rock, x, y, T, T);
            for (var k = 0; k < 3; k++) { var bx = x + 2 + Math.floor(hash(seed, k) * 10), by = y + 2 + Math.floor(hash(k, seed) * 10); px(g, th.rockHi, bx, by, 3, 2); px(g, th.rockLo, bx, by + 2, 3, 1); }
            if (room.cell(cx, cy - 1) !== '#') px(g, th.rockHi, x, y, T, 1);
            if (room.cell(cx - 1, cy) !== '#') px(g, th.rockLo, x, y, 1, T);
            if (room.cell(cx + 1, cy) !== '#') px(g, th.rockLo, x + T - 1, y, 1, T);
          }
        } else {
          // 바닥: 돌판 이음새가 들쭉날쭉, 작은 돌·금
          px(g, th.floor, x, y, T, T);
          if (hash(cx, cy) < 0.35) px(g, 'rgba(0,0,0,0.14)', x, y, T, 1);
          if (hash(cy, cx) < 0.35) px(g, 'rgba(0,0,0,0.14)', x, y, 1, T);
          for (var q = 0; q < 4; q++) px(g, q % 2 ? th.floorHi : th.floorLo, x + 1 + Math.floor(hash(seed + q, 7) * 13), y + 1 + Math.floor(hash(7, seed + q) * 13), q === 0 ? 2 : 1, 1);
          if (hash(seed, 99) < 0.12) { px(g, th.floorLo, x + 4, y + 7, 5, 1); px(g, th.floorLo, x + 9, y + 8, 2, 1); }
          if (room.cell(cx, cy - 1) === '#') { px(g, 'rgba(0,0,0,0.28)', x, y, T, 4); px(g, 'rgba(0,0,0,0.18)', x, y + 4, T, 2); }
          if (room.cell(cx - 1, cy) === '#') px(g, 'rgba(0,0,0,0.22)', x, y, 3, T);
          if (room.cell(cx + 1, cy) === '#') px(g, 'rgba(0,0,0,0.22)', x + T - 3, y, 3, T);
          if (ch === 'x') {
            // 나가는 틈: 바깥 햇빛, 맨 아래는 풀밭
            var last = cy === rows.length - 1;
            px(g, 'rgba(255,240,190,' + (last ? 0.42 : 0.2) + ')', x, y, T, T);
            if (last) { px(g, '#7cbf5a', x, y + 8, T, 8); px(g, '#9ccf6a', x + 2 + (cx % 2) * 6, y + 9, 3, 2); px(g, '#5fae4a', x, y + 15, T, 1); }
          }
        }
      }
    (room.decor || []).forEach(function (f) { f(g); });
    room.ground = { c: c, g: g, checked: now };
    return c;
  }

  // ---- 동굴 로비
  function lobbyObjects(room, add) {
    // 물약 상인: 벽 선반의 병들, 계산대 뒤 보라 고깔모자 할머니
    room.decor = [function (g) {
      px(g, '#3a2414', 46, 20, 52, 2); px(g, '#6e4126', 46, 18, 52, 2); px(g, '#3a2414', 46, 9, 52, 2); px(g, '#6e4126', 46, 7, 52, 2);
      for (var b = 0; b < 12; b++) { var bx = 48 + (b % 6) * 8, by = b < 6 ? 18 : 7, col = ['#e0453a', '#3b6fd8', '#a46ad8', '#5fd45e', '#ffcc33'][b % 5]; px(g, '#c8d4dc', bx, by - 5, 3, 5); px(g, col, bx, by - 3, 3, 3); px(g, '#8a5a32', bx + 1, by - 6, 1, 1); }
      // 무기 걸이: 엇갈린 칼과 둥근 방패
      px(g, '#3a2414', 142, 4, 44, 24); px(g, '#5a3420', 143, 5, 42, 22);
      for (var i = 0; i < 16; i++) { px(g, '#dfe5ec', 148 + i, 24 - i); px(g, '#dfe5ec', 180 - i, 24 - i); }
      disc(g, 164, 15, 6, '#b4bac2'); disc(g, 164, 15, 5, '#8a5a32'); disc(g, 164, 15, 1, '#e0b040');
      // 승강기 도르래 들보
      px(g, '#4a2c16', 252, 8, 40, 5); px(g, '#6e4126', 252, 8, 40, 3); disc(g, 272, 18, 5, '#3d424a'); disc(g, 272, 18, 3, '#7d838c');
    }];
    [[2 * T + 8, 22], [8 * T + 8, 22], [13 * T + 8, 22], [20 * T + 8, 22]].forEach(function (p) { torch(room, add, p[0], p[1]); });
    [[1, 10], [20, 9], [19, 11], [2, 5]].forEach(function (c, i) { crystal(add, c[0] * T + 8, c[1] * T + 14, i); });
    var potionInfo = function () { return { title: say('dungeon.potionShop'), lines: [], acts: [[say('play.buy'), function () { walkTo(me, 72, 78, function () { me.face = NORTH; openDunPanel('potion'); }); }]] }; };
    add({ id: 'potion', label: 'dungeon.potionShop', labelAt: [72, 17], hit: [44, 28, 56, 34], base: 2 * T + 14, block: [64, 40, 16, 8], info: potionInfo, draw: function (g, now) { drawWitch(g, 72, 2 * T + 14, now); } });
    add({ base: 4 * T, hit: [44, 46, 56, 18], block: [48, 50, 48, 14], info: potionInfo, draw: function (g) { drawCounter(g, 48, 50, 48); } });
    var weaponInfo = function () { return { title: say('dungeon.weaponShop'), lines: [], acts: [[say('play.buy'), function () { walkTo(me, 162, 78, function () { me.face = NORTH; openDunPanel('weapon'); }); }]] }; };
    add({ id: 'weapon', label: 'dungeon.weaponShop', labelAt: [168, 26], hit: [140, 28, 48, 36], base: 3 * T + 10, block: [164, 50, 12, 8], info: weaponInfo, draw: function (g, now) { drawDwarf(g, 170, 3 * T + 10, now); } });
    add({ base: 3 * T + 14, hit: [144, 46, 18, 16], block: [146, 54, 14, 8], info: weaponInfo, draw: function (g) { drawAnvil(g, 153, 3 * T + 14); } });
    // 승강기(2×2칸): 바닥은 쇠 발판(걸을 수 있음), 네 귀퉁이 기둥만 막힘
    var liftInfo = function () { return { title: say('dungeon.elevator'), lines: [], acts: [[say('dungeon.ride'), function () { walkTo(me, 272, 56, function () { me.face = SOUTH; openDunPanel('lift'); }); }]] }; };
    liftObjects(room, add, 16, 2, liftInfo);
    room.spawn = [room.exit.x, room.exit.y + 10]; room.walkIn = [room.exit.x, room.exit.y - 22];
  }
  // 승강기: (lx, ly) = 왼쪽 위 칸. 뒤 기둥·들보(병아리 뒤), 앞 기둥(병아리 앞), 발판(바닥에)
  function liftObjects(room, add, lx, ly, info) {
    var x = lx * T, y = ly * T;
    room.platform = { x: x + 3, y: y + 3, w: 2 * T - 6, h: 2 * T - 6 };
    add({ id: 'lift', label: info ? 'dungeon.elevator' : null, labelAt: [x + T, y - 6], hit: [x, y - 6, 2 * T, 2 * T + 6], base: y + 2, info: info, block: null, draw: function (g) {
      [x, x + 2 * T - 4].forEach(function (bx) { px(g, '#4a2c16', bx, y - 8, 4, 12); px(g, '#8a5a32', bx, y - 8, 1, 12); });
      px(g, '#4a2c16', x, y - 10, 2 * T, 3); px(g, '#8a5a32', x, y - 10, 2 * T, 1);
      px(g, '#c8b48a', x + 10, y - 7, 1, 14); px(g, '#c8b48a', x + 2 * T - 11, y - 7, 1, 14);
    } });
    add({ base: y + 2 * T, hit: null, block: null, draw: function (g) {
      [x, x + 2 * T - 4].forEach(function (bx) { px(g, '#4a2c16', bx, y + 2 * T - 10, 4, 10); px(g, '#8a5a32', bx, y + 2 * T - 10, 1, 10); px(g, '#6e4126', bx, y + 2 * T - 11, 4, 1); });
    } });
    blockRect(room.map, x, y, 4, 4); blockRect(room.map, x + 2 * T - 4, y, 4, 4); blockRect(room.map, x, y + 2 * T - 4, 4, 4); blockRect(room.map, x + 2 * T - 4, y + 2 * T - 4, 4, 4);
  }
  function drawPlatform(g, room, now) {
    var p = room.platform;
    if (!p) return;
    var sink = room.sinkAt ? Math.min(1, (now - room.sinkAt) / 700) : 0;
    px(g, '#2b2f36', p.x - 1, p.y - 1, p.w + 2, p.h + 2); px(g, sink ? '#3d424a' : '#5a606a', p.x, p.y, p.w, p.h);
    for (var i = 4; i < p.w; i += 4) px(g, '#3d424a', p.x + i, p.y, 1, p.h);
    for (var j = 4; j < p.h; j += 4) px(g, '#3d424a', p.x, p.y + j, p.w, 1);
    if (sink) px(g, 'rgba(0,0,0,' + (0.7 * sink).toFixed(2) + ')', p.x, p.y, p.w, p.h);
  }
  function torch(room, add, x, y) {
    room.lights.push({ x: x, y: y + 6, r: 34, col: '255,170,80' });
    add({ base: y - 4, hit: null, draw: function (g, now) {
      var fl = Math.floor(hash(Math.floor(now / 110), x) * 3);
      px(g, '#3a2a1c', x - 2, y - 2, 5, 2); px(g, '#6e4126', x - 1, y - 8, 2, 7);
      px(g, '#e8483c', x - 2, y - 12, 4, 4); px(g, '#ff8a3d', x - 1, y - 13 - fl, 3, 3 + fl); px(g, '#ffe36b', x - 1, y - 11, 2, 2);
    } });
  }
  function crystal(add, x, y, i) {
    add({ base: y, hit: null, block: [x - 5, y - 4, 10, 4], draw: function (g, now) {
      var glow = 0.25 + 0.15 * Math.sin(now / 600 + i);
      disc(g, x, y - 6, 8, 'rgba(110,224,240,' + (glow * 0.35).toFixed(2) + ')');
      px(g, '#2a8aa0', x - 4, y - 5, 3, 5); px(g, '#6ae0f0', x - 1, y - 11, 3, 11); px(g, '#c8f8ff', x - 1, y - 11, 1, 4); px(g, '#2a8aa0', x + 2, y - 7, 3, 7); px(g, '#6ae0f0', x + 3, y - 6, 1, 4);
    } });
  }
  // 물약 상인(할머니), (x, y) = 발 밑 가운데
  function drawWitch(g, x, y, t) {
    var b = Math.round(Math.sin(t / 700)), blink = t % 4200 < 140;
    px(g, 'rgba(0,0,0,0.3)', x - 6, y - 1, 12, 2);
    px(g, '#3e2766', x - 6, y - 11 + b, 12, 11 - b); px(g, '#5a3a8a', x - 5, y - 10 + b, 10, 10 - b); px(g, '#6e4aa0', x - 5, y - 10 + b, 2, 10 - b);
    px(g, '#f2c9a0', x - 4, y - 18 + b, 8, 7); px(g, '#e8e4dc', x - 5, y - 17 + b, 1, 6); px(g, '#e8e4dc', x + 4, y - 17 + b, 1, 6); px(g, '#e8e4dc', x - 3, y - 12 + b, 6, 2);
    if (blink) { px(g, '#2a2a2a', x - 3, y - 15 + b, 2, 1); px(g, '#2a2a2a', x + 1, y - 15 + b, 2, 1); } else { px(g, '#2a2a2a', x - 2, y - 16 + b, 1, 2); px(g, '#2a2a2a', x + 1, y - 16 + b, 1, 2); }
    px(g, '#e89a80', x, y - 14 + b, 1, 1);
    px(g, '#3e2766', x - 7, y - 19 + b, 14, 2); px(g, '#5a3a8a', x - 4, y - 23 + b, 8, 4); px(g, '#5a3a8a', x - 2, y - 26 + b, 5, 3); px(g, '#5a3a8a', x + 2, y - 28 + b, 2, 2); px(g, '#e0b040', x - 4, y - 20 + b, 8, 1);
  }
  // 계산대(윗면 + 앞면), 위에 물약 셋
  function drawCounter(g, x, y, w) {
    px(g, '#3a2414', x, y, w, 14); px(g, '#a5683b', x + 1, y + 1, w - 2, 4); px(g, '#c08a52', x + 1, y + 1, w - 2, 1); px(g, '#6e4126', x + 1, y + 5, w - 2, 8);
    for (var i = 8; i < w; i += 8) px(g, '#5a3420', x + i, y + 5, 1, 8);
    [[x + 10, '#ff6b6b', 3, 4], [x + 22, '#e0303a', 4, 5], [x + 34, '#b0103a', 5, 6]].forEach(function (q) { px(g, '#5a6a78', q[0] - 1, y + 3 - q[3], q[2] + 2, q[3] + 1); px(g, q[1], q[0], y + 4 - q[3] + 1, q[2], q[3] - 1); px(g, '#8a5a32', q[0] + (q[2] >> 1), y + 1 - q[3], 1, 2); });
  }
  // 무기 상인(뿔 투구 난쟁이 대장장이): 왼쪽 모루를 망치로 두드린다
  function drawDwarf(g, x, y, t) {
    var ph = (t % 1600) / 1600, up = ph < 0.7 ? ph / 0.7 : ph < 0.78 ? 1 - (ph - 0.7) / 0.08 : 0;
    px(g, 'rgba(0,0,0,0.3)', x - 6, y - 1, 12, 2);
    px(g, '#3a2a1c', x - 5, y - 3, 4, 3); px(g, '#3a2a1c', x + 1, y - 3, 4, 3);
    px(g, '#a83a2a', x - 6, y - 12, 12, 9); px(g, '#8a5a32', x - 4, y - 10, 8, 7); px(g, '#3a2a1c', x - 6, y - 7, 12, 1);
    px(g, '#e8b090', x - 4, y - 19, 8, 7); px(g, '#c86a2a', x - 5, y - 15, 10, 7); px(g, '#e08a40', x - 4, y - 14, 2, 4);
    px(g, '#2a2a2a', x - 2, y - 17, 1, 1); px(g, '#2a2a2a', x + 1, y - 17, 1, 1); px(g, '#d08a70', x - 1, y - 16, 2, 2);
    px(g, '#7d838c', x - 5, y - 22, 10, 4); px(g, '#b4bac2', x - 3, y - 23, 6, 1); px(g, '#f4efe6', x - 7, y - 24, 2, 3); px(g, '#f4efe6', x + 5, y - 24, 2, 3);
    // 망치 든 팔(왼쪽 모루로)
    var hx = x - 10, hy = y - 9 - Math.round(up * 7);
    g.fillStyle = '#a83a2a'; line(g, x - 6, y - 10, hx + 2, hy + 1);
    px(g, '#6e4126', hx, hy, 1, 4); px(g, '#5a606a', hx - 2, hy - 1, 5, 3);
    if (ph >= 0.78 && ph < 0.9) [[-3, -2], [2, -3], [4, -1]].forEach(function (q) { px(g, '#ffe36b', x - 17 + q[0], y - 3 + q[1], 1, 1); });
  }

  // ---- 던전 층: 층마다 다른 바탕. 몬스터는 방 오른쪽에서 차례를 기다리고, 차례가 오면 가운데 싸움 자리로 나온다
  var FIGHT = { cx: 160, cy: 130, mx: 190 };
  function floorObjects(room, add) {
    var f = room.kind;
    room.decor = [function (g) {
      if (f === 1) {
        for (var mm = 0; mm < 22; mm++) { var mx = 20 + Math.floor(hash(mm, 41) * 310), my = 36 + Math.floor(hash(41, mm) * 150); disc(g, mx, my, 2 + (mm % 3), 'rgba(80,140,50,0.45)'); }
        for (var v = 0; v < 9; v++) { var vx = 20 + Math.floor(hash(v, 51) * 310); for (var vy = 6; vy < 30; vy++) if (hash(v, vy) < 0.8) px(g, vy % 5 === 2 ? '#5a8a3a' : '#3f6a2a', vx + (vy % 7 < 3 ? 0 : 1), vy, 1, 1); }
      } else if (f === 2) {
        [[60, 100, 14], [230, 170, 18], [300, 60, 10], [120, 180, 10]].forEach(function (q) {
          for (var dy = -3; dy <= 3; dy++) { var hw = Math.round(q[2] * Math.sqrt(1 - dy * dy / 10)); px(g, '#4a2370', q[0] - hw, q[1] + dy, hw * 2, 1); }
          px(g, '#8a4fc0', q[0] - q[2] + 3, q[1] - 2, q[2] * 2 - 6, 1); px(g, '#c79af0', q[0] - 3, q[1] - 2, 3, 1);
        });
      } else {
        // 왕의 방: 가운데 붉은 융단, 벽의 깃발 둘, 왕좌 단
        px(g, '#6a1420', 3 * T, 7 * T, 17 * T, 2 * T); px(g, '#8a1a2a', 3 * T, 7 * T + 1, 17 * T, 2 * T - 2); px(g, '#e0a820', 3 * T, 7 * T, 17 * T, 1); px(g, '#e0a820', 3 * T, 9 * T - 1, 17 * T, 1);
        px(g, '#55506c', 15 * T, 3 * T, 5 * T, 3 * T); px(g, '#6a6488', 15 * T, 3 * T, 5 * T, 1); px(g, '#343048', 15 * T, 6 * T - 2, 5 * T, 2);
        [6 * T, 16 * T].forEach(function (bx) {
          px(g, '#8a1a2a', bx - 6, 4, 12, 24); px(g, '#a8283a', bx - 6, 4, 2, 24); px(g, '#e0a820', bx - 6, 4, 12, 1);
          px(g, '#e0a820', bx - 3, 14, 6, 2); px(g, '#e0a820', bx - 3, 11, 1, 3); px(g, '#e0a820', bx, 10, 1, 4); px(g, '#e0a820', bx + 2, 11, 1, 3);
        });
      }
    }];
    [[3 * T, 22], [10 * T, 22], [19 * T, 22]].forEach(function (p) { torch(room, add, p[0], p[1]); });
    if (f === 2) [[2, 11], [20, 3], [12, 2]].forEach(function (c, i) { glowShroom(add, c[0] * T + 8, c[1] * T + 14, i); });
    if (f === 3) [[19, 11], [2, 11]].forEach(function (c) { goldPile(add, c[0] * T + 8, c[1] * T + 12); });
    liftObjects(room, add, 2, 2, null);
    room.spawn = [48, 54];
  }
  function glowShroom(add, x, y, i) {
    add({ base: y, hit: null, block: [x - 3, y - 3, 6, 3], draw: function (g, now) {
      disc(g, x, y - 5, 6, 'rgba(200,120,255,' + (0.12 + 0.06 * Math.sin(now / 500 + i)).toFixed(2) + ')');
      px(g, '#d8c8e8', x, y - 4, 1, 4); px(g, '#b46ae0', x - 3, y - 7, 7, 3); px(g, '#f0d0ff', x - 1, y - 7, 2, 1);
    } });
  }
  function goldPile(add, x, y) {
    add({ base: y, hit: null, block: [x - 5, y - 3, 10, 3], draw: function (g) {
      for (var c = 0; c < 7; c++) { var gx = x + (c % 4) * 3 - 6 + (c > 3 ? 1 : 0), gy = y - (c > 3 ? 2 : 0); px(g, '#8a6010', gx, gy - 1, 3, 2); px(g, '#e0a820', gx, gy - 1, 3, 1); }
      px(g, '#fff4a0', x, y - 3, 1, 1);
    } });
  }

  // ---- 광산: 벽에 버팀목·등불, 바닥에 선로와 광차, 두더지 곡괭이 상인, 흩어진 바위
  var MINE_ROCKS = [[8, 4], [14, 4], [22, 5], [6, 10], [17, 10], [23, 10], [10, 6]];
  function mineObjects(room, add) {
    room.decor = [function (g) {
      // 버팀목: 벽 앞면에 기둥 넷과 위를 가로지르는 들보
      px(g, '#3a2414', T, 14, 24 * T, 5); px(g, '#6e4126', T, 15, 24 * T, 3); px(g, '#8a5a32', T, 15, 24 * T, 1);
      [4, 10, 16, 22].forEach(function (c) { px(g, '#3a2414', c * T + 5, 18, 6, 14); px(g, '#6e4126', c * T + 6, 18, 4, 14); px(g, '#8a5a32', c * T + 6, 18, 1, 14); });
      // 선로(8번째 줄을 가로질러)
      for (var x = T; x < 25 * T; x += 4) px(g, '#4a2c16', x, 8 * T + 3, 2, 10);
      px(g, '#7d838c', T, 8 * T + 4, 24 * T, 1); px(g, '#7d838c', T, 8 * T + 11, 24 * T, 1);
      // 곡괭이 상인 간판(벽)
      px(g, '#3a2414', 34, 6, 28, 14); px(g, '#a5683b', 35, 7, 26, 12);
      for (var k = 0; k < 8; k++) px(g, '#8a5a32', 40 + k, 17 - k, 1, 1); px(g, '#9aa3ad', 42, 9, 9, 1); px(g, '#9aa3ad', 41, 10, 1, 1); px(g, '#9aa3ad', 51, 10, 1, 1);
      // 바닥의 광석 부스러기
      for (var o = 0; o < 30; o++) px(g, o % 4 ? '#7a6a58' : '#c8743a', 20 + Math.floor(hash(o, 61) * 380), 36 + Math.floor(hash(61, o) * 150), 1, 1);
    }];
    [[7 * T + 8, 30], [13 * T + 8, 30], [19 * T + 8, 30]].forEach(function (p) { lantern(room, add, p[0], p[1]); });
    var moleInfo = function () { return { title: say('mine.merchant'), lines: [], acts: [[say('play.buy'), function () { walkTo(me, 56, 80, function () { me.face = NORTH; openDunPanel('pickaxe'); }); }]] }; };
    add({ id: 'pickaxe', label: 'mine.merchant', labelAt: [56, 26], hit: [40, 30, 40, 34], base: 3 * T + 14, block: [50, 54, 12, 8], info: moleInfo, draw: function (g, now) { drawMole(g, 56, 3 * T + 14, now); } });
    add({ base: 3 * T + 14, hit: [64, 46, 20, 16], block: [66, 52, 16, 10], info: moleInfo, draw: function (g) { drawCrate(g, 74, 3 * T + 14); } });
    // 광차: 선로 위
    add({ base: 8 * T + 13, hit: null, block: [20 * T + 1, 8 * T + 4, 14, 9], draw: function (g) { drawCart(g, 20 * T + 8, 8 * T + 13); } });
    room.boulders = MINE_ROCKS.map(function (c, i) {
      var b = { x: c[0] * T + 8, y: c[1] * T + 13, seed: i + 1, big: i % 3 === 0 };
      add({ base: b.y, hit: null, block: [b.x - 6, b.y - 6, 12, 6], draw: function (g, now) { drawBoulder(g, b, now); } });
      return b;
    });
    room.spawn = [room.exit.x, room.exit.y + 10]; room.walkIn = [room.exit.x, room.exit.y - 22];
  }
  function lantern(room, add, x, y) {
    room.lights.push({ x: x, y: y + 10, r: 40, col: '255,190,90' });
    add({ base: y - 6, hit: null, draw: function (g, now) {
      var fl = Math.floor(hash(Math.floor(now / 120), x) * 3);
      px(g, '#5a606a', x, y - 14, 1, 6); px(g, '#2b2f36', x - 3, y - 9, 7, 1); px(g, '#3d424a', x - 2, y - 8, 5, 7); px(g, '#2b2f36', x - 3, y - 1, 7, 1);
      px(g, fl ? '#ffcf6a' : '#ffe08a', x - 1, y - 7, 3, 5); px(g, '#fff4c0', x, y - 6, 1, 2 + (fl > 1 ? 1 : 0));
    } });
  }
  // 두더지 광부(곡괭이 상인): 노란 안전모와 머리 등, 분홍 코
  function drawMole(g, x, y, t) {
    var b = Math.round(Math.sin(t / 650));
    px(g, 'rgba(0,0,0,0.3)', x - 6, y - 1, 12, 2);
    px(g, '#e8a0a0', x - 5, y - 2, 3, 2); px(g, '#e8a0a0', x + 2, y - 2, 3, 2);
    px(g, '#3e2c24', x - 6, y - 13 + b, 12, 12 - b); px(g, '#5a4034', x - 5, y - 12 + b, 10, 11 - b); px(g, '#3a5a8a', x - 5, y - 7 + b, 10, 6 - b); px(g, '#4a6aa0', x - 5, y - 7 + b, 2, 6 - b);
    px(g, '#3e2c24', x - 5, y - 20 + b, 10, 8); px(g, '#5a4034', x - 4, y - 19 + b, 8, 7);
    px(g, '#8a6a54', x - 2, y - 15 + b, 4, 3); px(g, '#f08aa0', x - 1, y - 15 + b, 2, 1);
    px(g, '#1a1410', x - 3, y - 17 + b, 2, 1); px(g, '#1a1410', x + 1, y - 17 + b, 2, 1);
    px(g, '#c09010', x - 6, y - 20 + b, 12, 1); px(g, '#e0b020', x - 5, y - 24 + b, 10, 4); px(g, '#ffd84a', x - 3, y - 25 + b, 6, 1); px(g, '#fff4c0', x - 1, y - 23 + b, 2, 2);
    g.fillStyle = '#8a5a32'; line(g, x + 5, y - 9 + b, x + 9, y - 19 + b); px(g, '#9aa3ad', x + 6, y - 20 + b, 6, 1);
  }
  function drawCrate(g, x, y) {
    px(g, '#3a2414', x - 8, y - 10, 16, 10); px(g, '#a5683b', x - 7, y - 9, 14, 3); px(g, '#8a5a32', x - 7, y - 6, 14, 5); px(g, '#6e4126', x - 1, y - 6, 1, 5);
    [[x - 5, '#c08a52'], [x, '#9aa3ad'], [x + 5, '#dfe5ec']].forEach(function (q) { px(g, '#8a5a32', q[0], y - 17, 1, 8); px(g, q[1], q[0] - 2, y - 18, 5, 1); });
  }
  function drawCart(g, x, y) {
    px(g, 'rgba(0,0,0,0.3)', x - 8, y - 1, 16, 2);
    px(g, '#2b2f36', x - 7, y - 3, 3, 3); px(g, '#2b2f36', x + 4, y - 3, 3, 3);
    px(g, '#3d424a', x - 7, y - 12, 14, 9); px(g, '#5a606a', x - 8, y - 13, 16, 2); px(g, '#1c1f24', x - 6, y - 11, 12, 3);
    [[x - 5, '#9a948c'], [x - 1, '#e08a3a'], [x + 3, '#7d838c']].forEach(function (q) { px(g, q[1], q[0], y - 13, 3, 2); });
  }
  // 바위: 울퉁불퉁한 덩이 + 광석 점(바위마다 늘 같은 무늬). 캐는 중이면 맞는 순간 흔들림
  function drawBoulder(g, b, now) {
    var d = dun.dig, sp = dun.swingAt ? (now - dun.swingAt) / 520 : 9, shake = d && d.b === b && sp > 0.6 && sp < 0.9 ? (Math.floor(now / 40) % 2 ? 1 : -1) : 0;
    var w = b.big ? 15 : 12, h = b.big ? 12 : 10, x = b.x + shake, top = b.y - h;
    px(g, 'rgba(0,0,0,0.3)', x - w / 2, b.y - 1, w, 2);
    for (var r = 0; r < h; r++) {
      var hw = Math.max(2, Math.round(w / 2 * Math.sqrt(1 - Math.pow((h - 1 - r) / h, 2)) - (hash(b.seed, r) < 0.3 ? 1 : 0)));
      px(g, '#3e3a36', x - hw, top + r, hw * 2, 1);
      if (r > 0 && r < h - 1) px(g, r < 3 ? '#8a847c' : r > h - 3 ? '#4e4944' : '#6b6560', x - hw + 1, top + r, hw * 2 - 2, 1);
    }
    for (var k = 0; k < 4; k++) {
      var ore = b.seed === 3 && k === 2 ? 'diamond' : (b.seed + k) % 3 ? 'copper' : 'iron';
      px(g, ORE_COLOR[ore], x - w / 2 + 3 + Math.floor(hash(b.seed * 9, k) * (w - 6)), top + 2 + Math.floor(hash(k, b.seed * 9) * (h - 4)), ore === 'diamond' ? 2 : 1, 1);
    }
  }

  // ---- 들어가기·나가기: 검게 어두워졌다가 밝아진다(마을에서도 같은 덮개)
  function fadeTo(to, ms, then) { var now = performance.now(); dun.fade = { from: fadeAlpha(now), to: to, start: now, ms: ms, then: then || null }; }
  function fadeAlpha(now) {
    var f = dun.fade;
    if (!f) return dun.dark || 0;
    var p = Math.min(1, (now - f.start) / f.ms), a = f.from + (f.to - f.from) * p;
    if (p >= 1) { dun.fade = null; dun.dark = f.to; if (f.then) f.then(); }
    return a;
  }
  var roomLabels = [];
  // 방을 바꿔 끼운다: 지도·걷기 칸을 이 방 것으로, 병아리는 (x, y)에, 이름표는 새로
  function enterRoom(kind, at) {
    roomLabels.forEach(function (l) { l.el.remove(); });
    scene = makeRoom(kind);
    useMap(scene.map);
    roomLabels = scene.objects.filter(function (o) { return o.label; }).map(function (o) { var e = el('span', 'village-name scene-name', say(o.label)); namesHost.appendChild(e); return { el: e, o: o }; });
    me.x = at[0]; me.y = at[1]; me.path = null; me.act = null; me.then = null; me.seat = null; me.face = NORTH;
    // 들어가면 방 전체가 보이게
    follow = 'me'; goal = null; cam.x = me.x; cam.y = me.y - 6; cam.z = minZoom(); clamp();
  }
  function openScene(place) {
    var at = place === 'mine' ? mine : cave;
    if (!at || scene) return;
    closeInfo(); closePanel(); setBuild(null);
    dun.place = place; dun.fight = null; dun.pending = false; dun.dig = null; dun.hold = false; dun.floats = []; dun.chips = []; dun.swingAt = 0;
    villageZoom = cam.z;
    enterRoom(place === 'mine' ? 'mine' : 'lobby', [0, 0]);
    me.x = scene.spawn[0]; me.y = scene.spawn[1];
    walkTo(me, scene.walkIn[0], scene.walkIn[1]);
    stage.classList.add('in-scene'); namesHost.classList.add('scene');
    dunHost.hidden = false; dunHost.setAttribute('aria-label', say(place === 'mine' ? 'mine.title' : 'dungeon.title'));
    dunCard.hidden = true; dunSkip.hidden = true; dunKeep.hidden = place !== 'mine'; closeDunPanel();
    renderDunHud();
    dun.dark = 1; fadeTo(0, 450);
  }
  // 마을로 나온다: 들어갔던 입구 앞, 또는 at(쓰러졌을 때는 마을 가운데)
  function leaveScene(at) {
    dun.dig = null; setKeep(false);
    fadeTo(1, 350, function () {
      var door = at || (dun.place === 'mine' ? mine : cave).door;
      roomLabels.forEach(function (l) { l.el.remove(); }); roomLabels = [];
      scene = null; useMap(villageMap); dun.fight = null;
      stage.classList.remove('in-scene'); namesHost.classList.remove('scene');
      dunHost.hidden = true; closeDunPanel(); dunCard.hidden = true; dunSkip.hidden = true; dunKeep.hidden = true;
      me.x = door[0]; me.y = door[1]; me.face = SOUTH; me.path = null; me.act = null; me.then = null;
      me.rest = performance.now() + MANUAL_PAUSE; follow = 'me'; markActive();
      cam.z = villageZoom; cam.x = me.x; cam.y = me.y - 6; clamp();
      fadeTo(0, 350);
    });
  }
  // 방에서 누른 것: 내 병아리 → 창, 바위 → 가서 캐기, 놓인 것 → 이름과 할 일, 그 밖은 닫기
  function roomObjectAt(w) {
    for (var i = scene.objects.length - 1; i >= 0; i--) {
      var o = scene.objects[i], h = o.hit;
      if (h && o.info && w.x >= h[0] && w.x < h[0] + h[2] && w.y >= h[1] && w.y < h[1] + h[3]) return o;
    }
    return null;
  }
  function boulderAt(w) { return (scene && scene.boulders || []).filter(function (b) { return Math.abs(w.x - b.x) < 9 && w.y < b.y + 2 && w.y > b.y - 15; })[0] || null; }
  function roomPressed(w) {
    if (scene.lock) return;
    if (dun.panel) { closeDunPanel(); return; }
    if (dist(w.x, w.y, me.x, me.y - 7) < 9) { closeInfo(); openPanel(); return; }
    var b = boulderAt(w);
    if (b) { closeInfo(); goBoulder(b); return; }
    var o = roomObjectAt(w);
    if (o) showInfo({ type: 'room', obj: o }, w); else closeInfo();
  }

  // ---- 위 왼쪽: 코인과, 동굴에서는 물약(싸우는 동안은 그 싸움에서 남은 물약), 광산에서는 지금 쓰는 곡괭이와 광석 확률
  function renderDunHud() {
    if (!dunHud) return;
    dunHud.textContent = '';
    if (!S.me) return;
    dunHud.appendChild(el('span', 'dungeon-coins', say('play.coins') + ' ' + S.me.coins));
    if (dun.place === 'mine') {
      var best = bestPickaxe(), chip = el('span', 'dungeon-pot');
      if (best) { chip.appendChild(itemIcon(best.id)); chip.appendChild(el('span', '', itemName(best.id) + ' · ' + say('mine.chance', pct(best.ore)))); }
      else chip.appendChild(el('span', 'dungeon-cap', say('mine.none')));
      dunHud.appendChild(chip);
      return;
    }
    var d = dungeonSpec(), pots = dun.fight ? dun.fight.potions : potionsOf();
    (d && d.potions || []).forEach(function (p) {
      var pc = el('span', 'dungeon-pot');
      pc.appendChild(itemIcon(p.id)); pc.appendChild(el('span', '', String(pots[p.id] || 0)));
      dunHud.appendChild(pc);
    });
    if (d) dunHud.appendChild(el('span', 'dungeon-cap', potionTotal(pots) + '/' + (d.potion_max || 10)));
  }
  function dunMeChanged() { if (!scene) return; renderDunHud(); if (dun.panel) renderDunPanel(); }

  // ---- 상인·승강기 창
  var DUN_TITLE = { potion: 'dungeon.potionShop', weapon: 'dungeon.weaponShop', lift: 'dungeon.elevator', pickaxe: 'mine.merchant' };
  function openDunPanel(kind) { dun.panel = kind; closeInfo(); dunPanel.hidden = false; renderDunPanel(); }
  function closeDunPanel() { dun.panel = null; if (dunPanel) dunPanel.hidden = true; }
  function dunRow(icon, name, sub, price) {
    var row = el('div', 'play-row');
    if (icon) row.appendChild(icon);
    var n = el('span', 'play-row-name', name);
    if (sub) n.appendChild(el('small', 'dungeon-sub', sub));
    row.appendChild(n);
    if (price) row.appendChild(el('span', 'play-row-price', price));
    return row;
  }
  function renderDunPanel() {
    if (!dun.panel) return;
    var d = dun.place === 'mine' ? mineSpec() : dungeonSpec(), kind = dun.panel;
    dunPanel.textContent = '';
    dunPanel.setAttribute('aria-label', say(DUN_TITLE[kind]));
    var head = el('div', 'dungeon-panel-head');
    head.appendChild(el('strong', '', say(DUN_TITLE[kind])));
    var close = el('button', 'dungeon-close', say('play.close'));
    close.type = 'button'; close.addEventListener('click', closeDunPanel);
    head.appendChild(close);
    dunPanel.appendChild(head);
    if (!d || !S.me) { dunPanel.appendChild(el('p', 'play-note', say('play.offline'))); return; }
    if (kind === 'pickaxe') {
      // 곡괭이 상인: 나무 곡괭이만 판다. 지금 쓰는 곡괭이와 곡괭이마다 광석 확률(모루에서 만드는 것까지)
      var best = bestPickaxe();
      dunPanel.appendChild(el('p', 'play-coins', say('play.coins') + ' ' + S.me.coins));
      dunPanel.appendChild(el('p', 'dungeon-holding', say('mine.holding', best ? itemName(best.id) + ' · ' + say('mine.chance', pct(best.ore)) : say('mine.none'))));
      (d.shop || []).forEach(function (s) {
        var owned = countOf(s.id) > 0, pk = (d.pickaxes || []).filter(function (q) { return q.id === s.id; })[0];
        var row = dunRow(itemIcon(s.id), itemName(s.id), pk ? say('mine.chance', pct(pk.ore)) : null, owned ? say('play.owned') : say('play.price', s.price));
        var b = el('button', '', say('play.buy'));
        b.type = 'button'; b.disabled = dun.pending || owned || S.me.coins < s.price;
        b.addEventListener('click', function () { dunBuy(s.id, '/api/village/mine/buy'); });
        row.appendChild(b);
        dunPanel.appendChild(row);
      });
      dunPanel.appendChild(el('strong', 'dungeon-subhead', say('mine.pickaxes')));
      var sold = (d.shop || []).map(function (s) { return s.id; });
      (d.pickaxes || []).forEach(function (pk) {
        var row = dunRow(itemIcon(pk.id), itemName(pk.id), say('mine.chance', pct(pk.ore)) + (sold.indexOf(pk.id) < 0 ? ' · ' + say('mine.craftHint') : ''), countOf(pk.id) > 0 ? say('play.owned') : '');
        if (best && best.id === pk.id) row.classList.add('dungeon-best');
        dunPanel.appendChild(row);
      });
      dunPanel.appendChild(el('p', 'play-note', say('mine.note')));
    } else if (kind === 'potion') {
      var pots = potionsOf(), total = potionTotal(pots), max = d.potion_max || 10;
      dunPanel.appendChild(el('p', 'play-coins', say('play.coins') + ' ' + S.me.coins + ' · ' + say('dungeon.potions', total + '/' + max)));
      (d.potions || []).forEach(function (p) {
        var row = dunRow(itemIcon(p.id), itemName(p.id) + ' ×' + (pots[p.id] || 0), say('dungeon.heal', p.heal), say('play.price', p.price));
        var b = el('button', '', say('play.buy'));
        b.type = 'button'; b.disabled = dun.pending || S.me.coins < p.price || total >= max;
        b.addEventListener('click', function () { dunBuy(p.id); });
        row.appendChild(b);
        dunPanel.appendChild(row);
      });
      dunPanel.appendChild(el('p', 'play-note', total >= max ? say('dungeon.potionFull') : say('dungeon.potionNote')));
    } else if (kind === 'weapon') {
      dunPanel.appendChild(el('p', 'play-coins', say('play.coins') + ' ' + S.me.coins));
      (d.shop || []).forEach(function (s) {
        var owned = countOf(s.id) > 0, row = dunRow(itemIcon(s.id), itemName(s.id), null, owned ? say('play.owned') : say('play.price', s.price));
        var b = el('button', '', say('play.buy'));
        b.type = 'button'; b.disabled = dun.pending || owned || S.me.coins < s.price;
        b.addEventListener('click', function () { dunBuy(s.id); });
        row.appendChild(b);
        dunPanel.appendChild(row);
      });
      var ch = d.chick || {};
      if (ch.atk !== undefined && ch.sword_atk !== undefined) dunPanel.appendChild(el('p', 'play-note', say('dungeon.weaponNote', ch.atk + ' → ' + ch.sword_atk)));
    } else {
      var cleared = clearedFloor(), rest = dun.readyAt - serverNow();
      dunPanel.appendChild(el('p', 'play-note', say('dungeon.pickFloor')));
      dungeonFloors().forEach(function (f) {
        var mons = f.monsters || [], open = f.floor <= cleared + 1;
        var row = dunRow(creatureIcon(mons[0] ? mons[0][0] : 'slime'), say('dungeon.floor', f.floor),
          mons.map(function (m) { return say('creature.' + m[0]) + ' ×' + m[1]; }).join(', '), f.floor <= cleared ? say('dungeon.cleared') : '');
        if (!open) {
          row.classList.add('locked');
          var veil = el('span', 'play-lock');
          veil.appendChild(lockIcon()); veil.appendChild(el('span', '', say('dungeon.locked')));
          row.appendChild(veil);
        } else {
          var b = el('button', '', say('dungeon.go'));
          b.type = 'button'; b.disabled = dun.pending || rest > 0;
          b.addEventListener('click', function () { fightFloor(f.floor); });
          row.appendChild(b);
        }
        dunPanel.appendChild(row);
      });
      if (rest > 0) dunPanel.appendChild(el('p', 'play-note', say('dungeon.rest', duration(rest))));
      if (!potionTotal(potionsOf())) dunPanel.appendChild(el('p', 'play-note', say('dungeon.noPotions')));
    }
  }
  function dunError(e) {
    var code = e && (e.code || e.error);
    if (code === 'busy') {
      if (e.detail && e.detail.until_ms) dun.readyAt = e.detail.until_ms;
      return say('dungeon.rest', duration(Math.max(1000, dun.readyAt - serverNow())));
    }
    return errorText(e);
  }
  async function dunBuy(id, path) {
    if (dun.pending) return;
    dun.pending = true;
    try { var r = await api(path || '/api/village/dungeon/buy', { item: id }); dun.pending = false; applyMe(r.me); toast(say('dungeon.bought', itemName(id))); }
    catch (e) { dun.pending = false; toast(dunError(e)); renderDunPanel(); }
  }

  // ---- 싸움: 승강기 발판이 내려가는 동안 서버에 묻고, 그 층 방으로. 병아리가 가운데로 걸어가면 차례(events)를 600ms마다 하나씩
  async function fightFloor(floor) {
    if (dun.pending || !scene) return;
    dun.pending = true; closeDunPanel();
    scene.lock = true; scene.sinkAt = performance.now(); me.x = 272; me.y = 56; me.path = null; me.face = SOUTH;
    var before = Object.assign({}, potionsOf()), prev = clearedFloor(), res = null, err = null;
    var ride = new Promise(function (r) { setTimeout(r, 800); });
    try { res = await api('/api/village/dungeon/fight', { floor: floor }); } catch (e) { err = e; }
    await ride;
    if (!scene) { dun.pending = false; if (res) applyMe(res.me); return; }
    if (err) { dun.pending = false; scene.lock = false; scene.sinkAt = 0; toast(dunError(err)); return; }
    var events = res.events || [];
    dun.readyAt = serverNow() + Math.max(10000, events.length * EVENT_MS);
    fadeTo(1, 300, function () {
      var d = dungeonSpec(), ch = d && d.chick || {}, max = ch.hp || 100, f = res.floor || floor;
      var kinds = [];
      ((dungeonFloors().filter(function (x) { return x.floor === f; })[0] || {}).monsters || []).forEach(function (m) { for (var n = 0; n < m[1]; n++) kinds.push(m[0]); });
      events.forEach(function (e) { if (e.t === 'spawn' && !kinds[e.i]) kinds[e.i] = e.kind; });
      enterRoom(f, [0, 0]);
      me.x = scene.spawn[0]; me.y = scene.spawn[1];
      scene.lock = true;
      var F = dun.fight = { res: res, floor: f, events: events, done: 0, start: Infinity, chick: { hp: max, max: max, disp: max }, mon: null,
        mons: kinds.map(function (k, i) { return waitingMonster(k, i, kinds.length); }),
        potions: before, used: 0, floats: [], bits: [], sparks: [], prev: prev, cardAt: 0, sword: countOf('sword') > 0 };
      applyMe(res.me);
      dun.pending = false;
      dunSkip.hidden = false; renderDunHud();
      // 승강기에서 내려 싸움 자리로 걸어간 뒤 시작
      walkTo(me, FIGHT.cx, FIGHT.cy, function () { me.face = EAST; F.start = performance.now() + 300; });
      fadeTo(0, 350);
    });
  }
  // 기다리는 자리: 방 오른쪽에 흩어져 서 있다(슬라임 왕은 왕좌 단 위)
  function waitingMonster(kind, i, n) {
    var spots = [[250, 70], [292, 106], [244, 150], [296, 172], [214, 178], [270, 128], [312, 70], [228, 100]];
    var at = kind === 'king_slime' ? [17 * T + 8, 5 * T + 4] : spots[i % spots.length];
    return { i: i, kind: kind, wx: at[0], wy: at[1], hp: 0, max: 0, disp: 0, seed: i * 337, active: false };
  }
  function monSize(m) { return m.kind === 'king_slime' ? [26, 18] : m.kind === 'poison_slime' ? [13, 10] : [12, 9]; }
  // 차례 하나를 화면 상태에 반영(anim = 움직임과 숫자까지 보일지 — 건너뛰면 끄고, 움직임 시각은 아주 옛날로 둬서 끝난 모습만)
  function applyEvent(F, ev, now, anim) {
    var m = F.mon, C = F.chick, at = anim ? now : -1e9;
    if (ev.t === 'spawn') {
      var sp = monsterSpec(ev.kind);
      m = F.mons[ev.i] || (F.mons[ev.i] = waitingMonster(ev.kind, ev.i, F.mons.length + 1));
      m.kind = ev.kind; m.hp = ev.hp; m.max = Math.max(ev.hp, sp && sp.hp || 0); m.disp = ev.hp; m.active = true; m.comeAt = at;
      F.mon = m;
    } else if (ev.t === 'hit') {
      if (ev.who === 'chick') {
        C.lunge = at;
        if (m) { m.hp = ev.hp; m.hurt = at + 150; }
        if (anim) floatText(F, '-' + ev.dmg, FIGHT.mx, FIGHT.cy - (m ? monSize(m)[1] : 10) - 6, '#ffffff', now + 150);
      } else {
        C.hp = ev.hp; C.hurt = at + 150;
        if (m) m.lunge = at;
        if (anim) floatText(F, '-' + ev.dmg, FIGHT.cx, FIGHT.cy - 20, '#ff6b6b', now + 150);
      }
    } else if (ev.t === 'poison') {
      C.hp = ev.hp; C.poison = at;
      if (anim) floatText(F, '-' + ev.dmg, FIGHT.cx - 8, FIGHT.cy - 18, '#d29bff', now);
    } else if (ev.t === 'potion') {
      C.hp = ev.hp; C.drink = { at: at, item: ev.item };
      F.potions[ev.item] = Math.max(0, (F.potions[ev.item] || 0) - 1); F.used++;
      if (anim) floatText(F, '+' + ev.heal, FIGHT.cx, FIGHT.cy - 24, '#7dff8a', now + 200);
      renderDunHud();
    } else if (ev.t === 'kill') {
      if (m) m.dead = at;
      if (anim) {
        (ev.drops || []).forEach(function (d, k) { F.bits.push({ icon: itemIcon(d[0]), count: d[1], at: now + 200 + k * 90, x: FIGHT.mx, vx: -0.6 - k * 0.5 }); });
        for (var s = 0; s < 10; s++) F.sparks.push({ a: s / 10 * Math.PI * 2, at: now });
      }
    } else if (ev.t === 'down') C.down = at;
    else if (ev.t === 'clear') F.clear = now;
  }
  function floatText(F, text, x, y, color, at) { F.floats.push({ text: text, x: x, y: y, color: color, at: at }); }
  function skipFight() {
    var F = dun.fight, now = performance.now();
    if (!F || F.cardAt && F.cardAt <= now) return;
    if (F.start === Infinity) { me.path = null; me.x = FIGHT.cx; me.y = FIGHT.cy; me.face = EAST; me.then = null; }
    while (F.done < F.events.length) applyEvent(F, F.events[F.done++], now, false);
    F.floats = []; F.bits = []; F.sparks = [];
    F.start = Math.min(F.start, now); F.cardAt = now;
  }
  function showCard(F) {
    dunSkip.hidden = true;
    var win = F.res.result === 'win', lastFloor = dungeonFloors().length || 3;
    dunCard.textContent = '';
    dunCard.className = 'dungeon-card ' + (win ? 'win' : 'lose');
    dunCard.appendChild(el('h2', '', win ? say('dungeon.win', F.floor) : say('dungeon.lose')));
    if (!win) dunCard.appendChild(el('p', '', say('dungeon.loseNote')));
    else if (F.floor >= lastFloor) dunCard.appendChild(el('p', '', say('dungeon.allClear')));
    else if (F.floor > F.prev) dunCard.appendChild(el('p', '', say('dungeon.unlocked')));
    if (win) {
      dunCard.appendChild(el('strong', '', say('dungeon.gains')));
      var gained = F.res.gained || [], lost = F.res.lost || [];
      if (gained.length) {
        var grid = el('div', 'dungeon-loot');
        gained.forEach(function (g) { var c = el('span', 'dungeon-loot-item'); c.appendChild(itemIcon(g.item)); c.appendChild(el('span', 'play-count', '×' + g.count)); grid.appendChild(c); });
        dunCard.appendChild(grid);
      } else dunCard.appendChild(el('p', 'play-note', say('dungeon.noGains')));
      if (lost.length) dunCard.appendChild(el('p', 'play-note', say('dungeon.lost', lost.map(function (g) { return itemName(g.item) + ' ×' + g.count; }).join(', '))));
    }
    if (F.used) dunCard.appendChild(el('p', 'play-note', say('dungeon.usedPotions', F.used)));
    // 이기면 로비로, 쓰러지면 마을 가운데(처음 들어오는 자리)에서 깨어난다
    var back = el('button', 'dungeon-back', say(win ? 'dungeon.back' : 'dungeon.wake'));
    back.type = 'button'; back.addEventListener('click', win ? backToLobby : function () { dunCard.hidden = true; leaveScene(world.spawn); });
    dunCard.appendChild(back);
    dunCard.hidden = false;
  }
  // 로비의 승강기 발판으로 돌아온다
  function backToLobby() {
    dunCard.hidden = true;
    fadeTo(1, 300, function () {
      dun.fight = null;
      enterRoom('lobby', [272, 56]);
      me.face = SOUTH;
      renderDunHud();
      fadeTo(0, 350);
    });
  }
  // 싸움 매 장: 때가 된 차례를 반영하고, 다 끝나면 1초 뒤 결과 카드
  function fightTick(F, now) {
    if (!F.cardAt && now >= F.start) {
      var due = Math.floor((now - F.start) / EVENT_MS) + 1;
      while (F.done < Math.min(due, F.events.length)) applyEvent(F, F.events[F.done++], now, true);
      if (F.done >= F.events.length) F.cardAt = now + 1000;
    }
    if (F.cardAt && now >= F.cardAt && dunCard.hidden && !dun.fade) showCard(F);
  }
  // 앞으로 튀어 나갔다가(처음 40%) 돌아오기: 0 → 1 → 0
  function lungeOff(p) { return p < 0.4 ? 1 - Math.pow(1 - p / 0.4, 2) : Math.max(0, 1 - (p - 0.4) / 0.6); }
  // 병아리 그림 한 장(16×14) — 물들이기(tint)는 따로 한 장에 칠해서
  var chickPicCanvas = canvas(CW, CH), chickPicCtx = chickPicCanvas.getContext('2d');
  function chickPic(pose, face, tint) {
    var g = chickPicCtx;
    g.globalCompositeOperation = 'copy';
    g.drawImage(atlas, sheet[0] + pose * CW, sheet[1] + face * CH, CW, CH, 0, 0, CW, CH);
    if (tint) { g.globalCompositeOperation = 'source-atop'; g.fillStyle = tint; g.fillRect(0, 0, CW, CH); }
    g.globalCompositeOperation = 'source-over';
    return chickPicCanvas;
  }
  // 싸우는 병아리: 맞으면 붉게, 독이면 보라, 물약이면 초록. 칼이 있으면 휘두른다. 쓰러지면 옆으로 눕는다
  function drawFightChick(g, F, now) {
    var C = F.chick, x = me.x, y = me.y, tint = null, pose = now % 3000 < 120 ? 5 : 0, lp = C.lunge ? (now - C.lunge) / 380 : 1;
    if (lp < 1) { x += Math.round(lungeOff(lp) * (FIGHT.mx - FIGHT.cx - 14)); pose = 1 + Math.floor(now / 70) % 4; }
    if (C.hurt && now >= C.hurt && now - C.hurt < 300) { if (Math.floor((now - C.hurt) / 75) % 2 === 0) tint = 'rgba(255,70,70,0.7)'; x -= 2; }
    if (C.poison && now - C.poison < 450) tint = 'rgba(170,90,230,0.6)';
    if (C.drink && now - C.drink.at < 600) tint = 'rgba(120,255,140,0.35)';
    if (F.clear) y -= Math.round(Math.abs(Math.sin((now - F.clear) / 1000 * Math.PI * 2.5)) * 5);
    px(g, 'rgba(12,28,8,0.4)', me.x - 5, me.y - 1, 10, 2);
    if (C.down) {
      g.save(); g.translate(x, y - 5); g.rotate(-Math.PI / 2 * Math.min(1, (now - C.down) / 300));
      g.drawImage(chickPic(5, EAST, 'rgba(90,90,110,0.35)'), -8, -7); g.restore();
      return;
    }
    g.drawImage(chickPic(pose, EAST, tint), Math.round(x - CW / 2), y - CH);
    if (F.sword) {
      var ang = lp < 1 ? (-110 + Math.min(1, lp / 0.45) * 150) * Math.PI / 180 : -70 * Math.PI / 180, hx = x + 5, hy = y - 6;
      g.fillStyle = '#dfe5ec'; line(g, hx + Math.cos(ang) * 2, hy + Math.sin(ang) * 2, hx + Math.cos(ang) * 8, hy + Math.sin(ang) * 8);
      px(g, '#c8a040', Math.round(hx + Math.cos(ang) * 2), Math.round(hy + Math.sin(ang) * 2), 1, 1);
    }
    if (C.drink && now - C.drink.at < 700) {
      var col = { potion_small: '#ff6b6b', potion_medium: '#e0303a', potion_large: '#b0103a' }[C.drink.item] || '#e0303a';
      px(g, '#5a6a78', x + 3, y - 19, 4, 6); px(g, col, x + 4, y - 17, 2, 3); px(g, '#8a5a32', x + 4, y - 20, 2, 1);
      for (var s = 0; s < 3; s++) { var a2 = ((now - C.drink.at) / 700 + s / 3) % 1; px(g, '#7dff8a', x - 6 + s * 6, Math.round(y - 4 - a2 * 16), 1, 3); px(g, '#7dff8a', x - 7 + s * 6, Math.round(y - 3 - a2 * 16), 3, 1); }
    }
    if (C.poison && now - C.poison < 700) for (var pb = 0; pb < 4; pb++) { var a3 = ((now - C.poison) / 700 + pb / 4) % 1; px(g, '#c79af0', x - 6 + pb * 4, Math.round(y - 3 - a3 * 18), 1, 1); }
  }
  // 몬스터: 기다릴 때는 제자리에서 통통, 차례가 오면 싸움 자리로 미끄러져 나오고, 맞으면 하얗게, 잡히면 사라진다
  function monsterDraws(F, now, out) {
    F.mons.forEach(function (m) {
      if (m.dead && now - m.dead > 420) return;
      var sz = monSize(m), x = m.wx, y = m.wy, sq = 0, lift = 0, flash = false, alpha = 1, ms = (now + m.seed) % 1000 / 1000;
      if (m.active) {
        var cp = m.comeAt ? Math.min(1, (now - m.comeAt) / 450) : 1;
        x = m.wx + (FIGHT.mx - m.wx) * cp; y = m.wy + (FIGHT.cy - m.wy) * cp;
        m.disp += (m.hp - m.disp) * 0.2;
        if (m.lunge && now - m.lunge < 380) x -= Math.round(lungeOff((now - m.lunge) / 380) * (FIGHT.mx - FIGHT.cx - 14));
        if (m.hurt && now >= m.hurt && now - m.hurt < 240) { flash = Math.floor((now - m.hurt) / 60) % 2 === 0; x += 2; }
        if (m.dead) { alpha = 1 - (now - m.dead) / 420; sq = 1; }
      }
      if (m.kind !== 'king_slime') { if (ms < 0.12) sq = 1; else if (ms < 0.5) { lift = Math.sin((ms - 0.12) / 0.38 * Math.PI) * 2; sq = -1; } }
      else if (ms < 0.2) sq = 1;
      out.push({ base: y, draw: function (g) {
        g.globalAlpha = Math.max(0, alpha);
        drawMonster(g, m.kind, Math.round(x), Math.round(y), sz[0], sz[1], { lift: lift, squash: sq, flash: flash, t: now });
        g.globalAlpha = 1;
      } });
    });
  }

  // ---- 광산 캐기: 바위 옆(병아리가 갈 수 있는 쪽)에 서서 바위를 보고 휘두른다. 한 번에 한 번씩 서버에 묻는다(/mine)
  // 누르고 있거나 "계속 캐기"를 켜 두면 swing_ms마다 다시(서버가 busy면 until_ms까지 기다렸다가). 창고가 차거나 곡괭이가 없으면 멈추고 까닭을 알린다
  function setKeep(on) { dun.keep = on; if (dunKeep) dunKeep.setAttribute('aria-pressed', String(on)); }
  function nearestBoulder() {
    var best = null, bd = 1e9;
    (scene && scene.boulders || []).forEach(function (b) { var d = dist(me.x, me.y, b.x, b.y); if (d < bd) { bd = d; best = b; } });
    return best;
  }
  function goBoulder(b) {
    if (!bestPickaxe()) { toast(say('mine.noPickaxe')); return; }
    var sides = [[b.x - 13, b.y + 1, EAST], [b.x + 13, b.y + 1, WEST], [b.x, b.y + 11, NORTH], [b.x, b.y - 11, SOUTH]].filter(function (s) { return free(s[0], s[1]); });
    sides.sort(function (p, q) { return dist(me.x, me.y, p[0], p[1]) - dist(me.x, me.y, q[0], q[1]); });
    var s = sides[0];
    if (!s) return;
    dun.dig = null;
    walkTo(me, s[0], s[1], function () { me.face = s[2]; dun.dig = { b: b, first: true, wait: false, face: s[2] }; });
  }
  function stopDig() { dun.dig = null; dun.hold = false; setKeep(false); }
  // 매 장: 다음 휘두를 때가 됐고(처음이거나 누르고 있거나 계속 캐기) 서버를 기다리는 중이 아니며 병아리가 서 있으면 휘두른다
  function digTick(now) {
    var d = dun.dig;
    if (!d || d.wait || now < dun.nextSwing || me.path || me.act) return;
    if (!d.first && !dun.keep && !dun.hold) { dun.dig = null; return; }
    d.first = false;
    swingOnce(now, d);
  }
  async function swingOnce(now, d) {
    var spec = mineSpec(), gap = spec && spec.swing_ms || 2000, best = bestPickaxe(), res = null, err = null;
    d.wait = true; dun.swingAt = now; dun.chipped = false; dun.nextSwing = now + gap;
    me.face = d.face; startAct(me, 'dig', { face: d.face, head: best && PICK_HEAD[best.id] || '#9aa3ad' });
    try { res = await api('/api/village/mine', {}); } catch (e) { err = e; }
    d.wait = false;
    if (!scene || dun.place !== 'mine' || dun.dig !== d) { if (res) applyMe(res.me); return; }
    if (err) {
      var code = err.code || err.error;
      // 너무 빨랐다: 서버가 알려 준 시각까지 기다렸다가 다시
      if (code === 'busy') { var until = err.detail && err.detail.until_ms; dun.nextSwing = performance.now() + Math.max(200, until ? until - serverNow() : gap); d.first = true; return; }
      if (code === 'storage_full') storageFull = true;
      toast(errorText(err)); stopDig();
      return;
    }
    applyMe(res.me);
    var at = Math.max(performance.now(), dun.swingAt + 320);
    (res.gained || []).forEach(function (g, k) {
      dun.floats.push({ text: itemName(g.item) + ' +' + g.count, x: d.b.x, y: d.b.y - 16 - k * 7, at: at,
        color: g.item === 'diamond' ? '#8ff0ff' : res.ore ? '#ffd24a' : '#f0ece4', sparkle: g.item === 'diamond' });
      if (res.ore) for (var s = 0; s < 6; s++) dun.chips.push({ x: d.b.x, y: d.b.y - 6, vx: -24 + s * 10, vy: -40 - s * 6, at: at, col: ORE_COLOR[g.item] || '#ffd24a' });
    });
  }

  // ---- 방 그리기(마을 카메라 그대로): 바탕 → 불빛 → 놓인 것·병아리·몬스터를 발 자리 순서로 → 부스러기·반짝
  function drawRoom(g, now, t) {
    g.drawImage(roomGround(scene, now), 0, 0);
    drawPlatform(g, scene, now);
    drawPing(g, now);
    scene.lights.forEach(function (l) {
      var fl = Math.floor(hash(Math.floor(now / 110), l.x) * 3) - 1;
      [[l.r, 0.05], [l.r * 0.65, 0.06], [l.r * 0.38, 0.07]].forEach(function (q) { disc(g, l.x, l.y, Math.round(q[0]) + fl, 'rgba(' + l.col + ',' + q[1] + ')'); });
    });
    var F = dun.fight, list = scene.objects.filter(function (o) { return o.draw; }).map(function (o) { return { base: o.base, draw: function (gg) { o.draw(gg, now); } }; });
    if (F) { fightTick(F, now); monsterDraws(F, now, list); }
    if (dun.place === 'mine') digTick(now);
    list.push({ base: me.y + 0.5, draw: function (gg) { if (F && !me.path) drawFightChick(gg, F, now); else drawChick(gg, me, t); } });
    list.sort(function (p, q) { return p.base - q.base; });
    list.forEach(function (d) { d.draw(g); });
    // 캐는 순간 돌 부스러기
    var d = dun.dig;
    if (d && dun.swingAt && now - dun.swingAt > 310 && !dun.chipped) {
      dun.chipped = true;
      for (var s = 0; s < 7; s++) dun.chips.push({ x: d.b.x, y: d.b.y - 6, vx: -30 + s * 10, vy: -34 - (s % 3) * 14, at: now, col: s % 2 ? '#8a847c' : '#6b6560' });
    }
    dun.chips = dun.chips.filter(function (q) { return now - q.at < 700; });
    dun.chips.forEach(function (q) {
      var tt = (now - q.at) / 1000;
      if (tt >= 0) px(g, q.col, Math.round(q.x + q.vx * tt), Math.round(q.y + q.vy * tt + 140 * tt * tt), 1, 1);
    });
    dun.floats.forEach(function (f) {
      if (!f.sparkle || now < f.at) return;
      for (var z = 0; z < 6; z++) {
        var zp = ((now - f.at) / 700 + z / 6) % 1, sx = Math.round(f.x - 12 + hash(z, 11) * 24), sy = Math.round(f.y - 2 - zp * 10);
        px(g, '#ffffff', sx, sy, 1, 1); if (zp < 0.5) { px(g, '#c8f8ff', sx - 1, sy, 1, 1); px(g, '#c8f8ff', sx + 1, sy, 1, 1); }
      }
    });
    if (F) {
      F.sparks = F.sparks.filter(function (q) { return now - q.at < 500; });
      F.sparks.forEach(function (q) { var p = (now - q.at) / 500, r = 3 + p * 10; px(g, 'rgba(255,255,255,' + (1 - p).toFixed(2) + ')', Math.round(FIGHT.mx + Math.cos(q.a) * r), Math.round(FIGHT.cy - 5 + Math.sin(q.a) * r * 0.7), 1, 1); });
      if (F.clear) for (var c2 = 0; c2 < 10; c2++) { var zp2 = ((now - F.clear) / 1400 + c2 / 10) % 1; px(g, c2 % 3 ? '#ffe36b' : '#ffffff', Math.round(me.x - 14 + hash(c2, 3) * 28), Math.round(me.y - 6 - zp2 * 30), 1, 1); }
      if (F.chick.down) { g.fillStyle = 'rgba(10,0,0,' + Math.min(0.4, (now - F.chick.down) / 1500).toFixed(2) + ')'; g.fillRect(0, 0, WW, WH); }
    }
  }
  // 화면 해상도로 쓰는 글(떠오르는 숫자·체력): 검은 테두리
  function screenText(text, x, y, size, color, align) {
    var g = sctx;
    g.font = '800 ' + Math.round(size) + 'px "Pretendard Variable", Pretendard, system-ui, sans-serif';
    g.textAlign = align || 'center'; g.textBaseline = 'middle'; g.lineJoin = 'round';
    g.lineWidth = Math.max(3, size / 5); g.strokeStyle = 'rgba(12,8,6,0.9)';
    g.strokeText(text, x, y); g.fillStyle = color; g.fillText(text, x, y);
  }
  function hpBar(x, y, w, hp, max, disp) {
    var r = Math.max(0, Math.min(1, disp / (max || 1))), q = hp / (max || 1), g = sctx;
    g.fillStyle = '#0e0a08'; g.fillRect(x - 2, y - 2, w + 4, 16);
    g.fillStyle = '#3a2e26'; g.fillRect(x, y, w, 12);
    g.fillStyle = q > 0.5 ? '#5fd45e' : q > 0.25 ? '#ffcc33' : '#e8483c'; g.fillRect(x, y, Math.round(w * r), 12);
    g.fillStyle = 'rgba(255,255,255,0.35)'; g.fillRect(x, y, Math.round(w * r), 2);
  }
  // 방 위에 화면 크기로: 싸움이면 체력 막대·층·떠오르는 숫자·전리품, 광산이면 캔 것
  function roomOverlay(now) {
    var F = dun.fight, z = cam.z;
    sctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    if (F) {
      var C = F.chick, M = F.mon, bw = Math.min(220, vw / 2 - 70), cx = vw / 2;
      C.disp += (C.hp - C.disp) * 0.2;
      screenText(say('dungeon.floor', F.floor), cx, 22, 20, '#ffe58a');
      screenText(say('play.me'), cx - 60 - bw, 16, 14, '#ffe58a', 'left');
      screenText(Math.max(0, Math.round(C.disp)) + ' / ' + C.max, cx - 60, 16, 13, '#ffffff', 'right');
      hpBar(cx - 60 - bw, 28, bw, C.hp, C.max, C.disp);
      if (M && !(M.dead && now - M.dead > 420)) {
        screenText(say('creature.' + M.kind), cx + 60 + bw, 16, 14, '#ffe58a', 'right');
        screenText(Math.max(0, Math.round(M.disp)) + ' / ' + M.max, cx + 60, 16, 13, '#ffffff', 'left');
        hpBar(cx + 60, 28, bw, M.hp, M.max, M.disp);
        screenText((M.i + 1) + ' / ' + F.mons.length, cx, 44, 13, '#e8e4d8');
      }
      F.floats = F.floats.filter(function (f) { return now - f.at < 900; });
      F.floats.forEach(function (f) {
        var p = (now - f.at) / 900;
        if (p < 0) return;
        var s = toScreen(f.x, f.y - p * 10);
        sctx.globalAlpha = Math.max(0, 1 - p * p); screenText(f.text, s.x, s.y, Math.max(16, z * 5), f.color); sctx.globalAlpha = 1;
      });
      // 떨어진 전리품: 튀어 올라 떨어졌다가 병아리 쪽으로 빨려 간다
      F.bits = F.bits.filter(function (q) { return now - q.at < 1700; });
      F.bits.forEach(function (q) {
        var p = (now - q.at) / 700;
        if (p < 0) return;
        var wx = q.x + q.vx * Math.min(1, p) * 16, wy = FIGHT.cy - 2 - Math.sin(Math.min(1, p) * Math.PI) * 14;
        if (p > 1.6) { var k = Math.min(1, (p - 1.6) / 0.8); wx += (me.x - wx) * k; wy -= 6 * k; sctx.globalAlpha = 1 - k; }
        var s = toScreen(wx, wy), size = Math.round(Math.max(24, z * 6));
        sctx.imageSmoothingEnabled = false; sctx.drawImage(q.icon, Math.round(s.x - size / 2), Math.round(s.y - size), size, size);
        if (q.count > 1 && p > 0.9 && p < 1.6) screenText('×' + q.count, s.x + size / 2 + 4, s.y - size / 2, 13, '#ffffff', 'left');
        sctx.globalAlpha = 1;
      });
    }
    dun.floats = dun.floats.filter(function (f) { return now - f.at < 1300; });
    dun.floats.forEach(function (f) {
      var p = (now - f.at) / 1300;
      if (p < 0) return;
      var s = toScreen(f.x, f.y - p * 12);
      sctx.globalAlpha = Math.max(0, 1 - p * p); screenText(f.text, s.x, s.y, Math.max(17, z * 5), f.color); sctx.globalAlpha = 1;
    });
    // 이름표: 싸우거나 승강기가 움직이는 동안은 숨김
    roomLabels.forEach(function (l) {
      l.el.hidden = scene.lock;
      if (scene.lock) return;
      var p = toScreen(l.o.labelAt[0], l.o.labelAt[1]);
      l.el.style.transform = 'translate(' + p.x + 'px,' + p.y + 'px) translate(-50%,-100%)';
    });
    // 승강기 창: 쉬는 시간이 남았으면 1초마다 글을 고친다
    if (Math.floor(now / 1000) !== dunTick) { dunTick = Math.floor(now / 1000); if (dun.panel === 'lift' && dun.readyAt > serverNow() - 1500) renderDunPanel(); }
  }
  var dunTick = 0;


  // ---------------------------------------------------------------- 한 장
  function frame(now) {
    var t = still ? 0 : now;
    var dt = last ? Math.min(0.1, (now - last) / 1000) : 0;
    last = now;
    // 동굴·광산 방 안에서는 내 병아리만(주민·동물·나비는 마을에)
    var all = scene ? [me] : chicks();
    all.forEach(function (c) { update(c, now, dt); });
    if (!scene) {
      moveButterflies(now);
      if (door) {
        var near = all.some(function (c) { return dist(c.x, c.y, door.x, door.y) < 20; });
        door.open = Math.max(0, Math.min(1, door.open + (near ? 4 : -3) * dt));
      }
    }
    var target = goal, rate = 4, who = follow === 'me' || scene ? me : typeof follow === 'number' ? residents[follow] : null;
    if (who) { target = { x: who.x, y: who.y - 6, z: typeof follow === 'number' && followZoom ? followZoom : cam.z }; rate = 2.6; }
    // 싸움 중에는 싸움 자리를 가운데에(방 전체가 보이는 배율이면 방 가운데)
    if (scene && dun.fight) target = { x: FIGHT.cx + 15, y: FIGHT.cy - 20, z: cam.z };
    if (target) {
      var a = still ? 1 : 1 - Math.exp(-rate * dt), az = still ? 1 : 1 - Math.exp(-2.2 * dt);
      cam.x += (target.x - cam.x) * a; cam.y += (target.y - cam.y) * a; cam.z += (target.z - cam.z) * az;
      if (goal && Math.abs(goal.z - cam.z) < 0.01 && Math.hypot(goal.x - cam.x, goal.y - cam.y) < 0.5) goal = null;
      clamp();
    }
    var k = cam.z * dpr;
    sctx.setTransform(1, 0, 0, 1, 0, 0);
    sctx.globalAlpha = 1; sctx.globalCompositeOperation = 'source-over';
    sctx.fillStyle = scene ? '#0d0a08' : '#101a22';
    sctx.fillRect(0, 0, screen.width, screen.height);
    sctx.imageSmoothingEnabled = false;
    sctx.setTransform(k, 0, 0, k, (vw / 2 - cam.x * cam.z) * dpr, (vh / 2 - cam.y * cam.z) * dpr);
    if (scene) drawRoom(sctx, now, t);
    else drawVillage(now, t);
    // 누른 타일 표시(동물은 움직이니 타일 대신 설명만 따라다님)
    var heldBeast = infoTarget && !info.hidden && infoTarget.type === 'creature' ? infoTarget.b : null;
    if (infoTarget && !info.hidden && !heldBeast) {
      sctx.lineWidth = 2 / cam.z;
      sctx.strokeStyle = 'rgba(20,16,8,0.55)'; sctx.strokeRect(infoAt.x * T - 1 / cam.z, infoAt.y * T - 1 / cam.z, T + 2 / cam.z, T + 2 / cam.z);
      sctx.strokeStyle = 'rgba(255,255,255,0.95)'; sctx.strokeRect(infoAt.x * T + 1 / cam.z, infoAt.y * T + 1 / cam.z, T - 2 / cam.z, T - 2 / cam.z);
    }
    // 짓기 모드: 마우스 밑 칸 테두리, 내 땅 테두리
    if (buildMode && !scene) {
      sctx.strokeStyle = 'rgba(255,204,51,0.9)'; sctx.lineWidth = 1 / cam.z * 2;
      world.lots.forEach(function (l) { if (myLotCell(l.x, l.y)) sctx.strokeRect(l.x * T, l.y * T, l.w * T, l.h * T); });
      if (hover) { sctx.strokeStyle = buildMode === 'remove' ? 'rgba(255,90,90,0.95)' : 'rgba(255,255,255,0.95)'; sctx.strokeRect(Math.floor(hover.x / T) * T, Math.floor(hover.y / T) * T, T, T); }
    }
    // 이름표(HTML): 병아리 머리 위, 땅 표지판 위(방 안에서는 방의 이름표)
    all.forEach(function (c, i) {
      if (!c.label) return;
      var p = toScreen(c.x, c.y - CH - 2);
      c.label.style.transform = 'translate(' + p.x + 'px,' + p.y + 'px) translate(-50%,-100%)';
      c.label.classList.toggle('active', i > 0 && follow === i - 1);
    });
    if (!scene) signLabels.forEach(function (s) {
      var info2 = lotInfo(s.lot), text = info2 && info2.owner ? say('play.lotOf', info2.owner) : '';
      if (s.el.textContent !== text) s.el.textContent = text;
      s.el.hidden = !text;
      var p = toScreen(s.lot.sign[0] * T + T / 2, s.lot.sign[1] * T - 8);
      s.el.style.transform = 'translate(' + p.x + 'px,' + p.y + 'px) translate(-50%,-100%)';
    });
    if (infoTarget && !info.hidden) {
      var ip = heldBeast ? toScreen(heldBeast.x, heldBeast.y - 12) : toScreen(infoAt.x * T + T / 2, infoAt.y * T);
      // 위가 모자라면(지도 맨 위의 동굴 등) 타일 아래에 붙인다
      if (ip.y - 6 - info.offsetHeight < 0) {
        var below = heldBeast ? toScreen(heldBeast.x, heldBeast.y + 2) : toScreen(infoAt.x * T + T / 2, infoAt.y * T + T);
        info.style.transform = 'translate(' + Math.round(below.x) + 'px,' + Math.round(below.y + 6) + 'px) translate(-50%,0)';
      } else info.style.transform = 'translate(' + Math.round(ip.x) + 'px,' + Math.round(ip.y - 6) + 'px) translate(-50%,-100%)';
      if (Math.floor(now / 1000) !== infoTick) { infoTick = Math.floor(now / 1000); renderInfo(); }
    }
    if (scene) roomOverlay(now);
    // 들어가기·나가기 어둡게
    var fade = fadeAlpha(now);
    if (fade > 0) { sctx.setTransform(1, 0, 0, 1, 0, 0); sctx.fillStyle = 'rgba(0,0,0,' + fade.toFixed(3) + ')'; sctx.fillRect(0, 0, screen.width, screen.height); }
    if (Math.floor(now / 1000) !== chipTick) { chipTick = Math.floor(now / 1000); if (!panel.hidden && buffChips.length) updateBuffChips(); }
    if (now - spotSavedAt > 2000) { spotSavedAt = now; saveSpot(); }
    requestAnimationFrame(frame);
  }
  // 마을 한 장: 바닥 → 세운 것과 움직이는 것(발 자리 순서) → 청사진 → 머리 위 것 → 나비·연기
  function drawVillage(now, t) {
    var hw = vw / 2 / cam.z, hh = vh / 2 / cam.z;
    var view = { x0: cam.x - hw - 2, x1: cam.x + hw + 2, y0: cam.y - hh - 2, y1: cam.y + hh + 2 };
    var step = Math.floor(t / STEP) % SAMPLES, all = chicks();
    sctx.drawImage(frames[step], 0, 0);
    sctx.drawImage(buildGround, 0, 0);
    if (!still) drawSparkles(sctx, now, view);
    drawPing(sctx, now);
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
        // 벤 나무: 그 자리에 그루터기(파냈거나 새싹이 대신 났으면 아무것도 없음)
        if (treeState(tree).state === 'gone') continue;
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
  }
  var infoTick = 0, chipTick = 0, spotSavedAt = 0, jobRefreshAt = 0;
  requestAnimationFrame(frame);
})(document.currentScript);
