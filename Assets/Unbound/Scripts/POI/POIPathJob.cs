using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using Unbound.Utils;

namespace Unbound.POI
{
    /// <summary>
    /// Unity IJob performing slope-aware A* pathfinding on a coarse terrain elevation grid
    /// to connect neighboring POIs with walkable, gameplay-ready roads.
    /// </summary>
    public struct POIPathJob : IJob
    {
        [Unity.Collections.ReadOnly] public NativeArray<float> HeightGrid;
        public int GridWidth;
        public int GridHeight;
        public Vector2Int StartCell;
        public Vector2Int EndCell;
        public float WaterLevel;
        public float SlopePenalty;
        public float WaterPenalty;

        public NativeList<Vector2Int> ResultPath;

        private static readonly int[] Dx = { -1, 1, 0, 0, -1, 1, -1, 1 };
        private static readonly int[] Dz = { 0, 0, -1, 1, -1, -1, 1, 1 };
        private static readonly float[] StepCost = { 1f, 1f, 1f, 1f, 1.4142f, 1.4142f, 1.4142f, 1.4142f };

        public void Execute()
        {
            ResultPath.Clear();
            int total = GridWidth * GridHeight;
            if (total <= 0) return;

            var gScore = new NativeArray<float>(total, Allocator.Temp);
            var cameFrom = new NativeArray<int>(total, Allocator.Temp);
            var closed = new NativeArray<byte>(total, Allocator.Temp);

            for (int i = 0; i < total; i++)
            {
                gScore[i] = float.MaxValue;
                cameFrom[i] = -1;
            }

            int startIdx = ToIndex(StartCell.x, StartCell.y);
            int endIdx = ToIndex(EndCell.x, EndCell.y);
            if (startIdx < 0 || startIdx >= total || endIdx < 0 || endIdx >= total)
            {
                gScore.Dispose();
                cameFrom.Dispose();
                closed.Dispose();
                return;
            }

            // Simple open list using NativeList (fast & Burst-safe for coarse macro grids)
            var openNodes = new NativeList<int>(64, Allocator.Temp);
            var fScores = new NativeArray<float>(total, Allocator.Temp);
            for (int i = 0; i < total; i++) fScores[i] = float.MaxValue;

            gScore[startIdx] = 0f;
            fScores[startIdx] = Heuristic(StartCell.x, StartCell.y, EndCell.x, EndCell.y);
            openNodes.Add(startIdx);

            int maxIterations = total * 2;
            int iterations = 0;
            bool found = false;

            while (openNodes.Length > 0 && iterations++ < maxIterations)
            {
                int bestPos = 0;
                int current = openNodes[0];
                float bestF = fScores[current];

                for (int i = 1; i < openNodes.Length; i++)
                {
                    int candidate = openNodes[i];
                    if (fScores[candidate] < bestF)
                    {
                        bestF = fScores[candidate];
                        current = candidate;
                        bestPos = i;
                    }
                }

                openNodes.RemoveAtSwapBack(bestPos);
                if (closed[current] != 0) continue;
                closed[current] = 1;

                if (current == endIdx)
                {
                    found = true;
                    break;
                }

                int cx = current % GridWidth;
                int cz = current / GridWidth;
                float curH = HeightGrid[current];

                for (int dir = 0; dir < 8; dir++)
                {
                    int nx = cx + Dx[dir];
                    int nz = cz + Dz[dir];
                    if (nx < 0 || nx >= GridWidth || nz < 0 || nz >= GridHeight) continue;

                    int nIdx = nz * GridWidth + nx;
                    if (closed[nIdx] != 0) continue;

                    float nH = HeightGrid[nIdx];
                    float dh = Mathf.Abs(nH - curH);
                    float cost = StepCost[dir] + dh * SlopePenalty;
                    if (nH < WaterLevel) cost += WaterPenalty;

                    float tentativeG = gScore[current] + cost;
                    if (tentativeG < gScore[nIdx])
                    {
                        cameFrom[nIdx] = current;
                        gScore[nIdx] = tentativeG;
                        fScores[nIdx] = tentativeG + Heuristic(nx, nz, EndCell.x, EndCell.y);
                        openNodes.Add(nIdx);
                    }
                }
            }

            if (found)
            {
                int trace = endIdx;
                while (trace != -1)
                {
                    ResultPath.Add(new Vector2Int(trace % GridWidth, trace / GridWidth));
                    trace = cameFrom[trace];
                }
            }

            openNodes.Dispose();
            fScores.Dispose();
            gScore.Dispose();
            cameFrom.Dispose();
            closed.Dispose();
        }

        private int ToIndex(int x, int z) => z * GridWidth + x;

        private static float Heuristic(int x0, int z0, int x1, int z1)
        {
            float dx = x1 - x0;
            float dz = z1 - z0;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
