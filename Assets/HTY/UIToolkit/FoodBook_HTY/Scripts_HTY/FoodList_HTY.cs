using System;
using System.Collections.Generic;
using UnityEngine;

namespace HTY.Hud
{
    [Serializable]
    public class Food_HTY
    {
        [Tooltip("코드에서 음식을 가리키는 이름. 겹치면 안 되고, 정한 뒤에는 바꾸지 않는다")]
        public string id;
        public string displayName;
        public Texture2D image;
        [TextArea(2, 5)] public string description;
        [Range(1, 5)] public int grade = 1;
        [Min(0), Tooltip("감염시켰을 때 얻는 영양")] public int nutrition;
        [Min(0), Tooltip("감염시켰을 때 얻는 수분")] public int moisture;
        [Min(0), Tooltip("1분마다 줄어드는 사람 수. 등급이 높을수록 크게 잡는다")] public int infection;
        [Min(1), Tooltip("해석도 최대치. 해석도는 한 번 감염시킬 때마다 1씩 오른다")] public int maxAnalysis = 10;
        [Min(0), Tooltip("해석도 1마다 이 음식의 감염이 몇 % 빨라지는지")] public int speedPerAnalysis = 10;
    }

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

    /// <summary>레시피 북에 실리는 음식 목록. 위에서부터 한 쪽씩 실린다.</summary>
    [CreateAssetMenu(menuName = "HTY/Food List", fileName = "FoodList_HTY")]
    public class FoodList_HTY : ScriptableObject
    {
        [Header("낮음 / 보통 / 높음 기준")]
        public AmountLevel_HTY nutritionLevel = new AmountLevel_HTY(100, 200);
        public AmountLevel_HTY moistureLevel = new AmountLevel_HTY(150, 300);

        [Header("음식")]
        public List<Food_HTY> foods = new List<Food_HTY>();

        /// <summary>id로 음식을 찾는다. 대소문자는 구분하지 않는다. 없으면 null.</summary>
        public Food_HTY Find(string id) => foods.Find(f => string.Equals(f.id, id, StringComparison.OrdinalIgnoreCase));
    }
}
