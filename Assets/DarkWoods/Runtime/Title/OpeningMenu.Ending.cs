using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace DarkWoods.Opening
{
    // 终幕的最后一个镜头就是首页用的兰、枪和港口，无需用冻结截图模拟过渡。
    public sealed partial class OpeningMenu
    {
        static bool? arrival;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetEnding()=>arrival=null;
        internal static void EnterEnding(bool destroy)
        {
            arrival=destroy;
            SceneManager.LoadSceneAsync(Path,LoadSceneMode.Single);
        }
        bool lostCity;
        float filmTime;
        Graphic[] lettering;
        void Arrival()
        {
            if(!Application.isPlaying || !arrival.HasValue)return;
            lostCity=arrival.Value;arrival=null;
            EndingPlaying=true;filmTime=0;
            lettering=GetComponentsInChildren<Graphic>(true).Where(g=>g!=backdrop).ToArray();
            Cursor.visible=false;
        }
        static float Ease(float lo,float hi,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,t));
        void CloseUp()
        {
            var t=filmTime;
            // The bowed head straightens into the live title pose. In the other cut all
            // transforms return to their menu pose while the shutter is completely black.
            float close=1-(lostCity?Ease(2.9f,8.25f,t):Ease(6.56f,6.91f,t));
            float color=lostCity?1-Ease(2.8f,6.35f,t):1;
            float light=Ease(0,.81f,t);
            if(!lostCity)light*=1-Ease(5.28f,6.5f,t)+Ease(7.09f,8.38f,t);
            float weight=lostCity?1-Ease(5.14f,8.98f,t):close;
            float letters=lostCity?Ease(7.59f,9.52f,t):Ease(7.18f,8.46f,t);
            foreach(var g in lettering)g.canvasRenderer.SetAlpha(letters);
            Vector2 span=backdrop.rectTransform.rect.size;
            float height=Mathf.Max(span.y,span.x/1.5f);
            Vector4 frame=paper.GetVector("_Placement");
            var full=new Vector4(0,0,height*1080f/1536f,height*1.25f);
            paper.SetVector("_Placement",Vector4.Lerp(frame,full,close));
            paper.SetVector("_Ending",new Vector4(weight,1-color,1-light,lostCity?1:-1));
            if(t<(lostCity?9.56f:8.52f))return;
            paper.SetVector("_Ending",Vector4.zero);
            EndingPlaying=false;lettering=null;
            Cursor.visible=true;
        }
    }

    internal sealed partial class StagePortrait
    {
        Renderer skin;
        MaterialPropertyBlock expression;
        public void Portrait(float t,bool lostCity,float aspect)
        {
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float near=1-(lostCity?Ease(2.9f,8.25f):Ease(6.56f,6.91f));
            float nod=lostCity?1-Ease(.65f,3.97f):Ease(1.43f,5.48f);
            var gaze=Quaternion.Euler(3.64f*nod,-3+6*nod,1.6f*nod);
            head.rotation=Quaternion.Slerp(Quaternion.identity,gaze,near)*head.rotation;
            float track=lostCity?Ease(0,4.18f):Ease(0,5.23f);
            var lookAt=head.position+head.rotation*new Vector3(lostCity?.003f:-.019f,.056f,.082f);
            Quaternion orbit=Quaternion.Euler(2f-3*track,(lostCity?15:-15)*(1-track*.78f),0);
            var home=new Vector3(0,45,0)+pivot;
            Quaternion basis=Quaternion.Slerp(Quaternion.identity,orbit,near);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(home,lookAt,near)+basis*Vector3.forward*3,
                basis*Quaternion.Euler(0,180,0));
            float size=lostCity?Mathf.Lerp(.128f,.155f,track):Mathf.Lerp(.143f,.097f,track);
            camera.orthographicSize=Mathf.Lerp(Height*.5f*1536f/1080,size*Mathf.Max(1,aspect/1.78f),near);
            if(lostCity)return;
            if(!skin)
            {
                skin=body.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(x=>x.name=="Lan_05");
                expression=new MaterialPropertyBlock();
            }
            if(!skin)return;
            if(near<=0){skin.SetPropertyBlock(null);return;}
            expression.SetMatrix("_Face",Matrix4x4.TRS(head.position,head.rotation,Vector3.one).inverse);
            expression.SetVector("_Tear",new Vector4(Ease(.44f,2.2f),.066f*Mathf.Pow(Ease(1.92f,5.82f),1.42f),t,0));
            skin.SetPropertyBlock(expression);
        }
    }
}
