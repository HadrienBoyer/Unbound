#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// Custom Inspector for WorldStreamer adding a prominent One-Click Setup button
    /// to generate and apply Unbound dummy data, plus quick rebuild and status diagnostics.
    /// </summary>
    [CustomEditor(typeof(WorldStreamer))]
    public sealed class WorldStreamerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var streamer = (WorldStreamer)target;

            DrawOneClickPanel(streamer);
            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }

        private static void DrawOneClickPanel(WorldStreamer streamer)
        {
            WorldSettings s = streamer.Settings;
            bool hasBiomes = s.BiomeDatabase != null;
            bool hasLayers = s.TerrainLayers != null && s.TerrainLayers.Length >= 4 && s.TerrainLayers[0] != null;
            bool hasVeg = s.VegetationRules != null && s.VegetationRules.Count > 0;
            bool hasPois = s.POICatalog != null && s.POICatalog.Count > 0;
            bool isFullyPopulated = hasBiomes && hasLayers && hasVeg && hasPois;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("UNBOUND Quick Setup", EditorStyles.boldLabel);

            if (!isFullyPopulated)
            {
                EditorGUILayout.HelpBox(
                    "Some world assets are unassigned (Biomes, Terrain Layers, Vegetation, or POIs). Click below to generate dummy data and wire everything automatically.",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.LabelField(
                    $"Ready — Biomes: OK | Layers: {s.TerrainLayers.Length} | Veg: {s.VegetationRules.Count} | POIs: {s.POICatalog.Count}",
                    EditorStyles.miniLabel);
            }

            // Primary One-Click Setup Button
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.28f, 0.78f, 0.48f, 1f);
            if (GUILayout.Button("One-Click Setup Demo World (Dummy Data)", GUILayout.Height(32f)))
            {
                UnboundDummyDataGenerator.OneClickSetupDemoWorld(forceRegenerateAssets: false);
            }
            GUI.backgroundColor = prevBg;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply Dummy Data", GUILayout.Height(22f)))
            {
                UnboundDummyDataGenerator.GenerateAndApplyDummyData(streamer, forceRegenerate: false);
            }
            if (GUILayout.Button("Rebuild World", GUILayout.Height(22f)))
            {
                streamer.RebuildWorld();
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Force Regenerate Dummy Data Assets", EditorStyles.miniButton))
            {
                UnboundDummyDataGenerator.GenerateAndApplyDummyData(streamer, forceRegenerate: true);
            }

            if (streamer.ActiveChunkCount > 0 || streamer.ActiveHorizonCount > 0)
            {
                EditorGUILayout.Space(2);
                EditorGUILayout.LabelField(
                    $"Streaming: {streamer.ActiveChunkCount} chunks | {streamer.ActiveHorizonCount} horizon LODs | {streamer.InFlightCount} in-flight",
                    EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }
    }
}
#endif
