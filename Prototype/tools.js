// 편집 패널: 수치를 바로 바꾸고, 봇으로 성장 곡선을 재고, 원하는 날로 건너뛴다.
(() => {
const KEY = 'mold-prototype-changes-3', B = window.BALANCE, base = JSON.parse(JSON.stringify(B)), $ = id => document.getElementById(id);
// 업그레이드는 순서가 바뀌어도 되도록 id로 기억한다: upgrades.<id>.price
const slot = (o, path) => { const k = path.split('.'); let v = o; for (const key of k.slice(0, -1)) v = v === o.upgrades ? v.find(u => u.id === key) : v?.[key]; return v ? [v, k.at(-1)] : null; };
const read = (o, path) => { const s = slot(o, path); return s && s[0][s[1]]; };
let changes = {}; try { changes = JSON.parse(localStorage[KEY] || '{}'); } catch { /* 저장된 값이 깨졌으면 무시 */ }
for (const path in changes) { const s = slot(B, path); if (s && s[0][s[1]] !== undefined) s[0][s[1]] = changes[path]; else delete changes[path]; }
const lastLevel = {}; // 껐다 켜면 전에 쓰던 단계로 돌아온다
function setSkill(u, level) {
  if (App.levels[u.id]) lastLevel[u.id] = App.levels[u.id];
  App.game.setLevel(u.id, Math.max(0, Math.min(u.max, level))); App.keep(); if (App.game.phase === 'shop') App.refreshTree?.();
}
function set(path, value) {
  const s = slot(B, path); s[0][s[1]] = value;
  if (value === read(base, path)) delete changes[path]; else changes[path] = value;
  try { localStorage[KEY] = JSON.stringify(changes); } catch { /* 저장이 막힌 브라우저 */ }
  App.game.stats.recalc();
}
const el = (tag, props = {}, ...kids) => { const n = Object.assign(document.createElement(tag), props); n.append(...kids); return n; };
const button = (text, onclick) => el('button', { textContent: text, onclick });
function number(path, step) {
  const n = el('input', { type: 'number', value: read(B, path), step: step || 'any' }), mark = () => n.classList.toggle('changed', path in changes);
  n.setAttribute('aria-label', path); n.onchange = () => { if (n.value !== '' && isFinite(n.value)) set(path, +n.value); n.value = read(B, path); mark(); }; mark(); return n;
}
const field = (label, path) => el('label', { className: 'field' }, el('span', { textContent: label }), number(path));
const table = (heads, rows) => el('table', {}, el('thead', {}, el('tr', {}, ...heads.map(h => el('th', { textContent: h })))), el('tbody', {}, ...rows.map(r => el('tr', {}, ...r.map(c => el('td', {}, c instanceof Node ? c : String(c)))))));
const h = text => el('h4', { textContent: text }), p = text => el('p', { textContent: text }), bar = (...k) => el('div', { className: 'bar' }, ...k);

const RUN = { startMoisture: '시작 수분', maxMoisture: '최대 수분', drainPerSecond: '1초에 마르는 수분', drainGrowth: '마르는 속도 증가', drainAccel: '오래 버틸 때 더 빨라짐', survivors: '시작 승객 (새 게임부터)', lostPerFood: '재료 하나에 쓰러지는 승객 (구역 배율을 곱함)', menuStart: '첫날 재료 수', menuEvery: '재료가 느는 간격 (일)', menuBonus: '메뉴 보너스 (배)', perfectScale: '메뉴 전부 오염 (배)', chainBoost: '마지막 번짐 가속 (%)', chainCreep: '마지막 번짐: 닿은 음식 썩히기 (%)', chainMax: '마지막 번짐 최대 (초)' };
const FEEL = { shootLength: '사거리', pullScale: '당김 배율', grabRadius: '잡는 거리', growSpeed: '자라는 속도', wobble: '구불거림', thickness: '줄기 굵기', branchChance: '잔가지 확률', subBranchChance: '잔가지의 잔가지', maxBranchDepth: '잔가지 단계', continueMin: '더 뻗을 확률 최소', continueMax: '더 뻗을 확률 최대', continueLength: '더 뻗는 길이', infectionSpread: '감염이 퍼지는 속도', infectionCreep: '그 뒤 천천히 번지는 속도', infectionPerContact: '더 닿으면 빨라지는 양', bloomRadius: '개화 범위', bloomThreads: '개화 가닥 수', burstSpeedScale: '터질 때 속도 (배)' };

// ---------- 성장 곡선 ----------
let curve = null, running = false, days = 16, runs = 3, shots = 1.5;
const channel = new MessageChannel(); // setTimeout은 뒤에 있는 탭에서 느려진다
const pause = () => new Promise(r => { channel.port1.onmessage = r; channel.port2.postMessage(0); });
/** 그림 없이 봇이 플레이한다. until일의 아침에서 멈춘다. */
async function simulate(until, seed, rate, progress) {
  const game = new Sim.Game(B, FRIDGE, { levels: {}, seed, record: false }), bot = new Sim.Bot(game, rate), dt = 1 / 30; let mark = performance.now();
  while (game.day < until) {
    game.play();
    while (game.phase !== 'serve') { if (game.phase === 'play') bot.play(dt); game.tick(dt); if (performance.now() - mark > 40) { progress?.(game.day); await pause(); mark = performance.now(); } }
    game.openShop(); if (game.phase === 'end') break;
    bot.spend(); game.nextDay();
  }
  return game;
}
App.simulate = simulate;
App.measure = async (n = runs, max = days, rate = shots, progress) => { const all = []; for (let i = 0; i < n; i++) all.push((await simulate(max + 1, 1000 + i * 77, rate, d => progress?.(i, d))).history); return all; };
function average(all) {
  const rows = []; for (let d = 1; ; d++) { const day = all.map(x => x[d - 1]).filter(Boolean); if (!day.length) return rows; const avg = k => day.reduce((s, r) => s + r[k], 0) / day.length; rows.push({ day: d, n: day.length, infected: avg('infected'), chain: avg('chain'), seconds: avg('seconds'), zone: avg('zone'), earned: avg('earned'), survivors: all.reduce((s, x) => s + (x[d - 1]?.survivors ?? 0), 0) / all.length }); }
}
function chart(title, key, bots, mine, unit) {
  const W = 360, H = 128, L = 34, R = 8, T = 10, Bm = 20, count = Math.max(8, bots.length, mine.length), top = Math.max(1, ...bots.map(r => r[key]), ...mine.map(r => r[key])) * 1.08;
  const x = d => L + (d - 1) / (count - 1) * (W - L - R), y = v => T + (1 - v / top) * (H - T - Bm), NS = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(NS, 'svg'), add = (tag, a, text) => { const n = document.createElementNS(NS, tag); for (const k in a) n.setAttribute(k, a[k]); if (text !== undefined) n.textContent = text; svg.append(n); return n; };
  svg.setAttribute('viewBox', `0 0 ${W} ${H}`); svg.setAttribute('class', 'chart'); svg.setAttribute('role', 'img'); svg.setAttribute('aria-label', title);
  const step = [1, 2, 5, 10, 20, 25, 50, 100, 200, 500, 1000, 2000, 5000].find(s => top / s <= 4) || 10000;
  for (let v = 0; v <= top; v += step) { add('line', { x1: L, x2: W - R, y1: y(v), y2: y(v), stroke: '#383835' }); add('text', { x: L - 5, y: y(v) + 4, 'text-anchor': 'end' }, v); }
  for (let d = 1; d <= count; d += count > 12 ? 3 : 2) add('text', { x: x(d), y: H - 5, 'text-anchor': 'middle' }, d + '일');
  const path = (rows, color) => { if (rows.length > 1) add('path', { d: rows.map((r, i) => (i ? 'L' : 'M') + x(r.day).toFixed(1) + ' ' + y(r[key]).toFixed(1)).join(''), fill: 'none', stroke: color, 'stroke-width': 2, 'stroke-linejoin': 'round' }); else if (rows.length) add('circle', { cx: x(rows[0].day), cy: y(rows[0][key]), r: 4, fill: color }); };
  path(bots, '#3987e5'); path(mine, '#d95926');
  const cross = add('line', { y1: T, y2: H - Bm, stroke: '#898781', visibility: 'hidden' }), tip = $('tip');
  svg.onpointermove = e => { const box = svg.getBoundingClientRect(), d = Math.max(1, Math.min(count, Math.round(1 + ((e.clientX - box.left) / box.width * W - L) / (W - L - R) * (count - 1)))), show = r => r ? r[key].toFixed(r[key] < 10 ? 1 : 0) + unit : '-'; cross.setAttribute('x1', x(d)); cross.setAttribute('x2', x(d)); cross.setAttribute('visibility', 'visible'); tip.hidden = false; tip.textContent = `${d}일째\n봇 ${show(bots[d - 1])}` + (mine.length ? `\n나 ${show(mine[d - 1])}` : ''); tip.style.left = Math.min(innerWidth - 110, e.clientX + 12) + 'px'; tip.style.top = e.clientY - 40 + 'px'; };
  svg.onpointerleave = () => { tip.hidden = true; cross.setAttribute('visibility', 'hidden'); };
  return el('div', {}, h(title), svg);
}
async function run(status) {
  if (running) return; running = true;
  const started = performance.now(); curve = null;
  const all = await App.measure(runs, days, shots, (i, d) => status.textContent = `${i + 1}번째 플레이, ${d}일째…`);
  curve = { rows: average(all), all, time: (performance.now() - started) / 1000 }; running = false; if (current === '성장 곡선') show(current);
}

// ---------- 탭 ----------
const SPORES = { drift: '떠다니는 속도', radius: '크기', water: '직접 이은 포자의 수분', chainWater: '저절로 터진 포자의 수분', homeRange: '유도 포자가 음식을 찾는 거리', homeSpeed: '유도 포자 속도', chainRadius: '연쇄 폭발 거리', length: '터진 줄기의 길이', speed: '터지는 속도 (배)', stormCombo: '폭풍이 시작되는 연쇄', stormRest: '폭풍 쉬는 시간 (초)' };
const ROOT = { count: '한꺼번에 자라는 가닥 수', every: '가닥이 나오는 간격 (초)', speed: '자라는 속도', lane: '다발의 폭 (좁을수록 빽빽)', range: '닿는 거리', ease: '빨라지는 데 걸리는 시간 (초)', gather: '가닥이 나올 자리를 찾는 거리', bend: '모여드는 세기', turn: '마우스 쪽으로 도는 정도', bite: '파는 간격 (초)', dig: '한 가닥이 1초에 깎는 힘', surge: '가닥이 늘 때마다 세지는 양 (배)', inFood: '음식 속에서 느려지는 배수', cost: '1초에 더 드는 수분', yieldAt: '무너지기 시작하는 지점 (0~1)', rush: '무너질 때 빨라지는 배수', rot: '파인 음식이 썩는 속도 (배)', reach: '포자가 닿는 거리', shelfHp: '유리 선반의 단단함' };
const SHROOM = { every: '포자를 뿜는 간격 (초)', blast: '폭발 반지름', spores: '터질 때 나오는 포자', most: '최대 수' };
const CHAIN = { time: '연쇄가 이어지는 시간 (초)', every: '몇 연쇄마다 빨라지는지', speedMax: '최대 속도 (배)', waterEvery: '몇 연쇄마다 수분을 얻는지', water: '연쇄 수분', sweepEvery: '몇 개 썩힐 때마다 대감염인지' };
const tabs = {
  '능력'(box) {
    const all = (list, on) => { for (const u of list) setSkill(u, on ? u.max : 0); show('능력'); };
    box.append(p('시험용. 영양을 쓰지 않고 바로 켜고 끈다. 이름을 누르면 켜지고 꺼지고, −와 +로 단계를 바꾼다.'), bar(button('전부 끝까지', () => all(B.upgrades, true)), button('전부 끄기', () => all(B.upgrades, false)), button('오늘 다시 하기', () => App.setGame(App.game.save))));
    for (const theme in B.themes) {
      const list = B.upgrades.filter(u => u.theme === theme);
      box.append(el('div', { className: 'group' }, h(B.themes[theme]), button('모두 켜기', () => all(list, true)), button('모두 끄기', () => all(list, false))));
      for (const u of list) {
        const name = el('button', { className: 'name', onclick: () => { setSkill(u, App.levels[u.id] ? 0 : lastLevel[u.id] || 1); draw(); } }, el('b', { textContent: u.name }), el('span', { textContent: window.Sim.describe(u, App.levels[u.id]) })), level = el('i'), less = button('−', () => { setSkill(u, (App.levels[u.id] || 0) - 1); draw(); }), more = button('+', () => { setSkill(u, (App.levels[u.id] || 0) + 1); draw(); });
        less.setAttribute('aria-label', u.name + ' 한 단계 내리기'); more.setAttribute('aria-label', u.name + ' 한 단계 올리기');
        const row = el('div', { className: 'skill ' + theme }, name, less, level, more), draw = () => { const n = App.levels[u.id] || 0; name.lastChild.textContent = window.Sim.describe(u, n); row.classList.toggle('on', n > 0); name.setAttribute('aria-pressed', n > 0); level.textContent = `${n}/${u.max}`; less.disabled = !n; more.disabled = n >= u.max; };
        draw(); box.append(row);
      }
    }
  },
  '성장 곡선'(box) {
    const status = el('span', { textContent: running ? '재는 중…' : '' }), plain = (value, change, min, max, step) => { const n = el('input', { type: 'number', value, min, max, step }); n.onchange = () => { n.value = Math.max(min, Math.min(max, +n.value || min)); change(+n.value); }; return n; };
    box.append(h('봇으로 재기'), bar('플레이', plain(runs, v => runs = v, 1, 10, 1), '번', plain(days, v => days = v, 2, 40, 1), '일까지'), bar('1초에', plain(shots, v => shots = v, .2, 5, .1), '발', button('곡선 재기', () => run(status)), status));
    const bots = curve?.rows || [], mine = App.game.history;
    if (bots.length || mine.length) {
      const legend = el('div', { className: 'legend' }); for (const [color, name] of [['#3987e5', '봇 평균'], ['#d95926', '내 플레이']]) { const s = el('span', {}, el('i'), name); s.firstChild.style.background = color; legend.append(s); }
      box.append(legend, chart('열린 구역', 'zone', bots, mine, '개'), chart('감염시킨 음식', 'infected', bots, mine, '개'), chart('번 영양', 'earned', bots, mine, ''), chart('한 판 길이', 'seconds', bots, mine, '초'), chart('남은 승객', 'survivors', bots, mine, '명'));
    }
    if (mine.length) box.append(p(`내 발사 속도: 1초에 ${(mine.reduce((s, r) => s + (r.shots || 0), 0) / mine.reduce((s, r) => s + r.seconds, 0)).toFixed(1)}발. 봇도 이 값으로 맞추면 비교가 정확하다.`));
    if (bots.length) {
      const ends = curve.all.filter(a => a.at(-1).survivors <= 0).map(a => a.length);
      box.append(p(ends.length ? `엔딩: ${ends.join(', ')}일째 (${curve.all.length}번 중 ${ends.length}번)` : `${days}일 안에 엔딩을 보지 못함`), table(['일', '구역', '감염', '연쇄', '영양', '길이', '승객'], bots.map(r => [r.day, r.zone.toFixed(1), r.infected.toFixed(0), r.chain.toFixed(0), r.earned.toFixed(0), r.seconds.toFixed(0) + '초', r.survivors.toFixed(0)])));
    }
  },
  '건너뛰기'(box) {
    const status = p('');
    const jump = el('input', { type: 'number', value: 8, min: 1, max: 40 });
    const toggle = (label, key) => { const c = el('input', { type: 'checkbox', checked: App[key], onchange: () => App[key] = c.checked }); return el('label', { className: 'field' }, el('span', { textContent: label }), c); };
    box.append(h('원하는 날로'), p('봇이 그날까지 대신 플레이하고, 그날 아침부터 이어서 한다.'), bar(jump, '일째로', button('건너뛰기', async () => { if (running) return; running = true; const g = await simulate(+jump.value || 1, Math.random() * 1e9, shots, d => status.textContent = `${d}일째 진행 중…`); running = false; status.textContent = g.phase === 'end' ? `${g.day}일째에 이미 끝나서 그 직전으로 갈 수 없음. 더 앞 날짜를 고르세요.` : ''; if (g.phase !== 'end') App.setGame(g.save); })), status,
      h('바로 시험하기'), bar(button('처음부터', () => App.start()), button('하루 끝내기', () => { if (App.game.phase === 'play') App.game.startChain(); })),
      h('보기'), toggle('수분이 마르지 않음', 'dry'), toggle('봇이 대신 플레이', 'botPlays'), toggle('추가 연출 (빛, 숫자, 음정)', 'juice'), toggle('소리 끄기', 'mute'));
    box.querySelectorAll('input[type=checkbox]')[0].checked = !!App.game.freeze; box.querySelectorAll('input[type=checkbox]')[0].onchange = e => App.game.freeze = e.target.checked;
  },
  '수치'(box) {
    box.append(h('한 판')); for (const k in RUN) box.append(field(RUN[k], 'run.' + k));
    box.append(h('구역'), table(['이름', '칸막이', '영양', '승객', '자라기', '썩기'], B.zones.map((z, i) => [z.name, ...['hp', 'reward', 'lost', 'grow', 'infect'].map(k => number(`zones.${i}.${k}`))])));
    box.append(h('뿌리')); for (const k in ROOT) box.append(field(ROOT[k], 'root.' + k));
    box.append(h('노드 첫 가격 (위에서부터 줄마다)')); B.prices.forEach((_, i) => box.append(field(`${i + 1}줄`, 'prices.' + i))); box.append(field('한 단계마다 가격 (배)', 'priceGrowth'));
    box.append(h('버섯')); for (const k in SHROOM) box.append(field(SHROOM[k], 'mushroom.' + k));
    box.append(h('연쇄')); for (const k in CHAIN) box.append(field(CHAIN[k], 'chain.' + k));
    box.append(h('포자')); for (const k in SPORES) box.append(field(SPORES[k], 'spore.' + k));
    box.append(h('능력 한 단계의 세기')); for (const u of B.upgrades) if (u.steps) u.steps.forEach((_, i) => box.append(field(`${u.name} ${i + 1}단계 (%)`, `upgrades.${u.id}.steps.${i}`))); else box.append(field(u.name + (u.fx[2] ? ' (%)' : ''), `upgrades.${u.id}.fx.${u.fx[1] ? 1 : 2}`));
    box.append(h('균 손맛')); for (const k in FEEL) box.append(field(FEEL[k], 'mold.' + k));
    box.append(h('음식'), table(['이름', '영양', '수분'], Object.keys(B.foods).map(k => [B.foods[k].name, number(`foods.${k}.nutrition`), number(`foods.${k}.moisture`)])));
  },
  '저장'(box) {
    const text = el('textarea', { readOnly: true, value: JSON.stringify(changes, null, 1) });
    box.append(h(`바꾼 값 ${Object.keys(changes).length}개`), p('이 브라우저에 자동으로 저장된다. 아래 글을 복사해 Claude에게 붙여 넣으면 balance.js에 반영할 수 있다.'), text, bar(button('복사', () => { text.select(); document.execCommand('copy'); }), button('바꾼 값 모두 되돌리기', () => { localStorage.removeItem(KEY); location.reload(); })));
  }
};
let current = '능력';
function show(name) { current = name; $('tab').replaceChildren(); tabs[name]($('tab')); for (const b of $('tabs').children) b.classList.toggle('on', b.textContent === name); }
$('tabs').append(...Object.keys(tabs).map(name => button(name, () => show(name))));
App.boot(); show(current);
App.onChange(() => { if (current === '능력') { const at = $('tab').scrollTop; show(current); $('tab').scrollTop = at; } if (current === '성장 곡선' && App.game.phase === 'shop' && !running) show(current); });
})();
