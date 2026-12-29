using System.Collections.Generic;
using UnityEngine;

namespace AbujaRush.Environment
{
    /// <summary>
    /// Procedural closed-loop Formula 1-style Grand Prix circuit set along Abuja City Gate.
    /// The iconic Abuja City Gate monument (twin towers, flared buttresses, "YOU ARE WELCOME" beam,
    /// Coat of Arms crest, X-cables & suspended Nigerian flag, landscaped embankments & flagpoles)
    /// serves directly as the Start / Finish Line.
    /// </summary>
    public class CityGateF1TrackBuilder : MonoBehaviour
    {
        public static CityGateF1TrackBuilder Instance { get; private set; }

        public static readonly Vector3 CircuitOrigin = new Vector3(3200f, 0f, 0f);
        public const float TrackHalfWidth = 9.0f;   // 18m wide F1 asphalt
        public const float BarrierOffset = 10.6f;   // Solid Armco/concrete wall on both sides

        public Vector3[] CircuitPoints { get; private set; }
        public Vector3 StartGridCenter { get; private set; }
        public Quaternion StartGridRotation { get; private set; }
        public Vector3 FinishLinePosition { get; private set; }
        public float TotalCircuitLength { get; private set; }

        private GameObject circuitRoot;

        public static CityGateF1TrackBuilder EnsureBuilt()
        {
            if (Instance != null && Instance.circuitRoot != null)
                return Instance;

            GameObject go = GameObject.Find("CityGateF1TrackBuilder");
            if (go == null)
                go = new GameObject("CityGateF1TrackBuilder");

            Instance = go.GetComponent<CityGateF1TrackBuilder>() ?? go.AddComponent<CityGateF1TrackBuilder>();
            Instance.BuildCircuit();
            return Instance;
        }

