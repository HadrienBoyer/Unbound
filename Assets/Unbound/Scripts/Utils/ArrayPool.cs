using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Unbound.Utils
{
    /// <summary>
    /// Thread-safe reusable array pool for 1D, 2D, and 3D buffers used during
    /// chunk generation (heightmaps, splatmaps, masks) to eliminate GC spikes.
    /// </summary>
    public static class ArrayPool<T>
    {
        private const int MaxArraysPerBucket = 32;

        private static readonly ConcurrentDictionary<int, ConcurrentStack<T[]>> _1dPools = new();
        private static readonly ConcurrentDictionary<(int, int), ConcurrentStack<T[,]>> _2dPools = new();
        private static readonly ConcurrentDictionary<(int, int, int), ConcurrentStack<T[,,]>> _3dPools = new();

        public static T[] Rent(int length, bool clear = false)
        {
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            if (length == 0) return Array.Empty<T>();

            if (_1dPools.TryGetValue(length, out var stack) && stack.TryPop(out var array))
            {
                if (clear) Array.Clear(array, 0, array.Length);
                return array;
            }

            return new T[length];
        }

        public static void Return(T[] array)
        {
            if (array == null || array.Length == 0) return;

            var stack = _1dPools.GetOrAdd(array.Length, _ => new ConcurrentStack<T[]>());
            if (stack.Count < MaxArraysPerBucket)
            {
                stack.Push(array);
            }
        }

        public static T[,] Rent2D(int dim0, int dim1, bool clear = false)
        {
            var key = (dim0, dim1);
            if (_2dPools.TryGetValue(key, out var stack) && stack.TryPop(out var array))
            {
                if (clear) Array.Clear(array, 0, array.Length);
                return array;
            }

            return new T[dim0, dim1];
        }

        public static void Return2D(T[,] array)
        {
            if (array == null) return;
            var key = (array.GetLength(0), array.GetLength(1));
            var stack = _2dPools.GetOrAdd(key, _ => new ConcurrentStack<T[,]>());
            if (stack.Count < MaxArraysPerBucket)
            {
                stack.Push(array);
            }
        }

        public static T[,,] Rent3D(int dim0, int dim1, int dim2, bool clear = false)
        {
            var key = (dim0, dim1, dim2);
            if (_3dPools.TryGetValue(key, out var stack) && stack.TryPop(out var array))
            {
                if (clear) Array.Clear(array, 0, array.Length);
                return array;
            }

            return new T[dim0, dim1, dim2];
        }

        public static void Return3D(T[,,] array)
        {
            if (array == null) return;
            var key = (array.GetLength(0), array.GetLength(1), array.GetLength(2));
            var stack = _3dPools.GetOrAdd(key, _ => new ConcurrentStack<T[,,]>());
            if (stack.Count < MaxArraysPerBucket)
            {
                stack.Push(array);
            }
        }

        public static void ClearAll()
        {
            _1dPools.Clear();
            _2dPools.Clear();
            _3dPools.Clear();
        }
    }
}
