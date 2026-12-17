using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using Unbound.Common;

namespace Unbound.Corner4
{
    /// <summary>
    /// Registry of BiomeProfiles indexed by BiomeType, with ready-to-use default presets
    /// and zero-allocation NativeArray baking for Burst heightmap & horizon jobs.
    /// </summary>
    [CreateAssetMenu(fileName = "BiomeDatabase", menuName = "Unbound/Biome Database")]
    public sealed class BiomeDatabase : ScriptableObject
    {
        public const int BiomeCount = 6;

        [SerializeField] private List<BiomeProfile> _profiles = new();

        public IReadOnlyList<BiomeProfile> Profiles => _profiles;

        public BiomeProfile GetProfile(BiomeType type)
        {
            for (int i = 0; i < _profiles.Count; i++)
            {
                BiomeProfile p = _profiles[i];
                if (p != null && p.BiomeType == type) return p;
            }
            return null;
        }

        public void SetProfiles(List<BiomeProfile> profiles)
        {
            _profiles.Clear();
            if (profiles != null) _profiles.AddRange(profiles);
        }

        public BiomeProfileData[] BuildLookupArray()
        {
            var table = new BiomeProfileData[BiomeCount];
            for (int i = 0; i < BiomeCount; i++)
            {
                BiomeProfile profile = GetProfile((BiomeType)i);
                table[i] = profile != null
                    ? BiomeProfileData.FromProfile(profile)
                    : GetDefaultData((BiomeType)i);
            }
            return table;
        }

        public NativeArray<BiomeProfileData> ToNativeArray(Allocator allocator)
        {
            BiomeProfileData[] managed = BuildLookupArray();
            var native = new NativeArray<BiomeProfileData>(BiomeCount, allocator);
            for (int i = 0; i < BiomeCount; i++)
            {
                native[i] = managed[i];
            }
            return native;
        }

        public static List<BiomeProfile> CreateDefaultPresetInstances()
        {
            return new List<BiomeProfile>(BiomeCount)
            {
                BiomeProfile.CreatePreset(
                    BiomeType.Coast, "Coast", 0.55f, 0.85f, 0.10f, 0.05f,
                    new Color(0.76f, 0.70f, 0.52f, 1f), new Color(0.46f, 0.44f, 0.40f, 1f), new Color(0.82f, 0.78f, 0.68f, 1f),
                    0.35f, new FloatRange(0.02f, 0.20f)),
                BiomeProfile.CreatePreset(
                    BiomeType.Plains, "Plains", 0.75f, 0.90f, 0.15f, 0.12f,
                    new Color(0.36f, 0.56f, 0.24f, 1f), new Color(0.45f, 0.42f, 0.36f, 1f), new Color(0.62f, 0.64f, 0.50f, 1f),
                    0.85f, new FloatRange(0.16f, 0.42f)),
                BiomeProfile.CreatePreset(
                    BiomeType.Forest, "Forest", 0.95f, 1.05f, 0.25f, 0.18f,
                    new Color(0.20f, 0.40f, 0.18f, 1f), new Color(0.36f, 0.35f, 0.32f, 1f), new Color(0.48f, 0.54f, 0.44f, 1f),
                    1.60f, new FloatRange(0.18f, 0.52f)),
                BiomeProfile.CreatePreset(
                    BiomeType.Highlands, "Highlands", 1.25f, 1.15f, 0.55f, 0.45f,
                    new Color(0.34f, 0.44f, 0.26f, 1f), new Color(0.40f, 0.39f, 0.38f, 1f), new Color(0.72f, 0.74f, 0.76f, 1f),
                    0.70f, new FloatRange(0.38f, 0.72f)),
                BiomeProfile.CreatePreset(
                    BiomeType.Alpine, "Alpine", 1.55f, 1.30f, 0.85f, 0.55f,
                    new Color(0.48f, 0.50f, 0.52f, 1f), new Color(0.34f, 0.35f, 0.38f, 1f), new Color(0.92f, 0.95f, 0.98f, 1f),
                    0.25f, new FloatRange(0.64f, 1.00f)),
                BiomeProfile.CreatePreset(
                    BiomeType.Desert, "Desert", 0.85f, 0.75f, 0.35f, 0.30f,
                    new Color(0.82f, 0.66f, 0.42f, 1f), new Color(0.66f, 0.46f, 0.30f, 1f), new Color(0.88f, 0.76f, 0.56f, 1f),
                    0.15f, new FloatRange(0.15f, 0.55f))
            };
        }

