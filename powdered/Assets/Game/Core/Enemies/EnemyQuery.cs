using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Enemies
{
    /// <summary>
    /// Read-only lookups over GameState.Enemies. Skips enemies that died this tick
    /// </summary>
    public static class EnemyQuery
    {
        /// <summary>
        /// Fills results with every living enemy within radius of point, except exclude (may be null)
        /// </summary>
        public static void InRadius(GameState state, Vector3 point, float radius, EnemyObject exclude,
            List<EnemyObject> results)
        {
            results.Clear();
            float radiusSqr = radius * radius;
            foreach (var enemies in state.Enemies.Values)
            {
                foreach (var enemy in enemies)
                {
                    if (enemy == null || enemy == exclude || state.DeadEnemies.Contains(enemy)) continue;
                    if ((enemy.transform.position - point).sqrMagnitude <= radiusSqr)
                        results.Add(enemy);
                }
            }
        }
    }
}
