using System;
using System.Collections.Generic;
using Game.Core.Guns;
using Game.Core.Projectiles;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Core.Systems
{
    /// <summary>
    /// Responsible for cleaning up dead enemies
    /// </summary>
    public class EnemyReapSystem : ISimulationSystem
    {
        readonly GameState _state;
        readonly int _soulsPerKill;
        public EnemyReapSystem(GameState state, GameConfig config)
        {
            _state = state;
            _soulsPerKill = config.UpgradeConfig?.soulsPerKill ?? 1;
        }
        
        public void Tick(float deltaTime)
        {
            while (_state.DeadEnemies.Count > 0)
            {
                var enemy = _state.DeadEnemies.Pop();
                new EnemyKilledAction(enemy, Team.Player).Trigger(_state);
                new EnemyKilledAction(enemy, Team.Enemy).Trigger(_state);
                new SoulsGainedAction(_soulsPerKill).Trigger(_state);
                _state.Enemies[enemy.type].Remove(enemy);
                // Visuals are children of the enemy, so they get destroyed with it below.
                // Drop the lookup entry here so EnemyVisuals doesn't keep dead enemies forever.
                _state.EnemyVisuals.Remove(enemy);
                _state.EnemiesKilled++;
                _state.KillCount.Value++; //this is redundant, I know; will fix later (Ryan)
                Debug.Log($"Destroying: {enemy}");
                Object.Destroy(enemy.gameObject);
            }
        }
    }

    public static class HashSetUtils
    {
        public static T Pop<T>(this HashSet<T> set)
        {
            using var e = set.GetEnumerator();
            if (!e.MoveNext()) throw new InvalidOperationException("Set is empty");
            T item = e.Current;
            set.Remove(item);
            return item;
        }
    }
}