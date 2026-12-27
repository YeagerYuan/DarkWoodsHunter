// 整张图的地面共用世界坐标总控：裂石板、柏油、青苔、泥沙和积水由一张总控图决定，跨区不断缝。
Shader "DarkWoods/HypnosRuins/Ground"
{
    Properties
    {
        [MainTexture]_BaseMap("裂石板",2D)="white"{}
        [Normal]_BumpMap("裂石板法线",2D)="bump"{}
        [NoScaleOffset]_SecondMap("碎裂地面",2D)="white"{}
        [Normal][NoScaleOffset]_SecondBump("碎裂地面法线",2D)="bump"{}
        [NoScaleOffset]_MossMap("青苔",2D)="white"{}
        [Normal][NoScaleOffset]_MossBump("青苔法线",2D)="bump"{}
        [Toggle(_PORT_SALT)]_Salt("盐壳",Float)=0
        [Normal][NoScaleOffset]_SaltN("盐粒法线",2D)="bump"{}
        [NoScaleOffset]_SoilMap("泥沙",2D)="white"{}
        [NoScaleOffset]_NoiseMap("做旧噪声",2D)="gray"{}
        [NoScaleOffset]_Control("总控图 R青苔 G积水 B泥沙 A压暗",2D)="black"{}
        _ControlRect("总控图范围 x z 宽 长",Vector)=(0,0,1,1)
        [NoScaleOffset]_PatinaMap("接触 · 滴水 · 遮雨 · 车辙",2D)="black"{}
        _PatinaUV("接触图集缩放与偏移",Vector)=(0,0,0,0)
        _PatinaAmount("港面风化",Range(0,1.5))=0
        [MainColor]_BaseColor("石板色调",Color)=(1,1,1,1)
        _MossColor("青苔色调",Color)=(1,1,1,1)
        _SoilColor("泥沙色调",Color)=(1,1,1,1)
        _Tile("石板每米重复",Float)=.2
        _BumpScale("法线强度",Range(0,2))=1
        _Desat("去色",Range(0,1))=.3
        _Contrast("贴图反差",Range(0,2))=1
        _Growth("整体青苔",Range(-1,1))=0
        _Water("整体积水",Range(-1,1))=0
        _UseControl("使用总控图",Range(0,1))=1
        _Smoothness("光滑度",Range(0,1))=.15
    }
    HLSLINCLUDE
    #pragma target 3.5
    #include "RuinsCore.hlsl"
    TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap);TEXTURE2D(_SecondMap);TEXTURE2D(_SecondBump);TEXTURE2D(_MossMap);TEXTURE2D(_MossBump);TEXTURE2D(_SoilMap);TEXTURE2D(_SaltN);TEXTURE2D(_NoiseMap);TEXTURE2D(_Control);
    TEXTURE2D(_PatinaMap);
    CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST,_ControlRect;
    float4 _PatinaUV;
    half _PatinaAmount;
    half4 _BaseColor,_MossColor,_SoilColor;
    float _Tile;
    half _BumpScale,_Desat,_Contrast,_Growth,_Water,_UseControl,_Smoothness;
    CBUFFER_END
    #define NZ(p) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,p)
    #define TX(t,p) SAMPLE_TEXTURE2D(t,sampler_BaseMap,p)
    struct RuinA{float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
    RuinV RuinVert(RuinA a)
    {
        RuinV o=(RuinV)0;
        UNITY_SETUP_INSTANCE_ID(a);UNITY_TRANSFER_INSTANCE_ID(a,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws=TransformObjectToWorld(a.pos.xyz);o.cs=TransformWorldToHClip(o.ws);
        o.n=TransformObjectToWorldNormal(a.n);o.col=1;
        OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
        return o;
    }
    ENDHLSL
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex RuinVert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _PORT_SALT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #if defined(_DBUFFER_MRT1)||defined(_DBUFFER_MRT2)||defined(_DBUFFER_MRT3)
            #define RUIN_DBUFFER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #endif
            half4 frag(RuinV i,bool front:SV_IsFrontFace):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 ng=normalize(i.n);if(!front)ng=-ng;
                float3 w=i.ws;
                half side=step(abs(ng.y),.55);
                float2 q=side>.5?(abs(ng.x)>abs(ng.z)?w.zy:w.xy):w.xz;
                float2 p=q*_Tile;
                half4 big=NZ(q*.0173+.11),mid=NZ(q.yx*.083),fine=NZ(q*.57);
                // 裂石板和碎裂地面大块交错
                half brk=smoothstep(.50,.66,big.r*.62+mid.r*.38);
                half4 a1=TX(_BaseMap,p),a2=TX(_SecondMap,p*1.31+.37);
                half3 b1=UnpackNormalScale(TX(_BumpMap,p),_BumpScale),b2=UnpackNormalScale(TX(_SecondBump,p*1.31+.37),_BumpScale);
                half3 a=lerp(a1.rgb,a2.rgb,brk);half3 b=lerp(b1,b2,brk);
                half h=Lum(a);
                a=RuinGrade(a,_BaseColor.rgb,_Desat,_Contrast);
                a*=.50+.98*(big.a*.25+mid.r*.35+big.r*.40);
                float2 cu=(w.xz-_ControlRect.xy)/_ControlRect.zw;
                half4 k=SAMPLE_TEXTURE2D(_Control,sampler_LinearClamp,cu)*_UseControl;
                half gap=saturate(1.15-h*2.6);
                // 地面图集按实际建筑、上下层和设备分别投射，叠在手绘总控之上。
                half contact=0, shelter=0, drip=0, rubber=0;
                UNITY_BRANCH if (_PatinaAmount>0)
                {
                    float2 pu=w.xz*_PatinaUV.xy+_PatinaUV.zw;
                    half4 patina=SAMPLE_TEXTURE2D(_PatinaMap,sampler_LinearClamp,pu)*_PatinaAmount*(1-side);
                    contact=saturate(patina.r);
                    shelter=saturate(patina.b);
                    drip=saturate(patina.g*(.38+.86*mid.r+.25*fine.a));
                    rubber=saturate(patina.a*(.26+.93*fine.r+.27*mid.a));
                    k.r=saturate(k.r+drip*.18+contact*.11-rubber*.22);
                    k.g=saturate(k.g*(1.-shelter*.29)+max(drip-rubber*.16,0)*.27);
                    k.b=saturate(k.b+drip*.057);
                }
                // 泥沙先填缝，再盖面
                half soil=smoothstep(.42,.80,(k.b+.10)*(.55+.75*mid.r)+gap*.34+(fine.a-.5)*.25+(k.b-.3)*.6)*(1-side);
                half3 sc=TX(_SoilMap,q*.41).rgb*_SoilColor.rgb;
                #ifdef _PORT_SALT
                // 位移过的盐堆不再依赖旧的平面泥沙遮罩，门槛和通道仍沿用原地面。
                half pile = smoothstep(.02,.28,w.y);
                half salt=lerp(soil,pile,smoothstep(.02,.30,abs(w.y)));
                salt=max(pile,salt);
                salt*=lerp(1.0,smoothstep(3.4,5.55,abs(w.z-52.0)),smoothstep(62.1,64.1,w.x));
                sc*=.91+.14*fine.b+.06*mid.r;
                soil=saturate(salt);
                #endif
                a=lerp(a,sc,soil*.94);
                // 青苔沿缝长，越靠墙越密
                half g=saturate(k.r+_Growth);
                half4 fin2=NZ(q*1.9+.3);
                half moss=smoothstep(.46,.92,g*(.40+.55*mid.r)+gap*.62*saturate(g*3+.12)+(fine.r-.5)*.62+(fin2.a-.5)*.34+(big.r-.5)*.20+(g-.45)*.50)*step(.001,g)*(1-side*.6);
                half3 mc=TX(_MossMap,q*.52).rgb;mc=lerp(mc,Lum(mc).xxx,.38)*_MossColor.rgb*(.45+.80*fine.a)*(.75+.5*mid.r);
                a=lerp(a,mc,moss);
                half3 mb=UnpackNormalScale(TX(_MossBump,q*.52),1);
                b=lerp(b,mb,saturate(moss+soil*.6));
                #ifdef _PORT_SALT
                half3 grains=UnpackNormalScale(TX(_SaltN,q*.79),.42);
                b=lerp(b,grains,soil);
                #endif
                a=lerp(a,Lum(a)*half3(.50,.515,.50),k.a*(.72+.28*mid.r));
                // 积水：低处先积，水面盖住法线
                half low=saturate(1-h*1.7);
                half wet=saturate(k.g+_Water*(1.-shelter*.44));
                half pool=smoothstep(.47,.66,wet*(.70+.42*mid.r)+low*.16+(big.r-.5)*.25+(fine.a-.5)*.05)*step(.01,wet)*(1-side);
                half damp=smoothstep(.10,.62,wet+low*.05+(mid.r-.5)*.10);
                a*=lerp(1,.62,damp*(1-moss*.5));
                a=lerp(a,a*.42,pool);
                // 车辙只留断续的暗橡胶和磨光痕，露天雨水沿屋檐落下，在接缝中沉积。
                half trace=rubber*(1.-pool*.84)*(1.-soil*.68);
                a*=lerp(half3(1,1,1),half3(.55,.54,.52),trace);
                a*=lerp(half3(1,1,1),half3(.74,.73,.68),drip*(1.-pool*.66));
                a*=1.-.46*contact;
                b=normalize(lerp(b,half3(0,0,1),pool*.97));
                half3 n;
                if(side>.5)n=normalize(ng+half3(0,b.y,0)*.7+(abs(ng.x)>abs(ng.z)?half3(0,0,b.x):half3(b.x,0,0))*.7);
                else n=normalize(half3(b.x+ng.x,ng.y*b.z,b.y+ng.z));
                SurfaceData s=(SurfaceData)0;
                s.albedo=a;s.alpha=1;s.occlusion=1;
                s.smoothness=lerp(lerp(_Smoothness*(.4+h),.42,damp*(1-moss)),.965,pool)*(1-.85*moss*(1-pool));
                s.occlusion=1.-.59*contact;
                if (_PatinaAmount>0) s.smoothness=saturate(s.smoothness+(.14*trace+.12*drip)*(1.-pool));
                InputData d=RuinInput(i,n);
                #ifdef RUIN_DBUFFER
                ApplyDecalToSurfaceData(i.cs,s,d);
                #endif
                RuinEnclose(s,d);
                half4 o=UniversalFragmentPBR(d,s);
                o.rgb=RuinAir(o.rgb,i.ws);
                return half4(o.rgb,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection,_LightPosition;
            float4 vs(RuinA a):SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                float3 w=TransformObjectToWorld(a.pos.xyz),n=TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-w);
                #else
                float3 l=_LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,n,l)));
            }
            half4 fs():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_instancing
            float4 vs(RuinA a):SV_POSITION{UNITY_SETUP_INSTANCE_ID(a);return TransformObjectToHClip(a.pos.xyz);}
            half fs(float4 p:SV_POSITION):SV_Target{return p.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile_instancing
            struct SV{float4 cs:SV_POSITION;half3 n:TEXCOORD0;};
            SV vs(RuinA a){SV o;UNITY_SETUP_INSTANCE_ID(a);o.cs=TransformObjectToHClip(a.pos.xyz);o.n=TransformObjectToWorldNormal(a.n);return o;}
            half4 fs(SV i):SV_Target{return half4(NormalizeNormalPerPixel(i.n),0);}
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags{"LightMode"="Meta"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MA{float4 pos:POSITION;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;};
            float4 vs(MA a):SV_POSITION{return UnityMetaVertexPosition(a.pos.xyz,a.uv1,a.uv2);}
            half4 fs():SV_Target
            {
                UnityMetaInput m=(UnityMetaInput)0;
                m.Albedo=half3(.17,.175,.15);
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
