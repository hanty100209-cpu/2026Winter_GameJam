using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 냉장고의 층마다 어떤 음식을 놓을지 정한다. 위층부터 적는다.
/// 음식을 실제로 놓는 일은 FoodPlacement_HTY가 하고, 여기서는 음식과 선반이 몇 층인지만 알려 준다.
/// Resources 폴더의 KTH_FoodFloors 에셋을 쓰므로 씬에 따로 연결하지 않아도 된다. 에셋이 없으면 층을 나누지 않는다.
/// </summary>
[CreateAssetMenu(menuName = "KTH/음식 층", fileName = "KTH_FoodFloors")]
public class KTH_FoodFloors : ScriptableObject
{
    [Serializable]
    private class Extra
    {
        public KTH_Food prefab;
        [Tooltip("냉장고에 적어도 이만큼은 있게 한다")]
        [Min(0)] public int count = 3;
    }

    [Serializable]
    private class Floor
    {
        public string name;
        [Tooltip("이 층에서 가장 낮은 선반의 높이. 이보다 낮은 선반은 다음 층이다")]
        public float bottom;
        [Tooltip("이 층에 놓을 음식의 ID. 아래의 음식은 적지 않아도 된다")]
        public List<string> foodIds = new List<string>();
        [Tooltip("이 층에 채워 넣을 음식")]
        public List<Extra> extras = new List<Extra>();

        public bool Has(string id) =>
            foodIds.Exists(foodId => IsSame(foodId, id)) || extras.Exists(extra => extra.prefab != null && IsSame(extra.prefab.FoodId, id));
    }

    [SerializeField] private List<Floor> floors = new List<Floor>();

    /// <summary>층 설정. 없으면 null.</summary>
    public static KTH_FoodFloors Load() => Resources.Load<KTH_FoodFloors>("KTH_FoodFloors");

    public int Count => floors.Count;

    /// <summary>이 층에서 가장 낮은 곳의 높이.</summary>
    public float BottomOf(int floor) => floors[Mathf.Clamp(floor, 0, floors.Count - 1)].bottom;

    /// <summary>음식이 놓일 층. 맨 위가 0이고, 어느 층에도 없는 음식은 -1.</summary>
    public int FloorOfFood(string foodId) => floors.FindIndex(floor => floor.Has(foodId));

    /// <summary>높이가 height인 선반의 층. 맨 위가 0이다.</summary>
    public int FloorAt(float height)
    {
        for (int i = 0; i < floors.Count; i++)
            if (height >= floors[i].bottom) return i;
        return floors.Count - 1;
    }

    /// <summary>층마다 정한 음식을 개수에 맞게 채운다. 자리는 FoodPlacement_HTY가 정한다.</summary>
    public void AddMissing(List<KTH_Food> foods)
    {
        if (foods.Count == 0) return;
        Transform parent = foods[0].transform.parent;
        foreach (Floor floor in floors)
        {
            foreach (Extra extra in floor.extras)
            {
                if (extra.prefab == null) continue;
                for (int count = foods.FindAll(food => IsSame(food.FoodId, extra.prefab.FoodId)).Count; count < extra.count; count++)
                {
                    KTH_Food food = Instantiate(extra.prefab, parent);
                    food.name = extra.prefab.name;
                    foods.Add(food);
                }
            }
        }
    }

    private static bool IsSame(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
