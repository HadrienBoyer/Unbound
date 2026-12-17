using System.Runtime.CompilerServices;
using UnityEngine;
using Unbound.Utils;

namespace Unbound.Common
{
    /// <summary>
    /// Deterministic, thread-safe, zero-allocation PRNG (SplitMix64) for reproducible
    /// procedural generation across chunks, jobs, and platforms.
    /// </summary>
    public struct Rnd
    {
        private ulong _state;

        public Rnd(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public Rnd(int seed) : this((ulong)(uint)seed) { }

        public static Rnd FromChunk(Vector2Int chunkCoord, int worldSeed, int salt = 0)
        {
            ulong h = InternalHelper.HashCoords(chunkCoord.x, chunkCoord.y, worldSeed ^ (salt * 73856093));
            return new Rnd(h);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong NextUInt64()
        {
            unchecked
            {
                ulong z = (_state += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float NextFloat()
        {
            return (NextUInt64() >> 40) * (1.0f / 16777216.0f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float NextFloat(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            ulong range = (ulong)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt64() % range);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool NextBool(float probability = 0.5f) => NextFloat() < probability;

        public Vector2 NextInsideUnitCircle()
        {
            float angle = NextFloat(0f, Mathf.PI * 2f);
            float radius = Mathf.Sqrt(NextFloat());
            return new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }
    }
}
