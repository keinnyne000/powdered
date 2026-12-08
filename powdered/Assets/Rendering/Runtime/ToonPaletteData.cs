using System;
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

        [Header("Detail")]
        [Tooltip("Grayscale masks (R channel) scattered in world space (cracks, pebbles, ...). Max 5. All must share size, format and mip count; borders should be black. Empty = no detail. Ignored on emissive palettes.")]
        public Texture2D[] detailTextures;
        [Tooltip("Per palette entry, parallel to colors: which detail textures it allows and its scale level. Edited through the grid in the inspector.")]
        public ToonDetailEntry[] detailEntries = new ToonDetailEntry[64];
        [Tooltip("Chance (0-1) that a hash cell spawns a decal.")]
        [Range(0f, 1f)] public float detailFrequency = 0.3f;
        [Tooltip("World size of a hash cell at scale level 0. Levels between min and max are log-spaced. Decals reach up to one cell past their own and may overlap.")]
        [Min(0.01f)] public float detailScaleMin = 0.5f;
        [Tooltip("World size of a hash cell at scale level 7.")]
        [Min(0.01f)] public float detailScaleMax = 4f;
        [Tooltip("rgb = detail ink, a = strength.")]
        public Color detailColor = new Color(0f, 0f, 0f, 0.5f);
        [Tooltip("Hashed with the cell coordinates so palettes side by side don't share placement.")]
        public float detailSeed;
    }

    /// <summary>
    /// Detail settings for one palette entry. textureN allows detailTextures[N]; scaleLevel
    /// picks a log-spaced cell size between detailScaleMin (0) and detailScaleMax (7).
    /// Baked into one byte of the detail map by ToonPaletteBaker. Data only.
    /// </summary>
    [Serializable]
    public struct ToonDetailEntry
    {
        public bool texture0, texture1, texture2, texture3, texture4;
        [Range(0, 7)] public int scaleLevel;
    }
}
