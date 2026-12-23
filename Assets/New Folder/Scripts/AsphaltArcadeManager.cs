using System.Collections.Generic;
using UnityEngine;

public class AsphaltArcadeManager : MonoBehaviour
{
    public static AsphaltArcadeManager Instance { get; private set; }

    private PlayerCarController player;
    private CameraFollow cameraFollow;
    private RivalCarAI[] rivals;

    // Telemetry & Stunt Score stats for HUD & Scoreboard
    public int TotalStuntScore { get; private set; }
    public int KnockdownCount { get; private set; }
    public int BarrelRollCount { get; private set; }
    public int Spin360Count { get; private set; }
    public int NearMissCount { get; private set; }
    public int BottlesCollected { get; private set; }
    public int CurrentGear { get; private set; } = 1;

    private string activePopupText = "";
    private float activePopupTimer;
    public string ActiveStuntPopup => activePopupTimer > 0f ? activePopupText : "";

    // Collectible Nitro Bottles
    private class NitroBottleItem
    {
        public Transform root;
        public Vector3 basePosition;
        public bool isHyperGold;
        public bool collected;
        public float respawnTimer;
    }

    // Side-Lane Asphalt Stunt Ramps
    private class StuntRampItem
    {
        public Vector3 position;
        public bool isBarrelRollRamp;
        public float cooldown;
    }

    // Moving Abuja Traffic Cars for Near-Miss Combos across the Grand Loop
    private class TrafficCarItem
    {
        public Transform root;
        public int waypointIndex;
        public float lateralOffset;
        public float speed;
        public float nearMissCooldown;
    }

    // Explosion Sparks for Knockdowns
    private class SparkParticle
    {
        public Transform transform;
        public Vector3 velocity;
        public float life;
    }

    private readonly List<NitroBottleItem> nitroBottles = new List<NitroBottleItem>();
    private readonly List<StuntRampItem> stuntRamps = new List<StuntRampItem>();
    private readonly List<TrafficCarItem> trafficCars = new List<TrafficCarItem>();
    private readonly List<SparkParticle> activeSparks = new List<SparkParticle>();

    private GameObject worldPropsRoot;
    private float[] rivalKnockdownCooldowns = new float[5];
    private float slowMoTimer;
    private bool wasSpinning360;
    private bool wasShockwave;

