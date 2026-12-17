namespace Unbound.Corner4
{
    /// <summary>
    /// 4-corner bitmask resolver (Wang / Marching-Squares style) for detecting
    /// cliff transitions, terrace edges, and coastlines across macro cells.
    /// Bit layout: bit0=SW(0,0), bit1=SE(1,0), bit2=NW(0,1), bit3=NE(1,1).
    /// </summary>
    public static class Corner4TileRules
    {
        public static byte ComputeElevationMask(in CornerNode sw, in CornerNode se, in CornerNode nw, in CornerNode ne, int minTier)
        {
            byte mask = 0;
            if (sw.ElevationTier >= minTier) mask |= 1 << 0;
            if (se.ElevationTier >= minTier) mask |= 1 << 1;
            if (nw.ElevationTier >= minTier) mask |= 1 << 2;
            if (ne.ElevationTier >= minTier) mask |= 1 << 3;
            return mask;
        }

        public static bool IsCliffEdge(byte mask) => mask != 0 && mask != 15;

        public static bool IsDiagonalSaddle(byte mask) => mask == 0b1001 || mask == 0b0110;

        /// <summary>
        /// Computes a terrace sharpness factor [0..1] when neighboring macro corners
        /// differ in elevation tier, creating natural cliff ledges instead of mushy slopes.
        /// </summary>
        public static float ComputeTerraceFactor(in CornerNode sw, in CornerNode se, in CornerNode nw, in CornerNode ne)
        {
            int minT = sw.ElevationTier;
            int maxT = sw.ElevationTier;

            if (se.ElevationTier < minT) minT = se.ElevationTier;
            if (se.ElevationTier > maxT) maxT = se.ElevationTier;
            if (nw.ElevationTier < minT) minT = nw.ElevationTier;
            if (nw.ElevationTier > maxT) maxT = nw.ElevationTier;
            if (ne.ElevationTier < minT) minT = ne.ElevationTier;
            if (ne.ElevationTier > maxT) maxT = ne.ElevationTier;

            int diff = maxT - minT;
            return diff <= 0 ? 0f : (diff == 1 ? 0.35f : 0.7f);
        }
    }
}
