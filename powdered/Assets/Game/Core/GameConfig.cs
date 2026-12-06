using System;
using System.Collections.Generic;
using Game.Core.Enemies;
using Game.Core.Guns;
using Game.Core.Systems;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Core
{
    /// <summary>
    /// Game config asset, stores all unity-exposed game settings
    /// </summary>
    [Serializable]
    [CreateAssetMenu(menuName = "Game Config", fileName = "newGameConfig")]
    public class GameConfig : ScriptableObject
    {
        // Private fields, protects settings from being accidentally changed at runtime
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GunDefinition startingGun;
        [SerializeField] private LevelData levelData;

        [Header("Enemies")]
        [SerializeField] private DroneConfig droneConfig;
        [SerializeField] private EnemySpawnSystemConfig enemySpawnSystemConfig;

        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private List<EnemyVisualLookup> enemyVisualLookups;

        [Header("Upgrades")]
        [SerializeField] private GunPartRewardConfig gunPartRewardConfig;


        [Header("Footsteps")]
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.6f;
        [Tooltip("Distance walked between steps")]
        [SerializeField, Min(0.1f)] private float footstepDistance = 2f;

        [Header("Player Health")]
        [Tooltip("Seconds without being hit before health starts regenerating")]
        [SerializeField, Min(0f)] private float healthRegenDelay = 3f;
        [Tooltip("Health restored per second once regenerating")]
        [SerializeField, Min(0f)] private float healthRegenPerSecond = 25f;

        [Header("Viewmodel")]
        [Tooltip("Field of view of the overlay camera that draws the first-person gun")]
        [SerializeField, Range(30f, 110f)] private float viewmodelFov = 60f;


        // This pattern exposes a read only method to get each field
        public GameObject PlayerPrefab => playerPrefab;
        public GunDefinition StartingGun => startingGun;
        public LevelData LevelData => levelData;
        public float HealthRegenDelay => healthRegenDelay;
        public float HealthRegenPerSecond => healthRegenPerSecond;
        public float ViewmodelFov => viewmodelFov;



        // Enemies
        public EnemySpawnSystemConfig EnemySpawnSystemConfig => enemySpawnSystemConfig;
        public GameObject EnemyPrefab => enemyPrefab;
        public List<EnemyVisualLookup> EnemyVisualLookups => enemyVisualLookups;

        public DroneConfig DroneConfig => droneConfig;

        // Upgrades
        public GunPartRewardConfig GunPartRewardConfig => gunPartRewardConfig;

        public AudioClip[] FootstepClips => footstepClips;
        public float FootstepVolume => footstepVolume;
        public float StepDistance => footstepDistance;

    }

    [System.Serializable]
    public class LevelData
    {
        public GameObject prefab;
    }

    [System.Serializable]
    public class EnemyVisualLookup
    {
        public EnemyType type;
        public GameObject prefab;
    }
}