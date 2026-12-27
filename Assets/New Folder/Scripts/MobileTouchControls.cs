using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool IsHeld => heldPointers.Count > 0;
    public bool releaseOnExit = false;
    public System.Action OnPressed;
    public System.Action OnReleased;
    public System.Action OnDoubleTap;

    private readonly HashSet<int> heldPointers = new HashSet<int>();
    private float lastTapTime = -10f;
    private Image bgImage;
    private Color baseColor;
    private Color pressedColor;

    public void InitializeVisuals(Image image, Color normal, Color active)
    {
        bgImage = image;
        baseColor = normal;
        pressedColor = active;
        if (bgImage != null)
            bgImage.color = baseColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        heldPointers.Add(eventData.pointerId);
        if (bgImage != null)
            bgImage.color = pressedColor;

        AbujaRush.Core.AbujaHaptics.PulseTap();

        if (Time.unscaledTime - lastTapTime < 0.36f)
        {
            OnDoubleTap?.Invoke();
            lastTapTime = -10f;
        }
        else
        {
            lastTapTime = Time.unscaledTime;
        }

        OnPressed?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        heldPointers.Remove(eventData.pointerId);
        if (heldPointers.Count == 0)
            Release();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!releaseOnExit)
            return;
        heldPointers.Remove(eventData.pointerId);
        if (heldPointers.Count == 0)
            Release();
    }

    void OnDisable()
    {
        Release();
    }

    public void Release()
    {
        bool wasHeld = heldPointers.Count > 0;
        heldPointers.Clear();
        if (bgImage != null)
            bgImage.color = baseColor;
        if (wasHeld)
            OnReleased?.Invoke();
    }
}

public class MobileTouchControls : MonoBehaviour
{
    public static MobileTouchControls Instance { get; private set; }

    private GameObject controlsRoot;
    private bool visible;
    private bool manualOverrideSet;

    private TouchHoldButton wholeLeftSteerZone;
    private TouchHoldButton wholeRightSteerZone;
    private TouchHoldButton steerLeftBtn;
    private TouchHoldButton steerRightBtn;
    private TouchHoldButton driftBtn;
    private TouchHoldButton nitroBtn;
    private TouchHoldButton brakeBtn;
    private TouchHoldButton gasBtn;

    private Image nitroBg;
    private Text nitroLabel;
    private Text autoGasLabel;
    private Image autoGasBg;
    private Text steerModeLabel;
    private Image steerModeBg;

    private PlayerCarController player;
    private RaceProgressTracker tracker;
    private CameraFollow camFollow;

    public bool IsTouchVisible => visible;

    public static void AttachToCanvas(Canvas canvas, Font font)
    {
        if (canvas == null)
            return;

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject evObj = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Object.DontDestroyOnLoad(evObj);
        }

        MobileTouchControls existing = canvas.GetComponent<MobileTouchControls>();
        if (existing == null)
            existing = canvas.gameObject.AddComponent<MobileTouchControls>();

