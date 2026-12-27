using UnityEngine;

namespace AbujaRush.Core
{
    /// <summary>
    /// Lightweight Android haptic feedback helper with rate limiting and safe editor/PC fallback.
    /// </summary>
    public static class AbujaHaptics
    {
        private static float lastHapticTime = -10f;
        private const float MinInterval = 0.045f;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject vibrator;
        private static AndroidJavaClass vibrationEffectClass;
        private static int sdkInt = -1;
        private static bool initialized;

        private static void EnsureAndroidVibrator()
        {
            if (initialized)
                return;
            initialized = true;
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    sdkInt = version.GetStatic<int>("SDK_INT");
                }
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (sdkInt >= 26)
                    vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
            }
            catch
            {
                vibrator = null;
            }
        }
#endif

        public static void PulseTap() => Pulse(16, 85);
        public static void PulseDriftStart() => Pulse(26, 130);
        public static void PulseNitro() => Pulse(36, 175);
        public static void PulseShockwave() => Pulse(58, 240);

        public static void PulseImpact(float strength01)
        {
            float clamped = Mathf.Clamp01(strength01);
            long ms = (long)Mathf.Lerp(24f, 68f, clamped);
            int amp = (int)Mathf.Lerp(120f, 255f, clamped);
            Pulse(ms, amp);
        }

        public static void Pulse(long milliseconds, int amplitude = 160)
        {
            if (!AbujaGameSettings.HapticsEnabled)
                return;

            float now = Time.unscaledTime;
            if (now - lastHapticTime < MinInterval)
                return;
            lastHapticTime = now;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureAndroidVibrator();
                if (vibrator == null)
                    return;

                if (sdkInt >= 26 && vibrationEffectClass != null)
                {
                    int amp = Mathf.Clamp(amplitude, 1, 255);
                    using (var effect = vibrationEffectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amp))
                    {
                        vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Ignore devices without vibrator hardware
            }
#endif
        }
    }
}
