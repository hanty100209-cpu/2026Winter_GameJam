using System.Collections.Generic;
using System.Linq;
using HTY.Hud;
using UnityEngine;

namespace HTY.Food
{
    /// <summary>
    /// 냉장고의 음식을 난이도에 맞춰 무작위로 배치한다. 난이도는 레시피 북의 별 개수이고,
    /// 균사가 시작하는 높이에서 먼 선반일수록 어려운 음식이 놓인다.
    /// Resources 폴더의 FoodPlacement_HTY 에셋을 쓰므로 씬에 따로 연결하지 않아도 된다.
    /// </summary>
    [CreateAssetMenu(menuName = "HTY/음식 배치", fileName = "FoodPlacement_HTY")]
    public class FoodPlacement_HTY : ScriptableObject
    {
        const string AssetName = "FoodPlacement_HTY";
        const float ShelfGap = 0.01f;   // 음식 바닥이 선반에 파묻히지 않게 띄우는 거리
        const float FoodHeight = 4f;    // 시작점이 선반에서 이 높이 안에 있으면 음식이 시작점을 가릴 수 있다
        const float SameHeight = 0.1f;  // 높이 차이가 이보다 작으면 같은 줄의 선반이다

        [Tooltip("음식의 별 개수를 찾을 레시피 북 목록")]
        [SerializeField] FoodList_HTY foodList;
        [Tooltip("켜면 하루가 바뀔 때마다 다시 섞는다. 끄면 게임을 시작할 때 한 번만 섞는다")]
        [SerializeField] bool shuffleEveryDay = true;

        [Header("씬에 없으면 채워 넣을 음식")]
        [SerializeField] List<KTH_Food> extraFoods = new List<KTH_Food>();
        [Tooltip("위의 음식이 종류마다 적어도 이만큼은 있게 한다")]
        [SerializeField, Min(0)] int minCount = 4;

        [Header("난이도")]
        [Tooltip("난이도가 섞이는 정도. 0이면 별 순서 그대로, 0.9면 별이 1개 차이 나는 음식끼리만 순서가 바뀔 수 있다")]
        [SerializeField, Range(0f, 0.9f)] float mix = 0.7f;

        [Header("선반")]
        [Tooltip("음식을 놓는 가장 낮은 선반과 가장 높은 선반의 높이")]
        [SerializeField] Vector2 heightRange = new Vector2(-50f, 47f);
        [Tooltip("냉장고 바닥. x는 왼쪽 끝, y는 바닥 높이, z는 오른쪽 끝")]
        [SerializeField] Vector3 floor = new Vector3(-24.3f, -49.2f, 24.3f);
        [Tooltip("음식 사이의 최소 간격")]
        [SerializeField, Min(0f)] float spacing = 0.6f;
        [Tooltip("선반 끝에서 띄우는 거리")]
        [SerializeField, Min(0f)] float edgeMargin = 0.3f;
        [Tooltip("균사가 시작하는 점의 양옆으로 비워 두는 거리")]
        [SerializeField, Min(0f)] float startClearance = 2f;

        public bool ShuffleEveryDay => shuffleEveryDay;

        /// <summary>옮길 음식 하나. 크기는 음식의 위치를 기준으로 잰 값이다.</summary>
        public class Item
        {
            public Transform target;
            public string foodId;
            public int stars;
            public float left, right, bottom;
            public float Width => right - left;
        }

        // 선반에서 음식을 놓을 수 있는 구간 하나
        class Space
        {
            public float min, max, top, used;
            public readonly List<Item> items = new List<Item>();
            public float Room => max - min - used;
        }

        /// <summary>배치 설정. 없으면 null이고, 음식은 씬에 놓인 자리 그대로 있는다.</summary>
        public static FoodPlacement_HTY Load() => Resources.Load<FoodPlacement_HTY>(AssetName);

        /// <summary>씬에 없는 음식을 종류마다 최소 개수까지 채운다. 자리는 Arrange가 정한다.</summary>
        public void AddMissing(List<KTH_Food> foods)
        {
            if (foods.Count == 0) return;
            Transform parent = foods[0].transform.parent;
            foreach (KTH_Food prefab in extraFoods)
            {
                if (prefab == null) continue;
                for (int count = foods.Count(food => food.FoodId == prefab.FoodId); count < minCount; count++)
                {
                    KTH_Food food = Instantiate(prefab, parent);
                    food.name = prefab.name;
                    foods.Add(food);
                }
            }
            KTH_FoodFloors floors = KTH_FoodFloors.Load();
            if (floors != null) floors.AddMissing(foods);
        }

        /// <summary>켜져 있는 음식의 크기와 난이도를 잰다.</summary>
        public Item Measure(KTH_Food food)
        {
            Bounds bounds = food.GetComponentInChildren<Collider2D>().bounds;
            Vector3 position = food.transform.position;
            IngredientSO_HTY ingredient = foodList.Find(food.FoodId);
            return new Item
            {
                target = food.transform,
                foodId = food.FoodId,
                // 레시피 북에 없는 음식은 난이도가 없으므로 아무 데나 섞는다.
                stars = ingredient != null ? ingredient.Stars : Random.Range(1, IngredientSO_HTY.MaxStars + 1),
                left = bounds.min.x - position.x,
                right = bounds.max.x - position.x,
                bottom = bounds.min.y - position.y
            };
        }

