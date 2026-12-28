using System.Collections;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        // The shared deck is already installed. Keep the encounter dormant until the camera returns.
        internal bool showArrival;
        internal Coroutine rigWarmup;
        Hunter audience;
        Pose arrivalView;
        float arrivalFov, filmTime;
        bool filmReady;
        const float ReturnAt=7.95f, EndAt=9.25f;
        internal float ArrivalTime=>filmTime;

        void StartArrival()
        {
            PhaseIndex=Mathf.Clamp(startPhase,0,配置.Count-1);
            Life=Mathf.Max(1,C.核心生命);
            Shield=C.破盾所需累计反射秒数;
            Enter(Stage.入场,EndAt);
            audience=Player;
            var camera=audience.eye;
            arrivalView=new Pose(camera.transform.position,camera.transform.rotation);
            arrivalFov=camera.fieldOfView;
            audience.FurnaceView(true);
            StartCoroutine(StageArrival());
        }

        IEnumerator StageArrival()
        {
            var jet=Resources.LoadAsync<Texture2D>("JetFoam");
            var foam=Resources.LoadAsync<Texture2D>("PlungeFoam");
            var steel=Resources.LoadAsync<Shader>("LeviathanHull");
            var sky=Resources.LoadAsync<Shader>("DarkWoodsVFX/LeviathanStormSky");
            if(!MarineRig.Ready("LV01") && rigWarmup!=null)yield return rigWarmup;
            yield return jet;
            yield return foam;
            yield return steel;
            BuildWhale();
            shell.SetActive(false);
            eye.SetActive(false);
            yield return null;
            yield return sky;
            storm=LeviathanStorm.StartFor(this);
            yield return null;
            filmReady=true;
            StartCoroutine(MarineRig.Prepare("MR02"));
            WarmDeck();
            yield return null;
            beamArt=new WhaleBeam(transform);
        }

        static float EaseBetween(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        void TickArrival()
        {
            if(!audience || audience.health<=0 || audience.Reconstructing)
            {
                ReleaseCamera();
                return;
            }
            if(Time.deltaTime<=0)return;
            // Hold the establishing shot if a cold disk is still streaming the hull.
            filmTime=Mathf.Min(filmReady?EndAt:.6f,filmTime+Time.deltaTime);
            float t=filmTime;
            float scale=Mathf.Max(1,配置.鲸体倍率)/7f;
            float u=Mathf.Clamp01((t-.48f)/6.20f);
            float arc=4*u*(1-u);
            float height=SeaLevel+(-103+155*arc)*scale;
            float along=Mathf.Lerp(124,-142,u)*scale;
            float x=18+108*scale;
            var centre=new Vector3(x,height,along);
            float splash=EaseBetween(t,6.08f,7.94f);
            if(filmReady)
            {
                bool visible=t>.48f && t<6.68f;
                if(whale.gameObject.activeSelf!=visible)whale.gameObject.SetActive(visible);
                if(visible)
                {
                    whale.localPosition=centre;
                    whale.localRotation=Quaternion.identity;
                    body.Sample(u);
                    var rig=body.transform;
                    rig.localScale=Vector3.one*(1.715f*scale);
                    // The imported bow faces -Z. Bank the fins and let the tail follow the dive.
                    rig.SetLocalPositionAndRotation(Vector3.zero,Quaternion.Euler(
                        23-46*u,-6+11*u,Mathf.Sin(u*Mathf.PI)*-12));
                }
                void Plume(MarineSpray spray,float start,float z,float width,float high)
                {
                    float age=Mathf.Clamp01((t-start)/2.8f);
                    var point=transform.TransformPoint(x-13*scale,SeaLevel,z*scale);
                    spray.Frame(point,age,width*scale,high*scale,false);
                }
                Plume(breach,1.04f,48,154,93);
                Plume(impact,4.93f,-90,173,135);
                storm.ArrivalWeather(splash,t,scale);
            }
            float establish=EaseBetween(t,0,.82f), comeBack=EaseBetween(t,ReturnAt,EndAt);
            float drift=EaseBetween(t,.34f,6.95f);
            var cam=audience.eye;
            var at=transform.TransformPoint(19+scale*3,6+scale*(6+12*drift),scale*Mathf.Lerp(-34,-3,drift));
            var gaze=transform.TransformPoint(x,SeaLevel+scale*(10+29*EaseBetween(t,1,3.45f)*(1-EaseBetween(t,3.75f,5.96f))),
                scale*(Mathf.Lerp(49,-79,EaseBetween(t,1.02f,6.45f))+15*arc));
            var facing=Quaternion.LookRotation(gaze-at,Vector3.up);
            float blend=establish*(1-comeBack);
            Vector3 travel=Vector3.Lerp(arrivalView.position,at,blend);
            travel.y+=5*4*blend*(1-blend);
            cam.transform.SetPositionAndRotation(travel,Quaternion.Slerp(arrivalView.rotation,facing,blend));
            cam.fieldOfView=Mathf.Lerp(arrivalFov,56+11*Mathf.Sin(Mathf.PI*drift),blend);
            if(t<EndAt || !filmReady || beamArt==null)return;
            eye.SetActive(true);
            ReleaseCamera();
            BeginPhase(startPhase);
        }

        void ReleaseCamera()
        {
            if(audience)audience.FurnaceView(false);
            audience=null;
        }
    }
}
