// 화면, 조작, 소리, 연출. 규칙은 sim.js에 있다.
(() => {
const { Game, Bot } = window.Sim, PPU = 48, MOLD = 14; // 1칸당 균사 도트 수, 곰팡이 도트 수
const $ = id => document.getElementById(id), view = $('view'), ctx = view.getContext('2d');
const lerp = (a, b, t) => a + (b - a) * t, clamp = (v, a, b) => Math.max(a, Math.min(b, v)), rnd = (a, b) => a + (b - a) * Math.random();
const CREAM = [242, 237, 217], STEM = ['#f6f0de', '#dcd8c4', '#aebfb6'];

const App = window.App = { juice: true, mute: false, botPlays: false, speed: 1, listeners: [] };
const baseView = () => Math.min(maxView(), Math.max(7, 13 * view.clientHeight / view.clientWidth)); // 시작할 때 보이는 범위. 13은 가로로 보이는 칸 수
const maxView = () => (F.w + 3) * view.clientHeight / view.clientWidth; // 가장 멀리 봐도 냉장고 가로가 화면에 딱 맞는다
let announce = 0, knots = 0;
let game, bot, cam, clock = 0, freeze = 0, combo = 0, comboAt = -9, phaseTime = 0, lastPhase = '', drawn = 0;
let particles = [], floats = [], molds = new Map(), leaving = [], shownSurvivors = 0;

// ---------- 소리: Unity 프로젝트의 효과음을 그대로 읽는다 ----------
const DIR = '../../Assets/JCY/4 Sound/Mycelium/', last = {}, pools = {};
const SOUNDS = { shot: ['Shoot', 3, .6, .05], touch: ['Infect', 3, .5, .12], full: ['RotDone', 2, .8, .05], sporeLaunch: ['SporeRelease', 3, .4, .08], sporePop: ['SporePop', 4, .8, .06], bloom: ['FoodBurst', 2, .9, .1] };
function sound(type, rate = 1) {
  const s = SOUNDS[type];
  if (!s || App.mute || clock - (last[type] ?? -9) < s[3]) return;
  last[type] = clock;
  const file = `${DIR}${s[0]}_${1 + Math.floor(Math.random() * s[1])}.wav`, pool = pools[file] ||= [];
  let a = pool.find(p => p.paused || p.ended);
  if (!a) { if (pool.length > 5) return; pool.push(a = new Audio(file)); a.preservesPitch = false; }
  a.volume = s[2] * .7; a.playbackRate = clamp(rate * rnd(.95, 1.05), .5, 3); a.currentTime = 0; a.play().catch(() => {});
}
const loops = { grow: { a: new Audio(DIR + 'Grow_Loop.wav'), v: .45, l: 0 }, rot: { a: new Audio(DIR + 'Rot_Loop.wav'), v: .35, l: 0 } };
for (const k in loops) loops[k].a.loop = true;
function loop(name, target, dt) {
  const s = loops[name]; s.l += clamp((App.mute ? 0 : target) - s.l, -dt / .25, dt / .08); s.a.volume = clamp(s.l * s.v * .7, 0, 1);
  if (s.l > 0 && s.a.paused) s.a.play().catch(() => {}); else if (s.l <= 0 && !s.a.paused) s.a.pause();
}

// ---------- 균사 그림: 한 장에 덧그린다 ----------
const thread = document.createElement('canvas'), outline = document.createElement('canvas');
const F = window.FRIDGE, X0 = F.x - F.w / 2, Y1 = F.y + F.h / 2;
thread.width = outline.width = Math.round(F.w * PPU); thread.height = outline.height = Math.round(F.h * PPU);
const tc = thread.getContext('2d'), oc = outline.getContext('2d');
function clearThreads() { tc.clearRect(0, 0, thread.width, thread.height); oc.clearRect(0, 0, outline.width, outline.height); drawn = knots = 0; tc.globalCompositeOperation = 'source-over'; const [x, y] = F.start; dot(x, y, 13); }
function dot(x, y, d) { const px = Math.floor((x - X0) * PPU), py = Math.floor((Y1 - y) * PPU); tc.globalCompositeOperation = 'source-over'; tc.fillStyle = STEM[0]; oc.fillStyle = '#141c20'; tc.beginPath(); tc.arc(px, py, d / 2, 0, 7); tc.fill(); oc.beginPath(); oc.arc(px, py, d / 2 + 1, 0, 7); oc.fill(); }
function drawThreads() {
  const nodes = game.world.nodes; for (; knots < nodes.length; knots++) if (knots && nodes[knots].big) dot(nodes[knots].x, nodes[knots].y, 7);
  const list = game.world.segments;
  for (; drawn < list.length; drawn++) {
    const [ax, ay, bx, by, depth, thick] = list[drawn];
    let x = Math.floor((ax - X0) * PPU), y = Math.floor((Y1 - ay) * PPU); const ex = Math.floor((bx - X0) * PPU), ey = Math.floor((Y1 - by) * PPU);
    const dx = Math.abs(ex - x), dy = -Math.abs(ey - y), sx = x < ex ? 1 : -1, sy = y < ey ? 1 : -1; let e = dx + dy;
    tc.globalCompositeOperation = depth ? 'destination-over' : 'source-over'; // 잔가지가 줄기 색을 지우지 않게
    tc.fillStyle = STEM[Math.min(depth, 2)]; oc.fillStyle = '#141c20';
    for (;;) { tc.fillRect(x, y, thick, thick); oc.fillRect(x - 1, y - 1, thick + 2, thick + 2); if (x === ex && y === ey) break; const d = e * 2; if (d >= dy) { e += dy; x += sx; } if (d <= dx) { e += dx; y += sy; } }
  }
}

// ---------- 곰팡이 무늬: 감염된 곳만 도트로 덮는다 ----------
function hash(x, y) { let h = Math.sin(x * 127.1 + y * 311.7) * 43758.5453; return h - Math.floor(h); }
function noise(x, y) { const i = Math.floor(x), j = Math.floor(y); let u = x - i, v = y - j; u *= u * (3 - 2 * u); v *= v * (3 - 2 * v); return lerp(lerp(hash(i, j), hash(i + 1, j), u), lerp(hash(i, j + 1), hash(i + 1, j + 1), u), v); }
function moldOf(f) {
  let m = molds.get(f);
  if (!m) {
    const w = Math.ceil(f.hw * 2 * MOLD), h = Math.ceil(f.hh * 2 * MOLD), c = document.createElement('canvas'); c.width = w; c.height = h;
    const g = c.getContext('2d'), image = g.createImageData(w, h), dots = [];
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
      const x = (i + .5) / MOLD - f.hw, y = f.hh - (j + .5) / MOLD;
      if (!f.contains(f.x + x, f.y + y)) continue;
      const n = noise(x * 7 + f.x, y * 7 + f.y) * .5 + noise(x * 17, y * 17 + f.x) * .3 + hash(i, j) * .2, tone = Math.floor(clamp(n * 1.25 - .12, 0, .999) * 4) / 3;
      dots.push({ at: (j * w + i) * 4, x, y, wobble: .85 + .3 * noise(x * 5 + 40 + f.x, y * 5 + 40), c: [lerp(46, 168, tone), lerp(71, 204, tone), lerp(56, 148, tone)], edge: hash(i + 7, j + 7) > .35 });
    }
    molds.set(f, m = { c, g, image, dots, version: -1, next: 0 });
  }
  if (m.version !== f.version && (clock >= m.next || f.full)) {
    m.version = f.version; m.next = clock + .05;
    const data = m.image.data;
    for (const d of m.dots) {
      if (d.done) continue;
      let near = 9; for (const s of f.spots) near = Math.min(near, Math.hypot(d.x - s.x, d.y - s.y) - s.r * d.wobble);
      if (!f.full && near > 0) continue;
      const c = !f.full && near > -2 / MOLD && d.edge ? CREAM : d.c; data[d.at] = c[0]; data[d.at + 1] = c[1]; data[d.at + 2] = c[2]; data[d.at + 3] = 255;
      d.done = f.full || near < -.2;
    }
    m.g.putImageData(m.image, 0, 0);
  }
  return m.c;
}

// ---------- 연출 ----------
function puff(x, y, n, speed, size, color) { if (particles.length > 900) return; for (let i = 0; i < n; i++) { const a = Math.random() * 7, v = Math.sqrt(Math.random()) * speed; particles.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, s: rnd(.06, .13) * size, life: rnd(.3, .6), age: 0, color }); } }
function float(x, y, text, color, size = 1) { if (floats.length < 60) floats.push({ x, y, text, color, size, age: 0 }); }
function onEvent(type, x, y, food) {
  if (type === 'full') {
    combo = clock - comboAt < 1.2 ? combo + 1 : 0; comboAt = clock; // 잇달아 썩을수록 소리가 올라간다
    sound(type, App.juice ? 1 + Math.min(combo, 14) * .07 : 1); puff(x, y, 14, 2.4, 1.3, '#a8cc94');
    const water = Math.round(food.gave.moisture), nutrition = Math.round(food.gave.nutrition);
    if (App.juice) { if (game.phase === 'play') { float(x - .3, y + .5, '+' + water, '#8fd4f0', 1 + water * .06); const bar = $('moisture'); bar.classList.remove('pop'); void bar.offsetWidth; bar.classList.add('pop'); } float(x + .5, y + .1, '+' + nutrition, '#e8c65a', .9); if (combo > 1) float(x, y + 1.1, combo + 1 + '연쇄', '#f2f0e8', 1 + Math.min(combo, 12) * .05); }
   
    return;
  }
  if (type === 'dig') { // food = 조각
    if (!App.mute && clock - (last.dig ?? -9) > .06) { last.dig = clock; last.touch = -9; sound('touch', .6); }
    puff(x, y, arguments[4] >= 1 ? 4 : 1, 1.8, .9, '#dfe7e9'); if (App.juice && arguments[4] >= .9 && Math.random() < .5) float(x, y + .3, '-' + (arguments[4] < 10 ? arguments[4].toFixed(1).replace('.0', '') : Math.round(arguments[4])), '#dfe7e9', .75); return;
  }
  if (type === 'break') {
    last.bloom = -9; sound('bloom', .6); last.full = -9; sound('full', .6); puff(x, y, 90, 7, 2.4, '#dfe7e9'); puff(x, y, 40, 5, 2, '#a8cc94'); if (App.juice) freeze = .09;
    if (arguments[4]) { announce = 2.2; notice(BALANCE.zones[food.zone].name + ' 뚫림!'); }
    return;
  }
  sound(type);
  if (type === 'shot') { puff(x, y, 5, 1.4, .8, '#f2edd9'); }
  else if (type === 'burst') { puff(x, y, 14, 2, 1, '#f2edd9'); }
  else if (type === 'touch') puff(x, y, 3, 1, .8, '#a8cc94');
  else if (type === 'sprout') puff(x, y, 10, 1, .9, '#b8eb8c');
  else if (type === 'sproutGrew') puff(x, y, 1, 1, .8, '#b8eb8c');
  else if (type === 'bounce') puff(x, y, 2, 1, .7, '#f2edd9');
  else if (type === 'sporePop') { puff(x, y, 30, 2.4, 1.8, '#a8cc94'); puff(x, y, 10, 1.6, 1.4, '#f2edd9'); }
  else if (type === 'bloom') { puff(x, y, 60, 6, 1.8, '#a8cc94'); puff(x, y, 24, 4, 1.4, '#f2edd9'); if (App.juice) freeze = .035; }
}

