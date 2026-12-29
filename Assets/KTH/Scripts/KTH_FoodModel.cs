using UnityEngine;

/// <summary>
/// 음식을 3D 모델로 보여 준다. 음식의 SpriteRenderer는 화면에만 그리지 않고 그대로 두어,
/// 그 값을 읽거나 바꾸는 코드(테두리 빛, 섬광, 쥐, 손, 컷신)가 전과 똑같이 동작한다. 모델은 매 프레임 그 값을 따라간다.
/// 놓인 자세는 KTH_FoodPose가 정해 주며, 바닥에는 그림자를 깐다.
/// 화면 밖에 있는 동안에는 모델과 그림자를 쉬게 한다. 감염과 재화는 KTH_Food가 계속 계산한다.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(10000)] // 다른 연출이 색과 위치를 다 바꾼 뒤에 따라간다.
public class KTH_FoodModel : MonoBehaviour
{
    [SerializeField] private MeshRenderer model;
    [SerializeField] private Texture2D texture;
    [Tooltip("모델에서 카메라와 가장 가까운 면의 위치 (음식 기준 z). 감염은 여기서 시작해 뒤로 번진다")]
    [SerializeField] private float frontZ = -1f;

    private const float ScreenMargin = 2f;      // 화면 밖으로 이만큼 벗어나야 쉰다 (유닛)
    private const float ShadowReach = 0.4f;     // 바닥에서 이만큼 떨어지면 그림자가 사라진다
    private const float ShadowSize = 1.25f;     // 음식 바닥에 대한 그림자의 크기
    private const float ShadowOpacity = 0.75f;
    private const float FridgeFloor = -49.2f;   // 냉장고 맨 아래. 선반과 달리 콜라이더가 없다 (FoodPlacement_HTY의 바닥과 같다)

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int FrontZId = Shader.PropertyToID("_FrontZ");
    private static readonly int PlaneZId = Shader.PropertyToID("_PlaneZ");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly Plane[] viewPlanes = new Plane[6];
    private static int viewFrame = -1;
    private static bool hasView;
    private static Mesh shadowMesh;
    private static Material shadowMaterial;

    private SpriteRenderer source;
    private MaterialPropertyBlock block;
    private MaterialPropertyBlock shadowBlock;
    private Bounds body;            // 모델을 감싸는 상자 (음식 기준)
    private Vector3 shadowPosition; // 그림자를 마지막으로 계산한 음식의 위치
    private float shadowY, shadowStrength;
    private bool isGrounded;
    private KTH_Food food;

    /// <summary>화면에 보이거나 곧 보일 자리에 있다.</summary>
    public bool IsOnScreen { get; private set; } = true;

    private void OnEnable()
    {
        source = GetComponent<SpriteRenderer>();
        food = GetComponent<KTH_Food>();
        block ??= new MaterialPropertyBlock();
        source.forceRenderingOff = true;
        Follow();
    }

    private void OnDisable()
    {
        if (source != null) source.forceRenderingOff = false;
        if (model != null) model.enabled = false;
    }

    private void LateUpdate()
    {
        bool wasOnScreen = IsOnScreen;
        IsOnScreen = CheckOnScreen();
        if (!IsOnScreen)
        {
            if (wasOnScreen && model != null) model.enabled = false;
            return;
        }
        if (!wasOnScreen && food != null) food.RefreshRenderer(); // 쉬는 동안 번진 감염을 한 번에 따라잡는다.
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

    /// <summary>모델을 정해진 자세로 놓는다.</summary>
    public void Place(KTH_FoodPose.Pose pose)
    {
        if (model == null) return;
        model.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
        model.transform.localScale = pose.scale;
        body = new Bounds(pose.center, pose.size);
        shadowBlock = new MaterialPropertyBlock();
        shadowPosition = Vector3.positiveInfinity;
        isGrounded = true;
    }

    /// <summary>모델의 모양을 바꾼다.</summary>
    public void SetMesh(Mesh mesh) => model.GetComponent<MeshFilter>().sharedMesh = mesh;

    /// <summary>모델 위의 점 (모델 기준)을 월드 위치로 바꾼다.</summary>
    public Vector3 ModelToWorld(Vector3 point) => model.transform.TransformPoint(point);

    /// <summary>모델 기준 길이 1이 월드에서 차지하는 길이.</summary>
    public float ModelScale => model.transform.lossyScale.x;

    // 음식 자리를 잡을 때 쓰는 모델의 좌우 끝
    internal Vector2 StandingSpan() => new Vector2(body.min.x, body.max.x) * transform.lossyScale.x;

    private bool CheckOnScreen()
    {
        if (!Application.isPlaying || !isGrounded) return true;
        if (viewFrame != Time.frameCount)
        {
            viewFrame = Time.frameCount;
            Camera view = Camera.main;
            hasView = view != null;
            if (hasView) GeometryUtility.CalculateFrustumPlanes(view, viewPlanes);
        }
        if (!hasView) return true;
        Vector3 size = Vector3.Scale(body.size, transform.lossyScale);
        // 돌아간 음식도 다 들어가도록 가장 긴 변으로 감싼다.
        float reach = Mathf.Max(size.x, size.y, size.z) + ScreenMargin * 2f;
        return GeometryUtility.TestPlanesAABB(viewPlanes, new Bounds(transform.TransformPoint(body.center), Vector3.one * reach));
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
