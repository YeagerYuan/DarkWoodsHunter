Shader "DarkWoods/Marine/Deck Torrent"
{
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-8" "RenderType"="Transparent"}
 Pass {
 Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Clock,_Tail;
 CBUFFER_END
 struct Vary {
  float4 pos:SV_POSITION;
  float3 n:TEXCOORD0;
  float3 world:TEXCOORD1;
  float3 wave:TEXCOORD2;
  float fog:TEXCOORD3;
  float3 flow:TEXCOORD4;
 };
 float hash(float2 p){float3 a=frac(p.xyx*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);}
 float noise(float2 p){
  float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
  return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
 }
 Vary vert(float3 centre:POSITION,float3 radial:NORMAL,float4 sampleData:TEXCOORD0,float4 travel:TEXCOORD1){
  Vary o;
  float t=sampleData.x,seed=sampleData.z;
  float flight=sampleData.y;
  float life=.93*flight;
  if(sampleData.w<0){
   float a=hash(float2(t,seed)),b=hash(float2(seed,t+1));
   float size=-sampleData.w;
   float phase=1+_Clock/flight-.75*a*a*a;
   float angle=seed*6.283185;
   float3 d=travel.xyz;
   float3 spread=float3(cos(angle),b-.55,sin(angle));
   float3 pos=centre+phase*d;
   pos.y+=4*phase*(1-phase)*travel.w;
   pos+=spread*(.32+sin(phase*3.14159)*(1+2.2*b));
   float3 velocity=d+float3(0,4*(1-2*phase)*travel.w,0);
   if(t>.79){
    phase=(_Clock/_Tail-.27*a)*1.48;
    pos=centre+d+phase*(normalize(d)*3.7+spread*3.4);
    pos.y+=4*phase*(1-phase)*(1+2.5*b);
    velocity=normalize(d)*3.7+spread*3.4+float3(0,4*(1-2*phase)*(1+2.5*b),0);
   }
   float opacity=smoothstep(0,.095,phase)*(1-smoothstep(.82,1,phase));
   opacity*=1-smoothstep(.55,1,_Clock/_Tail);
   float3 right=UNITY_MATRIX_I_V._m00_m10_m20;
   float3 up=UNITY_MATRIX_I_V._m01_m11_m21;
   float3 v=TransformObjectToWorldDir(velocity);
   float2 along=normalize(float2(dot(v,right),dot(v,up))+.00001);
   float stretch=lerp(2.8,.98,smoothstep(.053,.18,size));
   float2 quad=radial.x*float2(along.y,-along.x)+radial.y*stretch*along;
   o.world=TransformObjectToWorld(pos)+size*opacity*(quad.x*right+quad.y*up);
   o.flow=0;
   o.pos=TransformWorldToHClip(o.world);
   o.fog=ComputeFogFactor(o.pos.z);
   o.n=float3(radial.xy,size);
   o.wave=float3(opacity,-1,seed);
   return o;
  }
  float lag=(_Clock+(1-t)*flight)/life;
  float f=dot(radial,float3(2.2,3.1,-4.7));
  float ripple=sin(25*lag+f+seed*43)+.69*sin(t*74+f*2-_Clock*31+seed*14);
  float width=(.72+.18*ripple+.49*exp(-abs(lag-.085)*16))*(1+.23*sin(t*23+seed*4));
  float r=sampleData.w*width*(1-.77*smoothstep(.03,.87,lag))*smoothstep(-.04,.035,lag);
  centre+=float3(sin(19*lag+seed),cos(18*lag),sin(13*lag+3*seed))*lag*.49;
  o.n=TransformObjectToWorldNormal(radial);
  o.world=TransformObjectToWorld(centre+radial*r);
  o.pos=TransformWorldToHClip(o.world);
  o.wave=float3(lag,t,seed);
  // 水体局部坐标随浪头流动，沿弧长和横截面同时打碎高光。
  o.flow=radial*r+normalize(travel.xyz)*lag*length(travel.xyz)*.79;
  o.fog=ComputeFogFactor(o.pos.z);
  return o;
 }
 half4 frag(Vary i):SV_Target{
  float lag=i.wave.x;
  float fade=smoothstep(.84,3.3,distance(i.world,GetCameraPositionWS()));
  if(i.wave.y<0){
   float halo=saturate(1-dot(i.n.xy,i.n.xy));
   float mist=smoothstep(.055,.16,i.n.z);
   float grain=noise(i.n.xy*7+i.wave.z*30);
   float alpha=lag*halo*lerp(.70,.34,mist)*lerp(1,grain,mist);
   return half4(MixFog(float3(.62,.83,.94),i.fog),alpha*fade);
  }
  clip(min(lag,1-lag));
  float3 n=normalize(i.n);
  float3 view=GetCameraPositionWS()-i.world;
  float rim=1-saturate(dot(n,normalize(view)));
  float3 q=i.flow;
  float seed=i.wave.z*47;
  float2 uv=float2(q.x+.51*q.y,q.z-.79*q.y)+seed;
  float a=noise(uv*2.2);
  float b=noise(float2(q.z+.72*q.x,q.y-.39*q.x)*5.5+seed+a*1.35);
  float c=noise(uv*17.3+2*b);
  float grit=noise(float2(q.x+.45*q.z,q.y+.62*q.z)*43+seed+1.9*c);
  float crest=1-smoothstep(.02,.23,lag);
  float froth=saturate(.68*a+.76*b+.64*c+.51*grit+.13*n.y+.27*crest-.99);
  float3 col=lerp(float3(.073,.265,.35),float3(.76,.91,.97),froth);
  float p=lag+.12*(b-.5)+.15*(a-.5);
  float alpha=smoothstep(0,.06,p)*(1-smoothstep(.34,.98,p))*(.62+.36*froth);
  alpha*=fade*(1-smoothstep(.04,1,_Clock/_Tail));
  alpha*=smoothstep(.18,.56,.56*b+.45*c+.32*a+.23*grit-.48*lag-.14*rim);
  return half4(MixFog(col,i.fog),alpha);
 }
 ENDHLSL
 }
 }
}
