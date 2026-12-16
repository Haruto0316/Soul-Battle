Shader "Soul/ScopeLens"
{
    Properties
    {
        _MainTex ("View", 2D) = "black" {}
        _Radius ("Lens radius", Float) = 0.43
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Radius;

            // Distances are measured in pixels at the HUD reference height.
            float stroke(float d, float width, float aa)
            {
                return 1 - smoothstep(width - aa, width + aa, abs(d));
            }

            float3 rgb(float3 value)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                return value;
                #else
                return GammaToLinearSpace(value);
                #endif
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 dims = _MainTex_TexelSize.zw;
                float unit = 720 / min(dims.x, dims.y);
                float aa = .65 * unit;
                float2 p = (i.pos.xy - dims * .5) * unit;
                #if !UNITY_UV_STARTS_AT_TOP
                p.y = -p.y;
                #endif
                float2 q = abs(p);
                float r = length(p);
                float d = r - _Radius * 720;
                float2 n = p / max(1, r);
                float angle = atan2(q.y, max(.001, q.x));
                float3 teal = rgb(float3(.32,.97,.91));
                float3 ink = rgb(float3(.025,.045,.075));

                // The metal housing has a knurled outer edge and four inset arcs.
                float light = saturate(.42 - n.y*.48 - n.x*.16);
                float3 steel = rgb(float3(.18,.26,.35)) * (.18 + light);
                float3 body = ink * (.55 + .4 * light);
                float ribs = smoothstep(.55,.8,cos(angle * 144));
                body += steel * (.44 + .25*ribs) * stroke(d-47, 15, aa);
                body += steel * stroke(d-33, 1.5, aa);
                body += steel * (.4 + .3 * light) * stroke(d-19, 9, aa);
                body += steel * stroke(d-8, 2, aa);
                body += steel * 1.7 * stroke(d-3, 1, aa);
                float channel = smoothstep(.63,.68,cos(angle * 4));
                body = lerp(body, ink, stroke(d-18, 5, aa)*channel);
                body += teal * (.12 + .85 * channel) * stroke(d-18, 1.3, aa);
                body += teal * .55 * stroke(d-1, .7, aa);
                float marker = stroke(angle-.7854,.012,.003) * stroke(d-19,6,aa);
                body += rgb(float3(1,.45,.18)) * marker;

                float3 glass = tex2D(_MainTex, i.uv).rgb;
                glass *= 1 - .22 * smoothstep(-120,0,d) - .45 * smoothstep(-26,0,d);
                glass += teal * .08 * smoothstep(-70,0,d);
                // Keep the centre open. Thin hash marks sit above a dark outline.
                float axis = min(q.x,q.y);
                float along = max(q.x,q.y);
                float tick = abs(frac(along / 32 + .5) - .5) * 32;
                float extent = 5 + 5*step(.5,cos(along*.09817477));
                float mark = min(axis, max(tick, axis - extent));
                float outside = smoothstep(26,28,along);
                float thick = smoothstep(165,168,along);
                glass = lerp(glass, ink, stroke(mark,1.45+thick*2,aa) * outside * .93);
                glass = lerp(glass, teal, stroke(mark,.52+thick*.35,aa) * outside * .88);
                float circle = stroke(r-19,.9,aa) * smoothstep(4,7,axis);
                glass = lerp(glass, ink, circle);
                float chevron = max(abs(p.y - q.x*.7 - 5), q.x-8);
                float aim = min(r-1,chevron);
                glass = lerp(glass, ink, stroke(aim,2.7,aa));
                glass = lerp(glass, rgb(float3(1,.32,.12)), stroke(aim,1.3,aa));
                return fixed4(lerp(glass, body, smoothstep(-aa,aa,d)),1);
            }
            ENDCG
        }
    }
}
