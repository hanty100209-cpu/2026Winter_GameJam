using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 게임 배경(냉장고와 음식)에 레트로 필터를 씌운다. HUD와 증강 창 같은 UI는 그 위에 그려지므로 글자는 선명하게 남는다.
/// 값은 플레이 중에 바꿔도 바로 보인다.
/// </summary>
public class KTH_RetroFilter : MonoBehaviour
{
    private const string ShaderName = "KTH_RetroFilter";
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int DotSizeId = Shader.PropertyToID("_DotSize");
    private static readonly int PixelateId = Shader.PropertyToID("_Pixelate");
    private static readonly int ScanlineId = Shader.PropertyToID("_Scanline");
    private static readonly int ColorSplitId = Shader.PropertyToID("_ColorSplit");
    private static readonly int ColorStepsId = Shader.PropertyToID("_ColorSteps");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int VignetteId = Shader.PropertyToID("_Vignette");

    [Tooltip("필터 전체의 진하기. 0이면 원래 화면 그대로다.")]
    [SerializeField, Range(0f, 1f)] private float strength = 0.6f;

    [Header("세부")]
    [Tooltip("도트와 주사선 한 줄의 크기 (세로 1080 화면 기준 픽셀)")]
    [SerializeField, Range(2f, 12f)] private float dotSize = 3f;
    [Tooltip("도트로 뭉개는 정도. 높이면 작은 글자가 읽기 어려워진다.")]
    [SerializeField, Range(0f, 1f)] private float pixelate = 0.35f;
    [Tooltip("가로 주사선의 진하기")]
    [SerializeField, Range(0f, 1f)] private float scanline = 0.25f;
    [Tooltip("빨강과 파랑이 양옆으로 어긋나는 거리 (가로 1920 화면 기준 픽셀)")]
    [SerializeField, Range(0f, 6f)] private float colorSplit = 1f;
    [Tooltip("색 단계 수. 적을수록 옛날 게임기처럼 색이 뚝뚝 끊긴다.")]
    [SerializeField, Range(4, 64)] private int colorSteps = 24;
    [Tooltip("화면에 곱하는 색")]
    [SerializeField, ColorUsage(false)] private Color tint = Color.white;
    [Tooltip("가장자리를 어둡게 하는 정도")]
    [SerializeField, Range(0f, 1f)] private float vignette = 0.25f;

    private Material material;
    private RetroPass pass;

    private void Awake()
    {
        material = new Material(Resources.Load<Shader>(ShaderName));
        // KTH_UIPostProcessFeature가 UI를 그리기 바로 전에 건다.
        pass = new RetroPass(material) { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1 };
    }

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

    private void OnDestroy() => Destroy(material);

    private void OnBeginCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (strength <= 0f || rendering != Camera.main) return;

        material.SetFloat(StrengthId, strength);
        material.SetFloat(DotSizeId, dotSize);
        material.SetFloat(PixelateId, pixelate);
        material.SetFloat(ScanlineId, scanline);
        material.SetFloat(ColorSplitId, colorSplit);
        material.SetFloat(ColorStepsId, colorSteps);
        material.SetColor(TintId, tint);
        material.SetFloat(VignetteId, vignette);
        rendering.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    private class RetroPass : ScriptableRenderPass
    {
        private readonly Material material;

        public RetroPass(Material material)
        {
            this.material = material;
            requiresIntermediateTexture = true; // 화면을 읽어야 하므로 모니터에 바로 그리지 않게 한다
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;

            TextureHandle source = resources.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "KTH_RetroFilter";
            desc.clearBuffer = false;
            TextureHandle filtered = renderGraph.CreateTexture(desc);

            renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, filtered, material, 0), "KTH Retro Filter");
            resources.cameraColor = filtered; // 이후의 후처리는 필터를 씌운 화면을 쓴다
        }
    }
}
