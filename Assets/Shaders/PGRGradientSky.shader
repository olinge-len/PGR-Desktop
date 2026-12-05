Shader "PGRDesktop/GradientSky"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.18, 0.36, 0.62, 1)
        _HorizonColor ("Horizon Color", Color) = (0.72, 0.82, 0.9, 1)
        _GroundColor ("Ground Color", Color) = (0.18, 0.16, 0.15, 1)
        _Exponent ("Exponent", Range(0.2, 8)) = 1.6
        _GroundFade ("Ground Fade", Range(0.1, 8)) = 2.5
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _HorizonColor;
            fixed4 _GroundColor;
            float _Exponent;
            float _GroundFade;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);
                float down = saturate(-dir.y);

                float3 sky = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(up, _Exponent));
                float3 ground = lerp(_HorizonColor.rgb * 0.85, _GroundColor.rgb, pow(down, _GroundFade));
                float3 color = dir.y >= 0 ? sky : ground;
                return fixed4(color, 1);
            }
            ENDCG
        }
    }

    FallBack Off
}
