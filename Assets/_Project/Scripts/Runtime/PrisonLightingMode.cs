using System;
using System.Collections.Generic;
using GlistPrison.Interactions;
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
        private readonly List<Light> roomLamps = new();
        private readonly List<Renderer> roomBulbs = new();

        private void Start()
        {
            if (gameObject.scene.name == "PrisonLayout")
            {
                SoftenCorridorLights();
                AddRoomLights();
                var window = new GameObject("Corridor Daylight Window");
                window.transform.SetParent(transform, false);
                window.AddComponent<CorridorDaylightWindow>().Install();
            }
            SetDayMode(dayMode);
        }

        private void SoftenCorridorLights()
        {
            foreach (var light in lamps)
            {
                if (light == null) continue;
                if (light.type == LightType.Spot && light.name.StartsWith("Pendant Warm Spot", StringComparison.Ordinal))
                {
                    light.innerSpotAngle = 46f;
                    light.spotAngle = 132f;
                    light.range = 10.5f;
                    light.intensity = 8.5f;
                    light.colorTemperature = 3500f;
                    light.shadowStrength = .8f;
                }
                else if (light.name == "Pendant Soft Fill")
                {
                    light.range = 9f;
                    light.intensity = 2.5f;
                    light.colorTemperature = 4300f;
                    light.shadowStrength = .52f;
                }
            }
        }

        private void AddRoomLights()
        {
            var fixtures = GameObject.Find("Corridor Pendant Fixtures")?.transform;
            if (fixtures == null || fixtures.childCount == 0) return;

            CreateRoomLights("Dining", fixtures.GetChild(0), new Vector2[]
            {
                new(11.5f, 2.8f), new(17.5f, 2.8f), new(14.5f, 6.5f), new(11.5f, 10.1f),
                new(17.5f, 10.1f), new(14.5f, 13.6f), new(11.5f, 16.8f), new(17.5f, 16.8f)
            });
            CreateRoomLights("Library", fixtures.GetChild(0), new Vector2[]
            {
                new(-15.5f, -11), new(-6f, -11), new(-15.5f, -4), new(-6f, -4)
            });
        }

        private void CreateRoomLights(string room, Transform template, Vector2[] positions)
        {
            var group = new GameObject(room + " Ceiling Lights").transform;
            group.SetParent(transform, false);
            foreach (var position in positions)
            {
                var ceiling = new Vector3(position.x, 2.2f, position.y);
                float height = Physics.Raycast(ceiling, Vector3.up, out var hit, 2.8f) ? hit.point.y : 4.56f;
                var fixture = Instantiate(template, new Vector3(position.x, height, position.y), template.rotation, group);
                fixture.name = room + " Pendant Fixture";
                foreach (var renderer in fixture.GetComponentsInChildren<Renderer>(true))
                    if (renderer.name.Contains("FrostedBulb", StringComparison.Ordinal))
                        roomBulbs.Add(renderer);

                var source = new GameObject(room + " Pendant Light").AddComponent<Light>();
                source.transform.SetParent(fixture, false);
                source.transform.position = new Vector3(position.x, height - .65f, position.y);
                source.type = LightType.Point;
                source.range = 8.5f;
                source.intensity = 5f;
                source.useColorTemperature = true;
                source.colorTemperature = 3850f;
                source.shadows = LightShadows.None;
                roomLamps.Add(source);
            }
        }

        public void SetDayMode(bool isDay)
        {
            dayMode = isDay;
            foreach (var light in lamps) if (light) light.enabled = !isDay;
            foreach (var light in roomLamps) light.enabled = !isDay;
            // Evening uses pendant fill and the six warm interior cell sources.
            // Avoid overlapping both full lighting rigs and exhausting URP's shadow-slice limit.
            foreach (var light in daylight) if (light) light.enabled = isDay;
            foreach (var light in daylight) if (light) light.intensity = isDay ? 6f : 2.2f;
            foreach (var renderer in haze) if (renderer) renderer.enabled = !isDay;
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", isDay ? Color.black : new Color(1, .72f, .44f) * 4f);
            foreach (var renderer in glowingGlass) if (renderer) renderer.SetPropertyBlock(block);
            foreach (var renderer in roomBulbs) renderer.SetPropertyBlock(block);
            block.SetColor("_EmissionColor", isDay ? Color.black : new Color(1, .72f, .44f) * .15f);
            if(glowingReflectors!=null) foreach(var renderer in glowingReflectors) if(renderer) renderer.SetPropertyBlock(block);
            var maps = isDay ? dayReflections : eveningReflections;
            if (reflections != null && maps != null)
                for (int i = 0; i < Mathf.Min(reflections.Length, maps.Length); i++)
                    if (reflections[i] && maps[i]) reflections[i].customBakedTexture = maps[i];
        }
    }
}
