using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 노드가 올려 주는 능력. 능력치 여러 개를 한꺼번에 올릴 수 있다.
/// 단계마다 오르는 양이 다르면 '단계별 %'를 쓴다. 설명에 {n}을 넣으면 다음 단계의 %로 바뀐다.
/// </summary>
[Serializable]
public class JunNodePower : KTH_NodeUpGrade
{
    [Serializable]
    public struct Effect
    {
        [JunLabel("능력")] public KTH_MyceliumStat stat;
        [JunLabel("더하기 (단계마다)")] public float add;
        [JunLabel("% (단계마다)")] public float percent;
    }

    public List<Effect> effects = new List<Effect> { new Effect() };
    [Tooltip("첫 번째 능력이 단계마다 오르는 %. 비워 두면 위의 %를 쓴다")]
    public List<float> steps = new List<float>();

    public override void Apply(KTH_MyceliumNetwork network, int level)
    {
        foreach (Effect effect in effects) network.Stats.AddNodeEffect(effect.stat, effect.add * level, effect.percent * level);
        if (effects.Count > 0 && steps.Count > 0) network.Stats.AddNodeEffect(effects[0].stat, 0f, SumSteps(level));
    }

    public override string Describe(string text, int level)
    {
        if (steps.Count == 0) return text;
        if (level >= steps.Count) return text.Replace("{n}", SumSteps(level).ToString("0.#"));
        return text.Replace("{n}", steps[level].ToString("0.#"));
    }

    /// <summary>첫 번째 능력이 이 노드로 모두 얼마나 올랐는지.</summary>
    public override string DescribeAmount(int level)
    {
        if (steps.Count > 0) return $"{SumSteps(level):0.#}%";
        if (effects.Count == 0) return "";
        Effect effect = effects[0];
        if (effect.percent != 0f) return $"{Mathf.Abs(effect.percent * level):0.#}%";
        return effect.stat switch
        {
            KTH_MyceliumStat.StartMoisture => $"{effect.add * level:0.#}",
            KTH_MyceliumStat.RootCount => $"{effect.add * level:0.#}가닥",
            KTH_MyceliumStat.ComboTime => $"{effect.add * level:0.#}초",
            _ => $"{effect.add * level * 100f:0.#}%" // 확률은 0.15가 15%이다
        };
    }

    private float SumSteps(int level)
    {
        float sum = 0f;
        for (int i = 0; i < Mathf.Min(level, steps.Count); i++) sum += steps[i];
        return sum;
    }
}
