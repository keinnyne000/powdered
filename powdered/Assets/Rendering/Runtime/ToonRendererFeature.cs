using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering
{
    /// <summary>
    /// Toon + hand-drawn outline extension for URP (Render Graph).
    /// - Pushes global look parameters used by the Powdered/Toon shader (palette, shadow tint, stitches).
    /// - ToonIdPass: renders palette index + emissive flag of toon objects to _ToonIdTexture.
    /// - ToonOutlinePass: full-screen depth/normal/palette-ID outlines, modulated by a hand-drawn texture.
    ///   Runs before transparents and post-processing, so bloom glow is never outlined.
    /// </summary>
    public class ToonRendererFeature : ScriptableRendererFeature
    {
        [Serializable]
        public class Settings
        {
            [Header("Textures (swappable)")]
            [Tooltip("8x8 palette. Pixel layout matches UV layout: top-left pixel = top-left UV cell. Point filter, no mips.")]
            public Texture2D palette;
            [Tooltip("Hand-drawn stroke texture. R = grain/pressure, GB = wobble vector (0.5 = none). Linear, repeat.")]
            public Texture2D handDrawn;
            [Tooltip("Stitch mask for shadowed areas (R channel). Repeat, mipmapped.")]
            public Texture2D stitch;

            [Header("Toon shading")]
            [Tooltip("Multiplier applied to the lit color in shadow (self + cast).")]
            public Color shadowTint = new Color(0.8f, 0.8f, 0.8f, 1f);
            [Range(0.001f, 0.25f)] public float bandSoftness = 0.02f;

            [Header("Stitches")]
            [Tooltip("RGB = stitch ink, A = strength.")]
            public Color stitchColor = new Color(0.08f, 0.06f, 0.1f, 0.85f);
            [Tooltip("Stitch texture repeats per world unit.")]
            [Min(0.01f)] public float stitchScale = 4f;
            [Range(1f, 32f)] public float stitchTriplanarSharpness = 8f;

            [Header("Outlines")]
            public bool outlinesEnabled = true;
            public Color inkColor = new Color(0.05f, 0.04f, 0.06f, 1f);
            [Range(0.5f, 6f)] public float widthPx = 1.5f;
            [Tooltip("Thinnest stroke as a fraction of widthPx (driven by the hand-drawn texture).")]
            [Range(0f, 1f)] public float widthMinMultiplier = 0.5f;
            [Range(0f, 8f)] public float wobblePx = 1.5f;
            [Tooltip("Screen-space scale of the hand-drawn texture (1 = one texel per pixel).")]
            [Min(0.01f)] public float handDrawnScale = 1f;
            [Tooltip("How often the stroke pattern jumps (\"boils\"). 0 = static.")]
            [Range(0f, 30f)] public float boilFps = 8f;
            [Range(0f, 1f)] public float grainStrength = 0.6f;

            [Header("Edge sources")]
            public bool depthEdges = true;
            [Tooltip("Relative depth difference (Sobel magnitude / distance) that starts an edge.")]
            [Min(0.001f)] public float depthThreshold = 0.1f;
            public bool normalEdges = true;
            [Min(0.001f)] public float normalThreshold = 0.4f;
            public bool paletteIdEdges = true;

            [Header("Distance fade (world units)")]
            [Min(0f)] public float fadeStart = 40f;
            [Min(0f)] public float fadeEnd = 80f;
        }

        public Settings settings = new Settings();

        [SerializeField] private Shader outlineShader;

        private ToonIdPass _idPass;
        private ToonOutlinePass _outlinePass;
        private Material _outlineMaterial;

        private static readonly int ToonPaletteId = Shader.PropertyToID("_ToonPalette");
        private static readonly int StitchTexId = Shader.PropertyToID("_StitchTex");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ToonShadowTint");
        private static readonly int BandSoftnessId = Shader.PropertyToID("_ToonBandSoftness");
        private static readonly int StitchScaleId = Shader.PropertyToID("_StitchScale");
        private static readonly int StitchColorId = Shader.PropertyToID("_StitchColor");
        private static readonly int StitchSharpnessId = Shader.PropertyToID("_StitchTriplanarSharpness");

        public override void Create()
        {
            _idPass = new ToonIdPass { renderPassEvent = RenderPassEvent.AfterRenderingPrePasses };

            if (outlineShader == null)
                outlineShader = Shader.Find("Hidden/Powdered/ToonOutline");

            CoreUtils.Destroy(_outlineMaterial);
            _outlineMaterial = outlineShader != null ? CoreUtils.CreateEngineMaterial(outlineShader) : null;

            _outlinePass = new ToonOutlinePass(_outlineMaterial) { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            SetGlobals();

            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection)
                return;

            renderer.EnqueuePass(_idPass);

            if (settings.outlinesEnabled && _outlineMaterial != null)
            {
                _outlinePass.Setup(settings);
                renderer.EnqueuePass(_outlinePass);
            }
        }

        private void SetGlobals()
        {
            Shader.SetGlobalTexture(ToonPaletteId, settings.palette != null ? settings.palette : Texture2D.whiteTexture);
            Shader.SetGlobalTexture(StitchTexId, settings.stitch != null ? settings.stitch : Texture2D.blackTexture);
            Shader.SetGlobalColor(ShadowTintId, settings.shadowTint);
            Shader.SetGlobalFloat(BandSoftnessId, settings.bandSoftness);
            Shader.SetGlobalFloat(StitchScaleId, settings.stitchScale);
            Shader.SetGlobalColor(StitchColorId, settings.stitchColor);
            Shader.SetGlobalFloat(StitchSharpnessId, settings.stitchTriplanarSharpness);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_outlineMaterial);
            _outlineMaterial = null;
        }
    }
}
