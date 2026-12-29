using UnityEngine;

/// <summary>
/// 음식을 3D 모델로 보여 준다. 음식의 SpriteRenderer는 화면에만 그리지 않고 그대로 두어,
/// 그 값을 읽거나 바꾸는 코드(테두리 빛, 섬광, 쥐, 손, 컷신)가 전과 똑같이 동작한다. 모델은 매 프레임 그 값을 따라간다.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(10000)] // 다른 연출이 색과 위치를 다 바꾼 뒤에 따라간다.
public class KTH_FoodModel : MonoBehaviour
{
    [SerializeField] private MeshRenderer model;
    [SerializeField] private Texture2D texture;
    [Tooltip("모델에서 카메라와 가장 가까운 면의 위치 (음식 기준 z). 감염은 여기서 시작해 뒤로 번진다")]
    [SerializeField] private float frontZ = -1f;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int FrontZId = Shader.PropertyToID("_FrontZ");

    private SpriteRenderer source;
    private MaterialPropertyBlock block;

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

    private void LateUpdate() => Follow();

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
        if (texture != null) block.SetTexture(BaseMapId, texture);
        model.SetPropertyBlock(block);
    }
}
