using UnityEngine;

/// <summary>
/// 음식을 3D 모델로 보여 준다. 음식의 SpriteRenderer는 화면에만 그리지 않고 그대로 두어,
/// 그 값을 읽거나 바꾸는 코드(테두리 빛, 섬광, 쥐, 손, 컷신)가 전과 똑같이 동작한다. 모델은 매 프레임 그 값을 따라간다.
/// 모델은 스프라이트 그림에 맞춰 앞으로 기울어 있으므로, 게임을 시작하면 선반 위에 반듯하게 세우고 바닥에 그림자를 깐다.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(10000)] // 다른 연출이 색과 위치를 다 바꾼 뒤에 따라간다.
public class KTH_FoodModel : MonoBehaviour
{
    [SerializeField] private MeshRenderer model;
    [SerializeField] private Texture2D texture;
    [Tooltip("모델에서 카메라와 가장 가까운 면의 위치 (음식 기준 z). 감염은 여기서 시작해 뒤로 번진다")]
    [SerializeField] private float frontZ = -1f;

    private const float MaxTilt = 40f;          // 이보다 많이 기운 음식(피자)은 납작해서 일부러 세워 둔 것이다 (도)
    private const float FrontGap = 0.05f;       // 앞면을 음식 평면보다 이만큼 뒤에 둔다. 선반 앞으로 튀어나오지 않는다
    private const float ShadowReach = 0.4f;     // 바닥에서 이만큼 떨어지면 그림자가 사라진다
    private const float ShadowSize = 1.25f;     // 음식 바닥에 대한 그림자의 크기
    private const float ShadowOpacity = 0.75f;
    private const float FridgeFloor = -49.2f;   // 냉장고 맨 아래. 선반과 달리 콜라이더가 없다 (FoodPlacement_HTY의 바닥과 같다)

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int FrontZId = Shader.PropertyToID("_FrontZ");
    private static readonly int PlaneZId = Shader.PropertyToID("_PlaneZ");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static Mesh shadowMesh;
    private static Material shadowMaterial;

    private SpriteRenderer source;
    private MaterialPropertyBlock block;
    private MaterialPropertyBlock shadowBlock;
    private Bounds body;            // 바로 세운 모델의 크기 (음식 기준)
    private Vector3 shadowPosition; // 그림자를 마지막으로 계산한 음식의 위치
    private float shadowY, shadowStrength;
    private bool isGrounded;

    private void OnEnable()
    {
        source = GetComponent<SpriteRenderer>();
        block ??= new MaterialPropertyBlock();
        source.forceRenderingOff = true;
        Follow();
    }

    private void OnDisable()
    {
        if (source != null) source.forceRenderingOff = false;
        if (model != null) model.enabled = false;
    }

    // 에디터에서는 씬에 놓인 모습을 바꾸지 않는다.
    private void Start()
    {
        if (Application.isPlaying && model != null) StandUp();
    }

    private void LateUpdate()
    {
        Follow();
        if (isGrounded) DrawShadow();
    }

    private void Follow()
    {
        if (model == null) return;
        model.enabled = source.enabled;
        if (!source.enabled) return;

        if (model.sortingLayerID != source.sortingLayerID) model.sortingLayerID = source.sortingLayerID;
        if (model.sortingOrder != source.sortingOrder) model.sortingOrder = source.sortingOrder;

        source.GetPropertyBlock(block); // KTH_Food가 넣은 감염 위치
        block.SetColor(TintId, source.color);
        block.SetFloat(FrontZId, frontZ);
        block.SetFloat(PlaneZId, transform.position.z);
        if (texture != null) block.SetTexture(BaseMapId, texture);
        model.SetPropertyBlock(block);
    }

    /// <summary>모델의 바닥을 수평으로 맞추고 콜라이더의 바닥에 붙인다.</summary>
    private void StandUp()
    {
        Transform target = model.transform;
        target.localRotation = StandingRotation(target.localRotation, out bool isLeaning);

        Bounds outline = GetOutline();
        if (!isLeaning)
        {
            // 똑바로 서면 윗면이 안 보여 낮아지므로, 균사가 닿는 모양(콜라이더)에 맞게 키를 되돌린다.
            Vector3 scale = target.localScale;
            scale.y *= Mathf.Clamp(outline.size.y / MeasureModel().size.y, 0.85f, 1.25f);
            target.localScale = scale;
        }

        body = MeasureModel();
        var move = new Vector3(isLeaning ? outline.center.x - body.center.x : 0f, outline.min.y - body.min.y, FrontGap / transform.lossyScale.z - body.min.z);
        target.localPosition += move;
        body.center += move;
        frontZ = FrontGap;

        shadowBlock = new MaterialPropertyBlock();
        shadowPosition = Vector3.positiveInfinity;
        isGrounded = true;
    }

