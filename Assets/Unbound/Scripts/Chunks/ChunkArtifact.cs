using System;
using System.Collections.Generic;
using UnityEngine;
using Unbound.Common;
using Unbound.Corner4;
using Unbound.Utils;

namespace Unbound.Chunks
{
    public struct SpawnedPropRecord
    {
        public GameObject Prefab;
        public Vector3 WorldPosition;
        public Quaternion Rotation;
        public Vector3 Scale;
    }

    /// <summary>
    /// Holds all procedural and hand-edited outputs for a single streamed chunk,
    /// owning pooled buffers and releasing them deterministically on unload.
    /// </summary>
    public sealed class ChunkArtifact : IDisposable
    {
        public Vector2Int Coord { get; }
        public Lifetime Lifetime { get; }
        public BiomeType DominantBiome { get; set; }
        public bool HasManualEdits { get; set; }
        public bool IsReady { get; set; }

        public MapWrapper<float> Heightmap { get; set; }
        public MapWrapper<float> RoadMask { get; set; }
        public float[,,] Splatmap { get; set; }

        public TerrainData TerrainData { get; set; }
        public List<SpawnedPropRecord> PlannedProps { get; } = new(64);
        public List<GameObject> InstantiatedObjects { get; } = new(64);

        private TerrainDataPool _terrainDataPool;
        private bool _disposed;

        public ChunkArtifact(Vector2Int coord, TerrainDataPool terrainDataPool)
        {
            Coord = coord;
            _terrainDataPool = terrainDataPool;
            Lifetime = new Lifetime();
        }

        public void ReleaseBuildBuffers()
        {
            if (Heightmap != null)
            {
                Heightmap.Dispose();
                Heightmap = null;
            }

            if (RoadMask != null)
            {
                RoadMask.Dispose();
                RoadMask = null;
            }

            if (Splatmap != null)
            {
                ArrayPool<float>.Return3D(Splatmap);
                Splatmap = null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Lifetime.Terminate();
            ReleaseBuildBuffers();

            for (int i = 0; i < InstantiatedObjects.Count; i++)
            {
                if (InstantiatedObjects[i] != null)
                {
                    Helper.SafeDestroy(InstantiatedObjects[i]);
                }
            }
            InstantiatedObjects.Clear();
            PlannedProps.Clear();

            if (TerrainData != null)
            {
                if (_terrainDataPool != null)
                    _terrainDataPool.Return(TerrainData);
                else
                    Helper.SafeDestroy(TerrainData);
                TerrainData = null;
            }

            IsReady = false;
        }
    }
}
