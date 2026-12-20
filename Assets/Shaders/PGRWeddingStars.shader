Shader "PGRDesktop/Wedding/Stars"
{
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct app
            {
                float4 vertex : POSITION;
                float3 uvSize : TEXCOORD0;
                half4 color : COLOR;
            };
            struct vary
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : COLOR;
            };
            vary vert(app v)
            {
                vary o;
                float3 ray = normalize(mul((float3x3)unity_ObjectToWorld, v.vertex.xyz));
                float4 view = mul(UNITY_MATRIX_V, float4(_WorldSpaceCameraPos + ray * (_ProjectionParams.z * 0.96), 1));
                // Billboard angular size comes from the authored star data.
                view.xy += v.uvSize.xy * (v.uvSize.z * 0.014 * _ProjectionParams.z);
                o.position = mul(UNITY_MATRIX_P, view);
                o.uv = v.uvSize.xy;
                o.color = v.color.rgb;
                return o;
            }
            half4 frag(vary i) : SV_Target
            {
                half radius = dot(i.uv, i.uv);
                half core = exp2(-radius * 6.6h) * (1 - smoothstep(0.47h, 1.0h, radius));
                return half4(i.color * half3(0.86h, 0.97h, 1.18h) * core * 0.58h, 0);
            }
            ENDCG
        }
    }
}
