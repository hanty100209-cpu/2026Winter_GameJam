using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JCY
{
    /// <summary>
    /// 씬의 모든 음식에 썩을 때의 특별한 규칙(FoodTrait_JCY)을 붙이고 돌린다. 플레이 중에 새로 생긴 음식에도 붙는다.
    /// 균사가 있는 씬이면 자동으로 붙으므로 씬에 없어도 된다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KTH_MyceliumNetwork))]
    public class FoodTraits_JCY : MonoBehaviour
    {
        public static readonly Color SporeColor = new Color32(0xf0, 0xd5, 0x8a, 0xff);
        public static readonly Color JuiceColor = new Color32(0xe4, 0x4a, 0x30, 0xff);
        public static readonly Color WaterColor = new Color32(0x9c, 0xd8, 0xf0, 0xff);
        private static readonly Color BlockedColor = new Color32(0xb8, 0xb8, 0xb0, 0xff);
        private static readonly Color CrackColor = new Color32(0x4a, 0x38, 0x2c, 0xff);

        private const int CrackOrder = 2; // 음식(0)보다 위, 균사(10)보다 아래.
        private const int CrackPoints = 6;

        // 규칙이 없는 음식은 값이 null이다.
        private readonly Dictionary<KTH_Food, FoodTrait_JCY> traits = new Dictionary<KTH_Food, FoodTrait_JCY>();
        private readonly List<KTH_Food> removed = new List<KTH_Food>();
        private BurstEffect_JCY effect;
        private Material crackMaterial;

        public KTH_MyceliumNetwork Network { get; private set; }
        public KTH_FoodManager Foods { get; private set; }

        /// <summary>마지막으로 균사를 쏜 위치.</summary>
        public Vector2 LastShot { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AttachToEveryScene()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            foreach (KTH_MyceliumNetwork target in FindObjectsByType<KTH_MyceliumNetwork>(FindObjectsSortMode.None))
            {
                if (!target.TryGetComponent(out FoodTraits_JCY _)) target.gameObject.AddComponent<FoodTraits_JCY>();
            }
        }

        private void Awake()
        {
            Network = GetComponent<KTH_MyceliumNetwork>();
            Foods = KTH_FoodManager.Instance;
            LastShot = transform.position;
            if (!TryGetComponent(out effect)) effect = gameObject.AddComponent<BurstEffect_JCY>();
            crackMaterial = new Material(Shader.Find("Sprites/Default"));
            Network.Shot += OnShot;
        }

        private void OnDestroy()
        {
            Network.Shot -= OnShot;
            foreach (FoodTrait_JCY trait in traits.Values) trait?.End();
            Destroy(crackMaterial);
        }

        private void OnShot(Vector2 position) => LastShot = position;

        private void Update()
        {
            if (Foods == null) return;
            foreach (KTH_Food food in Foods.Foods)
            {
                if (!traits.ContainsKey(food)) Add(food);
            }

            foreach (KeyValuePair<KTH_Food, FoodTrait_JCY> entry in traits)
            {
                if (entry.Key == null) removed.Add(entry.Key); // 쥐가 먹었거나 새것으로 바뀌었다
                else if (entry.Value != null && !entry.Key.IsFullyInfected && entry.Key.isActiveAndEnabled) entry.Value.Tick();
            }
            foreach (KTH_Food food in removed)
            {
                traits[food]?.End();
                traits.Remove(food);
            }
            removed.Clear();
        }

        private void Add(KTH_Food food)
        {
            FoodTrait_JCY trait = FoodTrait_JCY.Create(food.FoodId);
            traits.Add(food, trait);
            if (trait == null) return;
            trait.Init(this, food);
            food.OnFullyInfected.AddListener(trait.End);
        }

        // ---------- 규칙이 쓰는 도우미 ----------

        /// <summary>reach 안에 있는 다 썩은 음식의 수.</summary>
        public int CountRotten(Vector2 center, float reach)
        {
            int count = 0;
            foreach (KTH_Food food in Foods.Foods)
            {
                if (food.IsFullyInfected && Vector2.Distance(food.transform.position, center) <= reach) count++;
            }
            return count;
        }

        public void GiveMoisture(float amount)
        {
            KTH_CurrencyManager currency = KTH_CurrencyManager.Instance;
            if (currency != null) currency.Add(KTH_Currency.Moisture, amount * Foods.GetGain(KTH_Currency.Moisture));
        }

        /// <summary>막혀서 감염되지 않았다는 표시. 작은 회색 먼지가 난다.</summary>
        public void ShowBlocked(Vector2 point) => effect.Puff(point, 10, 1.6f, 0.04f, BlockedColor);

        /// <summary>특별한 효과가 발동했다는 표시. 가루가 터지고 고리가 퍼진다.</summary>
        public void ShowTriggered(Vector2 point, Color color)
        {
            effect.Puff(point, 26, 3f, 0.1f, color);
            effect.Ring(point, 0.9f, 0.35f, color);
        }

        /// <summary>from에서 center 쪽으로 삐뚤빼뚤한 금을 그린다.</summary>
        public GameObject DrawCrack(Vector2 from, Vector2 center, float length)
        {
            var crack = new GameObject("Crack_JCY") { layer = gameObject.layer };
            var line = crack.AddComponent<LineRenderer>();
            line.sharedMaterial = crackMaterial;
            line.startColor = line.endColor = CrackColor;
            line.startWidth = 0.06f;
            line.endWidth = 0.02f;
            line.sortingOrder = CrackOrder;
            line.positionCount = CrackPoints;

            Vector2 direction = (center - from).normalized;
            Vector2 side = Vector2.Perpendicular(direction);
            for (int i = 0; i < CrackPoints; i++)
            {
                float zigzag = i == 0 ? 0f : (i % 2 == 0 ? 1f : -1f) * Random.Range(0.04f, 0.11f);
                Vector2 point = from + direction * (length * i / (CrackPoints - 1)) + side * zigzag;
                line.SetPosition(i, new Vector3(point.x, point.y, transform.position.z));
            }
            return crack;
        }
    }
}
