Shader "DarkWoods/Hypnos/ReclaimedCourts"
{
 Properties
 {
  [MainTexture]_BaseMap("浸水地面", 2D)="gray"{}
  [Normal]_PavingN("细节法线",2D)="bump"{}
  _Dirt("碎砾",2D)="white"{}
  _Mud("腐叶",2D)="white"{}
  _Moss("旧路与青苔",2D)="white"{}
  _Variation("软噪声",2D)="gray"{}
  [Normal]_WaterN("水面法线",2D)="bump"{}
  _Contact("接地遮蔽",2D)="white"{}
  [NoScaleOffset]_Gate("海关倒影",Cube)="gray"{}
  [NoScaleOffset]_Yard("泵庭倒影",Cube)="gray"{}
  [NoScaleOffset]_Approach("引道倒影",Cube)="gray"{}
  _ForYard("泵庭",Float)=0
  _Planar("使用场地反射",Float)=1
  _Height("水位",Range(-.3,.3))=0
  _Ripple("扰动",Range(0,1))=.33
  _Silt("泥沙",Color)=(.79,.84,.8,1)
 }
 SubShader
 {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Name "Courtyard" Tags { "LightMode"="UniversalForwardOnly" }
   Cull Back ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_PavingN); TEXTURE2D(_Dirt); TEXTURE2D(_Mud); TEXTURE2D(_Moss);
   TEXTURE2D(_Variation); TEXTURE2D(_WaterN);
   TEXTURE2D(_Contact); SAMPLER(sampler_Contact);
   TEXTURECUBE(_Gate); SAMPLER(sampler_Gate);
   TEXTURECUBE(_Approach); TEXTURECUBE(_Yard);
   CBUFFER_START(UnityPerMaterial)
   float _ForYard, _Planar, _Height, _Ripple;
   half4 _Silt;
   CBUFFER_END
   struct A {float3 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V {float4 p:SV_POSITION; float3 w:TEXCOORD0; half fog:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A a){
    V v=(V)0;UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);
    v.w=TransformObjectToWorld(a.p);v.p=TransformWorldToHClip(v.w);v.fog=ComputeFogFactor(v.p.z);return v;
   }
   #define T(a,p) SAMPLE_TEXTURE2D(a,sampler_BaseMap,p)
   #define NOISE(p) T(_Variation,p).r
   float3 boxRay(float3 w,float3 r,float3 o,float3 b,float3 c){
    float3 v=(lerp(-b,b,step(0,r))-w+c)/(r+.00001);
    return w-o+r*max(1,min(min(v.x,v.z),v.y));
   }
   float pool(float2 p,float2 mid,float2 dims,float shear){
    float2 d=p-mid;
    d.x+=shear*d.y;
    return 1-length(d/dims);
   }
   half4 frag(V i):SV_Target{
    float2 p=i.w.xz;float t=_Time.y;
    float2 uv=float2(p.x*.987+p.y*.164,p.y*.987-p.x*.164);
    half3 stone=T(_BaseMap,p*.253).rgb;
    half3 old=T(_Moss,uv*.147).rgb;
    half3 dirt=T(_Dirt,uv*.38).rgb;
    half3 mud=T(_Mud,p*.35).rgb;
    half n1=NOISE(uv*.051+float2(.23,.46)),n2=NOISE(p*.147);
    half n3=NOISE(uv*.71),n4=NOISE(p*2.3);
    half3 nm=UnpackNormal(T(_PavingN,p*.253));
    half3 normal=normalize(half3(nm.x*.8,1,nm.y*.8));
    half n=n1*.55+n2*.28+n3*.12+n4*.05;
    float water=0,verge=0;float2 b;
    float2 q=p+float2((n2-.45)*1.65,(n3-.54)*.73);
    float wave=distance(p,float2(-72.6,62.5));
    if(_ForYard>.5){
     water=max(pool(q,float2(-69,56),float2(7.63,10.9),.35),pool(q,float2(-59,52.2),float2(5.67,4.4),-.88));
     water=max(water,pool(q,float2(-63.5,43.8),float2(4.87,2.98),.62));
     b=abs(p-float2(-66,52));verge=max(b.x,b.y);
    }else{
     water=max(pool(q,float2(-5,-2.88),float2(3.71,8.74),-.26),pool(q,float2(6.9,2.58),float2(4.74,2.67),-.66));
     water=max(water,max(pool(q,float2(-1.42,-15.9),float2(2.88,6.54),-.42),pool(q,float2(2.63,-25.7),float2(2.66,5.8),-.27)));
     water=max(water,pool(q,float2(-3.5,10.62),float2(5.9,3.24),.45));
     b=abs(p);verge=p.y<-16?12+abs(p.x-1.1):max(b.x,b.y);
    }
    half contact=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,(p+float2(88,44))/float2(112,120)).r;
    float depth=water+_Height+(n-.47)*1.68+(n3-.46)*.21+(n4-.44)*.09-.44*(dirt.r-.11);
    half damp=smoothstep(-.24,.14,depth);
    half wet=smoothstep(-.008,.044,depth);
    half edge=smoothstep(10.3,15.6,verge+n*4-2);
    half grassy=saturate((n-.31)*1.7+.3*edge);
    half3 color=lerp(stone*1.27,old*1.37,grassy);
    color=lerp(color,dirt,saturate((n2-.39)*1.48+.27*edge+.13));
    color=lerp(color,mud,smoothstep(.38,.8,.27*edge+.65*n+.25*n3));
    color*=lerp(1.16,.5,damp)*(.81+n*.43);
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.w+float3(0,.055,0)));
    half3 ambient=SampleSH(half3(0,1,0));
    float3 v=GetWorldSpaceNormalizeViewDir(i.w);
    half3 illumination=ambient*contact+sun.color*(saturate(dot(normal,sun.direction))*.32*sun.shadowAttenuation);
    color*=illumination*_Silt.rgb*lerp(.52,1,contact);
    if(wet>0&&_Planar>.5){
     float2 speed=float2(.022,.016)*t;
     float2 tilt=UnpackNormal(T(_WaterN,p*.21+speed)).xy;
     tilt+=UnpackNormal(T(_WaterN,uv.yx*.35-speed)).xy;
     tilt+=float2(NOISE(uv*.71+speed),NOISE(uv.yx*.67-speed))-.5;
     float rings=sin(wave*14-t*5+n3)*.28*saturate(1-wave*.14);
     float3 wNormal=normalize(float3((tilt.x+rings)*_Ripple*.12,1,(tilt.y+rings)*_Ripple*.12));
     float3 reflection=reflect(-v,wNormal);
     half fres=pow(1-saturate(dot(v,wNormal)),3);
     half3 env;
     if(_ForYard>.5){
      env=SAMPLE_TEXTURECUBE_LOD(_Yard,sampler_Gate,boxRay(i.w,reflection,float3(-67.2,.49,52.25),float3(16,16,16),float3(-66,0,52)),.85).rgb;
     }else if(p.y<-16){
      env=SAMPLE_TEXTURECUBE_LOD(_Approach,sampler_Gate,boxRay(i.w,reflection,float3(1.5,.41,-26.8),float3(5,10,12),float3(1.4,0,-26)),1).rgb;
     }else{
      env=SAMPLE_TEXTURECUBE_LOD(_Gate,sampler_Gate,boxRay(i.w,reflection,float3(-1.4,.39,-7.39),float3(16,12,16),float3(0,0,0)),.85).rgb;
     }
     half spec=pow(saturate(dot(reflection,sun.direction)),350)*sun.shadowAttenuation;
     half3 floorWet=lerp(color,half3(.026,.063,.055)*illumination*contact,saturate(depth*1.8));
     half3 lake=lerp(floorWet,env*half3(.74,.86,.86),.16+.7*fres);
     color=lerp(color,lake+spec*sun.color,wet);
    }
    return half4(MixFog(color,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
