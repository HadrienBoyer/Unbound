#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unbound.Corner4;
using Unbound.POI;
using Unbound.Rendering;
using Unbound.World;

namespace Unbound.Common
{
    /// <summary>
    /// Generates a complete set of procedural dummy assets (biomes, seamless terrain layers,
    /// URP materials, vegetation prefabs, POI prefabs & POIData, and a Volumetric Fog VolumeProfile)
    /// and wires up a playable UNBOUND world in a single click.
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
        private const string VolumeFolder = RootFolder + "/Volume";

        public sealed class DummyDataBundle
        {
            public BiomeDatabase BiomeDatabase;
            public TerrainLayer[] TerrainLayers;
            public Material TerrainMaterial;
            public Material HorizonMaterial;
            public Material WaterMaterial;
            public Material GrassMaterial;
            public List<VegetationRule> VegetationRules;
            public List<POIData> POICatalog;
            public VolumeProfile VolumeProfile;
        }

        /// <summary>
        /// One-click full setup: generates all dummy assets, creates or updates the Unbound World
        /// in the active scene, wires all references, sets up camera/sun/volume/sample POIs,
        /// and triggers an immediate world rebuild.
        /// </summary>
        public static WorldStreamer OneClickSetupDemoWorld(bool forceRegenerateAssets = false)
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

