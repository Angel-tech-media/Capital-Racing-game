using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public static class RaceWorldBuilder
{
    private static Material asphaltMat;
    private static Material asphaltPlainMat;
    private static Material curbGreenWhiteMat;
    private static Material curbRedWhiteMat;
    private static Material laneWhiteMat;
    private static Material laneYellowMat;
    private static Material barrierMat;
    private static Material barrierChevronMat;
    private static Material medianMat;
    private static Material lateriteShoulderMat;
    private static Material officeGlassMat;
    private static Material cbnBlueGlassMat;
    private static Material wtcGlassMat;
    private static Material nnpcBronzeGlassMat;
    private static Material hiltonFacadeMat;
    private static Material secretariatFacadeMat;
    private static Material commercialFacadeMat;
    private static Material ptdfGreenGlassMat;
    private static Material goldMat;
    private static Material whiteStoneMat;
    private static Material rockMat;
    private static Material waterMat;
    private static Material billboardAbujaMat;
    private static Material billboardAsoMat;
    private static Material billboardNitroMat;
    private static Material nigerianFlagMat;
    private static Material checkmarkMat;
    private static Material graffitiTag1Mat;
    private static Material graffitiTag2Mat;
    private static Material graffitiTag3Mat;
    private static Material graffitiTag4Mat;
    private static Material flyoverConcreteMat;
    private static Material underpassCeilingMat;
    private static Material streetLampGlowMat;
    private static Material terrainBiomeMat;
    private static Material highwayConcreteShoulderMat;
    private static Material guardrailSteelMat;
    private static Material guardrailReflectorMat;
    private static Material palmBarkMat;
    private static Material palmFrondMat;
    private static Material acaciaFoliageMat;
    private static Material roofConcreteMat;
    private static readonly List<Material> facadeMaterials = new List<Material>(12);
    private static PhysicsMaterial roadPhysicsMat;
    private static PhysicsMaterial buildingPhysicsMat;

    public static void SetNightBuildingEmission(float intensity)
    {
        float clamped = Mathf.Clamp(intensity, 0f, 3f);
        for (int i = 0; i < facadeMaterials.Count; i++)
        {
            Material m = facadeMaterials[i];
            if (m == null) continue;
            if (m.HasProperty("_EmissionColor"))
            {
                if (clamped > 0.01f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.white * clamped);
                }
                else
                {
                    m.SetColor("_EmissionColor", Color.black);
                }
            }
        }
    }

    private static bool worldCleaned;
    private static GameObject cachedRuntimeRoot;
    private static List<SplineSample> cachedGrandLoopSpline;
    private static Dictionary<long, List<int>> splineSpatialGrid;
    private const float SplineGridCellSize = 64f;
    private static readonly Dictionary<RaceBootstrap.RaceCourseMode, Vector3[]> cachedDenseWaypoints = new Dictionary<RaceBootstrap.RaceCourseMode, Vector3[]>();

    static bool IsAirportCorridorMode => AbujaRealGisData.IsLoaded && AbujaRealGisData.TryGetLandmark("AirportRoundabout", out _);

    static long PackGridKey(int cx, int cz)
    {
        return ((long)cx << 32) ^ (uint)cz;
    }

    static void RebuildSplineSpatialGrid()
    {
        if (cachedGrandLoopSpline == null || cachedGrandLoopSpline.Count == 0)
        {
            splineSpatialGrid = null;
            return;
        }
        splineSpatialGrid = new Dictionary<long, List<int>>(cachedGrandLoopSpline.Count);
        for (int i = 0; i < cachedGrandLoopSpline.Count; i++)
        {
            Vector3 p = cachedGrandLoopSpline[i].position;
            int cx = Mathf.FloorToInt(p.x / SplineGridCellSize);
            int cz = Mathf.FloorToInt(p.z / SplineGridCellSize);
            long key = PackGridKey(cx, cz);
            List<int> bucket;
            if (!splineSpatialGrid.TryGetValue(key, out bucket))
            {
                bucket = new List<int>(8);
                splineSpatialGrid[key] = bucket;
            }
            bucket.Add(i);
        }
    }

    public static float GetAbujaGroundHeight(float x, float z)
    {
        if (AbujaRealGisData.IsLoaded)
            return AbujaRealGisData.SampleDemHeight(x, z);

        // Fallback mathematical profile when offline GIS data is unavailable
        float dxStart = x;
        float dzStart = z;
        float startFlatFactor = 1f - Mathf.Exp(-(dxStart * dxStart + dzStart * dzStart) / (190f * 190f));
        float wuseRise = 4.8f * Mathf.Clamp01((z - 180f) / 1100f) * Mathf.Exp(-Mathf.Pow((x + 280f) / 950f, 2f));
        float dGwarinpaSq = (x + 935f) * (x + 935f) + (z - 2090f) * (z - 2090f);
        float gwarinpaHighland = 14.5f * Mathf.Exp(-dGwarinpaSq / (560f * 560f));
        float dLifeCamp = Mathf.Sqrt((x + 1450f) * (x + 1450f) + (z - 1950f) * (z - 1950f));
        float lifeCampWeight = 1f - Mathf.SmoothStep(245f, 430f, dLifeCamp);
        float lifeCampElevation = 9.5f * lifeCampWeight;
        float jabiZFactor = Mathf.Exp(-Mathf.Pow((z - 1300f) / 440f, 2f));
        float jabiShoreFactor = Mathf.Exp(-Mathf.Pow((x + 1255f) / 310f, 2f)) * jabiZFactor;
        float jabiZWindow = 1f - Mathf.SmoothStep(290f, 420f, Mathf.Abs(z - 1300f));
        float jabiDeepFactor = Mathf.Clamp01((-1248f - x) / 85f) * jabiZWindow;
        float jabiBasin = -2.2f * jabiShoreFactor - 3.0f * jabiDeepFactor;
        float dGateSq = (x + 480f) * (x + 480f) + (z + 420f) * (z + 420f);
        float cityGateDip = -1.8f * Mathf.Exp(-dGateSq / (360f * 360f));
        float dAsoSq = (x - 280f) * (x - 280f) + (z - 1550f) * (z - 1550f);
        float asoFoothill = 16.0f * Mathf.Exp(-dAsoSq / (310f * 310f));
        float dKatampeSq = (x + 520f) * (x + 520f) + (z - 2320f) * (z - 2320f);
        float katampeFoothill = 13.5f * Mathf.Exp(-dKatampeSq / (280f * 280f));
        float n1 = Mathf.PerlinNoise((x + 3000f) * 0.0018f, (z + 2000f) * 0.0018f) - 0.5f;
        float n2 = Mathf.PerlinNoise((x + 5100f) * 0.0042f, (z + 1100f) * 0.0042f) - 0.5f;
        float rolling = (n1 * 4.2f + n2 * 1.4f) * (1f - lifeCampWeight) * (1f - jabiDeepFactor);
        float baseH = (wuseRise + gwarinpaHighland + jabiBasin + cityGateDip + asoFoothill + katampeFoothill + rolling) * startFlatFactor;
        return Mathf.Lerp(baseH, lifeCampElevation, lifeCampWeight);
    }

    static void EnsureSplineReady()
    {
        if (cachedGrandLoopSpline == null || cachedGrandLoopSpline.Count < 4)
        {
            RaceBootstrap.EnsureRealGisCoursesLoaded();
            cachedGrandLoopSpline = SampleActiveGrandLoopSpline();
            RebuildSplineSpatialGrid();
        }
        else if (splineSpatialGrid == null)
        {
            RebuildSplineSpatialGrid();
        }
    }

    public static float GetRoadSurfaceY(float x, float z, float baseWaypointY = 0f)
    {
        if (AbujaRealGisData.IsLoaded)
        {
            EnsureSplineReady();
            if (cachedGrandLoopSpline != null && cachedGrandLoopSpline.Count >= 2)
            {
                int n = cachedGrandLoopSpline.Count;
                int bestIdx = -1;
                float bestSq = IsAirportCorridorMode ? (18f * 18f) : (26f * 26f);
                if (splineSpatialGrid != null)
                {
                    int cx = Mathf.FloorToInt(x / SplineGridCellSize);
                    int cz = Mathf.FloorToInt(z / SplineGridCellSize);
                    for (int gx = -1; gx <= 1; gx++)
                    {
                        for (int gz = -1; gz <= 1; gz++)
                        {
                            List<int> bucket;
                            if (!splineSpatialGrid.TryGetValue(PackGridKey(cx + gx, cz + gz), out bucket))
                                continue;
                            for (int b = 0; b < bucket.Count; b++)
                            {
                                int idx = bucket[b];
                                Vector3 p = cachedGrandLoopSpline[idx].position;
                                float dx = x - p.x;
                                float dz = z - p.z;
                                float sq = dx * dx + dz * dz;
                                if (sq < bestSq)
                                {
                                    bestSq = sq;
                                    bestIdx = idx;
                                }
                            }
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = cachedGrandLoopSpline[i].position;
                        float dx = x - p.x;
                        float dz = z - p.z;
                        float sq = dx * dx + dz * dz;
                        if (sq < bestSq)
                        {
                            bestSq = sq;
                            bestIdx = i;
                        }
                    }
                }
                if (bestIdx >= 0)
                {
                    int prevIdx = (bestIdx - 1 + n) % n;
                    int nextIdx = (bestIdx + 1) % n;
                    Vector3 cur = cachedGrandLoopSpline[bestIdx].position;
                    Vector3 prv = cachedGrandLoopSpline[prevIdx].position;
                    Vector3 nxt = cachedGrandLoopSpline[nextIdx].position;

                    float bestSegY = cur.y;
                    float bestSegSq = float.MaxValue;

                    // Test segment prev -> cur and cur -> next in XZ for smooth Y interpolation
                    for (int pass = 0; pass < 2; pass++)
                    {
                        Vector3 a = pass == 0 ? prv : cur;
                        Vector3 b = pass == 0 ? cur : nxt;
                        float abx = b.x - a.x;
                        float abz = b.z - a.z;
                        float lenSq = abx * abx + abz * abz;
                        float t = lenSq > 0.001f ? Mathf.Clamp01(((x - a.x) * abx + (z - a.z) * abz) / lenSq) : 0f;
                        float px = a.x + abx * t;
                        float pz = a.z + abz * t;
                        float dSq = (x - px) * (x - px) + (z - pz) * (z - pz);
                        if (dSq < bestSegSq)
                        {
                            bestSegSq = dSq;
                            bestSegY = Mathf.Lerp(a.y, b.y, t);
                        }
                    }
                    return bestSegY;
                }
            }
            return GetAbujaGroundHeight(x, z) + 0.16f;
        }

        float g = GetAbujaGroundHeight(x, z);
        return (baseWaypointY > 2.0f) ? (g + 5.2f) : (g + 0.16f);
    }

    public static Vector3[] GetDenseRoadWaypoints(RaceBootstrap.RaceCourseMode mode)
    {
        Vector3[] ro = GetDenseRoadWaypointsReadOnly(mode);
        return (Vector3[])ro.Clone();
    }

    public static Vector3[] GetDenseRoadWaypointsReadOnly(RaceBootstrap.RaceCourseMode mode)
    {
        Vector3[] cached;
        if (cachedDenseWaypoints.TryGetValue(mode, out cached) && cached != null && cached.Length > 0)
            return cached;

        RaceBootstrap.EnsureRealGisCoursesLoaded();
        List<Vector3> pts = new List<Vector3>();

        if (mode == RaceBootstrap.RaceCourseMode.LifeCampRoundaboutDrift)
        {
            const int count = 32;
            for (int i = 0; i <= count; i++)
            {
                float rad = (i % count) * Mathf.PI * 2f / count;
                float x = RaceBootstrap.LifeCampLoopCenter.x + Mathf.Sin(rad) * RaceBootstrap.LifeCampLoopRadiusX;
                float z = RaceBootstrap.LifeCampLoopCenter.z - Mathf.Cos(rad) * RaceBootstrap.LifeCampLoopRadiusZ;
                float y = GetAbujaGroundHeight(x, z) + 0.75f;
                pts.Add(new Vector3(x, y, z));
            }
        }
        else if (AbujaRealGisData.IsLoaded)
        {
            if (mode == RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM)
            {
                EnsureSplineReady();
                const int stride = 3; // ~45m spacing along dense ~15m spline
                for (int i = 0; i < cachedGrandLoopSpline.Count; i += stride)
                {
                    Vector3 p = cachedGrandLoopSpline[i].position;
                    pts.Add(new Vector3(p.x, p.y + 0.67f, p.z));
                }
                if (pts.Count > 0)
                    pts.Add(pts[0]);
            }
            else
            {
                Vector3[] raw = RaceBootstrap.GetCourseWaypoints(mode);
                for (int i = 0; i < raw.Length; i += 2)
                {
                    Vector3 p = raw[i];
                    p.y = GetRoadSurfaceY(p.x, p.z, p.y) + 0.67f;
                    pts.Add(p);
                }
                if (raw.Length > 1 && ((raw.Length - 1) % 2 != 0))
                {
                    Vector3 last = raw[raw.Length - 1];
                    last.y = GetRoadSurfaceY(last.x, last.z, last.y) + 0.67f;
                    pts.Add(last);
                }
            }
        }
        else if (mode == RaceBootstrap.RaceCourseMode.AbujaGrandCircuit_7_02KM)
        {
            Vector3[] raw = RaceBootstrap.GrandLoopRivalWaypoints;
            int n = (raw[0] == raw[raw.Length - 1]) ? raw.Length - 1 : raw.Length;
            const int sub = 4;
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = raw[(i - 1 + n) % n];
                Vector3 p1 = raw[i];
                Vector3 p2 = raw[(i + 1) % n];
                Vector3 p3 = raw[(i + 2) % n];
                float f1 = ToFlyoverOffset(p1.y);
                float f2 = ToFlyoverOffset(p2.y);

                for (int s = 0; s < sub; s++)
                {
                    float t = (float)s / sub;
                    Vector3 p = EvaluateCatmullRom(p0, p1, p2, p3, t);
                    float g = GetAbujaGroundHeight(p.x, p.z);
                    p.y = g + Mathf.SmoothStep(f1, f2, t) + 0.67f;
                    pts.Add(p);
                }
            }
            if (pts.Count > 0)
                pts.Add(pts[0]);
        }
        else
        {
            Vector3[] raw = RaceBootstrap.GetCourseWaypoints(mode);
            int n = raw.Length;
            const int sub = 4;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = raw[Mathf.Max(0, i - 1)];
                Vector3 p1 = raw[i];
                Vector3 p2 = raw[i + 1];
                Vector3 p3 = raw[Mathf.Min(n - 1, i + 2)];
                float f1 = ToFlyoverOffset(p1.y);
                float f2 = ToFlyoverOffset(p2.y);

                for (int s = 0; s < sub; s++)
                {
                    float t = (float)s / sub;
                    Vector3 p = EvaluateCatmullRom(p0, p1, p2, p3, t);
                    float g = GetAbujaGroundHeight(p.x, p.z);
                    p.y = g + Mathf.SmoothStep(f1, f2, t) + 0.67f;
                    pts.Add(p);
                }
            }
            if (n > 0)
            {
                Vector3 last = raw[n - 1];
                last.y = GetRoadSurfaceY(last.x, last.z, last.y) + 0.67f;
                pts.Add(last);
            }
        }

        Vector3[] result = pts.ToArray();
        cachedDenseWaypoints[mode] = result;
        return result;
    }

    public static bool IsTooCloseToAnyRoad(Vector3 pos, float minClearance)
    {
        EnsureSplineReady();

        float sqMin = minClearance * minClearance;
        if (splineSpatialGrid != null)
        {
            int cx = Mathf.FloorToInt(pos.x / SplineGridCellSize);
            int cz = Mathf.FloorToInt(pos.z / SplineGridCellSize);
            int cellRad = Mathf.Max(1, Mathf.CeilToInt(minClearance / SplineGridCellSize));
            for (int gx = -cellRad; gx <= cellRad; gx++)
            {
                for (int gz = -cellRad; gz <= cellRad; gz++)
                {
                    List<int> bucket;
                    if (!splineSpatialGrid.TryGetValue(PackGridKey(cx + gx, cz + gz), out bucket))
                        continue;
                    for (int b = 0; b < bucket.Count; b++)
                    {
                        Vector3 sp = cachedGrandLoopSpline[bucket[b]].position;
                        float dx = pos.x - sp.x;
                        float dz = pos.z - sp.z;
                        if (dx * dx + dz * dz < sqMin)
                            return true;
                    }
                }
            }
        }
        else
        {
            for (int i = 0; i < cachedGrandLoopSpline.Count; i++)
            {
                float dx = pos.x - cachedGrandLoopSpline[i].position.x;
                float dz = pos.z - cachedGrandLoopSpline[i].position.z;
                if (dx * dx + dz * dz < sqMin)
                    return true;
            }
        }

        // Guard Life Camp Drift Arena oval ring
        float ldx = (pos.x - RaceBootstrap.LifeCampLoopCenter.x) / RaceBootstrap.LifeCampLoopRadiusX;
        float ldz = (pos.z - RaceBootstrap.LifeCampLoopCenter.z) / RaceBootstrap.LifeCampLoopRadiusZ;
        float radialNorm = Mathf.Sqrt(ldx * ldx + ldz * ldz);
        if (Mathf.Abs(radialNorm - 1f) * 185f < minClearance)
            return true;

        return false;
    }

    public static void EnsureCleanWorld()
    {
        if (worldCleaned && cachedRuntimeRoot != null)
            return;

        GameObject existingRoot = GameObject.Find("AbujaCentralArea_Runtime");
        if (existingRoot != null && existingRoot.transform.Find("OSM_Abuja_AirportGIS_V25_Flag") != null)
        {
            cachedRuntimeRoot = existingRoot;
            if (!worldCleaned)
            {
                worldCleaned = true;
                DisableLegacySceneRoadObstacles();
            }
            return;
        }

        worldCleaned = true;
        DisableLegacySceneRoadObstacles();

        GameObject[] allObjects = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        foreach (GameObject go in allObjects)
        {
            if (go != null && go.name == "AbujaCentralArea_Runtime" && go.transform.Find("OSM_Abuja_AirportGIS_V25_Flag") == null)
            {
                go.SetActive(false);
                Object.Destroy(go);
            }
        }

        Build();
    }

    public static void Build()
    {
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        QualitySettings.globalTextureMipmapLimit = 0;
        if (Camera.main != null)
        {
            Camera.main.farClipPlane = Application.isMobilePlatform ? 7500f : 16000f;
        }

        AbujaRealGisData.EnsureLoaded();
        RaceBootstrap.EnsureRealGisCoursesLoaded();
        AbujaBillboardAdManager.EnsureInstance();
        AbujaAtmosphereManager.EnsureInstance().ClearStreetlightPositions();
        DisableLegacySceneRoadObstacles();

        GameObject existing = GameObject.Find("AbujaCentralArea_Runtime");
        if (existing != null && existing.transform.Find("OSM_Abuja_AirportGIS_V25_Flag") != null)
        {
            cachedRuntimeRoot = existing;
            return;
        }
        if (existing != null)
        {
            existing.SetActive(false);
            Object.Destroy(existing);
        }

        GameObject root = new GameObject("AbujaCentralArea_Runtime");
        cachedRuntimeRoot = root;
        GameObject markerFlag = new GameObject("OSM_Abuja_AirportGIS_V25_Flag");
        markerFlag.transform.SetParent(root.transform);
        GameObject legacyFlag = new GameObject("PaintedRoadMarkerFlag");
        legacyFlag.transform.SetParent(root.transform);

        InitializeMaterials();

        // Sample spline BEFORE terrain generation so topography cleanly carves below the road corridor
        cachedDenseWaypoints.Clear();
        cachedGrandLoopSpline = SampleActiveGrandLoopSpline();
        RebuildSplineSpatialGrid();

        // 1. Real Satellite + 30m DEM Carved Abuja Topography terrain & outer boundary colliders
        BuildMainBoulevard(root);

        // 2. Continuous procedural stitched Mesh expressway + batched real OSM buildings + real Jabi Lake
        BuildGrandLoopRoadNetwork(root);

        // 3. Hero Abuja 3D Landmarks placed cleanly at real GPS coordinates
        if (IsAirportCorridorMode)
        {
            BuildAbujaCityGateMonument(root);
            BuildWuyeAndNationalStadiumFlyover(root);
            BuildAirportCorridorLandmarks(root);
            BuildLifeCampDriftArena(root);
            BuildSpectatorCrowds(root);
        }
        else
        {
            BuildNationalMosque(root);
            BuildCentralMosqueFlyoversAndGraffiti(root);
            BuildSilverbirdCurveToWuseZone4(root);
            BuildMabushiBridgeAndInterchange(root);
            if (!AbujaRealGisData.IsLoaded)
                BuildGwarinpaRoundaboutAndFlyover(root);
            BuildLifeCampDriftArena(root);
            BuildJabiLakeWaterfrontAndMall(root);
            BuildAirportJunctionTransitHub(root);
            BuildWuyeAndNationalStadiumFlyover(root);
            BuildAbujaCityGateMonument(root);
            BuildCentralBusinessDistrictCore(root);
            BuildChurchgateTowers(root);
            if (!AbujaRealGisData.IsLoaded)
                BuildAsoRockBackdrop(root);
            BuildSpectatorCrowds(root);
        }

        AbujaRush.Environment.AbujaTrafficLightSystem.SpawnIntoWorld(
            root.transform,
            GetDenseRoadWaypointsReadOnly(RaceBootstrap.ActiveCourseMode),
            IsAirportCorridorMode);

        AbujaRush.Environment.AbujaFullCityLoader.EnsureInstance().BuildDistrictLandmarks(root.transform);

        DisableLegacySceneRoadObstacles();
    }

    public static void DisableLegacySceneRoadObstacles()
    {
        GameObject[] allObjects = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        foreach (GameObject go in allObjects)
        {
            if (go == null)
                continue;

            string n = go.name.Trim();
            if (n.StartsWith("LaneDash") ||
                n.StartsWith("CentreLine") ||
                n.StartsWith("LeftBarrier") ||
                n.StartsWith("RightBarrier") ||
                n == "RaceRoad" || n == "RaceGround" || n.StartsWith("RaceGround") ||
                n.StartsWith("Lane Divider") ||
                n.StartsWith("Center Line") ||
                n.StartsWith("Edge Line") ||
                n.StartsWith("Crosswalk Stripe") ||
                n.StartsWith("Grid Box") ||
                n.StartsWith("Start Line Banner") ||
                n.StartsWith("Dash_") ||
                n.StartsWith("CenterDivider") ||
                n.StartsWith("LeftShoulderLine") ||
                n.StartsWith("RightShoulderLine") ||
                n.StartsWith("Unity Fountain") ||
                n.StartsWith("Abuja Main Boulevard") ||
                n.StartsWith("Abuja Sidewalk Plaza"))
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = false;
                    Object.Destroy(col);
                }
                go.SetActive(false);
            }
        }

        GameObject runtimeRoot = GameObject.Find("AbujaCentralArea_Runtime");
        Collider[] allColliders = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
        foreach (Collider col in allColliders)
        {
            if (col == null || col.gameObject == null)
                continue;

            if (runtimeRoot != null && col.transform.IsChildOf(runtimeRoot.transform))
                continue;

            string n = col.gameObject.name.Trim();

            if (n.StartsWith("Checkpoint_") || n == "FinishLine")
            {
                col.isTrigger = true;
                Renderer r = col.GetComponent<Renderer>();
                if (r != null)
                    r.enabled = false;
                continue;
            }

            bool isAllowedSolid =
                n == "PlayerCar" ||
                n == "ContinuousRoadCollider" ||
                n.StartsWith("GrandLoop_") ||
                n.StartsWith("Flyover") ||
                n.StartsWith("Bridge") ||
                n.StartsWith("CityBoundary") ||
                n.StartsWith("Roundabout") ||
                n.StartsWith("Wuse") ||
                n.StartsWith("Kado") ||
                n.StartsWith("Gwarinpa") ||
                n.StartsWith("Mabushi") ||
                n.StartsWith("Jabi") ||
                n.StartsWith("LifeCamp") ||
                n.StartsWith("Stadium") ||
                n.StartsWith("CityGate") ||
                n.StartsWith("WTC") ||
                n.StartsWith("CBN") ||
                n.StartsWith("NNPC") ||
                n.StartsWith("Churchgate") ||
                n.StartsWith("Mosque") ||
                n.StartsWith("Ramp_") ||
                n.StartsWith("StuntRamp") ||
                n.StartsWith("TrafficCar") ||
                n.StartsWith("RivalCar");

            if (!isAllowedSolid)
            {
                col.enabled = false;
            }
        }
    }

    static void InitializeMaterials()
    {
        roadPhysicsMat = new PhysicsMaterial("AsphaltRoadPhysics")
        {
            dynamicFriction = 0.82f,
            staticFriction = 0.95f,
            bounciness = 0.0f,
            frictionCombine = PhysicsMaterialCombine.Average,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        buildingPhysicsMat = new PhysicsMaterial("SolidBuildingPhysics")
        {
            dynamicFriction = 0.75f,
            staticFriction = 0.90f,
            bounciness = 0.15f,
            frictionCombine = PhysicsMaterialCombine.Average,
            bounceCombine = PhysicsMaterialCombine.Average
        };

        asphaltMat = CreateAsphaltMaterial(true);
        asphaltPlainMat = CreateAsphaltMaterial(false);
        curbGreenWhiteMat = CreateStripedMaterial("Runtime_CurbGreenWhite", new Color(0.01f, 0.52f, 0.22f), Color.white, 8);
        curbRedWhiteMat = CreateStripedMaterial("Runtime_CurbRedWhite", new Color(0.85f, 0.12f, 0.12f), Color.white, 8);
        laneWhiteMat = CreateMaterial("Runtime_LaneWhite", new Color(0.95f, 0.95f, 0.92f), 0.1f, 0.15f);
        laneYellowMat = CreateMaterial("Runtime_LaneYellow", new Color(1f, 0.82f, 0.08f), 0.1f, 0.15f);
        barrierMat = CreateMaterial("Runtime_Barrier", new Color(0.72f, 0.74f, 0.77f), 0.3f, 0.2f);
        barrierChevronMat = CreateChevronMaterial();
        medianMat = CreateMaterial("Runtime_MedianGreen", new Color(0.08f, 0.34f, 0.14f), 0.05f, 0.05f);
        lateriteShoulderMat = CreateLateriteShoulderMaterial();

        facadeMaterials.Clear();
        officeGlassMat = CreateBuildingFacadeMaterial("Runtime_OfficeGlass", new Color(0.16f, 0.24f, 0.34f), new Color(0.28f, 0.56f, 0.80f), new Color(1.0f, 0.88f, 0.62f), 8, 16, 0.88f, 0.68f);
        cbnBlueGlassMat = CreateBuildingFacadeMaterial("Runtime_CBNGlass", new Color(0.08f, 0.28f, 0.42f), new Color(0.18f, 0.64f, 0.84f), new Color(1.0f, 0.86f, 0.52f), 10, 22, 0.92f, 0.80f);
        wtcGlassMat = CreateBuildingFacadeMaterial("Runtime_WTCGlass", new Color(0.14f, 0.20f, 0.30f), new Color(0.38f, 0.68f, 0.92f), new Color(0.95f, 0.96f, 1.0f), 10, 24, 0.94f, 0.85f);
        nnpcBronzeGlassMat = CreateBuildingFacadeMaterial("Runtime_NNPCBronze", new Color(0.24f, 0.17f, 0.11f), new Color(0.46f, 0.34f, 0.20f), new Color(1.0f, 0.82f, 0.48f), 8, 15, 0.88f, 0.78f);
        hiltonFacadeMat = CreateBuildingFacadeMaterial("Runtime_HiltonFacade", new Color(0.86f, 0.82f, 0.75f), new Color(0.20f, 0.28f, 0.38f), new Color(1.0f, 0.84f, 0.50f), 12, 14, 0.48f, 0.22f);
        secretariatFacadeMat = CreateBuildingFacadeMaterial("Runtime_SecretariatFacade", new Color(0.76f, 0.63f, 0.48f), new Color(0.18f, 0.26f, 0.34f), new Color(1.0f, 0.82f, 0.54f), 14, 8, 0.38f, 0.16f);
        commercialFacadeMat = CreateBuildingFacadeMaterial("Runtime_CommercialFacade", new Color(0.80f, 0.81f, 0.83f), new Color(0.18f, 0.36f, 0.52f), new Color(0.95f, 0.94f, 0.88f), 8, 10, 0.68f, 0.42f);
        ptdfGreenGlassMat = CreateBuildingFacadeMaterial("Runtime_PTDFGreenGlass", new Color(0.06f, 0.28f, 0.20f), new Color(0.14f, 0.62f, 0.44f), new Color(0.85f, 1.0f, 0.82f), 8, 14, 0.90f, 0.76f);
        roofConcreteMat = CreateMaterial("Runtime_AbujaRoofConcrete", new Color(0.275f, 0.282f, 0.298f), 0.10f, 0.04f);

        goldMat = CreateMaterial("Runtime_Gold", new Color(1f, 0.76f, 0.14f), 0.85f, 0.8f);
        whiteStoneMat = CreateMaterial("Runtime_WhiteStone", new Color(0.92f, 0.91f, 0.88f), 0.15f, 0.2f);
        rockMat = CreateAsoRockMaterial();
        waterMat = CreateJabiWaterMaterial();

        nigerianFlagMat = CreateNigerianFlagMaterial();
        checkmarkMat = CreateCheckeredMaterial();
        billboardAbujaMat = CreateBillboardMaterial(new Color(0.01f, 0.45f, 0.22f), Color.white, "ABUJA GRAND PRIX");
        billboardAsoMat = CreateBillboardMaterial(new Color(0.12f, 0.15f, 0.35f), new Color(1f, 0.8f, 0.1f), "ASO ROCK HYPERDRIVE");
        billboardNitroMat = CreateBillboardMaterial(new Color(0.65f, 0.08f, 0.12f), new Color(0.2f, 0.9f, 1f), "NITRO NIGERIA");

        graffitiTag1Mat = CreateGraffitiMuralMaterial("Graffiti/graffiti_abuja_kings", "Runtime_Graffiti_Naija", new Color(0.22f, 0.24f, 0.25f), new Color(0.01f, 0.85f, 0.35f), new Color(1.0f, 0.82f, 0.08f), Color.white);
        graffitiTag2Mat = CreateGraffitiMuralMaterial("Graffiti/graffiti_wuse_drift", "Runtime_Graffiti_Electric", new Color(0.18f, 0.18f, 0.22f), new Color(0.0f, 0.9f, 1.0f), new Color(1.0f, 0.15f, 0.65f), new Color(0.85f, 0.3f, 1.0f));
        graffitiTag3Mat = CreateGraffitiMuralMaterial("Graffiti/graffiti_9ja_nitro", "Runtime_Graffiti_Fire", new Color(0.22f, 0.20f, 0.18f), new Color(1.0f, 0.38f, 0.05f), new Color(1.0f, 0.9f, 0.1f), new Color(0.95f, 0.1f, 0.2f));
        graffitiTag4Mat = CreateGraffitiMuralMaterial("Graffiti/graffiti_aso_speed", "Runtime_Graffiti_Aso", new Color(0.18f, 0.22f, 0.20f), new Color(0.05f, 0.85f, 0.72f), new Color(1.0f, 0.84f, 0.18f), new Color(0.45f, 1.0f, 0.25f));
        flyoverConcreteMat = CreateFlyoverConcreteMaterial();
        underpassCeilingMat = CreateMaterial("Runtime_UnderpassCeiling", new Color(0.15f, 0.16f, 0.18f), 0.15f, 0.02f);
        streetLampGlowMat = CreateEmissiveMaterial("Runtime_StreetLampGlow", new Color(1f, 0.92f, 0.76f), new Color(5.2f, 4.0f, 2.1f));
        terrainBiomeMat = CreateAbujaTerrainBiomeMaterial();
        highwayConcreteShoulderMat = CreateConcreteShoulderMaterial();
        guardrailSteelMat = CreateMaterial("Runtime_GuardrailSteel", new Color(0.62f, 0.65f, 0.69f), 0.68f, 0.82f);
        guardrailReflectorMat = CreateEmissiveMaterial("Runtime_GuardrailReflector", new Color(1.0f, 0.72f, 0.12f), new Color(2.4f, 1.4f, 0.18f));
        palmBarkMat = CreateMaterial("Runtime_PalmBark", new Color(0.32f, 0.23f, 0.16f), 0.10f, 0.0f);
        palmFrondMat = CreatePalmFrondMaterial();
        acaciaFoliageMat = CreateAcaciaFoliageMaterial();
    }

    static void BuildMainBoulevard(GameObject root)
    {
        // High-Resolution 6x4 Chunked DEM + 4K Satellite Terrain with guaranteed road clearance
        // (innerCarveR > vertex spacing guarantees zero terrain triangles poke through the road!)
        float minX = -2150f, maxX = 550f, minZ = -800f, maxZ = 2800f;
        int nx = 160, nz = 192;
        int chunksX = 4, chunksZ = 2;
        if (AbujaRealGisData.IsLoaded)
        {
            AbujaGisManifest d = AbujaRealGisData.Data;
            minX = d.minX;
            maxX = d.maxX;
            minZ = d.minZ;
            maxZ = d.maxZ;
            if (Application.isMobilePlatform)
            {
                chunksX = 4; chunksZ = 2;
                nx = 385; nz = 225; // divisible by 4 and 2
            }
            else
            {
                chunksX = 6; chunksZ = 4;
                nx = 721; nz = 385; // ~37.8m X spacing, ~36.9m Z spacing (6x4 chunks of 121x97 verts)
            }
        }
        else
        {
            chunksX = 2; chunksZ = 2;
            nx = 161; nz = 193;
        }

        const float carveCell = 60f;
        Dictionary<long, List<Vector3>> carveGrid = null;
        if (cachedGrandLoopSpline != null)
        {
            carveGrid = new Dictionary<long, List<Vector3>>(cachedGrandLoopSpline.Count + 1);
            for (int i = 0; i < cachedGrandLoopSpline.Count; i++)
            {
                Vector3 gp = cachedGrandLoopSpline[i].position;
                // Always carve against road base (subtracting flyOffset) so hills never bury ground roads OR flyover decks
                gp.y -= cachedGrandLoopSpline[i].flyOffset;
                long key = PackGridKey(Mathf.FloorToInt(gp.x / carveCell), Mathf.FloorToInt(gp.z / carveCell));
                List<Vector3> bucket;
                if (!carveGrid.TryGetValue(key, out bucket))
                {
                    bucket = new List<Vector3>(8);
                    carveGrid[key] = bucket;
                }
                bucket.Add(gp);
            }
        }

        bool compactGis = AbujaRealGisData.IsLoaded && (maxX - minX) < 10000f;
        float innerCarveR = compactGis ? 22f : (AbujaRealGisData.IsLoaded ? 48f : 28f);
        float outerBlendR = compactGis ? 56f : (AbujaRealGisData.IsLoaded ? 115f : 64f);
        float outerBlendSq = outerBlendR * outerBlendR;
        bool hasJabiPoly = AbujaRealGisData.IsLoaded && AbujaRealGisData.Data.jabiPolyX != null && AbujaRealGisData.Data.jabiPolyX.Length >= 3;
        float lakeCutoffY = hasJabiPoly ? (AbujaRealGisData.Data.jabiWaterY - 0.4f) : -9999f;

        // Compute full carved heightfield first so adjacent chunks share exact seam heights & normals
        float[] heights = new float[nx * nz];
        for (int iz = 0; iz < nz; iz++)
        {
            float vz = (float)iz / (nz - 1);
            float wz = Mathf.Lerp(minZ, maxZ, vz);
            for (int ix = 0; ix < nx; ix++)
            {
                float ux = (float)ix / (nx - 1);
                float wx = Mathf.Lerp(minX, maxX, ux);
                float rawH = GetAbujaGroundHeight(wx, wz);
                float h = rawH - 0.04f;
                bool nearRoad = false;

                if (h > lakeCutoffY && carveGrid != null)
                {
                    float bestSq = outerBlendSq;
                    float minRoadY = float.MaxValue;
                    int gx0 = Mathf.FloorToInt(wx / carveCell);
                    int gz0 = Mathf.FloorToInt(wz / carveCell);
                    for (int dxCell = -2; dxCell <= 2; dxCell++)
                    {
                        for (int dzCell = -2; dzCell <= 2; dzCell++)
                        {
                            List<Vector3> bucket;
                            if (!carveGrid.TryGetValue(PackGridKey(gx0 + dxCell, gz0 + dzCell), out bucket))
                                continue;
                            for (int r = 0; r < bucket.Count; r++)
                            {
                                Vector3 gp = bucket[r];
                                float dx = wx - gp.x;
                                float dz = wz - gp.z;
                                float sq = dx * dx + dz * dz;
                                if (sq < outerBlendSq)
                                {
                                    nearRoad = true;
                                    if (sq < bestSq) bestSq = sq;
                                    if (gp.y < minRoadY) minRoadY = gp.y;
                                }
                            }
                        }
                    }

                    if (nearRoad)
                    {
                        float d = Mathf.Sqrt(bestSq);
                        float carvedY = Mathf.Min(h, minRoadY - 1.45f);
                        h = (d < innerCarveR)
                            ? carvedY
                            : Mathf.Lerp(carvedY, h, Mathf.SmoothStep(innerCarveR, outerBlendR, d));
                    }
                }

                // Subtle 1.28x vertical relief on elevated flanking Abuja ridges outside the road corridor
                if (!nearRoad && h > lakeCutoffY && IsAirportCorridorMode)
                {
                    float valleyRef = compactGis ? -24f : -65f;
                    if (h > valleyRef)
                    {
                        h = valleyRef + (h - valleyRef) * 1.28f;
                    }
                }

                heights[iz * nx + ix] = h;
            }
        }

        // Compute smooth world-space normals across full heightfield so chunk seams are 100% invisible
        float dxWorld = (maxX - minX) / (nx - 1);
        float dzWorld = (maxZ - minZ) / (nz - 1);
        Vector3[] normals = new Vector3[nx * nz];
        for (int iz = 0; iz < nz; iz++)
        {
            int zm = Mathf.Max(0, iz - 1);
            int zp = Mathf.Min(nz - 1, iz + 1);
            float zSpan = (zp - zm) * dzWorld;
            for (int ix = 0; ix < nx; ix++)
            {
                int xm = Mathf.Max(0, ix - 1);
                int xp = Mathf.Min(nx - 1, ix + 1);
                float xSpan = (xp - xm) * dxWorld;
                float dHdx = (heights[iz * nx + xp] - heights[iz * nx + xm]) / Mathf.Max(0.01f, xSpan);
                float dHdz = (heights[zp * nx + ix] - heights[zm * nx + ix]) / Mathf.Max(0.01f, zSpan);
                normals[iz * nx + ix] = new Vector3(-dHdx, 1f, -dHdz).normalized;
            }
        }

        // Split into frustum-culled terrain chunks sharing exact edge vertices and normals
        int cellPerChunkX = (nx - 1) / chunksX;
        int cellPerChunkZ = (nz - 1) / chunksZ;
        GameObject terrainRoot = new GameObject("GrandLoop_TopographyTerrain");
        terrainRoot.transform.SetParent(root.transform, false);

        for (int cz = 0; cz < chunksZ; cz++)
        {
            int zStart = cz * cellPerChunkZ;
            int zEnd = (cz == chunksZ - 1) ? (nz - 1) : (zStart + cellPerChunkZ);
            int cNz = zEnd - zStart + 1;

            for (int cx = 0; cx < chunksX; cx++)
            {
                int xStart = cx * cellPerChunkX;
                int xEnd = (cx == chunksX - 1) ? (nx - 1) : (xStart + cellPerChunkX);
                int cNx = xEnd - xStart + 1;

                Vector3[] cVerts = new Vector3[cNx * cNz];
                Vector3[] cNorms = new Vector3[cNx * cNz];
                Vector2[] cUvs = new Vector2[cNx * cNz];
                int[] cTris = new int[(cNx - 1) * (cNz - 1) * 6];

                for (int lz = 0; lz < cNz; lz++)
                {
                    int iz = zStart + lz;
                    float vz = (float)iz / (nz - 1);
                    float wz = Mathf.Lerp(minZ, maxZ, vz);
                    for (int lx = 0; lx < cNx; lx++)
                    {
                        int ix = xStart + lx;
                        float ux = (float)ix / (nx - 1);
                        float wx = Mathf.Lerp(minX, maxX, ux);
                        int gIdx = iz * nx + ix;
                        int lIdx = lz * cNx + lx;
                        cVerts[lIdx] = new Vector3(wx, heights[gIdx], wz);
                        cNorms[lIdx] = normals[gIdx];
                        cUvs[lIdx] = new Vector2(ux, vz);
                    }
                }

                int t = 0;
                for (int lz = 0; lz < cNz - 1; lz++)
                {
                    for (int lx = 0; lx < cNx - 1; lx++)
                    {
                        int i00 = lz * cNx + lx;
                        int i10 = i00 + 1;
                        int i01 = i00 + cNx;
                        int i11 = i01 + 1;
                        cTris[t++] = i00; cTris[t++] = i01; cTris[t++] = i10;
                        cTris[t++] = i10; cTris[t++] = i01; cTris[t++] = i11;
                    }
                }

                Mesh chunkMesh = new Mesh();
                chunkMesh.name = $"AbujaTopographyChunk_{cx}_{cz}";
                chunkMesh.vertices = cVerts;
                chunkMesh.normals = cNorms;
                chunkMesh.uv = cUvs;
                chunkMesh.triangles = cTris;
                chunkMesh.RecalculateTangents();
                chunkMesh.RecalculateBounds();

                GameObject chunkObj = new GameObject($"GrandLoop_TopographyChunk_{cx}_{cz}");
                chunkObj.transform.SetParent(terrainRoot.transform, false);
                MeshFilter mf = chunkObj.AddComponent<MeshFilter>();
                mf.sharedMesh = chunkMesh;
                MeshRenderer mr = chunkObj.AddComponent<MeshRenderer>();
                mr.material = terrainBiomeMat;

                MeshCollider mc = chunkObj.AddComponent<MeshCollider>();
                mc.sharedMesh = chunkMesh;
                mc.material = roadPhysicsMat;
            }
        }

        // Open-World outer district boundary colliders spanning full DEM elevation range (-120m..+450m)
        float midX = (minX + maxX) * 0.5f;
        float midZ = (minZ + maxZ) * 0.5f;
        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;
        CreateSolidCube(root, "CityBoundary West", new Vector3(minX, 165f, midZ), new Vector3(4f, 570f, spanZ), barrierChevronMat);
        CreateSolidCube(root, "CityBoundary East", new Vector3(maxX, 165f, midZ), new Vector3(4f, 570f, spanZ), barrierChevronMat);
        CreateSolidCube(root, "CityBoundary South", new Vector3(midX, 165f, minZ), new Vector3(spanX, 570f, 4f), barrierChevronMat);
        CreateSolidCube(root, "CityBoundary North", new Vector3(midX, 165f, maxZ), new Vector3(spanX, 570f, 4f), barrierChevronMat);
    }

    // ==============================================================================
    // CONTINUOUS PROCEDURAL MESH HIGHWAY & SPLINE ROAD NETWORK
    // ==============================================================================
    private struct SplineSample
    {
        public Vector3 position;
        public Vector3 forward;
        public Vector3 right;
        public float distance;
        public float flyOffset;
        public float bankDeg;
    }

    static Vector3 EvaluateCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    static float ToFlyoverOffset(float waypointY)
    {
        return (waypointY > 2.0f) ? 5.2f : 0.08f;
    }

    static List<SplineSample> SampleActiveGrandLoopSpline()
    {
        if (AbujaRealGisData.IsLoaded)
            return SampleRealGisSpline(AbujaRealGisData.Data, 2);
        return SampleClosedSpline(RaceBootstrap.GrandLoopRivalWaypoints, 12);
    }

    static List<SplineSample> SampleRealGisSpline(AbujaGisManifest data, int subdivisions = 2)
    {
        List<SplineSample> samples = new List<SplineSample>();
        int n = data.routeX.Length;
        if (n < 3) return samples;

        float cumDist = 0f;
        Vector3 prevPos = Vector3.zero;

        for (int i = 0; i < n; i++)
        {
            int i0 = (i - 1 + n) % n;
            int i1 = i;
            int i2 = (i + 1) % n;
            int i3 = (i + 2) % n;

            Vector3 p0 = new Vector3(data.routeX[i0], data.routeY[i0], data.routeZ[i0]);
            Vector3 p1 = new Vector3(data.routeX[i1], data.routeY[i1], data.routeZ[i1]);
            Vector3 p2 = new Vector3(data.routeX[i2], data.routeY[i2], data.routeZ[i2]);
            Vector3 p3 = new Vector3(data.routeX[i3], data.routeY[i3], data.routeZ[i3]);

            float f1 = (data.routeFlyOffset != null && i1 < data.routeFlyOffset.Length) ? data.routeFlyOffset[i1] : 0.08f;
            float f2 = (data.routeFlyOffset != null && i2 < data.routeFlyOffset.Length) ? data.routeFlyOffset[i2] : 0.08f;

            for (int s = 0; s < subdivisions; s++)
            {
                float t = (float)s / subdivisions;
                Vector3 pos = EvaluateCatmullRom(p0, p1, p2, p3, t);
                float flyOffset = Mathf.SmoothStep(f1, f2, t);
                pos.y = Mathf.Lerp(data.routeY[i1], data.routeY[i2], t) + flyOffset;

                Vector3 posNext = EvaluateCatmullRom(p0, p1, p2, p3, t + 0.04f);
                Vector3 fwd = posNext - pos;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();

                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                if (samples.Count > 0)
                    cumDist += Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(prevPos.x, 0f, prevPos.z));

                samples.Add(new SplineSample
                {
                    position = pos,
                    forward = fwd,
                    right = right,
                    distance = cumDist,
                    flyOffset = flyOffset,
                    bankDeg = 0f
                });
                prevPos = pos;
            }
        }

        int total = samples.Count;
        for (int i = 0; i < total; i++)
        {
            SplineSample cur = samples[i];
            bool isFlyover = cur.flyOffset > 0.55f;
            bool nearStart = (i < 8 || i > total - 8);
            if (isFlyover || nearStart)
                continue;

            Vector3 prevFwd = samples[(i - 2 + total) % total].forward;
            Vector3 nextFwd = samples[(i + 2) % total].forward;
            float turnDot = Vector3.Dot((nextFwd - prevFwd), cur.right);
            float rawBankDeg = Mathf.Clamp(turnDot * 9f, -3.0f, 3.0f);
            float rad = rawBankDeg * Mathf.Deg2Rad;
            cur.bankDeg = rawBankDeg;
            cur.right = (cur.right * Mathf.Cos(rad) - Vector3.up * Mathf.Sin(rad)).normalized;
            cur.position.y += Mathf.Abs(Mathf.Sin(rad)) * 11.5f;
            samples[i] = cur;
        }

        return samples;
    }

    static List<SplineSample> SampleClosedSpline(Vector3[] controlPoints, int subdivisions = 12)
    {
        List<SplineSample> samples = new List<SplineSample>();
        int count = controlPoints.Length;
        if (count < 3) return samples;

        int N = (controlPoints[0] == controlPoints[count - 1]) ? count - 1 : count;

        float cumDist = 0f;
        Vector3 prevPos = Vector3.zero;

        for (int i = 0; i < N; i++)
        {
            Vector3 p0 = controlPoints[(i - 1 + N) % N];
            Vector3 p1 = controlPoints[i];
            Vector3 p2 = controlPoints[(i + 1) % N];
            Vector3 p3 = controlPoints[(i + 2) % N];

            float f1 = ToFlyoverOffset(p1.y);
            float f2 = ToFlyoverOffset(p2.y);

            for (int s = 0; s < subdivisions; s++)
            {
                float t = (float)s / subdivisions;
                Vector3 pos = EvaluateCatmullRom(p0, p1, p2, p3, t);

                float flyOffset = Mathf.SmoothStep(f1, f2, t);
                float groundY = GetAbujaGroundHeight(pos.x, pos.z);
                pos.y = groundY + flyOffset;

                float tNext = t + 0.02f;
                Vector3 posNext = EvaluateCatmullRom(p0, p1, p2, p3, tNext);
                Vector3 fwd = posNext - pos;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();

                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

                if (samples.Count > 0)
                {
                    cumDist += Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(prevPos.x, 0f, prevPos.z));
                }

                samples.Add(new SplineSample
                {
                    position = pos,
                    forward = fwd,
                    right = right,
                    distance = cumDist,
                    flyOffset = flyOffset,
                    bankDeg = 0f
                });

                prevPos = pos;
            }
        }

        // Apply smooth Asphalt-style corner banking on ground curves (capped ±3.2° with elevated centerline so edges never clip terrain)
        int total = samples.Count;
        for (int i = 0; i < total; i++)
        {
            SplineSample cur = samples[i];
            bool isFlyover = cur.flyOffset > 0.55f;
            bool nearStart = (cur.position.x * cur.position.x + cur.position.z * cur.position.z) < (115f * 115f);
            if (isFlyover || nearStart)
                continue;

            Vector3 prevFwd = samples[(i - 3 + total) % total].forward;
            Vector3 nextFwd = samples[(i + 3) % total].forward;
            float turnDot = Vector3.Dot((nextFwd - prevFwd), cur.right);
            float rawBankDeg = Mathf.Clamp(turnDot * 9f, -3.2f, 3.2f);
            float rad = rawBankDeg * Mathf.Deg2Rad;
            cur.bankDeg = rawBankDeg;
            cur.right = (cur.right * Mathf.Cos(rad) - Vector3.up * Mathf.Sin(rad)).normalized;
            cur.position.y += Mathf.Abs(Mathf.Sin(rad)) * 11.5f;
            samples[i] = cur;
        }

        return samples;
    }

    static void BuildGrandLoopRoadNetwork(GameObject root)
    {
        EnsureSplineReady();
        List<SplineSample> spline = cachedGrandLoopSpline;
        int sampleCount = spline.Count;
        if (sampleCount < 4) return;

        // 1. Generate Main Dual-Carriageway Asphalt Highway Mesh (16m per direction on Airport Road, 22m on Central Loop)
        bool airportMode = IsAirportCorridorMode;
        float roadWidth = airportMode ? 16.0f : 22.0f;
        float shoulderWidth = airportMode ? 19.6f : 26.0f;
        float edgeOff = roadWidth * 0.5f + 0.25f;
        float propClear = airportMode ? 10.5f : 13.5f;

        GameObject roadObj = new GameObject("GrandLoop_ContinuousRoadMesh");
        roadObj.transform.SetParent(root.transform, false);

        MeshFilter mf = roadObj.AddComponent<MeshFilter>();
        MeshRenderer mr = roadObj.AddComponent<MeshRenderer>();
        mr.material = asphaltMat;

        Mesh roadMesh = new Mesh();
        roadMesh.name = "ContinuousHighwayMesh";
        roadMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        Vector3[] vertices = new Vector3[sampleCount * 2];
        Vector2[] uvs = new Vector2[sampleCount * 2];
        int[] triangles = new int[sampleCount * 6];

        for (int i = 0; i < sampleCount; i++)
        {
            SplineSample s = spline[i];
            Vector3 leftPos = s.position - s.right * (roadWidth * 0.5f);
            Vector3 rightPos = s.position + s.right * (roadWidth * 0.5f);

            vertices[i * 2] = leftPos;
            vertices[i * 2 + 1] = rightPos;

            float v = s.distance / 20.0f;
            uvs[i * 2] = new Vector2(0f, v);
            uvs[i * 2 + 1] = new Vector2(1f, v);

            int nextI = (i + 1) % sampleCount;
            int v0 = i * 2;
            int v1 = i * 2 + 1;
            int v2 = nextI * 2;
            int v3 = nextI * 2 + 1;

            triangles[i * 6 + 0] = v0;
            triangles[i * 6 + 1] = v2;
            triangles[i * 6 + 2] = v1;

            triangles[i * 6 + 3] = v1;
            triangles[i * 6 + 4] = v2;
            triangles[i * 6 + 5] = v3;
        }

        roadMesh.vertices = vertices;
        roadMesh.uv = uvs;
        roadMesh.triangles = triangles;
        roadMesh.RecalculateNormals();
        roadMesh.RecalculateTangents();
        roadMesh.RecalculateBounds();
        mf.sharedMesh = roadMesh;

        MeshCollider mc = roadObj.AddComponent<MeshCollider>();
        mc.sharedMesh = roadMesh;
        mc.material = roadPhysicsMat;

        // 2. Clean Paved Concrete Highway Shoulders & Sloped Embankment dropping -4.5m into carved terrain
        // (half shoulder = 9.8m strictly < 10.3m half of min 20.6m opposite-carriageway separation!)
        GameObject skirtObj = new GameObject("GrandLoop_RoadEmbankmentSkirtMesh");
        skirtObj.transform.SetParent(root.transform, false);

        MeshFilter smf = skirtObj.AddComponent<MeshFilter>();
        MeshRenderer smr = skirtObj.AddComponent<MeshRenderer>();
        smr.material = highwayConcreteShoulderMat != null ? highwayConcreteShoulderMat : flyoverConcreteMat;

        Mesh skirtMesh = new Mesh();
        skirtMesh.name = "RoadEmbankmentSkirtMesh";
        skirtMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        float pavedHalf = (shoulderWidth * 0.5f);           // 9.8m on Airport Road (1.8m paved apron)
        float dropHalf = pavedHalf + 0.4f;                  // 10.2m outer lip dropping straight into carved ground
        Vector3[] sVertices = new Vector3[sampleCount * 6];
        Vector2[] sUvs = new Vector2[sampleCount * 6];
        List<int> sTriangles = new List<int>(sampleCount * 24);

        for (int i = 0; i < sampleCount; i++)
        {
            SplineSample s = spline[i];
            Vector3 flatRight = new Vector3(s.right.x, 0f, s.right.z).normalized;

            Vector3 innerL = s.position - s.right * (roadWidth * 0.5f) + Vector3.down * 0.02f;
            Vector3 innerR = s.position + s.right * (roadWidth * 0.5f) + Vector3.down * 0.02f;

            Vector3 midL = s.position - flatRight * pavedHalf + Vector3.down * 0.12f;
            Vector3 midR = s.position + flatRight * pavedHalf + Vector3.down * 0.12f;

            Vector3 outerXZL = new Vector3(s.position.x, 0f, s.position.z) - flatRight * dropHalf;
            Vector3 outerXZR = new Vector3(s.position.x, 0f, s.position.z) + flatRight * dropHalf;
            Vector3 outerL = new Vector3(outerXZL.x, s.position.y - 4.5f, outerXZL.z);
            Vector3 outerR = new Vector3(outerXZR.x, s.position.y - 4.5f, outerXZR.z);

            int b = i * 6;
            sVertices[b + 0] = outerL;
            sVertices[b + 1] = midL;
            sVertices[b + 2] = innerL;
            sVertices[b + 3] = innerR;
            sVertices[b + 4] = midR;
            sVertices[b + 5] = outerR;

            float v = s.distance / 10.0f;
            sUvs[b + 0] = new Vector2(0f, v);
            sUvs[b + 1] = new Vector2(0.5f, v);
            sUvs[b + 2] = new Vector2(1.0f, v);
            sUvs[b + 3] = new Vector2(0f, v);
            sUvs[b + 4] = new Vector2(0.5f, v);
            sUvs[b + 5] = new Vector2(1.0f, v);

            int nextI = (i + 1) % sampleCount;
            if (s.flyOffset > 0.55f && spline[nextI].flyOffset > 0.55f)
                continue;

            int nb = nextI * 6;
            // Left drop + left paved shoulder
            sTriangles.Add(b + 0); sTriangles.Add(nb + 0); sTriangles.Add(b + 1);
            sTriangles.Add(b + 1); sTriangles.Add(nb + 0); sTriangles.Add(nb + 1);
            sTriangles.Add(b + 1); sTriangles.Add(nb + 1); sTriangles.Add(b + 2);
            sTriangles.Add(b + 2); sTriangles.Add(nb + 1); sTriangles.Add(nb + 2);

            // Right paved shoulder + right drop
            sTriangles.Add(b + 3); sTriangles.Add(nb + 3); sTriangles.Add(b + 4);
            sTriangles.Add(b + 4); sTriangles.Add(nb + 3); sTriangles.Add(nb + 4);
            sTriangles.Add(b + 4); sTriangles.Add(nb + 4); sTriangles.Add(b + 5);
            sTriangles.Add(b + 5); sTriangles.Add(nb + 4); sTriangles.Add(nb + 5);
        }

        skirtMesh.vertices = sVertices;
        skirtMesh.uv = sUvs;
        skirtMesh.triangles = sTriangles.ToArray();
        skirtMesh.RecalculateNormals();
        skirtMesh.RecalculateBounds();
        smf.sharedMesh = skirtMesh;

        // 3. Populate Streetlights, Medians, Sidewalks, Bus Shelters, Gantries, 8 Ad Monopoles & Palm Trees (~220 proportional slots)
        Material[] infillMats = { officeGlassMat, commercialFacadeMat, cbnBlueGlassMat, wtcGlassMat, secretariatFacadeMat, ptdfGreenGlassMat };
        Material sidewalkMat = CreateMaterial("Runtime_SidewalkConcrete", new Color(0.72f, 0.71f, 0.68f), 0.15f, 0.02f);

        int propStride = Mathf.Max(4, sampleCount / (airportMode ? 160 : (AbujaRealGisData.IsLoaded ? 150 : 220)));
        int totalSlots = Mathf.Max(1, (sampleCount + propStride - 1) / propStride);
        int adInterval = Mathf.Max(1, totalSlots / 8);
        int gantryInterval = Mathf.Max(1, totalSlots / 6);

        int slot = 0;
        List<Vector3> roadsidePalmPositions = new List<Vector3>(160);
        for (int i = 0; i < sampleCount; i += propStride, slot++)
        {
            SplineSample s = spline[i];
            Quaternion rot = Quaternion.LookRotation(s.forward, Vector3.Cross(s.right, s.forward).normalized);
            Quaternion flatRot = Quaternion.LookRotation(s.forward, Vector3.up);

            bool isFlyover = s.flyOffset > 0.50f;

            if (isFlyover)
            {
                Vector3 leftRail = s.position - s.right * edgeOff + Vector3.up * 0.65f;
                Vector3 rightRail = s.position + s.right * edgeOff + Vector3.up * 0.65f;
                CreateSolidCube(root, $"FlyoverRail_L_{i}", leftRail, new Vector3(0.5f, 1.25f, 15.0f), rot, barrierChevronMat);
                CreateSolidCube(root, $"FlyoverRail_R_{i}", rightRail, new Vector3(0.5f, 1.25f, 15.0f), rot, barrierChevronMat);

                CreateVisualCube(root, $"FlyoverDeck_{i}", s.position - Vector3.up * 0.28f, new Vector3(roadWidth + 0.6f, 0.45f, 15.0f), rot, flyoverConcreteMat);

                if (s.flyOffset > 2.2f && (slot % 2 == 0))
                {
                    float pierOff = roadWidth * 0.37f;
                    Vector3 pierBasePosL = s.position - s.right * pierOff;
                    Vector3 pierBasePosR = s.position + s.right * pierOff;
                    float gL = GetAbujaGroundHeight(pierBasePosL.x, pierBasePosL.z) - 0.8f;
                    float gR = GetAbujaGroundHeight(pierBasePosR.x, pierBasePosR.z) - 0.8f;
                    float hL = Mathf.Max(1.0f, (s.position.y - 0.35f) - gL);
                    float hR = Mathf.Max(1.0f, (s.position.y - 0.35f) - gR);
                    CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"FlyoverPier_L_{i}", new Vector3(pierBasePosL.x, gL + hL * 0.5f, pierBasePosL.z), new Vector3(1.8f, hL * 0.5f, 1.8f), Quaternion.identity, flyoverConcreteMat, false);
                    CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"FlyoverPier_R_{i}", new Vector3(pierBasePosR.x, gR + hR * 0.5f, pierBasePosR.z), new Vector3(1.8f, hR * 0.5f, 1.8f), Quaternion.identity, flyoverConcreteMat, false);
                }
            }
            else
            {
                Vector3 leftCurb = s.position - s.right * edgeOff + Vector3.up * 0.12f;
                Vector3 rightCurb = s.position + s.right * edgeOff + Vector3.up * 0.12f;
                CreateVisualCube(root, $"Curb_L_{i}", leftCurb, new Vector3(0.5f, 0.22f, 14.5f), rot, curbGreenWhiteMat);
                CreateVisualCube(root, $"Curb_R_{i}", rightCurb, new Vector3(0.5f, 0.22f, 14.5f), rot, curbGreenWhiteMat);

                if (!AbujaRealGisData.IsLoaded)
                {
                    Vector3 sidewalkL = s.position - s.right * 13.0f + Vector3.up * 0.08f;
                    Vector3 sidewalkR = s.position + s.right * 13.0f + Vector3.up * 0.08f;
                    CreateVisualCube(root, $"Sidewalk_L_{i}", sidewalkL, new Vector3(3.0f, 0.14f, 14.8f), rot, sidewalkMat);
                    CreateVisualCube(root, $"Sidewalk_R_{i}", sidewalkR, new Vector3(3.0f, 0.14f, 14.8f), rot, sidewalkMat);
                }

                bool skipMedian = airportMode || (slot < 2);
                if (!skipMedian && slot % 2 == 0)
                {
                    CreateVisualCube(root, $"AbujaMedianCurb_{i}", s.position + Vector3.up * 0.09f, new Vector3(1.1f, 0.14f, 13.5f), rot, curbGreenWhiteMat);
                    CreateVisualCube(root, $"AbujaMedianLawn_{i}", s.position + Vector3.up * 0.14f, new Vector3(0.7f, 0.08f, 13.2f), rot, medianMat);
                    if (slot % 4 == 0)
                        CreateMedianDualStreetLight(root, s.position, flatRot);
                }

                if (slot % 2 == 0)
                {
                    Vector3 lightPosL = s.position - s.right * (edgeOff + 0.95f);
                    CreateHighwayStreetLightOriented(root, lightPosL, flatRot, true);
                    Vector3 lightPosR = s.position + s.right * (edgeOff + 0.95f);
                    CreateHighwayStreetLightOriented(root, lightPosR, flatRot, false);
                }

                if (slot % 2 == 1)
                {
                    Vector3 treePosR = s.position + s.right * (edgeOff + 2.8f);
                    if (!IsTooCloseToAnyRoad(treePosR, propClear))
                        roadsidePalmPositions.Add(treePosR);
                }
                if (slot % 4 == 1)
                {
                    Vector3 treePosL = s.position - s.right * (edgeOff + 2.8f);
                    if (!IsTooCloseToAnyRoad(treePosL, propClear))
                        roadsidePalmPositions.Add(treePosL);
                }

                if (slot % 12 == 5 && !skipMedian)
                {
                    Vector3 busPosR = s.position + s.right * (edgeOff + 4.2f);
                    if (!IsTooCloseToAnyRoad(busPosR, propClear))
                        CreateAbujaBusShelter(root, busPosR, flatRot, false);
                }

                if (slot > 2 && slot % gantryInterval == 0)
                {
                    CreateTrafficSignalGantry(root, s.position, flatRot);
                }

                // 8 High-Visibility Highway LED Advert Monopole Billboards evenly distributed around the circuit
                if (slot % adInterval == 3)
                {
                    bool leftSide = ((slot / adInterval) % 2 == 1);
                    Vector3 monoPos = leftSide ? (s.position - s.right * (edgeOff + 5.2f)) : (s.position + s.right * (edgeOff + 5.2f));
                    Quaternion monoRot = flatRot * Quaternion.Euler(0f, leftSide ? 24f : -24f, 0f);
                    if (!IsTooCloseToAnyRoad(monoPos, propClear))
                        CreateHighwayAdvertMonopole(root, $"HighwayLEDAd_{slot}", monoPos, monoRot, "any");
                }
            }
        }

        BuildBatchedHighwayGuardrails(root, spline, roadWidth);
        BuildBatchedRoadsidePalms(root, roadsidePalmPositions);

        if (AbujaRealGisData.IsLoaded)
        {
            BuildRealOsmBuildings(root, infillMats);
            BuildRealJabiLakeMesh(root);
            BuildRealSatelliteTrees(root);
        }
    }

    static void BuildBatchedHighwayGuardrails(GameObject root, List<SplineSample> spline, float roadWidth)
    {
        int n = spline.Count;
        if (n < 6 || guardrailSteelMat == null) return;

        float railOffset = roadWidth * 0.5f + 0.95f;
        int stride = 2;

        List<Vector3> sVerts = new List<Vector3>(n * 8);
        List<Vector2> sUvs = new List<Vector2>(n * 8);
        List<int> sTris = new List<int>(n * 12);

        List<Vector3> rVerts = new List<Vector3>(n * 4);
        List<Vector2> rUvs = new List<Vector2>(n * 4);
        List<int> rTris = new List<int>(n * 6);

        for (int i = 0; i < n; i += stride)
        {
            int nextI = (i + stride) % n;
            SplineSample s0 = spline[i];
            SplineSample s1 = spline[nextI];
            if (s0.flyOffset > 0.55f || s1.flyOffset > 0.55f) continue;

            float segLen = Vector3.Distance(s0.position, s1.position);
            if (segLen > 85f) continue;

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p0 = s0.position + s0.right * (side * railOffset);
                Vector3 p1 = s1.position + s1.right * (side * railOffset);
                Vector3 faceOut = s0.right * side;

                // W-beam steel ribbon (0.48m -> 0.84m above road)
                AddOrientedQuad(sVerts, sUvs, sTris, p0 + Vector3.up * 0.48f, p1 + Vector3.up * 0.48f, p1 + Vector3.up * 0.84f, p0 + Vector3.up * 0.84f, -faceOut, segLen * 0.25f, 1f);
                AddOrientedQuad(sVerts, sUvs, sTris, p0 + Vector3.up * 0.48f, p1 + Vector3.up * 0.48f, p1 + Vector3.up * 0.84f, p0 + Vector3.up * 0.84f, faceOut, segLen * 0.25f, 1f);

                // Vertical support post every 3rd segment
                if ((i / stride) % 3 == 0)
                {
                    Vector3 postC = p0 + faceOut * 0.08f;
                    Vector3 wOff = s0.forward * 0.07f;
                    AddOrientedQuad(sVerts, sUvs, sTris, postC - wOff, postC + wOff, postC + wOff + Vector3.up * 0.90f, postC - wOff + Vector3.up * 0.90f, -faceOut, 1f, 1f);
                    // Amber delineator reflector facing traffic
                    Vector3 refC = p0 - faceOut * 0.04f + Vector3.up * 0.66f;
                    AddOrientedQuad(rVerts, rUvs, rTris, refC - s0.forward * 0.14f - Vector3.up * 0.07f, refC + s0.forward * 0.14f - Vector3.up * 0.07f, refC + s0.forward * 0.14f + Vector3.up * 0.07f, refC - s0.forward * 0.14f + Vector3.up * 0.07f, -faceOut, 1f, 1f);
                }
            }
        }

        if (sTris.Count > 0)
        {
            GameObject railObj = new GameObject("GrandLoop_HighwayGuardrails");
            railObj.transform.SetParent(root.transform, false);
            Mesh rMesh = new Mesh { name = "HighwayGuardrailsMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            rMesh.SetVertices(sVerts);
            rMesh.SetUVs(0, sUvs);
            rMesh.SetTriangles(sTris, 0);
            rMesh.RecalculateNormals();
            rMesh.RecalculateBounds();
            railObj.AddComponent<MeshFilter>().sharedMesh = rMesh;
            railObj.AddComponent<MeshRenderer>().material = guardrailSteelMat;
        }

        if (rTris.Count > 0 && guardrailReflectorMat != null)
        {
            GameObject refObj = new GameObject("GrandLoop_GuardrailReflectors");
            refObj.transform.SetParent(root.transform, false);
            Mesh fMesh = new Mesh { name = "GuardrailReflectorsMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            fMesh.SetVertices(rVerts);
            fMesh.SetUVs(0, rUvs);
            fMesh.SetTriangles(rTris, 0);
            fMesh.RecalculateNormals();
            fMesh.RecalculateBounds();
            refObj.AddComponent<MeshFilter>().sharedMesh = fMesh;
            refObj.AddComponent<MeshRenderer>().material = guardrailReflectorMat;
        }
    }

    static void BuildBatchedRoadsidePalms(GameObject root, List<Vector3> positions)
    {
        if (positions == null || positions.Count == 0) return;

        // If the user drops a custom 3D PalmTree model in Assets/Resources/Models/PalmTree, use it!
        if (AbujaAssetRegistry.LoadModel("PalmTree") != null)
        {
            GameObject group = new GameObject("RoadsidePalms_CustomModels");
            group.transform.SetParent(root.transform, false);
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 p = positions[i];
                p.y = GetAbujaGroundHeight(p.x, p.z);
                float sc = 0.85f + ((i * 37) % 10) * 0.045f;
                GameObject inst;
                AbujaAssetRegistry.TryInstantiateModel("PalmTree", group.transform, p, Quaternion.Euler(0f, (i * 53f) % 360f, 0f), Vector3.one * sc, out inst);
            }
            return;
        }

        List<Vector3> tVerts = new List<Vector3>(positions.Count * 48);
        List<Vector2> tUvs = new List<Vector2>(positions.Count * 48);
        List<int> tTris = new List<int>(positions.Count * 72);

        List<Vector3> fVerts = new List<Vector3>(positions.Count * 32);
        List<Vector2> fUvs = new List<Vector2>(positions.Count * 32);
        List<int> fTris = new List<int>(positions.Count * 48);

        for (int i = 0; i < positions.Count; i++)
        {
            Vector3 basePos = positions[i];
            basePos.y = GetAbujaGroundHeight(basePos.x, basePos.z) - 0.35f;
            float sc = 0.82f + ((i * 29) % 11) * 0.055f;
            float h = 8.4f * sc;
            float leanAng = ((i * 73) % 360) * Mathf.Deg2Rad;
            Vector3 leanDir = new Vector3(Mathf.Cos(leanAng), 0f, Mathf.Sin(leanAng));

            // 3-segment gently curved tapered trunk (4-sided ring for ultra low draw/poly cost)
            Vector3 prevC = basePos;
            float prevR = 0.30f * sc;
            const int segs = 3;
            for (int sg = 1; sg <= segs; sg++)
            {
                float t = sg / (float)segs;
                Vector3 nextC = basePos + Vector3.up * (h * t) + leanDir * (t * t * 1.15f * sc);
                float nextR = Mathf.Lerp(0.30f, 0.14f, t) * sc;
                Vector3[] bPts = { prevC + new Vector3(-prevR, 0f, -prevR), prevC + new Vector3(prevR, 0f, -prevR), prevC + new Vector3(prevR, 0f, prevR), prevC + new Vector3(-prevR, 0f, prevR) };
                Vector3[] uPts = { nextC + new Vector3(-nextR, 0f, -nextR), nextC + new Vector3(nextR, 0f, -nextR), nextC + new Vector3(nextR, 0f, nextR), nextC + new Vector3(-nextR, 0f, nextR) };
                AddOrientedQuad(tVerts, tUvs, tTris, bPts[0], bPts[1], uPts[1], uPts[0], Vector3.back, 1f, 2f);
                AddOrientedQuad(tVerts, tUvs, tTris, bPts[1], bPts[2], uPts[2], uPts[1], Vector3.right, 1f, 2f);
                AddOrientedQuad(tVerts, tUvs, tTris, bPts[2], bPts[3], uPts[3], uPts[2], Vector3.forward, 1f, 2f);
                AddOrientedQuad(tVerts, tUvs, tTris, bPts[3], bPts[0], uPts[0], uPts[3], Vector3.left, 1f, 2f);
                prevC = nextC;
                prevR = nextR;
            }

            // 8 arched feathered alpha-cutout palm frond cards radiating from crown apex
            const int fronds = 8;
            for (int f = 0; f < fronds; f++)
            {
                float ang = (f / (float)fronds) * Mathf.PI * 2f + (i * 0.4f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                float frondLen = (f % 2 == 0 ? 4.4f : 3.5f) * sc;
                float frondW = 1.15f * sc;
                float pitchUp = (f % 2 == 0 ? 0.85f : 1.45f) * sc;
                Vector3 pTip = prevC + dir * frondLen + Vector3.up * (pitchUp - 1.35f * sc);

                int idx = fVerts.Count;
                fVerts.Add(prevC - side * (frondW * 0.45f));
                fVerts.Add(prevC + side * (frondW * 0.45f));
                fVerts.Add(pTip + side * (frondW * 0.65f));
                fVerts.Add(pTip - side * (frondW * 0.65f));
                fUvs.Add(new Vector2(0f, 0f));
                fUvs.Add(new Vector2(1f, 0f));
                fUvs.Add(new Vector2(1f, 1f));
                fUvs.Add(new Vector2(0f, 1f));
                fTris.Add(idx); fTris.Add(idx + 1); fTris.Add(idx + 2);
                fTris.Add(idx); fTris.Add(idx + 2); fTris.Add(idx + 3);
            }
        }

        GameObject trunkObj = new GameObject("GrandLoop_RoadsidePalmTrunks");
        trunkObj.transform.SetParent(root.transform, false);
        Mesh tMesh = new Mesh { name = "RoadsidePalmTrunksMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        tMesh.SetVertices(tVerts);
        tMesh.SetUVs(0, tUvs);
        tMesh.SetTriangles(tTris, 0);
        tMesh.RecalculateNormals();
        tMesh.RecalculateBounds();
        trunkObj.AddComponent<MeshFilter>().sharedMesh = tMesh;
        MeshRenderer trunkRenderer = trunkObj.AddComponent<MeshRenderer>();
        trunkRenderer.material = palmBarkMat != null ? palmBarkMat : rockMat;
        trunkRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        trunkRenderer.receiveShadows = true;

        GameObject frondObj = new GameObject("GrandLoop_RoadsidePalmFronds");
        frondObj.transform.SetParent(root.transform, false);
        Mesh fMesh = new Mesh { name = "RoadsidePalmFrondsMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        fMesh.SetVertices(fVerts);
        fMesh.SetUVs(0, fUvs);
        fMesh.SetTriangles(fTris, 0);
        fMesh.RecalculateNormals();
        fMesh.RecalculateBounds();
        frondObj.AddComponent<MeshFilter>().sharedMesh = fMesh;
        MeshRenderer frondRenderer = frondObj.AddComponent<MeshRenderer>();
        frondRenderer.material = palmFrondMat != null ? palmFrondMat : medianMat;
        frondRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        frondRenderer.receiveShadows = true;
    }

    static void AddCrownLayer(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 center, float radius, float height)
    {
        const int sides = 6;
        Vector3 topApex = center + Vector3.up * height;
        Vector3 botApex = center - Vector3.up * (height * 0.35f);
        int baseIdx = verts.Count;

        Vector3[] ring = new Vector3[sides];
        for (int s = 0; s < sides; s++)
        {
            float a = (s / (float)sides) * Mathf.PI * 2f;
            ring[s] = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }

        for (int s = 0; s < sides; s++)
        {
            Vector3 p0 = ring[s];
            Vector3 p1 = ring[(s + 1) % sides];
            Vector3 outTop = Vector3.Cross(p1 - p0, topApex - p0);
            Vector3 hintTop = ((p0 + p1) * 0.5f - center) + Vector3.up * (radius * 0.6f);

            int tBase = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(topApex);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0.5f, 1f));
            if (Vector3.Dot(outTop, hintTop) >= 0f)
            {
                tris.Add(tBase); tris.Add(tBase + 1); tris.Add(tBase + 2);
            }
            else
            {
                tris.Add(tBase); tris.Add(tBase + 2); tris.Add(tBase + 1);
            }

            Vector3 outBot = Vector3.Cross(p1 - p0, botApex - p0);
            Vector3 hintBot = ((p0 + p1) * 0.5f - center) - Vector3.up * (radius * 0.6f);
            int bBase = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(botApex);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0.5f, 1f));
            if (Vector3.Dot(outBot, hintBot) >= 0f)
            {
                tris.Add(bBase); tris.Add(bBase + 1); tris.Add(bBase + 2);
            }
            else
            {
                tris.Add(bBase); tris.Add(bBase + 2); tris.Add(bBase + 1);
            }
        }
    }

    static void BuildRealSatelliteTrees(GameObject root)
    {
        AbujaGisManifest data = AbujaRealGisData.Data;
        if (data == null || data.treeX == null || data.treeZ == null || data.treeX.Length == 0)
            return;

        int treeCount = Mathf.Min(data.treeX.Length, data.treeZ.Length);
        List<Vector3> trunkVerts = new List<Vector3>(treeCount * 16);
        List<Vector2> trunkUvs = new List<Vector2>(treeCount * 16);
        List<int> trunkTris = new List<int>(treeCount * 24);

        List<Vector3> canopyVerts = new List<Vector3>(treeCount * 72);
        List<Vector2> canopyUvs = new List<Vector2>(treeCount * 72);
        List<int> canopyTris = new List<int>(treeCount * 72);

        for (int i = 0; i < treeCount; i++)
        {
            float tx = data.treeX[i];
            float tz = data.treeZ[i];
            float sc = (data.treeScale != null && i < data.treeScale.Length) ? Mathf.Clamp(data.treeScale[i], 0.7f, 1.8f) : 1.0f;
            float gy = GetAbujaGroundHeight(tx, tz);
            float yMin = gy - 2.0f;
            float trunkH = (4.8f + (i % 3) * 1.1f) * sc;
            float yTop = gy + trunkH;
            float rBot = 0.42f * sc;
            float rTop = 0.24f * sc;

            Vector3 b0 = new Vector3(tx - rBot, yMin, tz - rBot);
            Vector3 b1 = new Vector3(tx + rBot, yMin, tz - rBot);
            Vector3 b2 = new Vector3(tx + rBot, yMin, tz + rBot);
            Vector3 b3 = new Vector3(tx - rBot, yMin, tz + rBot);
            Vector3 t0 = new Vector3(tx - rTop, yTop, tz - rTop);
            Vector3 t1 = new Vector3(tx + rTop, yTop, tz - rTop);
            Vector3 t2 = new Vector3(tx + rTop, yTop, tz + rTop);
            Vector3 t3 = new Vector3(tx - rTop, yTop, tz + rTop);

            AddOrientedQuad(trunkVerts, trunkUvs, trunkTris, b0, b1, t1, t0, Vector3.back, 1f, 2f);
            AddOrientedQuad(trunkVerts, trunkUvs, trunkTris, b1, b2, t2, t1, Vector3.right, 1f, 2f);
            AddOrientedQuad(trunkVerts, trunkUvs, trunkTris, b2, b3, t3, t2, Vector3.forward, 1f, 2f);
            AddOrientedQuad(trunkVerts, trunkUvs, trunkTris, b3, b0, t0, t3, Vector3.left, 1f, 2f);

            // 3 crossed & layered alpha-cutout savanna acacia canopy cards (feathered silhouette vs sky/sunset)
            Vector3 crownCenter = new Vector3(tx, yTop + 1.1f * sc, tz);
            float cardW = 9.4f * sc;
            float cardH = 5.2f * sc;
            for (int cIdx = 0; cIdx < 3; cIdx++)
            {
                float cAng = (cIdx * 60f + (i * 23f)) * Mathf.Deg2Rad;
                Vector3 cRight = new Vector3(Mathf.Cos(cAng), 0f, Mathf.Sin(cAng)) * (cardW * 0.5f);
                Vector3 cUp = Vector3.up * (cardH * 0.5f);
                int bIdx = canopyVerts.Count;
                canopyVerts.Add(crownCenter - cRight - cUp * 0.55f);
                canopyVerts.Add(crownCenter + cRight - cUp * 0.55f);
                canopyVerts.Add(crownCenter + cRight + cUp * 1.15f);
                canopyVerts.Add(crownCenter - cRight + cUp * 1.15f);
                canopyUvs.Add(new Vector2(0f, 0f));
                canopyUvs.Add(new Vector2(1f, 0f));
                canopyUvs.Add(new Vector2(1f, 1f));
                canopyUvs.Add(new Vector2(0f, 1f));
                canopyTris.Add(bIdx); canopyTris.Add(bIdx + 1); canopyTris.Add(bIdx + 2);
                canopyTris.Add(bIdx); canopyTris.Add(bIdx + 2); canopyTris.Add(bIdx + 3);
            }
        }

        Material barkMat = palmBarkMat != null ? palmBarkMat : CreateMaterial("Runtime_TreeBark", new Color(0.28f, 0.20f, 0.13f), 0.08f, 0.0f);
        Material foliageMat = acaciaFoliageMat != null ? acaciaFoliageMat : CreateMaterial("Runtime_SavannaFoliage", new Color(0.16f, 0.36f, 0.14f), 0.15f, 0.0f);

        GameObject trunkObj = new GameObject("OSM_Abuja_BiomeTreeTrunks");
        trunkObj.transform.SetParent(root.transform, false);
        Mesh tMesh = new Mesh { name = "BiomeTreeTrunksMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        tMesh.SetVertices(trunkVerts);
        tMesh.SetUVs(0, trunkUvs);
        tMesh.SetTriangles(trunkTris, 0);
        tMesh.RecalculateNormals();
        tMesh.RecalculateBounds();
        trunkObj.AddComponent<MeshFilter>().sharedMesh = tMesh;
        trunkObj.AddComponent<MeshRenderer>().material = barkMat;

        GameObject canopyObj = new GameObject("OSM_Abuja_BiomeTreeCanopies");
        canopyObj.transform.SetParent(root.transform, false);
        Mesh cMesh = new Mesh { name = "BiomeTreeCanopiesMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        cMesh.SetVertices(canopyVerts);
        cMesh.SetUVs(0, canopyUvs);
        cMesh.SetTriangles(canopyTris, 0);
        cMesh.RecalculateNormals();
        cMesh.RecalculateBounds();
        canopyObj.AddComponent<MeshFilter>().sharedMesh = cMesh;
        canopyObj.AddComponent<MeshRenderer>().material = foliageMat;
    }

    static void AddOrientedQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwardHint, float uTile, float vTile)
    {
        int baseIdx = verts.Count;
        verts.Add(a);
        verts.Add(b);
        verts.Add(c);
        verts.Add(d);

        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(uTile, 0f));
        uvs.Add(new Vector2(uTile, vTile));
        uvs.Add(new Vector2(0f, vTile));

        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, outwardHint) >= 0f)
        {
            tris.Add(baseIdx + 0); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
        }
        else
        {
            tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 0); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
        }
    }

    static void BuildRealOsmBuildings(GameObject root, Material[] batchMats)
    {
        AbujaGisManifest data = AbujaRealGisData.Data;
        if (data == null || data.buildings == null || data.buildings.Length == 0)
            return;

        int bucketCount = batchMats.Length;
        List<Vector3>[] bVerts = new List<Vector3>[bucketCount];
        List<Vector2>[] bUvs = new List<Vector2>[bucketCount];
        List<int>[] bTris = new List<int>[bucketCount];
        for (int m = 0; m < bucketCount; m++)
        {
            bVerts[m] = new List<Vector3>(8192);
            bUvs[m] = new List<Vector2>(8192);
            bTris[m] = new List<int>(12288);
        }

        List<Vector3> roofVerts = new List<Vector3>(data.buildings.Length * 4);
        List<Vector2> roofUvs = new List<Vector2>(data.buildings.Length * 4);
        List<int> roofTris = new List<int>(data.buildings.Length * 6);

        for (int i = 0; i < data.buildings.Length; i++)
        {
            GisBuilding b = data.buildings[i];
            int mIdx = Mathf.Clamp(b.style, 0, bucketCount - 1);
            List<Vector3> verts = bVerts[mIdx];
            List<Vector2> uvs = bUvs[mIdx];
            List<int> tris = bTris[mIdx];

            float groundY = GetAbujaGroundHeight(b.x, b.z);
            float yMin = groundY - 4.0f;
            float yMax = groundY + Mathf.Max(4.5f, b.h);
            float hx = Mathf.Max(2.0f, b.sx * 0.5f);
            float hz = Mathf.Max(2.0f, b.sz * 0.5f);

            Quaternion rot = Quaternion.Euler(0f, b.yaw, 0f);
            Vector3 centerXZ = new Vector3(b.x, 0f, b.z);

            Vector3 fl = centerXZ + rot * new Vector3(-hx, 0f, -hz);
            Vector3 fr = centerXZ + rot * new Vector3(hx, 0f, -hz);
            Vector3 br = centerXZ + rot * new Vector3(hx, 0f, hz);
            Vector3 bl = centerXZ + rot * new Vector3(-hx, 0f, hz);

            Vector3 b0 = new Vector3(fl.x, yMin, fl.z);
            Vector3 b1 = new Vector3(fr.x, yMin, fr.z);
            Vector3 b2 = new Vector3(br.x, yMin, br.z);
            Vector3 b3 = new Vector3(bl.x, yMin, bl.z);

            Vector3 t0 = new Vector3(fl.x, yMax, fl.z);
            Vector3 t1 = new Vector3(fr.x, yMax, fr.z);
            Vector3 t2 = new Vector3(br.x, yMax, br.z);
            Vector3 t3 = new Vector3(bl.x, yMax, bl.z);

            float wallH = (yMax - yMin) / 14.0f;
            float ux = b.sx / 14.0f;
            float uz = b.sz / 14.0f;

            // 4 vertical facades (separate real concrete roof mesh below)
            AddOrientedQuad(verts, uvs, tris, b0, b1, t1, t0, rot * Vector3.back, ux, wallH);
            AddOrientedQuad(verts, uvs, tris, b1, b2, t2, t1, rot * Vector3.right, uz, wallH);
            AddOrientedQuad(verts, uvs, tris, b2, b3, t3, t2, rot * Vector3.forward, ux, wallH);
            AddOrientedQuad(verts, uvs, tris, b3, b0, t0, t3, rot * Vector3.left, uz, wallH);
            AddOrientedQuad(roofVerts, roofUvs, roofTris, t0, t1, t2, t3, Vector3.up, ux * 0.5f, uz * 0.5f);
        }

        if (roofTris.Count > 0)
        {
            GameObject roofObj = new GameObject("OSM_Abuja_BuildingRoofs");
            roofObj.transform.SetParent(root.transform, false);
            Mesh rMesh = new Mesh { name = "OSM_Abuja_BuildingRoofsMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            rMesh.SetVertices(roofVerts);
            rMesh.SetUVs(0, roofUvs);
            rMesh.SetTriangles(roofTris, 0);
            rMesh.RecalculateNormals();
            rMesh.RecalculateBounds();
            roofObj.AddComponent<MeshFilter>().sharedMesh = rMesh;
            roofObj.AddComponent<MeshRenderer>().material = roofConcreteMat != null ? roofConcreteMat : flyoverConcreteMat;
        }

        for (int m = 0; m < bucketCount; m++)
        {
            if (bTris[m].Count == 0)
                continue;

            GameObject batchObj = new GameObject($"OSM_Abuja_DistrictBuildings_{m}");
            batchObj.transform.SetParent(root.transform, false);

            Mesh mesh = new Mesh();
            mesh.name = $"OSM_Abuja_BuildingsMesh_{m}";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(bVerts[m]);
            mesh.SetUVs(0, bUvs[m]);
            mesh.SetTriangles(bTris[m], 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            MeshFilter mf = batchObj.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = batchObj.AddComponent<MeshRenderer>();
            mr.material = batchMats[m];

            MeshCollider mc = batchObj.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.material = buildingPhysicsMat != null ? buildingPhysicsMat : roadPhysicsMat;
        }
    }

    static bool IsPointIn2DTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float area2 = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        if (Mathf.Abs(area2) < 1e-5f) return false;
        float s1 = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        float s2 = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
        float s3 = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
        return s1 >= -1e-4f && s2 >= -1e-4f && s3 >= -1e-4f;
    }

    static void BuildRealJabiLakeMesh(GameObject root)
    {
        AbujaGisManifest data = AbujaRealGisData.Data;
        if (data == null || data.jabiPolyX == null || data.jabiPolyZ == null || data.jabiPolyX.Length < 3)
            return;

        List<Vector2> poly = new List<Vector2>();
        int rawN = Mathf.Min(data.jabiPolyX.Length, data.jabiPolyZ.Length);
        for (int i = 0; i < rawN; i++)
        {
            Vector2 pt = new Vector2(data.jabiPolyX[i], data.jabiPolyZ[i]);
            if (poly.Count == 0 || Vector2.Distance(poly[poly.Count - 1], pt) > 0.5f)
                poly.Add(pt);
        }
        if (poly.Count >= 3 && Vector2.Distance(poly[0], poly[poly.Count - 1]) < 0.5f)
            poly.RemoveAt(poly.Count - 1);
        if (poly.Count < 3)
            return;

        float signedArea = 0f;
        for (int i = 0; i < poly.Count; i++)
        {
            int j = (i + 1) % poly.Count;
            signedArea += poly[i].x * poly[j].y - poly[j].x * poly[i].y;
        }
        if (signedArea < 0f)
            poly.Reverse();

        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        Vector3[] verts = new Vector3[poly.Count];
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i];
            verts[i] = new Vector3(p.x, data.jabiWaterY, p.y);
            if (p.x < minX) minX = p.x;
            if (p.x > maxX) maxX = p.x;
            if (p.y < minZ) minZ = p.y;
            if (p.y > maxZ) maxZ = p.y;
        }

        Vector2[] uvs = new Vector2[poly.Count];
        float spanX = Mathf.Max(1f, maxX - minX);
        float spanZ = Mathf.Max(1f, maxZ - minZ);
        for (int i = 0; i < poly.Count; i++)
            uvs[i] = new Vector2((poly[i].x - minX) / spanX, (poly[i].y - minZ) / spanZ);

        List<int> remain = new List<int>(poly.Count);
        for (int i = 0; i < poly.Count; i++) remain.Add(i);

        List<int> tris = new List<int>((poly.Count - 2) * 3);
        int maxIter = poly.Count * poly.Count * 2;
        int iter = 0;
        int cur = 0;
        while (remain.Count > 2 && iter < maxIter)
        {
            iter++;
            int m = remain.Count;
            int idxPrev = remain[(cur - 1 + m) % m];
            int idxCurr = remain[cur % m];
            int idxNext = remain[(cur + 1) % m];

            Vector2 a = poly[idxPrev];
            Vector2 b = poly[idxCurr];
            Vector2 c = poly[idxNext];
            float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

            if (cross > 1e-4f)
            {
                bool containsOther = false;
                for (int k = 0; k < m; k++)
                {
                    int other = remain[k];
                    if (other == idxPrev || other == idxCurr || other == idxNext) continue;
                    if (IsPointIn2DTriangle(poly[other], a, b, c))
                    {
                        containsOther = true;
                        break;
                    }
                }

                if (!containsOther)
                {
                    Vector3 nUp = Vector3.Cross(verts[idxCurr] - verts[idxPrev], verts[idxNext] - verts[idxPrev]);
                    if (nUp.y >= 0f)
                    {
                        tris.Add(idxPrev); tris.Add(idxCurr); tris.Add(idxNext);
                    }
                    else
                    {
                        tris.Add(idxPrev); tris.Add(idxNext); tris.Add(idxCurr);
                    }
                    remain.RemoveAt(cur % m);
                    cur = 0;
                    continue;
                }
            }
            cur = (cur + 1) % m;
        }

        if (tris.Count < 3)
            return;

        GameObject lakeObj = new GameObject("OSM_Abuja_JabiLakeWater");
        lakeObj.transform.SetParent(root.transform, false);

        Mesh lakeMesh = new Mesh();
        lakeMesh.name = "JabiLakeWaterMesh";
        lakeMesh.vertices = verts;
        lakeMesh.uv = uvs;
        lakeMesh.triangles = tris.ToArray();
        lakeMesh.RecalculateNormals();
        lakeMesh.RecalculateBounds();

        MeshFilter mf = lakeObj.AddComponent<MeshFilter>();
        mf.sharedMesh = lakeMesh;
        MeshRenderer mr = lakeObj.AddComponent<MeshRenderer>();
        mr.material = waterMat;
    }

    // ==============================================================================
    // 3D CURVED ABUJA LANDMARKS
    // ==============================================================================

    static Vector3 ResolveLandmarkPos(string id, Vector3 fallbackXZ, float fallbackYaw, float yOffset, out Quaternion rot)
    {
        GisLandmark lm;
        if (AbujaRealGisData.IsLoaded && AbujaRealGisData.TryGetLandmark(id, out lm))
        {
            rot = Quaternion.Euler(0f, lm.rotY, 0f);
            return new Vector3(lm.x, GetAbujaGroundHeight(lm.x, lm.z) + yOffset, lm.z);
        }
        rot = Quaternion.Euler(0f, fallbackYaw, 0f);
        return new Vector3(fallbackXZ.x, GetAbujaGroundHeight(fallbackXZ.x, fallbackXZ.z) + yOffset, fallbackXZ.z);
    }

    static SplineSample FindFlyoverCrestInRange(int startIdx, int endIdx, Vector3 fallbackPos, Vector3 fallbackFwd)
    {
        EnsureSplineReady();
        if (cachedGrandLoopSpline != null && cachedGrandLoopSpline.Count > 4)
        {
            int n = cachedGrandLoopSpline.Count;
            int s0 = Mathf.Clamp(startIdx, 0, n - 1);
            int s1 = Mathf.Clamp(endIdx, s0, n - 1);
            int best = s0;
            float bestFly = -1f;
            for (int i = s0; i <= s1; i++)
            {
                if (cachedGrandLoopSpline[i].flyOffset > bestFly)
                {
                    bestFly = cachedGrandLoopSpline[i].flyOffset;
                    best = i;
                }
            }
            if (bestFly > 1.5f)
                return cachedGrandLoopSpline[best];
        }

        Vector3 right = new Vector3(fallbackFwd.z, 0f, -fallbackFwd.x).normalized;
        return new SplineSample
        {
            position = new Vector3(fallbackPos.x, GetAbujaGroundHeight(fallbackPos.x, fallbackPos.z) + 5.2f, fallbackPos.z),
            forward = fallbackFwd.normalized,
            right = right,
            flyOffset = 5.2f
        };
    }

    static void BuildNationalMosque(GameObject root)
    {
        // Landmark: Abuja National Mosque (Golden Hemisphere Dome + 4 Cylindrical Minarets)
        Quaternion rot;
        Vector3 center = ResolveLandmarkPos("NationalMosque", new Vector3(-48f, 0f, 55f), 0f, -1.0f, out rot);

        // Main prayer hall podium (white marble)
        CreateBuildingCube(root, "Mosque Prayer Hall", center + rot * new Vector3(0f, 5.0f, 0f), new Vector3(32f, 10f, 32f), rot, whiteStoneMat);
        CreateBuildingCube(root, "Mosque Upper Terrace", center + rot * new Vector3(0f, 10.8f, 0f), new Vector3(26f, 2.0f, 26f), rot, whiteStoneMat);

        // Iconic Central Golden Hemisphere Dome (True 3D Sphere geometry!)
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "Mosque Golden Dome", center + rot * new Vector3(0f, 16.5f, 0f), new Vector3(20f, 16f, 20f), rot, goldMat, true);
        CreateBuildingCube(root, "Mosque Dome Finial Spire", center + rot * new Vector3(0f, 26.5f, 0f), new Vector3(0.8f, 5.0f, 0.8f), rot, goldMat);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "Mosque Crescent Finial", center + rot * new Vector3(0f, 29.5f, 0f), new Vector3(1.6f, 1.6f, 1.6f), Quaternion.identity, goldMat, false);

        // 4 Corner Domes
        float cOff = 10.5f;
        Vector3[] cDomes = { new Vector3(-cOff, 11.5f, -cOff), new Vector3(cOff, 11.5f, -cOff), new Vector3(-cOff, 11.5f, cOff), new Vector3(cOff, 11.5f, cOff) };
        for (int i = 0; i < 4; i++)
        {
            CreatePrimitiveShape(root, PrimitiveType.Sphere, $"Mosque Corner Dome {i+1}", center + rot * cDomes[i], new Vector3(6.5f, 5.5f, 6.5f), rot, goldMat, true);
        }

        // 4 Soaring Cylindrical Minarets (Height = 42m)
        float mOff = 19.0f;
        Vector3[] minaretOffsets = { new Vector3(-mOff, 0f, -mOff), new Vector3(mOff, 0f, -mOff), new Vector3(-mOff, 0f, mOff), new Vector3(mOff, 0f, mOff) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 mBase = center + rot * minaretOffsets[i];
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"Mosque Minaret Column {i+1}", mBase + new Vector3(0f, 20f, 0f), new Vector3(2.6f, 20f, 2.6f), Quaternion.identity, whiteStoneMat, true);
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"Mosque Minaret Balcony {i+1}", mBase + new Vector3(0f, 32f, 0f), new Vector3(3.8f, 0.8f, 3.8f), Quaternion.identity, goldMat, true);
            CreateBuildingCube(root, $"Mosque Minaret Spire {i+1}", mBase + new Vector3(0f, 43f, 0f), new Vector3(0.8f, 6f, 0.8f), goldMat);
            CreatePrimitiveShape(root, PrimitiveType.Sphere, $"Mosque Minaret Finial {i+1}", mBase + new Vector3(0f, 46.5f, 0f), new Vector3(1.4f, 1.4f, 1.4f), Quaternion.identity, goldMat, false);
        }

        CreateWorldSign(root, "ABUJA NATIONAL MOSQUE\nSANI ABACHA WAY • CENTRAL AREA", center + rot * new Vector3(20f, 8.5f, 0f), new Vector2(14f, 1.8f), new Color(0.01f, 0.42f, 0.20f, 0.96f), new Color(1f, 0.88f, 0.3f), rot * Quaternion.Euler(0f, 90f, 0f));

        // National Christian Centre across the highway on East/Right side
        Vector3 rightVec = rot * Vector3.right;
        Vector3 nccXZ = center + rightVec * 115f + (rot * Vector3.forward) * 45f;
        Vector3 nccCenter = new Vector3(nccXZ.x, GetAbujaGroundHeight(nccXZ.x, nccXZ.z) - 1.0f, nccXZ.z);
        if (!IsTooCloseToAnyRoad(nccCenter, 22f))
        {
            CreateBuildingCube(root, "Ecumenical Nave", nccCenter + new Vector3(0f, 7.5f, 0f), new Vector3(18f, 15f, 36f), rot, whiteStoneMat);
            CreateBuildingCube(root, "Ecumenical Spire", nccCenter + rot * new Vector3(0f, 26f, -10f), new Vector3(3.5f, 24f, 3.5f), rot, whiteStoneMat);
            CreateBuildingCube(root, "Ecumenical Cross Top", nccCenter + rot * new Vector3(0f, 40f, -10f), new Vector3(0.6f, 5.0f, 0.6f), rot, goldMat);
            CreateBuildingCube(root, "Ecumenical Cross Arm", nccCenter + rot * new Vector3(0f, 40.5f, -10f), new Vector3(3.0f, 0.6f, 0.6f), rot, goldMat);
            CreateWorldSign(root, "NATIONAL CHRISTIAN CENTRE\nCENTRAL AREA ABUJA", nccCenter + rot * new Vector3(-11f, 7.5f, 0f), new Vector2(12f, 1.6f), new Color(0.08f, 0.18f, 0.38f, 0.95f), Color.white, rot * Quaternion.Euler(0f, -90f, 0f));
        }
    }

    static void BuildCentralMosqueFlyoversAndGraffiti(GameObject root)
    {
        // Central Mosque / Sani Abacha Way Flyover Gantry & Street-Art Graffiti Murals
        SplineSample crest = FindFlyoverCrestInRange(6, 75, new Vector3(0f, 0f, 190f), Vector3.forward);
        Vector3 cPos = crest.position;
        float gCenter = GetAbujaGroundHeight(cPos.x, cPos.z);
        Quaternion fwdRot = Quaternion.LookRotation(crest.forward, Vector3.up);
        Quaternion faceRight = fwdRot * Quaternion.Euler(0f, -90f, 0f);
        Quaternion faceLeft = fwdRot * Quaternion.Euler(0f, 90f, 0f);

        // Structural concrete flyover piers & murals flanking outside +- 11m highway lanes
        for (int k = -1; k <= 1; k++)
        {
            Vector3 segCenter = cPos + crest.forward * (k * 28f);
            float gs = GetAbujaGroundHeight(segCenter.x, segCenter.z);
            CreateVisualCube(root, $"MosqueUnderpassPillar_W_{k}", segCenter - crest.right * 11.8f + Vector3.up * ((cPos.y - gs) * 0.5f - (cPos.y - gs) + 2.3f), new Vector3(1.1f, 4.8f, 1.1f), fwdRot, flyoverConcreteMat);
            CreateVisualCube(root, $"MosqueUnderpassPillar_E_{k}", segCenter + crest.right * 11.8f + Vector3.up * ((cPos.y - gs) * 0.5f - (cPos.y - gs) + 2.3f), new Vector3(1.1f, 4.8f, 1.1f), fwdRot, flyoverConcreteMat);
        }

        Vector3 w1 = cPos - crest.right * 13.4f - crest.forward * 18f; w1.y = GetAbujaGroundHeight(w1.x, w1.z) + 2.5f;
        Vector3 w2 = cPos - crest.right * 13.4f + crest.forward * 18f; w2.y = GetAbujaGroundHeight(w2.x, w2.z) + 2.5f;
        Vector3 e1 = cPos + crest.right * 13.4f - crest.forward * 18f; e1.y = GetAbujaGroundHeight(e1.x, e1.z) + 2.5f;
        Vector3 e2 = cPos + crest.right * 13.4f + crest.forward * 18f; e2.y = GetAbujaGroundHeight(e2.x, e2.z) + 2.5f;

        CreateUnderBridgeGraffitiMural(root, "MosqueUnderpassMural_W1", w1, new Vector3(18f, 4.2f, 0.22f), faceRight, graffitiTag1Mat);
        CreateUnderBridgeGraffitiMural(root, "MosqueUnderpassMural_W2", w2, new Vector3(18f, 4.2f, 0.22f), faceRight, graffitiTag2Mat);
        CreateUnderBridgeGraffitiMural(root, "MosqueUnderpassMural_E1", e1, new Vector3(18f, 4.2f, 0.22f), faceLeft, graffitiTag3Mat);
        CreateUnderBridgeGraffitiMural(root, "MosqueUnderpassMural_E2", e2, new Vector3(18f, 4.2f, 0.22f), faceLeft, graffitiTag4Mat);

        // Highway Direction Sign + Glowing Live LED Business Ad Billboards mounted above flyover
        Vector3 gantrySouth = cPos - crest.forward * 38f;
        CreateVisualCube(root, "MosqueGantryPost_L", gantrySouth - crest.right * 12.2f + Vector3.up * 4.5f, new Vector3(0.6f, 11.0f, 0.6f), fwdRot, barrierMat);
        CreateVisualCube(root, "MosqueGantryPost_R", gantrySouth + crest.right * 12.2f + Vector3.up * 4.5f, new Vector3(0.6f, 11.0f, 0.6f), fwdRot, barrierMat);
        CreateWorldSign(root, "CENTRAL MOSQUE FLYOVER • ELEVATED EXPRESSWAY\nSANI ABACHA WAY • WUSE / MABUSHI CORRIDOR", gantrySouth + Vector3.up * 6.8f - crest.forward * 0.25f, new Vector2(18.0f, 1.4f), new Color(0.01f, 0.36f, 0.18f, 0.96f), Color.white, fwdRot);
        GameObject archAdS = CreatePrimitiveShape(root, PrimitiveType.Quad, "Flyover Arch Ad South", gantrySouth + Vector3.up * 10.5f - crest.forward * 0.35f, new Vector3(22.0f, 4.4f, 1f), fwdRot, billboardAbujaMat, false);
        CreateVisualCube(root, "Flyover Arch Ad South Back", gantrySouth + Vector3.up * 10.5f, new Vector3(22.4f, 4.8f, 0.45f), fwdRot, underpassCeilingMat);
        AbujaBillboardAdManager.Instance?.RegisterBillboardSurface(archAdS.GetComponent<Renderer>(), "any");

        Vector3 gantryNorth = cPos + crest.forward * 38f;
        Quaternion revRot = fwdRot * Quaternion.Euler(0f, 180f, 0f);
        CreateWorldSign(root, "CONSTITUTION AVENUE • CENTRAL BUSINESS DISTRICT\nTO ABUJA CITY GATE & NATIONAL STADIUM", gantryNorth + Vector3.up * 6.8f + crest.forward * 0.25f, new Vector2(18.0f, 1.4f), new Color(0.01f, 0.36f, 0.18f, 0.96f), Color.white, revRot);
        GameObject archAdN = CreatePrimitiveShape(root, PrimitiveType.Quad, "Flyover Arch Ad North", gantryNorth + Vector3.up * 10.5f + crest.forward * 0.35f, new Vector3(22.0f, 4.4f, 1f), revRot, billboardNitroMat, false);
        CreateVisualCube(root, "Flyover Arch Ad North Back", gantryNorth + Vector3.up * 10.5f, new Vector3(22.4f, 4.8f, 0.45f), revRot, underpassCeilingMat);
        AbujaBillboardAdManager.Instance?.RegisterBillboardSurface(archAdN.GetComponent<Renderer>(), "any");
    }

    static void BuildSilverbirdCurveToWuseZone4(GameObject root)
    {
        Quaternion sbRot;
        Vector3 sbCenter = ResolveLandmarkPos("Silverbird", new Vector3(-92f, 0f, 420f), 0f, -1.5f, out sbRot);
        CreateBuildingCube(root, "Silverbird Galleria Podium", sbCenter + sbRot * new Vector3(0f, 9f, 0f), new Vector3(22f, 18f, 45f), sbRot, commercialFacadeMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Silverbird Rotunda Atrium", sbCenter + sbRot * new Vector3(10f, 13f, 0f), new Vector3(12f, 13f, 12f), sbRot, officeGlassMat, true);
        CreateBuildingCube(root, "Silverbird Marquee Fascia", sbCenter + sbRot * new Vector3(12f, 17.5f, 0f), new Vector3(1.2f, 3.5f, 24f), sbRot, billboardNitroMat);
        CreateWorldSign(root, "SILVERBIRD GALLERIA • CINEMAS (4F)\nMEMORIAL DRIVE CBD • ENTERTAINMENT HUB", sbCenter + sbRot * new Vector3(13f, 17.5f, 0f), new Vector2(14f, 1.8f), new Color(0.65f, 0.08f, 0.12f, 0.95f), Color.white, sbRot * Quaternion.Euler(0f, 90f, 0f));

        Quaternion sheratonRot;
        Vector3 sheratonCenter = ResolveLandmarkPos("Sheraton", new Vector3(-178f, 0f, 660f), 0f, -1.5f, out sheratonRot);
        CreateBuildingCube(root, "Sheraton Hotel Main Tower", sheratonCenter + sheratonRot * new Vector3(0f, 23f, 0f), new Vector3(18f, 46f, 65f), sheratonRot, hiltonFacadeMat);
        CreateBuildingCube(root, "Sheraton Hotel North Wing", sheratonCenter + sheratonRot * new Vector3(-10f, 15f, 28f), new Vector3(14f, 30f, 36f), sheratonRot, hiltonFacadeMat);
        CreateBuildingCube(root, "Sheraton Hotel South Wing", sheratonCenter + sheratonRot * new Vector3(-10f, 15f, -28f), new Vector3(14f, 30f, 36f), sheratonRot, hiltonFacadeMat);
        CreateBuildingCube(root, "Sheraton Penthouse Gold Roof", sheratonCenter + sheratonRot * new Vector3(0f, 46.8f, 0f), new Vector3(19f, 1.8f, 66f), sheratonRot, goldMat);
        CreateWorldSign(root, "ABUJA CONTINENTAL (SHERATON)\nLADI KWALI WAY • WUSE ZONE 4", sheratonCenter + sheratonRot * new Vector3(-11f, 11.5f, 0f), new Vector2(14f, 1.8f), new Color(0.18f, 0.12f, 0.08f, 0.95f), new Color(1f, 0.85f, 0.35f), sheratonRot * Quaternion.Euler(0f, -90f, 0f));

        Vector3 bdcPosXZ = sheratonCenter + sheratonRot * new Vector3(0f, 0f, -95f);
        Vector3 bdcCenter = new Vector3(bdcPosXZ.x, GetAbujaGroundHeight(bdcPosXZ.x, bdcPosXZ.z) - 1.5f, bdcPosXZ.z);
        CreateBuildingCube(root, "Wuse BDC Plaza Tower", bdcCenter + new Vector3(0f, 17f, 0f), new Vector3(16f, 34f, 42f), sheratonRot, wtcGlassMat);
        CreateBuildingCube(root, "Wuse BDC Gold Crown", bdcCenter + new Vector3(0f, 34.8f, 0f), new Vector3(17f, 1.6f, 43f), sheratonRot, goldMat);
        CreateWorldSign(root, "WUSE ZONE 4 FOREX PLAZA\nBUREAU DE CHANGE HUB", bdcCenter + sheratonRot * new Vector3(-10f, 9.5f, 0f), new Vector2(13f, 1.6f), new Color(0.01f, 0.42f, 0.22f, 0.95f), new Color(1f, 0.88f, 0.25f), sheratonRot * Quaternion.Euler(0f, -90f, 0f));
    }

    static void BuildMabushiBridgeAndInterchange(GameObject root)
    {
        Quaternion bridgeRot;
        Vector3 bridgeGround = ResolveLandmarkPos("MabushiBridge", new Vector3(-320f, 0f, 1150f), -25.5f, 0f, out bridgeRot);
        Vector3 bridgePos = new Vector3(bridgeGround.x, GetRoadSurfaceY(bridgeGround.x, bridgeGround.z, 0f), bridgeGround.z);
        Quaternion lowerRot = bridgeRot * Quaternion.Euler(0f, 90f, 0f);

        CreateTerrainFollowingCrossway(root, "Mabushi_Lower_Highway", bridgeGround, lowerRot, 180f, 28f, 10);

        for (float xOffset = -12f; xOffset <= 12f; xOffset += 8f)
        {
            Vector3 pierBase = bridgePos + bridgeRot * new Vector3(xOffset, -5.2f, 0f);
            float gP = GetAbujaGroundHeight(pierBase.x, pierBase.z) - 0.8f;
            float pierH = Mathf.Max(1.0f, bridgePos.y - 0.3f - gP);
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"Mabushi_Pier_{xOffset}", new Vector3(pierBase.x, gP + pierH * 0.5f, pierBase.z), new Vector3(1.8f, pierH * 0.5f, 1.8f), Quaternion.identity, flyoverConcreteMat, false);
        }

        // Under-bridge street-art graffiti murals under Mabushi Flyover abutments (+/- 20m clear of highway)
        Vector3 mPosL = bridgeGround + lowerRot * new Vector3(-20f, 0f, -15f);
        mPosL.y = GetAbujaGroundHeight(mPosL.x, mPosL.z) + 2.3f;
        CreateUnderBridgeGraffitiMural(root, "MabushiUnderpassMural_L", mPosL, new Vector3(16f, 4.2f, 0.22f), lowerRot, graffitiTag2Mat);
        Vector3 mPosR = bridgeGround + lowerRot * new Vector3(20f, 0f, 15f);
        mPosR.y = GetAbujaGroundHeight(mPosR.x, mPosR.z) + 2.3f;
        CreateUnderBridgeGraffitiMural(root, "MabushiUnderpassMural_R", mPosR, new Vector3(16f, 4.2f, 0.22f), lowerRot * Quaternion.Euler(0f, 180f, 0f), graffitiTag4Mat);

        Vector3 gantryPos = bridgePos + bridgeRot * new Vector3(0f, 3.8f, -30f);
        CreateWorldSign(root, "MABUSHI FLYOVER INTERCHANGE • SHEHU YAR'ADUA WAY\nNNAMDI AZIKIWE RING ROAD 1 OVERPASS", gantryPos - bridgeRot * new Vector3(0f, 0f, 0.25f), new Vector2(16.5f, 1.4f), new Color(0.01f, 0.38f, 0.20f, 0.95f), Color.white, bridgeRot);
        GameObject mabushiAd = CreatePrimitiveShape(root, PrimitiveType.Quad, "Mabushi Gantry Live Ad", gantryPos + bridgeRot * new Vector3(0f, 3.4f, -0.35f), new Vector3(19.0f, 4.0f, 1f), bridgeRot, billboardNitroMat, false);
        CreateVisualCube(root, "Mabushi Gantry Live Ad Back", gantryPos + bridgeRot * new Vector3(0f, 3.4f, 0f), new Vector3(19.4f, 4.4f, 0.45f), bridgeRot, underpassCeilingMat);
        AbujaBillboardAdManager.Instance?.RegisterBillboardSurface(mabushiAd.GetComponent<Renderer>(), "any");

        Quaternion banexRot;
        Vector3 banexCenter = ResolveLandmarkPos("Banex", new Vector3(-392f, 0f, 1455f), 0f, -1.5f, out banexRot);
        CreateBuildingCube(root, "Banex Plaza Block A", banexCenter + banexRot * new Vector3(0f, 9f, -22f), new Vector3(16f, 18f, 38f), banexRot, commercialFacadeMat);
        CreateBuildingCube(root, "Banex Plaza Block B", banexCenter + banexRot * new Vector3(0f, 11f, 22f), new Vector3(16f, 22f, 38f), banexRot, cbnBlueGlassMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Banex Glass Atrium", banexCenter + banexRot * new Vector3(-4f, 13f, 0f), new Vector3(12f, 13f, 12f), banexRot, officeGlassMat, true);
        CreateBuildingCube(root, "Banex Plaza Gold Crown", banexCenter + banexRot * new Vector3(0f, 22.8f, 0f), new Vector3(17f, 1.8f, 84f), banexRot, goldMat);
        CreateWorldSign(root, "BANEX PLAZA • WUSE 2\nAMINU KANO CRESCENT • TECH & RETAIL HUB", banexCenter + banexRot * new Vector3(-9.5f, 8.5f, 0f), new Vector2(14f, 1.6f), new Color(0.02f, 0.45f, 0.25f, 0.95f), Color.white, banexRot * Quaternion.Euler(0f, -90f, 0f));
    }

    static void BuildGwarinpaRoundaboutAndFlyover(GameObject root)
    {
        float gCenter = GetAbujaGroundHeight(-950f, 2158f);
        Vector3 center = new Vector3(-950f, gCenter + 0.04f, 2158f);
        int segments = 24;
        float radiusMid = 52f;
        float segLength = (2f * Mathf.PI * radiusMid / segments) * 1.15f;

        for (int i = 0; i < segments; i++)
        {
            float deg = i * (360f / segments);
            float rad = deg * Mathf.Deg2Rad;
            Vector3 segPos = new Vector3(center.x + Mathf.Sin(rad) * radiusMid, 0f, center.z + Mathf.Cos(rad) * radiusMid);
            segPos.y = GetAbujaGroundHeight(segPos.x, segPos.z) + 0.06f;
            Quaternion segRot = Quaternion.Euler(0f, deg + 90f, 0f);
            CreateVisualCube(root, $"Roundabout_Gwarinpa_Seg_{i+1}", segPos, new Vector3(18f, 0.14f, segLength), segRot, asphaltMat);

            Vector3 outerCurb = new Vector3(center.x + Mathf.Sin(rad) * (radiusMid + 8.8f), segPos.y + 0.10f, center.z + Mathf.Cos(rad) * (radiusMid + 8.8f));
            CreateVisualCube(root, $"Gwarinpa_Curb_{i+1}", outerCurb, new Vector3(0.5f, 0.24f, segLength * 0.85f), segRot, curbGreenWhiteMat);
        }

        CreateVisualCube(root, "Gwarinpa Island Lawn", center + new Vector3(0f, 0.08f, 0f), new Vector3(56f, 0.20f, 56f), medianMat);
        CreateBuildingCube(root, "Gwarinpa Obelisk Base", center + new Vector3(0f, 1.5f, 0f), new Vector3(7f, 3.5f, 7f), whiteStoneMat);
        CreateBuildingCube(root, "Gwarinpa Obelisk Pillar", center + new Vector3(0f, 8.5f, 0f), new Vector3(2.5f, 14f, 2.5f), goldMat);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "Gwarinpa Obelisk Sphere", center + new Vector3(0f, 16.5f, 0f), new Vector3(2.8f, 2.8f, 2.8f), Quaternion.identity, goldMat, true);

        CreateWorldSign(root, ">>> GWARINPA 1ST AVENUE ROUNDABOUT >>>\nEXIT TO NNAMDI AZIKIWE EXPRESSWAY & AIRPORT JN", center + new Vector3(0f, 6.2f, -44f), new Vector2(16f, 1.5f), new Color(0.85f, 0.12f, 0.12f, 0.95f), Color.white);

        // Gwarinpa Flyover Bridge Structure (x = -810m, z = 1980m) + Under-Bridge Murals
        float gBridge = GetAbujaGroundHeight(-810f, 1980f);
        Vector3 bridgeCenter = new Vector3(-810f, gBridge + 5.2f, 1980f);
        Quaternion onexRot = Quaternion.Euler(0f, 58.1f, 0f);
        CreateTerrainFollowingCrossway(root, "Lower_ONEX_Expressway", new Vector3(-810f, 0f, 1980f), onexRot, 180f, 28f, 10);
        for (float pX = -12f; pX <= 12f; pX += 8f)
        {
            Vector3 pPos = bridgeCenter + new Vector3(pX, -2.8f, 0f);
            float gP = GetAbujaGroundHeight(pPos.x, pPos.z) - 0.8f;
            float pH = Mathf.Max(1.0f, bridgeCenter.y - 0.3f - gP);
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"Gwarinpa_Pier_{pX}", new Vector3(pPos.x, gP + pH * 0.5f, pPos.z), new Vector3(1.8f, pH * 0.5f, 1.8f), Quaternion.identity, flyoverConcreteMat, false);
        }
        Vector3 gwL = new Vector3(-810f, 0f, 1980f) + onexRot * new Vector3(-20f, 0f, -15f);
        gwL.y = GetAbujaGroundHeight(gwL.x, gwL.z) + 2.3f;
        CreateUnderBridgeGraffitiMural(root, "GwarinpaUnderpassMural_L", gwL, new Vector3(16f, 4.2f, 0.22f), onexRot, graffitiTag3Mat);
        Vector3 gwR = new Vector3(-810f, 0f, 1980f) + onexRot * new Vector3(20f, 0f, 15f);
        gwR.y = GetAbujaGroundHeight(gwR.x, gwR.z) + 2.3f;
        CreateUnderBridgeGraffitiMural(root, "GwarinpaUnderpassMural_R", gwR, new Vector3(16f, 4.2f, 0.22f), onexRot * Quaternion.Euler(0f, 180f, 0f), graffitiTag1Mat);

        // Terrain-following Connector Road to Life Camp Drift Arena (+9.5m plateau)
        Vector3 connStart = new Vector3(-1070f, 0f, 1966f);
        Vector3 connEnd = new Vector3(-1330f, 0f, 1954f);
        int connSegs = 12;
        for (int c = 0; c < connSegs; c++)
        {
            Vector3 a = Vector3.Lerp(connStart, connEnd, (float)c / connSegs);
            Vector3 b = Vector3.Lerp(connStart, connEnd, (float)(c + 1) / connSegs);
            Vector3 mid = (a + b) * 0.5f;
            mid.y = GetAbujaGroundHeight(mid.x, mid.z) + 0.06f;
            Vector3 dir = b - a;
            dir.y = 0f;
            CreateVisualCube(root, $"LifeCamp_Connector_Seg_{c}", mid, new Vector3(16f, 0.16f, dir.magnitude * 1.15f), Quaternion.LookRotation(dir.normalized, Vector3.up), asphaltMat);
        }
    }

    static void BuildLifeCampDriftArena(GameObject root)
    {
        Vector3 center = RaceBootstrap.LifeCampLoopCenter;
        float gLifeCamp = GetAbujaGroundHeight(center.x, center.z);
        center.y = gLifeCamp + 0.05f;
        const int segments = 48;
        float radiusX = RaceBootstrap.LifeCampLoopRadiusX;
        float radiusZ = RaceBootstrap.LifeCampLoopRadiusZ;

        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "LifeCamp_Central_CurbRim", center + Vector3.up * 0.04f, new Vector3(386f, 0.12f, 306f), Quaternion.identity, highwayConcreteShoulderMat != null ? highwayConcreteShoulderMat : flyoverConcreteMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "LifeCamp_Central_LawnOval", center + Vector3.up * 0.08f, new Vector3(376f, 0.12f, 296f), Quaternion.identity, medianMat, false);

        for (int i = 0; i < segments; i++)
        {
            float angleA = i * Mathf.PI * 2f / segments;
            float angleB = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 pointA = new Vector3(Mathf.Sin(angleA) * radiusX, 0f, Mathf.Cos(angleA) * radiusZ);
            Vector3 pointB = new Vector3(Mathf.Sin(angleB) * radiusX, 0f, Mathf.Cos(angleB) * radiusZ);
            Vector3 midpoint = center + (pointA + pointB) * 0.5f;
            midpoint.y = GetAbujaGroundHeight(midpoint.x, midpoint.z) + 0.06f;
            Vector3 direction = pointB - pointA;
            float segmentLength = direction.magnitude * 1.04f;
            Quaternion rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            CreateVisualCube(root, $"LifeCamp_RingRoad_{i + 1:00}", midpoint, new Vector3(17f, 0.14f, segmentLength), rotation, asphaltMat);
        }

        string arenaSign = IsAirportCorridorMode
            ? "AIRPORT ROUNDABOUT DRIFT ARENA\nBILL CLINTON DRIVE • AIRPORT EXPRESSWAY"
            : "LIFE CAMP ROUNDABOUT DRIFT ARENA\nSHEHU YAR'ADUA WAY • RING ROAD 2";
        CreateWorldSign(root, arenaSign, center + new Vector3(0f, 5.5f, radiusZ + 20f), new Vector2(16f, 1.8f), new Color(0.04f, 0.28f, 0.16f, 0.96f), Color.white);
    }

    static void BuildJabiLakeWaterfrontAndMall(GameObject root)
    {
        bool realGis = AbujaRealGisData.IsLoaded;
        float waterY = realGis ? AbujaRealGisData.Data.jabiWaterY : -3.4f;

        if (!realGis)
        {
            Vector3 lakeCenter = new Vector3(-1485f, waterY, 1300f);
            CreateVisualCube(root, "Jabi Lake Main Basin", lakeCenter, new Vector3(450f, 0.18f, 650f), waterMat);
            CreateVisualCube(root, "Jabi Shoreline Embankment", new Vector3(-1248f, -3.45f, 1300f), new Vector3(6f, 1.5f, 600f), whiteStoneMat);
        }

        Quaternion mallRot;
        Vector3 mallCenter = ResolveLandmarkPos("JabiLakeMall", new Vector3(-1175f, 0f, 1250f), 0f, -2.0f, out mallRot);
        Material boardwalkWoodMat = CreateMaterial("Runtime_BoardwalkWood", new Color(0.52f, 0.36f, 0.22f), 0.35f, 0.05f);

        if (!realGis)
        {
            CreateBuildingCube(root, "Jabi Boardwalk Deck", new Vector3(-1255f, -3.40f, 1300f), new Vector3(12f, 1.5f, 600f), boardwalkWoodMat);
        }

        Vector3 jettyCenter = realGis
            ? new Vector3(mallCenter.x - 110f, waterY + 0.12f, mallCenter.z - 25f)
            : new Vector3(-1292f, -3.42f, 1300f);

        if (!realGis || !IsTooCloseToAnyRoad(jettyCenter, 28f))
        {
            CreateBuildingCube(root, "Jabi Marina Pier Deck", jettyCenter, new Vector3(70f, 1.5f, 10f), boardwalkWoodMat);
            CreateBuildingCube(root, "Jabi Marina Terminal", jettyCenter + new Vector3(-32f, 3.2f, 0f), new Vector3(14f, 6.0f, 18f), whiteStoneMat);
            CreateWorldSign(root, "JABI BOAT CLUB & MARINA\nJET-SKI HIRE • SPEEDBOATS", jettyCenter + new Vector3(-20f, 4.6f, 0f), new Vector2(13f, 1.4f), new Color(0.04f, 0.32f, 0.58f, 0.96f), Color.white, Quaternion.Euler(0f, 90f, 0f));

            Color[] boatColors = { new Color(0.95f, 0.25f, 0.12f), new Color(0.05f, 0.65f, 0.92f), new Color(0.98f, 0.78f, 0.12f) };
            for (int b = 0; b < 3; b++)
            {
                Vector3 boatPos = new Vector3(jettyCenter.x - 16f + b * 14f, waterY + 0.25f, jettyCenter.z + ((b % 2 == 0) ? 11f : -11f));
                Material hullMat = CreateMaterial($"JabiSpeedboatMat_{b}", boatColors[b], 0.85f, 0.2f);
                CreateVisualCube(root, $"Jabi_Speedboat_Hull_{b}", boatPos, new Vector3(3.4f, 0.9f, 9.5f), Quaternion.Euler(0f, 90f, 0f), hullMat);
                CreateVisualCube(root, $"Jabi_Speedboat_Cabin_{b}", boatPos + new Vector3(-0.6f, 0.75f, 0f), new Vector3(2.4f, 0.75f, 4.2f), Quaternion.Euler(0f, 90f, 0f), whiteStoneMat);
            }
        }

        if (!realGis)
        {
            for (float zLamp = 1040f; zLamp <= 1560f; zLamp += 65f)
            {
                CreateVisualCube(root, $"JabiPromenadeLampPost_{zLamp}", new Vector3(-1251f, -0.25f, zLamp), new Vector3(0.18f, 4.8f, 0.18f), barrierMat);
                CreatePrimitiveShape(root, PrimitiveType.Sphere, $"JabiPromenadeLampBulb_{zLamp}", new Vector3(-1251f, 2.25f, zLamp), new Vector3(0.65f, 0.65f, 0.65f), Quaternion.identity, streetLampGlowMat, false);
            }
        }

        // Jabi Lake Mall anchored on real GPS waterfront coordinates
        CreateBuildingCube(root, "Jabi Mall Central Atrium", mallCenter + mallRot * new Vector3(0f, 12f, 0f), new Vector3(28f, 24f, 60f), mallRot, wtcGlassMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Jabi Mall Rotunda", mallCenter + mallRot * new Vector3(-12f, 12f, 0f), new Vector3(16f, 12f, 16f), mallRot, officeGlassMat, true);
        CreateBuildingCube(root, "Jabi Mall Gold Skylight", mallCenter + mallRot * new Vector3(0f, 24.5f, 0f), new Vector3(26f, 1.8f, 56f), mallRot, goldMat);
        CreateBuildingCube(root, "Jabi Mall North Retail Wing", mallCenter + mallRot * new Vector3(4f, 10.5f, 65f), new Vector3(24f, 21f, 75f), mallRot, commercialFacadeMat);
        CreateBuildingCube(root, "Jabi Mall Silverbird Wing", mallCenter + mallRot * new Vector3(4f, 11.5f, -65f), new Vector3(24f, 23f, 75f), mallRot, cbnBlueGlassMat);
        CreateWorldSign(root, "SILVERBIRD CINEMAS • JABI LAKE MALL\nVIP 3D CINEMA • WATERFRONT ARCADE", mallCenter + mallRot * new Vector3(-15f, 15f, -65f), new Vector2(16.5f, 1.8f), new Color(0.85f, 0.12f, 0.12f, 0.98f), Color.white, mallRot * Quaternion.Euler(0f, -90f, 0f));

        Vector3 roofSignPos = mallCenter + mallRot * new Vector3(0f, 26.5f, 0f);
        CreateVisualCube(root, "Jabi Mall Neon Roof Frame", roofSignPos, new Vector3(3.5f, 3.8f, 52f), mallRot, goldMat);
        CreateWorldSign(root, "★ JABI LAKE MALL • WATERFRONT PROMENADE ★\nNIGERIA'S PREMIER LAKESIDE SHOPPING DESTINATION", roofSignPos - mallRot * new Vector3(2.0f, 0f, 0f), new Vector2(24f, 2.5f), new Color(0.01f, 0.35f, 0.65f, 0.98f), new Color(0.4f, 0.95f, 1f), mallRot * Quaternion.Euler(0f, -90f, 0f));

        if (!realGis)
        {
            float gPylon = GetAbujaGroundHeight(-1230f, 1420f);
            Vector3 pylonL = new Vector3(-1248f, gPylon + 12.5f, 1420f);
            Vector3 pylonR = new Vector3(-1212f, gPylon + 12.5f, 1420f);
            CreateBuildingCube(root, "Jabi Suspension Pylon L", pylonL, new Vector3(1.8f, 27f, 1.8f), whiteStoneMat);
            CreateBuildingCube(root, "Jabi Suspension Pylon R", pylonR, new Vector3(1.8f, 27f, 1.8f), whiteStoneMat);
            CreateBuildingCube(root, "Jabi Suspension Finial L", pylonL + new Vector3(0f, 14.0f, 0f), new Vector3(2.4f, 2.2f, 2.4f), goldMat);
            CreateBuildingCube(root, "Jabi Suspension Finial R", pylonR + new Vector3(0f, 14.0f, 0f), new Vector3(2.4f, 2.2f, 2.4f), goldMat);
        }
    }

    static void BuildAirportJunctionTransitHub(GameObject root)
    {
        Vector3 hubPos = new Vector3(-1134f, GetAbujaGroundHeight(-1134f, 738f) - 0.5f, 738f);
        Quaternion hubRot = Quaternion.identity;

        if (AbujaRealGisData.IsLoaded && RaceBootstrap.GrandLoopCheckpoints != null && RaceBootstrap.GrandLoopCheckpoints.Length > 4)
        {
            RaceBootstrap.CheckpointDef utakoCp = RaceBootstrap.GrandLoopCheckpoints[4];
            hubRot = Quaternion.Euler(0f, utakoCp.rotationY, 0f);
            Vector3 sideXZ = utakoCp.position + (hubRot * Vector3.right) * 34f;
            hubPos = new Vector3(sideXZ.x, GetAbujaGroundHeight(sideXZ.x, sideXZ.z) - 0.5f, sideXZ.z);
        }

        if (IsTooCloseToAnyRoad(hubPos, 20f))
            return;

        CreateBuildingCube(root, "BRT Terminal Platform", hubPos + new Vector3(0f, 0.7f, 0f), new Vector3(18f, 1.4f, 65f), hubRot, whiteStoneMat);
        CreateBuildingCube(root, "BRT Canopy Roof", hubPos + new Vector3(0f, 7.0f, 0f), new Vector3(22f, 0.8f, 70f), hubRot, cbnBlueGlassMat);
        CreateWorldSign(root, "UTAKO / AIRPORT JUNCTION • JABI TRANSIT HUB\nSHEHU YAR'ADUA WAY • NNAMDI AZIKIWE EXPRESSWAY", hubPos + hubRot * new Vector3(-12f, 8.0f, 0f), new Vector2(16.5f, 1.5f), new Color(0.04f, 0.28f, 0.52f, 0.95f), Color.white, hubRot * Quaternion.Euler(0f, -90f, 0f));
    }

    static void BuildWuyeAndNationalStadiumFlyover(GameObject root)
    {
        Quaternion stadRot;
        Vector3 stadiumPos = ResolveLandmarkPos("NationalStadium", new Vector3(-1010f, 0f, 100f), 0f, -1.2f, out stadRot);

        int count = cachedGrandLoopSpline != null ? cachedGrandLoopSpline.Count : 0;
        SplineSample wuyeCrest = IsAirportCorridorMode
            ? FindFlyoverCrestInRange(
                Mathf.Max(0, count / 20),
                Mathf.Max(1, count / 6),
                new Vector3(-820f, 0f, 120f),
                Quaternion.Euler(0f, -110f, 0f) * Vector3.forward)
            : FindFlyoverCrestInRange(
                Mathf.Max(0, count / 2),
                Mathf.Max(1, count - 1),
                new Vector3(-820f, 0f, 120f),
                Quaternion.Euler(0f, 156f, 0f) * Vector3.forward);
        Vector3 bridgeGround = new Vector3(wuyeCrest.position.x, GetAbujaGroundHeight(wuyeCrest.position.x, wuyeCrest.position.z), wuyeCrest.position.z);
        Vector3 bridgeCenter = wuyeCrest.position;
        Quaternion bridgeRot = Quaternion.LookRotation(wuyeCrest.forward, Vector3.up);
        Quaternion lowerRot = bridgeRot * Quaternion.Euler(0f, 90f, 0f);

        CreateTerrainFollowingCrossway(root, "Wuye_Lower_Crossway", bridgeGround, lowerRot, 160f, 26f, 10);

        for (float xOffset = -12f; xOffset <= 12f; xOffset += 8f)
        {
            Vector3 pierBase = bridgeCenter + bridgeRot * new Vector3(xOffset, -5.2f, 0f);
            float gP = GetAbujaGroundHeight(pierBase.x, pierBase.z) - 0.8f;
            float pierH = Mathf.Max(1.0f, bridgeCenter.y - 0.3f - gP);
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"Wuye_Pier_{xOffset}", new Vector3(pierBase.x, gP + pierH * 0.5f, pierBase.z), new Vector3(1.8f, pierH * 0.5f, 1.8f), Quaternion.identity, flyoverConcreteMat, false);
        }

        // Under-bridge street-art graffiti murals under Wuye/Stadium Flyover abutments (+/- 20m clear of highway)
        Vector3 wuL = bridgeGround + lowerRot * new Vector3(-20f, 0f, -15f);
        wuL.y = GetAbujaGroundHeight(wuL.x, wuL.z) + 2.3f;
        CreateUnderBridgeGraffitiMural(root, "WuyeUnderpassMural_L", wuL, new Vector3(16f, 4.2f, 0.22f), lowerRot, graffitiTag4Mat);
        Vector3 wuR = bridgeGround + lowerRot * new Vector3(20f, 0f, 15f);
        wuR.y = GetAbujaGroundHeight(wuR.x, wuR.z) + 2.3f;
        CreateUnderBridgeGraffitiMural(root, "WuyeUnderpassMural_R", wuR, new Vector3(16f, 4.2f, 0.22f), lowerRot * Quaternion.Euler(0f, 180f, 0f), graffitiTag3Mat);

        CreateWorldSign(root, "WUYE FLYOVER • MKO ABIOLA NATIONAL STADIUM\nNNAMDI AZIKIWE EXPRESSWAY • 60,000 SEATS", bridgeCenter + bridgeRot * new Vector3(0f, 4.0f, -30f), new Vector2(16.5f, 1.4f), new Color(0.01f, 0.42f, 0.20f, 0.95f), Color.white, bridgeRot);

        int bowlSegs = 36;
        float radX = 72f;
        float radZ = 90f;

        for (int b = 0; b < bowlSegs; b++)
        {
            float ang = b * (360f / bowlSegs) * Mathf.Deg2Rad;
            Vector3 segPos = stadiumPos + new Vector3(Mathf.Sin(ang) * radX, 15f, Mathf.Cos(ang) * radZ);
            Quaternion segRot = Quaternion.Euler(0f, b * (360f / bowlSegs), 0f);
            CreateBuildingCube(root, $"StadiumGrandstand_{b}", segPos, new Vector3(14f, 30f, 18f), segRot, whiteStoneMat);
            CreateBuildingCube(root, $"StadiumTensileRoof_{b}", segPos + new Vector3(0f, 15.5f, 0f), new Vector3(15f, 1.8f, 19f), segRot, whiteStoneMat);
        }

        CreateVisualCube(root, "Stadium Running Track", stadiumPos + new Vector3(0f, 1.3f, 0f), new Vector3(70f, 0.3f, 95f), barrierChevronMat);
        CreateVisualCube(root, "Stadium Football Pitch", stadiumPos + new Vector3(0f, 1.42f, 0f), new Vector3(50f, 0.3f, 75f), medianMat);

        Vector3[] flOffsets = { new Vector3(-68f, 0f, -85f), new Vector3(68f, 0f, -85f), new Vector3(-68f, 0f, 85f), new Vector3(68f, 0f, 85f) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 flPos = stadiumPos + flOffsets[i];
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"Stadium Floodlight Mast {i+1}", flPos + new Vector3(0f, 20f, 0f), new Vector3(2.2f, 20f, 2.2f), Quaternion.identity, flyoverConcreteMat, true);
            CreateBuildingCube(root, $"Stadium Floodlight Head {i+1}", flPos + new Vector3(0f, 40f, 0f), new Vector3(8f, 3.0f, 4f), goldMat);
        }

        CreatePrimitiveShape(root, PrimitiveType.Sphere, "Abuja Velodrome Dome", stadiumPos + new Vector3(95f, 10f, -30f), new Vector3(42f, 20f, 52f), Quaternion.identity, whiteStoneMat, true);

        CreateWorldSign(root, "MOSHOOD ABIOLA NATIONAL STADIUM ABUJA\nFEDERAL MINISTRY OF SPORTS • 60,000 CAPACITY ARENA", stadiumPos + new Vector3(68f, 13f, 0f), new Vector2(16.5f, 1.6f), new Color(0.01f, 0.45f, 0.22f, 0.95f), Color.white, Quaternion.Euler(0f, 90f, 0f));
    }

    static void BuildAbujaCityGateMonument(GameObject root)
    {
        Quaternion gateRot;
        Vector3 gatePos = ResolveLandmarkPos("CityGate", new Vector3(-480f, 0f, -420f), 115f, -0.6f, out gateRot);
        if (AbujaRealGisData.IsLoaded)
            gatePos.y = GetRoadSurfaceY(gatePos.x, gatePos.z, 0f) - 0.6f;

        Quaternion leanWestRot = gateRot * Quaternion.Euler(0f, 0f, -26f);
        Quaternion leanEastRot = gateRot * Quaternion.Euler(0f, 0f, 26f);
        CreateBuildingCube(root, "City Gate Inclined Wing West", gatePos + gateRot * new Vector3(-22.0f, 11.8f, 0f), new Vector3(4.2f, 26.0f, 5.2f), leanWestRot, whiteStoneMat);
        CreateBuildingCube(root, "City Gate Inclined Wing East", gatePos + gateRot * new Vector3(22.0f, 11.8f, 0f), new Vector3(4.2f, 26.0f, 5.2f), leanEastRot, whiteStoneMat);

        CreateBuildingCube(root, "City Gate Buttress West", gatePos + gateRot * new Vector3(-26.5f, 6.0f, 0f), new Vector3(3.2f, 12.0f, 6.4f), gateRot, goldMat);
        CreateBuildingCube(root, "City Gate Buttress East", gatePos + gateRot * new Vector3(26.5f, 6.0f, 0f), new Vector3(3.2f, 12.0f, 6.4f), gateRot, goldMat);

        CreateBuildingCube(root, "City Gate Arch Canopy Lower", gatePos + gateRot * new Vector3(0f, 22.4f, 0f), new Vector3(50f, 2.8f, 5.8f), gateRot, whiteStoneMat);
        CreateBuildingCube(root, "City Gate Arch Canopy Upper", gatePos + gateRot * new Vector3(0f, 24.4f, 0f), new Vector3(56f, 1.8f, 6.6f), gateRot, whiteStoneMat);
        CreateBuildingCube(root, "City Gate Gold Crown", gatePos + gateRot * new Vector3(0f, 25.7f, 0f), new Vector3(58f, 1.0f, 7.0f), gateRot, goldMat);

        CreateBuildingCube(root, "City Gate Coat Of Arms", gatePos + gateRot * new Vector3(0f, 20.1f, -3.1f), new Vector3(6.5f, 5.5f, 0.4f), gateRot, goldMat);
        CreateBuildingCube(root, "City Gate Shield", gatePos + gateRot * new Vector3(0f, 20.1f, -3.4f), new Vector3(3.8f, 3.8f, 0.3f), gateRot, barrierChevronMat);

        CreateBuildingCube(root, "City Gate Obelisk L", gatePos + gateRot * new Vector3(-36f, 13.5f, 0f), new Vector3(2.5f, 27f, 2.5f), gateRot, whiteStoneMat);
        CreateBuildingCube(root, "City Gate Obelisk R", gatePos + gateRot * new Vector3(36f, 13.5f, 0f), new Vector3(2.5f, 27f, 2.5f), gateRot, whiteStoneMat);
        CreateVisualCube(root, "City Gate Uplight Strip L", gatePos + gateRot * new Vector3(-24.0f, 1.5f, 0f), new Vector3(0.4f, 0.4f, 5.5f), gateRot, streetLampGlowMat);
        CreateVisualCube(root, "City Gate Uplight Strip R", gatePos + gateRot * new Vector3(24.0f, 1.5f, 0f), new Vector3(0.4f, 0.4f, 5.5f), gateRot, streetLampGlowMat);
        Material gateGreenGlow = CreateEmissiveMaterial("Runtime_GateGreenGlow", new Color(0.05f, 0.9f, 0.42f), new Color(0.15f, 2.2f, 0.9f));
        CreateVisualCube(root, "City Gate Rib Green L", gatePos + gateRot * new Vector3(-21.6f, 12.2f, -2.75f), new Vector3(0.55f, 22f, 0.25f), leanWestRot, gateGreenGlow);
        CreateVisualCube(root, "City Gate Rib Green R", gatePos + gateRot * new Vector3(21.6f, 12.2f, -2.75f), new Vector3(0.55f, 22f, 0.25f), leanEastRot, gateGreenGlow);
        CreateVisualCube(root, "City Gate Planter West", gatePos + gateRot * new Vector3(-26.5f, 0.7f, 0f), new Vector3(8.5f, 1.4f, 9.5f), gateRot, whiteStoneMat);
        CreateVisualCube(root, "City Gate Planter East", gatePos + gateRot * new Vector3(26.5f, 0.7f, 0f), new Vector3(8.5f, 1.4f, 9.5f), gateRot, whiteStoneMat);

        if (!AbujaRealGisData.IsLoaded)
        {
            Vector3 poolPos = gatePos + gateRot * new Vector3(0f, 0.65f, 28f);
            CreateVisualCube(root, "City Gate Pool Basin", poolPos, new Vector3(42f, 0.25f, 24f), gateRot, waterMat);
        }

        for (int i = -3; i <= 3; i++)
        {
            if (Mathf.Abs(i) < 2) continue; // keep flags strictly off highway shoulders
            Vector3 fp = gatePos + gateRot * new Vector3(i * 11f, 0f, -12f);
            fp.y = GetAbujaGroundHeight(fp.x, fp.z);
            CreateFlagpole(root, fp);
        }

        CreateWorldSign(root, "FEDERAL REPUBLIC OF NIGERIA • WELCOME TO ABUJA\nCAPITAL CITY GATEWAY • UMARU MUSA YAR'ADUA EXPRESSWAY", gatePos + gateRot * new Vector3(0f, 10.2f, -3.5f), new Vector2(18f, 1.7f), new Color(0.01f, 0.38f, 0.20f, 0.96f), Color.white, gateRot);
    }

    static void BuildCentralBusinessDistrictCore(GameObject root)
    {
        Quaternion wtcRot, cbnRot, nnpcRot, mtRot;
        Vector3 wtcPos = ResolveLandmarkPos("WTC", new Vector3(-238f, 0f, -262f), 58f, -1.5f, out wtcRot);
        CreateBuildingCube(root, "WTC Tower 1 (Offices)", wtcPos + wtcRot * new Vector3(0f, 33f, 0f), new Vector3(18f, 66f, 26f), wtcRot, wtcGlassMat);
        CreateBuildingCube(root, "WTC Tower 2 (Residences)", wtcPos + wtcRot * new Vector3(0f, 31f, 35f), new Vector3(18f, 62f, 24f), wtcRot, wtcGlassMat);
        CreateBuildingCube(root, "WTC Gold Spire", wtcPos + wtcRot * new Vector3(0f, 67.5f, 0f), new Vector3(1.4f, 8.0f, 1.4f), wtcRot, goldMat);
        CreateWorldSign(root, "WORLD TRADE CENTRE ABUJA\nCENTRAL BUSINESS DISTRICT • FINANCIAL HUB", wtcPos + wtcRot * new Vector3(11f, 9.5f, 0f), new Vector2(14f, 1.6f), new Color(0.05f, 0.22f, 0.45f, 0.95f), Color.white, wtcRot * Quaternion.Euler(0f, 90f, 0f));

        Vector3 cbnPos = ResolveLandmarkPos("CBN", new Vector3(-118f, 0f, -372f), 57f, -1.5f, out cbnRot);
        CreateBuildingCube(root, "CBN Tower Podium", cbnPos + cbnRot * new Vector3(0f, 9f, 0f), new Vector3(28f, 18f, 38f), cbnRot, whiteStoneMat);
        CreateBuildingCube(root, "CBN Blue Glass Tower", cbnPos + cbnRot * new Vector3(0f, 29f, 0f), new Vector3(22f, 40f, 32f), cbnRot, cbnBlueGlassMat);
        CreateBuildingCube(root, "CBN Gold Crown", cbnPos + cbnRot * new Vector3(0f, 49.5f, 0f), new Vector3(23f, 1.8f, 33f), cbnRot, goldMat);
        CreateWorldSign(root, "CENTRAL BANK OF NIGERIA (CBN) HQ\nPLOT 33 GARKI CBD • FINANCIAL MONETARY AUTHORITY", cbnPos + cbnRot * new Vector3(-15f, 9.5f, 0f), new Vector2(14f, 1.5f), new Color(0.08f, 0.18f, 0.42f, 0.95f), new Color(1f, 0.85f, 0.25f), cbnRot * Quaternion.Euler(0f, -90f, 0f));

        Vector3 nnpcPos = ResolveLandmarkPos("NNPC", new Vector3(-278f, 0f, -340f), 57f, -1.5f, out nnpcRot);
        CreateBuildingCube(root, "NNPC Podium", nnpcPos + nnpcRot * new Vector3(0f, 4f, 0f), new Vector3(26f, 8f, 26f), nnpcRot, whiteStoneMat);
        Vector3[] nnpcOffsets = { new Vector3(-6f, 0f, -6f), new Vector3(6f, 0f, -6f), new Vector3(-6f, 0f, 6f), new Vector3(6f, 0f, 6f) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 tPos = nnpcPos + nnpcRot * nnpcOffsets[i];
            CreatePrimitiveShape(root, PrimitiveType.Cylinder, $"NNPC Bronze Tower {i+1}", tPos + new Vector3(0f, 18f, 0f), new Vector3(6.5f, 18f, 6.5f), Quaternion.identity, nnpcBronzeGlassMat, true);
            CreateBuildingCube(root, $"NNPC Crown {i+1}", tPos + new Vector3(0f, 36.5f, 0f), new Vector3(7f, 1.5f, 7f), goldMat);
        }
        CreateWorldSign(root, "NNPC TOWERS (4x 15-STOREY)\nHERBERT MACAULAY WAY • CBD", nnpcPos + nnpcRot * new Vector3(-15f, 8.5f, 0f), new Vector2(13f, 1.5f), new Color(0.22f, 0.14f, 0.06f, 0.95f), new Color(1f, 0.85f, 0.35f), nnpcRot * Quaternion.Euler(0f, -90f, 0f));

        Vector3 mtPos = ResolveLandmarkPos("MillenniumTower", new Vector3(-72f, 0f, -295f), 57f, -1.5f, out mtRot);
        CreateBuildingCube(root, "Millennium Cultural Base", mtPos + mtRot * new Vector3(0f, 6f, 0f), new Vector3(24f, 12f, 24f), mtRot, whiteStoneMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Millennium Tower Spire", mtPos + new Vector3(0f, 39f, 0f), new Vector3(4.0f, 38f, 4.0f), Quaternion.identity, whiteStoneMat, true);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "Millennium Observation Pod", mtPos + new Vector3(0f, 53f, 0f), new Vector3(12f, 8f, 12f), Quaternion.identity, wtcGlassMat, true);
        CreateBuildingCube(root, "Millennium Spire Needle", mtPos + new Vector3(0f, 81f, 0f), new Vector3(1.2f, 24f, 1.2f), goldMat);
        CreateWorldSign(root, "MILLENNIUM TOWER (170M SPIRE)\nCENTRAL BUSINESS DISTRICT", mtPos + mtRot * new Vector3(-13f, 8.5f, 0f), new Vector2(13f, 1.5f), new Color(0.14f, 0.18f, 0.32f, 0.94f), Color.white, mtRot * Quaternion.Euler(0f, -90f, 0f));
    }

    static void BuildChurchgateTowers(GameObject root)
    {
        Quaternion rot;
        Vector3 plazaPos = ResolveLandmarkPos("Churchgate", new Vector3(4f, 0f, -188f), 25f, -1.5f, out rot);

        CreateBuildingCube(root, "Churchgate Tower 1", plazaPos + rot * new Vector3(-14f, 23f, 0f), new Vector3(14f, 46f, 22f), rot, officeGlassMat);
        CreateBuildingCube(root, "Churchgate Tower 2", plazaPos + rot * new Vector3(14f, 23f, 0f), new Vector3(14f, 46f, 22f), rot, officeGlassMat);
        CreateBuildingCube(root, "Churchgate Skybridge", plazaPos + rot * new Vector3(0f, 25f, 0f), new Vector3(16f, 4.5f, 8f), rot, wtcGlassMat);
        CreateBuildingCube(root, "Churchgate Crown 1", plazaPos + rot * new Vector3(-14f, 46.5f, 0f), new Vector3(15f, 1.6f, 23f), rot, goldMat);
        CreateBuildingCube(root, "Churchgate Crown 2", plazaPos + rot * new Vector3(14f, 46.5f, 0f), new Vector3(15f, 1.6f, 23f), rot, goldMat);
        CreateBuildingCube(root, "Churchgate Podium Base", plazaPos + rot * new Vector3(0f, 3.5f, 0f), new Vector3(48f, 7.0f, 32f), rot, whiteStoneMat);
        CreateVisualCube(root, "Churchgate Forecourt Fountain", plazaPos + rot * new Vector3(0f, 1.45f, 22f), new Vector3(16f, 0.25f, 16f), rot, waterMat);

        Vector3 fpL = plazaPos + rot * new Vector3(-10f, 0f, 26f);
        fpL.y = GetAbujaGroundHeight(fpL.x, fpL.z);
        CreateFlagpole(root, fpL);
        Vector3 fpR = plazaPos + rot * new Vector3(10f, 0f, 26f);
        fpR.y = GetAbujaGroundHeight(fpR.x, fpR.z);
        CreateFlagpole(root, fpR);

        CreateWorldSign(root, "CHURCHGATE TOWERS • PLOT 473 CONSTITUTION AVENUE\nFIRST-CLASS COMMERCIAL & DIPLOMATIC HEADQUARTERS", plazaPos + rot * new Vector3(0f, 7.2f, -17f), new Vector2(16.5f, 1.5f), new Color(0.08f, 0.22f, 0.48f, 0.95f), new Color(1f, 0.88f, 0.3f), rot);
    }

    static void BuildAsoRockBackdrop(GameObject root)
    {
        float gAso1 = GetAbujaGroundHeight(280f, 1550f) - 6.0f;
        CreateGraniteMonolithObject(root, "Aso Rock Main Monolith", new Vector3(280f, gAso1, 1550f), 220f, 180f, 240f, 11);
        float gAso2 = GetAbujaGroundHeight(420f, 1380f) - 6.0f;
        CreateGraniteMonolithObject(root, "Aso Rock Flanking Ridge", new Vector3(420f, gAso2, 1380f), 140f, 130f, 165f, 29);

        float gKatampe = GetAbujaGroundHeight(-520f, 2320f) - 5.0f;
        Vector3 katampePos = new Vector3(-520f, gKatampe, 2320f);
        CreateGraniteMonolithObject(root, "Katampe Hill Monolith", katampePos, 190f, 150f, 145f, 47);

        Vector3 mastBase = katampePos + new Vector3(0f, 140f, 0f);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Katampe Telecom Mast Lower", mastBase + new Vector3(0f, 22f, 0f), new Vector3(2.2f, 22f, 2.2f), Quaternion.identity, curbRedWhiteMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Katampe Telecom Mast Upper", mastBase + new Vector3(0f, 52f, 0f), new Vector3(1.2f, 12f, 1.2f), Quaternion.identity, whiteStoneMat, false);
        Material beaconRedMat = CreateEmissiveMaterial("Runtime_BeaconRed", Color.red, new Color(3.5f, 0.2f, 0.2f));
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "Katampe Aviation Beacon", mastBase + new Vector3(0f, 65f, 0f), new Vector3(2.4f, 2.4f, 2.4f), Quaternion.identity, beaconRedMat, false);
    }

    static GameObject CreateGraniteMonolithObject(GameObject root, string name, Vector3 basePos, float radiusX, float radiusZ, float height, int seed)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = basePos;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = CreateGraniteMonolithMesh(name + "_Mesh", radiusX, radiusZ, height, 28, 14, seed);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.material = rockMat;
        return go;
    }

    static Mesh CreateGraniteMonolithMesh(string meshName, float radiusX, float radiusZ, float height, int radialSegs, int heightRings, int seed)
    {
        int ringCount = heightRings + 1;
        int vertCount = ringCount * radialSegs + 1;
        Vector3[] verts = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];

        for (int r = 0; r <= heightRings; r++)
        {
            float v = (float)r / heightRings;
            float domeProfile = Mathf.Pow(Mathf.Max(0.001f, 1f - Mathf.Pow(v, 1.65f)), 0.52f);
            float y = v * height;

            for (int k = 0; k < radialSegs; k++)
            {
                float angle = (float)k / radialSegs * Mathf.PI * 2f;
                float u = (float)k / radialSegs;

                float cliffRidge = (Mathf.PerlinNoise(Mathf.Sin(angle) * 2.4f + seed, Mathf.Cos(angle) * 2.4f + seed) - 0.5f) * 0.26f;
                float fissure = (Mathf.PerlinNoise(u * 9.0f + seed, v * 3.5f) - 0.5f) * 0.14f;
                float radialScale = Mathf.Max(0.12f, domeProfile * (1f + cliffRidge + fissure));

                float x = Mathf.Sin(angle) * radiusX * radialScale;
                float z = Mathf.Cos(angle) * radiusZ * radialScale;

                int idx = r * radialSegs + k;
                verts[idx] = new Vector3(x, y, z);
                uvs[idx] = new Vector2(u * 4f, v * 2f);
            }
        }

        int apexIdx = vertCount - 1;
        verts[apexIdx] = new Vector3(0f, height * 1.02f, 0f);
        uvs[apexIdx] = new Vector2(0.5f, 1f);

        int[] tris = new int[(heightRings * radialSegs * 2 + radialSegs) * 3];
        int t = 0;
        for (int r = 0; r < heightRings; r++)
        {
            for (int k = 0; k < radialSegs; k++)
            {
                int kNext = (k + 1) % radialSegs;
                int a00 = r * radialSegs + k;
                int a01 = r * radialSegs + kNext;
                int a10 = (r + 1) * radialSegs + k;
                int a11 = (r + 1) * radialSegs + kNext;

                tris[t++] = a00;
                tris[t++] = a01;
                tris[t++] = a10;

                tris[t++] = a01;
                tris[t++] = a11;
                tris[t++] = a10;
            }
        }

        int topRingBase = heightRings * radialSegs;
        for (int k = 0; k < radialSegs; k++)
        {
            int kNext = (k + 1) % radialSegs;
            tris[t++] = apexIdx;
            tris[t++] = topRingBase + k;
            tris[t++] = topRingBase + kNext;
        }

        Mesh mesh = new Mesh();
        mesh.name = meshName;
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void BuildAirportCorridorLandmarks(GameObject root)
    {
        EnsureSplineReady();
        int count = cachedGrandLoopSpline != null ? cachedGrandLoopSpline.Count : 0;

        // 1. 3 Overhead Pedestrian Footbridges with green Abuja directional highway signs
        void CreatePedestrianBridge(string prefix, int splineIdx, string signText)
        {
            if (count < 4) return;
            int idx = Mathf.Clamp(splineIdx, 0, count - 1);
            SplineSample s = cachedGrandLoopSpline[idx];
            Quaternion rot = Quaternion.LookRotation(s.forward, Vector3.up);
            Vector3 deckCenter = s.position + Vector3.up * 7.2f;
            CreateVisualCube(root, $"{prefix}_BridgeDeck", deckCenter, new Vector3(24.0f, 0.7f, 4.2f), rot, flyoverConcreteMat);
            CreateVisualCube(root, $"{prefix}_RoofCanopy", deckCenter + Vector3.up * 3.1f, new Vector3(24.6f, 0.35f, 4.8f), rot, medianMat);
            CreateVisualCube(root, $"{prefix}_TrussWallF", deckCenter + Vector3.up * 1.5f + s.forward * 1.9f, new Vector3(24.0f, 2.2f, 0.25f), rot, whiteStoneMat);
            CreateVisualCube(root, $"{prefix}_TrussWallB", deckCenter + Vector3.up * 1.5f - s.forward * 1.9f, new Vector3(24.0f, 2.2f, 0.25f), rot, whiteStoneMat);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 legBase = s.position + s.right * (side * 11.4f);
                legBase.y = GetAbujaGroundHeight(legBase.x, legBase.z);
                float h = Mathf.Max(4f, deckCenter.y - legBase.y);
                CreateVisualCube(root, $"{prefix}_Pier_{side}", new Vector3(legBase.x, legBase.y + h * 0.5f, legBase.z), new Vector3(1.8f, h, 3.6f), rot, flyoverConcreteMat);
                Vector3 stairBase = s.position + s.right * (side * 13.8f) - s.forward * 6.5f;
                stairBase.y = GetAbujaGroundHeight(stairBase.x, stairBase.z) + h * 0.48f;
                CreateVisualCube(root, $"{prefix}_Stairs_{side}", stairBase, new Vector3(2.2f, 0.5f, 14.0f), rot * Quaternion.Euler(28f, 0f, 0f), flyoverConcreteMat);
            }
            CreateWorldSign(root, signText, deckCenter + Vector3.up * 1.5f - s.forward * 2.15f, new Vector2(18f, 1.8f), new Color(0.01f, 0.42f, 0.20f, 0.96f), Color.white, rot);
        }

        if (count > 20)
        {
            CreatePedestrianBridge("AirportPedBridge_Kukwaba", Mathf.RoundToInt(count * 0.08f), "NNAMDI AZIKIWE INT'L AIRPORT  ▲\nKUKWABA • GALADIMAWA • LUGBE");
            CreatePedestrianBridge("AirportPedBridge_Lugbe", Mathf.RoundToInt(count * 0.24f), "LUGBE FHA • AIRPORT ROAD EXPRESS\nTRADEMORE • VOICE OF NIGERIA  ▲");
            CreatePedestrianBridge("AirportPedBridge_Return", Mathf.RoundToInt(count * 0.78f), "ABUJA CITY GATE • CENTRAL AREA  ▲\nSTADIUM • WUSE II • MAITAMA");
        }

        // 2. Under-Bridge Street-Art Graffiti Murals at Kukwaba, Galadimawa & Bill Clinton Drive Interchange
        void AddFlyoverGraffiti(string tag, int i0, int i1, Material matA, Material matB)
        {
            SplineSample cr = FindFlyoverCrestInRange(i0, i1, Vector3.zero, Vector3.forward);
            Quaternion crRot = Quaternion.LookRotation(cr.forward, Vector3.up) * Quaternion.Euler(0f, 90f, 0f);
            Vector3 gL = cr.position + crRot * new Vector3(-20f, 0f, -12f);
            gL.y = GetAbujaGroundHeight(gL.x, gL.z) + 2.3f;
            CreateUnderBridgeGraffitiMural(root, $"{tag}_MuralL", gL, new Vector3(15f, 4.2f, 0.22f), crRot, matA);
            Vector3 gR = cr.position + crRot * new Vector3(20f, 0f, 12f);
            gR.y = GetAbujaGroundHeight(gR.x, gR.z) + 2.3f;
            CreateUnderBridgeGraffitiMural(root, $"{tag}_MuralR", gR, new Vector3(15f, 4.2f, 0.22f), crRot * Quaternion.Euler(0f, 180f, 0f), matB);
        }

        if (count > 20)
        {
            AddFlyoverGraffiti("KukwabaFlyover", 10, count / 7, graffitiTag1Mat, graffitiTag2Mat);
            AddFlyoverGraffiti("GaladimawaFlyover", count / 10, count / 4, graffitiTag3Mat, graffitiTag4Mat);
            AddFlyoverGraffiti("BillClintonInterchange", Mathf.RoundToInt(count * 0.43f), Mathf.RoundToInt(count * 0.55f), graffitiTag2Mat, graffitiTag1Mat);
        }

        // 3. Lugbe FHA Commercial Hub
        Quaternion rot;
        Vector3 lugbePos = ResolveLandmarkPos("LugbePlaza", new Vector3(-9000f, 0f, -6500f), 0f, -0.8f, out rot);
        CreateBuildingCube(root, "Lugbe_Plaza_Main", lugbePos + rot * new Vector3(0f, 9f, 0f), new Vector3(28f, 18f, 44f), rot, commercialFacadeMat);
        CreateBuildingCube(root, "Lugbe_Plaza_RoofSign", lugbePos + rot * new Vector3(0f, 19.5f, 0f), new Vector3(24f, 3f, 2f), rot, goldMat);
        CreateWorldSign(root, "LUGBE FHA COMMERCIAL HUB\nUMARU MUSA YAR'ADUA EXPRESSWAY", lugbePos + rot * new Vector3(0f, 15f, 23f), new Vector2(18f, 2.0f), new Color(0.01f, 0.40f, 0.22f, 0.96f), Color.white, rot);

        // 4. Trademore / Voice of Nigeria Broadcast Mast & Plaza
        Vector3 vonPos = ResolveLandmarkPos("TrademoreHub", new Vector3(-13500f, 0f, -8900f), 0f, -0.8f, out rot);
        CreateBuildingCube(root, "VoN_BroadcastHouse", vonPos + rot * new Vector3(0f, 8f, 0f), new Vector3(24f, 16f, 32f), rot, secretariatFacadeMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "VoN_RadioTower", vonPos + rot * new Vector3(18f, 40f, 0f), new Vector3(2.2f, 40f, 2.2f), Quaternion.identity, whiteStoneMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "VoN_TowerBeacon", vonPos + rot * new Vector3(18f, 82f, 0f), new Vector3(2.8f, 2.8f, 2.8f), Quaternion.identity, streetLampGlowMat, false);
        CreateWorldSign(root, "TRADEMORE • VOICE OF NIGERIA\nAIRPORT ROAD CORRIDOR", vonPos + rot * new Vector3(0f, 14f, -17f), new Vector2(16f, 1.8f), new Color(0.06f, 0.24f, 0.48f, 0.96f), Color.white, rot * Quaternion.Euler(0f, 180f, 0f));

        // 5. Centenary City Gateway Twin Towers
        Vector3 cenPos = ResolveLandmarkPos("CentenaryCity", new Vector3(-18500f, 0f, -9900f), 0f, -1.0f, out rot);
        CreateBuildingCube(root, "Centenary_Tower_A", cenPos + rot * new Vector3(-14f, 26f, 0f), new Vector3(16f, 52f, 16f), rot, cbnBlueGlassMat);
        CreateBuildingCube(root, "Centenary_Tower_B", cenPos + rot * new Vector3(14f, 30f, 0f), new Vector3(16f, 60f, 16f), rot, wtcGlassMat);
        CreateBuildingCube(root, "Centenary_Crown", cenPos + rot * new Vector3(0f, 44f, 0f), new Vector3(44f, 3.2f, 10f), rot, goldMat);
        CreateWorldSign(root, "CENTENARY CITY ABUJA\nSAUKA • AIRPORT GATEWAY", cenPos + rot * new Vector3(0f, 22f, 10f), new Vector2(16f, 2.0f), new Color(0.08f, 0.20f, 0.36f, 0.96f), new Color(1f, 0.88f, 0.28f), rot);

        // 6. Bill Clinton Drive / Airport Roundabout U-Turn Monument & Overhead Gateway Arch
        Vector3 arPos = ResolveLandmarkPos("AirportRoundabout", new Vector3(-23000f, 0f, -7700f), 0f, 0f, out rot);
        float arRoadY = GetRoadSurfaceY(arPos.x, arPos.z, 0f);
        Vector3 arMonument = new Vector3(arPos.x, arRoadY, arPos.z) + (rot * Vector3.right) * 34f;
        arMonument.y = GetAbujaGroundHeight(arMonument.x, arMonument.z);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "AirportRoundabout_Island", arMonument + Vector3.up * 0.6f, new Vector3(26f, 1.2f, 26f), Quaternion.identity, medianMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "AirportRoundabout_Plinth", arMonument + Vector3.up * 3.5f, new Vector3(10f, 3.2f, 10f), Quaternion.identity, whiteStoneMat, true);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "AirportRoundabout_Globe", arMonument + Vector3.up * 12.5f, new Vector3(9.5f, 9.5f, 9.5f), Quaternion.identity, goldMat, false);
        CreateFlagpole(root, arMonument + new Vector3(-12f, 0f, 0f));
        CreateFlagpole(root, arMonument + new Vector3(12f, 0f, 0f));

        Vector3 archCenter = new Vector3(arPos.x, arRoadY, arPos.z);
        CreateVisualCube(root, "City Gate_AirportArch_PillarL", archCenter - (rot * Vector3.right) * 10.5f + Vector3.up * 7.5f, new Vector3(2.2f, 15.0f, 2.2f), rot, whiteStoneMat);
        CreateVisualCube(root, "City Gate_AirportArch_PillarR", archCenter + (rot * Vector3.right) * 10.5f + Vector3.up * 7.5f, new Vector3(2.2f, 15.0f, 2.2f), rot, whiteStoneMat);
        CreateVisualCube(root, "City Gate_AirportArch_Beam", archCenter + Vector3.up * 15.0f, new Vector3(24.0f, 2.6f, 3.0f), rot, goldMat);
        CreateWorldSign(root, "★ NNAMDI AZIKIWE INT'L AIRPORT ★\nBILL CLINTON DRIVE • U-TURN TO CITY GATE", archCenter + Vector3.up * 15.2f - (rot * Vector3.forward) * 1.7f, new Vector2(20f, 2.2f), new Color(0.01f, 0.36f, 0.18f, 0.98f), new Color(1f, 0.90f, 0.30f), rot);

        // 7. Distant Nnamdi Azikiwe International Airport Control Tower, Terminal Roof & Airliner
        Vector3 atPos = ResolveLandmarkPos("AirportTower", new Vector3(-21800f, 0f, -4500f), 0f, 0f, out rot);
        CreateBuildingCube(root, "Airport_TerminalHall", atPos + new Vector3(0f, 14f, 0f), new Vector3(160f, 28f, 70f), Quaternion.identity, officeGlassMat);
        CreateBuildingCube(root, "Airport_TerminalRoof", atPos + new Vector3(0f, 29f, 0f), new Vector3(180f, 3.5f, 84f), Quaternion.identity, whiteStoneMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Airport_ATCTowerShaft", atPos + new Vector3(95f, 38f, -20f), new Vector3(8f, 38f, 8f), Quaternion.identity, whiteStoneMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "Airport_ATCCab", atPos + new Vector3(95f, 76f, -20f), new Vector3(16f, 7f, 16f), Quaternion.identity, cbnBlueGlassMat, false);
        CreateBuildingCube(root, "Airport_ATCRoof", atPos + new Vector3(95f, 84f, -20f), new Vector3(19f, 2.2f, 19f), Quaternion.identity, goldMat);

        // Elevated sleek multi-part airliner banking gently on final approach over Airport Roundabout
        Vector3 planePos = new Vector3(arPos.x + 280f, arRoadY + 135f, arPos.z + 620f);
        Quaternion planeRot = Quaternion.Euler(-4f, -135f, 8f);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "ApproachAirliner_Fuselage", planePos, new Vector3(5.6f, 22f, 5.6f), planeRot * Quaternion.Euler(90f, 0f, 0f), whiteStoneMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "ApproachAirliner_Nose", planePos + planeRot * new Vector3(0f, 0f, 21f), new Vector3(5.4f, 5.0f, 10f), planeRot, whiteStoneMat, false);
        CreateVisualCube(root, "ApproachAirliner_WingsL", planePos + planeRot * new Vector3(-13f, -1.0f, -3f), new Vector3(26f, 0.85f, 7.2f), planeRot * Quaternion.Euler(0f, 22f, 3f), whiteStoneMat);
        CreateVisualCube(root, "ApproachAirliner_WingsR", planePos + planeRot * new Vector3(13f, -1.0f, -3f), new Vector3(26f, 0.85f, 7.2f), planeRot * Quaternion.Euler(0f, -22f, -3f), whiteStoneMat);
        CreateVisualCube(root, "ApproachAirliner_TailPlane", planePos + planeRot * new Vector3(0f, 0.6f, -19f), new Vector3(16f, 0.6f, 4.2f), planeRot, whiteStoneMat);
        CreateVisualCube(root, "ApproachAirliner_TailFin", planePos + planeRot * new Vector3(0f, 5.2f, -19f), new Vector3(0.95f, 9.8f, 6.8f), planeRot * Quaternion.Euler(-18f, 0f, 0f), medianMat);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "ApproachAirliner_EngineL", planePos + planeRot * new Vector3(-9.5f, -2.6f, -0.5f), new Vector3(2.4f, 3.6f, 2.4f), planeRot * Quaternion.Euler(90f, 0f, 0f), barrierMat, false);
        CreatePrimitiveShape(root, PrimitiveType.Cylinder, "ApproachAirliner_EngineR", planePos + planeRot * new Vector3(9.5f, -2.6f, -0.5f), new Vector3(2.4f, 3.6f, 2.4f), planeRot * Quaternion.Euler(90f, 0f, 0f), barrierMat, false);
        Material navRed = CreateEmissiveMaterial("Runtime_PlaneNavRed", Color.red, new Color(4f, 0.2f, 0.2f));
        Material navGreen = CreateEmissiveMaterial("Runtime_PlaneNavGreen", Color.green, new Color(0.2f, 4f, 0.4f));
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "ApproachAirliner_NavL", planePos + planeRot * new Vector3(-25f, -0.4f, -8f), Vector3.one * 1.4f, Quaternion.identity, navRed, false);
        CreatePrimitiveShape(root, PrimitiveType.Sphere, "ApproachAirliner_NavR", planePos + planeRot * new Vector3(25f, -0.4f, -8f), Vector3.one * 1.4f, Quaternion.identity, navGreen, false);
    }

    static void BuildSpectatorCrowds(GameObject root)
    {
        Vector3 startBase = RaceBootstrap.GrandLoopStartPos;
        Vector3 fwd = RaceBootstrap.GrandLoopStartRot * Vector3.forward;
        Vector3 right = RaceBootstrap.GrandLoopStartRot * Vector3.right;
        CreateSpectatorCrowd(root, startBase - right * 14.0f + fwd * 22f, 14, 2f, 22f, new Color(0.01f, 0.65f, 0.28f));
        CreateSpectatorCrowd(root, startBase + right * 14.0f + fwd * 22f, 14, 2f, 22f, Color.white);

        Quaternion r;
        if (IsAirportCorridorMode)
        {
            Vector3 lp = ResolveLandmarkPos("LugbePlaza", new Vector3(-9000f, 0f, -6500f), 0f, 0f, out r);
            CreateSpectatorCrowd(root, lp + r * new Vector3(-16f, 0f, 0f), 10, 4f, 18f, new Color(0.95f, 0.8f, 0.1f));
            Vector3 ar = ResolveLandmarkPos("AirportRoundabout", new Vector3(-23000f, 0f, -7700f), 0f, 0f, out r);
            CreateSpectatorCrowd(root, ar + r * new Vector3(16f, 0f, 0f), 12, 4f, 20f, new Color(0.15f, 0.85f, 0.55f));
            return;
        }
        Vector3 sb = ResolveLandmarkPos("Silverbird", new Vector3(-68f, 0f, 420f), 0f, 0f, out r);
        CreateSpectatorCrowd(root, sb + r * new Vector3(-16f, 0f, 0f), 10, 4f, 18f, new Color(0.95f, 0.8f, 0.1f));
        Vector3 bx = ResolveLandmarkPos("Banex", new Vector3(-400f, 0f, 1420f), 0f, 0f, out r);
        CreateSpectatorCrowd(root, bx + r * new Vector3(-16f, 0f, 0f), 10, 4f, 18f, new Color(0.1f, 0.6f, 0.95f));
        Vector3 jm = ResolveLandmarkPos("JabiLakeMall", new Vector3(-1180f, 0f, 1250f), 0f, 0f, out r);
        CreateSpectatorCrowd(root, jm + r * new Vector3(-16f, 0f, 0f), 12, 4f, 20f, new Color(0.15f, 0.85f, 0.55f));
    }

    // ==============================================================================
    // HELPER CREATION METHODS
    // ==============================================================================

    public static GameObject CreatePrimitiveShape(
        GameObject root,
        PrimitiveType type,
        string name,
        Vector3 position,
        Vector3 scale,
        Quaternion rotation,
        Material material,
        bool solidCollider
    )
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(root.transform);
        go.transform.position = position;
        go.transform.rotation = rotation;
        go.transform.localScale = scale;

        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.material = material;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (solidCollider)
            {
                col.material = buildingPhysicsMat != null ? buildingPhysicsMat : roadPhysicsMat;
            }
            else
            {
                col.enabled = false;
                Object.Destroy(col);
            }
        }

        return go;
    }

    static GameObject CreateSolidCube(GameObject root, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
    {
        return CreatePrimitiveShape(root, PrimitiveType.Cube, name, position, scale, rotation, material, true);
    }

    static GameObject CreateSolidCube(GameObject root, string name, Vector3 position, Vector3 scale, Material material)
    {
        return CreatePrimitiveShape(root, PrimitiveType.Cube, name, position, scale, Quaternion.identity, material, true);
    }

    static GameObject CreateBuildingCube(GameObject root, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
    {
        if (cachedGrandLoopSpline != null && IsTooCloseToAnyRoad(position, IsAirportCorridorMode ? 12.5f : 15.5f) &&
            !name.StartsWith("Mosque Gate") && !name.StartsWith("City Gate"))
        {
            Debug.LogWarning($"RaceWorldBuilder: Skipped road-overlapping building '{name}' at {position}");
            return null;
        }
        return CreatePrimitiveShape(root, PrimitiveType.Cube, name, position, scale, rotation, material, true);
    }

    static GameObject CreateBuildingCube(GameObject root, string name, Vector3 position, Vector3 scale, Material material)
    {
        return CreateBuildingCube(root, name, position, scale, Quaternion.identity, material);
    }

    static GameObject CreateVisualCube(GameObject root, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
    {
        return CreatePrimitiveShape(root, PrimitiveType.Cube, name, position, scale, rotation, material, false);
    }

    static GameObject CreateVisualCube(GameObject root, string name, Vector3 position, Vector3 scale, Material material)
    {
        return CreatePrimitiveShape(root, PrimitiveType.Cube, name, position, scale, Quaternion.identity, material, false);
    }

    static void CreateHighwayStreetLight(GameObject root, float xPos, float zPos, bool faceRight)
    {
        CreateHighwayStreetLightOriented(root, new Vector3(xPos, 0f, zPos), Quaternion.identity, faceRight);
    }

    static void CreateHighwayStreetLightOriented(GameObject root, Vector3 basePos, Quaternion roadRot, bool isLeftSide)
    {
        Vector3 right = roadRot * Vector3.right;
        float armDir = isLeftSide ? 1f : -1f;
        CreateVisualCube(root, "Light Mast", basePos + new Vector3(0f, 4.0f, 0f), new Vector3(0.24f, 8.0f, 0.24f), roadRot, barrierMat);
        CreateVisualCube(root, "Light Arm", basePos + new Vector3(0f, 7.85f, 0f) + right * (armDir * 1.25f), new Vector3(2.5f, 0.16f, 0.16f), roadRot, barrierMat);
        Vector3 lampHeadPos = basePos + new Vector3(0f, 7.68f, 0f) + right * (armDir * 2.25f);
        CreateVisualCube(root, "LED Lamp Head", lampHeadPos, new Vector3(0.95f, 0.18f, 0.50f), roadRot, streetLampGlowMat != null ? streetLampGlowMat : goldMat);
        AbujaAtmosphereManager.Instance?.RegisterStreetlightPosition(lampHeadPos);
    }

    static void CreateMedianDualStreetLight(GameObject root, Vector3 basePos, Quaternion roadRot)
    {
        Vector3 right = roadRot * Vector3.right;
        CreateVisualCube(root, "Median Light Mast", basePos + new Vector3(0f, 4.1f, 0f), new Vector3(0.24f, 8.2f, 0.24f), roadRot, barrierMat);
        CreateVisualCube(root, "Median Dual Arm", basePos + new Vector3(0f, 8.0f, 0f), new Vector3(3.8f, 0.16f, 0.18f), roadRot, barrierMat);
        Material lampMat = streetLampGlowMat != null ? streetLampGlowMat : goldMat;
        Vector3 lampL = basePos + new Vector3(0f, 7.85f, 0f) - right * 1.65f;
        Vector3 lampR = basePos + new Vector3(0f, 7.85f, 0f) + right * 1.65f;
        CreateVisualCube(root, "Median LED Lamp L", lampL, new Vector3(0.85f, 0.16f, 0.45f), roadRot, lampMat);
        CreateVisualCube(root, "Median LED Lamp R", lampR, new Vector3(0.85f, 0.16f, 0.45f), roadRot, lampMat);
        AbujaAtmosphereManager.Instance?.RegisterStreetlightPosition(basePos + new Vector3(0f, 7.85f, 0f));
    }

    static void CreateAbujaBusShelter(GameObject root, Vector3 basePos, Quaternion roadRot, bool isLeftSide)
    {
        Quaternion facingRot = isLeftSide ? (roadRot * Quaternion.Euler(0f, 90f, 0f)) : (roadRot * Quaternion.Euler(0f, -90f, 0f));
        CreateVisualCube(root, "FCT Bus Shelter Canopy", basePos + new Vector3(0f, 3.1f, 0f), new Vector3(7.5f, 0.28f, 2.8f), facingRot, medianMat);
        CreateVisualCube(root, "FCT Bus Shelter Glass Back", basePos + facingRot * new Vector3(0f, 1.55f, -1.2f), new Vector3(7.0f, 2.9f, 0.12f), facingRot, officeGlassMat);
        CreateVisualCube(root, "FCT Bus Shelter Post L", basePos + facingRot * new Vector3(-3.3f, 1.55f, -1.1f), new Vector3(0.18f, 3.1f, 0.18f), facingRot, whiteStoneMat);
        CreateVisualCube(root, "FCT Bus Shelter Post R", basePos + facingRot * new Vector3(3.3f, 1.55f, -1.1f), new Vector3(0.18f, 3.1f, 0.18f), facingRot, whiteStoneMat);
        CreateVisualCube(root, "FCT Bus Shelter Bench", basePos + facingRot * new Vector3(0f, 0.55f, -0.6f), new Vector3(5.2f, 0.18f, 0.65f), facingRot, goldMat);
        CreateWorldSign(root, "FCT MASS TRANSIT\nABUJA BUS STOP", basePos + facingRot * new Vector3(0f, 3.65f, 0.1f), new Vector2(5.2f, 0.85f), new Color(0.01f, 0.44f, 0.20f, 0.96f), Color.white, facingRot);
    }

    static void CreateTrafficSignalGantry(GameObject root, Vector3 basePos, Quaternion roadRot)
    {
        Vector3 right = roadRot * Vector3.right;
        CreateVisualCube(root, "Signal Gantry Post L", basePos - right * 11.8f + new Vector3(0f, 3.8f, 0f), new Vector3(0.45f, 7.6f, 0.45f), roadRot, barrierMat);
        CreateVisualCube(root, "Signal Gantry Post R", basePos + right * 11.8f + new Vector3(0f, 3.8f, 0f), new Vector3(0.45f, 7.6f, 0.45f), roadRot, barrierMat);
        CreateVisualCube(root, "Signal Gantry Beam", basePos + new Vector3(0f, 7.45f, 0f), new Vector3(24.0f, 0.55f, 0.45f), roadRot, barrierMat);

        Material greenHeadMat = CreateEmissiveMaterial("Runtime_SignalGreen", new Color(0.05f, 1f, 0.35f), new Color(0.2f, 2.8f, 0.8f));
        float[] headOffsets = { -6.0f, -2.5f, 2.5f, 6.0f };
        for (int i = 0; i < headOffsets.Length; i++)
        {
            Vector3 hPos = basePos + right * headOffsets[i] + new Vector3(0f, 6.85f, 0f);
            CreateVisualCube(root, $"TrafficSignalBox_{i}", hPos, new Vector3(0.42f, 0.95f, 0.35f), roadRot, barrierMat);
            CreateVisualCube(root, $"TrafficSignalGreen_{i}", hPos - (roadRot * Vector3.forward) * 0.2f - new Vector3(0f, 0.22f, 0f), new Vector3(0.24f, 0.24f, 0.08f), roadRot, greenHeadMat);
        }
    }

    static void CreatePalmTree(GameObject root, Vector3 pos)
    {
        CreateVisualCube(root, "Palm Trunk", pos + new Vector3(0f, 2.2f, 0f), new Vector3(0.35f, 4.4f, 0.35f), rockMat);
        CreateVisualCube(root, "Palm Crown", pos + new Vector3(0f, 4.4f, 0f), new Vector3(2.5f, 0.8f, 2.5f), medianMat);
        CreateVisualCube(root, "Palm Leaves Top", pos + new Vector3(0f, 4.9f, 0f), new Vector3(1.8f, 0.5f, 1.8f), medianMat);
    }

    static void CreateFlagpole(GameObject root, Vector3 pos)
    {
        CreateVisualCube(root, "Flagpole Mast", pos + new Vector3(0f, 4.5f, 0f), new Vector3(0.18f, 9f, 0.18f), whiteStoneMat);
        CreateVisualCube(root, "Flag Green-White-Green", pos + new Vector3(0.9f, 7.8f, 0f), new Vector3(1.8f, 1.2f, 0.05f), nigerianFlagMat);
    }

    static void CreateSpectatorCrowd(GameObject root, Vector3 center, int count, float spreadX, float spreadZ, Color shirtColor)
    {
        Material shirtMat = CreateMaterial("SpectatorShirt_" + shirtColor.GetHashCode(), shirtColor, 0.2f, 0.05f);
        Material jeansMat = CreateMaterial("SpectatorJeans", new Color(0.12f, 0.18f, 0.32f), 0.2f, 0.05f);
        Material skinMat = CreateMaterial("SpectatorSkin", new Color(0.42f, 0.26f, 0.16f), 0.2f, 0.05f);

        for (int i = 0; i < count; i++)
        {
            float offsetX = (Random.value - 0.5f) * spreadX;
            float offsetZ = (Random.value - 0.5f) * spreadZ;
            Vector3 pos = center + new Vector3(offsetX, 0f, offsetZ);
            if (cachedGrandLoopSpline != null && IsTooCloseToAnyRoad(pos, 12.5f))
                continue;
            pos.y = GetAbujaGroundHeight(pos.x, pos.z) + 0.05f;

            GameObject spec = new GameObject("Spectator_" + i);
            spec.transform.SetParent(root.transform, false);
            spec.transform.position = pos;

            CreateVisualCube(spec, "Legs", new Vector3(0f, 0.45f, 0f), new Vector3(0.28f, 0.85f, 0.22f), jeansMat);
            CreateVisualCube(spec, "Torso", new Vector3(0f, 1.15f, 0f), new Vector3(0.38f, 0.60f, 0.26f), shirtMat);
            CreatePrimitiveShape(spec, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.62f, 0f), new Vector3(0.24f, 0.24f, 0.24f), Quaternion.identity, skinMat, false);
            CreateVisualCube(spec, "ArmL", new Vector3(-0.25f, 1.35f, 0f), new Vector3(0.10f, 0.45f, 0.10f), Quaternion.Euler(0f, 0f, 25f), shirtMat);
            CreateVisualCube(spec, "ArmR", new Vector3(0.25f, 1.35f, 0f), new Vector3(0.10f, 0.45f, 0.10f), Quaternion.Euler(0f, 0f, -25f), shirtMat);
        }
    }

    static void CreateWorldSign(GameObject root, string label, Vector3 worldPos, Vector2 worldSize, Color bgColor, Color textColor, Quaternion rotation = default)
    {
        GameObject signObj = new GameObject($"WorldSign_{label.Substring(0, Mathf.Min(12, label.Length))}");
        signObj.transform.SetParent(root.transform);
        signObj.transform.position = worldPos;
        signObj.transform.rotation = (rotation == default) ? Quaternion.identity : rotation;

        Canvas canvas = signObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform rt = signObj.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(worldSize.x * 100f, worldSize.y * 100f);
        rt.localScale = new Vector3(0.01f, 0.01f, 0.01f);

        GameObject bgObj = new GameObject("SignBG");
        bgObj.transform.SetParent(signObj.transform, false);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = bgColor;
        RectTransform bgRt = bgImg.rectTransform;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        GameObject txtObj = new GameObject("SignText");
        txtObj.transform.SetParent(signObj.transform, false);
        Text uiText = txtObj.AddComponent<Text>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        uiText.font = font;
        uiText.text = label;
        uiText.fontSize = 46;
        uiText.fontStyle = FontStyle.Bold;
        uiText.alignment = TextAnchor.MiddleCenter;
        uiText.color = textColor;
        uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
        uiText.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform txtRt = uiText.rectTransform;
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(12f, 6f);
        txtRt.offsetMax = new Vector2(-12f, -6f);
    }

    // ==============================================================================
    // PROCEDURAL MATERIAL GENERATION
    // ==============================================================================

    static Material CreateMaterial(string name, Color color, float smoothness = 0.2f, float metallic = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        return material;
    }

    static Material CreateEmissiveMaterial(string name, Color baseColor, Color emissionColor)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = baseColor };
        material.EnableKeyword("_EMISSION");
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", emissionColor);
        return material;
    }

    static Texture2D BuildTileableNormalMap(float[] heightField, int size, float strength)
    {
        Color32[] nPixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;

                float tl = heightField[ym * size + xm];
                float tc = heightField[ym * size + x];
                float tr = heightField[ym * size + xp];
                float ml = heightField[y * size + xm];
                float mr = heightField[y * size + xp];
                float bl = heightField[yp * size + xm];
                float bc = heightField[yp * size + x];
                float br = heightField[yp * size + xp];

                float dX = (tr + 2f * mr + br) - (tl + 2f * ml + bl);
                float dY = (bl + 2f * bc + br) - (tl + 2f * tc + tr);
                Vector3 n = new Vector3(-dX * strength, -dY * strength, 1.0f).normalized;
                byte r = (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255);
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255);
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255);
                nPixels[y * size + x] = new Color32(r, g, b, 255);
            }
        }
        Texture2D normTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        normTex.SetPixels32(nPixels);
        normTex.Apply(true, false);
        normTex.wrapMode = TextureWrapMode.Repeat;
        normTex.filterMode = FilterMode.Trilinear;
        normTex.anisoLevel = 8;
        return normTex;
    }

    public static Material CreateAsphaltMaterial(bool includeRoadMarkings)
    {
        Shader wetShader = Shader.Find("Abuja/WetAsphalt");
        Material material;
        if (wetShader != null && wetShader.isSupported)
        {
            material = new Material(wetShader) { name = includeRoadMarkings ? "Runtime_AsphaltMarked" : "Runtime_AsphaltPlain" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.55f);
            if (material.HasProperty("_RoadWetness")) material.SetFloat("_RoadWetness", 0.78f);
            if (material.HasProperty("_ReflectionStrength")) material.SetFloat("_ReflectionStrength", 0.72f);
            if (material.HasProperty("_ReflectionDistortion")) material.SetFloat("_ReflectionDistortion", 0.028f);
        }
        else
        {
            material = CreateMaterial(includeRoadMarkings ? "Runtime_AsphaltMarked" : "Runtime_AsphaltPlain", Color.white, 0.55f, 0.04f);
        }
        int size = Application.isMobilePlatform ? 256 : 512;
        float texScale = 1024f / size;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D metGlossTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        Color32[] pixels = new Color32[size * size];
        Color32[] metGloss = new Color32[size * size];
        float[] heightField = new float[size * size];

        Color yellowPaint = new Color(1.0f, 0.84f, 0.12f, 1f);
        Color whitePaint = new Color(0.97f, 0.97f, 0.96f, 1f);

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float fineGrain = Random.Range(0.92f, 1.06f);
                float stoneSpecks = Mathf.PerlinNoise(x * 0.45f * texScale, y * 0.45f * texScale) * 0.07f;
                float broadWear = Mathf.PerlinNoise(x * 0.04f * texScale, y * 0.04f * texScale) * 0.04f;

                float tireTrack1 = 1f - Mathf.Clamp01(1f - Mathf.Abs(u - 0.16f) * 12f) * 0.10f;
                float tireTrack2 = 1f - Mathf.Clamp01(1f - Mathf.Abs(u - 0.37f) * 12f) * 0.10f;
                float tireTrack3 = 1f - Mathf.Clamp01(1f - Mathf.Abs(u - 0.63f) * 12f) * 0.10f;
                float tireTrack4 = 1f - Mathf.Clamp01(1f - Mathf.Abs(u - 0.84f) * 12f) * 0.10f;
                float groove = Mathf.Min(Mathf.Min(tireTrack1, tireTrack2), Mathf.Min(tireTrack3, tireTrack4));

                // Clean dark-charcoal Abuja expressway tarmac (cool-neutral tint, NO brownish puddle sheen!)
                float crack = Mathf.Clamp01(1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.055f * texScale + 4.3f, y * 0.055f * texScale + 1.7f) - 0.5f) * 32f);
                float brightness = Mathf.Clamp((0.075f + stoneSpecks * 0.65f + broadWear * 0.60f - crack * 0.025f) * fineGrain * groove, 0.050f, 0.145f);
                Color pixelColor = new Color(brightness * 0.97f, brightness * 0.99f, brightness * 1.04f, 1f);
                byte smoothByte = (byte)(groove < 0.94f ? 115 : 58);
                heightField[y * size + x] = stoneSpecks * 1.8f + (fineGrain - 0.99f) * 0.6f + (groove - 1.0f) * 0.6f - crack * 1.25f;

                if (includeRoadMarkings)
                {
                    if (IsAirportCorridorMode)
                    {
                        // Authentic Abuja Airport Road one-way 4-lane expressway markings:
                        // solid yellow inner median edge, 3 dashed white lane dividers, solid white outer shoulder line.
                        float innerYellow = 1f - Mathf.Clamp01((Mathf.Abs(u - 0.040f) - 0.0065f) / 0.0025f);
                        float outerWhite = 1f - Mathf.Clamp01((Mathf.Abs(u - 0.960f) - 0.0065f) / 0.0025f);
                        float d1 = 1f - Mathf.Clamp01((Mathf.Abs(u - 0.280f) - 0.0055f) / 0.0025f);
                        float d2 = 1f - Mathf.Clamp01((Mathf.Abs(u - 0.520f) - 0.0055f) / 0.0025f);
                        float d3 = 1f - Mathf.Clamp01((Mathf.Abs(u - 0.760f) - 0.0055f) / 0.0025f);
                        float dashV = (v >= 0.16f && v <= 0.64f) ? 1f : 0f;
                        float dashMask = Mathf.Max(d1, Mathf.Max(d2, d3)) * dashV;

                        if (innerYellow > 0f)
                        {
                            pixelColor = Color.Lerp(pixelColor, yellowPaint * fineGrain, innerYellow * 0.96f);
                            smoothByte = 150;
                        }
                        else if (dashMask > 0f)
                        {
                            pixelColor = Color.Lerp(pixelColor, whitePaint * fineGrain, dashMask * 0.94f);
                            smoothByte = 150;
                        }
                        else if (outerWhite > 0f)
                        {
                            pixelColor = Color.Lerp(pixelColor, whitePaint * fineGrain, outerWhite * 0.96f);
                            smoothByte = 150;
                        }
                    }
                    else
                    {
                        // Central dual-carriageway divider concrete band + flanking Abuja amber-yellow lines
                        if (u >= 0.482f && u <= 0.518f)
                        {
                            pixelColor = new Color(0.20f, 0.21f, 0.23f, 1f) * fineGrain;
                        }

                        float distYellow1 = Mathf.Abs(u - 0.476f);
                        float distYellow2 = Mathf.Abs(u - 0.524f);
                        float yellowMask1 = 1f - Mathf.Clamp01((distYellow1 - 0.0055f) / 0.0025f);
                        float yellowMask2 = 1f - Mathf.Clamp01((distYellow2 - 0.0055f) / 0.0025f);
                        float yellowMask = Mathf.Max(yellowMask1, yellowMask2);

                        // Four-lane dashed white dividers
                        float distDot1 = Mathf.Abs(u - 0.250f);
                        float distDot2 = Mathf.Abs(u - 0.750f);
                        float dotMaskU = Mathf.Max(1f - Mathf.Clamp01((distDot1 - 0.0065f) / 0.0025f), 1f - Mathf.Clamp01((distDot2 - 0.0065f) / 0.0025f));
                        float dotMaskV = (v >= 0.18f && v <= 0.68f) ? 1f : 0f;
                        float dotMask = dotMaskU * dotMaskV;

                        // Crisp outer shoulder lines
                        float distEdge1 = Mathf.Abs(u - 0.035f);
                        float distEdge2 = Mathf.Abs(u - 0.965f);
                        float edgeMask = Mathf.Max(1f - Mathf.Clamp01((distEdge1 - 0.0075f) / 0.0025f), 1f - Mathf.Clamp01((distEdge2 - 0.0075f) / 0.0025f));

                        if (yellowMask > 0f)
                        {
                            pixelColor = Color.Lerp(pixelColor, yellowPaint * fineGrain, yellowMask * 0.96f);
                            smoothByte = 145;
                        }
                        else if (dotMask > 0f)
                        {
                            pixelColor = Color.Lerp(pixelColor, whitePaint * fineGrain, dotMask * 0.96f);
                            smoothByte = 145;
                        }
                        else if (edgeMask > 0f)
                        {
                            pixelColor = Color.Lerp(pixelColor, whitePaint * fineGrain, edgeMask * 0.96f);
                            smoothByte = 145;
                        }
                    }
                }

                pixels[y * size + x] = pixelColor;
                metGloss[y * size + x] = new Color32(14, 14, 14, smoothByte);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(true, false);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Trilinear;
        texture.anisoLevel = 16;
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);

        Texture2D normalTex = BuildTileableNormalMap(heightField, size, 0.9f);
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normalTex);
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.65f);
        material.EnableKeyword("_NORMALMAP");

        metGlossTex.SetPixels32(metGloss);
        metGlossTex.Apply(true, false);
        metGlossTex.wrapMode = TextureWrapMode.Repeat;
        metGlossTex.filterMode = FilterMode.Trilinear;
        metGlossTex.anisoLevel = 8;
        if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", metGlossTex);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.55f);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        return material;
    }

    static Material CreateStripedMaterial(string name, Color colA, Color colB, int stripes)
    {
        Material material = CreateMaterial(name, Color.white, 0.35f, 0f);
        int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        float[] h = new float[size * size];
        int stripeWidth = size / stripes;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isA = ((x / stripeWidth) % 2) == 0;
                float edge = Mathf.Abs((x % stripeWidth) - stripeWidth * 0.5f) / (stripeWidth * 0.5f);
                float grit = Mathf.PerlinNoise(x * 0.18f, y * 0.18f);
                texture.SetPixel(x, y, (isA ? colA : colB) * (0.90f + grit * 0.16f));
                h[y * size + x] = (edge > 0.88f ? 0.2f : 0.72f) + grit * 0.22f;
            }
        }
        texture.Apply(true, false);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Trilinear;
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        material.mainTextureScale = new Vector2(1f, 6f);
        Texture2D norm = BuildTileableNormalMap(h, size, 0.85f);
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", norm);
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.55f);
        material.EnableKeyword("_NORMALMAP");
        return material;
    }

    static Material CreateChevronMaterial()
    {
        Material material = CreateMaterial("Runtime_BarrierChevron", Color.white, 0.3f, 0f);
        int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color green = new Color(0.01f, 0.52f, 0.22f);
        Color white = Color.white;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int period = size / 4;
                int localX = x % period;
                int arrow = Mathf.Abs(y - size / 2) / 2;
                bool isChevron = Mathf.Abs(localX - arrow) < 8;
                texture.SetPixel(x, y, isChevron ? white : green);
            }
        }
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Bilinear;
        material.mainTexture = texture;
        material.mainTextureScale = new Vector2(4f, 1f);
        return material;
    }

    static Material CreateNigerianFlagMaterial()
    {
        Shader sssShader = Shader.Find("Abuja/FoliageTranslucency");
        Material material;
        if (sssShader != null && sssShader.isSupported)
        {
            material = new Material(sssShader) { name = "Runtime_NigerianFlag" };
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Cutoff", 0.1f);
            material.SetColor("_TranslucencyColor", new Color(0.42f, 0.88f, 0.54f));
            material.SetFloat("_SSSIntensity", 0.95f);
            material.SetFloat("_WindStrength", 0.14f);
            material.SetFloat("_WindSpeed", 2.4f);
        }
        else
        {
            material = CreateMaterial("Runtime_NigerianFlag", Color.white, 0.1f, 0f);
        }
        int size = 96;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color green = new Color(0.0f, 0.53f, 0.32f);
        Color white = Color.white;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isMiddle = x >= size / 3 && x < (size * 2) / 3;
                texture.SetPixel(x, y, isMiddle ? white : green);
            }
        }
        texture.Apply();
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        return material;
    }

    static Material CreateCheckeredMaterial()
    {
        Material material = CreateMaterial("Runtime_Checkered", Color.white, 0.4f, 0f);
        int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool black = ((x / 8) % 2) == ((y / 8) % 2);
                texture.SetPixel(x, y, black ? Color.black : Color.white);
            }
        }
        texture.Apply();
        texture.wrapMode = TextureWrapMode.Repeat;
        material.mainTexture = texture;
        material.mainTextureScale = new Vector2(8f, 1f);
        return material;
    }

    static Material CreateBillboardMaterial(Color bg, Color accent, string title)
    {
        Material material = CreateMaterial($"Runtime_Billboard_{title}", Color.white, 0.5f, 0.1f);
        int width = 256;
        int height = 128;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (x < 6 || x > width - 7 || y < 6 || y > height - 7) texture.SetPixel(x, y, accent);
                else if (((x + y * 2) % 40) < 6) texture.SetPixel(x, y, Color.Lerp(bg, accent, 0.35f));
                else texture.SetPixel(x, y, bg);
            }
        }
        texture.Apply();
        material.mainTexture = texture;
        return material;
    }

    static Material CreateJabiWaterMaterial()
    {
        Shader waterShader = Shader.Find("Abuja/WaterCaustics");
        if (waterShader != null && waterShader.isSupported)
        {
            Material mat = new Material(waterShader) { name = "Runtime_Water" };
            mat.SetColor("_ShallowColor", new Color(0.106f, 0.498f, 0.549f, 0.72f)); // #1B7F8C Abuja shallow turquoise
            mat.SetColor("_DeepColor", new Color(0.031f, 0.196f, 0.329f, 0.94f));    // #083254 deep lake blue
            mat.SetColor("_CausticsColor", new Color(0.72f, 0.96f, 1.0f, 1f));
            mat.SetFloat("_WaveScale", 0.085f);
            mat.SetFloat("_WaveSpeed", 0.55f);
            mat.SetFloat("_CausticsScale", 0.22f);
            mat.SetFloat("_CausticsStrength", 1.05f);
            mat.SetFloat("_DepthFade", 7.5f);
            mat.SetFloat("_FoamDistance", 1.15f);
            mat.SetFloat("_ReflectionDistortion", 0.045f);
            return mat;
        }
        Material fallback = CreateEmissiveMaterial("Runtime_Water", new Color(0.05f, 0.34f, 0.58f, 0.96f), new Color(0.05f, 0.38f, 0.68f) * 0.85f);
        if (fallback.HasProperty("_Smoothness")) fallback.SetFloat("_Smoothness", 0.95f);
        if (fallback.HasProperty("_Metallic")) fallback.SetFloat("_Metallic", 0.25f);
        return fallback;
    }

    public static Material CreateLateriteShoulderMaterial()
    {
        Material mat = CreateMaterial("Runtime_LateriteShoulder", Color.white, 0.12f, 0.0f);
        const int size = 256;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color32[] pixels = new Color32[size * size];
        float[] h = new float[size * size];
        Color richRed = new Color(0.54f, 0.23f, 0.13f, 1f);
        Color dryOchre = new Color(0.68f, 0.36f, 0.21f, 1f);
        for (int y = 0; y < size; y++)
        {
            float fy = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float fx = (float)x / size;
                float n1 = Mathf.PerlinNoise(fx * 8f + 1.3f, fy * 8f + 5.7f);
                float n2 = Mathf.PerlinNoise(fx * 28f + 9.2f, fy * 28f + 2.4f);
                float pebble = Mathf.PerlinNoise(fx * 72f + 3.8f, fy * 72f + 11.1f);
                Color c = Color.Lerp(richRed, dryOchre, n1 * 0.65f + n2 * 0.35f);
                if (pebble > 0.72f) c *= 0.72f;
                else c *= (0.86f + pebble * 0.24f);
                pixels[y * size + x] = c;
                h[y * size + x] = n1 * 0.35f + n2 * 0.35f + (pebble > 0.72f ? 0.95f : pebble * 0.30f);
            }
        }
        albedo.SetPixels32(pixels);
        albedo.Apply(true, false);
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;
        Texture2D norm = BuildTileableNormalMap(h, size, 1.35f);
        mat.mainTexture = albedo;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", norm);
        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.78f);
        mat.EnableKeyword("_NORMALMAP");
        return mat;
    }

    static Material CreateFlyoverConcreteMaterial()
    {
        Material mat = CreateMaterial("Runtime_FlyoverConcrete", Color.white, 0.24f, 0.04f);
        const int size = 256;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color32[] pixels = new Color32[size * size];
        float[] h = new float[size * size];
        Color baseCol = new Color(0.66f, 0.67f, 0.69f, 1f);
        for (int y = 0; y < size; y++)
        {
            float fy = (float)y / size;
            bool seamY = (y % 64) < 2;
            for (int x = 0; x < size; x++)
            {
                float fx = (float)x / size;
                bool seamX = (x % 128) < 2;
                float stain = Mathf.PerlinNoise(fx * 6f + 2.7f, fy * 14f + 4.1f);
                float grit = Mathf.PerlinNoise(fx * 54f + 7.9f, fy * 54f + 1.3f);
                float shade = (seamX || seamY) ? 0.68f : (0.84f + stain * 0.16f + (grit - 0.5f) * 0.10f);
                pixels[y * size + x] = baseCol * shade;
                h[y * size + x] = (seamX || seamY) ? 0.12f : (0.55f + stain * 0.20f + grit * 0.25f);
            }
        }
        albedo.SetPixels32(pixels);
        albedo.Apply(true, false);
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;
        Texture2D norm = BuildTileableNormalMap(h, size, 1.0f);
        mat.mainTexture = albedo;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", norm);
        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.65f);
        mat.EnableKeyword("_NORMALMAP");
        return mat;
    }

    static Material CreateAsoRockMaterial()
    {
        Shader rockShader = Shader.Find("Abuja/AsoRock");
        Material material;
        if (rockShader != null && rockShader.isSupported)
        {
            material = new Material(rockShader) { name = "Runtime_AsoRock" };
            material.SetColor("_BaseColor", new Color(0.88f, 0.84f, 0.78f, 1f));
            material.SetColor("_LateriteTint", new Color(0.55f, 0.27f, 0.16f, 1f));
            material.SetColor("_RimColor", new Color(1.0f, 0.72f, 0.42f, 1f));
            material.SetFloat("_RimStrength", 0.38f);
        }
        else
        {
            material = CreateMaterial("Runtime_AsoRock", new Color(0.38f, 0.34f, 0.29f), 0.1f, 0.05f);
        }
        const int size = 256;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color32[] pixels = new Color32[size * size];
        float[] h = new float[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float strata = Mathf.PerlinNoise(x * 0.03f, y * 0.13f) * 0.26f;
                float fissures = Mathf.PerlinNoise(x * 0.11f, y * 0.03f) * 0.18f;
                float fine = Mathf.PerlinNoise(x * 0.32f, y * 0.32f) * 0.08f;
                float val = Mathf.Clamp01(0.28f + strata + fissures + fine);
                pixels[y * size + x] = new Color(val * 1.06f, val, val * 0.88f, 1f);
                h[y * size + x] = strata * 1.4f + fissures * 1.8f + fine;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, false);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Trilinear;
        texture.anisoLevel = 8;
        Texture2D norm = BuildTileableNormalMap(h, size, 1.55f);
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", norm);
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1.15f);
        material.mainTextureScale = new Vector2(10f, 6f);
        material.EnableKeyword("_NORMALMAP");
        return material;
    }

    static Material CreateBuildingFacadeMaterial(string name, Color frameColor, Color windowGlassColor, Color litWindowColor, int columns, int floors, float smoothness, float metallic)
    {
        Material material = CreateMaterial(name, Color.white, smoothness, metallic);
        int size = Application.isMobilePlatform ? 256 : 512;
        Texture2D albedoTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D metGlossTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        Texture2D emitTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color32[] pixels = new Color32[size * size];
        Color32[] metGloss = new Color32[size * size];
        Color32[] emitPixels = new Color32[size * size];
        float[] heightField = new float[size * size];

        int colWidth = Mathf.Max(12, size / Mathf.Max(1, columns));
        int rowHeight = Mathf.Max(12, size / Mathf.Max(1, floors));
        int mullionX = Mathf.Max(2, colWidth / 10);
        int spandrelY = Mathf.Max(3, rowHeight / 4);
        byte glassSmooth = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0.82f, smoothness) * 255f), 0, 255);
        byte glassMetal = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0.45f, metallic) * 255f), 0, 255);

        for (int y = 0; y < size; y++)
        {
            int floorIdx = y / rowHeight;
            int localY = y % rowHeight;
            bool isSpandrel = localY < spandrelY || localY > rowHeight - 2;

            for (int x = 0; x < size; x++)
            {
                int colIdx = x / colWidth;
                int localX = x % colWidth;
                bool isMullion = localX < mullionX || localX > colWidth - mullionX;
                int pIdx = y * size + x;

                if (isSpandrel || isMullion)
                {
                    float concreteVar = 0.90f + Mathf.PerlinNoise(x * 0.14f, y * 0.14f) * 0.18f;
                    pixels[pIdx] = frameColor * concreteVar;
                    metGloss[pIdx] = new Color32(18, 18, 18, 32); // Matte concrete (0.12)
                    emitPixels[pIdx] = new Color32(0, 0, 0, 255);
                    heightField[pIdx] = isSpandrel ? 0.95f : 0.78f;
                }
                else
                {
                    float hash = Mathf.Sin((colIdx * 17.3f) + (floorIdx * 31.7f) + name.Length * 5.1f) * 43758.5453f;
                    hash = hash - Mathf.Floor(hash);
                    float gradY = (float)(localY - spandrelY) / Mathf.Max(1f, rowHeight - spandrelY);
                    Color paneColor = Color.Lerp(windowGlassColor * 0.72f, windowGlassColor * 1.15f, gradY * 0.65f);
                    paneColor = Color.Lerp(paneColor, frameColor * 0.45f, hash * 0.25f);
                    pixels[pIdx] = paneColor;
                    metGloss[pIdx] = new Color32(glassMetal, glassMetal, glassMetal, glassSmooth);
                    heightField[pIdx] = 0.15f;

                    bool isLit = hash > 0.64f;
                    if (isLit)
                    {
                        float warmMix = (hash * 13.7f) - Mathf.Floor(hash * 13.7f);
                        Color winGlow = Color.Lerp(litWindowColor, new Color(0.76f, 0.88f, 1.0f), warmMix > 0.72f ? 0.6f : 0.0f);
                        float br = (0.45f + 0.55f * (1f - Mathf.Abs(gradY - 0.5f))) * 0.85f;
                        emitPixels[pIdx] = winGlow * br;
                    }
                    else
                    {
                        emitPixels[pIdx] = new Color32(0, 0, 0, 255);
                    }
                }
            }
        }

        albedoTex.SetPixels32(pixels);
        albedoTex.Apply(true, false);
        albedoTex.wrapMode = TextureWrapMode.Repeat;
        albedoTex.filterMode = FilterMode.Trilinear;
        albedoTex.anisoLevel = 8;

        metGlossTex.SetPixels32(metGloss);
        metGlossTex.Apply(true, false);
        metGlossTex.wrapMode = TextureWrapMode.Repeat;
        metGlossTex.filterMode = FilterMode.Trilinear;

        emitTex.SetPixels32(emitPixels);
        emitTex.Apply(true, false);
        emitTex.wrapMode = TextureWrapMode.Repeat;
        emitTex.filterMode = FilterMode.Trilinear;

        Texture2D normTex = BuildTileableNormalMap(heightField, size, 1.15f);

        material.mainTexture = albedoTex;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedoTex);
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normTex);
        if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.7f);
        material.EnableKeyword("_NORMALMAP");
        if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", metGlossTex);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", emitTex);
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
        material.EnableKeyword("_EMISSION");

        facadeMaterials.Add(material);
        return material;
    }

    static Material CreateConcreteShoulderMaterial()
    {
        Material mat = CreateMaterial("Runtime_HighwayConcreteShoulder", Color.white, 0.18f, 0.02f);
        int size = 256;
        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color32[] pixels = new Color32[size * size];
        float[] heightField = new float[size * size];

        Color baseConcrete = new Color(0.361f, 0.376f, 0.404f, 1f); // Weathered #5C6067 highway shoulder concrete
        for (int y = 0; y < size; y++)
        {
            float fy = (float)y / size;
            bool joint = (y % 64) < 3;
            for (int x = 0; x < size; x++)
            {
                float fx = (float)x / size;
                float n1 = Mathf.PerlinNoise(fx * 12f + 2.1f, fy * 12f + 4.7f);
                float grit = Mathf.PerlinNoise(fx * 64f + 8.3f, fy * 64f + 1.9f);
                float shade = joint ? 0.72f : (0.88f + n1 * 0.14f + (grit - 0.5f) * 0.10f);
                pixels[y * size + x] = baseConcrete * shade;
                heightField[y * size + x] = joint ? 0.15f : (0.55f + n1 * 0.25f + grit * 0.20f);
            }
        }

        albedo.SetPixels32(pixels);
        albedo.Apply(true, false);
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;

        Texture2D norm = BuildTileableNormalMap(heightField, size, 0.9f);
        mat.mainTexture = albedo;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", norm);
        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.55f);
        mat.EnableKeyword("_NORMALMAP");
        return mat;
    }

    static Material CreateAlphaCutoutFoliageMaterial(string name, bool isPalm)
    {
        Shader sssShader = Shader.Find("Abuja/FoliageTranslucency");
        Material mat;
        if (sssShader != null && sssShader.isSupported)
        {
            mat = new Material(sssShader) { name = name };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Cutoff", 0.42f);
            mat.SetColor("_TranslucencyColor", isPalm ? new Color(0.55f, 0.84f, 0.23f) : new Color(0.48f, 0.78f, 0.20f)); // #8CD63A backlit golden-green
            mat.SetFloat("_SSSDistortion", 0.45f);
            mat.SetFloat("_SSSPower", 3.5f);
            mat.SetFloat("_SSSIntensity", isPalm ? 1.25f : 0.95f);
            mat.SetFloat("_RimStrength", 0.28f);
            mat.SetFloat("_WindStrength", isPalm ? 0.10f : 0.05f);
            mat.SetFloat("_WindSpeed", 1.6f);
        }
        else
        {
            mat = CreateMaterial(name, Color.white, 0.22f, 0.0f);
        }
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                float alpha = 0f;
                Color col = new Color(0.14f, 0.34f, 0.11f, 1f);

                if (isPalm)
                {
                    float dx = Mathf.Abs(u - 0.5f) * 2f;
                    float spine = dx < 0.07f * (1f - v * 0.65f) ? 1f : 0f;
                    float taper = Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI * 0.96f);
                    float leafletWave = Mathf.Abs(Mathf.Sin((v * 20f - dx * 2.4f) * Mathf.PI));
                    float leafletEnv = (dx < taper * 0.95f) && (leafletWave > 0.28f) ? 1f : 0f;
                    alpha = Mathf.Max(spine, leafletEnv);
                    float shade = 0.72f + 0.38f * v - dx * 0.20f;
                    col = Color.Lerp(new Color(0.12f, 0.28f, 0.09f), new Color(0.28f, 0.48f, 0.15f), shade);
                    if (spine > 0.5f) col = new Color(0.32f, 0.38f, 0.16f);
                }
                else
                {
                    // Irregular feathery savanna acacia leaf canopy cluster
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.48f) * 2.1f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float n1 = Mathf.PerlinNoise(u * 6.5f + 2.1f, v * 6.5f + 5.3f);
                    float n2 = Mathf.PerlinNoise(u * 18f + 9.4f, v * 18f + 1.7f);
                    float edge = dist - (n1 * 0.34f + n2 * 0.20f);
                    alpha = edge < 0.66f ? 1f : 0f;
                    float sunLit = Mathf.Clamp01(v * 0.85f + n2 * 0.35f - 0.1f);
                    col = Color.Lerp(new Color(0.11f, 0.25f, 0.09f), new Color(0.28f, 0.44f, 0.15f), sunLit);
                }

                pixels[y * size + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f), 0, 255),
                    (byte)(alpha > 0.5f ? 255 : 0)
                );
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;

        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.42f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        return mat;
    }

    static Material CreatePalmFrondMaterial() => CreateAlphaCutoutFoliageMaterial("Runtime_PalmFrondCutout", true);
    static Material CreateAcaciaFoliageMaterial() => CreateAlphaCutoutFoliageMaterial("Runtime_AcaciaFoliageCutout", false);

    static Material CreateGraffitiMaterial(string name, Color baseColor, Color tagColor1, Color tagColor2, Color tagColor3)
    {
        Material mat = CreateMaterial(name, Color.white, 0.25f, 0.05f);
        int width = 256;
        int height = 128;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.35f;
                float grunge = Mathf.PerlinNoise(x * 0.22f, y * 0.25f) * 0.2f;
                Color col = Color.Lerp(baseColor, Color.black, n * 0.5f + grunge * 0.5f);

                float wave1 = Mathf.Sin((x + y * 0.8f) * 0.12f) * 18f;
                float wave2 = Mathf.Cos((x - y * 0.5f) * 0.15f) * 12f;
                float tagY = 64f + wave1 + wave2;

                if (Mathf.Abs(y - tagY) < 14f)
                {
                    float blend = Mathf.Clamp01(1f - Mathf.Abs(y - tagY) / 14f);
                    col = Color.Lerp(col, tagColor1, blend * 0.95f);
                }

                float drip = Mathf.PerlinNoise(x * 0.15f, 0.5f);
                if (drip > 0.62f && y < tagY && (tagY - y) < drip * 35f)
                {
                    col = Color.Lerp(col, tagColor2, 0.9f);
                }

                if (Mathf.Abs(Mathf.Abs(y - tagY) - 14f) < 2.5f)
                {
                    col = Color.Lerp(col, tagColor3, 0.85f);
                }

                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        tex.wrapMode = TextureWrapMode.Repeat;
        mat.mainTexture = tex;
        mat.mainTextureScale = new Vector2(3f, 1f);
        return mat;
    }

    static Material CreateGraffitiMuralMaterial(string resourcePath, string fallbackName, Color baseColor, Color tagColor1, Color tagColor2, Color tagColor3)
    {
        Texture2D muralTex = Resources.Load<Texture2D>(resourcePath);
        if (muralTex == null)
            return CreateGraffitiMaterial(fallbackName, baseColor, tagColor1, tagColor2, tagColor3);

        Material mat = CreateMaterial(fallbackName, Color.white, 0.22f, 0.04f);
        mat.mainTexture = muralTex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", muralTex);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", muralTex);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * 0.22f);
        return mat;
    }

    static Material CreateAbujaTerrainBiomeMaterial()
    {
        Material mat = CreateMaterial("Runtime_AbujaTerrainBiome", Color.white, 0.06f, 0.0f);
        Texture2D satTex = AbujaRealGisData.LoadSatelliteTexture();
        if (satTex != null)
        {
            mat.mainTexture = satTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", satTex);

            // Tileable URP PBR Detail Albedo + Sobel Detail Normal Map (eliminates blurry ground up close)
            const int dSize = 256;
            Color32[] dPixels = new Color32[dSize * dSize];
            float[] dHeight = new float[dSize * dSize];
            for (int y = 0; y < dSize; y++)
            {
                float fy = (float)y / dSize;
                for (int x = 0; x < dSize; x++)
                {
                    float fx = (float)x / dSize;
                    float n1 = Mathf.PerlinNoise(fx * 16f + 3.1f, fy * 16f + 7.4f);
                    float n2 = Mathf.PerlinNoise(fx * 48f + 11.7f, fy * 48f + 1.9f);
                    float grit = Mathf.PerlinNoise(fx * 96f + 22.3f, fy * 96f + 14.5f);
                    float v = Mathf.Clamp(0.45f + (n1 * 0.45f + n2 * 0.35f + grit * 0.20f) * 0.10f, 0.45f, 0.55f);
                    byte rByte = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f * (0.97f + n1 * 0.03f)), 0, 255);
                    byte gByte = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f * (1.02f - grit * 0.02f)), 0, 255);
                    byte bByte = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f * 0.96f), 0, 255);
                    dPixels[y * dSize + x] = new Color32(rByte, gByte, bByte, 255);
                    dHeight[y * dSize + x] = n1 * 0.50f + n2 * 0.32f + grit * 0.18f;
                }
            }
            Texture2D detailAlbedo = new Texture2D(dSize, dSize, TextureFormat.RGBA32, true);
            detailAlbedo.SetPixels32(dPixels);
            detailAlbedo.Apply(true, false);
            detailAlbedo.wrapMode = TextureWrapMode.Repeat;
            detailAlbedo.filterMode = FilterMode.Trilinear;
            detailAlbedo.anisoLevel = 8;

            Texture2D detailNormal = BuildTileableNormalMap(dHeight, dSize, 1.4f);

            if (mat.HasProperty("_DetailAlbedoMap"))
            {
                mat.SetTexture("_DetailAlbedoMap", detailAlbedo);
                mat.SetTextureScale("_DetailAlbedoMap", IsAirportCorridorMode ? new Vector2(460f, 240f) : new Vector2(280f, 160f));
            }
            if (mat.HasProperty("_DetailAlbedoMapScale")) mat.SetFloat("_DetailAlbedoMapScale", 0.90f);
            if (mat.HasProperty("_DetailNormalMap")) mat.SetTexture("_DetailNormalMap", detailNormal);
            if (mat.HasProperty("_DetailNormalMapScale")) mat.SetFloat("_DetailNormalMapScale", 0.85f);
            mat.EnableKeyword("_DETAIL_MULX2");
            mat.EnableKeyword("_NORMALMAP");
            return mat;
        }

        int size = Application.isMobilePlatform ? 256 : 512;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);

        const float minX = -2150f, maxX = 550f, minZ = -800f, maxZ = 2800f;
        Color savannaGreen = new Color(0.11f, 0.34f, 0.14f, 1f);
        Color lateriteRed = new Color(0.54f, 0.25f, 0.13f, 1f);
        Color urbanConcrete = new Color(0.24f, 0.26f, 0.28f, 1f);
        Color graniteApron = new Color(0.42f, 0.38f, 0.33f, 1f);
        Color shoreSand = new Color(0.62f, 0.50f, 0.33f, 1f);
        Color lakeBedSilt = new Color(0.10f, 0.15f, 0.16f, 1f);

        for (int y = 0; y < size; y++)
        {
            float vz = (float)y / (size - 1);
            float wz = Mathf.Lerp(minZ, maxZ, vz);
            for (int x = 0; x < size; x++)
            {
                float ux = (float)x / (size - 1);
                float wx = Mathf.Lerp(minX, maxX, ux);

                float h = GetAbujaGroundHeight(wx, wz);
                float n = Mathf.PerlinNoise(wx * 0.008f + 100f, wz * 0.008f + 100f);
                float fine = 0.88f + Mathf.PerlinNoise(wx * 0.045f, wz * 0.045f) * 0.22f;

                Color col = Color.Lerp(savannaGreen, lateriteRed, Mathf.Clamp01((n - 0.35f) * 1.4f + h * 0.03f));

                // Urban district concrete tint around CBD (-150,-250), Wuse (-100,580), Gwarinpa (-950,2100)
                float dCbd = Mathf.Exp(-((wx + 120f) * (wx + 120f) + (wz + 140f) * (wz + 140f)) / (260f * 260f));
                float dWuse = Mathf.Exp(-((wx + 90f) * (wx + 90f) + (wz - 580f) * (wz - 580f)) / (200f * 200f));
                float dGwar = Mathf.Exp(-((wx + 950f) * (wx + 950f) + (wz - 2100f) * (wz - 2100f)) / (190f * 190f));
                float urbanBlend = Mathf.Clamp01((dCbd + dWuse + dGwar) * 0.68f);
                col = Color.Lerp(col, urbanConcrete, urbanBlend);

                // Granite aprons near Aso Rock & Katampe Hill
                float dAso = Mathf.Exp(-((wx - 280f) * (wx - 280f) + (wz - 1550f) * (wz - 1550f)) / (280f * 280f));
                float dKat = Mathf.Exp(-((wx + 520f) * (wx + 520f) + (wz - 2320f) * (wz - 2320f)) / (230f * 230f));
                col = Color.Lerp(col, graniteApron, Mathf.Clamp01(dAso + dKat));

                // Jabi Lake shoreline & lakebed silt
                if (h < -2.9f)
                    col = Color.Lerp(shoreSand, lakeBedSilt, Mathf.Clamp01((-2.9f - h) / 1.4f));
                else if (h < -1.9f && wx < -980f && wz > 880f && wz < 1720f)
                    col = Color.Lerp(col, shoreSand, Mathf.Clamp01((-1.9f - h) / 1.0f) * 0.7f);

                tex.SetPixel(x, y, col * fine);
            }
        }

        tex.Apply(true, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        return mat;
    }

    static void CreateTerrainFollowingCrossway(GameObject root, string prefix, Vector3 centerXZ, Quaternion rot, float totalLength, float width, int segs)
    {
        Vector3 dir = rot * Vector3.right;
        Vector3 start = centerXZ - dir * (totalLength * 0.5f);
        Vector3 end = centerXZ + dir * (totalLength * 0.5f);

        for (int s = 0; s < segs; s++)
        {
            Vector3 a = Vector3.Lerp(start, end, (float)s / segs);
            Vector3 b = Vector3.Lerp(start, end, (float)(s + 1) / segs);
            a.y = GetAbujaGroundHeight(a.x, a.z) + 0.08f;
            b.y = GetAbujaGroundHeight(b.x, b.z) + 0.08f;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 segVec = b - a;
            float segLen = segVec.magnitude * 1.05f;
            Quaternion segRot = Quaternion.LookRotation((rot * Vector3.forward), Vector3.up);
            float slopeDeg = Mathf.Atan2(b.y - a.y, Mathf.Max(0.01f, Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)))) * Mathf.Rad2Deg;
            segRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-slopeDeg, 0f, 0f);
            CreateVisualCube(root, $"{prefix}_{s}", mid, new Vector3(width, 0.22f, segLen), segRot, asphaltMat);
        }
    }

    static void CreateUnderBridgeGraffitiMural(GameObject root, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material muralMat)
    {
        Vector3 backPos = pos - (rot * Vector3.forward) * 0.16f;
        CreateVisualCube(root, name + "_ConcreteBack", new Vector3(backPos.x, backPos.y - 0.5f, backPos.z), new Vector3(scale.x + 1.0f, scale.y + 1.4f, 0.32f), rot, flyoverConcreteMat);
        CreatePrimitiveShape(root, PrimitiveType.Quad, name + "_MuralFace", pos, new Vector3(scale.x, scale.y, 1f), rot, muralMat, false);
        CreateVisualCube(root, name + "_TopAccentLight", pos + Vector3.up * (scale.y * 0.5f + 0.18f), new Vector3(scale.x * 0.92f, 0.14f, 0.28f), rot, streetLampGlowMat != null ? streetLampGlowMat : laneYellowMat);
    }

    static void CreateHighwayAdvertMonopole(GameObject root, string name, Vector3 basePos, Quaternion rot, string slotTag)
    {
        CreateVisualCube(root, name + "_SteelMast", basePos + Vector3.up * 4.5f, new Vector3(0.85f, 13.0f, 0.85f), rot, barrierMat);
        Vector3 boardCenter = basePos + Vector3.up * 10.5f;
        CreateVisualCube(root, name + "_BackingFrame", boardCenter, new Vector3(17.8f, 9.2f, 0.55f), rot, underpassCeilingMat);
        GameObject frontScreen = CreatePrimitiveShape(root, PrimitiveType.Quad, name + "_LEDScreenFront", boardCenter - (rot * Vector3.forward) * 0.30f, new Vector3(17.0f, 8.5f, 1f), rot, billboardAbujaMat, false);
        GameObject backScreen = CreatePrimitiveShape(root, PrimitiveType.Quad, name + "_LEDScreenBack", boardCenter + (rot * Vector3.forward) * 0.30f, new Vector3(17.0f, 8.5f, 1f), rot * Quaternion.Euler(0f, 180f, 0f), billboardAsoMat, false);
        AbujaBillboardAdManager.Instance?.RegisterBillboardSurface(frontScreen.GetComponent<Renderer>(), slotTag);
        AbujaBillboardAdManager.Instance?.RegisterBillboardSurface(backScreen.GetComponent<Renderer>(), slotTag);
    }
}
