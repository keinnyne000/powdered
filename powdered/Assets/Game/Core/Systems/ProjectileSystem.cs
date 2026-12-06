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

                // Cast along this frame's movement so fast projectiles can't skip through things
                if (Cast(p, step, out RaycastHit hit))
                {
                    var hitAction = new ProjectileHitAction(p, hit);
                    hitAction.Trigger(_state);

                    if (hitAction.Destroy)
                    {
                        Remove(i);
                        continue;
                    }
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

        static bool Cast(Projectile p, float distance, out RaycastHit hit)
        {
            if (p.Radius <= 0f)
                return Physics.Raycast(p.Position, p.Direction, out hit, distance,
                    p.HitMask, QueryTriggerInteraction.Ignore);

            return Physics.SphereCast(p.Position, p.Radius, p.Direction, out hit, distance,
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
}
