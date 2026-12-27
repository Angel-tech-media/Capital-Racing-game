using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Asphalt-style Tap-to-Steer mobile & editor touch controls built on Unity 6 Input System (EnhancedTouch).
/// - Whole left/right screen halves steer left/right (auto-accelerate enabled)
/// - Bottom-left circular Drift / Brake button (hold while steering to drift)
/// - Bottom-right circular Nitro button with live fuel ring (tap = boost, timing tap = perfect boost, 2x tap full = shockwave)
/// </summary>
public class MobileTouchControls : MonoBehaviour
{
    public static MobileTouchControls Instance { get; private set; }

    [Header("Tap to Steer Tuning")]
    [Range(0.5f, 2.0f)] public float steerSensitivity = 1.0f;
    [Range(4f, 25f)] public float steerRampSpeed = 12f;
    public bool autoAccelerate = true;
    public bool hapticOnPress = true;

    private GameObject controlsRoot;
    private bool visible;
    private bool manualOverrideSet;

    private Image leftZoneGlow;
    private Image rightZoneGlow;
    private Text leftHintText;
    private Text rightHintText;

    private RectTransform driftBtnRect;
    private Image driftRingImg;
    private Image driftFillImg;

    private RectTransform nitroBtnRect;
    private Image nitroFuelRing;
    private Image nitroFillImg;
    private Text nitroLabel;

    private PlayerCarController player;
    private RaceProgressTracker tracker;
    private CameraFollow camFollow;

    private float smoothedSteerInput;
    private float nitroTapStartTime = -10f;
    private float lastNitroTapTime = -10f;
    private bool wasDriftHeld;
    private bool wasNitroHeld;

    private static Sprite cachedCircleSprite;
    private static Sprite cachedRingSprite;

    public bool IsTouchVisible => visible;

    public static void AttachToCanvas(Canvas canvas, Font font)
    {
        if (canvas == null)
            return;

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject evObj = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Object.DontDestroyOnLoad(evObj);
        }

        MobileTouchControls existing = canvas.GetComponent<MobileTouchControls>();
        if (existing == null)
            existing = canvas.gameObject.AddComponent<MobileTouchControls>();

