// 修普诺斯港。NR 贴图按线性数据采样，RG 为切线法线的 XY，B 是粗糙度，
// 裸钢的 A 是金属度。砖和石灰抹面的 A 改存实测起伏，它们始终为绝缘体。
#ifndef HYPNOS_MILL_FINISH
#define HYPNOS_MILL_FINISH
#include "PortRelief.hlsl"
#include "../Tide/Pour.hlsl"

half4 Grain(float2 uv) {return SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,uv);}
#define PORT_SAMPLE(name,at) SAMPLE_TEXTURE2D(name,sampler_BaseMap,at)
#define PORT_GRAD(name,at,dx,dy) SAMPLE_TEXTURE2D_GRAD(name,sampler_BaseMap,at,dx,dy)

// 选立面，向上的水平面不使用墙根回潮。垂直板缝、渗色和露砖按米连续。
void MillWall(RuinV i,half3 ng,out SurfaceData s,out half3 n)
{
    s=(SurfaceData)0;
    float3 p=i.ws;
    // 中枢的柱体随整座信号塔升降。锁定模板和水迹的高度，避开随动时的滑纹。
    if(_Finish.w<0.)p.y-=TransformObjectToWorld(float3(0,0,0)).y+_Finish.w;
    float3 U,V;
    float2 q=MillPlane(p,ng,U,V);
    half up=saturate(ng.y);
    half vertical=1-abs(ng.y);
    float phaseShift=abs(ng.x)>.71?p.x*.093:p.z*.094;
    float2 phase=p.xz*float2(.063,.048)+p.y*float2(.012,.043);
    half4 mac=Grain(q*.031+phase*.17);
    half4 wash=Grain(q*.164+.31+phaseShift);
    half4 dust=Grain(q*.938+.71+phaseShift*.64);
    half4 faults=Grain(q*1.93+.233+phaseShift*.38);
    half4 run=Grain(q*float2(.153,.012)+.853);
    half thread=Grain(q*float2(.791,.027)+.036).g;
    half salt=smoothstep(.56,.92,run.r*.62+thread*.38);
    half seep=smoothstep(.40,.86,mac.g*.42+run.g*.38+thread*.2)*vertical;
    half basin=(1-smoothstep(-.24,1.38,p.y+(wash.r-.5)*.86+(dust.a-.5)*.19))*vertical;
    half foot=saturate(basin*_Damp);
    half age=clamp(.997+.41*(mac.r-.5)+.21*(wash.g-.5)+.137*(dust.a-.5),.64,1.34);
    half soot=saturate(_Streak*(seep+.43*salt*vertical));
    float px=max(length(ddx(q)),length(ddy(q)));
    half fade=1-smoothstep(.026,.155,px);
    // 分区材质的主层和次层按不同尺度交错取样，消除长墙和高柱上的平铺感。
    float2 district=phaseShift*float2(.872,.394);
    float2 a=q/4.77+.129+district;
    float2 b=q/float2(5.63,3.93)+.613+district.yx;
    b.x+=.063*(mac.r-.5)+.018*(wash.a-.5);
    half4 clean=PORT_SAMPLE(_BaseMap,a);
    half4 worn=PORT_SAMPLE(_FinishNR,a);
    half3 secondary=PORT_SAMPLE(_LayerC,b).rgb;
    half4 secondaryNr=PORT_SAMPLE(_LayerNR,b);
    half patch=smoothstep(.291,.684,.39*mac.a+.36*wash.r+.25*mac.r);
    half3 surface=lerp(clean.rgb,secondary*half3(1.21,1.27,1.33),patch*.79);
    half4 nr=lerp(worn,secondaryNr,patch*.79);
    half standing=smoothstep(.32,.91,vertical)*step(_Finish.x,.001h);
    // 不用地面主色及其配对高度来表现垂直面的锈斑。
    half3 face=secondary*half3(1.438,1.511,1.567);
    half4 sand=PORT_SAMPLE(_GrainNR,q*float2(.89,1.17)+district);
    face*=.863+.227*dust.g+.116*(faults.a-.297);
    surface=lerp(surface,face,standing);
    nr=lerp(nr,secondaryNr,standing);
    nr.xy+=(sand.xy-.5)*standing*.775h;
    UNITY_BRANCH if(_CastArea>.5)
    {
        half areaMix=.122h+.529h*patch;
        surface=lerp(clean.rgb,secondary,areaMix);
        if(_CastArea<1.5h)
        {
            // 高处只有风携细颗粒。下部的粗骨料与白华随浪打高度逐渐增多。
            half spray=1-smoothstep(.23,2.276,p.y+.671*(wash.b-.5));
            surface=lerp(half3(.21,.201,.174),surface,.583+.226*spray);
        }
        surface*=.931+.139*dust.g+.136*(faults.a-.429);
        nr=lerp(worn,secondaryNr,areaMix);
        nr.xy+=(sand.xy-.5)*lerp(.496h,.291h,step(2.5h,_CastArea));
    }
    half2 slope=(nr.xy-.5h)*2;
    half rough=clamp(nr.b*.84h+.05h,.62h,.97h);
    half contact=1;
    float height=(Lum(surface)-.15)*.009;
    half3 color=lerp(surface,Lum(surface).xxx,.47)*half3(.91,.954,.996);
    UNITY_BRANCH if(_Finish.x>.001h)
    {
        // 一块实测砖面含五块顺砖。按偶数排错开采样，保留灰缝的砌筑节奏。
        float2 unit=q/float2(1.52,1.493);
        float2 dx=ddx(unit),dy=ddy(unit);
        float row=floor(unit.y);
        float2 shift=float2(floor(frac(row*.6180339)*5)*.2,0);
        float2 a1=unit+shift,a2=unit+float2(.6,.5);
        half m=smoothstep(.32,.68,wash.a);
        half3 brick=lerp(PORT_GRAD(_BrickC,a1,dx,dy).rgb,PORT_GRAD(_BrickC,a2,dx,dy).rgb,m);
        half4 br=lerp(PORT_GRAD(_BrickNR,a1,dx,dy),PORT_GRAD(_BrickNR,a2,dx,dy),m);
        float2 lime=q/3.76+.16+float2(phaseShift*.31,phaseShift*.27);
        half4 plaster=PORT_SAMPLE(_LayerNR,lime);
        half3 ash=PORT_SAMPLE(_LayerC,lime).rgb;
        half pore=(plaster.a-.52)*.18+(br.a-.5)*.116;
        half grains=Grain(q*4.38+.097).r;
        half vapor=Grain(q*.409+.667+phaseShift*.17).r;
        half crust=mac.r*.324+wash.r*.308+dust.r*.113+faults.r*.069+mac.a*.063+vapor*.083+grains*.040+pore;
        // 抹灰保留在较干燥位置。水痕沿墙根和接缝剥下灰皮。
        half threshold=_Finish.x+seep*.033+basin*.086;
        half delta=crust-threshold;
        half edge=max(.009,min(.134,px*.598));
        half exposed=(1-smoothstep(-edge,edge,delta))*smoothstep(.38,.938,vertical);
        half chalk=1-smoothstep(.0h,.051h,abs(delta+.018h));
        half3 mineral=lerp(ash*half3(.379,.414,.446),clean.rgb*half3(.764,.81,.852),.335);
        half3 fired=brick*half3(.761,.784,.808);
        fired=lerp(fired,Lum(fired)*half3(1,.98,.93),.14+.29*chalk);
        color=lerp(mineral,fired,exposed);
        color*=1+.094*chalk;
        rough=lerp(.498+plaster.b*.614,.418+br.b*.64,exposed);
        height=(1.-exposed)*.014+.01*lerp(plaster.a,br.a,exposed);
        slope=lerp((plaster.xy-.5)*1.91,(br.xy-.5)*1.88,exposed);
        contact=1-.22*chalk*exposed-.19*exposed*(1-br.a);
    }
    else if(_Finish.z>.5)
    {
        // 独立破砖用烧结面颗粒，不在每块砖上再画一套砖缝。
        float bands=frac(sin(floor(p.y*11.15)*73.9)*421.73);
        color=Lum(surface)*lerp(half3(.92,.44,.281),half3(1.16,.612,.373),.61*wash.r+.39*bands);
        rough=saturate(.31+.73*nr.b);
        contact=.92+.08*dust.r;
    }
    else if(_Form>.001)
    {
        // 浇筑板只有窄缝与稀疏对拉孔，大范围深浅靠独立的水迹和板色变化。
        float2 span=_FormSize.xy;
        float2 grid=q/span;
        float2 id=floor(grid);
        float2 e=(.5-abs(frac(grid)-.5))*span;
        float d=min(e.x,e.y);
        float seam=(1-smoothstep(.002,.009+px,d))*saturate(.027/max(px,.001));
        float hole=(1-smoothstep(.007,.017+px,length(e-float2(.306,.238))))*saturate(.039/max(px,.001));
        float key=frac(52.982*(frac(id.x*.0671+id.y*.0059)));
        color*=1+_Form*((key-.5)*.123-.38*seam-.31*hole);
        height-=.006*_Form*(seam+hole);
        contact*=1-.16*seam*_Form;
    }
    half damp=saturate(soot*.59+foot*.79);
    AgeConcrete(q,p.y,phaseShift,px,standing,up,mac,wash,dust,faults,run,thread,nr.a,color,damp,rough);
    half algae=smoothstep(.45,.87,mac.r*.31+wash.a*.32+dust.a*.17+foot*.48+soot*.17+up*.19-.18)*_Moss;
    color*=age*(1-.43*damp)*(1-.236*soot);
    color=lerp(color,half3(.049,.063,.033)*(.71+dust.g*.51),algae*.77);
    color*=1+_Vary*(.16*(faults.a-.5)+.18*(wash.r-.5));
    n=MillNormal(ng,U,V,slope*_BumpScale);
    n=MillLip(p,ng,n,height*fade,.39);
    s.albedo=max(.002h,color*_BaseColor.rgb);
    s.occlusion=saturate(contact*i.col.a*(1-.16*foot));
    s.metallic=0;
    s.smoothness=clamp(1-rough+damp*.204h+up*_Wet*.195h+_Finish.y,.071h,.59h);
    s.alpha=1;
}