// ---------- 시작과 저장 ----------
App.start = (save = null) => {
  game = App.game = new Game(window.BALANCE, F, { save, emit: onEvent }); bot = new Bot(game); shownSurvivors = game.survivors; resetView();
};
App.setGame = save => App.start(save);
function resetView() { molds.clear(); clearThreads(); particles = []; floats = []; leaving = []; cam = { x: F.start[0], y: 0, h: baseView() }; cam.y = -cam.h / 2 + 1; veil = []; announce = 0; lastPhase = ''; }
App.onChange = f => App.listeners.push(f);
const changed = () => App.listeners.forEach(f => f());

// ---------- 조작 ----------
let mouse = null, aim = null, pan = null; const keys = new Set();
const scale = () => view.clientHeight / cam.h;
const toWorld = (px, py) => [cam.x + (px - view.clientWidth / 2) / scale(), cam.y - (py - view.clientHeight / 2) / scale()];
view.addEventListener('pointerdown', e => {
  view.setPointerCapture(e.pointerId); mouse = toWorld(e.offsetX, e.offsetY);
  const grab = e.button === 0 && game.phase === 'play' && game.world.grab(...mouse, Math.max(BALANCE.mold.grabRadius, 12 / scale()));
  if (grab) aim = { from: grab, press: mouse }; else { pan = [e.offsetX, e.offsetY, cam.x, cam.y]; }
  if (game.phase === 'menu') phaseTime = 9;
});
view.addEventListener('pointermove', e => { if (pan) { cam.x = pan[2] - (e.offsetX - pan[0]) / scale(); cam.y = pan[3] + (e.offsetY - pan[1]) / scale(); clampCam(); } mouse = toWorld(e.offsetX, e.offsetY); });
const release = () => { if (aim && mouse) { const s = shotOf(); if (s.length >= BALANCE.mold.minLength && game.phase === 'play') game.world.shoot(...aim.from, s.angle, s.length); } aim = pan = null; };
view.addEventListener('pointerup', release); view.addEventListener('pointercancel', () => aim = pan = null); view.addEventListener('contextmenu', e => e.preventDefault());
view.addEventListener('wheel', e => { e.preventDefault(); const a = toWorld(e.offsetX, e.offsetY); cam.h = clamp(cam.h * Math.exp(e.deltaY * .0012), 6, maxView()); const b = toWorld(e.offsetX, e.offsetY); cam.x += a[0] - b[0]; cam.y += a[1] - b[1]; clampCam(); }, { passive: false });
addEventListener('keydown', e => { if (!/INPUT|TEXTAREA/.test(e.target.tagName)) keys.add(e.code); }); addEventListener('keyup', e => keys.delete(e.code)); addEventListener('blur', () => keys.clear());
function clampCam() { // 냉장고 밖은 조금만 보인다
  cam.h = Math.min(cam.h, maxView());
  const fit = (v, size, a, b) => b - a + 3 <= size ? (a + b) / 2 : clamp(v, a - 1.5 + size / 2, b + 1.5 - size / 2);
  cam.x = fit(cam.x, cam.h * view.clientWidth / view.clientHeight, X0, X0 + F.w); cam.y = fit(cam.y, cam.h, Y1 - F.h, Y1);
}
function shotOf() { const dx = mouse[0] - aim.press[0], dy = mouse[1] - aim.press[1]; return { angle: Math.atan2(dy, dx), length: Math.min(Math.hypot(dx, dy) * BALANCE.mold.pullScale, game.stats.get('ShootLength', BALANCE.mold.shootLength)) }; }

