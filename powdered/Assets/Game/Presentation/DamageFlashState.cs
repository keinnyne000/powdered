namespace Game.Presentation
{
    /// <summary>
    /// Runtime red damage flash values, owned by Session and processed by DamageFlashPresentationSystem
    /// </summary>
    public sealed class DamageFlashState
    {
        /// <summary>Current flash strength, 0..1. Set to 1 on a health drop, faded out each frame</summary>
        public float Intensity;

        /// <summary>Player health at the last change, used to tell drops from rises</summary>
        public float LastHealth;
    }
}
