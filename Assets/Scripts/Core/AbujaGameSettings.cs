using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using AbujaRush.Rendering;

namespace AbujaRush.Core
{
    public static class AbujaGameSettings
    {
        public enum GraphicsPreset { Low = 0, Medium = 1, High = 2 }

        public static GraphicsPreset ActivePreset { get; private set; } = GraphicsPreset.Medium;
        public static float TouchSensitivity { get; private set; } = 1.0f;
        public static bool HapticsEnabled { get; private set; } = true;
        public static bool TiltSteerEnabled { get; private set; } = false;

        public static void LoadAndApply()
        {
            int preset = PlayerPrefs.GetInt("AbujaRush_GraphicsPreset", Application.isMobilePlatform ? 0 : 2);
            TouchSensitivity = PlayerPrefs.GetFloat("AbujaRush_TouchSens", 1.0f);
            HapticsEnabled = PlayerPrefs.GetInt("AbujaRush_Haptics", 1) == 1;
            TiltSteerEnabled = PlayerPrefs.GetInt("AbujaRush_TiltSteer", 0) == 1;
            PlayerCarController.TiltSteerEnabled = TiltSteerEnabled;
            ApplyGraphicsPreset((GraphicsPreset)Mathf.Clamp(preset, 0, 2), save: false);
        }

        public static void ApplyGraphicsPreset(GraphicsPreset preset, bool save = true)
        {
            ActivePreset = preset;
            if (save)
            {
                PlayerPrefs.SetInt("AbujaRush_GraphicsPreset", (int)preset);
                PlayerPrefs.Save();
            }

            UniversalRenderPipelineAsset urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                urp.shadowDistance = preset == GraphicsPreset.Low ? 75f : (preset == GraphicsPreset.Medium ? 120f : 180f);
                urp.renderScale = preset == GraphicsPreset.Low ? 0.85f : (preset == GraphicsPreset.Medium ? 0.95f : 1.0f);
            }

            AbujaRenderingManager mgr = AbujaRenderingManager.Instance;
            if (mgr != null)
            {
                // Low preset keeps core look while trimming heavy screen-space passes for 60 FPS mobile
                mgr.SetTechniqueEnabled(3, preset >= GraphicsPreset.Medium); // AO
                mgr.SetTechniqueEnabled(6, preset >= GraphicsPreset.Medium); // Planar Reflections
            }
        }

        public static void SetTouchSensitivity(float value)
        {
            TouchSensitivity = Mathf.Clamp(value, 0.5f, 2.0f);
            PlayerPrefs.SetFloat("AbujaRush_TouchSens", TouchSensitivity);
            PlayerPrefs.Save();
        }

        public static void SetHapticsEnabled(bool enabled)
        {
            HapticsEnabled = enabled;
            PlayerPrefs.SetInt("AbujaRush_Haptics", enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetTiltSteerEnabled(bool enabled)
        {
            TiltSteerEnabled = enabled;
            PlayerCarController.TiltSteerEnabled = enabled;
            PlayerPrefs.SetInt("AbujaRush_TiltSteer", enabled ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
