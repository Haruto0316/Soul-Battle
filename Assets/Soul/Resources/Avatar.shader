Shader "Soul/Avatar" {
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            Name "Contour"
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(appdata_full v) : SV_POSITION {
                float3 world = mul(unity_ObjectToWorld,v.vertex).xyz;
                float size = clamp(distance(world,_WorldSpaceCameraPos)*.00082,.0011,.0033);
                float3 n = UnityObjectToWorldNormal(v.normal);
                return UnityWorldToClipPos(world + n * size);
            }
            fixed4 frag() : SV_Target {
                return fixed4(.017,.014,.042,1);
            }
            ENDCG
        }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                float4 color : COLOR0;
            };
            v2f vert(appdata_full v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.local = v.vertex.xyz;
                o.color = v.color;
                return o;
            }
            float ink(float d, float aa) { return smoothstep(-aa,aa,d); }
            float spot(float2 p, float2 centre, float2 size) {
                float2 v = (p-centre)/size;
                return saturate(1-dot(v,v));
            }
            // Work in millimetres on the curved face. Antialias lines at the
            // current pixel footprint so they also read in the full body view.
            float3 portrait(float3 skin, float2 xy, float variant, float aa) {
                float2 p = float2(abs(xy.x),xy.y);
                float3 dark = float3(.14,.08,.15);
                float3 rose = float3(.87,.36,.38);
                float amber = step(.5,variant)*(1-step(1.5,variant));
                float u = (p.x-48)/34;
                float y = p.y + 5 - 3*u;
                float upper = 13-11*u*u-3*amber;
                float lower = -18+16*u*u+2*amber;
                float eye = min(upper-y,y-lower);
                float shadow = smoothstep(0,1,saturate((y+5)*.055));
                float blush = spot(p,float2(63,-36),float2(36,17));
                skin = lerp(skin,rose,blush*blush*.205);
                skin = lerp(skin,rose,.22*spot(p,float2(43,10),float2(43,18)));
                float3 white = lerp(float3(1,.986,.98),float3(.74,.67,.77),shadow);
                float2 q = float2(p.x-45,y+2+2*u);
                float r = length(q/float2(17.8,19.5));
                float3 jewel = lerp(float3(.025,.65,.83),float3(1,.50,.09),amber);
                if (variant>1.5) jewel = float3(.60,.44,.98);
                float3 iris = lerp(dark,jewel,(1-smoothstep(-16,8,q.y)));
                iris += float3(.24,.29,.17)*spot(q,float2(0,-14),float2(15,7));
                iris = lerp(iris,dark,ink((r-.86)*17,aa));
                iris = lerp(iris,dark,ink(6-length(q*float2(1,.7)),aa));
                iris += .21*spot(q,float2(-9,-8),float2(4,4));
                iris += .68*spot(q,float2(7,-10),float2(3,3));
                float2 shine = float2((p.x-45)*sign(xy.x),q.y);
                iris = lerp(iris,1,ink(3.5-length(shine-float2(6,5)),aa));
                iris = lerp(iris,1,ink(1.8-length(shine-float2(-8,1)),aa));
                white = lerp(white,iris,ink((1-r)*17,aa));
                skin = lerp(skin,white,ink(eye,aa));
                float lash = min(upper+4+2*u-y,min(y-upper+1.6,35-abs(p.x-48)));
                float wing = min(8-abs(p.x-83),3.8-.29*(p.x-77)-abs(y-4-.53*(p.x-80)));
                float under = min(.85-abs(y-lower),min(p.x-52,82-p.x));
                skin = lerp(skin,dark,ink(max(max(lash,wing),under),aa));
                float brow = 33-6*u*u+3*amber*u;
                skin = lerp(skin,dark,.86*ink(2.1-1.95*u*u-abs(p.y-brow),aa));
                skin = lerp(skin,rose,.53*spot(xy,float2(-1,-44),float2(3,2.3)));
                skin += .11*spot(xy,float2(1,-39),float2(3,4));
                float smile = 1.08-.003*p.x*p.x-abs(p.y+72-.006*p.x*p.x);
                skin = lerp(skin,float3(.41,.16,.21),ink(smile,aa));
                skin += .095*spot(p,float2(0,-77),float2(9,2));
                if (variant>1.5) {
                    float frame = 1.29-abs(length((p-float2(47,-9))*float2(.81,1))-31);
                    float bridge = min(1.31-abs(p.y+4+.045*p.x*p.x),11-p.x);
                    skin = lerp(skin,dark,ink(max(frame,bridge),aa));
                }
                return skin;
            }
            fixed4 frag(v2f i) : SV_Target {
                float3 n = normalize(i.normal);
                float3 view = _WorldSpaceCameraPos-i.world;
                float3 v = normalize(view);
                float3 l = normalize(_WorldSpaceLightPos0.xyz + float3(.2,.55,.18));
                float light = dot(n,l);
                float rim = 1-saturate(dot(n,v));
                float edge = smoothstep(.64,.91,rim);
                float tag = round(i.color.a*255);
                float3 base = i.color.rgb;
                float3 c = base;
                float aa = clamp(fwidth(i.local.y)*650,.32,4);
                if (tag>0 && tag<80) {
                    float k = smoothstep(-.42,.12,light+.39*dot(n,v));
                    c = base * lerp(float3(.89,.68,.75),float3(1.02,1,1),k);
                    if (tag<40 && i.local.z>.048) {
                        c *= lerp(float3(1,1,1),float3(.91,.73,.77),smoothstep(.016,.06,i.local.y));
                        c = portrait(c,i.local.xy*1000,tag-32,aa);
                    }
                } else if (tag>80) {
                    float diffuse = .47*saturate(light*.5+.5)+.53*smoothstep(-.07,.1,light);
                    c *= lerp(float3(.53,.54,.74),float3(1.14,1.11,1.12),diffuse);
                    if (tag<130) {
                        // Keep the lightest hair swatches from clipping to white.
                        c *= 1-.115*smoothstep(.52,.92,base.g);
                        float band = i.local.y+.024*rim+.015*n.y+.005*sin(112*i.local.x+34*i.local.y);
                        float shine = 1-smoothstep(.005,.014,abs(band-.104));
                        c += float3(.067,.084,.15)*smoothstep(.01,.16,i.local.y);
                        c += (.072+.099*diffuse)*shine*float3(.86,.9,1);
                        c += .035*float3(.9,.72,1)*(1-smoothstep(-.095,.01,i.local.y));
                    } else if (tag<200) {
                        float highlight = saturate(dot(n,normalize(v+l)));
                        c += .36*smoothstep(.87,.99,highlight);
                    }
                    c += edge*float3(.17,.23,.29)*(.38+.62*diffuse);
                }
                c = lerp(c,float3(.78,.90,.98),1-exp(-max(0,length(view)-28)*.009));
                #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(saturate(c));
                #endif
                return fixed4(c,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
