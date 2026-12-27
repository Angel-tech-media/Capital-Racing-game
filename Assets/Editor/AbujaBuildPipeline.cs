#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AbujaBuildPipeline
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string AndroidPackageId = "com.abujaracestudio.abujastreetrace";
    private const string ApkOutputPath = "Build/CapitalRacingGame.apk";
    private const string WindowsOutputPath = "Build/CapitalRacingGame.exe";

    [MenuItem("Capital Racing Game/Configure Android Settings")]
    public static void ConfigureAndroidSettings()
    {
        PlayerSettings.companyName = "AbujaRaceStudio";
        PlayerSettings.productName = "Capital Racing Game";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackageId);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, AndroidPackageId);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;

        const string iconPath = "Assets/Art/app_icon.png";
        Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
        if (iconTex != null)
        {
            TextureImporter importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (importer != null && (!importer.isReadable || importer.npotScale != TextureImporterNPOTScale.None))
            {
                importer.isReadable = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
                iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            }
            PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { iconTex }, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { iconTex }, IconKind.Any);

            PlatformIconKind[] androidKinds =
            {
                AndroidPlatformIconKind.Adaptive,
                AndroidPlatformIconKind.Round,
                AndroidPlatformIconKind.Legacy
            };
            foreach (PlatformIconKind kind in androidKinds)
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                if (icons != null && icons.Length > 0)
                {
                    for (int i = 0; i < icons.Length; i++)
                    {
                        if (icons[i].maxLayerCount > 1)
                            icons[i].SetTextures(iconTex, iconTex);
                        else
                            icons[i].SetTextures(iconTex);
                    }
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                }
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("AbujaBuildPipeline: Android settings + City Gate app icon configured for Landscape IL2CPP ARM64 (API 35).");
    }

    [MenuItem("Capital Racing Game/Build Android APK")]
    public static void BuildAndroidApk()
    {
        ConfigureAndroidSettings();
        Directory.CreateDirectory("Build");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/AbujaCorridor.unity", ScenePath },
            locationPathName = ApkOutputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            string msg = $"AbujaBuildPipeline: Android APK build FAILED ({report.summary.result}) with {report.summary.totalErrors} errors.";
            Debug.LogError(msg);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            return;
        }

        Debug.Log($"AbujaBuildPipeline: Android APK built successfully at {Path.GetFullPath(ApkOutputPath)} ({report.summary.totalSize / (1024f * 1024f):0.0} MB).");
        if (Application.isBatchMode)
            EditorApplication.Exit(0);
    }

    [MenuItem("Capital Racing Game/Build Windows EXE")]
    public static void BuildWindowsExe()
    {
        Directory.CreateDirectory("Build");
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = WindowsOutputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            string msg = $"AbujaBuildPipeline: Windows EXE build FAILED ({report.summary.result}) with {report.summary.totalErrors} errors.";
            Debug.LogError(msg);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            return;
        }

        Debug.Log($"AbujaBuildPipeline: Windows EXE built successfully at {Path.GetFullPath(WindowsOutputPath)}.");
        if (Application.isBatchMode)
            EditorApplication.Exit(0);
    }
}
#endif