        Instance = existing;
        existing.BuildUI(canvas, font);
    }

    public void SetTouchVisible(bool show, bool isUserToggle = true)
    {
        if (isUserToggle)
            manualOverrideSet = true;
        visible = show;
        if (controlsRoot != null)
            controlsRoot.SetActive(show);

        if (show)
            PlayerCarController.AutoAccelerateMobile = true;
        else
            PlayerCarController.AutoAccelerateMobile = false;

        UpdateAutoGasButtonText();
        UpdateSteerModeVisuals();
    }

    public void ToggleVisibility()
    {
        SetTouchVisible(!visible, true);
    }

    void BuildUI(Canvas canvas, Font font)
    {
        if (controlsRoot != null)
            return;

        Font useFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        controlsRoot = new GameObject("AsphaltMobileTouchControls", typeof(RectTransform));
        controlsRoot.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = controlsRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        // Ensure touch layer sits above background HUD text without blocking Pause / Career overlays created later
        // (Pause, Career, and Scoreboard panels are children at higher sibling index)

        // --- ASPHALT WHOLE-SCREEN LEFT / RIGHT STEERING ZONES (behind all action buttons) ---
        Color zoneIdle = new Color(0f, 0f, 0f, 0f);
        Color zoneActive = new Color(0.18f, 0.42f, 1f, 0.08f);
        wholeLeftSteerZone = CreateFullZoneButton(controlsRoot.transform, "WholeLeftSteerZone", new Vector2(0f, 0f), new Vector2(0.5f, 1f), zoneIdle, zoneActive);
        wholeRightSteerZone = CreateFullZoneButton(controlsRoot.transform, "WholeRightSteerZone", new Vector2(0.5f, 0f), new Vector2(1f, 1f), zoneIdle, zoneActive);

        // --- BOTTOM LEFT: VISUAL CHEVRONS + DRIFT/360 ---
        Color steerCol = new Color(0.05f, 0.14f, 0.22f, 0.56f);
        Color steerActive = new Color(0.08f, 0.55f, 0.85f, 0.90f);
        steerLeftBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnSteerLeft", "◀", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 184f), new Vector2(138f, 118f), 40, steerCol, steerActive);
        steerRightBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnSteerRight", "▶", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(184f, 184f), new Vector2(138f, 118f), 40, steerCol, steerActive);

        Color driftCol = new Color(0.28f, 0.18f, 0.04f, 0.80f);
        Color driftActive = new Color(1f, 0.65f, 0.08f, 0.96f);
        driftBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnDriftSpin", "DRIFT\n<size=14>2x TAP: 360°</size>", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 316f), new Vector2(195f, 84f), 21, driftCol, driftActive);
        driftBtn.OnDoubleTap = () =>
        {
            EnsureRefs();
            if (player != null && player.controlsEnabled)
            {
                AbujaRush.Core.AbujaHaptics.PulseDriftStart();
                player.TriggerSpin360();
            }
        };

        // --- BOTTOM RIGHT: NITRO / SHOCKWAVE, BRAKE, AUTO/GAS, STEER MODE ---
        Color nitroCol = new Color(0.02f, 0.34f, 0.48f, 0.84f);
        Color nitroActive = new Color(0.75f, 0.15f, 1f, 0.98f);
        nitroBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnNitroShock", "⚡ NITRO\n<size=14>2x TAP: SHOCKWAVE</size>", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 184f), new Vector2(200f, 132f), 24, nitroCol, nitroActive);
        nitroBg = nitroBtn.GetComponent<Image>();
        nitroLabel = nitroBtn.GetComponentInChildren<Text>();
        nitroBtn.OnPressed = () => AbujaRush.Core.AbujaHaptics.PulseNitro();
        nitroBtn.OnDoubleTap = () =>
        {
            EnsureRefs();
            if (player != null && player.controlsEnabled)
            {
                AbujaRush.Core.AbujaHaptics.PulseShockwave();
                player.TriggerShockwave();
            }
        };

        Color brakeCol = new Color(0.45f, 0.06f, 0.08f, 0.80f);
        Color brakeActive = new Color(0.92f, 0.15f, 0.18f, 0.96f);
        brakeBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnBrake", "BRAKE\n<size=11>+SIDE: DRIFT</size>", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-246f, 184f), new Vector2(134f, 92f), 19, brakeCol, brakeActive);

        Color gasCol = new Color(0.02f, 0.35f, 0.18f, 0.82f);
        Color gasActive = new Color(0.05f, 0.78f, 0.38f, 0.96f);
        gasBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnAutoGas", "AUTO: ON", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-246f, 290f), new Vector2(134f, 62f), 15, gasCol, gasActive);
        autoGasBg = gasBtn.GetComponent<Image>();
        autoGasLabel = gasBtn.GetComponentInChildren<Text>();
        gasBtn.gameObject.SetActive(false); // Managed cleanly in Pause / Settings to keep driving HUD uncluttered
        gasBtn.OnDoubleTap = () =>
        {
            PlayerCarController.AutoAccelerateMobile = !PlayerCarController.AutoAccelerateMobile;
            UpdateAutoGasButtonText();
        };

        // --- CLEAN TOP-RIGHT GRAPHITE HUD BAR (ONLY MAP, CAM, PAUSE) ---
        GameObject topBar = new GameObject("TopTouchActionBar", typeof(RectTransform));
        topBar.transform.SetParent(controlsRoot.transform, false);
        RectTransform barRt = topBar.GetComponent<RectTransform>();
        barRt.anchorMin = new Vector2(1f, 1f);
        barRt.anchorMax = new Vector2(1f, 1f);
        barRt.pivot = new Vector2(1f, 1f);
        barRt.anchoredPosition = new Vector2(-22f, -18f);
        barRt.sizeDelta = new Vector2(280f, 48f);

        CreateActionButton(topBar.transform, useFont, "TouchMapBtn", "MAP", new Vector2(-94f, 0f), new Vector2(84f, 44f), () => { EnsureRefs(); tracker?.ToggleFullScreenMap(); });
        CreateActionButton(topBar.transform, useFont, "TouchCamBtn", "CAM", new Vector2(-2f, 0f), new Vector2(84f, 44f), () => { EnsureRefs(); camFollow?.ToggleCameraView(); });
        CreateActionButton(topBar.transform, useFont, "TouchPauseBtn", "PAUSE", new Vector2(90f, 0f), new Vector2(88f, 44f), () => { EnsureRefs(); tracker?.TogglePauseFromUI(); });

        if (!manualOverrideSet)
        {
            visible = Application.isMobilePlatform;
        }
        controlsRoot.SetActive(visible);
        if (visible)
            PlayerCarController.AutoAccelerateMobile = true;
        UpdateAutoGasButtonText();
        UpdateSteerModeVisuals();
    }

    void CreateSteerModeToggle(Transform parent, Font font)
    {
        GameObject go = new GameObject("BtnSteerMode", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-30f, 326f);
        rt.sizeDelta = new Vector2(200f, 44f);

        steerModeBg = go.GetComponent<Image>();
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = steerModeBg;
        btn.onClick.AddListener(() =>
        {
            AbujaRush.Core.AbujaHaptics.PulseTap();
            AbujaRush.Core.AbujaGameSettings.SetTiltSteerEnabled(!PlayerCarController.TiltSteerEnabled);
            UpdateSteerModeVisuals();
        });
        steerModeLabel = CreateButtonText(go.transform, font, "STEER: TOUCH", 14);
        go.SetActive(false); // Controlled cleanly from Main Menu & Pause Settings to keep driving HUD uncluttered
    }

    void UpdateSteerModeVisuals()
    {
        bool tilt = PlayerCarController.TiltSteerEnabled;
        if (steerModeLabel != null)
            steerModeLabel.text = tilt ? "STEER: TILT (GYRO)" : "STEER: TOUCH SIDES";
        if (steerModeBg != null)
            steerModeBg.color = tilt ? new Color(0.18f, 0.42f, 1f, 0.88f) : new Color(0.07f, 0.12f, 0.24f, 0.84f);

        if (wholeLeftSteerZone != null) wholeLeftSteerZone.gameObject.SetActive(!tilt);
        if (wholeRightSteerZone != null) wholeRightSteerZone.gameObject.SetActive(!tilt);
        if (steerLeftBtn != null) steerLeftBtn.gameObject.SetActive(!tilt);
        if (steerRightBtn != null) steerRightBtn.gameObject.SetActive(!tilt);
    }

    void UpdateAutoGasButtonText()
    {
        if (autoGasLabel != null)
        {
            autoGasLabel.text = PlayerCarController.AutoAccelerateMobile
                ? "AUTO: ON\n<size=11>2x: MANUAL</size>"
                : "HOLD GAS\n<size=11>2x: AUTO</size>";
        }
        if (autoGasBg != null)
        {
            autoGasBg.color = PlayerCarController.AutoAccelerateMobile
                ? new Color(0.02f, 0.42f, 0.22f, 0.86f)
                : new Color(0.08f, 0.24f, 0.14f, 0.80f);
        }
    }

    void EnsureRefs()
    {
        if (player == null)
            player = Object.FindFirstObjectByType<PlayerCarController>();
        if (tracker == null)
            tracker = Object.FindFirstObjectByType<RaceProgressTracker>();
        if (camFollow == null)
            camFollow = Object.FindFirstObjectByType<CameraFollow>();
    }

    void Update()
    {
        // PC preview toggle hotkey [H]
        if (!AbujaRaceChatManager.IsTypingChat && Input.GetKeyDown(KeyCode.H))
        {
            ToggleVisibility();
        }

        EnsureRefs();
        if (player == null)
            return;

        if (!visible || !player.controlsEnabled || Time.timeScale <= 0.01f)
        {
            player.SetTouchInputs(0f, 0f, false, false, false);
            return;
        }

        if (wholeLeftSteerZone != null && wholeLeftSteerZone.gameObject.activeSelf == PlayerCarController.TiltSteerEnabled)
            UpdateSteerModeVisuals();

        float steer = 0f;
        if (PlayerCarController.TiltSteerEnabled)
        {
            float tiltX = Input.acceleration.x;
            if (Mathf.Abs(tiltX) > 0.07f)
                steer = Mathf.Clamp(tiltX * 2.2f * AbujaRush.Core.AbujaGameSettings.TouchSensitivity, -1.25f, 1.25f);
        }
        else
        {
            bool leftHeld = (steerLeftBtn != null && steerLeftBtn.IsHeld) || (wholeLeftSteerZone != null && wholeLeftSteerZone.IsHeld);
            bool rightHeld = (steerRightBtn != null && steerRightBtn.IsHeld) || (wholeRightSteerZone != null && wholeRightSteerZone.IsHeld);

            // Direct multi-touch screen-half fallback so sliding/multi-finger touches never drop steering
            if (Input.touchCount > 0 && EventSystem.current != null)
            {
                float halfW = Screen.width * 0.5f;
                for (int t = 0; t < Input.touchCount; t++)
                {
                    Touch touch = Input.GetTouch(t);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        continue;
                    // Ignore touches over top HUD bar or bottom-right Brake/Nitro/Drift buttons
                    if (touch.position.y > Screen.height * 0.82f)
                        continue;
                    if (brakeBtn != null && RectTransformUtility.RectangleContainsScreenPoint(brakeBtn.GetComponent<RectTransform>(), touch.position))
                        continue;
                    if (nitroBtn != null && RectTransformUtility.RectangleContainsScreenPoint(nitroBtn.GetComponent<RectTransform>(), touch.position))
                        continue;
                    if (driftBtn != null && RectTransformUtility.RectangleContainsScreenPoint(driftBtn.GetComponent<RectTransform>(), touch.position))
                        continue;

                    if (touch.position.x < halfW) leftHeld = true;
                    else rightHeld = true;
                }
            }

            if (leftHeld && !rightHeld) steer -= 1f;
            if (rightHeld && !leftHeld) steer += 1f;
            steer = Mathf.Clamp(steer * AbujaRush.Core.AbujaGameSettings.TouchSensitivity, -1.25f, 1.25f);
        }

        bool rawBrake = brakeBtn != null && brakeBtn.IsHeld;
        // Asphalt mechanic: holding Brake while touching Left/Right (or tilting) initiates a drift in that direction
        bool asphaltBrakeDrift = rawBrake && Mathf.Abs(steer) > 0.15f && player.ForwardSpeed > 6f;
        bool drift = (driftBtn != null && driftBtn.IsHeld) || asphaltBrakeDrift;
        bool brake = rawBrake && !asphaltBrakeDrift;
        bool nitro = nitroBtn != null && nitroBtn.IsHeld;
        float throttle = (gasBtn != null && gasBtn.IsHeld) ? 1f : 0f;

        player.SetTouchInputs(steer, throttle, brake, drift, nitro);

        // Pulse Nitro touch pad purple when Shockwave is ready
        if (nitroBg != null && !nitro)
        {
            bool shockReady = player.NitroPercent >= 0.30f;
            if (player.IsShockwaveActive)
                nitroBg.color = new Color(0.75f, 0.15f, 1f, 0.95f);
            else if (shockReady)
                nitroBg.color = Color.Lerp(new Color(0.02f, 0.34f, 0.48f, 0.84f), new Color(0.55f, 0.12f, 0.85f, 0.90f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
            else
                nitroBg.color = new Color(0.02f, 0.34f, 0.48f, 0.84f);
        }
    }

    static TouchHoldButton CreateFullZoneButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color normalColor, Color pressedColor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TouchHoldButton));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.color = normalColor;
        img.raycastTarget = true;

        TouchHoldButton btn = go.GetComponent<TouchHoldButton>();
        btn.InitializeVisuals(img, normalColor, pressedColor);
        return btn;
    }

    static TouchHoldButton CreateHoldButton(Transform parent, Font font, string name, string label, Vector2 anchor, Vector2 pivot, Vector2 anchoredPos, Vector2 size, int fontSize, Color normalColor, Color pressedColor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TouchHoldButton));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.color = normalColor;
        img.raycastTarget = true;

        TouchHoldButton btn = go.GetComponent<TouchHoldButton>();
        btn.InitializeVisuals(img, normalColor, pressedColor);

        CreateButtonText(go.transform, font, label, fontSize);
        return btn;
    }

    static void CreateActionButton(Transform parent, Font font, string name, string label, Vector2 anchoredPos, Vector2 size, UnityEngine.Events.UnityAction onClick)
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
        img.color = new Color(0.11f, 0.13f, 0.17f, 0.90f); // Graphite pill

        Button b = go.GetComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.11f, 0.13f, 0.17f, 0.90f);
        cb.highlightedColor = new Color(0.18f, 0.42f, 1f, 0.95f);
        cb.pressedColor = new Color(0.18f, 0.42f, 1f, 1f);
        b.colors = cb;
        b.onClick.AddListener(onClick);

        CreateButtonText(go.transform, font, label, 15);
    }

    static Text CreateButtonText(Transform parent, Font font, string content, int fontSize)
    {
        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(parent, false);
        Text txt = txtObj.GetComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.supportRichText = true;
        txt.raycastTarget = false;

        RectTransform trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(4f, 4f);
        trt.offsetMax = new Vector2(-4f, -4f);
        return txt;
    }
}
