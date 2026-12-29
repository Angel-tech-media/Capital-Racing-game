using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Targets")]
    public Transform target;
    public KeyCode switchViewKey = KeyCode.C;

    [Header("Third Person Chase Settings")]
    public Vector3 thirdPersonOffset = new Vector3(0f, 2.35f, -5.8f);
    public float thirdPersonSmoothSpeed = 14f;
    public float thirdPersonRotationSmooth = 16f;
    public float speedPullbackDistance = 0.8f;

    [Header("First Person Settings")]
    public Vector3 firstPersonOffset = new Vector3(0f, 0.95f, 1.25f);
    public float firstPersonSmoothSpeed = 18f;

    [Header("Dynamic FOV Settings")]
    public float baseFOV = 60f;
    public float maxSpeedFOV = 73f;
    public float nitroFOVBoost = 10f;
    public float fovSmoothSpeed = 6f;

    [Header("Camera Shake Settings")]
    public float nitroShakeIntensity = 0.06f;
    public float driftShakeIntensity = 0.035f;

    private Camera cam;
    private PlayerCarController playerController;
    private bool firstPersonView;
    private int cameraMode; // 0 = Chase, 1 = Cockpit, 2 = Hood/Bumper
    public bool IsCockpitMode => cameraMode == 1;
    private float currentFOV;
    private float currentYaw;
    private float currentHeight;
    private float currentPullback;
    private float shakeTimer;
    private bool initialized;

    void Awake()
    {
        cam = GetComponent<Camera>();
        currentFOV = cam != null ? cam.fieldOfView : baseFOV;

        if (thirdPersonOffset.y >= 4.5f || thirdPersonOffset.z <= -7.5f)
        {
            thirdPersonOffset = new Vector3(0f, 2.35f, -5.8f);
        }
    }

    void Start()
    {
        FindTargetIfNull();
        if (target != null)
        {
            currentYaw = target.eulerAngles.y;
            currentHeight = target.position.y + thirdPersonOffset.y;
            initialized = true;
        }
    }

    void Update()
    {
        if (!AbujaRaceChatManager.IsTypingChat && Input.GetKeyDown(switchViewKey))
            ToggleCameraView();

        UpdateDynamicFOV();
    }

    void LateUpdate()
    {
        if (target == null)
        {
            FindTargetIfNull();
            if (target == null)
                return;
        }

        if (!initialized)
        {
            currentYaw = target.eulerAngles.y;
            currentHeight = target.position.y + thirdPersonOffset.y;
            initialized = true;
        }

        if (cameraMode == 1)
            UpdateCockpitView();
        else if (cameraMode == 2)
            UpdateFirstPersonView();
        else if (cameraMode == 3)
            UpdateAerialView();
        else
            UpdateThirdPersonView();

        ApplyCameraShake();
    }

    void FindTargetIfNull()
    {
        if (target != null)
        {
            if (playerController == null)
                playerController = target.GetComponent<PlayerCarController>();
            return;
        }

        PlayerCarController player = Object.FindFirstObjectByType<PlayerCarController>();
        if (player != null)
        {
            target = player.transform;
            playerController = player;
        }
    }

    private float currentRoll;
    private float currentDriftSideOffset;
    private float knockdownZoomTimer;
    private float impactShakeTimer;
    private float impactShakeAmount;

    public void SnapToTarget()
    {
        FindTargetIfNull();
        if (target == null) return;
        currentYaw = target.eulerAngles.y;
        currentHeight = target.position.y + thirdPersonOffset.y;
        currentPullback = 0f;
        currentRoll = 0f;
        currentDriftSideOffset = 0f;
        initialized = true;
        Quaternion yawRot = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 offset = yawRot * thirdPersonOffset;
        transform.position = new Vector3(target.position.x + offset.x, currentHeight, target.position.z + offset.z);
        Vector3 lookPoint = target.position + (yawRot * Vector3.forward * 4.5f) + Vector3.up * 0.95f;
        transform.LookAt(lookPoint);
    }

    public void ToggleCameraView()
    {
        cameraMode = (cameraMode + 1) % 4;
        firstPersonView = (cameraMode == 1 || cameraMode == 2);
        string modeName = cameraMode == 0 ? "CHASE" : (cameraMode == 1 ? "COCKPIT" : (cameraMode == 2 ? "HOOD" : "AERIAL"));
        AsphaltArcadeManager.Instance?.ShowArcadePopup($"<color=#00e5ff>CAMERA:</color> <color=#ffffff><b>{modeName}</b></color>", 1.2f);
    }

    public void TriggerKnockdownCamera(float duration = 0.65f)
    {
        knockdownZoomTimer = Mathf.Max(knockdownZoomTimer, duration);
    }

    public void TriggerImpactShake(float intensity = 0.22f, float duration = 0.45f)
    {
        impactShakeAmount = intensity;
        impactShakeTimer = duration;
    }

    void UpdateDynamicFOV()
    {
        if (cam == null)
            return;

        if (knockdownZoomTimer > 0f)
            knockdownZoomTimer = Mathf.MoveTowards(knockdownZoomTimer, 0f, Time.unscaledDeltaTime);

        float speedRatio = 0f;
        bool isNitro = false;
        bool isShockwave = false;

        if (playerController != null)
        {
            speedRatio = Mathf.Clamp01(playerController.ForwardSpeed / playerController.maxSpeed);
            isNitro = playerController.IsNitroActive;
            isShockwave = playerController.IsShockwaveActive;
        }

        float targetFOV = Mathf.Lerp(baseFOV, maxSpeedFOV, speedRatio);
        if (isShockwave)
            targetFOV += nitroFOVBoost * 1.65f;
        else if (isNitro)
            targetFOV += nitroFOVBoost;

        if (knockdownZoomTimer > 0f)
            targetFOV -= 6.5f;

        currentFOV = Mathf.Lerp(currentFOV, targetFOV, fovSmoothSpeed * Time.deltaTime);
        cam.fieldOfView = currentFOV;
    }

    void UpdateThirdPersonView()
    {
        float speedRatio = 0f;
        bool isNitro = false;
        bool isShockwave = false;
        bool isDrifting = false;
        float steerNorm = 0f;

        if (playerController != null)
        {
            speedRatio = Mathf.Clamp01(playerController.ForwardSpeed / playerController.maxSpeed);
            isNitro = playerController.IsNitroActive;
            isShockwave = playerController.IsShockwaveActive;
            isDrifting = playerController.IsDrifting;
            steerNorm = playerController.SmoothedSteering;
        }

        float targetPullback = speedRatio * speedPullbackDistance + (isShockwave ? 0.85f : (isNitro ? 0.45f : 0f));
        currentPullback = Mathf.Lerp(currentPullback, targetPullback, 6f * Time.deltaTime);

        // Smoothly follow the car's horizontal yaw angle without world-position lag
        float targetYaw = target.eulerAngles.y;
        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, thirdPersonRotationSmooth * Time.deltaTime);

        // Asphalt Dutch roll bank & drift swing-out
        float targetRoll = -steerNorm * (isDrifting ? 3.8f : 2.1f) * Mathf.Max(0.25f, speedRatio);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, 7f * Time.deltaTime);

        float targetSideSwing = isDrifting ? (-steerNorm * 0.85f) : (-steerNorm * 0.25f * speedRatio);
        currentDriftSideOffset = Mathf.Lerp(currentDriftSideOffset, targetSideSwing, 5f * Time.deltaTime);

        Quaternion yawRotation = Quaternion.Euler(0f, currentYaw, 0f);
        float targetY = target.position.y + thirdPersonOffset.y + currentPullback * 0.12f;
        currentHeight = Mathf.Lerp(currentHeight, targetY, thirdPersonSmoothSpeed * Time.deltaTime);

        Vector3 horizontalOffset = yawRotation * new Vector3(thirdPersonOffset.x + currentDriftSideOffset, 0f, thirdPersonOffset.z - currentPullback);
        transform.position = new Vector3(
            target.position.x + horizontalOffset.x,
            currentHeight,
            target.position.z + horizontalOffset.z
        );

        // Look steadily ahead along the car's heading with dynamic Dutch roll
        Vector3 lookPoint = target.position + (yawRotation * Vector3.forward * 4.5f) + Vector3.up * 0.95f;
        Quaternion lookRot = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
        transform.rotation = lookRot * Quaternion.Euler(0f, 0f, currentRoll);
    }

    void UpdateCockpitView()
    {
        Transform anchor = playerController != null ? playerController.CockpitCameraAnchor : null;
        if (anchor != null)
        {
            transform.position = anchor.position;
            float headRoll = playerController != null ? -playerController.SmoothedSteering * 2.2f : 0f;
            transform.rotation = anchor.rotation * Quaternion.Euler(0f, 0f, headRoll);
            return;
        }
        UpdateFirstPersonView();
    }

    void UpdateFirstPersonView()
    {
        transform.position = target.position + target.rotation * firstPersonOffset;
        transform.rotation = Quaternion.LookRotation(target.forward, Vector3.up);
    }

    void UpdateAerialView()
    {
        Quaternion yawRot = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
        Vector3 desiredPos = target.position + yawRot * new Vector3(0f, 24f, -18f);
        transform.position = Vector3.Lerp(transform.position, desiredPos, 10f * Time.deltaTime);
        Vector3 lookTarget = target.position + yawRot * Vector3.forward * 16f;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookTarget - transform.position, Vector3.up), 10f * Time.deltaTime);
    }

    void ApplyCameraShake()
    {
        if (playerController == null)
            return;

        float targetShake = 0f;
        if (playerController.IsShockwaveActive)
            targetShake = nitroShakeIntensity * 1.55f;
        else if (playerController.IsNitroActive)
            targetShake = nitroShakeIntensity;
        else if (playerController.IsDrifting || playerController.IsSpinning360)
            targetShake = driftShakeIntensity;

        if (impactShakeTimer > 0f)
        {
            impactShakeTimer -= Time.unscaledDeltaTime;
            targetShake = Mathf.Max(targetShake, impactShakeAmount);
        }

        if (targetShake > 0.001f)
        {
            shakeTimer += Time.unscaledDeltaTime * 38f;
            float shakeX = (Mathf.PerlinNoise(shakeTimer, 0f) - 0.5f) * 2f * targetShake;
            float shakeY = (Mathf.PerlinNoise(0f, shakeTimer) - 0.5f) * 2f * targetShake;

            transform.position += transform.right * shakeX + transform.up * shakeY;
        }
    }
}
