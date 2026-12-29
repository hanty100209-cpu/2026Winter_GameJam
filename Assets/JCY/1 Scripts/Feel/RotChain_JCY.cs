using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 연쇄 이펙트. 음식이 짧은 간격으로 이어서 다 썩으면 연쇄 수가 글자로 뜨고, 터지는 소리가 한 음씩 높아진다.
    /// 연쇄 포식 노드(NodeUpGrade_ChainFeast_JCY)를 열기 전에는 재화에 영향이 없다.
    /// </summary>
    [DisallowMultipleComponent]
    public class RotChain_JCY : MonoBehaviour
    {
        [Tooltip("이 시간(초) 안에 다음 음식이 다 썩으면 연쇄가 이어진다.")]
        [SerializeField, Min(0.1f)] private float window = 2f;

        private KTH_FoodManager foods;
        private float lastTime = float.NegativeInfinity;
        private float feastPercent;
        private float maxFeastPercent;

        /// <summary>지금 이어지고 있는 연쇄 수. 첫 음식이 1이다.</summary>
        public static int Count { get; private set; }

        /// <summary>연쇄 2부터 연쇄마다 영양을 percent씩 더 준다. maxPercent를 넘지 않는다. 연쇄 포식 노드가 부른다.</summary>
        public void SetFeast(float percent, float maxPercent)
        {
            feastPercent = percent;
            maxFeastPercent = maxPercent;
        }

        private void Start()
        {
            Count = 0;
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += OnFullyInfected;
        }

        private void OnDestroy()
        {
            if (foods != null) foods.FullyInfected -= OnFullyInfected;
        }

        private void OnFullyInfected(KTH_Food food)
        {
            Count = Time.time - lastTime <= window ? Count + 1 : 1;
            lastTime = Time.time;
            if (Count < 2) return;

            Bounds bounds = food.GetComponent<SpriteRenderer>().bounds;
            HudFeel_JCY.ShowPopup(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z), $"연쇄 x{Count}", Mathf.Min(22f + Count * 2f, 36f));
            Feast(food);
        }

        // 기본 영양은 음식이 이미 주었으므로 늘어난 만큼만 더 준다.
        private void Feast(KTH_Food food)
        {
            KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
            if (feastPercent <= 0f || currency == null) return;
            float percent = Mathf.Min(feastPercent * (Count - 1), maxFeastPercent);
            float nutrition = foods.GetReward(food.FoodId, food).nutrition * foods.GetGain(KTH_Currency.Nutrition);
            currency.Add(KTH_Currency.Nutrition, nutrition * percent / 100f);
        }
    }
}
