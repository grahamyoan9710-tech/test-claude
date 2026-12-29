// render_light.cpp kLitFrag: the effects' light added to what is drawn under it, blended dst * (1 + src): it brightens
// the surfaces in their own colour (a dark floor stays dark) without washing them to white. Frame px, y down.
Shader "Hidden/ClashHorizon/Lit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Blend DstColor One, Zero One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _LightA[16];  // centre (frame px), core radius, reach
            float4 _LightB[16];  // colour, strength
            float _Count;
            float4 _FloorY;      // back edge, walk line, front edge (frame y), depth per px of the floor
            float4 _Ends;        // the floor's left and right ends at its back edge, then at its front edge (frame x)
            float4 _Gain;        // on the floor, elsewhere

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 a : TEXCOORD2;  // Rl's vertex alpha
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 p : TEXCOORD1;  // frame px, alpha
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.p = float3(mul(UNITY_MATRIX_MV, v.vertex).xy, v.a.x);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float a = tex2D(_MainTex, i.uv).a * i.p.z;
                float2 p = i.p.xy;
                float2 e = lerp(_Ends.xy, _Ends.zw, saturate((p.y - _FloorY.x) / max(_FloorY.z - _FloorY.x, 1.0)));
                bool onFloor = p.y >= _FloorY.x && p.y <= _FloorY.z && p.x >= e.x && p.x <= e.y;  // (its ends are rails, ridges...)
                float3 L = 0;
                for (int k = 0; k < 16; ++k)
                {
                    if (k >= (int)_Count) break;
                    float2 d = p - _LightA[k].xy;
                    // A point of the floor is lit from the light's height above it, at its depth: the pool is an ellipse.
                    float dist = onFloor ? length(float3(d.x, max(_FloorY.y - _LightA[k].y, 0.0), (p.y - _FloorY.y) * _FloorY.w)) : length(d);
                    float f = saturate(1.0 - (dist - _LightA[k].z) / _LightA[k].w);
                    L += _LightB[k].rgb * (_LightB[k].a * f * f);
                }
                return float4(L * ((onFloor ? _Gain.x : _Gain.y) * a), a);
            }
            ENDCG
        }
    }
}
