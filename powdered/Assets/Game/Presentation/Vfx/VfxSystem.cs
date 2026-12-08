using Game.Core;
using Game.Core.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Vfx
{
    /// <summary>
    /// Spawns, simulates and draws particles for every VfxDefinition.
    /// Drains GameState.VfxRequests, ticks emitters, integrates VfxState pools, then draws each
    /// pool with one instanced draw per 1023 particles (Powdered/ToonParticle material).
    /// </summary>
    public sealed class VfxSystem : IPresentationSystem
    {
        // Max instances per Graphics.RenderMeshInstanced call
        const int BatchSize = 1023;

        static readonly int EmissionId = Shader.PropertyToID("_Emission");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int FrameId = Shader.PropertyToID("_Frame");

        readonly GameState _state;
        readonly VfxState _vfx;
        readonly Mesh _quad;

        // Reused per batch so drawing allocates nothing
        readonly MaterialPropertyBlock _props = new();
        readonly Matrix4x4[] _matrices = new Matrix4x4[BatchSize];
        readonly float[] _emission = new float[BatchSize];
        readonly Vector4[] _tint = new Vector4[BatchSize];
        readonly float[] _frame = new float[BatchSize];

        public VfxSystem(GameState state, VfxState vfx)
        {
            _state = state;
            _vfx = vfx;
            _quad = CreateQuad();
        }

        public void Present(float dt)
        {
            foreach (var request in _state.VfxRequests)
                Play(request);
            _state.VfxRequests.Clear();

            TickEmitters(dt);

            Camera cam = Camera.main;
            foreach (var pool in _vfx.Pools.Values)
            {
                Integrate(pool, dt);
                if (cam != null)
                    Draw(pool, cam);
            }
        }

        void Play(in VfxRequest request)
        {
            var def = request.Definition;
            if (def == null)
                return;

            var pool = GetPool(def);
            for (int i = 0; i < def.burstCount; i++)
                Spawn(pool, request.Position, request.Rotation);

            bool following = request.Follow != null;
            if (def.rate > 0f && (def.duration > 0f || following))
            {
                _vfx.Emitters.Add(new VfxEmitter
                {
                    Definition = def,
                    Position = request.Position,
                    Rotation = request.Rotation,
                    TimeLeft = def.duration,
                    Following = following,
                    Follow = request.Follow,
                    PrevPosition = request.Position,
                });
            }
        }

        void TickEmitters(float dt)
        {
            for (int i = _vfx.Emitters.Count - 1; i >= 0; i--)
            {
                var e = _vfx.Emitters[i];

                if (e.Following)
                {
                    // Followed object destroyed: stop emitting, live particles play out
                    if (e.Follow == null)
                    {
                        _vfx.Emitters.RemoveAt(i);
                        continue;
                    }
                    e.PrevPosition = e.Position;
                    e.Position = e.Follow.position;
                    e.Accumulator += e.Definition.rate * dt;
                }
                else
                {
                    float step = Mathf.Min(dt, e.TimeLeft);
                    e.TimeLeft -= dt;
                    e.Accumulator += e.Definition.rate * step;
                }

                var pool = GetPool(e.Definition);
                int count = (int)e.Accumulator;
                e.Accumulator -= count;
                for (int n = 0; n < count; n++)
                {
                    // Spread along this frame's movement so fast emitters leave no gaps (no-op when static)
                    Vector3 pos = Vector3.Lerp(e.PrevPosition, e.Position, (n + 1f) / count);
                    Spawn(pool, pos, e.Rotation);
                }

                if (!e.Following && e.TimeLeft <= 0f)
                    _vfx.Emitters.RemoveAt(i);
                else
                    _vfx.Emitters[i] = e;
            }
        }

        ParticlePool GetPool(VfxDefinition def)
        {
            if (!_vfx.Pools.TryGetValue(def, out var pool))
            {
                // Once per definition: Draw skips pools with no material, so it would fail silently
                if (def.material == null)
                    Debug.LogWarning($"VfxSystem: '{def.name}' has no material assigned and will not be drawn", def);

                pool = new ParticlePool(def);
                _vfx.Pools.Add(def, pool);
            }
            return pool;
        }

        static void Spawn(ParticlePool pool, Vector3 position, Quaternion rotation)
        {
            if (pool.Count >= pool.Capacity)
                return;

            var def = pool.Definition;
            int i = pool.Count++;
            pool.Position[i] = position;
            pool.Velocity[i] = ConeDirection(rotation, def.coneAngle) * Random.Range(def.speed.x, def.speed.y);
            SpawnOffset(def.innerEdge, def.outerEdge, rotation, def.inwardSpeed,
                ref pool.Position[i], ref pool.Velocity[i]);
            pool.Axis[i] = Random.onUnitSphere;
            pool.Rotation[i] = Random.Range(def.startRotation.x, def.startRotation.y);
            pool.AngularSpeed[i] = Random.Range(def.angularSpeed.x, def.angularSpeed.y);
            pool.Age[i] = 0f;
            pool.Lifetime[i] = Mathf.Max(1e-3f, Random.Range(def.lifetime.x, def.lifetime.y));
            pool.Size[i] = Random.Range(def.startSize.x, def.startSize.y);
            pool.StartColor[i] = def.startColor.Evaluate(Random.value);
        }

        // Uniform point (by area) on the band between the two edge circles, around rotation's forward axis.
        // Radius and height share one t, so a sloped band is a cone frustum (stadium stands).
        static void SpawnOffset(VfxSpawnEdge inner, VfxSpawnEdge outer, Quaternion rotation, float inwardSpeed,
            ref Vector3 position, ref Vector3 velocity)
        {
            float r0 = inner.radius, r1 = outer.radius;
            float u = Random.value;
            float t = u;
            float r = r0;
            if (!Mathf.Approximately(r0, r1))
            {
                // Circumference grows with radius, so pick r by area (sqrt of lerped r²) instead of linearly
                r = Mathf.Sqrt(Mathf.Lerp(r0 * r0, r1 * r1, u));
                t = (r - r0) / (r1 - r0);
            }

            float phi = Random.value * 2f * Mathf.PI;
            Vector3 radial = rotation * new Vector3(Mathf.Cos(phi), Mathf.Sin(phi), 0f);
            position += radial * r + rotation * Vector3.forward * Mathf.Lerp(inner.height, outer.height, t);

            // A point has no meaningful radial direction
            if (r0 > 0f || r1 > 0f)
                velocity -= radial * inwardSpeed;
        }

        // Uniform direction inside a cone of the given half-angle around rotation's forward
        static Vector3 ConeDirection(Quaternion rotation, float halfAngleDeg)
        {
            float cosT = Mathf.Lerp(1f, Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad), Random.value);
            float sinT = Mathf.Sqrt(Mathf.Max(0f, 1f - cosT * cosT));
            float phi = Random.value * 2f * Mathf.PI;
            return rotation * new Vector3(sinT * Mathf.Cos(phi), sinT * Mathf.Sin(phi), cosT);
        }

        // Ages and moves particles. Geometry interaction (raycasts against the step) would go here.
        static void Integrate(ParticlePool pool, float dt)
        {
            var def = pool.Definition;
            float dragFactor = Mathf.Max(0f, 1f - def.drag * dt);
            Vector3 gravityStep = def.gravity * dt;

            // Backwards so the swap-back removal only moves already-processed particles
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                pool.Age[i] += dt;
                if (pool.Age[i] >= pool.Lifetime[i])
                {
                    Remove(pool, i);
                    continue;
                }

                pool.Velocity[i] = pool.Velocity[i] * dragFactor + gravityStep;
                pool.Position[i] += pool.Velocity[i] * dt;
                pool.Rotation[i] += pool.AngularSpeed[i] * dt;
            }
        }

        static void Remove(ParticlePool pool, int i)
        {
            int last = --pool.Count;
            if (i == last)
                return;
            pool.Position[i] = pool.Position[last];
            pool.Velocity[i] = pool.Velocity[last];
            pool.Axis[i] = pool.Axis[last];
            pool.Rotation[i] = pool.Rotation[last];
            pool.AngularSpeed[i] = pool.AngularSpeed[last];
            pool.Age[i] = pool.Age[last];
            pool.Lifetime[i] = pool.Lifetime[last];
            pool.Size[i] = pool.Size[last];
            pool.StartColor[i] = pool.StartColor[last];
        }

        void Draw(ParticlePool pool, Camera cam)
        {
            var def = pool.Definition;
            if (pool.Count == 0 || def.material == null)
                return;

            var mesh = def.mesh != null ? def.mesh : _quad;
            var rp = new RenderParams(def.material)
            {
                matProps = _props,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };

            Quaternion camRot = cam.transform.rotation;
            int frames = Mathf.Max(1, def.flipbookGrid.x) * Mathf.Max(1, def.flipbookGrid.y);

            for (int start = 0; start < pool.Count; start += BatchSize)
            {
                int n = Mathf.Min(BatchSize, pool.Count - start);
                for (int b = 0; b < n; b++)
                {
                    int i = start + b;
                    float t = pool.Age[i] / pool.Lifetime[i];

                    Quaternion rot = def.facing == VfxFacing.Billboard
                        ? camRot * Quaternion.AngleAxis(pool.Rotation[i], Vector3.forward)
                        : Quaternion.AngleAxis(pool.Rotation[i], pool.Axis[i]);
                    float size = pool.Size[i] * def.sizeOverLife.Evaluate(t);
                    _matrices[b] = Matrix4x4.TRS(pool.Position[i], rot, new Vector3(size, size, size));

                    _emission[b] = def.emissionOverLife.Evaluate(t) * def.emissionIntensity;
                    // Gradient colors are authored in sRGB; the project renders in linear
                    _tint[b] = (def.tintOverLife.Evaluate(t) * pool.StartColor[i]).linear;

                    int frame = def.flipbookMode == VfxFlipbookMode.OverLifetime
                        ? Mathf.Min(frames - 1, (int)(t * frames))
                        : (int)(pool.Age[i] * def.flipbookFps) % frames;
                    _frame[b] = frame;
                }

                // Full-length arrays every time: a property block fixes an array's size on first set
                _props.SetFloatArray(EmissionId, _emission);
                _props.SetVectorArray(TintId, _tint);
                _props.SetFloatArray(FrameId, _frame);
                Graphics.RenderMeshInstanced(rp, mesh, 0, _matrices, n);
            }
        }

        // Unit quad in the XY plane, facing -Z (toward the camera when billboarded)
        static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "VfxQuad" };
            mesh.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
            });
            mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f),
            });
            mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
