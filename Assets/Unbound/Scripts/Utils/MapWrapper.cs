using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Unbound.Utils
{
    /// <summary>
    /// Pooled flat-array 2D grid wrapper providing cache-friendly access,
    /// clamping, and bilinear sampling for height, moisture, and density maps.
    /// </summary>
    public sealed class MapWrapper<T> : IDisposable
    {
        public int Width { get; private set; }
        public int Height { get; private set; }
        public T[] Data { get; private set; }

        private bool _isPooled;
        private bool _disposed;

        public MapWrapper(int width, int height, bool usePool = true, bool clear = false)
        {
            Width = width;
            Height = height;
            _isPooled = usePool;
            int length = width * height;
            Data = usePool ? ArrayPool<T>.Rent(length, clear) : new T[length];
        }

        public T this[int x, int y]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data[y * Width + x];
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Data[y * Width + x] = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T GetClamped(int x, int y)
        {
            if (x < 0) x = 0;
            else if (x >= Width) x = Width - 1;

            if (y < 0) y = 0;
            else if (y >= Height) y = Height - 1;

            return Data[y * Width + x];
        }

        public void Fill(T value)
        {
            Array.Fill(Data, value);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_isPooled && Data != null)
            {
                ArrayPool<T>.Return(Data);
            }

            Data = null;
        }
    }

    public static class FloatMapExtensions
    {
        /// <summary>Bilinearly samples a float MapWrapper using normalized [0..1] UV coordinates.</summary>
        public static float SampleBilinear(this MapWrapper<float> map, float u, float v)
        {
            float fx = Mathf.Clamp01(u) * (map.Width - 1);
            float fy = Mathf.Clamp01(v) * (map.Height - 1);

            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = x0 + 1 < map.Width ? x0 + 1 : x0;
            int y1 = y0 + 1 < map.Height ? y0 + 1 : y0;

            float tx = fx - x0;
            float ty = fy - y0;

            float c00 = map[x0, y0];
            float c10 = map[x1, y0];
            float c01 = map[x0, y1];
            float c11 = map[x1, y1];

            float cx0 = c00 + (c10 - c00) * tx;
            float cx1 = c01 + (c11 - c01) * tx;
            return cx0 + (cx1 - cx0) * ty;
        }
    }
}
