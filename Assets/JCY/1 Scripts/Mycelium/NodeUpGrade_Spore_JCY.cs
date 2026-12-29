using System;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 포자 능력. 증강 노드에 넣으면 그 노드를 진화시켰을 때부터 마디에서 포자가 나온다.
    /// 업그레이드 노드에 넣으면 레벨이 오를 때마다 확률이 더해진다.
    /// </summary>
    [Serializable]
    public class NodeUpGrade_Spore_JCY : KTH_NodeUpGrade
    {
        [Tooltip("마디가 생길 때 포자가 나올 확률에 더하는 값. 0.5면 50%.")]
        [SerializeField, Range(0f, 1f)] private float sporeChance = 0.5f;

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
            growth.AddSporeChance(sporeChance);
        }
    }
}
