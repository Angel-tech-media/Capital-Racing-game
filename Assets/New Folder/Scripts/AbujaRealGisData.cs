using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GisCheckpoint
{
    public float x;
    public float z;
    public float rotY;
    public float flyOffset;
    public string name;
}

[Serializable]
public class GisSprint
{
    public string id;
    public string title;
    public float lengthMeters;
    public float startX;
    public float startZ;
    public float startRotY;
    public int routeStartIndex;
    public int routeEndIndex;
    public GisCheckpoint[] checkpoints;
}

[Serializable]
public class GisLandmark
{
    public string id;
    public string name;
    public float x;
    public float z;
    public float rotY;
}

[Serializable]
public class GisBuilding
{
    public float x;
    public float z;
    public float sx;
    public float sz;
    public float yaw;
    public float h;
    public int style;
}

[Serializable]
public class GisRoadLine
{
    public float[] xs;
    public float[] zs;
}

[Serializable]
public class AbujaGisManifest
{
    public float minX;
    public float maxX;
    public float minZ;
    public float maxZ;
    public int demWidth;
    public int demHeight;
    public float originElevationMeters;
    public float jabiWaterY;
    public float circuitLengthMeters;
    public float lifeCampCenterX;
    public float lifeCampCenterZ;
    public float[] routeX;
    public float[] routeY;
    public float[] routeZ;
    public float[] routeFlyOffset;
    public GisCheckpoint[] grandCheckpoints;
    public GisSprint[] sprints;
    public GisLandmark[] landmarks;
    public GisBuilding[] buildings;
    public float[] jabiPolyX;
    public float[] jabiPolyZ;
    public GisRoadLine[] contextRoads;
    public float[] treeX;
    public float[] treeZ;
    public float[] treeScale;
}

public static class AbujaRealGisData
{
    private static bool attemptedLoad;
    private static AbujaGisManifest manifest;
    private static float[] demHeights;
    private static Texture2D cachedSatelliteTex;
    private static Dictionary<string, GisLandmark> landmarkLookup;
    private static Dictionary<string, GisSprint> sprintLookup;

    public static bool IsLoaded
    {
        get
        {
            EnsureLoaded();
            return manifest != null && demHeights != null && demHeights.Length > 0 && manifest.routeX != null && manifest.routeX.Length >= 3;
        }
    }

    public static AbujaGisManifest Data
    {
        get
        {
            EnsureLoaded();
            return manifest;
        }
    }

    public static void EnsureLoaded()
    {
        if (attemptedLoad)
            return;

        attemptedLoad = true;

        TextAsset jsonAsset = Resources.Load<TextAsset>("AbujaData/abuja_gis_data");
        TextAsset demAsset = Resources.Load<TextAsset>("AbujaData/abuja_dem");
        if (jsonAsset == null || demAsset == null)
        {
            Debug.LogWarning("AbujaRealGisData: Real Abuja GIS resources not found in Resources/AbujaData.");
            return;
        }

        try
        {
            manifest = JsonUtility.FromJson<AbujaGisManifest>(jsonAsset.text);
        }
        catch (Exception ex)
        {
            Debug.LogError($"AbujaRealGisData: Failed parsing abuja_gis_data.json: {ex.Message}");
            manifest = null;
            return;
        }

        if (manifest == null || manifest.demWidth <= 1 || manifest.demHeight <= 1)
        {
            manifest = null;
            return;
        }

        byte[] raw = demAsset.bytes;
        int expectedCount = manifest.demWidth * manifest.demHeight;
        if (raw == null || raw.Length < expectedCount * sizeof(float))
        {
            Debug.LogError($"AbujaRealGisData: DEM byte count mismatch ({(raw == null ? 0 : raw.Length)} vs {expectedCount * sizeof(float)}).");
            manifest = null;
            return;
        }

        demHeights = new float[expectedCount];
        Buffer.BlockCopy(raw, 0, demHeights, 0, expectedCount * sizeof(float));

        landmarkLookup = new Dictionary<string, GisLandmark>(StringComparer.OrdinalIgnoreCase);
        if (manifest.landmarks != null)
        {
            for (int i = 0; i < manifest.landmarks.Length; i++)
            {
                GisLandmark lm = manifest.landmarks[i];
                if (lm != null && !string.IsNullOrEmpty(lm.id))
                    landmarkLookup[lm.id] = lm;
            }
        }

        sprintLookup = new Dictionary<string, GisSprint>(StringComparer.OrdinalIgnoreCase);
        if (manifest.sprints != null)
        {
            for (int i = 0; i < manifest.sprints.Length; i++)
            {
                GisSprint sp = manifest.sprints[i];
                if (sp != null && !string.IsNullOrEmpty(sp.id))
                    sprintLookup[sp.id] = sp;
            }
        }
    }

