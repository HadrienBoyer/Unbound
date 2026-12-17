using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// Tracks a moving target (player or editor camera) with distance and chunk-boundary
    /// hysteresis so WorldStreamer only recomputes streaming priorities when needed.
    /// </summary>
    public sealed class TargetedMoveDetector
    {
        private Vector3 _lastPosition;
        private Vector2Int _lastChunkCoord;
        private bool _initialized;

        public float DistanceThreshold { get; set; }
        public Vector3 LastPosition => _lastPosition;
        public Vector2Int LastChunkCoord => _lastChunkCoord;

        public TargetedMoveDetector(float distanceThreshold = 8f)
        {
            DistanceThreshold = Mathf.Max(0.5f, distanceThreshold);
        }

        public void Reset()
        {
            _initialized = false;
        }

        public bool HasMovedSignificantly(Vector3 currentPosition, float chunkSize, out Vector2Int currentChunkCoord)
        {
            currentChunkCoord = Helper.GetChunkCoord(currentPosition, chunkSize);

            if (!_initialized)
            {
                _initialized = true;
                _lastPosition = currentPosition;
                _lastChunkCoord = currentChunkCoord;
                return true;
            }

            bool chunkChanged = currentChunkCoord != _lastChunkCoord;
            float sqrDist = (currentPosition - _lastPosition).sqrMagnitude;

            if (chunkChanged || sqrDist >= DistanceThreshold * DistanceThreshold)
            {
                _lastPosition = currentPosition;
                _lastChunkCoord = currentChunkCoord;
                return true;
            }

            return false;
        }
    }
}
