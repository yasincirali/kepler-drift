// Validation without Unity: compiles Core with mono and runs scripted missions (Birdie Smash BotMatch.cs pattern).
//   mcs -warnaserror+ -out:/tmp/missionbot.exe tool/unity_test/MissionBot.cs unity/KeplerDrift/Assets/KeplerDrift/Core/*.cs && mono /tmp/missionbot.exe
// Checks: start (locked to Earth, 3 shields, 5 fuel), perfect window (chain grows within ±8°, resets outside; also onto the
// moving Moon), Hold lock on the Moon ring and spin direction, tentative lock undone by a tap and turned into fuel, burn
// (+2.2 along velocity, fuel -1, empty tank dry tick), brake (< 2.6 at Mars before 3 extra laps), heat (burn-out at 100%,
// shield -1, forced release, heat 70, held finger consumed), station (fast = bounce + shield -1, slow = dock), stars,
// out of frame = signal lost, determinism (same scenario twice = same state), no NaN.
using System;
using System.Linq;
using KeplerDrift.Core;

static class MissionBot
{
    static int failed = 0, passed = 0;
    static void Check(bool condition, string name)
    {
        if (condition) { passed++; Console.WriteLine("  ok   " + name); }
        else { failed++; Console.WriteLine("  FAIL " + name); }
    }

    // Orbit until inside the perfect window; wait for the best frame (release once the angle stops shrinking). Frame limit: one lap.
    static double OrbitToWindow(OrbitEngine e, int limit = 400)
    {
        double prev = double.PositiveInfinity;
        for (int i = 0; i < limit && e.Mode == Mode.Play; i++)
        {
            double a = e.PerfectAngle();
            if (a <= OrbitEngine.PerfectDegrees && a > prev) return prev;   // best frame passed: the previous angle was the one to release at
            prev = a; e.Step();
        }
        return prev;
    }

