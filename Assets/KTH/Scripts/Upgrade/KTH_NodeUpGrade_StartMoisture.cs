using System;
using UnityEngine;

/// <summary>수분을 바로 준다. 처음부터 진화된 노드에 넣으면 시작 수분이 그만큼 늘어난다.</summary>
[Serializable]
public class KTH_NodeUpGrade_StartMoisture : KTH_NodeUpGrade
{
    [Tooltip("받는 수분")]
    [SerializeField, Min(0)] private int addMoisture = 20;

    // 받은 수분은 거둬들이지 않으므로, 영양까지 돌려주면 수분을 끝없이 얻을 수 있다.
    public override bool IsRefundable => false;

    public override void Apply(KTH_MyceliumNetwork network)
    {
        if (KTH_CurrencyManager.Instance != null) KTH_CurrencyManager.Instance.Add(KTH_Currency.Moisture, addMoisture);
    }
}
