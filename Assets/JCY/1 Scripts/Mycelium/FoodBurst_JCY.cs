using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 음식이 완전히 썩어 터질 때(FoodPop_JCY) 그 둘레로 가지가 사방에 뻗는다.
    /// 음식 폭발 노드(NodeUpGrade_FoodBurst_JCY)를 진화시키기 전에는 가지 수가 0이라 터지지 않는다.
    /// 노드가 자동으로 붙여 주므로 씬에 없어도 된다. 수치를 바꾸고 싶을 때만 균사 오브젝트에 미리 붙인다.
    /// </summary>
    [RequireComponent(typeof(BranchBurst_JCY), typeof(BurstEffect_JCY))]
    public class FoodBurst_JCY : MonoBehaviour
    {
        [Tooltip("가지의 길이. 최소, 최대.")]
        [SerializeField] private Vector2 branchLength = new Vector2(1f, 1.8f);
        [Tooltip("음식 너비의 이 비율만큼 가지가 더 길어진다. 큰 음식일수록 멀리 뻗는다.")]
        [SerializeField, Min(0f)] private float lengthPerFoodWidth = 0.3f;
        [SerializeField] private Color dustColor = new Color32(0xa9, 0xd9, 0x8a, 0xff);

        private BranchBurst_JCY burst;
        private BurstEffect_JCY effect;
        private int branchCount;
        private float lengthPercent;
        private float rushSpeed;

        /// <summary>터질 때 나오는 가지 수를 늘린다. 음식 폭발 노드가 부른다.</summary>
        public void AddBranches(int amount) => branchCount = Mathf.Max(0, branchCount + amount);

        /// <summary>터질 때 뻗는 가지를 늘린다. 20이면 +20%. 음식 폭발 범위 노드가 부른다.</summary>
        public void AddLengthPercent(float amount) => lengthPercent = Mathf.Max(0f, lengthPercent + amount);

        /// <summary>터진 가지에 감염된 음식이 이 속도(유닛/초)로 끝까지 썩게 한다. 도미노 노드가 부른다.</summary>
        public void SetRushSpeed(float speed) => rushSpeed = Mathf.Max(0f, speed);

        /// <summary>노드가 더한 값을 모두 지운다.</summary>
        public void ClearNodeEffects()
        {
            branchCount = 0;
            lengthPercent = 0f;
            rushSpeed = 0f;
        }

        private void Awake()
        {
            burst = GetComponent<BranchBurst_JCY>();
            effect = GetComponent<BurstEffect_JCY>();
            FoodPop_JCY.Popped += Explode;
        }

        private void OnDestroy() => FoodPop_JCY.Popped -= Explode;

        private void Explode(KTH_Food food, float power)
        {
            if (branchCount == 0) return;

            Bounds bounds = food.GetComponent<SpriteRenderer>().bounds;
            Vector2 center = bounds.center;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.y);

            Vector2 length = branchLength + Vector2.one * (bounds.size.x * lengthPerFoodWidth);
            length *= 1f + lengthPercent / 100f;
            burst.Burst(center, branchCount, length, radius * 0.85f, food, rushSpeed);

            effect.Puff(center, 70, 7f, radius, dustColor);
            effect.Ring(center, radius * 2.6f, 0.45f, dustColor);
            effect.Ring(center, radius * 1.8f, 0.3f, Color.white);
            MyceliumSound_JCY.Play(MyceliumSfx_JCY.FoodBurst);
        }
    }
}
