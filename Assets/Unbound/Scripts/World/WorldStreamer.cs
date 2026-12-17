using System.Collections.Generic;
using UnityEngine;
using Unbound.Build;
using Unbound.Chunks;
using Unbound.Common;
using Unbound.Utils;

namespace Unbound.World
{
    /// <summary>
    /// High-performance endless open-world chunk streamer for Unity 6 URP.
    /// Computes terrain/POIs/roads asynchronously off the main thread, uploads within
    /// a strict per-frame millisecond budget, stitches seamless neighbors, and
    /// preserves hand-sculpted terrain edits per chunk.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldStreamer : MonoBehaviour
    {
        [Header("Streaming Target")]
        [SerializeField] private Transform _target;
        [SerializeField, Range(1, 10)] private int _viewRadiusChunks = 3;
        [SerializeField] private bool _enableFarHorizonImpostors = true;
        [SerializeField, Range(4, 16)] private int _horizonRadiusChunks = 8;
        [SerializeField] private bool _useBurstHeightmapJobs = true;
        [SerializeField, Range(1, 8)] private int _maxConcurrentBuilds = 3;
        [SerializeField, Range(0.5f, 12f)] private float _frameBudgetMs = 2.5f;

        [Header("World Configuration")]
        [SerializeField] private WorldSettings _settings = new();
        [SerializeField] private ManualEditOverlay _manualEdits = new();

        private WorldContext _context;
        private WorldBuildPipeline _pipeline;
        private HeightmapBuildStage _burstHeightmapStage;
        private HorizonImpostorManager _horizonManager;
        private FrameBudgetRunner _budgetRunner;
        private TargetedMoveDetector _moveDetector;

        private readonly Dictionary<Vector2Int, ChunkRoot> _activeChunks = new(64);
        private readonly Dictionary<Vector2Int, ChunkArtifact> _inFlight = new(16);
        private readonly PriorityQueue<Vector2Int, float> _loadQueue = new(64);
        private readonly PriorityQueue<Vector2Int, float> _horizonQueue = new(128);
        private readonly HashSet<Vector2Int> _desiredCoords = new();
        private readonly List<Vector2Int> _unloadScratch = new(32);

        public WorldSettings Settings => _settings;
        public WorldContext Context => _context;
        public ManualEditOverlay ManualEdits => _manualEdits;
        public WorldEvents Events { get; } = new();
        public int ActiveChunkCount => _activeChunks.Count;
        public int ActiveHorizonCount => _horizonManager != null ? _horizonManager.ActiveCount : 0;
        public int InFlightCount => _inFlight.Count;
        public double LastApplyFrameMs => _budgetRunner != null ? _budgetRunner.LastFrameMs : 0.0;

        public Transform Target
        {
            get => _target;
            set => _target = value;
        }

        public int ViewRadiusChunks
        {
            get => _viewRadiusChunks;
            set => _viewRadiusChunks = Mathf.Clamp(value, 1, 10);
        }

        private void OnEnable()
        {
            SceneCache.Register(this);
            if (Application.isPlaying)
            {
                InitializeRuntime();
            }
        }

        private void OnDisable()
        {
            SceneCache.Unregister(this);
            if (Application.isPlaying)
            {
                ShutdownRuntime();
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            Vector3 focusPos = ResolveTargetPosition();
            TickStreaming(focusPos);
        }

        public void InitializeRuntime()
        {
            if (_context != null) return;

            _context = new WorldContext(_settings, _manualEdits, Events);
            _pipeline = new WorldBuildPipeline();
            _burstHeightmapStage = new HeightmapBuildStage();
            _horizonManager = new HorizonImpostorManager(transform, _settings.HorizonImpostorMaterial);
            _budgetRunner = new FrameBudgetRunner(_frameBudgetMs);
            _moveDetector = new TargetedMoveDetector(_settings.ChunkSize * 0.25f);
            _context.POIBuilder.SyncSceneOverrides();
        }

        public void ShutdownRuntime()
        {
            SaveAllManualEdits();

            foreach (var kvp in _inFlight)
            {
                kvp.Value.Dispose();
            }
            _inFlight.Clear();

            foreach (var kvp in _activeChunks)
            {
                ChunkRoot root = kvp.Value;
                if (root != null)
                {
                    root.UnbindAndDispose();
                    Helper.SafeDestroy(root.gameObject);
                }
            }
            _activeChunks.Clear();
            _loadQueue.Clear();
            _horizonQueue.Clear();
            _horizonManager?.ClearAll();
            _budgetRunner?.Clear();

            if (_context != null)
            {
                _context.Dispose();
                _context = null;
            }
        }

        /// <summary>Rebuilds the entire streamed world cleanly (preserving ManualEditOverlay).</summary>
        public void RebuildWorld()
        {
            ShutdownRuntime();
            InitializeRuntime();
            _moveDetector?.Reset();
            Events.RaiseWorldSeedChanged(_settings.Seed);
        }

        /// <summary>Captures any hand sculpting across all loaded chunks into ManualEditOverlay.</summary>
        public int SaveAllManualEdits()
        {
            if (_manualEdits == null) return 0;
            int totalSamples = 0;
            foreach (var kvp in _activeChunks)
            {
                ChunkRoot root = kvp.Value;
                if (root == null) continue;
                int count = root.CaptureManualHeightEdits(_manualEdits);
                if (count > 0)
                {
                    totalSamples += count;
                    Events.RaiseManualEditRecorded(kvp.Key, count);
                }
            }
            return totalSamples;
        }

        /// <summary>Captures all active hand edits and saves them to disk in binary (.ubedit) or JSON format.</summary>
        public string SaveManualEditsToDisk(bool binary = true, string customPath = null)
        {
            SaveAllManualEdits();
            string path = string.IsNullOrEmpty(customPath)
                ? ManualEditStorage.GetDefaultSavePath(_settings.Seed, binary)
                : customPath;

            if (binary) ManualEditStorage.SaveBinary(_manualEdits, path);
            else ManualEditStorage.SaveJson(_manualEdits, path);
            return path;
        }

        /// <summary>Loads sparse hand edits from disk and rebuilds affected chunks.</summary>
        public bool LoadManualEditsFromDisk(bool binary = true, string customPath = null)
        {
            string path = string.IsNullOrEmpty(customPath)
                ? ManualEditStorage.GetDefaultSavePath(_settings.Seed, binary)
                : customPath;

            bool loaded = binary
                ? ManualEditStorage.LoadBinary(_manualEdits, path)
                : ManualEditStorage.LoadJson(_manualEdits, path);

            if (loaded)
            {
                RebuildWorld();
            }
            return loaded;
        }

        public bool TryGetChunk(Vector2Int coord, out ChunkRoot chunk) => _activeChunks.TryGetValue(coord, out chunk);

        public void TickStreaming(Vector3 focusWorldPosition)
        {
            if (_context == null) InitializeRuntime();

            _budgetRunner.BudgetMs = _frameBudgetMs;

            // Drain completed background builds into the frame-budgeted upload queue
            Dispatcher.Drain(32);
            _budgetRunner.Tick();

            if (_moveDetector.HasMovedSignificantly(focusWorldPosition, _settings.ChunkSize, out Vector2Int centerChunk))
            {
                RefreshDesiredChunks(centerChunk, focusWorldPosition);
            }

            DispatchPendingBuilds();
            PumpHorizonImpostors();
        }

        private Vector3 ResolveTargetPosition()
        {
            if (_target != null) return _target.position;
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return transform.position;
        }

        private void RefreshDesiredChunks(Vector2Int center, Vector3 focusWorldPos)
        {
            _desiredCoords.Clear();
            _loadQueue.Clear();

            int r = _viewRadiusChunks;
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dz * dz > r * r + 1) continue;
                    var coord = new Vector2Int(center.x + dx, center.y + dz);
                    _desiredCoords.Add(coord);

                    if (!_activeChunks.ContainsKey(coord) && !_inFlight.ContainsKey(coord))
                    {
                        Vector3 chunkCenter = Helper.GetChunkWorldCenter(coord, _settings.ChunkSize);
                        float distSq = (chunkCenter - focusWorldPos).sqrMagnitude;
                        _loadQueue.Enqueue(coord, distSq);
                    }
                }
            }

