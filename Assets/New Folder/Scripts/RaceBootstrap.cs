using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RaceBootstrap : MonoBehaviour
{
    public struct CheckpointDef
    {
        public Vector3 position;
        public float rotationY;
        public string districtName;
        public CheckpointDef(Vector3 p, float r, string d)
        {
            position = p;
            rotationY = r;
            districtName = d;
        }
    }

    public enum RaceCourseMode
    {
        JabiLakeSprint_1_57KM,
        AbujaCBDSprint_1_65KM,
        AbujaGrandCircuit_7_02KM,
        BanexToKadoSprint,
        LifeCampRoundaboutDrift
    }

    public static RaceCourseMode ActiveCourseMode = RaceCourseMode.AbujaGrandCircuit_7_02KM;
    public static bool AutoStartFromCorridor = false;

    public static Vector3 LifeCampLoopCenter = new Vector3(-1450f, 0.75f, 1950f);
    public const float LifeCampLoopRadiusX = 205f;
    public const float LifeCampLoopRadiusZ = 165f;
    public static Vector3 LifeCampStartPos = LifeCampLoopCenter + new Vector3(0f, 0f, -LifeCampLoopRadiusZ);
    public static Quaternion LifeCampStartRot = Quaternion.Euler(0f, 90f, 0f);
    public static float LifeCampDriftLengthMeters = 1175f;

    public static CheckpointDef[] LifeCampDriftCheckpoints = new CheckpointDef[]
    {
        new CheckpointDef(LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX, 0f, 0f), 0f, "SHEHU YAR'ADUA WAY EAST APEX"),
        new CheckpointDef(LifeCampLoopCenter + new Vector3(0f, 0f, LifeCampLoopRadiusZ), -90f, "LIFE CAMP NORTH CURVE"),
        new CheckpointDef(LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX, 0f, 0f), 180f, "OLD GWARINPA ROAD WEST APEX"),
        new CheckpointDef(LifeCampStartPos, 90f, "RING ROAD 2 SOUTH GATE")
    };

    public static Vector3[] LifeCampDriftWaypoints = new Vector3[]
    {
        LifeCampStartPos,
        LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX * 0.72f, 0f, -LifeCampLoopRadiusZ * 0.72f),
        LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX, 0f, 0f),
        LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX * 0.72f, 0f, LifeCampLoopRadiusZ * 0.72f),
        LifeCampLoopCenter + new Vector3(0f, 0f, LifeCampLoopRadiusZ),
        LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX * 0.72f, 0f, LifeCampLoopRadiusZ * 0.72f),
        LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX, 0f, 0f),
        LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX * 0.72f, 0f, -LifeCampLoopRadiusZ * 0.72f),
        LifeCampStartPos
    };

    public static Vector3 BanexKadoStartPos = new Vector3(-320f, 5.80f, 1150f);
    public static Quaternion BanexKadoStartRot = Quaternion.Euler(0f, -25.0f, 0f);
    public static float BanexKadoLengthMeters = 1350f;
    public static string BanexKadoTitle = "BANEX JUNCTION TO KADO SPRINT (1.35 KM)";

    public static CheckpointDef[] BanexKadoCheckpoints = new CheckpointDef[]
    {
        new CheckpointDef(new Vector3(-460f, 0.75f, 1440f), -25.0f, "BANEX PLAZA & WUSE 2 (0.33 KM)"),
        new CheckpointDef(new Vector3(-640f, 0.75f, 1740f), -35.0f, "MURTALA MOHAMMED EXPWY (0.68 KM)"),
        new CheckpointDef(new Vector3(-810f, 5.80f, 1980f), -45.0f, "GWARINPA FLYOVER (1.05 KM)"),
        new CheckpointDef(new Vector3(-950f, 1.20f, 2100f), -130.0f, "GWARINPA 1ST AVE FINISH (1.35 KM)")
    };

    public static Vector3[] BanexKadoRivalWaypoints = new Vector3[]
    {
        new Vector3(-320f, 5.80f, 1150f),
        new Vector3(-460f, 0.75f, 1440f),
        new Vector3(-640f, 0.75f, 1740f),
        new Vector3(-810f, 5.80f, 1980f),
        new Vector3(-950f, 1.20f, 2100f)
    };



    // --- COURSE 1: JABI LAKE WATERFRONT SPRINT ---
    public static Vector3 JabiSprintStartPos = new Vector3(-1120f, 0.75f, 1960f);
    public static Quaternion JabiSprintStartRot = Quaternion.Euler(0f, -165.0f, 0f);
    public static float JabiSprintLengthMeters = 1920f;
    public static string JabiSprintTitle = "JABI LAKE WATERFRONT SPRINT (1.92 KM)";

    public static CheckpointDef[] JabiSprintCheckpoints = new CheckpointDef[]
    {
        new CheckpointDef(new Vector3(-1210.0f, 0.75f, 1620.0f), 172.0f, "JABI NORTH EMBANKMENT (0.35 KM)"),
        new CheckpointDef(new Vector3(-1220.0f, 1.20f, 1250.0f), 172.0f, "JABI LAKE WATERFRONT & MALL (0.72 KM)"),
        new CheckpointDef(new Vector3(-1080.0f, 1.20f, 750.0f), 164.0f, "AIRPORT JUNCTION (JABI HUB) (1.24 KM)"),
        new CheckpointDef(new Vector3(-820.0f, 5.80f, 120.0f), 156.0f, "WUYE / NATIONAL STADIUM FINISH (1.92 KM)")
    };

    public static Vector3[] JabiSprintRivalWaypoints = new Vector3[]
    {
        new Vector3(-1120.0f, 0.75f, 1960.0f),
        new Vector3(-1210.0f, 0.75f, 1620.0f),
        new Vector3(-1220.0f, 0.75f, 1250.0f),
        new Vector3(-1080.0f, 0.75f, 750.0f),
        new Vector3(-960.0f, 0.75f, 430.0f),
        new Vector3(-820.0f, 5.80f, 120.0f)
    };



    // --- COURSE 2: ABUJA CBD CORE SPRINT ---
    public static Vector3 CBDSprintStartPos = new Vector3(-670f, 0.75f, -180f);
    public static Quaternion CBDSprintStartRot = Quaternion.Euler(0f, 142.0f, 0f);
    public static float CBDSprintLengthMeters = 1450f;
    public static string CBDSprintTitle = "ABUJA CBD CORE SPRINT (1.45 KM)";

    public static CheckpointDef[] CBDSprintCheckpoints = new CheckpointDef[]
    {
        new CheckpointDef(new Vector3(-480.0f, 1.2f, -420.0f), 115.0f, "ABUJA CITY GATE MONUMENT (0.35 KM)"),
        new CheckpointDef(new Vector3(-180.0f, 1.2f, -320.0f), 42.0f, "CBD CORE - WTC & CBN (0.85 KM)"),
        new CheckpointDef(new Vector3(-60.0f, 1.2f, -150.0f), 25.0f, "CHURCHGATE TOWERS PLAZA (1.18 KM)"),
        new CheckpointDef(new Vector3(0.0f, 1.2f, 0.0f), 0.0f, "NATIONAL MOSQUE GRAND FINISH (1.45 KM)")
    };

    public static Vector3[] CBDSprintRivalWaypoints = new Vector3[]
    {
        new Vector3(-670.0f, 0.75f, -180.0f),
        new CheckpointDef(new Vector3(-480.0f, 1.2f, -420.0f), 115.0f, "").position,
        new Vector3(-330.0f, 0.75f, -410.0f),
        new Vector3(-180.0f, 0.75f, -320.0f),
        new Vector3(-60.0f, 0.75f, -150.0f),
        new Vector3(0.0f, 0.75f, 0.0f)
    };



    public static Vector3 GrandLoopStartPos = new Vector3(0f, 0.75f, 0f);
    public static Quaternion GrandLoopStartRot = Quaternion.identity;
    public static float GrandLoopLengthMeters = 6100f;
    public static string GrandLoopTitle = "ABUJA GRAND CIRCUIT (6.10 KM)";
    private static bool gisCoursesApplied;

    public static CheckpointDef[] GrandLoopCheckpoints = new CheckpointDef[]
    {
        new CheckpointDef(new Vector3(-80.0f, 1.2f, 580.0f), -20.0f, "SILVERBIRD & WUSE ZONE 4 CURVE (0.60 KM)"),
        new CheckpointDef(new Vector3(-320.0f, 5.8f, 1150.0f), -25.0f, "MABUSHI FLYOVER INTERCHANGE (1.22 KM)"),
        new CheckpointDef(new Vector3(-950.0f, 1.2f, 2100.0f), -130.0f, "GWARINPA 1ST AVE ROUNDABOUT (2.42 KM)"),
        new CheckpointDef(new Vector3(-1220.0f, 1.2f, 1250.0f), 172.0f, "JABI LAKE WATERFRONT & MALL (3.42 KM)"),
        new CheckpointDef(new Vector3(-1080.0f, 1.2f, 750.0f), 164.0f, "AIRPORT JUNCTION (JABI HUB) (3.94 KM)"),
        new CheckpointDef(new Vector3(-820.0f, 5.8f, 120.0f), 156.0f, "WUYE / NATIONAL STADIUM FLYOVER (4.62 KM)"),
        new CheckpointDef(new Vector3(-480.0f, 1.2f, -420.0f), 115.0f, "ABUJA CITY GATE MONUMENT (5.26 KM)"),
        new CheckpointDef(new Vector3(-180.0f, 1.2f, -320.0f), 42.0f, "CENTRAL BUSINESS DISTRICT (5.68 KM)"),
        new CheckpointDef(new Vector3(-60.0f, 1.2f, -150.0f), 25.0f, "CHURCHGATE TOWERS PLAZA (5.92 KM)"),
        new CheckpointDef(new Vector3(0.0f, 1.2f, 0.0f), 0.0f, "NATIONAL MOSQUE GRAND FINISH (6.10 KM)")
    };

    public static Vector3[] GrandLoopRivalWaypoints = new Vector3[]
    {
        new Vector3(0.0f, 0.75f, 0.0f),         // 0: National Mosque Start Grid (Sani Abacha Way)
        new Vector3(0.0f, 0.75f, 190.0f),       // 1: Central Mosque Underpass & Flyover
        new Vector3(-25.0f, 0.75f, 380.0f),     // 2: Silverbird Galleria Approach
        new Vector3(-80.0f, 0.75f, 580.0f),     // 3: Wuse Zone 4 Curve (Sheraton & BDC Hub)
        new Vector3(-185.0f, 0.75f, 860.0f),    // 4: Ahmadu Bello Way Corridor
        new Vector3(-320.0f, 5.80f, 1150.0f),   // 5: Mabushi Flyover Bridge Deck (Elevated y=5.8m)
        new Vector3(-460.0f, 0.75f, 1440.0f),   // 6: Banex Plaza / Wuse 2 Junction
        new Vector3(-640.0f, 0.75f, 1740.0f),   // 7: Murtala Mohammed Expressway (ONEX / Kado)
        new Vector3(-810.0f, 5.80f, 1980.0f),   // 8: Gwarinpa Flyover Bridge Deck (Elevated y=5.8m)
        new Vector3(-950.0f, 0.75f, 2100.0f),   // 9: Gwarinpa 1st Ave Roundabout (North Apex)
        new Vector3(-1120.0f, 0.75f, 1960.0f),  // 10: Kado-Jabi Link / Ring Road 2
        new Vector3(-1210.0f, 0.75f, 1620.0f),  // 11: Jabi Lake North Shoreline Approach
        new Vector3(-1220.0f, 0.75f, 1250.0f),  // 12: Jabi Lake Waterfront & Jabi Lake Mall
        new Vector3(-1080.0f, 0.75f, 750.0f),   // 13: Airport Junction (Jabi Transit Hub)
        new Vector3(-960.0f, 0.75f, 430.0f),    // 14: Nnamdi Azikiwe Expressway (Utako / Wuye)
        new Vector3(-820.0f, 5.80f, 120.0f),    // 15: Wuye / MKO Abiola National Stadium Flyover (Elevated y=5.8m)
        new Vector3(-670.0f, 0.75f, -180.0f),   // 16: Kukwaba / Games Village Corridor
        new Vector3(-480.0f, 0.75f, -420.0f),   // 17: Abuja City Gate Monument
        new Vector3(-330.0f, 0.75f, -410.0f),   // 18: City Gate Sweeping Turn to Constitution Ave
        new Vector3(-180.0f, 0.75f, -320.0f),   // 19: Central Business District Core (WTC, CBN, NNPC)
        new Vector3(-60.0f, 0.75f, -150.0f),    // 20: Churchgate Towers Plaza
        new Vector3(0.0f, 0.75f, 0.0f)          // 21: National Mosque Grand Finish
    };

    private static CheckpointDef[] ConvertCheckpoints(GisCheckpoint[] src)
    {
        if (src == null || src.Length == 0)
            return new CheckpointDef[0];

        CheckpointDef[] dst = new CheckpointDef[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            GisCheckpoint cp = src[i];
            float gy = AbujaRealGisData.SampleDemHeight(cp.x, cp.z);
            dst[i] = new CheckpointDef(new Vector3(cp.x, gy + cp.flyOffset + 0.6f, cp.z), cp.rotY, cp.name);
        }
        return dst;
    }

    public static void EnsureRealGisCoursesLoaded()
    {
        if (gisCoursesApplied)
            return;

        AbujaRealGisData.EnsureLoaded();
        if (!AbujaRealGisData.IsLoaded)
            return;

        gisCoursesApplied = true;
        AbujaGisManifest data = AbujaRealGisData.Data;

        Vector3[] ctrl = AbujaRealGisData.GetGrandLoopControlPoints();
        if (ctrl.Length >= 3)
        {
            Vector3[] closed = new Vector3[ctrl.Length + 1];
            System.Array.Copy(ctrl, closed, ctrl.Length);
            closed[ctrl.Length] = ctrl[0];
            GrandLoopRivalWaypoints = closed;

            Vector3 fwd = ctrl[1] - ctrl[0];
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            GrandLoopStartRot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            GrandLoopStartPos = new Vector3(ctrl[0].x, ctrl[0].y + 0.67f, ctrl[0].z);
        }

        bool isAirportCorridor = AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _);
        if (data.circuitLengthMeters > 100f)
        {
            GrandLoopLengthMeters = data.circuitLengthMeters;
            GrandLoopTitle = isAirportCorridor
                ? $"CITY GATE ↔ AIRPORT ROUNDABOUT ({data.circuitLengthMeters / 1000f:0.00} KM)"
                : $"ABUJA REAL GRAND CIRCUIT ({data.circuitLengthMeters / 1000f:0.00} KM)";
        }

        CheckpointDef[] grandCps = ConvertCheckpoints(data.grandCheckpoints);
        if (grandCps.Length > 0)
            GrandLoopCheckpoints = grandCps;

        GisSprint sp;
        if (AbujaRealGisData.TryGetSprint("JabiLakeSprint", out sp))
        {
            JabiSprintLengthMeters = sp.lengthMeters;
            JabiSprintTitle = sp.title;
            JabiSprintStartPos = new Vector3(sp.startX, AbujaRealGisData.SampleDemHeight(sp.startX, sp.startZ) + 0.75f, sp.startZ);
            JabiSprintStartRot = Quaternion.Euler(0f, sp.startRotY, 0f);
            JabiSprintCheckpoints = ConvertCheckpoints(sp.checkpoints);
            Vector3[] swps = AbujaRealGisData.GetSprintWaypoints(sp);
            if (swps.Length >= 2) JabiSprintRivalWaypoints = swps;
        }

        if (AbujaRealGisData.TryGetSprint("AbujaCBDSprint", out sp))
        {
            CBDSprintLengthMeters = sp.lengthMeters;
            CBDSprintTitle = sp.title;
            CBDSprintStartPos = new Vector3(sp.startX, AbujaRealGisData.SampleDemHeight(sp.startX, sp.startZ) + 0.75f, sp.startZ);
            CBDSprintStartRot = Quaternion.Euler(0f, sp.startRotY, 0f);
            CBDSprintCheckpoints = ConvertCheckpoints(sp.checkpoints);
            Vector3[] swps = AbujaRealGisData.GetSprintWaypoints(sp);
            if (swps.Length >= 2) CBDSprintRivalWaypoints = swps;
        }

        if (AbujaRealGisData.TryGetSprint("BanexToKadoSprint", out sp))
        {
            BanexKadoLengthMeters = sp.lengthMeters;
            BanexKadoTitle = sp.title;
            BanexKadoStartPos = new Vector3(sp.startX, AbujaRealGisData.SampleDemHeight(sp.startX, sp.startZ) + 0.75f, sp.startZ);
            BanexKadoStartRot = Quaternion.Euler(0f, sp.startRotY, 0f);
            BanexKadoCheckpoints = ConvertCheckpoints(sp.checkpoints);
            Vector3[] swps = AbujaRealGisData.GetSprintWaypoints(sp);
            if (swps.Length >= 2) BanexKadoRivalWaypoints = swps;
        }

        float lcY = AbujaRealGisData.SampleDemHeight(data.lifeCampCenterX, data.lifeCampCenterZ) + 0.75f;
        LifeCampLoopCenter = new Vector3(data.lifeCampCenterX, lcY, data.lifeCampCenterZ);
        LifeCampStartPos = LifeCampLoopCenter + new Vector3(0f, 0f, -LifeCampLoopRadiusZ);
        if (AbujaRealGisData.TryGetSprint("LifeCampDrift", out sp))
        {
            LifeCampDriftLengthMeters = sp.lengthMeters;
            LifeCampDriftCheckpoints = ConvertCheckpoints(sp.checkpoints);
        }
        LifeCampDriftWaypoints = new Vector3[]
        {
            LifeCampStartPos,
            LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX * 0.72f, 0f, -LifeCampLoopRadiusZ * 0.72f),
            LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX, 0f, 0f),
            LifeCampLoopCenter + new Vector3(LifeCampLoopRadiusX * 0.72f, 0f, LifeCampLoopRadiusZ * 0.72f),
            LifeCampLoopCenter + new Vector3(0f, 0f, LifeCampLoopRadiusZ),
            LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX * 0.72f, 0f, LifeCampLoopRadiusZ * 0.72f),
            LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX, 0f, 0f),
            LifeCampLoopCenter + new Vector3(-LifeCampLoopRadiusX * 0.72f, 0f, -LifeCampLoopRadiusZ * 0.72f),
            LifeCampStartPos
        };
    }

    public static float GetCourseLengthMeters(RaceCourseMode mode)
    {
        EnsureRealGisCoursesLoaded();
        switch (mode)
        {
            case RaceCourseMode.JabiLakeSprint_1_57KM: return JabiSprintLengthMeters;
            case RaceCourseMode.AbujaCBDSprint_1_65KM: return CBDSprintLengthMeters;
            case RaceCourseMode.BanexToKadoSprint: return BanexKadoLengthMeters;
            case RaceCourseMode.LifeCampRoundaboutDrift: return LifeCampDriftLengthMeters;
            default: return GrandLoopLengthMeters;
        }
    }

    public static string GetCourseTitle(RaceCourseMode mode)
    {
        EnsureRealGisCoursesLoaded();
        switch (mode)
        {
            case RaceCourseMode.JabiLakeSprint_1_57KM: return JabiSprintTitle;
            case RaceCourseMode.AbujaCBDSprint_1_65KM: return CBDSprintTitle;
            case RaceCourseMode.BanexToKadoSprint: return BanexKadoTitle;
            case RaceCourseMode.LifeCampRoundaboutDrift:
                return AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _)
                    ? $"AIRPORT ROUNDABOUT DRIFT ARENA ({LifeCampDriftLengthMeters / 1000f:0.00} KM)"
                    : $"LIFE CAMP DRIFT LOOP ({LifeCampDriftLengthMeters / 1000f:0.00} KM)";
            default: return GrandLoopTitle;
        }
    }



    private static bool sceneHookRegistered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RegisterSceneHook()
    {
        if (sceneHookRegistered) return;
        sceneHookRegistered = true;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "AbujaCorridor")
                CreateRaceSystems();
        };
    }

    static void CreateRaceSystems()
    {
        if (SceneManager.GetActiveScene().name == "AbujaCorridor")
            return;

        EnsureRealGisCoursesLoaded();

        int corridorTarget = PlayerPrefs.GetInt("AbujaCorridor_TargetMode", -1);
        if (corridorTarget >= 0)
        {
            PlayerPrefs.DeleteKey("AbujaCorridor_TargetMode");
            PlayerPrefs.Save();
            RaceCourseMode[] modeMap =
            {
                RaceCourseMode.LifeCampRoundaboutDrift,
                RaceCourseMode.BanexToKadoSprint,
                RaceCourseMode.JabiLakeSprint_1_57KM,
                RaceCourseMode.AbujaCBDSprint_1_65KM,
                RaceCourseMode.AbujaGrandCircuit_7_02KM
            };
            if (corridorTarget < modeMap.Length)
            {
                ActiveCourseMode = modeMap[corridorTarget];
                AutoStartFromCorridor = true;
            }
        }

        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        QualitySettings.shadowDistance = Application.isMobilePlatform ? 75f : 130f;

        if (Camera.main != null)
        {
            Camera.main.farClipPlane = Application.isMobilePlatform ? 7500f : 16000f;
        }

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject evObj = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(evObj, SceneManager.GetActiveScene());
        }

        AbujaBillboardAdManager.EnsureInstance();
        AsphaltPostProcessManager.EnsureInstance();
        AbujaRush.Rendering.AbujaRenderingManager.EnsureInstance();
        AbujaRush.Environment.AbujaFullCityLoader.EnsureInstance();
        AbujaRush.Characters.AbujaFreeRoamController.EnsureInstance();
        AbujaRush.UI.AbujaIntroAndGarageUI.EnsureInstance();

        // Build the full Abuja Grand Circuit world
        RaceWorldBuilder.Build();
        CreateRivalCars();

        RaceProgressTracker existingTracker = Object.FindFirstObjectByType<RaceProgressTracker>();
        if (existingTracker != null)
        {
            SyncExistingCheckpointsAndRivals();
            existingTracker.ApplyCourseMode(ActiveCourseMode);
            return;
        }

        PlayerCarController player = Object.FindFirstObjectByType<PlayerCarController>();

        if (player == null)
            return;

        GameObject raceSystems = new GameObject("RaceSystems");
        RaceProgressTracker tracker = raceSystems.AddComponent<RaceProgressTracker>();

        Text centerText;
        Text bottomHudText;
        Text hudText = CreateHud(out centerText, out bottomHudText);
        if (hudText != null && hudText.canvas != null)
        {
            MobileTouchControls.AttachToCanvas(hudText.canvas, hudText.font);
            AbujaRaceChatManager.AttachToCanvas(hudText.canvas, hudText.font);
        }
        CheckpointDef[] activeCheckpoints = GetCourseCheckpoints(ActiveCourseMode);
        tracker.Initialize(player, hudText, activeCheckpoints.Length);
        tracker.centerText = centerText;
        tracker.bottomHudText = bottomHudText;

        for (int i = 0; i < activeCheckpoints.Length; i++)
        {
            bool isFinish = i == activeCheckpoints.Length - 1;
            CreateCheckpoint(tracker, i, activeCheckpoints[i], isFinish);
        }

        tracker.ApplyCourseMode(ActiveCourseMode);

        SceneManager.MoveGameObjectToScene(
            raceSystems,
            SceneManager.GetActiveScene()
        );
    }

    public static CheckpointDef[] GetCourseCheckpoints(RaceCourseMode mode)
    {
        EnsureRealGisCoursesLoaded();
        switch (mode)
        {
            case RaceCourseMode.JabiLakeSprint_1_57KM: return JabiSprintCheckpoints;
            case RaceCourseMode.AbujaCBDSprint_1_65KM: return CBDSprintCheckpoints;
            case RaceCourseMode.BanexToKadoSprint: return BanexKadoCheckpoints;
            case RaceCourseMode.LifeCampRoundaboutDrift: return LifeCampDriftCheckpoints;
            default: return GrandLoopCheckpoints;
        }
    }

    public static Vector3[] GetCourseWaypoints(RaceCourseMode mode)
    {
        EnsureRealGisCoursesLoaded();
        switch (mode)
        {
            case RaceCourseMode.JabiLakeSprint_1_57KM: return JabiSprintRivalWaypoints;
            case RaceCourseMode.AbujaCBDSprint_1_65KM: return CBDSprintRivalWaypoints;
            case RaceCourseMode.BanexToKadoSprint: return BanexKadoRivalWaypoints;
            case RaceCourseMode.LifeCampRoundaboutDrift: return LifeCampDriftWaypoints;
            default: return GrandLoopRivalWaypoints;
        }
    }

    private static bool checkpointsSyncedV5;

    public static bool SyncExistingCheckpointsAndRivals()
    {
        if (checkpointsSyncedV5)
            return false;

        checkpointsSyncedV5 = true;
        bool movedFromShortTrack = false;

        RaceProgressTracker tracker = Object.FindFirstObjectByType<RaceProgressTracker>();
        RaceCheckpoint[] cps = Object.FindObjectsByType<RaceCheckpoint>(FindObjectsSortMode.None);
        CheckpointDef[] activeDefs = GetCourseCheckpoints(ActiveCourseMode);
        for (int i = 0; i < activeDefs.Length; i++)
        {
            CheckpointDef def = activeDefs[i];
            bool isFin = (i == activeDefs.Length - 1);
            if (i < cps.Length && cps[i] != null)
            {
                cps[i].checkpointIndex = i;
                cps[i].isFinishLine = isFin;
                Vector3 cpPos = def.position;
                cpPos.y = RaceWorldBuilder.GetRoadSurfaceY(cpPos.x, cpPos.z, cpPos.y) + 0.8f;
                cps[i].transform.position = cpPos;
                cps[i].transform.rotation = Quaternion.Euler(0f, def.rotationY, 0f);
                float cpWidth = AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _) ? 18.5f : 24f;
                cps[i].transform.localScale = new Vector3(cpWidth, 5.5f, 2.0f);
            }
            else if (tracker != null)
            {
                CreateCheckpoint(tracker, i, def, isFin);
            }
        }

        RivalCarAI[] rivals = Object.FindObjectsByType<RivalCarAI>(FindObjectsSortMode.None);
        foreach (RivalCarAI ai in rivals)
        {
            if (ai != null)
            {
                ai.waypoints = (Vector3[])RaceWorldBuilder.GetDenseRoadWaypoints(ActiveCourseMode).Clone();
            }
        }

        return movedFromShortTrack;
    }

    static Text CreateHud(out Text centerTextOut, out Text bottomHudTextOut)
    {
        GameObject canvasObject = new GameObject(
            "RaceHUD",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Font defaultFont = GetDefaultFont();
        CreateHudPanel(canvasObject.transform, "RaceHUDTopPanel", Vector2.up, Vector2.up, new Vector2(24f, -24f), new Vector2(620f, 150f));
        CreateHudPanel(canvasObject.transform, "RaceHUDBottomPanel", Vector2.zero, Vector2.zero, new Vector2(24f, 24f), new Vector2(540f, 150f));

        GameObject textObject = new GameObject("RaceHUDText", typeof(Text));
        textObject.transform.SetParent(canvasObject.transform, false);

        Text text = textObject.GetComponent<Text>();
        text.font = defaultFont;
        text.fontSize = 20;
        text.color = Color.white;
        text.alignment = TextAnchor.UpperLeft;
        text.supportRichText = true;
        text.raycastTarget = false;
        text.text = "CAPITAL RACING GAME";

        RectTransform rect = text.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(42f, -38f);
        rect.sizeDelta = new Vector2(590f, 132f);

        GameObject bottomTextObject = new GameObject("RaceHUDBottomText", typeof(Text));
        bottomTextObject.transform.SetParent(canvasObject.transform, false);

        bottomHudTextOut = bottomTextObject.GetComponent<Text>();
        bottomHudTextOut.font = defaultFont;
        bottomHudTextOut.fontSize = 20;
        bottomHudTextOut.color = Color.white;
        bottomHudTextOut.alignment = TextAnchor.LowerLeft;
        bottomHudTextOut.supportRichText = true;
        bottomHudTextOut.raycastTarget = false;
        bottomHudTextOut.horizontalOverflow = HorizontalWrapMode.Wrap;
        bottomHudTextOut.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform bottomRect = bottomHudTextOut.GetComponent<RectTransform>();
        bottomRect.anchorMin = Vector2.zero;
        bottomRect.anchorMax = Vector2.zero;
        bottomRect.pivot = Vector2.zero;
        bottomRect.anchoredPosition = new Vector2(42f, 36f);
        bottomRect.sizeDelta = new Vector2(500f, 126f);

        GameObject centerObj = new GameObject("RaceHUDCenterText", typeof(Text));
        centerObj.transform.SetParent(canvasObject.transform, false);

        centerTextOut = centerObj.GetComponent<Text>();
        centerTextOut.font = defaultFont;
        centerTextOut.fontSize = 48;
        centerTextOut.color = Color.white;
        centerTextOut.alignment = TextAnchor.MiddleCenter;
        centerTextOut.supportRichText = true;
        centerTextOut.raycastTarget = false;
        centerTextOut.text = "";

        RectTransform centerRect = centerTextOut.GetComponent<RectTransform>();
        centerRect.anchorMin = new Vector2(0.5f, 0.65f);
        centerRect.anchorMax = new Vector2(0.5f, 0.65f);
        centerRect.pivot = new Vector2(0.5f, 0.5f);
        centerRect.anchoredPosition = Vector2.zero;
        centerRect.sizeDelta = new Vector2(900f, 250f);

        return text;
    }

    static void CreateHudPanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject panelObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.025f, 0.045f, 0.085f, 0.82f);
        panelImage.raycastTarget = false;

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = anchor;
        panelRect.anchorMax = anchor;
        panelRect.pivot = pivot;
        panelRect.anchoredPosition = position;
        panelRect.sizeDelta = size;

        // Subtle outer border frame
        Outline border = panelObject.AddComponent<Outline>();
        border.effectColor = new Color(1f, 1f, 1f, 0.14f);
        border.effectDistance = new Vector2(1.5f, -1.5f);

        // Sleek 3px Asphalt-style accent bar along top edge
        GameObject accent = new GameObject(name + "_AccentBar", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(panelObject.transform, false);
        Image accentImg = accent.GetComponent<Image>();
        accentImg.raycastTarget = false;
        accentImg.color = name.Contains("Top")
            ? new Color(0.0f, 0.831f, 0.416f, 0.96f)   // Nigerian Emerald #00D46A
            : new Color(0.0f, 0.898f, 1.0f, 0.96f);    // Electric Cyan #00E5FF
        RectTransform aRt = accent.GetComponent<RectTransform>();
        aRt.anchorMin = new Vector2(0f, 1f);
        aRt.anchorMax = new Vector2(1f, 1f);
        aRt.pivot = new Vector2(0.5f, 1f);
        aRt.anchoredPosition = Vector2.zero;
        aRt.sizeDelta = new Vector2(0f, 3f);
    }

    static Font GetDefaultFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (font != null)
            return font;

        return Font.CreateDynamicFontFromOSFont("Arial", 16);
    }

    static void CreateCheckpoint(
        RaceProgressTracker tracker,
        int index,
        CheckpointDef def,
        bool isFinish
    )
    {
        GameObject checkpoint = GameObject.CreatePrimitive(PrimitiveType.Cube);
        checkpoint.name = isFinish ? "FinishLine" : $"Checkpoint_{index + 1}";
        Vector3 cpPos = def.position;
        cpPos.y = RaceWorldBuilder.GetRoadSurfaceY(cpPos.x, cpPos.z, cpPos.y) + 0.8f;
        checkpoint.transform.position = cpPos;
        checkpoint.transform.rotation = Quaternion.Euler(0f, def.rotationY, 0f);
        float cpWidth = AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _) ? 18.5f : 24f;
        checkpoint.transform.localScale = new Vector3(cpWidth, 5.5f, 2.0f);

        Collider collider = checkpoint.GetComponent<Collider>();
        collider.isTrigger = true;

        RaceCheckpoint raceCheckpoint = checkpoint.AddComponent<RaceCheckpoint>();
        raceCheckpoint.tracker = tracker;
        raceCheckpoint.checkpointIndex = index;
        raceCheckpoint.isFinishLine = isFinish;

        // Invisible trigger volume (no blue screen blocking the road!)
        Renderer renderer = checkpoint.GetComponent<Renderer>();
        if (renderer != null)
            renderer.enabled = false;
    }

    static void CreateGatePost(float zPosition, float xPosition, bool isFinish)
    {
        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = isFinish ? "FinishPost" : "CheckpointPost";
        post.transform.position = new Vector3(xPosition, 2.4f, zPosition);
        post.transform.localScale = new Vector3(0.35f, 4.8f, 0.35f);

        Collider col = post.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Object.Destroy(col);
        }

        Renderer renderer = post.GetComponent<Renderer>();
        renderer.material = CreatePostMaterial(isFinish);
    }

    static Material CreatePostMaterial(bool isFinish)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material material = new Material(shader);

        Color baseColor = isFinish
            ? new Color(1f, 0.78f, 0.08f)
            : new Color(0.05f, 0.85f, 1f);

        material.color = baseColor;
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", baseColor * 1.4f);
        }

        return material;
    }

    static void CreateRivalCars()
    {
        EnsureRealGisCoursesLoaded();
        Vector3 startBase = GrandLoopStartPos;
        Vector3 fwd = GrandLoopStartRot * Vector3.forward;
        Vector3 right = GrandLoopStartRot * Vector3.right;

        Vector3 GridPos(float lat, float back)
        {
            Vector3 p = startBase + right * lat + fwd * back;
            p.y = RaceWorldBuilder.GetRoadSurfaceY(p.x, p.z, 0f) + 0.67f;
            return p;
        }

        // 5 AI Rivals with distinct driving personalities on the starting grid
        CreateRivalCar("RivalCar_SuperEagles", GridPos(-3.4f, -1.5f), new Color(0.01f, 0.52f, 0.22f), 37f, RivalCarAI.DriverPersonality.Sprinter);
        CreateRivalCar("RivalCar_AbujaApex", GridPos(3.4f, -3.5f), new Color(1f, 0.72f, 0.08f), 35f, RivalCarAI.DriverPersonality.ApexCarver);
        CreateRivalCar("RivalCar_ZumaRock", GridPos(-3.4f, -7.5f), new Color(0.92f, 0.28f, 0.08f), 34f, RivalCarAI.DriverPersonality.AggressiveBlocker);
        CreateRivalCar("RivalCar_BlueNile", GridPos(0f, -9.5f), new Color(0.08f, 0.52f, 0.9f), 33f, RivalCarAI.DriverPersonality.NitroSpecialist);
        CreateRivalCar("RivalCar_GreenCity", GridPos(3.4f, -7.5f), new Color(0.62f, 0.2f, 0.82f), 32f, RivalCarAI.DriverPersonality.Balanced);
    }

    static void CreateRivalCar(string name, Vector3 position, Color color, float speed, RivalCarAI.DriverPersonality personality = RivalCarAI.DriverPersonality.Balanced)
    {
        if (GameObject.Find(name) != null)
            return;

        GameObject car = GameObject.CreatePrimitive(PrimitiveType.Cube);
        car.name = name;
        car.transform.SetPositionAndRotation(position, GrandLoopStartRot);
        car.transform.localScale = new Vector3(1.5f, 0.55f, 3.0f);

        Renderer renderer = car.GetComponent<Renderer>();
        renderer.material = CreateColoredMaterial(color);

        Rigidbody rb = car.AddComponent<Rigidbody>();
        rb.mass = 1200f;
        rb.isKinematic = true;

        RivalCarAI ai = car.AddComponent<RivalCarAI>();
        ai.speed = speed;
        ai.rivalColor = color;
        ai.personality = personality;
        ai.waypoints = (Vector3[])RaceWorldBuilder.GetDenseRoadWaypoints(ActiveCourseMode).Clone();
    }

    static Material CreateColoredMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        return material;
    }
}
