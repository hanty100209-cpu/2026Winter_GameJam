using System;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 음식 폭발 범위 능력. 음식이 터질 때 뻗는 가지가 길어진다.
    /// 업그레이드 노드에 넣으면 레벨이 오를 때마다 퍼센트가 더해진다.
    /// </summary>
    [Serializable]
    public class NodeUpGrade_FoodBurstRange_JCY : KTH_NodeUpGrade
    {
        [Tooltip("길어지는 퍼센트. 20이면 +20%.")]
        [SerializeField, Min(0f)] private float addPercent = 20f;

        public override void Clear(KTH_MyceliumNetwork network)
        {
            if (network.TryGetComponent(out FoodBurst_JCY foodBurst)) foodBurst.ClearNodeEffects();
        }

        public override void Apply(KTH_MyceliumNetwork network)
        {
            // 씬에 미리 붙여 둔 것이 있으면 그 수치를 그대로 쓴다.
            if (!network.TryGetComponent(out FoodBurst_JCY foodBurst))
            {
                foodBurst = network.gameObject.AddComponent<FoodBurst_JCY>();
            }
            foodBurst.AddLengthPercent(addPercent);
        }
    }
}
