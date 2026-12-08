using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Rendering.Editor
{
    /// <summary>
    /// Inspector for ToonPaletteData. Draws the default fields, then an 8x8 grid of palette
    /// swatches (same layout as the palette: index 0 top-left) for editing detailEntries.
    /// Click selects a cell, Ctrl/Shift-click toggles cells; the selection is edited together.
    /// Each cell shows its scale level and one square per detail texture it allows.
    /// Selection is editor state only; all edits go through SerializedProperty (undo-safe).
    /// </summary>
    [CustomEditor(typeof(ToonPaletteData))]
    public class ToonPaletteDataEditor : UnityEditor.Editor
    {
        private const int GridSize = 8;
        private const int CellCount = GridSize * GridSize;
        private const float CellPx = 30f;
        private const string EntriesName = "detailEntries";
        private static readonly string[] TextureFields = { "texture0", "texture1", "texture2", "texture3", "texture4" };
        private const string ScaleField = "scaleLevel";

        private readonly HashSet<int> _selected = new HashSet<int>();
        private SerializedProperty _colors, _entries, _textures, _scaleMin, _scaleMax;
        private GUIStyle _levelStyle;

        private void OnEnable()
        {
            _colors = serializedObject.FindProperty("colors");
            _entries = serializedObject.FindProperty(EntriesName);
            _textures = serializedObject.FindProperty("detailTextures");
            _scaleMin = serializedObject.FindProperty("detailScaleMin");
            _scaleMax = serializedObject.FindProperty("detailScaleMax");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, EntriesName);

            if (_entries.arraySize != CellCount) _entries.arraySize = CellCount;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Detail Entries", EditorStyles.boldLabel);
            DrawGrid();
            DrawSelectionButtons();
            DrawSelectionEditor();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            if (GUILayout.Button("Bake")) ToonPaletteBaker.Bake((ToonPaletteData)target);
        }

        private void DrawGrid()
        {
            _levelStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(2, 0, 0, 0) };

            Rect area = GUILayoutUtility.GetRect(CellPx * GridSize, CellPx * GridSize, GUILayout.ExpandWidth(false));
            Event e = Event.current;
            int texCount = Mathf.Min(_textures.arraySize, ToonPaletteBaker.MaxDetailTextures);

            for (int i = 0; i < CellCount; i++)
            {
                var r = new Rect(area.x + (i % GridSize) * CellPx, area.y + (i / GridSize) * CellPx, CellPx - 2f, CellPx - 2f);

                if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
                {
                    if (e.control || e.command || e.shift)
                    {
                        if (!_selected.Remove(i)) _selected.Add(i);
                    }
                    else
                    {
                        _selected.Clear();
                        _selected.Add(i);
                    }
                    GUI.FocusControl(null);
                    e.Use();
                    Repaint();
                }

                if (e.type != EventType.Repaint) continue;

                Color c = i < _colors.arraySize ? _colors.GetArrayElementAtIndex(i).colorValue : Color.black;
                c.a = 1f;
                EditorGUI.DrawRect(r, c);

                Color ink = c.grayscale > 0.5f ? Color.black : Color.white;
                SerializedProperty entry = _entries.GetArrayElementAtIndex(i);

                _levelStyle.normal.textColor = ink;
                GUI.Label(r, entry.FindPropertyRelative(ScaleField).intValue.ToString(), _levelStyle);

                // One small square per texture slot: filled = allowed, faint = slot exists but off.
                for (int t = 0; t < texCount; t++)
                {
                    var sq = new Rect(r.x + 2f + t * 5f, r.yMax - 6f, 4f, 4f);
                    bool on = entry.FindPropertyRelative(TextureFields[t]).boolValue;
                    EditorGUI.DrawRect(sq, on ? ink : new Color(ink.r, ink.g, ink.b, 0.2f));
                }

                if (_selected.Contains(i)) DrawOutline(r, new Color(1f, 0.6f, 0f));
            }
        }

        private void DrawSelectionButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Select All", GUILayout.Width(90f)))
                    for (int i = 0; i < CellCount; i++) _selected.Add(i);
                if (GUILayout.Button("Clear", GUILayout.Width(90f))) _selected.Clear();
                GUILayout.FlexibleSpace();
            }
        }

        private void DrawSelectionEditor()
        {
            if (_selected.Count == 0)
            {
                EditorGUILayout.HelpBox("Click a cell to edit its detail. Ctrl/Shift-click to edit several at once.", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField(_selected.Count == 1 ? $"Entry {_selected.First()}" : $"{_selected.Count} entries", EditorStyles.miniBoldLabel);

            int texCount = _textures.arraySize;
            for (int t = 0; t < TextureFields.Length; t++)
            {
                string label;
                if (t >= texCount) label = $"Texture {t} (none)";
                else
                {
                    Object tex = _textures.GetArrayElementAtIndex(t).objectReferenceValue;
                    label = tex != null ? $"{t}: {tex.name}" : $"Texture {t} (empty)";
                }

                using (new EditorGUI.DisabledScope(t >= texCount))
                {
                    bool value = SelectedBool(TextureFields[t], out bool mixed);
                    EditorGUI.showMixedValue = mixed;
                    EditorGUI.BeginChangeCheck();
                    value = EditorGUILayout.Toggle(label, value);
                    if (EditorGUI.EndChangeCheck())
                        foreach (int i in _selected) Entry(i, TextureFields[t]).boolValue = value;
                    EditorGUI.showMixedValue = false;
                }
            }

            int level = SelectedInt(ScaleField, out bool levelMixed);
            EditorGUI.showMixedValue = levelMixed;
            EditorGUI.BeginChangeCheck();
            level = EditorGUILayout.IntSlider("Scale Level", level, 0, ToonPaletteBaker.DetailScaleLevels - 1);
            if (EditorGUI.EndChangeCheck())
            {
                foreach (int i in _selected) Entry(i, ScaleField).intValue = level;
                levelMixed = false;
            }
            EditorGUI.showMixedValue = false;

            string size = levelMixed ? "(mixed)" :
                $"{ToonPaletteBaker.DetailCellSize(_scaleMin.floatValue, _scaleMax.floatValue, level):0.###} world units";
            EditorGUILayout.LabelField("Cell Size", size);
        }

        private SerializedProperty Entry(int index, string field) =>
            _entries.GetArrayElementAtIndex(index).FindPropertyRelative(field);

        private bool SelectedBool(string field, out bool mixed)
        {
            bool first = Entry(_selected.First(), field).boolValue;
            mixed = _selected.Any(i => Entry(i, field).boolValue != first);
            return first;
        }

        private int SelectedInt(string field, out bool mixed)
        {
            int first = Entry(_selected.First(), field).intValue;
            mixed = _selected.Any(i => Entry(i, field).intValue != first);
            return first;
        }

        private static void DrawOutline(Rect r, Color c)
        {
            const float w = 2f;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }
    }
}
