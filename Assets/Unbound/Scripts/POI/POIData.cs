using UnityEngine;
using Unbound.Common;

namespace Unbound.POI
{
    /// <summary>
    /// ScriptableObject blueprint describing a Point of Interest (village, ruin, camp,
    /// landmark) that stamps a flattened gameplay pad and connects to the road network.
    /// </summary>
    [CreateAssetMenu(fileName = "NewPOIData", menuName = "Unbound/POI Data")]
    public sealed class POIData : ScriptableObject
    {
        [Header("Identity")]
        public string DisplayName = "Outpost";
        public string[] Tags = { "Settlement" };

        [Header("Terrain Footprint")]
        [Min(2f)] public float FlatRadius = 16f;
        [Min(2f)] public float BlendFalloff = 14f;
        public FloatRange AllowedElevation = new FloatRange(0.15f, 0.72f);
        [Range(0f, 60f)] public float MaxTerrainSlope = 22f;

        [Header("Connectivity & Spawning")]
        [Min(0f)] public float BaseWeight = 1f;
        public bool ConnectWithRoads = true;
        public GameObject Prefab;
        public POITagBoosts TagBoosts = new();

        public float TotalRadius => FlatRadius + BlendFalloff;
    }
}
