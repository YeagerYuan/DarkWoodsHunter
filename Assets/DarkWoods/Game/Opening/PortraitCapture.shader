Shader "Endflower/PortraitCapture"
{
 Properties { _Map("兰",2D)="white"{} _Metal("枪",Float)=0 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Map); SAMPLER(sampler_Map);
   CBUFFER_START(UnityPerMaterial)
    float _Metal;
    float4 _Slide, _Lock, _Bore;
   CBUFFER_END
   struct F { float4 pos:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;half4 color:COLOR;float3 world:TEXCOORD2; };
   F vert(float4 v:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,half4 c:COLOR){
    F o;o.pos=TransformObjectToHClip(v.xyz);o.n=TransformObjectToWorldNormal(n);o.uv=uv;o.color=c;o.world=TransformObjectToWorld(v.xyz);return o;
   }
   half4 frag(F i):SV_Target{
    float3 n=normalize(i.n);
    float key=saturate(dot(n,normalize(float3(.41,.75,.55))));
    float rim=pow(1-saturate(abs(n.z)),2.4);
    float3 rgb=SAMPLE_TEXTURE2D(_Map,sampler_Map,i.uv).rgb;
    float3 lit=rgb*(float3(.53,.55,.63)+key*float3(.71,.65,.53))+rim*float3(.055,.052,.048);
    if(_Metal>.5){
     float fresnel=pow(1-saturate(abs(n.z)),3.1);
     float specular=pow(saturate(dot(n,normalize(float3(-.36,.6,.7)))),18);
     float satin=.006+.037*key+.095*fresnel+.08*specular;
     if(_Metal>1.5){
      float light=satin*(.84+1.73*i.color.r)+.085*pow(abs(n.y),20);
      if(i.color.g>.7) return half4(lerp(float3(.07,.018,.019),float3(.53,.18,.145),key),.45);
      return half4(light*float3(1,.978,.951),.45);
     }
     float band=.028*pow(abs(n.x),6)+.12*pow(abs(n.y),14)+.26*specular;
     float height=dot(i.world-_Lock.xyz,_Slide.xyz);
     float lengthwise=dot(i.world-_Lock.xyz,_Bore.xyz);
     float3 finish=(satin+band)*float3(.91,.96,1.01)+.018;
     float body=step(-.070,lengthwise)*step(lengthwise,.118);
     float stripe=smoothstep(.019,.021,height)*(1-smoothstep(.043,.046,height))*body;
     float hairline=(1-smoothstep(.0006,.0016,abs(height-.0203)))*body;
     float sight=(1-smoothstep(.001,.003,abs(height-.038)))*(1-smoothstep(.001,.004,abs(lengthwise-.108)));
     finish+=stripe*(.09+.34*key+.15*fresnel)*float3(1,.973,.894);
     finish=lerp(finish,float3(.58,.08,.125),hairline);
     finish+=sight*float3(.11,.61,.9);
     return half4(finish,.45);
    }
    return half4(lit,1);
   }
   ENDHLSL
  }
 }
}
