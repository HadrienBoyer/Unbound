#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Unbound.Rendering
{
    [CustomEditor(typeof(VolumetricFogFeature))]
    public sealed class VolumetricFogFeatureEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var feature = (VolumetricFogFeature)target;
            EditorGUILayout.Space(6);

            if (feature.FogShader == null)
            {
                EditorGUILayout.HelpBox("Assign the 'Unbound/VolumetricFog' shader to enable Render Graph fog.", MessageType.Warning);
                if (GUILayout.Button("Auto-Find Unbound/VolumetricFog Shader"))
                {
                    Shader found = Shader.Find("Unbound/VolumetricFog");
                    if (found != null)
                    {
                        Undo.RecordObject(feature, "Assign Unbound VolumetricFog Shader");
                        feature.FogShader = found;
                        EditorUtility.SetDirty(feature);
                    }
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Unity 6 URP Render Graph active. Control fog parameters via a Volume with 'Unbound/Volumetric Fog'.", MessageType.Info);
            }
        }
    }
}
#endif
