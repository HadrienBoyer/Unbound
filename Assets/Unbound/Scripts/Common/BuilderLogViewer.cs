#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// Real-time diagnostics EditorWindow displaying per-stage chunk build timings,
    /// active/in-flight chunk counts, and TerrainDataPool reuse statistics.
    /// </summary>
    public sealed class BuilderLogViewer : EditorWindow
    {
        private readonly List<TimeLogger.Entry> _entries = new(256);
        private Vector2 _scroll;

        public static void ShowWindow()
        {
            var window = GetWindow<BuilderLogViewer>("Unbound Log Viewer");
            window.minSize = new Vector2(460f, 300f);
            window.Show();
        }

        private void OnInspectorUpdate()
        {
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            TimeLogger.Enabled = GUILayout.Toggle(TimeLogger.Enabled, "Capture Timings", EditorStyles.toolbarButton);
            if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(60f)))
            {
                TimeLogger.Clear();
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer != null)
            {
                string poolStats = streamer.Context != null
                    ? $"Pooled TerrainData: {streamer.Context.TerrainDataPool.PooledCount} (Created: {streamer.Context.TerrainDataPool.TotalCreated})"
                    : "Runtime Idle";
                EditorGUILayout.HelpBox(
                    $"Active Chunks: {streamer.ActiveChunkCount}  |  Horizon LODs: {streamer.ActiveHorizonCount}  |  In-Flight: {streamer.InFlightCount}  |  " +
                    $"Last Apply Frame: {streamer.LastApplyFrameMs:F2} ms\n{poolStats}  |  Edited Chunks: {streamer.ManualEdits.EditedChunkCount}",
                    MessageType.Info
                );
            }

            TimeLogger.CopyEntries(_entries);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                TimeLogger.Entry e = _entries[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(e.Timestamp.ToString("HH:mm:ss"), GUILayout.Width(68f));
                EditorGUILayout.LabelField(e.Stage, EditorStyles.boldLabel, GUILayout.Width(110f));
                EditorGUILayout.LabelField(e.Detail, GUILayout.ExpandWidth(true));
                EditorGUILayout.LabelField($"{e.DurationMs:F2} ms", GUILayout.Width(72f));
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
