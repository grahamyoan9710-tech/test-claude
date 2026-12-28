// VoxelSet.cs: a block map in 3D. Pass 0 draws the blocks (atlas x the light baked by tools/blender/maps/vox_export.py,
// banded in steps, glow, tone, stepped fog) or a cloud layer (already finished, alpha cut); alpha keeps the view depth
// (negative on a layer) for pass 1, which outlines the near silhouettes and makes alpha coverage again.
// Gamma project: textures and the target are raw sRGB, the light maths is done in linear here.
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
    float4x4 _VP;
    float4 _Fog;
    float _Expo, _Step, _FogK, _D0, _OLine, _Layer;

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

            struct appdata { float3 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 light : TEXCOORD1; float d : TEXCOORD2; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = mul(_VP, float4(v.pos, 1));
                o.d = o.pos.w;  // the projection keeps the view depth (BU) in w
                o.uv = v.uv;
                o.light = v.col.rgb * v.col.rgb * 8;  // stored as sqrt(light / 8)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                if (_Layer > 0.5)
                {
                    clip(t.a - 0.5);
                    return float4(t.rgb, -i.d);
                }
                float lum = max(dot(i.light, float3(0.2126, 0.7152, 0.0722)), 1e-4);
                float3 L = i.light * (exp2(round(log2(lum) / _Step) * _Step) / lum);  // light in bands, its hue kept
                float3 c = ToLin(t.rgb) * L + ToLin(t.rgb * t.a) * 3.0;               // alpha = the texel's glow
                c = ToSrgb(Tone(c * _Expo));
                float f = 1 - exp(-max(i.d - _D0, 0) / _FogK);
                c = lerp(c, _Fog.rgb, floor(f * 7) / 7 * 0.9);
                return float4(c, i.d);
            }
            ENDCG
        }
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float4 s = tex2D(_MainTex, i.uv);
                if (s.a == 0) return float4(0, 0, 0, 0);
                float d = s.a, edge = 0;
                if (d > 0 && d < _OLine)  // a near block's pixel: dark if a neighbour is empty or much deeper
                {
                    float2 t = _MainTex_TexelSize.xy;
                    float2 o[4] = { float2(t.x, 0), float2(-t.x, 0), float2(0, t.y), float2(0, -t.y) };
                    for (int k = 0; k < 4; k++)
                    {
                        float n = tex2D(_MainTex, i.uv + o[k]).a;
                        edge = max(edge, (n == 0 || abs(n) > d * 1.08 + 0.6) ? 1 : 0);
                    }
                }
                float3 c = edge > 0 ? s.rgb * float3(0.42, 0.36, 0.48) + float3(0.02, 0, 0.04) : s.rgb;
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
