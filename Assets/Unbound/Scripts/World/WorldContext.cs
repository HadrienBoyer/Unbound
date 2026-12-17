using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using Unbound.Build;
using Unbound.Common;
using Unbound.Corner4;
using Unbound.POI;
using Unbound.Utils;

namespace Unbound.World
{
    [Serializable]
    public sealed class VegetationRule
    {
        public string Name = "Pine Tree";
        public GameObject Prefab;
        [Range(0f, 1f)] public float Density = 0.08f;
        public FloatRange ElevationRange = new FloatRange(0.16f, 0.72f);
        [Range(0f, 60f)] public float MaxSlopeDegrees = 28f;
        public FloatRange ScaleRange = new FloatRange(0.85f, 1.3f);
        public bool AvoidRoads = true;
    }

    [Serializable]
    public sealed class WorldSettings
    {
        [Header("Seed & Dimensions")]
        public int Seed = 1337;
        [DelayedRange(64f, 512f)] public float ChunkSize = 128f;
        [DelayedRange(40f, 600f)] public float MaxHeight = 180f;
        [Range(33, 513)] public int HeightmapResolution = 129;
        [Range(32, 512)] public int AlphamapResolution = 128;

        [Header("Corner4 Macro World & Biomes")]
        [Inline] public BiomeDatabase BiomeDatabase;
        [DelayedRange(64f, 1024f)] public float MacroCellSize = 256f;
        [Range(0f, 0.4f)] public float WaterLevel01 = 0.14f;
        [Range(0.001f, 0.02f)] public float DetailFrequency = 0.0065f;
        [Range(0f, 0.5f)] public float DetailAmplitude = 0.22f;
        [Range(1, 6)] public int NoiseOctaves = 4;

        [Header("POIs & Roads")]
        public bool EnablePOIsAndRoads = true;
        [DelayedRange(2f, 12f)] public float RoadHalfWidth = 4.5f;
        public List<POIData> POICatalog = new();

        [Header("Rendering & Props")]
        public Material TerrainMaterial;
        public Material HorizonImpostorMaterial;
        public TerrainLayer[] TerrainLayers;
        public List<VegetationRule> VegetationRules = new();
    }

    /// <summary>
    /// Central runtime context shared across WorldStreamer, WorldBuildPipeline,
    /// Corner4, POIBuilder, and ManualEditOverlay.
    /// </summary>
    public sealed class WorldContext : IDisposable
    {
        public WorldSettings Settings { get; }
        public Corner4Field Corner4 { get; }
        public POIBuilder POIBuilder { get; }
        public ManualEditOverlay ManualEdits { get; }
        public TerrainDataPool TerrainDataPool { get; }
        public Texture2DPool Texture2DPool { get; }
        public StringFlagMapper FlagMapper { get; }
        public WorldEvents Events { get; }
        public BiomeProfileData[] ManagedBiomes { get; }
        public NativeArray<BiomeProfileData> NativeBiomes { get; private set; }

        public WorldContext(WorldSettings settings, ManualEditOverlay manualEdits, WorldEvents events)
        {
            Settings = settings ?? new WorldSettings();
            ManualEdits = manualEdits ?? new ManualEditOverlay();
            Events = events ?? new WorldEvents();
            FlagMapper = new StringFlagMapper();

            ManagedBiomes = Settings.BiomeDatabase != null
                ? Settings.BiomeDatabase.BuildLookupArray()
                : BuildDefaultBiomeTable();

            NativeBiomes = new NativeArray<BiomeProfileData>(ManagedBiomes.Length, Allocator.Persistent);
            for (int i = 0; i < ManagedBiomes.Length; i++)
            {
                NativeBiomes[i] = ManagedBiomes[i];
            }

            Corner4 = new Corner4Field(Settings.Seed, Settings.MacroCellSize);
            POIBuilder = new POIBuilder(
                Settings.Seed,
                Settings.MacroCellSize,
                Settings.MaxHeight,
                Settings.WaterLevel01,
                Settings.RoadHalfWidth,
                Corner4,
                Settings.POICatalog
            );

            TerrainDataPool = new TerrainDataPool(
                Settings.HeightmapResolution,
                Settings.AlphamapResolution,
                new Vector3(Settings.ChunkSize, Settings.MaxHeight, Settings.ChunkSize),
                Settings.TerrainLayers
            );

            Texture2DPool = new Texture2DPool();
        }

        public void Dispose()
        {
            POIBuilder.ClearCache();
            TerrainDataPool.Clear();
            Texture2DPool.Clear();
            if (NativeBiomes.IsCreated)
            {
                NativeBiomes.Dispose();
            }
        }

        private static BiomeProfileData[] BuildDefaultBiomeTable()
        {
            var table = new BiomeProfileData[BiomeDatabase.BiomeCount];
            for (int i = 0; i < BiomeDatabase.BiomeCount; i++)
            {
                table[i] = BiomeDatabase.GetDefaultData((BiomeType)i);
            }
            return table;
        }
    }
}
