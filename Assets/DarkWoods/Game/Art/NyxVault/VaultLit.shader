Shader "DarkWoods/Nyx/封存井"
{
 Properties
 {
  _Map("基材",2D)="white"{}
  [Normal] _NormalTex("纹理法线",2D)="bump"{}
  _WallTex("井壁映像",2D)="black"{}
  _Kind("表面类型",Float)=0
  _Patina("风化强度",Float)=1
  _Reflection("积水倒影",Range(0,2))=1
  _Light("亮度",Range(0,4))=1
 }
 SubShader
 {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Name "VaultForward"
   Tags {"LightMode"="UniversalForwardOnly"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Kind,_Light,_Reflection,_Patina;
   CBUFFER_END
   TEXTURE2D(_Map);SAMPLER(sampler_Map);
   TEXTURE2D(_NormalTex);SAMPLER(sampler_NormalTex);
   TEXTURE2D(_WallTex);SAMPLER(sampler_WallTex);
   struct Input{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};
   struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;half4 c:COLOR;half fog:TEXCOORD2;float3 local:TEXCOORD3;};
   V Vert(Input v)
   {
    V o;
    o.w=TransformObjectToWorld(v.p.xyz);
    o.p=TransformWorldToHClip(o.w);
    o.n=TransformObjectToWorldNormal(v.n);
    o.local=v.p.xyz;
    o.c=v.c;
    o.fog=ComputeFogFactor(o.p.z);
    return o;
   }
   float hash21(float2 p)
   {
    float3 p3=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
    p3+=dot(p3,p3.yzx+33.33);
    return frac((p3.x+p3.y)*p3.z);
   }
   float noise(float2 p)
   {
    float2 u=frac(p);u=u*u*(3.-2.*u);p=floor(p);
    return lerp(lerp(hash21(p),hash21(p+float2(1,0)),u.x),
                lerp(hash21(p+float2(0,1)),hash21(p+1),u.x),u.y);
   }
   half3 Wall(float3 p,float3 v,float blur)
   {
    // Intersect the reflected ray with the tank ring before projecting
    // the point into the four fixed rectilinear captures.
    float b=dot(p.xz,v.xz);
    float a=max(.001,dot(v.xz,v.xz));
    float t=(sqrt(max(0,b*b+a*(529.-dot(p.xz,p.xz))))-b)/a;
    float3 hit=p+t*v;
    float z=hit.z, x=hit.x;
    float2 pair=abs(z)>abs(x)?float2(x*sign(z),z<0?2:0):float2(-z*sign(x),x<0?3:1);
    float k=max(.01,max(abs(z),abs(x)));
    float2 uv=.5+.5*float2(pair.x,hit.y-.12)/k;
    uv=clamp(uv,.004,.996);
    uv.x=(uv.x+pair.y)*.25;
    half3 col=SAMPLE_TEXTURE2D_LOD(_WallTex,sampler_WallTex,uv,blur).rgb;
    return lerp(col,half3(.24,.29,.32),smoothstep(15,28,hit.y));
   }
   half4 Frag(V i):SV_Target
   {
    float3 p=i.w;
    half3 N=normalize(i.n), Vd=normalize(GetWorldSpaceViewDir(p));
    float r=length(p.xz);
    half3 rgb=i.c.rgb;
    if(_Kind>3.5)
    {
     half3 lit=rgb*max(.05,i.c.a*4.5);
     // Keep the light bars blue under HDR bloom. Other lamps do
     // not share the fixture's diffuser or its transmission ratio.
     if(r>20. && r<21.95 && p.y>4.9)
     {
       float lintel=step(7.28,p.y)*(1.-step(7.65,p.y));
       lit*=lerp(half3(.46,.433,.39),half3(.301,.263,.27),lintel);
     }
     return half4(MixFog(lit*_Light,i.fog),1);
    }
    if(_Kind>2.5)
    {
     // Bilateral banks of sulci, with smaller meandering folds across them.
     float2 q=(i.local.xy+i.local.z*float2(.41,.33))*24.;
     float h=noise(q*.69);
     float f=noise(q+float2(h,-h)*1.36);
     float ridge=abs(f-.5);
     float l=smoothstep(.026,.229,ridge);
     float secondary=smoothstep(.02,.21,abs(noise(q*1.7+h)-.5));
     float d=lerp(.31,1.01,l)*(.61+.35*dot(N,half3(-.42,.81,-.26))+.15*h)*(.72+.33*secondary);
     float bevel=smoothstep(.021,.088,ridge)*(1.-smoothstep(.09,.182,ridge));
     float shine=.022*bevel*saturate(.5+.49*N.y);
     half3 b=rgb*d + half3(.048,.125,.153)*pow(1.-saturate(dot(N,Vd)),2.)+shine;
     return half4(MixFog(b*_Light,i.fog),1);
    }
    float2 uv=(abs(N.y)>.68?p.xz:(abs(N.z)>abs(N.x)?p.xy:p.zy))*.207;
    half3 albedo=SAMPLE_TEXTURE2D(_Map,sampler_Map,uv).rgb;
    half coat=dot(albedo,half3(.30,.60,.10));
    half3 detail=UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex,sampler_NormalTex,uv*1.39));
    half3 drip=SAMPLE_TEXTURE2D(_Map,sampler_Map,uv*float2(2.36,.81)+float2(.61,.24)).rgb;
    half grime=dot(drip,half3(.33,.33,.33));
    half3 base=rgb*clamp((albedo*.58+coat*.42)*3.52+grime*1.75,.32,2.);
    float wetTrail=noise(uv*float2(49,1.96)+noise(uv*17.)*.55);
    half dark=lerp(.87,1.06,smoothstep(.1,.68,wetTrail));
    base*=dark;
    float3 toLight=normalize(float3(-p.x,23.-p.y,-p.z)+float3(-1.2,0,1.8));
    half3 result;
    if(_Kind<1.5)
    {
     half3 D=normalize(N+(abs(N.y)>.68?detail.xzy*half3(.56,0,.56):detail.xyz*half3(.52,.52,0)));
     float radiusFade=smoothstep(22.0,24.8,r);
     float bay=saturate(.53+.29*sin((p.y-.3)*2.38)+.11*sin(p.y*4.67));
     float sky=pow(saturate(dot(D,toLight)),1.5);
     float crown=smoothstep(21.,27.,p.y);
     float exposed=smoothstep(1.,6.,24.75-r);
     float gap=saturate(.22+sky*.64+exposed*.31+bay*.12)*(1.-radiusFade*.54);
     half3 shade=half3(.65,.78,.86)*gap*(.42+.14*sky+.28*crown);
     half3 bounce=half3(.03,.134,.2)*bay*saturate(1.-abs(r-22.55)*.72)*saturate(14.-p.y);
     half glint=pow(saturate(dot(normalize(toLight+Vd),D)),29.);
     float leak=smoothstep(.68,.86,wetTrail)*smoothstep(.12,.28,grime);
     base=lerp(base,base*half3(.82,.47,.25),saturate(leak*_Patina));
     result=base*(shade+bounce)+half3(.24,.285,.31)*glint*(.3+i.c.a)*gap;
     result+=base*half3(.36,.51,.69)*pow(1.-saturate(dot(D,Vd)),4.)*i.c.a;
     result*=lerp(.54,1.,smoothstep(0,.57,p.y));
     float brightTier=smoothstep(20.55,21.,p.y)*saturate(1.-abs(r-15.)*.43);
     result*=1.+crown*1.18+brightTier*1.32;
     float sleeve=saturate(1.-abs(p.y-6.92)*1.16)*saturate(1.-abs(r-20.93)*4.11);
     result+=half3(.038,.214,.398)*sleeve*saturate(base.b*3.);
     result*=lerp(.72,.928,smoothstep(5.3,14.,p.y));
     result*=1.-.33*smoothstep(13.,19.,r)*smoothstep(13.8,16.,p.y);
     float rib=smoothstep(13.75,15.,p.y)*(1.-smoothstep(21.9,23.45,p.y))*saturate((21.76-r)*1.6);
     result*=1.-.25*rib*saturate(.7-.48*N.y);
     result*=1.-.51*smoothstep(14.6,16.,p.y)*smoothstep(21.2,22.6,r);
     if(_Kind<.5)result*=1.-.20*smoothstep(.26,.78,wetTrail);
    }
    else
    {
     float2 tile=p.xz*.74;
     float puddle=noise(tile)*.37+noise(tile*.56+42.)*.31+noise(tile*2.07-2.)*.18+noise(tile*6.51)*.08+noise(tile*14.12)*.069;
     float wet=smoothstep(.593,.638,puddle+detail.y*.078);
     float metal=step(.001,p.y);
     wet*=1.-metal;
     half3 Nw=normalize(N+half3(detail.x,0,detail.y)*lerp(.235,.038,wet));
     float3 reflected=reflect(-Vd,Nw);
     half shadow=MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
     half ndv=saturate(dot(Nw,Vd));
     float gloss=pow(1.-ndv,3.);
     float edge=smoothstep(16.2,22.,r);
     float skylight=pow(saturate(1.-r*.046),1.32);
     float2 specCoord=reflected.xz;
     float fromCenter=length(p.xz+specCoord*min(60.,21./max(.01,reflected.y)));
     float spec=exp(-fromCenter*.068);
     half3 sky=half3(.79,.87,.95);
     half3 floorLight=sky*(.23+skylight*.84+.14*dot(Nw,toLight))*(1.-.62*edge);
     half3 reflectCol=Wall(p,reflected,lerp(4.8,.45,wet));
     result=base*floorLight*(1.-.875*wet)*(.77+.23*shadow);
     result+=max(0.,reflectCol-.013)*_Reflection*(.241+.573*gloss)*lerp(.11,.59,wet)*(1.-.36*metal);
     result+=sky*spec*(.13+.44*wet+.045*metal);
     result+=sky*gloss*skylight*.093*(1.-.62*wet);
     result*=lerp(1.,.41,edge)*half3(.82,.965,1.03);
     result*=.641+.369*smoothstep(0.,.73,ndv+skylight*1.63);
     result+=sky*pow(skylight,2.3)*.048;
     float aperture=exp(-r*r*.024);
     result+=sky*aperture*.114*(.4+.6*shadow)*(.83+.17*detail.y);
     result*=lerp(.739,1.,smoothstep(.03,.87,skylight));
     result*=1.-.43*metal;
     // The slots are open to the pit. They must stay dark under the
     // central shaft and must not project the reflected sky.
     if(r<1.951)
     {
        half3 pit=half3(.021,.026,.031)*(.92+.32*grime);
        half3 grating=half3(.229,.258,.271)*(.74+.78*coat);
        // Near grazing incidence the transverse bar's vertical face
        // hides the well. Only the top edges should catch skylight.
        half ribTop=smoothstep(.88,.998,N.y)*metal;
        half longitudinal=smoothstep(.014,.019,p.y);
        half underGrate=lerp(.25,.083,saturate(1.-ndv));
        result=lerp(pit,grating,ribTop*lerp(underGrate,1.,longitudinal));
     }
     else
     {
        float apron=smoothstep(1.948,2.071,r)*(1.-smoothstep(3.54,6.41,r));
        result*=1.+.218*apron+.183*metal*(1.-smoothstep(2.5,3.2,r));
     }
     result*=lerp(half3(.89,.914,.94),half3(1.,.987,.946),skylight);
    }
    return half4(MixFog(result*_Light,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
