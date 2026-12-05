Shader "PGRDesktop/Environment"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0,2)) = 1
        _LightMap ("Baked Lightmap", 2D) = "black" {}
        _LightMapST ("Lightmap Tiling Offset", Vector) = (1,1,0,0)
        _LightMapIntensity ("Lightmap Intensity", Range(0,4)) = 1
        _LightMapShadowGain ("Baked Shadow RGB Gain", Vector) = (1,1,1,1)
        _Ambient ("Ambient", Range(0,2)) = 0.35
        _Specular ("Specular", Range(0,2)) = 0.05
        _Glossiness ("Smoothness", Range(0,1)) = 0.1
        _EmissionMap ("Emission", 2D) = "black" {}
        _EmissionColor ("Emission Colour", Color) = (0,0,0,1)
        _EmissionMaskAlpha ("Use Emission Mask Alpha", Float) = 0
        _HazeTint ("Distance Haze Tint and Strength", Color) = (0,0,0,0)
        _HazeRange ("Distance Haze Start and End", Vector) = (6,18,0,0)
        [HideInInspector] _FloorReflectionTex ("Floor Reflection", 2D) = "black" {}
        [HideInInspector] _FloorReflectionEnabled ("Floor Reflection Enabled", Float) = 0
        _FloorReflectionStrength ("Floor Reflection Strength", Range(0,1)) = 0
        _FloorReflectionMip ("Floor Reflection Blur", Range(0,5)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0
        _SurfaceMask ("Roughness, Metallic, AO, Emission", 2D) = "white" {}
        _UseSurfaceMask ("Use Surface Mask", Float) = 0
        _DecodeRgbmLightmap ("Decode RGBM Lightmap", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            sampler2D _BumpMap;
            sampler2D _LightMap;
            sampler2D _EmissionMap;
            sampler2D _SurfaceMask;
            sampler2D _FloorReflectionTex;
            float4 _MainTex_ST;
            float4 _LightMapST;
            float4 _LightMapShadowGain;
            float4 _Color;
            float4 _EmissionColor;
            float4 _HazeTint;
            float4 _HazeRange;
            float _EmissionMaskAlpha;
            float _BumpScale;
            float _LightMapIntensity;
            float _Ambient;
            float _Specular;
            float _Glossiness;
            float _Cutoff;
            float _UseSurfaceMask;
            float _DecodeRgbmLightmap;
            float _FloorReflectionEnabled;
            float _FloorReflectionStrength;
            float _FloorReflectionMip;
            float4 _FloorReflectionTex_TexelSize;
            float4x4 _FloorReflectionVP;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 lmUv : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 tangent : TEXCOORD3;
                float3 bitangent : TEXCOORD4;
                float3 worldPos : TEXCOORD5;
                SHADOW_COORDS(6)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.lmUv = v.uv2 * _LightMapST.xy + _LightMapST.zw;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = UnityObjectToWorldDir(v.tangent.xyz);
                o.bitangent = cross(o.normal, o.tangent) * v.tangent.w;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;
                clip(albedo.a - _Cutoff);

                float3 normal = UnpackNormal(tex2D(_BumpMap, i.uv));
                normal = normalize(float3(normal.x * _BumpScale, normal.y * _BumpScale, normal.z));
                float3 worldNormal = normalize(i.tangent * normal.x + i.bitangent * normal.y + i.normal * normal.z);

                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                float3 toCamera = _WorldSpaceCameraPos - i.worldPos;
                float3 viewDir = normalize(toCamera);

                // Baked lightmap: the compressed lightmaps carry GI + direct light already.
                float4 lightmap = tex2D(_LightMap, i.lmUv);
                float3 baked = lightmap.rgb;
                if (_DecodeRgbmLightmap > 0.5)
                {
                    // Exported Unity RGBM lightmaps retain their multiplier in PNG alpha.
                    baked *= 34.493242 * pow(lightmap.a, 2.2);
                    baked = lerp(baked, Luminance(baked), 0.16);
                }

                // Small realtime contribution keeps the character and scene lights consistent.
                float3 ambient = ShadeSH9(float4(worldNormal, 1)) * _Ambient;
                float NdotL = saturate(dot(worldNormal, lightDir));
                float shadow = SHADOW_ATTENUATION(i);
                float3 direct = _LightColor0.rgb * NdotL * shadow * 0.15;
                float lightmapWeight = smoothstep(0.20, 0.83, Luminance(baked));
                float3 shadowGain = lerp(_LightMapShadowGain.rgb, float3(1, 1, 1), lightmapWeight);
                float3 lighting = (baked * _LightMapIntensity + ambient + direct) * shadowGain;
                lighting += _DecodeRgbmLightmap * float3(0.034, 0.036, 0.040);

                float3 H = normalize(lightDir + viewDir);
                float4 mask = tex2D(_SurfaceMask, i.uv);
                float smoothness = lerp(_Glossiness, 1.0 - mask.r, _UseSurfaceMask);
                lighting *= lerp(1.0, lerp(0.64, 1.0, mask.b), _UseSurfaceMask);
                float spec = pow(saturate(dot(worldNormal, H)), lerp(4.0, 64.0, smoothness)) * _Specular;
                spec *= lerp(1.0, lerp(0.24, 1.0, mask.g), _UseSurfaceMask);
                float3 color = albedo.rgb * lighting + spec * _LightColor0.rgb;
                float4 emission = tex2D(_EmissionMap, i.uv);
                emission.rgb = lerp(emission.rgb, float3(1, 1, 1), _UseSurfaceMask);
                color += emission.rgb * lerp(1.0, emission.a, _EmissionMaskAlpha) * _EmissionColor.rgb;

                if (_FloorReflectionEnabled > 0.5)
                {
                    float4 projection = mul(_FloorReflectionVP, float4(i.worldPos, 1));
                    float2 reflectionUV = projection.xy / projection.w * 0.5 + 0.5;
                    reflectionUV += worldNormal.xz * _FloorReflectionTex_TexelSize.xy * 12.0;
                    float2 edge = min(reflectionUV, 1.0 - reflectionUV);
                    float edgeFade = smoothstep(0.0, 0.018, min(edge.x, edge.y));
                    float fresnel = 1.0 - saturate(dot(viewDir, worldNormal));
                    float weight = _FloorReflectionStrength * (0.12 + 0.88 * fresnel * fresnel) * edgeFade;
                    float3 reflected = tex2Dlod(_FloorReflectionTex, float4(reflectionUV, 0, _FloorReflectionMip)).rgb;
                    color = lerp(color, reflected * float3(0.74, 0.88, 1.0), weight);
                }

                float haze = smoothstep(_HazeRange.x, _HazeRange.y, length(toCamera)) * _HazeTint.a;
                color = lerp(color, _HazeTint.rgb, haze);

                return fixed4(color, albedo.a);
            }
            ENDCG
        }

        // Shadow caster so the realtime key light still casts onto the environment.
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Cutoff;

            struct v2f { V2F_SHADOW_CASTER; float2 uv : TEXCOORD1; };

            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv).a * _Color.a - _Cutoff);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }

    FallBack Off
}
