using Game.Core.Vfx;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Core.Guns
{
    /// <summary>
    /// Stats for one gun. Data only, holds no behaviour.
    /// Every gun fires projectiles: ShootGameAction spawns them, ProjectileSystem moves them and handles hits.
    /// </summary>
    [CreateAssetMenu(menuName = "Guns/Gun", fileName = "newGun")]
    public class GunDefinition : ScriptableObject
    {
        [Header("Firing")]
        [Tooltip("Shots per second")]
        [SerializeField, Min(0.01f)] private float fireRate = 4f;
        [Tooltip("Hold to keep firing. Off means one shot per click")]
        [SerializeField] private bool automatic;
        [Tooltip("Projectiles spawned per shot")]
        [SerializeField, Min(1)] private int projectileCount = 1;
        [Tooltip("Random spread in degrees. 0 is perfectly accurate")]
        [SerializeField, Range(0f, 15f)] private float spreadDegrees;

        [Header("Projectile")]
        [SerializeField] private GameObject projectilePrefab;
        [Tooltip("Units per second")]
        [SerializeField, Min(0.01f)] private float projectileSpeed = 100f;
        [Tooltip("0 = raycast. Above 0 = spherecast with this radius")]
        [SerializeField, Min(0f)] private float projectileRadius;
        [Tooltip("Max distance a projectile travels before it disappears")]
        [SerializeField, Min(0f)] private float range = 100f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Effects")]
        [SerializeField, Min(0f)] private float damage = 10f;
        [Tooltip("Impulse applied to a Rigidbody the projectile hits. Does not affect the player")]
        [FormerlySerializedAs("knockbackForce")]
        [SerializeField, Min(0f)] private float hitForce = 20f;
        [Tooltip("Played at the hit point, emitting along the surface normal. Optional")]
        [SerializeField] private VfxDefinition impactVfx;

        [Header("Audio")]
        [SerializeField] private AudioClip fireSound;
        [SerializeField, Range(0f, 1f)] private float fireVolume = 1f;

        [Header("Viewmodel")]
        [Tooltip("First-person model. Needs a child named 'Muzzle'. Must not contain colliders")]
        [SerializeField] private GameObject viewmodelPrefab;

        public float FireRate => fireRate;
        public bool Automatic => automatic;
        public float SecondsBetweenShots => 1f / fireRate;
        public int ProjectileCount => projectileCount;
        public float SpreadDegrees => spreadDegrees;
        public GameObject ProjectilePrefab => projectilePrefab;
        public float ProjectileSpeed => projectileSpeed;
        public float ProjectileRadius => projectileRadius;
        public float MaxRange => range;
        public float ProjectileLifetime => range / projectileSpeed;
        public LayerMask HitMask => hitMask;
        public float Damage => damage;
        public float HitForce => hitForce;
        public VfxDefinition ImpactVfx => impactVfx;
        public AudioClip FireSound => fireSound;
        public float FireVolume => fireVolume;
        public GameObject ViewmodelPrefab => viewmodelPrefab;
    }
}
