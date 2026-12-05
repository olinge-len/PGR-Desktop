Shader "PGRDesktop/Homeland/Earth"
{
    Properties
    {
        _MainTex ("Earth Surface", 2D) = "white" {}
        _CloudMap ("Clouds and City Lights", 2D) = "black" {}
        _BumpMap ("Surface Normal", 2D) = "bump" {}
        _Ramp ("Sunlight Ramp", 2D) = "white" {}
        _SunDirection ("Sun Direction", Vector) = (-0.92,0.53,-0.21,0)
        _Exposure ("Exposure", Float) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _CloudMap, _BumpMap, _Ramp;
            float3 _SunDirection;
            float _Exposure;

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 tangent : TEXCOORD3;
                float3 bitangent : TEXCOORD4;
            };

            Varyings vert(Input v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = UnityObjectToWorldDir(v.tangent.xyz);
                o.bitangent = cross(o.normal, o.tangent) * v.tangent.w * unity_WorldTransformParams.w;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float3 sun = normalize(_SunDirection);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                // Temp_Earth_02 authors separate scroll speeds for the surface and clouds.
                float2 uv = i.uv + float2(_Time.y * 0.004, 0);
                half3 surface = tex2D(_MainTex, uv).rgb;
                half4 clouds = tex2D(_CloudMap, i.uv + float2(_Time.y * 0.00742, 0));
                half3 bump = UnpackNormal(tex2D(_BumpMap, uv));
                float3 detailNormal = normalize(normal * bump.z + (i.tangent * bump.x + i.bitangent * bump.y) * 0.5);
                float sunlight = dot(normal, sun);
                half3 ramp = tex2D(_Ramp, float2(saturate(sunlight * 0.5 + 0.5), 0.5)).rgb;
                float light = lerp(0.06, 0.67, smoothstep(-0.10, 0.62, dot(detailNormal, sun)));
                surface = lerp(surface, dot(surface, half3(0.23, 0.53, 0.24)), 0.43);
                half3 color = surface * light * 0.77 * lerp(half3(0.88, 0.93, 1), ramp, 0.15);
                float cloudLight = 0.24 + 0.12 * smoothstep(-0.16, 0.50, sunlight);
                float cloudDetail = saturate(0.28 + surface.r * 2.4);
                color += clouds.r * clouds.r * cloudLight * cloudDetail * half3(0.78, 0.89, 1.0);
                color += clouds.a * (1 - smoothstep(-0.55, 0.0, sunlight)) * half3(0.045, 0.024, 0.011);
                float grazing = 1 - saturate(dot(normal, view));
                float litLimb = smoothstep(0.08, 0.76, sunlight);
                float cloudLimb = (1 - litLimb) * (0.15 + clouds.r * 0.34);
                color += pow(grazing, 2.75) * (half3(0.33, 0.48, 0.73) + cloudLimb * half3(0.74, 0.91, 1.17));
                color += pow(grazing, 1.35) * litLimb * half3(1.32, 1.43, 1.54);
                return half4(color * _Exposure, 1);
            }
            ENDCG
        }
    }
}
