using System;
using UnityEngine;

namespace JCY
{
    /// <summary>음식 한 종류에서 나오는 액체의 색과 양. FoodLeak_JCY의 목록에 넣는다.</summary>
    [Serializable]
    public class FoodLiquid_JCY
    {
        [Tooltip("KTH_Food의 음식ID.")]
        [SerializeField] private string foodId;

        [Header("색")]
        [SerializeField] private Color color = Color.white;
        [SerializeField] private Color shade = Color.gray;
        [SerializeField] private Color highlight = Color.white;
        [Tooltip("상했을 때의 색. 이 위에 곰팡이가 핀다.")]
        [SerializeField] private Color sour = Color.yellow;

        [Header("흘러나오기")]
        [Tooltip("구멍 하나에서 흘러나와 젖는 넓이(제곱유닛).")]
        [SerializeField, Min(0f)] private float pourArea = 1f;
        [Tooltip("1초에 젖는 넓이(제곱유닛).")]
        [SerializeField, Min(0.01f)] private float flowSpeed = 0.6f;

        [Header("터져 나오기")]
        [Tooltip("뚫리는 순간 튀는 방울 수.")]
        [SerializeField, Min(0)] private int dropCount = 10;
        [Tooltip("방울이 날아가는 거리. 최소, 최대.")]
        [SerializeField] private Vector2 dropDistance = new Vector2(0.2f, 0.8f);
        [Tooltip("켜면 완전히 썩는 순간 사방으로 한 번 더 터진다.")]
        [SerializeField] private bool burstWhenRotten;

        [Header("썩기")]
        [Tooltip("새어 나온 뒤 썩기 시작할 때까지의 시간(초).")]
        [SerializeField, Min(0f)] private float rotDelay = 5f;
        [Tooltip("썩기 시작해서 다 썩을 때까지의 시간(초).")]
        [SerializeField, Min(0.1f)] private float rotDuration = 10f;

        public string FoodId => foodId;
        public Color Color => color;
        public Color Shade => shade;
        public Color Highlight => highlight;
        public Color Sour => sour;
        public float PourArea => pourArea;
        public float FlowSpeed => flowSpeed;
        public int DropCount => dropCount;
        public Vector2 DropDistance => dropDistance;
        public bool BurstWhenRotten => burstWhenRotten;
        public float RotDelay => rotDelay;
        public float RotDuration => rotDuration;

        /// <summary>줄줄 흐르는 우유.</summary>
        public static FoodLiquid_JCY CreateMilk(string foodId) => new FoodLiquid_JCY
        {
            foodId = foodId,
            color = new Color32(0xf4, 0xf1, 0xe6, 0xff),
            shade = new Color32(0xc3, 0xc6, 0xd2, 0xff),
            highlight = Color.white,
            sour = new Color32(0xd9, 0xcb, 0x82, 0xff),
            pourArea = 1.5f,
            flowSpeed = 0.75f,
            dropCount = 14,
            dropDistance = new Vector2(0.2f, 0.8f),
            rotDelay = 5f,
            rotDuration = 12f
        };

        /// <summary>팍 터지는 과즙. size가 클수록 많이, 멀리 튄다.</summary>
        public static FoodLiquid_JCY CreateJuice(string foodId, Color32 color, Color32 shade, Color32 highlight, float size) => new FoodLiquid_JCY
        {
            foodId = foodId,
            color = color,
            shade = shade,
            highlight = highlight,
            sour = new Color32(0x7a, 0x4a, 0x34, 0xff),
            pourArea = 0.35f * size,
            flowSpeed = 0.5f,
            dropCount = Mathf.RoundToInt(32 * size),
            dropDistance = new Vector2(0.3f, 1.3f + 0.5f * size),
            burstWhenRotten = true,
            rotDelay = 7f,
            rotDuration = 12f
        };
    }
}
