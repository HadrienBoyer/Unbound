# UNBOUND — Technical Architecture

UNBOUND is a modular, zero-GC-oriented procedural infinite open-world generator for **Unity 6 (6000.x) URP**, engineered so worlds are simultaneously **endless, connected, gameplay-ready, and fully editable by hand**.

## 1. Core Pipeline Overview

```
WorldStreamer / WorldStreamerInEditor
   ├── TargetedMoveDetector (hysteresis movement filter)
   ├── PriorityQueue<Vector2Int, float> (distance-ordered chunk loading)
   ├── WorldBuildPipeline (off-main-thread async computation)
   │      ├── 1. HeightmapBuildStage
   │      │       ├── Corner4Field & Corner4Evaluator (macro biome & elevation tiers)
   │      │       ├── Corner4TileRules (cliff/terrace transitions)
   │      │       ├── Multi-octave fBm + ridged multifractal detail
   │      │       ├── POIBuilder (flattened pads + POIPathJob A* road network)
   │      │       └── ManualEditOverlay (persistent sparse hand-sculpt deltas)
   │      ├── 2. SplatmapBuildStage (slope, altitude, biome & road layers)
   │      └── 3. VegetationBuildStage (slope/road-masked deterministic scatter)
   └── Dispatcher -> FrameBudgetRunner (strict ms/frame budget on main thread)
          ├── TerrainDataPool (zero-allocation TerrainData recycling)
          ├── ChunkRoot (Terrain + TerrainCollider + SetNeighbors stitching)
          └── WorldEvents (OnChunkLoaded / OnChunkUnloaded / OnManualEditRecorded)
```

## 2. Why Worlds Stay Connected & Gameplay-Ready

- **Corner4 Macro Topology (`Scripts/Corner4/`)**: Instead of raw unguided noise, every macro grid corner defines a deterministic `BiomeType`, `ElevationTier` (basin, lowland, plateau, peak), moisture, temperature, and ruggedness. `Corner4Evaluator` blends corners with smooth Hermite interpolation while `Corner4TileRules` introduces readable cliff terraces where tiers differ.
- **POI & Road Network (`Scripts/POI/`)**: `POIBuilder` deterministically places POIs per macro cell (honoring `POIArea` exclusions and `POITagBoosts`), merges any hand-placed `POI` in the scene, and runs `POIPathJob` (slope- and water-aware A* `IJob`) to carve walkable roads connecting adjacent settlements.

## 3. Full Hand-Editing on an Endless World

- Sculpt any streamed `ChunkRoot` directly in the Unity Scene View using standard Unity Terrain tools.
- On chunk unload or via **Tools > Unbound > Save All Hand-Sculpted Edits**, `ChunkRoot.CaptureManualHeightEdits` diffs the modified heightmap against its procedural baseline and stores only non-zero deltas sparsely in `ManualEditOverlay`.
- When you return to that chunk later—or trigger a full world rebuild—your manual sculpts are automatically re-applied on top of the procedural terrain.

## 4. Unity 6 URP Rendering (`Scripts/Rendering/` & `Shaders/`)

- **`VolumetricFogFeature`**: Built natively on Unity 6's **Render Graph API** (`RecordRenderGraph`), reconstructing world-space depth for height- and distance-based exponential fog with directional sun scattering, controlled via `VolumetricFogVolume`.
- **`UnboundGrassInstanced.shader`**: GPU-instanced URP grass shader driven by `GrassInteractor` (up to 16 simultaneous characters/vehicles bending grass in real time) and `VegetationFlashlight`.
