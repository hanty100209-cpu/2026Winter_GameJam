using System.Collections.Generic;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>메뉴판에 실리는 요리 하나의 고정 데이터.</summary>
    [CreateAssetMenu(menuName = "HTY/요리", fileName = "Dish_New_HTY")]
    public class DishSO_HTY : ScriptableObject
    {
        [Tooltip("코드에서 요리를 가리키는 이름. 겹치면 안 되고, 정한 뒤에는 바꾸지 않는다")]
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField] Sprite image;
        [Tooltip("재료 SO를 끌어다 넣는다. 메뉴판에는 위에서부터 4개까지 보인다")]
        [SerializeField] List<IngredientSO_HTY> ingredients = new List<IngredientSO_HTY>();
        [SerializeField, TextArea(2, 3)] string description;

        public string Id => id;
        public string DisplayName => displayName;
        public Sprite Image => image;
        public IReadOnlyList<IngredientSO_HTY> Ingredients => ingredients;
        /// <summary>요리의 등급. 가장 어려운 재료의 별 개수와 같다.</summary>
        public int Grade
        {
            get
            {
                int grade = 1;
                foreach (IngredientSO_HTY ingredient in ingredients)
                {
                    if (ingredient != null) grade = Mathf.Max(grade, ingredient.Stars);
                }
                return grade;
            }
        }
        public string Description => description;
    }
}
