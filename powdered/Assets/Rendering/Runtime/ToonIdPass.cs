using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering
{
    /// <summary>Per-frame handles shared between the toon passes.</summary>
    public class ToonFrameData : ContextItem
    {
        public TextureHandle idTexture;

        public override void Reset()
        {
            idTexture = TextureHandle.nullHandle;
        }
    }

    /// <summary>
    /// Draws the "ToonID" pass of every toon material into an RG8 texture:
    /// R = (palette index + 1) / 255 (0 = nothing / non-toon), G = emissive flag.
    /// Uses its own depth buffer so it does not depend on the camera's prepass/copy-depth mode.
    /// The result is bound globally as _ToonIdTexture.
    /// </summary>
    public class ToonIdPass : ScriptableRenderPass
    {
        private static readonly ShaderTagId ToonIdTag = new ShaderTagId("ToonID");
        private static readonly int ToonIdTextureId = Shader.PropertyToID("_ToonIdTexture");

        private class PassData
        {
            public RendererListHandle rendererList;
        }

        public ToonIdPass()
        {
            profilingSampler = new ProfilingSampler("Toon ID");
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var renderingData = frameData.Get<UniversalRenderingData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            var lightData = frameData.Get<UniversalLightData>();

            RenderTextureDescriptor colorDesc = cameraData.cameraTargetDescriptor;
            colorDesc.graphicsFormat = GraphicsFormat.R8G8_UNorm;
            colorDesc.depthStencilFormat = GraphicsFormat.None;
            colorDesc.msaaSamples = 1;
            TextureHandle idTexture = UniversalRenderer.CreateRenderGraphTexture(renderGraph, colorDesc, "_ToonIdTexture", true);

            RenderTextureDescriptor depthDesc = cameraData.cameraTargetDescriptor;
            depthDesc.graphicsFormat = GraphicsFormat.None;
            depthDesc.depthStencilFormat = GraphicsFormat.D32_SFloat;
            depthDesc.msaaSamples = 1;
            TextureHandle idDepth = UniversalRenderer.CreateRenderGraphTexture(renderGraph, depthDesc, "_ToonIdDepth", true);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Toon ID", out var passData, profilingSampler))
            {
                DrawingSettings drawingSettings = CreateDrawingSettings(ToonIdTag, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
                var filteringSettings = new FilteringSettings(RenderQueueRange.opaque);
                var listParams = new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings);
                passData.rendererList = renderGraph.CreateRendererList(listParams);

                builder.UseRendererList(passData.rendererList);
                builder.SetRenderAttachment(idTexture, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(idDepth, AccessFlags.Write);
                builder.SetGlobalTextureAfterPass(idTexture, ToonIdTextureId);

                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(data.rendererList);
                });
            }

            var toonData = frameData.GetOrCreate<ToonFrameData>();
            toonData.idTexture = idTexture;
        }
    }
}
