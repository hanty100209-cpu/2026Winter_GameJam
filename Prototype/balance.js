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
    chainBoost: 200,       // 마지막 번짐 동안 감염 속도 증가 (%)
    chainCreep: 60,        // 마지막 번짐 동안 천천히 번지는 속도 증가 (%). 600쯤이면 닿기만 한 음식도 모두 썩는다 (Unity에 없는 새 규칙)
    chainQuiet: 0.8,       // 이만큼 조용하면 번짐이 끝난다 (초)
    chainMax: 7            // 마지막 번짐의 최대 길이 (초)
  },
  mold: {
    shootLength: 3, minLength: 0.25, pullScale: 1.8, grabRadius: 0.4,
    growSpeed: 4.5, stepMin: 0.11, stepMax: 0.19, wobble: 0.25, thickness: 2,
    branchChance: 0, subBranchChance: 0, maxBranchDepth: 5,
    continueMin: 0.2, continueMax: 0.6, continueDecay: 0.7, continueLength: 2.6, continueSpread: 45,
    sproutLength: 2.2, autoGrowInterval: 3,
    burstLengthScale: 2.5, burstSpeedScale: 3, foodTurnAngle: 120,
    bloomRadius: 2.6, bloomThreads: 18,
    backExcludeAngle: 40, wallExcludeAngle: 12, bounces: 1, bounceLengthScale: 0.5, wallGap: 0.05,
    infectionSpread: 0.75, infectionCreep: 0.075, infectionPerContact: 0,
    rangePerContact: 0.06, maxContacts: 10, fullRatio: 0.95
  },
  // 구역: 위에서부터. hp는 이 구역을 막은 칸막이 조각 하나의 단단함이고, 뚫은 자리와 준 피해는 다음 날에도 남는다.
  // reward: 영양 배율, lost: 이 구역 음식을 먹고 쓰러지는 승객 배율, grow: 균이 자라는 속도, infect: 음식이 썩는 속도
  zones: [
    { name: '위 선반',   rows: 2, hp: 0,   reward: 1, lost: 1,   grow: 1,    infect: 1,    color: '#263a44', types: ['Bread', 'Egg', 'Cheese', 'Tomato', 'Milk'] },
    { name: '아래 선반', rows: 2, hp: 40,  reward: 1.5, lost: 1.5, grow: 1,    infect: 1,    color: '#2b3a4a', types: ['Milk', 'Watermelon', 'Cheese', 'Strawberry', 'Tomato'] },
    { name: '육류칸',    rows: 2, hp: 140, reward: 2.2, lost: 2.5, grow: 1,    infect: 0.75, color: '#43292e', types: ['Meat', 'Kimchi', 'Meat', 'Egg'] },
    { name: '야채칸',    rows: 2, hp: 420, reward: 3, lost: 4,   grow: 1,    infect: 1,    color: '#263f2e', types: ['Tomato', 'Watermelon', 'Strawberry', 'Kimchi'] },
    { name: '냉동실',    rows: 2, hp: 1000, reward: 5, lost: 7,  grow: 0.65, infect: 0.6,  color: '#28456a', types: ['Meat', 'Bread', 'Milk', 'Kimchi'] }
  ],
  dig: { stem: 0, burst: 0.1, spore: 0.4, bloom: 1, acid: 2, cannon: 5, healPerDay: 0 }, // 칸막이에 한 번 주는 피해: 줄기, 송곳 균사 한 단계의 1/30, 뿌리 폭발, 개화, 산성 포자(터진 줄기 하나가 닿을 때), 포자포(모은 포자 하나). healPerDay: 하루마다 아무는 비율. 뚫는 일은 굵은 뿌리(root.dig)가 맡는다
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
  spore: { // 떠다니는 포자. 줄기가 닿으면 수분을 주고, '터지는 포자'를 찍으면 짧은 줄기를 사방으로 뿜는다
    perZone: 14, respawn: 1, drift: 0.35, radius: 0.3, water: 2, chainWater: 0.3, // 열린 구역마다 떠 있는 수, 다시 생기는 간격(초), 떠다니는 속도, 크기, 직접 이은 포자의 수분, 연쇄로 터진 포자의 수분
    ways: [3, 5, 8], length: 1.5, speed: 2.5,                                     // 터지는 방향 수('여러 갈래' 0, 1, 2단계), 터진 줄기의 길이와 속도(배)
    stormCombo: 10, stormRest: 4, cannonRange: 14                                 // 포자 폭풍이 터지는 연쇄와 쉬는 시간(초), 포자포 사거리
  },
  root: { // 굵은 뿌리: 우클릭을 누르고 있으면 평소 줄기가 마우스 쪽으로 빽빽하게 몰려 자란다
    count: 7, every: 0.2, gather: 1.2, lane: 0.38, bend: 2.6,        // 한꺼번에 자라는 가닥 수, 가닥이 나오는 간격(초), 나올 자리를 찾는 거리, 다발의 폭(반), 모여드는 세기
    range: 3.2, speed: 2, ease: 1.2, inFood: 0.6, turn: 1.8,         // 닿는 거리, 자라는 속도, 빨라지는 데 걸리는 시간(초), 음식 속에서 느려지는 배수, 1초에 도는 각도(라디안)
    cost: 3, bite: 0.09, dig: 21, yieldAt: 0.65, rush: 5,            // 1초에 더 드는 수분, 파는 간격(초), 1초에 깎는 힘, 이만큼 깎이면 무너지기 시작, 무너질 때 빨라지는 배수
    rot: 3, reach: 0.2,  thornLength: 1.1, shelfHp: 5, shelfCut: 2   // 파인 음식이 썩는 속도(배), 포자가 닿는 거리, 가시 길이, 선반의 단단함과 뚫리는 폭
  },
  themes: { root: '굵은 뿌리', stem: '생장 (줄기)', derive: '확산 (포자)', taint: '오염 (썩히고 벌기)' },
  // 능력. 편집 패널에서 공짜로 켜고 끈다.  fx: 한 단계마다 [스탯, 더하기, 퍼센트]
  upgrades: [
    { id: 'dig',      theme: 'root', name: '뚫는 힘',     max: 8, fx: ['DigPower', 0, 50],       desc: '칸막이와 껍질을 깎는 힘 +50%' },
    { id: 'rspeed',   theme: 'root', name: '뻗는 거리',   max: 4, fx: ['RootRange', 0, 20],      desc: '뿌리가 닿는 거리 +20%' },
    { id: 'rcost',    theme: 'root', name: '알뜰한 뿌리', max: 4, fx: ['RootCost', 0, -15],      desc: '뿌리에 드는 수분 -15%' },
    { id: 'thorn',    theme: 'root', name: '가시 뿌리',   max: 3, fx: ['RootThorn', 1, 0],       desc: '떼는 순간 양옆으로 잔가지가 돋는다' },
    { id: 'streak',   theme: 'root', name: '갈아엎기',    max: 3, fx: ['RootStreak', 0.5, 0],    desc: '한 번에 음식을 여럿 갈수록 더 빨리 썩는다' },
    { id: 'absorb',   theme: 'root', name: '포자 흡수',   max: 3, fx: ['RootAbsorb', 1.5, 0],    desc: '뿌리로 포자를 터뜨리면 수분 +1.5' },
    { id: 'fork',     theme: 'root', name: '굵은 다발',   max: 2, fx: ['RootFork', 1, 0],        desc: '더 많은 가닥이 모여 다발이 굵어진다' },
    { id: 'rblast',   theme: 'root', name: '뿌리 폭발',   max: 3, fx: ['RootBlast', 0.9, 0],     desc: '떼는 순간 뿌리가 차례로 터진다' },
    { id: 'cannon',   theme: 'root', name: '포자포',     max: 3, fx: ['SporeCannon', 1, 0],     desc: '뿌리로 모은 포자를, 떼는 순간 끝에서 한 방에 쏜다' },
    { id: 'giant',    theme: 'root', name: '거대 뿌리',   max: 2, fx: ['RootSize', 1, 0],        desc: '뿌리가 굵고 세지며 유리 선반까지 부순다' },

    { id: 'length',   theme: 'stem', name: '성장 길이',   max: 5, fx: ['ShootLength', 0, 20],    desc: '쏘는 거리 +20%' },
    { id: 'speed',    theme: 'stem', name: '성장 속도',   max: 4, fx: ['GrowSpeed', 0, 30],      desc: '자라는 속도 +30%' },
    { id: 'track',    theme: 'stem', name: '추적',       max: 3, fx: ['FoodSenseRange', 1.5, 0], desc: '가까운 음식과 포자로 휜다' },
    { id: 'sprout',   theme: 'stem', name: '싹틔움',     max: 3, fx: ['SproutChance', 0.3, 0],  desc: '줄기 끝에서 30% 확률로 싹이 튼다' },
    { id: 'multi',    theme: 'stem', name: '겹쏘기',     max: 4, fx: ['MultiShot', 1, 0],       desc: '한 번에 쏘는 줄기 +1' },
    { id: 'rapid',    theme: 'stem', name: '연사',       max: 3, fx: ['RapidFire', 3, 0],       desc: '당긴 채 누르고 있으면 1초에 3발씩 나간다' },
    { id: 'burst',    theme: 'stem', name: '폭발적 성장', max: 4, fx: ['BurstChance', 0.15, 0],  desc: '15% 확률로 2.5배 길고 빠르게 뻗는다' },
    { id: 'shortcut', theme: 'stem', name: '지름길',     max: 1, fx: ['Shortcut', 1, 0],        desc: '하루가 시작되면 뚫어 둔 구멍을 따라 저절로 뻗는다' },
    { id: 'auto',     theme: 'stem', name: '자동 성장',   max: 3, fx: ['AutoGrowSpeed', 0.2, 0], desc: '줄기 끝이 저절로 계속 자란다' },
    { id: 'awl',      theme: 'stem', name: '송곳 균사',   max: 3, fx: ['BurstDig', 30, 0],       desc: '폭발적 성장이 칸막이도 깎는다 (폭발적 성장 필요)' },
    { id: 'slide',    theme: 'stem', name: '벽 타기',     max: 1, fx: ['WallSlide', 1, 0],       desc: '벽을 타고 계속 자라다 구멍으로 들어간다' },
    { id: 'autofire', theme: 'stem', name: '자동 발사',   max: 4, fx: ['AutoFire', 1, 0],        desc: '1초에 한 번, 가까운 음식과 포자로 알아서 쏜다' },
    { id: 'branch',   theme: 'stem', name: '잔가지',     max: 4, fx: ['BranchChance', 0.15, 0], desc: '줄기에서 잔가지가 돋는다' },
    { id: 'sub',      theme: 'stem', name: '추가 잔가지', max: 3, fx: ['SubBranchChance', 0.15, 0], desc: '잔가지에서 또 잔가지가 돋는다 (잔가지 필요)' },

    { id: 'pburst',   theme: 'derive', name: '터지는 포자', max: 1, fx: ['SporeBurst', 1, 0],     desc: '포자가 닿은 자리에서 세 방향으로 작게 터진다' },
    { id: 'pcount',   theme: 'derive', name: '포자 증식',   max: 4, fx: ['SporeCount', 5, 0],     desc: '구역마다 떠다니는 포자 +5' },
    { id: 'pways',    theme: 'derive', name: '여러 갈래',   max: 2, fx: ['SporeWays', 1, 0],      desc: '터지는 방향이 3 → 5 → 8로 는다 (터지는 포자 필요)' },
    { id: 'plong',    theme: 'derive', name: '긴 갈래',     max: 4, fx: ['SporeLength', 0, 35],   desc: '터진 줄기의 길이 +35% (터지는 포자 필요)' },
    { id: 'psac',     theme: 'derive', name: '포자주머니',  max: 3, fx: ['FoodSpores', 2, 0],     desc: '다 썩은 음식이 포자를 2개 더 뿜는다' },
    { id: 'pacid',    theme: 'derive', name: '산성 포자',   max: 3, fx: ['AcidSpore', 1, 0],      desc: '터진 줄기가 칸막이도 깎는다 (터지는 포자 필요)' },
    { id: 'pstorm',   theme: 'derive', name: '포자 폭풍',   max: 1, fx: ['Storm', 1, 0],          desc: '10연쇄마다 화면의 포자가 모두 터진다' },

    { id: 'store',    theme: 'taint', name: '시작 수분',   max: 5, fx: ['StartMoisture', 5, 0],    desc: '시작 수분 +5 (다음 날부터)' },
    { id: 'save',     theme: 'taint', name: '수분 절약',   max: 5, fx: ['MoistureCost', 0, -8],    desc: '마르는 속도 -8%' },
    { id: 'infect',   theme: 'taint', name: '감염 속도',   max: 5, fx: ['InfectionSpeed', 0, 25],  desc: '썩는 속도 +25%' },
    { id: 'nutri',    theme: 'taint', name: '영양 획득',   max: 5, fx: ['NutritionGain', 0, 20],   desc: '얻는 영양 +20%' },
    { id: 'team',     theme: 'taint', name: '협공',       max: 3, fx: ['ContactBonus', 0.12, 0],  desc: '한 음식에 줄기가 여럿 닿을수록 빨리 썩는다' },
    { id: 'bloom',    theme: 'taint', name: '개화',       max: 4, fx: ['BloomChance', 0.25, 0],   desc: '다 썩은 음식이 25% 확률로 터진다' },
    { id: 'brange',   theme: 'taint', name: '개화 범위',   max: 3, fx: ['BloomRange', 0, 25],      desc: '개화가 퍼지는 범위 +25% (개화 필요)' },
    { id: 'combo',    theme: 'taint', name: '연쇄 보너스', max: 3, fx: ['ComboBonus', 0.05, 0],    desc: '연쇄 하나마다 얻는 영양 +5%' },
    { id: 'instant',  theme: 'taint', name: '빠른 잠식',   max: 3, fx: ['InstantInfect', 0.15, 0], desc: '15% 덜 썩어도 완전 감염된다' },
    { id: 'spread',   theme: 'taint', name: '옮는 곰팡이', max: 3, fx: ['Contagion', 0.5, 0],      desc: '다 썩은 음식이 바로 옆 음식을 썩힌다' }
  ]
};
