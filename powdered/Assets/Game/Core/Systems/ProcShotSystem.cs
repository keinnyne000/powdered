using Game.Core.Enemies;
using Game.Core.Guns;
using Game.Core.Projectiles;
using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// A shard an upgrade fires at an enemy (ricochet, spawn auto-attack). Queued in GameState.ProcShotRequests
    /// </summary>
    public struct ProcShotRequest
    {
        public Vector3 Origin;
        public EnemyObject Target;
        public float Damage;
        // Optional. Never hit by this shard (e.g. the enemy a ricochet bounced off)
        public IDamageable Ignore;
    }

    /// <summary>
    /// Turns GameState.ProcShotRequests into player projectiles aimed at each target's current position,
    /// using the current gun's projectile settings. Proc shots count as on-hit but never ricochet (IsProc).
    /// Requests are resolved a tick after they are queued, so targets queued on spawn have been placed.
    /// Must run before ProjectileSystem.
    /// </summary>
    public class ProcShotSystem : ISimulationSystem
    {
        readonly GameState _state;

        public ProcShotSystem(GameState state)
        {
            _state = state;
        }

        public void Tick(float dt)
        {
            GunDefinition gun = _state.CurrentGun;
            if (gun == null)
            {
                _state.ProcShotRequests.Clear();
                return;
            }

            foreach (var request in _state.ProcShotRequests)
            {
                var target = request.Target;
                if (target == null || _state.DeadEnemies.Contains(target)) continue;

                Vector3 toTarget = target.transform.position - request.Origin;
                if (toTarget.sqrMagnitude < 0.0001f) continue;

                new ProjectileSpawnAction(new ProjectileSpawnRequest
                {
                    Team = Team.Player,
                    Prefab = gun.ProjectilePrefab,
                    Origin = request.Origin,
                    Direction = toTarget.normalized,
                    Speed = gun.ProjectileSpeed,
                    Damage = request.Damage,
                    Radius = gun.ProjectileRadius,
                    HitForce = gun.HitForce,
                    Lifetime = gun.ProjectileLifetime,
                    HitMask = gun.HitMask,
                    ImpactVfx = gun.ImpactVfx,
                    IsProc = true,
                    Ignore = request.Ignore,
                }).Trigger(_state);
            }
            _state.ProcShotRequests.Clear();
        }
    }
}
