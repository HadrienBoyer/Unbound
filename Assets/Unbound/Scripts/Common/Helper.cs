using UnityEngine;
using Unbound.Utils;

namespace Unbound.Common
{
    /// <summary>
    /// Public gameplay and editor utility helpers for querying Unbound worlds.
    /// </summary>
    public static class Helper
    {
        public static Vector2Int GetChunkCoord(Vector3 worldPosition, float chunkSize) =>
            InternalHelper.WorldToChunkCoord(worldPosition, chunkSize);

        public static Vector3 GetChunkWorldCenter(Vector2Int chunkCoord, float chunkSize) =>
            new Vector3((chunkCoord.x + 0.5f) * chunkSize, 0f, (chunkCoord.y + 0.5f) * chunkSize);

        public static float SampleTerrainHeight(Vector3 worldPosition)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;

                Vector3 origin = t.transform.position;
                Vector3 size = t.terrainData.size;
                if (worldPosition.x >= origin.x && worldPosition.x <= origin.x + size.x &&
                    worldPosition.z >= origin.z && worldPosition.z <= origin.z + size.z)
                {
                    return t.SampleHeight(worldPosition) + origin.y;
                }
            }
            return worldPosition.y;
        }

        public static Vector3 SampleTerrainNormal(Vector3 worldPosition)
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;

                Vector3 origin = t.transform.position;
                Vector3 size = t.terrainData.size;
                if (worldPosition.x >= origin.x && worldPosition.x <= origin.x + size.x &&
                    worldPosition.z >= origin.z && worldPosition.z <= origin.z + size.z)
                {
                    float nx = (worldPosition.x - origin.x) / size.x;
                    float nz = (worldPosition.z - origin.z) / size.z;
                    return t.terrainData.GetInterpolatedNormal(nx, nz);
                }
            }
            return Vector3.up;
        }

        public static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