        public void BuildCircuit()
        {
            if (circuitRoot != null)
                return;

            circuitRoot = new GameObject("CityGateF1Circuit");
            circuitRoot.transform.SetParent(transform, false);
            circuitRoot.transform.position = CircuitOrigin;

            // 1. Control points (clockwise F1 layout, City Gate Finish Line at local (0, 0, 0) heading +Z)
            Vector3[] ctrl =
            {
                new Vector3(   0f, 0f, -180f), // Approach to City Gate Straight
                new Vector3(   0f, 0f,    0f), // CITY GATE START / FINISH LINE
                new Vector3(   0f, 0f,  230f), // End of main straight / Turn 1 braking
                new Vector3(  85f, 0f,  360f), // Turn 1 Sweeper
                new Vector3( 250f, 0f,  390f), // Turn 2 Fast Apex
                new Vector3( 390f, 0f,  290f), // Turn 3 Hairpin Entry
                new Vector3( 340f, 0f,  130f), // Esses Part 1 (Left)
                new Vector3( 430f, 0f,   20f), // Esses Part 2 (Right)
                new Vector3( 360f, 0f, -160f), // Back Nitro Straight Entry
                new Vector3( 210f, 0f, -310f), // Stadium Bowl Sweeper
                new Vector3(  65f, 0f, -320f), // Final Corner Apex
                new Vector3(   5f, 0f, -260f)  // Final Corner Exit onto Main Straight
            };

            const int samplesPerSeg = 18;
            int totalSamples = ctrl.Length * samplesPerSeg;
            CircuitPoints = new Vector3[totalSamples];
            for (int s = 0; s < ctrl.Length; s++)
            {
                Vector3 p0 = ctrl[(s - 1 + ctrl.Length) % ctrl.Length];
                Vector3 p1 = ctrl[s];
                Vector3 p2 = ctrl[(s + 1) % ctrl.Length];
                Vector3 p3 = ctrl[(s + 2) % ctrl.Length];
                for (int j = 0; j < samplesPerSeg; j++)
                {
                    float t = j / (float)samplesPerSeg;
                    CircuitPoints[s * samplesPerSeg + j] = CircuitOrigin + CatmullRom(p0, p1, p2, p3, t);
                }
            }

            TotalCircuitLength = 0f;
            for (int i = 0; i < CircuitPoints.Length; i++)
                TotalCircuitLength += Vector3.Distance(CircuitPoints[i], CircuitPoints[(i + 1) % CircuitPoints.Length]);

            // Start Grid just behind City Gate Finish Line (local Z = -28m, facing +Z)
            FinishLinePosition = CircuitOrigin;
            StartGridCenter = CircuitOrigin + new Vector3(0f, 0.8f, -28f);
            StartGridRotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            // Materials
            Material asphaltMat = MakeMat(new Color(0.14f, 0.15f, 0.17f), 0.72f, 0.08f);
            Material kerbRedMat = MakeMat(new Color(0.86f, 0.12f, 0.14f), 0.35f, 0.02f);
            Material kerbWhiteMat = MakeMat(new Color(0.94f, 0.94f, 0.92f), 0.35f, 0.02f);
            Material barrierMat = MakeMat(new Color(0.74f, 0.76f, 0.80f), 0.48f, 0.35f);
            Material grassMat = MakeMat(new Color(0.24f, 0.44f, 0.18f), 0.15f, 0.0f);
            Material whiteConcreteMat = MakeMat(new Color(0.90f, 0.89f, 0.86f), 0.25f, 0.04f);
            Material naijaGreenMat = MakeMat(new Color(0.01f, 0.53f, 0.25f), 0.25f, 0.02f);

            // 2. Ground Plane (large lush Abuja grass & laterite infield so zero void)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "F1GroundPlane";
            ground.transform.SetParent(circuitRoot.transform, false);
            ground.transform.localPosition = new Vector3(200f, -0.55f, 20f);
            ground.transform.localScale = new Vector3(1350f, 1.0f, 1250f);
            ground.GetComponent<Renderer>().sharedMaterial = grassMat;

            // 3. Track Ribbon, Kerbs, Lane Lines & Solid Guardrails
            BuildTrackRibbonMesh(asphaltMat);
            BuildCheckeredFinishStrip(kerbWhiteMat, MakeMat(new Color(0.06f, 0.06f, 0.07f), 0.4f, 0.05f));
            BuildDashedCenterLine(kerbWhiteMat);
            BuildContinuousBarriers(barrierMat);
            BuildF1ApexKerbs(kerbRedMat, kerbWhiteMat);

            // 4. Abuja City Gate Monument directly over Finish Line (local 0, 0, 0)
            BuildAbujaCityGateFinishMonument(whiteConcreteMat, naijaGreenMat, kerbWhiteMat, grassMat);

            // 5. F1 Grandstands, Floodlight Towers & Trees around the circuit
            BuildGrandstandsAndScenery(whiteConcreteMat, naijaGreenMat, barrierMat);

            // 6. Asphalt-Style Jump Ramps & Nitro Bottle Pickups
            BuildRampsAndNitroPickups();
        }

