using Game.Core.Guns;
using UnityEngine;

namespace Game.Core.Systems
{
    /// <summary>
    /// PROTOTYPE: if the player falls below KillY or hits 0 health, reset the whole run:
    /// player, enemies, projectiles, waves, souls, upgrades and modifiers.
    /// Raises GameState.ResetRequested for that one tick so systems with private run state reset their own.
    /// Must be registered FIRST so every other system sees the flag on the reset tick.
    /// </summary>
    public class PlayerResetSystem : ISimulationSystem
    {
        const float KillY = -5f;

        readonly GameState _state;
        Vector3 _spawnPosition;
        bool _hasSpawnPosition;

        public PlayerResetSystem(GameState state)
        {
            _state = state;
        }

        public void Tick(float dt)
        {
            // The flag only lives for the tick it was raised in
            _state.ResetRequested = false;

            if (_state.playerTransform == null) return;

            // Remember where the player started on the first tick so we can put them back there
            if (!_hasSpawnPosition)
            {
                _spawnPosition = _state.playerTransform.position;
                _hasSpawnPosition = true;
            }

            bool fell = _state.playerTransform.position.y < KillY;
            bool dead = _state.PlayerDead || _state.PlayerHealth.Value <= 0f;
            if (!fell && !dead) return;

            _state.ResetRequested = true;
            ResetPlayer();
            DestroyAllEnemies();
            DestroyAllProjectiles();
            ResetRun();
        }

        void ResetPlayer()
        {
            // Health is refilled in ResetRun, once max health has been recomputed without upgrades

            // CharacterController overwrites transform.position unless it's disabled while we move it
            var cc = _state.playerTransform.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            _state.playerTransform.position = _spawnPosition;
            if (cc != null) cc.enabled = true;

            // Kill leftover momentum so you don't respawn still falling at full speed
            _state.moveDirection = Vector3.zero;
            _state.knockbackVelocity = Vector3.zero;
            _state.PendingKnockback = Vector3.zero;
            _state.jumped = false;
            _state.AirJumpsRemaining = 0;
            _state.dashPressed = false;
        }

        void DestroyAllEnemies()
        {
            foreach (var set in _state.Enemies.Values)
            {
                foreach (var enemy in set)
                {
                    if (enemy == null) continue;

                    if (_state.EnemyVisuals.TryGetValue(enemy, out var visual) && visual != null)
                        Object.Destroy(visual);

                    Object.Destroy(enemy.gameObject);
                }
                set.Clear();
            }

            _state.EnemyVisuals.Clear();
            _state.NewEnemies.Clear();     // so the visuals system doesn't try to bind to destroyed enemies
            _state.DeadEnemies.Clear();    // so EnemyReapSystem doesn't award souls/kills after the reset
            _state.PlayerContacts.Clear();

            // Restart from wave 1, with a full intermission before it spawns
            _state.CurrentWave.Value = 0;
            _state.WaveActive = false;
            _state.WaveIntermissionTimer = 0f;
        }

        void DestroyAllProjectiles()
        {
            foreach (var p in _state.Projectiles)
            {
                if (p.Visual != null)
                    Object.Destroy(p.Visual);
            }
            _state.Projectiles.Clear();
            _state.ProjectileSpawnRequests.Clear();
            _state.ProcShotRequests.Clear();
        }

        /// <summary>
        /// Run progression that lives in shared GameState. Private per-system state
        /// (upgrade tree, drone data, etc.) is reset by its owning system via ResetRequested.
        /// </summary>
        void ResetRun()
        {
            _state.KillCount.Value = 0;
            _state.EnemiesKilled = 0;

            _state.Souls.Value = 0;
            _state.EnemyTokens.Value = default;
            _state.UpgradePurchaseRequests.Clear();

            _state.PlayerModifiers.Clear();
            _state.GunCooldown = 0f;
            _state.KillHasteUntil = 0f;

            _state.EnemyModifiers.Clear();
            new EnemyStatsAction().Trigger(_state);

            _state.PermanentMaxHealthBonus = 0f;
            new PlayerStatsAction(_state).Trigger(_state);
            _state.PlayerHealth.Value = _state.Stats.MaxHealth.Value;
            _state.PlayerDead = false;
        }
    }
}
