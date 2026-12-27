using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AbujaRush.UI;

namespace AbujaRush.Core
{
    /// <summary>
    /// Primary runtime controller for AbujaCorridor.unity (City Gate -> City Centre & Within City Centre).
    /// Boots directly into the Asphalt/NFS Graphite Hub with only the new GeoJSON tracks active (old maps paused),
    /// live 3D Car Showroom, LAN/Online Multiplayer, and fixed MobileTouchControls.
    /// </summary>
    public class AbujaCorridorMenuController : MonoBehaviour
    {
        private PlayerCarController playerCar;
        private CameraFollow camFollow;
        private GameObject menuPanel;
        private GameObject tabRace;
        private GameObject tabMulti;
        private GameObject tabGarage;
        private Image[] tabBgs;
        private Image[] trackBgs;
        private int activeTab;
        private int selectedTrack; // 0 = Within City Centre, 1 = City Gate -> City Centre
        private Text garageCarTitle;
        private RectTransform[] garageStatFills;
        private Text steerBtnText;
        private Text hapticsBtnText;
        private Text graphicsBtnText;
        private Text multiStatusText;
        private Text multiLanBtnText;
        private Text multiChallengeText;
        private InputField multiCodeInput;

        public void Initialize(PlayerCarController car, CameraFollow cf, Canvas canvas, Font font)
        {
            playerCar = car;
            camFollow = cf;
            BuildMenuUI(canvas, font);
            SetMenuOpen(true);
        }

        void Update()
        {
            if (AbujaIntroAndGarageUI.Instance != null && AbujaIntroAndGarageUI.Instance.IsBrandSplashActive)
            {
                if (menuPanel != null && menuPanel.activeSelf)
                    menuPanel.SetActive(false);
                return;
            }
            if (menuPanel != null && !menuPanel.activeSelf && Time.timeScale == 0f)
                menuPanel.SetActive(true);

            if (activeTab == 1 && menuPanel != null && menuPanel.activeSelf)
                RefreshMultiUI();
        }

        public void SetMenuOpen(bool open)
        {
            Time.timeScale = open ? 0f : 1f;
            if (playerCar != null)
                playerCar.controlsEnabled = !open;
            if (menuPanel != null)
            {
                menuPanel.SetActive(open);
                if (open) menuPanel.transform.SetAsLastSibling();
            }
            if (AbujaGarageShowroom.Instance != null)
                AbujaGarageShowroom.Instance.SetRenderActive(open && activeTab == 2);
            RefreshUI();
        }

        void SpawnOnSelectedTrack()
        {
            string pieceName = selectedTrack == 0 ? "Piece_AbujaCorridor" : "Piece_Corridors_CityCenterToCityGate_2";
            Vector3 pos = new Vector3(0f, 1.5f, 0f);
            Quaternion rot = Quaternion.identity;

            GameObject piece = GameObject.Find(pieceName) ?? GameObject.Find("Piece_AbujaCorridor");
            if (piece != null)
            {
                Transform roads = piece.transform.Find("Roads_Ground");
                if (roads != null && roads.childCount > 0)
                {
                    MeshFilter mf = roads.GetChild(0).GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount >= 4)
                    {
                        Vector3[] v = mf.sharedMesh.vertices;
                        pos = (v[0] + v[1]) * 0.5f + Vector3.up * 0.9f;
                        Vector3 fwd = ((v[2] + v[3]) * 0.5f) - ((v[0] + v[1]) * 0.5f);
                        fwd.y = 0f;
                        if (fwd.sqrMagnitude > 0.01f)
                            rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                    }
                }
            }

            if (playerCar != null)
                playerCar.ResetCar(pos, rot);
        }

