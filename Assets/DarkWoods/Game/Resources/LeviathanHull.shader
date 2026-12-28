Shader "DarkWoods/Marine/AbyssalHull"
{
 Properties { _Core("Optical emitter",Color)=(1,.026,.006,1) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
  Tags {"LightMode"="UniversalForward"}
  Cull Off
  HLSLPROGRAM
  #pragma target 3.5
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  CBUFFER_START(UnityPerMaterial)
  float4 _Core;
  CBUFFER_END
  struct Output {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 normal:TEXCOORD1;float4 coat:COLOR;float3 local:TEXCOORD2;float fog:TEXCOORD3;};
  Output vert(float3 v:POSITION,float3 n:NORMAL,float4 c:COLOR){
   Output o;o.ws=TransformObjectToWorld(v);o.normal=TransformObjectToWorldNormal(n);o.pos=TransformWorldToHClip(o.ws);
   o.fog=ComputeFogFactor(o.pos.z);o.coat=c;o.local=v;return o;
  }
  float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
  // Reference coordinates are bone-local so worn patches remain fixed to moving plates.
  float Pow5(float x){float t=x*x;return t*t*x;}
  float noise3(float3 p) {
   float3 a=floor(p), f=frac(p); f=f*f*(3-2*f);
   float4 b=float4(hash(a),hash(a+float3(1,0,0)),hash(a+float3(0,1,0)),hash(a+float3(1,1,0)));
   a.z+=1;
   float4 c=float4(hash(a),hash(a+float3(1,0,0)),hash(a+float3(0,1,0)),hash(a+float3(1,1,0)));
   b=lerp(b,c,f.z);
   return lerp(lerp(b.x,b.y,f.x),lerp(b.z,b.w,f.x),f.y);
  }
  half4 frag(Output i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC):SV_Target {
   float3 dx=ddx(i.ws),dy=ddy(i.ws);
   float3 v=SafeNormalize(GetWorldSpaceViewDir(i.ws));
   // LV01 has overlapping, oppositely wound plates whose vertex normals cancel.
   // A zero normal would feed NaNs into HDR bloom. Face the fallback toward the eye.
   float3 normal=i.normal*IS_FRONT_VFACE(face,1,-1);
   if(dot(normal,normal)<1e-8) {
    normal=cross(dy,dx);
    if(dot(normal,v)<0)normal=-normal;
   }
   float3 n=SafeNormalize(normal);
   float3 p=i.local;
   float code=round(i.coat.a*255);
   float3 base=SRGBToLinear(i.coat.rgb);
   float exposure=noise3(p*float3(1.08,.46,.83));
   float oxide=noise3(p*2.4);
   float salt=noise3(p*11.2);
   float streak=noise3(p*float3(39,1.8,37));
   float grit=noise3(p*84.);
   float detail=1-smoothstep(.025,.19,length(fwidth(p)));
   float scale=lerp(.88,1.19,oxide)*(.83+.27*salt+.12*streak);
   float pale=smoothstep(.14,.59,base.g);
   float chip=smoothstep(.64,.8,.49*salt+.25*grit+.26*streak);
   float rust=smoothstep(.51,.79,.33*oxide+.24*salt+.29*streak+.26*exposure-.067);
   base*=scale*lerp(.89,.65,pale)*float3(.88,.96,1);
   base=lerp(base,float3(.125,.054,.024),rust*.74);
   base=lerp(base,float3(.112,.123,.119),chip*.85);
   float3 nx=cross(dy,n),ny=cross(n,dx);
   float det=dot(dx,nx);
   float height=(salt*.012+grit*.007+streak*.004)*detail;
   n=SafeNormalize(n-sign(det)*(ddx(height)*nx+ddy(height)*ny)/max(abs(det),.00001));
   Light sun=GetMainLight();
   float3 h=SafeNormalize(v+sun.direction);
   float nl=saturate(dot(n,sun.direction)), nv=max(.02,saturate(dot(n,v)));
   float3 r=reflect(-v,n);
   float rough=clamp(.51+.17*pale+.13*(salt-.5)+.10*rust-.135*oxide,.38,.79);
   float metallic=lerp(.61,.19,pale)*(1-rust*.5);
   float3 f0=lerp(float3(.037,.04,.043),base,metallic);
   float3 F=f0+(1-f0)*Pow5(1-saturate(dot(h,v)));
   float a=rough*rough,a2=a*a,nh=saturate(dot(n,h));
   float d=nh*nh*(a2-1)+1;
   float D=a2/max(.0001,PI*d*d);
   float V=.5/max(.01,nl*lerp(nv,1,a)+nv*lerp(nl,1,a));
   float3 sky=lerp(float3(.018,.033,.04),float3(.28,.35,.43),smoothstep(-.32,.52,r.y));
   float3 ambient=clamp(SampleSH(n),.055,.49)*.55+lerp(float3(.025,.042,.051),float3(.19,.224,.25),n.y*.5+.5);
   float3 rgb=base*(1-.54*metallic)*(ambient+min(sun.color,2)*(.39*nl));
   rgb+=min(sun.color,2)*nl*D*V*F;
   rgb+=sky*(f0+(.44-f0)*Pow5(1-nv))*(1-rough*.73);
   // The glass retains its darker perimeter, even when the emitter is live.
   if(code==15 || code==19 || code==20) {
    float aperture=code==20?3.85:code==19?1.65:.49;
    float3 emitter=_Core.rgb*float3(1,.57,.4);
    rgb=emitter*(.34+nv*.66)*aperture+sky*(.041+.43*Pow5(1-nv))+.22*rgb;
    if(code==20)rgb+=float3(1.4,.31,.092)*pow(nv,12);
   }
   if(code==17)rgb=rgb*.22+float3(.025,.54,.86);
   if(code==18)rgb=rgb*.22+float3(1.64,.59,.11);
   return half4(MixFog(rgb,i.fog),1);
  }
  ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
