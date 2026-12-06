using Game.Core.Vfx;
using UnityEngine;

namespace Game.Core.Projectiles
{
    /// <summary>
    /// Who fired a projectile. Decides which modifier list applies and what a hit does.
    /// </summary>
    public enum Team
    {
        Player,
        Enemy,
    }

    /// <summary>
    /// Data for one projectile in flight. Moved and removed by ProjectileSystem.
    /// </summary>
    public sealed class Projectile
    {
        public readonly Team Team;
        // Optional. Follows Position. A gun with no projectile prefab fires invisible projectiles
        public readonly GameObject Visual;
        public Vector3 Position;
        public Vector3 Direction;
        public float Speed;
        public float Damage;
        // 0 = raycast. Above 0 = spherecast
        public float Radius;
        // Impulse applied to a Rigidbody this hits
        public float HitForce;
        public float TimeLeft;
        public LayerMask HitMask;
        // Optional
        public VfxDefinition ImpactVfx;

        public Projectile(GameObject visual, in ProjectileSpawnRequest request)
        {
            Visual = visual;
            Team = request.Team;
            Position = request.Origin;
            Direction = request.Direction;
            Speed = request.Speed;
            Damage = request.Damage;
            Radius = request.Radius;
            HitForce = request.HitForce;
            TimeLeft = request.Lifetime;
            HitMask = request.HitMask;
            ImpactVfx = request.ImpactVfx;
        }
    }

    /// <summary>
    /// A projectile waiting to be spawned. Queued by ProjectileSpawnAction, drained by ProjectileSystem.
    /// </summary>
    public struct ProjectileSpawnRequest
    {
        public Team Team;
        public GameObject Prefab;
        public Vector3 Origin;
        public Vector3 Direction;
        public float Speed;
        public float Damage;
        public float Radius;
        public float HitForce;
        public float Lifetime;
        public LayerMask HitMask;
        public VfxDefinition ImpactVfx;
        // Optional. Follows the visual, so it needs a Prefab
        public VfxDefinition TrailVfx;
    }
}
