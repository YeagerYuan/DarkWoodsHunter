#ifndef SVALBARD_SHALE_INCLUDED
#define SVALBARD_SHALE_INCLUDED
TEXTURE2D(_Cleft);
TEXTURE2D(_Slate);
TEXTURE2D(_Cycle);

CBUFFER_START(UnityPerMaterial)
    float4 _Pigment;
    float _Cut, _Stratum;
CBUFFER_END

// 三种本地形体分别在 RGB 三个通道里，每层 256×128，64 层。
float2 CutUV(float2 xy,float layer)
{
    float y=floor(layer*.125);
    return (float2(256.*(layer-8.*y),128.*y)+xy)*float2(1./2048.,1./1024.);
}
half Cavity(float3 local,half3 normal)
{
    float3 q=local+TransformWorldToObjectDir(normal)*.047+float3(4.5,.25,1.125);
    q*=256./9.;
    float z=clamp(q.z-.5,0.,62.999);
    float2 xy=clamp(q.xy,.5,float2(255.5,127.5));
    half3 a=SAMPLE_TEXTURE2D_LOD(_Cleft,sampler_LinearClamp,CutUV(xy,floor(z)),0).rgb;
    half3 b=SAMPLE_TEXTURE2D_LOD(_Cleft,sampler_LinearClamp,CutUV(xy,floor(z)+1.),0).rgb;
    half3 weights=saturate(1.-abs(half3(0.,1.,2.)-_Cut));
    half hollow=dot(lerp(a,b,frac(z)),weights);
    return smoothstep(.19,.741,hollow);
}
half4 SlateLayer(float3 p,half3 w)
{
    float2x2 strike=float2x2(.958,-.287,.287,.958);
    return SAMPLE_TEXTURE2D(_Slate,sampler_LinearRepeat,mul(strike,p.xy))*w.z+
           SAMPLE_TEXTURE2D(_Slate,sampler_LinearRepeat,mul(strike,p.zy))*w.x+
           SAMPLE_TEXTURE2D(_Slate,sampler_LinearRepeat,p.xz)*w.y;
}
half4 Fracture(VaultVaryings i):SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.n);
    float3 p=i.world;
    float h=i.local.y;
    half3 weights=n*n;
    weights=weights*weights;
    weights/=max(.0001,dot(weights,half3(1,1,1)));
    half shade=Cavity(i.local,n);
    half4 fracture=SlateLayer(p*.596,weights);
    half4 shards=SlateLayer(p*2.83+.166,weights);
    half4 snow=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,float2(p.x+p.z*.79,p.y)*.424);
    half striae=fracture.a*.76+shards.a*.376;
    half oxide=fracture.g*.582+shards.g*.305+snow.r*.147;
    half mica=fracture.b*.59+shards.b*.458;
    half deposit=.161*snow.g+.552*fracture.g+.323*shards.g+.18*fracture.r;
    half ice=smoothstep(.878,1.158,deposit+.271*saturate(n.y)-.236*shade)*(1.-.64*shade);
    half vein=step(1.5,_Stratum);
    half split=step(.5,_Stratum)*(1.-vein);
    half dust=smoothstep(.619,.91,striae*.45+shards.r*.34+snow.r*.22+fracture.r*.27+shade*.22);
    half3 dark=half3(.041,.05,.056);
    half3 stone=_Pigment.rgb*(.37+1.19*oxide);
    half bedding=smoothstep(.372,.83,fracture.g*.65+shards.r*.38+.29*shade+.264*striae);
    half3 layer=lerp(stone,dark*(.649+oxide+mica*.626),.47*bedding+.23*dust);
    half3 wet=lerp(layer,dark*(.814+oxide+mica*.65),(.616+.24*shade)*split);
    wet*=1.-.72*striae;
    half quartz=saturate(ice+.118*mica+striae*.175);
    wet=lerp(wet,half3(.235,.266,.286)*(.57+.734*oxide),quartz*.67);
    wet=lerp(wet,_Pigment.rgb*(1.+oxide),.75*vein);
    wet*=.337+.663*smoothstep(-.025,.45,h);
    SurfaceData s=(SurfaceData)0;
    s.alpha=1;
    s.albedo=wet*(1.-.683*shade);
    s.occlusion=saturate(1.-shade*.799-.276*striae);
    s.metallic=.019+.188*mica;
    s.smoothness=clamp(.187+.20*oxide+.285*mica+.16*ice+.09*shade-.182*striae,.092,.656);
    s.normalTS=half3(0,0,1);
    s.emission=vein*_Pigment.rgb*.126*step(.5,_Cut)+wet*(.067*step(.5,_Cut))*(1.-.67*shade);
    float relief=.0117*(fracture.r-.5)+.0051*(shards.r-.5)-.0063*striae;
    half3 face=VaultBump(n,p,relief,.363);
    return VaultLit(i,s,face);
}
#endif
