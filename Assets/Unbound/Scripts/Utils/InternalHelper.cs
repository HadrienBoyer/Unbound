using System.Runtime.CompilerServices;
using UnityEngine;

namespace Unbound.Utils
{
    /// <summary>
    /// Low-level deterministic hashing, coordinate math, and interpolation helpers
    /// used across the Unbound streaming and build pipelines.
    /// </summary>
    public static class InternalHelper
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong HashCoords(int x, int z, int seed = 0)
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
                return h;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong HashCoords(Vector2Int coord, int seed = 0) => HashCoords(coord.x, coord.y, seed);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float HashToFloat01(int x, int z, int seed = 0)
        {
            ulong h = HashCoords(x, z, seed);
            return (h >> 40) * (1.0f / 16777216.0f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FloorDiv(int a, int b)
        {
            int q = a / b;
            int r = a % b;
            if (r != 0 && ((r < 0) != (b < 0))) q--;
            return q;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PositiveMod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Smoothstep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Smootherstep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int WorldToChunkCoord(Vector3 worldPos, float chunkSize)
        {
            return new Vector2Int(
                Mathf.FloorToInt(worldPos.x / chunkSize),
                Mathf.FloorToInt(worldPos.z / chunkSize)
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ChunkToWorldOrigin(Vector2Int chunkCoord, float chunkSize)
        {
            return new Vector3(chunkCoord.x * chunkSize, 0f, chunkCoord.y * chunkSize);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Bounds GetChunkBounds(Vector2Int chunkCoord, float chunkSize, float maxHeight)
        {
            Vector3 origin = ChunkToWorldOrigin(chunkCoord, chunkSize);
            Vector3 size = new Vector3(chunkSize, maxHeight, chunkSize);
            return new Bounds(origin + size * 0.5f, size);
        }
    }
}
