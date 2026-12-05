using UnityEngine;

namespace Game.Core.Guns
{
    /// <summary>
    /// Upgrades that apply to every enemy. Add the created Modifier to GameState.EnemyModifiers.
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
    }
}
