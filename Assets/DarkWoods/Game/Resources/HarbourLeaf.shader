Shader "DarkWoods/Title/HarbourLeaf" {
Properties { _MainTex("Silhouette",2D)="black"{} _Port("Port",2D)="white"{} }
SubShader { Pass {
ZTest Always ZWrite Off Cull Off
CGPROGRAM
#pragma vertex vert_img
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex,_Port;
float _Aspect,_Clock;
float hash(float2 p){float3 t=frac(p.xyx*.1031);t+=dot(t,t.yzx+33.33);return frac((t.x+t.y)*t.z);}
float stroke(float x,float w){return 1-smoothstep(w,w+.0013,abs(x));}
fixed4 frag(v2f_img i):SV_Target{
 float2 p=float2((i.uv.x-.5)*_Aspect,1-i.uv.y);
 float2 uv=float2(p.x+.5,1-p.y);
 float k=hash(floor(float2(p.x,p.y)*950));
 float3 paper=float3(.923,.886,.796)-.098*dot(p-float2(0,.46),p-float2(0,.46))+.045*(k-.5);
 float3 ink=float3(.033,.029,.023);
 float3 c=paper;
 if(p.y>.785) {
   float d=p.y-.785;
   float z=.073/(d+.017); float2 ground=float2(p.x*2.1/(d+.04),z*2.9);
   float2 r=abs(frac(ground+.5)-.5);
   float2 grid=1-smoothstep(.0,.008+fwidth(ground),r);
   c-=.16*max(grid.x,grid.y)*smoothstep(0,.16,d);
   c-=.27*(1-smoothstep(.025,.055,length(r)))*smoothstep(0,.11,d);
   c-=.23*exp(-dot(float2(p.x*7,(p.y-.881)*75),float2(p.x*7,(p.y-.881)*75)));
   c-=.18*stroke(length(float2(p.x,(p.y-.877)*9))-.325,.002);
 }
 float4 m=tex2D(_MainTex,uv);
 if(abs(p.x)<.5 && m.a>.001) {
  float2 coord=float2(.492+p.x*2.64+.014*sin(_Clock*.5),.486-(p.y-.339)*1.52);
  float3 img=tex2D(_Port,coord).rgb;
  float grey=saturate((dot(img,float3(.27,.64,.09))-.298)*1.62);
  float3 port=lerp(float3(.012,.014,.013),float3(.54,.531,.49),grey);
  float3 body=lerp((.008+m.r*.125)+smoothstep(.06,.19,.281-p.y)*(.094*m.r+.045*sin(920*p.x+18*p.y+21*m.r)*m.r),port,(1-smoothstep(.141,.265,abs(p.x)))*smoothstep(.192,.282,p.y)*(1-smoothstep(.483,.724,p.y)));
  float3 fig=m.g>.008?m.rgb:body;
  c=lerp(c,fig,m.a);
 }
 float x=abs(p.x);
 float wash=exp(-pow(abs(p.y-.506)*10.3,2.8))*exp(-pow(x*2.85,6));
 c=lerp(c,paper,wash*.79);
 if(p.y>.879 && p.y<.98 && x<.24){
    float a=tex2D(_MainTex,float2(.5+p.x,.121+p.y-.879)).a;
    c=lerp(c,ink,a*.18*exp(-37*(p.y-.879)));
 }
 [unroll] for(int j=0;j<14;j++){
   float h=hash(float2(j,45));
   float t=frac(h+.026*_Clock);
   float2 u=p-float2(((j%2)?-1:1)*(.208+.28*hash(float2(2,j)))+.043*sin(8*t+j),.075+t*.72);
   float2 rot=float2(cos(j+4*t),sin(j+4*t)); u=float2(dot(u,rot),dot(u,rot.yx*float2(1,-1)));
   float leaf=saturate(1-length(u*float2(71,200)));
   c=lerp(c,float3(.34,.195,.136),leaf*.33*sin(t*3.14));
 }
 c=lerp(c,paper,.67*exp(-pow(abs(p.y-.75)*32,2.55))*(1-smoothstep(.23,.33,x)));
 float frame=max(stroke(p.y-.415,.00055),stroke(p.y-.567,.00055))*smoothstep(.247,.412,x)*step(x,.631);
 float side=step(.437,p.y)*step(p.y,.544)*stroke(x-.655,p.x<0?.0035:.0004);
 float diamond=stroke(abs(x-.65)+abs(abs(p.y-.491)-.076)-.007,.00065);
 float square=step(max(abs(x-.452),abs(abs(p.y-.5)-.25)),.0074);
 float rule=stroke(x-.663,.0006)*step(.437,p.y)*step(p.y,.544)*step(p.x,0);
 float ticks=step(.48,x)*step(x,.52)*step(.55,frac(x*114))*stroke(p.y-(p.x<0?.406:.576),.0015);
 c=lerp(c,ink,saturate(.77*frame+.85*diamond+side+square+rule+ticks));
 float runner=stroke(x-.638,.0005)*step(.153,abs(p.y-.5)*2)*step(abs(p.y-.5),.095);
 float foot=stroke(abs(p.y-.493)-.094,.00053)*step(.527,x)*step(x,.638);
 float notch=stroke(abs(p.y-.493)-.094,.0022)*step(.513,x)*step(x,.525)*step(.682,frac(x*417));
 c=lerp(c,ink,saturate(.58*(runner+foot+notch)));
 float key=stroke(p.y-.567,.00056)*smoothstep(.239,.526,x)*step(x,.61);
 c=lerp(c,p.x<0?float3(.256,.041,.024):float3(.032,.106,.14),key*.64);
 float2 e=float2(p.x,p.y-.938);float2 rh=float2(e.x+e.y,e.x-e.y);
 c=lerp(c,ink,saturate(stroke(max(abs(rh.x),abs(rh.y))-.028,.0009)+stroke(length(e)-.011,.001)+step(length(abs(rh)-.013),.007)+step(length(e),.007)));
 float lower=stroke(max(abs(rh.x),abs(rh.y))-.035,.00049)*step(.013,abs(e.x));
 c=lerp(c,ink,saturate(lower*.84+step(length(abs(e)-float2(.041,.0)),.0021)));
 return float4(c,1);
}
ENDCG
} } }
