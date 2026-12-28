// 整张图的地面共用世界坐标总控：裂石板、柏油、青苔、泥沙和积水由一张总控图决定，跨区不断缝。
Shader "DarkWoods/HypnosRuins/Ground"
{
    Properties
    {
        [MainTexture]_BaseMap("裂石板",2D)="white"{}
        [Normal]_BumpMap("裂石板法线",2D)="bump"{}
        [NoScaleOffset]_SecondMap("碎裂地面",2D)="white"{}
        [Normal][NoScaleOffset]_SecondBump("碎裂地面法线",2D)="bump"{}
        [NoScaleOffset]_MossMap("青苔",2D)="white"{}
        [Normal][NoScaleOffset]_MossBump("青苔法线",2D)="bump"{}
        [Toggle(_PORT_SALT)]_Salt("盐壳",Float)=0
        [NoScaleOffset]_HaliteNR("盐晶 · 法线 XY，粗糙度和闪点",2D)="gray"{}
        _HaliteScale("盐粒每米重复",Float)=0
        [Normal][NoScaleOffset]_SaltN("盐粒法线",2D)="bump"{}
        [NoScaleOffset]_SoilMap("泥沙",2D)="white"{}
        [NoScaleOffset]_NoiseMap("做旧噪声",2D)="gray"{}
        [NoScaleOffset]_Control("总控图 R青苔 G积水 B泥沙 A压暗",2D)="black"{}
        [NonModifiableTextureData][NoScaleOffset]_FloorNR("地坪微表面",2D)="gray"{}
        [Toggle(_PORT_YARD)]_Runoff("厂房雨水",Float)=0
        [NoScaleOffset]_Apertures("檐滴 天光 高度 厂房",2D)="black"{}
        _StreetRain("街面积水与湿边",Range(0,1))=0
        _Deck("地坪编号",Range(0,7))=0
        _ControlRect("总控图范围 x z 宽 长",Vector)=(0,0,1,1)
        [NoScaleOffset]_PatinaMap("接触 · 滴水 · 遮雨 · 车辙",2D)="black"{}
        _PatinaUV("接触图集缩放与偏移",Vector)=(0,0,0,0)
        _PatinaAmount("港面风化",Range(0,1.5))=0
        [MainColor]_BaseColor("石板色调",Color)=(1,1,1,1)
        _MossColor("青苔色调",Color)=(1,1,1,1)
        _SoilColor("泥沙色调",Color)=(1,1,1,1)
        _Tile("石板每米重复",Float)=.2
        _BumpScale("法线强度",Range(0,2))=1
        _Desat("去色",Range(0,1))=.3
        _Contrast("贴图反差",Range(0,2))=1
        _Growth("整体青苔",Range(-1,1))=0
        _Water("整体积水",Range(-1,1))=0
        _UseControl("使用总控图",Range(0,1))=1
        _Smoothness("光滑度",Range(0,1))=.15
    }
    HLSLINCLUDE
    #pragma target 3.5
    #include "RuinsCore.hlsl"
    TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap);TEXTURE2D(_SecondMap);TEXTURE2D(_SecondBump);TEXTURE2D(_MossMap);TEXTURE2D(_MossBump);TEXTURE2D(_SoilMap);TEXTURE2D(_SaltN);TEXTURE2D(_HaliteNR);TEXTURE2D(_NoiseMap);TEXTURE2D(_Control);
    TEXTURE2D(_PatinaMap); TEXTURE2D(_FloorNR); TEXTURE2D(_Apertures);
    CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST,_ControlRect;
    float4 _PatinaUV;
    half _PatinaAmount,_Runoff,_StreetRain;
    half4 _BaseColor,_MossColor,_SoilColor;
    float _Tile,_Deck,_HaliteScale;
    half _BumpScale,_Desat,_Contrast,_Growth,_Water,_UseControl,_Smoothness;
    CBUFFER_END
    #include "../Furnace/DeckRelief.hlsl"
    #include "../Tide/Puddle.hlsl"
    #define NZ(p) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,p)
    #define TX(t,p) SAMPLE_TEXTURE2D(t,sampler_BaseMap,p)
    struct RuinA{float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
    RuinV RuinVert(RuinA a)
    {
        RuinV o=(RuinV)0;
        UNITY_SETUP_INSTANCE_ID(a);UNITY_TRANSFER_INSTANCE_ID(a,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws=TransformObjectToWorld(a.pos.xyz);o.cs=TransformWorldToHClip(o.ws);
        o.n=TransformObjectToWorldNormal(a.n);o.col=1;
        OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
        return o;
    }
    ENDHLSL
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex RuinVert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _PORT_SALT
            #pragma shader_feature_local_fragment _PORT_YARD
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #if defined(_DBUFFER_MRT1)||defined(_DBUFFER_MRT2)||defined(_DBUFFER_MRT3)
            #define RUIN_DBUFFER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #endif
            half4 frag(RuinV i,bool front:SV_IsFrontFace):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 ng=normalize(i.n);if(!front)ng=-ng;
                float3 w=i.ws;
                half side=step(abs(ng.y),.55);
                float2 q=side>.5?(abs(ng.x)>abs(ng.z)?w.zy:w.xy):w.xz;
                float2 p=q*_Tile;
                half4 big=NZ(q*.0173+.11),mid=NZ(q.yx*.083),fine=NZ(q*.57);
                // 裂石板和碎裂地面大块交错
                half brk=smoothstep(.50,.66,big.r*.62+mid.r*.38);
                half4 a1=TX(_BaseMap,p),a2=TX(_SecondMap,p*1.31+.37);
                half3 b1=UnpackNormalScale(TX(_BumpMap,p),_BumpScale),b2=UnpackNormalScale(TX(_SecondBump,p*1.31+.37),_BumpScale);
                half3 a=lerp(a1.rgb,a2.rgb,brk);half3 b=lerp(b1,b2,brk);
                half h=Lum(a);
                a=RuinGrade(a,_BaseColor.rgb,_Desat,_Contrast);
                a*=.50+.98*(big.a*.25+mid.r*.35+big.r*.40);
                float2 cu=(w.xz-_ControlRect.xy)/_ControlRect.zw;
                half4 k=SAMPLE_TEXTURE2D(_Control,sampler_LinearClamp,cu)*_UseControl;
                half rawWater=k.g;
                half gap=saturate(1.15-h*2.6);
                // 地面图集按实际建筑、上下层和设备分别投射，叠在手绘总控之上。
                half contact=0, shelter=0, drip=0, rubber=0, skyRain=0;
                UNITY_BRANCH if (_PatinaAmount>0)
                {
                    float2 pu=w.xz*_PatinaUV.xy+_PatinaUV.zw;
                    half4 patina=SAMPLE_TEXTURE2D(_PatinaMap,sampler_LinearClamp,pu)*_PatinaAmount*(1-side);
                    contact=saturate(patina.r);
                    shelter=saturate(patina.b);
                    drip=saturate(patina.g*(.38+.86*mid.r+.25*fine.a));
                    rubber=saturate(patina.a*(.26+.93*fine.r+.27*mid.a));
                    k.r=saturate(k.r+drip*.18+contact*.11-rubber*.22);
                    k.g=saturate(k.g*(1.-shelter*.29)+max(drip-rubber*.16,0)*.27);
                    k.b=saturate(k.b+drip*.057);
                }
                // 泥沙先填缝，再盖面
                half soil=smoothstep(.42,.80,(k.b+.10)*(.55+.75*mid.r)+gap*.34+(fine.a-.5)*.25+(k.b-.3)*.6)*(1-side);
                half3 sc=TX(_SoilMap,q*.41).rgb*_SoilColor.rgb;
                #ifdef _PORT_SALT
                // 位移过的盐堆不再依赖旧的平面泥沙遮罩，门槛和通道仍沿用原地面。
                half pile = smoothstep(.02,.28,w.y);
                half salt=lerp(soil,pile,smoothstep(.02,.30,abs(w.y)));
                salt=max(pile,salt);
                salt*=lerp(1.0,smoothstep(3.4,5.55,abs(w.z-52.0)),smoothstep(62.1,64.1,w.x));
                sc*=.91+.14*fine.b+.06*mid.r;
                soil=saturate(salt);
                // 盐粒的法线、颜色和反光使用同一采样尺度。结块沿坡面流向伸长。
                half crust=saturate(soil*step(.001,_HaliteScale));
                float2 dryUV=(w.xz+float2(.21,-.139)*w.y)*_HaliteScale;
                float2 clumpUV=float2(.832*w.x-.555*w.z,.555*w.x+.832*w.z)*(_HaliteScale*.345);
                half4 crystal=TX(_HaliteNR,dryUV);
                half4 clump=TX(_HaliteNR,clumpUV);
                // 极近处才解析盐粒之间的细粉。中远景按像素覆盖率平滑退出。
                float texel=max(length(ddx(w)),length(ddy(w)));
                half gritFade=1-smoothstep(.00061,.0047,texel);
                half4 powder=TX(_HaliteNR,dryUV*4.71);
                half grainRough=crystal.b*.748+clump.b*.252;
                grainRough+=gritFade*.227*(powder.b-.746);
                half3 large=TX(_SoilMap,clumpUV).rgb;
                half3 fineSalt=TX(_SoilMap,dryUV).rgb;
                half humidity=1-smoothstep(.012,.564,w.y+.216*(mid.a-.5)+.139*(fine.r-.5));
                half chunks=smoothstep(.581,.788,large.r*.663+.231*fine.r+.106*mid.b);
                half brine=smoothstep(.51,.79,.31*mid.b+.34*fine.b+.24*(1-clump.b)+.11*big.r+.19*humidity);
                half3 rockSalt=lerp(fineSalt,large,.429)*_SoilColor.rgb;
                rockSalt*=1+gritFade*((powder.g-.5)*.41+.12*(powder.a-.054));
                rockSalt*=1-.093*(1-chunks)-.18*brine;
                rockSalt*=lerp(half3(1,1,1),half3(.97,.94,.876),brine);
                rockSalt*=.829+.139*mid.g+.137*fine.r+.099*big.r;
                rockSalt*=lerp(half3(1,1,1),half3(.622,.652,.657),humidity);
                sc=lerp(sc,rockSalt,crust);
                #endif
                a=lerp(a,sc,soil*.94);
                // 青苔沿缝长，越靠墙越密
                half g=saturate(k.r+_Growth);
                half4 fin2=NZ(q*1.9+.3);
                UNITY_BRANCH if(_Deck>6.5)
                {
                    // 靠泊点经常走动和盘缆，保留湿墙脚的苔带，磨出露砂的灰面。
                    half walk=Footprint(q-float2(67.68,13.598),float2(3.143,1.651));
                    half along=Footprint(q-float2(65.57,11.543),float2(2.81,3.19));
                    half wear=saturate(1.19*walk+.77*along+.29*(fine.r-.46)+.21*(mid.a-.5));
                    g=saturate(g-.669*wear);
                }
                half moss=smoothstep(.46,.92,g*(.40+.55*mid.r)+gap*.62*saturate(g*3+.12)+(fine.r-.5)*.62+(fin2.a-.5)*.34+(big.r-.5)*.20+(g-.45)*.50)*step(.001,g)*(1-side*.6);
                half3 mc=TX(_MossMap,q*.52).rgb;mc=lerp(mc,Lum(mc).xxx,.38)*_MossColor.rgb*(.45+.80*fine.a)*(.75+.5*mid.r);
                a=lerp(a,mc,moss);
                half3 mb=UnpackNormalScale(TX(_MossBump,q*.52),1);
                b=lerp(b,mb,saturate(moss+soil*.6));
                #ifdef _PORT_SALT
                half3 grains=UnpackNormalScale(TX(_SaltN,q*.79),.42);
                b=lerp(b,grains,soil);
                // 粗盐团各有棱面，细粒在团块之间吸湿。按两层 UV 的轴将法线转回世界方向。
                half2 chip=clump.rg-.5;
                half2 micro=(crystal.xy-.5)*1.59+float2(.832*chip.x+.555*chip.y,-.555*chip.x+.832*chip.y)*1.23;
                micro+=(powder.xy-.5)*gritFade*1.12;
                b=lerp(b,normalize(half3(micro,1)),crust);
                a=lerp(a,rockSalt,crust*crust);
                #endif
                a=lerp(a,Lum(a)*half3(.50,.515,.50),k.a*(.72+.28*mid.r));
                // 积水：低处先积，水面盖住法线
                half low=saturate(1-h*1.7);
                half wet=saturate(k.g+_Water*(1.-shelter*.44));
                half pool=smoothstep(.47,.66,wet*(.70+.42*mid.r)+low*.16+(big.r-.5)*.25+(fine.a-.5)*.05)*step(.01,wet)*(1-side);
                half damp=smoothstep(.10,.62,wet+low*.05+(mid.r-.5)*.10);
                #if defined(_PORT_YARD)
                // 屋面敞口、檐滴和凹缝共同决定积水，不把整个棚下变成一面镜子。
                float2 zone=(w.xz+float2(80,22))/float2(160,100);
                half4 cover=SAMPLE_TEXTURE2D_LOD(_Apertures,sampler_LinearClamp,zone,0);
                skyRain=cover.r;
                half room=smoothstep(.074,.147,cover.a)*(1-side)*(1-smoothstep(.1,.66,abs(w.y)));
                half rain=saturate(cover.r*.85+drip*.39);
                half relief=.42*mid.a+.27*fine.r+.19*big.g+.12*fin2.a;
                half trough=NZ(q*.227+float2(.13,.69)).r;
                half depth=.329*rain+.109*wet+.281*relief+.132*low+.142*mid.r+.19*trough-.073*rubber-.1*soil;
                half gather=smoothstep(.764,.831,depth)*smoothstep(.08,.53,rain);
                pool=lerp(pool,gather,room);
                damp=lerp(damp,saturate(.061+rain*.529+gather*.312+low*.084+.096*wet),room);
                #endif
                half rubbed=0;
                UNITY_BRANCH if(_Deck>.5 && ng.y>.72)
                {
                    // 车间和海关不复用街道路面的裂纹。积水外围仍保留原有落水和接触潮斑。
                    half body=DeckWater(w.xz,rawWater,skyRain,big,mid,fine,fin2);
                    damp=max(damp*.87,body*.88);
                    pool=body;
                    DeckStamp(q,big,mid,fine,fin2,pool,a,b,rubbed);
                }
                half bank=0;
                half street=_StreetRain*step(.74,ng.y);
                UNITY_BRANCH if(street>.001)
                {
                    half2 waterLine=StreetPool(rawWater,big,mid,fine,fin2);
                    pool=lerp(pool,waterLine.x,street);
                    bank=street*waterLine.y;
                    // 水下仍能辨认路面的砂石。毛细湿边比水面更暗、更粗糙。
                    damp=max(damp,.79*pool+.21*bank);
                    a*=lerp(half3(1,1,1),half3(.816,.886,.867),pool*street);
                    a*=lerp(half3(1,1,1),half3(.53,.55,.512),bank);
                }
                a*=lerp(1,.62,damp*(1-moss*.5));
                a=lerp(a,a*.42,pool);
                // 车辙只留断续的暗橡胶和磨光痕，露天雨水沿屋檐落下，在接缝中沉积。
                half trace=rubber*(1.-pool*.84)*(1.-soil*.68);
                a*=lerp(half3(1,1,1),half3(.55,.54,.52),trace);
                a*=lerp(half3(1,1,1),half3(.74,.73,.68),drip*(1.-pool*.66));
                a*=1.-.46*contact;
                half2 ripple=(fin2.ag-.5)*.689+(fine.rb-.5)*1.211;
                half swell=.021h+.016h*street;
                b=normalize(lerp(b,half3(ripple*swell,1),pool*lerp(.993h,.965h,street)));
                half4 finish=TX(_FloorNR,q*.581);
                b.xy+=(finish.rg-.5)*1.528*(1-pool)*(1-side);
                b=normalize(b);
                half3 n;
                if(side>.5)n=normalize(ng+half3(0,b.y,0)*.7+(abs(ng.x)>abs(ng.z)?half3(0,0,b.x):half3(b.x,0,0))*.7);
                else n=normalize(half3(b.x+ng.x,ng.y*b.z,b.y+ng.z));
                SurfaceData s=(SurfaceData)0;
                s.albedo=a;s.alpha=1;s.occlusion=1;
                s.smoothness=lerp(lerp(_Smoothness*(.4+h),.42,damp*(1-moss)),.965,pool)*(1-.85*moss*(1-pool));
                s.occlusion=1.-.59*contact;
                s.smoothness=clamp(s.smoothness+(.8-finish.b)*.698*(1-pool)*(1-moss),.056,.962);
                if (_PatinaAmount>0) s.smoothness=saturate(s.smoothness+(.14*trace+.12*drip)*(1.-pool));
                s.smoothness=clamp(s.smoothness+rubbed*(1-pool),.061h,.957h);
                #ifdef _PORT_SALT
                // 坡面保留原有法线，抑制平地控制图的污斑和粗骨料透过厚盐层。
                half3 slopeNormal=normalize(ng+half3(micro.x,0,micro.y));
                n=normalize(lerp(n,slopeNormal,crust));
                s.albedo=lerp(s.albedo,rockSalt,crust);
                s.metallic=0;
                s.smoothness=lerp(s.smoothness,clamp(1-grainRough+.097*humidity+.125*brine,.107,.539),crust);
                s.occlusion=lerp(s.occlusion,.906+.053*big.g+.039*chunks,crust);
                #endif
                InputData d=RuinInput(i,n);
                #ifdef RUIN_DBUFFER
                ApplyDecalToSurfaceData(i.cs,s,d);
                #endif
                RuinEnclose(s,d);
                // 薄水先保留地面透出的漫射色和探针反照，避免低角度整条路只映出单色的天。
                if(_Deck>.5)s.occlusion*=1-.609*pool;
                UNITY_BRANCH if(street>.001)
                {
                    s.smoothness=lerp(s.smoothness,.422h,bank);
                    s.smoothness=lerp(s.smoothness,.831h+.082h*(fine.g-.5h),pool*street);
                    s.occlusion*=1-.596h*pool*street-.226h*bank*(1-pool);
                    d.bakedGI*=1+1.083h*pool*street;
                }
                half4 o=UniversalFragmentPBR(d,s);
                #ifdef _PORT_SALT
                // 只在朝向光源的少数晶面留高光。亚像素盐粒按覆盖率退出，不作帧噪声。
                Light saltSun=GetMainLight(d.shadowCoord,w,d.shadowMask);
                half3 sumView=SafeNormalize(saltSun.direction+d.viewDirectionWS);
                half3 cluster=normalize(ng+half3(.832*chip.x+.555*chip.y,0,-.555*chip.x+.832*chip.y)*4.73);
                half area=smoothstep(.089,.418,clump.a);
                half flake=pow(saturate(dot(sumView,cluster)),49)*area;
                half nearFlake=1-smoothstep(.011,.031,texel);
                half scatter=pow(saturate(dot(sumView,slopeNormal)),33)*smoothstep(.17,.56,crystal.a);
                half beam=saturate(dot(ng,saltSun.direction))*saltSun.shadowAttenuation;
                o.rgb+=(.718*flake+.591*scatter)*nearFlake*crust*beam*saltSun.color;
                #endif
                #if defined(_PORT_YARD)
                // 由反射方向与本室屋面求交，给箱投影探针补回钢板之间的窄天光。
                // 只在浅水上可见，越过相邻房间和边缘时渐隐。
                UNITY_BRANCH if(room*pool>.012)
                {
                    float3 ray=reflect(-d.viewDirectionWS,n);
                    float t=(cover.b*25.5-w.y)/max(.03,ray.y);
                    float2 uv=zone+ray.xz*t/float2(160,100);
                    float lod=clamp(1.09+.046*t+(1-pool)*2.3,.93,4.87);
                    half4 window=SAMPLE_TEXTURE2D_LOD(_Apertures,sampler_LinearClamp,uv,lod);
                    half same=1-smoothstep(.012,.075,abs(cover.a-window.a));
                    half fresnel=.038+.77*Pow4(1-saturate(dot(d.viewDirectionWS,n)));
                    half reflection=same*room*pool*saturate(ray.y*7)*window.g*fresnel;
                    o.rgb*=1-.29*room*pool;
                    o.rgb+=half3(.851,1.054,1.266)*reflection*(_Deck>.5?.773:1.91);
                }
                #endif
                o.rgb=RuinAir(o.rgb,i.ws);
                return half4(o.rgb,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection,_LightPosition;
            float4 vs(RuinA a):SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                float3 w=TransformObjectToWorld(a.pos.xyz),n=TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-w);
                #else
                float3 l=_LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,n,l)));
            }
            half4 fs():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_instancing
            float4 vs(RuinA a):SV_POSITION{UNITY_SETUP_INSTANCE_ID(a);return TransformObjectToHClip(a.pos.xyz);}
            half fs(float4 p:SV_POSITION):SV_Target{return p.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_instancing
            struct SV{float4 cs:SV_POSITION;half3 n:TEXCOORD0;};
            SV vs(RuinA a){SV o;UNITY_SETUP_INSTANCE_ID(a);o.cs=TransformObjectToHClip(a.pos.xyz);o.n=TransformObjectToWorldNormal(a.n);return o;}
            half4 fs(SV i):SV_Target{return half4(NormalizeNormalPerPixel(i.n),0);}
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags{"LightMode"="Meta"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MA{float4 pos:POSITION;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;};
            float4 vs(MA a):SV_POSITION{return UnityMetaVertexPosition(a.pos.xyz,a.uv1,a.uv2);}
            half4 fs():SV_Target
            {
                UnityMetaInput m=(UnityMetaInput)0;
                m.Albedo=half3(.17,.175,.15);
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
