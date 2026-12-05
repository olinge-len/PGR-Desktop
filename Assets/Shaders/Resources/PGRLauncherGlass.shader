Shader "PGRDesktop/UI/LauncherGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Backdrop ("Stage", 2D) = "black" {}
        _HasBackdrop ("Stage available", Float) = 0
        _Size ("Panel size", Vector) = (590, 746, 0, 0)
        _Pointer ("Pointer", Vector) = (0, 0, 0, 0)
        _TintDelta ("Theme color offset", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Backdrop;
            float4 _Backdrop_TexelSize;
            float _HasBackdrop;
            float4 _Size;
            float4 _Pointer;
            float4 _TintDelta;

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screen : TEXCOORD1;
                fixed4 color : COLOR;
            };

            Varyings Vert(appdata_full input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                output.screen = ComputeScreenPos(output.vertex);
                output.color = input.color;
                return output;
            }

            half3 SampleStage(float2 uv)
            {
                float2 step = _Backdrop_TexelSize.xy * 5.0;
                half3 stage = tex2D(_Backdrop, uv).rgb * 0.24;
                stage += tex2D(_Backdrop, uv + float2(step.x, 0)).rgb * 0.13;
                stage += tex2D(_Backdrop, uv - float2(step.x, 0)).rgb * 0.13;
                stage += tex2D(_Backdrop, uv + float2(0, step.y)).rgb * 0.13;
                stage += tex2D(_Backdrop, uv - float2(0, step.y)).rgb * 0.13;
                stage += tex2D(_Backdrop, uv + step).rgb * 0.06;
                stage += tex2D(_Backdrop, uv - step).rgb * 0.06;
                stage += tex2D(_Backdrop, uv + float2(-step.x, step.y)).rgb * 0.06;
                stage += tex2D(_Backdrop, uv + float2(step.x, -step.y)).rgb * 0.06;
                #ifndef UNITY_COLORSPACE_GAMMA
                    stage = LinearToGammaSpace(stage);
                #endif
                return stage;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 local = input.uv * _Size.xy;
                float2 edgeDistance = min(local, _Size.xy - local) - 1.0;
                float distance = -min(edgeDistance.x, edgeDistance.y);
                float pixel = max(0.75, fwidth(distance));
                float coverage = 1.0 - smoothstep(-pixel * 0.65, pixel * 0.65, distance);
                float rim = smoothstep(-2.2 * pixel, -0.25 * pixel, distance);
                float top = pow(input.uv.y, 7.0);
                float bottom = pow(1.0 - input.uv.y, 16.0);
                float reflection = _Pointer.z * (1.0 - smoothstep(4.0, max(5.0, _Pointer.w), length(local - _Pointer.xy)));

                half3 glass = lerp(half3(0.195, 0.16, 0.245), half3(0.32, 0.255, 0.385), input.uv.y);
                if (_HasBackdrop > 0.5)
                {
                    half3 stage = SampleStage(input.screen.xy / input.screen.w);
                    half luma = dot(stage, half3(0.2126, 0.7152, 0.0722));
                    glass += min(lerp(stage, luma.xxx, 0.76), 0.64) * half3(0.18, 0.157, 0.20);
                }
                float bevel = saturate(1.0 + distance / 8.0);
                float light = 1.0 - smoothstep(0.03, 0.33, abs(input.uv.y - 0.42 * input.uv.x - 0.53));
                glass += half3(0.26, 0.18, 0.29) * (top * 0.24 + bottom * 0.15 + reflection * 0.25 + bevel * 0.34 + light * 0.13);
                half3 edge = lerp(half3(0.43, 0.33, 0.53), half3(0.94, 0.84, 1.0),
                    saturate(top * (0.70 - 0.30 * input.uv.x) + bottom * 0.18 + reflection * 0.53));
                half grain = frac(sin(dot(floor(input.vertex.xy), float2(13.031, 79.487))) * 43758.5453) - 0.5;
                half3 color = lerp(glass + grain * 0.012, edge, rim * 0.74);
                color = saturate(color + _TintDelta.rgb * (0.31 + 0.24 * rim + 0.12 * top));
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                return half4(color, coverage * input.color.a * lerp(0.90, 0.97, rim));
            }
            ENDCG
        }
    }
}

