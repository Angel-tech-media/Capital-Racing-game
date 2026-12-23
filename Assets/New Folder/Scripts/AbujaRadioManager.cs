using System;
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

    // Stateful 1-pole filter memory for warm, musical stereo output (no raw harsh waves)
    private float lpLeft = 0f;
    private float lpRight = 0f;
    private float lpBass = 0f;
    private float hpHatPrevL = 0f;
    private float hpHatOutL = 0f;
    private float hpHatPrevR = 0f;
    private float hpHatOutR = 0f;

    // Station Metadata
    private static readonly string[] StationNames = new string[]
    {
        "📻 99.5 WAZOBIA FM • AFRO-POP DRIVE",
        "⚡ 101.1 ASPHALT ELECTRO PULSE • EDM DRIVE",
        "🔥 104.5 CAPITAL HIP-HOP • 808 TRAP & FLOW",
        "🌆 92.3 ASO ROCK CHILLWAVE • SUNSET LO-FI",
        "🔇 RADIO MUTED (PRESS Q TO CHANGE)"
    };

    private static readonly string[] StationTrackTitles = new string[]
    {
        "Abuja Drive • Afro-Pop Groove",
        "Overdrive X - 'Flyover Shockwave' (Electro Mix)",
        "Aso Cartel - 'Capital City Drift' (Trap Anthem)",
        "Millennium Horizon - 'Zuma Rock Sunset' (Lo-Fi)",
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
        audioSource.spatialBlend = 0.0f;
        sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;

        if (!audioSource.isPlaying)
            audioSource.Play();
    }

    void Update()
    {
        if (!AbujaRaceChatManager.IsTypingChat && Input.GetKeyDown(KeyCode.Q))
        {
            CycleStation(-1);
        }

        if (stationBannerTimer > 0f)
            stationBannerTimer -= Time.unscaledDeltaTime;

        bool voiceActive = VoiceCommsManager.Instance != null &&
            (VoiceCommsManager.Instance.IsRadioSpeaking || VoiceCommsManager.Instance.IsPlayerTalking);
        isDucked = voiceActive;
        float targetDuck = voiceActive ? 0.18f : 1.0f;
        duckVolumeMultiplier = Mathf.MoveTowards(duckVolumeMultiplier, targetDuck, Time.unscaledDeltaTime * 5.0f);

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

        bool shouldShow = stationBannerTimer > 0f || Input.GetKey(KeyCode.Tab) || Input.GetKey(KeyCode.Q);
        if (radioHudRect.gameObject.activeSelf != shouldShow)
            radioHudRect.gameObject.SetActive(shouldShow);
    }

    // Real-Time Filtered Stereo Procedural FM Synthesizer
    void OnAudioFilterRead(float[] data, int channels)
    {
        if (currentStation == RadioStation.RadioOff)
            return;

        float effectiveVol = masterMusicVolume * duckVolumeMultiplier * 0.24f;
        if (effectiveVol <= 0.001f)
            return;

        double sampleDuration = 1.0 / sampleRate;
        int stationIdx = (int)currentStation;
        float twoPi = 6.2831853f;

        for (int i = 0; i < data.Length; i += channels)
        {
            double t = audioTime;
            float leftSample = 0f;
            float rightSample = 0f;
            float lpfAlpha = 0.28f;

            if (stationIdx == 0) // 99.5 Wazobia Afrobeat (104 BPM warm groove)
            {
                double bpm = 104.0;
                double beatSec = 60.0 / bpm;
                double barSec = beatSec * 4.0;
                double posInBar = t % barSec;
                int barIndex = (int)(t / barSec) % 4;
                double beatInBar = posInBar / beatSec;
                double beatPhase = posInBar % beatSec;
                int eighthIndex = (int)(posInBar / (beatSec * 0.5));
                double eighthPhase = posInBar % (beatSec * 0.5);

                // Warm punchy log-drum kick on Afrobeat syncopation
                float kick = 0f;
                if (beatInBar < 0.22 || (beatInBar >= 2.5 && beatInBar < 2.72) || (beatInBar >= 3.5 && beatInBar < 3.72))
                {
                    float kp = (float)(beatInBar < 0.22 ? beatPhase : (beatInBar < 3.0 ? posInBar - 2.5 * beatSec : posInBar - 3.5 * beatSec));
                    float kFreq = 52f + 115f * (float)Math.Exp(-kp * 28f);
                    kick = (float)Math.Sin(twoPi * kFreq * kp) * (float)Math.Exp(-kp * 11f) * 0.72f;
                }

                // Round warm bass progression (C2 -> G1 -> A1 -> F1)
                float[] bassRoots = { 65.41f, 49.00f, 55.00f, 43.65f };
                float bf = bassRoots[barIndex];
                float rawBass = (float)(Math.Sin(twoPi * bf * t) * 0.75 + Math.Sin(twoPi * bf * 2.0 * t) * 0.25);
                lpBass += 0.085f * (rawBass - lpBass);
                float bassEnv = 0.55f + 0.45f * (float)Math.Exp(-beatPhase * 4.5);
                float bass = lpBass * bassEnv * 0.58f;

                // Crisp filtered shaker + rim/clap backbeat
                float nL = NextAudioNoiseSample();
                float nR = NextAudioNoiseSample();
                float hpL = nL - hpHatPrevL + 0.90f * hpHatOutL; hpHatPrevL = nL; hpHatOutL = hpL;
                float hpR = nR - hpHatPrevR + 0.90f * hpHatOutR; hpHatPrevR = nR; hpHatOutR = hpR;
                float shakerEnv = (float)Math.Exp(-eighthPhase * 48f) * ((eighthIndex % 2 == 0) ? 0.055f : 0.11f);
                double backbeatPhase = Math.Min(Math.Abs(beatInBar - 1.0), Math.Abs(beatInBar - 3.0)) * beatSec;
                float rim = (float)Math.Exp(-backbeatPhase * 34f) * (hpL * 0.18f + (float)Math.Sin(twoPi * 310.0 * backbeatPhase) * 0.12f);

                // Warm marimba/pluck melody over chord progression
                float[] melody = { 392.0f, 440.0f, 523.25f, 440.0f, 329.63f, 392.0f, 493.88f, 392.0f };
                float nf = melody[(eighthIndex + barIndex * 2) % melody.Length];
                float nEnv = (float)Math.Exp(-eighthPhase * 9.5f);
                float pluck = ((float)Math.Sin(twoPi * nf * t) + 0.24f * (float)Math.Sin(twoPi * nf * 2.0 * t)) * nEnv * 0.16f;

                // Stereo soft pad chords
                float cRoot = bassRoots[barIndex] * 4f;
                float padL = ((float)Math.Sin(twoPi * cRoot * t) + (float)Math.Sin(twoPi * cRoot * 1.25 * t)) * 0.08f;
                float padR = ((float)Math.Sin(twoPi * cRoot * 1.5 * t) + (float)Math.Sin(twoPi * cRoot * 1.25 * t)) * 0.08f;

                leftSample = kick + bass + rim + hpL * shakerEnv + pluck * 0.95f + padL;
                rightSample = kick + bass + rim + hpR * shakerEnv + pluck * 0.80f + padR;
                lpfAlpha = 0.26f;
            }
            else if (stationIdx == 1) // 101.1 Asphalt Electro Pulse (132 BPM filtered club mix)
            {
                double bpm = 132.0;
                double beatSec = 60.0 / bpm;
                double posInBeat = t % beatSec;
                double barSec = beatSec * 4.0;
                int barIndex = (int)(t / barSec) % 4;
                double sixteenth = beatSec / 4.0;
                int sixteenthIdx = (int)(t / sixteenth) % 16;
                double sixPhase = t % sixteenth;

                float kFreq = 48f + 145f * (float)Math.Exp(-posInBeat * 34f);
                float kick = (float)Math.Sin(twoPi * kFreq * posInBeat) * (float)Math.Exp(-posInBeat * 10f) * 0.72f;
                // Sidechain pump on bass & pad
                float sidechain = 0.35f + 0.65f * Math.Min(1f, (float)(posInBeat / (beatSec * 0.55)));

                float[] rootNotes = { 55.0f, 55.0f, 65.41f, 55.0f, 49.00f, 49.00f, 73.42f, 65.41f };
                float freq = rootNotes[(sixteenthIdx / 2 + barIndex) % rootNotes.Length];
                float rawSaw = (float)(((t * freq) % 1.0) * 2.0 - 1.0) * 0.45f;
                float cutoff = 0.06f + 0.14f * (float)Math.Exp(-sixPhase * 18f);
                lpBass += cutoff * (rawSaw - lpBass);
                float bass = lpBass * sidechain * 0.78f;

                float nL = NextAudioNoiseSample();
                float hpL = nL - hpHatPrevL + 0.92f * hpHatOutL; hpHatPrevL = nL; hpHatOutL = hpL;
                double hatPos = (t + beatSec * 0.5) % beatSec;
                float hat = hpL * (float)Math.Exp(-hatPos * 42f) * 0.16f;

                float leadF = freq * 4f * ((sixteenthIdx % 4 == 2) ? 1.5f : 1.0f);
                float lead = (float)Math.Sin(twoPi * leadF * t) * (float)Math.Exp(-sixPhase * 14f) * sidechain * 0.13f;

                leftSample = kick + bass + hat * 0.9f + lead * 0.85f;
                rightSample = kick + bass + hat * 1.1f + lead * 1.05f;
                lpfAlpha = 0.32f;
            }
            else if (stationIdx == 2) // 104.5 Capital Hip-Hop (85 BPM deep 808 trap)
            {
                double bpm = 85.0;
                double beatSec = 60.0 / bpm;
                double barSec = beatSec * 4.0;
                double posInBar = t % barSec;
                double beatPhase = posInBar % beatSec;
                double hatStep = beatSec * ((int)(posInBar / beatSec) == 3 ? 0.25 : 0.5);
                double hatPhase = posInBar % hatStep;

                float subFreq = (posInBar < beatSec * 2.0) ? 43.65f : 38.89f;
                float subEnv = (float)Math.Exp(-(posInBar % (beatSec * 2.0)) * 2.4);
                float sub808 = (float)Math.Sin(twoPi * subFreq * t) * (0.45f + 0.55f * subEnv) * 0.62f;

                float nL = NextAudioNoiseSample();
                float hpL = nL - hpHatPrevL + 0.91f * hpHatOutL; hpHatPrevL = nL; hpHatOutL = hpL;
                double snarePhase = (posInBar + beatSec) % (beatSec * 2.0);
                float snare = (hpL * 0.32f + (float)Math.Sin(twoPi * 190.0 * snarePhase) * 0.18f) * (float)Math.Exp(-snarePhase * 22f);
                float hihat = hpL * (float)Math.Exp(-hatPhase * 68f) * 0.10f;

                // Soft dark minor pad stab
                float pad = ((float)Math.Sin(twoPi * 174.61f * t) + 0.6f * (float)Math.Sin(twoPi * 207.65f * t)) * 0.08f * (float)Math.Exp(-beatPhase * 3.5);

                leftSample = sub808 + snare + hihat * 0.85f + pad;
                rightSample = sub808 + snare + hihat * 1.15f + pad * 0.92f;
                lpfAlpha = 0.24f;
            }
            else // 92.3 Aso Rock Chillwave (warm lush sunset lo-fi)
            {
                double bpm = 92.0;
                double beatSec = 60.0 / bpm;
                double barSec = beatSec * 4.0;
                int barIndex = (int)(t / barSec) % 4;
                double beatPhase = t % beatSec;

                float[] roots = { 196.00f, 164.81f, 130.81f, 146.83f };
                float r = roots[barIndex];
                float lfo = 0.65f + 0.35f * (float)Math.Sin(0.7 * t);
                float chordL = ((float)Math.Sin(twoPi * r * t) + 0.7f * (float)Math.Sin(twoPi * r * 1.25 * t) + 0.5f * (float)Math.Sin(twoPi * r * 1.5 * t)) * 0.14f * lfo;
                float chordR = ((float)Math.Sin(twoPi * r * 1.003 * t) + 0.7f * (float)Math.Sin(twoPi * r * 1.252 * t) + 0.5f * (float)Math.Sin(twoPi * r * 1.503 * t)) * 0.14f * lfo;
                float kick = (float)Math.Sin(twoPi * (55f + 60f * (float)Math.Exp(-beatPhase * 20f)) * beatPhase) * (float)Math.Exp(-beatPhase * 9f) * 0.30f;

                leftSample = chordL + kick;
                rightSample = chordR + kick;
                lpfAlpha = 0.16f;
            }

            // Smooth 1-pole output low-pass + warm tanh soft limiter (eliminates clipping & harsh hiss)
            lpLeft += lpfAlpha * (leftSample - lpLeft);
            lpRight += lpfAlpha * (rightSample - lpRight);

            float outL = (float)Math.Tanh(lpLeft * 1.25f) * effectiveVol;
            float outR = (float)Math.Tanh(lpRight * 1.25f) * effectiveVol;

            data[i] += outL;
            if (channels > 1)
                data[i + 1] += outR;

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
