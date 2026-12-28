using UnityEngine;

namespace JCY
{
    /// <summary>음식이 놓이는 냉장고 칸. 저장된 데이터가 바뀌지 않게 새 칸은 맨 뒤에 추가한다.</summary>
    public enum FridgeZone
    {
        [InspectorName("냉장실")] Fridge,
        [InspectorName("야채칸")] Vegetable,
        [InspectorName("김치칸")] Kimchi,
        [InspectorName("냉동실")] Freezer
    }

    /// <summary>
    /// 음식 레시피 북에 보여 줄 음식 하나의 고정 데이터.
    /// 알아냈는지, 해석도가 지금 몇인지처럼 플레이 중에 바뀌는 값은 여기에 저장하지 않는다.
    /// </summary>
    [CreateAssetMenu(fileName = "Food_New", menuName = "JCY/음식 데이터", order = 0)]
    public class FoodSO_JCY : ScriptableObject
    {
        public const int MaxStars = 5;

        [Header("기본 정보")]
        [SerializeField] private string foodName;
        [SerializeField] private Sprite icon;

        [Tooltip("음식이 놓이는 냉장고 칸.")]
        [SerializeField] private FridgeZone zone;

        [Tooltip("이름 아래에 표시할 별 개수.")]
        [SerializeField, Range(0, MaxStars)] private int stars = 1;

        [SerializeField, TextArea(3, 6)] private string description;

        [Header("얻는 자원")]
        [Tooltip("얻는 영양.")]
        [SerializeField, Min(0)] private int nutrition;

        [Tooltip("얻는 수분.")]
        [SerializeField, Min(0)] private int moisture;

        [Header("감염도")]
        [Tooltip("1분마다 줄어드는 사람 수.")]
        [SerializeField, Min(0)] private int infection;

        [Header("해석도")]
        [Tooltip("해석도의 최대 단계.")]
        [SerializeField, Min(1)] private int maxAnalysis = 10;

        [Tooltip("해석도 1단계마다 빨라지는 감염 속도(%).")]
        [SerializeField, Min(0f)] private float infectionSpeedPerAnalysis = 10f;

        public string FoodName => foodName;
        public Sprite Icon => icon;
        public FridgeZone Zone => zone;
        public int Stars => stars;
        public string Description => description;
        public int Nutrition => nutrition;
        public int Moisture => moisture;
        public int Infection => infection;
        public int MaxAnalysis => maxAnalysis;

        /// <summary>해당 해석도에서 늘어나는 감염 속도(%). 예: 2단계면 20.</summary>
        public float GetInfectionSpeedBonus(int analysis)
        {
            return Mathf.Clamp(analysis, 0, maxAnalysis) * infectionSpeedPerAnalysis;
        }
    }
}
