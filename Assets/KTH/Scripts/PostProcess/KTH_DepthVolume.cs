using HTY.Fridge;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 냉장고 위층은 덜 차갑게 두고, 아래로 내려갈수록 화면을 어둡고 더 차갑게 만든다.
/// 같은 오브젝트의 Volume에는 '맨 아래에서의 모습'을 넣어 두고, 시점 높이에 맞춰 그 세기(weight)와 색감을 바꾼다.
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

    [Header("맨 위의 색감 (맨 아래의 색감은 Volume 프로필에서 정한다)")]
    [Tooltip("맨 위의 색온도. 기본 Global Volume의 차가운 값과 startStrength만큼만 섞이므로, 화면에는 이 값보다 훨씬 약하게 보인다")]
    [SerializeField, Range(-100f, 100f)] private float topTemperature = -40f;
    [Tooltip("맨 위에서 화면에 곱하는 색. 이것도 startStrength만큼만 섞인다")]
    [SerializeField, ColorUsage(false)] private Color topFilter = new Color(0.93f, 0.97f, 1f);

    private Volume volume;
    private FridgeCamera_HTY view;
    private float velocity;
    private VolumeProfile profile; // 플레이 중에만 쓰는 복사본. 에셋의 값은 바뀌지 않는다
    private WhiteBalance whiteBalance;
    private ColorAdjustments colorAdjustments;
    private float bottomTemperature;
    private Color bottomFilter;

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

        profile = volume.profile;
        if (profile.TryGet(out whiteBalance)) bottomTemperature = whiteBalance.temperature.value;
        if (profile.TryGet(out colorAdjustments)) bottomFilter = colorAdjustments.colorFilter.value;

        volume.weight = TargetWeight();
        ApplyColor();
    }

    private void OnDestroy()
    {
        if (profile != null) Destroy(profile);
    }

    private void LateUpdate()
    {
        // 증강 창이나 메뉴판이 게임을 멈춘 동안에도 이어지도록 실제 시간을 쓴다.
        volume.weight = Mathf.SmoothDamp(volume.weight, TargetWeight(), ref velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        ApplyColor();
    }

    // 부드럽게 따라가는 weight에서 깊이를 되짚어, 색감도 어두워지는 속도와 똑같이 바뀌게 한다.
    private void ApplyColor()
    {
        float depth = Mathf.InverseLerp(startStrength, 1f, volume.weight);
        if (whiteBalance != null) whiteBalance.temperature.value = Mathf.Lerp(topTemperature, bottomTemperature, depth);
        if (colorAdjustments != null) colorAdjustments.colorFilter.value = Color.Lerp(topFilter, bottomFilter, depth);
    }

    private float TargetWeight()
    {
        if (!view.enabled) return 0f; // 컷신이 카메라를 가져간 동안에는 냉장고 밖이므로 기본 화면으로 돌아간다
        float depth = strength.Evaluate(Mathf.InverseLerp(topY, bottomY, view.transform.position.y));
        return Mathf.Lerp(startStrength, 1f, depth);
    }
}
