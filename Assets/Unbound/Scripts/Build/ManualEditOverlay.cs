using System;
using System.Collections.Generic;
using UnityEngine;
using Unbound.Utils;

namespace Unbound.Build
{
    /// <summary>
    /// Stores sparse, persistent hand-edits (sculpt height deltas, custom paint overrides)
    /// per chunk coordinate so an endless procedural world remains 100% editable by hand
    /// without baking gigabytes of terrain data.
    /// </summary>
    [Serializable]
    public sealed class ManualEditOverlay
    {
        [Serializable]
        public struct HeightDelta
        {
            public int Index;
            public float Delta;
        }

        [Serializable]
        public sealed class ChunkEditRecord
        {
            public Vector2Int Coord;
            public int Resolution;
            public List<HeightDelta> HeightDeltas = new();
        }

        [SerializeField] private List<ChunkEditRecord> _serializedRecords = new();
        private readonly Dictionary<Vector2Int, ChunkEditRecord> _lookup = new();
        private bool _lookupDirty = true;

        public int EditedChunkCount
        {
            get
            {
                EnsureLookup();
                return _lookup.Count;
            }
        }

        public bool HasEdits(Vector2Int coord)
        {
            EnsureLookup();
            return _lookup.TryGetValue(coord, out var rec) && rec.HeightDeltas.Count > 0;
        }

        public int RecordHeightDeltas(Vector2Int coord, float[,] baseline, float[,] current, int resolution, float epsilon = 0.00005f)
        {
            EnsureLookup();

            if (!_lookup.TryGetValue(coord, out var record))
            {
                record = new ChunkEditRecord { Coord = coord, Resolution = resolution };
                _lookup[coord] = record;
                _serializedRecords.Add(record);
            }

            record.Resolution = resolution;
            record.HeightDeltas.Clear();

            for (int y = 0; y < resolution; y++)
            {
                int row = y * resolution;
                for (int x = 0; x < resolution; x++)
                {
                    float delta = current[y, x] - baseline[y, x];
                    if (Mathf.Abs(delta) > epsilon)
                    {
                        record.HeightDeltas.Add(new HeightDelta { Index = row + x, Delta = delta });
                    }
                }
            }

            if (record.HeightDeltas.Count == 0)
            {
                _lookup.Remove(coord);
                _serializedRecords.Remove(record);
            }

            return record.HeightDeltas.Count;
        }

        public bool ApplyHeightEdits(Vector2Int coord, MapWrapper<float> heightmap)
        {
            EnsureLookup();
            if (!_lookup.TryGetValue(coord, out var record) || record.HeightDeltas.Count == 0)
                return false;

            if (record.Resolution != heightmap.Width || record.Resolution != heightmap.Height)
                return false;

            float[] data = heightmap.Data;
            for (int i = 0; i < record.HeightDeltas.Count; i++)
            {
                HeightDelta hd = record.HeightDeltas[i];
                if (hd.Index >= 0 && hd.Index < data.Length)
                {
                    data[hd.Index] = Mathf.Clamp01(data[hd.Index] + hd.Delta);
                }
            }

            return true;
        }

        public void ClearChunk(Vector2Int coord)
        {
            EnsureLookup();
            if (_lookup.TryGetValue(coord, out var record))
            {
                _lookup.Remove(coord);
                _serializedRecords.Remove(record);
            }
        }

        public IReadOnlyList<ChunkEditRecord> Records => _serializedRecords;

        public void ReplaceAllRecords(List<ChunkEditRecord> records)
        {
            _serializedRecords.Clear();
            if (records != null)
            {
                _serializedRecords.AddRange(records);
            }
            _lookupDirty = true;
            EnsureLookup();
        }

        public void ClearAll()
        {
            _lookup.Clear();
            _serializedRecords.Clear();
            _lookupDirty = false;
        }

        private void EnsureLookup()
        {
            if (!_lookupDirty) return;
            _lookupDirty = false;
            _lookup.Clear();
            for (int i = 0; i < _serializedRecords.Count; i++)
            {
                var rec = _serializedRecords[i];
                if (rec != null) _lookup[rec.Coord] = rec;
            }
        }
    }
}
