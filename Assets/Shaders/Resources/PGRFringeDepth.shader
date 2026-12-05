Shader "Hidden/PGRDesktop/FringeDepth"
{
    Properties { _MainTex ("Eye or Brow Mask", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            BlendOp Min
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4x4 _PGRFringeProjection;
            struct Output { float4 position : SV_POSITION; float depth : TEXCOORD0; };
            Output vert(float4 vertex : POSITION)
            {
                float3 p = mul(_PGRFringeProjection, mul(unity_ObjectToWorld, vertex)).xyz;
                Output o;
                o.position = float4(p.xy * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.position.y *= -1;
                #endif
                o.depth = p.z;
                return o;
            }
            float frag(Output i) : SV_Target { return saturate(i.depth); }
            ENDCG
        }

        Pass
        {
            Cull Back ZWrite Off ZTest Always
            ColorMask R
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 frag(Output i) : SV_Target { return tex2D(_MainTex, i.uv).rrrr; }
            ENDCG
        }
    }
}
