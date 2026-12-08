// Haptics: event -> pattern [on ms, pause ms, on ms, ...]; Native.cs turns each "on" into a UIKit impact on iOS (>= 40 heavy,
// >= 22 medium, >= 12 light, below a selection tick) and into a waveform with amplitude on Android.
// Feel pass (2026-12-07, owner: "vibration must give a satisfying feel too"). Principles:
//   - Weight follows meaning: a reward rises (light -> heavy), a penalty is one heavy thud, a refusal is two light taps.
//   - The pattern mirrors the sound's rhythm (Sfx.cs): two-note sample = two taps on the same beat, dock arpeggio = rising
//     triple, signal = its own 3 short + 1 long. Ear and hand agree, which is what makes it feel "solid".
//   - Frequent events stay tiny or silent: heat ticks and brake friction would numb the hand; release is a 6 ms tick so the
//     lock/release pair feels like a latch.
//   - Perfect grows with the chain (14 -> 30 ms, then a double hit from x3), the same ladder the chain sound climbs.
// Reduced motion does not turn haptics off (HIG: it is about visual motion); the Enabled switch is the only gate.
using KeplerDrift.Core;

namespace KeplerDrift.Game
{
    public sealed class Haptics
    {
        public bool Enabled = true;

        static readonly int[] LockP = { 12 }, ReleaseP = { 6 }, BurnP = { 18 }, DryP = { 6 }, HeatBurnP = { 45, 30, 30 },
            HitP = { 48 }, SampleP = { 10, 55, 16 }, DockP = { 16, 110, 24, 110, 48 }, LostP = { 70, 40, 35 },
            RelayP = { 12, 80, 24 }, GateOpenP = { 18, 60, 30, 60, 50 }, BlockedP = { 30 }, WrongP = { 12, 60, 12 },
            PerfectBig = { 18, 35, 34 }, SignalShort = { 16 },
            // Round 4: sling = a swell (light, then heavy as the whoosh peaks); stage armed = one click "loaded"; stage fire = a
            // heavy kick with a tail; shatter = a sharp crack plus grit (heavier than a sample, lighter than a hit: nothing lost).
            SlingP = { 12, 70, 24, 60, 42 }, ShieldUpP = { 10, 60, 16, 60, 26 }, StageArmedP = { 14 }, StageFireP = { 55, 40, 22, 40, 14 }, ShatterP = { 34, 30, 10, 25, 10 };
        static readonly int[][] PerfectSmall = { new[] { 14 }, new[] { 22 }, new[] { 26 } };

        public void Play(EventRecord ev)
        {
            if (!Enabled) return;
            switch (ev.Kind)
            {
                case GameEvent.Lock: Native.Haptic(LockP); break;
                case GameEvent.Release: Native.Haptic(ReleaseP); break;
                case GameEvent.Perfect: Native.Haptic(ev.Value >= 3 ? PerfectBig : PerfectSmall[System.Math.Max(0, System.Math.Min(ev.Value, 3) - 1)]); break;
                case GameEvent.Burn: Native.Haptic(BurnP); break;
                case GameEvent.DryTick: Native.Haptic(DryP); break;
                case GameEvent.HeatBurn: Native.Haptic(HeatBurnP); break;
                case GameEvent.Hit: Native.Haptic(HitP); break;           // shield -1 (TooFast comes with Hit: one thud, not two)
                case GameEvent.Sample: Native.Haptic(SampleP); break;
                case GameEvent.Dock: Native.Haptic(DockP); break;         // rising triple on the arpeggio's beats
                case GameEvent.SignalLost: Native.Haptic(LostP); break;
                case GameEvent.RelayLit: Native.Haptic(RelayP); break;    // "handshake": light then firmer
                case GameEvent.GateOpen: Native.Haptic(GateOpenP); break; // the door gives way: three rising steps
                case GameEvent.GateBlocked: Native.Haptic(BlockedP); break;   // lighter than Hit: no shield lost
                case GameEvent.WrongWay: Native.Haptic(WrongP); break;    // two light taps: "no"
                case GameEvent.Slingshot: Native.Haptic(SlingP); break;
                case GameEvent.StageArmed: Native.Haptic(StageArmedP); break;
                case GameEvent.StageFire: Native.Haptic(StageFireP); break;
                case GameEvent.Shatter: Native.Haptic(ShatterP); break;
                case GameEvent.ShieldUp: Native.Haptic(ShieldUpP); break;   // three rising steps, gentle: something given back
            }
        }

        // The mystery signal: one pulse per SignalPattern pulse, started on the same frame as its sound and its HUD bar.
        public void SignalPulse(bool isLong)
        {
            if (!Enabled) return;
            if (isLong) Native.HapticHold(SignalPattern.Long * 1000 / 60, 0.7f);
            else Native.Haptic(SignalShort);
        }
    }
}