        void BuildTrackRibbonMesh(Material asphaltMat)
        {
            int n = CircuitPoints.Length;
            var verts = new Vector3[(n + 1) * 2];
            var uvs = new Vector2[(n + 1) * 2];
            var tris = new int[n * 6];

            float distAccum = 0f;
            for (int i = 0; i <= n; i++)
            {
                int idx = i % n;
                Vector3 p = CircuitPoints[idx] - CircuitOrigin;
                Vector3 next = CircuitPoints[(idx + 1) % n] - CircuitOrigin;
                Vector3 prev = CircuitPoints[(idx - 1 + n) % n] - CircuitOrigin;
                Vector3 fwd = (next - prev).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                verts[i * 2] = p - right * TrackHalfWidth + Vector3.up * 0.04f;
                verts[i * 2 + 1] = p + right * TrackHalfWidth + Vector3.up * 0.04f;

                if (i > 0)
                    distAccum += Vector3.Distance(CircuitPoints[(i - 1) % n], CircuitPoints[idx]);
                uvs[i * 2] = new Vector2(0f, distAccum * 0.05f);
                uvs[i * 2 + 1] = new Vector2(1f, distAccum * 0.05f);

                if (i < n)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }

            Mesh mesh = new Mesh { name = "CityGateF1AsphaltMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject roadObj = new GameObject("F1AsphaltTrack");
            roadObj.transform.SetParent(circuitRoot.transform, false);
            roadObj.AddComponent<MeshFilter>().sharedMesh = mesh;
            roadObj.AddComponent<MeshRenderer>().sharedMaterial = asphaltMat;
            roadObj.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        void BuildCheckeredFinishStrip(Material whiteMat, Material blackMat)
        {
            GameObject strip = new GameObject("CityGateCheckeredFinishLine");
            strip.transform.SetParent(circuitRoot.transform, false);
            strip.transform.localPosition = new Vector3(0f, 0.06f, 0f);

            const int cols = 12;
            const int rows = 2;
            float cellW = (TrackHalfWidth * 2f) / cols;
            float cellL = 1.4f;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    GameObject tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.transform.SetParent(strip.transform, false);
                    tile.transform.localPosition = new Vector3(-TrackHalfWidth + (c + 0.5f) * cellW, 0f, (r - 0.5f) * cellL);
                    tile.transform.localScale = new Vector3(cellW, 0.03f, cellL);
                    DestroyImmediate(tile.GetComponent<Collider>());
                    tile.GetComponent<Renderer>().sharedMaterial = ((r + c) % 2 == 0) ? whiteMat : blackMat;
                }
            }

            // Starting grid slots behind the City Gate
            for (int slot = 0; slot < 6; slot++)
            {
                float x = (slot % 2 == 0) ? -3.4f : 3.4f;
                float z = -22f - (slot / 2) * 8.5f;
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(strip.transform, false);
                box.transform.localPosition = new Vector3(x, 0f, z);
                box.transform.localScale = new Vector3(2.4f, 0.03f, 0.45f);
                DestroyImmediate(box.GetComponent<Collider>());
                box.GetComponent<Renderer>().sharedMaterial = whiteMat;
            }
        }

        void BuildDashedCenterLine(Material whiteMat)
        {
            GameObject lines = new GameObject("F1DashedCenterLine");
            lines.transform.SetParent(circuitRoot.transform, false);
            int n = CircuitPoints.Length;
            for (int i = 0; i < n; i += 2)
            {
                Vector3 p = CircuitPoints[i] - CircuitOrigin;
                Vector3 next = CircuitPoints[(i + 1) % n] - CircuitOrigin;
                Vector3 dir = next - p;
                if (dir.sqrMagnitude < 0.01f) continue;
                GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.transform.SetParent(lines.transform, false);
                dash.transform.localPosition = p + Vector3.up * 0.055f;
                dash.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                dash.transform.localScale = new Vector3(0.28f, 0.02f, dir.magnitude * 0.65f);
                DestroyImmediate(dash.GetComponent<Collider>());
                dash.GetComponent<Renderer>().sharedMaterial = whiteMat;
            }
        }

        void BuildContinuousBarriers(Material barrierMat)
        {
            int n = CircuitPoints.Length;
            BuildBarrierSide("F1Barrier_Left", -BarrierOffset, barrierMat, n);
            BuildBarrierSide("F1Barrier_Right", BarrierOffset, barrierMat, n);
        }

