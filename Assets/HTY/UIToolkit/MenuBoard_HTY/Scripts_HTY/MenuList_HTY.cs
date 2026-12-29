using System.Collections.Generic;
using UnityEngine;

namespace HTY.Hud
{
    /// <summary>주문으로 나올 수 있는 요리 목록.</summary>
    [CreateAssetMenu(menuName = "HTY/요리 목록", fileName = "MenuList_HTY")]
    public class MenuList_HTY : ScriptableObject
    {
        [Tooltip("요리 SO를 끌어다 넣는다")]
        public List<DishSO_HTY> dishes = new List<DishSO_HTY>();
    }
}
