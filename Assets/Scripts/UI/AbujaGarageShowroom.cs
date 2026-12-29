using UnityEngine;
using UnityEngine.Rendering.Universal;
using AbujaRush.Vehicles;

namespace AbujaRush.UI
{
    /// <summary>
    /// Renders a live 3D rotating supercar on a Graphite showroom turntable
    /// into a RenderTexture for the Asphalt-style Garage / Car Selection screen.
    /// </summary>
    public class AbujaGarageShowroom : MonoBehaviour
    {
        public static AbujaGarageShowroom Instance { get; private set; }

        public RenderTexture ShowroomTexture { get; private set; }
        public int SelectedCarIndex { get; private set; }

        private GameObject stageRoot;
        private Transform turntablePivot;
        private GameObject currentCarObj;
        private Camera showroomCam;
        private VehicleProfileSO[] profiles;

        public static AbujaGarageShowroom EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            GameObject go = GameObject.Find("AbujaGarageShowroom");
            if (go == null)
                go = new GameObject("AbujaGarageShowroom");
            Instance = go.GetComponent<AbujaGarageShowroom>() ?? go.AddComponent<AbujaGarageShowroom>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            SelectedCarIndex = PlayerPrefs.GetInt("AbujaStreetRace_Livery", 0);
            profiles = Resources.LoadAll<VehicleProfileSO>("");
            BuildStage();
            SpawnCarForIndex(SelectedCarIndex);
        }

