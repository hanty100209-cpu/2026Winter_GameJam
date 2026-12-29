using System;
using UnityEngine;

/// <summary>균사를 한 번에 쏠 수 있는 길이(사거리)를 늘린다.</summary>
[Serializable]
public class KTH_NodeUpGrade_Length : KTH_NodeUpGrade
{
    [Tooltip("길어지는 퍼센트. 20이면 +20%")]
    [SerializeField, Min(0f)] private float addPercent = 20f;

    public override void Apply(KTH_MyceliumNetwork network)
    {
        network.Stats.AddEffect(new KTH_MyceliumUpgrade.Effect { stat = KTH_MyceliumStat.ShootLength, percent = addPercent });
    }
}
