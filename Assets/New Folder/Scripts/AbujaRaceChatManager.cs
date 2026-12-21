using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public interface IRaceTextChatTransport
{
    void SendMessage(string senderCallsign, string text);
    event Action<string, string, Color> OnMessageReceived;
}

public class LocalSimulatedRaceChatTransport : IRaceTextChatTransport
{
    public event Action<string, string, Color> OnMessageReceived;

    private struct PendingReply
    {
        public float triggerUnscaledTime;
        public string sender;
        public string message;
        public Color color;
    }

    private readonly List<PendingReply> pendingReplies = new List<PendingReply>();

    private static readonly string[] RivalCallsigns =
    {
        "[ABJ] EAGLE-1",
        "[ASO] APEX-ACTUAL",
        "[ZUMA] RED SAND",
        "[NILE] BLUE NILE",
        "[CBD] GREEN CITY"
    };

    private static readonly Color[] RivalColors =
    {
        new Color(0.25f, 0.95f, 0.55f),
        new Color(1.0f, 0.82f, 0.22f),
        new Color(1.0f, 0.48f, 0.25f),
        new Color(0.30f, 0.85f, 1.0f),
        new Color(0.82f, 0.48f, 1.0f)
    };

    public void SendMessage(string senderCallsign, string text)
    {
        string cleaned = Sanitize(text);
        if (string.IsNullOrEmpty(cleaned))
            return;

        OnMessageReceived?.Invoke(senderCallsign, cleaned, new Color(0.22f, 1.0f, 0.58f));

        // Schedule 1-2 natural contextual rival responses so chat feels alive in solo/lobby races
        int rivalIdx = UnityEngine.Random.Range(0, RivalCallsigns.Length);
        string reply = PickContextualReply(cleaned);
        pendingReplies.Add(new PendingReply
        {
            triggerUnscaledTime = Time.unscaledTime + UnityEngine.Random.Range(0.95f, 2.15f),
            sender = RivalCallsigns[rivalIdx],
            message = reply,
            color = RivalColors[rivalIdx]
        });
    }

    public void Tick()
    {
        if (pendingReplies.Count == 0)
            return;

        float now = Time.unscaledTime;
        for (int i = pendingReplies.Count - 1; i >= 0; i--)
        {
            if (now >= pendingReplies[i].triggerUnscaledTime)
            {
                PendingReply item = pendingReplies[i];
                pendingReplies.RemoveAt(i);
                OnMessageReceived?.Invoke(item.sender, item.message, item.color);
            }
        }
    }

    static string PickContextualReply(string raw)
    {
        string lower = raw.ToLowerInvariant();
        if (lower.Contains("gg") || lower.Contains("good"))
            return "GG! Clean racing through Central Area — see you on the next run!";
        if (lower.Contains("rematch"))
            return "Say less! Grid up at National Mosque whenever you're ready!";
        if (lower.Contains("jabi"))
            return "Locked in! Meet at Jabi Lake Mall waterfront after this lap!";
        if (lower.Contains("watch out") || lower.Contains("careful"))
            return "Copy that! Heavy traffic ahead past Banex Junction!";
        if (lower.Contains("nitro") || lower.Contains("shockwave") || lower.Contains("boost"))
            return "That purple Shockwave almost blew past my spoiler — wild speed!";
        if (lower.Contains("drift") || lower.Contains("360"))
            return "Smooth slides! Gwarinpa roundabout curve is built for twin drifts!";
        if (lower.Contains("wuse") || lower.Contains("gwarinpa") || lower.Contains("mabushi"))
            return "Coming in hot past Wuse II — watch the Mabushi flyover split!";
        if (lower.Contains("hello") || lower.Contains("hi ") || lower == "hi" || lower.Contains("yo") || lower.Contains("oya"))
            return "Yo! Radios and chat are live across all FCT districts — oya run am!";

        string[] banter =
        {
            "Watch my slipstream heading onto Nnamdi Azikiwe Expwy!",
            "That dual-carriageway sprint past Sheraton curve is intense tonight!",
            "Saving full Shockwave for the final run past Churchgate Towers!",
            "Abuja night lights + wet asphalt hitting different right now!"
        };
        return banter[UnityEngine.Random.Range(0, banter.Length)];
    }