    // Multi-Layer Studio Car Audio Sources & Clips
    private AudioSource engineLowSource;
    private AudioSource engineMidSource;
    private AudioSource engineHighSource;
    private AudioSource nitroLoopSource;
    private AudioSource windLoopSource;
    private AudioSource tireScreechSource;
    private AudioSource sfxAudioSource;
    private AudioClip engineLowClip;
    private AudioClip engineMidClip;
    private AudioClip engineHighClip;
    private AudioClip nitroLoopClip;
    private AudioClip windLoopClip;
    private AudioClip tireScreechClip;
    private AudioClip gearShiftPopClip;
    private AudioClip wallImpactClip;
    private AudioClip checkpointChimeClip;
    private AudioClip bottlePickupClip;
    private AudioClip shockwaveBoomClip;
    private AudioClip knockdownCrunchClip;
    private AudioClip rampLaunchClip;
    private AudioClip nearMissChimeClip;
    private float smoothedRpm;
    private int prevGear = 1;
    private float shiftPopCooldown;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        SetupProceduralAudio();
        EnsureWorldArcadeObjects();
    }

    public void ResetStatsAndObjects()
    {
        TotalStuntScore = 0;
        KnockdownCount = 0;
        BarrelRollCount = 0;
        Spin360Count = 0;
        NearMissCount = 0;
        BottlesCollected = 0;
        activePopupText = "";
        activePopupTimer = 0f;
        slowMoTimer = 0f;
        Time.timeScale = 1f;

        for (int i = 0; i < nitroBottles.Count; i++)
        {
            nitroBottles[i].collected = false;
            nitroBottles[i].respawnTimer = 0f;
            if (nitroBottles[i].root != null)
                nitroBottles[i].root.gameObject.SetActive(true);
        }
    }

    void Update()
    {
        if (player == null)
            player = Object.FindFirstObjectByType<PlayerCarController>();
        if (cameraFollow == null)
            cameraFollow = Object.FindFirstObjectByType<CameraFollow>();
        if (rivals == null || rivals.Length == 0)
            rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);

        EnsureWorldArcadeObjects();

        if (activePopupTimer > 0f)
            activePopupTimer -= Time.unscaledDeltaTime;

        // Restore Time.timeScale smoothly after a Knockdown slow-mo pulse
        if (slowMoTimer > 0f)
        {
            slowMoTimer -= Time.unscaledDeltaTime;
            if (slowMoTimer <= 0f)
                Time.timeScale = 1f;
        }
        else if (Time.timeScale < 0.99f)
        {
            Time.timeScale = Mathf.MoveTowards(Time.timeScale, 1f, Time.unscaledDeltaTime * 3.5f);
        }

        if (player != null)
        {
            // Detect newly triggered 360 Spin
            if (player.IsSpinning360 && !wasSpinning360)
            {
                Spin360Count++;
                TotalStuntScore += 250;
                TriggerStuntPopup("<color=#00e5ff>🌪️ 360° SPIN ATTACK!</color>  <color=#ffd700>+250 PTS (+25% NITRO)</color>", 1.8f);
                PlaySfx(nearMissChimeClip, 0.7f);
            }
            wasSpinning360 = player.IsSpinning360;

            // Detect newly triggered Purple Shockwave
            if (player.IsShockwaveActive && !wasShockwave)
            {
                TotalStuntScore += 300;
                TriggerStuntPopup("<color=#ea80fc>⚡ PURPLE SHOCKWAVE NITRO!</color>  <color=#ffd700>+300 PTS (MAX OVERDRIVE)</color>", 2.1f);
                PlaySfx(shockwaveBoomClip, 0.95f);
                if (cameraFollow != null)
                    cameraFollow.TriggerImpactShake(0.18f, 0.35f);
            }
            wasShockwave = player.IsShockwaveActive;
        }

        UpdateNitroBottles();
        UpdateStuntRamps();
        UpdateTrafficAndNearMisses();
        UpdateRivalKnockdowns();
        UpdateSparkParticles();
        UpdateProceduralAudio();
    }

    public void ShowArcadePopup(string message, float duration = 2.0f)
    {
        TriggerStuntPopup(message, duration);
    }

    void TriggerStuntPopup(string message, float duration = 2.0f)
    {
        activePopupText = message;
        activePopupTimer = duration;
    }

    public void EnsureWorldArcadeObjects()
    {
        if (worldPropsRoot != null && nitroBottles.Count > 0)
            return;

        GameObject existing = GameObject.Find("AsphaltArcadeProps_Runtime");
        if (existing != null)
            Destroy(existing);

        worldPropsRoot = new GameObject("AsphaltArcadeProps_Runtime");
        nitroBottles.Clear();
        stuntRamps.Clear();
        trafficCars.Clear();

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        Material blueNitroMat = CreateEmissiveMat(litShader, new Color(0.05f, 0.75f, 1f), new Color(0.1f, 1.8f, 3.0f));
        Material goldNitroMat = CreateEmissiveMat(litShader, new Color(1f, 0.82f, 0.1f), new Color(2.5f, 1.7f, 0.1f));
        Material cyanRampMat = CreateEmissiveMat(litShader, new Color(0.04f, 0.55f, 0.75f), new Color(0.1f, 1.3f, 2.0f));
        Material purpleRollRampMat = CreateEmissiveMat(litShader, new Color(0.68f, 0.12f, 0.88f), new Color(1.8f, 0.2f, 2.4f));
        Material rampDeckMat = CreateEmissiveMat(litShader, new Color(0.14f, 0.16f, 0.20f), new Color(0.05f, 0.1f, 0.15f));

        Vector3[] wps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM);
        int wpCount = wps.Length;
        int ringCount = (wpCount > 1 && (wps[wpCount - 1] - wps[0]).sqrMagnitude < 0.01f) ? wpCount - 1 : wpCount;

        // 1. Spawn Collectible Nitro Bottles spaced along the real curved highway
        float bottleSpacing = wpCount > 600 ? 350f : 200f;
        float[] laneOffsets = { -3.8f, 0f, 3.8f, -2.2f, 2.2f };
        float accumDist = 0f;
        float nextBottleDist = 110f;
        int bottleIndex = 0;
        for (int i = 0; i < wpCount - 1; i++)
        {
            Vector3 a = wps[i];
            Vector3 b = wps[i + 1];
            Vector3 delta = b - a;
            delta.y = 0f;
            float segLen = delta.magnitude;
            if (segLen < 0.1f) continue;
            Vector3 fwd = delta / segLen;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

            while (accumDist + segLen >= nextBottleDist)
            {
                float t = (nextBottleDist - accumDist) / segLen;
                Vector3 p = Vector3.Lerp(a, b, t);
                float lat = laneOffsets[bottleIndex % laneOffsets.Length];
                Vector3 bottleXZ = p + right * lat;
                float roadY = RaceWorldBuilder.GetRoadSurfaceY(bottleXZ.x, bottleXZ.z, 0f);
                bool isGold = (bottleIndex % 4 == 3);
                Vector3 bottlePos = new Vector3(bottleXZ.x, roadY, bottleXZ.z) + Vector3.up * 0.85f;
                CreateNitroBottle(bottlePos, isGold, isGold ? goldNitroMat : blueNitroMat);
                bottleIndex++;
                nextBottleDist += bottleSpacing;
            }
            accumDist += segLen;
        }

        // 2. Spawn Asphalt Stunt Ramps evenly across the loop
        int rampCount = wpCount > 600 ? 20 : (wpCount > 150 ? 14 : 8);
        for (int r = 0; r < rampCount; r++)
        {
            int idx = ((r * ringCount) / rampCount + 3) % Mathf.Max(1, ringCount);
            if (idx < wpCount - 1)
            {
                Vector3 a = wps[idx];
                Vector3 b = wps[(idx + 1) % wpCount];
                Vector3 fwd = (b - a);
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float lat = (r % 2 == 0) ? -4.8f : 4.8f;
                Vector3 mid = Vector3.Lerp(a, b, 0.5f);
                Vector3 rampXZ = mid + right * lat;
                float roadY = RaceWorldBuilder.GetRoadSurfaceY(rampXZ.x, rampXZ.z, 0f);
                Vector3 rampPos = new Vector3(rampXZ.x, roadY, rampXZ.z);
                Quaternion rampRot = Quaternion.LookRotation(fwd, Vector3.up);
                bool isBarrelRoll = (r % 2 == 1);
                CreateStuntRamp(rampPos, rampRot, isBarrelRoll, rampDeckMat, isBarrelRoll ? purpleRollRampMat : cyanRampMat);
                CreateNitroBottle(rampPos + fwd * 4.5f + Vector3.up * 2.6f, true, goldNitroMat);
            }
        }

        // 3. Spawn Moving Abuja Traffic Cars across the entire highway loop
        Material taxiGreenMat = CreateEmissiveMat(litShader, new Color(0.02f, 0.58f, 0.28f), Color.black);
        Material taxiWhiteMat = CreateEmissiveMat(litShader, new Color(0.92f, 0.94f, 0.95f), Color.black);
        Material busYellowMat = CreateEmissiveMat(litShader, new Color(0.95f, 0.72f, 0.08f), Color.black);
        Material tailRedMat = CreateEmissiveMat(litShader, new Color(1f, 0.1f, 0.1f), new Color(1.8f, 0.1f, 0.1f));

        float[] lateralOffsets = { -3.6f, 3.6f, -2.4f, 2.4f };
        int trafficCount = wpCount > 600 ? 36 : (wpCount > 150 ? 30 : 18);
        for (int i = 0; i < trafficCount; i++)
        {
            int startWp = ((i * ringCount) / trafficCount + 2) % Mathf.Max(1, ringCount);
            float lat = lateralOffsets[i % lateralOffsets.Length];
            bool isYellowBus = (i % 3 == 2);
            CreateTrafficCar(startWp, lat, isYellowBus, taxiGreenMat, taxiWhiteMat, busYellowMat, tailRedMat);
        }
    }

    void CreateNitroBottle(Vector3 pos, bool isGold, Material mat)
    {
        GameObject root = new GameObject(isGold ? "HyperNitroBottle" : "BlueNitroBottle");
        root.transform.SetParent(worldPropsRoot.transform, false);
        root.transform.position = pos;

        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        RemoveCollider(cylinder);
        cylinder.transform.SetParent(root.transform, false);
        cylinder.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
        cylinder.GetComponent<Renderer>().material = mat;

        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        RemoveCollider(cap);
        cap.transform.SetParent(root.transform, false);
        cap.transform.localPosition = new Vector3(0f, 0.52f, 0f);
        cap.transform.localScale = new Vector3(0.48f, 0.48f, 0.48f);
        cap.GetComponent<Renderer>().material = mat;

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveCollider(ring);
        ring.transform.SetParent(root.transform, false);
        ring.transform.localScale = new Vector3(0.85f, 0.10f, 0.85f);
        ring.GetComponent<Renderer>().material = mat;

        nitroBottles.Add(new NitroBottleItem
        {
            root = root.transform,
            basePosition = pos,
            isHyperGold = isGold,
            collected = false,
            respawnTimer = 0f
        });
    }

    void CreateStuntRamp(Vector3 pos, Quaternion rot, bool isBarrelRoll, Material deckMat, Material neonMat)
    {
        GameObject rampRoot = new GameObject(isBarrelRoll ? "AsphaltBarrelRollRamp" : "AsphaltJumpRamp");
        rampRoot.transform.SetParent(worldPropsRoot.transform, false);
        rampRoot.transform.position = pos;
        rampRoot.transform.rotation = rot;

        // Sloped wedge deck (visual only — launch is velocity-assisted so it can NEVER snag or trip the car)
        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveCollider(deck);
        deck.transform.SetParent(rampRoot.transform, false);
        deck.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        deck.transform.localRotation = Quaternion.Euler(-14f, 0f, isBarrelRoll ? (pos.x < 0f ? -16f : 16f) : 0f);
        deck.transform.localScale = new Vector3(3.2f, 0.25f, 9.0f);
        deck.GetComponent<Renderer>().material = deckMat;

        // Glowing neon side rails
        GameObject railL = GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveCollider(railL);
        railL.transform.SetParent(deck.transform, false);
        railL.transform.localPosition = new Vector3(-0.48f, 0.6f, 0f);
        railL.transform.localScale = new Vector3(0.06f, 0.8f, 1.0f);
        railL.GetComponent<Renderer>().material = neonMat;

        GameObject railR = GameObject.CreatePrimitive(PrimitiveType.Cube);
        RemoveCollider(railR);
        railR.transform.SetParent(deck.transform, false);
        railR.transform.localPosition = new Vector3(0.48f, 0.6f, 0f);
        railR.transform.localScale = new Vector3(0.06f, 0.8f, 1.0f);
        railR.GetComponent<Renderer>().material = neonMat;

        stuntRamps.Add(new StuntRampItem
        {
            position = pos,
            isBarrelRollRamp = isBarrelRoll,
            cooldown = 0f
        });
    }

    void CreateTrafficCar(int startWpIdx, float lateralOffset, bool isBus, Material greenMat, Material whiteMat, Material busMat, Material tailMat)
    {
        GameObject root = new GameObject(isBus ? "AbujaCityBus" : "AbujaGreenWhiteTaxi");
        root.transform.SetParent(worldPropsRoot.transform, false);

        Vector3[] wps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM);
        int wpCount = (wps.Length > 1 && (wps[wps.Length - 1] - wps[0]).sqrMagnitude < 0.01f) ? wps.Length - 1 : wps.Length;
        wpCount = Mathf.Max(1, wpCount);
        Vector3 wp = wps[startWpIdx % wpCount];
        int nextWp = (startWpIdx + 1) % wpCount;
        Vector3 forward = wps[nextWp] - wp;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        else forward.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 spawnPos = wp + side * lateralOffset;
        spawnPos.y = RaceWorldBuilder.GetRoadSurfaceY(spawnPos.x, spawnPos.z, 0f) + 0.67f;
        root.transform.position = spawnPos;
        if (forward.sqrMagnitude > 0.01f)
            root.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        GameObject customTraffic;
        if (!AbujaAssetRegistry.TryInstantiateModel("TrafficCar", root.transform, Vector3.zero, Quaternion.identity, Vector3.one, out customTraffic))
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material glassMat = new Material(s) { color = new Color(0.06f, 0.11f, 0.18f) };
            if (glassMat.HasProperty("_Smoothness")) glassMat.SetFloat("_Smoothness", 0.94f);
            if (glassMat.HasProperty("_Metallic")) glassMat.SetFloat("_Metallic", 0.72f);
            Material wheelMat = new Material(s) { color = new Color(0.10f, 0.10f, 0.12f) };
            if (wheelMat.HasProperty("_Smoothness")) wheelMat.SetFloat("_Smoothness", 0.25f);
            Material headGlow = CreateEmissiveMat(s, new Color(0.95f, 0.97f, 1f), new Color(2.4f, 2.5f, 2.8f));

            Material bodyMat = isBus ? busMat : greenMat;
            if (bodyMat.HasProperty("_Smoothness")) bodyMat.SetFloat("_Smoothness", 0.85f);

            // Lower sculpted chassis
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            RemoveCollider(body);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            body.transform.localScale = isBus ? new Vector3(1.88f, 1.10f, 4.9f) : new Vector3(1.62f, 0.54f, 3.65f);
            body.GetComponent<Renderer>().material = bodyMat;

            // Upper greenhouse / roof
            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            RemoveCollider(roof);
            roof.transform.SetParent(root.transform, false);
            roof.transform.localPosition = isBus ? new Vector3(0f, 0.72f, 0f) : new Vector3(0f, 0.42f, -0.18f);
            roof.transform.localScale = isBus ? new Vector3(1.78f, 0.56f, 4.65f) : new Vector3(1.36f, 0.44f, 1.85f);
            roof.GetComponent<Renderer>().material = isBus ? whiteMat : glassMat;

            if (!isBus)
            {
                // White Abuja taxi roof cap
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                RemoveCollider(cap);
                cap.transform.SetParent(root.transform, false);
                cap.transform.localPosition = new Vector3(0f, 0.65f, -0.22f);
                cap.transform.localScale = new Vector3(1.28f, 0.08f, 1.48f);
                cap.GetComponent<Renderer>().material = whiteMat;
            }

            // 4 Wheels
            float wx = isBus ? 0.90f : 0.78f;
            float wz = isBus ? 1.55f : 1.18f;
            float wy = isBus ? -0.52f : -0.28f;
            Vector3[] wPos = { new Vector3(-wx, wy, wz), new Vector3(wx, wy, wz), new Vector3(-wx, wy, -wz), new Vector3(wx, wy, -wz) };
            for (int w = 0; w < 4; w++)
            {
                GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                RemoveCollider(wheel);
                wheel.transform.SetParent(root.transform, false);
                wheel.transform.localPosition = wPos[w];
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = isBus ? new Vector3(0.68f, 0.16f, 0.68f) : new Vector3(0.56f, 0.14f, 0.56f);
                wheel.GetComponent<Renderer>().material = wheelMat;
            }

            // Glowing front headlights & rear taillight bar
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            RemoveCollider(head);
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.02f, isBus ? 2.46f : 1.84f);
            head.transform.localScale = new Vector3(isBus ? 1.55f : 1.32f, 0.14f, 0.06f);
            head.GetComponent<Renderer>().material = headGlow;

            GameObject tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            RemoveCollider(tail);
            tail.transform.SetParent(root.transform, false);
            tail.transform.localPosition = new Vector3(0f, 0.06f, isBus ? -2.46f : -1.84f);
            tail.transform.localScale = new Vector3(isBus ? 1.55f : 1.32f, 0.16f, 0.06f);
            tail.GetComponent<Renderer>().material = tailMat;
        }

        trafficCars.Add(new TrafficCarItem
        {
            root = root.transform,
            waypointIndex = startWpIdx,
            lateralOffset = lateralOffset,
            speed = isBus ? 19f : 24f,
            nearMissCooldown = 0f
        });
    }

    void RemoveCollider(GameObject go)
    {
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Destroy(col);
        }
    }

    void UpdateNitroBottles()
    {
        if (player == null)
            return;

        Vector3 pPos = player.transform.position;
        float time = Time.time;

        for (int i = 0; i < nitroBottles.Count; i++)
        {
            NitroBottleItem b = nitroBottles[i];
            if (b.root == null)
                continue;

            if (b.collected)
            {
                b.respawnTimer -= Time.deltaTime;
                if (b.respawnTimer <= 0f)
                {
                    b.collected = false;
                    b.root.gameObject.SetActive(true);
                }
                continue;
            }

            // Spin and bob animation
            b.root.position = b.basePosition + new Vector3(0f, Mathf.Sin(time * 3.5f + i) * 0.15f, 0f);
            b.root.rotation = Quaternion.Euler(0f, time * 140f + i * 25f, 15f);

            // Proximity collection (generous 2.6m radius)
            float dx = Mathf.Abs(pPos.x - b.basePosition.x);
            float dz = Mathf.Abs(pPos.z - b.basePosition.z);
            float dy = Mathf.Abs(pPos.y - b.basePosition.y);

            if (dx < 2.3f && dz < 2.8f && dy < 2.5f)
            {
                b.collected = true;
                b.respawnTimer = 12f;
                b.root.gameObject.SetActive(false);
                BottlesCollected++;

                if (b.isHyperGold)
                {
                    player.AddNitro(player.nitroCapacity * 0.75f);
                    TotalStuntScore += 350;
                    TriggerStuntPopup("<color=#ffd700>🟡 HYPER NITRO BOTTLE!</color>  <color=#00e676>+75% NITRO (+350 PTS)</color>", 1.6f);
                }
                else
                {
                    player.AddNitro(player.nitroCapacity * 0.38f);
                    TotalStuntScore += 150;
                    TriggerStuntPopup("<color=#00e5ff>🔵 NITRO BOTTLE!</color>  <color=#00e676>+38% NITRO (+150 PTS)</color>", 1.5f);
                }

                PlaySfx(bottlePickupClip, 0.8f);
            }
        }
    }

    void UpdateStuntRamps()
    {
        if (player == null)
            return;

        Vector3 pPos = player.transform.position;

        for (int i = 0; i < stuntRamps.Count; i++)
        {
            StuntRampItem r = stuntRamps[i];
            if (r.cooldown > 0f)
            {
                r.cooldown -= Time.deltaTime;
                continue;
            }

            float planarDist = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(r.position.x, r.position.z));
            float dy = Mathf.Abs(pPos.y - (r.position.y + 0.75f));

            if (planarDist < 3.4f && dy < 2.2f && player.ForwardSpeed > 12f)
            {
                r.cooldown = 3.0f;
                player.LaunchFromRamp(r.isBarrelRollRamp ? 14.8f : 12.8f, r.isBarrelRollRamp);
                PlaySfx(rampLaunchClip, 0.9f);

                if (r.isBarrelRollRamp)
                {
                    BarrelRollCount++;
                    TotalStuntScore += 600;
                    player.FillNitroFull();
                    TriggerStuntPopup("<color=#ea80fc>🚀 MID-AIR BARREL ROLL!</color>  <color=#ffd700>+600 PTS + FULL NITRO!</color>", 2.3f);

                    if (VoiceCommsManager.Instance != null)
                    {
                        VoiceCommsManager.Instance.TriggerCallout(
                            "OVERWATCH",
                            "[HQ] ABUJA CONTROL",
                            "Unbelievable! Racer 1 just pulled a full 360° Barrel Roll over Abuja Central Area!",
                            new Color(0.9f, 0.3f, 1f),
                            3.5f
                        );
                    }
                }
                else
                {
                    TotalStuntScore += 350;
                    TriggerStuntPopup("<color=#00e5ff>✈️ ASPHALT AIR TIME JUMP!</color>  <color=#ffd700>+350 PTS (+35% NITRO)</color>", 2.0f);
                }
            }
        }
    }

    void UpdateTrafficAndNearMisses()
    {
        if (player == null)
            return;

        Vector3 pPos = player.transform.position;
        float pSpeedKmh = player.SpeedKmh;
        Vector3[] wps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM);
        int wpCount = wps != null ? ((wps.Length > 1 && (wps[wps.Length - 1] - wps[0]).sqrMagnitude < 0.01f) ? wps.Length - 1 : wps.Length) : 0;
        if (wps == null || wpCount < 2)
            return;

        for (int i = 0; i < trafficCars.Count; i++)
        {
            TrafficCarItem tc = trafficCars[i];
            if (tc.root == null)
                continue;

            if (tc.nearMissCooldown > 0f)
                tc.nearMissCooldown -= Time.deltaTime;

            tc.waypointIndex = ((tc.waypointIndex % wpCount) + wpCount) % wpCount;
            Vector3 targetWp = wps[tc.waypointIndex];
            int nextWpIdx = (tc.waypointIndex + 1) % wpCount;
            Vector3 segDir = wps[nextWpIdx] - targetWp;
            segDir.y = 0f;
            if (segDir.sqrMagnitude < 0.001f) segDir = Vector3.forward;
            else segDir.Normalize();
            Vector3 lateral = Vector3.Cross(Vector3.up, segDir).normalized * tc.lateralOffset;
            Vector3 dest = targetWp + lateral;
            dest.y = targetWp.y;

            Vector3 toDest = dest - tc.root.position;
            toDest.y = 0f;

            if (toDest.magnitude < 12.0f)
            {
                tc.waypointIndex = nextWpIdx;
            }

            if (toDest.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toDest.normalized, Vector3.up);
                tc.root.rotation = Quaternion.Slerp(tc.root.rotation, targetRot, 4.5f * Time.deltaTime);
                tc.root.position += tc.root.forward * (tc.speed * Time.deltaTime);
                float curRoadY = RaceWorldBuilder.GetRoadSurfaceY(tc.root.position.x, tc.root.position.z, 0f) + 0.67f;
                float curY = Mathf.MoveTowards(tc.root.position.y, curRoadY, 16.0f * Time.deltaTime);
                tc.root.position = new Vector3(tc.root.position.x, curY, tc.root.position.z);
            }

            float dist = Vector3.Distance(pPos, tc.root.position);

            if (tc.nearMissCooldown <= 0f && pSpeedKmh > 75f)
            {
                if (dist < 2.6f && (player.IsNitroActive || player.IsShockwaveActive || player.IsSpinning360))
                {
                    // Traffic Knockdown / Smash!
                    tc.nearMissCooldown = 4.0f;
                    NearMissCount++;
                    TotalStuntScore += 250;
                    player.AddNitro(player.nitroCapacity * 0.30f);
                    SpawnKnockdownSparks(tc.root.position + Vector3.up * 0.8f);
                    PlaySfx(knockdownCrunchClip, 0.75f);
                    TriggerStuntPopup("<color=#ff9100>💥 TRAFFIC SMASH BONUS!</color>  <color=#ffd700>+250 PTS (+30% NITRO)</color>", 1.7f);

                    // Advance traffic forward to clear
                    tc.waypointIndex = (tc.waypointIndex + 3) % wpCount;
                    Vector3 respawnPos = wps[tc.waypointIndex] + lateral;
                    respawnPos.y = RaceWorldBuilder.GetRoadSurfaceY(respawnPos.x, respawnPos.z, 0f) + 0.67f;
                    tc.root.position = respawnPos;
                }
                else if (dist >= 1.8f && dist < 5.0f)
                {
                    // High-Speed Near Miss!
                    tc.nearMissCooldown = 3.0f;
                    NearMissCount++;
                    TotalStuntScore += 200;
                    player.AddNitro(player.nitroCapacity * 0.22f);
                    PlaySfx(nearMissChimeClip, 0.75f);
                    TriggerStuntPopup("<color=#00e676>⚡ HIGH-SPEED NEAR MISS!</color>  <color=#ffd700>+200 PTS (+22% NITRO)</color>", 1.6f);
                }
            }
        }
    }

    void UpdateRivalKnockdowns()
    {
        if (player == null || rivals == null)
            return;

        Vector3 pPos = player.transform.position;
        bool canKnockdown = player.IsShockwaveActive || player.IsNitroActive || player.IsSpinning360 || player.IsAirborne || player.SpeedKmh > 165f;

        for (int i = 0; i < rivals.Length && i < rivalKnockdownCooldowns.Length; i++)
        {
            if (rivalKnockdownCooldowns[i] > 0f)
            {
                rivalKnockdownCooldowns[i] -= Time.unscaledDeltaTime;
                continue;
            }

            RivalCarAI rival = rivals[i];
            if (rival == null)
                continue;

            Vector3 rPos = rival.transform.position;
            float dx = Mathf.Abs(pPos.x - rPos.x);
            float dz = Mathf.Abs(pPos.z - rPos.z);

            if (canKnockdown && dx < 3.4f && dz < 4.2f && pPos.z > 12f)
            {
                rivalKnockdownCooldowns[i] = 5.5f;
                KnockdownCount++;
                TotalStuntScore += 500;
                player.FillNitroFull();

                // Spawn explosion sparks at the rival's position
                SpawnKnockdownSparks(rPos + Vector3.up * 0.9f);

                // Set rival back 38m so the knockdown gives a real race advantage
                Vector3 knockedPos = rPos;
                knockedPos.z = Mathf.Max(5f, pPos.z - 38f);
                rival.transform.position = knockedPos;

                // Brief Asphalt slow-motion impact pulse + camera shake + post-processing punch
                Time.timeScale = 0.45f;
                slowMoTimer = 0.24f;
                if (cameraFollow != null)
                {
                    cameraFollow.TriggerImpactShake(0.28f, 0.45f);
                    cameraFollow.TriggerKnockdownCamera(0.6f);
                }
                if (AsphaltPostProcessManager.Instance != null)
                    AsphaltPostProcessManager.Instance.PulseImpact(0.7f);

                PlaySfx(knockdownCrunchClip, 1.0f);
                PlaySfx(shockwaveBoomClip, 0.85f);

                string rivalCallsign = (i == 0) ? "[ABJ] EAGLE-1" : "[ASO] APEX-ACTUAL";
                TriggerStuntPopup($"<color=#ff1744>💥 ASPHALT KNOCKDOWN! ({rivalCallsign} WRECKED)</color>\n<color=#ffd700>+500 PTS  •  100% FULL NITRO REFILL!</color>", 2.5f);

                if (VoiceCommsManager.Instance != null)
                {
                    VoiceCommsManager.Instance.TriggerCallout(
                        i == 0 ? "RIVAL_1" : "RIVAL_2",
                        $"{rivalCallsign} (WRECKED!)",
                        "Mayday! Player 1 just slammed me into a Knockdown! Rebooting systems — I owe you one!",
                        new Color(1f, 0.35f, 0.35f),
                        4.0f
                    );
                }
            }
        }
    }

    public void SpawnKnockdownSparks(Vector3 center)
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null)
            litShader = Shader.Find("Standard");

        Material sparkMat = CreateEmissiveMat(litShader, new Color(1f, 0.65f, 0.1f), new Color(3.0f, 1.4f, 0.2f));

        for (int i = 0; i < 16; i++)
        {
            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            RemoveCollider(spark);
            spark.name = "KnockdownSpark";
            spark.transform.position = center + Random.insideUnitSphere * 0.6f;
            spark.transform.localScale = new Vector3(0.22f, 0.22f, 0.45f);
            spark.GetComponent<Renderer>().material = sparkMat;

            Vector3 vel = new Vector3(
                Random.Range(-12f, 12f),
                Random.Range(5f, 14f),
                Random.Range(-6f, 18f)
            );

            activeSparks.Add(new SparkParticle
            {
                transform = spark.transform,
                velocity = vel,
                life = 0.85f
            });
        }
    }

    void UpdateSparkParticles()
    {
        for (int i = activeSparks.Count - 1; i >= 0; i--)
        {
            SparkParticle sp = activeSparks[i];
            if (sp.transform == null)
            {
                activeSparks.RemoveAt(i);
                continue;
            }

            sp.life -= Time.unscaledDeltaTime;
            if (sp.life <= 0f)
            {
                Destroy(sp.transform.gameObject);
                activeSparks.RemoveAt(i);
                continue;
            }

            sp.velocity.y -= 24f * Time.unscaledDeltaTime;
            sp.transform.position += sp.velocity * Time.unscaledDeltaTime;
            sp.transform.Rotate(360f * Time.unscaledDeltaTime, 240f * Time.unscaledDeltaTime, 0f);
            sp.transform.localScale = Vector3.one * Mathf.Clamp01(sp.life) * 0.28f;
        }
    }

    void SetupProceduralAudio()
    {
        engineLowSource = CreateLoopSource(0.20f);
        engineMidSource = CreateLoopSource(0.0f);
        engineHighSource = CreateLoopSource(0.0f);
        nitroLoopSource = CreateLoopSource(0.0f);
        windLoopSource = CreateLoopSource(0.0f);
        tireScreechSource = CreateLoopSource(0.0f);

        sfxAudioSource = gameObject.AddComponent<AudioSource>();
        sfxAudioSource.loop = false;
        sfxAudioSource.spatialBlend = 0f;
        sfxAudioSource.volume = 0.80f;

        // Load pre-baked studio 44.1 kHz WAV clips from Resources/Audio/SFX
        engineLowClip = Resources.Load<AudioClip>("Audio/SFX/engine_low");
        engineMidClip = Resources.Load<AudioClip>("Audio/SFX/engine_mid");
        engineHighClip = Resources.Load<AudioClip>("Audio/SFX/engine_high");
        nitroLoopClip = Resources.Load<AudioClip>("Audio/SFX/nitro_loop");
        windLoopClip = Resources.Load<AudioClip>("Audio/SFX/wind_rush");
        tireScreechClip = Resources.Load<AudioClip>("Audio/SFX/tire_screech");
        gearShiftPopClip = Resources.Load<AudioClip>("Audio/SFX/gear_shift_pop");
        wallImpactClip = Resources.Load<AudioClip>("Audio/SFX/wall_impact");
        checkpointChimeClip = Resources.Load<AudioClip>("Audio/SFX/checkpoint_chime");
        bottlePickupClip = Resources.Load<AudioClip>("Audio/SFX/bottle_pickup");
        shockwaveBoomClip = Resources.Load<AudioClip>("Audio/SFX/shockwave_boom");
        knockdownCrunchClip = Resources.Load<AudioClip>("Audio/SFX/wall_impact");
        rampLaunchClip = Resources.Load<AudioClip>("Audio/SFX/ramp_launch");
        nearMissChimeClip = Resources.Load<AudioClip>("Audio/SFX/near_miss");

        // Procedural fallback if any WAV resource is missing
        int sr = 22050;
        if (engineLowClip == null)
        {
            int engSamples = sr;
            engineLowClip = AudioClip.Create("AsphaltV10EngineLow", engSamples, 1, sr, false);
            float[] engData = new float[engSamples];
            for (int i = 0; i < engSamples; i++)
            {
                float t = (float)i / sr;
                float f0 = 88f;
                float w =
                    Mathf.Sin(2f * Mathf.PI * f0 * t) * 0.45f +
                    Mathf.Sin(2f * Mathf.PI * f0 * 2f * t) * 0.30f +
                    Mathf.Sin(2f * Mathf.PI * f0 * 2.5f * t) * 0.18f +
                    Mathf.Sin(2f * Mathf.PI * f0 * 4f * t) * 0.12f;
                engData[i] = Mathf.Clamp(w * 0.55f, -0.8f, 0.8f);
            }
            engineLowClip.SetData(engData, 0);
        }
        if (engineMidClip == null) engineMidClip = engineLowClip;
        if (engineHighClip == null) engineHighClip = engineLowClip;

        if (tireScreechClip == null)
        {
            int tireSamples = sr;
            tireScreechClip = AudioClip.Create("TireScreech", tireSamples, 1, sr, false);
            float[] tireData = new float[tireSamples];
            for (int i = 0; i < tireSamples; i++)
            {
                float t = (float)i / sr;
                float squeal = Mathf.Sin(2f * Mathf.PI * (1480f + 120f * Mathf.Sin(t * 28f)) * t) * 0.35f;
                float friction = Random.Range(-0.22f, 0.22f);
                tireData[i] = (squeal + friction) * 0.45f;
            }
            tireScreechClip.SetData(tireData, 0);
        }

        if (bottlePickupClip == null)
        {
            int pickSamples = sr / 4;
            bottlePickupClip = AudioClip.Create("BottlePickup", pickSamples, 1, sr, false);
            float[] pickData = new float[pickSamples];
            for (int i = 0; i < pickSamples; i++)
            {
                float t = (float)i / sr;
                float freq = i < pickSamples / 2 ? 880f : 1320f;
                float env = 1f - ((float)i / pickSamples);
                pickData[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
            }
            bottlePickupClip.SetData(pickData, 0);
        }

        if (shockwaveBoomClip == null)
        {
            int swSamples = sr / 2;
            shockwaveBoomClip = AudioClip.Create("ShockwaveBoom", swSamples, 1, sr, false);
            float[] swData = new float[swSamples];
            for (int i = 0; i < swSamples; i++)
            {
                float t = (float)i / sr;
                float env = 1f - ((float)i / swSamples);
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 48f, (float)i / swSamples) * t) * 0.65f;
                swData[i] = sub * env;
            }
            shockwaveBoomClip.SetData(swData, 0);
        }

        if (knockdownCrunchClip == null)
        {
            knockdownCrunchClip = shockwaveBoomClip;
        }
        if (wallImpactClip == null)
        {
            wallImpactClip = knockdownCrunchClip;
        }
        if (checkpointChimeClip == null)
        {
            checkpointChimeClip = bottlePickupClip;
        }
        if (rampLaunchClip == null)
        {
            rampLaunchClip = bottlePickupClip;
        }
        if (nearMissChimeClip == null)
        {
            nearMissChimeClip = bottlePickupClip;
        }

        StartLoopSource(engineLowSource, engineLowClip);
        StartLoopSource(engineMidSource, engineMidClip);
        StartLoopSource(engineHighSource, engineHighClip);
        StartLoopSource(nitroLoopSource, nitroLoopClip);
        StartLoopSource(windLoopSource, windLoopClip);
        StartLoopSource(tireScreechSource, tireScreechClip);
    }

    AudioSource CreateLoopSource(float initialVolume)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = initialVolume;
        return src;
    }

    void StartLoopSource(AudioSource src, AudioClip clip)
    {
        if (src != null && clip != null)
        {
            src.clip = clip;
            src.Play();
        }
    }

    public void PlayWallImpactSfx(float impactSpeed)
    {
        float vol = Mathf.Clamp(impactSpeed / 36f, 0.25f, 0.95f);
        PlaySfx(wallImpactClip != null ? wallImpactClip : knockdownCrunchClip, vol);
    }

    public void PlayCheckpointSfx()
    {
        PlaySfx(checkpointChimeClip, 0.70f);
    }

    void UpdateProceduralAudio()
    {
        if (player == null)
            return;

        if (shiftPopCooldown > 0f)
            shiftPopCooldown -= Time.deltaTime;

        float speedKmh = player.SpeedKmh;
        bool reversing = player.ForwardSpeed < -1.0f;

        // Calculate 6-Speed Supercar Gear & RPM
        if (reversing || speedKmh < 36f) CurrentGear = 1;
        else if (speedKmh < 76f) CurrentGear = 2;
        else if (speedKmh < 118f) CurrentGear = 3;
        else if (speedKmh < 160f) CurrentGear = 4;
        else if (speedKmh < 204f) CurrentGear = 5;
        else CurrentGear = 6;

        // Fire dual-clutch upshift exhaust pop/crackle when shifting up under speed
        if (!reversing && CurrentGear > prevGear && speedKmh > 32f && shiftPopCooldown <= 0f)
        {
            shiftPopCooldown = 0.28f;
            PlaySfx(gearShiftPopClip, player.IsNitroActive ? 0.62f : 0.44f);
        }
        prevGear = CurrentGear;

        float gearFloor = (CurrentGear - 1) * 36f;
        float gearSpan = 42f;
        float targetRpm01 = reversing
            ? Mathf.Clamp01(speedKmh / 48f) * 0.62f
            : Mathf.Clamp01((speedKmh - gearFloor) / gearSpan);
        if (player.IsNitroActive)
            targetRpm01 = Mathf.Clamp01(targetRpm01 + 0.16f);
        if (player.IsShockwaveActive)
            targetRpm01 = Mathf.Clamp01(targetRpm01 + 0.22f);

        smoothedRpm = Mathf.Lerp(smoothedRpm, targetRpm01, Time.deltaTime * 10f);

        // Gentle duck while radio voice is speaking so human voices stay crystal clear
        bool radioSpeaking = VoiceCommsManager.Instance != null && VoiceCommsManager.Instance.IsRadioSpeaking;
        float duck = radioSpeaking ? 0.78f : 1.0f;

        // Overall engine intensity rises smoothly from idle purr to full-throttle scream
        float overallGain = Mathf.Lerp(0.18f, 0.42f, Mathf.Clamp01(speedKmh / 210f)) * duck;
        if (reversing)
            overallGain = Mathf.Lerp(0.20f, 0.30f, Mathf.Clamp01(speedKmh / 50f)) * duck;

        // Equal-power crossfade across Low (idle-0.5), Mid (0.15-0.9), High (0.55-1.0)
        float lowW = Mathf.Cos(Mathf.Clamp01(smoothedRpm / 0.62f) * Mathf.PI * 0.5f);
        float midW = Mathf.Sin(Mathf.Clamp01((smoothedRpm - 0.08f) / 0.84f) * Mathf.PI);
        float highW = Mathf.Sin(Mathf.Clamp01((smoothedRpm - 0.42f) / 0.58f) * Mathf.PI * 0.5f);
        float norm = Mathf.Max(0.01f, Mathf.Sqrt(lowW * lowW + midW * midW + highW * highW));

        float nitroPitchBoost = player.IsShockwaveActive ? 0.20f : (player.IsNitroActive ? 0.10f : 0f);
        float gearPitchBias = reversing ? 0.0f : (CurrentGear - 1) * 0.045f;

        if (engineLowSource != null)
        {
            engineLowSource.volume = Mathf.Lerp(engineLowSource.volume, overallGain * (lowW / norm), Time.deltaTime * 14f);
            engineLowSource.pitch = Mathf.Lerp(engineLowSource.pitch, 0.88f + smoothedRpm * 0.62f + gearPitchBias * 0.5f + nitroPitchBoost * 0.6f, Time.deltaTime * 12f);
        }
        if (engineMidSource != null)
        {
            engineMidSource.volume = Mathf.Lerp(engineMidSource.volume, overallGain * (midW / norm) * 1.05f, Time.deltaTime * 14f);
            engineMidSource.pitch = Mathf.Lerp(engineMidSource.pitch, 0.78f + smoothedRpm * 0.72f + gearPitchBias + nitroPitchBoost * 0.8f, Time.deltaTime * 12f);
        }
        if (engineHighSource != null)
        {
            engineHighSource.volume = Mathf.Lerp(engineHighSource.volume, overallGain * (highW / norm) * 0.92f, Time.deltaTime * 14f);
            engineHighSource.pitch = Mathf.Lerp(engineHighSource.pitch, 0.80f + smoothedRpm * 0.65f + gearPitchBias + nitroPitchBoost, Time.deltaTime * 12f);
        }

        // Jet afterburner loop during Nitro / Shockwave
        if (nitroLoopSource != null)
        {
            float targetNitroVol = player.IsShockwaveActive ? 0.44f : (player.IsNitroActive ? 0.28f : 0f);
            nitroLoopSource.volume = Mathf.Lerp(nitroLoopSource.volume, targetNitroVol * duck, Time.deltaTime * 12f);
            nitroLoopSource.pitch = Mathf.Lerp(nitroLoopSource.pitch, player.IsShockwaveActive ? 1.24f : 1.0f, Time.deltaTime * 8f);
        }

        // Aerodynamic wind rush above 90 km/h
        if (windLoopSource != null)
        {
            float wind01 = Mathf.Clamp01((speedKmh - 90f) / 145f);
            windLoopSource.volume = Mathf.Lerp(windLoopSource.volume, wind01 * 0.26f * duck, Time.deltaTime * 8f);
            windLoopSource.pitch = Mathf.Lerp(windLoopSource.pitch, 0.85f + wind01 * 0.55f, Time.deltaTime * 8f);
        }

        // Realistic multi-band tire screech during drift / 360 spin
        if (tireScreechSource != null)
        {
            bool screeching = (player.IsDrifting || player.IsSpinning360) && speedKmh > 25f;
            tireScreechSource.volume = Mathf.Lerp(tireScreechSource.volume, screeching ? 0.28f * duck : 0f, Time.deltaTime * 14f);
            tireScreechSource.pitch = Mathf.Lerp(tireScreechSource.pitch, player.IsSpinning360 ? 1.15f : 0.94f + Mathf.Clamp01(speedKmh / 180f) * 0.14f, Time.deltaTime * 10f);
        }
    }

    void PlaySfx(AudioClip clip, float volume)
    {
        if (sfxAudioSource != null && clip != null)
        {
            sfxAudioSource.PlayOneShot(clip, volume);
        }
    }

    Material CreateEmissiveMat(Shader shader, Color baseCol, Color emissiveCol)
    {
        Material mat = new Material(shader);
        mat.color = baseCol;
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", baseCol);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", 0.88f);
        if (emissiveCol.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissiveCol);
        }
        return mat;
    }
}
