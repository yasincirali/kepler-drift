// Motion vocabulary (owner, 2026-12-07): no animation without a reason; entrances, exits and taps get their own duration and
// curve; springs for what the player touches, easing curves for what the game does on its own; nothing the player waits on runs
// longer than 400 ms. Every timing on the game screen lives here so the plan table (docs/sound-and-feel.md, "Motion timing")
// and the code cannot drift apart.
using UnityEngine;

namespace KeplerDrift.Game
{
    public static class Timing
    {
        // Touch responses (springs): settle times, not durations.
        public const float LockRingSettle = 0.14f;     // hold -> ring snaps from 0.9 to 1.0 radius
        public const float ProbeTurnSettle = 0.12f;    // release -> craft swings to the launch heading
        public const float ButtonSettle = 0.12f;       // button press 0.96 and back

        // Game-driven (easing).
        public const float PerfectBurst = 0.25f, HitBurst = 0.40f, SampleBurst = 0.30f;
        public const float ShakeDecay = 0.35f;
        public const float RelayPanel = 0.18f, RelayHalo = 0.26f;
        public const float GateDelay = 0.12f, GateOpen = 0.32f;    // cause first (relay), then effect (gate)
        public const float WrongWayFlash = 0.09f;                  // two flashes
        public const float SunHeatFollow = 0.20f;
        public const float CardIn = 0.28f, CardOut = 0.16f, CardStarStagger = 0.08f, CardButtonAt = 0.24f;
        public const float StoryCharsPerSecond = 40f, StoryButtonAt = 0.30f;
        // Round 4 (2026-12-08). Sling streak follows the probe, stage ring snaps in, shatter fragments fly out fast and fade.
        public const float SlingStreak = 0.35f, StageArmedRing = 0.22f, StageFireBurst = 0.45f, ShatterBurst = 0.38f, StageBob = 1.6f;
    }

    public static class Ease
    {
        public static float OutCubic(float t) { t = Mathf.Clamp01(t); float u = 1 - t; return 1 - u * u * u; }
        public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float InOutSine(float t) { t = Mathf.Clamp01(t); return 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI); }
        public static float OutExpo(float t) { t = Mathf.Clamp01(t); return t >= 1 ? 1 : 1 - Mathf.Pow(2, -10 * t); }
    }

    // Damped spring for touch responses. Parameterised by settle time and damping ratio instead of stiffness so the numbers read
    // like the plan table. Semi-implicit Euler, sub-stepped so a 30 fps hitch does not explode it. Allocation-free value type.
    public struct Spring
    {
        public float Value, Velocity;
        public void Step(float target, float settle, float zeta, float dt)
        {
            // Settle time ~ 4 / (zeta * omega) for 2% band.
            float omega = 4f / (Mathf.Max(0.01f, zeta) * Mathf.Max(0.01f, settle));
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8); float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                float a = -2f * zeta * omega * Velocity - omega * omega * (Value - target);
                Velocity += a * h; Value += Velocity * h;
            }
        }
        public void Snap(float v) { Value = v; Velocity = 0; }
    }
}
