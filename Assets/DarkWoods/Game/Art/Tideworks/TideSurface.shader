Shader "DarkWoods/Harbour/Tideworks"
{
 Properties {
  [MainTexture]_BaseMap("氧化与混凝土",2D)="white"{}
  _Wear("磨蚀",2D)="grey"{}
  _Banks("盐迹、毛裂与骨料",2D)="grey"{}
  [NoScaleOffset]_SkyLoss("静态环境遮蔽",2D)="black"{}
  [NoScaleOffset]_Mineral("实拍混凝土 · 矿物磨损",2D)="grey"{}
  [NoScaleOffset]_Aggregate("实拍混凝土 · 遮蔽与粗糙度",2D)="white"{}
  [NoScaleOffset]_GrainSlope("实拍混凝土 · 微表面",2D)="bump"{}
  _Footprint("地坪接触遮挡 0 / 6 / 12 m",2D)="black"{}
  [MainColor]_BaseColor("底色",Color)=(1,1,1,1)
  [HDR]_Glow("灯管",Color)=(0,0,0,0)
  _Metallic("金属度",Range(0,1))=.2
  _Rough("粗糙度",Range(0,1))=.6
  _Weather("侵蚀强度",Range(0,2))=1
  _Scale("每米平铺",Float)=.24
  _Kind("表面类型",Float)=0
  _PortCross("路口中心 XZ",Vector)=(0,210,0,0)
  _Wet("积水程度",Range(0,1))=.65
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Name "Harbour"
   Tags { "LightMode"="UniversalForwardOnly" }
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
   #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_Wear); SAMPLER(sampler_Wear);
   TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
   TEXTURE2D(_SkyLoss); SAMPLER(sampler_SkyLoss);
   TEXTURE2D(_Mineral); TEXTURE2D(_Aggregate); TEXTURE2D(_GrainSlope);
   TEXTURE2D(_Footprint); SAMPLER(sampler_Footprint);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor,_Glow;float _Metallic,_Rough,_Weather,_Scale,_Kind,_Wet;float4 _PortCross;
   CBUFFER_END
   struct Attr{float3 pos:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;half fog:TEXCOORD2;half3 light:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(Attr a){
    V o=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.n=TransformObjectToWorldNormal(a.n);o.world=TransformObjectToWorld(a.pos);
    o.pos=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.pos.z);
    o.light=VertexLighting(o.world,o.n);return o;
   }
   #define PROJ(T,S) (SAMPLE_TEXTURE2D(T,S,p.zy).rgb*w.x+SAMPLE_TEXTURE2D(T,S,p.xz).rgb*w.y+SAMPLE_TEXTURE2D(T,S,p.xy).rgb*w.z)
   #define FIELD(uv) SAMPLE_TEXTURE2D(_Banks,sampler_Banks,uv).rgb
   float address(float2 p){float3 x=frac(p.xyx*float3(.11369,.13787,.12113)); x+=dot(x,x.yzx+19.19);return frac((x.x+x.y)*x.z);}
   // Broken tread blocks. Return early outside the approach to avoid stamping across the building.
   float wheelPath(float2 local,float wheelBase,float tread,float halfLength,float fade,float alias){
     float off=abs(local.x)-wheelBase;
     float extent=(1-smoothstep(halfLength*.65,halfLength,abs(local.y)))*(1-smoothstep(tread,tread+.021+alias,abs(off)));
     float v=frac((local.y+abs(off)*.79)*6.96);
     float lug=smoothstep(.02,.19,v)*(1-smoothstep(.76,.94,v));
     float groove=1-smoothstep(.009,.021+alias,abs(abs(off)-.045));
     return extent*lerp(.52,.911*lug+.124,1-saturate(alias*21))*(1-.648*groove)*saturate(.33+fade*.942);
   }
   float cornerWear(float2 q,float dirt,float flake) {
    float2 ext=abs(q)-float2(3.01,1.29);
    float grain=flake*.23+dirt*.47;
    float rim=1-smoothstep(.008,.16+grain,length(max(0,ext)));
    float drift=exp(-1.44*length(float2(ext.x,ext.y*.68)));
    return saturate((rim*.45+drift)*(.35+grain));
   }
   float groove(float2 d,float width,float aa){ return 1-smoothstep(width,width+aa,min(d.x,d.y)); }
   float2 roomUV(float2 xy,float layer){
      return (clamp(xy,.5,255.5)/256+float2(fmod(layer,4),floor(layer*.25)))*.25;
   }
   float shelter(float3 p){
     float2 xy=p.xz+float2(128,72);
     float y=clamp(p.y-.5,0,15);
     float2 boundary=min(xy,256-xy);
     float inside=saturate(min(boundary.x,boundary.y)*.18)*saturate((19-p.y)*.25);
     float a=SAMPLE_TEXTURE2D_LOD(_SkyLoss,sampler_SkyLoss,roomUV(xy,floor(y)),0).r;
     float b=SAMPLE_TEXTURE2D_LOD(_SkyLoss,sampler_SkyLoss,roomUV(xy,ceil(y)),0).r;
     return inside*lerp(a,b,frac(y));
   }
   half4 frag(V i):SV_Target{
    float shade=shelter(i.world+.67*normalize(i.n));
    float3 n=normalize(i.n),view=GetWorldSpaceNormalizeViewDir(i.world);
    float3 w=pow(abs(n),6);w/=max(.001,w.x+w.y+w.z);
    float3 p=i.world*_Scale;
    float3 colour=PROJ(_BaseMap,sampler_BaseMap);
    p=p*1.089+3.36;
    float3 wear=PROJ(_Wear,sampler_Wear);
    float3 patina=colour*_BaseColor.rgb;
    float3 emit=_Glow.rgb;
    float height=wear.r*.00148*_Weather;
    float ao=1,wet=0;
    float3 grainN=0;
    float metal=_Metallic*(1-.66*wear.g*_Weather);
    float smooth=saturate(1-_Rough-_Weather*(wear.g*.25+.09*(wear.r-.5)));
    float2 xz=i.world.xz;
    float2 wall=float2(i.world.x+i.world.z,i.world.y);
    float dist=length(i.world-_WorldSpaceCameraPos);
    float aa=max(.001,dist*.00114);
    float y=i.world.y;
    int id=(int)(_Kind+.5);
    float sky=1;
    if((id>=1 && id<=3 || id==8)&&n.y>.65){
      // Break the vertical formwork grain on paving, using a second independent mineral projection.
      float2 other=float2(xz.x*.684+xz.y*.733,xz.x*.733-xz.y*.684);
      float3 matrixB=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,other*.136).rgb;
      float3 field=FIELD(xz*.083333);
      float3 tone=lerp(float3(.325,.31,.282),matrixB,.36);
      patina=lerp(tone,colour,.19)*_BaseColor.rgb;
      if(id==3)patina=lerp(float3(.21,.22,.225),matrixB,.145)*_BaseColor.rgb;
      height=wear.r*.001;
      float3 fine=FIELD(float2(xz.x+xz.y,xz.y-xz.x)*.223);
      float macro=FIELD(xz*.026+2.3).g;
      float3 shadows=SAMPLE_TEXTURE2D(_Footprint,sampler_Footprint,saturate((xz+float2(128,72))/256)).rgb;
      float contact=dot(shadows,saturate(1-abs(y-float3(0,6,12))*.78));
      float2 size=id==2?float2(2.2,3.4):id==3?float2(1.6,3.7):id==8?float2(2.35,2.35):float2(3.7,3.15);
      float2 cell=(xz+float2(1.19,2.45))/size;
      float batch=address(floor(cell));
      float2 d=abs(frac(cell+.5)-.5)*size;
      float edge=min(d.x,d.y);
      // Every pour fractures independently. Stable UV gradients at batch boundaries.
      float2 splits=other*.101+float2(batch*.731,batch*.417);
      float fracture=SAMPLE_TEXTURE2D_GRAD(_Banks,sampler_Banks,splits,ddx(other)*.101,ddy(other)*.101).r;
      float crack=fracture*smoothstep(.23,.592,macro)*smoothstep(.022,.117,edge);
      // Physical mineral wear from Worn Concrete Floor (CC0, Dimitrios Savva).
      // Orient the albedo, roughness and GL micro-normal together in a world-space tangent frame.
      // A second scale is used as a mask to break up recognizable patches across pours.
      float2 mUV=other*.327+float2(.287,.261);
      float3 sampleM=SAMPLE_TEXTURE2D(_Mineral,sampler_Banks,mUV).rgb;
      float2 pores=SAMPLE_TEXTURE2D(_Aggregate,sampler_Banks,mUV).rg;
      float3 alternate=SAMPLE_TEXTURE2D(_Mineral,sampler_Banks,xz*.171+float2(.84,.37)).rgb;
      float wearM=dot(sampleM,float3(.29,.62,.09));
      float wearB=dot(alternate,float3(.29,.62,.09));
      float wearA=lerp(wearB,wearM,smoothstep(.135,.61,field.g)*.53+.403);
      float spall=saturate((.182-wearA)*6.65+.61*(fine.g-.47));
      float3 detail=saturate(sampleM-wearM+.45);
      float intensity=(id==3?.32:1)*(1-.42*smoothstep(7,19,dist));
      float2 localNormal=SAMPLE_TEXTURE2D(_GrainSlope,sampler_Banks,mUV).rg*2-1;
      grainN.xz=(localNormal.x*float2(.684,.733)+localNormal.y*float2(.733,-.684))*intensity;
      float mineralDelta=(wearA-.107)*1.53+(pores.r-.95)*1.93+(pores.g-.77)*.82;
      patina*=1+intensity*clamp(mineralDelta+(detail-.45)*.35,-.466,.433);
      smooth=saturate(smooth-intensity*((pores.g-.772)*1.39+.054*spall));
      crack*=saturate(.081+.33*spall+.426*wear.b+.247*(field.g-.61));
      // Conserve the coverage of subpixel joints at grazing angles.
      float2 footprint=max(.0001,fwidth(xz));
      float width=.006+.012*wear.b;
      float2 band=max(footprint*.76,aa);
      float2 join=saturate((width+.47*band-d)/band)*saturate(2.3*width/band);
      float seam=max(join.x,join.y);
      float2 border=(1-smoothstep(.002,.008+band,abs(d-.027)))*saturate(.014/band);
      float lip=max(border.x,border.y);
      float buff=(1-smoothstep(0,.18,edge))*(.41+.71*wear.b);
      float oxide=saturate(1.25*wear.g+field.b*.36+contact*.47);
      float relief=(field.b-.5)*.26+(fine.b-.45)*.39+(macro-.5)*.36+(batch-.5)*.119*smoothstep(.0,.063,edge);
      patina*=1+relief;
      patina*=lerp(1,float3(.8,.66,.5),oxide*.6);
      float oval=smoothstep(.51,.70,field.g*.77+macro*.23+.16*(fine.b-.48)+contact*.06);
      wet=oval*_Wet;
      float patch=smoothstep(.56,.67,field.g*.72+.28*macro-.025*wear.r);
      float polish=patch*_Wet;
      // Paired turning and braking paths of the quay tractors. Vary rubber loss and dust by usage.
      float2 axle=xz-float2(-4.45,-9.6);
      float radial=length(axle)-6.25;
      float track=min(abs(radial-.902),abs(radial+.902));
      float arc=smoothstep(-6.2,-2.7,axle.y)*(1-smoothstep(2.96,5.38,axle.y)) * smoothstep(1.5,4,axle.x);
      float tyre=(1-smoothstep(.097,.156+aa,track))*arc;
      float wheel=abs(abs(xz.x+.415*sin(.28*xz.y))-.89+.014*fine.g);
      float turn=(1-smoothstep(.061,.13+aa,wheel))*smoothstep(5.7,14,-xz.y)*(1-smoothstep(34,49,-xz.y));
      float printWear=saturate((.38+fine.b*.71-abs(fine.g-.48)*.84)*(.14+.86*field.g));
      float rib=(1-smoothstep(.007,.017+aa,abs(frac((track+.013)*18)-.5)*.055));
      float treadWear=saturate(tyre*(.516-.184*rib)+turn*.33)*printWear;
      float saltEdge=(1-smoothstep(.009,.048,abs(field.g*.77+macro*.23+.08*fine.g-.616)))*saturate(wear.b+fine.b*.63);
      patina*=1-.135*contact-.66*treadWear+.115*saltEdge;
      polish=saturate(polish+.17*treadWear-.114*saltEdge);
      wet=saturate(wet*(.66+.6*macro)+.093*contact);
      if(id==3){crack=0;seam*=.32;lip*=.26;metal=.31;}
      float strap=1-smoothstep(.02,.12,abs(abs(xz.x)-1.07));
      if(id==2 && xz.y< -15)patina*=1-.18*strap*(.28+field.b);
      float roughen=saturate(fine.b*1.4)*.42;
      polish*=.48+.52*smoothstep(.012,.126,edge);
      ao=(1-.66*contact)*lerp(1,pores.r+.044,intensity*.883);
      if(id==1 && xz.x>33 && xz.x<71 && xz.y>32 && xz.y<71){
        float dust=cornerWear((xz-float2(45,52)).yx,field.b,fine.b)+cornerWear(xz-float2(59,58),field.g,fine.b)
          +cornerWear((xz-float2(57,46)).yx,field.g,fine.b);
        float scuff=smoothstep(.036,.124,abs(field.b-.41))*dust;
        float scored=(1-smoothstep(.016,.058+aa,abs(abs(xz.x-57)-1.08+field.g*.12)))*smoothstep(1,2,xz.y-46)*(1-smoothstep(2.5,5,xz.y-46));
        patina*=lerp(1,float3(.59,.41,.21),saturate(scuff+.61*scored));
        patina+=float3(.161,.158,.152)*saturate((fine.b-.38)*3.6)*saturate(dust*1.2)*field.g;
        float2 lift=xz-float2(52,49);
        float2 wearPath=float2(length(lift-float2(4.9,-4.2))-5.21,abs(lift.x+.138*lift.y)-.83);
        float lathe=1-smoothstep(.042,.127,min(abs(abs(wearPath.x)-.794),abs(wearPath.y)));
        float clearance=1-smoothstep(4.6,6.38,abs(lift.y));
        float brake=saturate(.75+.55*fine.b-.94*field.g)*lathe*clearance;
        float2 turnB=lift+float2(.74,-.2);
        float2 turnC=lift-float2(1.62,2.3);
        float fork=wheelPath(float2(turnB.x+.034*turnB.y*turnB.y,turnB.y),.932,.12,10.6,field.g,aa);
        fork+=wheelPath(float2(turnC.x*.739-turnC.y*.674,turnC.x*.674+turnC.y*.739),.787,.112,6.27,field.g,aa);
        float lost=smoothstep(.285,.671,.22*macro+.39*field.g+.39*fine.b);
        float stains=saturate((.122+.373*lost)*fork+brake*lerp(.072,.266,fine.g));
        stains*=smoothstep(45.17,47.62,xz.x)*smoothstep(.115,.479,spall*.387+field.g*.42+macro*.201);
        patina*=1-stains;
        wet=saturate(wet-.318*stains);
        height-=.00082*stains;
        ao*=1-.39*saturate(dust);
        height+=.0023*dust*wear.g-.0022*scored;
      }
      if(id==1 && xz.x< -48 && xz.x> -86 && xz.y>35 && xz.y<68){
        // Intermittent discharges from the three pressure relief pipes. A broken salt rim follows each pool.
        float2 bay=xz-float2(-58.77,61.58);
        float2 drip=float2(bay.x-3.23*clamp(round(bay.x/3.23),-1,1),bay.y);
        float stream=length(drip*float2(.806,.56))+.56*field.g+.183*fine.b;
        float brine=1-smoothstep(1.49,1.672,stream);
        float residue=1-smoothstep(.00,.089,abs(stream-1.598));
        patina*=lerp(1,float3(.62,.457,.31),saturate(.84*brine+.29*contact));
        patina+=.087*residue*fine.b;
        wet=max(wet,.924*brine);
        polish=max(polish,brine*field.g);
        float2 route=xz-float2(-65.214,49.55);
        float wheel=wheelPath(float2(route.x-.041*route.y*route.y,route.y),1.031,.115,8.74,fine.b,aa);
        patina*=1-wheel*.223;
      }
      // Hand repairs and salt runoff left on the path from the pumps to the storm channel.
      if(id==1 && xz.x< -48 && xz.y>34 && xz.y<70){
        float2 q=xz-float2(-65.73,51.65);
        float2 kerf=abs(float2(q.x+.092*q.y,q.y-.092*q.x))-float2(1.12,1.635);
        float saw=max(kerf.x,kerf.y);
        float notch=length(q-float2(1.07,1.48))-.65;
        float cut=max(saw,-notch)+.209*(fine.g-.42)+.105*(fine.b-.48)+.122*(wearM-.106);
        float borderLine=(1-smoothstep(.004,.021+aa,abs(cut)))*smoothstep(.13,.66,field.b*.54+spall*.46);
        float fill=1-smoothstep(-.049,.073,cut);
        float bind=smoothstep(.167,.685,field.g*.38+fine.b*.41+spall*.21);
        patina=lerp(patina,patina.bgr*(.672+.285*fine.b+.119*bind),fill);
        patina*=1-.45*borderLine;
        height-=.0015*borderLine+.0011*fill;
        crack*=1-fill; seam*=1-fill; lip*=1-fill; buff*=1-fill;
        smooth*=1-.259*fill*bind;
        float2 seep=xz-float2(-61.61,62.2);
        float routeD=abs(seep.x+.375*sin(seep.y*1.87)+.53*field.g);
        float outfall=exp(-routeD*.96)*smoothstep(-8.46,-.5,seep.y)*(1-smoothstep(.2,.68,seep.y));
        float damp=smoothstep(.13,.466,outfall*(.72+.44*fine.b));
        patina*=lerp(1,float3(.523,.389,.292),outfall);
        wet=max(wet,damp*.764);
        polish=max(polish,damp*.504);
      }
      if(id==8 && xz.x<-9){
        float channel=abs(abs(xz.y-52)-1.79+.65*(field.g-.54));
        float seep=exp(-1.76*channel)*(.33+.58*field.g+.29*macro);
        patina*=lerp(1,float3(.334,.28,.214),seep);
        wet=max(wet,seep*.819);
        polish=max(polish,.48*seep);
      }
      if(id==8 && y>5.2 && y<6.5){
        // The circular catch basin spills into a straight grate. Replace rectangular patches
        // of sediment with a tapering edge following the cast iron collar and recessed channel.
        float2 lid=xz-float2(-3,52)-sign(xz.y-52)*float2(3.3,10.62);
        float radius=length(lid);
        float gutter=abs(lid.x-sign(xz.y-52)*1.04);
        float scaleD=min(abs(radius-.693),gutter*.94)*(1+.55*spall);
        float silt=exp(-2.31*scaleD)*(1-smoothstep(4.33,5.36,abs(lid.y)));
        float damp=saturate(silt*(.331+field.g*.63+.45*spall));
        float rust=saturate(silt*(.28+.811*spall+wear.g*.731));
        patina*=lerp(1,float3(.689,.46,.315),rust);
        wet=max(wet,damp*.89); polish=max(polish,damp*.611);
        float collar=smoothstep(.724,.799,radius);
        seam*=collar; lip*=collar; crack*=collar;
      }
      // Paint lies inside the paving surface, leaving the chips, joint lips and dirt intact.
      if(xz.y< -16 && xz.y> -41 && abs(xz.x)<5){
        float side=abs(xz.x);
        float2 mask=0;
        if(id==2 && xz.y>= -37){
          float dz=abs(frac((xz.y+35.13)/4+.5)-.5)*4;
          mask.y=(1-smoothstep(.057,.07+band.x,side))*(1-smoothstep(.987,1.012+band.y,dz));
          mask.x=1-smoothstep(.037,.048+band.x,abs(side-3.93));
        }else if(id==1){
          float dx=abs(side-.96*min(3,round(side/.96)));
          mask.x=(1-smoothstep(.247,.266+band.x,dx))*(1-smoothstep(.56,.584+band.y,abs(xz.y+40)));
        }
        float ink=smoothstep(.123,.333,.424*fine.b+.4*field.g+.218*macro-.063*wear.g-.24*fracture);
        float scour=smoothstep(.268,.691,spall*.37+fine.b*.249+field.g*.21+.212*fracture+.23*wear.g);
        float grit=ink*(.747+.238*field.b)*saturate(1-.92*treadWear-.23*oxide-.671*scour);
        patina=lerp(patina,float3(.662,.301,.052)*(.74+.417*fine.g),grit*mask.x);
        patina=lerp(patina,float3(.724,.708,.61)*(.837+.294*fine.b),grit*mask.y);
        height+=.00039*grit*(mask.x+mask.y);
      }
      patina*=1-.13*buff+.15*lip;
      patina*=saturate(1-.74*seam-.84*crack);
      patina*=lerp(1,float3(.60,.61,.62),wet);
      height+=(fine.b-.5)*.0028+field.b*.0034-seam*.0095-crack*.0024-lip*.001;
      if(xz.y<0 && xz.y> -45 && abs(xz.x)<15 && id!=3){
        float drain=min(abs(xz.y+13.2),abs(xz.y+16.5));
        float curb=max(abs(abs(xz.x)-3.71),max(0,16.46+xz.y));
        float runoff=saturate(.34+.41*field.b+.44*fine.g-.28*wear.g)*exp(-min(drain,curb)*4.11);
        float apron=exp(-min(drain,curb)*(1.72+.862*fine.g))*(.26+.761*spall+.58*wear.g);
        float ox=smoothstep(.176,.68,field.b)*runoff;
        patina*=lerp(1,float3(.531,.42,.318),saturate(apron*.743));
        wet=max(wet,min(.9,apron));
        patina*=lerp(1,float3(.65,.46,.32),saturate(runoff*.51+ox*.65));
        wet=max(wet,runoff*.73);
        polish=max(polish,runoff*.47);
      }
      if(id==2 && xz.y< -16.1 && xz.y> -22.3 && xz.x>1.8 && xz.x<4.43){
        float2 droplet=xz-float2(3.729,-18.91);
        float gutter=abs(droplet.x+.172+.16*field.g+.06*sin(droplet.y*5));
        float path=length(float2(1.46*gutter,droplet.y*.645));
        float splash=1-smoothstep(.363,.74,path+.233*(spall-.504)+.29*(field.g-.457));
        float bleed=exp(-1.974*path)*(.31+.831*spall);
        patina*=lerp(1,float3(.481,.321,.217),saturate(splash*.41+bleed));
        wet=max(wet,splash*.957);
        polish=max(polish,splash*.892);
        height+=.00026*splash*sin(path*59-_Time.y*4.97)*(1-smoothstep(1.4,4,dist));
      }
      height*=1-.26*crack;
      height*=1-.75*polish;
      smooth=lerp(saturate(smooth+.068-.17*(field.b-.33)-.18*contact+.08*buff),.633-.169*roughen,polish);
      smooth*=1-.36*saturate(2.4*crack);
      height*=1-.75*smoothstep(3,16,dist);
      if(id==2){
       float2 lane=float2(abs(xz.x)-1.191+field.g*.056,xz.y);
       float tread=(1-smoothstep(.077,.148,abs(lane.x)))*(1-smoothstep(4.2,5.0,abs(xz.x)));
       patina*=1-tread*(.059+.07*field.g);
      }
      if(id==3){
       float2 treadUv=float2(xz.x+xz.y,xz.x-xz.y)*9.11;
       float2 grille=abs(frac(treadUv)-.5);
       float boss=(1-smoothstep(.11,.19+aa,grille.x+grille.y*.37))*(1-smoothstep(1.9,5.7,dist));
       height+=boss*.00053*saturate(1.08-9*length(footprint));
       float grit=smoothstep(.39,.68,field.b*.26+macro*.39+fine.b*.35);
       float scorch=FIELD(float2(other.y*.127,other.x*.042)).g;
       patina=lerp(patina,lerp(patina.bgr,float3(.126,.139,.141),.56),grit*.65);
       patina*=.936-.27*oxide+.105*boss+.276*(scorch-.28);
       if(xz.x>95){
          float fork=wheelPath(float2(xz.x-111.71+.24*sin(xz.y*.44),xz.y+7),1.104,.183,12.44,field.b,aa);
          float scrape=length(max(0,abs(xz-float2(113,-13))-float2(2.14,.8)));
          float swarf=(1-smoothstep(.06,.688,scrape))*(.52+fine.b*.7);
          patina*=lerp(1,float3(.77,.461,.218),saturate(swarf));
          patina*=1-.277*fork;
       }
       patina=lerp(patina,patina*float3(.91,1.19,1.36),.45);
       float seamB=saturate((.011+.51*band.x-abs(frac(xz.x*.25+.5)-.5)*4)/band.x)*saturate(.022/band.x);
       float salt=smoothstep(.41,.71,field.b*.37+fine.g*.46+.17*macro+.25*contact);
       smooth=lerp(min(.432,smooth),.563,salt);
       height+=seamB*.0022;
       patina*=(1-seamB*.334)*(1-.165*salt);
       metal=lerp(.261,.087,salt);
      }
      grainN*=1.39*(1-.71*polish);
      // The approach to the ore hoist has painted steel, without raised stripes.
      if(id==3 && xz.x>70 && xz.x<96 && abs(xz.y)<4.24){
        float side=abs(xz.y);
        float phase=abs(frac((xz.x-71.87)*.25+.5)-.5)*4;
        float dash=(1-smoothstep(.062,.073+band.y,side))*(1-smoothstep(.972,1.009+band.x,phase))*(1-smoothstep(88.5,89,xz.x));
        float border=1-smoothstep(.037,.044+band.y,abs(side-3.93));
        float chip=saturate(.237+.26*spall+.327*wear.g+.18*field.b+.373*(fine.b-.44));
        patina=lerp(patina,float3(.581,.561,.494),dash*(1-chip));
        patina=lerp(patina,float3(.582,.289,.081),border*(1-chip));
      }
      sky=id==8?.63:1;
    }else{
      float3 pour=FIELD(wall*float2(.28,.046));
      float3 smut=FIELD(wall*float2(.061,.109));
      float run=smoothstep(.43,.72,pour.b*.55+smut.g*.27+wear.b*.38);
      float floorLevel=max(y,0);
      float low=1-smoothstep(.09,.85,floorLevel-.28*wear.b);
      float dirt=low*.66+run*.41+wear.g*.45;
      ao=1-.28*low;
      patina*=lerp(1,float3(.69,.51,.38),saturate(dirt*_Weather));
      patina*=1+((smut.g-.5)*.44+(pour.b-.5)*.23)*_Weather;
      if(id==0 && _Metallic>.3){
        // Mill finish, rolled zinc and powder coat each retain their own highlight width.
        float milling=FIELD(float2(wall.x*.124,wall.y*1.14)).b;
        float satin=smoothstep(.49,.616,_Metallic);
        float shell=1-smoothstep(.377,.457,_Metallic);
        float3 baseTone=lerp(float3(.178,.184,.191),float3(.307,.329,.344),satin)*_BaseColor.rgb;
        float flux=saturate(.34*shell+.42*satin+.23);
        patina=lerp(patina,baseTone*(1-.213*low),flux);
        height*=.357+.271*shell;
        height+=.000142*(milling-.43);
        smooth=lerp(smooth,.704+.166*(milling-.5),satin*.69);
        smooth=lerp(smooth,.379+.083*smut.g,shell*.73);
        float runlet=smoothstep(.57,.734,pour.g*.36+smut.b*.34+wear.g*.42+wear.b*.27);
        float grain=FIELD(wall*float2(.38,.94)).b;
        float rust=saturate(runlet*(.95-.46*n.y)+.14*low)*smoothstep(.27,.58,grain+wear.g*.33)*_Weather;
        height+=.00043*(grain-.59)*rust;
        patina=lerp(patina,patina*float3(1.063,.51,.24),rust);
        smooth=saturate(smooth-.146*rust+.12*(pour.g-.37));
        metal*=1-.61*rust;
      }
      if(id==4 && abs(n.y)<.55){
        float2 cell=wall/float2(3.36,1.56);
        float2 d=abs(frac(cell+.5)-.5)*float2(3.36,1.56);
        float form=groove(d,.007,aa);
        float hole=1-smoothstep(.019,.025+aa,length(d-float2(.23,.15)));
        float damage=saturate(form*.36+hole*.79+smut.r*.5);
        patina*=(1-.57*damage)*(1+.09*(address(floor(cell))-.5));
        height-=.006*damage;
      }
      if(id==13){
        // Faded sailcloth. Suppress the weave before it becomes subpixel.
        float stitches=1-smoothstep(.281,.931,dist);
        float fleck=FIELD(wall*.716).b;
        float pleat=sin(413*wall.x+142*wall.y)*sin(382*wall.y-34*wall.x);
        float sunFade=saturate(.17+.468*pour.b+.16*wear.r+.201*fleck);
        float3 fibre=lerp(patina,_BaseColor.rgb*.265,.54);
        patina=fibre*(.786+.34*sunFade+.262*(fleck-.47)+.081*stitches*pleat);
        patina*=lerp(1,float3(.57,.44,.39),saturate(dirt*.384+smut.g*.227));
        height+=fleck*.00047+pleat*.000072*stitches;
        smooth=.137+.128*wear.g;
        emit+=patina*.08;
      }
      if(id==14){
        // Dirt on the intake heels. No shell on top of the bent blade.
        float dust=FIELD(wall*float2(.93,2.118)).g;
        float pore=SAMPLE_TEXTURE2D(_Mineral,sampler_Banks,wall*float2(.724,1.43)).g;
        float sediment=saturate(.141+dust*.611+pore*.99+.116*wear.r)*saturate(n.y);
        patina=lerp(patina,float3(.138,.129,.108),sediment*.69);
        patina*=.938+.171*dust;
        height*=.42;
        smooth=lerp(.533,.245,sediment);
        metal*=1-.651*sediment;
      }
      if(id==12){
        float2 uv=float2(xz.y+.331*xz.x,y-.127*xz.y);
        float3 grain=FIELD(uv*float2(.098,.298));
        float3 bed=FIELD(uv*float2(.043,.051));
        float weakness=smoothstep(.154,.732,bed.g*1.38-grain.g*.438);
        float strata=clamp((grain.b-.5)*1.7+(bed.g-.52)*1.438+smut.b*.291,-.78,.73)*weakness;
        float spire=FIELD(float2(uv.x*.28+uv.y*.034,uv.y*.028)).g;
        float3 rock=SAMPLE_TEXTURE2D(_Mineral,sampler_Banks,uv*float2(.095,.129)).rgb;
        float limestone=dot(rock,float3(.32,.64,.04));
        float shale=lerp(.047,.236,saturate(.237+.54*grain.b+.24*strata+limestone*1.26-.262*abs(n.z)));
        float spray=1-smoothstep(-4.15,-2.8,y);
        shale*=.866+.371*spire;
        height+=.037*grain.g+.027*strata+.124*limestone;
        patina=lerp(patina,float3(.972,.915,.837)*shale,.8)*(1-.45*spray);
        smooth=.158+.283*spray;
      }
      if(id==5){
        float fres=pow(1-saturate(dot(n,view)),4);
        float3 r=reflect(-view,n);
        emit+=float3(.236,.301,.345)*(.07+.77*fres)*smoothstep(-.24,.62,r.y);
      }
      if(id==11){
        float glassy=saturate(.61+.45*n.y-.47*n.x);
        float ridge=pow(saturate(1-dot(n,view)),3.3);
        float vein=smoothstep(.241,.611,smut.r);
        patina*=.273+glassy*.851;
        metal=.33+.34*glassy;
        smooth=.39+.32*glassy-.31*wear.b;
        float flint=FIELD(wall*float2(.416,.55)).b;
        float shard=FIELD(i.world.zy*.15+wall*.14).r;
        float spall=smoothstep(.52,.82,flint*.57+smut.b*.43+shard*.53);
        height+=.0062*flint+.006*spall-.0038*shard;
        patina=lerp(patina,float3(.036,.042,.049),saturate(.94*spall+.24*flint));
        emit*=(.119+ridge*.881+glassy*.418+vein*2.58*smoothstep(.33,.662,flint)+shard*4.7)*(.36+.68*flint);
        smooth=lerp(smooth,.184,spall);
        if(_Glow.b>_Glow.r){
          emit=emit*float3(1.04,.941,.823);
          patina*=float3(1.03,.951,.874);
        }
      }
      if(id==7){
        float chips=saturate(smoothstep(.51,.73,wear.b*.54+wear.g*.3+pour.b*.56));
        patina=lerp(patina,float3(.103,.093,.072),chips*.91);
        height-=chips*.00115;
      }
    }
    // Type 15 is reserved for resurfaced port streets. Do not project wall formwork onto asphalt.
    if((id==16 || id==17) && n.y>.62){
      float2 p=xz*.47;
      float grit=FIELD(p*2.64).g;
      float moss=FIELD(p*.18).r;
      float pits=FIELD(p*.71+.172).b;
      float flake=smoothstep(.66,.761,grit*.53+pits*.32+moss*.235);
      float3 paint=id==16?float3(.558,.557,.50):float3(.682,.386,.088);
      patina=lerp(paint*(.77+.21*moss+.16*grit),float3(.112,.12,.118),flake);
      smooth=.33+.16*grit;
      height=.0017*grit;
      ao=.96;emit=0;metal=.023;
    }
    if((id==15 || id==18) && n.y>.62){
      float2 r=float2(.801*xz.x+.599*xz.y,-.599*xz.x+.801*xz.y);
      float2 stone=FIELD(r*.71).rg;
      float grit=SAMPLE_TEXTURE2D(_Aggregate,sampler_Banks,r*.66).g;
      float3 salt=SAMPLE_TEXTURE2D(_Mineral,sampler_Banks,r*.317).rgb;
      float3 grime=FIELD(r*.067+3.24);
      float poolMask=smoothstep(.44,.765,grime.g*.83+FIELD(xz*.033).r*.56);
      float2 distRoad=abs(xz-_PortCross.xy);
      float lateral=min(distRoad.x,distRoad.y);
      float lineDist=abs(frac((lateral+grime.r*.137)/3.75)*3.75-1.875);
      float tyre=(1-smoothstep(.075,.315,abs(lineDist-.812)))*(1-smoothstep(17.8,19.,lateral))*smoothstep(17.,22.,max(distRoad.x,distRoad.y));
      float ring=1-smoothstep(.031,.078+aa,abs(lateral-18.56));
      float seam=(1-smoothstep(.009,.024+aa,abs(frac((r.x+.26*grime.b)/8.1)-.5)*8.1))*(1-smoothstep(.03,.091,aa));
      if(id==15){tyre=0;ring=0;}
      float verge=smoothstep(17.5,18.7,lateral)*(1-smoothstep(18.7,19.1,lateral));
      float tint=.607+grime.b*.31+grit*.225+stone.x*.314;
      patina=(float3(.081,.089,.095)*tint+salt*.048)*(1-.31*poolMask-.15*tyre-.37*seam-.28*ring);
      patina+=float3(.079,.06,.043)*verge*(.3+grime.r)*(id==18?1.:0.);
      ao=.94;smooth=.252+.41*poolMask+.14*tyre+.081*stone.g;
      grainN.xz=(SAMPLE_TEXTURE2D(_GrainSlope,sampler_Banks,r*.71).rg-.5)*.24*(1-smoothstep(12.,44.,dist));
      height=.0023*(stone.r+grit*.34)-.002*seam;
      // Paint is evaluated on the same fragment as the asphalt. No second depth surface or shadow pass.
      if(id==18){
        float axial=max(distRoad.x,distRoad.y);
        float crossEdge=min(.235,max(.006,.64*fwidth(lateral)));
        float lengthEdge=min(.355,max(.007,.64*fwidth(axial)));
        float nib=(stone.x-.52)*.021+(grit-.55)*.036;
        float transverse=abs(frac(lateral/1.245+.5)-.5)*1.245+nib;
        float zebra=(1-smoothstep(.308-crossEdge,.308+crossEdge,transverse))
            *(1-smoothstep(2.056-lengthEdge,2.056+lengthEdge,abs(axial-21.07)+nib))
            *(1-smoothstep(17.79-crossEdge,17.79+crossEdge,lateral));
        float stopLine=1-smoothstep(.135-lengthEdge,.135+lengthEdge,abs(axial-24.12)+nib);
        float stripeW=lateral<.38?.093:.054;
        float pitch=abs(frac(lateral/3.75+.5)-.5)*3.75;
        float dash=(1-smoothstep(stripeW-crossEdge,stripeW+crossEdge,pitch+nib))
            *(1-smoothstep(1.57-lengthEdge,1.57+lengthEdge,abs(frac((axial-27.5)/6.18+.5)-.5)*6.18))
            *step(25.1,axial)*step(axial,54.6)*step(lateral,16.)*min(1.,stripeW/crossEdge);
        float3 lampPaint=lateral<.31 && axial>25.?float3(.681,.371,.05):float3(.526,.525,.481);
        float saltLoss=smoothstep(.529,.764,.37*stone.y+.45*grit+.277*grime.r);
        float coverage=saturate(zebra+stopLine+dash)*(1-smoothstep(18.37,18.7,lateral));
        coverage*=saturate(.863-.63*saltLoss-.395*seam-.154*poolMask-.17*tyre);
        patina=lerp(patina,lampPaint*(.715+.416*grit),coverage);
        smooth=lerp(smooth,.32+.125*grit,coverage);
      }
      emit=0;metal=0;
    }
    float3 dx=ddx(i.world),dy=ddy(i.world);
    float3 u=cross(dy,n),v=cross(n,dx);
    float det=dot(dx,u);
    float3 grad=(ddx(height)*u+ddy(height)*v)*sign(det)/max(1e-8,abs(det));
    grad*=smoothstep(.18,1.75,dist)*.58+.42;
    n=normalize(n-clamp(grad,-.51,.51)+clamp(grainN,-.291,.291));
    InputData d=(InputData)0;d.positionWS=i.world;d.positionCS=i.pos;d.normalWS=n;d.viewDirectionWS=view;d.vertexLighting=i.light;
    d.shadowCoord=TransformWorldToShadowCoord(i.world);
    float3 bounce=float3(.126,.14,.168)*(.76+.24*n.y)*sky;
    float3 lower=lerp(float3(.072,.069,.065),float3(.246,.282,.353),saturate(n.y*.47+.53));
    d.bakedGI=(max(lower,SampleSH(n))+bounce)*(1-.52*shade);
    ao*=1-.083*shade;
    if(id==0||id==7)emit+=patina*float3(.112,.118,.135)*(.74+.26*n.y);
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);d.shadowMask=1;
    float3 nx=ddx(n),ny=ddy(n);
    smooth=max(0,smooth-min(.212,(dot(nx,nx)+dot(ny,ny))*.53));
    if(id==0&&y<.072&&abs(n.y)>.5)smooth=min(smooth,.476);
    if(emit.b>1&&emit.b>emit.r*6&&id==0)emit*=.64;
    SurfaceData s=(SurfaceData)0;
    s.albedo=patina*lerp(1,ao,.77);s.metallic=saturate(metal);s.smoothness=saturate(smooth);
    s.normalTS=half3(0,0,1);s.occlusion=ao;s.alpha=1;s.emission=emit;
    half4 col=UniversalFragmentPBR(d,s);
    // Keep the opposite quay and the tower silhouetted through haze without losing side lighting.
    float distH=length(i.world-_WorldSpaceCameraPos);
    float nearMist=min(94.0,distH);
    float mist=1-exp(-.000089*pow(nearMist,1.974)-.0086*max(0,distH-94));
    col.rgb=lerp(col.rgb,unity_FogColor.rgb,min(.991,mist));
    return col;
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}