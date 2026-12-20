#define PGR_RECEIVE_SHADOWS
#include "PrimoToon-inputs.hlsli"

// Beauty5 is a display-space strip, with blue selecting the tile.
float3 ApplyLobbyGrade(float3 color)
{
    const float size = 32.0;
    float3 display = saturate(color);
    #ifndef UNITY_COLORSPACE_GAMMA
    display = LinearToGammaSpace(display);
    #endif
    float blue = display.b * (size - 1.0);
    float2 uv = (display.rg * (size - 1.0) + 0.5) / float2(size * size, size);
    uv.x += floor(blue) / size;
    float3 low = _PGRSceneLut.Sample(pgr_linear_clamp_sampler, uv).rgb;
    float3 high = _PGRSceneLut.Sample(pgr_linear_clamp_sampler, uv + float2(1.0 / size, 0.0)).rgb;
    display = lerp(display, lerp(low, high, frac(blue)), _PGRSceneGrade.a);
    #ifndef UNITY_COLORSPACE_GAMMA
    display = GammaToLinearSpace(display);
    #endif
    return (display + max(color - 1.0, 0.0)) * _PGRSceneGrade.rgb;
}

// vertex
vsOut vert(vsIn v){
    vsOut o;
    o.pos = UnityObjectToClipPos(v.vertex);
    o.vertexWS = mul(UNITY_MATRIX_M, v.vertex); // TransformObjectToWorld
    o.vertexOS = v.vertex;
    o.tangent = v.tangent;
    o.uv.xy = v.uv0;
    o.uv.zw = v.uv1;
    o.normal = v.normal;
    o.screenPos = ComputeScreenPos(o.pos);
    o.vertexcol = (_VertexColorLinear != 0.0) ? VertexColorConvertToLinear(v.vertexcol) : v.vertexcol;

    UNITY_TRANSFER_FOG(o, o.pos);
    TRANSFER_SHADOW(o);

    return o;
}

