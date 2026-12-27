#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class AbujaWorldImporterTool
{
    [MenuItem("Abuja Rush/Stage 4/Verify Offline GIS, DEM & Buildings")]
    public static void VerifyOfflineDatasets()
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        string[] required =
        {
            "Assets/Data/Terrain/N08E007.tif",
            "Assets/Data/Terrain/N09E007.tif",
            "Assets/Data/Buildings/open_buildings_abuja.csv",
            "Assets/Resources/AbujaData/abuja_city_dem.bytes",
            "Assets/Resources/AbujaData/abuja_city_full.json",
            "Assets/Resources/AbujaData/abuja_traffic_signals.json"
        };

        int ok = 0;
        foreach (string rel in required)
        {
            string full = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            bool exists = File.Exists(full);
            long size = exists ? new FileInfo(full).Length : 0;
            if (exists && size > 100) ok++;
            Debug.Log($"[Stage4 Importer] {rel} -> {(exists ? $"{size:N0} bytes" : "MISSING")}");
        }
        Debug.Log($"[Stage4 Importer] Offline datasets verified: {ok}/{required.Length} ready.");
    }
}
#endif
