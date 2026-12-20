Shader "PGRDesktop/CharacterOverlay"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _MaskTex ("Surface Mask", 2D) = "white" {}
        _MaskStrength ("Surface Mask Strength", Range(0,1)) = 0
        _EyeFinish ("Eye Clarity, AO Floor, Highlight, Masked Catchlight", Vector) = (0,0,0,0)
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Tint", Color) = (0.6,0.62,0.7,1)
        _LightColorIntensity ("Light Intensity", Range(0,2)) = 1
        _AlphaBoost ("Alpha Boost", Range(0,4)) = 1
        _AlphaHighlight ("Alpha Highlight", Range(0,1)) = 0
        _ShadowFill ("Shadow Fill", Range(0,0.05)) = 0
        _HETTex ("Highlight", 2D) = "black" {}
        _HETStrength ("Highlight Strength", Range(0,2)) = 0
        _HETMatcap ("Highlight Uses View Normal", Float) = 0
        _Opaque ("Opaque", Float) = 0
        _SrcBlend ("Source Blend", Float) = 5
        _DstBlend ("Destination Blend", Float) = 10
        _ZWrite ("Depth Write", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;
            sampler2D _MaskTex;
            sampler2D _HETTex;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _ShadowColor;
            float _LightColorIntensity;
            float _AlphaBoost;
            float _AlphaHighlight;
            float _ShadowFill;
            float _HETStrength;
            float _HETMatcap;
            float _Opaque;
            float _MaskStrength;
            float4 _EyeFinish;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float NdotL = dot(normalize(i.normal), normalize(_WorldSpaceLightPos0.xyz));
                float halfLambert = NdotL * 0.5 + 0.5;
                float4 mask = tex2D(_MaskTex, i.uv);
                float ao = mask.g;
                halfLambert *= lerp(1.0, lerp(ao, max(ao, 0.58), _EyeFinish.y), _MaskStrength);
                float3 tint = lerp(_ShadowColor.rgb, float3(1, 1, 1), saturate(halfLambert * _LightColorIntensity));
                if (_Opaque <= 0.5)
                {
                    tex.rgb *= tint;
                }
                else
                {
                    tex.rgb *= lerp(1.0, tint, _MaskStrength);
                }
                float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, normalize(i.normal));
                float2 hetUv = _HETMatcap > 0.5 ? viewNormal.xy * 0.5 + 0.5 : i.uv;
                tex.rgb += tex2D(_HETTex, hetUv).rgb * _HETStrength;
                tex.rgb += tex.a * _AlphaHighlight;
                tex.rgb = lerp(tex.rgb, 1.0, _ShadowFill);
                if (_EyeFinish.x > 0.0)
                {
                    float luminance = dot(tex.rgb, float3(0.2126, 0.7152, 0.0722));
                    float chroma = max(tex.r, max(tex.g, tex.b)) - min(tex.r, min(tex.g, tex.b));
                    float iris = smoothstep(0.045, 0.21, chroma) * smoothstep(0.08, 0.34, luminance);
                    tex.rgb *= 1.0 + iris * _EyeFinish.x;
                    tex.rgb += smoothstep(0.67, 0.93, luminance) * (1.0 - iris) * _EyeFinish.z;
                    tex.rgb += mask.a * _EyeFinish.w;
                }
                tex.a = _Opaque > 0.5 ? 1.0 : saturate(tex.a * _AlphaBoost);
                return tex;
            }
            ENDCG
        }
    }

    FallBack Off
}
