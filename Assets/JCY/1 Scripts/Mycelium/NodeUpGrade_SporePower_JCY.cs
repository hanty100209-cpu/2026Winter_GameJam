using System;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 포자 폭발 위력 능력. 포자가 터질 때 퍼지는 가지가 길어진다.
    /// 업그레이드 노드에 넣으면 레벨이 오를 때마다 퍼센트가 더해진다.
    /// </summary>
    [Serializable]
    public class NodeUpGrade_SporePower_JCY : KTH_NodeUpGrade
    {
        [Tooltip("길어지는 퍼센트. 20이면 +20%.")]
        [SerializeField, Min(0f)] private float addPercent = 20f;

        public override void Clear(KTH_MyceliumNetwork network)
        {
            if (network.TryGetComponent(out MyceliumGrowth_JCY growth)) growth.ClearNodeEffects();
        }

        public override void Apply(KTH_MyceliumNetwork network)
        {
            // 씬에 미리 붙여 둔 것이 있으면 그 수치를 그대로 쓴다.
            if (!network.TryGetComponent(out MyceliumGrowth_JCY growth))
            {
                growth = network.gameObject.AddComponent<MyceliumGrowth_JCY>();
            }
            growth.AddBurstLengthPercent(addPercent);
        }
    }
}
