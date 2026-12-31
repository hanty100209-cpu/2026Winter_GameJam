using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 업그레이드로 바꿀 수 있는 균사 능력치.
/// 에셋에는 숫자로 저장되므로 기존 번호는 바꾸지 말고, 새 항목은 다음 번호로 추가한다.
/// </summary>
public enum KTH_MyceliumStat
{
    [InspectorName("줄기 길이")] ShootLength = 0,
    [InspectorName("줄기 속도")] GrowSpeed = 1,
    [InspectorName("줄기 굵기 (픽셀)")] Thickness = 2,
    [InspectorName("가지 확률")] BranchChance = 3,
    [InspectorName("튕기는 횟수")] Bounces = 7,
    [InspectorName("감염 범위")] InfectionRange = 8,
    [InspectorName("수분이 마르는 속도")] MoistureCost = 9,
    [InspectorName("추가 성장 확률 (1이면 항상)")] SproutChance = 10,
    [InspectorName("자동 성장 속도")] AutoGrowSpeed = 11,
    [InspectorName("폭발적 성장 확률")] BurstChance = 12,
    [InspectorName("잔가지 확률")] SubBranchChance = 15,
    [InspectorName("포자가 생길 확률")] SporeChance = 16,
    [InspectorName("영양 획득 (배율)")] NutritionGain = 18,
    [InspectorName("음식에서 얻는 수분 (배율, 처음 0)")] MoistureGain = 19,
    [InspectorName("감염 속도 (배율)")] InfectionSpeed = 20,
    [InspectorName("음식 폭발 확률")] BloomChance = 21,
    [InspectorName("음식 폭발 범위")] BloomRange = 22,
    [InspectorName("빠른 감염 (0.3이면 70%부터)")] InstantInfect = 23,
    [InspectorName("쥐 감염 (0보다 크면 가능)")] NpcInfection = 24,
    [InspectorName("뿌리 사용 (0보다 크면 가능)")] RootOn = 26,
    [InspectorName("뿌리 가닥 수")] RootCount = 27,
    [InspectorName("뿌리 거리")] RootRange = 28,
    [InspectorName("뿌리가 쓰는 수분")] RootCost = 29,
    [InspectorName("추가 성장 길이")] SproutLength = 30,
    [InspectorName("튕기기+ (0보다 크면 가능)")] BounceBoost = 31,
    [InspectorName("포자 수분")] SporeWater = 32,
    [InspectorName("포자 폭발 (0보다 크면 가능)")] SporeBurst = 33,
    [InspectorName("포자 폭발 방향 단계")] SporeWays = 34,
    [InspectorName("포자 폭발 길이")] SporeLength = 35,
    [InspectorName("유도 포자 (0보다 크면 가능)")] SporeHoming = 36,
    [InspectorName("포자 폭발+ (0보다 크면 가능)")] SporeChain = 37,
    [InspectorName("버섯이 자랄 확률")] MushroomChance = 39,
    [InspectorName("버섯이 뿜는 포자 (배율)")] MushroomSpores = 40,
    [InspectorName("버섯 폭발 (0보다 크면 가능)")] MushroomBlast = 41,
    [InspectorName("연쇄마다 영양 (0.05면 5%)")] ComboBonus = 42,
    [InspectorName("연쇄마다 줄기 속도 (0.1이면 10%)")] ComboSpeed = 43,
    [InspectorName("연쇄가 이어지는 시간")] ComboTime = 44,
    [InspectorName("연쇄 수분 (0보다 크면 가능)")] ComboWater = 45,
    [InspectorName("대감염: 폭발에 감염되면 바로 많이 썩음 (0보다 크면 가능)")] BlastInfect = 46,
    [InspectorName("시작 수분")] StartMoisture = 47,
    [InspectorName("천천히 번지는 속도 (배율)")] CreepSpeed = 48,
    [InspectorName("연쇄 폭발: 버섯과 포자가 서로 터뜨림 (0보다 크면 가능)")] ChainBlast = 49,
    [InspectorName("뿌리가 벽을 파는 힘")] RootPower = 50,
    [InspectorName("뿌리+: 뿌리를 내릴 때 충격파 (0보다 크면 가능)")] RootBlast = 51,
    [InspectorName("잔가지에서도 잇기 (0보다 크면 가능)")] TwigGrab = 52
}

/// <summary>
/// 지금까지 얻은 업그레이드를 모아 최종 능력치를 계산한다.
/// 원본 설정 SO는 건드리지 않으므로 게임을 다시 시작하면 처음 상태로 돌아간다.
/// </summary>
public class KTH_MyceliumStats
{
    private readonly Dictionary<KTH_MyceliumStat, float> added = new Dictionary<KTH_MyceliumStat, float>();
    private readonly Dictionary<KTH_MyceliumStat, float> percents = new Dictionary<KTH_MyceliumStat, float>();
    private readonly Dictionary<KTH_MyceliumStat, float> nodeAdded = new Dictionary<KTH_MyceliumStat, float>(); // 증강 노드가 더한 값
    private readonly Dictionary<KTH_MyceliumStat, float> nodePercents = new Dictionary<KTH_MyceliumStat, float>();
    private readonly Dictionary<KTH_MyceliumStat, float> boosts = new Dictionary<KTH_MyceliumStat, float>(); // 잠깐 걸리는 퍼센트

    /// <summary>노드와 상관없이 효과 하나를 바로 더한다. 노드를 다시 계산해도 지워지지 않는다.</summary>
    public void AddEffect(KTH_MyceliumStat stat, float add, float percent = 0f)
    {
        added[stat] = added.GetValueOrDefault(stat) + add;
        percents[stat] = percents.GetValueOrDefault(stat) + percent;
    }

    /// <summary>증강 노드의 효과를 더한다.</summary>
    public void AddNodeEffect(KTH_MyceliumStat stat, float add, float percent)
    {
        nodeAdded[stat] = nodeAdded.GetValueOrDefault(stat) + add;
        nodePercents[stat] = nodePercents.GetValueOrDefault(stat) + percent;
    }

    /// <summary>증강 노드가 더한 효과를 모두 지운다. 다른 곳에서 더한 효과는 남는다.</summary>
    public void ClearNodeEffects()
    {
        nodeAdded.Clear();
        nodePercents.Clear();
    }

    /// <summary>잠깐 동안 퍼센트를 더한다. 0이면 없앤다.</summary>
    public void SetBoost(KTH_MyceliumStat stat, float percent) => boosts[stat] = percent;

    /// <summary>최종값 = (기본값 + 더하기 합) x (1 + 퍼센트 합 / 100). 음수가 되지는 않는다.</summary>
    public float Get(KTH_MyceliumStat stat, float baseValue)
    {
        float percent = percents.GetValueOrDefault(stat) + nodePercents.GetValueOrDefault(stat) + boosts.GetValueOrDefault(stat);
        return Mathf.Max(0f, (baseValue + added.GetValueOrDefault(stat) + nodeAdded.GetValueOrDefault(stat)) * (1f + percent / 100f));
    }

    /// <summary>0보다 크면 켜지는 능력을 가졌는지.</summary>
    public bool Has(KTH_MyceliumStat stat) => Get(stat, 0f) > 0f;

    public int GetInt(KTH_MyceliumStat stat, int baseValue) => Mathf.RoundToInt(Get(stat, baseValue));
}