    static string Sanitize(string input)
    {
        if (string.IsNullOrEmpty(input))
            return "";
        return input.Replace("<", "").Replace(">", "").Trim();
    }
}

public class AbujaRaceChatManager : MonoBehaviour
{
    public static AbujaRaceChatManager Instance { get; private set; }
    public static bool IsTypingChat { get; private set; }

    private struct ChatEntry
    {
        public string sender;
        public string text;
        public Color color;
    }

    private const int MaxVisibleMessages = 5;
    private const float FeedInactivityFadeSeconds = 8f;

    private readonly List<ChatEntry> entries = new List<ChatEntry>();
    private IRaceTextChatTransport transport;
    private LocalSimulatedRaceChatTransport defaultLocalTransport;

    private RectTransform feedPanelRect;
    private CanvasGroup feedCanvasGroup;
    private Text feedText;
    private float feedActivityTimer;

    private GameObject composerPanelObj;
    private RectTransform composerPanelRect;
    private InputField composerInputField;
    private bool composerOpen;

    private static readonly string[] QuickChatPresets =
    {
        "GG!",
        "WATCH OUT!",
        "NITRO ON!",
        "REMATCH?",
        "MEET AT JABI!"
    };

    public static void AttachToCanvas(Canvas canvas, Font font)
    {
        if (canvas == null)
            return;

        AbujaRaceChatManager existing = canvas.GetComponent<AbujaRaceChatManager>();
        if (existing == null)
            existing = canvas.gameObject.AddComponent<AbujaRaceChatManager>();

        Instance = existing;
        existing.EnsureTransport();
        existing.BuildUI(canvas, font);
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        IsTypingChat = false;
        EnsureTransport();
    }

    void OnDestroy()
    {
        IsTypingChat = false;
        if (transport != null)
            transport.OnMessageReceived -= HandleIncomingMessage;
        if (Instance == this)
            Instance = null;
    }

    void EnsureTransport()
    {
        if (transport != null)
            return;

        defaultLocalTransport = new LocalSimulatedRaceChatTransport();
        SetTransport(defaultLocalTransport);
    }

    public void SetTransport(IRaceTextChatTransport customTransport)
    {
        if (transport != null)
            transport.OnMessageReceived -= HandleIncomingMessage;

        transport = customTransport;
        if (transport != null)
            transport.OnMessageReceived += HandleIncomingMessage;
    }

