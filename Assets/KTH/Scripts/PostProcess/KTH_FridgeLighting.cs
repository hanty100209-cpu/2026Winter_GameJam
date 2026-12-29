using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 냉장고 안의 빛. 선반마다 위쪽 앞에 은은한 백색 조명을 하나씩 달고, 화면 전체에 깔리는 환경광을 정한다.
/// 냉장고 전체를 비추는 메인 조명은 씬의 Directional Light다.
/// 값은 플레이 중에 바꿔도 바로 보인다.
/// </summary>
public class KTH_FridgeLighting : MonoBehaviour
{
    [Tooltip("줄(Row)들의 부모. 줄 아래의 선반마다 조명을 하나씩 단다")]
    [SerializeField] private Transform shelves;

    [Header("선반 조명")]
    [SerializeField, ColorUsage(false)] private Color shelfColor = new Color(1f, 0.98f, 0.94f);
    [Tooltip("선반 조명의 밝기. 0이면 끈다")]
    [SerializeField, Range(0f, 8f)] private float shelfIntensity = 4.5f;
    [SerializeField, Range(1f, 15f)] private float shelfRange = 7f;
    [Tooltip("선반 기준 조명의 위치. y는 선반에서 위로, z는 작을수록 카메라 쪽이다")]
    [SerializeField] private Vector3 shelfOffset = new Vector3(0f, 3.6f, -2f);

    [Header("환경광 (빛이 닿지 않는 곳의 밝기)")]
    [SerializeField, ColorUsage(false)] private Color ambient = new Color(0.2f, 0.21f, 0.28f);
    [Tooltip("하늘이 비치는 정도. 높이면 냉장고 벽에 푸른빛이 돈다")]
    [SerializeField, Range(0f, 1f)] private float reflection = 0.1f;

    private readonly List<Light> lights = new List<Light>();

    private void Start()
    {
        foreach (Transform row in shelves)
        {
            foreach (Transform shelf in row)
            {
                var shelfLight = new GameObject("Shelf Light").AddComponent<Light>();
                shelfLight.transform.SetParent(shelf, false);
                shelfLight.type = LightType.Point;
                shelfLight.shadows = LightShadows.None;
                lights.Add(shelfLight);
            }
        }
        Apply();
    }

    private void OnValidate()
    {
        if (Application.isPlaying && lights.Count > 0) Apply();
    }

    private void Apply()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambient;
        RenderSettings.reflectionIntensity = reflection;

        foreach (Light shelfLight in lights)
        {
            if (shelfLight == null) continue;
            shelfLight.transform.localPosition = shelfOffset;
            shelfLight.color = shelfColor;
            shelfLight.intensity = shelfIntensity;
            shelfLight.range = shelfRange;
            shelfLight.enabled = shelfIntensity > 0f;
        }
    }
}
