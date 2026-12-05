using System.Collections.Generic;
using Game.Core.Enemies;
using UnityEngine;

namespace Game.Core.Guns
{
    public abstract class GameAction
    {
        public void Trigger(GameState state)
        {
            foreach (var modifier in GetModifiers(state)) modifier.Apply(this, state);
            Apply(state);
        }

        /// <summary>
        /// Which upgrade list applies to this action (player upgrades or enemy upgrades)
        /// </summary>
        protected abstract List<Modifier> GetModifiers(GameState state);

        protected virtual void Apply(GameState state) { }
    }

    public class ShootGameAction : GameAction
    {
        public Vector3 Direction;
        public Vector3 Origin;
        public float BonusDamage;
        // 1 = normal fire rate. 1.25 = 25% faster. Applied to the cooldown after the shot
        public float FireRateMultiplier;

        public ShootGameAction(Vector3 origin, Vector3 direction)
        {
            Direction = direction;
            Origin = origin;
            BonusDamage = 0f;
            FireRateMultiplier = 1f;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state) => state.CurrentGun.Fire(this, state);
    }

    /// <summary>
    /// An enemy firing a projectile. Enemy upgrades can change any field before the projectile spawns.
    /// </summary>
    public class EnemyShootAction : GameAction
    {
        public readonly EnemyObject Shooter;
        public Vector3 Origin;
        public Vector3 Direction;
        public float Damage;
        public float Speed;
        public float Radius;
        public float Lifetime;
        public GameObject ProjectilePrefab;
        // 1 = normal fire rate. 1.25 = 25% faster. Applied to the shooter's cooldown after the shot
        public float FireRateMultiplier = 1f;

        public EnemyShootAction(EnemyObject shooter, Vector3 origin, Vector3 direction, GameObject projectilePrefab,
            float damage, float speed, float radius, float lifetime)
        {
            Shooter = shooter;
            Origin = origin;
            Direction = direction;
            ProjectilePrefab = projectilePrefab;
            Damage = damage;
            Speed = speed;
            Radius = radius;
            Lifetime = lifetime;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state)
        {
            GameObject visual = Object.Instantiate(ProjectilePrefab, Origin, Quaternion.LookRotation(Direction));
            state.Projectiles.Add(new EnemyProjectile(visual, Direction, Speed, Damage, Radius, Lifetime));
        }
    }

    /// <summary>
    /// An enemy attack landing on the player. Enemy upgrades can change the damage or react to the hit.
    /// </summary>
    public class EnemyHitPlayerAction : GameAction
    {
        public float Damage;

        public EnemyHitPlayerAction(float damage) => Damage = damage;

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state)
        {
            state.TimeSinceLastHit = 0f;
            float before = state.PlayerHealth.Value;
            float after = Mathf.Max(0f, before - Damage);
            state.PlayerHealth.Value = after;

            Debug.Log($"Player hit for {Damage}, health: {after}");
            if (before > 0f && after <= 0f)
                Debug.Log("Player died");   // nothing handles death yet
        }
    }
}
