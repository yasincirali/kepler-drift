// Puzzle layer view (2026-12-07): gates, relay progress and one-way ring arrows. Rules are in Core (OrbitEngine); this only
// draws state. Each state is shown with shape AND text AND colour, never colour alone:
//   Gate closed: thick amber line + "GATE · n RELAYS" label; a light sweeps along it (static with reduced motion).
//   Gate open:   120 ms after the relay, the line thins and fades to a faint cyan in 0.32 s ease-out and the label says "OPEN".
//   Relay:       while locked and not yet lit, an arc fills the ring as the lap progresses (the player sees "how much is
//                left"); a lit relay gets a soft halo. Unlit relays stay grey.
//   One-way:     three chevrons on the ring point (and slowly travel) in the allowed direction; on WRONG WAY they flash amber.
using System.Collections.Generic;
using UnityEngine;
using KeplerDrift.Core;

namespace KeplerDrift.Game
{
    public sealed class PuzzleView : MonoBehaviour
    {
        static readonly Color Cyan = new Color(0x7f / 255f, 0xd8 / 255f, 1f), Amber = new Color(1f, 0xb3 / 255f, 0x47 / 255f);
        const int ArcPoints = 64, Chevrons = 3;

        sealed class GateView { public Gate g; public LineRenderer line, sweep; public TextMesh label; public float open, openedAt = -1; }
        sealed class RelayView { public Body b; public LineRenderer arc; public SpriteRenderer halo; public float litAt = -1; }
        sealed class OneWayView { public Body b; public LineRenderer[] marks; public float flashAt = -1; }

        readonly List<GateView> gates = new List<GateView>();
        readonly List<RelayView> relays = new List<RelayView>();
        readonly List<OneWayView> oneWays = new List<OneWayView>();
        Material mat;

        public void Setup(Mission m)
        {
            mat = new Material(Shader.Find("Sprites/Default"));
            foreach (var g in m.Gates)
            {
                var v = new GateView { g = g, open = g.Open ? 1 : 0 };
                v.line = Line("gate", 2, 3); v.sweep = Line("gate_sweep", 2, 4);
                var lg = new GameObject("gate_label"); lg.transform.SetParent(transform);
                v.label = lg.AddComponent<TextMesh>(); v.label.fontSize = 48; v.label.characterSize = 0.25f; v.label.anchor = TextAnchor.LowerLeft;
                // A TextMesh without an explicit font draws nothing in a code-built scene: built-in font + its material.
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); v.label.font = font;
                var mr = lg.GetComponent<MeshRenderer>(); mr.sharedMaterial = font.material; mr.sortingOrder = 3;
                gates.Add(v);
            }
            foreach (var b in m.Bodies)
            {
                if (b.Relay)
                {
                    var v = new RelayView { b = b, arc = Line("relay_arc", ArcPoints, 3) };
                    var hg = new GameObject("relay_halo"); hg.transform.SetParent(transform);
                    v.halo = hg.AddComponent<SpriteRenderer>(); v.halo.sprite = BodyView.Circle(); v.halo.sortingOrder = 0;
                    relays.Add(v);
                }
                if (b.OneWay != 0)
                {
                    var v = new OneWayView { b = b, marks = new LineRenderer[Chevrons] };
                    for (int i = 0; i < Chevrons; i++) v.marks[i] = Line("oneway", 3, 3);
                    oneWays.Add(v);
                }
            }
        }

        LineRenderer Line(string name, int points, int order)
        {
            var g = new GameObject(name); g.transform.SetParent(transform);
            var lr = g.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.positionCount = points;
            lr.sharedMaterial = mat; lr.sortingOrder = order; lr.numCapVertices = 2;
            return lr;
        }

        public void OnWrongWay(OrbitEngine e)
        {
            // The refused body is the nearest one-way ring to the probe.
            OneWayView best = null; double bd = double.MaxValue;
            foreach (var v in oneWays) { double d = (v.b.X - e.Probe.X) * (v.b.X - e.Probe.X) + (v.b.Y - e.Probe.Y) * (v.b.Y - e.Probe.Y); if (d < bd) { bd = d; best = v; } }
            if (best != null) best.flashAt = Time.time;
        }

