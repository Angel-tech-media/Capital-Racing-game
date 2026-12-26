#if UNITY_EDITOR
using AbujaRush.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class AbujaStage2SetupTool
{
    private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string PcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
    private const string MobileRendererPath = "Assets/Settings/Mobile_Renderer.asset";
    private const string MobileRpAssetPath = "Assets/Settings/Mobile_RPAsset.asset";
    private const string VisualResourcesPath = "Assets/Resources/Stage2VisualResources.asset";

    [MenuItem("Abuja Rush/Stage 2/Configure URP Renderer Features")]
    public static void ConfigureUrpRendererFeatures()
    {
        AbujaRenderingManager.SetDefaultGlobals();

        ConfigureRpAsset(PcRpAssetPath, true);
        ConfigureRpAsset(MobileRpAssetPath, true);
        ConfigureRendererData(PcRendererPath, tuneSsao: true);
        ConfigureRendererData(MobileRendererPath, tuneSsao: false);

        // Ensure Assets/Resources/Stage2VisualResources.asset caches all 7 custom shaders so builds never strip them
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        Stage2VisualResources res = AssetDatabase.LoadAssetAtPath<Stage2VisualResources>(VisualResourcesPath);
        if (res == null)
        {
            res = ScriptableObject.CreateInstance<Stage2VisualResources>();
            AssetDatabase.CreateAsset(res, VisualResourcesPath);
        }
        res.atmosphericSky = Shader.Find("Abuja/AtmosphericSky");
        res.wetAsphalt = Shader.Find("Abuja/WetAsphalt");
        res.foliageTranslucency = Shader.Find("Abuja/FoliageTranslucency");
        res.waterCaustics = Shader.Find("Abuja/WaterCaustics");
        res.carPaintFresnel = Shader.Find("Abuja/CarPaintFresnel");
        res.asoRock = Shader.Find("Abuja/AsoRock");
        res.volumetricFog = Shader.Find("Abuja/VolumetricFog");
        EditorUtility.SetDirty(res);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("AbujaStage2SetupTool: Stage 2 URP configuration saved cleanly (PC + Mobile).");
    }

    private static void ConfigureRpAsset(string path, bool requireDepthAndOpaque)
    {
        UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
        if (rpAsset == null) return;
        SerializedObject rpSo = new SerializedObject(rpAsset);
        SetBoolIfExists(rpSo, "m_SupportsHDR", true);
        SetBoolIfExists(rpSo, "m_RequireDepthTexture", requireDepthAndOpaque);
        SetBoolIfExists(rpSo, "m_RequireOpaqueTexture", requireDepthAndOpaque);
        SetBoolIfExists(rpSo, "m_SoftShadowsSupported", true);
        rpSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(rpAsset);
    }

    private static void ConfigureRendererData(string path, bool tuneSsao)
    {
        UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (rendererData == null)
        {
            Debug.LogWarning($"AbujaStage2SetupTool: Could not load {path}");
            return;
        }

        bool hasVolFog = false;
        if (rendererData.rendererFeatures != null)
        {
            foreach (ScriptableRendererFeature feat in rendererData.rendererFeatures)
            {
                if (feat == null) continue;
                if (tuneSsao && feat.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    SerializedObject ssaoSo = new SerializedObject(feat);
                    SetBoolIfExists(ssaoSo, "m_Active", true);
                    SerializedProperty settings = ssaoSo.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        SetFloatRelative(settings, "Intensity", 0.58f);
                        SetFloatRelative(settings, "DirectLightingStrength", 0.25f);
                        SetFloatRelative(settings, "Radius", 0.75f);
                    }
                    ssaoSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feat);
                }
                else if (feat is AbujaVolumetricFogFeature)
                {
                    hasVolFog = true;
                }
            }
        }

        if (!hasVolFog)
        {
            AbujaVolumetricFogFeature volFog = ScriptableObject.CreateInstance<AbujaVolumetricFogFeature>();
            volFog.name = "AbujaVolumetricFogFeature";
            volFog.SetActive(true);
            AssetDatabase.AddObjectToAsset(volFog, rendererData);

            SerializedObject rSo = new SerializedObject(rendererData);
            SerializedProperty listProp = rSo.FindProperty("m_RendererFeatures");
            int idx = listProp.arraySize;
            listProp.InsertArrayElementAtIndex(idx);
            listProp.GetArrayElementAtIndex(idx).objectReferenceValue = volFog;
            rSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();

            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(volFog, out string _, out long localId))
            {
                SerializedObject mapSo = new SerializedObject(rendererData);
                SerializedProperty mapProp = mapSo.FindProperty("m_RendererFeatureMap");
                if (mapProp != null)
                {
                    while (mapProp.arraySize <= idx)
                        mapProp.InsertArrayElementAtIndex(mapProp.arraySize);
                    mapProp.GetArrayElementAtIndex(idx).longValue = localId;
                    mapSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            rendererData.SetDirty();
            EditorUtility.SetDirty(rendererData);
            Debug.Log($"AbujaStage2SetupTool: Added AbujaVolumetricFogFeature to {path}.");
        }
    }

    [MenuItem("Abuja Rush/Stage 2/Audit Stage 2 Rendering Setup")]
    public static void AuditStage2RenderingSetup()
    {
        string[] shaders =
        {
            "Abuja/AtmosphericSky",
            "Abuja/WetAsphalt",
            "Abuja/FoliageTranslucency",
            "Abuja/WaterCaustics",
            "Abuja/CarPaintFresnel",
            "Abuja/AsoRock",
            "Abuja/VolumetricFog"
        };

        int ok = 0;
        foreach (string sName in shaders)
        {
            Shader s = Shader.Find(sName);
            bool valid = s != null && s.isSupported;
            if (valid) ok++;
            Debug.Log($"[Stage2 Audit] Shader '{sName}' -> {(valid ? "OK" : "MISSING/UNSUPPORTED")}");
        }

        UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
        bool hasSsao = false, hasVolFog = false;
        if (rendererData != null && rendererData.rendererFeatures != null)
        {
            foreach (ScriptableRendererFeature f in rendererData.rendererFeatures)
            {
                if (f == null) continue;
                if (f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")) hasSsao = true;
                if (f is AbujaVolumetricFogFeature) hasVolFog = true;
            }
        }
        Debug.Log($"[Stage2 Audit] PC_Renderer features: SSAO={hasSsao}, VolumetricFog={hasVolFog}");

        UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
        Debug.Log($"[Stage2 Audit] PC_RPAsset HDR={(rpAsset != null && rpAsset.supportsHDR)}, DepthTex={(rpAsset != null && rpAsset.supportsCameraDepthTexture)}, OpaqueTex={(rpAsset != null && rpAsset.supportsCameraOpaqueTexture)}, SoftShadows={(rpAsset != null && rpAsset.supportsSoftShadows)}");
        Debug.Log($"[Stage2 Audit] Summary: {ok}/{shaders.Length} custom shaders ready.");
    }

    private static void SetBoolIfExists(SerializedObject so, string propName, bool val)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.boolValue = val;
    }

    private static void SetFloatRelative(SerializedProperty parent, string relName, float val)
    {
        SerializedProperty p = parent.FindPropertyRelative(relName);
        if (p != null) p.floatValue = val;
    }
}
#endif