// ---------- 판 진행 ----------
function notice(text) { $('notice').textContent = text; $('notice').classList.toggle('on', !!text); }
const TAKE = .08, RUSH = 12; // 재료를 하나씩 집어 가는 간격(초), 수분이 떨어진 뒤의 배속
function flow(dt) {
  if (game.phase !== lastPhase) {
    lastPhase = game.phase; phaseTime = 0; aim = null; $('shop').hidden = game.phase !== 'shop' && game.phase !== 'end'; changed();
    if (game.phase === 'menu') notice(`DAY ${game.day}`);
    else if (game.phase === 'play') notice('');
    else if (game.phase === 'chain') notice('');
    else if (game.phase === 'serve') { notice(''); for (const f of [...game.result.taken].sort((a, b) => b.y - a.y)) { f.gone = true; leaving.push({ f, age: -leaving.length * TAKE }); } }
    else renderShop();
  }
  phaseTime += dt;
  if (announce > 0 && (announce -= dt) <= 0 && game.phase === 'play') notice('');
  if (game.phase === 'menu' && phaseTime > 1.1) game.play();
  else if (game.phase === 'serve') {
    const r = game.result, takeTime = .5 + game.result.taken.length * TAKE;
    if (phaseTime > takeTime) { shownSurvivors = lerp(shownSurvivors, r.survivors, 1 - Math.exp(-dt * 6)); notice(r.lost ? `승객 ${r.lost}명이 쓰러졌다` + (r.perfect ? '\n메뉴 전부 오염!' : '') : '아무도 쓰러지지 않았다'); }
    if (phaseTime > takeTime + 1) { shownSurvivors = r.survivors; notice(''); game.openShop(); if (App.botPlays && game.phase === 'shop') { bot.shop(); nextDay(); } }
  }
}
function nextDay() { game.nextDay(); resetView(); }
$('finish').onclick = () => { if (game.phase === 'play') game.startChain(); };
function renderShop() {
  const box = $('shop'); box.replaceChildren();
  const make = (tag, cls, text, parent) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined) n.textContent = text; parent.append(n); return n; };
  const head = make('header', '', undefined, box);
  if (game.phase === 'end') { make('b', '', `승객이 모두 쓰러졌다 · ${game.day}일 만에 성공`, head); make('button', 'next', '처음부터 다시', head).onclick = () => App.start(); return; }
  make('b', '', `영양 ${Math.floor(game.nutrition + 1e-6)}`, head); make('span', '', `오늘 음식 ${game.result.infected}개 감염 (연쇄 ${game.result.chain}개)`, head); make('button', 'next', `DAY ${game.day + 1} 시작`, head).onclick = nextDay;
  drawTree(box); const info = make('p', 'info', '노드에 마우스를 올리면 설명이 나오고, 누르면 강화된다.', box); box.info = info;
}
// 업그레이드 노드: 가운데 균사체에서 테마마다 한 방향으로 뻗는다. 자리는 need를 따라 저절로 정해진다.
const THEME = { stem: '#7fb4d9', derive: '#8ec77a', taint: '#c58ad6' }, RING = [0, 135, 245, 355, 465];
function treeLayout() {
  const spots = {}, themes = Object.keys(BALANCE.themes), all = BALANCE.upgrades, kids = id => all.filter(u => u.need === id), leaves = u => Math.max(1, kids(u.id).reduce((s, k) => s + leaves(k), 0));
  themes.forEach((theme, i) => {
    const roots = all.filter(u => u.theme === theme && !u.need), total = roots.reduce((s, u) => s + leaves(u), 0), span = Math.PI * 2 / themes.length * .94, mid = -Math.PI / 2 + (i - 1) * Math.PI * 2 / themes.length;
    const place = (u, from, depth) => { const size = span * leaves(u) / total, a = from + size / 2, r = RING[depth] ?? RING.at(-1) + 110 * (depth - RING.length + 1); spots[u.id] = { x: Math.cos(a) * r, y: Math.sin(a) * r }; let at = from; for (const k of kids(u.id)) { place(k, at, depth + 1); at += span * leaves(k) / total; } };
    let at = mid - span / 2; for (const u of roots) { place(u, at, 1); at += span * leaves(u) / total; }
  });
  return spots;
}
function drawTree(box) {
  const NS = 'http://www.w3.org/2000/svg', svg = document.createElementNS(NS, 'svg'), spots = treeLayout(), R = 43;
  const add = (tag, a, parent, text) => { const n = document.createElementNS(NS, tag); for (const k in a) n.setAttribute(k, a[k]); if (text !== undefined) n.textContent = text; parent.append(n); return n; };
  const xs = Object.values(spots).map(s => s.x), ys = Object.values(spots).map(s => s.y), x0 = Math.min(...xs) - R - 12, y0 = Math.min(...ys) - R - 12;
  svg.setAttribute('class', 'tree'); svg.setAttribute('viewBox', [x0, y0, Math.max(...xs) + R + 12 - x0, Math.max(...ys) + R + 12 - y0].join(' ')); box.append(svg);
  for (const u of BALANCE.upgrades) { // 균사처럼 살짝 휜 가지로 잇는다
    const a = spots[u.need] || { x: 0, y: 0 }, b = spots[u.id], owned = game.levels[u.id], open = !u.need || game.levels[u.need], bend = ((u.id.charCodeAt(0) % 2) * 2 - 1) * 14, nx = -(b.y - a.y), ny = b.x - a.x, l = Math.hypot(nx, ny);
    add('path', { d: `M${a.x} ${a.y}Q${(a.x + b.x) / 2 + nx / l * bend} ${(a.y + b.y) / 2 + ny / l * bend} ${b.x} ${b.y}`, class: 'link', stroke: owned ? THEME[u.theme] : '#3c4d55', 'stroke-width': owned ? 7 : 4, 'stroke-dasharray': open ? 'none' : '5 9' }, svg);
  }
  add('circle', { r: 50, fill: '#f2edd9' }, svg); add('text', { y: 6, class: 'rootname' }, svg, '균사체');
  for (const u of BALANCE.upgrades) {
    const { x, y } = spots[u.id], state = game.state(u), level = game.levels[u.id] || 0, color = THEME[u.theme], g = add('g', { class: 'node ' + state, transform: `translate(${x} ${y})`, tabindex: 0, role: 'button', 'aria-label': `${u.name} ${level}/${u.max}. ${u.desc}` }, svg), body = add('g', { class: 'body' }, g);
    add('circle', { r: R, fill: '#1d2a30', stroke: '#1d2a30' }, body); if (level) add('circle', { r: R, fill: color, 'fill-opacity': .18 + .42 * level / u.max }, body);
    for (let i = 0; i < u.max; i++) { const gap = .16, a = -Math.PI / 2 + i * Math.PI * 2 / u.max + gap / 2, b = a + Math.PI * 2 / u.max - gap; add('path', { d: `M${Math.cos(a) * R} ${Math.sin(a) * R}A${R} ${R} 0 0 1 ${Math.cos(b) * R} ${Math.sin(b) * R}`, fill: 'none', stroke: i < level ? color : '#4a5c64', 'stroke-width': 6 }, body); } // 테두리 칸 수 = 단계
    const words = u.name.split(' '); words.forEach((t, i) => add('text', { y: -4 + (i - (words.length - 1)) * 17 + (words.length - 1) * 3, class: 'name' }, body, t));
    add('text', { y: 22, class: 'cost' }, body, state === 'max' ? '완료' : game.price(u));
    const tell = () => box.info.textContent = `${u.name} ${level}/${u.max} · ${u.desc}` + (state === 'locked' ? ` ('${BALANCE.upgrades.find(n => n.id === u.need).name}' 먼저)` : state === 'poor' ? ' (영양 부족)' : '');
    const buy = () => { if (!game.buy(u)) return; sound('bloom', 1.3); renderShop(); changed(); const n = [...document.querySelectorAll('.node')][BALANCE.upgrades.indexOf(u)]; n.classList.add('bought'); n.dispatchEvent(new Event('pointerenter')); };
    g.addEventListener('pointerenter', tell); g.addEventListener('focus', tell); g.addEventListener('click', buy); g.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); buy(); } });
  }
}
App.renderShop = () => { if (!$('shop').hidden) renderShop(); };

