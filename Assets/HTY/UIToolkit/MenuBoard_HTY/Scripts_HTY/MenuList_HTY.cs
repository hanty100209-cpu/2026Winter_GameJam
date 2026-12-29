using System.Collections.Generic;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>메뉴판에 실리는 요리 목록. 위에서부터 한 장씩 실린다.</summary>
    [CreateAssetMenu(menuName = "HTY/메뉴판 목록", fileName = "MenuList_HTY")]
    public class MenuList_HTY : ScriptableObject
    {
        [Tooltip("요리 SO를 끌어다 넣는다")]
        public List<DishSO_HTY> dishes = new List<DishSO_HTY>();
    }
}
