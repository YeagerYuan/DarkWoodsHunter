Shader "Endflower/HarbourOpening"
{
 Properties{
  [PerRendererData] _MainTex ("Canvas",2D)="white"{}
  _Harbour("码头",2D)="gray"{}
  _Figure("兰",2D)="black"{}
 }
 SubShader{
  Tags{"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline"}
  Pass{
   Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
   Blend One Zero
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   TEXTURE2D(_Figure); SAMPLER(sampler_Figure);
   TEXTURE2D(_Harbour); SAMPLER(sampler_Harbour);
   CBUFFER_START(UnityPerMaterial)
    float4 _Placement,_Size,_Lens,_Logo,_Ending;
    float _Sheet,_MergeWeapon;
   CBUFFER_END
   struct V{float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0){
    V v;v.pos=TransformObjectToHClip(p);v.uv=uv;return v;
   }
   float hash(float2 p){float3 a=frac(p.xyx*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);}
   float noise(float2 p){
    float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
    return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
   }
   float silhouette(float2 q){
    float a=SAMPLE_TEXTURE2D(_Figure,sampler_Figure,q).a;
    return lerp(a,saturate(a*2.25),_MergeWeapon);
   }
   float ground(float2 p){
    float z=max(.1,-p.y-211);
    float2 uv=float2((p.x+44)/(.68*z+15),302/(z+20));
    float2 d=abs(frac(uv+.5)-.5)/max(.00001,fwidth(uv));
    float gridLine=1-smoothstep(.08,.93,min(d.x,d.y));
    float stud=1-smoothstep(.70,2.6,max(d.x,d.y));
    return (.098*gridLine+.17*stud)*smoothstep(5,167,z);
   }
   float3 petals(float3 base,float2 location,float clock){
    [unroll]for(int i=0;i<12;i++){
     float seed=hash(float2(i,6.3));
     float t=frac(clock*(.037+.046*seed)+hash(float2(i,.17)));
     float spin=clock*(.86+seed)+i*2.173;
     float px=-610+hash(float2(i,46))*1320+75*sin(4*t+i)+28*cos(spin);
     float2 d=location-float2(px,424-858*t+23*cos(t*11+i));
     float si=sin(.7*sin(spin)+i),co=cos(.7*sin(spin)+i);
     float2 uv=float2(dot(float2(co,si),d),dot(float2(-si,co),d));
     uv/=5+9*seed;
     uv.y=uv.y/(.26+.74*abs(sin(spin+.5)))+.21*(uv.x*uv.x-.16);
     float r=abs(uv.y)+.45*uv.x*uv.x+.064*abs(uv.x);
     float mask=(1-smoothstep(.42,.52,r))*saturate(1.25-abs(uv.x));
     float3 tone=lerp(float3(.61,.445,.46),float3(1,.93,.92),saturate(.58+uv.y+.18*uv.x));
     base=lerp(base,tone,mask*saturate(_Size.z*2-i*.094)*(.51+.42*seed)*smoothstep(-.03,.11,t)*(1-smoothstep(.88,1,t))*(.28+.72*smoothstep(-370,-180,location.x)));
    }
    return base;
   }
   float4 frag(V i):SV_Target{
    float2 p=(i.uv-.5)*_Size.xy;
    float t=_Size.w;
    float blemish=(noise(p/86)-.5)*.021+(noise(p/213)-.5)*.019;
    float groundLight=smoothstep(16,463,-p.y);
    float3 base=float3(.105,.104,.096)+blemish+groundLight*float3(.081,.08,.068);
    base+=.018*exp(-length((p-float2(217,34))*.0028));
    base+=ground(p);
    float2 actorSize=_Placement.wz*float2(1.2,1536.0/1080.0);
    float2 coord=(p-_Placement.xy)/actorSize+.5;
    float4 m=SAMPLE_TEXTURE2D(_Figure,sampler_Figure,coord);
    float2 px=1/actorSize;
    float wide=0,edge=0;
    [unroll]for(int h=0;h<8;h++){
     float2 q=float2(cos(h*.785398),sin(h*.785398))*px;
     wide+=silhouette(coord+q*(3.0+h*.98));
     edge+=silhouette(coord+q*1.52);
    }
    float clipRect=step(max(abs(coord.x-.5),abs(coord.y-.5)),.5);
    float cover=clipRect*saturate(m.a*3);
    float hue=dot(m.rgb,float3(.25,.64,.11));
    float3 rim=float3(.97,.949,.881);
    base+=rim*(wide*.028+edge*.138)*(1-cover)*clipRect;
    // Keep normal perspective through the face and reserve space for the outstretched arm.
    float2 offset=(p-_Placement.xy)/_Placement.z;
    float scale=min(.82,.963*_Placement.z/_Size.y);
    float2 uv=float2(.537,.498)+offset*scale;
    float shoulder=-offset.x-.21;
    uv.x+=max(0,scale-.447)*.5*(shoulder+sqrt(shoulder*shoulder+.007));
    uv=1-abs(frac(uv*.5)*2-1);
    float3 shot=SAMPLE_TEXTURE2D(_Harbour,sampler_Harbour,saturate(uv)).rgb;
    float grey=dot(shot,float3(.25,.66,.09));
    float value=saturate((sqrt(max(0,grey))-.205)*1.285);
    float3 city=lerp(float3(.109,.108,.097),float3(.963,.951,.919),value);
    float upper=smoothstep(.44,.82,coord.y);
    city+=upper*float3(.028,.033,.045)+.028*(noise(p*.023+float2(t*.09,0))-.5);
    city*=.9+.10*lerp(.5,saturate(hue*2.1),step(.79,m.a));
    city=lerp(city,rim,.65*saturate(1-edge*.125));
    // Resolve the pistol and glove together in the same harbour coordinates as the sleeve.
    float3 metal=LinearToSRGB(max(0,m.rgb));
    metal+=.11*saturate(1-edge*.34);
    float3 portrait=lerp(metal,city,max(_MergeWeapon,smoothstep(.51,.86,m.a)));
    float power=1-smoothstep(_Lens.z*.35,_Lens.z,distance(_Lens.xy,p));
    float2 at=(_Lens.xy-_Placement.xy)/actorSize+.5;
    float visible=step(.79,silhouette(at))*step(max(abs(at.x-.5),abs(at.y-.5)),.5);
    float3 painted=LinearToSRGB(max(0,m.rgb));
    portrait=lerp(portrait,painted,power*_Lens.w*visible*max(step(.79,m.a),_MergeWeapon));
    float menuFade=smoothstep(-375,-100,p.x-_Sheet*150);
    float2 d=abs(p-_Logo.xy)-_Logo.zw;
    float logoZone=(1-smoothstep(-5,40,max(d.x,d.y)))*step(1,_Logo.w);
    base=lerp(base,portrait,cover*lerp(.34,1,menuFade));
    base=lerp(base,float3(.094,.094,.085),logoZone*.53);
    base*=1-.58*_Sheet*(1-smoothstep(-218,74,p.x));
    base=petals(base,p,t);
    float grain=hash(floor(i.pos.xy))-.5;
    base+=grain*.019;
    float2 corner=abs(abs(p)-(_Size.xy*.5-39));
    base=lerp(base,rim,1-smoothstep(4.85,5.65,max(corner.x,corner.y)));
    if(_Ending.x>0){
     float2 screen=i.uv-.5;
     float2 sky=screen*float2(1.6,1);
     float hot=step(0,_Ending.w);
     // A slow moving bank of smoke catches the last light behind the portrait.
     float2 drift=sky*4+float2(t*.072,t*-.025);
     float haze=noise(drift)*.57+noise(drift*2.27)*.29+noise(drift*7.7)*.14;
     float3 tint=lerp(float3(.26,.56,.7),float3(.98,.51,.24),hot);
     float3 mist=float3(.049,.071,.096)+tint*(.18+.6*haze)*exp(-length((sky-float2(.34,.06))*1.85));
     [unroll]for(int b=0;b<3;b++){
       float2 tile=sky*(5+3*b)+float2(t*.018,2.3*b-t*.048);
       float2 cell=floor(tile);
       float f=hash(cell+float2(b*13,7));
       float2 delta=frac(tile)-.5-.31*sin(f*float2(24,57));
       float rad=length(delta)/(.11+.21*f);
       mist+=tint*smoothstep(.71,.96,f)*(.115*(1-smoothstep(.74,1,rad))+.22*exp(-rad*rad*6));
     }
     float3 skin=painted*float3(.92,.94,.97);
     float shadow=smoothstep(-.38,.26,screen.x);
     skin*=lerp(float3(.52,.61,.78),float3(1,.95,.93),shadow);
     skin+=tint*(.26*saturate(1-edge*.146)+.11*pow(saturate(screen.x+.46),3));
     float3 film=lerp(mist,skin,cover);
     film=lerp(film,dot(film,float3(.249,.65,.101))*float3(.98,.98,.94),_Ending.y);
     film=film*(1-.52*dot(screen,screen))+grain*.027;
     film*=1-smoothstep(.392,.393,abs(screen.y));
     base=lerp(base,film,_Ending.x);
    }
    return float4(SRGBToLinear(saturate(base))*(1-_Ending.z),1);
   }
   ENDHLSL
  }
 }
}
