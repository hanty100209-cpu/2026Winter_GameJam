using System;
using UnityEngine;

namespace JCY
{
    /// <summary>연쇄 포식 능력. 음식을 이어서 썩히면 연쇄가 길수록 영양을 더 받는다.</summary>
    [Serializable]
    public class NodeUpGrade_ChainFeast_JCY : KTH_NodeUpGrade
    {
        [Tooltip("연쇄 2부터 연쇄마다 더 받는 영양 퍼센트.")]
        [SerializeField, Min(0f)] private float addPercent = 20f;
        [Tooltip("더 받는 영양의 최대 퍼센트.")]
        [SerializeField, Min(0f)] private float maxPercent = 100f;

        public override void Clear(KTH_MyceliumNetwork network)
        {
            if (network.TryGetComponent(out RotChain_JCY chain)) chain.SetFeast(0f, 0f);
        }

        public override void Apply(KTH_MyceliumNetwork network)
        {
            // 씬에 미리 붙여 둔 것이 있으면 그것을 그대로 쓴다.
            if (!network.TryGetComponent(out RotChain_JCY chain))
            {
                chain = network.gameObject.AddComponent<RotChain_JCY>();
            }
            chain.SetFeast(addPercent, maxPercent);
        }
    }
}
