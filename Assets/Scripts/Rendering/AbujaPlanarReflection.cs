using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AbujaRush.Rendering
{
    [DefaultExecutionOrder(200)]
    public class AbujaPlanarReflection : MonoBehaviour
    {
        public bool reflectionEnabled = true;

        private Camera reflectionCamera;
        private RenderTexture reflectionRT;
        private Texture2D fallbackBlackTex;
        private bool isRendering;
        private int currentResolution;
        private PlayerCarController cachedPlayer;
        private bool jabiCenterComputed;
        private float jabiCenterX;
        private float jabiCenterZ;

        private static readonly int IdPlanarTex = Shader.PropertyToID("_AbujaPlanarReflectionTex");

        public bool IsReflectionEnabled => reflectionEnabled;
        public RenderTexture ReflectionRT => reflectionRT;
        public int CurrentResolution => currentResolution;

        void Awake()
        {
            EnsureFallbackTexture();
            EnsureReflectionResources();
            Shader.SetGlobalTexture(IdPlanarTex, reflectionEnabled && reflectionRT != null ? (Texture)reflectionRT : fallbackBlackTex);
        }

        void OnDisable()
        {
            Shader.SetGlobalTexture(IdPlanarTex, fallbackBlackTex != null ? fallbackBlackTex : Texture2D.blackTexture);
        }

        void OnDestroy()
        {
            if (reflectionRT != null)
            {
                reflectionRT.Release();
                Destroy(reflectionRT);
                reflectionRT = null;
            }
            if (reflectionCamera != null)
            {
                Destroy(reflectionCamera.gameObject);
                reflectionCamera = null;
            }
            if (fallbackBlackTex != null)
            {
                Destroy(fallbackBlackTex);
                fallbackBlackTex = null;
            }
        }

        public void SetReflectionEnabled(bool enabled)
        {
            reflectionEnabled = enabled;
            if (!enabled)
            {
                EnsureFallbackTexture();
                Shader.SetGlobalTexture(IdPlanarTex, fallbackBlackTex);
            }
            else if (reflectionRT != null)
            {
                Shader.SetGlobalTexture(IdPlanarTex, reflectionRT);
            }
        }

        void EnsureFallbackTexture()
        {
            if (fallbackBlackTex != null)
                return;
            fallbackBlackTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "Abuja_PlanarFallbackBlack",
                hideFlags = HideFlags.HideAndDontSave
            };
            fallbackBlackTex.SetPixel(0, 0, Color.black);
            fallbackBlackTex.Apply();
        }

        void EnsureReflectionResources()
        {
            int targetRes = GetTargetResolution();
            if (reflectionRT == null || currentResolution != targetRes)
            {
                if (reflectionRT != null)
                {
                    reflectionRT.Release();
                    Destroy(reflectionRT);
                }
                currentResolution = targetRes;
                reflectionRT = new RenderTexture(currentResolution, currentResolution, 16, RenderTextureFormat.ARGBHalf)
                {
                    name = "AbujaPlanarReflectionRT",
                    useMipMap = false,
                    autoGenerateMips = false,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                reflectionRT.Create();
            }

            if (reflectionCamera == null)
            {
                GameObject camObj = new GameObject("AbujaPlanarReflectionCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                camObj.transform.SetParent(transform, false);
                reflectionCamera = camObj.AddComponent<Camera>();
                reflectionCamera.enabled = false;

                UniversalAdditionalCameraData camData = camObj.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = false;
                camData.renderShadows = false;
                camData.requiresDepthOption = CameraOverrideOption.Off;
                camData.requiresColorOption = CameraOverrideOption.Off;
                camData.antialiasing = AntialiasingMode.None;
            }
        }

        int GetTargetResolution()
        {
            if (Application.isMobilePlatform) return 256;
            int q = QualitySettings.GetQualityLevel();
            if (q <= 0) return 256;
            if (q == 1) return 512;
            return 512; // Balanced 60 FPS PC default (High uses crisp bilinear + mip-free planar pass)
        }

        void LateUpdate()
        {
            if (isRendering || !reflectionEnabled)
                return;

            AbujaRenderingManager mgr = AbujaRenderingManager.Instance;
            if (mgr != null && mgr.CurrentWetness <= 0.02f && !IsNearJabiLake())
            {
                Shader.SetGlobalTexture(IdPlanarTex, fallbackBlackTex);
                return;
            }

            Camera mainCam = Camera.main;
            if (mainCam == null)
                return;

            EnsureReflectionResources();

            float planeY = ComputeReflectionPlaneY(mainCam);
            Vector3 normal = Vector3.up;
            Vector3 pos = new Vector3(mainCam.transform.position.x, planeY, mainCam.transform.position.z);

            // Sync camera intrinsics
            reflectionCamera.CopyFrom(mainCam);
            reflectionCamera.enabled = false;
            reflectionCamera.targetTexture = reflectionRT;
            reflectionCamera.clearFlags = mainCam.clearFlags;
            reflectionCamera.backgroundColor = mainCam.backgroundColor;
            reflectionCamera.farClipPlane = Mathf.Min(mainCam.farClipPlane, 3500f);

            // Householder plane reflection matrix
            float d = -Vector3.Dot(normal, pos);
            Vector4 reflectionPlane = new Vector4(normal.x, normal.y, normal.z, d);
            Matrix4x4 reflectionMat = Matrix4x4.identity;
            CalculateReflectionMatrix(ref reflectionMat, reflectionPlane);

            Vector3 reflectedPos = reflectionMat.MultiplyPoint(mainCam.transform.position);
            reflectionCamera.worldToCameraMatrix = mainCam.worldToCameraMatrix * reflectionMat;

            // Mirror pitch/yaw for accurate skybox orientation & frustum culling
            Vector3 fwd = mainCam.transform.forward;
            Vector3 up = mainCam.transform.up;
            Vector3 refFwd = reflectionMat.MultiplyVector(fwd);
            Vector3 refUp = reflectionMat.MultiplyVector(up);
            reflectionCamera.transform.position = reflectedPos;
            reflectionCamera.transform.rotation = Quaternion.LookRotation(refFwd, refUp);

            // Oblique near clip plane to hide geometry below the road/water surface
            Vector4 clipPlaneCam = CameraSpacePlane(reflectionCamera, pos, normal, 1.0f, 0.08f);
            reflectionCamera.projectionMatrix = mainCam.CalculateObliqueMatrix(clipPlaneCam);

            // Disable post-process on reflection pass explicitly
            UniversalAdditionalCameraData refData = reflectionCamera.GetComponent<UniversalAdditionalCameraData>();
            if (refData != null)
            {
                refData.renderPostProcessing = false;
                refData.renderShadows = false;
            }

            isRendering = true;
            bool prevInvertCulling = GL.invertCulling;
            try
            {
                GL.invertCulling = true;
                var request = new UniversalRenderPipeline.SingleCameraRequest
                {
                    destination = reflectionRT
                };
                if (RenderPipeline.SupportsRenderRequest(reflectionCamera, request))
                    RenderPipeline.SubmitRenderRequest(reflectionCamera, request);
                Shader.SetGlobalTexture(IdPlanarTex, reflectionRT);
            }
            finally
            {
                GL.invertCulling = prevInvertCulling;
                isRendering = false;
            }
        }

        float ComputeReflectionPlaneY(Camera mainCam)
        {
            if (cachedPlayer == null)
                cachedPlayer = FindFirstObjectByType<PlayerCarController>();

            if (IsNearJabiLake() && AbujaRealGisData.IsLoaded)
                return AbujaRealGisData.Data.jabiWaterY;

            if (cachedPlayer != null)
            {
                Vector3 p = cachedPlayer.transform.position;
                if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f))
                    return hit.point.y;
                return RaceWorldBuilder.GetRoadSurfaceY(p.x, p.z, p.y - 0.66f);
            }
            return 0f;
        }

        bool IsNearJabiLake()
        {
            if (!AbujaRealGisData.IsLoaded)
                return false;
            var polyX = AbujaRealGisData.Data.jabiPolyX;
            var polyZ = AbujaRealGisData.Data.jabiPolyZ;
            if (polyX == null || polyZ == null || polyX.Length < 3 || polyZ.Length < 3)
                return false;
            if (!jabiCenterComputed)
            {
                float sx = 0f, sz = 0f;
                int n = Mathf.Min(polyX.Length, polyZ.Length);
                for (int i = 0; i < n; i++) { sx += polyX[i]; sz += polyZ[i]; }
                jabiCenterX = sx / n;
                jabiCenterZ = sz / n;
                jabiCenterComputed = true;
            }
            Camera mainCam = Camera.main;
            if (mainCam == null)
                return false;
            float dx = mainCam.transform.position.x - jabiCenterX;
            float dz = mainCam.transform.position.z - jabiCenterZ;
            return (dx * dx + dz * dz) <= (280f * 280f);
        }

        static Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign, float clipPlaneOffset)
        {
            Vector3 offsetPos = pos + normal * clipPlaneOffset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cPos = m.MultiplyPoint(offsetPos);
            Vector3 cNormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPos, cNormal));
        }

        static void CalculateReflectionMatrix(ref Matrix4x4 mat, Vector4 plane)
        {
            mat.m00 = 1f - 2f * plane[0] * plane[0];
            mat.m01 = -2f * plane[0] * plane[1];
            mat.m02 = -2f * plane[0] * plane[2];
            mat.m03 = -2f * plane[3] * plane[0];

            mat.m10 = -2f * plane[1] * plane[0];
            mat.m11 = 1f - 2f * plane[1] * plane[1];
            mat.m12 = -2f * plane[1] * plane[2];
            mat.m13 = -2f * plane[3] * plane[1];

            mat.m20 = -2f * plane[2] * plane[0];
            mat.m21 = -2f * plane[2] * plane[1];
            mat.m22 = 1f - 2f * plane[2] * plane[2];
            mat.m23 = -2f * plane[3] * plane[2];

            mat.m30 = 0f;
            mat.m31 = 0f;
            mat.m32 = 0f;
            mat.m33 = 1f;
        }
    }
}
