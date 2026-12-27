using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbujaRush.Environment
{
    public class AbujaTrafficLightSystem : MonoBehaviour
    {
        [Serializable]
        private class SignalEntry
        {
            public long id;
            public float lon;
            public float lat;
            public float x;
            public float z;
            public float x1to1;
            public float z1to1;
            public float rotY;
            public bool nearActiveRoad;
        }

        [Serializable]
        private class SignalManifest
        {
            public int count;
            public int nearRoadCount;
            public SignalEntry[] signals;
        }

        private sealed class SignalController
        {
            public Renderer redLens;
            public Renderer amberLens;
            public Renderer greenLens;
            public float phaseOffset;
            public int lastPhase = -1;
        }

        private readonly List<SignalController> controllers = new List<SignalController>(64);
        private static Material poleMat;
        private static Material housingMat;
        private static Material lensOffMat;
        private static Material redOnMat;
        private static Material amberOnMat;
        private static Material greenOnMat;

        private const float CycleSeconds = 28f; // 14s Green, 3s Amber, 11s Red

        public static void SpawnIntoWorld(Transform worldRoot, Vector3[] corridorWaypoints, bool isCompactCorridor)
        {
            if (worldRoot == null)
                return;

            EnsureMaterials();

            GameObject container = new GameObject("AbujaTrafficLights");
            container.transform.SetParent(worldRoot, false);
            AbujaTrafficLightSystem sys = container.AddComponent<AbujaTrafficLightSystem>();

            int spawned = 0;
            TextAsset json = Resources.Load<TextAsset>("AbujaData/abuja_traffic_signals");
            if (json != null && !string.IsNullOrEmpty(json.text))
            {
                try
                {
                    SignalManifest manifest = JsonUtility.FromJson<SignalManifest>(json.text);
                    if (manifest != null && manifest.signals != null)
                    {
                        int maxSignals = Application.isMobilePlatform ? 40 : 109;
                        for (int i = 0; i < manifest.signals.Length && spawned < maxSignals; i++)
                        {
                            SignalEntry s = manifest.signals[i];
                            if (isCompactCorridor && !s.nearActiveRoad)
                                continue;

                            float px = isCompactCorridor ? s.x : s.x1to1;
                            float pz = isCompactCorridor ? s.z : s.z1to1;
                            Vector3 pos = new Vector3(px, RaceWorldBuilder.GetRoadSurfaceY(px, pz, 0f), pz);
                            Quaternion rot = Quaternion.Euler(0f, s.rotY, 0f);
                            Vector3 right = rot * Vector3.right;
                            sys.CreateTrafficSignalPole(container.transform, $"OSM_Signal_{s.id}", pos + right * 10.8f, rot, spawned * 4.5f);
                            spawned++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"AbujaTrafficLightSystem: Could not parse traffic signals JSON: {ex.Message}");
                }
            }

            // If running the 1:5 Airport Road corridor (where OSM has interchanges instead of signalized city junctions),
            // place signalized gantry lights at key corridor approaches so traffic signals are visible in-race too.
            if (spawned == 0 && corridorWaypoints != null && corridorWaypoints.Length >= 16)
            {
                float[] fractions = { 0.04f, 0.22f, 0.48f, 0.74f, 0.92f };
                for (int i = 0; i < fractions.Length; i++)
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(fractions[i] * (corridorWaypoints.Length - 2)), 0, corridorWaypoints.Length - 2);
                    Vector3 p = corridorWaypoints[idx];
                    Vector3 pNext = corridorWaypoints[idx + 1];
                    Vector3 fwd = pNext - p;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                    Quaternion rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                    Vector3 right = rot * Vector3.right;
                    Vector3 polePos = new Vector3(p.x, RaceWorldBuilder.GetRoadSurfaceY(p.x, p.z, p.y), p.z) + right * 10.8f;
                    sys.CreateTrafficSignalPole(container.transform, $"Corridor_TrafficSignal_{i + 1}", polePos, rot, i * 5.2f);
                    spawned++;
                }
            }

            Debug.Log($"AbujaTrafficLightSystem: Spawned {spawned} Abuja traffic signals.");
        }

        void CreateTrafficSignalPole(Transform parent, string name, Vector3 basePos, Quaternion roadRot, float phaseOffset)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(basePos, roadRot);

            // Vertical steel mast (6.6 m tall)
            CreateBox(root.transform, "Mast", new Vector3(0f, 3.3f, 0f), new Vector3(0.28f, 6.6f, 0.28f), poleMat);
            // Cantilever arm extending over right-hand lanes
            CreateBox(root.transform, "CantileverArm", new Vector3(-3.2f, 6.25f, 0f), new Vector3(6.6f, 0.22f, 0.22f), poleMat);
            // Signal head housing facing oncoming drivers (-forward)
            CreateBox(root.transform, "SignalHousing", new Vector3(-4.4f, 5.55f, -0.18f), new Vector3(0.58f, 1.55f, 0.36f), housingMat);

            Renderer red = CreateBox(root.transform, "Lens_Red", new Vector3(-4.4f, 6.02f, -0.37f), new Vector3(0.32f, 0.32f, 0.06f), lensOffMat);
            Renderer amber = CreateBox(root.transform, "Lens_Amber", new Vector3(-4.4f, 5.55f, -0.37f), new Vector3(0.32f, 0.32f, 0.06f), lensOffMat);
            Renderer green = CreateBox(root.transform, "Lens_Green", new Vector3(-4.4f, 5.08f, -0.37f), new Vector3(0.32f, 0.32f, 0.06f), greenOnMat);

            controllers.Add(new SignalController
            {
                redLens = red,
                amberLens = amber,
                greenLens = green,
                phaseOffset = phaseOffset
            });
        }

        void Update()
        {
            float now = Time.time;
            for (int i = 0; i < controllers.Count; i++)
            {
                SignalController c = controllers[i];
                float t = (now + c.phaseOffset) % CycleSeconds;
                int phase = t < 14f ? 0 : (t < 17f ? 1 : 2); // 0=Green, 1=Amber, 2=Red
                if (phase == c.lastPhase)
                    continue;

                c.lastPhase = phase;
                if (c.greenLens != null) c.greenLens.sharedMaterial = phase == 0 ? greenOnMat : lensOffMat;
                if (c.amberLens != null) c.amberLens.sharedMaterial = phase == 1 ? amberOnMat : lensOffMat;
                if (c.redLens != null) c.redLens.sharedMaterial = phase == 2 ? redOnMat : lensOffMat;
            }
        }

        static Renderer CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        static void EnsureMaterials()
        {
            if (poleMat != null)
                return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            poleMat = MakeMat(lit, "TrafficPoleMat", new Color(0.22f, 0.25f, 0.28f), Color.black, 0.55f, 0.75f);
            housingMat = MakeMat(lit, "TrafficHousingMat", new Color(0.08f, 0.09f, 0.11f), Color.black, 0.35f, 0.30f);
            lensOffMat = MakeMat(lit, "TrafficLensOffMat", new Color(0.12f, 0.12f, 0.14f), Color.black, 0.8f, 0.1f);
            redOnMat = MakeMat(lit, "TrafficRedOnMat", new Color(1.0f, 0.12f, 0.08f), new Color(3.6f, 0.22f, 0.12f), 0.9f, 0.1f);
            amberOnMat = MakeMat(lit, "TrafficAmberOnMat", new Color(1.0f, 0.68f, 0.05f), new Color(3.4f, 1.9f, 0.1f), 0.9f, 0.1f);
            greenOnMat = MakeMat(lit, "TrafficGreenOnMat", new Color(0.08f, 1.0f, 0.38f), new Color(0.25f, 3.6f, 0.9f), 0.9f, 0.1f);
        }

        static Material MakeMat(Shader shader, string name, Color baseCol, Color emitCol, float smooth, float metal)
        {
            Material m = new Material(shader) { name = name };
            m.color = baseCol;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emitCol.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emitCol);
            }
            return m;
        }
    }
}
