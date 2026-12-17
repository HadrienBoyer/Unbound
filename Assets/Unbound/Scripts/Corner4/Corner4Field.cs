using System;
using UnityEngine;
using Unbound.Utils;

namespace Unbound.Corner4
{
    public enum BiomeType : byte
    {
        Coast = 0,
        Plains = 1,
        Forest = 2,
        Highlands = 3,
        Alpine = 4,
        Desert = 5
    }

    public readonly struct CornerNode
    {
        public readonly BiomeType Biome;
        public readonly int ElevationTier; // 0 = basin/water, 1 = lowland, 2 = plateau, 3 = peak
        public readonly float BaseElevation; // [0..1]
        public readonly float Moisture;      // [0..1]
        public readonly float Temperature;   // [0..1]
        public readonly float Ruggedness;    // [0..1]

        public CornerNode(BiomeType biome, int tier, float baseElevation, float moisture, float temperature, float ruggedness)
        {
            Biome = biome;
            ElevationTier = tier;
            BaseElevation = baseElevation;
            Moisture = moisture;
            Temperature = temperature;
            Ruggedness = ruggedness;
        }
    }

    /// <summary>
    /// Deterministic 4-corner macro-world generator. Each lattice corner defines
    /// biome, elevation tier, moisture, and ruggedness so infinite chunks remain
    /// globally coherent and connected across boundaries.
    /// </summary>
    public sealed class Corner4Field
    {
        public int Seed { get; }
        public float MacroCellSize { get; }

        public Corner4Field(int seed, float macroCellSize = 256f)
        {
            Seed = seed;
            MacroCellSize = Mathf.Max(32f, macroCellSize);
        }

        public CornerNode GetCorner(int cx, int cz)
        {
            float nElev = ValueNoise2D(cx * 0.35f, cz * 0.35f, Seed + 11);
            float nMoist = ValueNoise2D(cx * 0.28f + 37.2f, cz * 0.28f - 14.8f, Seed + 29);
            float nTemp = ValueNoise2D(cx * 0.22f - 51.4f, cz * 0.22f + 19.6f, Seed + 53);
            float nRugged = InternalHelper.HashToFloat01(cx, cz, Seed + 97);

            int tier;
            if (nElev < 0.22f) tier = 0;
            else if (nElev < 0.56f) tier = 1;
            else if (nElev < 0.80f) tier = 2;
            else tier = 3;

            BiomeType biome = ClassifyBiome(tier, nMoist, nTemp);
            float baseElev = tier switch
            {
                0 => Mathf.Lerp(0.04f, 0.14f, nElev / 0.22f),
                1 => Mathf.Lerp(0.16f, 0.36f, (nElev - 0.22f) / 0.34f),
                2 => Mathf.Lerp(0.40f, 0.65f, (nElev - 0.56f) / 0.24f),
                _ => Mathf.Lerp(0.68f, 0.94f, (nElev - 0.80f) / 0.20f)
            };

            return new CornerNode(biome, tier, baseElev, nMoist, nTemp, Mathf.Lerp(0.25f, 1.0f, nRugged));
        }

        private static BiomeType ClassifyBiome(int tier, float moisture, float temperature)
        {
            if (tier == 0) return BiomeType.Coast;
            if (tier == 3) return BiomeType.Alpine;
            if (tier == 2) return BiomeType.Highlands;
            if (temperature > 0.68f && moisture < 0.35f) return BiomeType.Desert;
            if (moisture > 0.52f) return BiomeType.Forest;
            return BiomeType.Plains;
        }

        private static float ValueNoise2D(float x, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int z0 = Mathf.FloorToInt(z);
            float tx = InternalHelper.Smootherstep(0f, 1f, x - x0);
            float tz = InternalHelper.Smootherstep(0f, 1f, z - z0);

            float c00 = InternalHelper.HashToFloat01(x0, z0, seed);
            float c10 = InternalHelper.HashToFloat01(x0 + 1, z0, seed);
            float c01 = InternalHelper.HashToFloat01(x0, z0 + 1, seed);
            float c11 = InternalHelper.HashToFloat01(x0 + 1, z0 + 1, seed);

            float cx0 = c00 + (c10 - c00) * tx;
            float cx1 = c01 + (c11 - c01) * tx;
            return cx0 + (cx1 - cx0) * tz;
        }
    }
}
