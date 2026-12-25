Shader "DarkWoods/P15 Foundry"
{
 Properties {
  [MainTexture]_BaseMap("Patina",2D)="white"{}
  _Wear("Pitting",2D)="gray"{}
  [MainColor]_BaseColor("Tint",Color)=(1,1,1,1)
  [HDR]_Glow("Incandescence",Color)=(0,0,0,0)
  _Metallic("Metallic",Range(0,1))=.56
  _Rough("Roughness",Range(0,1))=.5
  _Weather("Weathering",Float)=1
  _Scale("Repeats per metre",Float)=.25
  _Molten("Magma",Float)=0
  _Optic("Lens",Float)=0
  [HideInInspector]_Burn("Furnace breakup",Float)=0
  [HideInInspector]_Fracture("Fracture",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Name "ForwardLit"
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
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_Wear);SAMPLER(sampler_Wear);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor,_Glow;float _Metallic,_Rough,_Weather,_Scale,_Molten,_Optic,_Burn,_Fracture;
   CBUFFER_END
   struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 p:TEXCOORD1;float3 n:TEXCOORD2;half fog:TEXCOORD3;half3 light:TEXCOORD4;};
   V vert(float3 p:POSITION,float3 n:NORMAL){
    V o;o.p=p;o.n=n; o.world=TransformObjectToWorld(p);
    o.pos=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.pos.z);
    o.light=VertexLighting(o.world,TransformObjectToWorldNormal(n));return o;
   }
   #define MAP3(tex,ss) (SAMPLE_TEXTURE2D(tex,ss,p.zy).rgb*w.x+SAMPLE_TEXTURE2D(tex,ss,p.xz).rgb*w.y+SAMPLE_TEXTURE2D(tex,ss,p.xy).rgb*w.z)
   float coalHash(float2 p){
    float3 x=frac(p.xyx*float3(.11369,.13787,.12113));
    x+=dot(x,x.yzx+19.19);return frac((x.x+x.y)*x.z);
   }
   float coalNoise(float2 p){
    float2 q=floor(p), f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(coalHash(q),coalHash(q+float2(1,0)),f.x),
                lerp(coalHash(q+float2(0,1)),coalHash(q+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target{
    float3 n=normalize(TransformObjectToWorldNormal(i.n));
    float3 p=i.p*_Scale;
    float3 w=pow(abs(normalize(i.n)),5);w/=max(.001,dot(w,float3(1,1,1)));
    half3 patina=MAP3(_BaseMap,sampler_BaseMap);
    float3 wear=MAP3(_Wear,sampler_Wear);
    float3 dx=ddx(i.world),dy=ddy(i.world);
    float3 u=cross(dy,n),v=cross(n,dx);
    float det=dot(dx,u);
    float3 grad=(ddx(wear.r)*u+ddy(wear.r)*v)*sign(det);
    n=normalize(n-0.0035*_Weather*grad/max(1e-6,abs(det)));
    half3 view=GetWorldSpaceNormalizeViewDir(i.world);
    InputData d=(InputData)0;d.positionWS=i.world;d.positionCS=i.pos;d.normalWS=n;d.viewDirectionWS=view;d.vertexLighting=i.light;
    d.shadowCoord=TransformWorldToShadowCoord(i.world);
    d.bakedGI=max(0,SampleSH(n)) + float3(.09,.105,.128) * (.54+.46*n.y);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);d.shadowMask=1;
    float grade=saturate(i.p.y*2.8);
    half ao=lerp(1,.75+.25*grade,saturate(_Weather))*(1-.12*wear.b*_Weather);
    // Radial falloff at the fixed plinth and mineral staining above the wet slab.
    float h=max(0,i.world.y);
    float gap=max(0,length(i.world.xz)-5.98);
    float rim=saturate(1-gap*1.1);
    float occlusion=saturate(1-(h*2.9+gap*2.75));
    ao*=1-.59*occlusion*occlusion-.22*rim*rim*saturate(1-h*2.3)*(1+wear.b);
    SurfaceData s=(SurfaceData)0;s.albedo=patina*_BaseColor.rgb*ao;s.metallic=_Metallic*(1-.74*_Weather*wear.g);
    // Water run-off and iron staining are tied to the plinth, not to the viewer.
    float radius=length(i.world.xz);
    if(radius<6.15 && h<3.2 && _Weather>.5 && _Metallic<.1){
      float tide=1-smoothstep(.07,.72,h-.14*wear.b);
      float stains=saturate(.17+wear.b*1.2+.37*wear.g+tide*.53);
      s.albedo*=lerp(float3(1,1,1),float3(.69,.485,.36),stains);
      s.occlusion*=1-.12*tide;
    }
    s.smoothness=saturate(1-_Rough-_Weather*(wear.g*.21+.09*(wear.r-.5)));s.normalTS=half3(0,0,1);s.occlusion=ao;s.alpha=1;
    s.emission=_Glow.rgb;
    if(_Fracture>0){
      float2 rock=i.p.xz+i.p.y*float2(.67,-.84);
      float grime=coalNoise(rock*2.8);
      if(_Metallic<.1){
        float chips=coalNoise(rock*32.)+.33*coalNoise(rock*63.);
        float speck=smoothstep(.74,.97,chips);
        float aggregate=.41+.37*grime+.32*chips-.4*speck;
        s.albedo=lerp(s.albedo,float3(.4,.378,.349)*ao,.48)*aggregate;
      }
      float edge=saturate(.64-i.p.y+.33*grime);
      s.emission+=float3(1.48,.035,.01)*edge*(_Fracture-1.);
    }
    // Secondary light reflected from refractory brick onto the underside.
    float indirect=smoothstep(3.56,4.17,h)*(1-smoothstep(4.24,5.91,h));
    indirect*=(1-smoothstep(2.3,3.21,length(i.world.xz)))*saturate(.74-.5*n.y);
    s.emission+=indirect*float3(.59,.27,.078)*s.albedo*(1.8+.1*sin(_Time.y*4));
    // Grazing light from the open sky on the upper drum and trusswork.
    float jacket=smoothstep(2.25,4.4,h)*(1-smoothstep(3.09,3.68,radius));
    if(_Metallic>.28 && _Weather>.5 && jacket>0){
     float3 side=normalize(float3(-.84,.42,.29));
     float grazing=pow(saturate(1-dot(view,n)),3);
     float reflectance=pow(saturate(dot(reflect(-view,n),side)),8);
     float fill=saturate(dot(n,side)*.53+.52);
     s.emission+=jacket*(float3(.76,.844,1)*(s.albedo*(.116+fill*.53)+(.03+reflectance*.37)*grazing)
      + s.albedo*float3(1.3,.85,.49)*reflectance*.95)*(1-.58*wear.g);
    }
    if(_Molten>.5){
     float time=_Time.y*.105;
     float2 uv=p.xz;
     float2 shift=float2(coalNoise(uv*7+time),coalNoise(uv*9-time))-.5;
     uv+=shift*.079 + .019*(float2(coalNoise(uv*26+time),coalNoise(uv*32-time))-.5);
     float billow=.56*coalNoise(uv*8.7+time)+.31*coalNoise(uv*22-time)+.13*coalNoise(uv*67+time);
     float2 fissures=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rg;
     float crust=saturate(.84+.23*wear.r-.67*smoothstep(.98,1.29,length(i.p.xz)));
     float melt=saturate((billow-.36)*2.6 + fissures.r*.9+fissures.g*.27);
     float heat=melt*crust;
     float3 lava=lerp(float3(.041,.003,.001),float3(.94,.115,.003),heat*heat);
     lava=lerp(lava,float3(1.53,.84,.105),smoothstep(.72,1,heat));
     lava+=float3(.84,.91,.39)*smoothstep(.53,.83,billow)*saturate(fissures.r+.13);
     s.emission=(_Glow.rgb*lava)*(1+.16*sin(time*18+i.p.x*5));
     s.albedo=float3(.073,.032,.019)*wear.r;
    }
    half4 c=UniversalFragmentPBR(d,s);
    if(_Optic>.5){
     float3 axis=abs(i.p.z)>abs(i.p.x)?float3(0,0,sign(i.p.z)):float3(sign(i.p.x),0,0);
     float3 off=i.p-axis*dot(i.p,axis)-float3(0,7.45,0);
     float dist=length(off);
     float3 dome=TransformObjectToWorldNormal(normalize(axis*.192+off));
     float3 r=reflect(-view,dome);
     // Refracted aperture seen behind a convex optical surface.
     float3 localV=TransformWorldToObjectDir(view);
     float shiftR=length(off+.032*(localV-axis*dot(axis,localV)));
     float hot=exp2(-shiftR*shiftR*1520);
     float pupil=exp2(-shiftR*shiftR*331);
     float ring=1-smoothstep(.001,.005,abs(shiftR-.085));
     float band=pow(saturate(sin(shiftR*278)),6)*.073;
     float3 power=_Glow.rgb;
     if(dist<.164 && dot(power,power)>.005){
       float gain=.98+.045*sin(8.6*_Time.y);
       float3 hue=max(0,power-.49);
       c.rgb= .041*c.rgb + gain*(hue*(hot*4.8+pupil*.82+.036+.31*ring+band)+float3(7.4,6.2,5.5)*hot*hot);
     }
     float3 ray=normalize(TransformObjectToWorldDir(axis)*.85+float3(0,.91,0));
     float shadow=smoothstep(.13,.30,dist);
     float3 sheen=lerp(float3(.53,.7,.89),float3(1,1,.91),smoothstep(.54,.96,r.y));
     float fresnel=pow(1-saturate(dot(view,dome)),3);
     float streak=pow(saturate(dot(r,ray)),100);
     float sky=smoothstep(.45,.76,r.y)*(.078+.28*fresnel);
     float glint=pow(saturate(dot(r,normalize(ray+float3(.11,-.1,.04)))),520);
     c.rgb+=sheen*(sky+streak*.87+glint*3.8+.012)*(1-.26*shadow);
    }
    if(_Burn>0){
     float2 uv=i.p.xz+i.p.y*float2(.68,-.83);
     float crust=.62*coalNoise(uv*1.7)+.27*coalNoise(uv*6.5)+.11*coalNoise(uv*29.);
     float edge=crust+coalHash(floor(i.pos.xy))*.17-1.18*_Burn;
     clip(edge);
     c.rgb+=float3(3.,.48,.05)*saturate(1.-edge*12.)*saturate(_Burn*6.);
    }
    c.rgb=MixFog(c.rgb,i.fog);return c;
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
