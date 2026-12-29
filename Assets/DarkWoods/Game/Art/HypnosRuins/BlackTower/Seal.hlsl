// 修普诺斯港封存塔。活动门始终按局部米制取样，两侧墙和塔身共享世界坐标。
// _Finish 为材质类别、近处颗粒、冲刷量与底部受潮权重。类别 0 是烤漆，1 是混凝土，2 是嵌缝灯。
#ifndef HYPNOS_SEAL_INCLUDED
#define HYPNOS_SEAL_INCLUDED
#if defined(_PORT_VAULT)

void VaultSurface(RuinV i,half3 ng,out SurfaceData s,out half3 n)
{
    s=(SurfaceData)0;
    n=ng;
    s.alpha=1;
    s.occlusion=1;
    UNITY_BRANCH if(_Finish.x>1.5)
    {
        s.albedo=_BaseColor.rgb;
        s.smoothness=_Smoothness;
        s.emission=_EmissionColor.rgb;
        return;
    }
    bool masonry=_Finish.x>.5;
    float3 p=masonry?i.ws:i.os;
    float3 u,v;
    float2 q=MillPlane(p,ng,u,v);
    float depth=dot(p,cross(u,v));
    float2 f=q+depth*float2(.071,.024);
    half up=saturate(ng.y);
    half wall=1-abs(ng.y);
    float width=max(length(ddx(q)),length(ddy(q)));
    half close=1-smoothstep(.014,.091,width);
    half contact=1-saturate(i.col.a);
    half4 fine=Grain(f*3.547+.422);
    half4 pore=SAMPLE_TEXTURE2D(_GrainNR,sampler_LinearRepeat,f*.964);
    half2 slope=0;
    half roughness=1;

    UNITY_BRANCH if(masonry)
    {
        // 只让局部薄水痕沿立面下行。模板线淡出后靠宽窄不同的色阶表达体量。
        half4 area=Grain(f*.00354+.57);
        half4 wash=Grain(f*.0342+.017);
        half4 run=Grain(f*float2(.067,.0035)+.239);
        half4 thread=Grain(f*float2(.487,.029)+.751);
        float2 a=f*.213+float2(.031,.064)*wash.gr;
        float2 b=f*.127+float2(.036,.078)*area.br+.535;
        half4 cast=SAMPLE_TEXTURE2D(_BaseMap,sampler_LinearRepeat,a);
        half4 castNR=SAMPLE_TEXTURE2D(_FinishNR,sampler_LinearRepeat,a);
        half3 veil=SAMPLE_TEXTURE2D(_LayerC,sampler_LinearRepeat,b).rgb;
        half4 veilNR=SAMPLE_TEXTURE2D(_LayerNR,sampler_LinearRepeat,b);
        half blend=smoothstep(.29,.81,wash.r*.51+area.g*.29+thread.a*.2);
        half wet=smoothstep(.48,.757,run.g*.524+thread.r*.22+wash.b*.256)*_Finish.z*wall;
        half skirt=(1-smoothstep(.21,2.7,i.ws.y+.874*(wash.b-.5)+.184*(fine.a-.5)))*_Finish.w*wall;
        half moisture=saturate(.41*wet+.56*skirt);
        half3 tint=_CastArea>2.5h?half3(1.071,1.029,.978):half3(1.702,1.79,1.846);
        half3 substrate=lerp(cast.rgb,veil*tint,.21+.62*blend);
        half3 stone=lerp(half3(.301,.292,.274),substrate,.375+.286*close);
        stone=lerp(stone,Lum(stone).xxx,_Desat);
        stone*=1+.38*(area.g-.5)+.266*(wash.a-.5)+.139*(run.b-.5)*wall+.066*(fine.r-.5);
        stone*=lerp(half3(1,1,1),half3(.569,.616,.652),moisture);
        float2 span=_FormSize.xy;
        float2 panel=q/span;
        float2 d=abs(frac(panel+.5)-.5)*span;
        float2 aa=max(fwidth(q),.002);
        half2 joints=(1-smoothstep(0,aa+_FormSize.z,d))*saturate(_FormSize.z/aa);
        half joint=max(joints.x,joints.y)*_Form*wall;
        float2 h=frac(floor(panel)*float2(.1031,.11369));
        half castTone=frac((h.x+h.y)*(19.19+h.y));
        stone*=1-joint*.45+_Form*.063*wall*(castTone-.5);
        s.albedo=max(.001h,stone*_BaseColor.rgb*(1-.28*contact));
        s.occlusion=saturate(1-.897*contact-.153*joint);
        half4 stock=lerp(castNR,veilNR,blend);
        slope=2*((stock.rg-.5)*.51+(pore.rg-.5)*(_Finish.y*close));
        roughness=1-_Smoothness+.53*(stock.b-.894)+.377*(pore.b-.92)-.196*moisture;
    }
    else
    {
        // 丝光黑涂层。金属露底只发生在面材的微小缺口，光泽变化比颜色变化更明显。
        float2 x=f*float2(.591,.547);
        float2 y=float2(.809*f.x-.588*f.y,.588*f.x+.809*f.y)*.73+.45;
        half4 coat=SAMPLE_TEXTURE2D(_FinishNR,sampler_LinearRepeat,x);
        half4 steel=SAMPLE_TEXTURE2D(_OldIronNR,sampler_LinearRepeat,y);
        half4 satin=Grain(f*.378+.163);
        half4 salt=Grain(f*float2(.787,.154)+.376);
        half4 cloud=Grain(f*.0981+.217);
        half dirty=(1-smoothstep(.05,.677,p.y+.195*(satin.a-.5)+.035*(fine.g-.5)))*_Finish.w;
        half rain=smoothstep(.562,.826,salt.g*.56+cloud.b*.24+satin.a*.2)*wall;
        half wear=_Finish.z*close*smoothstep(.755,.903,steel.a*.43+fine.b*.296+coat.b*.18+salt.r*.094);
        half dust=(dirty*.44+rain*.183+up*.408)*_Finish.z;
        half3 tint=_BaseColor.rgb*(1+.095*(satin.r-.5)+.074*(cloud.a-.5)+.188*(coat.b-.779)+.071*(fine.a-.5)*close);
        tint*=lerp(half3(1,1,1),half3(.862,.949,1.077),rain*.363);
        tint+=half3(.009,.008,.007)*dust;
        s.albedo=lerp(tint,half3(.149,.142,.123),wear*.68);
        s.albedo*=1-.36*contact;
        s.metallic=saturate(_Metallic+steel.a*.052+wear*.61-.082*dust);
        s.occlusion=1-.904*contact;
        slope=(coat.rg-.5)*.755+(pore.rg-.5)*(_Finish.y*close);
        roughness=1-_Smoothness+.169*(coat.b-.778)+.074*(steel.b-.704)+.026*(satin.a-.5)+.054*dust-.009*rain;
    }
    n=MillNormal(ng,u,v,slope*_BumpScale);
    half3 dx=ddx(n),dy=ddy(n);
    half variance=min(.086,.26*(dot(dx,dx)+dot(dy,dy)));
    s.smoothness=1-sqrt(clamp(roughness*roughness+variance,.029,.989));
}

