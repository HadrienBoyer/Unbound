#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unbound.Common;

namespace Unbound.World
{
    /// <summary>
    /// Enables live endless world streaming in the Unity Editor Scene View so designers
    /// can fly around, sculpt terrain by hand, and place POIs without entering Play Mode.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(WorldStreamer))]
    public sealed class WorldStreamerInEditor : MonoBehaviour
    {
        [SerializeField] private bool _streamInEditor = true;
        [SerializeField] private bool _followSceneViewCamera = true;

        private WorldStreamer _streamer;

        public bool StreamInEditor
        {
            get => _streamInEditor;
            set
            {
                _streamInEditor = value;
                if (!_streamInEditor && !Application.isPlaying && _streamer != null)
                {
                    _streamer.ShutdownRuntime();
                }
            }
        }

        private void OnEnable()
        {
            _streamer = GetComponent<WorldStreamer>();
            EditorFramePump.OnEditorTick += OnEditorTick;
        }

        private void OnDisable()
        {
            EditorFramePump.OnEditorTick -= OnEditorTick;
            if (!Application.isPlaying && _streamer != null)
            {
                _streamer.ShutdownRuntime();
            }
        }

        private void OnEditorTick()
        {
            if (Application.isPlaying || !_streamInEditor || _streamer == null) return;

            Vector3 focusPos = transform.position;
            if (_followSceneViewCamera && SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null)
            {
                focusPos = SceneView.lastActiveSceneView.camera.transform.position;
            }
            else if (_streamer.Target != null)
            {
                focusPos = _streamer.Target.position;
            }

            _streamer.TickStreaming(focusPos);
        }
    }
}
#endif
