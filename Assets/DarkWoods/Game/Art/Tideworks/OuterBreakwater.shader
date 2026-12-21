Shader "DarkWoods/Harbour/Outer Breakwater"
{
 Properties{
  [NoScaleOffset]_Ripples("海面斜率与波峰",2D)="grey"{}
  [NoScaleOffset]_Shore("岸线与灯塔",Cube)=""{}
  _Wind("风浪",Range(.15,1.65))=1
  _Glint("反光",Range(0,1.5))=1
 }
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  TEXTURE2D(_Ripples);SAMPLER(sampler_Ripples);
  TEXTURECUBE(_Shore);SAMPLER(sampler_Shore);
  CBUFFER_START(UnityPerMaterial)
  float _Wind,_Glint;
  CBUFFER_END
  struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 surf:TEXCOORD1;};
  void Swell(float2 p,float2 d,float k,float a,float shift,inout float3 wave){
   float theta=dot(p,d)*k+shift-_Time.y*sqrt(9.81*k);
   float s,c;sincos(theta,s,c);
   wave+=float3(-d.x*c*k,s,-d.y*c*k)*a;
  }
  V W(float3 pos:POSITION){
    V o;
    float3 world=TransformObjectToWorld(pos);
    float2 p=world.xz;float3 wave=0;
    Swell(p,float2(-.943,.332),.374,.182,1.153,wave);
    Swell(p,float2(-.984,-.178),.585,.096,1.712,wave);
    Swell(p,float2(-.498,.867),.713,.064,3.83,wave);
    Swell(p,float2(-.717,-.698),.946,.047,0,wave);
    Swell(p,float2(.19,.981),1.156,.019,5.77,wave);
    float openWater=.51+.49*smoothstep(115,151,p.x);
    wave*=_Wind*openWater*(1-smoothstep(108,243,length(p-float2(55,48))));
    world.y+=wave.y;o.world=world;o.surf=wave;
    o.pos=TransformWorldToHClip(world);return o;
  }
  half4 Depth(V i):SV_Target{return 0;}
  half4 Norm(V i):SV_Target{return half4(normalize(float3(i.surf.x,1,i.surf.z)),0);}
  ENDHLSL
  Pass{
   Name "Tide" Tags{"LightMode"="UniversalForwardOnly"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex W
   #pragma fragment F
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   float4 waves(float2 p){return SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,p);}
   half4 F(V i):SV_Target{
    float2 p=i.world.xz; float t=_Time.y;
    float3 dir=GetWorldSpaceNormalizeViewDir(i.world);
    float dist=distance(_WorldSpaceCameraPos,i.world);
    float2 u=p*float2(.019,.026)+float2(.027,-.009)*t;
    float4 a=waves(u);
    float2 axis=float2(.864,-.503);
    float2 wind=float2(dot(p,axis),dot(p,float2(-axis.y,axis.x)));
    float4 b=waves(wind*float2(.037,.069)+float2(.032,-.004)*t);
    float4 c=waves(float2(p.y*.117,-p.x*.13)+float2(-.016,-.024)*t);
    float4 d=waves((p+float2(.101,.206)*t)*.304);
    float falloff=1-smoothstep(13,90,dist);
    float2 slope=(a.xy-.5)*float2(.362,.425);
    slope+=mul(float2x2(.864,.503,-.503,.864),b.xy-.5)*.277;
    slope+=float2(.5-c.y,c.x-.5)*.175;
    slope+=(d.xy-.5)*.133*falloff;
    float2 hull=abs(p-float2(112,-.35))-float2(16,31.4);
    float hullDist=length(max(hull,0));
    float bank=min(length(p-float2(182.6,-14.47))-5.94,min(abs(p.x-183.3)+max(0,abs(p.y+44)-34),abs(p.x-196.5)+max(0,abs(56-p.y)-24)));
    float buoy=min(length(p-float2(161,-5.17)),min(length(p-float2(167.12,5.8)),length(p-float2(173.24,16.77))));
    float margin=max(0,min(hullDist,min(bank,buoy-.57)));
    float surge=exp(-margin*.57);
    float shoreline=1-smoothstep(.14,.37,abs(frac(margin*.48+.278*b.w+t*.19+.11*a.b)-.5));
    float2 tmp=i.surf.xz+_Wind*slope*(.87+.55*surge);
    float3 n=normalize(float3(tmp.x,1,tmp.y));
    float3 r=reflect(-dir,n);
    float3 origin=float3(133,-3.8,-4);
    // Reproject the horizon into the breakwater capture. Nearer ripples break up the reflected landmarks.
    float planeDist=max(4,51-dot(i.world.xz-origin.xz,normalize(r.xz+float2(1e-5,0))));
    float3 lookup=i.world-origin+r*planeDist;
    lookup.y=max(.006,lookup.y);
    float3 shore=SAMPLE_TEXTURECUBE_LOD(_Shore,sampler_Shore,normalize(lookup),.59+smoothstep(22,81,dist)*1.61).rgb;
    float3 sky=float3(.391,.457,.524)*(1+.21*saturate(r.y));
    shore=lerp(shore,sky,smoothstep(49,98,dist));
    float f=.021+.979*pow(saturate(1-dot(n,dir)),5);
    float graz=smoothstep(-.02,.27,r.y);
    float3 through=lerp(float3(.007,.027,.034),float3(.031,.093,.097),saturate(.527+1.14*i.surf.y+.41*(a.w-.5)));
    float proximity=.98-.61*exp(-.192*margin);
    float3 water=lerp(through*proximity,shore*float3(.765,.874,.945),saturate(f*(.274+.716*graz)+.053));
    Light l=GetMainLight(TransformWorldToShadowCoord(i.world));
    float beam=saturate(dot(r,l.direction));
    float shine=pow(beam,186)*.79+pow(beam,27)*.074;
    float sparkle=(.22+.78*smoothstep(.53,.915,d.b))*(.26+.74*falloff);
    float caustic=saturate(.47*a.w+.58*b.w+.37*i.surf.y+.29*surge+.116*shoreline);
    float lace=smoothstep(.456,.806,.41*c.w+.43*c.b+.33*d.w+.14*b.b);
    float foam=lace*(smoothstep(.837,1,caustic)*.57+surge*(.633+.45*shoreline));
    foam+=smoothstep(.914,1.066,caustic)*.17;
    water+=shine*sparkle*l.shadowAttenuation*l.color*_Glint;
    water+=float3(.147,.133,.112)*pow(saturate(dot(r,normalize(float3(.991,.208,-.107)))),68)*.487*_Glint;
    water=lerp(water,float3(.48,.574,.587)*(.59+.41*l.shadowAttenuation),saturate(foam));
    water*=.707+.293*l.shadowAttenuation;
    water=lerp(water,unity_FogColor.rgb,1-exp(-.000041*dist*dist));
    // Match the horizon of the port's P15 cloud dome at the camera far plane.
    float3 azimuth=normalize(float3(-dir.x,0,-dir.z)+float3(.0001,0,0));
    float sun=saturate(dot(azimuth,normalize(float3(.85,.20,-.49))));
    float3 horizon=float3(.486,.57,.645)+float3(.42,.288,.178)*pow(sun,6);
    water=lerp(water,horizon,smoothstep(110,375,dist));
    return half4(water,1);
   }
   ENDHLSL
  }
  Pass{
    Name "DepthOnly" Tags{"LightMode"="DepthOnly"}
    ZWrite On ColorMask R
    HLSLPROGRAM
    #pragma vertex W
    #pragma fragment Depth
    ENDHLSL
  }
  Pass{
    Name "DepthNormals" Tags{"LightMode"="DepthNormals"}
    ZWrite On
    HLSLPROGRAM
    #pragma vertex W
    #pragma fragment Norm
    ENDHLSL
  }
 }
}