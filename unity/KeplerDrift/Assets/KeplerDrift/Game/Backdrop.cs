// Backdrop, art direction B "Cinematic" (owner chose B, 2026-12-07). Layers, back to front:
//   nebula band (0.05 of camera speed) -> three star layers (0.08 / 0.18 / 0.35) -> sun glow + shafts -> world -> grain + vignette.
// Visual research: "a sparse, dim star field; only one flare, from the sun". Grade: cool space (blue-teal nebula, blue-white
// stars) against one warm source (the sun), so warm = heat everywhere on screen.
// Motion plan (owner, 2026-12-07: "no animation without a reason"):
//   - Parallax only follows the camera, i.e. the player's own flight; it tells depth and direction. Nothing drifts on its own.
//   - Star twinkle was removed (it told nothing).
//   - Sun shafts brighten with Heat (following it over ~200 ms, ease-in-out): "you are close to the sun". No idle shimmer.
//   - Grain is a static texture on the camera and the vignette is static: film look without motion.
// Reduced motion: parallax stays (it is the player's own motion); shaft brightness steps without the follow.
using UnityEngine;

namespace KeplerDrift.Game
{
    public sealed class Backdrop : MonoBehaviour
    {
        static readonly float[] LayerSpeed = { 0.08f, 0.18f, 0.35f };
        static readonly int[] LayerCount = { 70, 36, 14 };
        static readonly float[] LayerSize = { 1.1f, 1.6f, 2.3f };
        static readonly float[] LayerAlpha = { 0.35f, 0.55f, 0.8f };
        const float NebulaSpeed = 0.05f;
        const int Shafts = 5;

        Transform[][] stars; Vector2[][] home;
        SpriteRenderer sun, sunCore; SpriteRenderer[] nebula; SpriteRenderer[] shafts;
        public bool ReduceMotion;
        float width = 420, height = 880, heatVis;

