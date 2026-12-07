# Kepler Drift — story: "The Signal" (owner chose tone C, 6 Dec 2026)

## Why this tone
A mystery gives the player a reason to go system to system (curiosity, not only stars), and it bridges the real solar
system (Systems 1–4) to the fictional/exoplanet systems (5+) without breaking the realistic look. Rejected: a personal
operator log (warm but no pull forward) and a pure science log (the codex already does that).

## Rules
- No cutscenes, no dialogue trees. Text only, mission-control telemetry voice, max 3 short lines per screen.
- Shown at three places: before a mission (1 line), after a frontier mission (the signal "piece", 2–3 lines), and in
  codex cards (one hidden line that unlocks with 3 stars). Skippable with one tap; never blocks play.
- Every story beat also follows the three-channel rule: the signal has its own sound (the pulse pattern below), a haptic
  pattern that matches it, and a visual (a waveform strip in the HUD).
- Real science stays true: the mystery never claims a false fact about a real body.
- English source; the TR text lives in the localization table.

## The signal
A regular pulse: three short, one long. Not natural. Each frontier mission recovers one more piece; the pattern gets
richer (more pulses, then a carrier tone, then something like a reply).

## Arc (one beat per system)
1. **Inner system.** The pulse is first heard past Mars. Direction: toward Jupiter. "Not natural. Keep going."
2. **Belt + Jovian moons.** The pulse is louder near Europa, but it is a relay: an old reflector bounces it. Source further out.
3. **Saturn → Neptune.** The pattern changes when the probe passes the rings: it is answering the probe's own telemetry.
4. **Interstellar.** Past the heliopause the signal carries coordinates: Alpha Centauri.
5. **Alpha Centauri.** The source is another probe, much older, drifting the same way. Its log is the codex of a system we
   have never seen.
6. **TRAPPIST-1.** Open: the two probes travel together (Deep Space framing). Ending kept open for live updates.

## First lines (in the build since 2026-12-07)
The first beat currently lands on MISSION 4 · RELAY (the relays "come online and pick it up"); it moves to the System 1
frontier mission once that mission exists.
- Mission 1, Moon: `> Launch nominal. Telemetry clean.`
- Frontier, System 1: `> Pulse detected beyond Mars.` / `> 3 short, 1 long. Repeating.` / `> Not natural. Bearing: Jupiter.`
