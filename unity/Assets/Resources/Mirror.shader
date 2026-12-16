// render_light.cpp kMirrorFrag without RTX: a glossy floor mirrors the sky behind it (_Back: the frame before the fighters)
// and, by its walk line, what stands on it (_Now: the frame now). The quad carries world positions; screen blend.
Shader "Hidden/ClashHorizon/Mirror"
{
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Blend OneMinusDstColor One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Now, _Back;
            float4 _Cam;    // zoom, camera target
            float4 _Size;   // camera offset, frame size (px)
            float4 _Floor;  // back edge, walk line, front edge (world y), gloss
            float4 _Ends;   // the floor's left and right ends at its back edge, then at its front edge (world x)
            float4 _Rain;   // ripple size (world units), time

            struct appdata { float4 vertex : POSITION; float2 w : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 w : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.w = v.w;
                return o;
            }

            // A world point's frame pixel (y down, as drawn), kept inside the frame, as a uv (textures are stored bottom-up).
            float2 px(float x, float y)
            {
                float2 s = clamp(float2((x - _Cam.y) * _Cam.x + _Size.x, (y - _Cam.z) * _Cam.x + _Size.y), 0.5, _Size.zw - 0.5);
                return float2(s.x / _Size.z, 1.0 - s.y / _Size.w);
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 w = i.w, g = px(w.x, w.y);
                // Something drawn over the floor here (a foot, an effect...), not a shadow (the floor, only darker).
                float3 here = tex2D(_Now, g).rgb, was = tex2D(_Back, g).rgb;
                float dim = dot(here, was) / max(dot(was, was), 1e-4);
                float covered = max(smoothstep(0.03, 0.08, length(here - was * min(dim, 1.0))), smoothstep(1.03, 1.12, dim));
                float back = w.y - _Floor.x, front = max(w.y - _Floor.y, 0.0);
                float t = saturate(back / (_Floor.z - _Floor.x)), u = saturate(front / (_Floor.z - _Floor.y));
                float x = w.x + _Rain.x * sin(w.y * 1.7 + _Rain.y * 5.0) * (0.3 + t);
                float ySky = _Floor.x - back * (1.6 + 2.4 * t), yNear = _Floor.y - front * (1.2 + 2.0 * u);
                float3 sky = 0, near = 0;
                float hit = 0;
                for (int k = -2; k <= 2; ++k)
                {
                    float f = k * 0.5, wk = (3 - abs(k)) / 9.0;  // (the floor's blur is 1 without RTX)
                    float3 a = tex2D(_Back, px(x + f * (0.4 + 2.0 * t), ySky)).rgb;
                    float2 q = px(x + f * (0.3 + 2.0 * u), yNear);
                    float3 b = tex2D(_Now, q).rgb, o = tex2D(_Back, q).rgb;
                    sky += a * a * wk;
                    near += pow(b, 1.5) * wk;
                    hit += smoothstep(0.02, 0.08, length(b - o)) * wk;  // a fighter or an effect stands there
                }
                sky *= pow(1.0 - t, 0.7);
                near *= 1.0 - 0.6 * u;
                float3 c = lerp(sky, near, hit * step(0.0, w.y - _Floor.y + 2.0));
                // Only on the floor: its ends (rails, roof ridges...) do not mirror.
                float2 e = lerp(_Ends.xy, _Ends.zw, t);
                float inside = smoothstep(e.x, e.x + 3.0, w.x) * smoothstep(e.y, e.y - 3.0, w.x);
                return float4(c * (_Floor.w * (1.0 - covered) * inside), 1.0);
            }
            ENDCG
        }
    }
}
