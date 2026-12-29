using System;
using UnityEngine;

namespace JCY
{
    /// <summary>도미노 능력. 음식이 터지며 뻗은 가지에 감염된 음식이 끝까지 빠르게 썩는다. 개화 노드가 있어야 가지가 나온다.</summary>
    [Serializable]
    public class NodeUpGrade_Domino_JCY : KTH_NodeUpGrade
    {
        [Tooltip("음식이 썩는 속도 (유닛/초).")]
        [SerializeField, Min(0.1f)] private float rushSpeed = 1.5f;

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
            foodBurst.SetRushSpeed(rushSpeed);
        }
    }
}
