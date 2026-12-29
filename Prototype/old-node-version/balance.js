// 게임의 모든 수치. 이 파일만 고치면 된다. (브라우저의 편집 패널에서 바꾼 값은 그 위에 덮어쓴다)
// 스탯 이름과 단위는 Unity의 KTH_MyceliumStat, KTH_MyceliumSettings와 같다.
window.BALANCE = {
  run: {
    startMoisture: 32,     // 시작 수분
    drainPerSecond: 1,     // 1초에 마르는 수분
    drainGrowth: 0.04,     // 1초가 지날 때마다 빨라지는 양
    drainAccel: 0.003,     // 오래 버틸수록 더 가파르게 빨라지는 양 (지난 초의 제곱에 곱한다)
    survivors: 800,        // 시작 승객
    lostPerFood: 4,        // 감염된 재료 하나가 나갈 때 쓰러지는 승객 (구역의 lost를 곱한다)
    menuStart: 2,          // 첫날 가져가는 재료 수
    menuEvery: 2,          // 며칠마다 하나씩 늘어나는지
    menuBonus: 0.5,        // 감염된 메뉴 재료의 영양 보너스 (배)
    perfectScale: 2,       // 메뉴를 모두 감염시키면 보너스에 곱하는 값
    chainBoost: 200,       // 마지막 번짐 동안 감염 속도 증가 (%)
    chainCreep: 60,        // 마지막 번짐 동안 천천히 번지는 속도 증가 (%). 600쯤이면 닿기만 한 음식도 모두 썩는다 (Unity에 없는 새 규칙)
    lastSpores: 2,         // 수분이 다 마르는 순간, 아직 멀쩡한 가까운 음식으로 날아가는 포자 수
    lastSporeRange: 8,     // 그 포자가 닿는 거리
    chainQuiet: 0.8,       // 이만큼 조용하면 번짐이 끝난다 (초)
    chainMax: 7            // 마지막 번짐의 최대 길이 (초)
  },
  mold: {
    shootLength: 3, minLength: 0.25, pullScale: 1.8, grabRadius: 0.4,
    growSpeed: 4.5, stepMin: 0.11, stepMax: 0.19, wobble: 0.25, thickness: 2,
    branchChance: 0.2, subBranchChance: 0.2, maxBranchDepth: 5,
    continueMin: 0.2, continueMax: 0.6, continueDecay: 0.7, continueLength: 2.6, continueSpread: 45,
    sproutLength: 2.2, autoGrowInterval: 3,
    burstLengthScale: 2.5, burstSpeedScale: 3, foodTurnAngle: 120,
    sporeDistMin: 3, sporeDistMax: 5, sporeSpeed: 6, sporeRadius: 1.4, sporeThreads: 5,
    bloomRadius: 2.6, bloomThreads: 18,
    backExcludeAngle: 40, wallExcludeAngle: 12, bounceLengthScale: 0.5, wallGap: 0.05,
    infectionSpread: 0.4, infectionCreep: 0.05, infectionPerContact: 0.12,
    rangePerContact: 0.06, maxContacts: 10, fullRatio: 0.95
  },
  // 구역: 위에서부터. hp는 이 구역을 막은 칸막이 조각 하나의 단단함이고, 뚫은 자리와 준 피해는 다음 날에도 남는다.
  // reward: 영양 배율, lost: 이 구역 음식을 먹고 쓰러지는 승객 배율, grow: 균이 자라는 속도, infect: 음식이 썩는 속도
  zones: [
    { name: '위 선반',   rows: 3, hp: 0,   reward: 1, lost: 1,   grow: 1,    infect: 1,    color: '#263a44', types: ['Bread', 'Egg', 'Cheese', 'Tomato', 'Milk'] },
    { name: '아래 선반', rows: 3, hp: 18,  reward: 1.5, lost: 1.5, grow: 1,    infect: 1,    color: '#2b3a4a', types: ['Milk', 'Watermelon', 'Cheese', 'Strawberry', 'Tomato'] },
    { name: '육류칸',    rows: 3, hp: 100, reward: 2.2, lost: 2.5, grow: 1,    infect: 0.75, color: '#43292e', types: ['Meat', 'Kimchi', 'Meat', 'Egg'] },
    { name: '야채칸',    rows: 3, hp: 650, reward: 3, lost: 4,   grow: 1,    infect: 1,    color: '#263f2e', types: ['Tomato', 'Watermelon', 'Strawberry', 'Kimchi'] },
    { name: '냉동실',    rows: 3, hp: 2400, reward: 5, lost: 7,  grow: 0.65, infect: 0.6,  color: '#28456a', types: ['Meat', 'Bread', 'Milk', 'Kimchi'] }
  ],
  dig: { stem: 1, twig: 0.25, spore: 3, bloom: 8, healPerDay: 0 }, // 칸막이에 주는 피해: 줄기, 잔가지, 포자, 개화. healPerDay: 하루마다 아무는 비율
  // 음식: 도형(box, circle, triangle), 크기, 색, 감염 반지름(최소·최대), 완전 감염 보상
  foods: {
    Tomato:     { name: '토마토', shape: 'circle', w: 2.4, h: 2.4, color: '#d9563f', rMin: 0.27, rMax: 0.56, nutrition: 2, moisture: 3 },
    Strawberry: { name: '딸기',   shape: 'circle', w: 1.6, h: 1.6, color: '#d8406a', rMin: 0.21, rMax: 0.44, nutrition: 2, moisture: 2 },
    Watermelon: { name: '수박',   shape: 'circle', w: 3.9, h: 3.9, color: '#4d9a4a', rMin: 0.38, rMax: 0.78, nutrition: 5, moisture: 5 },
    Milk:       { name: '우유',   shape: 'box',    w: 1.9, h: 4.1, color: '#b9d3e6', rMin: 0.29, rMax: 0.6, nutrition: 4, moisture: 4 },
    Kimchi:     { name: '김치',   shape: 'box',    w: 2.5, h: 3.6, color: '#c2552b', rMin: 0.31, rMax: 0.64, nutrition: 4, moisture: 2 },
    Bread:      { name: '빵',     shape: 'box',    w: 3.6, h: 2.7, color: '#c99a5b', rMin: 0.31, rMax: 0.64, nutrition: 4, moisture: 1 },
    Egg:        { name: '달걀',   shape: 'circle', w: 1.4, h: 1.4, color: '#eadcc0', rMin: 0.2, rMax: 0.42, nutrition: 2, moisture: 1 },
    Cheese:     { name: '치즈',   shape: 'triangle',    w: 3, h: 2.5, color: '#e8b93e', rMin: 0.28, rMax: 0.58, nutrition: 4, moisture: 1 },
    Meat:       { name: '고기',   shape: 'box',    w: 3.9, h: 2, color: '#a8434a', rMin: 0.3, rMax: 0.62, nutrition: 6, moisture: 1 }
  },
  themes: { stem: '기본 줄기', derive: '파생 성장', taint: '오염' },
  // need: 먼저 하나 이상 찍어야 하는 것.  fx: 한 단계마다 [스탯, 더하기, 퍼센트]
  upgrades: [
    { id: 'length',   theme: 'stem', name: '긴 균사',     desc: '쏘는 거리 +20%',             price: 12,  growth: 1.72, max: 5, fx: ['ShootLength', 0, 20] },
    { id: 'speed',    theme: 'stem', name: '빠른 성장',   desc: '자라는 속도 +30%',           price: 12,  growth: 1.72, max: 4, fx: ['GrowSpeed', 0, 30] },
    { id: 'bounce',   theme: 'stem', name: '꺾임',       desc: '벽에서 2번 더 꺾여 자란다',     price: 15, growth: 1.72, max: 3, fx: ['Bounces', 2, 0] },
    { id: 'cont',     theme: 'stem', name: '끈질긴 균사', desc: '끝에서 더 뻗을 확률 +20%p',    price: 20, growth: 1.72, max: 3, need: 'length', fx: ['ContinueChance', 0.2, 0] },
    { id: 'track',    theme: 'stem', name: '음식 추적',   desc: '가까운 음식으로 휜다 (+1.5칸)',  price: 23, growth: 1.72, max: 3, need: 'speed', fx: ['FoodSenseRange', 1.5, 0] },
    { id: 'burst',    theme: 'stem', name: '폭발적 성장', desc: '15% 확률로 2.5배 길게 뻗는다',  price: 32, growth: 1.72, max: 4, need: 'speed', fx: ['BurstChance', 0.15, 0] },
    { id: 'dig',      theme: 'stem', name: '뚫는 힘',     desc: '칸막이에 주는 피해 +50%',      price: 12, growth: 1.65, max: 8, fx: ['DigPower', 0, 50] },

    { id: 'branch',   theme: 'derive', name: '잔가지',     desc: '잔가지가 돋을 확률 +15%p',    price: 15, growth: 1.72, max: 4, fx: ['BranchChance', 0.15, 0] },
    { id: 'spore',    theme: 'derive', name: '포자',       desc: '줄기 끝에서 25% 확률로 포자가 날아가 터진다', price: 20, growth: 1.82, max: 4, need: 'branch', fx: ['SporeChance', 0.25, 0] },
    { id: 'sprout',   theme: 'derive', name: '싹틔움',     desc: '줄기 끝에서 30% 확률로 싹이 튼다', price: 20, growth: 1.72, max: 3, need: 'branch', fx: ['SproutChance', 0.3, 0] },
    { id: 'power',    theme: 'derive', name: '포자 위력',   desc: '포자가 터지는 범위 +25%',     price: 26, growth: 1.72, max: 4, need: 'spore', fx: ['SporePower', 0, 25] },
    { id: 'bloom',    theme: 'derive', name: '개화',       desc: '다 썩은 음식이 25% 확률로 터진다', price: 35, growth: 1.82, max: 4, need: 'spore', fx: ['BloomChance', 0.25, 0] },
    { id: 'brange',   theme: 'derive', name: '개화 범위',   desc: '개화가 퍼지는 범위 +20%',     price: 38, growth: 1.72, max: 3, need: 'bloom', fx: ['BloomRange', 0, 20] },
    { id: 'auto',     theme: 'derive', name: '자동 성장',   desc: '줄기 끝이 저절로 계속 자란다',   price: 35, growth: 1.92, max: 3, need: 'sprout', fx: ['AutoGrowSpeed', 0.2, 0] },
    { id: 'last',     theme: 'derive', name: '마지막 포자', desc: '수분이 다 마르면 멀쩡한 음식으로 날아가는 포자 +2', price: 17, growth: 1.72, max: 5, need: 'branch', fx: ['LastSpores', 2, 0] }, // Unity에 없는 새 능력

    { id: 'store',    theme: 'taint', name: '수분 비축',   desc: '시작 수분 +5',              price: 12,  growth: 1.72, max: 5, fx: ['StartMoisture', 5, 0] },
    { id: 'infect',   theme: 'taint', name: '오염 속도',   desc: '번지는 속도 +25%',           price: 15, growth: 1.72, max: 5, fx: ['InfectionSpeed', 0, 25] },
    { id: 'range',    theme: 'taint', name: '오염 범위',   desc: '닿은 곳이 +20% 넓게 썩는다',    price: 20, growth: 1.72, max: 4, need: 'infect', fx: ['InfectionRange', 0, 20] },
    { id: 'nutri',    theme: 'taint', name: '영양 흡수',   desc: '얻는 영양 +20%',             price: 20, growth: 1.82, max: 5, need: 'infect', fx: ['NutritionGain', 0, 20] },
    { id: 'gain',     theme: 'taint', name: '수분 흡수',   desc: '얻는 수분 +20%',             price: 20, growth: 1.72, max: 4, need: 'store', fx: ['MoistureGain', 0, 20] },
    { id: 'save',     theme: 'taint', name: '수분 절약',   desc: '마르는 속도 -8%',            price: 20, growth: 1.72, max: 5, need: 'store', fx: ['MoistureCost', 0, -8] },
    { id: 'instant',  theme: 'taint', name: '빠른 잠식',   desc: '15% 덜 썩어도 완전 감염된다',   price: 38, growth: 1.82, max: 3, need: 'range', fx: ['InstantInfect', 0.15, 0] }
  ]
};
