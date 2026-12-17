using System;
using System.Collections.Generic;

namespace Unbound.Utils
{
    /// <summary>
    /// Allocation-free binary-heap min-priority queue used by WorldStreamer
    /// and POIPathJob (A* pathfinding).
    /// </summary>
    public sealed class PriorityQueue<TElement, TPriority> where TPriority : IComparable<TPriority>
    {
        private struct Entry
        {
            public TElement Element;
            public TPriority Priority;
        }

        private Entry[] _heap;
        private int _count;

        public int Count => _count;

        public PriorityQueue(int initialCapacity = 32)
        {
            _heap = new Entry[Math.Max(4, initialCapacity)];
            _count = 0;
        }

        public void Enqueue(TElement element, TPriority priority)
        {
            if (_count == _heap.Length)
            {
                Array.Resize(ref _heap, _heap.Length * 2);
            }

            _heap[_count] = new Entry { Element = element, Priority = priority };
            SiftUp(_count);
            _count++;
        }

        public TElement Dequeue()
        {
            if (_count == 0) throw new InvalidOperationException("PriorityQueue is empty.");

            TElement result = _heap[0].Element;
            _count--;
            if (_count > 0)
            {
                _heap[0] = _heap[_count];
                SiftDown(0);
            }
            _heap[_count] = default;
            return result;
        }

        public bool TryDequeue(out TElement element, out TPriority priority)
        {
            if (_count == 0)
            {
                element = default;
                priority = default;
                return false;
            }

            element = _heap[0].Element;
            priority = _heap[0].Priority;
            _count--;
            if (_count > 0)
            {
                _heap[0] = _heap[_count];
                SiftDown(0);
            }
            _heap[_count] = default;
            return true;
        }

        public TElement Peek()
        {
            if (_count == 0) throw new InvalidOperationException("PriorityQueue is empty.");
            return _heap[0].Element;
        }

        public void Clear()
        {
            Array.Clear(_heap, 0, _count);
            _count = 0;
        }

        private void SiftUp(int index)
        {
            while (index > 0)
            {
                int parent = (index - 1) >> 1;
                if (_heap[index].Priority.CompareTo(_heap[parent].Priority) >= 0) break;
                (_heap[index], _heap[parent]) = (_heap[parent], _heap[index]);
                index = parent;
            }
        }

        private void SiftDown(int index)
        {
            while (true)
            {
                int left = (index << 1) + 1;
                if (left >= _count) break;

                int right = left + 1;
                int smallest = (right < _count && _heap[right].Priority.CompareTo(_heap[left].Priority) < 0)
                    ? right
                    : left;

                if (_heap[index].Priority.CompareTo(_heap[smallest].Priority) <= 0) break;
                (_heap[index], _heap[smallest]) = (_heap[smallest], _heap[index]);
                index = smallest;
            }
        }
    }
}
