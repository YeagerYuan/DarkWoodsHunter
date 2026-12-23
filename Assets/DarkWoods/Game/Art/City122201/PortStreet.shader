Shader "DarkWoods/City122201/PortStreet"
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
   struct Attr{float3 lane:TEXCOORD3;float3 pos:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float3 lane:TEXCOORD4;float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;half fog:TEXCOORD2;half3 light:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO};
   V vert(Attr a){
    V o=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.lane=a.lane;o.n=TransformObjectToWorldNormal(a.n);o.world=TransformObjectToWorld(a.pos);
    o.pos=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.pos.z);
    o.light=VertexLighting(o.world,o.n);return o;
   }
   // Tideworks lighting and crossing layout, isolated from the shared harbour materials.
   #define FIELD(uv) SAMPLE_TEXTURE2D(_Banks,sampler_Banks,uv).rgb
   float address(float2 p){float3 x=frac(p.xyx*float3(.11369,.13787,.12113)); x+=dot(x,x.yzx+19.19);return frac((x.x+x.y)*x.z);}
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
    float2 xz=i.world.xz;
    float dist=length(i.world-_WorldSpaceCameraPos);
    float aa=max(.001,dist*.00114);
    float y=i.world.y,sky=1;
    int id=(int)(_Kind+.5);
    float3 emit=0,grainN=0,patina=_BaseColor.rgb*.18;
    float ao=1,metal=0,smooth=.21,height=0;
    if((id==16 || id==17) && n.y>.62){
      float2 p=xz*.47;
      float grit=FIELD(p*2.64).g;
      float moss=FIELD(p*.18).r;
      float pits=FIELD(p*.71+.172).b;
      float flake=smoothstep(.66,.761,grit*.53+pits*.32+moss*.235);
      float3 paint=id==16?float3(.558,.557,.50):float3(.682,.386,.088);
      patina=lerp(paint*(.77+.21*moss+.16*grit),float3(.112,.12,.118),min(.86,flake+.39*smoothstep(.32,.68,moss)));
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
      // UV3 stores signed half-profile, radius in metres and station along the curved road.
      float profiled=step(1.,i.lane.y);
      float across=i.lane.x*i.lane.y;
      float along=i.lane.z;
      float edge=i.lane.y-abs(across);
      float track=abs(abs(across)-i.lane.y*.49-.16*sin(along*.59)-.08*grime.y);
      float tread=abs(track-.76);
      float blocks=1-smoothstep(.27,.48,abs(frac((along+track*.55)*6.4)-.5));
      float rut=(1-smoothstep(.055,.21+aa,tread))*lerp(.59+.41*blocks,.8,saturate(aa*22));
      float dust=(1-smoothstep(.04,.96+grime.y,edge))*(.22+.78*grime.b);
      if(id==15){tyre=rut*profiled;verge=dust*profiled;}
      else verge*=.5;
      // Staggered saw cuts, tar seams, a second diagonal fracture field and loose aggregate.
      float2 cellSize=float2(4.75,6.43);
      float2 grid=xz/cellSize;
      grid.x+=.39*floor(grid.y);
      float seed=address(floor(grid));
      float2 cutPos=(frac(grid)-.5)*cellSize;
      float2 box=abs(cutPos+float2(.43,-.47)*(seed-.5))-float2(.64+.75*seed,.5+1.65*seed);
      float sd=max(box.x,box.y)+.13*(stone.x-.5)+.26*(grime.g-.5);
      float repair=step(.65,seed)*(1-smoothstep(-aa,.015+aa,sd));
      float lip=step(.65,seed)*(1-smoothstep(.013,.045+aa,abs(sd)));
      float fatigue=smoothstep(.28,.69,grime.g+.2*stone.g);
      float2 jag=FIELD(xz*.17).gb-.5;
      float split=abs(frac(dot(xz,float2(.23,.34))+.13*jag.x+.052*jag.y+.022*stone.g)-.5);
      float crack=(1-smoothstep(.002,.009+aa*.25,split))*fatigue;
      crack=max(crack,.81*FIELD(r*.139+.68).r*fatigue);
      float chips=smoothstep(.51,.76,.59*stone.x+.51*grit+.21*jag.x)*verge;
      float emboss=1-smoothstep(.026,.097,aa);
      float wash=saturate(.65*grime.b+.48*salt.r+.23*grit);
      patina*=lerp(.8,1.28,wash);
      patina=lerp(patina,patina.bgr*lerp(.42,.86,seed)+.009,repair);
      patina=lerp(patina,float3(.228,.169,.108)*(.65+grit),verge*.74);
      patina*=1-saturate(.36*tyre+.51*lip+.72*crack*emboss+.55*chips);
      smooth=clamp(smooth+.16*tyre+.11*lip-.22*verge-.084*repair,.12,.69);
      height+=emboss*(.002*repair-.006*lip-.007*crack-.008*chips);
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
        coverage*=clamp(.91-.55*saltLoss-.31*seam-.12*poolMask-.15*tyre-.17*repair-.27*crack,.34,.92);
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
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);d.shadowMask=1;
    float3 nx=ddx(n),ny=ddy(n);
    smooth=max(0,smooth-min(.212,(dot(nx,nx)+dot(ny,ny))*.53));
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
