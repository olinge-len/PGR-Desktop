Shader "PGRDesktop/Shimmer"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _MaskTex ("Occlusion", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _PBRMask ("Surface Mask", 2D) = "black" {}
        _SkinRamp ("Surface Ramp", 2D) = "white" {}
        _CubeMap ("Reflection", Cube) = "" {}
        _MatCapTex ("MatCap", 2D) = "black" {}
        _DetailMap ("Detail Albedo", 2D) = "black" {}
        _HasClothDetail ("Use Detail Albedo", Float) = 0
        _EmissionFlowMap ("Emission Mask", 2D) = "black" {}
        _EmissionScroll ("Emission Scroll, Flow Map and Mask Weight", Vector) = (0,0.04,0,0)
        _ClothWaterSpeed ("Cloth Water Scroll", Vector) = (0,0,0,0)
        _ClothWater ("Cloth Water Strength and Threshold", Vector) = (0,0,0,0)
        _SheerFabric ("Sheer Fabric Diffuse, Transmission, Fold Contrast and Pearl", Vector) = (0,0,0,0)
        _SheerFoldMask ("Painted Sheer Fabric Highlights", Range(0,1)) = 0
        _PearlInlay ("Pearl Inlay Scatter", Range(0,1)) = 0
        [NoScaleOffset] _SheerPearlRamp ("Sheer Fabric Pearl Ramp", 2D) = "white" {}
        _EffectTex ("Water Pattern", 2D) = "white" {}
        _EffectMask ("Water Mask", 2D) = "white" {}
        _DissolutionTex ("Dissolve Mask", 2D) = "white" {}
        _CharacterDissolutionTex ("Hair Water Gradient", 2D) = "white" {}
        _CharacterDissolutionNoiseTex ("Character Dissolve Noise", 2D) = "white" {}
        _Effect_DissolutionMaskTex ("Character Effect Dissolve Mask", 2D) = "white" {}
        _CharacterEffectParams ("Character Noise, Mask, Invert and Noise UV", Vector) = (0,0,0,0)
        _FlowTex ("Flow Map", 2D) = "gray" {}
        _SecondTex ("Caustics", 2D) = "black" {}
        _VertexOffset_Tex ("Water Surface Offset", 2D) = "black" {}
        _WaterVertexMotion ("Water Offset Speed and Strength", Vector) = (0,0,0,0)
        [HDR] _WaterMainColor ("Water Main Color and Alpha", Color) = (1,1,1,1)
        [HDR] _WaterSecondColor ("Water Detail Color and Alpha", Color) = (1,1,1,1)
        [HDR] _WaterEdgeColor ("Water Dissolve Color", Color) = (1,1,1,0)
        [HDR] _WaterEdgeStartColor ("Water Dissolve Start Color", Color) = (1,1,1,0)
        [HDR] _WaterTint ("Water Effect Tint", Color) = (1,1,1,1)
        _WaterUvRotation ("Screen Texture Rotation", Vector) = (1,0,0,1)
        _WaterMaskRotation ("Water Mask Rotation", Vector) = (1,0,0,1)
        _WaterMapFlow ("Main, Detail, Mask and Dissolve Flow", Vector) = (1,1,0,2)
        _WaterDissolutionSpeed ("Water Dissolve Scroll", Vector) = (0,0,0,0)
        _WaterLight ("Effect Brightness and Dissolve", Vector) = (1,0,0,0)
        _WaterChannelGain ("Water Channel Brightness", Vector) = (1,1,1,0)
        _EmissionColor ("Flow Emission Color", Color) = (1,1,1,1)
        _EmissionAlbedoWeight ("Emission Albedo Contribution", Range(0,1)) = 1
        _BloomFactor ("Material Bloom Weight", Float) = 0
        _SparklePattern ("Sparkle Power, Brightness, Speed and Use Source Ramp UV", Vector) = (1,1,0,0)
        _SparkleLight ("Sparkle Attenuation, Ramp Weight and Speed", Vector) = (0.1,0.01,0,0)
        _ClothSparkle ("Cloth Sparkle Strength", Float) = 0
        _PbrMapParams ("PBR Mask Scales and Weight", Vector) = (0,0,0,0)
        _Color ("Color", Color) = (1,1,1,1)
        [HDR] _WaterColor ("Water Color", Color) = (0.26,0.8,1.35,1)
        _OutlineColor ("Outline Color", Color) = (0.1,0.12,0.18,1)
        _OutlineTipColor ("Vertex Tinted Outline", Color) = (0,0,0,0)
        _FabricOutline ("Fabric Vertex Outline", Float) = 0
        _OutlineColor2 ("Fabric Outline 2", Color) = (0,0,0,0)
        _OutlineColor3 ("Fabric Outline 3", Color) = (0,0,0,0)
        _OutlineColor4 ("Fabric Outline 4", Color) = (0,0,0,0)
        _OutlineColor5 ("Fabric Outline 5", Color) = (0,0,0,0)
        _OutlineWidth ("Outline Width", Float) = 0.0015
        _OutlineCoverage ("Outline Vertex Coverage", Float) = 0
        _Layer ("Layer", Float) = 0
        _Alpha ("Opacity", Float) = 1
        _Cutoff ("Alpha Cutoff", Float) = 0
        _UseAlpha ("Use Albedo Alpha", Float) = 0
        _BumpScale ("Normal Strength", Float) = 0.6
        _Metallic ("Metallic", Float) = 0
        _Roughness ("Roughness", Float) = 0.5
        _ReflectionStrength ("Reflection Strength", Float) = 0
        _MatCapStrength ("MatCap Strength", Float) = 0
        _MatCapParams ("MatCap World Y, Mask, Shadow Strength and Opacity Source", Vector) = (0,0,0,0)
        _SpecularStrength ("Specular Strength", Float) = 0
        _SurfaceRampStrength ("Surface Ramp Strength", Float) = 0
        _AuthoredShadowBands ("Authored Shadow Bands and Softness", Vector) = (0,0.51,0.51,0.01)
        _AuthoredSecondShadow ("Authored Second Shadow Color", Vector) = (1,1,1,1)
        _AuthoredReflectionTint ("Authored Reflection Tint", Vector) = (1,1,1,1)
        _AuthoredSingleRamp ("Authored Single Row Ramp Tint and Weight", Vector) = (1,1,1,0)
        _RampReadsVertexRed ("Weight Color Ramp by Vertex Red", Float) = 1
        _GarmentFinish ("Garment Fold Contrast, Satin Sheen, Metal Reflection and Fold Relief", Vector) = (0,0,0,0)
        _MetalReflectionDetail ("Metal Reflection Detail", Range(0,1)) = 0
        _AuthoredSpecular ("Authored Specular Intensity, Power and Softness", Vector) = (0,5,0.001,0)
        _AuthoredSpecularTint ("Authored Specular Color", Vector) = (1,1,1,1)
        _SourcePbr ("Source PBR, Occlusion, Cubemap Decode and Emission Bloom", Vector) = (0,1,0,0)
        _SourceRampWeight ("Surface Ramp Blend by UV Channel", Vector) = (0,0,0,0)
        _SourceRampGain ("Surface Ramp Gain by UV Channel", Vector) = (1,1,1,1)
        _SourceSpecularTint ("Surface Specular Tint", Vector) = (1,1,1,1)
        _SourceFabric ("Fabric Tint and Fold Contrast", Vector) = (1,1,1,0)
        [HideInInspector] _SourceFabricFill ("Fabric Cavity Fill", Range(0,1)) = 1
        [HideInInspector] _FabricDiffuseFill ("Fabric Diffuse Fill", Range(0,1)) = 1
        _SourceMetalBalance ("Neutral Reflection, Blue Reflection, Blue Roughness, White Diffuse", Vector) = (1,1,1,1)
        _SourceWarmMetal ("Warm Metal (Polish, Reflection, Edge and Normal Relief)", Vector) = (0,0,0,0)
        _SourceShadowChannels ("First Shadow by UV Channel", Vector) = (1,1,1,1)
        _SourceShadowBand ("Shadow Threshold, Softness, Base Tint and Use UV Channel", Vector) = (0.51,0.015,1,0)
        _SourceHairRamp ("Hair Ramp Weight, Gain, Threshold and Alpha Mask", Vector) = (0,1,0.48,0)
        _PearlResponse ("Pearlescent Trim", Float) = 0
        _ShadowColor ("Shadow Color", Color) = (0.72,0.76,0.85,1)
        _SilkTint ("Silk Tint and Strength", Color) = (1,1,1,0)
        _EmissionIntensity ("Emission Strength", Float) = 0
        _FlowIntensity ("Flow Strength", Float) = 0.05
        _FlowSpeed ("Flow Speed", Vector) = (0,0.10,0,0.30)
        _DissolutionThreshold ("Dissolve Threshold", Float) = 0
        _DissolutionSoftness ("Dissolve Softness", Float) = 0.16
        _CharacterDissolutionThreshold ("Hair Water Threshold", Float) = 0.848
        _CharacterDissolutionSoftness ("Hair Water Softness", Float) = 1
        _WaterRamp ("Water Gradient by Height", Vector) = (0.10,0.92,0,0)
        _SrcBlend ("Source Blend", Float) = 1
        _DstBlend ("Destination Blend", Float) = 0
        _SrcBlendAlpha ("Source Bloom Blend", Float) = 1
        _DstBlendAlpha ("Destination Bloom Blend", Float) = 0
        _BlendOpAlpha ("Bloom Blend Operation", Float) = 0
        _ZWrite ("Depth Write", Float) = 1
        _ColorMask ("Color Write Mask", Float) = 15
        _CullMode ("Cull", Float) = 0
        _PGRSceneLitTint ("Scene Light", Vector) = (1,1,1,1)
        _PGRSceneShadowTint ("Scene Shadow", Vector) = (1,1,1,1)
        _PGRSceneSpecular ("Scene Specular", Float) = 1
        [HideInInspector] _PGRSceneReflectionTint ("Scene Reflection Tint", Vector) = (1,1,1,1)
        [HideInInspector] [NoScaleOffset] _PGRSceneLut ("Scene Color Lookup", 2D) = "white" {}
        [HideInInspector] _PGRSceneGrade ("Scene Color Lookup Contribution", Vector) = (1,1,1,0)
        [HideInInspector] _PGRSceneAmbientGain ("Scene Material Ambient Response", Float) = 1
        [HideInInspector] _PGRSkinMidtoneFill ("Skin Fill On Mixed Atlas", Range(0,1)) = 0
        [HideInInspector] _PGRWeddingFabricDaylight ("Wedding Day Fabric Response", Float) = 0
        [HideInInspector] _DawnShading ("Dawn Oath Form and Cast Shadow", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_CullMode]
        ZWrite [_ZWrite]
        Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
        BlendOp Add, [_BlendOpAlpha]
        ColorMask [_ColorMask]

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma shader_feature_local_fragment _ PGR_DAWN_SHADOWS
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex, _BumpMap, _MatCapTex, _DetailMap, _EmissionFlowMap;
            #if defined(PGR_DAWN_SHADOWS)
                UNITY_DECLARE_TEX2D(_MaskTex);
                UNITY_DECLARE_TEX2D_NOSAMPLER(_PBRMask);
                #define SAMPLE_DAWN_MASK(uv) UNITY_SAMPLE_TEX2D(_MaskTex, uv)
                #define SAMPLE_DAWN_PBR(uv) UNITY_SAMPLE_TEX2D_SAMPLER(_PBRMask, _MaskTex, uv)
            #else
                sampler2D _MaskTex, _PBRMask;
                #define SAMPLE_DAWN_MASK(uv) tex2D(_MaskTex, uv)
                #define SAMPLE_DAWN_PBR(uv) tex2D(_PBRMask, uv)
            #endif
            UNITY_DECLARE_TEX2D(_SkinRamp);
            UNITY_DECLARE_TEX2D_NOSAMPLER(_CharacterDissolutionNoiseTex);
            UNITY_DECLARE_TEX2D_NOSAMPLER(_Effect_DissolutionMaskTex);
            float4 _CharacterDissolutionNoiseTex_ST, _Effect_DissolutionMaskTex_ST;
            half4 _CharacterEffectParams;
            UNITY_DECLARE_TEX2D_NOSAMPLER(_SheerPearlRamp);
            sampler2D _EffectTex, _EffectMask, _DissolutionTex, _CharacterDissolutionTex, _FlowTex, _SecondTex, _VertexOffset_Tex;
            sampler2D _PGRSceneLut;
            samplerCUBE _CubeMap;
            float4 _MainTex_ST, _MaskTex_ST, _BumpMap_ST, _PBRMask_ST, _DetailMap_ST, _EmissionFlowMap_ST;
            float4 _ClothWaterSpeed, _ClothWater;
            float4 _EffectTex_ST, _EffectMask_ST, _DissolutionTex_ST, _CharacterDissolutionTex_ST, _FlowTex_ST, _SecondTex_ST;
            float4 _VertexOffset_Tex_ST, _WaterVertexMotion;
            half4 _Color, _WaterColor, _OutlineColor, _OutlineTipColor, _ShadowColor, _SilkTint, _PGRSceneLitTint, _PGRSceneShadowTint;
            half4 _WaterMainColor, _WaterSecondColor, _WaterEdgeColor, _WaterEdgeStartColor, _WaterTint, _EmissionColor;
            float4 _WaterUvRotation, _WaterMaskRotation, _WaterLight, _WaterMapFlow, _WaterDissolutionSpeed;
            half4 _WaterChannelGain, _SparklePattern, _SparkleLight, _PbrMapParams;
            half4 _MatCapParams, _SourcePbr, _SourceRampWeight, _SourceRampGain, _SourceSpecularTint;
            half4 _AuthoredShadowBands, _AuthoredSecondShadow, _AuthoredReflectionTint, _AuthoredSingleRamp;
            half4 _AuthoredSpecular, _AuthoredSpecularTint;
            half4 _SheerFabric;
            half _SheerFoldMask, _PearlInlay;
            float4 _EmissionScroll;
            half4 _SourceMetalBalance;
            half4 _SourceWarmMetal;
            half4 _SourceFabric, _GarmentFinish;
            half _MetalReflectionDetail;
            half _SourceFabricFill;
            half _FabricDiffuseFill;
            half _FabricOutline;
            half4 _OutlineColor2, _OutlineColor3, _OutlineColor4, _OutlineColor5;
            half _RampReadsVertexRed;
            half4 _SourceShadowChannels, _SourceShadowBand, _SourceHairRamp;
            half4 _PGRSceneGrade;
            half _PGRSkinMidtoneFill;
            half4 _PGRSceneReflectionTint;
            half _PGRSceneAmbientGain;
            half _PGRWeddingFabricDaylight;
            half4 _DawnShading;
            float4 _FlowSpeed, _WaterRamp;
            half _Layer, _Alpha, _Cutoff, _UseAlpha, _OutlineWidth, _BumpScale, _Metallic, _Roughness;
            half _ReflectionStrength, _MatCapStrength, _EmissionIntensity, _FlowIntensity, _ClothSparkle;
            half _OutlineCoverage, _SpecularStrength, _SurfaceRampStrength, _PearlResponse, _BloomFactor, _HasClothDetail;
            half _EmissionAlbedoWeight;
            half _DissolutionThreshold, _DissolutionSoftness, _PGRSceneSpecular;
            half _CharacterDissolutionThreshold, _CharacterDissolutionSoftness;

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv3 : TEXCOORD3;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float4 uv : TEXCOORD3;
                float4 effectUv : TEXCOORD4;
                float2 waterProjection : TEXCOORD5;
                half2 surfaceChannels : TEXCOORD6;
                SHADOW_COORDS(7)
                half4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                if (_Layer > 4.5h && _Layer < 5.5h)
                {
                    half width = lerp(1.0, smoothstep(0.08, 0.75, v.color.r), _OutlineCoverage);
                    width *= lerp(1.0h, saturate(v.color.b * 2.0h), _FabricOutline);
                    v.vertex.xyz += v.normal * _OutlineWidth * width;
                }
                else if (_Layer > 0.5h && _Layer < 2.5h)
                {
                    float2 scroll = TRANSFORM_TEX(v.uv0.xy, _VertexOffset_Tex);
                    float2 offsets = _Time.y * _WaterVertexMotion.xy * _VertexOffset_Tex_ST.x;
                    half red = tex2Dlod(_VertexOffset_Tex, float4(scroll + float2(offsets.x, 0), 0, 0)).r;
                    half green = tex2Dlod(_VertexOffset_Tex, float4(scroll + float2(offsets.y, 0), 0, 0)).g;
                    v.vertex.xyz += v.normal * dot(half2(red, green), _WaterVertexMotion.zw);
                }
                o.pos = UnityObjectToClipPos(v.vertex);
                // The screen-pattern variant projects vertices relative to the renderer origin.
                o.waterProjection = (o.pos.xy - UnityObjectToClipPos(float3(0, 0, 0)).xy) / _ScreenParams.xy;
                o.waterProjection.y *= _ProjectionParams.x;
                o.surfaceChannels = v.uv1.zw;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = half4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                o.uv = float4(v.uv0.xy, v.uv1.xy);
                o.effectUv = v.uv3;
                o.color = v.color;
                TRANSFER_SHADOW(o)
                return o;
            }

            float2 RotateWaterUV(float2 uv, float4 rotation)
            {
                return float2(dot(uv, rotation.xy), dot(uv, rotation.zw));
            }

            half3 CompressHighlight(half3 color, half start, half range)
            {
                half peak = max(color.r, max(color.g, color.b));
                half excess = max(peak - start, 0.0h);
                half mapped = min(peak, start) + range * excess / (range + excess);
                return color * (mapped / max(peak, 0.0001h));
            }

            half4 SurfaceChannels(half selector)
            {
                half4 lower = step(half4(0.0h, 0.26h, 0.51h, 0.76h), selector);
                half4 upper = step(selector, half4(0.25h, 0.5h, 0.75h, 1.0h));
                return lower * upper;
            }

            half AuthoredShadow(half light01, half mask, out half second)
            {
                half correctedMask = mask < 0.5h ? mask * 1.25h - 0.12h : mask * 1.2h - 0.1h;
                half firstValue = (light01 + correctedMask) * 0.5h;
                half secondValue = (light01 + mask) * 0.5h;
                // Smooth folds that are smaller than a screen pixel while retaining the source thresholds.
                half width = max(_AuthoredShadowBands.w, fwidth(firstValue) * 0.85h) + 0.020h;
                width += 0.042h * step(0.01h, _GarmentFinish.x + _SheerFabric.x);
                second = 1.0h - smoothstep(_AuthoredShadowBands.z - width,
                    _AuthoredShadowBands.z + width, secondValue);
                return 1.0h - smoothstep(_AuthoredShadowBands.y - width, _AuthoredShadowBands.y + width, firstValue);
            }

            half3 ApplyAuthoredToon(half3 surface, half light01, half mask, half rampCoverage, half3 dark, half3 lit)
            {
                if (_AuthoredSingleRamp.a > 0.0h)
                {
                    half3 ramp = UNITY_SAMPLE_TEX2D(_SkinRamp, half2(light01, 0.5h)).rgb;
                    surface *= lerp(1.0h, ramp * _AuthoredSingleRamp.rgb, _AuthoredSingleRamp.a * rampCoverage);
                }
                half second;
                half first = AuthoredShadow(light01, mask, second);
                half3 shadow = lerp(dark, _AuthoredSecondShadow.rgb * _PGRSceneShadowTint.rgb,
                    second * (1.0h - smoothstep(0.08h, 0.15h, mask)));
                return surface * lerp(lit, shadow, first);
            }

            half3 ApplySourceSurface(half3 baseColor, half4 packed, half3 normal, half3 light,
                half3 view, half2 channels, half vertexWeight, half3 dark, half3 lit, half occlusion, half3 meshNormal)
            {
                half roughness = saturate(lerp(_Roughness, packed.r * _PbrMapParams.y, _PbrMapParams.w));
                half metal = saturate(lerp(_Metallic, packed.g * _PbrMapParams.x, _PbrMapParams.w));
                half weight = saturate(lerp(1.0h, packed.a * _PbrMapParams.z, _PbrMapParams.w));
                half ao = lerp(1.0h, packed.b, _SourcePbr.y * _PbrMapParams.w);
                half nv = saturate(dot(normal, view));
                half nl = dot(normal, light);
                half fabric = 1.0h - smoothstep(0.10h, 0.58h, metal);
                half foldContrast = fabric * _SourceFabric.w;
                half bluePigment = saturate((baseColor.b - max(baseColor.r, baseColor.g)) / max(baseColor.b, 0.04h));
                half blueMetal = smoothstep(0.12h, 0.50h, bluePigment) * smoothstep(0.10h, 0.65h, metal);
                half whitePlate = smoothstep(0.26h, 0.66h, min(baseColor.r, min(baseColor.g, baseColor.b)));
                half warmTrim = 0.0h;
                if (_SourceWarmMetal.y > 0.0h)
                {
                    // Use the original alloy mask and pigment together to exclude
                    // the skin, painted gold embroidery and blue enamel in this atlas.
                    half warm = (min(baseColor.r, baseColor.g) - baseColor.b) / max(baseColor.r, 0.075h);
                    warmTrim = smoothstep(0.075h, 0.26h, warm) *
                        smoothstep(0.32h, 0.74h, metal) * smoothstep(0.04h, 0.25h, weight);
                    roughness = lerp(roughness, max(0.15h, roughness * _SourceWarmMetal.x), warmTrim);
                    normal = normalize(normal + (normal - meshNormal) * (warmTrim * _SourceWarmMetal.w));
                    nv = saturate(dot(normal, view));
                    nl = dot(normal, light);
                }
                roughness *= lerp(1.0h, _SourceMetalBalance.z, blueMetal);
                // Keep the cube crisp on broad plates. At a bevel, filter the
                // specular lobe by the change in the normal across a pixel.
                half finish = _MetalReflectionDetail * smoothstep(0.32h, 0.78h, metal);
                if (_MetalReflectionDetail > 0.0h)
                {
                    float3 dx = ddx(normal);
                    float3 dy = ddy(normal);
                    float variance = min(0.055, 0.20 * (dot(dx, dx) + dot(dy, dy)));
                    float polishedRoughness = max(0.12, roughness * 0.91);
                    roughness = lerp(roughness, saturate(sqrt(polishedRoughness * polishedRoughness + variance)), finish);
                }
                half3 f0 = lerp(0.04h, baseColor, metal) * _SourceSpecularTint.rgb;
                // The source integrates Fresnel and roughness before sampling the material's reflection cube.
                half4 integral = roughness * half4(-1.0h, -0.0275h, -0.572h, 0.022h) +
                    half4(1.0h, 0.0425h, 1.04h, -0.04h);
                half edge = min(integral.x * integral.x, exp2(-9.28h * nv)) * integral.x + integral.y;
                half3 fresnel = f0 * (integral.z - 1.04h * edge) +
                    saturate(50.0h * f0.g) * (integral.w + 1.04h * edge);
                half mip = (1.7h - roughness * 0.7h) * roughness * 8.0h;
                half4 cube = texCUBElod(_CubeMap, half4(reflect(-view, normal), mip));
                #ifndef UNITY_COLORSPACE_GAMMA
                cube.rgb = lerp(cube.rgb, LinearToGammaSpace(cube.rgb), _SourcePbr.z);
                #endif
                half reflectionBalance = lerp(1.0h, _SourceMetalBalance.x, whitePlate);
                reflectionBalance = lerp(reflectionBalance, _SourceMetalBalance.y, blueMetal);
                reflectionBalance *= 1.0h - foldContrast * 2.0h;
                half polished = smoothstep(0.16h, 0.72h, metal) * (1.0h - roughness * 0.67h);
                reflectionBalance *= 1.0h + _GarmentFinish.z * polished;
                half3 reflected = max(0.0h, fresnel) * cube.rgb * cube.a * _AuthoredReflectionTint.rgb * _PGRSceneReflectionTint.rgb *
                    (6.0h * _ReflectionStrength * reflectionBalance);

                float normalHalf = saturate(dot(normal, normalize(light + view)));
                float alphaSquared = pow(max(roughness * roughness, 0.002), 2.0);
                float distribution = normalHalf * normalHalf * (alphaSquared - 1.0) + 1.00001;
                float peak = alphaSquared / (UNITY_PI * distribution * distribution);
                half gloss = lerp(min(3.0, peak), 3.0 * peak / (3.0 + peak), finish);
                half3 direct = fresnel * gloss * saturate(nl) * _SpecularStrength * _PGRSceneSpecular;
                half3 diffuse = baseColor * (1.0h - metal * 0.60h) * lerp(1.0h, _SourceMetalBalance.w, whitePlate);
                half3 pbrSurface = (diffuse + reflected * (1.0h + saturate(nl)) + direct) * ao;
                if (_AuthoredShadowBands.x > 0.0h)
                {
                    // The packed AO darkens indirect reflected and diffuse light, leaving direct light intact.
                    half3 indirectDiffuse = lerp(diffuse, baseColor * (0.96h * (1.0h - metal)), 0.42h);
                    pbrSurface = (indirectDiffuse + reflected) * ao + reflected * saturate(nl) + direct;
                }
                half3 surface = lerp(baseColor, pbrSurface, weight);
                half pigment = dot(baseColor, half3(0.2126h, 0.7152h, 0.0722h));
                half pigmentFill = lerp(1.0h, _SourceFabricFill, fabric);
                surface += sqrt(saturate(baseColor)) * 0.14h * pigmentFill * (1.0h - smoothstep(0.025h, 0.23h, pigment));

                half rampU = nl * 0.5h + 0.5h;
                half4 band = SurfaceChannels(channels.x);
                half3 ramp = UNITY_SAMPLE_TEX2D(_SkinRamp, half2(rampU, dot(band, half4(0.125h, 0.375h, 0.625h, 0.875h)))).rgb;
                half rampCoverage = lerp(1.0h, vertexWeight, _RampReadsVertexRed);
                surface *= lerp(1.0h, ramp * dot(band, _SourceRampGain), dot(band, _SourceRampWeight) * rampCoverage);
                half shading = smoothstep(0.26h, 0.76h, rampU + (occlusion - 0.35h) * 0.45h);
                if (_SourceShadowBand.w > 0.0h)
                {
                    half4 shadowBand = SurfaceChannels(channels.y);
                    half4 shadowOffset = _SourceShadowChannels - _SourceShadowBand.z;
                    half tint = _SourceShadowBand.z + dot(shadowBand, shadowOffset);
                    dark *= lerp(1.0h, tint / max(_SourceShadowBand.z, 0.01h), 0.65h);
                    half facing = (nl + occlusion * 1.25h - 0.12h) * 0.5h;
                    half width = max(0.065h, _SourceShadowBand.y);
                    half directional = smoothstep(_SourceShadowBand.x - width, _SourceShadowBand.x + width, facing);
                    shading = lerp(shading, directional, 0.48h);
                    // Preserve the shaded turns of the white plates without dimming the blue inlays.
                    surface *= lerp(1.0h, lerp(0.79h, 1.01h, directional), whitePlate * weight);
                }
                // Concentrate the dye correction on dark and colored cloth, fading it out on the white pleats.
                half dyeCoverage = fabric * (1.0h - smoothstep(0.18h, 0.58h, pigment));
                surface *= lerp(1.0h, _SourceFabric.rgb, dyeCoverage);
                half folds = smoothstep(0.20h, 0.86h, rampU + (occlusion - 0.35h) * 0.35h);
                surface *= 1.0h + foldContrast * (folds * 1.40h - 0.62h);
                half3 shaded = surface * lerp(dark, lit, shading);
                if (_AuthoredShadowBands.x > 0.0h)
                    shaded = lerp(shaded, ApplyAuthoredToon(surface, rampU, occlusion, rampCoverage, dark, lit), 0.74h);
                if (_SourceFabricFill < 0.99h)
                {
                    // Keep fold shaping on the dark dyed panels, not the polished trim.
                    half cloth = fabric * (1.0h - smoothstep(0.25h, 0.62h, pigment));
                    half cavity = (1.0h - folds) * (1.0h - folds);
                    shaded *= 1.0h - cloth * (1.0h - _SourceFabricFill) * (0.12h + 0.23h * cavity);
                }
                if (_GarmentFinish.x > 0.0h)
                {
                    // The rough cloth and smooth inlays share an atlas. Follow the material mask
                    // and the baked fold normals so the soft sheen stays on the fabric.
                    half textile = fabric * weight;
                    half3 softLight = normalize(light + view * 0.25h);
                    half foldLight = dot(normal, softLight);
                    half rise = smoothstep(-0.34h, 0.84h, foldLight + (occlusion - 0.34h) * 0.60h);
                    half shadow = (1.0h - rise) * (1.0h - rise * 0.30h);
                    half embossed = clamp(foldLight - dot(meshNormal, softLight), -0.46h, 0.38h);
                    // Keep concave folds legible even in front light; don't turn raised white fabric
                    // into shiny trim. Both the cavity and relief come from this atlas, not screen edges.
                    half cavity = 1.0h - smoothstep(0.08h, 0.34h, occlusion);
                    shadow = saturate(shadow * 0.88h + cavity * 0.39h);
                    embossed *= lerp(1.0h, 0.58h, smoothstep(-0.05h, 0.13h, embossed));
                    shaded *= 1.0h + textile * (embossed * _GarmentFinish.w * 0.64h - _GarmentFinish.x * shadow * 0.80h);

                    half grazing = 1.0h - nv;
                    half sheen = pow(normalHalf, lerp(17.0h, 5.0h, roughness));
                    sheen *= (0.24h + grazing * 0.76h) * rise;
                    sheen += grazing * grazing * rise * 0.32h;
                    half3 scatter = lerp(sqrt(saturate(baseColor)), half3(0.79h, 0.86h, 0.96h), whitePlate * 0.52h);
                    shaded += scatter * lit * (textile * sheen * _GarmentFinish.y * _PGRSceneSpecular);
                }
                if (warmTrim > 0.0h)
                {
                    // The extra reflection stays on the alloy and uses the source
                    // studio cube. A narrower direct glint follows motion and the scene key.
                    half3 alloy = lerp(half3(0.87h, 0.61h, 0.29h), half3(1.0h, 0.89h, 0.64h),
                        smoothstep(0.20h, 0.78h, baseColor.g));
                    half3 environment = cube.rgb * cube.a * _AuthoredReflectionTint.rgb * _PGRSceneReflectionTint.rgb;
                    half grazing = pow(1.0h - nv, 2.0h);
                    half glint = pow(normalHalf, lerp(62.0h, 20.0h, roughness)) * saturate(nl);
                    shaded *= 1.0h - warmTrim * (0.13h + 0.11h * (1.0h - ao));
                    shaded += warmTrim * alloy * (environment * _SourceWarmMetal.y * (0.56h + grazing * 0.74h) +
                        (glint + grazing * 0.09h) * _SourceWarmMetal.z * _PGRSceneSpecular);
                }
                return shaded;
            }

            half3 ApplyLobbyGrade(half3 color)
            {
                if (_PGRSceneGrade.a <= 0.0h)
                    return color;
                // Beauty5 stores 32 blue slices in display color space.
                float3 display = saturate(color);
                #ifndef UNITY_COLORSPACE_GAMMA
                display = LinearToGammaSpace(display);
                #endif
                float blue = display.b * 31.0;
                float2 uv = (display.rg * 31.0 + 0.5) / float2(1024.0, 32.0);
                uv.x += floor(blue) / 32.0;
                // Adjacent blue slices have discontinuous UVs. Sample the LUT at its
                // original resolution so derivatives cannot blend unrelated slices.
                half3 low = tex2Dlod(_PGRSceneLut, float4(uv, 0, 0)).rgb;
                half3 high = tex2Dlod(_PGRSceneLut, float4(uv + float2(1.0 / 32.0, 0), 0, 0)).rgb;
                display = lerp(display, lerp(low, high, frac(blue)), _PGRSceneGrade.a);
                #ifndef UNITY_COLORSPACE_GAMMA
                display = GammaToLinearSpace(display);
                #endif
                return display + max(color - 1.0h, 0.0h);
            }

            half4 frag(Varyings i, float facing : VFACE) : SV_Target
            {
                float2 uv = i.uv.xy;
                float2 albedoUV = TRANSFORM_TEX(uv, _MainTex);
                half4 albedo = tex2D(_MainTex, albedoUV);
                UNITY_BRANCH
                if (_GarmentFinish.x > 0.0h)
                {
                    // Let thin dark stitches pick up the surrounding yarn color. The coarser
                    // mip converges to the original sample in close-ups. Keep cutout alpha intact.
                    half3 yarn = tex2Dbias(_MainTex, float4(albedoUV, 0.0, 1.15)).rgb;
                    half3 bounce = max(yarn - albedo.rgb, 0.0h);
                    // Keep the thin cutout lace legible against the bright skirt underneath.
                    half scatter = lerp(0.30h, 0.15h, _UseAlpha);
                    albedo.rgb += bounce * (scatter * smoothstep(0.1h, 0.65h, min(yarn.r, min(yarn.g, yarn.b))));
                }
                half opacity = lerp(1.0h, albedo.a, _UseAlpha) * _Alpha;
                half3 normal = normalize(i.normal) * (facing < 0 ? -1 : 1);
                half3 view = normalize(_WorldSpaceCameraPos.xyz - i.world);
                half rim = pow(1.0h - saturate(abs(dot(normal, view))), 2.5h);

                if (_Layer > 5.5h)
                {
                    float2 flowUV = TRANSFORM_TEX(uv, _FlowTex);
                    float2 flow = (tex2D(_FlowTex, flowUV + _FlowSpeed.xy * _Time.x).rg * 2.0h - 1.0h) * _FlowIntensity;
                    half mask = tex2D(_EffectMask, TRANSFORM_TEX(i.effectUv.xy, _EffectMask)).r;
                    float2 dissolveUV = TRANSFORM_TEX(uv, _DissolutionTex) + flow;
                    dissolveUV += _Time.x * _WaterDissolutionSpeed.xy;
                    half noise = tex2D(_DissolutionTex, dissolveUV).r;
                    noise = lerp(noise, 1.0h - noise, _CharacterEffectParams.z);
                    half dissolve = 1.0h - smoothstep(_DissolutionThreshold - _DissolutionSoftness,
                        _DissolutionThreshold, noise);
                    half dissolveMask = UNITY_SAMPLE_TEX2D_SAMPLER(_Effect_DissolutionMaskTex, _SkinRamp,
                        TRANSFORM_TEX(uv, _Effect_DissolutionMaskTex)).r;
                    dissolve *= lerp(1.0h, dissolveMask, _CharacterEffectParams.y);
                    half paint = tex2D(_CharacterDissolutionTex, TRANSFORM_TEX(i.effectUv.xy, _CharacterDissolutionTex)).r;
                    float2 noiseUV = lerp(i.effectUv.xy, dissolveUV, _CharacterEffectParams.w);
                    half paintNoise = UNITY_SAMPLE_TEX2D_SAMPLER(_CharacterDissolutionNoiseTex, _SkinRamp,
                        TRANSFORM_TEX(noiseUV, _CharacterDissolutionNoiseTex)).r;
                    paint *= lerp(1.0h, paintNoise, _CharacterEffectParams.x);
                    half edge = smoothstep(_CharacterDissolutionThreshold - _CharacterDissolutionSoftness,
                        _CharacterDissolutionThreshold, paint);
                    half4 pattern = tex2D(_SecondTex, TRANSFORM_TEX(uv, _SecondTex) + flow);
                    half coverage = saturate(mask * dissolve * edge * _Alpha * i.color.a);
                    clip(coverage - 0.004h);
                    half3 glow = (pattern.rgb * _WaterTint.rgb * _WaterLight.x +
                        _WaterEdgeColor.rgb * _WaterEdgeColor.a * _WaterLight.y) * 0.10h;
                    half dissolveEdge = 1.0h - abs(dissolve * 2.0h - 1.0h);
                    glow += _WaterEdgeStartColor.rgb * dissolveEdge * 0.55h;
                    glow = lerp(dot(glow, half3(0.2126h, 0.7152h, 0.0722h)).xxx, glow, 0.45h);
                    return half4(CompressHighlight(ApplyLobbyGrade(glow), 0.65h, 0.8h), coverage);
                }

                if (_Layer > 4.5h && _Layer < 5.5h)
                {
                    half coverage = lerp(1.0h, smoothstep(0.10h, 0.76h, i.color.r), _OutlineCoverage);
                    clip(coverage - 0.02h);
                    half3 outline = lerp(_OutlineColor.rgb, _OutlineTipColor.rgb, i.color.g * _OutlineTipColor.a);
                    if (_FabricOutline > 0.5h)
                    {
                        clip(albedo.a - _Cutoff);
                        coverage *= 0.72h;
                        // Dawn's five green-channel clusters are near 3, 125, 153, 204 and 242.
                        half selector = i.color.g;
                        outline = lerp(outline, _OutlineColor2.rgb, smoothstep(0.02h, 0.49h, selector));
                        outline = lerp(outline, _OutlineColor3.rgb, smoothstep(0.50h, 0.60h, selector));
                        outline = lerp(outline, _OutlineColor4.rgb, smoothstep(0.61h, 0.80h, selector));
                        outline = lerp(outline, _OutlineColor5.rgb, smoothstep(0.81h, 0.95h, selector));
                    }
                    return half4(outline, _OutlineColor.a * coverage);
                }

                if (_Layer > 3.5h)
                {
                    // Encode the source mask above opaque alpha in the shared HDR target.
                    return half4(0, 0, 0, 1.0h + _BloomFactor * 5.0h);
                }

                if (_Layer > 2.5h)
                {
                    float drift = _Time.x * _SparklePattern.z;
                    float2 patternUV = TRANSFORM_TEX(uv, _MainTex);
                    half first = tex2D(_MainTex, patternUV + float2(0, drift)).r;
                    half second = tex2D(_MainTex, patternUV * 1.4 + float2(drift, 0)).r;
                    half speck = pow(first * second * _SparklePattern.y, _SparklePattern.x);
                    half3 key = normalize(_WorldSpaceLightPos0.xyz);
                    half attenuation = lerp(_SparkleLight.x, 1.0h,
                        smoothstep(-_SparkleLight.y, _SparkleLight.y, dot(normal, key)));
                    half mask = SAMPLE_DAWN_MASK(TRANSFORM_TEX(uv, _MaskTex)).r;
                    half sparkleAlpha = saturate(speck * _Color.a) * attenuation * mask;
                    if (_SparklePattern.w > 0.0h)
                    {
                        // Sparkle color follows the tiled pattern UV and the source time scroll.
                        float rampU = patternUV.x * patternUV.y + _Time.x * _SparkleLight.w;
                        half3 ramp = UNITY_SAMPLE_TEX2D(_SkinRamp, float2(rampU, 0.5h)).rgb;
                        half3 sparkleColor = lerp(1.0h, ramp, step(0.01h, _SparkleLight.z)) * _Color.rgb;
                        float brightness = speck * _EmissionIntensity * attenuation;
                        half3 reflection = sparkleColor * (brightness / (1.0 + brightness * 0.67));
                        half coverage = sparkleAlpha * smoothstep(0.08h, 0.19h, sparkleAlpha);
                        // Subpixel flecks on the two sleeve layers otherwise compete with the broad pearl sheen.
                        float footprint = max(length(ddx(patternUV)), length(ddy(patternUV)));
                        coverage *= lerp(0.78h, 0.28h, smoothstep(0.008, 0.065, footprint));
                        return half4(reflection, coverage * (_SparkleLight.z > 0.0h ? 0.62h : 0.31h));
                    }
                    if (_ClothSparkle > 0.0h)
                    {
                        // Fade through the threshold and keep individual flecks below the scene bloom threshold.
                        sparkleAlpha *= smoothstep(0.06h, 0.27h, sparkleAlpha) * _ClothSparkle;
                        half strength = (1.0h - exp2(-speck)) * attenuation;
                        half3 color = lerp(half3(0.44h, 0.49h, 0.66h), half3(0.71h, 0.75h, 0.92h), strength);
                        if (_SparkleLight.z > 0.0h)
                        {
                            half palette = saturate(abs(dot(normal, view)) * 0.76h + mask * 0.18h +
                                sin(_Time.y * _SparkleLight.w) * 0.06h);
                            half3 pearlColor = UNITY_SAMPLE_TEX2D(_SkinRamp, half2(palette, 0.5h)).rgb;
                            color = lerp(color, pearlColor * _Color.rgb, _SparkleLight.z);
                        }
                        return half4(color, sparkleAlpha);
                    }
                    clip(sparkleAlpha - 0.10h);
                    return half4(min(30.0h, speck * _Color.rgb * _EmissionIntensity * attenuation), sparkleAlpha);
                }

                if (_Layer > 0.5h)
                {
                    // The ponytail's second UV follows the length of each strand in every pose.
                    bool overlay = _Layer > 1.5h;
                    bool hem = _WaterRamp.z > 0.5;
                    float2 flowUV = TRANSFORM_TEX(uv, _FlowTex);
                    float2 flow = (tex2D(_FlowTex, flowUV + _FlowSpeed.xy * _Time.y).rg +
                                   tex2D(_FlowTex, flowUV + _FlowSpeed.zw * _Time.y).rg - 1.0) * _FlowIntensity;
                    float2 patternUV = overlay ? i.waterProjection : uv;
                    float2 mainUV = RotateWaterUV(TRANSFORM_TEX(patternUV, _EffectTex) + flow * _WaterMapFlow.x, _WaterUvRotation);
                    if (!overlay)
                        mainUV.y += frac(_Time.y * 0.055);
                    half4 pattern = tex2D(_EffectTex, mainUV);
                    float2 causticUV = TRANSFORM_TEX(uv, _SecondTex);
                    float2 refracted = causticUV + flow * _WaterMapFlow.y;
                    // The strand atlas runs towards lower V at the tips. Scroll both layers towards them at different speeds.
                    if (!hem)
                        refracted += float2(flow.x * 1.5, frac(_Time.y * (overlay ? 0.18 : 0.27)));
                    half4 detail = tex2D(_SecondTex, refracted);
                    float2 localMaskUV = overlay ? i.uv.zw : i.effectUv.xy;
                    float2 maskUV = RotateWaterUV(TRANSFORM_TEX(localMaskUV, _EffectMask), _WaterMaskRotation);
                    half mask = tex2D(_EffectMask, maskUV + flow * _WaterMapFlow.z).r;
                    float2 dissolveUV = TRANSFORM_TEX(uv, _DissolutionTex) + flow * _WaterMapFlow.w;
                    dissolveUV += _Time.x * _WaterDissolutionSpeed.xy;
                    half noise = tex2D(_DissolutionTex, dissolveUV).r;
                    half threshold = _DissolutionThreshold * (1.0h + _DissolutionSoftness);
                    half dissolve = smoothstep(threshold - _DissolutionSoftness, threshold, noise);
                    half tip = 1.0h - smoothstep(_WaterRamp.x, _WaterRamp.y, hem ? i.world.y : i.uv.w);
                    half4 main = pattern * _WaterMainColor;
                    half4 second = detail * _WaterSecondColor;
                    if (overlay)
                    {
                        half edgeThreshold = (_DissolutionThreshold - _WaterLight.y) /
                            (1.0h - _WaterLight.y) * (1.0h + _DissolutionSoftness);
                        half edge = smoothstep(edgeThreshold - _DissolutionSoftness, edgeThreshold, noise);
                        half4 water = lerp(main, second, second.a) * _WaterTint;
                        half3 baseWater = water.rgb * _WaterLight.x;
                        half3 edgeColor = lerp(lerp(baseWater, _WaterEdgeStartColor.rgb, _WaterEdgeStartColor.a),
                            lerp(baseWater, _WaterEdgeColor.rgb, _WaterEdgeColor.a), edge);
                        half3 waterColor = lerp(baseWater, edgeColor * _WaterLight.x * _WaterLight.z, edge);
                        opacity = water.a * (1.0h - dissolve) * mask * tip;
                        waterColor = ApplyLobbyGrade(waterColor * _WaterChannelGain.rgb);
                        if (hem)
                            waterColor = CompressHighlight(waterColor, 0.51h, 0.40h);
                        else
                        {
                            // Let the opaque caustics show through between the surface ripples.
                            half surfaceRipple = smoothstep(0.24h, 0.78h, detail.a);
                            opacity *= lerp(0.69h, 1.0h, surfaceRipple);
                        }
                        return half4(waterColor, saturate(opacity * _Alpha * 1.871h));
                    }
                    half paint = tex2D(_CharacterDissolutionTex, TRANSFORM_TEX(i.effectUv.xy, _CharacterDissolutionTex)).r;
                    half paintThreshold = _CharacterDissolutionThreshold * (1.0h + _CharacterDissolutionSoftness);
                    half authoredTip = smoothstep(paintThreshold - _CharacterDissolutionSoftness, paintThreshold, paint);
                    half strand = SAMPLE_DAWN_MASK(TRANSFORM_TEX(uv, _MaskTex)).g;
                    half3 hair = albedo.rgb * _Color.rgb * _PGRSceneLitTint.rgb;
                    hair *= 0.72h + 0.22h * strand + 0.19h * abs(dot(normal, normalize(_WorldSpaceLightPos0.xyz)));
                    hair += half3(0.037h, 0.060h, 0.102h) * strand * rim;
                    half4 water = lerp(main, second, second.a) * _WaterTint;
                    half strength = saturate(mask * water.a * 1.871h * (1.0h - dissolve)) * tip;
                    half3 illuminated = lerp(water.rgb, _WaterEdgeColor.rgb, dissolve * _WaterEdgeColor.a) *
                        _WaterLight.x * _WaterChannelGain.rgb;
                    half3 shadedHair = lerp(hair, illuminated, strength * (0.64h + 0.36h * authoredTip));
                    half filament = smoothstep(0.23h, 0.75h, detail.a);
                    float2 fineUV = causticUV * float2(1.58, 1.43) + flow * 2.7 + float2(0.14, frac(_Time.y * 0.38));
                    half fineFilament = smoothstep(0.27h, 0.77h, tex2D(_SecondTex, fineUV).a);
                    half spread = max(filament, fineFilament * 0.67h);
                    half strands = lerp(0.56h, 1.18h, smoothstep(0.28h, 0.93h, strand));
                    half transmission = tip * (0.48h + mask * 0.52h) * strands;
                    shadedHair += _WaterColor.rgb * transmission * (0.34h + 0.51h * spread);
                    // Lift the broad body of each tip between the moving caustic streaks.
                    half tipBody = smoothstep(0.31h, 0.98h, tip) * lerp(0.47h, 1.0h, strand);
                    shadedHair += half3(0.060h, 0.23h, 0.28h) * tipBody;
                    half crest = (smoothstep(0.25h, 0.94h, filament) + 0.44h * fineFilament) * tip * tip;
                    shadedHair += half3(0.45h, 0.80h, 0.87h) * crest;
                    half bloom = tip * lerp(0.43h, 2.0h, max(tipBody * 0.80h, spread * tip));
                    return half4(CompressHighlight(ApplyLobbyGrade(shadedHair), 0.86h, 0.82h), 1.0h + bloom);
                }

                clip(albedo.a * _UseAlpha + (1.0h - _UseAlpha) - max(_Cutoff, 0.004h));
                half3 tangent = normalize(i.tangent.xyz);
                half3 surfaceNormal = _SheerFabric.x > 0.0h ? normalize(i.normal) : normal;
                half3 bitangent = cross(surfaceNormal, tangent) * i.tangent.w;
                half3 mapped = UnpackNormal(tex2D(_BumpMap, TRANSFORM_TEX(uv, _BumpMap)));
                half3 detailNormal = normalize(surfaceNormal + (tangent * mapped.x + bitangent * mapped.y) * _BumpScale);
                if (_SourcePbr.x > 0.0h || _AuthoredShadowBands.x > 0.0h)
                {
                    half2 scaledNormal = mapped.xy * _BumpScale;
                    half z = sqrt(saturate(1.0h - dot(scaledNormal, scaledNormal)));
                    detailNormal = normalize(tangent * scaledNormal.x + bitangent * scaledNormal.y + surfaceNormal * z);
                }
                half3 light = normalize(_WorldSpaceLightPos0.xyz);
                half lightness = smoothstep(-0.35h, 0.65h, dot(normalize(light + view * 0.33h), normal));
                half4 ao = SAMPLE_DAWN_MASK(TRANSFORM_TEX(uv, _MaskTex));
                half4 pbr = SAMPLE_DAWN_PBR(TRANSFORM_TEX(uv, _PBRMask));
                half3 dark = _ShadowColor.rgb * _PGRSceneShadowTint.rgb;
                half3 lit = _PGRSceneLitTint.rgb * lerp(0.87h, 1.00h, saturate(_LightColor0.rgb));
                half4 clothDetail = tex2D(_DetailMap, TRANSFORM_TEX(i.uv.zw, _DetailMap));
                half3 albedoColor = lerp(albedo.rgb, clothDetail.rgb, clothDetail.a * _HasClothDetail) * _Color.rgb;
                half3 baseColor = albedoColor;
                half value = max(baseColor.r, max(baseColor.g, baseColor.b));
                half minimum = min(baseColor.r, min(baseColor.g, baseColor.b));
                half chroma = value - minimum;
                half pearl = _PearlResponse * smoothstep(0.36h, 0.70h, minimum) *
                    (1.0h - smoothstep(0.10h, 0.38h, chroma));
                half silk = _SilkTint.a * (1.0h - smoothstep(0.09h, 0.30h, chroma));
                silk *= 1.0h - pearl;
                baseColor *= lerp(1.0h, _SilkTint.rgb, silk);
                half rampY = (floor(saturate(i.color.b) * 3.99h) + 0.5h) * 0.25h;
                half3 ramp = UNITY_SAMPLE_TEX2D(_SkinRamp, half2(lerp(0.35h, 0.98h, lightness), rampY)).rgb;
                half3 result = baseColor * lerp(dark, lit, lightness) * lerp(1.0h, ramp, _SurfaceRampStrength * (1 - pearl));
                result *= 0.83h + 0.17h * max(ao.g, value);
                half metal = saturate(lerp(_Metallic, pbr.g * _PbrMapParams.x, _PbrMapParams.w));
                half roughness = saturate(lerp(_Roughness, pbr.r * _PbrMapParams.y, _PbrMapParams.w));
                half surfaceWeight = lerp(1.0h, pbr.a * _PbrMapParams.z, _PbrMapParams.w);
                result *= lerp(1.0h, lerp(0.74h, 1.0h, pbr.b), surfaceWeight * _PbrMapParams.w);
                half highlight = pow(saturate(dot(detailNormal, normalize(light + view))), lerp(85.0h, 14.0h, roughness));
                half3 specColor = lerp(half3(0.67h, 0.77h, 0.92h), saturate(baseColor * 1.8h), metal * 0.78h);
                result += specColor * (0.036h + metal * 0.24h) * surfaceWeight * highlight *
                    _SpecularStrength * _PGRSceneSpecular;
                if (_ReflectionStrength > 0.0h)
                {
                    half mip = (1.7h - roughness * 0.7h) * roughness * 8.0h;
                    half4 sample = texCUBElod(_CubeMap, half4(reflect(-view, detailNormal), mip));
                    result += sample.rgb * sample.a * specColor * _PGRSceneReflectionTint.rgb * (0.10h + rim * 0.32h + metal * 0.75h) *
                        surfaceWeight * _ReflectionStrength;
                }
                if (_SourcePbr.x > 0.0h)
                {
                    half3 authored = ApplySourceSurface(albedoColor, pbr, detailNormal, light, view,
                        i.surfaceChannels, i.color.r, dark, lit, ao.g, surfaceNormal);
                    result = lerp(result, authored, _SourcePbr.x);
                }
                if (_AuthoredShadowBands.x > 0.0h)
                {
                    if (_SourcePbr.x == 0.0h)
                        result = ApplyAuthoredToon(albedoColor, dot(detailNormal, light) * 0.5h + 0.5h, ao.g,
                            lerp(1.0h, i.color.r, _RampReadsVertexRed), dark, lit);
                    half specularBand = ao.r + pow(saturate(dot(detailNormal, normalize(light + view))), _AuthoredSpecular.y);
                    half softness = max(_AuthoredSpecular.z, fwidth(specularBand)) + 0.03h;
                    half shape = smoothstep(1.0h, 1.0h + softness, specularBand);
                    result += albedoColor * _AuthoredSpecularTint.rgb * ao.b * shape *
                        (_AuthoredSpecular.x * _PGRSceneSpecular * 0.24h);
                }
                if (_SourceHairRamp.x > 0.0h)
                {
                    half shadowMask = lerp(ao.g, albedo.a, _SourceHairRamp.w);
                    half strandLight = dot(normal, light) * 0.5h + 0.5h + (shadowMask - 0.35h) * 0.55h;
                    half3 hairRamp = UNITY_SAMPLE_TEX2D(_SkinRamp, half2(saturate(strandLight), 0.5h)).rgb;
                    half strandShade = smoothstep(_SourceHairRamp.z - 0.12h, _SourceHairRamp.z + 0.12h, strandLight);
                    result = albedoColor * lerp(dark, lit, strandShade) *
                        lerp(1.0h, hairRamp * _SourceHairRamp.y, _SourceHairRamp.x);
                }
                half3 viewNormal = mul((half3x3)UNITY_MATRIX_V, detailNormal);
                viewNormal.y = lerp(viewNormal.y, detailNormal.y, _MatCapParams.x);
                half matCapMask = lerp(1.0h, ao.r, _MatCapParams.y);
                half matCapShadow = lerp(1.0h - _MatCapParams.z, 1.0h, lightness);
                half4 matCap = tex2D(_MatCapTex, normalize(viewNormal).xy * 0.5h + 0.5h);
                if (_AuthoredShadowBands.x > 0.0h && _MatCapParams.z > 0.0h)
                {
                    half second;
                    half first = AuthoredShadow(dot(detailNormal, light) * 0.5h + 0.5h, ao.g, second);
                    matCapShadow = 1.0h - first * _MatCapParams.z;
                }
                result += matCap.rgb * matCapMask * matCapShadow * _MatCapStrength;
                if (_PearlInlay > 0.0h)
                {
                    // The red inlay shares its atlas with the bodice. Scatter some of the
                    // facet light into the cooler channels only inside the MatCap mask.
                    half inlay = matCapMask * smoothstep(0.05h, 0.24h, albedo.r - max(albedo.g, albedo.b));
                    half3 reflected = result.r * half3(0.89h, 0.76h, 0.74h);
                    result = lerp(result, reflected, inlay * _PearlInlay);
                }
                opacity = lerp(opacity, matCap.a, _MatCapParams.w);
                half pearlGloss = pow(saturate(dot(detailNormal, normalize(light + view))), 37.0h);
                half3 pearlColor = half3(0.93h, 0.95h, 1.0h) * (0.59h + lightness * 0.21h + pearlGloss * 0.28h);
                result = lerp(result, pearlColor, pearl);
                half fabricSheen = rim * silk * opacity;
                if (_HasClothDetail > 0.5h)
                {
                    half foldFacing = saturate(abs(dot(detailNormal, view)));
                    fabricSheen *= 0.70h + (1.0h - foldFacing) * 0.30h;
                    result += half3(0.024h, 0.040h, 0.064h) * silk * (1.0h - lightness);
                }
                result += half3(0.115h, 0.14h, 0.27h) * fabricSheen;
                if (_SheerFabric.x > 0.0h)
                {
                    // Use the opacity atlas to keep extra sheen away from the densely woven trim.
                    half fabric = 1.0h - smoothstep(0.67h, 0.94h, albedo.a);
                    half3 foldNormal = normalize(lerp(surfaceNormal, detailNormal, 0.86h));
                    half second;
                    half first = AuthoredShadow(dot(foldNormal, light) * 0.5h + 0.5h, ao.g, second);
                    half painted = smoothstep(0.04h, 0.72h, tex2D(_DetailMap, TRANSFORM_TEX(uv, _DetailMap)).r);
                    half fold = saturate((1.0h - first) * 0.71h + painted * _SheerFoldMask * 0.48h);
                    result *= lerp(1.0h, lerp(1.0h - _SheerFabric.z, 1.10h, fold), fabric * _SheerFabric.x);

                    half3 foldView = mul((half3x3)UNITY_MATRIX_V, foldNormal);
                    half normalFacing = saturate(abs(dot(foldNormal, view)));
                    half grazing = 1.0h - smoothstep(0.08h, 0.68h, normalFacing);
                    half backLight = saturate(0.46h - dot(foldNormal, light) * 0.54h);
                    half crease = painted * _SheerFoldMask * lerp(0.52h, 1.0h, fold);
                    half edge = grazing * (0.40h + rim * 0.60h);
                    half sheen = dot(half3(backLight, crease, edge), half3(_SheerFabric.y, 0.43h, 0.64h));

                    // Tilt the cyan-to-pink palette with the fold normal. Keep the reflected color separate
                    // from the source opacity so the background still shows through colored highlights.
                    half palette = saturate(0.50h + foldView.x * 0.37h + foldView.y * 0.19h + mapped.x * 0.62h);
                    half3 pearlRamp = UNITY_SAMPLE_TEX2D_SAMPLER(_SheerPearlRamp, _SkinRamp, half2(palette, 0.5h)).rgb;
                    half peak = max(pearlRamp.r, max(pearlRamp.g, pearlRamp.b));
                    half3 pearlTint = pearlRamp / max(peak, 0.10h);
                    // Frontal folds reflect diffuse skylight, grazing folds retain the colored rim.
                    half neutral = dot(pearlTint, half3(0.25h, 0.60h, 0.15h));
                    pearlTint = lerp(neutral.xxx, pearlTint, 0.44h + 0.38h * grazing);
                    half iridescence = fabric * _SheerFabric.w * saturate(edge * 0.80h + crease * 0.58h);
                    result *= lerp(1.0h, 0.72h + pearlTint * 0.28h, iridescence);
                    half3 reflection = lerp(albedoColor, pearlTint, _SheerFabric.w);
                    half3 reflectedLight = reflection * fabric * sheen * lerp(0.82h, 1.0h, _PGRSceneSpecular);
                    reflectedLight += pearlTint * iridescence * (0.26h + 0.24h * normalFacing);
                    result += reflectedLight / (1.0h + 0.52h * reflectedLight);
                }
                float2 emissionUV = TRANSFORM_TEX(uv, _EmissionFlowMap) + frac(_Time.y * _EmissionScroll.xy);
                half emitMask = _SourcePbr.x > 0.0h && _EmissionScroll.z == 0.0 ? ao.a : tex2D(_EmissionFlowMap, emissionUV).r;
                emitMask *= lerp(1.0h, ao.a, _EmissionScroll.w);
                half3 emission = lerp(1.0h, albedoColor, _EmissionAlbedoWeight) *
                    _EmissionColor.rgb * _EmissionIntensity * emitMask * albedo.a;
                // Ambient response belongs to the surface, not the emissive
                // trim or alpha. Keep the fabric's authored fold contrast.
                result *= _PGRSceneAmbientGain;
                result += emission / (1.0h + max(emission.r, max(emission.g, emission.b)) * 0.46h);
                UNITY_BRANCH
                if (_ClothWater.x > 0.0)
                {
                    // Two travelling ripples follow the source UVs. Let folds catch the
                    // reflected color without driving opacity or lighting whole panels.
                    float2 waterUV = TRANSFORM_TEX(uv, _EmissionFlowMap);
                    half a = tex2D(_EmissionFlowMap, waterUV + frac(_Time.y * _ClothWaterSpeed.xy)).r;
                    half b = tex2D(_EmissionFlowMap, waterUV + frac(_Time.y * _ClothWaterSpeed.zw)).r;
                    half2 ripples = smoothstep(_ClothWater.y + 0.03, _ClothWater.y + 0.50, half2(a,b));
                    half ripple = ripples.x * 0.72h + ripples.y * 0.28h;
                    half grazing = 1.0h - saturate(abs(dot(detailNormal, view)));
                    half foldedLight = saturate(0.47h + dot(detailNormal, light) * 0.35h + 0.34h * grazing);
                    half3 tint = lerp(half3(0.21h, 0.43h, 0.71h), half3(0.49h, 0.48h, 0.75h),
                        saturate(grazing * 0.48h + ripples.y * 0.32h));
                    result += tint * (ripple * foldedLight * _ClothWater.x) *
                        lerp(0.35h, 1.0h, _PGRSceneSpecular) * _PGRSceneAmbientGain;
                }
                if (_GarmentFinish.x + _SheerFabric.x > 0.0h)
                {
                    // Share diffuse fill across satin, lace and trim, with less lift in
                    // deep folds and on saturated inlays. Fade it out before the white shoulder.
                    half neutral = 1.0h - smoothstep(0.12h, 0.39h, chroma);
                    half occlusion = lerp(0.48h, 1.0h, smoothstep(0.04h, 0.32h, ao.g));
                    half3 fill = max(0.0h, 0.68h - result);
                    half weave = lerp(0.12h, 0.075h, _UseAlpha * step(0.01h, _GarmentFinish.x));
                    result += fill * lit * (weave * neutral * occlusion * _PGRSceneAmbientGain * _FabricDiffuseFill);
                }
                result = ApplyLobbyGrade(result);
                if (_PGRSkinMidtoneFill > 0.0h)
                {
                    // Liv's skin shares an atlas with cool fabric and metal.
                    // Give pale, warm dielectrics a little fill without lifting the trim.
                    half warmth = albedoColor.r - albedoColor.g;
                    half skin = smoothstep(0.025h, 0.095h, warmth) *
                        smoothstep(0.21h, 0.52h, minimum) * (1.0h - smoothstep(0.12h, 0.44h, metal));
                    result += result * (1.0h - saturate(result)) * (_PGRSkinMidtoneFill * skin);
                }
                if (_HasClothDetail > 0.5h)
                    result = CompressHighlight(result, 0.57h, 0.35h);
                if (_SourcePbr.x > 0.0h)
                {
                    // Reserve more highlight range for embossed trim and reflective inlays.
                    half glossMask = step(0.01h, _GarmentFinish.z) * smoothstep(0.14h, 0.65h, pbr.g) * (1.0h - pbr.r);
                    result = lerp(result, CompressHighlight(result, 0.51h + glossMask * 0.07h,
                        0.32h + glossMask * 0.08h), _SourcePbr.x);
                    opacity += (_ClothWater.x > 0.0 ? tex2D(_EmissionFlowMap, TRANSFORM_TEX(uv, _EmissionFlowMap)).r : emitMask) * _SourcePbr.w;
                }
                UNITY_BRANCH
                if (_PGRWeddingFabricDaylight > 0.0h)
                {
                    // Separate pale textile from the dyed embroidery and metallic inlays
                    // that share its atlas. Keep some of the response on pearl-white trim.
                    half ivory = smoothstep(0.22h, 0.64h, minimum) *
                        (1.0h - smoothstep(0.06h, 0.24h, chroma));
                    half textile = 1.0h - 0.62h * smoothstep(0.22h, 0.72h, metal);
                    // Diffuse bounce follows the source fold/occlusion data. Do not
                    // flatten the cavities or tint the sleeve's angle-dependent sheen.
                    half foldFill = lerp(0.32h, 1.0h, smoothstep(0.08h, 0.57h, ao.g));
                    half sheer = step(0.01h, _SheerFabric.x);
                    half peak = max(result.r, max(result.g, result.b));
                    // Fit the new bounce beneath the existing white shoulder. A raised
                    // shoulder overexposes the veil in the bright downward cinematic shot.
                    half headroom = max(0.0h, lerp(0.84h, 0.77h, sheer) - peak);
                    half bounce = 0.30h * ivory * textile * foldFill * _PGRWeddingFabricDaylight *
                        lerp(1.0h, 0.72h, sheer);
                    half fill = bounce * headroom / max(0.001h, bounce + headroom);
                    result += fill * lerp(half3(0.98h, 1.0h, 0.98h), albedoColor / max(value, 0.04h), 0.25h);
                    // The warm bounce is strongest on the red channel. Let neutral
                    // woven panels pick up skylight while preserving colored trim.
                    half linen = ivory * textile * (1.0h - sheer) * _PGRWeddingFabricDaylight;
                    half3 skylight = max(0.0h, min(result.r, 0.84h) - result);
                    result += skylight * (linen * 0.64h);
                    // Let the translucent yarn pick up neutral sky bounce on
                    // shaded folds. Leave saturated gems and specular peaks alone.
                    half diffuse = 1.0h - smoothstep(0.32h, 0.82h, peak);
                    half thread = 1.0h - smoothstep(0.20h, 0.54h, chroma);
                    result += half3(0.047h, 0.045h, 0.052h) * diffuse * thread *
                        _PGRWeddingFabricDaylight * lerp(1.0h, 0.55h, metal);
                }
                #if defined(PGR_DAWN_SHADOWS)
                    // Apply after daylight fill so it does not paint over moving shadows.
                    half facingKey = dot(normalize(lerp(surfaceNormal, detailNormal, 0.62h)), light);
                    half formShade = 1.0h - smoothstep(-0.44h, 0.55h, facingKey);
                    half castShade = 1.0h - SHADOW_ATTENUATION(i);
                    half diffuseShadow = saturate(formShade * _DawnShading.x +
                        castShade * lerp(0.28h, 1.0h, 1.0h - formShade) * _DawnShading.y);
                    result *= 1.0h - diffuseShadow * half3(0.89h, 0.96h, 1.0h);
                #endif
                return half4(result, opacity);
            }
            ENDCG
        }
    }
}
