using System;
using UnityEngine;
using Unbound.Common;

namespace Unbound.Corner4
{
    /// <summary>
    /// Artist-editable ScriptableObject defining the terrain shaping, splat colors,
    /// vegetation density multiplier, and horizon impostor tint for a biome.
    /// </summary>
    [CreateAssetMenu(fileName = "BiomeProfile", menuName = "Unbound/Biome Profile")]
    public sealed class BiomeProfile : ScriptableObject
    {
        [Header("Identity")]
        public BiomeType BiomeType = BiomeType.Plains;
        public string DisplayName = "Plains";

        [Header("Terrain Shaping")]
        [Range(0f, 2f)] public float DetailAmplitudeScale = 1.0f;
        [Range(0.25f, 3f)] public float FrequencyScale = 1.0f;
        [Range(0f, 1f)] public float RidgeWeight = 0.25f;
        [Range(0f, 1f)] public float TerraceStrength = 0.2f;

        [Header("Visuals & Horizon Impostor")]
        public Color GroundTint = new Color(0.28f, 0.48f, 0.22f, 1f);
        public Color CliffTint = new Color(0.42f, 0.40f, 0.37f, 1f);
        public Color PeakTint = new Color(0.86f, 0.89f, 0.92f, 1f);

        [Header("Gameplay & Ecology")]
        [Range(0f, 2f)] public float VegetationDensityMultiplier = 1.0f;
        public FloatRange PreferredElevation = new FloatRange(0.15f, 0.55f);

        public static BiomeProfile CreatePreset(
            BiomeType type,
            string displayName,
            float detailAmpScale,
            float freqScale,
            float ridgeWeight,
            float terraceStrength,
            Color groundTint,
            Color cliffTint,
            Color peakTint,
            float vegDensity,
            FloatRange preferredElev)
        {
            var profile = CreateInstance<BiomeProfile>();
            profile.name = $"Biome_{displayName}";
            profile.BiomeType = type;
            profile.DisplayName = displayName;
            profile.DetailAmplitudeScale = detailAmpScale;
            profile.FrequencyScale = freqScale;
            profile.RidgeWeight = ridgeWeight;
            profile.TerraceStrength = terraceStrength;
            profile.GroundTint = groundTint;
            profile.CliffTint = cliffTint;
            profile.PeakTint = peakTint;
            profile.VegetationDensityMultiplier = vegDensity;
            profile.PreferredElevation = preferredElev;
            return profile;
        }
    }

    /// <summary>
    /// Burst-compatible blittable snapshot of a BiomeProfile for use inside IJobParallelFor.
    /// </summary>
    public struct BiomeProfileData
    {
        public float DetailAmplitudeScale;
        public float FrequencyScale;
        public float RidgeWeight;
        public float TerraceStrength;
        public Color GroundTint;
        public Color CliffTint;
        public Color PeakTint;
        public float VegetationDensityMultiplier;

        public static BiomeProfileData FromProfile(BiomeProfile profile)
        {
            if (profile == null)
            {
                return new BiomeProfileData
                {
                    DetailAmplitudeScale = 1f,
                    FrequencyScale = 1f,
                    RidgeWeight = 0.25f,
                    TerraceStrength = 0.2f,
                    GroundTint = new Color(0.28f, 0.48f, 0.22f, 1f),
                    CliffTint = new Color(0.42f, 0.40f, 0.37f, 1f),
                    PeakTint = new Color(0.86f, 0.89f, 0.92f, 1f),
                    VegetationDensityMultiplier = 1f
                };
            }

            return new BiomeProfileData
            {
                DetailAmplitudeScale = profile.DetailAmplitudeScale,
                FrequencyScale = profile.FrequencyScale,
                RidgeWeight = profile.RidgeWeight,
                TerraceStrength = profile.TerraceStrength,
                GroundTint = profile.GroundTint,
                CliffTint = profile.CliffTint,
                PeakTint = profile.PeakTint,
                VegetationDensityMultiplier = profile.VegetationDensityMultiplier
            };
        }
    }
}
