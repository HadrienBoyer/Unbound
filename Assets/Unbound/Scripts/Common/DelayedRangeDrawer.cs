#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// PropertyDrawer for [DelayedRange] that defers committing float/int changes
    /// until mouse-up or keyboard confirmation, keeping scene previews responsive.
    /// </summary>
    [CustomPropertyDrawer(typeof(DelayedRangeAttribute))]
    public sealed class DelayedRangeDrawer : PropertyDrawer
    {
        private bool _isDragging;
        private float _pendingFloat;
        private int _pendingInt;
        private string _activeControlPath;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var range = (DelayedRangeAttribute)attribute;
            string path = property.propertyPath;

            if (property.propertyType == SerializedPropertyType.Float)
            {
                float current = (_isDragging && _activeControlPath == path) ? _pendingFloat : property.floatValue;
                EditorGUI.BeginChangeCheck();
                float next = EditorGUI.Slider(position, label, current, range.Min, range.Max);
                if (EditorGUI.EndChangeCheck())
                {
                    if (Event.current.type == EventType.MouseDrag || GUIUtility.hotControl != 0)
                    {
                        _isDragging = true;
                        _activeControlPath = path;
                        _pendingFloat = next;
                    }
                    else
                    {
                        property.floatValue = next;
                    }
                }

                if (_isDragging && _activeControlPath == path && Event.current.type == EventType.MouseUp)
                {
                    property.floatValue = _pendingFloat;
                    _isDragging = false;
                    _activeControlPath = null;
                }
            }
            else if (property.propertyType == SerializedPropertyType.Integer)
            {
                int current = (_isDragging && _activeControlPath == path) ? _pendingInt : property.intValue;
                EditorGUI.BeginChangeCheck();
                int next = EditorGUI.IntSlider(position, label, current, Mathf.RoundToInt(range.Min), Mathf.RoundToInt(range.Max));
                if (EditorGUI.EndChangeCheck())
                {
                    if (Event.current.type == EventType.MouseDrag || GUIUtility.hotControl != 0)
                    {
                        _isDragging = true;
                        _activeControlPath = path;
                        _pendingInt = next;
                    }
                    else
                    {
                        property.intValue = next;
                    }
                }

                if (_isDragging && _activeControlPath == path && Event.current.type == EventType.MouseUp)
                {
                    property.intValue = _pendingInt;
                    _isDragging = false;
                    _activeControlPath = null;
                }
            }
            else
            {
                EditorGUI.LabelField(position, label.text, "Use [DelayedRange] with float or int.");
            }
        }
    }
}
#endif
