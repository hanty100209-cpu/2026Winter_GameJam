using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임의 모든 수치. Assets/Jun/Balance/Resources/JunBalance 에셋 하나만 고치면 되고, 플레이 중에 바꿔도 바로 적용된다.
/// 노드의 가격과 효과는 증강 트리 에셋에 들어 있지만, 이 에셋의 인스펙터에서 같이 고칠 수 있다.
/// </summary>
[CreateAssetMenu(menuName = "Jun/밸런스", fileName = "JunBalance")]
public class JunBalance : ScriptableObject
{
    [Serializable]
    public class DayRules
    {
        [JunLabel("시작 수분")] public float startMoisture = 32f;
        [JunLabel("최대 수분", "아무리 모아도 이만큼까지")] public float maxMoisture = 100f;
        [JunLabel("1초에 마르는 수분")] public float drain = 1f;
        [JunLabel("  1초마다 빨라지는 양")] public float drainGrowth = 0.04f;
        [JunLabel("  더 가파르게 빨라지는 양", "지난 초의 제곱에 곱한다")] public float drainAccel = 0.003f;
        [JunLabel("시작 승객 수")] public int survivors = 10000;
        [JunLabel("마지막 날", "이 날이 끝나도 사람이 남아 있으면 진다. 0이면 끝이 없다")] public int lastDay = 0;
        [JunLabel("노드 하나를 보장하는 날", "이 날까지는 가장 싼 노드를 찍을 영양이 모자라면 채워 준다. 0이면 끈다")] public int sureNodeDays = 9;
        [JunLabel("첫날 메뉴 재료 수")] public int menuStart = 2;
        [JunLabel("  며칠마다 하나 늘어나는지")] public int menuEvery = 2;
        [JunLabel("썩은 메뉴의 영양 보너스 (배)")] public float menuBonus = 0.5f;
        [JunLabel("  메뉴를 모두 썩혔을 때 곱하기")] public float perfectScale = 2f;
        [JunLabel("수분이 떨어진 뒤 남은 시간 (초)")] public float chainMax = 1f;
        [JunLabel("  조용하면 이만큼 뒤에 끝 (초)")] public float chainQuiet = 0.4f;
        [JunLabel("  그동안 감염 속도 +%")] public float chainBoost = 15f;
        [JunLabel("  그동안 천천히 번지는 속도 +%")] public float chainCreep = 15f;
    }

    [Serializable]
    public class MoldRules
    {
        [JunLabel("줄기 길이")] public float shootLength = 2f;
        [JunLabel("줄기 속도")] public float growSpeed = 2f;
        [JunLabel("줄기 굵기 (픽셀)")] public int thickness = 2;
        [JunLabel("구불거림")] public float wobble = 0.25f;
        [JunLabel("한 걸음 길이 (최소, 최대)")] public Vector2 step = new Vector2(0.11f, 0.19f);
        [JunLabel("기본 가지 확률")] public float branchChance = 0f;
        [JunLabel("기본 잔가지 확률")] public float subBranchChance = 0f;
        [JunLabel("가지가 갈라지는 단계")] public int maxBranchDepth = 5;
        [JunLabel("싹 길이")] public float sproutLength = 1.3f;
        [JunLabel("싹이 벌어지는 각도")] public float sproutSpread = 20f;
        [JunLabel("자동 성장이 음식을 찾는 거리")] public float autoSense = 2.5f;
        [JunLabel("  음식 쪽으로 꺾는 각도")] public float foodTurnAngle = 120f;
        [JunLabel("폭발적 성장 길이 (배)")] public float burstLengthScale = 2.5f;
        [JunLabel("폭발적 성장 속도 (배)")] public float burstSpeedScale = 3f;
        [JunLabel("기본 튕기는 횟수")] public int bounces = 0;
        [JunLabel("  튕긴 뒤 남는 길이 (배)")] public float bounceLengthScale = 0.5f;
        [JunLabel("  튕기기+ 길이와 속도 (배)")] public float bounceBoost = 1.3f;
        [JunLabel("동시에 자라는 줄기 최대")] public int maxStems = 800;
        [JunLabel("동시에 자라는 가지 최대")] public int maxTwigs = 450;
    }

    [Serializable]
    public class InfectRules
    {
        [JunLabel("퍼지는 속도")] public float spread = 0.75f;
        [JunLabel("그 뒤 천천히 번지는 속도")] public float creep = 0.2f;
        [JunLabel("닿을 때마다 빨라지는 비율")] public float speedPerContact = 0f;
        [JunLabel("닿을 때마다 넓어지는 비율")] public float rangePerContact = 0.06f;
        [JunLabel("  최대 몇 번까지")] public int maxContacts = 10;
        [JunLabel("다 썩은 것으로 치는 비율")] public float fullRatio = 0.95f;
        [JunLabel("한 번 닿았을 때 범위", "모든 음식에 더하는 기본 반지름")] public float rangeBase = 0.16f;
        [JunLabel("  음식 크기에 따라 더하기", "음식 넓이의 제곱근에 곱한다")] public float rangePerSize = 0.075f;
        [JunLabel("  최대 범위 (최소의 몇 배)")] public float rangeMax = 2.07f;
        [JunLabel("음식 폭발 범위")] public float bloomRadius = 1.6f;
        [JunLabel("음식 폭발 가닥 수")] public int bloomThreads = 12;
        [JunLabel("폭발이 껍질에 주는 피해")] public float blastShell = 3f;
        [JunLabel("대감염: 폭발에 닿을 때마다 바로 썩는 비율")] public float blastRatio = 0.5f;
    }

