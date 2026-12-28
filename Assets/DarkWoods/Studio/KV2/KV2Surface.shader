Shader "DarkWoods/Studio/KV2 Lit"
{
    Properties
    {
        _MainTex ("Albedo",2D)="white"{}
        _Normals ("Normal +Y",2D)="bump"{}
        _ORM ("Occlusion roughness metallic",2D)="white"{}
        _Coat ("Coat",2D)="white"{}
        _Emission ("Emission",2D)="black"{}
        _Empty ("No magazine",2D)="black"{}
        _Part ("材质类型",Float)=0
        _Tint ("装置底色",Vector)=(0,0,0,1)
        _Finish ("装置表面",Vector)=(0,0,0,0)
        _Rounds ("Rounds",Float)=30
        [HideInInspector] _KV2LightAccess ("日光与天空可见度",Vector)=(1,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            sampler2D _MainTex,_Normals,_ORM,_Coat,_Emission,_Empty;
            CBUFFER_START(UnityPerMaterial)
                float _Part,_Rounds;
                float4 _Tint,_Finish,_KV2LightAccess;
            CBUFFER_END
            float4 _KV2Fire,_GuardSource,_GuardPhase;
            float _KV5Grip,_StudioRed,_KnifeSunLimit;
            float4x4 _GLocal,_KV2GunFromWorld;
            float4 _JointsL[20],_KV2Contact[8];
            static const float3 lumaWeights=float3(.2126,.7152,.0722);

            struct Vertex
            {
                float4 pos:POSITION;
                float3 normal:NORMAL;
                float4 tangent:TANGENT;
                float2 uv:TEXCOORD0;
            };
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 eye:TEXCOORD1;
                float3 n:TEXCOORD2;
                float3 t:TEXCOORD3;
                float3 b:TEXCOORD4;
                float3 world:TEXCOORD5;
                float3 gun:TEXCOORD6;
            };

            Varyings vert(Vertex v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.gun=mul(_KV2GunFromWorld,float4(o.world,1)).xyz;
                o.uv=v.uv;
                o.eye=-TransformWorldToView(o.world);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.t=TransformObjectToWorldDir(v.tangent.xyz,false);
                o.b=cross(o.n,o.t)*v.tangent.w*GetOddNegativeScale();
                return o;
            }
            float closedHand(float3 x,float3 n){
                float sum=0.;
                [loop] for(int j=0;j<5;j++){
                    float maximum=0.;
                    [unroll] for(int k=0;k<3;k++){
                        float4 b=_JointsL[j*4+k],e=_JointsL[j*4+k+1];
                        float3 d=e.xyz-b.xyz;
                        float v=saturate(dot(x-b.xyz,d)/max(dot(d,d),1.e-8));
                        float4 z=lerp(b,e,v);
                        float3 h=z.xyz-x;
                        float dist2=max(dot(h,h),.0000005);
                        float edge=saturate(1.-dist2*550.);
                        float vis=saturate(.18+dot(h,n)*rsqrt(dist2));
                        maximum=max(maximum,vis*edge*saturate(z.w*z.w/dist2));
                    }
                    sum+=maximum;
                }
                return .21+.79*exp2(-1.15*sum*2.37);
            }

            float digit(float2 p,int value,float aa)
            {
                // Seven illuminated bars, clockwise from the top plus the middle.
                const int bits[10]={63,6,91,79,102,109,125,7,127,111};
                int mask=bits[clamp(value,0,9)];
                p.x*=.65;
                int h=p.y<-.25?0:(p.y>.25?3:6);
                int v=p.x<0?(p.y<0?5:4):(p.y<0?1:2);
                float2 d=abs(p);
                float hor=abs(d.y-(h==6?0:.414))+max(0,d.x-.189);
                float ver=abs(d.x-.245)+max(0,abs(d.y-.207)-.135);
                float a=min(((mask>>h)&1)?hor:1,((mask>>v)&1)?ver:1);
                return 1-smoothstep(.05-aa,.068+aa,a);
            }
            float panel(float2 uv,float lit,inout float3 body)
            {
                if(_Rounds==45)return lit;
                float off=dot(tex2D(_Empty,uv).rgb,lumaWeights);
                // Blue albedo and its normal map both contain the static 45.
                // Four readouts on KV2_OP_09 have different UV rotations.
                float2 px=float2(uv.x,1-uv.y)*4096;
                float2 q=0;
                if(px.x>3970 && px.y>1390 && px.y<1490)
                    q=float2(px.y-1440,4013-px.x)/float2(76,56);
                else if(px.x>3745 && px.x<3877 && px.y>1867 && px.y<1978)
                    q=float2(1922-px.y,px.x-3810)/float2(100,108);
                else if(px.x>1780 && px.x<1916 && px.y>2295 && px.y<2393)
                    q=(float2(1848,2343)-px)/float2(118,76);
                else if(px.x>1306 && px.x<1444 && px.y>2311 && px.y<2409)
                    q=(float2(1375,2359)-px)/float2(118,76);
                else return _Rounds<0?off:lit;
                body=.016;
                if(_Rounds<0)return off;
                float a=floor(_Rounds*.1);
                int d=(int)(q.x<0?a:_Rounds-10*a);
                float2 coord=float2((q.x+(q.x<0?.25:-.25))*2,q.y);
                float aa=clamp(length(fwidth(coord))*.23,.008,.12);
                return .68*digit(coord,d,aa);
            }
            float nearLine(float3 p,float3 a,float3 b)
            {
                float3 d=b-a;
                return length((p-a)-d*saturate(dot(p-a,d)/max(dot(d,d),1e-6)));
            }
            float contactShade(float3 p,bool skin)
            {
                if(skin)
                {
                    if(_KV5Grip>1.5)
                    {
                        float d=nearLine(p,float3(0,.087,.21),float3(0,.087,.46))-.035;
                        d=min(d,nearLine(p,float3(0,.05,.01),float3(0,-.065,-.014))-.021);
                        d=min(d,nearLine(p,_KV2Contact[0].xyz,_KV2Contact[1].xyz)-.022);
                        return .56+.44*smoothstep(-.002,.042,d);
                    }
                    if(_KV5Grip>.5)
                    {
                        // The pistol runs down +Z. The frame stays in the palm when the magazine leaves.
                        float gap=nearLine(p,float3(0,.049,-.038),float3(0,.055,.239))-.019;
                        gap=min(gap,nearLine(p,float3(0,.023,.004),float3(0,-.067,-.02))-.018);
                        gap=min(gap,nearLine(p,_KV2Contact[0].xyz,_KV2Contact[1].xyz)-.015);
                        return .55+.45*smoothstep(-.002,.036,gap);
                    }
                    float d=nearLine(p,float3(-.419,.011,0),float3(.157,.011,0))-.034;
                    d=min(d,nearLine(p,float3(.045,-.026,0),float3(.093,-.142,0))-.022);
                    d=min(d,nearLine(p,_KV2Contact[0].xyz,_KV2Contact[1].xyz)-.025);
                    return .53+.47*smoothstep(-.002,.066,d);
                }
                float l=nearLine(p,_KV2Contact[2].xyz,_KV2Contact[3].xyz)-.022;
                float r=nearLine(p,_KV2Contact[5].xyz,_KV2Contact[6].xyz)-.025;
                float tip=min(length(p-_KV2Contact[4].xyz),length(p-_KV2Contact[7].xyz))-.008;
                return .48+.52*smoothstep(-.005,.036,min(min(l,r),tip));
            }

            float3 paint(float3 albedo,bool skin,float emission)
            {
                float grey=dot(albedo,lumaWeights);
                // Classify the unlit paint, never a lit pixel. Reject the cool
                // white polymer, dark gunmetal and cyan lettering of the atlas.
                float gap=albedo.b-albedo.g;
                float hue=gap/max(.01,albedo.b-albedo.r);
                float blue=(skin || emission>.0001)?0.:smoothstep(.105,.245,gap)
                    *smoothstep(.51,.69,hue)*(1.-smoothstep(.96,1.,hue));
                // Bring the photographic white shell and black anodized parts
                // into the measured reflectance range of the studio materials.
                float neutral=skin?grey:.018+.406*grey+.141*sqrt(grey);
                // Map the enamel before lighting so wear, occlusion and neutral
                // reflections stay in the original material. Lift the darker
                // KV5 / KV5R paint while keeping the KV2 highlights below white.
                float3 lacquer=albedo*min(1.37,.19/max(.01,grey));
                float3 vermilion=float3(lacquer.b*(1.55-.72*lacquer.b),
                                         lerp(lacquer.r,lacquer.g,.12),lacquer.r*.8);
                lacquer=lerp(lacquer,vermilion,_StudioRed);
                return skin ? lerp(albedo,grey.xxx,.17) : lerp(neutral.xxx,lacquer,blue);
            }

            // The camera overlay has no world shadow map.
            float3 foregroundLighting(InputData data,SurfaceData surface,half3 allLights)
            {
                BRDFData brdf;
                InitializeBRDFData(surface,brdf);
                Light main=GetMainLight(data,CalculateShadowMask(data),CreateAmbientOcclusionFactor(data,surface));
                half3 sun=LightingPhysicallyBased(brdf,main,data.normalWS,data.viewDirectionWS);
                // Preserve ambient and local lighting on exposed skin in bright levels.
                if(_KnifeSunLimit>0.)
                {
                    float peak=max(main.color.r,max(main.color.g,main.color.b));
                    float excess=1.-_KnifeSunLimit/max(_KnifeSunLimit,peak);
                    return max(0.,allLights-sun*excess);
                }
                float3 indirect=max(0.,allLights-sun);
                float3 c=indirect*lerp(.69,.85,_KV2LightAccess.y)+sun*lerp(.035,.64,_KV2LightAccess.x);
                float rim=pow(1.-saturate(dot(data.normalWS,data.viewDirectionWS)),3.);
                float sky=lerp(.16,1.,saturate(.55+.45*data.normalWS.y));
                float polish=saturate(.21+.44*surface.metallic+.47*surface.smoothness);
                c+=float3(.65,.79,.83)*(.065+.072*_KV2LightAccess.y)*rim*polish*sky*surface.occlusion;
                float peak=max(c.x,max(c.y,c.z));
                return c/(1.+max(peak-.28,0.)*.91);
            }

            float4 frag(Varyings i):SV_Target
            {
                bool cuff=_Part>4.5;
                bool skin=_Part>2.5 && !cuff;
                float light=(skin || cuff)?0.:dot(tex2D(_Emission,i.uv).rgb,lumaWeights);
                float3 base=cuff ? _Tint.rgb : paint(tex2D(_MainTex,i.uv).rgb,skin,light);
                if(cuff && _StudioRed>.5 && _Tint.b>_Tint.r)
                    base=float3(_Tint.b,lerp(_Tint.r,_Tint.g,.15),_Tint.r*.65);
                float3 ts=tex2D(_Normals,i.uv).rgb*2-1;
                float3 orm=cuff?float3(.91,_Finish.xy):skin?float3(1,_Part>3.5?.34:.61,0):tex2D(_ORM,i.uv).rgb;
                float coat=cuff?.02:skin?.10:tex2D(_Coat,i.uv).r;
                if(_Part<-.5)
                {
                    // KV5 and KV5R use Unity tangent normals and an RGBA metal/AO/wear/smoothness mask.
                    float4 mask=tex2D(_ORM,i.uv);
                    ts=UnpackNormal(tex2D(_Normals,i.uv));
                    orm=float3(mask.g,1.-mask.a,mask.r);
                    coat=.026;
                }
                ts.xy*=skin?.43:1.;
                float3 ng=normalize(i.n);
                float3 n=cuff?ng:normalize(ng*ts.z+i.t*ts.x+i.b*ts.y);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.positionCS=i.pos;
                inputData.normalWS=n;
                inputData.viewDirectionWS=v;
                inputData.bakedGI=max(SampleSH(n),float3(.105,.11,.12));
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                inputData.shadowMask=1;
                inputData.vertexLighting=VertexLighting(i.world,n);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=base;
                surface.smoothness=1-clamp(sqrt(orm.g*orm.g+.29*coat),.18,.94);
                surface.metallic=saturate(orm.b);
                surface.occlusion=lerp(.32,1.,orm.r);
                surface.alpha=1;
                bool portGun=!skin && !cuff && _KV2LightAccess.z>.5;
                if(portGun)inputData.bakedGI*=lerp(.55,.90,_KV2LightAccess.y);
                float3 c=UniversalFragmentPBR(inputData,surface).rgb;
                if(portGun || (skin && _KnifeSunLimit>0.))c=foregroundLighting(inputData,surface,c);
                float3 nv=mul((float3x3)UNITY_MATRIX_V,n);
                if(cuff)
                {
                    float power=_GuardSource.w;
                    float grazing=pow(1.-saturate(dot(n,v)),3.);
                    c+=base*_Finish.z*(.022+pow(saturate(power),1.4)*3.1);
                    c+=lerp(float3(.016,.32,1.),float3(1.,.043,.015),_StudioRed)*power*(.009+.122*grazing+.055*saturate(-nv.x-nv.z));
                    float3 local=TransformWorldToObject(i.world);
                    float2 lightBox=max(float2(0.,0.),abs(local.xz+float2(0.,.045))-float2(.009,.001));
                    float wrap=exp2(-174.*length(lightBox))*step(.009,-local.y);
                    c+=lerp(float3(.014,.32,1.),float3(1.,.053,.016),_StudioRed)*wrap*power*(.91+.09*sin(_GuardPhase.x*5.))*.48;
                    return float4(c,1.);
                }
                // Skin and coated metal catch the large west window differently.
                // A soft fill retains detail at grazing angles when the shoulder faces away.
                if(skin)c+=base*(.049+.052*saturate(n.y+.28));
                else c=c/(1.+max(0.,c-.7)*.78);
                c*=contactShade(i.gun,skin);
                float3 fire=_KV2Fire.xyz+i.eye;
                float falloff=.3+.7*saturate(dot(nv,normalize(fire)));
                c+=_KV2Fire.w*falloff*base*3.2/(1+dot(fire,fire)*26);
                if(!skin)
                {
                    if(_Part>1.5)light=panel(i.uv,light,c);
                    c+=light*2.1;
                }
                float3 at=float3(-i.eye.xy,i.eye.z);
                float3 dl=_GuardSource.xyz-at;
                float3 nloc=mul((float3x3)UNITY_MATRIX_V,n)*float3(1.,1.,-1.);
                float gl=saturate(dot(nloc,normalize(dl)));
                float lit=_GuardSource.w*1.27*gl/(1.+dot(dl,dl)*178.);
                c+=lit*base;
                if(skin){
                    float3 loc=mul(_GLocal,float4(at,1.)).xyz;
                    float cylinder=1.-smoothstep(.044,.073,length(loc.xy));
                    float distBand=min(abs(-loc.z-.045),abs(-loc.z-.145));
                    float ao=1.-smoothstep(.010,.030,distBand);
                    float saddle=(1.-smoothstep(.068,.087,abs(loc.z+.098)))*smoothstep(-.026,.001,loc.y);
                    c*=1.-.55*cylinder*max(ao,saddle);
                    if(loc.z>-.032 && dot(loc,loc)<.034)
                        {
                            c*=closedHand(i.world,ng);
                            float innerPalm=smoothstep(.036,.075,loc.z)*smoothstep(.15,.74,dot(nloc,normalize(dl)));
                            c*=1.-.42*innerPalm;
                        }
                    c+=base*lit*pow(1.-saturate(dot(n,v)),3.)*.43;
                    // A soft reflected source from the curved field falls off
                    // down the left arm. Do not tint the KV2 or the firing hand.
                    float graze=pow(1.-saturate(dot(n,v)),2.2);
                    float face=saturate(.23+.91*nloc.z-.37*nloc.x+.19*nloc.y);
                    float scatter=1.-smoothstep(.155,.351,length(loc));
                    float fieldLight=_GuardSource.w*scatter*(.029+.24*face+.77*graze);
                    c+=lerp(float3(.025,.348,1.),float3(1.,.067,.027),_StudioRed)*(fieldLight+.107*lit);
                }
                return float4(c,1.);
            }
            ENDHLSL
        }
    }
}