    public static float SampleDemHeight(float x, float z)
    {
        EnsureLoaded();
        if (manifest == null || demHeights == null)
            return 0f;

        float widthRange = Mathf.Max(1f, manifest.maxX - manifest.minX);
        float depthRange = Mathf.Max(1f, manifest.maxZ - manifest.minZ);
        float ux = Mathf.Clamp01((x - manifest.minX) / widthRange) * (manifest.demWidth - 1);
        float vz = Mathf.Clamp01((z - manifest.minZ) / depthRange) * (manifest.demHeight - 1);

        int ix0 = Mathf.Min(Mathf.FloorToInt(ux), manifest.demWidth - 2);
        int iz0 = Mathf.Min(Mathf.FloorToInt(vz), manifest.demHeight - 2);
        int ix1 = ix0 + 1;
        int iz1 = iz0 + 1;

        float fx = ux - ix0;
        float fz = vz - iz0;

        int w = manifest.demWidth;
        float h00 = demHeights[iz0 * w + ix0];
        float h10 = demHeights[iz0 * w + ix1];
        float h01 = demHeights[iz1 * w + ix0];
        float h11 = demHeights[iz1 * w + ix1];

        return h00 * (1f - fx) * (1f - fz)
             + h10 * fx * (1f - fz)
             + h01 * (1f - fx) * fz
             + h11 * fx * fz;
    }

    public static Texture2D LoadSatelliteTexture()
    {
        if (cachedSatelliteTex != null)
            return cachedSatelliteTex;

        cachedSatelliteTex = Resources.Load<Texture2D>("AbujaData/abuja_satellite");
        if (cachedSatelliteTex != null)
        {
            cachedSatelliteTex.wrapMode = TextureWrapMode.Clamp;
            cachedSatelliteTex.filterMode = FilterMode.Trilinear;
            cachedSatelliteTex.anisoLevel = 8;
        }
        return cachedSatelliteTex;
    }

    public static bool TryGetLandmark(string id, out GisLandmark landmark)
    {
        EnsureLoaded();
        if (landmarkLookup != null && !string.IsNullOrEmpty(id) && landmarkLookup.TryGetValue(id, out landmark))
            return true;

        landmark = null;
        return false;
    }

    public static bool TryGetSprint(string id, out GisSprint sprint)
    {
        EnsureLoaded();
        if (sprintLookup != null && !string.IsNullOrEmpty(id) && sprintLookup.TryGetValue(id, out sprint))
            return true;

        sprint = null;
        return false;
    }

    public static Vector3[] GetGrandLoopControlPoints()
    {
        EnsureLoaded();
        if (!IsLoaded)
            return new Vector3[0];

        int n = manifest.routeX.Length;
        Vector3[] pts = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float fly = (manifest.routeFlyOffset != null && i < manifest.routeFlyOffset.Length) ? manifest.routeFlyOffset[i] : 0.08f;
            pts[i] = new Vector3(manifest.routeX[i], manifest.routeY[i] + fly, manifest.routeZ[i]);
        }
        return pts;
    }

    public static float[] GetGrandLoopFlyOffsets()
    {
        EnsureLoaded();
        if (!IsLoaded || manifest.routeFlyOffset == null)
            return new float[0];

        float[] copy = new float[manifest.routeFlyOffset.Length];
        Array.Copy(manifest.routeFlyOffset, copy, copy.Length);
        return copy;
    }

    public static Vector3[] GetSprintWaypoints(GisSprint sprint)
    {
        EnsureLoaded();
        if (!IsLoaded || sprint == null)
            return new Vector3[0];

        int n = manifest.routeX.Length;
        int start = ((sprint.routeStartIndex % n) + n) % n;
        int end = ((sprint.routeEndIndex % n) + n) % n;
        int count = end >= start ? (end - start + 1) : (n - start + end + 1);
        count = Mathf.Max(2, count);

        List<Vector3> pts = new List<Vector3>(count);
        for (int k = 0; k < count; k++)
        {
            int idx = (start + k) % n;
            float fly = (manifest.routeFlyOffset != null && idx < manifest.routeFlyOffset.Length) ? manifest.routeFlyOffset[idx] : 0.08f;
            pts.Add(new Vector3(manifest.routeX[idx], manifest.routeY[idx] + fly + 0.67f, manifest.routeZ[idx]));
        }
        return pts.ToArray();
    }
}
