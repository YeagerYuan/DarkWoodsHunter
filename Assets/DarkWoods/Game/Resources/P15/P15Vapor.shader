Shader "DarkWoods/Stack vapor" {
Properties { _Core("Charged vapour",Float)=0 }
SubShader{
 Tags{"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass{
 ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Core;
 CBUFFER_END
 struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR; float3 radial:TEXCOORD1;};
 V vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR){
 V o;o.radial=TransformObjectToWorldDir(p.xyz,false);o.p=TransformObjectToHClip(p.xyz);o.uv=uv;o.color=c;return o;}
 float ember(float2 v){
    float3 a=frac(v.xyx*float3(.1397,.1279,.1313));a+=dot(a,a.zxy+32.26);
    return frac(a.y*(a.x+a.z));
 }
 float layer(float2 v){
    float2 a=floor(v),b=frac(v);b=b*b*(3-2*b);
    return lerp(lerp(ember(a),ember(a+float2(1,0)),b.x),
                lerp(ember(a+float2(0,1)),ember(a+1),b.x),b.y);
 }
 half4 frag(V i):SV_Target{
 if(_Core>.5){
    float incidence=dot(normalize(i.radial),GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(float3(0,0,0))));
    float f=saturate(incidence);
    float hot=pow(f,11);
    return half4(lerp(float3(.59,.73,.88),float3(4,4.7,5.1),hot),smoothstep(.24,1,f)*(.41+.59*hot));
 }
 float2 p=i.uv*2-1;
 float tick=_Time.y*.63;
 float2 curl=p*2.65+float2(.5*tick,.38*tick);
 float2 drift=float2(layer(curl),layer(curl.yx+float2(31,-5.7)))-.5;
 float2 flow=curl+drift*.83;
 float cloud=layer(flow)*.5+layer(flow*2.52-tick)*.26+layer(flow*6.13+tick)*.16+layer(flow*13.7)*.08;
 float radius=length(p+drift*.24);
 float density=saturate((.704-radius)*1.55+(cloud-.36)*1.3);
 density*=1-smoothstep(.64,1.035,radius);
 float scatter=.59+.88*cloud+.19*drift.x;
 float heat=max(0,i.color.r-i.color.b);
 half3 rgb=i.color.rgb*scatter+heat*heat*max(0.0,cloud-.35)*half3(3.1,1.28,.245);
 return half4(rgb,i.color.a*density*.69);}
 ENDHLSL
 }
}
}
