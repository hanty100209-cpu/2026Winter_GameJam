using UnityEngine;
using UnityEngine.Rendering;

namespace JCY
{
    /// <summary>
    /// 화면 색감 효과(포스트 프로세싱). 기본 색감 위에 썩은 색감과 번쩍임을 얼마나 섞을지만 정한다.
    /// 색과 세기는 각 Volume의 프로필(2 Data/PostFx)에서 바꾼다.
    /// </summary>
    [DisallowMultipleComponent]
    public class PostFx_JCY : MonoBehaviour
    {
        [Header("Volume")]
        [SerializeField] private Volume rotVolume;
        [SerializeField] private Volume pulseVolume;

        [Header("번쩍임")]
        [Tooltip("음식 하나가 다 썩었을 때의 세기.")]
        [SerializeField, Range(0f, 1f)] private float pulseStrength = 0.4f;
        [Tooltip("연쇄가 하나 이어질 때마다 더해지는 세기. 합은 1을 넘지 않는다.")]
        [SerializeField, Range(0f, 1f)] private float pulsePerChain = 0.12f;
        [Tooltip("번쩍였다가 사라지는 시간(초).")]
        [SerializeField, Min(0.01f)] private float pulseDuration = 0.25f;

        [Header("썩은 색감")]
        [Tooltip("0이면 깨끗한 냉장고, 1이면 다 썩은 냉장고.")]
        [SerializeField, Range(0f, 1f)] private float rot;
        [Tooltip("0에서 1까지 바뀌는 데 걸리는 시간(초).")]
        [SerializeField, Min(0.01f)] private float rotDuration = 3f;

        private KTH_FoodManager foods;
        private float pulseFrom;
        private float pulseLeft;
        private bool isFoodRotted;

        /// <summary>썩은 색감의 목표. 0~1이고, 천천히 바뀐다.</summary>
        public float Rot
        {
            get => rot;
            set => rot = Mathf.Clamp01(value);
        }

        /// <summary>화면을 잠깐 번쩍인다. chain은 이어진 연쇄 수이고 첫 음식이 1이다.</summary>
        public void Pulse(int chain)
        {
            float strength = Mathf.Min(1f, pulseStrength + pulsePerChain * Mathf.Max(0, chain - 1));
            if (strength < pulseVolume.weight) return; // 더 센 번쩍임이 남아 있으면 그대로 둔다
            pulseFrom = strength;
            pulseLeft = 1f;
        }

        private void Start()
        {
            rotVolume.weight = rot;
            pulseVolume.weight = 0f;

            // Instance는 없으면 새로 만들므로, 균사가 없는 씬에서는 부르지 않는다.
            if (FindFirstObjectByType<KTH_MyceliumNetwork>() == null) return;
            foods = KTH_FoodManager.Instance;
            if (foods != null) foods.FullyInfected += OnFullyInfected;
        }

        private void OnDestroy()
        {
            if (foods != null) foods.FullyInfected -= OnFullyInfected;
        }

        private void OnFullyInfected(KTH_Food food) => isFoodRotted = true;

        // 연쇄 수가 다 세어진 뒤에 읽도록 LateUpdate에서 처리한다.
        private void LateUpdate()
        {
            if (isFoodRotted)
            {
                isFoodRotted = false;
                Pulse(RotChain_JCY.Count);
            }

            pulseLeft = Mathf.Max(0f, pulseLeft - Time.unscaledDeltaTime / pulseDuration);
            pulseVolume.weight = pulseFrom * pulseLeft * pulseLeft;
            rotVolume.weight = Mathf.MoveTowards(rotVolume.weight, rot, Time.deltaTime / rotDuration);
        }
    }
}
