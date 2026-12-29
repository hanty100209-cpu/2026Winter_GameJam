using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 플레이 중의 화면 흔들림. 한 번에 하나만 흔들리고, 겹치면 더 센 것이 이긴다. 증강 창이 떠 있는 동안에는 멈춘다.
    /// </summary>
    [DisallowMultipleComponent]
    public class ScreenShake_JCY : MonoBehaviour
    {
        [Tooltip("모든 흔들림에 곱하는 세기. 0이면 흔들리지 않는다.")]
        [SerializeField, Range(0f, 3f)] private float strengthScale = 1f;

        private const float NoiseSpeed = 28f;
        private const float ReferenceDistance = 3f; // KTH_CameraShake가 원근 카메라에서 기준으로 삼는 거리

        private static ScreenShake_JCY instance;

        private readonly KTH_CameraShake camShake = new KTH_CameraShake();
        private Vector2 direction; // 0이면 사방으로 흔들린다
        private float strength;
        private float duration;
        private float elapsed;
        private bool isShaking;

        /// <summary>사방으로 흔든다. strength는 화면 높이에 대한 비율이다.</summary>
        public static void Shake(float strength, float duration)
        {
            if (instance != null) instance.Begin(Vector2.zero, strength, duration);
        }

        /// <summary>화면을 direction 쪽으로 툭 밀었다가 되돌린다.</summary>
        public static void Kick(Vector2 direction, float strength, float duration)
        {
            if (instance != null) instance.Begin(direction.normalized, strength, duration);
        }

        private void Awake() => instance = this;

        private void OnDisable() => End();

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Begin(Vector2 newDirection, float newStrength, float newDuration)
        {
            newStrength *= strengthScale;
            if (newStrength <= 0f || newDuration <= 0f || (isShaking && newStrength < CurrentStrength)) return;
            direction = newDirection;
            strength = newStrength;
            duration = newDuration;
            elapsed = 0f;
            isShaking = true;
        }

        private float CurrentStrength
        {
            get
            {
                float left = 1f - Mathf.Clamp01(elapsed / duration);
                return strength * left * left;
            }
        }

        private void Update()
        {
            if (!isShaking) return;
            elapsed += Time.unscaledDeltaTime; // 멈칫하는 동안에도 흔들린다
            if (elapsed >= duration || Time.timeScale == 0f)
            {
                End();
                return;
            }

            Vector2 offset = direction;
            if (direction == Vector2.zero)
            {
                float time = Time.unscaledTime * NoiseSpeed;
                offset = new Vector2(Mathf.PerlinNoise(time, 0.3f), Mathf.PerlinNoise(0.7f, time)) * 2f - Vector2.one;
            }
            camShake.Set(offset * (CurrentStrength * GetDistanceScale()));
        }

        // 원근 카메라는 멀리 있을수록 같은 거리를 움직여도 화면에서는 조금만 움직인다.
        private float GetDistanceScale()
        {
            Camera view = Camera.main;
            if (view == null || view.orthographic) return 1f;
            float distance = Vector3.Dot(transform.position - view.transform.position, view.transform.forward);
            return Mathf.Max(0.1f, distance / ReferenceDistance);
        }

        private void End()
        {
            isShaking = false;
            camShake.Stop();
        }
    }
}
