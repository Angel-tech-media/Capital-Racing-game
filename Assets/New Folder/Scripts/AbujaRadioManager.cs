using UnityEngine;
using UnityEngine.UI;

public class AbujaRadioManager : MonoBehaviour
{
    public static AbujaRadioManager Instance { get; private set; }

    public enum RadioStation
    {
        WazobiaAfrobeat,
        AsphaltElectroPulse,
        CapitalHipHop,
        AsoRockChillwave,
        RadioOff
    }

    public RadioStation currentStation = RadioStation.RadioOff;
    public float masterMusicVolume = 0.65f;
    public bool isDucked = false;

    private AudioSource audioSource;
    private int sampleRate = 44100;
    private double audioTime = 0.0;
    private float duckVolumeMultiplier = 1.0f;
    private uint audioNoiseState = 0xA341316Cu;

    // Station Metadata
    private static readonly string[] StationNames = new string[]
    {
        "📻 99.5 WAZOBIA FM • AFRO-POP DRIVE",
        "⚡ 101.1 ASPHALT ELECTRO PULSE • EDM DRIVE",
        "🔥 104.5 CAPITAL HIP-HOP • 808 TRAP & FLOW",
        "🌆 92.3 ASO ROCK CHILLWAVE • SUNSET LO-FI",
        "🔇 RADIO MUTED (PRESS Q / E TO CHANGE)"
    };

    private static readonly string[] StationTrackTitles = new string[]
    {
        "Abuja Drive • Afro-Pop Groove",
        "Overdrive X - 'Flyover Shockwave' (Electro Club Mix)",
        "Aso Cartel - 'Capital City Drift' (Trap Anthem)",
        "Millennium Horizon - 'Zuma Rock Sunset' (Lo-Fi Chill)",
        "Static / Receiver Standby"
    };

    private float stationBannerTimer = 0f;
    private string activeBannerText = "";
    private RectTransform radioHudRect;
    private Text radioTitleText;
    private Text radioTrackText;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        audioSource = gameObject.GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = true;
        audioSource.loop = true;
        audioSource.spatialBlend = 0.0f; // 2D Stereo Cockpit audio
        sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;

