// 균사, 감염, 포자, 판 흐름의 규칙. 화면과 분리되어 있어서 봇이 그림 없이 빠르게 돌릴 수 있다.
// 성장 규칙은 Unity의 KTH_MyceliumNetwork, KTH_Food, KTH_FoodManager, KTH_MoldBurst를 그대로 옮긴 것이다.
(() => {
const TAU = Math.PI * 2, DEG = Math.PI / 180, CELL = 2, SAMPLE = 16, MAX_SPOTS = 16, MAX_TIPS = 800, MAX_TWIGS = 450;
const clamp = (v, a, b) => v < a ? a : v > b ? b : v;

function makeRandom(seed) { // mulberry32
  let a = seed >>> 0;
  return () => { a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
}

const total = (u, level) => u.steps.slice(0, level).reduce((a, b) => a + b, 0);
/** 노드 설명. 단계마다 세기가 다르면 다음에 찍을 단계의 값과 합계를 보여 준다. */
function describe(u, level = 0) {
  if (!u.steps) return u.desc;
  const now = total(u, level), full = level >= u.steps.length;
  return u.desc.replace('{n}', full ? now : u.steps[level]) + (full || !level ? '' : ` (합계 ${now}% → ${now + u.steps[level]}%)`);
}
class Stats {
  constructor(balance, levels) { this.balance = balance; this.levels = levels; this.extra = {}; this.recalc(); }
  recalc() {
    this.add = {}; this.percent = {};
    for (const u of this.balance.upgrades) {
      const level = this.levels[u.id] || 0;
      if (level) for (const [stat, add, percent] of [u.fx, ...(u.more || [])]) { this.add[stat] = (this.add[stat] || 0) + add * level; this.percent[stat] = (this.percent[stat] || 0) + percent * level; }
      if (level && u.steps) this.percent[u.fx[0]] = (this.percent[u.fx[0]] || 0) + total(u, level);
    }
  }
  get(stat, base) { return Math.max(0, (base + (this.add[stat] || 0)) * (1 + ((this.percent[stat] || 0) + (this.extra[stat] || 0)) / 100)); }
}

// ---------- 음식 ----------
class Food {
  constructor(type, def, x, y) {
    this.type = type; this.def = def; this.x = x; this.y = y;
    this.circle = def.shape === 'circle'; this.hw = def.w / 2; this.hh = this.circle ? this.hw : def.h / 2;
    this.poly = def.shape === 'triangle' ? [[-this.hw, -this.hh], [this.hw, -this.hh], [0, this.hh]] : null; // 시계 반대 방향
    this.radius = Math.max(this.hw, this.hh);
    this.spots = []; this.contacts = 0; this.ratio = 0; this.full = false; this.version = 0; this.hitTime = -9; this.fullTime = -9; this.shell = def.shell || 0; this.pierced = 0;
    this.healthy = [];
    for (let j = 0; j < SAMPLE; j++) for (let i = 0; i < SAMPLE; i++) {
      const px = ((i + .5) / SAMPLE * 2 - 1) * this.hw, py = ((j + .5) / SAMPLE * 2 - 1) * this.hh;
      if (this.contains(x + px, y + py)) this.healthy.push(px, py);
    }
    this.samples = this.healthy.length / 2;
  }
  contains(px, py) {
    const dx = px - this.x, dy = py - this.y;
    if (this.poly) return this.edges((ax, ay, bx, by) => (bx - ax) * (dy - ay) - (by - ay) * (dx - ax) < -1e-9) === false;
    return this.circle ? dx * dx + dy * dy <= this.hw * this.hw : Math.abs(dx) <= this.hw && Math.abs(dy) <= this.hh;
  }
  /** 세모의 변을 차례로 넘긴다. 하나라도 true면 멈추고 true. */
  edges(check) { const p = this.poly; for (let i = 0; i < p.length; i++) { const a = p[i], b = p[(i + 1) % p.length]; if (check(a[0], a[1], b[0], b[1])) return true; } return false; }
  closest(px, py) {
    const dx = px - this.x, dy = py - this.y;
    if (this.poly) {
      if (this.contains(px, py)) return [px, py];
      let best = Infinity, found = null;
      this.edges((ax, ay, bx, by) => { const lx = bx - ax, ly = by - ay, t = clamp(((dx - ax) * lx + (dy - ay) * ly) / (lx * lx + ly * ly), 0, 1), cx = ax + lx * t, cy = ay + ly * t, d = (cx - dx) ** 2 + (cy - dy) ** 2; if (d < best) { best = d; found = [this.x + cx, this.y + cy]; } });
      return found;
    }
    if (!this.circle) return [this.x + clamp(dx, -this.hw, this.hw), this.y + clamp(dy, -this.hh, this.hh)];
    const d = Math.hypot(dx, dy);
    return d <= this.hw ? [px, py] : [this.x + dx / d * this.hw, this.y + dy / d * this.hw];
  }
  distance(px, py) { const c = this.closest(px, py); return Math.hypot(c[0] - px, c[1] - py); }
  /** 선이 닿는 거리. 안쪽에서 출발하면 0, 안 닿으면 -1. */
  ray(ox, oy, dx, dy, length) {
    if (this.contains(ox, oy)) return 0;
    if (this.poly) {
      let near = Infinity; const x = ox - this.x, y = oy - this.y;
      this.edges((ax, ay, bx, by) => { const lx = bx - ax, ly = by - ay, k = dx * ly - dy * lx; if (Math.abs(k) < 1e-9) return; const t = ((ax - x) * ly - (ay - y) * lx) / k, s = ((ax - x) * dy - (ay - y) * dx) / k; if (t >= 0 && s >= 0 && s <= 1) near = Math.min(near, t); });
      return near <= length ? near : -1;
    }
    if (!this.circle) { const hit = rayBox(ox, oy, dx, dy, this.x - this.hw, this.y - this.hh, this.x + this.hw, this.y + this.hh); return hit && hit.t <= length ? hit.t : -1; }
    const fx = ox - this.x, fy = oy - this.y, b = fx * dx + fy * dy, q = b * b - (fx * fx + fy * fy - this.hw * this.hw);
    if (q < 0) return -1;
    const t = -b - Math.sqrt(q);
    return t >= 0 && t <= length ? t : -1;
  }
}

function rayBox(ox, oy, dx, dy, x0, y0, x1, y1) {
  let near = -Infinity, far = Infinity, nx = 0, ny = 0;
  if (Math.abs(dx) < 1e-9) { if (ox < x0 || ox > x1) return null; }
  else { let a = (x0 - ox) / dx, b = (x1 - ox) / dx, s = -1; if (a > b) { [a, b] = [b, a]; s = 1; } if (a > near) { near = a; nx = s; ny = 0; } far = Math.min(far, b); }
  if (Math.abs(dy) < 1e-9) { if (oy < y0 || oy > y1) return null; }
  else { let a = (y0 - oy) / dy, b = (y1 - oy) / dy, s = -1; if (a > b) { [a, b] = [b, a]; s = 1; } if (a > near) { near = a; nx = 0; ny = s; } far = Math.min(far, b); }
  return near > far || near < 0 ? null : { t: near, nx, ny };
}

// ---------- 냉장고 한 칸의 하루 ----------
class World {
  constructor(balance, fridge, stats, random, emit, damage) {
    Object.assign(this, { balance, m: balance.mold, fridge, stats, random, emit });
    this.time = 0; this.tips = []; this.ends = []; this.nodes = []; this.spores = []; this.timers = [];
    this.segments = []; // 아직 그리지 않은 선: [x0, y0, x1, y1, 깊이, 굵기, 태어난 시각]. 화면이 그린 뒤 비운다
    this.record = true; // 봇만 돌릴 때는 끈다
    this.grabGrid = new Map(); // 가지 위의 잡을 수 있는 점. 1/8칸마다 하나만 둔다
    this.foods = fridge.foods.map(([type, x, floor, zone]) => { const def = balance.foods[type], f = new Food(type, def, x, floor + (def.shape === 'circle' ? def.w : def.h) / 2); f.zone = zone; return f; });
    // 칸막이 조각. 준 피해(damage)는 Game이 들고 있어서 다음 날에도 남는다
    this.damage = damage; this.blocks = fridge.blocks.map((b, i) => ({ box: b.box, zone: b.zone, i, hitTime: -9 })).filter(b => this.hpOf(b) > 0);
    this.walls = [...fridge.walls, ...this.blocks.map(b => Object.assign(b.box.slice(), { block: b }))];
    this.open = 0; while (this.open < balance.zones.length - 1 && fridge.blocks.some((b, i) => b.zone === this.open + 1 && !this.blocks.some(o => o.i === i))) this.open++;
    this.buildGrid();
    this.addNode(...fridge.start, 0); this.setupPowers();
  }
  range(a, b) { return a + (b - a) * this.random(); }

  buildGrid() {
    this.grid = new Map();
    const put = (list, item, x0, y0, x1, y1) => {
      for (let i = Math.floor((x0 - .6) / CELL); i <= Math.floor((x1 + .6) / CELL); i++) for (let j = Math.floor((y0 - .6) / CELL); j <= Math.floor((y1 + .6) / CELL); j++) {
        const key = i * 4096 + j; let cell = this.grid.get(key);
        if (!cell) this.grid.set(key, cell = { walls: [], foods: [] });
        cell[list].push(item);
      }
    };
    for (const w of this.walls) put('walls', w, ...w);
    for (const f of this.foods) put('foods', f, f.x - f.hw, f.y - f.hh, f.x + f.hw, f.y + f.hh);
  }
  cell(x, y) { return this.grid.get(Math.floor(x / CELL) * 4096 + Math.floor(y / CELL)); }

  /** 벽이나 냉장고 테두리에 막히는지. 막히면 {x, y, nx, ny}, 아니면 null. */
  findWall(ox, oy, dx, dy, length) {
    const gap = this.m.wallGap, f = this.fridge; let best = length + gap, hit = null;
    // 짧은 선은 가까운 벽만, 긴 선은 모두 검사한다.
    const walls = length < .55 ? (this.cell(ox, oy) || { walls: [] }).walls : this.walls;
    for (const w of walls) { const h = rayBox(ox, oy, dx, dy, w[0], w[1], w[2], w[3]); if (h && h.t < best) { best = h.t; hit = h; h.block = w.block; h.wall = w; } }
    const bx = dx > 0 ? (f.x + f.w / 2 - ox) / dx : dx < 0 ? (f.x - f.w / 2 - ox) / dx : Infinity, by = dy > 0 ? (f.y + f.h / 2 - oy) / dy : dy < 0 ? (f.y - f.h / 2 - oy) / dy : Infinity;
    if (bx < best) { best = bx; hit = { nx: -Math.sign(dx), ny: 0 }; }
    if (by < best) { best = by; hit = { nx: 0, ny: -Math.sign(dy) }; }
    if (!hit) return null;
    const t = Math.max(0, best - gap);
    return { x: ox + dx * t, y: oy + dy * t, nx: hit.nx, ny: hit.ny, block: hit.block, wall: hit.wall };
  }
  blocked(x0, y0, x1, y1) { const d = Math.hypot(x1 - x0, y1 - y0); return d < 1e-6 ? null : this.findWall(x0, y0, (x1 - x0) / d, (y1 - y0) / d, d); }

  // ---------- 구역과 칸막이 ----------
  zoneAt(y) { const z = this.fridge.zones; let i = 0; while (i < z.length - 1 && y < z[i].bottom) i++; return this.balance.zones[i]; }
  hpOf(block) { return this.balance.zones[block.zone].hp - this.damage[block.i]; }
  dig(block, amount, x, y) {
    if (this.hpOf(block) <= 0) return;
    this.damage[block.i] += amount; block.hitTime = this.time;
    this.emit('dig', x, y, block, amount);
    if (this.hpOf(block) > 0) return;
    this.blocks = this.blocks.filter(b => b !== block); this.walls = this.walls.filter(w => w.block !== block);
    for (const cell of this.grid.values()) cell.walls = cell.walls.filter(w => w.block !== block);
    const first = block.zone > this.open; if (first) this.open = block.zone;
    this.emit('break', (block.box[0] + block.box[2]) / 2, (block.box[1] + block.box[3]) / 2, block, first);
  }

  // ---------- 바깥에서 부르는 것 ----------
  shoot(x, y, angle, length, auto = false) {
    if (!this.nodes.some(n => n.x === x && n.y === y)) this.addNode(x, y, 0);
    this.ends = this.ends.filter(e => e.x !== x || e.y !== y);
    const tip = this.addTip(x, y, angle, length, 0, 0, null);
    if (!tip) return;
    for (let i = 1; i <= Math.round(this.stats.get('MultiShot', 0)); i++) this.addTip(x, y, angle + (i % 2 ? 1 : -1) * Math.ceil(i / 2) * .24, length, 0, 0, null); // 여러 갈래
    this.emit(auto ? 'auto' : 'shot', x, y);
    if (this.random() >= this.stats.get('BurstChance', 0)) return tip;
    tip.left *= this.m.burstLengthScale; tip.speed = this.m.burstSpeedScale; tip.burst = true;
    this.emit('burst', x, y);
    return tip;
  }
  grab(x, y, radius) {
    let best = radius * radius, found = null;
    for (const n of this.nodes) { const d = (n.x - x) ** 2 + (n.y - y) ** 2; if (d <= best) { best = d; found = [n.x, n.y]; } }
    if (found) return found;
    for (let i = Math.floor(x - radius); i <= Math.floor(x + radius); i++) for (let j = Math.floor(y - radius); j <= Math.floor(y + radius); j++) {
      const points = this.grabGrid.get(i * 4096 + j);
      if (points) for (const p of points.values()) { const d = (p[0] - x) ** 2 + (p[1] - y) ** 2; if (d <= best) { best = d; found = p; } }
    }
    return found;
  }
  remember(x, y) {
    const i = Math.floor(x), j = Math.floor(y), key = i * 4096 + j; let points = this.grabGrid.get(key);
    if (!points) this.grabGrid.set(key, points = new Map());
    const spot = Math.floor((x - i) * 8) * 8 + Math.floor((y - j) * 8);
    if (!points.has(spot)) points.set(spot, [x, y]);
  }
  update(dt) {
    this.time += dt;
    this.growTips(dt); this.growEnds(dt);
    for (const f of this.foods) if (f.spots.length && !f.full) this.spread(f, dt);
    this.powers(dt); this.flySpores(dt);
    for (let i = this.timers.length - 1; i >= 0; i--) if (this.timers[i].at <= this.time) this.timers.splice(i, 1)[0].run();
  }
  get busy() { return this.tips.length > 0 || this.spores.length > 0 || this.timers.length > 0; }

  // ---------- 성장 ----------
  growTips(dt) {
    const growth = Math.min(dt, .1) * this.stats.get('GrowSpeed', this.m.growSpeed) * this.chainSpeed, keep = [], list = this.tips;
    this.tips = []; // 자라는 동안 새로 생긴 끝은 다음 프레임부터 자란다
    for (const tip of list) {
      tip.budget += growth * tip.speed * this.zoneAt(tip.y).grow;
      let alive = true;
      while (alive && tip.budget > 0) alive = this.step(tip);
      if (alive) keep.push(tip); else if (tip.depth === 0) this.finishStem(tip);
    }
    this.tips = keep.concat(this.tips);
  }
  growEnds(dt) {
    const speed = this.stats.get('AutoGrowSpeed', 0);
    if (speed <= 0) return;
    const growth = Math.min(dt, .1) * speed * this.chainSpeed * this.m.autoGrowInterval / Math.max(.2, this.stats.get('AutoGrowInterval', this.m.autoGrowInterval));
    this.ends = this.ends.filter(end => {
      end.budget += growth;
      let alive = true;
      while (alive && end.budget >= .03) alive = this.advance(end, .03, this.random() < .2);
      if (!alive) this.addNode(end.x, end.y, end.generation);
      return alive;
    });
  }
  step(tip) {
    if (tip.path) return this.follow(tip);
    const ok = this.advance(tip, Math.min(this.range(this.m.stepMin, this.m.stepMax), tip.left), true);
    if (tip.sprout) this.emit('sproutGrew', tip.x, tip.y);
    return ok && tip.left > .01;
  }
  advance(tip, length, canBranch) {
    const m = this.m;
    if (tip.slide) this.slideOff(tip);
    if (!tip.slide) { if (tip.depth === 0) this.turnToFood(tip, length); tip.drift = tip.drift * .75 + this.range(-m.wobble, m.wobble); }
    const angle = tip.heading + tip.drift, dx = Math.cos(angle), dy = Math.sin(angle), wall = this.findWall(tip.x, tip.y, dx, dy, length);
    const x = wall ? wall.x : tip.x + dx * length, y = wall ? wall.y : tip.y + dy * length, moved = Math.hypot(x - tip.x, y - tip.y);
    this.touchFoods(tip, dx, dy, moved); this.touchMotes(x, y, tip.spore); if (tip.depth === 0) this.touchMushrooms(x, y);
    if (this.record) this.remember(x, y);
    if (this.record) this.segments.push([tip.x, tip.y, x, y, tip.depth, tip.depth === 0 ? Math.max(1, Math.round(this.stats.get('Thickness', m.thickness))) : 1, this.time]);
    tip.x = x; tip.y = y; tip.left -= moved; tip.budget -= Math.max(moved, .001);
    if (wall) {
      const power = !wall.block ? 0 : tip.spore ? this.balance.dig.acid * this.stats.get('AcidSpore', 0) : tip.depth ? 0 : this.balance.dig.stem + (tip.burst ? this.balance.dig.burst * this.stats.get('BurstDig', 0) : 0); if (power > 0) this.dig(wall.block, power, x, y); // 평소 줄기는 칸막이를 깎지 못하고 꺾인다
      if (tip.depth === 0 && this.stats.get('WallSlide', 0) > 0) return this.slideOn(tip, wall, dx, dy);
      if (++tip.bounces > (tip.depth ? 0 : this.stats.get('Bounces', m.bounces))) return false;
      const heading = this.redirect(x, y, dx, dy, wall);
      if (heading === null) return false;
      tip.heading = heading; tip.drift = 0;
      if (this.stats.get('BounceBoost', 0) > 0 && !tip.depth) { tip.left = Math.max(tip.left, .8) * m.bounceBoost; tip.speed *= m.bounceBoost; } else tip.left *= m.bounceLengthScale;
      this.emit('bounce', x, y);
    } else if (canBranch) this.tryBranch(tip);
    return true;
  }
  turnToFood(tip, length) {
    const range = tip.auto ? this.m.autoSense : this.stats.get('FoodSenseRange', 0);
    if (range <= 0) return;
    let near = range, target = null;
    for (const f of this.foods) {
      if (f.full || f.gone || f === tip.lastFood || Math.abs(f.x - tip.x) > range + f.radius || Math.abs(f.y - tip.y) > range + f.radius) continue;
      const c = f.closest(tip.x, tip.y), d = Math.hypot(c[0] - tip.x, c[1] - tip.y);
      if (d >= near || this.blocked(tip.x, tip.y, c[0], c[1])) continue;
      near = d; target = c;
    }
    for (const o of this.motes) { if (o.dead || Math.abs(o.x - tip.x) > near || Math.abs(o.y - tip.y) > near) continue; const d = Math.hypot(o.x - tip.x, o.y - tip.y); if (d < near && !this.blocked(tip.x, tip.y, o.x, o.y)) { near = d; target = [o.x, o.y]; } }
    if (!target || near < .01) return;
    let turn = Math.atan2(target[1] - tip.y, target[0] - tip.x) - tip.heading;
    turn -= TAU * Math.round(turn / TAU);
    const most = this.m.foodTurnAngle * DEG * length;
    tip.heading += clamp(turn, -most, most);
  }
  touchFoods(tip, dx, dy, length) {
    let touching = null;
    const cell = this.cell(tip.x, tip.y);
    if (cell) for (const f of cell.foods) {
      if (f.gone) continue;
      const t = f.ray(tip.x, tip.y, dx, dy, length);
      if (t < 0) continue;
      touching = f; tip.lastFood = f;
      if (f !== tip.food) this.infect(f, tip.x + dx * t, tip.y + dy * t);
    }
    tip.food = touching;
  }
  redirect(x, y, dx, dy, wall) {
    const clear = this.m.stepMax * 2, back = Math.cos(this.m.backExcludeAngle * DEG), side = Math.cos((90 - this.m.wallExcludeAngle) * DEG);
    for (let i = 0; i < 24; i++) {
      const a = this.range(-Math.PI, Math.PI), cx = Math.cos(a), cy = Math.sin(a);
      if (-(cx * dx + cy * dy) > back || cx * wall.nx + cy * wall.ny < side || this.findWall(x, y, cx, cy, clear)) continue;
      return a;
    }
    return null;
  }
  tryBranch(tip) {
    const m = this.m;
    if (tip.depth >= Math.round(this.stats.get('BranchDepth', m.maxBranchDepth)) || tip.left < m.stepMax * 2) return;
    if (this.random() >= (tip.depth === 0 ? this.stats.get('BranchChance', m.branchChance) : this.stats.get('SubBranchChance', m.subBranchChance))) return;
    const heading = tip.heading + tip.drift + (this.random() < .5 ? -1 : 1) * this.range(.4, .95);
    const branch = this.addTip(tip.x, tip.y, heading, Math.min(tip.left, 3) * this.range(.3, .75), tip.depth + 1, tip.generation, tip.food);
    if (branch) { branch.speed = tip.speed; branch.spore = tip.spore; }
  }
  finishStem(tip) {
    const m = this.m, node = this.addNode(tip.x, tip.y, tip.generation, true), stuck = tip.left > .01; this.shed(tip);
    const sprouted = this.trySprout(tip, stuck);
    if (stuck) return;
    if (this.random() >= node.chance) { if (!sprouted) { tip.left = Infinity; tip.budget = 0; tip.auto = true; tip.bounces = 0; this.ends.push(tip); } return; }
    const spread = m.continueSpread * DEG, length = this.stats.get('ContinueLength', m.continueLength) * m.bounceLengthScale ** tip.bounces;
    this.addTip(tip.x, tip.y, tip.heading + this.range(-spread, spread), length, 0, tip.generation + 1, tip.food);
  }
  /** 싹틔움: 끝까지 자란 줄기가 그 방향으로 조금 더 자란다. */
  trySprout(tip, stuck) {
    if (stuck || tip.sprout || this.stats.get('Sprout', 0) <= 0) return false;
    const angle = this.m.sproutSpread * DEG, sprout = this.addTip(tip.x, tip.y, tip.heading + this.range(-angle, angle), this.stats.get('SproutLength', this.m.sproutLength), 0, tip.generation + 1, tip.food);
    if (!sprout) return false;
    sprout.sprout = true; this.emit('sprout', tip.x, tip.y); return true;
  }
  addNode(x, y, generation, big = false) {
    const chance = this.stats.get('ContinueChance', this.range(this.m.continueMin, this.m.continueMax)) * this.m.continueDecay ** generation;
    const node = { x, y, chance: clamp(chance, 0, 1), born: this.time, big };
    this.nodes.push(node);
    return node;
  }
  addTip(x, y, heading, left, depth, generation, food) {
    if (this.tips.length > (depth ? MAX_TWIGS : MAX_TIPS)) return null; // 수치를 과하게 올려도 브라우저가 멈추지 않게 한다
    const tip = { x, y, heading, left, depth, generation, food, lastFood: food, drift: 0, budget: 0, bounces: 0, speed: 1, sprout: false };
    this.tips.push(tip);
    return tip;
  }

  // ---------- 감염 ----------
  infect(f, x, y) {
    if (f.full) return;
    if (f.shell > 0) { if (this.time - f.hitTime > .15) { f.hitTime = this.time; this.emit('clink', x, y, f); } return; }
    f.contacts++; f.hitTime = this.time;
    const px = x - f.x, py = y - f.y, r = this.range(f.def.rMin, f.def.rMax) * this.stats.get('InfectionRange', 1);
    if (f.spots.length >= MAX_SPOTS) { let near = f.spots[0], best = Infinity; for (const s of f.spots) { const d = (s.x - px) ** 2 + (s.y - py) ** 2; if (d < best) { best = d; near = s; } } near.target += r * .5; }
    else f.spots.push({ x: px, y: py, r: 0, target: r });
    this.emit('touch', x, y, f);
  }
  spread(f, dt) {
    const m = this.m, extra = clamp(f.contacts, 1, m.maxContacts) - 1, speed = (1 + (m.infectionPerContact + this.stats.get('ContactBonus', 0)) * extra) * (f.pierced || 1) * this.stats.get('InfectionSpeed', 1) * this.balance.zones[f.zone].infect, scale = 1 + m.rangePerContact * extra, creep = this.stats.get('CreepSpeed', 1);
    for (const s of f.spots) { const target = s.target * scale; s.r = s.r < target ? Math.min(s.r + m.infectionSpread * speed * dt, target) : s.r + m.infectionCreep * creep * speed * dt; }
    f.version++;
    const h = f.healthy; let n = 0;
    for (let i = 0; i < h.length; i += 2) {
      let covered = false;
      for (const s of f.spots) if ((s.x - h[i]) ** 2 + (s.y - h[i + 1]) ** 2 <= s.r * s.r) { covered = true; break; }
      if (!covered) { h[n++] = h[i]; h[n++] = h[i + 1]; }
    }
    h.length = n;
    f.ratio = 1 - n / 2 / f.samples;
    if (f.ratio < clamp(1 - this.stats.get('InstantInfect', 0), .05, m.fullRatio)) return;
    this.finish(f);
  }
  /** 다 썩었다. */
  finish(f) {
    if (f.full || f.gone) return;
    f.ratio = 1; f.full = true; f.version++; f.healthy.length = 0; f.fullTime = this.time;
    this.emit('full', f.x, f.y, f); this.onRotten(f);
    if (this.random() < this.stats.get('BloomChance', 0)) this.timers.push({ at: this.time + .2, run: () => {
      this.explode(f.x, f.y, f.radius + this.stats.get('BloomRange', this.m.bloomRadius), this.m.bloomThreads, this.balance.dig.bloom);
      this.emit('bloom', f.x, f.y, f);
    } });
  }

  // ---------- 포자와 개화 ----------
  explode(x, y, radius, threads, power) {
    if (power > 0) for (const b of this.blocks) { const cx = clamp(x, b.box[0], b.box[2]), cy = clamp(y, b.box[1], b.box[3]); if (Math.hypot(cx - x, cy - y) <= Math.min(radius, 2)) this.dig(b, power, cx, cy); }
    for (const f of this.foods) {
      if (f.gone || f.full) continue;
      const c = f.closest(x, y);
      if (Math.hypot(c[0] - x, c[1] - y) <= radius && !this.blocked(x, y, c[0], c[1]) && this.crack(f, 3, c[0], c[1])) this.infect(f, c[0], c[1]);
    }
    this.addNode(x, y, 0);
    const turn = this.range(-Math.PI, Math.PI);
    for (let i = 0; i < threads; i++) { const tip = this.addTip(x, y, turn + (i + this.range(-.3, .3)) * TAU / threads, radius * this.range(.65, 1), 1, 0, null); if (tip) tip.speed = this.m.burstSpeedScale; }
  }
  foodAt(x, y) { const cell = this.cell(x, y); return cell ? cell.foods.find(f => !f.gone && f.contains(x, y)) || null : null; }
  /** 포자포에서 나간 덩어리. */
  flySpores(dt) {
    for (let i = this.spores.length - 1; i >= 0; i--) {
      const s = this.spores[i], step = Math.min(22 * dt, s.left), wall = this.findWall(s.x, s.y, s.dx, s.dy, step);
      s.x = wall ? wall.x : s.x + s.dx * step; s.y = wall ? wall.y : s.y + s.dy * step; s.left -= step;
      const food = this.foodAt(s.x, s.y);
      if (!wall && s.left > 0 && (!food || food === s.from)) continue;
      this.spores.splice(i, 1);
      this.explode(s.x, s.y, s.radius, 16, s.power);
      this.emit('blast', s.x, s.y, null, s.radius);
    }
  }
}

// ---------- 판 흐름: menu → play → chain → serve → shop → 다음 날 ----------
class Game {
  constructor(balance, fridge, { levels = {}, seed = Math.random() * 1e9, emit = () => {}, save = null, record = true } = {}) {
    this.balance = balance; this.fridge = fridge; this.random = makeRandom(seed); this.record = record;
    this.emit = (type, ...args) => { if (type === 'full') this.onFull(args[2]); else if (type === 'gain') this.onGain(args[2]); else if (type === 'shot') this.shots++; emit(type, ...args); };
    this.levels = save?.levels ? Object.assign(levels, save.levels) : levels; this.day = save ? save.day : 1; this.nutrition = save ? save.nutrition : 0;
    this.survivors = save ? save.survivors : balance.run.survivors; this.history = save ? save.history.slice() : [];
    this.damage = save?.damage ? save.damage.slice() : fridge.blocks.map(() => 0);
    this.stats = new Stats(balance, this.levels);
    this.startDay();
  }
  get save() { return { day: this.day, nutrition: this.nutrition, survivors: this.survivors, history: this.history.slice(), damage: this.damage.slice(), levels: { ...this.levels } }; }
  // ---------- 노드 ----------
  priceOf(u) { return Math.round(this.balance.prices[u.at[1]] * this.balance.priceGrowth ** (this.levels[u.id] || 0)); }
  isOpen(u) { return u.need.every(id => this.levels[id] > 0); }
  canBuy(u) { return (this.levels[u.id] || 0) < u.max && this.isOpen(u) && this.nutrition + 1e-6 >= this.priceOf(u); }
  buy(u) { if (!this.canBuy(u)) return false; this.nutrition -= this.priceOf(u); this.setLevel(u.id, (this.levels[u.id] || 0) + 1); return true; }
  startDay() {
    this.stats.extra = {}; this.stats.recalc();
    this.world = new World(this.balance, this.fridge, this.stats, this.random, (...a) => this.emit(...a), this.damage);
    this.world.record = this.record;
    this.moisture = this.peak = this.stats.get('StartMoisture', this.balance.run.startMoisture);
    this.elapsed = 0; this.infected = 0; this.shots = 0; this.earned = 0; this.result = null; this.phase = 'menu';
    this.menu = this.pickMenu();
  }
  // 메뉴는 대충: 날이 갈수록 재료 수가 늘고, 종류는 무작위다.
  pickMenu() {
    const run = this.balance.run, count = Math.floor(run.menuStart + (this.day - 1) / Math.max(1, run.menuEvery));
    const pool = {}; for (const f of this.world.foods) if (f.zone <= this.world.open && (!f.shell || this.stats.get('RootOn', 0) > 0)) pool[f.type] = (pool[f.type] || 0) + 1;
    const menu = [];
    for (let i = 0; i < count; i++) {
      const fresh = Object.keys(pool).filter(t => pool[t] > 0 && !menu.includes(t)), types = fresh.length ? fresh : Object.keys(pool).filter(t => pool[t] > 0);
      if (!types.length) break;
      const type = types[Math.floor(this.random() * types.length)]; pool[type]--; menu.push(type);
    }
    return menu;
  }
  onGain({ moisture, nutrition }) { nutrition *= this.stats.get('NutritionGain', 1); this.nutrition += nutrition; this.earned += nutrition; if (this.phase === 'play') { this.moisture = Math.min(this.balance.run.maxMoisture, this.moisture + moisture); this.peak = Math.max(this.peak, this.moisture); } }
  onFull(food) {
    this.infected++;
    const nutrition = food.def.nutrition * this.balance.zones[food.zone].reward * this.stats.get('NutritionGain', 1) * (1 + this.stats.get('ComboBonus', 0) * Math.min(40, this.world.liveCombo)), moisture = food.def.moisture * this.stats.get('MoistureGain', 0);
    this.nutrition += nutrition; this.earned += nutrition; food.gave = { nutrition, moisture };
    if (this.phase === 'play') { this.moisture = Math.min(this.balance.run.maxMoisture, this.moisture + moisture); this.peak = Math.max(this.peak, this.moisture); }
  }
  get drain() { const run = this.balance.run; return this.stats.get('MoistureCost', run.drainPerSecond + run.drainGrowth * this.elapsed + run.drainAccel * this.elapsed ** 2); }
  play() { this.phase = 'play'; this.world.shortcut(); }
  tick(dt) {
    if (this.phase === 'play') {
      this.elapsed += dt; this.moisture -= this.freeze ? 0 : (this.drain + (this.world.root ? this.stats.get('RootCost', this.balance.root.cost) * (.75 + Math.min(1, this.world.root.time * .25)) : 0)) * dt; this.world.update(dt);
      if (this.moisture <= 0 || this.infected >= this.world.foods.length) this.startChain(); // 다 썩혔으면 기다리지 않고 끝낸다
    } else if (this.phase === 'chain') {
      const run = this.balance.run, before = this.sumRatio(); this.world.update(dt); this.chainTime += dt;
      this.quiet = this.world.busy || (this.sumRatio() - before) / dt > .04 ? 0 : this.quiet + dt;
      if (this.quiet >= run.chainQuiet || this.chainTime >= run.chainMax) this.serve();
    }
  }
  sumRatio() { let sum = 0; for (const f of this.world.foods) sum += f.ratio; return sum; }
  startChain() { this.moisture = 0; this.phase = 'chain'; this.chainTime = this.quiet = 0; this.beforeChain = this.infected; this.stats.extra.InfectionSpeed = this.balance.run.chainBoost; this.stats.extra.CreepSpeed = this.balance.run.chainCreep; this.world.lastSpores(); this.emit('chain'); }
  serve() {
    const run = this.balance.run, taken = [];
    for (const type of this.menu) {
      const food = this.world.foods.filter(f => f.type === type && !taken.includes(f)).sort((a, b) => b.full - a.full || (a.full ? b.zone - a.zone : b.ratio - a.ratio))[0]; // 다 썩은 것 중 가장 깊은 구역 것부터
      if (food) taken.push(food);
    }
    const bad = taken.filter(f => f.full), perfect = taken.length > 0 && bad.length === taken.length;
    const bonus = bad.reduce((sum, f) => sum + f.def.nutrition * this.balance.zones[f.zone].reward, 0) * run.menuBonus * this.stats.get('NutritionGain', 1) * (perfect ? run.perfectScale : 1);
    for (const f of taken) f.kills = f.full ? Math.round(run.lostPerFood * this.balance.zones[f.zone].lost) : 0;
    const lost = Math.min(this.survivors, bad.reduce((sum, f) => sum + f.kills, 0));
    this.nutrition += bonus; this.earned += bonus; this.survivors -= lost; this.phase = 'serve';
    this.result = { day: this.day, infected: this.infected, chain: this.infected - this.beforeChain, seconds: this.elapsed, earned: this.earned, bonus, lost, survivors: this.survivors, menu: bad.length, menuTotal: taken.length, perfect, taken };
    this.history.push({ day: this.day, infected: this.infected, chain: this.result.chain, seconds: this.elapsed, shots: this.shots, earned: this.earned, survivors: this.survivors, menu: bad.length, menuTotal: taken.length, lost, zone: this.world.open + 1 });
    this.emit('serve');
  }
  openShop() { this.phase = this.survivors <= 0 ? 'end' : 'shop'; }
  setLevel(id, level) { this.levels[id] = level; this.stats.recalc(); }
  nextDay() { this.day++; const heal = this.balance.dig.healPerDay; if (heal) this.fridge.blocks.forEach((b, i) => { if (this.damage[i] < this.balance.zones[b.zone].hp) this.damage[i] *= 1 - heal; }); this.startDay(); }
}

// ---------- 봇 ----------
class Bot {
  constructor(game, shotsPerSecond = 1.5) { this.game = game; this.gap = 1 / shotsPerSecond; this.wait = .5; }
  play(dt) { this.useRoot(dt); this.wait -= dt; if (this.wait <= 0) { this.wait += this.gap; this.shoot(); } }
  shoot() {
    const g = this.game, w = g.world, length = g.stats.get('ShootLength', w.m.shootLength), r = g.random;
    const nodes = w.nodes.slice(-25); for (let i = 0; i < 35; i++) nodes.push(w.nodes[Math.floor(r() * w.nodes.length)]);
    let best = null, score = Infinity;
    const aims = this.targets(w); for (const m of w.motes) if (!m.dead) aims.push({ x: m.x, y: m.y, cost: 0 });
    for (const n of nodes) for (const a of aims) { const d = Math.hypot(a.x - n.x, a.y - n.y), s = d + a.cost + r() * .6; if (d <= length && d > .3 && s < score && !w.blocked(n.x, n.y, a.x, a.y)) { score = s; best = [n, a]; } }
    for (const n of nodes) for (const f of w.foods) {
      if (f.full || f.shell > 0 || f.contacts > 7) continue; // 충분히 건드린 음식은 두고 다음으로
      const c = f.closest(n.x, n.y), d = Math.hypot(c[0] - n.x, c[1] - n.y);
      if (d > length || d < .01) continue;
      const s = d + (f.contacts > 4 ? 3 : 0) - f.ratio * 1.5 - (g.menu.includes(f.type) ? 1.5 : 0) + r() * .6;
      if (s < score && !w.blocked(n.x, n.y, c[0], c[1])) { score = s; best = [n, f]; }
    }
    if (best) return w.shoot(best[0].x, best[0].y, Math.atan2(best[1].y - best[0].y, best[1].x - best[0].x) + (r() - .5) * .2, length);
    // 닿는 음식이 없으면 넓게 열린 쪽으로 뻗는다.
    let open = null, far = -1;
    for (const n of nodes) { const a = r() * TAU, hit = w.findWall(n.x, n.y, Math.cos(a), Math.sin(a), length * 2), x = hit ? hit.x : n.x + Math.cos(a) * length, y = hit ? hit.y : n.y + Math.sin(a) * length;
      let near = Infinity; for (const o of w.nodes) near = Math.min(near, Math.hypot(o.x - x, o.y - y)); if (near > far) { far = near; open = [n, a]; } }
    if (open) w.shoot(open[0].x, open[0].y, open[1], length);
  }
  /** 음식 말고 노릴 곳: 아직 안 지나간 구멍. */
  targets(w) {
    const list = [], visited = (x, y) => w.nodes.some(n => n.y < y && Math.abs(n.y - y) < 4 && Math.abs(n.x - x) < 4);
    const pass = (x, y, thick) => { if (!visited(x, y)) list.push({ x, y: y + .3, cost: 1 }, { x, y: y - thick - .5, cost: -1 }); };
    for (const [x, y] of w.fridge.holes) pass(x, y, .2);
    w.fridge.blocks.forEach((b, i) => { if (!w.blocks.some(o => o.i === i)) pass((b.box[0] + b.box[2]) / 2, b.box[3], .9); });
    return list;
  }
  /** 상점: 살 수 있는 것 중 싼 것부터, 같은 값이면 새 스킬부터 산다. */
  spend() { const g = this.game; for (;;) { const u = g.balance.upgrades.filter(u => g.canBuy(u)).sort((a, b) => g.priceOf(a) * (a.skill ? .5 : 1) - g.priceOf(b) * (b.skill ? .5 : 1))[0]; if (!u) return; g.buy(u); } }
  /** 다음 칸막이 가까이 오면 가장 많이 깎인 조각을, 아니면 가까운 껍질 음식을 뿌리로 뚫는다. */
  useRoot(dt) {
    const g = this.game, w = g.world; if (g.stats.get('RootOn', 0) <= 0) return;
    if (this.goal) { this.hold += dt; const b = this.goal.block, f = this.goal.food; if (!w.root || g.moisture < 5 || this.hold > 9 || (b ? w.hpOf(b) <= 0 : f.shell <= 0 && this.hold > .6)) { w.endRoot(); this.goal = null; this.rest = 1; } return; }
    this.rest = (this.rest || 0) - dt; if (this.rest > 0 || g.moisture < 12) return; this.rest = .5;
    const near = (x, y) => w.nodes.some(n => Math.hypot(n.x - x, n.y - y) < w.stats.get('RootRange', w.balance.root.range) - .5 && !w.blocked(n.x, n.y, x, y)), walls = w.blocks.filter(b => b.zone === w.open + 1).sort((a, b) => w.damage[b.i] - w.damage[a.i]);
    for (const b of w.damage[walls[0]?.i] > 5 ? walls.slice(0, 1) : walls) { const x = (b.box[0] + b.box[2]) / 2, y = b.box[3] + .2; if (near(x, y)) { this.goal = { block: b }; this.hold = 0; w.startRoot(x, y); w.aimRoot(x, y - 2); return; } }
    const f = w.foods.find(f => f.shell > 0 && near(...f.closest(f.x, f.y + f.hh + .1))); if (f) { this.goal = { food: f }; this.hold = 0; w.startRoot(f.x, f.y); }
  }
}

window.Sim = { Game, Bot, World, Stats, describe };
})();
