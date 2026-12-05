using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Rendering.Editor
{
    /// <summary>
    /// Bakes ToonPaletteData into a palette Texture2D and a Powdered/Toon Material, both stored
    /// as sub-assets of the data asset. Sub-assets are updated in place (never recreated) so
    /// renderer references survive re-bakes.
    /// Index i -> column i % GridSize, row i / GridSize counted from the top (matches ToonPaletteIndex).
    /// </summary>
    public static class ToonPaletteBaker
    {
        private const int GridSize = 8; // must match the 8 hardcoded in ToonCommon.hlsl
        private const int CellCount = GridSize * GridSize;
        private const string ShaderName = "Powdered/Toon";
        private const string EmissiveKeyword = "_TOON_EMISSIVE";

        // One-off migration source; delete together with ImportLegacyPng once palettes are seeded.
        private const string LegacyPngPath = "Assets/Rendering/Textures/ToonPalette_8x8.png";

        private static readonly int PaletteId = Shader.PropertyToID("_ToonPalette");
        private static readonly int EmissiveId = Shader.PropertyToID("_Emissive");
        private static readonly int EmissionIntensityId = Shader.PropertyToID("_EmissionIntensity");
        private static readonly int UseEmissionColorId = Shader.PropertyToID("_UseEmissionColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [MenuItem("CONTEXT/ToonPaletteData/Bake")]
        private static void BakeMenu(MenuCommand command) => Bake((ToonPaletteData)command.context);

        [MenuItem("CONTEXT/ToonPaletteData/Import Legacy PNG")]
        private static void ImportMenu(MenuCommand command) => ImportLegacyPng((ToonPaletteData)command.context);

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

            Object[] subAssets = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
            var tex = subAssets.OfType<Texture2D>().FirstOrDefault();
            var mat = subAssets.OfType<Material>().FirstOrDefault();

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
            tex.name = data.name + "_Palette";

            mat.shader = shader;
            mat.name = data.name + "_Material";
            mat.SetTexture(PaletteId, tex);
            mat.SetFloat(EmissiveId, data.emissive ? 1f : 0f);
            if (data.emissive) mat.EnableKeyword(EmissiveKeyword);
            else mat.DisableKeyword(EmissiveKeyword);
            mat.SetFloat(EmissionIntensityId, data.emissionIntensity);
            mat.SetFloat(UseEmissionColorId, data.useEmissionColor ? 1f : 0f);
            mat.SetColor(EmissionColorId, data.emissionColor);

            EditorUtility.SetDirty(tex);
            EditorUtility.SetDirty(mat);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log($"Baked {data.name} -> {mat.name}", data);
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

        public static void ImportLegacyPng(ToonPaletteData data)
        {
            if (!File.Exists(LegacyPngPath))
            {
                Debug.LogError($"{LegacyPngPath} not found.", data);
                return;
            }

            // Decode the file bytes directly so the importer doesn't need isReadable.
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(LegacyPngPath)) || tex.width != GridSize || tex.height != GridSize)
            {
                Debug.LogError($"{LegacyPngPath} is not a {GridSize}x{GridSize} image.", data);
                Object.DestroyImmediate(tex);
                return;
            }

            Undo.RecordObject(data, "Import toon palette");
            data.colors = new Color[CellCount];
            for (int i = 0; i < CellCount; i++)
                data.colors[i] = tex.GetPixel(i % GridSize, GridSize - 1 - i / GridSize);
            Object.DestroyImmediate(tex);

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }
    }
}
