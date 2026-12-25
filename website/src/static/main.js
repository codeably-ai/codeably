(function () {
  var reduce = false;
  try { reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches; } catch (e) { /* older browsers */ }

  // ---------- the menu on narrow screens: a disclosure button that shows the nav list ----------
  // It runs before the reduced-motion return below: it is navigation, not motion.
  var nav = document.querySelector('.nav');
  var toggle = nav && nav.querySelector('.nav-toggle');
  if (toggle) {
    var setOpen = function (open) {
      nav.classList.toggle('open', open);
      toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
    };
    toggle.hidden = false;
    toggle.addEventListener('click', function () { setOpen(!nav.classList.contains('open')); });
    nav.addEventListener('click', function (e) { if (e.target.closest('#nav-menu a')) setOpen(false); });
    document.addEventListener('click', function (e) { if (nav.classList.contains('open') && !nav.contains(e.target)) setOpen(false); });
    document.addEventListener('keydown', function (e) {
      if (e.key !== 'Escape' || !nav.classList.contains('open')) return;
      setOpen(false);
      toggle.focus();
    });
    var narrow = window.matchMedia('(max-width: 980px)');
    var onWidth = function () { if (!narrow.matches) setOpen(false); };
    if (narrow.addEventListener) narrow.addEventListener('change', onWidth); else if (narrow.addListener) narrow.addListener(onWidth);
  }

  // GitHub stars
  var stars = document.getElementById('gh-stars');
  if (stars) {
    fetch('https://api.github.com/repos/codeably-ai/codeably')
      .then(function (r) { return r.json(); })
      .then(function (data) {
        if (data.stargazers_count == null) return;
        var n = data.stargazers_count;
        stars.textContent = n >= 1000 ? (n / 1000).toFixed(1).replace(/\.0$/, '') + 'k' : n;
      })
      .catch(function () { /* the dash stays */ });
  }

  var life = document.getElementById('life');
  if (reduce) {
    if (life && life.pauseAnimations) { life.pauseAnimations(); document.getElementById('packets').style.display = 'none'; }
    return;
  }

  // ---------- reveals: only what starts below the first screen, so the page is whole at rest ----------
  if (!('IntersectionObserver' in window)) return;
  var fold = window.innerHeight;
  var io = new IntersectionObserver(function (es) {
    es.forEach(function (e) {
      if (!e.isIntersecting) return;
      e.target.classList.add('in');
      var sec = e.target.closest('.ch, .prose'); if (sec) sec.classList.add('in');
      io.unobserve(e.target);
    });
  }, { threshold: 0.15 });
  document.querySelectorAll('.ch-head, .app, .notes, .stage, .steps, .plat, .prose-grid, .figures, .end h2').forEach(function (t) {
    if (t.getBoundingClientRect().top > fold) { t.classList.add('arm'); io.observe(t); }
  });
  document.querySelectorAll('.app-body').forEach(function (b) {
    if (b.getBoundingClientRect().top <= fold) return;
    b.classList.add('arm-seq');
    Array.prototype.forEach.call(b.children, function (c, i) { c.style.transitionDelay = (0.25 + i * 0.35) + 's'; });
    var o = new IntersectionObserver(function (es) { if (es[0].isIntersecting) { b.classList.add('in'); o.disconnect(); } }, { threshold: 0.25 });
    o.observe(b);
  });
})();
