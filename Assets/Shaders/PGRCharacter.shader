Shader "PGRDesktop/Character"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0,2)) = 1

        _MaskTex ("AO / LightMap (r ramp offset, g shadow AO, b specular)", 2D) = "white" {}
        _AOScale ("AO Scale", Range(0,1)) = 1
        _AlbedoColorIntensity ("Albedo Intensity", Range(0,2)) = 1
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.22
        _AmbientColor ("Ambient Colour", Color) = (0.42,0.46,0.55,1)
        _SkinRamp ("Skin Ramp", 2D) = "white" {}
        _SkinRate ("Skin Rate", Range(0,1)) = 0
        _SkinIntensity ("Skin Intensity", Range(0,2)) = 1
        _HETTex ("Hair Highlight", 2D) = "black" {}
        _HETStrength ("Hair Highlight Strength", Range(0,2)) = 0
        _FaceHET ("Face SDF", 2D) = "black" {}
        _FaceHETStrength ("Face SDF Strength", Range(0,1)) = 0
        _HairSpecColor ("Hair Specular Colour", Color) = (0.45,0.48,0.52,1)
        _HairSpecStrength ("Hair Specular Strength", Range(0,1)) = 0
        _HairSpecPower ("Hair Specular Power", Range(4,128)) = 32
        _HairSpecSecondaryColor ("Secondary Hair Specular", Color) = (0.25,0.28,0.32,1)
        _HairSpecSecondaryStrength ("Secondary Strength", Range(0,1)) = 0
        _HairSpecSecondaryPower ("Secondary Power", Range(4,128)) = 12
        _HairSpecSecondaryShift ("Secondary Shift", Range(-1,1)) = -0.12

        _FirstShadow ("Shadow Threshold", Range(0,1)) = 0.5
        _ShadowSmooth ("Shadow Smoothness", Range(0.001,0.5)) = 0.05
        _SecondShadow ("Second Shadow Threshold", Range(0,1)) = 0.62
        _SecondShadowStrength ("Second Shadow Strength", Range(0,1)) = 0
        _SecondShadowColor ("Second Shadow Colour", Color) = (0.72,0.70,0.80,1)
        _HairShadowOffset ("Hair Shadow Offset (ILM.g)", Range(0,0.5)) = 0
        _ShadowColor ("Shadow Tint", Color) = (0.45,0.48,0.58,1)
        _LightColorIntensity ("Light Colour Intensity", Range(0,2)) = 1

        _BloomFactor ("Bloom Factor", Range(0,4)) = 0.03
        _EmissionColor ("Emission Colour (ILM.a)", Color) = (1,1,1,1)
        _EmissionStrength ("Emission Strength", Range(0,4)) = 0

        _SpecularIntensity ("Specular Intensity", Range(0,64)) = 1
        _SpecularShiness ("Specular Shiness", Range(1,128)) = 22
        _SpecularThreshold ("Specular Threshold", Range(0,1)) = 0
        _SpecularSoftness ("Specular Softness", Range(0.001,1)) = 0.08
        _PBRRate ("PBR Rate", Range(0,1)) = 1
        _Metallic ("Metallic", Range(0,1)) = 0
        _Roughness ("Roughness", Range(0,1)) = 1

        _RimIntensity ("Rim Intensity", Range(0,8)) = 0
        _RimThreshold ("Rim Threshold", Range(0,1)) = 0.1
        _RimMin ("Rim Min", Range(0,1)) = 0.6
        _RimMax ("Rim Max", Range(0,1)) = 1
        _RimColor ("Rim Colour", Color) = (1,1,1,1)

        _OutlineColor ("Outline Colour", Color) = (0.06,0.05,0.07,1)
        _OutlineWidth ("Outline Width", Range(0,0.02)) = 0.0012
        _OutlineVertexWidth ("Outline Vertex Width", Range(0,4)) = 1

        IF_SKIN ("IF Skin", Float) = 0
        IF_RIM ("IF Rim", Float) = 0
        IF_SMOOTH_SHADOW ("IF Smooth Shadow", Float) = 0
        IF_INVERT_SPECULAR ("IF Invert Specular", Float) = 0
        IF_SPECULAR_SHADOW_INTENSITY ("IF Specular Shadow Intensity", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        // Base pass: PGR style two step diffuse + ramp skin + GGX specular + rim.
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            sampler2D _BumpMap;
            sampler2D _MaskTex;
            sampler2D _SkinRamp;
            sampler2D _HETTex;
            sampler2D _FaceHET;
            float4 _MainTex_ST;
            float4 _Color;
            float _Cutoff;
            float _BumpScale;
            float _AOScale;
            float _AlbedoColorIntensity;
            float _AmbientStrength;
            float4 _AmbientColor;
            float _SkinRate;
            float _SkinIntensity;
            float _HETStrength;
            float _FaceHETStrength;
            float4 _HairSpecColor;
            float _HairSpecStrength;
            float _HairSpecPower;
            float4 _SecondShadowColor;
            float4 _EmissionColor;
            float _SecondShadowStrength;
            float _HairShadowOffset;
            float _EmissionStrength;
            float _BloomFactor;
            float _SpecularThreshold;
            float _SpecularSoftness;
            float4 _HairSpecSecondaryColor;
            float _HairSpecSecondaryStrength;
            float _HairSpecSecondaryPower;
            float _HairSpecSecondaryShift;
            float _FirstShadow;
            float _SecondShadow;
            float _ShadowSmooth;
            float4 _ShadowColor;
            float4 _RimColor;
            float _RimIntensity;
            float _RimThreshold;
            float _RimMin;
            float _RimMax;
            float _SpecularIntensity;
            float _SpecularShiness;
            float _PBRRate;
            float _Metallic;
            float _Roughness;
            float _LightColorIntensity;
            float IF_SKIN;
            float IF_RIM;
            float IF_SMOOTH_SHADOW;
            float IF_INVERT_SPECULAR;
            float IF_SPECULAR_SHADOW_INTENSITY;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 tangent : TEXCOORD2;
                float3 bitangent : TEXCOORD3;
                float3 worldPos : TEXCOORD4;
                float4 color : COLOR;
                SHADOW_COORDS(5)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = UnityObjectToWorldDir(v.tangent.xyz);
                o.bitangent = cross(o.normal, o.tangent) * v.tangent.w;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                TRANSFER_SHADOW(o);
                return o;
            }

            // Window function: soft two step shadow edge (PGR toon reconstruction).
            float sigmoid(float x, float center, float sharp)
            {
                return 1.0 / (1.0 + pow(100000.0, -3.0 * sharp * (x - center)));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv) * _Color * _AlbedoColorIntensity;
                clip(albedo.a - _Cutoff);

                float3 normal = UnpackNormal(tex2D(_BumpMap, i.uv));
                normal = normalize(float3(normal.x * _BumpScale, normal.y * _BumpScale, normal.z));
                float3 N = normalize(i.normal);
                float3 T = normalize(i.tangent);
                float3 B = normalize(i.bitangent);
                float3 worldNormal = normalize(T * normal.x + B * normal.y + N * normal.z);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);

                float4 mask = tex2D(_MaskTex, i.uv);
                // ILM.g works as the hair shadow offset in the original material set.
                float hairShadowOffset = _HairShadowOffset > 0.0 ? (mask.g - 0.5) * _HairShadowOffset : 0.0;
                float lightDirOffset = (mask.r - 0.5) * 0.35 + hairShadowOffset;

                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                float NdotL = dot(worldNormal, lightDir);
                float halfLambert = NdotL * 0.5 + 0.5;
                float sharpness = IF_SMOOTH_SHADOW > 0.5 ? 18.0 : 60.0;
                float lightMask = sigmoid(halfLambert + lightDirOffset, _FirstShadow, sharpness);

                float3 baseColor = albedo.rgb;
                float3 shadowColor = baseColor * _ShadowColor.rgb;
                float3 diffuse = lerp(shadowColor, baseColor, lightMask);

                // Two layer shadow: a soft inner band before the fully lit area.
                if (_SecondShadowStrength > 0.0)
                {
                    float secondMask = sigmoid(halfLambert + lightDirOffset, _SecondShadow, sharpness);
                    float innerBand = saturate((1.0 - lightMask) * secondMask);
                    diffuse *= lerp(1.0, _SecondShadowColor.rgb, innerBand * _SecondShadowStrength);
                }

                if (IF_SKIN > 0.5)
                {
                    float rampU = saturate(halfLambert + lightDirOffset);
                    float3 ramp = tex2D(_SkinRamp, float2(rampU, 0.5)).rgb;
                    float3 skin = lerp(diffuse, baseColor * lerp(1.0, ramp, 0.6), saturate(_SkinRate) * 0.85);
                    diffuse = lerp(diffuse, skin, saturate(_SkinIntensity));
                }

                if (_FaceHETStrength > 0.0)
                {
                    float2 frontDir = normalize(UnityObjectToWorldDir(float3(0.0, 0.0, 1.0)).xz);
                    float2 rightDir = normalize(UnityObjectToWorldDir(float3(1.0, 0.0, 0.0)).xz);
                    float2 lightXZ = normalize(lightDir.xz);
                    float angle = dot(frontDir, lightXZ) * 0.5 + 0.5;
                    float side = dot(rightDir, lightXZ);
                    float sdfLeft = tex2D(_FaceHET, i.uv).r;
                    float sdfRight = tex2D(_FaceHET, float2(1.0 - i.uv.x, i.uv.y)).r;
                    float sdf = lerp(sdfLeft, sdfRight, step(side, 0.0));
                    float faceLight = smoothstep(sdf - 0.06, sdf + 0.06, angle);
                    diffuse = lerp(diffuse, baseColor * _ShadowColor.rgb, (1.0 - faceLight) * _FaceHETStrength);
                }

                float ao = lerp(1.0, saturate(mask.g), _AOScale);
                diffuse *= ao;

                float atten = SHADOW_ATTENUATION(i);
                float3 lightColor = _LightColor0.rgb * _LightColorIntensity;
                float3 col = diffuse * lightColor * atten;
                // Small ambient term: the game keeps shadowed cloth readable instead of crushing it
                // to black, which is the most obvious difference in the side by side comparison.
                col += (baseColor * 0.6 + _AmbientColor.rgb * 0.4) * _AmbientStrength;

                // GGX specular; mask.b gates how much PBR the material uses.
                float3 H = normalize(lightDir + viewDir);
                float NdotH = saturate(dot(worldNormal, H));
                float NdotV = saturate(dot(worldNormal, viewDir));
                float roughness = max(0.08, _Roughness * (1.0 - mask.b * _PBRRate));
                float a = roughness * roughness;
                float d = (NdotH * NdotH) * (a * a - 1.0) + 1.0;
                float D = a * a / max(0.0001, d * d);
                float3 F0 = lerp(0.04, baseColor, _Metallic);
                float3 F = F0 + (1.0 - F0) * pow(1.0 - NdotV, 5.0);
                float k = (roughness + 1.0) * (roughness + 1.0) / 8.0;
                float G = (NdotV / (NdotV * (1.0 - k) + k)) * (saturate(NdotL) / (saturate(NdotL) * (1.0 - k) + k));
                float3 spec = D * F * G / max(0.001, 4.0 * NdotV * saturate(NdotL));
                float specScale = min(_SpecularIntensity, 2.5);
                spec *= specScale * lerp(1.0, ao, 0.5) * mask.b * (1.0 - _Metallic);

                // Blinn-Phong lobe blended in by the specular mask, as in the character breakdown:
                // smooth materials (cloth, face) rely on it instead of a raw GGX tail.
                float blinn = pow(saturate(NdotH), max(_SpecularShiness, 1.0)) * specScale * 0.004;
                spec = lerp(blinn.xxx * _LightColor0.rgb, spec, saturate(mask.b));
                if (IF_SPECULAR_SHADOW_INTENSITY > 0.5)
                {
                    // Keep part of the highlight inside the shadow band, as configured by the game material.
                    spec *= lerp(1.0, 0.35, 1.0 - lightMask);
                }

                if (IF_INVERT_SPECULAR > 0.5)
                {
                    spec *= saturate(1.0 - lightMask);
                }

                if (_SpecularThreshold > 0.0)
                {
                    // Stylised PBR highlight: soft threshold instead of a raw GGX tail.
                    float specLum = max(spec.r, max(spec.g, spec.b));
                    float shaped = smoothstep(_SpecularThreshold, _SpecularThreshold + _SpecularSoftness, specLum);
                    spec *= specLum > 1e-4 ? shaped / specLum : 0.0;
                }

                col += spec * lightColor;

                if (_HairSpecStrength > 0.0)
                {
                    float3 hairTangent = normalize(i.tangent);
                    float sinTH = sqrt(saturate(1.0 - pow(dot(hairTangent, H), 2.0)));
                    float hairSpec = pow(sinTH, _HairSpecPower) * _HairSpecStrength * mask.b;
                    col += _HairSpecColor.rgb * hairSpec;
                }

                if (_HairSpecSecondaryStrength > 0.0)
                {
                    float3 hairTangent = normalize(i.tangent);
                    float3 shiftedTangent = normalize(hairTangent + _HairSpecSecondaryShift * worldNormal);
                    float dotTH = dot(shiftedTangent, H);
                    float sinTH = sqrt(saturate(1.0 - dotTH * dotTH));
                    float dirAtten = smoothstep(-1.0, 0.0, dotTH);
                    float secondarySpec = pow(sinTH, _HairSpecSecondaryPower) * _HairSpecSecondaryStrength * mask.b * dirAtten;
                    col += _HairSpecSecondaryColor.rgb * secondarySpec;
                }

                if (IF_RIM > 0.5)
                {
                    float fresnel = saturate(1.0 - NdotV);
                    float rim = smoothstep(_RimThreshold, _RimThreshold + 0.25, fresnel);
                    rim *= lerp(_RimMin, _RimMax, saturate(dot(worldNormal, lightDir) * 0.5 + 0.5));
                    float distanceFade = saturate(1.0 - length(_WorldSpaceCameraPos - i.worldPos) / 12.0);
                    col += _RimColor.rgb * rim * min(_RimIntensity, 3.0) * 0.30 * distanceFade;
                }

                float4 het = tex2D(_HETTex, i.uv);
                col += het.rgb * het.a * _HETStrength;
                // Per material bloom contribution (the game stores a bloom factor per material, the
                // eye materials go up to 2.0 which is what makes the eyes glow).
                col += baseColor * _BloomFactor;

                if (_EmissionStrength > 0.0)
                {
                    // ILM.a is the emission mask in the original PGR materials.
                    col += _EmissionColor.rgb * mask.a * _EmissionStrength;
                }

                col += baseColor * 0.45;
                return fixed4(col, albedo.a);
            }
            ENDCG
        }

        // Outline pass: inverted hull, width modulated by vertex colour alpha (PGR uses it for face/hair).
        Pass
        {
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _OutlineWidth;
            float4 _OutlineColor;
            float _OutlineVertexWidth;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 normal = UnityObjectToWorldNormal(v.normal);
                float vertexScale = 1.0 + (v.color.a - 0.5) * _OutlineVertexWidth;
                float width = _OutlineWidth * max(0.15, vertexScale);
                float4 worldPos = mul(unity_ObjectToWorld, v.vertex);
                worldPos.xyz += normal * width;
                o.pos = UnityObjectToClipPos(worldPos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }
    }

    FallBack Off
}
