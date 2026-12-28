using System;
using UnityEngine;

/// <summary>균사가 자라는 속도를 늘린다.</summary>
[Serializable]
public class KTH_NodeUpGrade_Speed : KTH_NodeUpGrade
{
    [Tooltip("빨라지는 퍼센트. 30이면 +30%")]
    [SerializeField, Min(0f)] private float addPercent = 30f;

    public override void Apply(KTH_MyceliumNetwork network)
    {
        network.Stats.AddEffect(new KTH_MyceliumUpgrade.Effect { stat = KTH_MyceliumStat.GrowSpeed, percent = addPercent });
    }
}