        public void Setup(float w, float h, Transform cam)
        {
            width = w; height = h;
            if (stars != null) return;
            stars = new Transform[3][]; home = new Vector2[3][];
            var rng = new System.Random(11);
            // Nebula: two stacked copies of one tall tile so it wraps without a seam (the tile's noise is vertically periodic).
            nebula = new SpriteRenderer[2];
            for (int k = 0; k < 2; k++)
            {
                var ng = new GameObject("nebula"); ng.transform.SetParent(transform);
                nebula[k] = ng.AddComponent<SpriteRenderer>(); nebula[k].sprite = Art.Nebula(); nebula[k].sortingOrder = -12;
                ng.transform.localScale = new Vector3(w * 1.3f * 2f, h, 1);   // sprite is 0.5 x 1 unit
            }
            for (int l = 0; l < 3; l++)
            {
                int n = LayerCount[l]; stars[l] = new Transform[n]; home[l] = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    var g = new GameObject("star"); g.transform.SetParent(transform);
                    var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = BodyView.Circle(); sr.sortingOrder = -10 + l;
                    float warm = (float)rng.NextDouble();
                    // Mostly blue-white, a few warm stars: real star colours, desaturated so they never compete with the HUD cyan.
                    sr.color = warm > 0.85f ? new Color(1f, 0.88f, 0.74f, LayerAlpha[l]) : new Color(0.86f, 0.92f, 1f, LayerAlpha[l]);
                    g.transform.localScale = Vector3.one * LayerSize[l] * (0.6f + (float)rng.NextDouble() * 0.7f);
                    stars[l][i] = g.transform; home[l][i] = new Vector2((float)rng.NextDouble() * (w + 40) - 20, (float)rng.NextDouble() * h);
                }
            }
            var sg = new GameObject("sun_glow"); sg.transform.SetParent(transform);
            sun = sg.AddComponent<SpriteRenderer>(); sun.sprite = Art.Glow(); sun.sortingOrder = -6; sun.color = new Color(1f, 0.82f, 0.56f, 0.35f);
            sun.transform.localScale = Vector3.one * 620;
            var sc = new GameObject("sun_core"); sc.transform.SetParent(transform);
            sunCore = sc.AddComponent<SpriteRenderer>(); sunCore.sprite = Art.Glow(); sunCore.sortingOrder = -5; sunCore.color = new Color(1f, 0.97f, 0.9f, 0.9f);
            sunCore.transform.localScale = Vector3.one * 120;
            // Shafts: long soft wedges fanning from the sun into the view (towards bottom-right, the light direction).
            shafts = new SpriteRenderer[Shafts];
            for (int i = 0; i < Shafts; i++)
            {
                var g = new GameObject("sun_shaft"); g.transform.SetParent(sg.transform.parent);
                shafts[i] = g.AddComponent<SpriteRenderer>(); shafts[i].sprite = Art.Shaft(); shafts[i].sortingOrder = -4;
                float ang = -45f + (i - (Shafts - 1) * 0.5f) * 9f + (float)(rng.NextDouble() - 0.5) * 4f;   // degrees, Unity space
                g.transform.rotation = Quaternion.Euler(0, 0, ang + 90f);
                g.transform.localScale = new Vector3((26f + (float)rng.NextDouble() * 30f) * 8f, 520f + (float)rng.NextDouble() * 260f, 1);   // sprite is 0.125 x 1 unit
            }
            // Screen-space finish on the camera: static grain + vignette. Above the world, below the UI Toolkit HUD.
            if (cam != null)
            {
                var vg = new GameObject("vignette"); vg.transform.SetParent(cam, false); vg.transform.localPosition = new Vector3(0, 0, 5);
                var v = vg.AddComponent<SpriteRenderer>(); v.sprite = Art.Vignette(); v.sortingOrder = 50; v.color = new Color(0, 0, 0, 0.55f);
                vg.transform.localScale = new Vector3(w * 1.02f, h * 1.02f, 1);
                var gg = new GameObject("grain"); gg.transform.SetParent(cam, false); gg.transform.localPosition = new Vector3(0, 0, 5);
                var gr = gg.AddComponent<SpriteRenderer>(); gr.sprite = Art.Grain(); gr.sortingOrder = 51; gr.color = new Color(1, 1, 1, 0.05f);
                gr.drawMode = SpriteDrawMode.Tiled; gr.size = new Vector2(w, h);
            }
        }

        // camTop = world px of the view's top edge (OrbitEngine.CameraY). heat = OrbitEngine.Heat / 100.
        public void Sync(double camTop, float heat)
        {
            if (stars == null) return;
            for (int l = 0; l < 3; l++)
            {
                float off = (float)camTop * LayerSpeed[l];
                for (int i = 0; i < stars[l].Length; i++)
                {
                    float y = Mathf.Repeat(home[l][i].y - off, height);
                    stars[l][i].position = GameRoot.World(home[l][i].x, camTop + y, 1f);
                }
            }
            float ny = Mathf.Repeat(-(float)camTop * NebulaSpeed, height);
            nebula[0].transform.position = GameRoot.World(width * 0.5, camTop + ny - height * 0.5, 1.1f);
            nebula[1].transform.position = GameRoot.World(width * 0.5, camTop + ny + height * 0.5, 1.1f);

            var sp = GameRoot.World(-40, camTop - 60, 0.9f);
            sun.transform.position = sp; sunCore.transform.position = sp + new Vector3(0, 0, -0.05f);
            heatVis = ReduceMotion ? heat : Mathf.MoveTowards(heatVis, heat, Time.deltaTime / Timing.SunHeatFollow);
            float a = 0.035f + 0.17f * Ease.InOutSine(heatVis);
            for (int i = 0; i < shafts.Length; i++)
            {
                var t = shafts[i].transform;
                // Pivot at the sprite's top: the shaft starts at the sun and runs along its own -up axis.
                t.position = sp + t.up * (-t.localScale.y * 0.5f) + new Vector3(0, 0, 0.02f);
                shafts[i].color = new Color(1f, 0.86f, 0.62f, a * (0.7f + 0.3f * (i % 2)));
            }
        }
    }
}
