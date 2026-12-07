// The scene's single root: drives OrbitEngine at a fixed 60 Hz step, turns the finger into engine input, and dispatches events
// to the presentation (Sfx, Haptics, Hud, hit-stop). NO rules here; rules are in Core (checked by MissionBot without Unity).
// Why a fixed step, not Time.deltaTime: the rules are frame based (0.055 rad/frame, heat 1%/frame); a variable step would
// give a different game on ProMotion (120 Hz) than on a 60 Hz device. Accumulated time is capped at 0.1 s so returning from
// the background causes no physics "catch-up" burst (same as the prototype).
// Input: Input System (Pointer.current: touch and mouse through one path). The project setting is switched to "Both" on the
// first CI build and the old input backend may run until Unity restarts; so without ENABLE_INPUT_SYSTEM it falls back to the old Input.
using System.Collections.Generic;
using UnityEngine;
using KeplerDrift.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeplerDrift.Game
{
    [DefaultExecutionOrder(-50)]
    public sealed class GameRoot : MonoBehaviour
    {
        // Tap thresholds match the prototype: 180 ms and 8 px (world px, not screen px, so it feels the same on a tablet).
        public const float TapSeconds = 0.18f, TapPx = 8f;
        const double StepSeconds = 1.0 / 60.0;
        const float HitStopSeconds = 0.07f;   // 70 ms: gives a hit "weight"; drawing continues, game time stops

        public static GameRoot Instance { get; private set; }
        public OrbitEngine Engine { get; private set; }
        public Hud HudLayer { get; private set; }
        public bool Paused;              // for frozen moments in ScreenshotTour
        public bool ReduceMotion;        // iOS Reduce Motion (Native.cs); read at boot and on every restart
        // The mystery signal starts 60 frames (1 s) after docking, once the stars have landed, and plays three times, then the
        // card goes quiet: a looping beep under a menu is noise, not story.
        const int SignalDelay = 60, SignalRepeats = 3;

        Camera cam; ProbeView probeView; readonly List<BodyView> bodyViews = new List<BodyView>();
        readonly List<Transform> rockViews = new List<Transform>(), sampleViews = new List<Transform>(); Transform stationView;
        Sfx sfx; Haptics haptics; Fx fx; PuzzleView puzzle; Backdrop backdrop; string missionId = "mars";
        double accumulator; float freezeUntil; int endFrames;
        bool pressed, moved, ignore; float pressTime; Vector2 pressPos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // The scene is built from code in CiBuild; if the root is missing (an empty scene opened by hand) it is created so the game still starts.
            if (FindFirstObjectByType<GameRoot>() == null) new GameObject("GameRoot").AddComponent<GameRoot>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;   // the fixed step is 60; a higher frame rate only costs battery
            cam = Camera.main;
            if (cam == null) { var g = new GameObject("Camera"); g.tag = "MainCamera"; cam = g.AddComponent<Camera>(); }
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x05, 0x07, 0x0d, 0xff);   // prototype COL.bg
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
            sfx = new GameObject("Sfx").AddComponent<Sfx>(); sfx.transform.SetParent(transform);
            haptics = new Haptics();
            fx = new GameObject("Fx").AddComponent<Fx>(); fx.transform.SetParent(transform);
            // Backdrop outlives restarts (its name does not start with "world_"): the stars must not jump on retry.
            backdrop = new GameObject("Backdrop").AddComponent<Backdrop>(); backdrop.transform.SetParent(transform);
            HudLayer = new GameObject("Hud").AddComponent<Hud>(); HudLayer.transform.SetParent(transform);
            HudLayer.OnRetry = Restart;
            HudLayer.OnNext = () => { missionId = Mission.NextId(missionId); Restart(); };
            HudLayer.OnMuteChanged = m => sfx.Muted = m;
            Restart();
        }

        public void Restart()
        {
            foreach (Transform c in transform) if (c.name.StartsWith("world_")) Destroy(c.gameObject);
            bodyViews.Clear(); rockViews.Clear(); sampleViews.Clear();
            ReduceMotion = Native.ReduceMotion(); fx.ReduceMotion = ReduceMotion; backdrop.ReduceMotion = ReduceMotion; BodyView.reduceMotion = ReduceMotion;
            Engine = new OrbitEngine(Mission.ById(missionId)) { ReduceMotion = ReduceMotion };
            var worldRoot = new GameObject("world_" + Time.frameCount).transform; worldRoot.SetParent(transform);
            puzzle = new GameObject("puzzle").AddComponent<PuzzleView>(); puzzle.transform.SetParent(worldRoot); puzzle.Setup(Engine.Mission);
            foreach (var b in Engine.Mission.Bodies)
            {
                var v = new GameObject("body_" + b.Id).AddComponent<BodyView>(); v.transform.SetParent(worldRoot); v.Setup(b); bodyViews.Add(v);
            }
            backdrop.Setup((float)Engine.Mission.Width, (float)Engine.Mission.View, cam.transform);
            // Art round 3: lit, lumpy rocks (three variants, same sun as the planets) instead of grey circles; the sprite is a bit
            // larger than the hit radius because the lumpy edge sits inside the unit circle (edge ~0.78-0.97).
            for (int i = 0; i < Engine.Mission.Rocks.Count; i++)
            {
                var r = Engine.Mission.Rocks[i]; var t = Marker(worldRoot, "rock", (float)r.S * 2.2f, Color.white);
                t.GetComponent<SpriteRenderer>().sprite = Art.Rock(i); rockViews.Add(t);
            }
            // Sample pod: a small cyan core inside a soft glow, so it reads as "pick me up" against the stars from across the screen.
            foreach (var s in Engine.Mission.Samples)
            {
                var t = Marker(worldRoot, "sample", 7, new Color(0.7f, 0.92f, 1f));
                var halo = Marker(t, "glow", 1, new Color(0.5f, 0.85f, 1f, 0.45f)); halo.localScale = Vector3.one * 4.5f;
                halo.GetComponent<SpriteRenderer>().sprite = Art.Glow(); halo.GetComponent<SpriteRenderer>().sortingOrder = 1;
                sampleViews.Add(t);
            }
            // Station: the faint capture circle stays (it is the target the player aims for), with a real station drawn on it:
            // a ring hub and long panels (prototype drawStation), larger than a relay so the two never read as the same object.
            stationView = Marker(worldRoot, "station", (float)Station.CaptureR * 2, new Color(0.5f, 0.85f, 1f, 0.12f));
            var hub = Art.Craft(stationView, "craft", 0.22f, 0.36f, new Color(0.85f, 0.88f, 0.92f), new Color(0.2f, 0.32f, 0.52f), 3);
            hub.localPosition = new Vector3(0, 0, -0.05f);
            probeView = new GameObject("probe").AddComponent<ProbeView>(); probeView.transform.SetParent(worldRoot);
            accumulator = 0; freezeUntil = 0; endFrames = 0; pressed = false; ignore = true;
            sfx.ResetHum(); sfx.Static(false);
            HudLayer.Begin(Engine);
            Sync();
        }

        Transform Marker(Transform parent, string name, float diameter, Color color)
        {
            var g = new GameObject(name); g.transform.SetParent(parent);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = BodyView.Circle(); sr.color = color; sr.sortingOrder = 2;
            g.transform.localScale = Vector3.one * diameter;
            return g.transform;
        }

        // World px (y down) -> Unity units (y up). 1 unit = 1 prototype px: numbers read the same as in the spec.
        public static Vector3 World(double x, double y, float z = 0) { return new Vector3((float)x, (float)-y, z); }

        void Update()
        {
            ReadInput();
            if (!Paused)
            {
                accumulator += Mathf.Min(0.1f, Time.unscaledDeltaTime);
                while (accumulator >= StepSeconds)
                {
                    if (freezeUntil > 0)
                    {
                        // Hit-stop: accumulated time is dropped so there is no "catch-up" jump after the freeze.
                        if (Time.unscaledTime < freezeUntil) { accumulator = 0; break; }
                        freezeUntil = 0;
                    }
                    Engine.Step(); accumulator -= StepSeconds;
                    if (Engine.Mode != Mode.Play) endFrames++;
                    DispatchEvents();
                    StepSignal();
                }
            }
            Sync();
        }

        void ReadInput()
        {
            bool down, up; Vector2 pos;
#if ENABLE_INPUT_SYSTEM
            var p = Pointer.current;
            if (p == null) return;
            down = p.press.wasPressedThisFrame; up = p.press.wasReleasedThisFrame; pos = p.position.ReadValue();
#else
            down = UnityEngine.Input.GetMouseButtonDown(0); up = UnityEngine.Input.GetMouseButtonUp(0); pos = UnityEngine.Input.mousePosition;
#endif
            if (down)
            {
                // Hud buttons (sound, Retry) before game input: that touch does not count as fuel/lock.
                if (HudLayer.OverButton(pos)) { ignore = true; return; }
                pressed = true; pressTime = Time.unscaledTime; pressPos = pos; moved = false; ignore = false;
                sfx.Wake();
                if (Engine.Mode != Mode.Play)
                {
                    // On the end panel any touch restarts after 40 frames (~0.7 s); an earlier touch is swallowed so the frantic
                    // tap that lost the last shield does not skip the panel instantly.
                    if (endFrames > 40) { if (Engine.Mode == Mode.Done) missionId = Mission.NextId(missionId); Restart(); }
                    ignore = true; return;
                }
                Engine.Hold();
            }
            if (pressed && !moved && WorldPx(pos - pressPos) > TapPx) moved = true;
            if (up && pressed)
            {
                pressed = false;
                if (ignore || Engine.Mode != Mode.Play) return;
                bool tap = !moved && Time.unscaledTime - pressTime < TapSeconds;
                Engine.Release(tap);
            }
            // TODO(pointercancel): if a system gesture (Notification Centre) cancels the touch it must not count as a tap (prototype onUp(e, true)).
        }

        float WorldPx(Vector2 screen) { return screen.magnitude * (cam.orthographicSize * 2f) / Mathf.Max(1, Screen.height); }

        int SignalFrame()
        {
            if (Engine.Mode != Mode.Done || !Engine.Mission.Signal) return -1;
            int sf = endFrames - SignalDelay;
            return sf < 0 ? -1 : System.Math.Min(sf, SignalPattern.Period * SignalRepeats - 1);
        }

        // One read of SignalPattern per fixed step drives sound and haptic; the Hud reads the same frame for the waveform.
        void StepSignal()
        {
            if (Engine.Mode != Mode.Done || !Engine.Mission.Signal) return;
            int sf = endFrames - SignalDelay;
            if (sf == 0) sfx.Static(true);
            if (sf == SignalPattern.Period * SignalRepeats) sfx.Static(false);
            if (sf < 0 || sf >= SignalPattern.Period * SignalRepeats) return;
            int p = SignalPattern.StartsAt(sf);
            if (p < 0) return;
            bool isLong = SignalPattern.IsLong(p);
            sfx.SignalPulse(isLong); haptics.SignalPulse(isLong);
        }

        // Event -> VFX. Sizes in prototype px. Colours: cyan = system/neutral, white/gold = reward, amber = warning/penalty;
        // every one of these also has a HUD word and a sound (three-channel rule), so colour is never the only carrier.
        static readonly Color FxCyan = new Color(0.5f, 0.85f, 1f), FxGold = new Color(1f, 0.81f, 0.43f), FxAmber = new Color(1f, 0.7f, 0.28f), FxWhite = new Color(1f, 1f, 1f, 0.9f);
        void Vfx(EventRecord ev)
        {
            var p = Engine.Probe; var pos = World(p.X, p.Y, -0.3f);
            switch (ev.Kind)
            {
                case GameEvent.Lock:
                    if (p.Lock != null) fx.Ring(World(p.Lock.X, p.Lock.Y, -0.2f), new Color(FxCyan.r, FxCyan.g, FxCyan.b, 0.5f), (float)p.Lock.RingR * 1.12f, (float)p.Lock.RingR, 0.22f, 2f);
                    break;
                case GameEvent.Perfect:
                {
                    int c = System.Math.Min(ev.Value, 5);
                    fx.Ring(pos, ev.Value >= 3 ? FxGold : FxWhite, 6, 34 + c * 6, Timing.PerfectBurst, 2.5f);
                    fx.Burst(pos, ev.Value >= 3 ? FxGold : FxWhite, 8 + c * 3, 120 + c * 20, Timing.PerfectBurst, 3.5f);
                    break;
                }
                case GameEvent.Burn:
                {
                    // Flame out of the back: a narrow cone opposite the velocity (World flips y, hence -Vy).
                    var back = new Vector2((float)-p.Vx, (float)p.Vy);
                    fx.Burst(pos, FxAmber, 10, 140, 0.32f, 4f, back, 40f); fx.Burst(pos, FxWhite, 5, 90, 0.2f, 3f, back, 25f);
                    break;
                }
                case GameEvent.Hit: fx.Burst(pos, FxAmber, 14, 150, Timing.HitBurst, 3.5f); fx.Shake(0.55f); break;
                case GameEvent.HeatBurn: fx.Burst(pos, new Color(1f, 0.45f, 0.2f), 16, 110, 0.6f, 4f); fx.Shake(0.4f); break;
                case GameEvent.Sample: fx.Burst(pos, FxCyan, 10, 90, Timing.SampleBurst, 3f); fx.Ring(pos, FxCyan, 4, 24, Timing.SampleBurst, 1.5f); break;
                case GameEvent.Dock:
                {
                    var s = World(Engine.Mission.Station.X, Engine.Mission.Station.Y, -0.3f);
                    fx.Ring(s, FxWhite, 10, 120, 0.7f, 3f); fx.Ring(s, FxCyan, 10, 80, 0.5f, 2f);
                    fx.Burst(s, FxCyan, 24, 140, 0.8f, 3.5f); fx.Shake(0.2f);
                    break;
                }
                case GameEvent.SignalLost: fx.Burst(pos, new Color(0.7f, 0.72f, 0.75f), 28, 160, 0.9f, 3f); fx.Shake(0.75f); break;
                case GameEvent.RelayLit:
                {
                    // The relay the probe is circling just lit.
                    var b = p.Lock; if (b == null) break;
                    var c = World(b.X, b.Y, -0.3f);
                    fx.Ring(c, FxCyan, (float)b.R, (float)b.RingR * 1.6f, Timing.RelayHalo, 3f); fx.Burst(c, FxCyan, 16, 110, 0.4f, 3f);
                    break;
                }
                case GameEvent.GateOpen:
                    foreach (var g in Engine.Mission.Gates)
                    {
                        if (!g.Open) continue;
                        for (int i = 0; i < 6; i++)
                        {
                            var at = World(g.X1 + (g.X2 - g.X1) * (i + 0.5) / 6, g.Y, -0.3f);
                            fx.Burst(at, FxCyan, 4, 70, 0.7f, 3f, Vector2.up, 120f);
                        }
                    }
                    fx.Shake(0.22f);
                    break;
                case GameEvent.GateBlocked: fx.Burst(pos, FxAmber, 10, 120, 0.35f, 3f, new Vector2(0, (float)-p.Vy), 140f); fx.Shake(0.35f); break;
                case GameEvent.WrongWay: fx.Ring(pos, FxAmber, 4, 28, 0.3f, 2f); fx.Shake(0.12f); puzzle.OnWrongWay(Engine); break;
            }
        }

        void DispatchEvents()
        {
            foreach (var ev in Engine.TakeEvents())
            {
                sfx.Play(ev); haptics.Play(ev); HudLayer.OnEvent(ev); Vfx(ev);
                // Hit-stop on perfect and hit; none on HEAT (the player already lost the lock, a second pause would prolong the penalty).
                if (!ReduceMotion && (ev.Kind == GameEvent.Perfect || ev.Kind == GameEvent.Hit)) freezeUntil = Time.unscaledTime + HitStopSeconds;
            }
        }

        void Sync()
        {
            var m = Engine.Mission;
            // On narrow screens (aspect < 420/880) fit horizontally: the out-of-frame rule assumes 420 px in x, the edge must be visible.
            float h = (float)m.View * 0.5f, w = (float)m.Width * 0.5f / Mathf.Max(0.01f, cam.aspect);
            cam.orthographicSize = Mathf.Max(h, w);
            cam.transform.position = World(m.Width * 0.5, Engine.CameraY + m.View * 0.5, -10) + fx.ShakeOffset();
            backdrop.Sync(Engine.CameraY, (float)(Engine.Heat / 100.0));
            foreach (var v in bodyViews) v.Sync(Engine);
            for (int i = 0; i < rockViews.Count; i++) { var r = m.Rocks[i]; rockViews[i].position = World(r.X, r.Y); rockViews[i].rotation = Quaternion.Euler(0, 0, -(float)(r.Rot * Mathf.Rad2Deg)); }
            for (int i = 0; i < sampleViews.Count; i++) { var s = m.Samples[i]; sampleViews[i].position = World(s.X, s.Y); sampleViews[i].gameObject.SetActive(!s.Taken); }
            stationView.position = World(m.Station.X, m.Station.Y);
            probeView.Sync(Engine, ReduceMotion);
            puzzle.Sync(Engine, ReduceMotion);
            HudLayer.Sync(Engine, ReduceMotion, SignalFrame());
            sfx.Sync(Engine);
        }
    }
}
