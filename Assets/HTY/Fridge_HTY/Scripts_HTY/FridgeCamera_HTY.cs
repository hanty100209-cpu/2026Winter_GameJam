using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HTY.Fridge
{
    /// <summary>오른쪽 버튼으로 냉장고를 잡고 끌어 시점을 옮긴다. 시점은 냉장고 밖으로 나가지 않는다.</summary>
    [RequireComponent(typeof(Camera))]
    public class FridgeCamera_HTY : MonoBehaviour
    {
        [Tooltip("시점이 보여 줄 수 있는 범위 (월드 단위, 음식과 균사가 있는 z = 0 평면 기준)")]
        [SerializeField] Rect area = new Rect(-21.9f, -35.4f, 43.8f, 70.8f);
        [Tooltip("1이면 잡은 곳이 마우스를 그대로 따라온다. 키우면 조금만 끌어도 많이 움직인다")]
        [SerializeField, Min(0.1f)] float dragSpeed = 1f;

        Camera view;
        Vector3 startPosition;
        Vector2 lastPointer;
        bool dragging;

        void Awake()
        {
            view = GetComponent<Camera>();
            startPosition = transform.position;
        }

        /// <summary>처음 시점으로 돌아간다.</summary>
        public void ResetView()
        {
            transform.position = startPosition;
            dragging = false;
        }

        void LateUpdate()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.rightButton.wasPressedThisFrame) dragging = !IsPointerOverUI();
            else if (!mouse.rightButton.isPressed) dragging = false;
            else if (dragging) Move((ToWorld(lastPointer) - ToWorld(pointer)) * dragSpeed);
            lastPointer = pointer;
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
