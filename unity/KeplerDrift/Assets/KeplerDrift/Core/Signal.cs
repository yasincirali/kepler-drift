// The mystery signal (story tone C, owner 2026-12-06; docs/story.md): "three short, one long", repeating. It lives in Core,
// not in the view, because three channels must agree on it frame for frame: the HUD waveform, the sound pulse and the haptic
// pulse all read the same pattern, so a sound that drifts away from the buzz is impossible by construction.
// Frame based (60 Hz) like the engine: Short = 7 frames on (~117 ms), Long = 26 (~433 ms), 9 frames apart, 48 frames of
// silence before it repeats. Why these: under ~100 ms a phone actuator blurs two pulses into one; the long pulse is close to
// 4x the short so it reads as "long" by feel alone (Morse uses 3x, which felt too close on a Taptic Engine in Birdie tests).
namespace KeplerDrift.Core
{
    public static class SignalPattern
    {
        public const int Short = 7, Long = 26, Gap = 9, Rest = 48;
        static readonly int[] Lengths = { Short, Short, Short, Long };
        public static readonly int Period;
        static readonly int[] Starts = new int[4];

        static SignalPattern()
        {
            int t = 0;
            for (int i = 0; i < Lengths.Length; i++) { Starts[i] = t; t += Lengths[i] + Gap; }
            Period = t - Gap + Rest;
        }

        public static int PulseCount { get { return Lengths.Length; } }
        public static int Length(int pulse) { return Lengths[pulse]; }
        public static int Start(int pulse) { return Starts[pulse]; }

        // Index of the pulse that is sounding on this frame, or -1 in a gap. Frames before 0 are silent.
        public static int Active(int frame)
        {
            if (frame < 0) return -1;
            int f = frame % Period;
            for (int i = 0; i < Lengths.Length; i++) if (f >= Starts[i] && f < Starts[i] + Lengths[i]) return i;
            return -1;
        }

        // Index of the pulse that STARTS on this frame (the moment sound and haptic fire), or -1.
        public static int StartsAt(int frame)
        {
            if (frame < 0) return -1;
            int f = frame % Period;
            for (int i = 0; i < Lengths.Length; i++) if (f == Starts[i]) return i;
            return -1;
        }

        public static bool IsLong(int pulse) { return Lengths[pulse] == Long; }
    }

    public enum DecodeResult { Correct, Wrong, Solved }

    // Signal decoding puzzle (round 4, 2026-12-08, owner: "puzzle games can be added between"). After the signal plays on the
    // docking card, the player answers it with the same finger language as the game: a short press = short pulse, a long press
    // = long pulse. A wrong press resets the answer (the pattern is short; partial credit would make guessing free). Optional:
    // the Next button never waits for it (story rule: never blocks play); solving it unlocks one more log line.
    // LongThreshold 13 frames (~217 ms): between the game's tap limit (11 frames) and the signal's long pulse (26), so a normal
    // tap is always "short" and a deliberate hold is always "long".
    public sealed class SignalDecoder
    {
        public const int LongThreshold = 13;
        readonly bool[] target;
        public int Progress { get; private set; }
        public int Mistakes { get; private set; }
        public bool Solved { get; private set; }
        public int Length { get { return target.Length; } }

        public SignalDecoder(bool[] pattern) { target = pattern; }

        public static SignalDecoder ForSignal()
        {
            var t = new bool[SignalPattern.PulseCount];
            for (int i = 0; i < t.Length; i++) t[i] = SignalPattern.IsLong(i);
            return new SignalDecoder(t);
        }

        public bool Expects(int index) { return target[index]; }

        public DecodeResult Press(int frames)
        {
            if (Solved) return DecodeResult.Solved;
            bool isLong = frames >= LongThreshold;
            if (isLong != target[Progress]) { Progress = 0; Mistakes++; return DecodeResult.Wrong; }
            Progress++;
            if (Progress < target.Length) return DecodeResult.Correct;
            Solved = true; return DecodeResult.Solved;
        }
    }
}
