using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace JCY
{
    /// <summary>
    /// 포스트 프로세싱 테스트 씬 전용. 숫자 키로 효과를 확인한다.
    /// 1: 음식 하나가 썩은 번쩍임, 2: 누를 때마다 커지는 연쇄, 3: 썩은 색감 켜기/끄기, 0: 전체 켜기/끄기.
    /// </summary>
    [RequireComponent(typeof(PostFx_JCY))]
    public class PostFxTest_JCY : MonoBehaviour
    {
        private const float ChainWindow = 2f;

        private PostFx_JCY postFx;
        private UniversalAdditionalCameraData view;
        private int chain;
        private float lastChainTime = float.NegativeInfinity;

        private void Awake()
        {
            postFx = GetComponent<PostFx_JCY>();
            view = Camera.main.GetUniversalAdditionalCameraData();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.digit1Key.wasPressedThisFrame) postFx.Pulse(1);
            if (keyboard.digit2Key.wasPressedThisFrame)
            {
                chain = Time.time - lastChainTime <= ChainWindow ? chain + 1 : 1;
                lastChainTime = Time.time;
                postFx.Pulse(chain);
            }
            if (keyboard.digit3Key.wasPressedThisFrame) postFx.Rot = postFx.Rot > 0.5f ? 0f : 1f;
            if (keyboard.digit0Key.wasPressedThisFrame) view.renderPostProcessing = !view.renderPostProcessing; // Volume만 끄면 프로젝트 기본 효과가 남는다
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(12f, 12f, 600f, 24f), $"1 번쩍임   2 연쇄 x{chain}   3 썩은 색감 {(postFx.Rot > 0.5f ? "켜짐" : "꺼짐")}   0 전체 {(view.renderPostProcessing ? "켜짐" : "꺼짐")}");
        }
    }
}
