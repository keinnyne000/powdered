using System.Collections.Generic;
using Game.Core;
using Game.Core.Enemies;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Draws a small health bar over each damaged enemy within range, in the Hud document's
    /// #enemy-health-bars layer. Full-health, out-of-range and behind-camera enemies get no bar.
    /// Bars are pooled in EnemyHealthBarState. All visual styling lives in Hud.uss.
    /// </summary>
    public sealed class EnemyHealthBarPresentationSystem : IPresentationSystem
    {
        const string BarClass = "hud-enemy-bar";
        const string FillClass = "hud-enemy-bar__fill";
        const string ShieldClass = "hud-enemy-bar__shield";

        readonly GameState _state;
        readonly GameConfig _config;
        readonly EnemyHealthBarState _bars;
        readonly VisualElement _container;

        // Reused each frame so the sweep allocates nothing
        readonly List<EnemyObject> _toRelease = new();

        public EnemyHealthBarPresentationSystem(GameState state, GameConfig config, EnemyHealthBarState bars, VisualElement hudRoot)
        {
            _state = state;
            _config = config;
            _bars = bars;
            _container = hudRoot.Q<VisualElement>("enemy-health-bars");
            Debug.Assert(_container != null, "EnemyHealthBarPresentationSystem: Hud.uxml has no #enemy-health-bars element");
        }

        public void Present(float deltaTime)
        {
            var cam = Camera.main;
            if (cam == null || _container?.panel == null)
                return;

            Vector3 camPos = cam.transform.position;
            Vector3 camForward = cam.transform.forward;
            float maxDistSqr = _config.EnemyHealthBarMaxDistance * _config.EnemyHealthBarMaxDistance;
            Vector3 offset = Vector3.up * _config.EnemyHealthBarHeightOffset;

            foreach (var enemies in _state.Enemies.Values)
            {
                foreach (var enemy in enemies)
                {
                    Vector3 worldPos = enemy.transform.position + offset;
                    Vector3 toEnemy = worldPos - camPos;

                    bool show = (enemy.currentHealth < enemy.maxHealth || enemy.shieldHealth < enemy.maxShield)
                                && toEnemy.sqrMagnitude <= maxDistSqr
                                && Vector3.Dot(camForward, toEnemy) > 0f;
                    if (!show)
                    {
                        Release(enemy);
                        continue;
                    }

                    var bar = GetOrCreate(enemy);
                    Vector2 panelPos = RuntimePanelUtils.CameraTransformWorldToPanel(_container.panel, worldPos, cam);
                    bar.style.left = panelPos.x;
                    bar.style.top = panelPos.y;
                    bar[0].style.width = Length.Percent(Mathf.Clamp01(enemy.currentHealth / enemy.maxHealth) * 100f);
                    float shield = enemy.maxShield > 0f ? Mathf.Clamp01(enemy.shieldHealth / enemy.maxShield) : 0f;
                    bar[1].style.width = Length.Percent(shield * 100f);
                }
            }

            // Sweep bars whose enemy died/was destroyed this frame
            foreach (var enemy in _bars.Bars.Keys)
            {
                if (enemy == null || !_state.Enemies.TryGetValue(enemy.type, out var set) || !set.Contains(enemy))
                    _toRelease.Add(enemy);
            }
            foreach (var enemy in _toRelease)
                Release(enemy);
            _toRelease.Clear();
        }

        VisualElement GetOrCreate(EnemyObject enemy)
        {
            if (_bars.Bars.TryGetValue(enemy, out var bar))
                return bar;

            if (_bars.Pool.Count > 0)
            {
                bar = _bars.Pool.Pop();
            }
            else
            {
                bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList(BarClass);
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList(FillClass);
                bar.Add(fill);
                // Drawn over the health fill; shrinks to reveal health as the shield breaks
                var shield = new VisualElement { pickingMode = PickingMode.Ignore };
                shield.AddToClassList(ShieldClass);
                bar.Add(shield);
                _container.Add(bar);
            }

            bar.style.display = DisplayStyle.Flex;
            _bars.Bars.Add(enemy, bar);
            return bar;
        }

        void Release(EnemyObject enemy)
        {
            if (!_bars.Bars.Remove(enemy, out var bar))
                return;
            bar.style.display = DisplayStyle.None;
            _bars.Pool.Push(bar);
        }
    }
}
