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
        [Tooltip("Strata in the tree. Each is UpgradeSystem.CardsPerStratum cards tall, so this sets the deepest " +
                 "node. The root's 3 children are depth 1")]
        [SerializeField, Min(1)] public int strataCount = 10;
        [Tooltip("Most nodes one branch can have at a single depth")]
        [SerializeField, Min(1)] public int maxWidthPerDepth = 3;
        [Tooltip("Fewest children a node gets (except on a stratum's last layer)")]
        [SerializeField, Min(0)] public int minChildren = 1;
        [Tooltip("Most children a node gets (except on a stratum's last layer)")]
        [SerializeField, Min(0)] public int maxChildren = 2;

        [Tooltip("How strongly cheap upgrades are favored near the top of a branch and expensive ones near the " +
                 "bottom. 0 = uniform")]
        [SerializeField, Min(0f)] public float costDepthBias = 2f;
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
        // Depths per stratum. A node's cost and token grant are its upgrade's base values * (stratum + 1)
        public const int CardsPerStratum = 3;

        public static int MaxDepth(UpgradeConfig cfg) => cfg.strataCount * CardsPerStratum;

        /// <summary>
        /// 0-based stratum of a non-root depth (depth >= 1)
        /// </summary>
        public static int Stratum(int depth) => (depth - 1) / CardsPerStratum;

        public static int NodeCost(UpgradeNode node) => node.Upgrade.Cost * (Stratum(node.Depth) + 1);
        public static TokenCounts NodeTokens(UpgradeNode node) => node.Upgrade.Tokens * (Stratum(node.Depth) + 1);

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
            if (!ParentOwned(state, node)) return PurchaseResult.ParentNotOwned;
            if (state.Souls.Value < NodeCost(node)) return PurchaseResult.NotEnoughSouls;
            return PurchaseResult.Ok;
        }

        /// <summary>
        /// A stratum's gate node: first node of a stratum below the first. It has no parent; any node on the layer
        /// above it in its branch unlocks it
        /// </summary>
        public static bool IsGate(UpgradeNode node) => node.Upgrade != null && node.Parent < 0;

        static bool ParentOwned(GameState state, UpgradeNode node)
        {
            if (!IsGate(node)) return state.UpgradeTree[node.Parent].Owned;
            foreach (var other in state.UpgradeTree)
                if (other.Owned && other.Branch == node.Branch && other.Depth == node.Depth - 1)
                    return true;
            return false;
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
            _state.Souls.Value -= NodeCost(node);
            node.Owned = true;
            new UpgradePurchasedAction(node.Upgrade, NodeTokens(node)).Trigger(_state);
            new PlayerStatsAction(_state).Trigger(_state);
            // Last: the UI refreshes on this, and costs/lookahead depend on the stats above
            _state.OwnedUpgradeCount.Value++;
            Debug.Log($"Bought {node.Upgrade.Name} (node {nodeIndex}). Souls left: {_state.Souls.Value}, " +
                      $"enemy tokens: {_state.EnemyTokens.Value}");
        }

        /// <summary>
        /// Builds the tree: an owned root with RootBranches children, then down to MaxDepth. Each stratum of a branch
        /// starts from a single node; nodes above the stratum's last layer get minChildren..maxChildren children,
        /// capped so a branch has at most maxWidthPerDepth nodes per depth. The last layer gets no children: below it
        /// is the next stratum's gate (Parent -1), unlocked by owning any of them. Each branch only holds upgrades of
        /// one color (branch index = UpgradeColor).
        /// Upgrades are drawn at random (with repeats) from UpgradeRegistry.All, weighted by PickUpgrade.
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

            int maxDepth = MaxDepth(cfg);
            int minChildren = Mathf.Min(cfg.minChildren, cfg.maxChildren);
            // Per [branch, depth]: nodes added, and how many of them the loop below has visited
            var atDepth = new int[RootBranches, maxDepth + 1];
            var visited = new int[RootBranches, maxDepth + 1];

            for (int b = 0; b < RootBranches; b++)
            {
                int before = tree.Count;
                AddNode(0, b, 1);
                atDepth[b, 1] += tree.Count - before;
            }

            // Tree grows as we go, so this also visits the nodes added here. Breadth-first, so every node
            // at a depth is added before the first of them is visited
            for (int i = 1; i < tree.Count; i++)
            {
                int depth = tree[i].Depth, branch = tree[i].Branch;
                if (depth >= maxDepth) continue;

                // Last layer of a stratum: no children. The branch's next stratum starts from one gate node,
                // which any of this layer's nodes unlocks (see ParentOwned)
                if (depth % CardsPerStratum == 0)
                {
                    if (atDepth[branch, depth + 1] == 0)
                    {
                        int before = tree.Count;
                        AddNode(-1, branch, depth + 1);
                        atDepth[branch, depth + 1] += tree.Count - before;
                    }
                    continue;
                }

                visited[branch, depth]++;
                // Hold minChildren slots for each sibling still to come, so no path ends early when the next
                // depth is nearly full
                int laterSiblings = atDepth[branch, depth] - visited[branch, depth];
                int free = cfg.maxWidthPerDepth - atDepth[branch, depth + 1] - laterSiblings * minChildren;
                int children = Mathf.Min(Random.Range(minChildren, cfg.maxChildren + 1), Mathf.Max(0, free));

                int added = tree.Count;
                for (int c = 0; c < children; c++)
                    AddNode(i, branch, depth + 1);
                atDepth[branch, depth + 1] += tree.Count - added;
            }
        }

        /// <summary>
        /// Adds a node of the branch's color at depth. parentIndex -1 makes a stratum gate, which no node lists
        /// as a child
        /// </summary>
        void AddNode(int parentIndex, int branch, int depth)
        {
            var tree = _state.UpgradeTree;
            // Relies on RootBranches matching the number of UpgradeColor values
            var color = (UpgradeColor)branch;
            var upgrade = PickUpgrade(color, depth, _cfg);
            if (upgrade == null)
            {
                Debug.LogError($"UpgradeRegistry has no {color} upgrades; branch {branch} is left empty");
                return;
            }

            tree.Add(new UpgradeNode
            {
                Upgrade = upgrade,
                Parent = parentIndex,
                Depth = depth,
                Branch = branch,
                Owned = false,
            });
            if (parentIndex >= 0)
                tree[parentIndex].Children.Add(tree.Count - 1);
        }

        /// <summary>
        /// Weighted random upgrade of the given color. Each upgrade's weight is 1 + costDepthBias * lean, where lean
        /// goes from "how cheap it is" at depth 1 to "how expensive it is" at MaxDepth (both 0..1 within the color).
        /// Null if the color has no upgrades.
        /// </summary>
        static UpgradeDefinition PickUpgrade(UpgradeColor color, int depth, UpgradeConfig cfg)
        {
            var all = UpgradeRegistry.All;
            int minCost = int.MaxValue, maxCost = int.MinValue;
            foreach (var u in all)
            {
                if (u.Color != color) continue;
                minCost = Mathf.Min(minCost, u.Cost);
                maxCost = Mathf.Max(maxCost, u.Cost);
            }
            if (minCost > maxCost) return null;

            // 0 at the top of the branch, 1 at the bottom
            int maxDepth = MaxDepth(cfg);
            float depthT = maxDepth > 1 ? (depth - 1) / (float)(maxDepth - 1) : 0f;

            float Weight(UpgradeDefinition u)
            {
                float costT = maxCost > minCost ? (u.Cost - minCost) / (float)(maxCost - minCost) : 0.5f;
                return 1f + cfg.costDepthBias * Mathf.Lerp(1f - costT, costT, depthT);
            }

            float total = 0f;
            foreach (var u in all)
                if (u.Color == color) total += Weight(u);

            float roll = Random.value * total;
            UpgradeDefinition last = null;
            foreach (var u in all)
            {
                if (u.Color != color) continue;
                last = u;
                roll -= Weight(u);
                if (roll < 0f) return u;
            }
            return last; // float rounding
        }
    }
}
