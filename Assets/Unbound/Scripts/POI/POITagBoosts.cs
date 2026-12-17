using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unbound.POI
{
    /// <summary>
    /// Serializable tag-to-weight affinity table boosting or suppressing POI
    /// placement in specific biomes or POIAreas (e.g. "Forest" -> 2.0, "Coast" -> 0.0).
    /// </summary>
    [Serializable]
    public sealed class POITagBoosts
    {
        [Serializable]
        public struct Entry
        {
            public string Tag;
            [Min(0f)] public float Multiplier;
        }

        [SerializeField] private List<Entry> _entries = new();

        public IReadOnlyList<Entry> Entries => _entries;

        public float EvaluateMultiplier(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return 1f;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (string.Equals(_entries[i].Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    return _entries[i].Multiplier;
                }
            }
            return 1f;
        }

        public void SetBoost(string tag, float multiplier)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (string.Equals(_entries[i].Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    var e = _entries[i];
                    e.Multiplier = Mathf.Max(0f, multiplier);
                    _entries[i] = e;
                    return;
                }
            }
            _entries.Add(new Entry { Tag = tag, Multiplier = Mathf.Max(0f, multiplier) });
        }
    }
}