        public void Sync(OrbitEngine e, bool reduceMotion)
        {
            float t = Time.time;
            foreach (var v in gates)
            {
                // Motion plan: the gate waits 120 ms after the relay lights (cause, then effect), then opens in 320 ms ease-out.
                // Not waited on by the player (play goes on), but kept short so the eye links the two.
                if (!v.g.Open) { v.openedAt = -1; v.open = 0; }
                else { if (v.openedAt < 0) v.openedAt = t; v.open = Ease.OutCubic((t - v.openedAt - Timing.GateDelay) / Timing.GateOpen); }
                float ease = v.open;
                var c = Color.Lerp(Amber, new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f), ease);
                v.line.startColor = v.line.endColor = c; v.line.widthMultiplier = Mathf.Lerp(3.5f, 1f, ease);
                v.line.SetPosition(0, GameRoot.World(v.g.X1, v.g.Y, 0.05f)); v.line.SetPosition(1, GameRoot.World(v.g.X2, v.g.Y, 0.05f));
                // Sweep: a short bright segment running along the closed gate, "an energised barrier". None when open or reduced motion.
                bool sweep = !reduceMotion && ease < 0.99f;
                v.sweep.enabled = sweep;
                if (sweep)
                {
                    double len = v.g.X2 - v.g.X1, x = v.g.X1 + Mathf.Repeat(t * 160f, (float)len + 60f) - 30;
                    v.sweep.startColor = v.sweep.endColor = new Color(1f, 0.92f, 0.75f, 0.8f * (1 - ease));
                    v.sweep.widthMultiplier = 4.5f;
                    v.sweep.SetPosition(0, GameRoot.World(System.Math.Max(v.g.X1, x - 30), v.g.Y, 0.04f));
                    v.sweep.SetPosition(1, GameRoot.World(System.Math.Min(v.g.X2, x + 30), v.g.Y, 0.04f));
                }
                v.label.text = v.g.Open ? Strings.Get("gate_open") : Strings.Get("gate") + " · " + v.g.Relays.Length + " " + Strings.Get("relays");
                v.label.color = v.g.Open ? new Color(Cyan.r, Cyan.g, Cyan.b, 0.6f) : Amber;
                v.label.transform.position = GameRoot.World(v.g.X1 + 10, v.g.Y - 8, 0);
            }
            foreach (var v in relays)
            {
                var b = v.b; var p = e.Probe;
                bool active = p.Lock == b && !b.Lit && (!p.Tentative || p.Confirmed);
                v.arc.enabled = active;
                if (active)
                {
                    // Arc from where the lap started to where the probe is now; full circle = lit.
                    double sweep = System.Math.Min(p.Total, Const.Tau), start = p.Angle - sweep * p.Dir;
                    for (int i = 0; i < ArcPoints; i++)
                    {
                        double a = start + sweep * p.Dir * i / (ArcPoints - 1);
                        v.arc.SetPosition(i, GameRoot.World(b.X + System.Math.Cos(a) * b.RingR, b.Y + System.Math.Sin(a) * b.RingR, 0.02f));
                    }
                    v.arc.startColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f); v.arc.endColor = Cyan;
                }
                // Motion plan: panels turn gold first (BodyView, 180 ms), then the halo grows in 260 ms ease-out. The old idle
                // pulse is gone: a breathing halo told the player nothing after the first second.
                if (!b.Lit) v.litAt = -1; else if (v.litAt < 0) v.litAt = t;
                float h = b.Lit ? Ease.OutCubic((t - v.litAt - Timing.RelayPanel) / Timing.RelayHalo) : 0;
                v.halo.enabled = h > 0;
                v.halo.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.3f * h);
                v.halo.transform.position = GameRoot.World(b.X, b.Y, 0.08f);
                v.halo.transform.localScale = Vector3.one * (float)(b.R * 5) * (reduceMotion ? 1f : Mathf.Lerp(0.6f, 1f, h));
            }
            foreach (var v in oneWays)
            {
                // WRONG WAY: two hard amber flashes of 90 ms (on, off, on, off = 360 ms). Hard steps, not a fade: it is an alarm.
                var b = v.b; float since = v.flashAt < 0 ? 99 : t - v.flashAt;
                bool on = since < Timing.WrongWayFlash * 4 && ((int)(since / Timing.WrongWayFlash) % 2 == 0);
                var c = on ? Amber : new Color(1, 1, 1, 0.55f);
                double drift = reduceMotion ? 0 : t * 0.5 * b.OneWay;   // slow travel in the allowed direction
                for (int i = 0; i < Chevrons; i++)
                {
                    double a = drift + i * Const.Tau / Chevrons, R = b.RingR;
                    // Tangent in the allowed spin direction (Core angle convention, y down): d/da (cos, sin) × OneWay.
                    double tx = -System.Math.Sin(a) * b.OneWay, ty = System.Math.Cos(a) * b.OneWay, nx = System.Math.Cos(a), ny = System.Math.Sin(a);
                    double cx = b.X + nx * R, cy = b.Y + ny * R, s = 6;
                    var lr = v.marks[i]; lr.startColor = lr.endColor = c; lr.widthMultiplier = 2f;
                    lr.SetPosition(0, GameRoot.World(cx - tx * s + nx * s, cy - ty * s + ny * s, 0.03f));
                    lr.SetPosition(1, GameRoot.World(cx + tx * s * 0.6, cy + ty * s * 0.6, 0.03f));
                    lr.SetPosition(2, GameRoot.World(cx - tx * s - nx * s, cy - ty * s - ny * s, 0.03f));
                }
            }
        }
    }
}
