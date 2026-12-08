using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Rendering.Editor
{
    /// <summary>
    /// Generates placeholder hand-drawn / stitch textures and assigns them to any
    /// ToonRendererFeature whose slots are empty. Replace the PNGs (keeping import settings)
    /// or assign different textures on the feature to swap them out.
    /// </summary>
    public static class PlaceholderTextureGenerator
    {
        private const string Folder = "Assets/Rendering/Textures";
        private const string HandDrawnPath = Folder + "/HandDrawn_Placeholder.png";
        private const string StitchPath = Folder + "/Stitch_Placeholder.png";
        // Detail decal masks for ToonPaletteData.detailTextures: shared size/format/mips, readable, black borders.
        private const string PebblePath = Folder + "/Detail_Pebble_Placeholder.png";
        private const string CrackPath = Folder + "/Detail_Crack_Placeholder.png";
        private const string CirclePath = Folder + "/Detail_Circle_Placeholder.png";
        private const int DetailSize = 128;

        [MenuItem("Tools/Toon/Generate Placeholder Textures")]
        public static void Generate()
        {
            Directory.CreateDirectory(Folder);

            WritePng(HandDrawnPath, MakeHandDrawn(256));
            WritePng(StitchPath, MakeStitch(128, 32));
            WritePng(PebblePath, MakePebbles(DetailSize));
            WritePng(CrackPath, MakeCrack(DetailSize));
            WritePng(CirclePath, MakeCircle(DetailSize));

            ConfigureImporter(HandDrawnPath, sRGB: false, FilterMode.Bilinear, TextureWrapMode.Repeat, mips: false);
            ConfigureImporter(StitchPath, sRGB: false, FilterMode.Trilinear, TextureWrapMode.Repeat, mips: true);
            foreach (string path in new[] { PebblePath, CrackPath, CirclePath })
                ConfigureImporter(path, sRGB: false, FilterMode.Trilinear, TextureWrapMode.Clamp, mips: true, readable: true, singleChannel: true);

            AssignToFeatures(
                AssetDatabase.LoadAssetAtPath<Texture2D>(HandDrawnPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(StitchPath));

            Debug.Log("Toon placeholder textures generated in " + Folder);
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

        // A few lumpy filled blobs clustered around the centre. R = mask.
        private static Texture2D MakePebbles(int size)
        {
            var rng = new System.Random(4321);
            float R() => (float)rng.NextDouble();
            int count = 4 + rng.Next(3);
            var centers = new Vector2[count];
            var radii = new float[count];
            var seeds = new int[count];
            for (int i = 0; i < count; i++)
            {
                radii[i] = size * Mathf.Lerp(0.07f, 0.14f, R());
                // Keep blob + wobble inside the 4px margin.
                float maxOffset = size * 0.5f - 4f - radii[i] * 1.25f;
                float ang = R() * Mathf.PI * 2f, dist = Mathf.Sqrt(R()) * maxOffset;
                centers[i] = new Vector2(size * 0.5f, size * 0.5f) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                seeds[i] = rng.Next(1000);
            }

            return Fill(size, p =>
            {
                float m = 0f;
                for (int i = 0; i < count; i++)
                {
                    Vector2 d = p - centers[i];
                    float a = Mathf.Atan2(d.y, d.x) / (Mathf.PI * 2f) + 0.5f;
                    float wobble = Mathf.Lerp(0.8f, 1.2f, TileNoise(a, 0f, 6, 1, seeds[i]));
                    m = Mathf.Max(m, Mathf.Clamp01(radii[i] * wobble - d.magnitude + 0.5f));
                }
                return m;
            });
        }

        // Jagged random-walk crack from near the centre with a few tapering branches. R = mask.
        private static Texture2D MakeCrack(int size)
        {
            var rng = new System.Random(8765);
            float R() => (float)rng.NextDouble();
            var segments = new System.Collections.Generic.List<(Vector2 a, Vector2 b, float halfWidth)>();
            float lo = 8f, hi = size - 8f; // max half-width ~3px -> >= 4px black margin

            void Walk(Vector2 start, float dir, int steps, float step, float width, int branches)
            {
                Vector2 p = start;
                for (int s = 0; s < steps; s++)
                {
                    dir += (R() - 0.5f) * 1.2f;
                    Vector2 next = p + new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * step * Mathf.Lerp(0.6f, 1.2f, R());
                    if (next.x < lo || next.x > hi || next.y < lo || next.y > hi) break;
                    float w = width * (1f - s / (float)steps) + 0.4f;
                    segments.Add((p, next, w));
                    if (branches > 0 && s > 0 && R() < 0.3f)
                    {
                        branches--;
                        Walk(next, dir + (R() < 0.5f ? -1f : 1f) * Mathf.Lerp(0.5f, 1.1f, R()), steps / 2, step * 0.8f, w * 0.7f, 0);
                    }
                    p = next;
                }
            }

            Vector2 c = new Vector2(size * 0.5f, size * 0.5f) + new Vector2(R() - 0.5f, R() - 0.5f) * size * 0.1f;
            float baseDir = R() * Mathf.PI * 2f;
            // Two arms in roughly opposite directions so the crack runs through the centre.
            Walk(c, baseDir, 9, size * 0.06f, 2.2f, 2);
            Walk(c, baseDir + Mathf.PI, 7, size * 0.06f, 2.2f, 1);

            return Fill(size, p =>
            {
                float m = 0f;
                foreach (var (a, b, hw) in segments)
                    m = Mathf.Max(m, Mathf.Clamp01(hw - SegmentDistance(p, a, b) + 0.5f));
                return m;
            });
        }

        // Anti-aliased ring. R = mask.
        private static Texture2D MakeCircle(int size)
        {
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.35f, halfThickness = 3f;
            return Fill(size, p => Mathf.Clamp01(halfThickness - Mathf.Abs((p - c).magnitude - radius) + 0.5f));
        }

        // Evaluates mask(pixel centre) into a linear, mipmapped RGBA32 texture (R=G=B=mask, A=1).
        private static Texture2D Fill(int size, System.Func<Vector2, float> mask)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float m = mask(new Vector2(x + 0.5f, y + 0.5f));
                    pixels[y * size + x] = new Color(m, m, m, 1f);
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

        // singleChannel imports R only as R8. Default + no alpha + uncompressed gives RGB24, which a
        // Texture2DArray can't be created with (R8G8B8_UNorm isn't sampleable on D3D).
        private static void ConfigureImporter(string path, bool sRGB, FilterMode filter, TextureWrapMode wrap, bool mips, bool readable = false, bool singleChannel = false)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = singleChannel ? TextureImporterType.SingleChannel : TextureImporterType.Default;
            importer.sRGBTexture = sRGB;
            importer.filterMode = filter;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = mips;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = readable;
            if (singleChannel)
            {
                // singleChannelComponent is only exposed on TextureImporterSettings. Read after the
                // properties above so SetTextureSettings writes them back unchanged.
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
                importer.SetTextureSettings(settings);
            }
            importer.SaveAndReimport();
        }

        private static void AssignToFeatures(Texture2D handDrawn, Texture2D stitch)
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
