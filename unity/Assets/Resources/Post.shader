// The fight's passes for Rl.EndWorld (Graphics.Blit): 0 FXAA, 1 AMD FSR 1 EASU (the upscale), 2 FSR 1 RCAS (sharpening).
// The old game's GLSL, as is. Then the effects' bloom for Rl.DrawGlow: 3 the first halving, bright parts first, 4 each next
// halving, 5 back up, added to the bigger size, 6 onto the frame.
Shader "Hidden/ClashHorizon/Post"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Sharp ("Sharp", Float) = 0.5
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Core;
    float4 _MainTex_TexelSize;
    float _Sharp;
    float3 T(float2 uv) { return tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb; }
    float3 T4(float2 uv, float r)  // the mean of 4 taps r texels away
    {
        float2 d = _MainTex_TexelSize.xy * r;
        return 0.25 * (T(uv + d) + T(uv - d) + T(uv + float2(d.x, -d.y)) + T(uv + float2(-d.x, d.y)));
    }
    ENDCG
    SubShader
    {
        Cull Off ZTest Always ZWrite Off Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

            float4 frag(v2f_img IN) : SV_Target
            {
                float2 uv = IN.uv, t = _MainTex_TexelSize.xy;
                float3 m = T(uv);
                float lm = Luma(m), lnw = Luma(T(uv + float2(-1, -1) * t)), lne = Luma(T(uv + float2(1, -1) * t));
                float lsw = Luma(T(uv + float2(-1, 1) * t)), lse = Luma(T(uv + float2(1, 1) * t));
                float lo = min(lm, min(min(lnw, lne), min(lsw, lse))), hi = max(lm, max(max(lnw, lne), max(lsw, lse)));
                if (hi - lo < max(0.0312, hi * 0.125)) return float4(m, 1);
                float2 dir = float2(-((lnw + lne) - (lsw + lse)), (lnw + lsw) - (lne + lse));
                float reduce = max((lnw + lne + lsw + lse) * 0.03125, 1.0 / 128.0);
                dir = clamp(dir / (min(abs(dir.x), abs(dir.y)) + reduce), -8.0, 8.0) * t;
                float3 a = 0.5 * (T(uv - dir / 6.0) + T(uv + dir / 6.0));
                float3 b = a * 0.5 + 0.25 * (T(uv - dir * 0.5) + T(uv + dir * 0.5));
                float lb = Luma(b);
                return float4(lb < lo || lb > hi ? a : b, 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float L(float3 c) { return c.b * 0.5 + (c.r * 0.5 + c.g); }

            void SetF(inout float2 dir, inout float len, float w, float lA, float lB, float lC, float lD, float lE)
            {
                float lenX = max(abs(lD - lC), abs(lC - lB)), dirX = lD - lB;
                dir.x += dirX * w;
                lenX = saturate(abs(dirX) / max(lenX, 1e-8));
                len += lenX * lenX * w;
                float lenY = max(abs(lE - lC), abs(lC - lA)), dirY = lE - lA;
                dir.y += dirY * w;
                lenY = saturate(abs(dirY) / max(lenY, 1e-8));
                len += lenY * lenY * w;
            }

            void Tap(inout float3 aC, inout float aW, float2 off, float2 dir, float2 len, float lob, float clp, float3 c)
            {
                float2 v = float2(dot(off, dir), dot(off, float2(-dir.y, dir.x))) * len;
                float d2 = min(dot(v, v), clp);
                float wB = 0.4 * d2 - 1.0, wA = lob * d2 - 1.0;
                wB *= wB;
                wA *= wA;
                wB = 1.5625 * wB - 0.5625;
                aC += c * (wB * wA);
                aW += wB * wA;
            }

            float4 frag(v2f_img IN) : SV_Target
            {
                float2 inSize = _MainTex_TexelSize.zw, pp = IN.uv * inSize - 0.5, fp = floor(pp);
                pp -= fp;
                #define E(x, y) T((fp + float2(x, y) + 0.5) / inSize)
                float3 b = E(0, -1), c = E(1, -1), e = E(-1, 0), f = E(0, 0), g = E(1, 0), h = E(2, 0);
                float3 i = E(-1, 1), j = E(0, 1), k = E(1, 1), l = E(2, 1), n = E(0, 2), o = E(1, 2);
                float bL = L(b), cL = L(c), eL = L(e), fL = L(f), gL = L(g), hL = L(h);
                float iL = L(i), jL = L(j), kL = L(k), lL = L(l), nL = L(n), oL = L(o);
                float2 dir = 0;
                float len = 0;
                SetF(dir, len, (1.0 - pp.x) * (1.0 - pp.y), bL, eL, fL, gL, jL);
                SetF(dir, len, pp.x * (1.0 - pp.y), cL, fL, gL, hL, kL);
                SetF(dir, len, (1.0 - pp.x) * pp.y, fL, iL, jL, kL, nL);
                SetF(dir, len, pp.x * pp.y, gL, jL, kL, lL, oL);
                float dirR = dot(dir, dir);
                bool zro = dirR < 1.0 / 32768.0;
                dirR = zro ? 1.0 : rsqrt(dirR);
                dir.x = zro ? 1.0 : dir.x;
                dir *= dirR;
                len *= 0.5;
                len *= len;
                float stretch = dot(dir, dir) / max(abs(dir.x), abs(dir.y));
                float2 len2 = float2(1.0 + (stretch - 1.0) * len, 1.0 - 0.5 * len);
                float lob = 0.5 - 0.29 * len, clp = 1.0 / lob;
                float3 aC = 0;
                float aW = 0;
                Tap(aC, aW, float2(0, -1) - pp, dir, len2, lob, clp, b);
                Tap(aC, aW, float2(1, -1) - pp, dir, len2, lob, clp, c);
                Tap(aC, aW, float2(-1, 1) - pp, dir, len2, lob, clp, i);
                Tap(aC, aW, float2(0, 1) - pp, dir, len2, lob, clp, j);
                Tap(aC, aW, float2(0, 0) - pp, dir, len2, lob, clp, f);
                Tap(aC, aW, float2(-1, 0) - pp, dir, len2, lob, clp, e);
                Tap(aC, aW, float2(1, 1) - pp, dir, len2, lob, clp, k);
                Tap(aC, aW, float2(2, 1) - pp, dir, len2, lob, clp, l);
                Tap(aC, aW, float2(2, 0) - pp, dir, len2, lob, clp, h);
                Tap(aC, aW, float2(1, 0) - pp, dir, len2, lob, clp, g);
                Tap(aC, aW, float2(1, 2) - pp, dir, len2, lob, clp, o);
                Tap(aC, aW, float2(0, 2) - pp, dir, len2, lob, clp, n);
                float3 mn = min(min(f, g), min(j, k)), mx = max(max(f, g), max(j, k));
                return float4(min(mx, max(mn, aC / aW)), 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img IN) : SV_Target
            {
                float2 uv = IN.uv, s = _MainTex_TexelSize.xy;
                float3 e = T(uv), b = T(uv - float2(0, s.y)), d = T(uv - float2(s.x, 0)), f = T(uv + float2(s.x, 0)), h = T(uv + float2(0, s.y));
                float3 mn4 = min(min(b, d), min(f, h)), mx4 = max(max(b, d), max(f, h));
                float3 hitMin = mn4 / (4.0 * mx4 + 1e-5), hitMax = (1.0 - mx4) / (4.0 * mn4 - 4.0 - 1e-5);
                float3 l3 = max(-hitMin, hitMax);
                float lobe = max(-0.1875, min(max(l3.r, max(l3.g, l3.b)), 0.0)) * _Sharp;
                return float4((lobe * (b + d + f + h) + e) / (4.0 * lobe + 1.0), 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img IN) : SV_Target
            {
                float3 c = T4(IN.uv, 0.5);
                return float4(c * smoothstep(0.1, 0.8, max(c.r, max(c.g, c.b))), 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img IN) : SV_Target
            {
                return float4(T4(IN.uv, 1.0), 1);
            }
            ENDCG
        }
        Pass
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img IN) : SV_Target
            {
                return float4(1.3 * T4(IN.uv, 0.75), 1);  // the widest halves carry the most: a long soft fall
            }
            ENDCG
        }
        Pass
        {
            Blend OneMinusDstColor One  // screen: bright places never burn out
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img IN) : SV_Target
            {
                float3 c = T4(IN.uv, 0.5);
                c = max(0, lerp(dot(c, float3(0.299, 0.587, 0.114)), c, 2.2));  // a white-hot core glows in its rim's colour
                float m = max(c.r, max(c.g, c.b)) + 1e-4;
                c *= 0.6 * (1 - exp(-1.3 * m)) / m;  // in hue, at most 0.6: a screen-wide ultimate stays readable
                return float4(c * (1 - 0.8 * tex2Dlod(_Core, float4(IN.uv, 0, 0)).a), 0);  // the effect keeps its colours: the light is around it
            }
            ENDCG
        }
    }
}