        void BuildMenuUI(Canvas canvas, Font font)
        {
            menuPanel = new GameObject("AbujaCorridorMenuPanel", typeof(RectTransform), typeof(Image));
            menuPanel.transform.SetParent(canvas.transform, false);
            RectTransform mrt = menuPanel.GetComponent<RectTransform>();
            mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.offsetMin = Vector2.zero; mrt.offsetMax = Vector2.zero;
            menuPanel.GetComponent<Image>().color = new Color(0.045f, 0.055f, 0.075f, 0.94f);

            Texture2D keyart = Resources.Load<Texture2D>("city_race_keyart");
            if (keyart != null)
            {
                GameObject bg = new GameObject("KeyartBg", typeof(RectTransform), typeof(RawImage));
                bg.transform.SetParent(mrt, false);
                RectTransform brt = bg.GetComponent<RectTransform>();
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
                RawImage raw = bg.GetComponent<RawImage>();
                raw.texture = keyart;
                raw.color = new Color(1f, 1f, 1f, 0.32f);
            }

            RectTransform border = MakeRect(mrt, "GraphiteBorder", Vector2.zero, new Vector2(1068f, 648f), new Color(0.18f, 0.22f, 0.29f, 0.98f));
            RectTransform card = MakeRect(mrt, "GraphiteCard", Vector2.zero, new Vector2(1060f, 640f), new Color(0.095f, 0.11f, 0.145f, 0.99f));

            RectTransform header = MakeRect(card, "HeaderBar", new Vector2(0f, 276f), new Vector2(1040f, 72f), new Color(0.13f, 0.15f, 0.20f, 1f));
            Texture2D graf = Resources.Load<Texture2D>("Graffiti/graffiti_aso_speed") ?? Resources.Load<Texture2D>("Graffiti/graffiti_abuja_kings");
            if (graf != null)
            {
                GameObject go = new GameObject("GraffitiBanner", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(header, false);
                RectTransform grt = go.GetComponent<RectTransform>();
                grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
                RawImage r = go.GetComponent<RawImage>();
                r.texture = graf;
                r.color = new Color(1f, 1f, 1f, 0.34f);
                r.uvRect = new Rect(0f, 0.25f, 1f, 0.50f);
            }
            MakeRect(header, "HeaderAccent", new Vector2(0f, -34f), new Vector2(1040f, 4f), new Color(0.184f, 0.42f, 1f, 1f));
            MakeLabel(header, font, "CITY RACE  •  ABUJA GEOJSON CORRIDORS", new Vector2(0f, 6f), new Vector2(980f, 44f), 25, Color.white, FontStyle.Bold);

            tabBgs = new Image[3];
            string[] tabNames = { "1. NEW ABUJA MAPS", "2. MULTIPLAYER", "3. GARAGE & SETTINGS" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button b = MakeButton(card, font, $"Tab_{i}", tabNames[i], new Vector2(-335f + i * 335f, 204f), new Vector2(320f, 42f), 15, new Color(0.13f, 0.16f, 0.22f, 1f), () =>
                {
                    AbujaHaptics.PulseTap();
                    activeTab = idx;
                    RefreshUI();
                });
                tabBgs[i] = b.GetComponent<Image>();
            }

            // TAB 0: ONLY THE 2 NEW GEOJSON MAPS (OLD MAPS PAUSED)
            tabRace = MakeFullChild(card, "TabRace");
            RectTransform trt = tabRace.GetComponent<RectTransform>();
            MakeLabel(trt, font, "SELECT YOUR ABUJA GEOJSON CORRIDOR (LEGACY MAPS PAUSED)", new Vector2(0f, 140f), new Vector2(960f, 34f), 15, new Color(0.68f, 0.78f, 0.96f), FontStyle.Bold);

            trackBgs = new Image[2];
            string[] tracks =
            {
                "1. WITHIN CITY CENTRE  —  Sani Abacha Way & Independence Ave",
                "2. CITY GATE TO CITY CENTRE  —  Constitution Ave & Nnamdi Azikiwe Exp"
            };
            for (int i = 0; i < 2; i++)
            {
                int tIdx = i;
                Button tb = MakeButton(trt, font, $"Track_{i}", tracks[i], new Vector2(0f, 64f - i * 86f), new Vector2(950f, 68f), 18, new Color(0.13f, 0.15f, 0.20f, 1f), () =>
                {
                    AbujaHaptics.PulseTap();
                    selectedTrack = tIdx;
                    RefreshUI();
                });
                trackBgs[i] = tb.GetComponent<Image>();
            }

            MakeButton(trt, font, "StartRaceBtn", "▶   DRIVE SELECTED CORRIDOR", new Vector2(0f, -150f), new Vector2(460f, 64f), 22, new Color(0.184f, 0.42f, 1f, 1f), () =>
            {
                AbujaHaptics.PulseTap();
                SpawnOnSelectedTrack();
                SetMenuOpen(false);
            });

            // TAB 1: MULTIPLAYER
            tabMulti = MakeFullChild(card, "TabMulti");
            RectTransform murt = tabMulti.GetComponent<RectTransform>();
            var mp = AbujaMultiplayerManager.EnsureInstance();
            mp.StartLanDiscovery();

            multiStatusText = MakeLabel(murt, font, mp.StatusMessage, new Vector2(0f, 134f), new Vector2(960f, 36f), 18, new Color(0.35f, 0.85f, 1f), FontStyle.Bold);
            Button cBtn = MakeButton(murt, font, "MpChallenge", mp.GetChallengeLabel(), new Vector2(-245f, 70f), new Vector2(460f, 48f), 16, new Color(0.15f, 0.18f, 0.26f, 1f), () => { mp.CycleChallengeType(); RefreshMultiUI(); });
            multiChallengeText = cBtn.GetComponentInChildren<Text>();
            MakeButton(murt, font, "MpHostLan", "HOST WI-FI / HOTSPOT RACE", new Vector2(245f, 70f), new Vector2(460f, 48f), 16, new Color(0.184f, 0.42f, 1f, 1f), () => { mp.HostLanRace(selectedTrack); RefreshMultiUI(); });
            Button jlBtn = MakeButton(murt, font, "MpJoinLan", "SCANNING WI-FI / HOTSPOT...", new Vector2(0f, 4f), new Vector2(950f, 48f), 16, new Color(0.12f, 0.22f, 0.18f, 1f), () =>
            {
                if (mp.DiscoveredRooms.Count > 0) { mp.JoinLanRoom(mp.DiscoveredRooms[0]); RefreshMultiUI(); }
            });
            multiLanBtnText = jlBtn.GetComponentInChildren<Text>();

            GameObject inObj = new GameObject("MpCodeInput", typeof(RectTransform), typeof(Image), typeof(InputField));
            inObj.transform.SetParent(murt, false);
            RectTransform irt = inObj.GetComponent<RectTransform>();
            irt.anchoredPosition = new Vector2(-245f, -64f); irt.sizeDelta = new Vector2(280f, 46f);
            inObj.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.11f, 1f);
            multiCodeInput = inObj.GetComponent<InputField>();
            multiCodeInput.placeholder = MakeLabel(irt, font, "ROOM CODE (e.g. A7K2)", Vector2.zero, new Vector2(260f, 36f), 15, new Color(0.55f, 0.60f, 0.70f), FontStyle.Italic);
            multiCodeInput.textComponent = MakeLabel(irt, font, "", Vector2.zero, new Vector2(260f, 36f), 18, Color.white, FontStyle.Bold);

            MakeButton(murt, font, "MpHostOnline", "HOST ONLINE", new Vector2(45f, -64f), new Vector2(220f, 46f), 15, new Color(0.16f, 0.24f, 0.38f, 1f), () => { mp.HostOnlineRace(selectedTrack); RefreshMultiUI(); });
            MakeButton(murt, font, "MpJoinOnline", "JOIN ONLINE", new Vector2(285f, -64f), new Vector2(220f, 46f), 15, new Color(0.14f, 0.32f, 0.26f, 1f), () => { mp.JoinOnlineRace(multiCodeInput.text); RefreshMultiUI(); });
            MakeButton(murt, font, "MpEnterTrack", "▶  START MULTIPLAYER RACE", new Vector2(0f, -150f), new Vector2(460f, 56f), 19, new Color(0.184f, 0.42f, 1f, 1f), () => { SpawnOnSelectedTrack(); SetMenuOpen(false); });

            // TAB 2: ASPHALT 3D GARAGE SHOWROOM & SETTINGS
            tabGarage = MakeFullChild(card, "TabGarage");
            RectTransform grt2 = tabGarage.GetComponent<RectTransform>();
            var sr = AbujaGarageShowroom.EnsureInstance();

            MakeRect(grt2, "ShowroomFrame", new Vector2(-215f, 36f), new Vector2(538f, 260f), new Color(0.184f, 0.42f, 1f, 0.90f));
            GameObject preview = new GameObject("ShowroomPreview", typeof(RectTransform), typeof(RawImage));
            preview.transform.SetParent(grt2, false);
            RectTransform prt = preview.GetComponent<RectTransform>();
            prt.anchoredPosition = new Vector2(-215f, 36f); prt.sizeDelta = new Vector2(530f, 252f);
            preview.GetComponent<RawImage>().texture = sr.ShowroomTexture;

            garageCarTitle = MakeLabel(grt2, font, sr.GetCarTitle(), new Vector2(265f, 144f), new Vector2(410f, 44f), 20, Color.white, FontStyle.Bold);
            string[] statLabels = { "TOP SPEED", "ACCELERATION", "HANDLING", "NITRO BOOST" };
            garageStatFills = new RectTransform[4];
            for (int s = 0; s < 4; s++)
            {
                float sy = 96f - s * 46f;
                MakeLabel(grt2, font, statLabels[s], new Vector2(265f, sy + 14f), new Vector2(390f, 22f), 13, new Color(0.70f, 0.78f, 0.92f), FontStyle.Bold);
                MakeRect(grt2, $"SBg_{s}", new Vector2(265f, sy - 6f), new Vector2(390f, 14f), new Color(0.06f, 0.08f, 0.12f, 1f));
                RectTransform fill = MakeRect(grt2, $"SFill_{s}", new Vector2(70f, sy - 6f), new Vector2(390f, 14f), new Color(0.184f, 0.42f, 1f, 1f));
                fill.pivot = new Vector2(0f, 0.5f);
                garageStatFills[s] = fill;
            }

            MakeButton(grt2, font, "PrevCar", "◀  PREV CAR", new Vector2(-345f, -124f), new Vector2(245f, 46f), 16, new Color(0.15f, 0.18f, 0.26f, 1f), () => { sr.SelectCar(sr.SelectedCarIndex - 1, playerCar); RefreshUI(); });
            MakeButton(grt2, font, "NextCar", "NEXT CAR  ▶", new Vector2(-85f, -124f), new Vector2(245f, 46f), 16, new Color(0.184f, 0.42f, 1f, 1f), () => { sr.SelectCar(sr.SelectedCarIndex + 1, playerCar); RefreshUI(); });
            MakeButton(grt2, font, "DriveCar", "▶  DRIVE THIS CAR", new Vector2(265f, -124f), new Vector2(390f, 46f), 17, new Color(0.02f, 0.52f, 0.30f, 1f), () => { SpawnOnSelectedTrack(); SetMenuOpen(false); });

            steerBtnText = MakeButton(grt2, font, "SetSteer", "STEER: TOUCH SIDES", new Vector2(-280f, -206f), new Vector2(280f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                AbujaGameSettings.SetTiltSteerEnabled(!PlayerCarController.TiltSteerEnabled);
                RefreshUI();
            }).GetComponentInChildren<Text>();
            hapticsBtnText = MakeButton(grt2, font, "SetHaptics", "HAPTICS: ON", new Vector2(10f, -206f), new Vector2(250f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                AbujaGameSettings.SetHapticsEnabled(!AbujaGameSettings.HapticsEnabled);
                RefreshUI();
            }).GetComponentInChildren<Text>();
            graphicsBtnText = MakeButton(grt2, font, "SetGfx", "GRAPHICS: MEDIUM", new Vector2(290f, -206f), new Vector2(260f, 46f), 14, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                int nextP = ((int)AbujaGameSettings.ActivePreset + 1) % 3;
                AbujaGameSettings.ApplyGraphicsPreset((AbujaGameSettings.GraphicsPreset)nextP);
                RefreshUI();
            }).GetComponentInChildren<Text>();

