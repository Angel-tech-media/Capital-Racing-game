using UnityEngine;
using UnityEngine.Rendering;

public class SupercarRig
{
    public Transform scaleNormalizer;
    public Transform stuntVisualRoot;
    public Renderer mainChassisRenderer;
    public Renderer stripeRenderer;
    public Renderer ledTailLightBarRenderer;
    public Transform leftExhaustFlame;
    public Transform rightExhaustFlame;
    public Transform shockwaveAuraTransform;
    public Transform[] wheelSpinTransforms;
    public Transform[] frontWheelSteerPivots;
    public Light nitroLight;
    public Light underglowLight;
    public Light headlightL;
    public Light headlightR;
    public Light tailLightSource;
    public TrailRenderer leftWindTrail;
    public TrailRenderer rightWindTrail;
    public TrailRenderer leftSkidTrail;
    public TrailRenderer rightSkidTrail;
    public ParticleSystem driftSmokeSystem;
    public Material exhaustFlameMat;
}

public static class SupercarMeshBuilder
{
    private static Mesh cachedHullMesh;
    private static Mesh cachedCanopyMesh;
    private static Material cachedSkidMat;
    private static Material cachedSmokeMat;

    public static SupercarRig Build(Transform parentCar, Color bodyColor, Color stripeColor, Color underglowColor, bool isPlayer)
    {
        // Hide default primitive renderer on root collider object
        Renderer rootRenderer = parentCar.GetComponent<Renderer>();
        if (rootRenderer != null)
            rootRenderer.enabled = false;

        foreach (Transform child in parentCar)
        {
            if (child.name.Contains("Wheel") || child.name.StartsWith("Nitro"))
            {
                Renderer r = child.GetComponent<Renderer>();
                if (r != null)
                    r.enabled = false;
            }
        }

        Transform oldNorm = parentCar.Find("ScaleNormalizer");
        if (oldNorm != null)
            Object.Destroy(oldNorm.gameObject);

        Vector3 pScale = parentCar.localScale;
        GameObject normObj = new GameObject("ScaleNormalizer");
        normObj.transform.SetParent(parentCar, false);
        normObj.transform.localPosition = Vector3.zero;
        normObj.transform.localRotation = Quaternion.identity;
        normObj.transform.localScale = new Vector3(
            1f / Mathf.Max(0.01f, pScale.x),
            1f / Mathf.Max(0.01f, pScale.y),
            1f / Mathf.Max(0.01f, pScale.z)
        );

        GameObject bodyRoot = new GameObject("AsphaltSupercarBody");
        bodyRoot.transform.SetParent(normObj.transform, false);
        bodyRoot.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        bodyRoot.transform.localRotation = Quaternion.identity;
        bodyRoot.transform.localScale = Vector3.one;

        Material paintMat = CreateMaterial(bodyColor, bodyColor * 0.14f, 0.94f, 0.72f);
        Material carbonMat = CreateMaterial(new Color(0.09f, 0.10f, 0.12f), Color.black, 0.70f, 0.45f);
        Material canopyGlassMat = CreateMaterial(new Color(0.04f, 0.08f, 0.14f), new Color(0.02f, 0.10f, 0.20f), 0.98f, 0.90f);
        Material stripeMat = CreateMaterial(stripeColor, stripeColor * 0.25f, 0.90f, 0.80f);
        Material drlHeadlightMat = CreateMaterial(new Color(0.75f, 0.98f, 1f), new Color(1.4f, 2.8f, 3.6f), 0.96f, 0.2f);
        Material taillightMat = CreateMaterial(new Color(1f, 0.08f, 0.12f), new Color(3.2f, 0.18f, 0.22f), 0.96f, 0.2f);
        Material rimMat = CreateMaterial(new Color(0.88f, 0.78f, 0.34f), Color.black, 0.92f, 0.90f);
        Material caliperMat = CreateMaterial(new Color(0.92f, 0.12f, 0.12f), Color.black, 0.65f, 0.35f);
        Material exhaustFlameMat = CreateMaterial(new Color(0.12f, 0.88f, 1f, 0.95f), new Color(0.4f, 2.4f, 3.8f), 0.95f, 0.1f);

        SupercarRig rig = new SupercarRig
        {
            scaleNormalizer = normObj.transform,
            stuntVisualRoot = bodyRoot.transform,
            exhaustFlameMat = exhaustFlameMat
        };

        // 1. Sculpted Aerodynamic Hypercar Hull Mesh
        EnsureMeshes();
        GameObject hullObj = CreateMeshPart(bodyRoot.transform, "MainChassis", cachedHullMesh, paintMat);
        rig.mainChassisRenderer = hullObj.GetComponent<Renderer>();

        // 2. Swept Fastback Glass Canopy Mesh
        CreateMeshPart(bodyRoot.transform, "CockpitCanopy", cachedCanopyMesh, canopyGlassMat);

        // 3. Center Racing Livery Stripe & Hood Vent
        GameObject stripeObj = CreatePrimitiveVisual(bodyRoot.transform, "CenterRacingStripe", PrimitiveType.Cube, new Vector3(0f, 0.31f, 0.45f), new Vector3(0.24f, 0.04f, 2.85f), Quaternion.Euler(2.5f, 0f, 0f), stripeMat);
        rig.stripeRenderer = stripeObj.GetComponent<Renderer>();
        CreatePrimitiveVisual(bodyRoot.transform, "CarbonHoodScoop", PrimitiveType.Cube, new Vector3(0f, 0.28f, 1.25f), new Vector3(0.56f, 0.06f, 0.55f), Quaternion.Euler(5f, 0f, 0f), carbonMat);

        // 4. Carbon Aero Splitter, Side Skirts & Rear Diffuser
        CreatePrimitiveVisual(bodyRoot.transform, "AeroSplitterFront", PrimitiveType.Cube, new Vector3(0f, -0.25f, 1.92f), new Vector3(1.98f, 0.08f, 0.72f), Quaternion.identity, carbonMat);
        CreatePrimitiveVisual(bodyRoot.transform, "AeroSkirtL", PrimitiveType.Cube, new Vector3(-0.98f, -0.24f, 0f), new Vector3(0.10f, 0.09f, 2.55f), Quaternion.identity, carbonMat);
        CreatePrimitiveVisual(bodyRoot.transform, "AeroSkirtR", PrimitiveType.Cube, new Vector3(0.98f, -0.24f, 0f), new Vector3(0.10f, 0.09f, 2.55f), Quaternion.identity, carbonMat);
        CreatePrimitiveVisual(bodyRoot.transform, "RearDiffuser", PrimitiveType.Cube, new Vector3(0f, -0.21f, -2.08f), new Vector3(1.76f, 0.16f, 0.34f), Quaternion.Euler(-12f, 0f, 0f), carbonMat);

        // 5. Rear GT Carbon Wing & Endplates
        CreatePrimitiveVisual(bodyRoot.transform, "SpoilerStrutL", PrimitiveType.Cube, new Vector3(-0.52f, 0.50f, -1.86f), new Vector3(0.06f, 0.38f, 0.22f), Quaternion.Euler(-12f, 0f, 0f), carbonMat);
        CreatePrimitiveVisual(bodyRoot.transform, "SpoilerStrutR", PrimitiveType.Cube, new Vector3(0.52f, 0.50f, -1.86f), new Vector3(0.06f, 0.38f, 0.22f), Quaternion.Euler(-12f, 0f, 0f), carbonMat);
        CreatePrimitiveVisual(bodyRoot.transform, "SpoilerWingBlade", PrimitiveType.Cube, new Vector3(0f, 0.69f, -1.94f), new Vector3(1.92f, 0.06f, 0.34f), Quaternion.Euler(6f, 0f, 0f), carbonMat);
        CreatePrimitiveVisual(bodyRoot.transform, "SpoilerEndplateL", PrimitiveType.Cube, new Vector3(-0.96f, 0.69f, -1.94f), new Vector3(0.04f, 0.22f, 0.42f), Quaternion.identity, paintMat);
        CreatePrimitiveVisual(bodyRoot.transform, "SpoilerEndplateR", PrimitiveType.Cube, new Vector3(0.96f, 0.69f, -1.94f), new Vector3(0.04f, 0.22f, 0.42f), Quaternion.identity, paintMat);

        // 6. Slanted HDR LED DRL Headlights & Full-Width LED Taillight Bar
        CreatePrimitiveVisual(bodyRoot.transform, "LED_DRL_L", PrimitiveType.Cube, new Vector3(-0.68f, 0.04f, 2.04f), new Vector3(0.42f, 0.08f, 0.14f), Quaternion.Euler(8f, -18f, -12f), drlHeadlightMat);
        CreatePrimitiveVisual(bodyRoot.transform, "LED_DRL_R", PrimitiveType.Cube, new Vector3(0.68f, 0.04f, 2.04f), new Vector3(0.42f, 0.08f, 0.14f), Quaternion.Euler(8f, 18f, 12f), drlHeadlightMat);

        GameObject tailBar = CreatePrimitiveVisual(bodyRoot.transform, "LEDTaillightBar", PrimitiveType.Cube, new Vector3(0f, 0.18f, -2.18f), new Vector3(1.74f, 0.10f, 0.06f), Quaternion.identity, taillightMat);
        rig.ledTailLightBarRenderer = tailBar.GetComponent<Renderer>();

        // Quad exhaust tips
        CreatePrimitiveVisual(bodyRoot.transform, "ExhaustPipe_L", PrimitiveType.Cylinder, new Vector3(-0.48f, -0.14f, -2.18f), new Vector3(0.16f, 0.12f, 0.16f), Quaternion.Euler(90f, 0f, 0f), rimMat);
        CreatePrimitiveVisual(bodyRoot.transform, "ExhaustPipe_R", PrimitiveType.Cylinder, new Vector3(0.48f, -0.14f, -2.18f), new Vector3(0.16f, 0.12f, 0.16f), Quaternion.Euler(90f, 0f, 0f), rimMat);

        // 7. Four Round Supercar Wheels with Front Steering Knuckles & Brake Calipers
        Vector3[] wheelLocalPositions =
        {
            new Vector3(-0.90f, -0.22f, 1.32f),  // Front Left
            new Vector3(0.90f, -0.22f, 1.32f),   // Front Right
            new Vector3(-0.92f, -0.22f, -1.32f), // Rear Left
            new Vector3(0.92f, -0.22f, -1.32f)   // Rear Right
        };

        rig.wheelSpinTransforms = new Transform[4];
        rig.frontWheelSteerPivots = new Transform[2];

        for (int i = 0; i < 4; i++)
        {
            Transform parentForWheel = bodyRoot.transform;
            Vector3 wheelOffset = wheelLocalPositions[i];

            if (i < 2)
            {
                GameObject steerPivot = new GameObject($"FrontSteerPivot_{i}");
                steerPivot.transform.SetParent(bodyRoot.transform, false);
                steerPivot.transform.localPosition = wheelOffset;
                rig.frontWheelSteerPivots[i] = steerPivot.transform;
                parentForWheel = steerPivot.transform;
                wheelOffset = Vector3.zero;
            }

            GameObject spinHub = new GameObject($"WheelSpin_{i}");
            spinHub.transform.SetParent(parentForWheel, false);
            spinHub.transform.localPosition = wheelOffset;
            rig.wheelSpinTransforms[i] = spinHub.transform;

            CreatePrimitiveVisual(spinHub.transform, "TireRubber", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.68f, 0.14f, 0.68f), Quaternion.Euler(0f, 0f, 90f), carbonMat);
            CreatePrimitiveVisual(spinHub.transform, "AlloyHub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.46f, 0.15f, 0.46f), Quaternion.Euler(0f, 0f, 90f), rimMat);
            CreatePrimitiveVisual(spinHub.transform, "SpokeBarA", PrimitiveType.Cube, Vector3.zero, new Vector3(0.32f, 0.08f, 0.42f), Quaternion.identity, carbonMat);
            CreatePrimitiveVisual(spinHub.transform, "SpokeBarB", PrimitiveType.Cube, Vector3.zero, new Vector3(0.32f, 0.42f, 0.08f), Quaternion.identity, carbonMat);

            float caliperX = (i % 2 == 0) ? 0.04f : -0.04f;
            CreatePrimitiveVisual(parentForWheel, $"Caliper_{i}", PrimitiveType.Cube, wheelOffset + new Vector3(caliperX, 0.06f, -0.14f), new Vector3(0.10f, 0.18f, 0.16f), Quaternion.identity, caliperMat);
        }

        // 8. Twin Nitro Exhaust Thruster Cones
        GameObject flameL = CreatePrimitiveVisual(bodyRoot.transform, "NitroFlame_L", PrimitiveType.Cylinder, new Vector3(-0.48f, -0.14f, -2.42f), Vector3.zero, Quaternion.Euler(90f, 0f, 0f), exhaustFlameMat);
        rig.leftExhaustFlame = flameL.transform;

        GameObject flameR = CreatePrimitiveVisual(bodyRoot.transform, "NitroFlame_R", PrimitiveType.Cylinder, new Vector3(0.48f, -0.14f, -2.42f), Vector3.zero, Quaternion.Euler(90f, 0f, 0f), exhaustFlameMat);
        rig.rightExhaustFlame = flameR.transform;

        // 9. Neon Underglow
        GameObject ugObj = new GameObject("UnderglowLight");
        ugObj.transform.SetParent(bodyRoot.transform, false);
        ugObj.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        Light ug = ugObj.AddComponent<Light>();
        ug.type = LightType.Point;
        ug.color = underglowColor;
        ug.range = 6.5f;
        ug.intensity = isPlayer ? 3.2f : 2.2f;
        rig.underglowLight = ug;

        // 10. Dual Spot Headlights
        GameObject hlObj = new GameObject("Headlight_L");
        hlObj.transform.SetParent(bodyRoot.transform, false);
        hlObj.transform.localPosition = new Vector3(-0.68f, 0.06f, 2.15f);
        hlObj.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
        Light hl = hlObj.AddComponent<Light>();
        hl.type = LightType.Spot;
        hl.range = isPlayer ? 65f : 42f;
        hl.spotAngle = 62f;
        hl.color = new Color(0.88f, 0.96f, 1f);
        hl.intensity = isPlayer ? 0f : 4.0f;
        rig.headlightL = hl;

        GameObject hrObj = new GameObject("Headlight_R");
        hrObj.transform.SetParent(bodyRoot.transform, false);
        hrObj.transform.localPosition = new Vector3(0.68f, 0.06f, 2.15f);
        hrObj.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
        Light hr = hrObj.AddComponent<Light>();
        hr.type = LightType.Spot;
        hr.range = isPlayer ? 65f : 42f;
        hr.spotAngle = 62f;
        hr.color = new Color(0.88f, 0.96f, 1f);
        hr.intensity = isPlayer ? 0f : 4.0f;
        rig.headlightR = hr;

        if (isPlayer)
        {
            Shader auraShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            Material auraMat = new Material(auraShader);
            auraMat.color = new Color(0.75f, 0.15f, 1f, 0.28f);
            GameObject auraObj = CreatePrimitiveVisual(bodyRoot.transform, "ShockwaveAura", PrimitiveType.Sphere, new Vector3(0f, 0.12f, 0f), Vector3.zero, Quaternion.identity, auraMat);
            rig.shockwaveAuraTransform = auraObj.transform;

            GameObject nlObj = new GameObject("NitroLight");
            nlObj.transform.SetParent(bodyRoot.transform, false);
            nlObj.transform.localPosition = new Vector3(0f, 0.05f, -2.55f);
            Light nl = nlObj.AddComponent<Light>();
            nl.type = LightType.Point;
            nl.color = new Color(0.1f, 0.78f, 1f);
            nl.range = 11f;
            nl.intensity = 0f;
            rig.nitroLight = nl;

            GameObject tlObj = new GameObject("TailLight");
            tlObj.transform.SetParent(bodyRoot.transform, false);
            tlObj.transform.localPosition = new Vector3(0f, 0.18f, -2.35f);
            Light tl = tlObj.AddComponent<Light>();
            tl.type = LightType.Point;
            tl.color = new Color(1f, 0.1f, 0.15f);
            tl.range = 5.5f;
            tl.intensity = 1.4f;
            rig.tailLightSource = tl;

            rig.leftWindTrail = CreateWingtipTrail(bodyRoot.transform, "WindTrail_L", new Vector3(-0.96f, 0.72f, -1.98f), exhaustFlameMat);
            rig.rightWindTrail = CreateWingtipTrail(bodyRoot.transform, "WindTrail_R", new Vector3(0.96f, 0.72f, -1.98f), exhaustFlameMat);

            rig.leftSkidTrail = CreateSkidTrail(bodyRoot.transform, "SkidTrail_L", new Vector3(-0.88f, -0.49f, -1.32f));
            rig.rightSkidTrail = CreateSkidTrail(bodyRoot.transform, "SkidTrail_R", new Vector3(0.88f, -0.49f, -1.32f));
            rig.driftSmokeSystem = CreateDriftSmokeSystem(bodyRoot.transform, new Vector3(0f, -0.42f, -1.45f));
        }

        return rig;
    }