// ---------- 그리기 ----------
function draw(dt) {
  const w = view.clientWidth, h = view.clientHeight, dpr = devicePixelRatio || 1;
  if (view.width !== Math.round(w * dpr) || view.height !== Math.round(h * dpr)) { view.width = Math.round(w * dpr); view.height = Math.round(h * dpr); }
  const move = cam.h * dt * .7; if (keys.has('KeyA') || keys.has('ArrowLeft')) cam.x -= move; if (keys.has('KeyD') || keys.has('ArrowRight')) cam.x += move; if (keys.has('KeyW') || keys.has('ArrowUp')) cam.y += move; if (keys.has('KeyS') || keys.has('ArrowDown')) cam.y -= move; clampCam();
  const s = scale() * dpr;
  ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.fillStyle = '#0b1114'; ctx.fillRect(0, 0, view.width, view.height);
  // 이제부터 1칸 = 1, y는 아래로 갈수록 커진다
  ctx.setTransform(s, 0, 0, s, view.width / 2 - cam.x * s, view.height / 2 + cam.y * s);
  const top = cam.y + cam.h / 2 + 2, bottom = cam.y - cam.h / 2 - 2, half = w / scale() / 2 + 2, seen = (x, y) => y < top && y > bottom && Math.abs(x - cam.x) < half;
  const world = game.world; drawFridge(world);
  const wanted = game.phase === 'menu' || game.phase === 'play' ? new Set(game.menu) : null;
  for (const f of world.foods) if (!f.gone && seen(f.x, f.y)) drawFood(f, f.x, f.y, 1, wanted);
  drawBlocks(world);
  ctx.imageSmoothingEnabled = s < PPU; drawThreads();
  const vx = clamp((cam.x - half - X0) * PPU, 0, thread.width), vy = clamp((Y1 - top) * PPU, 0, thread.height), vw = clamp((cam.x + half - X0) * PPU, 0, thread.width) - vx, vh = clamp((Y1 - bottom) * PPU, 0, thread.height) - vy;
  if (vw > 1 && vh > 1) for (const c of [outline, thread]) { ctx.globalAlpha = c === outline ? .45 : 1; ctx.drawImage(c, vx, vy, vw, vh, X0 + vx / PPU, -Y1 + vy / PPU, vw / PPU, vh / PPU); }
  ctx.globalAlpha = 1;
  if (App.juice) { // 갓 자란 끝이 빛난다
    ctx.lineCap = 'round'; const list = world.segments; ctx.strokeStyle = '#fffbe8';
    for (let i = list.length - 1, n = 0; i >= 0 && n < 1500; i--, n++) { const g = list[i], age = world.time - g[6]; if (age > .3) break; ctx.globalAlpha = (1 - age / .3) * (g[4] ? .5 : .9); ctx.lineWidth = (g[4] ? .05 : .11) * (1 - age / .5); ctx.beginPath(); ctx.moveTo(g[0], -g[1]); ctx.lineTo(g[2], -g[3]); ctx.stroke(); }
    ctx.globalAlpha = 1;
  }
  if (drawn > 4000) { let keep = drawn; while (keep > 0 && world.time - world.segments[keep - 1][6] < .3) keep--; world.segments.splice(0, keep); drawn -= keep; }
  drawVeil(world, dt);
  ctx.fillStyle = '#f2edd9'; for (const p of world.spores) { ctx.fillRect(p.x - .08, -p.y - .08, .16, .16); puff(p.x, p.y, 1, .2, 1, '#f2edd9'); }
  for (const p of particles) { p.age += dt; p.x += p.vx * dt; p.y += p.vy * dt; const z = p.s * (1 - p.age / p.life); if (z > 0) { ctx.fillStyle = p.color; ctx.fillRect(p.x - z / 2, -p.y - z / 2, z, z); } } particles = particles.filter(p => p.age < p.life);
  for (const l of leaving) { if (l.age <= 0 && l.age + dt > 0 && l.f.kills) float(l.f.x, l.f.y, `승객 -${l.f.kills}`, '#ff8a78', 1.1); l.age += dt; const t = clamp(l.age / .5, 0, 1); if (t < 1) { const y = l.f.y + t * t * 9; drawFood(l.f, l.f.x, y, 1 - t * .3, null); ctx.fillStyle = '#e2b793'; ctx.fillRect(l.f.x - .5, -y - l.f.hh - 12, 1, 12.3); } }
  drawAim();
  ctx.textAlign = 'center'; const unit = cam.h / 14;
  for (const f of floats) { f.age += dt; const t = f.age / .9; ctx.globalAlpha = clamp((1 - t) * 2, 0, 1); ctx.font = `800 ${.55 * f.size * unit}px "Malgun Gothic",sans-serif`; ctx.fillStyle = '#0b1114'; const y = -f.y - (1 - (1 - t) ** 2) * unit; ctx.fillText(f.text, f.x + .04 * unit, y + .04 * unit); ctx.fillStyle = f.color; ctx.fillText(f.text, f.x, y); } ctx.globalAlpha = 1; floats = floats.filter(f => f.age < .9);
}
// 냉장고 몸통, 구역마다 다른 안쪽 색, 유리 선반
let veil = [];
function drawFridge(world) {
  ctx.fillStyle = '#aebbc0'; ctx.beginPath(); ctx.roundRect(X0 - 1.5, -Y1 - 1.5, F.w + 3, F.h + 3, 1.4); ctx.fill();
  ctx.fillStyle = '#dfe7e9'; ctx.beginPath(); ctx.roundRect(X0 - .5, -Y1 - .5, F.w + 1, F.h + 1, .5); ctx.fill();
  F.zones.forEach((z, i) => {
    const next = F.zones[i + 1]; ctx.fillStyle = BALANCE.zones[i].color; ctx.fillRect(X0, -z.top, F.w, z.top - (next ? next.top : z.bottom));
    ctx.fillStyle = '#ffffff10'; ctx.fillRect(X0, -z.top, F.w, .5); // 위쪽 조명
  });
  for (const b of F.walls) { ctx.fillStyle = '#9fc3cf90'; ctx.fillRect(b[0], -b[3], b[2] - b[0], b[3] - b[1]); ctx.fillStyle = '#e4f4f8'; ctx.fillRect(b[0], -b[3], b[2] - b[0], .05); }
}
function drawBlocks(world) {
  for (const b of world.blocks) {
    const [x0, y0, x1, y1] = b.box, hurt = 1 - world.hpOf(b) / BALANCE.zones[b.zone].hp, hit = Math.exp(-(world.time - b.hitTime) * 14), jx = hit * rnd(-.05, .05), w = x1 - x0, h = y1 - y0;
    ctx.fillStyle = `rgb(${lerp(198, 96, hurt)},${lerp(208, 122, hurt)},${lerp(212, 88, hurt)})`; ctx.fillRect(x0 + .03 + jx, -y1, w - .06, h); // 깎일수록 곰팡이 색으로 썩는다
    ctx.fillStyle = '#ffffff40'; ctx.fillRect(x0 + .03 + jx, -y1, w - .06, .1);
    if (hurt > 0) { ctx.strokeStyle = '#1b2620'; ctx.lineWidth = .05; ctx.beginPath(); for (let i = 0; i < Math.ceil(hurt * 9); i++) { let x = x0 + hash(b.i, i) * w, y = -y1; ctx.moveTo(x, y); for (let k = 0; k < 4; k++) { x = clamp(x + (hash(b.i + k, i + 9) - .5) * .7, x0 + .05, x1 - .05); y += h * Math.min(1, hurt * 1.3) / 4; ctx.lineTo(x, y); } } ctx.stroke(); }
    if (hit > .05) { ctx.fillStyle = `rgba(255,255,255,${hit * .5})`; ctx.fillRect(x0 + .03, -y1, w - .06, h); }
    if (world.time - b.hitTime < 2) { ctx.fillStyle = '#0b1114'; ctx.fillRect(x0 + .3, -y1 + h - .3, w - .6, .16); ctx.fillStyle = '#e8c65a'; ctx.fillRect(x0 + .3, -y1 + h - .3, (w - .6) * (1 - hurt), .16); }
  }
}
function drawVeil(world, dt) {
  F.zones.forEach((z, i) => {
    const shut = i > world.open; veil[i] = clamp((veil[i] ?? +shut) + (shut ? dt * 4 : -dt * 1.2), 0, 1); if (!veil[i]) return;
    ctx.globalAlpha = veil[i] * .72; ctx.fillStyle = '#8fa4ad'; ctx.fillRect(X0, -z.top, F.w, z.top - z.bottom);
    ctx.globalAlpha = veil[i]; ctx.fillStyle = '#17242a'; ctx.textAlign = 'center'; ctx.font = '800 1.5px "Malgun Gothic",sans-serif'; ctx.fillText(BALANCE.zones[i].name, 0, -(z.top + z.bottom) / 2 + .4); ctx.globalAlpha = 1;
  });
}
function drawFood(f, x, y, size, wanted) {
  const time = game.world.time, hit = Math.exp(-(time - f.hitTime) * 9) * .07, done = time - f.fullTime;
  let k = size * (1 + (App.juice ? hit : 0)); if (f.full && done < .7) k *= done < .2 ? 1 + .22 * done / .2 : 1 + .22 * Math.exp(-(done - .2) * 8) * Math.cos((done - .2) * 26);
  ctx.save(); ctx.translate(x, -y); ctx.scale(k, k);
  const shape = () => { ctx.beginPath(); if (f.circle) ctx.arc(0, 0, f.hw, 0, 7); else if (f.poly) { ctx.moveTo(f.poly[0][0], -f.poly[0][1]); ctx.lineTo(f.poly[1][0], -f.poly[1][1]); ctx.lineTo(f.poly[2][0], -f.poly[2][1]); ctx.closePath(); } else ctx.roundRect(-f.hw, -f.hh, f.hw * 2, f.hh * 2, .3); };
  ctx.lineJoin = 'round';
  shape(); ctx.fillStyle = f.def.color; ctx.fill(); if (f.spots.length) { ctx.imageSmoothingEnabled = false; ctx.drawImage(moldOf(f), -f.hw, -f.hh, f.hw * 2, f.hh * 2); }
  if (wanted && wanted.has(f.type) && !f.full && f.zone <= game.world.open) { ctx.strokeStyle = '#fff'; ctx.lineWidth = .045; ctx.setLineDash([.2, .16]); shape(); ctx.stroke(); }
  ctx.restore();
}
function drawAim() {
  if ((game.phase === 'menu' || game.phase === 'play') && !game.shots) { const [x, y] = F.start, t = clock % 1.2 / 1.2; ctx.strokeStyle = '#f2edd9'; ctx.globalAlpha = 1 - t; ctx.lineWidth = .04; ctx.beginPath(); ctx.arc(x, -y, .2 + t * .8, 0, 7); ctx.stroke(); ctx.globalAlpha = 1; } // 어디서 시작하는지
  if (game.phase !== 'play' || !mouse) return;
  const circle = (p, r, c) => { ctx.strokeStyle = c; ctx.lineWidth = Math.max(.05, 1.5 / scale()); ctx.beginPath(); ctx.arc(p[0], -p[1], r, 0, 7); ctx.stroke(); };
  if (!aim) { const g = !pan && game.world.grab(...mouse, Math.max(BALANCE.mold.grabRadius, 12 / scale())); if (g) circle(g, Math.max(.18, 6 / scale()), '#f2edd9'); return; }
  circle(aim.from, game.stats.get('ShootLength', BALANCE.mold.shootLength), '#f2edd94d');
  const s = shotOf(); if (s.length < BALANCE.mold.minLength) return;
  const ex = aim.from[0] + Math.cos(s.angle) * s.length, ey = aim.from[1] + Math.sin(s.angle) * s.length;
  ctx.strokeStyle = '#f2edd9'; ctx.lineWidth = Math.max(.06, 2 / scale()); ctx.beginPath(); ctx.moveTo(aim.from[0], -aim.from[1]); ctx.lineTo(ex, -ey);
  for (const t of [2.62, -2.62]) { ctx.moveTo(ex, -ey); ctx.lineTo(ex + Math.cos(s.angle + t) * .25, -ey - Math.sin(s.angle + t) * .25); } ctx.stroke();
}
let menuKey = '';
function hud() {
  $('day').textContent = `DAY ${game.day}`; $('zone').textContent = BALANCE.zones[game.world.open].name; $('survivors').innerHTML = `승객 <em>${Math.round(shownSurvivors)}</em>`; $('nutrition').innerHTML = `영양 <em>${Math.floor(game.nutrition + 1e-6)}</em>`;
  const bar = $('moisture'); bar.firstElementChild.style.width = 100 * game.moisture / game.peak + '%'; bar.lastElementChild.textContent = `수분 ${Math.ceil(game.moisture)}`; bar.classList.toggle('low', game.moisture < game.drain * 8);
  const left = {}; for (const f of game.world.foods) if (f.full) left[f.type] = (left[f.type] || 0) + 1;
  const items = game.menu.map(t => [t, (left[t] = (left[t] || 0) - 1) >= 0]), key = items.join();
  if (key !== menuKey) { menuKey = key; $('menu').replaceChildren(...items.map(([t, ok]) => { const n = document.createElement('span'); n.textContent = BALANCE.foods[t].name; n.style.setProperty('--c', BALANCE.foods[t].color); n.className = ok ? 'done' : ''; return n; })); }
  $('finish').disabled = game.phase !== 'play';
}

let before = performance.now();
function frame(now) { step(Math.min(.05, (now - before) / 1000)); before = now; requestAnimationFrame(frame); }
// 한 프레임. 시험할 때는 App.step으로 직접 부를 수 있다.
function step(dt) {
  clock += dt;
  const rush = game.phase === 'chain';
  if (freeze > 0 && !rush) freeze -= dt;
  else for (let i = 0; i < (rush ? RUSH : App.speed); i++) { game.tick(dt); if (App.botPlays && game.phase === 'play') bot.play(dt); }
  flow(dt); draw(dt); hud();
  loop('grow', game.phase === 'play' || game.phase === 'chain' ? +(game.world.tips.length > 0) : 0, dt); loop('rot', +(clock - comboAt < 2 || game.world.foods.some(f => f.spots.length && !f.full && game.world.time - f.hitTime < 1.5)) * +(game.phase === 'play' || game.phase === 'chain'), dt);
}
App.step = step;
App.boot = () => { App.start(); requestAnimationFrame(frame); };
})();
