using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Enemies;
using Game.Core.Guns;
using Game.Core.Projectiles;
using UnityEngine;
using UnityEngine.Serialization;
using Object = UnityEngine.Object;

namespace Game.Core.Systems
{
    /// <summary>
    /// A class for configuring settings related to the EnemySpawnSystem. Lives in GameConfig.
    /// </summary>
    [System.Serializable]
    public class EnemySpawnSystemConfig
    {
        [Tooltip("Seconds after a wave is cleared before the next wave spawns")]
        [FormerlySerializedAs("enemySpawnTime")]
        [FormerlySerializedAs("timeBetweenSpawns")]
        [SerializeField, Min(0f)] public float timeBetweenWaves = 3f;

        [Header("Wave Size")]
        [Tooltip("Enemies in wave 1")]
        [SerializeField, Min(1)] public int baseEnemyCount = 3;
        [Tooltip("Extra enemies added each wave after the first")]
        [SerializeField, Min(0)] public int enemiesPerWave = 2;
        [Tooltip("Number of groups a wave is split into. Each group spawns at its own zone (zones reused if too few fit)")]
        [SerializeField, Min(1)] public int groupCount = 2;

        [Header("Zones")]
        [Tooltip("A zone fits if its distance to the player is within [min, max]")]
        [SerializeField, Min(0f)] public float minZoneDistance = 35f;
        [SerializeField, Min(0f)] public float maxZoneDistance = 65f;
        [Tooltip("Enemies in a group spawn within this radius of the group's centre. Zone areas must be at least 2x this on each axis")]
        [SerializeField, Min(0f)] public float groupScatterRadius = 2f;
    }
    
    public class EnemySpawnSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly GameConfig _config;
        
        public EnemySpawnSystem(GameState state, GameConfig config)
        {
            _state = state;
            _config = config;
            
            EnemySpawner.OnNewSpawner += OnNewSpawner;
            EnemySpawner.OnSpawnerDestroyed += OnSpawnerDestroyed;
            // Add spawners that already exist
            foreach(var spawner in EnemySpawner.Objects)
            {
                _state.EnemySpawners.Add(spawner, new EnemySpawnerData());
            }
        }
        
        public void Tick(float deltaTime)
        {
            // Clean Up the NewEnemies List
            while (_state.NewEnemies.Count > 0)
            {
                _state.NewEnemies.Pop();
            }
            
            if (_state.WaveActive)
            {
                // Wave cleared -> start the intermission
                if (AliveEnemyCount() == 0)
                {
                    _state.WaveActive = false;
                    _state.WaveIntermissionTimer = 0f;
                    new WaveEndedAction(_state.CurrentWave.Value, Team.Player).Trigger(_state);
                    new WaveEndedAction(_state.CurrentWave.Value, Team.Enemy).Trigger(_state);
                    // Pauses the simulation (this system included) until the player closes the shop
                    _state.UpgradeShopOpen.Value = true;
                }
                return;
            }

            _state.WaveIntermissionTimer += deltaTime;
            if (_state.WaveIntermissionTimer < _config.EnemySpawnSystemConfig.timeBetweenWaves)
                return;

            // Only advance if something actually spawned; otherwise retry next tick
            if (SpawnWave(_state.CurrentWave.Value))
            {
                _state.WaveActive = true;
                _state.CurrentWave.Value++;
                new WaveStartedAction(_state.CurrentWave.Value, Team.Player).Trigger(_state);
                new WaveStartedAction(_state.CurrentWave.Value, Team.Enemy).Trigger(_state);
            }
        }

        /// <summary>
        /// Spawns every enemy of a wave this tick, in groups at zones that fit the player distance band.
        /// </summary>
        /// <param name="waveIndex">0-based index of the wave to spawn</param>
        /// <returns>True if any enemies were spawned</returns>
        bool SpawnWave(int waveIndex)
        {
            var cfg = _config.EnemySpawnSystemConfig;
            if (_state.playerTransform == null) return false;
            if (_state.EnemySpawners.Keys.Count <= 0)
            {
                Debug.Log($"Tried to spawn enemy but there are no spawners!");
                return false;
            }

            var zones = FindFittingZones(cfg);
            if (zones.Count == 0) return false;

            int count = Mathf.CeilToInt((cfg.baseEnemyCount + waveIndex * cfg.enemiesPerWave) *
                                        _state.EnemyStats.WaveSizeMultiplier);            int groups = Mathf.Clamp(cfg.groupCount, 1, count);
            float r = cfg.groupScatterRadius;

            for (int g = 0; g < groups; g++)
            {
                // Spread the remainder over the first groups
                int groupSize = count / groups + (g < count % groups ? 1 : 0);
                var zone = zones[g % zones.Count];

                // Group centre: anywhere in the area at least r from every edge
                var halfInset = zone.AreaSize * 0.5f - new Vector2(r, r);
                var localCentre = new Vector3(
                    UnityEngine.Random.Range(-halfInset.x, halfInset.x),
                    0f,
                    UnityEngine.Random.Range(-halfInset.y, halfInset.y));
                var centre = zone.transform.TransformPoint(localCentre);

                for (int i = 0; i < groupSize; i++)
                {
                    var offset = UnityEngine.Random.insideUnitCircle * r;
                    // Currently, we ALWAYS spawn a drone.
                    // TODO: update to spawn multiple types of enemies (Enemy Strategist)
                    Spawn(EnemyType.Drone, centre + new Vector3(offset.x, 0f, offset.y));
                }
            }
            return true;
        }

