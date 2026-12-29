using UnityEngine;

namespace HTY.Hud
{
    /// <summary>
    /// 재료 하나의 고정 데이터. 레시피 북의 한 쪽이 되고, 요리(DishSO_HTY)의 재료로도 쓴다.
    /// 해석도가 지금 몇인지처럼 플레이 중에 바뀌는 값은 여기에 저장하지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "HTY/재료", fileName = "Ingredient_New_HTY")]
    public class IngredientSO_HTY : ScriptableObject
    {
        public const int MaxStars = 5;

        [Header("기본 정보")]
        [Tooltip("재료를 가리키는 이름. JunBalance 음식 표의 ID와 똑같이 적는다. 겹치면 안 되고, 정한 뒤에는 바꾸지 않는다")]
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField] Sprite image;
        [Tooltip("이름 아래에 표시할 별 개수")]
        [SerializeField, Range(1, MaxStars)] int stars = 1;
        [SerializeField, TextArea(3, 6)] string description;

        [Header("썩힐 때 효과")]
        [Tooltip("이 재료를 썩힐 때의 특별한 규칙. 비워 두면 레시피 북에 나오지 않는다")]
        [SerializeField, TextArea(2, 4)] string rotEffect;
        [Tooltip("잘못 썩히면 어떻게 되는지")]
        [SerializeField, TextArea(1, 3)] string rotMistake;

        [Header("얻는 자원 (JunBalance의 음식 표에 같은 ID가 있으면 플레이할 때 그 값을 쓴다)")]
        [SerializeField, Min(0)] int nutrition;
        [SerializeField, Min(0)] int moisture;

        [Header("감염도")]
        [Tooltip("다 썩힌 것을 가져갈 때 줄어드는 사람 수. 플레이할 때 JunBalance의 값을 쓴다")]
        [SerializeField, Min(0)] int infection;

        [Header("해석도")]
        [Tooltip("해석도 최대치. 해석도는 한 번 감염시킬 때마다 1씩 오른다")]
        [SerializeField, Min(1)] int maxAnalysis = 10;
        [Tooltip("해석도 1마다 이 재료의 감염이 몇 % 빨라지는지")]
        [SerializeField, Min(0)] int speedPerAnalysis = 10;

        public string Id => id;
        public string DisplayName => displayName;
        public Sprite Image => image;
        public int Stars => stars;
        public string Description => description;
        public string RotEffect => rotEffect;
        public string RotMistake => rotMistake;
        public int Nutrition => nutrition;
        public int Moisture => moisture;
        public int Infection => infection;
        public int MaxAnalysis => maxAnalysis;
        public int SpeedPerAnalysis => speedPerAnalysis;

        /// <summary>얻는 양을 바꾼다. 에셋 원본이 아니라 플레이 중에 만든 복사본에만 쓴다.</summary>
        internal void SetGains(int newNutrition, int newMoisture, int newInfection)
        {
            nutrition = newNutrition;
            moisture = newMoisture;
            infection = newInfection;
        }
    }
}
