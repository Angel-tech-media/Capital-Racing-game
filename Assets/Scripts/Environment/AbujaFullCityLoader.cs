using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbujaRush.Environment
{
    public class AbujaFullCityLoader : MonoBehaviour
    {
        [Serializable]
        private class CityRoad
        {
            public long id;
            public string name;
            public string hw;
            public float[] xs;
            public float[] zs;
        }

        [Serializable]
        private class CityBuilding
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
        private class CityWater
        {
            public string name;
            public float[] xs;
            public float[] zs;
        }

        [Serializable]
        private class CityLandmark
        {
            public string id;
            public string name;
            public float lat;
            public float lon;
            public float x;
            public float z;
        }

        [Serializable]
        private class CityManifest
        {
            public float minX;
            public float maxX;
            public float minZ;
            public float maxZ;
            public int demWidth;
            public int demHeight;
            public float originElevationMeters;
            public string attribution;
            public CityRoad[] roads;
            public CityBuilding[] buildings;
            public CityWater[] water;
            public CityLandmark[] landmarks;
        }

        public static AbujaFullCityLoader Instance { get; private set; }
        public static bool IsFullCityLoaded { get; private set; }

        private CityManifest manifest;
        private float[] cityDem;
        private readonly Dictionary<string, Vector3> landmarkPositions = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);

        public static AbujaFullCityLoader EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            GameObject go = GameObject.Find("AbujaFullCityLoader");
            if (go == null)
                go = new GameObject("AbujaFullCityLoader");
            Instance = go.GetComponent<AbujaFullCityLoader>() ?? go.AddComponent<AbujaFullCityLoader>();
            Instance.LoadData();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            LoadData();
        }

        public void LoadData()
        {
            if (IsFullCityLoaded)
                return;

            TextAsset json = Resources.Load<TextAsset>("AbujaData/abuja_city_full");
            TextAsset dem = Resources.Load<TextAsset>("AbujaData/abuja_city_dem");
            if (json == null || dem == null)
                return;

            try
            {
                manifest = JsonUtility.FromJson<CityManifest>(json.text);
                int n = manifest.demWidth * manifest.demHeight;
                if (dem.bytes != null && dem.bytes.Length >= n * sizeof(float))
                {
                    cityDem = new float[n];
                    Buffer.BlockCopy(dem.bytes, 0, cityDem, 0, n * sizeof(float));
                }

                landmarkPositions.Clear();
                if (manifest.landmarks != null)
                {
                    foreach (CityLandmark lm in manifest.landmarks)
                    {
                        float y = SampleDem(lm.x, lm.z);
                        landmarkPositions[lm.id] = new Vector3(lm.x, y, lm.z);
                    }
                }
                IsFullCityLoaded = manifest != null && cityDem != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"AbujaFullCityLoader: Failed loading full city dataset: {ex.Message}");
            }
        }

        public float SampleDem(float x, float z)
        {
            if (manifest == null || cityDem == null)
                return RaceWorldBuilder.GetAbujaGroundHeight(x, z);

            float ux = Mathf.Clamp01((x - manifest.minX) / Mathf.Max(1f, manifest.maxX - manifest.minX)) * (manifest.demWidth - 1);
            float vz = Mathf.Clamp01((z - manifest.minZ) / Mathf.Max(1f, manifest.maxZ - manifest.minZ)) * (manifest.demHeight - 1);
            int ix0 = Mathf.Min(Mathf.FloorToInt(ux), manifest.demWidth - 2);
            int iz0 = Mathf.Min(Mathf.FloorToInt(vz), manifest.demHeight - 2);
            float fx = ux - ix0, fz = vz - iz0;
            int w = manifest.demWidth;
            return cityDem[iz0 * w + ix0] * (1f - fx) * (1f - fz)
                 + cityDem[iz0 * w + ix0 + 1] * fx * (1f - fz)
                 + cityDem[(iz0 + 1) * w + ix0] * (1f - fx) * fz
                 + cityDem[(iz0 + 1) * w + ix0 + 1] * fx * fz;
        }

        public bool TryGetLandmarkPosition(string id, out Vector3 pos)
        {
            if (!IsFullCityLoaded) LoadData();
            return landmarkPositions.TryGetValue(id, out pos);
        }

        public int LoadedRoadCount => manifest != null && manifest.roads != null ? manifest.roads.Length : 0;
        public int LoadedBuildingCount => manifest != null && manifest.buildings != null ? manifest.buildings.Length : 0;
        public int LoadedWaterCount => manifest != null && manifest.water != null ? manifest.water.Length : 0;

        public void BuildDistrictLandmarks(Transform root)
        {
            if (!IsFullCityLoaded || root == null)
                return;
            if (root.Find("AbujaFullCity_Landmarks") != null)
                return;

            GameObject container = new GameObject("AbujaFullCity_Landmarks");
            container.transform.SetParent(root, false);

            Shader rockShader = Shader.Find("Abuja/AsoRock") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material rockMat = new Material(rockShader) { name = "City_AsoRock_Mat" };
            Shader waterShader = Shader.Find("Abuja/WaterCaustics") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material waterMat = new Material(waterShader) { name = "City_JabiWater_Mat" };
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material goldMat = new Material(litShader) { color = new Color(1f, 0.78f, 0.16f) };
            if (goldMat.HasProperty("_Metallic")) goldMat.SetFloat("_Metallic", 0.85f);
            if (goldMat.HasProperty("_Smoothness")) goldMat.SetFloat("_Smoothness", 0.82f);
            Material whiteStone = new Material(litShader) { color = new Color(0.92f, 0.91f, 0.88f) };

            if (TryGetLandmarkPosition("AsoRock", out Vector3 aso))
            {
                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = "Abuja_AsoRock_Monolith";
                rock.transform.SetParent(container.transform, false);
                rock.transform.position = aso + new Vector3(0f, 160f, 0f);
                rock.transform.localScale = new Vector3(520f, 380f, 440f);
                rock.GetComponent<Renderer>().sharedMaterial = rockMat;
            }

            if (TryGetLandmarkPosition("JabiLake", out Vector3 jabi))
            {
                GameObject lake = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lake.name = "Abuja_JabiLake_Basin";
                lake.transform.SetParent(container.transform, false);
                lake.transform.position = jabi + Vector3.up * 0.25f;
                lake.transform.localScale = new Vector3(950f, 0.2f, 750f);
                Destroy(lake.GetComponent<Collider>());
                lake.GetComponent<Renderer>().sharedMaterial = waterMat;
            }

            if (TryGetLandmarkPosition("NationalMosque", out Vector3 mosque))
            {
                GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dome.name = "Abuja_NationalMosque_Dome";
                dome.transform.SetParent(container.transform, false);
                dome.transform.position = mosque + new Vector3(0f, 28f, 0f);
                dome.transform.localScale = new Vector3(36f, 28f, 36f);
                dome.GetComponent<Renderer>().sharedMaterial = goldMat;
            }

            if (TryGetLandmarkPosition("NationalChristianCentre", out Vector3 ncc))
            {
                GameObject spire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                spire.name = "Abuja_NationalChristianCentre_Spire";
                spire.transform.SetParent(container.transform, false);
                spire.transform.position = ncc + new Vector3(0f, 26f, 0f);
                spire.transform.localScale = new Vector3(22f, 26f, 22f);
                spire.GetComponent<Renderer>().sharedMaterial = whiteStone;
            }

            if (TryGetLandmarkPosition("MillenniumTower", out Vector3 tower))
            {
                GameObject needle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                needle.name = "Abuja_MillenniumTower";
                needle.transform.SetParent(container.transform, false);
                needle.transform.position = tower + new Vector3(0f, 85f, 0f);
                needle.transform.localScale = new Vector3(8f, 85f, 8f);
                needle.GetComponent<Renderer>().sharedMaterial = goldMat;
            }
        }
    }
}
