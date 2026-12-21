using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class AsphaltPostProcessManager : MonoBehaviour
{
    public static AsphaltPostProcessManager Instance { get; private set; }

    private Volume globalVolume;
    private VolumeProfile runtimeProfile;
    private Bloom bloom;
    private ChromaticAberration chromaticAberration;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;

    private PlayerCarController player;
    private float impactPulse;

    public static void EnsureInstance()
    {
        if (Instance != null)
            return;

        GameObject go = GameObject.Find("AsphaltPostProcessManager");
        if (go == null)
            go = new GameObject("AsphaltPostProcessManager");

        AsphaltPostProcessManager mgr = go.GetComponent<AsphaltPostProcessManager>();
        if (mgr == null)
            mgr = go.AddComponent<AsphaltPostProcessManager>();
        Instance = mgr;
        mgr.EnsurePostProcessing();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsurePostProcessing();
    }

    public void EnsurePostProcessing()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null)
                camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
        }

        if (globalVolume != null && runtimeProfile != null)
            return;

        GameObject volObj = GameObject.Find("AsphaltPostProcessVolume");
        if (volObj == null)
            volObj = new GameObject("AsphaltPostProcessVolume");

        volObj.transform.SetParent(transform, false);
        globalVolume = volObj.GetComponent<Volume>();
        if (globalVolume == null)
            globalVolume = volObj.AddComponent<Volume>();

        globalVolume.isGlobal = true;
        globalVolume.priority = 50f;
        globalVolume.weight = 1f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        globalVolume.profile = runtimeProfile;

        Tonemapping tm = runtimeProfile.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.ACES);

        bloom = runtimeProfile.Add<Bloom>(true);
        bloom.threshold.Override(0.90f);
        bloom.intensity.Override(0.68f);
        bloom.scatter.Override(0.66f);
        bloom.highQualityFiltering.Override(false);

        vignette = runtimeProfile.Add<Vignette>(true);
        vignette.intensity.Override(0.16f);
        vignette.smoothness.Override(0.42f);
        vignette.color.Override(new Color(0.02f, 0.04f, 0.09f));

        chromaticAberration = runtimeProfile.Add<ChromaticAberration>(true);
        chromaticAberration.intensity.Override(0.02f);

        colorAdjustments = runtimeProfile.Add<ColorAdjustments>(true);
        colorAdjustments.contrast.Override(14f);
        colorAdjustments.saturation.Override(18f);
    }

    public void PulseImpact(float strength = 0.65f)
    {
        impactPulse = Mathf.Max(impactPulse, Mathf.Clamp01(strength));
    }

    void Update()
    {
        if (globalVolume == null)
            EnsurePostProcessing();

        if (player == null)
            player = Object.FindFirstObjectByType<PlayerCarController>();

        if (impactPulse > 0f)
            impactPulse = Mathf.MoveTowards(impactPulse, 0f, Time.unscaledDeltaTime * 2.4f);

        if (bloom == null || chromaticAberration == null || vignette == null)
            return;

        bool isNight = player != null && player.currentTimeOfDayIndex == 2;
        bool isShockwave = player != null && player.IsShockwaveActive;
        bool isNitro = player != null && player.IsNitroActive;
        float speedRatio = player != null ? Mathf.Clamp01(player.SpeedKmh / 220f) : 0f;

        float targetBloom = isShockwave ? 1.65f : (isNitro ? 1.12f : (isNight ? 0.85f : 0.65f));
        float targetChromatic = (isShockwave ? 0.58f : (isNitro ? 0.28f : speedRatio * 0.08f)) + impactPulse * 0.45f;
        float targetVignette = (isShockwave ? 0.38f : (isNitro ? 0.26f : 0.14f + speedRatio * 0.08f)) + impactPulse * 0.15f;
        Color targetVignetteColor = isShockwave
            ? new Color(0.32f, 0.04f, 0.48f)
            : (isNitro ? new Color(0.02f, 0.18f, 0.34f) : new Color(0.02f, 0.04f, 0.09f));

        bloom.intensity.value = Mathf.Lerp(bloom.intensity.value, targetBloom, Time.unscaledDeltaTime * 10f);
        chromaticAberration.intensity.value = Mathf.Lerp(chromaticAberration.intensity.value, Mathf.Clamp01(targetChromatic), Time.unscaledDeltaTime * 12f);
        vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, Mathf.Clamp01(targetVignette), Time.unscaledDeltaTime * 10f);
        vignette.color.value = Color.Lerp(vignette.color.value, targetVignetteColor, Time.unscaledDeltaTime * 8f);
    }
}
