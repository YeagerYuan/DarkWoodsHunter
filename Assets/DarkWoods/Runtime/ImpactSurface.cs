using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    public enum SurfaceKind { 混凝土,金属,木材,玻璃,橡胶,泥土 }
    [DisallowMultipleComponent,AddComponentMenu("黑暗森林/受击表面材质")]
    public sealed class ImpactSurface:MonoBehaviour
    {
        public SurfaceKind 材质;
        public static SurfaceKind Resolve(RaycastHit hit)
        {
            var c=hit.collider;
            var surface=c.GetComponentInParent<ImpactSurface>();
            if(surface)return surface.材质;
            var renderer=c.GetComponent<Renderer>()??c.GetComponentInParent<Renderer>()??c.GetComponentInChildren<Renderer>();
            var mat=renderer?renderer.sharedMaterial:null;
            string s=(c.name+" "+(c.sharedMaterial?c.sharedMaterial.name:"")+" "+(mat?mat.name:"")).ToLowerInvariant();
            if(Has(s,"glass","window","玻璃","窗"))return SurfaceKind.玻璃;
            if(Has(s,"wood","木","tree","timber","树","plank"))return SurfaceKind.木材;
            if(Has(s,"rubber","tire","tyre","塑料","橡胶","轮胎","plastic"))return SurfaceKind.橡胶;
            if(Has(s,"grass","sand","dirt","草","泥土","soil","沙地","砂地"))return SurfaceKind.泥土;
            if(Has(s,"metal","steel","iron","alum","panel","钢","铁","铝","门","车辆","车身","金属","栏杆","管道","集装箱","红车","蓝车","自行车","机匣","电梯","装甲","路灯") ||
              (mat && mat.HasProperty("_Metallic") && mat.GetFloat("_Metallic")>.48f) || c.GetComponentInParent<TrafficCarMonster>() || c.GetComponentInParent<MovingHammer>())return SurfaceKind.金属;
            return SurfaceKind.混凝土;
        }
        static bool Has(string s,params string[] words)
        {
            foreach(var word in words)if(s.Contains(word))return true;
            return false;
        }
    }

    internal static class ImpactPrint
    {
        // 刀痕与弹孔共用一个按生成顺序轮转的池。
        static readonly Renderer[] decals=new Renderer[96];
        static readonly Material[,] surfaces=new Material[6,2];
        static int cursor;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            cursor=0;
            System.Array.Clear(decals,0,decals.Length);
            foreach(var mat in surfaces)
                if(mat){Object.Destroy(mat.mainTexture);Object.Destroy(mat);}
            System.Array.Clear(surfaces,0,surfaces.Length);
        }
        internal static void DetachUnder(Transform root)
        {
            if(!root)return;
            for(int i=0;i<decals.Length;i++)
            {
                var mark=decals[i];
                if(!mark || !mark.transform.IsChildOf(root))continue;
                mark.transform.SetParent(null,false);
                mark.gameObject.SetActive(false);
            }
        }
        static readonly string[] sounds={"Stone","Metal","Wood","Glass","Rubber","Soil"};
        internal static void Apply(Hunter h,RaycastHit hit,bool blade,float cutAngle=0)
        {
            var col=hit.collider;
            if(!col || col.GetComponentInParent<EnemyBolt>() || col.GetComponentInParent<Monster>() || col.GetComponentInParent<Hunter>())return;
            var kind=ImpactSurface.Resolve(hit);
            if(blade)h.FieldSound("Cut"+sounds[(int)kind],.84f,Random.Range(.945f,1.055f));
            if(col.isTrigger || col.GetComponentInParent<TrafficNexus>() || hit.normal.sqrMagnitude<.99f)return;
            var t=col.transform;
            int which=cursor;
            cursor=(cursor+1)%decals.Length;
            var mark=decals[which];
            if(!mark)
            {
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                var collider=quad.GetComponent<Collider>();collider.enabled=false;Object.Destroy(collider);
                quad.layer=2;
                decals[which]=mark=quad.GetComponent<Renderer>();
                mark.shadowCastingMode=ShadowCastingMode.Off;
                mark.receiveShadows=false;mark.lightProbeUsage=LightProbeUsage.Off;
            }
            mark.name=blade?"刀痕":"弹孔";
            if(!mark.gameObject.activeSelf)mark.gameObject.SetActive(true);
            var tr=mark.transform;
            tr.SetParent(null,false);
            float width=blade?.29f:kind==SurfaceKind.玻璃?.19f:.102f;
            tr.localScale=new Vector3(width,blade?.115f:width,1);
            var up=Vector3.ProjectOnPlane(h.eye.transform.up,hit.normal);
            if(up.sqrMagnitude<.001f)up=Vector3.Cross(-hit.normal,h.eye.transform.right);
            float angle=blade?cutAngle+Random.Range(-6f,6f):Random.Range(0f,360f);
            tr.SetPositionAndRotation(hit.point+hit.normal*(.0025f+which*.000009f),
                Quaternion.LookRotation(-hit.normal,up)*Quaternion.AngleAxis(angle,Vector3.forward));
            tr.SetParent(t,true);
            var mat=surfaces[(int)kind,blade?1:0];
            if(!mat)mat=surfaces[(int)kind,blade?1:0]=Make(kind,blade);
            mark.sharedMaterial=mat;
        }

        static Material Make(SurfaceKind kind,bool cut)
        {
            var mat=new Material(Resources.Load<Shader>("DarkWoodsVFX/ImpactPrint")){name=(cut?"划痕":"弹孔")+kind};
            const int N=128;
            var tex=new Texture2D(N,N,TextureFormat.RGBA32,true){name=mat.name,wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            var pixels=new Color32[N*N];
            var noise=new System.Random(912+(int)kind);
            bool glass=kind==SurfaceKind.玻璃,wood=kind==SurfaceKind.木材,steel=kind==SurfaceKind.金属;
            Color lip=kind switch{
                SurfaceKind.木材=>new Color(.86f,.6f,.3f),SurfaceKind.金属=>new Color(.85f,.9f,.93f),
                SurfaceKind.玻璃=>new Color(.65f,.93f,1),SurfaceKind.橡胶=>new Color(.32f,.3f,.29f),
                SurfaceKind.泥土=>new Color(.43f,.31f,.21f),_=>new Color(.68f,.63f,.54f)};
            for(int y=0;y<N;y++)for(int x=0;x<N;x++)
            {
                float u=(x+.5f)*2/N-1,v=(y+.5f)*2/N-1;
                float n=(float)noise.NextDouble(),a=Mathf.Atan2(v,u);
                float dist=Mathf.Sqrt(u*u*(wood?.6f:1)+v*v);
                float r=dist*(1+(.085f*Mathf.Sin(7*a)+.066f*Mathf.Sin(15*a)+.08f*n)*(steel?.31f:1));
                var c=new Color(.032f,.024f,.018f,0);
                if(cut)
                {
                    float edge=v-.17f*u*u+.019f*Mathf.Sin(15*u)+n*.023f;
                    float depth=(1-Mathf.Abs(u))*(steel?.123f:.155f);
                    if(Mathf.Abs(edge)<depth)c=new Color(.036f,.027f,.02f,.91f);
                    else if(Mathf.Abs(edge+depth)<.044f*(1-u*u))c=lip;
                    else if(Mathf.Abs(edge)<depth*2.4f && n>.67f)c=new Color(.16f,.13f,.09f,.5f);
                }
                else
                {
                    c.a=Mathf.Clamp01((.83f-r)*1.34f)*(.3f+n*.55f);
                    float crack=Mathf.Abs(Mathf.Sin(a*5+.09f*Mathf.Sin(dist*31)+.45f*Mathf.Sin(3*a)));
                    if(crack<(glass?.076f:.042f)&&r<.89f+.06f*n)c=glass?lip:new Color(.052f,.05f,.04f,.68f);
                    if(r<.44f+.03f*n)c=lip*(.48f+.45f*n+.22f*v);
                    if(r<.26f)c=new Color(.03f+n*.04f,.025f,.024f,.96f);
                }
                pixels[y*N+x]=c;
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);mat.mainTexture=tex;return mat;
        }
    }
}
