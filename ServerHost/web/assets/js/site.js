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
    renderAlbum();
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
      alt: e['alt_' + lang] || byLang(e.alt) || '', caption: e['caption_' + lang] || byLang(e.caption) || e['alt_' + lang] || byLang(e.alt) || '',
      thumb: e.thumb || null, key: e.key || null };
  }
  // A manifest text is a plain string or {"en": "...", "ru": "..."}.
  function byLang(v) {
    if (typeof v === 'string') return v;
    if (v && typeof v === 'object') return typeof v[lang] === 'string' ? v[lang] : (typeof v.en === 'string' ? v.en : '');
    return '';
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
  // ---------------------------------------------------------------- features
  // The six cards (keys = the art manifest's feature keys). Short copy on purpose: the estate is for discovering.
  var FEATURES = [
    ['stage-dj', 'M12 3a3 3 0 0 1 3 3v5a3 3 0 0 1-6 0V6a3 3 0 0 1 3-3zm-6 8a6 6 0 0 0 12 0M12 17v4M8 21h8'],
    ['karaoke', 'M9 18V5l11-2v13M9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0zm11-2a3 3 0 1 1-6 0 3 3 0 0 1 6 0z'],
    ['quests', 'M4 21V8l8-5 8 5v13H4zm5 0v-6h6v6M9 10h.01M15 10h.01'],
    ['train', 'M6 3h12a2 2 0 0 1 2 2v10a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V5a2 2 0 0 1 2-2zm-2 8h16M8 21l2-3m6 3-2-3M8 14.5h.01M16 14.5h.01'],
    ['lights', 'M12 2l1.8 5.4H19l-4.4 3.3 1.7 5.3L12 12.8 7.7 16l1.7-5.3L5 7.4h5.2zM5 21h14'],
    ['snow', 'M12 2v20M3.3 7l17.4 10M3.3 17 20.7 7M9 4l3 2 3-2M9 20l3-2 3 2']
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
      var pic = fa ? picture(fa, artEntry(fa).alt, true, '(max-width: 700px) 100vw, 400px') : null;
      if (pic) { media.appendChild(pic); media.classList.add('has-art'); }
      else { media.classList.add('card__media--ph', 'ph-' + (i % 3)); media.appendChild(svgIcon(f[1])); }
      li.appendChild(media);
      var body = el('div', 'card__body');
      var h = el('h3', 'card__title'); h.appendChild(doc.createTextNode(t('f.' + f[0] + '.t')));
      body.appendChild(h);
      body.appendChild(el('p', 'card__text', t('f.' + f[0] + '.d')));
      li.appendChild(body);
      ul.appendChild(li);
    });
  }

  // ---------------------------------------------------------------- costumes
  var SKINS_TOTAL = 43;   // costumes in the mod; the page shows the portraits it has art for
  function renderSkins() {
    var line = $('lineup');
    clear(line);
    if (art && art.skins_strip) {
      var sp = picture(art.skins_strip, artEntry(art.skins_strip).alt, true, '100vw');
      if (sp) line.appendChild(sp);
    }
    line.hidden = !line.firstChild;
    var ul = $('skinStrip');
    clear(ul);
    var list = art && Array.isArray(art.skins) ? art.skins : [];
    list.forEach(function (s) {
      if (!s) return;
      var name = str(s['name_' + lang] || byLang(s.name), 40), role = str(byLang(s.role), 60);
      var li = el('li', 'skin');
      var fig = el('figure', 'skin__fig');
      var media = el('div', 'skin__media');
      var pic = picture(s, name + (role ? ' — ' + role : ''), true);
      if (pic) media.appendChild(pic); else media.classList.add('skin__media--ph', 'hue-velvet');
      fig.appendChild(media);
      var cap = el('figcaption', 'skin__name', name);
      if (role) cap.appendChild(el('span', 'skin__role', role));
      fig.appendChild(cap);
      li.appendChild(fig);
      ul.appendChild(li);
    });
    var rest = SKINS_TOTAL - list.length;
    if (rest > 0) {
      var more = el('li', 'skin skin--more');
      var mf = el('div', 'skin__fig');
      mf.appendChild(el('div', 'skin__media skin__media--more', t('skin.more', { n: rest })));
      mf.appendChild(el('p', 'skin__name', t('skin.moreSub')));
      more.appendChild(mf);
      ul.appendChild(more);
    }
  }

  // ---------------------------------------------------------------- gallery + lightbox
  var SHOTS = ['hall-stage', 'hall-door', 'hall-exterior', 'station-court', 'train-ride', 'karaoke-hall', 'skating-pond'];
  var shots = [];
  function renderGallery() {
    var ul = $('gallery-grid');
    clear(ul);
    var list = art && Array.isArray(art.screens) && art.screens.length ? art.screens : null;
    shots = list ? list.map(function (s, i) {
      var a = artEntry(s) || {}, k = s && s.key ? 'shot.' + s.key : '';
      var short = k && Object.prototype.hasOwnProperty.call(S, k) ? S[k] : '';
      return { art: s, cap: short || a.caption || t('gallery.shot', { n: i + 1 }), alt: a.alt || short };
    }) : SHOTS.map(function (k) { return { art: null, cap: t('shot.' + k) }; });
    shots.forEach(function (s, i) {
      var li = el('li', 'shot' + (i === 0 ? ' shot--wide' : (i >= 5 ? ' shot--half' : '')));
      if (s.art) {
        var b = el('button', 'shot__btn');
        b.type = 'button';
        b.setAttribute('aria-label', t('gallery.open', { name: s.cap }));
        var thumbEntry = s.art && s.art.thumb ? { file: s.art.thumb, w: s.art.w, h: s.art.h } : s.art;
        var pic = picture(thumbEntry, '', true, i === 0 ? '(max-width: 700px) 100vw, 50vw' : '(max-width: 700px) 50vw, 25vw');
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
  // Only the server selects which portraits and names are public. Build the
  // image path from the constrained identifier, never from a supplied URL.
  var photos = [], visibleCount = 3, before = null, loadingPhotos = false;
  var album = $('portraits'), older = $('olderPhotos');
  var portraitId = /^portrait-[0-9]{1,24}-[0-9]{1,6}$/;
  // Draw on the full-resolution image. The thumbnail, enlarged view and
  // saved image use the same pixels, even when the gallery changes width.
  // The same layout as the in-game print (Mod/PhotoNames.cs PortraitLabels):
  // a 68 px plate whose pointer ends just over the head; a clash moves the
  // later plate aside a little or up a row, whichever moves it least.
  function placeLabel(x, top, w, used) {
    var PLATE = 68, LIFT = 90, ROW = 78, GAP = 6, M = 10, W = 1600, H = 1200;
    var y0 = Math.max(M, top - LIFT), left0 = Math.max(M, Math.min(W - M - w, x - w / 2));
    var best = { left: left0, y: y0 }, cost = Infinity;
    function clear(left, y) {
      return used.every(function (o) {
        return !(left < o.left + o.w + GAP && o.left < left + w + GAP && y < o.y + PLATE + GAP && o.y < y + PLATE + GAP);
      });
    }
    function attempt(left, y) {
      if (left < M - .01 || left + w > W - M + .01 || y < M - .01 || y + PLATE > H - M + .01) return;
      if (left !== left0 && (x < left + 18 || x > left + w - 18)) return;
      var c = Math.abs(left - left0) + (y <= y0 ? 2 : 5) * Math.abs(y - y0);
      if (c < cost && clear(left, y)) { cost = c; best = { left: left, y: y }; }
    }
    for (var k = 0; k <= 8; k++) {
      (k ? [y0 - k * ROW, y0 + k * ROW] : [y0]).forEach(function (y) {
        attempt(left0, y);
        used.forEach(function (o) { attempt(o.left + o.w + GAP, y); attempt(o.left - GAP - w, y); });
      });
    }
    return { left: best.left, y: best.y, w: w };
  }
  function labelPortrait(img, photo) {
    var canvas = el('canvas'), placed = [];
    canvas.width = 1600; canvas.height = 1200;
    var ctx = canvas.getContext('2d');
    if (!ctx) return;
    ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    // Older archive entries may only have a left-to-right roster.
    var labels = photo.names.map(function (name, i) {
      var point = photo.heads[i];
      var ok = Array.isArray(point) && isFinite(point[0]) && isFinite(point[1]);
      return { name: name, i: i, x: ok ? +point[0] : (i + 1) * canvas.width / (photo.names.length + 1), top: ok ? +point[1] : 176 };
    });
    labels.sort(function (a, b) { return a.x - b.x || a.i - b.i; });
    labels.forEach(function (label) {
      var name = label.name, x = label.x, size = 44;
      function measure() {
        ctx.font = '700 ' + size + 'px system-ui, sans-serif';
        return ctx.measureText(name).width;
      }
      while (measure() > 316 && size > 26) size -= 2;
      var width = Math.max(100, Math.min(368, Math.ceil(measure()) + 52));
      var spot = placeLabel(x, label.top, width, placed);
      placed.push(spot);
      var left = spot.left, y = spot.y;
      var pointer = Math.min(left + width - 18, Math.max(x, left + 18));
      ctx.fillStyle = '#f4cb72';
      ctx.beginPath(); ctx.moveTo(pointer - 11, y + 67);
      ctx.lineTo(pointer, y + 79); ctx.lineTo(pointer + 11, y + 67); ctx.fill();
      ctx.beginPath();
      if (ctx.roundRect) ctx.roundRect(left, y, width, 68, 16);
      else ctx.rect(left, y, width, 68);
      ctx.fillStyle = 'rgba(14,25,50,.96)'; ctx.fill();
      ctx.strokeStyle = '#f4cb72'; ctx.lineWidth = 3; ctx.stroke();
      ctx.fillStyle = '#fff5d3';
      ctx.fillText(name, left + width / 2, y + 35, width - 38);
    });
    img.src = canvas.toDataURL('image/jpeg', .96);
  }
  function portraitImage(photo, lazy) {
    var img = el('img');
    img.alt = photo.names.join(', ') || t('photos.guests');
    img.width = 1600; img.height = 1200; img.decoding = 'async';
    if (lazy) img.loading = 'lazy';
    if (photo.names.length) img.addEventListener('load', function () {
      labelPortrait(img, photo);
    }, { once: true });
    img.src = '/api/public/photos/' + photo.id + '.jpg';
    return img;
  }
  function dateLabel(photo) {
    var when = new Date(photo.taken_at * 1000);
    return when.toLocaleDateString(lang === 'ru' ? 'ru-RU' : 'en-GB',
      { year: 'numeric', month: 'long', day: 'numeric' }) + '  ·  ' + fmtTime(when);
  }
  function renderAlbum() {
    if ($('photos').hidden) return;
    clear(album);
    photos.slice(0, visibleCount).forEach(function (photo, i) {
      var li = el('li', 'portrait'), b = el('button', 'portrait__open');
      b.type = 'button';
      b.appendChild(portraitImage(photo, true));
      var time = el('time', 'portrait__date', dateLabel(photo));
      time.dateTime = new Date(photo.taken_at * 1000).toISOString();
      b.appendChild(time);
      b.setAttribute('aria-label', t('photos.open', { names: photo.names.join(', ') || t('photos.guests') }) + ', ' + time.textContent);
      b.addEventListener('click', function () { openLb(i, b, true); });
      li.appendChild(b); album.appendChild(li);
    });
    $('photosNotice').textContent = photos.length ? '' : t('photos.empty');
    older.hidden = visibleCount >= photos.length && !before;
  }
  function loadPhotos(append) {
    if (loadingPhotos) return;
    loadingPhotos = true;
    older.disabled = true;
    getJSON('/api/public/photos' + (append ? '?before=' + before : ''), 5000).then(function (data) {
      if (!data || data.schema !== 1 || !Array.isArray(data.photos)) throw new Error('Invalid album');
      var page = data.photos.filter(function (p) {
        return p && portraitId.test(p.id) && Number.isFinite(new Date(p.taken_at * 1000).getTime());
      }).map(function (p) {
        var names = data.names_public === true && Array.isArray(p.names) ? p.names : [];
        return { id: p.id, taken_at: p.taken_at, heads: Array.isArray(p.heads) ? p.heads : [],
          names: names.map(function (n) { return str(n, 80); }).filter(Boolean) };
      });
      if (!append && !$('photos').hidden && JSON.stringify(photos) === JSON.stringify(page) && before === data.next) return;
      if (append && !data.names_public) photos.forEach(function (p) { p.names = []; });
      photos = append ? photos.concat(page) : page;
      before = portraitId.test(data.next) ? data.next : null;
      var reveal = $('photos').hidden && location.hash === '#photos';
      $('photos').hidden = $('photosLink').hidden = false;
      if (append) showOlder(); else renderAlbum();
      if (reveal) $('photos').scrollIntoView();
    }).catch(function (error) {
      if (error.message === 'HTTP 404') {
        photos = []; before = null; clear(album);
        $('photos').hidden = $('photosLink').hidden = true;
      } else if (append) $('photosNotice').textContent = t('photos.error');
    }).then(function () { loadingPhotos = false; older.disabled = false; });
  }
  function showOlder() {
    var first = visibleCount;
    visibleCount += 3;
    renderAlbum();
    if (album.children[first]) album.children[first].firstChild.focus();
  }
  older.addEventListener('click', function () {
    if (visibleCount < photos.length) showOlder();
    else if (before) loadPhotos(true);
  });
  // Leave older pages and keyboard focus still while someone browses the album.
  setInterval(function () {
    if (!doc.hidden && !lb.open && visibleCount === 3 && !$('photos').contains(doc.activeElement)) loadPhotos(false);
  }, 20000);

  var lb = $('lightbox'), lbIdx = 0, lbOpener = null, lbAlbum = false;
  function showLb(i) {
    var list = lbAlbum ? photos.slice(0, visibleCount) : shots;
    if (!list.length) return;
    lbIdx = (i + list.length) % list.length;
    var s = list[lbIdx], box = $('lbImg');
    clear(box);
    lb.classList.toggle('lightbox--portrait', lbAlbum);
    $('lbPrev').hidden = $('lbNext').hidden = list.length < 2;
    var pic = lbAlbum ? portraitImage(s, false) : picture(s.art, s.alt || s.cap, false);
    if (pic) box.appendChild(pic);
    $('lbCap').textContent = (lbAlbum ? dateLabel(s) : s.cap) + '  ·  ' + (lbIdx + 1) + ' / ' + list.length;
  }
  function openLb(i, opener, isAlbum) {
    if (!lb || typeof lb.showModal !== 'function') return;
    lbAlbum = !!isAlbum;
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
  function fmtUptime(sec) {
    sec = num(sec);
    if (sec == null || sec < 0) return '—';
    var d = Math.floor(sec / 86400), h = Math.floor(sec % 86400 / 3600), m = Math.floor(sec % 3600 / 60);
    if (d) return t('up.dh', { d: d, h: h });
    if (h) return t('up.hm', { h: h, m: m });
    return t('up.m', { m: Math.max(1, m) });
  }
  function fmtVersion(v) {
    if (!v || typeof v !== 'object') return '—';
    var mod = str(v.mod, 32), world = str(v.world, 16);
    return mod ? (world ? mod + ' · ' + world : mod) : (world || '—');
  }
  var ROLE_KEYS = { host: 'role.host', dj: 'role.dj', operator: 'role.operator', guest: 'role.guest' };
  var WHERE_KEYS = { hall: 'where.hall', room: 'where.room', outside: 'where.outside', train: 'where.train' };
  var SRC = { youtube: 'YouTube', vk: 'VK Video', plex: 'Plex' };

  function renderStatus(s, at) {
    var srv = s.server || {}, online = srv.online === true;
    var players = s.players || {}, count = online ? (num(players.count) || 0) : 0, cap = num(srv.capacity);
    var name = serverName(s);
    var ev = online && s.evening && typeof s.evening === 'object' ? s.evening : null;
    var evening = !!(ev && ev.running === true);

    setBadge(online ? 'online' : 'offline', online ? t('status.online') : t('status.offline'));
    $('liveBox').setAttribute('data-state', online ? 'online' : 'offline');
    $('liveBox').setAttribute('data-evening', evening ? '1' : '0');
    $('sName').textContent = name;
    $('sCount').textContent = String(count);
    $('sCap').textContent = cap ? ' / ' + cap : '';
    $('sCountK').textContent = t('live.players');
    $('sMeter').style.setProperty('--fill', cap ? Math.min(1, count / cap).toFixed(3) : '0');
    $('sRoom').textContent = online ? (str(srv.room, 80) || '—') : '—';
    $('sUptime').textContent = online ? fmtUptime(srv.uptime_s) : '—';
    $('sVersion').textContent = fmtVersion(srv.version);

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
    renderEvening(evening ? ev : null, online && ev ? ev.screen : null);
    renderPlayers(online, players, count, evening);
    $('liveFoot').textContent = t('live.updated', { time: fmtTime(new Date(at)) });
  }

  function renderEvening(ev, screen) {
    var box = $('evening'), teamsBox = $('evTeamsBox'), ol = $('teams');
    clear(ol);
    var teams = ev && Array.isArray(ev.teams) ? ev.teams.filter(function (x) { return x && typeof x === 'object'; }) : [];
    teams = teams.map(function (x) { return { name: str(x.name, 40) || '—', color: safeColor(x.color) || '#a3b0d0', score: num(x.score) || 0 }; })
      .sort(function (a, b) { return b.score - a.score; });
    var max = teams.reduce(function (m, x) { return Math.max(m, x.score); }, 0) || 1;
    teams.forEach(function (x, i) {
      var li = el('li', 'team' + (i === 0 && x.score > 0 ? ' team--lead' : ''));
      li.style.setProperty('--team', x.color);
      li.style.setProperty('--share', (x.score / max).toFixed(3));
      li.appendChild(el('span', 'team__place', String(i + 1)));
      li.appendChild(el('span', 'team__name', x.name));
      li.appendChild(el('span', 'team__score', String(x.score)));
      li.appendChild(el('span', 'team__bar'));
      ol.appendChild(li);
    });
    var since = ev && ev.started_at ? new Date(ev.started_at) : null;
    $('evSince').textContent = since && !isNaN(since) ? t('live.evSince', { time: fmtTime(since) }) : t('live.evOn');
    if (!teams.length && ev) ol.appendChild(el('li', 'team team--none', t('live.noTeams')));
    teamsBox.hidden = !ev;

    var sc = screen && typeof screen === 'object' && str(screen.title) ? screen : null;
    $('screenNow').hidden = !sc;
    if (sc) {
      $('screenTitle').textContent = str(sc.title, 120);
      var src = SRC[sc.source] || '';
      $('screenSrc').textContent = src;
      $('screenSrc').hidden = !src;
    }
    box.hidden = !ev && !sc;
    $('liveGrid').setAttribute('data-side', box.hidden ? '0' : '1');
  }

  function renderPlayers(online, p, count, evening) {
    var box = $('players');
    clear(box);
    box.className = 'roster' + (online && count && Array.isArray(p.list) && p.names_public !== false ? '' : ' roster--empty');
    if (!online) { box.appendChild(el('p', 'roster__empty muted', t('live.offlineWho'))); return; }
    if (count === 0) { box.appendChild(el('p', 'roster__empty muted', t('live.nobody'))); return; }
    var list = Array.isArray(p.list) ? p.list : null;
    if (p.names_public === false || !list) {
      box.appendChild(el('p', 'roster__empty muted', t('live.hidden', { n: count })));
      return;
    }
    var rows = list.filter(function (x) { return x && typeof x === 'object'; }).map(function (x) {
      var team = x.team && typeof x.team === 'object' ? { name: str(x.team.name, 40), color: safeColor(x.team.color) } : null;
      return { name: str(x.name, 32) || '?', role: ROLE_KEYS[x.role] ? x.role : 'guest', team: team,
        where: WHERE_KEYS[x.where] ? x.where : null, score: num(x.score) || 0 };
    });
    var rank = { host: 0, dj: 1, operator: 2, guest: 3 };
    rows.sort(function (a, b) {
      return (rank[a.role] - rank[b.role]) || (b.score - a.score) || a.name.localeCompare(b.name);
    });
    var showScore = evening || rows.some(function (r) { return r.score > 0; });
    var showTeam = rows.some(function (r) { return r.team; });

    var head = el('div', 'roster__head');
    head.appendChild(el('h3', 'roster__title', t('live.who')));
    head.appendChild(el('span', 'roster__n', String(rows.length)));
    box.appendChild(head);

    var wrap = el('div', 'roster__scroll');
    var table = el('table', 'roster__t' + (showScore ? '' : ' no-score') + (showTeam ? '' : ' no-team'));
    var thead = el('thead'), hr = el('tr');
    [['name', 'live.colName'], ['team', 'live.colTeam'], ['where', 'live.colWhere'], ['score', 'live.colScore']].forEach(function (c) {
      var th = el('th', 'c-' + c[0], t(c[1])); th.scope = 'col'; hr.appendChild(th);
    });
    thead.appendChild(hr); table.appendChild(thead);
    var tb = el('tbody');
    rows.forEach(function (r) {
      var tr = el('tr', 'p p--' + r.role);
      var tdn = el('td', 'c-name');
      tdn.appendChild(el('span', 'p__name', r.name));
      if (r.role !== 'guest') tdn.appendChild(el('span', 'badge badge--' + r.role, t(ROLE_KEYS[r.role])));
      tr.appendChild(tdn);
      var tdt = el('td', 'c-team');
      if (r.team && r.team.name) {
        var sw = el('span', 'swatch'); sw.style.setProperty('--team', r.team.color || '#a3b0d0');
        tdt.appendChild(sw); tdt.appendChild(el('span', 'p__team', r.team.name));
      } else tdt.appendChild(el('span', 'p__none', '—'));
      tr.appendChild(tdt);
      var tdw = el('td', 'c-where');
      if (r.where) { tdw.appendChild(el('span', 'where where--' + r.where, t(WHERE_KEYS[r.where]))); }
      tr.appendChild(tdw);
      tr.appendChild(el('td', 'c-score', String(r.score)));
      tb.appendChild(tr);
    });
    table.appendChild(tb);
    wrap.appendChild(table);
    box.appendChild(wrap);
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
      var pb = $('players'); clear(pb); pb.className = 'roster roster--empty'; pb.appendChild(el('p', 'roster__empty muted', t('live.waiting')));
      $('teaser').hidden = true;
      $('sCount').textContent = '?'; $('sCap').textContent = '';
      $('sCountK').textContent = t('live.playersUnknown');
      ['sRoom', 'sUptime', 'sVersion'].forEach(function (k) { $(k).textContent = '—'; });
      $('liveBox').setAttribute('data-state', 'unknown');
      $('sMeter').style.setProperty('--fill', '0');
      $('heroServer').hidden = true;
      $('evening').hidden = true;
      $('liveGrid').setAttribute('data-side', '0');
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
    return loadLang(lang);
  }).then(function () { loadPhotos(false); });
  // Show the baked-in English placeholders right away if strings are slow; loadLang re-renders.
  renderFeatures(); renderSkins(); renderGallery(); renderJoin(null);
  poll();
  startSnow();
  startParallax();
})();