        void BuildBarrierSide(string name, float offset, Material mat, int n)
        {
            var verts = new Vector3[(n + 1) * 4];
            var tris = new int[n * 12];
            const float wallH = 1.35f;
            const float wallThick = 0.45f;
            float sign = Mathf.Sign(offset);

            for (int i = 0; i <= n; i++)
            {
                int idx = i % n;
                Vector3 p = CircuitPoints[idx] - CircuitOrigin;
                Vector3 next = CircuitPoints[(idx + 1) % n] - CircuitOrigin;
                Vector3 prev = CircuitPoints[(idx - 1 + n) % n] - CircuitOrigin;
                Vector3 fwd = (next - prev).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                Vector3 innerBase = p + right * offset;
                Vector3 outerBase = p + right * (offset + sign * wallThick);

                int v = i * 4;
                verts[v] = innerBase;
                verts[v + 1] = innerBase + Vector3.up * wallH;
                verts[v + 2] = outerBase + Vector3.up * wallH;
                verts[v + 3] = outerBase;

                if (i < n)
                {
                    int b = i * 4;
                    int t = i * 12;
                    if (sign > 0f)
                    {
                        // Right barrier: inner face looks -X (toward track)
                        tris[t] = b; tris[t + 1] = b + 4; tris[t + 2] = b + 1;
                        tris[t + 3] = b + 1; tris[t + 4] = b + 4; tris[t + 5] = b + 5;
                        // Top face
                        tris[t + 6] = b + 1; tris[t + 7] = b + 5; tris[t + 8] = b + 2;
                        tris[t + 9] = b + 2; tris[t + 10] = b + 5; tris[t + 11] = b + 6;
                    }
                    else
                    {
                        // Left barrier: inner face looks +X (toward track)
                        tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 4;
                        tris[t + 3] = b + 1; tris[t + 4] = b + 5; tris[t + 5] = b + 4;
                        // Top face
                        tris[t + 6] = b + 1; tris[t + 7] = b + 2; tris[t + 8] = b + 5;
                        tris[t + 9] = b + 2; tris[t + 10] = b + 6; tris[t + 11] = b + 5;
                    }
                }
            }

            Mesh m = new Mesh { name = name };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();

            GameObject wall = new GameObject(name);
            wall.transform.SetParent(circuitRoot.transform, false);
            wall.AddComponent<MeshFilter>().sharedMesh = m;
            wall.AddComponent<MeshRenderer>().sharedMaterial = mat;
            wall.AddComponent<MeshCollider>().sharedMesh = m;
        }

        void BuildF1ApexKerbs(Material redMat, Material whiteMat)
        {
            GameObject kerbsParent = new GameObject("F1ApexKerbs");
            kerbsParent.transform.SetParent(circuitRoot.transform, false);

            int n = CircuitPoints.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = CircuitPoints[i] - CircuitOrigin;
                Vector3 next = CircuitPoints[(i + 1) % n] - CircuitOrigin;
                Vector3 prev = CircuitPoints[(i - 1 + n) % n] - CircuitOrigin;
                Vector3 d1 = (p - prev).normalized;
                Vector3 d2 = (next - p).normalized;
                float turnAngle = Vector3.SignedAngle(d1, d2, Vector3.up);
                if (Mathf.Abs(turnAngle) < 2.2f)
                    continue;

                Vector3 right = Vector3.Cross(Vector3.up, d2).normalized;
                float sideSign = turnAngle > 0f ? 1f : -1f; // Apex side
                Vector3 kerbPos = p + right * (sideSign * (TrackHalfWidth + 0.55f)) + Vector3.up * 0.07f;

                GameObject k = GameObject.CreatePrimitive(PrimitiveType.Cube);
                k.transform.SetParent(kerbsParent.transform, false);
                k.transform.localPosition = kerbPos;
                k.transform.localRotation = Quaternion.LookRotation(d2, Vector3.up);
                k.transform.localScale = new Vector3(1.1f, 0.08f, Vector3.Distance(p, next) * 0.95f);
                DestroyImmediate(k.GetComponent<Collider>());
                k.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? redMat : whiteMat;
            }
        }

