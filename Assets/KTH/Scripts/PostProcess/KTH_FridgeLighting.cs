using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 냉장고 안의 빛. 양옆 벽을 은은하게 밝히는 조명과, 양쪽 위에서 가운데 아래로 비스듬히 떨어지는 빛줄기를 단다.
/// 화면 전체에 깔리는 환경광도 정한다. 냉장고 전체를 비추는 메인 조명은 씬의 Directional Light다.
/// 값은 플레이 중에 바꿔도 바로 보인다.
/// </summary>
public class KTH_FridgeLighting : MonoBehaviour
{
    [Tooltip("줄(Row_)들을 담은 오브젝트. 줄마다 양옆에 조명을 하나씩 단다")]
    [SerializeField] private Transform shelves;

    [Header("양옆 조명")]
    [SerializeField, ColorUsage(false)] private Color shelfColor = new Color(1f, 0.98f, 0.94f);
    [Tooltip("양옆 조명의 밝기. 0이면 끈다")]
    [SerializeField, Range(0f, 80f)] private float shelfIntensity = 16f;
    [SerializeField, Range(1f, 30f)] private float shelfRange = 16f;
    [Tooltip("줄 기준 조명의 위치. x는 가운데에서 양옆으로 떨어진 거리, y는 선반에서 위로, z는 작을수록 카메라 쪽이다")]
    [SerializeField] private Vector3 shelfOffset = new Vector3(17f, 4f, -4f);
    [Tooltip("조명을 가운데 쪽으로 기울이는 각도. 0이면 뒷벽을 똑바로 비춘다")]
    [SerializeField, Range(0f, 45f)] private float shelfTilt = 20f;

    [Header("사선 빛줄기")]
    [Tooltip("빛줄기의 밝기. 0이면 끈다")]
    [SerializeField, Range(0f, 6000f)] private float beamIntensity = 2600f;
    [SerializeField, Range(1f, 100f)] private float beamRange = 60f;
    [Tooltip("빛줄기가 퍼지는 각도. 작을수록 가늘고 또렷하다")]
    [SerializeField, Range(5f, 120f)] private float beamWidth = 17f;
    [Tooltip("빛줄기가 아래로 기우는 각도. 0이면 가로로, 90이면 똑바로 아래로 떨어진다")]
    [SerializeField, Range(0f, 90f)] private float beamSlope = 53f;
    [Tooltip("빛줄기가 뒷벽 쪽을 향하는 각도. 0이면 벽과 나란하다")]
    [SerializeField, Range(0f, 80f)] private float beamToWall = 18f;
    [Tooltip("줄 기준 빛줄기가 시작되는 위치")]
    [SerializeField] private Vector3 beamOffset = new Vector3(27.5f, 16f, -7f);
    [Tooltip("몇 줄마다 빛줄기를 하나씩 둘지. 촘촘하면 서로 겹쳐서 사선이 사라진다")]
    [SerializeField, Range(1, 10)] private int beamEveryRows = 3;

    [Header("환경광 (빛이 닿지 않는 곳의 밝기)")]
    [SerializeField, ColorUsage(false)] private Color ambient = new Color(0.24f, 0.252f, 0.336f);
    [Tooltip("하늘이 비치는 정도. 높이면 냉장고 벽에 푸른빛이 돈다")]
    [SerializeField, Range(0f, 1f)] private float reflection = 0.1f;

    // 둘 다 줄마다 왼쪽, 오른쪽 순서로 들어 있다.
    private readonly List<Light> shelfLights = new List<Light>();
    private readonly List<Light> beams = new List<Light>();

    private void Start()
    {
        foreach (Transform row in FindRows(shelves))
        {
            for (int side = 0; side < 2; side++)
            {
                shelfLights.Add(CreateLight("Shelf Light", row));
                beams.Add(CreateLight("Beam Light", row));
            }
        }
        Apply();
    }

    /// <summary>켜져 있는 줄(Row)을 모두 찾는다. 줄이 층(Floor)으로 한 번 더 묶인 씬도 있다.</summary>
    public static List<Transform> FindRows(Transform shelves)
    {
        var rows = new List<Transform>();
        foreach (Transform child in shelves.GetComponentsInChildren<Transform>())
        {
            if (child.name.StartsWith("Row_")) rows.Add(child);
        }
        return rows;
    }

    private void OnValidate()
    {
        if (Application.isPlaying && shelfLights.Count > 0) Apply();
    }

    private static Light CreateLight(string lightName, Transform row)
    {
        var created = new GameObject(lightName).AddComponent<Light>();
        created.transform.SetParent(row, false);
        created.type = LightType.Spot;
        created.shadows = LightShadows.None;
        return created;
    }

    private void Apply()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambient;
        RenderSettings.reflectionIntensity = reflection;

        for (int i = 0; i < shelfLights.Count; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float tilt = shelfTilt * Mathf.Deg2Rad;
            var toWall = new Vector3(-side * Mathf.Sin(tilt), 0f, Mathf.Cos(tilt));
            // 넓게 퍼지면서도 기울일 방향은 있게 한다.
            Set(shelfLights[i], side, shelfOffset, toWall, shelfIntensity, shelfRange, 179f, 120f);

            float slope = beamSlope * Mathf.Deg2Rad;
            float depth = beamToWall * Mathf.Deg2Rad;
            var downToCenter = new Vector3(-side * Mathf.Cos(slope) * Mathf.Cos(depth), -Mathf.Sin(slope) * Mathf.Cos(depth), Mathf.Sin(depth));
            float intensity = i / 2 % beamEveryRows == 0 ? beamIntensity : 0f;
            Set(beams[i], side, beamOffset, downToCenter, intensity, beamRange, beamWidth, beamWidth * 0.3f);
        }
    }

    private void Set(Light target, float side, Vector3 offset, Vector3 direction, float intensity, float range, float angle, float innerAngle)
    {
        if (target == null) return;
        target.transform.position = target.transform.parent.position + new Vector3(side * offset.x, offset.y, offset.z);
        target.transform.rotation = Quaternion.LookRotation(direction);
        target.color = shelfColor;
        target.intensity = intensity;
        target.range = range;
        target.spotAngle = angle;
        target.innerSpotAngle = innerAngle;
        target.enabled = intensity > 0f;
    }
}
