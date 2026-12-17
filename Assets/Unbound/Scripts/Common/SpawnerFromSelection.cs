#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// Converts currently selected Prefab assets into VegetationRules directly
    /// on the active WorldStreamer for rapid biome dressing.
    /// </summary>
    public static class SpawnerFromSelection
    {
        [MenuItem("Tools/Unbound/Add Selected Prefabs to Vegetation Rules", priority = 20)]
        public static void AddSelectedPrefabsToWorld()
        {
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();
            if (streamer == null)
            {
                Debug.LogWarning("[Unbound] No WorldStreamer found in the active scene.");
                return;
            }

            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                Debug.LogWarning("[Unbound] Select one or more Prefabs in the Project or Hierarchy first.");
                return;
            }

            Undo.RecordObject(streamer, "Add Vegetation Rules from Selection");
            int added = 0;

            for (int i = 0; i < selected.Length; i++)
            {
                GameObject go = selected[i];
                if (go == null) continue;

                GameObject prefab = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                if (prefab == null && PrefabUtility.IsPartOfPrefabAsset(go)) prefab = go;
                if (prefab == null) continue;

                streamer.Settings.VegetationRules.Add(new VegetationRule
                {
                    Name = prefab.name,
                    Prefab = prefab,
                    Density = 0.08f
                });
                added++;
            }

            EditorUtility.SetDirty(streamer);
            Debug.Log($"[Unbound] Added {added} vegetation rule(s) to {streamer.name}.");
        }
    }
}
#endif
