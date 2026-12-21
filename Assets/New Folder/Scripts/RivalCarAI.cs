using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class RivalCarAI : MonoBehaviour
{
    [Header("Competitive Asphalt Rival AI")]
    public Vector3[] waypoints;
    public float speed = 46f;              // Base high-speed racing (165 km/h)
    public float nitroMaxSpeed = 62f;      // Nitro surge speed (223 km/h)
    public float acceleration = 42f;       // Rapid punchy launch
    public float turnSpeed = 16f;          // Agile apex carving
    public Color rivalColor = Color.blue;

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
    public int CurrentWaypointIndex => waypointIndex;
    public bool IsBoosting => isBoosting;
    public float CurrentSpeedKmh => currentSpeed * 3.6f;

    private float[] cumulativeWaypointDistances;
    private float totalCircuitLength;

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
        rivalRig = SupercarMeshBuilder.Build(transform, rivalColor, Color.white, rivalColor, false);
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

        Vector3 target = waypoints[waypointIndex];
        Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
        Vector3 direction = flatTarget - transform.position;

        // Smooth racing waypoint advancement (12m apex radius along dense spline)
        if (direction.magnitude < 12.0f)
        {
            waypointIndex = (waypointIndex + 1) % waypoints.Length;
            target = waypoints[waypointIndex];
            flatTarget = new Vector3(target.x, transform.position.y, target.z);
            direction = flatTarget - transform.position;
        }

        TrackProgressDistance = GetProgressDistance(transform.position, waypointIndex);

        // --- AGGRESSIVE ASPHALT AI LOGIC ---
        float targetSpeed = speed;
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

        // 2. Tactical Overtaking Lane Shifts: Avoid crashing into player's rear, pull out to overtake!
        laneChangeTimer -= Time.fixedDeltaTime;
        if (laneChangeTimer <= 0f)
        {
            laneChangeTimer = Random.Range(1.8f, 3.2f);
            if (distToPlayer < 22f && delta < 5f)
            {
                // Pull out to left or right lane to slingshot past
                targetLateralOffset = (transform.position.x < playerCar.transform.position.x) ? -3.8f : 3.8f;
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

        // Launch burst off the starting grid
        if (TrackProgressDistance < 220f && currentNitro > 0.5f)
            wantsNitro = true;
        // Trailing behind player: burn nitro aggressively to catch up!
        else if (delta < -8f && currentNitro > 0.8f && nitroCooldown <= 0f)
            wantsNitro = true;
        // Challenging player for the lead: nitro sprint!
        else if (Mathf.Abs(delta) < 18f && currentNitro > 1.2f && nitroCooldown <= 0f)
            wantsNitro = true;
        // High-speed straightaway
        else if (direction.magnitude > 50f && currentNitro > 2.0f && nitroCooldown <= 0f)
            wantsNitro = true;

        if (wantsNitro && currentNitro > 0.2f)
        {
            isBoosting = true;
            currentNitro -= Time.fixedDeltaTime * 1.15f;
            targetSpeed = nitroMaxSpeed;
            if (currentNitro <= 0.2f)
            {
                nitroCooldown = Random.Range(2.5f, 4.0f);
            }
        }
        else
        {
            isBoosting = false;
            currentNitro = Mathf.Min(nitroCapacity, currentNitro + Time.fixedDeltaTime * 0.45f);
        }

        // Rivals NEVER slow down when ahead! They push 100% hard to defend the lead!
        if (delta > 0f)
        {
            targetSpeed = Mathf.Max(speed, targetSpeed);
        }

        float effectiveAccel = isBoosting ? (acceleration * 1.6f) : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, effectiveAccel * Time.fixedDeltaTime);

        // Steer towards target waypoint with dynamic lateral lane offset
        Vector3 rightVec = Vector3.Cross(Vector3.up, direction.normalized);
        Vector3 steeringTarget = flatTarget + rightVec * lateralOffset;
        Vector3 finalDir = (steeringTarget - transform.position).normalized;

        if (finalDir.sqrMagnitude > 0.001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(finalDir, Vector3.up);
            Quaternion nextRot = Quaternion.Slerp(rb.rotation, desiredRotation, turnSpeed * Time.fixedDeltaTime);
            Quaternion flatRot = Quaternion.Euler(0f, nextRot.eulerAngles.y, 0f);
            rb.MoveRotation(flatRot);
        }

        // Apply smooth high-speed forward movement and vertical terrain/flyover tracking
        Vector3 newPos = rb.position + (transform.forward * currentSpeed * Time.fixedDeltaTime);
        float roadY = RaceWorldBuilder.GetRoadSurfaceY(newPos.x, newPos.z, 0f) + 0.67f;
        float prevY = rb.position.y;
        newPos.y = Mathf.MoveTowards(prevY, roadY, 18.0f * Time.fixedDeltaTime);
        rb.MovePosition(newPos);

        if (rivalRig != null && rivalRig.stuntVisualRoot != null && currentSpeed > 2f)
        {
            float slopePitch = Mathf.Clamp(-((newPos.y - prevY) / Mathf.Max(0.05f, currentSpeed * Time.fixedDeltaTime)) * 35f, -14f, 14f);
            rivalRig.stuntVisualRoot.localRotation = Quaternion.Slerp(rivalRig.stuntVisualRoot.localRotation, Quaternion.Euler(slopePitch, 0f, 0f), 10f * Time.fixedDeltaTime);
        }

        SupercarMeshBuilder.AnimateWheels(rivalRig, currentSpeed, 0f, Time.fixedDeltaTime);
        UpdateExhaustGlow(isBoosting);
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
