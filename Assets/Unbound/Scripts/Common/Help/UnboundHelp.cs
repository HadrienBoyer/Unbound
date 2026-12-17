namespace Unbound.Common.Help
{
    /// <summary>
    /// Centralized contextual help strings and documentation references
    /// displayed in Unbound inspectors and editor windows.
    /// </summary>
    public static class UnboundHelp
    {
        public const string Version = "1.0.0";
        public const string DocumentationPath = "Assets/Unbound/Documentation/Architecture.md";

        public const string StreamerOverview =
            "Streams endless terrain chunks around the target Transform using pooled TerrainData " +
            "and a strict per-frame millisecond budget. Manual terrain edits are preserved per chunk.";

        public const string Corner4Overview =
            "Corner4 assigns macro biome, elevation tier, and connectivity attributes to 4-corner cells " +
            "so neighboring chunks blend seamlessly with continuous cliffs, valleys, and roads.";

        public const string POIOverview =
            "POIs stamp flattened pads into terrain heightmaps and automatically connect via A* roads " +
            "(POIPathJob) that respect slope limits and water levels.";
    }
}
