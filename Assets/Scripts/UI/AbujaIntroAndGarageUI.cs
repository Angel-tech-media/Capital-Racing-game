using UnityEngine;
using AbujaRush.Core;
using AbujaRush.Environment;
using AbujaRush.Vehicles;

namespace AbujaRush.UI
{
    public class AbujaIntroAndGarageUI : MonoBehaviour
    {
        public static AbujaIntroAndGarageUI Instance { get; private set; }

        public bool IsIntroPlaying { get; private set; }
        public bool IsGarageOpen { get; private set; }
        public bool IsCreditsOpen { get; private set; }

        private float introTimer;
        private const float IntroDuration = 10f;
        private Camera mainCam;
        private CameraFollow camFollow;
        private PlayerCarController playerCar;
        private VehicleProfileSO[] profiles;
        private int selectedVehicleIdx;

        public static AbujaIntroAndGarageUI EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            GameObject go = GameObject.Find("AbujaIntroAndGarageUI");
            if (go == null)
                go = new GameObject("AbujaIntroAndGarageUI");
            Instance = go.GetComponent<AbujaIntroAndGarageUI>() ?? go.AddComponent<AbujaIntroAndGarageUI>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            AbujaGameSettings.LoadAndApply();
            profiles = Resources.LoadAll<VehicleProfileSO>("");
            if (profiles == null || profiles.Length == 0)
            {
#if UNITY_EDITOR
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:VehicleProfileSO", new[] { "Assets/Data/Vehicles" });
                profiles = new VehicleProfileSO[guids.Length];
                for (int i = 0; i < guids.Length; i++)
                    profiles[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<VehicleProfileSO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]));
#endif
            }
        }

        public void StartAsoRockIntro()
        {
            mainCam = Camera.main;
            camFollow = FindFirstObjectByType<CameraFollow>();
            playerCar = FindFirstObjectByType<PlayerCarController>();
            if (mainCam == null) return;

            IsIntroPlaying = true;
            introTimer = 0f;
            if (camFollow != null) camFollow.enabled = false;
            AsphaltPostProcessManager.Instance?.SetCinematicDepthOfField(true);
        }

        public void StopAsoRockIntro()
        {
            IsIntroPlaying = false;
            if (camFollow != null) camFollow.enabled = true;
            AsphaltPostProcessManager.Instance?.SetCinematicDepthOfField(false);
        }

        public void ToggleGarage()
        {
            IsGarageOpen = !IsGarageOpen;
            if (IsGarageOpen) IsCreditsOpen = false;
        }

        void Update()
        {
            if (!AbujaRaceChatManager.IsTypingChat)
            {
                if (Input.GetKeyDown(KeyCode.G) && !IsIntroPlaying)
                {
                    IsGarageOpen = !IsGarageOpen;
                    if (IsGarageOpen) IsCreditsOpen = false;
                }
                if (Input.GetKeyDown(KeyCode.F9) && !IsIntroPlaying)
                {
                    IsCreditsOpen = !IsCreditsOpen;
                    if (IsCreditsOpen) IsGarageOpen = false;
                }
            }

            if (IsIntroPlaying && mainCam != null)
            {
                introTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(introTimer / IntroDuration);

                Vector3 asoPos = new Vector3(1200f, 320f, 1100f);
                if (AbujaFullCityLoader.Instance != null && AbujaFullCityLoader.Instance.TryGetLandmarkPosition("AsoRock", out Vector3 realAso))
                    asoPos = realAso + Vector3.up * 260f;

                Vector3 carPos = playerCar != null ? playerCar.transform.position : Vector3.zero;
                Vector3 p0 = asoPos + new Vector3(950f, 420f, 750f);
                Vector3 p1 = asoPos + new Vector3(-260f, 140f, -220f);
                Vector3 p2 = carPos + new Vector3(-35f, 18f, -45f);
                Vector3 p3 = carPos + new Vector3(0f, 3.2f, -6.5f);

                Vector3 camPos = CubicBezier(p0, p1, p2, p3, Mathf.SmoothStep(0f, 1f, t));
                mainCam.transform.position = camPos;
                Vector3 lookTarget = Vector3.Lerp(asoPos, carPos + Vector3.up * 1.1f, Mathf.SmoothStep(0.35f, 0.95f, t));
                mainCam.transform.LookAt(lookTarget);

                if (t >= 1f || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                    StopAsoRockIntro();
            }
        }

        static Vector3 CubicBezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        void OnGUI()
        {
            if (IsIntroPlaying)
            {
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(introTimer / 1.5f));
                GUIStyle title = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(0, 36, Screen.width, 54), "ABUJA RUSH", title);
                GUIStyle sub = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(0, 86, Screen.width, 28), "ASO ROCK AERIAL FLYOVER  •  PRESS [SPACE] TO SKIP", sub);
                GUI.color = Color.white;
                return;
            }

            if (IsGarageOpen)
                DrawGarageWindow();
            else if (IsCreditsOpen)
                DrawCreditsWindow();
        }

        void DrawGarageWindow()
        {
            Rect r = new Rect(Screen.width * 0.5f - 230f, 90f, 460f, 360f);
            GUI.color = new Color(0.05f, 0.08f, 0.14f, 0.95f);
            GUI.Box(r, "");
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 24));
            GUILayout.Label("<b>ABUJA RUSH GARAGE & SETTINGS [G]</b>");
            if (profiles != null && profiles.Length > 0)
            {
                VehicleProfileSO p = profiles[selectedVehicleIdx % profiles.Length];
                if (p != null)
                {
                    GUILayout.Label($"Vehicle: <b>{p.vehicleName}</b> ({p.manufacturer} • {p.vehicleClass})");
                    GUILayout.Label($"Top Speed: {p.maxSpeed * 3.6f:F0} km/h  |  Nitro: {p.nitroMaxSpeed * 3.6f:F0} km/h");
                    GUILayout.Label($"Accel: {p.acceleration:F0}  |  Handling: {p.steeringSpeed:F0}  |  Nitro Cap: {p.nitroCapacity:F1}s");
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("< Prev Car")) { selectedVehicleIdx = (selectedVehicleIdx - 1 + profiles.Length) % profiles.Length; ApplySelectedProfile(); }
                    if (GUILayout.Button("Apply Car")) ApplySelectedProfile();
                    if (GUILayout.Button("Next Car >")) { selectedVehicleIdx = (selectedVehicleIdx + 1) % profiles.Length; ApplySelectedProfile(); }
                    GUILayout.EndHorizontal();
                }
            }
            else
            {
                GUILayout.Label("Vehicle profiles loaded from Assets/Data/Vehicles/.");
            }

            GUILayout.Space(10);
            GUILayout.Label($"<b>Graphics Preset:</b> {AbujaGameSettings.ActivePreset}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("LOW")) AbujaGameSettings.ApplyGraphicsPreset(AbujaGameSettings.GraphicsPreset.Low);
            if (GUILayout.Button("MEDIUM")) AbujaGameSettings.ApplyGraphicsPreset(AbujaGameSettings.GraphicsPreset.Medium);
            if (GUILayout.Button("HIGH")) AbujaGameSettings.ApplyGraphicsPreset(AbujaGameSettings.GraphicsPreset.High);
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label($"Touch Sensitivity: {AbujaGameSettings.TouchSensitivity:F2}x");
            float newSens = GUILayout.HorizontalSlider(AbujaGameSettings.TouchSensitivity, 0.5f, 2.0f);
            if (!Mathf.Approximately(newSens, AbujaGameSettings.TouchSensitivity))
                AbujaGameSettings.SetTouchSensitivity(newSens);

            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Aso Rock Intro")) { IsGarageOpen = false; StartAsoRockIntro(); }
            if (GUILayout.Button("Data Credits [F9]")) { IsGarageOpen = false; IsCreditsOpen = true; }
            if (GUILayout.Button("Close")) IsGarageOpen = false;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void ApplySelectedProfile()
        {
            if (profiles == null || profiles.Length == 0) return;
            if (playerCar == null) playerCar = FindFirstObjectByType<PlayerCarController>();
            VehicleProfileSO p = profiles[selectedVehicleIdx % profiles.Length];
            if (playerCar != null && p != null)
                playerCar.ApplyVehicleProfile(p);
        }

        void DrawCreditsWindow()
        {
            Rect r = new Rect(Screen.width * 0.5f - 250f, 110f, 500f, 270f);
            GUI.color = new Color(0.05f, 0.08f, 0.14f, 0.95f);
            GUI.Box(r, "");
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 12, r.width - 28, r.height - 24));
            GUILayout.Label("<b>ABUJA RUSH — DATA LICENSING & CREDITS [F9]</b>");
            GUILayout.Label("• Map & Roads: © OpenStreetMap contributors (ODbL 1.0)");
            GUILayout.Label("• Elevation / Topography: Copernicus DEM GLO-30 (ESA / AWS)");
            GUILayout.Label("• Building Footprints: Google Open Buildings v3 (CC BY-4.0)");
            GUILayout.Label("• Satellite Imagery: Sentinel-2 Cloudless (EOX) / Esri World Imagery");
            GUILayout.Label("• Engine & Rendering: Unity 6 URP 17.3 (Original Procedural Shaders)");
            GUILayout.Space(12);
            if (GUILayout.Button("Close")) IsCreditsOpen = false;
            GUILayout.EndArea();
        }
    }
}
