using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 화면에 덮이는 UI(Canvas Overlay, UI Toolkit)를 후처리 직전에 그려서 UI에도 후처리가 걸리게 한다.
/// Post Processing이 켜진 게임 카메라에만 작동하고, 나머지는 URP가 원래대로 후처리 뒤에 그린다.
/// </summary>
public class KTH_UIPostProcessFeature : ScriptableRendererFeature
{
    private UIPass uiPass;
    private LatePass latePass;

    public override void Create()
    {
        uiPass = new UIPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        latePass = new LatePass { renderPassEvent = RenderPassEvent.AfterRendering };
        RenderPipelineManager.endCameraRendering -= GiveBack;
        RenderPipelineManager.endCameraRendering += GiveBack;
    }

    protected override void Dispose(bool disposing) => RenderPipelineManager.endCameraRendering -= GiveBack;

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraData cameraData = renderingData.cameraData;
        if (cameraData.cameraType != CameraType.Game || cameraData.camera.targetTexture != null) return;
        if (!cameraData.postProcessEnabled || !cameraData.resolveFinalTarget || !cameraData.rendersOverlayUI) return;
        if (cameraData.isHDROutputActive) return; // HDR 모니터 출력에서는 URP가 UI를 따로 합성한다.
        renderer.EnqueuePass(uiPass);
        renderer.EnqueuePass(latePass);
    }

    // 카메라를 다 그렸으면 UI를 그리는 권한을 URP에 돌려준다. 돌려주지 않으면 엔진이 UI를 한 번 더 그린다.
    private static void GiveBack(ScriptableRenderContext context, Camera camera) =>
        SupportedRenderingFeatures.active.rendersUIOverlay = true;

    private class PassData
    {
        public RendererListHandle list;
        public TextureHandle target;
    }

    private class UIPass : ScriptableRenderPass
    {
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var cameraData = frameData.Get<UniversalCameraData>();
            var resources = frameData.Get<UniversalResourceData>();

            // Mask가 스텐실을 쓰므로, 장면의 깊이와 섞이지 않게 새 깊이 버퍼를 준다.
            TextureDesc size = renderGraph.GetTextureDesc(resources.activeColorTexture);
            TextureHandle depth = renderGraph.CreateTexture(new TextureDesc(size.width, size.height)
            {
                name = "KTH_UIDepth", format = GraphicsFormat.D24_UNorm_S8_UInt, msaaSamples = size.msaaSamples, clearBuffer = true,
            });

            using var builder = renderGraph.AddRasterRenderPass<PassData>("KTH UI Before Post Process", out var data);
            data.list = renderGraph.CreateUIOverlayRendererList(cameraData.camera, UISubset.UIToolkit_UGUI);
            builder.UseRendererList(data.list);
            builder.UseAllGlobalTextures(true);
            builder.SetRenderAttachment(resources.activeColorTexture, 0);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => context.cmd.DrawRendererList(data.list));

            // 이미 그렸으므로 이 카메라에서는 URP가 UI를 다시 그리지 않게 한다.
            SupportedRenderingFeatures.active.rendersUIOverlay = false;
        }
    }

    // URP 대신 맡은 나머지. OnGUI와 소프트웨어 커서는 후처리 없이 맨 위에 그린다.
    private class LatePass : ScriptableRenderPass
    {
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var cameraData = frameData.Get<UniversalCameraData>();
            using var builder = renderGraph.AddUnsafePass<PassData>("KTH OnGUI And Cursor", out var data);
            data.target = frameData.Get<UniversalResourceData>().backBufferColor;
            data.list = renderGraph.CreateUIOverlayRendererList(cameraData.camera, UISubset.LowLevel);
            builder.UseRendererList(data.list);
            builder.UseTexture(data.target, AccessFlags.Write);
            builder.SetRenderFunc(static (PassData data, UnsafeGraphContext context) =>
            {
                context.cmd.SetRenderTarget(data.target);
                context.cmd.DrawRendererList(data.list);
            });
        }
    }
}
