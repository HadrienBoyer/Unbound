using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using Unbound.Corner4;

#if UNBOUND_BURST
using Unity.Burst;
#endif

namespace Unbound.Build
{
    public struct BurstPOIStamp
    {
        public float WorldX;
        public float WorldZ;
        public float TargetHeight01;
        public float FlatRadius;
        public float BlendFalloff;
    }

    public struct BurstRoadSegment
    {
        public float StartX;
        public float StartZ;
        public float EndX;
        public float EndZ;
        public float HalfWidth;
    }

    /// <summary>
    /// Burst-compiled IJobParallelFor generating heightmap + road mask samples across
    /// all CPU worker threads with zero managed allocations.
    /// </summary>
#if UNBOUND_BURST
    [BurstCompile(FloatPrecision = FloatPrecision.Standard, FloatMode = FloatMode.Fast)]
#endif
    public struct HeightmapBurstJob : IJobParallelFor
    {
        public int Resolution;
        public float OriginX;
        public float OriginZ;
        public float ChunkSize;
        public float MacroCellSize;
        public float DetailFrequency;
        public float DetailAmplitude;
        public int NoiseOctaves;
        public int Seed;

        [Unity.Collections.ReadOnly] public NativeArray<BiomeProfileData> Biomes;
        [Unity.Collections.ReadOnly] public NativeArray<BurstPOIStamp> POIs;
        [Unity.Collections.ReadOnly] public NativeArray<BurstRoadSegment> Roads;

        [WriteOnly] public NativeArray<float> OutHeights;
        [WriteOnly] public NativeArray<float> OutRoadMask;

        public void Execute(int index)
        {
            int x = index % Resolution;
            int z = index / Resolution;
            float step = ChunkSize / (Resolution - 1);
            float wx = OriginX + x * step;
            float wz = OriginZ + z * step;

            EvaluateTerrainSample(
                wx, wz,
                MacroCellSize, DetailFrequency, DetailAmplitude, NoiseOctaves, Seed,
                Biomes,
                out float h, out float macroElev, out _);

            // Stamp flattened POI pads
            for (int i = 0; i < POIs.Length; i++)
            {
                BurstPOIStamp poi = POIs[i];
                float dx = wx - poi.WorldX;
                float dz = wz - poi.WorldZ;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float totalR = poi.FlatRadius + poi.BlendFalloff;
                if (dist < totalR)
                {
                    float t = 1f - Smootherstep(poi.FlatRadius, totalR, dist);
                    h = h + (poi.TargetHeight01 - h) * t;
                }
            }

            // Stamp A* roads
            float rMask = 0f;
            for (int i = 0; i < Roads.Length; i++)
            {
                BurstRoadSegment seg = Roads[i];
                float dist = DistancePointToSegment(wx, wz, seg.StartX, seg.StartZ, seg.EndX, seg.EndZ);
                float outer = seg.HalfWidth * 2.2f;
                if (dist < outer)
                {
                    float influence = 1f - Smootherstep(seg.HalfWidth * 0.5f, outer, dist);
                    if (influence > rMask) rMask = influence;
                }
            }

            if (rMask > 0.01f)
            {
                h = h + (macroElev - h) * (rMask * 0.55f);
            }

            OutHeights[index] = Mathf.Clamp01(h);
            OutRoadMask[index] = rMask;
        }

