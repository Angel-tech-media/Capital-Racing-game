using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AbujaRush.Rendering
{
    public class AbujaRenderingManager : MonoBehaviour
    {
        public static AbujaRenderingManager Instance { get; private set; }

        public enum WeatherState
        {
            Dry = 0,
            PostRainWet = 1,
            LightRain = 2
        }

        public static readonly string[] TechniqueNames =
        {
            "1. Procedural Noise",
            "2. Normal Mapping",
            "3. Roughness / Smoothness",
            "4. Ambient Occlusion",
            "5. Soft Directional Shadows",
            "6. Subsurface Translucency",
            "7. Planar Reflections",
            "8. Water Caustics",
            "9. Fresnel Rim Lighting",
            "10. Volumetric Fog",
            "11. Emissive Bloom",
            "12. ACES Tone Mapping"
        };

        public static readonly string[] WeatherNames =
        {
            "DRY HARMATTAN",
            "POST-RAIN WET (GOLDEN HOUR)",
            "LIGHT RAIN"
        };

        public static float VolumetricFogGlobalStrength { get; private set; } = 1.0f;

        private readonly bool[] techniqueEnabled = new bool[12];
        private WeatherState currentWeather = WeatherState.PostRainWet;
        private float currentWetness = 0.78f;
        private float targetWetness = 0.78f;
        private float currentRain = 0.0f;
        private float targetRain = 0.0f;

        private AbujaPlanarReflection planarReflection;
        private ParticleSystem rainParticles;
        private bool showInspector;
        private Rect panelRect = new Rect(16f, 120f, 300f, 435f);
        private float smoothedDelta = 0.016f;
        private Light cachedSun;

        private static readonly int IdInit = Shader.PropertyToID("_AbujaStage2Initialized");
        private static readonly int IdNoise = Shader.PropertyToID("_AbujaNoiseStrength");
        private static readonly int IdNormal = Shader.PropertyToID("_AbujaNormalStrength");
        private static readonly int IdRough = Shader.PropertyToID("_AbujaRoughnessEnabled");
        private static readonly int IdSSS = Shader.PropertyToID("_AbujaTranslucencyStrength");
        private static readonly int IdPlanar = Shader.PropertyToID("_AbujaPlanarReflectionStrength");
        private static readonly int IdCaustics = Shader.PropertyToID("_AbujaWaterCausticsStrength");
        private static readonly int IdFresnel = Shader.PropertyToID("_AbujaFresnelStrength");
        private static readonly int IdVolFog = Shader.PropertyToID("_AbujaVolumetricFogStrength");
        private static readonly int IdWetness = Shader.PropertyToID("_AbujaRoadWetness");
        private static readonly int IdRain = Shader.PropertyToID("_AbujaRainIntensity");

        public static AbujaRenderingManager EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            GameObject go = GameObject.Find("AbujaRenderingManager");
            if (go == null)
                go = new GameObject("AbujaRenderingManager");

            AbujaRenderingManager mgr = go.GetComponent<AbujaRenderingManager>();
            if (mgr == null)
                mgr = go.AddComponent<AbujaRenderingManager>();

            Instance = mgr;
            mgr.EnsureInitialized();
            return mgr;
        }

        public static void SetDefaultGlobals()
        {
            Shader.SetGlobalFloat(IdInit, 1f);
            Shader.SetGlobalFloat(IdNoise, 1f);
            Shader.SetGlobalFloat(IdNormal, 1f);
            Shader.SetGlobalFloat(IdRough, 1f);
            Shader.SetGlobalFloat(IdSSS, 1f);
            Shader.SetGlobalFloat(IdPlanar, 1f);
            Shader.SetGlobalFloat(IdCaustics, 1f);
            Shader.SetGlobalFloat(IdFresnel, 1f);
            Shader.SetGlobalFloat(IdVolFog, 1f);
            Shader.SetGlobalFloat(IdWetness, 0.78f);
            Shader.SetGlobalFloat(IdRain, 0f);
            VolumetricFogGlobalStrength = 1f;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureInitialized();
        }

        private bool initialized;

        void EnsureInitialized()
        {
            if (initialized)
                return;
            initialized = true;

            for (int i = 0; i < techniqueEnabled.Length; i++)
                techniqueEnabled[i] = true;

            planarReflection = GetComponent<AbujaPlanarReflection>();
            if (planarReflection == null)
                planarReflection = gameObject.AddComponent<AbujaPlanarReflection>();

            EnsureRainParticles();
            ApplyWeatherTargets(currentWeather, immediate: true);
            PushAllGlobals();
            ApplyExternalToggles();
        }

        void EnsureRainParticles()
        {
            if (rainParticles != null)
                return;

            GameObject rObj = new GameObject("AbujaRainParticles");
            rObj.transform.SetParent(transform, false);
            rainParticles = rObj.AddComponent<ParticleSystem>();

            var main = rainParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = Application.isMobilePlatform ? 320 : 650;
            main.startLifetime = 0.65f;
            main.startSpeed = 34f;
            main.startSize = 0.045f;
            main.startColor = new Color(0.86f, 0.92f, 1.0f, 0.42f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.6f;

            var emission = rainParticles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = rainParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 2f, 54f);
            shape.rotation = new Vector3(90f, 0f, 0f);

            var psr = rainParticles.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.055f;
            psr.lengthScale = 2.6f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Particles/Standard Unlit");
            if (s != null)
            {
                Material m = new Material(s) { name = "Abuja_RainStreak_Mat" };
                m.color = new Color(0.85f, 0.91f, 1.0f, 0.36f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.85f, 0.91f, 1.0f, 0.36f));
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                psr.material = m;
            }
            rObj.transform.rotation = Quaternion.Euler(7f, 12f, 0f);
        }

        void Update()
        {
            smoothedDelta = Mathf.Lerp(smoothedDelta, Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.2f), 0.08f);

            if (!AbujaRaceChatManager.IsTypingChat)
            {
                if (Input.GetKeyDown(KeyCode.R))
                    CycleWeather();
                if (Input.GetKeyDown(KeyCode.F8))
                    showInspector = !showInspector;
            }

            float dt = Time.unscaledDeltaTime;
            bool dirty = false;
            if (!Mathf.Approximately(currentWetness, targetWetness))
            {
                currentWetness = Mathf.MoveTowards(currentWetness, targetWetness, dt * 0.45f);
                dirty = true;
            }
            if (!Mathf.Approximately(currentRain, targetRain))
            {
                currentRain = Mathf.MoveTowards(currentRain, targetRain, dt * 0.85f);
                dirty = true;
            }

            if (dirty)
            {
                Shader.SetGlobalFloat(IdWetness, currentWetness);
                Shader.SetGlobalFloat(IdRain, currentRain);
            }

            UpdateRainEmitter();
        }

        void UpdateRainEmitter()
        {
            if (rainParticles == null)
                return;

            Camera cam = Camera.main;
            if (cam != null)
                rainParticles.transform.position = cam.transform.position + cam.transform.forward * 14f + Vector3.up * 16f;

            var emission = rainParticles.emission;
            float maxRate = Application.isMobilePlatform ? 420f : 900f;
            emission.rateOverTime = maxRate * currentRain;

            if (currentRain > 0.02f && !rainParticles.isPlaying)
                rainParticles.Play();
            else if (currentRain <= 0.02f && rainParticles.isPlaying)
                rainParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        public void SetWeather(WeatherState state, bool showPopup = true)
        {
            currentWeather = state;
            ApplyWeatherTargets(state, immediate: false);
            if (showPopup && AsphaltArcadeManager.Instance != null)
            {
                AsphaltArcadeManager.Instance.ShowArcadePopup(
                    $"<color=#00e5ff>WEATHER:</color> <color=#ffffff><b>{WeatherNames[(int)state]}</b></color>", 1.8f);
            }
        }

        public void CycleWeather()
        {
            int next = ((int)currentWeather + 1) % 3;
            SetWeather((WeatherState)next, true);
        }

        public WeatherState CurrentWeather => currentWeather;

        public float CurrentWetness => currentWetness;
        public float CurrentRain => currentRain;

        private void ApplyWeatherTargets(WeatherState state, bool immediate)
        {
            switch (state)
            {
                case WeatherState.Dry:
                    targetWetness = 0.0f;
                    targetRain = 0.0f;
                    break;
                case WeatherState.LightRain:
                    targetWetness = 0.96f;
                    targetRain = 1.0f;
                    break;
                default: // PostRainWet
                    targetWetness = 0.78f;
                    targetRain = 0.0f;
                    break;
            }

            if (immediate)
            {
                currentWetness = targetWetness;
                currentRain = targetRain;
                Shader.SetGlobalFloat(IdWetness, currentWetness);
                Shader.SetGlobalFloat(IdRain, currentRain);
            }
        }

        public bool IsTechniqueEnabled(int idx)
        {
            if (idx < 0 || idx >= techniqueEnabled.Length) return false;
            return techniqueEnabled[idx];
        }

        public void SetTechniqueEnabled(int idx, bool enabled)
        {
            if (idx < 0 || idx >= techniqueEnabled.Length) return;
            techniqueEnabled[idx] = enabled;
            PushAllGlobals();
            ApplyExternalToggles();
        }

        public void SetAllTechniques(bool enabled)
        {
            for (int i = 0; i < techniqueEnabled.Length; i++)
                techniqueEnabled[i] = enabled;
            PushAllGlobals();
            ApplyExternalToggles();
        }

        public float GetAverageFps() => smoothedDelta > 0.0001f ? 1f / smoothedDelta : 60f;
        public float GetAverageFrameMs() => smoothedDelta * 1000f;

        private void PushAllGlobals()
        {
            Shader.SetGlobalFloat(IdInit, 1f);
            Shader.SetGlobalFloat(IdNoise, techniqueEnabled[0] ? 1f : 0f);
            Shader.SetGlobalFloat(IdNormal, techniqueEnabled[1] ? 1f : 0f);
            Shader.SetGlobalFloat(IdRough, techniqueEnabled[2] ? 1f : 0f);
            Shader.SetGlobalFloat(IdSSS, techniqueEnabled[5] ? 1f : 0f);
            Shader.SetGlobalFloat(IdPlanar, techniqueEnabled[6] ? 1f : 0f);
            Shader.SetGlobalFloat(IdCaustics, techniqueEnabled[7] ? 1f : 0f);
            Shader.SetGlobalFloat(IdFresnel, techniqueEnabled[8] ? 1f : 0f);
            VolumetricFogGlobalStrength = techniqueEnabled[9] ? 1f : 0f;
            Shader.SetGlobalFloat(IdVolFog, VolumetricFogGlobalStrength);
            Shader.SetGlobalFloat(IdWetness, currentWetness);
            Shader.SetGlobalFloat(IdRain, currentRain);
        }

        private void ApplyExternalToggles()
        {
            // #4 Ambient Occlusion: toggle SSAO renderer feature + vehicle underbody contact quad
            SetSsaoActive(techniqueEnabled[3]);
            SetContactAoActive(techniqueEnabled[3]);

            // #5 Soft Directional Shadows
            if (cachedSun == null || cachedSun.type != LightType.Directional)
                cachedSun = RenderSettings.sun;
            if (cachedSun == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (Light l in lights)
                {
                    if (l != null && l.type == LightType.Directional) { cachedSun = l; break; }
                }
            }
            if (cachedSun != null)
                cachedSun.shadows = techniqueEnabled[4] ? LightShadows.Soft : LightShadows.None;

            // #7 Planar Reflections
            if (planarReflection != null)
                planarReflection.SetReflectionEnabled(techniqueEnabled[6]);

            // #11 Emissive Bloom & #12 ACES Tone Mapping
            if (AsphaltPostProcessManager.Instance != null)
            {
                AsphaltPostProcessManager.Instance.SetBloomEnabled(techniqueEnabled[10]);
                AsphaltPostProcessManager.Instance.SetAcesTonemappingEnabled(techniqueEnabled[11]);
            }
        }

        private void SetSsaoActive(bool active)
        {
            UniversalRenderPipelineAsset urpAsset = UniversalRenderPipeline.asset;
            if (urpAsset == null)
                return;

            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            ScriptableRendererData[] rendererList = field?.GetValue(urpAsset) as ScriptableRendererData[];
            if (rendererList == null)
                return;

            foreach (ScriptableRendererData data in rendererList)
            {
                if (data == null || data.rendererFeatures == null) continue;
                foreach (ScriptableRendererFeature feat in data.rendererFeatures)
                {
                    if (feat != null && feat.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                        feat.SetActive(active);
                }
            }
        }

        private void SetContactAoActive(bool active)
        {
            GameObject ao = GameObject.Find("UnderbodyContactAO");
            if (ao != null)
                ao.SetActive(active);
            // Also handle multiple vehicles if present
            PlayerCarController pc = FindFirstObjectByType<PlayerCarController>();
            if (pc != null)
            {
                Transform t = FindChildRecursive(pc.transform, "UnderbodyContactAO");
                if (t != null) t.gameObject.SetActive(active);
            }
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindChildRecursive(c, name);
                if (found != null) return found;
            }
            return null;
        }

        void OnGUI()
        {
            if (!showInspector)
                return;

            GUI.color = new Color(0.06f, 0.08f, 0.14f, 0.90f);
            GUI.Box(panelRect, "");
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(panelRect.x + 10f, panelRect.y + 8f, panelRect.width - 20f, panelRect.height - 16f));
            GUILayout.Label($"<b>ABUJA RUSH — 12 TECHNIQUES [F8]</b>  |  {GetAverageFps():F0} FPS ({GetAverageFrameMs():F1} ms)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ALL ON")) SetAllTechniques(true);
            if (GUILayout.Button("ALL OFF")) SetAllTechniques(false);
            if (GUILayout.Button("Weather [R]")) CycleWeather();
            GUILayout.EndHorizontal();
            GUILayout.Label($"Weather: {WeatherNames[(int)currentWeather]}  (Wet {currentWetness:P0})");
            GUILayout.Space(4f);
            for (int i = 0; i < 12; i++)
            {
                bool prev = techniqueEnabled[i];
                bool next = GUILayout.Toggle(prev, TechniqueNames[i]);
                if (next != prev)
                    SetTechniqueEnabled(i, next);
            }
            GUILayout.EndArea();
        }
    }
}
