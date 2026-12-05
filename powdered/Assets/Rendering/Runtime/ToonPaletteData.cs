using UnityEngine;

namespace Game.Rendering
{
    /// <summary>
    /// Source of truth for one Powdered/Toon material: its 8x8 palette, emission and stitch settings.
    /// ToonPaletteBaker (right-click the asset header > Bake) writes a palette Texture2D and a
    /// Material as sub-assets of this asset. Entry i maps to palette cell i: left->right,
    /// top->bottom (same index as ToonPaletteIndex in ToonCommon.hlsl). Data only.
    /// </summary>
    [CreateAssetMenu(fileName = "ToonPalette", menuName = "Powdered/Toon Palette")]
    public class ToonPaletteData : ScriptableObject
    {
        [Tooltip("64 entries, left->right then top->bottom. Inserting/removing shifts every later cell.")]
        public Color[] colors = new Color[64];

        [Header("Emission")]
        [Tooltip("Unshaded at HDR intensity; no bands, stitches or outlines.")]
        public bool emissive;
        public float emissionIntensity = 3f;
        public bool useEmissionColor;
        [ColorUsage(false, true)] public Color emissionColor = Color.white;

        [Header("Stitches")]
        [Tooltip("Stitch sprite size multiplier for this material (1 = global ToonRendererFeature scale, 2 = twice as large).")]
        [Min(0.01f)] public float stitchSize = 1f;
    }
}
