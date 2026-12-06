using System;
using System.Collections.Generic;
using Game.Core.Enemies;
using UnityEngine;

namespace Game.Core.Guns
{
    /// <summary>
    /// An upgrade that can appear in the enemy upgrade paths. Acquiring one adds its Modifier to
    /// GameState.EnemyModifiers. Which paths it belongs to comes from Cost: every color with a non-zero cost.
    /// One color = a single, two colors = a double (sits in both paths, costs both).
    /// </summary>
    public sealed class EnemyUpgradeDefinition
    {
        public readonly string Name;
        public readonly string Description;
        // Enemy tokens spent to acquire it
        public readonly TokenCounts Cost;
        private readonly Func<Modifier> _createModifier;

        public EnemyUpgradeDefinition(string name, string description, TokenCounts cost, Func<Modifier> createModifier)
        {
            Name = name;
            Description = description;
            Cost = cost;
            _createModifier = createModifier;
        }

        public Modifier CreateModifier() => _createModifier();

        public bool InPath(UpgradeColor color) => Cost.Get(color) > 0;

        // Number of paths this upgrade sits in. 1 = single, 2 = double
        public int PathCount => (Cost.Red > 0 ? 1 : 0) + (Cost.Green > 0 ? 1 : 0) + (Cost.Blue > 0 ? 1 : 0);
    }

    /// <summary>
    /// Upgrades that apply to every enemy. EnemyUpgradeSystem builds the enemy upgrade paths from All.
    /// Add new upgrades here and to All.
    /// (!) Placeholder upgrades: costs and effects are not tuned
    /// </summary>
    public static class EnemyUpgrades
    {
        public const int FrenzyMaxStacks = 4;
        // Seconds after the most recent hit before Frenzy wears off
        public const float FrenzyDuration = 5f;
        // +50% projectile speed per stack
        public const float FrenzySpeedPerStack = 0.5f;
        // +50% fire rate per stack
        public const float FrenzyFireRatePerStack = 0.5f;

        /// <summary>
        /// Every time an enemy hits the player, all enemies gain a Frenzy stack (up to FrenzyMaxStacks):
        /// faster projectiles and faster fire rate. Each hit restarts the timer; when it runs out, all stacks are lost.
        /// </summary>
        public static Modifier CreateFrenzy()
        {
            // Lives in this closure, so each Frenzy modifier tracks its own stacks
            int stacks = 0;
            float expiresAt = 0f;

            return new Modifier("Enemy-Frenzy")
                .Register<EnemyHitPlayerAction>((hit, state) =>
                {
                    if (Time.time >= expiresAt) stacks = 0; // previous frenzy ran out
                    stacks = Mathf.Min(stacks + 1, FrenzyMaxStacks);
                    expiresAt = Time.time + FrenzyDuration;
                })
                .Register<EnemyShootAction>((shot, state) =>
                {
                    if (Time.time >= expiresAt) return;
                    shot.Speed *= 1f + FrenzySpeedPerStack * stacks;
                    shot.FireRateMultiplier += FrenzyFireRatePerStack * stacks;
                });
        }

        // RED
        public static readonly EnemyUpgradeDefinition Frenzy = new(
            "Frenzy",
            "Hitting the player makes all enemies shoot faster for a while",
            new TokenCounts(2, 0, 0),
            CreateFrenzy);

        public static readonly EnemyUpgradeDefinition HotShots = new(
            "Hot Shots",
            "+25% shot damage",
            new TokenCounts(2, 0, 0),
            () => new Modifier("Enemy-HotShots")
                .Register<EnemyShootAction>((shot, state) => shot.Damage *= 1.25f));

        public static readonly EnemyUpgradeDefinition Reinforcements = new(
            "Reinforcements",
            "+20% enemies per wave",
            new TokenCounts(3, 0, 0),
            () => new Modifier("Enemy-Reinforcements")
                .Register<EnemyStatsAction>((stats, state) => stats.WaveSizeMultiplier += 0.2f));

        // GREEN
        public static readonly EnemyUpgradeDefinition HardenedPlating = new(
            "Hardened Plating",
            "-20% damage taken",
            new TokenCounts(0, 2, 0),
            () => new Modifier("Enemy-HardenedPlating")
                .Register<EnemyTakeDamageAction>((hit, state) => hit.Damage *= 0.8f));

        // Shield granted per Barrier, as a fraction of max health
        public const float BarrierShieldFraction = 0.25f;

        public static readonly EnemyUpgradeDefinition Barrier = new(
            "Barrier",
            "Enemies spawn with a shield worth 25% of their max health",
            new TokenCounts(0, 1, 0),
            () => new Modifier("Enemy-Barrier")
                .Register<EnemySpawnedAction>((spawn, state) =>
                {
                    var enemy = spawn.Enemy;
                    enemy.maxShield += BarrierShieldFraction * enemy.maxHealth;
                    enemy.shieldHealth = enemy.maxShield;
                }));

        public static readonly EnemyUpgradeDefinition Nanorepair = new(
            "Nanorepair",
            "Enemies regenerate 2% of max health per second",
            new TokenCounts(0, 2, 0),
            () => new Modifier("Enemy-Nanorepair")
                .Register<EnemyStatsAction>((stats, state) => stats.HealthRegenPerSecond += 0.02f));

        // Shield granted per Capacitor, as a fraction of max health
        public const float CapacitorShieldFraction = 0.15f;
        // Shield recharged per second, as a fraction of max health
        public const float CapacitorRechargePerSecond = 0.03f;