    public static void AnimateWheels(SupercarRig rig, float forwardSpeed, float steerNormalized, float dt)
    {
        if (rig == null)
            return;

        if (rig.wheelSpinTransforms != null)
        {
            // angular deg/sec = (v / r) * rad2deg, r = 0.34m
            float spinDelta = (forwardSpeed / 0.34f) * Mathf.Rad2Deg * dt;
            for (int i = 0; i < rig.wheelSpinTransforms.Length; i++)
            {
                if (rig.wheelSpinTransforms[i] != null)
                    rig.wheelSpinTransforms[i].Rotate(spinDelta, 0f, 0f, Space.Self);
            }
        }

        if (rig.frontWheelSteerPivots != null)
        {
            Quaternion steerRot = Quaternion.Euler(0f, steerNormalized * 26f, 0f);
            for (int i = 0; i < rig.frontWheelSteerPivots.Length; i++)
            {
                if (rig.frontWheelSteerPivots[i] != null)
                    rig.frontWheelSteerPivots[i].localRotation = Quaternion.Slerp(rig.frontWheelSteerPivots[i].localRotation, steerRot, dt * 16f);
            }
        }
    }

    static void EnsureMeshes()
    {
        if (cachedHullMesh == null)
            cachedHullMesh = BuildSculptedHullMesh();
        if (cachedCanopyMesh == null)
            cachedCanopyMesh = BuildSculptedCanopyMesh();
    }

