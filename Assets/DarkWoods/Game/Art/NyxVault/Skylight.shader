Shader "DarkWoods/Nyx/井口天光"
{
 Properties
 {
  _Tint("尘雾",Color)=(.72,.85,.95,1)
  _Amount("透光强度",Range(0,3))=1
 }
 SubShader
 {
  Tags {"Queue"="Transparent-60" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Tags {"LightMode"="SRPDefaultUnlit"}
   Cull Front ZWrite Off ZTest Always
   Blend One One ColorMask RGB
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Tint;
   float _Amount;
   CBUFFER_END
   struct A{float4 p:POSITION;};
   struct B{float4 p:SV_POSITION;float3 w:TEXCOORD0;};
   B Vert(A a)
   {
    B b;b.w=TransformObjectToWorld(a.p.xyz);b.p=TransformWorldToHClip(b.w);return b;
   }
   half4 Frag(B i):SV_Target
   {
    float2 uv=GetNormalizedScreenSpaceUV(i.p);
    float depth=SampleSceneDepth(uv);
    #if !UNITY_REVERSED_Z
       depth=lerp(UNITY_NEAR_CLIP_VALUE,1.,depth);
    #endif
    float3 hit=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
    float3 eye=GetCameraPositionWS();
    float span=min(distance(eye,hit),distance(eye,i.w));
    float3 dir=normalize(i.w-eye);
    float stepLen=span/19.;
    float jitter=frac(52.982*frac(dot(i.p.xy,float2(.06711056,.00583715))));
    float3 pos=eye+stepLen*jitter*dir;
    half intensity=0.;
    [unroll]for(int k=0;k<19;k++)
    {
      float2 xz=pos.xz+(pos.y-23.)*float2(.132,.034);
      float s=saturate(pos.y*.042);
      float r2=dot(xz,xz);
      float aperture=1.-smoothstep(6.,87.-65.*s,r2);
      float roll=saturate(.62+.23*cos(xz.x*3.68+xz.y*.54)+.14*cos(xz.x*1.2-xz.y*.24));
      float scatter=(.00084+.096*s*s)*aperture*roll+(.00084+.009*s*s)*exp(-r2*.011);
      float high=smoothstep(4.,18.,pos.y);
      float facing=pow(saturate(dot(dir,normalize(float3(-eye.x,16.-eye.y,-eye.z)+.001))),4.);
      scatter+=high*high*exp(-r2*.031)*.043*facing*roll;
      float penumbra=exp(-r2*.095);
      scatter+=penumbra*(.001+.022*high*high)*(.56+.44*roll);
      scatter+=.009*exp(-r2*.034)*exp(-max(0.,pos.y)*.416);
      float mist=exp(-max(pos.y,0.)*3.1)*.016*smoothstep(8.,20.,length(pos.xz));
      scatter*=lerp(.764,1.,smoothstep(13.47,17.42,pos.y));
      intensity+=scatter+mist;
      pos+=dir*stepLen;
    }
    float grate=(1.-smoothstep(1.92,2.05,length(hit.xz)))*(1.-smoothstep(.06,.31,abs(hit.y)));
    return half4(_Tint.rgb*(intensity*stepLen*_Amount*lerp(1.,.072,grate)),1);
   }
   ENDHLSL
  }
 }
}
