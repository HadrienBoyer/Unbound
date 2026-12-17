using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using Unbound.Build;
using Unbound.Common;
using Unbound.Corner4;
using Unbound.Utils;
using Unbound.World;

#if UNBOUND_BURST
using Unity.Burst;
#endif

namespace Unbound.Chunks
{
    /// <summary>
    /// Burst-compiled IJobParallelFor generating low-resolution far-horizon mesh vertices
    /// and biome-driven vertex colors matching the exact Terrain heightmap surface.
    /// </summary>
#if UNBOUND_BURST
    [BurstCompile(FloatPrecision = FloatPrecision.Standard, FloatMode = FloatMode.Fast)]
#endif
    public struct HorizonMeshBurstJob : IJobParallelFor
    {
        public int GridResolution; // vertices per side (e.g. 17)
        public float OriginX;
        public float OriginZ;
        public float ChunkSize;
        public float MaxHeight;
        public float MacroCellSize;
        public float DetailFrequency;
        public float DetailAmplitude;
        public int NoiseOctaves;
        public int Seed;

        [Unity.Collections.ReadOnly] public NativeArray<BiomeProfileData> Biomes;
        [WriteOnly] public NativeArray<Vector3> OutVertices;
        [WriteOnly] public NativeArray<Color32> OutColors;

        public void Execute(int index)
        {
            int x = index % GridResolution;
            int z = index / GridResolution;
            float step = ChunkSize / (GridResolution - 1);
            float lx = x * step;
            float lz = z * step;
            float wx = OriginX + lx;
            float wz = OriginZ + lz;

            HeightmapBurstJob.EvaluateTerrainSample(
                wx, wz,
                MacroCellSize, DetailFrequency, DetailAmplitude, NoiseOctaves, Seed,
                Biomes,
                out float h01, out _, out byte biomeId);

            // Estimate finite-difference slope for cliff tinting
            float eps = step * 0.5f;
            HeightmapBurstJob.EvaluateTerrainSample(
                wx + eps, wz, MacroCellSize, DetailFrequency, DetailAmplitude, NoiseOctaves, Seed,
                Biomes, out float hR, out _, out _);
            HeightmapBurstJob.EvaluateTerrainSample(
                wx, wz + eps, MacroCellSize, DetailFrequency, DetailAmplitude, NoiseOctaves, Seed,
                Biomes, out float hU, out _, out _);

            float dx = (hR - h01) * MaxHeight / eps;
            float dz = (hU - h01) * MaxHeight / eps;
            float slope = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) * 0.85f);

            BiomeProfileData bp = Biomes.Length > biomeId ? Biomes[biomeId] : default;
            Color col = Color.Lerp(bp.GroundTint, bp.CliffTint, Mathf.SmoothStep(0.28f, 0.72f, slope));
            col = Color.Lerp(col, bp.PeakTint, Mathf.SmoothStep(0.62f, 0.84f, h01));

