using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unbound.Chunks;
using Unbound.Common;
using Unbound.Corner4;
using Unbound.Utils;
using Unbound.World;

namespace Unbound.Rendering
{
    /// <summary>
    /// High-performance Unity 6 GPU-instanced grass renderer using Graphics.RenderMeshIndirect
    /// with per-chunk frustum culling, distance culling, and zero per-frame allocations.
    /// </summary>
    [ExecuteAlways]
    public sealed class GrassIndirectRenderer : MonoBehaviour
    {
        private static readonly int InstancesBufferId = Shader.PropertyToID("_UnboundGrassInstances");

        [Header("References")]
        [SerializeField] private WorldStreamer _streamer;
        [SerializeField] private Mesh _grassMesh;
        [SerializeField] private Material _grassMaterial;

        [Header("Density & Culling")]
        [SerializeField, Range(64, 8192)] private int _instancesPerChunk = 2048;
        [SerializeField, Min(20f)] private float _maxRenderDistance = 140f;
        [SerializeField] private FloatRange _scaleRange = new FloatRange(0.75f, 1.35f);

        private sealed class ChunkGrassBatch
        {
            public Bounds WorldBounds;
            public GraphicsBuffer InstanceBuffer;
            public GraphicsBuffer ArgsBuffer;
            public int InstanceCount;

            public void Dispose()
            {
                InstanceBuffer?.Release();
                InstanceBuffer = null;
                ArgsBuffer?.Release();
                ArgsBuffer = null;
                InstanceCount = 0;
            }
        }

        private readonly Dictionary<Vector2Int, ChunkGrassBatch> _batches = new(32);
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private Mesh _proceduralMesh;
        private Material _runtimeMaterial;

        public int ActiveBatchCount => _batches.Count;
        public int TotalRenderedInstances { get; private set; }

        private void OnEnable()
        {
            if (_streamer == null) _streamer = GetComponent<WorldStreamer>();
            if (_streamer == null) _streamer = SceneCache.GetFirst<WorldStreamer>();

            EnsureMeshAndMaterial();

            if (_streamer != null)
            {
                _streamer.Events.OnChunkLoaded += OnChunkLoaded;
                _streamer.Events.OnChunkUnloaded += OnChunkUnloaded;
                _streamer.Events.OnWorldSeedChanged += OnWorldReset;
            }
        }

        private void OnDisable()
        {
            if (_streamer != null)
            {
                _streamer.Events.OnChunkLoaded -= OnChunkLoaded;
                _streamer.Events.OnChunkUnloaded -= OnChunkUnloaded;
                _streamer.Events.OnWorldSeedChanged -= OnWorldReset;
            }

            ClearAllBatches();

            if (_proceduralMesh != null)
            {
                Helper.SafeDestroy(_proceduralMesh);
                _proceduralMesh = null;
            }

            if (_runtimeMaterial != null)
            {
                Helper.SafeDestroy(_runtimeMaterial);
                _runtimeMaterial = null;
            }
        }

        private void LateUpdate()
        {
            if (_batches.Count == 0) return;

            Mesh mesh = _grassMesh != null ? _grassMesh : _proceduralMesh;
            Material mat = _grassMaterial != null ? _grassMaterial : _runtimeMaterial;
            if (mesh == null || mat == null) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);
            Vector3 camPos = cam.transform.position;
            float maxDistSq = _maxRenderDistance * _maxRenderDistance;

            int rendered = 0;
            var rp = new RenderParams(mat)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                matProps = new MaterialPropertyBlock()
            };

