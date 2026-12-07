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
        static Sprite glow; static readonly Sprite[] rocks = new Sprite[3];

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
    }
}
