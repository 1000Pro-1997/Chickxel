// 첫 화면 다운로드 구역의 "커피를 사 주신 분들": 목록을 브라우저에 한 시간 동안 둔다.
// 위 막대의 커피 단추는 그 마을을 새 창으로 여는 링크다.
(function () {
  var KEY = 'chickxel.supporters';
  var HOUR = 60 * 60 * 1000;
  var waiting = null;
  function load(done) {
    var saved = null;
    try { saved = JSON.parse(localStorage.getItem(KEY) || 'null'); } catch (e) { saved = null; }
    if (saved && Array.isArray(saved.names)) done(saved.names);
    if (saved && Date.now() - saved.at < HOUR) return;
    if (!waiting) {
      waiting = fetch('https://chickxel.com/api/supporters', { headers: { Accept: 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : null; })
        .then(function (body) {
          if (!body || !Array.isArray(body.supporters)) return null;
          var names = body.supporters.map(function (s) { return String(s.name || ''); }).filter(function (n) { return n.length > 0; });
          try { localStorage.setItem(KEY, JSON.stringify({ at: Date.now(), names: names })); } catch (e) { /* 저장 못 하면 다음에 다시 받음 */ }
          return names;
        })
        .catch(function () { return null; });
    }
    var pending = waiting;
    pending.then(function (names) {
      if (names) done(names);
      else if (waiting === pending) waiting = null;
    });
  }
  var section = document.querySelector('.supporters');
  if (!section) return;
  var ICON = '<svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M10 2v2"/><path d="M14 2v2"/><path d="M16 8a1 1 0 0 1 1 1v8a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V9a1 1 0 0 1 1-1h14a4 4 0 1 1 0 8h-1"/><path d="M6 2v2"/></svg>';
  var list = section.querySelector('.supporter-list');
  load(function (names) {
    list.textContent = '';
    names.forEach(function (name) {
      var li = document.createElement('li');
      li.innerHTML = ICON;
      li.appendChild(document.createTextNode(name));
      list.appendChild(li);
    });
    section.hidden = names.length === 0;
  });
})();

// 위 막대의 계정 메뉴(에셋 사이트 chickxel.com/static/site.js의 머리글과 같은 모양).
// 열고 닫기, 언어 바꾸기(고른 언어를 기억하고 같은 쪽의 그 언어 페이지로),
// chickxel.com에서 열렸으면 로그인 상태(프로필·내 계정·관리·로그아웃)를 보인다. github.io에서는 세션을 볼 수 없어 로그인 단추만.
(function () {
  var box = document.getElementById('account-menu');
  if (!box) return;
  var btn = box.querySelector('.account-btn');
  var menu = box.querySelector('.menu');

  // 언어 줄(.lang-toggle)을 누르면 언어 목록이 펼쳐진다. 메뉴를 닫으면 다시 접는다.
  var langToggle = menu.querySelector('.lang-toggle');
  var langList = menu.querySelector('.lang-list');
  function setLangOpen(open) {
    if (!langToggle || !langList) return;
    langList.hidden = !open;
    langToggle.setAttribute('aria-expanded', String(open));
  }
  if (langToggle) langToggle.addEventListener('click', function () { setLangOpen(langList.hidden); });

  function setOpen(open) {
    menu.hidden = !open;
    btn.setAttribute('aria-expanded', String(open));
    if (!open) setLangOpen(false);
  }
  btn.addEventListener('click', function () { setOpen(menu.hidden); });
  document.addEventListener('click', function (e) { if (!box.contains(e.target)) setOpen(false); });
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && !menu.hidden) { setOpen(false); btn.focus(); }
  });

  var lang = document.documentElement.lang;
  menu.querySelectorAll('[data-lang]').forEach(function (a) {
    if (a.dataset.lang === lang) a.setAttribute('aria-current', 'true');
    a.addEventListener('click', function (e) {
      try { localStorage.setItem('chickxel-lang', a.dataset.lang); } catch (err) {}
      if (a.dataset.lang === lang) { e.preventDefault(); setOpen(false); return; }
      a.href = a.href.split('#')[0] + location.hash;
    });
  });

  if (location.hostname !== 'chickxel.com') return;
  menu.querySelector('[data-when="out"]').href = '/login?return=' + encodeURIComponent(location.pathname);
  // 로그인한 계정은 탭에 담아 두고 사이트 안에서 옮겨 다니는 동안 다시 쓴다(에셋 사이트 site.js의 getMe와 같은 열쇠).
  // 새로고침하거나 다른 사이트에서 들어오면 버리고 다시 묻는다. 로그인 안 된 상태는 담지 않는다(로그인하고 돌아오면 바로 보이게).
  var ME_KEY = 'cx-me';
  // withRewards의 대기 목록: null = 아직 안 불러옴, 배열 = 불러오는 중, false = 다 불러옴(showUser가 아래에서 바로 불리므로 여기서 정함)
  var rewardsWaiting = null;
  var cached = cachedMe();
  if (cached) showUser(cached);
  else fetch('/api/me', { credentials: 'same-origin', headers: { Accept: 'application/json' } })
    .then(function (res) { return res.ok ? res.json() : null; })
    .then(function (me) {
      if (!me) return;
      try { sessionStorage.setItem(ME_KEY, JSON.stringify(me)); } catch (e) { /* 저장 막힘: 쪽마다 묻는다 */ }
      showUser(me);
    })
    .catch(function () { /* 로그인 단추 그대로 */ });

  function cachedMe() {
    try {
      var nav = performance.getEntriesByType('navigation')[0];
      var inside = !!document.referrer && new URL(document.referrer).origin === location.origin;
      if (!inside || (nav && nav.type === 'reload')) { sessionStorage.removeItem(ME_KEY); return null; }
      var me = JSON.parse(sessionStorage.getItem(ME_KEY) || 'null');
      return me && typeof me === 'object' ? me : null;
    } catch (e) { return null; }
  }

  function avatarInto(host, url) {
    if (typeof url !== 'string' || !(/^https:\/\//i.test(url) || /^\/(?![\/\\])/.test(url))) return;
    var img = document.createElement('img');
    img.src = url;
    img.alt = '';
    img.referrerPolicy = 'no-referrer';
    img.addEventListener('error', function () { img.remove(); });
    host.textContent = '';
    host.appendChild(img);
  }

  function showUser(me) {
    menu.querySelectorAll('[data-when="in"]').forEach(function (el) { el.hidden = false; });
    menu.querySelector('[data-when="out"]').hidden = true;
    menu.querySelector('[data-when="admin"]').hidden = !me.isAdmin;
    var head = menu.querySelector('.menu-head');
    head.querySelector('strong').textContent = me.name;
    var headIcon = btn.querySelector('.account-icon').cloneNode(true);
    head.querySelector('.account-icon').replaceWith(headIcon);
    avatarInto(headIcon, me.avatarUrl);
    head.querySelector(':scope > div > span').textContent = '@' + me.handle;
    var icon = btn.querySelector('.account-icon');
    avatarInto(icon, me.avatarUrl);
    withRewards(function (LV, RW) { decorate(icon, me, LV, RW); });
    menu.querySelector('[data-logout]').addEventListener('click', function () {
      try { sessionStorage.removeItem(ME_KEY); } catch (e) { /* 저장 막힘 */ }
      fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin', headers: { 'X-Requested-With': 'chickxel' } })
        .then(function () { location.reload(); });
    });
  }

  // 에셋 사이트와 같은 레벨 배지·프로필 테두리·효과(사이트의 /static/levels.js·rewards.js — 보상 목록은 탭에 담겨 다음 쪽부터 바로 그림).
  function withRewards(fn) {
    if (rewardsWaiting === null) {
      rewardsWaiting = [];
      var left = 2;
      ['/static/levels.js', '/static/rewards.js'].forEach(function (src) {
        var s = document.createElement('script');
        s.src = src;
        s.async = false; // levels.js 다음 rewards.js 차례로
        s.onload = s.onerror = function () {
          if (--left) return;
          var LV = window.ChickxelLevels || null, RW = window.ChickxelRewards || null;
          rewardsWaiting.splice(0).forEach(function (f) { f(LV, RW); });
          rewardsWaiting = false;
        };
        document.head.appendChild(s);
      });
    }
    if (rewardsWaiting) rewardsWaiting.push(fn);
    else fn(window.ChickxelLevels || null, window.ChickxelRewards || null);
  }

  // 단추의 프로필 그림에 장착한 테두리·효과를, 그 옆에 레벨 배지를 붙인다(site.js accountMenu와 같은 모양).
  function decorate(icon, me, LV, RW) {
    var parent = icon.parentNode, next = icon.nextSibling;
    if (RW && me.rewards) {
      var wrap = RW.decorateAvatar(icon, me.rewards, 28);
      if (wrap !== icon) parent.insertBefore(wrap, next);
      next = wrap.nextSibling;
    }
    var b = LV && LV.badge(me.level);
    if (!b) return;
    var chip = document.createElement('span');
    chip.className = b.className;
    chip.textContent = b.text;
    chip.title = b.text;
    var level = document.createElement('span');
    level.className = 'account-level';
    level.appendChild(RW ? RW.badge(chip, b.level, me.rewards && me.rewards.badge, b.text) : chip);
    parent.insertBefore(level, next);
  }
})();
