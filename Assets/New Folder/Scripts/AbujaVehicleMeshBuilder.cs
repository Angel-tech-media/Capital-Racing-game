using UnityEngine;

public enum VehicleKind
{
    Supercar = 0,
    Superbike = 1,
    KekeNapep = 2,
    DanfoBus = 3
}

/// <summary>
/// Builds stylized procedural 3D rigs for Superbike and Keke Napep (Nigerian tricycle)
/// using the same SupercarRig contract so PlayerCarController, RivalCarAI, and
/// AbujaGarageShowroom work seamlessly across Cars, Bikes, and Kekes.
/// </summary>
public static class AbujaVehicleMeshBuilder
{
    public static void BuildSuperbike(
        Transform bodyRoot,
        SupercarRig rig,
        Color bodyColor,
        Color stripeColor,
        Color underglowColor,
        bool isPlayer,
        Material paintMat,
        Material carbonMat,
        Material canopyGlassMat,
        Material stripeMat,
        Material drlHeadlightMat,
        Material taillightMat,
        Material rimMat,
        Material brakeDiscMat,
        Material exhaustFlameMat)
    {
        Material leatherMat = SupercarMeshBuilder.CreateMaterial(new Color(0.10f, 0.11f, 0.13f), Color.black, 0.35f, 0.12f);
        Material visorMat = SupercarMeshBuilder.CreateCarPaintMaterial(new Color(0.05f, 0.12f, 0.22f), new Color(0.02f, 0.18f, 0.32f), 0.96f, 0.45f, 0.9f, 0.98f, 0.6f);
        Material metalMat = SupercarMeshBuilder.CreateMaterial(new Color(0.66f, 0.69f, 0.74f), Color.black, 0.85f, 0.88f);

        // 1. Twin-Spar Chassis & Engine Block
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "BikeEngineBlock", PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.04f), new Vector3(0.36f, 0.42f, 0.85f), Quaternion.identity, carbonMat);
        GameObject tank = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "FuelTank", PrimitiveType.Cube, new Vector3(0f, 0.30f, 0.22f), new Vector3(0.42f, 0.28f, 0.78f), Quaternion.Euler(10f, 0f, 0f), paintMat);
        rig.mainChassisRenderer = tank.GetComponent<Renderer>();

        // 2. Sculpted Front Fairing, Nose Cone & Racing Windscreen
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "FrontFairing", PrimitiveType.Cube, new Vector3(0f, 0.24f, 0.84f), new Vector3(0.44f, 0.38f, 0.66f), Quaternion.Euler(24f, 0f, 0f), paintMat);
        GameObject stripe = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "BikeCenterStripe", PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.50f), new Vector3(0.12f, 0.04f, 1.15f), Quaternion.Euler(16f, 0f, 0f), stripeMat);
        rig.stripeRenderer = stripe.GetComponent<Renderer>();
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "Windscreen", PrimitiveType.Cube, new Vector3(0f, 0.54f, 0.84f), new Vector3(0.34f, 0.26f, 0.06f), Quaternion.Euler(-48f, 0f, 0f), canopyGlassMat);

        // Side fairing wings
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "SideFairing_L", PrimitiveType.Cube, new Vector3(-0.24f, 0.08f, 0.44f), new Vector3(0.06f, 0.34f, 0.76f), Quaternion.Euler(8f, -6f, 0f), paintMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "SideFairing_R", PrimitiveType.Cube, new Vector3(0.24f, 0.08f, 0.44f), new Vector3(0.06f, 0.34f, 0.76f), Quaternion.Euler(8f, 6f, 0f), paintMat);

        // 3. Tail Cowl & Seat
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "RiderSeat", PrimitiveType.Cube, new Vector3(0f, 0.24f, -0.34f), new Vector3(0.32f, 0.12f, 0.58f), Quaternion.Euler(-8f, 0f, 0f), leatherMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "TailCowl", PrimitiveType.Cube, new Vector3(0f, 0.30f, -0.84f), new Vector3(0.30f, 0.18f, 0.62f), Quaternion.Euler(-16f, 0f, 0f), paintMat);

        // 4. Front Fork + Steer Pivot + 2 Wheels (Front & Rear)
        rig.frontWheelSteerPivots = new Transform[1];
        rig.wheelSpinTransforms = new Transform[2];

        GameObject frontPivot = new GameObject("BikeFrontForkPivot");
        frontPivot.transform.SetParent(bodyRoot, false);
        frontPivot.transform.localPosition = new Vector3(0f, -0.22f, 1.06f);
        rig.frontWheelSteerPivots[0] = frontPivot.transform;

        // Fork tubes + handlebars attached to steering pivot
        SupercarMeshBuilder.CreatePrimitiveVisual(frontPivot.transform, "ForkTube_L", PrimitiveType.Cylinder, new Vector3(-0.14f, 0.38f, -0.14f), new Vector3(0.06f, 0.42f, 0.06f), Quaternion.Euler(-22f, 0f, 0f), metalMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(frontPivot.transform, "ForkTube_R", PrimitiveType.Cylinder, new Vector3(0.14f, 0.38f, -0.14f), new Vector3(0.06f, 0.42f, 0.06f), Quaternion.Euler(-22f, 0f, 0f), metalMat);
        GameObject hb = SupercarMeshBuilder.CreatePrimitiveVisual(frontPivot.transform, "Handlebar", PrimitiveType.Cylinder, new Vector3(0f, 0.66f, -0.26f), new Vector3(0.045f, 0.40f, 0.045f), Quaternion.Euler(0f, 0f, 90f), carbonMat);
        rig.steeringWheelTransform = hb.transform;

        rig.wheelSpinTransforms[0] = BuildSingleWheel(frontPivot.transform, "BikeWheel_Front", Vector3.zero, 0.66f, 0.11f, carbonMat, brakeDiscMat, rimMat);

        // Rear swingarm + rear wheel
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "Swingarm", PrimitiveType.Cube, new Vector3(0f, -0.18f, -0.58f), new Vector3(0.24f, 0.10f, 0.88f), Quaternion.identity, metalMat);
        rig.wheelSpinTransforms[1] = BuildSingleWheel(bodyRoot, "BikeWheel_Rear", new Vector3(0f, -0.22f, -1.04f), 0.68f, 0.15f, carbonMat, brakeDiscMat, rimMat);

        // 5. Twin Exhausts & Nitro Flames
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "BikeExhaust_L", PrimitiveType.Cylinder, new Vector3(-0.20f, 0.04f, -1.04f), new Vector3(0.09f, 0.24f, 0.09f), Quaternion.Euler(82f, 0f, 0f), metalMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "BikeExhaust_R", PrimitiveType.Cylinder, new Vector3(0.20f, 0.04f, -1.04f), new Vector3(0.09f, 0.24f, 0.09f), Quaternion.Euler(82f, 0f, 0f), metalMat);
        rig.leftExhaustFlame = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "NitroFlame_L", PrimitiveType.Cylinder, new Vector3(-0.20f, 0.07f, -1.30f), Vector3.zero, Quaternion.Euler(85f, 0f, 0f), exhaustFlameMat).transform;
        rig.rightExhaustFlame = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "NitroFlame_R", PrimitiveType.Cylinder, new Vector3(0.20f, 0.07f, -1.30f), Vector3.zero, Quaternion.Euler(85f, 0f, 0f), exhaustFlameMat).transform;

        // 6. Tucked MotoGP Rider
        GameObject rider = new GameObject("MotoRider");
        rider.transform.SetParent(bodyRoot, false);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderTorso", PrimitiveType.Cube, new Vector3(0f, 0.56f, -0.14f), new Vector3(0.36f, 0.28f, 0.56f), Quaternion.Euler(34f, 0f, 0f), leatherMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderBackStripe", PrimitiveType.Cube, new Vector3(0f, 0.65f, -0.18f), new Vector3(0.14f, 0.14f, 0.34f), Quaternion.Euler(34f, 0f, 0f), stripeMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderHelmet", PrimitiveType.Sphere, new Vector3(0f, 0.78f, 0.22f), new Vector3(0.28f, 0.28f, 0.32f), Quaternion.identity, paintMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderVisor", PrimitiveType.Cube, new Vector3(0f, 0.77f, 0.34f), new Vector3(0.22f, 0.11f, 0.12f), Quaternion.identity, visorMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderArm_L", PrimitiveType.Cube, new Vector3(-0.22f, 0.50f, 0.24f), new Vector3(0.10f, 0.10f, 0.44f), Quaternion.Euler(22f, 12f, 0f), leatherMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderArm_R", PrimitiveType.Cube, new Vector3(0.22f, 0.50f, 0.24f), new Vector3(0.10f, 0.10f, 0.44f), Quaternion.Euler(22f, -12f, 0f), leatherMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderLeg_L", PrimitiveType.Cube, new Vector3(-0.22f, 0.22f, -0.18f), new Vector3(0.12f, 0.34f, 0.24f), Quaternion.Euler(-28f, 0f, -12f), leatherMat);
        GameObject riderLegR = SupercarMeshBuilder.CreatePrimitiveVisual(rider.transform, "RiderLeg_R", PrimitiveType.Cube, new Vector3(0.22f, 0.22f, -0.18f), new Vector3(0.12f, 0.34f, 0.24f), Quaternion.Euler(-28f, 0f, 12f), leatherMat);
        rig.attackLimbTransform = riderLegR.transform;

        // 7. Headlight, Taillight, Underglow & Cockpit Anchor
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "BikeDRL", PrimitiveType.Cube, new Vector3(0f, 0.30f, 1.15f), new Vector3(0.28f, 0.10f, 0.08f), Quaternion.identity, drlHeadlightMat);
        rig.ledTailLightBarRenderer = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "BikeTail", PrimitiveType.Cube, new Vector3(0f, 0.36f, -1.14f), new Vector3(0.24f, 0.08f, 0.06f), Quaternion.identity, taillightMat).GetComponent<Renderer>();

        rig.underglowLight = SupercarMeshBuilder.BuildUnderglowLight(bodyRoot, underglowColor, isPlayer);
        rig.headlightL = SupercarMeshBuilder.BuildHeadlightSpot(bodyRoot, "Headlight_L", new Vector3(0f, 0.32f, 1.18f), isPlayer);
        rig.headlightR = rig.headlightL;

        if (isPlayer)
        {
            GameObject camAnchor = new GameObject("CockpitCameraAnchor");
            camAnchor.transform.SetParent(bodyRoot, false);
            camAnchor.transform.localPosition = new Vector3(0f, 0.92f, 0.38f);
            camAnchor.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            rig.cockpitCameraAnchor = camAnchor.transform;
            SupercarMeshBuilder.AttachPlayerExtras(bodyRoot, rig, exhaustFlameMat);
        }
    }

    public static void BuildKekeNapep(
        Transform bodyRoot,
        SupercarRig rig,
        Color bodyColor,
        Color stripeColor,
        Color underglowColor,
        bool isPlayer,
        Material paintMat,
        Material carbonMat,
        Material canopyGlassMat,
        Material stripeMat,
        Material drlHeadlightMat,
        Material taillightMat,
        Material rimMat,
        Material brakeDiscMat,
        Material exhaustFlameMat)
    {
        Material kekeYellowMat = SupercarMeshBuilder.CreateCarPaintMaterial(bodyColor, Color.black, 0.78f, 0.25f, 0.65f, 0.85f, 0.3f);
        Material kekeGreenMat = SupercarMeshBuilder.CreateMaterial(stripeColor, Color.black, 0.55f, 0.1f);
        Material canvasBlackMat = SupercarMeshBuilder.CreateMaterial(new Color(0.08f, 0.09f, 0.10f), Color.black, 0.18f, 0.04f);
        Material seatMat = SupercarMeshBuilder.CreateMaterial(new Color(0.16f, 0.12f, 0.09f), Color.black, 0.28f, 0.05f);

        // 1. Classic 3-Wheeler Lower Floorpan & Tapered Front Nose Shield
        GameObject lowerTub = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeLowerTub", PrimitiveType.Cube, new Vector3(0f, -0.02f, -0.35f), new Vector3(1.38f, 0.44f, 1.85f), Quaternion.identity, kekeYellowMat);
        rig.mainChassisRenderer = lowerTub.GetComponent<Renderer>();

        // Front sloped nose shield + windshield frame
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeFrontShield", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.88f), new Vector3(0.86f, 0.72f, 0.42f), Quaternion.Euler(-16f, 0f, 0f), kekeYellowMat);
        GameObject stripe = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeGreenStripe", PrimitiveType.Cube, new Vector3(0f, 0.06f, -0.36f), new Vector3(1.42f, 0.16f, 1.78f), Quaternion.identity, kekeGreenMat);
        rig.stripeRenderer = stripe.GetComponent<Renderer>();

        // Front windscreen
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeWindscreen", PrimitiveType.Cube, new Vector3(0f, 0.82f, 0.72f), new Vector3(0.80f, 0.52f, 0.06f), Quaternion.Euler(-18f, 0f, 0f), canopyGlassMat);

        // 2. Canopy Pillars & Iconic Arched Canvas Roof
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "Pillar_FL", PrimitiveType.Cylinder, new Vector3(-0.42f, 0.74f, 0.64f), new Vector3(0.05f, 0.44f, 0.05f), Quaternion.Euler(-16f, 0f, 0f), carbonMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "Pillar_FR", PrimitiveType.Cylinder, new Vector3(0.42f, 0.74f, 0.64f), new Vector3(0.05f, 0.44f, 0.05f), Quaternion.Euler(-16f, 0f, 0f), carbonMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "Pillar_RL", PrimitiveType.Cylinder, new Vector3(-0.64f, 0.72f, -1.18f), new Vector3(0.055f, 0.48f, 0.055f), Quaternion.identity, carbonMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "Pillar_RR", PrimitiveType.Cylinder, new Vector3(0.64f, 0.72f, -1.18f), new Vector3(0.055f, 0.48f, 0.055f), Quaternion.identity, carbonMat);

        // Canopy Roof + Side Curtain Flaps + Rear Panel
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeCanopyRoof", PrimitiveType.Cube, new Vector3(0f, 1.22f, -0.26f), new Vector3(1.36f, 0.14f, 1.98f), Quaternion.Euler(3f, 0f, 0f), canvasBlackMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeRoofStripe", PrimitiveType.Cube, new Vector3(0f, 1.30f, -0.26f), new Vector3(0.44f, 0.04f, 1.88f), Quaternion.Euler(3f, 0f, 0f), kekeGreenMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeRearCanvas", PrimitiveType.Cube, new Vector3(0f, 0.68f, -1.24f), new Vector3(1.32f, 0.96f, 0.10f), Quaternion.identity, canvasBlackMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeRearWindow", PrimitiveType.Cube, new Vector3(0f, 0.82f, -1.26f), new Vector3(0.64f, 0.34f, 0.08f), Quaternion.identity, canopyGlassMat);

        // Driver Seat, Passenger Bench, Kicking Leg & Handlebar
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeDriverSeat", PrimitiveType.Cube, new Vector3(0f, 0.28f, 0.18f), new Vector3(0.48f, 0.14f, 0.44f), Quaternion.identity, seatMat);
        GameObject kekeKickLeg = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeKickLeg", PrimitiveType.Cube, new Vector3(0.56f, 0.18f, 0.12f), new Vector3(0.14f, 0.14f, 0.50f), Quaternion.Euler(0f, 35f, 0f), canvasBlackMat);
        rig.attackLimbTransform = kekeKickLeg.transform;
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekePassengerBench", PrimitiveType.Cube, new Vector3(0f, 0.30f, -0.78f), new Vector3(1.18f, 0.18f, 0.52f), Quaternion.identity, seatMat);
        GameObject hb = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeHandlebar", PrimitiveType.Cylinder, new Vector3(0f, 0.60f, 0.62f), new Vector3(0.045f, 0.36f, 0.045f), Quaternion.Euler(0f, 0f, 90f), carbonMat);
        rig.steeringWheelTransform = hb.transform;

        // 4. Three Wheels: 1 Front Steerable Wheel + 2 Rear Drive Wheels
        rig.frontWheelSteerPivots = new Transform[1];
        rig.wheelSpinTransforms = new Transform[3];

        GameObject frontSteer = new GameObject("KekeFrontSteerPivot");
        frontSteer.transform.SetParent(bodyRoot, false);
        frontSteer.transform.localPosition = new Vector3(0f, -0.26f, 1.02f);
        rig.frontWheelSteerPivots[0] = frontSteer.transform;
        SupercarMeshBuilder.CreatePrimitiveVisual(frontSteer.transform, "KekeFrontMudguard", PrimitiveType.Cube, new Vector3(0f, 0.24f, 0.04f), new Vector3(0.24f, 0.12f, 0.44f), Quaternion.Euler(14f, 0f, 0f), kekeYellowMat);
        rig.wheelSpinTransforms[0] = BuildSingleWheel(frontSteer.transform, "KekeWheel_Front", Vector3.zero, 0.52f, 0.12f, carbonMat, brakeDiscMat, rimMat);

        rig.wheelSpinTransforms[1] = BuildSingleWheel(bodyRoot, "KekeWheel_RL", new Vector3(-0.72f, -0.26f, -0.96f), 0.54f, 0.13f, carbonMat, brakeDiscMat, rimMat);
        rig.wheelSpinTransforms[2] = BuildSingleWheel(bodyRoot, "KekeWheel_RR", new Vector3(0.72f, -0.26f, -0.96f), 0.54f, 0.13f, carbonMat, brakeDiscMat, rimMat);

        // 5. Center Headlamp, Rear Taillights & Twin Turbo Exhausts
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeHeadlamp", PrimitiveType.Cylinder, new Vector3(0f, 0.26f, 1.10f), new Vector3(0.22f, 0.06f, 0.22f), Quaternion.Euler(90f, 0f, 0f), drlHeadlightMat);
        rig.ledTailLightBarRenderer = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeTailBar", PrimitiveType.Cube, new Vector3(0f, 0.12f, -1.29f), new Vector3(1.10f, 0.10f, 0.06f), Quaternion.identity, taillightMat).GetComponent<Renderer>();

        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeExhaust_L", PrimitiveType.Cylinder, new Vector3(-0.34f, -0.14f, -1.32f), new Vector3(0.11f, 0.14f, 0.11f), Quaternion.Euler(90f, 0f, 0f), rimMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "KekeExhaust_R", PrimitiveType.Cylinder, new Vector3(0.34f, -0.14f, -1.32f), new Vector3(0.11f, 0.14f, 0.11f), Quaternion.Euler(90f, 0f, 0f), rimMat);
        rig.leftExhaustFlame = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "NitroFlame_L", PrimitiveType.Cylinder, new Vector3(-0.34f, -0.14f, -1.52f), Vector3.zero, Quaternion.Euler(90f, 0f, 0f), exhaustFlameMat).transform;
        rig.rightExhaustFlame = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "NitroFlame_R", PrimitiveType.Cylinder, new Vector3(0.34f, -0.14f, -1.52f), Vector3.zero, Quaternion.Euler(90f, 0f, 0f), exhaustFlameMat).transform;

        rig.underglowLight = SupercarMeshBuilder.BuildUnderglowLight(bodyRoot, underglowColor, isPlayer);
        rig.headlightL = SupercarMeshBuilder.BuildHeadlightSpot(bodyRoot, "Headlight_L", new Vector3(0f, 0.28f, 1.14f), isPlayer);
        rig.headlightR = rig.headlightL;

        if (isPlayer)
        {
            GameObject camAnchor = new GameObject("CockpitCameraAnchor");
            camAnchor.transform.SetParent(bodyRoot, false);
            camAnchor.transform.localPosition = new Vector3(0f, 0.86f, 0.18f);
            camAnchor.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            rig.cockpitCameraAnchor = camAnchor.transform;
            SupercarMeshBuilder.AttachPlayerExtras(bodyRoot, rig, exhaustFlameMat);
        }
    }

    public static void BuildDanfoBus(
        Transform bodyRoot,
        SupercarRig rig,
        Color bodyColor,
        Color stripeColor,
        Color underglowColor,
        bool isPlayer,
        Material paintMat,
        Material carbonMat,
        Material canopyGlassMat,
        Material stripeMat,
        Material drlHeadlightMat,
        Material taillightMat,
        Material rimMat,
        Material brakeDiscMat,
        Material exhaustFlameMat)
    {
        Material danfoYellowMat = SupercarMeshBuilder.CreateCarPaintMaterial(bodyColor, Color.black, 0.72f, 0.2f, 0.55f, 0.8f, 0.25f);
        Material blackStripeMat = SupercarMeshBuilder.CreateMaterial(stripeColor, Color.black, 0.4f, 0.1f);
        Material shirtMat = SupercarMeshBuilder.CreateMaterial(new Color(0.12f, 0.48f, 0.88f), Color.black, 0.3f, 0.05f);
        Material skinMat = SupercarMeshBuilder.CreateMaterial(new Color(0.32f, 0.20f, 0.12f), Color.black, 0.2f, 0f);

        // 1. Tall Iconic Danfo Minibus Body + Black Side Stripes
        GameObject busHull = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoHull", PrimitiveType.Cube, new Vector3(0f, 0.52f, 0f), new Vector3(2.05f, 1.56f, 4.55f), Quaternion.identity, danfoYellowMat);
        rig.mainChassisRenderer = busHull.GetComponent<Renderer>();

        GameObject sideStripe = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoBlackStripe", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(2.09f, 0.26f, 4.50f), Quaternion.identity, blackStripeMat);
        rig.stripeRenderer = sideStripe.GetComponent<Renderer>();

        // Front Sloped Nose + Wide Windscreen + Side Windows
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoWindscreen", PrimitiveType.Cube, new Vector3(0f, 0.82f, 2.24f), new Vector3(1.86f, 0.68f, 0.10f), Quaternion.Euler(-14f, 0f, 0f), canopyGlassMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoSideGlass_L", PrimitiveType.Cube, new Vector3(-1.03f, 0.82f, -0.15f), new Vector3(0.05f, 0.52f, 3.60f), Quaternion.identity, canopyGlassMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoSideGlass_R", PrimitiveType.Cube, new Vector3(1.03f, 0.82f, -0.15f), new Vector3(0.05f, 0.52f, 3.60f), Quaternion.identity, canopyGlassMat);

        // Roof Luggage Rack
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoRoofRack", PrimitiveType.Cube, new Vector3(0f, 1.36f, -0.35f), new Vector3(1.82f, 0.14f, 3.20f), Quaternion.identity, carbonMat);

        // 2. Danfo Conductor hanging out the right side door (throws objects!)
        GameObject conductor = new GameObject("DanfoConductor");
        conductor.transform.SetParent(bodyRoot, false);
        conductor.transform.localPosition = new Vector3(1.08f, 0.58f, 0.35f);
        SupercarMeshBuilder.CreatePrimitiveVisual(conductor.transform, "ConductorTorso", PrimitiveType.Cube, Vector3.zero, new Vector3(0.34f, 0.52f, 0.34f), Quaternion.Euler(0f, 0f, -18f), shirtMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(conductor.transform, "ConductorHead", PrimitiveType.Sphere, new Vector3(0.12f, 0.40f, 0f), new Vector3(0.26f, 0.26f, 0.26f), Quaternion.identity, skinMat);
        GameObject throwArm = SupercarMeshBuilder.CreatePrimitiveVisual(conductor.transform, "ConductorThrowArm", PrimitiveType.Cube, new Vector3(0.24f, 0.16f, 0.10f), new Vector3(0.42f, 0.12f, 0.12f), Quaternion.Euler(0f, 0f, 22f), skinMat);
        rig.attackLimbTransform = throwArm.transform;

        // 3. Four Heavy Bus Wheels
        rig.frontWheelSteerPivots = new Transform[2];
        rig.wheelSpinTransforms = new Transform[4];
        Vector3[] wPos =
        {
            new Vector3(-0.98f, -0.22f, 1.48f),
            new Vector3(0.98f, -0.22f, 1.48f),
            new Vector3(-0.98f, -0.22f, -1.48f),
            new Vector3(0.98f, -0.22f, -1.48f)
        };
        for (int i = 0; i < 4; i++)
        {
            Transform p = bodyRoot;
            Vector3 off = wPos[i];
            if (i < 2)
            {
                GameObject sp = new GameObject($"DanfoSteer_{i}");
                sp.transform.SetParent(bodyRoot, false);
                sp.transform.localPosition = off;
                rig.frontWheelSteerPivots[i] = sp.transform;
                p = sp.transform;
                off = Vector3.zero;
            }
            rig.wheelSpinTransforms[i] = BuildSingleWheel(p, $"DanfoWheel_{i}", off, 0.72f, 0.15f, carbonMat, brakeDiscMat, rimMat);
        }

        // 4. Headlights, Taillights & Twin Nitro Exhausts
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoHL_L", PrimitiveType.Cube, new Vector3(-0.72f, 0.08f, 2.29f), new Vector3(0.32f, 0.18f, 0.08f), Quaternion.identity, drlHeadlightMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoHL_R", PrimitiveType.Cube, new Vector3(0.72f, 0.08f, 2.29f), new Vector3(0.32f, 0.18f, 0.08f), Quaternion.identity, drlHeadlightMat);
        rig.ledTailLightBarRenderer = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "DanfoTail", PrimitiveType.Cube, new Vector3(0f, 0.16f, -2.29f), new Vector3(1.82f, 0.16f, 0.08f), Quaternion.identity, taillightMat).GetComponent<Renderer>();

        rig.leftExhaustFlame = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "NitroFlame_L", PrimitiveType.Cylinder, new Vector3(-0.55f, -0.18f, -2.42f), Vector3.zero, Quaternion.Euler(90f, 0f, 0f), exhaustFlameMat).transform;
        rig.rightExhaustFlame = SupercarMeshBuilder.CreatePrimitiveVisual(bodyRoot, "NitroFlame_R", PrimitiveType.Cylinder, new Vector3(0.55f, -0.18f, -2.42f), Vector3.zero, Quaternion.Euler(90f, 0f, 0f), exhaustFlameMat).transform;

        rig.underglowLight = SupercarMeshBuilder.BuildUnderglowLight(bodyRoot, underglowColor, isPlayer);
        rig.headlightL = SupercarMeshBuilder.BuildHeadlightSpot(bodyRoot, "Headlight_L", new Vector3(-0.72f, 0.10f, 2.32f), isPlayer);
        rig.headlightR = SupercarMeshBuilder.BuildHeadlightSpot(bodyRoot, "Headlight_R", new Vector3(0.72f, 0.10f, 2.32f), isPlayer);

        if (isPlayer)
        {
            GameObject camAnchor = new GameObject("CockpitCameraAnchor");
            camAnchor.transform.SetParent(bodyRoot, false);
            camAnchor.transform.localPosition = new Vector3(-0.42f, 0.96f, 1.55f);
            camAnchor.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            rig.cockpitCameraAnchor = camAnchor.transform;
            SupercarMeshBuilder.AttachPlayerExtras(bodyRoot, rig, exhaustFlameMat);
        }
    }

    static Transform BuildSingleWheel(Transform parent, string name, Vector3 localPos, float diameter, float halfWidth, Material tireMat, Material discMat, Material rimMat)
    {
        GameObject spinHub = new GameObject(name);
        spinHub.transform.SetParent(parent, false);
        spinHub.transform.localPosition = localPos;

        SupercarMeshBuilder.CreatePrimitiveVisual(spinHub.transform, "TireRubber", PrimitiveType.Cylinder, Vector3.zero, new Vector3(diameter, halfWidth, diameter), Quaternion.Euler(0f, 0f, 90f), tireMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(spinHub.transform, "BrakeDisc", PrimitiveType.Cylinder, Vector3.zero, new Vector3(diameter * 0.56f, halfWidth + 0.005f, diameter * 0.56f), Quaternion.Euler(0f, 0f, 90f), discMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(spinHub.transform, "AlloyHub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(diameter * 0.66f, halfWidth + 0.01f, diameter * 0.66f), Quaternion.Euler(0f, 0f, 90f), rimMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(spinHub.transform, "SpokeA", PrimitiveType.Cube, Vector3.zero, new Vector3(halfWidth * 2.25f, diameter * 0.12f, diameter * 0.60f), Quaternion.identity, tireMat);
        SupercarMeshBuilder.CreatePrimitiveVisual(spinHub.transform, "SpokeB", PrimitiveType.Cube, Vector3.zero, new Vector3(halfWidth * 2.25f, diameter * 0.60f, diameter * 0.12f), Quaternion.identity, tireMat);
        return spinHub.transform;
    }
}