// 日照图由 Blender 按港口日光和静态塔体生成。UV0 是各受光面的可见度，米制表面仍用世界坐标。
// 只补足实时阴影淡出后漏入的直射光，保留探针、天空和局部光源。风暴改变日光方向时退出。
half3 VaultOccludedSun(RuinV i,InputData d,SurfaceData s)
{
    half3 loss=0;
    UNITY_BRANCH if(_FormSize.w>0)
    {
        Light sun=GetMainLight();
        float alignment=dot(_MainLightPosition.xyz,float3(-.33720002,.55919290,-.75736350));
        half fraction=smoothstep(.9945,.9999,alignment)*_FormSize.w;
        #ifdef _LIGHT_LAYERS
            if(!IsMatchingLightLayer(sun.layerMask,GetMeshRenderingLayer())) fraction=0;
        #endif
        #ifdef MAIN_LIGHT_CALCULATE_SHADOWS
            fraction*=GetMainLightShadowFade(i.ws)*GetMainLightShadowParams().x;
        #else
            fraction*=.89h;
        #endif
        UNITY_BRANCH if(fraction>.001h && dot(d.normalWS,sun.direction)>0)
        {
            half blocked=1-SAMPLE_TEXTURE2D_LOD(_VaultSun,sampler_LinearClamp,i.uv,0).r;
            #if defined(_SCREEN_SPACE_OCCLUSION) && !defined(_SURFACE_TYPE_TRANSPARENT)
                sun.color*=CreateAmbientOcclusionFactor(d,s).directAmbientOcclusion;
            #endif
            #if defined(CALCULATE_BAKED_SHADOWS)
                sun.shadowAttenuation=BakedShadow(CalculateShadowMask(d),_MainLightOcclusionProbes,GetMainLightShadowParams());
            #endif
            BRDFData coat=(BRDFData)0;
            InitializeBRDFData(s,coat);
            half3 direct=LightingPhysicallyBased(coat,sun,d.normalWS,d.viewDirectionWS);
            loss=direct*(blocked*fraction);
        }
    }
    return loss;
}
#endif
#endif
