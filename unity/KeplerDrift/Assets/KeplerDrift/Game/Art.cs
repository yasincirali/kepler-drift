// Procedural sprites (art round 3, 2026-12-07). Everything is generated once at runtime and cached: no texture files, no
// licence question (docs/visual-research.md), and the sun direction baked into the rocks matches Planet.shader's _SunDirection
// (top-left), so a rock and a planet next to each other are lit from the same side. That shared light is the single cheapest
// realism cue on a phone (visual research: "one sun, hard terminator").
using UnityEngine;

namespace KeplerDrift.Game
{
    public static class Art
    {
        static readonly Vector3 Sun = new Vector3(-0.62f, 0.62f, 0.48f).normalized;   // texture space, y up (Unity)
        static Sprite glow, nebula, shaft, vignette, grain; static readonly Sprite[] rocks = new Sprite[3], cracked = new Sprite[3], shards = new Sprite[4];

        static float Hash(float x, float y) { float s = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return s - Mathf.Floor(s); }

        // Radial falloff for additive glows (sun, probe, lit relay). Alpha = (1 - d)^3: a bright core with a long soft tail.
        public static Sprite Glow()
        {
            if (glow != null) return glow;
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1 - d, 3);
                p[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(p); t.Apply();
            return glow = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        // Asteroid: a lumpy outline (radius modulated by a few sine harmonics with random phase) shaded as a rough sphere
        // from the shared sun, with small dark pits. Three variants so the belt does not look stamped. 1 unit across.
        public static Sprite Rock(int variant)
        {
            variant = Mathf.Abs(variant) % rocks.Length;
            if (rocks[variant] != null) return rocks[variant];
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = new Color32[N * N];
            float ph1 = Hash(variant, 1) * 6.28f, ph2 = Hash(variant, 2) * 6.28f, ph3 = Hash(variant, 3) * 6.28f;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                float edge = 0.78f + 0.09f * Mathf.Sin(a * 2 + ph1) + 0.06f * Mathf.Sin(a * 3 + ph2) + 0.04f * Mathf.Sin(a * 5 + ph3);
                if (d > edge + 0.04f) { p[y * N + x] = new Color32(0, 0, 0, 0); continue; }
                float r = d / edge, z = Mathf.Sqrt(Mathf.Max(0, 1 - r * r));
                var n = new Vector3(dx / edge, dy / edge, z);
                float lit = Mathf.Clamp01(Vector3.Dot(n, Sun) * 0.85f + 0.2f);
                float pit = 0;
                for (int k = 0; k < 4; k++)
                {
                    float cx = Hash(variant * 9 + k, 5) * 1.2f - 0.6f, cy = Hash(variant * 9 + k, 6) * 1.2f - 0.6f, cr = 0.12f + Hash(k, variant) * 0.12f;
                    float cd = Mathf.Sqrt((dx - cx) * (dx - cx) + (dy - cy) * (dy - cy)) / cr;
                    if (cd < 1) pit += (1 - cd * cd) * 0.35f;
                }
                float g = Mathf.Lerp(0.08f, 0.78f, lit) * (1 - pit) * (0.9f + Hash(x, y) * 0.12f);
                float alpha = Mathf.Clamp01((edge + 0.04f - d) / 0.04f);
                p[y * N + x] = new Color32((byte)(g * 196), (byte)(g * 186), (byte)(g * 172), (byte)(alpha * 255));
            }
            t.SetPixels32(p); t.Apply();
            return rocks[variant] = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        // Cracked rock (round 4, 2026-12-08): the same lit rock with three warm fissures running from a point near the centre to
        // the edge, glowing faintly from inside. Why a shape cue and not only a tint: "this one breaks" must read for colour-blind
        // players too, and fissures are what a real fractured boulder looks like. Pixels near a fissure line darken at the rim
        // and glow amber in the core (1.2 px wide at 64 px).
        public static Sprite CrackedRock(int variant)
        {
            variant = Mathf.Abs(variant) % cracked.Length;
            if (cracked[variant] != null) return cracked[variant];
            var src = Rock(variant).texture; const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = src.GetPixels32();
            float ox = (Hash(variant, 11) - 0.5f) * 0.3f, oy = (Hash(variant, 12) - 0.5f) * 0.3f;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                int i = y * N + x; if (p[i].a == 0) continue;
                float dx = (x + 0.5f) / N * 2 - 1 - ox, dy = (y + 0.5f) / N * 2 - 1 - oy;
                float best = 9;
                for (int k = 0; k < 3; k++)
                {
                    // Each fissure is a ray with a slight zigzag (sine on the distance along it).
                    float a = Hash(variant * 5 + k, 13) * 6.28f + k * 2.1f, cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    float along = dx * cx + dy * cy; if (along < 0) continue;
                    float side = -dx * cy + dy * cx + Mathf.Sin(along * 14 + k) * 0.035f;
                    best = Mathf.Min(best, Mathf.Abs(side) * N * 0.5f / (0.6f + along));
                }
                if (best > 2.2f) continue;
                float core = Mathf.Clamp01(1.2f - best), rim = Mathf.Clamp01(2.2f - best) * 0.6f;
                var c = p[i];
                float r = c.r * (1 - rim) + 255 * core, g = c.g * (1 - rim) + 170 * core, b = c.b * (1 - rim) + 90 * core;
                p[i] = new Color32((byte)Mathf.Min(255, r), (byte)Mathf.Min(255, g), (byte)Mathf.Min(255, b), c.a);
            }
            t.SetPixels32(p); t.Apply();
            return cracked[variant] = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        // Shard: an angular 4-6 sided chip of the same rock (lit from the shared sun, one bright facet), for the shatter burst.
        public static Sprite Shard(int variant)
        {
            variant = Mathf.Abs(variant) % shards.Length;
            if (shards[variant] != null) return shards[variant];
            const int N = 32; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = new Color32[N * N]; int sides = 4 + variant % 3;
            var vx = new float[sides]; var vy = new float[sides];
            for (int k = 0; k < sides; k++) { float a = (k + Hash(variant, k) * 0.6f) / sides * 6.28f, r = 0.55f + Hash(k, variant + 3) * 0.4f; vx[k] = Mathf.Cos(a) * r; vy[k] = Mathf.Sin(a) * r; }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1; bool inside = true; int facet = 0; float fd = 9;
                for (int k = 0; k < sides; k++)
                {
                    int j = (k + 1) % sides; float ex = vx[j] - vx[k], ey = vy[j] - vy[k];
                    float cross = ex * (dy - vy[k]) - ey * (dx - vx[k]);
                    if (cross < 0) { inside = false; break; }
                    float dist = cross / Mathf.Sqrt(ex * ex + ey * ey); if (dist < fd) { fd = dist; facet = k; }
                }
                if (!inside) { p[y * N + x] = new Color32(0, 0, 0, 0); continue; }
                float na = (facet + 0.5f) / sides * 6.28f; float lit = Mathf.Clamp01(Mathf.Cos(na) * Sun.x + Mathf.Sin(na) * Sun.y) * 0.6f + 0.25f;
                float g = lit * (0.9f + Hash(x, y) * 0.1f);
                p[y * N + x] = new Color32((byte)(g * 200), (byte)(g * 188), (byte)(g * 172), 255);
            }
            t.SetPixels32(p); t.Apply();
            return shards[variant] = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        // Small spacecraft built from rectangles: a body and two solar panels. Used for the probe, relays and (larger) the station.
        // Returns the root; panels are children so the whole craft rotates as one.
        public static Transform Craft(Transform parent, string name, float body, float panelLen, Color hull, Color panel, int order)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            Part(root, "hull", Vector2.zero, new Vector2(body, body * 1.25f), hull, order + 1);
            Part(root, "panel_l", new Vector2(-(body * 0.5f + panelLen * 0.5f + body * 0.1f), 0), new Vector2(panelLen, body * 0.45f), panel, order);
            Part(root, "panel_r", new Vector2(body * 0.5f + panelLen * 0.5f + body * 0.1f, 0), new Vector2(panelLen, body * 0.45f), panel, order);
            return root;
        }

