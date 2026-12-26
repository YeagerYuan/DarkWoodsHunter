using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // The stage exists only while the title is on screen. The actual level stays paused.
    [DefaultExecutionOrder(110)]
    public sealed class TitleStage : MonoBehaviour
    {
        Camera lens;
        Renderer[] figures;
        RenderTexture mask,composite;
        Material ink,bronze,paper;
        Transform lan,sonny,hand,gun;
        Animator motion;
        TitleArtwork settings;
        float time;
        Vector3 gunGrip;
        Image canvas;
        const int Side=1024;
        public void Prepare(VisualElement container, GameLibrary game, TitleArtwork art)
        {
            settings=art;
            transform.position=new Vector3(0,8400,0);
            ink=new Material(Resources.Load<Shader>("InkFigure"));
            bronze=new Material(ink);bronze.SetFloat("_Brass",1);
            paper=new Material(Resources.Load<Shader>("HarbourLeaf"));
            paper.SetTexture("_Port",art && art.港区取景 ? art.港区取景 : Resources.Load<Texture2D>("HypnosTitle"));
            mask=new RenderTexture(Side,Side,24,RenderTextureFormat.ARGB32){antiAliasing=2,wrapMode=TextureWrapMode.Clamp};
            canvas=new Image{name="lan-silhouette",pickingMode=PickingMode.Ignore,scaleMode=ScaleMode.StretchToFill};
            canvas.AddToClassList("stretch");container.Add(canvas);
            var go=new GameObject("剪影机位");go.transform.SetParent(transform,false);
            lens=go.AddComponent<Camera>();lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=Color.clear;
            lens.orthographic=true;lens.orthographicSize=1.12f;lens.targetTexture=mask;lens.cullingMask=1<<5;
            lens.enabled=false;lens.allowHDR=false;lens.useOcclusionCulling=false;lens.nearClipPlane=.05f;lens.farClipPlane=12;
            go.transform.localPosition=new Vector3(0,.83f,-4);
            lan=Instantiate(Resources.Load<GameObject>("PlayerThirdPersonBody"),transform,false).transform;
            lan.localPosition=Vector3.zero;lan.localScale=Vector3.one;lan.localRotation=Quaternion.identity;
            motion=lan.GetComponentInChildren<Animator>();motion.applyRootMotion=false;
            motion.cullingMode=AnimatorCullingMode.AlwaysAnimate;motion.updateMode=AnimatorUpdateMode.UnscaledTime;
            motion.SetBool("Grounded",true);motion.SetFloat("Speed",1);motion.SetFloat("MoveScale",1);
            motion.Play("Walk",0,.17f);
            hand=lan.GetComponentsInChildren<Transform>().First(t=>t.name=="R_Hand");
            hand.localScale*=.65f;
            gun=Instantiate(game.手持模型[0],transform,false).transform;
            foreach(var c in gun.GetComponentsInChildren<Collider>())c.enabled=false;
            var gs=gun.GetComponentsInChildren<Renderer>();
            foreach(var r in gs)if(r!=gs[0])r.enabled=false;
            Bounds bounds=gs[0].bounds;
            foreach(var r in gs)if(r.enabled)bounds.Encapsulate(r.bounds);
            gun.localScale*=.271f/Mathf.Max(.01f,Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z));
            gunGrip=Vector3.Scale(gun.localScale,gun.InverseTransformPoint(gs[0].bounds.center))-new Vector3(0,.042f,.132f);
            sonny=new GameObject("Sonny").transform;sonny.SetParent(transform,false);
            SonnyFlightVisual.Attach(sonny);
            sonny.localScale=Vector3.one*.74f;
            figures=GetComponentsInChildren<Renderer>(true);
            foreach(var r in figures)
            {
                r.gameObject.layer=5;r.shadowCastingMode=ShadowCastingMode.Off;
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)mats[i]=r.transform.IsChildOf(sonny)?bronze:ink;
                r.sharedMaterials=mats;
                if(r is SkinnedMeshRenderer sk)sk.updateWhenOffscreen=true;
            }
        }
        void LateUpdate()
        {
            if(!lens || !motion || canvas==null)return;
            float dt=Time.unscaledDeltaTime;time+=dt;
            float ready=Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Sin(time*.78f-1.6f)+.45f)*1.4f));
            motion.speed=(settings?settings.步速:.82f)*(1-ready*.18f);
            lan.localRotation=Quaternion.Euler(0,-12+ready*46+2*Mathf.Sin(time*1.4f),0);
            var upper=hand.parent.parent;
            Vector3 to=Vector3.Lerp(new(.21f,-.95f,.22f),new(.4f,-.308f+.073f*Mathf.Sin(2.45f*time),.82f),ready);
            upper.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(hand.position-upper.position,lan.TransformDirection(to)),.25f+.68f*ready)*upper.rotation;
            var elbow=hand.parent;
            elbow.rotation=Quaternion.AngleAxis(ready*(-27+2*Mathf.Sin(time*3)),lan.right)*elbow.rotation;
            var aim=lan.rotation*Quaternion.Euler(73-75*ready+2*Mathf.Sin(time*2.45f),17,3);
            gun.SetPositionAndRotation(hand.position-aim*gunGrip,aim);
            float span=settings?settings.飞行幅度:1;
            sonny.localPosition=new Vector3(.681f+span*.062f*Mathf.Sin(time*1.1f),1.606f+.035f*span*Mathf.Sin(time*2.24f),-.32f);
            sonny.localRotation=Quaternion.Euler(-13+7*Mathf.Sin(time*1.65f),-115+20*Mathf.Cos(time*.97f),-15+8*Mathf.Cos(time*1.62f));
            float w=canvas.resolvedStyle.width,h=canvas.resolvedStyle.height;
            if(!(w>1 && h>1))return;
            int height=Mathf.Clamp(Screen.height,720,1440);
            int width=Mathf.Clamp(Mathf.RoundToInt(w/h*height),320,4096);
            if(!composite || composite.width!=width || composite.height!=height)
            {
                Release(composite);
                composite=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);
                canvas.image=composite;
            }
            paper.SetFloat("_Clock",time);paper.SetFloat("_Aspect",w/h);
            lens.Render();
            Graphics.Blit(mask,composite,paper);
            canvas.MarkDirtyRepaint();
        }
        static void Release(RenderTexture r){if(r){r.Release();Destroy(r);}}
        void OnDestroy()
        {
            if(lens)lens.targetTexture=null;
            Release(mask);Release(composite);Destroy(ink);Destroy(bronze);Destroy(paper);
        }
    }
}
