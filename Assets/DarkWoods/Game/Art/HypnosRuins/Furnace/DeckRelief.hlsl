// 装卸区的标线、碾压与滞水都用世界米制坐标。贴地的反射层也按同一水线裁切。
#ifndef HYPNOS_DECK_RELIEF
#define HYPNOS_DECK_RELIEF
half DockStripe(float d,float radius,float aa)
{
    float width=max(aa*.6,.0007);
    return (1-smoothstep(max(radius-width,0.),radius+width,abs(d)))*saturate(2*radius/width);
}
float PitchInterval(float m,float spacing)
{
    return (frac(m/spacing+.5)-.5)*spacing;
}

half Footprint(float2 p, float2 r)
{
    float2 q=p/r;
    return saturate(1-dot(q,q));
}

// 海关低点在西轮道与左侧挡墩之间。东沟接雨，留出通车的横向中槽。
// 厂内取自屋面开口的落水沿，主通道不铺连续的反光层。
half DeckWater(float2 q,half ctrl,half rain,half4 macro,half4 middle,half4 grit,half4 grain)
{
    float2 p=q;
    half flood;
    half drift=middle.g*.26+grit.r*.45+grain.a*.15+macro.a*.14;
    float2 distort=float2(middle.a-.5,middle.r-.5)*.93+float2(grit.g-.5,grit.a-.5)*.23;
    p+=distort;
    UNITY_BRANCH if(_Deck<1.5)
    {
        half poolA=Footprint(float2(p.x+6.2,p.y-.293*p.x-2.361),float2(4.81,1.182));
        half poolB=Footprint(float2(p.x+3.39,p.y+4.119+.245*p.x),float2(2.36,.676));
        half gutter=Footprint(float2(p.x-3.016,p.y+5.126),float2(.691,2.483));
        half gate=Footprint(float2(p.x-9.179,p.y-.17*p.x-7.843),float2(3.04,1.67));
        half control=saturate(ctrl*2.1);
        flood=max(control*.462,max(max(poolA,gate),max(poolB,gutter))*.516)+.178*control;
    }
    else if(_Deck<4.5)
    {
        half runnel=rain*.377;
        float2 at=_Deck<2.5?float2(-24.077,-1.445):(_Deck<3.5?float2(-46.046,.246):float2(-68.666,2.82));
        float2 d=p-at;
        half low=Footprint(float2(d.x,d.y+d.x*.282),float2(3.93,1.009));
        half arc=Footprint(float2(d.x-2.761,d.y-1.704-d.x*.063),float2(1.251,1.657));
        flood=max(.147*ctrl+runnel,max(low,arc)*.52+.141*rain);
    }
    else if(_Deck<5.5)
    {
        flood=0;
    }
    else if(_Deck<6.5)
    {
        half front=Footprint(float2(p.x-51.412,(p.y-100.761)+.22*(p.x-52)),float2(5.171,1.191));
        half rail=Footprint(float2(p.x-55.681,p.y-106.348),float2(3.14,.882));
        flood=max(.711*ctrl,.557*max(front,rail));
    }
    else
    {
        flood=.821*ctrl;
    }
    half f=flood+.56*drift+.154*grit.a+.103*middle.r+.079*grain.g;
    // 波缘有饱水过渡，远处一个像素覆盖多枚石子时逐渐收回细碎反光。
    half aa=min(.111h,.48h*fwidth(f));
    return smoothstep(.742-aa,.867+aa,f)*smoothstep(.083,.31,flood);
}

half WheelMark(float s,float t,float px,half ink)
{
    // 两侧胎肩为斜花纹，中央三条沟槽。以投影像素宽度限制远处细节。
    float span=abs(s);
    half belt=DockStripe(span,.153,px);
    float phase=t-.39*span;
    half slant=DockStripe(PitchInterval(phase,.117),.013,px);
    half rib=DockStripe(span-.086,.009,px)+DockStripe(span,.008,px);
    half tread=1-saturate(rib*.765+slant*.827);
    return belt*(.29+.71*tread)*ink;
}