        void BuildAbujaCityGateFinishMonument(Material whiteMat, Material greenMat, Material emblemWhiteMat, Material grassMat)
        {
            GameObject gate = new GameObject("AbujaCityGate_FinishLine");
            gate.transform.SetParent(circuitRoot.transform, false);
            gate.transform.localPosition = Vector3.zero;

            Material darkTextMat = MakeMat(new Color(0.16f, 0.14f, 0.13f), 0.2f, 0.1f);
            Material steelCableMat = MakeMat(new Color(0.55f, 0.58f, 0.62f), 0.7f, 0.8f);
            Material goldMat = MakeMat(new Color(0.88f, 0.70f, 0.22f), 0.6f, 0.7f);
            Material redMat = MakeMat(new Color(0.75f, 0.12f, 0.14f), 0.3f, 0.05f);

            // Twin Towers straddling the 18m highway at X = -12.8m and +12.8m
            for (int side = -1; side <= 1; side += 2)
            {
                float tx = side * 12.8f;

                // Stepped Plinth Base
                MakePart(gate.transform, "TowerPlinth", PrimitiveType.Cube, new Vector3(tx, 0.75f, 0f), new Vector3(5.6f, 1.5f, 5.4f), Quaternion.identity, whiteMat);

                // Main Vertical Tower Shaft (24m tall)
                MakePart(gate.transform, "TowerShaft", PrimitiveType.Cube, new Vector3(tx, 12.5f, 0f), new Vector3(3.4f, 25f, 3.8f), Quaternion.identity, whiteMat);

                // Flared Outer Buttress (characteristic Abuja City Gate angled wing)
                MakePart(gate.transform, "TowerButtressWing", PrimitiveType.Cube, new Vector3(tx + side * 3.8f, 4.8f, 0f), new Vector3(5.8f, 10.6f, 3.1f), Quaternion.Euler(0f, 0f, side * 26f), whiteMat);

                // Vertical Front/Back Buttress Ribs
                MakePart(gate.transform, "ButtressRib", PrimitiveType.Cube, new Vector3(tx + side * 1.4f, 5.4f, 0f), new Vector3(2.2f, 10.8f, 4.4f), Quaternion.identity, whiteMat);

                // Landscaped Green Embankment & Retaining Wall flanking the gate (matching photo)
                MakePart(gate.transform, "GreenEmbankment", PrimitiveType.Cube, new Vector3(tx + side * 14.0f, 1.0f, 0f), new Vector3(18f, 2.0f, 42f), Quaternion.identity, grassMat);
                MakePart(gate.transform, "RetainingWall", PrimitiveType.Cube, new Vector3(tx + side * 23.2f, 1.5f, 0f), new Vector3(0.6f, 3.0f, 42f), Quaternion.identity, whiteMat);

                // Row of 8 Nigerian Flagpoles on each embankment
                for (int f = 0; f < 8; f++)
                {
                    float fz = -18f + f * 5.2f;
                    float fx = tx + side * 21.5f;
                    MakePart(gate.transform, "Flagpole", PrimitiveType.Cylinder, new Vector3(fx, 5.5f, fz), new Vector3(0.14f, 4.2f, 0.14f), Quaternion.identity, steelCableMat);
                    MakeNigerianFlag(gate.transform, new Vector3(fx + side * -0.95f, 8.8f, fz), 1.9f, 1.25f, greenMat, emblemWhiteMat);
                }

                // Curved Roadside Streetlamps
                for (int l = -1; l <= 1; l += 2)
                {
                    float lz = l * 14f;
                    MakePart(gate.transform, "LampPost", PrimitiveType.Cylinder, new Vector3(tx - side * 1.5f, 3.8f, lz), new Vector3(0.18f, 3.8f, 0.18f), Quaternion.identity, steelCableMat);
                    MakePart(gate.transform, "LampArm", PrimitiveType.Cube, new Vector3(tx - side * 2.7f, 7.5f, lz), new Vector3(2.4f, 0.15f, 0.22f), Quaternion.identity, steelCableMat);
                }
            }

            // Thick Horizontal Overhead Lintel Beam ("YOU ARE WELCOME" + Coat of Arms)
            MakePart(gate.transform, "CityGateOverheadBeam", PrimitiveType.Cube, new Vector3(0f, 11.4f, 0f), new Vector3(24.5f, 3.4f, 3.2f), Quaternion.identity, whiteMat);

            // Coat of Arms Crest + "YOU ARE   WELCOME" on both faces (-Z approach & +Z exit)
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float faceZ = dir * 1.66f;
                Quaternion rot = dir < 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

                // Coat of Arms Shield Emblem
                MakePart(gate.transform, "CoatOfArmsShield", PrimitiveType.Cube, new Vector3(0f, 11.65f, faceZ), new Vector3(1.9f, 1.9f, 0.14f), rot, darkTextMat);
                MakePart(gate.transform, "CoatOfArmsEagle", PrimitiveType.Cube, new Vector3(0f, 12.75f, faceZ), new Vector3(1.4f, 0.45f, 0.14f), rot, redMat);
                MakePart(gate.transform, "CoatOfArmsScroll", PrimitiveType.Cube, new Vector3(0f, 10.55f, faceZ), new Vector3(2.8f, 0.36f, 0.14f), rot, goldMat);

                // "YOU ARE" & "WELCOME" 3D Text
                AddGateText(gate.transform, "YOU ARE", new Vector3(-4.8f, 11.15f, faceZ + dir * 0.05f), rot, 0.16f);
                AddGateText(gate.transform, "WELCOME", new Vector3(4.9f, 11.15f, faceZ + dir * 0.05f), rot, 0.16f);
            }

