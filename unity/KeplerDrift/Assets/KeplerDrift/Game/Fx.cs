// VFX layer (2026-12-07, owner: "graphics, animation, sfx, vfx and vibration must give a satisfying feel"). Two primitives
// and a camera shake, all pooled: no Instantiate, no allocation after Awake (CLAUDE.md: no allocations in Update).
//   Burst: short-lived dots that fly out and shrink (sparks, debris, flame).
//   Ring:  an expanding circle that fades (shockwave on lock, relay, dock).
//   Shake: "trauma" model (Squirrel Eiserloh, GDC 2016): offset = trauma² × max, trauma decays linearly. Squaring keeps small
//          bumps subtle and big hits strong; decay in 0.35 s so the HUD never feels seasick.
// Reduced motion: shake is zero and bursts/rings are shortened and kept in place (they still mark WHAT happened, a static
// flash is not motion). Sound and haptics are untouched by reduced motion (they are not motion).
// World units are prototype px (GameRoot.World), so sizes below read as pixels on a 420-wide screen.
using UnityEngine;

namespace KeplerDrift.Game
{
    public sealed class Fx : MonoBehaviour
    {
        const int MaxDots = 160, MaxRings = 10, RingPoints = 48, MaxShards = 40;
        const float ShakeMaxPx = 9f, ShakeDecay = 1f / Timing.ShakeDecay;

        struct Dot { public Vector3 p, v; public float life, max, s0, s1; public Color c; }
        struct RingFx { public Vector3 p; public float life, max, r0, r1, w; public Color c; }

        readonly Dot[] dots = new Dot[MaxDots]; readonly SpriteRenderer[] dotViews = new SpriteRenderer[MaxDots];
        readonly RingFx[] rings = new RingFx[MaxRings]; readonly LineRenderer[] ringViews = new LineRenderer[MaxRings];
        int nextDot, nextRing; float trauma, seed;
        // Shards (round 4): real rock chips with spin, so a break reads as "the rock came apart", not as generic sparks.
        struct ShardFx { public Vector3 p, v; public float life, max, rot, spin, size; }
        readonly ShardFx[] shards = new ShardFx[MaxShards]; readonly SpriteRenderer[] shardViews = new SpriteRenderer[MaxShards]; int nextShard;
        public bool ReduceMotion;

        void Awake()
        {
            var mat = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < MaxDots; i++)
            {
                var g = new GameObject("fx_dot"); g.transform.SetParent(transform);
                var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = BodyView.Circle(); sr.sortingOrder = 6; sr.enabled = false;
                dotViews[i] = sr;
            }
            for (int i = 0; i < MaxRings; i++)
            {
                var g = new GameObject("fx_ring"); g.transform.SetParent(transform);
                var lr = g.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.loop = true; lr.positionCount = RingPoints;
                lr.sharedMaterial = mat; lr.sortingOrder = 6; lr.enabled = false;
                ringViews[i] = lr;
            }
            for (int i = 0; i < MaxShards; i++)
            {
                var g = new GameObject("fx_shard"); g.transform.SetParent(transform);
                var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = Art.Shard(i); sr.sortingOrder = 5; sr.enabled = false;
                shardViews[i] = sr;
            }
            seed = Random.value * 100f;
        }

