using System;
using UnityEngine;

namespace JCY
{
    /// <summary>음식 한 종류에서 터져 나오는 액체나 부스러기의 색과 양. FoodLeak_JCY의 목록에 넣는다.</summary>
    [Serializable]
    public class FoodLiquid_JCY
    {
        [Tooltip("KTH_Food의 음식ID.")]
        [SerializeField] private string foodId;
        [Tooltip("켜면 액체 대신 마른 부스러기가 흩어진다. 고이지 않고 선반 위에 굴러떨어져 멈춘다.")]
        [SerializeField] private bool isCrumbs;

        [Header("색")]
        [SerializeField] private Color color = Color.white;
        [SerializeField] private Color shade = Color.gray;
        [SerializeField] private Color highlight = Color.white;

        [Header("터져 나오기")]
        [Tooltip("터지는 순간 튀는 방울이나 부스러기 수.")]
        [SerializeField, Min(0)] private int dropCount = 10;
        [Tooltip("튀어 나가는 속도. 최소, 최대.")]
        [SerializeField] private Vector2 burstSpeed = new Vector2(1f, 3f);

        [Header("흘러내리기")]
        [Tooltip("터진 뒤 음식 옆으로 흘러내리는 방울 수.")]
        [SerializeField, Min(0)] private int dribbleCount;
        [Tooltip("흘러내리는 시간(초).")]
        [SerializeField, Min(0.1f)] private float dribbleTime = 1f;

        [Header("사라지기")]
        [Tooltip("선반에 떨어진 뒤 그대로 남아 있는 시간(초).")]
        [SerializeField, Min(0f)] private float lingerTime = 3f;
        [Tooltip("마르기 시작해서 다 사라질 때까지의 시간(초).")]
        [SerializeField, Min(0.1f)] private float fadeTime = 3f;

        public string FoodId => foodId;
        public bool IsCrumbs => isCrumbs;
        public Color Color => color;
        public Color Shade => shade;
        public Color Highlight => highlight;
        public int DropCount => dropCount;
        public Vector2 BurstSpeed => burstSpeed;
        public int DribbleCount => dribbleCount;
        public float DribbleTime => dribbleTime;
        public float LingerTime => lingerTime;
        public float FadeTime => fadeTime;

        /// <summary>줄줄 흐르는 우유.</summary>
        public static FoodLiquid_JCY CreateMilk(string foodId) => new FoodLiquid_JCY
        {
            foodId = foodId,
            color = new Color32(0xf4, 0xf1, 0xe6, 0xff),
            shade = new Color32(0xc3, 0xc6, 0xd2, 0xff),
            highlight = Color.white,
            dropCount = 34,
            burstSpeed = new Vector2(0.3f, 1.8f),
            dribbleCount = 70,
            dribbleTime = 2f,
            lingerTime = 3.5f,
            fadeTime = 4f
        };

        /// <summary>팍 터지는 과즙. size가 클수록 많이, 멀리 튄다.</summary>
        public static FoodLiquid_JCY CreateJuice(string foodId, Color32 color, Color32 shade, Color32 highlight, float size) => new FoodLiquid_JCY
        {
            foodId = foodId,
            color = color,
            shade = shade,
            highlight = highlight,
            dropCount = Mathf.RoundToInt(42 * size),
            burstSpeed = new Vector2(0.5f, 2.2f + 0.4f * size),
            dribbleCount = Mathf.RoundToInt(18 * size),
            dribbleTime = 1.2f,
            lingerTime = 3f,
            fadeTime = 3.5f
        };

        /// <summary>사방으로 흩어지는 부스러기.</summary>
        public static FoodLiquid_JCY CreateCrumbs(string foodId, Color32 color, Color32 shade, Color32 highlight) => new FoodLiquid_JCY
        {
            foodId = foodId,
            isCrumbs = true,
            color = color,
            shade = shade,
            highlight = highlight,
            dropCount = 26,
            burstSpeed = new Vector2(0.3f, 2f),
            lingerTime = 4f,
            fadeTime = 2f
        };
    }
}