    void BuildUI(Canvas canvas, Font font)
    {
        if (feedPanelRect != null)
            return;

        Font useFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (useFont == null)
            useFont = Font.CreateDynamicFontFromOSFont("Arial", 16);

        // --- 1. NON-INTRUSIVE HUD CHAT FEED (bottom-left above steering controls) ---
        GameObject feedObj = new GameObject("AbujaRaceChatFeed", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        feedObj.transform.SetParent(canvas.transform, false);

        Image feedBg = feedObj.GetComponent<Image>();
        feedBg.color = new Color(0.015f, 0.035f, 0.06f, 0.72f);
        feedBg.raycastTarget = false;

        feedCanvasGroup = feedObj.GetComponent<CanvasGroup>();
        feedCanvasGroup.alpha = 0.92f;
        feedCanvasGroup.blocksRaycasts = false;
        feedCanvasGroup.interactable = false;

        feedPanelRect = feedObj.GetComponent<RectTransform>();
        feedPanelRect.anchorMin = Vector2.zero;
        feedPanelRect.anchorMax = Vector2.zero;
        feedPanelRect.pivot = Vector2.zero;
        feedPanelRect.anchoredPosition = new Vector2(24f, 430f);
        feedPanelRect.sizeDelta = new Vector2(460f, 185f);

        GameObject feedHdrObj = new GameObject("ChatFeedHeader", typeof(RectTransform), typeof(Text));
        feedHdrObj.transform.SetParent(feedObj.transform, false);
        Text hdrTxt = feedHdrObj.GetComponent<Text>();
        hdrTxt.font = useFont;
        hdrTxt.text = "💬 DRIVER TEXT CHAT [Y] • TAP CHAT ON TOP BAR";
        hdrTxt.fontSize = 12;
        hdrTxt.fontStyle = FontStyle.Bold;
        hdrTxt.color = new Color(0.35f, 0.90f, 1.0f);
        hdrTxt.alignment = TextAnchor.UpperLeft;
        hdrTxt.raycastTarget = false;
        RectTransform hdrRt = hdrTxt.GetComponent<RectTransform>();
        hdrRt.anchorMin = Vector2.zero;
        hdrRt.anchorMax = Vector2.one;
        hdrRt.offsetMin = new Vector2(10f, 6f);
        hdrRt.offsetMax = new Vector2(-10f, -6f);

        GameObject feedTxtObj = new GameObject("ChatFeedLines", typeof(RectTransform), typeof(Text));
        feedTxtObj.transform.SetParent(feedObj.transform, false);
        feedText = feedTxtObj.GetComponent<Text>();
        feedText.font = useFont;
        feedText.fontSize = 14;
        feedText.lineSpacing = 1.15f;
        feedText.color = Color.white;
        feedText.alignment = TextAnchor.LowerLeft;
        feedText.supportRichText = true;
        feedText.horizontalOverflow = HorizontalWrapMode.Wrap;
        feedText.verticalOverflow = VerticalWrapMode.Truncate;
        feedText.raycastTarget = false;
        RectTransform ftrt = feedText.GetComponent<RectTransform>();
        ftrt.anchorMin = Vector2.zero;
        ftrt.anchorMax = Vector2.one;
        ftrt.offsetMin = new Vector2(10f, 8f);
        ftrt.offsetMax = new Vector2(-10f, -24f);

        // --- 2. INTERACTIVE CHAT COMPOSER PANEL ---
        composerPanelObj = new GameObject("AbujaChatComposerPanel", typeof(RectTransform), typeof(Image));
        composerPanelObj.transform.SetParent(canvas.transform, false);
        Image compBg = composerPanelObj.GetComponent<Image>();
        compBg.color = new Color(0.02f, 0.055f, 0.09f, 0.96f);

        composerPanelRect = composerPanelObj.GetComponent<RectTransform>();
        composerPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
        composerPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
        composerPanelRect.pivot = new Vector2(0.5f, 0.5f);
        composerPanelRect.anchoredPosition = new Vector2(0f, 70f);
        composerPanelRect.sizeDelta = new Vector2(780f, 174f);

        // Title
        GameObject compTitleObj = new GameObject("ComposerTitle", typeof(RectTransform), typeof(Text));
        compTitleObj.transform.SetParent(composerPanelRect, false);
        Text compTitle = compTitleObj.GetComponent<Text>();
        compTitle.font = useFont;
        compTitle.text = "💬 LIVE RACER CHAT  •  PRESS [ENTER] TO SEND OR [ESC] TO CLOSE";
        compTitle.fontSize = 14;
        compTitle.fontStyle = FontStyle.Bold;
        compTitle.color = new Color(0.45f, 0.92f, 1.0f);
        compTitle.alignment = TextAnchor.MiddleLeft;
        compTitle.raycastTarget = false;
        RectTransform ctrt = compTitle.GetComponent<RectTransform>();
        ctrt.anchorMin = new Vector2(0.5f, 0.5f);
        ctrt.anchorMax = new Vector2(0.5f, 0.5f);
        ctrt.anchoredPosition = new Vector2(-30f, 64f);
        ctrt.sizeDelta = new Vector2(680f, 26f);

        // Close button [X]
        CreateChatButton(composerPanelRect, useFont, "CloseChatBtn", "X", new Vector2(358f, 64f), new Vector2(40f, 30f), 15, new Color(0.55f, 0.14f, 0.16f, 1f), () =>
        {
            SetComposerOpen(false);
        });

        // 5 One-Tap Quick-Chat Chips
        for (int i = 0; i < QuickChatPresets.Length; i++)
        {
            string preset = QuickChatPresets[i];
            float xPos = -296f + i * 148f;
            CreateChatButton(composerPanelRect, useFont, $"QuickChat_{i}", preset, new Vector2(xPos, 20f), new Vector2(138f, 36f), 13, new Color(0.05f, 0.28f, 0.42f, 1f), () =>
            {
                SendPlayerMessage(preset);
                SetComposerOpen(false);
            });
        }

        // InputField Box
        GameObject inputObj = new GameObject("ChatInputField", typeof(RectTransform), typeof(Image), typeof(InputField));
        inputObj.transform.SetParent(composerPanelRect, false);
        Image inputBg = inputObj.GetComponent<Image>();
        inputBg.color = new Color(0.07f, 0.12f, 0.18f, 1f);
        RectTransform inRt = inputObj.GetComponent<RectTransform>();
        inRt.anchorMin = new Vector2(0.5f, 0.5f);
        inRt.anchorMax = new Vector2(0.5f, 0.5f);
        inRt.anchoredPosition = new Vector2(-62f, -40f);
        inRt.sizeDelta = new Vector2(614f, 48f);

        GameObject placeholderObj = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
        placeholderObj.transform.SetParent(inputObj.transform, false);
        Text placeholderText = placeholderObj.GetComponent<Text>();
        placeholderText.font = useFont;
        placeholderText.text = "Type message to racers...";
        placeholderText.fontSize = 18;
        placeholderText.fontStyle = FontStyle.Italic;
        placeholderText.color = new Color(0.55f, 0.65f, 0.72f, 0.85f);
        placeholderText.alignment = TextAnchor.MiddleLeft;
        placeholderText.raycastTarget = false;
        RectTransform phRt = placeholderText.GetComponent<RectTransform>();
        phRt.anchorMin = Vector2.zero;
        phRt.anchorMax = Vector2.one;
        phRt.offsetMin = new Vector2(14f, 4f);
        phRt.offsetMax = new Vector2(-14f, -4f);

        GameObject valueObj = new GameObject("Text", typeof(RectTransform), typeof(Text));
        valueObj.transform.SetParent(inputObj.transform, false);
        Text valueText = valueObj.GetComponent<Text>();
        valueText.font = useFont;
        valueText.fontSize = 18;
        valueText.color = Color.white;
        valueText.alignment = TextAnchor.MiddleLeft;
        valueText.supportRichText = false;
        valueText.raycastTarget = false;
        RectTransform valRt = valueText.GetComponent<RectTransform>();
        valRt.anchorMin = Vector2.zero;
        valRt.anchorMax = Vector2.one;
        valRt.offsetMin = new Vector2(14f, 4f);
        valRt.offsetMax = new Vector2(-14f, -4f);

        composerInputField = inputObj.GetComponent<InputField>();
        composerInputField.targetGraphic = inputBg;
        composerInputField.textComponent = valueText;
        composerInputField.placeholder = placeholderText;
        composerInputField.characterLimit = 90;
        composerInputField.lineType = InputField.LineType.SingleLine;
        composerInputField.onEndEdit.AddListener(val =>
        {
            if (Application.isMobilePlatform && composerOpen && !composerInputField.wasCanceled && !string.IsNullOrWhiteSpace(val))
            {
                SubmitComposerInput();
            }
        });

        // SEND button
        CreateChatButton(composerPanelRect, useFont, "SendChatBtn", "SEND", new Vector2(314f, -40f), new Vector2(118f, 48f), 17, new Color(0.01f, 0.56f, 0.28f, 1f), SubmitComposerInput);

        composerPanelObj.SetActive(false);

        PostSystemMessage("Race lobby text chat connected! Press [Y] or tap CHAT.");
    }

    public void ToggleChatComposer()
    {
        SetComposerOpen(!composerOpen);
    }

    public void SetComposerOpen(bool open)
    {
        if (composerPanelObj == null)
            return;

        composerOpen = open;
        IsTypingChat = open;
        composerPanelObj.SetActive(open);

        if (open)
        {
            composerPanelRect.SetAsLastSibling();
            feedActivityTimer = FeedInactivityFadeSeconds;
            if (feedCanvasGroup != null)
                feedCanvasGroup.alpha = 0.95f;
            if (composerInputField != null)
            {
                composerInputField.text = "";
                composerInputField.Select();
                composerInputField.ActivateInputField();
            }
        }
        else if (composerInputField != null)
        {
            composerInputField.DeactivateInputField();
        }
    }

    void SubmitComposerInput()
    {
        if (composerInputField != null && !string.IsNullOrWhiteSpace(composerInputField.text))
        {
            SendPlayerMessage(composerInputField.text);
            composerInputField.text = "";
        }
        SetComposerOpen(false);
    }

    public void SendPlayerMessage(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            return;

        EnsureTransport();
        transport?.SendMessage("[NG] YOU", rawText);
    }

    public void PostSystemMessage(string text)
    {
        HandleIncomingMessage("[SYSTEM]", text, new Color(0.35f, 0.90f, 1.0f));
    }

    public void PostDriverMessage(string sender, string text, Color nameColor)
    {
        HandleIncomingMessage(sender, text, nameColor);
    }

    void HandleIncomingMessage(string sender, string text, Color nameColor)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        entries.Add(new ChatEntry
        {
            sender = string.IsNullOrEmpty(sender) ? "[RACER]" : sender,
            text = text.Replace("<", "").Replace(">", "").Trim(),
            color = nameColor
        });

        while (entries.Count > MaxVisibleMessages)
            entries.RemoveAt(0);

        feedActivityTimer = FeedInactivityFadeSeconds;
        if (feedCanvasGroup != null)
            feedCanvasGroup.alpha = 0.95f;

        RefreshFeedText();
    }

