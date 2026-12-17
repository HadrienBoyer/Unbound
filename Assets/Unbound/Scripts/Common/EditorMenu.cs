#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using Unbound.Build;
using Unbound.Corner4;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// Top-level Tools/Unbound menu actions for rebuilding worlds, saving manual edits,
    /// and opening diagnostic tools.
    /// </summary>
    public static class EditorMenu
    {
        [MenuItem("Tools/Unbound/Setup Demo World", priority = 1)]
        public static void SetupDemoWorld()
        {
            UnboundDummyDataGenerator.OneClickSetupDemoWorld(forceRegenerateAssets: false);
        }

        [MenuItem("Tools/Unbound/Generate & Apply Dummy Data", priority = 2)]
        public static void GenerateAndApplyDummyData()
        {
            UnboundDummyDataGenerator.GenerateAndApplyDummyData(forceRegenerate: false);
        }

        [MenuItem("Tools/Unbound/Force Regenerate Dummy Data", priority = 3)]
        public static void ForceRegenerateDummyData()
        {
            UnboundDummyDataGenerator.GenerateAndApplyDummyData(forceRegenerate: true);
        }

        [MenuItem("Tools/Unbound/Rebuild Active World", priority = 10)]
        public static void RebuildActiveWorld()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null)
            {
                Debug.LogWarning("[Unbound] No WorldStreamer found in the active scene.");
                return;
            }

            streamer.RebuildWorld();
            Debug.Log("[Unbound] World rebuild triggered (manual edits preserved).");
        }

        [MenuItem("Tools/Unbound/Save All Hand-Sculpted Edits", priority = 11)]
        public static void SaveAllManualEdits()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null) return;

            int saved = streamer.SaveAllManualEdits();
            EditorUtility.SetDirty(streamer);
            Debug.Log($"[Unbound] Saved {saved} manual terrain height samples across {streamer.ManualEdits.EditedChunkCount} chunks.");
        }

        [MenuItem("Tools/Unbound/Clear All Manual Edits", priority = 12)]
        public static void ClearAllManualEdits()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null) return;

            if (EditorUtility.DisplayDialog("Clear Manual Edits", "Remove all hand-sculpted terrain deltas stored in this WorldStreamer?", "Clear", "Cancel"))
            {
                streamer.ManualEdits.ClearAll();
                streamer.RebuildWorld();
                EditorUtility.SetDirty(streamer);
            }
        }

        [MenuItem("Tools/Unbound/Export Manual Edits (Binary .ubedit)", priority = 15)]
        public static void ExportManualEditsBinary()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null) return;

            string path = EditorUtility.SaveFilePanel("Export Unbound Manual Edits (Binary)", "", $"world_{streamer.Settings.Seed}_edits", "ubedit");
            if (string.IsNullOrEmpty(path)) return;

            streamer.SaveManualEditsToDisk(binary: true, customPath: path);
            Debug.Log($"[Unbound] Exported binary manual edits to {path}");
        }

        [MenuItem("Tools/Unbound/Export Manual Edits (JSON)", priority = 16)]
        public static void ExportManualEditsJson()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null) return;

            string path = EditorUtility.SaveFilePanel("Export Unbound Manual Edits (JSON)", "", $"world_{streamer.Settings.Seed}_edits", "json");
            if (string.IsNullOrEmpty(path)) return;

            streamer.SaveManualEditsToDisk(binary: false, customPath: path);
            Debug.Log($"[Unbound] Exported JSON manual edits to {path}");
        }

        [MenuItem("Tools/Unbound/Import Manual Edits (Binary or JSON)", priority = 17)]
        public static void ImportManualEdits()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null) return;

            string path = EditorUtility.OpenFilePanel("Import Unbound Manual Edits", "", "ubedit,json");
            if (string.IsNullOrEmpty(path)) return;

            bool isBinary = path.EndsWith(".ubedit", System.StringComparison.OrdinalIgnoreCase);
            if (streamer.LoadManualEditsFromDisk(isBinary, path))
            {
                EditorUtility.SetDirty(streamer);
                Debug.Log($"[Unbound] Imported manual edits from {path}");
            }
            else
            {
                Debug.LogWarning($"[Unbound] Failed to import manual edits from {path}");
            }
        }

        [MenuItem("Tools/Unbound/Open Builder Log Viewer", priority = 30)]
        public static void OpenBuilderLogViewer()
        {
            BuilderLogViewer.ShowWindow();
        }

        [MenuItem("Tools/Unbound/Generate Default Biome Assets", priority = 40)]
        public static void GenerateDefaultBiomeAssets()
        {
            const string folder = "Assets/Unbound/Content/Biomes";
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var profiles = BiomeDatabase.CreateDefaultPresetInstances();
            for (int i = 0; i < profiles.Count; i++)
            {
                string assetPath = $"{folder}/{profiles[i].name}.asset";
                AssetDatabase.CreateAsset(profiles[i], assetPath);
            }

            var db = ScriptableObject.CreateInstance<BiomeDatabase>();
            db.SetProfiles(profiles);
            string dbPath = $"{folder}/DefaultBiomeDatabase.asset";
            AssetDatabase.CreateAsset(db, dbPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer != null)
            {
                Undo.RecordObject(streamer, "Assign Default BiomeDatabase");
                streamer.Settings.BiomeDatabase = db;
                EditorUtility.SetDirty(streamer);
            }

            Debug.Log($"[Unbound] Generated {profiles.Count} BiomeProfile assets and DefaultBiomeDatabase in {folder}.");
        }
    }
}
#endif