        if (!audioSource.isPlaying)
            audioSource.Play();
    }

    void Update()
    {
        // Hotkeys [Q] Previous Station, [E] Next Station (when not in 360 spin trigger) or [Keypad / Alpha 0..4]
        if (!AbujaRaceChatManager.IsTypingChat && Input.GetKeyDown(KeyCode.Q))
        {
            CycleStation(-1);
        }

        if (stationBannerTimer > 0f)
            stationBannerTimer -= Time.unscaledDeltaTime;

        // Smooth volume ducking during radio voice comms
        bool voiceActive = VoiceCommsManager.Instance != null &&
            (!string.IsNullOrEmpty(VoiceCommsManager.Instance.ActiveRadioLine) || VoiceCommsManager.Instance.IsPlayerTalking);
        float targetDuck = voiceActive ? 0.22f : 1.0f;
        duckVolumeMultiplier = Mathf.MoveTowards(duckVolumeMultiplier, targetDuck, Time.unscaledDeltaTime * 4.0f);

        UpdateRadioHUD();
    }

    public void CycleStation(int direction = 1)
    {
        int count = (int)RadioStation.RadioOff + 1;
        int next = ((int)currentStation + direction) % count;
        if (next < 0) next += count;
        SetStation((RadioStation)next);
    }

    public void SetStation(RadioStation station)
    {
        currentStation = station;
        int idx = (int)currentStation;
        activeBannerText = $"{StationNames[idx]}\n<size=13><color=#ffd54f>NOW PLAYING: {StationTrackTitles[idx]}</color></size>";
        stationBannerTimer = 3.5f;

        if (radioTitleText != null)
            radioTitleText.text = StationNames[idx];
        if (radioTrackText != null)
            radioTrackText.text = StationTrackTitles[idx];
    }

    public void EnsureRadioUI(Canvas canvas, Font font)
    {
        if (radioHudRect != null || canvas == null)
            return;

        Transform existing = canvas.transform.Find("AbujaRadioPlayerHUD");
        if (existing != null)
            Destroy(existing.gameObject);

        GameObject rootObj = new GameObject("AbujaRadioPlayerHUD", typeof(RectTransform), typeof(Image));
        rootObj.transform.SetParent(canvas.transform, false);
        Image bgImg = rootObj.GetComponent<Image>();
        bgImg.color = new Color(0.02f, 0.05f, 0.08f, 0.88f);

        radioHudRect = rootObj.GetComponent<RectTransform>();
        radioHudRect.anchorMin = new Vector2(0f, 1f);
        radioHudRect.anchorMax = new Vector2(0f, 1f);
        radioHudRect.pivot = new Vector2(0f, 1f);
        radioHudRect.anchoredPosition = new Vector2(24f, -145f);
        radioHudRect.sizeDelta = new Vector2(360f, 54f);

        // Station Title
        GameObject titleObj = new GameObject("RadioStationTitle", typeof(RectTransform), typeof(Text));
        titleObj.transform.SetParent(radioHudRect, false);
        radioTitleText = titleObj.GetComponent<Text>();
        radioTitleText.font = font;
        radioTitleText.fontSize = 13;
        radioTitleText.fontStyle = FontStyle.Bold;
        radioTitleText.color = new Color(0.2f, 1f, 0.65f);
        radioTitleText.alignment = TextAnchor.MiddleLeft;

        RectTransform titleRt = titleObj.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0f, 0.5f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0f, 1f);
        titleRt.anchoredPosition = new Vector2(10f, -2f);
        titleRt.sizeDelta = new Vector2(-20f, 24f);

        // Track Name
        GameObject trackObj = new GameObject("RadioTrackTitle", typeof(RectTransform), typeof(Text));
        trackObj.transform.SetParent(radioHudRect, false);
        radioTrackText = trackObj.GetComponent<Text>();
        radioTrackText.font = font;
        radioTrackText.fontSize = 11;
        radioTrackText.color = new Color(0.9f, 0.95f, 1.0f, 0.9f);
        radioTrackText.alignment = TextAnchor.MiddleLeft;

        RectTransform trackRt = trackObj.GetComponent<RectTransform>();
        trackRt.anchorMin = new Vector2(0f, 0f);
        trackRt.anchorMax = new Vector2(1f, 0.5f);
        trackRt.pivot = new Vector2(0f, 0f);
        trackRt.anchoredPosition = new Vector2(10f, 4f);
        trackRt.sizeDelta = new Vector2(-20f, 22f);

        SetStation(currentStation);
    }

    void UpdateRadioHUD()
    {
        if (radioHudRect == null)
            return;

        // Auto-show when banner is active or user holds Tab / Radio key
        bool shouldShow = stationBannerTimer > 0f || Input.GetKey(KeyCode.Tab) || Input.GetKey(KeyCode.Q);
        if (radioHudRect.gameObject.activeSelf != shouldShow)
            radioHudRect.gameObject.SetActive(shouldShow);
    }

    // Real-Time Procedural Audio Synthesizer
    void OnAudioFilterRead(float[] data, int channels)
    {
        if (currentStation == RadioStation.RadioOff)
            return;

        float effectiveVol = masterMusicVolume * duckVolumeMultiplier * 0.18f;
        if (effectiveVol <= 0.001f)
            return;

        double sampleDuration = 1.0 / sampleRate;
        int stationIdx = (int)currentStation;

        for (int i = 0; i < data.Length; i += channels)
        {
            double t = audioTime;
            float leftSample = 0f;
            float rightSample = 0f;

            if (stationIdx == 0) // Wazobia Afro-pop groove
            {
                double bpm = 104.0;
                double beatSec = 60.0 / bpm;
                double barSec = beatSec * 4.0;
                double posInBar = t % barSec;
                double beatInBar = (posInBar / beatSec);
                double beatPhase = posInBar % beatSec;
                int beatIndex = (int)beatInBar;
                int eighthIndex = (int)(posInBar / (beatSec * 0.5));
                double eighthPhase = posInBar % (beatSec * 0.5);
                float kick = 0f;
                if (beatInBar < 0.18 || (beatInBar >= 2.5 && beatInBar < 2.68) || (beatInBar >= 3.5 && beatInBar < 3.66))
                    kick = Mathf.Sin((float)(beatPhase * 150.0 * Mathf.PI * Mathf.Exp(-(float)beatPhase * 24f))) * 0.8f;

                float bassFreq = beatIndex == 2 ? 73.42f : beatIndex == 3 ? 87.31f : 65.41f;
                float bass = (Mathf.Sin((float)(2.0 * Mathf.PI * bassFreq * t)) * 0.42f +
                    Mathf.Sin((float)(4.0 * Mathf.PI * bassFreq * t)) * 0.12f) * 0.78f;

                double backbeatPhase = Mathf.Min(Mathf.Abs((float)beatInBar - 1f), Mathf.Abs((float)beatInBar - 3f)) * beatSec;
                float clap = NextAudioNoiseSample() * Mathf.Exp(-(float)backbeatPhase * 30f) * 0.16f;
                float shaker = NextAudioNoiseSample() * Mathf.Exp(-(float)eighthPhase * 58f) * ((eighthIndex % 2 == 0) ? 0.055f : 0.11f);

                int noteStep = eighthIndex % 8;
                float noteFrequency = noteStep == 0 || noteStep == 5 ? 392.00f :
                    noteStep == 1 || noteStep == 6 ? 440.00f :
                    noteStep == 2 ? 523.25f : noteStep == 3 || noteStep == 7 ? 587.33f : 659.25f;
                float noteEnvelope = Mathf.Exp(-(float)eighthPhase * 11f);
                float pluck = (Mathf.Sin((float)(2.0 * Mathf.PI * noteFrequency * t)) +
                    0.28f * Mathf.Sin((float)(4.0 * Mathf.PI * noteFrequency * t))) * noteEnvelope * 0.16f;
                float guitarChop = (Mathf.Sin((float)(2.0 * Mathf.PI * 196.0f * t)) +
                    Mathf.Sin((float)(2.0 * Mathf.PI * 246.94f * t)) +
                    Mathf.Sin((float)(2.0 * Mathf.PI * 293.66f * t))) *
                    (beatInBar % 1.0 > 0.48 && beatInBar % 1.0 < 0.72 ? 0.075f : 0.018f);

                leftSample = kick + bass + clap + shaker + pluck + guitarChop;
                rightSample = kick + bass + clap - shaker + pluck * 0.9f + guitarChop;
            }
            else if (stationIdx == 1) // Asphalt Electro Pulse (132 BPM High-Octane)
            {
                double bpm = 132.0;
                double beatSec = 60.0 / bpm;
                double posInBeat = t % beatSec;

                // Punchy 4-on-the-floor electro kick
                float kick = Mathf.Sin((float)(posInBeat * 180.0 * Mathf.PI * Mathf.Exp(-((float)posInBeat * 30f)))) * 0.8f;

                // Driving rolling saw-wave bassline (16th notes)
                double sixteenth = beatSec / 4.0;
                int sixteenthIdx = (int)(t / sixteenth) % 16;
                float[] rootNotes = { 55.0f, 55.0f, 55.0f, 65.41f, 55.0f, 55.0f, 82.41f, 73.42f };
                float freq = rootNotes[sixteenthIdx % rootNotes.Length];
                double sawPhase = (t * freq) % 1.0;
                float saw = ((float)sawPhase * 2f - 1f) * 0.35f;

                // High-energy hi-hats off-beat
                double hatPos = (t + sixteenth) % (beatSec * 0.5);
                float hat = NextAudioNoiseSample() * Mathf.Exp(-((float)hatPos * 50f)) * 0.22f;

                leftSample = kick * 0.7f + saw * 0.8f + hat;
                rightSample = kick * 0.7f + saw * 0.8f - hat;
            }
            else if (stationIdx == 2) // Capital Hip-Hop (85 BPM Trap & Sub 808)
            {
                double bpm = 85.0;
                double beatSec = 60.0 / bpm;
                double posInBar = t % (beatSec * 4.0);

                // Booming deep 808 sub bass glide
                float subFreq = (posInBar < beatSec * 2.0) ? 43.65f : 38.89f; // F1 / D#1
                float sub808 = Mathf.Sin((float)(2.0 * Mathf.PI * subFreq * t)) * 0.65f;

                // Crisp trap snare on beats 2 & 4
                double snarePhase = (posInBar + beatSec) % (beatSec * 2.0);
                float snare = NextAudioNoiseSample() * Mathf.Exp(-((float)snarePhase * 18f)) * 0.45f;

                // Dark minor brass stab
                float brass = Mathf.Sin((float)(2.0 * Mathf.PI * 174.61f * t)) * 0.2f;

                leftSample = sub808 + snare + brass;
                rightSample = sub808 + snare + brass;
            }
            else // Aso Rock Chillwave (92 BPM Sunset Synth)
            {
                double bpm = 92.0;
                double beatSec = 60.0 / bpm;

                // Warm analog pad chord sweep
                float chord = (Mathf.Sin((float)(2.0 * Mathf.PI * 196.0f * t)) +
                               Mathf.Sin((float)(2.0 * Mathf.PI * 246.94f * t)) +
                               Mathf.Sin((float)(2.0 * Mathf.PI * 293.66f * t))) * 0.18f;

                // Soft ambient pulse
                float pulse = Mathf.Sin((float)(t * 1.8f)) * 0.15f;

                leftSample = chord + pulse;
                rightSample = chord - pulse;
            }

            // Write to stereo buffer
            data[i] += leftSample * effectiveVol;
            if (channels > 1)
                data[i + 1] += rightSample * effectiveVol;

            audioTime += sampleDuration;
        }
    }

    float NextAudioNoiseSample()
    {
        audioNoiseState ^= audioNoiseState << 13;
        audioNoiseState ^= audioNoiseState >> 17;
        audioNoiseState ^= audioNoiseState << 5;
        return (audioNoiseState & 0x00FFFFFFu) / 8388607.5f - 1f;
    }
}
