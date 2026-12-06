namespace Game.Core.Guns
{
    /// <summary>
    /// One step of the enemy upgrade paths. All steps live in a flat list in GameState.EnemyUpgradeSteps, in the
    /// order they were generated (= the order they can be acquired). Built by EnemyUpgradeSystem; holds no behavior.
    /// </summary>
    public sealed class EnemyUpgradeStep
    {
        public EnemyUpgradeDefinition Upgrade;
        public bool Acquired;
    }
}
