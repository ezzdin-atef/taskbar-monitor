// The live demo in the hero, and the light/dark switch. Sample data only: a web page cannot read your CPU.
(function () {
  var root = document.documentElement, $ = function (s) { return document.querySelectorAll(s); };
  var prefersDark = matchMedia('(prefers-color-scheme: dark)');

  // ---- Theme: also swaps the screenshots ----
  function isDark() { return root.dataset.theme ? root.dataset.theme === 'dark' : prefersDark.matches; }
  function showTheme() {
    var name = isDark() ? 'dark' : 'light';
    document.getElementById('theme').textContent = isDark() ? 'Light mode' : 'Dark mode';
    $('[data-shot]').forEach(function (p) {
      p.firstElementChild.src = 'img/' + p.dataset.shot + '-' + name + '.webp';
    });
  }
  document.getElementById('theme').onclick = function () {
    root.dataset.theme = isDark() ? 'light' : 'dark';
    try { localStorage.setItem('theme', root.dataset.theme); } catch (e) {}
    showTheme();
  };
  prefersDark.addEventListener('change', showTheme);
  showTheme();

  // ---- Demo ----
  var widget = document.getElementById('widget'), flyout = document.getElementById('flyout');
  var busy = document.getElementById('busy'), cores = document.getElementById('cores');
  var cpu = [], ram = [], cpuNow = 22, ramNow = 58, tick = 0;
  for (var i = 0; i < 8; i++) cores.insertAdjacentHTML('beforeend', '<div>' + i + '<em></em><u><i></i></u></div>');

  function clamp(v) { return Math.max(3, Math.min(99, v)); }
  function sample() {
    tick++;
    var wave = 22 + 9 * Math.sin(tick / 9) + (tick % 47 < 5 ? 24 : 0);
    cpuNow += ((busy.checked ? 96 : wave) - cpuNow) * .45 + (Math.random() - .5) * (busy.checked ? 3 : 8);
    ramNow += ((busy.checked ? 93 : 58) - ramNow) * .25 + (Math.random() - .5) * .8;
    cpu.push(cpuNow = clamp(cpuNow)); ram.push(ramNow = clamp(ramNow));
    if (cpu.length > 60) { cpu.shift(); ram.shift(); }
  }
  function drawMetric(name, history) {
    var value = Math.round(history[history.length - 1]), high = value >= 90;
    var line = history.map(function (v, x) { return (x ? 'L' : 'M') + x + ' ' + (100 - v).toFixed(1); }).join('');
    $('.graph.' + name).forEach(function (g) {
      g.classList.toggle('high', high);
      g.querySelector('.line').setAttribute('d', line);
      g.querySelector('.area').setAttribute('d', line + 'V100H0Z');
    });
    $('[data-' + name + ']').forEach(function (b) { b.textContent = value + '%'; b.classList.toggle('high', high); });
    $('.bar.' + name).forEach(function (b) { b.classList.toggle('high', high); b.firstElementChild.style.height = value + '%'; });
  }
  function draw() {
    drawMetric('cpu', cpu);
    drawMetric('ram', ram);
    document.getElementById('gb').textContent = (15.7 * ramNow / 100).toFixed(1);
    $('#cores div').forEach(function (c, n) {
      var v = Math.round(clamp(cpuNow + (busy.checked ? 2 : 14) * Math.sin(n * 2.4 + tick / 6)));
      c.querySelector('em').textContent = v + '%';
      c.querySelector('i').style.cssText = 'width:' + v + '%;' + (v >= 90 ? 'background:var(--high)' : '');
    });
  }
  function showTime() {
    document.getElementById('clock').textContent = new Date().toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
  }
  function step() { sample(); draw(); showTime(); }

  widget.onclick = function () {
    widget.setAttribute('aria-expanded', flyout.classList.toggle('closed') ? 'false' : 'true');
  };
  document.getElementById('layouts').onchange = function (e) { widget.dataset.layout = e.target.value; };
  busy.onchange = step;

  for (i = 0; i < 60; i++) sample();
  draw();
  showTime();

  // Like the app, the demo does nothing while nobody can see it.
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  var timer = 0, inView = true;
  function run() {
    clearInterval(timer);
    if (inView && !document.hidden) timer = setInterval(step, 1000);
  }
  new IntersectionObserver(function (e) { inView = e[0].isIntersecting; run(); }).observe(document.querySelector('.desktop'));
  document.addEventListener('visibilitychange', run);
})();