        // Rock break (owner 2026-12-08: "the ship breaking rocks should have a nice animation"). Order on screen, cause first:
        //   0 ms   white flash + hot core where the rock was (the impact point)
        //   0 ms   8-10 shards fly out: biased forward along the probe's path (momentum carries through, 35% of its velocity),
        //          each spinning, slowing with drag, fading over ~0.6 s
        //   0 ms   amber sparks, fast and short (the fissures' heat escaping)
        //   40 ms  dust: slow, large, grey puffs that linger longest (the cloud the ship has just punched through)
        //   shockwave ring, ease-out expo
        // Reduced motion: shards stay in place and fade (the rock visibly broke, nothing flies), no shake (GameRoot).
        public void Shatter(Vector3 pos, float rockSize, Vector2 probeVel)
        {
            var carry = (Vector3)(probeVel * 60f * 0.35f);   // probe px/frame -> px/s, 35% carried into the debris
            int n = 8 + Random.Range(0, 3);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.7f) / n * Mathf.PI * 2, sp = 70f + Random.value * 110f;
                ref var s = ref shards[nextShard];
                s.p = pos + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * rockSize * 0.3f;
                s.v = ReduceMotion ? Vector3.zero : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * sp + carry;
                s.rot = Random.value * 360f; s.spin = ReduceMotion ? 0 : (Random.value - 0.5f) * 900f;
                s.size = rockSize * (0.28f + Random.value * 0.3f);
                s.max = s.life = Timing.ShatterBurst * (1.2f + Random.value * 0.6f);
                nextShard = (nextShard + 1) % MaxShards;
            }
            Burst(pos, new Color(1f, 1f, 1f, 0.95f), 1, 0, 0.12f, rockSize * 2.2f);                 // flash
            Burst(pos, new Color(1f, 0.72f, 0.35f), 12, 220, Timing.ShatterBurst * 0.6f, 2.5f);     // sparks
            for (int i = 0; i < 6; i++)                                                             // dust
            {
                ref var d = ref dots[nextDot];
                float a = Random.value * Mathf.PI * 2;
                d.p = pos; d.v = ReduceMotion ? Vector3.zero : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (20f + Random.value * 35f) + carry * 0.4f;
                d.max = d.life = Timing.ShatterBurst * 2.2f; d.s0 = rockSize * 0.9f; d.s1 = rockSize * 2.4f; d.c = new Color(0.62f, 0.6f, 0.57f, 0.35f);
                nextDot = (nextDot + 1) % MaxDots;
            }
            Ring(pos, new Color(1f, 0.85f, 0.6f, 0.7f), rockSize * 0.6f, rockSize * 3.2f, Timing.ShatterBurst, 2f);
        }

        // Dots fly out evenly around a circle (plus jitter) or inside a cone when dir is non-zero (flame, debris off a wall).
        public void Burst(Vector3 pos, Color c, int count, float speed, float life, float size, Vector2 dir = default, float spreadDeg = 360f)
        {
            float baseAng = dir.sqrMagnitude > 0 ? Mathf.Atan2(dir.y, dir.x) : 0;
            float spread = spreadDeg * Mathf.Deg2Rad;
            for (int i = 0; i < count; i++)
            {
                float a = spreadDeg >= 360f ? (i + Random.value * 0.6f) / count * Mathf.PI * 2 : baseAng + (Random.value - 0.5f) * spread;
                float sp = speed * (0.55f + Random.value * 0.6f);
                ref var d = ref dots[nextDot];
                d.p = pos; d.v = ReduceMotion ? Vector3.zero : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * sp;
                d.max = d.life = (ReduceMotion ? 0.5f : 1f) * life * (0.7f + Random.value * 0.5f);
                d.s0 = size * (0.7f + Random.value * 0.6f); d.s1 = 0; d.c = c;
                nextDot = (nextDot + 1) % MaxDots;
            }
        }

        public void Ring(Vector3 pos, Color c, float r0, float r1, float life, float width)
        {
            ref var r = ref rings[nextRing];
            r.p = pos; r.c = c; r.w = width; r.max = r.life = ReduceMotion ? life * 0.6f : life;
            r.r0 = r0; r.r1 = ReduceMotion ? r0 : r1;   // reduced motion: the ring flashes in place instead of expanding
            nextRing = (nextRing + 1) % MaxRings;
        }

        public void Shake(float amount) { if (!ReduceMotion) trauma = Mathf.Min(1f, trauma + amount); }

        // Camera offset for this frame (world px). Perlin noise, not Random: neighbouring frames stay coherent so it reads as a
        // jolt, not as jitter.
        public Vector3 ShakeOffset()
        {
            if (trauma <= 0) return Vector3.zero;
            float t = Time.unscaledTime * 38f, k = trauma * trauma * ShakeMaxPx;
            return new Vector3((Mathf.PerlinNoise(seed, t) - 0.5f) * 2f * k, (Mathf.PerlinNoise(seed + 7f, t) - 0.5f) * 2f * k, 0);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            trauma = Mathf.Max(0, trauma - ShakeDecay * dt);
            for (int i = 0; i < MaxDots; i++)
            {
                ref var d = ref dots[i]; var v = dotViews[i];
                if (d.life <= 0) { if (v.enabled) v.enabled = false; continue; }
                d.life -= dt; float u = 1 - Mathf.Clamp01(d.life / d.max);
                d.p += d.v * dt; d.v *= 1f - 3.2f * dt;   // drag: sparks slow down instead of flying off-screen
                v.enabled = true; v.transform.position = d.p;
                v.transform.localScale = Vector3.one * Mathf.Lerp(d.s0, d.s1, u * u);
                v.color = new Color(d.c.r, d.c.g, d.c.b, d.c.a * (1 - u));
            }
            for (int i = 0; i < MaxShards; i++)
            {
                ref var s = ref shards[i]; var v = shardViews[i];
                if (s.life <= 0) { if (v.enabled) v.enabled = false; continue; }
                s.life -= dt; float u = 1 - Mathf.Clamp01(s.life / s.max);
                s.p += s.v * dt; s.v *= 1f - 1.8f * dt; s.rot += s.spin * dt;   // less drag than sparks: rock is heavy
                v.enabled = true; v.transform.position = s.p; v.transform.rotation = Quaternion.Euler(0, 0, s.rot);
                v.transform.localScale = Vector3.one * s.size * (1 - u * 0.35f);
                v.color = new Color(1, 1, 1, 1 - u * u);   // holds its opacity, then fades at the end (rock does not "evaporate")
            }
            for (int i = 0; i < MaxRings; i++)
            {
                ref var r = ref rings[i]; var lr = ringViews[i];
                if (r.life <= 0) { if (lr.enabled) lr.enabled = false; continue; }
                r.life -= dt; float u = 1 - Mathf.Clamp01(r.life / r.max), e = Ease.OutExpo(u);   // ease-out expo: the hit lands at once, the tail settles (motion plan)
                float rad = Mathf.Lerp(r.r0, r.r1, e);
                lr.enabled = true; lr.widthMultiplier = r.w * (1 - u * 0.7f);
                var c = new Color(r.c.r, r.c.g, r.c.b, r.c.a * (1 - u)); lr.startColor = lr.endColor = c;
                for (int k = 0; k < RingPoints; k++)
                {
                    float a = k / (float)RingPoints * Mathf.PI * 2;
                    lr.SetPosition(k, r.p + new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, -0.2f));
                }
            }
        }
    }
}
