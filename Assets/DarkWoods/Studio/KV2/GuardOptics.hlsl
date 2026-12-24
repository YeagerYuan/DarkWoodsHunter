#ifndef DARKWOODS_KV2_FIELD
#define DARKWOODS_KV2_FIELD

// Angular coordinates for the 55 degree foreground camera.
// n = signed device coordinates with +y up; p is in half-viewport heights.
float4 _GuardSource; // point on the wrist in the foreground eye frame, energy
float4 _GuardPhase;  // seconds since press, deployment, cell density, tan(fov/2)

struct ShieldCoord
{
    float2 p, tile, id;
    float zone, gap, random, presence;
};

float2 shieldDirection(float2 v)
{
    return dot(v,v)>1.e-9 ? normalize(v) : float2(0.,0.);
}

float shieldRand(float2 p)
{
    float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
}

// Stereographic atlas shared by the cell centres and the wrist attachment.
float2 shieldAtlas(float2 v)
{
    v*=2./(1.+sqrt(1.+.49*dot(v,v)));
    return float2(v.x+.055*v.y,v.y-.055*v.x)*_GuardPhase.z;
}

ShieldCoord shieldCoord(float2 n,float aspect)
{
    ShieldCoord s;
    float2 ratio=float2(aspect,1.);
    s.p=n*ratio;
    float2 origin=_GuardSource.xy/max(.05,_GuardSource.z*_GuardPhase.w);
    float2 drift=.145*float2(.45,.60)-.051*origin;
    float2 v=shieldAtlas(s.p+drift);
    float2 unit=float2(1.,1.73205081);
    float2 a=round(v/unit)*unit, b=(round(v/unit-.5)+.5)*unit;
    float2 u=v-a,w=v-b;
    s.id=dot(u,u)<dot(w,w)?a:b;
    s.tile=v-s.id;
    float2 h=abs(s.tile);
    s.gap=.5-max(h.x,dot(h,float2(.5,.8660254)));
    s.random=shieldRand(s.id+39.921);

    // An entire hexagon changes state together. Offset the start of each
    // neighbour slightly to avoid a continuous sweep at any point in the clip.
    float2 emitter=shieldAtlas(origin+drift);
    float last=length(shieldAtlas(ratio+abs(drift)))+length(emitter)+1.65;
    float order=length(s.id-emitter)+.83*(s.random-.5);
    s.presence=smoothstep(-.37,.56,last*_GuardPhase.y-order);
    float2 edge=smoothstep(.11,.99,abs(n));
    s.zone=1.-(1.-edge.x)*(1.-edge.y);
    return s;
}

float guardCoverage(ShieldCoord s)
{
    return smoothstep(.077,.249,_GuardSource.w)*s.presence;
}

#endif
