using DG.Tweening;
using HTY.Sound;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace JCY
{
    /// <summary>
    /// 클릭하면 부드럽게 여닫히는 냉장고 문. 피봇이 경첩에 있는 Door 오브젝트에 붙인다.
    /// 씬이 시작될 때의 회전을 닫힌 상태로 본다.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class FridgeDoor : MonoBehaviour
    {
        private const string OpenSoundPath = "Fridge/Fridge_Open";
        private const string CloseSoundPath = "Fridge/Fridge_Close";
        private const float CloseSoundAngle = 5f; // 닫히는 문이 이 각도 안으로 들어오면 쿵 소리를 낸다

        [Tooltip("다 열렸을 때의 Y 회전 각도. 음수가 앞으로 열리는 방향이다.")]
        [SerializeField, Range(-120f, 0f)] private float openAngle = -100f;

        [Tooltip("끝까지 여닫는 데 걸리는 시간(초). 클수록 느리고 묵직하다.")]
        [SerializeField, Min(0.01f)] private float duration = 1.2f;

        [Tooltip("움직임의 느낌. OutCubic은 빠르게 시작해 천천히 멈춘다.")]
        [SerializeField] private Ease ease = Ease.OutCubic;

        [Tooltip("클릭을 판정할 카메라. 비워 두면 Main Camera를 쓴다.")]
        [SerializeField] private Camera targetCamera;

        [Tooltip("여닫는 소리의 크기. 소리 파일은 Resources/Fridge에 있다.")]
        [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

        private Quaternion closedRotation;
        private float currentAngle;
        private Tween angleTween;
        private AudioClip openSound, closeSound;
        private bool isCloseSoundPending;

        public bool IsOpen { get; private set; }

        /// <summary>마우스 클릭으로 여닫을 수 있는지. 꺼도 Open과 Close는 그대로 동작한다.</summary>
        public bool IsClickable { get; set; } = true;

        public void Open() => SetOpen(true);
        public void Close() => SetOpen(false);
        public void Toggle() => SetOpen(!IsOpen);

        private void Awake()
        {
            closedRotation = transform.localRotation;
            if (targetCamera == null) targetCamera = Camera.main;
            openSound = Resources.Load<AudioClip>(OpenSoundPath);
            closeSound = Resources.Load<AudioClip>(CloseSoundPath);
        }

        private void Update()
        {
            if (IsClickable && WasClicked()) Toggle();
        }

        private void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;

            // 닫는 소리는 누른 순간이 아니라 문이 몸체에 닿을 때 낸다.
            isCloseSoundPending = !open;
            if (open) PlaySound(openSound);

            angleTween?.Kill();
            angleTween = DOVirtual.Float(currentAngle, open ? openAngle : 0f, duration, SetAngle)
                .SetEase(ease)
                .SetLink(gameObject);
        }

        private void SetAngle(float angle)
        {
            currentAngle = angle;
            transform.localRotation = closedRotation * Quaternion.Euler(0f, angle, 0f);

            if (isCloseSoundPending && Mathf.Abs(angle) <= CloseSoundAngle)
            {
                isCloseSoundPending = false;
                PlaySound(closeSound);
            }
        }

        private void PlaySound(AudioClip clip)
        {
            SoundManager_HTY manager = SoundManager_HTY.Instance;
            if (manager != null) manager.PlaySfx(clip, soundVolume);
        }

        private bool WasClicked()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || targetCamera == null || !mouse.leftButton.wasPressedThisFrame) return false;

            // 버튼 같은 UI를 누른 것은 문 클릭으로 보지 않는다.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;

            Ray ray = targetCamera.ScreenPointToRay(mouse.position.ReadValue());
            return Physics.Raycast(ray, out RaycastHit hit) && hit.transform == transform;
        }
    }
}
