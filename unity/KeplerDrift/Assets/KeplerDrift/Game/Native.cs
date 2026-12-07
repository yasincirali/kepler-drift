// Native services with no Unity equivalent: Assets/Plugins/iOS/KeplerNative.mm. Silent in the Editor; Android uses the
// Vibrator service with amplitude when the device supports it (API 26+), otherwise a single Handheld.Vibrate for strong pulses.
// Why a pattern of milliseconds and not named effects: the sound designer's numbers (Haptics.cs) map 1:1 to what the hand
// feels on both platforms, and the same array drives the iOS impact choice (see the .mm thresholds).
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace KeplerDrift.Game
{
    public static class Native
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void KeplerHaptic(int[] pattern, int n);
        [DllImport("__Internal")] static extern void KeplerHapticHold(int ms, float intensity);
        [DllImport("__Internal")] static extern int KeplerReduceMotion();
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator; static bool androidTried; static int sdk;
        static AndroidJavaObject Vibrator()
        {
            if (androidTried) return vibrator;
            androidTried = true;
            try
            {
                using (var ver = new AndroidJavaClass("android.os.Build$VERSION")) sdk = ver.GetStatic<int>("SDK_INT");
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            catch { vibrator = null; }
            return vibrator;
        }

        // [on, pause, on, ...] -> Android waveform: timings start with a 0 ms pause, amplitude grows with the pulse length
        // (12 ms ≈ light tap, 40+ ms ≈ heavy) like the iOS impact steps.
        static void Android(int[] p, int holdMs)
        {
            var v = Vibrator(); if (v == null) return;
            try
            {
                if (sdk < 26) { if (holdMs > 0 || p.Length > 0) v.Call("vibrate", (long)(holdMs > 0 ? holdMs : p[0])); return; }
                long[] t; int[] a;
                if (holdMs > 0) { t = new long[] { 0, holdMs }; a = new[] { 0, 200 }; }
                else
                {
                    t = new long[p.Length + 1]; a = new int[p.Length + 1]; t[0] = 0; a[0] = 0;
                    for (int i = 0; i < p.Length; i++)
                    {
                        t[i + 1] = p[i];
                        a[i + 1] = i % 2 == 1 ? 0 : Mathf.Clamp(60 + (p[i] - 8) * 5, 60, 255);
                    }
                }
                using (var eff = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var w = eff.CallStatic<AndroidJavaObject>("createWaveform", t, a, -1))
                    v.Call("vibrate", w);
            }
            catch { }
        }
#endif

        public static void Haptic(int[] pattern)
        {
            if (pattern == null || pattern.Length == 0) return;
#if UNITY_IOS && !UNITY_EDITOR
            try { KeplerHaptic(pattern, pattern.Length); } catch { }
#elif UNITY_ANDROID && !UNITY_EDITOR
            Android(pattern, 0);
#endif
        }

        // A sustained buzz (the long signal pulse). iOS: Core Haptics continuous event; Android: one waveform segment.
        public static void HapticHold(int ms, float intensity)
        {
            if (ms <= 0) return;
#if UNITY_IOS && !UNITY_EDITOR
            try { KeplerHapticHold(ms, intensity); } catch { }
#elif UNITY_ANDROID && !UNITY_EDITOR
            Android(null, ms);
#endif
        }

        public static bool ReduceMotion()
        {
#if UNITY_IOS && !UNITY_EDITOR
            try { return KeplerReduceMotion() != 0; } catch { return false; }
#else
            return false;
#endif
        }
    }
}
