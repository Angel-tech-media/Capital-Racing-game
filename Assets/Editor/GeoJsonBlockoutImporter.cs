using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class GeoJsonBlockoutImporter : EditorWindow
{
    private TextAsset geoJsonFile;
    private float defaultRoadWidth = 8f;
    private float majorRoadWidth = 14f;
    private float bridgeHeightOffset = 6f;
    private float defaultBuildingHeight = 10f;
    private bool includeBuildings = true;
    private bool useSharedAbujaOrigin = true;
    private const double SharedAbujaOriginLon = 7.4750;
    private const double SharedAbujaOriginLat = 9.0550;

    [MenuItem("Tools/GeoJSON Blockout Importer")]
    public static void ShowWindow()
    {
        GetWindow<GeoJsonBlockoutImporter>("GeoJSON Importer");
    }

    [MenuItem("Tools/Generate Abuja Corridor Blockout (Sani Abacha - Independence)")]
    public static void GenerateCorridorFromResources()
    {
        TextAsset asset = Resources.Load<TextAsset>("AbujaCorridor");
        if (asset == null)
        {
            Debug.LogError("[GeoJsonBlockoutImporter] Assets/Resources/AbujaCorridor.json not found.");
            return;
        }

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var importer = CreateInstance<GeoJsonBlockoutImporter>();
        importer.ImportGeoJson(asset.text);
        DestroyImmediate(importer);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Scenes/AbujaCorridor.unity");
        Debug.Log("[GeoJsonBlockoutImporter] Saved dedicated corridor scene: Assets/Scenes/AbujaCorridor.unity");
    }

    [MenuItem("Tools/Merge All Abuja Corridors (Jigsaw Puzzle)")]
    public static void MergeAllAbujaCorridors()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var importer = CreateInstance<GeoJsonBlockoutImporter>();
        importer.useSharedAbujaOrigin = true;

        string[] resourcePaths = { "AbujaCorridor", "Corridors/CityCenterToCityGate_1", "Corridors/CityCenterToCityGate_2" };
        foreach (string resPath in resourcePaths)
        {
            TextAsset asset = Resources.Load<TextAsset>(resPath);
            if (asset != null)
                importer.ImportGeoJson(asset.text, "Piece_" + resPath.Replace("/", "_"), clearExisting: false);
        }

        DestroyImmediate(importer);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Scenes/AbujaCorridor.unity");
        Debug.Log("[GeoJsonBlockoutImporter] Merged all Abuja GeoJSON jigsaw pieces into Assets/Scenes/AbujaCorridor.unity");
    }

    private void OnGUI()
    {
        GUILayout.Label("Abuja Corridor Blockout Importer", EditorStyles.boldLabel);
        geoJsonFile = (TextAsset)EditorGUILayout.ObjectField("GeoJSON File", geoJsonFile, typeof(TextAsset), false);
        defaultRoadWidth = EditorGUILayout.FloatField("Default Road Width (m)", defaultRoadWidth);
        majorRoadWidth = EditorGUILayout.FloatField("Major Road Width (m)", majorRoadWidth);
        bridgeHeightOffset = EditorGUILayout.FloatField("Bridge Height Offset (m)", bridgeHeightOffset);
        includeBuildings = EditorGUILayout.Toggle("Include Buildings", includeBuildings);
        useSharedAbujaOrigin = EditorGUILayout.Toggle("Shared Abuja GPS Origin", useSharedAbujaOrigin);
        if (includeBuildings)
            defaultBuildingHeight = EditorGUILayout.FloatField("Default Building Height (m)", defaultBuildingHeight);

        if (GUILayout.Button("Generate Blockout Scene") && geoJsonFile != null)
        {
            ImportGeoJson(geoJsonFile.text);
        }
        if (GUILayout.Button("Merge All Abuja Corridors (Jigsaw Puzzle)"))
        {
            MergeAllAbujaCorridors();
        }
    }

    private void ImportGeoJson(string rawJson, string rootName = "Abuja_Corridor_Blockout", bool clearExisting = true)
    {
        if (clearExisting)
        {
            GameObject existing = GameObject.Find(rootName);
            if (existing != null)
                DestroyImmediate(existing);
        }

        GameObject root = new GameObject(rootName);
        GameObject groundRoadsParent = new GameObject("Roads_Ground");
        GameObject bridgeRoadsParent = new GameObject("Roads_Bridges");
        GameObject buildingsParent = new GameObject("Buildings_Massing");
        GameObject parksParent = new GameObject("Parks");

        groundRoadsParent.transform.SetParent(root.transform);
        bridgeRoadsParent.transform.SetParent(root.transform);
        buildingsParent.transform.SetParent(root.transform);
        parksParent.transform.SetParent(root.transform);

        Material matGroundRoad = MakeMat(new Color(0.20f, 0.21f, 0.24f));
        Material matBridge = MakeMat(new Color(0.36f, 0.38f, 0.44f));
        Material matBuilding = MakeMat(new Color(0.75f, 0.72f, 0.68f));
        Material matPark = MakeMat(new Color(0.24f, 0.44f, 0.24f));

        // Grab every coordinate pair first (supports pretty-printed Overpass Turbo JSON and compact JSON)
        var allCoordMatches = Regex.Matches(rawJson, @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]");
        if (allCoordMatches.Count == 0)
        {
            Debug.LogError("No coordinates found in GeoJSON.");
            return;
        }

        double minLon = double.MaxValue, maxLon = double.MinValue;
        double minLat = double.MaxValue, maxLat = double.MinValue;
        foreach (Match m in allCoordMatches)
        {
            double lon = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            double lat = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (lon < minLon) minLon = lon;
            if (lon > maxLon) maxLon = lon;
            if (lat < minLat) minLat = lat;
            if (lat > maxLat) maxLat = lat;
        }
        double originLon = useSharedAbujaOrigin ? SharedAbujaOriginLon : (minLon + maxLon) * 0.5;
        double originLat = useSharedAbujaOrigin ? SharedAbujaOriginLat : (minLat + maxLat) * 0.5;
        double metersPerLat = 111320.0;
        double metersPerLon = 111320.0 * Math.Cos(originLat * Math.PI / 180.0);

        Vector3 ToWorld(double lon, double lat, float y)
        {
            return new Vector3(
                (float)((lon - originLon) * metersPerLon),
                y,
                (float)((lat - originLat) * metersPerLat)
            );
        }

        // Split by GeoJSON Feature objects (whitespace-tolerant for Overpass Turbo exports)
        string[] features = Regex.Split(rawJson, @"\{\s*""type""\s*:\s*""Feature""");
        int roadCount = 0, bridgeCount = 0, bldgCount = 0, parkCount = 0;

        for (int i = 1; i < features.Length; i++)
        {
            string feat = features[i];
            bool isBridge = Regex.IsMatch(feat, @"""bridge""\s*:\s*""yes""") || Regex.IsMatch(feat, @"""layer""\s*:\s*""?[1-9]");
            bool isRoad = Regex.IsMatch(feat, @"""highway""\s*:");
            bool isMajor = Regex.IsMatch(feat, @"""(primary|trunk|motorway)""") || feat.Contains("Sani Abacha") || feat.Contains("Independence");
            bool isBuilding = Regex.IsMatch(feat, @"""building""\s*:");
            bool isPark = Regex.IsMatch(feat, @"""leisure""\s*:\s*""park""");

            bool isLine = Regex.IsMatch(feat, @"""LineString""");
            bool isPoly = Regex.IsMatch(feat, @"""Polygon""|""MultiPolygon""");

            var ptsMatches = Regex.Matches(feat, @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]");
            if (ptsMatches.Count < 2) continue;

            List<Vector3> pts = new List<Vector3>(ptsMatches.Count);
            float y = isBridge ? bridgeHeightOffset : (isPark ? -0.05f : 0f);
            foreach (Match pm in ptsMatches)
            {
                double lon = double.Parse(pm.Groups[1].Value, CultureInfo.InvariantCulture);
                double lat = double.Parse(pm.Groups[2].Value, CultureInfo.InvariantCulture);
                pts.Add(ToWorld(lon, lat, y));
            }

            if (isRoad && (isLine || isPoly))
            {
                float w = isMajor ? majorRoadWidth : defaultRoadWidth;
                GameObject roadObj = CreateRoadRibbon(isBridge ? $"Bridge_{bridgeCount++}" : $"Road_{roadCount++}", pts, w, isBridge ? matBridge : matGroundRoad);
                roadObj.transform.SetParent(isBridge ? bridgeRoadsParent.transform : groundRoadsParent.transform);
            }
            else if (isBuilding && includeBuildings && isPoly && pts.Count >= 3)
            {
                float h = defaultBuildingHeight;
                Match hm = Regex.Match(feat, @"""height""\s*:\s*""?(\d+(?:\.\d+)?)");
                if (hm.Success && float.TryParse(hm.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedH))
                    h = Mathf.Clamp(parsedH, 3.5f, 120f);
                Match nm = Regex.Match(feat, @"""name""\s*:\s*""([^""]+)""");
                string bName = nm.Success ? $"Bldg_{bldgCount++}_{nm.Groups[1].Value}" : $"Bldg_{bldgCount++}";
                GameObject bObj = CreateBuildingBlock(bName, pts, h, matBuilding);
                bObj.transform.SetParent(buildingsParent.transform);
            }
            else if (isPark && isPoly && pts.Count >= 3)
            {
                GameObject pObj = CreateBuildingBlock($"Park_{parkCount++}", pts, 0.05f, matPark);
                pObj.transform.SetParent(parksParent.transform);
            }
        }

        Debug.Log($"[GeoJsonBlockoutImporter] Done! Ground roads: {roadCount}, Bridges: {bridgeCount}, Buildings: {bldgCount}, Parks: {parkCount}");
    }

    private GameObject CreateRoadRibbon(string name, List<Vector3> pts, float width, Material mat)
    {
        GameObject go = new GameObject(name);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();
        float half = width * 0.5f;

        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]);
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.forward;
            else
                dir.Normalize();

            Vector3 side = Vector3.Cross(Vector3.up, dir) * half;
            verts.Add(pts[i] - side);
            verts.Add(pts[i] + side);

            if (i < pts.Count - 1)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mf.sharedMesh = mesh;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    private GameObject CreateBuildingBlock(string name, List<Vector3> pts, float height, Material mat)
    {
        Vector3 min = pts[0], max = pts[0];
        foreach (var p in pts)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Vector3 size = new Vector3(Mathf.Max(2f, max.x - min.x), height, Mathf.Max(2f, max.z - min.z));
        cube.transform.localScale = size;
        cube.transform.position = new Vector3((min.x + max.x) * 0.5f, height * 0.5f, (min.z + max.z) * 0.5f);
        return cube;
    }

    private Material MakeMat(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(s);
        m.color = c;
        return m;
    }
}
