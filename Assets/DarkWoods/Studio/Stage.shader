Shader "DarkWoods/Studio/Daylight"
{
    Properties
    {
        [NoScaleOffset] _Field ("天光 · 接触 · 日照 · 灯带", 2D) = "white" {}
        [NoScaleOffset] _Wall ("水泥", 2D) = "white" {}
        [NoScaleOffset] _WallNR ("水泥微表面", 2D) = "gray" {}
        [NoScaleOffset] _Deck ("地坪", 2D) = "white" {}
        [NoScaleOffset] _DeckNR ("地坪微表面", 2D) = "gray" {}
        [NoScaleOffset] _Dust ("细砂", 2D) = "gray" {}
        [NoScaleOffset] _Rust ("氧化钢", 2D) = "gray" {}
        [NoScaleOffset] _Room ("棚内反射", Cube) = "black" {}
        _Exposure ("天光强度", Range(0,6)) = 2.6
        _Sun ("日照强度", Range(0,4)) = 1.55
        _Lamps ("灯带强度", Range(0,2)) = .62
        [HideInInspector] _LeftFoot ("左脚", Vector) = (0,0,0,0)
        [HideInInspector] _RightFoot ("右脚", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Exposure, _Sun, _Lamps;
            float4 _LeftFoot, _RightFoot;
        CBUFFER_END
        struct A { float3 pos:POSITION; half3 n:NORMAL; half4 pigment:COLOR; float2 uv:TEXCOORD0; };
        struct V { float4 pos:SV_POSITION; float3 p:TEXCOORD0; half3 n:TEXCOORD1; half3 color:TEXCOORD2; float2 uv:TEXCOORD3; };
        V Vert(A i)
        {
            V o;
            o.p=TransformObjectToWorld(i.pos);
            o.pos=TransformWorldToHClip(o.p);
            o.n=TransformObjectToWorldNormal(i.n);
            o.color=i.pigment.rgb;
            o.uv=i.uv;
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Daylight"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Shade
            #pragma shader_feature_local _ _DECK _CAST _STOP _TARGET _GLASS _TUBE _PIER
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            TEXTURE2D(_Field); SAMPLER(sampler_Field);
            TEXTURE2D(_Wall);
            TEXTURE2D(_WallNR); TEXTURE2D(_Deck); TEXTURE2D(_DeckNR);
            TEXTURE2D(_Dust); TEXTURE2D(_Rust);
            TEXTURECUBE(_Room); SAMPLER(sampler_Room);
            #define MAP(t,xy) SAMPLE_TEXTURE2D(t,sampler_LinearRepeat,xy)
            float edge(float dist,float width)
            {
                float a=max(.0001,fwidth(dist)*.62);
                return 1-smoothstep(width-a,width+a,dist);
            }
            float2 seam(float2 p, float2 size) {return abs(frac(p/size+.5)-.5)*size;}
            float capsule(float2 p,float stem,float radius)
            {
                p.y=max(0,abs(p.y)-stem);
                return length(p)-radius;
            }
            half3 shadeGlass(V i)
            {
                float2 q=i.p.zy;
                half3 dust=MAP(_Wall,q*.376).rgb;
                half3 streak=MAP(_Deck,q*float2(2.58,.261)).rgb;
                float2 inset=abs(i.uv-.5);
                half seal=smoothstep(.367,.50,max(inset.x,inset.y)+streak.r*.77);
                half3 grime=MAP(_Rust,q*float2(.396,.262)).rgb;
                half rough=saturate(.60h+1.63h*dust.r+5.2h*streak.g-.46h*seal);
                half sediment=(1-smoothstep(.017,.19,i.uv.x+streak.g*2.55))*(1-grime.g);
                float2 direction=GetWorldSpaceNormalizeViewDir(i.p).zy;
                float2 haze=q-direction*1.86;
                float skyline=2.21+.32*sin(haze.x*.61)+.21*sin(haze.x*1.52);
                float loft=1-smoothstep(1.59,1.76,abs(fmod(abs(haze.x+3.655),6.66)-2.0));
                half cover=1-smoothstep(-.36,.39,haze.y-skyline-loft*.74);
                half3 color=lerp(half3(.55,.641,.69),half3(1.40,1.51,1.62),smoothstep(1.37,5.2,q.y));
                color*=1-.42h*cover-.27h*sediment;
                return color*rough*i.color.r*(.788h+1.15h*dust.g)*(.85h+.17h*grime.g);
            }
            half footContact(float2 p,float3 ankle)
            {
                float2 q=p-ankle.xy;
                float d2=dot(q,q);
                return ankle.z*(.47*exp2(-d2*116)+.19*exp2(-d2*14));
            }
            // Intersect the reflected view ray with the walls of this room.
            half3 reflected(float3 p,half3 r,half mip)
            {
                float3 bound=lerp(float3(-6,0,-10),float3(6,6.48,10),step(0,r));
                float3 delta=(bound-p)/(r+1e-6);
                float3 at=p+r*max(0,Min3(delta.x,delta.y,delta.z));
                return SAMPLE_TEXTURECUBE_LOD(_Room,sampler_Room,at-float3(0,1.65,0),mip).rgb;
            }
            half4 Shade(V i):SV_Target
            {
                #if defined(_GLASS)
                    return half4(shadeGlass(i),1);
                #elif defined(_TUBE)
                    return half4(i.color*i.color*5.4h,1);
                #else
                float3 p=i.p;
                half3 n=normalize(i.n);
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                half4 light=SAMPLE_TEXTURE2D_LOD(_Field,sampler_Field,i.uv,0);
                half3 pigment=i.color*i.color;
                half3 albedo=0;
                half gloss=0;
                half occlusion=light.g;
                half3 sky=half3(.91,1.07,1.255)*(_Exposure*light.r*light.r);
                half3 tube=half3(1,.674,.377)*(_Lamps*3*light.a*light.a);
                half3 solar=half3(1.0,.872,.692)*(_Sun*light.b);
                const half3 sun=half3(-.7852,.5253,-.3282);
                float2 q=abs(n.x)>.65 ? p.zy : (abs(n.y)>.65 ? p.xz : p.xy);
                half3 spec=0;
                #if defined(_DECK)
                    float2 uv=p.xz*.189;
                    half4 micro=MAP(_DeckNR,uv);
                    half3 slab=MAP(_Deck,uv).rgb;
                    half3 sand=MAP(_Dust,p.zx*float2(.327,.342)).rgb;
                    half3 wash=MAP(_Wall,p.xz*.091).rgb;
                    half grain=MAP(_Deck,p.zx*.667).g;
                    half pattern=saturate(.23h+wash.g*2.64h+grain*5.71h);
                    albedo=(slab*4.05h+half3(.018,.020,.021))*(.68h+.50h*pattern)*(.57h+.61h*sand.r);
                    albedo=lerp(albedo,albedo.ggg,.48h);
                    float2 lines=seam(p.xz+float2(2,0),float2(4,5));
                    float joint=min(lines.x,lines.y);
                    float cut=edge(joint,.0055);
                    albedo*=1-.72*cut-.12*edge(joint,.019+grain*.32);
                    float2 marks=abs(p.xz);
                    float2 tick=seam(p.xz,float2(7,5));
                    float mask=edge(abs(marks.x-3.5),.024)+edge(tick.y,.021)*edge(abs(marks.x-3.5),.228);
                    half faded=smoothstep(.28,.59,sand.g*.831+grain*5.9-wash.g*.53);
                    albedo=lerp(albedo,half3(.44,.391,.274),saturate(mask)*faded*.57h);
                    n=normalize(n+half3(micro.r-.45h,0,micro.g-.45h)*.47h);
                    gloss=saturate(.49h+(.69h-micro.b)*.83h+grain*2.47h-.16h*sand.g-.28h*cut);
                    half3 r=reflect(-v,n);
                    half fresnel=.039h+.75h*Pow4(1-saturate(dot(v,n)));
                    spec=reflected(p,r,5.30h-gloss*3.75h)*(fresnel*(.27h+gloss*.95h));
                    // Only dynamic occlusion needs a real-time sample. The penumbra
                    // of the steel window frames is baked into the third channel.
                    half shadow=MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                    solar*=lerp(.15h,1.h,shadow);
                    occlusion*=1-saturate(footContact(p.xz,_LeftFoot.xyz)+footContact(p.xz,_RightFoot.xyz));
                    spec+=half3(.074,.069,.057)*light.b*pow(saturate(dot(sun,r)),17.h);
                    occlusion*=lerp(.68h,1.h,micro.a);
                #elif defined(_CAST) || defined(_PIER)
                    float2 uv=q*float2(.206,.241);
                    half3 face=MAP(_Wall,uv).rgb;
                    half4 micro=MAP(_WallNR,uv);
                    half3 wash=MAP(_Deck,q*float2(.43,.176)).rgb;
                    half rough=MAP(_Dust,q*.65).r;
                    half residue=MAP(_Deck,q*float2(2.25,.31)).g;
                    half variation=saturate(.28h+wash.g*6.h+rough*.51h+residue*3.7h);
                    albedo=face*pigment*(.684h+.556h*variation);
                    n=normalize(n+half3(micro.x-.5h,micro.y-.5h,micro.x-.5h)*.8h);
                    occlusion*=micro.a;
                    #if defined(_CAST)
                        float2 j=seam(q,float2(2.0,1.2));
                        float gap=min(j.x,j.y);
                        half dark=edge(gap,.004+.012*residue);
                        float2 a=abs(seam(q,float2(2,1.2))-float2(.25,.24));
                        float radius=length(a);
                        half tie=edge(radius,.018+.012*wash.r);
                        albedo*=1-.265*dark-.56*tie-.10*edge(radius,.036);
                        // Old floor-height coating. Edge losses follow the aggregate.
                        float chip=1-smoothstep(1.028,1.036,p.y+.045*residue+.008*rough);
                        half coat=chip*smoothstep(.282,.476,variation);
                        albedo=lerp(albedo,albedo*half3(.468,.556,.589),coat);
                        if(p.z>9.998)
                        {
                            float2 mark=float2(abs(p.x+3.01)-.346,p.y-2.21);
                            float sd=abs(capsule(mark,.243,.224));
                            float ink=edge(sd,.063)*smoothstep(.25,.54,variation);
                            albedo=lerp(albedo,half3(.483,.465,.381),ink*.572);
                        }
                    #endif
                    albedo*=1-.34*(1-smoothstep(.18,.67,p.y+wash.r*6+residue*1.4));
                    spec=.014h*sky*(.25h+Pow4(1-saturate(dot(n,v))));
                #else
                    half3 oxide=MAP(_Rust,q*.713).rgb;
                    half3 grain=MAP(_Dust,q*.731).rgb;
                    albedo=pigment*(.495h+.54h*grain.g);
                    #if defined(_TARGET)
                        // Replaceable paper face pinned to the steel backing.
                        float2 m=float2(p.x,p.y-1.57);
                        float rad=length(m*float2(1,.81));
                        float ringDist=abs(frac(rad/.055+.5)-.5);
                        half rings=edge(ringDist,.026)*edge(rad,.238)*saturate(.56h/(.001h+fwidth(rad)/.055h));
                        half center=edge(rad,.061);
                        albedo=lerp(albedo,half3(.049,.052,.051),saturate(rings+center));
                        albedo=lerp(albedo,half3(.675,.236,.062),edge(rad,.023));
                        tube+=half3(.16,.112,.064)*smoothstep(1.15,2.20,p.y);
                    #elif defined(_STOP)
                        albedo*=.66h+.73h*grain;
                    #else
                        half worn=saturate(.55h-oxide.g)*.84h;
                        albedo=lerp(albedo,half3(.108,.054,.025)*(.58h+grain.g),worn);
                        spec=reflected(p,reflect(-v,n),4.12h)*(.041h+.18h*Pow4(1-saturate(dot(n,v))));
                    #endif
                #endif
                half3 bounce=half3(.020,.020,.023);
                half3 irradiance=sky+solar*saturate(dot(n,sun))+tube+bounce;
                half3 rgb=(albedo*irradiance+spec)*occlusion*lerp(.59h,1.h,occlusion);
                return half4(rgb,1);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Empty
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            V Cast(A a)
            {
                V o=Vert(a);
                o.pos=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.p,o.n,_LightDirection)));
                return o;
            }
            half4 Empty(V i):SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(V i):SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(V i):SV_Target { return half4(normalize(i.n),0); }
            ENDHLSL
        }
    }
}