    static string State(OrbitEngine e)
    {
        var p = e.Probe;
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}|{1:R}|{2:R}|{3:R}|{4:R}|{5}|{6}|{7}|{8}|{9:R}",
            e.Mode, p.X, p.Y, p.Vx, p.Vy, e.Fuel, e.Shield, e.Chain, e.Frame, e.Heat);
    }

    // Full scenario: Earth -> perfect release -> lock on Moon -> off-target release from the Moon (chain breaks) -> burn.
    static OrbitEngine FirstLeg(bool report)
    {
        var e = new OrbitEngine(Mission.Mars());
        if (report)
        {
            Check(e.Probe.Locked && e.Probe.Lock.Id == "earth", "locked to Earth at start");
            Check(e.Shield == 3 && e.Fuel == 5 && e.SamplesTaken == 0, "shield 3, fuel 5, samples 0");
        }
        e.Hold();
        OrbitToWindow(e);
        double angle = e.PerfectAngle();
        e.Release();
        var ev = e.TakeEvents();
        if (report)
        {
            Check(angle <= 8 && e.Chain == 1 && ev.Any(o => o.Kind == GameEvent.Perfect && o.Value == 1), "Earth -> Moon perfect release (angle " + angle.ToString("0.00") + "°, chain 1)");
            Check(!e.Probe.Locked && ev.Any(o => o.Kind == GameEvent.Release), "release -> free flight + whoosh");
            Check(Math.Abs(e.Probe.Speed - OrbitEngine.Omega * (34 + 46)) < 0.2, "release speed ≈ 0.055 x ring (" + e.Probe.Speed.ToString("0.00") + ")");
        }
        // Hold when close to the Moon ring.
        var moon = e.Mission.Find("moon"); bool locked = false;
        for (int i = 0; i < 600 && e.Mode == Mode.Play; i++)
        {
            e.Step();
            double d = Math.Abs(Math.Sqrt(Math.Pow(e.Probe.X - moon.X, 2) + Math.Pow(e.Probe.Y - moon.Y, 2)) - moon.RingR);
            if (d < 6) { locked = e.Hold(); break; }
        }
        if (report) Check(locked && e.Probe.Lock == moon && e.Probe.Tentative, "Hold on Moon ring -> tentative lock (moving body)");
        for (int i = 0; i < 15; i++) e.Step();
        ev = e.TakeEvents();
        if (report) Check(e.Probe.Locked && e.Probe.Confirmed && ev.Any(o => o.Kind == GameEvent.Lock), "held 180 ms -> lock confirmed, clunk");
        // Perfect release from the Moon (to Venus), including the moving body's velocity.
        OrbitToWindow(e);
        double angle2 = e.PerfectAngle(); e.Release();
        if (report) Check(angle2 <= 8 && e.Chain == 2, "Moon -> Venus perfect, chain 2 (angle " + angle2.ToString("0.00") + "°)");
        // Burn: +2.2 along velocity, fuel -1.
        e.Step(); e.TakeEvents();
        double h0 = e.Probe.Speed, ux = e.Probe.Vx / h0, uy = e.Probe.Vy / h0;
        e.Hold(); e.Release(true);
        ev = e.TakeEvents();
        if (report)
        {
            Check(Math.Abs(e.Probe.Speed - (h0 + 2.2)) < 1e-9 && e.Fuel == 4 && ev.Any(o => o.Kind == GameEvent.Burn), "tap in flight = burn (+2.2, fuel 4)");
            Check(Math.Abs(e.Probe.Vx / e.Probe.Speed - ux) < 1e-9 && Math.Abs(e.Probe.Vy / e.Probe.Speed - uy) < 1e-9, "burn is along velocity (direction unchanged)");
        }
        return e;
    }

    static void OutsideWindow()
    {
        var e = new OrbitEngine(Mission.Mars());
        // Release >= 30° away from the window: chain zero.
        for (int i = 0; i < 400 && e.PerfectAngle() < 30; i++) e.Step();
        double a = e.PerfectAngle(); e.Hold(); e.Release();
        Check(a > 8 && e.Chain == 0 && !e.TakeEvents().Any(o => o.Kind == GameEvent.Perfect), "release outside window (" + a.ToString("0.0") + "°) is not perfect");
        // Near the edge: 9-14° (step 0.055 rad ≈ 3.15°, so this 5° band always contains a frame) is not perfect.
        var n = new OrbitEngine(Mission.Mars());
        for (int i = 0; i < 400; i++) { double x = n.PerfectAngle(); if (x > 9 && x < 14) break; n.Step(); }
        double b = n.PerfectAngle(); n.Hold(); n.Release();
        Check(b > 9 && b < 14 && n.Chain == 0, "just outside the window edge (" + b.ToString("0.0") + "°) is not perfect");
    }

    static void TentativeUndo()
    {
        var e = new OrbitEngine(Mission.Mars());
        var ceres = e.Mission.Find("ceres");
        // Straight flight tangent to the top of the Ceres ring: at the moment of the touch the lock is tentative.
        e.TestPlaceProbe(ceres.X - 20, ceres.Y - ceres.RingR, 1.5, 0);
        e.Hold();
        Check(e.Probe.Locked && e.Probe.Tentative, "pressing in flight on a ring = tentative lock");
        for (int i = 0; i < 5; i++) e.Step();
        e.Release(true);
        var ev = e.TakeEvents();
        Check(!e.Probe.Locked && e.Fuel == 4 && !ev.Any(o => o.Kind == GameEvent.Lock), "short tap: lock undone, turned into fuel, no clunk");
        Check(Math.Abs(e.Probe.Y - (ceres.Y - ceres.RingR)) < 1e-9, "undone lock: probe on the same straight line");
        // Empty tank.
        e.Fuel = 0; e.Hold(); e.Release(true);
        Check(e.TakeEvents().Any(o => o.Kind == GameEvent.DryTick) && e.Fuel == 0, "empty tank: dry tick, fuel does not go negative");
    }

    static void Heat()
    {
        var e = new OrbitEngine(Mission.Mars());
        e.TestLock("venus"); e.Hold();
        int frames = 0;
        while (e.Probe.Locked && frames < 200) { e.Step(); frames++; }
        var ev = e.TakeEvents();
        Check(frames == 100, "Venus heat 1%/frame: burn-out on frame 100 (" + frames + ")");
        // Heat drops to 70, and cooling is applied on the same frame (now free): 69.4. Same order as the prototype.
        Check(e.Shield == 2 && ev.Any(o => o.Kind == GameEvent.HeatBurn) && Math.Abs(e.Heat - (70 - 0.6)) < 1e-9, "burn-out: shield -1, heat 70 (cooling on same frame: " + e.Heat.ToString("0.0") + ")");
        Check(ev.Any(o => o.Kind == GameEvent.HeatTick), "heat > 50% ticking");
        Check(e.Chain == 0, "forced release is not perfect");
        // Finger still held: consumed, no re-lock on Venus.
        for (int i = 0; i < 40; i++) e.Step();
        Check(!e.Probe.Locked || e.Probe.Lock.Id != "venus", "held finger consumed: no re-lock on Venus");
        Check(e.Heat < 70, "heat cools while free (" + e.Heat.ToString("0.0") + ")");
    }

    static OrbitEngine BrakeAndDock(bool samples, int fuelToSpend, bool report)
    {
        var e = new OrbitEngine(Mission.Mars());
        if (samples) foreach (var s in e.Mission.Samples) { e.TestPlaceProbe(s.X, s.Y, 0, 0); e.Step(); }
        if (report) Check(e.SamplesTaken == (samples ? 3 : 0), "sample pickup (" + e.SamplesTaken + "/3)");
        for (int i = 0; i < fuelToSpend; i++) e.Burn();
        e.TestLock("mars"); e.Hold();
        e.Step(); double speed0 = e.Probe.Speed;   // TestLock's temporary velocity (1) turns into tangent velocity on the first frame
        for (int k = 0; k < 2000 && e.Probe.Speed >= Station.SafeSpeed; k++) e.Step();
        double extraLaps = e.Probe.Total / Const.Tau - 1;
        if (report)
        {
            Check(Math.Abs(speed0 - 0.055 * 86) < 0.01, "Mars ring speed 4.73 (" + speed0.ToString("0.00") + ")");
            Check(e.Probe.Speed < 2.6 && extraLaps <= 3, "brake: < 2.6 within " + extraLaps.ToString("0.00") + " extra laps (<= 3)");
            Check(e.TakeEvents().Any(o => o.Kind == GameEvent.Brake), "brake sound event");
        }
        // With speed < 2.6, wait for the frame facing the station and release.
        OrbitToWindow(e);
        double a = e.PerfectAngle(), releaseSpeed = e.Probe.Speed; e.Release();
        for (int i = 0; i < 600 && e.Mode == Mode.Play; i++) e.Step();
        if (report) Check(e.Mode == Mode.Done && e.Docked && e.TakeEvents().Any(o => o.Kind == GameEvent.Dock), "soft landing at the station (release " + releaseSpeed.ToString("0.00") + ", angle " + a.ToString("0.0") + "°)");
        return e;
    }

    static void FastStation()
    {
        var e = new OrbitEngine(Mission.Mars());
        var s = e.Mission.Station;
        e.TestPlaceProbe(s.X - 60, s.Y, 4, 0);
        for (int i = 0; i < 30 && e.Shield == 3; i++) e.Step();
        var ev = e.TakeEvents();
        Check(e.Mode == Mode.Play && e.Shield == 2 && ev.Any(o => o.Kind == GameEvent.TooFast), "station at 4.0: bounce, shield -1, TOO FAST");
        Check(e.Probe.Vx < 0, "bounce pushes outward");
    }

    static void SignalLost()
    {
        var e = new OrbitEngine(Mission.Mars());
        // Falling probe: the camera descends at most 2 px/frame, the probe falls at 3 -> leaves the frame. x = 400: outside
        // Earth and the Moon's rail (200 ± 165).
        e.TestPlaceProbe(400, 2000, 0, 3);
        for (int i = 0; i < 600 && e.Mode == Mode.Play; i++) e.Step();
        Check(e.Mode == Mode.Lost && e.TakeEvents().Any(o => o.Kind == GameEvent.SignalLost), "below frame = SIGNAL LOST");
        var k = new OrbitEngine(Mission.Mars());
        k.TestPlaceProbe(-40, 1500, 0, 0); k.Step();
        Check(k.Mode == Mode.Lost, "outside side edge = SIGNAL LOST");
        // Three rock hits = lost (invulnerability 70 frames apart).
        var z = new OrbitEngine(Mission.Mars());
        for (int i = 0; i < 3; i++)
        {
            var rock = z.Mission.Rocks.First(q => q.X > 40 && q.X < 380);   // first rock inside the frame (a rock at the edge = signal lost)
            z.TestPlaceProbe(rock.X + rock.Vx, rock.Y, 0, 0); z.Step();
            for (int j = 0; j < 71; j++) { z.TestPlaceProbe(10, 1500, 0, 0); z.Step(); }
        }
        Check(z.Shield == 0 && z.Mode == Mode.Lost, "three hits: shield 0 -> lost (" + z.Shield + ")");
    }

    // Puzzle layer (2026-12-06): relay lit by a full lap only, tentative lock never lights, closed gate bounces without shield
    // loss, gate opens when every relay is lit and then lets the probe through, one-way ring refuses the wrong direction once
    // per recapture window and accepts the right one.
    static void Puzzle()
    {
        var e = new OrbitEngine(Mission.Relay());
        var a = e.Mission.Find("relay-a"); var b = e.Mission.Find("relay-b"); var g = e.Mission.Gates[0];
        e.TestLock("relay-a"); e.TakeEvents();
        for (int i = 0; i < 60; i++) e.Step();
        Check(!a.Lit, "relay: half a lap does not light it");
        for (int i = 0; i < 80; i++) e.Step();
        var ev = e.TakeEvents();
        Check(a.Lit && e.RelaysLit == 1 && ev.Any(o => o.Kind == GameEvent.RelayLit && o.Value == 1), "relay: full lap lights it, RELAY ONLINE 1");
        Check(!g.Open && !ev.Any(o => o.Kind == GameEvent.GateOpen), "gate stays closed with 1 of 2 relays");

        // Closed gate: free probe flying up through it bounces back down, shield unchanged.
        e.TestPlaceProbe(200, g.Y + 10, 0, -4); e.TakeEvents();
        for (int i = 0; i < 6; i++) e.Step();
        ev = e.TakeEvents();
        Check(e.Probe.Y > g.Y && e.Probe.Vy > 0 && e.Shield == 3 && ev.Any(o => o.Kind == GameEvent.GateBlocked), "closed gate bounces back, no shield loss");

        // Tentative lock (finger lifted as a tap) on relay B: never lights even if it lasted.
        var t = new OrbitEngine(Mission.Relay());
        var tb = t.Mission.Find("relay-b");
        t.TestPlaceProbe(tb.X - tb.RingR - 2, tb.Y, 0, -3);
        t.Hold();
        for (int i = 0; i < 5; i++) t.Step();
        t.Release(true);
        Check(!tb.Lit && !t.Probe.Locked, "tap on a relay ring: lock undone, relay stays dark");

        // Second relay: gate opens, probe now passes.
        e.TestLock("relay-b"); e.TakeEvents();
        for (int i = 0; i < 140; i++) e.Step();
        ev = e.TakeEvents();
        Check(b.Lit && g.Open && ev.Any(o => o.Kind == GameEvent.GateOpen), "both relays lit -> GATE OPEN");
        e.TestPlaceProbe(200, g.Y + 10, 0, -4);
        for (int i = 0; i < 6; i++) e.Step();
        Check(e.Probe.Y < g.Y && e.Probe.Vy < 0, "open gate lets the probe through");

        // One-way ring (Vesta, +1). Probe at the ring's left edge moving up: cross = (-R)*(-3) - 0 > 0 -> Dir +1 (accepted);
        // moving down -> Dir -1 (refused).
        var w = new OrbitEngine(Mission.Relay());
        var v = w.Mission.Find("vesta");
        w.TestPlaceProbe(v.X - v.RingR, v.Y, 0, 3); w.TakeEvents();
        w.Hold();
        var wev = w.TakeEvents();
        Check(!w.Probe.Locked && wev.Count(o => o.Kind == GameEvent.WrongWay) == 1, "one-way ring: wrong direction refused, WRONG WAY");
        for (int i = 0; i < 10; i++) { w.TestPlaceProbe(v.X - v.RingR, v.Y, 0, 3); w.Step(); }
        Check(!w.Probe.Locked && !w.TakeEvents().Any(o => o.Kind == GameEvent.WrongWay), "held finger does not retry every frame");
        var r = new OrbitEngine(Mission.Relay());
        var rv = r.Mission.Find("vesta");
        r.TestPlaceProbe(rv.X - rv.RingR, rv.Y, 0, -3);
        r.Hold();
        Check(r.Probe.Locked && r.Probe.Lock == rv && r.Probe.Dir == 1, "one-way ring: right direction locks");
        Check(!e.Mission.Bodies.Any(x => double.IsNaN(x.X)) && Mission.Mars().Gates.Count == 0, "Mars mission has no gates (unchanged)");
    }

    // Signal pattern and campaign (2026-12-07): 3 short + 1 long, long ≈ 4x short, pulses never overlap, the pattern repeats,
    // StartsAt fires exactly once per pulse per period; docking order mars -> relay -> mars; story keys present.
    static void SignalAndCampaign()
    {
        int starts = 0, longs = 0, onFrames = 0;
        for (int f = 0; f < SignalPattern.Period; f++)
        {
            int s = SignalPattern.StartsAt(f); if (s >= 0) { starts++; if (SignalPattern.IsLong(s)) longs++; }
            if (SignalPattern.Active(f) >= 0) onFrames++;
        }
        Check(starts == 4 && longs == 1 && SignalPattern.IsLong(3), "signal: 3 short + 1 long per period");
        Check(onFrames == 3 * SignalPattern.Short + SignalPattern.Long, "signal: pulses do not overlap (" + onFrames + " frames on)");
        Check(SignalPattern.Long >= 3.5 * SignalPattern.Short && SignalPattern.Short >= 6, "signal: long reads as long (>= 3.5x), short >= 100 ms");
        Check(SignalPattern.Active(SignalPattern.Period + SignalPattern.Start(3)) == 3 && SignalPattern.Active(-1) == -1, "signal: repeats each period, silent before 0");
        Check(Mission.NextId("mars") == "relay" && Mission.NextId("relay") == "kick" && Mission.NextId("kick") == "mars" && Mission.ById("kick").Id == "kick", "campaign: mars -> relay -> kick -> mars");
        var dc = SignalDecoder.ForSignal();
        Check(dc.Length == 4 && !dc.Expects(0) && dc.Expects(3), "decoder: target is 3 short + 1 long");
        Check(dc.Press(5) == DecodeResult.Correct && dc.Press(OrbitEngine.TapFrames) == DecodeResult.Correct && dc.Progress == 2, "decoder: taps (even at the 180 ms tap limit) count as short");
        Check(dc.Press(20) == DecodeResult.Wrong && dc.Progress == 0 && dc.Mistakes == 1, "decoder: long where short expected resets");
        dc.Press(4); dc.Press(4); dc.Press(4);
        Check(dc.Press(SignalDecoder.LongThreshold) == DecodeResult.Solved && dc.Solved && dc.Press(4) == DecodeResult.Solved, "decoder: 3 short + 1 long solves, stays solved");
        var r = Mission.Relay();
        Check(r.Signal && r.StoryAfter != null && r.StoryBefore != null && Mission.Mars().StoryBefore != null && !Mission.Mars().Signal, "story: relay carries the signal beat, mars only an intro line");
    }

    // Round 4 (2026-12-08): kick stage arms the next tap (+5, no fuel, afterburn), cracked rocks break with afterburn or speed
    // >= 5.5 and hurt otherwise, the sample rock pays a sample, slingshot boosts a free probe once per pass (not when held, not
    // when slow, not on a plain body), the KICK wall has no gap and a sling pass breaks it.
    static void Round4()
    {
        var e = new OrbitEngine(Mission.Kick());
        var st = e.Mission.Stages[0];
        e.TestPlaceProbe(st.X, st.Y + 30, 0, -3); e.TakeEvents();
        for (int i = 0; i < 15 && !e.StageArmed; i++) e.Step();
        var ev = e.TakeEvents();
        Check(e.StageArmed && st.Taken && ev.Any(o => o.Kind == GameEvent.StageArmed), "kick stage picked up: armed");
        double s0 = e.Probe.Speed; int f0 = e.Fuel;
        e.Release(true);
        ev = e.TakeEvents();
        Check(Math.Abs(e.Probe.Speed - (s0 + OrbitEngine.StageDv)) < 1e-9 && e.Fuel == f0 && e.Afterburn == OrbitEngine.AfterburnFrames && ev.Any(o => o.Kind == GameEvent.StageFire), "armed tap: +5, no fuel, afterburn 48");
        e.Release(true);
        Check(e.Fuel == f0 - 1 && !e.StageArmed, "next tap is a normal burn again");

        var wall = Mission.Kick().Rocks;
        bool sealed_ = true;
        for (int i = 1; i < wall.Count; i++) { double dx = wall[i].X - wall[i - 1].X, dy = wall[i].Y - wall[i - 1].Y; if (Math.Sqrt(dx * dx + dy * dy) >= wall[i].HitR + wall[i - 1].HitR) sealed_ = false; }
        Check(sealed_ && wall[0].X - wall[0].HitR <= 0 && wall[wall.Count - 1].X + wall[wall.Count - 1].HitR >= 420, "KICK wall: no gap a probe can slip through");

        var slow = new OrbitEngine(Mission.Kick()); var r5 = slow.Mission.Rocks[5];
        slow.TestPlaceProbe(r5.X, r5.Y + 60, 0, -4.4); slow.TakeEvents();
        for (int i = 0; i < 20; i++) slow.Step();
        ev = slow.TakeEvents();
        Check(!r5.Broken && slow.Shield == 2 && ev.Any(o => o.Kind == GameEvent.Hit), "cracked rock at 4.4 without afterburn: hit, shield -1");

        var fast = new OrbitEngine(Mission.Kick()); var f5 = fast.Mission.Rocks[5];
        fast.TestPlaceProbe(f5.X, f5.Y + 60, 0, -4.4); fast.StageArmed = true; fast.Release(true); fast.TakeEvents();
        for (int i = 0; i < 20; i++) fast.Step();
        ev = fast.TakeEvents();
        Check(f5.Broken && fast.Shield == 3 && ev.Any(o => o.Kind == GameEvent.Shatter) && fast.Probe.Y < f5.Y, "afterburn breaks the cracked rock, no shield loss, probe passes");

        var smp = new OrbitEngine(Mission.Kick()); var rs = smp.Mission.Rocks.First(o => o.HoldsSample);
        smp.TestPlaceProbe(rs.X, rs.Y + 60, 0, -6); smp.TakeEvents();
        for (int i = 0; i < 20; i++) smp.Step();
        ev = smp.TakeEvents();
        Check(rs.Broken && smp.SamplesTaken == 1 && ev.Any(o => o.Kind == GameEvent.Sample) && smp.Shield == 3, "speed 6 breaks the sample rock: SAMPLE 1/3");
        Check(Mission.Kick().Samples.Count + Mission.Kick().Rocks.Count(o => o.HoldsSample) == Mission.SampleCount, "KICK: 2 pods + 1 sample rock = 3 samples");

        var sl = new OrbitEngine(Mission.Kick()); var ce = sl.Mission.Find("ceres");
        sl.TestPlaceProbe(ce.X - 40, ce.Y + 120, 0, -4.4); sl.TakeEvents();
        for (int i = 0; i < 60; i++) sl.Step();
        ev = sl.TakeEvents();
        Check(ev.Count(o => o.Kind == GameEvent.Slingshot) == 1 && Math.Abs(sl.Probe.Speed - 4.4 * OrbitEngine.SlingGain) < 1e-6, "slingshot: one boost per pass, 4.4 -> " + sl.Probe.Speed.ToString("0.00"));
        for (int i = 0; i < 80 && sl.Mode == Mode.Play && sl.Probe.Y > 1000; i++) sl.Step();
        ev = sl.TakeEvents();
        Check(sl.Shield == 3 && ev.Any(o => o.Kind == GameEvent.Shatter), "sling pass breaks through the KICK wall");

        var held = new OrbitEngine(Mission.Kick()); var hc = held.Mission.Find("ceres");
        held.TestPlaceProbe(hc.X - 40, hc.Y + 120, 0, -4.4); held.Hold(); held.TakeEvents();
        for (int i = 0; i < 60; i++) held.Step();
        Check(!held.TakeEvents().Any(o => o.Kind == GameEvent.Slingshot) && held.Probe.Locked, "holding locks onto the ring instead (no slingshot)");

        var lazy = new OrbitEngine(Mission.Kick()); var lc = lazy.Mission.Find("ceres");
        lazy.TestPlaceProbe(lc.X - 40, lc.Y + 60, 0, -1.5); lazy.TakeEvents();
        for (int i = 0; i < 90; i++) lazy.Step();
        Check(!lazy.TakeEvents().Any(o => o.Kind == GameEvent.Slingshot), "below 2.0 no slingshot");

        var plain = new OrbitEngine(Mission.Mars()); var pc = plain.Mission.Find("ceres");
        plain.TestPlaceProbe(pc.X - 40, pc.Y + 120, 0, -4.4); plain.TakeEvents();
        for (int i = 0; i < 60; i++) plain.Step();
        Check(!plain.TakeEvents().Any(o => o.Kind == GameEvent.Slingshot), "plain body (Mars mission Ceres): no slingshot");
        Check(Mission.Mars().Stages.Count == 0 && !Mission.Mars().Rocks.Any(o => o.Breakable) && Mission.Relay().Stages.Count == 0, "Mars and Relay missions unchanged (no stage, no cracked rock)");

        // Magnetosphere: full lap around Earth with a shield missing -> +1, once; full shields -> nothing.
        var mg = new OrbitEngine(Mission.Kick());
        for (int i = 0; i < 140; i++) mg.Step();
        Check(mg.Shield == 3 && !mg.ShieldRestored && !mg.TakeEvents().Any(o => o.Kind == GameEvent.ShieldUp), "magnetosphere: full shields, lap spends nothing");
        mg.Shield = 2; mg.TestLock("earth"); mg.TakeEvents();
        for (int i = 0; i < 60; i++) mg.Step();
        Check(mg.Shield == 2, "magnetosphere: half a lap is not enough");
        for (int i = 0; i < 80; i++) mg.Step();
        var mev = mg.TakeEvents();
        Check(mg.Shield == 3 && mg.ShieldRestored && mev.Any(o => o.Kind == GameEvent.ShieldUp), "magnetosphere: full lap restores one shield (SHIELD +1)");
        mg.Shield = 2; mg.TestLock("earth");
        for (int i = 0; i < 300; i++) mg.Step();
        Check(mg.Shield == 2, "magnetosphere: only once per mission");
    }

    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("Kepler Drift mission bot");
        Console.WriteLine("[first leg: Earth -> Moon -> Venus]"); var a = FirstLeg(true);
        Console.WriteLine("[perfect window]"); OutsideWindow();
        Console.WriteLine("[tentative lock, fuel]"); TentativeUndo();
        Console.WriteLine("[heat]"); Heat();
        Console.WriteLine("[brake + dock, 3 stars]");
        var m3 = BrakeAndDock(true, 0, true);
        var s3 = m3.Stars();
        Check(s3.All(x => x), "stars: dock + 3/3 samples + fuel >= 2 -> 3/3");
        var m1 = BrakeAndDock(false, 4, false);
        var s1 = m1.Stars();
        Check(m1.Docked && s1[0] && !s1[1] && !s1[2], "stars: no samples and fuel 1 -> dock only (" + string.Join(",", s1) + ")");
        Check(!new OrbitEngine(Mission.Mars()).Stars().Any(x => x), "no stars before docking");
        Console.WriteLine("[station, lost]"); FastStation(); SignalLost();
        Console.WriteLine("[puzzle: relay, gate, one-way]"); Puzzle();
        Console.WriteLine("[signal, campaign]"); SignalAndCampaign();
        Console.WriteLine("[round 4: kick stage, cracked rocks, slingshot]"); Round4();
        Console.WriteLine("[determinism]");
        var b = FirstLeg(false);
        for (int i = 0; i < 300; i++) { a.Step(); b.Step(); }
        Check(State(a) == State(b), "same scenario twice = same state");
        Check(!double.IsNaN(a.Probe.X + a.Probe.Y + a.Probe.Vx + a.Probe.Vy), "no NaN");
        var r = new Rng(42); double r0 = r.Next();
        Check(Math.Abs(r0 - 0.6011037519201636) < 1e-15, "mulberry32(42) first number matches JS (" + r0.ToString("R") + ")");
        Console.WriteLine(failed == 0 ? "OK: all " + passed + " checks passed" : "BROKEN: " + failed + " failed, " + passed + " passed");
        return failed == 0 ? 0 : 1;
    }
}
