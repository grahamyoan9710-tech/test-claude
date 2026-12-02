// raylib's default shader (texel * vertex colour) for Rl.cs. Colours arrive in TEXCOORD1/2 as raw bytes / 255,
// since GL.Color is gamma-converted in a linear project. _Show = 1 shows the frame on the sRGB back buffer.
Shader "Hidden/ClashHorizon/Rl"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Src ("Src", Float) = 5
        _Dst ("Dst", Float) = 10
        _SrcA ("SrcA", Float) = 1
        _DstA ("DstA", Float) = 10
        _Show ("Show", Float) = 0
        _Font ("Font", Float) = 0
        _Tint ("Tint", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Blend [_Src] [_Dst], [_SrcA] [_DstA]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Show;
            float4 _Tint;  // fighter_art.cpp's tint shader: the texel mixed towards rgb by a (a hit flash, a form's colour)
            float _Font;  // 1 for a font atlas (Alpha8): white glyphs whose coverage is the texel's alpha, whatever rgb the platform returns

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 rgb : TEXCOORD1;
                float2 a : TEXCOORD2;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = float4(v.rgb, v.a.x);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Show > 0.5)  // DrawTexture sends no TEXCOORD1/2; the exact decode round-trips the bytes through the sRGB back buffer
                {
                    float3 c = tex2D(_MainTex, i.uv).rgb;
                    return float4(GammaToLinearSpaceExact(c.r), GammaToLinearSpaceExact(c.g), GammaToLinearSpaceExact(c.b), 1);
                }
                float4 t = tex2D(_MainTex, i.uv);
                if (_Font > 0.5) t.rgb = 1;
                t.rgb = lerp(t.rgb, _Tint.rgb, _Tint.a);
                return t * i.color;
            }
            ENDCG
        }
    }
}
