using System.Collections.Generic;
using Game.Core;
using Game.Core.Sky;
using UnityEngine;

namespace Game.Presentation.Sky
{
    /// <summary>
    /// Pure functions that generate a cloud's puff layout and write it into a mesh as a merged
    /// cluster of flat-shaded icospheres. Only state: cached unit icospheres and reused scratch
    /// lists, so rebuilds don't allocate. Overlapping puffs leave depth creases that the outline
    /// pass inks as interior lines; puffs are coloured by Toon palette UV cell.
    /// </summary>
    public static class CloudMeshBuilder
    {
        static readonly Dictionary<int, (Vector3[] verts, int[] tris)> s_Icospheres = new();
        static readonly List<Vector3> s_Verts = new();
        static readonly List<Vector2> s_Uvs = new();
        static readonly List<int> s_Tris = new();

        /// <summary>Seeded base layout: a big core puff at the origin, smaller puffs further out</summary>
        public static CloudPuff[] Layout(GameConfig config, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();

            Vector2Int countRange = config.CloudPuffCountRange;
            int minCount = Mathf.Max(1, Mathf.Min(countRange.x, countRange.y));
            int maxCount = Mathf.Max(minCount, Mathf.Max(countRange.x, countRange.y));
            Vector2 radius = config.CloudPuffRadiusRange;
            Vector3 spread = config.CloudPuffSpread;
            int[] palette = config.CloudPaletteIndices;

            var puffs = new CloudPuff[rng.Next(minCount, maxCount + 1)];
            for (int k = 0; k < puffs.Length; k++)
            {
                // Point in the unit ball (rejection sampled); the core puff sits at the origin.
                Vector3 p = Vector3.zero;
                if (k > 0)
                {
                    do p = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f);
                    while (p.sqrMagnitude > 1f);
                }

                float r = Mathf.Lerp(radius.y, radius.x, p.magnitude) * Mathf.Lerp(0.85f, 1.15f, R());
                puffs[k] = new CloudPuff
                {
                    Centre = new Vector3(p.x * spread.x, Mathf.Abs(p.y) * spread.y, p.z * spread.z),
                    Radius = Mathf.Max(r, 0.01f),
                    Phase = R() * 100f,
                    PaletteIndex = palette != null && palette.Length > 0 ? palette[k % palette.Length] : 0,
                };
            }
            return puffs;
        }

        /// <summary>
        /// Writes the puffs, billowed at <paramref name="time"/>, into <paramref name="mesh"/> in place.
        /// Topology (triangles, UVs) is only rewritten when the vertex count changes.
        /// </summary>
        public static void Write(Mesh mesh, CloudPuff[] puffs, float time, GameConfig config)
        {
            var (icoVerts, icoTris) = Icosphere(config.CloudPuffSubdivisions);
            float amount = config.CloudBillowAmount;
            float drift = config.CloudBillowDrift;
            float t = time * config.CloudBillowSpeed;
            float bottomY = config.CloudBottomY;

            s_Verts.Clear();
            for (int k = 0; k < puffs.Length; k++)
            {
                CloudPuff puff = puffs[k];
                float ph = puff.Phase;
                float r = puff.Radius * (1f + amount * Signed(ph, t));
                Vector3 centre = puff.Centre + drift * new Vector3(Signed(ph + 17.3f, t), Signed(ph + 41.9f, t), Signed(ph + 73.1f, t));

                // Each triangle gets its own vertices so RecalculateNormals gives flat facets.
                for (int i = 0; i < icoTris.Length; i++)
                {
                    Vector3 v = centre + icoVerts[icoTris[i]] * r;
                    v.y = Mathf.Max(v.y, bottomY);
                    s_Verts.Add(v);
                }
            }

            bool topologyChanged = mesh.vertexCount != s_Verts.Count;
            if (topologyChanged)
            {
                mesh.Clear();
                mesh.indexFormat = s_Verts.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            }

            mesh.SetVertices(s_Verts);

            if (topologyChanged)
            {
                s_Uvs.Clear();
                s_Tris.Clear();
                for (int k = 0; k < puffs.Length; k++)
                {
                    Vector2 uv = PaletteUV(puffs[k].PaletteIndex);
                    for (int i = 0; i < icoTris.Length; i++)
                        s_Uvs.Add(uv);
                }
                for (int i = 0; i < s_Verts.Count; i++)
                    s_Tris.Add(i);
                mesh.SetUVs(0, s_Uvs);
                mesh.SetTriangles(s_Tris, 0);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        /// <summary>Perlin noise remapped to [-1, 1]</summary>
        static float Signed(float x, float y) => Mathf.PerlinNoise(x, y) * 2f - 1f;

        /// <summary>Centre of the palette cell for an index (0 = top-left). Matches ToonPaletteIndex in ToonCommon.hlsl</summary>
        static Vector2 PaletteUV(int index)
        {
            index = Mathf.Clamp(index, 0, 63);
            return new Vector2((index % 8 + 0.5f) / 8f, (7 - index / 8 + 0.5f) / 8f);
        }

        /// <summary>Unit icosphere (shared vertices), cached per subdivision level</summary>
        static (Vector3[] verts, int[] tris) Icosphere(int subdivisions)
        {
            subdivisions = Mathf.Clamp(subdivisions, 0, 4);
            if (s_Icospheres.TryGetValue(subdivisions, out var cached))
                return cached;

            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var verts = new List<Vector3>
            {
                new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0),
                new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g),
                new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1),
            };
            var tris = new List<int>
            {
                0, 11, 5,  0, 5, 1,  0, 1, 7,  0, 7, 10,  0, 10, 11,
                1, 5, 9,  5, 11, 4,  11, 10, 2,  10, 7, 6,  7, 1, 8,
                3, 9, 4,  3, 4, 2,  3, 2, 6,  3, 6, 8,  3, 8, 9,
                4, 9, 5,  2, 4, 11,  6, 2, 10,  8, 6, 7,  9, 8, 1,
            };

            for (int s = 0; s < subdivisions; s++)
            {
                var midpoints = new Dictionary<long, int>();
                int Midpoint(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (midpoints.TryGetValue(key, out int index))
                        return index;
                    index = verts.Count;
                    verts.Add((verts[a] + verts[b]) * 0.5f);
                    midpoints.Add(key, index);
                    return index;
                }

                var next = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Midpoint(a, b), bc = Midpoint(b, c), ca = Midpoint(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }

            var unit = new Vector3[verts.Count];
            for (int i = 0; i < unit.Length; i++)
                unit[i] = verts[i].normalized;

            var result = (unit, tris.ToArray());
            s_Icospheres.Add(subdivisions, result);
            return result;
        }
    }
}
