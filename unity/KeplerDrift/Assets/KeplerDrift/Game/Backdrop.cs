// Backdrop (art round 3, 2026-12-07): sparse star field in three parallax layers + one sun glow. Visual research: "a sparse,
// dim star field; only one flare, from the sun". Stars are pooled sprites placed once; each layer moves at a fraction of the
// camera (0.08 / 0.18 / 0.35), so depth reads when the camera climbs after a fling. Layers wrap vertically: a star leaving the
// bottom re-enters at the top, there is no visible tiling seam because positions are random within one view-height band.
// The sun sits off the top-left corner (the same direction as Planet.shader's _SunDirection) and is fixed to the camera:
// it is effectively at infinity. Reduced motion: no twinkle; parallax stays (it follows the player's own motion).
using UnityEngine;

namespace KeplerDrift.Game
{
    public sealed class Backdrop : MonoBehaviour
    {
        static readonly float[] LayerSpeed = { 0.08f, 0.18f, 0.35f };
        static readonly int[] LayerCount = { 70, 36, 14 };
        static readonly float[] LayerSize = { 1.1f, 1.6f, 2.3f };
        static readonly float[] LayerAlpha = { 0.35f, 0.55f, 0.8f };

        Transform[][] stars; SpriteRenderer[] near; Vector2[][] home; float[][] phase; SpriteRenderer sun, sunCore;
        public bool ReduceMotion;
        float width = 420, height = 880;

        public void Setup(float w, float h)
        {
            width = w; height = h;
            if (stars != null) return;
            stars = new Transform[3][]; home = new Vector2[3][]; phase = new float[3][];
            var rng = new System.Random(11);
            for (int l = 0; l < 3; l++)
            {
                int n = LayerCount[l]; stars[l] = new Transform[n]; home[l] = new Vector2[n]; phase[l] = new float[n];
                for (int i = 0; i < n; i++)
                {
                    var g = new GameObject("star"); g.transform.SetParent(transform);
                    var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = BodyView.Circle(); sr.sortingOrder = -10 + l;
                    float warm = (float)rng.NextDouble();
                    // Mostly blue-white, a few warm stars: real star colours, desaturated so they never compete with the HUD cyan.
                    sr.color = warm > 0.85f ? new Color(1f, 0.88f, 0.74f, LayerAlpha[l]) : new Color(0.86f, 0.92f, 1f, LayerAlpha[l]);
                    g.transform.localScale = Vector3.one * LayerSize[l] * (0.6f + (float)rng.NextDouble() * 0.7f);
                    if (l == 2) { if (near == null) near = new SpriteRenderer[n]; near[i] = sr; }
                    stars[l][i] = g.transform; home[l][i] = new Vector2((float)rng.NextDouble() * (w + 40) - 20, (float)rng.NextDouble() * h);
                    phase[l][i] = (float)rng.NextDouble() * 6.28f;
                }
            }
            var sg = new GameObject("sun_glow"); sg.transform.SetParent(transform);
            sun = sg.AddComponent<SpriteRenderer>(); sun.sprite = Art.Glow(); sun.sortingOrder = -6; sun.color = new Color(1f, 0.86f, 0.62f, 0.35f);
            sun.transform.localScale = Vector3.one * 620;
            var sc = new GameObject("sun_core"); sc.transform.SetParent(transform);
            sunCore = sc.AddComponent<SpriteRenderer>(); sunCore.sprite = Art.Glow(); sunCore.sortingOrder = -5; sunCore.color = new Color(1f, 0.97f, 0.9f, 0.9f);
            sunCore.transform.localScale = Vector3.one * 120;
        }

        // camTop = world px of the view's top edge (OrbitEngine.CameraY). World px y grows downward (GameRoot.World flips it).
        public void Sync(double camTop)
        {
            if (stars == null) return;
            float t = Time.time;
            for (int l = 0; l < 3; l++)
            {
                float off = (float)camTop * LayerSpeed[l];
                for (int i = 0; i < stars[l].Length; i++)
                {
                    float y = Mathf.Repeat(home[l][i].y - off, height);
                    stars[l][i].position = GameRoot.World(home[l][i].x, camTop + y, 1f);
                    if (!ReduceMotion && l == 2)
                    {
                        // Only the nearest layer twinkles, slowly: a field where every star flickers reads as noise.
                        var sr = near[i];   // cached: no GetComponent per star per frame
                        var c = sr.color; c.a = LayerAlpha[l] * (0.75f + 0.25f * Mathf.Sin(t * 1.3f + phase[l][i])); sr.color = c;
                    }
                }
            }
            sun.transform.position = GameRoot.World(-40, camTop - 60, 0.9f);
            sunCore.transform.position = GameRoot.World(-40, camTop - 60, 0.85f);
        }
    }
}