        /// <summary>쉬운 음식은 시작점에서 가까운 선반에, 어려운 음식은 먼 선반에 무작위로 놓는다.</summary>
        public void Arrange(IEnumerable<Item> items)
        {
            var network = FindFirstObjectByType<KTH_MyceliumNetwork>();
            Vector2 start = network.transform.position;
            List<List<Space>> rows = FindRows(network, start);

            // 층이 정해져 있으면 층마다 그 층의 음식을 그 층의 선반에 놓는다.
            KTH_FoodFloors floors = KTH_FoodFloors.Load();
            var left = new List<Item>();
            if (floors == null) left.AddRange(Place(rows, items));
            else
            {
                List<Item> all = items.ToList();
                for (int i = 0; i < floors.Count; i++)
                {
                    int floor = i;
                    left.AddRange(Place(rows.FindAll(row => floors.FloorAt(row[0].top) == floor), all.Where(item => floors.FloorOfFood(item.foodId) == floor)));
                }
                left.AddRange(all.Where(item => floors.FloorOfFood(item.foodId) < 0));
            }

            // 폭이 맞지 않아 남은 음식은 가장 어려운 쪽부터 빈자리를 찾는다.
            foreach (Item item in Enumerable.Reverse(left))
            {
                if (!Enumerable.Reverse(rows).Any(row => TryAdd(row, item)))
                    Debug.LogWarning($"{item.target.name}: 선반에 빈자리가 없어 옮기지 못했습니다.", item.target);
            }

            foreach (Space space in rows.SelectMany(row => row)) Spread(space);
            Physics2D.SyncTransforms(); // KTH_Food가 옮긴 자리에서 감염 면적을 재게 한다.
        }

        // 가까운 줄부터 쉬운 음식을 놓고, 폭이 맞지 않아 남은 음식을 돌려준다.
        List<Item> Place(List<List<Space>> rows, IEnumerable<Item> items)
        {
            // 섞는 폭이 1보다 작으므로 별이 2개 이상 차이 나면 순서가 절대 뒤바뀌지 않는다.
            var queue = new Queue<Item>(items.OrderBy(item => item.stars + Random.Range(0f, 1f + mix)));
            float foodWidth = queue.Sum(item => item.Width + spacing);
            float shelfWidth = rows.Sum(row => row.Sum(space => space.Room));
            float density = foodWidth / shelfWidth;

            float quota = 0f, placed = 0f;
            foreach (List<Space> row in rows)
            {
                quota += row.Sum(space => space.Room) * density;
                while (queue.Count > 0 && placed < quota && TryAdd(row, queue.Peek()))
                    placed += queue.Dequeue().Width + spacing;
            }
            return queue.ToList();
        }

        // 넓게 남은 구간일수록 잘 뽑힌다.
        bool TryAdd(List<Space> row, Item item)
        {
            float width = item.Width + spacing;
            List<Space> free = row.FindAll(space => space.Room >= width);
            if (free.Count == 0) return false;

            float pick = Random.value * free.Sum(space => space.Room);
            Space chosen = free[free.Count - 1];
            foreach (Space space in free)
            {
                pick -= space.Room;
                if (pick > 0f) continue;
                chosen = space;
                break;
            }
            chosen.items.Add(item);
            chosen.used += width;
            return true;
        }

        // 남는 폭을 무작위로 나눠 음식 사이에 끼워 넣는다. 음식끼리 겹치지 않는다.
        void Spread(Space space)
        {
            List<Item> order = space.items.OrderBy(_ => Random.value).ToList();
            List<float> cuts = order.Select(_ => Random.value * space.Room).OrderBy(cut => cut).ToList();
            float x = space.min + spacing * 0.5f;
            for (int i = 0; i < order.Count; i++)
            {
                Item item = order[i];
                item.target.position = new Vector3(x + cuts[i] - item.left, space.top + ShelfGap - item.bottom, item.target.position.z);
                x += item.Width + spacing;
            }
        }

        // 시작점에서 가까운 줄부터
        List<List<Space>> FindRows(KTH_MyceliumNetwork network, Vector2 start)
        {
            var spaces = new List<Space>();
            AddSpaces(spaces, floor.x, floor.z, floor.y, start);
            foreach (Collider2D wall in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                Bounds bounds = wall.bounds;
                bool isWall = (network.Settings.WallLayers & (1 << wall.gameObject.layer)) != 0;
                if (!isWall || bounds.size.x <= bounds.size.y) continue;
                if (bounds.max.y < heightRange.x || bounds.max.y > heightRange.y) continue;
                AddSpaces(spaces, bounds.min.x, bounds.max.x, bounds.max.y, start);
            }
            return spaces
                .GroupBy(space => Mathf.RoundToInt(space.top / SameHeight))
                .Select(row => row.ToList())
                .OrderBy(row => Mathf.Abs(row[0].top - start.y))
                .ToList();
        }

        // 균사가 시작하는 자리는 비워 두고 양옆으로 나눈다.
        void AddSpaces(List<Space> spaces, float min, float max, float top, Vector2 start)
        {
            min = Mathf.Max(min, floor.x) + edgeMargin;
            max = Mathf.Min(max, floor.z) - edgeMargin;
            bool hidesStart = start.y >= top && start.y < top + FoodHeight
                && start.x + startClearance > min && start.x - startClearance < max;
            if (hidesStart)
            {
                AddSpace(spaces, min, start.x - startClearance, top);
                AddSpace(spaces, start.x + startClearance, max, top);
            }
            else AddSpace(spaces, min, max, top);
        }

        static void AddSpace(List<Space> spaces, float min, float max, float top)
        {
            if (max > min) spaces.Add(new Space { min = min, max = max, top = top });
        }
    }
}
