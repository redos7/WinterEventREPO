/* Runs before first paint: picks the language (?lang= → saved choice → browser), hides the text until the strings
   arrive (so nothing jumps), and gives up hiding after 1.5 s so a slow or failed fetch still shows the English
   text baked into the HTML. */
(function () {
  var d = document.documentElement, lang = 'en';
  try {
    var q = /[?&]lang=(ru|en)\b/.exec(location.search);
    var saved = null;
    try { saved = localStorage.getItem('sc.lang'); } catch (e) {}
    if (q) lang = q[1];
    else if (saved === 'ru' || saved === 'en') lang = saved;
    else {
      var langs = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language || 'en'];
      for (var i = 0; i < langs.length; i++) {
        var l = String(langs[i]).toLowerCase();
        if (/^(ru|uk|be|kk)\b/.test(l)) { lang = 'ru'; break; }
        if (/^en\b/.test(l)) { lang = 'en'; break; }
      }
    }
  } catch (e) {}
  d.lang = lang;
  d.className += ' js i18n-pending';
  window.__scLang = lang;
  setTimeout(function () { d.classList.remove('i18n-pending'); }, 1500);
  try {
    if (window.matchMedia && matchMedia('(prefers-reduced-motion: reduce)').matches) d.className += ' reduce-motion';
  } catch (e) {}
})();