            foreach (var kvp in _batches)
            {
                ChunkGrassBatch batch = kvp.Value;
                if (batch.InstanceCount <= 0 || batch.InstanceBuffer == null || batch.ArgsBuffer == null)
                    continue;

                Vector3 closest = batch.WorldBounds.ClosestPoint(camPos);
                if ((closest - camPos).sqrMagnitude > maxDistSq) continue;
                if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, batch.WorldBounds)) continue;

                rp.worldBounds = batch.WorldBounds;
                rp.matProps.SetBuffer(InstancesBufferId, batch.InstanceBuffer);

                Graphics.RenderMeshIndirect(rp, mesh, batch.ArgsBuffer);
                rendered += batch.InstanceCount;
            }

            TotalRenderedInstances = rendered;
        }

        private void OnChunkLoaded(ChunkRoot chunk)
        {
            if (chunk == null || chunk.Terrain == null || chunk.Terrain.terrainData == null) return;
            if (_streamer == null || _streamer.Context == null) return;

            BuildBatchForChunk(chunk);
        }

        private void OnChunkUnloaded(Vector2Int coord)
        {
            if (_batches.TryGetValue(coord, out var batch))
            {
                batch.Dispose();
                _batches.Remove(coord);
            }
        }

        private void OnWorldReset(int _) => ClearAllBatches();

        private void BuildBatchForChunk(ChunkRoot chunk)
        {
            Vector2Int coord = chunk.Coord;
            if (_batches.TryGetValue(coord, out var existing))
            {
                existing.Dispose();
                _batches.Remove(coord);
            }

            WorldSettings s = _streamer.Settings;
            TerrainData td = chunk.Terrain.terrainData;
            Vector3 origin = chunk.transform.position;

            // Scale density by biome vegetation multiplier
            BiomeProfileData bp = _streamer.Context.ManagedBiomes[(int)chunk.DominantBiome];
            int targetCount = Mathf.Clamp(Mathf.RoundToInt(_instancesPerChunk * bp.VegetationDensityMultiplier), 0, 12000);
            if (targetCount == 0) return;

            var instances = new List<Vector4>(targetCount);
            Rnd rnd = Rnd.FromChunk(coord, s.Seed, salt: 5519);

            for (int i = 0; i < targetCount; i++)
            {
                float u = rnd.NextFloat();
                float v = rnd.NextFloat();
                float hNorm = td.GetInterpolatedHeight(u, v) / Mathf.Max(1f, s.MaxHeight);

                // Keep grass above water and below alpine snowline
                if (hNorm < s.WaterLevel01 + 0.02f || hNorm > 0.72f) continue;

                float steepness = td.GetSteepness(u, v);
                if (steepness > 30f) continue;

                float wx = origin.x + u * s.ChunkSize;
                float wz = origin.z + v * s.ChunkSize;
                float wy = origin.y + hNorm * s.MaxHeight;
                float scale = _scaleRange.Next(ref rnd);

                instances.Add(new Vector4(wx, wy, wz, scale));
            }

            if (instances.Count == 0) return;

            Mesh mesh = _grassMesh != null ? _grassMesh : _proceduralMesh;
            if (mesh == null) return;

            var instanceBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, instances.Count, sizeof(float) * 4);
            instanceBuffer.SetData(instances);

            var argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
            var args = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
            args[0].indexCountPerInstance = mesh.GetIndexCount(0);
            args[0].instanceCount = (uint)instances.Count;
            args[0].startIndex = mesh.GetIndexStart(0);
            args[0].baseVertexIndex = mesh.GetBaseVertex(0);
            args[0].startInstance = 0;
            argsBuffer.SetData(args);

            _batches[coord] = new ChunkGrassBatch
            {
                WorldBounds = InternalHelper.GetChunkBounds(coord, s.ChunkSize, s.MaxHeight),
                InstanceBuffer = instanceBuffer,
                ArgsBuffer = argsBuffer,
                InstanceCount = instances.Count
            };
        }

        private void ClearAllBatches()
        {
            foreach (var kvp in _batches)
            {
                kvp.Value.Dispose();
            }
            _batches.Clear();
            TotalRenderedInstances = 0;
        }

        private void EnsureMeshAndMaterial()
        {
            if (_grassMesh == null && _proceduralMesh == null)
            {
                _proceduralMesh = CreateCrossBladeTuftMesh();
            }

            if (_grassMaterial == null && _runtimeMaterial == null)
            {
                Shader shader = Shader.Find("Unbound/GrassInstanced");
                if (shader != null)
                {
                    _runtimeMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                    _runtimeMaterial.EnableKeyword("UNBOUND_INDIRECT_INSTANCING");
                }
            }
            else if (_grassMaterial != null)
            {
                _grassMaterial.EnableKeyword("UNBOUND_INDIRECT_INSTANCING");
            }
        }

        private static Mesh CreateCrossBladeTuftMesh()
        {
            var mesh = new Mesh { name = "UnboundGrassTuft", hideFlags = HideFlags.DontSave };
            const float w = 0.28f;
            const float h = 0.65f;

            mesh.vertices = new[]
            {
                // Quad 1 (X)
                new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(0f, h, 0f),
                // Quad 2 (Z)
                new Vector3(0f, 0f, -w), new Vector3(0f, 0f, w), new Vector3(0f, h, 0f)
            };
            mesh.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up,
                Vector3.up, Vector3.up, Vector3.up
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 3, 5, 4 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
