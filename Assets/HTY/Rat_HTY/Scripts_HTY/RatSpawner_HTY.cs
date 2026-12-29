using System.Collections.Generic;
using System.Linq;
using HTY.Juice;
using JCY;
using UnityEngine;

namespace HTY.Rat
{
    /// <summary>
    /// 냉장고 선반 위에 쥐(Rat_JCY)를 풀어 놓는다. 아래쪽에 몰려 있고 위로 갈수록 드물다.
    /// 쥐는 자기 선반의 음식을 갉아먹어 없애지만, 균사에 닿으면 감염되어 음식에 감염을 퍼뜨린다.
    /// Rat_JCY는 음식의 높이를 가리지 않으므로, 쥐마다 자기 선반의 음식을 하나씩 정해 주고 나머지는 맡아 두어 노리지 못하게 한다.
    /// </summary>
    [DefaultExecutionOrder(-100)] // 쥐가 음식을 찾기 전에 맡아 둔다.
    public class RatSpawner_HTY : MonoBehaviour
    {
        const float SearchInterval = 0.5f; // 먹을 음식이 없을 때 다시 찾아보는 간격 (초)
        const float StandHeight = 0.8f; // 음식의 바닥이 선반에서 이 거리 안이면 그 선반에 놓인 것으로 본다

        [SerializeField] Rat_JCY ratPrefab;
        [Tooltip("비워 두면 씬에서 찾는다")]
        [SerializeField] KTH_MyceliumNetwork network;

        [Header("배치")]
        [SerializeField, Min(0)] int count = 14;
        [Tooltip("쥐가 나오는 가장 낮은 높이와 가장 높은 높이. 균사가 시작하는 맨 위 칸은 빼 둔다")]
        [SerializeField] Vector2 heightRange = new Vector2(-50f, 40f);
        [Tooltip("냉장고 바닥. x는 왼쪽 끝, y는 바닥 높이, z는 오른쪽 끝")]
        [SerializeField] Vector3 floor = new Vector3(-24.3f, -49.2f, 24.3f);
        [Tooltip("아래쪽으로 몰리는 정도. 1이면 고르게 퍼지고, 클수록 아래에 몰린다")]
        [SerializeField, Min(1f)] float bottomBias = 3f;
        [Tooltip("쥐 한 마리가 차지하는 선반 길이. 이보다 짧은 선반에도 한 마리는 나온다")]
        [SerializeField, Min(1f)] float shelfPerRat = 10f;
        [Tooltip("선반 끝에서 이만큼 안쪽으로만 다닌다")]
        [SerializeField, Min(0f)] float edgeMargin = 1.2f;
        [Tooltip("선반에서 다니는 앞뒤 위치 (z). 음식은 0에 있다")]
        [SerializeField] Vector2 depthRange = new Vector2(0.4f, 1.6f);

        [Header("먹기")]
        [Tooltip("하루가 시작하고 처음 먹으러 가기까지의 시간 (초). 최소, 최대")]
        [SerializeField] Vector2 firstMealTime = new Vector2(12f, 40f);

        [Header("감염")]
        [Tooltip("켜면 처음부터 균사로 쥐를 감염시킬 수 있다. 쥐 감염 특성이 증강 트리에 생기면 끈다")]
        [SerializeField] bool startWithInfection = true;

        class Resident
        {
            public Rat_JCY rat;
            public KTH_InfectableNpc infection;
            public Bounds shelf;
            public float homeX;
            public float mealTime; // 이 시간부터 먹으러 간다
            public KTH_Food food;  // 지금 먹도록 정해 준 음식
            public RatFood_JCY ratFood;
            public float foodBottom, foodHeight, foodScale; // 음식을 정해 줄 때의 값. 작아져도 선반에 붙어 있게 한다
        }

        readonly List<Resident> residents = new List<Resident>();
        Rat_JCY nobody; // 아무도 먹지 못할 음식을 맡아 두는, 꺼진 쥐

        void Start()
        {
            if (network == null) network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            if (startWithInfection)
                network.Stats.AddEffect(new KTH_MyceliumUpgrade.Effect { stat = KTH_MyceliumStat.NpcInfection, add = 1f });

            var holder = new GameObject("Nobody_HTY");
            holder.SetActive(false);
            holder.transform.SetParent(transform);
            nobody = Instantiate(ratPrefab, holder.transform);
            Respawn();
        }