            // Unload chunks outside the view radius (+1 hysteresis ring)
            _unloadScratch.Clear();
            int unloadRadiusSq = (r + 1) * (r + 1) + 2;
            foreach (var kvp in _activeChunks)
            {
                Vector2Int d = kvp.Key - center;
                if (d.x * d.x + d.y * d.y > unloadRadiusSq)
                {
                    _unloadScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _unloadScratch.Count; i++)
            {
                UnloadChunk(_unloadScratch[i]);
            }

            // Cancel in-flight builds no longer desired
            _unloadScratch.Clear();
            foreach (var kvp in _inFlight)
            {
                if (!_desiredCoords.Contains(kvp.Key))
                {
                    _unloadScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _unloadScratch.Count; i++)
            {
                Vector2Int coord = _unloadScratch[i];
                if (_inFlight.TryGetValue(coord, out var artifact))
                {
                    artifact.Dispose();
                    _inFlight.Remove(coord);
                }
            }

            // Refresh Far-Horizon LOD impostors ring (ViewRadiusChunks < dist <= HorizonRadiusChunks)
            _horizonQueue.Clear();
            if (_enableFarHorizonImpostors && _horizonManager != null && _horizonRadiusChunks > r)
            {
                int hr = _horizonRadiusChunks;
                _horizonManager.HideOutsideOrInside(center, r, hr);
                int rSq = r * r + 1;
                int hrSq = hr * hr + 1;

                for (int dz = -hr; dz <= hr; dz++)
                {
                    for (int dx = -hr; dx <= hr; dx++)
                    {
                        int dSq = dx * dx + dz * dz;
                        if (dSq <= rSq || dSq > hrSq) continue;

                        var coord = new Vector2Int(center.x + dx, center.y + dz);
                        if (_activeChunks.ContainsKey(coord) || _horizonManager.Contains(coord)) continue;

                        Vector3 chunkCenter = Helper.GetChunkWorldCenter(coord, _settings.ChunkSize);
                        _horizonQueue.Enqueue(coord, (chunkCenter - focusWorldPos).sqrMagnitude);
                    }
                }
            }
        }

        private void PumpHorizonImpostors()
        {
            if (!_enableFarHorizonImpostors || _horizonManager == null || _horizonQueue.Count == 0 || _context == null)
                return;

            // Build up to 2 far-horizon impostors per frame via Burst jobs (sub-millisecond)
            int built = 0;
            while (built < 2 && _horizonQueue.Count > 0)
            {
                Vector2Int coord = _horizonQueue.Dequeue();
                if (_activeChunks.ContainsKey(coord) || _horizonManager.Contains(coord)) continue;
                _horizonManager.ShowImpostor(_context, coord);
                built++;
            }
        }

        private void DispatchPendingBuilds()
        {
            while (_inFlight.Count < _maxConcurrentBuilds && _loadQueue.Count > 0)
            {
                Vector2Int coord = _loadQueue.Dequeue();
                if (_activeChunks.ContainsKey(coord) || _inFlight.ContainsKey(coord)) continue;

                var artifact = new ChunkArtifact(coord, _context.TerrainDataPool);
                _inFlight[coord] = artifact;

                WorldContext ctx = _context;
                if (_useBurstHeightmapJobs && _burstHeightmapStage != null)
                {
                    // Run Burst IJobParallelFor heightmap pass across all CPU cores first
                    using (TimeLogger.Measure("BurstHeightmap", coord.ToString()))
                    {
                        _burstHeightmapStage.ExecuteWithBurstJob(ctx, artifact);
                    }
                }

                _pipeline.ComputeOffMainThreadAsync(ctx, artifact).ContinueWith(_ =>
                {
                    Dispatcher.Enqueue(() =>
                    {
                        if (this == null || _context != ctx) return;
                        _budgetRunner.Enqueue(() => FinalizeChunkOnMainThread(coord, artifact));
                    });
                });
            }
        }

        private void FinalizeChunkOnMainThread(Vector2Int coord, ChunkArtifact artifact)
        {
            _inFlight.Remove(coord);

            if (artifact.Lifetime.IsTerminated || _context == null)
            {
                artifact.Dispose();
                return;
            }

            var go = new GameObject($"Chunk_{coord.x}_{coord.y}");
            go.transform.SetParent(transform, false);

            var root = go.AddComponent<ChunkRoot>();
            Vector3 origin = InternalHelper.ChunkToWorldOrigin(coord, _settings.ChunkSize);
            root.Initialize(coord, origin, _settings.TerrainMaterial);

            _pipeline.ApplyOnMainThread(_context, artifact, root);
            _activeChunks[coord] = root;
            _horizonManager?.HideImpostor(coord);

            UpdateNeighborStitching(coord);
            Events.RaiseChunkLoaded(root);
        }

        private void UnloadChunk(Vector2Int coord)
        {
            if (!_activeChunks.TryGetValue(coord, out ChunkRoot root)) return;
            _activeChunks.Remove(coord);

            if (root != null)
            {
                int saved = root.CaptureManualHeightEdits(_manualEdits);
                if (saved > 0) Events.RaiseManualEditRecorded(coord, saved);

                root.UnbindAndDispose();
                Helper.SafeDestroy(root.gameObject);
            }

            UpdateNeighborStitching(coord);
            Events.RaiseChunkUnloaded(coord);
        }

        private void UpdateNeighborStitching(Vector2Int coord)
        {
            StitchSingle(coord);
            StitchSingle(new Vector2Int(coord.x - 1, coord.y));
            StitchSingle(new Vector2Int(coord.x + 1, coord.y));
            StitchSingle(new Vector2Int(coord.x, coord.y - 1));
            StitchSingle(new Vector2Int(coord.x, coord.y + 1));
        }

        private void StitchSingle(Vector2Int coord)
        {
            if (!_activeChunks.TryGetValue(coord, out ChunkRoot center) || center == null) return;

            _activeChunks.TryGetValue(new Vector2Int(coord.x - 1, coord.y), out ChunkRoot left);
            _activeChunks.TryGetValue(new Vector2Int(coord.x, coord.y + 1), out ChunkRoot top);
            _activeChunks.TryGetValue(new Vector2Int(coord.x + 1, coord.y), out ChunkRoot right);
            _activeChunks.TryGetValue(new Vector2Int(coord.x, coord.y - 1), out ChunkRoot bottom);

            center.SetNeighbors(left, top, right, bottom);
        }
    }
}
