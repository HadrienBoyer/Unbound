using System.Collections.Generic;
using UnityEngine;

namespace Unbound.Utils
{
    /// <summary>
    /// Pools Texture2D instances keyed by dimensions, format, and mipmap flag
    /// to avoid GPU memory fragmentation during infinite world streaming.
    /// </summary>
    public sealed class Texture2DPool
    {
        private readonly struct Key : System.IEquatable<Key>
        {
            public readonly int Width;
            public readonly int Height;
            public readonly TextureFormat Format;
            public readonly bool MipChain;

            public Key(int width, int height, TextureFormat format, bool mipChain)
            {
                Width = width;
                Height = height;
                Format = format;
                MipChain = mipChain;
            }

            public bool Equals(Key other) =>
                Width == other.Width && Height == other.Height &&
                Format == other.Format && MipChain == other.MipChain;

            public override bool Equals(object obj) => obj is Key other && Equals(other);

            public override int GetHashCode() => System.HashCode.Combine(Width, Height, Format, MipChain);
        }

        private readonly Dictionary<Key, Stack<Texture2D>> _pools = new();
        private readonly int _maxPerBucket;

        public Texture2DPool(int maxPerBucket = 24)
        {
            _maxPerBucket = maxPerBucket;
        }

        public Texture2D Rent(int width, int height, TextureFormat format = TextureFormat.RGBA32, bool mipChain = false, bool linear = true)
        {
            var key = new Key(width, height, format, mipChain);
            if (_pools.TryGetValue(key, out var stack))
            {
                while (stack.Count > 0)
                {
                    Texture2D tex = stack.Pop();
                    if (tex != null) return tex;
                }
            }

            var created = new Texture2D(width, height, format, mipChain, linear)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            return created;
        }

        public void Return(Texture2D texture)
        {
            if (texture == null) return;

            var key = new Key(texture.width, texture.height, texture.format, texture.mipmapCount > 1);
            if (!_pools.TryGetValue(key, out var stack))
            {
                stack = new Stack<Texture2D>(8);
                _pools[key] = stack;
            }

            if (stack.Count >= _maxPerBucket)
            {
                DestroyTexture(texture);
                return;
            }

            stack.Push(texture);
        }

        public void Clear()
        {
            foreach (var kvp in _pools)
            {
                while (kvp.Value.Count > 0)
                {
                    Texture2D tex = kvp.Value.Pop();
                    if (tex != null) DestroyTexture(tex);
                }
            }
            _pools.Clear();
        }

        private static void DestroyTexture(Texture2D tex)
        {
            if (Application.isPlaying)
                Object.Destroy(tex);
            else
                Object.DestroyImmediate(tex);
        }
    }
}
