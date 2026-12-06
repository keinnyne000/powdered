using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// Regenerates every living enemy's health and shield at the rates in GameState.EnemyStats.
    /// Must run before EnemyReapSystem so an enemy killed this tick is reaped, not healed.
    /// </summary>
    public class EnemyRegenSystem : ISimulationSystem
    {
        readonly GameState _state;

        public EnemyRegenSystem(GameState state)
        {
            _state = state;
        }

        public void Tick(float dt)
        {
            float healthRate = _state.EnemyStats.HealthRegenPerSecond;
            float shieldRate = _state.EnemyStats.ShieldRegenPerSecond;
            if (healthRate <= 0f && shieldRate <= 0f) return;

            foreach (var enemies in _state.Enemies.Values)
            {
                foreach (var enemy in enemies)
                {
                    if (_state.DeadEnemies.Contains(enemy)) continue;

                    if (healthRate > 0f && enemy.currentHealth < enemy.maxHealth)
                        enemy.currentHealth = Mathf.Min(enemy.maxHealth,
                            enemy.currentHealth + enemy.maxHealth * healthRate * dt);

                    if (shieldRate > 0f && enemy.shieldHealth < enemy.maxShield)
                        enemy.shieldHealth = Mathf.Min(enemy.maxShield,
                            enemy.shieldHealth + enemy.maxHealth * shieldRate * dt);
                }
            }
        }
    }
}
