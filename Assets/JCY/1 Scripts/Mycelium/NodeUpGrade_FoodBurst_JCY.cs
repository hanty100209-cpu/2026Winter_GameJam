using System;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 음식 폭발 능력. 증강 노드에 넣으면 그 노드를 진화시켰을 때부터 다 썩은 음식이 터지며 가지를 뻗는다.
    /// 업그레이드 노드에 넣으면 레벨이 오를 때마다 가지 수가 더해진다.
    /// </summary>
    [Serializable]
    public class NodeUpGrade_FoodBurst_JCY : KTH_NodeUpGrade
    {
        [Tooltip("음식이 터질 때 나오는 가지 수에 더하는 값.")]
        [SerializeField, Min(1)] private int branchCount = 9;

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
            foodBurst.AddBranches(branchCount);
        }
    }
}
