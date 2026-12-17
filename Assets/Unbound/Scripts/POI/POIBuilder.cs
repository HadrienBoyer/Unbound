using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using Unbound.Common;
using Unbound.Corner4;
using Unbound.Utils;

namespace Unbound.POI
{
    public readonly struct PlannedPOI
    {
        public readonly Vector3 WorldPosition;
        public readonly float TargetHeight01;
        public readonly float FlatRadius;
        public readonly float BlendFalloff;
        public readonly POIData Data;
        public readonly bool IsHandPlaced;

        public PlannedPOI(Vector3 worldPos, float targetHeight01, float flatRadius, float blendFalloff, POIData data, bool isHandPlaced)
        {
            WorldPosition = worldPos;
            TargetHeight01 = targetHeight01;
            FlatRadius = flatRadius;
            BlendFalloff = blendFalloff;
            Data = data;
            IsHandPlaced = isHandPlaced;
        }
    }

    public readonly struct RoadSegment
    {
        public readonly Vector2 StartXZ;
        public readonly Vector2 EndXZ;
        public readonly float HalfWidth;

        public RoadSegment(Vector2 startXZ, Vector2 endXZ, float halfWidth)
        {
            StartXZ = startXZ;
            EndXZ = endXZ;
            HalfWidth = halfWidth;
        }
    }

    /// <summary>
    /// Deterministically places procedural POIs per macro cell, merges hand-placed POIs,
    /// builds connecting road segments via POIPathJob, and stamps pads/roads into chunk heightmaps.
    /// </summary>
    public sealed class POIBuilder
    {
        private readonly int _worldSeed;
        private readonly float _macroCellSize;
        private readonly float _maxHeight;
        private readonly float _waterLevel01;
        private readonly float _roadHalfWidth;
        private readonly Corner4Field _corner4;
        private readonly IReadOnlyList<POIData> _catalog;

        private readonly Dictionary<Vector2Int, PlannedPOI?> _cellCache = new(128);
        private readonly Dictionary<(Vector2Int, Vector2Int), List<RoadSegment>> _roadCache = new(128);
        private readonly List<POI> _handPOIs = new(16);
        private readonly List<POIArea> _areas = new(16);
        private readonly object _lock = new();

        public POIBuilder(
            int worldSeed,
            float macroCellSize,
            float maxHeight,
            float waterLevel01,
            float roadHalfWidth,
            Corner4Field corner4,
            IReadOnlyList<POIData> catalog)
        {
            _worldSeed = worldSeed;
            _macroCellSize = Mathf.Max(64f, macroCellSize);
            _maxHeight = maxHeight;
            _waterLevel01 = waterLevel01;
            _roadHalfWidth = Mathf.Max(1.5f, roadHalfWidth);
            _corner4 = corner4;
            _catalog = catalog;
        }

        /// <summary>Snapshots hand-placed POIs and POIAreas on the main thread before async chunk builds.</summary>
        public void SyncSceneOverrides()
        {
            lock (_lock)
            {
                SceneCache.GetAll(_handPOIs);
                SceneCache.GetAll(_areas);
            }
        }

        public void CollectPOIsInBounds(Vector2 minXZ, Vector2 maxXZ, float margin, List<PlannedPOI> results)
        {
            results.Clear();

            Vector2 minM = minXZ - new Vector2(margin, margin);
            Vector2 maxM = maxXZ + new Vector2(margin, margin);

            int cx0 = Mathf.FloorToInt(minM.x / _macroCellSize);
            int cz0 = Mathf.FloorToInt(minM.y / _macroCellSize);
            int cx1 = Mathf.FloorToInt(maxM.x / _macroCellSize);
            int cz1 = Mathf.FloorToInt(maxM.y / _macroCellSize);

            lock (_lock)
            {
                for (int cz = cz0; cz <= cz1; cz++)
                {
                    for (int cx = cx0; cx <= cx1; cx++)
                    {
                        var poi = GetOrCreateCellPOI(new Vector2Int(cx, cz));
                        if (poi.HasValue)
                        {
                            results.Add(poi.Value);
                        }
                    }
                }

                // Merge hand-placed POIs from the scene
                for (int i = 0; i < _handPOIs.Count; i++)
                {
                    POI hp = _handPOIs[i];
                    if (hp == null) continue;
                    Vector3 p = hp.transform.position;
                    if (p.x >= minM.x && p.x <= maxM.x && p.z >= minM.y && p.z <= maxM.y)
                    {
                        float flatR = hp.Data != null ? hp.Data.FlatRadius : 14f;
                        float blend = hp.Data != null ? hp.Data.BlendFalloff : 12f;
                        float h01 = Mathf.Clamp01(p.y / Mathf.Max(1f, _maxHeight));
                        results.Add(new PlannedPOI(p, h01, flatR, blend, hp.Data, true));
                    }
                }
            }
        }

