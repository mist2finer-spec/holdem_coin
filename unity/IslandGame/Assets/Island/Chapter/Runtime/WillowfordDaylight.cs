using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IslandGame
{
    // Created after Willowford's async load. All overrides have the same lifetime as this tile.
    public sealed class WillowfordDaylight : MonoBehaviour
    {
        const string Folder = "WillowfordDay/";
        internal static readonly Quaternion SunRotation = Quaternion.Euler(48, 19, 0);
        static readonly Color TownSun = new Color(1, .91f, .765f), TownFill = new Color(.48f, .67f, .93f);
        struct LightState
        {
            public Color color;
            public float intensity, shadowStrength;
            public Quaternion rotation;
            public LightState(Light light)
            {
                color = light.color;
                intensity = light.intensity;
                shadowStrength = light.shadowStrength;
                rotation = light.transform.rotation;
            }
            public void Restore(Light light)
            {
                if (!light) return;
                light.color = color;
                light.intensity = intensity;
                light.shadowStrength = shadowStrength;
                light.transform.rotation = rotation;
            }
        }

        struct MaterialSet
        {
            public MeshRenderer renderer;
            public Material[] original, daylight;
            public BattleOccluder occluder;
            public void Set(bool on)
            {
                occluder?.ClearFade();
                renderer.sharedMaterials = on ? daylight : original;
            }
        }

        readonly List<MaterialSet> surfaces = new List<MaterialSet>();
        readonly List<Object> owned = new List<Object>();
        Camera view;
        BattleDioramaLook look;
        Light sun, fill;
        UniversalAdditionalLightData cookieData;
        bool createdLightData;
        LightState oldSun, oldFill;
        Color oldSky, oldEquator, oldGround, oldFogColor;
        FogMode oldFogMode;
        float oldStart, oldEnd;
        bool oldFog;
        Material oldSkybox, skyMaterial;
        Texture oldCookie;
        Texture2D cloudCookie;
        Vector2 oldCookieSize, oldCookieOffset;
        CameraClearFlags oldClear;
        GameObject air;
        float windTime;
        WillowfordPaint paint;
        ChapterLookSettings lookSettings;
        WillowfordStageLook stage;
        public WillowfordColorMode ColorMode { get; private set; } = WillowfordColorMode.Deep;
        public bool DaylightEnabled { get; private set; }

        public void Initialize(Camera camera, BattleDioramaLook diorama, MeshRenderer[] placed)
        {
            view = camera;
            look = diorama;
            lookSettings = ChapterLookSettings.Load();
            sun = RenderSettings.sun;
            if (!view || !look || !look.Active || !sun) return;
            foreach (var light in transform.parent.GetComponentsInChildren<Light>())
                if (light != sun && light.type == LightType.Directional) { fill = light; break; }

            cookieData = sun.GetComponent<UniversalAdditionalLightData>();
            if (!cookieData)
            {
                cookieData = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
                createdLightData = true;
            }
            var sky = Resources.Load<Texture2D>(Folder + "SkyBands");
            cloudCookie = Resources.Load<Texture2D>(Folder + "CloudLight");
            skyMaterial = MakeMaterial("DaySky");
            skyMaterial.SetTexture("_SkyMap", sky);
            air = new GameObject("버드나루 낮 대기");
            air.transform.SetParent(transform, false);
            air.transform.rotation = Quaternion.identity;
            air.layer = ChapterBoundaryProps.SceneryLayer;
            air.SetActive(false);
            CreateGrade();
            var reflection = MakeMaterial("CreekReflection");
            reflection.SetTexture("_SkyMap", sky);
            var airShader = Resources.Load<Shader>(Folder + "AirBrush");
            var brushes = Resources.Load<Texture2D>(Folder + "AirBrushes");
            var effects = new WillowfordAir(air.transform, view, airShader, brushes, owned);
            var charShader = Resources.Load<Shader>(Folder + "Resident");
            var palette = new Dictionary<Material, Material>();
            foreach (var renderer in placed)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var meshName = filter.sharedMesh.name;
                if (meshName == "물길 · 버드내") AddReflection(filter, reflection);
                if (meshName == "지면 · 버드나루") TintStone(renderer, new Color(.955f, .875f, .755f));
                if (meshName == "SRC_village:Masons_Arch") TintStone(renderer, new Color(.965f, .91f, .84f));
                if (IsResident(meshName)) AddResident(renderer, charShader, palette);
                effects.Place(filter);
            }
            SetDaylight(true);
            var paintShader = Resources.Load<Shader>(Folder + "TownPaint");
            if (paintShader)
            {
                paint = new WillowfordPaint(placed, paintShader, owned, lookSettings ? lookSettings.propHeight : 0);
                paint.Apply(ColorMode);
#if DEVELOPMENT_BUILD
                Debug.Log($"[ChapterTown] Willowford surface palette applied: {ColorMode}");
#endif
            }
        }

        public void SetColorMode(WillowfordColorMode mode)
        {
            ColorMode = mode;
            if (DaylightEnabled) paint?.Apply(mode);
        }

        Material MakeMaterial(string shaderName)
        {
            var material = new Material(Resources.Load<Shader>(Folder + shaderName));
            owned.Add(material);
            return material;
        }

        void CreateGrade()
        {
            var volume = air.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 28;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            var grade = profile.Add<ColorAdjustments>();
            grade.contrast.Override(14);
            grade.saturation.Override(32);
            grade.postExposure.Override(-.55f);
            var white = profile.Add<WhiteBalance>();
            white.temperature.Override(6);
            white.tint.Override(4);
            owned.Add(grade);
            owned.Add(white);
            stage = new WillowfordStageLook(lookSettings, grade, white);
            owned.Add(profile);
        }

        internal static bool IsResident(string mesh)
        {
            return mesh == "SRC_village:Forge_Smith" || mesh == "SRC_village:Ferry_Keeper" ||
                   mesh == "SRC_village:Oven_Baker" || mesh == "SRC_village:Linen_Dyer";
        }

        void AddResident(MeshRenderer renderer, Shader shader, Dictionary<Material, Material> palette)
        {
            var cover = renderer.GetComponent<BattleOccluder>();
            cover?.ClearFade();
            var source = renderer.sharedMaterials;
            var lit = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                var original = source[i];
                if (!palette.TryGetValue(original, out var material))
                {
                    material = new Material(shader) { name = original.name + " · 버드나루 낮", mainTexture = original.mainTexture };
                    material.color = original.GetColor("baseColorFactor");
                    material.SetVector("_BaseMap_ST", original.GetVector("baseColorTexture_ST"));
                    material.SetFloat("_Cull", original.GetFloat("_Cull"));
                    palette.Add(original, material);
                    owned.Add(material);
                }
                lit[i] = material;
            }
            surfaces.Add(new MaterialSet { renderer = renderer, original = source, daylight = lit, occluder = cover });
        }

        void TintStone(MeshRenderer renderer, Color daylightTint)
        {
            var cover = renderer.GetComponent<BattleOccluder>();
            cover?.ClearFade();
            var source = renderer.sharedMaterials;
            var tinted = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                var material = new Material(source[i]) { name = source[i].name + " · 볕 든 돌" };
                material.SetColor("baseColorFactor", source[i].GetColor("baseColorFactor") * daylightTint);
                tinted[i] = material;
                owned.Add(material);
            }
            surfaces.Add(new MaterialSet { renderer = renderer, original = source, daylight = tinted, occluder = cover });
        }

        void AddReflection(MeshFilter water, Material material)
        {
            // Share the original water surface so the reflection stops exactly against the banks.
            var go = new GameObject("버드내 하늘 반사");
            go.layer = air.layer;
            var t = go.transform;
            t.SetParent(water.transform, false);
            t.SetParent(air.transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = water.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void SetDaylight(bool on)
        {
            if (!air || DaylightEnabled == on) return;
            DaylightEnabled = on;
            if (on)
            {
                oldSun = new LightState(sun);
                if (fill) oldFill = new LightState(fill);
                oldCookie = sun.cookie;
                oldCookieSize = cookieData.lightCookieSize;
                oldCookieOffset = cookieData.lightCookieOffset;
                oldSkybox = RenderSettings.skybox;
                oldClear = view.clearFlags;
                oldSky = RenderSettings.ambientSkyColor;
                oldEquator = RenderSettings.ambientEquatorColor;
                oldGround = RenderSettings.ambientGroundColor;
                oldFog = RenderSettings.fog;
                oldFogMode = RenderSettings.fogMode;
                oldFogColor = RenderSettings.fogColor;
                oldStart = RenderSettings.fogStartDistance;
                oldEnd = RenderSettings.fogEndDistance;

                sun.color = stage.CommonLight ? lookSettings.keyColor : TownSun;
                sun.intensity = 1.26f;
                sun.shadowStrength = .79f;
                sun.transform.rotation = SunRotation;
                sun.cookie = cloudCookie;
                cookieData.lightCookieSize = new Vector2(31, 34);
                ApplyWind();
                if (fill)
                {
                    fill.color = stage.CommonLight ? lookSettings.fillColor : TownFill;
                    fill.intensity = .34f;
                    fill.transform.rotation = Quaternion.Euler(27, 202, 0);
                }
                skyMaterial.SetVector("_TownSunDirection", -sun.transform.forward);
                RenderSettings.skybox = skyMaterial;
                view.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.ambientSkyColor = new Color(.36f, .47f, .58f);
                RenderSettings.ambientEquatorColor = new Color(.235f, .29f, .33f);
                RenderSettings.ambientGroundColor = new Color(.15f, .135f, .12f);
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(.49f, .73f, .84f);
                RenderSettings.fogStartDistance = 21;
                RenderSettings.fogEndDistance = 106;
            }
            if (!on) paint?.Apply(WillowfordColorMode.FirstDaylight);
            foreach (var surface in surfaces)
                if (surface.renderer) surface.Set(on);
            if (on) paint?.Apply(ColorMode);
            stage.Apply(on);
            air.SetActive(on);
            if (look && look.Active) look.SetTownDaylight(on);
            if (!on)
            {
                oldSun.Restore(sun);
                oldFill.Restore(fill);
                if (sun) sun.cookie = oldCookie;
                if (cookieData)
                {
                    cookieData.lightCookieSize = oldCookieSize;
                    cookieData.lightCookieOffset = oldCookieOffset;
                }
                if (view) view.clearFlags = oldClear;
                RenderSettings.skybox = oldSkybox;
                RenderSettings.ambientSkyColor = oldSky;
                RenderSettings.ambientEquatorColor = oldEquator;
                RenderSettings.ambientGroundColor = oldGround;
                RenderSettings.fogMode = oldFogMode;
                RenderSettings.fogColor = oldFogColor;
                RenderSettings.fogStartDistance = oldStart;
                RenderSettings.fogEndDistance = oldEnd;
                RenderSettings.fog = oldFog;
            }
        }

        // Colour stage 2: re-reads the ChapterLookSettings switches (B, C) while the town is shown.
        public void RefreshLook()
        {
            if (!DaylightEnabled) return;
            stage.Apply(true);
            sun.color = stage.CommonLight ? lookSettings.keyColor : TownSun;
            if (fill) fill.color = stage.CommonLight ? lookSettings.fillColor : TownFill;
        }

        void ApplyWind()
        {
            cookieData.lightCookieOffset = new Vector2(windTime * .27f + 1.2f, windTime * -.21f + 2.4f);
        }

        void Update()
        {
#if UNITY_EDITOR
            if (DaylightEnabled && Input.GetKeyDown(KeyCode.F10))
                SetColorMode(ColorMode == WillowfordColorMode.Painted ? WillowfordColorMode.Deep :
                    ColorMode == WillowfordColorMode.Deep ? WillowfordColorMode.FirstDaylight : WillowfordColorMode.Painted);
#endif
            if (!DaylightEnabled) return;
            windTime += Time.deltaTime;
            ApplyWind();
        }

        void OnDisable() => SetDaylight(false);

        void OnDestroy()
        {
            SetDaylight(false);
            if (createdLightData && cookieData) Destroy(cookieData);
            foreach (var item in owned) if (item) Destroy(item);
        }
    }
}
