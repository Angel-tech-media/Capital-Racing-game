using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class AsphaltPostProcessManager : MonoBehaviour
{
    public static AsphaltPostProcessManager Instance { get; private set; }

    private Volume globalVolume;
    private VolumeProfile runtimeProfile;
    private Tonemapping tonemapping;
    private Bloom bloom;
    private ChromaticAberration chromaticAberration;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;
    private WhiteBalance whiteBalance;
    private SplitToning splitToning;
    private MotionBlur motionBlur;
    private DepthOfField depthOfField;
    private bool bloomEnabled = true;
    private bool acesEnabled = true;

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
        if (UniversalRenderPipeline.asset != null)
        {
            UniversalRenderPipeline.asset.shadowDistance = Application.isMobilePlatform ? 100f : 180f;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null)
                camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = Application.isMobilePlatform ? AntialiasingQuality.Low : AntialiasingQuality.High;
            camData.volumeLayerMask |= (1 << 0);
        }

        if (globalVolume != null && runtimeProfile != null)
            return;

        GameObject volObj = GameObject.Find("AsphaltPostProcessVolume");
        if (volObj == null)
            volObj = new GameObject("AsphaltPostProcessVolume");

        volObj.layer = 0;
        volObj.transform.SetParent(transform, false);
        globalVolume = volObj.GetComponent<Volume>();
        if (globalVolume == null)
            globalVolume = volObj.AddComponent<Volume>();

        globalVolume.isGlobal = true;
        globalVolume.priority = 50f;
        globalVolume.weight = 1f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        globalVolume.profile = runtimeProfile;

        tonemapping = runtimeProfile.Add<Tonemapping>(true);
        tonemapping.mode.Override(acesEnabled ? TonemappingMode.ACES : TonemappingMode.None);

        bloom = runtimeProfile.Add<Bloom>(true);
        bloom.threshold.Override(0.98f);
        bloom.intensity.Override(0.58f);
        bloom.scatter.Override(0.70f);
        bloom.highQualityFiltering.Override(!Application.isMobilePlatform);
        bloom.active = bloomEnabled;

        vignette = runtimeProfile.Add<Vignette>(true);
        vignette.intensity.Override(0.18f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.02f, 0.04f, 0.09f));

        chromaticAberration = runtimeProfile.Add<ChromaticAberration>(true);
        chromaticAberration.intensity.Override(0.02f);

        colorAdjustments = runtimeProfile.Add<ColorAdjustments>(true);
        colorAdjustments.postExposure.Override(0.12f);
        colorAdjustments.contrast.Override(10f);
        colorAdjustments.saturation.Override(11f);

        whiteBalance = runtimeProfile.Add<WhiteBalance>(true);
        whiteBalance.temperature.Override(12f);
        whiteBalance.tint.Override(0f);

        splitToning = runtimeProfile.Add<SplitToning>(true);
        splitToning.shadows.Override(new Color(0.32f, 0.42f, 0.62f, 1f));     // Cool rain-shadow indigo
        splitToning.highlights.Override(new Color(1.0f, 0.84f, 0.64f, 1f));    // Golden-hour warm highlight
        splitToning.balance.Override(-12f);

        motionBlur = runtimeProfile.Add<MotionBlur>(true);
        motionBlur.quality.Override(MotionBlurQuality.Medium);
        motionBlur.intensity.Override(0f);
        motionBlur.clamp.Override(0.05f);

        depthOfField = runtimeProfile.Add<DepthOfField>(true);
        depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
        depthOfField.gaussianStart.Override(35f);
        depthOfField.gaussianEnd.Override(140f);
        depthOfField.gaussianMaxRadius.Override(1.0f);
        depthOfField.active = false;
    }

    public void SetBloomEnabled(bool enabled)
    {
        bloomEnabled = enabled;
        if (bloom != null) bloom.active = enabled;
    }

    public void SetAcesTonemappingEnabled(bool enabled)
    {
        acesEnabled = enabled;
        if (tonemapping != null)
            tonemapping.mode.Override(enabled ? TonemappingMode.ACES : TonemappingMode.None);
    }

    public void SetCinematicDepthOfField(bool enabled)
    {
        if (depthOfField != null)
            depthOfField.active = enabled;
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

        int tod = player != null ? player.currentTimeOfDayIndex : 1;
        bool isNight = tod == 2;
        bool isSunset = tod == 1;
        bool isDay = tod == 0;
        bool isShockwave = player != null && player.IsShockwaveActive;
        bool isNitro = player != null && player.IsNitroActive;
        float speedKmh = player != null ? player.SpeedKmh : 0f;
        float speedRatio = Mathf.Clamp01(speedKmh / 220f);

        float baseBloom = isNight ? 0.78f : (isSunset ? 0.58f : 0.42f);
        float targetBloom = isShockwave ? 1.45f : (isNitro ? 1.02f : baseBloom);
        float targetChromatic = (isShockwave ? 0.48f : (isNitro ? 0.22f : speedRatio * 0.06f)) + impactPulse * 0.35f;
        float targetVignette = (isShockwave ? 0.36f : (isNitro ? 0.25f : 0.16f + speedRatio * 0.07f)) + impactPulse * 0.14f;
        Color targetVignetteColor = isShockwave
            ? new Color(0.32f, 0.04f, 0.48f)
            : (isNitro ? new Color(0.02f, 0.18f, 0.34f) : new Color(0.02f, 0.04f, 0.09f));

        float targetTemp = isSunset ? 12f : (isNight ? -10f : (isDay ? 4f : -4f));
        float targetExposure = isDay ? 0.15f : (isSunset ? 0.10f : (isNight ? 0.05f : 0.12f));
        float targetMotionBlur = Application.isMobilePlatform
            ? 0f
            : Mathf.Clamp01((speedKmh - 100f) / 140f) * (isShockwave ? 0.36f : 0.26f);

        float dt = Time.unscaledDeltaTime;
        bloom.intensity.value = Mathf.Lerp(bloom.intensity.value, targetBloom, dt * 10f);
        chromaticAberration.intensity.value = Mathf.Lerp(chromaticAberration.intensity.value, Mathf.Clamp01(targetChromatic), dt * 12f);
        vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, Mathf.Clamp01(targetVignette), dt * 10f);
        vignette.color.value = Color.Lerp(vignette.color.value, targetVignetteColor, dt * 8f);

        if (whiteBalance != null)
            whiteBalance.temperature.value = Mathf.Lerp(whiteBalance.temperature.value, targetTemp, dt * 4f);
        if (colorAdjustments != null)
            colorAdjustments.postExposure.value = Mathf.Lerp(colorAdjustments.postExposure.value, targetExposure, dt * 4f);
        if (motionBlur != null)
            motionBlur.intensity.value = Mathf.Lerp(motionBlur.intensity.value, targetMotionBlur, dt * 8f);
    }
}
