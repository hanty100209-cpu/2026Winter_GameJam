using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace JCY
{
    /// <summary>
    /// 냉장고 안을 정면에서 평평하게 비추는 카메라. Main Camera에 붙인다.
    /// 시작 버튼을 누르기 전에는 씬에 놓인 구도로 기다리다가, Begin이 불리면 문을 열며 안쪽으로 다가간다.
    /// 그 뒤로 단계가 열릴 때마다 시야가 넓어져 마지막에 냉장고 전체가 보인다.
    /// 위치와 크기는 Cinemachine 카메라가 맡고, 그 움직임은 DOTween으로 만든다.
    /// 휠: 확대/축소, 드래그·WASD·방향키: 이동.
    /// 모든 위치와 높이는 냉장고 크기 조절(Scale) 전의 미터 단위이다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class TinyWorldCamera : MonoBehaviour
    {
        /// <summary>냉장고 전체가 보이는 마지막 단계.</summary>
        public const int LastStage = 4;

        // 화면에 담기는 세로 높이. 첫 칸은 최대 확대, 그다음부터 0~4단계의 가장 넓은 시야.
        private static readonly float[] ViewHeights = { 0.1f, 0.125f, 0.167f, 0.25f, 0.5f, 3.2f };

        private const float FridgeFrontZ = 0.31f;
        private const float CameraDistance = 2f;
        private const float WheelInterval = 0.12f;
        private const int ActivePriority = 100;

        [Header("대상")]
        [Tooltip("비워 두면 씬에서 찾는다.")]
        [SerializeField] private FridgeDoor door;

        [Tooltip("비워 두면 문의 부모를 쓴다.")]
        [SerializeField] private Transform fridge;

        [Tooltip("냉장고 안을 비출 Cinemachine 카메라. 비워 두면 플레이할 때 자동으로 만든다. Follow 같은 추적 기능은 넣지 않는다.")]
        [SerializeField] private CinemachineCamera fridgeCamera;

        [Header("시야")]
        [Tooltip("켜면 시작 버튼을 누를 때까지 기다린다. 끄면 플레이하자마자 안쪽을 비춘다.")]
        [SerializeField] private bool waitForStartButton = true;

        [Tooltip("처음에 보이는 시야. 0이 가장 좁다. 0은 부스러기 크기, 3은 선반 한 칸, 4는 냉장고 전체.")]
        [SerializeField, Range(0, LastStage)] private int firstStage = 0;

        [Tooltip("시작할 때 바라볼 곳. 기본값은 맨 위 선반의 가운데.")]
        [SerializeField] private Vector2 homePoint = new Vector2(0f, 1.607f);

        [Tooltip("카메라가 돌아다닐 수 있는 냉장고 안쪽 범위.")]
        [SerializeField] private Rect moveArea = new Rect(-0.42f, 0.1f, 0.84f, 1.7f);

        [SerializeField] private Color backgroundColor = new Color32(0x0b, 0x12, 0x16, 0xff);

        [Header("움직임")]
        [Tooltip("1초에 화면 높이의 몇 배만큼 움직이는지.")]
        [SerializeField, Min(0f)] private float keyMoveSpeed = 0.45f;
        [Tooltip("시작할 때 냉장고 안쪽으로 다가가는 시간(초).")]
        [SerializeField, Min(0.01f)] private float introDuration = 2.5f;
        [SerializeField] private Ease introEase = Ease.InOutCubic;
        [SerializeField, Min(0.01f)] private float wheelDuration = 0.25f;
        [SerializeField, Min(0.01f)] private float stageDuration = 3.3f;
        [SerializeField, Min(0.01f)] private float lastStageDuration = 4.7f;
        [SerializeField] private Ease stageEase = Ease.InOutCubic;

        private Camera cam;
        private CinemachineBrain brain;
        private Tween moveTween;
        private int level;
        private float height;
        private Vector2 center; // x는 화면 오른쪽, y는 위쪽이 양수
        private bool isDragging;
        private float nextWheelTime;

        private bool isRevealing;

        public int Stage { get; private set; }

        /// <summary>시간을 두고 다음 씬으로 넘어갈 때 사용하는 시작 카메라 이동 시간.</summary>
        public float IntroDuration => introDuration;

        /// <summary>시작 버튼을 눌러 카메라가 움직이기 시작했는지.</summary>
        public bool HasBegun { get; private set; }

        /// <summary>문을 열면서 지금 구도에서 냉장고 안쪽으로 다가간다.</summary>
        public void Begin()
        {
            if (HasBegun || fridge == null) return;

            HasBegun = true;
            MatchCurrentView();
            ActivateFridgeCamera();
            MoveToLevel(Stage + 1, GetHomeCenter(ViewHeights[Stage + 1]), introDuration, introEase);
            isRevealing = true;
            if (door != null)
            {
                door.IsClickable = true;
                door.Open();
            }
        }

        /// <summary>다음 단계의 시야를 연다. 게임 목표를 이뤘을 때 부른다.</summary>
        public void RevealNextStage() => RevealStage(Stage + 1);

        /// <summary>해당 단계까지 시야를 열고 천천히 물러나는 연출을 한다.</summary>
        public void RevealStage(int stage)
        {
            stage = Mathf.Min(stage, LastStage);
            if (!HasBegun || stage <= Stage || isRevealing) return;

            Stage = stage;
            isDragging = false;
            MoveToLevel(Stage + 1, center, stage == LastStage ? lastStageDuration : stageDuration, stageEase);
            isRevealing = true;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (door == null) door = FindFirstObjectByType<FridgeDoor>();
            if (fridge == null && door != null) fridge = door.transform.parent;
            if (fridge == null)
            {
                Debug.LogError("TinyWorldCamera: 냉장고를 찾지 못했습니다. Fridge 칸에 TinyWorld_Fridge를 넣어 주세요.", this);
                enabled = false;
                return;
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;

            if (!TryGetComponent(out brain)) brain = gameObject.AddComponent<CinemachineBrain>();
            if (fridgeCamera == null)
            {
                fridgeCamera = new GameObject("Fridge Cinemachine Camera").AddComponent<CinemachineCamera>();
            }
            // 시작하기 전에는 꺼 두어 씬에 놓인 구도를 그대로 보여 준다.
            fridgeCamera.gameObject.SetActive(false);

            Stage = firstStage;

            // 타이틀 화면에서는 클릭해도 문이 열리지 않게 한다.
            if (door != null) door.IsClickable = !waitForStartButton;
        }

        private void Start()
        {
            if (waitForStartButton || HasBegun) return;

            HasBegun = true;
            level = Stage + 1;
            height = ViewHeights[level];
            center = GetHomeCenter(height);
            ActivateFridgeCamera();
            OpenDoorIfInside();
        }

        // Cinemachine은 LateUpdate에서 화면을 맞추므로 그 전에 값을 넘긴다.
        private void Update()
        {
            if (!HasBegun) return;

            if (!isRevealing) HandleWheel();

            if (!moveTween.IsActive()) HandlePan();

            ApplyView();
        }

        private void HandleWheel()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Time.unscaledTime < nextWheelTime || IsPointerOverUI()) return;

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(scroll, 0f)) return;

            int nextLevel = Mathf.Clamp(level - (int)Mathf.Sign(scroll), 0, Stage + 1);
            if (nextLevel == level) return;

            nextWheelTime = Time.unscaledTime + WheelInterval;

            // 마우스가 가리키는 곳이 확대/축소 뒤에도 같은 자리에 있게 한다.
            Vector2 offset = (mouse.position.ReadValue() - cam.pixelRect.center) / cam.pixelHeight;
            Vector2 pointed = center + offset * height;
            MoveToLevel(nextLevel, pointed - offset * ViewHeights[nextLevel], wheelDuration, Ease.OutCubic);
        }

        private void HandlePan()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUI()) isDragging = true;
                if (!mouse.leftButton.isPressed) isDragging = false;
                if (isDragging) center -= mouse.delta.ReadValue() * (height / cam.pixelHeight);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                Vector2 direction = Vector2.zero;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction.x -= 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction.y -= 1f;
                center += direction * (keyMoveSpeed * height * Time.deltaTime);
            }

            center = ClampCenter(center, height);
        }

        private void MoveToLevel(int newLevel, Vector2 newCenter, float duration, Ease ease)
        {
            level = newLevel;
            float fromHeight = height;
            float toHeight = ViewHeights[newLevel];
            Vector2 fromCenter = center;
            Vector2 toCenter = ClampCenter(newCenter, toHeight);

            moveTween?.Kill();
            moveTween = DOVirtual.Float(0f, 1f, duration, progress =>
                {
                    // 높이를 비율로 바꿔야 물러나는 속도가 일정하게 느껴진다.
                    height = fromHeight * Mathf.Pow(toHeight / fromHeight, progress);
                    float centerProgress = Mathf.Approximately(fromHeight, toHeight)
                        ? progress
                        : Mathf.InverseLerp(fromHeight, toHeight, height);
                    center = Vector2.Lerp(fromCenter, toCenter, centerProgress);
                })
                .SetEase(ease)
                .SetLink(gameObject)
                .OnComplete(() => isRevealing = false);

            OpenDoorIfInside();
        }

        private void ApplyView()
        {
            // 냉장고를 정면에서 보면 화면 오른쪽이 냉장고의 -X 방향이다.
            fridgeCamera.transform.SetPositionAndRotation(
                fridge.TransformPoint(-center.x, center.y, CameraDistance),
                Quaternion.LookRotation(-fridge.forward, fridge.up));
            fridgeCamera.Lens.OrthographicSize = height * fridge.lossyScale.y * 0.5f;
        }

        private void ActivateFridgeCamera()
        {
            // 원근 여부는 실제 카메라를 따르므로 여기서 바꾼다.
            cam.orthographic = true;
            fridgeCamera.Lens = LensSettings.FromCamera(cam);
            fridgeCamera.Priority = ActivePriority;

            // 지금 구도에서 이어서 움직이므로 Cinemachine의 카메라 전환 효과는 쓰지 않는다.
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

            ApplyView();
            fridgeCamera.gameObject.SetActive(true);
        }

        // 원근 카메라에서 평평한 카메라로 바뀔 때 튀지 않도록, 냉장고 앞면이 지금과 같은 크기로 보이는 값을 구한다.
        private void MatchCurrentView()
        {
            Vector3 front = fridge.TransformPoint(new Vector3(0f, 0f, FridgeFrontZ));
            float distance = Vector3.Dot(front - transform.position, -fridge.forward);
            var plane = new Plane(fridge.forward, front);
            var ray = new Ray(transform.position, transform.forward);

            if (distance > 0f && plane.Raycast(ray, out float hitDistance))
            {
                Vector3 point = fridge.InverseTransformPoint(ray.GetPoint(hitDistance));
                center = new Vector2(-point.x, point.y);
                float worldHeight = cam.orthographic
                    ? cam.orthographicSize * 2f
                    : 2f * hitDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                height = worldHeight / fridge.lossyScale.y;
            }
            else
            {
                // 카메라가 냉장고를 보고 있지 않으면 전체가 보이는 구도에서 시작한다.
                height = ViewHeights[LastStage + 1];
                center = ClampCenter(Vector2.zero, height);
            }
        }

        // 바라볼 선반이 화면 가운데보다 살짝 위에 오게 한다.
        private Vector2 GetHomeCenter(float viewHeight)
        {
            return ClampCenter(homePoint + Vector2.down * (viewHeight * 0.12f), viewHeight);
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private Vector2 ClampCenter(Vector2 point, float viewHeight)
        {
            return new Vector2(
                ClampAxis(point.x, moveArea.xMin, moveArea.xMax, viewHeight * cam.aspect),
                ClampAxis(point.y, moveArea.yMin, moveArea.yMax, viewHeight));
        }

        private static float ClampAxis(float value, float min, float max, float viewSize)
        {
            if (viewSize >= max - min) return (min + max) * 0.5f;
            return Mathf.Clamp(value, min + viewSize * 0.5f, max - viewSize * 0.5f);
        }

        // 문이 닫혀 있으면 안이 가려지므로, 안쪽을 볼 때는 문을 연다.
        private void OpenDoorIfInside()
        {
            if (door != null && level <= LastStage) door.Open();
        }
    }
}
