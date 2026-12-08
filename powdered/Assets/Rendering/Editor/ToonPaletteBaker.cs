using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Game.Rendering.Editor
{
    /// <summary>
    /// Bakes ToonPaletteData into a palette Texture2D, a detail Texture2DArray (when detail
    /// textures are set) with its 8x8 per-entry detail map, and a Powdered/Toon Material, all stored as sub-assets of the data asset. Sub-assets are updated in place (never recreated) so
    /// renderer references survive re-bakes.
    /// Index i -> column i % GridSize, row i / GridSize counted from the top (matches ToonPaletteIndex).
    /// </summary>
    public static class ToonPaletteBaker
    {
        private const int GridSize = 8; // must match the 8 hardcoded in ToonCommon.hlsl
        private const int CellCount = GridSize * GridSize;
        private const string ShaderName = "Powdered/Toon";
        private const string EmissiveKeyword = "_TOON_EMISSIVE";
        private const string PaletteSuffix = "_Palette";
        private const string DetailKeyword = "_TOON_DETAIL";
        private const string DetailSuffix = "_Detail";
        private const string DetailMapSuffix = "_DetailMap";
        public const int MaxDetailTextures = 5;  // bits 0-4 of the R8 detail map
        public const int DetailScaleLevels = 8;  // bits 5-7 of the R8 detail map

        private static readonly int PaletteId = Shader.PropertyToID("_ToonPalette");
        private static readonly int StitchSizeId = Shader.PropertyToID("_StitchSize");
        private static readonly int EmissiveId = Shader.PropertyToID("_Emissive");
        private static readonly int EmissionIntensityId = Shader.PropertyToID("_EmissionIntensity");
        private static readonly int UseEmissionColorId = Shader.PropertyToID("_UseEmissionColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int DetailArrayId = Shader.PropertyToID("_ToonDetailArray");
        private static readonly int DetailId = Shader.PropertyToID("_Detail");
        private static readonly int DetailMapId = Shader.PropertyToID("_ToonDetailMap");
        private static readonly int DetailFrequencyId = Shader.PropertyToID("_DetailFrequency");
        private static readonly int DetailScaleMinId = Shader.PropertyToID("_DetailScaleMin");
        private static readonly int DetailScaleMaxId = Shader.PropertyToID("_DetailScaleMax");
        private static readonly int DetailColorId = Shader.PropertyToID("_DetailColor");
        private static readonly int DetailSeedId = Shader.PropertyToID("_DetailSeed");

        [MenuItem("CONTEXT/ToonPaletteData/Bake")]
        private static void BakeMenu(MenuCommand command) => Bake((ToonPaletteData)command.context);

        public static void Bake(ToonPaletteData data)
        {
            string path = AssetDatabase.GetAssetPath(data);
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogError($"{data.name}: save the palette asset before baking.", data);
                return;
            }

            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"Shader {ShaderName} not found.", data);
                return;
            }

            Texture2D[] detailTextures = data.detailTextures ?? new Texture2D[0];
            if (!ValidateDetailTextures(detailTextures, data)) return;

            Object[] subAssets = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
            // Matched by name so stray Texture2D sub-assets are never mistaken for the palette.
            var tex = subAssets.OfType<Texture2D>().FirstOrDefault(t => t.name.EndsWith(PaletteSuffix));
            var mat = subAssets.OfType<Material>().FirstOrDefault();
            var detail = subAssets.OfType<Texture2DArray>().FirstOrDefault(t => t.name.EndsWith(DetailSuffix));
            var detailMap = subAssets.OfType<Texture2D>().FirstOrDefault(t => t.name.EndsWith(DetailMapSuffix));

            if (tex == null)
            {
                tex = new Texture2D(GridSize, GridSize, TextureFormat.RGBA32, mipChain: false, linear: false);
                AssetDatabase.AddObjectToAsset(tex, data);
            }
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.AddObjectToAsset(mat, data);
            }

            WritePalette(tex, data.colors, data);
            tex.name = data.name + PaletteSuffix;

            mat.shader = shader;
            mat.name = data.name + "_Material";
            mat.SetTexture(PaletteId, tex);
            mat.SetFloat(StitchSizeId, data.stitchSize);
            mat.SetFloat(EmissiveId, data.emissive ? 1f : 0f);
            if (data.emissive) mat.EnableKeyword(EmissiveKeyword);
            else mat.DisableKeyword(EmissiveKeyword);
            mat.SetFloat(EmissionIntensityId, data.emissionIntensity);
            mat.SetFloat(UseEmissionColorId, data.useEmissionColor ? 1f : 0f);
            mat.SetColor(EmissionColorId, data.emissionColor);

            detail = BakeDetail(detail, detailTextures, data);
            detailMap = BakeDetailMap(detailMap, detailTextures.Length, data);
            bool useDetail = detail != null && !data.emissive;
            mat.SetTexture(DetailArrayId, detail);
            mat.SetTexture(DetailMapId, detailMap);
            mat.SetFloat(DetailId, useDetail ? 1f : 0f);
            if (useDetail) mat.EnableKeyword(DetailKeyword);
            else mat.DisableKeyword(DetailKeyword);
            mat.SetFloat(DetailFrequencyId, data.detailFrequency);
            if (data.detailScaleMin > data.detailScaleMax)
                Debug.LogWarning($"{data.name}: detailScaleMin > detailScaleMax; baked swapped.", data);
            mat.SetFloat(DetailScaleMinId, Mathf.Min(data.detailScaleMin, data.detailScaleMax));
            mat.SetFloat(DetailScaleMaxId, Mathf.Max(data.detailScaleMin, data.detailScaleMax));
            mat.SetColor(DetailColorId, data.detailColor);
            mat.SetFloat(DetailSeedId, data.detailSeed);

            EditorUtility.SetDirty(tex);
            EditorUtility.SetDirty(mat);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log($"Baked {data.name} -> {mat.name}", data);
        }

        // All slices of a Texture2DArray share size, format and mips. Readable so the CPU data
        // can be copied into the array sub-asset (GPU-only copies would not serialize).
        private static bool ValidateDetailTextures(Texture2D[] textures, ToonPaletteData data)
        {
            if (textures.Length == 0) return true;
            if (textures.Length > MaxDetailTextures)
            {
                Debug.LogError($"{data.name}: {textures.Length} detail textures, max {MaxDetailTextures}. Bake aborted.", data);
                return false;
            }
            Texture2D first = textures[0];
            for (int i = 0; i < textures.Length; i++)
            {
                Texture2D t = textures[i];
                string error =
                    t == null ? "is empty" :
                    !t.isReadable ? "needs Read/Write enabled in its import settings" :
                    t.width != first.width || t.height != first.height ? $"is {t.width}x{t.height}, expected {first.width}x{first.height}" :
                    t.graphicsFormat != first.graphicsFormat ? $"is {t.graphicsFormat}, expected {first.graphicsFormat}" :
                    t.mipmapCount != first.mipmapCount ? $"has {t.mipmapCount} mips, expected {first.mipmapCount}" :
                    null;
                if (error == null) continue;
                Debug.LogError($"{data.name}: detail texture {i} {error}. Bake aborted.", data);
                return false;
            }
            return true;
        }

        // Updates the array in place when its layout still matches, so references survive.
        // Returns null (and removes the sub-asset) when there are no detail textures.
        private static Texture2DArray BakeDetail(Texture2DArray arr, Texture2D[] textures, ToonPaletteData data)
        {
            Texture2D first = textures.Length > 0 ? textures[0] : null;
            bool layoutMatches = arr != null && first != null
                && arr.width == first.width && arr.height == first.height && arr.depth == textures.Length
                && arr.graphicsFormat == first.graphicsFormat && arr.mipmapCount == first.mipmapCount;

            if (arr != null && !layoutMatches)
            {
                AssetDatabase.RemoveObjectFromAsset(arr);
                Object.DestroyImmediate(arr, true);
                arr = null;
            }
            if (first == null) return null;

            if (arr == null)
            {
                var flags = first.mipmapCount > 1 ? TextureCreationFlags.MipChain : TextureCreationFlags.None;
                arr = new Texture2DArray(first.width, first.height, textures.Length, first.graphicsFormat, flags, first.mipmapCount);
                AssetDatabase.AddObjectToAsset(arr, data);
            }

            arr.name = data.name + DetailSuffix;
            arr.wrapMode = TextureWrapMode.Clamp;
            arr.filterMode = first.filterMode;
            arr.anisoLevel = first.anisoLevel;
            for (int slice = 0; slice < textures.Length; slice++)
                for (int mip = 0; mip < first.mipmapCount; mip++)
                    arr.SetPixelData(textures[slice].GetPixelData<byte>(mip), mip, slice);
            arr.Apply(updateMipmaps: false);
            EditorUtility.SetDirty(arr);
            return arr;
        }

        // 8x8 R8 map, same texel layout as the palette. Byte = bits 0-4: detail slices allowed on
        // that entry, bits 5-7: scale level. Slice bits past textureCount are dropped. Returns null
        // (and removes the sub-asset) when there are no detail textures.
        private static Texture2D BakeDetailMap(Texture2D map, int textureCount, ToonPaletteData data)
        {
            if (textureCount == 0)
            {
                if (map != null)
                {
                    AssetDatabase.RemoveObjectFromAsset(map);
                    Object.DestroyImmediate(map, true);
                }
                return null;
            }

            if (map == null)
            {
                map = new Texture2D(GridSize, GridSize, TextureFormat.R8, mipChain: false, linear: true);
                AssetDatabase.AddObjectToAsset(map, data);
            }

            ToonDetailEntry[] entries = data.detailEntries ?? new ToonDetailEntry[0];
            if (entries.Length != CellCount)
                Debug.LogWarning($"{data.name}: {entries.Length} detail entries, expected {CellCount}. Missing cells bake as no detail, extras are ignored.", data);

            int allowed = (1 << textureCount) - 1;
            bool dropped = false;
            var bytes = new byte[CellCount];
            for (int i = 0; i < CellCount; i++)
            {
                ToonDetailEntry e = i < entries.Length ? entries[i] : default;
                int m = (e.texture0 ? 1 : 0) | (e.texture1 ? 2 : 0) | (e.texture2 ? 4 : 0) | (e.texture3 ? 8 : 0) | (e.texture4 ? 16 : 0);
                dropped |= (m & ~allowed) != 0;
                int level = Mathf.Clamp(e.scaleLevel, 0, DetailScaleLevels - 1);
                bytes[(GridSize - 1 - i / GridSize) * GridSize + i % GridSize] = (byte)((m & allowed) | level << 5);
            }
            if (dropped)
                Debug.LogWarning($"{data.name}: detail entries enable textures past index {textureCount - 1}; those were dropped.", data);

            map.name = data.name + DetailMapSuffix;
            map.filterMode = FilterMode.Point;
            map.wrapMode = TextureWrapMode.Clamp;
            map.SetPixelData(bytes, 0);
            map.Apply(updateMipmaps: false);
            EditorUtility.SetDirty(map);
            return map;
        }

        // World cell size for a scale level. Must match ToonDetailMask in ToonCommon.hlsl.
        public static float DetailCellSize(float min, float max, int level)
        {
            float lo = Mathf.Min(min, max), hi = Mathf.Max(min, max);
            return lo * Mathf.Pow(hi / lo, level / (float)(DetailScaleLevels - 1));
        }

        private static void WritePalette(Texture2D tex, Color[] colors, ToonPaletteData data)
        {
            colors ??= new Color[0];
            if (colors.Length != CellCount)
                Debug.LogWarning($"{data.name}: {colors.Length} colors, expected {CellCount}. Missing cells bake as black, extras are ignored.", data);

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int i = 0; i < CellCount; i++)
            {
                Color c = i < colors.Length ? colors[i] : Color.black;
                c.a = 1f;
                tex.SetPixel(i % GridSize, GridSize - 1 - i / GridSize, c);
            }
            tex.Apply(updateMipmaps: false);
        }
    }
}
