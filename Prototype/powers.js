// 떠다니는 포자, 굵은 뿌리, 그 밖의 능력. 어떤 능력이 있는지와 세기는 balance.js의 upgrades에 있다.
(() => {
const TAU = Math.PI * 2, MAX_MOTES = 170, { World } = window.Sim;
const clamp = (v, a, b) => v < a ? a : v > b ? b : v, turnTo = (from, to) => { const t = to - from; return t - TAU * Math.round(t / TAU); };

const powers = {
  setupPowers() {
    this.motes = []; this.moteGrid = new Map(); this.root = null; this.combo = 0; this.comboTime = -9; this.stormAt = -99; this.stormCount = 0; this.view = null; this.autoWait = 0; this.mushrooms = []; this.rotted = 0;
  },
  powers(dt) {
    this.moveMotes(dt); this.growMushrooms(dt); if (this.root) this.growRoot(dt);
    const fire = this.stats.get('AutoFire', 0); // 자동 발사
    if (fire > 0 && !this.ending) { this.autoWait -= dt; if (this.autoWait <= 0) { this.autoWait = 1 / fire; this.autoShot(); } }
  },
  /** 터지거나 썩을 때마다 부른다. 잇달아 일어나면 연쇄가 쌓인다. */
  bump(x, y) {
    const C = this.balance.chain, S = this.balance.spore, on = this.liveCombo > 0;
    this.combo = on ? this.combo + 1 : 1; this.comboTime = this.time;
    if (this.time - this.stormAt > S.stormRest) this.stormCount = on ? this.stormCount + 1 : 1; // 폭풍으로 터진 것은 다음 폭풍에 세지 않는다
    if (this.combo % C.waterEvery === 0 && this.stats.get('ComboWater', 0) > 0) this.emit('gain', x, y + .5, { moisture: C.water, nutrition: 0 });
    if (this.stats.get('Storm', 0) > 0 && this.stormCount >= S.stormCombo) this.storm(x, y);
  },
  /** 지금 이어지고 있는 연쇄. 끊겼으면 0 */
  get liveCombo() { return this.time - this.comboTime < this.stats.get('ComboTime', this.balance.chain.time) ? this.combo : 0; },
  /** 연쇄 보너스: 연쇄가 이어지는 동안 줄기가 빨라지는 배수 */
  get chainSpeed() { const C = this.balance.chain, up = this.stats.get('ComboSpeed', 0); return up > 0 ? Math.min(C.speedMax, 1 + up * Math.floor(this.liveCombo / C.every)) : 1; },

  /** 포자 폭풍: 화면에 보이는 포자가 가까운 것부터 차례로 모두 터진다. */
  storm(x, y) {
    this.stormAt = this.time; this.stormCount = 0; this.emit('storm', x, y); const v = this.view;
    for (const m of this.motes) if (!m.dead && (!v || m.x > v[0] && m.x < v[2] && m.y > v[1] && m.y < v[3])) this.timers.push({ at: this.time + .15 + Math.hypot(m.x - x, m.y - y) * .035, run: () => this.pop(m, true) });
  },

  // ---------- 떠다니는 포자 ----------
  // 다 자란 줄기 끝에서 나온다. 기본은 닿으면 수분만 준다. '포자 폭발'을 찍으면 닿은 점에서 짧은 줄기가 사방으로 튄다.
  shed(tip) { if (!this.ending && this.random() < this.stats.get('SporeChance', 0)) this.addMote(tip.x, tip.y, tip.heading + this.range(-1.2, 1.2)); },
  cellWall(x, y) { const c = this.cell(x, y); return !!c && c.walls.some(w => x > w[0] - .15 && x < w[2] + .15 && y > w[1] - .15 && y < w[3] + .15); },
  addMote(x, y, angle = null) {
    if (this.motes.length >= MAX_MOTES) return;
    const a = angle ?? this.range(0, TAU), v = angle === null ? .3 : this.range(1.5, 3);
    this.motes.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, born: this.time, phase: this.random() * 9 });
  },
  release(x, y, count, spread = .2) { const turn = this.range(0, TAU); for (let i = 0; i < count; i++) { const a = turn + i / count * TAU; const px = x + Math.cos(a) * spread, py = y + Math.sin(a) * spread; this.cellWall(px, py) ? this.addMote(x, y, a) : this.addMote(px, py, a); } },
  moveMotes(dt) {
    const S = this.balance.spore, r = S.radius + .15;
    this.motes = this.motes.filter(m => !m.dead);
    this.moteGrid.clear();
    const home = this.stats.get('SporeHoming', 0) > 0;
    for (const m of this.motes) {
      if (home && this.time - m.born > S.homeWait && this.flyHome(m, dt)) continue;
      m.vx += (Math.cos(this.time * .7 + m.phase * 5) * S.drift - m.vx) * Math.min(1, dt * 1.6); m.vy += (Math.sin(this.time * .9 + m.phase * 3) * S.drift - m.vy) * Math.min(1, dt * 1.6);
      const v = Math.hypot(m.vx, m.vy), step = v * dt;
      if (step > 1e-6) { const hit = this.findWall(m.x, m.y, m.vx / v, m.vy / v, step + .1); if (hit) { if (hit.nx) m.vx = Math.abs(m.vx) * hit.nx; else m.vy = Math.abs(m.vy) * hit.ny; } else { m.x += m.vx * dt; m.y += m.vy * dt; } }
      for (let i = Math.floor(m.x - r); i <= Math.floor(m.x + r); i++) for (let j = Math.floor(m.y - r); j <= Math.floor(m.y + r); j++) { const key = i * 4096 + j, list = this.moteGrid.get(key); list ? list.push(m) : this.moteGrid.set(key, [m]); }
    }
  },
  /** 유도 포자: 가까운 음식으로 날아가 닿으면 폭발한다. 터졌으면 true. */
  flyHome(m, dt) {
    const S = this.balance.spore;
    if (!(m.look > this.time)) {
      m.look = this.time + .4; m.goal = null; let near = S.homeRange;
      for (const f of this.foods) { if (f.full || f.gone || f.shell > 0 || Math.abs(f.x - m.x) > near + f.radius || Math.abs(f.y - m.y) > near + f.radius) continue; const c = f.closest(m.x, m.y), d = Math.hypot(c[0] - m.x, c[1] - m.y); if (d < near && !this.blocked(m.x, m.y, c[0], c[1])) { near = d; m.goal = f; } }
    }
    const f = m.goal; if (!f || f.full || f.gone) return false;
    const c = f.closest(m.x, m.y), dx = c[0] - m.x, dy = c[1] - m.y, d = Math.hypot(dx, dy);
    if (d < .25) { this.infect(f, c[0], c[1]); this.pop(m, true); return true; }
    const k = Math.min(1, dt * 5); m.vx += (dx / d * S.homeSpeed - m.vx) * k; m.vy += (dy / d * S.homeSpeed - m.vy) * k; return false;
  },
  /** 자라는 끝이 포자에 닿았는지. 폭발로 뻗은 줄기는 '연쇄 폭발'이 있어야 다른 포자를 터뜨린다. */
  touchMotes(x, y, chained = false) { if (chained && this.stats.get('SporeChain', 0) <= 0) return; const list = this.moteGrid.get(Math.floor(x) * 4096 + Math.floor(y)); if (list) for (const m of list) if (!m.dead && this.time - m.born > .2 && Math.hypot(m.x - x, m.y - y) < this.balance.spore.radius + .12) this.pop(m, chained); },
  /** chained: 직접 이은 것이 아니라 터진 줄기나 폭풍이 터뜨린 포자. 수분을 조금만 준다. */
  pop(m, chained = false) {
    if (m.dead) return;
    m.dead = true; const S = this.balance.spore, { x, y } = m, ways = this.stats.get('SporeBurst', 0) > 0 ? S.ways[Math.min(S.ways.length - 1, Math.round(this.stats.get('SporeWays', 0)))] : 0;
    this.bump(x, y); this.addNode(x, y, 0, true);
    this.emit('gain', x, y, { moisture: this.stats.get('SporeWater', chained ? S.chainWater : S.water), nutrition: 0, quiet: chained });
    const turn = this.range(0, TAU), length = this.stats.get('SporeLength', S.length);
    for (let i = 0; i < ways; i++) { const tip = this.addTip(x, y, turn + (i + this.range(-.2, .2)) * TAU / ways, length * this.range(.75, 1.15), 1, 0, null); if (tip) { tip.speed = S.speed; tip.spore = true; } }
    if (ways && this.stats.get('SporeChain', 0) > 0) for (const o of this.motes) if (!o.dead && Math.hypot(o.x - x, o.y - y) < S.chainRadius && !this.blocked(x, y, o.x, o.y)) this.timers.push({ at: this.time + .1, run: () => this.pop(o, true) });
    this.emit('pop', x, y, m, ways, this.combo);
  },
  /** 수분이 다 마른 순간. */
  lastSpores() { this.ending = true; this.endRoot(); },

  // ---------- 버섯: 다 썩은 음식 위에서 자라 포자를 뿜는다 ----------
  growMushrooms(dt) {
    if (this.ending || !this.mushrooms.length) return; const M = this.balance.mushroom, rate = this.stats.get('MushroomSpores', 1) / M.every;
    for (const s of this.mushrooms) { if (this.time - s.born < 1) continue; s.load += rate * dt; if (s.load >= 1) { s.load--; s.puff = this.time; this.release(s.x, s.y, 1, .3); this.emit('spit', s.x, s.y); } }
  },
  touchMushrooms(x, y) {
    if (!this.mushrooms.length || this.stats.get('MushroomBlast', 0) <= 0) return; const M = this.balance.mushroom;
    const s = this.mushrooms.find(s => this.time - s.born > M.ripe && Math.hypot(s.x - x, s.y - y) < .7); if (!s) return;
    this.mushrooms = this.mushrooms.filter(o => o !== s); this.bump(s.x, s.y);
    this.timers.push({ at: this.time + .05, run: () => { this.explode(s.x, s.y, M.blast, M.threads, 0); this.release(s.x, s.y, M.spores, .4); this.emit('blast', s.x, s.y, null, M.blast); } });
  },

  // ---------- 음식이 다 썩었을 때 ----------
  onRotten(f) {
    this.bump(f.x, f.y);
    const C = this.balance.chain; // 대감염으로 썩은 음식은 다음 대감염에 세지 않는다
    if (!f.swept && this.stats.get('Sweep', 0) > 0 && ++this.rotted >= C.sweepEvery) {
      this.rotted = 0; const sick = this.foods.filter(o => !o.full && !o.gone && o.spots.length); this.emit('sweep', f.x, f.y, null, sick.length);
      for (const o of sick) { o.swept = true; this.timers.push({ at: this.time + .15 + Math.hypot(o.x - f.x, o.y - f.y) * .04, run: () => this.finish(o) }); }
    }
    if (this.mushrooms.length < this.balance.mushroom.most && this.random() < this.stats.get('MushroomChance', 0)) { const top = f.y + f.hh; this.mushrooms.push({ x: f.x, y: top + .3, born: this.time, load: 0, food: f, puff: -9 }); this.emit('mushroom', f.x, top); }
    const count = Math.round(this.stats.get('FoodSpores', 0)); if (count > 0) this.release(f.x, f.y, count, f.radius * .6);
    const range = this.stats.get('Contagion', 0); // 옮는 곰팡이
    if (range > 0) this.timers.push({ at: this.time + .35, run: () => { for (const o of this.foods) if (!o.full && !o.gone && Math.abs(o.x - f.x) < f.radius + o.radius + range && Math.abs(o.y - f.y) < f.radius + o.radius + range) { const c = o.closest(f.x, f.y), e = f.closest(...c); if (Math.hypot(c[0] - e[0], c[1] - e[1]) <= range && !this.blocked(e[0], e[1], c[0], c[1])) for (let i = 0; i < 3; i++) this.infect(o, c[0], clamp(c[1] + this.range(-1, 1), o.y - o.hh, o.y + o.hh)); } } });
  },
  /** 껍질을 깎는다. 깨지면 true. */
  crack(f, amount, x, y) { if (!(f.shell > 0)) return true; f.shell -= amount; f.hitTime = this.time; this.emit('crack', x, y, f); if (f.shell > 0) return false; f.shell = 0; this.emit('shell', f.x, f.y, f); return true; },

  // ---------- 줄기 능력 ----------
  autoShot() {
    const length = this.stats.get('ShootLength', this.m.shootLength), nodes = this.nodes.slice(-14); for (let i = 0; i < 26; i++) nodes.push(this.nodes[Math.floor(this.random() * this.nodes.length)]);
    let best = null, near = Infinity;
    for (const n of nodes) {
      for (const m of this.motes) { const d = Math.hypot(m.x - n.x, m.y - n.y) - .5; if (!m.dead && d < length && d < near && !this.blocked(n.x, n.y, m.x, m.y)) { near = d; best = [n, m.x, m.y]; } }
      for (const f of this.foods) { if (f.full || f.shell > 0 || Math.abs(f.x - n.x) > length + f.radius || Math.abs(f.y - n.y) > length + f.radius) continue; const c = f.closest(n.x, n.y), d = Math.hypot(c[0] - n.x, c[1] - n.y) + f.contacts * .4; if (d > .01 && d < near && !this.blocked(n.x, n.y, c[0], c[1])) { near = d; best = [n, ...c]; } }
    }
    if (best) this.shoot(best[0].x, best[0].y, Math.atan2(best[2] - best[0].y, best[1] - best[0].x), length, true);
  },
  /** 지름길: 뚫어 둔 구멍을 따라 가장 깊은 구역까지 줄기가 뻗는다. */
  shortcut() {
    if (this.stats.get('Shortcut', 0) <= 0 || !this.open) return;
    const f = this.fridge, gone = f.blocks.filter((b, i) => b.zone <= this.open && !this.blocks.some(o => o.i === i)), gates = [...f.holes.map(([x, y]) => [x, y, .2]), ...gone.map(b => [(b.box[0] + b.box[2]) / 2, b.box[3], .9])].filter(g => g[1] > f.zones[this.open].top - .1);
    let [x, y] = f.start; const path = [];
    for (const level of [...new Set(gates.map(g => g[1]))].sort((a, b) => b - a)) { const g = gates.filter(g => g[1] === level).sort((a, b) => Math.abs(a[0] - x) - Math.abs(b[0] - x))[0]; path.push([g[0], level + .5], [g[0], level - g[2] - .5]); x = g[0]; }
    const tip = path.length && this.addTip(...f.start, -Math.PI / 2, Infinity, 0, 9, null); if (tip) { tip.path = path; tip.speed = 5; }
  },
  follow(tip) {
    const [px, py] = tip.path[0], dx = px - tip.x, dy = py - tip.y, d = Math.hypot(dx, dy), step = Math.min(.15, d), ux = d ? dx / d : 0, uy = d ? dy / d : 0, x = tip.x + ux * step, y = tip.y + uy * step;
    this.touchFoods(tip, ux, uy, step); this.touchMotes(x, y);
    if (this.record) { this.remember(x, y); this.segments.push([tip.x, tip.y, x, y, 0, 3, this.time]); }
    tip.x = x; tip.y = y; tip.budget -= Math.max(step, .02); if (d - step < .01) { tip.path.shift(); this.addNode(x, y, 0, true); }
    if (!tip.path.length) { tip.left = .1; return false; }
    return true;
  },
  /** 벽 타기: 벽을 따라 미끄러지다가 벽이 끊기면 그쪽으로 꺾어 들어간다. */
  slideOff(tip) { const s = tip.slide; tip.drift = 0; if (this.findWall(tip.x, tip.y, -s.nx, -s.ny, .2)) return; tip.x += Math.cos(tip.heading) * .12; tip.y += Math.sin(tip.heading) * .12; tip.heading = Math.atan2(-s.ny, -s.nx); tip.slide = null; tip.left += 1; },
  slideOn(tip, wall, dx, dy) { if ((tip.turns = (tip.turns || 0) + 1) > 10) return false; let tx = -wall.ny, ty = wall.nx; const along = tx * dx + ty * dy; if (Math.abs(along) < .05 ? this.random() < .5 : along < 0) { tx = -tx; ty = -ty; } tip.heading = Math.atan2(ty, tx); tip.slide = wall; tip.drift = 0; return tip.left > .01; },

  // ---------- 굵은 뿌리 ----------
  // 따로 생긴 모양이 아니라 평소 줄기가 빽빽하게 몰려 자라는 것이다. 누르고 있으면 둘레의 균사에서 가닥이 하나씩 천천히 나와
  // 마우스가 있는 '방향'으로 몰려간다. 평소 줄기는 벽에서 꺾이지만 이건 꺾이지 않고 곧게 밀고 들어간다. 멀리 가지 않고, 떼면 그 자리에서 멈춘다.
  /** (x, y)가 막히지 않고 보이는 가장 가까운 균사에서 시작한다. */
  startRoot(x, y) {
    if (this.stats.get('RootOn', 0) <= 0) return;
    this.endRoot(); const cost = (ax, ay) => Math.hypot(ax - x, ay - y) + (this.blocked(ax, ay, x, y) ? 6 : 0); let best = Infinity, from = null;
    for (const n of this.nodes) { if (Math.hypot(n.x - x, n.y - y) >= best) continue; const c = cost(n.x, n.y); if (c < best) { best = c; from = [n.x, n.y]; } }
    const near = this.grab(x, y, 1.5); if (near && cost(...near) < best - .3) from = near.slice(0, 2);
    const angle = Math.hypot(x - from[0], y - from[1]) < .3 ? -Math.PI / 2 : Math.atan2(y - from[1], x - from[0]);
    this.root = { from, head: { x: from[0], y: from[1], heading: angle }, angle, aim: [x, y], tips: [], wait: 0, pierced: 0, hit: new Map(), trail: [from], absorbed: 0, bite: 0, bites: 0, busy: false, give: 0, time: 0 };
    this.emit('root', ...from);
  },
  aimRoot(x, y) { if (this.root) this.root.aim = [x, y]; },
  growRoot(dt) {
    const root = this.root, R = this.balance.root, size = 1 + this.stats.get('RootSize', 0), ax = root.aim[0] - root.from[0], ay = root.aim[1] - root.from[1]; root.time += dt;
    if (Math.hypot(ax, ay) > .4) root.angle += clamp(turnTo(root.angle, Math.atan2(ay, ax)), -R.turn * dt, R.turn * dt); // 방향만 쓴다
    const most = Math.round(this.stats.get('RootCount', R.count)); root.wait -= dt;
    if (root.tips.length < most && root.wait <= 0) { root.wait = R.every * this.range(.7, 1.3) * R.count / most; root.tips.push(this.rootTip(root)); }
    const pace = R.speed * this.stats.get('RootRange', R.range) / R.range * Math.min(1, .3 + root.time / R.ease * .7) * dt;
    for (const t of root.tips) {
      if (t.press) { if (this.rootHolds(t.press)) { this.sink(t, dt, size); continue; } t.press = null; t.food = this.foodAt(t.x, t.y); } // 막고 있던 것이 사라지면 다시 나아간다
      for (t.budget += pace * t.speed * (t.food && !t.food.full ? R.inFood : 1); t.budget > 0 && !t.press && !t.dead;) this.rootStep(root, t, size);
    }
    for (const t of root.tips) if (t.dead) this.rootNode(root, t); root.tips = root.tips.filter(t => !t.dead);
    this.rootBite(root, dt, size);
  },
  /** 둘레에 이미 자란 균사 가운데 한 곳에서 새 가닥을 낸다. */
  rootTip(root) {
    const R = this.balance.root, [ox, oy] = root.from; let spot = root.from;
    for (let i = 0; i < 14; i++) {
      const cell = this.grabGrid.get(Math.floor(ox + this.range(-R.gather, R.gather)) * 4096 + Math.floor(oy + this.range(-R.gather, R.gather))); if (!cell) continue;
      const list = [...cell.values()], p = list[Math.floor(this.random() * list.length)]; if (Math.hypot(p[0] - ox, p[1] - oy) < R.gather && !this.blocked(ox, oy, ...p)) { spot = p; break; }
    }
    const range = this.stats.get('RootRange', R.range);
    return { x: spot[0], y: spot[1], sx: spot[0], sy: spot[1], heading: root.angle + this.range(-.9, .9), drift: 0, lane: this.range(-1, 1) * R.lane * Math.min(2.2, Math.sqrt(this.stats.get('RootCount', R.count) / R.count)), left: range * this.range(.55, 1), speed: this.range(.75, 1.25), budget: 0, depth: 0, generation: 9, life: this.range(1.2, 2.6), food: this.foodAt(...spot), lastFood: null, press: null, dead: false };
  },
  /** 앞을 막은 것. solid는 뚫을 수 없는 벽 */
  rootWall(t, dx, dy, length, size) {
    const wall = this.findWall(t.x, t.y, dx, dy, length); if (wall) return wall.block ? { block: wall.block } : size > 1 && wall.wall ? { wall: wall.wall } : { solid: true };
    const food = this.foodAt(t.x + dx * length, t.y + dy * length); return food && food.shell > 0 ? { shell: food } : null;
  },
  rootHolds(p) { return p.block ? this.hpOf(p.block) > 0 : p.shell ? p.shell.shell > 0 : p.wall ? this.walls.includes(p.wall) : true; },
  /** 얼마나 닳았는지 0~1 */
  rootWorn({ block, shell, wall }) { return block ? this.damage[block.i] / this.balance.zones[block.zone].hp : shell ? 1 - shell.shell / shell.def.shell : wall ? (wall.hurt || 0) / this.balance.root.shelfHp : 0; },
  /** 평소 줄기와 같은 걸음. 다른 점은 다발의 가운데 선으로 모여드는 것뿐이다. */
  rootStep(root, t, size) {
    const m = this.m, R = this.balance.root, step = Math.min(this.range(m.stepMin, m.stepMax), Math.max(.02, t.left)), cx = Math.cos(root.angle), cy = Math.sin(root.angle), rx = t.x - root.from[0], ry = t.y - root.from[1], along = rx * cx + ry * cy, side = ry * cx - rx * cy;
    const want = root.angle + clamp((t.lane - side) * 1.3, -1, 1); t.heading += clamp(turnTo(t.heading, want), -R.bend * step, R.bend * step); t.drift = t.drift * .75 + this.range(-m.wobble, m.wobble);
    const a = t.heading + t.drift, dx = Math.cos(a), dy = Math.sin(a), stop = this.rootWall(t, dx, dy, step, size); t.budget -= step;
    if (stop) { // 부딪힌 방향 그대로 파고든다
      const box = stop.block?.box || stop.wall; let deep = stop.shell ? stop.shell.radius : 0; if (box) while (deep < 1.6) { const px = t.x + dx * (deep + .1), py = t.y + dy * (deep + .1); if (deep > .15 && (px < box[0] || px > box[2] || py < box[1] || py > box[3])) break; deep += .05; }
      t.press = stop; t.into = { x: t.x, y: t.y, dx, dy, deep, at: 0 }; return;
    }
    const x = t.x + dx * step, y = t.y + dy * step; this.touchFoods(t, dx, dy, step); this.rootMove(t, x, y, size);
    t.left -= step; if (t.left <= .02 || along > this.stats.get('RootRange', R.range)) { t.dead = true; return; }
    const count = this.tips.length; this.tryBranch(t); for (let i = count; i < this.tips.length; i++) this.tips[i].rootTwig = true;
  },
  rootMove(t, x, y, size, inside = false) {
    if (this.record) { if (!inside) this.remember(x, y); this.segments.push([t.x, t.y, x, y, 0, Math.max(1, Math.round(this.stats.get('Thickness', this.m.thickness))) + size - 1, this.time]); }
    t.x = x; t.y = y; this.touchMushrooms(x, y);
  },
  /** 막힌 가닥은 꺾이지 않고, 깎인 깊이만큼 곧게 박혀 들어간다. 지치면 멎고 뒤에서 새 가닥이 온다. */
  sink(t, dt, size) {
    if ((t.life -= dt) <= 0) { t.dead = true; return; }
    const i = t.into, goal = i.deep * Math.min(1, this.rootWorn(t.press)) * .92, step = Math.min(goal - i.at, this.balance.root.speed * 1.5 * dt); if (step < .02) return;
    i.at += step; const sway = Math.sin(i.at * 14 + t.lane * 9) * .035; this.rootMove(t, i.x + i.dx * i.at - i.dy * sway, i.y + i.dy * i.at + i.dx * sway, size, true);
  },
  rootBite(root, dt, size) {
    const R = this.balance.root; let front = -Infinity; const cx = Math.cos(root.angle), cy = Math.sin(root.angle);
    for (const t of root.tips) { const d = t.x * cx + t.y * cy; if (d > front) { front = d; root.head = { x: t.x, y: t.y, heading: root.angle }; } }
    if (root.tips.length) for (const m of this.motes) if (!m.dead && root.tips.some(t => Math.hypot(m.x - t.x, m.y - t.y) < this.balance.spore.radius + R.reach * size)) { this.pop(m); root.absorbed++; const back = this.stats.get('RootAbsorb', 0); if (back > 0) this.emit('gain', m.x, m.y, { moisture: back, nutrition: 0 }); }
    if ((root.bite += dt) < R.bite) return; const time = root.bite; root.bite = 0;
    const groups = new Map(), inside = root.tips.filter(t => t.food && !t.food.full && !(t.food.shell > 0)); // 같은 곳을 미는 가닥이 많을수록 세다
    for (const t of root.tips) if (t.press && !t.press.solid && this.rootHolds(t.press)) { const key = t.press.shell || t.press.block || t.press.wall; if (!groups.has(key)) groups.set(key, []); groups.get(key).push(t); }
    root.busy = groups.size > 0; if (!root.busy) root.give = 0; if (root.busy || inside.length) root.bites++;
    for (const list of groups.values()) this.bore(root, list, time * list.length * (1 + R.surge * (this.stats.get('RootCount', R.count) - R.count)), size);
    for (let i = 0; i < inside.length; i += 5) { const t = inside[Math.floor(this.random() * inside.length)]; this.gnaw(root, t.food, t.x, t.y, size); } // 가닥이 많으면 음식도 여러 군데를 판다
  },
  /** 막힌 곳을 판다. 처음엔 꾸준히, 어느 만큼 약해지면 버티지 못하고 빠르게 무너진다. */
  bore(root, list, time, size) {
    const R = this.balance.root, { block, wall, shell } = list[0].press, worn = this.rootWorn(list[0].press);
    const give = root.give = clamp((worn - R.yieldAt) / (1 - R.yieldAt), 0, 1), power = R.dig * time * size * (1 + (R.rush - 1) * give), t = list[Math.floor(this.random() * list.length)], x = t.x + Math.cos(root.angle) * .1, y = t.y + Math.sin(root.angle) * .1;
    this.emit('gnaw', x, y, shell || null, give);
    if (block) this.dig(block, power, x, y); else if (shell) this.crack(shell, power, x, y);
    else { wall.hurt = (wall.hurt || 0) + power; this.emit('crack', x, y, null); if (wall.hurt > R.shelfHp && this.walls.includes(wall)) this.cutShelf(wall, x); }
  },
  /** 음식을 조금 파먹는다. 파인 자리는 속부터 빨리 썩는다. */
  gnaw(root, f, x, y, size) {
    const R = this.balance.root; if (f.full) return;
    if (!root.hit.has(f)) { root.hit.set(f, 1); root.pierced++; f.pierced = Math.max(f.pierced, R.rot * (1 + this.stats.get('RootStreak', 0) * (root.pierced - 1))); this.emit('pierce', x, y, f, root.pierced); }
    this.emit('gnaw', x, y, f, 0); this.infect(f, x, y); const s = f.spots.at(-1); if (s) { s.target = Math.max(s.target, f.def.rMin * size); s.r = Math.max(s.r, .22 * size); }
  },
  rootNode(root, t) { if (t.press) { t.x = t.into.x; t.y = t.into.y; } /* 벽 속에서는 다시 쏠 수 없다 */ if (Math.hypot(t.x - t.sx, t.y - t.sy) < .5) return; const far = root.trail.every(p => Math.hypot(p[0] - t.x, p[1] - t.y) > .6); this.addNode(t.x, t.y, 9, far); if (far) root.trail.push([t.x, t.y]); },
  cutShelf(wall, x) {
    const half = this.balance.root.shelfCut / 2, parts = [[wall[0], wall[1], x - half, wall[3]], [x + half, wall[1], wall[2], wall[3]]].filter(p => p[2] - p[0] > .1);
    this.walls = this.walls.filter(w => w !== wall).concat(parts); this.buildGrid(); this.emit('shelf', x, wall[3]);
  },
  endRoot() {
    const root = this.root; if (!root) return; this.root = null; for (const t of root.tips) this.rootNode(root, t); this.tips = this.tips.filter(t => !t.rootTwig); // 떼면 바로 멈춘다
    const thorns = this.stats.get('RootThorn', 0); if (thorns > 0) for (const [x, y] of root.trail) for (const s of [-1, 1]) { const tip = this.addTip(x, y, root.angle + s * this.range(.6, 1.5), this.balance.root.thornLength * thorns * this.range(.5, 1), 1, 0, null); if (tip) tip.speed = 2; }
    const S = this.balance.spore, main = root.head;
    if (this.stats.get('RootBlast', 0) > 0) root.trail.forEach(([x, y], i) => { if (i % 2 === 0) this.timers.push({ at: this.time + i * .02, run: () => { this.explode(x, y, this.stats.get('RootBlast', 0), 5, this.balance.dig.spore); this.emit('blast', x, y, null, this.stats.get('RootBlast', 0)); } }); });
    if (this.stats.get('SporeCannon', 0) > 0 && root.absorbed) this.spores.push({ x: main.x, y: main.y, dx: Math.cos(main.heading), dy: Math.sin(main.heading), left: S.cannonRange, from: this.foodAt(main.x, main.y), radius: Math.min(4, 1.2 + root.absorbed * .2 * this.stats.get('SporeCannon', 0)), power: this.balance.dig.cannon * root.absorbed });
  }
};
Object.defineProperties(World.prototype, Object.getOwnPropertyDescriptors(powers)); // get이 있어서 Object.assign으로는 옮길 수 없다
})();
