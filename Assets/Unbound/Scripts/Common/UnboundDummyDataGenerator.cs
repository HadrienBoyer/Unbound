#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unbound.Corner4;
using Unbound.POI;
using Unbound.Quests;
using Unbound.Rendering;
using Unbound.World;

namespace Unbound.Common
{
    public enum DummyBiomePreset
    {
        TemperateDefault = 0,
        FrozenNorth = 1,
        SunscorchedFrontier = 2
    }

    /// <summary>
    /// Generates a comprehensive set of procedural dummy assets (3 biome databases / 18 biome profiles,
    /// 4 seamless terrain layers, URP materials, 10 vegetation/prop prefabs, 12 POI prefabs & POIData,
    /// 15 quests & QuestDatabase, and a Volumetric Fog VolumeProfile) and wires up a playable UNBOUND
    /// world in a single click.
    /// </summary>
    public static class UnboundDummyDataGenerator
    {
        public const string RootFolder = "Assets/Unbound/Content/DummyData";
        private const string BiomesFolder = RootFolder + "/Biomes";
        private const string TerrainFolder = RootFolder + "/Terrain";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string VegetationPrefabsFolder = RootFolder + "/Prefabs/Vegetation";
        private const string POIPrefabsFolder = RootFolder + "/Prefabs/POIs";
        private const string POIDataFolder = RootFolder + "/POIs";
        private const string QuestsFolder = RootFolder + "/Quests";
        private const string VolumeFolder = RootFolder + "/Volume";

        public sealed class DummyDataBundle
        {
            public BiomeDatabase DefaultBiomeDatabase;
            public BiomeDatabase FrozenBiomeDatabase;
            public BiomeDatabase AridBiomeDatabase;
            public TerrainLayer[] TerrainLayers;
            public Material TerrainMaterial;
            public Material HorizonMaterial;
            public Material WaterMaterial;
            public Material GrassMaterial;
            public List<VegetationRule> VegetationRules;
            public List<POIData> POICatalog;
            public QuestDatabase QuestDatabase;
            public VolumeProfile VolumeProfile;

            public BiomeDatabase GetBiomeDatabase(DummyBiomePreset preset)
            {
                return preset switch
                {
                    DummyBiomePreset.FrozenNorth => FrozenBiomeDatabase != null ? FrozenBiomeDatabase : DefaultBiomeDatabase,
                    DummyBiomePreset.SunscorchedFrontier => AridBiomeDatabase != null ? AridBiomeDatabase : DefaultBiomeDatabase,
                    _ => DefaultBiomeDatabase
                };
            }
        }

        /// <summary>
        /// One-click full setup: generates all dummy assets, creates or updates the Unbound World
        /// in the active scene, wires all references (including QuestTracker), sets up camera/sun/volume/sample POIs,
        /// and triggers an immediate world rebuild.
        /// </summary>
        public static WorldStreamer OneClickSetupDemoWorld(
            bool forceRegenerateAssets = false,
            DummyBiomePreset biomePreset = DummyBiomePreset.TemperateDefault)
        {
            DummyDataBundle bundle = GenerateAllDummyData(forceRegenerateAssets);

            // 1. Find or create WorldStreamer root
            WorldStreamer streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();

            GameObject worldGo;
            if (streamer == null)
            {
                worldGo = new GameObject("Unbound World");
                Undo.RegisterCreatedObjectUndo(worldGo, "One-Click Setup Unbound World");
                streamer = worldGo.AddComponent<WorldStreamer>();
            }
            else
            {
                worldGo = streamer.gameObject;
                Undo.RecordObject(worldGo, "One-Click Setup Unbound World");
            }

            // Ensure companion components
            WorldStreamerInEditor editorStreamer = worldGo.GetComponent<WorldStreamerInEditor>();
            if (editorStreamer == null) editorStreamer = Undo.AddComponent<WorldStreamerInEditor>(worldGo);
            editorStreamer.StreamInEditor = true;

            GrassIndirectRenderer grass = worldGo.GetComponent<GrassIndirectRenderer>();
            if (grass == null) grass = Undo.AddComponent<GrassIndirectRenderer>(worldGo);

            WaterSystem water = worldGo.GetComponent<WaterSystem>();
            if (water == null) water = Undo.AddComponent<WaterSystem>(worldGo);

            QuestTracker quests = worldGo.GetComponent<QuestTracker>();
            if (quests == null) quests = Undo.AddComponent<QuestTracker>(worldGo);

            // 2. Apply dummy data to WorldStreamer, GrassIndirectRenderer, WaterSystem, and QuestTracker
            ApplyBundleToStreamer(streamer, bundle, biomePreset);
            WireGrassRenderer(grass, streamer, bundle.GrassMaterial);
            WireWaterSystem(water, streamer, bundle.WaterMaterial);
            WireQuestTracker(quests, bundle.QuestDatabase);

            // 3. Ensure Main Camera with GrassInteractor & nice overview position
            Camera cam = Camera.main;
            if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                Undo.RegisterCreatedObjectUndo(camGo, "Create Unbound Main Camera");
            }

            if (cam.GetComponent<GrassInteractor>() == null)
            {
                Undo.AddComponent<GrassInteractor>(cam.gameObject);
            }

            if (streamer.Target == null)
            {
                Undo.RecordObject(streamer, "Assign Camera Target");
                streamer.Target = cam.transform;
            }

            if (cam.transform.position.sqrMagnitude < 1f)
            {
                Undo.RecordObject(cam.transform, "Position Demo Camera");
                cam.transform.position = new Vector3(0f, 85f, -45f);
                cam.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
            }

            // 4. Ensure Directional Light (Sun)
            EnsureDirectionalLight();

            // 5. Ensure Global Volume with Unbound Volumetric Fog override
            EnsureGlobalVolume(bundle.VolumeProfile);

            // 6. Place sample hand-placed POI and POIArea if none exist yet
            EnsureSampleScenePOIs(bundle.POICatalog);

            // 7. Rebuild world immediately so chunks stream in Scene View
            EditorUtility.SetDirty(streamer);
            streamer.RebuildWorld();

            Selection.activeObject = worldGo;
            Debug.Log($"[Unbound] One-Click Demo World setup complete! Applied {bundle.POICatalog.Count} POIs, {bundle.VegetationRules.Count} vegetation rules, 3 biome databases, and {bundle.QuestDatabase.Quests.Count} quests.");
            return streamer;
        }

        /// <summary>
        /// Generates (or loads existing) dummy data assets under Assets/Unbound/Content/DummyData
        /// and applies them to the provided WorldStreamer (or the active scene's streamer if null).
        /// </summary>
        public static DummyDataBundle GenerateAndApplyDummyData(
            WorldStreamer targetStreamer = null,
            bool forceRegenerate = false,
            DummyBiomePreset biomePreset = DummyBiomePreset.TemperateDefault)
        {
            DummyDataBundle bundle = GenerateAllDummyData(forceRegenerate);

            WorldStreamer streamer = targetStreamer;
            if (streamer == null) streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();

            if (streamer != null)
            {
                ApplyBundleToStreamer(streamer, bundle, biomePreset);

                GrassIndirectRenderer grass = streamer.GetComponent<GrassIndirectRenderer>();
                if (grass != null) WireGrassRenderer(grass, streamer, bundle.GrassMaterial);

                WaterSystem water = streamer.GetComponent<WaterSystem>();
                if (water != null) WireWaterSystem(water, streamer, bundle.WaterMaterial);

                QuestTracker quests = streamer.GetComponent<QuestTracker>();
                if (quests == null) quests = Undo.AddComponent<QuestTracker>(streamer.gameObject);
                WireQuestTracker(quests, bundle.QuestDatabase);

                EditorUtility.SetDirty(streamer);
                streamer.RebuildWorld();
                Debug.Log($"[Unbound] Dummy data generated and applied to '{streamer.gameObject.name}' ({bundle.POICatalog.Count} POIs, {bundle.VegetationRules.Count} veg rules, {bundle.QuestDatabase.Quests.Count} quests).");
            }
            else
            {
                Debug.Log($"[Unbound] Dummy data generated in {RootFolder}. Create a WorldStreamer or run 'Tools/Unbound/Setup Demo World' to use it.");
            }

            return bundle;
        }

        public static void ApplyBiomePreset(WorldStreamer streamer, DummyBiomePreset preset)
        {
            if (streamer == null) return;
            DummyDataBundle bundle = GenerateAllDummyData(forceRegenerate: false);
            Undo.RecordObject(streamer, $"Switch Biome Preset ({preset})");
            streamer.Settings.BiomeDatabase = bundle.GetBiomeDatabase(preset);
            EditorUtility.SetDirty(streamer);
            streamer.RebuildWorld();
        }

