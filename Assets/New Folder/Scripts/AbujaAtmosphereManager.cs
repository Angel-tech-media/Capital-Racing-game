using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class AbujaAtmosphereManager : MonoBehaviour
{
    public static AbujaAtmosphereManager Instance { get; private set; }

    private Material skyMaterial;
    private bool usingCustomSkyShader;
    private ReflectionProbe playerProbe;
    private Transform playerTransform;
    private float nextProbeRefreshTime;

    private readonly List<Vector3> streetlightPositions = new List<Vector3>(256);
    private readonly List<Light> pooledStreetlights = new List<Light>(8);
    private const int StreetlightPoolSize = 8;
    private float nextLightPoolUpdateTime;
    private int activeTimeOfDay = 1;

    public static AbujaAtmosphereManager EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        GameObject go = GameObject.Find("AbujaAtmosphereManager");
        if (go == null)
            go = new GameObject("AbujaAtmosphereManager");

        AbujaAtmosphereManager mgr = go.GetComponent<AbujaAtmosphereManager>();
        if (mgr == null)
            mgr = go.AddComponent<AbujaAtmosphereManager>();

        Instance = mgr;
        mgr.EnsureInitialized();
        return mgr;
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

    void EnsureInitialized()
    {
        if (skyMaterial == null)
        {
            Shader custom = Shader.Find("Abuja/AtmosphericSky");
            if (custom != null && custom.isSupported)
            {
                skyMaterial = new Material(custom) { name = "Abuja_AtmosphericSky_Mat" };
                usingCustomSkyShader = true;
            }
            else
            {
                Shader fallback = Shader.Find("Skybox/Procedural");
                if (fallback != null)
                    skyMaterial = new Material(fallback) { name = "Abuja_ProceduralFallbackSky_Mat" };
                usingCustomSkyShader = false;
            }
        }

        if (pooledStreetlights.Count == 0)
        {
            for (int i = 0; i < StreetlightPoolSize; i++)
            {
                GameObject lObj = new GameObject($"AbujaStreetlightPool_{i}");
                lObj.transform.SetParent(transform, false);
                Light l = lObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.745f, 0.42f); // Warm sodium/LED #FFBE6B
                l.range = 34f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                lObj.SetActive(false);
                pooledStreetlights.Add(l);
            }
        }

        if (playerProbe == null)
        {
            GameObject pObj = new GameObject("AbujaPlayerReflectionProbe");
            pObj.transform.SetParent(transform, false);
            playerProbe = pObj.AddComponent<ReflectionProbe>();
            playerProbe.mode = ReflectionProbeMode.Realtime;
            playerProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            playerProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            playerProbe.resolution = Application.isMobilePlatform ? 64 : 128;
            playerProbe.size = new Vector3(500f, 220f, 500f);
            playerProbe.intensity = 1.15f;
            playerProbe.hdr = true;
            playerProbe.farClipPlane = 8000f;
        }
    }

    public void ClearStreetlightPositions()
    {
        streetlightPositions.Clear();
    }

    public void RegisterStreetlightPosition(Vector3 worldPos)
    {
        streetlightPositions.Add(worldPos);
    }

    Light FindMainDirectionalLight()
    {
        Light sun = RenderSettings.sun;
        if (sun != null && sun.type == LightType.Directional)
            return sun;

        Light[] allLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < allLights.Length; i++)
        {
            if (allLights[i] != null && allLights[i].type == LightType.Directional)
            {
                RenderSettings.sun = allLights[i];
                return allLights[i];
            }
        }
        return null;
    }

    public void ApplyTimeOfDay(int timeOfDayIndex)
    {
        EnsureInitialized();
        activeTimeOfDay = Mathf.Clamp(timeOfDayIndex, 0, 3);

        Light sun = FindMainDirectionalLight();
        Vector3 sunEuler;
        Color sunColor;
        float sunIntensity;
        Color ambSky, ambEq, ambGround;
        Color fogColor;
        float fogDensity;
        float nightFactor;
        float buildingEmission;
        Color zenith, midSky, horizon, ground, cloudCol, cloudRim, cityGlow;
        float cloudCoverage, haloIntensity, sunSize;

        switch (activeTimeOfDay)
        {
            case 0: // Afternoon Sun (Clear Harmattan Sky)
                sunEuler = new Vector3(42f, -48f, 0f);
                sunColor = HexColor("FFF3DE");
                sunIntensity = 1.85f;
                ambSky = new Color(0.46f, 0.62f, 0.86f);
                ambEq = new Color(0.60f, 0.56f, 0.50f);
                ambGround = new Color(0.28f, 0.21f, 0.16f);
                fogColor = HexColor("C4D8EC");
                fogDensity = 0.000085f;
                nightFactor = 0.0f;
                buildingEmission = 0.0f;
                zenith = new Color(0.11f, 0.34f, 0.72f);
                midSky = new Color(0.38f, 0.62f, 0.88f);
                horizon = new Color(0.76f, 0.82f, 0.88f);
                ground = new Color(0.34f, 0.25f, 0.18f);
                cloudCol = new Color(0.98f, 0.97f, 0.95f);
                cloudRim = new Color(1.0f, 0.96f, 0.88f);
                cityGlow = new Color(0f, 0f, 0f);
                cloudCoverage = 0.34f;
                haloIntensity = 1.25f;
                sunSize = 0.9992f;
                break;

            case 1: // Golden Hour Sunset (Hero Default)
                sunEuler = new Vector3(13f, -108f, 0f);
                sunColor = HexColor("FF9642");
                sunIntensity = 1.70f;
                ambSky = new Color(0.28f, 0.38f, 0.64f);
                ambEq = new Color(0.72f, 0.44f, 0.30f);
                ambGround = new Color(0.22f, 0.14f, 0.12f);
                fogColor = HexColor("D69A72");
                fogDensity = 0.00013f;
                nightFactor = 0.08f;
                buildingEmission = 0.45f;
                zenith = new Color(0.10f, 0.18f, 0.44f);
                midSky = new Color(0.46f, 0.34f, 0.50f);
                horizon = new Color(0.96f, 0.56f, 0.30f);
                ground = new Color(0.20f, 0.12f, 0.10f);
                cloudCol = new Color(0.72f, 0.44f, 0.42f);
                cloudRim = new Color(1.0f, 0.72f, 0.36f);
                cityGlow = new Color(0.95f, 0.48f, 0.18f);
                cloudCoverage = 0.46f;
                haloIntensity = 2.35f;
                sunSize = 0.9988f;
                break;

            case 2: // Abuja Neon Night
                sunEuler = new Vector3(38f, -30f, 0f);
                sunColor = HexColor("5E84C9");
                sunIntensity = 0.52f;
                ambSky = new Color(0.08f, 0.13f, 0.28f);
                ambEq = new Color(0.14f, 0.12f, 0.18f);
                ambGround = new Color(0.05f, 0.05f, 0.07f);
                fogColor = HexColor("0B1326");
                fogDensity = 0.00022f;
                nightFactor = 1.0f;
                buildingEmission = 1.25f;
                zenith = new Color(0.01f, 0.02f, 0.07f);
                midSky = new Color(0.03f, 0.06f, 0.16f);
                horizon = new Color(0.11f, 0.13f, 0.22f);
                ground = new Color(0.02f, 0.025f, 0.04f);
                cloudCol = new Color(0.07f, 0.09f, 0.16f);
                cloudRim = new Color(0.28f, 0.36f, 0.56f);
                cityGlow = new Color(1.0f, 0.54f, 0.18f);
                cloudCoverage = 0.28f;
                haloIntensity = 0.65f;
                sunSize = 0.9993f;
                break;

            default: // 3: Overcast Harmattan Dawn
                sunEuler = new Vector3(24f, 58f, 0f);
                sunColor = HexColor("FFE5C8");
                sunIntensity = 1.20f;
                ambSky = new Color(0.56f, 0.58f, 0.64f);
                ambEq = new Color(0.68f, 0.60f, 0.54f);
                ambGround = new Color(0.26f, 0.21f, 0.17f);
                fogColor = HexColor("CEC8BE");
                fogDensity = 0.00018f;
                nightFactor = 0.05f;
                buildingEmission = 0.15f;
                zenith = new Color(0.32f, 0.42f, 0.56f);
                midSky = new Color(0.64f, 0.62f, 0.62f);
                horizon = new Color(0.86f, 0.78f, 0.68f);
                ground = new Color(0.30f, 0.24f, 0.20f);
                cloudCol = new Color(0.82f, 0.79f, 0.76f);
                cloudRim = new Color(1.0f, 0.88f, 0.72f);
                cityGlow = new Color(0.5f, 0.3f, 0.15f);
                cloudCoverage = 0.68f;
                haloIntensity = 1.1f;
                sunSize = 0.9990f;
                break;
        }

        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(sunEuler);
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
        }

        // True Trilight gradient ambient keeps shadow sides alive instead of dead flat gray
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambSky;
        RenderSettings.ambientEquatorColor = ambEq;
        RenderSettings.ambientGroundColor = ambGround;
        RenderSettings.ambientIntensity = 1.0f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;

        if (skyMaterial != null)
        {
            Vector3 sunDirWorld = sun != null ? -sun.transform.forward : -(Quaternion.Euler(sunEuler) * Vector3.forward);
            if (usingCustomSkyShader)
            {
                skyMaterial.SetColor("_ZenithColor", zenith);
                skyMaterial.SetColor("_MidSkyColor", midSky);
                skyMaterial.SetColor("_HorizonColor", horizon);
                skyMaterial.SetColor("_GroundColor", ground);
                skyMaterial.SetColor("_SunColor", sunColor);
                skyMaterial.SetVector("_SunDir", new Vector4(sunDirWorld.x, sunDirWorld.y, sunDirWorld.z, 0f));
                skyMaterial.SetFloat("_SunSize", sunSize);
                skyMaterial.SetFloat("_SunHaloIntensity", haloIntensity);
                skyMaterial.SetColor("_CloudColor", cloudCol);
                skyMaterial.SetColor("_CloudRimColor", cloudRim);
                skyMaterial.SetFloat("_CloudCoverage", cloudCoverage);
                skyMaterial.SetFloat("_NightFactor", nightFactor);
                skyMaterial.SetColor("_CityGlowColor", cityGlow);
            }
            else
            {
                skyMaterial.SetColor("_SkyTint", midSky);
                skyMaterial.SetColor("_GroundColor", ground);
                skyMaterial.SetFloat("_Exposure", activeTimeOfDay == 2 ? 0.35f : 1.15f);
                skyMaterial.SetFloat("_AtmosphereThickness", activeTimeOfDay == 1 ? 1.85f : 1.1f);
            }
            RenderSettings.skybox = skyMaterial;

            // Push Harmattan volumetric fog globals for AbujaVolumetricFogFeature
            float volDensity = activeTimeOfDay == 1 ? 0.00028f : (activeTimeOfDay == 2 ? 0.00038f : (activeTimeOfDay == 3 ? 0.00034f : 0.00018f));
            float volFalloff = activeTimeOfDay == 2 ? 0.018f : 0.014f;
            float volAniso = activeTimeOfDay == 1 ? 0.72f : (activeTimeOfDay == 0 ? 0.62f : 0.48f);
            Color volSunCol = activeTimeOfDay == 1 ? HexColor("FFB064") : (activeTimeOfDay == 2 ? HexColor("3A5A9E") : sunColor);
            Shader.SetGlobalColor("_AbujaFogColor", fogColor);
            Shader.SetGlobalColor("_AbujaFogSunColor", volSunCol);
            Shader.SetGlobalFloat("_AbujaFogDensity", volDensity);
            Shader.SetGlobalFloat("_AbujaFogHeightFalloff", volFalloff);
            Shader.SetGlobalFloat("_AbujaFogBaseHeight", 0f);
            Shader.SetGlobalVector("_AbujaFogSunDir", new Vector4(sunDirWorld.x, sunDirWorld.y, sunDirWorld.z, 0f));
            Shader.SetGlobalFloat("_AbujaFogAnisotropy", volAniso);
        }

        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = activeTimeOfDay == 2 ? 0.85f : 1.05f;

        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.Skybox;
        }

        RaceWorldBuilder.SetNightBuildingEmission(buildingEmission);
        DynamicGI.UpdateEnvironment();

        // Force immediate refresh of reflection probe & streetlight pool
        nextProbeRefreshTime = 0f;
        nextLightPoolUpdateTime = 0f;
        UpdateStreetlightPool(true);
    }

    void Update()
    {
        if (playerTransform == null)
        {
            PlayerCarController pc = Object.FindFirstObjectByType<PlayerCarController>();
            if (pc != null)
                playerTransform = pc.transform;
        }

        if (playerTransform == null)
            return;

        if (playerProbe != null && Time.unscaledTime >= nextProbeRefreshTime)
        {
            playerProbe.transform.position = playerTransform.position + Vector3.up * 2.2f;
            playerProbe.RenderProbe();
            nextProbeRefreshTime = Time.unscaledTime + 0.6f;
        }

        if (Time.unscaledTime >= nextLightPoolUpdateTime)
        {
            UpdateStreetlightPool(false);
            nextLightPoolUpdateTime = Time.unscaledTime + 0.15f;
        }
    }

    void UpdateStreetlightPool(bool forceRefresh)
    {
        float targetIntensity = activeTimeOfDay == 2 ? 22f : (activeTimeOfDay == 1 ? 7f : 0f);
        if (targetIntensity <= 0.01f || streetlightPositions.Count == 0 || playerTransform == null)
        {
            for (int i = 0; i < pooledStreetlights.Count; i++)
            {
                if (pooledStreetlights[i] != null && pooledStreetlights[i].gameObject.activeSelf)
                {
                    pooledStreetlights[i].intensity = 0f;
                    pooledStreetlights[i].gameObject.SetActive(false);
                }
            }
            return;
        }

        Vector3 pPos = playerTransform.position;
        Vector3 pFwd = playerTransform.forward;
        pFwd.y = 0f;
        if (pFwd.sqrMagnitude < 0.01f) pFwd = Vector3.forward;
        pFwd.Normalize();

        // Select up to 8 nearest lights biased ahead of the car
        float[] bestScores = new float[StreetlightPoolSize];
        int[] bestIndices = new int[StreetlightPoolSize];
        for (int s = 0; s < StreetlightPoolSize; s++)
        {
            bestScores[s] = float.MaxValue;
            bestIndices[s] = -1;
        }

        for (int i = 0; i < streetlightPositions.Count; i++)
        {
            Vector3 lp = streetlightPositions[i];
            Vector3 toLight = lp - pPos;
            float distSq = toLight.x * toLight.x + toLight.z * toLight.z;
            if (distSq > 260f * 260f)
                continue;

            float ahead = toLight.x * pFwd.x + toLight.z * pFwd.z;
            if (ahead < -25f)
                continue;

            float score = distSq + (ahead < 0f ? 2500f : 0f);
            int worstSlot = 0;
            for (int s = 1; s < StreetlightPoolSize; s++)
            {
                if (bestScores[s] > bestScores[worstSlot])
                    worstSlot = s;
            }
            if (score < bestScores[worstSlot])
            {
                bestScores[worstSlot] = score;
                bestIndices[worstSlot] = i;
            }
        }

        for (int s = 0; s < StreetlightPoolSize; s++)
        {
            Light l = pooledStreetlights[s];
            if (l == null) continue;
            int idx = bestIndices[s];
            if (idx >= 0)
            {
                l.transform.position = streetlightPositions[idx] + Vector3.down * 0.4f;
                l.intensity = targetIntensity;
                if (!l.gameObject.activeSelf)
                    l.gameObject.SetActive(true);
            }
            else if (l.gameObject.activeSelf || forceRefresh)
            {
                l.intensity = 0f;
                l.gameObject.SetActive(false);
            }
        }
    }

    static Color HexColor(string hex)
    {
        Color c;
        if (ColorUtility.TryParseHtmlString("#" + hex, out c))
            return c;
        return Color.white;
    }
}
