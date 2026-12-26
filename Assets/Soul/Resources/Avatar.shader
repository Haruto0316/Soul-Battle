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
                float size = clamp(distance(world,_WorldSpaceCameraPos)*.00056,.00055,.0022);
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
                float u = (p.x-45)/24;
                float y = p.y + 3 - 2.1*u;
                float upper = (9.5-1.5*amber)*(1-u*u);
                float lower = (-7.4+amber)*(1-u*u);
                float eye = min(upper-y,y-lower);
                float shadow = smoothstep(-4,11,y);
                // Orbital shadow, cheek planes and the crease above the eyelid.
                skin = lerp(skin,rose,.14*spot(p,float2(67,-34),float2(35,21)));
                skin *= 1-float3(.07,.13,.135)*spot(p,float2(41,7),float2(42,22));
                skin *= 1-float3(.05,.13,.13)*spot(p,float2(18,-30),float2(12,24));
                float crease = min(.85-abs(y-13+7*u*u),21-abs(p.x-45));
                skin = lerp(skin,float3(.46,.19,.18),.4*ink(crease,aa));
                float3 white = lerp(float3(.995,.965,.927),float3(.61,.54,.62),shadow);
                float2 q = float2(p.x-44,y-.8+1.6*u);
                float r = length(q/float2(10.2,10.1));
                float3 jewel = lerp(float3(.06,.55,.65),float3(.79,.37,.075),amber);
                if (variant>1.5) jewel = float3(.55,.41,.82);
                float3 iris = lerp(dark,jewel,1-smoothstep(-7,6,q.y));
                iris += .11*spot(q,float2(0,-5),float2(7,3));
                iris = lerp(iris,dark,ink((r-.83)*10,aa));
                iris = lerp(iris,dark*.56,ink(4.7-length(q),aa));
                float2 shine = float2(q.x*sign(xy.x),q.y);
                iris = lerp(iris,1,ink(2-length(shine-float2(3,3)),aa));
                iris += .38*spot(shine,float2(-4,-4),float2(1.7,1.7));
                white = lerp(white,iris,ink((1-r)*10,aa));
                skin = lerp(skin,white,ink(eye,aa));
                float lash = min(upper+2.3+u-y,min(y-upper+.5,23-abs(p.x-45)));
                float wing = min(4.5-abs(p.x-70),1.7-.19*(p.x-66)-abs(y-1-.44*(p.x-68)));
                float under = min(.75-abs(y-lower),min(p.x-52,68-p.x));
                skin = lerp(skin,dark,ink(max(max(lash,wing),under),aa));
                float b = (p.x-48)/30;
                float brow = 26-6.5*b*b+2*b+amber*3*b;
                skin = lerp(skin,dark,.89*ink(2.9-1.15*b-2.22*b*b-abs(p.y-brow),aa));
                skin *= 1-.15*spot(p,float2(5,-52),float2(16,6));
                skin = lerp(skin,float3(.41,.18,.17),.41*spot(p,float2(9,-49),float2(4.7,2.1)));
                skin += .098*spot(xy,float2(1,-38),float2(4.2,5));
                float lip = p.y+73-.0037*p.x*p.x;
                float width = saturate(1-p.x*p.x/910);
                float bow = 2.5+2*spot(p,float2(7,-70),float2(8,9));
                skin = lerp(skin,float3(.68,.255,.265),.54*ink(min(bow*width-lip,lip+5*width),aa)*width);
                skin = lerp(skin,float3(.35,.125,.15),ink(1.25-.00135*p.x*p.x-abs(lip),aa));
                skin += .095*spot(p,float2(0,-76),float2(13,1.6));
                skin *= 1-.082*spot(p,float2(0,-84),float2(15,4));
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
                    float k = smoothstep(-.76,.75,light+.22*dot(n,v));
                    c = base * lerp(float3(.75,.58,.61),float3(1.045,1,1),k);
                    c += .045*pow(saturate(dot(n,normalize(v+l))),22);
                    if (tag<40 && i.local.z>.048) {
                        c *= lerp(float3(1,1,1),float3(.91,.73,.77),smoothstep(.016,.06,i.local.y));
                        c = portrait(c,i.local.xy*1000,tag-32,aa);
                    }
                } else if (tag>80) {
                    float diffuse = .8*saturate(light*.5+.5)+.2*smoothstep(-.38,.33,light);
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
                        c += .23*pow(highlight,32)+.095*pow(highlight,6);
                    }
                    c += edge*float3(.105,.147,.18)*(.38+.62*diffuse);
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
