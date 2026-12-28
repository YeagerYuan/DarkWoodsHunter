Shader "DarkWoods/HypnosRuins/DockSteel"
{
    Properties
    {
        [MainColor]_BaseColor("底色", Color) = (1,1,1,1)
        [MainTexture][NoScaleOffset]_Mask("表面遮蔽 · 边缘 · 落水 · 缝隙", 2D) = "white"{}
        [NoScaleOffset]_Plate("旧钢板", 2D) = "gray"{}
        [NoScaleOffset]_NoiseMap("港区做旧噪声", 2D) = "gray"{}
        [NoScaleOffset]_Linen("旧帆布", 2D) = "gray"{}
        [NoScaleOffset]_Masonry("混凝土", 2D) = "gray"{}
        [NoScaleOffset]_Crushed("老楼混凝土断口", 2D) = "gray"{}
        [NoScaleOffset]_Aging("剥落 · 雨迹 · 起伏 · 划痕", 2D) = "gray"{}
        [NoScaleOffset]_Hull("厂区旧钢", 2D) = "gray"{}
        [NoScaleOffset]_Oak("实木纹理", 2D) = "gray"{}
        [NoScaleOffset]_Crust("盐壳纹理", 2D) = "gray"{}
        [NonModifiableTextureData][NoScaleOffset]_OldIronNR("裸钢法线与粗糙度、金属度",2D)="gray"{}
        [NonModifiableTextureData][NoScaleOffset]_GrainNR("断口法线与粗糙度",2D)="gray"{}
        _Shelter("积尘 · 油垢 · 苔藓 · 底缘", Vector) = (.40,.38,.33,.55)
        _Placement("底面 · 高度 · 随动 · 纹理偏移", Vector) = (0,1,0,0)
        _Washdown("甲板冲洗", Range(0,1)) = 0
        _Oxide("氧化与褪漆", Range(0,2))=1
        _Runoff("水痕", Range(0,2))=1
        _Relief("表面起伏", Range(0,2))=1
        _Salt("盐渍", Range(0,2))=1
        _MaskStrength("细部烘焙", Range(0,1))=1
    }
    HLSLINCLUDE
    #pragma target 3.5
    #include "../Shaders/RuinsCore.hlsl"
    TEXTURE2D(_Aging);
    TEXTURE2D(_Hull);
    TEXTURE2D(_Oak);
    TEXTURE2D(_Crust);
    TEXTURE2D(_OldIronNR); TEXTURE2D(_GrainNR);
    TEXTURE2D(_Plate);
    TEXTURE2D(_Linen);
    TEXTURE2D(_Masonry);
    TEXTURE2D(_Crushed);
    TEXTURE2D(_NoiseMap);
    TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _Shelter;
        float4 _Placement;
        half _Washdown;
        half _Oxide,_Runoff,_Relief,_Salt,_MaskStrength;
    CBUFFER_END
    // 顶点颜色为线性底色开平方，A 为近邻遮蔽。UV3 独立保存金属度、光滑度、磨损及材质类别或原发光强度。
    struct Part
    {
        float4 pos : POSITION;
        float3 n : NORMAL;
        float2 uv : TEXCOORD0;
        half4 metal : TEXCOORD3;
        half4 color : COLOR;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    void Fade(float4 cs)
    {
        #if defined(LOD_FADE_CROSSFADE)
            LODFadeCrossFade(cs);
        #endif
    }
    ENDHLSL
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Back
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex DockVert
            #pragma fragment DockFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #define NOISE(x) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,x)
            #include "../Furnace/PortRelief.hlsl"
            #include "DockFinish.hlsl"
            RuinV DockVert(Part a)
            {
                RuinV o=(RuinV)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.os=a.pos.xyz;o.ws=TransformObjectToWorld(o.os);
                o.cs=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(a.n);
                o.uv=a.uv;o.t=a.metal;o.col=a.color;
                OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
                return o;
            }
            half4 DockFrag(RuinV i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Fade(i.cs);
                half3 ng=normalize(i.n);
                half3 on=TransformWorldToObjectNormal(ng);
                half3 base=i.col.rgb*i.col.rgb*_BaseColor.rgb;
                SurfaceData s=(SurfaceData)0;
                half3 n=ng;
                QuaySurface(i,ng,on,base,s,n);
                // 入口断梯沿用原楼断面纹理。断面、破边和朝上的积苔按世界坐标接回原楼。
                UNITY_BRANCH if((int)round(i.t.w*255.)==DOCK_BREAK)
                {
                    float3 p=i.ws;
                    half3 weights=ng*ng;weights=weights*weights*weights;
                    weights/=max(dot(weights,half3(1,1,1)),.0001);
                    float3 u=p*.338;
                    half3 face=SAMPLE_TEXTURE2D(_Crushed,sampler_LinearRepeat,u.zy).rgb*weights.x+
                               SAMPLE_TEXTURE2D(_Crushed,sampler_LinearRepeat,u.xz).rgb*weights.y+
                               SAMPLE_TEXTURE2D(_Crushed,sampler_LinearRepeat,u.xy).rgb*weights.z;
                    half4 big=NOISE(p.xz*.021+p.y*float2(.017,.011));
                    half4 sm=NOISE(p.zx*.11+p.y*float2(.07,.09));
                    half4 fine=NOISE((p.xz+p.y*.7)*.63);
                    float along=abs(ng.x)>abs(ng.z)?p.z:p.x;
                    half st=NOISE(float2(along*.19,p.y*.013+along*.002)).g;
                    half stFine=NOISE(float2(along*.83,p.y*.031)).g;
                    half streak=saturate(smoothstep(.46,.86,st*.72+stFine*.36)*(.35+.9*big.r))*(1-abs(ng.y))*.58;
                    half bright=saturate(2.85*Lum(base));
                    half3 c=RuinGrade(face,half3(2.25,2.21,1.97),.47,1.07)*(.41+.83*bright);
                    c*=saturate(.77+.18*big.r+.17*sm.r-streak*.42)*(.75+.25*i.col.a);
                    half mk=saturate(ng.y)*1.05+streak*.35-Lum(face)*.35;
                    half moss=smoothstep(.62,.98,mk*(.42+.9*sm.r)+(big.r-.5)*.8-.132);
                    half3 plant=lerp(half3(.030,.037,.017),half3(.088,.106,.040),saturate(fine.a*.9+sm.a*.35));
                    s.albedo=lerp(lerp(s.albedo,c,.89),plant,moss*.94);
                    // 局部高度梯度只用于断梯表面，远处自然衰减。
                    float h=Lum(face)*.046;
                    float3 dx=ddx(p),dy=ddy(p);
                    float3 a=cross(dy,ng),b=cross(ng,dx);float det=dot(a,dx);
                    float3 sub=(a*ddx(h)+b*ddy(h))*sign(det)/max(abs(det),1e-9);
                    n=normalize(ng-clamp(sub,-.32,.32)*saturate(1-(length(dx)+length(dy))*4.7));
                    s.smoothness=.177+.12*streak;s.metallic=.006;
                }
                InputData d=RuinInput(i,n);
                RuinEnclose(s,d);
                return half4(RuinAir(UniversalFragmentPBR(d,s).rgb,i.ws),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment Shadow
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            float3 _LightDirection,_LightPosition;
            float4 ShadowVertex(Part a):SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a);
                float3 w=TransformObjectToWorld(a.pos.xyz),n=TransformObjectToWorldNormal(a.n);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l=normalize(_LightPosition-w);
                #else
                    float3 l=_LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,n,l)));
            }
            half4 Shadow(float4 cs:SV_POSITION):SV_Target{Fade(cs);return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment Depth
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            float4 DepthVertex(Part a):SV_POSITION{UNITY_SETUP_INSTANCE_ID(a);return TransformObjectToHClip(a.pos.xyz);}
            float Depth(float4 cs:SV_POSITION):SV_Target{Fade(cs);return cs.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalsVertex
            #pragma fragment Normals
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct ViewN{float4 cs:SV_POSITION;half3 n:TEXCOORD0;};
            ViewN NormalsVertex(Part a){UNITY_SETUP_INSTANCE_ID(a);ViewN o;o.cs=TransformObjectToHClip(a.pos.xyz);o.n=TransformObjectToWorldNormal(a.n);return o;}
            half4 Normals(ViewN i):SV_Target
            {
                Fade(i.cs);
                half3 n=NormalizeNormalPerPixel(i.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
