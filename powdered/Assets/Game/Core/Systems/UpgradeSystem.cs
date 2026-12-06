using System;
using Game.Core.Guns;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Core.Systems
{
    /// <summary>
    /// Settings for UpgradeSystem and soul income. Lives in GameConfig.
    /// </summary>
    [Serializable]
    public class UpgradeConfig
    {
        [Tooltip("Souls the player gets for each enemy killed")]
        [SerializeField, Min(0)] public int soulsPerKill = 1;

        [Header("Tree Shape")]
        [Tooltip("Deepest node in the tree. The root's 3 children are depth 1")]
        [SerializeField, Min(1)] public int maxDepth = 3;
        [Tooltip("Fewest children a non-root node gets (above max depth)")]
        [SerializeField, Min(0)] public int minChildren = 1;
        [Tooltip("Most children a non-root node gets (above max depth)")]
        [SerializeField, Min(0)] public int maxChildren = 2;
    }

    public enum PurchaseResult
    {
        Ok,
        InvalidNode,
        WaveActive,
        AlreadyOwned,
        ParentNotOwned,
        NotEnoughSouls,
    }

    /// <summary>
    /// Generates the run's upgrade tree once, and buys nodes requested through GameState.UpgradePurchaseRequests.
    /// </summary>
    public class UpgradeSystem : ISimulationSystem
    {
        // The root always branches in this many directions
        public const int RootBranches = 3;

        readonly GameState _state;
        readonly UpgradeConfig _cfg;

        public UpgradeSystem(GameState state, GameConfig config)
        {
            _state = state;
            _cfg = config.UpgradeConfig ?? new UpgradeConfig();
            GenerateTree(_cfg);
        }

        public void Tick(float deltaTime)
        {
            // Player died: new run, new tree. Count is reset after the tree so refresh subscribers see the new one
            if (_state.ResetRequested)
            {
                GenerateTree(_cfg);
                _state.OwnedUpgradeCount.Value = 0;
            }

            foreach (int nodeIndex in _state.UpgradePurchaseRequests)
                Purchase(nodeIndex);
            _state.UpgradePurchaseRequests.Clear();
        }

        /// <summary>
        /// Whether the node at nodeIndex can be bought right now. Read-only; safe for the UI to call.
        /// </summary>
        public static PurchaseResult CanPurchase(GameState state, int nodeIndex)
        {
            if (nodeIndex < 0 || nodeIndex >= state.UpgradeTree.Count) return PurchaseResult.InvalidNode;
            var node = state.UpgradeTree[nodeIndex];
            if (node.Upgrade == null) return PurchaseResult.InvalidNode; // the root
            if (state.WaveActive) return PurchaseResult.WaveActive;
            if (node.Owned) return PurchaseResult.AlreadyOwned;
            if (!state.UpgradeTree[node.Parent].Owned) return PurchaseResult.ParentNotOwned;
            if (state.Souls.Value < node.Upgrade.Cost) return PurchaseResult.NotEnoughSouls;
            return PurchaseResult.Ok;
        }

        void Purchase(int nodeIndex)
        {
            var result = CanPurchase(_state, nodeIndex);
            if (result != PurchaseResult.Ok)
            {
                Debug.Log($"Can't buy upgrade node {nodeIndex}: {result}");
                return;
            }

            var node = _state.UpgradeTree[nodeIndex];
            _state.Souls.Value -= node.Upgrade.Cost;
            node.Owned = true;
            new UpgradePurchasedAction(node.Upgrade).Trigger(_state);
            new PlayerStatsAction(_state).Trigger(_state);
            // Last: the UI refreshes on this, and costs/lookahead depend on the stats above
            _state.OwnedUpgradeCount.Value++;
            Debug.Log($"Bought {node.Upgrade.Name} (node {nodeIndex}). Souls left: {_state.Souls.Value}, " +
                      $"enemy tokens: {_state.EnemyTokens.Value}");
        }

        /// <summary>
        /// Builds the tree: an owned root with RootBranches children, then each node above maxDepth gets
        /// minChildren..maxChildren children. Upgrades are drawn at random (with repeats) from UpgradeRegistry.All.
        /// </summary>
        void GenerateTree(UpgradeConfig cfg)
        {
            var tree = _state.UpgradeTree;
            tree.Clear();
            tree.Add(new UpgradeNode { Upgrade = null, Parent = -1, Depth = 0, Branch = -1, Owned = true });

            if (UpgradeRegistry.All.Count == 0)
            {
                Debug.LogError("UpgradeRegistry is empty; the upgrade tree only has its root");
                return;
            }

            int minChildren = Mathf.Min(cfg.minChildren, cfg.maxChildren);
            for (int b = 0; b < RootBranches; b++)
                AddChild(0, b);

            // Tree grows as we go, so this also visits the children added here
            for (int i = 1; i < tree.Count; i++)
            {
                if (tree[i].Depth >= cfg.maxDepth) continue;
                int children = Random.Range(minChildren, cfg.maxChildren + 1);
                for (int c = 0; c < children; c++)
                    AddChild(i, tree[i].Branch);
            }
        }

        void AddChild(int parentIndex, int branch)
        {
            var tree = _state.UpgradeTree;
            var all = UpgradeRegistry.All;
            tree.Add(new UpgradeNode
            {
                Upgrade = all[Random.Range(0, all.Count)],
                Parent = parentIndex,
                Depth = tree[parentIndex].Depth + 1,
                Branch = branch,
                Owned = false,
            });
            tree[parentIndex].Children.Add(tree.Count - 1);
        }
    }
}
