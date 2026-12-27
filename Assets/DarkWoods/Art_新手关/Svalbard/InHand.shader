Shader "DarkWoods/Svalbard/InHand"
{
    Properties
    {
        [MainTexture] _BaseMap ("原始贴图", 2D) = "white" {}
        [MainColor] _BaseColor ("原始底色", Color) = (1,1,1,1)
        [Normal] _BumpMap ("原始法线", 2D) = "bump" {}
        _MetallicGlossMap ("金属度与光滑度", 2D) = "white" {}
        [HideInInspector] _SvalDiffuse ("间接光", 2D) = "black" {}
        [HideInInspector] _SvalLobe ("反射方向", 2D) = "grey" {}
        [Toggle(_UTL_VIEW)] _KnifeRig ("归零之刃取景", Float) = 0
        [Toggle(_ARM_SURFACE)] _ArmSurface ("手枪双臂", Float) = 0
        [Toggle(_EDGE_STEEL)] _Blade ("刀刃", Float) = 0
        _Fill ("补光", Range(0,1)) = .074
        _Grain ("拉丝", Range(0,1)) = .55
        _Glow ("冰蓝嵌条", Range(0,3)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_vertex _UTL_VIEW
            #pragma shader_feature_local _ _EDGE_STEEL _ARM_SURFACE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Breakwater/Orchid/UTLProjection.hlsl"
            #include "Bounce.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill, _Grain, _Glow;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 n : TEXCOORD1;
                half4 coat : TEXCOORD2;
                float3 uv : TEXCOORD3;
                #ifdef _ARM_SURFACE
                    half4 t : TEXCOORD4;
                #elif defined(_EDGE_STEEL)
                    float2 fibre : TEXCOORD4;
                #endif
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, float3 uv : TEXCOORD0, half4 color : COLOR, float4 tangent : TANGENT)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=UTLPositionCS(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.coat=color;
                #ifdef _ARM_SURFACE
                    o.t=half4(TransformObjectToWorldDir(tangent.xyz),tangent.w*GetOddNegativeScale());
                #elif defined(_EDGE_STEEL)
                    o.fibre=float2(p.x*96.,(p.y+p.z*.53)*570.);
                #endif
                return o;
            }
            float Grain(float2 p)
            {
                float3 h=frac(p.xyx*float3(.1031,.103,.0973));
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                InputData d=(InputData)0;
                d.positionWS=i.world;
                d.normalWS=NormalizeNormalPerPixel(i.n);
                d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    d.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    d.shadowCoord=TransformWorldToShadowCoord(i.world);
                #endif
                d.shadowMask=1;
                SurfaceData s=(SurfaceData)0;
                s.alpha=1;
                #if defined(_EDGE_STEEL)
                    float2 st=i.fibre;
                    float2 f=smoothstep(0.,1.,frac(st));
                    float2 a=floor(st);
                    float row0=lerp(Grain(a),Grain(a+float2(1,0)),f.x);
                    float row1=lerp(Grain(a+float2(0,1)),Grain(a+1.),f.x);
                    half g=(lerp(row0,row1,f.y)-.5)*_Grain*(1.-smoothstep(.32,1.2,length(fwidth(st))));
                    s.albedo=i.coat.rgb*i.coat.rgb*(1.+.16*g);
                    s.occlusion=lerp(.43,1.,i.coat.a);
                    s.metallic=i.uv.x;
                    s.smoothness=saturate(i.uv.y+.27*g);
                #else
                    s.albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb*_BaseColor.rgb;
                    #ifdef _ARM_SURFACE
                        half3 t=normalize(i.t.xyz);
                        half3 b=cross(d.normalWS,t)*i.t.w;
                        half3 detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv.xy),.72h);
                        d.normalWS=normalize(mul(detail,half3x3(t,b,d.normalWS)));
                        half4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv.xy);
                        s.metallic=mask.r*.55h;
                        s.smoothness=.29h+mask.a*.49h;
                        s.occlusion=1;
                    #else
                        s.occlusion=i.coat.a;
                        s.smoothness=lerp(.32h,.39h,smoothstep(.04h,.19h,s.albedo.r-s.albedo.b));
                    #endif
                #endif
                d.bakedGI=ColdBounce(i.world,d.normalWS,SampleSH(d.normalWS));
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    d.vertexLighting=VertexLighting(d.positionWS,d.normalWS);
                #endif
                half3 lit=UniversalFragmentPBR(d,s).rgb;
                half facing=saturate(dot(d.normalWS,d.viewDirectionWS));
                half3 sky=normalize(half3(-.27h,.93h,.24h));
                half wrap=saturate(.49h+.51h*dot(d.normalWS,sky));
                half3 bounce=(s.albedo*(.27h+.63h*wrap)+Pow4(1.-facing)*.042h)*half3(.75h,.92h,1.);
                lit*=lerp(.46h,1.h,s.occlusion);
                lit+=_Fill*bounce*s.occlusion;
                // 漫反射偏白的前景在明暗交界处保留通道比例。自发光嵌条独立处理。
                half peak=max(lit.r,max(lit.g,lit.b));
                lit*=.78h/(1.h+max(0.h,peak-.20h)*.89h);
                #ifdef _EDGE_STEEL
                    half e=i.uv.z;
                    half3 ice=lerp(half3(.22,.47,.75),half3(.77,.944,1),step(1.,e));
                    ice=lerp(ice,half3(.5,.755,1),step(3.,e));
                    half intensity=_Glow*e/(1.+.53*e);
                    lit=lit*(1.-saturate(intensity*.64))+intensity*ice;
                #endif
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
