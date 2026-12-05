using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Enemies
{
    /// <summary>
    /// In-scene representation of an EnemySpawner.
    /// Defines a flat XZ rectangle (centred on this transform, rotated with it) that enemies spawn within.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        /// <summary>
        /// Local-space XZ size of the spawn area.
        /// </summary>
        public Vector2 AreaSize => areaSize;
        /// <summary>
        /// List of currently instantiated Spawner objects, auto-managed by this class.
        /// </summary>
        public static readonly List<EnemySpawner> Objects = new();
        public static event Action<EnemySpawner> OnNewSpawner;
        public static event Action<EnemySpawner> OnSpawnerDestroyed;
        
        [Tooltip("Local XZ size of the spawn area. Must be at least 2x the group scatter radius on each axis")]
        [SerializeField] private Vector2 areaSize = new(10f, 10f);

        private void Awake()
        {
            Objects.Add(this);
            OnNewSpawner?.Invoke(this);
        }

        private void OnDestroy()
        {
            Objects.Remove(this);
            OnSpawnerDestroyed?.Invoke(this);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(areaSize.x, 0.1f, areaSize.y));
        }
    }
    
    /// Data class for EnemySpawners in GameState
    public class EnemySpawnerData
    {
    }
}