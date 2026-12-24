Shader "DarkWoods/AfterRain/WaterAndSilt"
{
 Properties
 {
  [MainTexture]_BaseMap("材质",2D)="white"{}
  _Noise("流向",2D)="gray"{}
  [Normal]_Normal("水纹",2D)="bump"{}
  [MainColor]_BaseColor("色调",Color)=(1,1,1,1)
  [NoScaleOffset]_Gate("海关倒影",Cube)="black"{}
  [NoScaleOffset]_Yard("泵庭倒影",Cube)="black"{}
  [NoScaleOffset]_Approach("引道倒影",Cube)="black"{}
  _Mode("泥、水、落水、喷溅、雾、接地",Float)=0
  _Rate("流速",Float)=1
  _Scale("纹理比例",Float)=.48
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Name "AfterRain"
   Tags {"LightMode"="UniversalForwardOnly"}
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
   TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
   TEXTURECUBE(_Gate); SAMPLER(sampler_Gate);
   TEXTURECUBE(_Yard); SAMPLER(sampler_Yard);
   TEXTURECUBE(_Approach); SAMPLER(sampler_Approach);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    float _Mode,_Rate,_Scale;
   CBUFFER_END
   struct A{float4 pos:POSITION;float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float2 uv:TEXCOORD1;float fog:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO};
   V vert(A a){
    V o=(V)0; UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.w=TransformObjectToWorld(a.pos.xyz);
    o.pos=TransformWorldToHClip(o.w);o.fog=ComputeFogFactor(o.pos.z);o.uv=a.uv;return o;
   }
   #define NS(a) SAMPLE_TEXTURE2D(_Noise,sampler_Noise,a).r
   #define TX(a) SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,a)
   float3 BoxRay(float3 world,float3 dir,float3 origin,float3 extent,float3 center){
    float3 edge=lerp(-extent,extent,step(0,dir));
    float3 v=(edge-world+center)/(dir+.00005);
    float far=max(1,min(min(v.x,v.z),v.y));
    return (world-origin) + dir*far;
   }
   half4 frag(V i):SV_Target{
    float2 u=i.uv,p=i.w.xz,q=2*u-1;
    float t=_Time.y*_Rate, d=length(q);
    half3 c=_BaseColor.rgb; half a=_BaseColor.a;
    if(_Mode<1.5){
     float2 tc=p*_Scale;float n=NS(p*.19)*.62+NS(p*.82)*.28+NS(p*3.1)*.10;
     float f=d+.61*(n-.51)+.035*sin(q.y*13+q.x*7);
     Light key=GetMainLight(TransformWorldToShadowCoord(i.w+float3(0,.045,0)));
     half3 light=SampleSH(half3(0,1,0))+.31*key.color*saturate(key.direction.y)*key.shadowAttenuation;
     if(_Mode<.5){
      half4 tex=TX(tc);
      a*=1-smoothstep(.45,.96,f);
      c*=tex.rgb*light*(.63+.58*n);
     }else{
      float2 offset=float2(.009,.023)*t;
      half2 delta=UnpackNormal(SAMPLE_TEXTURE2D(_Normal,sampler_Normal,tc*.42+offset)).xy;
      delta+=UnpackNormal(SAMPLE_TEXTURE2D(_Normal,sampler_Normal,tc.yx*.69-offset*.81)).yx;
      float rd=distance(p,float2(-72.3,62.7));
      float ring=sin(rd*16-t*5+delta.x)*.018*saturate(1-rd*.17);
      float2 drift=float2(NS(p*.93+offset),NS(p.yx*1.8-offset))-.24;
      float2 tilt=delta*.065+drift*.044+ring;
      half3 normal=normalize(half3(tilt.x,1,tilt.y));
      float3 view=GetWorldSpaceNormalizeViewDir(i.w);
      float3 reflected=reflect(-view,normal);
      half3 env;
      if(p.x<-36){
       float3 ray=BoxRay(i.w,reflected,float3(-67.2,.49,52.25),float3(15,14,14.9),float3(-66,0,52));
       env=SAMPLE_TEXTURECUBE_LOD(_Yard,sampler_Yard,ray,1.05).rgb;
      }else if(p.y<-16.1){
       float3 ray=BoxRay(i.w,reflected,float3(1.5,.41,-26.8),float3(5,10,12),float3(1.4,0,-26));
       env=SAMPLE_TEXTURECUBE_LOD(_Approach,sampler_Approach,ray,1.1).rgb;
      }else{
       float3 ray=BoxRay(i.w,reflected,float3(-1.4,.39,-7.39),float3(15,11,15.8),float3(0,0,0));
       env=SAMPLE_TEXTURECUBE_LOD(_Gate,sampler_Gate,ray,1.0).rgb;
      }
      float fres=pow(1-saturate(dot(normal,view)),3);
      float spec=pow(saturate(dot(reflected,key.direction)),290);
      half3 wet=lerp(half3(.046,.061,.054)*light,env,.20+.61*fres);
      c=wet*c+spec*key.color*key.shadowAttenuation;
      a*=(1-smoothstep(.56,.86,f+.42*drift.y))*(.64+fres*.32);
     }
    }else if(_Mode<2.5){
     float h=1-u.y;float phase=sqrt(h+.015)*2.7;
     float2 st=float2(u.x*1.21,phase-t*.76);
     float n=sqrt(NS(st*float2(4,.66)+float2(.1,t*.21)));
     float fil=sqrt(TX(st*float2(2.8,.8)).g);
     float edge=abs(q.x+.22*(n-.48))+.24*(.46-fil);
     a*=saturate((.96-edge)*2.85)*smoothstep(.0,.065,h)*saturate((1-h)*13)*saturate(.11+.61*n+.62*fil);
     c*=.36+.52*n+.57*fil;
    }else if(_Mode<3.5){
     float frame=floor(frac(t)*64);
     float2 st=(float2(fmod(frame,8),7-floor(frame/8))+clamp(u,.007,.993))/8;
     half4 tex=TX(st);c*=lerp(.72,1.2,tex.g); a*=tex.a*smoothstep(.0,.27,1-u.y)*smoothstep(.0,.14,u.x)*smoothstep(.0,.14,1-u.x)*.69;
    }else if(_Mode<4.5){
     float n=NS(u*.85+float2(.014,-.06)*t);
     a*=saturate(.1+n)*pow(saturate(1-d*d),2.7);
    }else{a*=pow(saturate(1-d*d),2);}
    return half4(MixFog(c,i.fog),saturate(a));
   }
   ENDHLSL
  }
 }
}
