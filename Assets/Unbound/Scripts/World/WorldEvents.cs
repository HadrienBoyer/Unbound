using System;
using UnityEngine;
using Unbound.Chunks;

namespace Unbound.World
{
    /// <summary>
    /// Decoupled world lifecycle events raised during infinite chunk streaming,
    /// seed changes, and hand-editing commits.
    /// </summary>
    public sealed class WorldEvents
    {
        public event Action<ChunkRoot> OnChunkLoaded;
        public event Action<Vector2Int> OnChunkUnloaded;
        public event Action<int> OnWorldSeedChanged;
        public event Action<Vector2Int, int> OnManualEditRecorded;

        internal void RaiseChunkLoaded(ChunkRoot chunk) => OnChunkLoaded?.Invoke(chunk);
        internal void RaiseChunkUnloaded(Vector2Int coord) => OnChunkUnloaded?.Invoke(coord);
        internal void RaiseWorldSeedChanged(int newSeed) => OnWorldSeedChanged?.Invoke(newSeed);
        internal void RaiseManualEditRecorded(Vector2Int coord, int modifiedSamples) =>
            OnManualEditRecorded?.Invoke(coord, modifiedSamples);

        public void ClearAllListeners()
        {
            OnChunkLoaded = null;
            OnChunkUnloaded = null;
            OnWorldSeedChanged = null;
            OnManualEditRecorded = null;
        }
    }
}