        public static BiomeProfileData GetDefaultData(BiomeType type)
        {
            return type switch
            {
                BiomeType.Coast => new BiomeProfileData
                {
                    DetailAmplitudeScale = 0.55f, FrequencyScale = 0.85f, RidgeWeight = 0.10f, TerraceStrength = 0.05f,
                    GroundTint = new Color(0.76f, 0.70f, 0.52f, 1f), CliffTint = new Color(0.46f, 0.44f, 0.40f, 1f),
                    PeakTint = new Color(0.82f, 0.78f, 0.68f, 1f), VegetationDensityMultiplier = 0.35f
                },
                BiomeType.Forest => new BiomeProfileData
                {
                    DetailAmplitudeScale = 0.95f, FrequencyScale = 1.05f, RidgeWeight = 0.25f, TerraceStrength = 0.18f,
                    GroundTint = new Color(0.20f, 0.40f, 0.18f, 1f), CliffTint = new Color(0.36f, 0.35f, 0.32f, 1f),
                    PeakTint = new Color(0.48f, 0.54f, 0.44f, 1f), VegetationDensityMultiplier = 1.60f
                },
                BiomeType.Highlands => new BiomeProfileData
                {
                    DetailAmplitudeScale = 1.25f, FrequencyScale = 1.15f, RidgeWeight = 0.55f, TerraceStrength = 0.45f,
                    GroundTint = new Color(0.34f, 0.44f, 0.26f, 1f), CliffTint = new Color(0.40f, 0.39f, 0.38f, 1f),
                    PeakTint = new Color(0.72f, 0.74f, 0.76f, 1f), VegetationDensityMultiplier = 0.70f
                },
                BiomeType.Alpine => new BiomeProfileData
                {
                    DetailAmplitudeScale = 1.55f, FrequencyScale = 1.30f, RidgeWeight = 0.85f, TerraceStrength = 0.55f,
                    GroundTint = new Color(0.48f, 0.50f, 0.52f, 1f), CliffTint = new Color(0.34f, 0.35f, 0.38f, 1f),
                    PeakTint = new Color(0.92f, 0.95f, 0.98f, 1f), VegetationDensityMultiplier = 0.25f
                },
                BiomeType.Desert => new BiomeProfileData
                {
                    DetailAmplitudeScale = 0.85f, FrequencyScale = 0.75f, RidgeWeight = 0.35f, TerraceStrength = 0.30f,
                    GroundTint = new Color(0.82f, 0.66f, 0.42f, 1f), CliffTint = new Color(0.66f, 0.46f, 0.30f, 1f),
                    PeakTint = new Color(0.88f, 0.76f, 0.56f, 1f), VegetationDensityMultiplier = 0.15f
                },
                _ => new BiomeProfileData
                {
                    DetailAmplitudeScale = 0.75f, FrequencyScale = 0.90f, RidgeWeight = 0.15f, TerraceStrength = 0.12f,
                    GroundTint = new Color(0.36f, 0.56f, 0.24f, 1f), CliffTint = new Color(0.45f, 0.42f, 0.36f, 1f),
                    PeakTint = new Color(0.62f, 0.64f, 0.50f, 1f), VegetationDensityMultiplier = 0.85f
                }
            };
        }
    }
}