        public static DummyDataBundle GenerateAllDummyData(bool forceRegenerate = false)
        {
            EnsureFolders();

            DummyDataBundle bundle;
            AssetDatabase.StartAssetEditing();
            try
            {
                // 1. Biomes (3 complete databases = 18 BiomeProfiles)
                BiomeDatabase defaultBiomeDb = CreateOrLoadDefaultBiomeDatabase(forceRegenerate);
                BiomeDatabase frozenBiomeDb = CreateOrLoadFrozenBiomeDatabase(forceRegenerate);
                BiomeDatabase aridBiomeDb = CreateOrLoadAridBiomeDatabase(forceRegenerate);

                // 2. Shared URP Materials (World + Props)
                Material terrainMat = CreateOrLoadMaterial(
                    $"{MaterialsFolder}/Mat_UnboundTerrain.mat",
                    "Universal Render Pipeline/Terrain/Lit",
                    "Standard",
                    forceRegenerate,
                    null);

                Material horizonMat = CreateOrLoadMaterial(
                    $"{MaterialsFolder}/Mat_UnboundHorizon.mat",
                    "Unbound/HorizonImpostor",
                    "Universal Render Pipeline/Lit",
                    forceRegenerate,
                    null);

                Material waterMat = CreateOrLoadMaterial(
                    $"{MaterialsFolder}/Mat_UnboundWater.mat",
                    "Unbound/Water",
                    "Universal Render Pipeline/Lit",
                    forceRegenerate,
                    null);

                Material grassMat = CreateOrLoadMaterial(
                    $"{MaterialsFolder}/Mat_UnboundGrass.mat",
                    "Unbound/GrassInstanced",
                    "Universal Render Pipeline/Lit",
                    forceRegenerate,
                    mat => mat.EnableKeyword("UNBOUND_INDIRECT_INSTANCING"));

                Material barkMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyBark.mat", new Color(0.32f, 0.21f, 0.13f, 1f), 0.15f, forceRegenerate);
                Material birchBarkMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyBirchBark.mat", new Color(0.86f, 0.85f, 0.80f, 1f), 0.2f, forceRegenerate);
                Material deadWoodMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyDeadWood.mat", new Color(0.28f, 0.25f, 0.22f, 1f), 0.1f, forceRegenerate);
                Material pineMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFoliagePine.mat", new Color(0.14f, 0.34f, 0.16f, 1f), 0.1f, forceRegenerate);
                Material oakMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFoliageOak.mat", new Color(0.26f, 0.48f, 0.19f, 1f), 0.12f, forceRegenerate);
                Material birchLeafMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFoliageBirch.mat", new Color(0.68f, 0.72f, 0.22f, 1f), 0.15f, forceRegenerate);
                Material cactusMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyCactus.mat", new Color(0.22f, 0.49f, 0.24f, 1f), 0.18f, forceRegenerate);
                Material shrubMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyShrub.mat", new Color(0.32f, 0.52f, 0.22f, 1f), 0.15f, forceRegenerate);
                Material flowerMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFlower.mat", new Color(0.92f, 0.72f, 0.22f, 1f), 0.2f, forceRegenerate);
                Material rockMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyRock.mat", new Color(0.46f, 0.45f, 0.44f, 1f), 0.22f, forceRegenerate);
                Material woodMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyWood.mat", new Color(0.48f, 0.33f, 0.19f, 1f), 0.2f, forceRegenerate);
                Material stoneMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyStone.mat", new Color(0.58f, 0.57f, 0.54f, 1f), 0.25f, forceRegenerate);
                Material sandstoneMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummySandstone.mat", new Color(0.82f, 0.70f, 0.48f, 1f), 0.2f, forceRegenerate);
                Material roofMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyRoof.mat", new Color(0.56f, 0.24f, 0.17f, 1f), 0.18f, forceRegenerate);
                Material banditClothMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyBanditCloth.mat", new Color(0.62f, 0.14f, 0.14f, 1f), 0.12f, forceRegenerate);
                Material tentMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyTent.mat", new Color(0.82f, 0.75f, 0.60f, 1f), 0.1f, forceRegenerate);
                Material whitePaintMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyWhitePaint.mat", new Color(0.92f, 0.92f, 0.90f, 1f), 0.3f, forceRegenerate);
                Material hayMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyHay.mat", new Color(0.85f, 0.73f, 0.32f, 1f), 0.1f, forceRegenerate);
                Material oasisWaterMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyOasisPool.mat", new Color(0.14f, 0.68f, 0.74f, 1f), 0.85f, forceRegenerate);
                Material beaconMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyBeacon.mat", new Color(0.25f, 0.85f, 1.0f, 1f), 0.8f, forceRegenerate, emissionColor: new Color(0.25f, 0.85f, 1.0f, 1f) * 1.8f);
                Material crystalMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyCrystal.mat", new Color(0.58f, 0.35f, 0.96f, 1f), 0.85f, forceRegenerate, emissionColor: new Color(0.55f, 0.32f, 0.95f, 1f) * 1.4f);
                Material fireMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFire.mat", new Color(1.0f, 0.52f, 0.12f, 1f), 0.6f, forceRegenerate, emissionColor: new Color(1.0f, 0.45f, 0.1f, 1f) * 2.2f);

                // 3. Volume Profile with VolumetricFogVolume
                VolumeProfile volumeProfile = CreateOrLoadVolumeProfile(forceRegenerate);

                // 4. 10 Vegetation & Prop Prefabs + Rules
                GameObject pinePrefab = CreateOrLoadPineTreePrefab(barkMat, pineMat, forceRegenerate);
                GameObject oakPrefab = CreateOrLoadOakTreePrefab(barkMat, oakMat, forceRegenerate);
                GameObject birchPrefab = CreateOrLoadBirchTreePrefab(birchBarkMat, birchLeafMat, forceRegenerate);
                GameObject deadTreePrefab = CreateOrLoadDeadTreePrefab(deadWoodMat, forceRegenerate);
                GameObject cactusPrefab = CreateOrLoadCactusPrefab(cactusMat, forceRegenerate);
                GameObject boulderPrefab = CreateOrLoadBoulderPrefab(rockMat, forceRegenerate);
                GameObject mossyRockPrefab = CreateOrLoadMossyRockPrefab(rockMat, shrubMat, forceRegenerate);
                GameObject shrubPrefab = CreateOrLoadShrubPrefab(shrubMat, forceRegenerate);
                GameObject flowerPrefab = CreateOrLoadWildflowerPrefab(shrubMat, flowerMat, forceRegenerate);
                GameObject crystalPrefab = CreateOrLoadCrystalClusterPrefab(rockMat, crystalMat, forceRegenerate);

                var vegetationRules = new List<VegetationRule>
                {
                    new VegetationRule { Name = "Pine Tree", Prefab = pinePrefab, Density = 0.22f, ElevationRange = new FloatRange(0.24f, 0.72f), MaxSlopeDegrees = 28f, ScaleRange = new FloatRange(0.85f, 1.45f), AvoidRoads = true },
                    new VegetationRule { Name = "Oak Tree", Prefab = oakPrefab, Density = 0.15f, ElevationRange = new FloatRange(0.16f, 0.46f), MaxSlopeDegrees = 22f, ScaleRange = new FloatRange(0.85f, 1.35f), AvoidRoads = true },
                    new VegetationRule { Name = "Birch Tree", Prefab = birchPrefab, Density = 0.14f, ElevationRange = new FloatRange(0.18f, 0.50f), MaxSlopeDegrees = 24f, ScaleRange = new FloatRange(0.80f, 1.30f), AvoidRoads = true },
                    new VegetationRule { Name = "Dead Tree", Prefab = deadTreePrefab, Density = 0.05f, ElevationRange = new FloatRange(0.45f, 0.78f), MaxSlopeDegrees = 35f, ScaleRange = new FloatRange(0.75f, 1.25f), AvoidRoads = true },
                    new VegetationRule { Name = "Desert Cactus", Prefab = cactusPrefab, Density = 0.06f, ElevationRange = new FloatRange(0.15f, 0.34f), MaxSlopeDegrees = 18f, ScaleRange = new FloatRange(0.75f, 1.30f), AvoidRoads = true },
                    new VegetationRule { Name = "Boulder", Prefab = boulderPrefab, Density = 0.14f, ElevationRange = new FloatRange(0.14f, 0.88f), MaxSlopeDegrees = 45f, ScaleRange = new FloatRange(0.70f, 1.80f), AvoidRoads = true },
                    new VegetationRule { Name = "Mossy Rock", Prefab = mossyRockPrefab, Density = 0.10f, ElevationRange = new FloatRange(0.16f, 0.56f), MaxSlopeDegrees = 34f, ScaleRange = new FloatRange(0.75f, 1.45f), AvoidRoads = true },
                    new VegetationRule { Name = "Shrub", Prefab = shrubPrefab, Density = 0.26f, ElevationRange = new FloatRange(0.15f, 0.55f), MaxSlopeDegrees = 30f, ScaleRange = new FloatRange(0.75f, 1.35f), AvoidRoads = true },
                    new VegetationRule { Name = "Wildflower Patch", Prefab = flowerPrefab, Density = 0.20f, ElevationRange = new FloatRange(0.16f, 0.44f), MaxSlopeDegrees = 22f, ScaleRange = new FloatRange(0.80f, 1.40f), AvoidRoads = true },
                    new VegetationRule { Name = "Crystal Cluster", Prefab = crystalPrefab, Density = 0.05f, ElevationRange = new FloatRange(0.58f, 0.92f), MaxSlopeDegrees = 42f, ScaleRange = new FloatRange(0.75f, 1.50f), AvoidRoads = true }
                };

                // 5. 12 POI Prefabs & POIData ScriptableObjects
                GameObject outpostPrefab = CreateOrLoadOutpostPrefab(woodMat, roofMat, stoneMat, fireMat, forceRegenerate);
                GameObject villagePrefab = CreateOrLoadVillagePrefab(woodMat, roofMat, stoneMat, tentMat, forceRegenerate);
                GameObject citadelPrefab = CreateOrLoadCitadelPrefab(stoneMat, roofMat, banditClothMat, beaconMat, forceRegenerate);
                GameObject ruinsPrefab = CreateOrLoadRuinsPrefab(stoneMat, beaconMat, forceRegenerate);
                GameObject campPrefab = CreateOrLoadCampPrefab(tentMat, woodMat, fireMat, forceRegenerate);
                GameObject banditPrefab = CreateOrLoadBanditCampPrefab(woodMat, banditClothMat, fireMat, forceRegenerate);
                GameObject shrinePrefab = CreateOrLoadShrinePrefab(stoneMat, beaconMat, forceRegenerate);
                GameObject lighthousePrefab = CreateOrLoadLighthousePrefab(whitePaintMat, roofMat, fireMat, woodMat, forceRegenerate);
                GameObject windmillPrefab = CreateOrLoadWindmillPrefab(stoneMat, woodMat, roofMat, hayMat, forceRegenerate);
                GameObject minePrefab = CreateOrLoadMinePrefab(woodMat, rockMat, crystalMat, forceRegenerate);
                GameObject stoneCirclePrefab = CreateOrLoadStoneCirclePrefab(stoneMat, crystalMat, forceRegenerate);
                GameObject oasisPrefab = CreateOrLoadOasisPrefab(sandstoneMat, oasisWaterMat, barkMat, oakMat, forceRegenerate);

                var poiCatalog = new List<POIData>
                {
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Outpost.asset", "Frontier Outpost", new[] { "Settlement", "Outpost" }, 18f, 16f, new FloatRange(0.17f, 0.58f), 22f, 1.2f, true, outpostPrefab, new[] { ("Plains", 1.8f), ("Forest", 1.3f), ("Coast", 1.1f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Village.asset", "Riverbend Village", new[] { "Settlement", "Village", "Hub" }, 24f, 18f, new FloatRange(0.16f, 0.48f), 18f, 1.0f, true, villagePrefab, new[] { ("Plains", 2.2f), ("Coast", 1.5f), ("Forest", 1.2f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Citadel.asset", "Highland Citadel", new[] { "Fortress", "Citadel", "Landmark" }, 26f, 20f, new FloatRange(0.36f, 0.76f), 28f, 0.75f, true, citadelPrefab, new[] { ("Highlands", 2.4f), ("Alpine", 1.8f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Ruins.asset", "Ancient Ruins", new[] { "Landmark", "Ruins", "Mystery" }, 16f, 14f, new FloatRange(0.20f, 0.78f), 28f, 1.0f, true, ruinsPrefab, new[] { ("Highlands", 2.0f), ("Desert", 1.8f), ("Alpine", 1.3f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Camp.asset", "Wayfarer Camp", new[] { "Camp", "Settlement" }, 12f, 12f, new FloatRange(0.15f, 0.62f), 24f, 1.1f, true, campPrefab, new[] { ("Forest", 1.7f), ("Plains", 1.4f), ("Coast", 1.3f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_BanditCamp.asset", "Raider Encampment", new[] { "Camp", "Bandit", "Hostile" }, 16f, 14f, new FloatRange(0.18f, 0.65f), 26f, 0.95f, false, banditPrefab, new[] { ("Forest", 1.8f), ("Highlands", 1.6f), ("Desert", 1.4f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Shrine.asset", "Skyline Shrine", new[] { "Landmark", "Shrine", "Mystery" }, 14f, 14f, new FloatRange(0.35f, 0.88f), 32f, 0.85f, true, shrinePrefab, new[] { ("Alpine", 2.2f), ("Highlands", 1.8f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_Lighthouse.asset", "Coastal Lighthouse", new[] { "Landmark", "Lighthouse", "Coast" }, 14f, 14f, new FloatRange(0.14f, 0.28f), 26f, 1.1f, true, lighthousePrefab, new[] { ("Coast", 3.0f), ("Plains", 0.5f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_WindmillFarm.asset", "Golden Windmill", new[] { "Settlement", "Farm" }, 18f, 15f, new FloatRange(0.16f, 0.45f), 18f, 1.05f, true, windmillPrefab, new[] { ("Plains", 2.4f), ("Coast", 1.1f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_MineEntrance.asset", "Ironvein Mine", new[] { "Mine", "Resource" }, 15f, 14f, new FloatRange(0.30f, 0.78f), 34f, 0.95f, true, minePrefab, new[] { ("Highlands", 2.2f), ("Alpine", 1.7f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_StoneCircle.asset", "Druid Stone Circle", new[] { "Landmark", "StoneCircle", "Mystery" }, 15f, 14f, new FloatRange(0.20f, 0.64f), 24f, 0.85f, false, stoneCirclePrefab, new[] { ("Forest", 2.3f), ("Highlands", 1.4f) }, forceRegenerate),
                    CreateOrLoadPOIData($"{POIDataFolder}/POI_DesertOasis.asset", "Mirage Oasis", new[] { "Oasis", "Settlement", "Landmark" }, 18f, 16f, new FloatRange(0.15f, 0.52f), 20f, 1.1f, true, oasisPrefab, new[] { ("Desert", 3.2f) }, forceRegenerate)
                };

                // 6. 15 Rich Dummy Quests & QuestDatabase
                QuestDatabase questDb = CreateOrLoadQuestDatabase(forceRegenerate);

                // 7. Seamless Procedural Terrain Layer Textures
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Ground.png", new Color(0.27f, 0.44f, 0.19f), new Color(0.37f, 0.54f, 0.25f), 11, 8f, forceRegenerate);
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Cliff.png", new Color(0.34f, 0.33f, 0.32f), new Color(0.50f, 0.48f, 0.45f), 23, 14f, forceRegenerate);
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Alpine.png", new Color(0.78f, 0.83f, 0.88f), new Color(0.95f, 0.97f, 1.00f), 37, 10f, forceRegenerate);
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Road.png", new Color(0.47f, 0.39f, 0.29f), new Color(0.60f, 0.52f, 0.40f), 53, 18f, forceRegenerate);

                bundle = new DummyDataBundle
                {
                    DefaultBiomeDatabase = defaultBiomeDb,
                    FrozenBiomeDatabase = frozenBiomeDb,
                    AridBiomeDatabase = aridBiomeDb,
                    TerrainMaterial = terrainMat,
                    HorizonMaterial = horizonMat,
                    WaterMaterial = waterMat,
                    GrassMaterial = grassMat,
                    VegetationRules = vegetationRules,
                    POICatalog = poiCatalog,
                    QuestDatabase = questDb,
                    VolumeProfile = volumeProfile
                };
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            bundle.TerrainLayers = FinalizeTerrainLayers(forceRegenerate);
            return bundle;
        }

        private static TerrainLayer[] FinalizeTerrainLayers(bool forceRegenerate)
        {
            var layers = new TerrainLayer[4];
            layers[0] = CreateOrLoadTerrainLayer($"{TerrainFolder}/TL_0_Ground.terrainlayer", $"{TerrainFolder}/Tex_Ground.png", new Vector2(18f, 18f), 0.10f, forceRegenerate);
            layers[1] = CreateOrLoadTerrainLayer($"{TerrainFolder}/TL_1_Cliff.terrainlayer", $"{TerrainFolder}/Tex_Cliff.png", new Vector2(22f, 22f), 0.18f, forceRegenerate);
            layers[2] = CreateOrLoadTerrainLayer($"{TerrainFolder}/TL_2_Alpine.terrainlayer", $"{TerrainFolder}/Tex_Alpine.png", new Vector2(24f, 24f), 0.30f, forceRegenerate);
            layers[3] = CreateOrLoadTerrainLayer($"{TerrainFolder}/TL_3_Road.terrainlayer", $"{TerrainFolder}/Tex_Road.png", new Vector2(10f, 10f), 0.12f, forceRegenerate);
            AssetDatabase.SaveAssets();
            return layers;
        }

        public static void ApplyBundleToStreamer(
            WorldStreamer streamer,
            DummyDataBundle bundle,
            DummyBiomePreset biomePreset = DummyBiomePreset.TemperateDefault)
        {
            if (streamer == null || bundle == null) return;

            if (bundle.TerrainLayers == null || bundle.TerrainLayers.Length < 4 || bundle.TerrainLayers[0] == null)
            {
                bundle.TerrainLayers = FinalizeTerrainLayers(false);
            }

            Undo.RecordObject(streamer, "Apply Unbound Dummy Data");
            WorldSettings s = streamer.Settings;
            s.BiomeDatabase = bundle.GetBiomeDatabase(biomePreset);
            s.TerrainLayers = bundle.TerrainLayers;
            s.TerrainMaterial = bundle.TerrainMaterial;
            s.HorizonImpostorMaterial = bundle.HorizonMaterial;
            s.EnablePOIsAndRoads = true;

            s.VegetationRules.Clear();
            if (bundle.VegetationRules != null)
            {
                s.VegetationRules.AddRange(bundle.VegetationRules);
            }

            s.POICatalog.Clear();
            if (bundle.POICatalog != null)
            {
                s.POICatalog.AddRange(bundle.POICatalog);
            }

            EditorUtility.SetDirty(streamer);
        }

        private static void WireGrassRenderer(GrassIndirectRenderer grass, WorldStreamer streamer, Material grassMat)
        {
            if (grass == null) return;
            var so = new SerializedObject(grass);
            so.FindProperty("_streamer").objectReferenceValue = streamer;
            if (grassMat != null) so.FindProperty("_grassMaterial").objectReferenceValue = grassMat;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(grass);
        }

        private static void WireWaterSystem(WaterSystem water, WorldStreamer streamer, Material waterMat)
        {
            if (water == null) return;
            var so = new SerializedObject(water);
            so.FindProperty("_streamer").objectReferenceValue = streamer;
            if (waterMat != null) so.FindProperty("_waterMaterial").objectReferenceValue = waterMat;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(water);
        }

        private static void WireQuestTracker(QuestTracker tracker, QuestDatabase questDb)
        {
            if (tracker == null || questDb == null) return;
            Undo.RecordObject(tracker, "Assign Dummy QuestDatabase");
            tracker.Database = questDb;
            EditorUtility.SetDirty(tracker);
        }

        private static void EnsureDirectionalLight()
        {
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional) return;
            }

            var sunGo = new GameObject("Directional Light (Sun)");
            Light light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.95f, 0.86f, 1f);
            light.intensity = 1.4f;
            light.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            Undo.RegisterCreatedObjectUndo(sunGo, "Create Unbound Sun Light");
        }

        private static void EnsureGlobalVolume(VolumeProfile profile)
        {
            if (profile == null) return;

            Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] != null && volumes[i].isGlobal && volumes[i].sharedProfile == profile)
                    return;
            }

            var volGo = new GameObject("Unbound Global Volume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            Undo.RegisterCreatedObjectUndo(volGo, "Create Unbound Global Volume");
        }

        private static void EnsureSampleScenePOIs(List<POIData> catalog)
        {
            if (catalog == null || catalog.Count == 0) return;

            if (Object.FindAnyObjectByType<Unbound.POI.POI>() == null)
            {
                var poiGo = new GameObject("Sample Hand-Placed Village");
                poiGo.transform.position = new Vector3(64f, 0f, 64f);
                var poi = poiGo.AddComponent<Unbound.POI.POI>();
                poi.Data = catalog.Count > 1 ? catalog[1] : catalog[0];
                poi.IsHandPlaced = true;
                Undo.RegisterCreatedObjectUndo(poiGo, "Create Sample Hand-Placed POI");
            }

            if (Object.FindAnyObjectByType<POIArea>() == null)
            {
                var areaGo = new GameObject("Sample POI Area (Sacred Valley)");
                areaGo.transform.position = new Vector3(-96f, 0f, 96f);
                var area = areaGo.AddComponent<POIArea>();
                var so = new SerializedObject(area);
                so.FindProperty("_radius").floatValue = 75f;
                so.FindProperty("_excludeProceduralPOIs").boolValue = true;
                so.ApplyModifiedProperties();
                Undo.RegisterCreatedObjectUndo(areaGo, "Create Sample POI Area");
            }
        }

        #region Biome Databases (18 Profiles / 3 Presets)

        private static BiomeDatabase CreateOrLoadDefaultBiomeDatabase(bool forceRegenerate)
        {
            return CreateOrLoadBiomeDatabase(
                $"{BiomesFolder}/DefaultBiomeDatabase.asset",
                $"{BiomesFolder}/Temperate",
                BiomeDatabase.CreateDefaultPresetInstances(),
                forceRegenerate);
        }

        private static BiomeDatabase CreateOrLoadFrozenBiomeDatabase(bool forceRegenerate)
        {
            var presets = new List<BiomeProfile>(BiomeDatabase.BiomeCount)
            {
                BiomeProfile.CreatePreset(BiomeType.Coast, "FrozenCoast", 0.60f, 0.90f, 0.18f, 0.08f, new Color(0.62f, 0.68f, 0.74f, 1f), new Color(0.36f, 0.42f, 0.48f, 1f), new Color(0.90f, 0.94f, 0.98f, 1f), 0.15f, new FloatRange(0.02f, 0.20f)),
                BiomeProfile.CreatePreset(BiomeType.Plains, "TundraPlains", 0.80f, 0.95f, 0.20f, 0.14f, new Color(0.72f, 0.78f, 0.82f, 1f), new Color(0.42f, 0.46f, 0.50f, 1f), new Color(0.94f, 0.97f, 1.00f, 1f), 0.35f, new FloatRange(0.16f, 0.44f)),
                BiomeProfile.CreatePreset(BiomeType.Forest, "BorealTaiga", 1.00f, 1.05f, 0.32f, 0.22f, new Color(0.32f, 0.44f, 0.38f, 1f), new Color(0.34f, 0.38f, 0.42f, 1f), new Color(0.86f, 0.91f, 0.95f, 1f), 1.35f, new FloatRange(0.18f, 0.54f)),
                BiomeProfile.CreatePreset(BiomeType.Highlands, "FrostCrags", 1.35f, 1.20f, 0.68f, 0.50f, new Color(0.56f, 0.62f, 0.68f, 1f), new Color(0.32f, 0.36f, 0.44f, 1f), new Color(0.94f, 0.97f, 1.00f, 1f), 0.35f, new FloatRange(0.36f, 0.74f)),
                BiomeProfile.CreatePreset(BiomeType.Alpine, "GlacierPeaks", 1.65f, 1.35f, 0.92f, 0.60f, new Color(0.76f, 0.84f, 0.92f, 1f), new Color(0.38f, 0.46f, 0.58f, 1f), new Color(0.97f, 0.99f, 1.00f, 1f), 0.10f, new FloatRange(0.60f, 1.00f)),
                BiomeProfile.CreatePreset(BiomeType.Desert, "IceWastes", 0.90f, 0.80f, 0.40f, 0.35f, new Color(0.84f, 0.90f, 0.96f, 1f), new Color(0.52f, 0.62f, 0.72f, 1f), new Color(0.96f, 0.98f, 1.00f, 1f), 0.05f, new FloatRange(0.15f, 0.55f))
            };

            return CreateOrLoadBiomeDatabase(
                $"{BiomesFolder}/BiomeDB_FrozenNorth.asset",
                $"{BiomesFolder}/FrozenNorth",
                presets,
                forceRegenerate);
        }

        private static BiomeDatabase CreateOrLoadAridBiomeDatabase(bool forceRegenerate)
        {
            var presets = new List<BiomeProfile>(BiomeDatabase.BiomeCount)
            {
                BiomeProfile.CreatePreset(BiomeType.Coast, "SaltFlats", 0.45f, 0.80f, 0.08f, 0.10f, new Color(0.86f, 0.80f, 0.66f, 1f), new Color(0.64f, 0.52f, 0.38f, 1f), new Color(0.94f, 0.90f, 0.82f, 1f), 0.12f, new FloatRange(0.02f, 0.22f)),
                BiomeProfile.CreatePreset(BiomeType.Plains, "GoldenSavanna", 0.75f, 0.88f, 0.18f, 0.16f, new Color(0.76f, 0.64f, 0.34f, 1f), new Color(0.58f, 0.44f, 0.28f, 1f), new Color(0.86f, 0.76f, 0.52f, 1f), 0.55f, new FloatRange(0.16f, 0.44f)),
                BiomeProfile.CreatePreset(BiomeType.Forest, "OasisGroves", 0.85f, 1.00f, 0.22f, 0.15f, new Color(0.42f, 0.54f, 0.26f, 1f), new Color(0.56f, 0.44f, 0.30f, 1f), new Color(0.78f, 0.68f, 0.48f, 1f), 1.15f, new FloatRange(0.16f, 0.46f)),
                BiomeProfile.CreatePreset(BiomeType.Highlands, "RedrockMesas", 1.30f, 1.10f, 0.62f, 0.72f, new Color(0.72f, 0.38f, 0.24f, 1f), new Color(0.54f, 0.26f, 0.18f, 1f), new Color(0.84f, 0.58f, 0.42f, 1f), 0.20f, new FloatRange(0.36f, 0.75f)),
                BiomeProfile.CreatePreset(BiomeType.Alpine, "ObsidianSpires", 1.55f, 1.25f, 0.88f, 0.62f, new Color(0.36f, 0.30f, 0.28f, 1f), new Color(0.24f, 0.20f, 0.20f, 1f), new Color(0.74f, 0.56f, 0.44f, 1f), 0.08f, new FloatRange(0.62f, 1.00f)),
                BiomeProfile.CreatePreset(BiomeType.Desert, "SunkenDunes", 0.95f, 0.72f, 0.42f, 0.25f, new Color(0.88f, 0.70f, 0.42f, 1f), new Color(0.72f, 0.48f, 0.28f, 1f), new Color(0.94f, 0.82f, 0.58f, 1f), 0.10f, new FloatRange(0.15f, 0.58f))
            };

            return CreateOrLoadBiomeDatabase(
                $"{BiomesFolder}/BiomeDB_SunscorchedFrontier.asset",
                $"{BiomesFolder}/Sunscorched",
                presets,
                forceRegenerate);
        }

        private static BiomeDatabase CreateOrLoadBiomeDatabase(
            string dbPath,
            string profileSubfolder,
            List<BiomeProfile> presets,
            bool forceRegenerate)
        {
            if (!Directory.Exists(profileSubfolder))
            {
                Directory.CreateDirectory(profileSubfolder);
            }

            BiomeDatabase existingDb = AssetDatabase.LoadAssetAtPath<BiomeDatabase>(dbPath);
            if (!forceRegenerate && existingDb != null && existingDb.Profiles != null && existingDb.Profiles.Count == BiomeDatabase.BiomeCount)
            {
                for (int i = 0; i < presets.Count; i++) Object.DestroyImmediate(presets[i]);
                return existingDb;
            }

            var savedProfiles = new List<BiomeProfile>(presets.Count);
            for (int i = 0; i < presets.Count; i++)
            {
                BiomeProfile preset = presets[i];
                string profilePath = $"{profileSubfolder}/{preset.name}.asset";
                BiomeProfile existing = AssetDatabase.LoadAssetAtPath<BiomeProfile>(profilePath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(preset, existing);
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(preset);
                    savedProfiles.Add(existing);
                }
                else
                {
                    AssetDatabase.CreateAsset(preset, profilePath);
                    savedProfiles.Add(preset);
                }
            }

            if (existingDb != null)
            {
                existingDb.SetProfiles(savedProfiles);
                EditorUtility.SetDirty(existingDb);
                return existingDb;
            }

            var db = ScriptableObject.CreateInstance<BiomeDatabase>();
            db.SetProfiles(savedProfiles);
            AssetDatabase.CreateAsset(db, dbPath);
            return db;
        }

        #endregion

        #region Quest Database (15 Rich Quests)

        private static QuestDatabase CreateOrLoadQuestDatabase(bool forceRegenerate)
        {
            string dbPath = $"{QuestsFolder}/DefaultQuestDatabase.asset";
            QuestDatabase existingDb = AssetDatabase.LoadAssetAtPath<QuestDatabase>(dbPath);
            if (!forceRegenerate && existingDb != null && existingDb.Quests != null && existingDb.Quests.Count >= 15)
            {
                return existingDb;
            }

            var quests = new List<QuestData>
            {
                CreateOrLoadQuest("quest_001_first_light", "First Light on the Frontier", "Report to the Frontier Outpost and light the watchtower signal.", QuestCategory.MainStory, QuestDifficulty.Easy, 1, BiomeType.Plains, new[] { "Outpost" }, 300, 120, "Scout Cloak",
                    new[] { Obj("Discover Frontier Outpost", QuestObjectiveType.DiscoverPOI, "Outpost", 1), Obj("Signal the Watchtower", QuestObjectiveType.Interact, "Outpost", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_002_riverbend_supplies", "Grain for Riverbend", "Escort a grain shipment from the Golden Windmill to Riverbend Village.", QuestCategory.Delivery, QuestDifficulty.Easy, 2, BiomeType.Plains, new[] { "Farm", "Village" }, 350, 180, "Baker's Satchel",
                    new[] { Obj("Collect Flour Crates at Golden Windmill", QuestObjectiveType.CollectItem, "Farm", 3), Obj("Deliver to Riverbend Village", QuestObjectiveType.DiscoverPOI, "Village", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_003_coastal_beacon", "Relight the Sea Beacon", "Storms extinguished the Coastal Lighthouse. Restore its flame before nightfall.", QuestCategory.MainStory, QuestDifficulty.Normal, 4, BiomeType.Coast, new[] { "Lighthouse" }, 500, 220, "Mariner's Lantern",
                    new[] { Obj("Reach the Coastal Lighthouse", QuestObjectiveType.DiscoverPOI, "Lighthouse", 1), Obj("Reignite the Lantern Dome", QuestObjectiveType.Interact, "Lighthouse", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_004_raider_bounty", "Clear the Raider Encampment", "Bandits have been ambushing trade roads from their forest hideout.", QuestCategory.Bounty, QuestDifficulty.Normal, 5, BiomeType.Forest, new[] { "Bandit", "Hostile" }, 650, 320, "Ironfang Blade",
                    new[] { Obj("Locate Raider Encampment", QuestObjectiveType.DiscoverPOI, "Bandit", 1), Obj("Defeat Raider Lieutenants", QuestObjectiveType.DefeatTarget, "Bandit", 4) }, forceRegenerate),

                CreateOrLoadQuest("quest_005_druid_whispers", "Whispers of the Stone Circle", "Investigate strange harmonic pulses echoing through the ancient forest stones.", QuestCategory.Mystery, QuestDifficulty.Normal, 6, BiomeType.Forest, new[] { "StoneCircle", "Mystery" }, 700, 260, "Verdant Sigil",
                    new[] { Obj("Find the Druid Stone Circle", QuestObjectiveType.DiscoverPOI, "StoneCircle", 1), Obj("Attune Standing Megaliths", QuestObjectiveType.Interact, "StoneCircle", 3) }, forceRegenerate),

                CreateOrLoadQuest("quest_006_wayfarer_escort", "Lost Wayfarers", "Track down missing scouts last seen near a Wayfarer Camp along the border road.", QuestCategory.Exploration, QuestDifficulty.Easy, 3, BiomeType.Forest, new[] { "Camp" }, 400, 150, "Trailblazer Boots",
                    new[] { Obj("Inspect Wayfarer Camp", QuestObjectiveType.DiscoverPOI, "Camp", 1), Obj("Recover Scout Journals", QuestObjectiveType.CollectItem, "Camp", 2) }, forceRegenerate),

                CreateOrLoadQuest("quest_007_ironvein_ore", "Deep Veins of Iron", "Gather raw arcane crystals and iron ore from the Ironvein Mine.", QuestCategory.Gathering, QuestDifficulty.Normal, 7, BiomeType.Highlands, new[] { "Mine", "Resource" }, 780, 400, "Masterwork Pickaxe",
                    new[] { Obj("Enter Ironvein Mine", QuestObjectiveType.DiscoverPOI, "Mine", 1), Obj("Mine Arcane Crystals", QuestObjectiveType.CollectItem, "Mine", 6) }, forceRegenerate),

                CreateOrLoadQuest("quest_008_highland_citadel", "Siege of Highland Citadel", "Break through the mountain pass and claim the banner of Highland Citadel.", QuestCategory.MainStory, QuestDifficulty.Hard, 12, BiomeType.Highlands, new[] { "Citadel", "Fortress" }, 1400, 750, "Aegis of the Peaks",
                    new[] { Obj("Approach Highland Citadel", QuestObjectiveType.DiscoverPOI, "Citadel", 1), Obj("Defeat the Citadel Warden", QuestObjectiveType.DefeatTarget, "Citadel", 1), Obj("Raise the Alliance Banner", QuestObjectiveType.Interact, "Citadel", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_009_ancient_runes", "Echoes of the Monolith", "Transcribe the forgotten script etched onto the Ancient Ruins monolith.", QuestCategory.Mystery, QuestDifficulty.Normal, 8, BiomeType.Highlands, new[] { "Ruins" }, 850, 340, "Scholar's Astrolabe",
                    new[] { Obj("Explore Ancient Ruins", QuestObjectiveType.DiscoverPOI, "Ruins", 1), Obj("Decode Rune Monolith", QuestObjectiveType.Interact, "Ruins", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_010_skyline_pilgrimage", "Pilgrimage to Skyline Shrine", "Ascend the alpine ridges and meditate before the crystal at Skyline Shrine.", QuestCategory.Exploration, QuestDifficulty.Hard, 14, BiomeType.Alpine, new[] { "Shrine" }, 1250, 500, "Frostwind Mantle",
                    new[] { Obj("Ascend Above Alpine Snowline", QuestObjectiveType.ReachElevation, "Alpine", 1), Obj("Activate Skyline Shrine", QuestObjectiveType.Interact, "Shrine", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_011_alpine_crystals", "Shattered Starlight", "Harvest pure starlight crystals growing along the highest alpine cliffs.", QuestCategory.Gathering, QuestDifficulty.Hard, 15, BiomeType.Alpine, new[] { "Shrine", "Mine" }, 1350, 620, "Starlight Prism",
                    new[] { Obj("Harvest Alpine Crystals", QuestObjectiveType.CollectItem, "Alpine", 8) }, forceRegenerate),

                CreateOrLoadQuest("quest_012_mirage_caravan", "Caravan of the Mirage", "Locate the hidden Mirage Oasis and resupply the stranded desert merchants.", QuestCategory.Delivery, QuestDifficulty.Normal, 9, BiomeType.Desert, new[] { "Oasis" }, 920, 460, "Sunweaver Scarf",
                    new[] { Obj("Discover Mirage Oasis", QuestObjectiveType.DiscoverPOI, "Oasis", 1), Obj("Deliver Water Skins", QuestObjectiveType.Interact, "Oasis", 3) }, forceRegenerate),

                CreateOrLoadQuest("quest_013_dune_relics", "Relics Beneath the Sand", "Uncover three sun-baked artifacts scattered around desert ruins.", QuestCategory.Mystery, QuestDifficulty.Hard, 11, BiomeType.Desert, new[] { "Ruins", "Oasis" }, 1150, 540, "Sunburst Relic",
                    new[] { Obj("Search Desert Ruins", QuestObjectiveType.DiscoverPOI, "Ruins", 1), Obj("Recover Sun Artifacts", QuestObjectiveType.CollectItem, "Ruins", 3) }, forceRegenerate),

                CreateOrLoadQuest("quest_014_coastal_salvage", "Wreckage on the Tide", "Salvage lost trade cargo along the coastline and return it to Riverbend.", QuestCategory.Gathering, QuestDifficulty.Easy, 3, BiomeType.Coast, new[] { "Coast", "Village" }, 420, 210, "Saltwater Compass",
                    new[] { Obj("Collect Drifting Cargo Crates", QuestObjectiveType.CollectItem, "Coast", 4), Obj("Return to Riverbend Village", QuestObjectiveType.DiscoverPOI, "Village", 1) }, forceRegenerate),

                CreateOrLoadQuest("quest_015_unbound_horizon", "Beyond the Unbound Horizon", "Unite all six regions by visiting a Landmark, a Fortress, and a Shrine across the endless world.", QuestCategory.MainStory, QuestDifficulty.Epic, 20, BiomeType.Alpine, new[] { "Landmark", "Fortress", "Shrine" }, 2500, 1500, "Crown of the Unbound",
                    new[] { Obj("Discover a Citadel Fortress", QuestObjectiveType.DiscoverPOI, "Fortress", 1), Obj("Discover an Ancient Shrine", QuestObjectiveType.DiscoverPOI, "Shrine", 1), Obj("Discover a Desert Oasis", QuestObjectiveType.DiscoverPOI, "Oasis", 1) }, forceRegenerate)
            };

            if (existingDb != null)
            {
                existingDb.SetQuests(quests);
                EditorUtility.SetDirty(existingDb);
                return existingDb;
            }

            var db = ScriptableObject.CreateInstance<QuestDatabase>();
            db.SetQuests(quests);
            AssetDatabase.CreateAsset(db, dbPath);
            return db;
        }

        private static QuestObjective Obj(string desc, QuestObjectiveType type, string tag, int count)
        {
            return new QuestObjective
            {
                Description = desc,
                Type = type,
                TargetTag = tag,
                RequiredCount = count
            };
        }

        private static QuestData CreateOrLoadQuest(
            string id,
            string title,
            string description,
            QuestCategory category,
            QuestDifficulty difficulty,
            int level,
            BiomeType biome,
            string[] poiTags,
            int xp,
            int gold,
            string rewardItem,
            QuestObjective[] objectives,
            bool forceRegenerate)
        {
            string path = $"{QuestsFolder}/{id}.asset";
            QuestData existing = AssetDatabase.LoadAssetAtPath<QuestData>(path);
            if (!forceRegenerate && existing != null) return existing;

            QuestData q = existing != null ? existing : ScriptableObject.CreateInstance<QuestData>();
            q.QuestId = id;
            q.Title = title;
            q.Description = description;
            q.Category = category;
            q.Difficulty = difficulty;
            q.RecommendedLevel = level;
            q.PreferredBiome = biome;
            q.TargetPOITags = poiTags;
            q.RewardXP = xp;
            q.RewardGold = gold;
            q.RewardItemName = rewardItem;
            q.Objectives = new List<QuestObjective>(objectives);

            if (existing == null)
            {
                AssetDatabase.CreateAsset(q, path);
            }
            else
            {
                EditorUtility.SetDirty(q);
            }

            return q;
        }

        #endregion

        #region Asset Creation Helpers

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                RootFolder,
                BiomesFolder,
                TerrainFolder,
                MaterialsFolder,
                VegetationPrefabsFolder,
                POIPrefabsFolder,
                POIDataFolder,
                QuestsFolder,
                VolumeFolder
            };

            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i]))
                {
                    Directory.CreateDirectory(dirs[i]);
                }
            }
        }

        private static Material CreateOrLoadMaterial(
            string assetPath,
            string primaryShaderName,
            string fallbackShaderName,
            bool forceRegenerate,
            System.Action<Material> configure)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (!forceRegenerate && existing != null) return existing;

            Shader shader = Shader.Find(primaryShaderName);
            if (shader == null && !string.IsNullOrEmpty(fallbackShaderName))
                shader = Shader.Find(fallbackShaderName);
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (existing != null)
            {
                if (shader != null) existing.shader = shader;
                configure?.Invoke(existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            var mat = new Material(shader);
            configure?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static Material CreateOrLoadLitColorMaterial(
            string assetPath,
            Color baseColor,
            float smoothness,
            bool forceRegenerate,
            Color? emissionColor = null)
        {
            return CreateOrLoadMaterial(
                assetPath,
                "Universal Render Pipeline/Lit",
                "Standard",
                forceRegenerate,
                mat =>
                {
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                    if (emissionColor.HasValue)
                    {
                        mat.EnableKeyword("_EMISSION");
                        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor.Value);
                    }
                });
        }

        private static VolumeProfile CreateOrLoadVolumeProfile(bool forceRegenerate)
        {
            string path = $"{VolumeFolder}/UnboundDemoVolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!forceRegenerate && profile != null) return profile;

            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            if (!profile.TryGet(out VolumetricFogVolume fog))
            {
                fog = profile.Add<VolumetricFogVolume>(overrides: true);
                AssetDatabase.AddObjectToAsset(fog, profile);
            }

            fog.Enabled.Override(true);
            fog.FogColor.Override(new Color(0.68f, 0.78f, 0.88f, 1f));
            fog.SunScatterColor.Override(new Color(1.0f, 0.90f, 0.72f, 1f));
            fog.Density.Override(0.0038f);
            fog.BaseHeight.Override(22f);
            fog.HeightFalloff.Override(0.032f);
            fog.StartDistance.Override(35f);
            fog.MaxOpacity.Override(0.88f);
            fog.SunScatterPower.Override(6f);
            fog.SunScatterIntensity.Override(0.45f);

            EditorUtility.SetDirty(fog);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void EnsureProceduralTexturePng(
            string assetPath,
            Color colorA,
            Color colorB,
            int seed,
            float frequency,
            bool forceRegenerate)
        {
            if (!forceRegenerate && File.Exists(assetPath)) return;

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float n1 = PeriodicNoise(u, v, frequency, seed);
                    float n2 = PeriodicNoise(u, v, frequency * 2f, seed + 101) * 0.5f;
                    float n3 = PeriodicNoise(u, v, frequency * 4f, seed + 211) * 0.25f;
                    float t = Mathf.Clamp01((n1 + n2 + n3) / 1.75f);
                    pixels[y * size + x] = Color.Lerp(colorA, colorB, t);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            File.WriteAllBytes(assetPath, png);
        }

        private static float PeriodicNoise(float u, float v, float period, int seed)
        {
            int p = Mathf.Max(2, Mathf.RoundToInt(period));
            float fx = u * p;
            float fy = v * p;
            int x0 = Mathf.FloorToInt(fx) % p;
            int y0 = Mathf.FloorToInt(fy) % p;
            int x1 = (x0 + 1) % p;
            int y1 = (y0 + 1) % p;

            float tx = fx - Mathf.Floor(fx);
            float ty = fy - Mathf.Floor(fy);
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float c00 = Hash01(x0, y0, seed);
            float c10 = Hash01(x1, y0, seed);
            float c01 = Hash01(x0, y1, seed);
            float c11 = Hash01(x1, y1, seed);

            float a = Mathf.Lerp(c00, c10, tx);
            float b = Mathf.Lerp(c01, c11, tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static TerrainLayer CreateOrLoadTerrainLayer(
            string layerPath,
            string texturePath,
            Vector2 tileSize,
            float smoothness,
            bool forceRegenerate)
        {
            Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            TerrainLayer existing = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (!forceRegenerate && existing != null)
            {
                if (existing.diffuseTexture == null && diffuse != null)
                {
                    existing.diffuseTexture = diffuse;
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            TerrainLayer layer = existing != null ? existing : new TerrainLayer();
            layer.diffuseTexture = diffuse;
            layer.tileSize = tileSize;
            layer.metallic = 0f;
            layer.smoothness = smoothness;

            if (existing == null)
            {
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            else
            {
                EditorUtility.SetDirty(layer);
            }

            return layer;
        }

        private static POIData CreateOrLoadPOIData(
            string assetPath,
            string displayName,
            string[] tags,
            float flatRadius,
            float blendFalloff,
            FloatRange allowedElevation,
            float maxSlope,
            float baseWeight,
            bool connectRoads,
            GameObject prefab,
            (string tag, float mult)[] boosts,
            bool forceRegenerate)
        {
            POIData existing = AssetDatabase.LoadAssetAtPath<POIData>(assetPath);
            if (!forceRegenerate && existing != null)
            {
                if (existing.Prefab == null && prefab != null)
                {
                    existing.Prefab = prefab;
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            POIData data = existing != null ? existing : ScriptableObject.CreateInstance<POIData>();
            data.DisplayName = displayName;
            data.Tags = tags;
            data.FlatRadius = flatRadius;
            data.BlendFalloff = blendFalloff;
            data.AllowedElevation = allowedElevation;
            data.MaxTerrainSlope = maxSlope;
            data.BaseWeight = baseWeight;
            data.ConnectWithRoads = connectRoads;
            data.Prefab = prefab;
            data.TagBoosts = new POITagBoosts();
            if (boosts != null)
            {
                for (int i = 0; i < boosts.Length; i++)
                {
                    data.TagBoosts.SetBoost(boosts[i].tag, boosts[i].mult);
                }
            }

            if (existing == null)
            {
                AssetDatabase.CreateAsset(data, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(data);
            }

            return data;
        }

        #endregion

        #region Procedural Dummy Vegetation Prefab Builders (10 Props)

        private static GameObject CreateOrLoadPineTreePrefab(Material barkMat, Material foliageMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_PineTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("PineTree");
            AddPart(root, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.5f, 0f), new Vector3(0.42f, 1.5f, 0.42f), Vector3.zero, barkMat, true);
            AddPart(root, PrimitiveType.Sphere, "Tier1", new Vector3(0f, 3.0f, 0f), new Vector3(2.8f, 1.8f, 2.8f), Vector3.zero, foliageMat, false);
            AddPart(root, PrimitiveType.Sphere, "Tier2", new Vector3(0f, 4.4f, 0f), new Vector3(2.1f, 1.6f, 2.1f), Vector3.zero, foliageMat, false);
            AddPart(root, PrimitiveType.Sphere, "Tier3", new Vector3(0f, 5.6f, 0f), new Vector3(1.2f, 1.4f, 1.2f), Vector3.zero, foliageMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadOakTreePrefab(Material barkMat, Material foliageMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_OakTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("OakTree");
            AddPart(root, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.4f, 0f), new Vector3(0.55f, 1.4f, 0.55f), Vector3.zero, barkMat, true);
            AddPart(root, PrimitiveType.Sphere, "CanopyCenter", new Vector3(0f, 3.6f, 0f), new Vector3(3.6f, 2.6f, 3.6f), Vector3.zero, foliageMat, false);
            AddPart(root, PrimitiveType.Sphere, "CanopySideA", new Vector3(1.1f, 3.1f, 0.6f), new Vector3(2.2f, 1.9f, 2.2f), Vector3.zero, foliageMat, false);
            AddPart(root, PrimitiveType.Sphere, "CanopySideB", new Vector3(-1.0f, 3.2f, -0.7f), new Vector3(2.3f, 2.0f, 2.3f), Vector3.zero, foliageMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadBirchTreePrefab(Material birchBarkMat, Material leafMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_BirchTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("BirchTree");
            AddPart(root, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 2.0f, 0f), new Vector3(0.28f, 2.0f, 0.28f), new Vector3(2f, 0f, -2f), birchBarkMat, true);
            AddPart(root, PrimitiveType.Sphere, "CrownA", new Vector3(0f, 4.2f, 0f), new Vector3(2.4f, 2.5f, 2.4f), Vector3.zero, leafMat, false);
            AddPart(root, PrimitiveType.Sphere, "CrownB", new Vector3(0.6f, 5.1f, -0.4f), new Vector3(1.6f, 1.8f, 1.6f), Vector3.zero, leafMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadDeadTreePrefab(Material deadWoodMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_DeadTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("DeadTree");
            AddPart(root, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.7f, 0f), new Vector3(0.36f, 1.7f, 0.36f), new Vector3(5f, 0f, 4f), deadWoodMat, true);
            AddPart(root, PrimitiveType.Cylinder, "BranchA", new Vector3(0.7f, 3.0f, 0.2f), new Vector3(0.14f, 1.1f, 0.14f), new Vector3(10f, 0f, -42f), deadWoodMat, false);
            AddPart(root, PrimitiveType.Cylinder, "BranchB", new Vector3(-0.6f, 2.6f, -0.3f), new Vector3(0.12f, 0.9f, 0.12f), new Vector3(-15f, 0f, 48f), deadWoodMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadCactusPrefab(Material cactusMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_Cactus.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("Cactus");
            AddPart(root, PrimitiveType.Capsule, "MainStem", new Vector3(0f, 1.4f, 0f), new Vector3(0.45f, 1.4f, 0.45f), Vector3.zero, cactusMat, true);
            AddPart(root, PrimitiveType.Capsule, "ArmLeft", new Vector3(-0.55f, 1.6f, 0f), new Vector3(0.30f, 0.65f, 0.30f), new Vector3(0f, 0f, 25f), cactusMat, false);
            AddPart(root, PrimitiveType.Capsule, "ArmRight", new Vector3(0.55f, 1.3f, 0f), new Vector3(0.28f, 0.55f, 0.28f), new Vector3(0f, 0f, -28f), cactusMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadBoulderPrefab(Material rockMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_Boulder.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("Boulder");
            AddPart(root, PrimitiveType.Sphere, "RockMain", new Vector3(0f, 0.65f, 0f), new Vector3(2.1f, 1.4f, 1.8f), new Vector3(8f, 15f, -5f), rockMat, true);
            AddPart(root, PrimitiveType.Sphere, "RockSide", new Vector3(0.95f, 0.4f, 0.5f), new Vector3(1.2f, 0.9f, 1.1f), new Vector3(-6f, 40f, 10f), rockMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadMossyRockPrefab(Material rockMat, Material mossMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_MossyRock.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("MossyRock");
            AddPart(root, PrimitiveType.Sphere, "RockBase", new Vector3(0f, 0.55f, 0f), new Vector3(1.9f, 1.2f, 1.6f), new Vector3(4f, 20f, 0f), rockMat, true);
            AddPart(root, PrimitiveType.Sphere, "MossCap", new Vector3(0f, 0.95f, 0f), new Vector3(1.55f, 0.5f, 1.35f), Vector3.zero, mossMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadShrubPrefab(Material shrubMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_Shrub.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("Shrub");
            AddPart(root, PrimitiveType.Sphere, "BushA", new Vector3(0f, 0.45f, 0f), new Vector3(1.35f, 0.9f, 1.35f), Vector3.zero, shrubMat, false);
            AddPart(root, PrimitiveType.Sphere, "BushB", new Vector3(0.45f, 0.35f, 0.25f), new Vector3(0.95f, 0.7f, 0.95f), Vector3.zero, shrubMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadWildflowerPrefab(Material shrubMat, Material flowerMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_WildflowerPatch.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("WildflowerPatch");
            AddPart(root, PrimitiveType.Sphere, "LeafBase", new Vector3(0f, 0.12f, 0f), new Vector3(1.1f, 0.25f, 1.1f), Vector3.zero, shrubMat, false);
            AddPart(root, PrimitiveType.Sphere, "BloomA", new Vector3(0.25f, 0.32f, 0.15f), new Vector3(0.28f, 0.22f, 0.28f), Vector3.zero, flowerMat, false);
            AddPart(root, PrimitiveType.Sphere, "BloomB", new Vector3(-0.28f, 0.30f, -0.10f), new Vector3(0.24f, 0.20f, 0.24f), Vector3.zero, flowerMat, false);
            AddPart(root, PrimitiveType.Sphere, "BloomC", new Vector3(0.02f, 0.35f, -0.30f), new Vector3(0.26f, 0.22f, 0.26f), Vector3.zero, flowerMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadCrystalClusterPrefab(Material rockMat, Material crystalMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_CrystalCluster.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("CrystalCluster");
            AddPart(root, PrimitiveType.Sphere, "BaseRock", new Vector3(0f, 0.35f, 0f), new Vector3(1.5f, 0.75f, 1.4f), Vector3.zero, rockMat, true);
            AddPart(root, PrimitiveType.Cube, "ShardMain", new Vector3(0f, 1.25f, 0f), new Vector3(0.42f, 1.8f, 0.42f), new Vector3(8f, 20f, -6f), crystalMat, false);
            AddPart(root, PrimitiveType.Cube, "ShardA", new Vector3(0.45f, 0.95f, 0.20f), new Vector3(0.30f, 1.25f, 0.30f), new Vector3(18f, 45f, -24f), crystalMat, false);
            AddPart(root, PrimitiveType.Cube, "ShardB", new Vector3(-0.40f, 0.85f, -0.25f), new Vector3(0.26f, 1.10f, 0.26f), new Vector3(-16f, 10f, 22f), crystalMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        #endregion

        #region Procedural Dummy POI Prefab Builders (12 POIs)

        private static GameObject CreateOrLoadOutpostPrefab(Material woodMat, Material roofMat, Material stoneMat, Material fireMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Outpost.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Outpost");
            AddPart(root, PrimitiveType.Cube, "TowerBase", new Vector3(-6f, 2.5f, -5f), new Vector3(3.4f, 5f, 3.4f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "TowerDeck", new Vector3(-6f, 5.3f, -5f), new Vector3(4.2f, 0.6f, 4.2f), Vector3.zero, woodMat, true);
            AddPart(root, PrimitiveType.Cube, "TowerRoof", new Vector3(-6f, 7.2f, -5f), new Vector3(4.4f, 0.5f, 4.4f), new Vector3(0f, 45f, 0f), roofMat, false);
            AddPart(root, PrimitiveType.Cube, "Cabin1Body", new Vector3(6f, 1.6f, 3f), new Vector3(5.5f, 3.2f, 4.2f), new Vector3(0f, -18f, 0f), woodMat, true);
            AddPart(root, PrimitiveType.Cube, "Cabin1Roof", new Vector3(6f, 3.5f, 3f), new Vector3(6.1f, 0.8f, 4.8f), new Vector3(0f, -18f, 0f), roofMat, false);
            AddPart(root, PrimitiveType.Cube, "Cabin2Body", new Vector3(-1f, 1.5f, 8f), new Vector3(4.8f, 3.0f, 3.8f), new Vector3(0f, 25f, 0f), woodMat, true);
            AddPart(root, PrimitiveType.Cube, "Cabin2Roof", new Vector3(-1f, 3.3f, 8f), new Vector3(5.4f, 0.7f, 4.4f), new Vector3(0f, 25f, 0f), roofMat, false);
            AddPart(root, PrimitiveType.Cylinder, "FireRing", new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.25f, 2.2f), Vector3.zero, stoneMat, false);
            AddPart(root, PrimitiveType.Sphere, "FireCore", new Vector3(0f, 0.75f, 0f), new Vector3(1.0f, 1.1f, 1.0f), Vector3.zero, fireMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadVillagePrefab(Material woodMat, Material roofMat, Material stoneMat, Material tentMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Village.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Village");
            // Town Hall
            AddPart(root, PrimitiveType.Cube, "HallBody", new Vector3(0f, 2.4f, 10f), new Vector3(9f, 4.8f, 6.2f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "HallRoof", new Vector3(0f, 5.2f, 10f), new Vector3(9.8f, 1.1f, 7.0f), Vector3.zero, roofMat, false);
            // 4 Cottages around central well
            Vector3[] housePos = { new Vector3(-10f, 1.6f, 2f), new Vector3(10f, 1.6f, 2f), new Vector3(-8f, 1.6f, -9f), new Vector3(8f, 1.6f, -9f) };
            float[] houseYaw = { 18f, -20f, 32f, -28f };
            for (int i = 0; i < housePos.Length; i++)
            {
                AddPart(root, PrimitiveType.Cube, $"House_{i}", housePos[i], new Vector3(5.2f, 3.2f, 4.2f), new Vector3(0f, houseYaw[i], 0f), woodMat, true);
                AddPart(root, PrimitiveType.Cube, $"Roof_{i}", housePos[i] + new Vector3(0f, 1.9f, 0f), new Vector3(5.8f, 0.8f, 4.8f), new Vector3(0f, houseYaw[i], 0f), roofMat, false);
            }
            // Central Well & Market Stall
            AddPart(root, PrimitiveType.Cylinder, "WellBase", new Vector3(0f, 0.6f, 0f), new Vector3(2.4f, 0.6f, 2.4f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "MarketCanopy", new Vector3(4.5f, 2.3f, -2f), new Vector3(3.6f, 0.25f, 2.4f), new Vector3(0f, 12f, 0f), tentMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadCitadelPrefab(Material stoneMat, Material roofMat, Material bannerMat, Material beaconMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Citadel.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Citadel");
            AddPart(root, PrimitiveType.Cube, "KeepMain", new Vector3(0f, 5.0f, 0f), new Vector3(11f, 10f, 11f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "KeepRoof", new Vector3(0f, 10.6f, 0f), new Vector3(11.8f, 1.2f, 11.8f), Vector3.zero, roofMat, false);
            AddPart(root, PrimitiveType.Sphere, "CitadelBeacon", new Vector3(0f, 12.2f, 0f), new Vector3(1.6f, 1.6f, 1.6f), Vector3.zero, beaconMat, false);

            Vector3[] corners = { new Vector3(-9f, 4f, -9f), new Vector3(9f, 4f, -9f), new Vector3(-9f, 4f, 9f), new Vector3(9f, 4f, 9f) };
            for (int i = 0; i < corners.Length; i++)
            {
                AddPart(root, PrimitiveType.Cylinder, $"Turret_{i}", corners[i], new Vector3(3.6f, 4.2f, 3.6f), Vector3.zero, stoneMat, true);
                AddPart(root, PrimitiveType.Cube, $"Banner_{i}", corners[i] + new Vector3(0f, 5.2f, 0f), new Vector3(0.2f, 2.4f, 1.2f), Vector3.zero, bannerMat, false);
            }
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadRuinsPrefab(Material stoneMat, Material beaconMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Ruins.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Ruins");
            AddPart(root, PrimitiveType.Cylinder, "PlazaFloor", new Vector3(0f, 0.15f, 0f), new Vector3(14f, 0.15f, 14f), Vector3.zero, stoneMat, true);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI * 2f / 6f;
                float px = Mathf.Cos(angle) * 6f;
                float pz = Mathf.Sin(angle) * 6f;
                float h = (i % 2 == 0) ? 5.2f : 3.4f;
                AddPart(root, PrimitiveType.Cube, $"Pillar_{i}", new Vector3(px, h * 0.5f, pz), new Vector3(1.1f, h, 1.1f), new Vector3(0f, -angle * Mathf.Rad2Deg, 0f), stoneMat, true);
            }
            AddPart(root, PrimitiveType.Cube, "Monolith", new Vector3(0f, 3.2f, 0f), new Vector3(1.6f, 6.4f, 1.0f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Sphere, "RuneOrb", new Vector3(0f, 7.2f, 0f), new Vector3(1.2f, 1.2f, 1.2f), Vector3.zero, beaconMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadCampPrefab(Material tentMat, Material woodMat, Material fireMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Camp.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Camp");
            AddPart(root, PrimitiveType.Cube, "Tent1", new Vector3(4.5f, 1.1f, 2.0f), new Vector3(3.2f, 2.2f, 2.6f), new Vector3(0f, -35f, 0f), tentMat, true);
            AddPart(root, PrimitiveType.Cube, "Tent2", new Vector3(-4.2f, 1.1f, 2.5f), new Vector3(3.0f, 2.2f, 2.5f), new Vector3(0f, 30f, 0f), tentMat, true);
            AddPart(root, PrimitiveType.Cube, "SupplyCrate", new Vector3(0.5f, 0.5f, -3.5f), new Vector3(1.4f, 1.0f, 1.4f), new Vector3(0f, 14f, 0f), woodMat, true);
            AddPart(root, PrimitiveType.Sphere, "Campfire", new Vector3(0f, 0.55f, 0f), new Vector3(0.85f, 0.95f, 0.85f), Vector3.zero, fireMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadBanditCampPrefab(Material woodMat, Material banditClothMat, Material fireMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_BanditCamp.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_BanditCamp");
            for (int i = 0; i < 8; i++)
            {
                if (i == 0) continue; // Entrance gap
                float angle = i * Mathf.PI * 2f / 8f;
                AddPart(root, PrimitiveType.Cube, $"Palisade_{i}", new Vector3(Mathf.Cos(angle) * 9f, 1.6f, Mathf.Sin(angle) * 9f), new Vector3(5.2f, 3.2f, 0.6f), new Vector3(0f, -angle * Mathf.Rad2Deg + 90f, 0f), woodMat, true);
            }
            AddPart(root, PrimitiveType.Cube, "RaiderTent1", new Vector3(-3.5f, 1.3f, 3.5f), new Vector3(3.6f, 2.6f, 2.8f), new Vector3(0f, 35f, 0f), banditClothMat, true);
            AddPart(root, PrimitiveType.Cube, "RaiderTent2", new Vector3(3.5f, 1.3f, -3.0f), new Vector3(3.4f, 2.4f, 2.6f), new Vector3(0f, -25f, 0f), banditClothMat, true);
            AddPart(root, PrimitiveType.Sphere, "Bonfire", new Vector3(0f, 0.8f, 0f), new Vector3(1.3f, 1.5f, 1.3f), Vector3.zero, fireMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadShrinePrefab(Material stoneMat, Material beaconMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Shrine.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Shrine");
            AddPart(root, PrimitiveType.Cube, "Step1", new Vector3(0f, 0.35f, 0f), new Vector3(8.0f, 0.7f, 8.0f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "Step2", new Vector3(0f, 1.05f, 0f), new Vector3(5.4f, 0.7f, 5.4f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "Altar", new Vector3(0f, 2.1f, 0f), new Vector3(2.2f, 1.4f, 2.2f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Cube, "Crystal", new Vector3(0f, 4.4f, 0f), new Vector3(1.0f, 2.6f, 1.0f), new Vector3(0f, 45f, 12f), beaconMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadLighthousePrefab(Material whiteMat, Material roofMat, Material fireMat, Material woodMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Lighthouse.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Lighthouse");
            AddPart(root, PrimitiveType.Cylinder, "TowerLower", new Vector3(0f, 3.0f, 0f), new Vector3(3.8f, 3.0f, 3.8f), Vector3.zero, whiteMat, true);
            AddPart(root, PrimitiveType.Cylinder, "TowerStripe", new Vector3(0f, 7.5f, 0f), new Vector3(3.1f, 1.8f, 3.1f), Vector3.zero, roofMat, true);
            AddPart(root, PrimitiveType.Cylinder, "TowerUpper", new Vector3(0f, 10.5f, 0f), new Vector3(2.6f, 1.5f, 2.6f), Vector3.zero, whiteMat, true);
            AddPart(root, PrimitiveType.Sphere, "Lantern", new Vector3(0f, 12.8f, 0f), new Vector3(2.2f, 2.0f, 2.2f), Vector3.zero, fireMat, false);
            AddPart(root, PrimitiveType.Cube, "KeeperHut", new Vector3(5.2f, 1.4f, 0f), new Vector3(4.5f, 2.8f, 3.6f), Vector3.zero, woodMat, true);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadWindmillPrefab(Material stoneMat, Material woodMat, Material roofMat, Material hayMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_WindmillFarm.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_WindmillFarm");
            AddPart(root, PrimitiveType.Cylinder, "MillTower", new Vector3(0f, 4.2f, 0f), new Vector3(4.2f, 4.2f, 4.2f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Sphere, "MillCap", new Vector3(0f, 8.6f, 0f), new Vector3(4.4f, 2.2f, 4.4f), Vector3.zero, roofMat, false);
            AddPart(root, PrimitiveType.Cube, "BladeH", new Vector3(0f, 7.0f, 2.4f), new Vector3(9.5f, 0.9f, 0.25f), new Vector3(0f, 0f, 18f), woodMat, false);
            AddPart(root, PrimitiveType.Cube, "BladeV", new Vector3(0f, 7.0f, 2.4f), new Vector3(0.9f, 9.5f, 0.25f), new Vector3(0f, 0f, 18f), woodMat, false);
            AddPart(root, PrimitiveType.Cube, "Barn", new Vector3(-7.5f, 2.0f, -3f), new Vector3(6.2f, 4.0f, 4.8f), new Vector3(0f, 20f, 0f), woodMat, true);
            AddPart(root, PrimitiveType.Cylinder, "HayBale1", new Vector3(5.5f, 0.7f, 3.2f), new Vector3(1.6f, 0.7f, 1.6f), Vector3.zero, hayMat, true);
            AddPart(root, PrimitiveType.Cylinder, "HayBale2", new Vector3(7.4f, 0.7f, 2.1f), new Vector3(1.6f, 0.7f, 1.6f), Vector3.zero, hayMat, true);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadMinePrefab(Material woodMat, Material rockMat, Material crystalMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_MineEntrance.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_MineEntrance");
            AddPart(root, PrimitiveType.Cube, "RockMound", new Vector3(0f, 2.8f, -3.5f), new Vector3(9f, 5.6f, 5.5f), Vector3.zero, rockMat, true);
            AddPart(root, PrimitiveType.Cube, "FrameLeft", new Vector3(-2.2f, 2.2f, 0f), new Vector3(0.6f, 4.4f, 0.8f), Vector3.zero, woodMat, true);
            AddPart(root, PrimitiveType.Cube, "FrameRight", new Vector3(2.2f, 2.2f, 0f), new Vector3(0.6f, 4.4f, 0.8f), Vector3.zero, woodMat, true);
            AddPart(root, PrimitiveType.Cube, "FrameTop", new Vector3(0f, 4.4f, 0f), new Vector3(5.6f, 0.7f, 1.0f), Vector3.zero, woodMat, true);
            AddPart(root, PrimitiveType.Cube, "OreCart", new Vector3(2.8f, 0.75f, 4.5f), new Vector3(1.6f, 1.1f, 2.4f), new Vector3(0f, 15f, 0f), woodMat, true);
            AddPart(root, PrimitiveType.Cube, "CrystalVein", new Vector3(-3.8f, 1.4f, 2.2f), new Vector3(0.8f, 2.4f, 0.8f), new Vector3(12f, 30f, -15f), crystalMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadStoneCirclePrefab(Material stoneMat, Material crystalMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_StoneCircle.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_StoneCircle");
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                float h = 3.8f + (i % 3) * 0.9f;
                AddPart(root, PrimitiveType.Cube, $"Megalith_{i}", new Vector3(Mathf.Cos(angle) * 7.5f, h * 0.5f, Mathf.Sin(angle) * 7.5f), new Vector3(1.3f, h, 0.8f), new Vector3(0f, -angle * Mathf.Rad2Deg, 0f), stoneMat, true);
            }
            AddPart(root, PrimitiveType.Cylinder, "CenterAltar", new Vector3(0f, 0.7f, 0f), new Vector3(2.6f, 0.7f, 2.6f), Vector3.zero, stoneMat, true);
            AddPart(root, PrimitiveType.Sphere, "LeyCrystal", new Vector3(0f, 2.2f, 0f), new Vector3(1.1f, 1.6f, 1.1f), Vector3.zero, crystalMat, false);
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadOasisPrefab(Material sandstoneMat, Material waterMat, Material barkMat, Material leafMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_DesertOasis.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_DesertOasis");
            AddPart(root, PrimitiveType.Cylinder, "OasisPool", new Vector3(0f, 0.1f, 0f), new Vector3(11f, 0.1f, 11f), Vector3.zero, waterMat, false);
            AddPart(root, PrimitiveType.Cube, "PavilionBase", new Vector3(7.5f, 0.5f, 0f), new Vector3(5.2f, 1.0f, 5.2f), Vector3.zero, sandstoneMat, true);
            AddPart(root, PrimitiveType.Sphere, "PavilionDome", new Vector3(7.5f, 3.6f, 0f), new Vector3(4.8f, 2.6f, 4.8f), Vector3.zero, sandstoneMat, false);
            // 3 Palm Trees
            Vector3[] palms = { new Vector3(-6.5f, 0f, 4.5f), new Vector3(-5.5f, 0f, -5.5f), new Vector3(2.5f, 0f, 7.0f) };
            for (int i = 0; i < palms.Length; i++)
            {
                AddPart(root, PrimitiveType.Cylinder, $"PalmTrunk_{i}", palms[i] + new Vector3(0f, 2.6f, 0f), new Vector3(0.35f, 2.6f, 0.35f), new Vector3(6f, i * 60f, -6f), barkMat, true);
                AddPart(root, PrimitiveType.Sphere, $"PalmCrown_{i}", palms[i] + new Vector3(0f, 5.4f, 0f), new Vector3(3.2f, 1.0f, 3.2f), Vector3.zero, leafMat, false);
            }
            return SaveAndDestroyTempPrefab(root, path);
        }

        private static void AddPart(
            GameObject parent,
            PrimitiveType type,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler,
            Material mat,
            bool keepCollider)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            part.transform.localEulerAngles = localEuler;

            if (!keepCollider)
            {
                Collider col = part.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }

            MeshRenderer mr = part.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
        }

        private static GameObject SaveAndDestroyTempPrefab(GameObject root, string path)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        #endregion
    }
}
#endif
