Shader "Soul/Energy"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct LineVertex { float4 pos : SV_POSITION; fixed4 tint : COLOR; };
            LineVertex vert(appdata_full v)
            {
                LineVertex o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.tint = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.tint.rgb = GammaToLinearSpace(o.tint.rgb);
                #endif
                return o;
            }
            fixed4 frag(LineVertex i) : SV_Target { return i.tint; }
            ENDCG
        }
    }
}
