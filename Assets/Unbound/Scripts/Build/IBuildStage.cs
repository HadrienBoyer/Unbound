using Unbound.Chunks;
using Unbound.World;

namespace Unbound.Build
{
    /// <summary>
    /// Modular stage in the Unbound chunk generation pipeline.
    /// ExecuteOffMainThread runs on a worker thread (no UnityEngine.Object creation),
    /// and ApplyOnMainThread uploads results within FrameBudgetRunner's millisecond budget.
    /// </summary>
    public interface IBuildStage
    {
        string StageName { get; }
        void ExecuteOffMainThread(WorldContext context, ChunkArtifact artifact);
        void ApplyOnMainThread(WorldContext context, ChunkArtifact artifact, ChunkRoot root);
    }
}
