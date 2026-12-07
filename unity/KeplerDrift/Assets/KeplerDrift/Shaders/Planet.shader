// Planet: URP 2D sprite shader. A sphere normal is generated from the quad sprite's UV; light comes from _SunDirection, not a
// 2D Light. Why not 2D lights: the scene has a single sun and its direction is mission data; the 2D light system drew every
// body with its own light volume and needed an extra pass on mobile, here a single pass is enough.
// Lighting: "wrap" diffuse (light wraps slightly past the terminator; a thin-atmosphere body's night side is not pitch black),
// soft terminator (smoothstep; a hard line stair-stepped at low resolution), rim glow (_AtmosphereColor; strong on the sun
// side), a faint halo outside the disk. The colour triple is the prototype's `base` array: lit, mid, night.
// The disk is _DiskRatio of the quad; the rest goes to the halo. Edge anti-aliasing via fwidth (1-1.5 px at every scale).
// Surface detail (2026-12-07, art round 3): procedural, no textures (no licence question, no download size, crisp at every
// scale). The disk point is mapped to longitude/latitude of the sphere so features curve over the limb instead of sliding
// flat across it; _Spin turns the globe slowly (0 with reduced motion, set by BodyView). Surfaces (_Surface):
//   0 flat (old look) · 1 Earth: ocean, land, ice caps, clouds · 2 cratered (Moon, rocks) · 3 Mars: dust tones, dark maria,
//   north cap · 4 Venus: warped cloud bands. Value-noise fBm, 5 octaves: measured cheap enough for the 5-6 bodies on screen.
Shader "KeplerDrift/Planet"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Lit ("Lit", Color) = (0.93, 0.65, 0.49, 1)
        _Mid ("Mid", Color) = (0.71, 0.33, 0.18, 1)
        _Night ("Night", Color) = (0.29, 0.11, 0.06, 1)
        _SunDirection ("Sun direction (UV space, z = out of the screen)", Vector) = (-0.62, 0.62, 0.48, 0)
        _Wrap ("Wrap", Range(0, 1)) = 0.3
        _Terminator ("Terminator softness", Range(0.01, 0.5)) = 0.16
        _AtmosphereColor ("Atmosphere colour", Color) = (0.55, 0.75, 1, 1)
        _AtmosphereStrength ("Atmosphere strength", Range(0, 2)) = 0.6
        _DiskRatio ("Disk / quad", Range(0.5, 1)) = 0.82
        _Surface ("Surface (0 flat, 1 earth, 2 craters, 3 mars, 4 venus)", Float) = 0
        _Seed ("Seed", Float) = 0
        _Spin ("Spin (radians/s)", Float) = 0.02
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        // Premultiplied alpha: so no dark fringe stays at the edge where the halo (outside the disk) and the disk overlap in one pass.
        Blend One OneMinusSrcAlpha
        Cull Off ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            // SRP Batcher compatibility: all material properties in a single CBUFFER.
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Lit, _Mid, _Night, _AtmosphereColor;
                float4 _SunDirection;
                half _Wrap, _Terminator, _AtmosphereStrength, _DiskRatio;
                float _Surface, _Seed, _Spin;
            CBUFFER_END

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p), u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            float fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                [unroll] for (int k = 0; k < 5; k++) { s += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }
            // Craters: distance to the nearest cell centre of a jittered grid; bowl inside, bright rim at the edge.
            float craters(float2 p)
            {
                float2 i = floor(p), f = frac(p); float m = 0.0;
                [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y), o = float2(hash21(i + g), hash21(i + g + 7.7));
                    float rad = 0.25 + 0.3 * hash21(i + g + 3.3);
                    float d = length(g + o - f) / rad;
                    m += d < 1.0 ? -(1.0 - d * d) * 0.5 : (d < 1.25 ? (1.25 - d) * 0.6 : 0.0);
                }
                return m;
            }

            // Albedo for the surface at sphere point n (lit side colour before lighting). base = the flat day colour.
            half3 Surface(float3 n, half3 baseDay)
            {
                float lon = atan2(n.x, n.z) + _Time.y * _Spin + _Seed * 3.1, lat = asin(clamp(n.y, -1.0, 1.0));
                float2 q = float2(lon, lat * 1.6);
                if (_Surface < 0.5) return baseDay;
                if (_Surface < 1.5)   // Earth
                {
                    float h = fbm(q * 1.6 + _Seed);
                    half3 ocean = lerp(half3(0.05, 0.15, 0.34), half3(0.12, 0.32, 0.56), h);
                    half3 land = lerp(half3(0.22, 0.36, 0.18), half3(0.58, 0.5, 0.34), saturate((h - 0.53) * 4.0));
                    half3 c = h > 0.53 ? land : ocean;
                    c = lerp(c, half3(0.9, 0.93, 0.95), saturate((abs(lat) - 1.15 + (h - 0.5) * 0.4) * 5.0));
                    float cl = fbm(float2(lon * 2.2 - _Time.y * _Spin * 0.6, lat * 4.0) + 40.0);
                    return lerp(c, half3(0.96, 0.97, 0.98), saturate((cl - 0.52) * 3.0) * 0.85);
                }
                if (_Surface < 2.5)   // cratered
                {
                    float g = fbm(q * 2.2 + _Seed) * 0.5 + 0.75 + craters(q * 2.6 + _Seed * 5.0) * 0.35;
                    float maria = smoothstep(0.5, 0.6, fbm(q * 0.8 + _Seed + 9.0));
                    return baseDay * g * lerp(1.0, 0.72, maria);
                }
                if (_Surface < 3.5)   // Mars
                {
                    float h = fbm(q * 1.8 + _Seed), d = fbm(q * 4.5 + 30.0);
                    half3 c = lerp(_Mid.rgb, _Lit.rgb, h) * lerp(1.0, 0.62, smoothstep(0.55, 0.7, d));
                    c *= 0.9 + craters(q * 3.0 + 2.0) * 0.12;
                    return lerp(c, half3(0.93, 0.91, 0.88), saturate((lat - 1.2 + (h - 0.5) * 0.3) * 6.0));
                }
                // Venus: bands along latitude, warped by a slow noise so they do not look ruled.
                float w = fbm(q * 1.2 + _Seed) * 2.0;
                float band = fbm(float2(lon * 0.6, lat * 6.0 + w) + _Time.y * _Spin * 0.3);
                return lerp(_Mid.rgb, _Lit.rgb * 1.05, band);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv * 2.0 - 1.0) / _DiskRatio;   // disk edge = 1
                float r = length(p);
                float3 L = normalize(_SunDirection.xyz);

                // Disk: sphere normal from UV (z = sqrt(1 - r^2)).
                float z = sqrt(saturate(1.0 - r * r));
                float3 n = float3(p, z);
                float ndl = dot(n, L);
                float wrapped = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                half3 day = lerp(_Mid.rgb, _Lit.rgb, wrapped);
                // Surface detail replaces the flat ramp; lighting (wrap) still shapes it so the sphere reads the same.
                if (_Surface > 0.5) day = Surface(n, _Lit.rgb) * lerp(0.55, 1.0, wrapped);
                half night = smoothstep(0.0, _Terminator, wrapped);   // soft terminator
                half3 col = lerp(_Night.rgb, day, night);
                // Rim glow: grows as the surface turns toward the edge (z -> 0), strong on the sun side, fading on the night side.
                float2 dir = r > 1e-4 ? p / r : float2(0, 0);
                half sunSide = saturate(dot(dir, normalize(L.xy + 1e-4)) * 0.5 + 0.5);
                half rim = pow(1.0 - z, 3.0) * _AtmosphereStrength * sunSide;
                col += _AtmosphereColor.rgb * rim;
                half aw = max(fwidth(r) * 1.5, 1e-4);
                half disk = saturate((1.0 - r) / aw);

                // Halo: faint light fading from the disk edge to the quad edge (none on an airless body: _AtmosphereStrength = 0).
                half margin = max(1.0 / _DiskRatio - 1.0, 1e-3);
                half h = saturate(1.0 - (r - 1.0) / margin);
                half halo = h * h * h * 0.35 * _AtmosphereStrength * sunSide * step(1.0, r + aw);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half a = disk + halo * (1.0 - disk);
                half3 rgb = col * disk + _AtmosphereColor.rgb * halo * (1.0 - disk);   // premultiplied
                half k = tex.a * i.color.a;
                return half4(rgb * i.color.rgb * k, a * k);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
