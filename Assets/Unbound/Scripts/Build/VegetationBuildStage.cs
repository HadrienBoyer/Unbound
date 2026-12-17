using UnityEngine;
using Unbound.Chunks;
using Unbound.Common;
using Unbound.Utils;
using Unbound.World;

namespace Unbound.Build
{
    /// <summary>
    /// Deterministically scatters vegetation/props per chunk respecting slope,
    /// elevation range, and road/POI exclusion masks.
    /// </summary>
    public sealed class VegetationBuildStage : IBuildStage
    {
        public string StageName => "Vegetation";

        public void ExecuteOffMainThread(WorldContext context, ChunkArtifact artifact)
        {
            WorldSettings s = context.Settings;
            if (s.VegetationRules == null || s.VegetationRules.Count == 0 || artifact.Heightmap == null)
                return;

            Vector3 origin = InternalHelper.ChunkToWorldOrigin(artifact.Coord, s.ChunkSize);
            Rnd rnd = Rnd.FromChunk(artifact.Coord, s.Seed, salt: 991);
            float invSize = 1f / s.ChunkSize;

            for (int r = 0; r < s.VegetationRules.Count; r++)
            {
                VegetationRule rule = s.VegetationRules[r];
                if (rule == null || rule.Prefab == null || rule.Density <= 0f) continue;

                int attempts = Mathf.Clamp(Mathf.RoundToInt(rule.Density * 120f), 1, 96);
                for (int i = 0; i < attempts; i++)
                {
                    float u = rnd.NextFloat();
                    float v = rnd.NextFloat();

                    float h01 = artifact.Heightmap.SampleBilinear(u, v);
                    if (!rule.ElevationRange.Contains(h01)) continue;

                    if (rule.AvoidRoads && artifact.RoadMask != null && artifact.RoadMask.SampleBilinear(u, v) > 0.12f)
                        continue;

                    // Estimate local slope
                    const float du = 0.015f;
                    float dx = (artifact.Heightmap.SampleBilinear(u + du, v) - artifact.Heightmap.SampleBilinear(u - du, v)) * s.MaxHeight / (2f * du * s.ChunkSize);
                    float dz = (artifact.Heightmap.SampleBilinear(u, v + du) - artifact.Heightmap.SampleBilinear(u, v - du)) * s.MaxHeight / (2f * du * s.ChunkSize);
                    float slopeDeg = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
                    if (slopeDeg > rule.MaxSlopeDegrees) continue;

                    float scale = rule.ScaleRange.Next(ref rnd);
                    artifact.PlannedProps.Add(new SpawnedPropRecord
                    {
                        Prefab = rule.Prefab,
                        WorldPosition = new Vector3(origin.x + u * s.ChunkSize, h01 * s.MaxHeight, origin.z + v * s.ChunkSize),
                        Rotation = Quaternion.Euler(0f, rnd.NextFloat(0f, 360f), 0f),
                        Scale = new Vector3(scale, scale, scale)
                    });
                }
            }
        }

        public void ApplyOnMainThread(WorldContext context, ChunkArtifact artifact, ChunkRoot root)
        {
            if (root == null || artifact.PlannedProps.Count == 0) return;

            Transform parent = root.transform;
            for (int i = 0; i < artifact.PlannedProps.Count; i++)
            {
                SpawnedPropRecord rec = artifact.PlannedProps[i];
                if (rec.Prefab == null) continue;

                GameObject instance = Object.Instantiate(rec.Prefab, rec.WorldPosition, rec.Rotation, parent);
                instance.transform.localScale = rec.Scale;
                artifact.InstantiatedObjects.Add(instance);
            }
            artifact.PlannedProps.Clear();
        }
    }
}
