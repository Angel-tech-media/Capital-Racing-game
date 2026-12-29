using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class RivalCarAI : MonoBehaviour
{
    public enum DifficultyLevel { Easy = 0, Normal = 1, Hard = 2 }
    public enum DriverPersonality { Balanced = 0, Sprinter = 1, ApexCarver = 2, AggressiveBlocker = 3, NitroSpecialist = 4 }

    public static DifficultyLevel ActiveDifficulty = DifficultyLevel.Normal;

    [Header("Competitive Asphalt Rival AI")]
    public Vector3[] waypoints;
    public float speed = 46f;              // Base high-speed racing (165 km/h)
    public float nitroMaxSpeed = 62f;      // Nitro surge speed (223 km/h)
    public float acceleration = 42f;       // Rapid punchy launch
    public float turnSpeed = 16f;          // Agile apex carving
    public Color rivalColor = Color.blue;
    public DriverPersonality personality = DriverPersonality.Balanced;
    public VehicleKind vehicleKind = VehicleKind.Supercar;

    [Header("Aggressive Nitro System")]
    public float nitroCapacity = 4.0f;
    private float currentNitro;
    private bool isBoosting;
    private float nitroCooldown;

    private int waypointIndex;
    private Rigidbody rb;
    private float currentSpeed;
    private SupercarRig rivalRig;
    private Transform leftExhaust;
    private Transform rightExhaust;
    private PlayerCarController playerCar;
    private Light headlightL;
    private Light headlightR;
    private Light underglowLight;

    // Tactical Overtaking & Slipstream
    private float lateralOffset;
    private float targetLateralOffset;
    private float laneChangeTimer;

    public float TrackProgressDistance { get; private set; }
    public int LapCount { get; private set; }
    public float TotalCircuitProgress => LapCount * Mathf.Max(1f, totalCircuitLength) + TrackProgressDistance;
    public int CurrentWaypointIndex => waypointIndex;
    public bool IsBoosting => isBoosting;
    public float CurrentSpeedKmh => currentSpeed * 3.6f;

    private float[] cumulativeWaypointDistances;
    private float totalCircuitLength;
    private float crashSpinTimer;
    private float madMaxAttackCooldown;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        currentSpeed = 0f;
        currentNitro = nitroCapacity;
    }

    void Start()
    {
        playerCar = Object.FindFirstObjectByType<PlayerCarController>();
        BuildRivalSupercarBody();
    }

    void BuildRivalSupercarBody()
    {
        rivalRig = SupercarMeshBuilder.Build(transform, rivalColor, Color.white, rivalColor, false, vehicleKind);
        leftExhaust = rivalRig.leftExhaustFlame;
        rightExhaust = rivalRig.rightExhaustFlame;
        headlightL = rivalRig.headlightL;
        headlightR = rivalRig.headlightR;
        underglowLight = rivalRig.underglowLight;
    }

    void EnsureCumulativeDistances()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        if (cumulativeWaypointDistances != null && cumulativeWaypointDistances.Length == waypoints.Length)
            return;

        cumulativeWaypointDistances = new float[waypoints.Length];
        cumulativeWaypointDistances[0] = 0f;
        float total = 0f;
        for (int i = 1; i < waypoints.Length; i++)
        {
            total += Vector3.Distance(new Vector3(waypoints[i - 1].x, 0f, waypoints[i - 1].z), new Vector3(waypoints[i].x, 0f, waypoints[i].z));
            cumulativeWaypointDistances[i] = total;
        }
        total += Vector3.Distance(new Vector3(waypoints[waypoints.Length - 1].x, 0f, waypoints[waypoints.Length - 1].z), new Vector3(waypoints[0].x, 0f, waypoints[0].z));
        totalCircuitLength = total;
    }

    public float GetProgressDistance(Vector3 position, int wpIdx)
    {
        EnsureCumulativeDistances();
        if (cumulativeWaypointDistances == null || cumulativeWaypointDistances.Length == 0)
            return 0f;

        int idx = Mathf.Clamp(wpIdx, 0, waypoints.Length - 1);
        float baseDist = cumulativeWaypointDistances[idx];
        float distToTarget = Vector3.Distance(new Vector3(position.x, 0f, position.z), new Vector3(waypoints[idx].x, 0f, waypoints[idx].z));
        return Mathf.Max(0f, baseDist - distToTarget);
    }

    public void ResetRival(Vector3 startPos, Quaternion startRot)
    {
        waypointIndex = (waypoints != null && waypoints.Length > 1) ? 1 : 0;
        currentSpeed = 0f;
        TrackProgressDistance = 0f;
        LapCount = 0;
        crashSpinTimer = 0f;
        madMaxAttackCooldown = Random.Range(2.5f, 5.0f);
        currentNitro = nitroCapacity;
        isBoosting = false;
        nitroCooldown = 0.5f; // Ready for rocket launch!
        transform.SetPositionAndRotation(startPos, startRot);
        UpdateExhaustGlow(false);
    }

    void FixedUpdate()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        EnsureCumulativeDistances();

        // Hold on starting grid during 3-2-1 countdown
        if (playerCar != null && !playerCar.controlsEnabled)
        {
            currentSpeed = 0f;
            isBoosting = false;
            UpdateExhaustGlow(false);
            return;
        }

        // Handle Takedown / Crash spin-out so player can smash opponents and keep going!
        if (crashSpinTimer > 0f)
        {
            crashSpinTimer -= Time.fixedDeltaTime;
            currentSpeed = Mathf.MoveTowards(currentSpeed, 6f, 38f * Time.fixedDeltaTime);
            if (rivalRig != null && rivalRig.stuntVisualRoot != null)
                rivalRig.stuntVisualRoot.Rotate(0f, 540f * Time.fixedDeltaTime, 0f, Space.Self);
            rb.MovePosition(rb.position + transform.forward * currentSpeed * Time.fixedDeltaTime);
            if (crashSpinTimer <= 0f && rivalRig != null && rivalRig.stuntVisualRoot != null)
                rivalRig.stuntVisualRoot.localRotation = Quaternion.identity;
            return;
        }

        // Mad Max AI special attacks (Biker kick + swarm, Keke kick + bottle, Danfo conductor toss)
        if (AbujaRush.Racing.AbujaRaceCategoryState.IsMadMax && playerCar != null)
        {
            madMaxAttackCooldown -= Time.fixedDeltaTime;
            float dPlayer = Vector3.Distance(transform.position, playerCar.transform.position);
            if (madMaxAttackCooldown <= 0f && dPlayer < 26f)
            {
                madMaxAttackCooldown = Random.Range(4.5f, 8.0f);
                if (vehicleKind == VehicleKind.Superbike)
                {
                    if (dPlayer < 4.5f)
                        playerCar.ApplyMadMaxHit((playerCar.transform.position - transform.position).normalized * 7.5f);
                    else
                        AbujaRush.Racing.AbujaSwarmBiker.SpawnSwarm(gameObject, transform.position, transform.rotation, waypoints, waypointIndex);
                }
                else if (vehicleKind == VehicleKind.KekeNapep)
                {
                    Vector3 aim = (playerCar.transform.position - transform.position).normalized;
                    AbujaRush.Racing.AbujaThrownProjectile.Spawn(gameObject, transform.position + Vector3.up * 1.1f + aim * 1.5f, aim, true);
                }
                else if (vehicleKind == VehicleKind.DanfoBus)
                {
                    Vector3 aim = (playerCar.transform.position - transform.position).normalized;
                    AbujaRush.Racing.AbujaThrownProjectile.Spawn(gameObject, transform.position + Vector3.up * 1.2f + aim * 1.8f, aim, false);
                }
            }
            if (rivalRig != null && rivalRig.attackLimbTransform != null)
            {
                float pulse = (madMaxAttackCooldown > 4.0f) ? Mathf.Sin(Time.time * 18f) * 38f : 0f;
                rivalRig.attackLimbTransform.localRotation = Quaternion.Euler(pulse, 0f, pulse * 0.5f);
            }
        }

        Vector3 target = waypoints[waypointIndex];
        Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
        Vector3 direction = flatTarget - transform.position;

        // Smooth racing waypoint advancement (12m apex radius along dense spline)
        if (direction.magnitude < 12.0f)
        {
            int nextWp = (waypointIndex + 1) % waypoints.Length;
            if (nextWp == 0 && waypointIndex == waypoints.Length - 1)
                LapCount++;
            waypointIndex = nextWp;
            target = waypoints[waypointIndex];
            flatTarget = new Vector3(target.x, transform.position.y, target.z);
            direction = flatTarget - transform.position;
        }

        TrackProgressDistance = GetProgressDistance(transform.position, waypointIndex);

        // --- AGGRESSIVE ASPHALT AI LOGIC (Difficulty + Personality) ---
        float diffMult = ActiveDifficulty == DifficultyLevel.Easy ? 0.84f : (ActiveDifficulty == DifficultyLevel.Hard ? 1.14f : 1.0f);
        float persMult = personality == DriverPersonality.Sprinter ? 1.04f :
                         personality == DriverPersonality.ApexCarver ? 1.02f :
                         personality == DriverPersonality.NitroSpecialist ? 0.99f :
                         personality == DriverPersonality.AggressiveBlocker ? 1.01f : 1.0f;
        float targetSpeed = speed * diffMult * persMult;
        float distToPlayer = playerCar != null ? Vector3.Distance(transform.position, playerCar.transform.position) : 999f;
        float playerProgress = RaceProgressTracker.CurrentPlayerProgressDistance;
        float delta = TrackProgressDistance - playerProgress;

        // 1. Slipstream & Drafting Boost: If directly behind player, catch air pocket!
        if (playerCar != null && delta < 0f && delta > -30f && distToPlayer < 28f)
        {
            Vector3 toPlayer = (playerCar.transform.position - transform.position).normalized;
            if (Vector3.Dot(transform.forward, toPlayer) > 0.85f)
            {
                targetSpeed *= 1.14f; // Slipstream acceleration
                currentNitro = Mathf.Min(nitroCapacity, currentNitro + Time.fixedDeltaTime * 1.2f);
            }
        }

        // 2. Tactical Overtaking / Blocking Lane Shifts
        laneChangeTimer -= Time.fixedDeltaTime;
        if (laneChangeTimer <= 0f)
        {
            laneChangeTimer = personality == DriverPersonality.ApexCarver ? Random.Range(1.2f, 2.2f) : Random.Range(1.8f, 3.2f);
            if (distToPlayer < 22f && delta < 5f)
            {
                targetLateralOffset = (transform.position.x < playerCar.transform.position.x) ? -3.8f : 3.8f;
            }
            else if (personality == DriverPersonality.AggressiveBlocker && distToPlayer < 20f && delta > 1f && delta < 14f && playerCar != null)
            {
                // Defend inside line smoothly without slamming
                Vector3 localP = transform.InverseTransformPoint(playerCar.transform.position);
                targetLateralOffset = Mathf.Clamp(localP.x, -3.2f, 3.2f);
            }
            else
            {
                targetLateralOffset = 0f;
            }
        }
        lateralOffset = Mathf.Clamp(Mathf.MoveTowards(lateralOffset, targetLateralOffset, 8.0f * Time.fixedDeltaTime), -5.5f, 5.5f);

        // 3. Dynamic Nitro Burn: Burn nitro when trailing, launching, or on straights!
        nitroCooldown -= Time.fixedDeltaTime;
        bool wantsNitro = false;
        float nitroThresh = personality == DriverPersonality.NitroSpecialist ? 0.35f : 0.8f;

        if (TrackProgressDistance < 220f && currentNitro > 0.5f)
            wantsNitro = true;
        else if (delta < -8f && currentNitro > nitroThresh && nitroCooldown <= 0f)
            wantsNitro = true;
        else if (Mathf.Abs(delta) < 18f && currentNitro > 1.2f && nitroCooldown <= 0f)
            wantsNitro = true;
        else if (direction.magnitude > 50f && currentNitro > 2.0f && nitroCooldown <= 0f)
            wantsNitro = true;

        if (wantsNitro && currentNitro > 0.2f)
        {
            isBoosting = true;
            currentNitro -= Time.fixedDeltaTime * (personality == DriverPersonality.NitroSpecialist ? 0.90f : 1.15f);
            targetSpeed = nitroMaxSpeed * diffMult;
            if (currentNitro <= 0.2f)
            {
                nitroCooldown = ActiveDifficulty == DifficultyLevel.Hard ? Random.Range(1.5f, 2.6f) : Random.Range(2.5f, 4.0f);
            }
        }
        else
        {
            isBoosting = false;
            currentNitro = Mathf.Min(nitroCapacity, currentNitro + Time.fixedDeltaTime * 0.45f);
        }

        // Rivals NEVER slow down when ahead! They push hard to defend the lead!
        if (delta > 0f)
        {
            targetSpeed = Mathf.Max(speed * diffMult * persMult, targetSpeed);
        }

        float effectiveAccel = (isBoosting ? (acceleration * 1.6f) : acceleration) * diffMult;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, effectiveAccel * Time.fixedDeltaTime);

        // Steer towards target waypoint with dynamic lateral lane offset
        Vector3 rightVec = Vector3.Cross(Vector3.up, direction.normalized);
        Vector3 steeringTarget = flatTarget + rightVec * lateralOffset;
        Vector3 finalDir = (steeringTarget - transform.position).normalized;

        if (finalDir.sqrMagnitude > 0.001f)
        {
            float effTurn = turnSpeed * (personality == DriverPersonality.ApexCarver ? 1.2f : 1.0f);
            Quaternion desiredRotation = Quaternion.LookRotation(finalDir, Vector3.up);
            Quaternion nextRot = Quaternion.Slerp(rb.rotation, desiredRotation, effTurn * Time.fixedDeltaTime);
            Quaternion flatRot = Quaternion.Euler(0f, nextRot.eulerAngles.y, 0f);
            rb.MoveRotation(flatRot);
        }

        // Apply smooth high-speed forward movement and vertical terrain/flyover tracking
        Vector3 newPos = rb.position + (transform.forward * currentSpeed * Time.fixedDeltaTime);
        float roadY = (PlayerCarController.IsCorridorMode ? 0f : RaceWorldBuilder.GetRoadSurfaceY(newPos.x, newPos.z, 0f)) + 0.67f;
        float prevY = rb.position.y;
        newPos.y = Mathf.MoveTowards(prevY, roadY, 18.0f * Time.fixedDeltaTime);

        // Off-track recovery: if pushed > 28m off spline or dropped below terrain, recover smoothly to road centerline
        float offTrackDist = Vector2.Distance(new Vector2(newPos.x, newPos.z), new Vector2(target.x, target.z));
        if (offTrackDist > 36f && direction.magnitude > 36f && waypoints.Length > 1)
        {
            Vector3 prevWp = waypoints[(waypointIndex - 1 + waypoints.Length) % waypoints.Length];
            Vector3 seg = flatTarget - new Vector3(prevWp.x, flatTarget.y, prevWp.z);
            if (seg.sqrMagnitude > 1f)
            {
                float proj = Mathf.Clamp01(Vector3.Dot(newPos - prevWp, seg) / seg.sqrMagnitude);
                Vector3 closest = Vector3.Lerp(prevWp, target, proj);
                if (Vector2.Distance(new Vector2(newPos.x, newPos.z), new Vector2(closest.x, closest.z)) > 26f)
                {
                    float recY = (PlayerCarController.IsCorridorMode ? 0f : RaceWorldBuilder.GetRoadSurfaceY(closest.x, closest.z, 0f)) + 0.67f;
                    newPos = new Vector3(closest.x, recY, closest.z);
                    currentSpeed = Mathf.Min(currentSpeed, 22f);
                }
            }
        }
        rb.MovePosition(newPos);

        if (rivalRig != null && rivalRig.stuntVisualRoot != null && currentSpeed > 2f)
        {
            float slopePitch = Mathf.Clamp(-((newPos.y - prevY) / Mathf.Max(0.05f, currentSpeed * Time.fixedDeltaTime)) * 35f, -14f, 14f);
            float bikeLean = vehicleKind == VehicleKind.Superbike
                ? Mathf.Clamp(-Vector3.SignedAngle(transform.forward, finalDir, Vector3.up) * 0.75f, -24f, 24f)
                : 0f;
            rivalRig.stuntVisualRoot.localRotation = Quaternion.Slerp(rivalRig.stuntVisualRoot.localRotation, Quaternion.Euler(slopePitch, 0f, bikeLean), 10f * Time.fixedDeltaTime);
        }

        SupercarMeshBuilder.AnimateWheels(rivalRig, currentSpeed, 0f, Time.fixedDeltaTime);
        UpdateExhaustGlow(isBoosting);
    }

    public void TriggerCrash(Vector3 impactDir)
    {
        if (crashSpinTimer > 0f) return;
        crashSpinTimer = 2.2f;
        currentSpeed = Mathf.Min(currentSpeed, 14f);
    }

    void UpdateExhaustGlow(bool boosting)
    {
        if (leftExhaust == null || rightExhaust == null)
            return;

        Vector3 targetScale = boosting ? new Vector3(0.22f, 0.42f, 0.22f) : Vector3.zero;
        leftExhaust.localScale = Vector3.Lerp(leftExhaust.localScale, targetScale, Time.deltaTime * 14f);
        rightExhaust.localScale = Vector3.Lerp(rightExhaust.localScale, targetScale, Time.deltaTime * 14f);
    }
}