    [Serializable]
    public class RootRules
    {
        [JunLabel("당긴 채 멈춰 있어야 하는 시간 (초)")] public float holdTime = 0.45f;
        [JunLabel("  이만큼 움직이면 다시 재기 (픽셀)")] public float holdSlip = 16f;
        [JunLabel("1초에 더 드는 수분")] public float cost = 3f;
        [JunLabel("뿌리 가닥 수")] public int count = 2;
        [JunLabel("가닥이 나오는 간격 (초)")] public float every = 0.4f;
        [JunLabel("닿는 거리")] public float range = 3.2f;
        [JunLabel("자라는 속도")] public float speed = 2f;
        [JunLabel("  빨라지는 데 걸리는 시간 (초)")] public float ease = 1.2f;
        [JunLabel("  음식 속에서 (배)")] public float inFood = 0.6f;
        [JunLabel("1초에 도는 각도 (라디안)")] public float turn = 1.8f;
        [JunLabel("벽을 파는 힘")] public float dig = 4.2f;
        [JunLabel("  가닥이 늘 때마다 더 세짐 (배)")] public float surge = 0.05f;
        [JunLabel("  파는 간격 (초)")] public float bite = 0.09f;
        [JunLabel("  무너지기 시작하는 비율")] public float yieldAt = 0.65f;
        [JunLabel("  무너질 때 빨라짐 (배)")] public float rush = 5f;
        [JunLabel("파인 음식이 썩는 속도 (배)")] public float rot = 3f;
        [JunLabel("포자에 닿는 거리")] public float reach = 0.2f;
        [JunLabel("나올 자리를 찾는 거리")] public float gather = 1.2f;
        [JunLabel("다발 폭")] public float lane = 0.38f;
        [JunLabel("모여드는 세기")] public float bend = 2.6f;
        [JunLabel("뿌리+: 충격파 반지름")] public float blastRadius = 1.8f;
        [JunLabel("뿌리+: 충격파 가닥 수")] public int blastThreads = 8;
    }

    [Serializable]
    public class SporeRules
    {
        [JunLabel("직접 이은 포자의 수분")] public float water = 2f;
        [JunLabel("저절로 터진 포자의 수분")] public float chainWater = 0.3f;
        [JunLabel("떠다니는 속도")] public float drift = 0.35f;
        [JunLabel("크기")] public float radius = 0.3f;
        [JunLabel("폭발 방향 수 (강화 단계마다)")] public int[] ways = { 3, 5, 8 };
        [JunLabel("폭발 줄기 길이")] public float length = 1.5f;
        [JunLabel("폭발 줄기 속도 (배)")] public float speed = 2.5f;
        [JunLabel("유도: 음식을 찾는 거리")] public float homeRange = 6f;
        [JunLabel("유도: 날아가는 속도")] public float homeSpeed = 1.8f;
        [JunLabel("유도: 기다리는 시간 (초)")] public float homeWait = 0.8f;
        [JunLabel("포자 폭발+ 범위", "터진 포자가 둘레의 포자를 터뜨리는 거리")] public float chainRadius = 1.8f;
        [JunLabel("연쇄 폭발: 포자가 버섯을 터뜨리는 거리")] public float toMushroom = 1.8f;
        [JunLabel("최대 포자 수")] public int most = 170;
    }

    [Serializable]
    public class MushroomRules
    {
        [JunLabel("포자를 뿜는 간격 (초)")] public float every = 2.5f;
        [JunLabel("최대 버섯 수")] public int most = 24;
        [JunLabel("터질 수 있을 때까지 (초)")] public float ripe = 1.5f;
        [JunLabel("폭발 반지름")] public float blast = 3.2f;
        [JunLabel("연쇄 폭발: 버섯이 포자를 터뜨리는 거리")] public float toSpore = 3.2f;
        [JunLabel("폭발 가닥 수")] public int threads = 16;
        [JunLabel("터질 때 나오는 포자")] public int spores = 4;
    }