// 压型板、锈蚀角钢和胶缆沿各自工作面取样。氧化皮只有漫反射，
// 钢基暴露后才出现较窄的高光，避免整块钢板一起发白。
void MillMetal(RuinV i,half3 ng,out SurfaceData s,out half3 n)
{
    s=(SurfaceData)0;
    float3 p=i.ws;
    float3 U,V;
    float2 q=MillPlane(p,ng,U,V);
    half4 large=Grain(q*.068+p.xz*.025);
    half4 mid=Grain(q*.319+.11);
    half4 tiny=Grain(q*2.16+.39);
    float2 scale=q*_Tile;
    half3 metal=PORT_SAMPLE(_BaseMap,scale).rgb;
    half4 m=PORT_SAMPLE(_FinishNR,scale);
    float2 aniso=q/1.683+.123;
    half3 patina=PORT_SAMPLE(_LayerC,aniso).rgb;
    half4 flake=PORT_SAMPLE(_LayerNR,aniso);
    half vert=1-abs(ng.y);
    half streak=smoothstep(.48,.85,Grain(q*float2(.65,.049)+.051).g*.63+mid.a*.37);
    half loss=saturate(.29*large.g+.33*mid.r+.20*tiny.a+.18*flake.g+.17*vert*streak+.14*(1-i.col.a));
    half damaged=smoothstep(_Finish.x-.086,_Finish.x+.094,loss);
    half3 color=lerp(metal*_BaseColor.rgb,patina*half3(.728,.574,.518),damaged);
    half2 slope=lerp(m.xy,flake.xy,damaged)-.5;
    half rough=lerp(m.b,flake.b,damaged);
    half clean=saturate(_Metallic+m.a*.684);
    half base=lerp(clean,flake.a,damaged);
    half damp=(1-smoothstep(.03,1.92,p.y+(mid.a-.5)))*.52+streak*.38;
    half brightness=.86+.29*large.r+.18*(mid.a-.5)+.12*(tiny.g-.5);
    if(_Finish.z>.5h){
        // 合页底漆、护套不因投影到锈斑而翻成金属。
        color=_BaseColor.rgb*(.76+.27*m.b+.18*tiny.g);
        base=_Metallic;
        rough=1-_Smoothness+.23*(m.b-.62);
    }
    n=MillNormal(ng,U,V,slope*2*_BumpScale);
    s.albedo=max(.001h,color*brightness*(1-.31*damp));
    s.smoothness=clamp(1-rough+_Finish.y+.11*damp-.09*damaged,.075,.795);
    s.occlusion=saturate(i.col.a*(1-.087*damaged));
    s.metallic=saturate(base);
    s.alpha=1;
}

