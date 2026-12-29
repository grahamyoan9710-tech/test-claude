// raylib's default shader (texel * vertex colour) for Rl.cs. Colours arrive in TEXCOORD1/2 as raw bytes / 255,
// as raylib's raw colour maths wants. _Show = 1 shows the frame on the back buffer as it is (Gamma project: no sRGB anywhere).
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
        _Main ("Main", Vector) = (0, 0, 0, 0)
        _Hot ("Hot", Vector) = (0, 0, 0, 0)
        _Clip ("Clip", Vector) = (0, 0, 0, 0)
        _Plane ("Plane", Vector) = (0, 0, 0, 0)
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
            float4 _Main, _Hot;  // Rl.BeginPalette: the colours that replace pure red and pure yellow (none: _Main.a 0)
            float4 _Clip;  // Rl.BeginClip: frame px x0, y0, x1, y1 (none: x1 <= x0)
            float4 _Plane;  // Rl.BeginPlaneClip: keeps a*x + b*y <= c in frame px (the big text's blade cut); w 1 on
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
                float2 p : TEXCOORD2;  // frame px (GL.LoadPixelMatrix: the modelview places in pixels)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = float4(v.rgb, v.a.x);
                o.p = mul(UNITY_MATRIX_MV, v.vertex).xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Show > 0.5) return float4(tex2D(_MainTex, i.uv).rgb, 1);  // DrawTexture sends no TEXCOORD1/2
                if (_Clip.z > _Clip.x && (i.p.x < _Clip.x || i.p.x > _Clip.z || i.p.y < _Clip.y || i.p.y > _Clip.w)) discard;
                if (_Plane.w > 0.5 && dot(_Plane.xy, i.p) > _Plane.z) discard;
                float4 t = tex2D(_MainTex, i.uv);
                if (_Font > 0.5) t.rgb = 1;
                if (_Main.a > 0.5) t.rgb = max(t.r - t.g, 0) * _Main.rgb + max(t.g - t.b, 0) * _Hot.rgb + t.bbb;
                t.rgb = lerp(t.rgb, _Tint.rgb, _Tint.a);
                return t * i.color;
            }
            ENDCG
        }
    }
}
