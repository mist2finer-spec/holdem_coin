using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame
{
    // Applies a TutorialStageLook on top of the game look that BattleDioramaLook already set, and undoes its own part.
    // It reads the diorama's results (ambient colours, key/fill lights, converted stage materials) as the base, so
    // re-applying another look never compounds. The battle lights are found by the names BattleDioramaLook uses.
    public sealed class TutorialStageLookApplier : IDisposable
    {
        const string KeyLightName = "warm key";
        const string FillLightName = "cool fill";
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        sealed class LightBase
        {
            public float intensity;
            public Color color;
        }

        readonly Dictionary<Light, LightBase> lightBases = new Dictionary<Light, LightBase>();
        readonly Dictionary<Material, Color> materialBases = new Dictionary<Material, Color>();
        readonly List<Renderer> scratch = new List<Renderer>(256);
        Color baseSky;
        Color baseEquator;
        Color baseGround;
        bool hasAmbientBase;
        Camera camera;

        public TutorialStageLook Current { get; private set; }

        public void Apply(TutorialStageLook look, Camera view, Transform stage)
        {
            camera = view;
            CaptureBase(stage);
            Current = look;
            if (look == null)
            {
                RestoreBase();
                return;
            }

            ApplySky(look);
            ApplyFog(look);
            ApplyAmbient(look);
            ApplyLights(look);
            ApplyMaterials(look);
        }

        public void Dispose()
        {
            RestoreBase();
            if (camera)
            {
                var sky = camera.GetComponent<Skybox>();
                if (sky)
                {
                    sky.material = null;
                    sky.enabled = false;
                }

                camera.clearFlags = CameraClearFlags.SolidColor;
            }

            lightBases.Clear();
            materialBases.Clear();
            hasAmbientBase = false;
            camera = null;
            Current = null;
        }

        void CaptureBase(Transform stage)
        {
            if (!hasAmbientBase)
            {
                baseSky = RenderSettings.ambientSkyColor;
                baseEquator = RenderSettings.ambientEquatorColor;
                baseGround = RenderSettings.ambientGroundColor;
                hasAmbientBase = true;
            }

            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (lightBases.ContainsKey(light) || !IsBattleLight(light))
                {
                    continue;
                }

                lightBases.Add(light, new LightBase { intensity = light.intensity, color = light.color });
            }

            if (!stage)
            {
                return;
            }

            scratch.Clear();
            stage.GetComponentsInChildren(true, scratch);
            foreach (var renderer in scratch)
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material && !materialBases.ContainsKey(material) && material.HasProperty(BaseColor))
                    {
                        materialBases.Add(material, material.GetColor(BaseColor));
                    }
                }
            }

            scratch.Clear();
        }

        void RestoreBase()
        {
            if (hasAmbientBase)
            {
                RenderSettings.ambientSkyColor = baseSky;
                RenderSettings.ambientEquatorColor = baseEquator;
                RenderSettings.ambientGroundColor = baseGround;
            }

            foreach (var pair in lightBases)
            {
                if (pair.Key)
                {
                    pair.Key.intensity = pair.Value.intensity;
                    pair.Key.color = pair.Value.color;
                }
            }

            foreach (var pair in materialBases)
            {
                if (pair.Key)
                {
                    pair.Key.SetColor(BaseColor, pair.Value);
                }
            }
        }

        static bool IsBattleLight(Light light)
        {
            return light.name.Contains(KeyLightName) || light.name.Contains(FillLightName);
        }

        void ApplySky(TutorialStageLook look)
        {
            if (!camera)
            {
                return;
            }

            var sky = camera.GetComponent<Skybox>();
            if (!sky)
            {
                sky = camera.gameObject.AddComponent<Skybox>();
            }

            sky.material = look.skybox;
            sky.enabled = look.skybox;
            camera.clearFlags = look.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        }

        static void ApplyFog(TutorialStageLook look)
        {
            RenderSettings.fog = look.fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = look.fogStart;
            RenderSettings.fogEndDistance = look.fogEnd;
            RenderSettings.fogColor = look.fogColor;
        }

        void ApplyAmbient(TutorialStageLook look)
        {
            RenderSettings.ambientSkyColor = baseSky * look.ambientTint;
            RenderSettings.ambientEquatorColor = baseEquator * look.ambientTint;
            RenderSettings.ambientGroundColor = baseGround * look.ambientTint;
        }

        void ApplyLights(TutorialStageLook look)
        {
            foreach (var pair in lightBases)
            {
                var light = pair.Key;
                if (!light)
                {
                    continue;
                }

                bool key = light.name.Contains(KeyLightName);
                light.intensity = pair.Value.intensity * (key ? look.keyIntensityScale : look.fillIntensityScale);
                light.color = key ? pair.Value.color * look.keyTint : pair.Value.color;
            }
        }

        void ApplyMaterials(TutorialStageLook look)
        {
            foreach (var pair in materialBases)
            {
                if (pair.Key)
                {
                    pair.Key.SetColor(BaseColor, pair.Value * look.albedoTint);
                }
            }
        }
    }
}
