using System.Collections.Generic;
using UnityEngine;

namespace Unbound.Common
{
    /// <summary>
    /// O(1) 2D spatial hash grid for querying nearby POIs, road segments,
    /// exclusion zones, and props without scanning the entire world.
    /// </summary>
    public sealed class StaticSpatialGrid<T>
    {
        private readonly float _cellSize;
        private readonly float _invCellSize;
        private readonly Dictionary<Vector2Int, List<T>> _cells = new(128);

        public int CellCount => _cells.Count;

        public StaticSpatialGrid(float cellSize)
        {
            _cellSize = Mathf.Max(1f, cellSize);
            _invCellSize = 1f / _cellSize;
        }

        public Vector2Int ToCell(Vector2 position)
        {
            return new Vector2Int(
                Mathf.FloorToInt(position.x * _invCellSize),
                Mathf.FloorToInt(position.y * _invCellSize)
            );
        }

        public void Insert(Vector2 position, T item)
        {
            Vector2Int cell = ToCell(position);
            if (!_cells.TryGetValue(cell, out var list))
            {
                list = new List<T>(4);
                _cells[cell] = list;
            }
            list.Add(item);
        }

        public void InsertBounds(Vector2 min, Vector2 max, T item)
        {
            Vector2Int cMin = ToCell(min);
            Vector2Int cMax = ToCell(max);
            for (int y = cMin.y; y <= cMax.y; y++)
            {
                for (int x = cMin.x; x <= cMax.x; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (!_cells.TryGetValue(cell, out var list))
                    {
                        list = new List<T>(4);
                        _cells[cell] = list;
                    }
                    list.Add(item);
                }
            }
        }

        public void QueryRadius(Vector2 center, float radius, List<T> results)
        {
            results.Clear();
            Vector2 r = new Vector2(radius, radius);
            Vector2Int cMin = ToCell(center - r);
            Vector2Int cMax = ToCell(center + r);

            for (int y = cMin.y; y <= cMax.y; y++)
            {
                for (int x = cMin.x; x <= cMax.x; x++)
                {
                    if (_cells.TryGetValue(new Vector2Int(x, y), out var list))
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            results.Add(list[i]);
                        }
                    }
                }
            }
        }

        public void Clear() => _cells.Clear();
    }
}
