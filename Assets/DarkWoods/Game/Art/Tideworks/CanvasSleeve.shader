Shader "DarkWoods/Harbour/Laminated sleeve"
{
 Properties{
   [MainColor]_BaseColor("织带与压件",Color)=(.08,.07,.07,1)
   _Ripstop("纤维与磨蚀",2D)="grey"{}
   _Metallic("金属度",Range(0,1))=.2
   _Gloss("光滑度",Range(0,1))=.35
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass{
   Name "Cuff"
   Tags{"LightMode"="UniversalForwardOnly"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Ripstop);SAMPLER(sampler_Ripstop);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;float _Metallic,_Gloss;
   CBUFFER_END
   struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;float3 local:TEXCOORD2;half3 light:TEXCOORD3;};
   V Vert(float3 p:POSITION,float3 n:NORMAL){
    V o;o.world=TransformObjectToWorld(p);o.n=TransformObjectToWorldNormal(n);
    o.local=p;o.pos=TransformWorldToHClip(o.world);
    o.light=VertexLighting(o.world,o.n);return o;
   }
   half4 Frag(V i):SV_Target{
    float3 n=normalize(i.n);
    float2 uv=float2(i.local.x+i.local.z*.735,i.local.y);
    float2 bias=float2(uv.x+uv.y,uv.x-uv.y)*326;
    float2 thread=sin(bias*6.283185)*saturate(1-fwidth(bias)*1.63);
    float2 r=abs(frac(uv*131)-.5);
    float weave=thread.x*thread.y;
    float stitch=1-smoothstep(.014,.045+length(fwidth(uv))*18,min(r.x,r.y));
    float3 grain=SAMPLE_TEXTURE2D(_Ripstop,sampler_Ripstop,uv*5.27).rgb;
    float3 sand=SAMPLE_TEXTURE2D(_Ripstop,sampler_Ripstop,uv*2.08).rgb;
    float ink=saturate(grain.r*.27+grain.g*.47+sand.b*.52);
    float3 col=_BaseColor.rgb*(.715+.57*ink+.25*(grain.b-.5));
    col*=1+(.145*stitch+.145*weave)*(1-_Metallic);
    float salt=smoothstep(.645,.852,ink);
    col+=float3(.054,.045,.034)*salt;
    float y=i.local.y;
    float edge=min(abs(y-.091)-.0135,abs(y-.203)-.0118);
    float ao=1.-.43*exp(-max(.0,edge)*241)*step(.0,edge);
    InputData d=(InputData)0;
    d.positionCS=i.pos;d.positionWS=i.world;d.normalWS=n;d.vertexLighting=i.light;
    d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
    d.bakedGI=max(SampleSH(n),float3(.276,.306,.368));
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
    d.shadowCoord=TransformWorldToShadowCoord(i.world);d.shadowMask=1;
    SurfaceData s=(SurfaceData)0;
    s.albedo=col*ao;s.metallic=_Metallic;s.smoothness=saturate(_Gloss-.18*(grain.b-.4)-.143*salt);
    s.normalTS=half3(0,0,1);s.occlusion=ao;s.alpha=1;s.emission=col*.157;
    return UniversalFragmentPBR(d,s);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}