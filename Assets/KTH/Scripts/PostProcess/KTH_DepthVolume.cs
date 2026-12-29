using HTY.Fridge;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 냉장고 아래로 내려갈수록 화면을 어둡고 차갑게 만든다.
/// 같은 오브젝트의 Volume에는 '맨 아래에서의 모습'을 넣어 두고, 시점 높이에 맞춰 그 세기(weight)만 바꾼다.
/// 씬의 기본 Global Volume보다 Priority가 높아야 그 위에 섞인다.
/// </summary>
[RequireComponent(typeof(Volume))]
public class KTH_DepthVolume : MonoBehaviour
{
    [Tooltip("이 높이부터 위는 startStrength만큼만 어둡다 (카메라 y)")]
    [SerializeField] private float topY = 46f;
    [Tooltip("이 높이부터 아래는 가장 어둡고 차갑다 (카메라 y)")]
    [SerializeField] private float bottomY = -44f;
    [Tooltip("맨 위(시작 위치)에서 어두운 정도. 0이면 기본 화면 그대로, 1이면 맨 아래만큼 어둡다")]
    [SerializeField, Range(0f, 1f)] private float startStrength = 0.45f;
    [Tooltip("내려간 정도(0 = 위, 1 = 아래)에 따른 세기")]
    [SerializeField] private AnimationCurve strength = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("시점이 갑자기 옮겨졌을 때 따라가는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] private float smoothTime = 0.25f;

    private Volume volume;
    private FridgeCamera_HTY view;
    private float velocity;

    private void Start()
    {
        volume = GetComponent<Volume>();
        if (Camera.main != null) view = Camera.main.GetComponent<FridgeCamera_HTY>();
        if (view == null)
        {
            Debug.LogWarning("메인 카메라에 FridgeCamera_HTY가 없어 깊이에 따른 화면 변화를 끕니다.", this);
            volume.weight = 0f;
            enabled = false;
            return;
        }
        volume.weight = TargetWeight();
    }

    private void LateUpdate()
    {
        // 증강 창이나 메뉴판이 게임을 멈춘 동안에도 이어지도록 실제 시간을 쓴다.
        volume.weight = Mathf.SmoothDamp(volume.weight, TargetWeight(), ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
    }

    private float TargetWeight()
    {
        if (!view.enabled) return 0f; // 컷신이 카메라를 가져간 동안에는 냉장고 밖이므로 기본 화면으로 돌아간다
        float depth = strength.Evaluate(Mathf.InverseLerp(topY, bottomY, view.transform.position.y));
        return Mathf.Lerp(startStrength, 1f, depth);
    }
}