        public void CollectRoadsInBounds(Vector2 minXZ, Vector2 maxXZ, float margin, List<RoadSegment> results)
        {
            results.Clear();
            int cx0 = Mathf.FloorToInt((minXZ.x - margin) / _macroCellSize) - 1;
            int cz0 = Mathf.FloorToInt((minXZ.y - margin) / _macroCellSize) - 1;
            int cx1 = Mathf.FloorToInt((maxXZ.x + margin) / _macroCellSize) + 1;
            int cz1 = Mathf.FloorToInt((maxXZ.y + margin) / _macroCellSize) + 1;

            lock (_lock)
            {
                for (int cz = cz0; cz <= cz1; cz++)
                {
                    for (int cx = cx0; cx <= cx1; cx++)
                    {
                        var a = new Vector2Int(cx, cz);
                        AddRoadBetween(a, new Vector2Int(cx + 1, cz), results);
                        AddRoadBetween(a, new Vector2Int(cx, cz + 1), results);
                    }
                }
            }
        }

        private void AddRoadBetween(Vector2Int cellA, Vector2Int cellB, List<RoadSegment> target)
        {
            var poiA = GetOrCreateCellPOI(cellA);
            var poiB = GetOrCreateCellPOI(cellB);
            if (!poiA.HasValue || !poiB.HasValue) return;

            var key = (cellA, cellB);
            if (!_roadCache.TryGetValue(key, out var segments))
            {
                segments = BuildRoadSegments(poiA.Value.WorldPosition, poiB.Value.WorldPosition);
                _roadCache[key] = segments;
            }

            for (int i = 0; i < segments.Count; i++)
            {
                target.Add(segments[i]);
            }
        }

