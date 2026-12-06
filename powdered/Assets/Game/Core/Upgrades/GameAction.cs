using System.Collections.Generic;
using Game.Core.Enemies;
using Game.Core.Projectiles;
using Game.Core.Systems;
using Game.Core.Vfx;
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

        protected static List<Modifier> ModifiersFor(Team team, GameState state) =>
            team == Team.Player ? state.PlayerModifiers : state.EnemyModifiers;
    }

    /// <summary>
    /// The player firing their gun. Upgrades can change any field before the projectiles spawn.
    /// Spawns ProjectileCount projectiles, each through its own ProjectileSpawnAction.
    /// </summary>
    public class ShootGameAction : GameAction
    {
        public readonly GunDefinition Gun;
        public Vector3 Direction;
        public Vector3 Origin;
        public float BonusDamage;
        // 1 = normal fire rate. 1.25 = 25% faster. Applied to the cooldown after the shot
        public float FireRateMultiplier;
        public int ProjectileCount;
        public float SpreadDegrees;
        // Fired after the ProjectileCount main projectiles, with the wider of SpreadDegrees and ExtraSpreadDegrees
        public int ExtraProjectiles;
        public float ExtraSpreadDegrees;

        public ShootGameAction(GunDefinition gun, Vector3 origin, Vector3 direction)
        {
            Gun = gun;
            Direction = direction;
            Origin = origin;
            BonusDamage = 0f;
            FireRateMultiplier = 1f;
            ProjectileCount = gun.ProjectileCount;
            SpreadDegrees = gun.SpreadDegrees;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state)
        {
            float extraSpread = Mathf.Max(SpreadDegrees, ExtraSpreadDegrees);
            for (int i = 0; i < ProjectileCount + ExtraProjectiles; i++)
            {
                new ProjectileSpawnAction(new ProjectileSpawnRequest
                {
                    Team = Team.Player,
                    Prefab = Gun.ProjectilePrefab,
                    Origin = Origin,
                    Direction = ApplySpread(Direction, i < ProjectileCount ? SpreadDegrees : extraSpread),
                    Speed = Gun.ProjectileSpeed,
                    Damage = Gun.Damage + BonusDamage,
                    Radius = Gun.ProjectileRadius,
                    HitForce = Gun.HitForce,
                    Lifetime = Gun.ProjectileLifetime,
                    HitMask = Gun.HitMask,
                    ImpactVfx = Gun.ImpactVfx,
                }).Trigger(state);
            }
        }

        static Vector3 ApplySpread(Vector3 direction, float spreadDegrees)
        {
            if (spreadDegrees <= 0f)
                return direction;

            Vector3 offset = Random.insideUnitSphere * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            return (direction + offset).normalized;
        }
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
        public LayerMask HitMask;
        public GameObject ProjectilePrefab;
        // Optional. Follows the projectile's visual (needs ProjectilePrefab)
        public VfxDefinition TrailVfx;
        // Optional. Played on hit
        public VfxDefinition ImpactVfx;
        // 1 = normal fire rate. 1.25 = 25% faster. Applied to the shooter's cooldown after the shot
        public float FireRateMultiplier = 1f;

        public EnemyShootAction(EnemyObject shooter, Vector3 origin, Vector3 direction, GameObject projectilePrefab,
            float damage, float speed, float radius, float lifetime, LayerMask hitMask)
        {
            Shooter = shooter;
            Origin = origin;
            Direction = direction;
            ProjectilePrefab = projectilePrefab;
            Damage = damage;
            Speed = speed;
            Radius = radius;
            Lifetime = lifetime;
            HitMask = hitMask;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state)
        {
            new ProjectileSpawnAction(new ProjectileSpawnRequest
            {
                Team = Team.Enemy,
                Prefab = ProjectilePrefab,
                Origin = Origin,
                Direction = Direction,
                Speed = Speed,
                Damage = Damage,
                Radius = Radius,
                HitForce = 0f,
                Lifetime = Lifetime,
                HitMask = HitMask,
                ImpactVfx = ImpactVfx,
                TrailVfx = TrailVfx,
                Owner = Shooter,
            }).Trigger(state);
        }
    }

    /// <summary>
    /// One projectile about to spawn, from either team. Upgrades can change any field of Request
    /// (e.g. spawn.Request.Speed *= 2). Queues the request for ProjectileSystem.
    /// </summary>
    public class ProjectileSpawnAction : GameAction
    {
        public ProjectileSpawnRequest Request;

        public ProjectileSpawnAction(ProjectileSpawnRequest request) => Request = request;

        protected override List<Modifier> GetModifiers(GameState state) => ModifiersFor(Request.Team, state);

        protected override void Apply(GameState state) => state.ProjectileSpawnRequests.Add(Request);
    }

    /// <summary>
    /// A projectile hitting something. Triggered by ProjectileSystem.
    /// Upgrades can change the damage, force, effect, or keep the projectile alive (Destroy = false).
    /// </summary>
    public class ProjectileHitAction : GameAction
    {
        public readonly Projectile Projectile;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly Collider Collider;
        // Null when the hit thing can't take damage (walls, floor, the player)
        public readonly IDamageable Damageable;
        public float Damage;
        public float HitForce;
        public VfxDefinition ImpactVfx;
        // False lets the projectile keep flying. Defaults to false only for a damageable hit with Pierce left
        public bool Destroy;

        public ProjectileHitAction(Projectile projectile, RaycastHit hit)
        {
            Projectile = projectile;
            Point = hit.point;
            Normal = hit.normal;
            Collider = hit.collider;
            Damageable = hit.collider.GetComponentInParent<IDamageable>();
            Damage = projectile.Damage;
            HitForce = projectile.HitForce;
            ImpactVfx = projectile.ImpactVfx;
            Destroy = Damageable == null || projectile.Pierce <= 0;
        }

        protected override List<Modifier> GetModifiers(GameState state) => ModifiersFor(Projectile.Team, state);

        protected override void Apply(GameState state)
        {
            if (!Destroy && Damageable != null)
                Projectile.Pierce--;

            if (ImpactVfx != null)
                state.VfxRequests.Add(new VfxRequest(ImpactVfx, Point, Quaternion.LookRotation(Normal)));

            Rigidbody body = Collider.attachedRigidbody;
            if (body != null && HitForce > 0f)
                body.AddForceAtPosition(Projectile.Direction * HitForce, Point, ForceMode.Impulse);

            switch (Projectile.Team)
            {
                case Team.Player:
                    if (Damageable != null)
                        new EnemyDamagedAction(Damageable, Damage, Point, Projectile).Trigger(state);
                    break;

                case Team.Enemy:
                    if (state.playerTransform != null && Collider.transform.IsChildOf(state.playerTransform))
                        new EnemyHitPlayerAction(Damage, Projectile.Owner).Trigger(state);
                    break;
            }
        }
    }

    /// <summary>
    /// The player damaging something. Upgrades can change the damage (crits, multipliers) or react to it.
    /// </summary>
    public class EnemyDamagedAction : GameAction
    {
        public readonly IDamageable Target;
        public readonly Vector3 Point;
        // The projectile that caused this. Null if the damage came from something else
        public readonly Projectile Source;
        public float Damage;
        // Flat damage added before DamageMultiplier
        public float BonusDamage;
        // Proc damage (ricochet, auto-attack, thorns) counts as on-hit but never triggers ricochet
        public bool IsProc;
        // Additive pool: 1 = normal, +0.2 per "+20% damage". Final damage = (Damage + BonusDamage) * DamageMultiplier
        public float DamageMultiplier = 1f;

        public EnemyDamagedAction(IDamageable target, float damage, Vector3 point, Projectile source)
        {
            Target = target;
            Damage = damage;
            Point = point;
            Source = source;
            IsProc = source != null && source.IsProc;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state)
        {
            // Counted after modifiers ran, so they see the hits before this one
            if (Target is EnemyObject enemy)
                enemy.PlayerHitCount++;

            new EnemyTakeDamageAction(Target, (Damage + BonusDamage) * DamageMultiplier, Point, Source).Trigger(state);
        }
    }

    /// <summary>
    /// Something taking damage from the player, after player upgrades ran (EnemyDamagedAction).
    /// Enemy upgrades can change the damage (armor, resistances) or react to it.
    /// </summary>
    public class EnemyTakeDamageAction : GameAction
    {
        public readonly IDamageable Target;
        public readonly Vector3 Point;
        // The projectile that caused this. Null if the damage came from something else
        public readonly Projectile Source;
        public float Damage;

        public EnemyTakeDamageAction(IDamageable target, float damage, Vector3 point, Projectile source)
        {
            Target = target;
            Damage = damage;
            Point = point;
            Source = source;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state) => Target.TakeDamage(Damage);
    }

    /// <summary>
    /// An enemy dying. Triggered by EnemyReapSystem just before the enemy is destroyed, once per team. Hook only, no effect.
    /// </summary>
    public class EnemyKilledAction : GameAction
    {
        public readonly EnemyObject Enemy;
        public readonly Vector3 Position;
        // Which modifier list this instance runs
        public readonly Team Team;

        public EnemyKilledAction(EnemyObject enemy, Team team)
        {
            Enemy = enemy;
            Position = enemy.transform.position;
            Team = team;
        }

        protected override List<Modifier> GetModifiers(GameState state) => ModifiersFor(Team, state);
    }

    /// <summary>
    /// An enemy spawning, before it is placed. Triggered by EnemySpawnSystem once per team (player, then enemy).
    /// Upgrades can change Position; the enemy-team instance's Position is the one used.
    /// </summary>
    public class EnemySpawnedAction : GameAction
    {
        public readonly EnemyObject Enemy;
        public Vector3 Position;
        // Which modifier list this instance runs
        public readonly Team Team;

        public EnemySpawnedAction(EnemyObject enemy, Vector3 position, Team team)
        {
            Enemy = enemy;
            Position = position;
            Team = team;
        }

        protected override List<Modifier> GetModifiers(GameState state) => ModifiersFor(Team, state);
    }

    /// <summary>
    /// An impulse on the player (recoil, explosions, etc). Upgrades can scale or redirect it.
    /// Queued for PlayerSystem, which applies it on its next tick.
    /// </summary>
    public class PlayerKnockbackAction : GameAction
    {
        public Vector3 Impulse;

        public PlayerKnockbackAction(Vector3 impulse) => Impulse = impulse;

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state) => state.PendingKnockback += Impulse;
    }

    /// <summary>
    /// An enemy attack landing on the player. Enemy upgrades can change the damage or react to the hit.
    /// </summary>
    public class EnemyHitPlayerAction : GameAction
    {
        public float Damage;
        // The enemy that landed the hit. Null if unknown
        public readonly EnemyObject Attacker;

        public EnemyHitPlayerAction(float damage, EnemyObject attacker)
        {
            Damage = damage;
            Attacker = attacker;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state)
        {
            float before = state.PlayerHealth.Value;
            float after = Mathf.Max(0f, before - Damage);
            state.PlayerHealth.Value = after;

            Debug.Log($"Player hit for {Damage}, health: {after}");
            if (before > 0f && after <= 0f)
            {
                Debug.Log("Player died");
                state.PlayerDead = true;    // PlayerResetSystem resets the run next tick
            }

            new PlayerDamagedAction(Attacker, Damage).Trigger(state);
        }
    }

    /// <summary>
    /// The player took damage, after enemy upgrades ran (EnemyHitPlayerAction). Hook only, for player upgrades
    /// that react to being hit.
    /// </summary>
    public class PlayerDamagedAction : GameAction
    {
        // The enemy that landed the hit. Null if unknown
        public readonly EnemyObject Attacker;
        public readonly float Damage;

        public PlayerDamagedAction(EnemyObject attacker, float damage)
        {
            Attacker = attacker;
            Damage = damage;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;
    }

    /// <summary>
    /// The player regaining health. Upgrades can change the amount. Clamped to max health.
    /// </summary>
    public class PlayerHealAction : GameAction
    {
        public float Amount;

        public PlayerHealAction(float amount) => Amount = amount;

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state) =>
            state.PlayerHealth.Value = Mathf.Min(state.Stats.MaxHealth.Value, state.PlayerHealth.Value + Mathf.Max(0f, Amount));
    }

    /// <summary>
    /// Recomputes GameState.Stats from base values. Upgrades add to the fields (usually scaled by stacks).
    /// Triggered by UpgradeSystem after a purchase, by PlayerResetSystem on run reset, and by anything that
    /// changes a base value (e.g. GameState.PermanentMaxHealthBonus).
    /// Raising max health heals by the same amount; lowering it clamps health.
    /// </summary>
    public class PlayerStatsAction : GameAction
    {
        public float MaxHealth;
        public int AirJumps;
        public float AirAccelerationMultiplier = 1f;
        public int EnemyLookaheadBonus;
        public int EnemyCostSurcharge;

        public PlayerStatsAction(GameState state) =>
            MaxHealth = GameState.BasePlayerMaxHealth + state.PermanentMaxHealthBonus;

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state)
        {
            var stats = state.Stats;
            float maxBefore = stats.MaxHealth.Value;
            float maxAfter = Mathf.Max(1f, MaxHealth);
            stats.AirJumps = Mathf.Max(0, AirJumps);
            stats.AirAccelerationMultiplier = Mathf.Max(0f, AirAccelerationMultiplier);
            stats.EnemyLookaheadBonus = Mathf.Max(0, EnemyLookaheadBonus);
            stats.EnemyCostSurcharge = Mathf.Max(0, EnemyCostSurcharge);
            stats.MaxHealth.Value = maxAfter;

            float health = state.PlayerHealth.Value + Mathf.Max(0f, maxAfter - maxBefore);
            state.PlayerHealth.Value = Mathf.Min(health, maxAfter);
        }
    }

    /// <summary>
    /// The player buying an upgrade. Triggered by UpgradeSystem after souls are spent.
    /// Upgrades can change how many tokens the enemies get.
    /// </summary>
    public class UpgradePurchasedAction : GameAction
    {
        public readonly UpgradeDefinition Upgrade;
        public TokenCounts Tokens;

        // tokens: the bought node's scaled grant (UpgradeSystem.NodeTokens), not the upgrade's base Tokens
        public UpgradePurchasedAction(UpgradeDefinition upgrade, TokenCounts tokens)
        {
            Upgrade = upgrade;
            Tokens = tokens;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state)
        {
            Modifier created = Upgrade.CreateModifier();
            Modifier existing = state.PlayerModifiers.Find(m => Equals(m.Key, created.Key));
            if (existing != null)
                existing.Stacks++;
            else
                state.PlayerModifiers.Add(created);

            state.EnemyTokens.Value += Tokens;
        }
    }

    /// <summary>
    /// The enemies acquiring the step at StepIndex in GameState.EnemyUpgradeSteps. Triggered by EnemyUpgradeSystem
    /// once the cost is known to be covered. Hook only for enemy upgrades; spends the tokens and adds the modifier.
    /// </summary>
    public class EnemyUpgradeAcquiredAction : GameAction
    {
        public readonly int StepIndex;
        public readonly EnemyUpgradeDefinition Upgrade;

        public EnemyUpgradeAcquiredAction(int stepIndex, EnemyUpgradeDefinition upgrade)
        {
            StepIndex = stepIndex;
            Upgrade = upgrade;
        }

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state)
        {
            state.EnemyTokens.Value -= EnemyUpgradeSystem.EffectiveCost(Upgrade, state);
            state.EnemyUpgradeSteps[StepIndex].Acquired = true;
            state.EnemyModifiers.Add(Upgrade.CreateModifier());
            new EnemyStatsAction().Trigger(state);
        }
    }

    /// <summary>
    /// Recomputes GameState.EnemyStats from base values. Enemy upgrades add to the fields.
    /// Triggered by EnemyUpgradeAcquiredAction and by PlayerResetSystem on run reset.
    /// </summary>
    public class EnemyStatsAction : GameAction
    {
        public float MoveSpeedMultiplier = 1f;
        public float WaveSizeMultiplier = 1f;
        public float HealthRegenPerSecond;
        public float ShieldRegenPerSecond;

        protected override List<Modifier> GetModifiers(GameState state) => state.EnemyModifiers;

        protected override void Apply(GameState state)
        {
            var stats = state.EnemyStats;
            stats.MoveSpeedMultiplier = Mathf.Max(0f, MoveSpeedMultiplier);
            stats.WaveSizeMultiplier = Mathf.Max(0f, WaveSizeMultiplier);
            stats.HealthRegenPerSecond = Mathf.Max(0f, HealthRegenPerSecond);
            stats.ShieldRegenPerSecond = Mathf.Max(0f, ShieldRegenPerSecond);
        }
    }

    /// <summary>
    /// The player gaining souls (e.g. from a kill). Upgrades can change the amount.
    /// </summary>
    public class SoulsGainedAction : GameAction
    {
        public int Amount;

        public SoulsGainedAction(int amount) => Amount = amount;

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state) => state.Souls.Value += Amount;
    }

    /// <summary>
    /// A wave's enemies have spawned. Triggered by EnemySpawnSystem once per team. Hook only, no effect.
    /// </summary>
    public class WaveStartedAction : GameAction
    {
        // 1-based
        public readonly int WaveNumber;
        // Which modifier list this instance runs
        public readonly Team Team;

        public WaveStartedAction(int waveNumber, Team team)
        {
            WaveNumber = waveNumber;
            Team = team;
        }

        protected override List<Modifier> GetModifiers(GameState state) => ModifiersFor(Team, state);
    }

    /// <summary>
    /// A wave was cleared; the intermission begins. Triggered by EnemySpawnSystem once per team. Hook only, no effect.
    /// </summary>
    public class WaveEndedAction : GameAction
    {
        // 1-based
        public readonly int WaveNumber;
        // Which modifier list this instance runs
        public readonly Team Team;

        public WaveEndedAction(int waveNumber, Team team)
        {
            WaveNumber = waveNumber;
            Team = team;
        }

        protected override List<Modifier> GetModifiers(GameState state) => ModifiersFor(Team, state);
    }

    /// <summary>
    /// The player jumping off the ground. Triggered by PlayerSystem. Upgrades can change the force.
    /// </summary>
    public class PlayerJumpAction : GameAction
    {
        public float Force;

        public PlayerJumpAction(float force) => Force = force;

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;

        protected override void Apply(GameState state) => state.moveDirection.y = Force;
    }

    /// <summary>
    /// The player pressing dash. Triggered by PlayerSystem. Hook only, no effect: upgrades give it meaning.
    /// </summary>
    public class PlayerDashAction : GameAction
    {
        // Normalized, horizontal. Move-input direction, or the player's forward if there is no input
        public Vector3 Direction;

        public PlayerDashAction(Vector3 direction) => Direction = direction;

        protected override List<Modifier> GetModifiers(GameState state) => state.PlayerModifiers;
    }
}
