using HTY.Fridge;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

/// <summary>
/// 게임 씬에서 마우스 둘레를 밝히는 빛. 진짜 Light가 아니라, 포스트프로세싱이 끝난 화면에 직접 그리므로 그 영향을 받지 않는다.
/// 냉장고 어디에서나 같은 밝기로 켜져 있다.
/// KTH_UIPostProcessFeature가 UI를 먼저 그려 두므로 UI도 같이 밝아진다. 그래서 마우스가 UI 위에 있으면 끈다.
/// Main Camera에 FridgeCamera_HTY가 있는 씬에서만 동작한다.
/// </summary>
public class MouseLight : MonoBehaviour
{
    private const int LayerCount = 3;  // 한 번으로는 두 배까지만 밝아지는 화면 형식이 있어서 여러 번 겹친다. 세 번이면 여덟 배까지 된다
    private const float FadeSpeed = 8f; // UI에 들어가고 나올 때 1초에 바뀌는 정도
    private const string ShaderName = "KTH_MouseLight";
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int AreaId = Shader.PropertyToID("_Area");
    private static readonly int FlippedId = Shader.PropertyToID("_TargetIsFlipped");

    [SerializeField] private Color color = new Color(1f, 0.886f, 0.6f);
    [Tooltip("빛의 지름. 화면 세로를 1로 본 크기라서 1이면 화면 높이를 꽉 채운다.")]
    [SerializeField, Range(0.05f, 1.5f)] private float screenRadius = 0.42f;

    [Tooltip("밝기. 0이면 빛이 없고, 1이면 원래 화면보다 두 배, 3이면 네 배, 6이면 일곱 배 밝다.")]
    [FormerlySerializedAs("maxIntensity")]
    [SerializeField, Range(0f, 6f)] private float intensity = 4f;

    private Camera view;
    private FridgeCamera_HTY fridgeCamera;
    private Material material;
    private GlowPass pass;
    private float fade;
    private float shownIntensity;

    private void Awake()
    {
        material = new Material(Resources.Load<Shader>(ShaderName));
        pass = new GlowPass(material) { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
    }

    private void Start()
    {
        view = Camera.main;
        if (view == null || !view.TryGetComponent(out fridgeCamera)) enabled = false;
    }

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

    private void OnDestroy()
    {
        Destroy(material);
    }

    private void LateUpdate()
    {
        bool isOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        fade = Mathf.MoveTowards(fade, isOverUI ? 0f : 1f, FadeSpeed * Time.unscaledDeltaTime);
        // 컷신이 카메라를 가져간 동안에는 냉장고 밖이므로 끈다.
        shownIntensity = Mouse.current != null && fridgeCamera.enabled ? intensity * fade : 0f;
    }

    private void OnBeginCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering != view || shownIntensity <= 0f) return;

        Vector2 center = view.ScreenToViewportPoint(Mouse.current.position.ReadValue());
        float radius = screenRadius * 0.5f;
        material.SetVector(AreaId, new Vector4(center.x, center.y, radius / view.aspect, radius));
        material.SetColor(ColorId, color);
        // 여러 번 곱해서 (1 + shownIntensity)배가 되도록 한 번의 세기를 나눈다.
        material.SetFloat(StrengthId, Mathf.Pow(1f + shownIntensity, 1f / LayerCount) - 1f);
        view.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    private class GlowPass : ScriptableRenderPass
    {
        private class PassData
        {
            public Material material;
            public TextureHandle target;
        }

        private readonly Material material;

        public GlowPass(Material material) => this.material = material;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            using var builder = renderGraph.AddRasterRenderPass<PassData>("KTH Mouse Light", out var data);
            data.material = material;
            data.target = frameData.Get<UniversalResourceData>().activeColorTexture;
            builder.SetRenderAttachment(data.target, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
            {
                // 화면이 아니라 중간 텍스처에 그릴 때는 위아래가 뒤집혀 저장된다.
                bool flipped = context.GetTextureUVOrigin(in data.target) == TextureUVOrigin.BottomLeft;
                data.material.SetFloat(FlippedId, flipped ? 1f : 0f);
                context.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 6, LayerCount);
            });
        }
    }
}
