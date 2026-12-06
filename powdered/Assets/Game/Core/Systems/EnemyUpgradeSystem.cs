using System;
using System.Collections.Generic;
using Game.Core.Guns;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Core.Systems
{
    /// <summary>
    /// Settings for EnemyUpgradeSystem. Lives in GameConfig.
    /// </summary>
    [Serializable]
    public class EnemyUpgradeConfig
    {
        [Tooltip("Steps each path keeps generated past the ones acquired or about to be acquired")]
        [SerializeField, Min(1)] public int lookahead = 4;
        [Tooltip("Chance a newly generated step is a double (sits in two paths, costs both colors)")]
        [SerializeField, Range(0f, 1f)] public float doubleChance = 0.2f;
    }

    /// <summary>
    /// Owns the enemy upgrade paths (GameState.EnemyUpgradeSteps): grows them endlessly as they're used up,
    /// and acquires every affordable step when GameState.EnemyUpgradesRequested is set (the shop closed).
    /// Must run after UpgradeSystem so tokens from purchases in the same tick are counted.
    /// </summary>
    public class EnemyUpgradeSystem : ISimulationSystem
    {
        static readonly UpgradeColor[] Colors = { UpgradeColor.Red, UpgradeColor.Green, UpgradeColor.Blue };

        readonly GameState _state;
        readonly EnemyUpgradeConfig _cfg;
        // Reused every tick
        readonly List<int> _projected = new();

        public EnemyUpgradeSystem(GameState state, GameConfig config)
        {
            _state = state;
            _cfg = config.EnemyUpgradeConfig ?? new EnemyUpgradeConfig();
            ValidateRegistry();
            EnsureLookahead();
        }

        public void Tick(float deltaTime)
        {
            // Player died: new run, new paths
            if (_state.ResetRequested)
            {
                _state.EnemyUpgradeSteps.Clear();
                _state.EnemyUpgradesRequested = false;
            }

            if (_state.EnemyUpgradesRequested)
            {
                _state.EnemyUpgradesRequested = false;
                AcquireAffordable();
            }

            EnsureLookahead();
        }

        /// <summary>
        /// Indices of the steps the enemies would acquire with their current tokens, in acquisition order.
        /// Read-only; safe for the UI to call.
        /// </summary>
        public static void Project(GameState state, List<int> result)
        {
            result.Clear();
            var tokens = state.EnemyTokens.Value;
            var steps = state.EnemyUpgradeSteps;
            // A path is blocked once one of its steps can't be acquired; nothing after it in that path can be
            bool blockedRed = false, blockedGreen = false, blockedBlue = false;

            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (step.Acquired) continue;

                var cost = EffectiveCost(step.Upgrade, state);
                bool blocked = (cost.Red > 0 && blockedRed) || (cost.Green > 0 && blockedGreen) ||
                               (cost.Blue > 0 && blockedBlue);
                // Tokens only go down, so a step that can't be afforded now can't be afforded later in the pass
                if (!blocked && tokens.Covers(cost))
                {
                    tokens -= cost;
                    result.Add(i);
                    continue;
                }

                if (cost.Red > 0) blockedRed = true;
                if (cost.Green > 0) blockedGreen = true;
                if (cost.Blue > 0) blockedBlue = true;
            }
        }

        /// <summary>
        /// What an enemy upgrade costs right now: its Cost plus Stats.EnemyCostSurcharge on every color it already costs.
        /// Read-only; safe for the UI to call.
        /// </summary>
        public static TokenCounts EffectiveCost(EnemyUpgradeDefinition upgrade, GameState state)
        {
            var cost = upgrade.Cost;
            int extra = state.Stats.EnemyCostSurcharge;
            return new TokenCounts(
                cost.Red > 0 ? cost.Red + extra : 0,
                cost.Green > 0 ? cost.Green + extra : 0,
                cost.Blue > 0 ? cost.Blue + extra : 0);
        }

        void AcquireAffordable()
        {
            Project(_state, _projected);
            foreach (int index in _projected)
            {
                var upgrade = _state.EnemyUpgradeSteps[index].Upgrade;
                new EnemyUpgradeAcquiredAction(index, upgrade).Trigger(_state);
                Debug.Log($"Enemies acquired {upgrade.Name} (step {index}). Enemy tokens left: {_state.EnemyTokens.Value}");
            }
        }

        /// <summary>
        /// Appends steps until every path has cfg.lookahead (+ Stats.EnemyLookaheadBonus) steps that are neither acquired nor about to be.
        /// Steps are only ever appended, so two doubles can never block each other.
        /// </summary>
        void EnsureLookahead()
        {
            while (true)
            {
                Project(_state, _projected);
                var color = ShortestPathBelowLookahead();
                if (color == null) break;
                if (!AddStep(color.Value)) break;
            }
            _state.EnemyUpgradeStepCount.Value = _state.EnemyUpgradeSteps.Count;
        }

        /// <summary>
        /// The path with the fewest upcoming steps, or null if every path has at least cfg.lookahead.
        /// Expects _projected to be current.
        /// </summary>
        UpgradeColor? ShortestPathBelowLookahead()
        {
            UpgradeColor? shortest = null;
            int shortestCount = _cfg.lookahead + _state.Stats.EnemyLookaheadBonus;
            foreach (var color in Colors)
            {
                int upcoming = 0;
                var steps = _state.EnemyUpgradeSteps;
                for (int i = 0; i < steps.Count; i++)
                {
                    if (!steps[i].Acquired && steps[i].Upgrade.InPath(color) && !_projected.Contains(i))
                        upcoming++;
                }
                if (upcoming < shortestCount)
                {
                    shortestCount = upcoming;
                    shortest = color;
                }
            }
            return shortest;
        }

        /// <returns>False if there was nothing to add for this color</returns>
        bool AddStep(UpgradeColor color)
        {
            var pool = new List<EnemyUpgradeDefinition>();
            bool wantDouble = Random.value < _cfg.doubleChance;
            Collect(color, wantDouble ? 2 : 1, pool);
            if (pool.Count == 0 && wantDouble) Collect(color, 1, pool); // no double for this color; use a single
            if (pool.Count == 0) return false; // ValidateRegistry already logged this

            _state.EnemyUpgradeSteps.Add(new EnemyUpgradeStep { Upgrade = pool[Random.Range(0, pool.Count)] });
            return true;
        }

        static void Collect(UpgradeColor color, int pathCount, List<EnemyUpgradeDefinition> into)
        {
            foreach (var upgrade in EnemyUpgrades.All)
            {
                if (upgrade.InPath(color) && upgrade.PathCount == pathCount)
                    into.Add(upgrade);
            }
        }

        static void ValidateRegistry()
        {
            foreach (var upgrade in EnemyUpgrades.All)
            {
                var c = upgrade.Cost;
                if (c.Red < 0 || c.Green < 0 || c.Blue < 0 || upgrade.PathCount is < 1 or > 2)
                    Debug.LogError($"Enemy upgrade {upgrade.Name} has cost {c}; it needs 1 or 2 positive colors");
            }

            var singles = new List<EnemyUpgradeDefinition>();
            foreach (var color in Colors)
            {
                singles.Clear();
                Collect(color, 1, singles);
                if (singles.Count == 0)
                    Debug.LogError($"EnemyUpgrades has no single upgrade for {color}; that path can't grow");
            }
        }
    }
}
