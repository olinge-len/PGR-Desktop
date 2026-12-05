Shader "PGRDesktop/UI/DockGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Size ("Panel size", Vector) = (570, 144, 0, 0)
        _Pointer ("Pointer", Vector) = (0, 0, 0, 0)
        _Sheen ("Sheen", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off
        Lighting Off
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

            float4 _Size;
            float4 _Pointer;
            float4 _Sheen;

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings Vert(appdata_full input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 size = _Size.xy;
                float2 p = input.uv * size;
                float2 farEdge = size - p;
                float corner = min(p.x + farEdge.y, farEdge.x + p.y);
                float dist = min(min(min(p.x, p.y), min(farEdge.x, farEdge.y)), (corner - 16.0) * 0.707107);
                float pixel = max(fwidth(dist), 0.001);
                float stroke = max(1.0, pixel);
                float coverage = saturate(dist / pixel);
                float border = 1.0 - smoothstep(stroke * 0.65, stroke * 1.65, dist);

                float2 pointerDelta = p - _Pointer.xy;
                float reflection = _Pointer.z * (1.0 - smoothstep(8.0, max(9.0, _Pointer.w), length(pointerDelta)));
                float sweep = _Sheen.y * (1.0 - smoothstep(0.0, 32.0, abs(p.x - _Sheen.x + p.y * 0.54)));
                float topLight = pow(input.uv.y, 5.0) * (1.0 - input.uv.x * 0.65);

                half3 glass = lerp(half3(0.034, 0.070, 0.096), half3(0.088, 0.154, 0.202), input.uv.y);
                glass += half3(0.16, 0.34, 0.42) * (reflection * 0.48 + sweep * 0.4 + topLight * 0.12);
                half3 rim = lerp(half3(0.23, 0.39, 0.45), half3(0.62, 0.89, 0.94),
                    saturate(topLight * 0.46 + reflection * 0.55 + sweep * 0.43));
                half3 rgb = lerp(glass, rim, border);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                return half4(rgb, lerp(0.975, 0.86, border) * coverage * input.color.a);
            }
            ENDCG
        }
    }
}
