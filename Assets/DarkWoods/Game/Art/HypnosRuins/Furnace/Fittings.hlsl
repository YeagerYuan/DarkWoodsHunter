// 船坞里可移动的铸件沿模型坐标投影。网格色的 A 存近场遮蔽，缝隙会留住水和氧化物。
// _Finish 用于控制底漆露出、起伏、积锈和黄铜的铜绿。漆面、裸钢和胶木分开着色。
#ifndef HYPNOS_DOCK_FITTINGS
#define HYPNOS_DOCK_FITTINGS
void HarbourFitting(RuinV i,half3 ng,out SurfaceData s,out half3 n)
{
    s=(SurfaceData)0;
    float3 u,v;
    float3 norm=TransformWorldToObjectNormal(ng);
    float2 q=MillPlane(i.os,norm,u,v);
    float2 pm=q+dot(i.os,cross(u,v))*float2(.013,-.017);
    float2 uv=pm*.913+.104;
    float2 uv2=float2(pm.x*.78-pm.y*.626,pm.y*.78+pm.x*.626)*1.584+.43;
    half4 coat=SAMPLE_TEXTURE2D(_FinishNR,sampler_LinearRepeat,uv);
    half4 scale=SAMPLE_TEXTURE2D(_LayerNR,sampler_LinearRepeat,uv2);
    half4 iron=SAMPLE_TEXTURE2D(_OldIronNR,sampler_LinearRepeat,pm*.537+.389);
    half3 patch=SAMPLE_TEXTURE2D(_LayerC,sampler_LinearRepeat,uv2).rgb;
    half4 film=Grain(pm*.399+.171);
    half4 pit=Grain(pm*2.18+.342);
    half high=saturate(ng.y);
    half dirt=saturate((1-i.col.a)*1.7);
    half fade=1-smoothstep(.013,.065,max(length(ddx(q)),length(ddy(q))));
    half oxideMask=film.r*.234+film.b*.23+pit.a*.231+scale.a*.23+pit.g*.075+.12*dirt;
    half bare=smoothstep(.63,.745,oxideMask)*_Finish.x;
    half rust=smoothstep(.528,.735,oxideMask+film.a*.075)*_Finish.z;
    half3 paint=_BaseColor.rgb*(.76+.43*film.a+.21*(coat.b-.41)+.24*(pit.r-.5));
    half3 alloy=lerp(half3(.165,.149,.129),half3(.406,.426,.409),iron.b);
    half3 verdigris=half3(.057,.138,.123);
    half3 ochre=lerp(half3(.133,.046,.015),half3(.283,.106,.037),saturate(patch.r*2.53));
    half3 crust=lerp(ochre,verdigris,saturate(_Finish.w));
    // 卧罐的环带接缝间距为 1.31 米。绑带边沿和下部滞水区先返锈，罐端保留旧漆。
    UNITY_BRANCH if(_Finish.w>2.5)
    {
        // 集装箱的角件和下沿先受盐雾侵蚀，岸桥的立柱和背风面挂水。
        half box=1-step(3.5,_Finish.w);
        float2 plane=float2(i.ws.x*.853-i.ws.z*.653,i.ws.y);
        half4 rain=Grain(plane*float2(.63,.061)+film.r*.005);
        half4 rainFine=Grain(plane*float2(3.76,.19)+.217);
        half heel=box*(1-smoothstep(.01,.39,i.os.y+.16*(film.g-.54)));
        half rim=box*smoothstep(2.30,2.60,i.os.y+(.58-pit.a)*.095);
        half streak=smoothstep(.544,.794,.41*rain.r+.22*rainFine.a+.11*rainFine.g+.26*film.b);
        half stain=saturate(rim*.36+heel*.78+streak*.53+(.47-rain.a)*.38);
        half peel=smoothstep(.625,.759,pit.g*.191+pit.a*.331+film.a*.357+.121*scale.g+.087*stain+.141*dirt);
        rust=saturate(.434*rust+_Finish.z*(.66*peel+.24*streak+.69*dirt*pit.a+.76*stain*streak));
        crust=lerp(half3(.087,.03,.015),half3(.247,.084,.023),saturate(patch.r*2.43));
        paint*=lerp(half3(1.06,1.049,1.022),half3(.45,.427,.357),saturate(stain*.628+streak*.242+dirt*.36));
        paint=lerp(paint,half3(.37,.37,.303),saturate((high*.064+.056)*rain.g+.043*rim));
        bare=bare*.55+peel*.216;
    }
    else if(_Finish.w>1.1)
    {
        float3 a=i.os;
        // 焊缝附近是连续水印，离开焊缝后依照小片剥落重新分布。
        float flank=lerp(a.z,a.x,smoothstep(2.76,3.28,abs(a.z)));
        half4 spill=Grain(float2(flank*.316+.024*film.r,a.y*.184+.59));
        half4 stain=Grain(float2(a.x*.151+a.z*.286,a.y*.136-a.z*.066));
        float z=abs(a.z);
        float seam=abs(frac(z/1.31+.5)-.5)*1.31;
        half side=(1-smoothstep(2.702,2.813,z))*(1-smoothstep(3.422,3.571,a.y));
        half halo=(1-smoothstep(.063,.144+.092*film.a,seam))*side;
        half edgeDark=(1-smoothstep(.008,.049,abs(seam-.062)))*side;
        half heel=1-smoothstep(.032,1.29,a.y+.163*film.r-.24*pit.r);
        half drips=smoothstep(.546,.823,spill.g*.241+film.r*.387+pit.a*.17+spill.a*.202);
        half joints=1-smoothstep(.028,.167,abs(z-1.788));
        half bleed=smoothstep(.639,.814,film.a*.184+pit.a*.21+stain.r*.292+stain.a*.217+spill.r*.097+.129*halo+.12*joints+.113*heel);
        rust=saturate(.386*rust+.476*heel*drips+halo*(.197+.62*drips)+bleed*.758+.23*edgeDark);
        crust=lerp(ochre*.615,half3(.046,.107,.112),.209*(1-heel));
        paint*=lerp(half3(1.063,1.056,1.03),half3(.58,.581,.55),saturate(heel*.71+edgeDark*.87+drips*.33+stain.r*.238));
        paint=lerp(paint,half3(.181,.224,.204),.297*bleed*(1-heel));
        bare*=.46;
    }
    half3 base=lerp(paint,alloy,bare);
    half dust=saturate((.11+.09*high)*smoothstep(.535,.752,film.r*.56+pit.g*.44));
    base=lerp(base,crust*(.62+.89*pit.a),rust*(1-.73*bare));
    base=lerp(base,half3(.245,.219,.169),dust*_Finish.y);
    base*=1-.24*dirt;
    half2 slope=(coat.xy-.5)*1.29+(iron.xy-.5)*.43;
    half2 rustSlope=scale.xy-.5;
    slope+=half2(rustSlope.x*.78+rustSlope.y*.626,rustSlope.y*.78-rustSlope.x*.626)*(.25+.86*rust);
    n=MillNormal(ng,TransformObjectToWorldDir(u),TransformObjectToWorldDir(v),slope*_Finish.y*lerp(.5,1,fade));
    s.albedo=base;
    s.metallic=saturate(lerp(_Metallic,iron.a,bare)*(1-.877*rust)+_Metallic*(coat.b-.49)*.239);
    s.smoothness=clamp(_Smoothness+(.494-coat.b)*.429+(.5-pit.a)*.122+.088*bare-.212*rust-.087*(1-fade),.089,.794);
    // 倒角、管口和表壳转弯时会出现亚像素高光。以屏幕上法线的变化率拓宽高光。
    s.smoothness=GeometricNormalFiltering(s.smoothness,n,.151,.261);
    s.occlusion=lerp(.131,1,i.col.a);
    s.normalTS=half3(0,0,1);
    s.emission=_EmissionColor.rgb*(.936+.119*film.g);
    // 测距镜的 UV 是围绕光轴的局部半径，左右镜共享一份镜片剖面。
    UNITY_BRANCH if(_Finish.w<-.5)
    {
        float r=length(i.uv);
        half aperture=1-smoothstep(.031,.611,r);
        half ring=1-smoothstep(.012,.082+fwidth(r)*.5,abs(r-.791));
        half glow=(.584+.137*cos(r*42)*saturate(1-fwidth(r)*17)+.38*ring)*(1-smoothstep(.75,1.08,r));
        s.albedo*=.329;
        s.emission*=.109+glow+aperture*1.63;
        s.emission+=aperture*half3(.642,.649,.634);
    }
    s.alpha=1;
}

