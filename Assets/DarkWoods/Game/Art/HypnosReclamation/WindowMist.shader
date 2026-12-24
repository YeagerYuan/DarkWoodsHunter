Shader "DarkWoods/Hypnos/WindowMist"
{
 Properties
 {
  _Density("受光水汽浓度",Range(0,.05))=.012
  _Tint("散射色",Color)=(1,.971,.825,1)
 }
 SubShader
 {
  Tags { "Queue"="Transparent-60" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Name "SunlitVapour"
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Front ZWrite Off ZTest Always
   Blend One One
   ColorMask RGB
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #define _SURFACE_TYPE_TRANSPARENT 1
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Density;
   half4 _Tint;
   CBUFFER_END
   struct Input{float4 v:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Interp{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 centre:TEXCOORD1;float3 halfsize:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
   Interp vert(Input i){
    Interp o=(Interp)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.w=TransformObjectToWorld(i.v.xyz);
    o.p=TransformWorldToHClip(o.w);
    // The local volume uses the library's unrotated 3.5 x 0.2 x 3.5 m factory floor mesh.
    o.centre=TransformObjectToWorld(float3(0,.1,0));
    o.halfsize=abs(TransformObjectToWorld(float3(1.75,.2,1.75))-o.centre);
    return o;
   }
   half4 frag(Interp i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    if(unity_OrthoParams.w>0.5||_Density<=0)return 0;
    float3 origin=GetCameraPositionWS();
    float3 ray=normalize(i.w-origin);
    float2 uv=i.p.xy/_ScaledScreenParams.xy;
    float3 rel=origin-i.centre;
    float3 inv=rcp(ray+1.e-6);
    float3 nearT=-rel*inv-i.halfsize*abs(inv);
    float entry=max(0,max(nearT.x,max(nearT.y,nearT.z)));
    float raw=SampleSceneDepth(uv);
    #if !UNITY_REVERSED_Z
      raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
    #endif
    float3 surface=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
    float farT=min(52,min(length(i.w-origin),length(surface-origin)));
    float span=farT-entry;
    if(span<.03)return 0;
    const int count=10;
    float jitter=frac(52.982*frac(dot(i.p.xy,float2(.06711056,.00583715))));
    float3 pos=origin+ray*(entry+jitter*span/count);
    float3 stepLen=ray*(span/count);
    float3 wsToVolume=rcp(i.halfsize);
    half amount=0;
    [unroll]for(int t=0;t<count;t++){
     half3 d=(pos-i.centre)*wsToVolume;
     half k=saturate(1-dot(d,d));
     half light=MainLightRealtimeShadow(TransformWorldToShadowCoord(pos));
     amount+=k*k*max(.0h,light-.14h);
     pos+=stepLen;
    }
    Light sun=GetMainLight();
    half glow=pow(saturate(dot(ray,sun.direction)),4);
    half f=amount*span/count*_Density*(.45+glow*1.3);
    return half4(sun.color*_Tint.rgb*f*saturate((50-entry)*.05),0);
   }
   ENDHLSL
  }
 }
}