        Instance = existing;
        existing.BuildUI(canvas, font);
    }

    void OnEnable()
    {
        if (!EnhancedTouchSupport.enabled)
            EnhancedTouchSupport.Enable();
    }

    public void SetTouchVisible(bool show, bool isUserToggle = true)
    {
        if (isUserToggle)
            manualOverrideSet = true;
        visible = show;
        if (controlsRoot != null)
        {
            controlsRoot.SetActive(show);
            if (show)
                controlsRoot.transform.SetAsLastSibling();
        }

        PlayerCarController.AutoAccelerateMobile = show && autoAccelerate;
    }

    public void ToggleVisibility()
    {
        SetTouchVisible(!visible, true);
    }

    void BuildUI(Canvas canvas, Font font)
    {
        if (controlsRoot != null)
            return;

        if (!EnhancedTouchSupport.enabled)
            EnhancedTouchSupport.Enable();

        Font useFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color emerald = new Color(0.18f, 0.86f, 0.52f, 1f);
        Color darkBg = new Color(0.05f, 0.08f, 0.11f, 0.86f);

        controlsRoot = new GameObject("AsphaltTapToSteerHUD", typeof(RectTransform));
        controlsRoot.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = controlsRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        // Subtle Left/Right screen-half hold glow & hints (no arrows, no gas pedal)
        leftZoneGlow = CreateScreenHalfOverlay(controlsRoot.transform, "LeftHalfGlow", new Vector2(0f, 0f), new Vector2(0.5f, 1f));
        rightZoneGlow = CreateScreenHalfOverlay(controlsRoot.transform, "RightHalfGlow", new Vector2(0.5f, 0f), new Vector2(1f, 1f));
        leftHintText = CreateFloatingHint(controlsRoot.transform, useFont, "Hold to steer left", new Vector2(0.22f, 0.50f));
        rightHintText = CreateFloatingHint(controlsRoot.transform, useFont, "Hold to steer right", new Vector2(0.78f, 0.50f));

        // --- BOTTOM LEFT: LARGE CIRCULAR DRIFT / BRAKE BUTTON ---
        GameObject driftObj = new GameObject("BtnDriftBrake", typeof(RectTransform), typeof(Image));
        driftObj.transform.SetParent(controlsRoot.transform, false);
        driftBtnRect = driftObj.GetComponent<RectTransform>();
        driftBtnRect.anchorMin = new Vector2(0f, 0f);
        driftBtnRect.anchorMax = new Vector2(0f, 0f);
        driftBtnRect.pivot = new Vector2(0.5f, 0.5f);
        driftBtnRect.anchoredPosition = new Vector2(130f, 130f);
        driftBtnRect.sizeDelta = new Vector2(156f, 156f);
        driftFillImg = driftObj.GetComponent<Image>();
        driftFillImg.sprite = GetCircleSprite();
        driftFillImg.color = darkBg;
        driftFillImg.raycastTarget = false;

        GameObject driftRingObj = new GameObject("DriftRing", typeof(RectTransform), typeof(Image));
        driftRingObj.transform.SetParent(driftBtnRect, false);
        RectTransform drRt = driftRingObj.GetComponent<RectTransform>();
        drRt.anchorMin = Vector2.zero; drRt.anchorMax = Vector2.one; drRt.offsetMin = Vector2.zero; drRt.offsetMax = Vector2.zero;
        driftRingImg = driftRingObj.GetComponent<Image>();
        driftRingImg.sprite = GetRingSprite();
        driftRingImg.color = emerald;
        driftRingImg.raycastTarget = false;

        CreateButtonText(driftBtnRect, useFont, "≈≈", 44, new Vector2(0f, 6f), Color.white);
        CreateButtonText(driftBtnRect, useFont, "Drift / Rev", 16, new Vector2(0f, -94f), new Color(0.85f, 0.92f, 0.90f));

        // --- BOTTOM RIGHT: LARGE CIRCULAR NITRO BUTTON WITH RADIAL FUEL RING ---
        GameObject nitroObj = new GameObject("BtnNitro", typeof(RectTransform), typeof(Image));
        nitroObj.transform.SetParent(controlsRoot.transform, false);
        nitroBtnRect = nitroObj.GetComponent<RectTransform>();
        nitroBtnRect.anchorMin = new Vector2(1f, 0f);
        nitroBtnRect.anchorMax = new Vector2(1f, 0f);
        nitroBtnRect.pivot = new Vector2(0.5f, 0.5f);
        nitroBtnRect.anchoredPosition = new Vector2(-130f, 130f);
        nitroBtnRect.sizeDelta = new Vector2(156f, 156f);
        nitroFillImg = nitroObj.GetComponent<Image>();
        nitroFillImg.sprite = GetCircleSprite();
        nitroFillImg.color = darkBg;
        nitroFillImg.raycastTarget = false;

        GameObject nitroBgRing = new GameObject("NitroBgRing", typeof(RectTransform), typeof(Image));
        nitroBgRing.transform.SetParent(nitroBtnRect, false);
        RectTransform nbr = nitroBgRing.GetComponent<RectTransform>();
        nbr.anchorMin = Vector2.zero; nbr.anchorMax = Vector2.one; nbr.offsetMin = Vector2.zero; nbr.offsetMax = Vector2.zero;
        Image nbrImg = nitroBgRing.GetComponent<Image>();
        nbrImg.sprite = GetRingSprite();
        nbrImg.color = new Color(0.35f, 0.35f, 0.38f, 0.55f);
        nbrImg.raycastTarget = false;

        GameObject nitroRingObj = new GameObject("NitroFuelRing", typeof(RectTransform), typeof(Image));
        nitroRingObj.transform.SetParent(nitroBtnRect, false);
        RectTransform nrr = nitroRingObj.GetComponent<RectTransform>();
        nrr.anchorMin = Vector2.zero; nrr.anchorMax = Vector2.one; nrr.offsetMin = Vector2.zero; nrr.offsetMax = Vector2.zero;
        nitroFuelRing = nitroRingObj.GetComponent<Image>();
        nitroFuelRing.sprite = GetRingSprite();
        nitroFuelRing.type = Image.Type.Filled;
        nitroFuelRing.fillMethod = Image.FillMethod.Radial360;
        nitroFuelRing.fillOrigin = (int)Image.Origin360.Top;
        nitroFuelRing.fillClockwise = true;
        nitroFuelRing.color = emerald;
        nitroFuelRing.raycastTarget = false;

        nitroLabel = CreateButtonText(nitroBtnRect, useFont, "⚡", 46, new Vector2(0f, 4f), emerald);
        CreateButtonText(nitroBtnRect, useFont, "Nitro", 16, new Vector2(0f, -94f), new Color(0.85f, 0.92f, 0.90f));

        // --- TOP RIGHT: CLEAN CIRCULAR PAUSE (EXIT TO MENU) BUTTON + CAM ---
        CreateTopCircleButton(controlsRoot.transform, useFont, "TouchPauseBtn", "||", new Vector2(-54f, -54f), 74f, emerald, () =>
        {
            EnsureRefs();
            if (tracker != null)
                tracker.TogglePauseFromUI();
            else if (AbujaRush.Core.AbujaCorridorMenuController.Instance != null)
                AbujaRush.Core.AbujaCorridorMenuController.Instance.SetMenuOpen(true);
        });
        CreateTopCircleButton(controlsRoot.transform, useFont, "TouchCamBtn", "CAM", new Vector2(-144f, -54f), 62f, new Color(0.184f, 0.42f, 1f), () => { EnsureRefs(); camFollow?.ToggleCameraView(); });

        if (!manualOverrideSet)
            visible = Application.isMobilePlatform;
        controlsRoot.SetActive(visible);
        PlayerCarController.AutoAccelerateMobile = visible && autoAccelerate;
    }

    void EnsureRefs()
    {
        if (player == null) player = Object.FindFirstObjectByType<PlayerCarController>();
        if (tracker == null) tracker = Object.FindFirstObjectByType<RaceProgressTracker>();
        if (camFollow == null) camFollow = Object.FindFirstObjectByType<CameraFollow>();
    }

    void Update()
    {
        if (!AbujaRaceChatManager.IsTypingChat && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            ToggleVisibility();

        EnsureRefs();
        if (player == null)
            return;

        if (visible && controlsRoot != null && !controlsRoot.activeSelf)
        {
            controlsRoot.SetActive(true);
            controlsRoot.transform.SetAsLastSibling();
        }

        if (!visible || !player.controlsEnabled || Time.timeScale <= 0.01f)
        {
            player.SetTouchInputs(0f, 0f, false, false, false);
            return;
        }

        PlayerCarController.AutoAccelerateMobile = autoAccelerate;

        bool leftHeld = false;
        bool rightHeld = false;
        bool driftButtonHeld = false;
        bool nitroButtonHeld = false;
        bool nitroJustPressed = false;

        float halfW = Screen.width * 0.5f;

        // 1. Unity 6 Input System Multi-Touch (Android / iOS / Touchscreens)
        foreach (var touch in Touch.activeTouches)
        {
            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                continue;

            Vector2 pos = touch.screenPosition;
            if (pos.y > Screen.height * 0.84f)
                continue;

            if (IsInsideCircle(driftBtnRect, pos))
            {
                driftButtonHeld = true;
            }
            else if (IsInsideCircle(nitroBtnRect, pos))
            {
                nitroButtonHeld = true;
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                    nitroJustPressed = true;
            }
            else
            {
                if (pos.x < halfW) leftHeld = true;
                else rightHeld = true;
            }
        }

        // 2. Unity Editor Mouse Testing Fallback (hold left/right half or buttons with mouse)
        if (Touch.activeTouches.Count == 0 && Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            Vector2 pos = Mouse.current.position.ReadValue();
            if (pos.y <= Screen.height * 0.84f)
            {
                if (IsInsideCircle(driftBtnRect, pos))
                    driftButtonHeld = true;
                else if (IsInsideCircle(nitroBtnRect, pos))
                {
                    nitroButtonHeld = true;
                    if (Mouse.current.leftButton.wasPressedThisFrame)
                        nitroJustPressed = true;
                }
                else
                {
                    if (pos.x < halfW) leftHeld = true;
                    else rightHeld = true;
                }
            }
        }

        // Haptics & Nitro Timing / Shockwave
        if (driftButtonHeld && !wasDriftHeld && hapticOnPress)
            AbujaRush.Core.AbujaHaptics.PulseTap();
        wasDriftHeld = driftButtonHeld;

        if (nitroJustPressed)
        {
            if (hapticOnPress) AbujaRush.Core.AbujaHaptics.PulseNitro();
            float now = Time.unscaledTime;

            // Double-tap on full bar -> Shockwave
            if (now - lastNitroTapTime < 0.36f && player.NitroPercent >= 0.90f)
            {
                if (hapticOnPress) AbujaRush.Core.AbujaHaptics.PulseShockwave();
                player.TriggerShockwave();
                lastNitroTapTime = -10f;
            }
            // Timing tap while Nitro is active -> Perfect Nitro Boost
            else if (player.IsNitroActive && (now - nitroTapStartTime) >= 0.25f && (now - nitroTapStartTime) <= 0.75f)
            {
                if (hapticOnPress) AbujaRush.Core.AbujaHaptics.PulseShockwave();
                player.TriggerPerfectNitro();
            }
            else if (!player.IsNitroActive)
            {
                nitroTapStartTime = now;
            }
            lastNitroTapTime = now;
        }
        wasNitroHeld = nitroButtonHeld;

        // Smooth Tap-to-Steer response
        float targetSteer = 0f;
        if (leftHeld && !rightHeld) targetSteer = -1f;
        else if (rightHeld && !leftHeld) targetSteer = 1f;

        smoothedSteerInput = Mathf.MoveTowards(smoothedSteerInput, targetSteer * steerSensitivity, steerRampSpeed * Time.unscaledDeltaTime);

        // Hold Drift/Rev while steering at speed = Drift; hold Drift/Rev straight or slow = Brake / Reverse
        bool isSteering = Mathf.Abs(smoothedSteerInput) > 0.12f;
        bool drift = driftButtonHeld && isSteering && player.ForwardSpeed > 8f;
        bool brake = driftButtonHeld && !drift;

        player.SetTouchInputs(smoothedSteerInput, autoAccelerate ? 1f : 0f, brake, drift, nitroButtonHeld);

        // Update Visual Glows & Nitro Fuel Ring
        if (leftZoneGlow != null) leftZoneGlow.color = leftHeld ? new Color(0.18f, 0.86f, 0.52f, 0.10f) : Color.clear;
        if (rightZoneGlow != null) rightZoneGlow.color = rightHeld ? new Color(0.18f, 0.86f, 0.52f, 0.10f) : Color.clear;
        if (leftHintText != null) leftHintText.color = new Color(1f, 1f, 1f, leftHeld ? 0.65f : 0.22f);
        if (rightHintText != null) rightHintText.color = new Color(1f, 1f, 1f, rightHeld ? 0.65f : 0.22f);

        if (driftFillImg != null)
            driftFillImg.color = driftButtonHeld ? new Color(0.12f, 0.45f, 0.28f, 0.94f) : new Color(0.05f, 0.08f, 0.11f, 0.86f);
        if (nitroFillImg != null)
            nitroFillImg.color = nitroButtonHeld ? new Color(0.12f, 0.36f, 0.58f, 0.94f) : new Color(0.05f, 0.08f, 0.11f, 0.86f);

        if (nitroFuelRing != null)
        {
            nitroFuelRing.fillAmount = Mathf.Clamp01(player.NitroPercent);
            if (player.IsShockwaveActive)
                nitroFuelRing.color = new Color(0.78f, 0.25f, 1f, 1f);
            else if (player.IsNitroActive)
                nitroFuelRing.color = new Color(0.20f, 0.85f, 1f, 1f);
            else
                nitroFuelRing.color = new Color(0.18f, 0.86f, 0.52f, 1f);
        }
    }

    static bool IsInsideCircle(RectTransform rt, Vector2 screenPos)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy)
            return false;
        Vector2 localPos;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out localPos))
            return false;
        float radius = Mathf.Min(rt.rect.width, rt.rect.height) * 0.58f;
        return localPos.sqrMagnitude <= radius * radius;
    }

    static Image CreateScreenHalfOverlay(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.color = Color.clear;
        img.raycastTarget = false;
        return img;
    }

    static Text CreateFloatingHint(Transform parent, Font font, string text, Vector2 anchor)
    {
        GameObject go = new GameObject("Hint", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(320f, 44f);
        Text t = go.GetComponent<Text>();
        t.font = font; t.text = text; t.fontSize = 20; t.fontStyle = FontStyle.Bold;
        t.color = new Color(1f, 1f, 1f, 0.22f); t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        return t;
    }

    static void CreateTopCircleButton(Transform parent, Font font, string name, string label, Vector2 anchoredPos, float size, Color ringColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos; rt.sizeDelta = new Vector2(size, size);
        Image bg = go.GetComponent<Image>();
        bg.sprite = GetCircleSprite();
        bg.color = new Color(0.08f, 0.11f, 0.15f, 0.88f);
        go.GetComponent<Button>().onClick.AddListener(onClick);

        GameObject ring = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        ring.transform.SetParent(rt, false);
        RectTransform rrt = ring.GetComponent<RectTransform>();
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = Vector2.zero; rrt.offsetMax = Vector2.zero;
        Image rImg = ring.GetComponent<Image>();
        rImg.sprite = GetRingSprite();
        rImg.color = ringColor;
        rImg.raycastTarget = false;

        CreateButtonText(rt, font, label, size > 70f ? 24 : 15, Vector2.zero, Color.white);
    }

    static Text CreateButtonText(Transform parent, Font font, string content, int fontSize, Vector2 offset, Color color)
    {
        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(parent, false);
        Text txt = txtObj.GetComponent<Text>();
        txt.font = font; txt.text = content; txt.fontSize = fontSize; txt.fontStyle = FontStyle.Bold;
        txt.color = color; txt.alignment = TextAnchor.MiddleCenter; txt.raycastTarget = false;
        RectTransform trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.anchoredPosition = offset;
        trt.sizeDelta = new Vector2(180f, 50f);
        return txt;
    }

    static Sprite GetCircleSprite()
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;
        const int s = 128;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        float r = s * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        return cachedCircleSprite;
    }

    static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;
        const int s = 128;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        float rOuter = s * 0.5f;
        float rInner = rOuter - 9f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(rOuter, rOuter));
                float a = Mathf.Clamp01(rOuter - d) * Mathf.Clamp01(d - rInner);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
        return cachedRingSprite;
    }
}
