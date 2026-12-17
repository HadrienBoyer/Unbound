using UnityEngine;
using Unbound.Common;
using Unbound.World;

namespace Unbound.Demo
{
    /// <summary>
    /// Drop onto an empty GameObject in any URP scene to spin up a live endless
    /// UNBOUND world with a free-flying camera and GrassInteractor.
    /// </summary>
    public sealed class UnboundDemoBootstrap : MonoBehaviour
    {
        [SerializeField] private int _seed = 2026;
        [SerializeField, Range(1, 6)] private int _viewRadius = 3;
        [SerializeField] private float _flySpeed = 45f;

        private WorldStreamer _streamer;
        private Transform _cameraTransform;

        private void Start()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Unbound Demo Camera");
                cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
            }

            _cameraTransform = cam.transform;
            _cameraTransform.position = new Vector3(0f, 80f, 0f);
            _cameraTransform.rotation = Quaternion.Euler(20f, 0f, 0f);

            if (cam.GetComponent<GrassInteractor>() == null)
            {
                cam.gameObject.AddComponent<GrassInteractor>();
            }

            _streamer = SceneCache.GetFirst<WorldStreamer>();
            if (_streamer == null)
            {
                var worldGo = new GameObject("Unbound World");
                _streamer = worldGo.AddComponent<WorldStreamer>();
                _streamer.Settings.Seed = _seed;
                _streamer.ViewRadiusChunks = _viewRadius;
                _streamer.Target = _cameraTransform;
                _streamer.InitializeRuntime();
            }
        }

        private void Update()
        {
            if (_cameraTransform == null) return;

            float boost = Input.GetKey(KeyCode.LeftShift) ? 2.5f : 1f;
            float speed = _flySpeed * boost * Time.deltaTime;

            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += _cameraTransform.forward;
            if (Input.GetKey(KeyCode.S)) move -= _cameraTransform.forward;
            if (Input.GetKey(KeyCode.D)) move += _cameraTransform.right;
            if (Input.GetKey(KeyCode.A)) move -= _cameraTransform.right;
            if (Input.GetKey(KeyCode.E)) move += Vector3.up;
            if (Input.GetKey(KeyCode.Q)) move -= Vector3.up;

            _cameraTransform.position += move * speed;
        }
    }
}
