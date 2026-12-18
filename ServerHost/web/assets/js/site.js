/* Starlight Cabaret landing — plain JS, no dependencies.
   Data: assets/i18n/<lang>.json (strings), assets/art/manifest.json (art, optional),
         /api/public/info (operator text and links, optional), /api/public/status (live, schema 1).
   Everything that comes from the server is put on the page with textContent, never as HTML. */
(function () {
  'use strict';

  var doc = document, root = doc.documentElement;
  var $ = function (id) { return doc.getElementById(id); };
  var lang = window.__scLang || 'en';
  var S = {};               // strings of the current language
  var art = null;           // manifest.json or null
  var info = {};            // /api/public/info
  var last = null;          // last good status
  var lastAt = 0;
  var reduceMotion = root.classList.contains('reduce-motion');
  var ART = 'assets/art/';

  // ---------------------------------------------------------------- helpers
  function t(key, vars) {
    var s = Object.prototype.hasOwnProperty.call(S, key) ? S[key] : key;
    if (vars) s = s.replace(/\{(\w+)\}/g, function (m, k) { return vars[k] != null ? String(vars[k]) : m; });
    return s;
  }
  function el(tag, cls, text) {
    var e = doc.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e;
  }
  function clear(node) { while (node.firstChild) node.removeChild(node.firstChild); }
  function getJSON(url, timeoutMs) {
    var ctl = 'AbortController' in window ? new AbortController() : null;
    var timer = ctl ? setTimeout(function () { ctl.abort(); }, timeoutMs || 5000) : 0;
    return fetch(url, { cache: 'no-store', credentials: 'same-origin', signal: ctl ? ctl.signal : undefined })
      .then(function (r) {
        clearTimeout(timer);
        if (!r.ok) throw new Error('HTTP ' + r.status);
        return r.json();
      }, function (e) { clearTimeout(timer); throw e; });
  }
  function safeColor(c) { return typeof c === 'string' && /^#[0-9a-fA-F]{6}$/.test(c) ? c : null; }
  function str(v, max) {
    if (v == null) return '';
    v = String(v).replace(/[\u0000-\u001f\u007f]/g, '').trim();
    return max && v.length > max ? v.slice(0, max - 1) + '…' : v;
  }
  function num(v) { v = Number(v); return isFinite(v) ? v : null; }
  function fmtTime(d) {
    try { return d.toLocaleTimeString(lang === 'ru' ? 'ru-RU' : 'en-GB', { hour: '2-digit', minute: '2-digit' }); }
    catch (e) { return ''; }
  }
  function safeUrl(u) {
    if (typeof u !== 'string') return null;
    u = u.trim();
    return /^https:\/\/[^\s"'<>]+$/i.test(u) || /^http:\/\/[^\s"'<>]+$/i.test(u) ? u : null;
  }

  // ---------------------------------------------------------------- i18n
  function applyStrings() {
    root.lang = lang;
    if (S.title) doc.title = S.title;
    doc.querySelectorAll('[data-i18n]').forEach(function (n) {
      var k = n.getAttribute('data-i18n');
      if (S[k] != null) n.textContent = S[k];
    });
    doc.querySelectorAll('[data-i18n-html]').forEach(function (n) {
      // Our own strings from assets/i18n only (never server data).
      var k = n.getAttribute('data-i18n-html');
      if (S[k] != null) n.innerHTML = S[k];
    });
    doc.querySelectorAll('[data-i18n-attr]').forEach(function (n) {
      n.getAttribute('data-i18n-attr').split(';').forEach(function (pair) {
        var p = pair.split(':');
        if (p.length === 2 && S[p[1]] != null) n.setAttribute(p[0], S[p[1]]);
      });
    });
    doc.querySelectorAll('.lang__btn').forEach(function (b) {
      b.setAttribute('aria-pressed', b.getAttribute('data-lang') === lang ? 'true' : 'false');
    });
    renderFeatures();
    renderSkins();
    renderGallery();
    renderInfo();
    if (last) renderStatus(last, lastAt); else { renderJoin(null); if (failures) renderFailure(lastDelayS); }
  }
  function loadLang(l) {
    return getJSON('assets/i18n/' + l + '.json', 6000).then(function (j) {
      S = j; lang = l; applyStrings();
    }).catch(function () { /* keep the English text baked into the HTML */ })
      .then(function () { root.classList.remove('i18n-pending'); });
  }
  doc.querySelectorAll('.lang__btn').forEach(function (b) {
    b.addEventListener('click', function () {
      var l = b.getAttribute('data-lang');
      if (l === lang) return;
      try { localStorage.setItem('sc.lang', l); } catch (e) {}
      loadLang(l);
    });
  });

  // ---------------------------------------------------------------- art
  // Manifest entries may be "file.webp" or {"file"|"webp": "...", "jpg"|"fallback": "...", "w", "h", "alt_ru", "alt_en"}.
  function artEntry(e) {
    if (!e) return null;
    if (typeof e === 'string') return { webp: /\.webp$/i.test(e) ? e : null, jpg: /\.webp$/i.test(e) ? null : e };
    var main = e.webp || e.file || e.src || null, fb = e.jpg || e.fallback || null;
    if (main && !/\.webp$/i.test(main) && !fb) { fb = main; main = null; }
    return { webp: main, jpg: fb, w: num(e.w || e.width), h: num(e.h || e.height),
      alt: e['alt_' + lang] || e.alt || '', caption: e['caption_' + lang] || e.caption || e['alt_' + lang] || '',
      thumb: e.thumb || null, key: e.key || null };
  }
  function cleanPath(p) { return typeof p === 'string' && /^[\w./-]+$/.test(p) && p.indexOf('..') < 0 ? ART + p : null; }
  function picture(entry, alt, lazy, sizes) {
    var a = artEntry(entry);
    if (!a) return null;
    var webp = cleanPath(a.webp), jpg = cleanPath(a.jpg);
    if (!webp && !jpg) return null;
    var pic = doc.createElement('picture');
    if (webp && jpg) { var s = doc.createElement('source'); s.type = 'image/webp'; s.srcset = webp; pic.appendChild(s); }
    var img = doc.createElement('img');
    img.src = jpg || webp;
    img.alt = alt != null ? alt : (a.alt || '');
    img.decoding = 'async';
    if (lazy) img.loading = 'lazy';
    if (a.w && a.h) { img.width = a.w; img.height = a.h; }
    if (sizes) img.sizes = sizes;
    img.addEventListener('error', function () { pic.classList.add('is-broken'); });
    pic.appendChild(img);
    return pic;
  }
  function loadArt() {
    return getJSON(ART + 'manifest.json', 5000).then(function (m) {
      if (m && typeof m === 'object') art = m;
    }).catch(function () { art = null; });
  }
  function renderHero() {
    var holder = $('heroPic');
    if (!art || !art.hero) return;
    var pic = picture(art.hero, '', false);
    if (!pic) return;
    var img = pic.querySelector('img');
    img.fetchPriority = 'high';
    img.addEventListener('load', function () { holder.hidden = false; requestAnimationFrame(function () { holder.classList.add('is-in'); }); });
    clear(holder);
    while (pic.firstChild) holder.appendChild(pic.firstChild);
  }

  // ---------------------------------------------------------------- features
  var FEATURES = [
    ['stage', 'M12 3a3 3 0 0 1 3 3v5a3 3 0 0 1-6 0V6a3 3 0 0 1 3-3zm-6 8a6 6 0 0 0 12 0M12 17v4M8 21h8'],
    ['karaoke', 'M9 18V5l11-2v13M9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0zm11-2a3 3 0 1 1-6 0 3 3 0 0 1 6 0z'],
    ['quests', 'M4 21V8l8-5 8 5v13H4zm5 0v-6h6v6M9 10h.01M15 10h.01'],
    ['train', 'M6 3h12a2 2 0 0 1 2 2v10a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V5a2 2 0 0 1 2-2zm-2 8h16M8 21l2-3m6 3-2-3M8 14.5h.01M16 14.5h.01'],
    ['snow', 'M12 2v20M3.3 7l17.4 10M3.3 17 20.7 7M9 4l3 2 3-2M9 20l3-2 3 2'],
    ['shop', 'M3 10l2-6h14l2 6M4 10v10h16V10M3 10h18M10 20v-5h4v5'],
    ['lights', 'M12 2l1.8 5.4H19l-4.4 3.3 1.7 5.3L12 12.8 7.7 16l1.7-5.3L5 7.4h5.2zM5 21h14'],
    ['screen', 'M3 4h18v12H3zM8 20h8M12 16v4M10 8l4 2-4 2z'],
    ['costumes', 'M8 3l4 3 4-3 5 4-3 3v11H6V10L3 7z']
  ];
  function featureArt(key) {
    if (!art || !Array.isArray(art.features)) return null;
    for (var i = 0; i < art.features.length; i++) if (art.features[i] && art.features[i].key === key) return art.features[i];
    return null;
  }
  function svgIcon(d) {
    var ns = 'http://www.w3.org/2000/svg', s = doc.createElementNS(ns, 'svg'), p = doc.createElementNS(ns, 'path');
    s.setAttribute('viewBox', '0 0 24 24'); s.setAttribute('aria-hidden', 'true'); s.setAttribute('class', 'card__icon');
    p.setAttribute('d', d); s.appendChild(p); return s;
  }
  function renderFeatures() {
    var ul = $('featureCards');
    clear(ul);
    FEATURES.forEach(function (f, i) {
      var li = el('li', 'card card--' + f[0]);
      var media = el('div', 'card__media');
      var fa = featureArt(f[0]);
      var pic = fa ? picture(fa.file ? fa : fa, '', true, '(max-width: 700px) 100vw, 400px') : null;
      if (pic) { media.appendChild(pic); media.classList.add('has-art'); }
      else { media.classList.add('card__media--ph', 'ph-' + (i % 3)); media.appendChild(svgIcon(f[1])); }
      li.appendChild(media);
      var body = el('div', 'card__body');
      var h = el('h3', 'card__title'); if (pic) h.appendChild(svgIcon(f[1])); h.appendChild(doc.createTextNode(t('f.' + f[0] + '.t')));
      body.appendChild(h);
      body.appendChild(el('p', 'card__text', t('f.' + f[0] + '.d')));
      li.appendChild(body);
      ul.appendChild(li);
    });
  }

  // ---------------------------------------------------------------- costumes
  var SKINS = ['grandfather', 'snowmaiden', 'lamplighter', 'nutcracker', 'ballerina', 'baker', 'chorister', 'toymaker', 'herald', 'flower'];
  var SKIN_HUES = ['velvet', 'snow', 'aurora', 'velvet', 'rose', 'brass', 'aurora', 'brass', 'snow', 'rose'];
  function renderSkins() {
    var ul = $('skinStrip');
    clear(ul);
    var list = art && Array.isArray(art.skins) && art.skins.length ? art.skins : null;
    var items = list ? list.map(function (s) { return { art: s, name: (s && (s['name_' + lang] || s.name)) || '' }; })
      : SKINS.map(function (k, i) { return { key: k, hue: SKIN_HUES[i], name: t('skin.' + k) }; });
    items.forEach(function (it) {
      var li = el('li', 'skin');
      var fig = el('figure', 'skin__fig');
      var media = el('div', 'skin__media');
      var pic = it.art ? picture(it.art, it.name, true) : null;
      if (pic) media.appendChild(pic);
      else {
        media.classList.add('skin__media--ph', 'hue-' + it.hue);
        media.appendChild(el('span', 'skin__mono'));
        media.appendChild(el('span', 'skin__spark'));
      }
      fig.appendChild(media);
      fig.appendChild(el('figcaption', 'skin__name', it.name));
      li.appendChild(fig);
      ul.appendChild(li);
    });
    var more = el('li', 'skin skin--more');
    var mf = el('div', 'skin__fig');
    mf.appendChild(el('div', 'skin__media skin__media--more', t('skin.more')));
    mf.appendChild(el('p', 'skin__name', t('skin.moreSub')));
    more.appendChild(mf);
    ul.appendChild(more);
  }

  // ---------------------------------------------------------------- gallery + lightbox
  var SHOTS = ['hall', 'stage', 'estate', 'train', 'quest', 'rink'];
  var shots = [];
  function renderGallery() {
    var ul = $('gallery-grid');
    clear(ul);
    var list = art && Array.isArray(art.screens) && art.screens.length ? art.screens : null;
    shots = list ? list.map(function (s, i) {
      var a = artEntry(s) || {};
      return { art: s, cap: a.caption || a.alt || t('gallery.shot', { n: i + 1 }) };
    }) : SHOTS.map(function (k) { return { art: null, cap: t('shot.' + k) }; });
    shots.forEach(function (s, i) {
      var li = el('li', 'shot' + (i === 0 ? ' shot--wide' : ''));
      if (s.art) {
        var b = el('button', 'shot__btn');
        b.type = 'button';
        b.setAttribute('aria-label', t('gallery.open', { name: s.cap }));
        var thumbEntry = s.art && s.art.thumb ? { file: s.art.thumb, w: s.art.w, h: s.art.h } : s.art;
        var pic = picture(thumbEntry, '', true, '(max-width: 700px) 100vw, 50vw');
        if (pic) b.appendChild(pic);
        b.appendChild(el('span', 'shot__cap', s.cap));
        b.addEventListener('click', function () { openLb(i, b); });
        li.appendChild(b);
      } else {
        var ph = el('div', 'shot__ph ph-' + (i % 3));
        ph.appendChild(el('span', 'shot__soon', t('gallery.soon')));
        ph.appendChild(el('span', 'shot__cap', s.cap));
        li.appendChild(ph);
      }
      ul.appendChild(li);
    });
  }
  var lb = $('lightbox'), lbIdx = 0, lbOpener = null;
  function showLb(i) {
    lbIdx = (i + shots.length) % shots.length;
    var s = shots[lbIdx], box = $('lbImg');
    clear(box);
    var pic = picture(s.art, s.cap, false);
    if (pic) box.appendChild(pic);
    $('lbCap').textContent = s.cap + '  ·  ' + (lbIdx + 1) + ' / ' + shots.length;
  }
  function openLb(i, opener) {
    if (!lb || typeof lb.showModal !== 'function') return;
    lbOpener = opener; showLb(i); lb.showModal(); $('lbClose').focus();
  }
  if (lb) {
    $('lbPrev').addEventListener('click', function () { showLb(lbIdx - 1); });
    $('lbNext').addEventListener('click', function () { showLb(lbIdx + 1); });
    $('lbClose').addEventListener('click', function () { lb.close(); });
    lb.addEventListener('click', function (e) { if (e.target === lb) lb.close(); });
    lb.addEventListener('keydown', function (e) {
      if (e.key === 'ArrowLeft') { e.preventDefault(); showLb(lbIdx - 1); }
      if (e.key === 'ArrowRight') { e.preventDefault(); showLb(lbIdx + 1); }
    });
    lb.addEventListener('close', function () { if (lbOpener) lbOpener.focus(); });
  }

  // ---------------------------------------------------------------- operator info
  function renderInfo() {
    var desc = info['description_' + lang] || '';
    var jd = $('joinDesc');
    jd.textContent = str(desc, 600); jd.hidden = !desc;
    var site = safeUrl(info.site), discord = safeUrl(info.discord);
    var ls = $('lnkSite'); if (site) { ls.href = site; ls.hidden = false; } else ls.hidden = true;
    var ld = $('lnkDiscord'); if (discord) { ld.href = discord; ld.hidden = false; } else ld.hidden = true;
    var ts = safeUrl(info.thunderstore); if (ts) $('lnkThunderstore').href = ts;
  }
  function serverName(s) {
    return str((s && s.server && s.server.name) || info.display_name || 'Starlight Cabaret', 80);
  }

  // ---------------------------------------------------------------- join card
  function renderJoin(s) {
    var srv = s && s.server ? s.server : {};
    var host = str(srv.address, 255) || location.hostname || '—';
    var port = num(srv.port) || 27000;
    var room = str(srv.room, 80);
    $('jHost').textContent = host;
    $('jPort').textContent = String(port);
    $('jRoom').textContent = room;
    $('jRoomRow').hidden = !room;
    $('sAddr').textContent = host + ':' + port;
    var cfg = '[Native server]\nHost = ' + host + '\nPort = ' + port + (room ? '\nRoom = ' + room : '');
    $('cfgCode').textContent = cfg;
    $('joinPw').hidden = !srv.password_protected;
  }
  var copiedTimer = 0;
  doc.addEventListener('click', function (e) {
    var b = e.target.closest ? e.target.closest('.copy') : null;
    if (!b) return;
    var src = $(b.getAttribute('data-copy'));
    if (!src) return;
    var text = src.textContent;
    var done = function (ok) {
      var label = (b.getAttribute('data-copy') === 'cfgCode') ? '[Native server]' : text;
      $('copied').textContent = ok ? t('copy.done', { what: label }) : t('copy.fail');
      b.classList.add(ok ? 'is-ok' : 'is-fail');
      clearTimeout(copiedTimer);
      copiedTimer = setTimeout(function () { $('copied').textContent = ''; b.classList.remove('is-ok', 'is-fail'); }, 2600);
    };
    if (navigator.clipboard && window.isSecureContext) navigator.clipboard.writeText(text).then(function () { done(true); }, function () { done(fallbackCopy(text)); });
    else done(fallbackCopy(text));
  });
  function fallbackCopy(text) {
    var ta = el('textarea'); ta.value = text; ta.setAttribute('readonly', '');
    ta.className = 'offscreen'; doc.body.appendChild(ta); ta.select();
    var ok = false; try { ok = doc.execCommand('copy'); } catch (e) {}
    doc.body.removeChild(ta); return ok;
  }

  // ---------------------------------------------------------------- live status
  function setBadge(state, text) {
    var b = $('liveBadge'), top = $('topStatus');
    b.setAttribute('data-state', state); top.setAttribute('data-state', state);
    $('liveBadgeText').textContent = text;
    top.querySelector('.chip__text').textContent = text;
    $('liveBadgeText').removeAttribute('data-i18n');
    top.querySelector('.chip__text').removeAttribute('data-i18n');
  }
  function renderStatus(s, at) {
    var srv = s.server || {}, online = srv.online === true;
    var players = s.players || {}, count = online ? (num(players.count) || 0) : 0, cap = num(srv.capacity);
    var name = serverName(s);
    var evening = online && s.evening && s.evening.running === true;

    setBadge(online ? 'online' : 'offline', online ? t('status.online') : t('status.offline'));
    $('liveBox').setAttribute('data-state', online ? 'online' : 'offline');
    $('sName').textContent = name;
    $('sCount').textContent = String(count);
    $('sCap').textContent = cap ? ' / ' + cap : '';
    $('sCountK').textContent = t(online ? 'live.players' : 'live.playersOff');
    $('sMeter').style.setProperty('--fill', cap ? Math.min(1, count / cap).toFixed(3) : '0');

    var te = $('teaser');
    te.textContent = evening ? t('live.evening') : (online ? t('live.calm') : t('live.closed'));
    te.setAttribute('data-evening', evening ? '1' : '0');
    te.hidden = false;

    var hs = $('heroServer');
    hs.textContent = !online ? t('hero.serverOffline', { name: name })
      : evening ? t('hero.serverEvening', { name: name, count: count }) : t('hero.serverOnline', { name: name, count: count });
    hs.setAttribute('data-state', online ? 'online' : 'offline');
    hs.hidden = false;

    renderJoin(s);
    renderPlayers(online, players, count);
    $('liveFoot').textContent = t('live.updated', { time: fmtTime(new Date(at)) });
  }
  function renderPlayers(online, p, count) {
    var box = $('players');
    clear(box);
    if (!online) { box.appendChild(el('p', 'muted', t('live.offlineWho'))); return; }
    if (count === 0) { box.appendChild(el('p', 'muted', t('live.nobody'))); return; }
    var list = Array.isArray(p.list) ? p.list : null;
    if (p.names_public === false || !list) { box.appendChild(el('p', 'muted', t('live.hidden'))); return; }
    var names = list.map(function (x) { return str(x && x.name, 32); }).filter(Boolean);
    var MAX = 40;
    var ul = el('ul', 'names');
    ul.setAttribute('aria-label', t('live.who'));
    names.slice(0, MAX).forEach(function (n) { ul.appendChild(el('li', 'name', n)); });
    if (names.length > MAX) ul.appendChild(el('li', 'name name--more', t('live.more', { n: names.length - MAX })));
    box.appendChild(ul);
  }
  var lastDelayS = 5;
  function renderFailure(delayS) {
    lastDelayS = delayS;
    if (last) {
      setBadge('unknown', t('status.unknown'));
      $('liveFoot').textContent = t('live.stale', { time: fmtTime(new Date(lastAt)) });
    } else {
      setBadge('unknown', t('status.unknown'));
      $('liveFoot').textContent = t('live.unreachable', { s: delayS });
      var pb = $('players'); clear(pb); pb.appendChild(el('p', 'muted', t('live.waiting')));
      $('teaser').hidden = true;
      $('sCount').textContent = '?'; $('sCap').textContent = '';
      $('sCountK').textContent = t('live.playersUnknown');
      $('liveBox').setAttribute('data-state', 'unknown');
      $('sMeter').style.setProperty('--fill', '0');
      $('heroServer').hidden = true;
      renderJoin(null);
    }
  }

  // Polling: 5 s while visible and online; 15 s when the world is offline; 60 s while the tab is hidden;
  // on errors back off 5 → 10 → 20 → 40 → 60 s. One request in flight at a time.
  var pollTimer = 0, failures = 0, inflight = false;
  function nextDelay(ok, online) {
    if (doc.hidden) return 60000;
    if (!ok) return Math.min(60000, 5000 * Math.pow(2, Math.max(0, failures - 1)));
    return online ? 5000 : 15000;
  }
  function schedule(ms) { clearTimeout(pollTimer); pollTimer = setTimeout(poll, ms); }
  function poll() {
    if (inflight) return;
    inflight = true;
    getJSON('/api/public/status', 4500).then(function (s) {
      if (!s || typeof s !== 'object' || !s.server) throw new Error('bad payload');
      failures = 0; last = s; lastAt = Date.now();
      if (S._lang) renderStatus(s, lastAt);
      schedule(nextDelay(true, s.server.online === true));
    }).catch(function () {
      failures++;
      var d = nextDelay(false);
      lastDelayS = Math.round(d / 1000);
      if (S._lang) renderFailure(lastDelayS);
      schedule(d);
    }).then(function () { inflight = false; });
  }
  doc.addEventListener('visibilitychange', function () {
    if (!doc.hidden && Date.now() - lastAt > 4000) { failures = Math.min(failures, 1); schedule(50); }
  });

  // ---------------------------------------------------------------- snow + parallax
  function startSnow() {
    var c = $('snow');
    if (!c || reduceMotion || !c.getContext) { if (c) c.hidden = true; return; }
    var ctx = c.getContext('2d'), flakes = [], W = 0, H = 0, dpr = 1, running = false, visible = true, raf = 0, lastT = 0;
    function size() {
      dpr = Math.min(2, window.devicePixelRatio || 1);
      W = c.clientWidth; H = c.clientHeight;
      c.width = Math.round(W * dpr); c.height = Math.round(H * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      var n = Math.round(Math.min(90, W * H / 16000));
      while (flakes.length < n) flakes.push(mk(true));
      flakes.length = n;
    }
    function mk(any) {
      var r = Math.random();
      return { x: Math.random() * W, y: any ? Math.random() * H : -6, r: 0.6 + r * r * 2.4,
        vy: 12 + r * 30, ph: Math.random() * 6.28, sw: 6 + Math.random() * 14, a: 0.35 + r * 0.5 };
    }
    function frame(ts) {
      raf = 0;
      if (!running) return;
      var dt = Math.min(0.05, (ts - (lastT || ts)) / 1000); lastT = ts;
      ctx.clearRect(0, 0, W, H);
      for (var i = 0; i < flakes.length; i++) {
        var f = flakes[i];
        f.y += f.vy * dt; f.ph += dt * 0.8;
        if (f.y > H + 6) { flakes[i] = f = mk(false); }
        var x = f.x + Math.sin(f.ph) * f.sw;
        ctx.globalAlpha = f.a;
        ctx.beginPath(); ctx.arc(x, f.y, f.r, 0, 6.2832); ctx.fillStyle = '#f4f7ff'; ctx.fill();
      }
      raf = requestAnimationFrame(frame);
    }
    function update() {
      var want = visible && !doc.hidden;
      if (want && !running) { running = true; lastT = 0; if (!raf) raf = requestAnimationFrame(frame); }
      else if (!want) running = false;
    }
    size();
    window.addEventListener('resize', function () { size(); }, { passive: true });
    doc.addEventListener('visibilitychange', update);
    if ('IntersectionObserver' in window) new IntersectionObserver(function (e) { visible = e[0].isIntersecting; update(); }).observe(c);
    update();
  }
  function startParallax() {
    if (reduceMotion) return;
    var artEl = doc.querySelector('.hero__art'), ticking = false;
    window.addEventListener('scroll', function () {
      if (ticking) return; ticking = true;
      requestAnimationFrame(function () {
        ticking = false;
        var y = window.scrollY;
        if (y < window.innerHeight * 1.2) artEl.style.setProperty('--py', (y * 0.18).toFixed(1) + 'px');
      });
    }, { passive: true });
  }

  // ---------------------------------------------------------------- start
  var infoP = getJSON('/api/public/info', 4000).then(function (j) { if (j && typeof j === 'object') info = j; }).catch(function () {});
  Promise.all([loadArt(), infoP]).then(function () {
    renderHero();
    return loadLang(lang);
  });
  // Show the baked-in English placeholders right away if strings are slow; loadLang re-renders.
  renderFeatures(); renderSkins(); renderGallery(); renderJoin(null);
  poll();
  startSnow();
  startParallax();
})();
