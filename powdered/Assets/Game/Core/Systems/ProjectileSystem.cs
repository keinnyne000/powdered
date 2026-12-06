using Game.Core.Guns;
using Game.Core.Projectiles;
using Game.Core.Vfx;
using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// Spawns queued projectiles, moves every projectile (player and enemy) in a straight line,
    /// triggers ProjectileHitAction on hit, and removes projectiles that hit something or run out of time
    /// </summary>
    public class ProjectileSystem : ISimulationSystem
    {
        readonly GameState _state;
        // Reused every cast. Hits past the buffer size in one step are dropped
        readonly RaycastHit[] _hits = new RaycastHit[16];

        public ProjectileSystem(GameState state)
        {
            _state = state;
        }

        public void Tick(float dt)
        {
            SpawnQueued();

            // Loop backwards so projectiles can be removed while looping
            for (int i = _state.Projectiles.Count - 1; i >= 0; i--)
            {
                var p = _state.Projectiles[i];
                p.TimeLeft -= dt;

                if (p.TimeLeft <= 0f)
                {
                    Remove(i);
                    continue;
                }

                float step = p.Speed * dt;

                // Cast along this frame's movement so fast projectiles can't skip through things.
                // Hits are handled nearest first; a piercing projectile can hit several things in one step
                int count = CastAll(p, step, _hits);
                System.Array.Sort(_hits, 0, count, HitComparer.Instance);
                bool destroyed = false;
                for (int h = 0; h < count; h++)
                {
                    RaycastHit hit = _hits[h];
                    // Colliders the cast starts inside (e.g. the drone that fired it). SphereCast never reported these
                    if (hit.distance <= 0f && hit.point == Vector3.zero) continue;

                    var target = hit.collider.GetComponentInParent<IDamageable>();
                    if (target != null && p.HitTargets != null && p.HitTargets.Contains(target)) continue;

                    var hitAction = new ProjectileHitAction(p, hit);
                    hitAction.Trigger(_state);

                    if (hitAction.Destroy)
                    {
                        destroyed = true;
                        break;
                    }

                    if (target != null)
                        (p.HitTargets ??= new System.Collections.Generic.HashSet<IDamageable>()).Add(target);
                }

                if (destroyed)
                {
                    Remove(i);
                    continue;
                }

                // Straight line, same direction every frame
                p.Position += p.Direction * step;
                if (p.Visual != null)
                    p.Visual.transform.position = p.Position;
            }
        }

        void SpawnQueued()
        {
            foreach (var request in _state.ProjectileSpawnRequests)
            {
                GameObject visual = request.Prefab != null
                    ? Object.Instantiate(request.Prefab, request.Origin, Quaternion.LookRotation(request.Direction))
                    : null;
                _state.Projectiles.Add(new Projectile(visual, request));

                // Stops by itself when Remove destroys the visual
                if (visual != null && request.TrailVfx != null)
                    _state.VfxRequests.Add(new VfxRequest(request.TrailVfx, visual.transform, visual.transform.rotation));
            }
            _state.ProjectileSpawnRequests.Clear();
        }

        static int CastAll(Projectile p, float distance, RaycastHit[] results)
        {
            if (p.Radius <= 0f)
                return Physics.RaycastNonAlloc(p.Position, p.Direction, results, distance,
                    p.HitMask, QueryTriggerInteraction.Ignore);

            return Physics.SphereCastNonAlloc(p.Position, p.Radius, p.Direction, results, distance,
                p.HitMask, QueryTriggerInteraction.Ignore);
        }

        void Remove(int index)
        {
            var p = _state.Projectiles[index];
            if (p.Visual != null)
                Object.Destroy(p.Visual);
            _state.Projectiles.RemoveAt(index);
        }
    }

    sealed class HitComparer : System.Collections.Generic.IComparer<RaycastHit>
    {
        public static readonly HitComparer Instance = new();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
