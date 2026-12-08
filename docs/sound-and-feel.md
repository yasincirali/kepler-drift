# Kepler Drift — sound design and visual polish (the owner 2026-11-01: "sound and design must feel satisfying too")

## Principle
Sound and effects are the game itself; simple rules, dense feedback. Every action has three
channels: **sound + haptics + visuals**, all three on the same frame. No event stays single-channel.

## Sound language
- Palette: space radio + analog synthesis. Warm low frequencies (gravity), glassy highs
  (PERFECT), broken static (damage/SIGNAL LOST). References: Outer Wilds (calm, warm),
  Alto's Odyssey (pentatonic, soft), Kerbal (radio, sense of realism).
- Music: not a loop but **generative ambient**. Pentatonic drone + sparse arpeggio; as the
  chain grows the harmony thickens (a bass an octave below comes in). No loop fatigue.
- Silence as a tool: on SIGNAL LOST everything cuts out at once, only radio hiss remains.

## Event → sound → haptic → visual
| Event | Sound | Haptic | Visual |
|---|---|---|---|
| Lock | magnetic "clank" + 90 Hz thump; orbit hum pitched by speed | light (10 ms) | ring glows, probe slides onto the ring |
| Release | doppler "whoosh" (band-pass 400→2400 Hz) | none | camera pulls back 4%, speed lines |
| PERFECT | 3-note pentatonic arpeggio + sparkle; chain ≥3 adds a bass note | medium (20 ms) | 70 ms hit-stop, gold trail, flash, zoom pulse |
| FUEL | 180 ms noise burst, low-pass 1200→300 Hz + 70 Hz thump | 15 ms | flame, FUEL count pops |
| HEAT | ticking after 0.5, interval 400→90 ms; distorted 50 Hz when burnt | — | HEAT bar amber, lens flare near Venus |
| Collision | 60 Hz thump + crackle | strong (40 ms) | hit-stop, shield blinks amber, knockback |
| SAMPLE | 880→1320 Hz double blip | — | SAMPLE count pops |
| BRAKE | retro-thruster pulse every 30 frames | — | BRAKE label |
| SOFT LANDING | 660+990 Hz chime, C5-E5-G5 fanfare, ping per star | [30,60,30] | expanding ring, 12% white flash, stars pop one by one |
| SIGNAL LOST | everything cuts, hiss opens, 2000→100 Hz power-down | 80 ms | screen goes dark, telemetry freezes |

iOS haptics: UIImpactFeedbackGenerator (light/medium/heavy) + UINotificationFeedbackGenerator
(success); Android: VibrationEffect. With Reduce Motion on: no shake/zoom, sound stays.

## Visual polish list (✓ = implemented in the prototype)
✓ hit-stop (collision, PERFECT) · ✓ trail colour and width by chain · ✓ camera pull-back on
release + speed lines · ✓ lens flare near Venus · ✓ ring + flash + sequential stars on landing
· ✓ HUD number pop on change · ✓ off-screen target arrow.
In production: real textures + terminator shader, bloom, 2–4% film grain, a single flare on sun
passes, nebula colour warming on a PERFECT chain (chain 5+), particles on the probe tail.

## Check: the "satisfaction" test
Five questions in playtesting: does the lock feel tangible, does the release "launch", is a
PERFECT noticeable (by sound with eyes closed), does a collision hurt, does landing bring relief.
If any of the five is "no", that event's three channels are retuned.

## Motion timing (owner rules, 2026-12-07)
No animation without a reason; entrances, exits and taps each get their own duration and curve; motion follows the finger;
nothing the player waits on runs longer than 400 ms; springs for what the player touches, easing for what the game does.
Constants live in `Game/Motion.cs` (`Timing`, `Ease`, `Spring`); change the table and the code together.

| Element | Tells the player | Order | Duration / curve |
|---|---|---|---|
| Lock ring (hold) | "You caught it" | First, 0 ms | Spring 0.9 -> 1.0, settle 140 ms, zeta 0.6 |
| Probe heading (release) | "You go where you let go" | Release frame | Spring, settle 120 ms, zeta 0.8 |
| Buttons | "Pressed" | On touch | Spring to 0.96 and back, 120 ms, zeta 0.7 (reduced motion: tint) |
| Perfect / hit burst | Weight of the event | Event frame | 250 ms / 400 ms, rings ease-out expo |
| Shake | "You hit something" | After hit-stop | 350 ms exponential decay (off with reduced motion) |
| Relay lit | "This relay is done" | Lap complete | Panels gold 180 ms, then halo 260 ms, ease-out cubic |
| Gate open | "The way is open" | 120 ms after the relay | 320 ms ease-out cubic |
| One-way chevrons | "Orbit this way" | Continuous | Constant linear travel; WRONG WAY = two hard 90 ms amber flashes |
| One-way planet spin | Same direction cue | Continuous | Front surface moves the allowed way; other planets do not spin |
| Parallax nebula + stars | Depth, direction of flight | Bound to camera | 0.05 / 0.08 / 0.18 / 0.35; nothing drifts on its own |
| Sun shafts | "You are near the sun, heating" | With Heat | Follow Heat over 200 ms, ease-in-out sine |
| Result card | "Mission over, here is the result" | Title 0, stars +80 ms each, button 240 ms (300 ms on a signal card) | In 280 ms ease-out, out 160 ms ease-in |
| Story log + signal bars | The signal rhythm, the story line | With the card | Bars locked to SignalPattern; text 40 chars/s, tap completes, button never waits |
| Slingshot streak (round 4) | "The planet threw you" | Boost frame | White streak + ring off the body, 350 ms ease-out expo |
| Kick stage armed | "Loaded: next tap is big" | Pickup frame | Amber ring snaps inward 26 -> 12 px, 220 ms; fuel row shows "+" |
| Kick stage fire + afterburn | "Big push, rocks break now" | Tap frame | Flame cone 450 ms, then a puff every 2nd frame for exactly the 0.8 s afterburn window |
| Rock shatter | "You broke through" | Impact frame | Flash 120 ms, shards spin out with 35 % of the probe's momentum (~0.5-0.8 s), sparks, dust lingers ~0.8 s, ring 380 ms; reduced motion: shards fade in place |
| Shield +1 (magnetosphere) | "Something was given back" | Lap complete | Cyan ring out from the ring radius, 420 ms ease-out expo |

Removed because they told nothing: star twinkle, relay idle drift, relay halo pulse, decorative planet spin, animated grain.
