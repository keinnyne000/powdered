using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering.Editor
{
    /// <summary>
    /// Generates placeholder palette / hand-drawn / stitch textures and assigns them to any
    /// ToonRendererFeature whose slots are empty. Replace the PNGs (keeping import settings)
    /// or assign different textures on the feature to swap them out.
    /// </summary>
    public static class PlaceholderTextureGenerator
    {
        private const string Folder = "Assets/Rendering/Textures";
        private const string PalettePath = Folder + "/ToonPalette_8x8.png";
        private const string HandDrawnPath = Folder + "/HandDrawn_Placeholder.png";
        private const string StitchPath = Folder + "/Stitch_Placeholder.png";

        [MenuItem("Tools/Toon/Generate Placeholder Textures")]
        public static void Generate()
        {
            Directory.CreateDirectory(Folder);

            WritePng(PalettePath, MakePalette());
            WritePng(HandDrawnPath, MakeHandDrawn(256));
            WritePng(StitchPath, MakeStitch(128, 32));

            ConfigureImporter(PalettePath, sRGB: true, FilterMode.Point, TextureWrapMode.Clamp, mips: false);
            ConfigureImporter(HandDrawnPath, sRGB: false, FilterMode.Bilinear, TextureWrapMode.Repeat, mips: false);
            ConfigureImporter(StitchPath, sRGB: false, FilterMode.Trilinear, TextureWrapMode.Repeat, mips: true);

            AssignToFeatures(
                AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(HandDrawnPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(StitchPath));

            Debug.Log("Toon placeholder textures generated in " + Folder);
        }

        // 8 hue rows (top to bottom) x 8 value columns (dark to light).
        // Row 0 is the TOP of the image, matching the top row of UV cells.
        private static Texture2D MakePalette()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            for (int row = 0; row < 8; row++)
            {
                for (int col = 0; col < 8; col++)
                {
                    float hue = row / 8f;
                    float value = Mathf.Lerp(0.25f, 1f, col / 7f);
                    float sat = row == 7 ? 0f : 0.65f; // last row is a grayscale ramp
                    tex.SetPixel(col, 7 - row, Color.HSVToRGB(hue, sat, value));
                }
            }
            tex.Apply();
            return tex;
        }

        // R = pencil grain (fbm + streaks), G/B = smooth wobble vector. Tileable.
        private static Texture2D MakeHandDrawn(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;

                    float fbm = 0.5f * TileNoise(u, v, 8, 8, 11)
                              + 0.3f * TileNoise(u, v, 16, 16, 23)
                              + 0.2f * TileNoise(u, v, 32, 32, 37);
                    float streak = TileNoise(u, v, 4, 64, 51);
                    float grain = Mathf.Clamp01((0.6f * fbm + 0.4f * streak - 0.5f) * 1.8f + 0.5f);

                    float wx = TileNoise(u, v, 4, 4, 71);
                    float wy = TileNoise(u, v, 4, 4, 89);

                    tex.SetPixel(x, y, new Color(grain, wx, wy, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        // Cross-stitch "X" per cell with slight per-cell jitter. R = mask. Tileable.
        private static Texture2D MakeStitch(int size, int cell)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var pixels = new Color[size * size];
            var rng = new System.Random(1234);
            int cells = size / cell;
            const float halfThickness = 1.3f;

            for (int cy = 0; cy < cells; cy++)
            {
                for (int cx = 0; cx < cells; cx++)
                {
                    float inset = cell * 0.2f;
                    Vector2 origin = new Vector2(cx * cell, cy * cell);
                    Vector2 J() => new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * (cell * 0.12f);

                    Vector2 a0 = origin + new Vector2(inset, inset) + J();
                    Vector2 a1 = origin + new Vector2(cell - inset, cell - inset) + J();
                    Vector2 b0 = origin + new Vector2(cell - inset, inset) + J();
                    Vector2 b1 = origin + new Vector2(inset, cell - inset) + J();

                    for (int y = cy * cell; y < (cy + 1) * cell; y++)
                    {
                        for (int x = cx * cell; x < (cx + 1) * cell; x++)
                        {
                            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                            float d = Mathf.Min(SegmentDistance(p, a0, a1), SegmentDistance(p, b0, b1));
                            float m = Mathf.Clamp01(1f - (d - halfThickness));
                            pixels[y * size + x] = new Color(m, m, m, 1f);
                        }
                    }
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        // Periodic value noise: lattice of (fx, fy) cells wrapping at u,v = 1.
        private static float TileNoise(float u, float v, int fx, int fy, int seed)
        {
            float x = u * fx, y = v * fy;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float Lattice(int ix, int iy)
            {
                ix = ((ix % fx) + fx) % fx;
                iy = ((iy % fy) + fy) % fy;
                uint h = (uint)(ix * 374761393 + iy * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }

            float a = Mathf.Lerp(Lattice(x0, y0), Lattice(x0 + 1, y0), tx);
            float b = Mathf.Lerp(Lattice(x0, y0 + 1), Lattice(x0 + 1, y0 + 1), tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static void WritePng(string path, Texture2D tex)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureImporter(string path, bool sRGB, FilterMode filter, TextureWrapMode wrap, bool mips)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = sRGB;
            importer.filterMode = filter;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = mips;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        private static void AssignToFeatures(Texture2D palette, Texture2D handDrawn, Texture2D stitch)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null)
                    continue;

                foreach (var feature in data.rendererFeatures)
                {
                    if (feature is not ToonRendererFeature toon)
                        continue;

                    Undo.RecordObject(toon, "Assign toon placeholder textures");
                    if (toon.settings.palette == null) toon.settings.palette = palette;
                    if (toon.settings.handDrawn == null) toon.settings.handDrawn = handDrawn;
                    if (toon.settings.stitch == null) toon.settings.stitch = stitch;
                    EditorUtility.SetDirty(toon);
                    EditorUtility.SetDirty(data);
                }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