            MakeLabel(card, font, "Made by Angel Tech & Media.  •  Made in Nigeria  •  © OpenStreetMap contributors", new Vector2(0f, -295f), new Vector2(1020f, 28f), 13, new Color(0.64f, 0.70f, 0.78f), FontStyle.Normal);
        }

        void RefreshUI()
        {
            if (tabRace != null) tabRace.SetActive(activeTab == 0);
            if (tabMulti != null) tabMulti.SetActive(activeTab == 1);
            if (tabGarage != null) tabGarage.SetActive(activeTab == 2);
            if (tabBgs != null)
                for (int i = 0; i < tabBgs.Length; i++)
                    if (tabBgs[i] != null) tabBgs[i].color = (i == activeTab) ? new Color(0.184f, 0.42f, 1f, 1f) : new Color(0.13f, 0.16f, 0.22f, 1f);
            if (trackBgs != null)
                for (int i = 0; i < trackBgs.Length; i++)
                    if (trackBgs[i] != null) trackBgs[i].color = (i == selectedTrack) ? new Color(0.184f, 0.42f, 1f, 1f) : new Color(0.13f, 0.15f, 0.20f, 1f);

            if (AbujaGarageShowroom.Instance != null)
            {
                var sr = AbujaGarageShowroom.Instance;
                sr.SetRenderActive(menuPanel != null && menuPanel.activeSelf && activeTab == 2);
                if (garageCarTitle != null) garageCarTitle.text = sr.GetCarTitle().ToUpper();
                if (garageStatFills != null && garageStatFills.Length == 4)
                {
                    sr.GetCarStats(out float sp, out float ac, out float ha, out float ni);
                    float[] vals = { sp, ac, ha, ni };
                    for (int s = 0; s < 4; s++)
                        if (garageStatFills[s] != null) garageStatFills[s].sizeDelta = new Vector2(Mathf.Lerp(40f, 390f, vals[s]), 14f);
                }
            }
            if (steerBtnText != null) steerBtnText.text = PlayerCarController.TiltSteerEnabled ? "STEER: TILT (GYRO)" : "STEER: TOUCH SIDES";
            if (hapticsBtnText != null) hapticsBtnText.text = AbujaGameSettings.HapticsEnabled ? "HAPTICS: ON" : "HAPTICS: OFF";
            if (graphicsBtnText != null) graphicsBtnText.text = $"GRAPHICS: {AbujaGameSettings.ActivePreset.ToString().ToUpper()}";
            RefreshMultiUI();
        }

        void RefreshMultiUI()
        {
            var mp = AbujaMultiplayerManager.Instance;
            if (mp == null) return;
            if (multiStatusText != null) multiStatusText.text = mp.StatusMessage;
            if (multiChallengeText != null) multiChallengeText.text = $"CHALLENGE: {mp.GetChallengeLabel()}";
            if (multiLanBtnText != null)
                multiLanBtnText.text = mp.DiscoveredRooms.Count > 0 ? $"JOIN LAN: [{mp.DiscoveredRooms[0].roomCode}] {mp.DiscoveredRooms[0].hostName}" : "SCANNING WI-FI / HOTSPOT FOR ROOMS...";
        }

        static GameObject MakeFullChild(Transform p, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(p, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go;
        }

        static RectTransform MakeRect(Transform p, string name, Vector2 pos, Vector2 size, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(p, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            return rt;
        }

        static Text MakeLabel(Transform p, Font f, string txt, Vector2 pos, Vector2 size, int fs, Color col, FontStyle st)
        {
            GameObject go = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(p, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = f; t.text = txt; t.fontSize = fs; t.fontStyle = st; t.color = col; t.alignment = TextAnchor.MiddleCenter;
            return t;
        }

        static Button MakeButton(Transform p, Font f, string name, string lbl, Vector2 pos, Vector2 size, int fs, Color col, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(p, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            Button b = go.GetComponent<Button>();
            b.onClick.AddListener(onClick);
            MakeLabel(rt, f, lbl, Vector2.zero, size, fs, Color.white, FontStyle.Bold);
            return b;
        }
    }

    public static class AbujaCorridorSceneBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnSceneLoaded()
        {
            if (SceneManager.GetActiveScene().name != "AbujaCorridor")
                return;

            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.74f, 0.72f, 0.68f);
            RenderSettings.fogDensity = 0.0008f;

            GameObject carObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            carObj.name = "PlayerCar";
            carObj.transform.localScale = new Vector3(2.0f, 1.1f, 4.4f);
            Rigidbody rb = carObj.AddComponent<Rigidbody>();
            rb.mass = 1350f;
            PlayerCarController player = carObj.AddComponent<PlayerCarController>();
            SupercarMeshBuilder.Build(carObj.transform, new Color(0.02f, 0.56f, 0.28f), Color.white, new Color(0.18f, 0.42f, 1f), true);

            Camera mainCam = Camera.main;
            CameraFollow cf = null;
            if (mainCam != null)
            {
                cf = mainCam.GetComponent<CameraFollow>() ?? mainCam.gameObject.AddComponent<CameraFollow>();
                cf.target = carObj.transform;
                cf.enabled = true;
            }

            if (Object.FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            GameObject canvasObj = new GameObject("CorridorHUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            MobileTouchControls.AttachToCanvas(canvas, font);
            if (MobileTouchControls.Instance != null)
                MobileTouchControls.Instance.SetTouchVisible(true, false);

            AbujaIntroAndGarageUI.EnsureInstance();
            var menuCtrl = canvasObj.AddComponent<AbujaCorridorMenuController>();
            menuCtrl.Initialize(player, cf, canvas, font);

            // Clean top-left MENU button during driving
            GameObject menuBtnObj = new GameObject("OpenCorridorMenuBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            menuBtnObj.transform.SetParent(canvas.transform, false);
            RectTransform mbt = menuBtnObj.GetComponent<RectTransform>();
            mbt.anchorMin = new Vector2(0f, 1f); mbt.anchorMax = new Vector2(0f, 1f); mbt.pivot = new Vector2(0f, 1f);
            mbt.anchoredPosition = new Vector2(24f, -20f); mbt.sizeDelta = new Vector2(150f, 46f);
            menuBtnObj.GetComponent<Image>().color = new Color(0.11f, 0.13f, 0.17f, 0.92f);
            menuBtnObj.GetComponent<Button>().onClick.AddListener(() => menuCtrl.SetMenuOpen(true));
            GameObject lblObj = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            lblObj.transform.SetParent(mbt, false);
            Text lbl = lblObj.GetComponent<Text>();
            lbl.font = font; lbl.text = "☰  MENU"; lbl.fontSize = 16; lbl.fontStyle = FontStyle.Bold; lbl.color = Color.white; lbl.alignment = TextAnchor.MiddleCenter;
            RectTransform lrt = lbl.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
        }
    }
}
