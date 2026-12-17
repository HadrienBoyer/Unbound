using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unbound.Common;
using Unbound.Corner4;

namespace Unbound.World
{
    /// <summary>
    /// Endless URP water & Corner4 river-valley system. Maintains a grid-snapped
    /// ocean/lake surface at WaterLevel01 * MaxHeight and exposes fast underwater queries.
    /// </summary>
    [ExecuteAlways]
    public sealed class WaterSystem : MonoBehaviour
    {
        [SerializeField] private WorldStreamer _streamer;
        [SerializeField] private Material _waterMaterial;
        [SerializeField, Min(128f)] private float _surfaceRadius = 1200f;
        [SerializeField, Range(8, 64)] private int _gridSubdivisions = 24;
        [SerializeField, Min(1f)] private float _snapStep = 16f;

        private GameObject _waterPlaneObject;
        private Mesh _waterMesh;
        private Material _runtimeMaterial;

        public float WaterHeight => _streamer != null
            ? _streamer.Settings.WaterLevel01 * _streamer.Settings.MaxHeight
            : 25f;

        private void OnEnable()
        {
            SceneCache.Register(this);
            if (_streamer == null) _streamer = GetComponent<WorldStreamer>();
            if (_streamer == null) _streamer = SceneCache.GetFirst<WorldStreamer>();
            EnsureWaterSurface();
        }

        private void OnDisable()
        {
            SceneCache.Unregister(this);

            if (_waterPlaneObject != null)
            {
                Helper.SafeDestroy(_waterPlaneObject);
                _waterPlaneObject = null;
            }

            if (_waterMesh != null)
            {
                Helper.SafeDestroy(_waterMesh);
                _waterMesh = null;
            }

            if (_runtimeMaterial != null)
            {
                Helper.SafeDestroy(_runtimeMaterial);
                _runtimeMaterial = null;
            }
        }

        private void LateUpdate()
        {
            if (_waterPlaneObject == null) EnsureWaterSurface();
            if (_waterPlaneObject == null) return;

            Vector3 focus = transform.position;
            if (_streamer != null && _streamer.Target != null)
            {
                focus = _streamer.Target.position;
            }
            else if (Camera.main != null)
            {
                focus = Camera.main.transform.position;
            }

            // Snap XZ to a coarse grid so vertices stay world-locked without shimmering
            float sx = Mathf.Floor(focus.x / _snapStep) * _snapStep;
            float sz = Mathf.Floor(focus.z / _snapStep) * _snapStep;
            _waterPlaneObject.transform.position = new Vector3(sx, WaterHeight, sz);
        }

        /// <summary>Returns true if worldPosition is submerged below the global water plane.</summary>
        public bool IsUnderwater(Vector3 worldPosition) => worldPosition.y < WaterHeight;

        /// <summary>
        /// Evaluates a Corner4 river-valley flow hint [0..1] indicating proximity to a
        /// natural basin/coastline drainage channel.
        /// </summary>
        public float SampleDrainageChannel01(float worldX, float worldZ)
        {
            if (_streamer == null || _streamer.Context == null) return 0f;
            Corner4Sample s = Corner4Evaluator.Sample(_streamer.Context.Corner4, worldX, worldZ);
            float water = _streamer.Settings.WaterLevel01;
            return 1f - Mathf.Clamp01((s.BaseElevation - water) / 0.12f);
        }

        private void EnsureWaterSurface()
        {
            if (_waterMaterial == null && _runtimeMaterial == null)
            {
                Shader shader = Shader.Find("Unbound/Water");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null)
                {
                    _runtimeMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                }
            }

            if (_waterMesh == null)
            {
                _waterMesh = BuildSubdividedPlane(_surfaceRadius * 2f, _gridSubdivisions);
            }

            if (_waterPlaneObject == null)
            {
                _waterPlaneObject = new GameObject("UnboundWaterSurface");
                _waterPlaneObject.hideFlags = HideFlags.DontSave;
                _waterPlaneObject.transform.SetParent(transform, false);

                MeshFilter mf = _waterPlaneObject.AddComponent<MeshFilter>();
                mf.sharedMesh = _waterMesh;

                MeshRenderer mr = _waterPlaneObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _waterMaterial != null ? _waterMaterial : _runtimeMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private static Mesh BuildSubdividedPlane(float size, int subdivisions)
        {
            int res = subdivisions + 1;
            var verts = new Vector3[res * res];
            var uvs = new Vector2[res * res];
            var normals = new Vector3[res * res];
            var tris = new int[subdivisions * subdivisions * 6];

            float half = size * 0.5f;
            float step = size / subdivisions;

            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i = z * res + x;
                    verts[i] = new Vector3(-half + x * step, 0f, -half + z * step);
                    uvs[i] = new Vector2(x / (float)subdivisions, z / (float)subdivisions);
                    normals[i] = Vector3.up;
                }
            }

            int t = 0;
            for (int z = 0; z < subdivisions; z++)
            {
                for (int x = 0; x < subdivisions; x++)
                {
                    int i00 = z * res + x;
                    int i10 = i00 + 1;
                    int i01 = i00 + res;
                    int i11 = i01 + 1;

                    tris[t++] = i00; tris[t++] = i01; tris[t++] = i10;
                    tris[t++] = i10; tris[t++] = i01; tris[t++] = i11;
                }
            }

            var mesh = new Mesh { name = "UnboundWaterPlane", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
