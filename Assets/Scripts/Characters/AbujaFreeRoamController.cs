using UnityEngine;
using AbujaRush.Environment;

namespace AbujaRush.Characters
{
    public class AbujaFreeRoamController : MonoBehaviour
    {
        public static AbujaFreeRoamController Instance { get; private set; }

        public bool IsOnFoot { get; private set; }

        private PlayerCarController playerCar;
        private CameraFollow camFollow;
        private GameObject avatarRoot;
        private Transform leftArm, rightArm, leftLeg, rightLeg;
        private float walkCycle;
        private float verticalVel;
        private Vector3 lastTeleportReturnPos;
        private Quaternion lastTeleportReturnRot;
        private bool hasReturnLocation;

        public static AbujaFreeRoamController EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            GameObject go = GameObject.Find("AbujaFreeRoamController");
            if (go == null)
                go = new GameObject("AbujaFreeRoamController");
            Instance = go.GetComponent<AbujaFreeRoamController>() ?? go.AddComponent<AbujaFreeRoamController>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Update()
        {
            if (AbujaRaceChatManager.IsTypingChat || RaceProgressTracker.IsCareerMenuActive)
                return;

            if (playerCar == null)
                playerCar = FindFirstObjectByType<PlayerCarController>();
            if (camFollow == null)
                camFollow = FindFirstObjectByType<CameraFollow>();

            if (Input.GetKeyDown(KeyCode.E))
                ToggleVehicleEntryExit();

            // Free Roam quick district teleports (1: Central Area, 2: Maitama, 3: Jabi, Backspace: Return)
            // Disabled during active competitive races so players cannot cheat checkpoints.
            if (!IsCompetitiveRaceActive())
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) TeleportToLandmark("CentralArea", "CENTRAL AREA");
                else if (Input.GetKeyDown(KeyCode.Alpha2)) TeleportToLandmark("Maitama", "MAITAMA");
                else if (Input.GetKeyDown(KeyCode.Alpha3)) TeleportToLandmark("JabiLake", "JABI LAKE");
                else if (Input.GetKeyDown(KeyCode.Backspace) && hasReturnLocation) ReturnToPreviousLocation();
            }

