Shader "Soul/CourseSurface" {
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            struct v2f {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                fixed4 color : COLOR0;
                SHADOW_COORDS(2)
            };
            v2f vert(appdata_full v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                TRANSFER_SHADOW(o)
                return o;
            }
            fixed4 frag(v2f i) : SV_Target {
                float3 view = _WorldSpaceCameraPos - i.world;
                half3 n = normalize(i.normal);
                half key = saturate(dot(n, _WorldSpaceLightPos0.xyz)) * SHADOW_ATTENUATION(i);
                half3 sky = lerp(half3(.50,.54,.67), half3(.77,.84,.93), n.y * .5 + .5);
                half rim = pow(1 - saturate(dot(n, normalize(view))), 4);
                half3 lit = i.color.rgb * (sky + half3(.49,.414,.30) * key);
                lit += rim * half3(.05,.08,.10);
                lit = lerp(i.color.rgb, lit, i.color.a);
                float fog = 1 - exp(-max(0, length(view) - 28) * .009);
                half3 col = lerp(lit, half3(.78,.90,.98), fog);
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return fixed4(col, 1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
