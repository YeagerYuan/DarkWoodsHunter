Shader "Endflower/LanPortrait"
{
 Properties {
  _Map ("靴子与长袜底色", 2D)="white"{}
  _Ink ("局部描边宽度",Float)=0
  [Enum(UnityEngine.Rendering.CullMode)] _Cull("剔除",Float)=0
 }
 SubShader {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Cull [_Cull] ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Map); SAMPLER(sampler_Map);
   CBUFFER_START(UnityPerMaterial)
    float4 _Map_ST;
    float _Ink;
   CBUFFER_END
   struct V {float4 pos:SV_POSITION; float3 n:TEXCOORD0; float2 uv:TEXCOORD1;float4 tint:TEXCOORD2;};
   V vert(float3 v:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0, float2 rg:TEXCOORD1, float2 blueGroup:TEXCOORD2){
    V o;
    o.n=TransformObjectToWorldNormal(n);
    float3 p=TransformObjectToWorld(v);
    if(_Ink>0)p+=(o.n-GetWorldSpaceNormalizeViewDir(p)*.55)*_Ink;
    o.pos=TransformWorldToHClip(p);
    o.uv=uv;
    o.tint=float4(rg.xy,blueGroup.x,blueGroup.y*64);
    return o;
   }
   half4 frag(V i):SV_Target{
    float3 n=normalize(i.n);
    float id=round(i.tint.a);
    float3 c=i.tint.rgb;
    if(_Ink>0){
     if(id==5)return half4(.135,.038,.037,1);
     return half4(id>29 ? (c.r>c.b?float3(.070,.008,.018):float3(.025,.048,.102)) :float3(.014,.012,.022),1);
    }
    float k=.5+.5*dot(n,float3(.405,.698,.59));
    k+=saturate(-n.z)*(id>29?.385:.48);
    float f=pow(saturate(1-abs(n.z)),3.6);
    if(id==7 || id==16 || id==19 || id==28 || id==37)return half4(c,1);
    if(id>29){
     float3 shade=lerp(float3(.45,.48,.64),float3(.68,.76,.93),smoothstep(.25,.44,k));
     shade=lerp(shade,float3(.90,.93,1),smoothstep(.445,.517,k));
     shade=lerp(shade,1,smoothstep(.52,.95,k));
     c*=shade;
     c+=f*float3(.064,.076,.098)+.018*pow(saturate(dot(reflect(float3(0,0,-1),n),float3(.46,.68,.57))),10);
    }else if(id==5 || id==6 || id==4 || id==3){
     float3 shade=lerp(float3(.84,.52,.46),float3(1,.85,.83),smoothstep(.13,.36,k));
     c*=lerp(shade,1,smoothstep(.35,.76,k));
    }else if(id==1 || id==2){
     c=SAMPLE_TEXTURE2D(_Map,sampler_Map,i.uv).rgb;
     c*=.78+.30*smoothstep(.29,.72,k);
     c+=.019*f;
     if(id==2){
      c+=.0035+pow(saturate(dot(n,normalize(float3(.37,.71,.6)))),15)*.031;
      c+=.017*pow(saturate(dot(n,normalize(float3(.58,.21,-.77)))),12);
     }
    }else if(id==26 || id==27){
     c*=.34+.71*k;
     c+=float3(.49,.65,.79)*pow(saturate(dot(n,normalize(float3(.82,.31,.47)))),9)+.13*f;
    }else{
     float3 shade=lerp(float3(.40,.35,.47),float3(.76,.72,.79),smoothstep(.34,.409,k));
     c*=lerp(shade,float3(.98,.968,.965),smoothstep(.416,.85,k));
     c+=.006*f;
    }
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
