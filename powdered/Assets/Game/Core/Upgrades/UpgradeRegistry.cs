using System;
using System.Collections.Generic;
using UnityEngine;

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
        // Souls needed to buy it
        public readonly int Cost;
        // Tokens the enemies get when the player buys it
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
            UpgradeColor.Red, 4, new TokenCounts(1, 0, 0),
            () => new Modifier("Upgrade-HeavyRounds")
                .Register<ShootGameAction>((shot, state, stacks) => shot.BonusDamage += 5f * stacks));

        public static readonly UpgradeDefinition Executioner = new(
            "Executioner",
            "+1 soul per kill",
            UpgradeColor.Red, 5, new TokenCounts(2, 0, 0),
            () => new Modifier("Upgrade-Executioner")
                .Register<EnemyKilledAction>((kill, state, stacks) => new SoulsGainedAction(stacks).Trigger(state)));

        // BLUE
        public static readonly UpgradeDefinition RapidFire = new(
            "Rapid Fire",
            "Shoot 25% faster",
            UpgradeColor.Blue, 3, new TokenCounts(0, 0, 1),
            () => new Modifier("Upgrade-RapidFire")
                .Register<ShootGameAction>((shot, state, stacks) => shot.FireRateMultiplier += 0.25f * stacks));

        public static readonly UpgradeDefinition SecondWind = new(
            "Second Wind",
            "Heal to full when a wave starts",
            UpgradeColor.Blue, 4, new TokenCounts(0, 1, 1),
            () => new Modifier("Upgrade-SecondWind")
                .Register<WaveStartedAction>((wave, state) => state.PlayerHealth.Value = state.Stats.MaxHealth.Value));

        // GREEN
        public const float SpringLegsMultiplier = 1.25f;

        public static readonly UpgradeDefinition SpringLegs = new(
            "Spring Legs",
            "Jump 25% higher",
            UpgradeColor.Green, 2, new TokenCounts(0, 1, 0),
            () => new Modifier("Upgrade-SpringLegs")
                .Register<PlayerJumpAction>((jump, state, stacks) => jump.Force *= Mathf.Pow(SpringLegsMultiplier, stacks)));

        public const float DashBurstForce = 15f;

        public static readonly UpgradeDefinition DashBurst = new(
            "Dash Burst",
            "Dashing launches you in the direction you're moving",
            UpgradeColor.Green, 3, new TokenCounts(1, 1, 0),
            () => new Modifier("Upgrade-DashBurst")
                .Register<PlayerDashAction>((dash, state, stacks) =>
                    new PlayerKnockbackAction(dash.Direction * (DashBurstForce * stacks)).Trigger(state)));

        public static readonly IReadOnlyList<UpgradeDefinition> All = new[]
        {
            HeavyRounds, Executioner, RapidFire, SecondWind, SpringLegs, DashBurst
        };
    }
}
