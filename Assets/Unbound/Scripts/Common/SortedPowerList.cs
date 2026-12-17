using System;
using System.Collections.Generic;

namespace Unbound.Common
{
    /// <summary>
    /// Weighted list maintaining cumulative weights for O(log N) binary-search
    /// sampling of biomes, POIs, and vegetation rules.
    /// </summary>
    public sealed class SortedPowerList<T>
    {
        private readonly List<T> _items = new();
        private readonly List<float> _cumulativeWeights = new();
        private float _totalWeight;

        public int Count => _items.Count;
        public float TotalWeight => _totalWeight;

        public void Add(T item, float weight)
        {
            if (weight <= 0f) return;
            _totalWeight += weight;
            _items.Add(item);
            _cumulativeWeights.Add(_totalWeight);
        }

        public T Sample(ref Rnd rnd)
        {
            if (_items.Count == 0) return default;
            return SampleNormalized(rnd.NextFloat());
        }

        public T SampleNormalized(float t01)
        {
            if (_items.Count == 0) return default;
            float target = Math.Clamp(t01, 0f, 0.999999f) * _totalWeight;

            int low = 0;
            int high = _cumulativeWeights.Count - 1;
            while (low < high)
            {
                int mid = (low + high) >> 1;
                if (_cumulativeWeights[mid] < target) low = mid + 1;
                else high = mid;
            }
            return _items[low];
        }

        public void Clear()
        {
            _items.Clear();
            _cumulativeWeights.Clear();
            _totalWeight = 0f;
        }
    }
}
