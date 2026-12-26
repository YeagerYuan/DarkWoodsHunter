Shader "DarkWoods/Marine/Aerated surface"
{
 Properties { _Pulse("Pulse",Vector)=(0,0,0,0) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent"}
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Pulse;
 CBUFFER_END
 struct vary {float4 pos:SV_POSITION;float2 p:TEXCOORD0;float fog:TEXCOORD1;};
 vary vert(float3 v:POSITION,float2 uv:TEXCOORD0){
  vary o;o.p=uv*2-1;
  o.pos=TransformObjectToHClip(v);o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 float hash(float2 p){float3 a=frac(p.xyx*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);}
 float noise(float2 p){
  float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
  return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
 }
 half4 frag(vary i):SV_Target{
  float t=_Pulse.x;
  float2 uv=i.p*(1.5-.57*t)+_Pulse.y;
  float a=noise(uv*6+t*.7),b=noise(uv*33-a-t),c=noise(uv*127+b);
  float r=length(i.p)+.157*(a-.5)+.072*(b-.5);
  float x=r-.45*t;
  float crest=exp(-abs(x-.42)*46)+.61*exp(-abs(x-.28)*28);
  float mixfoam=saturate(crest+.7*a+.66*b+.54*c-.696);
  float alpha=saturate(mixfoam*1.4+.18)*smoothstep(0,.17,t)*(1-smoothstep(.61,1,t))*(1-smoothstep(.44,.53,x));
  float3 col=lerp(float3(.047,.157,.204),float3(.78,.897,.98),mixfoam);
  return half4(MixFog(col,i.fog),alpha*.92);
 }
 ENDHLSL
 }
 }
}
