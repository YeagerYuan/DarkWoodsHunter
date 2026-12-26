Shader "DarkWoods/Combat/DeckPaint"
{
 Properties { _Pigment("Signal",Color)=(.1,.4,1,1) _Layout("Stencil",Vector)=(0,0,0,0) }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
 Pass {
 Cull Off ZWrite Off Offset -1,-1
 Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Pigment,_Layout;
 CBUFFER_END
 struct Out {float4 pos:SV_POSITION;float2 p:TEXCOORD0;float fog:TEXCOORD1;};
 Out vert(float3 vertex:POSITION,float2 uv:TEXCOORD0){
   Out o;o.pos=TransformObjectToHClip(vertex);o.p=uv*2-1;o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 float grain(float2 p){float3 t=frac(p.xyx*.1031);t+=dot(t,t.yzx+33.33);return frac((t.x+t.y)*t.z);}
 float stroke(float x,float w){float aa=max(.001,fwidth(x)*.6);return 1-smoothstep(w,w+aa,abs(x));}
 half4 frag(Out i):SV_Target{
   float2 p=i.p,a=abs(p);
   float d=length(p),x=atan2(p.y,p.x)*.159154943;
   float kind=_Layout.x;
   float phase=.5+.5*cos(_Time.y*5.8-_Layout.y);
   float stripe=step(.48,frac((p.x+p.y)*7.5));
   float border=0,white=0,signal=0,fill=0;
   float2 chevron=float2(p.y+a.x*.92,p.y-a.x*.92);
   if(kind==2){
     // Roadway direction stencil.
     float path=p.y+a.x*1.23-.46;
     signal=stroke(path,.23)*step(a.x,.91);
     white=stroke(path-.137,.025)*step(a.x,.88);
     border=stroke(path,.402);
     signal*=1.2;
   }else if(kind==3){
     float edge=max(a.x,a.y),corner=step(.62,min(a.x,a.y));
     border=stroke(edge-.924,.082);
     signal=stroke(edge-.931,.019+.032*corner);
     white=stroke(edge-.831,.008)*corner;
     fill=step(edge,.88)*(.08+.1*stripe*step(.52,edge));
   }else if(kind==4){
     // Sections spanning uneven deck geometry have open ends.
     border=stroke(a.y-.942,.06)+stroke(p.y,.086);
     signal=stroke(a.y-.948,.038)+stroke(p.y,.051);
     white=step(.805,a.y)*step(.925,frac(p.x*2.5))*.8;
     fill=.091+.15*stripe*step(.68,a.y);
   }else{
     float brk=step(.075,frac(x*12+.04));
     float tick=step(.87,frac(x*64+.44));
     float major=step(.81,frac(x*8+.09));
     border=stroke(d-.935,.065);
     signal=stroke(d-.971,.014)+brk*stroke(d-.921,.026);
     white=stroke(d-.829,.006)+tick*stroke(d-.87,.02+.037*major);
     if(kind==1){
       white*=.33;
       float mark=min(abs(chevron.x-.52),abs(chevron.x-.04));
       signal+=stroke(mark,.087)*step(a.x,.56);
       border+=stroke(mark,.132)*step(a.x,.6);
       white+=stroke(mark,.025)*step(a.x,.52);
     }else if(kind==5){
       signal+=stroke(d-.356,.03)+stroke(min(a.x,a.y),.017)*step(.252,d)*step(d,.654);
       white+=stroke(d-.14,.009)+stroke(max(a.x,a.y),.035);
     }else if(kind==6){
       float w=_Layout.z;
       signal=stroke(d-(1-w),w*.76);
       border=stroke(d-(1-w),w);
       white=tick*stroke(d-(1-w),w*.45);
     }else{
       float arc=frac(x*4+.066);
       signal+=stroke(d-.725,.064)*step(.74,d)*stripe+stroke(d-.53,.019)*step(arc,.13);
       white+=stroke(min(a.x,a.y),.012)*step(.08,d)*step(d,.234);
     }
     if(kind!=6)fill=step(d,.937)*(.095+.046*phase+.06*stripe*step(.58,d));
     if(kind==0 && _Layout.z>.5){
       signal=stroke(d-.959,.027);
       border=stroke(d-.953,.046);
       white=stroke(min(a.x,a.y),.014)*step(d,.129);
       fill=step(d,.94)*.069;
     }
   }
   float dry=grain(floor(p*137));
   float scratch=grain(floor(float2(p.x+p.y*.44,p.y)*float2(188,13)));
   float dust=grain(floor(p*41));
   float wear=grain(floor(p*float2(42,143)));
   float alpha=max(fill,max(saturate(border)*.56,max(signal,white)));
   alpha*=.73+.24*dry;
   alpha*=1-.74*step(.906,wear);
   alpha*=1-.71*step(.95,scratch);
   alpha*=lerp(.69,1,smoothstep(.03,.39,dust));
   float3 dye=lerp(saturate(_Pigment.rgb),float3(.39,.361,.316),.125);
   if(kind==2 || kind==4)alpha*=1.29;
   if(kind==2 && _Layout.z>.5){
     dye*=1.58;alpha*=1.4;white*=.5;
   }
   float3 color=lerp(dye,float3(.012,.018,.022),saturate(border));
   color=lerp(color,dye*(1+.31*phase)+.026,saturate(signal)*(.78+.18*wear));
   color=lerp(color,float3(.84,.81,.72),saturate(white)*.81);
   return half4(MixFog(color,i.fog),saturate(alpha));
 }
 ENDHLSL
 }
 }
}