            OutVertices[index] = new Vector3(lx, h01 * MaxHeight, lz);
            OutColors[index] = col;
        }
    }

    /// <summary>
    /// Manages pooled far-horizon LOD mesh impostors beyond the active Unity Terrain
    /// view radius, eliminating horizon pop-in with skirted low-poly meshes.
    /// </summary>
    public sealed class HorizonImpostorManager
    {
        private const int GridRes = 17;
        private const float SkirtDrop = 14f;

        private readonly Transform _parent;
        private readonly Material _impostorMaterial;
        private readonly Dictionary<Vector2Int, GameObject> _active = new(128);
        private readonly Stack<GameObject> _pool = new(64);
        private readonly int[] _sharedTriangles;

        public int ActiveCount => _active.Count;

        public HorizonImpostorManager(Transform parent, Material impostorMaterial)
        {
            _parent = parent;
            _impostorMaterial = impostorMaterial;
            if (_impostorMaterial == null)
            {
                Shader shader = Shader.Find("Unbound/HorizonImpostor");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null) _impostorMaterial = new Material(shader);
            }

            _sharedTriangles = BuildSharedIndexBuffer(GridRes);
        }

        public bool Contains(Vector2Int coord) => _active.ContainsKey(coord);

        public void ShowImpostor(WorldContext context, Vector2Int coord)
        {
            if (_active.ContainsKey(coord) || context == null) return;

            WorldSettings s = context.Settings;
            Vector3 origin = InternalHelper.ChunkToWorldOrigin(coord, s.ChunkSize);

            int gridVertCount = GridRes * GridRes;
            var verts = new NativeArray<Vector3>(gridVertCount, Allocator.TempJob);
            var cols = new NativeArray<Color32>(gridVertCount, Allocator.TempJob);

            var job = new HorizonMeshBurstJob
            {
                GridResolution = GridRes,
                OriginX = origin.x,
                OriginZ = origin.z,
                ChunkSize = s.ChunkSize,
                MaxHeight = s.MaxHeight,
                MacroCellSize = s.MacroCellSize,
                DetailFrequency = s.DetailFrequency,
                DetailAmplitude = s.DetailAmplitude,
                NoiseOctaves = Mathf.Min(3, s.NoiseOctaves),
                Seed = s.Seed,
                Biomes = context.NativeBiomes,
                OutVertices = verts,
                OutColors = cols
            };
            job.Schedule(gridVertCount, 32).Complete();

            // Copy grid + edge skirt vertices (4 * GridRes skirt vertices prevent cracks at seams)
            int skirtCount = GridRes * 4;
            int totalVerts = gridVertCount + skirtCount;
            Vector3[] meshVerts = ArrayPool<Vector3>.Rent(totalVerts);
            Color32[] meshCols = ArrayPool<Color32>.Rent(totalVerts);

            verts.CopyTo(meshVerts.AsSpan(0, gridVertCount));
            cols.CopyTo(meshCols.AsSpan(0, gridVertCount));
            verts.Dispose();
            cols.Dispose();

            int sv = gridVertCount;
            // Bottom edge (z = 0)
            for (int x = 0; x < GridRes; x++)
            {
                int src = x;
                meshVerts[sv] = meshVerts[src] + new Vector3(0f, -SkirtDrop, 0f);
                meshCols[sv] = meshCols[src];
                sv++;
            }
            // Top edge (z = GridRes - 1)
            for (int x = 0; x < GridRes; x++)
            {
                int src = (GridRes - 1) * GridRes + x;
                meshVerts[sv] = meshVerts[src] + new Vector3(0f, -SkirtDrop, 0f);
                meshCols[sv] = meshCols[src];
                sv++;
            }
            // Left edge (x = 0)
            for (int z = 0; z < GridRes; z++)
            {
                int src = z * GridRes;
                meshVerts[sv] = meshVerts[src] + new Vector3(0f, -SkirtDrop, 0f);
                meshCols[sv] = meshCols[src];
                sv++;
            }
            // Right edge (x = GridRes - 1)
            for (int z = 0; z < GridRes; z++)
            {
                int src = z * GridRes + (GridRes - 1);
                meshVerts[sv] = meshVerts[src] + new Vector3(0f, -SkirtDrop, 0f);
                meshCols[sv] = meshCols[src];
                sv++;
            }

            GameObject go = RentObject(coord, origin);
            MeshFilter mf = go.GetComponent<MeshFilter>();
            Mesh mesh = mf.sharedMesh;
            if (mesh == null)
            {
                mesh = new Mesh { name = "UnboundHorizonMesh", hideFlags = HideFlags.DontSave };
                mf.sharedMesh = mesh;
            }

            mesh.Clear();
            mesh.SetVertices(meshVerts, 0, totalVerts);
            mesh.SetColors(meshCols, 0, totalVerts);
            mesh.SetTriangles(_sharedTriangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            ArrayPool<Vector3>.Return(meshVerts);
            ArrayPool<Color32>.Return(meshCols);

            _active[coord] = go;
        }

        public void HideImpostor(Vector2Int coord)
        {
            if (!_active.TryGetValue(coord, out GameObject go)) return;
            _active.Remove(coord);

            if (go != null)
            {
                go.SetActive(false);
                _pool.Push(go);
            }
        }

        public void HideOutsideOrInside(Vector2Int center, int innerTerrainRadius, int outerHorizonRadius)
        {
            int innerSq = innerTerrainRadius * innerTerrainRadius + 1;
            int outerSq = (outerHorizonRadius + 1) * (outerHorizonRadius + 1) + 2;

            var toRemove = new List<Vector2Int>(16);
            foreach (var kvp in _active)
            {
                Vector2Int d = kvp.Key - center;
                int distSq = d.x * d.x + d.y * d.y;
                if (distSq <= innerSq || distSq > outerSq)
                {
                    toRemove.Add(kvp.Key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                HideImpostor(toRemove[i]);
            }
        }

        public void ClearAll()
        {
            foreach (var kvp in _active)
            {
                DestroyImpostorObject(kvp.Value);
            }
            _active.Clear();

            while (_pool.Count > 0)
            {
                DestroyImpostorObject(_pool.Pop());
            }
        }

        private GameObject RentObject(Vector2Int coord, Vector3 origin)
        {
            GameObject go = null;
            while (_pool.Count > 0 && go == null)
            {
                go = _pool.Pop();
            }

            if (go == null)
            {
                go = new GameObject($"Horizon_{coord.x}_{coord.y}");
                if (_parent != null) go.transform.SetParent(_parent, false);
                go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _impostorMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            else
            {
                go.name = $"Horizon_{coord.x}_{coord.y}";
                go.SetActive(true);
            }

            go.transform.position = origin;
            return go;
        }

        private static void DestroyImpostorObject(GameObject go)
        {
            if (go == null) return;
            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Helper.SafeDestroy(mf.sharedMesh);
            }
            Helper.SafeDestroy(go);
        }

        private static int[] BuildSharedIndexBuffer(int res)
        {
            int mainQuads = (res - 1) * (res - 1);
            int skirtQuads = (res - 1) * 4;
            var tris = new int[(mainQuads + skirtQuads) * 6];
            int t = 0;

            for (int z = 0; z < res - 1; z++)
            {
                for (int x = 0; x < res - 1; x++)
                {
                    int i00 = z * res + x;
                    int i10 = i00 + 1;
                    int i01 = i00 + res;
                    int i11 = i01 + 1;

                    tris[t++] = i00; tris[t++] = i01; tris[t++] = i10;
                    tris[t++] = i10; tris[t++] = i01; tris[t++] = i11;
                }
            }

            int baseSkirt = res * res;
            // Bottom skirt (z = 0)
            for (int x = 0; x < res - 1; x++)
            {
                int a = x;
                int b = x + 1;
                int sa = baseSkirt + x;
                int sb = baseSkirt + x + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = sa;
                tris[t++] = b; tris[t++] = sb; tris[t++] = sa;
            }
            // Top skirt (z = res - 1)
            int topSkirt = baseSkirt + res;
            for (int x = 0; x < res - 1; x++)
            {
                int a = (res - 1) * res + x;
                int b = a + 1;
                int sa = topSkirt + x;
                int sb = topSkirt + x + 1;
                tris[t++] = a; tris[t++] = sa; tris[t++] = b;
                tris[t++] = b; tris[t++] = sa; tris[t++] = sb;
            }
            // Left skirt (x = 0)
            int leftSkirt = baseSkirt + res * 2;
            for (int z = 0; z < res - 1; z++)
            {
                int a = z * res;
                int b = (z + 1) * res;
                int sa = leftSkirt + z;
                int sb = leftSkirt + z + 1;
                tris[t++] = a; tris[t++] = sa; tris[t++] = b;
                tris[t++] = b; tris[t++] = sa; tris[t++] = sb;
            }
            // Right skirt (x = res - 1)
            int rightSkirt = baseSkirt + res * 3;
            for (int z = 0; z < res - 1; z++)
            {
                int a = z * res + (res - 1);
                int b = (z + 1) * res + (res - 1);
                int sa = rightSkirt + z;
                int sb = rightSkirt + z + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = sa;
                tris[t++] = b; tris[t++] = sb; tris[t++] = sa;
            }

            return tris;
        }
    }
}
