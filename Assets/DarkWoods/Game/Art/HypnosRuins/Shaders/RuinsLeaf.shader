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
        _MatteBlade("丛生草叶的天空遮蔽",Range(0,1))=0
        _Pendant("沿墙下垂",Range(0,1))=0
        _Blade("草叶渐变（用顶点色）",Range(0,1))=0
        _RootColor("草根颜色",Color)=(.03,.04,.015,1)
        [Toggle(_PORT_SPROUT)]_Sprout("实形叶脉",Float)=0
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
    half _Cutoff,_Desat,_Contrast,_Trans,_Round,_UpBias,_Vary,_Blade,_MatteBlade,_Pendant;
    float _Sway,_SwayFrom,_SwayRange;
    float _Cull,_AlphaTest,_Sprout;
    CBUFFER_END
    struct RuinA{float4 pos:POSITION;float3 n:NORMAL;float4 t:TANGENT;float2 uv:TEXCOORD0;half4 col:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
    float3 Wind(float3 w,float3 os,half tip)
    {
        float3 root=float3(UNITY_MATRIX_M._m03,UNITY_MATRIX_M._m13,UNITY_MATRIX_M._m23);
        float h=lerp(saturate((w.y-root.y-_SwayFrom)/max(_SwayRange,.01)),tip,_Blade);
        // 垂藤的生长点固定在墙头或伸缩缝，只有下垂的叶梢随风摆动。
        h=lerp(h,saturate(1-os.y*.288),_Pendant);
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
    half RuinCoverage(float2 uv,float3 ws)
    {
        #ifdef _ALPHATEST_ON
        half a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).a;
        // 同一条等值线用于主画面、法线和深度。仅在多重采样生效时交给硬件做像素内覆盖。
        half far=smoothstep(10,87,distance(ws,_WorldSpaceCameraPos));
        half threshold=_Cutoff*lerp(1,.712,far);
        half cover=saturate((a-threshold)/max(fwidth(a),.019h)+.5h);
        return _AlphaToMaskAvailable>.5 ? cover : step(.5h,cover);
        #else
        return 1;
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
            AlphaToMask On
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex RuinVert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ _ALPHATEST_ON _PORT_SPROUT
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
                // MSAA 在极细三角形的像素中心可能外插出负的顶点遮蔽，随后被间接光补偿放大。
                i.col=saturate(i.col);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                half cover=RuinCoverage(i.uv,i.ws);
                clip(cover-.001h);
                half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                half3 a=RuinGrade(c.rgb,_BaseColor.rgb,_Desat,_Contrast);
                a=lerp(a,lerp(_RootColor.rgb,_BaseColor.rgb*(.75+.5*i.col.r),smoothstep(0,.75,i.col.a)),_Blade);
                float3 root=float3(UNITY_MATRIX_M._m03,UNITY_MATRIX_M._m13,UNITY_MATRIX_M._m23);
                half v1=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,i.ws.xz*.031+i.ws.y*.02).r;
                half v2=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,root.xz*.0137+.3).a;
                a*=lerp(half3(1,1,1),lerp(half3(.62,.74,.62),half3(1.35,1.22,.82),saturate(v1*.6+v2*.5)),_Vary);
                half3 n=normalize(i.n);
                // 薄片双面共享树冠朝上的趋势，背面法线只翻转朝向相机的部分。
                half3 eye=GetWorldSpaceNormalizeViewDir(i.ws);
                half grass=saturate(max(_Blade,_UpBias));
                half backSide=saturate(-dot(n,eye)*3);
                n=normalize(lerp(n,n-1.65h*dot(n,eye)*eye,backSide*(1-grass*.85h))+.124h*half3(0,1,0));
                half3 tangent=i.t.xyz-n*dot(n,i.t.xyz);
                tangent*=rsqrt(max(dot(tangent,tangent),.0001h));
                half3 bitangent=cross(n,tangent)*i.t.w;
                #if defined(_PORT_SPROUT)
                    // 新叶片由实形几何勾边。线性 RG 记录叶脉法线，B 为实测粗糙度，A 为叶肉明度。
                    half2 relief=(c.rg-.5h)*.906h;
                    half cuticle=clamp(1.-c.b+.072*(v1-.46),.135,.482);
                    a*=clamp(.387+1.19*c.a,.59,1.32);
                #else
                    // 既有树冠、藤、蕨与帆布保留各自纹理，逆光时也能见到受光起伏。
                    half2 relief=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BaseMap,i.uv)).xy*.29;
                    half cuticle=clamp(.146+.117*v1+.087*Lum(c.rgb)+.102*dot(relief,relief),.106,.373);
                #endif
                n=normalize(n+relief.x*tangent+relief.y*bitangent);
                SurfaceData s=(SurfaceData)0;
                s.albedo=a;s.alpha=1;s.occlusion=lerp(1,lerp(.35,1,i.col.a),_Blade);
                s.smoothness=clamp(cuticle*.876h,.088h,.343h);
                s.specular=half3(.021,.023,.013);
                InputData d=RuinInput(i,n);
                // 从天顶半球估计薄叶背面的环境散射。APV 仍控制树冠深处的亮度。
                half3 crown=max(0,SampleSH(half3(0,1,0)));
                half transmission=saturate(_Trans)*(1-.79h*_Blade);
                half openness=saturate(.16h+1.58h*Lum(d.bakedGI)+.09h*n.y);
                half3 leafTint=lerp(half3(.76h,.859h,.637h),_TransColor.rgb,.38h);
                half3 diffuseSky=crown*leafTint*(.147h+.389h*openness);
                d.bakedGI+=transmission*max(0,diffuseSky-d.bakedGI*.48h);
                // 草丛内部看不到完整天空，应当限制掠射方向的间接镜面光。
                // 同时按原遮蔽率补回漫反射，防止背光草根沉黑。
                UNITY_BRANCH if(_MatteBlade>.001)
                {
                    half ao=GetScreenSpaceAmbientOcclusion(d.normalizedScreenSpaceUV).indirectAmbientOcclusion;
                    half raw=min(ao,s.occlusion);
                    half blade=saturate(i.col.a);
                    half catchSky=(.038h+.095h*blade+.091h*openness)*(.74h+.26h*saturate(dot(n,eye)));
                    s.smoothness=lerp(s.smoothness,.095h+.039h*blade,_MatteBlade);
                    s.occlusion*=lerp(1,catchSky,_MatteBlade);
                    d.bakedGI*=raw/max(min(ao,s.occlusion),.007h);
                }
                half4 o=UniversalFragmentPBR(d,s);
                Light m=GetMainLight(d.shadowCoord,i.ws,d.shadowMask);
                half back=pow(saturate(dot(-d.viewDirectionWS,m.direction)),3);
                half wrap=saturate(dot(-n,m.direction)*.5+.5);
                half catchLight=(back*1.62h+wrap*.396h)*m.shadowAttenuation*m.distanceAttenuation;
                half3 thin=a*leafTint;
                half3 tr=thin*m.color*catchLight*_Trans;
                half3 scattered=min(crown,half3(.59,.64,.58))*sqrt(saturate(a))*leafTint*(.121h+.113h*wrap)*transmission;
                o.rgb+=(tr+scattered)*lerp(1,i.col.a,_Blade);
                half4 air=RuinHaze(i.ws,.921);
                return half4(lerp(air.rgb,o.rgb,air.a),cover);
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
                o.cs=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,normalize(lerp(l,n*sign(dot(n,l)),.63)),l)));
                o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.ws=w;return o;
            }
            half4 fs(SV i):SV_Target
            {
                #ifdef _ALPHATEST_ON
                half a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a;
                clip(a-_Cutoff*.88h);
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
            AlphaToMask On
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
            half4 fs(SV i):SV_Target
            {
                half cover=RuinCoverage(i.uv,i.ws);
                clip(cover-.001h);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return half4(i.cs.zzz,cover);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            AlphaToMask On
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
                half cover=RuinCoverage(i.uv,i.ws);
                clip(cover-.001h);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.cs);
                #endif
                return half4(NormalizeNormalPerPixel(i.n),cover);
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