            if (IsOnFoot && avatarRoot != null)
                UpdateThirdPersonMovement();
        }

        bool IsCompetitiveRaceActive()
        {
            RaceProgressTracker tracker = FindFirstObjectByType<RaceProgressTracker>();
            if (tracker == null) return false;
            return tracker.enabled && Time.timeScale > 0.1f && RaceProgressTracker.CurrentPlayerProgressDistance > 15f;
        }

        public void ToggleVehicleEntryExit()
        {
            if (playerCar == null)
                return;

            if (!IsOnFoot)
            {
                if (playerCar.SpeedKmh > 18f)
                {
                    AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#ffb703>SLOW DOWN TO EXIT VEHICLE</color>", 1.4f);
                    return;
                }
                ExitVehicle();
            }
            else
            {
                if (Vector3.Distance(avatarRoot.transform.position, playerCar.transform.position) > 5.5f)
                {
                    AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#ffb703>MOVE CLOSER TO CAR TO ENTER [E]</color>", 1.4f);
                    return;
                }
                EnterVehicle();
            }
        }

        void ExitVehicle()
        {
            EnsureAvatarCreated();
            IsOnFoot = true;
            playerCar.controlsEnabled = false;

            Vector3 exitPos = playerCar.transform.position - playerCar.transform.right * 2.1f;
            exitPos.y = RaceWorldBuilder.GetRoadSurfaceY(exitPos.x, exitPos.z, playerCar.transform.position.y) + 0.1f;
            avatarRoot.transform.SetPositionAndRotation(exitPos, playerCar.transform.rotation);
            avatarRoot.SetActive(true);
            verticalVel = 0f;

            if (camFollow != null)
                camFollow.target = avatarRoot.transform;

            AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#00e5ff>FREE ROAM ON FOOT</color> • WASD Move / Shift Run / [E] Enter Car", 2.2f);
        }

        void EnterVehicle()
        {
            IsOnFoot = false;
            if (avatarRoot != null)
                avatarRoot.SetActive(false);
            playerCar.controlsEnabled = true;

            if (camFollow != null)
                camFollow.target = playerCar.transform;

            AsphaltArcadeManager.Instance?.ShowArcadePopup("<color=#00e676>ENTERED VEHICLE</color>", 1.4f);
        }

        void UpdateThirdPersonMovement()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            bool run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float moveSpeed = run ? 8.5f : 4.2f;

            Transform camT = Camera.main != null ? Camera.main.transform : avatarRoot.transform;
            Vector3 fwd = camT.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = camT.right; right.y = 0f; right.Normalize();
            Vector3 move = (fwd * v + right * h);
            if (move.sqrMagnitude > 1f) move.Normalize();

            Vector3 pos = avatarRoot.transform.position + move * moveSpeed * Time.deltaTime;
            float groundY = RaceWorldBuilder.GetRoadSurfaceY(pos.x, pos.z, pos.y);
            verticalVel -= 18f * Time.deltaTime;
            pos.y += verticalVel * Time.deltaTime;
            if (pos.y <= groundY + 0.05f)
            {
                pos.y = groundY + 0.05f;
                verticalVel = 0f;
            }
            avatarRoot.transform.position = pos;

            if (move.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(move, Vector3.up);
                avatarRoot.transform.rotation = Quaternion.Slerp(avatarRoot.transform.rotation, targetRot, Time.deltaTime * 12f);
                walkCycle += Time.deltaTime * (run ? 14f : 8f);
            }
            else
            {
                walkCycle = Mathf.MoveTowards(walkCycle, 0f, Time.deltaTime * 8f);
            }

            float swing = move.sqrMagnitude > 0.01f ? Mathf.Sin(walkCycle) * 32f : 0f;
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.8f, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.8f, 0f, 0f);
        }

        public void TeleportToLandmark(string landmarkId, string displayName)
        {
            AbujaFullCityLoader loader = AbujaFullCityLoader.EnsureInstance();
            if (!loader.TryGetLandmarkPosition(landmarkId, out Vector3 dest))
                return;

            Transform activeT = IsOnFoot && avatarRoot != null ? avatarRoot.transform : (playerCar != null ? playerCar.transform : null);
            if (activeT == null)
                return;

            lastTeleportReturnPos = activeT.position;
            lastTeleportReturnRot = activeT.rotation;
            hasReturnLocation = true;

            Vector3 safePos = new Vector3(dest.x, loader.SampleDem(dest.x, dest.z) + (IsOnFoot ? 0.2f : 0.9f), dest.z);
            if (IsOnFoot && avatarRoot != null)
                avatarRoot.transform.position = safePos;
            else if (playerCar != null)
                playerCar.ResetCar(safePos, Quaternion.identity);

            AsphaltArcadeManager.Instance?.ShowArcadePopup($"<color=#00e5ff>TELEPORTED TO {displayName}</color> • [Backspace] Return", 2.0f);
        }

        public void ReturnToPreviousLocation()
        {
            if (!hasReturnLocation)
                return;
            if (IsOnFoot && avatarRoot != null)
                avatarRoot.transform.SetPositionAndRotation(lastTeleportReturnPos, lastTeleportReturnRot);
            else if (playerCar != null)
                playerCar.ResetCar(lastTeleportReturnPos, lastTeleportReturnRot);
            hasReturnLocation = false;
        }

        void EnsureAvatarCreated()
        {
            if (avatarRoot != null)
                return;

            avatarRoot = new GameObject("AbujaDriverAvatar");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material suitMat = new Material(lit) { color = new Color(0.05f, 0.42f, 0.24f) };
            Material skinMat = new Material(lit) { color = new Color(0.32f, 0.20f, 0.14f) };
            Material pantsMat = new Material(lit) { color = new Color(0.10f, 0.12f, 0.16f) };

            MakePart(avatarRoot.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.45f, 0.58f, 0.24f), suitMat);
            MakePart(avatarRoot.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.64f, 0f), new Vector3(0.28f, 0.30f, 0.28f), skinMat);
            leftArm = MakePart(avatarRoot.transform, "Arm_L", PrimitiveType.Cube, new Vector3(-0.30f, 1.12f, 0f), new Vector3(0.14f, 0.52f, 0.14f), suitMat);
            rightArm = MakePart(avatarRoot.transform, "Arm_R", PrimitiveType.Cube, new Vector3(0.30f, 1.12f, 0f), new Vector3(0.14f, 0.52f, 0.14f), suitMat);
            leftLeg = MakePart(avatarRoot.transform, "Leg_L", PrimitiveType.Cube, new Vector3(-0.12f, 0.45f, 0f), new Vector3(0.17f, 0.78f, 0.18f), pantsMat);
            rightLeg = MakePart(avatarRoot.transform, "Leg_R", PrimitiveType.Cube, new Vector3(0.12f, 0.45f, 0f), new Vector3(0.17f, 0.78f, 0.18f), pantsMat);
            avatarRoot.SetActive(false);
        }

        static Transform MakePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
