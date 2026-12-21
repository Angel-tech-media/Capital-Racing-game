using UnityEngine;
using UnityEngine.UI;

public class VoiceCommsManager : MonoBehaviour
{
    public static VoiceCommsManager Instance { get; private set; }

    private AudioSource sfxSource;
    private AudioSource radioVoiceSource;
    private AudioSource micLoopbackSource;

    private AudioClip pttOnClip;
    private AudioClip pttOffClip;
    private AudioClip radioChatterClip;
    private AudioClip micClip;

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

    // UI Elements for CoD-style Left Voice Comms Overlay
    private RectTransform voicePanelRect;
    private Image voicePanelBg;
    private Text voiceFeedText;

    public bool IsPlayerTalking => pttHeld || (openMicEnabled && currentMicLevel > 0.04f);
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
        GenerateProceduralRadioClips();
        InitializeMicrophone();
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
        sfxSource.volume = 0.65f;

        radioVoiceSource = gameObject.AddComponent<AudioSource>();
        radioVoiceSource.playOnAwake = false;
        radioVoiceSource.spatialBlend = 0f;
        radioVoiceSource.loop = true;
        radioVoiceSource.volume = 0.42f;

        micLoopbackSource = gameObject.AddComponent<AudioSource>();
        micLoopbackSource.playOnAwake = false;
        micLoopbackSource.spatialBlend = 0f;
        micLoopbackSource.loop = true;
        micLoopbackSource.volume = 0f;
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
            // Toggle Open Mic with M
            if (Input.GetKeyDown(KeyCode.M))
            {
                openMicEnabled = !openMicEnabled;
                PlayPttBeep(openMicEnabled);
            }

            // Toggle Mic Radio Loopback (hear your own voice) with L
            if (Input.GetKeyDown(KeyCode.L))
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
            // Schedule a rival opponent response on the CoD All-Racer proximity voice channel
            pendingReplyTimer = 0.55f;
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

    void UpdateMicLevel()
    {
        if (!hasMicrophone || !isRecordingMic || micClip == null)
        {
            // Simulated dynamic voice meter if no hardware mic is plugged in while holding V/T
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
            // Ensure visual bar still animates slightly while holding PTT even in a quiet room
            target = 0.25f + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
        }

        currentMicLevel = Mathf.Lerp(currentMicLevel, target, Time.deltaTime * 16f);
    }

    public void TriggerCallout(string speakerTag, string callsign, string message, Color color, float duration = 3.6f)
    {
        activeRadioSpeaker = speakerTag;
        activeRadioCallsign = callsign;
        activeRadioMessage = message;
        activeRadioColor = color;
        radioTimer = duration;

        PlayPttBeep(true);
        if (radioVoiceSource != null && radioChatterClip != null)
        {
            radioVoiceSource.pitch = Random.Range(0.92f, 1.08f);
            if (!radioVoiceSource.isPlaying)
                radioVoiceSource.Play();
        }
    }

    void TriggerOpponentDirectReply(int opponentIndex)
    {
        PlayerCarController player = Object.FindFirstObjectByType<PlayerCarController>();
        RivalCarAI[] rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);
        float playerZ = player != null ? player.transform.position.z : 0f;

        float rivalZ = playerZ + 25f;
        if (rivals != null && opponentIndex < rivals.Length && rivals[opponentIndex] != null)
            rivalZ = rivals[opponentIndex].transform.position.z;

        float deltaM = rivalZ - playerZ;
        string gapTag = deltaM >= 0f ? $"{Mathf.Abs(deltaM):0}m AHEAD" : $"{Mathf.Abs(deltaM):0}m BEHIND";