    static Mesh BuildSculptedHullMesh()
    {
        // Cross-section stations along Z (-2.22m rear -> +2.22m pointed wedge nose)
        // Loop per station: 8 pts clockwise looking from +Z (back to front):
        // Bottom-L, Belt-L, Top-Shoulder-L, Center-Deck-Top, Top-Shoulder-R, Belt-R, Bottom-R, Center-Belly
        float[] zPos = { -2.22f, -1.75f, -0.85f, 0.25f, 1.35f, 1.98f, 2.22f };
        float[] halfW = { 0.88f, 0.99f, 0.94f, 0.96f, 0.94f, 0.78f, 0.52f };
        float[] yBot = { -0.22f, -0.26f, -0.26f, -0.26f, -0.26f, -0.26f, -0.22f };
        float[] yBelt = { 0.12f, 0.14f, 0.08f, 0.10f, 0.14f, -0.02f, -0.14f };
        float[] yTop = { 0.34f, 0.36f, 0.30f, 0.28f, 0.28f, 0.10f, -0.05f };
        float[] yDeck = { 0.38f, 0.40f, 0.36f, 0.33f, 0.32f, 0.14f, -0.03f };
        float[] topInset = { 0.80f, 0.86f, 0.82f, 0.84f, 0.82f, 0.68f, 0.44f };

        return BuildLoftedClosedMesh("HypercarHullMesh", zPos, halfW, topInset, yBot, yBelt, yTop, yDeck);
    }

