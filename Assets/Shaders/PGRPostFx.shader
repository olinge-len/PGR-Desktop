Shader "PGRDesktop/PostFx"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BloomTex ("Bloom", 2D) = "black" {}
        _WideBloomTex ("Wide Bloom", 2D) = "black" {}
        _Threshold ("Bloom Threshold", Range(0, 2)) = 0.75
        _BloomIntensity ("Bloom Intensity", Range(0, 3)) = 0.55
        _WideBloomIntensity ("Wide Bloom Intensity", Range(0, 2)) = 0
        _Contrast ("Contrast", Range(0.5, 2)) = 1.08
        _Saturation ("Saturation", Range(0, 2)) = 1.18
        _Brightness ("Brightness", Range(0.5, 2)) = 1.02
        _Vignette ("Vignette", Range(0, 1)) = 0.22
        _LinearToSrgb ("Linear To sRGB", Float) = 1
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        // Pass 0: bright pass + 25 tap blur into the half resolution buffer.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Threshold;
            float _CharacterBloomEnabled;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 fragBright(v2f i) : SV_Target
            {
                float2 texel = _MainTex_TexelSize.xy;
                float3 color = 0;
                float weight = 0;
                [unroll]
                for (int y = -2; y <= 2; y++)
                {
                    [unroll]
                    for (int x = -2; x <= 2; x++)
                    {
                        float2 offset = float2(x, y) * texel * 1.5;
                        float4 sampleColor = tex2D(_MainTex, i.uv + offset);
                        float luminance = dot(sampleColor.rgb, float3(0.299, 0.587, 0.114));
                        float bright = saturate(luminance - _Threshold);
                        bright *= 1.0 - _CharacterBloomEnabled * 0.85 * saturate((sampleColor.a - 1.0) * 5.0);
                        float w = exp(-(x * x + y * y) / 4.0);
                        color += sampleColor.rgb * bright * w;
                        weight += w;
                    }
                }

                return fixed4(color / max(weight, 0.0001), 1);
            }
            ENDCG
        }

        // Pass 1: composite source + bloom, then colour grade.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BloomTex;
            sampler2D _WideBloomTex;
            sampler2D _CharacterNarrowBloomTex;
            sampler2D _CharacterWideBloomTex;
            float _CharacterBloomEnabled;
            float _BloomIntensity;
            float _WideBloomIntensity;
            float _Contrast;
            float _Saturation;
            float _Brightness;
            float _Vignette;
            float _LinearToSrgb;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 fragComposite(v2f i) : SV_Target
            {
                float4 source = tex2D(_MainTex, i.uv);
                float3 bloom = tex2D(_BloomTex, i.uv).rgb;
                float3 color = source.rgb + bloom * _BloomIntensity;
                if (_WideBloomIntensity > 0.0)
                {
                    color += tex2D(_WideBloomTex, i.uv).rgb * float3(0.72, 0.89, 1.0) * _WideBloomIntensity;
                }
                if (_CharacterBloomEnabled > 0.0)
                {
                    float3 halo = tex2D(_CharacterNarrowBloomTex, i.uv).rgb * 0.32 +
                                  tex2D(_CharacterWideBloomTex, i.uv).rgb * 0.78;
                    // Retain detail in lit surfaces while the halo can still spill into the scenery.
                    color += halo * (1.0 - saturate(color) * 0.86);
                }

                color = (color - 0.5) * _Contrast + 0.5;
                float luminance = dot(color, float3(0.299, 0.587, 0.114));
                color = lerp(luminance.xxx, color, _Saturation);
                color *= _Brightness;

                float2 offset = i.uv - 0.5;
                color *= saturate(1.0 - dot(offset, offset) * _Vignette * 4.0);
                color = saturate(color);

                // The project uses linear colour space; the composite writes straight to the sRGB
                // backbuffer, so encode the result or everything renders dark.
                if (_LinearToSrgb > 0.5)
                {
                    color = LinearToGammaSpace(color);
                }

                return fixed4(color, max(_CharacterBloomEnabled, saturate(source.a)));
            }
            ENDCG
        }

        // Pass 2: separable blur for the low-resolution light halo.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _BlurStep;

            half4 fragBlur(v2f_img i) : SV_Target
            {
                float2 stepUV = _MainTex_TexelSize.xy * _BlurStep.xy;
                // A radius-nine Gaussian with adjacent texels paired by bilinear filtering.
                half4 color = tex2D(_MainTex, i.uv) * 0.10381;
                color += (tex2D(_MainTex, i.uv + 1.47537 * stepUV) + tex2D(_MainTex, i.uv - 1.47537 * stepUV)) * 0.19147;
                color += (tex2D(_MainTex, i.uv + 3.44272 * stepUV) + tex2D(_MainTex, i.uv - 3.44272 * stepUV)) * 0.13857;
                color += (tex2D(_MainTex, i.uv + 5.41057 * stepUV) + tex2D(_MainTex, i.uv - 5.41057 * stepUV)) * 0.07742;
                color += (tex2D(_MainTex, i.uv + 7.37916 * stepUV) + tex2D(_MainTex, i.uv - 7.37916 * stepUV)) * 0.03340;
                color += (tex2D(_MainTex, i.uv + 9.0 * stepUV) + tex2D(_MainTex, i.uv - 9.0 * stepUV)) * 0.00724;
                return color;
            }
            ENDCG
        }

        // Pass 3: initialize the shared alpha channel before rendering the near camera.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragScene
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            half4 fragScene(v2f_img i) : SV_Target
            {
                return half4(tex2D(_MainTex, i.uv).rgb, 1);
            }
            ENDCG
        }

        // Pass 4: extract only the near-camera material bloom at quarter resolution.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragCharacter
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _CharacterBloomThreshold;

            half4 fragCharacter(v2f_img i) : SV_Target
            {
                float3 emission = 0;
                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float4 source = tex2D(_MainTex, i.uv + float2(x, y) * _MainTex_TexelSize.xy * 1.4);
                        float3 color = min(source.rgb, 1.5);
                        float value = dot(color, float3(0.299, 0.587, 0.114));
                        float mask = clamp(source.a - 1.0, 0.0, 2.0);
                        emission += color * saturate(value - _CharacterBloomThreshold) * mask;
                    }
                }
                return half4(emission / 9.0, 1);
            }
            ENDCG
        }

        // Pass 5: user adjustments on the finished 3D image, before the overlay canvas.
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment fragUserFilter
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _UserTone;
            float4 _UserColor;
            float4 _UserDetail;
            static const float3 Luma = float3(0.2126, 0.7152, 0.0722);

            float4 fragUserFilter(v2f_img i) : SV_Target
            {
                float4 source = tex2D(_MainTex, i.uv);
                float3 color = source.rgb;
                UNITY_BRANCH
                if (_UserDetail.x > 0.0)
                {
                    float2 stepUV = _MainTex_TexelSize.xy * 1.25;
                    float3 surround = tex2D(_MainTex, i.uv + float2(stepUV.x, 0)).rgb +
                                      tex2D(_MainTex, i.uv - float2(stepUV.x, 0)).rgb +
                                      tex2D(_MainTex, i.uv + float2(0, stepUV.y)).rgb +
                                      tex2D(_MainTex, i.uv - float2(0, stepUV.y)).rgb;
                    float edge = dot(color - surround * 0.25, Luma);
                    color += clamp(edge, -0.09, 0.09) * _UserDetail.x * 1.3;
                }

                float black = _UserTone.y;
                color = max(0.0, (color * _UserTone.x - black) / (1.0 - black));
                color *= exp2(float3(0.50, -0.05, -0.50) * _UserColor.z + float3(0.18, -0.36, 0.18) * _UserColor.w);
                color = pow(color, _UserTone.zzz);
                color = (color - 0.18) * _UserTone.w + 0.18;

                float peak = max(color.r, max(color.g, color.b));
                float floorColor = min(color.r, min(color.g, color.b));
                float chroma = saturate((peak - floorColor) / max(0.08, peak));
                float saturation = _UserColor.x * (1.0 + _UserColor.y * (1.0 - chroma) * 0.8);
                float luminance = dot(color, Luma);
                color = lerp(luminance.xxx, color, saturation);

                float2 offset = i.uv * 2.0 - 1.0;
                color *= 1.0 - smoothstep(0.17, 1.62, dot(offset, offset)) * _UserDetail.y * 0.85;
                return float4(saturate(color), source.a);
            }
            ENDCG
        }
    }

    FallBack Off
}