        /// <summary>
        /// Zones whose area is big enough and whose distance to the player is within the band, shuffled.
        /// Falls back to the valid zone closest to the band's midpoint if none are in the band.
        /// </summary>
        List<EnemySpawner> FindFittingZones(EnemySpawnSystemConfig cfg)
        {
            var playerPos = _state.playerTransform.position;
            float mid = (cfg.minZoneDistance + cfg.maxZoneDistance) * 0.5f;
            var fitting = new List<EnemySpawner>();
            EnemySpawner fallback = null;
            float fallbackError = float.PositiveInfinity;

            foreach (var zone in _state.EnemySpawners.Keys)
            {
                var size = zone.AreaSize;
                float minSize = cfg.groupScatterRadius * 2f;
                if (size.x < minSize || size.y < minSize)
                {
                    Debug.LogError($"Spawner {zone.name} area {size} is smaller than 2x groupScatterRadius ({minSize}). Skipping it.", zone);
                    continue;
                }

                float dist = Vector3.Distance(playerPos, zone.transform.position);
                if (dist >= cfg.minZoneDistance && dist <= cfg.maxZoneDistance)
                    fitting.Add(zone);

                float error = Mathf.Abs(dist - mid);
                if (error < fallbackError)
                {
                    fallbackError = error;
                    fallback = zone;
                }
            }

            if (fitting.Count == 0 && fallback != null)
                fitting.Add(fallback);

            // Fisher-Yates shuffle so groups land on random fitting zones
            for (int i = fitting.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (fitting[i], fitting[j]) = (fitting[j], fitting[i]);
            }
            return fitting;
        }

        int AliveEnemyCount()
        {
            int count = 0;
            foreach (var enemies in _state.Enemies.Values)
                count += enemies.Count;
            return count;
        }

        void Spawn(EnemyType enemyType, Vector3 position)
        {
            var enemy = Object.Instantiate(_config.EnemyPrefab).GetComponent<EnemyObject>();
            enemy.name = enemyType.ToString();
            enemy.type = enemyType;
            if (!_state.Enemies.ContainsKey(enemyType))
                _state.Enemies.Add(enemyType, new HashSet<EnemyObject>());
            if (!_state.Enemies[enemyType].Add(enemy))
            {
                Debug.LogError($"Tried to add {enemy} but it was already in the enemy list!");
                Object.Destroy(enemy);
                return;
            }
            // Set before the spawn actions so modifiers can change it.
            // Currently every enemy is a drone, so health comes from DroneConfig.
            // TODO: per-type max health once multiple enemy types spawn
            enemy.maxHealth = enemy.currentHealth = _config.DroneConfig.maxHealth;

            // Player modifiers first, then enemy modifiers; position edits carry through to the enemy instance
            var playerSpawn = new EnemySpawnedAction(enemy, position, Team.Player);
            playerSpawn.Trigger(_state);
            var enemySpawn = new EnemySpawnedAction(enemy, playerSpawn.Position, Team.Enemy);
            enemySpawn.Trigger(_state);
            enemy.transform.position = enemySpawn.Position;
            
            // Give it the dead enemies list so it can notify when it dies
            enemy.DeadEnemies = _state.DeadEnemies;

            // Add this enemy to the new enemies list so other systems can do stuff to the new enemy
            // IE, spawn/bind visuals
            _state.NewEnemies.Add(enemy);
        }

        void OnNewSpawner(EnemySpawner spawner)
        {
            if (_state.EnemySpawners.ContainsKey(spawner))
                Debug.LogError($"Spawner {spawner} already exists");
            
            _state.EnemySpawners.Add(spawner, new EnemySpawnerData());
        }

        void OnSpawnerDestroyed(EnemySpawner spawner)
        {
            if (!_state.EnemySpawners.ContainsKey(spawner))
                Debug.LogError($"Tried to de-register {spawner} but Spawner does not exist!");
            
            _state.EnemySpawners.Remove(spawner);
        }
    }
}