        static void Part(Transform parent, string name, Vector2 pos, Vector2 size, Color c, int order)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = new Vector3(size.x, size.y, 1);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = BodyView.Square(); sr.color = c; sr.sortingOrder = order;
        }

        // ---- Direction B "Cinematic" (2026-12-07) ----

        static float VNoise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        // Nebula band: low-contrast fbm clouds, cool teal-to-violet, brightest along a diagonal band (the galactic plane look).
        // Vertically periodic (y is sampled on a circle) so two stacked copies wrap without a seam. 0.5 x 1 unit, scaled by Backdrop.
        public static Sprite Nebula()
        {
            if (nebula != null) return nebula;
            const int W = 128, H = 256; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, ang = y / (float)H * Mathf.PI * 2;
                float cy = Mathf.Cos(ang) * 1.6f, sy = Mathf.Sin(ang) * 1.6f;   // circle in noise space: periodic in y
                float n = 0, amp = 0.5f, f = 1;
                for (int o = 0; o < 5; o++) { n += amp * VNoise(u * 3 * f + cy * f + 10, sy * f + 20 + o * 7); amp *= 0.5f; f *= 2; }
                float band = Mathf.Exp(-Mathf.Pow((u - 0.55f - 0.25f * Mathf.Sin(ang)) / 0.28f, 2));
                float a = Mathf.Clamp01((n - 0.38f) * 1.8f) * band;
                var c = Color.Lerp(new Color(0.18f, 0.42f, 0.55f), new Color(0.42f, 0.3f, 0.6f), Mathf.Clamp01(n * 1.4f - 0.3f));
                p[y * W + x] = new Color(c.r, c.g, c.b, a * 0.22f);
            }
            t.SetPixels32(p); t.Apply();
            return nebula = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), H);   // 0.5 x 1 unit
        }

        // Sun shaft: a soft wedge, bright at the top (the sun end), fading along its length and across its width. 0.125 x 1 unit.
        public static Sprite Shaft()
        {
            if (shaft != null) return shaft;
            const int W = 16, H = 128; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float along = y / (float)(H - 1), across = Mathf.Abs((x + 0.5f) / W * 2 - 1);
                float widthAt = Mathf.Lerp(0.35f, 1f, 1 - along);   // narrow at the sun (top), wider far away
                float a = Mathf.Pow(along, 1.6f) * Mathf.Clamp01(1 - across / widthAt);
                p[y * W + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
            t.SetPixels32(p); t.Apply();
            return shaft = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), H);   // 0.125 x 1 unit
        }

        // Vignette: transparent centre, darker corners (elliptical, smooth). 1 x 1 unit, stretched to the view.
        public static Sprite Vignette()
        {
            if (vignette != null) return vignette;
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var p = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((d - 0.45f) / 0.55f));
                p[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(p); t.Apply();
            return vignette = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        // Grain: static luminance noise, tiled (FullRect mesh is required for SpriteDrawMode.Tiled). 128 px = 128 units: one
        // texel per screen-ish pixel at the logical 420 px width.
        public static Sprite Grain()
        {
            if (grain != null) return grain;
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var p = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { byte v = (byte)(Hash(x * 1.7f, y * 2.3f) * 255); p[y * N + x] = new Color32(v, v, v, 255); }
            t.SetPixels32(p); t.Apply();
            return grain = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 1, 0, SpriteMeshType.FullRect);
        }
    }
}
