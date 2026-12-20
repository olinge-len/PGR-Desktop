Shader "PGRDesktop/Wedding/Sky"
{
    Properties
    {
        _SkyCube ("Authored Sky", Cube) = "" {}
        _SkyTint ("Sky Cubemap Tint", Color) = (1,1,1,1)
        _Zenith ("Zenith", Color) = (0.3,0.4,0.6,1)
        _Horizon ("Horizon", Color) = (1,0.8,0.7,1)
        _SkyMix ("Cube Weight", Float) = 0.5
        _Brightness ("Brightness", Float) = 1
        _SunDir ("Scattering Direction", Vector) = (0,0.3,-1,0)
        _MieColor ("Scattering Tint", Color) = (1,0.8,0.5,1)
        _Mie ("Mie and Directionality", Vector) = (1,0.88,0,0)
        _WeddingHorizon ("Aerial Perspective", Vector) = (0,0,0,0)
        _CubemapFogColor ("Source Low Sky Fog Color", Color) = (0.4,0.4,0.4,1)
        _SkyAir ("Source Fog, Sky Contrast, Rayleigh", Vector) = (0,1,0,0)
        _RayleighColor ("Air Scattering Color", Color) = (0,0,0,1)
        _CloudSunColor ("Cloud Scatter Color", Color) = (1,1,1,1)
        _CloudResponse ("Cloud Scattering Intensity, Power, Daylight", Vector) = (0,0,0,0)
        [NoScaleOffset] _NightCloudTex ("Source Star Cloud", 2D) = "black" {}
        [NoScaleOffset] _NightStarsTex ("Source Milky Way Detail", 2D) = "black" {}
        _NightAtmosphere ("Night Atmosphere", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _SkyCube;
            sampler2D _NightCloudTex, _NightStarsTex;
            float4 _SkyTint, _Zenith, _Horizon, _SunDir, _Mie, _MieColor, _WeddingHorizon;
            float4 _CubemapFogColor, _SkyAir, _RayleighColor, _CloudSunColor, _CloudResponse;
            float _SkyMix, _Brightness, _NightAtmosphere;
            struct v2f { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.ray = v.vertex.xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float3 authored = texCUBE(_SkyCube, ray).rgb;
                float3 scattered = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(ray.y + 0.04), 0.47));
                float warm = pow(saturate(dot(ray, normalize(_SunDir.xyz))), lerp(4, 28, _Mie.y));
                float lowSky = exp2(-abs(ray.y) * 9.0);
                scattered += warm * _Mie.x * _MieColor.rgb * 0.065
                    + _RayleighColor.rgb * _SkyAir.w * lerp(0.055, 0.15, lowSky);
                float3 sky = lerp(scattered, authored * _SkyTint.rgb, _SkyMix) * _Brightness;
                sky *= lerp(1.0, pow(max(Luminance(sky), 0.002), 0.12), saturate(_SkyAir.z / 3.5) * 0.26);
                // Reconstruct the baked cloud volume without replacing its shape:
                // the brighter edges scatter more light than the blue openings.
                float cloudBody = smoothstep(0.12, 0.68, Luminance(authored));
                float cloudSilver = pow(cloudBody, 1.0 + _CloudResponse.y * 0.024);
                float cloudLight = saturate(_CloudResponse.x / 3.0);
                sky += cloudLight * (sky * 0.16 + _CloudSunColor.rgb * float3(1.10, 1.02, 0.90) *
                    (cloudBody * 0.102 + cloudSilver * 0.115)
                    + float3(0.026, 0.036, 0.071));
                if (_NightAtmosphere > 0.5)
                {
                    // The client's star-cloud sprites and GPU points are separate
                    // from its sky cube. Put a persistent distant layer behind the
                    // recovered sprites so the galactic band is visible on entry.
                    float longitude = frac(atan2(ray.x, -ray.z) / (2 * UNITY_PI) + 0.5);
                    float belt = ray.y - (0.20 - sin((longitude - 0.50) * 2 * UNITY_PI) * 0.20);
                    float band = exp2(-belt * belt * 28.0) * smoothstep(-0.19, 0.09, ray.y);
                    float3 clouds = tex2D(_NightCloudTex, frac(float2(longitude * 4.0 + 0.55, belt * 1.05 + 0.49))).rgb;
                    float3 starlight = tex2D(_NightStarsTex, frac(float2(longitude * 7.0 + 0.32, belt * 1.3 + 0.38))).rgb;
                    clouds = lerp(clouds, Luminance(clouds), 0.68);
                    sky += float3(0.016, 0.013, 0.032) + band *
                        (clouds * float3(0.71, 0.55, 0.94) + starlight * float3(0.43, 0.42, 0.65));
                }
                sky = lerp(sky, _CubemapFogColor.rgb * lerp(0.86, 0.24, _NightAtmosphere),
                    saturate(_SkyAir.x * _SkyAir.y) * lowSky);
                float horizon = (1.0 - smoothstep(0.005, 0.16, abs(ray.y))) * _WeddingHorizon.a;
                sky = lerp(sky, _WeddingHorizon.rgb, horizon * 0.42);
                // Rebalance the original cube, not its shape: cooler blue openings
                // and soft, nearly neutral scattering through the lit cloud bodies.
                float daylight = _CloudResponse.z * (1.0 - horizon * 0.68);
                float blueOpening = smoothstep(0.012, 0.17, authored.b - authored.r);
                float cloudMass = cloudBody * (1.0 - blueOpening * 0.82);
                sky = lerp(sky, sky * float3(0.94, 0.98, 1.09), daylight * blueOpening);
                sky = lerp(sky, sky * 0.85 + float3(0.28, 0.232, 0.194), daylight * cloudMass);
                return float4(sky, 1);
            }
            ENDCG
        }
    }
}