        void BuildStage()
        {
            ShowroomTexture = new RenderTexture(768, 432, 16, RenderTextureFormat.Default)
            {
                name = "GarageShowroomRT",
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear
            };
            ShowroomTexture.Create();

            stageRoot = new GameObject("GarageShowroomStage");
            stageRoot.transform.SetParent(transform, false);
            stageRoot.transform.position = new Vector3(0f, -620f, 0f);

            // Graphite circular plinth
            GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plinth.name = "ShowroomTurntable";
            plinth.transform.SetParent(stageRoot.transform, false);
            plinth.transform.localPosition = new Vector3(0f, -0.15f, 0f);
            plinth.transform.localScale = new Vector3(6.2f, 0.15f, 6.2f);
            Destroy(plinth.GetComponent<Collider>());
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material plinthMat = litShader != null ? new Material(litShader) : new Material(plinth.GetComponent<Renderer>().sharedMaterial);
            plinthMat.color = new Color(0.08f, 0.095f, 0.13f);
            if (plinthMat.HasProperty("_Smoothness")) plinthMat.SetFloat("_Smoothness", 0.72f);
            plinth.GetComponent<Renderer>().sharedMaterial = plinthMat;

            // Glory Blue glowing turntable ring
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ShowroomGlowRing";
            ring.transform.SetParent(stageRoot.transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            ring.transform.localScale = new Vector3(6.45f, 0.06f, 6.45f);
            DestroyImmediate(ring.GetComponent<Collider>());
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;
            Material ringMat = unlitShader != null ? new Material(unlitShader) : new Material(ring.GetComponent<Renderer>().sharedMaterial);
            ringMat.color = new Color(0.184f, 0.42f, 1f);
            ring.GetComponent<Renderer>().sharedMaterial = ringMat;

            GameObject pivotObj = new GameObject("TurntablePivot");
            pivotObj.transform.SetParent(stageRoot.transform, false);
            pivotObj.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            turntablePivot = pivotObj.transform;

            // Studio Key & Rim Lights
            CreateSpotLight("ShowroomKeyLight", new Vector3(4.5f, 5.2f, 4.5f), new Vector3(42f, -135f, 0f), Color.white, 14f);
            CreateSpotLight("ShowroomRimLight", new Vector3(-4.5f, 3.6f, -4.2f), new Vector3(32f, 42f, 0f), new Color(0.35f, 0.65f, 1f), 11f);

            // Showroom Camera
            GameObject camObj = new GameObject("GarageShowroomCamera");
            camObj.transform.SetParent(stageRoot.transform, false);
            camObj.transform.localPosition = new Vector3(3.65f, 1.85f, 4.45f);
            camObj.transform.LookAt(turntablePivot.position + Vector3.up * 0.12f);

            showroomCam = camObj.AddComponent<Camera>();
            showroomCam.targetTexture = ShowroomTexture;
            showroomCam.clearFlags = CameraClearFlags.SolidColor;
            showroomCam.backgroundColor = new Color(0.065f, 0.078f, 0.105f, 1f);
            showroomCam.fieldOfView = 34f;
            showroomCam.nearClipPlane = 0.3f;
            showroomCam.farClipPlane = 40f;
            showroomCam.depth = -10f;
            showroomCam.enabled = false;

            var urpData = camObj.GetComponent<UniversalAdditionalCameraData>();
            if (urpData == null) urpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = false;
        }

        void CreateSpotLight(string name, Vector3 localPos, Vector3 euler, Color color, float intensity)
        {
            GameObject lObj = new GameObject(name);
            lObj.transform.SetParent(stageRoot.transform, false);
            lObj.transform.localPosition = localPos;
            lObj.transform.localRotation = Quaternion.Euler(euler);
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = 20f;
            l.spotAngle = 62f;
        }

        public void SetRenderActive(bool active)
        {
            if (showroomCam != null && showroomCam.enabled != active)
                showroomCam.enabled = active;
        }

        public void SelectCar(int index, PlayerCarController playerCar)
        {
            int count = PlayerCarController.Liveries.Length;
            SelectedCarIndex = ((index % count) + count) % count;
            SpawnCarForIndex(SelectedCarIndex);

            if (playerCar != null)
            {
                playerCar.ApplyLivery(SelectedCarIndex);
                var liv = PlayerCarController.Liveries[SelectedCarIndex];
                if (liv.vehicleKind == VehicleKind.Supercar && profiles != null && profiles.Length > 0)
                {
                    VehicleProfileSO p = profiles[SelectedCarIndex % profiles.Length];
                    if (p != null) playerCar.ApplyVehicleProfile(p);
                }
            }
        }

        public string GetCarTitle()
        {
            var liv = PlayerCarController.Liveries[SelectedCarIndex % PlayerCarController.Liveries.Length];
            return liv.name;
        }

        public void GetCarStats(out float speedNorm, out float accelNorm, out float handlingNorm, out float nitroNorm)
        {
            var liv = PlayerCarController.Liveries[SelectedCarIndex % PlayerCarController.Liveries.Length];
            if (liv.vehicleKind == VehicleKind.Superbike)
            {
                speedNorm = 0.94f; accelNorm = 0.96f; handlingNorm = 0.88f; nitroNorm = 0.84f;
                return;
            }
            if (liv.vehicleKind == VehicleKind.KekeNapep)
            {
                speedNorm = 0.68f; accelNorm = 0.82f; handlingNorm = 0.98f; nitroNorm = 0.90f;
                return;
            }
            if (liv.vehicleKind == VehicleKind.DanfoBus)
            {
                speedNorm = 0.74f; accelNorm = 0.70f; handlingNorm = 0.68f; nitroNorm = 0.95f;
                return;
            }
            if (profiles != null && profiles.Length > 0)
            {
                VehicleProfileSO p = profiles[SelectedCarIndex % profiles.Length];
                if (p != null)
                {
                    speedNorm = Mathf.Clamp01((p.maxSpeed * 3.6f) / 380f);
                    accelNorm = Mathf.Clamp01(p.acceleration / 65f);
                    handlingNorm = Mathf.Clamp01(p.steeringSpeed / 120f);
                    nitroNorm = Mathf.Clamp01(p.nitroCapacity / 10f);
                    return;
                }
            }
            speedNorm = 0.78f + (SelectedCarIndex % 3) * 0.06f;
            accelNorm = 0.74f + ((SelectedCarIndex + 1) % 3) * 0.07f;
            handlingNorm = 0.80f + ((SelectedCarIndex + 2) % 3) * 0.05f;
            nitroNorm = 0.75f + (SelectedCarIndex % 2) * 0.12f;
        }

        void SpawnCarForIndex(int index)
        {
            if (turntablePivot == null) return;
            if (currentCarObj != null) Destroy(currentCarObj);

            var liv = PlayerCarController.Liveries[index % PlayerCarController.Liveries.Length];
            currentCarObj = new GameObject("ShowroomCar_" + index);
            currentCarObj.transform.SetParent(turntablePivot, false);
            currentCarObj.transform.localPosition = Vector3.zero;
            currentCarObj.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
            SupercarMeshBuilder.Build(currentCarObj.transform, liv.bodyColor, liv.stripeColor, liv.underglowColor, false, liv.vehicleKind);
        }

        void Update()
        {
            if (showroomCam != null && showroomCam.enabled && turntablePivot != null)
            {
                turntablePivot.Rotate(0f, 24f * Time.unscaledDeltaTime, 0f, Space.World);
            }
        }

        void OnDestroy()
        {
            if (ShowroomTexture != null)
            {
                ShowroomTexture.Release();
                Destroy(ShowroomTexture);
            }
        }
    }
}
