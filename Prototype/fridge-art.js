// 냉장고 그림. 음식과 균사가 돋보이도록 칙칙한 청회색 도트로만 깐다. 배치(fridge.js)가 바뀌면 알아서 다시 그려진다.
window.FRIDGE_ART = (() => {
  const F = window.FRIDGE, P = 16, EDGE = 1.5;              // 1칸당 도트 수, 테두리 두께
  const X0 = F.x - F.w / 2, W = F.w + EDGE * 2, H = F.h + EDGE * 2;
  const RAMP = ['#0c1116', '#121920', '#19222a', '#212c35', '#2a3740', '#35434c', '#435159', '#546268', '#6b777a']; // 어두운 색에서 밝은 색으로
  const TINT = [[0, 0, 0], [-3, -2, 5], [9, -3, -5], [-3, 5, -5], [-2, 4, 9]]; // 구역마다 아주 조금씩만 다른 색
  const LAMP = [-11, 12, -9, 10, 0], LAMP_W = 4;             // 구역마다 천장의 작은 등 위치와 폭
  const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
  const rgb = RAMP.map(c => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16)));
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v)), fade = v => clamp(v, 0, 1);
  const hash = (x, y) => { const s = Math.sin(x * 127.1 + y * 311.7) * 43758.5453; return s - Math.floor(s); };
  const noise = (x, y) => { const i = Math.floor(x), j = Math.floor(y), s = t => t * t * (3 - 2 * t), u = s(x - i), v = s(y - j); return (hash(i, j) * (1 - u) + hash(i + 1, j) * u) * (1 - v) + (hash(i, j + 1) * (1 - u) + hash(i + 1, j + 1) * u) * v; };

  // 줄마다 천장과 바닥 (아래로 갈수록 커지는 값)
  const floors = [...new Set(F.foods.map(f => +(-f[2]).toFixed(3)))].sort((a, b) => a - b);
  const zoneOf = y => { let i = 0; while (i < F.zones.length - 1 && y > -F.zones[i + 1].top) i++; return i; };
  const rows = floors.map((floor, i) => { const zone = zoneOf(floor - 1), top = -F.zones[zone].top, before = floors[i - 1]; return { top: before > top ? before : top, floor, zone, first: !(before > top) }; });
  const shaded = (x, row) => row.first || F.walls.some(w => Math.abs(-w[3] - row.top) < .01 && x > w[0] && x < w[2]); // 구멍 아래에는 그늘이 없다

  /** 뒷벽의 밝기. RAMP의 번호로 돌려준다. x는 왼쪽 벽에서, y는 천장에서 잰 거리 */
  function wall(x, y) {
    const row = rows.find(r => y < r.floor) || rows[rows.length - 1], down = y - row.top, up = row.floor - y, side = Math.min(x, F.w - x);
    let v = 3.3 + (noise(x * .35, y * .35) - .5) * .9;
    if (side < 1.1) {                                        // 옆벽: 촘촘한 선반 받침
      v = 3.1; const k = ((y - row.top) / .62) % 1; if (down > .9 && up > .5) v += k < .22 ? 1.3 : k < .42 ? -1.4 : 0; if (side > .98) v = 1.2;
    } else {
      const span = (F.w - 2.2) / 5, k = Math.abs(((x - 1.1) / span % 1) - .5) * span, r = Math.max(Math.abs(k - 0) - 2.9, 0); // 뒷벽: 모서리가 둥글게 눌린 넓은 판 다섯 장
      const cy = Math.max(1.1 - down, 1.1 - up, 0) * .9, e = Math.hypot(r, cy);
      if (e > .62 && e < .78) v -= 1.2; else if (e >= .78 && e < .92) v += .7; else if (e >= .92) v += .35;
      const vent = Math.abs(x - F.w / 2 - ((row.zone * 7 + (row.first ? 4 : -9)) % 13)), slot = down - 1.15; // 송풍구
      if (vent < 1.7 && slot > 0 && slot < 1.2) v = slot % .3 < .17 ? 1 : 4.2;
    }
    v -= 1.5 * fade(1 - side / 7);                           // 구석으로 갈수록 어둡게
    if (shaded(X0 + x, row)) v -= 1.7 * fade(1 - down / 1.7); // 위 선반의 그늘
    v -= .8 * fade(1 - up / .5);
    const lamp = -F.zones[row.zone].top, lx = Math.max(0, Math.abs(x - F.w / 2 - LAMP[row.zone]) - LAMP_W / 2), ly = y - lamp;
    v += 3.4 * Math.exp(-(lx * lx / 26 + ly * ly / 20));       // 작은 등이 비추는 자리
    if (row.zone === F.zones.length - 1) v += 2.2 * fade(1 - down / 1.6) * noise(x * 1.7, y * 1.7); // 냉동실의 성에
    return v;
  }

  const back = document.createElement('canvas'); back.width = Math.round(W * P); back.height = Math.round(H * P);
  const c = back.getContext('2d'), img = c.createImageData(back.width, back.height), d = img.data;
  const inside = (x, y, m, r) => { const qx = Math.max(m + r - x, x - (W - m - r), 0), qy = Math.max(m + r - y, y - (H - m - r), 0); return x >= m && y >= m && x <= W - m && y <= H - m && qx * qx + qy * qy <= r * r; };
  for (let py = 0; py < back.height; py++) for (let px = 0; px < back.width; px++) {
    const x = (px + .5) / P, y = (py + .5) / P, o = (py * back.width + px) * 4; if (!inside(x, y, 0, 1.6)) continue;
    let v, tint = [0, 0, 0];
    if (inside(x, y, EDGE, .9)) { v = wall(x - EDGE, y - EDGE); tint = TINT[zoneOf(y - EDGE)]; }
    else if (inside(x, y, EDGE - .16, 1)) v = .4;              // 안쪽 틈
    else if (inside(x, y, EDGE - .5, 1.2)) v = 2.6 + (inside(x, y, EDGE - .3, 1.1) ? 0 : 1); // 고무 패킹
    else if (inside(x, y, EDGE - .62, 1.3)) v = 1;
    else { v = 6.1 + (noise(x * .25, y * .25) - .5) * .7 - (inside(x, y, .14, 1.5) ? 0 : 2) - y / H; tint = [7, 5, -1]; } // 바랜 플라스틱 테두리
    const n = clamp(Math.floor(v + (BAYER[(py & 3) * 4 + (px & 3)] + .5) / 16 * .55 + .22), 0, RAMP.length - 1);
    for (let k = 0; k < 3; k++) d[o + k] = clamp(rgb[n][k] + tint[k], 0, 255); d[o + 3] = 255;
  }
  c.putImageData(img, 0, 0);
  F.zones.forEach((z, i) => {                                 // 작은 등
    const x = Math.round((EDGE + F.w / 2 + LAMP[i] - LAMP_W / 2) * P), y = Math.round((EDGE - z.top) * P), w = LAMP_W * P;
    c.fillStyle = '#39474d'; c.fillRect(x - 2, y, w + 4, 6); c.fillStyle = '#9fd8cf'; c.fillRect(x, y + 1, w, 4); c.fillStyle = '#c9efe2'; c.fillRect(x + 3, y + 2, w - 6, 2);
  });

  const q = 1 / P;
  /** 유리 선반 한 조각. 능력으로 부서질 수 있어서 뒷벽과 따로 그린다 */
  function shelf(ctx, x0, x1, floor, thick) {
    const w = x1 - x0, y = -floor, box = (color, x, yy, ww, h) => { ctx.fillStyle = color; ctx.fillRect(x, yy, ww, h); };
    box('#7fa39f24', x0, y - q * 6, w, q * 6); box('#7fa39f38', x0, y - q * 6, w, q); // 안쪽으로 뻗은 유리 윗면
    box('#4d5f64', x0, y, w, thick); box('#83999a', x0, y, w, q); box('#27333a', x0, y + thick - q, w, q);
    if (x0 > X0 + .01) box('#27333a', x0, y, q, thick); if (x1 < X0 + F.w - .01) box('#27333a', x1 - q, y, q, thick);
  }
  return { back, shelf, x: X0 - EDGE, y: -EDGE, w: W, h: H };
})();