// fragment
vector<fixed, 4> frag(vsOut i, bool frontFacing : SV_IsFrontFace) : SV_Target{
    // if frontFacing == 1 or _UseBackFaceUV2 == 0, use uv.xy, else uv.zw
    vector<half, 2> newUVs = (frontFacing || !_UseBackFaceUV2) ? i.uv.xy : i.uv.zw;
    // use only uv.xy for face shader
    newUVs = (_UseFaceMapNew != 0) ? i.uv.xy : newUVs;
    const vector<half, 3> viewDir = normalize(_WorldSpaceCameraPos.xyz - i.vertexWS);
    // get light direction
    const vector<half, 4> lightDir = getlightDir();
    const vector<half, 3> rawNormalsWS = (frontFacing != 0) ? UnityObjectToWorldNormal(i.normal) : 
                                                              -UnityObjectToWorldNormal(i.normal);


    /* TEXTURE CREATION */

    // the author's code has the xy and zw elements of _TexelSize swapped so I swizzle them here (?????? wtf)
    half2 lightMapUv = lerp(newUVs, i.uv.zw, _PGRLightMapUseUv2);
    vector<fixed, 4> mainTex, lightmapTex;
    UNITY_BRANCH
    if (_PGRHairStrandLighting.x > 0.0)
    {
        // This material's articulated strand atlases have mip chains. Use the actual UV derivatives
        // for anisotropic filtering instead of offsets in the bicubic taps changing the footprint.
        mainTex = _MainTex.Sample(sampler_MainTex, newUVs);
        lightmapTex = _LightMapTex.Sample(sampler_LightMapTex, lightMapUv);
    }
    else
    {
        mainTex = SampleTexture2DBicubicFilter(_MainTex, sampler_MainTex, newUVs, _MainTex_TexelSize.zwxy);
        lightmapTex = SampleTexture2DBicubicFilter(_LightMapTex, sampler_LightMapTex, lightMapUv, _LightMapTex_TexelSize.zwxy);
    }
    if (_PGRHairSoftDetail.y > 0.0)
    {
        // Compress the fine dark ink between neighbouring locks, while keeping
        // the original broad colour gradient and the mesh silhouette.
        half3 broad = _MainTex.SampleBias(sampler_MainTex, newUVs, _PGRHairSoftDetail.x).rgb;
        half valley = dot(max(0.0, broad - mainTex.rgb), half3(0.2126, 0.7152, 0.0722));
        mainTex.rgb += max(0.0, broad - mainTex.rgb) * (_PGRHairSoftDetail.y *
            smoothstep(0.01, _PGRHairSoftDetail.z, valley));
        half baseValue = dot(mainTex.rgb, half3(0.2126, 0.7152, 0.0722));
        mainTex.rgb = lerp(mainTex.rgb, baseValue.xxx, _PGRHairSoftDetail.w);
        // Lift the deep painted grooves without flattening the pale strand tips.
        mainTex.rgb += _PGRHairContrast.x * (1.0 - saturate(baseValue)) * half3(0.89, 0.93, 1.0);
    }
    mainTex.rgb *= _PGRDiffuseTint.rgb;
    vector<fixed, 4> facemapTex = SampleTexture2DBicubicFilter(_FaceMap, sampler_FaceMap, newUVs, _FaceMap_TexelSize.zwxy);
    vector<fixed, 4> bumpmapTex = SampleTexture2DBicubicFilter(_BumpMap, sampler_BumpMap, newUVs, _BumpMap_TexelSize.zwxy);

    /* END OF TEXTURE CREATION */


    /* BUFFER, IGNORE */

    vector<half, 3> headForward = 0;
    vector<half, 3> headRight = 0;

    vector<half, 3> finalNormalsWS = rawNormalsWS;

    half litFactor;
    fixed emissionFactor = 0;
    vector<fixed, 4> metal = 0;

    vector<fixed, 4> finalColor = 1.0;

    /* END OF BUFFER */


    /* ENVIRONMENT LIGHTING */

    vector<fixed, 4> environmentLighting = calculateEnvLighting(i.vertexWS);

    /* END OF ENVIRONMENT LIGHTING */


    if (_PGRFaceRampStrength > 0.0)
    {
        half3 faceKey = normalize(normalize(lightDir.xyz) + viewDir * 1.35);
        half faceLight = dot(normalize(rawNormalsWS), faceKey) * 0.5 + 0.5;
        // The ramp runs from warm shadow to neutral light along U.
        half rampU = saturate(0.46 + (faceLight - _LightArea) * 0.35 + (lightmapTex.g - 0.8) * 0.10);
        half nosePlane = 0.0;
        if (_PGRFaceNormalFromMask > 0.0)
        {
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half2 localKey = half2(dot(keyDirection, _PGRFaceRight.xyz), dot(keyDirection, _PGRFaceForward.xyz));
            localKey *= rsqrt(max(dot(localKey, localKey), 0.001));
            half2 mirrored = _LightMapTex.Sample(pgr_linear_clamp_sampler, half2(1.0 - lightMapUv.x, lightMapUv.y)).ba;
            // The nose plane occupies one side of the alpha channel. Blend through
            // frontal light as the head turns to avoid a sudden left/right flip.
            nosePlane = 1.0 - lerp(mirrored.y, lightmapTex.a, smoothstep(0.04, 0.50, localKey.x));
            half side = _PGRPortraitFill.x > 0.0
                ? smoothstep(-0.35, 0.35, localKey.x) : step(0.0, localKey.x);
            half2 maskDirection = lerp(half2(1.0 - 2.0 * mirrored.x, 2.0 * mirrored.y - 1.0),
                lightmapTex.ba * 2.0 - 1.0, side);
            half2 paintedNormal = maskDirection * rsqrt(max(dot(maskDirection, maskDirection), 0.001));
            half rampPosition = saturate(0.5 + 0.5 * dot(localKey, paintedNormal));
            rampU = lerp(rampU, rampPosition, _PGRFaceNormalFromMask * (1.0 - _PGRPortraitFill.x));
        }
        half3 ramp = _PGRFaceRamp.Sample(pgr_linear_clamp_sampler, half2(rampU, 0.5)).rgb;
        litFactor = 1 - smoothstep(0.34, 0.49, rampU);
        half3 faceLighting = lerp(1.0, ramp * lerp(1.0, _FirstShadowMultColor.rgb, litFactor), _PGRFaceRampStrength);
        faceLighting = lerp(faceLighting, max(faceLighting, half3(0.99, 0.97, 0.96)), _PGRPortraitFill.y);
        if (_PGRFaceDetail.w > 0.0)
        {
            // Low vertex red isolates the painted features even as the expression changes.
            half feature = 1.0 - smoothstep(0.05, 0.34, i.vertexcol.r);
            half ink = 1.0 - smoothstep(0.18, 0.52, dot(mainTex.rgb, half3(0.2126, 0.7152, 0.0722)));
            half3 softerInk = sqrt(saturate(mainTex.rgb)) * half3(1.0, 0.97, 0.92);
            mainTex.rgb = lerp(mainTex.rgb, softerInk, feature * ink * _PGRFaceDetail.w);
        }
        if (_PGRFaceComplexion.x > 0.0)
        {
            // Use the diffuse's existing pigment, leaving lashes and lip ink intact.
            half luminance = dot(mainTex.rgb, half3(0.2126, 0.7152, 0.0722));
            half blush = smoothstep(0.035, 0.19, mainTex.r - mainTex.g)
                * smoothstep(0.28, 0.58, luminance);
            mainTex.rgb *= 1.0 + blush * _PGRFaceComplexion.x * _PGRFaceComplexion.yzw;
        }
        finalColor.xyz = mainTex.rgb * _PGRFaceTint.rgb * faceLighting;
        if (_PGRFacePigment.w > 0.0)
        {
            half nose = smoothstep(0.015, 0.24, nosePlane);
            finalColor.rgb *= 1.0 - nose * _PGRFacePigment.w * half3(0.48, 0.94, 1.0);
            half ink = 1.0 - smoothstep(0.0, 0.32, dot(mainTex.rgb, half3(0.2126, 0.7152, 0.0722)));
            finalColor.rgb += ink * _PGRFacePigment.rgb;
            half brow = smoothstep(0.03, 0.15, mainTex.b - mainTex.r);
            finalColor.rgb = lerp(finalColor.rgb, half3(0.66, 0.59, 0.64), brow * 0.55);
            // The lower lids are painted into the diffuse atlas. Feather the
            // saturated midtones while protecting lash ink and unpainted skin.
            half pigment = smoothstep(0.14, 0.28, mainTex.r - mainTex.g) *
                smoothstep(0.28, 0.52, mainTex.r);
            finalColor.rgb = lerp(finalColor.rgb, half3(0.85, 0.69, 0.68), pigment * 0.36);
        }
        finalColor.xyz *= lerp(1.0, environmentLighting.rgb, _EnvironmentLightingStrength * (1.0 - _PGRPortraitFill.z));
        if (_PGRMatCapStrength > 0.0 && _PGRMatCapParams.w > 0.0)
        {
            half3 normal = normalize(rawNormalsWS);
            half3 viewNormal = mul((half3x3)UNITY_MATRIX_V, normal);
            viewNormal.y = lerp(viewNormal.y, normal.y, _PGRMatCapParams.x);
            half3 cap = _PGRMatCap.Sample(pgr_linear_clamp_sampler, normalize(viewNormal).xy * 0.5 + 0.5).rgb;
            half mask = lerp(1.0, lightmapTex.r, _PGRMatCapParams.y);
            finalColor.rgb += cap * mask * _PGRMatCapStrength * (1.0 - litFactor * _PGRMatCapParams.z);
        }
        if (_PGRFaceDetail.x > 0.0)
        {
            // Project the key onto the animated head basis before sampling the authored face mask.
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half2 faceDirection = half2(dot(keyDirection, _PGRFaceRight.xyz), dot(keyDirection, _PGRFaceForward.xyz));
            faceDirection *= rsqrt(max(dot(faceDirection, faceDirection), 0.001));
            half mirror = _LightMapTex.Sample(pgr_linear_clamp_sampler, half2(1.0 - newUVs.x, newUVs.y)).b;
            half distanceToLight = lerp(mirror, lightmapTex.b, smoothstep(-0.10, 0.10, faceDirection.x));
            half threshold = lerp(0.14, 0.59, 1.0 - saturate(faceDirection.y));
            half softness = 0.10 + _PGRPortraitFill.w * 0.32;
            half shadow = 1.0 - smoothstep(threshold - softness, threshold + softness, distanceToLight);
            finalColor.rgb *= 1.0 - shadow * _PGRFaceDetail.x * (1.0 - _PGRPortraitFill.w) * half3(0.80, 1.0, 1.05);
            finalColor.rgb += lightmapTex.r * _PGRFaceDetail.y * half3(1.0, 0.89, 0.80);
        }
        if (_PGRFringeStrength > 0.0)
        {
            float3 p = mul(_PGRFringeProjection, float4(i.vertexWS.xyz, 1.0)).xyz;
            if (all(p > 0.0) && all(p < 1.0))
            {
                uint width, height;
                _PGRFringeDepth.GetDimensions(width, height);
                float2 texel = p.xy * float2(width, height) - 0.5;
                // Integrate the sub-pixel strand edge over its footprint on the face.
                // The tent filter preserves contact edges and widens at grazing angles.
                float2 footprint = clamp(fwidth(texel), 1.0, 4.0);
                float shadow = 0.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 tap = texel + float2(x, y) * (1.65 + footprint * 0.60);
                    int2 index = int2(floor(tap + 0.5));
                    index = clamp(index, int2(0,0), int2(width,height) - 1);
                    float gap = p.z - _PGRFringeDepth.Load(int3(index, 0)).r;
                    float contact = smoothstep(_PGRFringeContact.x, _PGRFringeContact.y, gap)
                        * (1.0 - smoothstep(_PGRFringeContact.z, _PGRFringeContact.w, gap));
                    shadow += contact * ((2 - abs(x)) * (2 - abs(y)) / 16.0);
                }
                finalColor.rgb *= 1.0 - shadow * _PGRFringeStrength * _PGRFringeTint.rgb;
            }
        }
        if (_PGREarShadowTint.a > 0.0)
        {
            // The ear shells and the back edge of the cheek sit under the side locks.
            // Fade the occlusion toward the exposed cheek in the animated head's frame.
            float depth = dot(_PGRFaceForward, float4(i.vertexWS.xyz, 1.0));
            half rearView = smoothstep(-0.15, 0.65, dot(viewDir, -_PGRFaceForward.xyz));
            half edge = lerp(-0.016, 0.052, rearView);
            half coverage = 1.0 - smoothstep(edge, edge + 0.019, depth);
            half3 ambient = lerp(1.0, environmentLighting.rgb, _EnvironmentLightingStrength);
            finalColor.rgb = lerp(finalColor.rgb, mainTex.rgb * _PGREarShadowTint.rgb * ambient,
                coverage * _PGREarShadowTint.a);
        }
        finalColor.rgb *= lerp(_PGRSceneLitTint.rgb, _PGRSceneShadowTint.rgb, litFactor);
    }
    else if(_UseFaceMapNew != 0){
        /* TEXTURE CREATION */

        vector<fixed, 4> lightmapTex_mirrored = SampleTexture2DBicubicFilter(_LightMapTex, sampler_LightMapTex, vector<half, 2>(1.0 - i.uv.x, i.uv.y), _LightMapTex_TexelSize.zwxy);

        /* END OF TEXTURE CREATION */


        /* FACE CALCULATION */

        // get head directions
        headForward = normalize(UnityObjectToWorldDir(_headForwardVector.xyz));
        headRight = normalize(UnityObjectToWorldDir(_headRightVector.xyz));

        // get dot products of each head direction and the lightDir
        half FdotL = dot(normalize(lightDir.xz), headForward.xz);
        half RdotL = dot(normalize(lightDir.xz), headRight.xz);

        // remap both dot products from { -1, 1 } to { 0, 1 } and invert
        RdotL = (_flipFaceLighting != 0) ? RdotL * 0.5 + 0.5 : 1 - (RdotL * 0.5 + 0.5);
        FdotL = 1 - (FdotL * 0.5 + 0.5);

        // get direction of lightmap based on RdotL being above 0.5 or below
        vector<fixed, 4> lightmapDir = (RdotL <= 0.5) ? lightmapTex_mirrored : lightmapTex;
        
        // use FdotL to drive the face SDF, make sure FdotL has a maximum of 0.999 so that it doesn't glitch
        half shadowRange = min(0.999, FdotL);
        shadowRange = pow(shadowRange, pow((2 - (_LightArea + 0.50)), 3));

        // finally drive faceFactor
        half faceFactor = smoothstep(shadowRange - _FaceMapSoftness, shadowRange + _FaceMapSoftness, lightmapDir.w);

        // use FdotL once again to lerp between shaded and lit for the mouth area
        faceFactor = faceFactor + facemapTex.w * (1 - FdotL);

        litFactor = 1.0 - faceFactor;

        /* END OF FACE CALCULATION */


        /* SHADOW RAMP CREATION */

        vector<fixed, 4> ShadowFinal;

        if(_UseShadowRamp != 0){
            vector<half, 2> ShadowRampDayUVs = vector<float, 2>(faceFactor, (((6 - _MaterialID) - 1) * 0.1) + 0.05);
            vector<fixed, 4> ShadowRampDay = _PackedShadowRampTex.Sample(sampler_PackedShadowRampTex, ShadowRampDayUVs);

            vector<half, 2> ShadowRampNightUVs = vector<float, 2>(faceFactor, (((6 - _MaterialID) - 1) * 0.1) + 0.05 + 0.5);
            vector<fixed, 4> ShadowRampNight = _PackedShadowRampTex.Sample(sampler_PackedShadowRampTex, ShadowRampNightUVs);

            ShadowFinal = lerp(ShadowRampNight, ShadowRampDay, _DayOrNight);
        }
        else{
            vector<fixed, 4> ShadowDay = _FirstShadowMultColor;
            vector<fixed, 4> ShadowNight = _CoolShadowMultColor;

            ShadowFinal = lerp(ShadowDay, ShadowNight, _DayOrNight);
        }

        // make lit areas 1
        ShadowFinal = lerp(ShadowFinal, 1, faceFactor);

        /* END OF SHADOW RAMP CREATION */


        /* COLOR CREATION */

        // apply diffuse ramp
        finalColor.xyz = mainTex.xyz * ShadowFinal.xyz;

        // apply face blush
        finalColor.xyz *= lerp(1, lerp(1, _FaceBlushColor, mainTex.w), _FaceBlushStrength);

        // apply nose blush
        finalColor.xyz *= lerp(1, lerp(_NoseBlushColor, 1, lightmapTex.z), _NoseBlushStrength);

        // apply environment lighting
        finalColor.xyz *= lerp(1.0, environmentLighting, _EnvironmentLightingStrength).xyz;
        finalColor.rgb *= lerp(_PGRSceneLitTint.rgb, _PGRSceneShadowTint.rgb, litFactor);

        /* END OF COLOR CREATION */
    }
    else{
        /* NORMAL CREATION */

        bool usePgrClothLighting = _PGRClothShadowWidth > 0.0;
        if (_UseBumpMap != 0 && usePgrClothLighting)
        {
            // PGR cloth uses Unity-imported normal maps and MikkTSpace mesh tangents.
            half3 tangent = UnityObjectToWorldDir(i.tangent.xyz);
            half3 bitangent = cross(rawNormalsWS, tangent) * (i.tangent.w * unity_WorldTransformParams.w);
            half3 normal = UnpackNormalWithScale(bumpmapTex, _BumpScale);
            finalNormalsWS = normalize(tangent * normal.x + bitangent * normal.y + rawNormalsWS * normal.z);
        }
        else if (_UseBumpMap != 0)
        {
            vector<half, 3> normalCreationBuffer;

            vector<fixed, 4> modifiedNormalMap;
            modifiedNormalMap.xyz = bumpmapTex.xyz;
            normalCreationBuffer.xy = modifiedNormalMap.xy * 2 - 1;
            normalCreationBuffer.z = max(1 - min(_BumpScale, 0.95), 0.001);
            modifiedNormalMap.xyw = normalCreationBuffer * rsqrt(dot(normalCreationBuffer, normalCreationBuffer));

            /* because miHoYo stores outline directions in the tangents of the mesh,
            // they cannot be used for normal and bump mapping. because of this, we can just recalculate
            // for them with ddx() and ddy(), don't ask me how they work - I don't know as well kekw */ 
            vector<half, 3> dpdx = ddx(i.vertexWS);
            vector<half, 3> dpdy = ddy(i.vertexWS);
            vector<half, 3> dhdx; dhdx.xy = ddx(newUVs);
            vector<half, 3> dhdy; dhdy.xy = ddy(newUVs);

            // modify normals
            dhdy.z = dhdx.y; dhdx.z = dhdy.x;
            normalCreationBuffer = dot(dhdx.xz, dhdy.yz);
            vector<half, 3> recalcTangent = -(0 < normalCreationBuffer) + (normalCreationBuffer < 0);
            dhdx.xy = vector<half, 2>(recalcTangent.xy) * dhdy.yz;
            dpdy *= -dhdx.y;
            dpdx = dpdx * dhdx.x + dpdy;
            normalCreationBuffer = rsqrt(dot(dpdx, dpdx));
            dpdx *= normalCreationBuffer;
            normalCreationBuffer = rawNormalsWS;
            dpdy = normalCreationBuffer.zxy * dpdx.yzx;
            dpdy = normalCreationBuffer.yzx * dpdx.zxy - dpdy.xyz;
            dpdy *= -recalcTangent;
            dpdy *= modifiedNormalMap.y;
            dpdx = modifiedNormalMap.x * dpdx + dpdy;
            modifiedNormalMap.xyw = modifiedNormalMap.www * normalCreationBuffer + dpdx;
            recalcTangent = rsqrt(dot(modifiedNormalMap.xyw, modifiedNormalMap.xyw));
            modifiedNormalMap.xyw *= recalcTangent;
            normalCreationBuffer = (0.99 >= modifiedNormalMap.w) ? modifiedNormalMap.xyw : normalCreationBuffer;
            finalNormalsWS = normalCreationBuffer;
        }

        /* END OF NORMAL CREATION */


        /* TEXTURE LINE */

        // thx to manashiku bestie for helping with this owo

        half fragCoord = i.screenPos.z / i.screenPos.w;
        fragCoord = 1.0 / (_ZBufferParams.z * fragCoord + _ZBufferParams.w);

        half textureLineThickness = _TextureLineDistanceControl.x * fragCoord + _TextureLineThickness;
        textureLineThickness = 1.0 - min(textureLineThickness, min(_TextureLineDistanceControl.y, 0.99000001));

        fragCoord = fragCoord >= _TextureLineDistanceControl.z;

        half textureLineSmoothness = -_TextureLineSmoothness * fragCoord + textureLineThickness;

        fragCoord = _TextureLineSmoothness * fragCoord + textureLineThickness;
        fragCoord -= textureLineSmoothness;

        vector<fixed, 3> textureLine = bumpmapTex.zzz - textureLineSmoothness.xxx;

        fragCoord = 1.0 / fragCoord;

        textureLine *= fragCoord;
        textureLine = saturate(textureLine);
        fragCoord = textureLine * -2.0 + 3.0;
        textureLine *= textureLine;
        textureLine *= fragCoord;

        // kind of unused
        half textureLineFac = (_TextureLineUse != 0.0) ? textureLine.x : 0.0;

        const vector<fixed, 4> MainTexTintColor = 1.0;

        // i'm pretty sure this is literally just 0 but i am following decompiled code ok shut up
        vector<half, 3> textureLineCol = _TextureLineMultiplier.xyz * mainTex.xyz - mainTex.xyz * 
                                         _TextureLineMultiplier.www;
                        
        textureLine = textureLine * textureLineCol + mainTex.xyz;

        // this becomes the new diffuse
        vector<fixed, 4> newDiffuse = vector<fixed, 4>(textureLine, 1.0);

        /* END OF TEXTURE LINE */


        /* DOT CREATION */

        // NdotL
        half NdotL = dot(finalNormalsWS, normalize(lightDir));
        // remap from { -1, 1 } to { 0, 1 }
        NdotL = NdotL * 0.5 + 0.5;

        // NdotH, for some reason they don't remap ranges for the specular
        vector<half, 3> halfVector = normalize(viewDir + _WorldSpaceLightPos0);
        half NdotH = dot(finalNormalsWS, halfVector);

        /* END OF DOT CREATION */


        /* MATERIAL IDS */

        half idMasks = lightmapTex.w;

        half materialID = 1;
        if(idMasks >= 0.2 && idMasks <= 0.4 && _UseMaterial4 != 0){
            materialID = 4;
        } 
        else if(idMasks >= 0.4 && idMasks <= 0.6 && _UseMaterial3 != 0){
            materialID = 3;
        }
        else if(idMasks >= 0.6 && idMasks <= 0.8 && _UseMaterial5 != 0){
            materialID = 5;
        }
        else if(idMasks >= 0.8 && idMasks <= 1.0 && _UseMaterial2 != 0){
            materialID = 2;
        }

        /* END OF MATERIAL IDS */


        /* SHADOW RAMP CREATION */

        vector<fixed, 4> ShadowFinal;
        half NdotL_buf;

        // create ambient occlusion from lightmap.g
        half occlusion = ((_UseLightMapColorAO != 0) ? saturate(lightmapTex.g * _PGRAOScale) : 0.5) * ((_UseVertexColorAO != 0) ? i.vertexcol.r : 1.0);

        if (usePgrClothLighting)
        {
            half lightLevel = (NdotL + occlusion) * 0.5;
            // The packed hair alpha is neutral near 0.33 and separates the ridges from the gaps.
            half strandOffset = smoothstep(0.23, 0.435, mainTex.a) - 0.5;
            if (_PGRHairShadowStrength > 0.0 && _PGRHairHighlightMask == 0.0)
            {
                // The long locks have broad painted planes separated by narrow dark channels.
                half edge = max(fwidth(mainTex.a), 0.018);
                strandOffset = smoothstep(0.30 - edge, 0.30 + edge, mainTex.a) - 0.5;
            }
            // Lift the darkest gaps without flattening the lit ridges.
            half strandDetail = max(strandOffset, strandOffset * 0.60) * _PGRHairShadowStrength;
            lightLevel += strandDetail * 0.42;
            half halfWidth = max(_PGRClothShadowWidth * 0.5, 0.001);
            NdotL_buf = smoothstep(_LightArea - halfWidth, _LightArea + halfWidth, lightLevel);
            litFactor = 1.0 - NdotL_buf;
            half4 shadowTint = lerp(_CoolShadowMultColor, _FirstShadowMultColor, _DayOrNight);
            if (_PGRClothMidtone.w > 0.0)
            {
                half threshold = _PGRClothMidtone.w;
                half midtone = smoothstep(threshold - halfWidth, threshold + halfWidth, lightLevel);
                shadowTint.rgb = lerp(shadowTint.rgb, _PGRClothMidtone.rgb, midtone);
            }
            ShadowFinal = lerp(shadowTint, 1.0, NdotL_buf);
            // Keep the strand shapes visible even when the whole lock falls in the same ramp band.
            half strandExposure = lerp(0.52, 0.95, smoothstep(0.20, 0.83, NdotL));
            ShadowFinal.rgb *= 1.0 + strandDetail * strandExposure;
            // The packed PGR mask uses about 0.72 for exposed fabric. Keep its darker folds visible on the lit side.
            ShadowFinal.rgb *= lerp(_PGRClothAOFloor, 1.0, saturate(occlusion / 0.72));
            ShadowFinal.rgb *= lerp(_PGRVertexOcclusionTint.rgb, 1.0, i.vertexcol.r);
        }
        else if(_UseShadowRamp != 0){
            // calculate shadow ramp width from _ShadowRampWidth and i.vertexcol.g
            half ShadowRampWidthCalc = i.vertexcol.g * 2.0 * _ShadowRampWidth;

            // apply occlusion
            occlusion = smoothstep(0.01, 0.4, occlusion);
            NdotL = lerp(0, NdotL, saturate(occlusion));
            // NdotL_buf will be used as a sharp factor
            NdotL_buf = NdotL;
            litFactor = NdotL_buf < _LightArea;

            // add options for controlling shadow ramp width and shadow push
            NdotL = 1 - ((((_LightArea - NdotL) / _LightArea) / ShadowRampWidthCalc));
            NdotL_buf = NdotL;

            vector<half, 2> ShadowRampDayUVs = vector<float, 2>(NdotL, (((6 - materialID) - 1) * 0.1) + 0.05);
            vector<fixed, 4> ShadowRampDay = _PackedShadowRampTex.Sample(sampler_PackedShadowRampTex, ShadowRampDayUVs);

            vector<half, 2> ShadowRampNightUVs = vector<float, 2>(NdotL, (((6 - materialID) - 1) * 0.1) + 0.05 + 0.5);
            vector<fixed, 4> ShadowRampNight = _PackedShadowRampTex.Sample(sampler_PackedShadowRampTex, ShadowRampNightUVs);

            ShadowFinal = lerp(ShadowRampNight, ShadowRampDay, _DayOrNight);

            // switch between 1 and ramp edge like how the game does it, also make eyes always lit
            ShadowFinal = (litFactor && lightmapTex.g < 0.95) ? ShadowFinal : 1;
        }
        else{
            // apply occlusion
            NdotL = (NdotL + occlusion) * 0.5;
            NdotL = (occlusion > 0.95) ? 1.0 : NdotL;
            NdotL = (occlusion < 0.05) ? 0.0 : NdotL;

            // combine all the _ShadowTransitionRange, _ShadowTransitionSoftness, _CoolShadowMultColor and
            // _FirstShadowMultColor parameters into one object
            half globalShadowTransitionRange = _ShadowTransitionRange;
            half globalShadowTransitionSoftness = _ShadowTransitionSoftness;
            vector<fixed, 4> globalCoolShadowMultColor = _CoolShadowMultColor;
            vector<fixed, 4> globalFirstShadowMultColor = _FirstShadowMultColor;

            if(NdotL < _LightArea){
                if(materialID == 2){
                    globalShadowTransitionRange = _ShadowTransitionRange2;
                    globalShadowTransitionSoftness = _ShadowTransitionSoftness2;
                    globalCoolShadowMultColor = _CoolShadowMultColor2;
                    globalFirstShadowMultColor = _FirstShadowMultColor2;
                }
                else if(materialID == 3){
                    globalShadowTransitionRange = _ShadowTransitionRange3;
                    globalShadowTransitionSoftness = _ShadowTransitionSoftness3;
                    globalCoolShadowMultColor = _CoolShadowMultColor3;
                    globalFirstShadowMultColor = _FirstShadowMultColor3;
                }
                else if(materialID == 4){
                    globalShadowTransitionRange = _ShadowTransitionRange4;
                    globalShadowTransitionSoftness = _ShadowTransitionSoftness4;
                    globalCoolShadowMultColor = _CoolShadowMultColor4;
                    globalFirstShadowMultColor = _FirstShadowMultColor4;
                }
                else if(materialID == 5){
                    globalShadowTransitionRange = _ShadowTransitionRange5;
                    globalShadowTransitionSoftness = _ShadowTransitionSoftness5;
                    globalCoolShadowMultColor = _CoolShadowMultColor5;
                    globalFirstShadowMultColor = _FirstShadowMultColor5;
                }

                // apply params, form the final light direction
                half buffer1 = NdotL < _LightArea;
                NdotL = -NdotL + _LightArea;
                NdotL /= globalShadowTransitionRange;
                half buffer2 = NdotL >= 1.0;
                NdotL += 0.01;
                NdotL = log2(NdotL);
                NdotL *= globalShadowTransitionSoftness;
                NdotL = exp2(NdotL);
                NdotL = min(NdotL, 1.0);
                NdotL = (buffer2) ? 1.0 : NdotL;
                NdotL = (buffer1) ? NdotL : 1.0;
            }
            else{
                NdotL = 0.0;
            }

            // final NdotL will also be litFactor
            litFactor = NdotL;
            NdotL_buf = 1.0 - NdotL;

            // apply color
            vector<fixed, 4> ShadowDay = NdotL * globalFirstShadowMultColor;
            vector<fixed, 4> ShadowNight = NdotL * globalCoolShadowMultColor;

            ShadowFinal = lerp(ShadowDay, ShadowNight, _DayOrNight);

            // switch between 1 and ramp edge like how the game does it, also make eyes always lit
            ShadowFinal = lerp(1, ShadowFinal, litFactor);
        }

        /* END OF SHADOW RAMP CREATION */


        /* METALLIC */

        // create metal factor to be used later
        half metalFactor = (lightmapTex.r > 0.9) * _MetalMaterial;

        // multiply world space normals with view matrix
        vector<half, 3> viewNormal = mul(UNITY_MATRIX_V, finalNormalsWS);
        // https://github.com/poiyomi/PoiyomiToonShader/blob/master/_PoiyomiShaders/Shaders/8.0/Poiyomi.shader#L8397
        // this part (all 5 lines) i literally do not understand but it fixes the skewing that occurs when the camera 
        // views the mesh at the edge of the screen (PLEASE LET ME GO BACK TO BLENDER)
        vector<half, 3> matcapUV_Detail = viewNormal.xyz * vector<half, 3>(-1, -1, 1);
        vector<half, 3> matcapUV_Base = (mul(UNITY_MATRIX_V, vector<half, 4>(viewDir, 0)).rgb 
                                        * vector<half, 3>(-1, -1, 1)) + vector<half, 3>(0, 0, 1);
        vector<half, 3> matcapUVs = matcapUV_Base * dot(matcapUV_Base, matcapUV_Detail) 
                                    / matcapUV_Base.z - matcapUV_Detail;

        // offset UVs to middle and apply _MTMapTileScale
        matcapUVs = vector<half, 3>(matcapUVs.x * _MTMapTileScale, matcapUVs.y, 0) * 0.5 + vector<half, 3>(0.5, 0.5, 0);

        // sample matcap texture with newly created UVs
        metal = _MTMap.Sample(sampler_MTMap, matcapUVs);
        // prevent metallic matcap from glowing
        metal = saturate(metal * _MTMapBrightness);
        metal = lerp(_MTMapDarkColor, _MTMapLightColor, metal);

        // apply _MTShadowMultiColor ONLY to shaded areas
        metal = lerp(metal * _MTShadowMultiColor, metal, saturate(NdotL_buf));

        /* END OF METALLIC */


        /* METALLIC SPECULAR */
        
        vector<half, 4> metalSpecular = NdotH;
        metalSpecular = saturate(pow(metalSpecular, _MTShininess) * _MTSpecularScale);

        if(_MTSharpLayerOffset < metalSpecular.x){
            metalSpecular = _MTSharpLayerColor;
        }
        else{
            // if _MTUseSpecularRamp is set to 1, shrimply use the specular ramp texture
            if(_MTUseSpecularRamp != 0){
                metalSpecular = _MTSpecularRamp.Sample(sampler_MTSpecularRamp, vector<half, 2>(metalSpecular.x, 0.5));
            }

            // apply _MTSpecularColor
            metalSpecular *= _MTSpecularColor;
            metalSpecular *= lightmapTex.z;
        }

        // apply _MTSpecularAttenInShadow ONLY to shaded areas
        metalSpecular = lerp(metalSpecular * _MTSpecularAttenInShadow, metalSpecular, saturate(NdotL_buf));

        /* END OF METALLIC SPECULAR */


        /* SPECULAR */

        // combine all the _Shininess and _SpecMulti parameters into one object
        half globalShininess = _Shininess;
        half globalSpecMulti = _SpecMulti;
        if(materialID == 2){
            globalShininess = _Shininess2;
            globalSpecMulti = _SpecMulti2;
        }
        else if(materialID == 3){
            globalShininess = _Shininess3;
            globalSpecMulti = _SpecMulti3;
        }
        else if(materialID == 4){
            globalShininess = _Shininess4;
            globalSpecMulti = _SpecMulti4;
        }
        else if(materialID == 5){
            globalShininess = _Shininess5;
            globalSpecMulti = _SpecMulti5;
        }

        vector<half, 4> specular = NdotH;
        // apply _Shininess parameters
        specular = pow(specular, globalShininess);
        // 1.03 may seem arbitrary, but it is shrimply an optimization due to Unity compression, it's supposed to be a 
        // inversion of lightmapTex.b, also compare specular to inverted lightmapTex.b
        specular = (1.03 - lightmapTex.b) < specular;
        specular = saturate(specular * globalSpecMulti * _SpecularColor * lightmapTex.r);

        /* END OF SPECULAR */


        /* EMISSION */

        // use diffuse tex alpha channel for emission mask

        vector<fixed, 4> emission = 0;

        // toggle between game (independent of custom) emission being on or not
        if(_MainTexAlphaUse == 2.0) emissionFactor = saturate(mainTex.w - 0.03);

        // toggle between game-like emission or user's own custom emission texture, idk why i used a switch here btw
        switch(_EmissionType){
            case 0:
                emission = _EmissionStrength * vector<fixed, 4>(mainTex.xyz, 1) * _EmissionColor;
                break;
            case 1:
                emission = _EmissionStrength * _EmissionColor * 
                        vector<fixed, 4>(_CustomEmissionTex.Sample(sampler_CustomEmissionTex, newUVs).xyz, 1);
                // apply custom emission factor
                emissionFactor = saturate(emissionFactor + _CustomEmissionAOTex.Sample(sampler_CustomEmissionAOTex, newUVs).x);
                break;
            default:
                break;
        }

        // pulsing emission
        if(_TogglePulse != 0){
            // form the sine wave
            half emissionPulse = sin(_PulseSpeed * _Time.y);    
            // remap from ranges { -1, 1 } to { 0, 1 }
            emissionPulse = emissionPulse * 0.5 + 0.5;
            // ensure emissionPulse never goes below or above the minimum and maximum values set by the user
            emissionPulse = mapRange(0, 1, _PulseMinStrength, _PulseMaxStrength, emissionPulse);
            // apply pulse
            emission = lerp((_EmissionType != 0) ? 0 : vector<fixed, 4>(mainTex.xyz, 1) * _EmissionColor, 
                            emission, emissionPulse);
        }

        // eye glow stuff
        if(_ToggleEyeGlow != 0 && lightmapTex.g > 0.95){
            emissionFactor += 1;
            emission = vector<fixed, 4>(mainTex.xyz, 1) * _EyeGlowStrength;
        }

        /* END OF EMISSION */


        /* WEAPON */

        vector<fixed, 3> dissolve = 0.0;
        vector<fixed, 3> weaponPattern = 0.0;
        vector<fixed, 3> scanLine = 0.0;
        if(_UseWeapon != 0.0){
            vector<half, 2> weaponUVs = (_ProceduralUVs != 0.0) ? (i.vertexOS.zx + 0.25) * 1.5 : i.uv.zw;

            /* PATTERN */

            vector<half, 2> weaponPatternUVs = _Time * _Pattern_Speed + weaponUVs; // tmp1.xy
            vector<fixed, 4> weaponPatternTex = SampleTexture2DBicubicFilter(_WeaponPatternTex, sampler_WeaponPatternTex, weaponPatternUVs, _WeaponPatternTex_TexelSize.zwxy);
            half buf = weaponPatternTex;
            weaponPatternTex = sin(((_WeaponDissolveValue - 0.25) * 6.28));
            weaponPatternTex += 1.0;
            buf *= weaponPatternTex.x;

            weaponPattern = buf * _WeaponPatternColor;

            //return vector<fixed, 4>(buf.xxx, 1.0);

            /* END OF PATTERN */


            /* SCAN LINE */

            half buf2 = 1.0 - weaponUVs.y;
            buf = (_ScanDirection_Switch != 0.0) ? buf2 : weaponUVs.y;
            half buf4 = _ScanSpeed * _Time.y;
            half buf3 = buf * 0.5 + buf4;
            vector<fixed, 4> scanTex = _ScanPatternTex.Sample(sampler_ScanPatternTex, vector<half, 2>(weaponUVs.x, buf3));

            scanLine = scanTex.xyz * _ScanColorScaler * _ScanColor.xyz;


            /* END OF SCAN LINE */


            /* DISSOLVE */

            calculateDissolve(dissolve, weaponUVs, weaponPatternTex.x);

            /*buf = dissolveTex < 0.99;

            dissolveTex.x -= 0.001;
            dissolveTex.x = dissolveTex.x < 0.0;
            dissolveTex.x = (buf) ? dissolveTex.x : 0.0;*/

            // apply dissolve
            clip(dissolve.x - _ClipAlphaThreshold);

            /* END OF DISSOLVE */
        }

        /* END OF WEAPON */


        /* CUTOUT TRANSPARENCY */

        if(_MainTexAlphaUse == 1.0) clip(mainTex.w - 0.03 - _MainTexAlphaCutoff);

        /* END OF CUTOUT TRANSPARENCY */


        /* COLOR CREATION */

        vector<fixed, 3> finalDiffuse = ((_TextureLineUse != 0 && _UseBumpMap != 0) ? newDiffuse.xyz : mainTex.xyz);
        if (_PGRClothFill > 0.0)
        {
            // A small diffuse floor keeps black woven straps legible in the shadow band.
            half pigment = max(finalDiffuse.r, max(finalDiffuse.g, finalDiffuse.b));
            finalDiffuse += _PGRClothFill * (1.0 - smoothstep(0.01, 0.16, pigment));
        }

        // apply diffuse ramp, apply ramp to metallic part only if metallics is disabled bc metal has its own shadow color
        finalDiffuse *= lerp(_PGRSceneLitTint.rgb, _PGRSceneShadowTint.rgb, saturate(litFactor));
        finalColor.xyz = (metalFactor) ? finalDiffuse : finalDiffuse * ShadowFinal.xyz;
        if (_PGRBodyRampStrength > 0.0)
        {
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half diffuseLight = dot(finalNormalsWS, keyDirection) * 0.5 + 0.5;
            half3 skinRamp = _PGRFaceRamp.Sample(pgr_linear_clamp_sampler, half2(diffuseLight, 0.5)).rgb;
            if (_PGRBodyRampSpread > 0.0)
            {
                half3 low = _PGRFaceRamp.Sample(pgr_linear_clamp_sampler,
                    half2(saturate(diffuseLight - _PGRBodyRampSpread), 0.5)).rgb;
                half3 high = _PGRFaceRamp.Sample(pgr_linear_clamp_sampler,
                    half2(saturate(diffuseLight + _PGRBodyRampSpread), 0.5)).rgb;
                skinRamp = skinRamp * 0.36 + (low + high) * 0.32;
            }
            finalColor.rgb *= lerp(1.0, skinRamp, _PGRBodyRampStrength * i.vertexcol.r);
        }

        // apply metallic only to anything metalFactor encompasses
        finalColor.xyz = (metalFactor) ? finalColor.xyz * metal.xyz : finalColor.xyz;

        // add specular to finalColor if metalFactor is evaluated as true, else add metallic specular
        finalColor.xyz += (metalFactor ? metalSpecular.xyz : specular.xyz) * _PGRSceneSpecular;

        // apply environment lighting
        finalColor.xyz *= lerp(1, environmentLighting, _EnvironmentLightingStrength).xyz;

        if (_PGRReflectionColor.a > 0.0)
        {
            half3 reflectionDirection = reflect(-viewDir, finalNormalsWS);
            half reflectionMip = _PGRReflectionMip;
            half specularExponent = _Shininess;
            half cavity = 1.0;
            half glossMask = lightmapTex.b;
            half metallicMask = lerp(1.0, smoothstep(0.10, 0.72, lightmapTex.b), _PGRMetallicMaskStrength);
            if (_PGRReflectionMaskStrength > 0.0)
            {
                half4 mask = _PGRReflectionMask.Sample(pgr_linear_clamp_sampler, newUVs);
                // The outfit map separates rough white panels (R) from reflective trim (G).
                half coverage = smoothstep(0.12, 0.68, mask.g) * mask.a;
                reflectionMip = max(0.0, reflectionMip + (mask.r - 0.45) * 3.0 * _PGRReflectionMaskStrength);
                specularExponent *= lerp(1.0, lerp(1.7, 0.58, mask.r), _PGRReflectionMaskStrength);
                // The packed occlusion keeps seams and recessed hardware from reflecting like exposed bevels.
                cavity = lerp(1.0, lerp(0.74, 1.0, mask.b), _PGRReflectionMaskStrength);
                glossMask = lerp(glossMask, coverage, _PGRReflectionMaskStrength);
                metallicMask = lerp(metallicMask, coverage, _PGRReflectionMaskStrength);
            }

            half3 reflected = UNITY_SAMPLE_TEXCUBE_LOD(_PGRReflectionCube, reflectionDirection, reflectionMip).rgb;
            half viewFacing = saturate(dot(finalNormalsWS, viewDir));
            half grazing = pow(1.0 - viewFacing, 5.0);
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half3 halfDirection = normalize(viewDir + keyDirection);
            half facingLight = saturate(dot(finalNormalsWS, keyDirection));
            half highlight = pow(saturate(dot(finalNormalsWS, halfDirection)), specularExponent)
                * smoothstep(0.0, 0.35, facingLight) * SHADOW_ATTENUATION(i);
            half3 gloss = (reflected * lerp(0.22, 0.50, grazing) + highlight * 0.38) * lerp(0.2, 1.0, NdotL_buf);
            half metallic = _PGRMetallic * metallicMask;
            half3 diffuseSurface = finalColor.rgb + gloss * _PGRReflectionColor.rgb * _PGRReflectionColor.a * glossMask;
            // Preserve the studio cubemap's bright bands and the dark gaps between them.
            half3 studioBands = smoothstep(0.08, 0.72, reflected);
            half3 reflectionTint = lerp(finalDiffuse * _PGRReflectionColor.rgb, 0.94, grazing * 0.56);
            half3 metalSurface = reflectionTint
                * (0.105 + studioBands * 1.37 + highlight * _PGRReflectionColor.a * 0.84);
            finalColor.rgb = lerp(finalColor.rgb, lerp(diffuseSurface, metalSurface, metallic),
                _PGRSceneSpecular) * cavity;
        }

        half hairLight = NdotL_buf;
        if (_PGRHairRamp.x > 0.0)
        {
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half rampU = dot(finalNormalsWS, keyDirection) * 0.5 + 0.5;
            half shadowMask = lerp(lightmapTex.g, mainTex.a, _PGRHairRamp.w);
            half strandLight = rampU + (shadowMask - 0.35) * 0.55;
            hairLight = smoothstep(_PGRHairRamp.z - 0.12, _PGRHairRamp.z + 0.12, strandLight);
            half3 ramp = _PGRFaceRamp.Sample(pgr_linear_clamp_sampler, half2(strandLight, 0.5)).rgb;
            finalColor.rgb *= lerp(1.0, ramp * _PGRHairRamp.y, _PGRHairRamp.x);
            finalColor.rgb *= lerp(0.92, 1.05, hairLight);
        }

        if (_PGRHairStrandLighting.x > 0.0)
        {
            // Some variants author strand shadows in the diffuse alpha instead of HEAO.G.
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half facing = dot(finalNormalsWS, keyDirection) * 0.5 + 0.5;
            half strandMask = saturate(lerp(lightmapTex.g, mainTex.a, _PGRHairRamp.w));
            half strandLevel = (facing + strandMask * 1.24 - 0.11) * 0.5;
            half width = max(_PGRHairStrandLighting.w, fwidth(strandLevel));
            half threshold = _PGRHairStrandLighting.z;
            hairLight = smoothstep(threshold - width, threshold + width, strandLevel);
            half ridge = 0.68 * smoothstep(0.10, 0.46, strandMask) +
                         0.32 * smoothstep(0.35, 0.76, strandMask);
            half shadow = (1.0 - ridge) * lerp(1.0, 0.53, hairLight);
            half lift = ridge * lerp(0.38, 1.0, hairLight);
            finalColor.rgb *= 1.0 + lift * _PGRHairStrandLighting.y - shadow * _PGRHairStrandLighting.x;
        }

        if (_PGRMatCapStrength > 0.0)
        {
            half3 viewNormal = mul((half3x3)UNITY_MATRIX_V, finalNormalsWS);
            viewNormal.y = lerp(viewNormal.y, finalNormalsWS.y, _PGRMatCapParams.x);
            viewNormal = normalize(viewNormal);
            half3 matCap = _PGRMatCap.Sample(pgr_linear_clamp_sampler, viewNormal.xy * 0.5 + 0.5).rgb;
            if (_PGRHairRamp.x > 0.0 || _PGRMatCapParams.w > 0.0)
            {
                half mask = lerp(1.0, lightmapTex.r, _PGRMatCapParams.y);
                half shadow = lerp(1.0 - _PGRMatCapParams.z, 1.0, hairLight);
                finalColor.rgb += matCap * (mask * shadow * _PGRMatCapStrength);
            }
            else
                finalColor.rgb += finalDiffuse * matCap * (_PGRMatCapStrength * lerp(0.40, 1.0, NdotL_buf));
            half core = smoothstep(0.055, 0.27, finalDiffuse.r - finalDiffuse.b)
                * smoothstep(0.11, 0.52, finalDiffuse.r);
            finalColor.rgb += _PGRMatCapEmission.rgb * (_PGRMatCapEmission.a * core * (0.82 + 0.18 * matCap.r));
        }

        if (_PGRHairSheen.a > 0.0)
        {
            half3 normal = normalize(finalNormalsWS);
            half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
            half3 sheenDirection = normalize(viewDir + keyDirection * 0.45);
            half3 strandAxis = normalize(half3(0.0, 1.0, 0.0) + (0.12 - normal.y) * normal);
            // The diffuse alpha marks the lit strand shapes and breaks up the reflection band.
            half strandMask = smoothstep(0.30, 0.405, mainTex.a);
            half alongStrand = dot(strandAxis, sheenDirection) + lerp(0.06, 0.21, strandMask);
            half sheen = exp2(-78.0 * alongStrand * alongStrand) * smoothstep(0.43, 0.85, dot(normal, sheenDirection)) * strandMask;
            // The fringe light map carries painted highlight shapes in blue.
            // Keep those shapes anchored to the hair as the head turns.
            if (_PGRHairHighlightMask > 0.0)
            {
                half2 highlightUv = lerp(i.uv.zw, lightMapUv, _PGRHairHighlightChannels.w);
                half3 highlightMap = _LightMapTex.Sample(sampler_LightMapTex, highlightUv).rgb;
                half tuft = dot(highlightMap, _PGRHairHighlightChannels.xyz);
                if (_PGRHairRamp.w > 0.5 && _PGRHairStrandLighting.x > 0.0)
                    tuft = saturate(tuft * 3.4);
                half shade = lerp(0.38, 0.29, _PGRHairHighlightChannels.w);
                half painted = tuft * lerp(shade, 1.0, smoothstep(-0.20, 0.60, dot(normal, keyDirection)));
                sheen = lerp(sheen, painted, _PGRHairHighlightMask);
            }
            finalColor.rgb += _PGRHairSheen.rgb * (_PGRHairSheen.a * sheen);
        }
        finalColor.rgb += finalDiffuse * _PGRHairEmission.rgb * (_PGRHairEmission.a * lightmapTex.a);
        if (_PGRHairPearlTip > 0.0)
        {
            half tip = smoothstep(0.22, 0.88, lightmapTex.a);
            half3 pearl = lerp(mainTex.rgb, dot(mainTex.rgb, half3(0.299, 0.587, 0.114))
                * half3(1.18, 1.01, 1.08), tip * 0.60);
            finalColor.rgb += pearl * (_PGRHairPearlTip * tip);
        }

        // apply emission
        finalColor.xyz = (_EmissionType != 0 && lightmapTex.g < 0.95) ? finalColor.xyz + emission.xyz : 
                                                                        lerp(finalColor, emission, emissionFactor).xyz;

        if(_UseWeapon != 0.0){
            // apply pattern
            finalColor.xyz += max((_UsePattern != 0.0) ? weaponPattern : 0.0, pow(dissolve.y, 2.0) * _WeaponPatternColor * 2);

            // apply scan line
            finalColor.xyz += scanLine;
        }

        /* END OF COLOR CREATION */
    }

    if (_HairHETStrength > 0.0)
    {
        vector<fixed, 4> hairHET = _HairHETTex.Sample(pgr_linear_clamp_sampler, newUVs);
        half3 litHairHET = hairHET.rgb * _HairHETTint.rgb * lerp(1.0, environmentLighting.rgb, _EnvironmentLightingStrength);
        finalColor.xyz = lerp(finalColor.xyz, litHairHET, hairHET.a * _HairHETStrength);
    }
    if (_PGRFringeTransparency > 0.0)
    {
        half eyeMask = _PGRFringeEyeMask.Sample(pgr_linear_clamp_sampler, i.screenPos.xy / i.screenPos.w).r;
        half transmission = lerp(lightmapTex.r, 1.0, _PGRHairContrast.z);
        finalColor.a = 1.0 - _PGRFringeTransparency * transmission * eyeMask;
    }

    if (_PGRHairContrast.y > 0.0)
    {
        half peak = max(finalColor.r, max(finalColor.g, finalColor.b));
        half excess = max(0.0, peak - 0.70);
        half compressed = excess / (1.0 + _PGRHairContrast.y * excess);
        finalColor.rgb *= 1.0 - (excess - compressed) / max(peak, 0.70);
    }

    if (_PGRSurfaceLighting.x > 0.0)
    {
        half3 normal = normalize(finalNormalsWS);
        half3 keyDirection = normalize(lightDir.xyz - i.vertexWS.xyz * lightDir.w);
        half facing = dot(normal, keyDirection);
        half keyVisibility = SHADOW_ATTENUATION(i);
        // Shape the existing toon ramp and keep a fill floor inside cast shadows.
        half form = smoothstep(0.12, 0.88, facing * 0.5 + 0.5);
        finalColor.rgb *= (1.0 + _PGRSurfaceLighting.x * (form - 0.64));
        finalColor.rgb *= lerp(1.0, keyVisibility, _PGRSurfaceLighting.y * form);

        half3 halfDirection = normalize(viewDir + keyDirection);
        half gloss = pow(saturate(dot(normal, halfDirection)), _PGRSurfaceLighting.w);
        half grazing = 1.0 - saturate(dot(normal, viewDir));
        half rim = smoothstep(0.48, 0.90, grazing) * smoothstep(-0.25, 0.35, facing) * 0.24;
        half3 sheenColor = lerp(saturate(environmentLighting.rgb), half3(0.68, 0.77, 0.90), 0.32);
        half highlightMask = lerp(1.0, saturate(lightmapTex.b), _PGRHighlightMaskStrength);
        finalColor.rgb += (gloss * smoothstep(-0.08, 0.5, facing) * keyVisibility * highlightMask + rim)
            * _PGRSurfaceLighting.z * _PGRSceneSpecular * sheenColor;
    }

    /* FRESNEL CREATION */

    /*----------------------------------------------------/
    u_xlat42 = dot(u_xlat1.xyz, u_xlat1.xyz);
    u_xlat42 = inversesqrt(u_xlat42);
    u_xlat2.xzw = vec3(u_xlat42) * u_xlat1.xyz;  
    u_xlat42 = dot(u_xlat5.xyz, u_xlat2.xzw);
    u_xlat42 = clamp(u_xlat42, 0.0, 1.0);
    u_xlat42 = (-u_xlat42) + 1.0;
    u_xlat42 = max(u_xlat42, 9.99999975e-05);
    u_xlat42 = log2(u_xlat42);
    u_xlat42 = u_xlat42 * _HitColorFresnelPower;
    u_xlat42 = exp2(u_xlat42);
    /----------------------------------------------------*/
    vector<half, 3> fresnel = rsqrt(dot(finalNormalsWS, finalNormalsWS));
    fresnel *= finalNormalsWS;

    // NdotV
    half NdotV = 1.0 - saturate(dot(fresnel, viewDir));
    NdotV = max(NdotV, 9.99999975e-05);
    NdotV = pow(NdotV, _HitColorFresnelPower);

    /*----------------------------------------------------/
    u_xlat2.xzw = max(_ElementRimColor.xyz, _HitColor.xyz);
    u_xlat2.xzw = vec3(u_xlat42) * u_xlat2.xzw;
    u_xlat0.xyz = u_xlat2.xzw * vec3(vec3(_HitColorScaler, _HitColorScaler, _HitColorScaler)) + u_xlat0.xyz;
    
    for now, idk what u_xlat0 could be
    /----------------------------------------------------*/
    //fresnel = max(_ElementRimColor.xyz, _HitColor.xyz) * NdotV.xxx * _HitColorScaler;
    fresnel = _HitColor.xyz * NdotV.xxx * _HitColorScaler;

    /* END OF FRESNEL */


    /* RIM LIGHT CREATION */

    half rimLight = calculateRimLight(i.normal, i.screenPos, _RimLightIntensity, 
                                      _RimLightThickness, 1.0 - litFactor);

    // rim light mustn't appear in backfaces
    rimLight *= frontFacing;

    /* END OF RIM LIGHT */

    
    /* COLOR CREATION */

    // apply fresnel
    finalColor.xyz += (_UseFresnel != 0.0) ? fresnel : 0.0;

    // apply rim light
    finalColor.xyz = (_RimLightType != 0) ? ColorDodge(rimLight, finalColor.xyz) : finalColor.xyz + rimLight;

    finalColor.rgb *= _PGRSceneAmbientGain;
    if (_PGRSceneGrade.a > 0.0)
        finalColor.rgb = ApplyLobbyGrade(finalColor.rgb);

    // apply fog
    UNITY_APPLY_FOG(i.fogCoord, finalColor);

    /* END OF COLOR CREATION */


    /* DEBUGGING */

    if(_ReturnDiffuseRGB != 0){ return vector<fixed, 4>(mainTex.xyz, 1.0); }
    if(_ReturnDiffuseA != 0){ return vector<fixed, 4>(mainTex.www, 1.0); }
    if(_ReturnLightmapR != 0){ return vector<fixed, 4>(lightmapTex.xxx, 1.0); }
    if(_ReturnLightmapG != 0){ return vector<fixed, 4>(lightmapTex.yyy, 1.0); }
    if(_ReturnLightmapB != 0){ return vector<fixed, 4>(lightmapTex.zzz, 1.0); }
    if(_ReturnLightmapA != 0){ return vector<fixed, 4>(lightmapTex.www, 1.0); }
    if(_ReturnNormalMap != 0){ return vector<fixed, 4>(bumpmapTex.xyz, 1.0); }
    if(_ReturnTextureLineMap != 0){ return vector<fixed, 4>(bumpmapTex.zzz, 1.0); }
    if(_ReturnVertexColorR != 0){ return vector<fixed, 4>(i.vertexcol.xxx, 1.0); }
    if(_ReturnVertexColorG != 0){ return vector<fixed, 4>(i.vertexcol.yyy, 1.0); }
    if(_ReturnVertexColorB != 0){ return vector<fixed, 4>(i.vertexcol.zzz, 1.0); }
    if(_ReturnVertexColorA != 0){ return vector<fixed, 4>(i.vertexcol.www, 1.0); }
    if(_ReturnRimLight != 0){ return vector<fixed, 4>(rimLight.xxx, 1.0); }
    if(_ReturnNormals != 0){ return vector<fixed, 4>(finalNormalsWS, 1.0); }
    if(_ReturnRawNormals != 0){ return vector<fixed, 4>(rawNormalsWS, 1.0); }
    if(_ReturnTangents != 0){ return i.tangent; }
    if(_ReturnMetal != 0){ return metal; }
    if(_ReturnEmissionFactor != 0){ return emissionFactor; }
    if(_ReturnForwardVector != 0){ return vector<fixed, 4>(headForward, 1.0); }
    if(_ReturnRightVector != 0){ return vector<fixed, 4>(headRight, 1.0); }

    /* END OF DEBUGGING */

    return finalColor;
}
