using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JCY
{
    /// <summary>버튼을 꾹 누르고 있는 동안 같은 일을 되풀이한다. 게임이 멈춰 있어도 움직인다.</summary>
    public class HoldButton_JCY : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        /// <summary>이만큼(초) 누르고 있어야 꾹 누른 것으로 본다.</summary>
        public const float StartDelay = 0.35f;
        /// <summary>되풀이하는 간격(초).</summary>
        public const float RepeatInterval = 0.12f;
        /// <summary>Repeat이 이 값을 돌려주면 멈춘다.</summary>
        public const float Stop = -1f;

        private bool isPressed;
        private float nextTime;

        /// <summary>꾹 누르는 동안 불린다. 다음에 부를 때까지의 시간(초)을 돌려주고, 그만하려면 Stop을 돌려준다.</summary>
        public Func<float> Repeat { get; set; }

        /// <summary>이번에 누르는 동안 한 번이라도 되풀이했는지. 손을 뗄 때 오는 클릭을 무시하는 데 쓴다.</summary>
        public bool WasHeld { get; private set; }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            isPressed = true;
            WasHeld = false;
            nextTime = Time.unscaledTime + StartDelay;
        }

        // 누른 채로 끌기 시작해도 불린다.
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) isPressed = false;
        }

        private void OnDisable() => isPressed = false;

        private void Update()
        {
            if (!isPressed || Repeat == null || Time.unscaledTime < nextTime) return;

            float wait = Repeat();
            if (wait < 0f)
            {
                isPressed = false;
                return;
            }
            WasHeld = true;
            nextTime = Time.unscaledTime + wait;
        }
    }
}
