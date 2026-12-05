Shader "PGRDesktop/Homeland/Atmosphere"
{
    Properties
    {
        _SunDirection ("Sun Direction", Vector) = (-0.92,0.53,-0.21,0)
        _AtmosphereColor ("Atmosphere", Color) = (0.60,0.76466,1,1)
        _SunlitColor ("Sunlit Atmosphere", Color) = (0.84434,0.95263,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Cull Front
            ZWrite Off
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float3 _SunDirection;
            half4 _AtmosphereColor, _SunlitColor;

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 center : TEXCOORD1;
                float radius : TEXCOORD2;
            };

            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.center = unity_ObjectToWorld._m03_m13_m23;
                o.radius = length(o.world - o.center);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.world - _WorldSpaceCameraPos);
                float3 toCenter = i.center - _WorldSpaceCameraPos;
                float3 tangent = dot(toCenter, ray) * ray - toCenter;
                // The authored shell is 10% larger than the solid sphere.
                float height = length(tangent) / i.radius * 1.1 - 1.0;
                height = max(0, height);
                float shellFade = 1.0 - smoothstep(0.055, 0.10, height);
                float sun = dot(normalize(tangent), normalize(_SunDirection));
                float lit = smoothstep(0.08, 0.76, sun);
                half3 glow = _AtmosphereColor.rgb * exp(-height * 40.0) * lerp(0.42, 0.17, lit);
                glow += _SunlitColor.rgb * exp(-height * 31.0) * lit * 1.23;
                return half4(glow * shellFade, 0);
            }
            ENDCG
        }
    }
}
