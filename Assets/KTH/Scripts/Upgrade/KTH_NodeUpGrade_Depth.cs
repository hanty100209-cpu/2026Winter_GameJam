using System;
using UnityEngine;

/// <summary>곁가지가 갈라지는 깊이를 늘린다. 곁가지에서 또 곁가지가 돋는 단계 수다.</summary>
[Serializable]
public class KTH_NodeUpGrade_Depth : KTH_NodeUpGrade
{
    [Tooltip("늘어나는 단계 수")]
    [SerializeField, Min(1)] private int addDepth = 1;

    public override void Apply(KTH_MyceliumNetwork network)
    {
        network.Stats.AddEffect(new KTH_MyceliumUpgrade.Effect { stat = KTH_MyceliumStat.BranchDepth, add = addDepth });
    }
}
