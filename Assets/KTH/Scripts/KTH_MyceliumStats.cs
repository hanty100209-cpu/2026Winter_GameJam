using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 업그레이드로 바꿀 수 있는 균사 능력치.
/// 에셋에는 숫자로 저장되므로 기존 번호는 바꾸지 말고, 새 항목은 다음 번호로 추가한다.
/// </summary>
public enum KTH_MyceliumStat
{
    [InspectorName("사거리")] ShootLength = 0,
    [InspectorName("성장 속도")] GrowSpeed = 1,
    [InspectorName("줄기 굵기 (픽셀)")] Thickness = 2,
    [InspectorName("곁가지 확률")] BranchChance = 3,
    [InspectorName("곁가지 단계")] BranchDepth = 4,
    [InspectorName("더 나아갈 확률")] ContinueChance = 5,
    [InspectorName("더 나아가는 길이")] ContinueLength = 6,
    [InspectorName("벽에 꺾이는 횟수")] Bounces = 7,
    [InspectorName("감염 범위")] InfectionRange = 8,
    [InspectorName("수분 소모")] MoistureCost = 9,
    [InspectorName("싹틔움 확률")] SproutChance = 10,
    [InspectorName("자동 성장 속도 (유닛/초)")] AutoGrowSpeed = 11,
    [InspectorName("폭발적 성장 확률")] BurstChance = 12,
    [InspectorName("음식 추적 범위 (유닛)")] FoodSenseRange = 13,
    [InspectorName("자동 성장 주기 (초)")] AutoGrowInterval = 14,
    [InspectorName("추가 잔가지 확률")] SubBranchChance = 15,
    [InspectorName("포자 확률")] SporeChance = 16,
    [InspectorName("포자 폭발 위력 (유닛)")] SporePower = 17,
    [InspectorName("영양 획득량 (배율)")] NutritionGain = 18,
    [InspectorName("수분 획득량 (배율)")] MoistureGain = 19,
    [InspectorName("감염 속도 (배율)")] InfectionSpeed = 20,
    [InspectorName("개화 확률")] BloomChance = 21,
    [InspectorName("개화 범위 (유닛)")] BloomRange = 22,
    [InspectorName("즉시 완료 구간 (0.3이면 70%부터)")] InstantInfect = 23,
    [InspectorName("NPC 감염 (0보다 크면 가능)")] NpcInfection = 24,
    [InspectorName("음식을 뚫을 때 더 나아가는 길이 (유닛)")] PierceLength = 25
}

/// <summary>
/// 지금까지 얻은 업그레이드를 모아 최종 능력치를 계산한다.
/// 원본 설정 SO는 건드리지 않으므로 게임을 다시 시작하면 처음 상태로 돌아간다.
/// </summary>
public class KTH_MyceliumStats
{
    private readonly Dictionary<KTH_MyceliumUpgrade, int> levels = new Dictionary<KTH_MyceliumUpgrade, int>();
    private readonly Dictionary<KTH_MyceliumStat, float> added = new Dictionary<KTH_MyceliumStat, float>();
    private readonly Dictionary<KTH_MyceliumStat, float> percents = new Dictionary<KTH_MyceliumStat, float>();

    /// <summary>업그레이드가 적용된 직후 (업그레이드, 새 레벨).</summary>
    public event Action<KTH_MyceliumUpgrade, int> Upgraded;

    public int GetLevel(KTH_MyceliumUpgrade upgrade) => levels.GetValueOrDefault(upgrade);
    public bool CanApply(KTH_MyceliumUpgrade upgrade) => GetLevel(upgrade) < upgrade.MaxLevel;

    /// <summary>업그레이드를 한 단계 올린다. 이미 최대 레벨이면 false.</summary>
    public bool TryApply(KTH_MyceliumUpgrade upgrade)
    {
        if (!CanApply(upgrade)) return false;

        int level = GetLevel(upgrade) + 1;
        levels[upgrade] = level;
        foreach (KTH_MyceliumUpgrade.Effect effect in upgrade.Effects) AddEffect(effect);
        Upgraded?.Invoke(upgrade, level);
        return true;
    }

    /// <summary>레벨과 상관없이 효과 하나를 바로 더한다. 증강 노드가 쓴다.</summary>
    public void AddEffect(KTH_MyceliumUpgrade.Effect effect)
    {
        added[effect.stat] = added.GetValueOrDefault(effect.stat) + effect.add;
        percents[effect.stat] = percents.GetValueOrDefault(effect.stat) + effect.percent;
    }

    /// <summary>증강 노드가 더한 효과를 모두 지운다. TryApply로 얻은 업그레이드는 남는다.</summary>
    public void ClearNodeEffects()
    {
        added.Clear();
        percents.Clear();
        foreach (KeyValuePair<KTH_MyceliumUpgrade, int> entry in levels)
        {
            for (int i = 0; i < entry.Value; i++)
            {
                foreach (KTH_MyceliumUpgrade.Effect effect in entry.Key.Effects) AddEffect(effect);
            }
        }
    }

    /// <summary>최종값 = (기본값 + 더하기 합) x (1 + 퍼센트 합 / 100). 음수가 되지는 않는다.</summary>
    public float Get(KTH_MyceliumStat stat, float baseValue)
    {
        float value = (baseValue + added.GetValueOrDefault(stat)) * (1f + percents.GetValueOrDefault(stat) / 100f);
        return Mathf.Max(0f, value);
    }

    public int GetInt(KTH_MyceliumStat stat, int baseValue) => Mathf.RoundToInt(Get(stat, baseValue));
}
