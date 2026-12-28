using System;
using System.Collections.Generic;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>양을 낮음, 보통, 높음으로 나누는 기준.</summary>
    [Serializable]
    public class AmountLevel_HTY
    {
        [Min(0), Tooltip("이 양부터 보통. 이보다 적으면 낮음")] public int normalFrom;
        [Min(0), Tooltip("이 양부터 높음")] public int highFrom;

        public AmountLevel_HTY(int normalFrom, int highFrom)
        {
            this.normalFrom = normalFrom;
            this.highFrom = highFrom;
        }

        /// <summary>1 낮음, 2 보통, 3 높음.</summary>
        public int GetLevel(int amount) => amount >= highFrom ? 3 : amount >= normalFrom ? 2 : 1;
    }

    /// <summary>레시피 북에 실리는 재료 목록. 위에서부터 한 쪽씩 실린다.</summary>
    [CreateAssetMenu(menuName = "HTY/레시피 북 목록", fileName = "FoodList_HTY")]
    public class FoodList_HTY : ScriptableObject
    {
        [Header("낮음 / 보통 / 높음 기준")]
        public AmountLevel_HTY nutritionLevel = new AmountLevel_HTY(100, 200);
        public AmountLevel_HTY moistureLevel = new AmountLevel_HTY(150, 300);

        [Header("재료")]
        [Tooltip("재료 SO를 끌어다 넣는다")]
        public List<IngredientSO_HTY> foods = new List<IngredientSO_HTY>();

        /// <summary>id로 재료를 찾는다. 대소문자는 구분하지 않는다. 없으면 null.</summary>
        public IngredientSO_HTY Find(string id) => foods.Find(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
    }
}
