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
        public static AbujaCorridorMenuController Instance { get; private set; }
        private PlayerCarController playerCar;
        private CameraFollow camFollow;
        private GameObject menuPanel;
        private GameObject tabRace;
        private GameObject tabMulti;
        private GameObject tabGarage;
        private Image[] tabBgs;
        private Image[] trackBgs;
        private Image[] carCardBorders;
        private int activeTab;
        private int selectedTrack; // 0 = City Gate F1 Grand Prix, 1 = Within City Centre, 2 = City Gate -> City Centre, 3..7 = Full Abuja
        private bool isF1CircuitMode;
        private int f1PlayerLap = 1;
        private const int F1TotalLaps = 3;
        private int f1SectorMask;
        private int f1NearestSampleIdx;
        private Text garageCarTitle;
        private RectTransform[] garageStatFills;
        private Text steerBtnText;
        private Text hapticsBtnText;
        private Text graphicsBtnText;
        private Image catClassicBg;
        private Image catMadMaxBg;
        private GameObject specialAttackHudBtn;
        private Text multiStatusText;
        private Text multiLanBtnText;
        private Text multiChallengeText;
        private InputField multiCodeInput;
        private Text topRaceHudText;
        private float raceElapsedTime;
        private bool raceFinished;
        private Vector3 finishLinePos;
        private GameObject finishBannerObj;
        private GameObject scoreboardPanel;
        private Text scoreboardHeaderText;
        private Text scoreboardBodyText;
        private AudioSource crowdAudioSource;
        private AudioClip crowdCheerClip;

        public void Initialize(PlayerCarController car, CameraFollow cf, Canvas canvas, Font font)
        {
            Instance = this;
            playerCar = car;
            camFollow = cf;
            BuildMenuUI(canvas, font);
            BuildTopRaceHud(canvas, font);
            BuildScoreboardUI(canvas, font);
            BuildCrowdCheerAudio();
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
            if (menuPanel != null && !menuPanel.activeSelf && Time.timeScale == 0f && (scoreboardPanel == null || !scoreboardPanel.activeSelf))
                menuPanel.SetActive(true);

            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (menuPanel != null && !menuPanel.activeSelf)
                    SetMenuOpen(true);
            }

            if (activeTab == 1 && menuPanel != null && menuPanel.activeSelf)
                RefreshMultiUI();

            UpdateRaceHudAndFinish();
        }

        void BuildTopRaceHud(Canvas canvas, Font font)
        {
            GameObject hudObj = new GameObject("CorridorTopRaceHUD", typeof(RectTransform), typeof(Image));
            hudObj.transform.SetParent(canvas.transform, false);
            RectTransform rt = hudObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f); rt.sizeDelta = new Vector2(460f, 46f);
            hudObj.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.11f, 0.86f);
            hudObj.GetComponent<Image>().raycastTarget = false;
            topRaceHudText = MakeLabel(rt, font, "1ST / 6  •  00:00", Vector2.zero, new Vector2(440f, 40f), 20, Color.white, FontStyle.Bold);
            topRaceHudText.raycastTarget = false;

            // Mad Max Special Attack Button (bottom-center-right, active only in Mad Max mode while driving)
            Button spBtn = MakeButton(canvas.transform, font, "SpecialAttackBtn", "⚡ SPECIAL (F)", new Vector2(360f, -380f), new Vector2(220f, 64f), 20, new Color(0.88f, 0.30f, 0.08f, 0.92f), () =>
            {
                if (playerCar != null) playerCar.TriggerSpecialAttack();
            });
            specialAttackHudBtn = spBtn.gameObject;
            specialAttackHudBtn.SetActive(false);
        }

        void BuildCrowdCheerAudio()
        {
            crowdAudioSource = gameObject.AddComponent<AudioSource>();
            crowdAudioSource.playOnAwake = false;
            crowdAudioSource.spatialBlend = 0f;
            crowdAudioSource.volume = 0.72f;

            const int sampleRate = 22050;
            float duration = 2.8f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f)) * Mathf.Clamp01((1f - t) / 0.35f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.14f);
                float chant = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 3.4f * t);
                data[i] = lp * env * chant * 0.85f;
            }
            crowdCheerClip = AudioClip.Create("AbujaCrowdCheer", samples, 1, sampleRate, false);
            crowdCheerClip.SetData(data, 0);
        }

        public void PlayCrowdCheer()
        {
            if (crowdAudioSource != null && crowdCheerClip != null && !crowdAudioSource.isPlaying)
                crowdAudioSource.PlayOneShot(crowdCheerClip);
        }

        void UpdateRaceHudAndFinish()
        {
            if (topRaceHudText == null || playerCar == null)
                return;

            bool driving = (menuPanel == null || !menuPanel.activeSelf) && Time.timeScale > 0.01f;
            topRaceHudText.transform.parent.gameObject.SetActive(driving);
            if (specialAttackHudBtn != null)
                specialAttackHudBtn.SetActive(driving && AbujaRush.Racing.AbujaRaceCategoryState.IsMadMax);
            if (!driving)
                return;

            if (!raceFinished)
                raceElapsedTime += Time.deltaTime;

            int posRank = 1;
            float playerDistToFinish = Vector3.Distance(playerCar.transform.position, finishLinePos);
            float playerProgressMeters = 0f;

            if (isF1CircuitMode && AbujaRush.Environment.CityGateF1TrackBuilder.Instance != null)
            {
                var f1 = AbujaRush.Environment.CityGateF1TrackBuilder.Instance;
                var pts = f1.CircuitPoints;
                int bestIdx = 0;
                float bestSq = float.MaxValue;
                for (int i = 0; i < pts.Length; i++)
                {
                    float sq = (playerCar.transform.position - pts[i]).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; bestIdx = i; }
                }
                f1NearestSampleIdx = bestIdx;
                float frac = bestIdx / (float)pts.Length;
                if (frac > 0.20f && frac < 0.40f) f1SectorMask |= 1;
                if (frac > 0.45f && frac < 0.65f) f1SectorMask |= 2;
                if (frac > 0.70f && frac < 0.90f) f1SectorMask |= 4;
                playerProgressMeters = (f1PlayerLap - 1) * f1.TotalCircuitLength + frac * f1.TotalCircuitLength;

                foreach (var r in Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None))
                {
                    if (r.TotalCircuitProgress > playerProgressMeters)
                        posRank++;
                }
            }
            else
            {
                foreach (var r in Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None))
                {
                    if (Vector3.Distance(r.transform.position, finishLinePos) < playerDistToFinish)
                        posRank++;
                }
            }

            string ord = posRank == 1 ? "1ST" : posRank == 2 ? "2ND" : posRank == 3 ? "3RD" : posRank + "TH";
            int mins = Mathf.FloorToInt(raceElapsedTime / 60f);
            float secs = raceElapsedTime % 60f;
            string lapTag = isF1CircuitMode ? $"LAP {Mathf.Min(f1PlayerLap, F1TotalLaps)}/{F1TotalLaps}   •   " : "";
            topRaceHudText.text = raceFinished
                ? $"FINISH!  {ord} PLACE  •  {mins:00}:{secs:00.0}"
                : $"{ord} / 6   •   {lapTag}{mins:00}:{secs:00.0}   •   {playerCar.SpeedKmh:F0} KM/H";

            if (!raceFinished && isF1CircuitMode)
            {
                if (f1SectorMask == 7 && playerDistToFinish < 18f)
                {
                    f1SectorMask = 0;
                    f1PlayerLap++;
                    PlayCrowdCheer();
                    AbujaHaptics.PulseTap();
                    if (f1PlayerLap > F1TotalLaps)
                    {
                        raceFinished = true;
                        AbujaHaptics.PulseShockwave();
                        StopRaceAndShowScoreboard(ord, mins, secs);
                    }
                    else
                    {
                        AsphaltArcadeManager.Instance?.ShowArcadePopup($"<color=#2ee684>🏁 LAP {f1PlayerLap} / {F1TotalLaps} — CITY GATE!</color>", 1.8f);
                    }
                }
            }
            else if (!raceFinished && Vector3.Distance(playerCar.transform.position, finishLinePos) < 16f)
            {
                raceFinished = true;
                PlayCrowdCheer();
                AbujaHaptics.PulseShockwave();
                StopRaceAndShowScoreboard(ord, mins, secs);
            }
        }

        void BuildScoreboardUI(Canvas canvas, Font font)
        {
            scoreboardPanel = new GameObject("CorridorScoreboardPanel", typeof(RectTransform), typeof(Image));
            scoreboardPanel.transform.SetParent(canvas.transform, false);
            RectTransform srt = scoreboardPanel.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            scoreboardPanel.GetComponent<Image>().color = new Color(0.03f, 0.04f, 0.06f, 0.86f);

            MakeRect(srt, "ScoreBorder", Vector2.zero, new Vector2(688f, 468f), new Color(0.18f, 0.86f, 0.52f, 0.95f));
            RectTransform card = MakeRect(srt, "ScoreCard", Vector2.zero, new Vector2(680f, 460f), new Color(0.085f, 0.095f, 0.125f, 0.99f));

            scoreboardHeaderText = MakeLabel(card, font, "FINISH!  1ST PLACE", new Vector2(0f, 184f), new Vector2(640f, 54f), 28, new Color(0.18f, 0.86f, 0.52f), FontStyle.Bold);
            scoreboardBodyText = MakeLabel(card, font, "", new Vector2(0f, 18f), new Vector2(620f, 240f), 17, Color.white, FontStyle.Normal);

            MakeButton(card, font, "ScoreRaceAgainBtn", "↻  RACE AGAIN", new Vector2(-155f, -172f), new Vector2(270f, 54f), 18, new Color(0.184f, 0.42f, 1f, 1f), () =>
            {
                AbujaHaptics.PulseTap();
                if (scoreboardPanel != null) scoreboardPanel.SetActive(false);
                SpawnOnSelectedTrack();
                SetMenuOpen(false);
            });
            MakeButton(card, font, "ScoreMainMenuBtn", "☰  MAIN MENU", new Vector2(155f, -172f), new Vector2(270f, 54f), 18, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                AbujaHaptics.PulseTap();
                if (scoreboardPanel != null) scoreboardPanel.SetActive(false);
                SetMenuOpen(true);
            });

            scoreboardPanel.SetActive(false);
        }

        void StopRaceAndShowScoreboard(string ord, int mins, float secs)
        {
            if (playerCar != null)
            {
                playerCar.controlsEnabled = false;
                var rb = playerCar.GetComponent<Rigidbody>();
                if (rb != null) rb.linearVelocity = Vector3.zero;
            }
            PlayerCarController.AutoAccelerateMobile = false;
            Time.timeScale = 0f;

            var racers = new System.Collections.Generic.List<(string name, float dist, bool isPlayer)>();
            if (playerCar != null)
                racers.Add(("YOU (PLAYER)", Vector3.Distance(playerCar.transform.position, finishLinePos), true));
            foreach (var r in Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None))
                racers.Add((r.gameObject.name.Replace("RivalCar_", ""), Vector3.Distance(r.transform.position, finishLinePos), false));

            racers.Sort((a, b) => a.dist.CompareTo(b.dist));

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"TIME: {mins:00}:{secs:00.00}    •    DRIFT SCORE: {(playerCar != null ? playerCar.DriftScore : 0f):F0}");
            sb.AppendLine("────────────────────────────────────────");
            for (int i = 0; i < racers.Count; i++)
            {
                string marker = racers[i].isPlayer ? "★ " : "   ";
                sb.AppendLine($"{marker}{i + 1}.  {racers[i].name,-18}   ({racers[i].dist:F0}m to line)");
            }

            if (scoreboardHeaderText != null)
                scoreboardHeaderText.text = $"FINISH!  {ord} PLACE";
            if (scoreboardBodyText != null)
                scoreboardBodyText.text = sb.ToString();
            if (scoreboardPanel != null)
            {
                scoreboardPanel.SetActive(true);
                scoreboardPanel.transform.SetAsLastSibling();
            }
        }

        public void SetMenuOpen(bool open)
        {
            Time.timeScale = open ? 0f : 1f;
            if (playerCar != null)
                playerCar.controlsEnabled = !open;
            if (MobileTouchControls.Instance != null)
                MobileTouchControls.Instance.SetTouchVisible(!open, false);
            if (!open)
            {
                PlayerCarController.AutoAccelerateMobile = true;
            }
            if (menuPanel != null)
            {
                menuPanel.SetActive(open);
                if (open) menuPanel.transform.SetAsLastSibling();
            }
            if (open && scoreboardPanel != null)
                scoreboardPanel.SetActive(false);
            if (AbujaGarageShowroom.Instance != null)
                AbujaGarageShowroom.Instance.SetRenderActive(open && activeTab == 2);
            RefreshUI();
        }

        void SpawnOnSelectedTrack()
        {
            raceElapsedTime = 0f;
            raceFinished = false;

            if (selectedTrack == 0)
            {
                isF1CircuitMode = true;
                f1PlayerLap = 1;
                f1SectorMask = 0;
                var f1 = AbujaRush.Environment.CityGateF1TrackBuilder.EnsureBuilt();
                if (playerCar != null)
                    playerCar.ResetCar(f1.StartGridCenter, f1.StartGridRotation);
                if (camFollow != null)
                    camFollow.SnapToTarget();
                finishLinePos = f1.FinishLinePosition;
                if (finishBannerObj != null) Destroy(finishBannerObj);
                SpawnF1CircuitRivals(f1.StartGridCenter, f1.StartGridRotation, f1.CircuitPoints);
                if (camFollow != null)
                    camFollow.SnapToTarget();
                PlayCrowdCheer();
                return;
            }

            isF1CircuitMode = false;
            string pieceName = selectedTrack == 1 ? "Piece_AbujaCorridor" : "Piece_Corridors_CityCenterToCityGate_2";
            Vector3 pos = new Vector3(0f, 1.5f, 0f);
            Quaternion rot = Quaternion.identity;
            MeshFilter bestMf = null;

            GameObject piece = GameObject.Find(pieceName) ?? GameObject.Find("Piece_AbujaCorridor");
            if (piece != null)
            {
                Transform roads = piece.transform.Find("Roads_Ground");
                if (roads != null && roads.childCount > 0)
                {
                    float bestLen = -1f;
                    int scanCount = Mathf.Min(roads.childCount, 200);
                    for (int i = 0; i < scanCount; i++)
                    {
                        MeshFilter cand = roads.GetChild(i).GetComponent<MeshFilter>();
                        if (cand == null || cand.sharedMesh == null || cand.sharedMesh.vertexCount < 4)
                            continue;
                        Vector3[] cv = cand.sharedMesh.vertices;
                        float len = Vector3.Distance(cv[0], cv[cv.Length - 1]);
                        if (len > bestLen)
                        {
                            bestLen = len;
                            bestMf = cand;
                        }
                    }
                    if (bestMf != null)
                    {
                        Vector3[] v = bestMf.sharedMesh.vertices;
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
            if (camFollow != null)
                camFollow.SnapToTarget();

            raceElapsedTime = 0f;
            raceFinished = false;
            SpawnCorridorFinishLine(pos, rot, bestMf);
            SpawnCorridorRivals(pos, rot, bestMf);
            AbujaCorridorSceneBootstrap.SpawnCorridorStreetProps(bestMf);
            AbujaCorridorSceneBootstrap.SpawnRealLifeBuildingLabels(pos);
            PlayCrowdCheer();
        }

        void SpawnCorridorFinishLine(Vector3 startPos, Quaternion startRot, MeshFilter roadMf)
        {
            if (finishBannerObj != null) Destroy(finishBannerObj);

            finishLinePos = startPos + startRot * Vector3.forward * 420f;
            Quaternion finRot = startRot;
            if (roadMf != null && roadMf.sharedMesh != null && roadMf.sharedMesh.vertexCount >= 4)
            {
                Vector3[] v = roadMf.sharedMesh.vertices;
                int last = v.Length - 1;
                finishLinePos = (v[last - 1] + v[last]) * 0.5f;
                Vector3 dir = finishLinePos - ((v[last - 3] + v[last - 2]) * 0.5f);
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                    finRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            finishBannerObj = new GameObject("CorridorFinishArch");
            finishBannerObj.transform.SetPositionAndRotation(finishLinePos, finRot);
            Material pillarMat = AbujaCorridorSceneBootstrap.SafeMat(new Color(0.18f, 0.86f, 0.52f), true);
            Material bannerMat = AbujaCorridorSceneBootstrap.SafeMat(new Color(0.08f, 0.10f, 0.14f), true);

            GameObject leftP = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leftP.transform.SetParent(finishBannerObj.transform, false);
            leftP.transform.localPosition = new Vector3(-9.5f, 4f, 0f);
            leftP.transform.localScale = new Vector3(1f, 8f, 1f);
            DestroyImmediate(leftP.GetComponent<Collider>());
            leftP.GetComponent<Renderer>().sharedMaterial = pillarMat;

            GameObject rightP = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rightP.transform.SetParent(finishBannerObj.transform, false);
            rightP.transform.localPosition = new Vector3(9.5f, 4f, 0f);
            rightP.transform.localScale = new Vector3(1f, 8f, 1f);
            DestroyImmediate(rightP.GetComponent<Collider>());
            rightP.GetComponent<Renderer>().sharedMaterial = pillarMat;

            GameObject topB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            topB.transform.SetParent(finishBannerObj.transform, false);
            topB.transform.localPosition = new Vector3(0f, 7.8f, 0f);
            topB.transform.localScale = new Vector3(20f, 1.8f, 0.8f);
            DestroyImmediate(topB.GetComponent<Collider>());
            topB.GetComponent<Renderer>().sharedMaterial = bannerMat;

            GameObject txtGo = new GameObject("FinishText");
            txtGo.transform.SetParent(topB.transform, false);
            txtGo.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            TextMesh tm = txtGo.AddComponent<TextMesh>();
            tm.text = "FINISH  •  ABUJA";
            tm.characterSize = 0.25f; tm.fontSize = 48; tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
        }

        void SpawnF1CircuitRivals(Vector3 startPos, Quaternion startRot, Vector3[] circuitPoints)
        {
            foreach (var old in Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None))
                Destroy(old.gameObject);

            // Clean up any previous Mad Max pursuit/swarm units
            foreach (var p in Object.FindObjectsByType<AbujaRush.Racing.AbujaMadMaxPursuitAI>(FindObjectsSortMode.None))
                Destroy(p.gameObject);
            foreach (var sb in Object.FindObjectsByType<AbujaRush.Racing.AbujaSwarmBiker>(FindObjectsSortMode.None))
                Destroy(sb.gameObject);

            bool madMax = AbujaRush.Racing.AbujaRaceCategoryState.IsMadMax;
            VehicleKind playerKind = playerCar != null ? playerCar.CurrentVehicleKind : VehicleKind.Supercar;
            var rivalKinds = new System.Collections.Generic.List<VehicleKind>(5);
            if (!madMax)
            {
                // CLASSIC: Clean 6-car race
                for (int i = 0; i < 5; i++) rivalKinds.Add(VehicleKind.Supercar);
            }
            else
            {
                // MAD MAX: Cars + Bike + Keke + Danfo Bus
                int bikesNeeded = playerKind == VehicleKind.Superbike ? 0 : 1;
                int kekesNeeded = playerKind == VehicleKind.KekeNapep ? 0 : 1;
                int danfosNeeded = playerKind == VehicleKind.DanfoBus ? 0 : 1;
                int carsNeeded = 5 - bikesNeeded - kekesNeeded - danfosNeeded;
                for (int i = 0; i < carsNeeded; i++) rivalKinds.Add(VehicleKind.Supercar);
                for (int i = 0; i < bikesNeeded; i++) rivalKinds.Add(VehicleKind.Superbike);
                for (int i = 0; i < kekesNeeded; i++) rivalKinds.Add(VehicleKind.KekeNapep);
                for (int i = 0; i < danfosNeeded; i++) rivalKinds.Add(VehicleKind.DanfoBus);
            }

            Vector3 fwd = startRot * Vector3.forward;
            Vector3 right = startRot * Vector3.right;

            // Place all 6 racers in a tight 2x3 F1 starting grid right behind City Gate so everyone sees all 6 together
            if (playerCar != null)
                playerCar.ResetCar(startPos + right * -3.4f + fwd * -8f, startRot);

            Vector3[] gridSlots =
            {
                right * -3.4f + fwd *  8f,  // Row 1 Left
                right *  3.4f + fwd *  8f,  // Row 1 Right
                right * -3.4f + fwd *  0f,  // Row 2 Left
                right *  3.4f + fwd *  0f,  // Row 2 Right
                right *  3.4f + fwd * -8f   // Row 3 Right (beside Player)
            };
            Color[] rivalColors =
            {
                new Color(0.92f, 0.14f, 0.16f),
                new Color(1.00f, 0.78f, 0.08f),
                new Color(0.10f, 0.52f, 0.96f),
                new Color(0.66f, 0.18f, 0.88f),
                new Color(0.01f, 0.56f, 0.24f)
            };
            RivalCarAI.DriverPersonality[] pers =
            {
                RivalCarAI.DriverPersonality.Sprinter,
                RivalCarAI.DriverPersonality.ApexCarver,
                RivalCarAI.DriverPersonality.AggressiveBlocker,
                RivalCarAI.DriverPersonality.NitroSpecialist,
                RivalCarAI.DriverPersonality.Balanced
            };

            for (int i = 0; i < 5; i++)
            {
                VehicleKind k = rivalKinds[i];
                string tag = k == VehicleKind.Superbike ? "Bike" : (k == VehicleKind.KekeNapep ? "Keke" : (k == VehicleKind.DanfoBus ? "Danfo" : "Car"));
                float spd = k == VehicleKind.Superbike ? 44f : (k == VehicleKind.KekeNapep ? 37f : (k == VehicleKind.DanfoBus ? 40f : 42f - i * 0.6f));
                Color col = (k == VehicleKind.KekeNapep || k == VehicleKind.DanfoBus) ? new Color(1.00f, 0.78f, 0.08f) : rivalColors[i];

                GameObject car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.name = $"Rival_{tag}_{i + 1}";
                car.transform.SetPositionAndRotation(startPos + gridSlots[i], startRot);
                car.transform.localScale = new Vector3(1.5f, 0.55f, 3.0f);
                Rigidbody crb = car.AddComponent<Rigidbody>();
                crb.mass = k == VehicleKind.DanfoBus ? 2600f : 1200f;
                crb.isKinematic = true;
                RivalCarAI ai = car.AddComponent<RivalCarAI>();
                ai.speed = spd;
                ai.rivalColor = col;
                ai.personality = pers[i];
                ai.vehicleKind = k;
                ai.waypoints = (Vector3[])circuitPoints.Clone();
            }

            if (madMax)
            {
                // Spawn NPF Police + FRSC Road Safety pursuit units in Mad Max category!
                AbujaRush.Racing.AbujaMadMaxPursuitAI.SpawnPursuitUnit(false, startPos - fwd * 22f + right * -4f, startRot, circuitPoints, 0);
                AbujaRush.Racing.AbujaMadMaxPursuitAI.SpawnPursuitUnit(true, startPos - fwd * 26f + right * 4f, startRot, circuitPoints, 0);
            }
        }

        void SpawnCorridorRivals(Vector3 startPos, Quaternion startRot, MeshFilter roadMf)
        {
            // Destroy previous corridor rivals if switching tracks
            foreach (var old in Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None))
                Destroy(old.gameObject);

            var wpList = new System.Collections.Generic.List<Vector3>();
            if (roadMf != null && roadMf.sharedMesh != null && roadMf.sharedMesh.vertexCount >= 4)
            {
                Vector3[] v = roadMf.sharedMesh.vertices;
                for (int i = 0; i < v.Length - 1; i += 2)
                {
                    Vector3 center = (v[i] + v[i + 1]) * 0.5f + Vector3.up * 0.67f;
                    wpList.Add(center);
                }
            }
            if (wpList.Count < 2)
            {
                wpList.Add(startPos);
                wpList.Add(startPos + startRot * Vector3.forward * 450f);
            }
            Vector3[] wps = wpList.ToArray();

            Vector3 fwd = startRot * Vector3.forward;
            Vector3 right = startRot * Vector3.right;
            (string name, Vector3 offset, Color col, float spd, RivalCarAI.DriverPersonality pers)[] specs =
            {
                ("RivalCar_SuperEagles", right * -3.4f + fwd * 4f,  new Color(0.01f, 0.52f, 0.22f), 37f, RivalCarAI.DriverPersonality.Sprinter),
                ("RivalCar_AbujaApex",   right *  3.4f + fwd * 2f,  new Color(1f, 0.72f, 0.08f),    35f, RivalCarAI.DriverPersonality.ApexCarver),
                ("RivalCar_ZumaRock",    right * -3.4f - fwd * 4f,  new Color(0.92f, 0.28f, 0.08f), 34f, RivalCarAI.DriverPersonality.AggressiveBlocker),
                ("RivalCar_BlueNile",    fwd * -7f,                 new Color(0.08f, 0.52f, 0.9f),  33f, RivalCarAI.DriverPersonality.NitroSpecialist),
                ("RivalCar_GreenCity",   right *  3.4f - fwd * 4f,  new Color(0.62f, 0.2f, 0.82f),  32f, RivalCarAI.DriverPersonality.Balanced)
            };

            foreach (var s in specs)
            {
                GameObject car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.name = s.name;
                car.transform.SetPositionAndRotation(startPos + s.offset, startRot);
                car.transform.localScale = new Vector3(1.5f, 0.55f, 3.0f);
                Rigidbody crb = car.AddComponent<Rigidbody>();
                crb.mass = 1200f;
                crb.isKinematic = true;
                RivalCarAI ai = car.AddComponent<RivalCarAI>();
                ai.speed = s.spd;
                ai.rivalColor = s.col;
                ai.personality = s.pers;
                ai.waypoints = (Vector3[])wps.Clone();
            }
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

            RectTransform border = MakeRect(mrt, "GraphiteBorder", Vector2.zero, new Vector2(1552f, 912f), new Color(0.184f, 0.42f, 1f, 0.92f));
            RectTransform card = MakeRect(mrt, "GraphiteCard", Vector2.zero, new Vector2(1540f, 900f), new Color(0.085f, 0.095f, 0.125f, 0.98f));

            // Full-Card Street Graffiti Mural Theme
            Texture2D fullGraf = Resources.Load<Texture2D>("Graffiti/graffiti_abuja_kings") ?? Resources.Load<Texture2D>("Graffiti/graffiti_9ja_nitro");
            if (fullGraf != null)
            {
                GameObject cardGraf = new GameObject("CardGraffitiBg", typeof(RectTransform), typeof(RawImage));
                cardGraf.transform.SetParent(card, false);
                RectTransform cgrt = cardGraf.GetComponent<RectTransform>();
                cgrt.anchorMin = Vector2.zero; cgrt.anchorMax = Vector2.one; cgrt.offsetMin = Vector2.zero; cgrt.offsetMax = Vector2.zero;
                RawImage cgRaw = cardGraf.GetComponent<RawImage>();
                cgRaw.texture = fullGraf;
                cgRaw.color = new Color(1f, 1f, 1f, 0.18f);
            }

            RectTransform header = MakeRect(card, "HeaderBar", new Vector2(0f, 388f), new Vector2(1500f, 96f), new Color(0.13f, 0.15f, 0.20f, 1f));
            Texture2D graf = Resources.Load<Texture2D>("Graffiti/graffiti_aso_speed") ?? Resources.Load<Texture2D>("Graffiti/graffiti_abuja_kings");
            if (graf != null)
            {
                GameObject go = new GameObject("GraffitiBanner", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(header, false);
                RectTransform grt = go.GetComponent<RectTransform>();
                grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
                RawImage r = go.GetComponent<RawImage>();
                r.texture = graf;
                r.color = new Color(1f, 1f, 1f, 0.36f);
                r.uvRect = new Rect(0f, 0.25f, 1f, 0.50f);
            }
            MakeRect(header, "HeaderAccent", new Vector2(0f, -45f), new Vector2(1500f, 6f), new Color(0.184f, 0.42f, 1f, 1f));
            MakeLabel(header, font, "CITY RACE  •  ABUJA GEOJSON CORRIDORS", new Vector2(0f, 6f), new Vector2(1420f, 64f), 36, Color.white, FontStyle.Bold);

            tabBgs = new Image[3];
            string[] tabNames = { "1. NEW ABUJA MAPS", "2. MULTIPLAYER", "3. GARAGE & SETTINGS" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button b = MakeButton(card, font, $"Tab_{i}", tabNames[i], new Vector2(-490f + i * 490f, 294f), new Vector2(470f, 58f), 22, new Color(0.13f, 0.16f, 0.22f, 1f), () =>
                {
                    AbujaHaptics.PulseTap();
                    activeTab = idx;
                    RefreshUI();
                });
                tabBgs[i] = b.GetComponent<Image>();
            }

            // TAB 0: ALL ABUJA MAPS + CLASSIC vs MAD MAX CATEGORY
            tabRace = MakeFullChild(card, "TabRace");
            RectTransform trt = tabRace.GetComponent<RectTransform>();
            catClassicBg = MakeButton(trt, font, "CatClassic", "🏁 CLASSIC (6 CARS)", new Vector2(-360f, 232f), new Vector2(690f, 48f), 20, new Color(0.13f, 0.16f, 0.22f, 1f), () =>
            {
                AbujaHaptics.PulseTap();
                AbujaRush.Racing.AbujaRaceCategoryState.ActiveCategory = AbujaRush.Racing.RaceCategoryMode.Classic;
                RefreshUI();
            }).GetComponent<Image>();
            catMadMaxBg = MakeButton(trt, font, "CatMadMax", "🔥 MAD MAX NAIJA (BIKES • KEKE • DANFO • POLICE)", new Vector2(360f, 232f), new Vector2(690f, 48f), 19, new Color(0.85f, 0.30f, 0.08f, 1f), () =>
            {
                AbujaHaptics.PulseTap();
                AbujaRush.Racing.AbujaRaceCategoryState.ActiveCategory = AbujaRush.Racing.RaceCategoryMode.MadMax;
                RefreshUI();
            }).GetComponent<Image>();

            string[] tracks =
            {
                "0. CITY GATE F1 GRAND PRIX (3-LAP CIRCUIT)  —  City Gate Finish • Cars, Bikes & Keke",
                "1. WITHIN CITY CENTRE  —  Sani Abacha Way & Independence Ave (GeoJSON)",
                "2. CITY GATE TO CITY CENTRE  —  Constitution Ave & Nnamdi Azikiwe (GeoJSON)",
                "3. ABUJA GRAND CIRCUIT (7.02 KM)  —  Central Mosque • Wuse 2 • Jabi Lake",
                "4. AIRPORT CORRIDOR  —  City Gate → Airport Roundabout & Back",
                "5. JABI LAKE WATERFRONT SPRINT (1.57 KM)  —  Lakeside Drift",
                "6. ABUJA CBD EXPRESSWAY SPRINT (1.65 KM)  —  Central Area",
                "7. LIFE CAMP ROUNDABOUT DRIFT ARENA  —  Technical Drift"
            };
            trackBgs = new Image[tracks.Length];
            for (int i = 0; i < tracks.Length; i++)
            {
                int tIdx = i;
                Button tb = MakeButton(trt, font, $"Track_{i}", tracks[i], new Vector2(0f, 174f - i * 56f), new Vector2(1420f, 48f), 20, new Color(0.13f, 0.15f, 0.20f, 1f), () =>
                {
                    AbujaHaptics.PulseTap();
                    selectedTrack = tIdx;
                    RefreshUI();
                });
                trackBgs[i] = tb.GetComponent<Image>();
            }

            MakeButton(trt, font, "StartRaceBtn", "▶   DRIVE SELECTED TRACK", new Vector2(0f, -310f), new Vector2(620f, 74f), 27, new Color(0.184f, 0.42f, 1f, 1f), () =>
            {
                AbujaHaptics.PulseTap();
                if (selectedTrack <= 2)
                {
                    SpawnOnSelectedTrack();
                    SetMenuOpen(false);
                }
                else
                {
                    int[] legacyMapModes = { 4, 1, 2, 3, 0 }; // GrandCircuit, AirportCorridor/Banex, JabiLake, CBD, LifeCamp
                    PlayerPrefs.SetInt("AbujaCorridor_TargetMode", legacyMapModes[selectedTrack - 3]);
                    PlayerPrefs.Save();
                    Time.timeScale = 1f;
                    SceneManager.LoadScene("SampleScene");
                }
            });

            // TAB 1: MULTIPLAYER
            tabMulti = MakeFullChild(card, "TabMulti");
            RectTransform murt = tabMulti.GetComponent<RectTransform>();
            var mp = AbujaMultiplayerManager.EnsureInstance();
            mp.StartLanDiscovery();

            multiStatusText = MakeLabel(murt, font, mp.StatusMessage, new Vector2(0f, 190f), new Vector2(1400f, 48f), 24, new Color(0.35f, 0.85f, 1f), FontStyle.Bold);
            Button cBtn = MakeButton(murt, font, "MpChallenge", mp.GetChallengeLabel(), new Vector2(-360f, 100f), new Vector2(680f, 68f), 22, new Color(0.15f, 0.18f, 0.26f, 1f), () => { mp.CycleChallengeType(); RefreshMultiUI(); });
            multiChallengeText = cBtn.GetComponentInChildren<Text>();
            MakeButton(murt, font, "MpHostLan", "HOST WI-FI / HOTSPOT RACE", new Vector2(360f, 100f), new Vector2(680f, 68f), 22, new Color(0.184f, 0.42f, 1f, 1f), () => { mp.HostLanRace(selectedTrack); RefreshMultiUI(); });
            Button jlBtn = MakeButton(murt, font, "MpJoinLan", "SCANNING WI-FI / HOTSPOT...", new Vector2(0f, 6f), new Vector2(1400f, 68f), 22, new Color(0.12f, 0.22f, 0.18f, 1f), () =>
            {
                if (mp.DiscoveredRooms.Count > 0) { mp.JoinLanRoom(mp.DiscoveredRooms[0]); RefreshMultiUI(); }
            });
            multiLanBtnText = jlBtn.GetComponentInChildren<Text>();

            GameObject inObj = new GameObject("MpCodeInput", typeof(RectTransform), typeof(Image), typeof(InputField));
            inObj.transform.SetParent(murt, false);
            RectTransform irt = inObj.GetComponent<RectTransform>();
            irt.anchoredPosition = new Vector2(-360f, -94f); irt.sizeDelta = new Vector2(420f, 64f);
            inObj.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.11f, 1f);
            multiCodeInput = inObj.GetComponent<InputField>();
            multiCodeInput.placeholder = MakeLabel(irt, font, "ROOM CODE (e.g. A7K2)", Vector2.zero, new Vector2(390f, 52f), 20, new Color(0.55f, 0.60f, 0.70f), FontStyle.Italic);
            multiCodeInput.textComponent = MakeLabel(irt, font, "", Vector2.zero, new Vector2(390f, 52f), 24, Color.white, FontStyle.Bold);

            MakeButton(murt, font, "MpHostOnline", "HOST HOTSPOT / ONLINE", new Vector2(60f, -94f), new Vector2(320f, 64f), 18, new Color(0.16f, 0.24f, 0.38f, 1f), () => { mp.HostOnlineRace(selectedTrack); RefreshMultiUI(); });
            MakeButton(murt, font, "MpJoinOnline", "JOIN BY CODE", new Vector2(420f, -94f), new Vector2(320f, 64f), 20, new Color(0.14f, 0.32f, 0.26f, 1f), () => { mp.JoinOnlineRace(multiCodeInput.text); RefreshMultiUI(); });
            MakeButton(murt, font, "MpEnterTrack", "▶  START MULTIPLAYER RACE", new Vector2(0f, -220f), new Vector2(620f, 76f), 26, new Color(0.184f, 0.42f, 1f, 1f), () =>
            {
                mp.BroadcastStartRace(selectedTrack);
                SpawnOnSelectedTrack();
                SetMenuOpen(false);
            });
            mp.OnRemoteStartRace += (remoteTrack) =>
            {
                selectedTrack = remoteTrack;
                SpawnOnSelectedTrack();
                SetMenuOpen(false);
            };

            // TAB 2: ASPHALT 3D GARAGE SHOWROOM & SETTINGS
            tabGarage = MakeFullChild(card, "TabGarage");
            RectTransform grt2 = tabGarage.GetComponent<RectTransform>();
            var sr = AbujaGarageShowroom.EnsureInstance();

            MakeRect(grt2, "ShowroomFrame", new Vector2(-320f, 66f), new Vector2(750f, 360f), new Color(0.184f, 0.42f, 1f, 0.90f));
            GameObject preview = new GameObject("ShowroomPreview", typeof(RectTransform), typeof(RawImage));
            preview.transform.SetParent(grt2, false);
            RectTransform prt = preview.GetComponent<RectTransform>();
            prt.anchoredPosition = new Vector2(-320f, 66f); prt.sizeDelta = new Vector2(738f, 348f);
            preview.GetComponent<RawImage>().texture = sr.ShowroomTexture;

            garageCarTitle = MakeLabel(grt2, font, sr.GetCarTitle(), new Vector2(380f, 214f), new Vector2(580f, 54f), 27, Color.white, FontStyle.Bold);
            string[] statLabels = { "TOP SPEED", "ACCELERATION", "HANDLING", "NITRO BOOST" };
            garageStatFills = new RectTransform[4];
            for (int s = 0; s < 4; s++)
            {
                float sy = 148f - s * 64f;
                MakeLabel(grt2, font, statLabels[s], new Vector2(380f, sy + 18f), new Vector2(560f, 28f), 18, new Color(0.70f, 0.78f, 0.92f), FontStyle.Bold);
                MakeRect(grt2, $"SBg_{s}", new Vector2(380f, sy - 8f), new Vector2(560f, 18f), new Color(0.06f, 0.08f, 0.12f, 1f));
                RectTransform fill = MakeRect(grt2, $"SFill_{s}", new Vector2(100f, sy - 8f), new Vector2(560f, 18f), new Color(0.184f, 0.42f, 1f, 1f));
                fill.pivot = new Vector2(0f, 0.5f);
                garageStatFills[s] = fill;
            }

            MakeButton(grt2, font, "PrevCar", "◀  PREV CAR", new Vector2(-505f, -150f), new Vector2(360f, 56f), 22, new Color(0.15f, 0.18f, 0.26f, 1f), () => { sr.SelectCar(sr.SelectedCarIndex - 1, playerCar); RefreshUI(); });
            MakeButton(grt2, font, "NextCar", "NEXT CAR  ▶", new Vector2(-130f, -150f), new Vector2(360f, 56f), 22, new Color(0.184f, 0.42f, 1f, 1f), () => { sr.SelectCar(sr.SelectedCarIndex + 1, playerCar); RefreshUI(); });
            MakeButton(grt2, font, "DriveCar", "▶  DRIVE THIS CAR", new Vector2(380f, -150f), new Vector2(560f, 56f), 23, new Color(0.02f, 0.52f, 0.30f, 1f), () => { SpawnOnSelectedTrack(); SetMenuOpen(false); });

            // Car Image Cards Strip (clickable car thumbnails with livery paint + supercar photo)
            int carCount = PlayerCarController.Liveries.Length;
            carCardBorders = new Image[carCount];
            Texture2D carThumbTex = Resources.Load<Texture2D>("city_race_keyart");
            for (int c = 0; c < carCount; c++)
            {
                int carIdx = c;
                float cx = -575f + c * 230f;
                var liv = PlayerCarController.Liveries[c];
                RectTransform cBorder = MakeRect(grt2, $"CarCardBorder_{c}", new Vector2(cx, -238f), new Vector2(218f, 86f), new Color(0.20f, 0.24f, 0.32f, 1f));
                carCardBorders[c] = cBorder.GetComponent<Image>();

                Button cardBtn = MakeButton(grt2, font, $"CarCardBtn_{c}", "", new Vector2(cx, -238f), new Vector2(210f, 78f), 14, new Color(0.10f, 0.12f, 0.17f, 1f), () =>
                {
                    AbujaHaptics.PulseTap();
                    sr.SelectCar(carIdx, playerCar);
                    RefreshUI();
                });
                if (carThumbTex != null)
                {
                    GameObject imgGo = new GameObject("CarPhoto", typeof(RectTransform), typeof(RawImage));
                    imgGo.transform.SetParent(cardBtn.transform, false);
                    RectTransform ir = imgGo.GetComponent<RectTransform>();
                    ir.anchoredPosition = new Vector2(-64f, 0f); ir.sizeDelta = new Vector2(114f, 64f);
                    RawImage rImg = imgGo.GetComponent<RawImage>();
                    rImg.texture = carThumbTex;
                    rImg.color = Color.Lerp(Color.white, liv.bodyColor, 0.45f);
                }
                MakeRect(cardBtn.GetComponent<RectTransform>(), "PaintSwatch", new Vector2(60f, 18f), new Vector2(110f, 14f), liv.bodyColor);
                string shortName = liv.name.Split('(')[0].Trim();
                if (shortName.Length > 13) shortName = shortName.Substring(0, 13);
                MakeLabel(cardBtn.GetComponent<RectTransform>(), font, shortName, new Vector2(60f, -14f), new Vector2(120f, 40f), 14, Color.white, FontStyle.Bold);
            }

            steerBtnText = MakeButton(grt2, font, "SetSteer", "STEER: TOUCH SIDES", new Vector2(-460f, -328f), new Vector2(440f, 56f), 20, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                AbujaGameSettings.SetTiltSteerEnabled(!PlayerCarController.TiltSteerEnabled);
                RefreshUI();
            }).GetComponentInChildren<Text>();
            hapticsBtnText = MakeButton(grt2, font, "SetHaptics", "HAPTICS: ON", new Vector2(0f, -328f), new Vector2(420f, 56f), 20, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                AbujaGameSettings.SetHapticsEnabled(!AbujaGameSettings.HapticsEnabled);
                RefreshUI();
            }).GetComponentInChildren<Text>();
            graphicsBtnText = MakeButton(grt2, font, "SetGfx", "GRAPHICS: MEDIUM", new Vector2(460f, -328f), new Vector2(440f, 56f), 20, new Color(0.14f, 0.18f, 0.26f, 1f), () =>
            {
                int nextP = ((int)AbujaGameSettings.ActivePreset + 1) % 3;
                AbujaGameSettings.ApplyGraphicsPreset((AbujaGameSettings.GraphicsPreset)nextP);
                RefreshUI();
            }).GetComponentInChildren<Text>();

            MakeLabel(card, font, "Made by Angel Tech & Media.  •  Made in Nigeria  •  © OpenStreetMap contributors", new Vector2(0f, -412f), new Vector2(1420f, 36f), 18, new Color(0.64f, 0.70f, 0.78f), FontStyle.Normal);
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
            bool isMadMax = AbujaRush.Racing.AbujaRaceCategoryState.IsMadMax;
            if (catClassicBg != null) catClassicBg.color = !isMadMax ? new Color(0.184f, 0.42f, 1f, 1f) : new Color(0.13f, 0.16f, 0.22f, 1f);
            if (catMadMaxBg != null) catMadMaxBg.color = isMadMax ? new Color(0.88f, 0.32f, 0.08f, 1f) : new Color(0.13f, 0.16f, 0.22f, 1f);

            if (AbujaGarageShowroom.Instance != null)
            {
                var sr = AbujaGarageShowroom.Instance;
                sr.SetRenderActive(menuPanel != null && menuPanel.activeSelf && activeTab == 2);
                if (carCardBorders != null)
                    for (int c = 0; c < carCardBorders.Length; c++)
                        if (carCardBorders[c] != null)
                            carCardBorders[c].color = (c == sr.SelectedCarIndex) ? new Color(0.184f, 0.42f, 1f, 1f) : new Color(0.20f, 0.24f, 0.32f, 1f);
                if (garageCarTitle != null) garageCarTitle.text = sr.GetCarTitle().ToUpper();
                if (garageStatFills != null && garageStatFills.Length == 4)
                {
                    sr.GetCarStats(out float sp, out float ac, out float ha, out float ni);
                    float[] vals = { sp, ac, ha, ni };
                    for (int s = 0; s < 4; s++)
                        if (garageStatFills[s] != null) garageStatFills[s].sizeDelta = new Vector2(Mathf.Lerp(60f, 560f, vals[s]), 18f);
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
        private static bool corridorHookRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterCorridorHook()
        {
            if (corridorHookRegistered) return;
            corridorHookRegistered = true;
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name == "AbujaCorridor")
                    OnSceneLoaded();
                else if (string.IsNullOrEmpty(scene.name) || scene.name == "Untitled")
                    SceneManager.LoadScene("AbujaCorridor");
            };
        }

        private static void OnSceneLoaded()
        {
            if (SceneManager.GetActiveScene().name != "AbujaCorridor")
                return;

            // Layer the 12-technique URP Golden-Hour & Asphalt Post-Processing realism onto AbujaCorridor.unity
            AsphaltPostProcessManager.EnsureInstance();
            AbujaRush.Rendering.AbujaRenderingManager.EnsureInstance();
            EnhanceCorridorGraphics();

            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.74f, 0.72f, 0.68f);
            RenderSettings.fogDensity = 0.0008f;

            // Solid Abuja Ground Plane underneath all GeoJSON roads so the car never falls into empty space at road ends/junctions
            if (GameObject.Find("AbujaCorridorGroundPlane") == null)
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "AbujaCorridorGroundPlane";
                ground.transform.position = new Vector3(0f, -0.62f, 0f);
                ground.transform.localScale = new Vector3(16000f, 1.0f, 16000f);
                Material gMat = RaceWorldBuilder.CreateLateriteShoulderMaterial();
                if (gMat != null)
                {
                    gMat.mainTextureScale = new Vector2(1800f, 1800f);
                    ground.GetComponent<MeshRenderer>().sharedMaterial = gMat;
                }
            }

            GameObject carObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            carObj.name = "PlayerCar";
            carObj.transform.localScale = new Vector3(2.0f, 1.1f, 4.4f);
            Rigidbody rb = carObj.AddComponent<Rigidbody>();
            rb.mass = 1350f;
            PlayerCarController player = carObj.AddComponent<PlayerCarController>();

            var f1Boot = AbujaRush.Environment.CityGateF1TrackBuilder.EnsureBuilt();
            player.ResetCar(f1Boot.StartGridCenter, f1Boot.StartGridRotation);

            Camera mainCam = Camera.main;
            CameraFollow cf = null;
            if (mainCam != null)
            {
                cf = mainCam.GetComponent<CameraFollow>() ?? mainCam.gameObject.AddComponent<CameraFollow>();
                cf.target = carObj.transform;
                cf.enabled = true;
                cf.SnapToTarget();
            }

            if (Object.FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

            GameObject canvasObj = new GameObject("CorridorHUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            MobileTouchControls.AttachToCanvas(canvas, font);
            if (MobileTouchControls.Instance != null)
                MobileTouchControls.Instance.SetTouchVisible(false, false);

            AbujaIntroAndGarageUI.EnsureInstance();
            var menuCtrl = canvasObj.AddComponent<AbujaCorridorMenuController>();
            menuCtrl.Initialize(player, cf, canvas, font);

            var miniMap = canvasObj.AddComponent<AbujaCorridorMiniMap>();
            miniMap.Initialize(player, canvas, font);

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
        static void BuildCorridorGuardrails(string pieceName)
        {
            GameObject piece = GameObject.Find(pieceName);
            if (piece == null) return;
            Transform roads = piece.transform.Find("Roads_Ground");
            if (roads == null) return;

            GameObject railParent = new GameObject(pieceName + "_Guardrails");
            Material railMat = SafeMat(new Color(0.76f, 0.78f, 0.82f), false);

            int maxRoads = Mathf.Min(roads.childCount, 280);
            for (int r = 0; r < maxRoads; r++)
            {
                MeshFilter mf = roads.GetChild(r).GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount < 4)
                    continue;
                Vector3[] v = mf.sharedMesh.vertices;
                // Only add guardrails on wider primary/major roads (>= 10m wide)
                if (Vector3.Distance(v[0], v[1]) < 10f)
                    continue;

                CreateEdgeRailMesh(railParent.transform, $"Rail_{r}", v, railMat);
            }
        }

        static void CreateEdgeRailMesh(Transform parent, string name, Vector3[] roadVerts, Material mat)
        {
            int pairs = roadVerts.Length / 2;
            if (pairs < 2) return;

            var verts = new System.Collections.Generic.List<Vector3>(pairs * 4);
            var tris = new System.Collections.Generic.List<int>((pairs - 1) * 12);
            const float railH = 1.05f;

            // Left edge (even indices) & Right edge (odd indices)
            for (int side = 0; side < 2; side++)
            {
                int baseIdx = verts.Count;
                for (int i = 0; i < pairs; i++)
                {
                    Vector3 p = roadVerts[i * 2 + side];
                    verts.Add(p);
                    verts.Add(p + Vector3.up * railH);
                    if (i < pairs - 1)
                    {
                        int b = baseIdx + i * 2;
                        tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                        tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                        // Backface so collision works from both sides
                        tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                        tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
                    }
                }
            }

            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent, false);
            Mesh m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            go.GetComponent<MeshFilter>().sharedMesh = m;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.GetComponent<MeshCollider>().sharedMesh = m;
        }
        static void EnhanceCorridorGraphics()
        {
            // Golden-Hour Abuja directional sunlight
            Light sun = Object.FindFirstObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.color = new Color(1.0f, 0.88f, 0.72f);
                sun.intensity = 1.65f;
                sun.transform.rotation = Quaternion.Euler(24f, 225f, 0f);
                sun.shadows = LightShadows.Soft;
            }

            // Apply the exact same procedural wet-asphalt + road markings material from RaceWorldBuilder
            Material asphaltMat = RaceWorldBuilder.CreateAsphaltMaterial(true);
            string[] pieceNames = { "Piece_AbujaCorridor", "Piece_Corridors_CityCenterToCityGate_1", "Piece_Corridors_CityCenterToCityGate_2" };
            foreach (string pName in pieceNames)
            {
                GameObject piece = GameObject.Find(pName);
                if (piece == null) continue;
                foreach (string sub in new[] { "Roads_Ground", "Roads_Bridges" })
                {
                    Transform roads = piece.transform.Find(sub);
                    if (roads == null) continue;
                    for (int i = 0; i < roads.childCount; i++)
                    {
                        Renderer r = roads.GetChild(i).GetComponent<Renderer>();
                        if (r != null && asphaltMat != null)
                            r.sharedMaterial = asphaltMat;
                    }
                }

                // Upgrade plain beige building cubes with procedural Abuja glass & concrete window facade
                Transform bldgs = piece.transform.Find("Buildings_Massing");
                if (bldgs != null && bldgs.childCount > 0)
                {
                    Material cityBldgMat = CreateProceduralBuildingMaterial();
                    bool mobile = Application.isMobilePlatform;
                    for (int i = 0; i < bldgs.childCount; i++)
                    {
                        Transform bt = bldgs.GetChild(i);
                        if (mobile && i > 350)
                        {
                            bt.gameObject.SetActive(false);
                            continue;
                        }
                        Renderer br = bt.GetComponent<Renderer>();
                        if (br != null)
                        {
                            br.sharedMaterial = cityBldgMat;
                            if (mobile)
                                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                    }
                }
            }
        }

        static Material CreateProceduralBuildingMaterial()
        {
            const int w = 128, h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color wall = new Color(0.56f, 0.55f, 0.53f);
            Color glassDark = new Color(0.10f, 0.16f, 0.24f);
            Color glassLit = new Color(0.88f, 0.78f, 0.52f);
            var rng = new System.Random(101);
            for (int y = 0; y < h; y++)
            {
                bool isFloorBand = (y % 16) < 4;
                for (int x = 0; x < w; x++)
                {
                    bool isPillar = (x % 16) < 3;
                    if (isFloorBand || isPillar)
                        tex.SetPixel(x, y, wall);
                    else
                        tex.SetPixel(x, y, (rng.NextDouble() < 0.22) ? glassLit : glassDark);
                }
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();

            Material mat = SafeMat(Color.white, false);
            mat.mainTexture = tex;
            mat.mainTextureScale = new Vector2(3f, 3f);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
            }
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.45f);
            return mat;
        }

        public static void SpawnCorridorStreetProps(MeshFilter roadMf)
        {
            GameObject oldProps = GameObject.Find("AbujaCorridorStreetProps");
            if (oldProps != null) Object.Destroy(oldProps);
            if (roadMf == null || roadMf.sharedMesh == null || roadMf.sharedMesh.vertexCount < 4)
                return;

            GameObject root = new GameObject("AbujaCorridorStreetProps");
            Material poleMat = SafeMat(new Color(0.28f, 0.30f, 0.34f), false);
            Material trunkMat = SafeMat(new Color(0.36f, 0.26f, 0.18f), false);
            Material leafMat = SafeMat(new Color(0.10f, 0.42f, 0.16f), false);
            Material lampMat = SafeMat(new Color(1f, 0.92f, 0.72f), true);

            Vector3[] v = roadMf.sharedMesh.vertices;
            int step = Mathf.Max(2, (v.Length / 2) / 18 * 2);
            for (int i = 0; i < v.Length - 1; i += step)
            {
                Vector3 leftEdge = v[i];
                Vector3 rightEdge = v[i + 1];
                Vector3 sideDir = (rightEdge - leftEdge).normalized;
                for (int s = 0; s < 2; s++)
                {
                    Vector3 basePos = (s == 0) ? (leftEdge - sideDir * 2.2f) : (rightEdge + sideDir * 2.2f);
                    // Streetlight pole
                    GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pole.transform.SetParent(root.transform, false);
                    pole.transform.position = basePos + Vector3.up * 4.2f;
                    pole.transform.localScale = new Vector3(0.22f, 4.2f, 0.22f);
                    Object.DestroyImmediate(pole.GetComponent<Collider>());
                    pole.GetComponent<Renderer>().sharedMaterial = poleMat;

                    GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    lamp.transform.SetParent(root.transform, false);
                    lamp.transform.position = basePos + Vector3.up * 8.4f + ((s == 0) ? sideDir * 1.1f : -sideDir * 1.1f);
                    lamp.transform.localScale = new Vector3(1.4f, 0.22f, 0.45f);
                    Object.DestroyImmediate(lamp.GetComponent<Collider>());
                    lamp.GetComponent<Renderer>().sharedMaterial = lampMat;

                    // Abuja roadside palm tree
                    Vector3 palmPos = basePos + ((s == 0) ? -sideDir * 2.5f : sideDir * 2.5f);
                    GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    trunk.transform.SetParent(root.transform, false);
                    trunk.transform.position = palmPos + Vector3.up * 3.5f;
                    trunk.transform.localScale = new Vector3(0.32f, 3.5f, 0.32f);
                    Object.DestroyImmediate(trunk.GetComponent<Collider>());
                    trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                    GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    crown.transform.SetParent(root.transform, false);
                    crown.transform.position = palmPos + Vector3.up * 7.2f;
                    crown.transform.localScale = new Vector3(3.4f, 1.5f, 3.4f);
                    Object.DestroyImmediate(crown.GetComponent<Collider>());
                    crown.GetComponent<Renderer>().sharedMaterial = leafMat;
                }
            }
        }

        public static void SpawnRealLifeBuildingLabels(Vector3 focusOrigin)
        {
            GameObject old = GameObject.Find("AbujaBuildingLabels");
            if (old != null) Object.Destroy(old);

            GameObject labelRoot = new GameObject("AbujaBuildingLabels");
            const double originLon = 7.4750;
            const double originLat = 9.0550;
            double metersPerLat = 111320.0;
            double metersPerLon = 111320.0 * System.Math.Cos(originLat * System.Math.PI / 180.0);

            var candidates = new System.Collections.Generic.List<(string name, Vector3 pos, float distSq)>();
            string[] resPaths = { "AbujaCorridor", "Corridors/CityCenterToCityGate_1", "Corridors/CityCenterToCityGate_2" };

            foreach (string resPath in resPaths)
            {
                TextAsset ta = Resources.Load<TextAsset>(resPath);
                if (ta == null) continue;

                // Fast zero-regex scan so mobile phones never hitch on 12MB GeoJSON files
                string text = ta.text;
                int cursor = 0;
                int scanned = 0;
                while (cursor < text.Length && scanned < 800 && candidates.Count < 300)
                {
                    int nameIdx = text.IndexOf("\"name\"", cursor, System.StringComparison.Ordinal);
                    if (nameIdx < 0) break;
                    cursor = nameIdx + 6;
                    scanned++;

                    int q1 = text.IndexOf('"', text.IndexOf(':', cursor) + 1);
                    if (q1 < 0) break;
                    int q2 = text.IndexOf('"', q1 + 1);
                    if (q2 < 0 || q2 - q1 > 60) continue;
                    string bName = text.Substring(q1 + 1, q2 - q1 - 1);

                    int coordStart = text.IndexOf("\"coordinates\"", cursor, System.StringComparison.Ordinal);
                    if (coordStart < 0 || coordStart - cursor > 1200) continue;

                    var pm = System.Text.RegularExpressions.Regex.Match(
                        text.Substring(coordStart, Mathf.Min(220, text.Length - coordStart)),
                        @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]");
                    if (!pm.Success) continue;

                    double lon = double.Parse(pm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    double lat = double.Parse(pm.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                    Vector3 worldPos = new Vector3((float)((lon - originLon) * metersPerLon), 24f, (float)((lat - originLat) * metersPerLat));
                    float dSq = (worldPos - focusOrigin).sqrMagnitude;
                    candidates.Add((bName, worldPos, dSq));
                }
            }

            candidates.Sort((a, b) => a.distSq.CompareTo(b.distSq));
            var placedPositions = new System.Collections.Generic.List<Vector3>();
            Material plateMat = SafeMat(new Color(0.06f, 0.08f, 0.12f), true);

            int spawned = 0;
            for (int i = 0; i < candidates.Count && spawned < 120; i++)
            {
                Vector3 wp = candidates[i].pos;
                bool tooClose = false;
                for (int p = 0; p < placedPositions.Count; p++)
                {
                    if ((placedPositions[p] - wp).sqrMagnitude < 45f * 45f) { tooClose = true; break; }
                }
                if (tooClose) continue;
                placedPositions.Add(wp);

                GameObject lblGo = new GameObject("Label_" + candidates[i].name);
                lblGo.transform.SetParent(labelRoot.transform, false);
                lblGo.transform.position = wp;

                GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.transform.SetParent(lblGo.transform, false);
                plate.transform.localPosition = new Vector3(0f, 0f, 0.35f);
                plate.transform.localScale = new Vector3(Mathf.Clamp(candidates[i].name.Length * 1.15f, 10f, 28f), 3.6f, 0.25f);
                Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.GetComponent<Renderer>().sharedMaterial = plateMat;

                TextMesh tm = lblGo.AddComponent<TextMesh>();
                tm.text = candidates[i].name;
                tm.characterSize = 0.75f;
                tm.fontSize = 36;
                tm.fontStyle = FontStyle.Bold;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = new Color(1f, 0.94f, 0.72f);
                lblGo.AddComponent<CorridorBillboardLabel>();
                spawned++;
            }
        }
        public static Material SafeMat(Color color, bool unlit)
        {
            Shader s = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default"));
            Material m;
            if (s != null)
            {
                m = new Material(s);
            }
            else
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                m = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
                Object.DestroyImmediate(tmp);
            }
            m.color = color;
            return m;
        }
    }

    public class CorridorBillboardLabel : MonoBehaviour
    {
        private Camera mainCam;
        void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam != null)
                transform.rotation = Quaternion.LookRotation(transform.position - mainCam.transform.position, Vector3.up);
        }
    }

    /// <summary>
    /// Lightweight live radar mini-map in the top-left corner of AbujaCorridor.unity showing the player
    /// (green dot) and all 5 AI competitors (orange/blue dots) relative to the car's heading.
    /// </summary>
    public class AbujaCorridorMiniMap : MonoBehaviour
    {
        private PlayerCarController player;
        private RectTransform mapPanel;
        private RectTransform playerDot;
        private readonly System.Collections.Generic.List<RectTransform> rivalDots = new System.Collections.Generic.List<RectTransform>();
        private readonly System.Collections.Generic.List<RectTransform> trackDots = new System.Collections.Generic.List<RectTransform>();
        private RivalCarAI[] cachedRivals;
        private bool expanded;
        private const float WorldRangeMeters = 260f;

        public void Initialize(PlayerCarController playerCar, Canvas canvas, Font font)
        {
            player = playerCar;

            GameObject panelObj = new GameObject("CorridorMiniMap", typeof(RectTransform), typeof(Image), typeof(Button));
            panelObj.transform.SetParent(canvas.transform, false);
            mapPanel = panelObj.GetComponent<RectTransform>();
            mapPanel.anchorMin = new Vector2(0f, 1f);
            mapPanel.anchorMax = new Vector2(0f, 1f);
            mapPanel.pivot = new Vector2(0f, 1f);
            mapPanel.anchoredPosition = new Vector2(24f, -76f);
            mapPanel.sizeDelta = new Vector2(200f, 140f);

            Image bg = panelObj.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.08f, 0.11f, 0.86f);
            panelObj.GetComponent<Button>().onClick.AddListener(() =>
            {
                expanded = !expanded;
                mapPanel.sizeDelta = expanded ? new Vector2(360f, 250f) : new Vector2(200f, 140f);
            });

            // Emerald border frame
            CreateLine(mapPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 3f), new Color(0.18f, 0.86f, 0.52f, 0.9f));
            CreateLine(mapPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 3f), new Color(0.18f, 0.86f, 0.52f, 0.9f));

            // Center crosshair / road axis line
            GameObject axis = new GameObject("RoadAxis", typeof(RectTransform), typeof(Image));
            axis.transform.SetParent(mapPanel, false);
            RectTransform art = axis.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0.5f, 0.08f); art.anchorMax = new Vector2(0.5f, 0.92f);
            art.offsetMin = new Vector2(-1.5f, 0f); art.offsetMax = new Vector2(1.5f, 0f);
            axis.GetComponent<Image>().color = new Color(0.184f, 0.42f, 1f, 0.45f);
            axis.GetComponent<Image>().raycastTarget = false;

            // Player dot (bright emerald)
            playerDot = CreateDot(mapPanel, "PlayerDot", new Color(0.18f, 0.92f, 0.52f, 1f), 14f);

            // Title badge
            GameObject lblObj = new GameObject("MapTag", typeof(RectTransform), typeof(Text));
            lblObj.transform.SetParent(mapPanel, false);
            Text t = lblObj.GetComponent<Text>();
            t.font = font; t.text = "RADAR"; t.fontSize = 11; t.fontStyle = FontStyle.Bold;
            t.color = new Color(0.70f, 0.85f, 0.82f); t.alignment = TextAnchor.UpperLeft; t.raycastTarget = false;
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = new Vector2(8f, 4f); lrt.offsetMax = new Vector2(-8f, -6f);
        }

        void Update()
        {
            if (mapPanel == null || player == null)
                return;

            bool show = player.controlsEnabled && Time.timeScale > 0.01f;
            if (mapPanel.gameObject.activeSelf != show)
                mapPanel.gameObject.SetActive(show);
            if (!show)
                return;

            if (cachedRivals == null || cachedRivals.Length == 0 || Time.frameCount % 60 == 0)
                cachedRivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);

            while (rivalDots.Count < cachedRivals.Length)
                rivalDots.Add(CreateDot(mapPanel, "RivalDot_" + rivalDots.Count, new Color(1f, 0.55f, 0.12f, 1f), 10f));

            float halfW = mapPanel.rect.width * 0.44f;
            float halfH = mapPanel.rect.height * 0.44f;
            float range = expanded ? WorldRangeMeters * 1.8f : WorldRangeMeters;

            Vector3 pPos = player.transform.position;
            Vector3 pFwd = player.transform.forward; pFwd.y = 0f; pFwd.Normalize();
            Vector3 pRight = player.transform.right; pRight.y = 0f; pRight.Normalize();

            for (int i = 0; i < rivalDots.Count; i++)
            {
                if (i >= cachedRivals.Length || cachedRivals[i] == null)
                {
                    rivalDots[i].gameObject.SetActive(false);
                    continue;
                }
                rivalDots[i].gameObject.SetActive(true);
                Vector3 delta = cachedRivals[i].transform.position - pPos;
                float rx = Mathf.Clamp(Vector3.Dot(delta, pRight) / range, -1f, 1f) * halfW;
                float ry = Mathf.Clamp(Vector3.Dot(delta, pFwd) / range, -1f, 1f) * halfH;
                rivalDots[i].anchoredPosition = new Vector2(rx, ry);
            }

            // Draw F1 track loop outline when racing City Gate F1 Grand Prix
            var f1 = AbujaRush.Environment.CityGateF1TrackBuilder.Instance;
            bool showF1Outline = f1 != null && f1.CircuitPoints != null && Vector3.Distance(pPos, AbujaRush.Environment.CityGateF1TrackBuilder.CircuitOrigin) < 1200f;
            if (showF1Outline)
            {
                int step = 3;
                int needed = (f1.CircuitPoints.Length + step - 1) / step;
                while (trackDots.Count < needed)
                {
                    var td = CreateDot(mapPanel, "TrackDot_" + trackDots.Count, new Color(0.75f, 0.85f, 1f, 0.45f), 4f);
                    td.SetAsFirstSibling();
                    trackDots.Add(td);
                }
                int idx = 0;
                for (int k = 0; k < f1.CircuitPoints.Length && idx < trackDots.Count; k += step)
                {
                    Vector3 delta = f1.CircuitPoints[k] - pPos;
                    float rx = Mathf.Clamp(Vector3.Dot(delta, pRight) / range, -1f, 1f) * halfW;
                    float ry = Mathf.Clamp(Vector3.Dot(delta, pFwd) / range, -1f, 1f) * halfH;
                    trackDots[idx].gameObject.SetActive(true);
                    trackDots[idx].anchoredPosition = new Vector2(rx, ry);
                    idx++;
                }
                for (int k = idx; k < trackDots.Count; k++) trackDots[k].gameObject.SetActive(false);
            }
            else
            {
                for (int k = 0; k < trackDots.Count; k++) trackDots[k].gameObject.SetActive(false);
            }
        }

        static RectTransform CreateDot(Transform parent, string name, Color color, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        static void CreateLine(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Color color)
        {
            GameObject go = new GameObject("BorderLine", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = size;
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }
    }
}
