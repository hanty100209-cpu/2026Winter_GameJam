// 화면, 조작, 소리, 연출. 규칙은 sim.js에 있다.
(() => {
const { Game, Bot } = window.Sim, PPU = 48, MOLD = 14; // 1칸당 균사 도트 수, 곰팡이 도트 수
const $ = id => document.getElementById(id), view = $('view'), ctx = view.getContext('2d');
const lerp = (a, b, t) => a + (b - a) * t, clamp = (v, a, b) => Math.max(a, Math.min(b, v)), rnd = (a, b) => a + (b - a) * Math.random();
const CREAM = [242, 237, 217], STEM = ['#f6f0de', '#dcd8c4', '#aebfb6'];

const App = window.App = { juice: true, mute: false, botPlays: false, speed: 1, listeners: [], levels: {} }; // levels: 켜 둔 능력과 단계
const baseView = () => Math.min(maxView(), Math.max(7, 13 * view.clientHeight / view.clientWidth)); // 시작할 때 보이는 범위. 13은 가로로 보이는 칸 수
const maxView = () => (F.w + 3) * view.clientHeight / view.clientWidth; // 가장 멀리 봐도 냉장고 가로가 화면에 딱 맞는다
let announce = 0, knots = 0;
let game, bot, cam, clock = 0, freeze = 0, combo = 0, comboAt = -9, phaseTime = 0, lastPhase = '', drawn = 0;
const SPORE = '#7cc9ee'; // 포자 색
let rings = [], particles = [], floats = [], molds = new Map(), leaving = [], shownSurvivors = 0;

// ---------- 소리: Unity 프로젝트의 효과음을 그대로 읽는다 ----------
const DIR = '../Assets/JCY/4 Sound/Mycelium/', last = {}, pools = {};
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
const cover = new Uint8Array(thread.width * thread.height); // 이미 칠한 도트. 겹쳐 자란 곳을 다시 칠하지 않는다. 굵기 + 줄기면 8
function clearThreads() { cover.fill(0); tc.clearRect(0, 0, thread.width, thread.height); oc.clearRect(0, 0, outline.width, outline.height); drawn = knots = 0; tc.globalCompositeOperation = 'source-over'; const [x, y] = F.start; dot(x, y, 13); }
function dot(x, y, d) { const px = Math.floor((x - X0) * PPU), py = Math.floor((Y1 - y) * PPU); tc.globalCompositeOperation = 'source-over'; tc.fillStyle = STEM[0]; oc.fillStyle = '#141c20'; tc.beginPath(); tc.arc(px, py, d / 2, 0, 7); tc.fill(); oc.beginPath(); oc.arc(px, py, d / 2 + 1, 0, 7); oc.fill(); }
function drawThreads() {
  const nodes = game.world.nodes; for (; knots < nodes.length; knots++) if (knots && nodes[knots].big) dot(nodes[knots].x, nodes[knots].y, 7);
  const list = game.world.segments;
  for (; drawn < list.length; drawn++) {
    const [ax, ay, bx, by, depth, thick] = list[drawn];
    let x = Math.floor((ax - X0) * PPU), y = Math.floor((Y1 - ay) * PPU); const ex = Math.floor((bx - X0) * PPU), ey = Math.floor((Y1 - by) * PPU);
    const dx = Math.abs(ex - x), dy = -Math.abs(ey - y), sx = x < ex ? 1 : -1, sy = y < ey ? 1 : -1; let e = dx + dy;
    const W = thread.width, H = thread.height, mark = thick + (depth ? 0 : 8);
    tc.globalCompositeOperation = depth ? 'destination-over' : 'source-over'; // 잔가지가 줄기 색을 지우지 않게
    tc.fillStyle = STEM[Math.min(depth, 2)]; oc.fillStyle = '#141c20';
    for (;;) {
      const at = x >= 0 && y >= 0 && x < W && y < H ? y * W + x : -1, had = at < 0 ? 255 : cover[at];
      if (depth ? had % 8 < thick : had < mark) { cover[at] = Math.max(had, mark); tc.fillRect(x, y, thick, thick); if (had % 8 < thick) oc.fillRect(x - 1, y - 1, thick + 2, thick + 2); }
      if (x === ex && y === ey) break; const d = e * 2; if (d >= dy) { e += dy; x += sx; } if (d <= dx) { e += dx; y += sy; }
    }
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
let stalled = -9;
function stall(time) { if (clock - stalled > .6) { stalled = clock; freeze = time; } } // 터지는 순간 잠깐 멈춘다. 연달아 터져도 느려지지 않게 간격을 둔다
/** 연쇄 글자. 많이 터질 때 화면을 덮지 않게 하나씩만 띄운다. */
function showCombo(x, y, count) { if (!App.juice || count < 3 || clock - (last.combo ?? -9) < (count < 10 ? .12 : .35)) return; last.combo = clock; float(x, y, count + '연쇄', '#f2f0e8', .8 + Math.min(count, 40) * .02); }
function onEvent(type, x, y, food) {
  if (type === 'full') {
    combo = clock - comboAt < 1.2 ? combo + 1 : 0; comboAt = clock; // 잇달아 썩을수록 소리가 올라간다
    sound(type, App.juice ? 1 + Math.min(combo, 14) * .07 : 1); puff(x, y, 14, 2.4, 1.3, '#a8cc94');
    const water = Math.round(food.gave.moisture), nutrition = Math.round(food.gave.nutrition);
    if (App.juice) { if (game.phase === 'play') { float(x - .3, y + .5, '+' + water, '#8fd4f0', 1 + water * .06); const bar = $('moisture'); bar.classList.remove('pop'); void bar.offsetWidth; bar.classList.add('pop'); } float(x + .5, y + .1, '+' + nutrition, '#e8c65a', .9); }
   
    return;
  }
  if (type === 'dig') { // food = 조각
    if (!App.mute && clock - (last.dig ?? -9) > .06) { last.dig = clock; last.touch = -9; sound('touch', .6); }
    puff(x, y, arguments[4] >= 1 ? 4 : 1, 1.8, .9, '#dfe7e9'); if (App.juice && !game.world.root && arguments[4] >= .9 && Math.random() < .5) float(x, y + .3, '-' + (arguments[4] < 10 ? arguments[4].toFixed(1).replace('.0', '') : Math.round(arguments[4])), '#dfe7e9', .75); return;
  }
  if (type === 'break') {
    last.bloom = -9; sound('bloom', .6); last.full = -9; sound('full', .6); puff(x, y, 90, 7, 2.4, '#dfe7e9'); puff(x, y, 40, 5, 2, '#a8cc94'); if (App.juice) stall(.09);
    if (arguments[4]) { announce = 2.2; notice(BALANCE.zones[food.zone].name + ' 뚫림!'); }
    return;
  }
  if (type === 'gain') { if (App.juice && !food.quiet && game.phase === 'play') float(x, y + .4, '+' + Math.round((food.moisture || food.nutrition) * 10) / 10, food.moisture ? '#8fd4f0' : '#ffd84a', food.moisture ? .8 : 1.3); return; }
  if (type === 'clink') { puff(x, y, 3, 1.6, .7, '#fff'); if (clock - (last.clink ?? -9) > .4) { last.clink = clock; float(x, y + .3, '껍질', '#dfe7e9', .6); } return; }
  if (type === 'crack') { puff(x, y, 4, 2, .8, '#f5ead2'); if (clock - (last.dig ?? -9) > .06) { last.dig = clock; last.touch = -9; sound('touch', .7); } return; }
  if (type === 'shell') { puff(x, y, 34, 4, 1.8, '#f5ead2'); last.full = -9; sound('full', 1.4); if (App.juice) { stall(.04); float(x, y + .6, '와장창', '#f5ead2', 1); } return; }
  if (type === 'shelf') { puff(x, y, 40, 5, 1.8, '#cfeaf2'); last.bloom = -9; sound('bloom', .8); return; }
  if (type === 'gnaw') { const give = arguments[4]; puff(x, y, 2 + Math.round(give * 5), 2.2 + give * 2.5, .9, food ? food.shell > 0 ? '#f5ead2' : food.def.color : '#dfe6e8'); return; } // 한 입마다 부스러기가 튄다
  if (type === 'root') return; // 서서히 나오므로 시작 효과는 없다
  if (type === 'pierce') { last.touch = -9; sound('touch', .6 + arguments[4] * .1); puff(x, y, 16, 3, 1.3, food.def.color); if (App.juice && arguments[4] > 1) float(x, y + .5, arguments[4] + '개째', '#f2edd9', .8 + arguments[4] * .06); return; }
  if (type === 'merge') { puff(x, y, 6, 1, 1, '#a8cc94'); return; }
  if (type === 'mushroom') { puff(x, y, 14, 1.6, 1.2, '#f0c9a0'); sound('sprout'); return; }
  if (type === 'spit') { puff(x, y, 5, 1.4, .9, SPORE); sound('sporeLaunch'); return; }
  if (type === 'sweep') { if (arguments[4]) { announce = 1.2; notice('대감염!'); } return; }
  if (type === 'storm') { announce = 1.2; notice('포자 폭풍!'); return; }
  if (type === 'pop') { // food = 포자
    const ways = arguments[4], count = arguments[5], color = SPORE; last.sporePop = Math.min(last.sporePop ?? -9, clock - .035); sound('sporePop', App.juice ? .9 + Math.min(count, 24) * .05 : 1);
    puff(x, y, ways ? 8 + ways : 7, ways ? 3 : 1.6, ways ? 1.2 : 1, color); if (ways) rings.push({ x, y, r: .9, age: 0, color });
    showCombo(x, y + .5, count); return;
  }
  if (type === 'blast') { last.bloom = Math.min(last.bloom ?? -9, clock - .06); sound('bloom', 1.1); puff(x, y, 26, arguments[4] * 2.6, 1.6, '#a8cc94'); rings.push({ x, y, r: arguments[4], age: 0, color: '#d8f0b8' }); return; }
  sound(type === 'auto' ? 'shot' : type);
  if (type === 'shot' || type === 'auto')
    { puff(x, y, 5, 1.4, .8, '#f2edd9'); }
  else if (type === 'burst') { puff(x, y, 14, 2, 1, '#f2edd9'); }
  else if (type === 'touch') puff(x, y, 3, 1, .8, '#a8cc94');
  else if (type === 'sprout') puff(x, y, 10, 1, .9, '#b8eb8c');
  else if (type === 'sproutGrew') puff(x, y, 1, 1, .8, '#b8eb8c');
  else if (type === 'bounce') puff(x, y, 2, 1, .7, '#f2edd9');
  else if (type === 'bloom') { puff(x, y, 60, 6, 1.8, '#a8cc94'); puff(x, y, 24, 4, 1.4, '#f2edd9'); if (App.juice) stall(.035); }
}

// ---------- 시작과 저장 ----------
const SAVE = 'mold-prototype-save';
const keep = () => { try { localStorage[SAVE] = JSON.stringify({ ...game.save, day: game.day + (game.phase === 'shop' ? 1 : 0) }); } catch { /* 저장이 막힌 브라우저 */ } }; // 하루가 시작될 때와 노드를 찍을 때
App.keep = keep;
App.start = (save = null) => {
  for (const id in App.levels) delete App.levels[id];
  game = App.game = new Game(window.BALANCE, F, { levels: App.levels, save, emit: onEvent }); bot = new Bot(game); shownSurvivors = game.survivors; resetView(); keep();
};
App.setGame = save => App.start(save);
function resetView() { molds.clear(); clearThreads(); rings = []; particles = []; floats = []; leaving = []; cam = { x: F.start[0], y: 0, h: baseView() }; cam.y = -cam.h / 2 + 1; veil = []; heist = null; announce = 0; lastPhase = ''; }
App.onChange = f => App.listeners.push(f);
const changed = () => App.listeners.forEach(f => f());

// ---------- 조작 ----------
const HOLD = { time: .28, slip: 8 }; // 왼쪽 버튼을 이만큼(초) 가만히 누르면 뿌리가 나온다. 그 전에 이만큼(픽셀) 움직이면 쏘기나 화면 끌기다
let mouse = null, spot = null, aim = null, pan = null, press = null, rooting = false, rapid = 0; const keys = new Set();
const scale = () => view.clientHeight / cam.h;
const toWorld = (px, py) => [cam.x + (px - view.clientWidth / 2) / scale(), cam.y - (py - view.clientHeight / 2) / scale()];
view.addEventListener('pointerdown', e => {
  view.setPointerCapture(e.pointerId); mouse = toWorld(...spot = [e.offsetX, e.offsetY]);
  if (e.button !== 0) return;
  press = { x: e.offsetX, y: e.offsetY, time: 0 };
  const grab = game.phase === 'play' && game.world.grab(...mouse, Math.max(BALANCE.mold.grabRadius, 12 / scale()));
  if (grab) { aim = { from: grab, press: mouse }; rapid = 0; } else if (game.phase !== 'serve') { pan = [e.offsetX, e.offsetY, cam.x, cam.y]; }
  if (game.phase === 'menu') phaseTime = 9;
});
view.addEventListener('pointermove', e => { if (press && Math.hypot(e.offsetX - press.x, e.offsetY - press.y) > HOLD.slip) press = null; if (pan && !press) { cam.x = pan[2] - (e.offsetX - pan[0]) / scale(); cam.y = pan[3] + (e.offsetY - pan[1]) / scale(); clampCam(); } mouse = toWorld(...spot = [e.offsetX, e.offsetY]); });
const release = e => { if (e.button !== 0) return; press = null; if (rooting) { rooting = false; game.world.endRoot(); } if (aim && mouse && !rapid) { const s = shotOf(); if (s.length >= BALANCE.mold.minLength && game.phase === 'play') game.world.shoot(...aim.from, s.angle, s.length); } aim = pan = null; };
view.addEventListener('pointerup', release); view.addEventListener('pointercancel', () => { aim = pan = press = null; rooting = false; game.world.endRoot(); }); window.addEventListener('blur', () => { press = null; rooting = false; game.world.endRoot(); }); view.addEventListener('contextmenu', e => e.preventDefault());
view.addEventListener('wheel', e => { e.preventDefault(); if (game.phase === 'serve') return; const a = toWorld(e.offsetX, e.offsetY); cam.h = clamp(cam.h * Math.exp(e.deltaY * .0012), 6, maxView()); const b = toWorld(e.offsetX, e.offsetY); cam.x += a[0] - b[0]; cam.y += a[1] - b[1]; clampCam(); }, { passive: false });
addEventListener('keydown', e => { if (!/INPUT|TEXTAREA/.test(e.target.tagName)) keys.add(e.code); }); addEventListener('keyup', e => keys.delete(e.code)); addEventListener('blur', () => keys.clear());
function clampCam() { // 냉장고 밖은 조금만 보인다
  cam.h = Math.min(cam.h, maxView());
  const fit = (v, size, a, b) => b - a + 3 <= size ? (a + b) / 2 : clamp(v, a - 1.5 + size / 2, b + 1.5 - size / 2);
  cam.x = fit(cam.x, cam.h * view.clientWidth / view.clientHeight, X0, X0 + F.w); cam.y = fit(cam.y, cam.h, Y1 - F.h, Y1);
}
/** 누르고 있는 동안: 뿌리는 마우스를 따라가고, 연사는 계속 나간다. */
function holding(dt) {
  if (spot) mouse = toWorld(...spot);
  if (game.phase !== 'play') { press = null; return; }
  if (press && (press.time += dt) >= HOLD.time) { press = null; if (game.stats.get('RootOn', 0) > 0) { aim = pan = null; bot.goal = null; rooting = true; game.world.startRoot(...mouse); } }
  if (game.world.root && !bot.goal && mouse) game.world.aimRoot(...mouse);
  const rate = game.stats.get('RapidFire', 0); if (!aim || !rate) return;
  aim.held = (aim.held || 0) + dt; const s = shotOf(); if (aim.held < 1 / rate || s.length < BALANCE.mold.minLength) return;
  aim.held = 0; rapid++; game.world.shoot(...aim.from, s.angle + rnd(-.12, .12), s.length);
}
function shotOf() { const dx = mouse[0] - aim.press[0], dy = mouse[1] - aim.press[1]; return { angle: Math.atan2(dy, dx), length: Math.min(Math.hypot(dx, dy) * BALANCE.mold.pullScale, game.stats.get('ShootLength', BALANCE.mold.shootLength)) }; }

// ---------- 음식 빼가기: 살짝 줌아웃, 큰 사람 그림자, 음식이 쏙쏙 빠진다 ----------
const HEIST = { zoom: [1.25, 1.5], camera: .7, wait: .9, gap: .24, longest: 2, pop: .36, dark: .68, leave: .7 }; // 줌아웃 배율(다 안 보이면 뒤의 것), 카메라 시간, 첫 음식까지, 음식 사이, 빼가는 시간의 최대 합, 하나가 빠지는 시간, 그림자 진하기, 그림자가 떠나는 시간
let heist = null;
const smooth = t => t * t * (3 - 2 * t);
function startHeist() {
  const foods = [...game.result.taken].sort((a, b) => a.x - b.x), gap = Math.min(HEIST.gap, HEIST.longest / Math.max(1, foods.length));
  pan = null; leaving = foods.map((f, i) => ({ f, at: HEIST.wait + i * gap, out: false }));
  heist = { from: { ...cam }, to: frameFoods(foods), lean: 0, end: HEIST.wait + Math.max(0, foods.length - 1) * gap + HEIST.pop };
}
/** 보던 곳에서 가장 덜 움직이면서, 빠져나갈 음식이 가장 많이 보이는 자리. 감염된 음식을 먼저 챙긴다. */
function frameFoods(foods) {
  const from = { ...cam }, aspect = view.clientWidth / view.clientHeight; let best = null, top = -Infinity;
  for (const zoom of HEIST.zoom) {
    const h = Math.min(from.h * zoom, maxView()), hw = h * aspect / 2, hh = h / 2;
    const spots = (key, half) => [from[key], ...foods.flatMap(f => [f[key], f[key] - half + 2.5, f[key] + half - 2.5])];
    for (const x of spots('x', hw)) for (const y of spots('y', hh)) {
      cam = { x, y, h }; clampCam();
      let score = -zoom * .5 - Math.hypot(cam.x - from.x, cam.y - from.y) * .005;
      for (const f of foods) if (Math.abs(f.x - cam.x) < hw - f.hw && Math.abs(f.y - cam.y) < hh - f.hh) score += f.full ? 2 : 1;
      if (score > top) { top = score; best = { ...cam }; }
    }
  }
  cam = from; return best;
}
function updateHeist(dt) {
  const t = smooth(clamp(phaseTime / HEIST.camera, 0, 1)), { from, to } = heist;
  cam = { x: lerp(from.x, to.x, t), y: lerp(from.y, to.y, t), h: lerp(from.h, to.h, t) };
  const next = leaving.find(l => phaseTime < l.at + HEIST.pop * .5); // 그림자가 지금 빼는 음식 쪽으로 기운다
  heist.lean = lerp(heist.lean, next ? clamp((next.f.x - cam.x) / cam.h, -.6, .6) * .35 : 0, 1 - Math.exp(-dt * 9));
  for (const l of leaving) if (!l.out && phaseTime >= l.at) {
    l.out = l.f.gone = true; popSound(leaving.indexOf(l));
    puff(l.f.x, l.f.y, l.f.full ? 22 : 9, 3, 1.3, l.f.full ? '#a8cc94' : '#dfe7e9');
    if (l.f.kills) float(l.f.x, l.f.y, `승객 -${l.f.kills}`, '#ff8a78', 1.1);
  }
}
let audio = null;
function popSound(i) { // 쏙: 짧게 올라가는 소리. 하나씩 빠질 때마다 조금씩 높아진다
  if (App.mute) return;
  audio ||= new AudioContext(); const o = audio.createOscillator(), g = audio.createGain(), t = audio.currentTime, base = 260 * 1.07 ** Math.min(i, 12);
  o.frequency.setValueAtTime(base, t); o.frequency.exponentialRampToValueAtTime(base * 3, t + .09);
  g.gain.setValueAtTime(.25, t); g.gain.exponentialRampToValueAtTime(.001, t + .13); o.connect(g).connect(audio.destination); o.start(t); o.stop(t + .14);
}
const person = document.createElement('canvas'); // 가장자리가 번진 사람 그림자. 한 번만 그려 두고 늘려 쓴다
{ person.width = person.height = 640; const c = person.getContext('2d'); c.filter = 'blur(9px)'; c.fillStyle = '#04080a';
  c.beginPath(); c.ellipse(320, 140, 62, 80, 0, 0, 7); c.fill(); // 머리
  c.beginPath(); c.moveTo(286, 190); c.lineTo(284, 238); c.bezierCurveTo(260, 268, 150, 262, 118, 330); c.bezierCurveTo(92, 400, 84, 540, 74, 700); c.lineTo(566, 700); c.bezierCurveTo(556, 540, 548, 400, 522, 330); c.bezierCurveTo(490, 262, 380, 268, 356, 238); c.lineTo(354, 190); c.fill(); } // 목, 어깨, 몸
function drawHeist() {
  if (game.phase !== 'serve' || !heist) return;
  const come = smooth(clamp(phaseTime / HEIST.wait, 0, 1)), go = smooth(clamp((phaseTime - heist.end) / HEIST.leave, 0, 1)), size = cam.h * 1.25;
  const wide = cam.h * view.clientWidth / view.clientHeight / 2 + size / 2, x = cam.x + wide * (1 - come) - wide * go + heist.lean * cam.h, bob = Math.sin(phaseTime * 11) * .012 * cam.h * (come < 1 || go > 0 ? 1 : 0);
  ctx.imageSmoothingEnabled = true; ctx.globalAlpha = HEIST.dark; ctx.drawImage(person, x - size / 2, -cam.y - cam.h * .56 + bob, size, size); ctx.globalAlpha = 1;
  for (const l of leaving) if (l.out) { // 움찔 눌렸다가 앞으로 쏙 빠진다
    const t = (phaseTime - l.at) / HEIST.pop; if (t >= 1) continue;
    const u = clamp((t - .3) / .7, 0, 1); ctx.globalAlpha = 1 - u ** 3; drawFood(l.f, l.f.x, l.f.y + u * u * cam.h * .14, t < .3 ? 1 - .16 * Math.sin(t / .3 * Math.PI) : 1 + u * u * .8, null); ctx.globalAlpha = 1;
  }
}

// ---------- 판 진행 ----------
function notice(text) { $('notice').textContent = text; $('notice').classList.toggle('on', !!text); }
const RUSH = 1; // 수분이 떨어진 뒤의 배속
function flow(dt) {
  if (game.phase !== lastPhase) {
    lastPhase = game.phase; phaseTime = 0; aim = null; $('shop').hidden = game.phase !== 'shop' && game.phase !== 'end'; document.body.classList.toggle('shopping', !$('shop').hidden); changed();
    if (game.phase === 'menu') notice(`DAY ${game.day}`);
    else if (game.phase === 'play') notice('');
    else if (game.phase === 'chain') notice('');
    else if (game.phase === 'serve') { notice(''); startHeist(); }
    else renderShop();
  }
  phaseTime += dt;
  if (announce > 0 && (announce -= dt) <= 0 && game.phase === 'play') notice('');
  if (game.phase === 'menu' && phaseTime > 1.1) game.play();
  else if (game.phase === 'serve') {
    const r = game.result, takeTime = heist.end; updateHeist(dt);
    if (phaseTime > takeTime) { shownSurvivors = lerp(shownSurvivors, r.survivors, 1 - Math.exp(-dt * 6)); notice(r.lost ? `승객 ${r.lost}명이 쓰러졌다` + (r.perfect ? '\n메뉴 전부 오염!' : '') : '아무도 쓰러지지 않았다'); }
    if (phaseTime > takeTime + 1.2) { shownSurvivors = r.survivors; notice(''); game.openShop(); if (App.botPlays && game.phase === 'shop') { bot.spend(); nextDay(); } }
  }
}
function nextDay() { game.nextDay(); resetView(); keep(); }
$('finish').onclick = () => { if (game.phase === 'play') game.startChain(); };
// ---------- 노드 화면 ----------
const TREE = { col: 190, row: 185, w: 176, h: 112, gap: 40 }; // 칸 간격, 줄 간격, 노드 크기, 구역 사이
let tree = null; // 보던 자리와 확대. 하루가 바뀌어도 그대로다
const zoneX = {}; { let x = 0; for (const t in BALANCE.themes) { zoneX[t] = x; x += (Math.max(...BALANCE.upgrades.filter(u => u.theme === t).map(u => u.at[0])) + 1) * TREE.col + TREE.gap; } zoneX.end = x - TREE.gap; }
const nodeAt = u => [zoneX[u.theme] + u.at[0] * TREE.col, 60 + u.at[1] * TREE.row], treeHeight = 60 + 6 * TREE.row + TREE.h;
/** 업그레이드 설명에서 한 단계마다 바뀌는 값만 색을 넣는다. */
const colored = u => u.skill ? [u.desc] : window.Sim.describe(u, game.levels[u.id]).split(/(\d[\d.]*(?:%|초|방향|가닥)?(?:\s*→\s*\d[\d.]*(?:%|초|방향|가닥)?)*)/).map((t, i) => { if (i % 2 === 0) return t; const m = document.createElement('em'); m.textContent = t; return m; });
function renderShop() {
  const box = $('shop'); box.replaceChildren();
  const make = (tag, cls, text, parent) => { const n = document.createElement(tag); if (cls) n.className = cls; if (text !== undefined) n.textContent = text; parent.append(n); return n; };
  const head = make('header', '', undefined, box);
  if (game.phase === 'end') { make('b', '', `승객이 모두 쓰러졌다 · ${game.day}일 만에 성공`, head); make('button', 'next', '처음부터 다시', head).onclick = () => App.start(); return; }
  const money = make('b', 'money', '', head); make('span', '', `오늘 음식 ${game.result.infected}개 감염 · 영양 +${Math.floor(game.result.earned)}`, head);
  make('button', '', '편집 패널', head).onclick = () => document.body.classList.toggle('editing');
  make('button', 'next', `DAY ${game.day + 1} 시작`, head).onclick = nextDay;
  const board = make('div', 'board', undefined, box), world = make('div', 'world', undefined, board), info = make('footer', '', undefined, box);
  const NS = 'http://www.w3.org/2000/svg', lines = document.createElementNS(NS, 'svg'); world.append(lines);
  for (const t in BALANCE.themes) { const z = make('div', 'zone ' + t, BALANCE.themes[t], world); z.style.left = zoneX[t] - 14 + 'px'; z.style.height = treeHeight + 14 + 'px'; const next = Object.values(zoneX).find(x => x > zoneX[t]); z.style.width = next - zoneX[t] - (next === zoneX.end ? 0 : TREE.gap) + 14 + 'px'; world.prepend(z); }
  const cards = new Map(), links = [];
  const byId = id => BALANCE.upgrades.find(u => u.id === id);
  for (const u of BALANCE.upgrades) for (const id of u.need) { const a = nodeAt(byId(id)), b = nodeAt(u), n = document.createElementNS(NS, 'line'); n.setAttribute('x1', a[0] + TREE.w / 2); n.setAttribute('y1', a[1] + TREE.h / 2); n.setAttribute('x2', b[0] + TREE.w / 2); n.setAttribute('y2', b[1] + TREE.h / 2); lines.append(n); links.push([n, id]); }
  const tell = u => {
    const n = game.levels[u.id] || 0, missing = u.need.filter(id => !(game.levels[id] > 0)).map(id => byId(id).name);
    info.replaceChildren(); make('b', '', u.name, info); const d = make('span', 'desc', undefined, info); d.append(...colored(u));
    make('span', 'state', n >= u.max ? '다 찍음' : missing.length ? `먼저 찍을 것: ${missing.join(', ')}` : `영양 ${game.priceOf(u)}` + (u.max > 1 ? ` · ${n}/${u.max}단계` : ''), info);
  };
  const refresh = () => {
    money.textContent = `영양 ${Math.floor(game.nutrition + 1e-6)}`;
    for (const [n, id] of links) n.classList.toggle('on', game.levels[id] > 0);
    for (const [u, c] of cards) {
      const n = game.levels[u.id] || 0, full = n >= u.max, open = game.isOpen(u);
      c.className = `node ${u.theme}` + (u.skill ? ' skill' : '') + (n ? ' have' : '') + (full ? ' full' : '') + (open ? '' : ' shut') + (game.canBuy(u) ? ' can' : '');
      c.lastChild.textContent = full ? '완료' : game.priceOf(u) + (u.max > 1 ? `  (${n}/${u.max})` : ''); c.setAttribute('aria-disabled', !game.canBuy(u));
    }
  };
  for (const u of BALANCE.upgrades) {
    const c = make('button', '', undefined, world), [x, y] = nodeAt(u); c.style.left = x + 'px'; c.style.top = y + 'px'; make('b', '', u.name, c); make('span', '', '', c); cards.set(u, c);
    c.onpointerenter = c.onfocus = () => tell(u);
    c.onclick = () => { if (moved) return; if (game.buy(u)) { keep(); refresh(); c.classList.add('bought'); setTimeout(() => c.classList.remove('bought'), 300); sound('full', 1.3); changed(); } tell(u); };
  }
  make('span', 'desc', '노드에 마우스를 올리면 설명이 나옵니다. 빈 곳을 끌면 이동, 휠로 확대합니다.', info); refresh(); App.refreshTree = refresh; keep();
  // 이동과 확대
  let drag = null, moved = false; const place = () => world.style.transform = `translate(${tree.x}px,${tree.y}px) scale(${tree.z})`;
  if (!tree) { const z = Math.min((board.clientWidth - 40) / zoneX.end, (board.clientHeight - 24) / (treeHeight + 14)); tree = { z, x: (board.clientWidth - zoneX.end * z) / 2, y: Math.max(8, (board.clientHeight - (treeHeight + 14) * z) / 2) }; } place();
  board.onpointerdown = e => { drag = [e.clientX - tree.x, e.clientY - tree.y, e.clientX, e.clientY]; moved = false; };
  board.onpointermove = e => { if (!drag || !e.buttons) { drag = null; return; } if (!moved && Math.hypot(e.clientX - drag[2], e.clientY - drag[3]) < 6) return; moved = true; tree.x = e.clientX - drag[0]; tree.y = e.clientY - drag[1]; place(); };
  board.onpointerup = () => { drag = null; };
  board.addEventListener('wheel', e => { e.preventDefault(); const b = board.getBoundingClientRect(), px = e.clientX - b.left, py = e.clientY - b.top, z = clamp(tree.z * Math.exp(-e.deltaY * .0012), .2, 1.5); tree.x = px - (px - tree.x) * z / tree.z; tree.y = py - (py - tree.y) * z / tree.z; tree.z = z; place(); }, { passive: false });
}
// ---------- 그리기 ----------
function draw(dt) {
  const w = view.clientWidth, h = view.clientHeight, dpr = devicePixelRatio || 1;
  if (view.width !== Math.round(w * dpr) || view.height !== Math.round(h * dpr)) { view.width = Math.round(w * dpr); view.height = Math.round(h * dpr); }
  const move = game.phase === 'serve' ? 0 : cam.h * dt * .7; if (keys.has('KeyA') || keys.has('ArrowLeft')) cam.x -= move; if (keys.has('KeyD') || keys.has('ArrowRight')) cam.x += move; if (keys.has('KeyW') || keys.has('ArrowUp')) cam.y += move; if (keys.has('KeyS') || keys.has('ArrowDown')) cam.y -= move; clampCam();
  const s = scale() * dpr;
  ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.fillStyle = '#0b1114'; ctx.fillRect(0, 0, view.width, view.height);
  // 이제부터 1칸 = 1, y는 아래로 갈수록 커진다
  ctx.setTransform(s, 0, 0, s, view.width / 2 - cam.x * s, view.height / 2 + cam.y * s);
  const top = cam.y + cam.h / 2 + 2, bottom = cam.y - cam.h / 2 - 2, half = w / scale() / 2 + 2, seen = (x, y) => y < top && y > bottom && Math.abs(x - cam.x) < half;
  game.world.view = [cam.x - half + 2, bottom + 2, cam.x + half - 2, top - 2]; // 포자 폭풍이 터뜨릴 범위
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
    for (let i = list.length - 1, n = 0; i >= 0 && n < 1500; i--, n++) { const g = list[i], age = world.time - g[6]; if (age > .3) break; if (g[7]) { n--; continue; } ctx.globalAlpha = (1 - age / .3) * (g[4] ? .5 : .9); ctx.lineWidth = (g[4] ? .05 : .11) * (1 - age / .5); ctx.beginPath(); ctx.moveTo(g[0], -g[1]); ctx.lineTo(g[2], -g[3]); ctx.stroke(); }
    ctx.globalAlpha = 1;
  }
  if (drawn > 4000) { let keep = drawn; while (keep > 0 && world.time - world.segments[keep - 1][6] < .3) keep--; world.segments.splice(0, keep); drawn -= keep; }
  drawVeil(world, dt);
  for (const m of world.mushrooms) if (!m.food.gone && seen(m.x, m.y)) drawMushroom(m, world.time);
  for (const m of world.motes) if (!m.dead && seen(m.x, m.y)) { // 떠다니는 포자
    const r = BALANCE.spore.radius * (1 + .1 * Math.sin(clock * 4 + m.phase)) * clamp((world.time - m.born) * 5, .2, 1); ctx.fillStyle = SPORE;
    ctx.globalAlpha = .18; ctx.beginPath(); ctx.arc(m.x, -m.y, r * 2.1, 0, 7); ctx.fill(); ctx.globalAlpha = 1; ctx.beginPath(); ctx.arc(m.x, -m.y, r, 0, 7); ctx.fill();
    ctx.fillStyle = '#ffffffb0'; ctx.beginPath(); ctx.arc(m.x - r * .3, -m.y - r * .3, r * .3, 0, 7); ctx.fill();
  }
  for (const p of world.spores) { ctx.fillStyle = '#e6ffb0'; ctx.beginPath(); ctx.arc(p.x, -p.y, .2 + p.radius * .12, 0, 7); ctx.fill(); puff(p.x, p.y, 3, .8, 1.6, '#c4f04a'); }
  for (const r of rings) { r.age += dt; const t = r.age / .35; if (t < 1) { ctx.globalAlpha = (1 - t) * .8; ctx.strokeStyle = r.color; ctx.lineWidth = .16 * (1 - t) + .02; ctx.beginPath(); ctx.arc(r.x, -r.y, r.r * (1 - (1 - t) ** 3), 0, 7); ctx.stroke(); } } ctx.globalAlpha = 1; rings = rings.filter(r => r.age < .35);

  for (const p of particles) { p.age += dt; p.x += p.vx * dt; p.y += p.vy * dt; const z = p.s * (1 - p.age / p.life); if (z > 0) { ctx.fillStyle = p.color; ctx.fillRect(p.x - z / 2, -p.y - z / 2, z, z); } } particles = particles.filter(p => p.age < p.life);
  drawHeist();
  drawAim();
  ctx.textAlign = 'center'; const unit = cam.h / 14;
  for (const f of floats) { f.age += dt; const t = f.age / .9; ctx.globalAlpha = clamp((1 - t) * 2, 0, 1); ctx.font = `800 ${.55 * f.size * unit}px "Malgun Gothic",sans-serif`; ctx.fillStyle = '#0b1114'; const y = -f.y - (1 - (1 - t) ** 2) * unit; ctx.fillText(f.text, f.x + .04 * unit, y + .04 * unit); ctx.fillStyle = f.color; ctx.fillText(f.text, f.x, y); } ctx.globalAlpha = 1; floats = floats.filter(f => f.age < .9);
}
// 냉장고 몸통과 유리 선반. 그림은 fridge-art.js에 있다
let veil = [];
function drawFridge(world) {
  const art = window.FRIDGE_ART; ctx.imageSmoothingEnabled = scale() < 16; ctx.drawImage(art.back, art.x, art.y, art.w, art.h);
  for (const b of world.walls) if (!b.block) art.shelf(ctx, b[0], b[2], b[3], b[3] - b[1]);
}
function drawBlocks(world) {
  for (const b of world.blocks) {
    const [x0, y0, x1, y1] = b.box, hurt = 1 - world.hpOf(b) / BALANCE.zones[b.zone].hp, hit = Math.exp(-(world.time - b.hitTime) * 14), jx = hit * rnd(-.05, .05), w = x1 - x0, h = y1 - y0;
    ctx.fillStyle = `rgb(${lerp(96, 78, hurt)},${lerp(112, 104, hurt)},${lerp(118, 72, hurt)})`; ctx.fillRect(x0 + .03 + jx, -y1, w - .06, h); // 깎일수록 곰팡이 색으로 썩는다
    ctx.fillStyle = '#a9bcbd'; ctx.fillRect(x0 + .03 + jx, -y1, w - .06, .125); ctx.fillStyle = '#2b383f'; ctx.fillRect(x0 + .03 + jx, -y1 + h - .125, w - .06, .125);
    if (hurt > 0) { ctx.strokeStyle = '#1b2620'; ctx.lineWidth = .05; ctx.beginPath(); for (let i = 0; i < Math.ceil(hurt * 9); i++) { let x = x0 + hash(b.i, i) * w, y = -y1; ctx.moveTo(x, y); for (let k = 0; k < 4; k++) { x = clamp(x + (hash(b.i + k, i + 9) - .5) * .7, x0 + .05, x1 - .05); y += h * Math.min(1, hurt * 1.3) / 4; ctx.lineTo(x, y); } } ctx.stroke(); }
    if (hit > .05) { ctx.fillStyle = `rgba(255,255,255,${hit * .5})`; ctx.fillRect(x0 + .03, -y1, w - .06, h); }
    if (world.time - b.hitTime < 2) { ctx.fillStyle = '#0b1114'; ctx.fillRect(x0 + .3, -y1 + h - .3, w - .6, .16); ctx.fillStyle = '#e8c65a'; ctx.fillRect(x0 + .3, -y1 + h - .3, (w - .6) * (1 - hurt), .16); }
  }
}
function drawVeil(world, dt) {
  F.zones.forEach((z, i) => {
    const shut = i > world.open; veil[i] = clamp((veil[i] ?? +shut) + (shut ? dt * 4 : -dt * 1.2), 0, 1); if (!veil[i]) return;
    ctx.globalAlpha = veil[i] * .7; ctx.fillStyle = '#0d1318'; ctx.fillRect(X0, -z.top, F.w, z.top - z.bottom);
    ctx.globalAlpha = veil[i]; ctx.fillStyle = '#8fa4ad'; ctx.textAlign = 'center'; ctx.font = '800 1.5px "Malgun Gothic",sans-serif'; ctx.fillText(BALANCE.zones[i].name, 0, -(z.top + z.bottom) / 2 + .4); ctx.globalAlpha = 1;
  });
}
function drawFood(f, x, y, size, wanted) {
  const time = game.world.time, hit = Math.exp(-(time - f.hitTime) * 9) * .07, done = time - f.fullTime;
  let k = size * (1 + (App.juice ? hit : 0)); if (f.full && done < .7) k *= done < .2 ? 1 + .22 * done / .2 : 1 + .22 * Math.exp(-(done - .2) * 8) * Math.cos((done - .2) * 26);
  ctx.save(); ctx.translate(x, -y); ctx.scale(k, k);
  const shape = () => { ctx.beginPath(); if (f.circle) ctx.arc(0, 0, f.hw, 0, 7); else if (f.poly) { ctx.moveTo(f.poly[0][0], -f.poly[0][1]); ctx.lineTo(f.poly[1][0], -f.poly[1][1]); ctx.lineTo(f.poly[2][0], -f.poly[2][1]); ctx.closePath(); } else ctx.roundRect(-f.hw, -f.hh, f.hw * 2, f.hh * 2, .3); };
  ctx.lineJoin = 'round';
  shape(); ctx.fillStyle = f.def.color; ctx.fill(); if (f.spots.length) { ctx.imageSmoothingEnabled = false; ctx.drawImage(moldOf(f), -f.hw, -f.hh, f.hw * 2, f.hh * 2); }
  if (f.shell > 0) { // 껍질: 두꺼운 테두리와 금
    const hurt = 1 - f.shell / f.def.shell; shape(); ctx.strokeStyle = '#fffaf0'; ctx.lineWidth = .17; ctx.stroke(); shape(); ctx.strokeStyle = '#a08a68'; ctx.lineWidth = .035; ctx.stroke();
    if (hurt > 0) { ctx.lineWidth = .05; ctx.strokeStyle = '#4a3a28'; ctx.beginPath(); for (let i = 0; i < Math.ceil(hurt * 7); i++) { let a = hash(f.x, i) * 7, q = f.hw; ctx.moveTo(Math.cos(a) * q, Math.sin(a) * q); for (let k = 0; k < 3; k++) { a += (hash(i, k + f.x) - .5) * .9; q -= f.hw * .22; ctx.lineTo(Math.cos(a) * q, Math.sin(a) * q); } } ctx.stroke(); }
  }
  if (wanted && wanted.has(f.type) && !f.full && f.zone <= game.world.open) { ctx.strokeStyle = '#fff'; ctx.lineWidth = .045; ctx.setLineDash([.2, .16]); shape(); ctx.stroke(); }
  ctx.restore();
}
function drawMushroom(m, time) { // 통통한 갓과 대. 포자를 뿜을 때 부푼다
  const age = time - m.born, grow = clamp(age / .5, 0, 1), k = (1 + .5 * Math.sin(Math.min(1, age / .5) * Math.PI)) * grow + .22 * Math.exp(-(time - m.puff) * 7);
  ctx.save(); ctx.translate(m.x, -m.y + .3); ctx.scale(k, k); ctx.lineWidth = .07; ctx.strokeStyle = '#2a1c18';
  ctx.fillStyle = '#f2e6cf'; ctx.beginPath(); ctx.roundRect(-.17, -.6, .34, .65, .12); ctx.fill(); ctx.stroke();
  ctx.fillStyle = '#d9694a'; ctx.beginPath(); ctx.moveTo(-.62, -.52); ctx.bezierCurveTo(-.6, -1.3, .6, -1.3, .62, -.52); ctx.quadraticCurveTo(0, -.36, -.62, -.52); ctx.fill(); ctx.stroke();
  ctx.fillStyle = '#fbeedd'; for (const [x, y, r] of [[-.28, -.74, .1], [.06, -.95, .12], [.32, -.7, .08]]) { ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.fill(); }
  ctx.restore();
}
function drawAim() {
  if ((game.phase === 'menu' || game.phase === 'play') && !game.shots) { const [x, y] = F.start, t = clock % 1.2 / 1.2; ctx.strokeStyle = '#f2edd9'; ctx.globalAlpha = 1 - t; ctx.lineWidth = .04; ctx.beginPath(); ctx.arc(x, -y, .2 + t * .8, 0, 7); ctx.stroke(); ctx.globalAlpha = 1; } // 어디서 시작하는지
  if (game.phase !== 'play' || !mouse || game.world.root) return;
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
  $('finish').disabled = game.phase !== 'play'; $('stage').classList.toggle('taking', game.phase === 'serve');
}

let before = performance.now();
function frame(now) { step(Math.min(.05, (now - before) / 1000)); before = now; requestAnimationFrame(frame); }
// 한 프레임. 시험할 때는 App.step으로 직접 부를 수 있다.
function step(dt) {
  clock += dt;
  holding(dt);
  const rush = game.phase === 'chain';
  if (freeze > 0 && !rush) freeze -= dt;
  else for (let i = 0; i < (rush ? RUSH : App.speed); i++) { game.tick(dt); if (App.botPlays && game.phase === 'play') bot.play(dt); }
  flow(dt); draw(dt); hud();
  loop('grow', game.phase === 'play' || game.phase === 'chain' ? +(game.world.tips.length > 0) : 0, dt); loop('rot', +(clock - comboAt < 2 || game.world.foods.some(f => f.spots.length && !f.full && game.world.time - f.hitTime < 1.5)) * +(game.phase === 'play' || game.phase === 'chain'), dt);
}
App.step = step;
App.boot = () => { let save = null; try { save = JSON.parse(localStorage[SAVE] || 'null'); } catch { /* 저장된 값이 깨졌으면 새로 시작 */ } if (save && !(save.day > 0 && save.levels && save.survivors > 0 && save.damage?.length === F.blocks.length)) save = null; App.start(save); requestAnimationFrame(frame); };
})();
