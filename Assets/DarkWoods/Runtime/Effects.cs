using UnityEngine;
namespace DarkWoods
{
    public static class Effects
    {
        static Material lit,lineMaterial;
        public static Color Polar(int c)=>c==0?new Color(1,.07f,.035f):c==1?new Color(.035f,.42f,1):new Color(.7f,.13f,1);
        public static Material Base{get{if(!lit){var sh=Resources.Load<Shader>("DarkWoodsVFX/ToonSurface")??Shader.Find("DarkWoods/Toon Surface")??Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");lit=new Material(sh);}return lit;}}
        public static void Tint(Renderer r,Color c){if(!r)return;var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);block.SetColor("_BaseColor",c);block.SetColor("_Color",c);block.SetColor("_EmissionColor",c*.5f);r.SetPropertyBlock(block);}
        public static GameObject Shape(string name,PrimitiveType shape,Transform parent,Vector3 local,Vector3 size,Color c,bool hit=false)
        {var o=GameObject.CreatePrimitive(shape);o.name=name;o.transform.SetParent(parent,false);o.transform.localPosition=local;o.transform.localScale=size;o.GetComponent<Collider>().enabled=hit;var r=o.GetComponent<Renderer>();r.sharedMaterial=Base;Tint(r,c);return o;}
        public static LineRenderer Ring(Transform parent,Color c,float width)
        {
            var o=new GameObject("共鸣环");o.transform.SetParent(parent,false);var l=o.AddComponent<LineRenderer>();l.useWorldSpace=false;l.loop=true;l.positionCount=96;l.widthMultiplier=width;
            if(!lineMaterial)lineMaterial=CombatVfx.Beam;l.sharedMaterial=lineMaterial;l.startColor=l.endColor=c;return l;
        }
        public static void Radius(LineRenderer l,float radius){for(int i=0;i<l.positionCount;i++){float a=i*2*Mathf.PI/l.positionCount;l.SetPosition(i,new Vector3(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius));}}
    }
}
