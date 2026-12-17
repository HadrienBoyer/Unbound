using UnityEngine;
using Unbound.Build;
using Unbound.Common;
using Unbound.Corner4;

namespace Unbound.Chunks
{
    /// <summary>
    /// Scene root component for an active streamed chunk. Manages its Unity Terrain,
    /// TerrainCollider, seamless neighbor stitching, and hand-edit capture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChunkRoot : MonoBehaviour
    {
        [SerializeField, ReadOnly] private Vector2Int _coord;
        [SerializeField, ReadOnly] private BiomeType _dominantBiome;
        [SerializeField, ReadOnly] private bool _hasManualEdits;

        private Terrain _terrain;
        private TerrainCollider _collider;
        private ChunkArtifact _artifact;
        private float[,] _baselineHeights;

        public Vector2Int Coord => _coord;
        public BiomeType DominantBiome => _dominantBiome;
        public bool HasManualEdits => _hasManualEdits;
        public Terrain Terrain => _terrain;
        public ChunkArtifact Artifact => _artifact;

        public void Initialize(Vector2Int coord, Vector3 worldOrigin, Material terrainMaterial)
        {
            _coord = coord;
            gameObject.name = $"Chunk_{coord.x}_{coord.y}";
            transform.position = worldOrigin;

            _terrain = GetComponent<Terrain>();
            if (_terrain == null) _terrain = gameObject.AddComponent<Terrain>();

            _collider = GetComponent<TerrainCollider>();
            if (_collider == null) _collider = gameObject.AddComponent<TerrainCollider>();

            _terrain.drawInstanced = true;
            _terrain.heightmapPixelError = 5f;
            _terrain.basemapDistance = 400f;
            if (terrainMaterial != null)
            {
                _terrain.materialTemplate = terrainMaterial;
            }
        }

        public void BindArtifact(ChunkArtifact artifact)
        {
            _artifact = artifact;
            _dominantBiome = artifact.DominantBiome;
            _hasManualEdits = artifact.HasManualEdits;

            if (_terrain != null && artifact.TerrainData != null)
            {
                _terrain.terrainData = artifact.TerrainData;
                if (_collider != null)
                {
                    _collider.terrainData = artifact.TerrainData;
                }

                // Snapshot procedural baseline so manual sculpting can be diffed & saved sparsely
                int res = artifact.TerrainData.heightmapResolution;
                _baselineHeights = artifact.TerrainData.GetHeights(0, 0, res, res);
            }
        }

        public void SetNeighbors(ChunkRoot left, ChunkRoot top, ChunkRoot right, ChunkRoot bottom)
        {
            if (_terrain == null) return;
            _terrain.SetNeighbors(
                left != null ? left._terrain : null,
                top != null ? top._terrain : null,
                right != null ? right._terrain : null,
                bottom != null ? bottom._terrain : null
            );
        }

        /// <summary>
        /// Captures any manual sculpting performed with Unity's Terrain Tools on this chunk
        /// into the world's sparse ManualEditOverlay so edits survive chunk streaming.
        /// </summary>
        public int CaptureManualHeightEdits(ManualEditOverlay overlay)
        {
            if (overlay == null || _terrain == null || _terrain.terrainData == null || _baselineHeights == null)
                return 0;

            int res = _terrain.terrainData.heightmapResolution;
            float[,] current = _terrain.terrainData.GetHeights(0, 0, res, res);
            int recorded = overlay.RecordHeightDeltas(_coord, _baselineHeights, current, res);
            if (recorded > 0)
            {
                _hasManualEdits = true;
                if (_artifact != null) _artifact.HasManualEdits = true;
            }
            return recorded;
        }

        public void UnbindAndDispose()
        {
            if (_terrain != null)
            {
                _terrain.SetNeighbors(null, null, null, null);
                _terrain.terrainData = null;
            }

            if (_collider != null)
            {
                _collider.terrainData = null;
            }

            _baselineHeights = null;

            if (_artifact != null)
            {
                _artifact.Dispose();
                _artifact = null;
            }
        }
    }
}