        if (opponentIndex == 0)
        {
            string msg = deltaM >= 0f
                ? $"Heard you on proximity comms! I'm {Mathf.Abs(deltaM):0}m ahead of you — catch me before Eagle Square if you can!"
                : $"Copy that! I'm {Mathf.Abs(deltaM):0}m behind you right now, drafting your slipstream down Abuja CBD!";
            TriggerCallout("RIVAL_1", $"[ABJ] EAGLE-1 (OPPONENT • {gapTag})", msg, new Color(0.2f, 1f, 0.55f), 4.0f);
        }
        else
        {
            string msg = deltaM >= 0f
                ? $"Loud and clear on opponent radio! Holding a {Mathf.Abs(deltaM):0}m lead on you — saving my Nitro for Unity Fountain!"
                : $"I hear you talking! Only {Mathf.Abs(deltaM):0}m back — I'm coming for that lead on the next straight!";
            TriggerCallout("RIVAL_2", $"[ASO] APEX-ACTUAL (OPPONENT • {gapTag})", msg, new Color(1f, 0.82f, 0.2f), 4.0f);
        }
    }

    void TriggerRivalVoiceReply()
    {
        replyCounter++;
        int pick = replyCounter % 3;
        if (pick == 0)
        {
            TriggerOpponentDirectReply(0);
        }
        else if (pick == 1)
        {
            TriggerOpponentDirectReply(1);
        }
        else
        {
            TriggerCallout(
                "OVERWATCH",
                "[HQ] ABUJA CONTROL (RACE DIRECTOR)",
                "Solid copy on All-Racer Channel. All 3 competitors cleared for full speed to Eagle Square (2.05 km).",
                new Color(0.2f, 0.9f, 1f),
                3.8f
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
        voicePanelRect.sizeDelta = new Vector2(390f, 118f);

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
            float targetAlpha = activeComms ? 0.84f : 0.36f;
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
            npcStatus = "<color=#546e7a>🔇 [CHANNEL 1: ABUJA TAC-COMMS] — Standing by...</color>\n<color=#455a64><i>Key your mic with [V] or [T] to talk to racers</i></color>";
        }

        voiceFeedText.text =
            $"<color=#00e5ff><b>📡 CALL OF DUTY VOICE COMMS • CH-01 ABUJA</b></color>\n" +
            $"{playerStatus}\n" +
            $"{npcStatus}\n" +
            $"<size=13><color=#b0bec5>[HOLD V / T] PUSH-TO-TALK  •  [M] OPEN MIC: {openMicStr}  •  [L] HEAR SELF: {loopStr}</color></size>";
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
            sfxSource.PlayOneShot(clip, 0.65f);
        }
    }

    void GenerateProceduralRadioClips()
    {
        int sampleRate = 22050;

        // 1. PTT Key-Down Chirp (CoD style double-tone squelch)
        int onSamples = sampleRate / 8;
        pttOnClip = AudioClip.Create("PTT_On", onSamples, 1, sampleRate, false);
        float[] onData = new float[onSamples];
        for (int i = 0; i < onSamples; i++)
        {
            float t = (float)i / sampleRate;
            float freq = i < onSamples / 2 ? 1350f : 1820f;
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f;
            float noise = Random.Range(-0.12f, 0.12f);
            float env = 1f - ((float)i / onSamples) * 0.4f;
            onData[i] = (tone + noise) * env;
        }
        pttOnClip.SetData(onData, 0);

        // 2. PTT Key-Up Squelch Tail
        int offSamples = sampleRate / 9;
        pttOffClip = AudioClip.Create("PTT_Off", offSamples, 1, sampleRate, false);
        float[] offData = new float[offSamples];
        for (int i = 0; i < offSamples; i++)
        {
            float t = (float)i / sampleRate;
            float tone = Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.25f;
            float noise = Random.Range(-0.22f, 0.22f);
            float env = 1f - ((float)i / offSamples);
            offData[i] = (tone + noise) * env;
        }
        pttOffClip.SetData(offData, 0);

        // 3. Tactical Radio Voice Cadence + Bandpass Walkie-Talkie Carrier
        int chatSamples = sampleRate * 2;
        radioChatterClip = AudioClip.Create("Radio_Chatter", chatSamples, 1, sampleRate, false);
        float[] chatData = new float[chatSamples];
        for (int i = 0; i < chatSamples; i++)
        {
            float t = (float)i / sampleRate;
            // Syllable envelope (speech cadence)
            float syllable = Mathf.Max(0f, Mathf.Sin(t * 22f) * Mathf.Cos(t * 9.5f));
            // Formant-like speech carrier frequencies
            float f1 = Mathf.Sin(2f * Mathf.PI * (210f + 45f * Mathf.Sin(t * 6.2f)) * t);
            float f2 = Mathf.Sin(2f * Mathf.PI * (520f + 90f * Mathf.Cos(t * 11.4f)) * t) * 0.5f;
            float f3 = Mathf.Sin(2f * Mathf.PI * 1150f * t) * 0.25f;
            float radioStatic = Random.Range(-0.08f, 0.08f);
            chatData[i] = ((f1 + f2 + f3) * 0.22f * syllable) + radioStatic;
        }
        radioChatterClip.SetData(chatData, 0);
        radioVoiceSource.clip = radioChatterClip;
    }
}
