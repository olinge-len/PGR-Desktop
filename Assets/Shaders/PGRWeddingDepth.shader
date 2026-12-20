Shader "PGRDesktop/Wedding/Alpha Depth"
{
    Properties
    {
        _MainTex ("Cutout", 2D) = "white" {}
        _Cutoff ("Cutoff", Float) = 0.5
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry-300" "RenderType"="TransparentCutout" }
        Pass
        {
            ColorMask 0 ZWrite On Cull [_Cull]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Cutoff;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv).a - _Cutoff);
                return 0;
            }
            ENDCG
        }
    }
}
