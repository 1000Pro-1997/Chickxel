(function () {
  'use strict';
  var dialog = document.getElementById('my-chick');
  var status = document.getElementById('my-chick-status');
  var login = document.getElementById('my-chick-login');
  var start = document.getElementById('my-chick-start');
  var email = document.getElementById('my-chick-email');
  var code = document.getElementById('my-chick-code');
  var edit = document.getElementById('my-chick-edit');
  var look = edit.elements.mascot;
  var preview = document.getElementById('my-chick-preview');
  var assetBase = new URL('assets/mascot/', document.currentScript.src);
  var close = document.getElementById('my-chick-close');
  var inquiry = document.getElementById('my-chick-inquiry');
  var ask = document.getElementById('my-chick-ask');
  var SHOT_TYPES = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];
  var busy = false;
  // 문의를 열기 전 단계(돌아가기·보낸 뒤 그 단계로)
  var shown = { control: null, message: null };
  var before = shown;
  login.href = '/login?return=' + encodeURIComponent(location.pathname);

  async function request(action, method, payload) {
    var headers = { Accept: 'application/json' };
    var form = payload instanceof FormData;
    if (payload) {
      if (!form) headers['Content-Type'] = 'application/json';
      headers['X-Requested-With'] = 'chickxel';
    }
    var response = await fetch('/api/me/village' + action, { method: method, headers: headers, credentials: 'same-origin', body: payload && (form ? payload : JSON.stringify(payload)) });
    if (response.status === 401) { step(login); return null; }
    return response;
  }

  function step(control, message) {
    [login, start, email, code, edit, inquiry].forEach(function (item) { item.hidden = item !== control; });
    status.textContent = message ? status.dataset[message] : '';
    // 후원 인증을 못 한 사람(인증 전·코드 입력·유효한 후원 없음)만 문의할 수 있다
    ask.hidden = !(control === start || control === email || control === code || message === 'ineligible');
    if (control !== inquiry) shown = { control: control, message: message === 'ineligible' ? message : null };
    if (dialog.open) (control ? control.querySelector('input, select') || control : close).focus();
  }

  function updatePreview() { preview.src = new URL('chick-' + look.value + '.png', assetBase).href; }
  function showChick(chick, message) {
    if (!chick) { step(start); return; }
    if (!chick.eligible) { step(null, 'ineligible'); return; }
    look.value = chick.mascot;
    edit.elements.crop.value = chick.crop;
    edit.elements.public.checked = chick.public;
    updatePreview();
    step(edit, message);
  }

  document.getElementById('my-chick-open').addEventListener('click', async function () {
    dialog.showModal();
    if (busy) return;
    busy = true;
    step(null, 'loading');
    try {
      var response = await request('');
      if (response && !response.ok) throw Error();
      if (response) showChick((await response.json()).chick);
    } catch (e) {
      step(null, 'error');
    } finally {
      busy = false;
    }
  });
  close.addEventListener('click', function () { dialog.close(); });
  dialog.addEventListener('close', function () { code.reset(); email.reset(); inquiry.reset(); });
  ask.addEventListener('click', function () {
    if (busy) return;
    before = shown;
    if (!inquiry.elements.email.value) inquiry.elements.email.value = email.elements.email.value;
    step(inquiry);
  });
  document.getElementById('my-chick-ask-back').addEventListener('click', function () { if (!busy) step(before.control, before.message); });
  dialog.addEventListener('keydown', function (event) {
    if (event.key === 'Enter' && event.target.matches('input:not([type=checkbox])')) event.preventDefault();
  });
  start.addEventListener('click', function () { step(email); });
  document.getElementById('my-chick-retry').addEventListener('click', function () { if (!busy) step(email); });
  look.addEventListener('change', updatePreview);

  function submit(form, action) {
    form.addEventListener('submit', async function (event) {
      event.preventDefault();
      if (busy) return;
      busy = true;
      var button = form.querySelector('button[type=submit]');
      button.disabled = true;
      try {
        await action();
      } catch (e) {
        status.textContent = status.dataset.error;
      } finally {
        button.disabled = false;
        busy = false;
      }
    });
  }
  function residentsChanged() { document.dispatchEvent(new Event('chickxel:residents-changed')); }
  submit(email, async function () {
    var response = await request('/code', 'POST', { email: email.elements.email.value, lang: document.documentElement.lang });
    if (!response) return;
    if (!response.ok) throw Error();
    code.reset();
    step(code, 'sent');
  });
  submit(code, async function () {
    var response = await request('/claim', 'POST', { code: code.elements.code.value });
    if (!response) return;
    if (response.status === 400) { step(code, 'badCode'); code.elements.code.select(); return; }
    if (!response.ok) throw Error();
    email.reset();
    code.reset();
    showChick((await response.json()).chick);
    residentsChanged();
  });
  submit(edit, async function () {
    var response = await request('', 'PUT', { mascot: look.value, crop: edit.elements.crop.value, public: edit.elements.public.checked });
    if (!response) return;
    if (response.status === 403) {
      var current = await request('');
      if (!current) return;
      if (current.ok && (await current.json()).chick?.eligible === false) { step(null, 'ineligible'); residentsChanged(); return; }
    }
    if (!response.ok) throw Error();
    showChick((await response.json()).chick, 'saved');
    residentsChanged();
  });
  submit(inquiry, async function () {
    var shots = Array.prototype.slice.call(inquiry.elements.shots.files);
    if (shots.length > 3 || shots.some(function (f) { return f.size > 4 * 1024 * 1024 || SHOT_TYPES.indexOf(f.type) < 0; })) {
      status.textContent = status.dataset.askBadShots;
      return;
    }
    var response = await request('/inquiry', 'POST', new FormData(inquiry));
    if (!response) return;
    if (response.status === 429) { status.textContent = status.dataset.askLimit; return; }
    if (response.status === 400) {
      var detail = ((await response.json().catch(function () { return null; })) || {}).detail;
      if (Array.isArray(detail) && detail.some(function (d) { return d.field === 'shots'; })) { status.textContent = status.dataset.askBadShots; return; }
    }
    if (!response.ok) throw Error();
    inquiry.reset();
    step(before.control, 'askSent');
  });
})();
