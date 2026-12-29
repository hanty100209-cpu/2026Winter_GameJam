using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 냉장고 안에 옅은 한기를 띄운다. 음식 뒤와 앞에 한 겹씩 깔며, 조명이 닿는 곳과 맨 아래에서만 눈에 띈다.
/// 값은 플레이 중에 바꿔도 바로 보인다.
/// </summary>
public class KTH_ColdMist : MonoBehaviour
{
    private const string ShaderName = "KTH_ColdMist";
    private const int MaxShelves = 32; // 셰이더의 MAX_SHELVES와 같아야 한다

    [Tooltip("줄(Row)들의 부모. 한기가 선반 위에 가라앉게 하는 데 쓴다")]
    [SerializeField] private Transform shelves;
    [Tooltip("한기를 띄울 냉장고 안쪽 범위 (월드 단위)")]
    [SerializeField] private Rect area = new Rect(-23.4f, -50f, 46.8f, 100f);

    [Header("보이는 정도")]
    [SerializeField, ColorUsage(false)] private Color color = new Color(0.72f, 0.86f, 1f);
    [Tooltip("평소에 보이는 정도. 자세히 봐야 보일 만큼만 둔다")]
    [SerializeField, Range(0f, 1f)] private float normal = 0.06f;
    [Tooltip("빛을 지나갈 때 보이는 정도")]
    [SerializeField, Range(0f, 1f)] private float inLight = 0.5f;
    [Tooltip("냉장고 맨 아래에서 보이는 정도")]
    [SerializeField, Range(0f, 1f)] private float atBottom = 0.5f;
    [Tooltip("맨 아래 한기가 보이기 시작하는 높이 (월드 단위)")]
    [SerializeField] private float bottomTop = -25f;
    [Tooltip("음식 앞을 지나는 한기의 진하기. 1이면 뒤쪽과 같다")]
    [SerializeField, Range(0f, 1f)] private float front = 0.3f;

    [Header("움직임")]
    [Tooltip("한기 덩어리의 크기 (월드 단위)")]
    [SerializeField, Range(1f, 20f)] private float size = 5f;
    [SerializeField, Range(0f, 1f)] private float speed = 0.12f;

    [Header("깊이 (작을수록 카메라 쪽)")]
    [SerializeField] private float backZ = 1.5f;
    [SerializeField] private float frontZ = -2f;

    private Mesh quad;
    private Material backMaterial, frontMaterial;
    private Transform backLayer, frontLayer;

    private void Start()
    {
        quad = new Mesh
        {
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        backLayer = CreateLayer("Mist Back", out backMaterial);
        frontLayer = CreateLayer("Mist Front", out frontMaterial);
        Apply();
    }

    private void OnDestroy()
    {
        Destroy(quad);
        Destroy(backMaterial);
        Destroy(frontMaterial);
    }

    private void OnValidate()
    {
        if (Application.isPlaying && frontLayer != null) Apply();
    }

    private Transform CreateLayer(string layerName, out Material material)
    {
        var layer = new GameObject(layerName);
        layer.transform.SetParent(transform, false);
        layer.AddComponent<MeshFilter>().sharedMesh = quad;
        material = new Material(Resources.Load<Shader>(ShaderName));

        var mesh = layer.AddComponent<MeshRenderer>();
        mesh.sharedMaterial = material;
        mesh.shadowCastingMode = ShadowCastingMode.Off;
        mesh.receiveShadows = false;

        var heights = new float[MaxShelves];
        List<Transform> rows = KTH_FridgeLighting.FindRows(shelves);
        int count = Mathf.Min(rows.Count, MaxShelves);
        for (int i = 0; i < count; i++) heights[i] = rows[i].position.y;
        material.SetFloatArray("_Shelves", heights);
        material.SetInteger("_ShelfCount", count);
        return layer.transform;
    }

    private void Apply()
    {
        Place(backLayer, backMaterial, backZ, 1f, 0f);
        Place(frontLayer, frontMaterial, frontZ, front, 31.7f); // 무늬가 뒤쪽과 겹치지 않게 다른 자리를 쓴다
    }

    private void Place(Transform layer, Material material, float z, float amount, float seed)
    {
        layer.position = new Vector3(area.center.x, area.center.y, z);
        layer.localScale = new Vector3(area.width, area.height, 1f);
        material.SetColor("_Color", color);
        material.SetFloat("_Base", normal * amount);
        material.SetFloat("_Lit", inLight * amount);
        material.SetFloat("_Bottom", atBottom * amount);
        material.SetFloat("_BottomTop", bottomTop);
        material.SetFloat("_Size", size);
        material.SetFloat("_Speed", speed);
        material.SetFloat("_Seed", seed);
        material.SetVector("_Area", new Vector4(area.xMin, area.yMin, area.width, area.height));
    }
}