    private static Quaternion StandingRotation(Quaternion tilted, out bool isLeaning)
    {
        float tilt = 2f * Mathf.Atan2(tilted.x, tilted.w) * Mathf.Rad2Deg;
        float turn = 2f * Mathf.Atan2(tilted.y, tilted.w) * Mathf.Rad2Deg;
        isLeaning = Mathf.Abs(tilt) > MaxTilt;
        return isLeaning ? Quaternion.Euler(tilt, 0f, 0f) : Quaternion.Euler(0f, turn, 0f);
    }

    // Awake에서 음식 자리를 잡을 때, 아직 세우지 않은 모델의 좌우 여백을 예측한다.
    internal Vector2 StandingSpan()
    {
        if (model == null) return Vector2.zero;
        var rotation = StandingRotation(model.transform.localRotation, out bool leaning);
        Bounds upright = MeasureModel(rotation);
        float shift = leaning ? GetOutline().center.x - upright.center.x : 0f;
        return new Vector2(upright.min.x + shift, upright.max.x + shift) * transform.lossyScale.x;
    }

    private Bounds GetOutline()
    {
        Vector2[] points = GetComponent<PolygonCollider2D>().points;
        var bounds = new Bounds(points[0], Vector3.zero);
        foreach (Vector2 point in points) bounds.Encapsulate(point);
        return bounds;
    }

    // 음식을 기준으로 잰 모델의 크기
    private Bounds MeasureModel() => MeasureModel(model.transform.localRotation);

    private Bounds MeasureModel(Quaternion rotation)
    {
        Transform target = model.transform;
        Matrix4x4 toFood = Matrix4x4.TRS(target.localPosition, rotation, target.localScale);
        Bounds mesh = model.GetComponent<MeshFilter>().sharedMesh.bounds;
        var bounds = new Bounds(toFood.MultiplyPoint3x4(mesh.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
            bounds.Encapsulate(toFood.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, corner)));
        }
        return bounds;
    }

    private void DrawShadow()
    {
        if (!source.enabled) return;
        if (transform.position != shadowPosition) FindGround();
        float opacity = ShadowOpacity * shadowStrength * source.color.a;
        if (opacity <= 0f) return;

        Vector3 center = transform.TransformPoint(body.center);
        Vector3 size = Vector3.Scale(body.extents, transform.lossyScale) * ShadowSize;
        var matrix = Matrix4x4.TRS(new Vector3(center.x, shadowY, center.z), Quaternion.identity, new Vector3(size.x, 1f, size.z));
        shadowBlock.SetFloat(OpacityId, opacity);
        Graphics.RenderMesh(new RenderParams(GetShadowMaterial()) { matProps = shadowBlock, layer = gameObject.layer }, GetShadowMesh(), 0, matrix);
    }

    // 음식이 들려 올라가면 바닥에서 멀어진 만큼 그림자가 옅어진다.
    private void FindGround()
    {
        const float Margin = 0.1f;
        shadowPosition = transform.position;
        Vector2 bottom = transform.TransformPoint(new Vector3(body.center.x, body.min.y));
        RaycastHit2D hit = Physics2D.Raycast(bottom + Vector2.up * Margin, Vector2.down, ShadowReach + Margin, LayerMask.GetMask("Wall"));
        float ground = hit.collider != null ? hit.point.y : FridgeFloor;
        shadowStrength = 1f - Mathf.Clamp01(Mathf.Abs(bottom.y - ground) / ShadowReach);
        shadowY = ground + 0.005f;
    }

    private static Material GetShadowMaterial()
    {
        if (shadowMaterial == null) shadowMaterial = new Material(Resources.Load<Shader>("KTH_ContactShadow"));
        return shadowMaterial;
    }

    // 바닥에 눕힌 -1 ~ 1 크기의 네모
    private static Mesh GetShadowMesh()
    {
        if (shadowMesh != null) return shadowMesh;
        shadowMesh = new Mesh
        {
            name = "Contact Shadow",
            vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        return shadowMesh;
    }
}