// 缆绳的捻向、股线和端头随 UV 转弯。粗糙度保存在独立线性图中。
void HarbourHawser(RuinV i,half3 ng,out SurfaceData s,out half3 n)
{
    s=(SurfaceData)0;
    half3 weave=PORT_SAMPLE(_BaseMap,i.uv).rgb;
    half roughness=PORT_SAMPLE(_LayerC,i.uv).r;
    half4 wash=Grain(i.ws.xz*.381+i.ws.y*float2(.121,-.267));
    half dark=saturate((1-i.col.a)*1.29+.56*(1-smoothstep(.042,.216,i.ws.y))+.27*wash.a);
    half fade=1-smoothstep(.079,.451,max(length(ddx(i.uv)),length(ddy(i.uv))));
    half3 rope=weave*_BaseColor.rgb;
    rope*=lerp(half3(1.03,1.01,.982),half3(.483,.475,.437),dark);
    half3 tn=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale*lerp(.411,1,fade));
    half3 t=SafeNormalize(i.t.xyz-ng*dot(ng,i.t.xyz));
    n=normalize(ng*max(.214,tn.z)+t*tn.x+cross(ng,t)*i.t.w*tn.y);
    s.albedo=rope*(.852+.31*wash.r);
    s.smoothness=clamp(1-roughness-.09+.094*dark,.074,.348);
    s.occlusion=lerp(.079,1,i.col.a);
    s.normalTS=half3(0,0,1);
    s.alpha=1;
}
#endif
