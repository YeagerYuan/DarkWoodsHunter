using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // Transparent 5x5 orthographic flipbooks rendered from the two Blender particle rigs.
    internal sealed class MarineSpray : MonoBehaviour
    {
        static Material jet,plunge,foam;
        MeshRenderer wake;
        static Mesh quad;
        MeshRenderer sheet;
        MeshRenderer[] crests;
        MaterialPropertyBlock sample;
        static Material Sheet(string source)
        {
            var material=new Material(Resources.Load<Shader>("Spindrift"));
            material.SetTexture("_MainTex",Resources.Load<Texture2D>(source));
            return material;
        }
        public static MarineSpray Create(Transform parent,bool tall,bool sideWaves=true)
        {
            if(!quad)
            {
                quad=new Mesh{name="飞沫"};
                quad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
                quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
                quad.triangles=new[]{0,1,2,0,2,3};quad.UploadMeshData(true);
            }
            if(!foam)foam=new Material(Resources.Load<Shader>("FoamTrail"));
            if(!jet)jet=Sheet("JetFoam");
            if(!plunge)plunge=Sheet("PlungeFoam");
            var o=new GameObject(tall?"高压水柱":"鲸落飞沫");
            o.transform.SetParent(parent,false);
            o.AddComponent<MeshFilter>().sharedMesh=quad;
            var fx=o.AddComponent<MarineSpray>();
            fx.sample=new MaterialPropertyBlock();
            fx.sheet=o.AddComponent<MeshRenderer>();
            fx.sheet.sharedMaterial=tall?jet:plunge;
            fx.sheet.shadowCastingMode=ShadowCastingMode.Off;
            fx.sheet.receiveShadows=false;
            fx.sheet.enabled=false;
            var water=new GameObject("碎浪").transform;
            water.SetParent(o.transform,false);
            water.localRotation=Quaternion.Euler(90,0,0);
            water.gameObject.AddComponent<MeshFilter>().sharedMesh=quad;
            fx.wake=water.gameObject.AddComponent<MeshRenderer>();
            fx.wake.sharedMaterial=foam;
            fx.wake.shadowCastingMode=ShadowCastingMode.Off;
            fx.wake.enabled=false;
            if(!tall && sideWaves)
            {
                fx.crests=new MeshRenderer[3];
                for(int i=0;i<fx.crests.Length;i++)
                {
                    var plume=new GameObject("侧浪");
                    plume.transform.SetParent(o.transform,false);
                    plume.AddComponent<MeshFilter>().sharedMesh=quad;
                    var renderer=fx.crests[i]=plume.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=plunge;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                    renderer.enabled=false;
                }
            }
            return fx;
        }
        public void Frame(Vector3 position,float time,float width,float height,bool tall)
        {
            transform.position=position;
            wake.enabled=sheet.enabled=time>0 && time<1;
            if(crests!=null)
            {
                for(int i=0;i<crests.Length;i++)
                {
                    float t=(time-(.025f+.058f*i))/.78f;
                    var plume=crests[i];
                    plume.enabled=sheet.enabled && width>30 && t>0 && t<1;
                    if(!plume.enabled)continue;
                    plume.transform.localPosition=new Vector3(-.052f+.039f*i,0,(i-1)*(.062f+.14f*t))*width;
                    float w=width*(.32f+.07f*i),h=height*(i==0?.67f:i==1?.42f:.61f);
                    plume.localBounds=new Bounds(Vector3.zero,Vector3.one*Mathf.Max(w,h*1.5f));
                    sample.SetVector("_JetShape",new Vector4(t,i==0?w:-w,h,.342f));
                    sample.SetFloat("_Seed",.28f*i);
                    plume.SetPropertyBlock(sample);
                }
            }
            if(!sheet.enabled)return;
            float seed=Mathf.Repeat(position.x*.6523f+position.z*.9583f,1);
            float r=width*(tall?.39f:.415f);
            wake.transform.localScale=new Vector3(r,r,1);
            wake.transform.localPosition=Vector3.up*(tall?.033f:.12f);
            sample.SetVector("_Pulse",new Vector4(time,seed,0,0));
            wake.SetPropertyBlock(sample);
            if(tall)
            {
                float spread=Mathf.Repeat(position.z*1.2118f-position.x*2.607f,1);
                height*=.775f+.32f*spread;
                width*=.9f+.19f*Mathf.Sin(13*spread+seed*7);
                time+=Mathf.Sin(time*Mathf.PI)*(seed-.5f)*.48f;
            }
            sample.SetFloat("_Seed",seed);
            sheet.localBounds=new Bounds(Vector3.zero,new Vector3(width,height*1.5f,width));
            sample.SetVector("_JetShape",new Vector4(time,seed>.5f?-width:width,height,tall?.19445f:.342f));
            sheet.SetPropertyBlock(sample);
        }
    }
}
