Shader "PGRDesktop/Lobby Effect"
{
    Properties
    {
        _MainTex ("Color Texture", 2D) = "white" {}
        _MainTexColor ("Texture Color", Color) = (1,1,1,1)
        _TintColor ("Tint", Color) = (1,1,1,1)
        _SecondColor ("Second Color", Color) = (1,1,1,1)
        _MainTexAlphaSelectorParams ("Alpha Channels", Vector) = (0,0,0,1)
        _IgnoreVertexAlpha ("Ignore Vertex Alpha", Float) = 0
        [HideInInspector] _IgnoreVertexRgb ("Ignore Vertex RGB", Float) = 0
        [HideInInspector] _CloudStarLayer ("Star Atlas Color Layer", Float) = 0
        _SecondTex ("Detail Texture", 2D) = "black" {}
        _SecondStrength ("Detail Strength", Float) = 0
        _FlowTex ("Flow Texture", 2D) = "gray" {}
        _FlowSpeed ("Flow Speed", Vector) = (0,0,0,0)
        _FlowStrength ("Flow Strength", Float) = 0
        _HologramFill ("Hologram Fill", Color) = (0,0,0,0)
        _HologramInk ("Hologram Ink", Float) = 0
        _RimColor ("Rim Color", Color) = (0,0,0,0)
        _RimStrength ("Rim Strength", Float) = 0
        _RimRange ("Rim Range", Range(0,1)) = 0.5
        _DissolveEdge ("Dissolve Edge", Color) = (0,0,0,0)
        _MaskTex ("Opacity Mask", 2D) = "white" {}
        _DissolutionTex ("Dissolve Texture", 2D) = "black" {}
        _DissolutionThreshold ("Dissolve Threshold", Range(0, 1)) = 1
        _DissolutionSoftness ("Dissolve Softness", Range(0.01, 1)) = 0.2
        _CustomAlpha ("Opacity", Range(0, 1)) = 1
        _EffectBrightness ("Brightness", Float) = 1
        _LuminanceTint ("Luminance Tint", Color) = (1,1,1,0)
        _MetalFlake ("Metal Flake Lighting", Float) = 0
        _OpacityScale ("Opacity Scale", Float) = 1
        [HideInInspector] _TimelineOpacity ("Timeline Opacity", Float) = 1
        _SrcBlend ("Source Blend", Float) = 5
        _DstBlend ("Destination Blend", Float) = 10
        _ZWrite ("Depth Write", Float) = 0
        _CullMode ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Cull [_CullMode]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                half4 color : COLOR;
            };

            sampler2D _MainTex, _MaskTex, _DissolutionTex, _SecondTex, _FlowTex;
            float4 _MainTex_ST, _MaskTex_ST, _DissolutionTex_ST, _SecondTex_ST, _FlowTex_ST, _FlowSpeed;
            half4 _MainTexColor, _TintColor, _SecondColor, _MainTexAlphaSelectorParams;
            half4 _HologramFill, _RimColor, _DissolveEdge, _LuminanceTint;
            half _DissolutionThreshold, _DissolutionSoftness, _CustomAlpha, _EffectBrightness, _OpacityScale, _TimelineOpacity;
            half _IgnoreVertexAlpha, _SecondStrength, _FlowStrength, _HologramInk, _RimStrength, _RimRange, _MetalFlake;
            half _IgnoreVertexRgb, _CloudStarLayer;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.view = WorldSpaceViewDir(input.position);
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 flowUv = TRANSFORM_TEX(input.uv, _FlowTex) + _FlowSpeed.xy * _Time.y;
                float2 flow = (tex2D(_FlowTex, flowUv).rg - 0.5) * _FlowStrength;
                half4 textureColor = tex2D(_MainTex, TRANSFORM_TEX(input.uv, _MainTex) + flow);
                half4 color = _MainTexColor * _TintColor * input.color;
                color.rgb = _MainTexColor.rgb * _TintColor.rgb * lerp(input.color.rgb, 1.0h, _IgnoreVertexRgb);
                color.a = _MainTexColor.a * _TintColor.a * lerp(input.color.a, 1.0h, _IgnoreVertexAlpha);
                half noise = tex2D(_DissolutionTex, TRANSFORM_TEX(input.uv, _DissolutionTex) + flow).r;
                half surface = _DissolutionThreshold - lerp(0.02h, 0.90h, noise);
                half dissolve = saturate(surface / max(0.01h, _DissolutionSoftness * 0.1h));
                half brightness = min(1.0h, _EffectBrightness) +
                    1.5h * saturate(log2(max(1.0h, _EffectBrightness)) * 0.2h);
                half opacity = saturate(dot(textureColor, _MainTexAlphaSelectorParams));
                color.rgb *= textureColor.rgb;
                if (_SecondStrength > 0.0h)
                {
                    half4 detail = tex2D(_SecondTex, TRANSFORM_TEX(input.uv, _SecondTex) - flow);
                    half amount = saturate(detail.a * _SecondColor.a * _SecondStrength);
                    color.rgb = lerp(color.rgb, detail.rgb * _SecondColor.rgb, amount);
                    opacity = max(opacity, amount);
                }
                color.rgb = lerp(color.rgb, max(Luminance(color.rgb), 0.12h) * _LuminanceTint.rgb, _LuminanceTint.a);
                color.rgb *= brightness;
                if (_MetalFlake > 0.0h)
                {
                    half3 normal = normalize(input.normal);
                    half3 eye = normalize(input.view);
                    half3 key = normalize(half3(-0.32, 0.80, 0.50));
                    half diffuse = 0.32h + 0.78h * saturate(dot(normal, key));
                    half reflection = pow(saturate(dot(normal, normalize(key + eye))), 13.0h);
                    color.rgb = _LuminanceTint.rgb * diffuse + half3(1.8, 1.67, 1.30) * reflection;
                }
                if (_HologramFill.a > 0.0h)
                {
                    // The plate texture stores the glass at half alpha and the bezel above it.
                    half bezel = smoothstep(0.53h, 0.88h, opacity);
                    color.rgb = lerp(_HologramFill.rgb, color.rgb, bezel);
                    opacity = lerp(_HologramFill.a, 0.95h, bezel);
                }
                if (_HologramInk > 0.0h)
                {
                    opacity = saturate(pow(opacity, 0.68h) * _HologramInk);
                }
                if (_RimStrength > 0.0h)
                {
                    half grazing = 1.0h - abs(dot(normalize(input.normal), normalize(input.view)));
                    half rim = smoothstep(_RimRange * 0.65h, _RimRange, grazing) * _RimStrength;
                    color.rgb += _RimColor.rgb * rim;
                    opacity *= lerp(1.0h, saturate(0.10h + rim), _RimColor.a);
                }
                half edge = (1.0h - smoothstep(0.02h, 0.16h, surface)) * _DissolveEdge.a;
                color.rgb += _DissolveEdge.rgb * edge;
                opacity = max(opacity, edge * dissolve);
                half4 mask = tex2D(_MaskTex, TRANSFORM_TEX(input.uv, _MaskTex));
                color.rgb += mask.rgb * _CloudStarLayer * 0.48h;
                // These authored wedding star-cloud atlases are additively
                // layered. Preserve the star mask but keep the dense cyan
                // knots from overpowering the blue-violet atmosphere.
                if (_CloudStarLayer > 0.5h)
                {
                    half cloudLight = Luminance(color.rgb);
                    color.rgb = lerp(color.rgb, cloudLight * half3(0.93h, 0.80h, 1.24h), 0.64h) * 0.91h;
                }
                color.a *= saturate(opacity * _OpacityScale) * _CustomAlpha * _TimelineOpacity *
                    lerp(mask.r, mask.a, _CloudStarLayer) * dissolve;
                clip(color.a - 0.001h);
                return color;
            }
            ENDCG
        }
    }
}
