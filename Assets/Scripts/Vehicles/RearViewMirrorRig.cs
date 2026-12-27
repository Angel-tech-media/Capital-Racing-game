using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AbujaRush.Vehicles
{
    /// <summary>
    /// Renders a live rear-facing reflection into the player car's left & right side mirrors
    /// exclusively when CameraFollow is in First-Person Cockpit mode (zero cost in Chase/Hood).
    /// </summary>
    public class RearViewMirrorRig : MonoBehaviour
    {
        private Camera rearCamera;
        private RenderTexture mirrorRT;
        private Material mirrorMat;
        private CameraFollow camFollow;

        public void Initialize(Transform bodyRoot, Transform leftMirrorHousing, Transform rightMirrorHousing)
        {
            if (bodyRoot == null)
                return;

            mirrorRT = new RenderTexture(256, 128, 16, RenderTextureFormat.Default)
            {
                name = "CockpitSideMirrorRT",
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear
            };
            mirrorRT.Create();

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("UI/Default");
            if (unlitShader == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                var tmpRend = tmp.GetComponent<Renderer>();
                mirrorMat = new Material(tmpRend.sharedMaterial);
                DestroyImmediate(tmp);
            }
            else
            {
                mirrorMat = new Material(unlitShader);
            }
            mirrorMat.mainTexture = mirrorRT;
            // Flip U horizontally so the reflection reads like a real car mirror
            mirrorMat.mainTextureScale = new Vector2(-1f, 1f);
            mirrorMat.mainTextureOffset = new Vector2(1f, 0f);
            if (mirrorMat.HasProperty("_BaseMap"))
            {
                mirrorMat.SetTexture("_BaseMap", mirrorRT);
                mirrorMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                mirrorMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            }
            if (mirrorMat.HasProperty("_BaseColor"))
                mirrorMat.SetColor("_BaseColor", Color.white);

            GameObject camObj = new GameObject("CockpitRearViewCamera");
            camObj.transform.SetParent(bodyRoot, false);
            camObj.transform.localPosition = new Vector3(0f, 0.78f, 0.10f);
            camObj.transform.localRotation = Quaternion.Euler(3f, 180f, 0f);

            rearCamera = camObj.AddComponent<Camera>();
            rearCamera.targetTexture = mirrorRT;
            rearCamera.fieldOfView = 58f;
            rearCamera.nearClipPlane = 0.6f;
            rearCamera.farClipPlane = 420f;
            rearCamera.depth = -5f;
            rearCamera.allowHDR = false;
            rearCamera.allowMSAA = false;
            rearCamera.enabled = false;

            var urpData = camObj.GetComponent<UniversalAdditionalCameraData>();
            if (urpData == null)
                urpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderShadows = false;
            urpData.renderPostProcessing = false;
            urpData.antialiasing = AntialiasingMode.None;

            if (leftMirrorHousing != null)
                CreateMirrorGlass(leftMirrorHousing, "MirrorGlass_L", new Vector3(0f, 0f, -0.52f), new Vector3(0.84f, 0.78f, 1f), Quaternion.Euler(0f, 168f, 0f));
            if (rightMirrorHousing != null)
                CreateMirrorGlass(rightMirrorHousing, "MirrorGlass_R", new Vector3(0f, 0f, -0.52f), new Vector3(0.84f, 0.78f, 1f), Quaternion.Euler(0f, 192f, 0f));
        }

        private void CreateMirrorGlass(Transform housing, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot)
        {
            GameObject glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = name;
            glass.transform.SetParent(housing, false);
            glass.transform.localPosition = localPos;
            glass.transform.localRotation = localRot;
            glass.transform.localScale = localScale;

            Collider col = glass.GetComponent<Collider>();
            if (col != null)
                DestroyImmediate(col);

            Renderer rend = glass.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mirrorMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }

        void LateUpdate()
        {
            if (rearCamera == null)
                return;

            if (camFollow == null && Camera.main != null)
                camFollow = Camera.main.GetComponent<CameraFollow>();

            bool shouldRender = camFollow != null && camFollow.IsCockpitMode;
            if (rearCamera.enabled != shouldRender)
                rearCamera.enabled = shouldRender;
        }

        void OnDestroy()
        {
            if (mirrorRT != null)
            {
                mirrorRT.Release();
                Destroy(mirrorRT);
            }
            if (mirrorMat != null)
                Destroy(mirrorMat);
        }
    }
}
