using System;
using UnityEngine;

/// <summary>균사 능력치를 올리는 능력. 효과를 여러 개 넣을 수 있다.</summary>
[Serializable]
public class KTH_NodeUpGrade_Stat : KTH_NodeUpGrade
{
    [SerializeField] private KTH_MyceliumUpgrade.Effect[] effects = Array.Empty<KTH_MyceliumUpgrade.Effect>();

    public KTH_NodeUpGrade_Stat() { }

    public KTH_NodeUpGrade_Stat(params KTH_MyceliumUpgrade.Effect[] effects)
    {
        this.effects = effects;
    }

    public override void Apply(KTH_MyceliumNetwork network)
    {
        foreach (KTH_MyceliumUpgrade.Effect effect in effects) network.Stats.AddEffect(effect);
    }
}
