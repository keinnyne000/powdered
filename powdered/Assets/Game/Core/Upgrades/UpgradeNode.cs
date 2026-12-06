using System.Collections.Generic;

namespace Game.Core.Guns
{
    /// <summary>
    /// One node of the upgrade tree. The tree is a flat list in GameState.UpgradeTree, and a node's
    /// index in that list is its id. Index 0 is the root. Built by UpgradeSystem; holds no behavior.
    /// </summary>
    public sealed class UpgradeNode
    {
        // Null on the root
        public UpgradeDefinition Upgrade;
        // Index of the parent node. -1 on the root and on stratum gates (see UpgradeSystem.IsGate)
        public int Parent;
        // Root = 0
        public int Depth;
        // Which of the root's 3 directions this node is in (0..2). -1 on the root
        public int Branch;
        // Indices of child nodes
        public readonly List<int> Children = new();
        public bool Owned;
    }
}
