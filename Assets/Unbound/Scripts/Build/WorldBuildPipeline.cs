using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unbound.Chunks;
using Unbound.Common;
using Unbound.World;

namespace Unbound.Build
{
    /// <summary>
    /// Orchestrates modular off-main-thread chunk computation followed by
    /// frame-budgeted main-thread Unity asset upload.
    /// </summary>
    public sealed class WorldBuildPipeline
    {
        private readonly List<IBuildStage> _stages = new(4);

        public WorldBuildPipeline()
        {
            _stages.Add(new HeightmapBuildStage());
            _stages.Add(new SplatmapBuildStage());
            _stages.Add(new VegetationBuildStage());
        }

        public void AddStage(IBuildStage stage)
        {
            if (stage != null) _stages.Add(stage);
        }

        public Task ComputeOffMainThreadAsync(WorldContext context, ChunkArtifact artifact)
        {
            return Task.Run(() =>
            {
                if (artifact.Lifetime.IsTerminated) return;

                using (TimeLogger.Measure("ChunkCompute", artifact.Coord.ToString()))
                {
                    for (int i = 0; i < _stages.Count; i++)
                    {
                        if (artifact.Lifetime.IsTerminated) return;
                        IBuildStage stage = _stages[i];
                        using (TimeLogger.Measure(stage.StageName, artifact.Coord.ToString()))
                        {
                            stage.ExecuteOffMainThread(context, artifact);
                        }
                    }
                }
            }, artifact.Lifetime.Token);
        }

        public void ApplyOnMainThread(WorldContext context, ChunkArtifact artifact, ChunkRoot root)
        {
            if (artifact.Lifetime.IsTerminated || root == null) return;

            using (TimeLogger.Measure("ChunkApply", artifact.Coord.ToString()))
            {
                artifact.TerrainData = context.TerrainDataPool.Rent();

                for (int i = 0; i < _stages.Count; i++)
                {
                    if (artifact.Lifetime.IsTerminated) return;
                    _stages[i].ApplyOnMainThread(context, artifact, root);
                }

                root.BindArtifact(artifact);
                artifact.ReleaseBuildBuffers();
                artifact.IsReady = true;
            }
        }
    }
}