        void Update()
        {
            if (KTH_FoodManager.Instance == null) return;
            foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
            {
                if (!food.TryGetComponent(out RatFood_JCY ratFood)) ratFood = food.gameObject.AddComponent<RatFood_JCY>();
                ratFood.TryReserve(nobody); // 이미 쥐에게 정해 준 음식은 그대로 둔다.
            }
            foreach (Resident resident in residents)
            {
                if (!IsWorthEating(resident, resident.food, resident.ratFood)) AssignFood(resident);
            }
        }

        // 쥐가 갉아먹은 음식은 가운데를 기준으로 작아지므로, 떠 보이지 않게 선반까지 내린다.
        void LateUpdate()
        {
            foreach (Resident resident in residents)
            {
                if (resident.food == null || !resident.food.enabled) continue;
                Transform food = resident.food.transform;
                Vector3 position = food.position;
                position.y = resident.foodBottom + resident.foodHeight * food.localScale.y / resident.foodScale;
                food.position = position;
            }
        }

        /// <summary>있던 쥐를 모두 치우고 새로 풀어 놓는다.</summary>
        public void Respawn()
        {
            foreach (Resident resident in residents)
            {
                if (resident.ratFood != null) resident.ratFood.Release(resident.rat);
                Destroy(resident.rat.gameObject);
            }
            residents.Clear();
            List<Bounds> shelves = FindShelves();
            for (int i = 0; i < count; i++)
            {
                // 높이를 순서대로 나눠 두고 그 안에서만 무작위로 골라, 매번 비슷한 비율로 퍼지게 한다.
                float height = Mathf.Lerp(heightRange.x, heightRange.y, Mathf.Pow((i + Random.value) / count, bottomBias));
                List<Bounds> free = shelves.FindAll(HasRoom);
                if (free.Count == 0) return;
                Spawn(free.OrderBy(shelf => Mathf.Round(Mathf.Abs(shelf.max.y - height))).ThenBy(_ => Random.value).First());
            }
        }

        // 벽 중에서 쥐가 올라설 수 있는 가로로 긴 것과 냉장고 바닥
        List<Bounds> FindShelves()
        {
            var shelves = new List<Bounds> { new Bounds(new Vector3((floor.x + floor.z) * 0.5f, floor.y), new Vector3(floor.z - floor.x, 0f)) };
            foreach (Collider2D wall in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                Bounds bounds = wall.bounds;
                bool isWall = (network.Settings.WallLayers & (1 << wall.gameObject.layer)) != 0;
                bool isShelf = bounds.size.x > bounds.size.y && bounds.size.x > edgeMargin * 4f;
                if (isWall && isShelf && bounds.max.y >= heightRange.x && bounds.max.y <= heightRange.y) shelves.Add(bounds);
            }
            return shelves;
        }

        int GetCapacity(Bounds shelf) => Mathf.Max(1, Mathf.FloorToInt(shelf.size.x / shelfPerRat));

        bool HasRoom(Bounds shelf) => residents.Count(resident => resident.shelf == shelf) < GetCapacity(shelf);

        // 긴 바닥은 쥐마다 구역을 나눠 준다.
        void Spawn(Bounds shelf)
        {
            int capacity = GetCapacity(shelf);
            float width = (shelf.size.x - edgeMargin * 2f) / capacity;
            var zones = Enumerable.Range(0, capacity)
                .Select(i => shelf.min.x + edgeMargin + width * (i + 0.5f))
                .Where(x => !residents.Exists(r => r.shelf == shelf && Mathf.Abs(r.homeX - x) < width * 0.5f))
                .ToList();
            float center = zones[Random.Range(0, zones.Count)];

            // Rat_JCY는 태어난 자리를 다니는 범위의 가운데로 삼는다.
            var home = new Vector3(center, shelf.max.y, (depthRange.x + depthRange.y) * 0.5f);
            Quaternion side = Quaternion.LookRotation(Random.value < 0.5f ? Vector3.left : Vector3.right);
            Rat_JCY rat = Instantiate(ratPrefab, home, side, transform);
            Overwrite(rat, new WanderArea { area = new Vector2(width, depthRange.y - depthRange.x) });
            Overwrite(rat, new FoodArea());
            var infection = rat.GetComponent<KTH_InfectableNpc>();
            infection.OnInfected.AddListener(() => JuiceFx_HTY.ShowRatInfected(rat.transform.position + Vector3.up * 0.4f));
            residents.Add(new Resident
            {
                rat = rat,
                infection = infection,
                shelf = shelf,
                homeX = center,
                mealTime = Time.time + Random.Range(firstMealTime.x, firstMealTime.y)
            });
        }

