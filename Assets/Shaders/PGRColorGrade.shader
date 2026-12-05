Shader "PGRDesktop/ColorGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Contrast ("Contrast", Range(0.5, 2)) = 1.08
        _Saturation ("Saturation", Range(0, 2)) = 1.15
        _Brightness ("Brightness", Range(0.5, 2)) = 1.02
        _Vignette ("Vignette", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Contrast;
            float _Saturation;
            float _Brightness;
            float _Vignette;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 source = tex2D(_MainTex, i.uv);
                float3 color = source.rgb;
                color = (color - 0.5) * _Contrast + 0.5;
                float luminance = dot(color, float3(0.299, 0.587, 0.114));
                color = lerp(luminance.xxx, color, _Saturation);
                color *= _Brightness;

                float2 offset = i.uv - 0.5;
                float vignette = saturate(1.0 - dot(offset, offset) * _Vignette * 4.0);
                color *= vignette;

                return fixed4(saturate(color), source.a);
            }
            ENDCG
        }
    }

    FallBack Off
}
