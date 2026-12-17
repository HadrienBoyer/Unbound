# Unbound Content — Biomes & World Presets

Run **Tools > Unbound > Generate Default Biome Assets** in the Unity Editor to
create all 6 ready-to-use `BiomeProfile` ScriptableObject assets (`Coast`,
`Plains`, `Forest`, `Highlands`, `Alpine`, `Desert`) and `DefaultBiomeDatabase.asset`
directly inside `Assets/Unbound/Content/Biomes/`.

If no `BiomeDatabase` is assigned on `WorldStreamer`, Unbound automatically falls
back to these exact same 6 built-in presets at runtime.
