using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering
{
    /// <summary>
    /// Full-screen hand-drawn outline. Reads camera color, depth, normals and _ToonIdTexture,
    /// writes a new color texture and makes it the camera color for the rest of the frame.
    /// </summary>
    public class ToonOutlinePass : ScriptableRenderPass
    {
        private static readonly int ToonIdTextureId = Shader.PropertyToID("_ToonIdTexture");
        private static readonly int HandDrawnTexId = Shader.PropertyToID("_HandDrawnTex");
        private static readonly int InkColorId = Shader.PropertyToID("_InkColor");
        private static readonly int OutlineWidthPxId = Shader.PropertyToID("_OutlineWidthPx");
        private static readonly int WidthMinMulId = Shader.PropertyToID("_WidthMinMul");
        private static readonly int WobblePxId = Shader.PropertyToID("_WobblePx");
        private static readonly int HdScaleId = Shader.PropertyToID("_HDScale");
        private static readonly int BoilFpsId = Shader.PropertyToID("_BoilFps");
        private static readonly int GrainStrengthId = Shader.PropertyToID("_GrainStrength");
        private static readonly int DepthThresholdId = Shader.PropertyToID("_DepthThreshold");
        private static readonly int NormalThresholdId = Shader.PropertyToID("_NormalThreshold");
        private static readonly int DepthEdgesId = Shader.PropertyToID("_DepthEdges");
        private static readonly int NormalEdgesId = Shader.PropertyToID("_NormalEdges");
        private static readonly int IdEdgesId = Shader.PropertyToID("_IdEdges");
        private static readonly int FadeStartId = Shader.PropertyToID("_FadeStart");
        private static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");

        private readonly Material _material;

        private class PassData
        {
            public TextureHandle source;
            public Material material;
        }

        public ToonOutlinePass(Material material)
        {
            _material = material;
            profilingSampler = new ProfilingSampler("Toon Outline");
            requiresIntermediateTexture = true;
            // Keeps the depth-normals prepass alive now that SSAO no longer requests it.
            ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
        }

        public void Setup(ToonRendererFeature.Settings s)
        {
            if (_material == null)
                return;

            _material.SetTexture(HandDrawnTexId, s.handDrawn != null ? s.handDrawn : Texture2D.grayTexture);
            _material.SetColor(InkColorId, s.inkColor);
            _material.SetFloat(OutlineWidthPxId, s.widthPx);
            _material.SetFloat(WidthMinMulId, s.widthMinMultiplier);
            _material.SetFloat(WobblePxId, s.wobblePx);
            _material.SetFloat(HdScaleId, s.handDrawnScale);
            _material.SetFloat(BoilFpsId, s.boilFps);
            _material.SetFloat(GrainStrengthId, s.grainStrength);
            _material.SetFloat(DepthThresholdId, s.depthThreshold);
            _material.SetFloat(NormalThresholdId, s.normalThreshold);
            _material.SetFloat(DepthEdgesId, s.depthEdges ? 1f : 0f);
            _material.SetFloat(NormalEdgesId, s.normalEdges ? 1f : 0f);
            _material.SetFloat(IdEdgesId, s.paletteIdEdges ? 1f : 0f);
            _material.SetFloat(FadeStartId, s.fadeStart);
            _material.SetFloat(FadeEndId, s.fadeEnd);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_material == null || !frameData.Contains<ToonFrameData>())
                return;

            var resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer)
                return;

            var toonData = frameData.Get<ToonFrameData>();
            if (!toonData.idTexture.IsValid())
                return;

            TextureHandle source = resourceData.activeColorTexture;
            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_ToonOutlineColor";
            desc.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Toon Outline", out var passData, profilingSampler))
            {
                passData.source = source;
                passData.material = _material;

                builder.UseTexture(source);
                if (resourceData.cameraDepthTexture.IsValid())
                    builder.UseTexture(resourceData.cameraDepthTexture);
                if (resourceData.cameraNormalsTexture.IsValid())
                    builder.UseTexture(resourceData.cameraNormalsTexture);
                builder.UseGlobalTexture(ToonIdTextureId);

                builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);

                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                {
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), data.material, 0);
                });
            }

            resourceData.cameraColor = destination;
        }
    }
}
