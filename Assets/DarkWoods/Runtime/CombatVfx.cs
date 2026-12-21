using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace DarkWoods
{
    public static class CombatVfx
    {
        static Material beam, field, mote;static MaterialPropertyBlock properties;
        static Material Make(string name,float surface,float soft){
            var m=new Material(Resources.Load<Shader>("DarkWoodsVFX/Signal")){name=name};
            m.SetFloat("_Surface",surface);m.SetFloat("_Soft",soft);return m;
        }
        public static Material Beam=>beam?beam:beam=Make("极性光束",0,0);
        static Material Field=>field?field:field=Make("折射力场",1,0);
        static Material Mote=>mote?mote:mote=Make("辉光粒子",0,1);
        public static void Emission(Renderer renderer,Color tint,float strength,bool surface=false){
            if(!renderer)return;
            var mat=surface?Field:Beam;if(renderer.sharedMaterial!=mat)renderer.sharedMaterial=mat;
            var block=properties??=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
            var hdr=tint*strength;hdr.a=surface?.64f:1;block.SetColor("_Tint",hdr);renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        public static Light Lamp(Transform parent,Color color,float range,float energy){
            var g=new GameObject("极性辉光");g.transform.SetParent(parent,false);
            var light=g.AddComponent<Light>();light.type=LightType.Point;light.range=range;light.color=color;light.intensity=energy;light.shadows=LightShadows.None;return light;
        }
        static ParticleSystem Particles(Transform parent,string name,Color color,float lifetime,float speed,float size,bool loop,float rate,float radius){
            var g=new GameObject(name);g.transform.SetParent(parent,false);
            var ps=g.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=loop;main.playOnAwake=false;main.duration=loop?2:.12f;
            main.startLifetime=new ParticleSystem.MinMaxCurve(lifetime*.6f,lifetime);
            main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.4f,speed);main.startSize=new ParticleSystem.MinMaxCurve(size*.45f,size);
            main.startColor=color;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=64;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=radius;
            var em=ps.emission;em.rateOverTime=loop?rate:0;
            var fade=ps.colorOverLifetime;fade.enabled=true;var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.85f,0),new GradientAlphaKey(0,1)});fade.color=grad;
            var renderer=g.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=Mote;renderer.shadowCastingMode=ShadowCastingMode.Off;
            if(loop)ps.Play();return ps;
        }
        public static void Burst(Vector3 point,Color tint,int count=12,float size=.095f){
            var p=Particles(null,"命中火花",tint,.32f,3,size,false,0,.025f);p.transform.position=point;p.Play();p.Emit(count);Object.Destroy(p.gameObject,.55f);
        }
        public static void Shot(Vector3 start,Vector3 end,Color tint,bool tracer){
            var g=new GameObject("枪口闪光");g.transform.position=start;Lamp(g.transform,tint,2.5f,5);Object.Destroy(g,.045f);
            Burst(start,tint,5,.07f);
            if(tracer)Trace(start,end,tint);
        }
        internal static void Trace(Vector3 start,Vector3 end,Color tint){
            var go=new GameObject("极性弹道");var line=go.AddComponent<LineRenderer>();line.sharedMaterial=Beam;line.useWorldSpace=true;line.positionCount=2;
            line.startWidth=.018f;line.endWidth=.009f;line.SetPosition(0,start);line.SetPosition(1,end);
            line.startColor=tint;line.endColor=new Color(tint.r,tint.g,tint.b,.25f);Object.Destroy(go,.075f);
        }
        public static void Exhaust(Transform nozzle)
        {
            var plume=Particles(nozzle,"冷凝尾迹",new Color(.96f,.98f,1,.57f),.48f,.29f,.34f,true,32,.057f);
            var noise=plume.noise;noise.enabled=true;noise.strength=.32f;noise.frequency=.65f;
            var size=plume.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.25f,1,1.72f));
        }
        public static void Bolt(Transform root,Renderer body,Color tint,bool rat){
            if(!rat)Emission(body,tint,4);var trail=root.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial=Beam;trail.time=rat?.12f:.28f;trail.minVertexDistance=.035f;trail.startWidth=rat?.045f:.12f;trail.endWidth=.008f;
            trail.startColor=tint;trail.endColor=new Color(tint.r,tint.g,tint.b,0);trail.shadowCastingMode=ShadowCastingMode.Off;
        }
        public static void Ambient(Transform point,bool dust){
            var ps=Particles(point,dust?"灯下浮尘":"弹射区上升粒子",dust?new Color(.82f,.77f,.64f,.4f):new Color(.18f,.76f,1),dust?4:1.2f,dust?.075f:.25f,dust?.033f:.085f,true,dust?4:12,dust?.85f:.45f);
            var vel=ps.velocityOverLifetime;vel.enabled=true;vel.space=ParticleSystemSimulationSpace.World;vel.y=dust?.035f:.68f;
            if(dust)ps.transform.localPosition=Vector3.down*.2754f;
        }
        public static void Install(Arena arena,Camera camera){
            if(!arena.IsPolarity&&arena.mode!=Arena.Mode.恐怖)return;
            camera.allowHDR=true;camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            var volume=arena.gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=5;
            var profile=volume.profile;var bloom=profile.Add<Bloom>();bloom.threshold.Override(1.05f);bloom.intensity.Override(.43f);bloom.scatter.Override(.62f);
            var colorAdj=profile.Add<ColorAdjustments>();colorAdj.contrast.Override(10f);colorAdj.saturation.Override(14f);
            var tone=profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.Neutral);
            if(arena.mode==Arena.Mode.恐怖)foreach(var fixture in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)){
                if(fixture.gameObject.scene!=arena.gameObject.scene || !fixture.transform.Find("Cylinder1") || !fixture.transform.Find("Cylinder"))continue;
                var source=Lamp(fixture.transform,fixture.color,fixture.range,fixture.intensity);
                source.name="灯具聚光";source.type=LightType.Spot;source.spotAngle=148.8f;source.innerSpotAngle=45;
                source.transform.localPosition=Vector3.down*.2375f;source.transform.localRotation=Quaternion.Euler(90,0,0);
                fixture.enabled=false;Ambient(fixture.transform,true);
            }
        }
    }
}

