Shader "DarkWoods/Marine/Enamel"
{
 Properties { _Core("Optical emitter",Color)=(1,.026,.006,1) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
  Tags {"LightMode"="UniversalForward"}
  Cull Off
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  CBUFFER_START(UnityPerMaterial)
  float4 _Core;
  CBUFFER_END
  struct Output {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 normal:TEXCOORD1;float4 coat:COLOR;float3 local:TEXCOORD2;float fog:TEXCOORD3;};
  Output vert(float3 v:POSITION,float3 n:NORMAL,float4 c:COLOR){
   Output o;o.ws=TransformObjectToWorld(v);o.normal=TransformObjectToWorldNormal(n);o.pos=TransformWorldToHClip(o.ws);
   o.fog=ComputeFogFactor(o.pos.z);o.coat=c;o.local=v;return o;
  }
  float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
  half4 frag(Output i):SV_Target {
   float3 n=normalize(i.normal),v=GetWorldSpaceNormalizeViewDir(i.ws);
   float3 base=i.coat.rgb*i.coat.rgb;
   float code=round(i.coat.a*255);
   float grit=lerp(hash(floor(i.local*223)),.5,.49);
   float scrape=step(.994,hash(floor(i.local*float3(112,69,8))))*step(.34,grit);
   base=lerp(base*(.81+grit*.24),float3(.33,.32,.29),scrape*.19);
   Light sun=GetMainLight();
   float3 h=SafeNormalize(sun.direction+v);
   float rim=pow(1-saturate(dot(n,v)),4);
   float3 reflected=reflect(-v,n);
   float3 sky=lerp(float3(.065,.072,.084),float3(.59,.72,.85),smoothstep(-.24,.33,reflected.y));
   float3 ambient=clamp(SampleSH(n),.14,.72);
   float3 light=ambient*.48+float3(.136,.146,.16)+min(sun.color,1.75)*(.405*saturate(dot(n,sun.direction)));
   float spec=pow(saturate(dot(n,h)),26)*.111+pow(saturate(dot(n,h)),116)*.164;
   float3 rgb=base*light+sky*(.029+.158*rim)+min(sun.color,2)*spec;
   if(code==15 || code==19 || code==20)rgb=_Core.rgb*(code==20?13:code==19?5:.93)+spec+(code==20?1.07:code==19?.088:.008)+_Core.b*float3(.03,.095,.63);
   if(code==17)rgb=float3(.04,.87,1.65);
   if(code==18)rgb=float3(2.8,.95,.16);
   return half4(MixFog(rgb,i.fog),1);
  }
  ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
