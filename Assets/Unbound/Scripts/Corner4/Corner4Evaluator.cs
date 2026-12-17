using UnityEngine;
using Unbound.Utils;

namespace Unbound.Corner4
{
    public readonly struct Corner4Sample
    {
        public readonly BiomeType DominantBiome;
        public readonly float BaseElevation;
        public readonly float Moisture;
        public readonly float Temperature;
        public readonly float Ruggedness;
        public readonly float CliffMask;

        public Corner4Sample(
            BiomeType dominantBiome,
            float baseElevation,
            float moisture,
            float temperature,
            float ruggedness,
            float cliffMask)
        {
            DominantBiome = dominantBiome;
            BaseElevation = baseElevation;
            Moisture = moisture;
            Temperature = temperature;
            Ruggedness = ruggedness;
            CliffMask = cliffMask;
        }
    }

    /// <summary>
    /// Smoothly interpolates Corner4Field macro nodes at arbitrary world (x, z) positions.
    /// </summary>
    public static class Corner4Evaluator
    {
        public static Corner4Sample Sample(Corner4Field field, float worldX, float worldZ)
        {
            float fx = worldX / field.MacroCellSize;
            float fz = worldZ / field.MacroCellSize;

            int cx = Mathf.FloorToInt(fx);
            int cz = Mathf.FloorToInt(fz);

            float u = fx - cx;
            float v = fz - cz;

            float su = InternalHelper.Smootherstep(0f, 1f, u);
            float sv = InternalHelper.Smootherstep(0f, 1f, v);

            CornerNode sw = field.GetCorner(cx, cz);
            CornerNode se = field.GetCorner(cx + 1, cz);
            CornerNode nw = field.GetCorner(cx, cz + 1);
            CornerNode ne = field.GetCorner(cx + 1, cz + 1);

            float elev = Bilerp(sw.BaseElevation, se.BaseElevation, nw.BaseElevation, ne.BaseElevation, su, sv);
            float moist = Bilerp(sw.Moisture, se.Moisture, nw.Moisture, ne.Moisture, su, sv);
            float temp = Bilerp(sw.Temperature, se.Temperature, nw.Temperature, ne.Temperature, su, sv);
            float rugged = Bilerp(sw.Ruggedness, se.Ruggedness, nw.Ruggedness, ne.Ruggedness, su, sv);

            float terrace = Corner4TileRules.ComputeTerraceFactor(sw, se, nw, ne);
            float cliffMask = terrace * (1f - Mathf.Abs(su * 2f - 1f) * Mathf.Abs(sv * 2f - 1f));

            // Pick nearest corner for discrete biome ID
            BiomeType dominant = (u < 0.5f)
                ? (v < 0.5f ? sw.Biome : nw.Biome)
                : (v < 0.5f ? se.Biome : ne.Biome);

            return new Corner4Sample(dominant, elev, moist, temp, rugged, cliffMask);
        }

        private static float Bilerp(float c00, float c10, float c01, float c11, float u, float v)
        {
            float a = c00 + (c10 - c00) * u;
            float b = c01 + (c11 - c01) * u;
            return a + (b - a) * v;
        }
    }
}