    static Mesh BuildSculptedCanopyMesh()
    {
        // Fastback glass cockpit sitting seamlessly atop chassis
        float[] zPos = { -1.45f, -0.75f, 0.05f, 0.55f, 1.05f };
        float[] halfW = { 0.58f, 0.72f, 0.72f, 0.68f, 0.58f };
        float[] topInset = { 0.44f, 0.54f, 0.56f, 0.52f, 0.44f };
        float[] yBot = { 0.30f, 0.28f, 0.26f, 0.25f, 0.24f };
        float[] yBelt = { 0.40f, 0.54f, 0.60f, 0.50f, 0.28f };
        float[] yTop = { 0.44f, 0.64f, 0.71f, 0.58f, 0.31f };
        float[] yDeck = { 0.46f, 0.68f, 0.74f, 0.61f, 0.32f };

        return BuildLoftedClosedMesh("HypercarCanopyMesh", zPos, halfW, topInset, yBot, yBelt, yTop, yDeck);
    }

    static Mesh BuildLoftedClosedMesh(string meshName, float[] zPos, float[] halfW, float[] topInset, float[] yBot, float[] yBelt, float[] yTop, float[] yDeck)
    {
        int stations = zPos.Length;
        const int ringPts = 8;
        int vertCount = stations * ringPts + 2;

        Vector3[] verts = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];

