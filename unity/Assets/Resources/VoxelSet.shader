// VoxelSet.cs: a cube map in 3D, at the target's full resolution. Pass 0 draws the cubes: their colour x the light baked
// by tools/blender/maps/vox_export.py, a thin bright rim on each cube's edges, glow, the effects' light, tone and fog. Pass 1 lays a
// layer (a finished premultiplied picture) over them: clouds, or on a pixel-art set the whole set, crisp and lit by the effects.
// tools/blender/maps/vox_view.js is the same shading in WebGL.
// Gamma project: colours and the target are raw sRGB, the light maths is done in linear here.
Shader "Hidden/ClashHorizon/VoxelSet"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    float _Sharp;          // 1 on a pixel-art set: crisp texels of even size at any zoom
    float4x4 _VP;
    float4 _Fog;
    float _Expo, _FogK, _D0, _Edge, _Unit;  // _Unit: BU per snorm16 unit of a vertex position
    float4 _Eye;           // the camera (BU)
    float4 _LightP[16];    // the effects' lights: position (BU, on the fight plane), core radius
    float4 _LightC[16];    // sRGB colour, strength
    float _NL, _Gain;      // how many, the map's light gain (StageArt.LightGain)

    float3 ToLin(float3 c) { return lerp(pow((c + 0.055) / 1.055, 2.4), c / 12.92, step(c, 0.04045)); }
    float3 ToSrgb(float3 c) { c = saturate(c); return lerp(1.055 * pow(c, 1.0 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308)); }
    float3 Tone(float3 c) { const float k = 0.75; return lerp(k + (1 - k) * (1 - exp(-(c - k) / (1 - k))), c, step(c, k)); }
    ENDCG
    SubShader
    {
        Pass
        {
            Cull Off ZTest LEqual ZWrite On Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct appdata { float4 pos : POSITION; float4 col : COLOR; float4 alb : TEXCOORD0; };  // snorm16 cubes + corner
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 light : TEXCOORD1; float4 alb : TEXCOORD2; float d : TEXCOORD3; float3 wp : TEXCOORD4; };

            v2f vert(appdata v)
            {
                v2f o;
                float3 p = v.pos.xyz * _Unit;
                float k = round(v.pos.w * 32767);  // the face's corner, 0..3 in uv order
                o.pos = mul(_VP, float4(p, 1));
                o.d = o.pos.w;  // the projection keeps the view depth (BU) in w
                o.uv = float2(step(0.5, k) * step(k, 2.5), step(1.5, k));  // 0..1 across the cube face
                o.light = v.col.rgb * v.col.rgb * 8;  // stored as sqrt(light / 8)
                o.alb = v.alb;  // sRGB colour, glow in alpha
                o.wp = p;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 e2 = min(i.uv, 1 - i.uv);
                float e = min(e2.x, e2.y), fw = max(fwidth(i.uv.x), fwidth(i.uv.y));
                // the rim fades out when a cube shrinks to a few pixels, so far cubes don't turn to grids
                float rim = (1 - smoothstep(0.09 - fw, 0.09 + fw, e)) * (1 - smoothstep(0.12, 0.3, fw));
                float3 a = ToLin(i.alb.rgb);
                // The effects' light: a pool on what is near, and on the floors a soft sheen towards the eye.
                float3 v = normalize(_Eye.xyz - i.wp), n = normalize(cross(ddx(i.wp), ddy(i.wp)));
                n *= sign(dot(n, v));
                float3 pool = 0, sheen = 0;
                for (int k = 0; k < 16; ++k)
                {
                    if (k >= (int)_NL) break;
                    float3 l = _LightP[k].xyz - i.wp;
                    float dist = length(l);
                    l /= max(dist, 1e-4);
                    float3 lc = ToLin(_LightC[k].rgb) * _LightC[k].a;
                    float f = saturate(1 - (dist - _LightP[k].w) / 2.0), g = saturate(1 - (dist - _LightP[k].w) / 3.0);
                    pool += lc * (f * f * saturate(dot(n, l) * 0.5 + 0.5));
                    float s = saturate(dot(reflect(-v, n), l));
                    sheen += lc * (s * s * s * s * g * g);
                }
                float3 lit = a * (i.light * (1 + _Edge * rim) + i.alb.a * 3.0 + min(pool, 0.6) * (3.0 * _Gain)) + min(sheen, 0.6) * (step(0.5, n.z) * 1.2 * _Gain);
                float3 c = ToSrgb(Tone(lit * _Expo));
                float f = 1 - exp(-max(i.d - _D0, 0) / _FogK);
                return float4(lerp(c, _Fog.rgb, f * 0.9), 1);
            }
            ENDCG
        }
        Pass
        {
            Cull Off ZTest LEqual ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct appdata { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = mul(_VP, float4(v.pos, 1));
                o.uv = v.uv;  // Unity keeps a loaded picture's top row at v = 1: corner BL is (0, 0)
                o.wp = v.pos;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // Pixel art: each texel a crisp square, one screen pixel blended at its seams (no uneven columns or
                // crawl when the camera zooms or pans). Both samples outside any branch: they need the gradients.
                float2 p = i.uv * _MainTex_TexelSize.zw, s = floor(p + 0.5);
                float4 crisp = tex2Dlod(_MainTex, float4((s + clamp((p - s) / fwidth(p), -0.5, 0.5)) * _MainTex_TexelSize.xy, 0, 0));
                float4 smooth = tex2D(_MainTex, i.uv);
                if (_Sharp < 0.5) return smooth;
                float4 c = crisp;
                // The effects' light: a pool in their colour on what is near them, as on the cube sets.
                // shortcut: no floor sheen here (a picture has no normals); bake a floor mask if the floors look flat.
                float3 pool = 0;
                for (int k = 0; k < 16; ++k)
                {
                    if (k >= (int)_NL) break;
                    float f = saturate(1 - (length(_LightP[k].xyz - i.wp) - _LightP[k].w) / 2.0);
                    pool += ToLin(_LightC[k].rgb) * (_LightC[k].a * f * f);
                }
                float3 g = min(pool, 0.6) * (3.0 * _Gain), a = ToLin(c.rgb / max(c.a, 1e-4));
                return float4(ToSrgb(a * (1 + g) + 0.08 * g) * c.a, c.a);
            }
            ENDCG
        }
    }
}