            // X-Crossed Suspension Cables & Suspended Nigerian Flag between upper towers
            MakeCable(gate.transform, new Vector3(-11.1f, 22.8f, 0f), new Vector3(11.1f, 15.8f, 0f), steelCableMat);
            MakeCable(gate.transform, new Vector3(-11.1f, 15.8f, 0f), new Vector3(11.1f, 22.8f, 0f), steelCableMat);
            MakeNigerianFlag(gate.transform, new Vector3(0f, 19.3f, 0f), 3.6f, 2.5f, greenMat, emblemWhiteMat);
        }

        void AddGateText(Transform parent, string text, Vector3 localPos, Quaternion localRot, float charSize)
        {
            GameObject go = new GameObject("GateText_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = charSize;
            tm.fontSize = 64;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.18f, 0.16f, 0.14f);
        }

        void MakeNigerianFlag(Transform parent, Vector3 localPos, float width, float height, Material greenMat, Material whiteMat)
        {
            GameObject flag = new GameObject("NigerianFlag");
            flag.transform.SetParent(parent, false);
            flag.transform.localPosition = localPos;
            float stripeW = width / 3f;
            MakePart(flag.transform, "FlagG1", PrimitiveType.Cube, new Vector3(-stripeW, 0f, 0f), new Vector3(stripeW, height, 0.10f), Quaternion.identity, greenMat);
            MakePart(flag.transform, "FlagW", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(stripeW, height, 0.10f), Quaternion.identity, whiteMat);
            MakePart(flag.transform, "FlagG2", PrimitiveType.Cube, new Vector3(stripeW, 0f, 0f), new Vector3(stripeW, height, 0.10f), Quaternion.identity, greenMat);
        }

        void MakeCable(Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            float len = dir.magnitude;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            MakePart(parent, "TowerCable", PrimitiveType.Cylinder, mid, new Vector3(0.12f, len * 0.5f, 0.12f), rot, mat);
        }

        void BuildGrandstandsAndScenery(Material whiteMat, Material greenMat, Material steelMat)
        {
            GameObject props = new GameObject("F1GrandstandsAndLights");
            props.transform.SetParent(circuitRoot.transform, false);

            Material woodMat = MakeMat(new Color(0.36f, 0.23f, 0.13f), 0.18f, 0.02f);
            Material woodDarkMat = MakeMat(new Color(0.24f, 0.15f, 0.09f), 0.15f, 0.02f);
            Material canopyMat = MakeMat(new Color(0.184f, 0.42f, 1.0f), 0.45f, 0.2f);
            Material treeTrunkMat = MakeMat(new Color(0.32f, 0.22f, 0.14f), 0.1f, 0f);

            Texture2D nnpcTex = Resources.Load<Texture2D>("Graffiti/graffiti_nnpc");
            Texture2D innosonTex = Resources.Load<Texture2D>("Graffiti/graffiti_innoson");
            Material nnpcMat = MakeTexturedMat(nnpcTex, new Color(0.05f, 0.45f, 0.20f));
            Material innosonMat = MakeTexturedMat(innosonTex, new Color(0.10f, 0.35f, 0.65f));

            // Main Straight Wooden Cheering Grandstands with NNPC & Innoson Motors Graffiti
            for (int side = -1; side <= 1; side += 2)
            {
                for (int g = 0; g < 2; g++)
                {
                    float gz = -85f + g * 165f; // Before and after City Gate
                    if (Mathf.Abs(gz) < 35f) continue;
                    Vector3 gPos = new Vector3(side * 22f, 0f, gz);

                    // Wooden cheering structure + stepped bleacher tiers
                    MakePart(props.transform, "GrandstandWoodBase", PrimitiveType.Cube, gPos + new Vector3(0f, 2.8f, 0f), new Vector3(8f, 5.6f, 52f), Quaternion.identity, woodMat);
                    for (int tier = 0; tier < 3; tier++)
                    {
                        MakePart(props.transform, $"WoodTier_{tier}", PrimitiveType.Cube, gPos + new Vector3(side * (-2.2f + tier * 1.8f), 1.6f + tier * 1.4f, 0f), new Vector3(2.2f, 0.8f, 50f), Quaternion.identity, woodDarkMat);
                    }
                    MakePart(props.transform, "GrandstandRoof", PrimitiveType.Cube, gPos + new Vector3(-side * 1.5f, 6.8f, 0f), new Vector3(11f, 0.5f, 54f), Quaternion.Euler(0f, 0f, side * -8f), canopyMat);

                    // Graffiti Mural Panels on the track-facing side of the wooden structure
                    Material muralMat = ((side + g) % 2 == 0) ? nnpcMat : innosonMat;
                    float faceX = side * 17.92f;
                    Quaternion faceRot = Quaternion.Euler(0f, side < 0 ? -90f : 90f, 0f);
                    MakePart(props.transform, "GraffitiMural_A", PrimitiveType.Quad, new Vector3(faceX, 2.8f, gz - 12f), new Vector3(18f, 4.6f, 1f), faceRot, muralMat);
                    Material muralMatB = ((side + g) % 2 == 0) ? innosonMat : nnpcMat;
                    MakePart(props.transform, "GraffitiMural_B", PrimitiveType.Quad, new Vector3(faceX, 2.8f, gz + 12f), new Vector3(18f, 4.6f, 1f), faceRot, muralMatB);

                    // Also paint graffiti on the approach-facing end wall of the grandstand
                    MakePart(props.transform, "GraffitiEndWall", PrimitiveType.Quad, gPos + new Vector3(0f, 2.8f, -26.08f), new Vector3(7.6f, 4.6f, 1f), Quaternion.identity, muralMat);
                }
            }

            // Perimeter Floodlights & Trees every 12 spline samples
            for (int i = 0; i < CircuitPoints.Length; i += 12)
            {
                Vector3 p = CircuitPoints[i] - CircuitOrigin;
                Vector3 next = CircuitPoints[(i + 1) % CircuitPoints.Length] - CircuitOrigin;
                Vector3 fwd = (next - p).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                if (Mathf.Abs(p.x) < 32f && Mathf.Abs(p.z) < 32f)
                    continue; // Keep City Gate area uncluttered

                // Floodlight tower on outside
                Vector3 polePos = p + right * 14.5f;
                MakePart(props.transform, "F1FloodPole", PrimitiveType.Cylinder, polePos + Vector3.up * 7f, new Vector3(0.32f, 7f, 0.32f), Quaternion.identity, steelMat);
                MakePart(props.transform, "F1FloodHead", PrimitiveType.Cube, polePos + Vector3.up * 14.2f, new Vector3(2.4f, 0.8f, 0.6f), Quaternion.LookRotation(-right, Vector3.up), whiteMat);

                // Abuja tree on inside
                Vector3 treePos = p - right * 16.5f;
                MakePart(props.transform, "TreeTrunk", PrimitiveType.Cylinder, treePos + Vector3.up * 2.2f, new Vector3(0.45f, 2.2f, 0.45f), Quaternion.identity, treeTrunkMat);
                MakePart(props.transform, "TreeCanopy", PrimitiveType.Sphere, treePos + Vector3.up * 5.2f, new Vector3(4.5f, 3.6f, 4.5f), Quaternion.identity, greenMat);
            }
        }

        void BuildRampsAndNitroPickups()
        {
            GameObject extras = new GameObject("F1RampsAndNitro");
            extras.transform.SetParent(circuitRoot.transform, false);

            Material rampMat = MakeMat(new Color(0.16f, 0.18f, 0.24f), 0.55f, 0.25f);
            Material rampGlowMat = MakeMat(new Color(0.0f, 0.88f, 1.0f), 0.8f, 0.1f);
            if (rampGlowMat.HasProperty("_EmissionColor"))
            {
                rampGlowMat.EnableKeyword("_EMISSION");
                rampGlowMat.SetColor("_EmissionColor", new Color(0.0f, 1.8f, 2.4f));
            }
            Material cyanNitroMat = MakeMat(new Color(0.05f, 0.82f, 1.0f), 0.9f, 0.3f);
            if (cyanNitroMat.HasProperty("_EmissionColor"))
            {
                cyanNitroMat.EnableKeyword("_EMISSION");
                cyanNitroMat.SetColor("_EmissionColor", new Color(0.1f, 1.6f, 2.4f));
            }
            Material goldNitroMat = MakeMat(new Color(1.0f, 0.78f, 0.08f), 0.9f, 0.4f);
            if (goldNitroMat.HasProperty("_EmissionColor"))
            {
                goldNitroMat.EnableKeyword("_EMISSION");
                goldNitroMat.SetColor("_EmissionColor", new Color(2.2f, 1.5f, 0.1f));
            }

            // Place 3 Asphalt-style jump ramps along straightaways
            int[] rampIndices = { 28, 124, 182 };
            foreach (int rIdx in rampIndices)
            {
                if (rIdx >= CircuitPoints.Length) continue;
                Vector3 p = CircuitPoints[rIdx] - CircuitOrigin;
                Vector3 next = CircuitPoints[(rIdx + 1) % CircuitPoints.Length] - CircuitOrigin;
                Vector3 fwd = (next - p).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float laneX = (rIdx % 2 == 0) ? 4.2f : -4.2f;

                GameObject ramp = new GameObject("AsphaltJumpRamp");
                ramp.transform.SetParent(extras.transform, false);
                ramp.transform.localPosition = p + right * laneX + Vector3.up * 0.65f;
                ramp.transform.localRotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(-14f, 0f, 0f);

                GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                deck.transform.SetParent(ramp.transform, false);
                deck.transform.localScale = new Vector3(4.6f, 0.45f, 9.5f);
                deck.GetComponent<Renderer>().sharedMaterial = rampMat;

                GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.transform.SetParent(ramp.transform, false);
                strip.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                strip.transform.localScale = new Vector3(3.8f, 0.06f, 8.8f);
                DestroyImmediate(strip.GetComponent<Collider>());
                strip.GetComponent<Renderer>().sharedMaterial = rampGlowMat;

                GameObject trig = new GameObject("RampTrigger");
                trig.transform.SetParent(ramp.transform, false);
                trig.transform.localPosition = new Vector3(0f, 0.9f, 2.2f);
                BoxCollider bc = trig.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(4.6f, 2.2f, 4.5f);
                trig.AddComponent<AbujaRush.Racing.AbujaRampTrigger>();
            }

            // Place glowing Nitro bottles around the circuit
            for (int i = 14; i < CircuitPoints.Length - 8; i += 16)
            {
                Vector3 p = CircuitPoints[i] - CircuitOrigin;
                Vector3 next = CircuitPoints[(i + 1) % CircuitPoints.Length] - CircuitOrigin;
                Vector3 fwd = (next - p).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                bool isGold = (i % 32 == 14);
                float offset = ((i / 16) % 2 == 0) ? -3.2f : 3.2f;

                GameObject bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bottle.name = isGold ? "NitroBottle_Gold" : "NitroBottle_Blue";
                bottle.transform.SetParent(extras.transform, false);
                bottle.transform.localPosition = p + right * offset + Vector3.up * 1.15f;
                bottle.transform.localScale = new Vector3(0.85f, 0.95f, 0.85f);
                Collider col = bottle.GetComponent<Collider>();
                col.isTrigger = true;
                bottle.GetComponent<Renderer>().sharedMaterial = isGold ? goldNitroMat : cyanNitroMat;
                var pickup = bottle.AddComponent<AbujaRush.Racing.AbujaNitroPickup>();
                pickup.isFullGoldBottle = isGold;
            }
        }

        static GameObject MakePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static Material MakeTexturedMat(Texture2D tex, Color fallback)
        {
            Material m = MakeMat(tex != null ? Color.white : fallback, 0.25f, 0.05f);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            }
            return m;
        }

        static Material MakeMat(Color c, float smoothness, float metallic)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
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
    }
}
