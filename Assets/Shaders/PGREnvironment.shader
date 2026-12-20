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
        [HideInInspector] _WeddingMirror ("Wedding Mirror", Float) = 0
        [HideInInspector] _WeddingRoughnessScale ("Wedding Reflection Roughness", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0
        _SurfaceMask ("Roughness, Metallic, AO, Emission", 2D) = "white" {}
        _UseSurfaceMask ("Use Surface Mask", Float) = 0
        _DecodeRgbmLightmap ("Decode RGBM Lightmap", Float) = 0
        [HideInInspector] _ShadowMask ("Baked Shadowmask", 2D) = "white" {}
        [HideInInspector] _UseShadowMask ("Use Baked Shadowmask", Float) = 0
        [HideInInspector] _BakedShadowsOnly ("Do Not Multiply By Real-Time Shadows", Float) = 0
        [HideInInspector] _EnvironmentCube ("Environment Reflection", Cube) = "" {}
        [HideInInspector] _EnvironmentReflection ("Reflection Strength", Float) = 0
        [HideInInspector] _WeddingHorizon ("Wedding aerial perspective", Vector) = (0,0,0,0)
        [HideInInspector] _WeddingBackdrop ("Wedding distant islands", Float) = 0
        [HideInInspector] _WeddingDaylight ("Wedding day diffuse fill", Float) = 0
        [HideInInspector] _WeddingNightFill ("Wedding moonlit diffuse fill", Float) = 0
        [HideInInspector] _LocalEnvironmentCube ("Local Reflection Probe", Cube) = "" {}
        [HideInInspector] _LocalEnvironmentWeight ("Local Reflection Probe Weight", Float) = 0
        [HideInInspector] _DirectLightWeight ("Realtime Direct Strength", Float) = 0.15
        [HideInInspector] _Wind ("Wind direction, amplitude and frequency", Vector) = (0,0,0,0)
        [HideInInspector] _HeightHaze ("Height Haze", Vector) = (0,0,0,0)
        [HideInInspector] _HeightHazeTint ("Height Haze Tint", Color) = (0,0,0,0)
        [HideInInspector] _UseMaskEmission ("Use Emission Mask", Float) = 0
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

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
            sampler2D _ShadowMask;
            samplerCUBE _EnvironmentCube, _LocalEnvironmentCube;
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
            float _WeddingMirror, _WeddingRoughnessScale;
            float _UseShadowMask, _EnvironmentReflection, _LocalEnvironmentWeight, _DirectLightWeight, _UseMaskEmission;
            float4 _Wind, _HeightHaze, _HeightHazeTint, _WeddingHorizon;
            float _WeddingBackdrop, _WeddingDaylight, _WeddingNightFill;
            float _BakedShadowsOnly;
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
                float sway = sin(dot(mul(unity_ObjectToWorld, v.vertex).xz, float2(0.29, 0.41)) + _Time.y * _Wind.w);
                v.vertex.xz += _Wind.xy * (_Wind.z * sway * v.uv.y);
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
                // Some source cutout cards have zero tangents or opposing normals.
                // A neutral normal must not produce an invalid lighting vector.
                float3 surfaceNormal = i.tangent * normal.x + i.bitangent * normal.y + i.normal * normal.z;
                float3 worldNormal = dot(surfaceNormal, surfaceNormal) > 0.00001
                    ? normalize(surfaceNormal) : normalize(i.normal + float3(0, 0.001, 0));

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
                float shadow = _BakedShadowsOnly > 0.5 ? 1.0 : SHADOW_ATTENUATION(i);
                shadow *= lerp(1.0, tex2D(_ShadowMask, i.lmUv).r, _UseShadowMask);
                float3 direct = _LightColor0.rgb * NdotL * shadow * _DirectLightWeight;
                float lightmapWeight = smoothstep(0.20, 0.83, Luminance(baked));
                float3 shadowGain = lerp(_LightMapShadowGain.rgb, float3(1, 1, 1), lightmapWeight);
                float3 lighting = (baked * _LightMapIntensity + ambient + direct) * shadowGain;
                lighting += _DecodeRgbmLightmap * float3(0.034, 0.036, 0.040);
                lighting += _WeddingDaylight * float3(0.067, 0.083, 0.12);
                lighting += _WeddingNightFill * float3(0.055, 0.067, 0.104) *
                    (0.72 + 0.28 * saturate(worldNormal.y));

                float3 H = normalize(lightDir + viewDir);
                float4 mask = tex2D(_SurfaceMask, i.uv);
                float smoothness = lerp(_Glossiness, 1.0 - mask.r, _UseSurfaceMask);
                lighting *= lerp(1.0, lerp(0.64, 1.0, mask.b), _UseSurfaceMask);
                float spec = pow(saturate(dot(worldNormal, H)), lerp(4.0, 64.0, smoothness)) * _Specular;
                spec *= lerp(1.0, lerp(0.24, 1.0, mask.g), _UseSurfaceMask);
                float3 color = albedo.rgb * lighting + spec * _LightColor0.rgb * lerp(1, shadow, _UseShadowMask);
                // A little reflected sky in the darker leaves and plinths,
                // without raising the exposure of the lantern highlights.
                color += _WeddingNightFill * sqrt(saturate(albedo.rgb)) * (1 - saturate(lightmapWeight)) *
                    float3(0.019, 0.023, 0.037);
                // Blue sky bounce restores the dark greens in the foreground
                // without opening up the baked shadows on already bright stone.
                float dayShade = _WeddingDaylight * (1.0 - smoothstep(0.02, 0.26, Luminance(color)));
                color += sqrt(saturate(albedo.rgb)) * dayShade *
                    float3(0.033, 0.043, 0.077) * lerp(0.62, 1.0, saturate(worldNormal.y));
                if (_EnvironmentReflection > 0.0)
                {
                    float3 reflection = reflect(-viewDir, worldNormal);
                    float4 probe = texCUBElod(_EnvironmentCube, float4(reflection, (1 - smoothness) * 6));
                    float4 local = texCUBElod(_LocalEnvironmentCube, float4(reflection, (1 - smoothness) * 6));
                    float3 ibl = lerp(probe.rgb * probe.a, local.rgb * local.a, _LocalEnvironmentWeight);
                    float fresnel = pow(1.0 - saturate(dot(viewDir, worldNormal)), 4);
                    color += ibl * lerp(0.06 + fresnel * 0.26, albedo.rgb, mask.g * _UseSurfaceMask)
                                      * (_EnvironmentReflection * lerp(0.5, 1, shadow));
                }
                float4 emission = tex2D(_EmissionMap, i.uv);
                emission.rgb = lerp(emission.rgb, float3(1, 1, 1), _UseSurfaceMask);
                color += emission.rgb * lerp(1.0, emission.a, _EmissionMaskAlpha) * _EmissionColor.rgb
                    * lerp(1.0, mask.a, _UseMaskEmission);

                if (_FloorReflectionEnabled > 0.5)
                {
                    float4 projection = mul(_FloorReflectionVP, float4(i.worldPos, 1));
                    float2 reflectionUV = projection.xy / projection.w * 0.5 + 0.5;
                    reflectionUV += worldNormal.xz * _FloorReflectionTex_TexelSize.xy * lerp(12.0, 3.0, _WeddingMirror);
                    float2 edge = min(reflectionUV, 1.0 - reflectionUV);
                    float edgeFade = smoothstep(0.0, 0.018, min(edge.x, edge.y));
                    float fresnel = 1.0 - saturate(dot(viewDir, worldNormal));
                    float weight = _FloorReflectionStrength * (0.12 + 0.88 * fresnel * fresnel) * edgeFade;
                    float roughness = saturate(mask.r * _WeddingRoughnessScale);
                    float mip = _FloorReflectionMip + _WeddingMirror * roughness * 2.4;
                    float4 reflected = tex2Dlod(_FloorReflectionTex, float4(reflectionUV, 0, mip));
                    if (_WeddingMirror > 0.5)
                    {
                        // Polished stone: keep seams and matte parts visible,
                        // while glossy strips pick up the columns and flowers.
                        weight = _FloorReflectionStrength * (0.26 + 0.74 * fresnel) *
                            (1 - roughness * 0.72) * edgeFade * saturate(reflected.a);
                        color = lerp(color, reflected.rgb * float3(0.91, 0.94, 1.0), weight);
                    }
                    else
                        color = lerp(color, reflected.rgb * float3(0.74, 0.88, 1.0), weight);
                }

                float haze = smoothstep(_HazeRange.x, _HazeRange.y, length(toCamera)) * _HazeTint.a;
                color = lerp(color, _HazeTint.rgb, haze);
                float heightHaze = saturate((_HeightHaze.x - i.worldPos.y) / max(0.01, _HeightHaze.x - _HeightHaze.y));
                color = lerp(color, _HeightHazeTint.rgb,
                    heightHaze * _HeightHazeTint.a * smoothstep(10, 400, length(toCamera)));
                float distant = smoothstep(24.0, 1050.0, length(toCamera)) * _WeddingHorizon.a;
                float faceLight = 0.55 + 0.45 * saturate(dot(worldNormal, lightDir));
                float3 mountain = albedo.rgb * faceLight * lerp(0.42, 1.32, _WeddingDaylight);
                float dayRelief = _WeddingBackdrop * _WeddingDaylight;
                // Let the ridges retain more of their original normal detail in
                // daytime; their distant silhouettes still blend into the air.
                mountain *= 1.0 + dayRelief * (saturate(dot(worldNormal, lightDir)) - 0.4) * 0.32;
                // The source pack has the ridges' own diffuse and normal maps.
                // Mix distance haze with those textures, not a flat silhouette.
                color = lerp(color, lerp(mountain, _WeddingHorizon.rgb, 0.12 + distant * (0.66 - dayRelief * 0.15)),
                    _WeddingBackdrop * 0.67);
                color = lerp(color, _WeddingHorizon.rgb, distant * lerp(0.72, 0.25, _WeddingBackdrop));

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
