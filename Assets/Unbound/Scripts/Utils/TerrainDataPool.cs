using System.Collections.Generic;
using UnityEngine;

namespace Unbound.Utils
{
    /// <summary>
    /// Object pool for Unity TerrainData assets to eliminate native allocation
    /// overhead and GC pressure when streaming infinite terrain chunks.
    /// </summary>
    public sealed class TerrainDataPool
    {
        private readonly Stack<TerrainData> _pool = new(32);
        private readonly int _heightmapResolution;
        private readonly int _alphamapResolution;
        private readonly Vector3 _size;
        private readonly TerrainLayer[] _terrainLayers;
        private readonly int _maxPoolSize;

        public int PooledCount => _pool.Count;
        public int TotalCreated { get; private set; }

        public TerrainDataPool(
            int heightmapResolution,
            int alphamapResolution,
            Vector3 size,
            TerrainLayer[] terrainLayers = null,
            int maxPoolSize = 64)
        {
            _heightmapResolution = Mathf.ClosestPowerOfTwo(heightmapResolution - 1) + 1;
            _alphamapResolution = Mathf.ClosestPowerOfTwo(alphamapResolution);
            _size = size;
            _terrainLayers = terrainLayers;
            _maxPoolSize = maxPoolSize;
        }

        public TerrainData Rent()
        {
            while (_pool.Count > 0)
            {
                TerrainData recycled = _pool.Pop();
                if (recycled != null)
                {
                    Configure(recycled);
                    return recycled;
                }
            }

            TerrainData created = new TerrainData
            {
                hideFlags = HideFlags.DontSave
            };
            Configure(created);
            TotalCreated++;
            return created;
        }

        public void Return(TerrainData data)
        {
            if (data == null) return;

            if (_pool.Count >= _maxPoolSize)
            {
                DestroyTerrainData(data);
                return;
            }

            _pool.Push(data);
        }

        public void Clear()
        {
            while (_pool.Count > 0)
            {
                TerrainData data = _pool.Pop();
                if (data != null)
                {
                    DestroyTerrainData(data);
                }
            }
        }

        private void Configure(TerrainData data)
        {
            if (data.heightmapResolution != _heightmapResolution)
                data.heightmapResolution = _heightmapResolution;

            if (data.alphamapResolution != _alphamapResolution)
                data.alphamapResolution = _alphamapResolution;

            if (data.size != _size)
                data.size = _size;

            if (_terrainLayers != null && _terrainLayers.Length > 0)
                data.terrainLayers = _terrainLayers;
        }

        private static void DestroyTerrainData(TerrainData data)
        {
            if (Application.isPlaying)
                Object.Destroy(data);
            else
                Object.DestroyImmediate(data);
        }
    }
}
