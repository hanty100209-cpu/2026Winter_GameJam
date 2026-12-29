using System;
using System.Collections.Generic;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>FoodFx_HTY.png의 그림. 왼쪽 위부터 가로로 읽는 순서와 같아야 한다.</summary>
    public enum FxShape_HTY
    {
        [InspectorName("동그라미")] Dot,
        [InspectorName("고리")] Ring,
        [InspectorName("뾰족한 조각")] Shard,
        [InspectorName("네모 조각")] Square,
        [InspectorName("물방울")] Drop,
        [InspectorName("반짝임")] Star,
        [InspectorName("연기")] Puff,
        [InspectorName("잎")] Leaf,
        [InspectorName("씨앗")] Seed,
        [InspectorName("벌집")] Hex,
        [InspectorName("물고기")] Fish,
        [InspectorName("뚜껑")] Lid,
        [InspectorName("치즈 조각")] Wedge,
        [InspectorName("냄새")] Stink,
        [InspectorName("알맹이")] Berry,
        [InspectorName("부스러기")] Flake
    }

    public enum FxPattern_HTY
    {
        [InspectorName("바깥으로 튀기")] Out,
        [InspectorName("위로 솟구치기")] Up,
        [InspectorName("고르게 둥글게 퍼지기")] Ring,
        [InspectorName("흔들리며 떠오르기")] Rise,
        [InspectorName("왼쪽부터 차례로 터지기")] Chain,
        [InspectorName("양옆으로 갈라지기")] Sides,
        [InspectorName("제자리에서 커지기")] Still,
        [InspectorName("아래로 흘러내리기")] Drip
    }

    /// <summary>조각 한 무리.</summary>
    [Serializable]
    public class FoodBurst_HTY
    {
        public FxShape_HTY shape;
        public FxPattern_HTY pattern;
        [Tooltip("조각마다 두 색 사이에서 무작위로 고른다")]
        public Color colorA = Color.white, colorB = Color.white;
        [Min(1)] public int count = 8;
        [Tooltip("크기 (유닛). 최소, 최대")]
        public Vector2 size = new Vector2(0.2f, 0.3f);
        [Tooltip("처음 속도 (유닛/초). 최소, 최대")]
        public Vector2 speed = new Vector2(2f, 4f);
        [Tooltip("사라지기까지의 시간 (초). 최소, 최대")]
        public Vector2 life = new Vector2(0.5f, 0.8f);
        [Tooltip("아래로 당기는 힘. 음수면 떠오른다")]
        public float gravity = 9f;
        [Tooltip("공기 저항. 클수록 빨리 멈춘다")]
        [Min(0f)] public float drag = 1f;
        [Tooltip("도는 속도 (도/초)")]
        [Min(0f)] public float spin = 180f;
        [Tooltip("사라질 때의 크기 배율")]
        [Min(0f)] public float grow = 1f;
        [Tooltip("날아가는 쪽을 향해 눕는다. 물방울과 씨앗에 쓴다")]
        public bool faceVelocity;
        [Tooltip("이펙트가 시작하고 나오기까지의 시간 (초)")]
        [Min(0f)] public float delay;
        [Tooltip("조각 하나와 다음 조각 사이의 시간 (초). 0이면 한꺼번에 나온다")]
        [Min(0f)] public float interval;
    }

    [Serializable]
    public class FoodEffect_HTY
    {
        [Tooltip("KTH_FoodRewards.csv의 음식ID")]
        public string foodId;
        [Tooltip("균사가 처음 닿은 자리에서 나온다")]
        public List<FoodBurst_HTY> start = new List<FoodBurst_HTY>();
        [Tooltip("완전히 감염되면 음식 전체에서 나온다")]
        public List<FoodBurst_HTY> end = new List<FoodBurst_HTY>();
    }

    /// <summary>음식마다 감염이 시작될 때와 끝날 때 나오는 이펙트 목록.</summary>
    [CreateAssetMenu(menuName = "HTY/음식 이펙트 목록", fileName = "FoodFxList_HTY")]
    public class FoodFxList_HTY : ScriptableObject
    {
        [Tooltip("조각 그림 16개를 4x4로 모은 그림")]
        public Texture2D atlas;
        [Tooltip("조각의 양")]
        [Range(0f, 2f)] public float amount = 1f;
        [Tooltip("조각의 크기")]
        [Range(0.5f, 2f)] public float scale = 1f;
        public List<FoodEffect_HTY> foods = new List<FoodEffect_HTY>();

        /// <summary>음식의 이펙트. 목록에 없으면 null.</summary>
        public FoodEffect_HTY Find(string foodId) =>
            foods.Find(effect => string.Equals(effect.foodId, foodId, StringComparison.OrdinalIgnoreCase));
    }
}