    [Serializable]
    public class ChainRules
    {
        [JunLabel("연쇄가 이어지는 시간 (초)")] public float time = 1.2f;
        [JunLabel("  1연쇄마다 짧아지는 정도", "0이면 줄지 않는다. 0.04면 25연쇄에서 절반이 된다")] public float tighten = 0.04f;
        [JunLabel("  아무리 짧아져도 (초)")] public float timeMin = 0.3f;
        [JunLabel("몇 연쇄마다 빨라지는지")] public int every = 5;
        [JunLabel("  최대 속도 (배)")] public float speedMax = 2f;
        [JunLabel("영양 보너스에 세는 최대 연쇄")] public int bonusMax = 40;
        [JunLabel("몇 연쇄마다 수분을 얻는지")] public int waterEvery = 10;
        [JunLabel("  얻는 수분")] public float water = 3f;
    }

    [Serializable]
    public class EventRules
    {
        [JunLabel("냉장고 전체 감염: 그날 번 영양을 이만큼 더 줌 (배)")] public float fullBonus = 0.5f;
        [JunLabel("냉장고 가득 채우기: 균사가 덮어야 하는 비율", "뚫린 층만 잰다")] public float fillRatio = 0.8f;
        [JunLabel("  그날 번 영양을 이만큼 더 줌 (배)")] public float fillBonus = 0.3f;
        [JunLabel("  얻는 수분")] public float fillWater = 15f;
        [JunLabel("돌발 이벤트가 나오기 시작하는 날")] public int firstDay = 3;
        [JunLabel("  하루에 나올 확률")] public float chance = 0.6f;
        [JunLabel("  시작하고 나오기까지 (초, 최소와 최대)")] public Vector2 wait = new Vector2(4f, 10f);
        [JunLabel("  이어지는 시간 (초)")] public float time = 7f;
        [JunLabel("정전: 균사가 빨라지는 %")] public float darkGrow = 60f;
        [JunLabel("문 열림: 수분이 덜 마르는 %")] public float doorSave = 50f;
        [JunLabel("포자 바람: 날아오는 포자 수")] public int windSpores = 12;
    }

    /// <summary>냉장고의 층. 맨 위부터 적고, 층의 높이는 KTH_FoodFloors를 따른다.</summary>
    [Serializable]
    public class Zone
    {
        public string name;
        public float floorHp;     // 이 층으로 내려오는 칸막이
        public float shelfHp;     // 이 층 안의 선반
        public float reward = 1f;
        public float grow = 1f;
        public float infect = 1f;
    }

    [Serializable]
    public class Food
    {
        public string id;
        public string name;
        public float nutrition;
        public float moisture;
        public float lost; // 다 썩은 것을 사람이 가져갔을 때 줄어드는 승객
        public float shell;
        public float range = 1f;
    }

    public DayRules day = new DayRules();
    public MoldRules mold = new MoldRules();
    public InfectRules infect = new InfectRules();
    public RootRules root = new RootRules();
    public SporeRules spore = new SporeRules();
    public MushroomRules mushroom = new MushroomRules();
    public ChainRules chain = new ChainRules();
    public EventRules events = new EventRules();
    public List<Zone> zones = new List<Zone>();
    public List<Food> foods = new List<Food>();
    public KTH_AugmentTree tree;
    [Min(0f)] public float priceScale = 1f;

    /// <summary>수치를 고칠 때마다 늘어난다.</summary>
    public static int Version { get; private set; }

    static JunBalance current;
    static readonly Zone plainZone = new Zone();

    /// <summary>지금 쓰는 밸런스.</summary>
    public static JunBalance Current
    {
        get
        {
            if (current != null) return current;
            current = Resources.Load<JunBalance>("JunBalance");
            if (current != null) return current;
            Debug.LogError("Resources에 JunBalance 에셋이 없어 기본 수치를 씁니다.");
            return current = CreateInstance<JunBalance>();
        }
    }

    /// <summary>하루가 seconds초 지났을 때 1초에 마르는 수분. 능력은 아직 곱하지 않았다.</summary>
    public float DrainAt(float seconds) => day.drain + day.drainGrowth * seconds + day.drainAccel * seconds * seconds;

    public Food FindFood(string id)
    {
        foreach (Food food in foods)
            if (string.Equals(food.id, id, StringComparison.OrdinalIgnoreCase)) return food;
        return null;
    }

    public Zone GetZone(int floor) => zones.Count == 0 ? plainZone : zones[Mathf.Clamp(floor, 0, zones.Count - 1)];

    void OnValidate()
    {
        Version++;
        day.menuEvery = Mathf.Max(1, day.menuEvery);
        mold.step.x = Mathf.Max(0.03f, mold.step.x);
        mold.step.y = Mathf.Max(mold.step.x, mold.step.y);
        mold.growSpeed = Mathf.Max(0.05f, mold.growSpeed);
        chain.every = Mathf.Max(1, chain.every);
        chain.waterEvery = Mathf.Max(1, chain.waterEvery);
        root.bite = Mathf.Max(0.02f, root.bite);
        root.range = Mathf.Max(0.5f, root.range);
        root.count = Mathf.Max(1, root.count);
        root.ease = Mathf.Max(0.05f, root.ease);
        root.yieldAt = Mathf.Clamp(root.yieldAt, 0f, 0.95f);
        mushroom.every = Mathf.Max(0.05f, mushroom.every);
    }
}
