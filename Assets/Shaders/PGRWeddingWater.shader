Shader "PGRDesktop/Wedding/Water"
{
    Properties
    {
        _BumpMap1 ("Large Waves", 2D) = "bump" {}
        _BumpMap2 ("Ripples", 2D) = "bump" {}
        _EnvironmentCube ("Reflection", Cube) = "" {}
        _Color ("Water Colour", Color) = (0.02,0.2,0.38,1)
        _DepthColor ("Depth", Color) = (0.02,0.09,0.19,1)
        _FresnelColor ("Fresnel Tint", Color) = (0.6,0.7,0.8,1)
        _FoamColor ("Foam", Color) = (0.7,0.8,0.9,1)
        _SpecularColor ("Glints", Color) = (1,1,1,1)
        _BumpSpeed1 ("Wave Scroll", Vector) = (0.05,0.05,0,0)
        _BumpSpeed2 ("Ripple Scroll", Vector) = (0.1,0.1,0,0)
        _BumpIntensity ("Waves, Ripples", Vector) = (0.7,0.2,0.2,1)
        _WaterLightDir ("Authored Glint Direction", Vector) = (0.3,0.7,-0.64,0)
        _Roughness ("Roughness", Float) = 0.13
        _SpecularIntensity ("Glint Strength", Float) = 0.2
        _CubeMapIntensity ("Cubemap Exposure", Float) = 0.08
        _BaseReflectFraction ("Base Reflection", Float) = 0.5
        _FoamRange ("Foam Reach", Float) = 1.5
        _FoamWidth ("Foam Width", Float) = 0.28
        _FoamTransition ("Foam Softness", Float) = 0.05
        _FogTint ("Horizon Fog", Color) = (0,0,0,0)
        _FogRange ("Fog Start and End", Vector) = (0,1600,0,0)
        _WeddingHorizon ("Aerial Perspective", Vector) = (0,0,0,0)
        _SeaDaylight ("Daylight Glint", Float) = 0
        _CubeMapSharpness ("Reflection Sharpness", Float) = 6.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler2D _BumpMap1, _BumpMap2;
            samplerCUBE _EnvironmentCube;
            float4 _BumpMap1_ST, _BumpMap2_ST, _BumpSpeed1, _BumpSpeed2, _BumpIntensity;
            float4 _Color, _DepthColor, _FresnelColor, _FoamColor, _SpecularColor, _WaterLightDir, _FogTint, _FogRange, _WeddingHorizon;
            float _Roughness, _SpecularIntensity, _CubeMapIntensity, _BaseReflectFraction, _FoamRange, _FoamWidth, _FoamTransition;
            float _SeaDaylight, _CubeMapSharpness;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float4 screen : TEXCOORD1; float eye : TEXCOORD2; float2 uv : TEXCOORD3; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.pos);
                o.eye = -UnityObjectToViewPos(v.vertex).z;
                o.uv = v.texcoord.xy;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 a = UnpackNormal(tex2D(_BumpMap1, TRANSFORM_TEX(i.uv, _BumpMap1) + _Time.y * _BumpSpeed1.xy)).xy;
                float2 b = UnpackNormal(tex2D(_BumpMap2, TRANSFORM_TEX(i.uv, _BumpMap2) - _Time.y * _BumpSpeed2.xy)).xy;
                float2 slope = a * _BumpIntensity.x + b * _BumpIntensity.y;
                // Low-frequency swells distort reflections; the second map makes
                // small bright facets rather than a blue high-contrast noise field.
                float distanceToEye = distance(_WorldSpaceCameraPos, i.world);
                float horizon = smoothstep(55.0, 560.0, distanceToEye);
                float3 normal = normalize(float3(slope.x * 0.56, 1, slope.y * 0.56));
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float edge = pow(1 - saturate(dot(normal, view)), 4);
                float3 ray = reflect(-view, normal);
                float3 reflection = texCUBElod(_EnvironmentCube, float4(ray, clamp(8 - _CubeMapSharpness + _Roughness * 4, 0, 8))).rgb;
                float depth = max(0, LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen))) - i.eye);
                float depthWeight = saturate(depth / 9);
                float foam = (1 - smoothstep(_FoamWidth, _FoamWidth + max(0.04, _FoamTransition),
                    depth / max(0.01, _FoamRange) + slope.x * 0.35)) * smoothstep(0.02, 0.15, depth);
                float3 seaFloor = lerp(float3(0.010, 0.016, 0.038), float3(0.020, 0.085, 0.105), _SeaDaylight);
                float3 deepSea = _Color.rgb * lerp(float3(0.30, 0.45, 0.34), float3(0.45, 1.00, 0.29), _SeaDaylight) + seaFloor;
                float3 color = lerp(_DepthColor.rgb * 0.42 + deepSea * 0.54, deepSea, depthWeight);
                color *= lerp(float3(0.64, 0.65, 0.75), 1.0, _SeaDaylight);
                float reflectionWeight = saturate(edge * 0.58 + _BaseReflectFraction * 0.22);
                color = lerp(color, _FresnelColor.rgb * lerp(0.085, 0.22, _SeaDaylight) +
                    reflection * (0.08 + _CubeMapIntensity), reflectionWeight);
                float3 light = normalize(_WaterLightDir.xyz);
                float3 glintNormal = normalize(float3(slope.x + b.x * 0.22, 1.0, slope.y + b.y * 0.22));
                float spec = pow(saturate(dot(glintNormal, normalize(view + light))), lerp(180, 55, _Roughness));
                // The source has a second ripple normal. Sample its shallow facets to
                // keep individual glints readable while they fade into the distance.
                float sparkle = smoothstep(0.34, 0.59, a.x * 0.40 + b.y * 0.85);
                sparkle *= (0.22 + 0.78 * saturate(dot(normalize(float3(view.x, 0, view.z)), -normalize(float3(light.x, 0, light.z)))));
                color += (spec * _SpecularIntensity + sparkle * (1 - horizon * 0.86) * lerp(0.21, 0.58, _SeaDaylight)) *
                    (_SpecularColor.rgb + float3(0.16, 0.23, 0.31));
                color = lerp(color, _FoamColor.rgb, foam * 0.4);
                color = lerp(color, _FogTint.rgb, smoothstep(_FogRange.x, _FogRange.y, i.eye) * _FogTint.a * 0.65);
                color = lerp(color, _WeddingHorizon.rgb * lerp(0.60, 0.68, _SeaDaylight),
                    horizon * _WeddingHorizon.a * 0.50);
                return float4(color, saturate(0.66 + edge * 0.25 + depthWeight * 0.18));
            }
            ENDCG
        }
    }
}