        /// <summary>
        /// Shared Burst-compatible terrain height & biome evaluator used by both
        /// high-detail Terrain chunks and far-horizon LOD mesh impostors so they match seamlessly.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void EvaluateTerrainSample(
            float wx, float wz,
            float macroCellSize,
            float detailFrequency,
            float detailAmplitude,
            int noiseOctaves,
            int seed,
            NativeArray<BiomeProfileData> biomes,
            out float height01,
            out float macroElevation01,
            out byte dominantBiomeId)
        {
            float fx = wx / macroCellSize;
            float fz = wz / macroCellSize;
            int cx = Mathf.FloorToInt(fx);
            int cz = Mathf.FloorToInt(fz);

            float u = fx - cx;
            float v = fz - cz;
            float su = Smootherstep(0f, 1f, u);
            float sv = Smootherstep(0f, 1f, v);

            SampleCorner(cx, cz, seed, out byte b00, out int t00, out float e00, out float r00);
            SampleCorner(cx + 1, cz, seed, out byte b10, out int t10, out float e10, out float r10);
            SampleCorner(cx, cz + 1, seed, out byte b01, out int t01, out float e01, out float r01);
            SampleCorner(cx + 1, cz + 1, seed, out byte b11, out int t11, out float e11, out float r11);

            macroElevation01 = Bilerp(e00, e10, e01, e11, su, sv);
            float rugged = Bilerp(r00, r10, r01, r11, su, sv);

            int minT = t00;
            int maxT = t00;
            if (t10 < minT) minT = t10; if (t10 > maxT) maxT = t10;
            if (t01 < minT) minT = t01; if (t01 > maxT) maxT = t01;
            if (t11 < minT) minT = t11; if (t11 > maxT) maxT = t11;
            int tierDiff = maxT - minT;
            float terraceFactor = tierDiff <= 0 ? 0f : (tierDiff == 1 ? 0.35f : 0.7f);
            float cliffMask = terraceFactor * (1f - Mathf.Abs(su * 2f - 1f) * Mathf.Abs(sv * 2f - 1f));

            dominantBiomeId = (u < 0.5f)
                ? (v < 0.5f ? b00 : b01)
                : (v < 0.5f ? b10 : b11);

            BiomeProfileData bp = biomes.Length > dominantBiomeId ? biomes[dominantBiomeId] : default;
            float freq = detailFrequency * (bp.FrequencyScale > 0.01f ? bp.FrequencyScale : 1f);
            float ampScale = bp.DetailAmplitudeScale > 0.01f ? bp.DetailAmplitudeScale : 1f;

            float fbm = SampleFbm(wx * freq, wz * freq, noiseOctaves, seed);
            float ridgeNoise = 1f - Mathf.Abs(SampleFbm(wx * freq * 0.65f + 131.7f, wz * freq * 0.65f - 73.2f, 3, seed + 17) * 2f - 1f);
            float ridgeBlend = Mathf.Clamp01(rugged * 0.55f + bp.RidgeWeight * 0.45f);
            float detail = fbm + (ridgeNoise * ridgeNoise - fbm) * ridgeBlend;

            float h = macroElevation01 + (detail - 0.5f) * detailAmplitude * ampScale * (0.4f + rugged * 0.9f);

            float terrace = cliffMask * (0.32f + bp.TerraceStrength * 0.35f);
            if (terrace > 0.02f)
            {
                const float steps = 8f;
                float terraced = Mathf.Floor(h * steps) / steps;
                h = h + (terraced - h) * Mathf.Clamp01(terrace);
            }

            height01 = Mathf.Clamp01(h);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SampleCorner(int cx, int cz, int seed, out byte biome, out int tier, out float baseElev, out float rugged)
        {
            float nElev = ValueNoise2D(cx * 0.35f, cz * 0.35f, seed + 11);
            float nMoist = ValueNoise2D(cx * 0.28f + 37.2f, cz * 0.28f - 14.8f, seed + 29);
            float nTemp = ValueNoise2D(cx * 0.22f - 51.4f, cz * 0.22f + 19.6f, seed + 53);
            float nRug = HashToFloat01(cx, cz, seed + 97);

            if (nElev < 0.22f)
            {
                tier = 0;
                baseElev = 0.04f + (0.14f - 0.04f) * (nElev / 0.22f);
                biome = (byte)BiomeType.Coast;
            }
            else if (nElev < 0.56f)
            {
                tier = 1;
                baseElev = 0.16f + (0.36f - 0.16f) * ((nElev - 0.22f) / 0.34f);
                if (nTemp > 0.68f && nMoist < 0.35f) biome = (byte)BiomeType.Desert;
                else if (nMoist > 0.52f) biome = (byte)BiomeType.Forest;
                else biome = (byte)BiomeType.Plains;
            }
            else if (nElev < 0.80f)
            {
                tier = 2;
                baseElev = 0.40f + (0.65f - 0.40f) * ((nElev - 0.56f) / 0.24f);
                biome = (byte)BiomeType.Highlands;
            }
            else
            {
                tier = 3;
                baseElev = 0.68f + (0.94f - 0.68f) * ((nElev - 0.80f) / 0.20f);
                biome = (byte)BiomeType.Alpine;
            }

            rugged = 0.25f + 0.75f * nRug;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float SampleFbm(float x, float z, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise2D(x * freq, z * freq, seed + i * 1013) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.03f;
            }
            return norm > 0f ? sum / norm : 0.5f;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float ValueNoise2D(float x, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int z0 = Mathf.FloorToInt(z);
            float tx = Smootherstep(0f, 1f, x - x0);
            float tz = Smootherstep(0f, 1f, z - z0);

            float c00 = HashToFloat01(x0, z0, seed);
            float c10 = HashToFloat01(x0 + 1, z0, seed);
            float c01 = HashToFloat01(x0, z0 + 1, seed);
            float c11 = HashToFloat01(x0 + 1, z0 + 1, seed);

            return Bilerp(c00, c10, c01, c11, tx, tz);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float HashToFloat01(int x, int z, int seed)
        {
            unchecked
            {
                ulong h = (ulong)(uint)x * 0x9E3779B97F4A7C15UL;
                h ^= (ulong)(uint)z * 0xBF58476D1CE4E5B9UL;
                h ^= (ulong)(uint)seed * 0x94D049BB133111EBUL;
                h ^= h >> 30;
                h *= 0xBF58476D1CE4E5B9UL;
                h ^= h >> 27;
                h *= 0x94D049BB133111EBUL;
                h ^= h >> 31;
                return (h >> 40) * (1.0f / 16777216.0f);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Bilerp(float c00, float c10, float c01, float c11, float u, float v)
        {
            float a = c00 + (c10 - c00) * u;
            float b = c01 + (c11 - c01) * u;
            return a + (b - a) * v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Smootherstep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float DistancePointToSegment(float px, float pz, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax;
            float abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq < 0.0001f)
            {
                float dx0 = px - ax;
                float dz0 = pz - az;
                return Mathf.Sqrt(dx0 * dx0 + dz0 * dz0);
            }
            float t = Mathf.Clamp01(((px - ax) * abx + (pz - az) * abz) / lenSq);
            float projX = ax + abx * t;
            float projZ = az + abz * t;
            float dx = px - projX;
            float dz = pz - projZ;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
