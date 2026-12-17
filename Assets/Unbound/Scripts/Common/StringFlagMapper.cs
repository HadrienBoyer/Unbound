using System;
using System.Collections.Generic;

namespace Unbound.Common
{
    /// <summary>
    /// Maps string tags (e.g., "Forest", "Village", "Road", "Alpine") to 64-bit
    /// bitmasks for fast, allocation-free biome & POI compatibility checks.
    /// </summary>
    public sealed class StringFlagMapper
    {
        private readonly Dictionary<string, int> _tagToBit = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _bitToTag = new(64);

        public int TagCount => _bitToTag.Count;

        public ulong GetOrAddMask(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return 0UL;

            if (_tagToBit.TryGetValue(tag, out int bit))
            {
                return 1UL << bit;
            }

            if (_bitToTag.Count >= 64)
            {
                throw new InvalidOperationException("StringFlagMapper supports at most 64 distinct tags.");
            }

            bit = _bitToTag.Count;
            _tagToBit[tag] = bit;
            _bitToTag.Add(tag);
            return 1UL << bit;
        }

        public ulong GetMask(IReadOnlyList<string> tags)
        {
            if (tags == null) return 0UL;
            ulong mask = 0UL;
            for (int i = 0; i < tags.Count; i++)
            {
                mask |= GetOrAddMask(tags[i]);
            }
            return mask;
        }

        public bool TryGetBit(string tag, out int bit) => _tagToBit.TryGetValue(tag, out bit);

        public string GetTagName(int bit) => (bit >= 0 && bit < _bitToTag.Count) ? _bitToTag[bit] : string.Empty;
    }
}
