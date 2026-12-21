using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class TransmissionBuild
    {
        static bool narrow;
        static string RoutePath=>Bundle+(narrow?"HarbourClimbsAnnex":"HarbourClimbs")+".prefab";
        [MenuItem("DarkWoods/修普诺斯港/编辑狭巷路线")]
        static void EditAnnex()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Bundle+"HarbourClimbsAnnex.prefab");
            if(prefab)AssetDatabase.OpenAsset(prefab);
        }
        public static void BuildAnnex()
        {
            if(routes || !System.IO.File.Exists("Library/HypnosClimbs.txt"))return;
            narrow=true;
            BuildClimbs();
        }
        static readonly List<Bounds> used=new();
        static readonly List<string> report=new();
        static int count;
        static Scene work;
        static GameObject routes;
        static HarbourRegionCatalog catalog;
        [MenuItem("DarkWoods/修普诺斯港/编辑高空路线")]
        static void EditClimbs()
        {
            if(routes)return;
            narrow=false;
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(RoutePath);
            if(prefab)AssetDatabase.OpenAsset(prefab);
            else BuildClimbs();
        }
        public static void BuildClimbs()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || routes || AssetDatabase.LoadAssetAtPath<GameObject>(RoutePath))return;
            catalog=AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>("Assets/DarkWoods/OpenWorld/灰潮港区域目录.asset");
            work=EditorSceneManager.NewPreviewScene();routes=new GameObject("修普诺斯港 · 屋顶检修线");
            SceneManager.MoveGameObjectToScene(routes,work);
            count=0;used.Clear();report.Clear();
            EditorApplication.update+=BuildBlock;
        }
        static void BuildBlock()
        {
            bool end=true;
            try
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode || !routes)return;
                if(count>=catalog.街区.Count)
                {
                    if(routes.transform.childCount>0 && !AssetDatabase.LoadAssetAtPath<GameObject>(RoutePath))
                        PrefabUtility.SaveAsPrefabAsset(routes,RoutePath);
                    System.IO.File.WriteAllLines(narrow?"Library/HypnosAnnex.txt":"Library/HypnosClimbs.txt",report);
                    Debug.Log("HYP / 线路 "+routes.transform.childCount+" / 扫描 "+report.Count);
                    return;
                }
                var e=catalog.街区[count++];
                var missed=narrow ? System.IO.File.ReadAllLines("Library/HypnosClimbs.txt").Where(x=>x.StartsWith(e.Key+" ")&&x.Contains("未找到")).ToArray():null;
                if(narrow && missed.Length==0){end=false;return;}
                var sc=EditorSceneManager.OpenPreviewScene(e.场景路径);
                try
                {
                    Physics.SyncTransforms();
                    var cols=sc.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>())
                        .Where(c=>c.enabled && !c.isTrigger).ToArray();
                    foreach(var group in cols.Where(c=>c.name.StartsWith("楼栋")).GroupBy(c=>c.name))
                    {
                        if(narrow && !missed.Any(x=>x.Contains(group.Key+" •")))continue;
                        var bounds=group.First().bounds;
                        foreach(var c in group)bounds.Encapsulate(c.bounds);
                        if(bounds.max.y<29 || bounds.size.x<7 || bounds.size.z<7)continue;
                        var route=Plan(bounds,cols,e.Key,group.Key);
                        report.Add(e.Key+" "+group.Key+" • "+(route??"未找到净空"));
                    }
                }
                finally{EditorSceneManager.ClosePreviewScene(sc);}
                end=false;
            }
            finally
            {
                if(end)
                {
                    EditorApplication.update-=BuildBlock;
                    if(work.IsValid())EditorSceneManager.ClosePreviewScene(work);
                }
            }
        }
        static float Roof(Collider[] all,Vector3 p)
        {
            float best=-20;
            Ray ray=new Ray(new Vector3(p.x,235,p.z),Vector3.down);
            foreach(var c in all)
                if(c.bounds.max.y>best && c.bounds.IntersectRay(ray) && c.Raycast(ray,out var hit,275) && hit.normal.y>.68f)
                    best=Mathf.Max(best,hit.point.y);
            return best;
        }
        static string Plan(Bounds b,Collider[] cols,string block,string label)
        {
            Vector3 origin=default,normal=default,dest=default;
            Bounds space=default;float best=float.MinValue;
            foreach(var n in new[]{Vector3.left,Vector3.forward,Vector3.right,Vector3.back})
            {
                Vector3 right=Vector3.Cross(Vector3.up,n);
                float depth=Mathf.Abs(Vector3.Dot(n,b.extents));
                float step=narrow?1.68f:2.075f;
                foreach(float offset in narrow?new[]{0f,-2f,2f,4f,-4f,6f,-6f,8f,-8f,10f,-10f}:new[]{0f,3.5f,-3.5f})
                {
                    var edge=new Vector3(b.center.x,0,b.center.z)+n*depth+right*offset;
                    if(narrow)edge+=n*.36f;
                    var check=new Bounds(edge+n*2.45f+Vector3.up*(b.max.y*.5f+1), Abs(n)*4.62f+Abs(right)*10.3f+Vector3.up*(b.max.y-1.4f));
                    if(used.Any(v=>v.Intersects(check)))continue;
                    var p=edge+n*1.36f-right*(2*step);
                    if(HarbourGrid.OnRoad(p) || HarbourGrid.OnRoad(edge+n*3.7f+right*(2*step)))continue;
                    var baseY=Roof(cols,p);
                    if(baseY>1.4f) continue;
                    int blocked=0;
                    for(int i=-2;i<=2;i++)for(int k=0;k<2;k++)
                        if(Roof(cols,edge+right*(i*step)+n*(1.36f+2.16f*k))>1.4f)blocked++;
                    if(blocked>0)continue;
                    for(float reach=1;reach<depth+2;reach+=1.5f)
                    {
                        var d=edge-n*reach;
                        float y=Roof(cols,d);
                        if(y<(narrow?18:25) || y<b.max.y-(narrow?24:10))continue;
                        float score=y-reach*.4f-Mathf.Abs(offset)*.15f;
                        if(score<=best) continue;
                        origin=edge+Vector3.up*Mathf.Max(.16f,baseY);normal=n;dest=d+Vector3.up*y;
                        best=score;space=check;
                    }
                }
            }
            if(best==float.MinValue)return null;
            used.Add(space);
            var root=new GameObject(block+"   /   "+label.Replace("/","·"));
            SceneManager.MoveGameObjectToScene(root,work);root.transform.SetParent(routes.transform);
            root.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(normal));
            int levels=Mathf.CeilToInt((dest.y+.29f-origin.y)/.68f);
            // Finish at the middle of the inner run, leaving the jump below clear of the exit.
            while(levels%10!=3)levels++;
            float rise=(dest.y+.29f-origin.y)/levels;
            Vector3 last=default;var parts=new List<(Vector3 p,Vector3 d,int paint)>();
            for(int i=0;i<levels;i++)
            {
                int r=i/5,k=i%5;
                Vector3 top=new(((r%2==0?k:4-k)-2)*(narrow?1.68f:2.075f),rise*(i+1),1.36f+2.16f*(r%2));
                bool wire=k==2 && r%2==1;
                Vector3 size=wire?new Vector3(narrow?1.64f:2.02f,.14f,.42f):new Vector3(k==0||k==4?(narrow?1.49f:1.68f):(narrow?1.24f:1.45f),.18f,k==0||k==4?1.64f:1.27f);
                parts.Add((top-Vector3.up*(size.y*.5f),size,wire?1:0));
                if(!wire)
                {
                    parts.Add((top+new Vector3(0,-.057f,size.z*.5f),new Vector3(size.x,.105f,.05f),1));
                    parts.Add((top+new Vector3(0,-.24f,-size.z*.35f),new Vector3(size.x*.65f,.12f,.13f),2));
                }
                last=top;
                if(k==4 || i+1==levels)MakeFlight(root.transform,parts,r);
            }
            var roof=root.transform.InverseTransformPoint(dest);roof.y=last.y;
            var midway=new Vector3(0,last.y,last.z);
            void Bridge(Vector3 a,Vector3 d)
            {
                if((a-d).sqrMagnitude<.2f)return;
                parts.Add(((a+d)*.5f-Vector3.up*.07f,Abs(a-d)+new Vector3(.65f,.14f,.65f),1));
            }
            Bridge(last,midway);Bridge(midway,roof);MakeFlight(root.transform,parts,999);
            return "起点 "+root.transform.TransformPoint(new Vector3(narrow?-3.36f:-4.15f,rise,1.36f)).ToString("F2")+" 屋面 "+dest.ToString("F2")+" 级数 "+levels;
        }
        static Vector3 Abs(Vector3 v)=>new(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
        static readonly int[][] sides={new[]{0,2,3,0,3,1},new[]{4,5,7,4,7,6},new[]{0,4,6,0,6,2},new[]{1,3,7,1,7,5},new[]{0,1,5,0,5,4},new[]{2,6,7,2,7,3}};
        static void MakeFlight(Transform parent,List<(Vector3 p,Vector3 d,int paint)> parts,int floor)
        {
            var vertices=new List<Vector3>();var faces=new List<Face>();
            Vector3 origin=parts[0].p;
            foreach(var item in parts)
            {
                int index=vertices.Count;
                for(int j=0;j<8;j++)vertices.Add(item.p-origin+Vector3.Scale(item.d,new Vector3((j&1)-.5f,((j>>1)&1)-.5f,((j>>2)&1)-.5f)));
                foreach(var side in sides)faces.Add(new Face(side.Select(x=>index+x)){submeshIndex=item.paint});
            }
            var mesh=ProBuilderMesh.Create(vertices,faces);
            SceneManager.MoveGameObjectToScene(mesh.gameObject,work);
            mesh.transform.SetParent(parent,false);mesh.transform.localPosition=origin;
            mesh.name=floor==999?"上屋面 · 平衡梁":"检修段 "+(floor+1);
            mesh.GetComponent<MeshRenderer>().sharedMaterials=new[]{Paint(new(.235f,.269f,.28f)),Paint(new(.91f,.56f,.08f)),Paint(new(.095f,.115f,.13f))};
            int f=0;
            foreach(var face in mesh.faces)face.submeshIndex=parts[f++/6].paint;
            mesh.ToMesh();mesh.Refresh();
            foreach(var item in parts)
            {
                if(item.d.y<.14f)continue;
                var box=mesh.gameObject.AddComponent<BoxCollider>();box.size=item.d;box.center=item.p-origin;
            }
            parts.Clear();
        }
    }
}