#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;
using Unbound.Chunks;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// SceneView Overlay displaying live Unbound chunk coordinates, dominant Corner4
    /// biome, manual-edit status, and quick edit-save actions.
    /// </summary>
    [Overlay(typeof(SceneView), "Unbound Chunk Info", defaultDisplay = false)]
    public sealed class ChunkInfoOverlay : Overlay
    {
        private Label _infoLabel;

        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement();
            root.style.paddingLeft = 6;
            root.style.paddingRight = 6;
            root.style.paddingTop = 4;
            root.style.paddingBottom = 4;
            root.style.minWidth = 210;

            _infoLabel = new Label("Waiting for WorldStreamer...");
            root.Add(_infoLabel);

            var saveBtn = new Button(() => EditorMenu.SaveAllManualEdits()) { text = "Save Hand Edits" };
            saveBtn.style.marginTop = 4;
            root.Add(saveBtn);

            var rebuildBtn = new Button(() => EditorMenu.RebuildActiveWorld()) { text = "Rebuild World" };
            rebuildBtn.style.marginTop = 2;
            root.Add(rebuildBtn);

            EditorApplication.update -= RefreshLabel;
            EditorApplication.update += RefreshLabel;
            return root;
        }

        public override void OnWillBeDestroyed()
        {
            EditorApplication.update -= RefreshLabel;
        }

        private void RefreshLabel()
        {
            if (_infoLabel == null) return;

            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null)
            {
                _infoLabel.text = "No WorldStreamer in scene";
                return;
            }

            Vector3 camPos = SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null
                ? SceneView.lastActiveSceneView.camera.transform.position
                : Vector3.zero;

            Vector2Int coord = Helper.GetChunkCoord(camPos, streamer.Settings.ChunkSize);
            string biome = "Unloaded";
            string edited = "No";

            if (streamer.TryGetChunk(coord, out ChunkRoot chunk) && chunk != null)
            {
                biome = chunk.DominantBiome.ToString();
                edited = chunk.HasManualEdits ? "Yes" : "No";
            }

            _infoLabel.text =
                $"Chunk: ({coord.x}, {coord.y})\n" +
                $"Biome: {biome}  |  Hand-Edited: {edited}\n" +
                $"Loaded: {streamer.ActiveChunkCount}  |  Building: {streamer.InFlightCount}";
        }
    }
}
#endif
