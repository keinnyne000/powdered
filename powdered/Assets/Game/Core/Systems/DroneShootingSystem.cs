using System.Collections.Generic;
using Game.Core.Enemies;
using Game.Core.Guns;
using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// Makes drones shoot at the player. Each shot is aimed once, at the player's predicted position
    /// plus random spread, and flies straight (no homing).
    /// </summary>
    public class DroneShootSystem : ISimulationSystem
    {
        readonly GameState _state;
        readonly DroneConfig _cfg;
        readonly Dictionary<EnemyObject, float> _cooldowns = new();

        public DroneShootSystem(GameState state, GameConfig config)
        {
            _state = state;
            _cfg = config.DroneConfig;

            if (_cfg.projectilePrefab == null)
                Debug.LogWarning("DroneShootSystem: no Projectile Prefab set on GameConfig > Drone Config, drones won't shoot");
        }

        public void Tick(float dt)
        {
            // Run reset destroys every enemy without going through DeadEnemies
            if (_state.ResetRequested)
                _cooldowns.Clear();

            foreach (var dead in _state.DeadEnemies)
                _cooldowns.Remove(dead);

            if (_cfg.projectilePrefab == null || _state.playerTransform == null) return;
            if (!_state.Enemies.TryGetValue(EnemyType.Drone, out var drones)) return;

            Vector3 playerCenter = _state.playerTransform.position + Vector3.up;

            foreach (var drone in drones)
            {
                if (_state.DeadEnemies.Contains(drone)) continue;

                // New drones start on a full cooldown so they don't fire the instant they spawn
                if (!_cooldowns.TryGetValue(drone, out float cooldown))
                    cooldown = _cfg.fireInterval;
                cooldown -= dt;

                Vector3 pos = drone.transform.position;
                if (cooldown <= 0f && CanShoot(pos, playerCenter))
                {
                    var shot = Shoot(drone, pos, playerCenter, _state.moveDirection);
                    // Set after the shot so enemy upgrades can speed it up
                    cooldown = _cfg.fireInterval / Mathf.Max(0.01f, shot.FireRateMultiplier);
                }

                _cooldowns[drone] = Mathf.Max(cooldown, 0f);
            }
        }

        /// <summary>
        /// In range, and no wall between the drone and the player
        /// </summary>
        bool CanShoot(Vector3 from, Vector3 target)
        {
            if (Vector3.Distance(from, target) > _cfg.fireRange) return false;
            return !Physics.Linecast(from, target, _cfg.obstacleMask, QueryTriggerInteraction.Ignore);
        }

        EnemyShootAction Shoot(EnemyObject drone, Vector3 from, Vector3 target, Vector3 targetVelocity)
        {
            // Aim once, at the moment of firing, at where the player is predicted to be. The direction never changes after this.
            Vector3 aimPoint = PredictTarget(from, target, targetVelocity);
            Vector3 direction = ApplySpread((aimPoint - from).normalized);

            var shot = new EnemyShootAction(drone, from, direction, _cfg.projectilePrefab,
                _cfg.projectileDamage, _cfg.projectileSpeed, _cfg.projectileRadius, _cfg.projectileLifetime, _cfg.projectileHitMask)
            {
                TrailVfx = _cfg.projectileTrailVfx,
                ImpactVfx = _cfg.projectileImpactVfx,
            };
            shot.Trigger(_state);
            return shot;
        }

        /// <summary>
        /// Linear lead via iterated Euler: guess the flight time, step the target along its velocity
        /// by that time, recompute the flight time to the new point, repeat.
        /// Uses base projectile speed, so upgrades that change Speed after aiming aren't accounted for.
        /// </summary>
        Vector3 PredictTarget(Vector3 from, Vector3 target, Vector3 velocity)
        {
            float speed = _cfg.projectileSpeed;
            if (speed <= 0f) return target;

            // Jumps are short and arc back down, so linear vertical lead overshoots badly
            velocity.y *= _cfg.verticalLeadScale;

            Vector3 predicted = target;
            float t = Mathf.Min(Vector3.Distance(from, target) / speed, _cfg.projectileLifetime);
            for (int i = 0; i < _cfg.leadIterations; i++)
            {
                predicted = target + velocity * t;
                t = Mathf.Min(Vector3.Distance(from, predicted) / speed, _cfg.projectileLifetime);
            }
            // Lead conservatively: aim part way between where the player is and where they're predicted to be
            return Vector3.Lerp(target, predicted, _cfg.leadFraction);
        }

        /// <summary>
        /// Turns the direction by a random angle up to aimSpreadDegrees, around a random axis
        /// </summary>
        Vector3 ApplySpread(Vector3 direction)
        {
            if (_cfg.aimSpreadDegrees <= 0f) return direction;

            Vector3 perpendicular = Vector3.Cross(direction, Vector3.up);
            if (perpendicular.sqrMagnitude < 1e-6f)
                perpendicular = Vector3.Cross(direction, Vector3.right);

            Quaternion tilt = Quaternion.AngleAxis(Random.Range(0f, _cfg.aimSpreadDegrees), perpendicular);
            Quaternion roll = Quaternion.AngleAxis(Random.Range(0f, 360f), direction);
            return roll * tilt * direction;
        }
    }
}