// 登船闸。内芯、解理夹层、抛光断面三层共用同一组切面 UV。
// 外层沿法线折射不透明的内芯。斜看时反射环境，薄尖与崩口散射更多背景天光。
Shader "DarkWoods/HypnosRuins/Fracture"
{
    Properties
    {
        [NoScaleOffset]_Cloud("矿脉杂质",2D)="gray"{}
        [NoScaleOffset]_Chip("微法线和粗糙度",2D)="gray"{}
        _Glow("内透强度",Range(0,4))=1
        _Crystal("根、内芯、夹层、断面、崩口",Float)=0
        [HideInInspector]_Src("源",Float)=1
        [HideInInspector]_Dst("目标",Float)=0
        [HideInInspector]_Write("深度",Float)=1
        [HideInInspector]_Cull("背面",Float)=2
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        HLSLINCLUDE
        #include "../Shaders/RuinsCore.hlsl"
        TEXTURE2D(_Cloud);TEXTURE2D(_Chip);
        CBUFFER_START(UnityPerMaterial)
        float _Crystal,_Glow,_Src,_Dst,_Write,_Cull;
        CBUFFER_END
        struct App { float4 pos:POSITION; half3 norm:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Var { float4 cs:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; half3 n:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
        Var vert(App a)
        {
            Var i=(Var)0;
            UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(i);
            i.ws=TransformObjectToWorld(a.pos.xyz);
            i.cs=TransformWorldToHClip(i.ws);
            i.n=TransformObjectToWorldNormal(a.norm);
            i.uv=a.uv;
            return i;
        }
        ENDHLSL
        Pass
        {
            Name "Crystal"
            Tags{"LightMode"="UniversalForwardOnly"}
            Blend [_Src] [_Dst]
            ZWrite [_Write] Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            half4 frag(Var i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                float2 uv=GetNormalizedScreenSpaceUV(i.cs);
                float2 plane=float2(i.ws.x*.382+i.ws.z,i.ws.y+.112*i.ws.x);
                float2 veinUV=float2(i.uv.x*.379+i.uv.y*.102,i.uv.y*.726);
                half4 vapor=SAMPLE_TEXTURE2D(_Cloud,sampler_LinearRepeat,plane*.314);
                half4 streak=SAMPLE_TEXTURE2D(_Cloud,sampler_LinearRepeat,veinUV+vapor.rg*.042);
                float2 angular=float2(i.ws.z-.29*i.ws.x,i.ws.y-.73*i.ws.x);
                half4 grain=SAMPLE_TEXTURE2D(_Chip,sampler_LinearRepeat,angular*1.23);
                half4 bed=SAMPLE_TEXTURE2D(_Cloud,sampler_LinearRepeat,angular*float2(.24,.137)+.39);
                // 杂质分开冻结在不同深度的晶面里，观察方向改变时，夹层产生视差。
                float2 ray=mul((float3x3)UNITY_MATRIX_V,normalize(i.n)).xy;
                float2 flawUV=float2(-.563*plane.x+.826*plane.y,.826*plane.x+.563*plane.y);
                half4 flaw=SAMPLE_TEXTURE2D(_Cloud,sampler_LinearRepeat,flawUV*float2(.292,.116)+.287+ray*.039);
                half ice=smoothstep(.41,.733,bed.g*.58+flaw.b*.42);
                half fault=smoothstep(.517,.876,flaw.a)*smoothstep(.262,.67,streak.b);
                half blueIce=smoothstep(.436,.726,bed.b*.522+flaw.r*.478);
                half growth=saturate(i.uv.y);
                half up=smoothstep(.05,.98,growth);
                half bottom=smoothstep(-.02,.46,i.ws.y);
                half3 n=normalize(i.n+(grain.xzy-half3(.5,.5,.5))*half3(.053,.011,.049));
                half3 r=reflect(-view,n);
                half side=1-saturate(dot(view,n));
                half rim=side*side*(.68+.32*side);
                half band=smoothstep(.36,.698,.45*streak.g+.35*vapor.b+.20*grain.a);
                half lightpath=lerp(.45,1,saturate(.48+.32*n.y+.31*n.z+.14*n.x+.12*vapor.r));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half face=saturate(dot(n,sun.direction));
                half scatter=saturate(dot(view,-sun.direction));
                half3 bounce=SampleSH(n)*.52+sun.color*face*sun.shadowAttenuation*.47;
                half rough=clamp(.138+grain.b*.147+.11*streak.a,.16,.394);
                half3 env=GlossyEnvironmentReflection(r,i.ws,rough,1,uv);
                env=env/(1+.176*env);
                half3 blue=lerp(half3(.008,.031,.063),half3(.041,.171,.31),up);
                half plume=smoothstep(.396,.714,.43*vapor.b+.4*streak.g+.17*streak.r);
                half core=(.119+.326*plume+.832*ice+.344*blueIce)*(.86+.235*streak.a);
                half vein=saturate(.65*streak.a+.35*vapor.a);
                half slant=saturate(.42+.43*n.z-.24*n.x+.37*n.y);
                half taper=smoothstep(.37,.91,growth);
                half depth=growth+.126*(bed.r-.5)+.123*(vapor.r-.5);
                half chamber=smoothstep(.078,.329,depth)*(1-smoothstep(.66,.959,depth));
                half3 col=0;half alpha=1;
                UNITY_BRANCH if(_Crystal<1.5)
                {
                    half root=1-step(.5,_Crystal);
                    half3 deep=lerp(blue,half3(.009,.023,.045),root*.791);
                    col=deep*(bounce+.22)*(.72+.35*vapor.r);
                    // 最明亮的是内部蓝带，根部贴地封暗，留出清楚的大切面。
                    half fire=.014+chamber*(.312+.762*band+.605*vein+1.246*fault)+.051*taper;
                    col*=lerp(.188,.55,slant);
                    half3 heart=lerp(half3(.003,.127,.576),half3(.083,.799,1.45),ice*.835+blueIce*.165);
                    col+=_Glow*heart*fire*core*(.57+slant)*lerp(1,.041,root);
                    col+=lerp(half3(.006,.023,.052),half3(.028,.168,.191),ice)*(.132+.737*blueIce)*chamber;
                    col=lerp(col,half3(.032,.041,.049)*(.76+.51*bed.g)*(bounce+.38),root*.734);
                    col+=env*(.016+rim*.096)*half3(.32,.45,.66);
                    col*=lerp(.28,1,bottom);
                }
                else if(_Crystal<2.5)
                {
                    alpha=.116+.31*band+.084*rim;
                    col=_Glow*half3(.059,.62,1.13)*(.162+.72*streak.a+.16*up+.86*fault);
                }
                else
                {
                    half lip=step(3.5,_Crystal);
                    // 在视空间里按斜率偏折。剖面越薄，透过的背景和上部天光越多。
                    float3 eyePath=_WorldSpaceCameraPos-i.ws;
                    float2 offset=ray*float2(-.103,.125)/max(length(eyePath),2.2);
                    half3 through=SampleSceneColor(saturate(uv+offset));
                    half3 glass=lerp(half3(.038,.175,.318),half3(.19,.456,.649),up);
                    half3 tint=min(through,half3(.94,1.326,1.754))*glass;
                    half3 edge=half3(.061,.308,.394)*(.36+.79*lightpath);
                    half fres=.034+.271*rim+.122*lip;
                    half lobe=pow(saturate(dot(r,sun.direction)),218)*sun.shadowAttenuation;
                    half shaft=saturate(dot(n,normalize(half3(.08,.55,.734))));
                    half cut=lerp(.226,.876,slant)*(.52+.412*ice+.226*blueIce);
                    half polish=.415+.354*band+.231*face;
                    col=tint*(.498+.577*cut)+blue*(.062+bounce*.264)*cut;
                    col+=env*half3(.593,.762,.831)*fres*polish;
                    half3 inner=lerp(half3(.003,.045,.206),half3(.018,.227,.384),ice);
                    col+=_Glow*inner*(cut*(.17+.35*up)+(.19+.86*plume)*chamber)*(.38+scatter*.47);
                    col+=edge*(lip*(.053+.437*band+.167*face)+(.073*vein+.247*fault)*chamber);
                    col+=(.126+.284*shaft*shaft)*taper*half3(.067,.281,.437)*(slant+.32);
                    col+=sun.color*(.119*lobe);
                    col*=lerp(.239,1,bottom);
                    alpha=saturate(.88+.113*rim+.065*lip-.098*taper-.307*chamber*(.253+.747*ice));
                }
                return half4(RuinAir(col,i.ws),alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            float3 _LightDirection,_LightPosition;
            Var shadow(App a)
            {
                Var v=vert(a);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-v.ws);
                #else
                float3 l=_LightDirection;
                #endif
                v.cs=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(v.ws,v.n,l)));
                return v;
            }
            half4 depth(Var v):SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depth
            #pragma multi_compile_instancing
            float depth(Var v):SV_Target{return v.cs.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 normals(Var v):SV_Target
            {
                float3 normal=NormalizeNormalPerPixel(v.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(normal)*.5+.5)),0);
                #else
                return half4(normal,0);
                #endif
            }
            ENDHLSL
        }
    }
}
