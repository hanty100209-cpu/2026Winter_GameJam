// 게임의 모든 수치. 이 파일만 고치면 된다. (브라우저의 편집 패널에서 바꾼 값은 그 위에 덮어쓴다)
// 스탯 이름과 단위는 Unity의 KTH_MyceliumStat, KTH_MyceliumSettings와 같다.
window.BALANCE = {
  run: {
    startMoisture: 32,     // 시작 수분
    maxMoisture: 100,      // 아무리 모아도 이만큼까지
    drainPerSecond: 1,     // 1초에 마르는 수분
    drainGrowth: 0.04,     // 1초가 지날 때마다 빨라지는 양
    drainAccel: 0.003,     // 오래 버틸수록 더 가파르게 빨라지는 양 (지난 초의 제곱에 곱한다)
    survivors: 800,        // 시작 승객
    lostPerFood: 4,        // 감염된 재료 하나가 나갈 때 쓰러지는 승객 (구역의 lost를 곱한다)
    menuStart: 2,          // 첫날 가져가는 재료 수
    menuEvery: 2,          // 며칠마다 하나씩 늘어나는지
    menuBonus: 0.5,        // 감염된 메뉴 재료의 영양 보너스 (배)
    perfectScale: 2,       // 메뉴를 모두 감염시키면 보너스에 곱하는 값
    chainBoost: 15,        // 수분이 떨어진 뒤 마지막 1초 동안 감염 속도 증가 (%)
    chainCreep: 15,        // 같은 동안 천천히 번지는 속도 증가 (%)
    chainQuiet: 0.4,       // 이만큼 조용하면 더 일찍 끝난다 (초)
    chainMax: 1            // 수분이 떨어진 뒤 끝날 때까지 (초). 그때까지 다 썩은 것만 센다
  },
  mold: {
    shootLength: 2, minLength: 0.25, pullScale: 1.8, grabRadius: 0.4,
    growSpeed: 2, stepMin: 0.11, stepMax: 0.19, wobble: 0.25, thickness: 2,
    branchChance: 0, subBranchChance: 0, maxBranchDepth: 5,
    continueMin: 0, continueMax: 0, continueDecay: 0.7, continueLength: 2.6, continueSpread: 45,
    sproutLength: 1.3, sproutSpread: 20, autoGrowInterval: 1, autoSense: 2.5,
    burstLengthScale: 2.5, burstSpeedScale: 3, foodTurnAngle: 120,
    bloomRadius: 1.6, bloomThreads: 12,
    backExcludeAngle: 40, wallExcludeAngle: 12, bounces: 0, bounceLengthScale: 0.5, bounceBoost: 1.3, wallGap: 0.05,
    infectionSpread: 0.75, infectionCreep: 0.2, infectionPerContact: 0,
    rangePerContact: 0.06, maxContacts: 10, fullRatio: 0.95
  },
  // 구역: 위에서부터. hp는 이 구역을 막은 칸막이 조각 하나의 단단함이고, 뚫은 자리와 준 피해는 다음 날에도 남는다.
  // reward: 영양 배율, lost: 이 구역 음식을 먹고 쓰러지는 승객 배율, grow: 균이 자라는 속도, infect: 음식이 썩는 속도
  zones: [
    { name: '위 선반',   rows: 2, hp: 0,   reward: 1, lost: 1,   grow: 1,    infect: 1,    color: '#263a44', types: ['Bread', 'Egg', 'Cheese', 'Tomato', 'Milk'] },
    { name: '아래 선반', rows: 2, hp: 40,  reward: 1.5, lost: 1.5, grow: 1,    infect: 1,    color: '#2b3a4a', types: ['Milk', 'Watermelon', 'Cheese', 'Strawberry', 'Tomato'] },
    { name: '육류칸',    rows: 2, hp: 100, reward: 2.2, lost: 2.5, grow: 1,    infect: 0.75, color: '#43292e', types: ['Meat', 'Kimchi', 'Meat', 'Egg'] },
    { name: '야채칸',    rows: 2, hp: 330, reward: 3, lost: 4,   grow: 1,    infect: 1,    color: '#263f2e', types: ['Tomato', 'Watermelon', 'Strawberry', 'Kimchi'] },
    { name: '냉동실',    rows: 2, hp: 1000, reward: 5, lost: 7,  grow: 0.65, infect: 0.6,  color: '#28456a', types: ['Meat', 'Bread', 'Milk', 'Kimchi'] }
  ],
  dig: { stem: 0, burst: 0, spore: 0, bloom: 0, acid: 0, cannon: 0, healPerDay: 0 }, // 뿌리 말고 다른 것이 칸막이에 주는 피해. 뚫는 일은 뿌리(root.dig)만 한다. healPerDay: 하루마다 아무는 비율
  // 음식: 도형(box, circle, triangle), 크기, 색, 감염 반지름(최소·최대), 완전 감염 보상. shell: 껍질의 단단함. 껍질은 굵은 뿌리나 폭발로만 깨지고, 깨기 전에는 감염되지 않는다
  foods: {
    Tomato:     { name: '토마토', shape: 'circle', w: 3.6, h: 3.6, color: '#d9563f', rMin: 0.405, rMax: 0.84, nutrition: 4.6, moisture: 6.9 },
    Strawberry: { name: '딸기',   shape: 'circle', w: 2.4, h: 2.4, color: '#d8406a', rMin: 0.315, rMax: 0.66, nutrition: 4.6, moisture: 4.6 },
    Watermelon: { name: '수박',   shape: 'circle', w: 5.85, h: 5.85, color: '#4d9a4a', rMin: 0.57, rMax: 1.17, nutrition: 11.5, moisture: 11.5 },
    Milk:       { name: '우유',   shape: 'box',    w: 2.85, h: 6.15, color: '#b9d3e6', rMin: 0.435, rMax: 0.9, nutrition: 9.2, moisture: 9.2 },
    Kimchi:     { name: '김치',   shape: 'box',    w: 3.75, h: 5.4, color: '#c2552b', rMin: 0.465, rMax: 0.96, nutrition: 9.2, moisture: 4.6 },
    Bread:      { name: '빵',     shape: 'box',    w: 5.4, h: 4.05, color: '#c99a5b', rMin: 0.465, rMax: 0.96, nutrition: 9.2, moisture: 2.3 },
    Egg:        { name: '달걀',   shape: 'circle', w: 2.1, h: 2.1, color: '#eadcc0', rMin: 0.3, rMax: 0.63, nutrition: 4.6, moisture: 2.3, shell: 6 },
    Cheese:     { name: '치즈',   shape: 'triangle',    w: 4.5, h: 3.75, color: '#e8b93e', rMin: 0.42, rMax: 0.87, nutrition: 9.2, moisture: 2.3 },
    Meat:       { name: '고기',   shape: 'box',    w: 5.85, h: 3, color: '#a8434a', rMin: 0.45, rMax: 0.93, nutrition: 13.8, moisture: 2.3 }
  },
  spore: { // 포자. 처음부터 떠 있지 않고, '포자 생성'을 찍으면 다 자란 줄기 끝에서 나온다
    drift: 0.35, radius: 0.3, water: 2, chainWater: 0.3,          // 떠다니는 속도, 크기, 줄기로 직접 이은 포자의 수분, 저절로 터진 포자의 수분
    ways: [3, 5, 8], length: 1.5, speed: 2.5,                     // 폭발하는 방향 수(강화 0, 1, 2단계), 뻗는 길이와 속도(배)
    homeRange: 6, homeSpeed: 1.8, homeWait: 0.8,                  // 유도 포자: 음식을 찾는 거리, 날아가는 속도, 태어나서 기다리는 시간(초)
    chainRadius: 1.8,                                             // 연쇄 폭발: 이 안의 포자가 함께 터진다
    stormCombo: 20, stormRest: 4, cannonRange: 14                 // 포자 폭풍이 터지는 연쇄와 쉬는 시간(초)
  },
  mushroom: { every: 2.5, most: 24, ripe: 1.5, blast: 3.2, threads: 16, spores: 4 }, // 버섯: 포자를 뿜는 간격(초), 최대 수, 자라서 터질 수 있게 되는 시간, 폭발 반지름과 가닥 수, 터질 때 나오는 포자
  chain: { time: 1.2, every: 5, speedMax: 2, waterEvery: 10, water: 3, sweepEvery: 10 }, // 연쇄가 이어지는 시간(초), 몇 연쇄마다 빨라지는지, 최대 속도(배), 몇 연쇄마다 수분을 얼마나 얻는지, 몇 개 썩힐 때마다 대감염인지
  root: { // 뿌리: 왼쪽 버튼을 가만히 누르고 있으면 평소 줄기가 마우스 쪽으로 빽빽하게 몰려 자란다
    count: 2, every: 0.4, gather: 1.2, lane: 0.38, bend: 2.6,        // 한꺼번에 자라는 가닥 수(벽을 미는 가닥이 많을수록 빨리 뚫는다), 가닥이 나오는 간격(초), 나올 자리를 찾는 거리, 다발의 폭(반), 모여드는 세기
    range: 3.2, speed: 2, ease: 1.2, inFood: 0.6, turn: 1.8,         // 닿는 거리, 자라는 속도, 빨라지는 데 걸리는 시간(초), 음식 속에서 느려지는 배수, 1초에 도는 각도(라디안)
    cost: 3, bite: 0.09, dig: 4.2, surge: 0.05, yieldAt: 0.65, rush: 5,            // 1초에 더 드는 수분, 파는 간격(초), 한 가닥이 1초에 깎는 힘, 가닥이 하나 늘 때마다 모든 가닥이 세지는 양(배), 이만큼 깎이면 무너지기 시작, 무너질 때 빨라지는 배수
    rot: 3, reach: 0.2,  thornLength: 1.1, shelfHp: 5, shelfCut: 2   // 파인 음식이 썩는 속도(배), 포자가 닿는 거리, 가시 길이, 선반의 단단함과 뚫리는 폭
  },
  themes: { power: '파워', spore: '포자 · 버섯', taint: '오염' },
  prices: [4, 5, 15, 45, 110, 200, 350], // 노드의 첫 가격. 위에서부터 가로줄마다 하나씩
  priceGrowth: 2,                          // 업그레이드를 한 단계 올릴 때마다 가격이 몇 배가 되는지
  // 노드. at: [칸, 줄], need: 모두 1단계 이상이어야 열린다, fx(와 more): 한 단계마다 [스탯, 더하기, 퍼센트]. steps: 단계마다 커지는 퍼센트(기본값에 더한다. 설명의 {n}에 들어간다). skill이면 한 번만 찍는 스킬
  upgrades: [
    { id: 'branch',   theme: 'power', skill: 1, name: '가지',       max: 1, at: [2, 0],    need: [],                     fx: ['BranchChance', 0.15, 0],    desc: '줄기에서 가지가 돋아납니다!' },
    { id: 'branchUp', theme: 'power', name: '가지 증가',            max: 3, at: [0, 1],    need: ['branch'],             fx: ['BranchChance', 0.15, 0],    desc: '가지가 15% 더 자주 돋습니다!' },
    { id: 'speed',    theme: 'power', name: '줄기 속도',            max: 5, at: [1.8, 1],  need: ['branch'],             fx: ['GrowSpeed', 0, 0], steps: [20, 30, 40, 50, 60], desc: '줄기가 {n}% 더 빨리 자랍니다!' },
    { id: 'length',   theme: 'power', name: '줄기 길이',            max: 5, at: [3, 1],    need: ['branch'],             fx: ['ShootLength', 0, 0], steps: [20, 30, 40, 50, 60], desc: '줄기가 {n}% 더 멀리 뻗습니다!' },
    { id: 'root',     theme: 'power', skill: 1, name: '뿌리',       max: 1, at: [2.4, 2],  need: ['speed', 'length'],    fx: ['RootOn', 1, 0],             desc: '가만히 꾹 누르면 뿌리가 벽을 뚫습니다!' },
    { id: 'rootUp',   theme: 'power', name: '뿌리 증가',            max: 6, at: [4, 2],    need: ['root'],               fx: ['RootCount', 4, 0], more: [['RootRange', 0, 15]], desc: '뿌리가 4가닥 더 나오고, 15% 더 멀리 뻗습니다!' },
    { id: 'twig',     theme: 'power', skill: 1, name: '잔가지',     max: 1, at: [0, 3],    need: ['branchUp'],           fx: ['SubBranchChance', 0.15, 0], desc: '가지에서 또 잔가지가 돋습니다!' },
    { id: 'burst',    theme: 'power', skill: 1, name: '폭발적 성장', max: 1, at: [2, 3],   need: ['root'],               fx: ['BurstChance', 0.15, 0],     desc: '가끔 줄기가 훨씬 길고 빠르게 뻗습니다!' },
    { id: 'sprout',   theme: 'power', skill: 1, name: '싹틔움',     max: 1, at: [3, 3],    need: ['root'],               fx: ['Sprout', 1, 0],             desc: '줄기가 끝까지 자란 뒤 조금 더 자랍니다!' },
    { id: 'bounce',   theme: 'power', skill: 1, name: '튕기기',     max: 1, at: [4, 3],    need: ['root'],               fx: ['Bounces', 2, 0],            desc: '줄기가 벽에 튕깁니다!' },
    { id: 'bounceUp', theme: 'power', skill: 1, name: '튕기기+',    max: 1, at: [5, 3],    need: ['bounce'],             fx: ['BounceBoost', 1, 0], more: [['Bounces', 2, 0]], desc: '튕길 때마다 줄기가 더 빠르고 길어집니다!' },
    { id: 'twigUp',   theme: 'power', name: '잔가지 증가',          max: 2, at: [0, 4],    need: ['twig'],               fx: ['SubBranchChance', 0.15, 0], desc: '잔가지가 15% 더 자주 돋습니다!' },
    { id: 'burstUp',  theme: 'power', name: '폭발적 성장 확률',     max: 3, at: [1.45, 4], need: ['burst'],              fx: ['BurstChance', 0.15, 0],     desc: '폭발적 성장이 15% 더 자주 나옵니다!' },
    { id: 'sproutUp', theme: 'power', name: '싹틔움 강화',          max: 4, at: [4, 4],    need: ['sprout'],             fx: ['SproutLength', 0, 30],      desc: '줄기 끝이 30% 더 길게 자랍니다!' },
    { id: 'auto',     theme: 'power', skill: 1, name: '자동 성장',  max: 1, at: [2.2, 6],  need: ['twig', 'burst', 'sprout', 'sproutUp'], fx: ['AutoGrowSpeed', 0.9, 0], desc: '줄기가 알아서 계속 자랍니다!' },

    { id: 'spore',    theme: 'spore', skill: 1, name: '포자 생성',  max: 1, at: [2, 0],    need: [],                     fx: ['SporeChance', 0.35, 0],     desc: '줄기 끝에서 포자가 생깁니다! 닿으면 수분을 얻습니다!' },
    { id: 'sporeUp',  theme: 'spore', name: '포자 증가',            max: 4, at: [2, 1],    need: ['spore'],              fx: ['SporeChance', 0.15, 0],     desc: '포자가 15% 더 자주 생깁니다!' },
    { id: 'sporeWet', theme: 'spore', name: '포자 수분',            max: 5, at: [3.2, 1],  need: ['spore'],              fx: ['SporeWater', 0, 20],        desc: '포자에서 얻는 수분이 20% 증가합니다!' },
    { id: 'shroom',   theme: 'spore', skill: 1, name: '버섯',       max: 1, at: [0.2, 2],  need: ['spore'],              fx: ['MushroomChance', 0.25, 0],  desc: '다 썩은 음식에서 가끔 버섯이 자라 포자를 뿜습니다!' },
    { id: 'shroomUp', theme: 'spore', name: '버섯 증가',            max: 4, at: [1.3, 2],  need: ['shroom'],             fx: ['MushroomChance', 0.1, 0],   desc: '버섯이 10% 더 자주 자랍니다!' },
    { id: 'pop',      theme: 'spore', skill: 1, name: '포자 폭발',  max: 1, at: [2.6, 2],  need: ['sporeUp', 'sporeWet'], fx: ['SporeBurst', 1, 0],        desc: '포자가 닿으면 폭발합니다!' },
    { id: 'popUp',    theme: 'spore', name: '포자 폭발 강화',       max: 4, at: [3.9, 2],  need: ['pop'],                fx: ['SporeLength', 0, 35], more: [['SporeWays', 1, 0]], desc: '폭발이 더 강해집니다! 3 → 5 → 8방향, 35% 더 멀리!' },
    { id: 'shroomSpore', theme: 'spore', name: '버섯 포자',         max: 5, at: [0, 3],    need: ['shroom'],             fx: ['MushroomSpores', 0, 20],    desc: '버섯이 포자를 20% 더 많이 뿜습니다!' },
    { id: 'homing',   theme: 'spore', skill: 1, name: '유도 포자',  max: 1, at: [2.6, 3],  need: ['pop'],                fx: ['SporeHoming', 1, 0],        desc: '포자가 가까운 음식으로 날아가 폭발합니다!' },
    { id: 'shroomPop', theme: 'spore', skill: 1, name: '버섯 폭발', max: 1, at: [1.3, 4],  need: ['shroom'],             fx: ['MushroomBlast', 1, 0],      desc: '버섯에 줄기가 닿으면 크게 폭발합니다!' },
    { id: 'popChain', theme: 'spore', skill: 1, name: '연쇄 폭발',  max: 1, at: [2.6, 4],  need: ['homing'],             fx: ['SporeChain', 1, 0],         desc: '포자가 폭발하면 닿은 포자도 폭발합니다!' },
    { id: 'storm',    theme: 'spore', skill: 1, name: '포자 폭풍',  max: 1, at: [2, 6],    need: ['popChain', 'shroomPop'], fx: ['Storm', 1, 0],           desc: '20연쇄마다 포자가 전부 폭발합니다!' },

    { id: 'water',    theme: 'taint', skill: 1, name: '수분 흡수',  max: 1, at: [2, 0],    need: [],                     fx: ['MoistureGain', 1, 0],       desc: '음식을 썩히면 수분을 얻습니다!' },
    { id: 'nutri',    theme: 'taint', name: '영양 증가',            max: 5, at: [0.2, 1],  need: ['water'],              fx: ['NutritionGain', 0, 20],     desc: '영양을 20% 더 얻습니다!' },
    { id: 'waterUp',  theme: 'taint', name: '수분 흡수 강화',       max: 5, at: [1.5, 1],  need: ['water'],              fx: ['MoistureGain', 0, 20],      desc: '음식에서 수분을 20% 더 얻습니다!' },
    { id: 'infect',   theme: 'taint', skill: 1, name: '감염 속도',  max: 1, at: [2.8, 1],  need: ['water'],              fx: ['InfectionSpeed', 0, 25],    desc: '음식이 25% 더 빨리 썩습니다!' },
    { id: 'save',     theme: 'taint', name: '수분 절약',            max: 5, at: [0.9, 2],  need: ['waterUp'],            fx: ['MoistureCost', 0, -8],      desc: '수분이 8% 더 천천히 마릅니다!' },
    { id: 'store',    theme: 'taint', name: '시작 수분',            max: 5, at: [1.85, 2], need: ['waterUp'],            fx: ['StartMoisture', 5, 0],      desc: '시작할 때 수분이 5 늘어납니다!' },
    { id: 'bloom',    theme: 'taint', skill: 1, name: '음식 폭발',  max: 1, at: [3.1, 2],  need: ['infect'],             fx: ['BloomChance', 1, 0],        desc: '다 썩은 음식이 폭발합니다!' },
    { id: 'bloomUp',  theme: 'taint', name: '음식 폭발 강화',       max: 4, at: [4.1, 2],  need: ['bloom'],              fx: ['BloomRange', 0, 25],        desc: '음식이 25% 더 크게 폭발합니다!' },
    { id: 'combo',    theme: 'taint', skill: 1, name: '연쇄 보너스', max: 1, at: [0.2, 3], need: ['nutri'],              fx: ['ComboBonus', 0.05, 0], more: [['ComboSpeed', 0.1, 0]], desc: '연쇄할수록 영양을 더 얻고, 5연쇄마다 줄기가 10% 빨라집니다!' },
    { id: 'instant',  theme: 'taint', skill: 1, name: '빠른 잠식',  max: 1, at: [2.1, 3],  need: ['infect'],             fx: ['InstantInfect', 0.3, 0],    desc: '음식이 70% 썩으면 바로 다 썩습니다!' },
    { id: 'comboUp',  theme: 'taint', name: '연쇄 유지',            max: 4, at: [0, 4],    need: ['combo'],              fx: ['ComboTime', 0.3, 0],        desc: '연쇄가 0.3초 더 이어집니다!' },
    { id: 'comboWet', theme: 'taint', skill: 1, name: '연쇄 수분',  max: 1, at: [1, 4],    need: ['combo'],              fx: ['ComboWater', 1, 0],         desc: '10연쇄마다 수분을 얻습니다!' },
    { id: 'sweep',    theme: 'taint', skill: 1, name: '대감염',     max: 1, at: [2, 6],    need: ['comboWet', 'instant'], fx: ['Sweep', 1, 0],             desc: '음식을 10개 썩힐 때마다, 썩던 음식이 전부 썩습니다!' }
  ]
};
