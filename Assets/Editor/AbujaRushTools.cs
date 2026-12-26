#if UNITY_EDITOR
using System.IO;
using AbujaRush.Vehicles;
using UnityEditor;
using UnityEngine;

public static class AbujaRushTools
{
    private const string VehicleDataDir = "Assets/Data/Vehicles";

    [MenuItem("Abuja Rush/Stage 1/Generate Vehicle Profile Assets")]
    public static void GenerateVehicleProfileAssets()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");
        if (!AssetDatabase.IsValidFolder(VehicleDataDir))
            AssetDatabase.CreateFolder("Assets/Data", "Vehicles");

        CreateOrUpdateProfile("Zuma_GTR", "Zuma GT-R", "Zuma Motors Abuja", "HYPER", true,
            accel: 36f, top: 46f, nitroTop: 62f, rev: 15f, brake: 42f, steer: 56f, driftSteer: 1.75f, driftSlip: 14f, nitroCap: 4.5f,
            body: new Color(0.02f, 0.68f, 0.34f), stripe: Color.white, glow: new Color(0.05f, 1f, 0.55f));

        CreateOrUpdateProfile("Aso_Apex_V10", "Aso Apex V10", "Aso Dynamics", "HYPER+", true,
            accel: 39f, top: 52f, nitroTop: 69f, rev: 16f, brake: 44f, steer: 52f, driftSteer: 1.60f, driftSlip: 12f, nitroCap: 5.0f,
            body: new Color(0.10f, 0.11f, 0.13f), stripe: new Color(0.95f, 0.15f, 0.15f), glow: new Color(1f, 0.22f, 0.22f));

        CreateOrUpdateProfile("Jabi_Stradale", "Jabi Stradale", "Jabi Coachworks", "GT", true,
            accel: 35f, top: 45f, nitroTop: 60f, rev: 15f, brake: 48f, steer: 62f, driftSteer: 1.82f, driftSlip: 15f, nitroCap: 4.2f,
            body: new Color(0.92f, 0.94f, 0.96f), stripe: new Color(0.08f, 0.42f, 0.88f), glow: new Color(0.15f, 0.75f, 1f));

        CreateOrUpdateProfile("Wuse_Drift_RS", "Wuse Drift RS", "Wuse Street Works", "DRIFT", true,
            accel: 34f, top: 44f, nitroTop: 59f, rev: 16f, brake: 45f, steer: 60f, driftSteer: 2.05f, driftSlip: 18f, nitroCap: 5.5f,
            body: new Color(1.0f, 0.78f, 0.16f), stripe: new Color(0.14f, 0.14f, 0.16f), glow: new Color(1f, 0.85f, 0.2f));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"AbujaRushTools: Generated/updated 4 VehicleProfileSO assets in {VehicleDataDir}.");
    }

    private static void CreateOrUpdateProfile(
        string fileName, string displayName, string maker, string carClass, bool unlocked,
        float accel, float top, float nitroTop, float rev, float brake, float steer,
        float driftSteer, float driftSlip, float nitroCap,
        Color body, Color stripe, Color glow)
    {
        string assetPath = Path.Combine(VehicleDataDir, $"{fileName}.asset").Replace("\\", "/");
        VehicleProfileSO profile = AssetDatabase.LoadAssetAtPath<VehicleProfileSO>(assetPath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VehicleProfileSO>();
            AssetDatabase.CreateAsset(profile, assetPath);
        }

        profile.vehicleName = displayName;
        profile.manufacturer = maker;
        profile.vehicleClass = carClass;
        profile.unlockedByDefault = unlocked;
        profile.acceleration = accel;
        profile.maxSpeed = top;
        profile.nitroMaxSpeed = nitroTop;
        profile.maxReverseSpeed = rev;
        profile.brakingStrength = brake;
        profile.steeringSpeed = steer;
        profile.driftSteeringMultiplier = driftSteer;
        profile.driftLateralSlip = driftSlip;
        profile.nitroCapacity = nitroCap;
        profile.bodyColor = body;
        profile.stripeColor = stripe;
        profile.underglowColor = glow;
        EditorUtility.SetDirty(profile);
    }

    [MenuItem("Abuja Rush/Stage 1/Audit Abuja Bounding Box")]
    public static void AuditAbujaBoundingBox()
    {
        const double latMin = 8.98, latMax = 9.13, lonMin = 7.24, lonMax = 7.56;
        (string name, double lat, double lon)[] targets =
        {
            ("Nnamdi Azikiwe Int'l Airport Terminal", 9.0065, 7.2702),
            ("Airport Rd / City Gate (North)", 9.0354, 7.4565),
            ("Airport Rd / Bill Clinton Jn (South)", 8.9657, 7.2469),
            ("Central Area (National Mosque)", 9.0604, 7.4892),
            ("Maitama", 9.0882, 7.4934),
            ("Jabi Lake", 9.0680, 7.4240),
            ("Aso Rock", 9.0833, 7.5356),
        };

        foreach (var t in targets)
        {
            bool inside = t.lat >= latMin && t.lat <= latMax && t.lon >= lonMin && t.lon <= lonMax;
            string status = inside ? "INSIDE" : "EXCLUDED (recommend South: 8.93)";
            Debug.Log($"[BBox Audit] {t.name} ({t.lat:0.0000}, {t.lon:0.0000}) -> {status}");
        }
    }
}
#endif
