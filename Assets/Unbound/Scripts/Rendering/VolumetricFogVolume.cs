using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Unbound.Rendering
{
    /// <summary>
    /// URP Volume override controlling Unbound's atmospheric height & distance volumetric fog.
    /// </summary>
    [Serializable]
    [VolumeComponentMenu("Unbound/Volumetric Fog")]
    public sealed class VolumetricFogVolume : VolumeComponent, IPostProcessComponent
    {
        public BoolParameter Enabled = new BoolParameter(true);
        public ColorParameter FogColor = new ColorParameter(new Color(0.68f, 0.78f, 0.88f, 1f), true, false, true);
        public ColorParameter SunScatterColor = new ColorParameter(new Color(1f, 0.9f, 0.72f, 1f), true, false, true);

        public ClampedFloatParameter Density = new ClampedFloatParameter(0.0045f, 0f, 0.05f);
        public FloatParameter BaseHeight = new FloatParameter(18f);
        public ClampedFloatParameter HeightFalloff = new ClampedFloatParameter(0.035f, 0.001f, 0.5f);
        public MinFloatParameter StartDistance = new MinFloatParameter(25f, 0f);
        public ClampedFloatParameter MaxOpacity = new ClampedFloatParameter(0.92f, 0f, 1f);
        public ClampedFloatParameter SunScatterPower = new ClampedFloatParameter(6f, 1f, 32f);
        public ClampedFloatParameter SunScatterIntensity = new ClampedFloatParameter(0.45f, 0f, 2f);

        public bool IsActive() => Enabled.value && Density.value > 0.00001f && MaxOpacity.value > 0.001f;
        public bool IsTileCompatible() => false;
    }
}