        public static readonly EnemyUpgradeDefinition Capacitor = new(
            "Capacitor",
            "Enemies spawn with a shield worth 15% of max health that recharges 3% of max health per second",
            new TokenCounts(0, 2, 0),
            () => new Modifier("Enemy-Capacitor")
                .Register<EnemySpawnedAction>((spawn, state) => GrantShield(spawn.Enemy, CapacitorShieldFraction))
                .Register<EnemyStatsAction>((stats, state) => stats.ShieldRegenPerSecond += CapacitorRechargePerSecond));

        // BLUE
        public static readonly EnemyUpgradeDefinition Thrusters = new(
            "Thrusters",
            "+20% movement speed",
            new TokenCounts(0, 0, 2),
            () => new Modifier("Enemy-Thrusters")
                .Register<EnemyStatsAction>((stats, state) => stats.MoveSpeedMultiplier += 0.2f));

        public static readonly EnemyUpgradeDefinition SwiftRounds = new(
            "Swift Rounds",
            "+30% projectile speed",
            new TokenCounts(0, 0, 2),
            () => new Modifier("Enemy-SwiftRounds")
                .Register<EnemyShootAction>((shot, state) => shot.Speed *= 1.3f));

        // DOUBLES
        public static readonly EnemyUpgradeDefinition Overcharge = new(
            "Overcharge",
            "+50% fire rate",
            new TokenCounts(2, 0, 2),
            () => new Modifier("Enemy-Overcharge")
                .Register<EnemyShootAction>((shot, state) => shot.FireRateMultiplier += 0.5f));

        public static readonly EnemyUpgradeDefinition Bulwark = new(
            "Bulwark",
            "-10% damage taken, +50% projectile size",
            new TokenCounts(0, 2, 2),
            () => new Modifier("Enemy-Bulwark")
                .Register<EnemyTakeDamageAction>((hit, state) => hit.Damage *= 0.9f)
                .Register<EnemyShootAction>((shot, state) => shot.Radius *= 1.5f));

        public const float ShrapnelRadius = 3f;
        public const float ShrapnelDamageFraction = 0.5f;

        /// <summary>
        /// Enemy shots that hit something other than the player within ShrapnelRadius of the player's body center
        /// still hit them for a fraction of the damage. Counts as a hit (EnemyHitPlayerAction), so on-hit upgrades trigger.
        /// </summary>
        public static readonly EnemyUpgradeDefinition Shrapnel = new(
            "Shrapnel",
            "Shots that land within 3m of the player deal 50% damage",
            new TokenCounts(2, 0, 2),
            () => new Modifier("Enemy-Shrapnel")
                .Register<ProjectileHitAction>((hit, state) =>
                {
                    if (state.playerTransform == null) return;
                    if (hit.Collider.transform.IsChildOf(state.playerTransform)) return; // direct hit already damages
                    Vector3 center = state.playerTransform.position + Vector3.up; // same body center the drones use
                    if (Vector3.Distance(hit.Point, center) <= ShrapnelRadius)
                        new EnemyHitPlayerAction(hit.Damage * ShrapnelDamageFraction, hit.Projectile.Owner).Trigger(state);
                }));

        // Health restored per Leech when the attacker hits the player, as a fraction of its max health
        public const float LeechHealFraction = 0.15f;

        public static readonly EnemyUpgradeDefinition Leech = new(
            "Leech",
            "Hitting the player heals the attacker 15% of its max health",
            new TokenCounts(2, 2, 0),
            () => new Modifier("Enemy-Leech")
                .Register<EnemyHitPlayerAction>((hit, state) =>
                {
                    var enemy = hit.Attacker;
                    if (enemy == null || state.DeadEnemies.Contains(enemy)) return; // Unity null also covers destroyed
                    enemy.currentHealth = Mathf.Min(enemy.maxHealth, enemy.currentHealth + LeechHealFraction * enemy.maxHealth);
                }));

        // Shield granted per Static Charge, as a fraction of max health
        public const float StaticChargeShieldFraction = 0.15f;
        // Shield refilled when the attacker hits the player, as a fraction of max health
        public const float StaticChargeRefillFraction = 0.1f;

        public static readonly EnemyUpgradeDefinition StaticCharge = new(
            "Static Charge",
            "Enemies spawn with a shield worth 15% of max health. Hitting the player refills 10%",
            new TokenCounts(0, 2, 2),
            () => new Modifier("Enemy-StaticCharge")
                .Register<EnemySpawnedAction>((spawn, state) => GrantShield(spawn.Enemy, StaticChargeShieldFraction))
                .Register<EnemyHitPlayerAction>((hit, state) =>
                {
                    var enemy = hit.Attacker;
                    if (enemy == null || state.DeadEnemies.Contains(enemy)) return; // Unity null also covers destroyed
                    enemy.shieldHealth = Mathf.Min(enemy.maxShield, enemy.shieldHealth + StaticChargeRefillFraction * enemy.maxHealth);
                }));

        /// <summary>
        /// Raises the enemy's shield cap by fraction * maxHealth and fills that much. Adds rather than sets,
        /// so it composes with Barrier in any order
        /// </summary>
        static void GrantShield(EnemyObject enemy, float fraction)
        {
            float shield = fraction * enemy.maxHealth;
            enemy.maxShield += shield;
            enemy.shieldHealth += shield;
        }

        public static readonly IReadOnlyList<EnemyUpgradeDefinition> All = new[]
        {
            Frenzy, HotShots, Reinforcements, HardenedPlating, Barrier, Nanorepair, Capacitor, SwiftRounds, Thrusters,
            Overcharge, Bulwark, Shrapnel, Leech, StaticCharge
        };
    }
}
