using UnityEngine;

namespace DarkWoods
{
    internal static class MolecularPrinter
    {
        static Material shell;
        internal static void Place(MemoryTerminal terminal)
        {
            var body=new GameObject("生物分子打印机").transform;
            body.SetParent(terminal.transform,false);
            var origin=terminal.transform.position+Vector3.right*1.65f;
            if(Physics.Raycast(origin+Vector3.up,Vector3.down,out var floor,2f,-1,QueryTriggerInteraction.Ignore))
                origin=floor.point;
            body.position=origin;
            body.localScale=Vector3.one;
            if(!shell){
                shell=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                shell.SetFloat("_Metallic",.38f);
                shell.SetFloat("_Smoothness",.48f);
                shell.EnableKeyword("_EMISSION");
            }
            Color metal=new Color32(66,79,82,255),ceramic=new Color32(180,183,165,255),
                slate=new Color32(19,30,35,255),mint=new Color32(64,240,197,255),safety=new Color32(238,155,48,255);
            void Part(string name,Vector3 at,Vector3 size,Color paint,PrimitiveType shape=PrimitiveType.Cube)
            {
                var go=GameObject.CreatePrimitive(shape);
                go.name=name;go.transform.SetParent(body,false);
                go.transform.localPosition=at;go.transform.localScale=size;
                go.GetComponent<Collider>().enabled=false;
                var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=shell;
                var props=new MaterialPropertyBlock();
                props.SetColor("_BaseColor",paint);
                props.SetColor("_EmissionColor",paint==mint?mint*1.8f:Color.black);
                renderer.SetPropertyBlock(props);
            }
            Part("基座",new(0,.21f,0),new(1.15f,.42f,.99f),metal);
            Part("背板",new(0,1.18f,-.37f),new(1.02f,1.57f,.18f),slate);
            Part("料仓",new(0,2,0),new(1.16f,.32f,1),ceramic);
            Part("打印平台",new(0,.46f,0),new(.87f,.046f,.87f),slate,PrimitiveType.Cylinder);
            Part("定位灯",new(0,.516f,0),new(.77f,.012f,.77f),mint,PrimitiveType.Cylinder);
            Part("承托盘",new(0,.54f,0),new(.71f,.021f,.71f),metal,PrimitiveType.Cylinder);
            Part("打印头",new(0,1.72f,0),new(.32f,.14f,.32f),metal,PrimitiveType.Cylinder);
            Part("注射嘴",new(0,1.51f,0),new(.09f,.09f,.09f),safety,PrimitiveType.Cylinder);
            for(int i=-1;i<=1;i+=2){
                Part("升降轨",new(.49f*i,1.12f,.29f),new(.095f,1.46f,.16f),ceramic);
                Part("状态灯",new(.49f*i,1.52f,.38f),new(.036f,.4f,.02f),mint);
                Part("输送管",new(.33f*i,1.1f,-.22f),new(.08f,.73f,.08f),safety,PrimitiveType.Cylinder);
            }
            for(int i=0;i<7;i++)Part("散热口",new(-.42f+i*.065f,.22f,.5f),new(.036f,.22f,.02f),slate);
            Part("读数屏",new(.28f,.22f,.5f),new(.36f,.15f,.02f),mint);
            var box=body.gameObject.AddComponent<BoxCollider>();
            box.center=new(0,1.08f,0);box.size=new(1.13f,2.16f,.97f);
        }
    }
}
