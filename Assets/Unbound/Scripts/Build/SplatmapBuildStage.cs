using UnityEngine;
using Unbound.Chunks;
using Unbound.Utils;
using Unbound.World;

namespace Unbound.Build
{
    /// <summary>
    /// Generates a 4-channel terrain splatmap (Ground, Cliff/Rock, Alpine/Sand, Road)
    /// driven by slope, altitude, and the POI road mask.
    /// </summary>
    public sealed class SplatmapBuildStage : IBuildStage
    {
        public string StageName => "Splatmap";

        public void ExecuteOffMainThread(WorldContext context, ChunkArtifact artifact)
        {
            WorldSettings s = context.Settings;
            if (s.TerrainLayers == null || s.TerrainLayers.Length == 0 || artifact.Heightmap == null)
                return;

            int layers = Mathf.Min(4, s.TerrainLayers.Length);
            int res = Mathf.ClosestPowerOfTwo(s.AlphamapResolution);
            float[,,] splat = ArrayPool<float>.Rent3D(res, res, layers);

            float invRes = 1f / Mathf.Max(1, res - 1);
            float cellWorldSize = s.ChunkSize * invRes;
            float heightScale = s.MaxHeight;

            for (int y = 0; y < res; y++)
            {
                float v = y * invRes;
                for (int x = 0; x < res; x++)
                {
                    float u = x * invRes;
                    float h = artifact.Heightmap.SampleBilinear(u, v);
                    float hL = artifact.Heightmap.SampleBilinear(u - invRes, v);
                    float hR = artifact.Heightmap.SampleBilinear(u + invRes, v);
                    float hD = artifact.Heightmap.SampleBilinear(u, v - invRes);
                    float hU = artifact.Heightmap.SampleBilinear(u, v + invRes);

                    float dx = (hR - hL) * heightScale / (2f * cellWorldSize);
                    float dz = (hU - hD) * heightScale / (2f * cellWorldSize);
                    float slope = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) * 0.9f);

                    float road = artifact.RoadMask != null ? artifact.RoadMask.SampleBilinear(u, v) : 0f;
                    float alpine = InternalHelper.Smoothstep(0.62f, 0.78f, h);
                    float rock = InternalHelper.Smoothstep(0.32f, 0.68f, slope);
                    float ground = Mathf.Clamp01(1f - rock - alpine * 0.8f);

                    float w0 = ground;
                    float w1 = layers > 1 ? rock : 0f;
                    float w2 = layers > 2 ? alpine : 0f;
                    float w3 = layers > 3 ? road * 1.4f : 0f;

                    float total = w0 + w1 + w2 + w3;
                    if (total < 0.0001f)
                    {
                        w0 = 1f;
                        total = 1f;
                    }

                    splat[y, x, 0] = w0 / total;
                    if (layers > 1) splat[y, x, 1] = w1 / total;
                    if (layers > 2) splat[y, x, 2] = w2 / total;
                    if (layers > 3) splat[y, x, 3] = w3 / total;
                }
            }

            artifact.Splatmap = splat;
        }

        public void ApplyOnMainThread(WorldContext context, ChunkArtifact artifact, ChunkRoot root)
        {
            if (artifact.Splatmap == null || artifact.TerrainData == null) return;
            if (artifact.TerrainData.terrainLayers == null || artifact.TerrainData.terrainLayers.Length == 0) return;

            artifact.TerrainData.SetAlphamaps(0, 0, artifact.Splatmap);
        }
    }
}