// 光滑度补偿和少量高度起伏分别返回。泥沙、油迹和剥落的黄漆没有金属反射。
void DeckStamp(float2 q,half4 macro,half4 middle,half4 grit,half4 grain,half pool,
               inout half3 color,inout half3 tangentN,out half sheen)
{
    float2 pixel=max(fwidth(q),float2(.0005,.0005));
    float px=max(pixel.x,pixel.y);
    half flake=grit.a*.29+grain.r*.331+middle.g*.21+grain.b*.169;
    half paint=smoothstep(.311,.559,flake+.073*(grit.g-.5));
    half slurry=smoothstep(.35,.814,grit.b*.332+middle.a*.476+macro.g*.192);
    half scuff=smoothstep(.332,.635,.247*grit.r+.24*middle.r+.227*grit.g+.286*grain.a);
    float pit=(grit.g-.5)*.009+(grain.g-.5)*.004;
    float2 span;
    float2 origin;
    float dirt=0;
    half tread=0,white=0,yellow=0,oil=0,seal=0;
    float2 pad=float2(0,0);
    half3 ash=half3(.245,.234,.195);
    UNITY_BRANCH if(_Deck<1.5)
    {
        span=float2(4.7,3.384);
        origin=float2(.27,.6);
        float x=q.x-.148;
        float z=q.y;
        float path=x-.257*sin(.259*z+.33)+.376*smoothstep(3.46,12.72,z);
        float tire=abs(path)-1.101;
        half grime=lerp(.43,1,scuff)*(1-.451*smoothstep(10,15,abs(z)));
        tread=WheelMark(tire,z+(path<0?.094:0),pixel.x,grime);
        tread+=.5*WheelMark(tire+.197+.019*z,z+.043,pixel.x,slurry);
        half shoulder=DockStripe(tire,.214,pixel.x);
        dirt=.269*shoulder*grime;
        // 一组侧向轮印从东侧闸口右转驶入。内外轮同心，出弯接回纵向车道。
        float2 turn=float2(x-6.9,z+6.9);
        float arc=length(turn)-6.9;
        half curved=WheelMark(abs(arc)-1.085,z-x,px,.67*grime);
        tread=max(tread,curved*(1-smoothstep(6.2,7.1,x))*smoothstep(-7.18,-5.98,z));
        half across=WheelMark(abs(z)-1.085,x,pixel.y,.721*grime);
        tread=max(tread,across*smoothstep(6.345,7.08,x));
        float rail=2.76-.48*smoothstep(7.121,13.98,z);
        float edge=abs(x)-rail+pit;
        half opening=smoothstep(2.536,2.674,abs(z))*(1-smoothstep(13.55,14.02,z))*smoothstep(-14.69,-13.98,z);
        half interrupted=1-smoothstep(.967,1.014,abs(PitchInterval(z+.46,2.43)));
        yellow=DockStripe(edge,.069,pixel.x)*opening*lerp(.51,1,interrupted);
        white=DockStripe(abs(z)-2.54+pit,.058,pixel.y)*smoothstep(3.91,4.234,abs(x))*(1-smoothstep(13.71,14.8,abs(x)));
        // 停车检查线的磨损在轮轨上最强。两头有短回端，避开十字交会。
        half stop=DockStripe(z+4.79+pit,.136,pixel.y)*(1-smoothstep(2.33,2.35,abs(x)));
        half endMark=DockStripe(abs(x)-2.314+pit,.058,pixel.x)*DockStripe(z+5.07,.368,pixel.y);
        white=max(white,max(stop,endMark))*(1-shoulder*.702);
        half lane=DockStripe(abs(x)-2.45,.245,pixel.x)*DockStripe(z-7.197,1.986,pixel.y);
        yellow=max(yellow,lane*DockStripe(PitchInterval(z-x*.68,.647),.147,px))*.96;
        half drain=DockStripe(q.x-3.65,.252,pixel.x)*DockStripe(abs(z)-5.153,2.23,pixel.y);
        oil=max(.23*slurry,drain*.724);
    }
    else if(_Deck<4.5)
    {
        bool machine=_Deck>2.5 && _Deck<3.5;
        bool ashRoom=_Deck>3.5;
        span=machine?float2(3.022,2.534):ashRoom?float2(1.421,2.36):float2(3.155,3.245);
        origin=machine?float2(1.476,.35):float2(.91,.6);
        float x=q.x;
        float z=q.y;
        // 蒸汽间是耐热地坪和旧白维护带。起重机下只留下走料线与弧形刹车痕。
        if(machine)
        {
            float s=abs(z-3.119)-1.49;
            half rail=1-smoothstep(5.18,6.05,abs(x+48.75));
            yellow=DockStripe(s+pit,.063,pixel.y)*rail;
            yellow=max(yellow,DockStripe(s-.16+pit,.024,pixel.y)*rail*.652);
            half limits=DockStripe(abs(x+49)-2.28,.192,pixel.x)*DockStripe(abs(z-3.1)-1.32,.178,pixel.y);
            yellow=max(yellow,limits);
            half turn=abs(length(float2(x+46.27,z+3.724))-4.339)-.703;
            tread=WheelMark(turn,x+.41*z,px,scuff*.568)*smoothstep(-4.17,-.56,z);
            oil=Footprint(float2(x+48.49,z-3.189),float2(3.18,2.002));
            oil=max(oil,Footprint(float2(x+41.42,z+12.478),float2(3.61,2.67)));
        }
        else if(ashRoom)
        {
            oil=saturate(.52*slurry+.212*middle.a);
            seal=.086*grain.r;
        }
        else
        {
            half lane=1-smoothstep(6.27,7.044,abs(x+25.946));
            white=DockStripe(abs(z+.43)-2.14+pit,.049,pixel.y)*lane;
            tread=WheelMark(abs(z+.78+.129*sin(x*.94))-.97,x,pixel.y,slurry*.49)*lane;
            oil=max(Footprint(float2(x+20.643,z-7.23),float2(3.349,2.133)),Footprint(float2(x+30.2,z-6.51),float2(3,1.58)));
            oil=max(oil,Footprint(float2(x+23.977,z+5.91),float2(4.458,3.121)));
        }
        oil=saturate(oil*(.459+.91*slurry)+.289*slurry);
    }
    else if(_Deck<5.5)
    {
        span=float2(2.92,2.338);
        origin=float2(1.46,.2);
        float z=q.y-310.71;
        half run=DockStripe(q.x,3.12,pixel.x);
        seal=(DockStripe(abs(q.x)-3.285,.071,pixel.x)*DockStripe(z,.794,pixel.y)+DockStripe(z,.111,pixel.y)*run);
        white=.32*DockStripe(z+.19+pit,.042,pixel.y)*run;
        oil=Footprint(float2(q.x,z+.091),float2(4.763,2.583))*(.51+slurry*.584);
    }
    else if(_Deck<6.5)
    {
        span=float2(3.437,5.386);
        origin=float2(1.44,.2);
        float z=q.y-108.394;
        half rail=1-smoothstep(6.688,7.15,abs(q.x-52.172));
        yellow=DockStripe(abs(z)-1.714+pit,.069,pixel.y)*rail;
        oil=DockStripe(z,1.46,pixel.y)*rail*(.411+.687*slurry);
        float dx=abs(q.x-51.871+1.031*smoothstep(97,104,q.y))-.922;
        tread=WheelMark(dx,q.y,pixel.x,slurry*.87)*(1-smoothstep(105,107,q.y));
    }
    else
    {
        span=float2(3.583,3.956);
        origin=float2(1.17,.82);
        oil=.187*slurry;
    }
    float2 slab=(q+origin)/span;
    float2 g=(frac(slab+.5)-.5)*span+pit*.5;
    float2 ds=abs(g);
    half2 joint=1-smoothstep(.001,.009+pixel*.41,ds);
    joint*=saturate(.017/pixel);
    float2 lip=(1-smoothstep(0,.017+pixel*.4,abs(ds-.012)))*saturate(.013/pixel);
    half seam=max(joint.x,joint.y);
    half id=frac(52.982*frac(dot(floor(slab),float2(.0671,.0059))));
    half jointFade=_Deck<1.5||_Deck>5.5?.64:1;
    tangentN.xy+=sign(g)*lip*.177*jointFade*(1-pool);
    color*=1+.113*(id-.5)-.536*seam*jointFade-.39*seal;
    color*=1-.41*oil-dirt;
    color=lerp(color,half3(.531,.336,.096)*(.851+.237*grain.g),saturate(yellow*paint*.88));
    color=lerp(color,half3(.498,.485,.397)*(.88+.239*grain.a),saturate(white*paint*.834));
    color*=1-.57*saturate(tread);
    sheen=(.142*oil+.108*tread+.09*seal-.047*seam+.04*slurry);
}
#endif
