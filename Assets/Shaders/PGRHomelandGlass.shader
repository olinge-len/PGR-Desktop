Shader "PGRDesktop/Homeland/Glass"
{
    Properties
    {
        _MainTex ("Window Tint and Markings", 2D) = "black" {}
        _SurfaceMask ("Window Marking Mask", 2D) = "black" {}
        _Tint ("Tint", Color) = (0.45,0.65,0.83,1)
        _UseTextureAlpha ("Use Texture Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _SurfaceMask;
            half4 _Tint;
            half _UseTextureAlpha;

            half4 frag(v2f_img i) : SV_Target
            {
                half4 tint = tex2D(_MainTex, i.uv);
                half markings = tex2D(_SurfaceMask, i.uv).a;
                half3 color = tint.rgb * _Tint.rgb;
                color = lerp(max(color, _Tint.rgb * markings * 0.42), color, _UseTextureAlpha);
                return half4(color, lerp(0.022 + markings * 0.32, tint.a, _UseTextureAlpha));
            }
            ENDCG
        }
    }
}