    void RefreshFeedText()
    {
        if (feedText == null)
            return;

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < entries.Count; i++)
        {
            string hex = ColorUtility.ToHtmlStringRGB(entries[i].color);
            if (i > 0) sb.Append('\n');
            sb.Append($"<color=#{hex}><b>{entries[i].sender}</b></color>: {entries[i].text}");
        }
        feedText.text = sb.ToString();
    }

    void Update()
    {
        defaultLocalTransport?.Tick();

        if (composerOpen)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                SubmitComposerInput();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                SetComposerOpen(false);
                return;
            }
        }
        else if (Input.GetKeyDown(KeyCode.Y) && !RaceProgressTracker.IsCareerMenuActive)
        {
            ToggleChatComposer();
        }

        if (feedCanvasGroup != null)
        {
            if (composerOpen)
            {
                feedCanvasGroup.alpha = 0.95f;
            }
            else if (feedActivityTimer > 0f)
            {
                feedActivityTimer -= Time.unscaledDeltaTime;
                feedCanvasGroup.alpha = Mathf.MoveTowards(feedCanvasGroup.alpha, 0.95f, Time.unscaledDeltaTime * 6f);
            }
            else
            {
                feedCanvasGroup.alpha = Mathf.MoveTowards(feedCanvasGroup.alpha, 0.15f, Time.unscaledDeltaTime * 0.8f);
            }
        }
    }

    static void CreateChatButton(Transform parent, Font font, string name, string label, Vector2 anchoredPos, Vector2 size, int fontSize, Color bgColor, Action onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.color = bgColor;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.82f, 0.92f, 0.88f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());

        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(go.transform, false);
        Text txt = txtObj.GetComponent<Text>();
        txt.font = font;
        txt.text = label;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.raycastTarget = false;

        RectTransform trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(4f, 2f);
        trt.offsetMax = new Vector2(-4f, -2f);
    }
}
