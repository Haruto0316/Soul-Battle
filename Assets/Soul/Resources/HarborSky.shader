Shader "Soul/HarborSky" {
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }
            float noise(float2 p) {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float4 r = frac(sin(dot(i, float2(12.7, 37.3)) + float4(0,12.7,37.3,50)) * 43758.54);
                return lerp(lerp(r.x,r.y,f.x), lerp(r.z,r.w,f.x), f.y);
            }
            half4 frag(v2f i) : SV_Target {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                half3 col = lerp(half3(.86,.955,1), half3(.155,.58,.92), smoothstep(0,.60,h));
                float2 uv = d.xz / max(.04, h) * float2(1.7,3.5);
                float cloud = noise(uv)*.55 + noise(uv*2.2)*.28 + noise(uv*5)*.12 + noise(uv*14)*.05;
                float alpha = smoothstep(.53,.6,cloud) * smoothstep(.025,.12,h);
                col = lerp(col, lerp(half3(.86,.93,1),1,smoothstep(.56,.7,cloud)), alpha);
                float sun = max(0, dot(d, normalize(float3(.56,.36,1))));
                col += half3(1,.84,.5) * (.18 * pow(sun, 34) + .8 * smoothstep(.9983,.9985,sun));
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return half4(col,1);
            }
            ENDCG
        }
    }
}
