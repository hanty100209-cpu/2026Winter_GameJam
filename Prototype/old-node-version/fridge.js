// 냉장고 배치. 구역 순서와 음식은 balance.js의 zones에서 정한다. 늘 같은 모양이 나온다.
window.FRIDGE = (() => {
  const width = 42, clear = 4.4, shelf = 0.2, barrier = 0.9; // 냉장고 폭, 한 칸의 높이, 유리 선반 두께, 칸막이 두께
  const hole = 3, blocksPerRow = 17;                         // 유리 선반의 구멍 폭, 칸막이 하나를 나누는 조각 수
  const fill = 0.62, touching = 0.25;                         // 선반에서 음식이 차지하는 비율, 옆 음식과 딱 붙을 확률
  const tall = 3.5, short = 2.6;                             // 줄마다 이보다 긴 것과 짧은 것이 하나씩은 있다

  let seed = 11; const random = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
  const defs = window.BALANCE.foods, left = -width / 2, right = width / 2;
  const walls = [], blocks = [], holes = [], foods = [], zones = [];
  let y = 0, before = [];
  window.BALANCE.zones.forEach((zone, z) => {
    const top = y, count = {};
    for (let row = 0; row < zone.rows; row++) {
      const floor = y - clear, last = row === zone.rows - 1; let gaps = [];
      if (!last) { // 유리 선반: 왼쪽과 오른쪽에 구멍이 하나씩 있다
        const xs = z === 0 && row === 0 ? [0] : [-1, 1].map(half => { let x; do x = half * (3 + random() * (width / 2 - 6)); while (before.some(b => Math.abs(b - x) < 5)); return x; }); before = xs; // 바로 윗줄 구멍과는 어긋나게
        let x0 = left; for (const x of xs) { walls.push([x0, floor - shelf, x - hole / 2, floor]); holes.push([x, floor]); gaps.push([x - hole / 2, x + hole / 2]); x0 = x + hole / 2; } walls.push([x0, floor - shelf, right, floor]);
      }
      const parts = []; let from = left + 0.1; // 구멍으로 나뉜 선반 조각들
      for (const [a, b] of [...gaps, [right - 0.1, right]]) { parts.push([from, a]); from = b; }
      let best = null, score = Infinity;
      for (let n = 0; n < 200; n++) { // 여러 번 놓아 보고 채운 비율이 fill에 가깝고 키가 섞인 것을 고른다
        const c = { ...count }, all = []; let used = 0, prev = '';
        const groups = parts.map(([a, b]) => { const list = []; let u = 0;
          for (let tries = 0; tries < 24; tries++) {
            const type = zone.types[Math.floor(random() * zone.types.length)], w = defs[type].w;
            if (type === prev || (c[type] || 0) >= zone.rows * 3.2 || u + w > (b - a) * (fill + .15)) continue;
            list.push(type); all.push(type); u += w; prev = type; c[type] = (c[type] || 0) + 1;
          }
          used += u; return list; });
        const room = parts.reduce((s, [a, b]) => s + b - a, 0), miss = !all.some(t => defs[t].h >= tall) + !all.some(t => defs[t].h <= short) + groups.filter((g, i) => !g.length && parts[i][1] - parts[i][0] > 3).length;
        const s = Math.abs(used / room - fill) + miss; if (s < score) { score = s; best = { groups, c }; }
      }
      Object.assign(count, best.c);
      best.groups.forEach((group, i) => { // 남는 자리를 양 끝과 음식 사이에 나눈다
        const [a, b] = parts[i], spare = b - a - group.reduce((s, t) => s + defs[t].w, 0), share = [.2 + random() * .5, ...group.slice(1).map(() => random() < touching ? 0 : .6 + random() * .8), .2 + random() * .5], sum = share.reduce((s, v) => s + v, 0);
        let x = a; group.forEach((type, k) => { x += share[k] / sum * spare; foods.push([type, x + defs[type].w / 2, floor, z]); x += defs[type].w; });
      });
      y = floor - (last ? 0 : shelf);
    }
    zones.push({ top, bottom: y });
    if (z < window.BALANCE.zones.length - 1) { // 아래 구역을 막는 칸막이
      for (let i = 0; i < blocksPerRow; i++) blocks.push({ box: [left + i * width / blocksPerRow, y - barrier, left + (i + 1) * width / blocksPerRow, y], zone: z + 1 });
      y -= barrier;
    }
  });
  return { start: [0, -0.5], x: 0, y: y / 2, w: width, h: -y, walls, blocks, holes, foods, zones };
})();
