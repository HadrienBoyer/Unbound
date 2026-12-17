using System;
using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// Draws a referenced ScriptableObject's fields directly inline inside the
    /// parent Inspector for rapid procedural world iteration.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class InlineAttribute : PropertyAttribute
    {
        public readonly bool DefaultExpanded;
        public InlineAttribute(bool defaultExpanded = false) => DefaultExpanded = defaultExpanded;
    }

#if UNITY_EDITOR
    [UnityEditor.CustomPropertyDrawer(typeof(InlineAttribute))]
    public sealed class InlineAttributeDrawer : UnityEditor.PropertyDrawer
    {
        private UnityEditor.Editor _cachedEditor;

        public override void OnGUI(Rect position, UnityEditor.SerializedProperty property, GUIContent label)
        {
            UnityEditor.EditorGUI.PropertyField(position, property, label, true);

            if (property.objectReferenceValue == null) return;

            var foldoutRect = new Rect(position.x, position.y, UnityEditor.EditorGUIUtility.labelWidth, UnityEditor.EditorGUIUtility.singleLineHeight);
            property.isExpanded = UnityEditor.EditorGUI.Foldout(foldoutRect, property.isExpanded, GUIContent.none, true);

            if (!property.isExpanded) return;

            UnityEditor.EditorGUI.indentLevel++;
            UnityEditor.Editor.CreateCachedEditor(property.objectReferenceValue, null, ref _cachedEditor);
            if (_cachedEditor != null)
            {
                UnityEditor.EditorGUILayout.BeginVertical(UnityEditor.EditorStyles.helpBox);
                _cachedEditor.OnInspectorGUI();
                UnityEditor.EditorGUILayout.EndVertical();
            }
            UnityEditor.EditorGUI.indentLevel--;
        }
    }
#endif
}