            // 2. Apply dummy data to WorldStreamer, GrassIndirectRenderer, and WaterSystem
            ApplyBundleToStreamer(streamer, bundle);
            WireGrassRenderer(grass, streamer, bundle.GrassMaterial);
            WireWaterSystem(water, streamer, bundle.WaterMaterial);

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
            Debug.Log("[Unbound] One-Click Demo World setup complete! Dummy data applied and streaming active.");
            return streamer;
        }

        /// <summary>
        /// Generates (or loads existing) dummy data assets under Assets/Unbound/Content/DummyData
        /// and applies them to the provided WorldStreamer (or the active scene's streamer if null).
        /// </summary>
        public static DummyDataBundle GenerateAndApplyDummyData(WorldStreamer targetStreamer = null, bool forceRegenerate = false)
        {
            DummyDataBundle bundle = GenerateAllDummyData(forceRegenerate);

            WorldStreamer streamer = targetStreamer;
            if (streamer == null) streamer = SceneCache.GetFirst<WorldStreamer>();
            if (streamer == null) streamer = Object.FindAnyObjectByType<WorldStreamer>();

            if (streamer != null)
            {
                ApplyBundleToStreamer(streamer, bundle);

                GrassIndirectRenderer grass = streamer.GetComponent<GrassIndirectRenderer>();
                if (grass != null) WireGrassRenderer(grass, streamer, bundle.GrassMaterial);

                WaterSystem water = streamer.GetComponent<WaterSystem>();
                if (water != null) WireWaterSystem(water, streamer, bundle.WaterMaterial);

                EditorUtility.SetDirty(streamer);
                streamer.RebuildWorld();
                Debug.Log($"[Unbound] Dummy data generated and applied to '{streamer.gameObject.name}'.");
            }
            else
            {
                Debug.Log($"[Unbound] Dummy data generated in {RootFolder}. Create a WorldStreamer or run 'Tools/Unbound/One-Click Setup Demo World' to use it.");
            }

            return bundle;
        }

        public static DummyDataBundle GenerateAllDummyData(bool forceRegenerate = false)
        {
            EnsureFolders();

            DummyDataBundle bundle;
            AssetDatabase.StartAssetEditing();
            try
            {
                // 1. Biomes
                BiomeDatabase biomeDb = CreateOrLoadBiomeDatabase(forceRegenerate);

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
                Material pineMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFoliagePine.mat", new Color(0.14f, 0.34f, 0.16f, 1f), 0.1f, forceRegenerate);
                Material oakMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFoliageOak.mat", new Color(0.26f, 0.48f, 0.19f, 1f), 0.12f, forceRegenerate);
                Material shrubMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyShrub.mat", new Color(0.32f, 0.52f, 0.22f, 1f), 0.15f, forceRegenerate);
                Material rockMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyRock.mat", new Color(0.46f, 0.45f, 0.44f, 1f), 0.22f, forceRegenerate);
                Material woodMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyWood.mat", new Color(0.48f, 0.33f, 0.19f, 1f), 0.2f, forceRegenerate);
                Material stoneMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyStone.mat", new Color(0.58f, 0.57f, 0.54f, 1f), 0.25f, forceRegenerate);
                Material roofMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyRoof.mat", new Color(0.56f, 0.24f, 0.17f, 1f), 0.18f, forceRegenerate);
                Material tentMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyTent.mat", new Color(0.82f, 0.75f, 0.60f, 1f), 0.1f, forceRegenerate);
                Material beaconMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyBeacon.mat", new Color(0.25f, 0.85f, 1.0f, 1f), 0.8f, forceRegenerate, emissionColor: new Color(0.25f, 0.85f, 1.0f, 1f) * 1.8f);
                Material fireMat = CreateOrLoadLitColorMaterial($"{MaterialsFolder}/Mat_DummyFire.mat", new Color(1.0f, 0.52f, 0.12f, 1f), 0.6f, forceRegenerate, emissionColor: new Color(1.0f, 0.45f, 0.1f, 1f) * 2.2f);

                // 3. Volume Profile with VolumetricFogVolume
                VolumeProfile volumeProfile = CreateOrLoadVolumeProfile(forceRegenerate);

                // 4. Vegetation Prefabs & Rules
                GameObject pinePrefab = CreateOrLoadPineTreePrefab(barkMat, pineMat, forceRegenerate);
                GameObject oakPrefab = CreateOrLoadOakTreePrefab(barkMat, oakMat, forceRegenerate);
                GameObject boulderPrefab = CreateOrLoadBoulderPrefab(rockMat, forceRegenerate);
                GameObject shrubPrefab = CreateOrLoadShrubPrefab(shrubMat, forceRegenerate);

                var vegetationRules = new List<VegetationRule>
                {
                    new VegetationRule
                    {
                        Name = "Pine Tree",
                        Prefab = pinePrefab,
                        Density = 0.22f,
                        ElevationRange = new FloatRange(0.22f, 0.72f),
                        MaxSlopeDegrees = 28f,
                        ScaleRange = new FloatRange(0.85f, 1.45f),
                        AvoidRoads = true
                    },
                    new VegetationRule
                    {
                        Name = "Oak Tree",
                        Prefab = oakPrefab,
                        Density = 0.16f,
                        ElevationRange = new FloatRange(0.16f, 0.48f),
                        MaxSlopeDegrees = 22f,
                        ScaleRange = new FloatRange(0.85f, 1.35f),
                        AvoidRoads = true
                    },
                    new VegetationRule
                    {
                        Name = "Boulder",
                        Prefab = boulderPrefab,
                        Density = 0.14f,
                        ElevationRange = new FloatRange(0.14f, 0.88f),
                        MaxSlopeDegrees = 45f,
                        ScaleRange = new FloatRange(0.70f, 1.80f),
                        AvoidRoads = true
                    },
                    new VegetationRule
                    {
                        Name = "Shrub",
                        Prefab = shrubPrefab,
                        Density = 0.28f,
                        ElevationRange = new FloatRange(0.15f, 0.55f),
                        MaxSlopeDegrees = 30f,
                        ScaleRange = new FloatRange(0.75f, 1.35f),
                        AvoidRoads = true
                    }
                };

                // 5. POI Prefabs & POIData ScriptableObjects
                GameObject outpostPrefab = CreateOrLoadOutpostPrefab(woodMat, roofMat, stoneMat, fireMat, forceRegenerate);
                GameObject ruinsPrefab = CreateOrLoadRuinsPrefab(stoneMat, beaconMat, forceRegenerate);
                GameObject campPrefab = CreateOrLoadCampPrefab(tentMat, woodMat, fireMat, forceRegenerate);
                GameObject shrinePrefab = CreateOrLoadShrinePrefab(stoneMat, beaconMat, forceRegenerate);

                var poiCatalog = new List<POIData>
                {
                    CreateOrLoadPOIData(
                        $"{POIDataFolder}/POI_Outpost.asset", "Frontier Outpost",
                        new[] { "Settlement", "Outpost" }, 18f, 16f, new FloatRange(0.17f, 0.58f), 22f, 1.2f, true,
                        outpostPrefab, new[] { ("Plains", 1.8f), ("Forest", 1.3f), ("Coast", 1.1f) }, forceRegenerate),

                    CreateOrLoadPOIData(
                        $"{POIDataFolder}/POI_Ruins.asset", "Ancient Ruins",
                        new[] { "Landmark", "Ruins" }, 16f, 14f, new FloatRange(0.20f, 0.78f), 28f, 1.0f, true,
                        ruinsPrefab, new[] { ("Highlands", 2.0f), ("Desert", 1.8f), ("Alpine", 1.3f) }, forceRegenerate),

                    CreateOrLoadPOIData(
                        $"{POIDataFolder}/POI_Camp.asset", "Wayfarer Camp",
                        new[] { "Camp", "Settlement" }, 12f, 12f, new FloatRange(0.15f, 0.62f), 24f, 1.1f, true,
                        campPrefab, new[] { ("Forest", 1.7f), ("Plains", 1.4f), ("Coast", 1.3f) }, forceRegenerate),

                    CreateOrLoadPOIData(
                        $"{POIDataFolder}/POI_Shrine.asset", "Skyline Shrine",
                        new[] { "Landmark", "Shrine" }, 14f, 14f, new FloatRange(0.35f, 0.85f), 32f, 0.85f, true,
                        shrinePrefab, new[] { ("Alpine", 2.2f), ("Highlands", 1.8f) }, forceRegenerate)
                };

                // 6. Terrain Layers (textures written outside StartAssetEditing? No, we save PNGs then refresh)
                // We write PNG files first, then finalize TerrainLayers right after StopAssetEditing.
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Ground.png", new Color(0.27f, 0.44f, 0.19f), new Color(0.37f, 0.54f, 0.25f), 11, 8f, forceRegenerate);
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Cliff.png", new Color(0.34f, 0.33f, 0.32f), new Color(0.50f, 0.48f, 0.45f), 23, 14f, forceRegenerate);
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Alpine.png", new Color(0.78f, 0.83f, 0.88f), new Color(0.95f, 0.97f, 1.00f), 37, 10f, forceRegenerate);
                EnsureProceduralTexturePng($"{TerrainFolder}/Tex_Road.png", new Color(0.47f, 0.39f, 0.29f), new Color(0.60f, 0.52f, 0.40f), 53, 18f, forceRegenerate);

                bundle = new DummyDataBundle
                {
                    BiomeDatabase = biomeDb,
                    TerrainMaterial = terrainMat,
                    HorizonMaterial = horizonMat,
                    WaterMaterial = waterMat,
                    GrassMaterial = grassMat,
                    VegetationRules = vegetationRules,
                    POICatalog = poiCatalog,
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

        // Complete the TerrainLayer creation after AssetDatabase.Refresh() imports the PNG textures.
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

        public static void ApplyBundleToStreamer(WorldStreamer streamer, DummyDataBundle bundle)
        {
            if (streamer == null || bundle == null) return;

            if (bundle.TerrainLayers == null || bundle.TerrainLayers.Length < 4 || bundle.TerrainLayers[0] == null)
            {
                bundle.TerrainLayers = FinalizeTerrainLayers(false);
            }

            Undo.RecordObject(streamer, "Apply Unbound Dummy Data");
            WorldSettings s = streamer.Settings;
            s.BiomeDatabase = bundle.BiomeDatabase;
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
                var poiGo = new GameObject("Sample Hand-Placed Outpost");
                poiGo.transform.position = new Vector3(64f, 0f, 64f);
                var poi = poiGo.AddComponent<Unbound.POI.POI>();
                poi.Data = catalog[0];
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

        private static BiomeDatabase CreateOrLoadBiomeDatabase(bool forceRegenerate)
        {
            string dbPath = $"{BiomesFolder}/DefaultBiomeDatabase.asset";
            BiomeDatabase existingDb = AssetDatabase.LoadAssetAtPath<BiomeDatabase>(dbPath);
            if (!forceRegenerate && existingDb != null && existingDb.Profiles != null && existingDb.Profiles.Count == BiomeDatabase.BiomeCount)
            {
                return existingDb;
            }

            List<BiomeProfile> presets = BiomeDatabase.CreateDefaultPresetInstances();
            var savedProfiles = new List<BiomeProfile>(presets.Count);

            for (int i = 0; i < presets.Count; i++)
            {
                BiomeProfile preset = presets[i];
                string profilePath = $"{BiomesFolder}/{preset.name}.asset";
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
                    // Seamless periodic multi-octave noise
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

        #region Procedural Dummy Prefab Builders

        private static GameObject CreateOrLoadPineTreePrefab(Material barkMat, Material foliageMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_PineTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("PineTree");
            AddPart(root, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.5f, 0f), new Vector3(0.42f, 1.5f, 0.42f), Vector3.zero, barkMat, keepCollider: true);
            AddPart(root, PrimitiveType.Sphere, "Tier1", new Vector3(0f, 3.0f, 0f), new Vector3(2.8f, 1.8f, 2.8f), Vector3.zero, foliageMat, keepCollider: false);
            AddPart(root, PrimitiveType.Sphere, "Tier2", new Vector3(0f, 4.4f, 0f), new Vector3(2.1f, 1.6f, 2.1f), Vector3.zero, foliageMat, keepCollider: false);
            AddPart(root, PrimitiveType.Sphere, "Tier3", new Vector3(0f, 5.6f, 0f), new Vector3(1.2f, 1.4f, 1.2f), Vector3.zero, foliageMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadOakTreePrefab(Material barkMat, Material foliageMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_OakTree.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("OakTree");
            AddPart(root, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.4f, 0f), new Vector3(0.55f, 1.4f, 0.55f), Vector3.zero, barkMat, keepCollider: true);
            AddPart(root, PrimitiveType.Sphere, "CanopyCenter", new Vector3(0f, 3.6f, 0f), new Vector3(3.6f, 2.6f, 3.6f), Vector3.zero, foliageMat, keepCollider: false);
            AddPart(root, PrimitiveType.Sphere, "CanopySideA", new Vector3(1.1f, 3.1f, 0.6f), new Vector3(2.2f, 1.9f, 2.2f), Vector3.zero, foliageMat, keepCollider: false);
            AddPart(root, PrimitiveType.Sphere, "CanopySideB", new Vector3(-1.0f, 3.2f, -0.7f), new Vector3(2.3f, 2.0f, 2.3f), Vector3.zero, foliageMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadBoulderPrefab(Material rockMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_Boulder.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("Boulder");
            AddPart(root, PrimitiveType.Sphere, "RockMain", new Vector3(0f, 0.65f, 0f), new Vector3(2.1f, 1.4f, 1.8f), new Vector3(8f, 15f, -5f), rockMat, keepCollider: true);
            AddPart(root, PrimitiveType.Sphere, "RockSide", new Vector3(0.95f, 0.4f, 0.5f), new Vector3(1.2f, 0.9f, 1.1f), new Vector3(-6f, 40f, 10f), rockMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadShrubPrefab(Material shrubMat, bool forceRegenerate)
        {
            string path = $"{VegetationPrefabsFolder}/Prefab_Shrub.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("Shrub");
            AddPart(root, PrimitiveType.Sphere, "BushA", new Vector3(0f, 0.45f, 0f), new Vector3(1.35f, 0.9f, 1.35f), Vector3.zero, shrubMat, keepCollider: false);
            AddPart(root, PrimitiveType.Sphere, "BushB", new Vector3(0.45f, 0.35f, 0.25f), new Vector3(0.95f, 0.7f, 0.95f), Vector3.zero, shrubMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadOutpostPrefab(Material woodMat, Material roofMat, Material stoneMat, Material fireMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Outpost.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Outpost");
            // Watchtower
            AddPart(root, PrimitiveType.Cube, "TowerBase", new Vector3(-6f, 2.5f, -5f), new Vector3(3.4f, 5f, 3.4f), Vector3.zero, stoneMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "TowerDeck", new Vector3(-6f, 5.3f, -5f), new Vector3(4.2f, 0.6f, 4.2f), Vector3.zero, woodMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "TowerRoof", new Vector3(-6f, 7.2f, -5f), new Vector3(4.4f, 0.5f, 4.4f), new Vector3(0f, 45f, 0f), roofMat, keepCollider: false);

            // Cabin 1
            AddPart(root, PrimitiveType.Cube, "Cabin1Body", new Vector3(6f, 1.6f, 3f), new Vector3(5.5f, 3.2f, 4.2f), new Vector3(0f, -18f, 0f), woodMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "Cabin1Roof", new Vector3(6f, 3.5f, 3f), new Vector3(6.1f, 0.8f, 4.8f), new Vector3(0f, -18f, 0f), roofMat, keepCollider: false);

            // Cabin 2
            AddPart(root, PrimitiveType.Cube, "Cabin2Body", new Vector3(-1f, 1.5f, 8f), new Vector3(4.8f, 3.0f, 3.8f), new Vector3(0f, 25f, 0f), woodMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "Cabin2Roof", new Vector3(-1f, 3.3f, 8f), new Vector3(5.4f, 0.7f, 4.4f), new Vector3(0f, 25f, 0f), roofMat, keepCollider: false);

            // Central firepit
            AddPart(root, PrimitiveType.Cylinder, "FireRing", new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.25f, 2.2f), Vector3.zero, stoneMat, keepCollider: false);
            AddPart(root, PrimitiveType.Sphere, "FireCore", new Vector3(0f, 0.75f, 0f), new Vector3(1.0f, 1.1f, 1.0f), Vector3.zero, fireMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadRuinsPrefab(Material stoneMat, Material beaconMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Ruins.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Ruins");
            AddPart(root, PrimitiveType.Cylinder, "PlazaFloor", new Vector3(0f, 0.15f, 0f), new Vector3(14f, 0.15f, 14f), Vector3.zero, stoneMat, keepCollider: true);

            // Stone pillars ring
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI * 2f / 6f;
                float px = Mathf.Cos(angle) * 6f;
                float pz = Mathf.Sin(angle) * 6f;
                float h = (i % 2 == 0) ? 5.2f : 3.4f;
                AddPart(root, PrimitiveType.Cube, $"Pillar_{i}", new Vector3(px, h * 0.5f, pz), new Vector3(1.1f, h, 1.1f), new Vector3(0f, -angle * Mathf.Rad2Deg, 0f), stoneMat, keepCollider: true);
            }

            // Central rune monolith
            AddPart(root, PrimitiveType.Cube, "Monolith", new Vector3(0f, 3.2f, 0f), new Vector3(1.6f, 6.4f, 1.0f), Vector3.zero, stoneMat, keepCollider: true);
            AddPart(root, PrimitiveType.Sphere, "RuneOrb", new Vector3(0f, 7.2f, 0f), new Vector3(1.2f, 1.2f, 1.2f), Vector3.zero, beaconMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadCampPrefab(Material tentMat, Material woodMat, Material fireMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Camp.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Camp");
            AddPart(root, PrimitiveType.Cube, "Tent1", new Vector3(4.5f, 1.1f, 2.0f), new Vector3(3.2f, 2.2f, 2.6f), new Vector3(0f, -35f, 0f), tentMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "Tent2", new Vector3(-4.2f, 1.1f, 2.5f), new Vector3(3.0f, 2.2f, 2.5f), new Vector3(0f, 30f, 0f), tentMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "SupplyCrate", new Vector3(0.5f, 0.5f, -3.5f), new Vector3(1.4f, 1.0f, 1.4f), new Vector3(0f, 14f, 0f), woodMat, keepCollider: true);
            AddPart(root, PrimitiveType.Sphere, "Campfire", new Vector3(0f, 0.55f, 0f), new Vector3(0.85f, 0.95f, 0.85f), Vector3.zero, fireMat, keepCollider: false);

            return SaveAndDestroyTempPrefab(root, path);
        }

        private static GameObject CreateOrLoadShrinePrefab(Material stoneMat, Material beaconMat, bool forceRegenerate)
        {
            string path = $"{POIPrefabsFolder}/Prefab_POI_Shrine.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!forceRegenerate && existing != null) return existing;

            var root = new GameObject("POI_Shrine");
            AddPart(root, PrimitiveType.Cube, "Step1", new Vector3(0f, 0.35f, 0f), new Vector3(8.0f, 0.7f, 8.0f), Vector3.zero, stoneMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "Step2", new Vector3(0f, 1.05f, 0f), new Vector3(5.4f, 0.7f, 5.4f), Vector3.zero, stoneMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "Altar", new Vector3(0f, 2.1f, 0f), new Vector3(2.2f, 1.4f, 2.2f), Vector3.zero, stoneMat, keepCollider: true);
            AddPart(root, PrimitiveType.Cube, "Crystal", new Vector3(0f, 4.4f, 0f), new Vector3(1.0f, 2.6f, 1.0f), new Vector3(0f, 45f, 12f), beaconMat, keepCollider: false);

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
