Shader "DarkWoods/Nyx/深眠液"
{
 Properties
 {
  _Tint("培养液",Color)=(.108,.62,.87,1)
  _Intensity("透光",Range(0,2))=.82
 }
 SubShader
 {
  Tags {"Queue"="Transparent-70" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Tags {"LightMode"="SRPDefaultUnlit"}
   Blend One One
   Cull Back ZWrite Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Tint;
   float _Intensity;
   CBUFFER_END
   struct A{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};
   struct B{float4 p:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half4 c:COLOR;};
   B Vert(A a)
   {
    B b;
    b.w=TransformObjectToWorld(a.p.xyz);b.p=TransformWorldToHClip(b.w);
    b.n=TransformObjectToWorldNormal(a.n);b.c=a.c;return b;
   }
   float Hash(float2 uv){return frac(sin(dot(uv,float2(74.743,121.998)))*487.463);}
   half4 Frag(B i):SV_Target
   {
    if(i.c.r>.95)
    {
        float2 uv=2.*i.c.gb-1.;
        float d=dot(uv,uv);
        float l=(exp(-d*8.)*.37+exp(-d*2.95)*.15)*saturate(1.-d);
        return half4(half3(.083,.452,1.)*l*i.c.a,1);
    }
    float3 N=normalize(i.n);
    half3 V=normalize(GetWorldSpaceViewDir(i.w));
    float nv=saturate(dot(N,V));
    float top=i.c.a;
    float d=distance(_WorldSpaceCameraPos,i.w);
    float rim=pow(1.-nv,1.85);
    float glint=pow(saturate(dot(reflect(-V,N),normalize(float3(.4,.14,-1)))),80.);
    float stripe=exp(-abs(nv-.731)*104.);
    float arc=nv-(.50+.048*sin(top*3.14159)+.035*cos(top*5.74+N.z*.91));
    float reflection=exp(-arc*arc*675.)*.38+exp(-arc*arc*85.)*.057;
    float tint=i.c.g;
    float2 uv=float2(dot(N.xz,float2(.79,.89)),top)*float2(9.,13.);
    uv.y-=_Time.y*.78+Hash(floor(uv.xx))*.6;
    float2 buv=frac(uv)-.5;
    float b=(1.-smoothstep(.02,.08,length(buv)))*step(.76,Hash(floor(uv)))*saturate(1.-d*.055);
    float end=exp(-abs(top-.967)*56.)+.58*exp(-top*21.);
    float pool=.064+.51*pow(max(0,top),3.48)+.149*pow(1.-saturate(top),3.1);
    float caustic=.5+.5*sin(uv.x*14.+3.*sin(top*36.-uv.x*4.)+5.*sin(top*18.+uv.x*8.+.42*_Time.y));
    pool+=caustic*.096*pow(1.-saturate(top),3.26);
    float shine=glint*.117+stripe*.064+rim*.225+b*.35+end*.238;
    float wobble=sin(_Time.y*1.33+i.w.x*1.8+i.w.z*1.5);
    half3 col=half3(.056,.477,.792)*(pool*(1.+.035*wobble)+shine)+half3(.45,.8,1.)*shine*.22;
    float hot=exp(-abs(top-.88)*12.)*pow(saturate(.5+.5*N.z),1.46);
    col+=half3(.131,.225,.349)*hot;
    col+=half3(.057,.084,.108)*exp(-abs(top-.854)*10.);
    float halo=saturate(nv)*saturate(nv)*exp(-abs(top-.866)*14.);
    col+=half3(.179,.293,.363)*halo;
    col+=half3(.716,.924,1.)*reflection*(.44+.56*sin(3.14159*top));
    col*=1.-smoothstep(.89,1.,top)*.789;
    col*=.86+.14*_Tint.rgb;
    return half4(col*tint*_Intensity*lerp(.8,.75,saturate(d/51.)),1);
   }
   ENDHLSL
  }
 }
}
