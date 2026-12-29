Shader "DarkWoods/HypnosRuins/DockSignal"
{
    Properties
    {
        [MainColor]_BaseColor("玻璃底色",Color)=(.03,.03,.03,1)
        [HDR]_Glow("原信号色",Color)=(.04,.41,1.1,1)
        [NoScaleOffset]_NoiseMap("积灰和盐花",2D)="gray"{}
        _Type("光学结构 · 凸透镜／灯芯／竖向／横向",Range(0,3))=0
    }
    HLSLINCLUDE
    #pragma target 3.5
    #include "../Shaders/RuinsCore.hlsl"
    TEXTURE2D(_NoiseMap);
    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor,_Glow;
        half _Type;
    CBUFFER_END
    struct Part
    {
        float4 pos : POSITION;
        float3 n : NORMAL;
        float2 uv : TEXCOORD0;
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
            RuinV DockVert(Part a)
            {
                RuinV o=(RuinV)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.os=a.pos.xyz;o.ws=TransformObjectToWorld(o.os);
                o.cs=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(a.n);
                OUTPUT_SH4(o.ws,o.n,GetWorldSpaceNormalizeViewDir(o.ws),o.sh,o.probeOcclusion);
                return o;
            }
            // 让玻璃上的压纹缩至像素以下时接近平均亮度，保留远距离红蓝辨识。
            half ridges(float a)
            {
                return cos(a*6.2831853)*saturate(1.-fwidth(a)*1.8);
            }
            half4 DockFrag(RuinV i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Fade(i.cs);
                half3 ng=normalize(i.n),on=TransformWorldToObjectNormal(ng);
                half3 ov=TransformWorldToObjectDir(GetWorldSpaceNormalizeViewDir(i.ws));
                half3 tint=max(_Glow.rgb,0);
                half strength=1,edge=0,gleam=0;
                float2 q;
                half3 n=ng;
                if(_Type<1.5)
                {
                    // 顺着原投射用圆柱的局部 Y 轴塑形。外圈透镜、乳白内芯分开处理。
                    q=i.os.xz*2;
                    float rad=length(q);
                    float2 tunnel=q-ov.xz*.057;
                    float wide=length(tunnel);
                    half ripple=ridges(rad*13.);
                    half focus=ridges(wide*5.+.17);
                    half inner=step(.5,_Type);
                    half lens=lerp(.97-.59*rad*rad,.91-.34*rad*rad,inner);
                    half bands=.98+ripple*.16+focus*.195;
                    half zone=smoothstep(.68,.80,rad)*(1.-smoothstep(.82,.93,rad));
                    half led=ridges(tunnel.x*15.)*ridges(tunnel.y*15.);
                    edge=max(smoothstep(.88,.995,rad),1-abs(on.y));
                    half panel=1.-.11*smoothstep(.72,.93,abs(ridges(q.x*6.5)))*smoothstep(.6,.98,rad);
                    half bulb=.93+.25*focus+.31*(1.-rad)+.15*led-.52*smoothstep(.55,.99,rad);
                    strength=lerp((lens*bands+.39*zone+.12*led)*panel,bulb,inner);
                    strength=lerp(strength,1,saturate(fwidth(rad)*14.));
                    half rim=(.83+.26*ripple)*smoothstep(.77,.855,rad)*(1.-smoothstep(.853,.915,rad));
                    half hotspot=1.-smoothstep(.08,.39,length((q-ov.xz*.11-half2(.23,-.43))*half2(.82,1.86)));
                    gleam=rim+.73*hotspot;
                    half3 bulge=half3(q.x,0,q.y)*(.28+.10*ripple)*abs(on.y);
                    n=normalize(ng+TransformObjectToWorldNormal(bulge,false));
                }
                else
                {
                    // 门栓灯罩内部分段，端部设压边，背面和侧面保留弱透光。
                    q=(_Type>2.5?i.os.yx:i.os.xy)*2;
                    half face=abs(on.z);
                    half along=ridges(q.y*25);
                    half flutes=ridges(q.x*6.);
                    float band=abs(frac(q.y*5.+.5)-.5);
                    half divider=smoothstep(.465,.495,band)*saturate(1.-fwidth(q.y)*70.);
                    half bevel=smoothstep(.64,.99,abs(q.x));
                    strength=1.13-.28*q.x*q.x+.13*flutes+.105*along-.38*divider;
                    edge=max(1.-face,max(smoothstep(.987,1.,abs(q.y)),bevel));
                    gleam=bevel*.45;
                    half slope=(.22*q.x+.075*flutes)*face;
                    half3 dyn=_Type>2.5?half3(0,slope,0):half3(slope,0,0);
                    n=normalize(ng+TransformObjectToWorldNormal(dyn,false));
                    q.y*=16.;
                }
                half4 dirt=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,q*.57);
                half salt=smoothstep(.74,.92,dirt.r*.36+dirt.a*.45+edge*.25);
                half3 base=max(.01,_BaseColor.rgb);
                SurfaceData s=(SurfaceData)0;
                s.albedo=base*.19+.023+gleam*.14+salt*.08;
                s.alpha=1;s.metallic=edge*.26;s.smoothness=.85-.29*edge-.32*salt;
                // 射击靶芯、色环和闸门灯条的亮度各自标定。窄而亮的芯透过有污垢的厚玻璃。
                half3 lightOut;
                if(_Type<.5)
                {
                    half r=length(q);
                    half band=1-smoothstep(.058,.149,abs(r-.692));
                    half rim=1-smoothstep(.025,.053,abs(r-.842));
                    half fresnel=lerp(.53,1,saturate(dot(ng,GetWorldSpaceNormalizeViewDir(i.ws))));
                    // 老式信号透镜的同心棱圈和纵向散射棱；压低正面大色块的亮度。
                    half ribs=ridges(q.x*22.74+q.y*.091);
                    half facets=ridges(r*17.12+.127);
                    half window=saturate(.858+.296*ribs+.154*facets-.213*dirt.r);
                    half3 transmission=lerp(tint*.042,tint*.441,band);
                    lightOut=transmission*clamp(strength,.19,1.13)*fresnel*window+rim*tint*.035;
                    gleam+=.212*band*max(0,ribs)*saturate(dot(ng,GetWorldSpaceNormalizeViewDir(i.ws)));
                    s.albedo=lerp(half3(.008,.009,.009),tint*.057,band*.64+.36)+salt*.039;
                    s.smoothness=clamp(.619-.3*salt+.16*band-.21*edge,.23,.714);
                }
                else if(_Type<1.5)
                {
                    half center=1-smoothstep(.031,.607,length(q));
                    half prism=.817+.175*ridges(q.x*9.2)+.119*ridges(length(q)*6.1);
                    lightOut=lerp(tint*.16,tint*2.516,center)*clamp(strength,.281,1.35)*prism;
                    s.smoothness=.661-.23*salt;
                }
                else
                {
                    half width=max(.01h,fwidth(q.x));
                    half filament=1-smoothstep(.087,.468+width*.369,abs(q.x));
                    half central=filament*saturate(1.48h/width);
                    half balance=saturate((_Glow.r-_Glow.b)*2.);
                    half3 glass=lerp(half3(.046,.493,2.29),half3(2.514,.041,.016),balance);
                    half3 core=lerp(half3(.51,1.48,3.41),half3(2.97,.29,.102),balance);
                    lightOut=(glass+central*core)*max(.217,strength);
                    s.smoothness=clamp(.59-.25*salt-.132*edge,.24,.622);
                }
                s.emission=lightOut*(1.-edge*.89)*(1.-salt*.66)+gleam*.097;
                s.occlusion=1.-.25*edge;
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