// 机壳按零件的局部朝向和实际米制尺寸取样，随转子转动、随闸门平移。
// 保留原 UV 上的油漆、接缝和凹痕。_Finish 分别控制掉漆阈值、微表面强度、
// 氧化程度和绝缘比例。胶条与橡胶不因表面磨白而变成金属。
void MillCasing(RuinV i,half3 ng,out SurfaceData s,out half3 n)
{
    s=(SurfaceData)0;
    float3 x=TransformObjectToWorldDir(float3(1,0,0));
    float3 y=TransformObjectToWorldDir(float3(0,1,0));
    float3 z=TransformObjectToWorldDir(float3(0,0,1));
    float3x3 axes=float3x3(x,y,z);
    float3 p=mul(axes,i.ws-TransformObjectToWorld(float3(0,0,0)));
    float3 localN=mul(axes,ng);
    float3 u,v;
    float2 q=MillPlane(p,localN,u,v);
    half4 patch=Grain(q*.278+p.yz*.034);
    half4 small=Grain(q*2.84+.674);
    half4 threads=Grain(q*float2(.689,.296)+.24);
    half4 plate=SAMPLE_TEXTURE2D(_FinishNR,sampler_LinearRepeat,q*_Tile+.34);
    half4 patina=SAMPLE_TEXTURE2D(_LayerNR,sampler_LinearRepeat,q*.648+.05);
    half3 scale=SAMPLE_TEXTURE2D(_LayerC,sampler_LinearRepeat,q*.648+.05).rgb;
    half3 basePaint=PORT_SAMPLE(_BaseMap,i.uv).rgb;
    // 警戒条涂在铁板上，拉伸的旧 UV 不参与漆面或反光。
    half band=saturate(21*(_BaseColor.r-.79))*saturate(1-9*_BaseColor.b)*saturate(_EmissionColor.r*7);
    basePaint=lerp(basePaint,half3(.741,.733,.674)*(.902+.237*patch.a),band);
    half3 paint=basePaint*_BaseColor.rgb;
    half2 base=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale).xy;
    half3 t=i.t.xyz-ng*dot(ng,i.t.xyz);
    t*=rsqrt(max(dot(t,t),.0001h));
    half3 b=cross(ng,t)*i.t.w;
    half3 coated=normalize(ng+base.x*t+base.y*b);
    half rain=smoothstep(.34,.85,threads.g*.53+patch.a*.47)*(1-abs(localN.y));
    half grain=.337*patch.r+.198*small.a+.147*patina.g+.158*threads.r+.16*plate.g;
    half scuff=smoothstep(_Finish.x-.091,_Finish.x+.087,grain+.042*rain+.077*plate.a);
    half oxide=saturate((scuff*.86+rain*.14)*_Finish.z);
    half bare=(1-_Finish.w)*saturate(plate.a*.8+.53*scuff)*(1-oxide);
    half3 pigment=paint*(.869+.238*patch.g+.215*(small.r-.5)-.136*rain);
    pigment=lerp(pigment,half3(.287,.301,.308),bare*.392);
    half3 rust=scale*half3(.586,.491,.396);
    s.albedo=lerp(pigment,rust,oxide);
    half2 slope=(lerp(plate.xy,patina.xy,oxide)-.5)*_Finish.y;
    n=MillNormal(coated,mul(u,axes),mul(v,axes),slope);
    half rough=lerp(plate.b,patina.b,oxide);
    s.metallic=saturate(lerp(_Metallic,.89,bare)*(1-oxide)*(.94+.12*small.r));
    s.smoothness=clamp(_Smoothness+(.682-rough)*.71+.112*bare-.233*oxide+.054*rain,.064,.86);
    s.smoothness=GeometricNormalFiltering(s.smoothness,n,.137,.213);
    s.occlusion=1-.128*oxide-.047*rain;
    s.emission=_EmissionColor.rgb*basePaint*(.901+.154*small.g-.38*oxide);
    s.smoothness=lerp(s.smoothness,clamp(.36+.147*bare-.163*oxide+.16*(small.g-.5),.16,.58),band);
    s.alpha=1;
}
#endif
