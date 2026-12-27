using UnityEngine;
using UnityEngine.UI;

public class RaceProgressTracker : MonoBehaviour
{
    public PlayerCarController player;
    public Rigidbody playerRigidbody;
    public Text hudText;
    public Text centerText;
    public Text bottomHudText;
    public Text speedText;
    public int checkpointCount = 9;
    public float countdownSeconds = 3f;
    public KeyCode resetKey = KeyCode.R;

    public static float CircuitLengthMeters = 6100.0f;
    public static RaceBootstrap.RaceCourseMode CurrentCourseMode = RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM;
    public static float CurrentPlayerProgressDistance { get; private set; }
    public static bool IsCareerMenuActive { get; private set; }
    static bool IsAirportCorridor => AbujaRealGisData.IsLoaded && AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _);

    private Vector3 startPosition;
    private Quaternion startRotation;
    private int nextCheckpointIndex;
    private int lastProgressWpIdx;
    private float elapsedTime;
    private float countdownTimer;
    private float finishedTime;
    private bool raceFinished;
    private bool raceStarted;
    private bool careerMenuOpen;
    private bool careerRewardPaid;
    private int careerCredits;
    private int careerUnlockedEvent;
    private int careerLastReward;
    private RaceBootstrap.RaceCourseMode selectedCareerEvent;
    private float checkpointBannerTimer;
    private string lastCheckpointMessage = "";
    private RivalCarAI[] rivals;

    private static float[] cumulativeWaypointDistances;
    private static RaceBootstrap.RaceCourseMode waypointDistanceMode;

    // UI & System Managers
    private float maxSpeedKmh;
    private int finalFinishRank = 1;
    private bool beatBestRecord;
    private float[] rivalFinishTimes = new float[5];
    private RectTransform scoreboardPanelRect;
    private Text scoreboardTitleText;
    private Text scoreboardTableText;
    private Text scoreboardFooterText;
    private VoiceCommsManager voiceComms;
    private AsphaltArcadeManager arcadeManager;
    private AbujaRadioManager radioManager;
    private bool nitroCalloutPlayed;

    // uGUI Career / Graphite Hub Overlay UI
    private RectTransform careerMenuPanelRect;
    private int activeMenuTab; // 0 = Race, 1 = Multiplayer & Challenges, 2 = Garage & Settings
    private GameObject careerTabRaceRoot;
    private GameObject careerTabMultiRoot;
    private GameObject careerTabSettingsRoot;
    private Image[] careerTabBgs;
    private Text careerHeaderStatsText;
    private Text multiStatusText;
    private Text multiChallengeBtnText;
    private Text multiLanJoinBtnText;
    private InputField multiRoomCodeInput;
    private Text settingsSteerText;
    private Text settingsHapticsText;
    private Text settingsGraphicsText;
    private Text garageCarTitleText;
    private RectTransform[] garageStatFills;
    private Button[] careerEventButtons;
    private Image[] careerEventButtonBgs;
    private Text[] careerEventButtonTexts;
    private Text careerTimeToggleText;
    private Text careerLiveryToggleText;
    private Text careerTouchToggleText;

    // Graphical Asphalt Nitro Bar UI
    private RectTransform nitroBarContainerRect;
    private RectTransform nitroBarFillRect;
    private Image nitroBarFillImage;
    private Text nitroBarStatusText;

    private static readonly RaceBootstrap.RaceCourseMode[] CareerEventModes =
    {
        RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift,
        RaceBootstrap.RaceCourseMode.BanexToKadoSprint,
        RaceBootstrap.RaceCourseMode.JabiLakeSprint_1_57KM,
        RaceBootstrap.RaceCourseMode.AbujaCBDSprint_1_65KM,
        RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM
    };

    private static readonly string[] CareerEventNames =
    {
        "LIFE CAMP ROUNDABOUT  •  DRIFT LOOP  •  1.18 KM",
        "BANEX JUNCTION TO KADO  •  SPRINT  •  1.35 KM",
        "JABI LAKE WATERFRONT  •  SPRINT  •  1.92 KM",
        "ABUJA CBD CORE  •  SPRINT  •  1.45 KM",
        "ABUJA GRAND CIRCUIT  •  6.10 KM"
    };

    // Full-Screen Holographic Map & In-Game Pause Menu
    private bool isFullScreenMap;
    private bool isGamePaused;
    private RectTransform pauseMenuPanelRect;
    private Text pauseMenuOptionsText;
    private RectTransform roadMapPanelRt;
    private RectTransform roadMapCanvasRt;
    private RectTransform roadMapHeaderBgRt;
    private RectTransform roadMapAccentRt;
    private Text roadMapTitleText;
    private Button scoreboardRaceAgainBtn;
    private Button scoreboardCareerBtn;

    public void ToggleFullScreenMap()
    {
        isFullScreenMap = !isFullScreenMap;
        ApplyMapSizing(isFullScreenMap);
    }

    public void TogglePauseFromUI()
    {
        TogglePauseGame();
    }

    public void RestartRaceFromUI()
    {
        if (isGamePaused)
            TogglePauseGame();
        ResetRace();
    }

    public void OpenCareerMenuFromUI()
    {
        if (isGamePaused)
            TogglePauseGame();
        if (Application.CanStreamedLevelBeLoaded("AbujaCorridor"))
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("AbujaCorridor");
            return;
        }
        OpenCareerMenu();
    }

    public void Initialize(
        PlayerCarController racePlayer,
        Text raceHudText,
        int raceCheckpointCount
    )
    {
        player = racePlayer;
        if (racePlayer != null)
            playerRigidbody = racePlayer.GetComponent<Rigidbody>();
        hudText = raceHudText;
        checkpointCount = raceCheckpointCount > 0 ? raceCheckpointCount : RaceBootstrap.GrandLoopCheckpoints.Length;

        if (racePlayer != null)
        {
            startPosition = racePlayer.transform.position;
            startRotation = racePlayer.transform.rotation;
        }
    }

    void Start()
    {
        countdownTimer = countdownSeconds;
        rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);
        RaceBootstrap.SyncExistingCheckpointsAndRivals();
        EnsureVoiceComms();
        EnsureAsphaltArcade();
        EnsureRadioSystem();
        EnsureTrackWaypointsDistance();

        careerCredits = PlayerPrefs.GetInt("AbujaStreetRace_CareerCredits", 2500);
        RivalCarAI.ActiveDifficulty = (RivalCarAI.DifficultyLevel)Mathf.Clamp(PlayerPrefs.GetInt("AbujaStreetRace_Difficulty", 1), 0, 2);
        careerUnlockedEvent = CareerEventModes.Length - 1;
        if (RaceBootstrap.AutoStartFromCorridor)
        {
            RaceBootstrap.AutoStartFromCorridor = false;
            selectedCareerEvent = RaceBootstrap.ActiveCourseMode;
            StartCareerEvent();
            if (MobileTouchControls.Instance != null)
                MobileTouchControls.Instance.SetTouchVisible(true, false);
            return;
        }

        selectedCareerEvent = RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM;
        careerMenuOpen = true;
        IsCareerMenuActive = true;
        Time.timeScale = 0f;

        if (player != null)
        {
            Vector3[] initWps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(selectedCareerEvent);
            if (initWps != null && initWps.Length >= 2)
            {
                Vector3 p0 = initWps[0];
                p0.y = RaceWorldBuilder.GetRoadSurfaceY(p0.x, p0.z, 0f) + 0.67f;
                Vector3 fwd = initWps[1] - initWps[0];
                fwd.y = 0f;
                Quaternion rot = fwd.sqrMagnitude > 0.01f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : player.transform.rotation;
                player.ResetCar(p0, rot);
                startPosition = p0;
                startRotation = rot;
            }
            player.controlsEnabled = false;
        }

        EnsureCareerMenuUI();
        UpdateCareerMenuUI();
    }

    public static void EnsureTrackWaypointsDistance()
    {
        Vector3[] waypoints = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(CurrentCourseMode);
        if (cumulativeWaypointDistances != null &&
            cumulativeWaypointDistances.Length == waypoints.Length &&
            waypointDistanceMode == CurrentCourseMode)
            return;

        cumulativeWaypointDistances = new float[waypoints.Length];
        Vector3 prev = waypoints.Length > 0 ? waypoints[0] : Vector3.zero;
        float sum = 0f;
        for (int i = 0; i < waypoints.Length; i++)
        {
            Vector3 cur = waypoints[i];
            sum += Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(prev.x, prev.z));
            cumulativeWaypointDistances[i] = sum;
            prev = cur;
        }
        waypointDistanceMode = CurrentCourseMode;
    }

    void EnsureRadioSystem()
    {
        if (radioManager == null)
        {
            radioManager = Object.FindFirstObjectByType<AbujaRadioManager>();
            if (radioManager == null)
            {
                GameObject rObj = new GameObject("AbujaRadioManager");
                radioManager = rObj.AddComponent<AbujaRadioManager>();
            }
        }

        if (hudText != null && hudText.canvas != null)
        {
            radioManager.EnsureRadioUI(hudText.canvas, hudText.font);
        }
    }

    void EnsureAsphaltArcade()
    {
        if (arcadeManager == null)
        {
            arcadeManager = Object.FindFirstObjectByType<AsphaltArcadeManager>();
            if (arcadeManager == null)
            {
                GameObject arcObj = new GameObject("AsphaltArcadeManager");
                arcadeManager = arcObj.AddComponent<AsphaltArcadeManager>();
            }
        }
        arcadeManager.EnsureWorldArcadeObjects();
    }

    void EnsureVoiceComms()
    {
        if (voiceComms == null)
        {
            voiceComms = Object.FindFirstObjectByType<VoiceCommsManager>();
            if (voiceComms == null)
            {
                GameObject vcObj = new GameObject("VoiceCommsManager");
                voiceComms = vcObj.AddComponent<VoiceCommsManager>();
            }
        }

        if (hudText != null && hudText.canvas != null)
        {
            voiceComms.EnsureVoiceUI(hudText.canvas, hudText.font);
        }
    }

    void Update()
    {
        RaceWorldBuilder.EnsureCleanWorld();
        RaceBootstrap.SyncExistingCheckpointsAndRivals();
        if (rivals == null || rivals.Length == 0)
            rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);

        EnsureVoiceComms();
        EnsureAsphaltArcade();
        EnsureRadioSystem();
        EnsureAbujaRoadMapUI();
        UpdateAbujaRoadMapUI();

        if (careerMenuOpen)
        {
            if (player != null)
                player.controlsEnabled = false;
            Time.timeScale = 0f;
            EnsureCareerMenuUI();
            UpdateCareerMenuUI();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                StartCareerEvent();
            return;
        }

        if (!AbujaRaceChatManager.IsTypingChat)
        {
            // Hotkey [M] to toggle Full-Screen Holographic GPS Map
            if (Input.GetKeyDown(KeyCode.M))
            {
                isFullScreenMap = !isFullScreenMap;
                ApplyMapSizing(isFullScreenMap);
            }

            // Hotkey [ESC] to toggle In-Game Pause Menu
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                TogglePauseGame();
            }
        }

        if (isGamePaused)
        {
            UpdatePauseMenuUI();
            return;
        }

        if (!raceStarted)
            UpdateCountdown();
        else if (!raceFinished)
            elapsedTime += Time.deltaTime;

        if (player != null && !raceFinished)
        {
            CurrentPlayerProgressDistance = CalculatePlayerProgressDistance();

            if (player.SpeedKmh > maxSpeedKmh)
                maxSpeedKmh = player.SpeedKmh;

            if (player.IsNitroActive && !nitroCalloutPlayed && voiceComms != null)
            {
                nitroCalloutPlayed = true;
                voiceComms.TriggerCallout(
                    "RIVAL_1",
                    "[ABJ] EAGLE-1",
                    "Contact! Player 1 just lit up Nitro Boost on Independence Avenue — match his pace!",
                    new Color(0.2f, 1f, 0.55f),
                    3.5f
                );
            }
        }

        // Record rival finish times when they cross the 6.46 km loop
        if (rivals == null || rivals.Length == 0)
            rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);

        if (rivals != null)
        {
            for (int i = 0; i < Mathf.Min(rivals.Length, rivalFinishTimes.Length); i++)
            {
                if (rivals[i] != null && rivalFinishTimes[i] <= 0f && rivals[i].TrackProgressDistance >= CircuitLengthMeters - 30f)
                {
                    rivalFinishTimes[i] = elapsedTime;
                }
            }
        }

        if (checkpointBannerTimer > 0f)
            checkpointBannerTimer -= Time.deltaTime;

        if (!AbujaRaceChatManager.IsTypingChat)
        {
            if (Input.GetKeyDown(resetKey) || (raceFinished && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))))
                ResetRace();

            if (raceFinished && Input.GetKeyDown(KeyCode.C))
                OpenCareerMenu();
        }

        if (player != null && player.transform.position.y < RaceWorldBuilder.GetAbujaGroundHeight(player.transform.position.x, player.transform.position.z) - 10f)
            ResetRace();

        UpdateHud();
        UpdateAbujaRoadMapUI();
        UpdateScoreboardUI();
    }

    void EnsureCareerMenuUI()
    {
        if (hudText == null || hudText.canvas == null)
            return;

        if (careerMenuPanelRect != null)
        {
            if (careerMenuPanelRect.gameObject.activeSelf != careerMenuOpen)
                careerMenuPanelRect.gameObject.SetActive(careerMenuOpen);
            if (careerMenuOpen)
                careerMenuPanelRect.SetAsLastSibling();
            return;
        }

        Transform canvasTransform = hudText.canvas.transform;
        Transform existing = canvasTransform.Find("AbujaCareerMenuPanel");
        if (existing != null)
            Destroy(existing.gameObject);

        Font font = hudText.font != null ? hudText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject backdropObj = new GameObject("AbujaCareerMenuPanel", typeof(RectTransform), typeof(Image));
        backdropObj.transform.SetParent(canvasTransform, false);
        backdropObj.GetComponent<Image>().color = new Color(0.045f, 0.055f, 0.075f, 0.94f); // Deep Graphite backdrop

        careerMenuPanelRect = backdropObj.GetComponent<RectTransform>();
        careerMenuPanelRect.anchorMin = Vector2.zero;
        careerMenuPanelRect.anchorMax = Vector2.one;
        careerMenuPanelRect.offsetMin = Vector2.zero;
        careerMenuPanelRect.offsetMax = Vector2.zero;

        // Asphalt / NFS Keyart Full-Screen Backdrop behind the Graphite Menu Card
        Texture2D keyartTex = Resources.Load<Texture2D>("city_race_keyart");
        if (keyartTex != null)
        {
            GameObject keyBg = new GameObject("CityRaceKeyartBg", typeof(RectTransform), typeof(RawImage));
            keyBg.transform.SetParent(careerMenuPanelRect, false);
            RectTransform krt = keyBg.GetComponent<RectTransform>();
            krt.anchorMin = Vector2.zero; krt.anchorMax = Vector2.one; krt.offsetMin = Vector2.zero; krt.offsetMax = Vector2.zero;
            RawImage kraw = keyBg.GetComponent<RawImage>();
            kraw.texture = keyartTex;
            kraw.color = new Color(1f, 1f, 1f, 0.32f);
        }

        // Matte Graphite Card + Gunmetal Frame
        CreateMapRect(careerMenuPanelRect, "GraphiteBorder", Vector2.zero, new Vector2(1068f, 648f), new Color(0.18f, 0.22f, 0.29f, 0.98f));
        RectTransform card = CreateMapRect(careerMenuPanelRect, "CareerCard", Vector2.zero, new Vector2(1060f, 640f), new Color(0.095f, 0.11f, 0.145f, 0.99f));

        // Street Graffiti Header Banner
        RectTransform headerRect = CreateMapRect(card, "CareerHeaderBar", new Vector2(0f, 276f), new Vector2(1040f, 72f), new Color(0.13f, 0.15f, 0.20f, 1f));
        Texture2D graffitiTex = Resources.Load<Texture2D>("Graffiti/graffiti_aso_speed") ?? Resources.Load<Texture2D>("Graffiti/graffiti_abuja_kings");
        if (graffitiTex != null)
        {
            GameObject grafObj = new GameObject("GraffitiBanner", typeof(RectTransform), typeof(RawImage));
            grafObj.transform.SetParent(headerRect, false);
            RectTransform grt = grafObj.GetComponent<RectTransform>();
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            RawImage raw = grafObj.GetComponent<RawImage>();
            raw.texture = graffitiTex;
            raw.color = new Color(1f, 1f, 1f, 0.34f);
            raw.uvRect = new Rect(0f, 0.25f, 1f, 0.50f);
        }
        CreateMapRect(headerRect, "HeaderAccentStripe", new Vector2(0f, -34f), new Vector2(1040f, 4f), new Color(0.184f, 0.42f, 1f, 1f));
        CreateMapLabel(headerRect, font, "CAPITAL RACING GAME  •  ABUJA RUSH", new Vector2(0f, 6f), new Vector2(980f, 44f), 25, Color.white, FontStyle.Bold);
        careerHeaderStatsText = CreateMapLabel(card, font, "", new Vector2(0f, 224f), new Vector2(960f, 30f), 16, new Color(0.68f, 0.78f, 0.96f), FontStyle.Bold);

        // Clean 3-Tab Navigation Bar
        careerTabBgs = new Image[3];
        string[] tabNames = { "1. RACE", "2. MULTIPLAYER & CHALLENGES", "3. GARAGE & SETTINGS" };
        for (int t = 0; t < 3; t++)
        {
            int tabIdx = t;
            Button tBtn = CreateMenuButton(card, font, $"MenuTab_{t}", tabNames[t], new Vector2(-335f + t * 335f, 186f), new Vector2(320f, 40f), 15, new Color(0.13f, 0.16f, 0.22f, 1f), () =>
            {
                AbujaRush.Core.AbujaHaptics.PulseTap();
                activeMenuTab = tabIdx;
                UpdateCareerMenuUI();
            });
            careerTabBgs[t] = tBtn.GetComponent<Image>();
        }

        // --- TAB 0: RACE ---
        careerTabRaceRoot = new GameObject("TabRaceRoot", typeof(RectTransform));
        careerTabRaceRoot.transform.SetParent(card, false);
        RectTransform raceRt = careerTabRaceRoot.GetComponent<RectTransform>();
        raceRt.anchorMin = Vector2.zero; raceRt.anchorMax = Vector2.one; raceRt.offsetMin = Vector2.zero; raceRt.offsetMax = Vector2.zero;

        careerEventButtons = new Button[CareerEventModes.Length];
        careerEventButtonBgs = new Image[CareerEventModes.Length];
        careerEventButtonTexts = new Text[CareerEventModes.Length];

        for (int i = 0; i < CareerEventModes.Length; i++)
        {
            int idx = i;
            Button btn = CreateMenuButton(
                careerTabRaceRoot.transform,
                font,
                $"CareerEventBtn_{i}",
                RaceBootstrap.GetCourseTitle(CareerEventModes[idx]),
                new Vector2(0f, 126f - i * 54f),
                new Vector2(960f, 46f),
                17,
                new Color(0.13f, 0.15f, 0.20f, 0.98f),
                () =>
                {
                    AbujaRush.Core.AbujaHaptics.PulseTap();
                    selectedCareerEvent = CareerEventModes[idx];
                    UpdateCareerMenuUI();
                },
                TextAnchor.MiddleLeft
            );
            careerEventButtons[i] = btn;
            careerEventButtonBgs[i] = btn.GetComponent<Image>();
            careerEventButtonTexts[i] = btn.GetComponentInChildren<Text>();
        }

        Button timeBtn = CreateMenuButton(careerTabRaceRoot.transform, font, "CareerTimeBtn", "SKY: SUNSET", new Vector2(-335f, -158f), new Vector2(305f, 44f), 14, new Color(0.15f, 0.18f, 0.25f, 1f), () =>
        {
            if (player != null) { player.CycleTimeOfDay(); UpdateCareerMenuUI(); }
        });
        careerTimeToggleText = timeBtn.GetComponentInChildren<Text>();

        Button livBtn = CreateMenuButton(careerTabRaceRoot.transform, font, "CareerLiveryBtn", "CAR: SUPER EAGLES", new Vector2(0f, -158f), new Vector2(305f, 44f), 14, new Color(0.15f, 0.18f, 0.25f, 1f), () =>
        {
            if (player != null) { player.CycleLivery(); UpdateCareerMenuUI(); }
        });
        careerLiveryToggleText = livBtn.GetComponentInChildren<Text>();

        Button diffBtn = CreateMenuButton(careerTabRaceRoot.transform, font, "CareerDiffBtn", "AI: NORMAL", new Vector2(335f, -158f), new Vector2(305f, 44f), 14, new Color(0.15f, 0.18f, 0.25f, 1f), () =>
        {
            int nextDiff = (((int)RivalCarAI.ActiveDifficulty) + 1) % 3;
            RivalCarAI.ActiveDifficulty = (RivalCarAI.DifficultyLevel)nextDiff;
            PlayerPrefs.SetInt("AbujaStreetRace_Difficulty", nextDiff);
            PlayerPrefs.Save();
            UpdateCareerMenuUI();
        });
        careerDiffToggleText = diffBtn.GetComponentInChildren<Text>();

        CreateMenuButton(careerTabRaceRoot.transform, font, "CareerStartRaceBtn", "▶   START RACE", new Vector2(-190f, -234f), new Vector2(360f, 60f), 20, new Color(0.184f, 0.42f, 1f, 1f), StartCareerEvent);
        CreateMenuButton(careerTabRaceRoot.transform, font, "CareerGeoJsonCorridorBtn", "★  NEW GEOJSON MAP (SANI ABACHA)", new Vector2(205f, -234f), new Vector2(390f, 60f), 17, new Color(0.02f, 0.52f, 0.30f, 1f), () =>
        {
            AbujaRush.Core.AbujaHaptics.PulseTap();
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene("AbujaCorridor");
        });

        // --- TAB 1: MULTIPLAYER & CHALLENGES ---
        careerTabMultiRoot = new GameObject("TabMultiRoot", typeof(RectTransform));
        careerTabMultiRoot.transform.SetParent(card, false);
        RectTransform multiRt = careerTabMultiRoot.GetComponent<RectTransform>();
        multiRt.anchorMin = Vector2.zero; multiRt.anchorMax = Vector2.one; multiRt.offsetMin = Vector2.zero; multiRt.offsetMax = Vector2.zero;

        var mp = AbujaRush.Core.AbujaMultiplayerManager.EnsureInstance();
        mp.StartLanDiscovery();

        multiStatusText = CreateMapLabel(multiRt, font, mp.StatusMessage, new Vector2(0f, 128f), new Vector2(960f, 38f), 18, new Color(0.35f, 0.85f, 1f), FontStyle.Bold);

        Button chalBtn = CreateMenuButton(careerTabMultiRoot.transform, font, "MultiChallengeBtn", $"CHALLENGE: {mp.GetChallengeLabel()}", new Vector2(-245f, 68f), new Vector2(465f, 48f), 16, new Color(0.15f, 0.18f, 0.26f, 1f), () =>
        {
            mp.CycleChallengeType();
            UpdateCareerMenuUI();
        });
        multiChallengeBtnText = chalBtn.GetComponentInChildren<Text>();

        CreateMenuButton(careerTabMultiRoot.transform, font, "MultiHostLanBtn", "HOST WI-FI / HOTSPOT RACE", new Vector2(245f, 68f), new Vector2(465f, 48f), 16, new Color(0.184f, 0.42f, 1f, 1f), () =>
        {
            mp.HostLanRace((int)selectedCareerEvent);
            UpdateCareerMenuUI();
        });

        Button joinLanBtn = CreateMenuButton(careerTabMultiRoot.transform, font, "MultiJoinLanBtn", "SCANNING WI-FI / HOTSPOT ROOMS...", new Vector2(0f, 4f), new Vector2(955f, 48f), 16, new Color(0.12f, 0.22f, 0.18f, 1f), () =>
        {
            if (mp.DiscoveredRooms.Count > 0)
            {
                var rm = mp.DiscoveredRooms[0];
                selectedCareerEvent = (RaceBootstrap.RaceCourseMode)Mathf.Clamp(rm.courseIndex, 0, CareerEventModes.Length - 1);
                mp.JoinLanRoom(rm);
                UpdateCareerMenuUI();
            }
        });
        multiLanJoinBtnText = joinLanBtn.GetComponentInChildren<Text>();

        // Online Room Code input + Host/Join Online
        GameObject inputObj = new GameObject("MultiCodeInput", typeof(RectTransform), typeof(Image), typeof(InputField));
        inputObj.transform.SetParent(careerTabMultiRoot.transform, false);
        RectTransform irt = inputObj.GetComponent<RectTransform>();
        irt.anchoredPosition = new Vector2(-245f, -66f);
        irt.sizeDelta = new Vector2(280f, 46f);
        inputObj.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.11f, 1f);
        multiRoomCodeInput = inputObj.GetComponent<InputField>();
        RectTransform inputRt = inputObj.GetComponent<RectTransform>();
        Text ph = CreateMapLabel(inputRt, font, "ROOM CODE (e.g. A7K2)", Vector2.zero, new Vector2(260f, 36f), 15, new Color(0.55f, 0.60f, 0.70f), FontStyle.Italic);
        Text txt = CreateMapLabel(inputRt, font, "", Vector2.zero, new Vector2(260f, 36f), 18, Color.white, FontStyle.Bold);
        multiRoomCodeInput.placeholder = ph;
        multiRoomCodeInput.textComponent = txt;

        CreateMenuButton(careerTabMultiRoot.transform, font, "MultiHostOnlineBtn", "HOST ONLINE", new Vector2(45f, -66f), new Vector2(220f, 46f), 15, new Color(0.16f, 0.24f, 0.38f, 1f), () =>
        {
            mp.HostOnlineRace((int)selectedCareerEvent);
            UpdateCareerMenuUI();
        });
        CreateMenuButton(careerTabMultiRoot.transform, font, "MultiJoinOnlineBtn", "JOIN ONLINE CODE", new Vector2(285f, -66f), new Vector2(220f, 46f), 15, new Color(0.14f, 0.32f, 0.26f, 1f), () =>
        {
            mp.JoinOnlineRace(multiRoomCodeInput != null ? multiRoomCodeInput.text : "");
            UpdateCareerMenuUI();
        });

        CreateMenuButton(careerTabMultiRoot.transform, font, "MultiDisconnectBtn", "GO OFFLINE", new Vector2(-245f, -142f), new Vector2(260f, 46f), 15, new Color(0.32f, 0.14f, 0.16f, 1f), () =>
        {
            mp.Disconnect();
            UpdateCareerMenuUI();
        });
        CreateMenuButton(careerTabMultiRoot.transform, font, "MultiStartRaceBtn", "▶   ENTER TRACK WITH ROOM", new Vector2(145f, -142f), new Vector2(460f, 54f), 19, new Color(0.184f, 0.42f, 1f, 1f), StartCareerEvent);
        CreateMapLabel(multiRt, font, "Tip: Turn on one phone's Hotspot, connect the second phone, tap HOST on one & JOIN on the other!", new Vector2(0f, -226f), new Vector2(960f, 34f), 14, new Color(0.75f, 0.82f, 0.90f), FontStyle.Normal);

        // --- TAB 2: ASPHALT-STYLE 3D GARAGE SHOWROOM & SETTINGS ---
        careerTabSettingsRoot = new GameObject("TabSettingsRoot", typeof(RectTransform));
        careerTabSettingsRoot.transform.SetParent(card, false);
        RectTransform setRt = careerTabSettingsRoot.GetComponent<RectTransform>();
        setRt.anchorMin = Vector2.zero; setRt.anchorMax = Vector2.one; setRt.offsetMin = Vector2.zero; setRt.offsetMax = Vector2.zero;

        var showroom = AbujaRush.UI.AbujaGarageShowroom.EnsureInstance();

        // Left: Live 3D Rotating Car Preview
        CreateMapRect(setRt, "ShowroomFrame", new Vector2(-215f, 36f), new Vector2(538f, 260f), new Color(0.184f, 0.42f, 1f, 0.90f));
        GameObject carPreviewObj = new GameObject("ShowroomCarPreview", typeof(RectTransform), typeof(RawImage));
        carPreviewObj.transform.SetParent(setRt, false);
        RectTransform prt = carPreviewObj.GetComponent<RectTransform>();
        prt.anchoredPosition = new Vector2(-215f, 36f);
        prt.sizeDelta = new Vector2(530f, 252f);
        RawImage previewRaw = carPreviewObj.GetComponent<RawImage>();
        previewRaw.texture = showroom.ShowroomTexture;

        // Right: Car Title + Asphalt Stat Bars
        garageCarTitleText = CreateMapLabel(setRt, font, showroom.GetCarTitle(), new Vector2(265f, 144f), new Vector2(410f, 44f), 20, Color.white, FontStyle.Bold);
        string[] statLabels = { "TOP SPEED", "ACCELERATION", "HANDLING", "NITRO BOOST" };
        garageStatFills = new RectTransform[4];
        for (int s = 0; s < 4; s++)
        {
            float sy = 96f - s * 46f;
            CreateMapLabel(setRt, font, statLabels[s], new Vector2(265f, sy + 14f), new Vector2(390f, 22f), 13, new Color(0.70f, 0.78f, 0.92f), FontStyle.Bold);
            CreateMapRect(setRt, $"StatBg_{s}", new Vector2(265f, sy - 6f), new Vector2(390f, 14f), new Color(0.06f, 0.08f, 0.12f, 1f));
            RectTransform fill = CreateMapRect(setRt, $"StatFill_{s}", new Vector2(265f, sy - 6f), new Vector2(390f, 14f), new Color(0.184f, 0.42f, 1f, 1f));
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(70f, sy - 6f);
            garageStatFills[s] = fill;
        }

        // Car Selector Buttons
        CreateMenuButton(careerTabSettingsRoot.transform, font, "GaragePrevCarBtn", "◀  PREV CAR", new Vector2(-345f, -124f), new Vector2(245f, 46f), 16, new Color(0.15f, 0.18f, 0.26f, 1f), () =>
        {
            AbujaRush.Core.AbujaHaptics.PulseTap();
            showroom.SelectCar(showroom.SelectedCarIndex - 1, player);
            UpdateCareerMenuUI();
        });
        CreateMenuButton(careerTabSettingsRoot.transform, font, "GarageNextCarBtn", "NEXT CAR  ▶", new Vector2(-85f, -124f), new Vector2(245f, 46f), 16, new Color(0.184f, 0.42f, 1f, 1f), () =>
        {
            AbujaRush.Core.AbujaHaptics.PulseTap();
            showroom.SelectCar(showroom.SelectedCarIndex + 1, player);
            UpdateCareerMenuUI();
        });
        CreateMenuButton(careerTabSettingsRoot.transform, font, "GarageDriveBtn", "▶  DRIVE THIS CAR", new Vector2(265f, -124f), new Vector2(390f, 46f), 17, new Color(0.02f, 0.52f, 0.30f, 1f), StartCareerEvent);

        // Bottom Settings Row
        Button steerBtn = CreateMenuButton(careerTabSettingsRoot.transform, font, "SetSteerBtn", "STEER: TOUCH SIDES", new Vector2(-370f, -206f), new Vector2(235f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            AbujaRush.Core.AbujaGameSettings.SetTiltSteerEnabled(!PlayerCarController.TiltSteerEnabled);
            UpdateCareerMenuUI();
        });
        settingsSteerText = steerBtn.GetComponentInChildren<Text>();

        Button hapBtn = CreateMenuButton(careerTabSettingsRoot.transform, font, "SetHapticsBtn", "HAPTICS: ON", new Vector2(-125f, -206f), new Vector2(225f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            AbujaRush.Core.AbujaGameSettings.SetHapticsEnabled(!AbujaRush.Core.AbujaGameSettings.HapticsEnabled);
            if (AbujaRush.Core.AbujaGameSettings.HapticsEnabled) AbujaRush.Core.AbujaHaptics.PulseTap();
            UpdateCareerMenuUI();
        });
        settingsHapticsText = hapBtn.GetComponentInChildren<Text>();

        Button touchBtn = CreateMenuButton(careerTabSettingsRoot.transform, font, "CareerTouchBtn", "TOUCH HUD: OFF", new Vector2(120f, -206f), new Vector2(225f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            MobileTouchControls.Instance?.ToggleVisibility();
            UpdateCareerMenuUI();
        });
        careerTouchToggleText = touchBtn.GetComponentInChildren<Text>();

        Button gfxBtn = CreateMenuButton(careerTabSettingsRoot.transform, font, "SetGfxBtn", "GRAPHICS: MEDIUM", new Vector2(365f, -206f), new Vector2(235f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            int nextP = ((int)AbujaRush.Core.AbujaGameSettings.ActivePreset + 1) % 3;
            AbujaRush.Core.AbujaGameSettings.ApplyGraphicsPreset((AbujaRush.Core.AbujaGameSettings.GraphicsPreset)nextP);
            UpdateCareerMenuUI();
        });
        settingsGraphicsText = gfxBtn.GetComponentInChildren<Text>();

        CreateMapLabel(card, font, "Made by Angel Tech & Media.  •  Made in Nigeria  •  © OpenStreetMap contributors", new Vector2(0f, -295f), new Vector2(1020f, 28f), 13, new Color(0.64f, 0.70f, 0.78f), FontStyle.Normal);

        careerMenuPanelRect.gameObject.SetActive(careerMenuOpen);
        if (careerMenuOpen)
            careerMenuPanelRect.SetAsLastSibling();
    }

    void UpdateCareerMenuUI()
    {
        if (careerMenuPanelRect == null)
            return;

        if (careerTabRaceRoot != null) careerTabRaceRoot.SetActive(activeMenuTab == 0);
        if (careerTabMultiRoot != null) careerTabMultiRoot.SetActive(activeMenuTab == 1);
        if (careerTabSettingsRoot != null) careerTabSettingsRoot.SetActive(activeMenuTab == 2);
        if (AbujaRush.UI.AbujaGarageShowroom.Instance != null)
        {
            var sr = AbujaRush.UI.AbujaGarageShowroom.Instance;
            sr.SetRenderActive(careerMenuOpen && activeMenuTab == 2);
            if (garageCarTitleText != null)
                garageCarTitleText.text = sr.GetCarTitle().ToUpper();
            if (garageStatFills != null && garageStatFills.Length == 4)
            {
                sr.GetCarStats(out float sp, out float ac, out float ha, out float ni);
                float[] vals = { sp, ac, ha, ni };
                for (int s = 0; s < 4; s++)
                {
                    if (garageStatFills[s] != null)
                        garageStatFills[s].sizeDelta = new Vector2(Mathf.Lerp(40f, 390f, vals[s]), 14f);
                }
            }
        }
        if (careerTabBgs != null)
        {
            for (int t = 0; t < careerTabBgs.Length; t++)
            {
                if (careerTabBgs[t] != null)
                    careerTabBgs[t].color = (t == activeMenuTab)
                        ? new Color(0.184f, 0.42f, 1f, 1f)
                        : new Color(0.13f, 0.16f, 0.22f, 1f);
            }
        }

        var mp = AbujaRush.Core.AbujaMultiplayerManager.Instance;
        if (multiStatusText != null && mp != null)
            multiStatusText.text = mp.StatusMessage;
        if (multiChallengeBtnText != null && mp != null)
            multiChallengeBtnText.text = $"CHALLENGE: {mp.GetChallengeLabel()}";
        if (multiLanJoinBtnText != null && mp != null)
        {
            multiLanJoinBtnText.text = mp.DiscoveredRooms.Count > 0
                ? $"JOIN LAN ROOM: [{mp.DiscoveredRooms[0].roomCode}] {mp.DiscoveredRooms[0].hostName} ({mp.DiscoveredRooms[0].challenge})"
                : "SCANNING WI-FI / HOTSPOT FOR ROOMS...";
        }

        if (settingsSteerText != null)
            settingsSteerText.text = PlayerCarController.TiltSteerEnabled ? "STEER: TILT (GYRO)" : "STEER: TOUCH SIDES";
        if (settingsHapticsText != null)
            settingsHapticsText.text = AbujaRush.Core.AbujaGameSettings.HapticsEnabled ? "HAPTICS: ON" : "HAPTICS: OFF";
        if (settingsGraphicsText != null)
            settingsGraphicsText.text = $"GRAPHICS: {AbujaRush.Core.AbujaGameSettings.ActivePreset.ToString().ToUpper()}";

        if (careerHeaderStatsText != null)
        {
            careerHeaderStatsText.text = $"CAREER CREDITS: {careerCredits:N0}     •     ALL {CareerEventModes.Length} ABUJA ROUTES UNLOCKED";
        }

        if (careerEventButtons != null)
        {
            for (int i = 0; i < CareerEventModes.Length; i++)
            {
                bool isSelected = CareerEventModes[i] == selectedCareerEvent;
                if (careerEventButtonBgs[i] != null)
                {
                    careerEventButtonBgs[i].color = isSelected
                        ? new Color(0.184f, 0.42f, 1f, 1f)
                        : new Color(0.13f, 0.15f, 0.20f, 0.98f);
                }
                if (careerEventButtonTexts[i] != null)
                {
                    string prefix = isSelected ? "  ▶   " : "       ";
                    careerEventButtonTexts[i].text = $"{prefix}{RaceBootstrap.GetCourseTitle(CareerEventModes[i])}";
                    careerEventButtonTexts[i].color = isSelected ? new Color(1f, 0.90f, 0.28f) : Color.white;
                }
            }
        }

        if (careerTimeToggleText != null && player != null)
        {
            string shortSky = player.currentTimeOfDayIndex == 0 ? "AFTERNOON" : player.currentTimeOfDayIndex == 1 ? "SUNSET" : player.currentTimeOfDayIndex == 2 ? "NEON NIGHT" : "DAWN";
            careerTimeToggleText.text = $"SKY: {shortSky}";
        }
        if (careerLiveryToggleText != null && player != null)
        {
            string fullLiv = PlayerCarController.Liveries[player.currentLiveryIndex].name;
            int paren = fullLiv.IndexOf(" (");
            string shortLiv = paren > 0 ? fullLiv.Substring(0, paren) : fullLiv;
            careerLiveryToggleText.text = $"CAR: {shortLiv}";
        }
        if (careerTouchToggleText != null)
        {
            bool touchOn = MobileTouchControls.Instance != null && MobileTouchControls.Instance.IsTouchVisible;
            careerTouchToggleText.text = $"TOUCH HUD: {(touchOn ? "ON" : "OFF")}";
        }
        if (careerDiffToggleText != null)
        {
            string dName = RivalCarAI.ActiveDifficulty == RivalCarAI.DifficultyLevel.Easy ? "EASY" :
                           RivalCarAI.ActiveDifficulty == RivalCarAI.DifficultyLevel.Hard ? "HARD" : "NORMAL";
            careerDiffToggleText.text = $"AI: {dName}";
        }
    }

    Button CreateMenuButton(Transform parent, Font font, string name, string label, Vector2 anchoredPos, Vector2 size, int fontSize, Color bgColor, UnityEngine.Events.UnityAction onClick, TextAnchor alignment = TextAnchor.MiddleCenter)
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
        cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        cb.pressedColor = new Color(0.85f, 0.95f, 0.90f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);

        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(go.transform, false);
        Text txt = txtObj.GetComponent<Text>();
        txt.font = font;
        txt.text = label;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.color = Color.white;
        txt.alignment = alignment;
        txt.supportRichText = true;
        txt.raycastTarget = false;

        RectTransform trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 4f);
        trt.offsetMax = new Vector2(-14f, -4f);

        return btn;
    }

    void StartCareerEvent()
    {
        careerMenuOpen = false;
        IsCareerMenuActive = false;
        if (careerMenuPanelRect != null)
            careerMenuPanelRect.gameObject.SetActive(false);
        Time.timeScale = 1f;
        ApplyCourseMode(selectedCareerEvent);
    }

    void OpenCareerMenu()
    {
        int selectedIndex = GetCareerEventIndex(selectedCareerEvent);
        if (selectedIndex < 0 || selectedIndex > careerUnlockedEvent)
            selectedCareerEvent = CareerEventModes[careerUnlockedEvent];
        careerMenuOpen = true;
        IsCareerMenuActive = true;
        Time.timeScale = 0f;
        if (player != null)
            player.controlsEnabled = false;
        EnsureCareerMenuUI();
        UpdateCareerMenuUI();
    }

    void AwardCareerRace()
    {
        if (careerRewardPaid)
            return;

        careerRewardPaid = true;
        careerLastReward = finalFinishRank == 1 ? 1000 : finalFinishRank == 2 ? 700 : 500;
        careerCredits += careerLastReward;

        int completedIndex = GetCareerEventIndex(CurrentCourseMode);
        if (completedIndex >= careerUnlockedEvent && completedIndex < CareerEventModes.Length - 1)
            careerUnlockedEvent = completedIndex + 1;

        PlayerPrefs.SetInt("AbujaStreetRace_CareerCredits", careerCredits);
        PlayerPrefs.SetInt("AbujaStreetRace_CareerUnlockedEvent", careerUnlockedEvent);
        PlayerPrefs.Save();
        selectedCareerEvent = CareerEventModes[careerUnlockedEvent];
    }

    static int GetCareerEventIndex(RaceBootstrap.RaceCourseMode mode)
    {
        for (int i = 0; i < CareerEventModes.Length; i++)
        {
            if (CareerEventModes[i] == mode)
                return i;
        }
        return -1;
    }

    float CalculatePlayerProgressDistance()
    {
        if (player == null)
            return 0f;

        if (raceFinished)
            return CircuitLengthMeters;

        EnsureTrackWaypointsDistance();
        Vector3[] wps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(CurrentCourseMode);
        if (wps == null || wps.Length < 2)
            return CurrentPlayerProgressDistance;

        Vector2 pPos = new Vector2(player.transform.position.x, player.transform.position.z);
        Vector2 pFwd = new Vector2(player.transform.forward.x, player.transform.forward.z);
        if (pFwd.sqrMagnitude > 0.001f) pFwd.Normalize();
        bool checkHeading = player.SpeedKmh > 7.2f;

        float bestSqDist = float.MaxValue;
        float bestProgress = CurrentPlayerProgressDistance;
        int bestIdx = lastProgressWpIdx;

        int winStart = Mathf.Max(1, lastProgressWpIdx - 8);
        int winEnd = Mathf.Min(wps.Length - 1, lastProgressWpIdx + 28);
        for (int i = winStart; i <= winEnd; i++)
        {
            Vector2 prevPt = new Vector2(wps[i - 1].x, wps[i - 1].z);
            Vector2 curPt = new Vector2(wps[i].x, wps[i].z);
            float segLen = Vector2.Distance(curPt, prevPt);
            if (segLen <= 0.01f) continue;

            Vector2 segDir = (curPt - prevPt) / segLen;
            if (checkHeading && Vector2.Dot(segDir, pFwd) < -0.25f) continue;

            float t = Mathf.Clamp(Vector2.Dot(pPos - prevPt, segDir), 0f, segLen);
            Vector2 projPt = prevPt + segDir * t;
            float sqDist = (pPos - projPt).sqrMagnitude;
            if (sqDist < bestSqDist)
            {
                bestSqDist = sqDist;
                bestProgress = cumulativeWaypointDistances[i - 1] + t;
                bestIdx = i;
            }
        }

        // Fallback full scan if player teleported or drifted >90m off local window
        if (bestSqDist > 90f * 90f)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool enforceDir = (pass == 0 && checkHeading);
                for (int i = 1; i < wps.Length; i++)
                {
                    Vector2 prevPt = new Vector2(wps[i - 1].x, wps[i - 1].z);
                    Vector2 curPt = new Vector2(wps[i].x, wps[i].z);
                    float segLen = Vector2.Distance(curPt, prevPt);
                    if (segLen <= 0.01f) continue;

                    Vector2 segDir = (curPt - prevPt) / segLen;
                    if (enforceDir && Vector2.Dot(segDir, pFwd) < -0.25f) continue;

                    float t = Mathf.Clamp(Vector2.Dot(pPos - prevPt, segDir), 0f, segLen);
                    Vector2 projPt = prevPt + segDir * t;
                    float sqDist = (pPos - projPt).sqrMagnitude;
                    if (sqDist < bestSqDist)
                    {
                        bestSqDist = sqDist;
                        bestProgress = cumulativeWaypointDistances[i - 1] + t;
                        bestIdx = i;
                    }
                }
                if (bestSqDist <= 90f * 90f)
                    break;
            }
        }

        lastProgressWpIdx = bestIdx;
        return Mathf.Clamp(bestProgress, 0f, CircuitLengthMeters);
    }

    public void ReachCheckpoint(RaceCheckpoint checkpoint)
    {
        if (raceFinished || checkpoint.checkpointIndex != nextCheckpointIndex)
            return;

        nextCheckpointIndex++;
        checkpointBannerTimer = 2.2f;

        if (checkpoint.isFinishLine || nextCheckpointIndex >= checkpointCount)
        {
            raceFinished = true;
            finishedTime = elapsedTime;
            finalFinishRank = CalculateRacePosition();
            CurrentPlayerProgressDistance = CircuitLengthMeters;

            float prevBest = HasBestTime() ? PlayerPrefs.GetFloat(GetBestTimeKey()) : float.MaxValue;
            beatBestRecord = finishedTime < prevBest;
            SaveBestTime(finishedTime);
            AwardCareerRace();
            AbujaBillboardAdManager.Instance?.FlushAnalyticsIfConfigured();

            // Fill estimated finish times for any rival still on track
            if (rivals != null)
            {
                for (int i = 0; i < Mathf.Min(rivals.Length, rivalFinishTimes.Length); i++)
                {
                    if (rivalFinishTimes[i] <= 0f)
                    {
                        float rProg = rivals[i] != null ? rivals[i].TrackProgressDistance : 6000f;
                        float remainingDist = Mathf.Max(15f, CircuitLengthMeters - rProg);
                        float rSpeed = rivals[i] != null ? Mathf.Max(28f, rivals[i].speed) : 35f;
                        rivalFinishTimes[i] = finishedTime + (remainingDist / rSpeed);
                    }
                }
            }

            lastCheckpointMessage = "";

            if (player != null)
                player.controlsEnabled = false;

            if (voiceComms != null)
            {
                bool lifeCampDrift = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift;
                bool airportMode = IsAirportCorridor;
                string finishLandmark = airportMode ? "Abuja City Gate" : "Central Mosque";
                string winMsg = lifeCampDrift
                    ? (airportMode
                        ? $"Airport Roundabout drift lap complete! You finished {GetOrdinal(finalFinishRank)}!"
                        : $"Life Camp loop complete! You finished {GetOrdinal(finalFinishRank)} after a full roundabout drift lap!")
                    : finalFinishRank == 1
                        ? $"Checkered flag at {finishLandmark}! Player 1 takes 1st Place Victory across all {CircuitLengthMeters / 1000f:0.00} km of Abuja! Post-match voice lobby is open!"
                        : $"Checkered flag at {finishLandmark}! You finished {GetOrdinal(finalFinishRank)} across the Abuja Grand Loop! Post-match voice lobby is open!";
                voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", winMsg, new Color(1f, 0.85f, 0.2f), 5.5f);
            }
        }
        else
        {
            RaceBootstrap.CheckpointDef[] activeDefs = RaceBootstrap.GetCourseCheckpoints(CurrentCourseMode);
            string distName = (checkpoint.checkpointIndex < activeDefs.Length)
                ? activeDefs[checkpoint.checkpointIndex].districtName
                : $"SECTOR {checkpoint.checkpointIndex + 1}";

            lastCheckpointMessage = $"<color=#00e5ff>CHECKPOINT {nextCheckpointIndex}/{checkpointCount}</color>\n<size=22><color=#ffd700>{distName}</color></size>\n<size=24>SPLIT: {FormatTime(elapsedTime)}</size>";
            AsphaltArcadeManager.Instance?.PlayCheckpointSfx();

            if (voiceComms != null)
            {
                bool airportMode = IsAirportCorridor;
                if (CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
                {
                    string[] callouts = airportMode
                        ? new[]
                        {
                            "Drift wide around Bill Clinton East Apex!",
                            "Airport North Curve cleared—hold the slide!",
                            "Aviation West Apex! Keep your nitro climbing!",
                            "Expressway South Gate ahead—finish the lap!"
                        }
                        : new[]
                        {
                            "Drift through the Shehu Yar'Adua Way bend!",
                            "North curve cleared—keep the slide alive!",
                            "Old Gwarinpa Road apex! Hold the drift!",
                            "Ring Road 2 gate ahead—finish the lap!"
                        };
                    voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", callouts[Mathf.Clamp(nextCheckpointIndex - 1, 0, callouts.Length - 1)], new Color(0.2f, 0.9f, 1f), 3.5f);
                }
                else if (airportMode)
                {
                    switch (nextCheckpointIndex)
                    {
                        case 1:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Kukwaba Flyover cleared past National Stadium! Opening up onto Airport Road!", new Color(0.2f, 0.9f, 1f), 3.5f);
                            break;
                        case 2:
                            voiceComms.TriggerCallout("RIVAL_1", "[ABJ] EAGLE-1", "Over Galadimawa / Pyakasa Interchange! Full throttle toward Lugbe!", new Color(0.2f, 1f, 0.55f), 3.5f);
                            break;
                        case 3:
                            voiceComms.TriggerCallout("RIVAL_2", "[ASO] APEX-ACTUAL", "Lugbe FHA Expressway cleared! Watch the overhead pedestrian bridges!", new Color(1f, 0.82f, 0.2f), 3.5f);
                            break;
                        case 4:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Roaring past Trademore Estate and Voice of Nigeria broadcast tower!", new Color(0.2f, 0.9f, 1f), 3.5f);
                            break;
                        case 5:
                            voiceComms.TriggerCallout("RIVAL_1", "[ABJ] EAGLE-1", "Centenary City & Sauka corridor! Bill Clinton Drive interchange ahead!", new Color(0.2f, 1f, 0.55f), 3.5f, "radio_checkpoint");
                            break;
                        case 6:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Bill Clinton Drive Interchange cleared! Turning up toward the Airport Terminal!", new Color(1f, 0.85f, 0.2f), 3.8f, "radio_checkpoint");
                            break;
                        case 7:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Airport Terminal roundabout cleared! Full throttle back to City Gate!", new Color(1f, 0.85f, 0.2f), 4.0f, "radio_airport_uturn");
                            break;
                        case 8:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Lugbe FHA inbound cleared! Final 15 km expressway blast back to Abuja!", new Color(0.2f, 0.9f, 1f), 3.5f);
                            break;
                        case 9:
                            voiceComms.TriggerCallout("RIVAL_1", "[ABJ] EAGLE-1", "Galadimawa return cleared! City Gate Monument straight ahead!", new Color(0.2f, 1f, 0.55f), 3.5f);
                            break;
                    }
                }
                else
                {
                    switch (nextCheckpointIndex)
                    {
                        case 1:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Checkpoint 1 cleared over Mabushi Flyover! Entering Murtala Mohammed Expressway!", new Color(0.2f, 0.9f, 1f), 3.5f);
                            break;
                        case 2:
                            voiceComms.TriggerCallout("RIVAL_1", "[ABJ] EAGLE-1", "Powersliding around Gwarinpa 1st Avenue Roundabout! Carving onto Nnamdi Azikiwe Ring Road!", new Color(0.2f, 1f, 0.55f), 3.5f);
                            break;
                        case 3:
                            voiceComms.TriggerCallout("RIVAL_2", "[ASO] APEX-ACTUAL", "Passing Airport Junction Transit Hub! Sweeping alongside Jabi Lake!", new Color(1f, 0.82f, 0.2f), 3.5f);
                            break;
                        case 4:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Crossing Wuye / National Stadium Flyover! Look at that 60,000-seat stadium bowl!", new Color(0.2f, 0.9f, 1f), 3.5f);
                            break;
                        case 5:
                            voiceComms.TriggerCallout("RIVAL_1", "[ABJ] EAGLE-1", "Roaring through Abuja City Gate Monument! Turning hard onto Constitution Avenue!", new Color(0.2f, 1f, 0.55f), 3.5f);
                            break;
                        case 6:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", "Central Business District reached! Carving past World Trade Centre and CBN Towers!", new Color(0.2f, 0.9f, 1f), 3.5f);
                            break;
                        case 7:
                            voiceComms.TriggerCallout("RIVAL_2", "[ASO] APEX-ACTUAL", "Thunder past Churchgate Towers! Final straight sprint to the National Mosque finish line!", new Color(1f, 0.82f, 0.2f), 3.5f);
                            break;
                        case 8:
                            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", $"Checkered Flag at National Mosque! 1st Place Victory across all {CircuitLengthMeters / 1000f:0.00} km of Abuja!", new Color(1f, 0.85f, 0.2f), 4.5f);
                            break;
                    }
                }
            }
        }
    }

    string GetOrdinal(int rank)
    {
        if (rank == 1) return "1ST";
        if (rank == 2) return "2ND";
        return "3RD";
    }

    void UpdateHud()
    {
        if (hudText == null)
            return;

        float speed = player != null ? player.SpeedKmh : 0f;
        int currentPosition = raceFinished ? finalFinishRank : CalculateRacePosition();
        string posStr = currentPosition == 1 ? "1st" : (currentPosition == 2 ? "2nd" : "3rd");

        string bestTimeStr = HasBestTime() ? FormatTime(PlayerPrefs.GetFloat(GetBestTimeKey())) : "--:--.--";
        string currentTimeStr = FormatTime(raceFinished ? finishedTime : elapsedTime);
        float distKm = (raceFinished ? CircuitLengthMeters : CurrentPlayerProgressDistance) / 1000f;
        string abujaZone = player != null
            ? GetAbujaDistrictName(player.transform.position)
            : CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift
                ? (IsAirportCorridor ? "AIRPORT ROUNDABOUT DRIFT" : "LIFE CAMP ROUNDABOUT")
                : (IsAirportCorridor ? "ABUJA CITY GATE" : "CENTRAL MOSQUE");

        int stuntScore = arcadeManager != null ? arcadeManager.TotalStuntScore : 0;
        int knockdowns = arcadeManager != null ? arcadeManager.KnockdownCount : 0;
        int rolls = arcadeManager != null ? arcadeManager.BarrelRollCount : 0;
        int nearMisses = arcadeManager != null ? arcadeManager.NearMissCount : 0;
        int gear = arcadeManager != null ? arcadeManager.CurrentGear : 1;

        string shortDistrict = abujaZone;
        int rangeStart = shortDistrict.IndexOf(" (");
        if (rangeStart >= 0)
            shortDistrict = shortDistrict.Substring(0, rangeStart);
        if (shortDistrict.Length > 38)
            shortDistrict = shortDistrict.Substring(0, 35) + "...";

        string topInfo =
            $"<size=22><color=#53e6ff><b>CAPITAL RACING GAME</b></color>  <color=#b8c8d4>•  {CircuitLengthMeters / 1000f:0.00} KM</color></size>\n" +
            $"<color=#62e6a5><b>GPS  {shortDistrict}</b></color>\n" +
            $"TIME  <b>{currentTimeStr}</b>     BEST  <color=#ffd76a><b>{bestTimeStr}</b></color>\n" +
            $"POS  <color=#53e6ff><b>{posStr}</b></color>     GATE  <b>{Mathf.Min(nextCheckpointIndex + 1, checkpointCount)}/{checkpointCount}</b>     DIST  <color=#62e6a5><b>{distKm:0.00} KM</b></color>";

        // Center announcement (hidden when scoreboard or pause menu is open)
        string centerInfo = "";
        bool showScoreboard = raceFinished || Input.GetKey(KeyCode.Tab);
        if (!showScoreboard && !isGamePaused)
        {
            if (!raceStarted)
            {
                int count = Mathf.CeilToInt(Mathf.Max(0f, countdownTimer));
                if (count > 0)
                    centerInfo = $"<size=72><color=#ffeb3b><b>{count}</b></color></size>";
                else
                    centerInfo = $"<size=80><color=#00e676><b>GO!</b></color></size>";
            }
            else if (checkpointBannerTimer > 0f)
            {
                centerInfo = $"<size=38><b>{lastCheckpointMessage}</b></size>";
            }
            else if (arcadeManager != null && !string.IsNullOrEmpty(arcadeManager.ActiveStuntPopup))
            {
                centerInfo = $"<size=34><b>{arcadeManager.ActiveStuntPopup}</b></size>";
            }
            else if (player != null && player.IsShockwaveActive)
            {
                centerInfo = $"<size=38><color=#ea80fc><b>⚡ PURPLE SHOCKWAVE NITRO! ⚡</b></color></size>";
            }
            else if (player != null && player.IsDrifting)
            {
                centerInfo = $"<size=38><color=#ffd54f><b>★ DRIFTING! +{(int)player.DriftScore} PTS</b></color></size>";
            }
            else if (player != null && player.IsNitroActive)
            {
                centerInfo = $"<size=34><color=#00e5ff><b>⚡ NITRO BOOST ⚡</b></color></size>";
            }
        }

        EnsureGraphicalNitroHUD();
        UpdateGraphicalNitroHUD();

        // Bottom telemetry (clean Speedometer + Gear readout above the Graphical Asphalt Nitro Bar)
        string bottomInfo =
            $"<size=42><b>{speed:0}</b></size> <size=18>KM/H  <color=#62e6a5>GEAR {gear}</color></size>   " +
            $"<size=14><color=#ffd76a>+{stuntScore + (player != null ? Mathf.RoundToInt(player.DriftScore) : 0)} STUNTS</color></size>";

        hudText.text = topInfo;
        if (bottomHudText != null)
        {
            RectTransform brt = bottomHudText.GetComponent<RectTransform>();
            if (brt != null)
                brt.anchoredPosition = new Vector2(42f, 88f);
            bottomHudText.text = bottomInfo;
        }
        else
            hudText.text = $"{topInfo}\n\n\n\n\n\n\n\n\n{bottomInfo}";

        if (centerText != null)
            centerText.text = centerInfo;
    }

    void EnsureGraphicalNitroHUD()
    {
        if (nitroBarContainerRect != null || hudText == null || hudText.canvas == null)
            return;

        Transform canvasTransform = hudText.canvas.transform;
        Transform existing = canvasTransform.Find("AsphaltNitroBarBG");
        if (existing != null)
            Destroy(existing.gameObject);

        Font font = hudText.font != null ? hudText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject bgObj = new GameObject("AsphaltNitroBarBG", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(canvasTransform, false);
        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.05f, 0.08f, 0.12f, 0.92f);
        bgImg.raycastTarget = false;

        nitroBarContainerRect = bgObj.GetComponent<RectTransform>();
        nitroBarContainerRect.anchorMin = Vector2.zero;
        nitroBarContainerRect.anchorMax = Vector2.zero;
        nitroBarContainerRect.pivot = Vector2.zero;
        nitroBarContainerRect.anchoredPosition = new Vector2(42f, 40f);
        nitroBarContainerRect.sizeDelta = new Vector2(490f, 34f);

        GameObject fillObj = new GameObject("AsphaltNitroFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(nitroBarContainerRect, false);
        nitroBarFillImage = fillObj.GetComponent<Image>();
        nitroBarFillImage.color = new Color(0.05f, 0.85f, 1f, 0.95f);
        nitroBarFillImage.raycastTarget = false;

        nitroBarFillRect = fillObj.GetComponent<RectTransform>();
        nitroBarFillRect.anchorMin = Vector2.zero;
        nitroBarFillRect.anchorMax = Vector2.one;
        nitroBarFillRect.offsetMin = new Vector2(3f, 3f);
        nitroBarFillRect.offsetMax = new Vector2(-3f, -3f);

        // Asphalt 4-segment visual dividers (25%, 50%, 75%)
        for (int s = 1; s <= 3; s++)
        {
            GameObject tick = new GameObject($"NitroTick_{s}", typeof(RectTransform), typeof(Image));
            tick.transform.SetParent(nitroBarContainerRect, false);
            Image tickImg = tick.GetComponent<Image>();
            tickImg.color = new Color(0.01f, 0.02f, 0.03f, 0.85f);
            tickImg.raycastTarget = false;
            RectTransform trt = tick.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(s * 0.25f, 0f);
            trt.anchorMax = new Vector2(s * 0.25f, 1f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(3f, 0f);
        }

        GameObject lblObj = new GameObject("NitroStatusText", typeof(RectTransform), typeof(Text));
        lblObj.transform.SetParent(nitroBarContainerRect, false);
        nitroBarStatusText = lblObj.GetComponent<Text>();
        nitroBarStatusText.font = font;
        nitroBarStatusText.fontSize = 14;
        nitroBarStatusText.fontStyle = FontStyle.Bold;
        nitroBarStatusText.color = Color.white;
        nitroBarStatusText.alignment = TextAnchor.MiddleCenter;
        nitroBarStatusText.supportRichText = true;
        nitroBarStatusText.raycastTarget = false;
        RectTransform lrt = nitroBarStatusText.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;
    }

    void UpdateGraphicalNitroHUD()
    {
        if (nitroBarFillRect == null || nitroBarFillImage == null || nitroBarStatusText == null)
            return;

        float pct = player != null ? player.NitroPercent : 1f;
        bool shockwave = player != null && player.IsShockwaveActive;
        bool nitro = player != null && player.IsNitroActive;

        nitroBarFillRect.anchorMax = new Vector2(Mathf.Clamp01(pct), 1f);

        if (shockwave)
        {
            nitroBarFillImage.color = Color.Lerp(new Color(0.85f, 0.1f, 1f, 0.98f), Color.white, 0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 22f));
            nitroBarStatusText.text = "⚡ PURPLE SHOCKWAVE ACTIVE ⚡";
        }
        else if (nitro)
        {
            nitroBarFillImage.color = new Color(1f, 0.84f, 0.12f, 0.98f);
            nitroBarStatusText.text = $"⚡ NITRO BOOSTING ({pct * 100f:0}%)";
        }
        else if (pct >= 0.30f)
        {
            nitroBarFillImage.color = Color.Lerp(new Color(0.05f, 0.85f, 1f, 0.95f), new Color(0.78f, 0.25f, 1f, 0.95f), 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f));
            nitroBarStatusText.text = $"NITRO {pct * 100f:0}%  •  SHOCKWAVE READY! (X / 2x SHIFT)";
        }
        else
        {
            nitroBarFillImage.color = new Color(0.05f, 0.72f, 0.95f, 0.90f);
            nitroBarStatusText.text = $"NITRO {pct * 100f:0}%  (DRIFT TO RECHARGE)";
        }
    }

    string GetAbujaDistrictName(Vector3 pos)
    {
        if (CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
            return "LIFE CAMP ROUNDABOUT DRIFT LOOP";

        if (AbujaRealGisData.IsLoaded && AbujaRealGisData.Data.landmarks != null && AbujaRealGisData.Data.landmarks.Length > 0)
        {
            GisLandmark[] lms = AbujaRealGisData.Data.landmarks;
            GisLandmark best = lms[0];
            float bestSq = float.MaxValue;
            for (int i = 0; i < lms.Length; i++)
            {
                float dx = pos.x - lms[i].x;
                float dz = pos.z - lms[i].z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = lms[i];
                }
            }
            return best.name;
        }

        float x = pos.x;
        float z = pos.z;

        if (x > -50f && z < 300f && z >= -50f)
            return "NATIONAL MOSQUE & UNDERPASS (0.00 - 0.40 KM)";
        if (x > -120f && z >= 300f && z < 750f)
            return "WUSE ZONE 4 & SHERATON CURVE (0.40 - 0.90 KM)";
        if (x <= -120f && z >= 750f && z < 1300f)
            return "MABUSHI FLYOVER & BANEX PLAZA (0.90 - 1.50 KM)";
        if (x <= -400f && z >= 1300f && z < 2050f && x > -900f)
            return "MURTALA MOHAMMED EXPWY (ONEX) (1.50 - 2.20 KM)";
        if (z >= 1950f && x <= -850f)
            return "GWARINPA 1ST AVE ROUNDABOUT (2.20 - 2.80 KM)";
        if (x <= -1050f && z >= 1050f && z < 1950f)
            return "JABI LAKE WATERFRONT & MALL (2.80 - 3.70 KM)";
        if (x <= -950f && z >= 550f && z < 1050f)
            return "AIRPORT JUNCTION • JABI TRANSIT HUB (3.70 - 4.30 KM)";
        if (x <= -750f && z >= -50f && z < 550f)
            return "WUYE / MKO ABIOLA STADIUM FLYOVER (4.30 - 5.00 KM)";
        if (z < -50f && x <= -300f)
            return "ABUJA CITY GATE MONUMENT • AIRPORT RD (5.00 - 5.50 KM)";
        if (z < -100f && x > -300f && x <= -100f)
            return "CENTRAL BUSINESS DISTRICT • WTC & CBN (5.50 - 5.85 KM)";
        if (x > -100f && z < 20f)
            return "CHURCHGATE TOWERS • CONSTITUTION AVE (5.85 - 6.10 KM)";
        return RaceBootstrap.GetCourseTitle(CurrentCourseMode);
    }

    string GetNitroBarDisplay()
    {
        if (player == null)
            return "NITRO [ --------- ]";

        float pct = player.NitroPercent;
        int totalSegments = 12;
        int filled = Mathf.RoundToInt(pct * totalSegments);

        string filledBars = new string('█', filled);
        string emptyBars = new string('░', totalSegments - filled);
        string colorTag = player.IsShockwaveActive ? "#ea80fc" : (player.IsNitroActive ? "#ffeb3b" : "#00e5ff");
        string modeLabel = player.IsShockwaveActive
            ? "<color=#ea80fc><b>⚡ SHOCKWAVE ACTIVE!</b></color>"
            : (pct >= 0.30f ? "<color=#ea80fc>[PRESS X / 2x SHIFT FOR SHOCKWAVE]</color>" : "");

        return $"NITRO [<color={colorTag}>{filledBars}</color><color=#546e7a>{emptyBars}</color>] {pct * 100f:0}%  {modeLabel}";
    }

    int CalculateRacePosition()
    {
        if (player == null)
            return 1;

        int pos = 1;
        float playerDist = raceFinished ? CircuitLengthMeters : CurrentPlayerProgressDistance;

        if (rivals != null)
        {
            foreach (var rival in rivals)
            {
                if (rival != null && rival.TrackProgressDistance > playerDist)
                    pos++;
            }
        }

        return pos;
    }

    void UpdateCountdown()
    {
        countdownTimer -= Time.deltaTime;

        if (countdownTimer <= 0f)
        {
            raceStarted = true;
            elapsedTime = 0f;

            if (player != null)
                player.controlsEnabled = true;

            if (voiceComms != null)
            {
                voiceComms.TriggerCallout(
                    "OVERWATCH",
                    "[HQ] ABUJA CONTROL",
                    CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift
                        ? (IsAirportCorridor
                            ? "Green light at Airport Roundabout Drift Arena! Link your drifts and build nitro!"
                            : "Green light at Life Camp! One full loop—link your drifts and build nitro!")
                        : (IsAirportCorridor
                            ? "Green light at Abuja City Gate! Blast down Umaru Musa Yar'Adua Expressway to Bill Clinton Drive Airport Roundabout and back!"
                            : "Green light on Central Mosque grid! Race full throttle through Wuse 2, Kado, Gwarinpa, Mabushi & Jabi Lake!"),
                    new Color(0.0f, 1.0f, 0.55f),
                    4.0f
                );
            }
        }
    }


    public void CycleRaceCourse()
    {
        int next = ((int)CurrentCourseMode + 1) % 5;
        ApplyCourseMode((RaceBootstrap.RaceCourseMode)next);
    }

    public void ApplyCourseMode(RaceBootstrap.RaceCourseMode mode)
    {
        RaceBootstrap.EnsureRealGisCoursesLoaded();
        CurrentCourseMode = mode;
        RaceBootstrap.ActiveCourseMode = mode;
        cumulativeWaypointDistances = null;
        lastProgressWpIdx = 0;
        if (roadMapPanelRt != null)
        {
            Destroy(roadMapPanelRt.gameObject);
            roadMapPanelRt = null;
            roadMapContentRect = null;
            roadMapCanvasRt = null;
            roadMapHeaderBgRt = null;
            roadMapAccentRt = null;
            roadMapTitleText = null;
            roadMapFooterBgRt = null;
            roadMapFooterText = null;
            roadMapEdgeOverlayRect = null;
            roadMapStaticRect = null;
            roadMapDotsRect = null;
            playerMapDot = null;
            nextCpBeacon = null;
            nextCpEdgePointer = null;
            nextCpEdgeLabel = null;
            destBeacon = null;
            destEdgePointer = null;
            destEdgeLabel = null;
            rivalMapDots = null;
            rivalMapLabels = null;
            rivalEdgePointers = null;
            rivalEdgeLabels = null;
        }

        CircuitLengthMeters = RaceBootstrap.GetCourseLengthMeters(mode);
        RaceBootstrap.CheckpointDef[] activeDefs = RaceBootstrap.GetCourseCheckpoints(mode);
        string courseTitle = RaceBootstrap.GetCourseTitle(mode);
        Vector3 pStart;
        Quaternion pRot;

        if (mode == RaceBootstrap.RaceCourseMode.JabiLakeSprint_1_57KM)
        {
            pStart = RaceBootstrap.JabiSprintStartPos;
            pRot = RaceBootstrap.JabiSprintStartRot;
        }
        else if (mode == RaceBootstrap.RaceCourseMode.AbujaCBDSprint_1_65KM)
        {
            pStart = RaceBootstrap.CBDSprintStartPos;
            pRot = RaceBootstrap.CBDSprintStartRot;
        }
        else if (mode == RaceBootstrap.RaceCourseMode.BanexToKadoSprint)
        {
            pStart = RaceBootstrap.BanexKadoStartPos;
            pRot = RaceBootstrap.BanexKadoStartRot;
        }
        else if (mode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
        {
            pStart = RaceBootstrap.LifeCampStartPos;
            pRot = RaceBootstrap.LifeCampStartRot;
        }
        else
        {
            pStart = RaceBootstrap.GrandLoopStartPos;
            pRot = RaceBootstrap.GrandLoopStartRot;
        }

        checkpointCount = activeDefs.Length;
        // Center player cleanly inside the drivable road spline (avoiding median/barrier edges)
        Vector3[] startWps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(mode);
        if (startWps != null && startWps.Length >= 2)
        {
            pStart = startWps[0];
            Vector3 segFwd = startWps[1] - startWps[0];
            segFwd.y = 0f;
            if (segFwd.sqrMagnitude > 0.01f)
                pRot = Quaternion.LookRotation(segFwd.normalized, Vector3.up);
        }
        pStart.y = RaceWorldBuilder.GetRoadSurfaceY(pStart.x, pStart.z, 0f) + 0.67f;
        startPosition = pStart;
        startRotation = pRot;

        // Reposition all scene checkpoints (including inactive ones from shorter sprints)
        RaceCheckpoint[] sceneCps = Object.FindObjectsByType<RaceCheckpoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < activeDefs.Length; i++)
        {
            bool isFin = (i == activeDefs.Length - 1);
            if (i < sceneCps.Length && sceneCps[i] != null)
            {
                sceneCps[i].checkpointIndex = i;
                sceneCps[i].isFinishLine = isFin;
                Vector3 cpPos = activeDefs[i].position;
                cpPos.y = RaceWorldBuilder.GetRoadSurfaceY(cpPos.x, cpPos.z, 0f) + 0.8f;
                sceneCps[i].transform.position = cpPos;
                sceneCps[i].transform.rotation = Quaternion.Euler(0f, activeDefs[i].rotationY, 0f);
                float cpWidth = IsAirportCorridor ? 18.5f : 24f;
                sceneCps[i].transform.localScale = new Vector3(cpWidth, 5.5f, 2.0f);
                sceneCps[i].gameObject.SetActive(true);
            }
        }
        for (int i = activeDefs.Length; i < sceneCps.Length; i++)
        {
            if (sceneCps[i] != null)
                sceneCps[i].gameObject.SetActive(false);
        }

        // Reposition rival cars on grid
        rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);

        if (rivals != null)
        {
            Vector3 fwd = pRot * Vector3.forward;
            Vector3 right = pRot * Vector3.right;
            Vector3[] denseRivalWaypoints = RaceWorldBuilder.GetDenseRoadWaypoints(mode);
            for (int r = 0; r < rivals.Length; r++)
            {
                if (rivals[r] != null)
                {
                    rivals[r].waypoints = (Vector3[])denseRivalWaypoints.Clone();
                    if (mode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
                        rivals[r].speed = r == 0 ? 19f : 18f;
                    float lat = r == 0 || r == 2 ? -4.3f : r == 1 || r == 4 ? 4.3f : 0f;
                    float back = r < 2 ? -2.5f : -8f;
                    Vector3 rPos = pStart + right * lat + fwd * back;
                    rPos.y = RaceWorldBuilder.GetRoadSurfaceY(rPos.x, rPos.z, 0f) + 0.67f;
                    rivals[r].ResetRival(rPos, pRot);
                }
            }
        }

        // Reposition player car & start 3-2-1 countdown
        if (player != null)
        {
            player.ResetCar(pStart, pRot);
        }

        ResetRace();

        if (arcadeManager != null)
        {
            arcadeManager.ShowArcadePopup($"<color=#00e5ff>RACE COURSE SELECTED:</color>\n<size=24><color=#ffd700><b>{courseTitle}</b></color></size>", 3.0f);
        }
        if (voiceComms != null)
        {
            voiceComms.TriggerCallout("OVERWATCH", "[HQ] ABUJA CONTROL", $"Grid locked for {courseTitle}! 3... 2... 1... Green flag!", new Color(0.2f, 0.9f, 1f), 4.0f);
        }
    }

    void ResetRace()
    {
        nextCheckpointIndex = 0;
        elapsedTime = 0f;
        finishedTime = 0f;
        maxSpeedKmh = 0f;
        finalFinishRank = 1;
        beatBestRecord = false;
        careerRewardPaid = false;
        careerLastReward = 0;
        nitroCalloutPlayed = false;
        for (int i = 0; i < rivalFinishTimes.Length; i++)
            rivalFinishTimes[i] = 0f;
        raceFinished = false;
        raceStarted = false;
        countdownTimer = countdownSeconds;
        checkpointBannerTimer = 0f;
        lastCheckpointMessage = "";
        CurrentPlayerProgressDistance = 0f;
        lastProgressWpIdx = 0;
        isGamePaused = false;
        Time.timeScale = 1f;

        if (pauseMenuPanelRect != null)
            pauseMenuPanelRect.gameObject.SetActive(false);

        if (arcadeManager != null)
            arcadeManager.ResetStatsAndObjects();

        if (scoreboardPanelRect != null)
            scoreboardPanelRect.gameObject.SetActive(false);

        if (player != null)
        {
            player.ResetCar(startPosition, startRotation);
            player.controlsEnabled = false;
        }

        // Reset rivals to start grid aligned with current course startPosition & startRotation
        if (rivals != null)
        {
            Vector3 fwd = startRotation * Vector3.forward;
            Vector3 right = startRotation * Vector3.right;
            for (int i = 0; i < rivals.Length; i++)
            {
                if (rivals[i] != null && rivals[i].waypoints != null && rivals[i].waypoints.Length > 0)
                {
                    float lat = (i == 0 || i == 2) ? -4.2f : (i == 1 || i == 4) ? 4.2f : 0f;
                    float back = (i < 2) ? -2.8f : (i < 4) ? -7.2f : -11.0f;
                    Vector3 rPos = startPosition + right * lat + fwd * back;
                    rPos.y = RaceWorldBuilder.GetRoadSurfaceY(rPos.x, rPos.z, startPosition.y) + 0.67f;
                    rivals[i].ResetRival(rPos, startRotation);
                }
            }
        }
    }

    // --- PAUSE MENU SYSTEM ---
    void EnsurePauseMenuUI()
    {
        if (pauseMenuPanelRect != null || hudText == null || hudText.canvas == null)
            return;

        Transform canvasTransform = hudText.canvas.transform;
        Transform existing = canvasTransform.Find("AbujaPauseMenuPanel");
        if (existing != null)
            Destroy(existing.gameObject);

        Font font = hudText.font != null ? hudText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject panelObj = new GameObject("AbujaPauseMenuPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(canvasTransform, false);
        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.color = new Color(0.02f, 0.05f, 0.08f, 0.96f);

        pauseMenuPanelRect = panelObj.GetComponent<RectTransform>();
        pauseMenuPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
        pauseMenuPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
        pauseMenuPanelRect.pivot = new Vector2(0.5f, 0.5f);
        pauseMenuPanelRect.anchoredPosition = Vector2.zero;
        pauseMenuPanelRect.sizeDelta = new Vector2(840f, 520f);

        // Header
        CreateMapRect(pauseMenuPanelRect, "PauseHeaderBG", new Vector2(0f, 222f), new Vector2(824f, 56f), new Color(0.01f, 0.38f, 0.20f, 0.98f));
        CreateMapLabel(pauseMenuPanelRect, font, "★ CAPITAL RACING GAME • GAME PAUSED ★", new Vector2(0f, 222f), new Vector2(800f, 50f), 22, Color.white, FontStyle.Bold);

        // Options List
        GameObject txtObj = new GameObject("PauseOptionsText", typeof(RectTransform), typeof(Text));
        txtObj.transform.SetParent(pauseMenuPanelRect, false);
        pauseMenuOptionsText = txtObj.GetComponent<Text>();
        pauseMenuOptionsText.font = font;
        pauseMenuOptionsText.fontSize = 17;
        pauseMenuOptionsText.color = Color.white;
        pauseMenuOptionsText.alignment = TextAnchor.UpperLeft;
        pauseMenuOptionsText.supportRichText = true;

        RectTransform optRt = txtObj.GetComponent<RectTransform>();
        optRt.anchorMin = new Vector2(0.5f, 0.5f);
        optRt.anchorMax = new Vector2(0.5f, 0.5f);
        optRt.pivot = new Vector2(0.5f, 0.5f);
        optRt.anchoredPosition = new Vector2(0f, 36f);
        optRt.sizeDelta = new Vector2(780f, 300f);

        // Touch-Friendly Pause Action Buttons Row (Graphite organized)
        CreateMenuButton(pauseMenuPanelRect, font, "PauseResumeBtn", "RESUME", new Vector2(-315f, -135f), new Vector2(124f, 48f), 15, new Color(0.184f, 0.42f, 1f, 1f), TogglePauseFromUI);
        CreateMenuButton(pauseMenuPanelRect, font, "PauseRestartBtn", "RESTART", new Vector2(-185f, -135f), new Vector2(124f, 48f), 15, new Color(0.58f, 0.14f, 0.14f, 1f), RestartRaceFromUI);
        CreateMenuButton(pauseMenuPanelRect, font, "PauseCareerBtn", "MAIN MENU", new Vector2(-55f, -135f), new Vector2(124f, 48f), 15, new Color(0.14f, 0.18f, 0.26f, 1f), OpenCareerMenuFromUI);
        CreateMenuButton(pauseMenuPanelRect, font, "PauseLiveryBtn", "LIVERY", new Vector2(75f, -135f), new Vector2(120f, 48f), 15, new Color(0.18f, 0.16f, 0.28f, 1f), () => { player?.CycleLivery(); });
        CreateMenuButton(pauseMenuPanelRect, font, "PauseSkyBtn", "SKY", new Vector2(200f, -135f), new Vector2(115f, 48f), 15, new Color(0.16f, 0.20f, 0.30f, 1f), () => { player?.CycleTimeOfDay(); });
        CreateMenuButton(pauseMenuPanelRect, font, "PauseRadioBtn", "RADIO", new Vector2(320f, -135f), new Vector2(115f, 48f), 15, new Color(0.14f, 0.24f, 0.22f, 1f), () => { radioManager?.CycleStation(1); });

        CreateMenuButton(pauseMenuPanelRect, font, "PauseSteerBtn", "STEER: TOUCH/TILT", new Vector2(-210f, -195f), new Vector2(200f, 42f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            AbujaRush.Core.AbujaGameSettings.SetTiltSteerEnabled(!PlayerCarController.TiltSteerEnabled);
        });
        CreateMenuButton(pauseMenuPanelRect, font, "PauseChatBtn", "RACE CHAT", new Vector2(0f, -195f), new Vector2(180f, 42f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            TogglePauseFromUI();
            AbujaRaceChatManager.Instance?.ToggleChatComposer();
        });
        CreateMenuButton(pauseMenuPanelRect, font, "PauseGarageBtn", "GARAGE & AUDIO", new Vector2(210f, -195f), new Vector2(200f, 42f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
        {
            AbujaRush.UI.AbujaIntroAndGarageUI.EnsureInstance().ToggleGarage();
        });

        pauseMenuPanelRect.gameObject.SetActive(false);
    }

    void TogglePauseGame()
    {
        isGamePaused = !isGamePaused;
        Time.timeScale = isGamePaused ? 0f : 1f;

        EnsurePauseMenuUI();
        if (pauseMenuPanelRect != null)
        {
            pauseMenuPanelRect.gameObject.SetActive(isGamePaused);
            if (isGamePaused)
                pauseMenuPanelRect.SetAsLastSibling();
        }
    }

    void UpdatePauseMenuUI()
    {
        EnsurePauseMenuUI();
        if (pauseMenuPanelRect == null || pauseMenuOptionsText == null)
            return;

        string curLivery = (player != null) ? PlayerCarController.Liveries[player.currentLiveryIndex].name : "SUPER EAGLES";
        string curTimeOfDay = (player != null) ? PlayerCarController.TimeOfDayNames[player.currentTimeOfDayIndex] : "AFTERNOON";
        string curStation = (radioManager != null) ? radioManager.currentStation.ToString() : "ASPHALT ELECTRO";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("<color=#00e5ff><b>HOTKEY QUICK ACTIONS & SETTINGS:</b></color>");
        sb.AppendLine("<color=#37474f>──────────────────────────────────────────────────────────────────────────────────────────</color>");
        sb.AppendLine($"<color=#00e676><b>[ESC]</b></color>  RESUME RACE OVER ABUJA GRAND LOOP");
        sb.AppendLine($"<color=#ff5252><b>[R]</b></color>    RESTART RACE FROM START GRID");
        sb.AppendLine($"<color=#ffd700><b>[Q]</b></color>    CYCLE ABUJA RADIO STATION  <color=#b0bec5>[CURRENT: {curStation}]</color>");
        sb.AppendLine($"<color=#ea80fc><b>[P]</b></color>    CYCLE SUPERCAR PAINT LIVERY  <color=#b0bec5>[CURRENT: {curLivery}]</color>");
        sb.AppendLine($"<color=#ffeb3b><b>[N]</b></color>    CYCLE TIME OF DAY & LIGHTING  <color=#b0bec5>[CURRENT: {curTimeOfDay}]</color>");
        sb.AppendLine($"<color=#00e5ff><b>[L]</b></color>    TOGGLE DUAL XENON PROJECTOR HEADLIGHTS");
        sb.AppendLine($"<color=#80d8ff><b>[C]</b></color>    SWITCH CAMERA VIEW (CHASE / COCKPIT FIRST-PERSON)");
        sb.AppendLine($"<color=#a7ffeb><b>[M]</b></color>    TOGGLE FULL-SCREEN HOLOGRAPHIC GPS CITY MAP");
        sb.AppendLine($"<color=#ffd54f><b>[B]</b></color>    CYCLE LANDMARK & FLYOVER TELEPORTS");
        sb.AppendLine($"<color=#b9f6ca><b>[HOLD V/T]</b></color> PUSH-TO-TALK RADIO   •   <color=#53e6ff><b>[Y]</b></color> OPEN DRIVER TEXT CHAT");
        string sponsorSummary = AbujaBillboardAdManager.Instance != null ? AbujaBillboardAdManager.Instance.GetFeaturedSpotsSummary() : "";
        if (!string.IsNullOrEmpty(sponsorSummary))
        {
            sb.AppendLine($"<color=#ffd76a><b>ABUJA SPONSORS:</b></color> <size=13><color=#cfd8dc>{sponsorSummary}</color></size>");
        }
        sb.AppendLine("<color=#37474f>──────────────────────────────────────────────────────────────────────────────────────────</color>");
        sb.AppendLine("<color=#90a4ae><i>Press [ESC] at any time to unpause and resume full throttle street racing!</i></color>");

        pauseMenuOptionsText.text = sb.ToString();

        // While paused, allow user to trigger the hotkeys directly from the pause screen!
        if (!AbujaRaceChatManager.IsTypingChat)
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                TogglePauseGame();
                ResetRace();
            }
            if (Input.GetKeyDown(KeyCode.Q) && radioManager != null)
            {
                radioManager.CycleStation();
            }
            if (Input.GetKeyDown(KeyCode.P) && player != null)
            {
                player.CycleLivery();
            }
            if (Input.GetKeyDown(KeyCode.N) && player != null)
            {
                player.CycleTimeOfDay();
            }
            if (Input.GetKeyDown(KeyCode.L) && player != null)
            {
                player.ToggleHeadlights();
            }
            if (Input.GetKeyDown(KeyCode.M))
            {
                isFullScreenMap = !isFullScreenMap;
                ApplyMapSizing(isFullScreenMap);
            }
        }
    }

    struct ScoreboardEntry
    {
        public string callsign;
        public string vehicle;
        public float distanceKm;
        public float timeSec;
        public float topSpeed;
        public int driftPts;
        public int totalScore;
        public string voiceStatus;
        public bool isPlayer;
        public float sortKey;
    }

    void EnsureScoreboardUI()
    {
        if (scoreboardPanelRect != null || hudText == null || hudText.canvas == null)
            return;

        Transform canvasTransform = hudText.canvas.transform;
        Transform existing = canvasTransform.Find("AbujaScoreboardPanel");
        if (existing != null)
            Destroy(existing.gameObject);

        Font font = hudText.font != null ? hudText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject panelObj = new GameObject("AbujaScoreboardPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(canvasTransform, false);
        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.color = new Color(0.02f, 0.05f, 0.09f, 0.95f);

        scoreboardPanelRect = panelObj.GetComponent<RectTransform>();
        scoreboardPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
        scoreboardPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
        scoreboardPanelRect.pivot = new Vector2(0.5f, 0.5f);
        scoreboardPanelRect.anchoredPosition = new Vector2(-60f, 10f);
        scoreboardPanelRect.sizeDelta = new Vector2(960f, 520f);

        // Top Gold/Green Accent Header Bar
        CreateMapRect(scoreboardPanelRect, "ScoreboardHeaderBG", new Vector2(0f, 222f), new Vector2(944f, 62f), new Color(0.01f, 0.36f, 0.18f, 0.98f));
        scoreboardTitleText = CreateMapLabel(scoreboardPanelRect, font, "★ ABUJA GRAND LOOP • OFFICIAL SCOREBOARD ★", new Vector2(0f, 222f), new Vector2(920f, 58f), 24, Color.white, FontStyle.Bold);

        // Main Standings Table Area
        CreateMapRect(scoreboardPanelRect, "ScoreboardTableBG", new Vector2(0f, 10f), new Vector2(936f, 340f), new Color(0.04f, 0.09f, 0.14f, 0.95f));

        GameObject tableTxtObj = new GameObject("ScoreboardTableText", typeof(RectTransform), typeof(Text));
        tableTxtObj.transform.SetParent(scoreboardPanelRect, false);
        scoreboardTableText = tableTxtObj.GetComponent<Text>();
        scoreboardTableText.font = font;
        scoreboardTableText.fontSize = 15;
        scoreboardTableText.color = Color.white;
        scoreboardTableText.alignment = TextAnchor.UpperLeft;
        scoreboardTableText.supportRichText = true;
        scoreboardTableText.horizontalOverflow = HorizontalWrapMode.Overflow;
        scoreboardTableText.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform tableRt = scoreboardTableText.GetComponent<RectTransform>();
        tableRt.anchorMin = new Vector2(0.5f, 0.5f);
        tableRt.anchorMax = new Vector2(0.5f, 0.5f);
        tableRt.pivot = new Vector2(0.5f, 0.5f);
        tableRt.anchoredPosition = new Vector2(0f, 10f);
        tableRt.sizeDelta = new Vector2(900f, 370f);

        // Footer Bar
        CreateMapRect(scoreboardPanelRect, "ScoreboardFooterBG", new Vector2(0f, -212f), new Vector2(944f, 58f), new Color(0.01f, 0.20f, 0.28f, 0.98f));
        scoreboardFooterText = CreateMapLabel(scoreboardPanelRect, font, "", new Vector2(0f, -212f), new Vector2(470f, 54f), 15, new Color(0.85f, 0.96f, 1f), FontStyle.Bold);

        scoreboardRaceAgainBtn = CreateMenuButton(scoreboardPanelRect, font, "ScoreboardRaceAgainBtn", "RACE AGAIN", new Vector2(-345f, -212f), new Vector2(190f, 44f), 16, new Color(0.01f, 0.50f, 0.25f, 1f), RestartRaceFromUI);
        scoreboardCareerBtn = CreateMenuButton(scoreboardPanelRect, font, "ScoreboardCareerBtn", "CAREER MENU", new Vector2(345f, -212f), new Vector2(190f, 44f), 16, new Color(0.06f, 0.24f, 0.42f, 1f), OpenCareerMenuFromUI);
        if (scoreboardRaceAgainBtn != null) scoreboardRaceAgainBtn.gameObject.SetActive(false);
        if (scoreboardCareerBtn != null) scoreboardCareerBtn.gameObject.SetActive(false);

        scoreboardPanelRect.gameObject.SetActive(false);
    }

    void UpdateScoreboardUI()
    {
        EnsureScoreboardUI();
        if (scoreboardPanelRect == null)
            return;

        bool shouldShow = raceFinished || Input.GetKey(KeyCode.Tab);
        if (scoreboardPanelRect.gameObject.activeSelf != shouldShow)
            scoreboardPanelRect.gameObject.SetActive(shouldShow);

        if (!shouldShow)
            return;

        scoreboardPanelRect.SetAsLastSibling();
        if (scoreboardRaceAgainBtn != null) scoreboardRaceAgainBtn.gameObject.SetActive(raceFinished);
        if (scoreboardCareerBtn != null) scoreboardCareerBtn.gameObject.SetActive(raceFinished);

        int playerRank = raceFinished ? finalFinishRank : CalculateRacePosition();
        string headerStatus = raceFinished
            ? (playerRank == 1 ? "<color=#ffd700>🏆 1ST PLACE VICTORY! — ABUJA GRAND PRIX CHAMPION 🏆</color>" : $"<color=#00e5ff>★ RACE COMPLETE — {GetOrdinal(playerRank)} PLACE FINISH ★</color>")
            : "<color=#00e676>📡 LIVE RACE STANDINGS & VOICE LOBBY (HOLDING TAB)</color>";

        scoreboardTitleText.supportRichText = true;
        string courseDescription = RaceBootstrap.GetCourseTitle(CurrentCourseMode);
        scoreboardTitleText.text = $"{headerStatus}\n<size=15><color=#b0bec5>COURSE: {courseDescription}</color></size>";

        ScoreboardEntry[] entries = new ScoreboardEntry[1 + rivalFinishTimes.Length];

        float pProg = raceFinished ? CircuitLengthMeters : CurrentPlayerProgressDistance;
        float pTime = raceFinished ? finishedTime : elapsedTime;
        int pDrift = player != null ? Mathf.RoundToInt(player.DriftScore) : 0;
        int pStunt = arcadeManager != null ? arcadeManager.TotalStuntScore : 0;
        int pKnockdowns = arcadeManager != null ? arcadeManager.KnockdownCount : 0;
        int pRolls = arcadeManager != null ? arcadeManager.BarrelRollCount : 0;
        float pTopSpd = Mathf.Max(maxSpeedKmh, player != null ? player.SpeedKmh : 0f);
        int pScore = Mathf.RoundToInt((pProg * 1.5f) + pDrift + pStunt + (raceFinished ? Mathf.Max(0f, (4 - playerRank) * 1500f) : 0f));
        bool pTalking = voiceComms != null && voiceComms.IsPlayerTalking;

        entries[0] = new ScoreboardEntry
        {
            callsign = "[NG] YOU (PLAYER 1)",
            vehicle = "Abuja Street GT",
            distanceKm = raceFinished ? (CircuitLengthMeters / 1000f) : (pProg / 1000f),
            timeSec = pTime,
            topSpeed = pTopSpd,
            driftPts = pDrift + pStunt,
            totalScore = pScore,
            voiceStatus = pTalking ? "<color=#00e676>🔊 TALKING</color>" : "<color=#90a4ae>🎙️ MIC READY</color>",
            isPlayer = true,
            sortKey = raceFinished ? -pTime : pProg
        };

        string activeNpc = voiceComms != null ? voiceComms.ActiveNpcSpeaker : "";

        for (int i = 0; i < rivalFinishTimes.Length; i++)
        {
            RivalCarAI r = (rivals != null && i < rivals.Length) ? rivals[i] : null;
            float rProg = r != null ? Mathf.Clamp(r.TrackProgressDistance, 0f, CircuitLengthMeters) : 0f;
            float rTime = (rivalFinishTimes[i] > 0f) ? rivalFinishTimes[i] : elapsedTime;
            string rCallsign = i == 0 ? "[ABJ] EAGLE-1" : i == 1 ? "[ASO] APEX-ACTUAL" : i == 2 ? "[ZUMA] RED SAND" : i == 3 ? "[NILE] BLUE NILE" : "[CBD] GREEN CITY";
            string rVehicle = i == 0 ? "Super Eagles V8" : i == 1 ? "Abuja Apex Coupe" : i == 2 ? "Zuma GT-R" : i == 3 ? "Nile Sport RS" : "Capital X Coupe";
            float rTopSpd = 218f - i * 3f;
            int rDrift = 840 - i * 30;
            bool rTalking = !string.IsNullOrEmpty(activeNpc) && activeNpc.Contains(i == 0 ? "EAGLE-1" : i == 1 ? "APEX" : rCallsign);
            int rScore = Mathf.RoundToInt((rProg * 1.4f) + rDrift + 1500f);

            entries[i + 1] = new ScoreboardEntry
            {
                callsign = rCallsign,
                vehicle = rVehicle,
                distanceKm = (rivalFinishTimes[i] > 0f || raceFinished) ? (CircuitLengthMeters / 1000f) : (rProg / 1000f),
                timeSec = rTime,
                topSpeed = rTopSpd,
                driftPts = rDrift,
                totalScore = rScore,
                voiceStatus = rTalking ? "<color=#ffd54f>🔊 SPEAKING</color>" : "<color=#546e7a>🔈 CH-01</color>",
                isPlayer = false,
                sortKey = raceFinished ? -rTime : rProg
            };
        }

        // Sort entries by sortKey descending
        for (int a = 0; a < entries.Length - 1; a++)
        {
            for (int b = a + 1; b < entries.Length; b++)
            {
                if (entries[b].sortKey > entries[a].sortKey)
                {
                    ScoreboardEntry tmp = entries[a];
                    entries[a] = entries[b];
                    entries[b] = tmp;
                }
            }
        }

        string bestStr = HasBestTime() ? FormatTime(PlayerPrefs.GetFloat(GetBestTimeKey())) : "--:--.--";
        string recBadge = (raceFinished && beatBestRecord) ? "  <color=#00e676><b>★ NEW COURSE RECORD! ★</b></color>" : "";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine("<color=#00e5ff><b>RANK   VOICE STATUS     CALLSIGN / RACER          VEHICLE             DIST       TIME        TOP SPD    STUNTS    SCORE</b></color>");
        sb.AppendLine("<color=#37474f>────────────────────────────────────────────────────────────────────────────────────────────────────────────────</color>");

        for (int idx = 0; idx < entries.Length; idx++)
        {
            ScoreboardEntry e = entries[idx];
            string rankStr = $"#{idx + 1}";
            string rowColor = e.isPlayer ? "#00e676" : "#eceff1";
            string marker = e.isPlayer ? "▶ " : "   ";

            sb.AppendLine(
                $"<color={rowColor}><b>{marker}{rankStr,-4}</b></color> {e.voiceStatus,-28} <color={rowColor}><b>{e.callsign,-22}</b></color> {e.vehicle,-17}  " +
                $"<b>{e.distanceKm:0.00} KM</b>   <b>{FormatTime(e.timeSec)}</b>   {e.topSpeed:0} KM/H   +{e.driftPts,-6}   <color=#ffd700><b>{e.totalScore} XP</b></color>"
            );
            sb.AppendLine();
        }

        sb.AppendLine("<color=#37474f>────────────────────────────────────────────────────────────────────────────────────────────────────────────────</color>");
        sb.AppendLine($"<color=#b0bec5>BEST RECORD: <color=#ffd700><b>{bestStr}</b></color>{recBadge}   |   TOP SPEED: <color=#00e5ff><b>{pTopSpd:0} KM/H</b></color>   |   STUNTS: <color=#ffd54f><b>+{pStunt + pDrift} PTS</b></color>   |   KDs: <color=#ff5252><b>{pKnockdowns}</b></color>   |   ROLLS: <color=#ea80fc><b>{pRolls}</b></color></color>");

        if (voiceComms != null && !string.IsNullOrEmpty(voiceComms.ActiveRadioLine))
        {
            sb.AppendLine($"\n<color=#00e5ff><b>🔊 LIVE LOBBY COMMS:</b></color> <color=#ffffff><i>{voiceComms.ActiveRadioLine}</i></color>");
        }
        else if (pTalking)
        {
            sb.AppendLine("\n<color=#00e676><b>🔊 [NG] YOU ARE TRANSMITTING VOICE TO LOBBY...</b></color>");
        }
        else
        {
            sb.AppendLine("\n<color=#78909c><i>🎙️ Post-Race Lobby Voice Channel Active — Hold [V] or [T] to talk with rival drivers!</i></color>");
        }

        scoreboardTableText.text = sb.ToString();

        scoreboardFooterText.supportRichText = true;
        scoreboardFooterText.text = raceFinished
            ? $"<color=#00e676><b>PRESS [R] OR [ENTER] TO RACE AGAIN</b></color>   •   <color=#ffd700><b>CAREER +{careerLastReward:N0} CREDITS</b></color>   •   <color=#00e5ff><b>[C] CAREER EVENTS</b></color>"
            : "RELEASE [TAB] TO RETURN TO COCKPIT   •   HOLD [V] OR [T] TO TALK OVER RADIO";
    }

    private RectTransform roadMapContentRect;
    private RectTransform roadMapStaticRect;
    private RectTransform roadMapDotsRect;
    private RectTransform roadMapEdgeOverlayRect;
    private RectTransform roadMapFooterBgRt;
    private Text roadMapFooterText;
    private RectTransform playerMapDot;
    private RectTransform nextCpBeacon;
    private Image nextCpBeaconImg;
    private RectTransform nextCpEdgePointer;
    private Text nextCpEdgeLabel;
    private RectTransform destBeacon;
    private RectTransform destEdgePointer;
    private Text destEdgeLabel;
    private Text careerDiffToggleText;
    private RectTransform[] rivalMapDots;
    private Text[] rivalMapLabels;
    private RectTransform[] rivalEdgePointers;
    private Text[] rivalEdgeLabels;
    private Font cachedMapFont;
    private static Sprite mapCircleSprite;
    private static Sprite mapArrowSprite;

    private static float ActiveMapMinX => AbujaRealGisData.IsLoaded ? AbujaRealGisData.Data.minX : -1750f;
    private static float ActiveMapMaxX => AbujaRealGisData.IsLoaded ? AbujaRealGisData.Data.maxX : 250f;
    private static float ActiveMapMinZ => AbujaRealGisData.IsLoaded ? AbujaRealGisData.Data.minZ : -600f;
    private static float ActiveMapMaxZ => AbujaRealGisData.IsLoaded ? AbujaRealGisData.Data.maxZ : 2300f;
    private static float ActiveMapWidthPx => AbujaRealGisData.IsLoaded ? 1040f : 850f;
    private static float ActiveMapHeightPx => 510f;

    private static void EnsureMapSprites()
    {
        if (mapCircleSprite == null)
        {
            const int sz = 32;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (sz * 0.5f);
                    float alpha = Mathf.Clamp01((0.96f - d) * 14f);
                    float rim = d > 0.72f ? 0.25f : 1.0f;
                    tex.SetPixel(x, y, new Color(rim, rim, rim, alpha));
                }
            }
            tex.Apply();
            mapCircleSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        }

        if (mapArrowSprite == null)
        {
            const int sz = 32;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f; // -1 bottom, +1 top (tip)
                for (int x = 0; x < sz; x++)
                {
                    float nx = Mathf.Abs((x / (float)(sz - 1)) * 2f - 1f);
                    // Sharp upward navigation chevron with notched tail
                    float halfW = Mathf.Clamp01((1.0f - ny) * 0.44f);
                    float notchY = -0.82f + (0.42f * (1f - Mathf.Clamp01(nx / 0.58f)));
                    bool inside = ny <= 0.92f && ny >= notchY && nx <= halfW;
                    bool border = ny <= 0.98f && ny >= notchY - 0.12f && nx <= halfW + 0.10f;
                    if (inside)
                        tex.SetPixel(x, y, Color.white);
                    else if (border)
                        tex.SetPixel(x, y, new Color(0.02f, 0.04f, 0.08f, 0.92f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            mapArrowSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        }
    }

    private float GetActiveMapZoom(bool fullScreen)
    {
        if (fullScreen)
            return 1.0f;
        if (CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
            return Mathf.Min(320f / ActiveMapWidthPx, 214f / ActiveMapHeightPx);
        if (!AbujaRealGisData.IsLoaded)
            return 1.0f;
        // Compressed 1:5 map (~5.45 km wide) uses 1.35x so corner radar shows ~1.3 km across; 1:1 uses 1.70x
        bool compactGis = (ActiveMapMaxX - ActiveMapMinX) < 10000f;
        return compactGis ? 1.35f : 1.70f;
    }

    void ApplyMapSizing(bool fullScreen)
    {
        if (roadMapPanelRt == null)
            return;

        float baseW = ActiveMapWidthPx;
        float baseH = ActiveMapHeightPx;
        float viewW = fullScreen ? baseW : 340f;
        float viewH = fullScreen ? baseH : 230f;
        float footerH = 22f;

        if (fullScreen)
        {
            roadMapPanelRt.SetAsLastSibling();
            roadMapPanelRt.anchorMin = new Vector2(0.5f, 0.5f);
            roadMapPanelRt.anchorMax = new Vector2(0.5f, 0.5f);
            roadMapPanelRt.pivot = new Vector2(0.5f, 0.5f);
            roadMapPanelRt.anchoredPosition = Vector2.zero;
            roadMapPanelRt.sizeDelta = new Vector2(1080f, 602f);
        }
        else
        {
            roadMapPanelRt.anchorMin = new Vector2(1f, 1f);
            roadMapPanelRt.anchorMax = new Vector2(1f, 1f);
            roadMapPanelRt.pivot = new Vector2(1f, 1f);
            roadMapPanelRt.anchoredPosition = new Vector2(-24f, -24f);
            roadMapPanelRt.sizeDelta = new Vector2(viewW + 16f, viewH + 46f + footerH);
        }

        float frameH = roadMapPanelRt.sizeDelta.y;
        float headerH = fullScreen ? 36f : 28f;
        float headerY = frameH * 0.5f - headerH * 0.5f - 6f;
        float footerY = -frameH * 0.5f + footerH * 0.5f + 5f;
        float mapCenterY = (headerY - headerH * 0.5f + footerY + footerH * 0.5f) * 0.5f;

        if (roadMapHeaderBgRt != null)
        {
            roadMapHeaderBgRt.anchoredPosition = new Vector2(0f, headerY);
            roadMapHeaderBgRt.sizeDelta = new Vector2(roadMapPanelRt.sizeDelta.x - 12f, headerH);
        }
        if (roadMapAccentRt != null)
        {
            roadMapAccentRt.anchoredPosition = new Vector2(0f, headerY + headerH * 0.5f - 1.5f);
            roadMapAccentRt.sizeDelta = new Vector2(roadMapPanelRt.sizeDelta.x - 12f, 3f);
        }
        if (roadMapFooterBgRt != null)
        {
            roadMapFooterBgRt.anchoredPosition = new Vector2(0f, footerY);
            roadMapFooterBgRt.sizeDelta = new Vector2(roadMapPanelRt.sizeDelta.x - 12f, footerH);
        }
        if (roadMapFooterText != null)
        {
            RectTransform frt = roadMapFooterText.rectTransform;
            frt.anchoredPosition = new Vector2(0f, footerY);
            frt.sizeDelta = new Vector2(roadMapPanelRt.sizeDelta.x - 22f, footerH);
            roadMapFooterText.fontSize = fullScreen ? 11 : 9;
        }
        if (roadMapTitleText != null)
        {
            RectTransform trt = roadMapTitleText.rectTransform;
            trt.anchoredPosition = new Vector2(0f, headerY);
            trt.sizeDelta = new Vector2(roadMapPanelRt.sizeDelta.x - 24f, headerH);
            roadMapTitleText.fontSize = fullScreen ? 13 : 10;
            if (CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
            {
                roadMapTitleText.text = fullScreen
                    ? $"{RaceBootstrap.GetCourseTitle(CurrentCourseMode)}  •  [M] CLOSE"
                    : "DRIFT RADAR  •  [M] FULL MAP";
            }
            else if (AbujaRealGisData.IsLoaded)
            {
                roadMapTitleText.text = fullScreen
                    ? $"ABUJA CITY GATE ↔ INT'L AIRPORT ({CircuitLengthMeters / 1000f:0.0} KM)  •  [M] CLOSE"
                    : "LIVE GPS RADAR  •  [M] FULL MAP";
            }
            else
            {
                roadMapTitleText.text = fullScreen
                    ? $"{RaceBootstrap.GetCourseTitle(CurrentCourseMode)}  •  [M] CLOSE"
                    : "LIVE GPS RADAR  •  [M] FULL MAP";
            }
        }

        if (roadMapCanvasRt != null)
        {
            roadMapCanvasRt.anchoredPosition = new Vector2(0f, mapCenterY);
            roadMapCanvasRt.sizeDelta = new Vector2(viewW, viewH);
            roadMapCanvasRt.localScale = Vector3.one;
        }
        if (roadMapEdgeOverlayRect != null)
        {
            roadMapEdgeOverlayRect.anchoredPosition = new Vector2(0f, mapCenterY);
            roadMapEdgeOverlayRect.sizeDelta = new Vector2(viewW, viewH);
            roadMapEdgeOverlayRect.gameObject.SetActive(!fullScreen);
        }

        UpdateMapLayerTransform();
    }

    void UpdateMapLayerTransform()
    {
        if (roadMapStaticRect == null || roadMapDotsRect == null)
            return;

        float zoom = GetActiveMapZoom(isFullScreenMap);
        float baseW = ActiveMapWidthPx;
        float baseH = ActiveMapHeightPx;
        roadMapStaticRect.anchorMin = new Vector2(0.5f, 0.5f);
        roadMapStaticRect.anchorMax = new Vector2(0.5f, 0.5f);
        roadMapStaticRect.pivot = new Vector2(0.5f, 0.5f);
        roadMapStaticRect.sizeDelta = new Vector2(baseW, baseH);
        roadMapStaticRect.localScale = new Vector3(zoom, zoom, 1f);

        roadMapDotsRect.anchorMin = new Vector2(0.5f, 0.5f);
        roadMapDotsRect.anchorMax = new Vector2(0.5f, 0.5f);
        roadMapDotsRect.pivot = new Vector2(0.5f, 0.5f);
        roadMapDotsRect.sizeDelta = new Vector2(baseW, baseH);
        roadMapDotsRect.localScale = new Vector3(zoom, zoom, 1f);

        Vector2 panOffset = Vector2.zero;
        if (!isFullScreenMap && CurrentCourseMode != RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift && player != null)
        {
            Vector2 pNative = WorldToMapPosition(player.transform.position.x, player.transform.position.z);
            panOffset = -pNative * zoom;
        }
        roadMapStaticRect.anchoredPosition = panOffset;
        roadMapDotsRect.anchoredPosition = panOffset;

        float invZoom = Mathf.Clamp(1.0f / Mathf.Max(0.2f, zoom), 0.45f, 2.8f);
        if (playerMapDot != null)
            playerMapDot.localScale = new Vector3(invZoom, invZoom, 1f);
        if (nextCpBeacon != null)
        {
            float pulse = 1.0f + 0.28f * Mathf.Sin(Time.unscaledTime * 6.5f);
            nextCpBeacon.localScale = new Vector3(invZoom * pulse, invZoom * pulse, 1f);
        }
        if (rivalMapDots != null)
        {
            for (int i = 0; i < rivalMapDots.Length; i++)
            {
                if (rivalMapDots[i] != null)
                    rivalMapDots[i].localScale = new Vector3(invZoom, invZoom, 1f);
            }
        }
    }

    Color GetRivalMarkerColor(int index)
    {
        if (index == 0) return new Color(1.0f, 0.23f, 0.19f, 1f); // R1 Crimson-Orange
        if (index == 1) return new Color(1.0f, 0.84f, 0.04f, 1f); // R2 Electric Gold
        if (index == 2) return new Color(0.18f, 0.72f, 1.0f, 1f); // R3 Sky Blue
        if (index == 3) return new Color(0.92f, 0.28f, 1.0f, 1f); // R4 Neon Magenta
        return new Color(0.45f, 1.0f, 0.28f, 1f);                 // R5 Lime Green
    }

    void ClearTransformChildren(RectTransform rt)
    {
        if (rt == null) return;
        for (int i = rt.childCount - 1; i >= 0; i--)
        {
            Object.Destroy(rt.GetChild(i).gameObject);
        }
    }

    void RebuildDynamicMapMarkers()
    {
        EnsureMapSprites();
        if (roadMapDotsRect == null)
            return;

        Font font = cachedMapFont != null ? cachedMapFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        ClearTransformChildren(roadMapDotsRect);
        ClearTransformChildren(roadMapEdgeOverlayRect);

        // 1. Pulsing next-checkpoint beacon + Final Destination (DEST) gold beacon
        nextCpBeacon = CreateMapSpriteMarker(roadMapDotsRect, "NextCheckpointBeacon", mapCircleSprite, Vector2.zero, new Vector2(18f, 18f), new Color(0.0f, 0.96f, 1.0f, 0.95f));
        nextCpBeaconImg = nextCpBeacon.GetComponent<Image>();
        CreateMapLabel(nextCpBeacon, font, "NEXT", new Vector2(0f, 14f), new Vector2(46f, 14f), 8, new Color(0.35f, 1f, 1f), FontStyle.Bold);

        destBeacon = CreateMapSpriteMarker(roadMapDotsRect, "DestinationBeacon", mapCircleSprite, Vector2.zero, new Vector2(20f, 20f), new Color(1.0f, 0.84f, 0.08f, 0.98f));
        CreateMapLabel(destBeacon, font, "★ DEST", new Vector2(0f, -15f), new Vector2(58f, 14f), 8, new Color(1.0f, 0.88f, 0.25f), FontStyle.Bold);

        // 2. Live Competitor Dots (circle + white halo + dynamic ahead/behind status label)
        int rivalCount = rivals != null ? rivals.Length : 0;
        rivalMapDots = new RectTransform[rivalCount];
        rivalMapLabels = new Text[rivalCount];
        rivalEdgePointers = new RectTransform[rivalCount];
        rivalEdgeLabels = new Text[rivalCount];

        for (int i = 0; i < rivalCount; i++)
        {
            Color col = GetRivalMarkerColor(i);
            RectTransform dot = CreateMapSpriteMarker(roadMapDotsRect, $"RivalDot_{i}", mapCircleSprite, Vector2.zero, new Vector2(16f, 16f), col);
            RectTransform halo = CreateMapSpriteMarker(dot, "Halo", mapCircleSprite, Vector2.zero, new Vector2(21f, 21f), new Color(1f, 1f, 1f, 0.92f));
            halo.SetAsFirstSibling();
            Text lbl = CreateMapLabel(dot, font, $"R{i + 1}", new Vector2(0f, 13f), new Vector2(88f, 16f), 9, col, FontStyle.Bold);
            rivalMapDots[i] = dot;
            rivalMapLabels[i] = lbl;

            if (roadMapEdgeOverlayRect != null)
            {
                RectTransform ep = CreateMapSpriteMarker(roadMapEdgeOverlayRect, $"RivalEdge_{i}", mapArrowSprite, Vector2.zero, new Vector2(14f, 14f), col);
                Text elbl = CreateMapLabel(ep, font, $"R{i + 1}", new Vector2(0f, 12f), new Vector2(68f, 14f), 8, col, FontStyle.Bold);
                ep.gameObject.SetActive(false);
                rivalEdgePointers[i] = ep;
                rivalEdgeLabels[i] = elbl;
            }
        }

        // 3. Off-radar edge pointers for next checkpoint & final destination
        if (roadMapEdgeOverlayRect != null)
        {
            nextCpEdgePointer = CreateMapSpriteMarker(roadMapEdgeOverlayRect, "NextCpEdge", mapArrowSprite, Vector2.zero, new Vector2(15f, 15f), new Color(0.0f, 0.96f, 1.0f, 1f));
            nextCpEdgeLabel = CreateMapLabel(nextCpEdgePointer, font, "NEXT", new Vector2(0f, 12f), new Vector2(76f, 14f), 8, new Color(0.4f, 1f, 1f), FontStyle.Bold);
            nextCpEdgePointer.gameObject.SetActive(false);

            destEdgePointer = CreateMapSpriteMarker(roadMapEdgeOverlayRect, "DestEdge", mapArrowSprite, Vector2.zero, new Vector2(16f, 16f), new Color(1.0f, 0.84f, 0.08f, 1f));
            destEdgeLabel = CreateMapLabel(destEdgePointer, font, "★ DEST", new Vector2(0f, -12f), new Vector2(84f, 14f), 8, new Color(1.0f, 0.88f, 0.25f), FontStyle.Bold);
            destEdgePointer.gameObject.SetActive(false);
        }

        // 4. Directional Player Heading Arrow (always drawn on top)
        playerMapDot = CreateMapSpriteMarker(roadMapDotsRect, "PlayerCarDot", mapArrowSprite, Vector2.zero, new Vector2(20f, 20f), new Color(0.0f, 1.0f, 0.48f, 1f));
        CreateMapLabel(playerMapDot, font, "YOU", new Vector2(0f, 15f), new Vector2(48f, 16f), 9, new Color(0.2f, 1f, 0.6f), FontStyle.Bold);
    }

    void EnsureAbujaRoadMapUI()
    {
        if (roadMapContentRect != null || hudText == null || hudText.canvas == null)
            return;

        EnsureMapSprites();
        Transform canvasTransform = hudText.canvas.transform;
        Transform existing = canvasTransform.Find("AbujaRoadMapPanel");
        if (existing != null)
        {
            Object.Destroy(existing.gameObject);
        }

        Font font = hudText.font != null ? hudText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        cachedMapFont = font;
        float mapW = ActiveMapWidthPx;
        float mapH = ActiveMapHeightPx;

        // Obsidian outer frame panel (top-right corner radar, or centered crisp 1:1 full-screen overview)
        GameObject panelObj = new GameObject("AbujaRoadMapPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(canvasTransform, false);
        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.color = new Color(0.03f, 0.05f, 0.09f, 0.94f);
        panelImg.raycastTarget = false;

        roadMapPanelRt = panelObj.GetComponent<RectTransform>();
        roadMapPanelRt.anchorMin = new Vector2(1f, 1f);
        roadMapPanelRt.anchorMax = new Vector2(1f, 1f);
        roadMapPanelRt.pivot = new Vector2(1f, 1f);
        roadMapPanelRt.anchoredPosition = new Vector2(-24f, -24f);
        roadMapPanelRt.sizeDelta = new Vector2(356f, 298f);

        // Top header bar with emerald accent stripe + bottom live gap footer strip
        roadMapHeaderBgRt = CreateMapRect(roadMapPanelRt, "HeaderBG", Vector2.zero, new Vector2(344f, 28f), new Color(0.05f, 0.09f, 0.14f, 0.96f));
        roadMapAccentRt = CreateMapRect(roadMapPanelRt, "HeaderAccent", Vector2.zero, new Vector2(344f, 3f), new Color(0.0f, 0.86f, 0.52f, 1f));
        roadMapTitleText = CreateMapLabel(roadMapPanelRt, font, "LIVE GPS RADAR  •  [M] FULL MAP", Vector2.zero, new Vector2(332f, 26f), 10, new Color(0.86f, 0.99f, 0.93f), FontStyle.Bold);

        roadMapFooterBgRt = CreateMapRect(roadMapPanelRt, "FooterBG", Vector2.zero, new Vector2(344f, 22f), new Color(0.04f, 0.07f, 0.12f, 0.96f));
        roadMapFooterText = CreateMapLabel(roadMapPanelRt, font, "NEXT: --  •  POS --", Vector2.zero, new Vector2(334f, 20f), 9, new Color(0.76f, 0.92f, 1f), FontStyle.Bold);
        roadMapFooterText.supportRichText = true;

        // Inner map canvas area with RectMask2D so zoomed radar cleanly clips at frame edge
        GameObject mapAreaObj = new GameObject("MapCanvasArea", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        mapAreaObj.transform.SetParent(roadMapPanelRt, false);
        Image mapAreaImg = mapAreaObj.GetComponent<Image>();
        mapAreaImg.color = new Color(0.04f, 0.07f, 0.09f, 0.98f);
        mapAreaImg.raycastTarget = false;

        roadMapContentRect = mapAreaObj.GetComponent<RectTransform>();
        roadMapCanvasRt = roadMapContentRect;
        roadMapContentRect.anchorMin = new Vector2(0.5f, 0.5f);
        roadMapContentRect.anchorMax = new Vector2(0.5f, 0.5f);
        roadMapContentRect.pivot = new Vector2(0.5f, 0.5f);
        roadMapContentRect.anchoredPosition = new Vector2(0f, -6f);
        roadMapContentRect.sizeDelta = new Vector2(340f, 230f);

        GameObject staticLayerObj = new GameObject("MapStaticLayer", typeof(RectTransform));
        staticLayerObj.transform.SetParent(roadMapContentRect, false);
        roadMapStaticRect = staticLayerObj.GetComponent<RectTransform>();
        roadMapStaticRect.anchorMin = new Vector2(0.5f, 0.5f);
        roadMapStaticRect.anchorMax = new Vector2(0.5f, 0.5f);
        roadMapStaticRect.pivot = new Vector2(0.5f, 0.5f);
        roadMapStaticRect.anchoredPosition = Vector2.zero;
        roadMapStaticRect.sizeDelta = new Vector2(mapW, mapH);

        GameObject dotsLayerObj = new GameObject("MapDynamicDotsLayer", typeof(RectTransform));
        dotsLayerObj.transform.SetParent(roadMapContentRect, false);
        roadMapDotsRect = dotsLayerObj.GetComponent<RectTransform>();
        roadMapDotsRect.anchorMin = new Vector2(0.5f, 0.5f);
        roadMapDotsRect.anchorMax = new Vector2(0.5f, 0.5f);
        roadMapDotsRect.pivot = new Vector2(0.5f, 0.5f);
        roadMapDotsRect.anchoredPosition = Vector2.zero;
        roadMapDotsRect.sizeDelta = new Vector2(mapW, mapH);

        // Unclipped overlay sibling for off-radar edge pointers (corner radar mode only)
        GameObject edgeObj = new GameObject("MapEdgeOverlay", typeof(RectTransform));
        edgeObj.transform.SetParent(roadMapPanelRt, false);
        roadMapEdgeOverlayRect = edgeObj.GetComponent<RectTransform>();
        roadMapEdgeOverlayRect.anchorMin = new Vector2(0.5f, 0.5f);
        roadMapEdgeOverlayRect.anchorMax = new Vector2(0.5f, 0.5f);
        roadMapEdgeOverlayRect.pivot = new Vector2(0.5f, 0.5f);
        roadMapEdgeOverlayRect.anchoredPosition = new Vector2(0f, -6f);
        roadMapEdgeOverlayRect.sizeDelta = new Vector2(340f, 230f);

        if (CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
        {
            Vector3 center = RaceBootstrap.LifeCampLoopCenter;
            DrawWorldRoadOnMap("LifeCamp_Map_CentralPlot", center.x, center.z, 330f, 250f, new Color(0.10f, 0.36f, 0.18f, 0.90f));
            Vector3[] route = RaceBootstrap.LifeCampDriftWaypoints;
            for (int i = 1; i < route.Length; i++)
            {
                Vector2 previous = new Vector2(route[i - 1].x, route[i - 1].z);
                Vector2 current = new Vector2(route[i].x, route[i].z);
                DrawMapSegment(previous, current, 8f, new Color(0.04f, 0.28f, 0.20f, 0.95f), $"LifeCamp_Map_Casing_{i}");
                DrawMapSegment(previous, current, 4f, new Color(0.45f, 0.5f, 0.52f, 1f), $"LifeCamp_Map_Road_{i}");
            }
            bool isAirportDrift = AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _);
            CreateWorldLabelOnMap(font, isAirportDrift ? "AIRPORT ROUNDABOUT DRIFT" : "LIFE CAMP ROUNDABOUT", center.x, center.z + 10f, 11, new Color(0.3f, 1f, 0.6f));
            CreateWorldLabelOnMap(font, isAirportDrift ? "BILL CLINTON DRIVE" : "SHEHU YAR'ADUA WAY", center.x + 220f, center.z + 70f, 9, new Color(0.85f, 0.95f, 1f));
            CreateWorldLabelOnMap(font, isAirportDrift ? "AVIATION VILLAGE LINK" : "OLD GWARINPA ROAD", center.x - 220f, center.z + 20f, 9, new Color(0.85f, 0.95f, 1f));
            CreateWorldLabelOnMap(font, isAirportDrift ? "AIRPORT EXPRESSWAY" : "RING ROAD 2", center.x - 20f, center.z - 205f, 9, new Color(0.85f, 0.95f, 1f));
            for (int i = 0; i < RaceBootstrap.LifeCampDriftCheckpoints.Length; i++)
            {
                RaceBootstrap.CheckpointDef checkpoint = RaceBootstrap.LifeCampDriftCheckpoints[i];
                bool isFinish = i == RaceBootstrap.LifeCampDriftCheckpoints.Length - 1;
                Color checkpointColor = isFinish ? new Color(1f, 0.84f, 0.1f, 0.95f) : new Color(0f, 0.95f, 1f, 0.85f);
                DrawWorldRoadOnMap($"LifeCamp_Map_CP_{i}", checkpoint.position.x, checkpoint.position.z, 18f, 18f, checkpointColor);
            }
        }
        else if (AbujaRealGisData.IsLoaded)
        {
            AbujaGisManifest gis = AbujaRealGisData.Data;
            Texture2D satTex = AbujaRealGisData.LoadSatelliteTexture();
            if (satTex != null)
            {
                GameObject satObj = new GameObject("SatelliteBackdrop", typeof(RectTransform), typeof(RawImage));
                satObj.transform.SetParent(roadMapStaticRect, false);
                RawImage satImg = satObj.GetComponent<RawImage>();
                satImg.texture = satTex;
                satImg.color = new Color(0.72f, 0.84f, 0.86f, 0.94f);
                satImg.raycastTarget = false;
                RectTransform srt = satImg.rectTransform;
                srt.anchorMin = Vector2.zero;
                srt.anchorMax = Vector2.one;
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
            }

            // Active real OSRM circuit polyline (subsampled to ~100 crisp UI segments to keep UI fast)
            Vector3[] wps = RaceBootstrap.GrandLoopRivalWaypoints;
            if (wps != null && wps.Length >= 2)
            {
                int stride = Mathf.Max(1, wps.Length / 100);
                Vector2 prevP = new Vector2(wps[0].x, wps[0].z);
                for (int i = stride; i < wps.Length; i += stride)
                {
                    Vector2 curP = new Vector2(wps[i].x, wps[i].z);
                    DrawMapSegment(prevP, curP, 3.4f, new Color(0.02f, 0.25f, 0.35f, 0.92f), $"CasingSeg_{i}");
                    DrawMapSegment(prevP, curP, 2.0f, new Color(0.15f, 0.96f, 1.0f, 1.0f), $"AsphaltSeg_{i}");
                    prevP = curP;
                }
                Vector2 closeP = new Vector2(wps[wps.Length - 1].x, wps[wps.Length - 1].z);
                DrawMapSegment(prevP, closeP, 3.4f, new Color(0.02f, 0.25f, 0.35f, 0.92f), "CasingSeg_End");
                DrawMapSegment(prevP, closeP, 2.0f, new Color(0.15f, 0.96f, 1.0f, 1.0f), "AsphaltSeg_End");
            }

            // Highlight active Sprint route in bright emerald if running a sprint
            if (CurrentCourseMode != RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM)
            {
                Vector3[] swps = RaceBootstrap.GetCourseWaypoints(CurrentCourseMode);
                if (swps != null && swps.Length >= 2)
                {
                    int sStride = Mathf.Max(1, swps.Length / 45);
                    Vector2 spPrev = new Vector2(swps[0].x, swps[0].z);
                    for (int i = sStride; i < swps.Length; i += sStride)
                    {
                        Vector2 spCur = new Vector2(swps[i].x, swps[i].z);
                        DrawMapSegment(spPrev, spCur, 2.8f, new Color(0.1f, 1f, 0.55f, 1f), $"SprintSeg_{i}");
                        spPrev = spCur;
                    }
                    DrawMapSegment(spPrev, new Vector2(swps[swps.Length - 1].x, swps[swps.Length - 1].z), 2.8f, new Color(0.1f, 1f, 0.55f, 1f), "SprintSeg_End");
                }
            }

            // Key real Abuja landmark tags from GIS data
            if (gis.landmarks != null)
            {
                for (int i = 0; i < gis.landmarks.Length; i++)
                {
                    GisLandmark lm = gis.landmarks[i];
                    string shortTag = lm.id == "NationalMosque" ? "MOSQUE" :
                        lm.id == "JabiLakeMall" ? "JABI MALL" :
                        lm.id == "NationalStadium" ? "STADIUM" :
                        lm.id == "CityGate" ? "CITY GATE" :
                        lm.id == "MabushiBridge" ? "MABUSHI" :
                        lm.id == "Banex" ? "BANEX" :
                        lm.id == "WTC" ? "CBD / WTC" :
                        lm.id == "AsoRock" ? "ASO ROCK" :
                        lm.id == "AirportRoundabout" ? "AIRPORT TERMINAL" :
                        lm.id == "BillClintonJunction" ? "BILL CLINTON JN" :
                        lm.id == "AirportTower" ? "INT'L AIRPORT" :
                        lm.id == "CentenaryCity" ? "CENTENARY" :
                        lm.id == "TrademoreHub" ? "VON / TRADEMORE" :
                        lm.id == "LugbePlaza" ? "LUGBE FHA" :
                        lm.id == "GaladimawaFlyover" ? "GALADIMAWA" :
                        lm.id == "KukwabaBridge" ? "KUKWABA" : null;
                    if (!string.IsNullOrEmpty(shortTag))
                    {
                        Color tagCol = (lm.id == "NationalMosque" || lm.id == "CityGate" || lm.id == "AirportRoundabout" || lm.id == "BillClintonJunction") ? new Color(1f, 0.88f, 0.25f) : Color.white;
                        float baseZOff = (ActiveMapMaxZ - ActiveMapMinZ) * 0.024f;
                        float zOff = lm.id == "NationalStadium" ? baseZOff * 1.15f :
                            lm.id == "CityGate" ? -baseZOff * 1.15f :
                            (lm.id == "AirportRoundabout" || lm.id == "AirportTower") ? baseZOff * 1.35f : baseZOff;
                        CreateWorldLabelOnMap(font, shortTag, lm.x, lm.z + zOff, 10, tagCol);
                    }
                }
            }

            // Active course Checkpoints (scale-aware world size)
            float cpSize = Mathf.Clamp((ActiveMapMaxX - ActiveMapMinX) * 0.0055f, 22f, 130f);
            RaceBootstrap.CheckpointDef[] activeCps = RaceBootstrap.GetCourseCheckpoints(CurrentCourseMode);
            for (int i = 0; i < activeCps.Length; i++)
            {
                var cp = activeCps[i];
                bool isFin = (i == activeCps.Length - 1);
                Color cpCol = isFin ? new Color(1f, 0.84f, 0.1f, 0.98f) : new Color(0f, 0.95f, 1f, 0.92f);
                DrawWorldRoadOnMap($"CP_{i}", cp.position.x, cp.position.z, cpSize, cpSize, cpCol);
            }
        }
        else
        {
            // Secondary Context Roads (dark slate)
            DrawMapSegment(new Vector2(-1450f, 1950f), new Vector2(-1120f, 1960f), 4.5f, new Color(0.12f, 0.18f, 0.24f, 0.75f), "Context_LifeCampLink");
            DrawMapSegment(new Vector2(-1080f, 750f), new Vector2(-1450f, 1950f), 4.0f, new Color(0.12f, 0.18f, 0.24f, 0.65f), "Context_ShehuYarAdua");
            DrawMapSegment(new Vector2(-480f, -420f), new Vector2(-800f, -750f), 5.0f, new Color(0.12f, 0.18f, 0.24f, 0.65f), "Context_AirportRoadExt");

            // 1. Draw Jabi Lake Blue Water Basin on the mini-map
            DrawWorldRoadOnMap("JabiLakeBasin", -1460f, 1300f, 380f, 520f, new Color(0.08f, 0.32f, 0.55f, 0.75f));
            CreateWorldLabelOnMap(font, "JABI LAKE", -1460f, 1300f, 10, new Color(0.35f, 0.85f, 1f));

            // 2. Draw Gwarinpa 1st Avenue Roundabout Island
            DrawWorldRoadOnMap("GwarinpaRoundaboutIsland", -950f, 2100f, 44f, 44f, new Color(0.02f, 0.45f, 0.22f, 0.95f));
            CreateWorldLabelOnMap(font, "GWARINPA", -950f, 2145f, 9, new Color(0.3f, 1f, 0.6f));

            // 3. Draw All Connected Road Segments of the Circuit
            Vector3[] wps = RaceBootstrap.GrandLoopRivalWaypoints;
            Vector2 prevP = new Vector2(wps[0].x, wps[0].z);
            for (int i = 1; i < wps.Length; i++)
            {
                Vector2 curP = new Vector2(wps[i].x, wps[i].z);
                DrawMapSegment(prevP, curP, 6.0f, new Color(0.05f, 0.35f, 0.40f, 0.85f), $"CasingSeg_{i}");
                DrawMapSegment(prevP, curP, 3.8f, new Color(0.24f, 0.28f, 0.32f, 1.0f), $"AsphaltSeg_{i}");
                prevP = curP;
            }

            // 3b. Draw Life Camp Roundabout Island on the West wing
            DrawWorldRoadOnMap("LifeCampRoundaboutIsland", -1450f, 1950f, 40f, 40f, new Color(0.48f, 0.29f, 0.15f, 0.85f));
            CreateWorldLabelOnMap(font, "LIFE CAMP", -1450f, 2035f, 8, new Color(0.75f, 0.88f, 0.95f));

            // 4. Highlight the 3 Elevated Bridges & Flyovers in Amber Gold
            DrawMapSegment(new Vector2(-185f, 860f), new Vector2(-460f, 1440f), 6.5f, new Color(1f, 0.82f, 0.15f, 0.95f), "MabushiBridgeHighlight");
            CreateWorldLabelOnMap(font, "MABUSHI BR", -120f, 1150f, 8, new Color(1f, 0.85f, 0.2f));

            DrawMapSegment(new Vector2(-640f, 1740f), new Vector2(-950f, 2100f), 6.5f, new Color(1f, 0.82f, 0.15f, 0.95f), "GwarinpaBridgeHighlight");
            CreateWorldLabelOnMap(font, "ONEX / BANEX", -430f, 1620f, 8, new Color(0.85f, 0.95f, 1f));

            DrawMapSegment(new Vector2(-960f, 430f), new Vector2(-670f, -180f), 6.5f, new Color(1f, 0.82f, 0.15f, 0.95f), "StadiumBridgeHighlight");

            // 5. Draw Key Landmarks across the Circuit (offset cleanly outside road ribbon)
            CreateWorldLabelOnMap(font, "MOSQUE START", 145f, 20f, 8, new Color(0.1f, 1f, 0.5f));
            CreateWorldLabelOnMap(font, "WUSE ZONE 4", 110f, 580f, 8, new Color(0.85f, 0.95f, 1f));
            CreateWorldLabelOnMap(font, "JABI MALL", -1010f, 1280f, 8, new Color(0.85f, 0.95f, 1f));
            CreateWorldLabelOnMap(font, "AIRPORT JN", -890f, 750f, 8, new Color(0.85f, 0.95f, 1f));
            CreateWorldLabelOnMap(font, "STADIUM (60K)", -1120f, 80f, 8, new Color(1f, 0.85f, 0.2f));
            CreateWorldLabelOnMap(font, "CITY GATE", -520f, -515f, 8, new Color(1f, 0.85f, 0.2f));
            CreateWorldLabelOnMap(font, "CBD / WTC", -120f, -415f, 8, new Color(0.85f, 0.95f, 1f));
            CreateWorldLabelOnMap(font, "CHURCHGATE", 110f, -160f, 8, new Color(0.85f, 0.95f, 1f));

            // 6. Draw Checkpoint Gates (1 to 10)
            for (int i = 0; i < RaceBootstrap.GrandLoopCheckpoints.Length; i++)
            {
                var cp = RaceBootstrap.GrandLoopCheckpoints[i];
                bool isFin = (i == RaceBootstrap.GrandLoopCheckpoints.Length - 1);
                Color cpCol = isFin ? new Color(1f, 0.84f, 0.1f, 0.95f) : new Color(0f, 0.95f, 1f, 0.85f);
                DrawWorldRoadOnMap($"CP_{i}", cp.position.x, cp.position.z, 26f, 26f, cpCol);
            }
        }

        // 7. Build crisp directional player arrow, pulsing next-CP beacon, competitor dots & edge indicators
        RebuildDynamicMapMarkers();
        ApplyMapSizing(isFullScreenMap);
    }

    void PositionEdgePointer(RectTransform pointerRt, Text labelRt, Vector2 targetRadarPos, float halfW, float halfH, string tag)
    {
        if (pointerRt == null) return;
        float pad = 16f;
        float limX = Mathf.Max(20f, halfW - pad);
        float limY = Mathf.Max(20f, halfH - pad);

        bool inside = !isFullScreenMap && Mathf.Abs(targetRadarPos.x) <= limX && Mathf.Abs(targetRadarPos.y) <= limY;
        if (isFullScreenMap || inside)
        {
            pointerRt.gameObject.SetActive(false);
            return;
        }

        Vector2 dir = targetRadarPos.sqrMagnitude > 0.01f ? targetRadarPos.normalized : Vector2.up;
        float scaleX = Mathf.Abs(dir.x) > 0.001f ? limX / Mathf.Abs(dir.x) : 99999f;
        float scaleY = Mathf.Abs(dir.y) > 0.001f ? limY / Mathf.Abs(dir.y) : 99999f;
        float t = Mathf.Min(scaleX, scaleY);
        Vector2 clamped = dir * t;

        pointerRt.gameObject.SetActive(true);
        pointerRt.anchoredPosition = clamped;
        float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        pointerRt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        if (labelRt != null)
        {
            labelRt.text = tag;
            labelRt.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
            labelRt.rectTransform.anchoredPosition = -dir * 16f;
        }
    }

    void UpdateAbujaRoadMapUI()
    {
        EnsureAbujaRoadMapUI();
        if (roadMapContentRect == null)
            return;

        // Auto-rebuild markers if rivals spawned/registered after initial UI build
        int expectedRivals = rivals != null ? rivals.Length : 0;
        if (playerMapDot == null || rivalMapDots == null || rivalMapDots.Length != expectedRivals)
        {
            RebuildDynamicMapMarkers();
        }

        float zoom = GetActiveMapZoom(isFullScreenMap);
        Vector2 panOffset = Vector2.zero;
        if (!isFullScreenMap && CurrentCourseMode != RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift && player != null)
        {
            panOffset = -WorldToMapPosition(player.transform.position.x, player.transform.position.z) * zoom;
        }
        float halfW = (roadMapCanvasRt != null ? roadMapCanvasRt.sizeDelta.x : 340f) * 0.5f;
        float halfH = (roadMapCanvasRt != null ? roadMapCanvasRt.sizeDelta.y : 230f) * 0.5f;

        if (player != null && playerMapDot != null)
        {
            playerMapDot.anchoredPosition = WorldToMapPosition(player.transform.position.x, player.transform.position.z);
            float yaw = player.transform.eulerAngles.y;
            playerMapDot.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            if (playerMapDot.childCount > 0)
            {
                playerMapDot.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, yaw);
            }
        }

        // Track next active checkpoint destination beacon
        RaceBootstrap.CheckpointDef[] activeCps = RaceBootstrap.GetCourseCheckpoints(CurrentCourseMode);
        string nextCpShortName = "--";
        float nextCpDistM = 0f;
        if (nextCpBeacon != null && activeCps != null && activeCps.Length > 0)
        {
            int cpIdx = Mathf.Clamp(nextCheckpointIndex, 0, activeCps.Length - 1);
            RaceBootstrap.CheckpointDef cp = activeCps[cpIdx];
            bool isFin = cpIdx == activeCps.Length - 1;
            Vector2 cpNative = WorldToMapPosition(cp.position.x, cp.position.z);
            nextCpBeacon.anchoredPosition = cpNative;
            if (nextCpBeaconImg != null)
            {
                nextCpBeaconImg.color = isFin ? new Color(1f, 0.84f, 0.1f, 0.98f) : new Color(0f, 0.96f, 1f, 0.95f);
            }
            nextCpShortName = cp.districtName;
            if (!string.IsNullOrEmpty(nextCpShortName))
            {
                int paren = nextCpShortName.IndexOf('(');
                if (paren > 0) nextCpShortName = nextCpShortName.Substring(0, paren).Trim();
                if (nextCpShortName.Length > 18) nextCpShortName = nextCpShortName.Substring(0, 18).Trim();
            }
            if (player != null)
            {
                nextCpDistM = Vector2.Distance(
                    new Vector2(player.transform.position.x, player.transform.position.z),
                    new Vector2(cp.position.x, cp.position.z)
                );
            }
            string distTag = nextCpDistM >= 1000f ? $"{nextCpDistM / 1000f:0.1}KM" : $"{nextCpDistM:0}M";
            PositionEdgePointer(nextCpEdgePointer, nextCpEdgeLabel, cpNative * zoom + panOffset, halfW, halfH, isFin ? $"FIN {distTag}" : $"NEXT {distTag}");

            // Final destination marker (last checkpoint / FinishLine)
            RaceBootstrap.CheckpointDef finCp = activeCps[activeCps.Length - 1];
            Vector2 finNative = WorldToMapPosition(finCp.position.x, finCp.position.z);
            if (destBeacon != null) destBeacon.anchoredPosition = finNative;
            if (destEdgePointer != null)
            {
                float finDistM = player != null
                    ? Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(finCp.position.x, finCp.position.z))
                    : 0f;
                string finDistTag = finDistM >= 1000f ? $"{finDistM / 1000f:0.1}KM" : $"{finDistM:0}M";
                PositionEdgePointer(destEdgePointer, destEdgeLabel, finNative * zoom + panOffset, halfW, halfH, $"★ DEST {finDistTag}");
            }
        }

        // Update live competitor dots, ahead/behind status tags, and rank gap summary
        int playerRank = 1;
        string nearestAheadStr = "";
        float nearestAheadGap = float.MaxValue;
        float nearestBehindGap = float.MaxValue;
        string nearestBehindStr = "";

        if (rivals != null && rivalMapDots != null)
        {
            int count = Mathf.Min(rivals.Length, rivalMapDots.Length);
            for (int i = 0; i < count; i++)
            {
                RivalCarAI rv = rivals[i];
                RectTransform dot = rivalMapDots[i];
                if (rv == null || dot == null)
                {
                    if (rivalEdgePointers != null && i < rivalEdgePointers.Length && rivalEdgePointers[i] != null)
                        rivalEdgePointers[i].gameObject.SetActive(false);
                    continue;
                }

                Vector2 rNative = WorldToMapPosition(rv.transform.position.x, rv.transform.position.z);
                dot.anchoredPosition = rNative;

                float gap = rv.TrackProgressDistance - CurrentPlayerProgressDistance;
                bool isAhead = gap > 1.5f;
                if (isAhead) playerRank++;

                string gapTxt = Mathf.Abs(gap) >= 1000f
                    ? $"{Mathf.Abs(gap) / 1000f:0.1}km"
                    : $"{Mathf.Abs(gap):0}m";

                if (rivalMapLabels != null && i < rivalMapLabels.Length && rivalMapLabels[i] != null)
                {
                    rivalMapLabels[i].text = isAhead
                        ? $"▲ R{i + 1} +{gapTxt}"
                        : $"▼ R{i + 1} -{gapTxt}";
                    rivalMapLabels[i].color = isAhead
                        ? new Color(1f, 0.80f, 0.25f)
                        : new Color(0.75f, 0.90f, 0.98f);
                }

                if (isAhead && gap < nearestAheadGap)
                {
                    nearestAheadGap = gap;
                    nearestAheadStr = $"<color=#ffd60a>AHEAD R{i + 1} +{gapTxt}</color>";
                }
                else if (!isAhead && Mathf.Abs(gap) < nearestBehindGap)
                {
                    nearestBehindGap = Mathf.Abs(gap);
                    nearestBehindStr = $"<color=#90e0ef>BEHIND R{i + 1} -{gapTxt}</color>";
                }

                if (rivalEdgePointers != null && i < rivalEdgePointers.Length && rivalEdgeLabels != null && i < rivalEdgeLabels.Length)
                {
                    string edgeTxt = isAhead ? $"R{i + 1} +{gapTxt}" : $"R{i + 1} -{gapTxt}";
                    PositionEdgePointer(rivalEdgePointers[i], rivalEdgeLabels[i], rNative * zoom + panOffset, halfW, halfH, edgeTxt);
                }
            }
        }

        if (roadMapFooterText != null)
        {
            int totalCars = (rivals != null ? rivals.Length : 0) + 1;
            string cpDistStr = nextCpDistM >= 1000f ? $"{nextCpDistM / 1000f:0.1}KM" : $"{nextCpDistM:0}M";
            string gapSummary = !string.IsNullOrEmpty(nearestAheadStr) ? nearestAheadStr
                : (!string.IsNullOrEmpty(nearestBehindStr) ? nearestBehindStr : "<color=#00e676>CLEAR LEAD</color>");
            roadMapFooterText.text = $"NEXT: <color=#00e5ff>{nextCpShortName}</color> ({cpDistStr})  •  P{playerRank}/{totalCars}  •  {gapSummary}";
        }

        UpdateMapLayerTransform();
    }

    Vector2 WorldToMapPosition(float worldX, float worldZ)
    {
        float wPx = ActiveMapWidthPx;
        float hPx = ActiveMapHeightPx;
        float minX = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift ? RaceBootstrap.LifeCampLoopCenter.x - 270f : ActiveMapMinX;
        float maxX = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift ? RaceBootstrap.LifeCampLoopCenter.x + 270f : ActiveMapMaxX;
        float minZ = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift ? RaceBootstrap.LifeCampLoopCenter.z - 230f : ActiveMapMinZ;
        float maxZ = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift ? RaceBootstrap.LifeCampLoopCenter.z + 230f : ActiveMapMaxZ;
        float nx = Mathf.InverseLerp(minX, maxX, worldX) - 0.5f;
        float nz = Mathf.InverseLerp(minZ, maxZ, worldZ) - 0.5f;
        return new Vector2(nx * wPx, nz * hPx);
    }

    void DrawMapSegment(Vector2 p1World, Vector2 p2World, float thickness, Color color, string name = "TrackSeg")
    {
        Vector2 map1 = WorldToMapPosition(p1World.x, p1World.y);
        Vector2 map2 = WorldToMapPosition(p2World.x, p2World.y);
        Vector2 diff = map2 - map1;
        float length = diff.magnitude;
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(roadMapStaticRect != null ? roadMapStaticRect : roadMapContentRect, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = (map1 + map2) * 0.5f;
        rt.sizeDelta = new Vector2(Mathf.Max(2f, length), thickness);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    void DrawWorldRoadOnMap(string name, float centerX, float centerZ, float sizeX, float sizeZ, Color color)
    {
        Vector2 pos = WorldToMapPosition(centerX, centerZ);
        float wPx = ActiveMapWidthPx;
        float hPx = ActiveMapHeightPx;
        float worldWidth = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift ? 540f : ActiveMapMaxX - ActiveMapMinX;
        float worldHeight = CurrentCourseMode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift ? 460f : ActiveMapMaxZ - ActiveMapMinZ;
        float w = (sizeX / worldWidth) * wPx;
        float h = (sizeZ / worldHeight) * hPx;
        CreateMapRect(roadMapStaticRect != null ? roadMapStaticRect : roadMapContentRect, name, pos, new Vector2(Mathf.Max(3f, w), Mathf.Max(3f, h)), color);
    }

    void CreateWorldLabelOnMap(Font font, string text, float worldX, float worldZ, int fontSize, Color color)
    {
        Vector2 pos = WorldToMapPosition(worldX, worldZ);
        CreateMapLabel(roadMapStaticRect != null ? roadMapStaticRect : roadMapContentRect, font, text, pos, new Vector2(240f, 18f), fontSize, color, FontStyle.Bold);
    }

    RectTransform CreateMapSpriteMarker(RectTransform parent, string name, Sprite sprite, Vector2 anchoredPos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return rt;
    }

    RectTransform CreateMapRect(RectTransform parent, string name, Vector2 anchoredPos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return rt;
    }

    Text CreateMapLabel(RectTransform parent, Font font, string content, Vector2 anchoredPos, Vector2 size, int fontSize, Color color, FontStyle style)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        Text txt = go.GetComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Shadow shadow = go.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.92f);
        shadow.effectDistance = new Vector2(1f, -1f);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return txt;
    }

    string FormatTime(float seconds)
    {
        int minutes = Mathf.FloorToInt(seconds / 60f);
        int wholeSeconds = Mathf.FloorToInt(seconds % 60f);
        int hundredths = Mathf.FloorToInt((seconds * 100f) % 100f);

        return $"{minutes:00}:{wholeSeconds:00}.{hundredths:00}";
    }

    bool HasBestTime()
    {
        return PlayerPrefs.HasKey(GetBestTimeKey());
    }

    void SaveBestTime(float time)
    {
        string key = GetBestTimeKey();
        if (!PlayerPrefs.HasKey(key) || time < PlayerPrefs.GetFloat(key))
        {
            PlayerPrefs.SetFloat(key, time);
            PlayerPrefs.Save();
        }
    }

    string GetBestTimeKey()
    {
        return $"AbujaStreetRace_BestTime_{CurrentCourseMode}";
    }
}