        private List<RoadSegment> BuildRoadSegments(Vector3 startWorld, Vector3 endWorld)
        {
            const int gridRes = 17;
            Vector2 min = new Vector2(Mathf.Min(startWorld.x, endWorld.x) - 32f, Mathf.Min(startWorld.z, endWorld.z) - 32f);
            Vector2 max = new Vector2(Mathf.Max(startWorld.x, endWorld.x) + 32f, Mathf.Max(startWorld.z, endWorld.z) + 32f);
            Vector2 span = max - min;

            var heights = new NativeArray<float>(gridRes * gridRes, Allocator.TempJob);
            for (int z = 0; z < gridRes; z++)
            {
                float wz = min.y + (z / (float)(gridRes - 1)) * span.y;
                for (int x = 0; x < gridRes; x++)
                {
                    float wx = min.x + (x / (float)(gridRes - 1)) * span.x;
                    heights[z * gridRes + x] = Corner4Evaluator.Sample(_corner4, wx, wz).BaseElevation;
                }
            }

            Vector2Int startCell = new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt(((startWorld.x - min.x) / span.x) * (gridRes - 1)), 0, gridRes - 1),
                Mathf.Clamp(Mathf.RoundToInt(((startWorld.z - min.y) / span.y) * (gridRes - 1)), 0, gridRes - 1)
            );
            Vector2Int endCell = new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt(((endWorld.x - min.x) / span.x) * (gridRes - 1)), 0, gridRes - 1),
                Mathf.Clamp(Mathf.RoundToInt(((endWorld.z - min.y) / span.y) * (gridRes - 1)), 0, gridRes - 1)
            );

            var pathCells = new NativeList<Vector2Int>(32, Allocator.TempJob);
            var job = new POIPathJob
            {
                HeightGrid = heights,
                GridWidth = gridRes,
                GridHeight = gridRes,
                StartCell = startCell,
                EndCell = endCell,
                WaterLevel = _waterLevel01,
                SlopePenalty = 24f,
                WaterPenalty = 40f,
                ResultPath = pathCells
            };
            job.Run();

            var segments = new List<RoadSegment>(Mathf.Max(1, pathCells.Length));
            for (int i = 0; i < pathCells.Length - 1; i++)
            {
                Vector2Int c0 = pathCells[i];
                Vector2Int c1 = pathCells[i + 1];
                Vector2 p0 = new Vector2(min.x + (c0.x / (float)(gridRes - 1)) * span.x, min.y + (c0.y / (float)(gridRes - 1)) * span.y);
                Vector2 p1 = new Vector2(min.x + (c1.x / (float)(gridRes - 1)) * span.x, min.y + (c1.y / (float)(gridRes - 1)) * span.y);
                segments.Add(new RoadSegment(p0, p1, _roadHalfWidth));
            }

            heights.Dispose();
            pathCells.Dispose();
            return segments;
        }

        private PlannedPOI? GetOrCreateCellPOI(Vector2Int cell)
        {
            if (_cellCache.TryGetValue(cell, out var cached)) return cached;

            Rnd rnd = Rnd.FromChunk(cell, _worldSeed, salt: 4099);
            float margin = _macroCellSize * 0.22f;
            float wx = cell.x * _macroCellSize + rnd.NextFloat(margin, _macroCellSize - margin);
            float wz = cell.y * _macroCellSize + rnd.NextFloat(margin, _macroCellSize - margin);

            Corner4Sample sample = Corner4Evaluator.Sample(_corner4, wx, wz);
            if (sample.BaseElevation <= _waterLevel01 + 0.03f || sample.BaseElevation > 0.78f)
            {
                _cellCache[cell] = null;
                return null;
            }

            Vector3 worldPos = new Vector3(wx, sample.BaseElevation * _maxHeight, wz);

            // Check exclusion POIAreas
            for (int i = 0; i < _areas.Count; i++)
            {
                if (_areas[i] != null && _areas[i].ExcludeProceduralPOIs && _areas[i].ContainsXZ(worldPos))
                {
                    _cellCache[cell] = null;
                    return null;
                }
            }

            POIData chosen = PickPOIData(sample.DominantBiome.ToString(), sample.BaseElevation, ref rnd);
            float flatR = chosen != null ? chosen.FlatRadius : 14f;
            float blend = chosen != null ? chosen.BlendFalloff : 12f;

            var planned = new PlannedPOI(worldPos, sample.BaseElevation, flatR, blend, chosen, false);
            _cellCache[cell] = planned;
            return planned;
        }

        private POIData PickPOIData(string biomeTag, float elevation01, ref Rnd rnd)
        {
            if (_catalog == null || _catalog.Count == 0) return null;

            var weighted = new SortedPowerList<POIData>();
            for (int i = 0; i < _catalog.Count; i++)
            {
                POIData d = _catalog[i];
                if (d == null) continue;
                if (!d.AllowedElevation.Contains(elevation01)) continue;
                float weight = d.BaseWeight * (d.TagBoosts != null ? d.TagBoosts.EvaluateMultiplier(biomeTag) : 1f);
                weighted.Add(d, weight);
            }

            return weighted.Count > 0 ? weighted.Sample(ref rnd) : null;
        }

        public static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return Vector2.Distance(p, proj);
        }

        public void ClearCache()
        {
            lock (_lock)
            {
                _cellCache.Clear();
                _roadCache.Clear();
            }
        }
    }
}
