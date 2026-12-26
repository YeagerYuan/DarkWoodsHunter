Shader "DarkWoods/Marine/Spindrift"
{
 Properties { _MainTex("Blender foam",2D)="black"{} _JetShape("Sample",Vector)=(0,0,0,0) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" "DisableBatching"="True"}
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _JetShape;
 float _Seed;
 CBUFFER_END
 struct Out{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float fog:TEXCOORD1;float distanceWS:TEXCOORD2;};
 Out vert(float4 vertex:POSITION,float2 uv:TEXCOORD0){
  Out o;
  float3 root=TransformObjectToWorld(float3(0,0,0));
  float3 right=UNITY_MATRIX_I_V._m00_m10_m20;
  right.y=0;
  right*=rsqrt(max(dot(right,right),.0001));
  float lean=step(_JetShape.w,.26)*(_Seed-.5)*.29*(uv.y-.19)*sin(3.14159*_JetShape.x);
  float3 pos=root+right*(vertex.x*.5+lean)*_JetShape.y+float3(0,(.5+vertex.y*.5-_JetShape.w)*_JetShape.z,0);
  o.distanceWS=distance(root,GetCameraPositionWS());o.pos=TransformWorldToHClip(pos);o.uv=uv;o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 half4 cell(float f,float2 uv){
  float row=floor(f*.2);
  return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,(float2(f-row*5,4-row)+.006+.988*uv)*.2);
 }
 half4 frag(Out i):SV_Target{
  float f=clamp(_JetShape.x*24,0,24);
  half4 foam=lerp(cell(floor(f),i.uv),cell(min(24,floor(f)+1),i.uv),frac(f));
  float nearFade=smoothstep(.35,3.15,i.distanceWS);
  float visible=nearFade*smoothstep(0,.057,_JetShape.x)*(1-smoothstep(.879,1,_JetShape.x));
  float jet=step(_JetShape.w,.26);
  visible*=lerp(smoothstep(.258,.397,i.uv.y),(.52+.26*_Seed)*smoothstep(.139,.229,i.uv.y),jet);
  float tip=jet*smoothstep(.56,.82,i.uv.y);
  visible*=1-.32*tip;
  half4 mist=lerp(cell(floor(f),i.uv+float2(.006,-.012)),cell(min(24,floor(f)+1),i.uv+float2(-.006,-.012)),frac(f));
  foam=lerp(foam,mist,tip*.43);
  float3 c=foam.rgb*float3(.82,.95,1.04)+float3(.028,.068,.097);
  return half4(lerp(c,MixFog(c,i.fog),.71),visible*foam.a);
 }
 ENDHLSL
 }
 }
}
