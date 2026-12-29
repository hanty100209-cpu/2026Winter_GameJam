using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HTY.Fridge
{
    /// <summary>오른쪽 버튼이나 휠 버튼으로 냉장고를 잡고 끌어 시점을 옮기고, 휠을 굴려 크기를 바꾼다. 시점은 냉장고 밖으로 나가지 않는다.</summary>
    [RequireComponent(typeof(Camera))]
    public class FridgeCamera_HTY : MonoBehaviour
    {
        const float ShakeTime = 0.25f;

        [Tooltip("시점이 보여 줄 수 있는 범위 (월드 단위, 음식과 균사가 있는 z = 0 평면 기준)")]
        [SerializeField] Rect area = new Rect(-21.9f, -35.4f, 43.8f, 70.8f);
        [Tooltip("1이면 잡은 곳이 마우스를 그대로 따라온다. 키우면 조금만 끌어도 많이 움직인다")]
        [SerializeField, Min(0.1f)] float dragSpeed = 1f;
        [Tooltip("휠을 한 칸 굴릴 때 크기가 바뀌는 정도")]
        [SerializeField, Min(0f)] float zoomSpeed = 0.14f;
        [Tooltip("가장 가까이 봤을 때 화면에 담기는 높이 (월드 단위)")]
        [SerializeField, Min(1f)] float closestHeight = 6f;
        [Tooltip("버튼으로 처음 시점에 돌아가는 데 걸리는 시간 (초)")]
        [SerializeField, Min(0.01f)] float returnTime = 0.7f;

        Camera view;
        Vector3 startPosition;
        Vector2 lastPointer;
        bool dragging;
        Vector3 returnFrom;
        float returnProgress = 1f; // 1이면 돌아가는 중이 아니다
        float shakeDistance, shakeLeft;
        Vector3 shakeOffset; // 지금 시점에 더해져 있는 흔들림

        void Awake()
        {
            view = GetComponent<Camera>();
            startPosition = transform.position;
        }

        /// <summary>켜 두면 끌거나 휠을 굴려도 시점이 움직이지 않는다. 하루의 첫 균사를 잇기 전까지 켜 둔다.</summary>
        public bool IsLocked { get; set; }

        /// <summary>처음 시점의 높이를 바꾸고 바로 그곳을 본다.</summary>
        public void SetStartHeight(float height)
        {
            startPosition = transform.position;
            startPosition.y = height;
            transform.position = startPosition;
        }

        /// <summary>처음 시점으로 바로 돌아간다.</summary>
        public void ResetView()
        {
            transform.position = startPosition;
            shakeOffset = Vector3.zero;
            shakeLeft = 0f;
            dragging = false;
            returnProgress = 1f;
        }

        /// <summary>처음 시점으로 부드럽게 돌아간다. 도중에 끌거나 휠을 굴리면 멈춘다.</summary>
        public void ReturnToStart()
        {
            dragging = false;
            returnFrom = transform.position - shakeOffset;
            returnProgress = 0f;
        }

        /// <summary>화면을 짧게 흔든다. distance는 월드 단위이다.</summary>
        public void Shake(float distance)
        {
            shakeDistance = distance;
            shakeLeft = ShakeTime;
        }

        void LateUpdate()
        {
            transform.position -= shakeOffset;
            shakeOffset = Vector3.zero;
            MoveView();
            if (shakeLeft <= 0f) return;

            shakeLeft -= Time.deltaTime;
            float strength = Mathf.Clamp01(shakeLeft / ShakeTime);
            shakeOffset = Random.insideUnitCircle * (shakeDistance * strength * strength);
            transform.position += shakeOffset;
        }

        void MoveView()
        {
            if (IsLocked) dragging = false;
            else
            {
                Drag();
                Zoom();
            }
            if (dragging) returnProgress = 1f;
            if (returnProgress >= 1f) return;

            returnProgress = Mathf.Min(1f, returnProgress + Time.unscaledDeltaTime / returnTime);
            transform.position = Vector3.Lerp(returnFrom, startPosition, Mathf.SmoothStep(0f, 1f, returnProgress));
        }

        void Drag()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame) dragging = !IsPointerOverUI();
            else if (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed) dragging = false;
            else if (dragging) Move((ToWorld(lastPointer) - ToWorld(pointer)) * dragSpeed);
            lastPointer = pointer;
        }

        /// <summary>마우스가 가리키는 곳을 그대로 둔 채 가까워지거나 멀어진다. 냉장고 폭보다 넓게 보지는 않는다.</summary>
        void Zoom()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) < 0.01f || IsPointerOverUI()) return;

            Vector2 pointer = mouse.position.ReadValue();
            if (!view.pixelRect.Contains(pointer)) return;
            returnProgress = 1f;
            Vector2 before = ToWorld(pointer);
            float notches = Mathf.Clamp(Mathf.Abs(scroll) > 10f ? scroll / 120f : scroll, -5f, 5f); // 마우스와 설정에 따라 한 칸이 1이거나 120이다
            float heightPerDistance = 2f * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float farthest = Mathf.Max(-startPosition.z, area.width / view.aspect / heightPerDistance);
            float distance = Mathf.Clamp(-transform.position.z * Mathf.Exp(-notches * zoomSpeed), closestHeight / heightPerDistance, farthest);
            Vector3 position = transform.position;
            position.z = -distance;
            transform.position = position;
            Move(before - ToWorld(pointer));
        }

        void Move(Vector2 delta)
        {
            Vector2 min = ToWorld(Vector2.zero);
            Vector2 half = (ToWorld(new Vector2(view.pixelWidth, view.pixelHeight)) - min) * 0.5f;
            Vector3 position = transform.position;
            position.x = Clamp(position.x + delta.x, area.xMin + half.x, area.xMax - half.x);
            position.y = Clamp(position.y + delta.y, area.yMin + half.y, area.yMax - half.y);
            transform.position = position;
        }

        // 화면이 범위보다 넓으면 가운데에 둔다.
        static float Clamp(float value, float min, float max) => min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);

        Vector2 ToWorld(Vector2 pointer) =>
            view.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, -transform.position.z));

        static bool IsPointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(area.center, area.size);
        }
    }
}