        // Rat_JCY의 설정 중 이름이 같은 것만 덮어쓴다.
        static void Overwrite(Rat_JCY rat, object settings) => JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(settings), rat);

        [System.Serializable]
        class WanderArea
        {
            public Vector2 area;
        }

        [System.Serializable]
        class FoodArea
        {
            public Vector2 foodArea; // 0이면 아무 음식도 찾지 않는다
        }

        // 가장 가까운 음식 하나만 정해 준다. 여러 개를 주면 쥐가 고르고 남긴 것을 다른 선반의 쥐가 채 간다.
        void AssignFood(Resident resident)
        {
            if (resident.ratFood != null) resident.ratFood.Release(resident.rat);
            bool hadFood = !ReferenceEquals(resident.food, null);
            resident.food = null;
            resident.ratFood = null;

            if (Time.time >= resident.mealTime)
            {
                float nearest = float.MaxValue;
                foreach (KTH_Food food in KTH_FoodManager.Instance.Foods)
                {
                    float distance = Mathf.Abs(food.transform.position.x - resident.homeX);
                    if (distance >= nearest || !food.TryGetComponent(out RatFood_JCY ratFood)) continue;
                    if (!IsWorthEating(resident, food, ratFood) || !CanReach(resident, food, ratFood)) continue;
                    if (residents.Exists(other => other.ratFood == ratFood)) continue;
                    nearest = distance;
                    resident.food = food;
                    resident.ratFood = ratFood;
                }
                if (resident.ratFood == null) resident.mealTime = Time.time + SearchInterval;
            }

            if (resident.ratFood != null)
            {
                resident.ratFood.Release(nobody);
                resident.ratFood.TryReserve(resident.rat);
                resident.foodBottom = GetBottom(resident.food);
                resident.foodHeight = resident.food.transform.position.y - resident.foodBottom;
                resident.foodScale = resident.food.transform.localScale.y;
                float reach = Mathf.Abs(resident.ratFood.Center.x - resident.homeX) + 0.5f;
                Overwrite(resident.rat, new FoodArea { foodArea = new Vector2(reach * 2f, 100f) });
            }
            else if (hadFood) Overwrite(resident.rat, new FoodArea());
        }

        // 감염된 쥐는 이미 다 썩은 음식에는 할 일이 없다.
        static bool IsWorthEating(Resident resident, KTH_Food food, RatFood_JCY ratFood) =>
            food != null && food.enabled && ratFood != null && !ratFood.IsFinished
            && !(food.IsFullyInfected && resident.infection.IsInfected);

        static float GetBottom(KTH_Food food) => food.GetComponentInChildren<Collider2D>().bounds.min.y;

        // 같은 선반에 있고, 먹으려고 설 자리도 선반 위인지. Rat_JCY는 태어난 자리 쪽에서 다가가 음식 옆에 선다.
        static bool CanReach(Resident resident, KTH_Food food, RatFood_JCY ratFood)
        {
            if (Mathf.Abs(GetBottom(food) - resident.shelf.max.y) > StandHeight) return false;

            float foodX = ratFood.Center.x;
            float body = resident.rat.transform.lossyScale.x;
            float standX = foodX + (resident.homeX < foodX ? -1f : 1f) * (ratFood.HalfWidth + body);
            return foodX > resident.shelf.min.x && foodX < resident.shelf.max.x
                && standX > resident.shelf.min.x && standX < resident.shelf.max.x;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(new Vector3(0f, (heightRange.x + heightRange.y) * 0.5f), new Vector3(48f, heightRange.y - heightRange.x));
        }
    }
}
