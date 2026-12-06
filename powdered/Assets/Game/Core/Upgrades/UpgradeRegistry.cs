using System;
using System.Collections.Generic;
using Game.Core.Enemies;
using Game.Core.Projectiles;
using Game.Core.Systems;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Core.Guns
{
    public enum UpgradeColor { Red, Green, Blue }

    /// <summary>
    /// A count of enemy tokens per color. Used both for what an upgrade grants and for the enemies' running total.
    /// </summary>
    public struct TokenCounts : IEquatable<TokenCounts>
    {
        public int Red;
        public int Green;
        public int Blue;

        public TokenCounts(int red, int green, int blue)
        {
            Red = red;
            Green = green;
            Blue = blue;
        }

        public static TokenCounts operator +(TokenCounts a, TokenCounts b) =>
            new(a.Red + b.Red, a.Green + b.Green, a.Blue + b.Blue);

        public static TokenCounts operator -(TokenCounts a, TokenCounts b) =>
            new(a.Red - b.Red, a.Green - b.Green, a.Blue - b.Blue);

        public static TokenCounts operator *(TokenCounts a, int k) =>
            new(a.Red * k, a.Green * k, a.Blue * k);

        /// <summary>
        /// True if there are at least as many tokens of every color as cost asks for
        /// </summary>
        public bool Covers(TokenCounts cost) => Red >= cost.Red && Green >= cost.Green && Blue >= cost.Blue;

        public int Get(UpgradeColor color) => color switch
        {
            UpgradeColor.Red => Red,
            UpgradeColor.Green => Green,
            _ => Blue,
        };

        public bool Equals(TokenCounts other) => Red == other.Red && Green == other.Green && Blue == other.Blue;
        public override bool Equals(object obj) => obj is TokenCounts other && Equals(other);
        public override int GetHashCode() => (Red * 397 ^ Green) * 397 ^ Blue;
        public override string ToString() => $"R{Red} G{Green} B{Blue}";
    }

    /// <summary>
    /// A player upgrade that can appear in the upgrade tree. Buying one adds its Modifier to
    /// GameState.PlayerModifiers and gives the enemies its Tokens. Buying the same upgrade twice stacks it.
    /// </summary>
    public sealed class UpgradeDefinition
    {
        public readonly string Name;
        public readonly string Description;
        public readonly UpgradeColor Color;
        // Base souls needed to buy it. Scaled by the node's stratum: see UpgradeSystem.NodeCost
        public readonly int Cost;
        // Base tokens the enemies get when the player buys it. Scaled by the node's stratum: see UpgradeSystem.NodeTokens
        public readonly TokenCounts Tokens;
        private readonly Func<Modifier> _createModifier;

        public UpgradeDefinition(string name, string description, UpgradeColor color, int cost, TokenCounts tokens,
            Func<Modifier> createModifier)
        {
            Name = name;
            Description = description;
            Color = color;
            Cost = cost;
            Tokens = tokens;
            _createModifier = createModifier;
        }

        public Modifier CreateModifier() => _createModifier();
    }

    /// <summary>
    /// Every player upgrade in the game. UpgradeSystem builds the upgrade tree from All.
    /// Add new upgrades here and to All.
    /// (!) Placeholder upgrades: costs and token grants are not tuned
    /// </summary>
    public static class UpgradeRegistry
    {
        // RED
        public static readonly UpgradeDefinition HeavyRounds = new(
            "Heavy Rounds",
            "+5 damage",
            UpgradeColor.Red, 4, new TokenCounts(0, 0, 0),
            () => new Modifier("Upgrade-HeavyRounds")
                .Register<ShootGameAction>((shot, state, stacks) => shot.BonusDamage += 5f * stacks));

        // BLUE
        public static readonly UpgradeDefinition RapidFire = new(
            "Rapid Fire",
            "Shoot 25% faster",
            UpgradeColor.Blue, 3, new TokenCounts(1, 0, 0),
            () => new Modifier("Upgrade-RapidFire")
                .Register<ShootGameAction>((shot, state, stacks) => shot.FireRateMultiplier += 0.25f * stacks));

        public static readonly UpgradeDefinition Executioner = new(
            "Executioner",
            "+1 soul per kill",
            UpgradeColor.Blue, 8, new TokenCounts(2, 2, 2),
            () => new Modifier("Upgrade-Executioner")
                .Register<EnemyKilledAction>((kill, state, stacks) => new SoulsGainedAction(stacks).Trigger(state)));

        public const float SpringLegsMultiplier = 1.25f;

        public static readonly UpgradeDefinition SpringLegs = new(
            "Spring Legs",
            "Jump 25% higher",
            UpgradeColor.Blue, 2, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-SpringLegs")
                .Register<PlayerJumpAction>((jump, state, stacks) => jump.Force *= Mathf.Pow(SpringLegsMultiplier, stacks)));

        public const float DashBurstForce = 15f;

        public static readonly UpgradeDefinition DashBurst = new(
            "Dash Burst",
            "Dashing launches you in the direction you're moving",
            UpgradeColor.Blue, 3, new TokenCounts(2, 0, 0),
            () => new Modifier("Upgrade-DashBurst")
                .Register<PlayerDashAction>((dash, state, stacks) =>
                    new PlayerKnockbackAction(dash.Direction * (DashBurstForce * stacks)).Trigger(state)));

        // ---------------------------------------------------------------------------------------------------------
        // Augments. (!) Costs and token grants are placeholders, like the ones above

        // RED
        public const float GiantSlayerMaxHealthFraction = 0.05f;

        public static readonly UpgradeDefinition GiantSlayer = new(
            "Giant Slayer",
            "Hits deal +5% of the enemy's max health as bonus damage",
            UpgradeColor.Red, 4, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-GiantSlayer")
                .Register<EnemyDamagedAction>((hit, state, stacks) =>
                {
                    if (hit.Target is EnemyObject enemy)
                        hit.BonusDamage += GiantSlayerMaxHealthFraction * stacks * enemy.maxHealth;
                }));

        public const float SplinterSpreadDegrees = 6f;

        public static readonly UpgradeDefinition Splinter = new(
            "Splinter",
            "Throw an extra, less accurate shard with every shot",
            UpgradeColor.Red, 4, new TokenCounts(0, 0, 1),
            () => new Modifier("Upgrade-Splinter")
                .Register<ShootGameAction>((shot, state, stacks) =>
                {
                    shot.ExtraProjectiles += stacks;
                    shot.ExtraSpreadDegrees = Mathf.Max(shot.ExtraSpreadDegrees, SplinterSpreadDegrees);
                }));

        public const float RicochetRange = 5f;
        public const float RicochetRangePerExtraStack = 2f;

        public static readonly UpgradeDefinition Ricochet = new(
            "Ricochet",
            "Hitting an enemy fires shards at enemies within 5m (+2m per extra stack). They count as hits",
            UpgradeColor.Red, 5, new TokenCounts(0, 2, 2),
            () =>
            {
                var nearby = new List<EnemyObject>(); // scratch buffer, not state
                return new Modifier("Upgrade-Ricochet")
                    .Register<EnemyDamagedAction>((hit, state, stacks) =>
                    {
                        if (hit.IsProc || hit.Target is not EnemyObject struck) return;
                        float range = RicochetRange + RicochetRangePerExtraStack * (stacks - 1);
                        EnemyQuery.InRadius(state, hit.Point, range, struck, nearby);
                        foreach (var enemy in nearby)
                            state.ProcShotRequests.Add(new ProcShotRequest
                            {
                                Origin = hit.Point, Target = enemy, Damage = hit.Damage, Ignore = struck,
                            });
                    });
            });

        public const float BloodrushFireRatePerStack = 0.15f;
        public const float BloodrushDuration = 3f;

        public static readonly UpgradeDefinition Bloodrush = new(
            "Bloodrush",
            "Killing an enemy makes you shoot 15% faster for 3s",
            UpgradeColor.Red, 2, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-Bloodrush")
                .Register<EnemyKilledAction>((kill, state, stacks) => state.KillHasteUntil = Time.time + BloodrushDuration)
                .Register<ShootGameAction>((shot, state, stacks) =>
                {
                    if (Time.time < state.KillHasteUntil)
                        shot.FireRateMultiplier += BloodrushFireRatePerStack * stacks;
                }));

        public const float SkyfallDamagePerStack = 0.2f;

        public static readonly UpgradeDefinition Skyfall = new(
            "Skyfall",
            "+20% damage while airborne",
            UpgradeColor.Red, 2, new TokenCounts(0, 1, 1),
            () => new Modifier("Upgrade-Skyfall")
                .Register<EnemyDamagedAction>((hit, state, stacks) =>
                {
                    if (!state.isGrounded)
                        hit.DamageMultiplier += SkyfallDamagePerStack * stacks;
                }));

        public static readonly UpgradeDefinition PiercingShards = new(
            "Piercing Shards",
            "Shards pierce 1 more enemy",
            UpgradeColor.Red, 4, new TokenCounts(0, 0, 1),
            () => new Modifier("Upgrade-PiercingShards")
                .Register<ProjectileSpawnAction>((spawn, state, stacks) =>
                {
                    if (spawn.Request.Team == Team.Player)
                        spawn.Request.Pierce += stacks;
                }));

        public const float ShieldbreakerDamagePerStack = 0.5f;

        public static readonly UpgradeDefinition Shieldbreaker = new(
            "Shieldbreaker",
            "+50% damage to shielded enemies",
            UpgradeColor.Red, 4, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-Shieldbreaker")
                .Register<EnemyDamagedAction>((hit, state, stacks) =>
                {
                    if (hit.Target is EnemyObject { shieldHealth: > 0f })
                        hit.DamageMultiplier += ShieldbreakerDamagePerStack * stacks;
                }));

        public const float RelentlessDamagePerHit = 0.1f;

        public static readonly UpgradeDefinition Relentless = new(
            "Relentless",
            "+10% damage for each earlier hit on the same enemy",
            UpgradeColor.Red, 5, new TokenCounts(0, 2, 0),
            () => new Modifier("Upgrade-Relentless")
                .Register<EnemyDamagedAction>((hit, state, stacks) =>
                {
                    if (hit.Target is EnemyObject enemy)
                        hit.DamageMultiplier += RelentlessDamagePerHit * stacks * enemy.PlayerHitCount;
                }));

        // GREEN
        public const float LeechHealPerStack = 3f;

        public static readonly UpgradeDefinition Leech = new(
            "Leech",
            "Hitting an enemy heals 3 health",
            UpgradeColor.Green, 5, new TokenCounts(2, 0, 1),
            () => new Modifier("Upgrade-Leech")
                .Register<EnemyDamagedAction>((hit, state, stacks) =>
                    new PlayerHealAction(LeechHealPerStack * stacks).Trigger(state)));

        public const float VitalityMaxHealthPerStack = 50f;

        public static readonly UpgradeDefinition Vitality = new(
            "Vitality",
            "+50 max health",
            UpgradeColor.Green, 3, new TokenCounts(0, 0, 1),
            () => new Modifier("Upgrade-Vitality")
                .Register<PlayerStatsAction>((stats, state, stacks) => stats.MaxHealth += VitalityMaxHealthPerStack * stacks));

        public const float SecondWindHealPerStack = 20f;

        public static readonly UpgradeDefinition SecondWind = new(
            "Second Wind",
            "Heal 20 health when a wave starts",
            UpgradeColor.Green, 3, new TokenCounts(0, 0, 1),
            () => new Modifier("Upgrade-SecondWind")
                .Register<WaveStartedAction>((wave, state, stacks) =>
                    new PlayerHealAction(SecondWindHealPerStack * stacks).Trigger(state)));

        public const float DevourMaxHealthPerKill = 2f;

        public static readonly UpgradeDefinition Devour = new(
            "Devour",
            "Killing an enemy permanently grants 2 max health",
            UpgradeColor.Green, 5, new TokenCounts(2, 0, 0),
            () => new Modifier("Upgrade-Devour")
                .Register<EnemyKilledAction>((kill, state, stacks) =>
                {
                    state.PermanentMaxHealthBonus += DevourMaxHealthPerKill * stacks;
                    new PlayerStatsAction(state).Trigger(state);
                }));

        public const float ThornsDamagePerStack = 2f;

        public static readonly UpgradeDefinition Thorns = new(
            "Thorns",
            "When an enemy hits you, deal 2 damage back to it. Counts as a hit",
            UpgradeColor.Green, 2, new TokenCounts(2, 0, 0),
            () => new Modifier("Upgrade-Thorns")
                .Register<PlayerDamagedAction>((damaged, state, stacks) =>
                {
                    var attacker = damaged.Attacker;
                    if (attacker == null || state.DeadEnemies.Contains(attacker)) return;
                    new EnemyDamagedAction(attacker, ThornsDamagePerStack * stacks, attacker.transform.position, null)
                        { IsProc = true }.Trigger(state);
                }));

        // BLUE
        public static readonly UpgradeDefinition Updraft = new(
            "Updraft",
            "Jump one more time in mid-air",
            UpgradeColor.Blue, 4, new TokenCounts(1, 0, 0),
            () => new Modifier("Upgrade-Updraft")
                .Register<PlayerStatsAction>((stats, state, stacks) => stats.AirJumps += stacks));

        public const float FeatherweightAirControlPerStack = 0.15f;

        public static readonly UpgradeDefinition Featherweight = new(
            "Featherweight",
            "+15% air control",
            UpgradeColor.Blue, 2, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-Featherweight")
                .Register<PlayerStatsAction>((stats, state, stacks) =>
                    stats.AirAccelerationMultiplier += FeatherweightAirControlPerStack * stacks));

        public const float SoulHarvestChance = 0.3f;

        public static readonly UpgradeDefinition SoulHarvest = new(
            "Soul Harvest",
            "30% chance for an extra soul per kill",
            UpgradeColor.Blue, 0, new TokenCounts(3, 3, 3),
            () => new Modifier("Upgrade-SoulHarvest")
                .Register<EnemyKilledAction>((kill, state, stacks) =>
                {
                    int souls = 0;
                    for (int i = 0; i < stacks; i++)
                        if (Random.value < SoulHarvestChance) souls++;
                    if (souls > 0) new SoulsGainedAction(souls).Trigger(state);
                }));

        public const float AmbushChancePerStack = 0.1f;

        public static readonly UpgradeDefinition Ambush = new(
            "Ambush",
            "10% chance to fire a shard at each enemy as it spawns. Counts as a hit",
            UpgradeColor.Blue, 8, new TokenCounts(0, 2, 0),
            () => new Modifier("Upgrade-Ambush")
                .Register<EnemySpawnedAction>((spawn, state, stacks) =>
                {
                    if (state.CurrentGun == null || state.playerTransform == null) return;
                    // Each stack is its own roll; one shard at most
                    if (Random.value >= 1f - Mathf.Pow(1f - AmbushChancePerStack, stacks)) return;
                    Vector3 origin = state.ViewmodelMuzzle != null
                        ? state.ViewmodelMuzzle.position
                        : state.playerTransform.position + Vector3.up;
                    // Resolved next tick by ProcShotSystem, after the enemy has been placed
                    state.ProcShotRequests.Add(new ProcShotRequest
                    {
                        Origin = origin, Target = spawn.Enemy, Damage = state.CurrentGun.Damage,
                    });
                }));

        public static readonly UpgradeDefinition Foresight = new(
            "Foresight",
            "See one more enemy upgrade ahead in each path",
            UpgradeColor.Blue, 2, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-Foresight")
                .Register<PlayerStatsAction>((stats, state, stacks) => stats.EnemyLookaheadBonus += stacks));

        public static readonly UpgradeDefinition Taxation = new(
            "Taxation",
            "Enemy upgrades cost 1 more of each color they cost",
            UpgradeColor.Blue, 5, new TokenCounts(2, 0, 0),
            () => new Modifier("Upgrade-Taxation")
                .Register<PlayerStatsAction>((stats, state, stacks) => stats.EnemyCostSurcharge += stacks));

        public static readonly IReadOnlyList<UpgradeDefinition> All = new[]
        {
            HeavyRounds, Executioner, RapidFire, SpringLegs, DashBurst,
            GiantSlayer, Splinter, Ricochet, Bloodrush, Skyfall, PiercingShards, Shieldbreaker, Relentless,
            Leech, Vitality, SecondWind, Devour, Thorns,
            Updraft, Featherweight, SoulHarvest, Ambush, Foresight, Taxation,
        };
    }
}
