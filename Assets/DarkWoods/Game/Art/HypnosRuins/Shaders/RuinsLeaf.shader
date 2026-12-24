// 树冠、藤蔓、草。逆光时叶片透亮，整丛用统一的蓬松法线，远看是一团而不是碎片。
Shader "DarkWoods/HypnosRuins/Leaf"
{
    Properties
    {
        [MainTexture]_BaseMap("叶片",2D)="white"{}
        [MainColor]_BaseColor("色调",Color)=(1,1,1,1)
        [Normal]_BumpMap("法线",2D)="bump"{}
        [NoScaleOffset]_NoiseMap("噪声",2D)="gray"{}
        _Cutoff("镂空阈值",Range(0,1))=.4
        _Desat("去色",Range(0,1))=0
        _Contrast("贴图反差",Range(0,2))=1
        _Trans("透光",Range(0,2))=.8
        _TransColor("透光颜色",Color)=(.72,.78,.30,1)
        _Round("蓬松法线",Range(0,1))=.6
        _Center("树冠中心（物体坐标）",Vector)=(0,0,0,0)
        _UpBias("法线朝上",Range(0,1))=0
        _Vary("株间差异",Range(0,1))=.3
        _Sway("风摆幅度（米）",Range(0,.5))=.05
        _SwayFrom("从多高开始摆",Float)=.0
        _SwayRange("摆动渐入高度",Float)=4
        _Blade("草叶渐变（用顶点色）",Range(0,1))=0
        _RootColor("草根颜色",Color)=(.03,.04,.015,1)
        [Toggle(_ALPHATEST_ON)]_AlphaTest("镂空",Float)=1
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("剔除",Float)=0
    }
    HLSLINCLUDE
    #pragma target 3.5
    #include "RuinsCore.hlsl"
    TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap);
    TEXTURE2D(_NoiseMap);
    CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor,_TransColor,_RootColor;
    float4 _Center;
    half _Cutoff,_Desat,_Contrast,_Trans,_Round,_UpBias,_Vary,_Blade;
    float _Sway,_SwayFrom,_SwayRange;
    float _Cull,_AlphaTest;
    CBUFFER_END
    struct RuinA{float4 pos:POSITION;float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;half4 col:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
    float3 Wind(float3 w,float3 os,half tip)
    {
        float3 root=float3(UNITY_MATRIX_M._m03,UNITY_MATRIX_M._m13,UNITY_MATRIX_M._m23);
        float h=lerp(saturate((w.y-root.y-_SwayFrom)/max(_SwayRange,.01)),tip,_Blade);
        float t=_Time.y;
        float gust=.55+.45*sin(t*.37+dot(w.xz,float2(.031,.043)));
        float2 q=float2(sin(t*1.13+dot(w.xz,float2(.31,.17))+w.y*.23),cos(t*.91+dot(w.xz,float2(.19,.29))))*gust;
        q+=.28*float2(sin(t*3.7+dot(w,float3(2.1,1.3,1.7))),cos(t*4.3+dot(w,float3(1.7,1.9,2.3))));
        w.xz+=(q+float2(.55,.3)*gust)*_Sway*h*h;
        return w;
    }
    RuinV RuinVert(RuinA a)
    {
        RuinV o=(RuinV)0;
        UNITY_SETUP_INSTANCE_ID(a);UNITY_TRANSFER_INSTANCE_ID(a,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws=Wind(TransformObjectToWorld(a.pos.xyz),a.pos.xyz,a.col.a);
        o.cs=TransformWorldToHClip(o.ws);
        float3 n=TransformObjectToWorldNormal(a.n);
        float3 r=normalize(TransformObjectToWorldDir(a.pos.xyz-_Center.xyz)+.0001);
        n=normalize(lerp(n,r,_Round));
        n=normalize(lerp(n,float3(0,1,0),_UpBias));
        o.n=n;
        o.t=half4(TransformObjectToWorldDir(a.t.xyz),a.t.w*GetOddNegativeScale());
        o.uv=TRANSFORM_TEX(a.uv,_BaseMap);
        o.col=a.col;o.os=a.pos.xyz;
        OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
        return o;
    }
    void RuinClip(float2 uv,float3 ws)
    {
        #ifdef _ALPHATEST_ON
        half a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).a;
        // 远处叶片会被缩小贴图吃掉，按距离放宽阈值保住树冠密度
        half far=saturate(distance(ws,_WorldSpaceCameraPos)/70);
        clip(a-_Cutoff*lerp(1,.45,far));
        #endif
    }
    ENDHLSL
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Cull [_Cull]
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex RuinVert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            half4 frag(RuinV i,bool front:SV_IsFrontFace):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                RuinClip(i.uv,i.ws);
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                half3 a=RuinGrade(c.rgb,_BaseColor.rgb,_Desat,_Contrast);
                a=lerp(a,lerp(_RootColor.rgb,_BaseColor.rgb*(.75+.5*i.col.r),smoothstep(0,.75,i.col.a)),_Blade);
                float3 root=float3(UNITY_MATRIX_M._m03,UNITY_MATRIX_M._m13,UNITY_MATRIX_M._m23);
                half v1=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,i.ws.xz*.031+i.ws.y*.02).r;
                half v2=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,root.xz*.0137+.3).a;
                a*=lerp(half3(1,1,1),lerp(half3(.62,.74,.62),half3(1.35,1.22,.82),saturate(v1*.6+v2*.5)),_Vary);
                half3 n=normalize(i.n);
                if(!front)n=normalize(lerp(-n,n,.65+.35*_UpBias));
                SurfaceData s=(SurfaceData)0;
                s.albedo=a;s.alpha=1;s.occlusion=lerp(1,lerp(.35,1,i.col.a),_Blade);
                s.smoothness=.16;
                InputData d=RuinInput(i,n);
                half4 o=UniversalFragmentPBR(d,s);
                Light m=GetMainLight(d.shadowCoord,i.ws,d.shadowMask);
                half back=pow(saturate(dot(-d.viewDirectionWS,m.direction)),3);
                half wrap=saturate(dot(-n,m.direction)*.5+.5);
                half3 tr=a*_TransColor.rgb*m.color*(m.shadowAttenuation*m.distanceAttenuation)*(back*2.4+wrap*.55)*_Trans;
                o.rgb+=tr*lerp(1,i.col.a,_Blade);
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection,_LightPosition;
            struct SV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;float3 ws:TEXCOORD1;};
            SV vs(RuinA a)
            {
                SV o;UNITY_SETUP_INSTANCE_ID(a);
                float3 w=Wind(TransformObjectToWorld(a.pos.xyz),a.pos.xyz,a.col.a),n=TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-w);
                #else
                float3 l=_LightDirection;
                #endif
                o.cs=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,l,l)));
                o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.ws=w;return o;
            }
            half4 fs(SV i):SV_Target
            {
                #ifdef _ALPHATEST_ON
                clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-_Cutoff*.75);
                #endif
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return 0;
            }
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            struct SV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;float3 ws:TEXCOORD1;};
            SV vs(RuinA a){SV o;UNITY_SETUP_INSTANCE_ID(a);o.ws=Wind(TransformObjectToWorld(a.pos.xyz),a.pos.xyz,a.col.a);o.cs=TransformWorldToHClip(o.ws);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);return o;}
            half fs(SV i):SV_Target
            {
                RuinClip(i.uv,i.ws);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return i.cs.z;
            }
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            struct SV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;half3 n:TEXCOORD1;float3 ws:TEXCOORD2;};
            SV vs(RuinA a){SV o;UNITY_SETUP_INSTANCE_ID(a);o.ws=Wind(TransformObjectToWorld(a.pos.xyz),a.pos.xyz,a.col.a);o.cs=TransformWorldToHClip(o.ws);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.n=normalize(lerp(TransformObjectToWorldNormal(a.n),float3(0,1,0),.5));return o;}
            half4 fs(SV i):SV_Target
            {
                RuinClip(i.uv,i.ws);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return half4(NormalizeNormalPerPixel(i.n),0);
            }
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
            struct MV{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;};
            MV vs(MA a){MV o;o.cs=UnityMetaVertexPosition(a.pos.xyz,a.uv1,a.uv2);o.uv=TRANSFORM_TEX(a.uv0,_BaseMap);return o;}
            half4 fs(MV i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                UnityMetaInput m=(UnityMetaInput)0;
                m.Albedo=RuinGrade(c.rgb,_BaseColor.rgb,_Desat,_Contrast);
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
