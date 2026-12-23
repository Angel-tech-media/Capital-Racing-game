using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class VoiceCommsManager : MonoBehaviour
{
    public static VoiceCommsManager Instance { get; private set; }

    [Header("Multiplayer Handoff")]
    [Tooltip("Set true when live human multiplayer racers connect to suppress AI radio banter.")]
    public bool realPlayersConnected = false;

    private AudioSource sfxSource;
    private AudioSource radioVoiceSource;
    private AudioSource micLoopbackSource;

    private AudioClip pttOnClip;
    private AudioClip pttOffClip;
    private AudioClip radioChatterClip;
    private AudioClip micClip;
    private readonly Dictionary<string, AudioClip> radioClips = new Dictionary<string, AudioClip>();

    private string micDeviceName;
    private bool hasMicrophone;
    private bool isRecordingMic;
    private bool openMicEnabled;
    private bool loopbackEnabled = true;
    private bool pttHeld;
    private bool wasTransmitting;

    private float currentMicLevel;
    private float[] sampleBuffer = new float[256];

    // Active NPC / Radio transmission state
    private string activeRadioSpeaker = "";
    private string activeRadioCallsign = "";
    private string activeRadioMessage = "";
    private Color activeRadioColor = Color.cyan;
    private float radioTimer;
    private float pendingReplyTimer;
    private int replyCounter;

    // Solo AI "Race you!" rival voice banter scheduler
    private float nextRaceYouTimer = 5.5f;
    private int raceYouIndex;
    private PlayerCarController cachedPlayer;

    private static readonly string[] RadioClipKeys =
    {
        "radio_race_you_1",
        "radio_race_you_2",
        "radio_race_you_3",
        "radio_grid_start",
        "radio_rival_ahead",
        "radio_rival_behind",
        "radio_rival2_ahead",
        "radio_rival2_behind",
        "radio_nitro",
        "radio_checkpoint",
        "radio_airport_uturn",
        "radio_finish_win",
        "radio_finish_podium",
        "radio_control_copy"
    };

    // UI Elements for CoD-style Left Voice Comms Overlay
    private RectTransform voicePanelRect;
    private Image voicePanelBg;
    private Text voiceFeedText;

    public bool IsPlayerTalking => pttHeld || (openMicEnabled && currentMicLevel > 0.04f);
    public bool IsRadioSpeaking => radioTimer > 0f;
    public float PlayerMicLevel => IsPlayerTalking ? Mathf.Max(0.25f, currentMicLevel) : 0f;
    public string ActiveNpcSpeaker => radioTimer > 0f ? activeRadioCallsign : "";
    public string ActiveRadioLine => radioTimer > 0f ? $"{activeRadioCallsign}: \"{activeRadioMessage}\"" : "";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        EnsureAudioListener();
        SetupAudioSources();
        LoadOrGenerateAudioClips();
        InitializeMicrophone();
        nextRaceYouTimer = 5.5f;
    }

    void EnsureAudioListener()
    {
        if (Object.FindFirstObjectByType<AudioListener>() == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }
            else
            {
                gameObject.AddComponent<AudioListener>();
            }
        }
    }

    void SetupAudioSources()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = 0.60f;

        radioVoiceSource = gameObject.AddComponent<AudioSource>();
        radioVoiceSource.playOnAwake = false;
        radioVoiceSource.spatialBlend = 0f;
        radioVoiceSource.loop = false;
        radioVoiceSource.volume = 0.90f;

        micLoopbackSource = gameObject.AddComponent<AudioSource>();
        micLoopbackSource.playOnAwake = false;
        micLoopbackSource.spatialBlend = 0f;
        micLoopbackSource.loop = true;
        micLoopbackSource.volume = 0f;
    }

    void LoadOrGenerateAudioClips()
    {
        pttOnClip = Resources.Load<AudioClip>("Audio/SFX/ptt_on");
        pttOffClip = Resources.Load<AudioClip>("Audio/SFX/ptt_off");

        radioClips.Clear();
        for (int i = 0; i < RadioClipKeys.Length; i++)
        {
            string key = RadioClipKeys[i];
            AudioClip clip = Resources.Load<AudioClip>($"Audio/Radio/{key}");
            if (clip != null)
            {
                radioClips[key] = clip;
            }
        }

        // Generate clean procedural fallback only if WAV assets are missing
        if (pttOnClip == null || pttOffClip == null || radioClips.Count == 0)
        {
            GenerateProceduralRadioClipsFallback();
        }
    }

    void InitializeMicrophone()
    {
        if (Application.isMobilePlatform)
        {
            hasMicrophone = false;
            return;
        }

        try
        {
            string[] devices = Microphone.devices;
            if (devices != null && devices.Length > 0)
            {
                micDeviceName = devices[0];
                hasMicrophone = true;
                StartMicCapture();
            }
        }
        catch
        {
            hasMicrophone = false;
        }
    }

    void StartMicCapture()
    {
        if (!hasMicrophone || isRecordingMic)
            return;

        try
        {
            micClip = Microphone.Start(micDeviceName, true, 5, 22050);
            isRecordingMic = true;

            if (micClip != null)
            {
                micLoopbackSource.clip = micClip;
                micLoopbackSource.Play();
            }
        }
        catch
        {
            isRecordingMic = false;
        }
    }

    void Update()
    {
        bool typingChat = AbujaRaceChatManager.IsTypingChat;

        // Push-to-Talk: Hold V or T
        pttHeld = !typingChat && (Input.GetKey(KeyCode.V) || Input.GetKey(KeyCode.T));

        if (!typingChat)
        {
            // Toggle Open Mic with [O] (moved from [M] to avoid clashing with Map)
            if (Input.GetKeyDown(KeyCode.O))
            {
                openMicEnabled = !openMicEnabled;
                PlayPttBeep(openMicEnabled);
            }

            // Toggle Mic Radio Loopback (hear your own voice) with [K] (moved from [L] to avoid clashing with Headlights)
            if (Input.GetKeyDown(KeyCode.K))
            {
                loopbackEnabled = !loopbackEnabled;
                PlayPttBeep(loopbackEnabled);
            }

            // Direct Quick-Radio Hail to Opponent 1 [1] or Opponent 2 [2]
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                PlayPttBeep(true);
                TriggerOpponentDirectReply(0);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                PlayPttBeep(true);
                TriggerOpponentDirectReply(1);
            }
        }

        UpdateMicLevel();

        bool transmittingNow = IsPlayerTalking;
        if (transmittingNow && !wasTransmitting)
        {
            PlayPttBeep(true);
        }
        else if (!transmittingNow && wasTransmitting)
        {
            PlayPttBeep(false);
            if (!realPlayersConnected)
            {
                pendingReplyTimer = 0.55f;
            }
        }
        wasTransmitting = transmittingNow;

        if (micLoopbackSource != null)
        {
            micLoopbackSource.volume = (transmittingNow && loopbackEnabled) ? 0.85f : 0f;
        }

        if (pendingReplyTimer > 0f)
        {
            pendingReplyTimer -= Time.deltaTime;
            if (pendingReplyTimer <= 0f)
            {
                TriggerRivalVoiceReply();
            }
        }

        // Periodic AI rival "Race you!" voice challenges until real multiplayer players connect
        if (!realPlayersConnected && Time.timeScale > 0.01f && !RaceProgressTracker.IsCareerMenuActive)
        {
            if (cachedPlayer == null)
                cachedPlayer = Object.FindFirstObjectByType<PlayerCarController>();

            bool radioFree = radioTimer <= 0f && pendingReplyTimer <= 0f && !transmittingNow;
            if (nextRaceYouTimer > 0f)
            {
                nextRaceYouTimer -= Time.deltaTime;
            }
            else if (radioFree && cachedPlayer != null && cachedPlayer.SpeedKmh > 15f)
            {
                TriggerRaceYouChallenge();
                nextRaceYouTimer = Random.Range(28f, 44f);
            }
        }

        if (radioTimer > 0f)
        {
            radioTimer -= Time.deltaTime;
            if (radioTimer <= 0f)
            {
                if (radioVoiceSource != null && radioVoiceSource.isPlaying)
                    radioVoiceSource.Stop();
                PlayPttBeep(false);
            }
        }

        UpdateVoiceCommsUI();
    }

    void TriggerRaceYouChallenge()
    {
        int pick = raceYouIndex % 3;
        raceYouIndex++;

        if (pick == 0)
        {
            TriggerCallout(
                "RIVAL_1",
                "[ABJ] EAGLE-1 (RIVAL)",
                "Yo! Race you to the Airport Terminal! Let's see what you've got!",
                new Color(0.2f, 1f, 0.55f),
                4.2f,
                "radio_race_you_1"
            );
        }
        else if (pick == 1)
        {
            TriggerCallout(
                "RIVAL_2",
                "[ASO] APEX-ACTUAL (RIVAL)",
                "Hey, race you down Airport Road! Try to keep up!",
                new Color(1f, 0.82f, 0.2f),
                4.0f,
                "radio_race_you_2"
            );
        }
        else
        {
            TriggerCallout(
                "RIVAL_1",
                "[ABJ] EAGLE-1 (RIVAL)",
                "Race you! First one back to City Gate takes the crown!",
                new Color(0.2f, 1f, 0.55f),
                4.0f,
                "radio_race_you_3"
            );
        }
    }

    void UpdateMicLevel()
    {
        if (!hasMicrophone || !isRecordingMic || micClip == null)
        {
            if (pttHeld)
            {
                float sim = 0.45f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 14f) * Mathf.Cos(Time.time * 9.3f));
                currentMicLevel = Mathf.Lerp(currentMicLevel, sim, Time.deltaTime * 15f);
            }
            else
            {
                currentMicLevel = 0f;
            }
            return;
        }

        int pos = Microphone.GetPosition(micDeviceName);
        if (pos < sampleBuffer.Length)
            return;

        micClip.GetData(sampleBuffer, pos - sampleBuffer.Length);
        float sum = 0f;
        for (int i = 0; i < sampleBuffer.Length; i++)
        {
            float s = sampleBuffer[i];
            sum += s * s;
        }
        float rms = Mathf.Sqrt(sum / sampleBuffer.Length);
        float target = Mathf.Clamp01(rms * 14f);

        if (pttHeld && target < 0.2f)
        {
            target = 0.25f + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
        }

        currentMicLevel = Mathf.Lerp(currentMicLevel, target, Time.deltaTime * 16f);
    }

    public void TriggerCallout(string speakerTag, string callsign, string message, Color color, float duration = 3.6f)
    {
        TriggerCallout(speakerTag, callsign, message, color, duration, null);
    }

    public void TriggerCallout(string speakerTag, string callsign, string message, Color color, float duration, string clipKey)
    {
        activeRadioSpeaker = speakerTag;
        activeRadioCallsign = callsign;
        activeRadioMessage = message;
        activeRadioColor = color;
        radioTimer = duration;

        PlayPttBeep(true);
        if (radioVoiceSource == null)
            return;

        string resolvedKey = ResolveRadioClipKey(speakerTag, message, clipKey);
        AudioClip clip = null;
        if (!string.IsNullOrEmpty(resolvedKey))
        {
            radioClips.TryGetValue(resolvedKey, out clip);
        }

        if (clip != null)
        {
            radioVoiceSource.Stop();
            radioVoiceSource.loop = false;
            radioVoiceSource.pitch = 1.0f;
            radioVoiceSource.volume = 0.90f;
            radioVoiceSource.clip = clip;
            radioVoiceSource.Play();
            radioTimer = Mathf.Max(duration, clip.length + 0.35f);
        }
        else if (radioChatterClip != null)
        {
            radioVoiceSource.Stop();
            radioVoiceSource.loop = true;
            radioVoiceSource.pitch = Random.Range(0.95f, 1.05f);
            radioVoiceSource.volume = 0.36f;
            radioVoiceSource.clip = radioChatterClip;
            radioVoiceSource.Play();
        }
    }

    string ResolveRadioClipKey(string speakerTag, string message, string explicitKey)
    {
        if (!string.IsNullOrEmpty(explicitKey) && radioClips.ContainsKey(explicitKey))
            return explicitKey;

        string lower = string.IsNullOrEmpty(message) ? "" : message.ToLowerInvariant();
        if (lower.Contains("grid locked") || lower.Contains("green flag"))
            return "radio_grid_start";
        if (lower.Contains("first place") || lower.Contains("1st place") || lower.Contains("victory"))
            return "radio_finish_win";
        if (lower.Contains("checkered flag") || lower.Contains("rematch"))
            return "radio_finish_podium";
        if (lower.Contains("airport terminal roundabout") || lower.Contains("airport roundabout") || lower.Contains("u-turn cleared"))
            return "radio_airport_uturn";
        if (lower.Contains("nitro") || lower.Contains("shockwave") || lower.Contains("overdrive"))
            return "radio_nitro";
        if (lower.Contains("solid copy") || lower.Contains("cleared for full speed"))
            return "radio_control_copy";
        if (lower.Contains("ahead of you") || lower.Contains("holding the lead") || lower.Contains("holding a "))
            return speakerTag == "RIVAL_2" ? "radio_rival2_ahead" : "radio_rival_ahead";
        if (lower.Contains("behind you") || lower.Contains("closing the gap") || lower.Contains("coming for that lead"))
            return speakerTag == "RIVAL_2" ? "radio_rival2_behind" : "radio_rival_behind";
        if (lower.Contains("race you"))
        {
            if (speakerTag == "RIVAL_2") return "radio_race_you_2";
            return (raceYouIndex % 2 == 0) ? "radio_race_you_1" : "radio_race_you_3";
        }
        return "radio_checkpoint";
    }

    void TriggerOpponentDirectReply(int opponentIndex)
    {
        if (cachedPlayer == null)
            cachedPlayer = Object.FindFirstObjectByType<PlayerCarController>();
        RivalCarAI[] rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);

        float playerX = cachedPlayer != null ? cachedPlayer.transform.position.x : 0f;
        float rivalX = playerX - 25f;
        if (rivals != null && opponentIndex < rivals.Length && rivals[opponentIndex] != null)
            rivalX = rivals[opponentIndex].transform.position.x;

        // Along Airport Road outbound runs west (-X); compute simple proximity delta
        float distMeters = cachedPlayer != null && rivals != null && opponentIndex < rivals.Length && rivals[opponentIndex] != null
            ? Vector3.Distance(cachedPlayer.transform.position, rivals[opponentIndex].transform.position)
            : 25f;
        bool rivalAhead = (playerX - rivalX) >= 0f;
        string gapTag = rivalAhead ? $"{distMeters:0}m AHEAD" : $"{distMeters:0}m BEHIND";

        if (opponentIndex == 0)
        {
            string msg = rivalAhead
                ? "Heard you on radio! I'm ahead of you — catch me before Lugbe if you can!"
                : "Copy that! Right behind you in your slipstream — I'm coming for that lead!";
            string clipKey = rivalAhead ? "radio_rival_ahead" : "radio_rival_behind";
            TriggerCallout("RIVAL_1", $"[ABJ] EAGLE-1 (OPPONENT • {gapTag})", msg, new Color(0.2f, 1f, 0.55f), 4.0f, clipKey);
        }
        else
        {
            string msg = rivalAhead
                ? "Loud and clear! Holding the lead — saving my nitro for Bill Clinton Drive!"
                : "I hear you! Closing the gap right now — race you on the next straight!";
            string clipKey = rivalAhead ? "radio_rival2_ahead" : "radio_rival2_behind";
            TriggerCallout("RIVAL_2", $"[ASO] APEX-ACTUAL (OPPONENT • {gapTag})", msg, new Color(1f, 0.82f, 0.2f), 4.0f, clipKey);
        }
    }

    void TriggerRivalVoiceReply()
    {
        replyCounter++;
        int pick = replyCounter % 4;
        if (pick == 0)
        {
            TriggerOpponentDirectReply(0);
        }
        else if (pick == 1)
        {
            TriggerOpponentDirectReply(1);
        }
        else if (pick == 2)
        {
            TriggerRaceYouChallenge();
        }
        else
        {
            TriggerCallout(
                "OVERWATCH",
                "[HQ] ABUJA CONTROL (RACE DIRECTOR)",
                "Solid copy on Channel One. All racers cleared for full speed on Airport Expressway.",
                new Color(0.2f, 0.9f, 1f),
                4.2f,
                "radio_control_copy"
            );
        }
    }

    public void EnsureVoiceUI(Canvas parentCanvas, Font font)
    {
        if (voicePanelRect != null || parentCanvas == null)
            return;

        Transform existing = parentCanvas.transform.Find("CoDVoiceCommsPanel");
        if (existing != null)
            Destroy(existing.gameObject);

        GameObject panelObj = new GameObject("CoDVoiceCommsPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(parentCanvas.transform, false);
        voicePanelBg = panelObj.GetComponent<Image>();
        voicePanelBg.color = new Color(0.025f, 0.045f, 0.085f, 0.42f);
        voicePanelBg.raycastTarget = false;

        voicePanelRect = panelObj.GetComponent<RectTransform>();
        voicePanelRect.anchorMin = new Vector2(0f, 1f);
        voicePanelRect.anchorMax = new Vector2(0f, 1f);
        voicePanelRect.pivot = new Vector2(0f, 1f);
        voicePanelRect.anchoredPosition = new Vector2(24f, -186f);
        voicePanelRect.sizeDelta = new Vector2(400f, 118f);

        GameObject txtObj = new GameObject("VoiceFeedText", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(voicePanelRect, false);
        voiceFeedText = txtObj.GetComponent<Text>();
        voiceFeedText.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        voiceFeedText.fontSize = 13;
        voiceFeedText.color = Color.white;
        voiceFeedText.alignment = TextAnchor.UpperLeft;
        voiceFeedText.supportRichText = true;
        voiceFeedText.horizontalOverflow = HorizontalWrapMode.Wrap;
        voiceFeedText.verticalOverflow = VerticalWrapMode.Overflow;
        voiceFeedText.raycastTarget = false;

        RectTransform txtRt = voiceFeedText.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(12f, 8f);
        txtRt.offsetMax = new Vector2(-12f, -8f);
    }

    void UpdateVoiceCommsUI()
    {
        if (voiceFeedText == null)
            return;

        bool activeComms = IsPlayerTalking || radioTimer > 0f;
        if (voicePanelBg != null)
        {
            float targetAlpha = activeComms ? 0.86f : 0.36f;
            Color c = voicePanelBg.color;
            c.a = Mathf.Lerp(c.a, targetAlpha, Time.unscaledDeltaTime * 8f);
            voicePanelBg.color = c;
        }

        string micHardwareLabel = hasMicrophone ? "MIC READY" : "SIMULATED MIC";
        string openMicStr = openMicEnabled ? "<color=#00e676>ON</color>" : "<color=#90a4ae>OFF</color>";
        string loopStr = loopbackEnabled ? "<color=#00e5ff>ON</color>" : "<color=#90a4ae>OFF</color>";

        string playerStatus;
        if (IsPlayerTalking)
        {
            string bars = BuildLevelBars(PlayerMicLevel);
            playerStatus = $"<color=#00e676><b>🔊 [NG] YOU (TRANSMITTING)  {bars}</b></color>";
        }
        else
        {
            playerStatus = $"<color=#78909c>🎙️ [NG] YOU ({micHardwareLabel}) — Hold [V] or [T] to Talk</color>";
        }

        string npcStatus;
        if (radioTimer > 0f)
        {
            float simNpcLevel = 0.4f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 15f));
            string bars = BuildLevelBars(simNpcLevel);
            string hex = ColorUtility.ToHtmlStringRGB(activeRadioColor);
            npcStatus =
                $"<color=#{hex}><b>🔊 {activeRadioCallsign}  {bars}</b></color>\n" +
                $"<color=#eceff1><i>\"{activeRadioMessage}\"</i></color>";
        }
        else
        {
            npcStatus = "<color=#546e7a>🔇 [CH-01 ABUJA TAC-COMMS] — Standing by...</color>\n<color=#455a64><i>[1]/[2] hail rivals  •  [V]/[T] talk</i></color>";
        }

        voiceFeedText.text =
            $"<color=#00e5ff><b>📡 RACE VOICE COMMS • CH-01 ABUJA</b></color>\n" +
            $"{playerStatus}\n" +
            $"{npcStatus}\n" +
            $"<size=12><color=#b0bec5>[V/T] TALK  •  [O] OPEN MIC: {openMicStr}  •  [K] HEAR SELF: {loopStr}</color></size>";
    }

    string BuildLevelBars(float level)
    {
        int count = Mathf.Clamp(Mathf.RoundToInt(level * 8f), 1, 8);
        return new string('▮', count) + new string('▯', 8 - count);
    }

    void PlayPttBeep(bool keyDown)
    {
        if (sfxSource == null)
            return;

        AudioClip clip = keyDown ? pttOnClip : pttOffClip;
        if (clip != null)
        {
            sfxSource.PlayOneShot(clip, 0.60f);
        }
    }

    void GenerateProceduralRadioClipsFallback()
    {
        int sampleRate = 22050;

        if (pttOnClip == null)
        {
            int onSamples = sampleRate / 9;
            pttOnClip = AudioClip.Create("PTT_On", onSamples, 1, sampleRate, false);
            float[] onData = new float[onSamples];
            for (int i = 0; i < onSamples; i++)
            {
                float t = (float)i / sampleRate;
                float freq = i < onSamples / 2 ? 1320f : 1760f;
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f;
                float env = 1f - ((float)i / onSamples) * 0.5f;
                onData[i] = tone * env;
            }
            pttOnClip.SetData(onData, 0);
        }

        if (pttOffClip == null)
        {
            int offSamples = sampleRate / 10;
            pttOffClip = AudioClip.Create("PTT_Off", offSamples, 1, sampleRate, false);
            float[] offData = new float[offSamples];
            for (int i = 0; i < offSamples; i++)
            {
                float t = (float)i / sampleRate;
                float tone = Mathf.Sin(2f * Mathf.PI * 920f * t) * 0.25f;
                float env = 1f - ((float)i / offSamples);
                offData[i] = tone * env;
            }
            pttOffClip.SetData(offData, 0);
        }

        if (radioChatterClip == null)
        {
            int chatSamples = sampleRate * 2;
            radioChatterClip = AudioClip.Create("Radio_Chatter", chatSamples, 1, sampleRate, false);
            float[] chatData = new float[chatSamples];
            for (int i = 0; i < chatSamples; i++)
            {
                float t = (float)i / sampleRate;
                float syllable = Mathf.Max(0f, Mathf.Sin(t * 20f) * Mathf.Cos(t * 8.5f));
                float f1 = Mathf.Sin(2f * Mathf.PI * (205f + 40f * Mathf.Sin(t * 5.8f)) * t);
                float f2 = Mathf.Sin(2f * Mathf.PI * (500f + 85f * Mathf.Cos(t * 10.6f)) * t) * 0.45f;
                chatData[i] = (f1 + f2) * 0.18f * syllable;
            }
            radioChatterClip.SetData(chatData, 0);
        }
    }
}