        for (int s = 0; s < stations; s++)
        {
            float z = zPos[s];
            float hw = halfW[s];
            float ti = topInset[s];
            float yb = yBot[s];
            float ym = yBelt[s];
            float yt = yTop[s];
            float yd = yDeck[s];
            float vCoord = (float)s / (stations - 1);

            int b = s * ringPts;
            // Clockwise looking from +Z towards -Z: Bot-L -> Belt-L -> Top-L -> Deck -> Top-R -> Belt-R -> Bot-R -> Belly
            verts[b + 0] = new Vector3(-hw * 0.92f, yb, z);
            verts[b + 1] = new Vector3(-hw, ym, z);
            verts[b + 2] = new Vector3(-ti, yt, z);
            verts[b + 3] = new Vector3(0f, yd, z);
            verts[b + 4] = new Vector3(ti, yt, z);
            verts[b + 5] = new Vector3(hw, ym, z);
            verts[b + 6] = new Vector3(hw * 0.92f, yb, z);
            verts[b + 7] = new Vector3(0f, yb - 0.02f, z);

            for (int k = 0; k < ringPts; k++)
                uvs[b + k] = new Vector2((float)k / ringPts, vCoord);
        }

        int backCenterIdx = stations * ringPts;
        int frontCenterIdx = backCenterIdx + 1;
        verts[backCenterIdx] = new Vector3(0f, (yBot[0] + yTop[0]) * 0.5f, zPos[0]);
        verts[frontCenterIdx] = new Vector3(0f, (yBot[stations - 1] + yTop[stations - 1]) * 0.5f, zPos[stations - 1]);
        uvs[backCenterIdx] = new Vector2(0.5f, 0f);
        uvs[frontCenterIdx] = new Vector2(0.5f, 1f);

