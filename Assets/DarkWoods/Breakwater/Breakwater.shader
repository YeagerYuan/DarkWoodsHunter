Shader "Breakwater/Salt and steel"
{
    Properties{
        [NoScaleOffset] _Cage("检修灯遮光",2D)="white"{}
        [NoScaleOffset] _Shelter("Harbour visibility",3D)=""{}
        _ShelterMix("Harbour shelter strength", Range(0,1))=0
        _MarineAge("港区涂层老化", Range(0,1))=.86
        [NoScaleOffset] _CastBase("CastBase",2D)="gray"{}
        [NoScaleOffset] _CastMicro("CastMicro",2D)="gray"{}
        [NoScaleOffset] _CastRough("CastRough",2D)="gray"{}
        [NoScaleOffset] _RoadBase("RoadBase",2D)="gray"{}
        [NoScaleOffset] _RoadMicro("RoadMicro",2D)="gray"{}
        [NoScaleOffset] _RoadRough("RoadRough",2D)="gray"{}
        [NoScaleOffset] _SlabBase("SlabBase",2D)="gray"{}
        [NoScaleOffset] _SlabMicro("SlabMicro",2D)="gray"{}
        [NoScaleOffset] _SlabRough("SlabRough",2D)="gray"{}
        [NoScaleOffset] _IronBase("IronBase",2D)="gray"{}
        [NoScaleOffset] _IronMicro("IronMicro",2D)="gray"{}
        [NoScaleOffset] _IronRough("IronRough",2D)="gray"{}
        [NoScaleOffset] _Lower("Lower",Cube)=""{}
        [NoScaleOffset] _North("North",Cube)=""{}
        [NoScaleOffset] _Quay("Quay",Cube)=""{}
        [NoScaleOffset] _Tidal("Salt, rain, grit", 2D)="gray"{}
        [NoScaleOffset] _Basin("Park reflections", Cube)=""{}
    }
    SubShader{
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Cage); SAMPLER(sampler_Cage);
        TEXTURE3D(_Shelter); SAMPLER(sampler_Shelter);
        CBUFFER_START(UnityPerMaterial)
            float _ShelterMix;
            float _MarineAge;
        CBUFFER_END
        TEXTURE2D(_Tidal); SAMPLER(sampler_Tidal);
        TEXTURECUBE(_Basin); SAMPLER(sampler_Basin);
        TEXTURE2D(_CastBase);
        TEXTURE2D(_CastMicro);
        TEXTURE2D(_CastRough);
        TEXTURE2D(_RoadBase);
        TEXTURE2D(_RoadMicro);
        TEXTURE2D(_RoadRough);
        TEXTURE2D(_SlabBase);
        TEXTURE2D(_SlabMicro);
        TEXTURE2D(_SlabRough);
        TEXTURE2D(_IronBase);
        TEXTURE2D(_IronMicro);
        TEXTURE2D(_IronRough);
        TEXTURECUBE(_Lower); SAMPLER(sampler_Lower);
        TEXTURECUBE(_North); SAMPLER(sampler_North);
        TEXTURECUBE(_Quay); SAMPLER(sampler_Quay);
        SAMPLER(sampler_CastBase);
        struct Input{
            float4 pos:POSITION;
            float3 normal:NORMAL;
            float4 pigment:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output{
            float4 pos:SV_POSITION;
            float3 world:TEXCOORD0;
            half3 normal:TEXCOORD1;
            nointerpolation half4 surface:TEXCOORD2;
        };
        // The old north-gate puddle islands lie 31 mm above the slab.
        // Sink only these decals below their continuous substrate for all depth passes.
        // The intake guard and frame never rotate. Only the two surveyed blade sets carry codes 11 and 12.
        float _HarbourStudyClock;
        float2 baySpin(float2 direction,float code){
            float clock=_HarbourStudyClock>0?_HarbourStudyClock:_Time.y;
            // The inner intake is disconnected. The other runs against the duct pressure.
            float angle=code==11.0?clock*7.89+.054*sin(clock*1.163):.192;
            float sn,cs;
            sincos(angle,sn,cs);
            return float2(direction.x*cs-direction.y*sn,direction.x*sn+direction.y*cs);
        }
        float3 bayNormal(Input v){
            float3 m=TransformObjectToWorldNormal(v.normal);
            float k=round(255*v.pigment.a);
            if((k==11.0||k==12.0)&&abs(v.pos.x-45.64)<.045)
                m.yz=baySpin(m.yz,k);
            return m;
        }
        float3 deckSurface(Input v){
            float3 p=TransformObjectToWorld(v.pos.xyz);
            float typeCode=round(255.0*v.pigment.a);
            float surfaceCode=typeCode-floor(typeCode/16.0)*16.0;
            if((typeCode==11.0||typeCode==12.0)&&abs(v.pos.x-45.64)<.045){
                float2 centre=float2(3.176,typeCode==11.0?42.233:44.247);
                p.yz=centre+baySpin(p.yz-centre,typeCode);
            }
            if(surfaceCode==2 && abs(p.x-40.0)<6.5 && abs(p.z-40.0)<21.0 && p.y>.157 && p.y<.24)
                p.y=.147;
            return p;
        }
        Output projectVertex(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Output o;
            o.world=deckSurface(v);
            o.normal=bayNormal(v);
            // BW3 reserves the high nibble for the order of coincident paint, trim and panels.
            // Unmarked geometry keeps its original depth. Eye-space priority preserves the silhouette,
            // vertex positions, light projection and the original shadow caster.
            float code=round(255.0*v.pigment.a);
            float layer=floor(code*(1.0/16.0));
            o.surface=half4(v.pigment.rgb*v.pigment.rgb,code-layer*16.0);
            o.pos=TransformWorldToHClip(o.world);
            if(layer>0.0){
                float perspective=1.0-unity_OrthoParams.w;
                float depth=max(1.0,abs(o.pos.w));
                float slope=saturate(abs(dot(o.normal,GetWorldSpaceNormalizeViewDir(o.world))));
                float gap=max(0.00046/max(0.32,slope),0.0000035*depth);
                float dz=lerp(abs(UNITY_MATRIX_P._m22)*0.001,abs(UNITY_MATRIX_P._m23)*gap/depth,perspective);
                #if UNITY_REVERSED_Z
                    o.pos.z+=dz*layer;
                #else
                    o.pos.z-=dz*layer;
                #endif
            }
            return o;
        }
        ENDHLSL
        Pass{
            Name "Breakwater"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex projectVertex
            #pragma fragment shade
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            TEXTURE2D(_ServiceVisibility);
            float4x4 _ServiceFrames[4];
            float4 _ServiceChannel[4];
            float _ServiceCount;
            half ServiceGround(float3 p, half up, float range)
            {
                if (_ServiceCount < .5 || up < .68h || range > 44.0) return 1;
                half shadow = 0;
                [loop] for(int k=0; k<min((int)_ServiceCount,4); ++k)
                {
                    float3 q = mul(_ServiceFrames[k],float4(p,1)).xyz;
                    if (abs(q.y)>.085 || dot(q.xz,q.xz)>3.0) continue;
                    float2 uv=q.xz/3.6+.5;
                    half4 table=SAMPLE_TEXTURE2D_LOD(_ServiceVisibility,sampler_Tidal,uv,0);
                    half nearFade = 1-smoothstep(.008,.081,abs(q.y));
                    shadow=max(shadow,dot(table,_ServiceChannel[k])*nearFade);
                }
                return 1-shadow*(1-smoothstep(29.,44.,range));
            }
            half3 tide(float2 p){return SAMPLE_TEXTURE2D(_Tidal,sampler_Tidal,p).rgb-0.5;}
            // Packed 160 x 48 x (4 x 160) static visibility. A neutral fallback keeps other scenes unchanged.
            // R contains short, distance-weighted visibility. G contains the upper hemisphere.
            half2 ReadShelter(float3 p,half3 normalWS,float4 volume,float sector,half2 fallback)
            {
                float3 q=(p-volume.xyz)/volume.w;
                float3 border=float3(80,24,80)-abs(q);
                float blend=smoothstep(2,9,min(min(border.x,border.z),border.y));
                if (blend<=0) return fallback;
                // Offset into open air, clear of the two-sided host. Stay within the current slice.
                float3 tex=(q+normalWS*1.51)/float3(160,48,160)+.5;
                tex.z=(tex.z+sector)*.25;
                half2 v=SAMPLE_TEXTURE3D_LOD(_Shelter, sampler_Shelter,tex,0).rg;
                half nearOpen=smoothstep(.29h,.824h,v.r);
                half skyOpen=smoothstep(.18h,.95h,v.g);
                return lerp(fallback,half2(nearOpen,skyOpen),blend);
            }
            half2 HarbourVisibility(float3 p,half3 normalWS)
            {
                if (_ShelterMix < .001h) return 1;
                half2 v=half2(1,1);
                if (p.x>99){
                    if(p.z<-300) v=ReadShelter(p,normalWS,float4(214,8,-355,.57),2,v);
                    else v=ReadShelter(p,normalWS,float4(114,-2.1,-21,.167),0,v);
                }
                else{
                    v=ReadShelter(p,normalWS,float4(0,6,0,.504),3,v);
                    if(p.x>15.2 && p.z>10.2) v=ReadShelter(p,normalWS,float4(40,4,35,.31),1,v);
                }
                return lerp(half2(1,1),v,saturate(_ShelterMix));
            }
            // TideCar wheelbase 2.94 m, track 1.82 m. Receivers under a suspended car lose contact gradually.
            float4x4 _HarbourMirrorVP;
            float _HarbourMirrorEnabled;
            TEXTURE2D(_HarbourMirror); SAMPLER(sampler_HarbourMirror);
            float _QuayContactCount;
            float4x4 _QuayWorldToHull[4];
            half UnderCar(float3 p, half up, float distanceToEye)
            {
                if (up<.68h || distanceToEye>=77 || _QuayContactCount<.5) return 1;
                float occlusion=0;
                [loop] for(int k=0;k<min(4,(int)_QuayContactCount);k++)
                {
                    float3 q=mul(_QuayWorldToHull[k],float4(p,1)).xyz;
                    float gap=abs(q.y+.07);
                    if (gap>.54 || abs(q.x)>1.83 || abs(q.z)>3.0) continue;
                    float2 delta=abs(q.xz);
                    float2 edge=max(delta-float2(.62,1.79),0)*float2(1.43,1.08);
                    float hull=exp2(-2.9*dot(edge,edge))*(1-smoothstep(.08,.54,gap));
                    float2 nearTyre=(delta-float2(.91,1.47))*float2(3.7,2.83);
                    float tyre=exp2(-2.77*dot(nearTyre,nearTyre))*(1-smoothstep(.019,.18,gap));
                    occlusion=max(occlusion,.695*hull+.45*tyre);
                }
                return 1-min(.935,occlusion)*(1-smoothstep(58,77,distanceToEye));
            }
            // Trace the reflected view ray to a finite wall or roof, then look from the capture origin.
            // Only interior pixels use the parallax correction, smoothly fading back at each face.
            float3 RoomRay(float3 p,float3 r,float3 probe,float3 minimum,float3 maximum)
            {
                float3 inv=rcp(max(abs(r),.00002));
                float3 farPoint=lerp(minimum,maximum,step(0,r));
                float3 t=abs(farPoint-p)*inv;
                float3 border=min(maximum-p,p-minimum);
                float blend=smoothstep(0,1.82,min(border.x,border.z))*smoothstep(-.02,.135,border.y);
                float3 hit=p+r*min(t.x,min(t.y,t.z));
                return lerp(r,SafeNormalize(hit-probe),blend);
            }
            half4 shade(Output i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                float3 p=i.world;
                half3 N=normalize(i.normal);
                float3 V=GetWorldSpaceNormalizeViewDir(p);
                N=dot(N,V)<0?-N:N;
                half2 shelter=HarbourVisibility(p,N);
                half grounding=UnderCar(p,N.y,length(_WorldSpaceCameraPos-p));
                grounding*=ServiceGround(p,N.y,length(_WorldSpaceCameraPos-p));
                // Receiver footprint of the three fixed gantries. 1.175 m axle pitch, 0.2405 m rail head.
                if (p.y<.258 && p.y>.06 && N.y>.56h && abs(p.z+354.5)<12.0 && p.x>146.0 && p.x<317.0)
                {
                    float ox = p.x-(p.x<195.5 ? 159.0 : (p.x<268.0 ? 232.0 : 304.0));
                    float2 local = abs(float2(ox,p.z+354.5))-float2(8.0,7.5);
                    float2 edge = abs(local)-float2(2.45,1.46);
                    float soft = saturate(.72-.47*max(edge.x,edge.y));
                    float dx = local.x-clamp(round(local.x/1.175-.5)+.5,-1.5,1.5)*1.175;
                    float2 patch = float2(dx*2.58,max(0,abs(local.y)-.334)*2.04);
                    float steel = saturate(1-dot(patch,patch));
                    grounding*=1.0h-_ShelterMix*saturate(.49h*soft+.397h*steel);
                }
                float3 A=abs(N);
                float3 U=A.x>A.z?float3(0,0,1):float3(1,0,0);
                float3 W=float3(0,1,0);
                if(A.y>max(A.x,A.z)){U=float3(1,0,0);W=float3(0,0,1);}
                float2 st=float2(dot(p,U),dot(p,W));
                float d=length(_WorldSpaceCameraPos-p);
                half3 albedo=i.surface.rgb;
                half tag=i.surface.a;
                if(tag==11||tag==12)tag=6;
                // Deck paint is stored in the same material class as the yellow crane beams.
                // Height, footprint and geometric normal separate the markings from machine parts.
                bool apronLine = tag==6 && N.y>.993 && albedo.r>albedo.b*2.5 && albedo.g>albedo.b*1.6 &&
                    ((abs(p.y-.161)<.0025 && abs(p.x-40)<5.4 && abs(p.z-37)<29) ||
                     (abs(p.y-.1306)<.0025 && abs(p.z+353)<23 && p.x>120));
                if(apronLine) tag=0;
                // Offset salt marks on neighbouring louvres and castings in object space.
                half slats=(abs(p.x-110.635)<.104&&abs(p.z+21.79)<1.22&&abs(p.y+4.20)<.34)?1:0;
                if(slats>.5){
                    float shelf=round((-p.y-3.9)/.086);
                    st+=float2(.137,.251)*shelf;
                }
                if(p.y<1.57&&abs(p.z+369.31)<.65&&p.x>125&&p.x<322&&N.y<.83)
                    st+=round(p.x/12.0)*float2(.4351,.7135);
                // Continuous coordinates around the inspection bollards avoid an axis change on curved caps.
                if(p.y>.19&&p.y<1.22&&abs(p.x-34.77)<.212&&abs(p.z-17.3)<5.73){
                    float2 radial=p.xz-float2(34.77,11.79+3.67*round((p.z-11.79)/3.67));
                    if(length(radial)<.221 && length(radial)>.00001){
                        // Radial grain on the painted post, diffuse splatter on its end-cap.
                        float h=p.y;
                        // Unwrap the cylinder by its circumference. Place the UV seam away from the approach.
                        float around=atan2(radial.y,-radial.x+.0000002);
                        float index=round((p.z-11.79)/3.67);
                        float2 rim=float2(around*.162,h);
                        float2 top=float2(.842*radial.x-.54*radial.y,.54*radial.x+.842*radial.y);
                        st=abs(N.y)>.77?top:rim;
                        st=st*1.437+index*float2(2.7,5.2);
                    }
                }
                if(abs(abs(p.x-40.)-5.8)<1.1&&p.z>24&&p.z<62&&p.y>.55&&p.y<5.6&&tag==6){
                    float bayIndex=floor((p.z-24.)/5.3);
                    st+=float2(.486,.907)*bayIndex+float2(.226,.631)*step(40.,p.x);
                }
                // Anchor each of the concrete ribs to a different patch of the weather map.
                if(tag==0 && p.x>27 && p.x<36 && p.z>22 && p.z<28.8 && p.y>.96 && p.y<10){
                    float rib=floor((p.x-26.9)*.613);
                    st+=rib*float2(1.947,3.124);
                }
                // Track coating age across adjacent castings, independent of wall UV repeats.
                half craneCoat=0;
                if(tag==6 && p.x>122 && p.x<335 && abs(p.z+354.5)<17 && p.y>.184){
                    float2 bay=floor((p.xz+float2(3.1,373.5))*float2(.08333333,.211));
                    float fx=frac(dot(bay,float2(.763282,.31833)));
                    st+=bay.x*float2(4.811,1.207)+float2(6.253,5.781)*fx;
                    craneCoat=fx-.5;
                }
                if(tag==6 && p.y<-.9 && A.y<.45 && abs(p.x-110.63)<.57 && abs(p.z+22.71)<2.65){
                    float2 blot=tide(st*float2(.433,.172)+.733).rg;
                    st+=blot*float2(.142,.263)+float2(.628,.315)*st.y;
                }
                half3 stain=tide(st*.038+p.xz*.0012);
                half3 pores=tide(st*.36);
                half3 grit=tide(st*1.45);
                half3 wash=tide(st*float2(.184,.013)+stain.r*.008);
                if(apronLine){
                    half coverage=smoothstep(-.314h,.072h,grit.r+.61h*pores.g+.24h*wash.b);
                    albedo=lerp(half3(.224,.23,.238),albedo*.802h,coverage);
                }
                half wall=1-A.y;
                half run=saturate(.18+stain.g*1.5+wash.g*.85+wash.r);
                half decay=saturate((pores.g+grit.r+stain.r+wash.g*.27-.48)*6);
                float weather=stain.r*.36+stain.g*.235+pores.r*.25+pores.g*.24+grit.b*.24+grit.g*.23;
                if(albedo.r>albedo.b*3 && albedo.g>albedo.b*2 && tag!=5)
                    albedo*=half3(.916,.935,.94);
                if(p.y<-.9 && p.x>109.7 && p.x<112.17 && abs(p.z+22.71)<2.65 && tag==6)
                    decay*=.01+.46*smoothstep(-.14,.21,pores.b+stain.r*.6);
                albedo*=1+craneCoat*half3(.39,.52,.59);
                half bump=.128;
                half gloss=.024;
                half power=19;
                half3 emission=0;
                if(tag==0 || tag==6 || tag==8)
                {
                    if(tag==8){
                        float bands=(p.x+p.z-p.y*.52)*2.86;
                        // Filter both edges, including the wrap seam. Fade subpixel stripes to their mean.
                        float footprint=max(fwidth(bands),0.012);
                        float mark=0.25-abs(frac(bands-0.25)-0.5);
                        float stripe=lerp(smoothstep(-footprint*0.5,footprint*0.5,mark),0.5,smoothstep(0.35,1.0,footprint));
                        albedo=lerp(float3(.013,.019,.023),float3(.75,.447,.078),stripe);
                    }
                    weather+=wall*(wash.g*.54+wash.b*.34+wash.r*.25-run*.27);
                    albedo*=max(.23,1+weather);
                    albedo*=lerp(1,half3(.54,.47,.40),decay*.72);
                    albedo*=1-.33*saturate(1-max(p.y-.17,0)*1.43)*wall;
                    if(tag==6){gloss=.095;power=48;albedo=lerp(albedo,half3(.21,.073,.022),decay*wall*.47);}
                }
                else if(tag==7)
                {
                    half asphalt=1-smoothstep(.07,.16,albedo.r);
                    albedo*=lerp(1,half3(1.25,1.13,1.01),asphalt)*max(.35,1+weather*.87+(pores.b*.23+grit.b*.17)*asphalt);
                    albedo*=1-decay*.26;
                    bump=.19;
                    gloss=.043+asphalt*.04;
                }
                else if(tag==4)
                {
                    albedo*=1+pores.r*.52+grit.g*.22;
                    emission+=albedo*.071;
                    bump=.04;
                }
                else if(tag==1)
                {
                    albedo*=.76+wash.g*.047;
                    bump=.004;
                    power=128;
                    gloss=.25;
                }
                else if(tag==5) emission=albedo*2.23;
                else if(tag==9) emission=albedo*.075;
                if(tag==2||tag==3)
                {
                    half3 wave=tide(st*.051+float2(.002,.006)*_Time.y)+tide(st*.085-float2(.003,.001)*_Time.y);
                    grit=wave;
                    bump=tag==3?.34:.021;
                    gloss=.55;
                    power=124;
                }
// Metre projection shared with the offline look. RGB normal maps are OpenGL, linear, never unpacked as DXT5nm.
                float2 dpdx=ddx(st),dpdy=ddy(st);
                half wet=0.0h;
                half waterDepth=0.0h;
                half roughness=tag==1?.18h:.65h;
                if(tag==0 || tag==7 || tag==6 || tag==8)
                {
                    half3 tint,tn;
                    half rr;
                    float2 coord=st;
                    if(tag==6||tag==8){
                        tint=SAMPLE_TEXTURE2D_GRAD(_IronBase,sampler_CastBase,coord/2.81,dpdx/2.81,dpdy/2.81).rgb;
                        tn=SAMPLE_TEXTURE2D_GRAD(_IronMicro,sampler_CastBase,coord/2.81,dpdx/2.81,dpdy/2.81).rgb*2-1;
                        rr=SAMPLE_TEXTURE2D_GRAD(_IronRough,sampler_CastBase,coord/2.81,dpdx/2.81,dpdy/2.81).r;
                        tint=lerp(half3(1,1,1),clamp(tint*4.1,.23,1.26),.23+.54*decay);
                    }else if(tag==7 && i.surface.r<.135){
                        tint=SAMPLE_TEXTURE2D_GRAD(_RoadBase,sampler_CastBase,coord/3.7,dpdx/3.7,dpdy/3.7).rgb;
                        tn=SAMPLE_TEXTURE2D_GRAD(_RoadMicro,sampler_CastBase,coord/3.7,dpdx/3.7,dpdy/3.7).rgb*2-1;
                        rr=SAMPLE_TEXTURE2D_GRAD(_RoadRough,sampler_CastBase,coord/3.7,dpdx/3.7,dpdy/3.7).r;
                        tint=lerp(half3(1,1,1),clamp(tint*4.2,.35,1.5),.67);
                    }else if(A.y>.72){
                        tint=SAMPLE_TEXTURE2D_GRAD(_SlabBase,sampler_CastBase,coord/6.25,dpdx/6.25,dpdy/6.25).rgb;
                        tn=SAMPLE_TEXTURE2D_GRAD(_SlabMicro,sampler_CastBase,coord/6.25,dpdx/6.25,dpdy/6.25).rgb*2-1;
                        rr=SAMPLE_TEXTURE2D_GRAD(_SlabRough,sampler_CastBase,coord/6.25,dpdx/6.25,dpdy/6.25).r;
                        tint=lerp(half3(1,1,1),clamp(tint*2.3,.41,1.43),.67);
                    }else{
                        tint=SAMPLE_TEXTURE2D_GRAD(_CastBase,sampler_CastBase,coord/4.27,dpdx/4.27,dpdy/4.27).rgb;
                        tn=SAMPLE_TEXTURE2D_GRAD(_CastMicro,sampler_CastBase,coord/4.27,dpdx/4.27,dpdy/4.27).rgb*2-1;
                        rr=SAMPLE_TEXTURE2D_GRAD(_CastRough,sampler_CastBase,coord/4.27,dpdx/4.27,dpdy/4.27).r;
                        tint=lerp(half3(1,1,1),clamp(tint*2.4,.37,1.4),.7);
                    }
                    half concrete= (tag==0 || tag==7) ? 1.0h:0.0h;
                    // Moist pores, patchy surface film, standing water.
                    // Reuse filtered material channels, no additional texture samples.
                    half exposure=smoothstep(-1.25h,.14h,p.y);
                    half upward=smoothstep(.87h,.997h,N.y)*concrete;
                    half level=stain.g*.66h+stain.b*.49h+pores.r*.29h+(rr-.48h)*.089h;
                    half soak=upward*lerp(.31h,1.0h,exposure)*smoothstep(-.24h,.14h,level);
                    half film=soak*smoothstep(.007h,.21h,level);
                    half pool=film*smoothstep(.152h,.238h,level);
                    // Sloped apron at the dock and slab floor under the northern lock.
                    half inner=1-smoothstep(5.23,7.4,abs(p.x-40));
                    inner*=1-smoothstep(14.3,18,abs(p.z-40.0));
                    half dock=(1-smoothstep(15.0,24.0,abs(p.z+353.0)))*smoothstep(120,140,p.x);
                    half basin=max(inner,dock)*upward*(1-smoothstep(.06,.171,abs(p.y-.142)));
                    half recessed=stain.g*.81h+stain.b*.38h+.052h*pores.r+.035h*wash.b+.045h*pores.b;
                    half standing=basin*smoothstep(.052h,.119h,recessed);
                    // Rain-sheltered patches are interrupted by worn concrete, exposed ones by fine aggregate.
                    standing*=1.0h-smoothstep(.41h,.72h,pores.r+grit.b*.62h)*.49h;
                    film=lerp(film,max(.32h*film,standing),basin);
                    pool=lerp(pool,standing,basin);
                    waterDepth=pool;
                    albedo*=1.0h-.27h*waterDepth;
                    wet=saturate(.126h*soak+.54h*film+.334h*pool);
                    half dryR=clamp(.17h+rr*.64h,.22h,.87h);
                    roughness=lerp(lerp(dryR,.228h,film),.065h,pool);
                    half porous=lerp(.15h,.36h,saturate(rr+.13h));
                    albedo*=lerp(tint,1,.21h)*(1-porous*soak)*(1-.19h*wall*run);
                    half relief=(1.0h-.53h*film)*(1.0h-.955h*pool);
                    half3 nearN=normalize(N+(U*tn.x+W*tn.y)*(.39h+.35h*concrete)*relief);
                    N=normalize(lerp(nearN,N,smoothstep(28,118,d)));
                    bump*=.19h*relief;
                    gloss=lerp(gloss,.134h,wet);
                    power=lerp(94,10,roughness);
                }
                N=normalize(N+bump*(U*(grit.g+grit.b)+W*(grit.r+pores.b)));
                half edge=1-saturate(dot(V,N));
                half fresnel=pow(edge,4);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc=ComputeScreenPos(TransformWorldToHClip(p));
                #else
                    float4 sc=TransformWorldToShadowCoord(p);
                #endif
                Light sun=GetMainLight(sc);
                half nl=saturate(dot(N,sun.direction));
                half shadow=sun.shadowAttenuation;
                half3 H=SafeNormalize(sun.direction+V);
                half spec=gloss*pow(saturate(dot(H,N)),power)*nl;
                float2 ss=GetNormalizedScreenSpaceUV(i.pos);
                AmbientOcclusionFactor ao=GetScreenSpaceAmbientOcclusion(ss);
                half contact=lerp(.068h,1.0h,ao.indirectAmbientOcclusion)*lerp(.32h,1.0h,shelter.x*shelter.x);
                half roof=saturate((-p.y-.48)*.38);
                half3 ambient=lerp(half3(.242,.254,.262),half3(.57,.62,.679),saturate(.46+.54*N.y));
                half lock=(1-smoothstep(5,7,abs(p.x-40)))*(1-smoothstep(22,27,abs(p.z-40)))*(1-step(8.7,p.y));
                half3 diffuse=ambient*(1-roof*.63)*(1-lock*.39)*contact;
                half openSky=smoothstep(.05,.92,shelter.y);
                diffuse*=lerp(half3(.63,.68,.78),half3(.79,.86,.95),openSky);
                diffuse*=lerp(half3(.57h,.602h,.653h),half3(1,1,1),shelter.y);
                // Soft reflected light under the portal and along the stair sconces.
                if(roof>0){
                    float2 q=float2(p.x-110.7, p.z+18.1);
                    float hall=rcp(1+dot(q,q*float2(.093,.176)));
                    if(abs(p.x-110.53)<1.4 && abs(p.z+23.79)<1.6){
                        float level=clamp(round((p.y+4.7)/1.264),0,2);
                        float3 offset=float3(p.x-110.552,p.y+4.7-level*1.264,max(abs(p.z+23.79)-.201,0));
                        half spill=rcp(1+dot(offset,offset)*57.);
                        diffuse+=half3(.49,.72,.81)*spill*contact;
                        if(tag==5)emission*=half3(2.05,2.44,2.68)*(.95+.055*level);
                    }
                    float stepIndex=clamp(round((p.x-96.18)/1.16),0,9);
                    float3 delta=float3(p.x-(96.18+stepIndex*1.16),p.y-(.35-stepIndex*.58),abs(q.y)-1.97);
                    float halo=rcp(1+dot(delta,delta)*3.8);
                    diffuse+=(hall*half3(.49,.52,.48)+halo*half3(1.24,1.51,1.62))*roof*contact;
                }
                if(lock>0){
                    float bay=clamp(round((p.z-30)/5.3),0,5);
                    float2 off=float2(abs(p.x-40)-5.78,p.z-30-bay*5.3);
                    float glow=rcp(1+.89*dot(off,off)+.67*pow(max(abs(p.y-4.16)-1.26,0),2));
                    half supply=frac((bay+1)*.618h);
                    // Line sources follow the lamp extents, with cooler spill on the painted metal.
                    float3 wallLight=float3(40+sign(p.x-40)*5.72,clamp(p.y,2.9,5.42),30+5.3*bay);
                    float3 wRay=wallLight-p;
                    float3 cRay=float3(clamp(p.x,36.88,43.12),7.76,30+5.3*bay)-p;
                    half wDot=saturate(.14+.86*dot(N,SafeNormalize(wRay)));
                    half cDot=saturate(.28+.72*dot(N,SafeNormalize(cRay)));
                    half wRad=rcp(.238+dot(wRay,wRay));
                    half cRad=rcp(.311+dot(cRay,cRay));
                    half3 tC=lerp(half3(.56,.77,1.0),half3(1,.79,.52),supply);
                    half wallBlur=rcp(1+dot(wRay,wRay)*float(2.17));
                    half3 lift=tC*(wRad*wDot*(1.73+1.49*supply)+cRad*cDot*2.17+wallBlur*.84);
                    half3 hv=SafeNormalize(V+SafeNormalize(cRay));
                    half metalGlint=pow(saturate(dot(N,hv)),17)*gloss*cRad;
                    diffuse+=contact*lock*lift;
                    emission+=lock*tC*metalGlint*.84;
                    half3 temperature=lerp(half3(.69,.84,1.0),half3(1,.817,.625),supply*supply);
                    diffuse+=lock*contact*temperature*(.038+glow*(.37+.37*supply));
                    if(tag==5){
                        half panel=saturate(1.0h-max(0.0h,abs(p.y-4.16)-.77h)*1.16h);
                        half edgeDark=smoothstep(.005,.19,abs(abs(p.y-4.16)-1.216));
                        half endFade=1-smoothstep(1.058,1.26,abs(p.y-4.16));
                        half rimFade=smoothstep(.114,.151,abs(off.y));
                        half socket=saturate(1-.721*rimFade-.39*(1-endFade));
                        half variation=(.916+.39*pores.r+.64*stain.b+.13*grit.g)*lerp(socket,1,smoothstep(5.7,7.45,p.y));
                        variation*=bay==1?.43:1;
                        half level=lerp(.61h,1.93h,supply)*lerp((.4+.6*panel)*(.48+.52*edgeDark),1,smoothstep(5.7,7.45,p.y))*variation;
                        emission*=lerp(half3(1,1,1),temperature*level,saturate(_ShelterMix*lock));
                    }
                }
                if(tag==4) nl=.23+.71*abs(dot(N,sun.direction));
                diffuse+=sun.color*nl*lerp(.021h*(.35h+.65h*shelter.y),.48h,shadow)*(1-.95*roof)*(1-.76*lock)*ao.directAmbientOcclusion;
                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                    InputData inputData=(InputData)0;
                    inputData.normalizedScreenSpaceUV=ss;
                    inputData.positionWS=p;
                    uint lightCount=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp=GetAdditionalLight(lightIndex,p);
                        half f=saturate(dot(lamp.direction,N));
                        diffuse+=lamp.color*(min(lamp.distanceAttenuation,.64)*(.09+.68*f)*contact);
                    LIGHT_LOOP_END
                #endif
                // Exposure and service intervals differ for each pair of steel doors.
                // Avoid blending paint into glass, lettering, lights or horizontal deck marks.
                if(slats>.5)diffuse*=.53+.39*smoothstep(110.56,110.715,p.x);
                if(tag==5&&lock>.03&&p.y>5.9){
                    half temp=.5h+.5h*sin(round(p.z*.189)*2.62);
                    emission*=lerp(half3(.75,.807,.93),half3(1.23,1.14,.973),temp);
                }
                // The wall lamp is recessed into a steel liner. Secondary bounce colours the reveals.
                if(roof>.7 && abs(p.y+3.46)<1.3 && p.x>110.2 && p.x<111.9 && abs(p.z+22.1)<2.6){
                    float3 dSconce=p-float3(110.667,-3.437,-22.794);
                    float hood=saturate(.52-.38*normalize(dSconce+float3(.001,.001,.001)).y);
                    float cove=rcp(.074+dot(dSconce,dSconce));
                    diffuse+=half3(.37,.207,.053)*hood*cove*contact;
                    float3 dPad=p-float3(111.083,-3.87,-20.32);
                    float3 lensDist=dSconce*float3(1.06,.735,1);
                    half fall=rcp(1+dot(lensDist,lensDist)*13.7);
                    half bounce=saturate(.37+.63*N.x)*fall;
                    diffuse+=half3(2.85,1.73,.573)*bounce*bounce*contact;
                    diffuse+=half3(.39,.248,.152)*fall;
                    half cyan=rcp(1+dot(dPad,dPad)*58.3);
                    diffuse+=half3(1.18,.874,.591)*fall*contact+half3(.091,.66,.68)*cyan*contact;
                    if(tag==5)emission*=1+cyan*1.48;
                    if(abs(p.x-110.527)<.007 && N.x>.78){
                        float2 maskUV=(p.zy-float2(-22.794,-3.437))/.94+.5;
                        half blocked=1-SAMPLE_TEXTURE2D(_Cage,sampler_Cage,saturate(maskUV)).r;
                        half taper=1-smoothstep(.37,.5,max(abs(maskUV.x-.5),abs(maskUV.y-.5)));
                        diffuse*=1-.866*blocked*taper;
                        spec*=1-.79*blocked*taper;
                    }
                }
                if(p.x>28.6&&p.x<34.31&&abs(p.z-24.277)<.61&&p.y<.67){
                    half dirt=saturate(.55h+.52h*wash.g+.72h*stain.r+.21h*grit.r);
                    float gap=min(abs(p.z-24.32),abs(p.y-.16)+.25);
                    half foot=(1-smoothstep(0.,.49,gap))*(1-smoothstep(.024,.272,p.y-.16));
                    albedo*=lerp(half3(1,1,1),half3(.42,.40,.33),foot*(.4+.6*dirt));
                    diffuse*=1-.62*foot;
                }
                half paintWeight = _MarineAge * _ShelterMix;
                if(paintWeight>.001h && (tag==0 || tag==6) && wall>.42h)
                {
                    half age=0;
                    half runoff=saturate(.45h+wash.g*1.19h+pores.r*.29h+stain.b*.73h+grit.r*.18h);
                    half seep=smoothstep(.19h,.76h,runoff)*(.47h+.48h*run);
                    if(lock>.001h && p.z>30.32 && p.z<56.25 && p.y<5.46 && A.x>.95h){
                        float slot=(p.z-30.)/5.3;
                        float id=floor(slot);
                        float u=frac(slot)-.5;
                        half strip=1-smoothstep(.343,.416,abs(u));
                        half door=strip*smoothstep(5.72,5.86,abs(p.x-40))*smoothstep(.3,.62,p.y)*(1-smoothstep(4.79,5.21,p.y));
                        // Paint loads stay constant for the whole door instead of following the camera.
                        half warm=id<1 ? .87h : id<2 ? .54h : id<3 ? .22h : id<4 ? .07h : .37h;
                        warm=lerp(.98h-warm,warm,step(40,p.x));
                        half3 enamel=lerp(half3(.50,.84,.91),half3(1.38,.78,.43),warm);
                        albedo *= lerp(1.0h,enamel,door*paintWeight*.88h);
                        age=door*saturate(.29h+warm*.66h)*(.42h+seep);
                    }
                    half coast=smoothstep(118,145,p.x)*(1-smoothstep(-328,-299,p.z));
                    half band=(1-smoothstep(.1,2.93,p.y))*coast;
                    age=max(age,coast*smoothstep(.33h,.78h,runoff)*(.28h+.62h*band));
                    if(p.y<-.8)age=max(age,roof*saturate(.03h+.57h*seep));
                    age*=1+craneCoat*.92;
                    if(roof>.85 && p.x>109.7 && p.x<112.17 && abs(p.z+22.71)<2.65)
                        age*=.13+.24*smoothstep(-.1,.21,stain.b+.35*pores.r);
                    half oxide=paintWeight*age*saturate(.18h+.65h*runoff+.25h*decay);
                    albedo=lerp(albedo,half3(.172,.068,.026)*(.76h+pores.g),oxide*.79h);
                    albedo*=1-oxide*.26h;
                    roughness=lerp(roughness,.76h,oxide*.58h);
                    spec*=1-.68h*oxide;
                }
                if(p.y<.18&&abs(abs(p.x-40)-5.92)<.186&&p.z>15.02&&p.z<29.45){
                    half cavity=smoothstep(.070,.163,p.y);
                    diffuse*=.31h+.67h*cavity;
                    spec*=cavity;
                }
                if(p.x>210.5&&p.x<217&&p.z< -360.1&&p.z> -367.98&&p.y<.156&&N.y>.86){
                    float2 sa=p.xz-float2(213.54,-366.637);
                    float2 sb=p.xz-float2(212.47,-363.06);
                    half fines=saturate(max(1-dot(sa,sa*float2(.61,1.73)),1-dot(sb,sb*float2(.45,1.37)))+.27h*grit.g);
                    diffuse*=1-.43*fines;
                    wet*=1-.83*fines;waterDepth*=1-.89*fines;
                }
                half3 c=albedo*diffuse+sun.color*spec*shadow*.32+emission;
                float3 R=reflect(-V,N);
                half3 sky=lerp(half3(.175,.213,.253),half3(.68,.78,.861),saturate(.29+R.y*.94));
// Blend surveyed reflection volumes at their entrances. Keep the garden probe for the basin.
                half3 env=GlossyEnvironmentReflection(R,p,roughness,1,ss);
                half b1=(1-smoothstep(-2.4,-.23,p.y))*(1-smoothstep(30,36,max(abs(p.x-120),abs(p.z+40))));
                half portal=(1-smoothstep(8,15,abs(p.x-40)))*(1-smoothstep(17,29,abs(p.z-37)))*(1-smoothstep(8,15,p.y));
                half shore=smoothstep(92,144,p.x)*(1-smoothstep(-326,-262,p.z));
                if(tag==1||tag==2||tag==3||tag==6||wet>.01){
                    float mip=tag==2||tag==3?1.6:roughness*6.5;
                    float3 northRay=R;
                    if(b1>.001){
                        float3 ray=RoomRay(p,R,float3(115.1,-3.7,-18.25),float3(109.3,-5.34,-34),float3(133.3,-.4,-9));
                        env=lerp(env,SAMPLE_TEXTURECUBE_LOD(_Lower,sampler_Lower,ray,mip).rgb,b1);
                    }
                    if(portal>.001){
                        northRay=RoomRay(p,R,float3(40,2.3,28),float3(34,-.07,26.53),float3(46,7.96,58.33));
                        float sharpMIP=lerp(mip,.77h,tag==2?1.0h:waterDepth);
                        env=lerp(env,SAMPLE_TEXTURECUBE_LOD(_North,sampler_North,northRay,sharpMIP).rgb,portal);
                    }
                    if(shore>.001){
                        float3 ray=RoomRay(p,R,float3(195,2.7,-365),float3(167,-.1,-378),float3(225,32,-338));
                        env=lerp(env,SAMPLE_TEXTURECUBE_LOD(_Quay,sampler_Quay,ray,mip).rgb,shore);
                    }
                    sky=lerp(sky,min(env,3.1h),.83+.17*b1);
                    // Overlay the low-resolution mirror on level wet patches only, retaining the probes at the edges.
                    half waterMask=(tag==2?1:waterDepth)*smoothstep(.935h,.998h,N.y);
                    if(_HarbourMirrorEnabled>.5 && waterMask>.001 && abs(p.y-.14)<.095){
                        float4 clip=mul(_HarbourMirrorVP,float4(p,1));
                        float2 uv=clip.xy/max(1e-4,clip.w)*.5+.5;
                        float2 border=min(uv,1-uv);
                        float onScreen=smoothstep(.006,.042,min(border.x,border.y))*step(.05,clip.w);
                        float2 slope=N.xz*float2(.011,-.015);
                        // World-anchored decaying circular waves, filtered out past the near field.
                        // Cell radius and time envelope confine the disturbance inside its cell.
                        if(d<22.0 && waterMask>.14h){
                            float2 cell=p.xz*1.39;
                            float2 anchor=floor(cell);
                            float3 h=frac(anchor.xyx*float3(.11369,.13787,.12813));
                            h+=dot(h,h.yzx+19.19);
                            float3 seed=frac((h.xxy+h.yzz)*h.zyx);
                            float2 diff=frac(cell)-(.31+.38*seed.xy);
                            float dist=length(diff);
                            float age=frac((_HarbourStudyClock>0?_HarbourStudyClock:_Time.y)*.641+seed.z);
                            float delta=dist-.55*age;
                            float amp=smoothstep(.004,.085,age)*(1-smoothstep(.13,.46,age));
                            amp*=1-smoothstep(.24,.305,dist);
                            amp*=(1-smoothstep(.008,.086,abs(delta)))*(1-smoothstep(8,21,d));
                            float2 dir=diff*rsqrt(.00043+dot(diff,diff));
                            slope+=dir*float2(.0033,-.006)*sin(98.0*delta)*amp*(.38+.62*shore);
                        }
                        half3 planar=SAMPLE_TEXTURE2D_LOD(_HarbourMirror,sampler_HarbourMirror,uv+slope,0).rgb;
                        sky=lerp(sky,planar,onScreen*waterMask*.90);
                    }
                    half reflectivity=(.0204h+.82h*fresnel*edge)*wet;
                    reflectivity=lerp(reflectivity,.091h+.865h*fresnel*edge,waterDepth);
                    if(tag==6)reflectivity=(.047+.116*fresnel)*(1-roughness);
                    if(tag==1)reflectivity=.135+.45*fresnel;
                    c=lerp(c,sky*contact,reflectivity);
                }
                if(tag==2 || tag==3)
                {
                    half3 reflected=tag==2?sky*lerp(lerp(.06,.37,shadow),.87,max(portal,shore)):sky;
                    if(tag==2 && distance(p.xz,float2(-40,-40))<10.1)
                        reflected=SAMPLE_TEXTURECUBE_LOD(_Basin,sampler_Basin,R,.42).rgb;
                    c=lerp(c,reflected,tag==2?.15+.73*fresnel:.064+.65*fresnel);
                }
                if(tag!=5 && tag!=9) c*=grounding;
                half fog=1-exp2(-max(0,d-25)*(.0018+.0041*smoothstep(48,283,d)));
                fog*=lerp(1,.39,saturate((_WorldSpaceCameraPos.y-65)*.009));
                fog*=1-roof*.81;
                c=lerp(c,dot(c,half3(.2126,.7152,.0722)).xxx,.183);
                // The perimeter range sits above the sea mist. Keep some rock contrast above the lower layer.
                half3 haze=half3(.486,.57,.645);
                half facing=pow(saturate(dot(-V,normalize(float3(.85,.20,-.49)))),6);
                haze+=half3(.42,.288,.178)*facing;
                fog*=1-.29*smoothstep(138.,572.,d);
                if (d>490 && p.y>3 && dot(p.xz,p.xz)>370000.)
                {
                    float seaAir=smoothstep(456.,796.,d)*smoothstep(3.,113.,p.y);
                    half rock=dot(tide((p.xz+float2(.61,-.43)*p.y)*.0067),half3(.62,.6,.38));
                    half mineral=dot(tide((p.xz+float2(.58,-.39)*p.y)*.0265),half3(.36,.135,.35));
                    float foothill=smoothstep(615.,842.,p.x)*(1-smoothstep(1082.,1232.,p.x))*smoothstep(4.,101.,p.y);
                    half gully=saturate(.62-.33*N.z+.27*mineral-.41*N.y);
                    haze=lerp(haze,half3(.32,.395,.46)-gully*half3(.131,.116,.082),foothill*.63);
                    half relief=saturate(.39h+.39h*N.y-.22h*N.z+rock*.59h+mineral*.47h);
                    c=lerp(c,half3(.166,.202,.229)*(.49+relief),seaAir*.76);
                    haze=lerp(haze,half3(.471,.536,.611),seaAir*.47);
                    fog*=1-seaAir*(.359h-.16h*relief);
                    half terracing=dot(tide(float2(.021*p.x+.008*p.z,.043*p.y+.016*p.z)),half3(.24,.91,.55));
                    half ledge=smoothstep(.055,.856,N.y+.31*terracing);
                    half sunward=dot(N,normalize(float3(.81,.19,-.21)));
                    haze+=seaAir*half3(.065,.073,.084)*(.79*mineral+rock*.29);
                    haze+=foothill*half3(.071,.068,.074)*(sunward+(ledge-.46)*.74+terracing*.88);
                    float skirt=smoothstep(584.,792.,p.x)*(1-smoothstep(1262,1351,p.x))*(1-smoothstep(20.,94.,p.y));
                    half3 strata=tide(p.zy*float2(.006,.014)+p.x*.0033);
                    half ripples=tide(p.zy*float2(.008,.036)+p.x*.005).r;
                    half cliff=saturate(.63-.33*N.x+.35*N.y+.427*strata.b+.31*strata.r);
                    half shelf=saturate(1-smoothstep(10.,84.,p.y+strata.b*39.+ripples*54.));
                    half backwash=saturate((.5+.5*sin(p.z*.013))*shelf);
                    haze*=1-foothill*.16*cliff;
                    haze+=half3(.095,.121,.14)*shelf*(.8+strata.r);
                    fog=lerp(fog,1.,backwash*.22);
                    fog*=1-foothill*.147-skirt*(.17+.21*ripples);
                    haze+=half3(.16,.12,.06)*facing;
                    haze+=skirt*half3(.18,.19,.21)*ripples;
                }
                return half4(lerp(c,haze,fog),1);
            }
            ENDHLSL
        }
        Pass {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormals"}
            HLSLPROGRAM
            #pragma vertex projectVertex
            #pragma fragment normalOut
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 normalOut(Output o):SV_Target{
                float3 n=normalize(o.normal);
                if(dot(n,_WorldSpaceCameraPos-o.world)<0)n=-n;
                #ifdef _GBUFFER_NORMALS_OCT
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
        Pass {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex projectVertex
            #pragma fragment depth
            #pragma multi_compile_instancing
            half4 depth(Output o):SV_Target{return 0;}
            ENDHLSL
        }
        Pass {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex castVertex
            #pragma fragment depth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            float4 castVertex(Input v):SV_POSITION{
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p=deckSurface(v);
                float3 n=bayNormal(v);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 dir=normalize(_LightPosition-p);
                #else
                    float3 dir=_LightDirection;
                #endif
                float4 cp=TransformWorldToHClip(ApplyShadowBias(p,n,dir));
                return ApplyShadowClamping(cp);
            }
            half4 depth():SV_Target{return 0;}
            ENDHLSL
        }
    }
}