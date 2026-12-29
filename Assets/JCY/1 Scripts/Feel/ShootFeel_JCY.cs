using UnityEngine;
using UnityEngine.InputSystem;

namespace JCY
{
    /// <summary>
    /// 쏘는 맛. 멀리 당길수록 화살표가 굵어지며 떨리고, 끝까지 당기면 딱 소리가 난다.
    /// 쏘면 포자 가루가 뒤로 튀며 화면이 밀리고, 수분이 모자라면 수분 숫자가 흔들린다. 벽에 부딪치면 먼지가 난다.
    /// 조준 상태는 KTH_MyceliumShooter가 그려 둔 화살표에서 읽으므로, 그 스크립트를 고치지 않아도 된다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(KTH_MyceliumNetwork), typeof(BurstEffect_JCY))]
    public class ShootFeel_JCY : MonoBehaviour
    {
        [Tooltip("끝까지 당겼을 때 화살표가 굵어지는 배율.")]
        [SerializeField, Min(1f)] private float maxThickness = 2.2f;
        [Tooltip("끝까지 당겼을 때 화살표 끝이 떨리는 폭(유닛).")]
        [SerializeField, Min(0f)] private float tremble = 0.03f;
        [Tooltip("쏠 때 화면이 밀리는 정도. 화면 높이에 대한 비율이다.")]
        [SerializeField, Range(0f, 0.05f)] private float recoil = 0.007f;

        private const float TrembleStart = 0.6f;
        private const float FullPull = 0.995f;
        private const float WallDustInterval = 0.05f;

        private static readonly Color DustColor = new Color32(0xb8, 0xb8, 0xb0, 0xff);

        private KTH_MyceliumNetwork network;
        private BurstEffect_JCY effect;
        private LineRenderer shaft, head, circle;
        private bool wasAiming;
        private bool isShot;
        private bool isFull;
        private Vector2 direction;
        private float pull; // 최대 사거리에 대한 비율 (0~1)
        private float nextWallDust;

        private void Awake()
        {
            network = GetComponent<KTH_MyceliumNetwork>();
            effect = GetComponent<BurstEffect_JCY>();
            network.Shot += OnShot;
            network.WallHit += OnWallHit;
        }

        private void Start()
        {
            var shooter = FindFirstObjectByType<KTH_MyceliumShooter>();
            if (shooter == null) return;
            shaft = FindLine(shooter, "KTH_ArrowShaft");
            head = FindLine(shooter, "KTH_ArrowHead");
            circle = FindLine(shooter, "KTH_RangeCircle");
            if (shaft == null || head == null || circle == null)
                Debug.LogWarning("KTH_MyceliumShooter의 화살표를 찾지 못해 조준 연출이 나오지 않습니다. 화살표 이름이 바뀌었는지 확인하세요.", this);
        }

        private static LineRenderer FindLine(Component shooter, string lineName)
        {
            Transform line = shooter.transform.Find(lineName);
            return line != null ? line.GetComponent<LineRenderer>() : null;
        }

        private void OnDestroy()
        {
            network.Shot -= OnShot;
            network.WallHit -= OnWallHit;
        }

        // 화살표는 KTH_MyceliumShooter의 Update가 매 프레임 새로 그리므로, 그 뒤에 모양만 덧입힌다.
        private void LateUpdate()
        {
            if (shaft == null || head == null || circle == null) return;

            if (shaft.enabled)
            {
                ReadAim();
                DecorateArrow();
                wasAiming = true;
            }
            else
            {
                // 화살표가 보이다가 손을 뗐는데 쏘지 못했다면 수분이 모자란 것이다.
                bool isReleased = Pointer.current != null && Pointer.current.press.wasReleasedThisFrame;
                if (wasAiming && isReleased && !isShot) Deny();
                wasAiming = isFull = false;
            }
            isShot = false;
        }

        private void ReadAim()
        {
            Vector2 origin = shaft.GetPosition(0);
            Vector2 arrow = (Vector2)shaft.GetPosition(1) - origin;
            float range = Vector2.Distance(circle.GetPosition(0), origin);
            direction = arrow.normalized;
            pull = range > 0f ? Mathf.Clamp01(arrow.magnitude / range) : 0f;
        }

        private void DecorateArrow()
        {
            float thickness = Mathf.Lerp(1f, maxThickness, pull * pull);
            shaft.widthMultiplier *= thickness;
            head.widthMultiplier *= thickness;

            float shaking = Mathf.InverseLerp(TrembleStart, 1f, pull);
            Vector3 jitter = Random.insideUnitCircle * (tremble * shaking);
            shaft.SetPosition(1, shaft.GetPosition(1) + jitter);
            for (int i = 0; i < head.positionCount; i++) head.SetPosition(i, head.GetPosition(i) + jitter);

            if (pull >= FullPull && !isFull)
            {
                isFull = true;
                MyceliumSound_JCY.Play(ClickSound_JCY.Snap, 0.35f);
                effect.Ring(shaft.GetPosition(1), 0.35f, 0.2f, FoodTraits_JCY.SporeColor);
            }
            else if (pull < 0.95f)
            {
                isFull = false;
            }
        }

        private void OnShot(Vector2 origin)
        {
            isShot = true;
            if (!wasAiming) return; // 손으로 쏜 것이 아니다
            effect.Spray(origin, -direction, 40f, Mathf.RoundToInt(Mathf.Lerp(8f, 26f, pull)), Mathf.Lerp(1.5f, 4.5f, pull), FoodTraits_JCY.SporeColor);
            ScreenShake_JCY.Kick(-direction, recoil * Mathf.Lerp(0.3f, 1f, pull), 0.16f);
        }

        private static void Deny()
        {
            MyceliumSound_JCY.Play(ClickSound_JCY.Deny, 0.5f);
            HudFeel_JCY.ShakeMoisture();
        }

        private void OnWallHit(Vector2 position, Vector2 normal)
        {
            if (Time.time < nextWallDust) return;
            nextWallDust = Time.time + WallDustInterval;
            effect.Spray(position, normal, 65f, 6, 1.4f, DustColor);
        }
    }
}
