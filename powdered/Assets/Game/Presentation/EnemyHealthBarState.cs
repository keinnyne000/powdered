using System.Collections.Generic;
using Game.Core.Enemies;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Runtime enemy health bar elements, owned by Session and processed by EnemyHealthBarPresentationSystem
    /// </summary>
    public sealed class EnemyHealthBarState
    {
        /// <summary>Bar shown for each damaged, in-range enemy. A bar's fill is its first child</summary>
        public readonly Dictionary<EnemyObject, VisualElement> Bars = new();

        /// <summary>Hidden bars ready for reuse</summary>
        public readonly Stack<VisualElement> Pool = new();
    }
}
