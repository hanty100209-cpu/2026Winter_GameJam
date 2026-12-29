using System;
using System.Reflection;
using JCY;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>
    /// 렉을 줄이려고 JCY의 이펙트가 만드는 양을 줄인다. JCY의 스크립트는 고치지 않고 플레이 중인 설정값만 바꾼다.
    /// </summary>
    [Serializable]
    public class FxBudget_HTY
    {
        [Tooltip("균사에서 떠오르는 가루가 1초에 나오는 최대 수. 가루 하나마다 균사 전체를 여러 번 훑으므로, 균사가 많이 자랐을 때 렉에 영향이 크다")]
        [SerializeField, Min(0f)] float maxRate = 5f;
        [Tooltip("다 썩은 음식에서 튀고 흘러내리는 방울의 양. 1이면 JCY가 정한 그대로다")]
        [SerializeField, Range(0f, 1f)] float leakAmount = 0.4f;

        // JsonUtility는 이름이 같은 값만 덮어쓰므로 AmbientSpores_JCY의 maxRate와 이름이 같아야 한다.
        [Serializable]
        class SporeRate
        {
            public float maxRate;
        }

        public void Apply(KTH_MyceliumNetwork network)
        {
            if (network.TryGetComponent(out AmbientSpores_JCY spores))
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new SporeRate { maxRate = maxRate }), spores);
            // 다음 날에 KthLink_HTY가 새로 붙일 때도 이 값이 함께 옮겨진다.
            if (network.TryGetComponent(out FoodLeak_JCY leak) && GetField(leak, "liquids")?.GetValue(leak) is FoodLiquid_JCY[] liquids)
            {
                foreach (FoodLiquid_JCY liquid in liquids)
                {
                    Reduce(liquid, "dropCount");
                    Reduce(liquid, "dribbleCount");
                }
            }
        }

        void Reduce(FoodLiquid_JCY liquid, string fieldName)
        {
            FieldInfo field = GetField(liquid, fieldName);
            if (field?.GetValue(liquid) is int count) field.SetValue(liquid, Mathf.RoundToInt(count * leakAmount));
        }

        static FieldInfo GetField(object owner, string fieldName) =>
            owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
    }
}
