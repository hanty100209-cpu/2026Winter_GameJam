using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 연쇄 이펙트. 음식이 짧은 간격으로 이어서 다 썩으면 연쇄 수가 글자로 뜨고, 터지는 소리가 한 음씩 높아진다.
    /// 보이고 들리기만 하고 재화에는 영향이 없다.
    /// </summary>
    [DisallowMultipleComponent]
    public class RotChain_JCY : MonoBehaviour
    {
        [Tooltip("이 시간(초) 안에 다음 음식이 다 썩으면 연쇄가 이어진다.")]
        [SerializeField, Min(0.1f)] private float window = 2f;

        private KTH_FoodManager foods;
        private float lastTime = float.NegativeInfinity;

        /// <summary>지금 이어지고 있는 연쇄 수. 첫 음식이 1이다.</summary>
        public static int Count { get; private set; }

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
        }
    }
}
