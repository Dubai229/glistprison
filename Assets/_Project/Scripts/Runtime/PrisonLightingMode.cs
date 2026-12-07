using UnityEngine;

namespace GlistPrison
{
    /// <summary>Local visual presets, ready to be driven by a future synchronized day/night clock.</summary>
    public sealed class PrisonLightingMode : MonoBehaviour
    {
        public Light[] lamps;
        public Light[] daylight;
        public Renderer[] glowingGlass;
        public Renderer[] glowingReflectors;
        public Renderer[] haze;
        public bool dayMode;
        public ReflectionProbe[] reflections;
        public Cubemap[] dayReflections;
        public Cubemap[] eveningReflections;
        private void Start() => SetDayMode(dayMode);

        public void SetDayMode(bool isDay)
        {
            dayMode = isDay;
            foreach (var light in lamps) if (light) light.enabled = !isDay;
            // Evening uses pendant fill and the six warm interior cell sources.
            // Avoid overlapping both full lighting rigs and exhausting URP's shadow-slice limit.
            foreach (var light in daylight) if (light) light.enabled = isDay;
            foreach (var light in daylight) if (light) light.intensity = isDay ? 6f : 2.2f;
            foreach (var renderer in haze) if (renderer) renderer.enabled = !isDay;
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", isDay ? Color.black : new Color(1, .72f, .44f) * 4f);
            foreach (var renderer in glowingGlass) if (renderer) renderer.SetPropertyBlock(block);
            block.SetColor("_EmissionColor", isDay ? Color.black : new Color(1, .72f, .44f) * .15f);
            if(glowingReflectors!=null) foreach(var renderer in glowingReflectors) if(renderer) renderer.SetPropertyBlock(block);
            var maps = isDay ? dayReflections : eveningReflections;
            if (reflections != null && maps != null)
                for (int i = 0; i < Mathf.Min(reflections.Length, maps.Length); i++)
                    if (reflections[i] && maps[i]) reflections[i].customBakedTexture = maps[i];
        }
    }
}
