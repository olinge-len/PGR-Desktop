Shader "PGRDesktop/Homeland/Starfield"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            float hash(float2 p)
            {
                float3 n = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                n += dot(n, n.yzx + 33.33);
                return frac((n.x + n.y) * n.z);
            }

            half3 stars(float2 angular, float grid, float density, float brightness)
            {
                float2 coord = angular * grid;
                float2 cell = floor(coord);
                float seed = hash(cell);
                float2 center = 0.24 + 0.52 * float2(hash(cell + 17.3), hash(cell + 41.2));
                float distance = length(frac(coord) - center);
                float radius = lerp(0.026, 0.11, pow(seed, 8));
                float pixel = max(length(fwidth(coord)) * 0.45, 0.01);
                float star = (1 - smoothstep(radius, radius + pixel, distance)) * step(1 - density, seed);
                half3 tint = lerp(half3(0.28, 0.50, 1.0), half3(1.0, 0.55, 0.41), hash(cell + 3.7));
                return tint * star * min(1, radius / pixel) * brightness;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.direction);
                float2 angular = float2(atan2(ray.x, ray.z), asin(ray.y));
                float2 offset = (angular - float2(-0.37, 0.16)) * float2(5.4, 8);
                float cluster = exp(-dot(offset, offset));
                half3 color = half3(0.0007, 0.0011, 0.0021);
                color += stars(angular, 93, 0.024 + cluster * 0.42, 0.19);
                color += stars(angular + 0.25, 195, 0.018 + cluster * 0.24, 0.087);
                return half4(color, 1);
            }
            ENDCG
        }
    }
}
