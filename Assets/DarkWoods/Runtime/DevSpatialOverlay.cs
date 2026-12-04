#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
namespace DarkWoods
{
    public partial class DevDebugController
    {
        GameObject navObject,wireObject;
        Mesh navMesh,wireMesh;
        Material overlayMaterial;
        GameObject MakeOverlay(string label,Mesh mesh,Color color){
            var obj=new GameObject(label);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,gameObject.scene);
            if(!overlayMaterial)overlayMaterial=new Material(Shader.Find("Sprites/Default"));
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=overlayMaterial;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            var colors=new Color32[mesh.vertexCount];System.Array.Fill(colors,(Color32)color);mesh.colors32=colors;return obj;
        }
        void SetNav(bool on){
            nav=on;if(navObject)Destroy(navObject);if(navMesh)Destroy(navMesh);if(!on)return;
            var data=NavMesh.CalculateTriangulation();if(data.indices.Length==0){h.Notice("本关没有已加载的 NavMesh");return;}
            navMesh=new Mesh{indexFormat=IndexFormat.UInt32,vertices=data.vertices,triangles=data.indices};navObject=MakeOverlay("寻路覆盖",navMesh,new Color(0,1,.65f,.28f));navObject.transform.position=Vector3.up*.035f;
        }
        void SetWire(bool on){
            wire=on;if(wireObject)Destroy(wireObject);if(wireMesh)Destroy(wireMesh);if(!on)return;
            var verts=new List<Vector3>();var indices=new List<int>();
            foreach(var c in Here<Collider>()){
                if(!c.isTrigger && c.GetComponentInChildren<Renderer>() && !c.name.Contains("空气墙"))continue;
                int start=verts.Count;var box=c as BoxCollider;
                for(int i=0;i<8;i++){var signs=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    verts.Add(box?box.transform.TransformPoint(box.center+Vector3.Scale(box.size*.5f,signs)):c.bounds.center+Vector3.Scale(c.bounds.extents,signs));}
                for(int i=0;i<8;i++)for(int bit=1;bit<=4;bit*=2)if((i&bit)==0){indices.Add(start+i);indices.Add(start+(i|bit));}
            }
            wireMesh=new Mesh{indexFormat=IndexFormat.UInt32};wireMesh.SetVertices(verts);wireMesh.SetIndices(indices,MeshTopology.Lines,0);wireObject=MakeOverlay("触发与阻挡范围",wireMesh,Color.yellow);
        }
        void ReleaseOverlay(){if(navObject)Destroy(navObject);if(wireObject)Destroy(wireObject);if(navMesh)Destroy(navMesh);if(wireMesh)Destroy(wireMesh);if(overlayMaterial)Destroy(overlayMaterial);}
        void Readout(){
            string text="";
            if(performance){float ms=Time.unscaledDeltaTime*1000;text=$"{1000/Mathf.Max(.01f,ms):0} FPS　{ms:0.0} ms　敌弹 {Here<EnemyBolt>().Length}　怪物 {Here<Monster>().Length}";}
            if(measure){var ray=h.eye.ViewportPointToRay(new Vector3(.5f,.5f,0));
                string line="准星未命中";
                if(Physics.Raycast(ray,out var hit,1000,-1,QueryTriggerInteraction.Ignore)){
                    string height="无地面";if(hit.normal.y>.8f && Mathf.Abs(hit.point.y-h.arena.spawnPosition.y)<.15f)height="0 m";
                    else if(Physics.Raycast(hit.point+hit.normal*.05f-Vector3.up*.06f,Vector3.down,out var ground,1000,-1,QueryTriggerInteraction.Ignore))height=$"{Mathf.Max(0,hit.point.y-ground.point.y):0.00} m";
                    line=$"距离 {hit.distance:0.00} m　离地 {height}";
                }text+="\n"+line;}
            ui.Status(text);
        }
    }
}
#endif
