using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HTY.Food;
using Item = HTY.Food.FoodPlacement_HTY.Item;

// 한 종류를 전부 소진하기 전에 각 종류를 한 번씩 배치한다.
// 남은 여분은 비활성 슬롯으로 보관하고 다음 날 다시 추첨한다.
public sealed class JunFoodLayout
{
    readonly JunShelfSystem shelves;
    readonly KTH_FoodFloors floors;
    readonly Dictionary<KTH_Food, Item> items = new Dictionary<KTH_Food, Item>();
    public IEnumerable<KTH_Food> Candidates => items.Keys;
    public Item GetItem(KTH_Food food) => items[food];

    // 모델의 긴 변 기준. 묶음, 통, 포장 단위를 구별하고 비율은 그대로 둔다.
    static float Size(string id) => id switch
    {
        "Milk" => 8.05f, "Cola" => 4.35f, "Bread" => 5.7f, "Cheese" => 3.7f,
        "Egg" => 1.65f, "EggTray" => 6.5f, "Honey" => 4.2f, "Pudding" => 2.7f,
        "Butter" => 3.6f, "Mozzarella" => 3.9f, "Yakult" => 2.35f, "YogurtTub" => 3.85f,
        "Watermelon" => 6.9f, "Pineapple" => 6.95f, "Pumpkin" => 6.7f, "Grape" => 4.4f,
        "Kimchi" => 6.9f, "Apple" => 2.6f, "Banana" => 5.1f, "Broccoli" => 4.7f,
        "Cabbage" => 5.8f, "Carrot" => 5.2f, "Strawberry" => 1.4f,
        "Tangerine" => 2.05f, "Tomato" => 2.5f,
        "Chicken" => 7.65f, "Mackerel" => 8.2f, "Salmon" => 6.7f, "Meat" => 5.8f,
        "Sausage" => 4.8f, "Shrimp" => 3.2f, "Ham" => 4.4f, "PorkBelly" => 6.8f,
        "Tuna" => 3.15f, "Drumstick" => 4.65f,
        "BlackBag" => 6.3f, "CornDog" => 5.6f, "Dumpling" => 2.4f, "DumplingBag" => 6.3f,
        "FrozenPizza" => 6.72f, "IceBag" => 6.35f, "IceBar" => 4.8f,
        "IceCreamCone" => 5.25f, "IceCreamTub" => 4.5f, "IceTray" => 6.8f,
        "Potato" => 4.2f, "Onion" => 4.0f, "Mushroom" => 4.0f,
        "Tofu" => 4.6f, "Chili" => 4.4f, "Corn" => 5.0f,
        _ => 3f
    };

    public JunFoodLayout(JunShelfSystem system, FoodPlacement_HTY placement, List<KTH_Food> foods)
    {
        shelves = system;
        floors = KTH_FoodFloors.Load();
        foreach (var food in foods)
        {
            var bounds = food.GetComponentInChildren<Collider2D>().bounds;
            float length = Mathf.Max(bounds.size.x, bounds.size.y);
            // 선반 간격에 맞춰 전체에 같은 배율을 적용하고 음식별 종횡비는 유지한다.
            if (length > .001f) food.transform.localScale *= Size(food.FoodId) * shelves.transform.lossyScale.y / length;
        }
        Physics2D.SyncTransforms();
        foreach (var food in foods)
        {
            var item = placement.Measure(food);
            // Start에서 모델이 정면을 향할 때 튀어나오는 부분까지 확보한다.
            if (food.TryGetComponent(out KTH_FoodModel model))
            {
                Vector2 span = model.StandingSpan();
                item.left = Mathf.Min(item.left, span.x);
                item.right = Mathf.Max(item.right, span.y);
            }
            items.Add(food, item);
        }
        Shuffle();
    }

    class Space
    {
        public float left, top, room;
        public List<Item> contents = new List<Item>();
    }

    const float Gap = .32f;
    public void Shuffle()
    {
        var spaces = new List<Space>();
        void Add(float left, float right, float top)
        {
            if (right - left > 1f) spaces.Add(new Space { left = left, top = top, room = right - left });
        }
        Add(-24.3f, 24.3f, -49.2f);
        foreach (var b in shelves.GetComponentsInChildren<BoxCollider2D>())
        {
            if (!b.enabled) continue;
            var bounds = b.bounds;
            Add(bounds.min.x, bounds.max.x, bounds.max.y);
        }
        for (int floor = 0; floor < floors.Count; floor++)
        {
            // 층 경계 설정은 선반 로컬 좌표, 배치할 공간은 월드 좌표다.
            var bins = spaces.Where(s => floors.FloorAt(shelves.transform.InverseTransformPoint(Vector3.up * s.top).y) == floor).ToList();
            var stock = items.Values.Where(i => floors.FloorOfFood(i.foodId) == floor)
                .GroupBy(i => i.foodId)
                .SelectMany(g => g.Select((item, index) => (item, index)))
                .OrderBy(p => p.index).ThenBy(p => p.index == 0 ? -p.item.Width : Random.value);
            foreach (var pick in stock)
            {
                Item item = pick.item;
                float required = item.Width + Gap;
                var free = bins.Where(s => s.room >= required).ToList();
                item.target.gameObject.SetActive(free.Count > 0);
                if (free.Count == 0) continue;
                float roll = Random.value * free.Sum(s => s.room);
                Space chosen = free[free.Count - 1];
                foreach (var s in free)
                    if ((roll -= s.room) <= 0) { chosen = s; break; }
                chosen.contents.Add(item);
                chosen.room -= required;
            }
        }
        foreach (var s in spaces)
        {
            float x = s.left + Gap * .5f;
            var offsets = s.contents.Select(_ => Random.value * s.room).OrderBy(v => v).ToArray();
            int k = 0;
            foreach (var item in s.contents.OrderBy(_ => Random.value))
            {
                item.target.position = new Vector3(x + offsets[k++] - item.left, s.top + .01f - item.bottom, item.target.position.z);
                x += item.Width + Gap;
            }
        }
        Physics2D.SyncTransforms();
    }
}
