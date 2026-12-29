using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerCarController : MonoBehaviour
{
    [Header("Arcade Speed & Acceleration")]
    public float acceleration = 36f;
    public float reverseAcceleration = 20f;
    public float maxSpeed = 46f;
    public float nitroMaxSpeed = 62f;
    public float maxReverseSpeed = 15f;
    public float brakingStrength = 42f;
    public float coastDrag = 1.5f;
    public float downforce = 18f;

    [Header("Arcade Handling & Steering")]
    public float steeringSpeed = 56f;
    public float highSpeedSteeringMultiplier = 0.52f;
    public float steerSmoothRate = 9f;
    public float lateralGrip = 45f;
    public float steeringDeadZone = 0.15f;

    [Header("Asphalt Drift System")]
    public float driftSteeringMultiplier = 1.75f;
    public float driftLateralSlip = 14f;
    public float driftDrag = 0.8f;
    public float driftNitroRechargeRate = 1.4f;
    public float minDriftSpeed = 8f;
    public float driftExitBoostForce = 16f;

    [Header("Nitro System")]
    public float nitroAccelerationBonus = 32f;
    public float nitroCapacity = 4.5f;
    public float nitroRechargeRate = 0.5f;

    [Header("Controls")]
    public bool controlsEnabled = true;

    private float steerTurnRate = 4.8f;
    private float steerReturnRate = 28f;
    private Rigidbody rb;
    private float targetThrottle;
    private float targetSteering;
    private float smoothedSteering;
    private float currentYaw;
    private bool runtimeInitialized;
    private bool handbrake;
    private bool nitroHeld;
    private float nitroAmount;
    private bool isDrifting;
    private float driftDuration;
    private float driftExitBoostTimer;
    private float totalDriftScore;

    // Visuals & Effects
    private Transform leftExhaustFlame;
    private Transform rightExhaustFlame;
    private Light nitroLight;
    private Transform stuntVisualRoot;
    private Transform shockwaveAuraTransform;
    private Light underglowLight;
    private TrailRenderer leftWindTrail;
    private TrailRenderer rightWindTrail;
    private Material exhaustFlameMat;
    private Renderer mainChassisRenderer;
    private Renderer stripeRenderer;
    private Renderer ledTailLightBarRenderer;
    private Light headlightL;
    private Light headlightR;
    private Light tailLightSource;
    private bool headlightsEnabled = false;

    // Asphalt Shockwave, 360 Spin & Airborne Barrel Roll state (all private for 100% binary scene compatibility)
    private bool isShockwaveActive;
    private float lastShiftTapTime = -10f;
    private float lastSpaceTapTime = -10f;
    private bool isSpinning360;
    private float spin360Angle;
    private bool isJumping;
    private bool isBarrelRolling;
    private float barrelRollAngle;
    private float verticalJumpVel;
    private float airTimeDuration;
    private Collider ownCollider;
    private bool isGrounded = true;
    private int bridgeTeleportIdx = 0;

    // Touch & Mobile Control hooks (private / static to preserve binary scene serialization)
    public static bool AutoAccelerateMobile = false;
    public static bool TiltSteerEnabled = false;
    private VehicleKind currentVehicleKind = VehicleKind.Supercar;
    public VehicleKind CurrentVehicleKind => currentVehicleKind;
    private SupercarRig supercarRig;
    private float touchSteerInput;
    private float touchThrottleInput;
    private bool touchBrakeHeld;
    private bool touchDriftHeld;
    private bool touchNitroHeld;
    private Vector3 smoothedGroundNormal = Vector3.up;
    private float currentBodyPitch;
    private float currentBodyRoll;
    private float currentSuspensionBounce;
    private float prevForwardSpeed;
    private Vector3 baseStuntRootLocalPos = new Vector3(0f, -0.15f, 0f);

    public Transform CockpitCameraAnchor => supercarRig != null ? supercarRig.cockpitCameraAnchor : null;

    public float SpeedKmh => rb == null ? 0f : rb.linearVelocity.magnitude * 3.6f;
    public float ForwardSpeed => rb == null ? 0f : Vector3.Dot(rb.linearVelocity, transform.forward);
    public float SmoothedSteering => smoothedSteering;
    public float NitroPercent => nitroCapacity <= 0f ? 0f : Mathf.Clamp01(nitroAmount / nitroCapacity);
    public bool IsNitroActive => CanUseNitro();
    public bool IsShockwaveActive => isShockwaveActive && CanUseNitro();
    public bool IsDrifting => isDrifting;
    public bool IsSpinning360 => isSpinning360;
    public bool IsAirborne => isJumping || !isGrounded;
    public bool IsBarrelRolling => isBarrelRolling;
    public float AirTime => airTimeDuration;
    public float DriftScore => totalDriftScore;

    public void SetTouchInputs(float steer, float throttle, bool brake, bool drift, bool nitro)
    {
        touchSteerInput = Mathf.Clamp(steer, -1f, 1f);
        touchThrottleInput = Mathf.Clamp(throttle, -1f, 1f);
        touchBrakeHeld = brake;
        touchDriftHeld = drift;
        touchNitroHeld = nitro;
    }

    public void SetTouchSteer(float steer) => touchSteerInput = Mathf.Clamp(steer, -1f, 1f);
    public void SetTouchThrottle(float throttle) => touchThrottleInput = Mathf.Clamp(throttle, -1f, 1f);
    public void SetTouchBrake(bool brake) => touchBrakeHeld = brake;
    public void SetTouchDrift(bool drift) => touchDriftHeld = drift;
    public void SetTouchNitro(bool nitro) => touchNitroHeld = nitro;

    void Awake()
    {
        EnsureInitialized();
    }

    void OnEnable()
    {
        EnsureInitialized();
    }

    void Start()
    {
        EnsureInitialized();
    }

    public static bool IsCorridorMode => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "AbujaCorridor";

    void EnsureInitialized()
    {
        // Always ensure the V5 open-horizon 2.05km+ Abuja world is active, even after a Unity Editor Play Mode hot-reload
        if (!IsCorridorMode)
            RaceWorldBuilder.EnsureCleanWorld();
        CreateNitroVFX();

        if (runtimeInitialized && rb != null)
            return;

        runtimeInitialized = true;

        rb = GetComponent<Rigidbody>();
        rb.mass = 1200f;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 10f;
        rb.centerOfMass = new Vector3(0f, -0.45f, 0f);

        // Freeze ALL physics rotation (X, Y, and Z) so road contacts or collisions
        // can NEVER tilt, roll, or yaw-twist the car on their own
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        // Upgrade serialized scene values if they are from the old profile
        if (maxSpeed <= 25f || steeringSpeed >= 75f)
        {
            maxSpeed = 46f;
            acceleration = 36f;
            reverseAcceleration = 20f;
            maxReverseSpeed = 15f;
            brakingStrength = 42f;
            steeringSpeed = 56f;
            lateralGrip = 45f;
        }

        if (nitroAmount <= 0f)
        {
            nitroAmount = nitroCapacity;
        }

        // Straighten car immediately if it was tilted before a Play Mode script reload
        currentYaw = transform.eulerAngles.y;
        if (Mathf.Abs(Mathf.DeltaAngle(0f, currentYaw)) < 25f)
        {
            currentYaw = 0f;
        }
        Quaternion flatRotation = Quaternion.Euler(0f, currentYaw, 0f);
        transform.rotation = flatRotation;
        rb.rotation = flatRotation;
        rb.angularVelocity = Vector3.zero;

        SetupCarColliderPhysics();
        lastStuckCheckPos = transform.position;
        AbujaAtmosphereManager.EnsureInstance();
        currentTimeOfDayIndex = 1; // Hero default: Golden-hour Abuja after a light rain
        ApplyTimeOfDay(currentTimeOfDayIndex, false);
        DisableChildWheelColliders();
        CreateNitroVFX();
    }

    void Update()
    {
        if (wallImpactCooldown > 0f)
            wallImpactCooldown -= Time.deltaTime;

        EnsureInitialized();

        if (!controlsEnabled)
        {
            targetThrottle = 0f;
            targetSteering = 0f;
            smoothedSteering = 0f;
            handbrake = false;
            nitroHeld = false;
            isShockwaveActive = false;
            UpdateNitroVFX(false);
            return;
        }

        targetThrottle = ReadThrottleInput();
        targetSteering = ReadSteeringInput();

        // Fast return-to-center when releasing arrow keys, smooth progressive ramp when pressing
        float rate = Mathf.Abs(targetSteering) < 0.01f ? steerReturnRate : steerTurnRate;
        if (Mathf.Abs(targetSteering) > 0.01f && Mathf.Sign(targetSteering) != Mathf.Sign(smoothedSteering) && Mathf.Abs(smoothedSteering) > 0.01f)
        {
            rate = steerReturnRate;
        }

        smoothedSteering = Mathf.MoveTowards(
            smoothedSteering,
            targetSteering,
            rate * Time.deltaTime
        );

        if (Mathf.Abs(targetSteering) < 0.001f && Mathf.Abs(smoothedSteering) < 0.02f)
        {
            smoothedSteering = 0f;
        }

        bool typingChat = AbujaRaceChatManager.IsTypingChat;

        // Detect Double-Tap Space or [E] for Asphalt 360-Degree Spin Attack
        if (!typingChat)
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (Time.time - lastSpaceTapTime < 0.36f && ForwardSpeed > 6f)
                {
                    TriggerSpin360();
                }
                lastSpaceTapTime = Time.time;
            }
            if (Input.GetKeyDown(KeyCode.E) && ForwardSpeed > 5f)
            {
                TriggerSpin360();
            }

            // Detect Double-Tap Shift or [X] for Asphalt Purple Shockwave Nitro
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                if (Time.time - lastShiftTapTime < 0.38f && nitroAmount >= nitroCapacity * 0.28f)
                {
                    isShockwaveActive = true;
                }
                lastShiftTapTime = Time.time;
            }
            if (Input.GetKeyDown(KeyCode.X) && nitroAmount >= nitroCapacity * 0.25f)
            {
                isShockwaveActive = true;
            }
        }

        handbrake = (!typingChat && Input.GetKey(KeyCode.Space)) || touchDriftHeld;
        nitroHeld = (!typingChat && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.X))) || isShockwaveActive || touchNitroHeld;

        if (!CanUseNitro())
        {
            isShockwaveActive = false;
        }

        // Quick Hotkeys: [B] to instantly drive on top of Central Mosque Flyover Bridge, [R] to reset to track
        if (!typingChat)
        {
            if (Input.GetKeyDown(KeyCode.B))
            {
                TeleportToBridge();
            }
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetCarToTrack();
            }

            // Customization & Lighting Hotkeys: [P] Paint Livery, [N] Time of Day, [L] Headlights
            if (Input.GetKeyDown(KeyCode.P))
            {
                CycleLivery();
            }
            if (Input.GetKeyDown(KeyCode.N))
            {
                CycleTimeOfDay();
            }
            if (specialCooldown > 0f) specialCooldown -= Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.F) || (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.fKey.wasPressedThisFrame))
            {
                TriggerSpecialAttack();
            }
            if (Input.GetKeyDown(KeyCode.L))
            {
                ToggleHeadlights();
            }
        }

        // Reactive LED Tail Light flare when braking or handbraking
        bool braking = (targetThrottle < -0.1f && ForwardSpeed > 1f) || handbrake || isDrifting;
        if (tailLightSource != null)
        {
            tailLightSource.intensity = braking ? 4.8f : (headlightsEnabled ? 1.4f : 0.4f);
            tailLightSource.range = braking ? 6.5f : 4.0f;
        }
        if (ledTailLightBarRenderer != null && ledTailLightBarRenderer.material != null)
        {
            Color baseTail = braking ? new Color(1f, 0.1f, 0.15f) : new Color(0.6f, 0.05f, 0.08f);
            Color emitTail = braking ? new Color(3.5f, 0.2f, 0.2f) : new Color(1.2f, 0.05f, 0.08f);
            ledTailLightBarRenderer.material.color = baseTail;
            if (ledTailLightBarRenderer.material.HasProperty("_EmissionColor"))
                ledTailLightBarRenderer.material.SetColor("_EmissionColor", emitTail);
        }

        SupercarMeshBuilder.AnimateWheels(supercarRig, ForwardSpeed, smoothedSteering, Time.deltaTime);
        UpdateDriftSkidAndSmoke();
        UpdateStuntVisualAnimations();
        UpdateNitroVFX(IsNitroActive);
    }

    void UpdateDriftSkidAndSmoke()
    {
        if (supercarRig == null)
            return;

        bool showDriftFx = isGrounded && (isDrifting || isSpinning360) && SpeedKmh > 25f;
        if (supercarRig.leftSkidTrail != null)
            supercarRig.leftSkidTrail.emitting = showDriftFx;
        if (supercarRig.rightSkidTrail != null)
            supercarRig.rightSkidTrail.emitting = showDriftFx;

        if (supercarRig.driftSmokeSystem != null)
        {
            if (showDriftFx && !supercarRig.driftSmokeSystem.isPlaying)
                supercarRig.driftSmokeSystem.Play();
            else if (!showDriftFx && supercarRig.driftSmokeSystem.isPlaying)
                supercarRig.driftSmokeSystem.Stop();
        }
    }

    void UpdateStuntVisualAnimations()
    {
        if (stuntVisualRoot == null)
            return;

        if (isSpinning360)
        {
            spin360Angle += 720f * Time.deltaTime;
            if (spin360Angle >= 360f)
            {
                spin360Angle = 0f;
                isSpinning360 = false;
            }
        }
        else
        {
            spin360Angle = 0f;
        }

        if (isBarrelRolling)
        {
            barrelRollAngle += 520f * Time.deltaTime;
            if (barrelRollAngle >= 360f)
            {
                barrelRollAngle = 0f;
                isBarrelRolling = false;
            }
        }
        else if (!isJumping)
        {
            barrelRollAngle = 0f;
        }

        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        float fwd = ForwardSpeed;
        float accelG = (fwd - prevForwardSpeed) / dt;
        prevForwardSpeed = fwd;

        // Suspension squat under acceleration/nitro, nose-dive under braking, roll into turns
        float targetBodyPitch = Mathf.Clamp(-accelG * 0.14f, -3.2f, 3.6f);
        if (IsNitroActive) targetBodyPitch -= 1.2f;
        float speedFactor = Mathf.Clamp01(Mathf.Abs(fwd) / 22f);
        float leanAngle = currentVehicleKind == VehicleKind.Superbike ? 28f : (currentVehicleKind == VehicleKind.KekeNapep ? 7.5f : (isDrifting ? 4.2f : 2.6f));
        float targetBodyRoll = -smoothedSteering * leanAngle * speedFactor;

        currentBodyPitch = Mathf.Lerp(currentBodyPitch, targetBodyPitch, dt * 8f);
        currentBodyRoll = Mathf.Lerp(currentBodyRoll, targetBodyRoll, dt * 8f);
        currentSuspensionBounce = Mathf.Lerp(currentSuspensionBounce, 0f, dt * 10f);

        float pitchTilt = (isJumping ? Mathf.Clamp(-verticalJumpVel * 1.15f, -14f, 12f) : 0f) + currentBodyPitch;
        float driftYawOffset = isDrifting ? -smoothedSteering * 14f : 0f;
        Vector3 localGroundNormal = Quaternion.Inverse(Quaternion.Euler(0f, currentYaw, 0f)) * smoothedGroundNormal;
        Quaternion slopeBankRot = Quaternion.FromToRotation(Vector3.up, localGroundNormal.normalized);
        stuntVisualRoot.localRotation = slopeBankRot * Quaternion.Euler(pitchTilt, spin360Angle + driftYawOffset, barrelRollAngle + currentBodyRoll);
        stuntVisualRoot.localPosition = baseStuntRootLocalPos + new Vector3(0f, currentSuspensionBounce, 0f);
    }

    public void ApplyVehicleProfile(AbujaRush.Vehicles.VehicleProfileSO profile)
    {
        if (profile == null)
            return;

        acceleration = profile.acceleration;
        maxSpeed = profile.maxSpeed;
        nitroMaxSpeed = profile.nitroMaxSpeed;
        maxReverseSpeed = profile.maxReverseSpeed;
        brakingStrength = profile.brakingStrength;
        steeringSpeed = profile.steeringSpeed;
        driftSteeringMultiplier = profile.driftSteeringMultiplier;
        driftLateralSlip = profile.driftLateralSlip;
        nitroCapacity = profile.nitroCapacity;
        nitroAmount = Mathf.Min(nitroAmount, nitroCapacity);

        if (mainChassisRenderer != null && mainChassisRenderer.material != null)
        {
            mainChassisRenderer.material.color = profile.bodyColor;
            if (mainChassisRenderer.material.HasProperty("_EmissionColor"))
                mainChassisRenderer.material.SetColor("_EmissionColor", profile.bodyColor * 0.2f);
        }
        if (stripeRenderer != null && stripeRenderer.material != null)
        {
            stripeRenderer.material.color = profile.stripeColor;
            if (stripeRenderer.material.HasProperty("_EmissionColor"))
                stripeRenderer.material.SetColor("_EmissionColor", profile.stripeColor * 0.35f);
        }
        if (underglowLight != null)
            underglowLight.color = profile.underglowColor;

        AsphaltArcadeManager.Instance?.ShowArcadePopup($"<color=#00e5ff>VEHICLE:</color> <color=#ffffff><b>{profile.vehicleName.ToUpperInvariant()}</b></color>", 2.0f);
    }

    public void TriggerSpin360()
    {
        if (isSpinning360)
            return;

        isSpinning360 = true;
        spin360Angle = 0f;
        AddNitro(nitroCapacity * 0.25f);
    }

    public void TriggerShockwave()
    {
        if (nitroAmount >= nitroCapacity * 0.25f)
        {
            isShockwaveActive = true;
        }
    }

    public void TriggerPerfectNitro()
    {
        if (nitroAmount > 0.05f && rb != null)
        {
            rb.AddForce(transform.forward * (nitroAccelerationBonus * 0.85f), ForceMode.VelocityChange);
        }
    }

    public void AddNitro(float amount)
    {
        nitroAmount = Mathf.Clamp(nitroAmount + amount, 0f, nitroCapacity);
    }

    public void FillNitroFull()
    {
        nitroAmount = nitroCapacity;
    }

    public void LaunchFromRamp(float upwardSpeed, bool barrelRoll)
    {
        isJumping = true;
        verticalJumpVel = upwardSpeed;
        airTimeDuration = 0.01f;
        if (barrelRoll)
        {
            isBarrelRolling = true;
            barrelRollAngle = 0f;
        }
        AddNitro(nitroCapacity * 0.35f);
    }

    public void TeleportToBridge()
    {
        if (rb == null)
            return;

        Vector3 targetPos;
        float targetHeading;

        int pick = bridgeTeleportIdx % 6;
        bridgeTeleportIdx++;

        if (AbujaRealGisData.IsLoaded && RaceBootstrap.GrandLoopCheckpoints != null && RaceBootstrap.GrandLoopCheckpoints.Length >= 8)
        {
            RaceBootstrap.CheckpointDef[] cps = RaceBootstrap.GrandLoopCheckpoints;
            bool isAirportCorridor = AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _);
            if (isAirportCorridor)
            {
                if (pick == 0)
                {
                    // 1. Abuja City Gate Start
                    targetPos = RaceBootstrap.GrandLoopStartPos;
                    targetHeading = RaceBootstrap.GrandLoopStartRot.eulerAngles.y;
                }
                else if (pick == 1)
                {
                    // 2. Kukwaba / Stadium Flyover
                    targetPos = cps[0].position;
                    targetHeading = cps[0].rotationY;
                }
                else if (pick == 2)
                {
                    // 3. Galadimawa Interchange
                    targetPos = cps[1].position;
                    targetHeading = cps[1].rotationY;
                }
                else if (pick == 3)
                {
                    // 4. Lugbe FHA Expressway
                    targetPos = cps[2].position;
                    targetHeading = cps[2].rotationY;
                }
                else if (pick == 4)
                {
                    // 5. Centenary City / Sauka Corridor
                    targetPos = cps[4].position;
                    targetHeading = cps[4].rotationY;
                }
                else
                {
                    // 6. Bill Clinton Drive Airport Roundabout U-Turn
                    targetPos = cps[5].position;
                    targetHeading = cps[5].rotationY;
                }
            }
            else if (pick == 0)
            {
                // 1. National Mosque Start / Sani Abacha Way
                targetPos = RaceBootstrap.GrandLoopStartPos;
                targetHeading = RaceBootstrap.GrandLoopStartRot.eulerAngles.y;
            }
            else if (pick == 1)
            {
                // 2. Wuse Zone 4 / Sheraton Curve
                targetPos = cps[0].position;
                targetHeading = cps[0].rotationY;
            }
            else if (pick == 2)
            {
                // 3. Mabushi Flyover Interchange
                targetPos = cps[2].position;
                targetHeading = cps[2].rotationY;
            }
            else if (pick == 3)
            {
                // 4. Jabi Lake Mall Waterfront
                targetPos = cps[3].position;
                targetHeading = cps[3].rotationY;
            }
            else if (pick == 4)
            {
                // 5. National Stadium Flyover
                targetPos = cps[5].position;
                targetHeading = cps[5].rotationY;
            }
            else
            {
                // 6. Abuja City Gate Monument
                targetPos = cps[6].position;
                targetHeading = cps[6].rotationY;
            }
            targetPos.y = RaceWorldBuilder.GetRoadSurfaceY(targetPos.x, targetPos.z, 0f) + 0.67f;
        }
        else if (pick == 0)
        {
            // 1. Central Mosque Flyover Bridge Deck
            targetPos = new Vector3(0f, RaceWorldBuilder.GetRoadSurfaceY(0f, 190f, 5.8f) + 0.67f, 190f);
            targetHeading = 0f;
        }
        else if (pick == 1)
        {
            // 2. Mabushi Flyover Interchange Deck
            targetPos = new Vector3(-320f, RaceWorldBuilder.GetRoadSurfaceY(-320f, 1150f, 5.8f) + 0.67f, 1150f);
            targetHeading = -25.5f;
        }
        else if (pick == 2)
        {
            // 3. Gwarinpa 1st Avenue Roundabout Drift Ring
            targetPos = new Vector3(-950f, RaceWorldBuilder.GetRoadSurfaceY(-950f, 2100f, 0.75f) + 0.67f, 2100f);
            targetHeading = -130f;
        }
        else if (pick == 3)
        {
            // 4. Jabi Lake Waterfront & Jabi Lake Mall
            targetPos = new Vector3(-1220f, RaceWorldBuilder.GetRoadSurfaceY(-1220f, 1250f, 0.75f) + 0.67f, 1250f);
            targetHeading = 172f;
        }
        else if (pick == 4)
        {
            // 5. Wuye / National Stadium Flyover Bridge Deck
            targetPos = new Vector3(-820f, RaceWorldBuilder.GetRoadSurfaceY(-820f, 120f, 5.8f) + 0.67f, 120f);
            targetHeading = 156f;
        }
        else
        {
            // 6. Abuja City Gate Monument
            targetPos = new Vector3(-480f, RaceWorldBuilder.GetRoadSurfaceY(-480f, -420f, 0.75f) + 0.67f, -420f);
            targetHeading = 115f;
        }

        rb.position = targetPos;
        transform.position = targetPos;
        currentYaw = targetHeading;
        targetSteering = 0f;
        smoothedSteering = 0f;
        Quaternion rot = Quaternion.Euler(0f, targetHeading, 0f);
        rb.rotation = rot;
        transform.rotation = rot;
        rb.linearVelocity = (rot * Vector3.forward) * 32f;
        rb.angularVelocity = Vector3.zero;
        isJumping = false;
        isBarrelRolling = false;
        isSpinning360 = false;
        isGrounded = true;
        AddNitro(nitroCapacity);
    }


    private float wallImpactCooldown = 0f;
    private Vector3 pendingWallNormalSum;
    private int pendingWallCount;
    private Vector3 activeWallNormal;
    private bool isTouchingWall;
    private float stuckReverseTimer;
    private float stuckForwardTimer;
    private Vector3 lastStuckCheckPos;
    private float stuckHintCooldown;

    void OnCollisionEnter(Collision collision)
    {
        var rival = collision.collider.GetComponentInParent<RivalCarAI>();
        if (rival != null)
        {
            if (SpeedKmh > 62f || IsNitroActive || currentVehicleKind == VehicleKind.DanfoBus)
            {
                rival.TriggerCrash(transform.forward);
                AddNitroFraction(0.45f);
                AbujaRush.Core.AbujaHaptics.PulseShockwave();
                AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#ffd700>💥 TAKEDOWN! +NITRO</color>", 1.5f);
                return;
            }
        }
        ProcessObstacleHit(collision, true);
    }

    void OnCollisionStay(Collision collision)
    {
        ProcessObstacleHit(collision, false);
    }

    void ProcessObstacleHit(Collision collision, bool isEnter)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            // Ignore contact from ground road surface underneath the car
            if (contact.normal.y > 0.60f)
                continue;

            Vector3 flatNormal = new Vector3(contact.normal.x, 0f, contact.normal.z);
            if (flatNormal.sqrMagnitude > 0.0001f)
            {
                pendingWallNormalSum += flatNormal.normalized;
                pendingWallCount++;
            }

            // Never interrupt or cancel active braking / reversing away from a wall!
            if (targetThrottle < -0.1f)
                continue;

            // Contact with vertical wall, building, pylon, or barrier!
            float impactAlignment = Vector3.Dot(transform.forward, -contact.normal);
            if (impactAlignment > 0.25f)
            {
                float speed = ForwardSpeed;
                if (speed > 2.5f)
                {
                    if (isEnter && speed > 7.0f && wallImpactCooldown <= 0f)
                    {
                        wallImpactCooldown = 0.35f;
                        CameraFollow cf = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
                        if (cf != null)
                        {
                            float shakeIntensity = Mathf.Clamp(speed / 35.0f, 0.25f, 0.9f);
                            cf.TriggerImpactShake(shakeIntensity, 0.40f);
                        }
                        currentSuspensionBounce = -Mathf.Clamp(speed / 120f, 0.05f, 0.14f);
                        AbujaRush.Core.AbujaHaptics.PulseImpact(Mathf.Clamp01(speed / 45f));
                        if (AsphaltArcadeManager.Instance != null)
                        {
                            AsphaltArcadeManager.Instance.PlayWallImpactSfx(speed);
                            AsphaltArcadeManager.Instance.SpawnKnockdownSparks(contact.point + Vector3.up * 0.3f);
                        }
                    }

                    // Authentic asphalt crash physics: kill forward momentum and bounce back slightly
                    float rebound = Mathf.Clamp(speed * 0.25f, 1.2f, 6.0f);
                    rb.linearVelocity = (contact.normal * rebound) + (Vector3.up * (speed > 25f ? 1.2f : 0f));
                    targetThrottle = 0f;
                }
                else if (targetThrottle > 0f)
                {
                    // If car is pressing forward against a wall at standstill, cancel only positive forward velocity
                    Vector3 vel = rb.linearVelocity;
                    float fwd = Vector3.Dot(vel, transform.forward);
                    if (fwd > 0f)
                    {
                        vel -= transform.forward * fwd;
                        rb.linearVelocity = vel;
                    }
                }
            }
        }
    }

    public void ResetCarToTrack()
    {
        if (rb == null)
            return;

        Vector3[] wps = RaceWorldBuilder.GetDenseRoadWaypointsReadOnly(RaceProgressTracker.CurrentCourseMode);
        if (wps == null || wps.Length < 2)
        {
            Vector3 fallbackPos = RaceBootstrap.GrandLoopStartPos + Vector3.up * 0.75f;
            rb.position = fallbackPos;
            transform.position = fallbackPos;
            currentYaw = 0f;
            return;
        }

        Vector3 currentPos = transform.position;
        float bestSqDist = float.MaxValue;
        Vector3 bestPos = wps[0];
        Vector3 bestFwd = Vector3.forward;

        for (int i = 0; i < wps.Length - 1; i++)
        {
            Vector3 a = wps[i];
            Vector3 b = wps[i + 1];
            Vector3 ab = b - a;
            float len = ab.magnitude;
            if (len < 0.1f) continue;
            Vector3 dir = ab / len;
            float t = Mathf.Clamp(Vector3.Dot(currentPos - a, dir), 0f, len);
            Vector3 proj = a + dir * t;
            float sq = (currentPos - proj).sqrMagnitude;
            if (sq < bestSqDist)
            {
                bestSqDist = sq;
                bestPos = proj;
                bestFwd = dir;
            }
        }

        bestPos.y = RaceWorldBuilder.GetRoadSurfaceY(bestPos.x, bestPos.z, 0f) + 0.67f;
        rb.position = bestPos;
        transform.position = bestPos;
        bestFwd.y = 0f;
        if (bestFwd.sqrMagnitude < 0.01f) bestFwd = Vector3.forward;
        currentYaw = Quaternion.LookRotation(bestFwd.normalized, Vector3.up).eulerAngles.y;
        targetSteering = 0f;
        smoothedSteering = 0f;
        Quaternion rot = Quaternion.Euler(0f, currentYaw, 0f);
        rb.rotation = rot;
        transform.rotation = rot;
        rb.linearVelocity = rot * Vector3.forward * 20f;
        rb.angularVelocity = Vector3.zero;
        isJumping = false;
        isBarrelRolling = false;
        isSpinning360 = false;
        isGrounded = true;
    }

    void FixedUpdate()
    {
        EnsureInitialized();

        // Ensure all physics rotation remains completely locked
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.angularVelocity = Vector3.zero;

        // Snapshot wall contacts accumulated since last physics step
        if (pendingWallCount > 0)
        {
            isTouchingWall = true;
            activeWallNormal = (pendingWallNormalSum.sqrMagnitude > 0.0001f)
                ? pendingWallNormalSum.normalized
                : -transform.forward;
            pendingWallNormalSum = Vector3.zero;
            pendingWallCount = 0;
        }
        else
        {
            isTouchingWall = false;
            activeWallNormal = Vector3.zero;
        }

        if (stuckHintCooldown > 0f)
            stuckHintCooldown -= Time.fixedDeltaTime;

        // Cancel Shockwave immediately if player hits Brake/Reverse [S] / [DownArrow]
        if (targetThrottle < -0.1f)
        {
            isShockwaveActive = false;
        }

        Vector3 currentForward = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;
        float forwardSpeed = Vector3.Dot(rb.linearVelocity, currentForward);
        float activeNitroCap = IsShockwaveActive ? (nitroMaxSpeed + 14f) : nitroMaxSpeed;
        float currentMaxSpeed = IsNitroActive ? activeNitroCap : maxSpeed;

        // 1. Update Drift State
        UpdateDriftState(forwardSpeed);

        // 3. Direct Arcade Velocity Control (resolve effectiveThrottle before steering so standstill escape works)
        float nextForwardSpeed = forwardSpeed;
        float effectiveThrottle = IsShockwaveActive ? 1f : targetThrottle;

        // 2. Update Heading (currentYaw) when moving OR actively trying to steer out of a wall/reverse
        bool canSteerMoving = Mathf.Abs(forwardSpeed) > 0.15f;
        bool canSteerEscaping = Mathf.Abs(effectiveThrottle) > 0.1f && Mathf.Abs(smoothedSteering) > 0.001f;
        if ((canSteerMoving || canSteerEscaping) && Mathf.Abs(smoothedSteering) > 0.001f)
        {
            float direction = canSteerMoving
                ? (forwardSpeed >= 0f ? 1f : -1f)
                : (effectiveThrottle >= 0f ? 1f : -1f);
            float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maxSpeed);

            float curvedSteer = Mathf.Sign(smoothedSteering) * Mathf.Pow(Mathf.Abs(smoothedSteering), 1.35f);
            float steerMultiplier = isDrifting
                ? driftSteeringMultiplier
                : (canSteerMoving ? Mathf.Lerp(1f, highSpeedSteeringMultiplier, speedRatio) : 0.70f);

            float turn = curvedSteer * steeringSpeed * steerMultiplier * Time.fixedDeltaTime;
            currentYaw += turn * direction;
        }

        // Explicitly lock pitch (0) and roll (0) every single physics step
        Quaternion lockedRotation = Quaternion.Euler(0f, currentYaw, 0f);
        rb.MoveRotation(lockedRotation);

        if (effectiveThrottle > 0f)
        {
            if (nextForwardSpeed < -0.5f)
            {
                nextForwardSpeed = Mathf.MoveTowards(nextForwardSpeed, 0f, brakingStrength * Time.fixedDeltaTime);
            }
            else
            {
                float accel = acceleration;

                if (IsNitroActive)
                {
                    float bonus = IsShockwaveActive ? (nitroAccelerationBonus * 1.65f) : nitroAccelerationBonus;
                    accel += bonus;
                    float drainRate = IsShockwaveActive ? 1.15f : 0.85f;
                    nitroAmount = Mathf.Max(0f, nitroAmount - Time.fixedDeltaTime * drainRate);
                    if (nitroAmount <= 0.05f)
                        isShockwaveActive = false;
                }

                if (driftExitBoostTimer > 0f)
                {
                    accel += driftExitBoostForce;
                    driftExitBoostTimer -= Time.fixedDeltaTime;
                }

                nextForwardSpeed = Mathf.MoveTowards(nextForwardSpeed, currentMaxSpeed, accel * Time.fixedDeltaTime);
            }
        }
        else if (effectiveThrottle < -0.1f)
        {
            if ((isTouchingWall && nextForwardSpeed < 3.5f) || nextForwardSpeed <= 1.2f)
            {
                // Instant reliable reverse engagement when stuck or nearly stopped
                nextForwardSpeed = Mathf.MoveTowards(
                    Mathf.Min(nextForwardSpeed, -2.5f),
                    -maxReverseSpeed,
                    reverseAcceleration * 1.25f * Time.fixedDeltaTime
                );
            }
            else
            {
                nextForwardSpeed = Mathf.MoveTowards(nextForwardSpeed, 0f, brakingStrength * Time.fixedDeltaTime);
            }
        }
        else
        {
            nextForwardSpeed = Mathf.MoveTowards(nextForwardSpeed, 0f, coastDrag * Time.fixedDeltaTime);
            RechargeNitro(nitroRechargeRate);
        }

        // 4. Drifting & Handbrake Drag (do NOT fight active reverse against a wall)
        if (isDrifting)
        {
            nextForwardSpeed = Mathf.MoveTowards(nextForwardSpeed, 0f, driftDrag * Time.fixedDeltaTime);
            RechargeNitro(driftNitroRechargeRate);
        }
        else if (handbrake && effectiveThrottle >= -0.1f && Mathf.Abs(nextForwardSpeed) < minDriftSpeed && !isSpinning360)
        {
            nextForwardSpeed = Mathf.MoveTowards(nextForwardSpeed, 0f, brakingStrength * 0.75f * Time.fixedDeltaTime);
        }

        // 5. Lateral Grip & 100% Straight-Line Velocity Alignment
        Quaternion invRotation = Quaternion.Inverse(lockedRotation);
        Vector3 localVelocity = invRotation * rb.linearVelocity;
        localVelocity.z = nextForwardSpeed;

        if (isDrifting)
        {
            float targetSlip = -smoothedSteering * 7.0f;
            localVelocity.x = Mathf.MoveTowards(
                localVelocity.x,
                targetSlip,
                driftLateralSlip * Time.fixedDeltaTime
            );
        }
        else
        {
            localVelocity.x = 0f;
        }

        // 6. Controlled Asphalt Stunt Jump & Smooth Flyover Slope Climbing
        if (isJumping)
        {
            airTimeDuration += Time.fixedDeltaTime;
            verticalJumpVel -= 26f * Time.fixedDeltaTime;
            localVelocity.y = verticalJumpVel;

            RaycastHit landHit;
            float targetGroundY = 0.08f;
            if (RaycastGround(out landHit))
            {
                targetGroundY = landHit.point.y;
            }

            float landingThreshold = targetGroundY + 0.72f;
            if (transform.position.y <= landingThreshold && verticalJumpVel < 0f && airTimeDuration > 0.15f)
            {
                isJumping = false;
                isBarrelRolling = false;
                barrelRollAngle = 0f;
                verticalJumpVel = 0f;
                localVelocity.y = 0f;
                Vector3 landedPos = rb.position;
                landedPos.y = targetGroundY + 0.67f;
                rb.position = landedPos;
                currentSuspensionBounce = -0.14f;
            }
            smoothedGroundNormal = Vector3.Slerp(smoothedGroundNormal, Vector3.up, 6f * Time.fixedDeltaTime);
        }
        else
        {
            airTimeDuration = 0f;
            // Downward raycast for ground / flyover ramp / elevated deck surface tracking
            RaycastHit groundHit;
            if (RaycastGround(out groundHit))
            {
                float targetY = groundHit.point.y + 0.67f;
                float yDelta = targetY - transform.position.y;
                isGrounded = Mathf.Abs(yDelta) < 0.45f;
                // Critically-damped spring assist effortlessly climbs ramps and hugs elevated bridge deck
                localVelocity.y = Mathf.Clamp(yDelta * 24f, -18f, 18f);
                smoothedGroundNormal = Vector3.Slerp(smoothedGroundNormal, groundHit.normal, 12f * Time.fixedDeltaTime);
            }
            else
            {
                isGrounded = false;
                localVelocity.y = Mathf.MoveTowards(localVelocity.y, -15f, 25f * Time.fixedDeltaTime);
                smoothedGroundNormal = Vector3.Slerp(smoothedGroundNormal, Vector3.up, 6f * Time.fixedDeltaTime);
            }
        }

        Vector3 finalVel = lockedRotation * localVelocity;
        // Outward wall slide separation when reversing while touching a wall so corners never snag
        if (effectiveThrottle < -0.1f && isTouchingWall)
        {
            finalVel += activeWallNormal * 3.8f;
        }
        rb.linearVelocity = finalVel;

        // Active stuck-recovery watchdog
        Vector3 curPosFlat = new Vector3(rb.position.x, 0f, rb.position.z);
        Vector3 prevPosFlat = new Vector3(lastStuckCheckPos.x, 0f, lastStuckCheckPos.z);
        float movedFlat = Vector3.Distance(curPosFlat, prevPosFlat);

        if (effectiveThrottle < -0.1f)
        {
            stuckForwardTimer = 0f;
            if (movedFlat < 0.35f)
            {
                stuckReverseTimer += Time.fixedDeltaTime;
                if (stuckReverseTimer >= 0.50f)
                {
                    Vector3 escapeDir = isTouchingWall
                        ? (activeWallNormal * 0.85f - currentForward * 0.75f).normalized
                        : -currentForward;
                    if (escapeDir.sqrMagnitude < 0.01f) escapeDir = -currentForward;
                    rb.position += escapeDir * 1.35f + Vector3.up * 0.22f;
                    rb.linearVelocity = escapeDir * 8.5f;
                    stuckReverseTimer = 0f;
                    lastStuckCheckPos = rb.position;
                }
            }
            else
            {
                stuckReverseTimer = 0f;
                lastStuckCheckPos = rb.position;
            }
        }
        else if (effectiveThrottle > 0.1f && isTouchingWall)
        {
            stuckReverseTimer = 0f;
            if (movedFlat < 0.30f)
            {
                stuckForwardTimer += Time.fixedDeltaTime;
                if (stuckForwardTimer >= 1.6f && stuckHintCooldown <= 0f)
                {
                    stuckHintCooldown = 6.0f;
                    if (AsphaltArcadeManager.Instance != null)
                    {
                        AsphaltArcadeManager.Instance.ShowArcadePopup(
                            "<color=#ffd54f>STUCK!</color> <color=#ffffff>HOLD <b>[S]</b> TO REVERSE OR PRESS <b>[R]</b> TO RESET TO ROAD</color>",
                            2.8f
                        );
                    }
                }
            }
            else
            {
                stuckForwardTimer = 0f;
                lastStuckCheckPos = rb.position;
            }
        }
        else
        {
            stuckReverseTimer = 0f;
            stuckForwardTimer = 0f;
            if (movedFlat >= 0.35f)
                lastStuckCheckPos = rb.position;
        }
    }

    void UpdateDriftState(float forwardSpeed)
    {
        bool wantsDrift = handbrake && forwardSpeed > minDriftSpeed && Mathf.Abs(targetSteering) > 0.05f;

        if (wantsDrift)
        {
            if (!isDrifting)
            {
                isDrifting = true;
                driftDuration = 0f;
                AbujaRush.Core.AbujaHaptics.PulseDriftStart();
            }

            driftDuration += Time.fixedDeltaTime;
            totalDriftScore += forwardSpeed * Time.fixedDeltaTime * 10f;
        }
        else
        {
            if (isDrifting)
            {
                if (driftDuration > 0.35f)
                {
                    driftExitBoostTimer = 0.45f;
                }
                isDrifting = false;
                driftDuration = 0f;
            }
        }
    }

    public void ResetCar(Vector3 position, Quaternion rotation)
    {
        EnsureInitialized();
        if (!IsCorridorMode)
            RaceWorldBuilder.DisableLegacySceneRoadObstacles();
        currentYaw = rotation.eulerAngles.y;
        Quaternion lockedRotation = Quaternion.Euler(0f, currentYaw, 0f);
        transform.SetPositionAndRotation(position, lockedRotation);
        rb.position = position;
        rb.rotation = lockedRotation;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        isDrifting = false;
        isSpinning360 = false;
        isJumping = false;
        isBarrelRolling = false;
        isShockwaveActive = false;
        spin360Angle = 0f;
        barrelRollAngle = 0f;
        verticalJumpVel = 0f;
        airTimeDuration = 0f;
        driftDuration = 0f;
        driftExitBoostTimer = 0f;
        targetSteering = 0f;
        smoothedSteering = 0f;
        nitroAmount = nitroCapacity;
    }

    bool CanUseNitro()
    {
        return nitroHeld && nitroAmount > 0.05f && (!handbrake || isSpinning360) && controlsEnabled;
    }

    void RechargeNitro(float rate)
    {
        nitroAmount = Mathf.Min(
            nitroCapacity,
            nitroAmount + rate * Time.fixedDeltaTime
        );
    }

    float ReadThrottleInput()
    {
        if (!AbujaRaceChatManager.IsTypingChat)
        {
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                return 1f;

            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                return -1f;
        }

        if (touchBrakeHeld)
            return -1f;

        if (touchThrottleInput > 0.01f)
            return touchThrottleInput;

        if (AutoAccelerateMobile && controlsEnabled)
            return 1f;

        if (!AbujaRaceChatManager.IsTypingChat)
        {
            float padY = Input.GetAxisRaw("Vertical");
            if (Mathf.Abs(padY) > 0.18f)
                return Mathf.Clamp(padY, -1f, 1f);
        }

        return 0f;
    }

    float ReadSteeringInput()
    {
        if (!AbujaRaceChatManager.IsTypingChat)
        {
            bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
            bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);

            if (right && !left)
                return 1f;
            if (left && !right)
                return -1f;
        }

        if (Mathf.Abs(touchSteerInput) > 0.01f)
            return touchSteerInput;

        if (TiltSteerEnabled && Application.isMobilePlatform)
        {
            float tiltX = Input.acceleration.x;
            if (Mathf.Abs(tiltX) > 0.08f)
                return Mathf.Clamp(tiltX * 2.2f, -1f, 1f);
        }

        if (!AbujaRaceChatManager.IsTypingChat)
        {
            float padX = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(padX) > 0.18f)
                return Mathf.Clamp(padX, -1f, 1f);
        }

        return 0f;
    }

    void SetupCarColliderPhysics()
    {
        if (ownCollider == null)
            ownCollider = GetComponent<Collider>();

        if (ownCollider != null)
        {
            // Zero-friction contact material prevents PhysX from gluing the car to barriers, buildings, or curbs
            PhysicsMaterial carAsphaltMat = new PhysicsMaterial("CarAsphaltMaterial")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            ownCollider.material = carAsphaltMat;
        }

        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            // Snug full-perimeter collider protecting front bumper, sides, and rear
            box.center = new Vector3(0f, 0.18f, 0f);
            box.size = new Vector3(1.35f, 0.75f, 2.05f);
        }
    }

    bool RaycastGround(out RaycastHit bestHit)
    {
        Vector3 rayStart = transform.position + Vector3.up * 2.5f;
        RaycastHit[] hits = Physics.RaycastAll(rayStart, Vector3.down, 18f, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        bestHit = default;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (ownCollider != null && h.collider == ownCollider)
                continue;
            if (h.transform.IsChildOf(transform))
                continue;
            if (h.normal.y < 0.55f)
                continue;
            string hitName = h.collider.name;
            if (hitName.Contains("Rail") || hitName.StartsWith("RivalCar") || hitName.StartsWith("CityBoundary") ||
                hitName.Contains("Median") || hitName.Contains("Barrier") || hitName.Contains("Curb") ||
                hitName.Contains("Pillar") || hitName.Contains("Traffic") || hitName.Contains("Building") ||
                hitName.Contains("Sign") || hitName.Contains("Lamp") || hitName.Contains("Tree") ||
                hitName.Contains("Guard") || hitName.Contains("Billboard") || hitName.Contains("Arch") ||
                hitName.Contains("Tower") || hitName.Contains("Prop"))
                continue;

            if (h.distance < closestDist)
            {
                closestDist = h.distance;
                bestHit = h;
                found = true;
            }
        }
        return found;
    }

    void DisableChildWheelColliders()
    {
        Collider ownCollider = GetComponent<Collider>();
        Collider[] childColliders = GetComponentsInChildren<Collider>(true);

        foreach (Collider childCollider in childColliders)
        {
            if (childCollider == ownCollider)
                continue;

            childCollider.enabled = false;
            Destroy(childCollider);
        }
    }

    void CreateNitroVFX()
    {
        Transform existingBody = transform.Find("ScaleNormalizer/AsphaltSupercarBody");
        if (existingBody != null)
        {
            stuntVisualRoot = existingBody;
            leftExhaustFlame = existingBody.Find("NitroFlame_L");
            rightExhaustFlame = existingBody.Find("NitroFlame_R");
            shockwaveAuraTransform = existingBody.Find("ShockwaveAura");
            Transform existingLight = existingBody.Find("NitroLight");
            if (existingLight != null)
                nitroLight = existingLight.GetComponent<Light>();
            Transform ugLight = existingBody.Find("UnderglowLight");
            if (ugLight != null)
                underglowLight = ugLight.GetComponent<Light>();
            return;
        }

        LiveryDef liv = Liveries[Mathf.Clamp(currentLiveryIndex, 0, Liveries.Length - 1)];
        currentVehicleKind = liv.vehicleKind;
        supercarRig = SupercarMeshBuilder.Build(transform, liv.bodyColor, liv.stripeColor, liv.underglowColor, true, currentVehicleKind);

        stuntVisualRoot = supercarRig.stuntVisualRoot;
        mainChassisRenderer = supercarRig.mainChassisRenderer;
        stripeRenderer = supercarRig.stripeRenderer;
        ledTailLightBarRenderer = supercarRig.ledTailLightBarRenderer;
        leftExhaustFlame = supercarRig.leftExhaustFlame;
        rightExhaustFlame = supercarRig.rightExhaustFlame;
        shockwaveAuraTransform = supercarRig.shockwaveAuraTransform;
        nitroLight = supercarRig.nitroLight;
        underglowLight = supercarRig.underglowLight;
        headlightL = supercarRig.headlightL;
        headlightR = supercarRig.headlightR;
        tailLightSource = supercarRig.tailLightSource;
        leftWindTrail = supercarRig.leftWindTrail;
        rightWindTrail = supercarRig.rightWindTrail;
        exhaustFlameMat = supercarRig.exhaustFlameMat;
    }

    GameObject CreateCarVisualPart(Transform parent, string partName, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = partName;
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Destroy(col);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    TrailRenderer CreateWingtipTrail(Transform parent, string name, Vector3 localPos)
    {
        GameObject trailObj = new GameObject(name);
        trailObj.transform.SetParent(parent, false);
        trailObj.transform.localPosition = localPos;
        TrailRenderer tr = trailObj.AddComponent<TrailRenderer>();
        tr.time = 0.24f;
        tr.startWidth = 0.09f;
        tr.endWidth = 0.0f;
        tr.minVertexDistance = 0.1f;
        tr.material = CreateNitroFlameMaterial();
        tr.startColor = new Color(0.5f, 0.95f, 1f, 0.65f);
        tr.endColor = new Color(0.8f, 0.2f, 1f, 0f);
        tr.emitting = false;
        return tr;
    }

    void UpdateNitroVFX(bool active)
    {
        if (leftExhaustFlame == null || rightExhaustFlame == null)
            return;

        bool shockwave = IsShockwaveActive;
        Color activeColor = shockwave ? new Color(0.92f, 0.15f, 1f) : new Color(0.1f, 0.85f, 1f);
        Color activeEmission = shockwave ? new Color(2.6f, 0.2f, 3.2f) : new Color(0.2f, 1.6f, 2.6f);

        if (exhaustFlameMat != null)
        {
            exhaustFlameMat.color = activeColor;
            if (exhaustFlameMat.HasProperty("_EmissionColor"))
                exhaustFlameMat.SetColor("_EmissionColor", activeEmission);
        }

        if (active)
        {
            float flicker = Random.Range(0.85f, 1.32f);
            float lenMult = shockwave ? 0.46f : 0.30f;
            float widthMult = shockwave ? 0.24f : 0.17f;
            Vector3 flameScale = new Vector3(widthMult * flicker, lenMult * flicker, widthMult * flicker);
            leftExhaustFlame.localScale = Vector3.Lerp(leftExhaustFlame.localScale, flameScale, Time.deltaTime * 24f);
            rightExhaustFlame.localScale = Vector3.Lerp(rightExhaustFlame.localScale, flameScale, Time.deltaTime * 24f);

            if (nitroLight != null)
            {
                nitroLight.color = activeColor;
                nitroLight.intensity = Mathf.Lerp(nitroLight.intensity, (shockwave ? 6.0f : 3.8f) * flicker, Time.deltaTime * 20f);
            }

            if (shockwaveAuraTransform != null)
            {
                Vector3 targetAura = shockwave ? new Vector3(2.45f * flicker, 1.45f * flicker, 4.95f * flicker) : Vector3.zero;
                shockwaveAuraTransform.localScale = Vector3.Lerp(shockwaveAuraTransform.localScale, targetAura, Time.deltaTime * 18f);
            }
        }
        else
        {
            leftExhaustFlame.localScale = Vector3.Lerp(leftExhaustFlame.localScale, Vector3.zero, Time.deltaTime * 18f);
            rightExhaustFlame.localScale = Vector3.Lerp(rightExhaustFlame.localScale, Vector3.zero, Time.deltaTime * 18f);

            if (nitroLight != null)
                nitroLight.intensity = Mathf.Lerp(nitroLight.intensity, 0f, Time.deltaTime * 18f);

            if (shockwaveAuraTransform != null)
                shockwaveAuraTransform.localScale = Vector3.Lerp(shockwaveAuraTransform.localScale, Vector3.zero, Time.deltaTime * 18f);
        }

        // Dynamic Neon Underglow color based on driving state
        if (underglowLight != null)
        {
            if (shockwave)
                underglowLight.color = new Color(0.9f, 0.1f, 1f);
            else if (active)
                underglowLight.color = new Color(0f, 0.9f, 1f);
            else if (isDrifting || isSpinning360)
                underglowLight.color = new Color(1f, 0.55f, 0.05f);
            else
                underglowLight.color = new Color(0.05f, 1f, 0.55f);
        }

        // Emit aerodynamic wingtip trails at high speed (> 110 km/h) or during Nitro / Airborne stunts
        bool emitTrails = SpeedKmh > 110f || active || IsAirborne || isSpinning360;
        if (leftWindTrail != null)
            leftWindTrail.emitting = emitTrails;
        if (rightWindTrail != null)
            rightWindTrail.emitting = emitTrails;
    }

    Material CreateSupercarMaterial(Color baseColor, Color emissionColor, float smoothness, float metallic)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", metallic);
        if (emissionColor.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
        }
        return mat;
    }

    Material CreateNitroFlameMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
        {
            Renderer ownRenderer = GetComponent<Renderer>();
            if (ownRenderer != null && ownRenderer.sharedMaterial != null)
                shader = ownRenderer.sharedMaterial.shader;
        }

        Material mat = new Material(shader);
        mat.color = new Color(0.1f, 0.85f, 1f, 0.95f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.2f, 1.5f, 2.5f));
        }
        return mat;
    }

    // --- ASPHALT LIVERY & VEHICLE CUSTOMIZATION GARAGE ---
    public struct LiveryDef
    {
        public string name;
        public Color bodyColor;
        public Color stripeColor;
        public Color underglowColor;
        public VehicleKind vehicleKind;
    }

    public static readonly LiveryDef[] Liveries = new LiveryDef[]
    {
        new LiveryDef { name = "NAIJA SUPER EAGLES GT (SUPERCAR)", bodyColor = new Color(0.02f, 0.68f, 0.34f), stripeColor = new Color(1f, 1f, 1f), underglowColor = new Color(0.05f, 1f, 0.55f), vehicleKind = VehicleKind.Supercar },
        new LiveryDef { name = "ASO APEX R1 (SUPERBIKE)", bodyColor = new Color(0.88f, 0.12f, 0.16f), stripeColor = new Color(0.96f, 0.96f, 0.98f), underglowColor = new Color(1f, 0.25f, 0.2f), vehicleKind = VehicleKind.Superbike },
        new LiveryDef { name = "ABUJA KEKE TURBO (KEKE NAPEP)", bodyColor = new Color(1.0f, 0.78f, 0.08f), stripeColor = new Color(0.02f, 0.56f, 0.24f), underglowColor = new Color(0.15f, 1f, 0.35f), vehicleKind = VehicleKind.KekeNapep },
        new LiveryDef { name = "ASPHALT HYPER V8 (SUPERCAR)", bodyColor = new Color(0.55f, 0.12f, 0.85f), stripeColor = new Color(0.1f, 0.95f, 1f), underglowColor = new Color(0.85f, 0.2f, 1f), vehicleKind = VehicleKind.Supercar },
        new LiveryDef { name = "ABUJA GOLDEN GT (SUPERCAR)", bodyColor = new Color(1.0f, 0.80f, 0.18f), stripeColor = new Color(0.15f, 0.15f, 0.15f), underglowColor = new Color(1f, 0.85f, 0.2f), vehicleKind = VehicleKind.Supercar },
        new LiveryDef { name = "ABUJA DANFO EXPRESS (DANFO BUS)", bodyColor = new Color(1.0f, 0.78f, 0.08f), stripeColor = new Color(0.08f, 0.09f, 0.10f), underglowColor = new Color(1f, 0.65f, 0.05f), vehicleKind = VehicleKind.DanfoBus }
    };
    public int currentLiveryIndex = 0;

    private float specialCooldown;

    public void AddNitroFraction(float fraction)
    {
        nitroAmount = Mathf.Clamp(nitroAmount + nitroCapacity * fraction, 0f, nitroCapacity);
    }

    public void TriggerRampJump(float upVel)
    {
        if (isJumping) return;
        isJumping = true;
        verticalJumpVel = upVel;
        airTimeDuration = 0f;
        AddNitroFraction(0.30f);
        AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#00e5ff>🚀 AIRTIME JUMP! +NITRO</color>", 1.2f);
        AbujaRush.Core.AbujaHaptics.PulseTap();
    }

    public void ApplyMadMaxHit(Vector3 impulse)
    {
        if (rb == null) return;
        rb.linearVelocity = rb.linearVelocity * 0.82f + new Vector3(impulse.x, 0f, impulse.z);
        currentSuspensionBounce = -0.18f;
        AbujaRush.Core.AbujaHaptics.PulseShockwave();
    }

    public void TriggerSpecialAttack()
    {
        if (!AbujaRush.Racing.AbujaRaceCategoryState.IsMadMax || specialCooldown > 0f || !controlsEnabled)
            return;

        specialCooldown = 3.5f;
        AbujaRush.Core.AbujaHaptics.PulseTap();

        if (currentVehicleKind == VehicleKind.Superbike)
        {
            var f1 = AbujaRush.Environment.CityGateF1TrackBuilder.Instance;
            if (f1 != null && f1.CircuitPoints != null)
                AbujaRush.Racing.AbujaSwarmBiker.SpawnSwarm(gameObject, transform.position, transform.rotation, f1.CircuitPoints, 0);
            AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#ff5522>🏍️ SWARM BIKERS DEPLOYED!</color>", 1.4f);
        }
        else if (currentVehicleKind == VehicleKind.KekeNapep)
        {
            AbujaRush.Racing.AbujaThrownProjectile.Spawn(gameObject, transform.position + Vector3.up * 1.1f + transform.forward * 1.8f, transform.forward, true);
            CrashNearbyRival(5.5f);
            AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#55ff77>🍾 KEKE KICK & BOTTLE SMASH!</color>", 1.4f);
        }
        else if (currentVehicleKind == VehicleKind.DanfoBus)
        {
            AbujaRush.Racing.AbujaThrownProjectile.Spawn(gameObject, transform.position + Vector3.up * 1.3f + transform.forward * 2.2f, transform.forward, false);
            if (rb != null) rb.linearVelocity += transform.forward * 10f;
            CrashNearbyRival(6.5f);
            AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#ffaa00>🚌 DANFO CONDUCTOR TOSS & RAM!</color>", 1.4f);
        }
        else
        {
            if (rb != null) rb.linearVelocity += transform.forward * 9f;
            CrashNearbyRival(6.0f);
            AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#00e5ff>⚡ SHOCKWAVE RAM!</color>", 1.4f);
        }
    }

    void CrashNearbyRival(float radius)
    {
        foreach (var r in FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None))
        {
            if (Vector3.Distance(transform.position, r.transform.position) <= radius)
            {
                r.TriggerCrash(transform.forward);
                AddNitroFraction(0.35f);
            }
        }
    }

    public void CycleLivery()
    {
        currentLiveryIndex = (currentLiveryIndex + 1) % Liveries.Length;
        ApplyLivery(currentLiveryIndex);
    }

    public void ApplyLivery(int idx)
    {
        currentLiveryIndex = Mathf.Clamp(idx, 0, Liveries.Length - 1);
        LiveryDef liv = Liveries[currentLiveryIndex];

        if (liv.vehicleKind != currentVehicleKind || supercarRig == null)
        {
            currentVehicleKind = liv.vehicleKind;
            Transform oldNorm = transform.Find("ScaleNormalizer");
            if (oldNorm != null) DestroyImmediate(oldNorm.gameObject);
            CreateNitroVFX();
        }

        // Apply class-specific arcade handling
        if (currentVehicleKind == VehicleKind.Superbike)
        {
            acceleration = 46f; maxSpeed = 50f; nitroMaxSpeed = 68f; steeringSpeed = 68f; driftSteeringMultiplier = 1.9f;
        }
        else if (currentVehicleKind == VehicleKind.KekeNapep)
        {
            acceleration = 38f; maxSpeed = 40f; nitroMaxSpeed = 54f; steeringSpeed = 76f; driftSteeringMultiplier = 2.15f;
        }
        else if (currentVehicleKind == VehicleKind.DanfoBus)
        {
            acceleration = 33f; maxSpeed = 42f; nitroMaxSpeed = 58f; steeringSpeed = 50f; driftSteeringMultiplier = 1.65f;
            if (rb != null) rb.mass = 2600f;
        }
        else
        {
            acceleration = 36f; maxSpeed = 46f; nitroMaxSpeed = 62f; steeringSpeed = 56f; driftSteeringMultiplier = 1.75f;
            if (rb != null) rb.mass = 1350f;
        }

        if (mainChassisRenderer != null && mainChassisRenderer.material != null)
        {
            mainChassisRenderer.material.color = liv.bodyColor;
            if (mainChassisRenderer.material.HasProperty("_EmissionColor"))
                mainChassisRenderer.material.SetColor("_EmissionColor", liv.bodyColor * 0.2f);
        }

        if (stripeRenderer != null && stripeRenderer.material != null)
        {
            stripeRenderer.material.color = liv.stripeColor;
            if (stripeRenderer.material.HasProperty("_EmissionColor"))
                stripeRenderer.material.SetColor("_EmissionColor", liv.stripeColor * 0.35f);
        }

        if (underglowLight != null)
        {
            underglowLight.color = liv.underglowColor;
        }

        if (AsphaltArcadeManager.Instance != null)
        {
            AsphaltArcadeManager.Instance.ShowArcadePopup($"<color=#ffd700>🎨 LIVERY EQUIPPED:</color> <color=#ffffff><b>{liv.name}</b></color>", 2.0f);
        }
    }

    // --- TIME OF DAY & ATMOSPHERIC LIGHTING SYSTEM ---
    public static readonly string[] TimeOfDayNames = new string[]
    {
        "☀️ AFTERNOON SUN (CLEAR SKY)",
        "🌅 GOLDEN HOUR SUNSET (DUSK)",
        "🌙 ABUJA NEON NIGHT (MIDNIGHT)",
        "☁️ OVERCAST DAWN (MORNING)"
    };
    public int currentTimeOfDayIndex = 1;

    public void CycleTimeOfDay()
    {
        currentTimeOfDayIndex = (currentTimeOfDayIndex + 1) % TimeOfDayNames.Length;
        ApplyTimeOfDay(currentTimeOfDayIndex);
    }

    public void ApplyTimeOfDay(int idx, bool showPopup = true)
    {
        currentTimeOfDayIndex = Mathf.Clamp(idx, 0, TimeOfDayNames.Length - 1);
        AbujaAtmosphereManager.EnsureInstance().ApplyTimeOfDay(currentTimeOfDayIndex);

        bool isNight = currentTimeOfDayIndex == 2;
        bool isSunset = currentTimeOfDayIndex == 1;

        headlightsEnabled = isNight || isSunset;
        float hlIntensity = isNight ? 18f : (isSunset ? 10f : 0f);
        if (headlightL != null)
        {
            headlightL.intensity = hlIntensity;
            headlightL.range = 95f;
        }
        if (headlightR != null)
        {
            headlightR.intensity = hlIntensity;
            headlightR.range = 95f;
        }
        if (supercarRig != null)
        {
            if (supercarRig.headlightBeamL != null) supercarRig.headlightBeamL.SetActive(headlightsEnabled);
            if (supercarRig.headlightBeamR != null) supercarRig.headlightBeamR.SetActive(headlightsEnabled);
        }
        if (underglowLight != null)
        {
            underglowLight.intensity = isNight ? 4.2f : (isSunset ? 2.8f : 1.4f);
            underglowLight.range = isNight ? 7.2f : 5.5f;
        }

        if (showPopup && AsphaltArcadeManager.Instance != null)
        {
            AsphaltArcadeManager.Instance.ShowArcadePopup($"<color=#00e5ff>TIME OF DAY:</color> <color=#ffffff><b>{TimeOfDayNames[currentTimeOfDayIndex]}</b></color>", 2.0f);
        }
    }

    public void ToggleHeadlights()
    {
        headlightsEnabled = !headlightsEnabled;
        if (headlightL != null) headlightL.intensity = headlightsEnabled ? 16f : 0f;
        if (headlightR != null) headlightR.intensity = headlightsEnabled ? 16f : 0f;
        if (supercarRig != null)
        {
            if (supercarRig.headlightBeamL != null) supercarRig.headlightBeamL.SetActive(headlightsEnabled);
            if (supercarRig.headlightBeamR != null) supercarRig.headlightBeamR.SetActive(headlightsEnabled);
        }

        if (AsphaltArcadeManager.Instance != null)
        {
            AsphaltArcadeManager.Instance.ShowArcadePopup(headlightsEnabled ? "<color=#00e5ff>💡 XENON HEADLIGHTS: ON</color>" : "<color=#90a4ae>💡 HEADLIGHTS: OFF</color>", 1.5f);
        }
    }
}
