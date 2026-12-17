#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unbound.POI;
using Unbound.Rendering;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// GameObject/Unbound creation menu for one-click WorldStreamer, POI, and POIArea setup.
    /// </summary>
    public static class UnboundCreateMenu
    {
        [MenuItem("GameObject/Unbound/World Streamer", false, 10)]
        public static void CreateWorldStreamer(MenuCommand command)
        {
            var go = new GameObject("Unbound World");
            go.AddComponent<WorldStreamer>();
            go.AddComponent<WorldStreamerInEditor>();
            go.AddComponent<GrassIndirectRenderer>();
            go.AddComponent<WaterSystem>();
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Unbound World Streamer");
            Selection.activeObject = go;
        }

        [MenuItem("GameObject/Unbound/Hand-Placed POI", false, 11)]
        public static void CreatePOI(MenuCommand command)
        {
            var go = new GameObject("Unbound POI");
            go.AddComponent<POI.POI>();
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Unbound POI");
            Selection.activeObject = go;
        }

        [MenuItem("GameObject/Unbound/POI Area", false, 12)]
        public static void CreatePOIArea(MenuCommand command)
        {
            var go = new GameObject("Unbound POI Area");
            go.AddComponent<POIArea>();
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Unbound POI Area");
            Selection.activeObject = go;
        }
    }
}
#endif
