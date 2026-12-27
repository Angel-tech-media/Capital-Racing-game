using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool IsHeld { get; private set; }
    public System.Action OnPressed;
    public System.Action OnReleased;
    public System.Action OnDoubleTap;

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
        IsHeld = true;
        if (bgImage != null)
            bgImage.color = pressedColor;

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
        Release();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Release();
    }

    void OnDisable()
    {
        Release();
    }

    public void Release()
    {
        if (!IsHeld)
            return;

        IsHeld = false;
        if (bgImage != null)
            bgImage.color = baseColor;
        OnReleased?.Invoke();
    }
}

public class MobileTouchControls : MonoBehaviour
{
    public static MobileTouchControls Instance { get; private set; }

    private GameObject controlsRoot;
    private bool visible;
    private bool manualOverrideSet;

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

    private PlayerCarController player;
    private RaceProgressTracker tracker;
    private CameraFollow camFollow;

    public bool IsTouchVisible => visible;

    public static void AttachToCanvas(Canvas canvas, Font font)
    {
        if (canvas == null)
            return;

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

        // --- BOTTOM LEFT: STEER LEFT, STEER RIGHT, DRIFT/360 ---
        Color steerCol = new Color(0.05f, 0.14f, 0.22f, 0.72f);
        Color steerActive = new Color(0.08f, 0.55f, 0.85f, 0.92f);
        steerLeftBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnSteerLeft", "◀", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 184f), new Vector2(158f, 132f), 42, steerCol, steerActive);
        steerRightBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnSteerRight", "▶", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(204f, 184f), new Vector2(158f, 132f), 42, steerCol, steerActive);

        Color driftCol = new Color(0.28f, 0.18f, 0.04f, 0.80f);
        Color driftActive = new Color(1f, 0.65f, 0.08f, 0.96f);
        driftBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnDriftSpin", "DRIFT\n<size=14>2x TAP: 360°</size>", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 328f), new Vector2(195f, 88f), 21, driftCol, driftActive);
        driftBtn.OnDoubleTap = () =>
        {
            EnsureRefs();
            if (player != null && player.controlsEnabled)
                player.TriggerSpin360();
        };

        // --- BOTTOM RIGHT: NITRO / SHOCKWAVE, BRAKE, AUTO/GAS ---
        Color nitroCol = new Color(0.02f, 0.34f, 0.48f, 0.84f);
        Color nitroActive = new Color(0.75f, 0.15f, 1f, 0.98f);
        nitroBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnNitroShock", "⚡ NITRO\n<size=14>2x TAP: SHOCKWAVE</size>", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 184f), new Vector2(200f, 132f), 24, nitroCol, nitroActive);
        nitroBg = nitroBtn.GetComponent<Image>();
        nitroLabel = nitroBtn.GetComponentInChildren<Text>();
        nitroBtn.OnDoubleTap = () =>
        {
            EnsureRefs();
            if (player != null && player.controlsEnabled)
                player.TriggerShockwave();
        };

        Color brakeCol = new Color(0.45f, 0.06f, 0.08f, 0.80f);
        Color brakeActive = new Color(0.92f, 0.15f, 0.18f, 0.96f);
        brakeBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnBrake", "BRAKE", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-246f, 184f), new Vector2(126f, 92f), 20, brakeCol, brakeActive);

        Color gasCol = new Color(0.02f, 0.35f, 0.18f, 0.82f);
        Color gasActive = new Color(0.05f, 0.78f, 0.38f, 0.96f);
        gasBtn = CreateHoldButton(controlsRoot.transform, useFont, "BtnAutoGas", "AUTO: ON", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-246f, 290f), new Vector2(126f, 68f), 16, gasCol, gasActive);
        autoGasBg = gasBtn.GetComponent<Image>();
        autoGasLabel = gasBtn.GetComponentInChildren<Text>();
        gasBtn.OnDoubleTap = () =>
        {
            PlayerCarController.AutoAccelerateMobile = !PlayerCarController.AutoAccelerateMobile;
            UpdateAutoGasButtonText();
        };

        // --- TOP CENTER QUICK ACTION BAR ---
        GameObject topBar = new GameObject("TopTouchActionBar", typeof(RectTransform));
        topBar.transform.SetParent(controlsRoot.transform, false);
        RectTransform barRt = topBar.GetComponent<RectTransform>();
        barRt.anchorMin = new Vector2(0.5f, 1f);
        barRt.anchorMax = new Vector2(0.5f, 1f);
        barRt.pivot = new Vector2(0.5f, 1f);
        barRt.anchoredPosition = new Vector2(105f, -18f);
        barRt.sizeDelta = new Vector2(680f, 52f);

        CreateActionButton(topBar.transform, useFont, "TouchMapBtn", "MAP", new Vector2(-294f, 0f), new Vector2(78f, 44f), () => { EnsureRefs(); tracker?.ToggleFullScreenMap(); });
        CreateActionButton(topBar.transform, useFont, "TouchCamBtn", "CAM", new Vector2(-210f, 0f), new Vector2(78f, 44f), () => { EnsureRefs(); camFollow?.ToggleCameraView(); });
        CreateActionButton(topBar.transform, useFont, "TouchChatBtn", "CHAT", new Vector2(-126f, 0f), new Vector2(78f, 44f), () => { AbujaRaceChatManager.Instance?.ToggleChatComposer(); });
        CreateActionButton(topBar.transform, useFont, "TouchJumpBtn", "JUMP", new Vector2(-42f, 0f), new Vector2(78f, 44f), () => { EnsureRefs(); player?.TeleportToBridge(); });
        CreateActionButton(topBar.transform, useFont, "TouchSkyBtn", "SKY", new Vector2(42f, 0f), new Vector2(78f, 44f), () => { EnsureRefs(); player?.CycleTimeOfDay(); });
        CreateActionButton(topBar.transform, useFont, "TouchRadioBtn", "RADIO", new Vector2(126f, 0f), new Vector2(78f, 44f), () => { AbujaRadioManager.Instance?.CycleStation(1); });
        CreateActionButton(topBar.transform, useFont, "TouchGarageBtn", "GARAGE", new Vector2(210f, 0f), new Vector2(78f, 44f), () => { AbujaRush.UI.AbujaIntroAndGarageUI.EnsureInstance().ToggleGarage(); });
        CreateActionButton(topBar.transform, useFont, "TouchPauseBtn", "PAUSE", new Vector2(294f, 0f), new Vector2(78f, 44f), () => { EnsureRefs(); tracker?.TogglePauseFromUI(); });

        if (!manualOverrideSet)
        {
            visible = Application.isMobilePlatform;
        }
        controlsRoot.SetActive(visible);
        if (visible)
            PlayerCarController.AutoAccelerateMobile = true;
        UpdateAutoGasButtonText();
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

        float steer = 0f;
        if (steerLeftBtn != null && steerLeftBtn.IsHeld) steer -= 1f;
        if (steerRightBtn != null && steerRightBtn.IsHeld) steer += 1f;
        steer = Mathf.Clamp(steer * AbujaRush.Core.AbujaGameSettings.TouchSensitivity, -1.25f, 1.25f);

        bool brake = brakeBtn != null && brakeBtn.IsHeld;
        bool drift = driftBtn != null && driftBtn.IsHeld;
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
        img.color = new Color(0.04f, 0.12f, 0.18f, 0.86f);

        Button b = go.GetComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.04f, 0.12f, 0.18f, 0.86f);
        cb.highlightedColor = new Color(0.06f, 0.35f, 0.45f, 0.95f);
        cb.pressedColor = new Color(0.02f, 0.65f, 0.42f, 1f);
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
