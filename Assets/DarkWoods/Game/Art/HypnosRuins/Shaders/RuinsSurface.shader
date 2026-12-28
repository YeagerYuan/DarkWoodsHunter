// 混凝土、砖墙、钢构、楼体。贴图来自素材库，做旧按世界坐标叠加，相邻物件的雨痕和青苔能连起来。
Shader "DarkWoods/HypnosRuins/Surface"
{
    Properties
    {
        [MainTexture]_BaseMap("颜色",2D)="white"{}
        [MainColor]_BaseColor("色调",Color)=(1,1,1,1)
        [Normal]_BumpMap("法线",2D)="bump"{}
        _BumpScale("法线强度",Range(0,2))=1
        [NoScaleOffset]_NoiseMap("做旧噪声",2D)="gray"{}
        _Smoothness("光滑度",Range(0,1))=.12
        _Metallic("金属度",Range(0,1))=0
        _Desat("去色",Range(0,1))=0
        _Contrast("贴图反差",Range(0,2))=1
        _Vary("大块明暗",Range(0,1))=.35
        _Streak("雨痕",Range(0,1))=.35
        _Moss("青苔",Range(0,1))=.35
        _Damp("墙脚潮湿",Range(0,1))=.4
        _Wet("表面积水",Range(0,1))=0
        _Tile("每米重复次数（世界坐标铺贴）",Float)=.3
        [Toggle(_TRIPLANAR)]_Triplanar("世界坐标铺贴",Float)=0
        [Toggle(_ALPHATEST_ON)]_AlphaTest("镂空",Float)=0
        _Cutoff("镂空阈值",Range(0,1))=.4
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("剔除",Float)=2
        [HDR]_EmissionColor("自发光",Color)=(0,0,0,0)
        _VC("使用顶点色",Range(0,1))=0
        _HazeRelief("远雾减弱（塔身）",Range(0,.8))=0
        [Toggle(_PORT_FACADES)]_Facade("远楼窗格",Float)=0
        // 门牌、漏水贴片使用同一套受光和雾。实体保留原来的不透明通道。
        [HideInInspector]_PortLayer("贴层",Float)=0
        [HideInInspector]_PortSrc("混合源",Float)=1
        [HideInInspector]_PortDst("混合目标",Float)=0
        [HideInInspector]_PortWrite("深度写入",Float)=1
        [Toggle(_PORT_SHIP)]_HullSteel("船壳钢板",Range(0,1))=0
        [NoScaleOffset]_FinishNR("主材 法线 / 粗糙度 / 金属度",2D)="gray"{}
        [NoScaleOffset]_LayerC("风化层",2D)="white"{}
        [NoScaleOffset]_LayerNR("风化层 法线 / 粗糙度 / 起伏",2D)="gray"{}
        [NoScaleOffset]_BrickC("露砖",2D)="white"{}
        [NoScaleOffset]_BrickNR("砌体 法线 / 粗糙度 / 起伏",2D)="gray"{}
        [NonModifiableTextureData][NoScaleOffset]_OldIronNR("裸钢微表面",2D)="gray"{}
        [NonModifiableTextureData][NoScaleOffset]_GrainNR("骨料微表面",2D)="gray"{}
        _Finish("损耗、光泽补偿、绝缘层",Vector)=(0,0,0,0)
        [Toggle(_PORT_WALL)]_Mineral("港区浇筑和砌体",Float)=0
        [Toggle(_PORT_IRON)]_Forge("港区型钢",Float)=0
        [Toggle(_PORT_CASING)]_Casing("活动机件",Float)=0
        [Toggle(_PORT_FITTING)]_Fitting("船坞铸件",Float)=0
        [Toggle(_PORT_HAWSER)]_Hawser("捻制缆绳",Float)=0
        [NoScaleOffset]_VaultSun("封存塔 · 日光可见度",2D)="white"{}
        [Toggle(_PORT_VAULT)]_Vault("封存塔与黑闸",Float)=0
        [Enum(Base,0,Marine,1,Mill,2,Vault,3)]_CastArea("分区（原表面 海堤 厂区 塔区）",Float)=0
        _Form("模板缝",Range(0,1))=0
        _FormSize("模板宽 高 缝宽（米）",Vector)=(2.4,1.2,.018,0)
    }
    HLSLINCLUDE
    #pragma target 3.5
    #include "RuinsCore.hlsl"
    TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);
    TEXTURE2D(_NoiseMap);
    TEXTURE2D(_LayerC); TEXTURE2D(_LayerNR); TEXTURE2D(_FinishNR);
    TEXTURE2D(_VaultSun);
    TEXTURE2D(_BrickC); TEXTURE2D(_BrickNR);
    TEXTURE2D(_OldIronNR); TEXTURE2D(_GrainNR);
    CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor,_EmissionColor;
    half _BumpScale,_Smoothness,_Metallic,_Desat,_Contrast,_Vary,_Streak,_Moss,_Damp,_Wet,_Cutoff,_VC;
    float _Tile;
    float4 _FormSize,_Finish;
    float _Mineral,_Forge,_Casing,_Fitting,_Hawser,_Vault;
    half _Form,_HullSteel,_CastArea;
    float _Cull,_AlphaTest,_Triplanar,_HazeRelief;
    float _PortLayer, _PortSrc, _PortDst, _PortWrite;
    CBUFFER_END
    #include "../Furnace/PortFinish.hlsl"
    #include "../Furnace/Fittings.hlsl"
    #include "../BlackTower/Seal.hlsl"
    #define NZ(p) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,p)

    struct RuinA{float4 pos:POSITION;float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;half4 col:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
    RuinV RuinVert(RuinA a)
    {
        RuinV o=(RuinV)0;
        UNITY_SETUP_INSTANCE_ID(a);UNITY_TRANSFER_INSTANCE_ID(a,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws=TransformObjectToWorld(a.pos.xyz);
        o.cs=TransformWorldToHClip(o.ws);
        o.n=TransformObjectToWorldNormal(a.n);
        o.t=half4(TransformObjectToWorldDir(a.t.xyz),a.t.w*GetOddNegativeScale());
        o.uv=TRANSFORM_TEX(a.uv,_BaseMap);
        o.col=lerp(half4(1,1,1,1),a.col,_VC);
        o.os=a.pos.xyz;
        OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
        return o;
    }
    void RuinClip(float2 uv)
    {
        #ifdef _ALPHATEST_ON
        clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).a-_Cutoff);
        #endif
    }
    void RuinBase(RuinV i,half3 ng,out half4 c,out half3 n)
    {
        #ifdef _TRIPLANAR
            float3 p=i.ws*_Tile;
            half3 w=pow(abs(ng),8);w/=max(w.x+w.y+w.z,.0001);
            half3 s=sign(ng);
            float2 ux=float2(p.z*s.x,p.y)+.37,uy=p.xz,uz=float2(-p.x*s.z,p.y)+.71;
            // 第二层用另一个比例，打散墙面重复
            half m=smoothstep(.40,.60,NZ((i.ws.xz+i.ws.yy)*.045).r);
            c=0;half3 tn=0;
            if(w.x>.01){half4 a1=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,ux),a2=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,ux*float2(-.63,.63)+.4);
                half3 b=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,ux),_BumpScale);
                c+=lerp(a1,a2,m)*w.x;tn+=half3(ng.x*abs(b.z),b.y+ng.y,b.x*s.x+ng.z)*w.x;}
            if(w.y>.01){half4 a1=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uy),a2=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uy*float2(-.63,.63)+.4);
                half3 b=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uy),_BumpScale);
                c+=lerp(a1,a2,m)*w.y;tn+=half3(b.x+ng.x,ng.y*abs(b.z),b.y+ng.z)*w.y;}
            if(w.z>.01){half4 a1=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uz),a2=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uz*float2(-.63,.63)+.4);
                half3 b=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uz),_BumpScale);
                c+=lerp(a1,a2,m)*w.z;tn+=half3(-b.x*s.z+ng.x,b.y+ng.y,ng.z*abs(b.z))*w.z;}
            n=normalize(tn+ng*.001);
            c.a=1;
            // 仅船漆用真实钢板纹理。焊缝跨网格连续，水线按世界高度积锈。
            #if defined(_PORT_SHIP)
            {
                float2 q=w.y>.5?i.ws.xz:(w.x>w.z?i.ws.zy:i.ws.xy);
                q.y+=.21;
                half waterline=1-smoothstep(.10,.74,i.ws.y);
                float2 grid=float2(5.3,1.78);
                float band=floor(q.y/grid.y);
                q.x+=frac(band*.5)*grid.x*.48;
                float2 g=q/grid;
                float2 id=floor(g);
                float2 edge=(.5-abs(frac(g)-.5))*grid;
                float2 slope=max(fwidth(q),.003);
                float2 seam=(1-smoothstep(.008,.026+slope*.6,edge))*saturate(.036/slope);
                float2 ridge=(1-smoothstep(.012,.038+slope*.65,abs(edge-.029)))*saturate(.03/slope);
                half sheet=frac(sin(dot(id,float2(71.93,913.271)))*836.19);
                half3 patina=NZ(q*float2(.21,.027)+.61).rgb;
                half bleed=smoothstep(.515,.715,patina.r*.62+NZ(q*.49).b*.32+.09);
                bleed*=.43+.54*(1-smoothstep(-.73,1.98,i.ws.y));
                c.rgb*=(1.54+1.05*(1-smoothstep(.48,.77,_BaseColor.g)))*(.75+sheet*.47);
                c.rgb*=1-.75*max(seam.x,seam.y)+.57*max(ridge.x,ridge.y);
                c.rgb=lerp(c.rgb,c.rgb*half3(1.32,.59,.31),saturate(bleed+waterline*.22));
            }
            #else
            if(_Form>0)
            {
                // 清水混凝土：每块模板深浅略有不同，拼缝细而直，四角留对拉螺栓孔
                float2 q=w.y>.5?i.ws.xz:(w.x>w.z?i.ws.zy:i.ws.xy);
                float2 g=q/_FormSize.xy;
                float2 id=floor(g),f=(g-id)*_FormSize.xy;
                float2 e=min(f,_FormSize.xy-f);
                float px=max(fwidth(q.x),fwidth(q.y));
                half fade=saturate(1.6-px*26);
                half line1=1-smoothstep(_FormSize.z*.5,_FormSize.z*.5+px*1.3+.004,min(e.x,e.y));
                float2 b=e-float2(.42,.30);
                half hole=1-smoothstep(.028,.034+px,length(b));
                half tone=frac(sin(dot(id,float2(12.9898,78.233)))*43758.5453);
                c.rgb*=1+(tone-.5)*.20*_Form;
                c.rgb*=1-(line1*.62+hole*.55)*_Form*fade;
            }
            #endif
        #else
            c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
            half3 b=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
            half3 T=normalize(i.t.xyz+.00001);
            half3 B=cross(ng,T)*i.t.w;
            n=normalize(b.x*T+b.y*B+b.z*ng);
        #endif
    }
    ENDHLSL
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull [_Cull]
        Pass
        {
            Name "ForwardLit"
            ZWrite [_PortWrite]
            Blend [_PortSrc] [_PortDst], One [_PortDst]
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex RuinVert
            #pragma fragment frag
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma shader_feature_local_fragment _ _PORT_FACADES _PORT_OVERLAY _PORT_SHIP _PORT_WALL _PORT_IRON _PORT_CASING _PORT_FITTING _PORT_HAWSER _PORT_VAULT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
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
                // MSAA 在极细三角形的像素中心可能外插出负的顶点遮蔽，随后被间接光补偿放大。
                i.col=saturate(i.col);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                half3 ng=normalize(i.n);if(!front)ng=-ng;
                half3 n=ng;
                SurfaceData s=(SurfaceData)0;
                half coverage=1;
                #if defined(_PORT_WALL)
                MillWall(i,ng,s,n);
                #elif defined(_PORT_IRON)
                MillMetal(i,ng,s,n);
                #elif defined(_PORT_CASING)
                MillCasing(i,ng,s,n);
                #elif defined(_PORT_FITTING)
                HarbourFitting(i,ng,s,n);
                #elif defined(_PORT_HAWSER)
                HarbourHawser(i,ng,s,n);
                #elif defined(_PORT_VAULT)
                VaultSurface(i,ng,s,n);
                #else
                half4 c;
                RuinBase(i,ng,c,n);
                #ifdef _ALPHATEST_ON
                clip(c.a-_Cutoff);
                #endif
                half3 a=RuinGrade(c.rgb,_BaseColor.rgb,_Desat,_Contrast);
                half tone=Lum(c.rgb);
                float3 p=i.ws;
                half4 big=NZ(p.xz*.021+p.y*float2(.017,.011));
                half4 mid=NZ(p.zx*.11+p.y*float2(.07,.09));
                half4 fine=NZ((p.xz+p.y*.7)*.63);
                half vert=1-abs(ng.y);
                a*=lerp(1,.62+.72*(big.r*.65+mid.r*.35),_Vary);
                // 雨水沿竖面往下带的暗痕
                float along=abs(ng.x)>abs(ng.z)?p.z:p.x;
                half st=NZ(float2(along*.19,p.y*.013+along*.002)).g;
                half stFine=NZ(float2(along*.83,p.y*.031)).g;
                half streak=saturate(smoothstep(.46,.86,st*.72+stFine*.36)*(.35+.9*big.r))*vert*_Streak;
                a*=lerp(half3(1,1,1),half3(.40,.41,.38),streak);
                // 墙脚返潮
                half foot=saturate(1-(p.y+.15-mid.r*1.1)/1.35)*step(-1.2,p.y);
                foot*=foot*_Damp;
                a*=lerp(1,.52,foot);
                // 青苔长在朝上的面、墙脚和雨痕里
                half up=saturate(n.y);
                half mk=up*1.05+foot*.55+streak*.35+(1-i.col.g)*1.2-tone*.35;
                half moss=smoothstep(.62,.98,mk*(.42+.9*mid.r)+(big.r-.5)*.8+(_Moss-.5)*1.1)*step(.001,_Moss);
                half3 mossC=lerp(half3(.030,.037,.017),half3(.088,.106,.040),saturate(fine.a*.9+mid.a*.35));
                a=lerp(a,mossC,moss*.93);
                n=normalize(lerp(n,ng+(fine.aaa-.5)*half3(.5,0,.5),moss*.7));
                a*=lerp(.42,1,i.col.r);
                #if defined(_PORT_FACADES)
                // 沿倾斜楼体的局部轴排布。窗洞小于像素时将窗格融入墙面，抑制远景闪烁。
                float3 on = TransformWorldToObjectNormal(ng);
                float2 bay = float2(abs(on.x)>abs(on.z)?i.os.z:i.os.x,i.os.y);
                bay = bay/float2(3.45,3.35)+float2(.17,.35);
                float2 edge = abs(frac(bay)-.5);
                float2 fw = max(.014,fwidth(bay)*.65);
                float2 pane=1-smoothstep(float2(.325,.30)-fw,float2(.325,.30)+fw,edge);
                half w = saturate((.53-max(fw.x,fw.y))*3.5)*smoothstep(.77,.95,vert);
                half ash = NZ((floor(bay)+.5)*.029 + .34).b;
                half modulate = smoothstep(.03,.22,abs(frac((floor(bay.x)+.5)/7)-.51));
                half windows = pane.x*pane.y*(.38+.62*modulate);
                a *= lerp(1.0h, 1.0h - windows*(.89h-.41h*ash), w);
                #endif
                a=lerp(a,a*1.35+.03,(1-i.col.b)*(1-moss));
                half wet=_Wet*saturate(up*1.2-.2)*smoothstep(.42,.62,big.r*.6+mid.r*.5)+foot*.25;
                a*=lerp(1,.58,saturate(wet));
                n=normalize(lerp(n,ng,saturate(wet)*.8));
                s.albedo=a;s.alpha=1;s.occlusion=lerp(.55,1,i.col.r);
                s.metallic=_Metallic*(1-moss);
                s.smoothness=lerp(_Smoothness*(.55+.9*tone)*(1-moss),.86,saturate(wet*.95));
                s.emission=_EmissionColor.rgb*c.rgb;
                #if !defined(_PORT_OVERLAY) && !defined(_PORT_FACADES)
                // 保留旧设备 UV 的油漆、压边和色标。局部钢基裸露时才出现窄高光。
                float3 u,v;
                half3 on=normalize(TransformWorldToObjectNormal(ng));
                float2 q=MillPlane(i.os,on,u,v);
                float3 origin=TransformObjectToWorld(float3(0,0,0));
                float2 uv=q*.843+frac(origin.xz*.091);
                half4 scale=PORT_SAMPLE(_OldIronNR,uv);
                half4 aggregate=PORT_SAMPLE(_GrainNR,q*.469+.18);
                half conductor=saturate((_Metallic-.024)*4.76);
                half4 micro=lerp(aggregate,scale,conductor);
                half dry=(1-saturate(wet+moss))*(1-saturate(Lum(_EmissionColor.rgb)));
                half iron=scale.a*conductor*dry;
                half nick=saturate(.615+.54*iron+.13*(mid.a-.5));
                s.metallic=saturate(s.metallic*nick+.51*iron);
                s.smoothness=clamp(s.smoothness+dry*((.765-micro.b)*.575+.13*iron),.025,.913);
                half2 slope=(micro.rg-.5)*lerp(.796,1.12,conductor)*dry;
                half3 normal=MillNormal(on,u,v,slope);
                half3 bump=TransformObjectToWorldNormal(normal)-ng;
                n=normalize(n+bump);
                UNITY_BRANCH if(_Finish.w>.5h)
                {
                    // 只给老式储罐补以前翻修的底漆。世界坐标分布避免相邻两罐锈斑重样。
                    float2 panel=float2(along,p.y);
                    half4 paint=NZ(panel*.356+p.xz*.115);
                    half4 scratch=NZ(panel*float2(1.31,.69));
                    half4 patch=PORT_SAMPLE(_LayerNR,panel*.694);
                    half3 zinc=PORT_SAMPLE(_LayerC,panel*.694).rgb;
                    half mask=.45*paint.a+.25*mid.r+.172*scratch.g+.128*fine.a;
                    half band=smoothstep(.32,.47,p.y)*(1-smoothstep(4.44,4.72,p.y));
                    half veil=smoothstep(.444,.59,mask+.124*band-.08*streak);
                    half3 pigment=lerp(half3(.295,.435,.443),half3(.685,.595,.412),smoothstep(.33,.684,big.a));
                    half strip=(1-smoothstep(.068,.089,abs(p.y-2.08)))*smoothstep(.41,.59,mask);
                    pigment=lerp(pigment,half3(.971,.706,.262),strip);
                    half3 enamel=zinc*pigment*(1-.33*streak-.19*foot);
                    s.albedo=lerp(s.albedo,enamel,veil*.823);
                    s.smoothness=lerp(s.smoothness,clamp(1-patch.b+.13,.21,.58),veil);
                    s.metallic=lerp(s.metallic,.061+.71*patch.a,veil);
                }
                #endif
                #ifdef _PORT_OVERLAY
                {
                    coverage=saturate(c.a*_BaseColor.a);
                    s.smoothness=_Smoothness;
                    if(_PortLayer>1.15&&_PortLayer<1.45)
                    {
                        // 水渍在门板、墙脚逐渐渗开，用世界空间的噪声打散边界。
                        float2 t=saturate(i.uv);
                        half side=smoothstep(0.0,.16,min(t.x,1-t.x));
                        half bottom=smoothstep(0.0,.36,t.y+(mid.r-.51)*.23+(fine.r-.5)*.056);
                        half top=smoothstep(0.0,.08,1-t.y);
                        coverage*=side*bottom*top;
                    }
                    if(_PortLayer>1.5)
                    {
                        // 对喷字做与墙体共用的渗水、剥蚀，让小字的笔画仍可读。
                        float2 chip=p.xz+p.y*float2(.41,.86);
                        half pits=NZ(chip*.41).a*.25+NZ(chip*1.76).r*.40+NZ(chip*.09).b*.35;
                        half wear=smoothstep(.31,.51,pits);
                        coverage*=lerp(.26h,1.0h,wear);
                    }
                }
                #endif
                #endif
                InputData d=RuinInput(i,n);
                #ifdef RUIN_DBUFFER
                ApplyDecalToSurfaceData(i.cs,s,d);
                #endif
                RuinEnclose(s,d);
                half4 o=UniversalFragmentPBR(d,s);
                #if defined(_PORT_VAULT)
                o.rgb=max(0,o.rgb-VaultOccludedSun(i,d,s));
                #endif
                float relief=_HazeRelief;
                #if defined(_PORT_VAULT)
                // 塔座、门楼与街区共用近地层。只在上部空气稀薄处逐渐放开塔身轮廓。
                relief=min(relief,.76*smoothstep(7.,219.,i.ws.y));
                #endif
                half4 air=RuinHaze(i.ws,1.-relief);
                o.rgb=lerp(air.rgb,o.rgb,air.a);
                return half4(o.rgb,coverage);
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
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection,_LightPosition;
            struct SV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;};
            SV vs(RuinA a)
            {
                SV o;UNITY_SETUP_INSTANCE_ID(a);
                float3 w=TransformObjectToWorld(a.pos.xyz),n=TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-w);
                #else
                float3 l=_LightDirection;
                #endif
                o.cs=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,n,l)));
                o.uv=TRANSFORM_TEX(a.uv,_BaseMap);return o;
            }
            half4 fs(SV i):SV_Target
            {
                RuinClip(i.uv);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return 0;
            }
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
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            struct SV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;};
            SV vs(RuinA a){SV o;UNITY_SETUP_INSTANCE_ID(a);o.cs=TransformObjectToHClip(a.pos.xyz);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);return o;}
            half fs(SV i):SV_Target
            {
                RuinClip(i.uv);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return i.cs.z;
            }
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
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            struct SV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;half3 n:TEXCOORD1;};
            SV vs(RuinA a){SV o;UNITY_SETUP_INSTANCE_ID(a);o.cs=TransformObjectToHClip(a.pos.xyz);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.n=TransformObjectToWorldNormal(a.n);return o;}
            half4 fs(SV i,bool front:SV_IsFrontFace):SV_Target
            {
                RuinClip(i.uv);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                half3 n=NormalizeNormalPerPixel(i.n);
                return half4(front?n:-n,0);
            }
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
            struct MV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;};
            MV vs(MA a){MV o;o.cs=UnityMetaVertexPosition(a.pos.xyz,a.uv1,a.uv2);o.uv=TRANSFORM_TEX(a.uv0,_BaseMap);return o;}
            half4 fs(MV i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                UnityMetaInput m=(UnityMetaInput)0;
                m.Albedo=RuinGrade(c.rgb,_BaseColor.rgb,_Desat,_Contrast)*.85;
                m.Emission=_EmissionColor.rgb*c.rgb;
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