        int sideTriCount = (stations - 1) * ringPts * 2;
        int capTriCount = ringPts * 2;
        int[] tris = new int[(sideTriCount + capTriCount) * 3];
        int t = 0;

        for (int s = 0; s < stations - 1; s++)
        {
            for (int k = 0; k < ringPts; k++)
            {
                int kNext = (k + 1) % ringPts;
                int a00 = s * ringPts + k;
                int a10 = (s + 1) * ringPts + k;
                int a01 = s * ringPts + kNext;
                int a11 = (s + 1) * ringPts + kNext;

                tris[t++] = a00;
                tris[t++] = a10;
                tris[t++] = a01;

                tris[t++] = a01;
                tris[t++] = a10;
                tris[t++] = a11;
            }
        }

        // Back cap (normal -Z)
        for (int k = 0; k < ringPts; k++)
        {
            int kNext = (k + 1) % ringPts;
            tris[t++] = backCenterIdx;
            tris[t++] = k;
            tris[t++] = kNext;
        }

        // Front cap (normal +Z)
        int frontBase = (stations - 1) * ringPts;
        for (int k = 0; k < ringPts; k++)
        {
            int kNext = (k + 1) % ringPts;
            tris[t++] = frontCenterIdx;
            tris[t++] = frontBase + kNext;
            tris[t++] = frontBase + k;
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

    static GameObject CreateMeshPart(Transform parent, string partName, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(partName);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.material = mat;
        return go;
    }

    static GameObject CreatePrimitiveVisual(Transform parent, string partName, PrimitiveType type, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = partName;
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Object.Destroy(col);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().material = mat;
        return go;
    }

    static TrailRenderer CreateWingtipTrail(Transform parent, string name, Vector3 localPos, Material flameMat)
    {
        GameObject trailObj = new GameObject(name);
        trailObj.transform.SetParent(parent, false);
        trailObj.transform.localPosition = localPos;
        TrailRenderer tr = trailObj.AddComponent<TrailRenderer>();
        tr.time = 0.26f;
        tr.startWidth = 0.11f;
        tr.endWidth = 0.0f;
        tr.minVertexDistance = 0.1f;
        tr.material = flameMat;
        tr.startColor = new Color(0.5f, 0.95f, 1f, 0.72f);
        tr.endColor = new Color(0.8f, 0.2f, 1f, 0f);
        tr.emitting = false;
        return tr;
    }

    static TrailRenderer CreateSkidTrail(Transform parent, string name, Vector3 localPos)
    {
        if (cachedSkidMat == null)
        {
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            cachedSkidMat = new Material(s);
            cachedSkidMat.color = new Color(0.05f, 0.05f, 0.06f, 0.85f);
        }

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.time = 3.2f;
        tr.startWidth = 0.28f;
        tr.endWidth = 0.22f;
        tr.minVertexDistance = 0.25f;
        tr.material = cachedSkidMat;
        tr.startColor = new Color(0.06f, 0.06f, 0.07f, 0.85f);
        tr.endColor = new Color(0.06f, 0.06f, 0.07f, 0f);
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.emitting = false;
        return tr;
    }

    static ParticleSystem CreateDriftSmokeSystem(Transform parent, Vector3 localPos)
    {
        if (cachedSmokeMat == null)
        {
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            cachedSmokeMat = new Material(s);
            cachedSmokeMat.color = new Color(0.85f, 0.88f, 0.92f, 0.45f);

            int size = 32;
            Texture2D puffTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 1.8f);
                    puffTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            puffTex.Apply();
            puffTex.wrapMode = TextureWrapMode.Clamp;
            puffTex.filterMode = FilterMode.Bilinear;
            cachedSmokeMat.mainTexture = puffTex;
        }

        GameObject go = new GameObject("DriftSmokeParticles");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.75f;
        main.startSpeed = 2.2f;
        main.startSize = 0.75f;
        main.startColor = new Color(0.82f, 0.85f, 0.90f, 0.42f);
        main.maxParticles = 60;
        main.playOnAwake = false;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 28f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.5f, 0.1f, 0.3f);

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve curve = new AnimationCurve();
        curve.AddKey(0f, 0.6f);
        curve.AddKey(1f, 2.4f);
        sol.size = new ParticleSystem.MinMaxCurve(1f, curve);

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = cachedSmokeMat;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        ps.Stop();
        return ps;
    }

    static Material CreateMaterial(Color baseColor, Color emissionColor, float smoothness, float metallic)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.color = baseColor;
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", metallic);
        if (emissionColor.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
        }
        return mat;
    }
}
